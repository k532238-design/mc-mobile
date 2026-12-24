using System.Linq;
using MarvelChampionsPC.Engine;
using MarvelChampionsPC.Engine.Cards;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>전수조사 구간17 재검수(2026-12-24): 원문·코드 직접 대조에서 찾은 남은 구멍.</summary>
    public static partial class Program
    {
        private static void CoreAuditSection17Verify20261224(StubUi ui)
        {
            Section("전수조사 구간17 재검수 (2026-12-24)");
            ui.MultiChooser = null; ui.PayOverride = null; ui.Chooser = p => 0;

            // E3/A4 영광의 불꽃 — 대상이 없어도 활성 카운트가 다음 단계로 새지 않는다
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "star-lord", 17);
                g.Wave3FlameActiveCount = 1;
                g.Wave3EndOfPhaseFlame();
                Check(g.Wave3FlameActiveCount == 0, "E3/A4 불꽃 대상 없음 — 활성 카운트 비움");
            }

            // A4 등장 핸들러 없는 가디언 동료도 불꽃을 받는다
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "star-lord", 17);
                g.Wave3FlameActiveCount = 1;
                Card ally = g.NewCard("17013"); ally.Zone = Zone.Play; g.Play.Add(ally);
                CardSystem.TryAllyEnter(g, ally);
                Check(ally.TempAtk == 2 && ally.TempThw == 2 && g.Wave3FlameTargets.Contains(ally),
                    "A4 핸들러 없는 가디언 동료 등장 — 불꽃 +2/+2");
            }

            // A6 결정적 순간 — 경호 중이면 비용 전에 막혀 손에 남는다
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "gamora", 17);
                g.TestFreePlay = true; g.ChangeHeroForm(false);
                Card guard = g.NewCard("01101"); guard.Zone = Zone.Play; guard.MaxHp = 10; guard.EngagedWith = g.Active;
                g.Minions.Add(guard);
                Card ev = g.TestAddToHand("18029");
                g.PlayCard(ev);
                Check(g.Hand.Contains(ev), "A6 결정적 순간 경호 중 플레이 차단");
            }

            // E4 가모라의 검 두 장 — 사본마다 피해 1
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "gamora", 17);
                g.TestFreePlay = true; g.ChangeHeroForm(false);
                for (int i = 0; i < 2; i++)
                { Card s = g.NewCard("18010"); s.Zone = Zone.Play; g.Play.Add(s); }
                int hp = g.Villain.MaxHp - g.Villain.Damage;
                ui.Chooser = p => 0;
                Card ev = g.TestAddToHand("18003"); // 곡예 동작 피해 2
                g.PlayCard(ev);
                Check(g.Villain.MaxHp - g.Villain.Damage == hp - 4,
                    "E4 가모라의 검 2장 — 이벤트 2 + 검 1 + 검 1",
                    (g.Villain.MaxHp - g.Villain.Damage).ToString());
            }

            // P2 사격 연습 두 장 — 사본마다 +2 중첩
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "star-lord", 17);
                Card ally = g.NewCard("17013"); ally.Zone = Zone.Play; g.Play.Add(ally);
                Card weapon = g.NewCard("17019"); weapon.Zone = Zone.Play; weapon.Host = ally; ally.Attachments.Add(weapon);
                for (int i = 0; i < 2; i++)
                { Card tp = g.NewCard("17017"); tp.Zone = Zone.Play; g.Play.Add(tp); }
                ui.Chooser = p => 0;
                int atk = g.Wave3OfferTargetPractice(ally, 2);
                Check(atk == 6, "P2 사격 연습 2장 중첩 +4", atk.ToString());
                Check(!g.Play.Any(c => c.Def.Code == "17017"), "P2 사격 연습 두 장 모두 버림");
            }
            ui.Chooser = p => 0;
        }
    }
}
