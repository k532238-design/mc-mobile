using System;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    public static partial class Program
    {
        private static void CoreAuditSection19ApproxKeep20261224(StubUi ui)
        {
            Section("전수조사 구간19 근사 킵 (2026-12-24)");
            ui.MultiChooser = null; ui.PayOverride = null;
            ui.Chooser = p => { for (int i = 0; i < p.Options.Count; i++) if (p.Options[i].Enabled) return i; return p.Cancelable ? -1 : 0; };

            // A1 Elite: 다른 Elite 하수인이 있으면 진입 불가
            {
                Game g = NewGame(ui);
                Card first = g.NewCard("21027"); g.PutMinion(first, false);
                Card second = g.NewCard("21027"); g.PutMinion(second, false);
                Check(g.Minions.Count(m => m.Def.Code == "21027") == 1, "A1 Elite 중복 진입 차단");
            }
            // A2 Soul World: 확인 창에서 거절하면 카운터 없음, 수락하면 +1
            {
                Game g = NewGame(ui);
                PutPlay(g, "21033");
                Card soul = g.Play.First(c => c.Def.Code == "21033");
                ui.Chooser = p => -1;
                g.MtsAfterDeckReset(g.Active);
                Check(soul.Counters == 0, "A2 소울 월드 거절 시 카운터 없음");
                ui.Chooser = p => 0;
                g.MtsAfterDeckReset(g.Active);
                Check(soul.Counters == 1, "A2 소울 월드 수락 시 카운터 +1");
            }
            // A5 단결: 동료 0명에서도 자원 선택지 유지(사용자 정정)
            {
                Game g = NewGame(ui);
                Card bt = g.NewCard("21018"); bt.Zone = Zone.Hand; g.Hand.Add(bt);
                var opts = g.BuildPaymentOptions(null);
                Check(opts.Any(o => o.Card == bt), "A5 단결 동료 0명에서도 선택지 유지");
            }
        }
    }
}
