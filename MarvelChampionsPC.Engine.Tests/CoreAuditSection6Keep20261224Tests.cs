using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// 2026-12-24 전수조사 구간 6(스파이더우먼·크로스본즈·업소빙 맨) 후속 킵 수정 회귀 테스트.
    /// </summary>
    public static partial class Program
    {
        private static void CoreAuditSection6Keep20261224(StubUi ui)
        {
            Section("전수조사 구간6 후속 킵 (2026-12-24)");

            // 1. 노련한 수사관(04047) — 히어로 반응이라 일상 형태에서는 묻지 않는다
            {
                Game g = NewDuo(ui);
                PutPlayFor(g, g.Players[0], "04047");
                g.Players[0].Form = Form.AlterEgo;
                g.Players[1].Form = Form.Hero;
                Card ss = g.NewCard("01109"); ss.Zone = Zone.Play; ss.Threat = 1;
                g.SideSchemes.Add(ss);
                int before = g.Players[0].Hand.Count;
                int promptsBefore = ui.Prompts.Count(p => p.Title.Contains("노련한 수사관"));
                ui.Chooser = p => p.Title.Contains("노련한 수사관") ? 0 : (p.Cancelable ? -1 : 0);
                using (g.As(g.Players[0])) g.RemoveThreat(ss, 5, "테스트", ThreatRemovalSource.HeroThwart);
                Check(g.Players[0].Hand.Count == before
                      && ui.Prompts.Count(p => p.Title.Contains("노련한 수사관")) == promptsBefore,
                    "노련한 수사관: 일상 형태에서는 반응 창이 뜨지 않음",
                    before + " → " + g.Players[0].Hand.Count);
            }

            // 2. 업소빙 맨 환경 — 2인에서 다른 플레이어 영역의 환경도 조회한다
            {
                Game g = NewDuo(ui, "absorbing_man", Difficulty.Normal, "hydra_patrol", "hawkeye", "spider-woman");
                Card env = g.AllPlay.FirstOrDefault(c => c.Def.Kind == CardType.Environment);
                Check(env != null, "업소빙 맨 2인: 셋업 환경 존재");
                if (env != null)
                {
                    foreach (PlayerState p in g.Players) p.Play.Remove(env);
                    g.Players[1].Play.Add(env);
                    using (g.As(g.Players[0])) g.RefreshEnvironmentTraits();
                    Check(g.Villain.GrantedTraits.Count > 0,
                        "업소빙 맨 환경: 다른 플레이어 영역 환경 특성도 얻음",
                        string.Join(",", g.Villain.GrantedTraits));
                    // 새 환경이 들어오면 다른 영역의 옛 환경도 버려진다
                    Card env2 = g.NewCard(env.Def.Code == "04080" ? "04081" : "04080");
                    using (g.As(g.Players[0])) g.PutEnvironment(env2);
                    Check(g.AllPlay.Count(c => c.Def.Kind == CardType.Environment) == 1
                          && g.EncounterDiscard.Contains(env),
                        "업소빙 맨 환경: 새 환경 진입 시 다른 영역 옛 환경 버림");
                }
            }

            // 3. 어벤져스 타워 재판(04021) — 할인은 모든 플레이어에게 (구간5 결정)
            {
                Game g = NewDuo(ui);
                Card tower = PutPlayFor(g, g.Players[0], "04021");
                ui.Chooser = p => 0;
                using (g.As(g.Players[0])) g.ActivateCard(tower);
                Card ally = g.NewCard("04014"); // U.S. 에이전트 — 어벤져 동료
                int reduction;
                using (g.As(g.Players[1])) reduction = g.Wave1CostReduction(ally.Def);
                Check(g.AvengerAllyDiscount == 1 && reduction >= 1,
                    "어벤져스 타워: 다른 플레이어의 어벤져 동료에도 할인",
                    "discount=" + g.AvengerAllyDiscount + " reduction=" + reduction);
            }

            // 4. 버려진 시설(04083) 강제 반응 — 취소해도 자원 아이콘을 버린다
            {
                Game g = NewSetup(ui, "absorbing_man", Difficulty.Normal, "hydra_patrol", "hawkeye");
                foreach (Card e in g.AllPlay.Where(c => c.Def.Kind == CardType.Environment).ToList())
                    foreach (PlayerState p in g.Players) p.Play.Remove(e);
                Card env = g.NewCard("04083"); env.Zone = Zone.Play; g.Play.Add(env);
                g.Hand.Clear();
                for (int i = 0; i < 3; i++)
                {
                    Card r = g.NewCard("01088"); r.Zone = Zone.Hand; g.Hand.Add(r);
                }
                int handBefore = g.Hand.Count;
                ui.Chooser = p => -1; // 취소 시도
                g.Wave2AfterUndefendedAttack();
                Check(g.Hand.Count == handBefore - 1,
                    "버려진 시설: 강제 반응 취소 불가(자원 카드 버림)",
                    handBefore + " → " + g.Hand.Count);
            }

            // 5. 꿰뚫는 가시(04088) — 강제 버리기, 환경 카드는 후보 제외
            {
                Game g = NewSetup(ui, "absorbing_man", Difficulty.Normal, "hydra_patrol", "hawkeye");
                if (!g.HasTrait(g.Villain, "Wood")) g.Villain.GrantedTraits.Add("Wood");
                Card env = g.AllPlay.FirstOrDefault(c => c.Def.Kind == CardType.Environment);
                Card up = g.NewCard("04041"); up.Zone = Zone.Play; g.Play.Add(up); // 격투 훈련
                ui.Chooser = p => -1; // 취소 시도
                Card c = g.NewCard("04088"); c.Zone = Zone.EncounterDeck;
                g.ResolveEncounter(c);
                Check(!g.Play.Contains(up) && (env == null || g.AllPlay.Contains(env)),
                    "꿰뚫는 가시: 강제 버리기 취소 불가·환경 카드 후보 제외");
            }

            // 6. 변형 복제(04089) 돌 — 뒷면 부스트 카드를 지금 뽑아 놓는다
            {
                Game g = NewSetup(ui, "absorbing_man", Difficulty.Normal, "hydra_patrol", "hawkeye");
                foreach (string t in new[] { "Ice", "Metal", "Wood" }) g.Villain.GrantedTraits.Remove(t);
                if (!g.HasTrait(g.Villain, "Stone")) g.Villain.GrantedTraits.Add("Stone");
                int deckBefore = g.EncounterDeck.Count;
                Card c = g.NewCard("04089"); c.Zone = Zone.EncounterDeck;
                g.ResolveEncounter(c);
                Check(g.Villain.FacedownBoosts.Count == 1 && g.VillainExtraBoostCards == 0
                      && g.EncounterDeck.Count == deckBefore - 1,
                    "변형 복제 돌: 뒷면 부스트 카드를 지금 뽑아 빌런에게 놓음",
                    "facedown=" + g.Villain.FacedownBoosts.Count + " deck " + deckBefore + "→" + g.EncounterDeck.Count);
            }

            // 7. 바이퍼의 야망(04055)·몰린 직원들(04071) — 위협 배치 창을 거친다
            {
                Game g = NewDuo(ui);
                ui.Chooser = p => p.Cancelable ? -1 : 0;
                Card s = g.NewCard("04055"); s.Zone = Zone.EncounterDeck;
                g.PutSideScheme(s, "테스트");
                Check(s.Threat == s.Def.BaseThreat + 2,
                    "바이퍼의 야망: 인당 추가 위협 배치", s.Def.BaseThreat + " → " + s.Threat);
                // 위협 배치 방지 난입(큰 힘에는 큰 책임이 따른다)이 제시되는지 확인
                Game g2 = NewDuo(ui);
                BothHeroes(g2);
                Card resp = g2.NewCard("01061"); resp.Zone = Zone.Hand; g2.Players[0].Hand.Add(resp);
                int promptsBefore = ui.Prompts.Count(p => p.Title.Contains("난입"));
                ui.Chooser = p => p.Cancelable ? -1 : 0;
                Card s2 = g2.NewCard("04055"); s2.Zone = Zone.EncounterDeck;
                g2.PutSideScheme(s2, "테스트");
                Check(ui.Prompts.Count(p => p.Title.Contains("난입")) > promptsBefore,
                    "바이퍼의 야망: 위협 배치 난입 창이 생략되지 않음");
            }
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
                ui.Chooser = p => p.Cancelable ? -1 : 0;
                // 조우 덱 맨 위를 부스트 2장짜리로 맞춘다
                Card top = g.NewCard("01189"); top.Zone = Zone.EncounterDeck; // 부스트 아이콘 확인용
                g.EncounterDeck.Insert(0, top);
                int icons = top.Def.Boost;
                Card s = g.NewCard("04071"); s.Zone = Zone.EncounterDeck;
                g.PutSideScheme(s, "테스트");
                Check(s.Threat == s.Def.BaseThreat + icons,
                    "몰린 직원들: 버린 부스트 아이콘만큼 위협 배치",
                    s.Def.BaseThreat + " → " + s.Threat + " icons=" + icons);
            }

            // 8. 눈에 띄지 않기(04038) — 순찰이 메인 음모 저지를 막는다
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-woman");
                g.Form = Form.Hero;
                g.SideSchemes.Clear();
                Card patrol = g.NewCard("50084"); // A.I.M. 병사 — 순찰
                patrol.Zone = Zone.Play;
                patrol.EngagedWith = g.Players[0];
                g.Minions.Add(patrol);
                if (g.Threat <= 0) g.Threat = 3;
                int threatBefore = g.Threat;
                ui.Chooser = p => 0;
                Card c = g.NewCard("04038");
                new MarvelChampionsPC.Engine.Cards.Handlers.InvisibilityHandler()
                    .ResolveEvent(MarvelChampionsPC.Engine.Cards.CardSystem.Runtime(g), c, new PaymentResult());
                Check(g.Threat == threatBefore,
                    "눈에 띄지 않기: 순찰 중 메인 음모 위협 제거 불가",
                    threatBefore + " → " + g.Threat);
            }
        }
    }
}
