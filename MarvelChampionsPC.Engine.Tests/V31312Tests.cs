using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// v3.13.12 — 영웅 고유 세트(signature) 판정 정정.
    ///
    /// 원작 기준(RRG · 공식 팩 구성 · MarvelCDB card_set_code 대조):
    ///  · 영웅 고유 세트는 아이덴티티 카드(히어로/일상)와 의무 카드를 뺀 <b>15장</b>이다.
    ///  · 그중 게임 시작 때 미리 놓는 셋업 카드(Permanent)는 덱에 섞지 않는다 —
    ///    스펙트럼 감마·포톤·펄서(21002~21004), 비전 투과/밀집(26002·26002b),
    ///    섀도우캣 고체 상태/위상 상태(32031a/b), 피닉스 포스(34002a/b), 울버린의 발톱(35002),
    ///    스톰의 날씨 4종(36002~36005). 발키리 '죽음의 빛'(25002)은 셋업에서 게임 밖에 따로 놓는다.
    ///  · 팩에 함께 들어 있던 일반 성향·공용 카드(콜로서스 32011~32024 등 99장)는 고유 세트가 아니라
    ///    아무 영웅이나 쓰는 카드다(cards.json 의 set 을 비웠다).
    /// </summary>
    public static partial class Program
    {
        private static int V31312SigTotal(string heroKey)
        {
            return DeckRules.Signature(heroKey).Sum(e => e.Count);
        }

        private static void V31312(StubUi ui)
        {
            Section("v3.13.12 — 영웅 고유 15장 판정 정정");

            // ① 41명 전원 고유 15장.
            var bad = new List<string>();
            foreach (HeroDeckInfo h in CardDatabase.HeroDecks)
            {
                int n = V31312SigTotal(h.Key);
                if (n != 15) bad.Add($"{h.Key}={n}");
            }
            Check(bad.Count == 0, "41명 모두 고유 15장", string.Join(",", bad));

            // ② 제보된 9명 — 원래 15장이 맞다(이전에는 16~53장으로 셌다).
            foreach (string key in new[] { "spectrum", "valkyrie", "vision", "colossus", "shadowcat", "cyclops", "phoenix", "wolverine", "storm" })
            {
                Check(V31312SigTotal(key) == 15, $"{key} 고유 15장", V31312SigTotal(key).ToString());
            }

            // ③ 셋업 카드는 고유 15장에서 빠진다.
            foreach (string code in new[] { "21002", "21003", "21004", "25002", "26002", "26002b", "32031a", "32031b", "34002a", "34002b", "35002", "36002", "36005" })
            {
                Check(DeckRules.IsSignatureSideboard(CardDatabase.Get(code)), $"{code} 셋업 카드(덱에 안 들어감)");
                Check(CardDatabase.Get(code).Permanent || code == "25002", $"{code} 인쇄가 Permanent 또는 발키리 죽음의 빛");
            }
            foreach (string key in new[] { "spectrum", "valkyrie", "vision", "shadowcat", "phoenix", "wolverine", "storm" })
            {
                bool none = DeckRules.Signature(key).All(e => !DeckRules.IsSignatureSideboard(CardDatabase.Get(e.Code)));
                Check(none, $"{key} 고유 목록에 셋업 카드 없음");
            }

            // ④ 팩의 일반 성향·공용 카드는 다른 영웅도 쓸 수 있어야 한다(고유 카드로 잡히면 안 된다).
            foreach (string code in new[] { "32011", "32019", "32041", "32050", "33011", "33023", "34014", "35013", "36014", "36035" })
            {
                Check(DeckRules.IdentityOwner(code) == null, $"{code} {CardDatabase.Get(code).Ko} — 고유 카드 아님");
            }
            // 카드 풀에는 재판 통합 때문에 대표 카드만 남는다(32050→32021, 34023→33023).
            foreach (string code in new[] { "32011", "32019", "32041", "32021", "33011", "33023", "34014", "35013", "36014", "36035" })
            {
                Check(DeckRules.Pool().Any(d => d.Code == code), $"{code} {CardDatabase.Get(code).Ko} — 카드 풀에 있음");
            }

            // ⑤ 성향으로 인쇄된 진짜 고유 카드(스파이더우먼 4장)는 그대로 스파이더우먼 전용.
            foreach (string code in new[] { "04035", "04036", "04037", "04038" })
            {
                Check(DeckRules.IdentityOwner(code) == "spider-woman", $"{code} 스파이더우먼 전용 고유 카드");
            }
            Check(V31312SigTotal("spider-woman") == 15, "스파이더우먼 고유 15장", V31312SigTotal("spider-woman").ToString());

            // ⑥ 고유 15장은 모두 그 영웅의 히어로 성향 카드(성향 인쇄 고유 카드는 제외) — 세트에 팩 카드가 섞이지 않았다.
            foreach (string key in new[] { "spectrum", "valkyrie", "vision", "colossus", "shadowcat", "cyclops", "phoenix", "wolverine", "storm" })
            {
                int off = DeckRules.Signature(key).Count(e => CardDatabase.Get(e.Code).Faction != Faction.Hero);
                Check(off == 0, $"{key} 고유 15장이 모두 히어로 성향", off.ToString());
            }

            // ⑦ 추천 기본 덱 데이터는 41명 모두 40장(고유 15장 포함) — 덱 선택 화면 장수 표시의 근거.
            var badDeck = new List<string>();
            foreach (HeroDeckInfo h in CardDatabase.HeroDecks)
            {
                if (CardDatabase.DeckCards(h.Deck).Count != 40) badDeck.Add($"{h.Key}={CardDatabase.DeckCards(h.Deck).Count}");
            }
            Check(badDeck.Count == 0, "추천 기본 덱 41개 모두 40장", string.Join(",", badDeck));

            // ⑧ 덱 빌더 새 덱(고유 15장만)은 40장 미만으로 나온다 — 예전에는 9명이 40~53장으로 초록이었다.
            var fresh = new DeckDefinition { HeroKey = "colossus" };
            Check(fresh.Total == 15 && !DeckRules.Check(fresh).Valid,
                "새 콜로서스 덱 = 15장 · 40장 미만", fresh.Total.ToString());
        }
    }
}
