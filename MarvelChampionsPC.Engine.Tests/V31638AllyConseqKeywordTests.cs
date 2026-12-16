using System;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// v3.16.38 — 동료 결과 피해 별 개수 전수 대조 + 방어 창 공격 키워드 표시.
    /// 동료 370장 실물 이미지 별을 세어(tools/check_ally_conseq.py) 47장이
    /// 기본값 1/1로 잘못 처리되던 것을 고쳤다. 방어 창 Message는 긴 문장 대신
    /// "관통 · 원거리 · 압살"처럼 키워드만 간단히 나열한다.
    /// </summary>
    public static partial class Program
    {
        private static void V31638AllyConseqKeywords(StubUi ui)
        {
            Section("v3.16.38 — 동료 결과 피해 전수 대조 (47장)");

            // 코드 → (atkConseq, thwConseq) 실물 이미지 별 개수.
            var fixes = new (string Code, int Atk, int Thw)[]
            {
                ("01050", 1, 0), ("04013", 2, 1), ("05018", 2, 2), ("09012", 1, 2),
                ("10013", 1, 2), ("16012", 2, 1), ("16047", 2, 1), ("17013", 0, 1),
                ("19002", 2, 1), ("21012", 2, 1), ("21019", 0, 0), ("21139a", 2, 2),
                ("21139b", 2, 2), ("21191", 1, 2), ("21192", 2, 1), ("22012", 2, 1),
                ("22013", 2, 2), ("23012", 2, 2), ("23013", 2, 1), ("23015", 2, 1),
                ("25013", 2, 1), ("26013", 1, 2), ("26014", 2, 1), ("27017", 1, 2),
                ("27041", 2, 1), ("29016", 1, 2), ("29024", 1, 2), ("29033", 1, 2),
                ("29034", 1, 2), ("29035", 2, 1), ("30012", 2, 2), ("30021", 1, 2),
                ("31014", 1, 2), ("31021", 0, 0), ("31022", 2, 1), ("32066", 0, 0),
                ("36014", 0, 1), ("40130", 0, 0), ("44013", 0, 0), ("44014", 0, 0),
                ("44015", 0, 0), ("44016", 0, 0), ("44043", 0, 0), ("44044", 0, 0),
                ("44045", 0, 0), ("46003", 1, 0), ("64013", 1, 1),
            };
            foreach (var f in fixes)
            {
                CardDef d = CardDatabase.Get(f.Code);
                Check(d.AtkConseq == f.Atk && d.ThwConseq == f.Thw,
                    $"{f.Code} {d.Ko} 결과 피해 atk {f.Atk} · thw {f.Thw}",
                    $"atk={d.AtkConseq} thw={d.ThwConseq}");
            }

            Section("v3.16.38 — 방어 창 공격 키워드 간단 표시");

            // 관통만: 크로스본즈 무기 장착.
            Game g = NewSetup(ui, "crossbones", Difficulty.Normal, "hydra_assault", "drs");
            g.Form = Form.Hero;
            g.Minions.Clear();
            ui.Prompts.Clear();
            ui.Chooser = p => p.Mode == ChoiceMode.Defense ? p.IndexOfTag("none") : 0;
            g.AttackPlayer(3, false, false, "크로스본즈", true, g.Villain);
            ChoicePrompt def = ui.Prompts.LastOrDefault(p => p.Mode == ChoiceMode.Defense);
            Check(def != null && def.Message == "관통 · 원거리",
                "관통·원거리 공격이면 방어 창에 '관통 · 원거리' 표시 (셋업 무기 하이드라 권총)",
                def == null ? "방어 창 없음" : def.Message);

            // 압살 + 기절: 인자로 넘어온 공격 키워드.
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.Form = Form.Hero;
            g.Minions.Clear();
            ui.Prompts.Clear();
            ui.Chooser = p => p.Mode == ChoiceMode.Defense ? p.IndexOfTag("none") : 0;
            g.AttackPlayer(3, true, true, "라이노", true, g.Villain);
            def = ui.Prompts.LastOrDefault(p => p.Mode == ChoiceMode.Defense);
            Check(def != null && def.Message == "압살 · 기절",
                "압살·기절 공격이면 방어 창에 '압살 · 기절' 표시",
                def == null ? "방어 창 없음" : def.Message);

            // 원거리: 하이드라 사냥꾼(04101) 하수인 공격.
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.Form = Form.Hero;
            g.Minions.Clear();
            Card hunter = g.NewCard("04101");
            hunter.Zone = Zone.Play;
            hunter.MaxHp = hunter.Def.Hp;
            g.Minions.Add(hunter);
            ui.Prompts.Clear();
            ui.Chooser = p => p.Mode == ChoiceMode.Defense ? p.IndexOfTag("none") : 0;
            g.AttackPlayer(2, false, false, "하이드라 사냥꾼", true, hunter);
            def = ui.Prompts.LastOrDefault(p => p.Mode == ChoiceMode.Defense);
            Check(def != null && def.Message == "관통 · 원거리",
                "관통·원거리 하수인 공격이면 방어 창에 '관통 · 원거리' 표시",
                def == null ? "방어 창 없음" : def.Message);

            // 키워드 없음: 메시지 비움.
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.Form = Form.Hero;
            g.Minions.Clear();
            ui.Prompts.Clear();
            ui.Chooser = p => p.Mode == ChoiceMode.Defense ? p.IndexOfTag("none") : 0;
            g.AttackPlayer(3, false, false, "라이노", true, g.Villain);
            def = ui.Prompts.LastOrDefault(p => p.Mode == ChoiceMode.Defense);
            Check(def != null && string.IsNullOrEmpty(def.Message),
                "키워드 없는 공격이면 방어 창 메시지 없음",
                def == null ? "방어 창 없음" : def.Message);

            Section("방어 창 ★ 부스트 내용 표시");

            // 이번 공격의 부스트 카드에 ★ 능력이 있으면 방어 창 프롬프트에 카드명·내용이 실린다.
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.Form = Form.Hero;
            g.Minions.Clear();
            g.BoostCards.Clear();
            g.BoostCards.Add(g.NewCard("01154"));   // 충격 폭발 ★
            g.LastBoostKind = BoostKind.Attack;
            ui.Prompts.Clear();
            ui.Chooser = p => p.Mode == ChoiceMode.Defense ? p.IndexOfTag("none") : 0;
            g.AttackPlayer(3, false, false, "라이노", true, g.Villain);
            def = ui.Prompts.LastOrDefault(p => p.Mode == ChoiceMode.Defense);
            Check(def != null && def.BoostStars.Count == 1
                    && def.BoostStars[0].CardName == "충격 폭발"
                    && def.BoostStars[0].Text == CardDatabase.Get("01154").BoostText,
                "★ 부스트가 있으면 방어 창에 카드명·내용 표시",
                def == null ? "방어 창 없음" : def.BoostStars.Count.ToString());

            // 암약 부스트는 공격 창에 실리지 않는다.
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.Form = Form.Hero;
            g.Minions.Clear();
            g.BoostCards.Clear();
            g.BoostCards.Add(g.NewCard("01154"));
            g.LastBoostKind = BoostKind.Scheme;
            ui.Prompts.Clear();
            ui.Chooser = p => p.Mode == ChoiceMode.Defense ? p.IndexOfTag("none") : 0;
            g.AttackPlayer(3, false, false, "라이노", true, g.Villain);
            def = ui.Prompts.LastOrDefault(p => p.Mode == ChoiceMode.Defense);
            Check(def != null && def.BoostStars.Count == 0,
                "암약 부스트 ★는 방어 창에 표시하지 않음",
                def == null ? "방어 창 없음" : def.BoostStars.Count.ToString());

            // ★ 능력이 취소됐으면(목표 확보 등) 실제로 일어나지 않으므로 표시하지 않는다.
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.Form = Form.Hero;
            g.Minions.Clear();
            g.BoostCards.Clear();
            g.BoostCards.Add(g.NewCard("01154"));
            g.LastBoostKind = BoostKind.Attack;
            g.CancelBoostAbility = true;
            ui.Prompts.Clear();
            ui.Chooser = p => p.Mode == ChoiceMode.Defense ? p.IndexOfTag("none") : 0;
            g.AttackPlayer(3, false, false, "라이노", true, g.Villain);
            def = ui.Prompts.LastOrDefault(p => p.Mode == ChoiceMode.Defense);
            Check(def != null && def.BoostStars.Count == 0,
                "취소된 ★ 부스트는 방어 창에 표시하지 않음",
                def == null ? "방어 창 없음" : def.BoostStars.Count.ToString());
        }
    }
}
