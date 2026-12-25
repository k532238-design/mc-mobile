using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// 정리 2단계 묶음2(2026-12-25) — 플레이어별 저장소·자원 경로 + 근사 A그룹 부분 적용.
    /// 재판 묶음8: B3 헬리캐리어·C18 퀀캐리어·C11 웹슈터·D1 임기응변은 1단계 처리 확인,
    /// C12 능숙한 집중 16024/49023 플레이어별 저장+현재 특성, C13 방어 에너지
    /// 32018/38017 결제 경로 전체 드로우. 근사9 잡동사니 속에 숨은 40106,
    /// 근사10 노출된 저거너트 40122b, 근사11 시니스터의 변장 40144.
    /// </summary>
    public static partial class Program
    {
        private static Card S3Attach(Game g, Card host, string code)
        {
            Card a = g.NewCard(code);
            a.Zone = Zone.Play;
            a.Host = host;
            host.Attachments.Add(a);
            return a;
        }

        private static PaymentResult S3PayWith(Card spent, string source = "hand", PlayerState helpFrom = null)
        {
            var pay = new PaymentResult();
            pay.Used.Add(new ResourceOption
            {
                Id = "s3:" + spent.Uid,
                Label = spent.Name,
                Type = "wild",
                Value = 1,
                Card = spent,
                Source = source,
                HelpFrom = helpFrom,
                HelpFromIndex = helpFrom != null ? helpFrom.Index : -1,
            });
            return pay;
        }

        private static void CleanupStage2Bundle2_20261225(StubUi ui)
        {
            Section("정리 2단계 묶음2 — 플레이어별 저장소·자원 경로 + 근사 A 부분 (2026-12-25)");
            ui.MultiChooser = null; ui.PayOverride = null; ui.Chooser = p => 0;

            // ── C12 능숙한 집중: 두 플레이어가 각자 써도 서로의 할인이 사라지지 않는다
            {
                Game g = CaDuo(ui);
                Card deft0 = CaPlay(g, g.Players[0], "16024");
                Card deft1 = CaPlay(g, g.Players[1], "49023");
                g.ActiveIndex = 0;
                g.ActivateCard(deft0);
                g.ActiveIndex = 1;
                g.RecalcIdentity();
                g.ActivateCard(deft1);
                Check(g.DeftFocusDiscountFor(g.Players[0]) == 1 &&
                      g.DeftFocusDiscountFor(g.Players[1]) == 1,
                    "C12 16024·49023 플레이어별 저장 — 다른 플레이어가 써도 앞사람 할인 유지",
                    "p0=" + g.DeftFocusDiscountFor(g.Players[0]) +
                    " p1=" + g.DeftFocusDiscountFor(g.Players[1]));
                int baseCost = CardDatabase.Get("49009").Cost;   // [[초능력]] 이벤트 비용 3
                Check(g.ComputeCost(CardDatabase.Get("49009")) == baseCost - 1,
                    "C12 활성 플레이어 본인 할인만 비용에 반영",
                    "cost=" + g.ComputeCost(CardDatabase.Get("49009")));
                // p1이 초능력 카드를 내면 p1 할인만 소모되고 p0 할인은 남는다
                Card played = g.NewCard("49009");
                g.GmwConsumeDiscounts(played);
                Check(g.DeftFocusDiscountFor(g.Players[1]) == 0 &&
                      g.DeftFocusDiscountFor(g.Players[0]) == 1,
                    "C12 소모도 플레이어별 — 다른 플레이어 할인은 남음");
                // 턴 종료 만료도 그 플레이어만
                g.AddDeftFocusDiscount(g.Players[1]);
                g.W84EndOfTurn(g.Players[0]);
                Check(g.DeftFocusDiscountFor(g.Players[0]) == 0 &&
                      g.DeftFocusDiscountFor(g.Players[1]) == 1,
                    "C12 턴 종료 만료는 그 플레이어 할인만");
            }

            // ── C12 같은 플레이어가 두 재판을 모두 쓰면 합산되고 한 번에 소모된다
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 42);
                g.Form = Form.Hero; g.RecalcIdentity();
                Card d1 = CaPlay(g, g.Active, "16024");
                Card d2 = CaPlay(g, g.Active, "49023");
                g.ActivateCard(d1);
                g.ActivateCard(d2);
                Check(g.DeftFocusDiscountFor(g.Active) == 2 &&
                      g.ComputeCost(CardDatabase.Get("49009")) == CardDatabase.Get("49009").Cost - 2,
                    "C12 같은 플레이어 16024+49023 합산 -2 (이중 차감 아님)",
                    "discount=" + g.DeftFocusDiscountFor(g.Active) +
                    " cost=" + g.ComputeCost(CardDatabase.Get("49009")));
            }

            // ── C12 현재 특성 판정: 부여된 [[초능력]] 카드도 할인·소모 대상이다(양 재판 공통)
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 42);
                g.Form = Form.Hero; g.RecalcIdentity();
                g.Hand.Clear();
                Card ev = CaHand(g, g.Active, "14015");   // 인쇄 특성은 [[방어]]뿐, 비용 1
                ev.GrantedTraits.Add("Superpower");
                g.AddDeftFocusDiscount(g.Active);
                Check(g.IsSuperpowerCard(ev.Def, ev) && g.IsSuperpowerCard(ev.Def) &&
                      g.W84DeftFocusCostReduction(ev.Def) == 1 &&
                      g.ComputeCost(ev.Def) == 0,
                    "C12 부여 특성 [[초능력]]도 현재 특성으로 할인 적용",
                    "cost=" + g.ComputeCost(ev.Def));
                g.GmwConsumeDiscounts(ev);
                Check(g.DeftFocusDiscountFor(g.Active) == 0,
                    "C12 부여 특성 카드 플레이 시 할인 소모");
                // 인쇄 [[초능력]]이 아닌 카드는 할인 없음
                g.AddDeftFocusDiscount(g.Active);
                Card plain = CaHand(g, g.Active, "14015");
                Check(g.ComputeCost(plain.Def) == plain.Def.Cost - 1,
                    "C12 손패에 부여 특성 사본이 있으면 정의 기준 비용도 현재 특성으로 본다");
                plain.GrantedTraits.Clear();
                ev.GrantedTraits.Clear();
                Check(g.W84DeftFocusCostReduction(plain.Def) == 0,
                    "C12 [[초능력]]이 아니면 할인 없음");
            }

            // ── C13 방어 에너지: 두 재판 모두 [[방어]] 이벤트 비용으로 쓰면 드로우
            foreach (string code in new[] { "32018", "38017" })
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 42);
                g.Form = Form.Hero; g.RecalcIdentity();
                g.Hand.Clear();
                Card ev = g.NewCard("14015");   // [[방어]] 이벤트
                Card spent = g.NewCard(code);
                int hand0 = g.Hand.Count;
                g.W6OnEventPayment(ev, S3PayWith(spent));
                Check(g.Hand.Count == hand0 + 1,
                    "C13 " + code + " [[방어]] 이벤트 비용으로 쓰면 1장 드로우",
                    "hand " + hand0 + "->" + g.Hand.Count);
                // 일반 플레이 경로처럼 W65 훅까지 이어 불러도 두 번 뽑지 않는다
                g.W65AfterEventPayment(ev, S3PayWith(spent));
                Check(g.Hand.Count == hand0 + 1,
                    "C13 " + code + " 결제 훅이 겹쳐도 드로우는 한 번만");
                // [[방어]]가 아닌 이벤트면 드로우 없음
                Card atkEv = g.NewCard("01054");   // 어퍼컷 [[공격]]
                g.W6OnEventPayment(atkEv, S3PayWith(spent));
                Check(g.Hand.Count == hand0 + 1,
                    "C13 " + code + " [[방어]] 이벤트가 아니면 드로우 없음");
                // 일상 형태에서는 히어로 난입이라 발동하지 않는다
                g.Form = Form.AlterEgo; g.RecalcIdentity();
                g.W6OnEventPayment(ev, S3PayWith(spent));
                Check(g.Hand.Count == hand0 + 1,
                    "C13 " + code + " 일상 형태에서는 드로우 없음");
            }

            // ── C13 대납: 다른 플레이어가 방어 에너지를 내면 그 플레이어가 뽑는다
            {
                Game g = CaDuo(ui);
                Card ev = g.NewCard("14015");
                Card spent = g.NewCard("38017");
                int hand0 = g.Players[0].Hand.Count;
                int hand1 = g.Players[1].Hand.Count;
                g.ActiveIndex = 0;
                g.W6OnEventPayment(ev, S3PayWith(spent, "help", g.Players[1]));
                Check(g.Players[1].Hand.Count == hand1 + 1 && g.Players[0].Hand.Count == hand0,
                    "C13 대납한 플레이어(히어로 형태)가 드로우",
                    "p0 " + hand0 + "->" + g.Players[0].Hand.Count +
                    " p1 " + hand1 + "->" + g.Players[1].Hand.Count);
            }

            // ── C13 전용 결제 경로: 사이드 스텝(14015)·옆걸음(26019) 난입에서도 드로우
            foreach (string evCode in new[] { "14015", "26019" })
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 42);
                g.Form = Form.Hero; g.RecalcIdentity();
                g.Hand.Clear(); g.Minions.Clear();
                CaHand(g, g.Active, evCode);
                CaHand(g, g.Active, "38017");   // 비용 1을 방어 에너지로 낸다
                int[] box = { 4 };
                ui.Chooser = p =>
                {
                    int i = p.Options.FindIndex(o => ReferenceEquals(o.Tag, g.Villain));
                    return i >= 0 ? i : 0;
                };
                ReactionOffer offer = evCode == "14015"
                    ? g.V193DamagePreventionOffers(box, g.Identity).FirstOrDefault(o => o.Code == "14015")
                    : g.V38AttackInterruptOffers(box, g.Villain).FirstOrDefault(o => o.Code == "26019");
                bool used = offer != null && offer.Use();
                Check(used && box[0] == 1 && g.Hand.Count == 1,
                    "C13 " + evCode + " 전용 난입 경로에서도 38017 드로우 (손패 2-2+1)",
                    "used=" + used + " box=" + box[0] + " hand=" + g.Hand.Count);
            }
            ui.Chooser = p => 0;

            // ── 근사9 잡동사니 속에 숨은: 출처 조종자가 공격 대상이다(활성 플레이어 아님)
            {
                Game g = CaDuo(ui);
                g.Minions.Clear();
                Card clutter = S3Attach(g, g.Villain, "40106");
                clutter.Counters = 2;
                Card ally1 = CaPlay(g, g.Players[1], "01051");   // p1 동료가 피해를 준다
                ally1.MaxHp = 10;
                int dmg0 = g.Players[0].Identity.Damage;
                int dmg1 = g.Players[1].Identity.Damage;
                ui.Chooser = p => p.Title == "방어 선택" ? p.IndexOfTag("none") : -1;
                g.ActiveIndex = 0;
                using (g.EffectScope(ally1))
                    g.DealDamage(g.Villain, 1, false, "테스트 라벨");
                Check(!g.Villain.Attachments.Contains(clutter) &&
                      g.Players[1].Identity.Damage > dmg1 &&
                      g.Players[0].Identity.Damage == dmg0,
                    "근사9 40106 출처 조종자(p1)를 공격, 활성 플레이어(p0)는 아님",
                    "p0dmg=" + g.Players[0].Identity.Damage + " p1dmg=" + g.Players[1].Identity.Damage);
            }
            ui.Chooser = p => 0;

            // ── 근사9 이름 폴백: 범위가 없어도 출처 이름으로 조종자를 찾는다
            {
                Game g = CaDuo(ui);
                Card ally1 = CaPlay(g, g.Players[1], "01051");
                Check(ReferenceEquals(g.DamageSourcePlayer(ally1.Name), g.Players[1]),
                    "근사9 출처 이름 폴백으로 동료 조종자 판정");
                Check(g.DamageSourcePlayer("없는 이름") == null,
                    "근사9 출처를 모르면 null (호출부가 활성 플레이어로 폴백)");
            }

            // ── 근사10 노출된 저거너트: 공용 인쇄 자원 헬퍼(범위 우선, 이름 폴백)
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 42);
                g.Form = Form.Hero; g.RecalcIdentity();
                S3Attach(g, g.Villain, "40122b");
                Card mentalEv = g.NewCard("14015");   // 인쇄 자원 [mental]
                Card physEv = g.NewCard("01054");     // 인쇄 자원 [physical]
                int v0 = g.Villain.Damage;
                using (g.EffectScope(mentalEv))
                    g.DealDamage(g.Villain, 2, false, "테스트 라벨");
                Check(g.Villain.Damage == v0 + 3,
                    "근사10 40122b 정신 자원 출처 카드 피해 +1",
                    "villainDmg=" + g.Villain.Damage);
                using (g.EffectScope(physEv))
                    g.DealDamage(g.Villain, 2, false, "테스트 라벨");
                Check(g.Villain.Damage == v0 + 5,
                    "근사10 40122b 정신 자원이 아닌 출처는 +1 없음");
                // 이름 폴백: 범위 없이 정신 자원 동료 이름으로 준 피해도 +1
                Card tigra = CaPlay(g, g.Active, "01051");   // 인쇄 자원 [mental]
                tigra.MaxHp = 10;
                g.DealDamage(g.Villain, 2, false, tigra.Name);
                Check(g.Villain.Damage == v0 + 8,
                    "근사10 40122b 이름 폴백으로 정신 자원 동료 피해 +1",
                    "villainDmg=" + g.Villain.Damage);
                // 출처 카드가 확정됐으면 이름이 정신 자원 카드와 같아도 뒤집지 않는다
                using (g.EffectScope(physEv))
                    g.DealDamage(g.Villain, 2, false, tigra.Name);
                Check(g.Villain.Damage == v0 + 10,
                    "근사10 출처 카드 확정 시 이름 폴백으로 뒤집지 않음");
            }

            // ── 근사11 시니스터의 변장: 조우 효과 피해는 변장을 소모하지 않는다
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 42);
                g.Form = Form.Hero; g.RecalcIdentity();
                Card disguise = S3Attach(g, g.Villain, "40144");
                int v0 = g.Villain.Damage;
                int prompts0 = ui.Prompts.Count;
                using (g.AsEncounterEffect())
                    g.DealDamage(g.Villain, 2, false, "조우 라벨");
                Check(g.Villain.Attachments.Contains(disguise) && g.Villain.Damage == v0 + 2 &&
                      !ui.Prompts.Skip(prompts0).Any(p => p.Title == "시니스터의 변장"),
                    "근사11 40144 조우 효과 피해는 변장 미소모 (플레이어 페이즈여도)",
                    "villainDmg=" + g.Villain.Damage);
            }

            // ── 근사11 빌런 페이즈의 플레이어 피해도 변장이 걸린다
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 42);
                g.Form = Form.Hero; g.RecalcIdentity();
                g.Phase = Phase.Villain;
                Card disguise = S3Attach(g, g.Villain, "40144");
                Card ally = CaPlay(g, g.Active, "01051");
                ally.MaxHp = 10; ally.Damage = 9;   // 남은 체력 1 — 가장 적은 아군
                int v0 = g.Villain.Damage;
                ui.Chooser = p => p.Title == "시니스터의 변장" ? 1 : 0;   // 대신 받는다
                using (g.EffectScope(ally))
                    g.DealDamage(g.Villain, 2, false, "테스트 라벨");
                Check(!g.Villain.Attachments.Contains(disguise) && g.Villain.Damage == v0 &&
                      !g.Play.Contains(ally),   // 남은 체력 1인 동료가 2점을 대신 받아 격파됨
                    "근사11 40144 빌런 페이즈 플레이어 피해도 변장 발동, 가장 적은 아군이 대신 받음",
                    "villainDmg=" + g.Villain.Damage + " allyDmg=" + ally.Damage);
            }
            ui.Chooser = p => 0;

            // ── 근사11 [mental][mental]은 피해를 준 플레이어가 낸다
            {
                Game g = CaDuo(ui);
                Card disguise = S3Attach(g, g.Villain, "40144");
                Card ally1 = CaPlay(g, g.Players[1], "01051");
                ally1.MaxHp = 10;
                g.Players[0].Hand.Clear();
                g.Players[1].Hand.Clear();
                CaHand(g, g.Players[1], "01051");   // [mental] 자원
                CaHand(g, g.Players[1], "01051");
                int v0 = g.Villain.Damage;
                ui.Chooser = p => p.Title == "시니스터의 변장" ? 0 : 0;   // 자원 소비
                g.ActiveIndex = 0;
                using (g.EffectScope(ally1))
                    g.DealDamage(g.Villain, 2, false, "테스트 라벨");
                Check(!g.Villain.Attachments.Contains(disguise) && g.Villain.Damage == v0 + 2 &&
                      g.Players[1].Hand.Count == 0,
                    "근사11 40144 출처 조종자(p1)가 [mental][mental]을 내고 피해 그대로",
                    "villainDmg=" + g.Villain.Damage + " p1hand=" + g.Players[1].Hand.Count);
            }
            ui.Chooser = p => 0;
            ui.MultiChooser = null; ui.PayOverride = null;
        }
    }
}
