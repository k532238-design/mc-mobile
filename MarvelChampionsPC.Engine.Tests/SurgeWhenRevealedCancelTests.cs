using System;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// 2026-12-24 — RRG v1.8: 쇄도는 "공개될 때: 자신에게 뒷면 조우 카드 1장을 준다"와
    /// 동등한 격발 능력이라, "공개될 때" 효과를 취소하는 카드는 쇄도도 취소한다.
    /// 취소 카드 전수(향상된 스파이더센스·내 뒤로!·질서와 혼돈·네가소닉·피루엣 앤 펀치·
    /// 텔레파시 암시·뻔한 계략·내 앞에 서!·거미 찌리릿)로 쇄도 배반을 취소하면
    /// 뒷면 조우 카드가 늘지 않고, 취소하지 않으면 1장 늘어나는지 고정한다.
    /// </summary>
    public static partial class Program
    {
        private static int SurgeCancelReveal(StubUi ui, Game g, bool useCancel)
        {
            g.EncounterDeck.Clear();
            g.EncounterDiscard.Clear();
            g.EncounterDeck.Add(SurgeTestCard(g, true));
            for (int i = 0; i < 6; i++) g.EncounterDeck.Add(SurgeTestCard(g, false));
            ui.Chooser = p =>
            {
                if (p.Mode == ChoiceMode.EncounterReveal) return 0;
                for (int i = 0; i < p.Options.Count; i++)
                {
                    string label = p.Options[i].Label ?? "";
                    if (label.Contains("사용한다") || label.Contains("취소한다") || label.Contains("배반 취소") ||
                        label.Contains("효과 취소"))
                        return useCancel ? i : -1;
                }
                for (int i = 0; i < p.Options.Count; i++) if (p.Options[i].Enabled) return i;
                return 0;
            };
            int fd0 = g.Active.FacedownEncounters.Count;
            g.RevealEncounterCard("조우 카드");
            return g.Active.FacedownEncounters.Count - fd0;
        }

        private static Game SurgeCancelGame(StubUi ui, string hero)
        {
            Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", hero);
            g.TestFreePlay = true;
            g.Form = Form.Hero;
            g.SideSchemes.Clear();
            g.Minions.Clear();
            return g;
        }

        private static void SurgeWhenRevealedCancel(StubUi ui)
        {
            Section("쇄도 = 공개될 때 — 취소 카드가 쇄도도 취소 (2026-12-24)");

            // 기준: 취소하지 않으면 쇄도로 뒷면 1장
            {
                Game g = SurgeCancelGame(ui, "spider-man");
                Check(SurgeCancelReveal(ui, g, false) == 1, "취소 안 함 → 쇄도 뒷면 +1");
            }

            // 손패 취소 카드들
            foreach (string code in new[] { "01004", "01078", "05013", "26020", "27005", "44047" })
            {
                Game g = SurgeCancelGame(ui, "spider-man");
                Card c = g.NewCard(code); c.Zone = Zone.Hand; g.Hand.Add(c);
                Check(SurgeCancelReveal(ui, g, true) == 0,
                    code + " " + c.Def.Ko + " 취소 → 쇄도 없음");
            }

            // 뻔한 계략(43038) — 승리 영역 부가 음모 필요
            {
                Game g = SurgeCancelGame(ui, "spider-man");
                Card vs = g.NewCard("01107"); vs.Zone = Zone.Victory; g.VictoryDisplay.Add(vs);
                Card c = g.NewCard("43038"); c.Zone = Zone.Hand; g.Hand.Add(c);
                Check(SurgeCancelReveal(ui, g, true) == 0, "43038 뻔한 계략 취소 → 쇄도 없음");
            }

            // 질서와 혼돈(14018) — 퀵실버 + 스칼렛 위치 동료
            {
                Game g = SurgeCancelGame(ui, "quicksilver");
                Card ally = g.NewCard("14002"); ally.Zone = Zone.Play; ally.MaxHp = ally.Def.Hp; g.Play.Add(ally);
                Card c = g.NewCard("14018"); c.Zone = Zone.Hand; g.Hand.Add(c);
                Check(SurgeCancelReveal(ui, g, true) == 0, "14018 질서와 혼돈 취소 → 쇄도 없음");
            }

            // 텔레파시 암시(41007) — 사일록 히어로
            {
                Game g = SurgeCancelGame(ui, "psylocke");
                Card c = g.NewCard("41007"); c.Zone = Zone.Hand; g.Hand.Add(c);
                Check(SurgeCancelReveal(ui, g, true) == 0, "41007 텔레파시 암시 취소 → 쇄도 없음");
            }

            // 네가소닉(44044) — 플레이 영역 동료
            {
                Game g = SurgeCancelGame(ui, "spider-man");
                Card ally = g.NewCard("44044"); ally.Zone = Zone.Play; ally.MaxHp = ally.Def.Hp; g.Play.Add(ally);
                Check(SurgeCancelReveal(ui, g, true) == 0, "44044 네가소닉 취소 → 쇄도 없음");
            }

            // 거미 찌리릿(31020) — 플레이 영역 업그레이드
            {
                Game g = SurgeCancelGame(ui, "spider-man");
                Card up = g.NewCard("31020"); up.Zone = Zone.Play; g.Play.Add(up);
                Check(SurgeCancelReveal(ui, g, true) == 0, "31020 거미 찌리릿 취소 → 쇄도 없음");
            }
        }
    }
}
