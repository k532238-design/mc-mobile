using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// 2026-12-23 — 선택창 카드 이미지 킵. 실크 끼워 넣은 카드·센티넬 하수인·
    /// 적 이름 선택지가 이름 글자만이라 모바일 카드 나열(cardchoice) 창에
    /// 못 들어가던 것 — 선택지마다 CardCode가 실리는지 검사한다.
    /// (전 선택지에 code가 있어야 카드 그림+롱프레스 상세로 뜬다.)
    /// </summary>
    public static partial class Program
    {
        private static void CardChoicePromptCodes(StubUi ui)
        {
            Section("선택창 카드 코드 (실크·센티넬·적 이름, 2026-12-23)");
            ui.MultiChooser = null;
            ui.PayOverride = null;

            // ① 실크 끼워 넣은 카드 선택
            Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "silk");
            g.W96TuckUnderIdentity(g.Active, g.NewCard("52037"), "테스트", false);
            g.W96TuckUnderIdentity(g.Active, g.NewCard("52038"), "테스트", false);
            ui.Prompts.Clear();
            ui.Chooser = p => 0;
            Card picked = g.W96PickTucked(g.Active, "테스트", "끼워 넣은 카드를 고르세요.");
            ChoicePrompt p1 = ui.Prompts.LastOrDefault();
            Check(p1 != null && p1.Options.Count == 2 &&
                  p1.Options.All(o => !string.IsNullOrEmpty(o.CardCode)),
                "끼워 넣은 카드 선택지마다 카드 코드가 있다",
                p1 == null ? "창 없음" : string.Join(",", p1.Options.Select(o => o.CardCode ?? "null")));
            Check(picked != null && picked.Def.Code == "52037", "고른 끼워 넣은 카드가 그대로 적용된다");

            // ② 재빠른 한마디 혼란 대상(적 이름) 선택 — [[웹 워리어]]는 히어로 형태
            g.Form = Form.Hero;
            ui.Prompts.Clear();
            ui.Chooser = p => 0;
            g.W96QuickQuip();
            ChoicePrompt p2 = ui.Prompts.FirstOrDefault(p => p.Title == "재빠른 한마디");
            Check(p2 != null && p2.Options.Count >= 1 &&
                  p2.Options.All(o => !string.IsNullOrEmpty(o.CardCode)),
                "혼란 대상 적 선택지마다 카드 코드가 있다",
                p2 == null ? "창 없음" : string.Join(",", p2.Options.Select(o => o.CardCode ?? "null")));

            // ③ 쇼핑몰의 뮤턴트들 센티넬 하수인 선택
            Game g3 = NewSetup(ui, "project_wideawake", Difficulty.Normal, "", "spider-man");
            ui.Prompts.Clear();
            ui.Chooser = p => 0;
            g3.W6MutantsAtTheMallDefeated(g3.NewCard("32088a"));
            ChoicePrompt p3 = ui.Prompts.FirstOrDefault(p => p.Title == "쇼핑몰의 뮤턴트들");
            Check(p3 != null && p3.Options.Count >= 2 &&
                  p3.Options.All(o => !string.IsNullOrEmpty(o.CardCode)),
                "센티넬 하수인 선택지마다 카드 코드가 있다",
                p3 == null ? "창 없음(후보 1종 이하?)" :
                    string.Join(",", p3.Options.Select(o => o.CardCode ?? "null")));

            ui.Chooser = p => 0;
        }
    }
}
