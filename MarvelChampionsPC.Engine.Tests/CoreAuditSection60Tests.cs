using System;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>전수조사 구간60 — 원더맨 나머지·헤라클레스 (2026-12-25).</summary>
    public static partial class Program
    {
        private static Card PutPlay60(Game g, PlayerState p, string code)
        {
            Card c = g.NewCard(code);
            c.Zone = Zone.Play;
            c.Owner = p;
            p.Play.Add(c);
            return c;
        }

        private static void CoreAuditSection60_20261225(StubUi ui)
        {
            Section("전수조사 구간60 (2026-12-25)");
            ui.MultiChooser = null; ui.PayOverride = null;

            // E2 — 다른 플레이어 손의 합동 공격도 제안된다.
            {
                ui.Chooser = p => 0;
                Game g = NewDuo(ui, "rhino", Difficulty.Normal, "bomb_scare",
                    "spider-man", "captain-marvel", 60);
                g.ActiveIndex = 0;
                g.Players[0].Form = Form.Hero;
                g.Players[1].Form = Form.Hero;
                g.Players[1].Identity.Exhausted = false;
                Card ally = PutPlay60(g, g.Players[0], "01020");
                Card card = g.NewCard("58020");
                g.Players[1].Hand.Add(card);
                int bonus = g.W105OfferUnifiedStrike(ally, true);
                Check(bonus > 0, "E2 P2 손의 합동 공격이 P1 동료 공격에 사용됨");
                Check(!g.Players[1].Hand.Contains(card), "E2 합동 공격 카드가 버려짐");
            }

            // E3 — 자비스 대상은 전환한 아이덴티티다.
            {
                ui.Chooser = p => 0;
                Game g = NewDuo(ui, "rhino", Difficulty.Normal, "bomb_scare",
                    "captain-marvel", "spider-man", 60);
                g.ActiveIndex = 0;
                g.Players[0].Form = Form.AlterEgo;
                PutPlay60(g, g.Players[1], "58024");
                g.W105AfterFormChanged();
                Check(g.W105RecBonus(g.Players[0]) == 2, "E3 전환한 P1 회복 +2");
                Check(g.W105RecBonus(g.Players[1]) == 0, "E3 자비스 조종자 P2는 회복 보너스 없음");
            }

            // E4 — 그림 리퍼가 공격하지 않았으면 뒷면 조우 카드를 주지 않는다.
            {
                ui.Chooser = p => -1;
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 60);
                Card reaper = g.NewCard("58026");
                reaper.Zone = Zone.Play;
                g.Minions.Add(reaper);
                Card ally = PutPlay60(g, g.Active, "01020");
                int before = g.Active.FacedownEncounters.Count;
                g.DefeatAlly(ally);
                Check(g.Active.FacedownEncounters.Count == before,
                    "E4 공격과 무관한 동료 격파에는 그림 리퍼 반응 없음");
            }

            // E7 — 의무도 합동 작전 장착 후보에 들어간다.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "wonder-man", 60);
                Card obligation = PutPlay60(g, g.Active, "58025");
                Check(g.W105EncounterCardsInPlay().Contains(obligation),
                    "E7 플레이 영역의 의무가 합동 작전 후보에 포함됨");
            }

            // E8 — 특성 재계산 뒤에도 정예가 남는다.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "hercules", 60);
                Card minion = g.NewCard("01103");
                minion.Zone = Zone.Play;
                g.Minions.Add(minion);
                Card labor = g.NewCard("59002");
                labor.Zone = Zone.Play;
                labor.Host = minion;
                minion.Attachments.Add(labor);
                g.RefreshGrantedTraits();
                Check(g.HasTrait(minion, "Elite"), "E8 재계산 뒤에도 [[정예]] 유지");
            }

            // E10 — 토르는 하수인을 공개하지 않고 놓는다(헤카테 공개될 때 미발동).
            {
                ui.Chooser = p => -1;
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "hercules", 60);
                Card thor = PutPlay60(g, g.Active, "59020");
                g.EncounterDeck.Insert(0, g.NewCard("59042"));
                g.W106AfterAllyThwart(thor);
                Check(g.Minions.Any(m => m.Def.Code == "59042"), "E10 헤카테가 교전 배치됨");
                Check(!g.SideSchemes.Any(s => s.Def.Code == "59041"),
                    "E10 공개가 아니라 배치라 만인 대 만인이 공개되지 않음");
            }

            // E12 — 다른 플레이어 동료만 있어도 장착할 수 있다.
            {
                Game g = NewDuo(ui, "rhino", Difficulty.Normal, "bomb_scare",
                    "captain-marvel", "spider-man", 60);
                g.ActiveIndex = 0;
                g.Players[0].Form = Form.Hero;
                PutPlay60(g, g.Players[1], "01020");
                Card card = g.NewCard("59024");
                Check(g.W106PlayBlock(card) == null,
                    "E12 다른 플레이어의 동료에게도 \"내 복수를 해줘!\" 장착 가능");
            }

            // E14 — 아이덴티티의 [[올림푸스]]도 센다.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "hercules", 60);
                Card scheme = g.NewCard("59038");
                scheme.Zone = Zone.Play;
                scheme.Threat = 2;
                g.SideSchemes.Add(scheme);
                g.W106SideSchemeEnter(scheme, true);
                Check(scheme.Threat == 3, "E14 헤라클레스 아이덴티티만큼 위협 +1");
            }

            // E15 — 히어로 격파도 만인 대 만인 위협 +2.
            {
                Game g = NewDuo(ui, "rhino", Difficulty.Normal, "bomb_scare",
                    "spider-man", "captain-marvel", 60);
                Card scheme = g.NewCard("59041");
                scheme.Zone = Zone.Play;
                scheme.Threat = 4;
                g.SideSchemes.Add(scheme);
                g.DefeatPlayer(g.Players[0], "구간60 테스트");
                Check(scheme.Threat == 6, "E15 히어로 격파 뒤 만인 대 만인 위협 +2");
            }

            // E16 — 전쟁의 신으로 활성화한 헤카테도 활성화 뒤 반응이 발동한다.
            {
                ui.Chooser = p => -1;
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 60);
                g.Form = Form.Hero;
                Card scheme = g.NewCard("59041");
                scheme.Zone = Zone.Play;
                scheme.Threat = 4;
                g.SideSchemes.Add(scheme);
                Card hecate = g.NewCard("59042");
                hecate.Zone = Zone.Play;
                hecate.EngagedWith = g.Active;
                g.Minions.Add(hecate);
                g.Hand.Clear();
                g.W106Treachery(g.NewCard("59040"));
                Check(scheme.Threat == 6, "E16 전쟁의 신 경유 헤카테 활성화 뒤 위협 +2");
            }

            // P6 — 행동 없는 카드는 클릭 활성화 대상이 아니다.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "hercules", 60);
                Card olympus = PutPlay60(g, g.Active, "59012");
                Check(!g.CanActivate(olympus), "P6 올림푸스는 클릭 활성화 대상이 아님");
            }
        }
    }
}
