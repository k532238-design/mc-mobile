using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// 영웅 기본 덱 전수조사 구간 10 검수(2026-12-26).
    /// 매그니토·마리아 힐·닉 퓨리·블랙 팬서(슈리)·실크·팔콘 프리콘 구성은
    /// 실물과 일치(각 40장·고유 15장)해 entries 변경 없음.
    /// 마리아 힐·닉 퓨리는 Agents of S.H.I.E.L.D. 룰북 스타터 목록과
    /// 카드 단위 일치. 영웅 팩 4명은 팩 수록 순서 복원 일치.
    /// 확정 오류 1패턴 수정: 49016·49023·49037 maxOne 필드 누락.
    /// </summary>
    public static partial class Program
    {
        private static void PreconAudit10_20261226(StubUi ui)
        {
            Section("기본 덱 전수조사 구간10 2026-12-26 — 매그니토·마리아 힐·닉 퓨리·블랙 팬서(슈리)·실크·팔콘");

            // 여섯 덱 모두 40장, 고유(hero 성향) 15장 고정.
            foreach (string deck in new[]
            {
                "magneto-leadership", "maria-hill-leadership", "nick-fury-justice",
                "black-panther-shuri-justice", "silk-protection", "falcon-leadership",
            })
            {
                List<string> cards = CardDatabase.DeckCards(deck);
                Check(cards.Count == 40, deck + " 기본 덱 40장", cards.Count.ToString());
                int sig = cards.Count(c => CardDatabase.Get(c).Faction == Faction.Hero);
                Check(sig == 15, deck + " 고유 카드 15장", sig.ToString());
            }

            // 확정 오류 수정: 본문 "Max 1 per player"인 세 장에 maxOne 필드가 있다.
            // (필드가 없으면 엔진이 본문에서 파생해 MaxOneFromText가 켜진다.)
            foreach (string code in new[] { "49016", "49023", "49037" })
            {
                CardDef d = CardDatabase.Get(code);
                Check(d.MaxOnePerPlayer && !d.MaxOneFromText,
                    code + " " + d.En + " maxOne 필드 있음", "");
            }

            // 마리아 힐 예외: 타 성향 카드는 S.H.I.E.L.D. 서포트 정확히 3종뿐이다.
            List<string> mariaOff = CardDatabase.DeckCards("maria-hill-leadership")
                .Distinct()
                .Where(c =>
                {
                    Faction f = CardDatabase.Get(c).Faction;
                    return f != Faction.Hero && f != Faction.Leadership && f != Faction.Basic;
                })
                .ToList();
            Check(mariaOff.Count == 3, "마리아 힐 타 성향 S.H.I.E.L.D. 서포트 3종",
                string.Join(",", mariaOff));
            foreach (string code in mariaOff)
            {
                CardDef d = CardDatabase.Get(code);
                Check(d.Kind == CardType.Support && (d.Traits ?? "").Contains("S.H.I.E.L.D."),
                    "마리아 힐 타 성향 " + code + " " + d.En + "은 S.H.I.E.L.D. 서포트",
                    d.TypeName + "/" + d.Traits);
            }

            // 닉 퓨리 슈트 형태(Permanent 셋업)는 기본 덱 밖에 있다.
            foreach (string suit in new[] { "50035a", "50035b" })
                Check(!CardDatabase.DeckCards("nick-fury-justice").Contains(suit),
                    suit + " 슈트 형태(Permanent 셋업)는 덱 밖", "");

            // 닉 퓨리 시니어(50054)는 아이덴티티 닉 퓨리와 고유 매칭되지 않는다.
            Check(CardDatabase.DeckCards("nick-fury-justice").Contains("50054"),
                "50054 Nick Fury, Sr. 기본 덱 포함", "");
            Check(!DeckRules.UniqueMatches("Nick Fury", "", "Nick Fury",
                    CardDatabase.Get("50054").En, CardDatabase.Get("50054").Subname, ""),
                "50054는 닉 퓨리 아이덴티티와 고유 비매칭", "");

            // 연결(Linked) 카드는 기본 덱 밖에 있다.
            foreach (var (deck, code) in new[]
            {
                ("magneto-leadership", "49033"), ("magneto-leadership", "49034"),
                ("magneto-leadership", "49035"), ("magneto-leadership", "49036"),
                ("black-panther-shuri-justice", "51036"), ("falcon-leadership", "53034"),
            })
                Check(!CardDatabase.DeckCards(deck).Contains(code),
                    deck + " 연결 카드 " + code + "는 덱 밖", "");

            // 팀업 카드는 각 덱에 정확히 1장(Max 1 per deck)이고 영웅 조건을 충족한다.
            foreach (var (deck, hero, code) in new[]
            {
                ("maria-hill-leadership", "maria-hill", "50024"),
                ("nick-fury-justice", "nick-fury", "50024"),
                ("black-panther-shuri-justice", "black-panther-shuri", "51025"),
                ("silk-protection", "silk", "52024"),
            })
            {
                Check(CardDatabase.DeckCards(deck).Count(c => c == code) == 1,
                    deck + " 팀업 " + code + " 1장", "");
                Check(DeckRules.TeamUpHeroMatches(hero, code),
                    hero + " 팀업 " + code + " 조건 충족", "");
            }

            // 제한(Restricted) 집계 고정(덱 장수 제한 아님).
            foreach (var (deck, n) in new[]
            {
                ("magneto-leadership", 0), ("maria-hill-leadership", 0),
                ("nick-fury-justice", 0), ("black-panther-shuri-justice", 3),
                ("silk-protection", 3), ("falcon-leadership", 0),
            })
                Check(CardDatabase.DeckCards(deck).Count(c => CardDatabase.Get(c).Restricted) == n,
                    deck + " 제한 카드 " + n + "장", "");

            // herodecks 성향 표기가 AspectFromKey로 정상 변환된다.
            foreach (var (key, faction) in new[]
            {
                ("magneto", Faction.Leadership), ("maria-hill", Faction.Leadership),
                ("nick-fury", Faction.Justice), ("black-panther-shuri", Faction.Justice),
                ("silk", Faction.Protection), ("falcon", Faction.Leadership),
            })
            {
                HeroDeckInfo info = CardDatabase.HeroDeck(key);
                Check(info != null && DeckDefinition.AspectFromKey(info.Faction) == faction,
                    key + " 성향 표기 변환 " + faction, info?.Faction ?? "null");
            }
        }
    }
}
