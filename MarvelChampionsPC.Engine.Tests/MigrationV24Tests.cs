using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;
using MarvelChampionsPC.Engine.Cards;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// v2.4 3단계-③-ⓐ — 코어·조우 잔여 이관 + 빌런/메인 음모/환경 트리거 + `EventCostPenalty` 복구 확인.
    ///
    /// 확인하는 것:
    ///  1. `EventCostPenalty`(신체적 피로)가 **이관된** 이벤트 카드에서도 1회 후 해제되는가(v2.0.0 동작).
    ///  2. 빌런 공개 · 메인 음모 공개 · 환경 강제 반응 트리거가 등록되어 디스패치되는가.
    ///  3. 코어 배반 · 하수인 등장 · 부가 음모 등장 · 장착이 새 시스템으로 처리되는가.
    /// </summary>
    public static partial class Program
    {
        private static void MigrationV24Tests()
        {
            Section("v2.4 3단계-③-ⓐ — 사건 카드 페널티 복구 · 새 트리거");
            var ui = new StubUi();

            // ① 등록 확인
            Check(CardSystem.IsRegistered("04059", CardTrigger.VillainReveal), "빌런 공개 등록(04059 크로스본즈 II)");
            Check(CardSystem.IsRegistered("01095", CardTrigger.VillainReveal), "빌런 공개 등록(01095 라이노 II)");
            Check(CardSystem.IsRegistered("04061", CardTrigger.MainSchemeReveal), "메인 음모 공개 등록(04061)");
            Check(CardSystem.IsRegistered("04080", CardTrigger.EnvironmentResponse), "환경 반응 등록(04080 울창한 숲)");
            Check(CardSystem.IsRegistered("01186", CardTrigger.Treachery), "코어 배반 등록(01186 전진)");
            Check(CardSystem.IsRegistered("01103", CardTrigger.MinionEnter), "코어 하수인 등록(01103 쇼커)");
            Check(CardSystem.IsRegistered("01148", CardTrigger.SideSchemeEnter), "코어 부가 음모 등록(01148 드론 공장)");
            Check(CardSystem.IsRegistered("01142", CardTrigger.Attach), "코어 장착 등록(01142 강화 드론)");
            Check(CardSystem.IsRegistered("02015", CardTrigger.VillainReveal), "Wave 1 빌런 공개 등록(02015 그린 고블린 II)");

            // ② EventCostPenalty — 이관된 이벤트 카드(01054 어퍼컷)에서도 1회 후 해제된다.
            Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.Form = Form.Hero;
            g.Play.Clear();
            ui.Chooser = p => 0;
            Card uppercut = GiveCard(g, "01054");
            int villainBefore = g.Villain.Damage;
            g.EventCostPenalty = 3;
            g.PlayCard(uppercut);
            Check(g.EventCostPenalty == 0, "신체적 피로: 이관된 이벤트 카드에서도 페널티 해제",
                g.EventCostPenalty.ToString());
            Check(g.Log.Any(l => l.IndexOf("신체적 피로: 추가 비용을 소모했습니다.", StringComparison.Ordinal) >= 0),
                "신체적 피로: 해제 로그 남음");
            Check(g.Villain.Damage == villainBefore + 5 || g.VillainStage > 0,
                "신체적 피로: 카드 효과는 그대로(어퍼컷 피해 5)", g.Villain.Damage.ToString());

            // 일반 행동 이벤트도 같은 규칙이다.
            // (예전 대상 06013 적을 추적하다는 반응 전용이라 조건 없이 낼 수 없어졌다.)
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.Form = Form.Hero;
            g.Play.Clear();
            ui.Chooser = p => 0;
            g.Identity.Damage = 2;
            Card chase = GiveCard(g, "01086");   // 응급처치 — 행동: 캐릭터 피해 2 치료
            g.EventCostPenalty = 2;
            g.PlayCard(chase);
            Check(g.EventCostPenalty == 0, "신체적 피로: 일반 이벤트 카드도 페널티 해제",
                g.EventCostPenalty.ToString());

            // ③ 빌런 공개 — 크로스본즈 (II)는 기관총을 장착한다(새 트리거 경유).
            g = NewSetup(ui, "crossbones", Difficulty.Normal, "hydra_assault", "hawkeye");
            Card boss = g.NewCard("04059");
            boss.Zone = Zone.Play;
            boss.MaxHp = boss.Def.Hp;
            g.Villain = boss;
            if (!g.EncounterDeck.Concat(g.EncounterDiscard).Any(c => c.Def.Code == "04064"))
                g.EncounterDeck.Insert(0, g.NewCard("04064"));
            List<string> extras = CardSystem.TryVillainReveal(g, boss);
            Check(extras != null, "빌런 공개 디스패치(04059)");
            Check(boss.Attachments.Any(a => a.Def.Code == "04064"), "크로스본즈 (II): 기관총 장착");

            // ④ 환경 강제 반응 — 지연 카운터 5 이상이면 2배(눈 덮인 언덕 → 위협 2).
            g = NewSetup(ui, "absorbing_man", Difficulty.Normal, "hydra_patrol", "hawkeye");
            foreach (Card env in g.Play.Where(c => c.Def.Kind == CardType.Environment).ToList()) g.Play.Remove(env);
            Card hill = g.NewCard("04081");
            hill.Zone = Zone.Play;
            g.Play.Add(hill);
            g.MainScheme.Counters = 5;
            int threatBefore = g.Threat;
            Check(CardSystem.TryEnvironmentResponse(g, hill), "환경 반응 디스패치(04081)");
            Check(g.Threat == threatBefore + 2, "눈 덮인 언덕: 위협 2", (g.Threat - threatBefore).ToString());

            // ⑤ 메인 음모 공개 — 크로스본즈 메인 음모는 실험용 무기를 공개한다.
            g = NewSetup(ui, "crossbones", Difficulty.Normal, "hydra_assault", "hawkeye");
            Card scheme = g.NewCard("04061");
            scheme.Zone = Zone.Play;
            Check(CardSystem.TryMainSchemeReveal(g, scheme), "메인 음모 공개 디스패치(04061)");
            Check(g.Villain.Attachments.Any(a => a.Def.Code == "04072" || a.Def.Code == "04073" ||
                                                 a.Def.Code == "04074" || a.Def.Code == "04075"),
                "크로스본즈 메인 음모: 실험용 무기 장착");
        }
    }
}
