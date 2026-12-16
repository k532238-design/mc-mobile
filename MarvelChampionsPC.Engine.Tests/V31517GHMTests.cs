using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// v3.15.17 — 남은 규칙 항목 G · H · M(일부).
    ///  · G: CardSystem 핸들러의 직접 선택 반응(동료 진입 반응·격파될 때)을 공개 과정 중에는
    ///    대기 큐로 미룬다(RRG v1.8 p.38 REVEAL). 취소·난입류는 도중 해결을 유지한다.
    ///  · H: 직접 ResolveEncounter()로 공개하는 경로(캉 11046 등)에 공개 스코프를 적용한다.
    ///  · M1: 배반은 '공개될 때'를 해결한 뒤에 버린다(RRG p.38 3→4단계).
    ///  · M2: 덱의 일부라도 탐색하면 찾지 못해도 그 덱 전체를 섞는다(RRG p.39 SEARCH).
    /// 빌드/테스트 실행은 이 환경에서 불가(.NET SDK 없음) — 작성만 하고 돌리지 않았다.
    /// </summary>
    public static partial class Program
    {
        private static void V31517GHM(StubUi ui)
        {
            // ══════════════════════════════════════════ G1. 동료 진입 반응은 공개 중에 대기
            Section("v3.15.17 — G: 동료 진입 반응은 공개 중에 대기한다");
            {
                var u = new StubUi();
                u.Chooser = p => 0;
                Game g = NewSetup(u, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
                Card fury = g.NewCard("01084");   // 닉 퓨리 — 강제 반응(선택지 3개)
                g.BeginRevealScope();
                int promptsBefore = u.Prompts.Count;
                bool handled = MarvelChampionsPC.Engine.Cards.CardSystem.TryAllyEnter(g, fury);
                Check(handled, "G: 닉 퓨리 동료 진입 디스패치");
                Check(u.Prompts.Count == promptsBefore, "G 공개 중: 닉 퓨리 반응은 아직 묻지 않는다",
                    u.Prompts.Count.ToString());
                g.EndRevealScope();
                Check(u.Prompts.Count > promptsBefore, "G 공개 뒤: 대기한 닉 퓨리 반응이 묻는다",
                    u.Prompts.Count.ToString());
                Check(!g.IsRevealing, "G 공개 뒤: 공개 범위가 닫힌다");
            }

            // ══════════════════════════════════════════ G2. 강제 반응도 대기(프로페서 X)
            Section("v3.15.17 — G: 강제 반응도 공개 중에 대기한다");
            {
                var u = new StubUi();
                u.Chooser = p => 0;
                Game g = NewSetup(u, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
                Card prof = g.NewCard("32019");   // 프로페서 X — 강제 반응(선택지 3개)
                g.BeginRevealScope();
                int promptsBefore = u.Prompts.Count;
                bool handled = MarvelChampionsPC.Engine.Cards.CardSystem.TryAllyEnter(g, prof);
                Check(handled, "G: 프로페서 X 동료 진입 디스패치");
                Check(u.Prompts.Count == promptsBefore, "G 공개 중: 프로페서 X 반응은 아직 묻지 않는다",
                    u.Prompts.Count.ToString());
                g.EndRevealScope();
                Check(u.Prompts.Count > promptsBefore, "G 공개 뒤: 대기한 프로페서 X 반응이 묻는다",
                    u.Prompts.Count.ToString());
            }

            // ══════════════════════════════════════════ H. 직접 공개 경로의 반응도 공개 뒤에
            // 11046 캉의 선택받은 자: 시간적 하수인(11048, 쇄도)을 직접 ResolveEncounter()로 공개한다.
            // 호크아이(01066, 화살 2개)가 필드에 있으면 하수인 등장에 반응하는데, H 스코프가 있으면
            // 그 반응은 11048의 쇄도(뒷면 조우 카드 지급)가 끝난 뒤에 묻는다. 스코프가 없으면
            // 호크아이 프롬프트가 뜰 때 아직 뒷면 조우 카드를 받지 않은 상태다.
            Section("v3.15.17 — H: 직접 공개 경로의 반응은 그 공개가 끝난 뒤에 해결된다");
            {
                var u = new StubUi();
                Game g = NewSetup(u, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
                int facedownAtHawkeye = -1;
                u.Chooser = p =>
                {
                    if (p.Title == "호크아이") facedownAtHawkeye = g.Active.FacedownEncounters.Count;
                    return 0;
                };
                Card hawk = g.NewCard("01066");
                hawk.Zone = Zone.Play; hawk.Counters = 2; g.Play.Add(hawk);
                Card temporal = g.NewCard("11048");   // 시간 전이 병사 — [[시간적]] + 쇄도
                temporal.Zone = Zone.EncounterDeck;
                g.EncounterDeck.Insert(0, temporal);
                g.ResolveEncounter(g.NewCard("11046"));
                Check(g.Minions.Any(m => m.Def.Code == "11048"), "H: 캉의 선택받은 자 — 시간적 하수인이 공개돼 들어온다");
                Check(facedownAtHawkeye == 1, "H: 호크아이 반응은 쇄도(뒷면 조우 카드 지급) 뒤에 묻는다",
                    facedownAtHawkeye.ToString());
                Check(g.Active.FacedownEncounters.Count == 1, "H: 쇄도로 뒷면 조우 카드 1장",
                    g.Active.FacedownEncounters.Count.ToString());
                Check(!g.IsRevealing, "H: 끝나면 공개 범위가 닫힌다");
            }

            // ══════════════════════════════════════════ M1. 배반은 해결 뒤에 버린다
            Section("v3.15.17 — M1: 배반은 '공개될 때'를 해결한 뒤에 버린다");
            {
                var u = new StubUi();
                Game g = NewSetup(u, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
                g.Form = Form.Hero;
                u.Chooser = p => p.IndexOfTag("none") >= 0 ? p.IndexOfTag("none") : 0;
                Card coop = g.NewCard("01189");   // 협공 — 빌런 공격
                g.ResolveTreachery(coop);
                Check(g.EncounterDiscard.Contains(coop), "M1: 배반 해결 뒤 버린 더미로 간다");
            }
            {
                // 모래 폭풍(27071): 모래 카운터가 없으면 카드를 조우 덱에 섞어 넣는다 —
                // 핸들러가 옮긴 카드는 해결 뒤 버리기에서 건드리지 않는다.
                var u = new StubUi();
                u.Chooser = p => 0;
                Game g = NewSetup(u, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
                Card storm = g.NewCard("27071");
                g.ResolveTreachery(storm);
                Check(g.EncounterDeck.Contains(storm), "M1: 모래 폭풍 — 조우 덱으로 되돌아간다");
                Check(!g.EncounterDiscard.Contains(storm), "M1: 모래 폭풍 — 버린 더미에 남지 않는다");
            }

            // ══════════════════════════════════════════ M2. 탐색 후 섞기(찾지 못해도)
            Section("v3.15.17 — M2: 탐색은 찾지 못해도 덱 전체를 섞는다");
            {
                var u = new StubUi();
                Game g = NewSetup(u, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
                var rt = MarvelChampionsPC.Engine.Cards.CardSystem.Runtime(g);
                List<string> before = g.Deck.Select(c => c.Uid).ToList();
                int countBefore = g.Deck.Count;
                Card found = MarvelChampionsPC.Engine.Cards.Handlers.Wave3HeroUtil.SearchDeckToHand(rt, c => false, "테스트 탐색");
                Check(found == null, "M2: 찾지 못하면 null");
                Check(g.Deck.Count == countBefore, "M2: 찾지 못해도 덱 장수는 그대로", g.Deck.Count.ToString());
                Check(!before.SequenceEqual(g.Deck.Select(c => c.Uid).ToList()), "M2: 찾지 못해도 덱 순서가 바뀐다(섞인다)");
                // 찾은 경로도 그대로 동작한다.
                string code0 = g.Deck[0].Def.Code;
                Card found2 = MarvelChampionsPC.Engine.Cards.Handlers.Wave3HeroUtil.SearchDeckToHand(rt, c => c.Def.Code == code0, "테스트 탐색2");
                Check(found2 != null && g.Hand.Contains(found2), "M2: 찾으면 손에 넣는다");
                Check(g.Deck.Count == countBefore - 1, "M2: 찾으면 덱에서 1장 빠진다", g.Deck.Count.ToString());
            }
            {
                var u = new StubUi();
                Game g = NewSetup(u, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
                List<string> before = g.EncounterDeck.Select(c => c.Uid).ToList();
                int countBefore = g.EncounterDeck.Count;
                Card found = g.Wave2SearchEncounter("테스트", d => false);
                Check(found == null, "M2: 조우 덱에서 찾지 못하면 null");
                Check(g.EncounterDeck.Count == countBefore, "M2: 조우 덱 탐색 실패해도 장수는 그대로",
                    g.EncounterDeck.Count.ToString());
                Check(!before.SequenceEqual(g.EncounterDeck.Select(c => c.Uid).ToList()), "M2: 조우 덱 탐색 실패해도 조우 덱 순서가 바뀐다(섞인다)");
                Card minion = g.Wave2SearchEncounter("테스트", d => d.Kind == CardType.Minion);
                Check(minion != null, "M2: 조우 덱에서 하수인을 찾는다");
                Check(!g.EncounterDeck.Contains(minion) && !g.EncounterDiscard.Contains(minion),
                    "M2: 찾은 카드는 조우 덱·버린 더미에서 빠진다");
            }
        }
    }
}
