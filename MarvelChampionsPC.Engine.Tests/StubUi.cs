using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>자동 플레이용 UI 스텁. 실제 UI 없이 엔진 규칙을 검증한다.</summary>
    public sealed class StubUi : IUi
    {
        public readonly List<string> Lines = new List<string>();
        public readonly List<string> Notices = new List<string>();
        public readonly List<string> Boosts = new List<string>();
        /// <summary>부스트 공개 내용 — "코드|종류|기본값|부스트합".</summary>
        public readonly List<string> BoostDetails = new List<string>();
        public readonly List<string> PhaseChanges = new List<string>();
        public readonly List<SoundKind> Sounds = new List<SoundKind>();
        public Func<ChoicePrompt, int> Chooser = p => 0;
        /// <summary>
        /// 봇 결제 보호 — 팀업 카드를 만능 자원 결제 재료로 먼저 버리지 않는다.
        /// 팀업 카드는 대부분 만능 자원이라 종류 지정 결제에 먼저 집히기 쉽다.
        /// 켜면 결제 후보 순서에서 팀업 카드를 맨 뒤로 밀어, 다른 카드로 낼 수
        /// 있으면 그쪽을 쓰고 팀업은 그걸로만 낼 수 있을 때만 재료가 된다.
        /// 기본 꺼짐 — 기존 테스트의 결제 순서는 그대로다. 봇(BotSim)만 켠다.
        /// </summary>
        public bool ProtectTeamUpCards;
        private bool IsProtectedTeamUp(ResourceOption o) =>
            ProtectTeamUpCards && o != null && o.Source == "hand" &&
            o.Card != null && o.Card.Def != null && DeckRules.IsTeamUpCard(o.Card.Def.Code);
        /// <summary>턴 종료 선택 손패 버림 전용 응답. null이면 버리지 않는다(기존 테스트의 Chooser=0이 손패를 비우지 않게).</summary>
        public Func<ChoicePrompt, int> OptionalDiscardChooser;
        /// <summary>
        /// v1.9.9 — 난입! 창에서 여러 장을 고르는 테스트용 훅.
        /// null 이면 예전처럼 Chooser 의 단일 선택만 쓴다. 빈 목록을 돌려주면 '안 쓰고 넘어가기'.
        /// </summary>
        public Func<ChoicePrompt, List<int>> MultiChooser;
        public bool Verbose;
        /// <summary>요청이 일어난 순서 — "choice:제목" / "pay:제목" (비용→대상 순서 검증용).</summary>
        public readonly List<string> Events = new List<string>();

        public int Choose(ChoicePrompt p)
        {
            Prompts.Add(p);
            Events.Add("choice:" + p.Title);
            int i = p.Title == "손패 버림"
                ? (OptionalDiscardChooser != null ? OptionalDiscardChooser(p) : -1)
                : Chooser(p);
            // v1.9.9 — 난입 창의 다중 선택을 흉내 낸다(엔진은 MultiPicked 가 채워지면 그쪽을 쓴다).
            if (p.AllowMulti && MultiChooser != null)
            {
                List<int> picks = MultiChooser(p);
                if (picks != null)
                {
                    p.MultiAnswered = true;   // 확정 버튼으로 답한 것으로 본다(빈 목록 = 안 고르고 확정)
                    p.MultiPicked.Clear();
                    foreach (int k in picks)
                        if (k >= 0 && k < p.Options.Count) p.MultiPicked.Add(k);
                    if (Verbose) Console.WriteLine($"  ? {p.Title}: 여러 장 {string.Join(",", p.MultiPicked)}");
                    return p.MultiPicked.Count > 0 ? p.MultiPicked[0] : -1;
                }
            }
            if (Verbose) Console.WriteLine($"  ? {p.Title}: {(i >= 0 && i < p.Options.Count ? p.Options[i].Label : "취소")}");
            return i;
        }

        public PaymentResult Pay(PaymentRequest r)
        {
            Pays.Add(r);
            Events.Add("pay:" + r.Title);
            if (PayOverride != null)
            {
                PaymentResult custom = PayOverride(r);
                if (custom != null) return Finish(custom, r);
            }
            var res = new PaymentResult();
            // 구간48 A1 — 조직 지원 소진은 본체(50014) 동반·최대 3장일 때만 집는다.
            Func<ResourceOption, bool> orgOk = o =>
            {
                if (o.Source != "w91org") return true;
                if (!res.Used.Any(u => u.Source == "hand" && u.Card != null &&
                                       u.Card.Def != null && u.Card.Def.Code == "50014")) return false;
                var cards = new HashSet<Card>();
                foreach (var u in res.Used)
                    if (u.Source == "w91org" && u.Card != null) cards.Add(u.Card);
                return cards.Contains(o.Card) || cards.Count < 3;
            };
            if (r.OpenAmount)
            {
                int have = 0;
                int picks = 0;
                foreach (var o in r.Options.OrderBy(o => IsProtectedTeamUp(o)).ThenByDescending(o => o.Value))
                {
                    if (picks >= OpenPicks) break;
                    if (o.Value <= 0 || !orgOk(o)) continue;
                    res.Used.Add(o);
                    have += o.Value;
                    picks++;
                }
                if (have < Math.Max(1, r.MinAmount)) res.Cancelled = true;
                if (Verbose) Console.WriteLine($"  $ {r.Title}: open, paid {have}");
                return res;
            }
            if (r.RequirePhysical || !string.IsNullOrEmpty(r.RequireMix))
            {
                int need = r.RequirePhysical ? r.PhysicalNeeded : 1;
                var usedCards = new HashSet<Card>();
                Func<string, ResourceOption> pick = type =>
                    r.Options.FirstOrDefault(o =>
                        (o.Type == type || o.Type == "wild") && o.Value > 0 &&
                        (o.Card == null || !usedCards.Contains(o.Card)));
                if (r.RequirePhysical)
                {
                    int have = 0;
                    foreach (var o in r.Options.Where(o => o.Type == "physical" || o.Type == "wild").OrderBy(o => IsProtectedTeamUp(o)).ThenByDescending(o => o.Value))
                    {
                        if (have >= need) break;
                        if (o.Value <= 0 || !orgOk(o)) continue;
                        res.Used.Add(o);
                        have += o.Value;
                        if (o.Card != null && o.Source == "hand") usedCards.Add(o.Card);
                    }
                    if (have < need) res.Cancelled = true;
                }
                else
                {
                    // v1.8.5 — 요구 칸을 하나씩 채운다. 같은 카드의 여유 자원(값 2 등)을 다음 칸에 다시 쓸 수 있다.
                    var pool = new List<ResourceOption>(r.Options.Where(o => o.Value > 0).OrderBy(o => IsProtectedTeamUp(o)));
                    var left = new Dictionary<ResourceOption, int>();
                    foreach (var o in pool) left[o] = o.Value;
                    var taken = new HashSet<ResourceOption>();
                    foreach (char ch in r.RequireMix)
                    {
                        // 구간62 E6·E7 — 'a'(종류 무관)는 남은 자원 아무거나,
                        // 'w'(만능)는 만능으로만 채운다(PaymentRules와 같은 기준).
                        string type = ch == 'e' ? "energy" : ch == 'm' ? "mental" : ch == 'p' ? "physical" : null;
                        var hit = type != null
                            ? pool.FirstOrDefault(o => o.Type == type && left[o] > 0 && orgOk(o))
                              ?? pool.FirstOrDefault(o => o.Type == "wild" && left[o] > 0 && orgOk(o))
                            : ch == 'a'
                                ? pool.FirstOrDefault(o => left[o] > 0 && orgOk(o))
                                : pool.FirstOrDefault(o => o.Type == "wild" && left[o] > 0 && orgOk(o));
                        if (hit == null) { res.Cancelled = true; break; }
                        left[hit]--;
                        if (taken.Add(hit)) res.Used.Add(hit);
                    }
                }
                if (Verbose) Console.WriteLine($"  $ {r.Title}: {(res.Cancelled ? "취소" : "지불")}");
                return res;
            }
            int need2 = r.Cost;
            int have2 = 0;
            foreach (var o in r.Options.OrderBy(o => IsProtectedTeamUp(o)).ThenByDescending(o => o.Value))
            {
                if (have2 >= need2) break;
                if (o.Value <= 0 || !orgOk(o)) continue;
                if (res.Used.Any(u => u.Card == o.Card && u.Source == "hand")) continue;
                res.Used.Add(o);
                have2 += o.Value;
            }
            if (have2 < need2) { res.Cancelled = true; }
            if (Verbose) Console.WriteLine($"  $ {r.Title}: cost {need2}, paid {have2}");
            return res;
        }

        /// <summary>
        /// v1.8.7 — 테스트가 결제를 직접 제어한다(취소·부분 지불 재현).
        /// null 을 돌려주면 기본 동작(자동 지불)을 쓴다.
        /// </summary>
        public Func<PaymentRequest, PaymentResult> PayOverride;

        private PaymentResult Finish(PaymentResult res, PaymentRequest r)
        {
            if (Verbose) Console.WriteLine($"  $ {r.Title}: {(res.Cancelled ? "취소(지정)" : "지불(지정) " + res.Used.Count + "장")}");
            return res;
        }

        public void Refresh() { }
        /// <summary>연출 기록 — "종류|문구" (기절!/혼란! 배너 확인용).</summary>
        public readonly List<string> Anims = new List<string>();
        public void Animate(AnimKind kind, string targetUid, string text, string attackerUid = null)
        {
            Anims.Add(kind + "|" + text);
        }
        public void Sound(SoundKind kind) { Sounds.Add(kind); }
        public void GameOver(bool win, string reason) { }
        public void Pause(int milliseconds) { }
        public void ShowBoost(Card boost, int icons, BoostKind kind, int baseValue, int totalIcons)
        {
            if (boost == null) return;
            Events.Add("boost:" + boost.Def.Code);   // v2.0.1 — 매트 전환(FocusPlayer)과의 순서 확인용
            Boosts.Add(boost.Def.Code + ":" + icons);
            BoostDetails.Add(boost.Def.Code + "|" + kind + "|" + baseValue + "|" + totalIcons);
        }
        public void ShowPhaseChange(Card newVillain, IList<string> extraCodes, string caption)
        {
            PhaseChanges.Add((newVillain == null ? "-" : newVillain.Def.Code) + "|" + caption + "|" + string.Join(",", extraCodes ?? new List<string>()));
        }
        /// <summary>메인 음모 단계 전환 기록 — "코드|제목".</summary>
        public readonly List<string> SchemeAdvances = new List<string>();
        public void ShowSchemeAdvance(Card newScheme, string caption)
        {
            SchemeAdvances.Add((newScheme == null || newScheme.Def == null ? "-" : newScheme.Def.Code) + "|" + caption);
        }
        /// <summary>화면 중앙 큰 카드 연출 기록 — "코드|제목".</summary>
        public readonly List<string> BigCards = new List<string>();
        /// <summary>큰 카드 확인 창이 뜨는 순간의 게임 상태를 보는 테스트 훅(효과 적용 전인지 검증).</summary>
        public System.Action<Card, string> BigCardHook;
        public void ShowBigCard(Card card, string caption)
        {
            BigCards.Add((card == null || card.Def == null ? "-" : card.Def.Code) + "|" + caption);
            if (BigCardHook != null) BigCardHook(card, caption);
        }
        public void Notify(string title, string message, string cardCode = null) { Notices.Add(title + "|" + message + "|" + (cardCode ?? "")); }
        public readonly List<string> Reveals = new List<string>();
        /// <summary>카드 확인 창에 함께 적힌 문구 — "코드|문구".</summary>
        public readonly List<string> RevealCaptions = new List<string>();
        public void RevealTaken(IList<Card> cards, string caption = null)
        {
            if (cards != null) Reveals.Add(string.Join(",", cards.Select(c => c.Def.Code)));
            if (!string.IsNullOrEmpty(caption)) RevealCaptions.Add(string.Join(",", cards.Select(c => c.Def.Code)) + "|" + caption);
        }

        /// <summary>승리 진행도 알림 기록 — "영웅|시나리오|해금목록|기록".</summary>
        public readonly List<VictoryReport> VictoryReports = new List<VictoryReport>();
        public void ShowVictoryProgress(VictoryReport report) { if (report != null) VictoryReports.Add(report); }

        /// <summary>엔진이 띄운 모든 선택 요청(문구 검사용).</summary>
        public readonly List<ChoicePrompt> Prompts = new List<ChoicePrompt>();
        /// <summary>v2.0.1 — 화면이 넘어간 플레이어 매트 기록(FocusPlayer).</summary>
        public readonly List<int> Focused = new List<int>();

        /// <summary>v2.0.1 — 엔진이 부스트 전에 부르는 매트 전환(테스트용 기록).</summary>
        public void FocusPlayer(int index) { Focused.Add(index); Events.Add("focus:" + index); }
        /// <summary>결재 요청 기록(할인 허용·OpenAmount 등).</summary>
        public readonly List<PaymentRequest> Pays = new List<PaymentRequest>();
        /// <summary>OpenAmount 결제에서 고를 옵션 개수.</summary>
        public int OpenPicks = 1;
    }

}
