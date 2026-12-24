using System.Linq;
using MarvelChampionsPC.Engine;
using MarvelChampionsPC.Engine.Cards;
using MarvelChampionsPC.Engine.Cards.Handlers;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>전수조사 구간22 재검수 구멍 수정 묶음 A 검사 (2026-12-24).
    /// E3·E4·E5·E11·A2·A3·A4·A6·번역. Program.cs 등록은 통합 쪽에서 한다.</summary>
    public static partial class Program
    {
        private static void CoreAuditSection22Verify20261224A(StubUi ui)
        {
            Section("전수조사 구간22 재검수 묶음 A (2026-12-24)");
            ui.MultiChooser = null; ui.PayOverride = null;
            ui.Chooser = p => p.Cancelable ? -1 : 0;

            // ── E3 23009 정밀 타격: 순찰 중 메인 음모만 있으면 플레이 전 차단.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "war-machine", 22);
                g.Form = Form.Hero;
                g.Identity.Counters = 5;
                g.SideSchemes.Clear();
                Card patrol = g.NewCard("50084"); patrol.Zone = Zone.Play;
                patrol.EngagedWith = g.Players[0]; g.Minions.Add(patrol);
                g.Threat = 6;
                Card card = GiveCard(g, "23009");
                Check(g.PlayBlockReason(card) != null,
                    "E3 정밀 타격 — 순찰 중 부가 음모 없으면 플레이 차단");
                bool played = g.PlayCard(card);
                Check(!played && g.Hand.Contains(card) && g.Identity.Counters == 5 && g.Threat == 6,
                    "E3 정밀 타격 — 차단 시 카드·탄약·위협 그대로",
                    played + "/" + g.Identity.Counters + "/" + g.Threat);
                Card side = g.NewCard("01166"); side.Zone = Zone.Play; side.Threat = 5; g.SideSchemes.Add(side);
                Check(g.PlayBlockReason(card) == null,
                    "E3 정밀 타격 — 부가 음모가 있으면 사용 가능");
            }
            // ── E3 23008/23011: 공격 후보가 아예 없으면 차단, 경호 하수인만 있으면 가능.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "war-machine", 22);
                g.Form = Form.Hero;
                g.Identity.Counters = 5;
                g.Minions.Clear();
                Card fear = g.NewCard("11049"); fear.Zone = Zone.Play; g.Play.Add(fear); // 빌런 공격 대상 불가
                Card beam = GiveCard(g, "23008");
                Check(g.PlayBlockReason(beam) != null,
                    "E3 리펄서 빔 — 공격할 적이 없으면 플레이 차단");
                Card fullAuto = g.NewCard("23011"); fullAuto.Zone = Zone.Hand; g.Hand.Add(fullAuto);
                Check(g.PlayBlockReason(fullAuto) != null,
                    "E3 완전 자동 사격 — 공격할 적이 없으면 플레이 차단");
                g.Play.Remove(fear);
                Card guard = g.NewCard("01101"); guard.Zone = Zone.Play;
                guard.EngagedWith = g.Players[0]; g.Minions.Add(guard);
                Check(g.PlayBlockReason(beam) == null && g.PlayBlockReason(fullAuto) == null,
                    "E3 리펄서 빔·완전 자동 사격 — 경호 하수인만 있어도 그 하수인이 후보라 사용 가능");
            }

            // ── E4 23012 블랙 팬서: 성공 후 손으로 돌아온 이벤트는 재장착하지 않는다.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "war-machine", 22);
                g.Form = Form.Hero;
                foreach (Card c in g.Hand.ToList()) g.DiscardFromHand(c);
                for (int i = 0; i < 2; i++)
                {
                    Card res = g.NewCard("01088"); res.Zone = Zone.Hand; g.Hand.Add(res);
                }
                Card panther = g.NewCard("23012"); panther.Zone = Zone.Play; g.Play.Add(panther);
                // 강타(18012): 이번 라운드 첫 카드면 해결 뒤 자기 자신을 손으로 되돌린다.
                Card ev = g.NewCard("18012"); ev.Zone = Zone.Play; ev.FaceDown = true;
                ev.Host = panther; panther.Attachments.Add(ev);
                g.CardsPlayedThisRound = 0;
                ui.Chooser = p =>
                {
                    int i = p.Options.FindIndex(o => ReferenceEquals(o.Tag, g.Villain));
                    return i >= 0 ? i : 0;
                };
                g.ActivateCard(panther);
                Check(g.Hand.Contains(ev) && !panther.Attachments.Contains(ev),
                    "E4 블랙 팬서 — 성공해 손으로 돌아온 이벤트는 재장착하지 않는다");
                ui.Chooser = p => p.Cancelable ? -1 : 0;
            }
            // ── E4: 못 낸 이벤트는 재장착되고 PlayCard가 false를 돌려준다.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "war-machine", 22);
                g.Form = Form.Hero;
                foreach (Card c in g.Hand.ToList()) g.DiscardFromHand(c);
                Card panther = g.NewCard("23012"); panther.Zone = Zone.Play; g.Play.Add(panther);
                Card ev = g.NewCard("23018"); ev.Zone = Zone.Play; ev.FaceDown = true;
                ev.Host = panther; panther.Attachments.Add(ev);
                g.ActivateCard(panther);   // 자원 0이라 비용 1 이벤트를 낼 수 없다
                Check(!g.Hand.Contains(ev) && panther.Attachments.Contains(ev) && ev.FaceDown,
                    "E4 블랙 팬서 — 못 낸 이벤트는 뒷면으로 재장착");
                Card blocked = g.NewCard("23018"); blocked.Zone = Zone.Hand; g.Hand.Add(blocked);
                Check(!g.PlayCard(blocked) && g.Hand.Contains(blocked),
                    "E4 PlayCard — 비용 부족이면 false");
            }

            // ── E5 아무 플레이어 조종 코드 추가분.
            {
                Check(Game.AnyPlayerControlCodes.Contains("38013") &&
                      Game.AnyPlayerControlCodes.Contains("41017") &&
                      Game.AnyPlayerControlCodes.Contains("42023") &&
                      Game.AnyPlayerControlCodes.Contains("50015") &&
                      Game.AnyPlayerControlCodes.Contains("50028"),
                    "E5 침착함·나비처럼 날아·곡예 비행·S.H.I.E.L.D. 요원들·위장 조직 등록");
                Game g = NewDuo(ui, "rhino", Difficulty.Normal, "bomb_scare", "nebula", "war-machine", 22);
                BothHeroes(g);
                Card card = PutHandFor(g, g.Players[0], "50028");   // 비용 0 서포트
                ui.Chooser = p => p.Title != null && p.Title.Contains("조종할 플레이어") ? 1 : 0;
                bool played;
                using (g.As(g.Players[0])) played = g.PlayCard(card);
                Check(played && g.Players[1].Play.Contains(card) && !g.Players[0].Play.Contains(card),
                    "E5 위장 조직 — 다른 플레이어의 플레이 영역으로");
                ui.Chooser = p => p.Cancelable ? -1 : 0;
            }

            // ── E11 22030 치명적인 무기: 선택 취소 시 아무것도 버리지 않는다.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "nebula", 22);
                g.Form = Form.Hero;
                Card up = g.NewCard("22035"); up.Zone = Zone.Play; up.Host = g.Identity;
                g.Identity.Attachments.Add(up);
                Card weapon = g.NewCard("22030"); weapon.Zone = Zone.Play; weapon.Host = g.Villain;
                g.Villain.Attachments.Add(weapon);
                ui.Chooser = p => -1;   // 버릴 업그레이드 선택 취소
                g.ActivateAttachment(weapon);
                Check(g.Identity.Attachments.Contains(up) && g.Villain.Attachments.Contains(weapon) &&
                      !g.EncounterDiscard.Contains(weapon),
                    "E11 치명적인 무기 — 취소하면 업그레이드·무기 모두 그대로");
                // 대조군: 22028 강제 반응은 취소가 돌아와도 첫 후보를 버린다.
                ui.Chooser = p => -1;
                g.V311DiscardOwnUpgrade("가모라");
                Check(!g.Identity.Attachments.Contains(up) && g.Discard.Contains(up),
                    "E11 가모라 강제 반응 — 취소해도 업그레이드를 버린다(강제 유지)");
                ui.Chooser = p => p.Cancelable ? -1 : 0;
            }

            // ── A2 워 머신 탄약: 건틀릿 건은 현재 비용보다 많이 세지 않는다.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "war-machine", 22);
                g.Form = Form.Hero;
                g.Identity.Counters = 0;
                for (int i = 0; i < 4; i++)
                {
                    Card gauntlet = g.NewCard("23005"); gauntlet.Zone = Zone.Play; g.Play.Add(gauntlet);
                }
                Card fullAuto = GiveCard(g, "23011");   // 비용 2, 탄약 4 필요
                Check(g.PlayBlockReason(fullAuto) != null,
                    "A2 완전 자동 사격 — 건틀릿 4개여도 비용 2까지만 세어 탄약 부족 차단");
                g.Identity.Counters = 2;
                Check(g.PlayBlockReason(fullAuto) == null,
                    "A2 완전 자동 사격 — 탄약 2 + 건틀릿으로 낼 비용 2 = 4면 사용 가능");
                g.Identity.Counters = 0;
                Card beam = g.NewCard("23008"); beam.Zone = Zone.Hand; g.Hand.Add(beam);   // 비용 1, 탄약 1
                Check(g.PlayBlockReason(beam) == null,
                    "A2 리펄서 빔 — 탄약 0이어도 건틀릿으로 비용 1을 내면 사용 가능");
                g.HelicarrierBonus = 1;   // 할인으로 비용 0
                Check(g.ComputeCost(beam.Def) == 0 && g.PlayBlockReason(beam) != null,
                    "A2 리펄서 빔 — 할인으로 비용이 0이면 건틀릿으로 탄약을 얻을 수 없어 차단");
                g.HelicarrierBonus = 0;
            }

            // ── A3 23032 하나되어: 대상 취소 시 두 캐릭터를 소진하지 않는다.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "war-machine", 22);
                g.Form = Form.Hero;
                Card guardian = g.NewCard("21053"); guardian.Zone = Zone.Play;
                guardian.MaxHp = guardian.Def.Hp; g.Play.Add(guardian);
                g.Minions.Clear();
                Card fear = g.NewCard("11049"); fear.Zone = Zone.Play; g.Play.Add(fear);
                Card united = g.NewCard("23032"); united.Zone = Zone.Hand; g.Hand.Add(united);
                Check(g.PlayBlockReason(united) != null,
                    "A3 하나되어 — 공격할 적이 없으면 플레이 차단");
                g.Play.Remove(fear); g.Hand.Remove(united);
                ui.Chooser = p => p.Title != null && p.Title.Contains("하나되어") ? -1 : 0;
                new W4BUnited().ResolveEvent(CardSystem.Runtime(g), g.NewCard("23032"), new PaymentResult());
                Check(!g.Identity.Exhausted && !guardian.Exhausted,
                    "A3 하나되어 — 대상 취소 시 어벤져·가디언 모두 소진되지 않는다");
                // 경호 하수인이 있으면 그 하수인을 골라 해결되고 그때 소진된다.
                Card guard = g.NewCard("01101"); guard.Zone = Zone.Play;
                guard.EngagedWith = g.Players[0]; g.Minions.Add(guard);
                ui.Chooser = p =>
                {
                    int i = p.Options.FindIndex(o => ReferenceEquals(o.Tag, guard));
                    return i >= 0 ? i : 0;
                };
                new W4BUnited().ResolveEvent(CardSystem.Runtime(g), g.NewCard("23032"), new PaymentResult());
                Check(g.Identity.Exhausted && guardian.Exhausted && !g.Minions.Contains(guard),
                    "A3 하나되어 — 경호 하수인을 대상으로 해결하면 두 캐릭터 소진·피해 적용",
                    guard.Damage + " idEx=" + g.Identity.Exhausted + " guEx=" + guardian.Exhausted + " log=" + string.Join(" / ", g.Log.Skip(System.Math.Max(0,g.Log.Count-5))));
                ui.Chooser = p => p.Cancelable ? -1 : 0;
            }

            // ── A4 23018/23019: 버릴 동료 없으면 차단, 대상 취소 시 동료 유지.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "war-machine", 22);
                g.Form = Form.Hero;
                g.Play.RemoveAll(c => c.Def != null && c.Def.Kind == CardType.Ally);
                Card save = GiveCard(g, "23018");
                Card fight = g.NewCard("23019"); fight.Zone = Zone.Hand; g.Hand.Add(fight);
                Check(g.PlayBlockReason(save) != null && g.PlayBlockReason(fight) != null,
                    "A4 세상을 구하라·마지막까지 싸워라 — 버릴 동료 없으면 플레이 차단");
                Card ally = g.NewCard("01020"); ally.Zone = Zone.Play;
                ally.MaxHp = ally.Def.Hp; g.Play.Add(ally);
                Card side = g.NewCard("01166"); side.Zone = Zone.Play; side.Threat = 5; g.SideSchemes.Add(side);
                Check(g.PlayBlockReason(save) == null && g.PlayBlockReason(fight) == null,
                    "A4 세상을 구하라·마지막까지 싸워라 — 동료가 있으면 사용 가능", g.PlayBlockReason(save) + " / " + g.PlayBlockReason(fight));
                g.Minions.Clear();
                Card fear = g.NewCard("11049"); fear.Zone = Zone.Play; g.Play.Add(fear);
                // 23019는 경호 무시 피해라 빌런이 후보에 남아 차단되지 않는다.
                Check(g.PlayBlockReason(fight) == null,
                    "A4 마지막까지 싸워라 — 경호 무시라 빌런이 후보");
                g.Play.Remove(fear);
                int threat0 = g.Threat; g.Threat = 0; g.SideSchemes.Clear();
                Check(g.PlayBlockReason(save) != null,
                    "A4 세상을 구하라 — 위협 제거할 음모가 없으면 플레이 차단");
                g.Threat = threat0;
                // 대상 적 취소(핸들러 직접): 동료를 버리지 않는다.
                ui.Chooser = p => -1;
                new W4BFightToTheLast().ResolveEvent(CardSystem.Runtime(g), fight, new PaymentResult());
                Check(g.Play.Contains(ally),
                    "A4 마지막까지 싸워라 — 대상 취소 시 동료를 버리지 않는다");
                // 대상 음모 취소(플레이 전체): 동료·이벤트 모두 되돌아온다.
                g.Threat = 6;
                ui.Chooser = p => p.Title != null && p.Title.Contains("음모") ? -1 : 0;
                bool played = g.PlayCard(save);
                Check(!played && g.Play.Contains(ally) && g.Hand.Contains(save) && g.Threat == 6,
                    "A4 세상을 구하라 — 대상 취소 시 동료·카드·위협 그대로");
                ui.Chooser = p => p.Cancelable ? -1 : 0;
            }

            // ── A6 네뷸라 전투 프로토콜: 아이덴티티 본문 무효면 발동하지 않는다.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "nebula", 22);
                g.Form = Form.Hero;
                Card tech = g.NewCard("22006"); tech.Zone = Zone.Play; g.Play.Add(tech);
                g.VivianBlankedCards.Add(g.Identity);
                g.NebulaCombatProtocol();
                Check(g.Play.Contains(tech) && !g.Identity.Tough,
                    "A6 전투 프로토콜 — 아이덴티티 본문 무효면 처리·버림 없음");
                g.VivianBlankedCards.Remove(g.Identity);
                ui.Chooser = p => 0;
                g.NebulaCombatProtocol();
                Check(!g.Play.Contains(tech) && g.Identity.Tough,
                    "A6 전투 프로토콜 — 본문이 살아 있으면 특수 처리 후 버린다");
                ui.Chooser = p => p.Cancelable ? -1 : 0;
            }

            // ── 번역: 22028 네메시스 문구, 22009 로그 [[테크닉]] 통일.
            {
                Check(!CardDatabase.All["22028"].Text.Contains("네메시스 하수인"),
                    "번역 22028 — 네메시스 괄호는 CARD_RULES 삭제 규칙대로 없음");
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "nebula", 22);
                g.Form = Form.AlterEgo;
                g.Discard.RemoveAll(c => Game.IsTechniqueCard(c));
                Card ready = GiveCard(g, "22009");
                ui.Chooser = p => 0;   // 버린 더미 [[테크닉]] 섞기 선택
                g.PlayCard(ready);
                Check(g.Log.Any(l => l.Contains("[[테크닉]]")) && !g.Log.Any(l => l.Contains("[[기법]]")),
                    "번역 22009 — 로그·창 표기가 [[테크닉]]으로 통일");
                ui.Chooser = p => p.Cancelable ? -1 : 0;
            }
        }
    }
}
