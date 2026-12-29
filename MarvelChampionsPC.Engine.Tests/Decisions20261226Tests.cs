using System;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// 결정 3건(2026-12-26).
    /// 1) 단수 부스트 금지 문구도 추가분까지 전부 금지(뒷면 부스트 공개는 유지).
    /// 2) 최대 체력 감소 격파의 격파자는 플레이어.
    /// 3) 간접 전환 시 부수 효과가 해결된 방어 카드는 복원하지 않고 효과 유지
    ///    (순수 방어 보정·방어 모드 카드 복원은 종전대로).
    ///    → 2026-12-29 RRG 정정: ★부스트 27122로 간접이 돼도 방어 선언은 유지 — 방어 카드는 쓰고 DEF·방지로
    ///    줄고 남은 피해만 간접으로 배정한다(필사의 방어: DEF 2+2=4 → 남은 1점만 간접).
    /// </summary>
    public static partial class Program
    {
        private static void Decisions20261226(StubUi ui)
        {
            Section("결정 3건 — 부스트 전부 금지·최대 체력 격파자·간접 전환 부수 효과 (2026-12-26)");
            ui.MultiChooser = null; ui.PayOverride = null; ui.OptionalDiscardChooser = null;
            ui.Chooser = p => p.Cancelable ? -1 : 0;

            // ── 1a) 전부 금지: 이미 주어진 뒷면 부스트(★추가 부스트 카드)는 공개되지만
            //        ★추가분은 새로 주지 않는다.
            {
                Game g = I13Game(ui, 62601);
                Card facedown = g.NewCard("01164");   // 타이타니아의 분노 — ★추가 부스트 1장
                facedown.Zone = Zone.SetAside; facedown.FaceDown = true;
                g.Villain.FacedownBoosts.Add(facedown);
                Card top = g.NewCard("01153");
                top.Zone = Zone.EncounterDeck;
                g.EncounterDeck.Insert(0, top);
                int icons = g.DrawBoostCards(1, "테스트", BoostKind.Attack, 0, g.Villain,
                    boostForbidden: true);
                Check(g.BoostCards.Count == 1 && g.BoostCards[0] == facedown &&
                      g.EncounterDeck.Contains(top) && icons == facedown.Def.Boost,
                    "결정1 전부 금지 — 뒷면 부스트는 공개, ★추가분은 주지 않음",
                    $"boostCards={g.BoostCards.Count} icons={icons}");
                g.ClearBoostState();
            }

            // ── 1b) 대조군: 금지 아니면 ★추가분이 뽑힌다.
            {
                Game g = I13Game(ui, 62602);
                Card facedown = g.NewCard("01164");
                facedown.Zone = Zone.SetAside; facedown.FaceDown = true;
                g.Villain.FacedownBoosts.Add(facedown);
                Card top = g.NewCard("01153");
                top.Zone = Zone.EncounterDeck;
                g.EncounterDeck.Insert(0, top);
                g.DrawBoostCards(0, "테스트", BoostKind.Attack, 0, g.Villain);
                Check(g.BoostCards.Count == 2 && !g.EncounterDeck.Contains(top),
                    "결정1 대조군 — 금지 아니면 ★추가분이 뽑힌다",
                    $"boostCards={g.BoostCards.Count}");
                g.ClearBoostState();
            }

            // ── 1c) 하수인 금지(권력과 퇴폐 재활성화): 클로(51032) 강제 난입 추가분도 없다.
            {
                Game g = I13Game(ui, 62603);
                Card claw = S2Minion(g, "51032", 10);
                Card top = g.NewCard("01153");
                top.Zone = Zone.EncounterDeck;
                g.EncounterDeck.Insert(0, top);
                g.W84SkipMinionBoost = claw;
                ui.Chooser = p => p.Cancelable ? -1 : 0;
                g.MinionAttack(claw);
                Check(g.EncounterDeck.Contains(top),
                    "결정1 하수인 전부 금지 — 클로 추가 부스트도 주지 않음");
            }

            // ── 1d) 지연 공개 중 추가 지급(하푼)도 금지 활성화에서는 막힌다.
            {
                Game g = I13Game(ui, 62604);
                Card top = g.NewCard("01153");
                top.Zone = Zone.EncounterDeck;
                g.EncounterDeck.Insert(0, top);
                g.DeferAttackBoost(g.Villain, 0, () => 0, boostForbidden: true);
                bool gave = g.GiveAdditionalPendingBoost(g.Villain);
                Check(!gave && g.EncounterDeck.Contains(top),
                    "결정1 전부 금지 — 하푼 추가 지급도 막힘");
                g.DiscardPendingAttackBoost(g.Villain);
                g.DeferAttackBoost(g.Villain, 0, () => 0);
                bool gaveControl = g.GiveAdditionalPendingBoost(g.Villain);
                Check(gaveControl && !g.EncounterDeck.Contains(top),
                    "결정1 대조군 — 금지 아니면 하푼 추가 지급 가능");
                g.DiscardPendingAttackBoost(g.Villain);
            }

            // ── 1e) 빌런 암약 금지: 추가 부스트 예약이 있어도 전부 금지.
            //        (마스터 몰드도 같은 schemeBoostForbidden 경로를 탄다.)
            {
                Game g = I13Game(ui, 62605);
                g.Form = Form.AlterEgo; g.RecalcIdentity();
                Card top = g.NewCard("01153");
                top.Zone = Zone.EncounterDeck;
                g.EncounterDeck.Insert(0, top);
                g.VillainExtraBoostCards = 1;
                g.W84SkipVillainSchemeBoost = true;
                ui.Chooser = p => p.Cancelable ? -1 : 0;
                g.VillainActivation();
                Check(g.EncounterDeck.Contains(top),
                    "결정1 빌런 암약 — 단수 금지 문구도 추가분까지 전부 금지");
            }

            // ── 2a) 최대 체력 감소 격파: 조우 해결 중 플레이어 반응으로 보정을
            //        제거해도 격파자는 그 플레이어, 우선 표적 보상도 그 플레이어에게.
            //        잔존 근사 11 — 보정은 MaxHp 게터 동적 보정이라 기본값은 인쇄
            //        체력 3이어야 한다(옛 5는 이탈 핸들러가 기본값에서 직접 깎던
            //        방식 기준이라, 보정 제거 뒤에도 5가 남아 피해 4로 안 죽었다).
            //        기본 3 + 유전자 강화 3 = 6, 피해 4 → 제거 시 3이라 격파.
            {
                Game g = I13Game(ui, 62606);
                Card minion = S2Minion(g, "01101", 3);
                minion.Damage = 4;
                Card gene = S2Attach(g, minion, "01163");   // 유전자 강화 +3
                S2Attach(g, minion, "33007");               // 우선 표적
                Card playerCard = CaPlay(g, g.Active, "01017");
                int hand0 = g.Hand.Count;
                using (g.AsEncounterEffect())
                using (g.EffectScope(playerCard))
                    g.DiscardFromPlay(gene, "테스트");
                Check(!g.Minions.Contains(minion) &&
                      g.LastMinionDefeatCredit == g.Active &&
                      g.Hand.Count == hand0 + 2,
                    "결정2 최대 체력 감소 격파 — 격파자는 플레이어, 우선 표적 2장도 그 플레이어",
                    $"credit={(g.LastMinionDefeatCredit == null ? "null" : "player")} hand={g.Hand.Count - hand0}");
            }

            // ── 2b) 대조군: 조우 효과가 보정을 제거하면 격파자 없음. (기본 3+3=6, 피해 4)
            {
                Game g = I13Game(ui, 62607);
                Card minion = S2Minion(g, "01101", 3);
                minion.Damage = 4;
                Card gene = S2Attach(g, minion, "01163");
                Card encounterCard = g.NewCard("01163");
                using (g.AsEncounterEffect())
                using (g.EffectScope(encounterCard))
                    g.DiscardFromPlay(gene, "테스트");
                Check(!g.Minions.Contains(minion) && g.LastMinionDefeatCredit == null,
                    "결정2 대조군 — 조우 효과로 보정 제거 시 격파자 없음");
            }

            // ── 2c) 징집(56080) 장착 이탈로 최대 체력이 줄어 격파되는 경우도 동일.
            //        (기본 3 + 징집 2 = 5, 피해 4 → 이탈 시 3이라 격파)
            {
                Game g = I13Game(ui, 62608);
                Card minion = S2Minion(g, "01101", 3);
                minion.Damage = 4;
                Card drafted = S2Attach(g, minion, "56080");
                g.W102DiscardAttachment(drafted, "테스트");
                Check(!g.Minions.Contains(minion) &&
                      g.LastMinionDefeatCredit == g.Active,
                    "결정2 징집 이탈 — 최대 체력 감소 격파, 격파자는 플레이어");
            }

            // ── 3) 간접 전환: 필사의 방어(부수 효과 있는 방어 카드)는 쓴 채로 남고, 기본 방어 DEF 2 + +2 = 4로
            //       공격 5를 1까지 줄인 뒤 남은 1점만 간접 피해로 배정된다(2026-12-29 RRG 정정).
            {
                Game g = I13Game(ui, 62609);
                Card desperate = I13Hand(g, g.Active, "09015");   // 필사의 방어
                Card res = I13Hand(g, g.Active, "01088");
                I13StackBoost(g, "27122");   // 간접 전환 부스트
                int dmg0 = g.Identity.Damage;
                ui.Chooser = LcChooser("hero", "필사의 방어", g.Identity);
                g.VillainAttacks("테스트");
                Check(g.Discard.Contains(desperate) && g.Discard.Contains(res) &&
                      !g.Hand.Contains(desperate) && !g.Hand.Contains(res) &&
                      g.Identity.Damage == dmg0 + 1,
                    "결정3 간접 전환 — 필사의 방어 카드·결제는 소모 유지, DEF+2로 줄인 남은 간접 1점 배정",
                    $"damage={g.Identity.Damage}");
            }
        }
    }
}
