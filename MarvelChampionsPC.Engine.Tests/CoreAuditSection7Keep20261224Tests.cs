using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// 2026-12-24 전수조사 구간 7(태스크마스터·졸라·레드 스컬) 후속 킵 수정 회귀 테스트.
    /// 덱 판정: 뽑기는 재셔플 후 계속, 버리기는 재셔플 후 중단, 확인은 있는 것까지만.
    /// </summary>
    public static partial class Program
    {
        private static void S7Fill(Game g, List<Card> zone, Zone z, string code, int n)
        {
            for (int i = 0; i < n; i++)
            {
                Card c = g.NewCard(code);
                c.Zone = z;
                zone.Add(c);
            }
        }

        private static void CoreAuditSection7Keep20261224(StubUi ui)
        {
            Section("전수조사 구간7 후속 킵 (2026-12-24)");

            // 1. 잠자는 자(04130) 체력 인당 + 돌연변이 특성 데이터
            {
                Game g = NewDuo(ui, "red_skull", Difficulty.Normal, "hydra_patrol", "hawkeye", "spider-woman");
                Card sleeper = g.NewCard("04130");
                g.PutMinion(sleeper, false);
                Check(sleeper.MaxHp == 10, "잠자는 자: 2인 최대 체력 5[per hero]=10",
                    "maxHp=" + sleeper.MaxHp);
                Check(g.NewCard("04114").Def.Traits.Contains("Mutate")
                      && !g.NewCard("04114").Def.Traits.Contains("Mutant"),
                    "궁극의 생체종: 특성 Hydra. Mutate.");
            }

            // 2. 웨이브2 부가 음모 시작 위협 인당 전수 (고정값은 그대로)
            {
                Game g = NewDuo(ui);
                var per2 = new[] { "04070", "04091", "04108", "04123", "04143", "04154" };
                var per3 = new[] { "04092", "04124", "04139", "04141", "04142" };
                Check(per2.All(c => g.SideSchemeBaseThreat(g.NewCard(c)) == 4),
                    "웨이브2 부가 음모: 2[per hero] 6장 2인 시작 위협 4");
                Check(per3.All(c => g.SideSchemeBaseThreat(g.NewCard(c)) == 6),
                    "웨이브2 부가 음모: 3[per hero] 5장 2인 시작 위협 6");
                Check(g.SideSchemeBaseThreat(g.NewCard("04107")) == 5
                      && g.SideSchemeBaseThreat(g.NewCard("04122")) == 1,
                    "웨이브2 부가 음모: 고정값(04107=5·04122=1)은 인원 안 곱함");
            }

            // 3. 과거 말살(04142) 2인 격파 시 부가 음모 버린 더미 라우팅
            {
                Game g = NewDuo(ui, "red_skull", Difficulty.Normal, "hydra_patrol", "hawkeye", "spider-woman");
                Card s = g.NewCard("04142"); s.Zone = Zone.Play; s.Threat = 1;
                g.SideSchemes.Add(s);
                ui.Chooser = p => -1;   // 과거 말살: 그만 고른다
                using (g.As(g.Players[0]))
                    g.RemoveThreat(s, 5, "테스트", ThreatRemovalSource.HeroThwart);
                Check(!g.SideSchemes.Contains(s) && !g.EncounterDiscard.Contains(s),
                    "과거 말살 2인: 격파 후 조우 버린 더미가 아니라 부가 음모 버린 더미로");
            }

            // 4. 개량 공격 업그레이드(04160b) 히어로 반응 — 일상 형태에서는 묻지 않음
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
                Card up = g.NewCard("04160b"); up.Zone = Zone.Play; g.Play.Add(up);
                g.Form = Form.AlterEgo;
                g.LastMinionDefeatCredit = g.Active;
                int hand0 = g.Hand.Count;
                int prompts0 = ui.Prompts.Count(p => p.Title.Contains("개량 공격"));
                ui.Chooser = p => 0;
                g.V192AfterMinionDefeated(null);
                Check(g.Hand.Count == hand0
                      && ui.Prompts.Count(p => p.Title.Contains("개량 공격")) == prompts0,
                    "개량 공격 업그레이드: 일상 형태에서는 반응 창 없음");
            }

            // 5. 개량 방어 업그레이드(04161b) — 동료 방어도 제시, 일상 형태는 제외
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
                Card up = g.NewCard("04161b"); up.Zone = Zone.Play; g.Play.Add(up);
                Card ally = PutMinionForTest(g, "01083");   // 동료 카드로 대체(방어 뒤 훅 직접 호출)
                g.Minions.Remove(ally); ally.Zone = Zone.Play; g.Play.Add(ally);
                g.Form = Form.Hero;
                int hand0 = g.Hand.Count;
                ui.Chooser = p => 0;
                g.W73AfterAllyDefended(ally);
                Check(g.Hand.Count == hand0 + 1 && up.Exhausted,
                    "개량 방어 업그레이드: 동료 방어 뒤에도 제시되어 뽑음",
                    $"hand {hand0}->{g.Hand.Count}");
            }

            // 6. 덱 판정 — 버리기는 재셔플 후 중단 / 뽑기는 계속 / 확인은 있는 만큼만
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
                g.Deck.Clear(); g.Discard.Clear(); g.Hand.Clear();
                S7Fill(g, g.Deck, Zone.Deck, "01083", 2);
                S7Fill(g, g.Discard, Zone.Discard, "01083", 5);
                int facedown0 = g.Active.FacedownEncounters.Count;
                var gone = g.DiscardTopCards(5, "테스트 버리기");
                Check(gone.Count == 2, "덱 버리기: 덱 2장에서 5장 버리려 해도 2장만 버림",
                    "gone=" + gone.Count);
                Check(g.Active.FacedownEncounters.Count == facedown0 + 1 && g.Deck.Count == 7,
                    "덱 버리기: 비면 재순환+뒷면 조우 카드, 새 덱에서 더 안 버림",
                    $"deck={g.Deck.Count}, discard={g.Discard.Count}");

                g.Deck.Clear(); g.Discard.Clear(); g.Hand.Clear();
                S7Fill(g, g.Deck, Zone.Deck, "01083", 1);
                S7Fill(g, g.Discard, Zone.Discard, "01083", 5);
                g.DrawToHand(3, silent: true);
                Check(g.Hand.Count == 3, "덱 뽑기: 재셔플 후 계속 뽑아 3장",
                    "hand=" + g.Hand.Count);

                g.Deck.Clear(); g.Discard.Clear();
                S7Fill(g, g.Deck, Zone.Deck, "01083", 2);
                S7Fill(g, g.Discard, Zone.Discard, "01083", 5);
                facedown0 = g.Active.FacedownEncounters.Count;
                var looked = g.TakeTopPlayerCards(5);
                Check(looked.Count == 2 && g.Discard.Count == 5
                      && g.Active.FacedownEncounters.Count == facedown0,
                    "덱 확인: 있는 2장까지만 보고 재셔플해 마저 보지 않음",
                    $"looked={looked.Count}, discard={g.Discard.Count}");
            }

            // 7. 대혼란(04144) — 덱이 비면 재순환+뒷면 조우, 새 덱에서 더 안 버림
            {
                Game g = NewSetup(ui, "red_skull", Difficulty.Normal, "hydra_patrol", "hawkeye");
                g.Deck.Clear(); g.Discard.Clear();
                S7Fill(g, g.Deck, Zone.Deck, "01085", 2);       // [energy]
                S7Fill(g, g.Discard, Zone.Discard, "01083", 4);
                int facedown0 = g.Active.FacedownEncounters.Count;
                Card s = g.NewCard("04144");
                ui.Chooser = p => 0;
                g.PutSideScheme(s, "테스트", true);
                Check(g.Active.FacedownEncounters.Count == facedown0 + 1,
                    "대혼란: 버리는 도중 덱이 비면 뒷면 조우 카드 1장");
                Check(g.Deck.Count == 6 && s.Threat == 1,
                    "대혼란: 2장만 버리고 재순환, 자원 종류 1종 위협 1",
                    $"deck={g.Deck.Count}, threat={s.Threat}");
            }

            // 8. 하이드라 증원(04143) 강제 선택 — 취소해도 하수인을 버린다
            {
                Game g = NewSetup(ui, "red_skull", Difficulty.Normal, "hydra_patrol", "hawkeye");
                Card m1 = PutMinionForTest(g, "04152");
                Card m2 = PutMinionForTest(g, "04153");
                Card s = g.NewCard("04143"); s.Zone = Zone.Play; s.Threat = 1;
                g.SideSchemes.Add(s);
                ui.Chooser = p => -1;   // 취소 시도
                g.RemoveThreat(s, 5, "테스트", ThreatRemovalSource.HeroThwart);
                Check(g.Minions.Count == 1,
                    "하이드라 증원: 취소로 건너뛰지 못하고 하수인 1명 버림",
                    "minions=" + g.Minions.Count);
            }

            // 9. 본문 무효 시 키워드 꺼짐 (04101 관통·원거리, 04148 장착 관통)
            {
                Game g = NewSetup(ui, "taskmaster", Difficulty.Normal, "hydra_patrol", "hawkeye");
                Card hunter = PutMinionForTest(g, "04101");
                Check(g.AttackHasPiercing(hunter) && g.AttackHasRanged(hunter),
                    "하이드라 사냥꾼: 평소 관통·원거리");
                g.VivianBlankedCards.Add(hunter);
                Check(!g.AttackHasPiercing(hunter) && !g.AttackHasRanged(hunter),
                    "하이드라 사냥꾼: 본문 무효면 관통·원거리 없음");
                Card knife = g.NewCard("04148");
                g.Villain.Attachments.Add(knife);
                Check(g.AttackHasPiercing(g.Villain), "전투 나이프: 빌런 공격 관통");
                g.VivianBlankedCards.Add(knife);
                Check(!g.AttackHasPiercing(g.Villain), "전투 나이프: 본문 무효면 관통 없음");
            }
        }
    }
}
