using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    public static partial class Program
    {
        // 39065를 소유자 플레이 영역에 놓고 지정 형태로 맞춘다.
        private static Card CdObligation(Game g, Form form)
        {
            g.Form = form;
            g.RecalcIdentity();
            g.Identity.Exhausted = false;
            g.Identity.Status &= ~Status.Confused;
            Card ob = CaPlay(g, g.Active, "39065");
            return ob;
        }

        private static void CleanupStage1D20261225(StubUi ui)
        {
            Section("정리 1단계 묶음 D — 내가 하는 거 봐 선언·선동 공용·카드 뒷면 캐시 (2026-12-25)");
            ui.MultiChooser = null; ui.PayOverride = null; ui.Chooser = p => -1;

            // ── 선동 3 공용 경로: 범죄 장르면 선동 4
            {
                Game g = NewSetup(ui, "mojo", Difficulty.Normal, "sitcom", "spider-man", 42);
                int t0 = g.Threat;
                Card ob = g.NewCard("39065");
                Check(g.W66ResolveObligation(ob) && g.Threat == t0 + 3 &&
                      g.Play.Contains(ob),
                    "39065 공개 — 선동 3으로 메인 음모 위협 +3",
                    "threat " + t0 + "->" + g.Threat);
            }
            {
                Game g = NewSetup(ui, "mojo", Difficulty.Normal, "sitcom", "spider-man", 42);
                g.W66PlayEnvironment("39035");   // 범죄 장르: 다른 각 조우 카드 선동 +1
                int t0 = g.Threat;
                Card ob = g.NewCard("39065");
                g.W66ResolveObligation(ob);
                Check(g.W66CrimeSetting && g.Threat == t0 + 4,
                    "39065 공개(범죄 장르) — 공용 선동 경로라 선동 3+1=4",
                    "threat " + t0 + "->" + g.Threat);
            }

            // ── 선언: 히어로 형태에서도 가능, 확인 문구 뒤 혼란+로그
            {
                Game g = NewSetup(ui, "mojo", Difficulty.Normal, "sitcom", "spider-man", 42);
                Card ob = CdObligation(g, Form.Hero);
                int prompts0 = ui.Prompts.Count;
                int log0 = g.Log.Count;
                ui.Chooser = p =>
                {
                    int i = p.IndexOfTag("ruleLookup39065");
                    if (i >= 0) return i;
                    return p.IndexOfTag("ruleLookup39065Confirm");
                };
                g.ActivateCard(ob);
                var shown = ui.Prompts.Skip(prompts0).ToList();
                Check(shown.Count == 2 &&
                      shown[0].Options.Any(o => o.Label == "규칙을 찾아봤다 — 혼란을 받는다" && o.Enabled) &&
                      shown[0].Options.Any(o => o.Label == "일상 행동으로 버린다" && !o.Enabled) &&
                      shown[0].CancelLabel == "그만둔다" &&
                      shown[1].Message.Contains("정말 규칙을 찾아보셨나요"),
                    "39065 히어로 형태 선택창 — 선언/일상 행동(비활성)/그만둔다 + 확인 문구");
                Check(g.Identity.Confused && g.Play.Contains(ob) &&
                      g.Log.Skip(log0).Any(l => l.Contains("규칙을 찾아봤다고 선언")),
                    "39065 선언 확정 — 혼란 상태, 의무는 남고 로그 기록",
                    "confused=" + g.Identity.Confused);
            }

            // ── 선언: 일상 형태에서도 가능
            {
                Game g = NewSetup(ui, "mojo", Difficulty.Normal, "sitcom", "spider-man", 42);
                Card ob = CdObligation(g, Form.AlterEgo);
                ui.Chooser = p =>
                {
                    int i = p.IndexOfTag("ruleLookup39065");
                    return i >= 0 ? i : p.IndexOfTag("ruleLookup39065Confirm");
                };
                g.ActivateCard(ob);
                Check(g.Identity.Confused, "39065 일상 형태에서도 선언 가능 — 혼란");
            }

            // ── 확인에서 그만두면 혼란 없음 / 첫 창에서 그만두면 아무 일 없음
            {
                Game g = NewSetup(ui, "mojo", Difficulty.Normal, "sitcom", "spider-man", 42);
                Card ob = CdObligation(g, Form.Hero);
                ui.Chooser = p => p.IndexOfTag("ruleLookup39065");   // 확인 창에서는 태그가 달라 -1
                g.ActivateCard(ob);
                Check(!g.Identity.Confused && g.Play.Contains(ob),
                    "39065 확인 문구에서 그만두면 혼란 없음");
                ui.Chooser = p => -1;
                g.ActivateCard(ob);
                Check(!g.Identity.Confused && g.Play.Contains(ob),
                    "39065 선택창에서 그만두면 아무 일 없음");
            }

            // ── 일상 행동: 조건이 맞으면 소진+혼란 버리고 의무 버림
            {
                Game g = NewSetup(ui, "mojo", Difficulty.Normal, "sitcom", "spider-man", 42);
                Card ob = CdObligation(g, Form.AlterEgo);
                g.AddStatus(g.Identity, Status.Confused, "혼란");
                int prompts0 = ui.Prompts.Count;
                ui.Chooser = p => p.IndexOfTag("discard39065");
                g.ActivateCard(ob);
                Check(ui.Prompts.Skip(prompts0).First().Options
                          .Any(o => o.Label == "일상 행동으로 버린다" && o.Enabled) &&
                      !g.Play.Contains(ob) && g.EncounterDiscard.Contains(ob) &&
                      g.Identity.Exhausted && !g.Identity.Confused,
                    "39065 일상 행동 — 소진+혼란 버리고 의무 버림");
            }

            // ── 일상 행동 비활성: 혼란 없음 / 아이덴티티 소진
            foreach (bool exhausted in new[] { false, true })
            {
                Game g = NewSetup(ui, "mojo", Difficulty.Normal, "sitcom", "spider-man", 42);
                Card ob = CdObligation(g, Form.AlterEgo);
                if (exhausted)
                {
                    g.AddStatus(g.Identity, Status.Confused, "혼란");
                    g.Identity.Exhausted = true;
                }
                int prompts0 = ui.Prompts.Count;
                ui.Chooser = p => -1;
                g.ActivateCard(ob);
                Check(ui.Prompts.Skip(prompts0).First().Options
                          .Any(o => o.Label == "일상 행동으로 버린다" && !o.Enabled),
                    "39065 일상 행동 비활성 — " + (exhausted ? "아이덴티티 소진" : "혼란 없음"));
            }

            // ── 프롬프트 대기 중 재진입 가드: 창이 떠 있는 동안 다시 눌러도 겹치지 않음
            {
                Game g = NewSetup(ui, "mojo", Difficulty.Normal, "sitcom", "spider-man", 42);
                Card ob = CdObligation(g, Form.Hero);
                int prompts0 = ui.Prompts.Count;
                bool reentered = false;
                ui.Chooser = p =>
                {
                    if (!reentered)
                    {
                        reentered = true;
                        g.ActivateCard(ob);          // 대기 중 재클릭 흉내
                        g.W66ObligationAction(ob);   // 직접 진입도 같은 가드
                    }
                    return -1;
                };
                g.ActivateCard(ob);
                Check(reentered &&
                      ui.Prompts.Skip(prompts0).Count(p => p.Title == "내가 하는 거 봐") == 1 &&
                      !g.Identity.Confused,
                    "39065 프롬프트 대기 중 재진입 — 선택창 1개만, 선언 중복 없음",
                    "prompts=" + ui.Prompts.Skip(prompts0).Count(p => p.Title == "내가 하는 거 봐"));
                // 가드가 풀려 다시 열 수 있다
                ui.Chooser = p => -1;
                g.ActivateCard(ob);
                Check(ui.Prompts.Skip(prompts0).Count(p => p.Title == "내가 하는 거 봐") == 2,
                    "39065 창을 닫으면 가드 해제 — 다시 열림");
            }

            // ── 봇 답변 후보에서 선언 제외 (BotSim.Choose 직접 호출)
            {
                MethodInfo choose = typeof(BotSim).GetMethod("Choose",
                    BindingFlags.NonPublic | BindingFlags.Static);
                Game g = NewSetup(ui, "mojo", Difficulty.Normal, "sitcom", "spider-man", 42);
                var p = new ChoicePrompt { Title = "내가 하는 거 봐", CancelLabel = "그만둔다" };
                p.Add("규칙을 찾아봤다 — 혼란을 받는다", "ruleLookup39065");
                p.Add("일상 행동으로 버린다", "discard39065", null, false);
                int onlyDeclare = (int)choose.Invoke(null,
                    new object[] { ui, g, new Random(1), p, false });
                Check(onlyDeclare == -1,
                    "봇 — 선언만 가능하면 선언하지 않고 그만둠", "pick=" + onlyDeclare);

                var p2 = new ChoicePrompt { Title = "내가 하는 거 봐", CancelLabel = "그만둔다" };
                p2.Add("규칙을 찾아봤다 — 혼란을 받는다", "ruleLookup39065");
                p2.Add("일상 행동으로 버린다", "discard39065");
                bool neverDeclare = true;
                for (int seed = 0; seed < 50; seed++)
                {
                    int pick = (int)choose.Invoke(null,
                        new object[] { ui, g, new Random(seed), p2, false });
                    if (pick == 0) neverDeclare = false;
                }
                Check(neverDeclare, "봇 — 일상 행동이 가능해도 선언 선택지는 고르지 않음");
            }

            // ── 카드 뒷면 캐시 편입: 매핑 4,647 · 전부 받기 고유 총수 4,278
            //    (2027-01-01 — 울트론 드론 "drone" 외부 캐시 다운로드 항목 1개 추가)
            {
                Check(CardImageCache.MappedCount == 4647,
                    "이미지 소스 매핑 4,647 (카드 4,644 + 뒷면 2 + 드론 1)",
                    CardImageCache.MappedCount.ToString());
                Check(CardImageCache.IsHohSource("back_player") &&
                      CardImageCache.IsHohSource("back_encounter"),
                    "카드 뒷면 2종 HoH 소스로 등록");
                Check(CardImageCache.GetDownloadAllStatus().Total == 4278,
                    "카드 전부 받기 고유 총수 4,278 (뒷면 2종 + 드론 포함)",
                    CardImageCache.GetDownloadAllStatus().Total.ToString());
            }
            ui.Chooser = p => 0;
        }
    }
}
