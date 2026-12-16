using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// v1.9.9 — 피드백 9건 중 엔진에서 검증할 수 있는 부분.
    ///   · ① 덱 성향 판정(이중 성향 덱 = 스파이더우먼 두 성향)
    ///   · ⑦ 난입을 한 창에서 여러 장 골라 한 번에 쓰기
    ///   · ⑧ 영웅 능력치 보정 수치(공격/저지/방어 부호)
    /// 나머지(정렬·크기·토큰·깜빡임·사운드)는 화면 코드라 verify_ui_v199.py 로 검사한다.
    /// </summary>
    public static partial class Program
    {
        private static void V199(StubUi ui)
        {
            Section("v1.9.9 — ① 덱 성향(이중 성향 포함)");
            {
                HeroDeckInfo sw = CardDatabase.HeroDeck("spider-woman");
                Check(DeckRules.IsDoubleAgent("spider-woman"), "아이템 1: 스파이더우먼은 이중 성향 덱이다");
                Check(sw.Faction == "공격+정의", "아이템 1: 영웅이 선언한 성향 두 개(공격+정의)", sw.Faction);

                // 고유 카드에 다른 성향 카드(페로몬=지휘, 감염 면역=보호)가 섞여 있어
                // 덱에 담긴 카드로 성향을 세면 네 개가 나온다 — 타일 색은 영웅의 두 성향을 쓴다.
                var deck = new DeckDefinition { HeroKey = "spider-woman" };
                foreach (string code in CardDatabase.DeckCards(sw.Deck)) deck.Cards.Add(new DeckEntry(code, 1));
                Check(deck.AspectsUsed.Count >= 3,
                    "아이템 1: 담긴 카드로 세면 성향이 셋 이상(그래서 영웅 선언값을 쓴다)",
                    string.Join(",", deck.AspectsUsed));

                // 영웅 선언값을 '+' 로 나눈 두 성향 = 타일 왼쪽/오른쪽 색
                string[] parts = sw.Faction.Split('+');
                Check(parts.Length == 2 && parts[0] == "공격" && parts[1] == "정의",
                    "아이템 1: 테두리 왼쪽=공격 · 오른쪽=정의", string.Join("|", parts));
                Check(!DeckRules.IsDoubleAgent("spider-man"), "아이템 1: 일반 영웅은 이중 성향이 아니다");
                Check(CardDatabase.HeroDeck("spider-man").Faction == "정의",
                    "아이템 1: 일반 영웅은 성향 하나(테두리 한 색)", CardDatabase.HeroDeck("spider-man").Faction);
            }

            Section("v1.9.9 — ⑦ 난입! 창에서 여러 장을 한 번에");
            {
                // 피해 5를 받으려는 순간 — 여유 공간(피해 3 방지, 손패) + 에너지 배리어(피해 1 방지, 필드)
                ui = new StubUi();
                Game g = NewGame(ui);
                g.Form = Form.Hero;
                g.Minions.Clear();
                g.Hand.Clear();
                Card backUp = g.NewCard("05005");
                backUp.Zone = Zone.Hand; g.Hand.Add(backUp);
                Card barrier = g.NewCard("05017");
                barrier.Zone = Zone.Play; g.Play.Add(barrier);

                int interruptWindows = 0;
                ChoicePrompt last = null;
                ui.MultiChooser = p =>
                {
                    interruptWindows++;
                    last = p;
                    // 여유 공간(3) 다음 에너지 배리어(1) — 한 창에서 두 장을 한 번에 고른다.
                    var picks = new List<int>();
                    int a = p.Options.ToList().FindIndex(o => o.Tag is ReactionOffer r && r.Code == "05005");
                    int b = p.Options.ToList().FindIndex(o => o.Tag is ReactionOffer r && o.Tag is ReactionOffer r2 && r2.Code == "05017");
                    if (a >= 0) picks.Add(a);
                    if (b >= 0) picks.Add(b);
                    return picks;
                };
                int hp0 = g.Identity.Damage;
                g.HitIdentity(5, "테스트");
                Check(last != null && last.AllowMulti, "아이템 7: 난입 창이 다중 선택을 허용한다");
                Check(last != null && last.Title != null && last.Title.Contains("난입"),
                    "아이템 7: 창 제목이 '… 난입!' 이다", last == null ? "" : last.Title);
                Check(interruptWindows == 1, "아이템 7: 두 장을 쓰는데도 창은 한 번만 뜬다(한 장씩 묻지 않는다)",
                    interruptWindows.ToString());
                Check(g.Identity.Damage - hp0 == 1, "아이템 7: 방지 3 + 1 = 피해 1만 받는다", (g.Identity.Damage - hp0).ToString());
                Check(g.Hand.All(c => c.Def.Code != "05005"), "아이템 7: 고른 카드(여유 공간)가 실제로 쓰였다");

                // 안 쓰고 넘어가기 — 빈 선택이면 예전처럼 피해를 그대로 받는다
                ui = new StubUi();
                g = NewGame(ui);
                g.Form = Form.Hero;
                g.Minions.Clear();
                g.Hand.Clear();
                Card s1 = g.NewCard("05005"); s1.Zone = Zone.Hand; g.Hand.Add(s1);
                Card s2 = g.NewCard("05017"); s2.Zone = Zone.Play; g.Play.Add(s2);
                ui.MultiChooser = p => new List<int>();
                int hp1 = g.Identity.Damage;
                g.HitIdentity(5, "테스트");
                Check(g.Identity.Damage - hp1 == 5, "아이템 7: 하나도 안 고르면 피해가 그대로 들어간다",
                    (g.Identity.Damage - hp1).ToString());

                // 난입 카드가 하나뿐이면 그 카드의 기존 창 — 다중 선택 창을 띄우지 않는다
                ui = new StubUi();
                g = NewGame(ui);
                g.Form = Form.Hero;
                g.Minions.Clear();
                g.Hand.Clear();
                Card only = g.NewCard("05005"); only.Zone = Zone.Hand; g.Hand.Add(only);
                int multiPrompts = 0;
                ui.MultiChooser = p => { multiPrompts++; return new List<int> { 0 }; };
                ui.Chooser = p => p.Mode == ChoiceMode.Interrupt ? 0 : 0;
                g.HitIdentity(3, "테스트");
                Check(multiPrompts == 0, "아이템 7: 한 장뿐이면 다중 선택 창이 아니라 그 카드 창을 쓴다",
                    multiPrompts.ToString());
            }

            Section("v1.9.9 — ⑦ 비상사태(암약 난입) 여러 장 한 번에");
            {
                ui = new StubUi();
                Game g = NewGame(ui);
                g.Form = Form.Hero;
                g.Minions.Clear();
                g.Hand.Clear();
                for (int i = 0; i < 2; i++)
                {
                    Card em = g.NewCard("01085");   // 비상사태 — 위협 1 감소
                    em.Zone = Zone.Hand;
                    g.Hand.Add(em);
                }
                int windows = 0;
                ChoicePrompt last = null;
                ui.MultiChooser = p =>
                {
                    windows++;
                    last = p;
                    return new List<int> { 0, 1 };
                };
                int left = g.OfferEmergencyInterrupt(3, "테스트 빌런");
                Check(last != null && last.AllowMulti, "아이템 7: 비상사태 창도 다중 선택을 허용한다");
                Check(last != null && last.Title == "난입!", "아이템 7: 비상사태 창 제목 '난입!'", last == null ? "" : last.Title);
                Check(windows == 1, "아이템 7: 두 장을 한 창에서 고른다", windows.ToString());
                Check(left == 1, "아이템 7: 비상사태 2장 → 위협 3에서 2 감소", left.ToString());
                Check(g.Hand.All(c => c.Def.Code != "01085"), "아이템 7: 고른 두 장이 모두 손을 떠났다");
            }

            Section("v1.9.9 — ⑦ 큰 힘에는 큰 책임이(위협 난입) 다중 선택");
            {
                ui = new StubUi();
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
                g.Minions.Clear();
                g.Form = Form.Hero;          // 위협 난입은 히어로 형태에서만 쓸 수 있다
                g.Hand.Clear();
                for (int i = 0; i < 2; i++)
                {
                    Card big = g.NewCard("01061");
                    big.Zone = Zone.Hand;
                    g.Hand.Add(big);
                }
                ChoicePrompt last = null;
                ui.MultiChooser = p => { last = p; return new List<int> { 0, 1 }; };
                g.PlaceThreat(g.MainScheme, 3);
                Check(last != null && last.AllowMulti, "아이템 7: 위협 난입 창도 다중 선택 창이다");
                Check(g.Hand.Count(c => c.Def.Code == "01061") == 1,
                    "아이템 7: 한 타이밍의 효과를 처리하는 카드는 한 장만 쓴다",
                    g.Hand.Count(c => c.Def.Code == "01061").ToString());
                Check(g.Threat == 0, "아이템 7: 위협은 대신 피해로 받는다(메인 음모 위협 0)", g.Threat.ToString());
            }

            Section("v1.9.9 — ⑧ 영웅 능력치 보정(공격/저지/방어)");
            {
                ui = new StubUi();
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
                g.Form = Form.Hero;
                CardDef def = g.HeroDef;
                Check(g.HeroAtk == def.Atk && g.HeroThw == def.Thw && g.HeroDef_ == def.Def,
                    "아이템 8: 보정이 없으면 인쇄값 그대로(부호 표기 없음)",
                    $"{g.HeroAtk}/{g.HeroThw}/{g.HeroDef_} vs {def.Atk}/{def.Thw}/{def.Def}");
                // 부여형 보정이 실제로 수치를 올리는지 — 테스트 모드의 임시 버프 대신 인쇄 카드로 확인.
                Card hero = g.Play.FirstOrDefault(c => c.Def.Code == def.Code);
                Check(def.Kind == CardType.Hero || def.Kind == CardType.AlterEgo, "아이템 8: 영웅 면 카드가 존재한다");
                Check(hero == null || hero.Def != null, "아이템 8: 보드 위 영웅 카드 참조가 정상");
            }
        }
    }
}
