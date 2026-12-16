using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// v2.0.1 — 오상 님 피드백 1~20번 중 엔진에서 확인할 것들.
    ///
    ///  9) 어벤져스 맨션 — 1인은 묻지 않고 본인이 뽑는다 / 2인은 플레이어를 고른다(원작 재판 문구).
    /// 10) 에너지 채널 — 표시·활성·결제 목록이 같은 목록(에너지가 없으면 [에너지 소비] 비활성).
    /// 11) 협공 — 히어로 형태에서 빌런 공격에 부스트 카드를 뽑아 공개한다.
    /// 13) 라이노 '쇄도'(01106) — 히어로는 공격(쇄도 없음) / 일상은 쇄도.
    ///  5) 2인 빌런 단계 — 부스트를 뽑기 전에 그 플레이어의 매트로 먼저 넘어간다(FocusPlayer).
    /// </summary>
    public static partial class Program
    {
        private static void V201PatchTests()
        {
            Section("v2.0.1 — 피드백 확인(맨션·에너지 채널·협공·쇄도·매트 선행 전환)");
            var ui = new StubUi();

            // ── 9) 어벤져스 맨션 01091 — 1인은 선택 창 없이 본인 드로우
            {
                var u1 = new StubUi();
                Game g = NewSetup(u1, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
                Card mansion = g.NewCard("01091");
                mansion.Zone = Zone.Play; g.Play.Add(mansion);
                int before = g.Hand.Count;
                int prompts = u1.Prompts.Count;
                u1.Chooser = p => 0;
                g.ActivateCard(mansion);
                Check(g.Hand.Count == before + 1, "맨션(1인): 선택 창 없이 본인이 1장 뽑는다", (g.Hand.Count - before).ToString());
                Check(u1.Prompts.Count == prompts, "맨션(1인): 플레이어 선택 창이 뜨지 않는다");
                Check(CardDatabase.Get("01091").Text.Contains("플레이어 1명을 정합니다"),
                    "맨션 효과문: 재판 문구로 갱신", CardDatabase.Get("01091").Text);
                Check(CardDatabase.Get("01091").TextEn.Contains("choose a player"), "맨션 영문: choose a player(원문 그대로)");
            }

            // ── 9) 2인 — 플레이어를 고른다(본인 / 동료)
            {
                var u2 = new StubUi();
                Game g = NewDuoForV201(u2);
                Card mansion = g.NewCard("01091");
                mansion.Zone = Zone.Play; g.Play.Add(mansion);
                int p1Before = g.Players[0].Hand.Count;
                int p2Before = g.Players[1].Hand.Count;
                u2.MultiChooser = null;
                u2.Chooser = p => p.Title.Contains("맨션") ? 1 : 0;   // 두 번째 플레이어
                g.ActivateCard(mansion);
                ChoicePrompt pick = u2.Prompts.LastOrDefault(p => p.Title.Contains("맨션"));
                Check(pick != null && pick.Options.Count == 2, "맨션(2인): 플레이어 1명을 고르는 창(2지선다)",
                    pick != null ? pick.Options.Count.ToString() : "창 없음");
                Check(g.Players[1].Hand.Count == p2Before + 1, "맨션(2인): 고른 플레이어가 뽑는다",
                    (g.Players[1].Hand.Count - p2Before).ToString());
                Check(g.Players[0].Hand.Count == p1Before, "맨션(2인): 고르지 않은 플레이어는 그대로");
            }

            // ── 11) 협공 01189 — 히어로: 빌런 공격에 부스트 카드가 열린다
            {
                var u3 = new StubUi();
                Game g = NewSetup(u3, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
                g.Form = Form.Hero;
                u3.Chooser = p => p.IndexOfTag("none") >= 0 ? p.IndexOfTag("none") : 0;
                u3.Boosts.Clear();
                g.ResolveTreachery(g.NewCard("01189"));
                Check(u3.Boosts.Count >= 1 || u3.BoostDetails.Count >= 1, "협공(히어로): 빌런 공격 부스트 카드 공개",
                    (u3.Boosts.Count + u3.BoostDetails.Count).ToString());
                Check(!g.Log.Any(l => l.Contains("협공!") && l.Contains("공개")), "협공(히어로): 쇄도가 아니다");
            }

            // ── 13) 라이노 '쇄도' 01106 — 히어로는 공격, 일상은 쇄도
            {
                var u4 = new StubUi();
                Game g = NewSetup(u4, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
                g.Form = Form.Hero;
                u4.Chooser = p => p.IndexOfTag("none") >= 0 ? p.IndexOfTag("none") : 0;
                int hpBefore = g.Identity.Damage;
                int revealBefore = u4.Prompts.Count(p => p.Mode == ChoiceMode.EncounterReveal);
                g.ResolveTreachery(g.NewCard("01106"));
                Check(g.Identity.Damage > hpBefore, "쇄도 카드(히어로): 라이노가 공격한다",
                    (g.Identity.Damage - hpBefore).ToString());
                Check(!g.Log.Any(l => l.Contains("쇄도!")), "쇄도 카드(히어로): 쇄도(추가 공개) 없음",
                    string.Join(" | ", g.Log.Where(l => l.Contains("쇄도")).Take(3)));
                Check(u4.Prompts.Count(p => p.Mode == ChoiceMode.EncounterReveal) == revealBefore,
                    "쇄도 카드(히어로): 조우 카드를 더 공개하지 않는다");

                var u5 = new StubUi();
                Game g2 = NewSetup(u5, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
                g2.Form = Form.AlterEgo;
                u5.Chooser = p => p.IndexOfTag("none") >= 0 ? p.IndexOfTag("none") : 0;
                foreach (string code in new[] { "01101", "01102" })
                {
                    Card c = g2.NewCard(code); c.Zone = Zone.EncounterDeck; g2.EncounterDeck.Insert(0, c);
                }
                int revBefore = u5.Prompts.Count(p => p.Mode == ChoiceMode.EncounterReveal);
                int facedownBefore = g2.Active.FacedownEncounters.Count;
                g2.ResolveTreachery(g2.NewCard("01106"));
                // v3.15.13 — RRG 1.8: 쇄도는 즉시 공개하지 않고 뒷면 조우 카드 1장을 받는다.
                Check(u5.Prompts.Count(p => p.Mode == ChoiceMode.EncounterReveal) == revBefore,
                    "쇄도 카드(일상): 쇄도 직후에는 조우 카드를 아직 공개하지 않는다");
                Check(g2.Active.FacedownEncounters.Count == facedownBefore + 1,
                    "쇄도 카드(일상): 쇄도로 뒷면 조우 카드 1장을 받는다",
                    g2.Active.FacedownEncounters.Count.ToString());
                Check(g2.Log.Any(l => l.Contains("쇄도!") && l.Contains("뒷면 조우 카드 1장을 받습니다")),
                    "쇄도 카드(일상): 뒷면으로 받았다는 로그",
                    string.Join(" | ", g2.Log.Where(l => l.Contains("쇄도")).Take(3)));
                // 빌런 페이즈 4단계 공개: 받은 뒷면 조우 카드는 그때 공개한다.
                g2.Wave3RevealFacedownEncounters();
                Check(u5.Prompts.Count(p => p.Mode == ChoiceMode.EncounterReveal) > revBefore,
                    "쇄도 카드(일상): 뒷면 조우 카드를 공개할 때 공개 프롬프트가 뜬다");
                Check(g2.Active.FacedownEncounters.Count == 0,
                    "쇄도 카드(일상): 공개한 뒤 뒷면 조우 카드 줄이 빈다");
            }

            // ── 14) 2인 뒷면 조우 공개 순서 — 선 플레이어부터, 자기 줄을 먼저 다 비운다 (v3.15.14)
            // RRG 1.8 REVEAL: 각 플레이어(플레이어 순서)가 자기 뒷면 카드를 받은 순서대로 전부 공개.
            // 2P가 선 플레이어일 때, 2P의 쇄도로 생긴 카드가 1P 카드보다 먼저 공개돼야 한다.
            {
                var u7 = new StubUi();
                Game g = NewDuoForV201(u7);
                g.FirstPlayerIndex = 1;   // 2P(인덱스 1)가 선 플레이어
                g.Players[1].Form = Form.AlterEgo;   // 01106 '쇄도'가 일상 효과를 내게
                Card surgeCard = g.NewCard("01106");   // 2P 앞: 일상 → 쇄도
                Card p1Card = g.NewCard("01101");      // 1P 앞: 하이드라 용병(하수인, 추가 프롬프트 없음)
                g.Players[1].FacedownEncounters.Add(surgeCard);
                g.Players[0].FacedownEncounters.Add(p1Card);
                // 01106의 쇄도로 조우 덱 맨 위에서 뒷면으로 받을 카드: 01102 샌드맨(하수인, 추가 프롬프트 없음).
                Card chained = g.NewCard("01102");
                chained.Zone = Zone.EncounterDeck;
                g.EncounterDeck.Insert(0, chained);
                int revBefore = u7.Prompts.Count(p => p.Mode == ChoiceMode.EncounterReveal);
                g.Wave3RevealFacedownEncounters();
                List<ChoicePrompt> reveals = u7.Prompts.Skip(revBefore)
                    .Where(p => p.Mode == ChoiceMode.EncounterReveal).ToList();
                List<string> codes = reveals.Select(p => p.PickedCard != null ? p.PickedCard.Def.Code : "?").ToList();
                List<int> owners = reveals.Select(p => p.PlayerIndex).ToList();
                Check(reveals.Count == 3, "2인 뒷면 공개: 뒷면 카드 3장이 모두 공개된다", reveals.Count.ToString());
                Check(codes.Count == 3 && codes[0] == "01106" && codes[1] == "01102" && codes[2] == "01101",
                    "2인 뒷면 공개: 선 플레이어(2P) 카드 → 그 플레이어의 쇄도 카드 → 1P 카드 순서",
                    string.Join(",", codes));
                Check(owners.Count == 3 && owners[0] == 1 && owners[1] == 1 && owners[2] == 0,
                    "2인 뒷면 공개: 프롬프트의 플레이어가 선 플레이어(2P)부터", string.Join(",", owners));
                Check(g.Players[0].FacedownEncounters.Count == 0 && g.Players[1].FacedownEncounters.Count == 0,
                    "2인 뒷면 공개: 공개 뒤 양쪽 뒷면 줄이 빈다");
            }

            // ── 5) 2인 빌런 단계 — 부스트 전에 그 플레이어 매트로 먼저 넘어간다
            {
                var u6 = new StubUi();
                Game g = NewDuoForV201(u6);
                g.Form = Form.Hero;
                u6.Chooser = p => p.IndexOfTag("none") >= 0 ? p.IndexOfTag("none") : 0;
                u6.Focused.Clear();
                g.EndPlayerPhase();   // 1P 턴 종료
                if (!g.GameEnded) g.EndPlayerPhase();   // 2P 턴 종료 → 빌런 단계
                Check(u6.Focused.Count >= 2, "2인 빌런 단계: 플레이어마다 매트로 먼저 전환", string.Join(",", u6.Focused));
                Check(u6.Focused.Take(2).SequenceEqual(new[] { 0, 1 }) || u6.Focused.Take(2).SequenceEqual(new[] { 1, 0 }),
                    "2인 빌런 단계: 활성화 순서대로 매트 전환", string.Join(",", u6.Focused.Take(3)));

                // 부스트 카드를 뽑기 **전에** 그 플레이어 매트로 넘어갔는가 — 이벤트 순서로 확인.
                int firstBoost = u6.Events.FindIndex(e => e.StartsWith("boost:"));
                int focusBefore = firstBoost < 0 ? -1 : u6.Events.Take(firstBoost).ToList().FindLastIndex(e => e.StartsWith("focus:"));
                Check(firstBoost >= 0 && focusBefore >= 0, "2인: 첫 부스트 공개보다 매트 전환이 먼저",
                    firstBoost >= 0 && focusBefore >= 0 ? string.Join(",", u6.Events.Take(firstBoost + 1)) : "부스트 없음");
            }
        }

        private static Game NewDuoForV201(StubUi ui, int seed = 4242)
        {
            var setup = new GameSetup("rhino", Difficulty.Normal, "bomb_scare", "spider-man")
            { PlayerCount = 2, HeroKey2 = "captain-marvel" };
            var g = new Game(ui, seed);
            ui.Chooser = p =>
            {
                if (p.Mode == ChoiceMode.Interrupt && p.Cancelable) return -1;
                for (int i = 0; i < p.Options.Count; i++) if (p.Options[i].Enabled) return i;
                return p.Options.Count > 0 ? 0 : -1;
            };
            g.NewGame(setup);
            return g;
        }
    }
}
