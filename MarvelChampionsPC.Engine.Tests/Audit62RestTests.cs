using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// 전수조사 구간62 나머지(E3~E9·E16~E20·P1~P6·P8·A2) 검수·수정 (2026-12-26).
    /// 보고서 전제를 믿지 않고 textEn·RRG v1.8·현재 코드에 대조한 결과만 고정한다.
    /// P1(연쇄 번개 카운터)은 피해 선택지마다 1개, P2(조립 갑옷)는 강인함이
    /// 피해 순서 2단계라 현행이 맞음을 확인하는 테스트를 포함한다.
    /// 부하 빌런 순서: 0 해머헤드 · 1 불스아이 · 2 일렉트로 · 3 퍼플맨 · 4 타이포이드 메리.
    /// </summary>
    public static partial class Program
    {
        private static Card PutPlay62(Game g, PlayerState p, string code)
        {
            Card c = g.NewCard(code);
            c.Zone = Zone.Play;
            c.Owner = p;
            c.MaxHp = c.Def.Hp;
            p.Play.Add(c);
            return c;
        }

        private static Card Attach62(Game g, Card host, string code, PlayerState owner)
        {
            Card c = g.NewCard(code);
            c.Zone = Zone.Play;
            c.Owner = owner;
            c.Host = host;
            host.Attachments.Add(c);
            return c;
        }

        private static Card Minion62(Game g, string code, int hp = 0)
        {
            Card m = g.NewCard(code);
            m.Zone = Zone.Play;
            m.MaxHp = hp > 0 ? hp : m.Def.Hp;
            m.EngagedWith = g.Active;
            g.Minions.Add(m);
            return m;
        }

        private static Card Scheme62(Game g, string code, int threat)
        {
            Card s = g.NewCard(code);
            s.Zone = Zone.Play;
            s.Threat = threat;
            g.SideSchemes.Add(s);
            return s;
        }

        private static void Hand62(Game g, params string[] codes)
        {
            g.Hand.Clear();
            foreach (string code in codes)
            {
                Card c = g.NewCard(code);
                c.Zone = Zone.Hand;
                c.Owner = g.Active;
                g.Hand.Add(c);
            }
        }

        private static Game Setup62(StubUi ui, int underling, string scenario = "protection_racket",
            Difficulty diff = Difficulty.Normal, int seed = 62)
        {
            ui.Chooser = p => p.Title == "부하 빌런 선택" ? underling : 0;
            ui.MultiChooser = null;
            ui.PayOverride = null;
            string module = scenario == "the_getaway" ? "drive" : "disasters";
            Game g = NewSetup(ui, scenario, diff, module, "spider-man", seed);
            ui.Chooser = p => 0;
            g.Form = Form.Hero;
            g.RecalcIdentity();
            g.Hand.Clear();
            g.SideSchemes.Clear();
            g.Minions.Clear();
            return g;
        }

        private static void Audit62Rest(StubUi ui)
        {
            Section("전수조사 구간62 나머지 E3~E9·E16~E20·P1~P6·P8·A2 (2026-12-26)");

            // E3 — 신뢰 구축(60113a): 영속이어도 위협을 다 제거하면 격파·뒤집혀
            // 메리 워커에게 장착되고, 정신 토큰 1개가 놓인다.
            {
                Game g = Setup62(ui, 4);
                g.Villain.Attachments.RemoveAll(a => a.Def.Code == "60113b");
                Card scheme = Scheme62(g, "60113a", 2);
                g.RemoveThreat(scheme, 2, "기본 저지", ThreatRemovalSource.HeroThwart);
                Check(!g.SideSchemes.Contains(scheme), "E3 신뢰 구축 위협 0이면 격파됨");
                Check(g.Villain.Attachments.Any(a => a.Def.Code == "60113b"),
                    "E3 뒤집힌 면(60113b)이 메리 워커에게 장착 유지",
                    string.Join(",", g.Villain.Attachments.Select(a => a.Def.Code)));
                Check(g.W112PsycheDamageTokens + g.W112PsycheThreatTokens == 1,
                    "E3 정신 토큰 1개",
                    (g.W112PsycheDamageTokens + g.W112PsycheThreatTokens).ToString());
            }
            // E3 본문 무효 — 격파돼도 토큰 효과가 발동하지 않는다.
            {
                Game g = Setup62(ui, 4);
                Card scheme = Scheme62(g, "60113a", 1);
                g.VivianBlankedCards.Add(scheme);
                g.RemoveThreat(scheme, 1, "기본 저지", ThreatRemovalSource.HeroThwart);
                Check(g.W112PsycheDamageTokens + g.W112PsycheThreatTokens == 0,
                    "E3 본문 무효면 정신 토큰 없음");
            }

            // E4 — 메리 ★부스트(60115): 악당 하수인이 활성화 중이면 발동하지 않고,
            // 메리가 활성화 중이면 발동한다.
            {
                Game g = Setup62(ui, 4);
                g.Villain.Def = CardDatabase.Get("60110a"); // 타이포이드 메리 면
                Card ally = PutPlay62(g, g.Active, "01002");
                ally.MaxHp = 10;
                Card minion = Minion62(g, "60093"); // 악당 하수인
                Card boost = g.NewCard("60115");
                g.BoostActivatingEnemy = minion;
                g.W112Boost(boost, false);
                Check(ally.Damage == 0, "E4 하수인 활성화 중엔 타이포이드 ★부스트 미발동",
                    ally.Damage.ToString());
                g.BoostActivatingEnemy = g.Villain;
                g.W112Boost(boost, false);
                Check(ally.Damage == 3, "E4 메리 활성화 중엔 타이포이드 ★부스트 발동",
                    ally.Damage.ToString());
                g.BoostActivatingEnemy = null;
            }

            // E5 — 조종(60100): 상태 재계산 뒤에도 Influenced 특성이 남는다.
            {
                Game g = Setup62(ui, 3);
                Card ally = PutPlay62(g, g.Active, "01002"); // 블랙 캣
                Attach62(g, ally, "60100", g.Active);
                // 조종으로 하수인이 된 상태(플레이 영역에서 나와 교전).
                g.Active.Play.Remove(ally);
                ally.AsMinion = true;
                ally.EngagedWith = g.Active;
                g.Minions.Add(ally);
                g.RefreshGrantedTraits();
                Check(g.HasTrait(ally, "Influenced"), "E5 조종 장착 동료는 Influenced 유지");
            }

            // E6 — 전기 충전(60079): [energy] 없이 종류 무관 자원 2개로도 낸다.
            {
                Game g = Setup62(ui, 2);
                ui.Chooser = p => p.Title == "전기 충전" ? 1 : 0; // 종류 무관 2개 선택
                Hand62(g, "01089"); // 천재(정신 2개) — 에너지 없음
                bool ok = g.W112SpendEnergyOrTwo("전기 충전", "60079");
                Check(ok, "E6 종류 무관 자원 2개(정신×2)로 결제 성공");
                Check(PaymentRules.Describe("aa").Contains("종류 무관"),
                    "E6 결제 요구 문구에 종류 무관 표시", PaymentRules.Describe("aa"));
                Check(PaymentRules.Describe("w").Contains("만능"),
                    "E6 결제 요구 문구에 만능 표시", PaymentRules.Describe("w"));
            }

            // E7 — 불타는 바퀴(60132): 종류 무관 자원 1개(정신)로 지불한다.
            {
                Game g = Setup62(ui, 0, "the_getaway");
                g.MainScheme.Counters = 1; // 속도 카운터 1개
                Hand62(g, "01089"); // 정신 자원만
                Card treachery = g.NewCard("60132");
                treachery.Zone = Zone.EncounterDeck;
                int handBefore = g.Hand.Count;
                g.ResolveEncounter(treachery);
                Check(g.Hand.Count < handBefore, "E7 정신 자원 1개로 불타는 바퀴 지불",
                    g.Hand.Count.ToString());
            }

            // E8 — 선두(60129a): 저지로 메인 음모 위협이 0이 되면 뒤집힌다.
            {
                Game g = Setup62(ui, 0, "the_getaway");
                Card outFront = g.Villain.Attachments.FirstOrDefault(a => a.Def.Code == "60129a")
                                ?? Attach62(g, g.Villain, "60129a", g.Active);
                g.MainScheme.Threat = 2;
                g.Threat = 2;
                g.RemoveThreat(g.MainScheme, 2, "기본 저지", ThreatRemovalSource.HeroThwart);
                Check(outFront.Def.Code == "60129b", "E8 위협 0이면 선두가 뒤집힘",
                    outFront.Def.Code);
            }

            // E9 — 호위 차량(60130): 속도 2에서는 없고, 속도 3이 되면 강인함.
            {
                Game g = Setup62(ui, 0, "the_getaway");
                Card escort = Minion62(g, "60130");
                g.MainScheme.Counters = 2;
                g.W113GrantEscortToughness();
                Check(!escort.Tough, "E9 속도 2에서는 강인함 없음");
                g.MainScheme.Counters = 3;
                g.W113GrantEscortToughness();
                Check(escort.Tough, "E9 속도 3 도달 시 강인함 부여");
            }

            // E16 — 불안정한 정신(60112): 다른 환경이 공개돼도 밀려나지 않는다.
            {
                Game g = Setup62(ui, 4);
                Check(g.W112Psyche() != null, "E16 셋업에 불안정한 정신 배치");
                Card other = g.NewCard("60152"); // 데일리 뷰글(다른 환경)
                g.PutEnvironment(other);
                Check(g.AllPlay.Any(e => e.Def.Code == "60112"),
                    "E16 다른 환경 공개 후에도 불안정한 정신 유지",
                    string.Join(",", g.AllPlay.Where(e => e.Def.Kind == CardType.Environment)
                        .Select(e => e.Def.Code)));
            }

            // E17 — 빗나가지 않는 욕망(60075) ★부스트: 악당 하수인 공격에도 압살.
            {
                Game g = Setup62(ui, 1);
                Card minion = Minion62(g, "60093"); // 악당
                Card boost = g.NewCard("60075");
                g.BoostActivatingEnemy = minion;
                g.BoostCards.Clear();
                g.BoostCards.Add(boost);
                g.LastBoostKind = BoostKind.Attack;
                bool overkill = g.W112AttackOverkill(minion);
                Check(overkill, "E17 하수인 공격에도 60075 압살 적용");
                g.BoostCards.Clear();
                g.BoostActivatingEnemy = null;
            }

            // E18 — 블러디 메리(60111b) 전문가 시작: 강인함이 남지 않는다.
            // 시작 면이 무작위라 60111b가 나올 때까지 시드를 바꿔 확인한다.
            {
                bool sawBloody = false, bloodyTough = true, sawTyphoid = false, typhoidTough = false;
                for (int seed = 1; seed <= 40 && !(sawBloody && sawTyphoid); seed++)
                {
                    Game g = Setup62(ui, 4, "protection_racket", Difficulty.Expert, seed);
                    if (g.Villain.Def.Code == "60111b") { sawBloody = true; bloodyTough = g.Villain.Tough; }
                    if (g.Villain.Def.Code == "60111a") { sawTyphoid = true; typhoidTough = g.Villain.Tough; }
                }
                Check(sawBloody && !bloodyTough, "E18 블러디 메리(B) 시작 시 강인함 없음");
                Check(sawTyphoid && typhoidTough, "E18 타이포이드 메리(B) 시작 시 강인함 있음");
            }

            // E19 — 위플래시(60081): [[공격]] 이벤트 직접 피해에도 반응한다.
            {
                Game g = Setup62(ui, 2);
                Attach62(g, g.Villain, "60081", g.Active);
                Card charge = g.Villain.Attachments.FirstOrDefault(a => a.Def.Code == "60079")
                              ?? Attach62(g, g.Villain, "60079", g.Active);
                charge.Counters = 2;
                // 조우 덱 맨 위는 부스트 아이콘 1개 카드로 고정한다.
                Card top = g.NewCard("60093");
                top.Zone = Zone.EncounterDeck;
                g.EncounterDeck.Insert(0, top);
                int villainDmg = g.Villain.Damage;
                int heroDmg = g.Identity.Damage;
                Hand62(g, "01005", "01088", "01089"); // 거미줄 날아차기(공격, 비용 3) + 자원
                g.PlayCard(g.Hand[0]);
                Check(g.Villain.Damage > villainDmg, "E19 거미줄 날아차기 피해 적용",
                    g.Villain.Damage.ToString());
                Check(g.Identity.Damage == heroDmg + 1, "E19 위플래시가 공격자에게 피해 1",
                    g.Identity.Damage.ToString());
            }

            // E20 — 마지아 부두목(60093) 부스트 아이콘 1개.
            {
                Game g = Setup62(ui, 0);
                Check(g.NewCard("60093").Def.Boost == 1, "E20 60093 boost == 1",
                    g.NewCard("60093").Def.Boost.ToString());
            }

            // P1 — 연쇄 번개(60083): 피해를 고른 캐릭터마다 카운터 1개 제거.
            {
                Game g = Setup62(ui, 2);
                g.Villain.Attachments.RemoveAll(a => a.Def.Code == "60079");
                Card charge = Attach62(g, g.Villain, "60079", g.Active);
                charge.Counters = 3;
                Card ally = PutPlay62(g, g.Active, "01002");
                ally.MaxHp = 10;
                ui.Chooser = p => p.Title == "연쇄 번개" ? 1 : 0; // 피해 선택
                Card ev = g.NewCard("60083");
                ev.Zone = Zone.EncounterDeck;
                g.ResolveEncounter(ev);
                Check(charge.Counters == 1, "P1 캐릭터 2명 피해 → 카운터 3→1",
                    charge.Counters.ToString());
            }

            // P2/P3 — 조립 갑옷(60117): 강인함이 먼저(피해 순서 2단계),
            // 방지 불가 피해는 강인함을 지나쳐 갑옷이 대신 받는다.
            {
                Game g = Setup62(ui, 4);
                g.Villain.Def = CardDatabase.Get("60111b");
                Card armor = Attach62(g, g.Villain, "60117", g.Active);
                armor.Counters = 2;
                g.Villain.Status |= Status.Tough;
                int amount = g.W112AdjustVillainDamage(g.Villain, 3, unpreventable: false);
                Check(amount == 3 && armor.Counters == 2,
                    "P2 강인함이 있으면 갑옷은 대신 받지 않음(강인함 먼저)",
                    amount + "/" + armor.Counters);
                amount = g.W112AdjustVillainDamage(g.Villain, 3, unpreventable: true);
                Check(amount == 0 && !g.Villain.Attachments.Contains(armor),
                    "P3 방지 불가 피해는 갑옷이 대신 받고 누적 5로 버려짐",
                    amount + "/" + armor.Counters);
            }

            // P4 — 카멜레온(60091): 보정이 반영된 현재 THW 중 가장 높은 값.
            {
                Game g = Setup62(ui, 0);
                int before = g.W112MinionSchBonus(g.NewCard("60091"));
                PutPlay62(g, g.Active, "01065"); // 히어로의 직감: 히어로 THW +1
                int after = g.W112MinionSchBonus(g.NewCard("60091"));
                Check(after == before + 1, "P4 카멜레온 X는 보정 포함 THW",
                    before + "->" + after);
            }

            // P5 — 스케이터 펑크(60104): 격파한 플레이어에게 피해 3.
            {
                Game g = Setup62(ui, 3);
                Card punk = Minion62(g, "60104", 1);
                int heroDmg = g.Identity.Damage;
                g.DealDamage(punk, 5, false, "기본 공격");
                Check(g.Identity.Damage == heroDmg + 3, "P5 격파한 플레이어가 피해 3",
                    g.Identity.Damage.ToString());
            }

            // P6 — 전기 충전(60079): 낼 자원이 없으면 클릭 차단 이유가 나온다.
            {
                Game g = Setup62(ui, 2);
                Card charge = g.Villain.Attachments.FirstOrDefault(a => a.Def.Code == "60079")
                              ?? Attach62(g, g.Villain, "60079", g.Active);
                charge.Counters = 2;
                g.Hand.Clear();
                string reason = g.AbilityBlockReason(charge);
                Check(!string.IsNullOrEmpty(reason), "P6 자원 없으면 전기 충전 차단 안내",
                    reason ?? "(null)");
                Hand62(g, "01089");
                Check(g.AbilityBlockReason(charge) == null,
                    "P6 종류 무관 자원 2개 있으면 차단 안 함");
            }

            // P8 — 에너지 개틀링건(60089) 재공격은 새 공격이라 부스트를 새로 받는다.
            {
                Game g = Setup62(ui, 0);
                Attach62(g, g.Villain, "60089", g.Active);
                Card ally = PutPlay62(g, g.Active, "01002");
                ally.MaxHp = 20;
                g.EncounterDeck.Clear();
                for (int i = 0; i < 6; i++)
                {
                    Card b = g.NewCard("60093"); // 부스트 1
                    b.Zone = Zone.EncounterDeck;
                    g.EncounterDeck.Add(b);
                }
                int boostsBefore = ui.Boosts.Count;
                g.W112LastAttackedCharacter = ally;
                g.W112AfterVillainAttack();
                Check(ui.Boosts.Count >= boostsBefore + 1,
                    "P8 재공격 부스트 카드 공개",
                    ui.Boosts.Count.ToString());
            }

            // A2 — 전력 고갈(60080): 카드 효과로 준비되는 장착 업그레이드도 막힌다.
            {
                Game g = Setup62(ui, 2);
                Card drained = Attach62(g, g.Identity, "60080", g.Active);
                drained.Counters = 2;
                Card upgrade = Attach62(g, g.Identity, "01008", g.Active); // 웹슈터
                upgrade.Exhausted = true;
                ui.Chooser = p => p.Title == "전력 고갈" ? 1 : 0; // 종류 무관 2개 선택
                g.Hand.Clear();
                bool ready = g.TryReady(upgrade, "테스트 효과");
                Check(!ready && upgrade.Exhausted,
                    "A2 자원 없으면 카드 효과 준비도 전력 고갈에 막힘");
                Hand62(g, "01089"); // 정신 2개 = 종류 무관 2개
                ready = g.TryReady(upgrade, "테스트 효과");
                Check(ready && !upgrade.Exhausted,
                    "A2 종류 무관 자원 2개 내면 준비됨");
                Check(drained.Counters == 1, "A2 배출 카운터 1개 제거",
                    drained.Counters.ToString());
            }

            ui.Chooser = p => 0;
            ui.PayOverride = null;
        }
    }
}
