using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;
using MarvelChampionsPC.Engine.Cards;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// v2.5 3단계-③-ⓑ — v1.9.2 팩(앤트맨·와스프·퀵실버·스칼렛 위치) · 렉킹 크루 · 캉 이관 확인.
    ///
    /// 확인하는 것:
    ///  1. 세 팩의 카드가 새 시스템에 **팩 태그**로 등록됐는가(`v192` · `crew` · `kang`).
    ///  2. 팩 격리가 지켜지는가(다른 팩 카드는 그 팩 디스패처가 처리하지 않는다).
    ///  3. 하수인 '등장' 디스패치에서 캉을 빼는 `exceptPack` 이 동작하는가(두 번 실행 방지).
    ///  4. 새 트리거 `HardHitter`(부가 음모 위협 10 이상)가 실제로 발동하는가.
    ///  5. 호출부가 없던 **죽은 코드**(캉 부스트 10장 · 크루 장착 11장)는 등록하지 않았는가
    ///     — 등록하면 지금까지 발동하지 않던 효과가 발동하기 시작한다.
    /// </summary>
    public static partial class Program
    {
        private static void MigrationV25Tests()
        {
            Section("v2.5 3단계-③-ⓑ — v192 · 크루 · 캉 이관 (새 트리거 HardHitter · exceptPack)");
            var ui = new StubUi();

            // ① 등록 확인 — 팩마다 골고루
            Check(CardSystem.IsRegistered("12003", CardTrigger.Event), "v192 이벤트 등록(12003 거인의 발구르기)");
            Check(CardSystem.IsRegistered("12020", CardTrigger.Event), "v192 이벤트 등록(12020 군집 전술 — 같은 본문 두 코드)");
            Check(CardSystem.IsRegistered("12007", CardTrigger.Activate), "v192 발동 등록(12007 개미 군단)");
            Check(CardSystem.IsRegistered("11018", CardTrigger.Activate), "v192 발동 등록(11018 약화 — 의무 카드의 일상 행동)");
            Check(CardSystem.IsRegistered("12002", CardTrigger.AllyEnter), "v192 동료 등록(12002 와스프)");
            Check(CardSystem.IsRegistered("07010", CardTrigger.Treachery), "크루 배반 등록(07010 버디 시스템)");
            Check(CardSystem.IsRegistered("07009", CardTrigger.Boost), "크루 부스트 등록(07009 탈옥수)");
            Check(CardSystem.IsRegistered("07004", CardTrigger.HardHitter), "크루 강타자 등록(07004 심판의 날)");
            Check(CardSystem.IsRegistered("11026", CardTrigger.Treachery), "캉 배반 등록(11026 에너지 폭발)");
            Check(CardSystem.IsRegistered("11022", CardTrigger.SideSchemeEnter), "캉 부가 음모 등장 등록(11022)");
            Check(CardSystem.IsRegistered("11040", CardTrigger.MinionEnter), "캉 하수인 공개 등록(11040 아포크리푸스)");
            Check(CardSystem.IsRegistered("11023", CardTrigger.SideSchemeDefeat), "캉 부가 음모 격파 등록(11023 캉의 지배)");

            // ② 죽은 코드는 등록하지 않는다 — 등록하면 새로 발동한다.
            Check(!CardSystem.IsRegistered("11016", CardTrigger.Boost), "죽은 캉 부스트는 미등록(11016 시간 속에 얼어붙다)");
            Check(!CardSystem.IsRegistered("07005", CardTrigger.Attach), "죽은 크루 장착은 미등록(07005 인질)");
            Check(!CardSystem.IsRegistered("13017", CardTrigger.Event), "업그레이드 카드의 옛 이벤트 case 미등록(13017 매복)");

            // ③ 팩 격리 — 다른 팩 카드는 그 팩 디스패처가 처리하지 않는다.
            Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            ui.Chooser = p => 0;
            Card coreTreachery = g.NewCard("01186");
            Check(!g.ResolveCrewTreachery(coreTreachery), "크루 디스패처는 다른 팩 배반을 처리하지 않는다(01186)");
            // 07014 기다리고 있었어! — 크루가 아닌 판에서는 대상이 없어 아무 일도 하지 않는다(안전한 본문).
            Check(g.ResolveCrewTreachery(g.NewCard("07014")), "크루 디스패처가 크루 배반을 처리한다(07014)");

            Check(g.ResolveV192Encounter(g.NewCard("11051"), false), "캉 디스패처가 캉 배반을 처리한다(11051 오래된 원한)");
            Check(!g.ResolveV192Encounter(g.NewCard("01186"), false), "캉 디스패처는 다른 팩 배반을 처리하지 않는다(01186)");

            // ④ exceptPack — 캉 하수인은 일반 등장 디스패치에서 빠지고 자기 자리에서만 처리된다.
            Card kangMinion = g.NewCard("11040");
            Check(!CardSystem.TryMinionEnter(g, kangMinion, null, "kang"), "exceptPack: 일반 하수인 등장에서 캉 제외(11040)");
            Check(CardSystem.TryMinionEnter(g, kangMinion, "kang"), "exceptPack: 캉 전용 자리에서는 처리(11040)");
            Check(CardSystem.TryMinionEnter(g, kangMinion, null), "exceptPack: 제외를 안 걸면 일반 디스패치가 처리(11040)");
            Check(CardSystem.TryMinionEnter(g, g.NewCard("01103"), null, "kang"), "exceptPack: 다른 팩은 그대로 처리(01103)");

            // ⑤ HardHitter — 부가 음모 위협이 10 이상이면 강타자 계열이 발동하고 위협은 3으로 돌아간다.
            g = NewSetup(ui, "wrecking_crew", Difficulty.Normal, "", "spider-man");
            g.Form = Form.Hero;
            g.Play.Clear();
            // 웨이브1 검수 — AddCrewThreat 가 PlaceThreat 를 거치면서 위협 방지 난입 창이 열린다.
            //  스파이더맨 시작 손패의 '큰 힘에는 큰 책임이 따른다'(01061: 음모에 놓일 위협을
            //  피해로 대체)를 Chooser=0 이 자동으로 써 버리면 위협 1이 피해 1이 돼 10에 닿지
            //  않는다. 난입 창이 열리는 것 자체는 원작대로이므로, 이 테스트에서는 난입을 쓰지
            //  않는 선택으로 강타자 발동만 본다.
            ui.Chooser = p => p.Mode == ChoiceMode.Interrupt ? -1 : 0;
            int idx = g.CrewSchemes.FindIndex(s => s.Def.Code == "07004");   // 레커의 '심판의 날'
            Check(idx >= 0, "렉킹 크루 셋업: 심판의 날이 부가 음모에 있다");
            if (idx >= 0)
            {
                g.CrewSchemes[idx].Threat = 9;
                int dmgBefore = g.Identity.Damage;
                bool hit = g.AddCrewThreat(idx, 1, "테스트");
                Check(hit, "강타자 발동(위협 10 도달)");
                Check(g.CrewSchemes[idx].Threat == WreckingCrewRemainder(), "강타자 뒤 위협 3으로",
                    g.CrewSchemes[idx].Threat.ToString());
                Check(g.Identity.Damage == dmgBefore + 2, "심판의 날: 히어로 피해 2",
                    (g.Identity.Damage - dmgBefore).ToString());
            }
            // 10 미만이면 발동하지 않는다.
            if (idx >= 0)
            {
                g.CrewSchemes[idx].Threat = 3;
                Check(!g.AddCrewThreat(idx, 1, "테스트"), "강타자는 위협 10 미만에서 발동하지 않는다",
                    g.CrewSchemes[idx].Threat.ToString());
            }

            // ⑥ 이관한 카드의 옛 switch case 가 남아 있지 않은지 — 검증기(오류 0건)가 함께 본다.
            List<CardRegistrationIssue> issues = CardRegistrationValidator.Validate();
            int errors = issues.Count(i => i.Severity == IssueSeverity.Error);
            Check(errors == 0, "등록 검증 오류 0건(v2.5 이관 뒤)", errors + "건");
        }

        /// <summary>강타자 뒤 남기는 위협(원작 3).</summary>
        private static int WreckingCrewRemainder() { return 3; }
    }
}
