using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;
using MarvelChampionsPC.Engine.Cards;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// v3.15.17 — Limit 이관(A) + 관통 0피해(F).
    ///
    /// A — 직접 호출로 이관한 23개 능력(RRG p.26-27 Limit) 중 대표 케이스:
    ///  1. 과학자(01001b) — 결제 경로 직접 호출, 게이트 차감 + 라운드 초기화.
    ///  2. 골라이어스(23015) — 기존 강제 없음 → 게이트가 새로 막는다(준비돼도 같은 단계 재사용 불가).
    ///  3. 초고속(14001a) vs 퀵실버(동료)(15002) — 옛 V192PhaseUsed 공용 bool 은 서로를 막았으나,
    ///     원문은 능력별 한도라 각자 따로 쓴다.
    ///  4. 스파이더우먼 초인적 민첩(04031a) — 성향마다 라운드 1회(scopeKey=성향).
    ///  5. 주문 무효화(09030) — 취소된 이벤트도 Limit 한도에 산다(조기 반환 경로 직접 차감).
    /// F — 관통(RRG Piercing p.32: 피해를 주지 않는 공격은 강인함을 버리지 않는다):
    ///  6. 정상 관통 공격 — 강인함이 벗겨지고 피해가 들어간다.
    ///  7. 방어구 흡수(강화 라이노 슈트)로 최종 피해 0 — 벗긴 강인함이 되돌아온다.
    ///  8. 공격력 0인 관통 공격 — 강인함이 그대로 남는다.
    ///  9. 꿰뚫는 일격(04044, JSON 공격) — 관통 + 방어구 흡수 시 강인함 유지.
    /// </summary>
    public static partial class Program
    {
        private static void V31517LimitPiercing(StubUi ui)
        {
            Game g;
            LimitRule rule;

            // ══════════════════════════════════════════ A1. 과학자 — 결제 경로 게이트
            Section("v3.15.17 — 과학자(01001b): 결제 경로 공용 게이트");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.Form = Form.AlterEgo;
            rule = LimitRegistry.ForAbility("01001b", "scientist");
            Check(rule != null && rule.Period == LimitPeriod.Round, "과학자 — 라운드 한도 규칙");
            Check(g.ScientistAvailable, "과학자 — 처음에는 사용 가능");
            var payOpts = g.BuildPaymentOptions(null);
            ResourceOption scientist = payOpts.FirstOrDefault(o => o.Source == "scientist");
            Check(scientist != null, "과학자 — 결제 목록에 있음");
            if (scientist != null)
            {
                var scientistPay = new PaymentResult();
                scientistPay.Used.Add(scientist);
                g.ApplyPayment(scientistPay, 1);
            }
            Check(g.LimitUsage.Used(rule, g.Identity, g.Active) == 1, "과학자 — 게이트에 1회 차감",
                g.LimitUsage.Used(rule, g.Identity, g.Active).ToString());
            Check(g.ScientistUsed, "과학자 — 사용 표시(골든 호환용)도 남는다");
            Check(!g.ScientistAvailable, "과학자 — 사용 후에는 다시 못 씀");
            Check(!g.BuildPaymentOptions(null).Any(o => o.Source == "scientist"), "과학자 — 사용 후 결제 목록에서 빠짐");
            g.EndOfVillainPhase();
            Check(g.ScientistAvailable, "과학자 — 다음 라운드에는 다시 사용 가능");

            // ══════════════════════════════════════════ A2. 골라이어스(23015) — 신규 강제
            Section("v3.15.17 — 골라이어스(23015): 단계 1회 신규 강제");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "captain-marvel");
            g.Form = Form.Hero;
            ui.Chooser = p => 0;
            Card gol = g.NewCard("23015");
            gol.Zone = Zone.Play;
            g.Play.Add(gol);
            g.RefreshGrantedTraits();
            rule = LimitRegistry.ForAbility("23015", "action");
            g.ActivateCard(gol);
            Check(gol.TempAtk == 4, "골라이어스 — 첫 사용 공격 +4", gol.TempAtk.ToString());
            Check(g.LimitUsage.Used(rule, gol, g.Active) == 1, "골라이어스 — 게이트에 1회 차감");
            gol.Exhausted = false;   // 준비 효과로 다시 준비됐다고 가정
            g.ActivateCard(gol);
            Check(gol.TempAtk == 4, "골라이어스 — 준비돼도 같은 단계 두 번째는 막힌다", gol.TempAtk.ToString());
            Check(g.LimitUsage.Used(rule, gol, g.Active) == 1, "골라이어스 — 두 번째 차감 없음");
            g.EndOfPlayerPhase();
            Check(g.LimitUsage.CanUse(rule, gol, g.Active), "골라이어스 — 페이즈가 끝나면 다시 사용 가능");

            // ══════════════════════════════════════════ A3. 초고속 vs 퀵실버(동료) — 공유 플래그 분리
            Section("v3.15.17 — 초고속(14001a)/퀵실버 동료(15002): 능력별 한도 분리");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "quicksilver");
            g.Form = Form.Hero;
            g.Size = HeroSize.Normal;
            ui.Chooser = p => 0;
            Card qs = g.NewCard("15002");
            qs.Zone = Zone.Play;
            qs.Exhausted = true;
            g.Play.Add(qs);
            g.RefreshGrantedTraits();
            Card rhino = g.Villain;
            g.Identity.Exhausted = false;
            g.HeroAttackTarget(rhino);
            Check(!g.Identity.Exhausted, "초고속 — 기본 공격 뒤 히어로가 준비된다");
            Check(!g.LimitUsage.CanUse(LimitRegistry.ForAbility("14001a", "super-speed"), g.Identity, g.Active),
                "초고속 — 페이즈 한도 소진");
            g.ActivateCard(qs);
            Check(!qs.Exhausted, "퀵실버 동료 — 히어로 초고속을 썼어도 자기 한도는 따로 남아 있다");
            Check(!g.LimitUsage.CanUse(LimitRegistry.ForAbility("15002", "action"), qs, g.Active),
                "퀵실버 동료 — 자기 페이즈 한도도 소진");
            qs.Exhausted = true;
            g.ActivateCard(qs);
            Check(qs.Exhausted, "퀵실버 동료 — 같은 페이즈 두 번째는 막힌다");

            // ══════════════════════════════════════════ A4. 초인적 민첩 — 성향마다
            Section("v3.15.17 — 초인적 민첩(04031a): 성향마다 라운드 1회");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-woman");
            g.Form = Form.Hero;
            g.TestFreePlay = true;
            ui.Chooser = p => 0;
            int atk0 = g.Identity.TempAtk;
            Card vis = g.TestAddToHand("01068");   // 비전 — 지휘 성향 동료
            g.PlayCard(vis);
            Check(g.Identity.TempAtk == atk0 + 1, "초인적 민첩 — 지휘 카드 1장째 +1", g.Identity.TempAtk.ToString());
            Card ready = g.TestAddToHand("01069"); // 준비하라 — 지휘 성향 이벤트(동료 준비)
            g.PlayCard(ready);
            Check(g.Identity.TempAtk == atk0 + 1, "초인적 민첩 — 같은 성향 두 번째는 추가 보정 없음",
                g.Identity.TempAtk.ToString());
            Card clea = g.TestAddToHand("09013");  // 클레아 — 보호 성향 동료
            g.PlayCard(clea);
            Check(g.Identity.TempAtk == atk0 + 2, "초인적 민첩 — 다른 성향은 따로 +1", g.Identity.TempAtk.ToString());

            // ══════════════════════════════════════════ A5. 주문 무효화 — 취소돼도 소진
            Section("v3.15.17 — 주문 무효화(09030): 취소된 이벤트도 한도에 산다");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "star-lord", 4242);
            g.TestFreePlay = true;
            g.ChangeHeroForm(false);
            ui.Chooser = p => 0;
            Card ally = g.NewCard("17002");
            ally.Zone = Zone.Play;
            g.Play.Add(ally);
            g.RefreshGrantedTraits();
            Card nullify = g.NewCard("09030");
            nullify.Zone = Zone.Play;
            nullify.Host = g.Identity;   // 실제 장착 핸들러(Wave1BAttach_09030)와 같은 상태
            g.Identity.Attachments.Add(nullify);
            Card ev = g.TestAddToHand("17015");
            g.PlayCard(ev);
            Check(ally.TempAtk == 0, "주문 무효화 — 영광의 불꽃 효과가 취소됐다", ally.TempAtk.ToString());
            Check(!g.Identity.Attachments.Any(a => a.Def.Code == "09030"), "주문 무효화 — 무효화 카드도 버려진다");
            rule = LimitRegistry.For("17015", CardTrigger.Event);
            Check(g.LimitUsage.Used(rule, null, g.Active) == 1, "주문 무효화 — 취소됐어도 한도 1회 소진",
                g.LimitUsage.Used(rule, null, g.Active).ToString());
            Card ev2 = g.TestAddToHand("17015");
            Check(g.PlayBlockReason(ev2) != null, "주문 무효화 — 같은 라운드 두 번째는 막힌다");

            // ══════════════════════════════════════════ F6. 정상 관통 공격
            Section("v3.15.17 — 관통: 정상 공격은 강인함을 벗기고 피해를 준다");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "captain-marvel");
            g.Form = Form.Hero;
            ui.Chooser = p => 0;
            g.W64ForcePiercing = true;
            g.AddStatus(g.Villain, Status.Tough, "테스트");
            int hp0 = g.Villain.Damage;
            g.HeroAttackTarget(g.Villain);
            Check(!g.Villain.Tough, "관통 — 정상 공격은 강인함을 벗긴다");
            Check(g.Villain.Damage == hp0 + 2, "관통 — 정상 공격은 피해 2를 준다", g.Villain.Damage.ToString());
            g.W64ForcePiercing = false;

            // ══════════════════════════════════════════ F7. 방어구 흡수 — 최종 피해 0이면 강인함 유지
            Section("v3.15.17 — 관통 + 방어구 흡수: 최종 피해 0이면 강인함이 남는다");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "captain-marvel");
            g.Form = Form.Hero;
            ui.Chooser = p => 0;
            g.W64ForcePiercing = true;
            g.AttachToVillain(g.NewCard("01098"));   // 강화 라이노 슈트 — 피해를 대신 받는다
            g.AddStatus(g.Villain, Status.Tough, "테스트");
            Card suit = g.Villain.Attachments.First(a => a.Def.Code == "01098");
            g.HeroAttackTarget(g.Villain);
            Check(g.Villain.Tough, "관통 + 슈트 — 최종 피해 0이면 강인함이 남는다");
            Check(g.Villain.Damage == 0, "관통 + 슈트 — 빌런은 피해를 입지 않는다", g.Villain.Damage.ToString());
            Check(suit.Damage == 2, "관통 + 슈트 — 슈트가 피해 2를 흡수했다", suit.Damage.ToString());
            g.W64ForcePiercing = false;

            // ══════════════════════════════════════════ F8. 공격력 0인 관통 공격
            Section("v3.15.17 — 관통: 공격력 0이면 강인함이 남는다");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.Form = Form.Hero;
            ui.Chooser = p => 0;
            g.W64ForcePiercing = true;
            g.AddStatus(g.Villain, Status.Tough, "테스트");
            g.Identity.TempAtk = -2;   // 스파이더맨 공격력 2 → 0
            g.HeroAttackTarget(g.Villain);
            Check(g.Villain.Tough, "관통 0피해 — 강인함이 남는다");
            Check(g.Villain.Damage == 0, "관통 0피해 — 피해 없음", g.Villain.Damage.ToString());
            g.W64ForcePiercing = false;

            // ══════════════════════════════════════════ F9. 꿰뚫는 일격(04044) — JSON 관통 공격
            Section("v3.15.17 — 꿰뚫는 일격(04044): 관통 + 방어구 흡수 시 강인함 유지");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.Form = Form.Hero;
            g.TestFreePlay = true;
            ui.Chooser = p => 0;
            g.AddStatus(g.Villain, Status.Tough, "테스트");
            Card pierce = g.TestAddToHand("04044");
            g.PlayCard(pierce);
            Check(!g.Villain.Tough, "꿰뚫는 일격 — 정상 공격은 강인함을 벗긴다");
            Check(g.Villain.Damage == 3, "꿰뚫는 일격 — 피해 3", g.Villain.Damage.ToString());
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.Form = Form.Hero;
            g.TestFreePlay = true;
            ui.Chooser = p => 0;
            g.AttachToVillain(g.NewCard("01098"));
            g.AddStatus(g.Villain, Status.Tough, "테스트");
            Card suit2 = g.Villain.Attachments.First(a => a.Def.Code == "01098");
            Card pierce2 = g.TestAddToHand("04044");
            g.PlayCard(pierce2);
            Check(g.Villain.Tough, "꿰뚫는 일격 + 슈트 — 최종 피해 0이면 강인함이 남는다");
            Check(g.Villain.Damage == 0, "꿰뚫는 일격 + 슈트 — 빌런은 피해를 입지 않는다", g.Villain.Damage.ToString());
            Check(suit2.Damage == 3, "꿰뚫는 일격 + 슈트 — 슈트가 피해 3을 흡수했다", suit2.Damage.ToString());
        }
    }
}
