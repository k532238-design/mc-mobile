using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// 영웅 기본 덱 전수조사 구간 1~3 검수(2026-12-26).
    /// 코어 스타터 5명은 실물 Learn to Play 프리콘(고유 15 + 성향 14 + 공용 11),
    /// 그루트는 Galaxy's Most Wanted 룰북 프리콘(능숙한 집중 3장, 부스터 부츠 없음).
    /// </summary>
    public static partial class Program
    {
        private static void PreconAudit1_20261226(StubUi ui)
        {
            Section("기본 덱 전수조사 구간1~3 2026-12-26 — 코어 스타터·그루트 프리콘");

            void Expect(string deck, params (string code, int n)[] expected)
            {
                List<string> cards = CardDatabase.DeckCards(deck);
                Check(cards.Count == 40, deck + " 기본 덱 40장", cards.Count.ToString());
                foreach (var (code, n) in expected)
                    Check(cards.Count(c => c == code) == n,
                        deck + " " + code + " " + n + "장",
                        cards.Count(c => c == code).ToString());
            }

            Expect("spider-man-justice",
                ("01060", 2), ("01061", 2), ("01063", 2), ("01085", 1), ("01087", 1), ("01093", 1));
            Expect("captain-marvel-leadership",
                ("01069", 2), ("01070", 2), ("01071", 2), ("01074", 2),
                ("01085", 1), ("01086", 1), ("01087", 1), ("01093", 1));
            Expect("she-hulk-aggression",
                ("01050", 1), ("01053", 2), ("01056", 2), ("01085", 1),
                ("01086", 1), ("01087", 1), ("01091", 1), ("01093", 1));
            Expect("iron-man-aggression",
                ("01052", 2), ("01056", 2), ("01085", 1), ("01086", 1),
                ("01087", 1), ("01092", 1), ("01093", 1));
            Expect("black-panther-protection",
                ("01082", 2), ("01085", 1), ("01086", 1), ("01087", 1), ("01091", 1), ("01092", 1));
            Expect("groot-protection", ("16024", 3), ("16052", 0));

            // 구간 2 확정 6(팀업 표 블랙 위도우 키)은 듀오 봇 준비 때 이미 수정됨 — 재확인.
            Check(DeckRules.TeamUpHeroMatches("bwid", "54023"),
                "겨울, 과부, 병사, 스파이(54023) — 블랙 위도우(bwid) 덱에 넣을 수 있다");
        }
    }
}
