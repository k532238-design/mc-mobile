using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// 잔존 근사 설명 항목 18·22·25·28 수정 킵 (2026-12-26).
    /// 18 조직 지원(50014) 결제 창 본체 우선 선택,
    /// 22 얼음에 갇히다(54035) 보조 무기(54020) 대상·일반 기본 공격 난입,
    /// 25 베어 허그(60164) 공격·저지 이벤트 강제 난입,
    /// 28 등장 시 교전 반응을 신속(강제 반응) 뒤로.
    /// </summary>
    public static partial class Program
    {
        private static void Residual18222528(StubUi ui)
        {
            Section("잔존 항목 18·22·25·28 수정 (2026-12-26)");
            ui.MultiChooser = null; ui.PayOverride = null; ui.Chooser = p => 0;

            // ── 18. 조직 지원(50014) — 본체를 먼저 골라야 소진 후보 선택 가능
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "", "maria-hill");
                g.Form = Form.Hero; g.Hand.Clear(); g.Play.Clear();
                Card org = g.NewCard("50014"); org.Zone = Zone.Hand; g.Hand.Add(org);
                string[] candCodes = { "50013", "50021", "50012", "50016" };
                foreach (string code in candCodes)
                {
                    Card c = g.NewCard(code); c.Zone = Zone.Play; g.Play.Add(c);
                }
                var opts = g.BuildPaymentOptions(null);
                var orgOpts = opts.Where(o => o.Source == "w91org").ToList();
                ResourceOption body = opts.First(o => o.Source == "hand" && o.Card == org);
                Check(orgOpts.Count >= 4, "18 50014 소진 후보 4장 제시", orgOpts.Count.ToString());
                Check(orgOpts.All(o => !Game.W91OrgOptionSelectable(
                        new List<ResourceOption>(), o)),
                    "18 본체 선택 전에는 소진 후보 선택 불가");
                var withBody = new List<ResourceOption> { body };
                Check(orgOpts.All(o => Game.W91OrgOptionSelectable(withBody, o)),
                    "18 본체를 먼저 고르면 소진 후보 선택 가능");
                var three = new List<ResourceOption> { body };
                three.AddRange(orgOpts.Take(3));
                Check(!Game.W91OrgOptionSelectable(three, orgOpts[3]),
                    "18 후보 3장을 다 고르면 네 번째 후보 선택 불가");
                Check(Game.W91OrgOptionSelectable(three, orgOpts[0]),
                    "18 이미 고른 후보는 해제 가능");
                Check(Game.W91OrgSelectionValid(three) &&
                      !Game.W91OrgSelectionValid(orgOpts.Take(3).ToList()),
                    "18 확정 조건(본체+최대3장)과 선택 가능 상태 일치");
            }

            // ── 22. 얼음에 갇히다(54035) — 보조 무기 대상·일반 기본 공격 난입
            {
                // 보조 무기(54020) 피해 1을 얼음 자체에게
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "winter-soldier", 53);
                g.Form = Form.Hero; g.RecalcIdentity(); g.Play.Clear(); g.Hand.Clear();
                Card gun = g.NewCard("54020"); gun.Zone = Zone.Play; gun.Host = g.Identity;
                gun.Counters = 3; g.Identity.Attachments.Add(gun);
                Card ice = g.NewCard("54035"); ice.Zone = Zone.Play; ice.Host = g.Identity;
                g.Identity.Attachments.Add(ice);
                int atk = g.HeroAtk;
                bool iceOffered = false;
                ui.Chooser = p =>
                {
                    int i = p.Options.FindIndex(o => ReferenceEquals(o.Tag, ice));
                    if (i >= 0) { iceOffered = true; return i; }
                    return 0;
                };
                g.W98AttackEncasedInIce(ice);
                Check(iceOffered, "22 보조 무기 피해 대상 후보에 얼음 자체 포함");
                Check(gun.Exhausted && gun.Counters == 2 && g.Villain.Damage == 0,
                    "22 보조 무기 소진·탄약 감소, 빌런 피해 없음");
                // 보조 무기 1 + 기본 공격 2 = 3이라 얼음이 버려지고 초과분은 없다.
                Check(atk + 1 == 3 && g.EncounterDiscard.Contains(ice) && g.Identity.Damage == 0,
                    "22 얼음에 보조 무기 1+기본 공격 누적해 버림", "atk=" + atk);
            }
            {
                // 헐크 스매시(10003) 일반 기본 공격 난입 개시
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "hlk", 53);
                g.Form = Form.Hero; g.RecalcIdentity(); g.Play.Clear(); g.Hand.Clear();
                Card ice = g.NewCard("54035"); ice.Zone = Zone.Play; ice.Host = g.Identity;
                g.Identity.Attachments.Add(ice);
                Card smash = g.NewCard("10003"); smash.Zone = Zone.Hand; g.Hand.Add(smash);
                Card pay = g.NewCard("10007"); pay.Zone = Zone.Hand; g.Hand.Add(pay); // [physical]x3
                int atk = g.HeroAtk;
                bool smashOffered = false;
                ui.Chooser = p =>
                {
                    if (p.PreviewCode == "10003") smashOffered = true;
                    return 0;
                };
                g.W98AttackEncasedInIce(ice);
                Check(smashOffered, "22 얼음 공격에서 헐크 스매시 난입 제시");
                Check(g.EncounterDiscard.Contains(ice) &&
                      g.Identity.Damage == atk + 10 - 3,
                    "22 헐크 스매시 +10 반영, 초과분만 장착 캐릭터에게",
                    "atk=" + atk + " dmg=" + g.Identity.Damage);
                Check(!g.Hand.Contains(smash), "22 헐크 스매시 비용 지불·소비");
            }

            // ── 25. 베어 허그(60164) — 이벤트는 내고 비용 낸 뒤 효과 대신 카운터 -1
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 53);
                g.Form = Form.Hero; g.Play.Clear(); g.Hand.Clear();
                g.Threat = 5;
                Card hug = g.NewCard("60164"); hug.Zone = Zone.Play; hug.Host = g.Identity;
                hug.Counters = 3; g.Identity.Attachments.Add(hug);
                ui.Chooser = p => p.Cancelable ? -1 : 0;

                // [[공격]] 이벤트: 플레이 가능, 비용 지불, 효과 대신 카운터 3→2
                Card kick = g.NewCard("01005"); kick.Zone = Zone.Hand; g.Hand.Add(kick);
                for (int i = 0; i < 3; i++)
                {
                    Card r = g.NewCard("01057"); r.Zone = Zone.Hand; g.Hand.Add(r);
                }
                Check(g.PlayBlockReason(kick) == null,
                    "25 베어 허그 중에도 [[공격]] 이벤트 플레이 차단 없음",
                    g.PlayBlockReason(kick) ?? "");
                Check(g.PlayCard(kick), "25 공격 이벤트 플레이 성립");
                Check(hug.Counters == 2 && g.Villain.Damage == 0,
                    "25 비용 낸 뒤 효과 대신 악력 카운터 3→2, 빌런 피해 없음",
                    "counters=" + hug.Counters + " villainDmg=" + g.Villain.Damage);
                Check(g.Discard.Contains(kick) && g.Hand.Count == 0,
                    "25 이벤트와 지불 카드 모두 버려짐(비용 반환 없음)");

                // [[저지]] 이벤트: 위협 그대로, 카운터 2→1
                Card justice = g.NewCard("01060"); justice.Zone = Zone.Hand; g.Hand.Add(justice);
                for (int i = 0; i < 2; i++)
                {
                    Card r = g.NewCard("01057"); r.Zone = Zone.Hand; g.Hand.Add(r);
                }
                Check(g.PlayBlockReason(justice) == null && g.PlayCard(justice),
                    "25 [[저지]] 이벤트도 플레이 가능");
                Check(hug.Counters == 1 && g.Threat == 5,
                    "25 저지 효과 대신 악력 카운터 2→1, 위협 그대로",
                    "counters=" + hug.Counters + " threat=" + g.Threat);

                // 기본 공격 현행 유지: 소진 + 카운터 1→0이라 베어 허그 버림
                g.Identity.Exhausted = false;
                g.HeroAttackTarget(g.Villain);
                Check(g.Identity.Exhausted && g.Villain.Damage == 0 &&
                      !g.Identity.Attachments.Contains(hug),
                    "25 기본 공격은 종전대로 소진+카운터 제거로 대체, 카운터 0이면 버림");
            }

            // ── 28. 등장 시 교전 반응 순서 — 신속(강제 반응) 뒤 선택 반응
            {
                // 호크아이(01066): 체력 2 신속 하수인(11030 고대 전사, 공격 2)이
                // 먼저 신속 공격한 뒤에야 호크아이 창이 떠서 처치한다.
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 53);
                g.Form = Form.Hero; g.Play.Clear(); g.Hand.Clear();
                Card hawk = g.NewCard("01066"); hawk.Zone = Zone.Play; hawk.Counters = 4;
                g.Play.Add(hawk);
                int dmgAtHawkPrompt = -1;
                ui.Chooser = p =>
                {
                    if (p.Title == "호크아이") { dmgAtHawkPrompt = g.Identity.Damage; return 0; }
                    return p.Cancelable ? -1 : 0;
                };
                Card m = g.NewCard("11030");
                g.PutMinion(m, false);
                Check(dmgAtHawkPrompt == 2,
                    "28 호크아이 창은 신속 공격 뒤에 뜬다", "dmgAtPrompt=" + dmgAtHawkPrompt);
                Check(g.Identity.Damage == 2 && !g.Minions.Contains(m) && hawk.Counters == 3,
                    "28 신속 피해 2를 받은 뒤 호크아이 피해 2로 처치");
            }
            {
                // 아이스맨(38010): 신속 전에 기절시키지 못하고, 공격 뒤 기절.
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 53);
                g.Form = Form.Hero; g.Play.Clear(); g.Hand.Clear();
                Card ice = g.NewCard("38010"); ice.Zone = Zone.Play; ice.Counters = 3;
                g.Play.Add(ice);
                int dmgAtIcePrompt = -1;
                ui.Chooser = p =>
                {
                    if (p.Title == "아이스맨") { dmgAtIcePrompt = g.Identity.Damage; return 0; }
                    return p.Cancelable ? -1 : 0;
                };
                Card m = g.NewCard("11030");
                g.PutMinion(m, false);
                Check(dmgAtIcePrompt == 2 && g.Identity.Damage == 2,
                    "28 아이스맨 창은 신속 공격 뒤에 뜬다", "dmgAtPrompt=" + dmgAtIcePrompt);
                Check(g.Minions.Contains(m) && m.Stunned && ice.Counters == 2,
                    "28 신속 뒤 아이스맨으로 기절");
            }
            {
                // 같은 패턴: 프리즘 가루(50052)도 신속 뒤.
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 53);
                g.Form = Form.Hero; g.Play.Clear(); g.Hand.Clear();
                Card prism = g.NewCard("50052"); prism.Zone = Zone.Play; g.Play.Add(prism);
                int dmgAtPrismPrompt = -1;
                ui.Chooser = p =>
                {
                    if (p.Title == "프리즘 가루") { dmgAtPrismPrompt = g.Identity.Damage; return 0; }
                    return p.Cancelable ? -1 : 0;
                };
                Card m = g.NewCard("11030");
                g.PutMinion(m, false);
                Check(dmgAtPrismPrompt == 2 && g.Identity.Damage == 2 && !g.Minions.Contains(m),
                    "28 프리즘 가루도 신속 공격 뒤에 제시·처치",
                    "dmgAtPrompt=" + dmgAtPrismPrompt);
            }
        }
    }
}
