using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>전수조사 구간18 재검수(2026-12-24): 원문·코드 대조에서 찾은 구멍 수정 고정.</summary>
    public static partial class Program
    {
        private static void CoreAuditSection18Verify20261224(StubUi ui)
        {
            Section("전수조사 구간18 재검수 (2026-12-24)");
            ui.MultiChooser = null; ui.PayOverride = null; ui.Chooser = p => 0;

            // 제압(19018) 하수인 공격 — 사본마다 제시되어 감소가 쌓인다
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "drax", 18);
                g.ChangeHeroForm(false); g.TestFreePlay = true;
                Card m = g.NewCard("19027"); m.Zone = Zone.Play; m.EngagedWith = g.Active; g.Minions.Add(m);
                g.TestAddToHand("19018"); g.TestAddToHand("19018");
                g.Wave3OfferMinionAttackInterrupts(m);
                Check(g.MinionTempAtkPenalty == 6, "재검수 제압 하수인 사본 2장 -6 누적",
                    g.MinionTempAtkPenalty.ToString());
            }
            // 제압 — 기절한 하수인은 공격을 개시하지 못해 제시하지 않는다
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "drax", 18);
                g.ChangeHeroForm(false); g.TestFreePlay = true;
                Card m = g.NewCard("19027"); m.Zone = Zone.Play; m.EngagedWith = g.Active;
                m.Status |= Status.Stunned; g.Minions.Add(m);
                g.TestAddToHand("19018");
                g.Wave3OfferMinionAttackInterrupts(m);
                Check(g.MinionTempAtkPenalty == 0 && g.Hand.Any(c => c.Def.Code == "19018"),
                    "재검수 제압 기절 하수인 미제시");
            }
            // 재집결(19032) 본문 무효면 제시하지 않는다
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "drax", 18);
                Card ally = g.NewCard("19002"); ally.Zone = Zone.Play; g.Play.Add(ally);
                Card rg = g.NewCard("19032"); rg.Zone = Zone.Play; g.Play.Add(rg);
                g.Wave1BlankTextThisPhase(rg);
                Check(!g.Wave3OfferRegroup(ally) && g.Play.Contains(ally),
                    "재검수 재집결 본문 무효 미제시");
            }
            // 재집결 — 장착물은 버려지고 동료만 손으로 돌아간다
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "drax", 18);
                Card ally = g.NewCard("19002"); ally.Zone = Zone.Play; g.Play.Add(ally);
                Card att = g.NewCard("17019"); att.Zone = Zone.Play; att.Host = ally;
                ally.Attachments.Add(att); g.Play.Add(att);
                Card rg = g.NewCard("19032"); rg.Zone = Zone.Play; g.Play.Add(rg);
                Check(g.Wave3OfferRegroup(ally) && g.Hand.Contains(ally) && !g.Play.Contains(att),
                    "재검수 재집결 장착물 버림·동료 손으로");
            }
            // 죽기엔 너무 고집스러워(19011) 본문 무효면 격발하지 않는다
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "drax", 18);
                g.ChangeHeroForm(false);
                Card c = g.NewCard("19011"); c.Zone = Zone.Play; g.Play.Add(c);
                g.Wave1BlankTextThisPhase(c);
                Check(!g.Wave3DraxClingToLife() && g.Play.Contains(c),
                    "재검수 19011 본문 무효 미격발");
            }
            // 털어내기(20028) — 다른 플레이어 히어로 손패에서도 제시된다
            {
                Game g = NewDuo(ui, "rhino", Difficulty.Normal, "bomb_scare", "venom", "spider-man");
                g.TestFreePlay = true;
                g.Players[0].Form = Form.Hero; g.Players[1].Form = Form.Hero;
                Card ev = g.NewCard("20028"); ev.Zone = Zone.Hand; g.Players[1].Hand.Add(ev);
                g.Wave3OfferShedIt(g.Players[0].Identity);
                Check(g.Players[0].Identity.Tough, "재검수 털어내기 다른 플레이어 손패 제시");
            }
            // 달리며 쏘기(20005) — 다른 플레이어가 조종하는 무기는 준비시키지 않는다
            {
                Game g = NewDuo(ui, "rhino", Difficulty.Normal, "bomb_scare", "venom", "spider-man");
                g.TestFreePlay = true; g.ChangeHeroForm(false);
                Card own = g.NewCard("20022"); own.Zone = Zone.Play; own.Exhausted = true; g.Play.Add(own);
                Card ally2 = g.NewCard("19002"); ally2.Zone = Zone.Play; g.Players[1].Play.Add(ally2);
                Card other = g.NewCard("17019"); other.Zone = Zone.Play; other.Exhausted = true;
                other.Host = ally2; ally2.Attachments.Add(other); g.Players[1].Play.Add(other);
                Card ev = g.TestAddToHand("20005");
                g.PlayCard(ev);
                Check(!own.Exhausted && other.Exhausted,
                    "재검수 달리며 쏘기 조종 무기만 준비");
            }
            // 번역·데이터 — 19027 textEn 마침표
            Check(CardDatabase.All["19027"].TextEn.Contains("(Drax's nemesis minion.)"),
                "재검수 19027 textEn 마침표");
        }
    }
}
