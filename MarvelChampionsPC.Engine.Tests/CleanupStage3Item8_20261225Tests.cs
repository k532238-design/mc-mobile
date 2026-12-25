using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// 정리 3단계 항목8(2026-12-25) — 재판 진입 반응 공용 큐 + 공개 과정 연기(묶음1).
    /// B5 모킹버드 01083·03020/23022 · B1 에이전트 콜슨 08011/50047 ·
    /// B6 스파이더걸 04040/56011 · A2 브라더 부두 09012/56042 · A5 팔콘 03011/23014.
    /// 공개 중 진입 반응은 디스패치 공용 큐로 공개 종료 뒤 해결되고, 진입 맥락
    /// (손패 플레이 여부 등)이 플러시 때 복원된다.
    /// </summary>
    public static partial class Program
    {
        private static Card S8Minion(Game g, string code = "01172")
        {
            Card m = g.NewCard(code);
            m.Zone = Zone.Play;
            m.MaxHp = 10;
            m.EngagedWith = g.Active;
            g.Minions.Add(m);
            return m;
        }

        private static void CleanupStage3Item8_20261225(StubUi ui)
        {
            Section("정리 3단계 항목8 — 진입 반응 공용 큐 + 공개 과정 연기 (2026-12-25)");
            ui.MultiChooser = null; ui.PayOverride = null; ui.Chooser = p => 0;

            // ── 분류: 진입 반응만 연기, 진입 상태·난입·다른 격발은 즉시
            {
                bool forced;
                Check(Game.AllyEnterReactionDefers(CardDatabase.Get("01083"), out forced) && !forced &&
                      Game.AllyEnterReactionDefers(CardDatabase.Get("23022"), out forced) && !forced &&
                      Game.AllyEnterReactionDefers(CardDatabase.Get("08011"), out forced) && !forced &&
                      Game.AllyEnterReactionDefers(CardDatabase.Get("50047"), out forced) && !forced &&
                      Game.AllyEnterReactionDefers(CardDatabase.Get("04040"), out forced) && !forced &&
                      Game.AllyEnterReactionDefers(CardDatabase.Get("56011"), out forced) && !forced &&
                      Game.AllyEnterReactionDefers(CardDatabase.Get("09012"), out forced) && !forced &&
                      Game.AllyEnterReactionDefers(CardDatabase.Get("56042"), out forced) && !forced &&
                      Game.AllyEnterReactionDefers(CardDatabase.Get("03011"), out forced) && !forced &&
                      Game.AllyEnterReactionDefers(CardDatabase.Get("23014"), out forced) && !forced,
                    "항목8 분류 — 묶음1 10코드 전부 선택 반응 연기 대상");
                Check(Game.AllyEnterReactionDefers(CardDatabase.Get("01084"), out forced) && forced &&
                      Game.AllyEnterReactionDefers(CardDatabase.Get("56002"), out forced) && forced,
                    "항목8 분류 — 닉 퓨리·문 나이트는 강제 반응 연기");
                Check(!Game.AllyEnterReactionDefers(CardDatabase.Get("01066"), out forced) &&
                      !Game.AllyEnterReactionDefers(CardDatabase.Get("03012"), out forced) &&
                      !Game.AllyEnterReactionDefers(CardDatabase.Get("04020"), out forced) &&
                      !Game.AllyEnterReactionDefers(CardDatabase.Get("12011"), out forced),
                    "항목8 분류 — 카운터/강인함 진입 상태와 난입은 연기하지 않음");
            }

            // ── B5 모킹버드 3코드: 공개 중에는 묻지 않고, 공개 뒤 기절
            foreach (string code in new[] { "01083", "03020", "23022" })
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 42);
                g.Minions.Clear();
                Card minion = S8Minion(g);
                Card ally = CaPlay(g, g.Active, code);
                ui.Chooser = p => 0;
                int prompts0 = ui.Prompts.Count;
                g.BeginRevealScope();
                g.OnAllyEnter(ally);
                Check(ui.Prompts.Count == prompts0 && !minion.Stunned && !g.Villain.Stunned,
                    "B5 " + code + " 공개 중 진입 반응 대기(질문·기절 없음)");
                g.EndRevealScope();
                Check(ui.Prompts.Count > prompts0 && (minion.Stunned || g.Villain.Stunned),
                    "B5 " + code + " 공개 종료 뒤 반응 해결(적 기절)");
            }

            // ── B1 콜슨 거절: 탐색도 셔플도 없음 + 조종자 덱 (2인, 활성≠조종자)
            foreach (string code in new[] { "08011", "50047" })
            {
                Game g = CaDuo(ui);
                PlayerState p0 = g.Players[0], p1 = g.Players[1];
                Card prep = g.NewCard("08006");   // [[준비]] 특성
                prep.Zone = Zone.Deck; prep.Owner = p1;
                p1.Deck.Insert(0, prep);
                var order0 = p1.Deck.Select(c => c.Uid).ToList();
                int hand1 = p1.Hand.Count;
                Card ally = CaPlay(g, p1, code);
                g.ActiveIndex = 0;
                ui.Chooser = p => p.Title == "에이전트 콜슨" ? -1 : 0;
                g.OnAllyEnter(ally);
                Check(p1.Deck.Select(c => c.Uid).SequenceEqual(order0) && p1.Hand.Count == hand1,
                    "B1 " + code + " 거절하면 탐색·셔플 없음(조종자 덱 순서 그대로)");
            }

            // ── B1 콜슨 수락: 조종자 덱에서 찾아 조종자 손패로
            foreach (string code in new[] { "08011", "50047" })
            {
                Game g = CaDuo(ui);
                PlayerState p0 = g.Players[0], p1 = g.Players[1];
                foreach (PlayerState p in g.Players)
                {
                    p.Deck.RemoveAll(c => g.HasTrait(c, "Preparation"));
                    p.Discard.RemoveAll(c => g.HasTrait(c, "Preparation"));
                }
                Card prep1 = g.NewCard("08006");
                prep1.Zone = Zone.Deck; prep1.Owner = p1; p1.Deck.Add(prep1);
                Card prep0 = g.NewCard("08008");
                prep0.Zone = Zone.Deck; prep0.Owner = p0; p0.Deck.Add(prep0);
                Card ally = CaPlay(g, p1, code);
                g.ActiveIndex = 0;
                ui.Chooser = p => 0;
                g.OnAllyEnter(ally);
                Check(p1.Hand.Contains(prep1) && p0.Deck.Contains(prep0) && !p0.Hand.Contains(prep0),
                    "B1 " + code + " 조종자 덱에서 찾아 조종자 손패로(활성 플레이어 덱 아님)");
            }

            // ── B1 콜슨 공개 중 연기
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 42);
                g.Deck.RemoveAll(c => g.HasTrait(c, "Preparation"));
                g.Discard.RemoveAll(c => g.HasTrait(c, "Preparation"));
                Card prep = g.NewCard("08006");
                prep.Zone = Zone.Deck; prep.Owner = g.Active; g.Deck.Add(prep);
                Card ally = CaPlay(g, g.Active, "50047");
                ui.Chooser = p => 0;
                int prompts0 = ui.Prompts.Count;
                g.BeginRevealScope();
                g.OnAllyEnter(ally);
                Check(ui.Prompts.Count == prompts0 && !g.Hand.Contains(prep),
                    "B1 50047 공개 중 진입 반응 대기");
                g.EndRevealScope();
                Check(g.Hand.Contains(prep), "B1 50047 공개 종료 뒤 탐색 해결");
            }

            // ── B6 스파이더걸: 손패 플레이만 (놓기로는 발동 없음)
            foreach (string code in new[] { "04040", "56011" })
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 42);
                g.Minions.Clear();
                Card minion = S8Minion(g);
                Card ally = CaPlay(g, g.Active, code);
                ui.Chooser = p => 0;
                int prompts0 = ui.Prompts.Count;
                g.AllyEnteringFromHand = false;
                g.OnAllyEnter(ally);
                Check(ui.Prompts.Count == prompts0 && !minion.Stunned && !minion.Confused,
                    "B6 " + code + " 놓기(손패 플레이 아님)로는 발동하지 않음");
            }

            // ── B6 스파이더걸: 손패 플레이 + 공개 중이면 연기되고 맥락이 복원됨
            foreach (string code in new[] { "04040", "56011" })
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 42);
                g.Minions.Clear();
                Card minion = S8Minion(g);
                Card ally = CaPlay(g, g.Active, code);
                ui.Chooser = p => 0;
                int prompts0 = ui.Prompts.Count;
                g.BeginRevealScope();
                g.AllyEnteringFromHand = true;
                g.AllyEnteringByPlay = true;
                g.OnAllyEnter(ally);
                g.AllyEnteringFromHand = false;   // 진입 호출부가 플래그를 복원한 상황
                g.AllyEnteringByPlay = false;
                Check(ui.Prompts.Count == prompts0 && !minion.Stunned,
                    "B6 " + code + " 공개 중 진입 반응 대기");
                g.EndRevealScope();
                Check(minion.Stunned && minion.Confused,
                    "B6 " + code + " 공개 뒤 손패 플레이 맥락 복원돼 기절+혼란");
            }

            // ── A2 브라더 부두: 조종자 덱 맨 위 5장/조종자 손패 (2인)
            foreach (string code in new[] { "09012", "56042" })
            {
                Game g = CaDuo(ui);
                PlayerState p0 = g.Players[0], p1 = g.Players[1];
                p1.Deck.Clear();
                Card ev = g.NewCard("01078");   // 이벤트
                ev.Zone = Zone.Deck; ev.Owner = p1;
                for (int i = 0; i < 5; i++)
                {
                    Card filler = g.NewCard("01051");
                    filler.Zone = Zone.Deck; filler.Owner = p1;
                    p1.Deck.Add(filler);
                }
                p1.Deck[2] = ev;
                Card ally = CaPlay(g, p1, code);
                g.ActiveIndex = 0;
                ui.Chooser = p =>
                {
                    int i = p.Options.FindIndex(o => ReferenceEquals(o.Tag, ev));
                    return i >= 0 ? i : 0;
                };
                g.OnAllyEnter(ally);
                Check(p1.Hand.Contains(ev) && !p0.Hand.Contains(ev),
                    "A2 " + code + " 조종자 덱에서 찾아 조종자 손패로");
            }

            // ── A2 브라더 부두 거절: 덱을 보지도 섞지도 않음
            foreach (string code in new[] { "09012", "56042" })
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 42);
                var order0 = g.Deck.Select(c => c.Uid).ToList();
                Card ally = CaPlay(g, g.Active, code);
                ui.Chooser = p => -1;
                g.OnAllyEnter(ally);
                Check(g.Deck.Select(c => c.Uid).SequenceEqual(order0),
                    "A2 " + code + " 거절하면 덱 순서 그대로(셔플 없음)");
            }

            // ── A5 팔콘: 공개 중 연기, 공개 뒤 배반 수만큼 위협 제거 (확인)
            foreach (string code in new[] { "03011", "23014" })
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 42);
                Card treach = g.NewCard("01104");   // 배반
                treach.Zone = Zone.EncounterDeck;
                g.EncounterDeck.Insert(0, treach);
                g.EncounterDeck.Insert(1, g.NewCard("01109"));   // 배반 아님
                g.EncounterDeck.Insert(2, g.NewCard("01109"));
                g.SideSchemes.Clear();
                g.Threat = 5;
                Card ally = CaPlay(g, g.Active, code);
                ui.Chooser = p =>
                {
                    int i = p.Options.FindIndex(o => ReferenceEquals(o.Tag, g.MainScheme));
                    return i >= 0 ? i : 0;
                };
                int prompts0 = ui.Prompts.Count;
                g.BeginRevealScope();
                g.OnAllyEnter(ally);
                Check(ui.Prompts.Count == prompts0 && g.Threat == 5,
                    "A5 " + code + " 공개 중 진입 반응 대기");
                g.EndRevealScope();
                Check(g.Threat == 4,
                    "A5 " + code + " 공개 뒤 배반 1장만큼 위협 제거",
                    "threat=" + g.Threat);
            }

            // ── 강제 반응이 선택 반응보다 먼저 (같은 공개에서 함께 대기)
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 42);
                g.Minions.Clear();
                S8Minion(g);
                g.MainScheme.Threat = 5;
                Card fury = CaPlay(g, g.Active, "01084");
                Card mock = CaPlay(g, g.Active, "23022");
                ui.Chooser = p => 0;
                int prompts0 = ui.Prompts.Count;
                g.BeginRevealScope();
                g.OnAllyEnter(mock);
                g.OnAllyEnter(fury);
                Check(ui.Prompts.Count == prompts0, "항목8 강제+선택 동시 대기 — 공개 중 질문 없음");
                g.EndRevealScope();
                var titles = ui.Prompts.Skip(prompts0).Select(p => p.Title).ToList();
                Check(titles.IndexOf("닉 퓨리") >= 0 && titles.IndexOf("모킹버드") > titles.IndexOf("닉 퓨리"),
                    "항목8 강제 반응(닉 퓨리)이 선택 반응(모킹버드)보다 먼저 해결",
                    string.Join(",", titles));
            }

            // ── 진입 상태는 공개 중에도 즉시 (카운터·강인함)
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 42);
                Card hawk = CaPlay(g, g.Active, "03012");
                Card wm = CaPlay(g, g.Active, "04020");
                g.BeginRevealScope();
                g.OnAllyEnter(hawk);
                g.OnAllyEnter(wm);
                Check(hawk.Counters == 4 && wm.Tough,
                    "항목8 진입 상태(화살 카운터·강인함)는 공개 중에도 즉시 적용",
                    "counters=" + hawk.Counters + " tough=" + wm.Tough);
                g.EndRevealScope();
            }
        }
    }
}
