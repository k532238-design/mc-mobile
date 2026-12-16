using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// v3.15.18 — 남은 규칙 항목 G: 나머지 인라인 탐색 섞기(RRG v1.8 p.39 SEARCH).
    /// 덱의 일부라도 탐색하면 찾지 못해도 그 덱 전체를 섞는다.
    /// 등록 필요: Program.cs 에서 V31518SearchShuffle(ui); 를 호출해야 한다(아직 미등록).
    /// 빌드/테스트 실행은 사용자 결정으로 여기서 하지 않았다 — 작성만 했다.
    /// </summary>
    public static partial class Program
    {
        private static void V31518SearchShuffle(StubUi ui)
        {
            Section("v3.15.18 — G: 인라인 탐색도 찾지 못하면 덱 전체를 섞는다");

            // 1) W6RevealFromEncounter — 없는 코드를 탐색하면 조우 덱이 섞인다.
            {
                var u = new StubUi();
                Game g = NewSetup(u, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
                List<string> before = g.EncounterDeck.Select(c => c.Uid).ToList();
                bool ok = g.W6RevealFromEncounter("99999", "테스트 탐색");
                Check(!ok, "G: 없는 카드는 공개되지 않는다");
                Check(g.EncounterDeck.Count == before.Count, "G: 탐색 실패해도 조우 덱 장수는 그대로",
                    g.EncounterDeck.Count.ToString());
                Check(!before.SequenceEqual(g.EncounterDeck.Select(c => c.Uid).ToList()),
                    "G: 탐색 실패해도 조우 덱 순서가 바뀐다(섞인다)");
            }

            // 2) Wave4BRevealSideSchemeFromDeck(22015/30017) — 부가 음모가 없으면 섞고 false.
            {
                var u = new StubUi();
                Game g = NewSetup(u, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
                g.EncounterDeck.RemoveAll(c => c.Def.Kind == CardType.SideScheme);
                List<string> before = g.EncounterDeck.Select(c => c.Uid).ToList();
                bool ok = g.Wave4BRevealSideSchemeFromDeck("테스트 탐색");
                Check(!ok, "G: 부가 음모가 없으면 false");
                Check(!before.SequenceEqual(g.EncounterDeck.Select(c => c.Uid).ToList()),
                    "G: 부가 음모 탐색 실패해도 조우 덱이 섞인다");
            }

            // 3) 04141 포로 수용소 — 덱·버린 더미에 동료가 없어도 플레이어 덱이 섞인다.
            {
                var u = new StubUi();
                u.Chooser = p => 0;
                Game g = NewSetup(u, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
                g.Deck.RemoveAll(c => c.Def.Kind == CardType.Ally);
                g.Discard.RemoveAll(c => c.Def.Kind == CardType.Ally);
                List<string> before = g.Deck.Select(c => c.Uid).ToList();
                Card scheme = g.NewCard("04141");
                bool handled = MarvelChampionsPC.Engine.Cards.CardSystem.TrySideSchemeDefeat(g, scheme);
                Check(handled, "G: 04141 격파 핸들러 디스패치");
                Check(g.Deck.Count == before.Count, "G: 동료가 없어도 덱 장수는 그대로",
                    g.Deck.Count.ToString());
                Check(!before.SequenceEqual(g.Deck.Select(c => c.Uid).ToList()),
                    "G: 동료를 찾지 못해도 덱 순서가 바뀐다(섞인다)");
            }
        }
    }
}
