using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;
using MarvelChampionsPC.Engine.Cards;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// v2.3 3단계-②(card 이관 3단계-②: Wave 1B + Wave 2) 확인.
    ///
    /// 확인하는 것:
    ///  1. Wave 1B · Wave 2 카드가 새 시스템에 등록되어 디스패치되는가.
    ///  2. 팩 한정 디스패치(Pack)가 다른 팩 카드를 가로채지 않는가.
    ///  3. 자원 트리거(Resource)가 결제 선택지를 만드는가.
    ///  4. 장착 핸들러가 "못 붙였음"을 false 로 알려 기본 경로(빌런 장착)를 살리는가.
    /// </summary>
    public static partial class Program
    {
        private static void WaveMigrationTests()
        {
            Section("v2.3 3단계-② — Wave 1B · Wave 2 이관");
            var ui = new StubUi();

            // ① 등록 확인 — 팩·시점별 대표 카드
            Check(CardSystem.IsRegistered("06003", CardTrigger.Event), "Wave 1B 이벤트 등록(06003 아홉 왕국의 수호자)");
            Check(CardSystem.IsRegistered("09009", CardTrigger.Activate), "Wave 1B 발동 등록(09009 레비테이션 망토)");
            Check(CardSystem.IsRegistered("08019", CardTrigger.AllyEnter), "Wave 1B 동료 등록(08019 닉 퓨리)");
            Check(CardSystem.IsRegistered("06030", CardTrigger.Treachery), "Wave 1B 배반 등록(06030 책략가)");
            Check(CardSystem.IsRegistered("06026", CardTrigger.Obligation), "Wave 1B 의무 등록(06026 오딘의 분노)");
            Check(CardSystem.IsRegistered("06027", CardTrigger.SideSchemeEnter), "Wave 1B 부가 음모 등록(06027 가족 다툼)");
            Check(CardSystem.IsRegistered("06008", CardTrigger.Resource), "Wave 1B 자원 등록(06008 천둥의 신)");

            Check(CardSystem.IsRegistered("04036", CardTrigger.Event), "Wave 2 이벤트 등록(04036 페로몬)");
            Check(CardSystem.IsRegistered("04034", CardTrigger.Activate), "Wave 2 발동 등록(04034 제시카 드류의 아파트)");
            Check(CardSystem.IsRegistered("04040", CardTrigger.AllyEnter), "Wave 2 동료 등록(04040 스파이더걸)");
            Check(CardSystem.IsRegistered("04151", CardTrigger.Treachery), "Wave 2 배반 등록(04151 충격 수류탄)");
            Check(CardSystem.IsRegistered("04114", CardTrigger.MinionEnter), "Wave 2 하수인 등록(04114 궁극의 생체종)");
            Check(CardSystem.IsRegistered("04055", CardTrigger.SideSchemeEnter), "Wave 2 부가 음모 등록(04055 바이퍼의 야망)");
            Check(CardSystem.IsRegistered("04070", CardTrigger.SideSchemeDefeat), "Wave 2 부가 음모 격파 등록(04070 크로스본즈의 공격)");
            Check(CardSystem.IsRegistered("04135", CardTrigger.Attach), "Wave 2 장착 등록(04135 뒤틀린 현실)");

            // ② 디스패치 — 페로몬(04036)은 적 하나를 기절 + 혼란에 빠뜨린다.
            Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.Form = Form.Hero;
            g.Play.Clear();
            Card minion = g.NewCard("01101");
            minion.MaxHp = minion.Def.Hp;
            g.PutMinion(minion);
            ui.Chooser = p => p.Options.Count > 1 ? 1 : 0;   // 0 = 빌런, 1 = 하수인
            Card pheromones = g.NewCard("04036");
            Check(CardSystem.TryResolveEvent(g, pheromones, null), "Wave 2 이벤트 디스패치(04036)");
            Check(minion.Stunned && minion.Confused, "페로몬: 기절 + 혼란",
                minion.Status.ToString());

            // ③ 팩 한정 — Wave 1 의무(03026)는 wave1b 팩 호출에서 처리되지 않는다(순서 보존의 핵심).
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            Card wave1Obligation = g.NewCard("03026");
            Check(!CardSystem.TryObligation(g, wave1Obligation, "wave1b"), "팩 한정: 03026 은 wave1b 호출에서 제외");
            Check(CardSystem.TryObligation(g, wave1Obligation), "팩 미지정 호출은 03026 을 처리");

            // ④ 자원 트리거 — 천둥의 신(06008)은 [energy] 1 선택지를 만든다.
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "thor");
            g.Form = Form.Hero;
            var thunder = g.NewCard("06008");
            thunder.Zone = Zone.Play;
            g.Play.Add(thunder);
            var opts = new List<ResourceOption>();
            Check(CardSystem.TryResourceOption(g, thunder, null, opts, "wave1b"), "자원 디스패치(06008)");
            Check(opts.Count == 1 && opts[0].Type == "energy" && opts[0].Value == 1,
                "천둥의 신: 에너지 1 선택지", opts.Count.ToString());
            var none = new List<ResourceOption>();
            Check(!CardSystem.TryResourceOption(g, thunder, null, none, "wave2"), "팩 한정: 자원 선택지는 wave2 호출에서 제외");

            // ⑤ 장착 — 뒤틀린 현실(04135)은 부가 음모가 없으면 카드를 버린다(true).
            g = NewSetup(ui, "red_skull", Difficulty.Normal, "goblin_gimmicks", "hawkeye");
            foreach (Card s in g.SideSchemes.ToList()) g.SideSchemes.Remove(s);
            Card twisted = g.NewCard("04135");
            Check(CardSystem.TryAttach(g, twisted), "뒤틀린 현실: 부가 음모 없으면 핸들러가 처리(true)");
            Check(!g.Villain.Attachments.Contains(twisted) && g.EncounterDiscard.Contains(twisted),
                "뒤틀린 현실: 부가 음모가 없으면 빌런이 아니라 버린다(v3.15.7)");
        }
    }
}
