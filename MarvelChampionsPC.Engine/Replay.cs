using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace MarvelChampionsPC.Engine
{
    /// <summary>멀티 M-6 — 입력 로그 리플레이 결과.</summary>
    public sealed class ReplayResult
    {
        public Game Game;
        public readonly List<string> Errors = new List<string>();
        public int TotalAnswers;
        public int ConsumedAnswers;
        public bool Completed => Errors.Count == 0 && ConsumedAnswers == TotalAnswers;
    }

    /// <summary>
    /// 멀티 M-6 — 입력 로그 재생 실행기.
    /// 같은 시드로 새 판을 열고, 로그의 choose/pay 답을 순서대로 큐에서 꺼내 답하며,
    /// act 행동 명령을 로그 순서대로 재실행한다. 셋업 중 선택도 큐 앞부분에서 소비된다.
    /// 다중 선택(MultiPicked·빈 확정)과 카드 활성화(activate·activate-help)도
    /// 로그에 남겨 재생한다. 한계: 멀리건·영웅 특수 능력·버린 더미 플레이처럼
    /// 아직 act로 기록되지 않은 명령은 재생할 수 없고 Errors에 어긋남이 남는다.
    /// </summary>
    public static class ReplayRunner
    {
        private static readonly Regex ChooseRe =
            new Regex(@"^choose p(\d+) '(.*)' -> (-?\d+)(?: multi\[([0-9,]*)\])?$", RegexOptions.Compiled);
        private static readonly Regex PayRe =
            new Regex(@"^pay p(\d+) '(.*)' cost(\d+) -> (cancel|\d+)(?: used\[(.*)\])?$", RegexOptions.Compiled);
        private static readonly Regex ActRe =
            new Regex(@"^act p(\d+) (\S+)(?: (\S+))?(?: -> (\S+))?$", RegexOptions.Compiled);

        private sealed class Answer
        {
            public bool IsPay;
            public int Player;
            public string Title;
            public int Choice;
            public bool HasMulti;
            public List<int> MultiPicked = new List<int>();
            public bool Cancelled;
            public List<string> Used = new List<string>();
        }

        private sealed class Act
        {
            public int Player;
            public string Action;
            public string CardUid;
            public string TargetUid;
        }

        public static ReplayResult Run(GameSetup setup, int seed, IList<string> log)
        {
            var result = new ReplayResult();
            var answers = new Queue<Answer>();
            var acts = new List<Act>();
            foreach (string line in log ?? new List<string>())
            {
                Match m = ChooseRe.Match(line);
                if (m.Success)
                {
                    var answer = new Answer
                    {
                        Player = int.Parse(m.Groups[1].Value),
                        Title = m.Groups[2].Value,
                        Choice = int.Parse(m.Groups[3].Value),
                        HasMulti = m.Groups[4].Success
                    };
                    if (answer.HasMulti && m.Groups[4].Value.Length > 0)
                        foreach (string part in m.Groups[4].Value.Split(','))
                            if (int.TryParse(part, out int picked)) answer.MultiPicked.Add(picked);
                    answers.Enqueue(answer);
                    continue;
                }
                m = PayRe.Match(line);
                if (m.Success)
                {
                    var a = new Answer
                    {
                        IsPay = true,
                        Player = int.Parse(m.Groups[1].Value),
                        Title = m.Groups[2].Value,
                        Cancelled = m.Groups[4].Value == "cancel"
                    };
                    if (m.Groups[5].Success && m.Groups[5].Value.Length > 0)
                        a.Used.AddRange(m.Groups[5].Value.Split(','));
                    answers.Enqueue(a);
                    continue;
                }
                m = ActRe.Match(line);
                if (m.Success)
                {
                    acts.Add(new Act
                    {
                        Player = int.Parse(m.Groups[1].Value),
                        Action = m.Groups[2].Value,
                        CardUid = UidOf(m.Groups[3].Value),
                        TargetUid = UidOf(m.Groups[4].Value)
                    });
                    continue;
                }
                result.Errors.Add("알 수 없는 로그 줄: " + line);
            }
            result.TotalAnswers = answers.Count;

            var ui = new ReplayUi(answers, result);
            var g = new Game(ui, seed);
            result.Game = g;
            g.NewGame(setup);
            foreach (Act act in acts)
            {
                if (g.GameEnded) break;
                if (act.Player >= 0 && act.Player < g.PlayerCount && g.ActiveIndex != act.Player)
                {
                    result.Errors.Add($"act '{act.Action}' 차례 어긋남: 로그 p{act.Player}, 현재 p{g.ActiveIndex}");
                    g.ActiveIndex = act.Player;
                }
                Execute(g, act, result);
            }
            result.ConsumedAnswers = result.TotalAnswers - answers.Count;
            if (answers.Count > 0)
                result.Errors.Add($"소비되지 않은 답 {answers.Count}개 남음 (첫 답: {(answers.Peek().IsPay ? "pay" : "choose")} '{answers.Peek().Title}')");
            return result;
        }

        private static string UidOf(string token)
        {
            if (string.IsNullOrEmpty(token)) return null;
            int colon = token.IndexOf(':');
            return colon > 0 ? token.Substring(0, colon) : token;
        }

        private static void Execute(Game g, Act act, ReplayResult result)
        {
            Card card = act.CardUid == null ? null : FindByUid(g, act.CardUid);
            Card target = act.TargetUid == null ? null : FindByUid(g, act.TargetUid);
            switch (act.Action)
            {
                case "play":
                    if (card == null) { result.Errors.Add("play 카드 없음: " + act.CardUid); return; }
                    g.PlayCard(card);
                    break;
                case "hero-attack": g.HeroBasicAttack(); break;
                case "hero-thwart": g.HeroBasicThwart(); break;
                case "recover": g.Recover(); break;
                case "flip-form": g.FlipForm(); break;
                case "ally-attack":
                    if (card == null) { result.Errors.Add("ally-attack 동료 없음: " + act.CardUid); return; }
                    g.AllyAttack(card, target);
                    break;
                case "ally-thwart":
                    if (card == null) { result.Errors.Add("ally-thwart 동료 없음: " + act.CardUid); return; }
                    g.AllyThwart(card, target);
                    break;
                case "activate":
                    if (card == null) { result.Errors.Add("activate 카드 없음: " + act.CardUid); return; }
                    g.ActivateCard(card);
                    break;
                case "activate-help":
                    if (card == null) { result.Errors.Add("activate-help 카드 없음: " + act.CardUid); return; }
                    g.ActivateHelpCard(card);
                    break;
                case "end-turn": g.EndPlayerPhase(); break;
                default:
                    result.Errors.Add("알 수 없는 행동: " + act.Action);
                    break;
            }
        }

        internal static Card FindByUid(Game g, string uid)
        {
            var roots = new List<Card>();
            foreach (PlayerState p in g.Players)
            {
                if (p.Identity != null) roots.Add(p.Identity);
                roots.AddRange(p.Deck); roots.AddRange(p.Hand);
                roots.AddRange(p.Discard); roots.AddRange(p.Play);
                roots.AddRange(p.InvocationDeck); roots.AddRange(p.InvocationDiscard);
                roots.AddRange(p.FacedownEncounters);
            }
            if (g.Villain != null) roots.Add(g.Villain);
            if (g.MainScheme != null) roots.Add(g.MainScheme);
            roots.AddRange(g.CrewVillains);
            roots.AddRange(g.EncounterDeck); roots.AddRange(g.EncounterDiscard);
            roots.AddRange(g.SideSchemes); roots.AddRange(g.Minions);
            roots.AddRange(g.SetAside); roots.AddRange(g.BoostCards);
            var seen = new HashSet<Card>();
            var stack = new Stack<Card>(roots.Where(c => c != null));
            while (stack.Count > 0)
            {
                Card c = stack.Pop();
                if (!seen.Add(c)) continue;
                if (c.Uid == uid) return c;
                foreach (Card a in c.Attachments) stack.Push(a);
            }
            return null;
        }

        private sealed class ReplayUi : IUi
        {
            private readonly Queue<Answer> _answers;
            private readonly ReplayResult _result;

            public ReplayUi(Queue<Answer> answers, ReplayResult result)
            {
                _answers = answers;
                _result = result;
            }

            public int Choose(ChoicePrompt prompt)
            {
                if (_answers.Count == 0)
                {
                    _result.Errors.Add($"답 큐 소진: choose '{prompt.Title}'");
                    return -1;
                }
                Answer a = _answers.Dequeue();
                if (a.IsPay)
                {
                    _result.Errors.Add($"답 종류 어긋남: choose '{prompt.Title}' 자리에 pay '{a.Title}'");
                    return -1;
                }
                if (a.Title != prompt.Title)
                    _result.Errors.Add($"choose 제목 어긋남: 로그 '{a.Title}', 실제 '{prompt.Title}'");
                if (a.Choice < -1 || a.Choice >= prompt.Options.Count)
                {
                    _result.Errors.Add($"choose 범위 밖: '{prompt.Title}' -> {a.Choice} (선택지 {prompt.Options.Count}개)");
                    return -1;
                }
                prompt.MultiPicked.Clear();
                prompt.MultiAnswered = a.HasMulti;
                if (a.HasMulti)
                {
                    foreach (int picked in a.MultiPicked)
                    {
                        if (picked < 0 || picked >= prompt.Options.Count)
                        {
                            _result.Errors.Add($"choose 다중 선택 범위 밖: '{prompt.Title}' -> {picked} (선택지 {prompt.Options.Count}개)");
                            continue;
                        }
                        prompt.MultiPicked.Add(picked);
                    }
                }
                return a.Choice;
            }

            public PaymentResult Pay(PaymentRequest request)
            {
                if (_answers.Count == 0)
                {
                    _result.Errors.Add($"답 큐 소진: pay '{request.Title}'");
                    return new PaymentResult { Cancelled = true };
                }
                Answer a = _answers.Dequeue();
                if (!a.IsPay)
                {
                    _result.Errors.Add($"답 종류 어긋남: pay '{request.Title}' 자리에 choose '{a.Title}'");
                    return new PaymentResult { Cancelled = true };
                }
                if (a.Title != request.Title)
                    _result.Errors.Add($"pay 제목 어긋남: 로그 '{a.Title}', 실제 '{request.Title}'");
                var r = new PaymentResult { Cancelled = a.Cancelled };
                if (a.Cancelled) return r;
                var pool = new List<ResourceOption>(request.Options);
                foreach (string used in a.Used)
                {
                    ResourceOption opt = MatchOption(pool, used);
                    if (opt == null)
                    {
                        _result.Errors.Add($"pay '{request.Title}' 자원 재구성 실패: {used}");
                        continue;
                    }
                    pool.Remove(opt);
                    r.Used.Add(opt);
                }
                return r;
            }

            // used 항목 형식: "uid:code/source/typexValue" 또는 "id/source/typexValue"
            private static ResourceOption MatchOption(List<ResourceOption> pool, string used)
            {
                string[] parts = used.Split('/');
                if (parts.Length != 3) return null;
                string idPart = parts[0], source = parts[1], typeValue = parts[2];
                string uid = UidOf(idPart);
                return pool.FirstOrDefault(o =>
                           o.Source == source &&
                           typeValue == o.Type + "x" + o.Value &&
                           ((o.Card != null && o.Card.Uid == uid) || o.Id == idPart))
                       ?? pool.FirstOrDefault(o => o.Card != null && o.Card.Uid == uid)
                       ?? pool.FirstOrDefault(o => o.Id == idPart);
            }

            public void Refresh() { }
            public void Animate(AnimKind kind, string targetUid, string text, string attackerUid = null) { }
            public void Sound(SoundKind kind) { }
            public void GameOver(bool win, string reason) { }
            public void Pause(int milliseconds) { }
            public void ShowBoost(Card boost, int icons, BoostKind kind, int baseValue, int totalIcons) { }
            public void ShowPhaseChange(Card newVillain, IList<string> extraCodes, string caption) { }
            public void ShowSchemeAdvance(Card newScheme, string caption) { }
            public void ShowBigCard(Card card, string caption) { }
            public void Notify(string title, string message, string cardCode = null) { }
            public void RevealTaken(IList<Card> cards, string caption = null) { }
            public void ShowVictoryProgress(VictoryReport report) { }
        }
    }
}
