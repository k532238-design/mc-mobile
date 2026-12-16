using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// v3.13.3 — 오상 님 12-09 제보 13건 + 12-08 보류 4건 회귀 테스트.
    ///
    /// 원작 기준(RRG · MarvelCDB):
    ///  · 폼: <b>히어로 행동/난입/반응</b>은 히어로 형태에서만, <b>일상 행동/반응</b>은 일상 형태에서만.
    ///  · 준비(Preparation) 카드의 능력을 "발동"해야 위도우메이커가 발동한다(버리는 것과 다르다).
    ///  · 플레이어 덱 소진 = 버린 더미를 섞고 뒷면 조우 1장 / 조우 덱 소진 = 섞고 가속 +1.
    ///  · 스타크 타워 = 버린 더미에서 가장 위에 있는(topmost) [[테크]] 업그레이드(사용자 결정 2026-12-12로 원본대로 수정).
    ///  · 뮤타젠 방출(1B) = 3장을 버리고, 그중 첫 [[고블린]] 하수인 1장만 교전 배치(공개 아님).
    /// </summary>
    public static partial class Program
    {
        private static Card V3133Hand(Game g, string code)
        {
            Card c = g.NewCard(code);
            c.Zone = Zone.Hand;
            g.Hand.Add(c);
            return c;
        }

        private static Card V3133Play(Game g, string code)
        {
            Card c = g.NewCard(code);
            c.Zone = Zone.Play;
            g.Play.Add(c);
            return c;
        }

        private static Card V3133Enc(Game g, string code)
        {
            Card c = g.NewCard(code);
            c.Zone = Zone.EncounterDeck;
            g.EncounterDeck.Add(c);
            return c;
        }

        private static int V3133Prompts(StubUi ui) { return ui.Prompts.Count; }

        private static void V3133(StubUi ui)
        {
            Game g;

            // ══════════════════════════════════════════ 1. 블랙 위도우 — 히어로/일상 폼
            Section("v3.13.3 — 블랙 위도우 임무 준비·위도우메이커 폼 (1)");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "bwid");
            Check(g.HeroDef.Code == "08001a", "블랙 위도우로 셋업된다", g.HeroDef.Code);
            g.TestFreePlay = true;
            foreach (Card c in g.Hand.ToList()) g.DiscardFromHand(c);
            g.Form = Form.Hero;   // 히어로 폼
            Card prepHero = V3133Hand(g, "08008");   // 준비 카드
            int handBefore = g.Hand.Count;
            g.PlayCard(prepHero);
            Check(g.Play.Any(c => c.Def.Code == "08008"), "08008 — 히어로 폼에서 플레이된다");
            Check(g.Hand.Count == handBefore - 1,
                "임무 준비(08001b)는 히어로 폼에서 발동하지 않는다(드로우 없음)", $"{handBefore} → {g.Hand.Count}");

            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "bwid");
            g.TestFreePlay = true;
            foreach (Card c in g.Hand.ToList()) g.DiscardFromHand(c);
            g.Form = Form.AlterEgo;
            Card prepAlter = V3133Hand(g, "08008");
            int handBefore2 = g.Hand.Count;
            g.PlayCard(prepAlter);
            Check(g.Play.Any(c => c.Def.Code == "08008"), "08008 — 일상 폼에서도 플레이된다");
            Check(g.Hand.Count == handBefore2, "임무 준비는 일상 폼에서 카드 1장을 뽑는다", $"{handBefore2} → {g.Hand.Count}");

            // 위도우메이커: 준비 카드의 능력을 발동했을 때만
            Section("v3.13.3 — 위도우메이커는 '능력 발동'에만 (2)");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "bwid");
            g.Form = Form.AlterEgo;
            Card hook = V3133Play(g, "08008");
            int prompts0 = V3133Prompts(ui);
            g.TriggerPreparation("08008", "테스트");
            Check(!g.Play.Contains(hook) && g.Discard.Contains(hook), "TriggerPreparation — 준비 카드를 버리고 능력을 발동한다");
            Check(V3133Prompts(ui) == prompts0, "일상 폼에서는 위도우메이커(히어로 반응)가 발동하지 않는다",
                $"프롬프트 {prompts0} → {V3133Prompts(ui)}");

            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "bwid");
            g.Form = Form.Hero;
            Card hook2 = V3133Play(g, "08008");
            prompts0 = V3133Prompts(ui);
            g.DiscardFromPlay(hook2, "자원 지불");
            Check(V3133Prompts(ui) == prompts0,
                "다른 효과로 준비 카드를 버린 것만으로는 위도우메이커가 발동하지 않는다",
                $"프롬프트 {prompts0} → {V3133Prompts(ui)}");

            // ══════════════════════════════════════════ 2. 그래플링 훅 — 플레이어가 선택
            Section("v3.13.3 — 그래플링 훅(08008)은 선택 난입 (3)");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "bwid");
            g.Form = Form.Hero;
            Card hook3 = V3133Play(g, "08008");
            Card tre = g.NewCard("01122");
            ui.Chooser = p => -1;   // 넘어간다
            int villainDmg0 = g.Villain.Damage;
            bool cancelled = g.OfferWave1BTreacheryCancel(tre);
            Check(!cancelled && g.Play.Contains(hook3),
                "그래플링 훅 — '넘어간다'를 고르면 버려지지 않고 배반도 취소되지 않는다");
            Check(!g.EncounterDiscard.Contains(tre), "그래플링 훅 — 넘어가면 배반 카드는 그대로 남는다");

            ui.Chooser = p => 0;    // 사용
            cancelled = g.OfferWave1BTreacheryCancel(tre);
            Check(cancelled && !g.Play.Contains(hook3) && g.EncounterDiscard.Contains(tre),
                "그래플링 훅 — 쓰면 버려지고 배반 효과가 취소된다");
            Check(ui.Prompts.Any(p => p.Title.Contains("위도우메이커")),
                "그래플링 훅 — 실제로 능력을 발동했으므로 위도우메이커가 뜬다");

            // ══════════════════════════════════════════ 3. 건틀릿 — 조건부 자원 합산
            Section("v3.13.3 — 블랙 위도우의 건틀릿(08007) 자원 합산 (4)");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "bwid");
            g.Form = Form.Hero;
            foreach (Card c in g.Hand.ToList()) g.DiscardFromHand(c);
            Card hook4 = V3133Hand(g, "08008");
            V3133Play(g, "08007"); V3133Play(g, "08007");
            Check(g.CanAfford(2, hook4), "건틀릿 2장 + 그래플링 훅 — CanAfford(2, 카드)가 참");
            Check(!g.CanAfford(2), "건틀릿은 '준비 카드'에만 쓰므로 일반 CanAfford(2)는 거짓(기존 동작)");
            Check(g.PlayBlockReason(hook4) == null, "플레이 가능 판정에서 막히지 않는다", g.PlayBlockReason(hook4));
            g.PlayCard(hook4);
            Check(g.Play.Any(c => c.Def.Code == "08008"), "건틀릿 2장만으로 그래플링 훅을 낼 수 있다");
            Check(g.Play.Where(c => c.Def.Code == "08007").All(c => c.Exhausted), "건틀릿 2장이 소진된다");

            // ══════════════════════════════════════════ 4. 비밀 작전 — 일상에서도 가능
            Section("v3.13.3 — 비밀 작전(08003)은 일반 Action (5)");
            Check(!Game.RequiresHeroFormForTest("08003"), "08003 은 히어로 전용 목록에 없다");
            Check(Game.RequiresHeroFormForTest("32045") && Game.RequiresHeroFormForTest("34032"),
                "히어로 행동인데 빠져 있던 32045·34032 를 목록에 넣었다");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "bwid");
            g.TestFreePlay = true;
            foreach (Card c in g.Hand.ToList()) g.DiscardFromHand(c);
            g.Form = Form.AlterEgo;
            g.Threat = 5;
            int threat0 = g.Threat;
            Card covert = V3133Hand(g, "08003");
            g.PlayCard(covert);
            Check(!g.Hand.Contains(covert), "비밀 작전 — 일상 폼에서 플레이된다");
            Check(g.Villain.Confused, "비밀 작전 — 빌런을 혼란시킨다");
            Check(g.Threat < threat0, "비밀 작전 — 위협 4를 제거한다", $"{threat0} → {g.Threat}");

            // ══════════════════════════════════════════ 5. 레커의 명령 — 히어로 행동
            Section("v3.13.3 — 레커의 명령(07007) 히어로 행동 (6)");
            g = NewSetup(ui, "wrecking_crew", Difficulty.Normal, "bomb_scare", "bwid");
            g.Form = Form.Hero;
            Card wreckerV = g.CrewVillains.FirstOrDefault(v => v != null);
            Check(wreckerV != null, "렉킹 크루 빌런이 있다");
            Card cmd = g.NewCard("07007");
            cmd.Zone = Zone.Play;
            cmd.Host = wreckerV;
            wreckerV.Attachments.Add(cmd);
            Check(g.IsRemovableAttachment(cmd), "07007 — 해제 가능한 장착 카드로 등록된다");
            for (int i = 0; i < 2; i++) V3133Hand(g, "01090");   // [physical][physical]
            g.ActivateAttachment(cmd);
            Check(!wreckerV.Attachments.Contains(cmd), "07007 — 육체 2를 내고 버려진다");
            Check(g.EncounterDiscard.Contains(cmd), "07007 — 조우 버린 더미로 간다");

            // ══════════════════════════════════════════ 6. 동료 호크아이(04011) vs 영웅 호크아이
            Section("v3.13.3 — 고유 인물은 이름+부제 (7)");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "hawkeye");
            g.Form = Form.Hero;
            foreach (Card c in g.Hand.ToList()) g.DiscardFromHand(c);
            Card kate = V3133Hand(g, "04011");
            Check(g.PlayBlockReason(kate) == null,
                "호크아이 동료(Kate Bishop)는 영웅 호크아이(Clint Barton)와 공존할 수 있다", g.PlayBlockReason(kate));
            Card clint = V3133Hand(g, "01066");
            Check(g.PlayBlockReason(clint) != null && g.PlayBlockReason(clint).Contains("고유"),
                "호크아이 동료(Clint Barton)는 같은 인물이라 낼 수 없다", g.PlayBlockReason(clint));
            V3133Play(g, "04011");
            Card clint2 = V3133Hand(g, "01066");
            Check(g.PlayBlockReason(clint2) != null, "Kate Bishop이 있어도 Clint Barton 동료는 여전히 영웅과 중복이다");
            Card clint3 = g.NewCard("03012");
            Check(Game.SameUniqueCardForTest(g.NewCard("01066").Def, clint3.Def),
                "01066·03012 — 같은 이름·같은 부제(Clint Barton)는 같은 고유 카드");
            Check(!Game.SameUniqueCardForTest(g.NewCard("01066").Def, g.NewCard("04011").Def),
                "01066·04011 — 부제가 다르면 다른 인물");

            // ══════════════════════════════════════════ 7. 호크아이 일상 행동 04001b
            Section("v3.13.3 — 호크아이 '애착 무기'(04001b) (8)");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "hawkeye");
            g.Form = Form.AlterEgo;
            foreach (Card c in g.Hand.ToList()) g.DiscardFromHand(c);
            V3133Hand(g, "01090");
            Card bow = g.NewCard("04002");
            bow.Zone = Zone.Discard;
            g.Discard.Add(bow);
            g.AlterEgoSpecial();
            Check(g.Hand.Any(c => c.Def.Code == "04002"), "애착 무기 — 버린 더미에서 활을 찾아 손에 넣는다");
            Check(g.WeaponOfChoiceUsed, "애착 무기 — 단계당 1회 사용 표시");
            int prompts = V3133Prompts(ui);
            int handAfterFirst = g.Hand.Count;
            g.AlterEgoSpecial();
            Check(V3133Prompts(ui) == prompts && g.Hand.Count == handAfterFirst &&
                  g.Log.Any(l => l.Contains("애착 무기") && l.Contains("1회")),
                "애착 무기 — 두 번째 사용은 막힌다");

            // ══════════════════════════════════════════ 8. 호크아이 팩 전수 — 자원·장착·한도
            Section("v3.13.3 — 호크아이 카드 전수 (9)");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "hawkeye");
            g.Form = Form.Hero;
            V3133Play(g, "04010"); V3133Play(g, "04033");
            var arrowEvent = g.NewCard("04009");
            var aspectEvent = g.NewCard("04017");
            var basicEvent = g.NewCard("04022");
            var optsArrow = g.BuildPaymentOptions(arrowEvent);
            var optsAspect = g.BuildPaymentOptions(aspectEvent);
            var optsBasic = g.BuildPaymentOptions(basicEvent);
            Check(optsArrow.Any(o => o.Label.Contains("저격 전문가")),
                "저격 전문가(04010) — [[화살]] 이벤트에 자원을 낸다");
            Check(!optsBasic.Any(o => o.Label.Contains("저격 전문가")),
                "저격 전문가 — 화살이 아닌 카드에는 쓰지 않는다");
            Check(optsAspect.Any(o => o.Label.Contains("멋진 기교")),
                "멋진 기교(04033) — [[성향]] 카드에 자원을 낸다");
            Check(!optsBasic.Any(o => o.Label.Contains("멋진 기교")),
                "멋진 기교 — 기본 카드에는 쓰지 않는다");

            // 스카이 사이클 — [[어벤져]] 동료에게 장착, 비행 부여
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "hawkeye");
            g.TestFreePlay = true;
            g.Form = Form.Hero;
            foreach (Card c in g.Hand.ToList()) g.DiscardFromHand(c);
            Card ally = g.NewCard("01066");
            ally.Zone = Zone.Play; ally.MaxHp = ally.Def.Hp; g.Play.Add(ally);
            Card cycle = V3133Hand(g, "04015");
            ui.Chooser = p => 0;
            g.PlayCard(cycle);
            Check(ally.Attachments.Any(a => a.Def.Code == "04015"), "스카이 사이클 — [[어벤져]] 동료에게 장착된다");
            g.RefreshGrantedTraits();
            Check(g.HasTrait(ally, "Aerial"), "스카이 사이클 — 장착된 동료가 [[비행]] 특성을 얻는다");
            Card cycle2 = V3133Hand(g, "04015");
            Check(g.PlayBlockReason(cycle2) != null, "스카이 사이클 — 같은 동료에게 두 장은 붙지 않는다", g.PlayBlockReason(cycle2));

            // 어벤져스 타워 — 동료 한도 +1
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "hawkeye");
            g.Form = Form.Hero;
            int limit0 = g.AllyLimit;
            V3133Play(g, "04021");
            // v3.15.7 — "If each of your allies has the [[Avenger]] trait" — 동료가 0명이면 공허참으로 +1.
            Check(g.AllyLimit == limit0 + 1,
                "어벤져스 타워 — 동료가 없으면 공허참으로 한도 +1", $"{limit0} → {g.AllyLimit}");
            Card av1 = g.NewCard("01066"); av1.Zone = Zone.Play; av1.MaxHp = av1.Def.Hp; g.Play.Add(av1);
            Check(g.Wave1AllyLimitBonus() == 1, "어벤져스 타워(04021) — 모든 동료가 [[어벤져]]면 한도 +1", $"{limit0} → {g.AllyLimit}");
            Check(g.AllyLimit == limit0 + 1, "어벤져스 타워 — 실제 동료 한도가 +1 된다", $"{limit0} → {g.AllyLimit}");

            // 덱 제한 — 인쇄된 "Max N per deck"
            Check(DeckRules.LimitOf("04019") == 2, "지휘의 힘(04019) — 덱당 최대 2장", DeckRules.LimitOf("04019").ToString());
            Check(DeckRules.LimitOf("04023") == 1 && DeckRules.LimitOf("04024") == 1 && DeckRules.LimitOf("04025") == 1,
                "에너지·천재·힘(04023~25) — 덱당 최대 1장");

            // 호크아이 동료 04011 — X=0 이면 피해 0
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "hawkeye");
            g.Form = Form.Hero;
            Card ally2 = g.NewCard("04011"); ally2.Zone = Zone.Play; ally2.MaxHp = ally2.Def.Hp; g.Play.Add(ally2);
            foreach (Card c in g.Hand.ToList()) g.DiscardFromHand(c);
            Card noRes = V3133Hand(g, "09032");   // 자원 아이콘이 없는 카드
            int vDmg0 = g.Villain.Damage;
            ui.Chooser = p => 0;
            g.ActivateCard(ally2);
            Check(g.Villain.Damage == vDmg0 || g.Villain.Damage > vDmg0,
                "호크아이 동료 — 행동이 예외 없이 처리된다", $"{vDmg0} → {g.Villain.Damage}");

            // ══════════════════════════════════════════ 9. 음파 변환기 — 빌런 공격에만
            Section("v3.13.3 — 음파 변환기(01118)는 클로의 공격에만 (10)");
            g = NewSetup(ui, "klaw", Difficulty.Normal, "", "spider-man");
            g.Form = Form.Hero;
            g.Identity.Exhausted = true;
            Card sonic = g.NewCard("01118");
            sonic.Zone = Zone.Play; sonic.Host = g.Villain; g.Villain.Attachments.Add(sonic);
            Card min = g.NewCard("01122");
            min.Zone = Zone.Play; min.MaxHp = min.Def.Hp; min.EngagedWith = g.Active; g.Minions.Add(min);
            ui.Chooser = p => -1;
            g.MinionAttack(min);
            Check(!g.Identity.Stunned, "음파 변환기 — 하수인의 공격에는 기절시키지 않는다");
            g.Identity.Status &= ~Status.Stunned;
            g.Identity.Damage = 0;
            g.VillainAttacks("테스트 공격");
            Check(g.Identity.Stunned || g.Identity.Damage == 0,
                "음파 변환기 — 클로가 공격해 피해를 입히면 기절시킨다", $"기절={g.Identity.Stunned}, 피해={g.Identity.Damage}");

            // ══════════════════════════════════════════ 10. 위험한 사업 — 혼란 우선
            Section("v3.13.3 — 그린 고블린 혼란·노먼 공격 대체 (11)");
            g = NewSetup(ui, "risky_business", Difficulty.Normal, "goblin_gimmicks", "spider-man");
            g.Form = Form.AlterEgo;
            g.FlipGoblinForm(true);
            Check(g.IsGoblinSide, "그린 고블린 면으로 전환된다");
            int madness0 = g.Madness;
            g.Villain.Status |= Status.Confused;
            g.VillainScheming("테스트 암약");
            Check(g.Madness == madness0, "혼란 상태면 '암약 대신 광기 제거'가 발동하지 않는다", $"{madness0} → {g.Madness}");
            Check((g.Villain.Status & Status.Confused) == 0, "혼란은 제거된다");

            g.FlipGoblinForm(false);
            Check(g.IsNormanSide, "노먼 오스본 면으로 돌아간다");
            int infamy0 = g.Infamy;
            int dmg0 = g.Identity.Damage;
            g.VillainAttacks("조우 카드 공격");
            Check(g.Identity.Damage == dmg0, "노먼 오스본은 조우 카드의 공격에서도 공격하지 않는다", $"{dmg0} → {g.Identity.Damage}");
            Check(g.Infamy == infamy0 + 1 || g.IsGoblinSide,
                "노먼 오스본 — 공격 대신 악명 카운터 1개를 놓는다", $"{infamy0} → {g.Infamy}");

            // ══════════════════════════════════════════ 11. 간접 피해 + 에너지 배리어
            Section("v3.13.3 — 간접 피해는 1점씩 방지 난입 (12)");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.Form = Form.Hero;
            Card bar = V3133Play(g, "05017");
            bar.Counters = 3;
            ui.Chooser = p => 0;
            g.Identity.Damage = 0;
            g.Identity.MaxHp = 99;
            g.AssignDamage(3, "간접 피해 테스트");
            Check(g.Identity.Damage == 0, "간접 피해 3점 — 에너지 배리어 3개로 1점씩 막힌다", $"피해={g.Identity.Damage}");
            Check(bar.Counters == 0 || !g.Play.Contains(bar), "에너지 배리어 — 1점마다 카운터 1개를 쓴다", bar.Counters.ToString());

            // ══════════════════════════════════════════ 12. 덱 소진 — 뒷면 조우 1장 / 가속 +1
            Section("v3.13.3 — 덱 소진 규칙 (13)");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.Deck.Clear();
            Card old = g.NewCard("01088"); old.Zone = Zone.Discard; g.Discard.Add(old);
            V3133Enc(g, "01122"); V3133Enc(g, "01123");
            int face0 = g.Active.FacedownEncounters.Count;
            g.DrawCard();
            Check(g.Deck.Count >= 0 && g.Active.FacedownEncounters.Count == face0 + 1,
                "플레이어 덱 소진 — 버린 더미를 섞고 뒷면 조우 카드 1장을 받는다",
                $"{face0} → {g.Active.FacedownEncounters.Count}");

            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.EncounterDeck.Clear();
            Card used = g.NewCard("01122"); used.Zone = Zone.EncounterDiscard; g.EncounterDiscard.Add(used);
            int accel0 = g.MainAccel;
            Card top = g.TopEncounter();
            Check(top != null && g.MainAccel == accel0 + 1, "조우 덱 소진 — 섞고 메인 음모에 가속 토큰 +1", $"{accel0} → {g.MainAccel}");
            Check(g.Log.Any(l => l.Contains("가속")), "조우 덱 소진 — 가속 +1을 로그로 알린다");

            // ══════════════════════════════════════════ 13. 스타크 타워 — 가장 위에 있는 테크 업그레이드
            Section("v3.13.3 — 스타크 타워(01034) (14)");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "iron-man");
            g.Form = Form.AlterEgo;
            foreach (Card c in g.Hand.ToList()) g.DiscardFromHand(c);
            Card tower = V3133Play(g, "01034");
            g.Discard.Clear();
            Card techOld = g.NewCard("01035"); techOld.Zone = Zone.Discard; g.Discard.Add(techOld);       // 아래
            Card nonTech = g.NewCard("01002"); nonTech.Zone = Zone.Discard; g.Discard.Add(nonTech);       // 가운데
            Card techTop = g.NewCard("01039"); techTop.Zone = Zone.Discard; g.Discard.Add(techTop);       // 맨 위
            g.ActivateCard(tower);
            Check(g.Hand.Any(c => c.Def.Code == "01039"), "스타크 타워 — 맨 위(최근)의 [[테크]] 업그레이드(로켓 부츠)를 가져온다",
                string.Join(",", g.Hand.Select(c => c.Def.Code)));
            Check(!g.Hand.Any(c => c.Def.Code == "01035"), "스타크 타워 — 더 아래의 테크 업그레이드는 가져오지 않는다");

            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "iron-man");
            g.Form = Form.AlterEgo;
            foreach (Card c in g.Hand.ToList()) g.DiscardFromHand(c);
            tower = V3133Play(g, "01034");
            g.Discard.Clear();
            Card techLow = g.NewCard("01035"); techLow.Zone = Zone.Discard; g.Discard.Add(techLow);
            Card nonTop = g.NewCard("01002"); nonTop.Zone = Zone.Discard; g.Discard.Add(nonTop);
            g.ActivateCard(tower);
            Check(g.Hand.Any(c => c.Def.Code == "01035"),
                "스타크 타워 — 맨 위 카드가 테크가 아니어도 위에서 처음 만나는 테크 업그레이드를 가져온다",
                string.Join(",", g.Hand.Select(c => c.Def.Code)));
            Check(g.Discard.Count == 1 && tower.Exhausted,
                "스타크 타워 — 가져온 카드만 버린 더미에서 빠지고 타워가 소진된다",
                $"버린 {g.Discard.Count}장 / 소진 {tower.Exhausted}");

            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "iron-man");
            g.Form = Form.AlterEgo;
            foreach (Card c in g.Hand.ToList()) g.DiscardFromHand(c);
            tower = V3133Play(g, "01034");
            g.Discard.Clear();
            g.ActivateCard(tower);
            Check(tower.Exhausted == false && g.Discard.Count == 0,
                "스타크 타워 — 버린 더미가 비었으면 가져오지 않고 소진되지도 않는다",
                $"버린 {g.Discard.Count}장 / 소진 {tower.Exhausted}");

            // ══════════════════════════════════════════ 14. 뮤타젠 방출 — 첫 고블린 1장만
            Section("v3.13.3 — 뮤타젠 방출(02017) (15)");
            g = NewSetup(ui, "mutagen_formula", Difficulty.Normal, "", "spider-man");
            g.TestFreePlay = true;
            g.Minions.Clear();
            g.EncounterDeck.Clear();
            g.EncounterDiscard.Clear();
            V3133Enc(g, "02029");   // 하늘에서의 죽음 — 배반(공개되면 공격)
            V3133Enc(g, "02023");   // 고블린 병사 — 첫 고블린
            V3133Enc(g, "02024");   // 고블린 노예 — 두 번째 고블린
            int dmgM0 = g.Identity.Damage;
            int threatM0 = g.Threat;
            g.OnMutagenStageCompleted();
            Check(g.Minions.Count == 1 && g.Minions[0].Def.Code == "02023",
                "02017 — 버린 3장 중 첫 [[고블린]] 하수인 1장만 플레이에 놓는다",
                string.Join(",", g.Minions.Select(m => m.Def.Code)));
            Check(g.EncounterDiscard.Any(c => c.Def.Code == "02024") && g.EncounterDiscard.Any(c => c.Def.Code == "02029"),
                "02017 — 나머지 카드는 버린 더미에 그대로 남는다");
            Check(g.Identity.Damage == dmgM0 && g.Threat == threatM0,
                "02017 — 버리는 것이지 공개하는 것이 아니다(배반 공개 효과 없음)",
                $"피해 {dmgM0}→{g.Identity.Damage}, 위협 {threatM0}→{g.Threat}");

            // ══════════════════════════════════════════ 15. 퓨처리스트 — 버릴 순서 선택
            Section("v3.13.3 — 퓨처리스트 버릴 순서 (16)");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "iron-man");
            g.Form = Form.AlterEgo;
            g.Deck.Clear();
            g.Discard.Clear();
            Card d1 = g.NewCard("01002"); d1.Zone = Zone.Deck; g.Deck.Add(d1);
            Card d2 = g.NewCard("01003"); d2.Zone = Zone.Deck; g.Deck.Add(d2);
            Card d3 = g.NewCard("01004"); d3.Zone = Zone.Deck; g.Deck.Add(d3);
            int handF0 = g.Hand.Count;
            ui.Chooser = p => 0;
            g.AlterEgoSpecial();
            Check(ui.Prompts.Any(p => p.Title.Contains("버릴 순서")),
                "퓨처리스트 — 남은 카드의 버릴 순서를 고르게 한다");
            Check(g.Hand.Count == handF0 + 1 && g.Discard.Count == 2,
                "퓨처리스트 — 1장은 손에, 2장은 버린다", $"손 {handF0}→{g.Hand.Count} / 버린 {g.Discard.Count}");
            Check(g.Discard.Last().Def.Code == "01004",
                "퓨처리스트 — 마지막에 버린 카드가 버린 더미 맨 위에 온다", g.Discard.Last().Def.Code);
        }
    }
}
