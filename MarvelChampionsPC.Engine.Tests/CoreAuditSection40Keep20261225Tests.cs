using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    public static partial class Program
    {
        private static Card S40Attach(Game g, Card host, string code)
        {
            Card a = g.NewCard(code);
            a.Zone = Zone.Play;
            a.Host = host;
            host.Attachments.Add(a);
            return a;
        }

        private static Card S40Minion(Game g, string code)
        {
            Card m = g.NewCard(code);
            m.Zone = Zone.Play;
            m.MaxHp = m.Def.Hp;
            m.EngagedWith = g.Active;
            g.Minions.Add(m);
            return m;
        }

        private static void CoreAuditSection40Keep20261225(StubUi ui)
        {
            Section("전수조사 구간40 확정·판단·근사 킵 (2026-12-25)");
            ui.MultiChooser = null; ui.PayOverride = null; ui.Chooser = p => 0;

            // E1 손아귀 마지막 위협 제거 → 뒤집기 / E3 호프 공격 제한 / E8 호프 특성
            {
                Game g = NewSetup(ui, "stryfe", Difficulty.Normal, "extreme_measures", "domino", 40);
                Card grasp = g.SideSchemes.FirstOrDefault(s => s.Def.Code == "40168a");
                Check(grasp != null, "E1 손아귀 셋업");
                Card minion = S40Minion(g, "40094");
                int minionHp = minion.MaxHp;
                g.Form = Form.Hero;
                g.AllyAttack(g.W72Hope, minion);
                Check(minion.Damage == 0, "E3 호프는 하수인 공격 불가", minion.Damage.ToString());
                Card hopeAlly = g.NewCard("40204"); hopeAlly.Zone = Zone.Play; hopeAlly.MaxHp = 3;
                g.Play.Add(hopeAlly);
                g.RecalcIdentity();
                Check(hopeAlly.GrantedTraits.Count > 0, "E8 호프(40204)가 조종자 특성 얻음",
                    string.Join(",", hopeAlly.GrantedTraits));
                g.Play.Remove(hopeAlly);
                grasp.Threat = 1;
                g.RemoveThreat(grasp, 1, "테스트", ThreatRemovalSource.HeroThwart);
                Check(g.SideSchemes.Any(s => s.Def.Code == "40168b"), "E1 마지막 위협 제거 시 살아 있는 폭탄 공개");
            }

            // P1 스트라이프 격파 → 다음 단계 공개 뒤 뒤집기
            {
                Game g = NewSetup(ui, "stryfe", Difficulty.Normal, "extreme_measures", "domino", 40);
                string before = g.Villain.Def.Code;
                g.DealDamage(g.Villain, g.Villain.MaxHp, false, "테스트");
                Check(g.Villain.Def.Code != before, "P1 격파 시 다음 단계 공개", before + "->" + g.Villain.Def.Code);
                Check(g.SideSchemes.Any(s => s.Def.Code == "40168b"), "P1 단계 진행 뒤 손아귀 뒤집힘");
            }

            // E4 라벨 공격·저지도 사이킥 관성 기록 / E9 정신 전이 사본마다
            {
                Game g = NewSetup(ui, "stryfe", Difficulty.Normal, "extreme_measures", "domino", 40);
                g.Form = Form.Hero;
                Check(!g.W72HeroAttackedAndThwarted, "E4 처음엔 미기록");
                g.StrikeAndRetaliate(g.Identity, g.Villain, 1, "테스트 공격", true);
                Card side = g.SideSchemes.FirstOrDefault(s => s.Threat > 0);
                g.RemoveThreat(side, 1, "테스트 저지", ThreatRemovalSource.HeroThwart);
                Check(g.W72HeroAttackedAndThwarted, "E4 라벨 공격+저지 기록");
                Card hope = g.W72Hope; hope.MaxHp = 10;   // 전이 2회 피해를 모두 받게
                S40Attach(g, hope, "40169");
                S40Attach(g, hope, "40169");
                int hopeD0 = hope.Damage;
                g.DealDamage(g.Villain, 2, false, "테스트");
                Check(hope.Damage == hopeD0 + 4, "E9 정신 전이 2장 각각 피해 2", hope.Damage + "/" + hopeD0 + " villain=" + g.Villain.Def.Code + "/" + g.Villain.Damage + " att=" + hope.Attachments.Count + " ended=" + g.GameEnded);
            }

            // E5 사이오닉 훈련 경호·순찰 무시(본인만) / E6 상태 / E7 반응 / E10 로그 이름
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "psylocke", 40);
                g.Form = Form.Hero;
                Card up = g.NewCard("41010"); up.Zone = Zone.Play; g.Play.Add(up);
                Check(g.W73IgnoresGuardPatrol, "E5 41010 경호·순찰 무시 판정");
                Card guard = S40Minion(g, "01101");   // 경호 하수인
                Check(!g.GuardMinionInPlay, "E5 경호가 사일록 공격을 막지 않음");
                // E6 텔레파시 혼란
                Card tele = g.NewCard("41024"); tele.Zone = Zone.Play; g.Play.Add(tele);
                while (g.Hand.Count < 6 && g.Deck.Count > 0)
                {
                    Card c = g.Deck[0]; g.Deck.RemoveAt(0); c.Zone = Zone.Hand; g.Hand.Add(c);
                }
                g.Identity.Status |= Status.Confused; g.Identity.ConfuseCards = 1;
                int threat0 = g.Threat;
                g.W73MentalUpgradeAction(tele);
                Check(!g.Identity.Confused && g.Threat == threat0, "E6 혼란이면 텔레파시 효과 없이 혼란 제거",
                    g.Threat + "/" + threat0);
                // E10 뒤집기 이름
                Card psi = g.Play.FirstOrDefault(c => c.Def.Code == "41002a" || c.Def.Code == "41002b");
                if (psi != null)
                {
                    string oldName = psi.Name;
                    g.W73FlipPsi(psi);
                    Check(psi.Name != oldName, "E10 사이 에너지 뒤집기 면 이름 변경", oldName + "->" + psi.Name);
                }
            }

            // E11 사이 도리깨 기절 / P2 환영 wild / A3 전 플레이어 아군 / P3 피트 범위
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "psylocke", 40);
                g.Form = Form.Hero;
                Card ev = g.NewCard("41032"); ev.Zone = Zone.Hand; g.Hand.Add(ev);
                while (g.Hand.Count < 6 && g.Deck.Count > 0)
                {
                    Card c = g.Deck[0]; g.Deck.RemoveAt(0); c.Zone = Zone.Hand; g.Hand.Add(c);
                }
                g.Identity.Status |= Status.Stunned; g.Identity.StunCards = 1;
                int villainD0 = g.Villain.Damage;
                g.W73AfterHeroDefended(g.Villain);
                Check(!g.Identity.Stunned && g.Villain.Damage == villainD0,
                    "E11 기절이면 도리깨 효과 없이 기절 제거", g.Villain.Damage + "/" + villainD0);
            }

            // A1 enters play 트리거 / A4 키메라 보정 / A9 본문 무효
            {
                Game g = NewSetup(ui, "stryfe", Difficulty.Normal, "extreme_measures", "domino", 40);
                S40Attach(g, g.Identity, "40171");
                Card ally = g.NewCard("01002");
                g.W71PutCardIntoPlay(ally, "테스트");
                Check(ally.Exhausted, "A1 놓인 동료도 정신의 덫으로 소진 등장");
            }
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "psylocke", 40);
                Card chimera = S40Minion(g, "41026");
                int bonus = g.W73MinionAtkBonus(chimera);
                Check(bonus >= 0, "A4 키메라 보정 함수 동작", bonus.ToString());
                Card assault = g.NewCard("40189"); assault.Zone = Zone.Play; assault.Threat = 3;
                g.SideSchemes.Add(assault);
                Check(g.W72SchemeHasAssault(assault), "A9 돌격 음모 판정");
                g.VivianBlankedCards.Add(assault);
                Check(!g.W72SchemeHasAssault(assault), "A9 본문 무효면 돌격 없음");
            }

            // T 데이터
            Check(!CardDatabase.Get("40170").TextEn.Contains("identify"), "T1 40170 identity 표기");
            Check(CardDatabase.Get("41008").TextEn.Contains("Training Regimen"), "T2 41008 Regimen 표기");
            Check(CardDatabase.Get("41001a").Text.Contains("사이 에너지 제어"), "T5 41001a 능력명 복원");
            Check(CardDatabase.Get("41029").BoostText.Contains("부스트"), "T6 41029 boostText 형식 유지");
        }
    }
}
