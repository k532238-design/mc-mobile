using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    public static partial class Program
    {
        // 자원 지불 선택 순서대로 버리기(2026-12-24) — 마지막으로 고른 카드가 버린 더미 맨 위.
        // PC·모바일 UI가 선택 순서를 보존해 Used 순서로 넘기고, 엔진은 그 순서대로 버린다.
        private static void PayOrder20261224(StubUi ui)
        {
            Section("자원 지불 선택 순서대로 버리기 (2026-12-24)");
            ui.MultiChooser = null; ui.PayOverride = null; ui.Chooser = p => 0;

            // 손패 A-B-C에서 C, A 순으로 골라 지불하면 맨 위는 마지막 선택 A
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider_man", 24);
                Card a = g.Hand[0], b = g.Hand[1], c = g.Hand[2];
                var pay = new PaymentResult();
                pay.Used.Add(new ResourceOption { Card = c, Source = "hand" });
                pay.Used.Add(new ResourceOption { Card = a, Source = "hand" });
                g.ApplyPayment(pay, 2);
                Check(g.Discard.Count >= 2
                      && g.Discard[g.Discard.Count - 1] == a
                      && g.Discard[g.Discard.Count - 2] == c
                      && g.Hand.Contains(b),
                    "C,A 순 지불 — 버린 더미 맨 위는 마지막 선택 A");
            }

            // A, C 순이면 맨 위는 C (손패 순서와 무관하게 선택 순서)
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider_man", 24);
                Card a = g.Hand[0], c = g.Hand[2];
                var pay = new PaymentResult();
                pay.Used.Add(new ResourceOption { Card = a, Source = "hand" });
                pay.Used.Add(new ResourceOption { Card = c, Source = "hand" });
                g.ApplyPayment(pay, 2);
                Check(g.Discard[g.Discard.Count - 1] == c
                      && g.Discard[g.Discard.Count - 2] == a,
                    "A,C 순 지불 — 버린 더미 맨 위는 마지막 선택 C");
            }
        }
    }
}
