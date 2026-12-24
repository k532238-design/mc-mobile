using System;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// 2026-12-24 사용자 결정 — 후보 목록 3번 분류(데이터 인터프리터 동료 등장 반응).
    /// 모킹버드(01083·재판 03020)·에이전트 13(03002)은 사전 질문(사용 여부)을
    /// 통일해 묻고, 수락한 뒤 대상 선택을 취소해도 효과만 취소될 뿐
    /// 동료 플레이 전체가 롤백되지 않는다.
    /// </summary>
    public static partial class Program
    {
        private static void PreChosenAllyEnterKeep20261224(StubUi ui)
        {
            Section("사전 선택 동료 등장 반응 취소 킵 (2026-12-24)");

            foreach (string code in new[] { "01083", "03020", "23022", "03002" })
            {
                string name = CardDatabase.Get(code).Ko;

                // 1. 수락 후 대상 취소 — 효과만 취소, 동료는 플레이 영역에 남는다
                {
                    Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
                    g.Form = Form.Hero;
                    g.Play.Clear();
                    g.Threat = 5;
                    Card ally = GiveCard(g, code);
                    int handBefore = g.Hand.Count;
                    ui.Prompts.Clear();
                    ui.Chooser = p =>
                    {
                        if (p.Options.Count > 0 && (p.Options[0].Label == "반응 사용" || p.Options[0].Label == "기절시킨다")) return 0;
                        if (p.Mode == ChoiceMode.TargetEnemy || p.Mode == ChoiceMode.TargetScheme) return -1;
                        return 0;
                    };
                    g.PlayCard(ally);
                    Check(ui.Prompts.Any(p => p.PreviewCode == code
                            && p.Options.Count > 0 && (p.Options[0].Label == "반응 사용" || p.Options[0].Label == "기절시킨다")),
                        name + "(" + code + "): 사전 질문 제시",
                        string.Join(" | ", ui.Prompts.Select(p => p.Title + ":" +
                            string.Join("/", p.Options.Select(o => o.Label)))));
                    Check(g.Play.Contains(ally) && !g.Hand.Contains(ally),
                        name + "(" + code + "): 수락 후 대상 취소해도 동료 플레이 유지(롤백 없음)",
                        string.Join(" | ", ui.Prompts.Select(p => p.Title + ":" + p.Mode + ":" +
                            string.Join("/", p.Options.Select(o => o.Label)))) +
                        " // " + string.Join(" / ", g.Log.Skip(Math.Max(0, g.Log.Count - 6))));
                    Check(g.Hand.Count < handBefore,
                        name + "(" + code + "): 결제 카드는 버려진 채 유지",
                        handBefore + " → " + g.Hand.Count);
                    if (code == "03002")
                        Check(g.Threat == 5, "에이전트 13: 대상 취소 시 위협 제거만 취소",
                            "threat=" + g.Threat);
                    else
                        Check(!g.Villain.Stunned, name + "(" + code + "): 대상 취소 시 기절만 취소");
                }

                // 2. 사전 질문 거절 — 효과 없이 동료만 등장
                {
                    Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
                    g.Form = Form.Hero;
                    g.Play.Clear();
                    g.Threat = 5;
                    Card ally = GiveCard(g, code);
                    ui.Prompts.Clear();
                    ui.Chooser = p =>
                        p.Options.Count > 0 && (p.Options[0].Label == "반응 사용" || p.Options[0].Label == "기절시킨다") ? 1 : 0;
                    g.PlayCard(ally);
                    Check(g.Play.Contains(ally), name + "(" + code + "): 거절해도 동료 등장 유지");
                    if (code == "03002")
                        Check(g.Threat == 5, "에이전트 13: 거절 시 위협 그대로", "threat=" + g.Threat);
                    else
                        Check(!g.Villain.Stunned, name + "(" + code + "): 거절 시 기절 없음");
                    Check(!ui.Prompts.Any(p => p.Mode == ChoiceMode.TargetEnemy
                            || p.Mode == ChoiceMode.TargetScheme),
                        name + "(" + code + "): 거절하면 대상 창이 뜨지 않음");
                }

                // 3. 수락 후 대상 선택 — 효과가 정상 적용된다
                {
                    Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
                    g.Form = Form.Hero;
                    g.Play.Clear();
                    g.Threat = 5;
                    Card ally = GiveCard(g, code);
                    ui.Prompts.Clear();
                    ui.Chooser = p => 0;
                    g.PlayCard(ally);
                    Check(g.Play.Contains(ally), name + "(" + code + "): 수락·선택 시 동료 등장");
                    if (code == "03002")
                        Check(g.Threat == 3, "에이전트 13: 위협 2 제거 적용", "threat=" + g.Threat);
                    else
                        Check(g.Villain.Stunned, name + "(" + code + "): 적 기절 적용");
                }
            }
        }
    }
}
