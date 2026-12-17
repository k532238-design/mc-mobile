using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using MarvelChampionsPC.Engine;
using MarvelChampionsPC.EngineTests;

// 마딱 전수 카드 스윕 검사기 (2026-12-17)
//
// 목적: 전 플레이어 카드를 실제로 손패에 넣고 PlayCard 경로(모바일 브릿지
// EngineBridge "play" 가 쓰는 것과 같은 g.PlayCard(c))로 써 보고, 조우 카드는
// 공개 경로(TestRevealEncounter -> RevealEncounterCard)로 해결해 보면서
// 예외 / 프롬프트 막힘 / 프롬프트 루프 / 이유 없는 플레이 실패 /
// 반응·난입 제안 누락 의심을 기록한다. 수정은 하지 않는다(보고 전용).
//
// 기존 하네스 재활용: Engine.Tests 의 StubUi(링크 포함)를 그대로 쓰고,
// 셋업 방식은 CardGolden/EncounterGolden 의 "정해진 상태 + 자원 8장"을
// 대상이 풍부한 보드(동료 여럿·하수인·부가 음모·장착물·버린 더미)로 확장했다.
//
// 실행:
//   dotnet build tools/card_sweep -c Release
//   dotnet tools/card_sweep/bin/Release/net8.0/card_sweep.dll --wave 01 --out <결과폴더>
//   (웨이브 = 카드 코드 앞 2자리. 전체 실행은 run_sweep.py 가 웨이브별로 쪼개 돌리고
//    타임아웃 시 멈춘 카드를 기록한 뒤 건너뛰고 재시작한다.)
//
// 결과: <out>/wave-XX.jsonl 에 카드 1장 = 1줄(JSON). 진행 중 카드는
// <out>/current.txt 에 먼저 적어 두므로 무한 루프로 죽어도 어느 카드인지 안다.

namespace CardSweep
{
    internal sealed class SweepAbort : Exception
    {
        public SweepAbort(string msg) : base(msg) { }
    }

    internal sealed class PromptRec
    {
        public string Step = "";
        public string Title = "";
        public string Mode = "";
        public bool Cancelable;
        public List<string> Options = new List<string>();       // "라벨" 또는 "라벨(비활성)"
        public List<string> OptionCodes = new List<string>();
        public int Chosen = -2;
        public bool OfferedTarget;
        public string DefenseStyle = "take"; // take=그냥 맞기, defend=히어로로 방어, ally=동료로 방어
        public bool Stuck;          // 선택지 0개, 또는 전부 비활성 + 취소 불가
        public bool AllDisabled;    // 전부 비활성(취소 가능)
    }

    internal sealed class PayRec
    {
        public string Step = "";
        public string Title = "";
        public int Cost;
        public bool OpenAmount;
        public string Require = "";
        public int OptionCount;
        public int OptionValue;
        public bool Insufficient;   // 가진 자원으로 요구를 채울 수 없음
    }

    internal sealed class Attempt
    {
        public string Label = "";
        public string Hero = "";
        public string Form = "";
        public string Outcome = "";          // played / blocked / exception / prompt_loop / offered / not_offered ...
        public string BlockReason = "";
        public string Exception = "";
        public List<string> LogTail = new List<string>();
        public List<PromptRec> Prompts = new List<PromptRec>();
        public List<PayRec> Pays = new List<PayRec>();
        public bool CardLeftHand;
        public bool NoVisibleEffect;
        public string Followup = "";         // 발동/동료 행동 후속 시도 결과
        public string WhereAfter = "";       // 조우 카드 해결 뒤 위치
    }

    internal sealed class CardResult
    {
        public string Code = "";
        public string Ko = "";
        public string En = "";
        public string Kind = "";
        public string Faction = "";
        public string Wave = "";
        public string Group = "";            // player / encounter
        public string Text = "";
        public string Verdict = "";          // ok / fault / suspect / expected_block / timing_uncovered / review
        public string VerdictReason = "";
        public List<string> Faults = new List<string>();
        public List<Attempt> Attempts = new List<Attempt>();
    }

    /// <summary>StubUi 에 검사 기록(막힘·제안·루프)을 얹은 래퍼.</summary>
    internal sealed class SweepUi
    {
        public readonly StubUi Ui = new StubUi();
        public string TargetCode = "";
        public string TargetKo = "";
        public string Step = "";
        public readonly List<PromptRec> Prompts = new List<PromptRec>();
        public readonly List<PayRec> Pays = new List<PayRec>();
        public bool OfferedTarget;
        public string DefenseStyle = "take"; // take=그냥 맞기, defend=히어로로 방어, ally=동료로 방어
        public bool OfferUsed;
        private int _promptCount;
        private readonly Dictionary<string, int> _promptSeen = new Dictionary<string, int>();

        public SweepUi(string code, string ko)
        {
            TargetCode = code;
            TargetKo = ko;
            Ui.OpenPicks = 2;
            Ui.Chooser = Choose;
            Ui.MultiChooser = MultiChoose;
            Ui.PayOverride = PayWatch;
        }

        private bool IsOffer(ChoicePrompt p, Choice o)
        {
            // 제안 창은 (1) 제목이 카드명 자체, (2) 난입/반응/방어 창에서
            // 선택지가 대상 카드를 가리키는 경우다. 손패 버림·대상 지정·
            // 버린 카드 탐색 창에 대상이 뜨는 것은 제안이 아니다.
            string title = p.Title ?? "";
            if (title == TargetKo) return true;
            if (!string.IsNullOrEmpty(TargetKo) && o.Label != null
                && o.Label.StartsWith(TargetKo + " —")) return true;
            bool timingWindow = p.Mode == ChoiceMode.Interrupt || p.Mode == ChoiceMode.Defense
                || title.Contains("난입") || title.Contains("반응") || title.Contains("방어");
            if (!timingWindow) return false;
            if (o.CardCode == TargetCode) return true;
            Card c = o.Tag as Card;
            if (c != null && c.Def != null && c.Def.Code == TargetCode) return true;
            if (!string.IsNullOrEmpty(TargetKo) && o.Label != null && o.Label.Contains(TargetKo))
                return true;
            return false;
        }

        private PromptRec Record(ChoicePrompt p)
        {
            _promptCount++;
            if (_promptCount > 500)
                throw new SweepAbort("프롬프트 500회 초과(루프 의심) 마지막 창: " + p.Title);
            var r = new PromptRec
            {
                Step = Step,
                Title = p.Title ?? "",
                Mode = p.Mode.ToString(),
                Cancelable = p.Cancelable
            };
            foreach (Choice o in p.Options)
            {
                r.Options.Add((o.Label ?? "") + (o.Enabled ? "" : "(비활성)"));
                r.OptionCodes.Add(o.CardCode ?? "");
                if (IsOffer(p, o)) r.OfferedTarget = true;
            }
            r.AllDisabled = p.Options.Count > 0 && p.Options.All(o => !o.Enabled);
            // 조우 공개 확인창(EncounterReveal)은 선택지 없이 클릭해 닫는 창이라 막힘이 아니다.
            r.Stuck = p.Mode != ChoiceMode.EncounterReveal
                && (p.Options.Count == 0 || (r.AllDisabled && !p.Cancelable));
            if (r.OfferedTarget) OfferedTarget = true;
            Prompts.Add(r);
            return r;
        }

        private static bool CancelLike(string label)
        {
            if (string.IsNullOrEmpty(label)) return false;
            return label.Contains("취소") || label.Contains("안 함") || label.Contains("하지 않")
                || label.Contains("넘기기") || label.Contains("그만") || label.Contains("안 쓰")
                || label.Contains("사용하지 않") || label.Contains("그냥 낸다");
        }

        private int Choose(ChoicePrompt p)
        {
            PromptRec rec = Record(p);
            int pick = Pick(p);
            rec.Chosen = pick;
            return pick;
        }

        private List<int> MultiChoose(ChoicePrompt p)
        {
            // Record 는 Chooser 쪽에서 이미 했다(StubUi.Choose 가 Chooser 뒤 MultiChooser 호출).
            for (int i = 0; i < p.Options.Count; i++)
                if (p.Options[i].Enabled && IsOffer(p, p.Options[i]) && !OfferUsed)
                {
                    OfferUsed = true;
                    return new List<int> { i };
                }
            return new List<int>();
        }

        private int Pick(ChoicePrompt p)
        {
            if (p.Options.Count == 0) return -1;
            // 같은 창이 반복되면(교환·되돌리기 등) 취소로 빠져나온다.
            // 실제 플레이어도 취소 버튼으로 나올 수 있는 창이라 막힘이 아니다.
            string sig = (p.Title ?? "") + "|" + string.Join(",", p.Options.Select(o => o.Label));
            int seen;
            _promptSeen.TryGetValue(sig, out seen);
            _promptSeen[sig] = seen + 1;
            if (seen >= 3 && p.Cancelable) return -1;
            // 대상 카드가 제안됐으면 실제로 써 본다(해결 경로까지 검사).
            for (int i = 0; i < p.Options.Count; i++)
                if (p.Options[i].Enabled && IsOffer(p, p.Options[i]) && !OfferUsed)
                {
                    OfferUsed = true;
                    return i;
                }
            if (p.Title != null && (p.Title.Contains("손패 버림") || p.Title.Contains("손패 초과"))) return -1;
            if (p.Cancelable && p.Title != null && (p.Title.Contains("교환") || p.Title.Contains("림보"))) return -1;
            if (p.AllowMulti) return -1;
            // 방어 창: 피해를 맞아야 피해 반응이 뜨므로 '그냥 맞기' 계열을 고른다.
            if (p.Mode == ChoiceMode.Defense || (p.Title != null && p.Title.Contains("방어 선택")))
            {
                if (DefenseStyle == "ally")
                {
                    for (int i = 0; i < p.Options.Count; i++)
                        if (p.Options[i].Enabled && p.Options[i].Label != null
                            && p.Options[i].Label.Contains("동료가 방어")) return i;
                }
                if (DefenseStyle == "defend")
                {
                    for (int i = 0; i < p.Options.Count; i++)
                        if (p.Options[i].Enabled && p.Options[i].Label != null
                            && p.Options[i].Label.StartsWith("방어한다")) return i;
                }
                int none = p.IndexOfTag("none");
                if (none >= 0 && p.Options[none].Enabled) return none;
                for (int i = 0; i < p.Options.Count; i++)
                    if (p.Options[i].Enabled && p.Options[i].Label != null
                        && (p.Options[i].Label.Contains("그냥") || p.Options[i].Label.Contains("맞기")
                            || p.Options[i].Label.Contains("방어하지")))
                        return i;
            }
            // 난입/반응 기회 창: 대상이 아닌 카드는 쓰지 않고 넘어간다.
            if (p.Mode == ChoiceMode.Interrupt
                || (p.Title != null && (p.Title.Contains("난입 기회") || p.Title.Contains("반응 기회"))))
            {
                for (int i = 0; i < p.Options.Count; i++)
                    if (p.Options[i].Enabled && CancelLike(p.Options[i].Label)) return i;
                return p.Cancelable ? -1 : LastEnabled(p);
            }
            // 적 대상: 남은 체력이 가장 적은 적(하수인 격파 트리거가 뜨게).
            if (p.Mode == ChoiceMode.TargetEnemy)
            {
                int best = -1, bestHp = int.MaxValue;
                for (int i = 0; i < p.Options.Count; i++)
                {
                    if (!p.Options[i].Enabled) continue;
                    Match m = Regex.Match(p.Options[i].Label ?? "", @"\((\d+)/(\d+)");
                    int hp = m.Success ? int.Parse(m.Groups[1].Value) : 999;
                    if (hp < bestHp) { bestHp = hp; best = i; }
                }
                if (best >= 0) return best;
            }
            // 음모 대상: 부가 음모 우선(격파 트리거가 뜨게).
            if (p.Mode == ChoiceMode.TargetScheme)
            {
                for (int i = 0; i < p.Options.Count; i++)
                    if (p.Options[i].Enabled && !(p.Options[i].Label ?? "").Contains("메인 음모")) return i;
            }
            for (int i = 0; i < p.Options.Count; i++)
                if (p.Options[i].Enabled && !CancelLike(p.Options[i].Label)) return i;
            for (int i = 0; i < p.Options.Count; i++)
                if (p.Options[i].Enabled) return i;
            return -1;
        }

        private static int LastEnabled(ChoicePrompt p)
        {
            for (int i = p.Options.Count - 1; i >= 0; i--)
                if (p.Options[i].Enabled) return i;
            return -1;
        }

        private PaymentResult PayWatch(PaymentRequest r)
        {
            var rec = new PayRec
            {
                Step = Step,
                Title = r.Title ?? "",
                Cost = r.Cost,
                OpenAmount = r.OpenAmount,
                OptionCount = r.Options.Count,
                OptionValue = r.Options.Where(o => o.Value > 0).Sum(o => o.Value)
            };
            var needTypes = new List<string>();
            if (!string.IsNullOrEmpty(r.RequireMix))
            {
                rec.Require = "mix:" + r.RequireMix;
                foreach (char ch in r.RequireMix)
                    needTypes.Add(ch == 'e' ? "energy" : ch == 'm' ? "mental" : "physical");
            }
            else if (r.RequirePhysical)
            {
                rec.Require = "physical:" + r.PhysicalNeeded;
                for (int i = 0; i < r.PhysicalNeeded; i++) needTypes.Add("physical");
            }
            else if (r.RequireEnergy)
            {
                rec.Require = "energy:" + Math.Max(1, r.EnergyNeeded);
                for (int i = 0; i < Math.Max(1, r.EnergyNeeded); i++) needTypes.Add("energy");
            }
            if (needTypes.Count > 0)
            {
                var pool = r.Options.Where(o => o.Value > 0).Select(o => new[] { o.Type, o.Value.ToString() }).ToList();
                var left = pool.Select(x => int.Parse(x[1])).ToList();
                foreach (string t in needTypes)
                {
                    int idx = -1;
                    for (int i = 0; i < pool.Count; i++) if (pool[i][0] == t && left[i] > 0) { idx = i; break; }
                    if (idx < 0) for (int i = 0; i < pool.Count; i++) if (pool[i][0] == "wild" && left[i] > 0) { idx = i; break; }
                    if (idx < 0) { rec.Insufficient = true; break; }
                    left[idx]--;
                }
            }
            else if (!r.OpenAmount && rec.OptionValue < r.Cost)
            {
                rec.Insufficient = true;
            }
            Pays.Add(rec);
            return null; // StubUi 기본 자동 결제 사용
        }
    }

    internal static class Program
    {
        // 42020 캐논볼 = [[엑스포스]] 동료(봉사와 보호 47029처럼 엑스포스+엑스맨 동시 소진 조건용).
        // 마지막 동료는 소진 상태로 깔리므로 캐논볼은 그 앞에 둔다.
        private static readonly string[] BoardAllies = { "01020", "32019", "16047", "27010", "09002", "42020", "03011" };
        private static readonly string[] TraitHeroes =
            { "captain-america", "drs", "thor", "gamora", "cyclops", "cable", "psylocke", "bwid", "spectrum", "spider-woman", "deadpool", "ms-marvel" };

        private static Dictionary<string, string> _ownerHero; // 카드 코드 -> 영웅 키(프리콘 덱 기준)

        public static int Main(string[] args)
        {
            Console.OutputEncoding = Encoding.UTF8;
            string wave = null, outDir = null, kind = "all", codesArg = null, skipFile = null;
            int limit = 0;
            for (int i = 0; i < args.Length; i++)
            {
                switch (args[i])
                {
                    case "--wave": wave = args[++i]; break;
                    case "--out": outDir = args[++i]; break;
                    case "--kind": kind = args[++i]; break;
                    case "--codes": codesArg = args[++i]; break;
                    case "--skip-file": skipFile = args[++i]; break;
                    case "--limit": limit = int.Parse(args[++i]); break;
                }
            }
            if (outDir == null) { Console.WriteLine("--out 필요"); return 2; }
            Directory.CreateDirectory(outDir);

            var skip = new HashSet<string>();
            if (skipFile != null && File.Exists(skipFile))
                foreach (string s in File.ReadAllLines(skipFile))
                    if (!string.IsNullOrWhiteSpace(s)) skip.Add(s.Trim());

            BuildOwnerMap();

            List<CardDef> targets = SelectTargets(wave, kind, codesArg);
            if (limit > 0) targets = targets.Take(limit).ToList();

            string waveTag = wave ?? "all";
            string jsonlPath = Path.Combine(outDir, "wave-" + waveTag + ".jsonl");
            string markerPath = Path.Combine(outDir, "current.txt");
            int done = 0, faults = 0;
            using (var writer = new StreamWriter(jsonlPath, true, new UTF8Encoding(false)))
            {
                foreach (CardDef def in targets)
                {
                    if (skip.Contains(def.Code)) continue;
                    File.WriteAllText(markerPath, def.Code + " " + def.Ko + "\n", new UTF8Encoding(false));
                    CardResult r;
                    try
                    {
                        r = IsEncounter(def) ? SweepEncounter(def) : SweepPlayer(def);
                    }
                    catch (Exception ex)
                    {
                        r = BaseResult(def);
                        r.Verdict = "fault";
                        AddFault(r, "sweep_exception");
                        r.VerdictReason = ex.GetType().Name + ": " + ex.Message;
                    }
                    writer.WriteLine(ToJson(r));
                    writer.Flush();
                    done++;
                    if (r.Verdict == "fault" || r.Verdict == "suspect") faults++;
                    Console.WriteLine(def.Code + " " + def.Ko + " -> " + r.Verdict
                        + (r.Faults.Count > 0 ? " [" + string.Join(",", r.Faults) + "]" : "")
                        + " " + r.VerdictReason);
                }
            }
            File.WriteAllText(markerPath, "", new UTF8Encoding(false));
            Console.WriteLine("wave " + waveTag + ": " + done + "장 검사, fault/suspect " + faults + "장 -> " + jsonlPath);
            return 0;
        }

        // ───────────────────────── 대상 선정

        private static bool IsEncounter(CardDef d)
        {
            if (d.Faction == Faction.Encounter) return true;
            // 플레이어 성향에 섞인 의무/배반(네메시스 등)은 공개 경로로 본다.
            return d.Kind == CardType.Obligation || d.Kind == CardType.Treachery;
        }

        private static List<CardDef> SelectTargets(string wave, string kind, string codesArg)
        {
            IEnumerable<CardDef> q = CardDatabase.All.Values;
            if (codesArg != null)
            {
                var set = new HashSet<string>(codesArg.Split(','));
                q = q.Where(d => set.Contains(d.Code));
            }
            else
            {
                if (wave != null) q = q.Where(d => d.Code.StartsWith(wave, StringComparison.Ordinal));
                // 아이덴티티(히어로/일상 면)와 빌런·메인 음모는 셋업 카드라 손패/공개 검사 대상이 아니다.
                q = q.Where(d => d.Kind != CardType.Hero && d.Kind != CardType.AlterEgo
                                 && d.Kind != CardType.Villain && d.Kind != CardType.MainScheme);
                if (kind == "player") q = q.Where(d => !IsEncounter(d));
                else if (kind == "encounter") q = q.Where(IsEncounter);
            }
            return q.OrderBy(d => d.Code, StringComparer.Ordinal).ToList();
        }

        private static void BuildOwnerMap()
        {
            _ownerHero = new Dictionary<string, string>();
            foreach (HeroDeckInfo h in CardDatabase.HeroDecks)
            {
                foreach (string code in CardDatabase.DeckCards(h.Deck))
                    if (!_ownerHero.ContainsKey(code)) _ownerHero[code] = h.Key;
                if (!string.IsNullOrEmpty(h.Obligation) && !_ownerHero.ContainsKey(h.Obligation))
                    _ownerHero[h.Obligation] = h.Key;
            }
        }

        private static string OwnerHero(CardDef def)
        {
            string hero;
            if (def.Faction == Faction.Hero && _ownerHero.TryGetValue(def.Code, out hero)) return hero;
            return "spider-man";
        }

        private static CardResult BaseResult(CardDef def)
        {
            return new CardResult
            {
                Code = def.Code,
                Ko = def.Ko,
                En = def.En,
                Kind = def.Kind.ToString(),
                Faction = def.Faction.ToString(),
                Wave = def.Code.Length >= 2 ? def.Code.Substring(0, 2) : def.Code,
                Group = IsEncounter(def) ? "encounter" : "player",
                Text = StripTags(def.Text)
            };
        }

        private static string StripTags(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            return Regex.Replace(s, "<[^>]+>", "").Replace("\n", " ").Trim();
        }

        // ───────────────────────── 보드 셋업

        private sealed class Board
        {
            public Game G;
            public SweepUi Ui;
            public Card Target;
            public List<Card> Allies = new List<Card>();
            public Card MinionA, MinionB, SideScheme;
        }

        /// <summary>
        /// 대상이 풍부한 보드: 동료 5명(특성 다양, 일부 피해/소진), 서포트 2, 업그레이드,
        /// 하수인 2(경호·기절/혼란), 부가 음모, 빌런 장착물, 버린 더미, 조우 버린 더미,
        /// 손패 = 대상 카드 + 2자원 카드 9장(에너지/정신/육체 각 3) + 여분 카드 3장.
        /// 대상 카드와 코드/영문명이 겹치는 보드 카드는 뺀다(고유·최대1장 오탐 방지).
        /// </summary>
        private static Board Setup(CardDef def, string heroKey, Form form, bool targetInHand, bool richHand = true)
        {
            var ui = new SweepUi(def.Code, def.Ko);
            var g = new Game(ui.Ui, 4242);
            g.NewGame(new GameSetup("rhino", Difficulty.Normal, "bomb_scare", heroKey));
            var b = new Board { G = g, Ui = ui };

            // 셋업으로 깔린 카드 중 대상과 겹치는 것 제거
            foreach (Card c in g.Play.ToList())
                if (c.Def.Code == def.Code || string.Equals(c.Def.En, def.En, StringComparison.OrdinalIgnoreCase))
                    g.Play.Remove(c);
            if (g.Identity != null)
                g.Identity.Attachments.RemoveAll(c => c.Def.Code == def.Code);

            g.Form = form;
            // 3면 영웅(앤트맨·와스프)의 히어로 형태는 타이니/자이언트 중 하나다.
            // Form만 히어로로 두면 Size=Normal이라 급속 성장(13005, 타이니에서만 제안) 같은
            // 크기 조건 카드가 실제 게임에 없는 상태에서 검사된다 — 타이니로 맞춘다.
            if (form == Form.Hero && g.IsThreeForm) g.Size = HeroSize.Tiny;
            g.Threat = 2;
            if (g.Villain != null) g.Villain.Damage = 3;
            if (g.Identity != null) g.Identity.Damage = 3;

            foreach (string code in BoardAllies)
            {
                CardDef ad = CardDatabase.Get(code);
                if (code == def.Code || string.Equals(ad.En, def.En, StringComparison.OrdinalIgnoreCase)) continue;
                if (g.Play.Any(c => c.Def.Code == code)) continue;
                Card ally = g.NewCard(code);
                ally.Zone = Zone.Play;
                ally.MaxHp = ad.Hp > 0 ? ad.Hp : 3;
                ally.Damage = 1;
                ally.Owner = g.Players[0];
                g.Play.Add(ally);
                b.Allies.Add(ally);
            }
            if (b.Allies.Count > 0) b.Allies[b.Allies.Count - 1].Exhausted = true;

            // [[무기]] 업그레이드를 아이덴티티에 장착(무기 소진 비용 카드용).
            if (g.Identity != null && def.Code != "16046")
            {
                Card weapon = g.NewCard("16046"); // 핸드 캐논 (Tech. Weapon)
                weapon.Zone = Zone.Play;
                weapon.Counters = 2;
                weapon.Owner = g.Players[0];
                g.Play.Add(weapon);
            }
            // 영웅 시그니처 업그레이드/서포트를 깔아 둔다(방패 소진 등 시그니처 의존 카드용).
            HeroDeckInfo hd = CardDatabase.HeroDeck(heroKey);
            if (hd != null)
            {
                int placed = 0;
                foreach (string code in CardDatabase.DeckCards(hd.Deck).Distinct())
                {
                    if (placed >= 6) break;
                    CardDef sd = CardDatabase.Get(code);
                    if (sd.Faction != Faction.Hero) continue;
                    if (sd.Kind != CardType.Upgrade && sd.Kind != CardType.Support) continue;
                    if ((sd.En ?? "").Contains("Form") || (sd.En ?? "").Contains("Shape")) continue; // 형태 카드는 빌런 행동을 바꿔 배터리를 왜곡한다
                    if (code == def.Code || string.Equals(sd.En, def.En, StringComparison.OrdinalIgnoreCase)) continue;
                    if (g.Play.Any(c => c.Def.Code == code)) continue;
                    Card sc = g.NewCard(code);
                    sc.Zone = Zone.Play;
                    sc.Counters = 2;
                    sc.Owner = g.Players[0];
                    g.Play.Add(sc);
                    placed++;
                }
            }

            foreach (string code in new[] { "01092", "01091", "01081" })
            {
                if (code == def.Code) continue;
                if (g.Play.Any(c => c.Def.Code == code)) continue;
                Card c = g.NewCard(code);
                c.Zone = Zone.Play;
                c.Counters = 1;
                c.Owner = g.Players[0];
                g.Play.Add(c);
            }

            b.MinionA = PutMinion(g, "01103");           // 쇼커(경호·강인함 없음)
            if (b.MinionA != null) b.MinionA.Status |= Status.Confused;
            b.MinionB = PutMinion(g, "01102");           // 샌드맨
            if (b.MinionB != null) { b.MinionB.Status |= Status.Stunned; b.MinionB.Damage = 1; }
            // 업그레이드가 장착된 적(장착 적 대상 카드용)
            if (b.MinionA != null && def.Code != "01100")
            {
                Card matt = g.NewCard("01074"); // 영감(업그레이드) — 업그레이드 장착 적 조건용
                matt.Zone = Zone.Play;
                matt.Host = b.MinionA;
                b.MinionA.Attachments.Add(matt);
            }

            Card scheme = g.NewCard("01107");            // 부수고 털고
            scheme.Zone = Zone.Play;
            g.PutSideScheme(scheme, "검사 셋업");
            scheme.Threat = Math.Max(3, scheme.Threat);
            b.SideScheme = scheme;

            if (g.Villain != null && def.Code != "01100")
            {
                Card att = g.NewCard("01100");           // 강화 상아 뿔
                att.Zone = Zone.Play;
                att.Host = g.Villain;
                g.Villain.Attachments.Add(att);
            }

            foreach (string code in new[] { "01011", "01087", "01074", "01088" })
            {
                Card c = g.NewCard(code);
                c.Zone = Zone.Discard;
                g.Discard.Add(c);
            }
            foreach (string code in new[] { "01104", "01186" })
            {
                Card c = g.NewCard(code);
                c.Zone = Zone.EncounterDiscard;
                g.EncounterDiscard.Add(c);
            }
            // 뽑기/탐색 효과가 다양하게 걸리도록 덱 맨 위에 종류별로 얹는다.
            foreach (string code in new[] { "01088", "01074", "01083", "01087" })
            {
                Card c = g.NewCard(code);
                c.Zone = Zone.Deck;
                g.Deck.Insert(0, c);
            }

            g.Hand.Clear();
            if (targetInHand)
            {
                b.Target = g.NewCard(def.Code);
                b.Target.Zone = Zone.Hand;
                b.Target.Owner = g.Players[0];
                g.Hand.Add(b.Target);
            }
            if (richHand)
            {
                foreach (string code in new[] { "01088", "01088", "01088", "01089", "01089", "01089", "01090", "01090", "01090", "01087", "01083", "01074", "32011" })
                {
                    if (code == def.Code && targetInHand) continue;
                    Card c = g.NewCard(code);
                    c.Zone = Zone.Hand;
                    g.Hand.Add(c);
                }
            }
            ui.Prompts.Clear();
            ui.Pays.Clear();
            return b;
        }

        private static Card PutMinion(Game g, string code)
        {
            Card m = g.NewCard(code);
            m.MaxHp = m.Def.Hp > 0 ? m.Def.Hp : 3;
            g.PutMinion(m);
            return m;
        }

        private static string Snapshot(Game g)
        {
            var sb = new StringBuilder();
            sb.Append("villainDmg=").Append(g.Villain != null ? g.Villain.Damage : -1)
              .Append(" threat=").Append(g.Threat)
              .Append(" idDmg=").Append(g.Identity != null ? g.Identity.Damage : -1)
              .Append(" idExh=").Append(g.Identity != null && g.Identity.Exhausted)
              .Append(" form=").Append(g.Form)
              .Append(" deck=").Append(g.Deck.Count)
              .Append(" encDeck=").Append(g.EncounterDeck.Count)
              .Append(" encDiscard=").Append(g.EncounterDiscard.Count)
              .Append(" ended=").Append(g.GameEnded)
              .Append(" idStatus=").Append(g.Identity != null ? (int)g.Identity.Status : -1)
              .Append(" vilStatus=").Append(g.Villain != null ? (int)g.Villain.Status : -1)
              .Append(" heroAtk=").Append(g.HeroAtk)
              .Append(" heroThw=").Append(g.HeroThw);
            sb.Append(" play=").Append(string.Join(",", g.Play.Select(c =>
                c.Def.Code + ":" + c.Damage + ":" + (c.Exhausted ? 1 : 0) + ":" + c.Counters + ":" + (int)c.Status
                + "[" + string.Join("+", c.Attachments.Select(a => a.Def.Code)) + "]")));
            if (g.Identity != null)
                sb.Append(" idAtt=").Append(string.Join(",", g.Identity.Attachments.Select(a => a.Def.Code)));
            if (g.Villain != null)
                sb.Append(" vilAtt=").Append(string.Join(",", g.Villain.Attachments.Select(a => a.Def.Code)));
            sb.Append(" minions=").Append(string.Join(",", g.Minions.Select(c => c.Def.Code + ":" + c.Damage + ":" + (int)c.Status)));
            sb.Append(" schemes=").Append(string.Join(",", g.SideSchemes.Select(c => c.Def.Code + ":" + c.Threat)));
            return sb.ToString();
        }

        private static List<string> LogSince(Game g, int from)
        {
            return g.Log.Skip(Math.Min(from, g.Log.Count)).Take(12).ToList();
        }

        // ───────────────────────── 플레이어 카드

        private static bool HasTimingAbility(CardDef def)
        {
            string t = def.Text ?? "";
            return t.Contains("난입") || t.Contains("반응");
        }

        /// <summary>이벤트 본문이 난입/반응 전용인가(행동 능력이 따로 없는가).</summary>
        private static bool IsTimingOnlyEvent(CardDef def)
        {
            if (def.Kind != CardType.Event) return false;
            string t = StripTags(def.Text);
            bool timing = t.Contains("난입") || t.Contains("반응");
            bool action = t.Contains("행동") || t.Contains("히어로 행동") || t.Contains("일상 행동");
            return timing && !action;
        }

        private static CardResult SweepPlayer(CardDef def)
        {
            CardResult r = BaseResult(def);
            string hero = OwnerHero(def);
            bool played = false;
            bool blockedWithReason = false;
            string bestBlockReason = "";

            foreach (Form form in new[] { Form.Hero, Form.AlterEgo })
            {
                Attempt a = PlayAttempt(def, hero, form, "play-" + form);
                r.Attempts.Add(a);
                if (a.Outcome == "played") played = true;
                if (a.Outcome == "blocked" && !string.IsNullOrEmpty(a.BlockReason))
                {
                    blockedWithReason = true;
                    if (bestBlockReason.Length == 0) bestBlockReason = a.BlockReason;
                }
                CollectFaults(r, a);
                if (played) break;
            }

            // 특성/아이덴티티 조건으로 막혔으면 다른 영웅들로 재시도(오탐 줄이기).
            if (!played && def.Kind != CardType.Resource
                && (bestBlockReason.Contains("특성") || bestBlockReason.Contains("아이덴티티")
                    || bestBlockReason.Contains("히어로") || StripTags(def.Text).Contains("특성을 가졌")))
            {
                foreach (string h in TraitHeroes)
                {
                    if (h == hero) continue;
                    Attempt a = PlayAttempt(def, h, Form.Hero, "play-trait-" + h);
                    r.Attempts.Add(a);
                    if (a.Outcome == "played") { played = true; break; }
                    if (!string.IsNullOrEmpty(a.BlockReason)) bestBlockReason = a.BlockReason;
                }
            }

            bool timing = HasTimingAbility(def);
            string batteryHero = hero;
            if (def.Faction != Faction.Hero)
            {
                string txt = StripTags(def.Text);
                if (txt.Contains("[[신비]]")) batteryHero = "drs";
                else if (txt.Contains("[[비행]]")) batteryHero = "spectrum";
                else if (txt.Contains("[[엑스맨]]")) batteryHero = "cyclops";
                else if (txt.Contains("[[사이오닉]]")) batteryHero = "psylocke";
                else if (txt.Contains("[[어벤져]]")) batteryHero = "captain-america";
                else if (txt.Contains("[[가디언]]")) batteryHero = "gamora";
                else if (txt.Contains("[[아스가르드]]")) batteryHero = "thor";
                else if (txt.Contains("[[스파이]]")) batteryHero = "bwid";
            }
            bool timingOnly = IsTimingOnlyEvent(def);
            bool offered = false;
            if (timing && (timingOnly || !played || def.Kind != CardType.Event))
            {
                // 난입/반응 전용이거나, 플레이는 됐지만 반응 능력이 따로 있는 카드(업그레이드 등)는
                // 타이밍을 만들어 제안이 뜨는지 확인한다.
                List<Attempt> battery = TimingBattery(def, batteryHero, inPlayFirst: !timingOnly && def.Kind != CardType.Event);
                r.Attempts.AddRange(battery);
                offered = battery.Any(a => a.Outcome == "offered");
                foreach (Attempt a in battery) CollectFaults(r, a, battery: true);
            }

            // 판정
            if (r.Faults.Count > 0)
            {
                r.Verdict = "fault";
                r.VerdictReason = string.Join(", ", r.Faults.Distinct());
                return r;
            }
            if (def.Kind == CardType.Resource)
            {
                r.Verdict = timing ? (offered ? "ok" : "timing_uncovered") : "ok";
                r.VerdictReason = "자원 카드(플레이 불가 정상)" + (timing ? ", 타이밍 능력 제안 " + (offered ? "확인" : "미확인") : "");
                return r;
            }
            if (played)
            {
                bool noEffect = r.Attempts.Any(a => a.Outcome == "played" && a.NoVisibleEffect);
                r.Verdict = noEffect ? "review" : "ok";
                r.VerdictReason = noEffect ? "플레이됐으나 보이는 상태 변화 없음(조건부 효과일 수 있음)" : "플레이 성공";
                if (timing && def.Kind != CardType.Event && !offered)
                    r.VerdictReason += "; 반응/난입 제안은 배터리에서 미확인";
                return r;
            }
            if (timingOnly || (timing && bestBlockReason.Contains("난입")))
            {
                if (offered)
                {
                    r.Verdict = "ok";
                    r.VerdictReason = "난입/반응 전용 — 타이밍 배터리에서 제안 확인";
                }
                else if (StripTags(def.Text).Contains("접촉이 장착된")
                         || StripTags(def.Text).Contains("허니 배저가")
                         || StripTags(def.Text).Contains("밤프!가"))
                {
                    r.Verdict = "timing_uncovered";
                    r.VerdictReason = "특정 카드(접촉/허니 배저/밤프) 조건을 배터리가 만들지 못함: " + TriggerSummary(def);
                }
                else if (StripTags(def.Text).Contains("팀업")
                         || StripTags(def.Text).Contains("승리 영역에 부가 음모가 있을 때만"))
                {
                    r.Verdict = "timing_uncovered";
                    r.VerdictReason = "팀업/승리 영역 조건을 배터리가 만들지 못함: " + TriggerSummary(def);
                }
                else if (CoveredTrigger(def))
                {
                    r.Verdict = "suspect";
                    AddFault(r, "offer_missing_suspect");
                    r.VerdictReason = "배터리가 만든 타이밍인데 제안이 뜨지 않음: " + TriggerSummary(def);
                }
                else
                {
                    r.Verdict = "timing_uncovered";
                    r.VerdictReason = "특수 타이밍이라 배터리로 만들지 못함: " + TriggerSummary(def);
                }
                return r;
            }
            if (blockedWithReason)
            {
                r.Verdict = "expected_block";
                r.VerdictReason = bestBlockReason;
                return r;
            }
            r.Verdict = "suspect";
            AddFault(r, "play_failed_no_reason");
            r.VerdictReason = "손패에 남았는데 차단 사유가 없음";
            return r;
        }

        private static void AddFault(CardResult r, string f)
        {
            if (!r.Faults.Contains(f)) r.Faults.Add(f);
        }

        private static void CollectFaults(CardResult r, Attempt a, bool battery = false)
        {
            if (a.Outcome == "exception") AddFault(r, battery ? "battery_exception" : "exception");
            if (a.Outcome == "prompt_loop") AddFault(r, "prompt_loop");
            foreach (PromptRec p in a.Prompts)
            {
                if (p.Stuck) AddFault(r, "prompt_stuck:" + p.Title);
                // 전부 비활성+취소 가능은 막힘이 아니다(기록만 남긴다).
            }
            foreach (PayRec p in a.Pays)
                if (p.Insufficient) AddFault(r, "payment_insufficient:" + p.Title);
        }

        private static Attempt PlayAttempt(CardDef def, string hero, Form form, string label)
        {
            var a = new Attempt { Label = label, Hero = hero, Form = form.ToString() };
            Board b = null;
            try
            {
                b = Setup(def, hero, form, targetInHand: true);
                b.Ui.Step = label;
                a.BlockReason = b.G.PlayBlockReason(b.Target) ?? "";
                string before = Snapshot(b.G);
                int logFrom = b.G.Log.Count;
                b.G.PlayCard(b.Target);
                a.CardLeftHand = !b.G.Hand.Contains(b.Target);
                a.LogTail = LogSince(b.G, logFrom);
                if (a.CardLeftHand)
                {
                    a.Outcome = "played";
                    a.NoVisibleEffect = def.Kind == CardType.Event && Snapshot(b.G) == before;
                    a.Followup = Followup(b, def);
                }
                else
                {
                    a.Outcome = "blocked";
                    if (string.IsNullOrEmpty(a.BlockReason))
                    {
                        // 로그에서 사유로 보이는 마지막 줄을 건진다.
                        string reason = a.LogTail.LastOrDefault(l =>
                            l.Contains("수 없습니다") || l.Contains("없습니다") || l.Contains("취소")
                            || l.Contains("필요") || l.Contains("최대") || l.Contains("전용"));
                        a.BlockReason = reason ?? "";
                    }
                }
            }
            catch (SweepAbort ex)
            {
                a.Outcome = "prompt_loop";
                a.Exception = ex.Message;
            }
            catch (Exception ex)
            {
                a.Outcome = "exception";
                a.Exception = ex.GetType().Name + ": " + ex.Message;
            }
            if (b != null)
            {
                a.Prompts = b.Ui.Prompts;
                a.Pays = b.Ui.Pays;
            }
            return a;
        }

        /// <summary>플레이된 동료/업그레이드/서포트는 발동까지, 동료는 공격/저지까지 해 본다.</summary>
        private static string Followup(Board b, CardDef def)
        {
            var notes = new List<string>();
            try
            {
                bool inPlay = b.G.Play.Contains(b.Target)
                    || b.G.Play.Any(c => c.Attachments.Contains(b.Target))
                    || (b.G.Identity != null && b.G.Identity.Attachments.Contains(b.Target))
                    || (b.G.Villain != null && b.G.Villain.Attachments.Contains(b.Target))
                    || b.G.Minions.Any(c => c.Attachments.Contains(b.Target))
                    || b.G.SideSchemes.Any(c => c.Attachments.Contains(b.Target));
                if (!inPlay) return "플레이 영역에 없음(이벤트/즉시 버림 등)";
                b.Ui.Step = "activate";
                int promptsBefore = b.Ui.Prompts.Count;
                int logFrom = b.G.Log.Count;
                b.G.ActivateCard(b.Target);
                bool didSomething = b.Ui.Prompts.Count > promptsBefore || b.G.Log.Count > logFrom;
                notes.Add("발동 시도: " + (didSomething ? "반응 있음" : "반응 없음(패시브일 수 있음)"));
                if (def.Kind == CardType.Ally && b.G.Play.Contains(b.Target) && !b.Target.Exhausted && !b.G.GameEnded)
                {
                    b.Ui.Step = "ally-attack";
                    b.G.AllyAttack(b.Target);
                    notes.Add("동료 공격 시도 완료");
                }
            }
            catch (SweepAbort ex)
            {
                notes.Add("후속 프롬프트 루프: " + ex.Message);
                throw;
            }
            catch (Exception ex)
            {
                notes.Add("후속 예외: " + ex.GetType().Name + ": " + ex.Message);
                // 후속 예외도 고장으로 기록되게 Attempt 예외로 승격한다.
                throw new InvalidOperationException("followup: " + ex.Message, ex);
            }
            return string.Join("; ", notes);
        }

        // ───────────────────────── 타이밍 배터리

        private static string TriggerSummary(CardDef def)
        {
            string t = StripTags(def.Text);
            int idx = t.IndexOf("난입", StringComparison.Ordinal);
            if (idx < 0) idx = t.IndexOf("반응", StringComparison.Ordinal);
            if (idx < 0) return t.Length > 80 ? t.Substring(0, 80) : t;
            string s = t.Substring(idx);
            return s.Length > 100 ? s.Substring(0, 100) : s;
        }

        /// <summary>배터리가 실제로 만드는 타이밍과 본문 트리거가 겹치는가.</summary>
        private static bool CoveredTrigger(CardDef def)
        {
            string t = StripTags(def.Text);
            string[] covered =
            {
                "공격을 개시", "공격할 때", "공격으로 피해", "피해를 입으려", "피해를 입을",
                "피해 1점 이상", "방어", "암약할 때", "암약을 개시",
                "기본 공격", "기본 저지", "공격한 뒤", "저지한 뒤",
                "동료가 공격", "동료가 저지",
                "카드를 플레이한 뒤", "이벤트를 플레이",
                "형태를 전환", "형태로 전환",
                "하수인이 격파", "적이 격파", "동료가 격파", "동료가 쓰러",
                "부가 음모가 격파", "음모에서 위협이 제거",
                "위협이 놓", "위협을 놓",
                "조우 카드가 공개", "배반 카드가 공개",
                "카드 1장을 뽑", "카드를 뽑은 뒤",
                "버린 뒤", "손패에서 버"
            };
            return covered.Any(c => t.Contains(c));
        }

        private static List<Attempt> TimingBattery(CardDef def, string hero, bool inPlayFirst)
        {
            var attempts = new List<Attempt>();
            attempts.Add(BatteryStep(def, hero, Form.Hero, "battery-villain-attack", inPlayFirst, b =>
            {
                StackEncounter(b.G);
                b.G.EndPlayerPhase();
            }));
            attempts.Add(BatteryStep(def, hero, Form.Hero, "battery-villain-attack-defend", inPlayFirst, b =>
            {
                b.Ui.DefenseStyle = "defend";
                StackEncounter(b.G);
                b.G.EndPlayerPhase();
            }));
            attempts.Add(BatteryStep(def, hero, Form.Hero, "battery-ally-defend", inPlayFirst, b =>
            {
                b.Ui.DefenseStyle = "ally";
                StackEncounter(b.G);
                b.G.EndPlayerPhase();
            }));
            attempts.Add(BatteryStep(def, hero, Form.AlterEgo, "battery-villain-scheme", inPlayFirst, b =>
            {
                StackEncounter(b.G);
                b.G.EndPlayerPhase();
            }));
            attempts.Add(BatteryStep(def, hero, Form.Hero, "battery-hero-scheme", inPlayFirst, b =>
            {
                // 히어로 형태에서 빌런이 암약하는 경우(전진 공개).
                b.G.TestRevealEncounter("01186");
            }));
            attempts.Add(BatteryStep(def, hero, Form.Hero, "battery-player-actions", inPlayFirst, b =>
            {
                Game g = b.G;
                if (g.Identity != null) g.Identity.Status |= Status.Tough;
                if (b.MinionA != null) { b.MinionA.MaxHp = 10; b.MinionA.Damage = 0; } // 첫 기본 공격은 비격파
                if (b.MinionB != null) { b.MinionB.MaxHp = 10; b.MinionB.Damage = 0; }
                b.Ui.Step = "basic-attack"; g.HeroBasicAttack();
                if (g.Identity != null) g.Identity.Exhausted = false;
                if (b.MinionA != null && g.Minions.Contains(b.MinionA))
                    b.MinionA.Damage = Math.Max(0, b.MinionA.MaxHp - 1); // 두 번째 기본 공격으로 격파
                b.Ui.Step = "basic-attack-defeat"; g.HeroBasicAttack();
                if (g.Identity != null) g.Identity.Exhausted = false;
                b.Ui.Step = "basic-thwart"; g.HeroBasicThwart();
                if (b.Allies.Count > 0) { b.Ui.Step = "ally-attack"; g.AllyAttack(b.Allies[0]); }
                if (b.Allies.Count > 1) { b.Ui.Step = "ally-thwart"; g.AllyThwart(b.Allies[1]); }
                Card ev = g.Hand.FirstOrDefault(c => c.Def.Code == "01087");
                if (ev != null) { b.Ui.Step = "play-event"; g.PlayCard(ev); }
                b.Ui.Step = "flip-to-alter"; g.FormChangedThisRound = false; g.FlipForm();
                b.Ui.Step = "flip-to-hero"; g.FormChangedThisRound = false; g.FlipForm();
            }));
            attempts.Add(BatteryStep(def, hero, Form.Hero, "battery-defeats-damage", inPlayFirst, b =>
            {
                Game g = b.G;
                b.Ui.Step = "take-damage";
                if (g.Identity != null) g.DealDamage(g.Identity, 2, false, "검사 배터리");
                b.Ui.Step = "place-threat";
                if (g.MainScheme != null) g.PlaceThreat(g.MainScheme, 2, "검사 배터리");
                b.Ui.Step = "defeat-minion";
                if (b.MinionB != null && g.Minions.Contains(b.MinionB)) g.DealDamage(b.MinionB, 99, false, "검사 배터리");
                b.Ui.Step = "defeat-scheme";
                if (b.SideScheme != null && g.SideSchemes.Contains(b.SideScheme)) g.RemoveThreat(b.SideScheme, 99, "검사 배터리");
                b.Ui.Step = "defeat-ally";
                if (b.Allies.Count > 2 && g.Play.Contains(b.Allies[2])) g.DealDamage(b.Allies[2], 99, false, "검사 배터리");
                b.Ui.Step = "draw-discard";
                g.DrawToHand(2);
                Card extra = g.Hand.FirstOrDefault(c => c.Def.Code == "01074");
                if (extra != null) g.DiscardFromHand(extra);
            }));
            return attempts;
        }

        private static void StackEncounter(Game g)
        {
            // 부스트로 몇 장이 뽑히든 조우 공개가 배반 카드가 되도록 위에 쌓는다.
            for (int i = 0; i < 8; i++)
            {
                Card c = g.NewCard("01188"); // 허를 찔림(부스트 1, 쇄도 없음)
                c.Zone = Zone.EncounterDeck;
                g.EncounterDeck.Insert(0, c);
            }
        }

        private static Attempt BatteryStep(CardDef def, string hero, Form form, string label,
            bool inPlayFirst, Action<Board> act)
        {
            var a = new Attempt { Label = label, Hero = hero, Form = form.ToString() };
            Board b = null;
            try
            {
                b = Setup(def, hero, form, targetInHand: true);
                if (inPlayFirst)
                {
                    // 업그레이드/서포트/동료의 반응 능력은 플레이 영역에서 뜬다.
                    b.Ui.Step = "battery-setup-play";
                    b.G.PlayCard(b.Target);
                    b.Ui.Prompts.Clear();
                    b.Ui.Pays.Clear();
                    b.Ui.OfferedTarget = false;
                    b.Ui.OfferUsed = false;
                    if (b.G.Hand.Contains(b.Target))
                    {
                        a.Outcome = "setup_blocked";
                        a.BlockReason = b.G.PlayBlockReason(b.Target) ?? "";
                        a.Prompts = b.Ui.Prompts; a.Pays = b.Ui.Pays;
                        return a;
                    }
                }
                b.Ui.Step = label;
                int logFrom = b.G.Log.Count;
                act(b);
                a.LogTail = LogSince(b.G, logFrom);
                a.Outcome = b.Ui.OfferedTarget ? "offered" : "not_offered";
                a.CardLeftHand = b.Target == null || !b.G.Hand.Contains(b.Target);
            }
            catch (SweepAbort ex)
            {
                a.Outcome = "prompt_loop";
                a.Exception = ex.Message;
            }
            catch (Exception ex)
            {
                a.Outcome = "exception";
                a.Exception = ex.GetType().Name + ": " + ex.Message;
            }
            if (b != null)
            {
                a.Prompts = b.Ui.Prompts;
                a.Pays = b.Ui.Pays;
            }
            return a;
        }

        // ───────────────────────── 조우 카드

        private static CardResult SweepEncounter(CardDef def)
        {
            CardResult r = BaseResult(def);
            string hero = OwnerHero(def);
            if (def.Faction == Faction.Encounter) hero = "spider-man";

            foreach (Form form in new[] { Form.Hero, Form.AlterEgo })
            {
                Attempt a = EncounterRevealAttempt(def, hero, form);
                r.Attempts.Add(a);
                CollectFaults(r, a);
                if (a.Outcome == "exception") break;
            }

            if (!string.IsNullOrEmpty(def.BoostText))
            {
                Attempt a = EncounterBoostAttempt(def, hero);
                r.Attempts.Add(a);
                CollectFaults(r, a);
            }

            if (r.Faults.Count > 0)
            {
                r.Verdict = "fault";
                r.VerdictReason = string.Join(", ", r.Faults.Distinct());
            }
            else
            {
                r.Verdict = "ok";
                r.VerdictReason = "공개/해결 경로 정상";
            }
            return r;
        }

        private static Attempt EncounterRevealAttempt(CardDef def, string hero, Form form)
        {
            var a = new Attempt { Label = "reveal-" + form, Hero = hero, Form = form.ToString() };
            Board b = null;
            try
            {
                b = Setup(def, hero, form, targetInHand: false);
                b.Ui.Step = a.Label;
                int logFrom = b.G.Log.Count;
                Card revealed = b.G.TestRevealEncounter(def.Code);
                a.LogTail = LogSince(b.G, logFrom);
                a.WhereAfter = WhereIs(b.G, revealed);
                a.Outcome = "revealed";

                // 후속: 하수인 활성화+격파, 부가 음모 격파까지 이어서 본다.
                if (def.Kind == CardType.Minion && revealed != null && b.G.Minions.Contains(revealed)
                    && form == Form.Hero && !b.G.GameEnded)
                {
                    b.Ui.Step = "minion-activation";
                    StackEncounter(b.G);
                    b.G.EndPlayerPhase();
                    a.Followup = "활성화(빌런 페이즈) 완료";
                    if (b.G.Minions.Contains(revealed) && !b.G.GameEnded)
                    {
                        b.Ui.Step = "minion-defeat";
                        b.G.DealDamage(revealed, 99, false, "검사 후속");
                        a.Followup += "; 격파 완료, 위치=" + WhereIs(b.G, revealed);
                    }
                }
                else if (def.Kind == CardType.SideScheme && revealed != null && b.G.SideSchemes.Contains(revealed)
                         && form == Form.Hero && !b.G.GameEnded)
                {
                    b.Ui.Step = "scheme-defeat";
                    b.G.RemoveThreat(revealed, 99, "검사 후속");
                    a.Followup = "부가 음모 격파 완료, 위치=" + WhereIs(b.G, revealed);
                }
            }
            catch (SweepAbort ex)
            {
                a.Outcome = "prompt_loop";
                a.Exception = ex.Message;
            }
            catch (Exception ex)
            {
                a.Outcome = "exception";
                a.Exception = ex.GetType().Name + ": " + ex.Message;
            }
            if (b != null)
            {
                a.Prompts = b.Ui.Prompts;
                a.Pays = b.Ui.Pays;
            }
            return a;
        }

        private static Attempt EncounterBoostAttempt(CardDef def, string hero)
        {
            var a = new Attempt { Label = "boost", Hero = hero, Form = "Hero" };
            Board b = null;
            try
            {
                b = Setup(def, hero, Form.Hero, targetInHand: false);
                b.Ui.Step = "boost";
                Card boost = b.G.NewCard(def.Code);
                boost.Zone = Zone.EncounterDeck;
                b.G.EncounterDeck.Insert(0, boost);
                int logFrom = b.G.Log.Count;
                b.G.DrawBoostCards(1, "검사 부스트", BoostKind.Attack, 2, b.G.Villain);
                b.G.ResolveBoostEffectsPreDamage();
                b.G.ResolveBoostEffects(true);
                a.LogTail = LogSince(b.G, logFrom);
                a.Outcome = "boost_resolved";
                a.WhereAfter = WhereIs(b.G, boost);
            }
            catch (SweepAbort ex)
            {
                a.Outcome = "prompt_loop";
                a.Exception = ex.Message;
            }
            catch (Exception ex)
            {
                a.Outcome = "exception";
                a.Exception = ex.GetType().Name + ": " + ex.Message;
            }
            if (b != null)
            {
                a.Prompts = b.Ui.Prompts;
                a.Pays = b.Ui.Pays;
            }
            return a;
        }

        private static string WhereIs(Game g, Card c)
        {
            if (c == null) return "없음";
            if (g.Minions.Contains(c)) return "하수인 영역";
            if (g.SideSchemes.Contains(c)) return "부가 음모 영역";
            if (g.Play.Contains(c)) return "플레이 영역";
            if (g.Hand.Contains(c)) return "손패";
            if (g.Discard.Contains(c)) return "플레이어 버린 더미";
            if (g.EncounterDiscard.Contains(c)) return "조우 버린 더미";
            if (g.EncounterDeck.Contains(c)) return "조우 덱";
            if (g.Villain != null && g.Villain.Attachments.Contains(c)) return "빌런 장착";
            if (g.Identity != null && g.Identity.Attachments.Contains(c)) return "아이덴티티 장착";
            if (g.Play.Any(x => x.Attachments.Contains(c))) return "동료/서포트 장착";
            if (g.Minions.Any(x => x.Attachments.Contains(c))) return "하수인 장착";
            if (g.SideSchemes.Any(x => x.Attachments.Contains(c))) return "음모 장착";
            return "어디에도 없음(zone=" + c.Zone + ")";
        }

        // ───────────────────────── JSON 출력 (의존성 없이 직접)

        private static string Esc(string s)
        {
            if (s == null) return "";
            var sb = new StringBuilder();
            foreach (char ch in s)
            {
                switch (ch)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default:
                        if (ch < 0x20) sb.Append("\\u").Append(((int)ch).ToString("x4"));
                        else sb.Append(ch);
                        break;
                }
            }
            return sb.ToString();
        }

        private static string Q(string s) { return "\"" + Esc(s) + "\""; }
        private static string Arr(IEnumerable<string> items)
        {
            return "[" + string.Join(",", items.Select(Q)) + "]";
        }

        private static string ToJson(CardResult r)
        {
            var sb = new StringBuilder();
            sb.Append("{");
            sb.Append("\"code\":").Append(Q(r.Code))
              .Append(",\"ko\":").Append(Q(r.Ko))
              .Append(",\"en\":").Append(Q(r.En))
              .Append(",\"kind\":").Append(Q(r.Kind))
              .Append(",\"faction\":").Append(Q(r.Faction))
              .Append(",\"wave\":").Append(Q(r.Wave))
              .Append(",\"group\":").Append(Q(r.Group))
              .Append(",\"verdict\":").Append(Q(r.Verdict))
              .Append(",\"reason\":").Append(Q(r.VerdictReason))
              .Append(",\"faults\":").Append(Arr(r.Faults.Distinct()))
              .Append(",\"text\":").Append(Q(r.Text))
              .Append(",\"attempts\":[");
            for (int i = 0; i < r.Attempts.Count; i++)
            {
                Attempt a = r.Attempts[i];
                if (i > 0) sb.Append(",");
                sb.Append("{\"label\":").Append(Q(a.Label))
                  .Append(",\"hero\":").Append(Q(a.Hero))
                  .Append(",\"form\":").Append(Q(a.Form))
                  .Append(",\"outcome\":").Append(Q(a.Outcome))
                  .Append(",\"blockReason\":").Append(Q(a.BlockReason))
                  .Append(",\"exception\":").Append(Q(a.Exception))
                  .Append(",\"cardLeftHand\":").Append(a.CardLeftHand ? "true" : "false")
                  .Append(",\"noVisibleEffect\":").Append(a.NoVisibleEffect ? "true" : "false")
                  .Append(",\"followup\":").Append(Q(a.Followup))
                  .Append(",\"whereAfter\":").Append(Q(a.WhereAfter))
                  .Append(",\"logTail\":").Append(Arr(a.LogTail))
                  .Append(",\"prompts\":[");
                for (int j = 0; j < a.Prompts.Count; j++)
                {
                    PromptRec p = a.Prompts[j];
                    if (j > 0) sb.Append(",");
                    sb.Append("{\"step\":").Append(Q(p.Step))
                      .Append(",\"title\":").Append(Q(p.Title))
                      .Append(",\"mode\":").Append(Q(p.Mode))
                      .Append(",\"cancelable\":").Append(p.Cancelable ? "true" : "false")
                      .Append(",\"options\":").Append(Arr(p.Options))
                      .Append(",\"optionCodes\":").Append(Arr(p.OptionCodes))
                      .Append(",\"chosen\":").Append(p.Chosen)
                      .Append(",\"offeredTarget\":").Append(p.OfferedTarget ? "true" : "false")
                      .Append(",\"stuck\":").Append(p.Stuck ? "true" : "false")
                      .Append(",\"allDisabled\":").Append(p.AllDisabled ? "true" : "false")
                      .Append("}");
                }
                sb.Append("],\"pays\":[");
                for (int j = 0; j < a.Pays.Count; j++)
                {
                    PayRec p = a.Pays[j];
                    if (j > 0) sb.Append(",");
                    sb.Append("{\"step\":").Append(Q(p.Step))
                      .Append(",\"title\":").Append(Q(p.Title))
                      .Append(",\"cost\":").Append(p.Cost)
                      .Append(",\"openAmount\":").Append(p.OpenAmount ? "true" : "false")
                      .Append(",\"require\":").Append(Q(p.Require))
                      .Append(",\"optionCount\":").Append(p.OptionCount)
                      .Append(",\"optionValue\":").Append(p.OptionValue)
                      .Append(",\"insufficient\":").Append(p.Insufficient ? "true" : "false")
                      .Append("}");
                }
                sb.Append("]}");
            }
            sb.Append("]}");
            return sb.ToString();
        }
    }
}
