using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// 큰 변경 3건(2026-12-25 저녁) — ① 능숙한 집중(16024·49023) 난입 결제 할인 소모
    /// ② 소유/조종 PlayCard 소유자 덮기 전수 ③ 헬라 토큰 뒤집기 초기화·피해 경로 밖 격파 반응.
    /// </summary>
    public static partial class Program
    {
        private static void BigChangeDeftFocusInterrupt20261225(StubUi ui)
        {
            Section("큰 변경 — 능숙한 집중 난입 결제 할인 소모 (2026-12-25)");
            ui.MultiChooser = null; ui.PayOverride = null; ui.Chooser = p => 0;

            // 수동 난입 경로(사이드 스텝 14015) — 부여 [[초능력]]+할인으로 비용 0이 돼도 소모
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 42);
                g.Form = Form.Hero; g.RecalcIdentity();
                g.Hand.Clear(); g.Minions.Clear();
                Card ev = CaHand(g, g.Active, "14015");
                ev.GrantedTraits.Add("Superpower");
                g.AddDeftFocusDiscount(g.Active);
                Check(g.ComputeCost(ev.Def) == 0, "큰변경 능숙한집중 사이드스텝 — 할인으로 비용 0",
                    "cost=" + g.ComputeCost(ev.Def));
                int[] box = { 4 };
                ReactionOffer offer = g.V193DamagePreventionOffers(box, g.Identity)
                    .FirstOrDefault(o => o.Code == "14015");
                bool used = offer != null && offer.Use();
                Check(used && box[0] == 1 && g.DeftFocusDiscountFor(g.Active) == 0,
                    "큰변경 능숙한집중 사이드스텝 — 비용 0 난입에서도 할인 소모",
                    "used=" + used + " box=" + box[0] +
                    " discount=" + g.DeftFocusDiscountFor(g.Active));
            }

            // 공용 헬퍼 PayThenDiscard 경로(카운터 펀치 01077) — 비용 0이어도 소모
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 42);
                g.Form = Form.Hero; g.RecalcIdentity();
                g.Hand.Clear(); g.Minions.Clear();
                Card ev = CaHand(g, g.Active, "01077");
                ev.GrantedTraits.Add("Superpower");
                g.AddDeftFocusDiscount(g.Active);
                int v0 = g.Villain.Damage;
                ReactionOffer offer = g.CounterPunchOffers(g.Villain)
                    .FirstOrDefault(o => o.Code == "01077");
                bool used = offer != null && offer.Use();
                Check(used && g.Villain.Damage > v0 && g.DeftFocusDiscountFor(g.Active) == 0,
                    "큰변경 능숙한집중 카운터펀치 — PayThenDiscard 경로 할인 소모",
                    "used=" + used + " discount=" + g.DeftFocusDiscountFor(g.Active));
            }

            // 공용 헬퍼 MtsPayAndDiscard 경로 — 비용이 남아 결제해도 소모(거미줄 결박 27006, 요구 [mental])
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 42);
                g.Form = Form.Hero; g.RecalcIdentity();
                g.Hand.Clear(); g.Minions.Clear();
                Card ev = CaHand(g, g.Active, "27006");   // 비용 2
                ev.GrantedTraits.Add("Superpower");
                CaHand(g, g.Active, "01015");   // 정신 자원 — 요구 충족
                g.AddDeftFocusDiscount(g.Active);
                Check(g.ComputeCost(ev.Def) == 1, "큰변경 능숙한집중 거미줄결박 — 할인 비용 1",
                    "cost=" + g.ComputeCost(ev.Def));
                bool paid = g.MtsPayAndDiscard(ev, "거미줄 결박");
                Check(paid && !g.Hand.Contains(ev) && g.DeftFocusDiscountFor(g.Active) == 0,
                    "큰변경 능숙한집중 거미줄결박 — Mts 결제 경로 할인 소모",
                    "paid=" + paid + " discount=" + g.DeftFocusDiscountFor(g.Active));
            }

            // 결제 취소 — 할인은 남고 카드도 손에 남는다
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 42);
                g.Form = Form.Hero; g.RecalcIdentity();
                g.Hand.Clear(); g.Minions.Clear();
                Card ev = CaHand(g, g.Active, "27006");
                ev.GrantedTraits.Add("Superpower");
                CaHand(g, g.Active, "01015");
                CaHand(g, g.Active, "01088");
                g.AddDeftFocusDiscount(g.Active);
                ui.PayOverride = r => new PaymentResult { Cancelled = true };
                bool paid = g.MtsPayAndDiscard(ev, "거미줄 결박");
                ui.PayOverride = null;
                Check(!paid && g.Hand.Contains(ev) && g.DeftFocusDiscountFor(g.Active) == 1,
                    "큰변경 능숙한집중 결제취소 — 할인·카드 모두 유지",
                    "paid=" + paid + " discount=" + g.DeftFocusDiscountFor(g.Active));
            }

            // 능력 비용 결제(playingCard 맥락 없음) — 초능력 카드가 손에 있어도 소모하지 않는다
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 42);
                g.Form = Form.Hero; g.RecalcIdentity();
                g.Hand.Clear(); g.Minions.Clear();
                Card ev = CaHand(g, g.Active, "49009");   // 인쇄 [[초능력]]
                Card res = CaHand(g, g.Active, "01088");
                g.AddDeftFocusDiscount(g.Active);
                var pay = new PaymentResult();
                pay.Used.Add(new ResourceOption
                {
                    Id = "t:" + res.Uid, Label = res.Name, Type = "energy",
                    Value = 1, Card = res, Source = "hand"
                });
                g.ApplyPayment(pay, 1);   // 능력 비용 — 맥락 없음
                Check(g.DeftFocusDiscountFor(g.Active) == 1 && g.Hand.Contains(ev),
                    "큰변경 능숙한집중 능력비용 — 맥락 없는 결제는 소모하지 않음");
                // 같은 결제에 플레이 맥락을 실으면 소모된다
                Card res2 = CaHand(g, g.Active, "01088");
                var pay2 = new PaymentResult();
                pay2.Used.Add(new ResourceOption
                {
                    Id = "t:" + res2.Uid, Label = res2.Name, Type = "energy",
                    Value = 1, Card = res2, Source = "hand"
                });
                g.ApplyPayment(pay2, 1, ev);
                Check(g.DeftFocusDiscountFor(g.Active) == 0,
                    "큰변경 능숙한집중 결제맥락 — playingCard를 실으면 소모");
            }

            // [[초능력]]이 아닌 카드 플레이 결제 — 소모하지 않는다
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 42);
                g.Form = Form.Hero; g.RecalcIdentity();
                g.Hand.Clear(); g.Minions.Clear();
                Card ev = CaHand(g, g.Active, "14015");   // [[방어]]뿐
                Card res = CaHand(g, g.Active, "01088");
                g.AddDeftFocusDiscount(g.Active);
                var pay = new PaymentResult();
                pay.Used.Add(new ResourceOption
                {
                    Id = "t:" + res.Uid, Label = res.Name, Type = "energy",
                    Value = 1, Card = res, Source = "hand"
                });
                g.ApplyPayment(pay, 1, ev);
                Check(g.DeftFocusDiscountFor(g.Active) == 1,
                    "큰변경 능숙한집중 비초능력 — 플레이 결제여도 소모하지 않음");
            }

            // 2인 — 난입을 낸 플레이어 할인만 소모되고 다른 플레이어 할인은 남는다
            {
                Game g = CaDuo(ui);
                g.AddDeftFocusDiscount(g.Players[0]);
                g.AddDeftFocusDiscount(g.Players[1]);
                g.ActiveIndex = 1;
                g.Hand.Clear(); g.Minions.Clear();
                Card ev = CaHand(g, g.Players[1], "14015");
                ev.GrantedTraits.Add("Superpower");
                int[] box = { 4 };
                ReactionOffer offer = g.V193DamagePreventionOffers(box, g.Identity)
                    .FirstOrDefault(o => o.Code == "14015");
                bool used = offer != null && offer.Use();
                Check(used && g.DeftFocusDiscountFor(g.Players[1]) == 0 &&
                      g.DeftFocusDiscountFor(g.Players[0]) == 1,
                    "큰변경 능숙한집중 2인 — 낸 플레이어 할인만 소모",
                    "p0=" + g.DeftFocusDiscountFor(g.Players[0]) +
                    " p1=" + g.DeftFocusDiscountFor(g.Players[1]));
            }
            ui.Chooser = p => 0;
            ui.MultiChooser = null; ui.PayOverride = null;
        }

        private static void BigChangePlayCardOwner20261225(StubUi ui)
        {
            Section("큰 변경 — 소유/조종 PlayCard 소유자 덮기 전수 (2026-12-25)");
            ui.MultiChooser = null; ui.PayOverride = null; ui.Chooser = p => 0;

            // 아무 플레이어 조종(방탄조끼 01081) — p0가 내서 p1 조종으로 놓아도 소유자는 p0
            {
                Game g = CaDuo(ui);
                PlayerState p0 = g.Players[0], p1 = g.Players[1];
                Card vest = CaHand(g, p0, "01081");
                CaHand(g, p0, "01088");   // 비용 1
                ui.Chooser = p =>
                {
                    int i = p.Options.FindIndex(o => ReferenceEquals(o.Tag, p1));
                    return i >= 0 ? i : 0;
                };
                bool played;
                using (g.As(p0)) played = g.PlayCard(vest);
                Check(played && p1.Play.Contains(vest) && g.ControllerOf(vest) == p1,
                    "큰변경 소유조종 아무플레이어조종 — 조종은 고른 플레이어(p1)");
                Check(vest.Owner == p0,
                    "큰변경 소유조종 아무플레이어조종 — 소유자는 낸 플레이어(p0) 유지",
                    "owner=" + (vest.Owner != null ? vest.Owner.Label : "null"));
                using (g.As(p1)) g.DiscardFromPlay(vest, "큰변경 테스트");
                Check(p0.Discard.Contains(vest) && !p1.Discard.Contains(vest),
                    "큰변경 소유조종 아무플레이어조종 — 떠날 때 소유자(p0) 버린 더미로");
            }

            // 소유자가 비어 있는 아무 플레이어 조종 카드 — 조종자가 아니라 낸 플레이어로 채움
            {
                Game g = CaDuo(ui);
                PlayerState p0 = g.Players[0], p1 = g.Players[1];
                Card vest = CaHand(g, p0, "01081");
                vest.Owner = null;   // 덱 카드처럼 소유자 미지정
                CaHand(g, p0, "01088");
                ui.Chooser = p =>
                {
                    int i = p.Options.FindIndex(o => ReferenceEquals(o.Tag, p1));
                    return i >= 0 ? i : 0;
                };
                using (g.As(p0)) g.PlayCard(vest);
                Check(p1.Play.Contains(vest) && vest.Owner == p0,
                    "큰변경 소유조종 소유자미지정 — 조종자(p1)가 아니라 낸 플레이어(p0)로 채움");
            }

            // 빌린 동료(소유자 p1, p0 손패) — p0가 내도 소유자 p1 유지, 버리면 p1 더미로
            {
                Game g = CaDuo(ui);
                PlayerState p0 = g.Players[0], p1 = g.Players[1];
                Card ally = CaHand(g, p0, "01002");   // 블랙 캣 비용 2
                ally.Owner = p1;
                CaHand(g, p0, "01088"); CaHand(g, p0, "01088");
                ui.Chooser = p => 0;
                bool played;
                using (g.As(p0)) played = g.PlayCard(ally);
                Check(played && p0.Play.Contains(ally) && g.ControllerOf(ally) == p0 &&
                      ally.Owner == p1,
                    "큰변경 소유조종 빌린동료 — 조종 p0, 소유자 p1 유지");
                using (g.As(p0)) g.DiscardFromPlay(ally, "큰변경 테스트");
                Check(p1.Discard.Contains(ally) && !p0.Discard.Contains(ally),
                    "큰변경 소유조종 빌린동료 — 떠날 때 소유자(p1) 버린 더미로");
            }

            // 빌린 장착물(소유자 p1) — 적에게 붙어도 소유자 유지(구간24 E8 경로)
            {
                Game g = CaDuo(ui);
                PlayerState p0 = g.Players[0], p1 = g.Players[1];
                Card minion = g.NewCard("01121");
                minion.MaxHp = Math.Max(1, minion.Def.Hp);
                minion.Zone = Zone.Play; minion.EngagedWith = p0;
                g.Minions.Add(minion);
                Card tracker = CaHand(g, p0, "01007");   // 스파이더 추적기 — 적에게 장착
                tracker.Owner = p1;
                CaHand(g, p0, "01088");
                ui.Chooser = p => 0;
                bool played;
                using (g.As(p0)) played = g.PlayCard(tracker);
                Check(played && tracker.Host == minion && tracker.Owner == p1,
                    "큰변경 소유조종 빌린장착물 — 붙어도 소유자 p1 유지",
                    "host=" + (tracker.Host != null ? tracker.Host.Name : "null"));
            }

            // PlayCardFree(혼돈 마법 등)도 같은 규칙 — 빌린 동료 소유자 유지
            {
                Game g = CaDuo(ui);
                PlayerState p0 = g.Players[0], p1 = g.Players[1];
                Card ally = CaHand(g, p0, "01002");
                ally.Owner = p1;
                using (g.As(p0)) g.PlayCardFree(ally);
                Check(p0.Play.Contains(ally) && ally.Owner == p1,
                    "큰변경 소유조종 PlayCardFree — 소유자 p1 유지");
            }

            // 플레이 취소 롤백 — 소유자 미지정 카드가 취소로 돌아오면 소유자도 원래대로
            {
                Game g = CaDuo(ui);
                PlayerState p0 = g.Players[0];
                p0.Play.Clear(); p0.Discard.Clear();
                Card ally = g.NewCard("01020");
                ally.Zone = Zone.Discard; ally.Owner = p0;
                p0.Discard.Add(ally);
                Card ev = CaHand(g, p0, "23020");   // 메이크 더 콜 재판
                ev.Owner = null;
                CaHand(g, p0, "01051"); CaHand(g, p0, "01051"); CaHand(g, p0, "01051");
                ui.Chooser = p => p.Title.Contains("메이크 더 콜") ? -1 : 0;
                bool played;
                using (g.As(p0)) played = g.PlayCard(ev);
                Check(!played && p0.Hand.Contains(ev) && ev.Owner == null,
                    "큰변경 소유조종 취소롤백 — 소유자 미지정 상태로 복원");
            }
            ui.Chooser = p => 0;
            ui.MultiChooser = null; ui.PayOverride = null;
        }

        private static void BigChangeHelaFlipDirectDefeat20261225(StubUi ui)
        {
            Section("큰 변경 — 헬라 토큰 뒤집기 초기화·피해 경로 밖 격파 반응 (2026-12-25)");
            ui.MultiChooser = null; ui.PayOverride = null; ui.Chooser = p => 0;

            // 헬라 신비→부상 뒤집기 — 피해 토큰 초기화, 상태 장수·카운터·보정 승계
            {
                Game g = NewSetup(ui, "hela", Difficulty.Normal, "legions_of_hel", "spectrum", 42);
                g.Villain.Status = Status.Tough;
                g.Villain.ToughCards = 2;
                g.Villain.Counters = 3;
                g.Villain.TempAtk = 2;
                g.Villain.GrantedTraits.Add("BigChangeTrait");
                g.Villain.Exhausted = true;
                g.Villain.Damage = g.Villain.MaxHp;
                g.VillainDefeated();   // 오딘이 잡혀 있어 부상 면으로 뒤집힌다
                Check(g.MtsHelaWounded && g.Villain.Damage == 0,
                    "큰변경 헬라 뒤집기 — 부상 면 피해 토큰 초기화");
                Check(g.Villain.Tough && g.Villain.ToughCards == 2 && g.Villain.Counters == 3 &&
                      g.Villain.TempAtk == 2 && g.Villain.Exhausted &&
                      g.Villain.GrantedTraits.Contains("BigChangeTrait"),
                    "큰변경 헬라 뒤집기 — 강인함 장수·카운터·임시 보정·부여 특성 승계",
                    "toughCards=" + g.Villain.ToughCards + " counters=" + g.Villain.Counters);
                // 강인함 2장이 한 장씩 소모된다(장수 승계가 실제로 동작)
                int dealt = g.DealDamage(g.Villain, 4, false, "큰변경 테스트");
                Check(dealt == 0 && g.Villain.Tough && g.Villain.ToughCards == 1,
                    "큰변경 헬라 강인함 — 첫 피해는 강인함 1장으로 막힘");
                dealt = g.DealDamage(g.Villain, 4, false, "큰변경 테스트");
                Check(dealt == 0 && !g.Villain.Tough && g.Villain.ToughCards == 0,
                    "큰변경 헬라 강인함 — 둘째 피해로 강인함 소진");
                dealt = g.DealDamage(g.Villain, 5, false, "큰변경 테스트");
                Check(dealt == 5 && g.Villain.Damage == 5 && !g.GameEnded,
                    "큰변경 헬라 부상 면 — 피해 토큰 누적·격파 없음");
                // 부가 음모 격파로 신비 면 복귀 — 쌓인 토큰 초기화, 승계분 유지
                g.MtsAfterSideSchemeDefeated(g.NewCard("21140"));
                Check(!g.MtsHelaWounded && g.Villain.Damage == 0 && g.Villain.MaxHp > 0,
                    "큰변경 헬라 복귀 — 쌓인 피해 토큰 초기화·체력 회복",
                    g.Villain.Def.Code + " dmg=" + g.Villain.Damage);
                Check(g.Villain.Counters == 3 && g.Villain.TempAtk == 2 &&
                      g.Villain.GrantedTraits.Contains("BigChangeTrait"),
                    "큰변경 헬라 복귀 — 카운터·보정·특성 승계 유지");
            }

            // 강철 뱀(64029) 직접 격파 — 조우 효과라 격파자 없음(추정 오발동 방지)
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 42);
                g.Form = Form.Hero; g.RecalcIdentity();
                g.Minions.Clear(); g.SideSchemes.Clear();
                Card davos = g.NewCard("64027");
                davos.Zone = Zone.Play; davos.MaxHp = Math.Max(1, davos.Def.Hp);
                davos.EngagedWith = g.Active; g.Minions.Add(davos);
                Card crane = g.NewCard("64028");
                crane.Zone = Zone.Play; crane.MaxHp = Math.Max(1, crane.Def.Hp);
                crane.EngagedWith = g.Active; g.Minions.Add(crane);
                Card scheme = g.NewCard("64029");
                scheme.Zone = Zone.Play; g.SideSchemes.Add(scheme);
                g.LastMinionDefeatCredit = g.Active;   // 이전 격파 기록이 남아 있어도
                int bonus = g.W117SteelSerpentAtkBonus(davos);
                Check(bonus == 3 && !g.Minions.Contains(crane),
                    "큰변경 강철뱀 — 학의 딸 격파·공격 +3");
                Check(g.LastMinionDefeatCredit == null,
                    "큰변경 강철뱀 — 조우 효과 격파라 격파자 추정 없음");
            }

            // 레이디 데드풀(44016) 직접 격파 — 적 공격 맥락에서도 조종자가 격파자
            {
                Game g = CaDuo(ui);
                PlayerState p0 = g.Players[0];
                Card lady = CaPlay(g, p0, "44016");
                Card minion = g.NewCard("01121");
                minion.Zone = Zone.Play; minion.MaxHp = Math.Max(1, minion.Def.Hp);
                minion.EngagedWith = p0; g.Minions.Add(minion);
                g.LastMinionDefeatCredit = null;
                g.GmwCurrentStrikeAttacker = g.Villain;   // 적 공격으로 격파되는 맥락
                using (g.As(p0)) g.DefeatAlly(lady);
                g.GmwCurrentStrikeAttacker = null;
                Check(!g.Minions.Contains(minion) && g.LastMinionDefeatCredit == p0,
                    "큰변경 레이디데드풀 — 직접 격파의 격파자는 동료 조종자",
                    "credit=" + (g.LastMinionDefeatCredit != null ? g.LastMinionDefeatCredit.Label : "null"));
            }
            ui.Chooser = p => 0;
            ui.MultiChooser = null; ui.PayOverride = null;
        }
    }
}
