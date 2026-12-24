using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>v1.8.5 — 46건 전수 패치 검증(엔진 규칙).</summary>
    public static partial class Program
    {
        private static void V185(StubUi ui)
        {
            Game g;

            CardRulesValidation();

            // ══════════════════════════════════════════ 4. 자원 아이콘 개수만큼 나란히 (2026-12-15)
            Section("자원 아이콘 표기 — 접지 않고 개수만큼 (4)");
            Check(CardText.Clean("[mental] [mental] 자원을 소모") == "[mental] [mental] 자원을 소모",
                "같은 자원 두 개도 접지 않고 토큰 두 개 그대로", CardText.Clean("[mental] [mental] 자원을 소모"));
            Check(CardText.Clean("[mental][physical][physical] 자원을 소비") == "[mental][physical][physical] 자원을 소비",
                "드랭의 창(16064)처럼 붙은 토큰도 그대로 — 육체 아이콘 2개");
            Check(CardText.IconsKo("physical", 2) == "육체 육체", "아이콘 문구는 '육체 육체'", CardText.IconsKo("physical", 2));
            Check(CardText.IconsKo("physical", 1) == "육체 1", "1개는 기존 라벨대로 '육체 1'");
            Check(CardText.IconsKo("wild", 3) == "만능 만능 만능", "세 개는 세 번 나란히");
            // '자원 ×N' 표기 전수 검사는 정본 CardRulesValidationTests.cs 의
            // '자원 ×N 표기' 검사 한곳에서만 한다.
            Check(CardDatabase.Get("01141").Text.Contains("[mental] [mental]"),
                "데이터 토큰 두 개가 화면에서 아이콘 두 개로 그려진다",
                CardDatabase.Get("01141").Text.Split('\n').Last());

            // ══════════════════════════════════════════ 11. 만능 1장이 3개를 채우지 않는다
            Section("v1.8.5 — 만능 자원 배분 (11)");
            var wildTwo = new ResourceOption { Id = "w2", Type = "wild", Value = 2 };
            var wildOne = new ResourceOption { Id = "w1", Type = "wild", Value = 1 };
            var energyOne = new ResourceOption { Id = "e1", Type = "energy", Value = 1 };
            var physOne = new ResourceOption { Id = "p1", Type = "physical", Value = 1 };
            Check(!PaymentRules.Satisfied("emp", new[] { wildTwo }),
                "만능 ×2 한 장으로 에너지·정신·육체 3개를 채울 수 없다");
            Check(PaymentRules.Satisfied("emp", new[] { wildTwo, energyOne }),
                "만능 ×2 + 에너지 1이면 3개를 채운다");
            Check(!PaymentRules.Satisfied("emp", new[] { wildOne, physOne }),
                "만능 1 + 육체 1 로는 3개를 채울 수 없다");
            Check(PaymentRules.Satisfied("pp", new[] { wildTwo }), "만능 ×2 한 장으로 육체 2개는 채운다");
            Check(!PaymentRules.Satisfied("pp", new[] { wildOne }), "만능 1 한 장으로 육체 2개는 못 채운다");
            Check(PaymentRules.Describe("pp") == "육체 · 육체", "요구 문구는 아이콘 개수만큼 '육체 · 육체'", PaymentRules.Describe("pp"));
            Check(PaymentRules.Describe("mpp") == "정신 · 육체 · 육체", "드랭의 창 요구 문구", PaymentRules.Describe("mpp"));
            Check(PaymentRules.Describe("emp") == "에너지 · 정신 · 육체", "혼합 요구 문구", PaymentRules.Describe("emp"));

            // ══════════════════════════════════════════ 26. 호박 폭탄 해제 요구
            Section("v1.8.5 — 호박 폭탄 해제 자원 (26)");
            g = NewSetup(ui, "risky_business", Difficulty.Normal, "goblin_gimmicks", "spider-man");
            g.Form = Form.Hero;
            Card bomb = g.NewCard("02021");
            bomb.Host = g.Villain;
            g.Villain.Attachments.Add(bomb);
            foreach (Card c in g.Hand.ToList()) g.DiscardFromHand(c);
            for (int i = 0; i < 2; i++) { Card r = g.NewCard("01090"); r.Zone = Zone.Hand; g.Hand.Add(r); }   // 육체 2
            ui.Pays.Clear();
            ui.Chooser = p => 0;
            g.ActivateAttachment(bomb);
            PaymentRequest bombReq = ui.Pays.LastOrDefault(p => p.Title.Contains("호박 폭탄"));
            Check(bombReq != null, "호박 폭탄 해제 결제 창이 뜬다");
            Check(bombReq != null && bombReq.RequireMix == "pp", "요구는 육체 2개('pp')", bombReq == null ? "없음" : bombReq.RequireMix);
            Check(bombReq != null && bombReq.Message.Length == 0, "결제 창에 '~ 고르세요' 문구가 없다",
                bombReq == null ? "없음" : bombReq.Message);
            Check(!g.Villain.Attachments.Contains(bomb), "육체 2개로 호박 폭탄을 버린다");

            // ══════════════════════════════════════════ 12. 강화 드론 제거 → 버프 즉시 해제
            Section("v1.8.5 — 강화 드론 제거 (12)");
            g = NewSetup(ui, "ultron", Difficulty.Normal, "under_attack", "spider-man");
            Card env = g.UltronDronesEnv;
            Check(env != null && g.Drones.Count > 0, "울트론 드론 환경·드론이 준비된다");
            Card boostAttachment = g.NewCard("01142");
            boostAttachment.Host = env;
            env.Attachments.Add(boostAttachment);
            g.RefreshDroneStats();
            int boostedAtk = g.Drones[0].Def.Atk;
            Check(boostedAtk == 2, "강화 드론이 붙으면 드론 공격 2", boostedAtk.ToString());
            g.DiscardFromPlay(boostAttachment, "테스트");
            Check(g.DroneBonus == 0, "강화 드론을 버리면 보정이 사라진다", g.DroneBonus.ToString());
            Check(g.Drones[0].Def.Atk == 1 && g.Drones[0].MaxHp == 1, "드론 수치가 즉시 1/1로 돌아온다",
                g.Drones[0].Def.Atk + "/" + g.Drones[0].MaxHp);

            // ══════════════════════════════════════════ 15. 인내력 버리기 → 사망
            Section("v1.8.5 — 최대 체력 감소 사망 (15)");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.Form = Form.Hero;
            Card endurance = g.NewCard("05023");
            endurance.Zone = Zone.Play;
            g.Play.Add(endurance);
            g.RecalcIdentity();
            int maxWith = g.Identity.MaxHp;
            g.Identity.Damage = maxWith - 1;      // 체력 1
            g.DiscardFromPlay(endurance, "테스트");
            Check(g.Identity.MaxHp == maxWith - 3, "인내력을 버리면 최대 체력 -3", g.Identity.MaxHp.ToString());
            Check(g.GameEnded && !g.PlayerWon, "누적 피해가 최대 체력 이상이면 패배", g.Log.LastOrDefault());

            // ══════════════════════════════════════════ 23. 그린 고블린 공개 시 간접 피해
            Section("v1.8.5 — 그린 고블린 공개 효과 (23)");
            g = NewSetup(ui, "risky_business", Difficulty.Normal, "goblin_gimmicks", "spider-man");
            g.Form = Form.Hero;
            ui.Chooser = p => 0;   // 간접 피해는 히어로가 받는다
            int hpBefore = g.Identity.Damage;
            g.FlipGoblinForm(true);
            Check(g.Identity.Damage == hpBefore + 3, "그린 고블린 (I) 공개: 히어로가 피해 3",
                (g.Identity.Damage - hpBefore).ToString());

            // ══════════════════════════════════════════ 28. 캡틴 아메리카의 헬멧
            Section("v1.8.5 — 캡틴 아메리카의 헬멧 (28)");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "captain-america");
            g.Form = Form.Hero;
            Card helmet = g.NewCard("03008");
            helmet.Zone = Zone.Play;
            g.Play.Add(helmet);
            g.Identity.Damage = g.Identity.MaxHp;
            ui.Chooser = p => p.Title != null && p.Title.Contains("헬멧") ? 0 : 0;
            g.DealDamage(g.Identity, 4, false, "테스트");
            Check(!g.GameEnded, "헬멧이 쓰러짐을 막는다");
            Check(g.Identity.Damage == g.Identity.MaxHp - 1, "체력 1로 버틴다",
                (g.Identity.MaxHp - g.Identity.Damage).ToString());
            Check(!g.Play.Contains(helmet), "헬멧은 버려진다");

            // ══════════════════════════════════════════ 35. 거미줄 포획
            Section("v1.8.5 — 거미줄 포획 (35)");
            g = NewSetup(ui, "risky_business", Difficulty.Normal, "goblin_gimmicks", "spider-man");
            g.Form = Form.Hero;
            g.FlipGoblinForm(true);
            Card web = g.NewCard("01009");
            web.Host = g.Villain;
            g.Villain.Attachments.Add(web);
            ui.Chooser = p => 0;
            g.RiskyBusinessActivation();
            Check(g.Villain.Stunned, "그린 고블린의 공격을 취소하고 기절시킨다");
            Check(!g.Villain.Attachments.Contains(web), "거미줄 포획 카드가 버려진다");

            g = NewSetup(ui, "ultron", Difficulty.Normal, "under_attack", "spider-man");
            g.Form = Form.Hero;
            Card minion = g.NewCard("01143");
            g.PutMinion(minion);
            Card web2 = g.NewCard("01009");
            web2.Host = minion;
            minion.Attachments.Add(web2);
            ui.Chooser = p => 0;
            g.MinionAttack(minion);
            Check(minion.Stunned, "하수인에게 붙은 거미줄 포획도 공격을 취소한다");

            // ══════════════════════════════════════════ 37. 향상된 스파이더센스
            Section("v1.8.5 — 향상된 스파이더센스 (37)");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.Form = Form.Hero;
            foreach (Card c in g.Hand.ToList()) g.DiscardFromHand(c);
            Card ess = g.NewCard("01004"); ess.Zone = Zone.Hand; g.Hand.Add(ess);
            for (int i = 0; i < 6; i++) { Card r = g.NewCard("01088"); r.Zone = Zone.Hand; g.Hand.Add(r); }
            Card treach = g.NewCard("01187");   // 습격 — 히어로 형태면 빌런이 공격
            treach.Zone = Zone.EncounterDeck;
            g.EncounterDeck.Insert(0, treach);
            ui.Prompts.Clear();
            int damageBefore = g.Identity.Damage;
            ui.Chooser = p =>
            {
                if (p.Mode == ChoiceMode.Interrupt && p.PreviewCode == "01004") return 0;
                return 0;
            };
            g.RevealEncounterCard("테스트");
            Check(ui.Prompts.Any(p => p.Title == "향상된 스파이더센스"), "향상된 스파이더센스 창이 뜬다",
                string.Join("/", ui.Prompts.Select(p => p.Title)));
            Check(g.Identity.Damage == damageBefore, "배반 효과(빌런 공격)가 무효화된다",
                (g.Identity.Damage - damageBefore).ToString());
            Check(!g.Hand.Contains(ess) && g.Discard.Contains(ess), "카드를 버린다");

            // ══════════════════════════════════════════ 40. 필사의 방어 → 준비
            Section("v1.8.5 — 필사의 방어 (40)");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.Form = Form.Hero;
            foreach (Card c in g.Hand.ToList()) g.DiscardFromHand(c);
            Card dd = g.NewCard("09015"); dd.Zone = Zone.Hand; g.Hand.Add(dd);
            for (int i = 0; i < 6; i++) { Card r = g.NewCard("01088"); r.Zone = Zone.Hand; g.Hand.Add(r); }
            ui.Prompts.Clear();
            ui.Chooser = p =>
            {
                if (p.Title == "필사의 방어") return 0;
                if (p.Mode == ChoiceMode.Defense) return p.IndexOfTag("hero");
                return 0;
            };
            g.AttackPlayer(2, false, false, "테스트");   // 방어력 3 → 피해 0
            Check(g.Identity.Damage == 0, "피해를 받지 않았다", g.Identity.Damage.ToString());
            Check(ui.Prompts.Any(p => p.Title == "필사의 방어"), "필사의 방어 창이 뜬다");
            Check(!g.Identity.Exhausted, "피해 0이면 히어로가 준비된다");

            // ══════════════════════════════════════════ 42. 의료팀 카운터
            Section("v1.8.5 — 의료팀·감시팀 카운터 (42)");
            Check(Game.PrintedCounters("01080") == 3, "의료팀(코어) 카운터 3");
            Check(Game.PrintedCounters("09018") == 3, "의료팀(재판) 카운터 3");
            Check(Game.PrintedCounters("08016") == 3, "감시팀(재판) 카운터 3");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            Card medInHand = g.NewCard("09018");
            medInHand.Zone = Zone.Hand;
            Check(medInHand.Counters == Game.PrintedCounters("09018"), "카드가 만들어질 때 카운터 수는 동일", medInHand.Counters.ToString());
            medInHand.Zone = Zone.Play;
            g.Play.Add(medInHand);
            g.InitEntryCounters(medInHand);
            Check(medInHand.Counters == 3, "플레이에 들어오면 카운터 3", medInHand.Counters.ToString());
            g.ResetCard(medInHand);
            Check(medInHand.Counters == 0, "버려지면 카운터 0", medInHand.Counters.ToString());

            // ══════════════════════════════════════════ 43. 경호 — 빌런 직접 공격 차단
            Section("v1.8.5 — 경호 (43)");
            g = NewSetup(ui, "mutagen_formula", Difficulty.Normal, "goblin_gimmicks", "spider-man");
            g.Form = Form.Hero;
            Card thrall = g.NewCard("02024");
            g.PutMinion(thrall);
            int villainDamage = g.Villain.Damage;
            ui.Chooser = p => 0;
            g.HeroAttackTarget(g.Villain);
            Check(g.Villain.Damage == villainDamage, "경호 하수인이 있으면 빌런을 직접 공격할 수 없다",
                (g.Villain.Damage - villainDamage).ToString());
            Check(!g.Identity.Exhausted, "공격이 막히면 히어로도 소진되지 않는다");
            Check(CardDatabase.Get("02024").Text.Trim() == "경호.", "정발판 명칭은 '경호'", CardDatabase.Get("02024").Text);
            // '경계' 표기 전수 검사('경계 수준' 고유명칭 제외 포함)는 정본
            // CardRulesValidationTests.cs 의 금지 문자열 검사 한곳에서만 한다(중복 제거, 검사 폐지 아님).

            // ══════════════════════════════════════════ 44. 보호의 결계 — 히어로 난입
            Section("v1.8.5 — 보호의 결계 일상 차단 (44)");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.Form = Form.AlterEgo;
            foreach (Card c in g.Hand.ToList()) g.DiscardFromHand(c);
            Card ward = g.NewCard("09007"); ward.Zone = Zone.Hand; g.Hand.Add(ward);
            for (int i = 0; i < 6; i++) { Card r = g.NewCard("01088"); r.Zone = Zone.Hand; g.Hand.Add(r); }
            Card t1 = g.NewCard("01187"); t1.Zone = Zone.EncounterDeck;
            g.EncounterDeck.Insert(0, t1);
            ui.Prompts.Clear();
            ui.Chooser = p => p.Options.Count - 1;
            g.RevealEncounterCard("테스트");
            Check(!ui.Prompts.Any(p => p.Title == "보호의 결계"), "일상 형태에서는 보호의 결계를 제안하지 않는다");
            Check(g.Hand.Contains(ward), "카드는 손에 그대로 남는다");

            // ══════════════════════════════════════════ 14. 강제 선택 창에는 '넘어간다'가 없다
            Section("v1.8.5 — 강제 선택 (14)");
            g = NewSetup(ui, "ultron", Difficulty.Normal, "under_attack", "spider-man");
            g.Form = Form.Hero;
            Card raid = g.NewCard("01151");   // 습격 — 위협 2 또는 피해 3
            g.PutSideScheme(raid, "테스트");
            ui.Prompts.Clear();
            ui.Chooser = p => p.Cancelable ? -1 : 0;
            g.ResolveEncounter(raid);
            ChoicePrompt forced = ui.Prompts.FirstOrDefault(p => p.Title != null && p.Title.Contains("습격"));
            Check(forced != null, "습격 선택 창이 뜬다");
            Check(forced != null && !forced.Cancelable, "강제 선택이라 '넘어간다'가 없다(취소 불가)");

            // ══════════════════════════════════════════ 33. 해금 조건 미리 보이지 않기
            Section("v1.8.5 — 시나리오 미리 보기 (33)");
            var prog = Progress.CreateNew();
            // v3.7 (1-2) — 같은 팩의 뒤 시나리오는 흑백으로 보이고, 아직 열리지 않은 팩은 보이지 않는다.
            Check(prog.IsScenarioVisible(CardDatabase.Scenario("rhino")), "라이노는 처음부터 보인다");
            Check(!prog.IsScenarioUnlocked("klaw") && prog.IsScenarioVisible(CardDatabase.Scenario("klaw")),
                "미해금 클로는 흑백으로 보인다");
            Check(!prog.IsScenarioUnlocked("ultron") && prog.IsScenarioVisible(CardDatabase.Scenario("ultron")),
                "미해금 울트론도 흑백으로 보인다");
            Check(!prog.IsScenarioVisible(CardDatabase.Scenario("risky_business")), "그린 고블린은 울트론 전에는 안 보인다");
            prog.Data.UnlockedScenarios.Add("klaw");
            Check(prog.IsScenarioVisible(CardDatabase.Scenario("klaw")), "해금된 클로는 보인다");
            Check(!prog.IsScenarioUnlocked("ultron") && prog.IsScenarioVisible(CardDatabase.Scenario("ultron")),
                "해금 전 울트론은 흑백으로 보인다");
            Check(!prog.IsScenarioVisible(CardDatabase.Scenario("risky_business")), "울트론이 열려도 그린 고블린은 아직 안 보인다");

            // ══════════════════════════════════════════ 44. 처음부터 — 일상 형태로 시작
            Section("v1.8.5 — 처음부터 리셋 (44)");
            var restarted = new Game(ui, 909);
            restarted.NewGame(new GameSetup("rhino", Difficulty.Normal, "bomb_scare", "spider-man"));
            Check(restarted.Form == Form.AlterEgo, "새 판은 항상 일상 형태로 시작한다", restarted.Form.ToString());
            Check(restarted.MaxHandSize == CardDatabase.Get("01001b").Hand, "손패 크기도 일상 기준(6장)",
                restarted.MaxHandSize + " / " + CardDatabase.Get("01001b").Hand);
            restarted.Form = Form.Hero;
            restarted.NewGame(new GameSetup("rhino", Difficulty.Normal, "bomb_scare", "spider-man"));
            Check(restarted.Form == Form.AlterEgo, "히어로 형태였어도 다시 시작하면 일상", restarted.Form.ToString());
            Check(restarted.Hand.Count == 6, "시작 손패는 6장", restarted.Hand.Count.ToString());

            // ══════════════════════════════════════════ 34. 반응! 단계 명칭
            Section("v1.8.5 — 반응 단계 명칭 (34)");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.Form = Form.Hero;
            Check(g.StageLabel == "플레이어 단계", "기본 단계 이름은 '플레이어 단계'", g.StageLabel);
            string duringEncounter = null;
            ui.Chooser = p =>
            {
                if (p.Mode == ChoiceMode.EncounterReveal && duringEncounter == null) duringEncounter = g.StageLabel;
                return p.IndexOfTag("none") >= 0 ? p.IndexOfTag("none") : 0;
            };
            g.EndPlayerPhase();
            Check(duringEncounter == "조우 단계", "조우 카드 공개 중에는 '조우 단계'", duringEncounter ?? "없음");
            Check(g.StageLabel == "플레이어 단계", "빌런 페이즈가 끝나면 다시 '플레이어 단계'", g.StageLabel);

            // ══════════════════════════════════════════ 45. 보호의 힘(재판 포함) 자원 2배
            Section("v1.8.5 — 보호의 힘 2종 통일 (45)");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            foreach (Card c in g.Hand.ToList()) g.DiscardFromHand(c);
            Card power = g.NewCard("09017"); power.Zone = Zone.Hand; g.Hand.Add(power);
            var protectionCard = CardDatabase.All.Values.First(d => d.Faction == Faction.Protection && d.Kind == CardType.Event);
            var protInstance = g.NewCard(protectionCard.Code);
            protInstance.Zone = Zone.Hand;
            g.Hand.Add(protInstance);
            var protOpts = g.BuildPaymentOptions(protInstance);
            ResourceOption powerOpt = protOpts.FirstOrDefault(o => o.Card == power);
            Check(powerOpt != null && powerOpt.Value == 2, "보호 카드 비용에는 보호의 힘이 만능 2",
                powerOpt == null ? "없음" : powerOpt.Value.ToString());
            var aggressionCard = CardDatabase.All.Values.First(d => d.Faction == Faction.Aggression && d.Kind == CardType.Event);
            var aggrInstance = g.NewCard(aggressionCard.Code);
            aggrInstance.Zone = Zone.Hand;
            g.Hand.Add(aggrInstance);
            var aggrOpts = g.BuildPaymentOptions(aggrInstance);
            ResourceOption powerOpt2 = aggrOpts.FirstOrDefault(o => o.Card == power);
            Check(powerOpt2 != null && powerOpt2.Value == 1, "다른 성향 카드에는 만능 1",
                powerOpt2 == null ? "없음" : powerOpt2.Value.ToString());
            Check(CardDatabase.Get("09017").Text.Contains("[[보호]]"), "재판본 문구도 보호", CardDatabase.Get("09017").Text);

            // ══════════════════════════════════════════ 3. 울트론 음모 진행 · 빌런 단계 독립
            Section("v3.11.1 — 울트론 음모 진행은 빌런 단계를 넘기지 않는다 (3)");
            g = NewSetup(ui, "ultron", Difficulty.Normal, "under_attack", "spider-man");
            g.Form = Form.Hero;
            ui.PhaseChanges.Clear();
            ui.SchemeAdvances.Clear();
            g.MainStageIndex = 0;
            g.MainScheme = g.NewCard("01137b");
            g.MainScheme.Zone = Zone.Play;
            g.Threat = g.MainSchemeMax;
            ui.Chooser = p => (p.Title != null && p.Title.Contains("난입")) ? -1 : 0;
            g.PlaceThreat(g.MainScheme, 1, "테스트");
            Check(ui.SchemeAdvances.Count > 0, "음모 진행 창은 뜬다", string.Join(" / ", ui.SchemeAdvances));
            Check(!ui.PhaseChanges.Any(x => x.Contains("01135")),
                "메인 음모 완료로 울트론 II가 나오지 않는다", string.Join(" / ", ui.PhaseChanges));
            Check(g.VillainStage == 0 && g.Villain.Def.Code == "01134", "울트론 I 유지", g.Villain.Def.Code);

            // 빌런을 직접 격파했을 때도 알림이 뜬다
            g = NewSetup(ui, "ultron", Difficulty.Normal, "under_attack", "spider-man");
            g.Form = Form.Hero;
            ui.PhaseChanges.Clear();
            ui.Chooser = p => 0;
            g.Villain.Damage = g.Villain.MaxHp - 1;
            g.DealDamage(g.Villain, 3, false, "테스트");
            Check(ui.PhaseChanges.Any(x => x.Contains("01135")), "빌런 격파 시에도 2단계 알림", string.Join(" / ", ui.PhaseChanges));

            // ══════════════════════════════════════════ 27. 팔콘 조우덱 확인 창
            Section("v1.8.5 — 팔콘 조우덱 확인 창 (27)");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            Card falcon = g.NewCard("03011");
            falcon.Zone = Zone.Play;
            g.Play.Add(falcon);
            ui.Reveals.Clear();
            ui.Chooser = p => 0;
            g.OnAllyEnter(falcon);
            Check(ui.Reveals.Count == 1 && ui.Reveals[0].Split(',').Length == 3, "조우 덱 맨 위 3장을 창으로 보여 준다",
                string.Join(" / ", ui.Reveals));

            // ══════════════════════════════════════════ 24 · 25 · 30 · 41 · 22 데이터 정리
            Section("v1.8.5 — 카드 문구 정리 (22·24·25·30·41)");
            // 2026-12-24 구간5 — 방패 한글 리마인더를 영문대로 되살렸다(04002 표기와 통일).
            Check(CardDatabase.Get("03009").Text.StartsWith("제한. <i>(플레이어당 제한 카드는 최대 2장.)</i>"),
                "제한 카드 본문에 리마인더 포함", CardDatabase.Get("03009").Text);
            // '인쇄'·'([boost])'·'인당개'·'네메시스 하수인.)' 전수 검사는 정본
            // CardRulesValidationTests.cs 의 금지 문자열 검사 한곳에서만 한다.
            // 여기서 같은 검사를 중복으로 세지 않기 위해 뺀 것이며, 검사 자체를 없앤 것이 아니다.
            Check(CardDatabase.Get("02004").Text.Contains("플레이어당 악명 카운터 1개"),
                "'플레이어당 N개' 표기", CardDatabase.Get("02004").Text);
            Check(CardDatabase.Get("01072").Text.Contains("지휘 카드의 비용") && !CardDatabase.Get("01072").Text.Contains("(파란색)"),
                "색 괄호 제거", CardDatabase.Get("01072").Text);
        }
    }
}
