using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// Wave 9 — 윈터 솔저 영웅 팩(코드 54) + 화이트아웃 모듈러.
    /// 실행은 사용자 몫(빌드/테스트 미실행 규칙). Program.cs 등록은 중앙 병합 담당.
    /// 데이터 38면 · 프리콘 40장 · 사이버네틱 팔 · 윈터 아머 · 부국장 · 하이드라 암살조 ·
    /// 얼음에 갇히다 · 화이트아웃 부스트 · 닉 퓨리 시니어 라운드 종료 · 할인 · 밤비노 제한.
    /// </summary>
    public static partial class Program
    {
        private static void V31615Wave98(StubUi ui)
        {
            Section("Wave 9 — 윈터 솔저 영웅 팩 (코드 54)");

            string[] must =
            {
                "54001a", "54001b", "54002", "54003", "54004", "54005", "54006", "54007",
                "54008", "54009", "54010", "54011", "54012", "54013", "54014", "54015",
                "54016", "54017", "54018", "54019", "54020", "54021", "54022", "54023",
                "54024", "54025", "54026", "54027", "54028", "54029", "54030", "54031",
                "54032", "54033", "54034", "54035", "54036", "54037",
            };
            int missing = must.Count(c => !CardDatabase.All.ContainsKey(c));
            Check(missing == 0, "윈터 솔저 카드 38면 등록", "없는 코드 " + missing);

            Check(CardDatabase.Get("54001a").Atk == 2 && CardDatabase.Get("54001a").Thw == 2 &&
                  CardDatabase.Get("54001a").Def == 2 && CardDatabase.Get("54001a").Hp == 11 &&
                  CardDatabase.Get("54001a").Hand == 5,
                "윈터 솔저 히어로 2/2/2 · HP 11 · 손패 5");
            Check(CardDatabase.Get("54001b").Hand == 6 && CardDatabase.Get("54001b").Rec == 3 &&
                  CardDatabase.Get("54001b").Hp == 11,
                "버키 반스 손패 6 · 회복 3 · HP 11");
            Check(CardDatabase.Get("54034").Hp == 16 && CardDatabase.Get("54034").VictoryValue == 1,
                "블리자드 HP 16 · 승리 1");
            Check(CardDatabase.Get("54036").Hazard == 1 && CardDatabase.Get("54036").BaseThreat == 3,
                "미끄러운 지면 위험 1 · 시작 위협 인당 3");
            Check(CardDatabase.Get("54037").Boost == 1, "화이트아웃 부스트 1 · ★부스트 핸들러");
            Check(CardDatabase.Get("54011").Restricted, "윈터 라이플 제한");
            Check(CardDatabase.Get("54028").Quickstrike && CardDatabase.Get("54031").Guard,
                "크로스본즈 신속 · 하이드라 용병 경호");

            Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "winter-soldier");
            ui.Chooser = p => 0;
            Check(g.Deck.Count + g.Hand.Count == 40, "프리콘 덱 40장",
                (g.Deck.Count + g.Hand.Count).ToString());

            g.Form = Form.Hero;
            g.RecalcIdentity();

            // 사이버네틱 팔 — 자원 사용 시 보너스 플래그, 첫 피해 +1 뒤 해제
            Card arm = g.NewCard("54002");
            arm.Zone = Zone.Play;
            g.Play.Add(arm);
            g.W98ResourceUsed(arm, "w98arm");
            Check(arm.Exhausted && g.W98ArmBonusPending, "사이버네틱 팔: 소진 + 보너스 대기");
            Check(g.W98ArmDamageBonus(g.Villain, 7, "금속 펀치") == 1, "사이버네틱 팔: 첫 피해 +1");
            Check(!g.W98ArmBonusPending && g.W98ArmDamageBonus(g.Villain, 7, "금속 펀치") == 0,
                "사이버네틱 팔: 보너스 1회만");

            // 윈터 아머 — 체력 +3 · 침착
            int hpBefore = g.Identity.MaxHp;
            Card armor = g.NewCard("54009");
            armor.Zone = Zone.Play;
            g.Play.Add(armor);
            g.RecalcIdentity();
            Check(g.Identity.MaxHp == hpBefore + 3, "윈터 아머: 체력 +3", g.Identity.MaxHp.ToString());
            Check(g.W98IsSteady(g.Identity), "윈터 아머: 침착 판정");

            // 벽 위의 사나이 할인 — 다음 카드 비용 감소
            g.W98SetDiscount(g.Active, 2);
            int cost = g.ComputeCost(CardDatabase.Get("54005"));
            Check(cost == 1, "벽 위의 사나이: 금속 펀치 비용 3→1", cost.ToString());

            // 밤비노 제한 — 아이덴티티 장착 시에만 제한으로 센다
            Card bambino = g.NewCard("54018");
            bambino.Zone = Zone.Play;
            bambino.Host = g.Identity;
            g.Identity.Attachments.Add(bambino);
            Check(g.RestrictedCardsInPlay().Contains(bambino), "밤비노: 아이덴티티 장착 시 제한");
            g.Identity.Attachments.Remove(bambino);
            bambino.Host = null;
            Check(!g.RestrictedCardsInPlay().Contains(bambino), "밤비노: 미장착이면 제한 아님");

            // 부국장 — 동료 체력 +1 · [[S.H.I.E.L.D.]] 부여
            Card ally = g.NewCard("54012");
            ally.Zone = Zone.Play;
            g.Play.Add(ally);
            Card deputy = g.NewCard("54033");
            deputy.Zone = Zone.Play;
            deputy.Host = ally;
            ally.Attachments.Add(deputy);
            g.RefreshGrantedTraits();
            Check(g.HasTrait(ally, "S.H.I.E.L.D."), "부국장: [[S.H.I.E.L.D.]] 특성 부여");
            Check(ally.MaxHp == ally.Def.Hp + 1, "부국장: 동료 체력 +1",
                ally.MaxHp.ToString());

            // 하이드라 암살조 — [[하이드라]] 하수인 공격 +1 · 체력 +2
            Card merc = g.NewCard("54031");
            merc.Zone = Zone.Play;
            g.Minions.Add(merc);
            Card hitSquad = g.NewCard("54029");
            hitSquad.Zone = Zone.Play;
            g.SideSchemes.Add(hitSquad);
            Check(g.W98MinionAtkBonus(merc) == 1, "하이드라 암살조: 하이드라 하수인 공격 +1");
            g.W5FRefreshEnemyHp();
            Check(merc.MaxHp == merc.Def.Hp + 2, "하이드라 암살조: 하이드라 하수인 체력 +2",
                merc.MaxHp.ToString());
            g.SideSchemes.Remove(hitSquad);
            g.W5FRefreshEnemyHp();
            Check(merc.MaxHp == merc.Def.Hp, "하이드라 암살조 격파 뒤 체력 보정 해제",
                merc.MaxHp.ToString());
            g.Minions.Remove(merc);

            // 얼음에 갇히다 — 적 공격 차단 · 클릭 공격 누적/초과 이동
            Card ice = g.NewCard("54035");
            ice.Zone = Zone.Play;
            ice.Host = g.Identity;
            g.Identity.Attachments.Add(ice);
            Check(g.W98EncasedBlocksAttack(g.Identity, g.Villain),
                "얼음에 갇히다: 다른 적 공격 차단");
            // 구간53 A1 — 원문이 기본 공격으로 한정하지 않아 공격 이벤트로도
            // 얼음을 하수인처럼 대상으로 삼을 수 있다. 플레이 차단은 풀고
            // 대상 선택을 얼음으로 한정한다(구간53 묶음2 테스트에서 검증).
            Check(g.W98PlayBlock(g.NewCard("54005")) == null,
                "얼음에 갇히다: [[공격]] 이벤트 플레이 허용(대상은 얼음 한정)");
            int idDamage = g.Identity.Damage;
            g.Identity.Exhausted = false;
            g.W98AttackEncasedInIce(ice);   // 히어로 공격력 2
            Check(ice.Damage == 2 && g.Identity.Attachments.Contains(ice),
                "얼음에 갇히다: 피해 2 누적, 아직 유지", ice.Damage.ToString());
            g.Identity.Exhausted = false;
            g.W98AttackEncasedInIce(ice);   // 누적 4 → 초과 1 이동 + 버림
            Check(!g.Identity.Attachments.Contains(ice), "얼음에 갇히다: 피해 3 이상이면 버림");
            Check(g.Identity.Damage == idDamage + 1, "얼음에 갇히다: 초과 피해 1 장착 캐릭터로 이동",
                g.Identity.Damage.ToString());

            // 화이트아웃 ★부스트 — 기절, 이미 기절이면 피해 1
            // 윈터 아머(침착)가 남아 있으면 기절 카드 1장만 쌓여 기절 상태가 되지 않으므로 먼저 치운다.
            g.Play.RemoveAll(c => c.Def != null && c.Def.Code == "54009");
            g.Identity.Status &= ~Status.Stunned;
            g.Identity.StunCards = 0;
            g.W98WhiteoutBoost();
            Check(g.Identity.Stunned, "화이트아웃 부스트: 기절");
            int dmgBefore = g.Identity.Damage;
            g.W98WhiteoutBoost();
            Check(g.Identity.Damage == dmgBefore + 1, "화이트아웃 부스트: 이미 기절이면 피해 1");

            // 닉 퓨리 시니어 — 라운드 종료 시 버림
            Card nick = g.NewCard("54021");
            nick.Zone = Zone.Play;
            g.Play.Add(nick);
            g.W98EndOfRound();
            Check(!g.Play.Contains(nick), "닉 퓨리 시니어(54021): 라운드 종료 시 버림");
        }
    }
}
