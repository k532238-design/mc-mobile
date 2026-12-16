using System;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// 웨이브11 외부 감사(v3.16.32 기준) 검증 회귀.
    /// §1-1 60113a 인당 위협, §1-5 60210 승리 -1, §2-1 자원, §2-2 textEn.
    /// (§1-2 부스트·§1-4 베티는 자체 검수에서 이미 수정돼 데이터만 확인)
    /// </summary>
    public static partial class Program
    {
        private static void V31643Wave11ExternalAudit(StubUi ui)
        {
            Section("웨이브11 외부 감사 — 신뢰 구축 인당 위협·메리 승리 -1·자원·textEn");

            Game g = NewSetup(ui, "crossbones", Difficulty.Normal, "hydra_assault", "echo");
            Card trust = g.NewCard("60113a");
            Check(g.SideSchemeBaseThreat(trust) == 8 * g.PlayerCount,
                "60113a 신뢰 구축 시작 위협은 8[per_hero]",
                g.SideSchemeBaseThreat(trust).ToString());
            Check(CardDatabase.Get("62030").Boost == 2 && CardDatabase.Get("62032").Boost == 2,
                "62030·62032 부스트 아이콘 2 (자체 검수 수정 유지)");
            Check(CardDatabase.Get("60153").Res.Contains("mental")
                && CardDatabase.Get("60154").Res.Contains("mental")
                && CardDatabase.Get("60155").Res.Contains("mental")
                && CardDatabase.Get("60156").Res.Contains("mental")
                && CardDatabase.Get("60210a").Res.Contains("mental")
                && CardDatabase.Get("60210b").Res.Contains("physical"),
                "60153~56·60210a/b 자원 아이콘 복원");
            Check((CardDatabase.Get("60035").TextEn ?? "").Contains("gains piercing")
                && (CardDatabase.Get("60062").TextEn ?? "").Contains("reveal this scheme"),
                "60035·60062 textEn ★Boost 문단 존재");

            // 60210a 격파 → 승리 영역 (캠페인 MaryDefeated 기록 전제)
            Card mary = g.NewCard("60210a");
            mary.Zone = Zone.Play;
            mary.Owner = g.Active;
            g.Play.Add(mary);
            g.DefeatAlly(mary);
            Check(g.VictoryDisplay.Contains(mary) && mary.Zone == Zone.Victory,
                "60210a 타이포이드 메리 격파 시 승리 영역으로 간다 (승리 -1)");
        }
    }
}
