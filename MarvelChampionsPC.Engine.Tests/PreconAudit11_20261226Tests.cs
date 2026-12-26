using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// 영웅 기본 덱 전수조사 구간 11 검수(2026-12-26).
    /// 윈터 솔저·티그라·헐클링·원더맨·헤라클레스·데어데블 프리콘 구성은
    /// 실물과 일치(각 40장·고유 15장)해 entries·데이터 변경 없음.
    /// 티그라·헐클링은 Civil War 룰북, 데어데블은 Fear No Evil 룰북
    /// 스타터 목록과 카드 단위 일치. 영웅 팩 3명은 팩 수록 순서 복원 일치.
    /// </summary>
    public static partial class Program
    {
        private static void PreconAudit11_20261226(StubUi ui)
        {
            Section("기본 덱 전수조사 구간11 2026-12-26 — 윈터 솔저·티그라·헐클링·원더맨·헤라클레스·데어데블");

            // 여섯 덱 모두 40장, 고유(hero 성향) 15장 고정.
            foreach (string deck in new[]
            {
                "winter-soldier-aggression", "tigra-aggression", "hulkling-protection",
                "wonder-man-justice", "hercules-leadership", "daredevil-justice",
            })
            {
                List<string> cards = CardDatabase.DeckCards(deck);
                Check(cards.Count == 40, deck + " 기본 덱 40장", cards.Count.ToString());
                int sig = cards.Count(c => CardDatabase.Get(c).Faction == Faction.Hero);
                Check(sig == 15, deck + " 고유 카드 15장", sig.ToString());
            }

            // 셋업/Permanent·별도 덱 카드는 기본 덱 밖에 있다.
            Check(!CardDatabase.DeckCards("wonder-man-justice").Contains("58002"),
                "58002 Ionic Physiology(Permanent 셋업)는 덱 밖", "");
            foreach (string side in new[] { "59002", "59003", "59004", "59005", "59006", "59007" })
                Check(!CardDatabase.DeckCards("hercules-leadership").Contains(side),
                    side + " 과업/선물 덱 카드는 덱 밖", "");
            foreach (string sense in new[] { "60002", "60003", "60004", "60005", "60006" })
                Check(!CardDatabase.DeckCards("daredevil-justice").Contains(sense),
                    sense + " 감각 덱 카드는 덱 밖", "");

            // 팀업 카드는 각 덱에 정확히 1장(Max 1 per deck).
            foreach (var (deck, code) in new[]
            {
                ("winter-soldier-aggression", "54022"), ("winter-soldier-aggression", "54023"),
                ("hercules-leadership", "59026"), ("daredevil-justice", "60031"),
            })
                Check(CardDatabase.DeckCards(deck).Count(c => c == code) == 1,
                    deck + " 팀업 " + code + " 1장", "");

            // 원더맨 예외: 타 성향 카드는 전부 [에너지] 자원 이벤트뿐이다.
            foreach (string code in CardDatabase.DeckCards("wonder-man-justice").Distinct())
            {
                CardDef d = CardDatabase.Get(code);
                if (d.Faction == Faction.Hero || d.Faction == Faction.Justice || d.Faction == Faction.Basic)
                    continue;
                Check(d.Kind == CardType.Event && d.Res.Contains("energy"),
                    "원더맨 타 성향 " + code + " " + d.En + "은 에너지 이벤트", d.FactionName + "/" + d.TypeName);
            }

            // 제한(Restricted) 집계 고정(덱 장수 제한 아님).
            foreach (var (deck, n) in new[]
            {
                ("winter-soldier-aggression", 1), ("tigra-aggression", 0),
                ("hulkling-protection", 1), ("wonder-man-justice", 0),
                ("hercules-leadership", 1), ("daredevil-justice", 1),
            })
                Check(CardDatabase.DeckCards(deck).Count(c => CardDatabase.Get(c).Restricted) == n,
                    deck + " 제한 카드 " + n + "장", "");

            // herodecks 성향 표기가 AspectFromKey로 정상 변환된다.
            foreach (var (key, faction) in new[]
            {
                ("winter-soldier", Faction.Aggression), ("tigra", Faction.Aggression),
                ("hulkling", Faction.Protection), ("wonder-man", Faction.Justice),
                ("hercules", Faction.Leadership), ("daredevil", Faction.Justice),
            })
            {
                HeroDeckInfo info = CardDatabase.HeroDeck(key);
                Check(info != null && DeckDefinition.AspectFromKey(info.Faction) == faction,
                    key + " 성향 표기 변환 " + faction, info?.Faction ?? "null");
            }
        }
    }
}
