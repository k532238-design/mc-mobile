using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// 영웅 기본 덱 전수조사 구간 9 검수(2026-12-26).
    /// 데드풀·아이스맨·비숍·매직·주빌리·나이트크롤러 프리콘 구성은
    /// 실물과 일치(각 40장·고유 15장)해 entries 변경 없음.
    /// 비숍·매직은 Age of Apocalypse 룰북 스타터 목록과 카드 단위 일치.
    /// 영웅 팩 4명은 팩 수록 순서 복원 일치(주빌리 팀업 47022는 팩 수록
    /// 2장 중 덱 1장, 아이스맨 동상 46002 6장은 셋업 별도라 덱 밖).
    /// 확정 오류 1패턴 수정: maxOne 필드 누락 7장.
    /// </summary>
    public static partial class Program
    {
        private static void PreconAudit9_20261226(StubUi ui)
        {
            Section("기본 덱 전수조사 구간9 2026-12-26 — 데드풀·아이스맨·비숍·매직·주빌리·나이트크롤러");

            var heroes = new[]
            {
                ("deadpool", "deadpool-pool", Faction.Pool),
                ("iceman", "iceman-aggression", Faction.Aggression),
                ("bishop", "bishop-leadership", Faction.Leadership),
                ("magik", "magik-aggression", Faction.Aggression),
                ("jubilee", "jubilee-justice", Faction.Justice),
                ("ncrawler", "ncrawler-protection", Faction.Protection),
            };

            // 여섯 덱 모두 40장, 고유(hero 성향) 15장, 덱 빌딩 규칙 통과.
            foreach (var (key, deck, aspect) in heroes)
            {
                List<string> cards = CardDatabase.DeckCards(deck);
                Check(cards.Count == 40, deck + " 기본 덱 40장", cards.Count.ToString());
                int sig = cards.Count(c => CardDatabase.Get(c).Faction == Faction.Hero);
                Check(sig == 15, deck + " 고유 카드 15장", sig.ToString());

                // 성향 구성: 고유·주 성향·공용만 있다(데드풀은 Pool+공용).
                var off = cards.Distinct().Where(c =>
                {
                    Faction f = CardDatabase.Get(c).Faction;
                    return f != Faction.Hero && f != aspect && f != Faction.Basic;
                }).ToList();
                Check(off.Count == 0, deck + " 타 성향 카드 없음", string.Join(",", off));

                // DeckRules.Check: 고유 15장을 빼고 성향·공용 항목만 담는다.
                var def = new DeckDefinition { Name = "프리콘", HeroKey = key };
                def.AspectKey = DeckDefinition.AspectKeyOf(aspect);
                foreach (var g in cards.Where(c => CardDatabase.Get(c).Faction != Faction.Hero)
                             .GroupBy(c => c))
                    def.Cards.Add(new DeckEntry(g.Key, g.Count()));
                DeckCheck chk = DeckRules.Check(def);
                Check(chk.Valid && chk.Total == 40, deck + " DeckRules.Check 통과 40장",
                    string.Join(" / ", chk.Problems));

                // 의무·네메시스 카드는 덱 밖에 있다.
                HeroDeckInfo info = CardDatabase.HeroDeck(key);
                Check(info != null && !cards.Contains(info.Obligation)
                        && !cards.Contains(info.NemesisMinion)
                        && !cards.Contains(info.NemesisScheme),
                    deck + " 의무·네메시스 덱 밖", "");

                // herodecks 성향 표기가 AspectFromKey로 정상 변환된다.
                Check(info != null && DeckDefinition.AspectFromKey(info.Faction) == aspect,
                    key + " 성향 표기 변환 " + aspect, info?.Faction ?? "null");
            }

            // 확정 오류 수정: 본문 "Max 1 per player"인 일곱 장에 maxOne 필드가 있다.
            // (필드가 없으면 엔진이 본문에서 파생해 MaxOneFromText가 켜진다.)
            foreach (string code in new[]
                     { "44029", "45013", "45043", "45044", "47013", "47020", "48014" })
            {
                CardDef d = CardDatabase.Get(code);
                Check(d.MaxOnePerPlayer && !d.MaxOneFromText,
                    code + " " + d.En + " maxOne 필드 있음", "");
            }

            // 아이스맨 동상(Frostbite) 46002 6장은 셋업에서 따로 빼 두는 카드라 덱 밖.
            Check(!CardDatabase.DeckCards("iceman-aggression").Contains("46002"),
                "46002 동상(셋업 별도)은 덱 밖", "");

            // 팀업 카드는 각 덱에 정확히 1장(Max 1 per deck)이고 영웅 조건을 충족한다.
            foreach (var (deck, hero, code) in new[]
            {
                ("deadpool-pool", "deadpool", "44031"),       // 프레너미즈(케이블·데드풀)
                ("jubilee-justice", "jubilee", "47022"),      // 뜻밖의 콤비(주빌리·울버린)
            })
            {
                Check(CardDatabase.DeckCards(deck).Count(c => c == code) == 1,
                    deck + " 팀업 " + code + " 1장", "");
                Check(DeckRules.TeamUpHeroMatches(hero, code),
                    hero + " 팀업 " + code + " 조건 충족", "");
            }

            // 주빌리 동명 고유 카드 a/b/c는 각 1장씩 합계 3장(자원 아이콘만 다름).
            foreach (string[] trio in new[]
            {
                new[] { "47007a", "47007b", "47007c" },
                new[] { "47008a", "47008b", "47008c" },
                new[] { "47010a", "47010b", "47010c" },
            })
                Check(trio.All(c => CardDatabase.DeckCards("jubilee-justice")
                        .Count(x => x == c) == 1),
                    "주빌리 " + CardDatabase.Get(trio[0]).En + " a/b/c 각 1장", "");

            // 제한(Restricted) 집계 고정(덱 장수 제한 아님).
            // 나이트크롤러 48004 커트의 커틀러스는 1장이지만 제한 2장으로 센다.
            foreach (var (deck, n) in new[]
            {
                ("deadpool-pool", 2), ("iceman-aggression", 0),
                ("bishop-leadership", 1), ("magik-aggression", 1),
                ("jubilee-justice", 0), ("ncrawler-protection", 1),
            })
                Check(CardDatabase.DeckCards(deck).Count(c => CardDatabase.Get(c).Restricted) == n,
                    deck + " 제한 카드 " + n + "장", "");
            Check(CardDatabase.Get("48004").Restricted
                    && CardDatabase.Get("44055").Restricted,
                "48004·44055 제한 2장 취급 카드 restricted 필드 있음", "");
        }
    }
}
