using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    public static partial class Program
    {
        // 직전 판 영웅(그루트)이 새 게임 영웅 선택(스파이더우먼)을 덮지 않는다
        // (2026-12-17 지시서 4번 — 보드에 그루트 일상·손패가 먼저 뜨던 문제의 엔진 쪽 회귀 그물.
        //  화면 잔상 자체는 PC ResetGameplayUi/모바일 보드 초기화가 지운다).
        private static void NewGameHeroSelection(StubUi ui)
        {
            Section("새 게임 영웅 선택 — 직전 판 영웅 잔상 방지");

            // 직전 판: 그루트
            var prev = new Game(ui, 4242);
            prev.NewGame(new GameSetup("drang", Difficulty.Normal, "band_of_badoon", "groot"));
            Check(prev.HeroDef.Code == "16001a", "직전 판 영웅은 그루트", prev.HeroDef.Code);
            prev.Abandoned = true;

            // 새 판: 스파이더우먼 + 콜렉터 II(박물관 탈출) 전문가 — 셋업 선택창이 떠도
            // 그 시점의 영웅이 이미 스파이더우먼이어야 한다.
            var promptHeroes = new List<string>();
            Game g = null;
            var prevChooser = ui.Chooser;
            ui.Chooser = p =>
            {
                if (g != null && g.HeroDef != null) promptHeroes.Add(g.HeroDef.Code);
                return 0;
            };
            try
            {
                g = new Game(ui, 777);
                g.NewGame(new GameSetup("collector2", Difficulty.Expert, "menagerie_medley", "spider-woman"));
            }
            finally { ui.Chooser = prevChooser; }

            Check(g.Setup.HeroKey == "spider-woman", "새 판 셋업 영웅은 스파이더우먼", g.Setup.HeroKey);
            Check(g.HeroDef.Code == "04031a", "새 판 히어로 면은 스파이더우먼", g.HeroDef.Code);
            Check(g.AlterDef.Code == "04031b" && g.Identity.Def.Code == "04031b",
                "새 판 일상 면은 제시카 드류", g.Identity.Def.Code);
            Check(g.Form == Form.AlterEgo, "새 판은 일상 형태로 시작");
            Check(g.Hand.All(c => !c.Def.Code.StartsWith("160")),
                "새 판 손패에 그루트 덱 카드가 없음",
                string.Join(",", g.Hand.Select(c => c.Def.Code)));
            Check(g.Villain != null && (g.Villain.Def.Code == "16080a" || g.Villain.Def.Code == "16081a"),
                "빌런은 콜렉터", g.Villain != null ? g.Villain.Def.Code : "null");
            Check(promptHeroes.All(code => code == "04031a"),
                "셋업 선택창 시점 영웅도 스파이더우먼",
                string.Join(",", promptHeroes));

            // 같은 Game 객체를 재사용해 다시 시작해도(처음부터 경로) 영웅이 바뀐다.
            g.NewGame(new GameSetup("rhino", Difficulty.Normal, "bomb_scare", "groot"));
            Check(g.HeroDef.Code == "16001a" && g.Identity.Def.Code == "16001b",
                "재시작 시 고른 영웅으로 교체", g.HeroDef.Code + "/" + g.Identity.Def.Code);
            Check(g.Hand.All(c => c.Def.Code != "04031a" && c.Def.Code != "04031b"),
                "재시작 손패에 스파이더우먼 아이덴티티 없음");
        }
    }
}
