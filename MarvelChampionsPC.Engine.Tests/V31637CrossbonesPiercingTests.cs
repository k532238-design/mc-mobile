using System;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// v3.16.37 — 제보 재현: 닥터 스트레인지가 강인함 상태인데 크로스본즈 공격에
    /// '그냥 맞기'를 눌렀더니 강인함에도 맞고 죽었다.
    /// 원인: 크로스본즈(04058~04060)는 [[무기]] 장착 카드를 가진 동안 공격이 관통을 얻고,
    /// 셋업에서 실험용 무기가 이미 장착돼 있어 강인함이 먼저 벗겨지는 것이 원작대로다.
    /// 다만 방어 창에 관통 표시가 없어 선택 전에 알 수 없었으므로, 방어 창 Message와
    /// '그냥 맞는다' 선택지 설명에 관통 경고를 넣었다. 무기가 없으면 강인함이 정상 방지한다.
    /// </summary>
    public static partial class Program
    {
        private static void V31637CrossbonesPiercing(StubUi ui)
        {
            Section("v3.16.37 — 크로스본즈 관통 vs 강인함 (제보 재현)");

            // ① 무기 장착 중: 관통이라 강인함이 벗겨지고 피해를 받는다(원작대로).
            //    방어 창에 관통 경고가 떠야 한다.
            Game g = NewSetup(ui, "crossbones", Difficulty.Normal, "hydra_assault", "drs");
            g.Form = Form.Hero;
            g.Minions.Clear();
            Check(g.Villain.Attachments.Any(a => g.HasTrait(a, "Weapon")),
                "크로스본즈 셋업: 실험용 무기 장착 상태");
            g.Identity.Status |= Status.Tough;
            g.Identity.ToughCards = 1;
            int dmgBefore = g.Identity.Damage;
            ui.Prompts.Clear();
            ui.Chooser = p => p.Mode == ChoiceMode.Defense ? p.IndexOfTag("none") : 0;
            g.AttackPlayer(3, false, false, "크로스본즈", true, g.Villain);
            ChoicePrompt def = ui.Prompts.LastOrDefault(p => p.Mode == ChoiceMode.Defense);
            Check(def != null && def.Message != null && def.Message.Contains("관통"),
                "관통 공격이면 방어 창에 관통 경고 표시",
                def == null ? "방어 창 없음" : def.Message);
            Choice none = def != null ? def.Options.FirstOrDefault(o => (o.Tag as string) == "none") : null;
            Check(none != null && none.Detail != null && none.Detail.Contains("관통"),
                "'그냥 맞는다' 선택지에도 관통 설명 표시",
                none == null ? "선택지 없음" : none.Detail);
            Check(!g.Identity.Tough, "관통: 강인함 상태 카드가 벗겨진다");
            Check(g.Identity.Damage == dmgBefore + 3,
                "관통: 강인함이 있어도 피해 3을 그대로 받는다",
                $"{dmgBefore} → {g.Identity.Damage}");

            // ② 무기 없음: 관통이 없어 강인함이 피해를 전부 방지하고, 경고도 뜨지 않는다.
            g = NewSetup(ui, "crossbones", Difficulty.Normal, "hydra_assault", "drs");
            g.Form = Form.Hero;
            g.Minions.Clear();
            g.Villain.Attachments.Clear();
            g.Identity.Status |= Status.Tough;
            g.Identity.ToughCards = 1;
            dmgBefore = g.Identity.Damage;
            ui.Prompts.Clear();
            ui.Chooser = p => p.Mode == ChoiceMode.Defense ? p.IndexOfTag("none") : 0;
            g.AttackPlayer(3, false, false, "크로스본즈", true, g.Villain);
            def = ui.Prompts.LastOrDefault(p => p.Mode == ChoiceMode.Defense);
            Check(def != null && string.IsNullOrEmpty(def.Message),
                "무기 없으면 방어 창에 관통 경고 없음",
                def == null ? "방어 창 없음" : def.Message);
            Check(!g.Identity.Tough, "무기 없음: 강인함이 피해를 막고 소모된다");
            Check(g.Identity.Damage == dmgBefore,
                "무기 없음: 강인함이 피해 3을 전부 방지한다",
                $"{dmgBefore} → {g.Identity.Damage}");

            // ③ 헤임달(06020) 결과 피해 — 실물 ATK 별 2개·THW 별 1개.
            //    데이터에 atkConseq가 없어 기본값 1로 처리되던 제보.
            Section("v3.16.37 — 헤임달(06020) 공격 결과 피해 2");
            Check(CardDatabase.Get("06020").AtkConseq == 2 && CardDatabase.Get("06020").ThwConseq == 1,
                "헤임달 데이터: atkConseq 2 · thwConseq 1",
                $"atk={CardDatabase.Get("06020").AtkConseq} thw={CardDatabase.Get("06020").ThwConseq}");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "thor");
            g.Form = Form.Hero;
            g.Minions.Clear();
            Card heimdall = g.NewCard("06020");
            heimdall.Zone = Zone.Play;
            heimdall.MaxHp = heimdall.Def.Hp;
            g.Play.Add(heimdall);
            ui.Chooser = p => 0;
            g.AllyAttack(heimdall, g.Villain);
            Check(heimdall.Damage == 2,
                "헤임달이 공격하면 결과 피해 2를 받는다",
                "damage=" + heimdall.Damage);
        }
    }
}
