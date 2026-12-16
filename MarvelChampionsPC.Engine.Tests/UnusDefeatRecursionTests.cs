using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// 강화 봇 검수 구간 A — 우누스 스택 오버플로 4건 회귀.
    /// (deadpool expert 6567077 · wolverine normal 12102458 ·
    ///  nova expert 20425327 · x23 normal 21351850, 전부 --strong)
    ///
    /// 원인: 유전자 실험(45066)이 붙은 인피니트 병사(45069)가 격파되면
    /// DefeatMinion 훅(Minions.Remove 전)이 유전자 풀에 위협 2를 놓고
    /// → W83RefreshInfinites가 아직 플레이에 있고 피해 ≥ 체력인 같은 병사를
    /// 다시 DefeatMinion → 위협 +2 … 무한 재귀였다.
    /// 수정: 격파 처리 중인 하수인의 재진입만 차단(다른 하수인은 그대로 격파).
    /// </summary>
    public static partial class Program
    {
        private static Card UnusSoldierWithGeneExperiment(Game g, bool lethal = true)
        {
            Card soldier = g.NewCard("45069");          // 인피니트 병사
            soldier.Zone = Zone.Play;
            soldier.MaxHp = soldier.Def.Hp;
            soldier.EngagedWith = g.Active;
            g.Minions.Add(soldier);
            Card experiment = g.NewCard("45066");       // 유전자 실험 (격파될 때 유전자 풀 위협 2)
            experiment.Zone = Zone.Play;
            experiment.Host = soldier;
            soldier.Attachments.Add(experiment);
            g.W83InfiniteSoldierEntered(soldier);       // 유전자 풀 눈금(체력 +3) 반영
            if (lethal) soldier.Damage = soldier.MaxHp; // 치명 피해 상태
            return soldier;
        }

        private static void UnusDefeatRecursion(StubUi ui)
        {
            Section("강화 봇 구간 A — 우누스 격파 재귀 (45066×45069)");
            ui.Chooser = p => 0;
            string module = CardDatabase.Scenario("unus").Recommend;

            // ── 1) 병사 1명: 위협은 정확히 +2 한 번만, 병사는 격파된다
            Game g = NewSetup(ui, "unus", Difficulty.Expert, module, "deadpool");
            g.Minions.Clear();
            Check(g.GenePool != null, "우누스 셋업: 유전자 풀(45071) 플레이에 있음");
            g.GenePool.Threat = 9;                      // 체력 +3 눈금 이상
            Card soldier = UnusSoldierWithGeneExperiment(g);
            g.DefeatMinion(soldier);                    // 수정 전에는 여기서 스택 오버플로
            Check(!g.Minions.Contains(soldier), "45069+45066 격파: 플레이에서 제거됨");
            Check(g.GenePoolThreat == 11, "45066 강제 난입: 유전자 풀 위협 9→11 (+2 한 번만)",
                "threat=" + g.GenePoolThreat);

            // ── 2) 병사 2명 모두 치명 피해: 안쪽 갱신이 다른 병사도 격파한다
            //    (재진입 가드가 다른 하수인의 격파까지 막으면 안 된다)
            g = NewSetup(ui, "unus", Difficulty.Expert, module, "deadpool");
            g.Minions.Clear();
            g.GenePool.Threat = 9;
            // 둘 다 투입한 뒤에 치명 피해를 줘야 한다 — 먼저 치명 상태면 두 번째 투입
            // 시점의 W83RefreshInfinites가 첫 병사를 그 자리에서 격파해 버린다.
            Card first = UnusSoldierWithGeneExperiment(g, lethal: false);
            Card second = UnusSoldierWithGeneExperiment(g, lethal: false);
            first.Damage = first.MaxHp;
            second.Damage = second.MaxHp;
            g.DefeatMinion(first);
            Check(!g.Minions.Contains(first) && !g.Minions.Contains(second),
                "병사 2명: 갱신 경유로 둘 다 격파됨");
            Check(g.GenePoolThreat == 13, "병사 2명: 유전자 풀 위협 9→13 (각 +2)",
                "threat=" + g.GenePoolThreat);

            // ── 3) 가드는 격파 처리 중에만 — 같은 카드가 다시 들어오면 또 격파 가능
            first.Zone = Zone.Play;
            first.MaxHp = first.Def.Hp;
            first.Damage = first.MaxHp;
            first.EngagedWith = g.Active;
            g.Minions.Add(first);
            g.DefeatMinion(first);
            Check(!g.Minions.Contains(first), "재등장한 같은 카드도 다시 격파됨 (가드 해제 확인)");
        }
    }
}
