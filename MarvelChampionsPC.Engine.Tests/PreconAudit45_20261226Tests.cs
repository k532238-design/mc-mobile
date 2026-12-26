using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// 영웅 기본 덱 전수조사 구간 4~5 검수(2026-12-26).
    /// 로켓·가모라·네뷸라 프리콘을 실물 구성으로 수정, 발키리는 판단 1건 현행 유지.
    /// </summary>
    public static partial class Program
    {
        private static void PreconAudit45_20261226(StubUi ui)
        {
            Section("기본 덱 전수조사 구간4~5 2026-12-26 — 로켓·가모라·네뷸라 프리콘");

            void Expect(string deck, params (string code, int n)[] expected)
            {
                List<string> cards = CardDatabase.DeckCards(deck);
                Check(cards.Count == 40, deck + " 기본 덱 40장", cards.Count.ToString());
                foreach (var (code, n) in expected)
                    Check(cards.Count(c => c == code) == n,
                        deck + " " + code + " " + n + "장",
                        cards.Count(c => c == code).ToString());
            }

            // 확정 8: GMW 룰북 프리콘 — 부스터 부츠 3장, 능숙한 집중 없음.
            Expect("rocket-aggression", ("16052", 3), ("16024", 0), ("16048", 1));
            // 확정 9: 디바이더 덱리스트 — 타 성향 이벤트 6장(선제타·가로막기 각 3장).
            Expect("gamora-aggression",
                ("18015", 3), ("18016", 3), ("01052", 0), ("18032", 0));
            // 확정 10: 타노스의 딸들 Max 1, 빠진 1장은 정의의 힘 2장째.
            Expect("nebula-justice", ("22022", 1), ("22017", 2));
            Check(CardDatabase.Get("22017").Qty == 2,
                "22017 정의의 힘 팩 수록 장수 qty 2",
                CardDatabase.Get("22017").Qty.ToString());
            // 판단 1: 발키리 25022 출처 충돌 — 현행(디바이더 앞 실물 카드, 2장·40장) 유지.
            Expect("valkyrie-aggression", ("25022", 2), ("25002", 0));
        }
    }
}
