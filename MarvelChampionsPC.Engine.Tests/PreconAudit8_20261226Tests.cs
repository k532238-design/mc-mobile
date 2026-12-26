using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// 영웅 기본 덱 전수조사 구간 8 검수(2026-12-26).
    /// 로그·케이블·도미노·사일록·엔젤·X-23 프리콘 구성은 실물과
    /// 일치(각 40장·고유 15장)해 entries 변경 없음.
    /// 케이블·도미노는 NeXt Evolution 룰북 스타터 목록과 카드 단위 일치
    /// (케이블 타 성향 플레이어 부가 음모 2장은 덱 빌딩 예외 범위).
    /// 영웅 팩 4명은 팩 수록 순서 복원 일치(로그 접촉 38002·사일록
    /// 사이-나이프/카타나 41002a/b·X-23 발톱 43002는 셋업 별도라 덱 밖).
    /// 확정 오류 2패턴 수정: maxOne 필드 누락 3장 추가,
    /// 본문 근거 없는 maxOne 2장 제거.
    /// </summary>
    public static partial class Program
    {
        private static void PreconAudit8_20261226(StubUi ui)
        {
            Section("기본 덱 전수조사 구간8 2026-12-26 — 로그·케이블·도미노·사일록·엔젤·X-23");

            var heroes = new[]
            {
                ("rogue", "rogue-protection", Faction.Protection),
                ("cable", "cable-leadership", Faction.Leadership),
                ("domino", "domino-justice", Faction.Justice),
                ("psylocke", "psylocke-justice", Faction.Justice),
                ("angel", "angel-protection", Faction.Protection),
                ("x23", "x23-aggression", Faction.Aggression),
            };

            // 여섯 덱 모두 40장, 고유(hero 성향) 15장, 덱 빌딩 규칙 통과.
            foreach (var (key, deck, aspect) in heroes)
            {
                List<string> cards = CardDatabase.DeckCards(deck);
                Check(cards.Count == 40, deck + " 기본 덱 40장", cards.Count.ToString());
                int sig = cards.Count(c => CardDatabase.Get(c).Faction == Faction.Hero);
                Check(sig == 15, deck + " 고유 카드 15장", sig.ToString());

                // 성향 구성: 고유·주 성향·공용만 있다.
                // 케이블만 예외로 타 성향 플레이어 부가 음모를 넣을 수 있다.
                var off = cards.Distinct().Where(c =>
                {
                    CardDef d = CardDatabase.Get(c);
                    if (d.Faction == Faction.Hero || d.Faction == aspect
                        || d.Faction == Faction.Basic) return false;
                    return !(key == "cable" && d.Kind == CardType.PlayerSideScheme);
                }).ToList();
                Check(off.Count == 0, deck + " 타 성향 카드 없음(케이블 부가 음모 예외)",
                    string.Join(",", off));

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

            // 케이블 타 성향 카드는 공격·보호 플레이어 부가 음모 각 1장뿐이다.
            List<string> cable = CardDatabase.DeckCards("cable-leadership");
            Check(cable.Count(c => c == "40019") == 1 && cable.Count(c => c == "40020") == 1,
                "케이블 타 성향 부가 음모 40019·40020 각 1장", "");

            // 확정 오류 수정 1: 본문 "Max 1 per player"인 세 장에 maxOne 필드가 있다.
            // (필드가 없으면 엔진이 본문에서 파생해 MaxOneFromText가 켜진다.)
            foreach (string code in new[] { "38013", "43019", "43027" })
            {
                CardDef d = CardDatabase.Get(code);
                Check(d.MaxOnePerPlayer && !d.MaxOneFromText,
                    code + " " + d.En + " maxOne 필드 있음", "");
            }

            // 확정 오류 수정 2: 본문 근거 없는 maxOne 제거.
            // 40022는 팀 카드 제한(Max 1 [[TEAM]] card per player)이 따로 검사되고,
            // 40023은 고유 카드일 뿐 플레이어당 1장 문구가 없다.
            Check(!CardDatabase.Get("40022").MaxOnePerPlayer
                    && Game.IsTeamCard(CardDatabase.Get("40022")),
                "40022 언캐니 엑스포스 maxOne 없음·팀 카드 판정 유지", "");
            Check(!CardDatabase.Get("40023").MaxOnePerPlayer
                    && CardDatabase.Get("40023").Unique,
                "40023 임무 지휘관 maxOne 없음·고유 유지", "");

            // 셋업에서 따로 놓는 카드는 덱 밖에 있다.
            Check(!CardDatabase.DeckCards("rogue-protection").Contains("38002"),
                "38002 접촉(셋업 별도)은 덱 밖", "");
            Check(!CardDatabase.DeckCards("psylocke-justice").Contains("41002a")
                    && !CardDatabase.DeckCards("psylocke-justice").Contains("41002b"),
                "41002a/b 사이-나이프·카타나(영속 셋업)는 덱 밖", "");
            Check(!CardDatabase.DeckCards("x23-aggression").Contains("43002"),
                "43002 X-23의 발톱(영속 셋업)은 덱 밖", "");

            // 팀업 카드는 각 덱에 정확히 1장(Max 1 per deck)이고 영웅 조건을 충족한다.
            foreach (var (deck, hero, code) in new[]
            {
                ("rogue-protection", "rogue", "38020"),       // 미녀와 도둑(갬빗·로그)
                ("cable-leadership", "cable", "40026"),       // 프레너미즈(케이블·데드풀)
                ("psylocke-justice", "psylocke", "41020"),    // 비상하는 마음(엔젤·사일록)
                ("angel-protection", "angel", "42021"),       // 비상하는 마음 재판본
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
                ("rogue-protection", 0), ("cable-leadership", 2),
                ("domino-justice", 2), ("psylocke-justice", 0),
                ("angel-protection", 0), ("x23-aggression", 0),
            })
                Check(CardDatabase.DeckCards(deck).Count(c => CardDatabase.Get(c).Restricted) == n,
                    deck + " 제한 카드 " + n + "장", "");
        }
    }
}
