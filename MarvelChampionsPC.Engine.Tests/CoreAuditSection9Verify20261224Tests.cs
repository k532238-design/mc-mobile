using System;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>2026-12-24 구간 9 재검수(원문·코드 직접 대조)에서 찾은 구멍 회귀 테스트.</summary>
    public static partial class Program
    {
        private static void CoreAuditSection9Verify20261224(StubUi ui)
        {
            Section("전수조사 구간9 재검수 (2026-12-24)");
            ui.MultiChooser = null;
            ui.PayOverride = null;

            // 1. 감옥의 혼란(07011) — 장착 업그레이드도 "조종하는 업그레이드"다
            {
                Game g = NewSetup(ui, "wrecking_crew", Difficulty.Normal, "", "spider-man");
                g.Play.Clear();
                Card up = g.NewCard("01008");   // 웹슈터(업그레이드)
                up.Zone = Zone.Play; up.Host = g.Identity;
                g.Identity.Attachments.Add(up);
                int facedown = g.Active.FacedownEncounters.Count;
                ui.Chooser = p => 0;   // 업그레이드 버리기
                g.ResolveEncounter(g.NewCard("07011"));
                Check(!g.Identity.Attachments.Contains(up) &&
                      g.Active.FacedownEncounters.Count == facedown + 1,
                    "감옥의 혼란: 장착 업그레이드만 있어도 버릴 수 있고 마지막이면 쇄도",
                    facedown + "→" + g.Active.FacedownEncounters.Count);

                // 위협 쪽을 고르면 장착 업그레이드까지 세어 위협을 놓는다
                Game g2 = NewSetup(ui, "wrecking_crew", Difficulty.Normal, "", "spider-man");
                g2.Play.Clear();
                Card up2 = g2.NewCard("01008");
                up2.Zone = Zone.Play; up2.Host = g2.Identity;
                g2.Identity.Attachments.Add(up2);
                Card up3 = g2.NewCard("01017");
                up3.Zone = Zone.Play; g2.Play.Add(up3);
                int threat = g2.CrewSchemes[g2.ActiveCrewIndex].Threat;
                ui.Chooser = p => 1;   // 위협 놓기
                g2.ResolveEncounter(g2.NewCard("07011"));
                Check(g2.CrewSchemes[g2.ActiveCrewIndex].Threat == threat + 2,
                    "감옥의 혼란: 위협 수는 장착 업그레이드 포함",
                    threat + "→" + g2.CrewSchemes[g2.ActiveCrewIndex].Threat);

                // ★부스트도 장착 업그레이드를 버린다
                Game g3 = NewSetup(ui, "wrecking_crew", Difficulty.Normal, "", "spider-man");
                g3.Play.Clear();
                Card up4 = g3.NewCard("01008");
                up4.Zone = Zone.Play; up4.Host = g3.Identity;
                g3.Identity.Attachments.Add(up4);
                g3.LastBoostKind = BoostKind.Attack;
                g3.LastAttackUndefended = true;
                ui.Chooser = p => 0;
                g3.ResolveCrewBoost(g3.NewCard("07011"), true);
                Check(!g3.Identity.Attachments.Contains(up4),
                    "감옥의 혼란 부스트: 장착 업그레이드를 버린다");
            }

            // 2. 쌓아 올려라!(07034) 강타자 — 장착 업그레이드도 최고 비용 후보
            {
                Game g = NewSetup(ui, "wrecking_crew", Difficulty.Normal, "", "spider-man");
                g.Play.Clear();
                Card sup = g.NewCard("01015");   // 서포트 비용 1
                sup.Zone = Zone.Play; g.Play.Add(sup);
                Card up = g.NewCard("01017");    // 업그레이드 비용 2(장착)
                up.Zone = Zone.Play; up.Host = g.Identity;
                g.Identity.Attachments.Add(up);
                Card scheme = g.CrewSchemes[2];   // 파일드라이버 부가 음모
                scheme.Threat = 9;
                ui.Chooser = p => -1;   // 위협 방지 난입 거절
                g.AddCrewThreat(2, 1, "테스트");
                Check(!g.Identity.Attachments.Contains(up) && g.Play.Contains(sup) &&
                      scheme.Threat == 3,
                    "쌓아 올려라!: 장착 업그레이드가 최고 비용이면 그걸 버린다",
                    "threat=" + scheme.Threat);
            }

            // 3. 빌런 본문 무효 — 암약 위협은 자기 부가 음모가 아니라 메인 음모로
            {
                Game g = NewSetup(ui, "wrecking_crew", Difficulty.Normal, "", "spider-man");
                g.Hand.Clear();
                g.SetActiveCrew(0, "테스트");   // 레커 암약 2
                g.EncounterDeck[0] = g.NewCard("07008");   // 부스트 아이콘 0
                g.VivianBlankedCards.Add(g.CrewVillains[0]);
                int mainThreat = g.Threat;
                int schemeThreat = g.CrewSchemes[0].Threat;
                ui.Chooser = p => -1;
                int placed = g.CrewSchemeOnly(0, "테스트");
                Check(placed == 2 && g.Threat == mainThreat + 2 &&
                      g.CrewSchemes[0].Threat == schemeThreat,
                    "빌런 본문 무효: 암약 위협은 메인 음모로",
                    "placed=" + placed + " main " + mainThreat + "→" + g.Threat);
            }

            // 4. 부가 음모 본문 무효 — "이탈 불가"가 사라져 위협 0이면 격파된다
            {
                Game g = NewSetup(ui, "wrecking_crew", Difficulty.Normal, "", "spider-man");
                Card scheme = g.CrewSchemes[0];
                scheme.Threat = 1;
                g.VivianBlankedCards.Add(scheme);
                ui.Chooser = p => 0;
                g.RemoveThreat(scheme, 1, "테스트");
                Check(!g.SideSchemes.Contains(scheme),
                    "크루 부가 음모 본문 무효: 위협 0이면 격파되어 이탈");
            }

            // 5. 메인 음모 본문 무효 — 탈옥 강제 반응(각 부가 음모 +1·활성 이동) 없음
            {
                Game g = NewSetup(ui, "wrecking_crew", Difficulty.Normal, "", "spider-man");
                g.Form = Form.AlterEgo;
                g.Hand.Clear();
                foreach (Card s in g.CrewSchemes) s.Threat = 1;
                g.CrewSchemes[3].Threat = 5;   // 불도저가 최다 — 탈옥이 돌면 활성이 옮겨감
                g.VivianBlankedCards.Add(g.MainScheme);
                ui.Chooser = p => -1;
                g.RunWreckingCrewVillainPhase();
                Check(g.ActiveCrewIndex == 0 && g.CrewSchemes[1].Threat == 1 &&
                      g.CrewSchemes[2].Threat == 1 && g.CrewSchemes[3].Threat == 5,
                    "탈옥 본문 무효: 각 부가 음모 위협·활성 이동 없음",
                    "active=" + g.ActiveCrewIndex +
                    " threats=" + string.Join(",", g.CrewSchemes.Select(s => s.Threat)));
            }
        }
    }
}
