using System.Linq;
using MarvelChampionsPC.Engine;
using MarvelChampionsPC.Engine.Cards;
using MarvelChampionsPC.Engine.Cards.Handlers;

namespace MarvelChampionsPC.EngineTests
{
    public static partial class Program
    {
        private static void CoreAuditSection27Keep20261224(StubUi ui)
        {
            Section("전수조사 구간27 확정·판단·근사 킵 (2026-12-24)");
            ui.MultiChooser = null; ui.PayOverride = null; ui.Chooser = p => 0;

            // E1 라이노 암약은 부스트 카드 없음 (악당 아님)
            {
                Game g = NewSetup(ui, "venom_goblin", Difficulty.Normal, "city_in_chaos", "ghost-spider", 27);
                Card rhino = g.NewCard("27128"); g.PutMinion(rhino);
                int threat = g.Threat + g.SmMains.Where(m => m != g.SmGliderScheme).Sum(m => m.Threat);
                int deck = g.EncounterDeck.Count;
                ui.Chooser = p => -1;
                new CallingInAFavorHandler().ResolveWhenRevealed(CardSystem.Runtime(g), g.NewCard("27129"));
                Check(g.EncounterDeck.Count == deck && g.Threat + g.SmMains.Where(m => m != g.SmGliderScheme).Sum(m => m.Threat) > threat,
                    "E1 라이노 암약 부스트 카드 없이 위협만", deck + "->" + g.EncounterDeck.Count);
                ui.Chooser = p => 0;
            }

            // E2 네오카본 비늘은 공격 피해만 -1
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "osborn_tech", "ghost-spider", 27);
                g.Form = Form.Hero;
                Card scales = g.NewCard("27150"); scales.Host = g.Villain; g.Villain.Attachments.Add(scales);
                g.Villain.Status &= ~Status.Tough;
                int dealt = g.DealDamage(g.Villain, 2, false, "테스트 비공격");
                Check(dealt == 2 && g.Villain.Damage == 2, "E2 비공격 피해는 -1 없음", dealt.ToString());
                int before = g.Villain.Damage;
                g.StrikeAndRetaliate(g.Identity, g.Villain, 2, "기본 공격", false);
                Check(g.Villain.Damage == before + 1, "E2 공격 피해만 -1");
            }

            // E3 망막 디스플레이 순찰 무시는 영웅 기본 저지만
            {
                Game g = NewSetup(ui, "venom_goblin", Difficulty.Normal, "sinister_assault", "ghost-spider", 27);
                g.Form = Form.Hero;
                Card tech = g.NewCard("27186b"); tech.Zone = Zone.Play; g.Play.Add(tech);
                Card patrol = g.NewCard("27160"); g.PutMinion(patrol);
                Card ally = g.NewCard("27048"); ally.Zone = Zone.Play; g.Play.Add(ally);
                int threat = g.Threat;
                g.AllyThwart(ally, g.MainScheme);
                Check(g.Threat == threat && !ally.Exhausted, "E3 동료 기본 저지는 순찰 차단");
                g.HeroThwartTarget(g.MainScheme);
                Check(g.Threat < threat, "E3 영웅 기본 저지는 순찰 무시");
            }

            // E4 시니스터 어설트 6종 고유
            Check(new[] { "27158", "27159", "27160", "27161", "27162", "27163" }
                    .All(c => CardDatabase.Get(c).Unique),
                "E4 시니스터 어설트 하수인 6종 unique");

            // P1 지금 아니면 영원히 — 결제 취소 없음
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "city_in_chaos", "ghost-spider", 27);
                g.Form = Form.Hero;
                string cancelLabel = "미캡처";
                ui.Chooser = p => p.Options.Count > 1 ? 1 : 0;
                ui.PayOverride = r => { cancelLabel = r.CancelLabel; return null; };
                new NowOrNeverHandler().ResolveWhenRevealed(CardSystem.Runtime(g), g.NewCard("27130"));
                ui.PayOverride = null; ui.Chooser = p => 0;
                Check(cancelLabel == null, "P1 선택 확정 뒤 결제 취소 버튼 없음");
            }

            // P2 손목 항법 장치 — 거절해도 영속 복귀
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "ghost-spider", 27);
                Card host = g.NewCard("01006"); g.PutMinion(host);
                Card nav = g.NewCard("27189a"); nav.Owner = g.Active; nav.Host = host; host.Attachments.Add(nav);
                ui.Chooser = p => -1;
                g.SmWristNavigatorDefeated(host);
                ui.Chooser = p => 0;
                Check(g.Play.Contains(nav), "P2 난입 거절해도 플레이 영역 복귀");
            }

            // A1 연막 폭탄 최저 비용 동률 선택 / A2 장착 업그레이드 소진 후보
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "goblin_gear", "ghost-spider", 27);
                g.Form = Form.Hero;
                g.Hand.Clear();
                Card e1 = g.NewCard("01004"); Card e2 = g.NewCard("01004");
                g.Hand.Add(e1); g.Hand.Add(e2);
                Card bomb = g.NewCard("27139"); bomb.Host = g.Villain; bomb.Counters = 2;
                g.Villain.Attachments.Add(bomb);
                ui.Chooser = p =>
                {
                    for (int i = 0; i < p.Options.Count; i++)
                        if (p.Options[i].Tag == e2) return i;
                    return 0;
                };
                g.SmAfterVillainAttackedPlayer(false, "라이노");
                ui.Chooser = p => 0;
                Check(g.Hand.Contains(e1) && !g.Hand.Contains(e2), "A1 최저 비용 동률이면 고른 이벤트 버림");
            }
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "goblin_gear", "ghost-spider", 27);
                g.Form = Form.Hero;
                Card ally = g.NewCard("27048"); ally.Zone = Zone.Play; g.Play.Add(ally);
                Card up = g.NewCard("01007"); up.Host = ally; ally.Attachments.Add(up);
                Card bomb = g.NewCard("27137"); bomb.Host = g.Villain; bomb.Counters = 2;
                g.Villain.Attachments.Add(bomb);
                g.SmAfterVillainAttackedPlayer(false, "라이노");
                Check(up.Exhausted, "A2 동료 장착 업그레이드도 소진 후보");
            }

            // A3 남은 뒷정리 — 제거 영역 의무 탐색
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "down_to_earth", "ghost-spider", 27);
                string obligation = g.Active.HeroDeck.Obligation;
                g.EncounterDeck.RemoveAll(c => c.Def.Code == obligation);
                g.EncounterDiscard.RemoveAll(c => c.Def.Code == obligation);
                Card ob = g.NewCard(obligation); ob.Zone = Zone.Removed; g.RemovedFromGame.Add(ob);
                new LeftoverCleanupHandler().ResolveWhenRevealed(CardSystem.Runtime(g), g.NewCard("27135"));
                Check(!g.RemovedFromGame.Contains(ob), "A3 제거 영역 의무를 찾아 공개");
            }
        }
    }
}
