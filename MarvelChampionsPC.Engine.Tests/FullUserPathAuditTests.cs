using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// v3.8 — 실제 유저 경로 전수 시뮬레이션 감사.
    ///
    /// 단위 테스트가 엔진 메서드를 직접 부르는 것과 달리, 여기서는 UI가 누르는 것과 **같은 순서**로
    /// 엔진 진입점(PlayCard · ActivateCard · HeroBasicAttack/Thwart · FlipForm · Recover ·
    /// HeroSpecial/AlterEgoSpecial · EndPlayerPhase)만 호출한다.
    ///  · 모든 영웅(35) × 기본 덱 전체 카드를 실제로 내고/발동하고/형태를 바꾼다.
    ///  · 모든 시나리오(28) × 1인·2인으로 조우 드로우·부스트·빌런 활성화·메인 음모 단계 전환·
    ///    격파/승리/패배 경로를 끝까지 밟는다.
    ///  · 예외 · NullRef · 무한 루프(선택 요청 폭주) · 선택지 중복/빈 선택창을 모아 보고한다.
    ///
    /// 결과는 build/FULL_USER_PATH_AUDIT.md 로도 남긴다. 실패는 Check()로 집계하되,
    /// 이미 알려진(베이스라인에 수용한) 항목은 '알려진 문제'로 따로 세어 새 회귀만 빨갛게 만든다.
    /// </summary>
    public static partial class Program
    {
        // ══════════════════════════════════════════════════════════════
        //  감사 기반 구조
        // ══════════════════════════════════════════════════════════════

        private sealed class AuditIssue
        {
            public string Where = "";
            public string Path = "";
            public string Code = "";
            public string Kind = "";
            public string Detail = "";
            public bool Note;
            public int Repeat = 1;
            public string Key => Where + "||" + Path + "||" + Code + "||" + Kind;
            public override string ToString()
            {
                string c = string.IsNullOrEmpty(Code) ? "" : " [" + Code + "]";
                return Where + " → " + Path + c + " — " + Kind + (string.IsNullOrEmpty(Detail) ? "" : ": " + Detail);
            }
        }

        private sealed class AuditLane
        {
            public string Name = "";
            public readonly List<AuditIssue> Issues = new List<AuditIssue>();
            public readonly HashSet<string> PlayedCodes = new HashSet<string>(StringComparer.Ordinal);
            public readonly Dictionary<string, int> PromptKeys = new Dictionary<string, int>(StringComparer.Ordinal);
            public readonly Dictionary<string, string> PromptSamples = new Dictionary<string, string>(StringComparer.Ordinal);
            /// <summary>코드 → 낼 수 없었던 이유(첫 번째). 커버리지 설명에 쓴다.</summary>
            public readonly Dictionary<string, string> BlockedBy = new Dictionary<string, string>(StringComparer.Ordinal);
            public int Games, Turns, Prompts, Payments, HeroRuns, ScenarioRuns;
            public readonly List<int> HeroTurns = new List<int>();

            public void Fail(string where, string path, string code, string kind, string detail)
            {
                Issues.Add(new AuditIssue { Where = where, Path = path, Code = code ?? "", Kind = kind, Detail = detail ?? "" });
            }

            public void Note(string where, string path, string code, string kind, string detail)
            {
                Issues.Add(new AuditIssue { Where = where, Path = path, Code = code ?? "", Kind = kind, Detail = detail ?? "", Note = true });
            }
        }

        /// <summary>감사용 UI — StubUi 에 '사람처럼 고르기'와 폭주 감시를 얹는다.</summary>
        private sealed class AuditSession
        {
            public readonly Game G;
            public readonly StubUi Ui = new StubUi();
            public readonly AuditLane Lane;
            public string Where = "";
            public string Route = "플레이";
            private int _choices;
            private int _pays;
            private string _lastKey = "";
            private int _same;
            public int Seed;
            /// <summary>결제·선택을 가끔 취소해 롤백 경로를 밟는다(실게임 전용).</summary>
            public bool AllowCancel;

            public AuditSession(AuditLane lane, string where, int seed)
            {
                Lane = lane;
                Where = where;
                Seed = seed;
                Ui.Chooser = Choose;
                Ui.PayOverride = Pay;
                G = new Game(Ui, seed);
            }

            public sealed class AuditAbortException : Exception
            {
                public AuditAbortException(string message) : base(message) { }
            }

            private int Choose(ChoicePrompt p)
            {
                if (p == null) return -1;
                if (p.Title == "손패 버림") return -1;   // 선택 버림은 감사 경로에서 건너뜀
                Lane.Prompts++;
                _choices++;

                // 폭주 감시 — 같은 창이 끝없이 반복되면 무한 루프로 본다.
                string key = (p.Title ?? "") + "|" + (p.Message ?? "");
                if (key == _lastKey) _same++; else { _lastKey = key; _same = 0; }
                if (_same > 120)
                    throw new AuditAbortException("선택 요청 무한 반복: '" + (p.Title ?? "") + "' × " + _same);
                if (_choices > 6000)
                    throw new AuditAbortException("선택 요청 폭주: 한 판에서 " + _choices + "회");

                // 선택창 자체의 이상 — 빈 창/중복 문구.
                string sig = (p.Title ?? "") + " :: " + string.Join(" / ", p.Options.Select(o => (o.Label ?? "") + (o.Enabled ? "" : "(잠김)")));
                Lane.PromptKeys[sig] = Lane.PromptKeys.TryGetValue(sig, out int n0) ? n0 + 1 : 1;
                if (!Lane.PromptSamples.ContainsKey(sig)) Lane.PromptSamples[sig] = Where + "/" + Route + " code=" + (p.PreviewCode ?? "");

                // 보드 클릭형(EncounterReveal·TargetEnemy 등)은 선택지 목록이 비어 있는 것이 정상이다.
                // 사용자가 고를 수 있는 '대화상자'만 검사한다.
                bool dialog = p.Mode == ChoiceMode.Dialog && p.PickedCard == null;
                if (p.Options.Count == 0)
                {
                    if (dialog && !p.Cancelable)
                        Lane.Fail(Where, Route, p.PreviewCode, "빈 선택창(취소 불가)", "'" + p.Title + "' mode=" + p.Mode + " — 고를 수 있는 선택지가 없고 취소도 불가");
                    return -1;
                }
                var enabled = new List<int>();
                for (int i = 0; i < p.Options.Count; i++) if (p.Options[i].Enabled) enabled.Add(i);
                if (enabled.Count == 0)
                {
                    if (dialog && !p.Cancelable)
                        Lane.Fail(Where, Route, p.PreviewCode, "빈 선택창(모두 잠김·취소 불가)", "'" + p.Title + "' mode=" + p.Mode);
                    return -1;
                }

                // 취소 버튼과 같은 문구의 선택지(중복) — v3.7 3-3 규칙 위반.
                if (p.Cancelable && p.Mode == ChoiceMode.Dialog)
                {
                    foreach (int i in enabled)
                    {
                        if ((p.Options[i].Label ?? "").Trim() == (p.CancelLabel ?? "").Trim())
                            Lane.Fail(Where, Route, p.Options[i].CardCode ?? p.PreviewCode, "선택지 중복(취소 문구)",
                                "'" + p.Title + "' — '" + p.Options[i].Label + "'");
                    }
                    // 같은 문구의 선택지가 둘 이상(플레이어 구분 없는 경우만).
                    var dup = enabled.GroupBy(i => (p.Options[i].Label ?? "").Trim() + "#" + p.Options[i].PlayerIndex)
                                     .Where(gr => gr.Count() > 1).ToList();
                    foreach (var gr in dup)
                        Lane.Note(Where, Route, p.PreviewCode, "선택지 이름 중복(참고)", "'" + p.Title + "' — '" + gr.Key + "'");
                }

                // 사람처럼: 방어는 '그냥 맞기'를 기본으로, 가끔 영웅/동료가 막는다.
                if (p.Mode == ChoiceMode.Defense)
                {
                    if (_choices % 3 == 0)
                    {
                        foreach (int i in enabled) if ((p.Options[i].Tag as string) == "hero") return i;
                    }
                    foreach (int i in enabled) if ((p.Options[i].Tag as string) == "none") return i;
                    return enabled[enabled.Count - 1];
                }
                // 가끔 취소 — 카드 사용 롤백 경로를 실제로 밟는다(실게임에서만).
                if (AllowCancel && p.Cancelable && p.Options.Count > 1 && (_choices % 17 == 0)) return -1;
                if (AllowCancel && p.Mode == ChoiceMode.Interrupt && p.Cancelable && (_choices % 7 == 0)) return -1;
                return enabled[0];
            }

            private PaymentResult Pay(PaymentRequest r)
            {
                Lane.Payments++;
                _pays++;
                // 13번째 결제는 취소 — '비용을 내지 않고 돌아가는' 경로(실게임에서만).
                if (AllowCancel && _pays % 13 == 0) return new PaymentResult { Cancelled = true };
                return null;   // null 이면 StubUi 의 자동 지불
            }
        }

        private static void AuditTry(AuditSession s, string path, string code, Action action)
        {
            try { action(); }
            catch (AuditSession.AuditAbortException ex) { s.Lane.Fail(s.Where, path, code, "무한 루프/폭주", ex.Message); }
            catch (Exception ex) { s.Lane.Fail(s.Where, path, code, "예외 " + ex.GetType().Name, ex.Message); }
        }

        private static string AuditLogTail(Game g, int n = 4)
        {
            try { return string.Join(" ⏎ ", g.Log.Skip(Math.Max(0, g.Log.Count - n))); }
            catch { return ""; }
        }

        private static readonly HashSet<string> _auditDumped = new HashSet<string>(StringComparer.Ordinal);
        private static void AuditDumpOnce(AuditSession s, Card m)
        {
            string key = s.Where + "|" + (m.Def != null ? m.Def.Code : "");
            if (!_auditDumped.Add(key)) return;
            try
            {
                string dir = AuditBuildDir();
                Directory.CreateDirectory(dir);
                string file = Path.Combine(dir, "audit_dump_" + (m.Def != null ? m.Def.Code : "x") + ".log");
                File.WriteAllText(file, "WHERE " + s.Where + " ROUTE " + s.Route + "\nCARD " + (m.Def != null ? m.Def.Code + " " + m.Def.Ko : "") +
                    " " + m.Damage + "/" + m.MaxHp + " status=" + m.Status + " exhausted=" + m.Exhausted + "\n\n" + string.Join("\n", s.G.Log), Encoding.UTF8);
                Console.WriteLine("    (감사 덤프: " + file + ")");
            }
            catch { }
        }

        private static void AuditInvariants(AuditSession s, string path)
        {
            Game g = s.G;
            try
            {
                if (g.Threat < 0) s.Lane.Fail(s.Where, path, "", "불변식", "위협 음수 " + g.Threat);
                if (!g.GameEnded && g.MainSchemeMax > 0 && g.Threat > g.MainSchemeMax)
                    s.Lane.Fail(s.Where, path, "", "불변식", "위협 " + g.Threat + " > 임계치 " + g.MainSchemeMax);
                foreach (PlayerState p in g.Players)
                {
                    if (p.Identity == null) { s.Lane.Fail(s.Where, path, "", "불변식", "아이덴티티 없음"); continue; }
                    if (p.Identity.Damage > p.Identity.MaxHp && !p.Defeated)
                        s.Lane.Fail(s.Where, path, p.Identity.Def.Code, "불변식", "아이덴티티 피해 초과 " + p.Identity.Damage + "/" + p.Identity.MaxHp);
                    if (p.Identity.MaxHp <= 0) s.Lane.Fail(s.Where, path, p.Identity.Def.Code, "불변식", "MaxHp 0");
                    foreach (Card c in p.Play)
                    {
                        if (c.Def == null) { s.Lane.Fail(s.Where, path, "", "불변식", "플레이 카드 Def null"); continue; }
                        if (c.MaxHp > 0 && c.Damage > c.MaxHp && c.Def.Kind == CardType.Ally && p.Play.Contains(c))
                            s.Lane.Fail(s.Where, path, c.Def.Code, "불변식", "동료 피해 초과 " + c.Damage + "/" + c.MaxHp);
                    }
                }
                if (g.Villain != null && g.Villain.MaxHp > 0 && g.Villain.Damage > g.Villain.MaxHp && !g.GameEnded)
                    s.Lane.Fail(s.Where, path, g.Villain.Def.Code, "불변식", "빌런 피해 초과 " + g.Villain.Damage + "/" + g.Villain.MaxHp + " · " + AuditLogTail(g));
                foreach (Card m in g.Minions)
                    if (m.MaxHp > 0 && m.Damage > m.MaxHp && g.Minions.Contains(m))
                    {
                        s.Lane.Fail(s.Where, path, m.Def.Code, "불변식", "하수인 피해 초과 " + m.Damage + "/" + m.MaxHp + " · " + AuditLogTail(g));
                        AuditDumpOnce(s, m);
                    }
            }
            catch (Exception ex)
            {
                s.Lane.Fail(s.Where, "불변식", "", "예외 " + ex.GetType().Name, ex.Message);
            }
        }

        // ══════════════════════════════════════════════════════════════
        //  영웅 한 턴 — UI 클릭 순서 그대로
        // ══════════════════════════════════════════════════════════════

        private static void AuditAbilityButtons(AuditSession s)
        {
            Game g = s.G;
            if (g.GameEnded || g.Phase != Phase.Player) return;
            PlayerState p = g.Active;
            if (!ReferenceEquals(p, g.Active)) return;
            string hero = g.HeroDef != null ? g.HeroDef.Code : "";
            string alter = g.AlterDef != null ? g.AlterDef.Code : "";
            if (g.Form == Form.Hero)
            {
                switch (hero)
                {
                    case "01010a": case "03001a": case "09001a":
                        AuditTry(s, "능력버튼/히어로", hero, () => g.HeroSpecial()); break;
                    case "21031a": AuditTry(s, "능력버튼/히어로", hero, () => g.MtsBattleMage()); break;
                    case "26001a": AuditTry(s, "능력버튼/히어로", hero, () => g.VisionFlipDensity("밀도 조작")); break;
                    case "25001a": AuditTry(s, "능력버튼/히어로", hero, () => g.ValkyrieSenseDeath()); break;
                    case "29001a": case "29002a":
                        AuditTry(s, "능력버튼/히어로", hero, () => g.IronheartLevelUp()); break;
                    case "29003a":
                        AuditTry(s, "능력버튼/히어로", hero, () => g.IronheartLevelUp());
                        AuditTry(s, "능력버튼/히어로", hero, () => g.IronheartMaximumEfficiency()); break;
                }
            }
            else
            {
                switch (alter)
                {
                    case "01010b": case "05001b": case "06001b": case "09001b": case "10001b":
                    case "17001b": case "18001b": case "16001b": case "16029b": case "28001b":
                    case "29001b": case "29002b": case "29003b": case "31002a":
                        AuditTry(s, "능력버튼/일상", alter, () => g.AlterEgoSpecial()); break;
                    case "01029b": AuditTry(s, "능력버튼/일상", alter, () => g.Futurist()); break;
                    case "21031b": AuditTry(s, "능력버튼/일상", alter, () => g.MtsWarlockCleanse()); break;
                    case "23001b": AuditTry(s, "능력버튼/일상", alter, () => g.WmAlterAction()); break;
                    case "25001b": AuditTry(s, "능력버튼/일상", alter, () => g.ValkyrieNotToday()); break;
                    case "27001b": AuditTry(s, "능력버튼/일상", alter, () => g.SmGhostSpiderAlterAbility()); break;
                }
            }
        }

        /// <summary>한 플레이어의 턴 하나 — 형태/회복 → 능력 → 손패 클릭 → 보드 클릭 → 기본 행동.</summary>
        private static void AuditPlayerTurn(AuditSession s)
        {
            Game g = s.G;
            if (g.GameEnded || g.Phase != Phase.Player) return;
            s.Lane.Turns++;
            PlayerState p = g.Active;
            g.ActiveIndex = p.Index;

            // 1) 변신 · 회복 (버튼)
            if (g.Form == Form.AlterEgo && !p.FormChangedThisRound && p.Identity.Damage <= 2)
                AuditTry(s, "버튼/변신", g.HeroDef.Code, () => g.FlipForm());
            if (g.Form == Form.Hero && !p.FormChangedThisRound && p.Identity.Damage >= 8)
                AuditTry(s, "버튼/변신", g.AlterDef.Code, () => g.FlipForm());
            if (g.Form == Form.AlterEgo && !p.Identity.Exhausted && p.Identity.Damage > 0)
                AuditTry(s, "버튼/회복", g.AlterDef.Code, () => g.Recover());

            // 2) 고유 능력 버튼
            AuditAbilityButtons(s);

            // 3) 손패 클릭 — 자원 카드는 다른 카드의 비용으로만 쓰므로 건너뛴다.
            foreach (Card c in p.Hand.ToList())
            {
                if (g.GameEnded || g.Phase != Phase.Player) break;
                if (c == null || c.Def == null || c.Def.Kind == CardType.Resource) continue;
                if (!p.Hand.Contains(c)) continue;
                AuditTry(s, "손패클릭", c.Def.Code, () =>
                {
                    bool before = p.Hand.Contains(c);
                    g.PlayCard(c);
                    if (before && !p.Hand.Contains(c)) { s.Lane.PlayedCodes.Add(c.Def.Code); }
                });
            }

            // 4) 보드 클릭 — 발동 가능한 카드/동료 행동
            foreach (Card c in p.Play.ToList())
            {
                if (g.GameEnded || g.Phase != Phase.Player) break;
                if (!p.Play.Contains(c) || c.Def == null) continue;
                if (c.Def.Kind == CardType.Ally)
                {
                    if (g.CanActivate(c)) AuditTry(s, "보드클릭/동료능력", c.Def.Code, () => g.ActivateCard(c));
                    else if (!c.Exhausted)
                    {
                        AuditTry(s, "보드클릭/동료행동", c.Def.Code, () =>
                        {
                            if (g.Threat >= 4) g.AllyThwart(c); else g.AllyAttack(c);
                        });
                    }
                    continue;
                }
                if (g.CanActivate(c))
                    AuditTry(s, "보드클릭/발동", c.Def.Code, () => g.ActivateCard(c));
            }

            // 5) 기본 행동
            if (!g.GameEnded && !p.Identity.Exhausted && g.Form == Form.Hero)
            {
                AuditTry(s, "기본행동/공격·저지", g.HeroDef.Code, () =>
                {
                    if (g.Threat >= 5) g.HeroBasicThwart(); else g.HeroBasicAttack();
                });
            }
            else if (!g.GameEnded && !p.Identity.Exhausted && g.Form == Form.AlterEgo)
            {
                AuditTry(s, "기본행동/회복", g.AlterDef.Code, () => g.Recover());
            }

            AuditInvariants(s, "턴" + s.Lane.Turns);
        }

        private static void AuditRunTurns(AuditSession s, int maxTurns, bool endPhase = true)
        {
            Game g = s.G;
            int guard = 0;
            while (!g.GameEnded && guard++ < maxTurns)
            {
                if (g.Phase != Phase.Player) break;
                if (g.Active.Defeated) { if (!g.GameEnded) AuditTry(s, "턴/탈락", "", () => g.EndPlayerPhase()); continue; }
                AuditPlayerTurn(s);
                if (g.GameEnded) break;
                if (g.Phase == Phase.Player && endPhase)
                    AuditTry(s, "턴종료", "", () => g.EndPlayerPhase());
                AuditInvariants(s, "턴종료");
            }
        }

        private static string AuditModuleFor(string scenarioKey)
        {
            ScenarioInfo sc = CardDatabase.Scenario(scenarioKey);
            if (sc == null) return null;
            if (!string.IsNullOrEmpty(sc.Recommend) && CardDatabase.Module(sc.Recommend) != null) return sc.Recommend;
            if (sc.Modules.Count > 0) return sc.Modules[0];
            return null;
        }

        private static AuditSession AuditNew(AuditLane lane, string where, string route, string scenario, string hero, int seed, string hero2 = null, bool allowCancel = false)
        {
            var s = new AuditSession(lane, where, seed);
            s.Route = route;
            s.AllowCancel = allowCancel;
            try
            {
                var setup = new GameSetup(scenario, Difficulty.Normal, AuditModuleFor(scenario), hero);
                if (!string.IsNullOrEmpty(hero2)) { setup.PlayerCount = 2; setup.HeroKey2 = hero2; }
                s.G.NewGame(setup);
                lane.Games++;
            }
            catch (Exception ex)
            {
                lane.Fail(where, route + "/셋업", hero, "예외 " + ex.GetType().Name, ex.Message);
            }
            return s;
        }

        // ══════════════════════════════════════════════════════════════
        //  1) 영웅 35명 × 기본 덱 — 실제 게임 경로
        // ══════════════════════════════════════════════════════════════

        private static void AuditAllHeroes(AuditLane lane)
        {
            int i = 0;
            foreach (HeroDeckInfo h in CardDatabase.HeroDecks)
            {
                // 코어 빌런 3종을 차례로 — 한 시나리오에서 일찍 끝나도 다른 판에서 더 오래 굴러간다.
                foreach (string scenario in new[] { "rhino", "klaw", "ultron" })
                {
                    string where = "영웅/" + h.Key + "/" + scenario;
                    AuditSession s = AuditNew(lane, where, "실게임", scenario, h.Key, 7000 + i * 131 + scenario.Length, null, true);
                    int turnsBefore = lane.Turns;
                    AuditRunTurns(s, 40);
                    lane.HeroRuns++;
                    lane.HeroTurns.Add(lane.Turns - turnsBefore);
                }
                i++;
            }
        }

        // ══════════════════════════════════════════════════════════════
        //  2) 영웅 35명 × 기본 덱 카드 전수 — 카드 한 장씩 실제로 내기/발동
        // ══════════════════════════════════════════════════════════════

        private static List<string> AuditDeckCodes(HeroDeckInfo h)
        {
            var list = new List<string>();
            foreach (string code in CardDatabase.DeckCards(h.Deck))
                if (!list.Contains(code)) list.Add(code);
            foreach (DeckEntry e in DeckRules.Signature(h.Key))
                if (!list.Contains(e.Code)) list.Add(e.Code);
            if (!string.IsNullOrEmpty(h.Hero) && !list.Contains(h.Hero)) list.Add(h.Hero);
            if (!string.IsNullOrEmpty(h.Alter) && !list.Contains(h.Alter)) list.Add(h.Alter);
            if (!string.IsNullOrEmpty(h.Obligation) && !list.Contains(h.Obligation)) list.Add(h.Obligation);
            return list;
        }

        /// <summary>손패에 대상 카드 + 자원 카드 10장을 채운다(유저가 카드를 클릭할 수 있는 상태).</summary>
        private static Card AuditSeedHand(Game g, string code)
        {
            foreach (Card c in g.Hand.ToList()) g.DiscardFromHand(c);
            var res = new[] { "01088", "01089", "01090", "01088", "01089", "01090", "01088", "01089", "01090", "01088" };
            foreach (string r in res)
            {
                Card rc = g.NewCard(r);
                rc.Zone = Zone.Hand;
                g.Hand.Add(rc);
            }
            Card card = g.NewCard(code);
            card.Zone = Zone.Hand;
            g.Hand.Add(card);
            return card;
        }

        /// <summary>카드 한 장을 새 판에서 실제로 내고(두 형태) 발동까지 눌러 본다.</summary>
        private static bool AuditOneCard(AuditLane lane, string heroKey, string code, string where, int seed)
        {
            bool anyPlayed = false;
            if (!CardDatabase.All.TryGetValue(code, out CardDef def)) return false;
            if (def.Kind == CardType.Resource) return false;      // 자원 카드는 비용으로만 쓴다
            for (int form = 0; form < 2; form++)
            {
                string route = form == 0 ? "일상형태" : "히어로형태";
                AuditSession s = AuditNew(lane, where, route, "rhino", heroKey, seed + form * 7919);
                Game g = s.G;
                if (g.GameEnded) continue;
                if (form == 1 && g.Form != Form.Hero)
                {
                    AuditTry(s, "변신", g.HeroDef.Code, () => g.FlipForm());
                    // 변신이 막힌 판(꽁꽁 묶인 등)은 형태를 직접 맞춰 카드 자체를 검사한다.
                    if (g.Form != Form.Hero) g.Form = Form.Hero;
                }
                if (g.Form != (form == 0 ? Form.AlterEgo : Form.Hero))
                {
                    if (form == 0) g.Form = Form.AlterEgo; else continue;
                }

                Card card = AuditSeedHand(g, code);
                // 인쇄된 '~이 있을 때만' 조건 카드는 전제 카드를 함께 놓아 실제 효과까지 밟는다.
                AuditSeedPrereq(g, code);
                string block = null;
                try { block = g.PlayBlockReason(card); }
                catch (Exception ex) { s.Lane.Fail(where, route + "/낼수있나", code, "예외 " + ex.GetType().Name, ex.Message); continue; }
                if (block != null)
                {
                    // 규칙상 낼 수 없는 상태(형태·특성·한도·난입 전용) — 정상. 이유를 모아 둔다.
                    if (!lane.BlockedBy.ContainsKey(code)) lane.BlockedBy[code] = block;
                    continue;
                }
                bool wasInHand = g.Hand.Contains(card);
                int logBefore = g.Log.Count;
                AuditTry(s, route + "/카드내기", code, () => g.PlayCard(card));
                if (g.GameEnded) continue;
                // 손으로 되돌아오는 카드(미즈 마블 '형태 유전' 등)도 '냈다'로 센다 — 로그에 카드 이름이 남는다.
                bool left = wasInHand && !g.Hand.Contains(card);
                bool logged = g.Log.Count > logBefore && g.Log.Skip(logBefore).Any(l => (def.Ko ?? "").Length > 0 && l.Contains(def.Ko));
                if (left || logged) { lane.PlayedCodes.Add(code); anyPlayed = true; }

                // 플레이 영역에 남았다면 클릭 발동도 해 본다(두 번 눌러 소진/제한 확인).
                Card inPlay = g.Play.FirstOrDefault(x => x.Def != null && x.Def.Code == code);
                if (inPlay != null)
                {
                    bool can = false;
                    try { can = g.CanActivate(inPlay); }
                    catch (Exception ex) { s.Lane.Fail(where, route + "/발동가능", code, "예외 " + ex.GetType().Name, ex.Message); continue; }
                    if (can)
                    {
                        AuditTry(s, route + "/발동", code, () => g.ActivateCard(inPlay));
                        AuditTry(s, route + "/발동2", code, () => g.ActivateCard(inPlay));
                    }
                }
                AuditInvariants(s, route);
            }
            return anyPlayed;
        }

        private static void AuditSeedPrereq(Game g, string code)
        {
            string[] needed;
            switch (code)
            {
                case "03006": needed = new[] { "03009" }; break;                 // 방패 던지기 ← 캡틴 아메리카의 방패
                case "16020": case "16048": needed = new[] { "16047", "16019" }; break; // 팀업 ← 그루트 + 로켓
                case "17005": needed = new[] { "17007" }; break;                 // 슬라이딩 사격 ← 엘리먼트 건
                default: return;
            }
            foreach (string n in needed)
            {
                if (g.Play.Any(x => x.Def != null && x.Def.Code == n)) continue;
                Card c = g.NewCard(n);
                c.Zone = Zone.Play;
                g.Play.Add(c);
                g.InitEntryCounters(c);
            }
        }

        private static void AuditEveryDeckCard(AuditLane lane)
        {
            int heroIdx = 0;
            foreach (HeroDeckInfo h in CardDatabase.HeroDecks)
            {
                List<string> codes = AuditDeckCodes(h);
                foreach (string code in codes)
                {
                    string where = "카드/" + h.Key + "/" + code;
                    AuditOneCard(lane, h.Key, code, where, 9000 + heroIdx * 97 + (code.GetHashCode() & 1023));
                }
                heroIdx++;
            }
        }

        /// <summary>덱 빌딩 풀 전체(성향·공용) — 기본 덱에 없는 카드도 커스텀 덱으로 낼 수 있다.</summary>
        private static void AuditAllPlayerCards(AuditLane lane)
        {
            string HeroFor(Faction f)
            {
                switch (f)
                {
                    case Faction.Justice: return "spider-man";
                    case Faction.Leadership: return "captain-marvel";
                    case Faction.Aggression: return "she-hulk";
                    case Faction.Protection: return "black-panther";
                    default: return "spider-man";     // 기본(Basic)
                }
            }
            int i = 0;
            foreach (var kv in CardDatabase.All.OrderBy(x => x.Key, StringComparer.Ordinal))
            {
                CardDef d = kv.Value;
                if (d.Kind != CardType.Ally && d.Kind != CardType.Event && d.Kind != CardType.Upgrade && d.Kind != CardType.Support) continue;
                if (d.Faction != Faction.Justice && d.Faction != Faction.Leadership && d.Faction != Faction.Aggression &&
                    d.Faction != Faction.Protection && d.Faction != Faction.Basic) continue;
                string hero = HeroFor(d.Faction);
                string where = "풀/" + d.Code;
                bool ok = AuditOneCard(lane, hero, d.Code, where, 12000 + i * 53);
                // 특성 조건([[신비]] 등)으로 막힌 카드는 그 특성을 가진 영웅으로 한 번 더 시도한다.
                if (!ok && lane.BlockedBy.TryGetValue(d.Code, out string why) && why.IndexOf("특성", StringComparison.Ordinal) >= 0)
                {
                    foreach (string alt in new[] { "drs", "captain-america", "groot", "thor", "bwid", "spectrum", "nova", "ms-marvel", "black-panther" })
                        if (AuditOneCard(lane, alt, d.Code, where + "/" + alt, 12000 + i * 53 + 31)) break;
                }
                i++;
            }
        }

        // ══════════════════════════════════════════════════════════════
        //  3) 고유(◆)·플레이어당 최대 1장 — 두 번째 장이 막히는가
        // ══════════════════════════════════════════════════════════════

        private static void AuditUniqueLimits(AuditLane lane)
        {
            foreach (HeroDeckInfo h in CardDatabase.HeroDecks)
            {
                foreach (string code in AuditDeckCodes(h))
                {
                    if (!CardDatabase.All.TryGetValue(code, out CardDef def)) continue;
                    if (!def.Unique && !def.MaxOnePerPlayer) continue;
                    string where = "고유/" + h.Key + "/" + code;
                    AuditSession s = AuditNew(lane, where, "중복플레이", "rhino", h.Key, 3300 + code.GetHashCode() % 9000);
                    Game g = s.G;
                    if (g.GameEnded) continue;
                    if (g.Form != Form.Hero) AuditTry(s, "변신", g.HeroDef.Code, () => g.FlipForm());
                    Card first = AuditSeedHand(g, code);
                    string block1 = null;
                    try { block1 = g.PlayBlockReason(first); } catch (Exception ex) { s.Lane.Fail(where, "첫장", code, "예외 " + ex.GetType().Name, ex.Message); continue; }
                    if (block1 != null) continue;
                    AuditTry(s, "첫장/카드내기", code, () => g.PlayCard(first));
                    if (g.GameEnded || g.Hand.Contains(first)) continue;

                    Card second = AuditSeedHand(g, code);
                    string block2 = null;
                    try { block2 = g.PlayBlockReason(second); } catch (Exception ex) { s.Lane.Fail(where, "둘째장", code, "예외 " + ex.GetType().Name, ex.Message); continue; }
                    if (block2 == null)
                    {
                        AuditTry(s, "둘째장/카드내기", code, () => g.PlayCard(second));
                        int count = g.Play.Count(x => x.Def != null && x.Def.Code == code);
                        if (count > 1)
                            s.Lane.Fail(where, "중복", code, "고유/1장 제한 위반",
                                (def.Unique ? "고유 " : "") + (def.MaxOnePerPlayer ? "플레이어당 1장 " : "") + "— 플레이 영역에 " + count + "장");
                    }
                }
            }
        }

        // ══════════════════════════════════════════════════════════════
        //  4) 시나리오 28종 × 1인·2인 — 실게임 + 격파 + 음모 완료 + 패배
        // ══════════════════════════════════════════════════════════════

        private static void AuditAllScenarios(AuditLane lane)
        {
            int idx = 0;
            var heroes = CardDatabase.HeroDecks;
            foreach (ScenarioInfo sc in CardDatabase.Scenarios)
            {
                string heroA = heroes[idx % heroes.Count].Key;
                string heroB = heroes[(idx * 7 + 13) % heroes.Count].Key;
                if (heroB == heroA) heroB = heroes[(idx * 7 + 14) % heroes.Count].Key;
                idx++;
                for (int players = 1; players <= 2; players++)
                {
                    string where = "시나리오/" + sc.Key + (players == 2 ? "/2인" : "/1인");
                    lane.ScenarioRuns++;

                    // (a) 실게임 — 조우 드로우·부스트·빌런 활성화·음모 진행을 그대로 밟는다.
                    AuditSession a = AuditNew(lane, where, "실게임", sc.Key, heroA, 5500 + idx * 41 + players, players == 2 ? heroB : null, true);
                    AuditRunTurns(a, players == 2 ? 60 : 40);

                    // (b) 격파 — 빌런을 실제 공격으로 쓰러뜨려 단계 전환/승리 경로.
                    AuditSession b = AuditNew(lane, where, "격파/승리", sc.Key, heroA, 6600 + idx * 41 + players, players == 2 ? heroB : null);
                    AuditKillRoute(b);

                    // (c) 메인 음모 완료 — lose 단계면 패배, 아니면 다음 단계 전환.
                    AuditSession c = AuditNew(lane, where, "음모완료", sc.Key, heroA, 7700 + idx * 41 + players, players == 2 ? heroB : null);
                    AuditSchemeRoute(c);

                    // (d) 패배 — 아이덴티티가 쓰러지는 경로.
                    AuditSession d = AuditNew(lane, where, "패배", sc.Key, heroA, 8800 + idx * 41 + players, players == 2 ? heroB : null);
                    AuditDefeatRoute(d, players == 2);
                }
            }
        }

        /// <summary>격파 경로가 한 번에 끝나지 않는 특수 시나리오(격파가 승리가 아니라 단계/교체).</summary>
        private static bool AuditKillRouteIsSpecial(Game g)
        {
            string key = g.Scenario != null ? g.Scenario.Key : "";
            switch (key)
            {
                case "sinister_six":      // 6명 중 한 명만 격파 — 전원 격파 뒤 음모로 승리
                case "collector1":        // 수집품(빌런 면) 교체
                case "collector2":        // 박물관 탈출 — 무한 체력 면
                case "hela":              // 부상 면(체력 없음)
                case "kang":              // 시간대 분리
                case "tower_defense":     // 두 빌런 동시
                case "wrecking_crew":     // 4명 동시
                case "venom_goblin":      // 글라이더 카운터
                    return true;
                default:
                    return g.Villain != null && g.Villain.NoHitPoints;
            }
        }

        /// <summary>
        /// 격파 경로 진행 상태 서명 — 빌런이 되살아나는 특수 시나리오(아포칼립스·바트록·
        /// M.O.D.O.K.·제모 등)는 빌런 피해만 보면 제자리로 보이지만, 부가 음모 사슬·메인 위협·
        /// 카운터·환경이 한 단계씩 진행된다. 서명이 그대로일 때만 '막혔다'고 본다.
        /// </summary>
        private static string AuditKillSignature(Game g)
        {
            var sb = new StringBuilder();
            sb.Append(g.VillainStage).Append('/').Append(g.MainStageIndex).Append('/').Append(g.Threat).Append('|');
            if (g.Villain != null && g.Villain.Def != null)
                sb.Append(g.Villain.Def.Code).Append(':').Append(g.Villain.Damage).Append('|');
            foreach (Card v in g.CrewVillains)
                if (v != null && v.Def != null) sb.Append(v.Def.Code).Append(':').Append(v.Damage).Append(',');
            sb.Append('|');
            foreach (Card sc in g.SideSchemes)
                if (sc != null && sc.Def != null) sb.Append(sc.Def.Code).Append(':').Append(sc.Threat).Append(',');
            sb.Append('|');
            foreach (Card m in g.Minions)
                if (m != null && m.Def != null) sb.Append(m.Def.Code).Append(':').Append(m.Damage).Append(',');
            sb.Append('|');
            foreach (Card c in g.AllPlay)
                if (c != null && c.Def != null) sb.Append(c.Def.Code).Append(':').Append(c.Counters).Append(',');
            sb.Append('|').Append(g.VictoryDisplay.Count);
            if (g.Villain != null)
                foreach (Card a in g.Villain.Attachments)
                    if (a != null && a.Def != null) sb.Append('|').Append(a.Def.Code).Append(':').Append(a.Counters);
            return sb.ToString();
        }

        private static void AuditKillRoute(AuditSession s)
        {
            Game g = s.G;
            if (g.GameEnded) return;
            int steps = 0;
            string prevSignature = null;
            int sameSignature = 0;
            // 특수 승리 조건은 여러 번의 격파·음모 정리를 거쳐야 닿는다
            // (구금실 4곳 소진, 바트록 음모 3단계 위협 제거, 스파이럴 쇼 덱 순환 등).
            while (!g.GameEnded && steps++ < 40)
            {
                if (g.Villain == null) break;

                // 바론 제모 — 비밀 카운터를 격파로 모두 제거한 뒤 고발(2A)로 진행해야
                // 가면 벗음 면이 되어 격파로 승리할 수 있다(1B에서는 되살아난다).
                if (g.Scenario != null && g.Scenario.Key == "baron_zemo"
                    && g.MainScheme != null && g.MainScheme.Def != null && g.MainScheme.Def.Code == "50167b"
                    && !g.AllPlay.Any(c => c != null && c.Def != null
                        && (c.Def.Code == "50181a" || c.Def.Code == "50182a" || c.Def.Code == "50183a")
                        && c.Counters > 0))
                {
                    AuditTry(s, "격파/고발", "50168b", () => g.AdvanceMainScheme());
                    if (g.GameEnded) break;
                }

                // 킹핀 — 1면은 피해 면역이라 대중의 지지 카운터(하수인 격파로 쌓임)가
                //  차야 뒤집힌다. 격파 경로에서는 카운터를 채워 빌런 단계 시작 판정을 밟는다.
                if (g.Scenario != null && g.Scenario.Key == "kingpin")
                {
                    Card support = g.AllPlay.FirstOrDefault(c => c != null && c.Def != null && c.Def.Code == "60163a");
                    if (support != null)
                    {
                        support.Counters = Math.Max(support.Counters, 2 * g.PlayerCount + 2);
                        AuditTry(s, "격파/대중의지지", "60163a", () => g.W113VillainPhaseBegin());
                        if (g.GameEnded) break;
                    }
                }

                // 하수인부터 정리(유저가 클릭하는 순서와 같다) — 경호뿐 아니라
                // 프렐레이트(아포칼립스 음모 위협 제거 차단)·썬더볼트(승리 영역 조건)도 포함한다.
                foreach (Card m in g.Minions.ToList())
                {
                    if (g.GameEnded) break;
                    if (!g.Minions.Contains(m)) continue;
                    AuditTry(s, "격파/하수인정리", m.Def != null ? m.Def.Code : "", () =>
                    {
                        if (g.Form != Form.Hero) g.FlipForm();
                        g.Identity.Exhausted = false;
                        g.Identity.Status = Status.None;
                        m.Status = Status.None;
                        m.Damage = Math.Max(0, m.MaxHp - 1);
                        g.AttackBoost = 99;
                        g.HeroAttackTarget(m);
                    });
                    // 기본 공격이 막힌 하수인은 엔진 피해 경로로 격파까지 확인한다.
                    if (!g.GameEnded && g.Minions.Contains(m) && m.MaxHp > 0 && m.Damage < m.MaxHp)
                        AuditTry(s, "격파/하수인엔진피해", m.Def != null ? m.Def.Code : "",
                            () => g.DealDamage(m, m.MaxHp + 10, true, "감사 시뮬레이션", false));
                }
                if (g.GameEnded || g.Villain == null) break;

                // 다중 빌런(네 기사 등)은 체력이 남은 빌런을 돌아가며 공격한다 —
                // 한 명만 때리면 '다른 빌런 체력이 남아 격파 불가'에서 멈춘다.
                Card villain = g.CrewVillains.FirstOrDefault(v => v != null && v.MaxHp > 0 && v.Damage < v.MaxHp)
                               ?? g.Villain;
                if (villain == null) break;
                string code = villain.Def != null ? villain.Def.Code : "";
                // 부가 음모가 빌런을 피해에서 보호하는 규칙(타노스 생크추어리 · 로키 분신 · 레드 하우스) —
                // 유저가 먼저 저지하듯 음모 위협을 제거한다.
                foreach (Card scheme in g.SideSchemes.ToList())
                {
                    if (g.GameEnded || scheme == null) break;
                    AuditTry(s, "격파/음모정리", scheme.Def != null ? scheme.Def.Code : "", () => g.RemoveThreat(scheme, 999, "감사 시뮬레이션"));
                }
                if (g.GameEnded) break;
                // 음모 정리로 빌런이 바뀌었을 수 있다(스파이럴 궁지 전환 등) — 대상을 다시 고른다.
                villain = g.CrewVillains.FirstOrDefault(v => v != null && v.MaxHp > 0 && v.Damage < v.MaxHp)
                          ?? g.Villain;
                if (villain == null) break;
                code = villain.Def != null ? villain.Def.Code : "";
                // 기본 공격으로 마무리 — 공격이 막히면(폼·기절) 상태를 풀고 엔진 격파 경로로 넘어간다.
                AuditTry(s, "격파/공격", code, () =>
                {
                    if (g.Form != Form.Hero) g.FlipForm();
                    g.Identity.Exhausted = false;
                    g.Identity.Status = Status.None;
                    villain.Status = Status.None;     // 강인함 등 상태 카드가 피해를 먹지 않게(유저는 두 번 공격한다)
                    // 웨이브10 리더 II/IV: 공개된 단계 동안 피해 면역 — 단계 경과를 시뮬레이션해 해제한다.
                    g.W102EndOfPhase(); g.W103EndOfPhase(); g.W104EndOfPhase();
                    g.AttackBoost = 99;
                    if (villain.MaxHp > 0) villain.Damage = Math.Max(0, villain.MaxHp - 1);
                    g.HeroAttackTarget(villain);
                });
                // VillainDefeated()는 활성 빌런(g.Villain) 대상이라 그 경우에만 부른다.
                if (!g.GameEnded && ReferenceEquals(g.Villain, villain) && villain.Damage >= villain.MaxHp && villain.MaxHp > 0 && !villain.NoHitPoints)
                    AuditTry(s, "격파/엔진", code, () => g.VillainDefeated());
                // 기본 공격이 막힌 경우(경호·보호 효과 등) — 엔진 피해 경로로 격파까지 확인한다.
                if (!g.GameEnded && villain.Damage < villain.MaxHp && villain.MaxHp > 0 && !villain.NoHitPoints
                    && (ReferenceEquals(g.Villain, villain) || g.CrewVillains.Contains(villain)))
                    AuditTry(s, "격파/엔진피해", code, () => g.DealDamage(villain, villain.MaxHp + 10, true, "감사 시뮬레이션", false));
                // 한 번에 끝나지 않는 특수 격파면 음모 완료 경로까지 이어서 확인한다.
                if (!g.GameEnded && AuditKillRouteIsSpecial(g) && steps >= 6)
                {
                    AuditSchemeRoute(s);
                    break;
                }
                AuditInvariants(s, "격파" + steps);
                // 진행 서명이 두 번 연속 그대로면 정말 막힌 것이다.
                string signature = AuditKillSignature(g);
                if (signature == prevSignature) { if (++sameSignature >= 2) break; }
                else { prevSignature = signature; sameSignature = 0; }
            }
            if (!g.GameEnded)
            {
                string detail = steps + "회 시도 후에도 게임이 끝나지 않음 (단계 " + g.VillainStage + ", 빌런 " +
                                (g.Villain != null && g.Villain.Def != null ? g.Villain.Def.Code : "-") + ")";
                if (AuditKillRouteIsSpecial(g)) s.Lane.Note(s.Where, "격파/승리", "", "특수 격파 규칙(참고)", detail);
                else s.Lane.Fail(s.Where, "격파/승리", "", "경로 미완료", detail);
            }
        }

        private static void AuditSchemeRoute(AuditSession s)
        {
            Game g = s.G;
            if (g.GameEnded) return;

            // 프로젝트 와이드어웨이크(32087b)는 임계치가 없는 단일 단계다 — 위협이
            // 5[per_hero] 이상이면 강제 반응으로 뒷면 카드를 '무관용 작전' 아래에 놓고
            // 위협 5[per_hero]를 제거한다. 단계 전환이 아니라 이 반응을 검증한다.
            if (g.MainScheme != null && g.MainScheme.Def != null && g.MainScheme.Def.Code == "32087b")
            {
                int need = 5 * Math.Max(1, g.PlayerCount);
                Card zeroTol = g.SideSchemes.FirstOrDefault(x => x != null && x.Def != null && x.Def.Code == "32104");
                int underBefore = zeroTol != null ? zeroTol.Counters : -1;
                AuditTry(s, "음모완료/센티넬의밤", "32087b", () =>
                {
                    g.Threat = need - 1;
                    g.PlaceThreat(g.MainScheme, 1, "감사 시뮬레이션");
                });
                bool removed = g.Threat <= 0;
                bool tucked = zeroTol == null || zeroTol.Counters > underBefore;
                if (!g.GameEnded && !(removed && tucked))
                    s.Lane.Fail(s.Where, "음모완료/센티넬의밤", "32087b", "강제 반응 미발동",
                        "위협 " + need + " 도달 후 위협 " + g.Threat + " · 무관용 작전 아래 " +
                        underBefore + "→" + (zeroTol != null ? zeroTol.Counters : -1));
                AuditInvariants(s, "음모완료/센티넬의밤");
                return;
            }
            int steps = 0;
            int stuck = 0;
            while (!g.GameEnded && steps++ < 12)
            {
                if (g.MainScheme == null) break;
                int stageBefore = g.MainStageIndex;
                bool loseStage = g.CurrentMainStage != null && g.CurrentMainStage.Lose;
                string code = g.MainScheme.Def != null ? g.MainScheme.Def.Code : "";
                string tail = AuditLogTail(g, 2);
                AuditTry(s, "음모완료/위협", code, () =>
                {
                    g.Threat = Math.Max(0, g.MainSchemeMax - 1);
                    g.PlaceThreat(g.MainScheme, 1, "감사 시뮬레이션");
                });
                if (loseStage && !g.GameEnded)
                {
                    // 난입·방지 선택으로 위협이 상쇄됐을 수 있다 — 몇 번 더 시도한다.
                    if (++stuck >= 4)
                        s.Lane.Fail(s.Where, "음모완료/패배단계", code, "패배 조건 미발동",
                            "단계 " + code + " lose=true 인데 게임이 패배로 끝나지 않음 · " + tail);
                }
                else if (!loseStage && !g.GameEnded && g.MainStageIndex == stageBefore)
                {
                    // 마고그(39002b)는 완료 대신 챔피언 평점 +2[per_hero]·위협 전부 제거라
                    // 단계가 바뀌지 않는다 — 위협이 비워졌으면 난입이 해결된 것으로 본다
                    // (반복하면 챔피언 평점 10[per_hero]에서 패배로 끝난다).
                    bool magogInterrupt = code == "39002b" && g.Threat < g.MainSchemeMax;
                    if (!magogInterrupt && !g.IsVenomGoblin && !g.IsTowerDefense && ++stuck >= 4)
                        s.Lane.Fail(s.Where, "음모완료/단계전환", code, "단계 전환 없음",
                            "임계치 " + g.MainSchemeMax + " 도달 후에도 음모가 바뀌지 않음 · " + tail);
                }
                else stuck = 0;
                AuditInvariants(s, "음모완료" + steps);
            }
        }

        private static void AuditDefeatRoute(AuditSession s, bool duo)
        {
            Game g = s.G;
            if (g.GameEnded) return;
            for (int i = 0; i < g.Players.Count; i++)
            {
                if (g.GameEnded) break;
                PlayerState p = g.Players[i];
                g.ActiveIndex = i;
                string code = p.Identity != null && p.Identity.Def != null ? p.Identity.Def.Code : "";
                // 난입·방어로 피해가 상쇄되지 않도록 큰 피해를 직접 준다(엔진 피해 경로 그대로).
                // 거짓의 신(55033b)처럼 격파를 대체하는 강제 난입이 있으면 체력 1로 되돌아오므로,
                // 게임이 끝날 때까지 반복한다(세계들의 충돌 위협이 차면 패배한다).
                for (int attempt = 0; attempt < 4 && !g.GameEnded && !p.Defeated; attempt++)
                {
                    AuditTry(s, "패배/아이덴티티", code, () =>
                    {
                        p.Identity.Damage = Math.Max(0, p.Identity.MaxHp - 1);
                        g.DealDamage(p.Identity, 999, false, "감사 시뮬레이션", false);
                    });
                }
                AuditInvariants(s, "패배" + i);
                if (!duo && !g.GameEnded)
                    s.Lane.Fail(s.Where, "패배/1인", code, "패배 미발동", "체력을 0으로 만들었는데 게임이 끝나지 않음");
            }
            if (duo && !g.GameEnded)
                s.Lane.Fail(s.Where, "패배/2인", "", "패배 미발동", "두 플레이어가 모두 쓰러졌는데 게임이 끝나지 않음");
            if (g.GameEnded && g.PlayerWon)
                s.Lane.Fail(s.Where, "패배/결과", "", "결과 오류", "패배 경로에서 승리로 기록됨");
        }

        // ══════════════════════════════════════════════════════════════
        //  실행 진입점
        // ══════════════════════════════════════════════════════════════

        private static void FullUserPathAudit(StubUi ui)
        {
            Section("v3.8 — 실제 유저 경로 전수 감사 (영웅 35 × 덱 전수 · 시나리오 28 × 1·2인)");

            var all = new AuditLane { Name = "전체" };
            var sw = System.Diagnostics.Stopwatch.StartNew();

            var lanes = new List<AuditLane>();
            void RunLane(string name, Action<AuditLane> body)
            {
                var lane = new AuditLane { Name = name };
                try { body(lane); }
                catch (Exception ex)
                {
                    lane.Fail(name, "감사실행", "", "예외 " + ex.GetType().Name, ex.Message + "\n" + ex.StackTrace);
                }
                lanes.Add(lane);
                all.Issues.AddRange(lane.Issues);
                all.Games += lane.Games; all.Turns += lane.Turns; all.Prompts += lane.Prompts; all.Payments += lane.Payments;
                all.HeroRuns += lane.HeroRuns; all.ScenarioRuns += lane.ScenarioRuns;
                all.HeroTurns.AddRange(lane.HeroTurns);
                foreach (var kv in lane.BlockedBy) if (!all.BlockedBy.ContainsKey(kv.Key)) all.BlockedBy[kv.Key] = kv.Value;
                foreach (string c in lane.PlayedCodes) all.PlayedCodes.Add(c);
            }

            RunLane("영웅 실게임", AuditAllHeroes);
            RunLane("덱 카드 전수", AuditEveryDeckCard);
            RunLane("플레이어 카드 풀 전수", AuditAllPlayerCards);
            RunLane("고유 제한", AuditUniqueLimits);
            RunLane("시나리오 전수", AuditAllScenarios);

            AuditApplyBaseline(all.Issues);
            // 같은 문제가 여러 턴에 반복되면 한 줄로 접는다(알려진/참고 항목만 — 새 오류는 전부 남긴다).
            var collapsed = new List<AuditIssue>();
            var seen = new Dictionary<string, AuditIssue>(StringComparer.Ordinal);
            foreach (AuditIssue isu in all.Issues)
            {
                if (isu.Note && seen.TryGetValue(isu.Key, out AuditIssue first)) { first.Repeat++; continue; }
                seen[isu.Key] = isu;
                collapsed.Add(isu);
            }
            all.Issues.Clear();
            all.Issues.AddRange(collapsed);
            var errors = all.Issues.Where(x => !x.Note).ToList();
            var notes = all.Issues.Where(x => x.Note).ToList();
            var cancelDup = errors.Where(x => x.Kind == "선택지 중복(취소 문구)").ToList();

            // ── 덱 카드 커버리지 — 감사 대상 중 실제로 낸 카드
            var expected = new HashSet<string>(StringComparer.Ordinal);
            bool playable(CardDef d) => d != null &&
                (d.Kind == CardType.Ally || d.Kind == CardType.Event || d.Kind == CardType.Upgrade || d.Kind == CardType.Support);
            foreach (HeroDeckInfo h in CardDatabase.HeroDecks)
                foreach (string c in AuditDeckCodes(h))
                    if (CardDatabase.All.TryGetValue(c, out CardDef dd) && playable(dd)) expected.Add(c);
            foreach (var kv in CardDatabase.All)
            {
                CardDef d = kv.Value;
                if (d.Kind != CardType.Ally && d.Kind != CardType.Event && d.Kind != CardType.Upgrade && d.Kind != CardType.Support) continue;
                if (d.Faction != Faction.Justice && d.Faction != Faction.Leadership && d.Faction != Faction.Aggression &&
                    d.Faction != Faction.Protection && d.Faction != Faction.Basic) continue;
                expected.Add(d.Code);
            }
            var uncovered = expected.Where(c => !all.PlayedCodes.Contains(c)).OrderBy(c => c, StringComparer.Ordinal).ToList();

            Console.WriteLine($"    감사 실행: {all.Games}판 · {all.Turns}턴 · 선택 {all.Prompts}회 · 결제 {all.Payments}회");
            Console.WriteLine($"    카드 실행 커버리지: {all.PlayedCodes.Count}종 / 대상 {expected.Count}종 (미실행 {uncovered.Count}종)");
            Console.WriteLine($"    오류 {errors.Count}건 · 참고 {notes.Count}건");

            int shown = 0;
            foreach (AuditIssue isu in errors.OrderBy(x => x.Where).ThenBy(x => x.Path).ThenBy(x => x.Kind))
            {
                if (shown++ >= 60) { Console.WriteLine("    … (이하 생략, 리포트 참조)"); break; }
                Console.WriteLine("    ✗ " + isu);
            }
            shown = 0;
            foreach (AuditIssue isu in notes.OrderBy(x => x.Where).ThenBy(x => x.Kind))
            {
                if (shown++ >= 10) { Console.WriteLine("    … 참고 " + (notes.Count - 10) + "건은 리포트 참조"); break; }
                Console.WriteLine("    · " + isu);
            }

            Check(all.Games > 0 && all.Turns > 0, "감사 시뮬레이션이 실제로 실행됐다", all.Games + "판 / " + all.Turns + "턴");
            Check(all.HeroRuns == CardDatabase.HeroDecks.Count * 3, "영웅 35명 × 코어 빌런 3종 실게임", all.HeroRuns + "/" + (CardDatabase.HeroDecks.Count * 3));
            Check(all.HeroTurns.Count > 0 && all.HeroTurns.Min() >= 1, "영웅마다 최소 1턴 이상 실제 플레이",
                all.HeroTurns.Count == 0 ? "없음" : $"최소 {all.HeroTurns.Min()} · 최대 {all.HeroTurns.Max()} · 합 {all.HeroTurns.Sum()}");
            Check(all.ScenarioRuns == CardDatabase.Scenarios.Count * 2, "시나리오 28종 × 1·2인 전수", all.ScenarioRuns + "/" + (CardDatabase.Scenarios.Count * 2));
            Check(all.PlayedCodes.Count >= 600, "카드 대부분을 실제 유저 경로로 냈다", all.PlayedCodes.Count + "종 / 대상 " + expected.Count);
            Check(errors.Count == 0, "실제 유저 경로에서 예외·무한루프·불변식 위반 없음",
                errors.Count == 0 ? "" : errors.Count + "건 (첫 항목: " + errors[0] + ")");
            Check(cancelDup.Count == 0, "취소 문구와 겹치는 선택지 없음", cancelDup.Count == 0 ? "" : cancelDup.Count + "건");

            WriteUserPathReport(all, lanes, errors, notes, uncovered, expected.Count, sw.ElapsedMilliseconds);
            Console.WriteLine($"    리포트: {Path.Combine(AuditBuildDir(), "FULL_USER_PATH_AUDIT.md")} ({sw.ElapsedMilliseconds}ms)");
        }

        /// <summary>
        /// 이미 알려진(수용한) 문제 — tools/user_path_audit_baseline.json.
        /// 새 회귀만 빨간불이 되게 하고, 알려진 문제는 리포트에 이유와 함께 남긴다.
        /// </summary>
        private static void AuditApplyBaseline(List<AuditIssue> issues)
        {
            try
            {
                string root = Path.GetDirectoryName(AuditBuildDir());
                string file = Path.Combine(root, "tools", "user_path_audit_baseline.json");
                if (!File.Exists(file)) return;
                using JsonDocument doc = JsonDocument.Parse(File.ReadAllText(file));
                if (!doc.RootElement.TryGetProperty("accepted", out JsonElement arr)) return;
                foreach (JsonElement e in arr.EnumerateArray())
                {
                    string where = e.TryGetProperty("where", out JsonElement w) ? w.GetString() : "";
                    string code = e.TryGetProperty("code", out JsonElement c) ? c.GetString() : "";
                    string kind = e.TryGetProperty("kind", out JsonElement k) ? k.GetString() : "";
                    string reason = e.TryGetProperty("reason", out JsonElement r) ? r.GetString() : "";
                    foreach (AuditIssue isu in issues)
                    {
                        if (isu.Note) continue;
                        if (isu.Where != where || isu.Code != code || isu.Kind != kind) continue;
                        isu.Note = true;
                        isu.Kind = "알려진 문제: " + kind;
                        if (!string.IsNullOrEmpty(reason)) isu.Detail += " · 수용 이유: " + reason;
                    }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine("    (베이스라인 읽기 실패: " + ex.Message + ")");
            }
        }

        /// <summary>프로젝트의 build 폴더를 찾는다(어디서 실행해도 같은 곳에 리포트를 남긴다).</summary>
        private static string AuditBuildDir()
        {
            foreach (string start in new[] { Directory.GetCurrentDirectory(), AppContext.BaseDirectory })
            {
                try
                {
                    DirectoryInfo d = new DirectoryInfo(start);
                    for (int i = 0; i < 6 && d != null; i++, d = d.Parent)
                    {
                        if (Directory.Exists(Path.Combine(d.FullName, "MarvelChampionsPC.Engine")))
                            return Path.Combine(d.FullName, "build");
                    }
                }
                catch { }
            }
            return "build";
        }

        private static void WriteUserPathReport(AuditLane all, List<AuditLane> lanes, List<AuditIssue> errors, List<AuditIssue> notes,
                                                List<string> uncovered, int expectedCount, long ms)
        {
            try
            {
                string dir = AuditBuildDir();
                Directory.CreateDirectory(dir);
                var sb = new StringBuilder();
                sb.AppendLine("# 실제 유저 경로 전수 감사 (자동 생성)");
                sb.AppendLine();
                sb.AppendLine("- 실행: " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + " · " + ms + "ms");
                sb.AppendLine("- 규모: " + all.Games + "판 / " + all.Turns + "턴 / 선택 " + all.Prompts + "회 / 결제 " + all.Payments + "회");
                sb.AppendLine("- 카드 실행 커버리지: **" + all.PlayedCodes.Count + "종 / 대상 " + expectedCount + "종** (미실행 " + uncovered.Count + "종)");
                sb.AppendLine("- 오류: **" + errors.Count + "건** · 참고: " + notes.Count + "건");
                sb.AppendLine();
                sb.AppendLine("| 구간 | 판 | 턴 | 선택 | 결제 |");
                sb.AppendLine("|---|---:|---:|---:|---:|");
                foreach (AuditLane lane in lanes)
                    sb.AppendLine("| " + lane.Name + " | " + lane.Games + " | " + lane.Turns + " | " + lane.Prompts + " | " + lane.Payments + " |");
                sb.AppendLine();
                sb.AppendLine("## 오류 (" + errors.Count + "건)");
                sb.AppendLine();
                if (errors.Count == 0) sb.AppendLine("없음.");
                foreach (AuditIssue isu in errors.OrderBy(x => x.Where).ThenBy(x => x.Path))
                    sb.AppendLine("- `" + isu.Where + "` → " + isu.Path + (string.IsNullOrEmpty(isu.Code) ? "" : " `" + isu.Code + "`") + " — **" + isu.Kind + "**" + (string.IsNullOrEmpty(isu.Detail) ? "" : ": " + isu.Detail) + (isu.Repeat > 1 ? " (같은 문제 " + isu.Repeat + "회)" : ""));
                sb.AppendLine();
                sb.AppendLine("## 참고 (" + notes.Count + "건) — 설계상 정상이거나 사람이 확인할 항목");
                sb.AppendLine();
                if (notes.Count == 0) sb.AppendLine("없음.");
                foreach (AuditIssue isu in notes.OrderBy(x => x.Where).ThenBy(x => x.Kind))
                    sb.AppendLine("- `" + isu.Where + "` → " + isu.Path + (string.IsNullOrEmpty(isu.Code) ? "" : " `" + isu.Code + "`") + " — **" + isu.Kind + "**" + (string.IsNullOrEmpty(isu.Detail) ? "" : ": " + isu.Detail) + (isu.Repeat > 1 ? " (같은 문제 " + isu.Repeat + "회)" : ""));
                sb.AppendLine();
                int interruptOnly = uncovered.Count(c => all.BlockedBy.TryGetValue(c, out string b) && b.IndexOf("난입", StringComparison.Ordinal) >= 0);
                sb.AppendLine("## 실제로 내지 못한 카드 (" + uncovered.Count + "종 · 그중 난입 전용 " + interruptOnly + "종)");
                sb.AppendLine();
                sb.AppendLine("난입 전용은 통상 플레이가 불가능한 카드다 — 실게임의 난입 창에서만 쓰인다.");
                sb.AppendLine();
                foreach (string c in uncovered.Take(120))
                {
                    CardDatabase.All.TryGetValue(c, out CardDef d);
                    string why = all.BlockedBy.TryGetValue(c, out string b) ? " → 못 냄: " + b : "";
                    sb.AppendLine("- `" + c + "` " + (d != null ? d.Kind + " " + d.Ko : "") + why);
                }
                if (uncovered.Count > 120) sb.AppendLine("- … 외 " + (uncovered.Count - 120) + "종");
                File.WriteAllText(Path.Combine(dir, "FULL_USER_PATH_AUDIT.md"), sb.ToString(), Encoding.UTF8);
            }
            catch (Exception ex)
            {
                Console.WriteLine("    (리포트 저장 실패: " + ex.Message + ")");
            }
        }
    }
}
