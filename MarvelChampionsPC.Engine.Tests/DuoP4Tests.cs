using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// v2.0 Phase 4 — 화살표 매트 전환 UI 계약 + P3 이관(시나리오 셋업 배선) 검증.
    ///
    /// 화면(WPF)은 이 환경에서 띄울 수 없으므로, UI 가 의지하는 **엔진 계약**을 고정한다.
    ///  · 예전 ChoicePrompt.PlayerIndex/PlayerLabel · Choice.PlayerIndex (매트 자동 전환)
    ///  · 시작 메인 음모(1B) '공개될 때'의 "각 플레이어" 배선 (울트론 01137b = 플레이어당 드론 1)
    ///  · 플레이어별 멀리건(MulliganFor)
    /// UI 쪽 정적 검사는 verify_ui_v2000.py(G5)가 맡는다.
    /// </summary>
    public static partial class Program
    {
        private static void RunDuoP4Tests()
        {
            var ui = new StubUi();
            ui.Chooser = DefaultDuoChoice;

            Section("v2.0 P4 — 시나리오 셋업 배선 (울트론 1B · P3 이관)");

            // 1) 2인 울트론: 01137b '공개될 때' — 각 플레이어가 덱 맨 위 1장을 뒷면 드론으로.
            Game g = NewDuo(ui, "ultron", Difficulty.Normal, null, "iron-man", "thor");
            Check(g.MainScheme != null && g.MainScheme.Def.Code == "01137b", "울트론 1B(01137b)로 시작", SafeCode(g.MainScheme));
            int drones = g.Minions.Count(m => m.Origin != null);
            Check(drones == 2, "울트론 1B 셋업: 플레이어당 뒷면 드론 1장 → 드론 2장", drones.ToString());
            int d1 = g.Minions.Count(m => m.Origin != null && m.EngagedWith == g.Players[0]);
            int d2 = g.Minions.Count(m => m.Origin != null && m.EngagedWith == g.Players[1]);
            Check(d1 == 1 && d2 == 1, "드론이 플레이어마다 1장씩 교전", d1 + " / " + d2);
            Check(g.Players[0].Deck.Count == 33 && g.Players[1].Deck.Count == 34,
                "드론 1장씩 = 덱 40 → 손패(아이언맨 6·토르 5) 뽑고 1장 드론(33/34)", g.Players[0].Deck.Count + " / " + g.Players[1].Deck.Count);

            // 2) 1인 회귀 — 울트론은 지금까지처럼 드론 1장
            var soloUi = new StubUi();
            Game solo = NewSetup(soloUi, "ultron", Difficulty.Normal, null, "iron-man");
            int soloDrones = solo.Minions.Count(m => m.Origin != null);
            Check(soloDrones == 1, "1인 울트론 셋업: 드론 1장(변화 없음)", soloDrones.ToString());

            // 3) 카드 층 — 01138a · 01139a '공개될 때'도 플레이어당 1장(지금 시나리오 데이터에서는 1B만 셋업에 걸린다)
            foreach (string code in new[] { "01138a", "01139a" })
            {
                Game gg = NewDuo(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", "captain-marvel");
                int before = gg.Minions.Count;
                bool handled = gg.DuoEachPlayerMainSchemeRevealed(gg.NewCard(code));
                int added = gg.Minions.Count - before;
                Check(handled && added == 2, code + " 공개: 각 플레이어가 드론 1장(2장)", (handled ? "handled/" : "no/") + added);
            }

            // 4) 2A 로 넘어가면 01138a '공개될 때'로 각 플레이어가 드론 1장 (v3.15.5)
            {
                Game gg = NewDuo(ui, "ultron", Difficulty.Normal, null, "iron-man", "thor");
                gg.Minions.RemoveAll(m => m.Origin != null);   // 셋업 드론을 치운 뒤
                gg.Threat = gg.MainSchemeMax;
                int before = gg.Minions.Count;
                gg.AdvanceMainScheme();
                Check(SafeCode(gg.MainScheme) == "01138b", "울트론 음모 진행 → 01138b", SafeCode(gg.MainScheme));
                Check(gg.Minions.Count == before + 2,
                    "2A(01138a) 공개: 각 플레이어가 드론 1장 (v3.15.5 — 예전에는 2인에서 0장)",
                    (gg.Minions.Count - before).ToString());
            }

            Section("v2.0 P4 — 매트 자동 전환 계약 (ChoicePrompt.PlayerIndex)");

            // 5) 방어 창은 '맞는 플레이어'를 가리킨다 — 2P 차례에 공격받으면 PlayerIndex = 1
            {
                Game gg = NewDuo(ui);
                gg.ActiveIndex = 1;
                ui.Chooser = p => p.Mode == ChoiceMode.Defense ? p.IndexOfTag("none") : DefaultDuoChoice(p);
                int promptCount = ui.Prompts.Count;
                gg.AttackPlayerCore(3, false, false, "테스트");
                ChoicePrompt def = ui.Prompts.Skip(promptCount).FirstOrDefault(p => p.Mode == ChoiceMode.Defense);
                Check(def != null && def.PlayerIndex == 1, "방어 창 PlayerIndex = 공격받는 플레이어(1)", def == null ? "none" : def.PlayerIndex.ToString());
                Check(def != null && def.PlayerLabel == gg.Players[1].Label, "방어 창 PlayerLabel = 플레이어 2", def == null ? "none" : def.PlayerLabel);
                ui.Chooser = DefaultDuoChoice;
            }

            // 6) 조우 카드 공개 창도 그 카드를 받는 플레이어를 가리킨다
            {
                Game gg = NewDuo(ui);
                int before = ui.Prompts.Count;
                SetDuoEncounterDeck(gg, "01118");              // 배반 카드 1장
                gg.RevealEncounterCard("테스트", gg.Players[1]);
                ChoicePrompt rev = ui.Prompts.Skip(before).FirstOrDefault(p => p.Mode == ChoiceMode.EncounterReveal);
                Check(rev != null && rev.PlayerIndex == 1, "조우 공개 창 PlayerIndex = 받는 플레이어(1)", rev == null ? "none" : rev.PlayerIndex.ToString());
            }

            // 7) "플레이어 1명을 골라" 창 — 선택지마다 PlayerIndex, 창 자체는 특정 플레이어를 가리키지 않는다
            {
                Game gg = NewDuo(ui);
                int before = ui.Prompts.Count;
                ui.Chooser = DefaultDuoChoice;
                PlayerState picked = gg.ChooseOnePlayer("대상 플레이어");
                ChoicePrompt pp = ui.Prompts.Skip(before).FirstOrDefault(p => p.Title == "대상 플레이어");
                Check(pp != null, "플레이어 선택 창이 떴다");
                Check(pp != null && pp.PlayerIndex == -1, "플레이어 선택 창은 한 명을 미리 가리키지 않는다(-1)", pp == null ? "none" : pp.PlayerIndex.ToString());
                bool indexed = pp != null && pp.Options.Count == 2 &&
                               pp.Options[0].PlayerIndex == 0 && pp.Options[1].PlayerIndex == 1;
                Check(indexed, "선택지마다 PlayerIndex(0,1)가 채워진다", pp == null ? "none" : string.Join(",", pp.Options.Select(o => o.PlayerIndex)));
                Check(picked != null && picked.Index == 0, "기본 선택은 지금 플레이어(첫 선택지)", picked == null ? "none" : picked.Index.ToString());
            }

            // 8) 교차 방어 선택지에도 PlayerIndex 가 실린다
            {
                Game gg = NewDuo(ui);
                gg.Players[1].Form = Form.Hero;
                gg.Players[1].Identity.Exhausted = false;
                gg.ActiveIndex = 0;
                ui.Chooser = p =>
                {
                    if (p.Mode != ChoiceMode.Defense) return DefaultDuoChoice(p);
                    int k = p.Options.IndexOf(p.Options.FirstOrDefault(o => (o.Tag as string) == "crosshero:1"));
                    return k >= 0 ? k : p.IndexOfTag("none");
                };
                int before = ui.Prompts.Count;
                gg.AttackPlayerCore(3, false, false, "테스트");
                ChoicePrompt def = ui.Prompts.Skip(before).FirstOrDefault(p => p.Mode == ChoiceMode.Defense);
                Choice cross = def != null ? def.Options.FirstOrDefault(o => (o.Tag as string) == "crosshero:1") : null;
                Check(cross != null, "교차 방어 선택지가 있다(다른 플레이어 히어로)");
                Check(cross != null && cross.PlayerIndex == 1, "교차 방어 선택지 PlayerIndex = 1", cross == null ? "none" : cross.PlayerIndex.ToString());
                Check(gg.LastDefenderPlayer != null && gg.LastDefenderPlayer.Index == 1, "교차 방어하면 공격 대상이 그 플레이어로 바뀐다",
                    gg.LastDefenderPlayer == null ? "none" : gg.LastDefenderPlayer.Index.ToString());
                ui.Chooser = DefaultDuoChoice;
            }

            Section("v2.0 P4 — 플레이어별 멀리건 (MulliganFor)");

            // 9) 1P 만 멀리건 — 2P 손패·덱은 그대로
            {
                Game gg = NewDuo(ui);
                List<Card> p0Hand = gg.Players[0].Hand.ToList();
                List<string> p1Hand = gg.Players[1].Hand.Select(c => c.Uid).ToList();
                int p1Deck = gg.Players[1].Deck.Count;
                gg.MulliganFor(gg.Players[0], new List<Card> { p0Hand[0], p0Hand[1] });
                Check(gg.Players[0].Hand.Count == 6, "1P 멀리건 후 손패 6장", gg.Players[0].Hand.Count.ToString());
                Check(gg.Players[0].Hand.All(c => c.Uid != p0Hand[0].Uid && c.Uid != p0Hand[1].Uid),
                    "1P 가 고른 두 장은 손패에 없다");
                Check(gg.Players[1].Hand.Select(c => c.Uid).SequenceEqual(p1Hand), "2P 손패는 그대로");
                Check(gg.Players[1].Deck.Count == p1Deck, "2P 덱도 그대로", gg.Players[1].Deck.Count + "/" + p1Deck);
            }

            Section("v2.0 P4 — 매트 전환 UI 상태 (엔진 값)");

            // 10) 두 매트의 영웅·덱·플레이 영역이 서로 독립
            {
                Game gg = NewDuo(ui);
                Check(gg.Players[0].HeroDef.Code != gg.Players[1].HeroDef.Code, "두 플레이어의 영웅이 다르다",
                    gg.Players[0].HeroDef.Code + "/" + gg.Players[1].HeroDef.Code);
                using (gg.As(gg.Players[1]))
                {
                    Check(gg.Identity == gg.Players[1].Identity, "As(2P) 안에서는 Identity 가 2P 것");
                    Check(gg.Hand == gg.Players[1].Hand, "As(2P) 안에서는 Hand 가 2P 것");
                }
                Check(gg.Identity == gg.Players[0].Identity, "As 블록을 나오면 1P 로 복귀");
                Check(gg.ActiveIndex == 0, "ActiveIndex 도 원래대로", gg.ActiveIndex.ToString());
            }
        }

        private static string SafeCode(Card c)
        {
            return c == null || c.Def == null ? "null" : c.Def.Code;
        }
    }
}
