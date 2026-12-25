using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    public static partial class Program
    {
        // 구간44 8절 — 네 기사(four_horsemen) 다중 빌런 표시 격차.
        // PC 크루 배치·모바일 BoardSnapshot.MultiVillainOf 편입은 화면 코드라 여기서 못 보지만,
        // 그 전제가 되는 엔진 쪽(기사 4명·연결 음모 없음·비활성 기사 클릭 공격/대상 선택)을 고정한다.
        private static void FourHorsemenMultiVillain20261225(StubUi ui)
        {
            Section("구간44 — 네 기사 다중 빌런 대상·클릭 공격 (2026-12-25)");
            ui.MultiChooser = null; ui.PayOverride = null; ui.Chooser = p => 0;

            Game g = NewSetup(ui, "four_horsemen", Difficulty.Normal, "", "spider-man", 44);
            Check(g.IsFourHorsemen, "네 기사 시나리오 판정");
            Check(g.CrewVillains.Count == 4, "기사 4명 배치", g.CrewVillains.Count.ToString());
            Check(g.CrewSchemes.Count == 0, "기사별 연결 음모 없음(CrewSchemes 비어 있음)",
                g.CrewSchemes.Count.ToString());
            Check(g.CrewVillains.All(v => g.Enemies.Contains(v)), "기사 전원이 적 목록에 있음");
            Check(g.ActiveCrewVillain != null && g.Villain == g.ActiveCrewVillain,
                "활성 카운터 기사가 현재 빌런");

            Card nonActive = g.CrewVillains.First(v => v != g.ActiveCrewVillain);
            Card other = g.CrewVillains.Last(v => v != g.ActiveCrewVillain && v != nonActive);

            // 공격 이벤트 대상 선택(PickEnemy) — 비활성 기사도 후보에 있어야 한다.
            ChoicePrompt seen = null;
            ui.Chooser = p =>
            {
                seen = p;
                int idx = p.Options.FindIndex(o => ReferenceEquals(o.Tag, nonActive));
                return idx >= 0 ? idx : 0;
            };
            Card picked = g.PickEnemy("공격 대상", true, false);
            Check(picked == nonActive, "PickEnemy로 비활성 기사 선택 가능",
                picked != null ? picked.Name : "null");
            Check(seen != null && g.CrewVillains.All(v => seen.Options.Any(o => ReferenceEquals(o.Tag, v))),
                "PickEnemy 후보에 기사 4명 전원",
                seen != null ? seen.Options.Count.ToString() : "프롬프트 없음");
            Check(seen != null && seen.Options.Any(o => ReferenceEquals(o.Tag, g.ActiveCrewVillain)
                                                        && o.Label.Contains("★활성")),
                "PickEnemy 활성 기사 라벨에 ★활성");

            // '빌런에게 피해' 효과 대상(PickVillainForEffect) — 비활성 기사도 고를 수 있어야 한다.
            ui.Chooser = p =>
            {
                int idx = p.Options.FindIndex(o => ReferenceEquals(o.Tag, other));
                return idx >= 0 ? idx : 0;
            };
            Card effectTarget = g.PickVillainForEffect("대상 빌런");
            Check(effectTarget == other, "PickVillainForEffect로 비활성 기사 선택 가능",
                effectTarget != null ? effectTarget.Name : "null");

            // 보드 클릭 기본 공격(HeroAttackTarget) — 비활성 기사를 직접 때릴 수 있어야 한다.
            ui.Chooser = p => 0;
            g.Form = Form.Hero;
            g.Identity.Exhausted = false;
            g.RecalcIdentity();
            int before = nonActive.Damage;
            g.HeroAttackTarget(nonActive);
            Check(nonActive.Damage > before, "비활성 기사 클릭 기본 공격 피해 적용",
                before + " -> " + nonActive.Damage);
        }
    }
}
