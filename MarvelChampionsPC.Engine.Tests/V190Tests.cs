using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>v1.9.0 — 레드 스컬의 부상(캠페인·영웅 2명·빌런 5종·TODO 1번).</summary>
    public static partial class Program
    {
        /// <summary>캠페인 시나리오를 열어 둔 진행도.</summary>
        private static Progress CampaignProgress(params string[] scenarios)
        {
            var pd = new ProgressData();
            foreach (string s in Progress.DefaultHeroKeys()) pd.UnlockedHeroes.Add(s);
            pd.UnlockedHeroes.Add("hawkeye");
            pd.UnlockedHeroes.Add("spider-woman");
            foreach (string s in scenarios) pd.UnlockedScenarios.Add(s);
            var p = new Progress(pd) { AutoSave = false };
            return p;
        }

        private static void V190(StubUi ui)
        {
            Game g;

            // ══════════════════════════════════════════ 1. 데이터
            Section("v1.9.0 — 레드 스컬의 부상 데이터 (1)");
            Check(CardDatabase.All.ContainsKey("04001a") && CardDatabase.Get("04001a").Ko == "호크아이", "호크아이 카드");
            Check(CardDatabase.Get("04001a").Atk == 2 && CardDatabase.Get("04001a").Thw == 1 && CardDatabase.Get("04001a").Hp == 9, "호크아이 2/1/9");
            Check(CardDatabase.Get("04031a").Hp == 11 && CardDatabase.Get("04031a").Thw == 1, "스파이더우먼 1/1/11");
            Check(CardDatabase.DeckCards("hawkeye-leadership").Count == 40, "호크아이 추천 덱 40장", CardDatabase.DeckCards("hawkeye-leadership").Count.ToString());
            Check(CardDatabase.DeckCards("spider-woman-aggression-justice").Count == 40, "스파이더우먼 추천 덱 40장", CardDatabase.DeckCards("spider-woman-aggression-justice").Count.ToString());
            Check(DeckRules.Signature("hawkeye").Sum(e => e.Count) == 15, "호크아이 고유 15장", DeckRules.Signature("hawkeye").Sum(e => e.Count).ToString());
            Check(DeckRules.Signature("spider-woman").Sum(e => e.Count) == 15, "스파이더우먼 고유 15장", DeckRules.Signature("spider-woman").Sum(e => e.Count).ToString());
            Check(CardDatabase.HeroDeck("hawkeye") != null && CardDatabase.HeroDeck("hawkeye").Key == "hawkeye", "호크아이 영웅 덱 등록");
            Check(CardDatabase.HeroDeck("spider-woman") != null && CardDatabase.HeroDeck("spider-woman").Key == "spider-woman", "스파이더우먼 영웅 덱 등록");

            // 성향·공용 카드는 팩(캠페인)이 열리면 덱 빌딩에 쓸 수 있다
            var lockedPd = new ProgressData();
            foreach (string hk in Progress.DefaultHeroKeys()) lockedPd.UnlockedHeroes.Add(hk);
            lockedPd.UnlockedScenarios.Add("rhino");
            var lockedP = new Progress(lockedPd) { AutoSave = false };
            Check(!lockedP.IsCardAvailable("04012"), "캠페인팩을 열기 전에는 지휘 카드 사용 불가");
            var openP = CampaignProgress("crossbones");
            Check(openP.IsCardAvailable("04012"), "크로스본즈가 열리면 레드 스컬 성향 카드 사용 가능");
            Check(openP.IsCardAvailable("04049"), "정의 카드도 사용 가능");
            Check(!openP.IsCardAvailable("04155"), "캠페인 전용 카드는 덱 빌딩에 쓰지 않는다");

            ScenarioInfo cb = CardDatabase.Scenario("crossbones");
            Check(cb != null && cb.Key == "crossbones" && cb.Ko == "크로스본즈", "크로스본즈 시나리오");
            Check(cb.IsCampaign && cb.CampaignOrder == 1, "크로스본즈 = 캠페인 1번");
            Check(cb.HasFixedModules && cb.FixedModules.Count == 3, "크로스본즈 고정 모듈러 3종", string.Join(",", cb.FixedModules));
            Check(CardDatabase.Scenario("red_skull").CampaignOrder == 5, "레드 스컬 = 캠페인 5번");
            Check(CardDatabase.Scenario("absorbing_man").Main.Count == 1 && CardDatabase.Scenario("absorbing_man").Main[0].Lose, "업소빙 맨 1단계 = 패배 조건");
            Check(CardDatabase.Get("04061").Threat == 3 && CardDatabase.Get("04061").Ko.Contains("1B"), "아테나 산 공격 1B");
            Check(CardDatabase.Get("04061b").Ko.Contains("1A"), "아테나 산 공격 1A");

            // ══════════════════════════════════════════ 2. 호크아이
            Section("v1.9.0 — 호크아이: 활·화살 (2)");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "hawkeye");
            Check(g.HeroDef.Code == "04001a" && g.Identity.MaxHp == 9, "호크아이 셋업");
            int atkNoBow = g.HeroAtk;
            PutPlay(g, "04002");
            g.RecalcIdentity();
            Check(g.HeroAtk == atkNoBow + 1, "활을 끼면 공격 +1", g.HeroAtk + " vs " + atkNoBow);
            Check(CardDatabase.Get("04002").Restricted, "활 = 제한");

            // 전격 화살 — 활 소진 + 기절 + 피해 3
            g.Play.Clear();
            Card bow = g.NewCard("04002"); bow.Zone = Zone.Play; g.Play.Add(bow);
            Card arrow = g.NewCard("04007"); arrow.Zone = Zone.Hand; g.Hand.Add(arrow);
            Card minion = g.NewCard("01101"); minion.Zone = Zone.Play; minion.MaxHp = 12; g.Minions.Add(minion);
            // 경호 하수인이 있으면 빌런은 대상 목록에서 빠지므로 인덱스가 아닌 카드로 고른다.
            ui.Chooser = p => p.Mode == ChoiceMode.TargetEnemy ? p.Options.FindIndex(o => ReferenceEquals(o.Tag, minion)) : 0;
            g.ResolveWave2Event(arrow, null);
            Check(bow.Exhausted, "전격 화살: 활 소진");
            Check(minion.Stunned, "전격 화살: 기절");
            Check(minion.Damage == 3, "전격 화살: 피해 3", minion.Damage.ToString());

            // 비브라늄 화살 — 강인함을 관통으로 먼저 제거하고 피해 6
            bow.Exhausted = false;
            minion.Status = Status.Tough;
            minion.Damage = 0;
            Card vib = g.NewCard("04009"); vib.Zone = Zone.Hand; g.Hand.Add(vib);
            // 경호 하수인이 있으면 빌런은 대상 목록에서 빠지므로 인덱스가 아닌 카드로 고른다.
            ui.Chooser = p => p.Mode == ChoiceMode.TargetEnemy ? p.Options.FindIndex(o => ReferenceEquals(o.Tag, minion)) : 0;
            g.ResolveWave2Event(vib, null);
            Check(!minion.Tough, "비브라늄 화살: 관통으로 강인함 제거");
            Check(minion.Damage == 6, "비브라늄 화살: 피해 6", minion.Damage.ToString());

            // 케이블 화살 — 위협 3
            bow.Exhausted = false;
            g.Threat = 5;
            Card cable = g.NewCard("04008"); cable.Zone = Zone.Hand; g.Hand.Add(cable);
            ui.Chooser = p => p.Mode == ChoiceMode.TargetScheme ? 0 : 0;
            g.ResolveWave2Event(cable, null);
            Check(g.Threat == 2, "케이블 화살: 위협 3 제거", g.Threat.ToString());

            // ══════════════════════════════════════════ 3. 스파이더우먼 2성향
            Section("v1.9.0 — 스파이더우먼 두 성향 덱 (3)");
            var deck = new DeckDefinition { HeroKey = "spider-woman", Name = "테스트" };
            Check(deck.IsDoubleAgent, "스파이더우먼 = 이중 요원");
            deck.Set("04044", 10);   // 공격
            Check(DeckRules.AddBlockReason(deck, "04044") != null, "같은 카드 3장 제한");
            deck.Set("04044", 3);   // 공격
            deck.Set("04043", 3);
            deck.Set("04041", 2);
            deck.Set("04042", 2);   // 공격 합계 10
            deck.Set("04049", 3);   // 정의
            deck.Set("04047", 3);
            deck.Set("04046", 2);
            deck.Set("04048", 2);   // 정의 합계 10
            deck.Set("04023", 1);   // 공용
            deck.Set("04024", 1);
            deck.Set("04025", 1);
            deck.Set("04020", 1);
            deck.Set("04021", 1);
            DeckCheck dc = DeckRules.Check(deck);
            Check(dc.Valid, "두 성향 장수가 같으면 유효", dc.Summary);
            Check(deck.Total == 40, "테스트 덱 40장", deck.Total.ToString());

            deck.Set("04049", 2);   // 정의 7 < 공격 8
            dc = DeckRules.Check(deck);
            Check(!dc.Valid && dc.Problems.Any(p => p.Contains("같아야")), "두 성향 장수가 다르면 무효", dc.Summary);

            deck.Set("04049", 3);
            // v3.13.11 — 성향 판정은 고유 카드가 아닌 일반 카드로 본다(04035~04038 은 스파이더우먼 고유 카드).
            Check(DeckRules.AddBlockReason(deck, "04040") == null, "이미 쓴 성향의 카드는 담긴다");  // 공격 스파이더 걸
            Check(DeckRules.AddBlockReason(deck, "33011") != null, "세 번째 성향(지휘) 카드는 담을 수 없다", DeckRules.AddBlockReason(deck, "33011") ?? "없음");
            Check(DeckRules.AddBlockReason(deck, "04035") != null, "영웅 고유 카드는 담지 않는다(자동 포함) — 베놈 블라스트", DeckRules.AddBlockReason(deck, "04035") ?? "없음");

            // 추천 기본 덱도 두 성향 균형을 지킨다
            var rec = new DeckDefinition { HeroKey = "spider-woman", Name = "추천" };
            foreach (string code in CardDatabase.DeckCards("spider-woman-aggression-justice"))
            {
                if (DeckRules.Signature("spider-woman").Any(e => e.Code == code)) continue;
                rec.Set(code, rec.CountOf(code) + 1);
            }
            DeckCheck rc = DeckRules.Check(rec);
            Check(rc.Valid, "스파이더우먼 추천 덱 = 유효한 두 성향 덱", rc.Summary);

            // 스파이더우먼 초인적 민첩 — 성향 카드 플레이 시 +1/+1/+1 (엔진은 임시 보정으로 표현)
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-woman");
            Check(g.HeroDef.Code == "04031a" && g.Identity.MaxHp == 11, "스파이더우먼 셋업");

            // ══════════════════════════════════════════ 4. 캠페인 진행
            Section("v1.9.0 — 캠페인 진행·영웅별 순차 해금 (4)");
            var prog = CampaignProgress("crossbones", "absorbing_man", "taskmaster", "zola", "red_skull");
            Check(prog.IsCampaignScenarioOpen("hawkeye", CardDatabase.Scenario("crossbones")), "1번은 팩이 열리면 열린다");
            Check(!prog.IsCampaignScenarioOpen("hawkeye", CardDatabase.Scenario("absorbing_man")), "2번은 1번 클리어 전 잠김");
            Check(prog.IsScenarioVisible(CardDatabase.Scenario("red_skull")), "캠페인 5개는 목록에 모두 보인다");

            var rep = prog.ApplyVictory("hawkeye", "crossbones", Difficulty.Normal, 5);
            CampaignVictory cv = prog.ApplyCampaignVictory("hawkeye", CardDatabase.Scenario("crossbones"), 6, 0);
            Check(cv.Applied && cv.Stage == 1, "1번 클리어 → 단계 1", cv.Stage.ToString());
            Check(cv.Reward == CampaignRewardKind.Tech && cv.RewardPool.Count == 4, "1번 보상 = 기술 4종", cv.RewardPool.Count.ToString());
            Check(prog.IsCampaignScenarioOpen("hawkeye", CardDatabase.Scenario("absorbing_man")), "호크아이는 2번이 열린다");
            Check(!prog.IsCampaignScenarioOpen("spider-woman", CardDatabase.Scenario("absorbing_man")), "다른 영웅은 아직 2번이 잠김");
            Check(!prog.IsCampaignScenarioOpen("hawkeye", CardDatabase.Scenario("taskmaster")), "3번은 2번 클리어 전 잠김");
            Check(prog.FindCampaign("hawkeye").Hp == 6, "남은 체력 기록", prog.FindCampaign("hawkeye").Hp.ToString());

            prog.TakeCampaignUpgrade("hawkeye", cv.RewardPool[0]);
            Check(prog.CampaignCards("hawkeye").Count == 1, "보상 카드 기록");

            cv = prog.ApplyCampaignVictory("hawkeye", CardDatabase.Scenario("absorbing_man"), 4, 3);
            Check(cv.Stage == 2 && cv.Reward == CampaignRewardKind.Basic, "2번 클리어 → 기본 업그레이드 보상");
            Check(prog.FindCampaign("hawkeye").DelayCounters == 3, "지연 카운터 기록", prog.FindCampaign("hawkeye").DelayCounters.ToString());
            prog.TakeCampaignUpgrade("hawkeye", "04159a");

            // 4번 클리어 — 기본 → 개량
            prog.ApplyCampaignVictory("hawkeye", CardDatabase.Scenario("taskmaster"), 5, 0);
            cv = prog.ApplyCampaignVictory("hawkeye", CardDatabase.Scenario("zola"), 5, 0);
            Check(cv.Improved.Count > 0 && prog.CampaignCards("hawkeye").Contains("04159b"), "4번 클리어 → 개량 업그레이드로 교체",
                string.Join(",", prog.CampaignCards("hawkeye")));

            cv = prog.ApplyCampaignVictory("hawkeye", CardDatabase.Scenario("red_skull"), 3, 0);
            Check(cv.CampaignCompleted && prog.FindCampaign("hawkeye").Completed, "5번 클리어 → 캠페인 완료");

            // 초기화
            prog.ResetCampaign("hawkeye");
            Check(prog.CampaignStageOf("hawkeye") == 0 && prog.CampaignCards("hawkeye").Count == 0, "캠페인 초기화");
            Check(prog.IsCleared("hawkeye", "crossbones", Difficulty.Normal), "초기화해도 시나리오 클리어 기록은 남는다");

            // 캠페인 셋업 — 영웅별 순차 해금을 게임 시작에서도 거부
            var prog2 = CampaignProgress("crossbones", "absorbing_man");
            prog2.ApplyVictory("hawkeye", "crossbones", Difficulty.Normal, 4);
            prog2.ApplyCampaignVictory("hawkeye", CardDatabase.Scenario("crossbones"), 5, 0);
            bool blocked = false;
            try
            {
                var pg = new Game(new StubUi(), 1) { Progress = prog2 };
                pg.NewGame(new GameSetup("absorbing_man", Difficulty.Normal, "hydra_patrol", "spider-woman"));
            }
            catch (InvalidOperationException) { blocked = true; }
            Check(blocked, "다른 영웅으로 잠긴 단계는 시작 거부");

            var pg2 = new Game(new StubUi(), 2) { Progress = prog2 };
            pg2.NewGame(new GameSetup("absorbing_man", Difficulty.Normal, "hydra_patrol", "hawkeye"));
            Check(pg2.Scenario.Key == "absorbing_man", "해당 영웅은 다음 단계 시작 가능");

            // ══════════════════════════════════════════ 5. 캠페인 카드 셋업/이월
            Section("v1.9.0 — 캠페인 카드·체력 이월·의무 (5)");
            var prog3 = CampaignProgress("crossbones");
            prog3.TakeCampaignUpgrade("hawkeye", "04160a");     // 기본 공격 업그레이드
            var cg = new Game(new StubUi(), 3) { Progress = prog3 };
            cg.NewGame(new GameSetup("crossbones", Difficulty.Normal, "hydra_assault", "hawkeye"));
            Check(cg.Play.Any(c => c.Def.Code == "04160a"), "캠페인 카드가 셋업에 놓인다");
            Check(cg.HeroAtk == 3, "공격 업그레이드 +1", cg.HeroAtk.ToString());

            prog3.FindCampaign("hawkeye").Hp = 4;
            // v3.15.3 — 익스퍼트 캠페인 모드는 빌런 난이도와 별개로 캠페인 저장값이 정한다.
            // 위 일반 난이도 셋업에서 스탠다드로 확정됐으므로, 이 구간은 익스퍼트로 바꿔 둔다.
            prog3.SetCampaignExpert("hawkeye", Progress.RedSkullCampaign, true);
            // v3.11 — 익스퍼트 의무는 '선택'(거절하면 체력 4 그대로, 조우 덱에 넣지 않는다).
            var egUi = new StubUi { Chooser = p => p.Title == "체력 회복 선택" ? -1 : 0 };
            var eg = new Game(egUi, 4) { Progress = prog3 };
            eg.NewGame(new GameSetup("crossbones", Difficulty.Expert, "hydra_assault", "hawkeye"));
            Check(eg.Identity.MaxHp - eg.Identity.Damage == 4, "익스퍼트 캠페인 체력 이월",
                (eg.Identity.MaxHp - eg.Identity.Damage).ToString());
            Check(!eg.EncounterDeck.Concat(eg.EncounterDiscard).Any(c => Progress.CampaignObligations.Contains(c.Def.Code)),
                "v3.11 익스퍼트 의무는 조우 덱에 자동으로 섞이지 않는다");
            var egUi2 = new StubUi { Chooser = p => p.Title == "체력 회복 선택" ? 0 : 0 };
            var eg2 = new Game(egUi2, 5) { Progress = prog3 };
            eg2.NewGame(new GameSetup("crossbones", Difficulty.Expert, "hydra_assault", "hawkeye"));
            Check(eg2.Identity.Damage == 0, "v3.11 의무를 받으면 인쇄 체력까지 회복",
                eg2.Identity.Damage.ToString());
            // 시작 손패로 뽑히면 플레이 영역에 놓이므로 그 구역까지 함께 본다.
            Check(eg2.Deck.Concat(eg2.Hand).Concat(eg2.Play).Any(c => Progress.CampaignObligations.Contains(c.Def.Code)),
                "v3.11 의무 카드는 플레이어 덱에 들어간다");
            // 졸라의 알고리즘(04163) 등 익스퍼트 의무는 조우 덱이 아니라 플레이어 덱이 원작.
            // 손패 보충 중 뽑으면 플레이 영역에 놓고 손패 크기까지 마저 뽑는다(RRG v1.8).
            eg2.Hand.Clear();
            eg2.Deck.RemoveAll(c => Progress.CampaignObligations.Contains(c.Def.Code));
            eg2.Play.RemoveAll(c => Progress.CampaignObligations.Contains(c.Def.Code));
            var zola = eg2.NewCard("04163");
            zola.Zone = Zone.Deck;
            eg2.Deck.Insert(0, zola);
            eg2.DrawToMaxHand();
            Check(eg2.Play.Contains(zola) && !eg2.Hand.Contains(zola),
                "졸라의 알고리즘을 뽑으면 손이 아니라 플레이 영역에 놓는다");
            Check(eg2.Hand.Count == eg2.MaxHandSize,
                "손패 보충 중 의무가 빠지면 손패 크기까지 마저 뽑는다",
                eg2.Hand.Count.ToString());

            // 다음 시나리오 — 기록된 의무가 덱에 다시 들어가고, 회복을 또 고르면
            // 같은 의무가 아니라 남은 의무 중 다른 1장이 들어간다(졸라의 알고리즘 2장 버그).
            // 의무 기록은 승리 기록 때 반영되므로, 승리한 것으로 치고 먼저 반영한다.
            eg2.CommitPendingRsHealObligations(prog3.FindCampaign("hawkeye"));
            prog3.FindCampaign("hawkeye").Hp = 4;
            var egUi3 = new StubUi { Chooser = p => p.Title == "체력 회복 선택" ? 0 : 0 };
            var eg3 = new Game(egUi3, 6) { Progress = prog3 };
            eg3.NewGame(new GameSetup("crossbones", Difficulty.Expert, "hydra_assault", "hawkeye"));
            var eg3Obligations = eg3.Deck.Concat(eg3.Hand).Concat(eg3.Play).Concat(eg3.Discard)
                .Where(c => Progress.CampaignObligations.Contains(c.Def.Code)).ToList();
            Check(eg3Obligations.Count == 2 &&
                  eg3Obligations.Select(c => c.Def.Code).Distinct().Count() == 2,
                "익스퍼트 의무는 시나리오를 거듭해도 같은 카드가 2장이 되지 않는다",
                string.Join(",", eg3Obligations.Select(c => c.Def.Code)));
            Check(eg3.Identity.Damage == 0, "두 번째 의무를 받아도 인쇄 체력까지 회복",
                eg3.Identity.Damage.ToString());

            // 의무 4종이 전부 투입된 뒤에는 넣을 카드가 없어 회복 선택이 뜨지 않고
            // 다섯 번째 의무도 생기지 않는다.
            var hawkeyeRec = prog3.FindCampaign("hawkeye").RecordFor("hawkeye");
            hawkeyeRec.Obligations = Progress.CampaignObligations.ToList();
            prog3.FindCampaign("hawkeye").SyncLegacy("hawkeye");
            prog3.FindCampaign("hawkeye").Hp = 4;
            var egUi4 = new StubUi { Chooser = p => p.Title == "체력 회복 선택" ? 0 : 0 };
            var eg4 = new Game(egUi4, 7) { Progress = prog3 };
            eg4.NewGame(new GameSetup("crossbones", Difficulty.Expert, "hydra_assault", "hawkeye"));
            var eg4Obligations = eg4.Deck.Concat(eg4.Hand).Concat(eg4.Play).Concat(eg4.Discard)
                .Where(c => Progress.CampaignObligations.Contains(c.Def.Code)).ToList();
            Check(eg4Obligations.Count == 4 &&
                  eg4Obligations.Select(c => c.Def.Code).Distinct().Count() == 4,
                "의무 4종이 전부 들어가면 더는 중복으로 생기지 않는다",
                string.Join(",", eg4Obligations.Select(c => c.Def.Code)));
            Check(eg4.Identity.MaxHp - eg4.Identity.Damage == 4,
                "남은 의무가 없으면 의무 회복으로 체력이 차지 않는다",
                (eg4.Identity.MaxHp - eg4.Identity.Damage).ToString());

            // ══════════════════════════════════════════ 6. 빌런 5종
            Section("v1.9.0 — 빌런 5종 고유 규칙 (6)");
            // 크로스본즈 — 실험용 무기 덱
            g = NewSetup(ui, "crossbones", Difficulty.Normal, "hydra_assault", "hawkeye");
            // v3.15.7 — 1B의 '공개될 때(실험용 무기 1장 공개)'를 게임 시작 셋업이 실행한다.
            Check(g.ExperimentalWeaponCount == 3, "실험용 무기 덱 4장 중 셋업에서 1장 공개", g.ExperimentalWeaponCount.ToString());
            Check(g.Villain.Def.Code == "04058", "크로스본즈 (I)로 시작");
            Check(g.Villain.Attachments.Any(a => a.Def.Code == "04072" || a.Def.Code == "04073" ||
                                                 a.Def.Code == "04074" || a.Def.Code == "04075"),
                "1B 셋업 → 실험용 무기를 빌런에게 장착");
            g.Wave2OnMainSchemeRevealed(g.MainScheme);
            Check(g.Villain.Attachments.Any(a => a.Def.Faction == Faction.Encounter && (a.Def.Code == "04072" || a.Def.Code == "04073" || a.Def.Code == "04074" || a.Def.Code == "04075")),
                "메인 음모 공개 → 실험용 무기를 빌런에게 장착");

            // 업소빙 맨 — 환경 1장 + 지연 카운터
            g = NewSetup(ui, "absorbing_man", Difficulty.Normal, "hydra_patrol", "hawkeye");
            Check(g.Play.Any(c => c.Def.Kind == CardType.Environment), "업소빙 맨 셋업: 환경 카드 1장");
            Check(g.MainScheme.Counters == 0, "지연 카운터 0에서 시작");
            ui.Chooser = p => 0;
            g.Wave2AfterVillainPhaseStepOne();
            Check(g.MainScheme.Counters == 1, "빌런 페이즈마다 지연 카운터 +1", g.MainScheme.Counters.ToString());
            Check(g.Villain.GrantedTraits.Count > 0, "업소빙 맨이 환경 특성을 얻는다", string.Join(",", g.Villain.GrantedTraits));

            // 태스크마스터 — 포로 동료 4명 + 하이드라 순찰
            g = NewSetup(ui, "taskmaster", Difficulty.Normal, "hydra_patrol", "hawkeye");
            Check(g.SetAside.Count(c => c.Def.Kind == CardType.Ally) == 4, "태스크마스터: 포로 동료 4명을 빼둔다",
                g.SetAside.Count(c => c.Def.Kind == CardType.Ally).ToString());
            Check(g.SideSchemes.Any(s => s.Def.Code == "04154"), "태스크마스터: 히드라 순찰 공개");

            // 졸라 — 실험 카운터 3개마다 하수인
            g = NewSetup(ui, "zola", Difficulty.Normal, "under_attack", "hawkeye");
            g.MainScheme.Counters = 2;
            int minionsBefore = g.Minions.Count;
            g.Wave2AfterVillainPhaseStepOne();
            Check(g.MainScheme.Counters == 0 && g.Minions.Count >= minionsBefore, "졸라: 실험 카운터 3개 → 하수인 공개");

            // 레드 스컬 — 부가 음모 덱
            g = NewSetup(ui, "red_skull", Difficulty.Normal, "hydra_assault", "hawkeye");
            Check(g.SideSchemes.Any(s => s.Def.Code == "04139"), "레드 하우스가 플레이에 있다");
            Check(g.SideSchemeDeckCount > 0, "부가 음모 덱을 만든다", g.SideSchemeDeckCount.ToString());
            Check(g.VillainAtk == g.Villain.Def.Atk + 1, "레드 스컬은 부가 음모 1개당 공격 +1", g.VillainAtk.ToString());
            Check(g.DealDamage(g.Villain, 5, false, "테스트") == 0, "레드 하우스가 있으면 레드 스컬은 피해를 받지 않는다");

            // ══════════════════════════════════════════ 7. 키워드
            Section("v1.9.0 — 새 키워드(선동·영속·관통·원거리) (7)");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "hawkeye");
            g.Threat = 0;
            Card incite = g.NewCard("04152");
            g.ApplyIncite(incite);
            Check(g.Threat == 1, "선동 1 → 메인 음모 위협 +1", g.Threat.ToString());
            Check(CardDatabase.Get("04159a").Permanent, "영속 키워드 데이터");
            Check(CardDatabase.Get("04009").Traits.Contains("Arrow"), "화살 특성");

            // ══════════════════════════════════════════ 8. 간접 피해 강제 배분(취소 없음)
            Section("간접 피해: 모아서 적용·취소 버튼 없음 (8)");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "hawkeye");
            g.Form = Form.AlterEgo;
            g.Play.Clear();
            Card ally = g.NewCard("04011"); ally.Zone = Zone.Play; ally.MaxHp = 2; g.Play.Add(ally);
            int heroDamage = g.Identity.Damage;
            var prompts = new List<ChoicePrompt>();
            ui.Chooser = p =>
            {
                prompts.Add(p);
                // 취소(-1)를 줘도 배분이 끝나지 않고 다시 묻는다.
                // 1점 동료 → 취소 시도 → 1점 히어로 → 1점 히어로(3/3 → 즉시 적용)
                int n = prompts.Count(q => q.Title == "테스트");
                if (n == 1) return 1;                                      // 동료
                if (n == 2) return -1;                                     // 취소 시도 — 무시되고 재질문
                return 0;                                                  // 히어로
            };
            g.AssignDamage(3, "테스트");
            Check(ally.Damage == 1 && g.Identity.Damage == heroDamage + 2,
                "취소해도 남은 피해가 히어로에게 몰리지 않고 배분대로 적용된다 (동료 1, 히어로 2)",
                "동료 " + ally.Damage + " / 히어로 " + (g.Identity.Damage - heroDamage));
            Check(prompts.All(p => !p.Cancelable && p.CancelLabel == null), "간접 피해 배분에는 취소 버튼이 없다");
            Check(prompts.Count == 4, "3/3 에서 재확인 없이 바로 적용(취소 재질문 포함 4번)", prompts.Count.ToString());
            // 취소 문구가 없는 선택·결제는 취소 불가로 본다(2026-12-18 전수 수정).
            Check(!new ChoicePrompt { CancelLabel = null }.Cancelable, "CancelLabel=null 선택은 취소 불가");
            Check(new ChoicePrompt { CancelLabel = "넘어간다" }.Cancelable, "취소 문구가 있는 선택은 취소 가능");
            Check(!new PaymentRequest { CancelLabel = null }.Cancelable, "CancelLabel=null 결제는 취소 불가");
            Check(new PaymentRequest().Cancelable, "기본 결제는 취소 가능");
            Check(!prompts.Any(p => p.Mode == ChoiceMode.Dialog), "확정 창이 없다(재확인 없음)");
            // v1.9.7 — 진행률이 매 창에서 실시간으로 올라간다(0/3 → 1/3 → 2/3).
            Check(prompts[0].Message.Contains("0/3") && prompts[1].Message.Contains("1/3")
                  && prompts[prompts.Count - 1].Message.Contains("2/3"), "진행률 0/3 → 1/3 → 2/3",
                string.Join(" | ", prompts.Select(p => p.Message)));

            // 배분 중에는 피해가 적용되지 않는다(모아 두었다가 마지막에 한꺼번에)
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "hawkeye");
            g.Form = Form.AlterEgo;
            g.Play.Clear();
            int before = g.Identity.Damage;
            bool appliedDuring = false;
            int seen = 0;
            ui.Chooser = p =>
            {
                seen++;
                if (seen == 2 && g.Identity.Damage != before) appliedDuring = true;
                return 0;
            };
            g.AssignDamage(3, "모아두기");
            Check(!appliedDuring, "배분 중에는 피해를 적용하지 않는다");
            Check(g.Identity.Damage == before + 3, "마지막 배분에서 한꺼번에 적용", (g.Identity.Damage - before).ToString());
            Check(seen == 3, "확인 창 없이 3번 만에 끝난다", seen.ToString());

            // ══════════════════════════════════════════ 9. 영웅 해금 보상 풀
            Section("v1.9.0 — 레드 스컬 익스 클리어 영웅 보상 (9)");
            var rpd = new ProgressData();
            foreach (string hk in Progress.DefaultHeroKeys()) rpd.UnlockedHeroes.Add(hk);
            rpd.UnlockedScenarios.Add("crossbones");
            rpd.UnlockedScenarios.Add("absorbing_man");
            var rp = new Progress(rpd) { AutoSave = false };
            // v1.9.2 — 보상 풀에 앤트맨·와스프·퀵실버·스칼렛 위치가 더해져 6명이 후보가 된다.
            Check(rp.LockedWave2Heroes().Count == 6, "레드 스컬 영웅 6명이 보상 후보", rp.LockedWave2Heroes().Count.ToString());
            var vrep = rp.ApplyVictory("spider-man", "crossbones", Difficulty.Expert, 9);
            Check(rp.Wave2RewardsEarned() == 1, "캠페인 시나리오 익스 클리어 1회 → 보상 1", rp.Wave2RewardsEarned().ToString());
            // v2.0 Phase 3 — 사용자 확정 규칙: 캠페인 팩이 열리면 동봉 영웅(호크아이·스파이더우먼)이 함께 해금된다.
            Check(rp.IsHeroUnlocked("hawkeye") && rp.IsHeroUnlocked("spider-woman"),
                "캠페인 팩(레드 스컬)이 열리면 동봉 영웅 호크아이·스파이더우먼이 함께 해금",
                $"hawkeye={rp.IsHeroUnlocked("hawkeye")}, spider-woman={rp.IsHeroUnlocked("spider-woman")}");
            Check(rp.LockedWave2Heroes().Count == 4, "남은 보상 후보는 별도 영웅 팩 4종", rp.LockedWave2Heroes().Count.ToString());
            Check(rp.HasPendingWave2Choice && vrep.HeroChoicePending, "영웅 택1 대기");
            Check(rp.ChooseWave2Hero("ant-man") && rp.IsHeroUnlocked("ant-man"), "앤트맨 선택");
            Check(rp.IsHeroUnlocked("ant-man") && !rp.IsHeroUnlocked("wasp"), "한 명만 해금");
            // v3.7 (1-2 확정 규칙) — 시나리오별 · 영웅당 익스 1회 = 보상 1개.
            rp.ApplyVictory("spider-man", "absorbing_man", Difficulty.Expert, 9);
            Check(rp.PendingHeroChoices(Progress.Wave2Pack) == 1, "같은 영웅도 시나리오가 다르면 보상 1개 더");
            rp.ApplyVictory("captain-marvel", "absorbing_man", Difficulty.Expert, 9);
            Check(rp.PendingHeroChoices(Progress.Wave2Pack) == 2 && rp.LockedWave2Heroes().Count == 3,
                "다른 영웅이 같은 시나리오를 깨도 1회 더", rp.LockedWave2Heroes().Count.ToString());
            Check(rp.ChooseWave2Hero("wasp") && rp.IsHeroUnlocked("wasp"), "와스프도 보상으로 해금할 수 있다");

            // ══════════════════════════════════════════ 10. 레드 스컬 셋업 — 지연 카운터 위협
            Section("v1.9.0 — 레드 스컬 셋업 지연 카운터 (10)");
            var dp = CampaignProgress("crossbones", "absorbing_man", "taskmaster", "zola", "red_skull");
            dp.ApplyVictory("hawkeye", "crossbones", Difficulty.Normal, 4);
            dp.ApplyCampaignVictory("hawkeye", CardDatabase.Scenario("crossbones"), 5, 0);
            dp.ApplyVictory("hawkeye", "absorbing_man", Difficulty.Normal, 4);
            dp.ApplyCampaignVictory("hawkeye", CardDatabase.Scenario("absorbing_man"), 5, 4);
            dp.ApplyVictory("hawkeye", "taskmaster", Difficulty.Normal, 4);
            dp.ApplyCampaignVictory("hawkeye", CardDatabase.Scenario("taskmaster"), 5, 0);
            dp.ApplyVictory("hawkeye", "zola", Difficulty.Normal, 4);
            dp.ApplyCampaignVictory("hawkeye", CardDatabase.Scenario("zola"), 5, 0);
            Check(dp.FindCampaign("hawkeye").Stage == 4, "4단계까지 진행", dp.FindCampaign("hawkeye").Stage.ToString());
            var dg = new Game(new StubUi(), 11) { Progress = dp };
            dg.NewGame(new GameSetup("red_skull", Difficulty.Normal, "hydra_assault", "hawkeye"));
            Check(dg.Threat == 4, "레드 스컬 셋업: 기록한 지연 카운터만큼 위협", dg.Threat.ToString());

            // ══════════════════════════════════════════ 11. 구출한 동료(캠페인 3번 보상)
            Section("v1.9.0 — 구출한 동료를 다음 시나리오로 (11)");
            var ap = CampaignProgress("crossbones", "absorbing_man", "taskmaster", "zola", "red_skull");
            ap.ApplyVictory("hawkeye", "crossbones", Difficulty.Normal, 4);
            ap.ApplyCampaignVictory("hawkeye", CardDatabase.Scenario("crossbones"), 5, 0);
            ap.ApplyVictory("hawkeye", "absorbing_man", Difficulty.Normal, 4);
            ap.ApplyCampaignVictory("hawkeye", CardDatabase.Scenario("absorbing_man"), 5, 0);

            var tg = new Game(new StubUi(), 21) { Progress = ap };
            tg.NewGame(new GameSetup("taskmaster", Difficulty.Normal, "hydra_patrol", "hawkeye"));
            Check(tg.SetAside.Count(c => c.Def.Kind == CardType.Ally) == 4, "태스크마스터: 포로 동료 4명 대기");
            Card captured = tg.NewCard("04107");
            tg.PutSideScheme(captured, "히드라에게 붙잡히다");
            Check(captured.Attachments.Count == 1 && captured.Attachments[0].Def.Kind == CardType.Ally,
                "부가 음모 아래에 포로 동료가 뒷면으로 깔린다");
            string rescuedCode = captured.Attachments[0].Def.Code;
            tg.RemoveThreat(captured, captured.Threat, "테스트 격파");
            Check(tg.RescuedAllies.Contains(rescuedCode), "격파하면 구출로 기록", string.Join(",", tg.RescuedAllies));
            Check(!tg.SideSchemes.Contains(captured) && captured.Zone == Zone.Removed, "구출한 음모는 게임에서 제거");

            // 승리 → 구출한 동료 중 1명 선택
            var pickUi = new StubUi();
            pickUi.Chooser = p => 0;
            ap.AutoSave = false;
            tg.Progress = ap;
            tg.Ui.GameOver(true, "테스트");
            tg.Win("테스트 승리");
            Check(ap.CampaignAllies("hawkeye").Count == 1 && ap.CampaignAllies("hawkeye")[0] == rescuedCode,
                "3번 클리어 보상: 구출한 동료 1명 저장", string.Join(",", ap.CampaignAllies("hawkeye")));

            // 다음 시나리오(졸라) 덱에 들어간다
            var zg = new Game(new StubUi(), 22) { Progress = ap };
            zg.NewGame(new GameSetup("zola", Difficulty.Normal, "under_attack", "hawkeye"));
            // 구출 동료는 시작 손패를 뽑기 전에 덱에 들어가므로 손패에 있을 수도 있다.
            Check(zg.Deck.Concat(zg.Hand).Any(c => c.Def.Code == rescuedCode), "졸라 시나리오 덱에 구출 동료 포함", rescuedCode);

            // ══════════════════════════════════════════ 12. 스모크 — 5개 시나리오 자동 진행
            Section("v1.9.0 — 5개 시나리오 스모크(예외 없이 진행) (12)");
            foreach (string key in new[] { "crossbones", "absorbing_man", "taskmaster", "zola", "red_skull" })
            {
                var sui = new StubUi();
                string fail = null;
                Game sg = null;
                try
                {
                    sg = new Game(sui, 900 + key.Length);
                    sui.Chooser = p =>
                    {
                        for (int k = 0; k < p.Options.Count; k++) if (p.Options[k].Enabled) return k;
                        return p.Cancelable ? -1 : 0;
                    };
                    sui.PayOverride = r =>
                    {
                        var res = new PaymentResult();
                        int have = 0;
                        foreach (var o in r.Options.OrderByDescending(o => o.Value))
                        {
                            if (have >= r.Cost) break;
                            if (o.Value <= 0) continue;
                            res.Used.Add(o); have += o.Value;
                        }
                        if (have < r.Cost) res.Cancelled = true;
                        return res;
                    };
                    sg.NewGame(new GameSetup(key, Difficulty.Normal, CardDatabase.Scenario(key).Recommend, "hawkeye"));
                    for (int round = 0; round < 12 && !sg.GameEnded; round++)
                    {
                        foreach (Card c in sg.Hand.ToList())
                        {
                            if (sg.GameEnded) break;
                            if (!sg.Hand.Contains(c)) continue;
                            try { sg.PlayCard(c); } catch (GameAbandonedException) { throw; }
                        }
                        if (sg.GameEnded) break;
                        sg.EndPlayerPhase();
                    }
                }
                catch (Exception ex)
                {
                    fail = ex.GetType().Name + ": " + ex.Message;
                }
                Check(fail == null, $"{CardDatabase.Scenario(key).Ko} 12라운드 진행", fail ?? "OK");
            }
        }
    }
}
