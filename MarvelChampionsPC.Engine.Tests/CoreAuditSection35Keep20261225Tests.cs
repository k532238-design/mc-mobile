using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    public static partial class Program
    {
        private static Card S35Put(Game g, string code)
        {
            Card c = g.NewCard(code);
            c.Zone = Zone.Play;
            c.MaxHp = c.Def.Hp;
            c.Owner = g.Active;
            g.Play.Add(c);
            return c;
        }

        private static Card S35Minion(Game g, string code)
        {
            Card m = g.NewCard(code);
            m.Zone = Zone.Play;
            m.MaxHp = m.Def.Hp;
            m.EngagedWith = g.Active;
            g.Minions.Add(m);
            return m;
        }

        private static void CoreAuditSection35Keep20261225(StubUi ui)
        {
            Section("전수조사 구간35 확정·판단·근사 킵 (2026-12-25)");
            ui.MultiChooser = null; ui.PayOverride = null; ui.Chooser = p => 0;

            // E1·E2 X-유전자: 제시만으로 소진되지 않고, 히어로 면에서도 제시, 결제에 쓰면 소진
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "rogue", 35);
                g.Form = Form.Hero;
                Card gene = S35Put(g, "38019");
                var opts = new List<ResourceOption>();
                Check(g.W65XGeneResource(gene, opts) && opts.Count == 1 && !gene.Exhausted,
                    "E1·E2 X-유전자 — 히어로 면 제시, 제시만으로 소진 안 됨");
                var pay = new PaymentResult();
                pay.Used.Add(opts[0]);
                g.ApplyPayment(pay, 1);
                Check(gene.Exhausted, "E1 X-유전자 — 결제에 쓰면 소진");
            }

            // E8 비숍: 선택, 상한 +6이라 카운터 4개 중 3개만 제거
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "gambit", 35);
                g.Form = Form.Hero;
                Card bishop = S35Put(g, "37011");
                bishop.Counters = 4;
                ui.Chooser = p => p.Title == "비숍" ? -1 : 0;
                Check(g.W65BishopAttackBonus(bishop) == 0 && bishop.Counters == 4,
                    "E8 비숍 — 넘어가면 카운터 유지");
                ui.Chooser = p => 0;
                Check(g.W65BishopAttackBonus(bishop) == 6 && bishop.Counters == 1,
                    "E8 비숍 — 사용 시 +6, 카운터 3개만 제거");
            }

            // E7 모바일 영능 경로: HeroSpecial/AlterEgoSpecial 분기
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "gambit", 35);
                g.Form = Form.Hero;
                int before = g.Identity.Counters;
                g.HeroSpecial();
                Check(g.Identity.Counters == before + 1, "E7 갬빗 — HeroSpecial로 카드 충전");
            }
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "rogue", 35);
                g.Form = Form.Hero;
                Card ally = S35Put(g, "38010");
                ui.Chooser = p => 0;
                g.HeroSpecial();
                Check(g.W65TouchedHost != null, "E7 로그 — HeroSpecial로 피부 접촉 장착");
            }

            // P3 레미 혼란: (저지) 행동이라 혼란 버리고 중단
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "gambit", 35);
                g.Form = Form.AlterEgo;
                g.Identity.Status |= Status.Confused;
                g.Identity.ConfuseCards = 1;
                int threat = g.Threat;
                g.AlterEgoSpecial();
                Check(!g.Identity.Confused && g.Identity.Exhausted && g.Threat == threat,
                    "P3 레미 르보 — 혼란이면 혼란 제거하고 저지 중단");
            }

            // P1 암살 시도: 찾을 수 없으면 쇄도 없음
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "gambit", 35);
                g.Form = Form.Hero;
                g.EncounterDeck.RemoveAll(c => c.Def != null && g.HasTrait(c, "Assassin"));
                g.EncounterDiscard.RemoveAll(c => c.Def != null && g.HasTrait(c, "Assassin"));
                int facedown = g.Active.FacedownEncounters.Count;
                g.W65AssassinationAttempt();
                Check(g.Active.FacedownEncounters.Count == facedown,
                    "P1 암살 시도 — 암살자 없으면 쇄도 없음");
            }

            // P6 사이오닉 방패 겹쳐 장착 + A1 직접 격파 세이브
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "gambit", 35);
                Card m = S35Minion(g, "01182");
                m.Damage = 1;
                Card s1 = g.NewCard("37034");
                g.W65AttachPsionicShield(s1);
                Card s2 = g.NewCard("37034");
                int facedown = g.Active.FacedownEncounters.Count;
                g.W65AttachPsionicShield(s2);
                Check(m.Attachments.Count(a => a.Def.Code == "37034") == 2 &&
                      g.Active.FacedownEncounters.Count == facedown,
                    "P6 사이오닉 방패 — 같은 하수인에 겹쳐 장착, 쇄도 없음");
                g.DefeatMinion(m);
                Check(g.Minions.Contains(m) && m.Damage == 0 &&
                      m.Attachments.Count(a => a.Def.Code == "37034") == 1,
                    "A1 사이오닉 방패 — 직접 격파도 대신 치료하고 방패 1장 버림");
            }

            // E6 레이버 팀워크 단일 활성화: 등장한 하수인만 활성화
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "rogue", 35);
                g.Form = Form.Hero;
                Card mate = S35Minion(g, "38030");
                int hp = g.Identity.Damage;
                Card entered = g.NewCard("38031");
                ui.Chooser = p => -1;
                g.PutMinion(entered, false);
                // 본브레이커(38031) 공격 3 + 간접 2(교전 레이버 2명) = 5. 스컬버스터까지
                // 활성화하면 피해가 더 늘어난다.
                Check(g.Identity.Damage - hp <= 5,
                    "E6 레이버 팀워크 — 등장한 하수인만 활성화(이중 활성화 없음)",
                    "피해 " + (g.Identity.Damage - hp));
            }

            // E5 접촉 압살: 공격 이벤트 경로(StrikeAndRetaliate)에도 적용
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "rogue", 35);
                g.Form = Form.Hero;
                Card m = S35Minion(g, "01182");
                m.MaxHp = 2; m.Damage = 0;
                Card touched = g.NewCard("38002");
                touched.Zone = Zone.Play;
                g.W65TouchedCard = touched;
                g.W65AttachTouched(m, "테스트");
                int villainHp = g.Villain.Damage;
                g.StrikeAndRetaliate(g.Identity, m, 6, "서던 크로스", false);
                Check(!g.Minions.Contains(m) && g.Villain.Damage == villainHp + 4,
                    "E5 접촉 압살 — 공격 이벤트 초과 피해 4가 빌런에게",
                    "빌런 피해 " + villainHp + "→" + g.Villain.Damage);
            }

            // E4 방탄 미녀: 부스트 아이콘이 다시 더해지지 않게 프레임 방지 설정
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "rogue", 35);
                g.Form = Form.Hero;
                Card touched = g.NewCard("38002");
                touched.Zone = Zone.Play;
                g.W65TouchedCard = touched;
                g.W65AttachTouched(g.Villain, "테스트");
                Card belle = g.NewCard("38008");
                belle.Zone = Zone.Hand;
                g.Hand.Add(belle);
                for (int i = 0; i < 4; i++)
                {
                    Card res = g.NewCard("01088");
                    res.Zone = Zone.Hand;
                    g.Hand.Add(res);
                }
                var frame = g.PushAttackDamageFrame(g.Villain);
                try
                {
                    int[] box = { 3 };
                    var offers = g.W65AttackInterruptOffers(box, g.Villain);
                    var offer = offers.FirstOrDefault(o => o.Code == "38008");
                    Check(offer != null && offer.Available() && offer.Use() && box[0] == 0 &&
                          g.CurrentAttackDamagePrevented(g.Villain) && g.Identity.Tough,
                        "E4 방탄 미녀 — 공격 전체 피해 방지 + 강인함 유지");
                }
                finally { g.PopAttackDamageFrame(frame); }
            }

            // P8 요원 스킬: 업그레이드·서포트 저지 능력(RemoveThreat HeroThwart)에도 제시
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "gambit", 35);
                g.Form = Form.Hero;
                Card op = S35Put(g, "37013");
                op.Counters = 3;
                g.Threat = 5;
                ui.Chooser = p => p.Title == "요원 스킬" ? 0 : 0;
                g.RemoveThreat(g.MainScheme, 2, "테스트 저지 능력", ThreatRemovalSource.HeroThwart);
                Check(g.Threat == 2 && op.Counters == 2,
                    "P8 요원 스킬 — 저지 능력 제거에도 +1 제시·사용",
                    "위협 " + g.Threat + " 카운터 " + op.Counters);
            }

            // P9 프로페서 X: 준비 후보는 소진된 캐릭터만
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "gambit", 35);
                g.Form = Form.Hero;
                Card ally = S35Put(g, "37002");   // 로그 동료 X-Men, 준비 상태
                Card prof = S35Put(g, "37017");
                List<string> labels = null;
                ui.Chooser = p =>
                {
                    if (p.Title == "프로페서 X") return 2;
                    labels = p.Options.Select(o => o.Label).ToList();
                    return 0;
                };
                g.W65ProfessorX(prof);
                Check(labels == null || !labels.Any(l => l.Contains("로그")),
                    "P9 프로페서 X — 이미 준비된 캐릭터는 준비 후보 제외");
            }

            // P2 완강 보너스 출처 무관: 맑은 하늘(36002) 전역 완강도 인정
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "rogue", 35);
                g.Form = Form.Hero;
                Check(!g.IsStalwartAny(g.Identity), "P2 완강 — 기본 상태는 완강 아님");
                Card sky = S35Put(g, "36002");
                Check(g.IsStalwartAny(g.Identity), "P2 완강 — 맑은 하늘 전역 완강 인정");
            }

            // E3 선제 공격: 실제 빌런 공격 흐름에서 부스트 공개 시 제시
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "gambit", 35);
                g.Form = Form.Hero;
                foreach (Card c in g.Hand.ToList()) g.DiscardFromHand(c);
                Card pre = g.NewCard("38015");
                pre.Zone = Zone.Hand;
                g.Hand.Add(pre);
                for (int i = 0; i < 4; i++)
                {
                    Card res = g.NewCard("01088");
                    res.Zone = Zone.Hand;
                    g.Hand.Add(res);
                }
                Card boost = g.NewCard("01103");   // 쇼커 부스트 아이콘 2
                boost.Zone = Zone.EncounterDeck;
                g.EncounterDeck.Insert(0, boost);
                bool offered = false;
                ui.Chooser = p =>
                {
                    if (p.Title == "선제 공격") { offered = true; return 0; }
                    return -1;
                };
                int villainHp = g.Villain.Damage;
                g.EndPlayerPhase();
                Check(offered && g.Villain.Damage >= villainHp + 2,
                    "E3 선제 공격 — 빌런 공격 부스트 공개 시 제시·아이콘 취소 피해",
                    "제시 " + offered + " 빌런 피해 " + villainHp + "→" + g.Villain.Damage);
            }

            ui.Chooser = p => 0;
        }
    }
}
