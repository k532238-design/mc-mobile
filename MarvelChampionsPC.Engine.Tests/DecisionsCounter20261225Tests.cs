using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// 2026-12-25 결정 — 큰 힘에는 큰 책임이 따른다(30015)는 카운터성 수치 중
    /// 영속·임무 부가 음모 위협만 대상. 캐릭터 위 위협(모조 계열·닉 퓨리 슈트
    /// 50035a/b·경계 수준 50090b·공감의 표시 51017)과 리더 메인 음모 카운터
    /// (법률 자문 57035·동네 영웅 56183)는 대상 아님(현행 유지).
    /// 셋업·시작 위협·방해 키워드 위협도 대상 아님.
    /// </summary>
    public static partial class Program
    {
        private static Game DcGame(StubUi ui, int seed, out Card big)
        {
            Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", seed);
            g.Form = Form.Hero;
            g.Minions.Clear();
            g.SideSchemes.Clear();
            foreach (Card c in g.Hand.ToList()) g.DiscardFromHand(c);
            big = g.NewCard("30015");
            big.Zone = Zone.Hand;
            g.Hand.Add(big);
            ui.Prompts.Clear();
            return g;
        }

        private static Card DcSide(Game g, string code, int threat)
        {
            Card s = g.NewCard(code);
            s.Zone = Zone.Play;
            s.Threat = threat;
            g.SideSchemes.Add(s);
            return s;
        }

        private static int DcBigPrompts(StubUi ui) =>
            ui.Prompts.Count(p => p.PreviewCode == "30015");

        private static void DecisionsCounter20261225(StubUi ui)
        {
            Section("결정 카운터성 수치 30015 (2026-12-25)");
            ui.MultiChooser = null; ui.PayOverride = null; ui.OptionalDiscardChooser = null;

            // 1 영속 부가 음모 유전자 풀(45071): 제시되고, 쓰면 위협 대신 피해.
            {
                Game g = DcGame(ui, 20251225, out Card big);
                Card gp = DcSide(g, "45071", 4);
                int dmg0 = g.Identity.Damage;
                ui.Chooser = p => 0;   // 난입 사용
                g.W83PlaceGenePoolThreat(2, "테스트 유전자 풀");
                Check(DcBigPrompts(ui) == 1 && gp.Threat == 4 &&
                      g.Identity.Damage == dmg0 + 2 && !g.Hand.Contains(big),
                    "결정카운터-1 유전자 풀 45071 위협 배치 시 30015 제시·대신 피해",
                    "prompts=" + DcBigPrompts(ui) + " threat=" + gp.Threat +
                    " dmg=" + g.Identity.Damage);
            }

            // 2 영속 부가 음모 고대 의식(45163): 제시되고, 넘기면 위협이 놓이며
            //   임계(10) 판정까지 그대로 이어진다(8+3=11 → 5 제거 → 6).
            {
                Game g = DcGame(ui, 20251226, out Card big);
                Card ritual = DcSide(g, "45163", 8);
                ui.Chooser = p => -1;   // 넘어간다
                g.W83PlaceRitualThreat(3, "테스트 고대 의식");
                Check(DcBigPrompts(ui) == 1 && ritual.Threat == 6 && g.Hand.Contains(big),
                    "결정카운터-2 고대 의식 45163 위협 배치 시 30015 제시·넘기면 배치+임계 판정",
                    "prompts=" + DcBigPrompts(ui) + " threat=" + ritual.Threat);
            }

            // 3 임무 부가 음모: 재합류 위협 3 경로와 그림자 왕(45180a) 경로가
            //   같은 공용 배치(W83PlaceMissionThreat)를 타므로 둘 다 제시된다.
            {
                Game g = DcGame(ui, 20251227, out Card big);
                Card mission = DcSide(g, "45166a", 5);
                ui.Chooser = p => -1;
                int placed = g.W83PlaceMissionThreat(mission, 3, "익스퍼트 캠페인 재합류");
                Check(DcBigPrompts(ui) == 1 && placed == 3 && mission.Threat == 8 &&
                      g.Hand.Contains(big),
                    "결정카운터-3 임무 부가 음모 재합류 위협 3 배치 시 30015 제시",
                    "prompts=" + DcBigPrompts(ui) + " placed=" + placed +
                    " threat=" + mission.Threat);
            }
            {
                Game g = DcGame(ui, 20251228, out Card big);
                Card mission = DcSide(g, "45166a", 5);
                int dmg0 = g.Identity.Damage;
                ui.Chooser = p => 0;
                int placed = g.W83PlaceMissionThreat(mission, 4, "그림자 왕 (임무 반응)");
                Check(DcBigPrompts(ui) == 1 && placed == 0 && mission.Threat == 5 &&
                      g.Identity.Damage == dmg0 + 4 && !g.Hand.Contains(big),
                    "결정카운터-3 그림자 왕 45180a 임무 위협 배치 시 30015 제시·대신 피해",
                    "prompts=" + DcBigPrompts(ui) + " placed=" + placed +
                    " threat=" + mission.Threat + " dmg=" + g.Identity.Damage);
            }

            // 4 캐릭터 위 위협은 미제시 — 닉 퓨리 슈트(50035a)·경계 수준(50090b).
            {
                Game g = DcGame(ui, 20251229, out Card big);
                Card suit = g.NewCard("50035a");
                suit.Zone = Zone.Play;
                g.Play.Add(suit);
                Card alert = g.NewCard("50090b");
                alert.Zone = Zone.Play;
                g.Play.Add(alert);
                int dmg0 = g.Identity.Damage;
                ui.Chooser = p => 0;   // 창이 뜨면 써 버리므로 미제시 증거가 된다
                g.W91PlaceSuitThreat(g.Active, 2, "테스트 슈트");
                g.W92PlaceAlertThreat(1, "테스트 경계 수준");
                Check(DcBigPrompts(ui) == 0 && suit.Threat == 2 && alert.Threat == 1 &&
                      g.Identity.Damage == dmg0 && g.Hand.Contains(big),
                    "결정카운터-4 슈트 50035a·경계 수준 50090b 위협은 30015 미제시",
                    "prompts=" + DcBigPrompts(ui) + " suit=" + suit.Threat +
                    " alert=" + alert.Threat);
            }

            // 5 리더 메인 음모 카운터는 미제시 — 법률 자문(57035)이 메인 위협을
            //   리더 메인으로 옮겨도 창이 뜨지 않는다.
            {
                Game g = DcGame(ui, 20251230, out Card big);
                g.Threat = 2;
                g.W104OwnLeader = g.NewCard("57035");   // 리더 자리만 채운다
                g.W104OwnMainThreat = 0;
                int dmg0 = g.Identity.Damage;
                ui.Chooser = p => -1;
                g.W104ResourceUsed(g.NewCard("57035"));
                Check(DcBigPrompts(ui) == 0 && g.W104OwnMainThreat == 1 &&
                      g.Identity.Damage == dmg0 && g.Hand.Contains(big),
                    "결정카운터-5 법률 자문 57035 리더 메인 카운터는 30015 미제시",
                    "prompts=" + DcBigPrompts(ui) + " leaderThreat=" + g.W104OwnMainThreat);
            }

            // 6 셋업 시작 위협은 미제시 — 유전자 풀 셋업 배치(시작 위협+추가분).
            {
                Game g = DcGame(ui, 20251231, out Card big);
                ui.Chooser = p => 0;
                Card gp = g.W83SetupGenePool(1);
                Check(DcBigPrompts(ui) == 0 && gp.Threat == gp.Def.BaseThreat + 1 &&
                      g.Hand.Contains(big),
                    "결정카운터-6 유전자 풀 셋업 시작 위협은 30015 미제시",
                    "prompts=" + DcBigPrompts(ui) + " threat=" + gp.Threat);
            }

            ui.Chooser = p => 0;
        }
    }
}
