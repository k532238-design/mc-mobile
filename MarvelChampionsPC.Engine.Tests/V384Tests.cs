using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// v3.8.4 — 원작 RRG 1.8 대조에서 나온 두 건.
    ///
    ///  ① 수렁(Hazard) 배분 — \"for each hazard icon on cards in play, deal one player one
    ///     additional card (not one card per player). Additional cards are dealt in player order.\"
    ///     · 2인: 수렁 1 → 선 플레이어 2장 / 두 번째 1장, 수렁 2 → 둘 다 2장, 수렁 3 → 3장 / 2장
    ///     · 선 플레이어가 바뀌면 더 받는 사람도 바뀐다.
    ///  ② 위기(Crisis) — \"threat cannot be removed from the main scheme by player cards…
    ///     Abilities on encounter cards are not affected.\"
    ///     · 플레이어 카드(히어로 저지 · 동료 저지 · 직접 제거)는 막고,
    ///       조우 카드·빌런·시나리오 효과는 통과한다.
    /// </summary>
    public static partial class Program
    {
        private static int _v384synth;

        /// <summary>효과가 없는 조우 카드(배신)로 조우 덱을 채운다 — 공개 장수만 세기 위해서.</summary>
        private static void V384FillInertEncounters(Game g, int n)
        {
            g.EncounterDeck.Clear();
            g.EncounterDiscard.Clear();
            for (int i = 0; i < n; i++)
            {
                _v384synth++;
                var def = new CardDef
                {
                    Code = "v384_inert_" + _v384synth,
                    Ko = "테스트 조우",
                    En = "Test Encounter",
                    Kind = CardType.Treachery,
                    Faction = Faction.Encounter,
                    Set = "rhino",
                    Text = ""
                };
                var c = new Card(def) { Uid = "v384e" + _v384synth, Zone = Zone.EncounterDeck };
                g.EncounterDeck.Add(c);
            }
        }

        /// <summary>조우 공개 창을 플레이어별로 센다(공개된 카드 수).</summary>
        private static int[] V384RevealCounts(StubUi ui, int players)
        {
            var counts = new int[players];
            foreach (ChoicePrompt p in ui.Prompts)
            {
                if (p.Mode != ChoiceMode.EncounterReveal) continue;
                if (p.PlayerIndex < 0 || p.PlayerIndex >= players) continue;
                counts[p.PlayerIndex]++;
            }
            return counts;
        }

        /// <summary>2인 게임에서 수렁을 통제한 뒤 조우 단계를 돌려 (P1, P2) 공개 수를 돌려준다.</summary>
        private static int[] V384Deal(StubUi ui, Game g)
        {
            V384FillInertEncounters(g, 14);
            ui.Prompts.Clear();
            g.DealEncounterCards();
            return V384RevealCounts(ui, g.Players.Count);
        }

        private static void V384Patch(StubUi ui)
        {
            ui.Chooser = DefaultDuoChoice;

            // ══════════════════════════════════════════ 1. 수렁 — 2인 순환 배분
            Section("v3.8.4 — 수렁: 2인 순환 배분 (14)");

            Game g = NewDuo(ui);
            g.TestFreePlay = true;
            g.SideSchemes.Clear();
            g.Minions.Clear();
            foreach (PlayerState p in g.Players) p.Play.RemoveAll(c => c.Def != null && c.Def.Hazard > 0);
            Check(g.HazardTotal() == 0, "수렁 0 — 준비", g.HazardTotal().ToString());

            int[] c0 = V384Deal(ui, g);
            Check(c0[0] == 1 && c0[1] == 1, "수렁 0 → 선 플레이어 1장 · 두 번째 1장", string.Join("/", c0));

            // 수렁 1 — 01107 부수고 털고(부가 음모 · 수렁 1)
            Card h1 = g.NewCard("01107");
            g.PutSideScheme(h1, "테스트");
            Check(g.HazardTotal() == 1, "수렁 1 — 준비", g.HazardTotal().ToString());
            int[] c1 = V384Deal(ui, g);
            Check(c1[0] == 2 && c1[1] == 1, "수렁 1 → 선 플레이어 2장 · 두 번째 1장 (각자 2장 아님)", string.Join("/", c1));
            Check(g.EncounterCardsForPlayer(g.Players[0]) == 2 && g.EncounterCardsForPlayer(g.Players[1]) == 1,
                "EncounterCardsForPlayer 도 2/1",
                g.EncounterCardsForPlayer(g.Players[0]) + "/" + g.EncounterCardsForPlayer(g.Players[1]));

            // 수렁 2 — 27190 베놈(동료 · 수렁 1) 추가
            PutPlay(g, "27190");
            Check(g.HazardTotal() == 2, "수렁 2 — 준비", g.HazardTotal().ToString());
            int[] c2 = V384Deal(ui, g);
            Check(c2[0] == 2 && c2[1] == 2, "수렁 2 → 둘 다 2장", string.Join("/", c2));

            // 수렁 3 — 27191 심비오트 슈트(업그레이드 · 수렁 1) 추가
            PutPlay(g, "27191");
            Check(g.HazardTotal() == 3, "수렁 3 — 준비", g.HazardTotal().ToString());
            int[] c3 = V384Deal(ui, g);
            Check(c3[0] == 3 && c3[1] == 2, "수렁 3 → 선 플레이어 3장 · 두 번째 2장", string.Join("/", c3));

            // 선 플레이어가 두 번째 플레이어면 더 받는 쪽도 바뀐다 (수렁 1)
            g.SideSchemes.Remove(h1);
            g.Players[0].Play.RemoveAll(c => c.Def != null && (c.Def.Code == "27190" || c.Def.Code == "27191"));
            Check(g.HazardTotal() == 0, "수렁 0 — 다시", g.HazardTotal().ToString());
            Card h1b = g.NewCard("01107");
            g.PutSideScheme(h1b, "테스트");
            g.FirstPlayerIndex = 1;
            int[] cf = V384Deal(ui, g);
            Check(cf[1] == 2 && cf[0] == 1, "선 플레이어가 2P 면 2P가 2장 · 1P가 1장", string.Join("/", cf));

            // 탈락한 플레이어에게는 나누지 않는다
            g.FirstPlayerIndex = 0;
            g.Players[1].Defeated = true;
            int[] cd = V384Deal(ui, g);
            Check(cd[0] == 2 && cd[1] == 0, "탈락한 2P 에게는 주지 않고 1P 가 1+수렁", string.Join("/", cd));
            g.Players[1].Defeated = false;

            // 공개 순번 분모도 그 플레이어가 받은 장수다
            V384FillInertEncounters(g, 14);
            ui.Prompts.Clear();
            g.DealEncounterCards();
            var prompts = ui.Prompts.Where(p => p.Mode == ChoiceMode.EncounterReveal).ToList();
            Check(prompts.Any(p => p.PlayerIndex == 0 && p.EncounterIndex == 1 && p.EncounterTotal == 2),
                "선 플레이어 첫 카드 — (1/2)");
            Check(prompts.Any(p => p.PlayerIndex == 0 && p.EncounterIndex == 2 && p.EncounterTotal == 2),
                "선 플레이어 둘째 카드 — (2/2)");
            Check(prompts.Any(p => p.PlayerIndex == 1 && p.EncounterIndex == 1 && p.EncounterTotal == 1),
                "두 번째 플레이어 카드 — (1/1)");

            // 1인은 예전과 같다 (1 + 수렁)
            StubUi u1 = new StubUi();
            u1.Chooser = p => { for (int i = 0; i < p.Options.Count; i++) if (p.Options[i].Enabled) return i; return 0; };
            Game g1 = NewSetup(u1, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g1.TestFreePlay = true;
            g1.SideSchemes.Clear();
            foreach (PlayerState p in g1.Players) p.Play.RemoveAll(c => c.Def != null && c.Def.Hazard > 0);
            g1.EncounterDeck.Clear();
            g1.EncounterDiscard.Clear();
            for (int i = 0; i < 8; i++) { Card c = g1.NewCard("01106"); c.Zone = Zone.EncounterDeck; g1.EncounterDeck.Add(c); }
            Card one = g1.NewCard("01107");
            g1.PutSideScheme(one, "테스트");
            Check(g1.EncounterCardsPerPlayer() == 2, "1인 · 수렁 1 → 조우 카드 2장 (예전과 같다)",
                g1.EncounterCardsPerPlayer().ToString());
            u1.Prompts.Clear();
            g1.DealEncounterCards();
            var oneReveals = u1.Prompts.Where(p => p.Mode == ChoiceMode.EncounterReveal).ToList();
            // 01106은 일상 형태에서 쇄도라 전체 장수가 늘어난다(2026-12-17 공개 멘트).
            Check(oneReveals.Count >= 2 && oneReveals.Any(p => p.EncounterIndex == 1 && p.EncounterTotal == 2)
                && oneReveals.Any(p => p.EncounterIndex == 2 && p.EncounterTotal == 3 && p.EncounterReason == "수렁"),
                "1인 실제 공개도 (1/2)·(2/3)-수렁", oneReveals.Count.ToString());

            // ══════════════════════════════════════════ 2. 위기 — 출처 구분
            Section("v3.8.4 — 위기: 플레이어 카드만 차단 (11)");

            ui = new StubUi();
            ui.Chooser = DefaultDuoChoice;
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.TestFreePlay = true;
            g.SideSchemes.Clear();
            g.Threat = 10;
            ui.Prompts.Clear();
            Card crisis = g.NewCard("01108");       // 군중 통제 — 위기
            g.PutSideScheme(crisis, "테스트");
            Check(g.CrisisInPlay, "01108 군중 통제로 위기 발동");
            int before = g.Threat;

            g.RemoveThreat(g.MainScheme, 3, "테스트 히어로 저지", ThreatRemovalSource.HeroThwart);
            Check(g.Threat == before, "위기 — 히어로 저지는 차단", g.Threat.ToString());
            g.RemoveThreat(g.MainScheme, 3, "테스트 동료 저지", ThreatRemovalSource.AllyThwart);
            Check(g.Threat == before, "위기 — 동료 저지도 차단", g.Threat.ToString());
            g.RemoveThreat(g.MainScheme, 3, "테스트 이벤트", ThreatRemovalSource.Direct);
            Check(g.Threat == before, "위기 — 플레이어 카드의 직접 제거도 차단", g.Threat.ToString());

            g.RemoveThreat(g.MainScheme, 2, "테스트 조우 카드", ThreatRemovalSource.Encounter);
            Check(g.Threat == before - 2, "위기 — 조우 카드 효과는 정상 (위협 -2)", g.Threat.ToString());

            using (g.AsEncounterEffect()) g.RemoveThreat(g.MainScheme, 1, "테스트 시나리오 효과");
            Check(g.Threat == before - 3, "위기 — 조우 효과 범위 안이면 출처 없이도 허용", g.Threat.ToString());
            Check(!g.InEncounterEffect, "조우 효과 범위는 Dispose 로 닫힌다");

            // 위기 카드 자체의 위협은 플레이어 카드로도 지울 수 있다(메인 음모만 막는다)
            int crisisBefore = crisis.Threat;
            if (crisisBefore <= 0) { crisis.Threat = 3; crisisBefore = 3; }
            g.RemoveThreat(crisis, 2, "테스트 히어로 저지", ThreatRemovalSource.HeroThwart);
            Check(crisis.Threat == crisisBefore - 2, "위기 — 부가 음모 위협은 플레이어 카드로도 제거", crisis.Threat.ToString());

            // 위기 카드가 없어지면 플레이어 카드도 다시 된다
            g.SideSchemes.Remove(crisis);
            Check(!g.CrisisInPlay, "위기 카드를 치우면 해제");
            int t2 = g.Threat;
            g.RemoveThreat(g.MainScheme, 2, "테스트 히어로 저지", ThreatRemovalSource.HeroThwart);
            Check(g.Threat == t2 - 2, "위기 해제 뒤에는 히어로 저지 정상", g.Threat.ToString());

            // 음모 선택 창 — 위기 중 플레이어 카드에는 메인 음모가 빠지고, 조우 효과에는 들어간다
            Card sc = g.NewCard("01107");
            g.PutSideScheme(sc, "테스트");
            g.PutSideScheme(crisis, "테스트");
            g.Threat = 10;
            g.SideSchemes.Remove(sc);
            Card only = g.PickSchemeForThreatRemoval(1);
            Check(only != null && !ReferenceEquals(only, g.MainScheme),
                "위기 중 플레이어 카드의 음모 선택 — 메인 음모가 빠진다",
                only == null ? "없음" : only.Name);
            using (g.AsEncounterEffect())
            {
                Card pick = g.PickSchemeForThreatRemoval(1);
                Check(pick != null && ReferenceEquals(pick, g.MainScheme),
                    "조우 효과의 음모 선택 — 메인 음모를 고를 수 있다",
                    pick == null ? "없음" : pick.Name);
            }

            // ══════════════════════════════════════════ 3. 실제 카드 경로
            Section("v3.8.4 — 실제 카드로 확인 (6)");

            // 21048 리빙 트리뷰널 — 조우 덱에서 공개되면(옛 경로: MtsResolveEncounterEvent)
            //  위기와 무관하게 메인 음모 위협 2를 제거한다.
            StubUi u3 = new StubUi();
            u3.Chooser = DefaultDuoChoice;
            Game g3 = NewSetup(u3, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g3.TestFreePlay = true;
            g3.SideSchemes.Clear();
            g3.Threat = 10;
            Card crisis3 = g3.NewCard("01108");
            g3.PutSideScheme(crisis3, "테스트");
            Check(g3.CrisisInPlay, "리빙 트리뷰널 준비 — 위기 발동");
            Card living = g3.NewCard("21048");
            living.Zone = Zone.EncounterDeck;
            g3.EncounterDeck.Insert(0, living);
            u3.Prompts.Clear();
            g3.RevealEncounterCard("테스트");
            Check(g3.Threat == 8, "위기 중에도 리빙 트리뷰널이 메인 음모 위협 2를 제거", g3.Threat.ToString());

            // 같은 상태에서 플레이어 카드는 여전히 막힌다(대조)
            g3.RemoveThreat(g3.MainScheme, 2, "테스트 히어로 저지", ThreatRemovalSource.HeroThwart);
            Check(g3.Threat == 8, "같은 상태에서 히어로 저지는 계속 차단", g3.Threat.ToString());

            // 27083 누구를 위해 종은 울리나 — 종탑 울림 면이면 메인 음모 위협 1 제거.
            //  (v3.8.3 까지는 위기 때 이 조우 카드 효과가 막혔다 — 브리프 2번의 예시)
            StubUi u4 = new StubUi();
            u4.Chooser = p => { for (int i = 0; i < p.Options.Count; i++) if (p.Options[i].Enabled) return i; return 0; };
            Game g4 = NewSetup(u4, "venom", Difficulty.Normal, "bomb_scare", "ironheart");
            g4.TestFreePlay = true;
            Check(g4.SmBellTower != null, "베놈 셋업 — 종탑이 플레이 영역에 있다");
            g4.SmFlipBellTower("테스트");
            Check(g4.SmBellRinging, "종탑이 울림 면으로 뒤집힌다");
            g4.SmBellTower.Counters = 5;
            g4.SideSchemes.Clear();
            Card crisis4 = g4.NewCard("01108");
            g4.PutSideScheme(crisis4, "테스트");
            g4.Threat = 10;
            Check(g4.CrisisInPlay, "종은 울리나 준비 — 위기 발동");
            Card bell = g4.NewCard("27083");
            bell.Zone = Zone.EncounterDeck;
            g4.EncounterDeck.Insert(0, bell);
            u4.Prompts.Clear();
            g4.RevealEncounterCard("테스트");
            Check(g4.Threat == 9, "위기 중에도 누구를 위해 종은 울리나(울림)가 위협 1을 제거", g4.Threat.ToString());

            // 타워 디펜스의 두 번째 메인 음모 경로도 같은 규칙을 따른다.
            StubUi u5 = new StubUi();
            u5.Chooser = DefaultDuoChoice;
            Game g5 = NewSetup(u5, "tower_defense", Difficulty.Normal, "armies_of_titan", "spectrum");
            g5.TestFreePlay = true;
            g5.Threat = 10;
            Card crisis5 = g5.NewCard("01108");
            g5.PutSideScheme(crisis5, "테스트");
            Check(g5.CrisisInPlay, "타워 디펜스 준비 — 위기 발동");
            int t5 = g5.Threat;
            g5.RemoveThreat(g5.MainScheme, 3, "테스트 히어로 저지", ThreatRemovalSource.HeroThwart);
            Check(g5.Threat == t5, "타워 디펜스 — 위기 중 히어로 저지 차단", g5.Threat.ToString());
            g5.RemoveThreat(g5.MainScheme, 3, "테스트 조우 카드", ThreatRemovalSource.Encounter);
            Check(g5.Threat == t5 - 3, "타워 디펜스 — 조우 카드 효과는 통과", g5.Threat.ToString());
        }
    }
}
