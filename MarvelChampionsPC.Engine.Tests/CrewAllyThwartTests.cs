using System;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// 2026-12-19 — 렉킹 크루에서 동료가 빌런 각각의 음모를 저지 못 한다는 보고.
    /// 모바일 조준이 대상을 버리고 뒤이어 뜨는 "음모 선택" 창에 자동 응답하던
    /// 방식이라, 보정 제안 창이 먼저 뜨면 자동 응답이 버려졌다. 이제 PC판처럼
    /// 대상을 직접 넘기므로, 엔진 쪽에서는 빌런별 음모(CrewSchemes)를 직접
    /// 골라 저지하면 선택 창 없이 바로 위협이 줄어야 한다.
    /// </summary>
    public static partial class Program
    {
        private static void CrewAllyThwart(StubUi ui)
        {
            Section("렉킹 크루 동료 빌런별 음모 직접 저지 (2026-12-19)");
            ui.MultiChooser = null;
            ui.PayOverride = null;

            Game g = NewSetup(ui, "wrecking_crew", Difficulty.Normal, "", "spider-man");
            g.Form = Form.Hero;
            Card ally = g.NewCard("01083");   // 모킹버드, 저지 1
            ally.Zone = Zone.Play;
            g.Play.Add(ally);
            Card scheme = g.CrewSchemes[1];
            int before = scheme.Threat;
            ui.Chooser = p => { throw new InvalidOperationException("선택 창 없이 즉시 저지되어야 함: " + p.Title); };
            try
            {
                g.AllyThwart(ally, scheme);
                Check(scheme.Threat == before - ally.Def.Thw,
                    "동료가 빌런별 음모를 직접 저지하면 위협이 준다",
                    before + " -> " + scheme.Threat);
                Check(ally.Exhausted, "저지 후 동료 소진");
            }
            catch (Exception ex) { Check(false, "빌런별 음모 직접 저지", ex.Message); }

            // 비활성 빌런 직접 공격도 대상을 직접 넘기면 바로 된다.
            Game g2 = NewSetup(ui, "wrecking_crew", Difficulty.Normal, "", "spider-man");
            g2.Form = Form.Hero;
            Card ally2 = g2.NewCard("01083");
            ally2.Zone = Zone.Play;
            g2.Play.Add(ally2);
            Card target = g2.CrewVillains.First(v => v != g2.Villain);
            ui.Chooser = p => { throw new InvalidOperationException("선택 창 없이 즉시 공격되어야 함: " + p.Title); };
            try
            {
                g2.AllyAttack(ally2, target);
                Check(target.Damage == ally2.Def.Atk,
                    "동료가 비활성 빌런을 직접 공격한다", target.Damage.ToString());
            }
            catch (Exception ex) { Check(false, "비활성 빌런 직접 공격", ex.Message); }
            ui.Chooser = p => 0;
        }
    }
}
