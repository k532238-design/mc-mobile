using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>v1.8.6 — 오상 님 피드백 18건 중 엔진에서 검증할 수 있는 항목.</summary>
    public static partial class Program
    {
        private static void V186(StubUi ui)
        {
            Game g;

            // ══════════════════════════════════════════ 1. 카드 특성(Traits)
            Section("v1.8.6 — 카드 특성 표시 (1)");
            Check(Game.TraitsText(CardDatabase.Get("09001a")) == "어벤져, 신비",
                "닥터 스트레인지 특성 '어벤져, 신비'", Game.TraitsText(CardDatabase.Get("09001a")));
            Check(Game.TraitsText(CardDatabase.Get("09018")) == "S.H.I.E.L.D.",
                "의료팀 특성은 한 덩어리 'S.H.I.E.L.D.'", Game.TraitsText(CardDatabase.Get("09018")));
            Check(Game.TraitsText(CardDatabase.Get("01083")) == "S.H.I.E.L.D., 스파이",
                "모킹버드 'S.H.I.E.L.D.' + '스파이' 분리", Game.TraitsText(CardDatabase.Get("01083")));
            Check(Game.TraitsText(CardDatabase.Get("01010a")) == "어벤져, 군인",
                "한글 특성 데이터도 그대로", Game.TraitsText(CardDatabase.Get("01010a")));
            int noTraitCrash = CardDatabase.All.Values.Count(d => Game.TraitsText(d) == null);
            Check(noTraitCrash == 0, "특성 없는 카드도 빈 문자열(예외 없음)");
            // 모든 특성의 한글명 전수 검사(A.I.M.·S.H.I.E.L.D. 예외 포함)는 정본
            // CardRulesValidationTests.cs 의 SmokeEveryCard() 한곳에서만 한다
            // (중복 제거, 검사 자체를 없앤 것이 아니다).

            // ══════════════════════════════════════════ 3. 미해금 시나리오 완전 숨김
            Section("v1.8.6 — 미해금 시나리오는 목록에 없다 (3)");
            var prog = Progress.CreateNew();
            prog.AutoSave = false;
            Check(prog.IsScenarioVisible(CardDatabase.Scenario("rhino")), "처음에는 라이노가 해금되어 보인다");
            // v3.7 (1-2) — 같은 코어 팩의 뒤 시나리오는 흑백으로 보인다.
            Check(!prog.IsScenarioUnlocked("klaw") && prog.IsScenarioVisible(CardDatabase.Scenario("klaw")),
                "미해금 클로는 흑백으로 보인다");
            prog.ApplyVictory("spider-man", "rhino", Difficulty.Normal, 5);
            Check(prog.IsScenarioUnlocked("klaw") && prog.IsScenarioVisible(CardDatabase.Scenario("klaw")),
                "라이노를 깨면 클로가 열린다");
            prog.ApplyVictory("spider-man", "klaw", Difficulty.Normal, 6);
            prog.ApplyVictory("spider-man", "ultron", Difficulty.Normal, 7);
            Check(prog.IsScenarioVisible(CardDatabase.Scenario("risky_business")), "울트론을 깨면 위험한 사업이 나타난다");
            Check(!prog.IsScenarioUnlocked("mutagen_formula") && prog.IsScenarioVisible(CardDatabase.Scenario("mutagen_formula")),
                "그린 고블린 1이 열리면 2는 흑백으로 보인다");
            Check(!prog.IsScenarioVisible(CardDatabase.Scenario("wrecking_crew")), "그린 고블린 2를 깨기 전에는 렉킹 크루가 보이지 않는다");
            prog.ApplyVictory("spider-man", "risky_business", Difficulty.Normal, 8);
            Check(prog.IsScenarioVisible(CardDatabase.Scenario("mutagen_formula")), "시나리오 1을 깨면 시나리오 2가 나타난다");
            Check(!prog.IsScenarioVisible(CardDatabase.Scenario("wrecking_crew")), "아직 렉킹 크루는 보이지 않는다");
            prog.ApplyVictory("spider-man", "mutagen_formula", Difficulty.Normal, 9);
            Check(prog.IsScenarioVisible(CardDatabase.Scenario("wrecking_crew")), "시나리오 2까지 깨면 렉킹 크루가 나타난다");

            // ══════════════════════════════════════════ 8. 플레이어당 최대 1장 문구
            Section("v1.8.6 — '플레이어당 최대 1장' 누락 전수 (8)");
            string[] maxOne = { "01057", "01065", "01081", "05023", "05033", "06018", "09020", "10018", "10031" };
            foreach (string code in maxOne)
                Check(CardDatabase.Get(code).Text.Contains("아무 플레이어에게 사용 가능합니다. 플레이어당 최대 1장."),
                    "아이템 8: " + code + " " + CardDatabase.Get(code).Ko);
            // Max 1 per player 번역 누락 전수 검사('플레이어마다 최대 1장' 변형 포함)는 정본
            // CardRulesValidationTests.cs 의 'Max 1 per player 번역 누락 없음' 검사 한곳에서만
            // 한다(중복 제거, 검사 자체를 없앤 것이 아니다). 위 9장 특정 문구 검사는 고유 검사로 유지.

            // ══════════════════════════════════════════ 9. 버린 카드에 따른 효과 표시
            Section("v1.8.6 — 버린 카드의 적용 효과 표시 (9)");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "drs");
            g.Form = Form.Hero;
            g.Minions.Clear();
            ui.Prompts.Clear();
            ui.Reveals.Clear();
            ui.RevealCaptions.Clear();
            ui.Chooser = p => 0;
            Card blast = GiveCard(g, "09004");
            Card topCard = g.NewCard("01089");            // 천재 — 정신 자원 카드
            topCard.Zone = Zone.Deck;
            g.Deck.Insert(0, topCard);
            g.PlayCard(blast);
            Check(ui.RevealCaptions.Count > 0, "아이템 9: 마법 폭발 — 버린 카드를 카드 확인 창으로 보여 준다");
            Check(ui.RevealCaptions.Any(c => c.StartsWith("01089|") && c.Contains("적용: 혼란")),
                "아이템 9: 버린 카드의 자원(정신)에 따른 적용 효과를 함께 적는다",
                string.Join(" / ", ui.RevealCaptions));

            // ══════════════════════════════════════════ 10. 아스트랄 투영
            Section("v1.8.6 — 아스트랄 투영: 확인만 하고 되돌린다 (10)");
            g = NewSetup(ui, "risky_business", Difficulty.Normal, "goblin_gimmicks", "drs");
            g.Form = Form.Hero;
            g.Minions.Clear();
            g.Threat = 6;
            ui.Chooser = p => 0;
            ui.Reveals.Clear();
            Card astral = GiveCard(g, "09003");
            Card peek = g.NewCard("01125");               // 부가 음모(부스트 2)
            g.EncounterDeck.Insert(0, peek);
            int encBefore = g.EncounterDeck.Count;
            int discBefore = g.EncounterDiscard.Count;
            peek.Zone = Zone.EncounterDeck;
            g.PlayCard(astral);
            Check(g.EncounterDeck.Count == encBefore, "아이템 10: 조우 덱 장수가 그대로(카드를 버리지 않는다)",
                g.EncounterDeck.Count + " / " + encBefore);
            Check(g.EncounterDeck.Count > 0 && g.EncounterDeck[0] == peek, "아이템 10: 본 카드는 맨 위에 그대로 남는다");
            Check(g.EncounterDiscard.Count == discBefore, "아이템 10: 조우 버린 더미로 가지 않는다");
            Check(g.Threat == 1, "아이템 10: 위협 3 + 부스트 2 = 5 제거", g.Threat.ToString());

            // ══════════════════════════════════════════ 11. 반응 창 — 여러 장 한 번에
            Section("v1.8.6 — 반응·난입 카드는 한 창에서 고른다 (11)");
            g = NewGame(ui);
            g.Form = Form.Hero;
            g.Minions.Clear();
            g.Hand.Clear();
            Card getBackUp = g.NewCard("05005");            // 여유 공간 — 피해 3 방지
            getBackUp.Zone = Zone.Hand; g.Hand.Add(getBackUp);
            Card barrierCard = g.NewCard("05017");          // 에너지 배리어 — 피해 1 방지(필드)
            barrierCard.Zone = Zone.Play; g.Play.Add(barrierCard);
            ui.Prompts.Clear();
            int firstWindowOptions = -1;
            bool twoInOne = false;
            ui.Chooser = p =>
            {
                if (p.Mode == ChoiceMode.Interrupt && p.Options.Any(o => o.Tag is ReactionOffer))
                {
                    if (firstWindowOptions < 0)
                    {
                        firstWindowOptions = p.Options.Count;
                        twoInOne = p.Options.Count >= 2;
                    }
                    return p.Options.Count > 1 ? 0 : -1;    // 첫 장을 쓰고, 다음 창에서는 넘어간다
                }
                if (p.Mode == ChoiceMode.Interrupt) return -1;
                return 0;
            };
            int hp0 = g.Identity.Damage;
            g.HitIdentity(5, "테스트");
            Check(twoInOne, "아이템 11: 쓸 수 있는 반응 카드가 한 창에 목록으로 나온다", firstWindowOptions.ToString());
            // v1.9.9 — 피해를 받기 전에 쓰는 카드는 '난입' 타이밍이므로 창 제목도 `… 난입!` 로 바뀌었다.
            Check(ui.Prompts.Any(p => p.Title != null && p.Title.Contains("난입")),
                "아이템 11: 창 제목에 단계 이름이 붙은 '난입'이 들어간다",
                string.Join(" / ", ui.Prompts.Select(p => p.Title)));
            Check(!g.Hand.Contains(getBackUp), "아이템 11: 고른 반응 카드(여유 공간)가 실제로 쓰인다");
            Check(g.Identity.Damage - hp0 == 2, "아이템 11: 여유 공간의 피해 3 방지가 적용된다(5 → 2)",
                (g.Identity.Damage - hp0).ToString());

            // 같은 반응 카드 두 장을 이어서 쓰기 — 여유 공간을 두 번 쓸 수 있다
            g = NewGame(ui);
            g.Form = Form.Hero;
            g.Minions.Clear();
            g.Hand.Clear();
            for (int i = 0; i < 2; i++) { Card c = g.NewCard("05005"); c.Zone = Zone.Hand; g.Hand.Add(c); }
            Card bar2 = g.NewCard("05017"); bar2.Zone = Zone.Play; g.Play.Add(bar2);
            ui.Prompts.Clear();
            int usedCards = 0;
            ui.Chooser = p =>
            {
                if (p.Mode == ChoiceMode.Interrupt && p.Options.Any(o => o.Tag is ReactionOffer))
                {
                    // 0번(여유 공간)을 계속 고른다 → 여유 공간이 없어질 때까지 이어진다.
                    int idx = p.Options.ToList().FindIndex(o => o.Tag is ReactionOffer r && r.Code == "05005");
                    if (idx < 0) return -1;
                    usedCards++;
                    return idx;
                }
                if (p.Mode == ChoiceMode.Interrupt) return -1;
                return 0;
            };
            int hp1 = g.Identity.Damage;
            g.HitIdentity(9, "테스트");
            Check(usedCards == 2, "아이템 11: 같은 반응 카드도 이어서 두 번 쓸 수 있다", usedCards.ToString());
            Check(g.Hand.All(c => c.Def.Code != "05005"), "아이템 11: 여유 공간 2장이 모두 손을 떠났다");
            Check(g.Identity.Damage - hp1 == 3, "아이템 11: 방지 3 + 3 = 피해 3만 받는다", (g.Identity.Damage - hp1).ToString());

            // ══════════════════════════════════════════ 12. 인보케이션 덱 재셔플
            Section("v1.8.6 — 인보케이션 덱 5장이 떨어지면 재사용 (12)");
            g = NewSetup(ui, "risky_business", Difficulty.Normal, "goblin_gimmicks", "drs");
            Check(g.InvocationDeck.Count == 5, "닥터 스트레인지 인보케이션 덱 5장", g.InvocationDeck.Count.ToString());
            int encDeck = g.EncounterDeck.Count;
            for (int i = 0; i < 5; i++) g.DiscardInvocation("테스트");
            // v3.16.39 — 공식 룰대로 덱이 비는 즉시 재셔플(6번째 시도를 기다리지 않는다).
            Check(g.InvocationDeck.Count == 5 && g.InvocationDiscard.Count == 0,
                "5장을 다 버리면 즉시 버린 더미를 섞어 다시 만든다",
                g.InvocationDeck.Count + " / " + g.InvocationDiscard.Count);
            Card again = g.DiscardInvocation("테스트");
            Check(again != null && g.InvocationDeck.Count == 4 && g.InvocationDiscard.Count == 1,
                "재셔플된 덱에서 계속 버릴 수 있다",
                g.InvocationDeck.Count + " / " + g.InvocationDiscard.Count);
            Check(g.EncounterDeck.Count == encDeck, "재셔플에 조우 카드 추가 페널티가 없다");

            // ══════════════════════════════════════════ 14. 죽은 하수인은 공격하지 않는다
            Section("v1.8.6 — 빌런 공격 중 죽은 하수인은 활성화하지 않는다 (14)");
            g = NewGame(ui);
            g.Form = Form.Hero;
            g.Minions.Clear();
            Card dead = g.NewCard("01102");
            dead.Zone = Zone.Play;
            dead.MaxHp = dead.Def.Hp;
            g.Minions.Add(dead);
            g.Minions.Remove(dead);           // 빌런 공격 중 효과로 처치된 상태
            dead.Zone = Zone.EncounterDiscard;
            int hpBefore = g.Identity.Damage;
            ui.Chooser = p => 0;
            g.MinionActivation(dead);
            Check(g.Identity.Damage == hpBefore, "아이템 14: 이미 처치된 하수인은 공격하지 않는다",
                g.Identity.Damage.ToString());
            Check(g.Log.Any(l => l.Contains("이미 처치되어")), "아이템 14: 로그로 알린다");

            // ══════════════════════════════════════════ 15. 최대 체력 감소 → 현재 체력도 감소
            Section("v1.8.6 — 최대 체력이 줄면 현재 체력도 줄어든다 (15)");
            g = NewSetup(ui, "risky_business", Difficulty.Normal, "goblin_gimmicks", "ms-marvel");
            g.Form = Form.Hero;
            Card grit = g.NewCard("05023");   // 인내력 — 체력 +3
            g.Play.Add(grit);
            g.RecalcIdentity();
            int boosted = g.Identity.MaxHp;
            Check(boosted == CardDatabase.Get("05001a").Hp + 3, "인내력으로 최대 체력 +3 반영",
                boosted + " / 기본 " + CardDatabase.Get("05001a").Hp);
            g.Identity.Damage = g.Identity.MaxHp - 1;
            g.DiscardFromPlay(grit, "테스트");
            g.RecalcIdentity();
            Check(g.Identity.MaxHp == boosted - 3, "인내력을 버리면 최대 체력 -3", g.Identity.MaxHp + " / " + boosted);
            Check(g.Identity.Damage == g.Identity.MaxHp, "현재 체력도 함께 줄어 0이 된다",
                "피해 " + g.Identity.Damage + " / 최대 " + g.Identity.MaxHp);
            Check(g.GameEnded && !g.PlayerWon, "누적 피해가 최대 체력 이상이면 즉시 패배");

            // ══════════════════════════════════════════ 16. 영웅 기절!/혼란! 배너
            Section("v1.8.6 — 영웅도 기절!/혼란! 배너 (16)");
            g = NewGame(ui);
            g.Form = Form.Hero;
            g.Minions.Clear();
            g.AddStatus(g.Identity, Status.Stunned, "기절");
            ui.Anims.Clear();
            ui.Chooser = p => 0;
            g.HeroBasicAttack();
            Check(ui.Anims.Any(a => a.StartsWith("Status|") && a.Contains("기절!")),
                "기절 상태로 공격하면 화면 가운데 '기절!'", string.Join(" / ", ui.Anims));
            g = NewGame(ui);
            g.Form = Form.Hero;
            g.Minions.Clear();
            g.Threat = 3;
            g.AddStatus(g.Identity, Status.Confused, "혼란");
            ui.Anims.Clear();
            g.HeroBasicThwart();
            Check(ui.Anims.Any(a => a.StartsWith("Status|") && a.Contains("혼란!")),
                "혼란 상태로 저지하면 화면 가운데 '혼란!'", string.Join(" / ", ui.Anims));
            g = NewGame(ui);
            ui.Anims.Clear();
            g.AddStatus(g.Identity, Status.Stunned, "기절");
            Check(ui.Anims.Any(a => a.StartsWith("Status|") && a.Contains("기절!")),
                "기절이 걸릴 때도 '기절!' 배너");

            // ══════════════════════════════════════════ 17. 강제 선택에는 넘어간다가 없다
            Section("v1.8.6 — 넘어간다 없는 강제 선택 (17)");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.Minions.Clear();
            ui.Prompts.Clear();
            ui.Chooser = p => -1;
            g.PutMinion(g.NewCard("01110"));
            ChoicePrompt hydra = ui.Prompts.FirstOrDefault(p => p.Title == "하이드라 폭파병");
            Check(hydra != null, "하이드라 폭파병 선택 창이 뜬다");
            Check(hydra != null && !hydra.Cancelable, "하이드라 폭파병은 반드시 골라야 한다(넘어간다 없음)");
            Check(hydra != null && !hydra.Options.Any(o => o.Label.Contains("넘어간다")),
                "선택지에 '넘어간다'가 없다", hydra == null ? "" : string.Join(" / ", hydra.Options.Select(o => o.Label)));
        }
    }
}
