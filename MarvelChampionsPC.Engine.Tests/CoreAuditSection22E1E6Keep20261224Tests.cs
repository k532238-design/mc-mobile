using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>전수조사 구간 22 E1-E6 + P1 아이콘 유지 킵 (2026-12-24).</summary>
    public static partial class Program
    {
        private static void CoreAuditSection22E1E6Keep20261224(StubUi ui)
        {
            Section("전수조사 구간22 E1-E6·P1 유지 킵 (2026-12-24)");
            ui.MultiChooser = null; ui.PayOverride = null;
            ui.Chooser = p => p.Cancelable ? -1 : 0;

            // E1 — 미사일 발사대(23006): 탄약은 워 머신의 카운터라 자기 카운터 0이어도
            //      활성화할 수 있다. 자기 카운터 비용 카드(22034)는 0개면 여전히 차단.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "war-machine", 22);
                g.Form = Form.Hero;
                g.Identity.Counters = 5;
                Card missile = g.NewCard("23006"); missile.Zone = Zone.Play; g.Play.Add(missile);
                Check(g.AbilityBlockReason(missile) == null,
                    "E1 미사일 발사대 — 탄약이 있으면 활성화 차단 없음");
                ui.Chooser = p =>
                {
                    int i = p.Options.FindIndex(o => ReferenceEquals(o.Tag, g.Villain));
                    return i >= 0 ? i : (p.Cancelable ? -1 : 0);
                };
                int vdmg = g.Villain.Damage;
                g.ActivateCard(missile);
                Check(g.Villain.Damage == vdmg + 2 && g.Identity.Counters == 4 && missile.Exhausted,
                    "E1 미사일 발사대 — 피해 2·탄약 5→4·소진",
                    g.Villain.Damage + "/" + g.Identity.Counters);
                ui.Chooser = p => p.Cancelable ? -1 : 0;

                Game g2 = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "nebula", 22);
                g2.Form = Form.AlterEgo;
                Card train = g2.NewCard("22034"); train.Zone = Zone.Play; train.Counters = 0; g2.Play.Add(train);
                Check(g2.AbilityBlockReason(train) != null,
                    "E1 대조군 — 자기 카운터 0개면 여전히 차단");
            }

            // E2 — 옛 라이벌(22031): 가모라 동료/히어로의 공격이 실제로 해결된다.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "nebula", 22);
                g.Form = Form.Hero;
                foreach (Card c in g.Hand.ToList()) g.DiscardFromHand(c);
                Card gamora = g.NewCard("22002"); gamora.Zone = Zone.Play; g.Play.Add(gamora);
                int atk = g.AllyAtk(gamora);
                int before = g.Identity.Damage;
                ui.Chooser = p => 0;   // 방어 선택: 그냥 맞는다
                new MarvelChampionsPC.Engine.Cards.Handlers.W4BOldRival()
                    .ResolveWhenRevealed(MarvelChampionsPC.Engine.Cards.CardSystem.Runtime(g), g.NewCard("22031"));
                Check(g.Identity.Damage == before + atk && g.Play.Contains(gamora) && !gamora.Exhausted,
                    "E2 옛 라이벌 — 가모라 동료가 소진 없이 공격해 피해 적용",
                    before + "→" + g.Identity.Damage + " atk=" + atk);
                Check(!g.Log.Any(l => l.Contains("격파되어 공격이 중단")),
                    "E2 옛 라이벌 — 격파 오로그 없음");
                ui.Chooser = p => p.Cancelable ? -1 : 0;
            }
            {
                // 2인: 가모라 히어로가 공격한다.
                Game g = NewDuo(ui, "rhino", Difficulty.Normal, "bomb_scare", "nebula", "gamora", 22);
                BothHeroes(g);
                foreach (Card c in g.Players[0].Hand.ToList()) g.Players[0].Hand.Remove(c);
                int atk = g.Players[1].HeroAtk;
                int before = g.Players[0].Identity.Damage;
                ui.Chooser = p => 0;
                using (g.As(g.Players[0]))
                    new MarvelChampionsPC.Engine.Cards.Handlers.W4BOldRival()
                        .ResolveWhenRevealed(MarvelChampionsPC.Engine.Cards.CardSystem.Runtime(g), g.NewCard("22031"));
                Check(g.Players[0].Identity.Damage == before + atk,
                    "E2 옛 라이벌 — 가모라 히어로 공격 피해 적용",
                    before + "→" + g.Players[0].Identity.Damage + " atk=" + atk);
                ui.Chooser = p => p.Cancelable ? -1 : 0;
            }

            // E3 — (저지) 해결 22004·23009: 순찰 중 메인 음모 후보 제외, 부가 음모만 제거.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "nebula", 22);
                g.Form = Form.Hero;
                g.SideSchemes.Clear();
                Card patrol = g.NewCard("50084"); patrol.Zone = Zone.Play;
                patrol.EngagedWith = g.Players[0]; g.Minions.Add(patrol);
                Card side = g.NewCard("01166"); side.Zone = Zone.Play; side.Threat = 5; g.SideSchemes.Add(side);
                g.Threat = 6;
                Card tech = g.NewCard("22004"); tech.Zone = Zone.Play; g.Play.Add(tech);
                ui.Chooser = p =>
                {
                    int i = p.Options.FindIndex(o => ReferenceEquals(o.Tag, side));
                    return i >= 0 ? i : 0;
                };
                g.NebulaResolveTechniqueSpecial(tech, "테스트");
                Check(g.Threat == 6 && side.Threat == 2,
                    "E3 잔혹한 야망 — 순찰 중 메인 음모 유지·부가 음모 위협 3 제거",
                    g.Threat + "/" + side.Threat);
                ui.Chooser = p => p.Cancelable ? -1 : 0;
            }
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "war-machine", 22);
                g.Form = Form.Hero;
                g.Identity.Counters = 5;
                g.SideSchemes.Clear();
                Card patrol = g.NewCard("50084"); patrol.Zone = Zone.Play;
                patrol.EngagedWith = g.Players[0]; g.Minions.Add(patrol);
                Card side = g.NewCard("01166"); side.Zone = Zone.Play; side.Threat = 5; g.SideSchemes.Add(side);
                g.Threat = 6;
                ui.Chooser = p =>
                {
                    int i = p.Options.FindIndex(o => ReferenceEquals(o.Tag, side));
                    return i >= 0 ? i : 0;
                };
                new MarvelChampionsPC.Engine.Cards.Handlers.WarMachinePrecisionStrikeHandler()
                    .ResolveEvent(MarvelChampionsPC.Engine.Cards.CardSystem.Runtime(g),
                        g.NewCard("23009"), new PaymentResult());
                Check(g.Threat == 6 && side.Threat == 2 && g.Identity.Counters == 4,
                    "E3 정밀 타격 — 순찰 중 메인 음모 유지·부가 음모 위협 3 제거·탄약 소모",
                    g.Threat + "/" + side.Threat + "/" + g.Identity.Counters);
                ui.Chooser = p => p.Cancelable ? -1 : 0;
            }

            // E4 — 블랙 팬서(23012): 장착 이벤트를 못 내면 다시 뒷면으로 장착된다.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "war-machine", 22);
                g.Form = Form.Hero;
                foreach (Card c in g.Hand.ToList()) g.DiscardFromHand(c);
                Card panther = g.NewCard("23012"); panther.Zone = Zone.Play; g.Play.Add(panther);
                Card ev = g.NewCard("23018"); ev.Zone = Zone.Play; ev.FaceDown = true;
                ev.Host = panther; panther.Attachments.Add(ev);
                ui.Chooser = p => p.Cancelable ? -1 : 0;
                g.ActivateCard(panther);   // 자원 0이라 비용 1 이벤트를 낼 수 없다
                Check(!g.Hand.Contains(ev) && panther.Attachments.Contains(ev) && ev.FaceDown && ev.Host == panther,
                    "E4 블랙 팬서 — 못 낸 장착 이벤트가 뒷면으로 재장착");
            }

            // E5 — 아무 플레이어 조종 22014·22019·22033: 2인에서 다른 플레이어 영역에 낸다.
            {
                Check(Game.AnyPlayerControlCodes.Contains("22014") &&
                      Game.AnyPlayerControlCodes.Contains("22019") &&
                      Game.AnyPlayerControlCodes.Contains("22033"),
                    "E5 정의 실현·히어로의 직감·가디언즈 오브 갤럭시 아무 플레이어 조종 등록");
                Game g = NewDuo(ui, "rhino", Difficulty.Normal, "bomb_scare", "nebula", "war-machine", 22);
                BothHeroes(g);
                g.TestFreePlay = true;
                Card card = PutHandFor(g, g.Players[0], "22019");
                ui.Chooser = p => p.Title != null && p.Title.Contains("조종할 플레이어") ? 1 : 0;
                using (g.As(g.Players[0])) g.PlayCard(card);
                Check(g.Players[1].Play.Contains(card) && !g.Players[0].Play.Contains(card),
                    "E5 히어로의 직감 — 다른 플레이어의 플레이 영역으로");
                ui.Chooser = p => p.Cancelable ? -1 : 0;
            }

            // E6 + P1 — 레이스(22012): 부스트 2장 중 고른 카드의 ★능력만 취소하고
            //   다른 카드의 ★는 해결되며, 취소한 카드의 인쇄 아이콘은 남는다(P1 유지).
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "nebula", 22);
                g.Form = Form.Hero;
                foreach (Card c in g.Hand.ToList()) g.DiscardFromHand(c);
                Card wraith = g.NewCard("22012"); wraith.Zone = Zone.Play; g.Play.Add(wraith);
                Card up = g.NewCard("22032"); up.Zone = Zone.Play; g.Play.Add(up);
                g.EncounterDeck.Clear(); g.EncounterDiscard.Clear();
                Card laser = g.NewCard("23031"); laser.Zone = Zone.EncounterDeck; g.EncounterDeck.Add(laser);
                Card dealer = g.NewCard("01121"); dealer.Zone = Zone.EncounterDeck; g.EncounterDeck.Add(dealer);
                ui.Chooser = p =>
                {
                    int offer = p.Options.FindIndex(o => o.Tag is ReactionOffer ro && ro.Code == "22012");
                    if (offer >= 0) return offer;
                    int target = p.Options.FindIndex(o => o.Tag is Card tc && tc.Def.Code == "23031");
                    if (target >= 0) return target;
                    return p.Cancelable ? -1 : 0;
                };
                int icons = g.DrawBoostCards(2, "테스트", BoostKind.Attack, 0, g.Villain);
                Check(g.BoostAbilityCanceled(laser) && !g.BoostAbilityCanceled(dealer),
                    "E6 레이스 — 고른 부스트 카드만 취소");
                Check(icons == laser.Def.Boost + dealer.Def.Boost,
                    "P1 레이스 — 취소해도 인쇄 부스트 아이콘 유지", icons.ToString());
                g.ResolveBoostEffects(true);
                Check(g.Minions.Any(m => m.Def.Code == "01121") && g.Play.Contains(up),
                    "E6 레이스 — 다른 부스트 ★(무기 상인 등장)는 해결, 취소한 레이저 공격은 업그레이드 유지");
                ui.Chooser = p => p.Cancelable ? -1 : 0;
            }
            {
                // GMW 사전 해결(16120 바둔 보초)도 레이스 취소 시 강인함을 주지 않는다.
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "nebula", 22);
                g.Form = Form.Hero;
                foreach (Card c in g.Hand.ToList()) g.DiscardFromHand(c);
                Card wraith = g.NewCard("22012"); wraith.Zone = Zone.Play; g.Play.Add(wraith);
                g.Villain.Status &= ~Status.Tough; g.Villain.ToughCards = 0;
                g.EncounterDeck.Clear(); g.EncounterDiscard.Clear();
                Card sentry = g.NewCard("16120"); sentry.Zone = Zone.EncounterDeck; g.EncounterDeck.Add(sentry);
                ui.Chooser = p =>
                {
                    int offer = p.Options.FindIndex(o => o.Tag is ReactionOffer ro && ro.Code == "22012");
                    if (offer >= 0) return offer;
                    return p.Cancelable ? -1 : 0;
                };
                int icons = g.DrawBoostCards(1, "테스트", BoostKind.Attack, 0, g.Villain);
                Check(!g.Villain.Tough && icons == sentry.Def.Boost,
                    "E6 레이스 — 16120 취소 시 강인함 없음·인쇄 아이콘 유지(P1)",
                    icons.ToString());
                ui.Chooser = p => p.Cancelable ? -1 : 0;
            }

            // 번역·데이터 — 23031 textEn 부스트 줄, 22028 [star] 단독 줄 현행 유지.
            Check(CardDatabase.All["23031"].TextEn.Contains("[star] <b>Boost</b>"),
                "데이터 23031 textEn 부스트 줄 복원");
            Check(CardDatabase.All["22028"].Text.Contains("[star]\n<b>강제 반응</b>"),
                "데이터 22028 [star] 단독 줄 현행 유지(카드 규칙)");
        }
    }
}
