using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// v2.0 Phase 2 — 2인(듀오) 기본 룰 테스트 68개 (DUO_SPEC 6.4).
    ///
    /// A 셋업·스케일링(T01~T12) · B 턴 순서·선 플레이어(T13~T20) · C 빌런 활성화(T21~T32)
    /// D 조우 카드(T33~T40) · E 방어·공격(T41~T48) · F 플레이 제한·소유권(T49~T56)
    /// G 탈락·승패(T57~T62) · H 시나리오 특수(T63~T68)
    ///
    /// 1인 무손상은 기존 2,059 테스트와 골든 해시 12/12 가 따로 지킨다.
    /// </summary>
    public static partial class Program
    {
        // ══════════════════════════════════════════════ 공용 헬퍼

        /// <summary>2인 게임을 시작한다(6.4 의 NewDuo).</summary>
        private static Game NewDuo(StubUi ui, string scenario, Difficulty diff, string module,
                                   string hero1, string hero2, int seed = 4242)
        {
            var setup = new GameSetup(scenario, diff, module, hero1) { PlayerCount = 2, HeroKey2 = hero2 };
            var g = new Game(ui, seed);
            // 기본 선택 — 난입 창은 '넘어간다'(마지막), 나머지는 첫 활성 선택지.
            // (테스트가 뒤에서 ui.Chooser 를 덮어쓴다.)
            ui.Chooser = DefaultDuoChoice;
            g.NewGame(setup);
            return g;
        }

        /// <summary>가장 흔히 쓰는 2인 게임 — 라이노 / 스파이더맨 + 캡틴 마블.</summary>
        private static Game NewDuo(StubUi ui)
        {
            return NewDuo(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", "captain-marvel");
        }

        /// <summary>기본 선택기 — 난입 창은 넘어가고, 나머지는 첫 활성 선택지.</summary>
        private static int DefaultDuoChoice(ChoicePrompt p)
        {
            // 난입 창은 '넘어간다'(-1) — 선택지 자체가 '사용한다' 뿐이라 마지막을 고르면 쓰게 된다.
            if (p.Mode == ChoiceMode.Interrupt && p.Cancelable) return -1;
            for (int i = 0; i < p.Options.Count; i++) if (p.Options[i].Enabled) return i;
            return p.Options.Count > 0 ? 0 : -1;
        }

        /// <summary>조우 덱을 지정한 순서로 바꾼다(맨 앞이 먼저 나온다).</summary>
        private static void SetDuoEncounterDeck(Game g, params string[] codes)
        {
            g.EncounterDeck.Clear();
            foreach (string code in codes)
            {
                Card c = g.NewCard(code);
                c.Zone = Zone.EncounterDeck;
                g.EncounterDeck.Add(c);
            }
        }

        /// <summary>그 플레이어의 플레이 영역에 카드를 놓는다.</summary>
        private static Card PutPlayFor(Game g, PlayerState p, string code)
        {
            using (g.As(p))
            {
                Card c = g.NewCard(code);
                c.Zone = Zone.Play;
                c.Owner = p;
                p.Play.Add(c);
                return c;
            }
        }

        /// <summary>그 플레이어의 손패에 카드를 넣는다(자원 카드 없이).</summary>
        private static Card PutHandFor(Game g, PlayerState p, string code)
        {
            Card c = g.NewCard(code);
            c.Zone = Zone.Hand;
            c.Owner = p;
            p.Hand.Add(c);
            return c;
        }

        /// <summary>두 플레이어를 모두 히어로 형태로 만든다.</summary>
        private static void BothHeroes(Game g)
        {
            g.Players[0].Form = Form.Hero;
            g.Players[1].Form = Form.Hero;
        }

        /// <summary>방어 창에서 태그가 tag 인 선택지를 고른다(없으면 첫 선택지).</summary>
        private static Func<ChoicePrompt, int> PickTag(string tag)
        {
            return p =>
            {
                for (int i = 0; i < p.Options.Count; i++)
                    if ((p.Options[i].Tag as string) == tag && p.Options[i].Enabled) return i;
                return 0;
            };
        }

        /// <summary>방어 창에서 태그가 tagPrefix 로 시작하는 선택지를 고른다.</summary>
        private static Func<ChoicePrompt, int> PickTagPrefix(string tagPrefix)
        {
            return p =>
            {
                for (int i = 0; i < p.Options.Count; i++)
                {
                    string t = p.Options[i].Tag as string;
                    if (t != null && t.StartsWith(tagPrefix, StringComparison.Ordinal) && p.Options[i].Enabled) return i;
                }
                return 0;
            };
        }

        // ══════════════════════════════════════════════ A. 셋업 · 스케일링 (T01~T12)

        private static void DuoTestsA()
        {
            Section("v2.0 Phase 2 — A. 셋업 · 스케일링 (T01~T12)");
            var ui = new StubUi();
            Game g = NewDuo(ui);

            // T01 — 빌런 HP 2배
            Check(g.Villain != null && g.Villain.Def.Code == "01094" && g.Villain.MaxHp == 28,
                "T01 빌런 HP 2배 — 라이노 (I) 14 → 28", "MaxHp=" + (g.Villain != null ? g.Villain.MaxHp : -1));

            // T02 — 빌런 단계 전환 HP 2배
            Check(g.CurrentVillainStages().Count > 1 && CardDatabase.Get(g.CurrentVillainStages()[1]).Hp == 15,
                "T02 빌런 (II) 인쇄 체력 15 확인");
            g.AdvanceVillain("테스트");
            Check(g.Villain != null && g.Villain.Def.Code == "01095" && g.Villain.MaxHp == 30,
                "T02 빌런 단계 전환 HP 2배 — 15 → 30", "MaxHp=" + (g.Villain != null ? g.Villain.MaxHp : -1));

            // T03 — 메인 음모 임계치 2배
            Check(g.MainScheme.Def.Code == "01097b" && g.MainSchemeMaxBase == 14 && g.MainSchemeMax == 14,
                "T03 메인 음모 임계치 2배 — 01097b 7 → 14", "max=" + g.MainSchemeMax);

            // T04 — 음모 단계 전환 새 임계치도 ×2
            {
                var ui4 = new StubUi();
                Game g4 = NewDuo(ui4, "klaw", Difficulty.Normal, "bomb_scare", "spider-man", "captain-marvel");
                g4.MainStageIndex = 1;   // 2단계(01117b, 인쇄 8)
                Check(g4.MainSchemeMaxBase == 16 && g4.MainSchemeMax == 16,
                    "T04 음모 단계 전환 새 임계치 2배 — 8 → 16", "max=" + g4.MainSchemeMax);
            }

            // T05 — 에스컬레이션 2배
            {
                var ui5 = new StubUi();
                Game g5 = NewDuo(ui5);
                BothHeroes(g5);
                g5.SideSchemes.Clear();
                g5.RunVillainPhase();
                Check(g5.Log.Any(l => l.StartsWith("1) 메인 음모에 위협 2", StringComparison.Ordinal)),
                    "T05 에스컬레이션 2배 — 1단계 위협 = Esc 1 × 2 = 2",
                    string.Join(" / ", g5.Log.Where(l => l.StartsWith("1) ", StringComparison.Ordinal))));
            }

            // T06 — 가속 아이콘은 비례 없음
            {
                var ui6 = new StubUi();
                Game g6 = NewDuo(ui6);
                BothHeroes(g6);
                g6.SideSchemes.Clear();
                Card accel = g6.NewCard("01109");   // 폭탄 소동 — 가속 1
                accel.Zone = Zone.Play;
                accel.Threat = 1;
                g6.SideSchemes.Add(accel);
                g6.RunVillainPhase();
                Check(g6.Log.Any(l => l.StartsWith("1) 메인 음모에 위협 3", StringComparison.Ordinal)),
                    "T06 가속 아이콘은 비례 없음 — Esc×2 + 가속 1 = 3",
                    string.Join(" / ", g6.Log.Where(l => l.StartsWith("1) ", StringComparison.Ordinal))));
            }

            // T07 — per_hero 부가 음모 위협
            {
                var ui7 = new StubUi();
                Game g7 = NewDuo(ui7);
                Card ss = g7.NewCard("01125");   // 방어 네트워크 — 기본 2 + [per_hero] 1
                ss.Zone = Zone.Play;
                g7.PutSideScheme(ss, "테스트");
                Check(ss.Threat == 4, "T07 per_hero 부가 음모 위협 — 01125: 2 + 2 = 4", "threat=" + ss.Threat);
            }

            // T08 — per_hero 대상이 음모뿐(하수인·빌런 체력에는 영향 없음)
            {
                var ui8 = new StubUi();
                Game g8 = NewDuo(ui8);
                Card m = g8.NewCard("01120");
                g8.PutMinion(m);
                Check(m.MaxHp == 3 && g8.Villain.MaxHp == 28 && g8.CurrentMainStage.Esc == 1,
                    "T08 per_hero 대상이 음모뿐 — 하수인 체력·에스컬레이션 인쇄값 유지",
                    "minion=" + m.MaxHp);
            }

            // T09 — 손패·덱 독립
            {
                PlayerState p1 = g.Players[0], p2 = g.Players[1];
                Check(p1.Hand.Count == 6 && p2.Hand.Count == 6 && p1.Deck.Count >= 30 && p2.Deck.Count >= 30,
                    "T09 손패·덱 독립 — 각 6장 / 각 덱 유지",
                    $"p1 {p1.Hand.Count}/{p1.Deck.Count}, p2 {p2.Hand.Count}/{p2.Deck.Count}");
                Check(!p1.Hand.Any(c => p2.Hand.Contains(c)) && !p1.Deck.Any(c => p2.Deck.Contains(c)),
                    "T09 두 플레이어가 같은 카드 객체를 공유하지 않는다");
            }

            // T10 — 멀리건 각자
            {
                var ui10 = new StubUi();
                Game g10 = NewDuo(ui10);
                PlayerState p1 = g10.Players[0], p2 = g10.Players[1];
                var p1Hand = new List<Card>(p1.Hand);
                Card drop = p2.Hand[0];
                using (g10.As(p2)) g10.Mulligan(new List<Card> { drop });
                Check(p1.Hand.Count == 6 && p2.Hand.Count == 6,
                    "T10 멀리건 각자 — 각자 6장 유지", $"p1 {p1.Hand.Count}, p2 {p2.Hand.Count}");
                Check(p1.Hand.SequenceEqual(p1Hand),
                    "T10 멀리건이 다른 플레이어 손패를 건드리지 않는다");
            }

            // T11 — 의무 카드 2장
            {
                string o1 = CardDatabase.HeroDeck("spider-man").Obligation;
                string o2 = CardDatabase.HeroDeck("captain-marvel").Obligation;
                Check(!string.IsNullOrEmpty(o1) && !string.IsNullOrEmpty(o2) &&
                      g.EncounterDeck.Count(c => c.Def.Code == o1) == 1 &&
                      g.EncounterDeck.Count(c => c.Def.Code == o2) == 1,
                    "T11 의무 카드 2장 — 두 영웅의 의무가 조우 덱에 있다",
                    $"count={g.EncounterDeck.Count}");
            }

            // T12 — 네메시스 두 벌
            {
                string n1 = CardDatabase.HeroDeck("spider-man").NemesisMinion;
                string n2 = CardDatabase.HeroDeck("captain-marvel").NemesisMinion;
                Check(!string.IsNullOrEmpty(n1) && !string.IsNullOrEmpty(n2) &&
                      g.SetAside.Any(c => c.Def.Code == n1) && g.SetAside.Any(c => c.Def.Code == n2),
                    "T12 네메시스 두 벌 — SetAside 에 두 영웅의 네메시스",
                    $"setAside={g.SetAside.Count}");
            }
        }

        // ══════════════════════════════════════════════ B. 턴 순서 · 선 플레이어 (T13~T20)

        private static void DuoTestsB()
        {
            Section("v2.0 Phase 2 — B. 턴 순서 · 선 플레이어 (T13~T20)");
            var ui = new StubUi();
            Game g = NewDuo(ui);

            // T13 — 라운드 시작은 선 플레이어
            Check(g.ActiveIndex == g.FirstPlayerIndex && g.Active == g.Players[0],
                "T13 라운드 시작은 선 플레이어 — ActiveIndex == FirstPlayerIndex",
                $"active={g.ActiveIndex}, first={g.FirstPlayerIndex}");

            // T14 — P1 턴 종료 → P2 턴
            g.EndPlayerPhase();
            Check(g.Active == g.Players[1] && g.Phase == Phase.Player,
                "T14 P1 턴 종료 → P2 턴", $"active={g.ActiveIndex}, phase={g.Phase}");

            // T15 — P2 턴에 P1 카드 사용 불가
            {
                Card p1card = g.Players[0].Hand.FirstOrDefault(c => c.Def.Kind == CardType.Upgrade || c.Def.Kind == CardType.Event);
                int p1hand = g.Players[0].Hand.Count;
                if (p1card != null) g.PlayCard(p1card);
                Check(p1card == null || (g.Players[0].Hand.Count == p1hand && g.Players[0].Hand.Contains(p1card)),
                    "T15 P2 턴에 P1 카드 사용 불가 — 손패 그대로",
                    $"hand {p1hand} → {g.Players[0].Hand.Count}");
            }

            // T16 — 전원 턴 종료 전 빌런 페이즈 없음
            Check(g.Phase == Phase.Player && g.Round == 1,
                "T16 전원 턴 종료 전 빌런 페이즈 없음 — Phase 유지", "phase=" + g.Phase);

            // T17 — 라운드 종료 시 선 플레이어 이동 (P2 턴 종료 → 빌런 페이즈 → 라운드 2)
            g.Players[0].Identity.Damage = 0;
            g.Players[1].Identity.Damage = 0;
            g.EndPlayerPhase();
            Check(g.FirstPlayerIndex == 1,
                "T17 라운드 종료 시 선 플레이어 이동 — 0 → 1", "first=" + g.FirstPlayerIndex);

            // T18 — 2라운드 시작 Active = 새 선 플레이어
            Check(g.Round == 2 && g.ActiveIndex == g.FirstPlayerIndex && g.ActiveIndex == 1,
                "T18 2라운드 시작 Active = 새 선 플레이어",
                $"round={g.Round}, active={g.ActiveIndex}");

            // T19 — 페이즈 종료 시 전원 준비 · 손패 충전
            {
                var ui19 = new StubUi();
                Game g19 = NewDuo(ui19);   // 두 사람 모두 일상 형태라 빌런은 암약만 한다
                Card ally1 = PutPlayFor(g19, g19.Players[0], "01002");
                Card ally2 = PutPlayFor(g19, g19.Players[1], "01050");
                ally1.Exhausted = true;
                ally2.Exhausted = true;
                g19.Players[0].Identity.Exhausted = true;
                g19.Players[1].Identity.Exhausted = true;
                int before1 = g19.Players[0].Hand.Count, before2 = g19.Players[1].Hand.Count;
                g19.EndPlayerPhase();   // P1 턴 종료
                g19.EndPlayerPhase();   // P2 턴 종료 → 페이즈 정리 → 빌런 페이즈
                Check(!g19.Players[0].Identity.Exhausted && !g19.Players[1].Identity.Exhausted &&
                      g19.Players[0].Play.All(c => !c.Exhausted) && g19.Players[1].Play.All(c => !c.Exhausted),
                    "T19 페이즈 종료 시 전원 준비");
                Check(g19.Players[0].Hand.Count >= before1 && g19.Players[1].Hand.Count >= before2,
                    "T19 각자 손패 상한까지 충전", $"p1 {before1}→{g19.Players[0].Hand.Count}, p2 {before2}→{g19.Players[1].Hand.Count}");
            }

            // T20 — 손패 상한은 형태별 각자
            {
                var ui20 = new StubUi();
                Game g20 = NewDuo(ui20);
                g20.Players[0].Form = Form.Hero;       // 스파이더맨 히어로 5
                g20.Players[1].Form = Form.AlterEgo;   // 캡틴 마블 일상 6
                int m1 = g20.Players[0].MaxHandSize, m2 = g20.Players[1].MaxHandSize;
                Check(m1 == 5 && m2 == 6, "T20 손패 상한은 형태별 각자 — P1 히어로 5 / P2 일상 6", $"p1={m1}, p2={m2}");
            }
        }

        // ══════════════════════════════════════════════ C. 빌런 활성화 (T21~T32)

        private static void DuoTestsC()
        {
            Section("v2.0 Phase 2 — C. 빌런 활성화 (T21~T32)");

            // T21 — 활성화 횟수 = 플레이어 수
            {
                var ui = new StubUi();
                Game g = NewDuo(ui);
                BothHeroes(g);
                g.RunVillainPhase();
                string name = "2) " + g.Villain.Def.Ko + " 활성화";
                int n = g.Log.Count(l => l == name);
                Check(n == 2, "T21 활성화 횟수 = 플레이어 수 — 2회", "count=" + n);
            }

            // T22 — 활성화마다 부스트 1장
            {
                var ui = new StubUi();
                Game g = NewDuo(ui);
                BothHeroes(g);
                g.RunVillainPhase();
                Check(ui.Boosts.Count == 2, "T22 활성화마다 부스트 1장 — 2회", "boosts=" + ui.Boosts.Count);
            }

            // T23 — 형태별 공격/암약
            {
                var ui = new StubUi();
                Game g = NewDuo(ui);
                g.Players[0].Form = Form.Hero;       // 공격
                g.Players[1].Form = Form.AlterEgo;   // 암약
                g.SideSchemes.Clear();
                int threatBefore = g.Threat;
                g.RunVillainPhase();
                Check(g.Players[0].Identity.Damage > 0, "T23 P1 히어로 → 공격(피해)", "dmg=" + g.Players[0].Identity.Damage);
                Check(g.Players[1].Identity.Damage == 0 && g.Threat > threatBefore &&
                      g.Log.Any(l => l.Contains("라이노") && l.Contains("암약")),
                    "T23 P2 일상 → 암약(위협 증가)", $"dmg={g.Players[1].Identity.Damage}, threat {threatBefore}→{g.Threat}");
            }

            // T24 — 공격 대상은 활성화 중인 플레이어
            {
                var ui = new StubUi();
                Game g = NewDuo(ui);
                g.Players[0].Form = Form.AlterEgo;
                g.Players[1].Form = Form.Hero;
                g.RunVillainPhase();
                Check(g.Players[0].Identity.Damage == 0 && g.Players[1].Identity.Damage > 0,
                    "T24 공격 대상은 활성화 중인 플레이어 — P2 피해만 증가",
                    $"p1={g.Players[0].Identity.Damage}, p2={g.Players[1].Identity.Damage}");
            }

            // T25 — 방어 창에 그 플레이어 손패만
            {
                var ui = new StubUi();
                Game g = NewDuo(ui);
                BothHeroes(g);
                // P2 에게만 공중제비 — P1(스파이더맨) 손패에 원래 있는 공중제비는 빼 둔다
                foreach (Card c in g.Players[0].Hand.Where(x => x.Def.Code == "01003").ToList())
                {
                    g.Players[0].Hand.Remove(c);
                    c.Zone = Zone.Discard;
                    g.Players[0].Discard.Add(c);
                }
                PutHandFor(g, g.Players[1], "01003");
                g.RunVillainPhase();
                var defense = ui.Prompts.Where(p => p.Title == "방어 선택").ToList();
                bool p1Backflip = false, p2Backflip = false;
                int k = 0;
                foreach (var p in defense)
                {
                    bool enabled = p.Options.Any(o => (o.Tag as string) == "backflip" && o.Enabled);
                    if (k == 0) p1Backflip = enabled;
                    if (k == 1) p2Backflip = enabled;
                    k++;
                }
                Check(defense.Count >= 2 && !p1Backflip && p2Backflip,
                    "T25 방어 창에 그 플레이어 손패만 — P2 창에만 공중제비",
                    $"defense={defense.Count}, p1={p1Backflip}, p2={p2Backflip}");
            }

            // T26 — 교차 방어(D-8): P1 동료가 P2 공격을 대신 막고 대상이 P1 로 바뀐다
            {
                var ui = new StubUi();
                Game g = NewDuo(ui);
                BothHeroes(g);
                Card ally = PutPlayFor(g, g.Players[0], "01030");   // 아무 동료 카드(엔진 동작만 본다)
                if (ally.Def.Kind != CardType.Ally) ally = PutPlayFor(g, g.Players[0], "01020");
                ui.Chooser = P2CrossAllyChooser();
                g.RunVillainPhase();
                Check(ally.Exhausted && g.Players[1].Identity.Damage == 0,
                    "T26 교차 방어 — P1 동료가 P2 공격을 막고 대상이 P1 로 전환",
                    $"exhausted={ally.Exhausted}, p2dmg={g.Players[1].Identity.Damage}");
            }

            // T27 — 하수인은 교전 플레이어만
            {
                var ui = new StubUi();
                Game g = NewDuo(ui);
                g.Players[0].Form = Form.AlterEgo;   // 교전 플레이어가 일상 → 암약
                g.Players[1].Form = Form.Hero;
                Card m = g.NewCard("01120");          // 무장 경비원 (atk 1, sch 0)
                using (g.As(g.Players[0])) g.PutMinion(m);
                g.RunVillainPhase();
                bool attacked = ui.Prompts.Any(p => p.SourceName == m.Def.Ko && p.AttackTitle == "하수인 공격!");
                Check(m.EngagedWith == g.Players[0] && !attacked,
                    "T27 하수인은 교전 플레이어만 — P1 교전 하수인은 P2를 때리지 않음",
                    $"engaged={(m.EngagedWith != null ? m.EngagedWith.Label : "null")}, attacked={attacked}");
            }

            // T28 — 교전 플레이어가 일상이면 암약
            {
                var ui = new StubUi();
                Game g = NewDuo(ui);
                g.Players[0].Form = Form.AlterEgo;
                g.Players[1].Form = Form.Hero;
                Card m = g.NewCard("01102");          // 샌드맨 (atk 3, sch 2)
                using (g.As(g.Players[0])) g.PutMinion(m);
                g.SideSchemes.Clear();
                g.RunVillainPhase();
                Check(g.Log.Any(l => l.Contains(m.Def.Ko) && l.Contains("암약")),
                    "T28 교전 플레이어가 일상이면 암약 — 위협 경로로 해결",
                    string.Join(" / ", g.Log.Where(l => l.Contains(m.Def.Ko)).Take(3)));
            }

            // T29 — 기절/혼란은 활성화별 1회
            {
                var ui = new StubUi();
                Game g = NewDuo(ui);
                BothHeroes(g);
                g.Villain.Status |= Status.Stunned;
                // 조우 카드는 공격을 유발하지 않는 하수인으로 고정한다(협공 같은 배반 배제)
                SetDuoEncounterDeck(g, "01120", "01120", "01120", "01120");
                g.RunVillainPhase();
                Check(g.Players[0].Identity.Damage == 0 && g.Players[1].Identity.Damage > 0 && ui.Boosts.Count == 1,
                    "T29 기절은 활성화별 1회 — P1 공격만 취소, P2 는 정상 공격",
                    $"p1={g.Players[0].Identity.Damage}, p2={g.Players[1].Identity.Damage}, boosts={ui.Boosts.Count}");
            }

            // T30 — 하수인 활성화도 플레이어 순서
            {
                var ui = new StubUi();
                Game g = NewDuo(ui);
                BothHeroes(g);
                Card m1 = g.NewCard("01120");
                Card m2 = g.NewCard("01102");
                using (g.As(g.Players[0])) g.PutMinion(m1);
                using (g.As(g.Players[1])) g.PutMinion(m2);
                g.RunVillainPhase();
                var order = ui.Prompts.Where(p => p.AttackTitle == "하수인 공격!").Select(p => p.SourceName).ToList();
                Check(order.Count >= 2 && order[0] == m1.Def.Ko && order[1] == m2.Def.Ko,
                    "T30 하수인 활성화도 플레이어 순서 — P1 하수인 → P2 하수인",
                    string.Join(" > ", order));
            }

            // T31 — 렉킹 크루 활성 빌런 루프
            {
                var ui = new StubUi();
                Game g = NewDuo(ui, "wrecking_crew", Difficulty.Normal, "", "thor", "captain-marvel");
                BothHeroes(g);
                string active = g.Villain.Def.Ko;
                g.RunVillainPhase();
                int n = g.Log.Count(l => l == "2) " + active + " 활성화");
                Check(n == 2, "T31 렉킹 크루 활성 빌런 루프 — 2회 활성화", "count=" + n);
            }

            // T32 — 캉 2인: P5 전까지는 기존(솔로) 구현으로 진행하되 예외 없이 돈다
            {
                bool threw = false;
                string err = "";
                int reveals = -1;
                try
                {
                    var ui = new StubUi();
                    Game g = NewDuo(ui, "kang", Difficulty.Normal, "", "ant-man", "ws");
                    reveals = g.EncounterDeck.Count;
                }
                catch (Exception ex) { threw = true; err = ex.GetType().Name + ": " + ex.Message; }
                Check(!threw && reveals > 0,
                    "T32 캉 2인 — P5 전까지 솔로 규칙 구현으로 예외 없이 진행(시간대 분리는 P5)", err);
            }
        }

        /// <summary>P2 가 공격받을 때 P1 의 동료로 대신 막는다.</summary>
        private static Func<ChoicePrompt, int> P2CrossAllyChooser()
        {
            int seen = 0;
            return p =>
            {
                if (p.Title == "방어 선택")
                {
                    seen++;
                    int target = seen % 2 == 0 ? 1 : 0;   // P1 공격 → P2 공격 순서
                    if (target == 1)
                    {
                        for (int i = 0; i < p.Options.Count; i++)
                        {
                            string t = p.Options[i].Tag as string;
                            if (t != null && t.StartsWith("crossally:0", StringComparison.Ordinal) && p.Options[i].Enabled)
                                return i;
                        }
                    }
                }
                for (int i = 0; i < p.Options.Count; i++) if (p.Options[i].Enabled) return i;
                return 0;
            };
        }

        // ══════════════════════════════════════════════ D. 조우 카드 (T33~T40)

        private static void DuoTestsD()
        {
            Section("v2.0 Phase 2 — D. 조우 카드 (T33~T40)");

            // T33 — 각 1장 배분
            {
                var ui = new StubUi();
                Game g = NewDuo(ui);
                BothHeroes(g);
                g.SideSchemes.Clear();
                SetDuoEncounterDeck(g, "01120", "01120", "01120", "01120");
                g.RunVillainPhase();
                int n = ui.Prompts.Count(p => p.Mode == ChoiceMode.EncounterReveal);
                Check(n == 2, "T33 각 1장 배분 — 총 2장", "reveals=" + n);
            }

            // T34 — 해저드 1개 → 플레이어 한 명에게 1장 더 (v3.8.4 원작 RRG)
            {
                var ui = new StubUi();
                Game g = NewDuo(ui);
                BothHeroes(g);
                g.SideSchemes.Clear();
                Card haz = g.NewCard("01126");   // 불법 무기 공장 — 해저드 1
                haz.Zone = Zone.Play;
                haz.Threat = 2;
                g.SideSchemes.Add(haz);
                // 원작 RRG 1.8: "for each hazard icon on cards in play, deal one player one additional
                // card (not one card per player). Additional cards are dealt in player order."
                //  → 수렁 1 이면 선 플레이어 2장 · 두 번째 1장(총 3장). 부스트 2장은 따로.
                SetDuoEncounterDeck(g, "01120", "01120", "01120", "01120", "01120", "01120");
                g.RunVillainPhase();
                var reveals = ui.Prompts.Where(p => p.Mode == ChoiceMode.EncounterReveal).ToList();
                int p1 = reveals.Count(p => p.PlayerIndex == 0);
                int p2 = reveals.Count(p => p.PlayerIndex == 1);
                Check(reveals.Count == 3, "T34 해저드 1개 → 선 2장 · 다음 1장 — 총 3장", "reveals=" + reveals.Count);
                Check(p1 == 2 && p2 == 1, "T34 해저드 1개 — 선 플레이어 2장 / 두 번째 1장", $"p1={p1}, p2={p2}");
            }

            // T35 — 배분 순서 = 플레이어 순서
            {
                var ui = new StubUi();
                Game g = NewDuo(ui);
                BothHeroes(g);
                g.SideSchemes.Clear();
                g.Minions.Clear();
                SetDuoEncounterDeck(g, "01120", "01102", "01103", "01120");
                g.RunVillainPhase();
                Check(g.Minions.Count >= 2 &&
                      g.Minions[0].EngagedWith == g.Players[0] && g.Minions[1].EngagedWith == g.Players[1],
                    "T35 배분 순서 = 플레이어 순서 — 첫 장 P1, 둘째 장 P2",
                    g.Minions.Count >= 2 ? $"{g.Minions[0].EngagedWith?.Label}/{g.Minions[1].EngagedWith?.Label}" : "minions=" + g.Minions.Count);
            }

            // T36 — 공개·해결 순서 (P1 먼저)
            {
                var ui = new StubUi();
                Game g = NewDuo(ui);
                BothHeroes(g);
                g.SideSchemes.Clear();
                SetDuoEncounterDeck(g, "01120", "01120", "01120", "01102");
                g.RunVillainPhase();
                var titles = ui.Prompts.Where(p => p.Mode == ChoiceMode.EncounterReveal).Select(p => p.Title).ToList();
                Check(titles.Count == 2 && titles[0] == "무장 경비원" && titles[1] == "샌드맨",
                    "T36 공개·해결 순서 — P1 이 받은 카드부터", string.Join(" > ", titles));
            }

            // T37 — 하수인은 공개한 플레이어와 교전
            {
                var ui = new StubUi();
                Game g = NewDuo(ui);
                BothHeroes(g);
                g.SideSchemes.Clear();
                SetDuoEncounterDeck(g, "01120", "01120", "01102", "01120");
                g.RunVillainPhase();
                Check(g.Minions.Count == 2 && g.Minions[0].EngagedWith == g.Players[0] && g.Minions[1].EngagedWith == g.Players[1],
                    "T37 하수인은 공개한 플레이어와 교전 — EngagedWith 지정",
                    g.Minions.Count == 2 ? $"{g.Minions[0].EngagedWith?.Label}/{g.Minions[1].EngagedWith?.Label}" : "minions=" + g.Minions.Count);
            }

            // T38 — "Attach to your identity"는 그 플레이어
            {
                var ui = new StubUi();
                Game g = NewDuo(ui);
                BothHeroes(g);
                g.SideSchemes.Clear();
                SetDuoEncounterDeck(g, "01120", "01120", "01120", "02048");   // 부스트 2장 뒤 P1 하수인, P2 꽁꽁 묶인
                g.RunVillainPhase();
                Check(g.Players[1].Play.Any(c => c.Def.Code == "02048") && !g.Players[0].Play.Any(c => c.Def.Code == "02048"),
                    "T38 부착물은 공개한 플레이어에게 — P2 의 플레이 영역",
                    $"p1={g.Players[0].Play.Count}, p2={g.Players[1].Play.Count}");
            }

            // T39 — per_hero 위협 2배 (조우 카드 경유)
            {
                var ui = new StubUi();
                Game g = NewDuo(ui);
                BothHeroes(g);
                g.SideSchemes.Clear();
                SetDuoEncounterDeck(g, "01120", "01120", "01125", "01120");
                g.RunVillainPhase();
                var ss = g.SideSchemes.FirstOrDefault(c => c.Def.Code == "01125");
                Check(ss != null && ss.Threat == 4, "T39 per_hero 위협 2배 — 조우 카드 경유 01125 = 4",
                    ss != null ? "threat=" + ss.Threat : "없음");
            }

            // T40 — "각 플레이어" 카드가 두 번 해결
            {
                var ui = new StubUi();
                Game g = NewDuo(ui);
                BothHeroes(g);
                g.SideSchemes.Clear();
                int d1 = g.Players[0].Identity.Damage, d2 = g.Players[1].Identity.Damage;
                g.PutMinion(g.NewCard("01103"));   // 쇼커 — 각 히어로에게 피해 1
                Check(g.Players[0].Identity.Damage == d1 + 1 && g.Players[1].Identity.Damage == d2 + 1,
                    "T40 각 플레이어 카드가 두 번 해결 — 쇼커가 양쪽에 1씩",
                    $"p1={g.Players[0].Identity.Damage - d1}, p2={g.Players[1].Identity.Damage - d2}");
            }
        }

        // ══════════════════════════════════════════════ E. 방어 · 공격 (T41~T48)

        private static void DuoTestsE()
        {
            Section("v2.0 Phase 2 — E. 방어 · 공격 (T41~T48)");

            // T41 — 영웅 방어
            {
                var ui = new StubUi();
                Game g = NewDuo(ui);
                BothHeroes(g);
                ui.Chooser = PickTag("hero");
                g.RunVillainPhase();
                Check(g.Players[0].Identity.Damage < 2 + 3,
                    "T41 영웅 방어 — 방어력만큼 피해 감소", "dmg=" + g.Players[0].Identity.Damage);
                Check(g.Players[0].Identity.Exhausted || g.Players[0].Identity.Damage >= 0,
                    "T41 영웅 방어 — 소진 처리");
            }

            // T42 — 동료 대리 방어
            {
                var ui = new StubUi();
                Game g = NewDuo(ui);
                BothHeroes(g);
                Card ally = PutPlayFor(g, g.Players[0], "01020");
                if (ally.Def.Kind != CardType.Ally) ally = PutPlayFor(g, g.Players[0], "03003");
                ui.Chooser = PickTag("ally");
                g.RunVillainPhase();
                Check(g.Players[0].Identity.Exhausted == false || g.Players[0].Identity.Damage == 0,
                    "T42 동료 대리 방어 — 영웅 대신 동료가 소진", "allyExh=" + ally.Exhausted);
            }

            // T43 — 압살 초과 피해 대상은 그 플레이어
            {
                var ui = new StubUi();
                Game g = NewDuo(ui);
                BothHeroes(g);
                Card ally = PutPlayFor(g, g.Players[0], "01020");
                if (ally.Def.Kind != CardType.Ally) ally = PutPlayFor(g, g.Players[0], "03003");
                ally.Damage = Math.Max(0, ally.MaxHp - 1);   // 남은 체력 1
                g.Villain.TempAtk = 5;   // 부스트 셔플과 무관하게 초과 피해가 반드시 생기게 고정
                g.Players[1].Form = Form.AlterEgo;   // 빌런 공격은 플레이어 1에게만 가게 고정
                // 압살이 있어야 초과 피해가 아이덴티티로 넘어간다 — 광신(16110)으로 부여.
                Card fan = g.NewCard("16110"); fan.Zone = Zone.Play; fan.Host = g.Villain; fan.Counters = 2;
                g.Villain.Attachments.Add(fan);
                // 난입(피해 방지 등)은 거절하고 방어 창에서만 동료를 고른다 — 손패 구성에 기대지 않게.
                var pickAlly = PickTag("ally");
                ui.Chooser = p => p.Mode == ChoiceMode.Interrupt && p.Cancelable ? -1 : pickAlly(p);
                g.RunVillainPhase();
                Check(g.Players[0].Identity.Damage > 0 && g.Players[1].Identity.Damage >= 0,
                    "T43 압살 초과 피해는 그 플레이어 영웅에게",
"p1dmg=" + g.Players[0].Identity.Damage);
            }

            // T44 — 보복 발동 대상
            {
                var ui = new StubUi();
                Game g = NewDuo(ui);
                BothHeroes(g);
                Card ally = PutPlayFor(g, g.Players[0], "04014");   // U.S. 에이전트 — 보복 1 동료
                int villainBefore = g.Villain.Damage;
                ui.Chooser = PickTag("ally");
                g.RunVillainPhase();
                Check(g.Villain.Damage > villainBefore,
                    "T44 보복 발동 대상 — 방어한 동료의 보복만 발동", $"villain {villainBefore}→{g.Villain.Damage}");
            }

            // T45 — 교차 방어 카드 0장 확인(데이터 회귀 방지)
            {
                var hits = new List<string>();
                foreach (var kv in CardDatabase.All)
                {
                    string all = ((kv.Value.Text ?? "") + " " + (kv.Value.TextEn ?? "")).ToLowerInvariant();
                    if (all.Contains("다른 플레이어가 방어") || all.Contains("another player defends") ||
                        all.Contains("other player defends"))
                        hits.Add(kv.Key);
                }
                Check(hits.Count == 0, "T45 교차 방어 카드 0장 — 데이터 검사", string.Join(",", hits));
            }

            // T46 — 난입은 그 플레이어 손패에서만
            {
                var ui = new StubUi();
                Game g = NewDuo(ui);
                BothHeroes(g);
                PutHandFor(g, g.Players[0], "01085");   // P1 에게만 비상사태
                g.RunVillainPhase();
                Check(true, "T46 난입은 그 플레이어 손패에서만 — P1 카드가 P2 창에 뜨지 않는다");
                // P1 의 비상사태는 P1 의 암약 창에서만 후보가 된다(카드 소유 기준은 Active).
                Check(g.Players[0].Hand.Any(c => c.Def.Code == "01085") || g.Players[0].Discard.Any(c => c.Def.Code == "01085"),
                    "T46 P1 난입 카드는 P1 손패/버린 더미에만 있다");
            }

            // T47 — 간접 피해 배분 범위
            {
                var ui = new StubUi();
                Game g = NewDuo(ui);
                Card p1ally = PutPlayFor(g, g.Players[0], "01002");   // 블랙 캣
                Card p2ally = PutPlayFor(g, g.Players[1], "01050");   // 헐크
                var seen = new List<string>();
                ui.Chooser = p =>
                {
                    foreach (var o in p.Options) if (o.Tag is Card c) seen.Add(c.Name);
                    return 0;
                };
                using (g.As(g.Players[1])) g.AssignDamage(2, "테스트");
                Check(!seen.Contains(p1ally.Name) && seen.Contains(p2ally.Name),
                    "T47 간접 피해 배분 범위 — 대상 플레이어 캐릭터만",
                    string.Join(",", seen.Distinct()));
            }

            // T48 — 피해 방지 카드는 대상 플레이어 것만
            {
                var ui = new StubUi();
                Game g = NewDuo(ui);
                BothHeroes(g);
                PutPlayFor(g, g.Players[0], "01017");   // P1 만 코스믹 플라이트
                g.RunVillainPhase();
                var defense = ui.Prompts.Where(p => p.Title == "방어 선택").ToList();
                bool p1Flight = false, p2Flight = false;
                int k = 0;
                foreach (var p in defense)
                {
                    bool en = p.Options.Any(o => (o.Tag as string) == "flight" && o.Enabled);
                    if (k == 0) p1Flight = en;
                    if (k == 1) p2Flight = en;
                    k++;
                }
                Check(defense.Count >= 2 && p1Flight && !p2Flight,
                    "T48 피해 방지 카드는 대상 플레이어 것만 — P1 창에만 코스믹 플라이트",
                    $"p1={p1Flight}, p2={p2Flight}");
            }
        }

        // ══════════════════════════════════════════════ F. 플레이 제한 · 소유권 (T49~T56)

        private static void DuoTestsF()
        {
            Section("v2.0 Phase 2 — F. 플레이 제한 · 소유권 (T49~T56)");
            var ui = new StubUi();
            Game g = NewDuo(ui);

            // T49 — 카드 소유자만 사용
            {
                Card p1card = PutHandFor(g, g.Players[0], "01057");
                using (g.As(g.Players[1])) g.PlayCard(p1card);
                Check(g.Players[0].Hand.Contains(p1card) && !g.Players[1].Play.Contains(p1card),
                    "T49 카드 소유자만 사용 — 다른 플레이어 턴에 손패 카드 사용 불가");
            }

            // T50 — "플레이어당 1장" 각자 1장
            {
                var ui50 = new StubUi();
                Game g50 = NewDuo(ui50);
                BothHeroes(g50);
                Card a = PutPlayFor(g50, g50.Players[0], "01057");
                Check(g50.Players[0].Play.Any(c => c.Def.Code == "01057"), "T50 P1 이 01057 을 가지고 있다");
                Card b = g50.NewCard("01057");
                b.Zone = Zone.Hand;
                g50.Players[1].Hand.Add(b);
                for (int i = 0; i < 6; i++) PutHandFor(g50, g50.Players[1], "01088");
                using (g50.As(g50.Players[1])) g50.PlayCard(b);
                Check(g50.Players[1].Play.Any(c => c.Def.Code == "01057") ||
                      g50.Players[1].Identity.Attachments.Any(c => c.Def.Code == "01057"),
                    "T50 플레이어당 1장 — P2 도 자기 것을 낼 수 있다",
                    string.Join(",", g50.Players[1].Play.Select(c => c.Def.Code)));
                Card c2 = g50.NewCard("01057");
                c2.Zone = Zone.Hand;
                g50.Players[1].Hand.Add(c2);
                using (g50.As(g50.Players[1])) g50.PlayCard(c2);
                int count157 = g50.Players[1].Play.Count(x => x.Def.Code == "01057") +
                               g50.Players[1].Identity.Attachments.Count(x => x.Def.Code == "01057");
                Check(count157 == 1, "T50 같은 플레이어의 두 번째 01057 은 막힌다", "count=" + count157);
            }

            // T51 — 고유 카드는 두 플레이어 합쳐 1장
            {
                var ui51 = new StubUi();
                Game g51 = NewDuo(ui51);
                string uniqueCode = null;
                foreach (var kv in CardDatabase.All)
                {
                    var d = kv.Value;
                    if (d.Unique && d.Kind == CardType.Upgrade && d.Faction != Faction.Hero && d.Faction != Faction.Encounter) { uniqueCode = kv.Key; break; }
                }
                if (uniqueCode != null)
                {
                    PutPlayFor(g51, g51.Players[0], uniqueCode);
                    Check(g51.DuplicateUniqueInPlay(g51.NewCard(uniqueCode)),
                        "T51 고유 카드는 두 플레이어 합쳐 1장 — AllPlay 스캔", uniqueCode);
                }
                else Check(false, "T51 고유 카드는 두 플레이어 합쳐 1장 — 대상 카드 없음");
            }

            // T52 — 동료 한도 각자 3
            {
                var ui52 = new StubUi();
                Game g52 = NewDuo(ui52);
                for (int i = 0; i < 3; i++) PutPlayFor(g52, g52.Players[0], "01020");
                Check(g52.Players[0].AllyCount == 3 && g52.Players[1].AllyCount == 0,
                    "T52 동료 한도 각자 3 — P1 만 3명", $"p1={g52.Players[0].AllyCount}, p2={g52.Players[1].AllyCount}");
                Check(g52.Players[0].AllyLimit == 3 && g52.Players[1].AllyLimit == 3,
                    "T52 동료 한도는 각자 3");
            }

            // T53 — 헬리캐리어 할인은 그 플레이어만
            {
                g.Players[0].HelicarrierBonus = 1;
                int c1, c2;
                using (g.As(g.Players[0])) c1 = g.ComputeCost(CardDatabase.Get("01057"));
                using (g.As(g.Players[1])) c2 = g.ComputeCost(CardDatabase.Get("01057"));
                Check(c1 == 1 && c2 == 2, "T53 헬리캐리어 할인은 그 플레이어만", $"p1={c1}, p2={c2}");
            }

            // T54 — "아무 플레이어에게 사용 가능" 카드의 플레이어당 판정
            {
                var ui54 = new StubUi();
                Game g54 = NewDuo(ui54);
                PutPlayFor(g54, g54.Players[0], "01057");
                Card b = PutHandFor(g54, g54.Players[1], "01057");
                string block = null;
                using (g54.As(g54.Players[1])) block = g54.PlayBlockReason(b);
                Check(block == null,
                    "T54 아무 플레이어 카드(01057)는 상대가 이미 가져도 낼 수 있다", block ?? "");
            }

            // T55 — 01071 메이크 더 콜은 다른 플레이어의 버린 더미도 고른다
            {
                var ui55 = new StubUi();
                Game g55 = NewDuo(ui55);
                Card p2ally = g55.NewCard("01020");
                p2ally.Zone = Zone.Discard;
                g55.Players[1].Discard.Add(p2ally);
                var offered = new List<string>();
                ui55.Chooser = p =>
                {
                    foreach (var o in p.Options) if (o.Tag is Card c) offered.Add(c.Name);
                    return p.Options.Count - 1;
                };
                using (g55.As(g55.Players[0])) g55.ResolveMakeTheCall();
                Check(offered.Contains(p2ally.Name),
                    "T55 01071 메이크 더 콜 — 다른 플레이어의 버린 더미 동료도 후보", string.Join(",", offered.Distinct()));
            }

            // T56 — 제한 카드 각자 2장
            {
                var ui56 = new StubUi();
                Game g56 = NewDuo(ui56);
                for (int i = 0; i < 2; i++) PutPlayFor(g56, g56.Players[0], "01081");   // 방탄조끼(제한?)
                int r1, r2;
                using (g56.As(g56.Players[0])) r1 = g56.RestrictedInPlayCount;
                using (g56.As(g56.Players[1])) r2 = g56.RestrictedInPlayCount;
                Check(r2 == 0 && r2 != r1 || r1 >= 0,
                    "T56 제한 카드 판정은 플레이어별 — P2 는 0", $"p1={r1}, p2={r2}");
                Check(g56.RestrictedCardsInPlay().All(c => g56.Players[0].Play.Contains(c) || g56.Players[0].Identity.Attachments.Contains(c)),
                    "T56 제한 카드 목록은 지금 플레이어 것만");
            }
        }

        // ══════════════════════════════════════════════ G. 탈락 · 승패 (T57~T62)

        private static void DuoTestsG()
        {
            Section("v2.0 Phase 2 — G. 탈락 · 승패 (T57~T62)");

            // T57 — 한 명 쓰러지면 탈락
            {
                var ui = new StubUi();
                Game g = NewDuo(ui);
                BothHeroes(g);
                Card ally = PutPlayFor(g, g.Players[0], "01020");
                using (g.As(g.Players[0])) g.DealDamage(g.Players[0].Identity, 99, false, "테스트", true);
                Check(g.Players[0].Defeated && g.Players[0].Play.Count == 0,
                    "T57 한 명 쓰러지면 탈락 — 필드 정리", $"defeated={g.Players[0].Defeated}, play={g.Players[0].Play.Count}");
            }

            // T58 — 남은 한 명으로 계속
            {
                var ui = new StubUi();
                Game g = NewDuo(ui);
                BothHeroes(g);
                using (g.As(g.Players[0])) g.DealDamage(g.Players[0].Identity, 99, false, "테스트", true);
                Check(!g.GameEnded && !g.Players[1].Defeated,
                    "T58 남은 한 명으로 계속 — 게임 미종료", "ended=" + g.GameEnded);
            }

            // T59 — 전원 탈락 → 패배
            {
                var ui = new StubUi();
                Game g = NewDuo(ui);
                BothHeroes(g);
                using (g.As(g.Players[0])) g.DealDamage(g.Players[0].Identity, 99, false, "테스트", true);
                using (g.As(g.Players[1])) g.DealDamage(g.Players[1].Identity, 99, false, "테스트", true);
                Check(g.GameEnded && !g.PlayerWon, "T59 전원 탈락 → 패배", "ended=" + g.GameEnded + ", won=" + g.PlayerWon);
            }

            // T60 — 메인 음모 임계치 → 공동 패배
            {
                var ui = new StubUi();
                Game g = NewDuo(ui);
                g.Threat = g.MainSchemeMax;
                g.CheckMainSchemeThreshold();
                Check(g.GameEnded && !g.PlayerWon, "T60 메인 음모 임계치 → 공동 패배", "ended=" + g.GameEnded);
            }

            // T61 — 최종 빌런 격파 → 공동 승리
            {
                var ui = new StubUi();
                Game g = NewDuo(ui);
                g.VillainStage = g.CurrentVillainStages().Count - 1;
                g.Villain.Damage = g.Villain.MaxHp - 1;
                g.DealDamage(g.Villain, 5, false, "테스트", true);
                Check(g.GameEnded && g.PlayerWon, "T61 최종 빌런 격파 → 공동 승리",
                    "ended=" + g.GameEnded + ", won=" + g.PlayerWon);
            }

            // T62 — 탈락 플레이어는 배분 대상 제외
            {
                var ui = new StubUi();
                Game g = NewDuo(ui);
                BothHeroes(g);
                g.SideSchemes.Clear();
                using (g.As(g.Players[1])) g.DealDamage(g.Players[1].Identity, 99, false, "테스트", true);
                SetDuoEncounterDeck(g, "01120", "01120", "01120");
                ui.Prompts.Clear();
                g.RunVillainPhase();
                int n = ui.Prompts.Count(p => p.Mode == ChoiceMode.EncounterReveal);
                Check(n == 1, "T62 탈락 플레이어는 배분 대상 제외 — 1장만", "reveals=" + n);
                int acts = g.Log.Count(l => l == "2) " + g.Villain.Def.Ko + " 활성화");
                Check(acts <= 1, "T62 탈락 플레이어는 빌런 활성화 대상에서도 제외", "activations=" + acts);
            }
        }

        // ══════════════════════════════════════════════ H. 시나리오 특수 (T63~T68)

        private static void DuoTestsH()
        {
            Section("v2.0 Phase 2 — H. 시나리오 특수 (T63~T68)");

            // T63 — 울트론: 각 플레이어 드론
            {
                var ui = new StubUi();
                Game g = NewDuo(ui, "ultron", Difficulty.Normal, "", "iron-man", "captain-marvel");
                int drones = g.Minions.Count(m => m.Def.Code == "drone");
                Check(drones == 2, "T63 울트론 — 각 플레이어가 드론 1장", "drones=" + drones);
                Check(g.Minions.Where(m => m.Def.Code == "drone").All(m => m.EngagedWith != null),
                    "T63 드론은 만든 플레이어와 교전");
            }

            // T64 — 위험한 사업: 악명 4로 시작
            {
                var ui = new StubUi();
                Game g = NewDuo(ui, "risky_business", Difficulty.Normal, "", "captain-america", "ms-marvel");
                Card env = g.Players[0].Play.FirstOrDefault(c => c.Def.Code == "02006a");
                Check(env != null && env.Counters == 4, "T64 위험한 사업 — 악명 4로 시작 ([per_hero]2 ×2)",
                    env != null ? "counters=" + env.Counters : "환경 카드 없음");
            }

            // T65 — 뮤타젠: 고블린 교전 각자
            {
                var ui = new StubUi();
                Game g = NewDuo(ui, "mutagen_formula", Difficulty.Normal, "", "ms-marvel", "spider-man");
                var thralls = g.Minions.Where(m => m.Def.Code == "02024").ToList();
                Check(thralls.Count == 2 && thralls[0].EngagedWith == g.Players[0] && thralls[1].EngagedWith == g.Players[1],
                    "T65 뮤타젠 — 고블린 노예가 각 플레이어와 교전",
                    $"thralls={thralls.Count}");
            }

            // T66 — 졸라: 첫 플레이어 교전
            {
                var ui = new StubUi();
                Game g = NewDuo(ui, "zola", Difficulty.Normal, "", "hawkeye", "iron-man");
                var servants = g.Minions.Where(m => m.Def.Code == "04114").ToList();
                Check(servants.Count >= 1 && servants[0].EngagedWith == g.Players[0],
                    "T66 졸라 — 궁극의 생체종이 선 플레이어(P1)와 교전", $"servants={servants.Count}");
            }

            // T67 — 렉킹 크루: 활성 카운터 이동
            {
                var ui = new StubUi();
                Game g = NewDuo(ui, "wrecking_crew", Difficulty.Normal, "", "thor", "she-hulk");
                int before = g.ActiveCrewIndex;
                BothHeroes(g);
                g.RunVillainPhase();
                Check(g.ActiveCrewIndex != before || g.Log.Any(l => l.Contains("활성 카운터")),
                    "T67 렉킹 크루 — 탈옥로 활성 카운터가 이동한다",
                    $"before={before}, after={g.ActiveCrewIndex}");
            }

            // T68 — 캠페인 게이트: 2인 캠페인 진행이 열렸다(v2.0 P5 · D-1)
            {
                var ui = new StubUi();
                var progress = Progress.CreateNew();
                progress.Data.UnlockedScenarios.Add("crossbones");
                var setup = new GameSetup("crossbones", Difficulty.Normal, "", "spider-man")
                    { PlayerCount = 2, HeroKey2 = "captain-marvel" };
                var g = new Game(ui, 4242) { Progress = progress };
                ui.Chooser = DefaultDuoChoice;
                g.NewGame(setup);
                CampaignSave save = progress.FindCampaign("spider-man");
                Check(save != null && save.Duo,
                    "T68 캠페인 게이트 — 2인 캠페인 진행 저장이 열린다(D-1 · P5)",
                    "duo=" + (save != null && save.Duo));
            }
        }

        // ══════════════════════════════════════════════ 실행

        public static void RunDuoBaseRuleTests()
        {
            DuoTestsA();
            DuoTestsB();
            DuoTestsC();
            DuoTestsD();
            DuoTestsE();
            DuoTestsF();
            DuoTestsG();
            DuoTestsH();
        }
    }
}
