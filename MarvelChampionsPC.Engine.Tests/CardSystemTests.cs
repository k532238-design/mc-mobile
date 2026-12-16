using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;
using MarvelChampionsPC.Engine.Cards;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// v2.1 — 새 카드 등록 시스템(정형 효과 · 핸들러 · 검증기) 테스트.
    ///
    /// 확인하는 것:
    ///  1. 등록 데이터가 cards.json 과 정합적인가(검증기 오류 0).
    ///  2. 이관한 카드의 옛 switch case 가 남아 있지 않은가(중복 처리 방지).
    ///  3. 새 시스템이 등록 카드는 직접 처리하고, 미등록 카드는 기존 switch 로 넘기는가(스트랭글러).
    ///  4. 정형 효과 op 가 기존 게임 함수와 같은 결과를 내는가.
    /// </summary>
    public static partial class Program
    {
        public static void CardSystemTests()
        {
            Section("v2.1 — 카드 등록 시스템: 데이터 · 검증기");
            var issues = CardRegistrationValidator.Validate();
            foreach (CardRegistrationIssue i in issues) Console.WriteLine("    " + i);
            Check(issues.Count(x => x.Severity == IssueSeverity.Error) == 0, "등록 검증 오류 0건",
                issues.Count.ToString());
            Check(CardSystem.LoadError == null, "card_effects.json 로드", CardSystem.LoadError ?? "");
            Check(CardSystem.EffectCardCount >= 40, "정형 효과 카드 등록", CardSystem.EffectCardCount.ToString());
            Check(CardRegistrationValidator.FindEngineSourceDir() != null, "엔진 소스 폴더 탐색(옛 case 중복 검사)");
            List<string> registeredCodes = CardSystem.Effects.Keys.OrderBy(c => c, StringComparer.Ordinal).ToList();
            foreach (string code in registeredCodes)
                Check(CardDatabase.All.ContainsKey(code), "등록 카드 코드 존재 " + code);

            // 이관한 카드가 옛 switch case 로도 남아 있으면 두 번 처리될 위험이 있다.
            var stale = issues.Where(i => i.Message.IndexOf("옛 switch case", StringComparison.Ordinal) >= 0)
                              .Select(i => i.Code).ToList();
            foreach (string code in registeredCodes)
                Check(!stale.Contains(code), "옛 case 제거 " + code);

            Section("v2.1 — 카드 등록 시스템: 핸들러 레지스트리");
            List<string> regs = CardSystem.HandlerRegistrations();
            Check(regs.Any(r => r.StartsWith("04038|Event|", StringComparison.Ordinal)), "핸들러 등록 04038 눈에 띄지 않기");
            Check(regs.Any(r => r.StartsWith("10005|Event|", StringComparison.Ordinal)), "핸들러 등록 10005 썬더클랩");
            Check(regs.Any(r => r.StartsWith("05030|Event|", StringComparison.Ordinal)), "핸들러 등록 05030 난투");
            Check(CardSystem.IsRegistered("04038", CardTrigger.Event), "IsRegistered(04038, Event)");
            // v2.4 — 01053 은 코어 이벤트 핸들러로 이관됐다. 미등록 폴백 확인은 아직 옛 switch 가 맡는 01086 으로 한다.
            // v3.8 — 06013 적을 추적하다은 이번 업데이트에서 핸들러로 등록됐다. 미등록 폴백 확인은
            //  아직 옛 switch 가 맡는 11002(은밀한 침입)로 한다.
            Check(!CardSystem.IsRegistered("11002", CardTrigger.Event), "미등록 카드는 false(11002)");
            Check(CardSystem.IsRegistered("01053", CardTrigger.Event), "v2.4 이관 확인(01053 거침없는 돌진)");
            Check(CardSystem.IsRegistered("01084", CardTrigger.AllyEnter), "v2.4 이관 확인(01084 닉 퓨리)");
            Check(CardSystem.IsRegistered("01093", CardTrigger.Activate), "v2.4 이관 확인(01093 불굴의 의지)");
            Check(CardSystem.IsRegistered("01068", CardTrigger.Activate), "v2.4 이관 확인(01068 비전)");

            Section("v2.1 — 카드 등록 시스템: 스트랭글러 공존");
            var ui = new StubUi();
            Game g = NewGame(ui);
            Card registered = g.NewCard("01054");    // 등록 — 정형 효과가 처리
            Check(CardSystem.TryResolveEvent(g, registered, null), "등록 카드는 새 시스템이 처리");
            Card legacy = g.NewCard("11002");        // 미등록 — 기존 switch 로 폴백
            Check(!CardSystem.TryResolveEvent(g, legacy, null), "미등록 카드는 기존 switch 로 폴백");
            Check(!CardSystem.TryAllyEnter(g, g.NewCard("01020")), "미등록 동료는 폴백(01020 헬캣)");
            Check(!CardSystem.TryActivate(g, g.NewCard("01001a")), "미등록 카드는 폴백(아이덴티티)");
            Check(CardSystem.PlayBlock(g, g.NewCard("01005")) == null, "플레이 제한 없음(01005)");

            Section("v2.1 — 카드 등록 시스템: 정형 효과 실행");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "black-panther");
            g.Form = Form.AlterEgo;
            g.Play.Clear();
            Card golden = g.NewCard("01045");
            golden.Zone = Zone.Play;
            g.Play.Add(golden);
            int handG = g.Hand.Count;
            ui.Chooser = p => 0;
            g.ActivateCard(golden);
            Check(g.Hand.Count == handG + 2, "황금 도시: 카드 2장", g.Hand.Count.ToString());

            // 피해 이벤트 — 어퍼컷 5 (공격)
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.Form = Form.Hero;
            g.Play.Clear();
            int villainBefore = g.Villain.Damage;
            Card uppercut = GiveCard(g, "01054");
            ui.Chooser = p => 0;
            g.PlayCard(uppercut);
            Check(g.Villain.Damage == villainBefore + 5 || g.VillainStage > 0, "어퍼컷: 빌런 피해 5",
                g.Villain.Damage.ToString());

            // 정신 자원 보정 — 정의를 위해! 3/4
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.Form = Form.Hero;
            g.Play.Clear();
            g.Threat = 6;
            Card justice = GiveCard(g, "01060");
            ui.Chooser = p => 0;
            g.PlayCard(justice);
            Check(g.Threat == 2 || g.Threat == 3, "정의를 위해!: 위협 3~4 제거", g.Threat.ToString());

            // 카운터 서포트 — 감시팀은 카운터를 1 쓰고 위협을 1 제거한다.
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.Form = Form.Hero;
            g.Play.Clear();
            g.Threat = 4;
            Card watch = g.NewCard("01064");
            watch.Zone = Zone.Play;
            g.Play.Add(watch);
            int before = g.Threat;
            ui.Chooser = p => 0;
            g.ActivateCard(watch);
            Check(watch.Counters == 2 && watch.Exhausted, "감시팀: 카운터 1 소모 + 소진",
                watch.Counters + "/" + watch.Exhausted);
            Check(g.Threat == before - 1, "감시팀: 위협 1 제거", g.Threat.ToString());

            // 등장 효과 — 루크 케이지 강인함
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.Form = Form.Hero;
            g.Play.Clear();
            Card luke = GiveCard(g, "01076");
            ui.Chooser = p => 0;
            g.PlayCard(luke);
            Check(luke.Tough, "루크 케이지: 강인함으로 등장");

            // 핸들러 — 썬더클랩은 서로 다른 적 최대 3명
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "hulk");
            g.Form = Form.Hero;
            g.Play.Clear();
            g.Minions.Clear();
            Card m1 = g.NewCard("01101"); m1.Zone = Zone.Play; g.PutMinion(m1);
            Card m2 = g.NewCard("01101"); m2.Zone = Zone.Play; g.PutMinion(m2);
            Card thunder = GiveCard(g, "10005");
            ui.Chooser = p => 0;
            g.PlayCard(thunder);
            // 하수인 둘은 HP 3 → 각각 격파되고(필드를 떠나며 피해 초기화), 빌런만 피해 3을 남긴다.
            Check(!g.Minions.Contains(m1) && !g.Minions.Contains(m2) && g.Villain.Damage == 3,
                "썬더클랩: 서로 다른 적 3명에게 3씩(하수인 둘 격파 + 빌런 3)",
                "minions " + g.Minions.Count + " / villain " + g.Villain.Damage);

            Section("v2.1 — 카드 등록 시스템: 조건 · 수치식");
            var rtUi = new StubUi();
            Game rg = NewGame(rtUi);
            var rt = CardSystem.Runtime(rg);
            var ctx = new CardEventContext { Card = rg.NewCard("01054") };
            Check(Condition.IsTrue("form:alter", rt, ctx), "조건 form:alter");
            Check(!Condition.IsTrue("form:hero", rt, ctx), "조건 form:hero 아님");
            Check(Condition.IsTrue("!exhausted", rt, ctx), "조건 !exhausted");
            Check(Condition.IsTrue("playerCount>0", rt, ctx), "조건 수 비교");
            Check(Condition.IsTrue("aerial or playerCount>0", rt, ctx), "조건 or");
            Check(!Condition.IsTrue("aerial and playerCount>0", rt, ctx), "조건 and");
            var spec = new ValueSpec { Base = 2, PerHero = 1 };
            Check(spec.Eval(rt, ctx) == 3, "수치식 perHero(2 + 1×1)");
        }

        /// <summary>v2.1 3단계 — 새 트리거(배반·부스트·하수인·음모·장착·의무·난입)의 등록과 디스패치.</summary>
        private static void NewTriggersTests()
        {
            Section("v2.1 3단계 — 카드 등록 시스템: 새 트리거");
            Check(CardSystem.IsRegistered("02012", CardTrigger.Treachery), "배반 등록(02012 일상다반사)");
            Check(CardSystem.IsRegistered("02035", CardTrigger.Boost), "부스트 등록(02035 위협)");
            Check(CardSystem.IsRegistered("02025", CardTrigger.MinionEnter), "하수인 등장 등록(02025 괴물)");
            Check(CardSystem.IsRegistered("02023", CardTrigger.MinionDefeat), "하수인 격파 등록(02023 고블린 병사)");
            Check(CardSystem.IsRegistered("03027", CardTrigger.SideSchemeEnter), "부가 음모 등장 등록(03027 암살조)");
            Check(CardSystem.IsRegistered("02041", CardTrigger.SideSchemeDefeat), "부가 음모 격파 등록(02041 전력 흡수)");
            Check(CardSystem.IsRegistered("02020", CardTrigger.Attach), "장착 등록(02020 히스테리)");
            Check(CardSystem.IsRegistered("03026", CardTrigger.Obligation), "의무 등록(03026 시간 밖에 선 남자)");
            Check(CardSystem.IsRegistered("01004", CardTrigger.Interrupt), "난입 등록(01004 향상된 스파이더센스)");
            Check(CardSystem.IsRegistered("03006", CardTrigger.Event), "Wave 1 이벤트 등록(03006 방패 던지기)");
            Check(CardSystem.IsRegistered("03011", CardTrigger.AllyEnter), "Wave 1 동료 등록(03011 팔콘)");
            Check(CardSystem.IsRegistered("03019", CardTrigger.Activate), "Wave 1 발동 등록(03019 퀸젯)");
            Check(CardSystem.IsRegistered("01043a", CardTrigger.Event), "와칸다 포에버! 등록(01043a)");

            // 부스트 — 02035 위협은 "이번 활성화" 부스트 카드를 1장 더 받는다(v3.15.6 — 다음 활성화로 이월하지 않는다).
            var ui = new StubUi();
            Game g = NewSetup(ui, "risky_business", Difficulty.Normal, "goblin_gimmicks", "captain-america");
            g.Form = Form.Hero;
            int before = g.VillainExtraBoostCards;
            Check(CardSystem.TryBoost(g, g.NewCard("02035"), true), "부스트 디스패치(02035)");
            Check(g.VillainExtraBoostCards == before, "위협(부스트): 다음 활성화로 이월하지 않는다",
                g.VillainExtraBoostCards.ToString());
            // 02035 를 부스트로 공개하면 DrawBoostCards 가 같은 활성화에 1장을 더 뽑는다.
            Card b35 = g.NewCard("02035");
            g.EncounterDeck.Insert(0, b35);
            g.ClearBoostState();
            g.DrawBoostCards(1, "위협(부스트) 테스트");
            Check(g.BoostCards.Count == 2, "위협(부스트): 이번 활성화에 부스트 카드 1장 추가",
                g.BoostCards.Count.ToString());

            // 장착 — 히스테리(02020)는 빌런에게 붙는다.
            g = NewSetup(ui, "risky_business", Difficulty.Normal, "goblin_gimmicks", "captain-america");
            Card hysteria = g.NewCard("02020");
            g.AttachEncounter(hysteria);
            Check(g.Villain.Attachments.Contains(hysteria), "히스테리: 빌런에게 장착");

            // 난입 — 향상된 스파이더센스(01004)는 손에 있으면 배반 효과를 취소한다.
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.Form = Form.Hero;
            g.Play.Clear();
            foreach (Card c in g.Hand.ToList()) g.DiscardFromHand(c);
            Card ess = g.NewCard("01004");
            ess.Zone = Zone.Hand;
            g.Hand.Add(ess);
            for (int i = 0; i < 4; i++) { Card res = g.NewCard("01088"); res.Zone = Zone.Hand; g.Hand.Add(res); }
            Card tre = g.NewCard("01186");
            ui.Chooser = p => 0;
            Check(CardSystem.TryTreacheryCancel(g, tre), "난입 디스패치(01004)");

            // 하수인 격파 — 고블린 병사(02023)는 격파 시 피해 1.
            g = NewSetup(ui, "risky_business", Difficulty.Normal, "goblin_gimmicks", "captain-america");
            g.Form = Form.Hero;
            int dmg = g.Identity.Damage;
            Card soldier = g.NewCard("02023");
            Check(CardSystem.TryMinionDefeat(g, soldier), "하수인 격파 디스패치(02023)");
            Check(g.Identity.Damage == dmg + 1, "고블린 병사: 격파 시 피해 1", g.Identity.Damage.ToString());
        }
    }
}
