using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// 영웅 기본 덱 전수조사 구간 12 검수(2026-12-26).
    /// 에코·제시카 존스·루크 케이지·엘렉트라·아이언 피스트 프리콘 구성은
    /// 실물과 일치(각 40장·고유 15장). 확정 오류 2패턴 수정:
    /// 아이언 피스트 성향 표기 수호→보호, 엘렉트라 팩 동료 부제 한글→영문.
    /// </summary>
    public static partial class Program
    {
        private static void PreconAudit12_20261226(StubUi ui)
        {
            Section("기본 덱 전수조사 구간12 2026-12-26 — 에코·제시카·루크·엘렉트라·아이언 피스트");

            // 다섯 덱 모두 40장, 고유(hero 성향) 15장 고정.
            foreach (string deck in new[]
            {
                "echo-protection", "jessica-jones-justice", "luke-cage-leadership",
                "elektra-aggression", "iron-fist-protection",
            })
            {
                List<string> cards = CardDatabase.DeckCards(deck);
                Check(cards.Count == 40, deck + " 기본 덱 40장", cards.Count.ToString());
                int sig = cards.Count(c => CardDatabase.Get(c).Faction == Faction.Hero);
                Check(sig == 15, deck + " 고유 카드 15장", sig.ToString());
            }

            // 셋업/Permanent·닌자 덱 카드는 기본 덱 밖에 있다.
            Check(!CardDatabase.DeckCards("jessica-jones-justice").Contains("61002"),
                "61002 Alias Investigations(Permanent)는 덱 밖", "");
            foreach (string ninja in new[] { "63002", "63003", "63004" })
                Check(!CardDatabase.DeckCards("elektra-aggression").Contains(ninja),
                    ninja + " 닌자 덱 카드는 덱 밖", "");

            // 확정 1: 아이언 피스트 성향 표기 보호(다른 보호 영웅과 통일).
            HeroDeckInfo ironFist = CardDatabase.HeroDeck("iron-fist");
            Check(ironFist != null && ironFist.Faction == "보호",
                "아이언 피스트 faction 보호", ironFist?.Faction ?? "null");
            Check(DeckDefinition.AspectFromKey(ironFist.Faction) == Faction.Protection,
                "아이언 피스트 성향이 Protection으로 변환됨", ironFist.Faction);

            // 확정 2: 엘렉트라 팩 동료 부제 영문(실물·MarvelCDB).
            foreach (var (code, sub) in new[]
            {
                ("63005", "Matt Murdock"), ("63015", "Zheng Shang-Chi"),
                ("63016", "Felicia Hardy"), ("63038", "Heather Douglas"),
                ("63039", "Marc Spector"),
            })
                Check(CardDatabase.Get(code).Subname == sub,
                    code + " 부제 " + sub, CardDatabase.Get(code).Subname);

            // 63005 데어데블 동료가 데어데블 아이덴티티(일상 Matt Murdock)와 고유 매칭.
            CardDef dd = CardDatabase.Get("63005");
            Check(DeckRules.UniqueMatches("Daredevil", "", "Matt Murdock", dd.En, dd.Subname, ""),
                "63005 데어데블 ↔ 데어데블 아이덴티티 고유 매칭", dd.Subname);
            // 64014 아이언 피스트(Lin Lie)는 아이언 피스트(Danny Rand)와 매칭되지 않는다.
            CardDef linLie = CardDatabase.Get("64014");
            Check(!DeckRules.UniqueMatches("Iron Fist", "", "Danny Rand", linLie.En, linLie.Subname, ""),
                "64014 아이언 피스트(Lin Lie) ↔ 아이언 피스트(Danny Rand) 비매칭", linLie.Subname);
        }
    }
}
