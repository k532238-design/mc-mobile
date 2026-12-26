using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// 전수조사 구간61 — 데어데블·에코·불스아이 중 E1~E7·P1·P4~P7 (2026-12-26).
    /// 보고서 전제를 믿지 않고 textEn·RRG v1.8에 대조한 결과만 고정한다.
    /// P5(60068a 강인함 순서)는 RRG 피해 순서 2단계 강인함 → 3단계 would-take
    /// 능력이라 현행(강인함 먼저)이 맞음을 확인하는 테스트다.
    /// </summary>
    public static partial class Program
    {
        private static Card PutPlay61(Game g, PlayerState p, string code)
        {
            Card c = g.NewCard(code);
            c.Zone = Zone.Play;
            c.Owner = p;
            c.MaxHp = c.Def.Hp;
            p.Play.Add(c);
            return c;
        }

        private static Card Attach61(Game g, Card host, string code, PlayerState owner)
        {
            Card c = g.NewCard(code);
            c.Zone = Zone.Play;
            c.Owner = owner;
            c.Host = host;
            host.Attachments.Add(c);
            return c;
        }

        private static Card Minion61(Game g, string code, int hp = 0)
        {
            Card m = g.NewCard(code);
            m.Zone = Zone.Play;
            m.MaxHp = hp > 0 ? hp : m.Def.Hp;
            m.EngagedWith = g.Active;
            g.Minions.Add(m);
            return m;
        }

        private static Card Scheme61(Game g, string code, int threat)
        {
            Card s = g.NewCard(code);
            s.Zone = Zone.Play;
            s.Threat = threat;
            g.SideSchemes.Add(s);
            return s;
        }

        private static Game Daredevil61(StubUi ui)
        {
            Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "daredevil", 61);
            g.Form = Form.Hero;
            g.RecalcIdentity();
            g.Hand.Clear();
            g.SideSchemes.Clear();
            g.Minions.Clear();
            ui.Chooser = p => 0;
            return g;
        }

        private static void CoreAuditSection61_20261226(StubUi ui)
        {
            Section("전수조사 구간61 E1~E7·P1·P4~P7 (2026-12-26)");
            ui.MultiChooser = null; ui.PayOverride = null;

            // E1 — 뛰어난 미각(60006): 장착 음모 저지 뒤 버려 위협 2 추가 제거.
            {
                Game g = Daredevil61(ui);
                Card scheme = Scheme61(g, "60034", 6);
                Card taste = Attach61(g, scheme, "60006", g.Active);
                g.RemoveThreat(scheme, 1, "기본 저지", ThreatRemovalSource.HeroThwart);
                Check(scheme.Threat == 3, "E1 저지 1 + 뛰어난 미각 2 = 위협 6→3",
                    scheme.Threat.ToString());
                Check(!scheme.Attachments.Contains(taste) &&
                      g.W111SenseDeck(g.Active).Contains(taste),
                    "E1 뛰어난 미각은 감각 덱 맨 아래로");
            }
            // E1 — 저지가 아닌 직접 제거·본문 무효면 반응 없음.
            {
                Game g = Daredevil61(ui);
                Card scheme = Scheme61(g, "60034", 6);
                Card taste = Attach61(g, scheme, "60006", g.Active);
                g.RemoveThreat(scheme, 1, "직접 제거", ThreatRemovalSource.Direct);
                Check(scheme.Threat == 5 && scheme.Attachments.Contains(taste),
                    "E1 직접 제거에는 뛰어난 미각 미발동");
                g.VivianBlankedCards.Add(taste);
                g.RemoveThreat(scheme, 1, "기본 저지", ThreatRemovalSource.HeroThwart);
                Check(scheme.Threat == 4 && scheme.Attachments.Contains(taste),
                    "E1 본문 무효 뛰어난 미각 미발동");
            }

            // E2 — 빌런 격파 시 예민한 촉각(60002) 난입.
            {
                Game g = Daredevil61(ui);
                Card sense = Attach61(g, g.Villain, "60002", g.Active);
                g.Identity.Exhausted = true;
                g.Villain.Damage = g.Villain.MaxHp - 1;
                g.DealDamage(g.Villain, 1, false, "구간61 테스트", true);
                Check(!g.Identity.Exhausted, "E2 빌런 격파 뒤 예민한 촉각으로 아이덴티티 준비");
                Check(g.W111SenseDeck(g.Active).Contains(sense) &&
                      !g.Villain.Attachments.Contains(sense),
                    "E2 감각 업그레이드가 새 빌런 단계로 이월되지 않음");
            }
            // E2 — 메인 음모 마지막 위협 제거 시 강화한 후각(60003) 난입.
            {
                Game g = Daredevil61(ui);
                g.Threat = 1;
                Card sense = Attach61(g, g.MainScheme, "60003", g.Active);
                g.RemoveThreat(g.MainScheme, 1, "기본 저지", ThreatRemovalSource.HeroThwart);
                Check(g.Threat == 0 && g.W111SenseDeck(g.Active).Contains(sense),
                    "E2 메인 음모 마지막 위협 제거 뒤 강화한 후각 버림");
                Check(g.W111CostDelta(CardDatabase.Get("60008")) == -2,
                    "E2 강화한 후각 다음 카드 비용 -2",
                    g.W111CostDelta(CardDatabase.Get("60008")).ToString());
            }
            // E2 — 부가 음모 마지막 위협: 난입(60002)이 반응(60006)보다 먼저, 중복 제시 없음.
            {
                Game g = Daredevil61(ui);
                Card scheme = Scheme61(g, "60034", 1);
                Attach61(g, scheme, "60002", g.Active);
                Attach61(g, scheme, "60006", g.Active);
                g.Identity.Exhausted = true;
                var titles = new List<string>();
                ui.Chooser = p => { titles.Add(p.Title); return 0; };
                g.RemoveThreat(scheme, 1, "기본 저지", ThreatRemovalSource.HeroThwart);
                int senseAsks = titles.Count(t => t == "예민한 촉각");
                int tasteAsks = titles.Count(t => t == "뛰어난 미각");
                Check(senseAsks == 1 && tasteAsks == 1 &&
                      titles.IndexOf("예민한 촉각") < titles.IndexOf("뛰어난 미각"),
                    "E2 마지막 위협 난입 1회 → 반응 1회 순서",
                    string.Join(",", titles));
                Check(!g.Identity.Exhausted && !g.SideSchemes.Contains(scheme),
                    "E2 부가 음모 격파·아이덴티티 준비");
            }

            // E3 — 레이더 센스(60005): 공격 이벤트(60008) 뒤에도 반응.
            {
                Game g = Daredevil61(ui);
                Card minion = Minion61(g, "01103", 20);
                Card radar = Attach61(g, minion, "60005", g.Active);
                ui.Chooser = p =>
                {
                    int i = p.Options.FindIndex(o => (o.Label ?? "").Contains("쇼커"));
                    return i >= 0 ? i : 0;
                };
                g.W111ResolveEvent(g.NewCard("60008"), null);
                // 반대 신문 3+장착 1=4, 레이더 센스 +3 = 7
                Check(minion.Damage == 7, "E3 반대 신문 뒤 레이더 센스 피해 3 추가",
                    minion.Damage.ToString());
                Check(g.W111SenseDeck(g.Active).Contains(radar),
                    "E3 레이더 센스 감각 덱으로");
            }
            // E3 — 난장판(60011)도 공격 경로, 동료 공격은 "당신이 공격"이 아니다.
            {
                Game g = Daredevil61(ui);
                Card minion = Minion61(g, "01103", 20);
                Attach61(g, minion, "60005", g.Active);
                g.W111ResolveEvent(g.NewCard("60011"), null);
                Check(minion.Damage == 5, "E3 난장판 2 + 레이더 센스 3 = 5",
                    minion.Damage.ToString());
            }
            {
                Game g = Daredevil61(ui);
                Card minion = Minion61(g, "01103", 20);
                Card radar = Attach61(g, minion, "60005", g.Active);
                Card ally = PutPlay61(g, g.Active, "60007");
                g.StrikeAndRetaliate(ally, minion, 2, "동료 기본 공격", false);
                Check(minion.Damage == 2 && minion.Attachments.Contains(radar),
                    "E3 동료 공격에는 레이더 센스 미발동");
            }

            // E4 — 주목 끌기(60049): 혼란이면 취소+혼란 제거, 아니면 위협 3 제거.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "echo", 61);
                g.Form = Form.Hero; g.RecalcIdentity();
                g.Hand.Clear(); g.SideSchemes.Clear(); g.Minions.Clear();
                Card scheme = Scheme61(g, "60034", 6);
                Card ev = g.NewCard("60049"); ev.Zone = Zone.Hand; g.Hand.Add(ev);
                for (int i = 0; i < 2; i++)
                {
                    Card res = g.NewCard("01088"); res.Zone = Zone.Hand; g.Hand.Add(res);
                }
                g.Identity.Status |= Status.Confused;
                ui.Chooser = p => 0;
                g.W111OfferEnemyAttackInterrupts(g.Villain, g.Active);
                // 해결 뒤 보고 배운다로 에코 아래에 끼워질 수 있어 손패 이탈로 본다.
                Check(scheme.Threat == 6 && !g.Identity.Confused && !g.Hand.Contains(ev),
                    "E4 혼란 중 주목 끌기 취소·혼란만 제거·비용 지불",
                    $"threat {scheme.Threat} confused {g.Identity.Confused} inHand {g.Hand.Contains(ev)}");
            }
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "echo", 61);
                g.Form = Form.Hero; g.RecalcIdentity();
                g.Hand.Clear(); g.SideSchemes.Clear(); g.Minions.Clear();
                Card scheme = Scheme61(g, "60034", 6);
                Card ev = g.NewCard("60049"); ev.Zone = Zone.Hand; g.Hand.Add(ev);
                for (int i = 0; i < 2; i++)
                {
                    Card res = g.NewCard("01088"); res.Zone = Zone.Hand; g.Hand.Add(res);
                }
                ui.Chooser = p => 0;
                g.W111OfferEnemyAttackInterrupts(g.Villain, g.Active);
                Check(scheme.Threat == 3, "E4 혼란이 아니면 주목 끌기 위협 3 제거",
                    scheme.Threat.ToString());
            }

            // E5 — 최선의 공격은...(60052): ATK/THW 보정 무시, DEF 보정은 반영.
            {
                Game g = Daredevil61(ui);
                PutPlay61(g, g.Active, "60038");   // DEF +1
                PutPlay61(g, g.Active, "60052");   // DEF +1, ATK/THW=DEF
                PutPlay61(g, g.Active, "60017");   // ATK +1 (무시되어야 함)
                g.Identity.TempAtk += 2;
                g.Identity.TempThw += 2;
                Check(g.Active.HeroDef_ == 4 && g.Active.HeroAtk == 4 && g.Active.HeroThw == 4,
                    "E5 ATK/THW는 DEF 4, ATK/THW 보정 무시",
                    $"DEF {g.Active.HeroDef_} ATK {g.Active.HeroAtk} THW {g.Active.HeroThw}");
                Card best = g.Play.First(c => c.Def.Code == "60052");
                g.VivianBlankedCards.Add(best);
                Check(g.Active.HeroAtk == 5,
                    "E5 본문 무효면 ATK 보정 정상 적용 (2+빌리1+임시2)",
                    g.Active.HeroAtk.ToString());
            }

            // E6·P1 — 법적 문제(60026): 하수인당 최대 1장, -2 SCH가 암약 수치에 포함.
            {
                Game g = Daredevil61(ui);
                Card minion = Minion61(g, "60033");   // SCH 1
                Check(g.EnemySchemeValue(minion) == 1, "P1 장착 전 암약 1");
                Attach61(g, minion, "60026", g.Active);
                Check(g.EnemySchemeValue(minion) == 0,
                    "P1 법적 문제 -2가 EnemySchemeValue에 포함 (1→0)",
                    g.EnemySchemeValue(minion).ToString());
                Check(g.W111PlayBlock(g.NewCard("60026")) != null,
                    "E6 이미 붙은 하수인뿐이면 두 번째 사본 차단");
                Card other = Minion61(g, "60061");    // SCH 3
                Check(g.W111PlayBlock(g.NewCard("60026")) == null,
                    "E6 붙지 않은 하수인이 있으면 플레이 가능");
                Card legal = minion.Attachments.First(a => a.Def.Code == "60026");
                g.VivianBlankedCards.Add(legal);
                Check(g.EnemySchemeValue(minion) == 1,
                    "P1 본문 무효 법적 문제는 -2 없음",
                    g.EnemySchemeValue(minion).ToString());
                Check(other != null, "P1 대조 하수인 존재");
            }

            // E7 — 세상에서 가장 치명적인 사나이(60034): 빌런 불스아이 공격에도 뒷면 부스트.
            {
                Game g = Daredevil61(ui);
                Scheme61(g, "60034", 5);
                Card bullseye = g.NewCard("60065");
                bullseye.Zone = Zone.Play;
                bullseye.MaxHp = bullseye.Def.Hp;
                g.Villain = bullseye;
                g.W111BeforeEnemyAttack(bullseye);
                Check(bullseye.FacedownBoosts.Count == 1,
                    "E7 빌런 불스아이(60065) 공격 시 뒷면 부스트 1장");
                Card minion = Minion61(g, "56088");   // 다른 불스아이 하수인
                g.W111BeforeEnemyAttack(minion);
                Check(minion.FacedownBoosts.Count == 1,
                    "E7 불스아이 하수인(56088) 공격 시에도 뒷면 부스트 1장");
                Card scheme = g.SideSchemes.First(s => s.Def.Code == "60034");
                g.VivianBlankedCards.Add(scheme);
                Card minion2 = Minion61(g, "60033");
                g.W111BeforeEnemyAttack(minion2);
                Check(minion2.FacedownBoosts.Count == 0,
                    "E7 본문 무효 음모는 강제 난입 없음");
            }

            // P4 — 클릭 행동 없는 카드는 CanActivate 대상이 아니다.
            {
                Game g = Daredevil61(ui);
                string[] clickOnly =
                {
                    "60002", "60003", "60004", "60005", "60006", "60015", "60016",
                    "60025", "60026", "60027", "60028", "60029", "60038", "60043",
                    "60045", "60046", "60052", "60053", "60054",
                };
                int bad = 0;
                foreach (string code in clickOnly)
                {
                    Card c = PutPlay61(g, g.Active, code);
                    if (g.CanActivate(c)) bad++;
                }
                Check(bad == 0, "P4 지속·반응·자원 전용 19장 클릭 활성화 아님",
                    "활성화 가능 " + bad);
                Card club = PutPlay61(g, g.Active, "60017");
                Check(g.CanActivate(club), "P4 실제 행동 카드(빌리 클럽)는 클릭 가능");
            }

            // P5 — 아다만티움 척추(60068a): RRG 순서상 강인함이 먼저 막는다(현행 유지).
            {
                Game g = Daredevil61(ui);
                Card bullseye = g.NewCard("60065");
                bullseye.Zone = Zone.Play;
                bullseye.MaxHp = bullseye.Def.Hp;
                g.Villain = bullseye;
                Card spine = Attach61(g, bullseye, "60068a", null);
                bullseye.Status |= Status.Tough;
                g.DealDamage(bullseye, 5, false, "구간61 테스트", true);
                Check(bullseye.Damage == 0 && !bullseye.Tough && spine.Counters == 0,
                    "P5 강인함이 먼저 전부 방지, 척추 적립 없음 (RRG 피해 순서)");
                g.DealDamage(bullseye, 5, false, "구간61 테스트", true);
                Check(bullseye.Damage == 3 && spine.Counters == 2,
                    "P5 강인함 없으면 3점 상한·방지 2점 적립",
                    $"damage {bullseye.Damage} counters {spine.Counters}");
            }

            // P6 — 레이디 불스아이(60072): 방어되지 않은 공격은 부스트 해결 시 추가 1장.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 61);
                g.Form = Form.Hero; g.RecalcIdentity();
                g.Hand.Clear(); g.SideSchemes.Clear(); g.Minions.Clear();
                g.Identity.Status = Status.None;
                Card lady = Minion61(g, "60072");   // ATK 1, 악당
                g.EncounterDeck.Clear();
                g.EncounterDeck.Add(g.NewCard("24013"));   // 부스트 1
                g.EncounterDeck.Add(g.NewCard("01103"));   // 부스트 2 (추가분)
                int boostsBefore = ui.BoostDetails.Count;
                int dmgBefore = g.Identity.Damage;
                ui.Chooser = p =>
                {
                    int i = p.Options.FindIndex(o => (o.Label ?? "").Contains("그냥 맞는다"));
                    return i >= 0 ? i : -1;
                };
                g.MinionAttack(lady);
                Check(g.Identity.Damage == dmgBefore + 4,
                    "P6 방어되지 않은 공격: ATK1+부스트1+추가부스트2=4 피해",
                    (g.Identity.Damage - dmgBefore).ToString());
                Check(ui.BoostDetails.Count > boostsBefore &&
                      g.EncounterDeck.Count == 0,
                    "P6 추가 부스트가 부스트 해결 경로로 공개됨");
            }
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 61);
                g.Form = Form.Hero; g.RecalcIdentity();
                g.Hand.Clear(); g.SideSchemes.Clear(); g.Minions.Clear();
                g.Identity.Status = Status.None;
                Card lady = Minion61(g, "60072");
                g.EncounterDeck.Clear();
                g.EncounterDeck.Add(g.NewCard("24013"));   // 부스트 1
                g.EncounterDeck.Add(g.NewCard("01103"));   // 추가분이면 안 됨
                ui.Chooser = p =>
                {
                    int i = p.Options.FindIndex(o => (o.Label ?? "").StartsWith("방어한다"));
                    return i >= 0 ? i : -1;
                };
                g.MinionAttack(lady);
                Check(g.EncounterDeck.Count == 1,
                    "P6 방어한 공격에는 추가 부스트 없음",
                    "남은 조우 덱 " + g.EncounterDeck.Count);
            }

            // P7 — 에코 끼운 카드: 4장째·5장째 모두 버릴 카드를 고른다.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "echo", 61);
                g.Form = Form.Hero; g.RecalcIdentity();
                string[] codes = { "60008", "60011", "60023", "60041", "60048" };
                int asks = 0;
                ui.Chooser = p =>
                {
                    if ((p.Title ?? "").Contains("버릴 끼워진 카드"))
                    {
                        asks++;
                        return asks == 1 ? 0 : p.Options.Count - 1;
                    }
                    return 0;
                };
                foreach (string code in codes)
                {
                    Card ev = g.NewCard(code);
                    ev.Owner = g.Active;
                    g.W111TuckUnderEcho(g.Active, ev, "보고 배운다");
                }
                var left = g.W111EchoTucked(g.Active).Select(c => c.Def.Code).ToList();
                Check(asks == 2 && left.Count == 3 &&
                      !left.Contains("60008") && !left.Contains("60048"),
                    "P7 4·5장째 모두 선택해 버림 (남은 3장)",
                    string.Join(",", left));
            }

            ui.Chooser = p => 0;
        }
    }
}
