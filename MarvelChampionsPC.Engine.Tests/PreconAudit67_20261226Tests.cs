using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// 영웅 기본 덱 전수조사 구간 6~7 검수(2026-12-26).
    /// 마일스 모랄레스·노바·아이언하트·스파이더햄·SP//dr·콜로서스·
    /// 섀도우캣·사이클롭스·피닉스·울버린·스톰·갬빗 프리콘 구성은
    /// 실물과 일치(각 40장·고유 15장)해 entries 변경 없음.
    /// 사이클롭스 타 성향 3장은 엑스맨 동료 예외 범위 안이다.
    /// 확정 오류 2패턴 수정: 본문 근거 없는 maxOne 12장 제거,
    /// maxOne 필드 누락 4장(범위 밖 기록분 2장 포함) 추가.
    /// </summary>
    public static partial class Program
    {
        private static void PreconAudit67_20261226(StubUi ui)
        {
            Section("기본 덱 전수조사 구간6~7 2026-12-26 — 마일스 모랄레스~갬빗");

            var heroes = new[]
            {
                ("miles-morales", "miles-morales-justice", Faction.Justice),
                ("nova", "nova-aggression", Faction.Aggression),
                ("ironheart", "ironheart-leadership", Faction.Leadership),
                ("spider-ham", "spider-ham-justice", Faction.Justice),
                ("spdr", "spdr-protection", Faction.Protection),
                ("colossus", "colossus-protection", Faction.Protection),
                ("shadowcat", "shadowcat-aggression", Faction.Aggression),
                ("cyclops", "cyclops-leadership", Faction.Leadership),
                ("phoenix", "phoenix-justice", Faction.Justice),
                ("wolverine", "wolverine-aggression", Faction.Aggression),
                ("storm", "storm-leadership", Faction.Leadership),
                ("gambit", "gambit-justice", Faction.Justice),
            };

            foreach (var (key, deck, aspect) in heroes)
            {
                List<string> cards = CardDatabase.DeckCards(deck);
                Check(cards.Count == 40, deck + " 기본 덱 40장", cards.Count.ToString());
                int sig = cards.Count(c => CardDatabase.Get(c).Faction == Faction.Hero);
                Check(sig == 15, deck + " 고유 카드 15장", sig.ToString());

                // 성향 구성: 고유·주 성향·공용만 있다.
                // 사이클롭스만 예외로 타 성향 엑스맨 동료를 넣을 수 있다.
                var off = cards.Distinct().Where(c =>
                {
                    CardDef d = CardDatabase.Get(c);
                    if (d.Faction == Faction.Hero || d.Faction == aspect
                        || d.Faction == Faction.Basic) return false;
                    return !(key == "cyclops" && d.Kind == CardType.Ally
                        && (d.Traits ?? "").Contains("X-Men"));
                }).ToList();
                Check(off.Count == 0, deck + " 타 성향 카드 없음(사이클롭스 엑스맨 동료 예외)",
                    string.Join(",", off));

                var def = new DeckDefinition { Name = "프리콘", HeroKey = key };
                def.AspectKey = DeckDefinition.AspectKeyOf(aspect);
                foreach (var g in cards.Where(c => CardDatabase.Get(c).Faction != Faction.Hero)
                             .GroupBy(c => c))
                    def.Cards.Add(new DeckEntry(g.Key, g.Count()));
                DeckCheck chk = DeckRules.Check(def);
                Check(chk.Valid && chk.Total == 40, deck + " DeckRules.Check 통과 40장",
                    string.Join(" / ", chk.Problems));

                HeroDeckInfo info = CardDatabase.HeroDeck(key);
                Check(info != null && !cards.Contains(info.Obligation)
                        && !cards.Contains(info.NemesisMinion)
                        && !cards.Contains(info.NemesisScheme),
                    deck + " 의무·네메시스 덱 밖", "");
                Check(info != null && DeckDefinition.AspectFromKey(info.Faction) == aspect,
                    key + " 성향 표기 변환 " + aspect, info?.Faction ?? "null");
            }

            // 사이클롭스 타 성향 카드는 엑스맨 동료 3장뿐이다.
            List<string> cyclops = CardDatabase.DeckCards("cyclops-leadership");
            Check(cyclops.Count(c => c == "33012") == 1
                    && cyclops.Count(c => c == "33013") == 1
                    && cyclops.Count(c => c == "33014") == 1,
                "사이클롭스 타 성향 엑스맨 동료 33012·33013·33014 각 1장", "");

            // 확정 오류 수정 1: 본문 근거 없는 maxOne 제거(에너지/천재/힘 재판 12장).
            // 본문은 "Max 1 per deck."뿐이고 덱당 1장 제한은 그대로다.
            foreach (string code in new[]
            {
                "32022", "32023", "32024", "32052", "32053", "32054",
                "33024", "33025", "33026", "34025", "34026", "34027",
            })
            {
                CardDef d = CardDatabase.Get(code);
                Check(!d.MaxOnePerPlayer && d.DeckLimit == 1,
                    code + " " + d.En + " maxOne 없음·덱당 1장 유지", "");
            }

            // 확정 오류 수정 2: 본문 "Max 1 per player"인 네 장에 maxOne 필드가 있다.
            // 34024·36026은 이 구간, 04016·05023은 범위 밖 기록분이다.
            foreach (string code in new[] { "34024", "36026", "04016", "05023" })
            {
                CardDef d = CardDatabase.Get(code);
                Check(d.MaxOnePerPlayer && !d.MaxOneFromText,
                    code + " " + d.En + " maxOne 필드 있음", "");
            }

            // 셋업에서 따로 놓는 카드는 덱 밖에 있다.
            foreach (var (deck, code) in new[]
            {
                ("spdr-protection", "31001b"), ("spdr-protection", "31002b"),
                ("shadowcat-aggression", "32031a"), ("shadowcat-aggression", "32031b"),
                ("phoenix-justice", "34002a"), ("phoenix-justice", "34002b"),
                ("wolverine-aggression", "35002"),
                ("storm-leadership", "36002"), ("storm-leadership", "36003"),
                ("storm-leadership", "36004"), ("storm-leadership", "36005"),
            })
                Check(!CardDatabase.DeckCards(deck).Contains(code),
                    code + " 셋업 별도 카드는 " + deck + " 덱 밖", "");

            // 팀업 카드는 각 덱에 정확히 1장(Max 1 per deck)이고 영웅 조건을 충족한다.
            foreach (var (deck, hero, code) in new[]
            {
                ("miles-morales-justice", "miles-morales", "27050"),
                ("colossus-protection", "colossus", "32021"),
                ("shadowcat-aggression", "shadowcat", "32050"),
                ("cyclops-leadership", "cyclops", "33023"),
                ("phoenix-justice", "phoenix", "34023"),
                ("wolverine-aggression", "wolverine", "35023"),
                ("gambit-justice", "gambit", "37019"),
            })
            {
                Check(CardDatabase.DeckCards(deck).Count(c => c == code) == 1,
                    deck + " 팀업 " + code + " 1장", "");
                Check(DeckRules.TeamUpHeroMatches(hero, code),
                    hero + " 팀업 " + code + " 조건 충족", "");
            }

            // 제한(Restricted) 집계 고정(덱 장수 제한 아님, 이 구간은 전부 0장).
            foreach (var (_, deck, _) in heroes)
                Check(CardDatabase.DeckCards(deck).Count(c => CardDatabase.Get(c).Restricted) == 0,
                    deck + " 제한 카드 0장", "");
        }
    }
}
