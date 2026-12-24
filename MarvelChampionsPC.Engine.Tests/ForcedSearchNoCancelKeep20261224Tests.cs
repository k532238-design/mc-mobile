using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// 2026-12-24 사용자 결정 — 강제 탐색은 취소 자체가 안 된다.
    /// 후보 목록 1번 분류 13곳(하이드라 만세·졸라·하이드라 감옥·포로 수용소·
    /// 하이드라 순찰·과거의 음모·생크추어리 해킹·학생들을 보호하라·티찰라 셋업·
    /// 미친 박사·마그누스의 통치·기술 혁신·하이드라 암살조)이 공용
    /// PickSearchCandidate/Wave2SearchEncounter를 쓰므로, 공용 경로와 대표 통합
    /// 사례로 취소 불가·취소 누수 시 첫 후보·후보 없음 탐색 실패를 고정한다.
    /// </summary>
    public static partial class Program
    {
        private static void ForcedSearchNoCancelKeep20261224(StubUi ui)
        {
            Section("강제 탐색 취소 불가 킵 (2026-12-24)");

            // 1. 공용 헬퍼 — 취소 버튼이 없고, 취소(-1)가 돌아와도 첫 후보를 고른다
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "legions_of_hydra", "spider-man");
                var cands = new List<Card> { g.NewCard("03029"), g.NewCard("03029") };
                ui.Prompts.Clear();
                ui.Chooser = p => -1;   // 취소 시도
                Card pick = g.PickSearchCandidate("강제 탐색 테스트", cands);
                Check(pick == cands[0], "강제 탐색: 취소해도 첫 후보를 고름(건너뛰기 없음)");
                Check(ui.Prompts.Any(p => p.Title == "강제 탐색 테스트" && !p.Cancelable),
                    "강제 탐색: 선택 창에 취소 버튼 없음");
                Check(g.PickSearchCandidate("강제 탐색 테스트", new List<Card>()) == null,
                    "강제 탐색: 후보 없으면 null(탐색 실패 현행 유지)");
            }

            // 2. Wave2SearchEncounter — 졸라·하이드라 순찰·미친 박사·기술 혁신 공용 경로
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "legions_of_hydra", "spider-man");
                g.EncounterDeck.Clear(); g.EncounterDiscard.Clear();
                Card a = g.NewCard("03029"); a.Zone = Zone.EncounterDeck; g.EncounterDeck.Add(a);
                Card b = g.NewCard("03029"); b.Zone = Zone.EncounterDeck; g.EncounterDeck.Add(b);
                ui.Prompts.Clear();
                ui.Chooser = p => -1;
                Card found = g.Wave2SearchEncounter("졸라 (III) — 하수인 찾기", d => d.Kind == CardType.Minion);
                Check(found == a, "졸라 등 공용 탐색: 취소해도 하수인을 찾음");
                Check(ui.Prompts.Any(p => p.Title == "졸라 (III) — 하수인 찾기" && !p.Cancelable),
                    "졸라 등 공용 탐색: 취소 버튼 없음");
                // 후보 없음 — 탐색 실패로 넘어간다
                g.EncounterDeck.Clear(); g.EncounterDiscard.Clear();
                Check(g.Wave2SearchEncounter("하수인 찾기", d => d.Kind == CardType.Minion) == null,
                    "공용 탐색: 후보 없으면 탐색 실패(null) 현행 유지");
            }

            // 3. 하이드라 만세!(03030) — 일상 형태 대체 탐색을 취소로 건너뛸 수 없다
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "legions_of_hydra", "spider-man");
                g.Form = Form.AlterEgo;
                g.Minions.Clear();
                g.EncounterDeck.Insert(0, g.NewCard("03029"));
                g.EncounterDeck.Insert(0, g.NewCard("03029"));
                ui.Prompts.Clear();
                ui.Chooser = p => p.Title != null && p.Title.Contains("하이드라 만세") ? -1 : 0;
                g.ResolveEncounter(g.NewCard("03030"));
                Check(g.Minions.Count >= 1, "하이드라 만세!: 취소해도 하이드라 하수인이 교전 배치됨",
                    "minions=" + g.Minions.Count);
                Check(ui.Prompts.Any(p => p.Title != null && p.Title.Contains("하이드라 만세") && !p.Cancelable),
                    "하이드라 만세!: 탐색 창 취소 불가");
            }

            // 4. 과거의 음모(11029) — 의무 탐색 취소 불가
            {
                Game g = NewSetup(ui, "kang", Difficulty.Normal, "temporal", "spider-man");
                ui.Prompts.Clear();
                ui.Chooser = p => p.Title != null && p.Title.Contains("과거의 음모") ? -1 : 0;
                int before = g.Play.Count(c => c.Def.Kind == CardType.Obligation)
                           + g.Identity.Attachments.Count(c => c.Def.Kind == CardType.Obligation);
                g.ResolveEncounter(g.NewCard("11029"));
                Check(ui.Prompts.All(p => p.Title == null || !p.Title.Contains("과거의 음모") || !p.Cancelable),
                    "과거의 음모: 탐색 창이 뜨면 취소 불가");
                int after = g.Play.Count(c => c.Def.Kind == CardType.Obligation)
                          + g.Identity.Attachments.Count(c => c.Def.Kind == CardType.Obligation);
                Check(after >= before, "과거의 음모: 취소 시도로 의무 공개를 건너뛰지 않음",
                    before + " → " + after);
            }
        }
    }
}
