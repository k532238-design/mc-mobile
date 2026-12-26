using System.Linq;
using System.Text.Json.Nodes;
using MarvelChampionsPC.Engine;
using MarvelChampionsPC.Mobile.Bridge;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// 2026-12-26 플레이매트 보기 중 버린 더미 열람.
    /// 모바일 스냅샷이 버린 조우 카드 목록(공개 정보)을 실어 보내 조우 칩으로
    /// 버린 더미처럼 나열할 수 있게 한다. 보기 상태 클릭 허용·목록 닫기 복귀는
    /// app.js 쪽 동작이라 여기서는 스냅샷 데이터만 검증한다.
    /// </summary>
    public static partial class Program
    {
        private static void PeekPile20261226(StubUi ui)
        {
            Section("플레이매트 보기 중 버린 더미 열람 (2026-12-26)");

            Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 61227);
            g.EncounterDiscard.Clear();
            Card enc = g.NewCard("01100");
            enc.Zone = Zone.EncounterDiscard;
            g.EncounterDiscard.Add(enc);

            JsonObject snap = BoardSnapshot.Build(g, 0, false);
            var cards = snap["encounterDiscardCards"] as JsonArray;
            Check(cards != null && cards.Count == 1,
                "스냅샷에 버린 조우 카드 목록이 실린다");
            Check(cards != null && cards.Count == 1 &&
                  cards[0]["code"]?.GetValue<string>() == "01100",
                "버린 조우 카드 코드가 그대로 실린다");
            Check(snap["encounterDiscard"] != null && snap["encounterDiscard"].GetValue<int>() == 1,
                "기존 버린 조우 장수 표시도 유지된다");
        }
    }
}
