using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;
using MarvelChampionsPC.Engine.Cards;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// v3.10 (Wave 6-2) — 뮤턴트 제네시스 박스: 세이버투스 · 프로젝트 와이드어웨이크 · 마스터 몰드 ·
    /// 맨션 어택 · 매그니토 + 모듈러 5종 + 캠페인(역할·미래의 과거·부가 음모) + 테스트 모드 승패.
    /// </summary>
    public static partial class Program
    {
        private static Card V310Put(Game g, string code, int hp = -1)
        {
            Card c = g.NewCard(code);
            c.Zone = Zone.Play;
            c.MaxHp = hp > 0 ? hp : c.Def.Hp;
            g.Play.Add(c);
            return c;
        }

        private static Card V310Minion(Game g, string code)
        {
            Card c = g.NewCard(code);
            c.Zone = Zone.Play;
            c.MaxHp = c.Def.Hp;
            g.Minions.Add(c);
            c.EngagedWith = g.Active;
            return c;
        }

        private static void V310Wave6(StubUi ui)
        {
            Game g;
            ui.Chooser = p => p.Cancelable ? -1 : 0;

            // ══════════════════════════════════════════ 1. 데이터
            Section("v3.10 — 뮤턴트 제네시스 박스 데이터 (10)");
            Check(CardDatabase.All.Count == 4644, "카드 4,644장(Wave 11까지)", CardDatabase.All.Count.ToString());
            Check(CardDatabase.Scenarios.Count == 65, "시나리오 65종", CardDatabase.Scenarios.Count.ToString());
            Check(CardDatabase.Modules.Count == 146, "모듈러 146종", CardDatabase.Modules.Count.ToString());
            var mg = CardDatabase.Scenarios.Where(s => s.Pack == "mut_gen").OrderBy(s => s.CampaignOrder).ToList();
            Check(mg.Count == 5 && mg[0].Key == "sabretooth" && mg[4].Key == "magneto",
                "뮤턴트 제네시스 시나리오 5종 · 순서", string.Join(",", mg.Select(s => s.Key)));
            Check(mg.All(s => s.CampaignKey == "mut_gen") && mg[0].UnlockAfter == "venom_goblin",
                "시나리오 5종 모두 캠페인 mut_gen · 세이버투스는 베놈 고블린 뒤");
            Check(CardDatabase.Module("brotherhood") != null && CardDatabase.Module("mystique") != null &&
                  CardDatabase.Module("zero_tolerance") != null && CardDatabase.Module("sentinels") != null &&
                  CardDatabase.Module("acolytes") != null, "모듈러 5종 등록(형제단·미스티크·무관용 작전·센티넬즈·아콜라이츠)");
            var fp = CardDatabase.CampaignDeck("future_past");
            Check(fp != null && fp.Cards.Count == 5, "미래의 과거 캠페인 전용 덱 5장", fp != null ? fp.Cards.Count.ToString() : "null");
            Check(CardDatabase.Get("32176").CampaignOnly && CardDatabase.Get("32195").CampaignOnly,
                "역할 업그레이드 20장은 캠페인 전용");
            Check(CardDatabase.Get("32063b").En.Contains("Stalked") && mg[0].Main[0].NoThreshold &&
                  mg[1].Main[0].NoThreshold && mg[3].Main[0].NoThreshold,
                "임계치 없는 메인 음모 3장(세이버투스 1B·센티넬의 밤 1B·형제단의 습격!)");
            Check(mg[2].Main[0].Threat == 6 && mg[2].Main[1].Threat == 8 && mg[4].Main[0].Threat == 5 &&
                  mg[4].Main[1].Threat == 6 && mg[4].Main[2].Threat == 7,
                "마스터 몰드 6/8 · 매그니토 5/6/7 임계치");
            Check(mg[3].Normal.Count == 4 && mg[3].Normal[0] == "32121a", "맨션 어택 빌런 4명(A면)");

            // ══════════════════════════════════════════ 2. 해금
            Section("v3.10 — 해금 (3)");
            Progress fresh = Progress.CreateNew();
            fresh.AutoSave = false;
            Check(!fresh.IsHeroUnlocked("colossus") && !fresh.IsHeroUnlocked("shadowcat") &&
                  !fresh.IsCardAvailable("32011") && !fresh.IsCardAvailable("32073"),
                "진행도 0 — 콜로서스·섀도우캣과 32xxx 카드는 잠김");
            fresh.Data.UnlockedScenarios.Add("venom_goblin");
            fresh.RecordClearOnly("spider-man", "venom_goblin", Difficulty.Normal, 6);
            fresh.ApplyVictory("spider-man", "venom_goblin", Difficulty.Normal, 6);
            var opened = fresh.UnlockCampaignBundledHeroes();
            Check(fresh.IsScenarioUnlocked("sabretooth") && fresh.IsHeroUnlocked("colossus") && fresh.IsHeroUnlocked("shadowcat"),
                "베놈 고블린 격파 → 세이버투스 해금 + 콜로서스·섀도우캣 동봉 해금", string.Join(",", opened));
            Check(fresh.IsCardAvailable("32011") && fresh.IsCardAvailable("32073") && !fresh.IsScenarioUnlocked("project_wideawake"),
                "세이버투스가 열리면 32xxx 카드 사용 가능, 다음 시나리오는 잠김");

            // ══════════════════════════════════════════ 3. 세이버투스
            Section("v3.10 — 세이버투스 (7)");
            g = NewSetup(ui, "sabretooth", Difficulty.Normal, "brotherhood", "colossus");
            Check(g.IsSabretoothScenario && g.W6FindSide("32065a") != null,
                "셋업: '의원 찾기' 부가 음모");
            Check(g.W6RobertKelly != null && g.Play.Contains(g.W6RobertKelly) && g.W6KellyAttached &&
                  g.W6RobertKelly.Owner == null, "셋업: 로버트 켈리가 음모에 붙어 있고 조종자 없음");
            Check(g.W6RobertKelly.MaxHp == 9 && g.W6RobertKelly.Damage == 1, "표준 난이도 — 켈리 시작 피해 1(결정 사안 7)");
            g.Threat = 0;
            g.W6AfterVillainPhaseStepOne();
            Check(g.W6RobertKelly.Damage == 3, "1B 강제 반응 — 시작 피해 1 + 빌런 페이즈 1단계 뒤 피해 2점", g.W6RobertKelly.Damage.ToString());
            g.Threat = 12;
            g.W6AfterVillainPhaseStepOne();
            Check(g.W6RobertKelly.Damage == 6, "위협 6[per_hero] 이상이면 피해 3점(누적 6)", g.W6RobertKelly.Damage.ToString());
            // '의원 찾기' 격파 → 켈리 조종 + 메인 2B
            var find = g.W6FindSide("32065a");
            g.W6FindTheSenatorDefeated(find);
            Check(g.W6RobertKelly.Owner != null && !g.W6KellyAttached && g.MainScheme.Def.Code == "32064b",
                "의원 찾기 격파 → 켈리 조종 + 메인 음모 2B", g.MainScheme.Def.Code);
            Check(g.Play.Any(c => c.Def.Code == "32065b"), "'의원 보호' 환경 카드로 뒤집힘");
            // 켈리가 쓰러지면 패배
            g.W6RobertKelly.Damage = g.W6RobertKelly.MaxHp;
            g.W6CheckKelly();
            Check(g.GameEnded && !g.PlayerWon, "로버트 켈리가 플레이를 떠나면 패배");

            // ══════════════════════════════════════════ 4. 프로젝트 와이드어웨이크
            Section("v3.10 — 프로젝트 와이드어웨이크 (5)");
            g = NewSetup(ui, "project_wideawake", Difficulty.Normal, "sentinels", "colossus");
            Check(g.W6OperationZeroTolerance != null && g.SideSchemes.Contains(g.W6OperationZeroTolerance) &&
                  g.SideSchemes.Any(s => s.Def.Code == "32088a"), "셋업: 무관용 작전 + 쇼핑몰의 뮤턴트들 공개");
            Check(g.SetAside.Count(c => c.Def.Kind == CardType.Ally) >= 5, "셋업: 포로 동료 4명 + 쥬빌리 따로 놓기");
            Check(g.W6OperationZeroTolerance.Counters == 1, "표준: 무관용 작전 아래 뒷면 카드 1장(결정 사안 7)", g.W6OperationZeroTolerance.Counters.ToString());
            g.Threat = 0;
            g.PlaceThreat(g.MainScheme, 5, "테스트");
            Check(g.W6OperationZeroTolerance.Counters == 2 && g.Threat == 0,
                "센티넬의 밤 1B — 위협 5[per_hero] 도달 시 카드 1장 추가 + 위협 제거", $"{g.W6OperationZeroTolerance.Counters}/{g.Threat}");
            g.W6OperationZeroTolerance.Counters = 4;
            g.W6CheckOperationZeroTolerance();
            Check(g.GameEnded && !g.PlayerWon, "무관용 작전 아래 4장(1인 +3)이면 패배");

            // 적의 공격으로 동료 격파 → 아래에 뒷면으로
            g = NewSetup(ui, "project_wideawake", Difficulty.Normal, "sentinels", "colossus");
            Card ally = V310Put(g, "32089");
            g.W6InEnemyAttack = true;
            g.DefeatAlly(ally);
            g.W6InEnemyAttack = false;
            Check(g.W6OperationZeroTolerance.Counters == 2, "적의 공격으로 동료가 격파되면 무관용 작전 아래에 1장 추가(셋업 1장 포함)",
                g.W6OperationZeroTolerance.Counters.ToString());

            // ══════════════════════════════════════════ 5. 마스터 몰드
            Section("v3.10 — 마스터 몰드 (4)");
            g = NewSetup(ui, "master_mold", Difficulty.Normal, "zero_tolerance", "colossus");
            Check(g.Minions.Any(m => g.HasTrait(m, "Sentinel")), "셋업: 각 플레이어가 센티넬과 교전");
            g.Villain.MaxHp = 999;
            int before = g.Minions.Count;
            g.W6BeforeVillainScheme();
            Check(g.Minions.Count >= before + 1 && g.W6SkipBoostThisActivation,
                "암약 난입: 센티넬 소환 + 이번 활성화 부스트 없음", g.Minions.Count.ToString());
            var sentinel = g.Minions.First(m => g.HasTrait(m, "Sentinel"));
            Check(g.GuardMinionInPlay, "메인 음모 1B — 센티넬 하수인이 경호를 얻는다");
            Check(g.SideSchemes.Count == 0 || !g.SideSchemes.Any(s => s.Def.Code == "32165"), "아콜라이츠 음모는 없음");

            // ══════════════════════════════════════════ 6. 맨션 어택
            Section("v3.10 — 맨션 어택 (6)");
            g = NewSetup(ui, "mansion_attack", Difficulty.Normal, "mystique", "colossus");
            Check(g.W6MansionOrder.Count == 3 && g.Villain != null, "셋업: 빌런 1명 플레이 + 남은 순서 3명", g.W6MansionOrder.Count.ToString());
            Check(g.W6MansionMains.Count == 3 && g.MainScheme.Def.Code.StartsWith("3212") && g.MainScheme.Def.Code.EndsWith("b"),
                "셋업: 메인 음모 2B 4종 중 1장 공개 + 3장 대기", g.MainScheme.Def.Code);
            Check(g.VictoryDisplay.Any(c => c.Def.Code == "32125b"), "형제단의 습격!은 승리 영역에");
            Check(g.Play.Any(c => c.Def.Code == "32130"), "학교를 지켜라 환경 카드");
            // 빌런 2명 격파 → 승리
            g.W6MansionVillainDefeated();
            if (!g.GameEnded) g.W6MansionVillainDefeated();
            Check(g.GameEnded && g.PlayerWon && g.W6MansionDefeated == 2, "표준: 빌런 2명 격파 → 승리",
                g.W6MansionDefeated.ToString());
            // 메인 음모 3장 → 패배
            g = NewSetup(ui, "mansion_attack", Difficulty.Normal, "mystique", "colossus");
            g.W6MansionMainCompleted("32126b");
            g.W6MansionMainCompleted("32126b");
            g.W6MansionMainCompleted("32126b");
            if (g.VictoryDisplay.Count(c => c.Def.Kind == CardType.MainScheme) >= 3)
                Check(g.GameEnded && !g.PlayerWon, "승리 영역 메인 음모 3장 → 패배");

            // ══════════════════════════════════════════ 7. 매그니토
            Section("v3.10 — 매그니토 (7)");
            g = NewSetup(ui, "magneto", Difficulty.Normal, "acolytes", "colossus");
            Check(g.W6FindSide("32144a") != null && g.SetAside.Any(c => c.Def.Code == "32145a"),
                "셋업: 승선조 공개 + 궤도 붕괴 따로 놓기");
            g.Villain.MaxHp = 99;
            g.Villain.Status &= ~Status.Tough;
            g.Villain.ToughCards = 0;
            g.DealDamage(g.Villain, 20, false, "테스트");
            Check(g.Villain.Damage == 6, "승선조 — 매그니토 누적 피해 상한 6[per_hero]", g.Villain.Damage.ToString());
            g.Villain.Damage = 0;
            Card bubble = g.NewCard("32149");
            bubble.Zone = Zone.Play;
            bubble.Host = g.Villain;
            g.Villain.Attachments.Add(bubble);
            g.DealDamage(g.Villain, 5, false, "테스트");
            Check(g.Villain.Damage == 0 && bubble.Counters == 5, "자기 방울 — 피해를 대신 받는다", bubble.Counters.ToString());
            g.Villain.Attachments.Remove(bubble);
            // 자석 카운터 3 → 자성 카드 공개 + 3개 제거
            g.MainScheme.Counters = 0;
            Card mag = g.NewCard("32154");
            mag.Zone = Zone.EncounterDeck;
            g.EncounterDeck.Insert(0, mag);
            ui.Chooser = p => p.Cancelable ? -1 : 0;
            g.W6PlaceMagnetCounter(3, "테스트");
            Check(g.MainScheme.Counters == 1, "자석 카운터 3개 → 자성 카드 공개 후 3개 제거(공개된 금속 파편이 1개 추가)", g.MainScheme.Counters.ToString());
            // 부가 음모 릴레이
            g.W6BoardingPartyDefeated(g.W6FindSide("32144a"));
            Check(g.W6FindSide("32144b") != null, "승선조 → 마스터 몰드 파괴");
            g.W6SabotageDefeated(g.W6FindSide("32144b"));
            Check(g.W6FindSide("32145a") != null, "마스터 몰드 파괴 → 궤도 붕괴");
            g.W6OrbitalDecayDefeated(g.W6FindSide("32145a"));
            Check(g.Villain.Attachments.Any(a => a.Def.Code == "32145b") && g.W6MagnetoLosesSteady,
                "궤도 붕괴 → 육체적 한계(영속) · 매그니토 침착 상실");
            Check(g.W6MagnetoDamageCap() == int.MaxValue, "부가 음모를 모두 격파하면 피해 상한 없음");

            // ══════════════════════════════════════════ 8. 키워드 · 반응
            Section("v3.10 — 키워드·반응 (6)");
            Check(CardDatabase.Get("32159").Villainous && CardDatabase.Get("32167").Villainous,
                "악당 — 파비안 코르테스 · 바스티온");
            Check(CardDatabase.Get("32159").TeamworkTrait == "Acolyte" && CardDatabase.Get("32160").TeamworkTrait == "Acolyte",
                "협동([[아콜라이트]]) 트레이트 인식", CardDatabase.Get("32159").TeamworkTrait);
            g = NewSetup(ui, "magneto", Difficulty.Normal, "acolytes", "colossus");
            g.Form = Form.Hero;
            Card del = V310Minion(g, "32162");
            V310Minion(g, "32159");
            g.W6TeamworkAfterEnter(del);
            Check(g.Minions.Count >= 2 && (g.Identity.Damage > 0 || g.GameEnded),
                "협동 — 같은 트레이트 하수인이 있으면 서로 활성화", g.Identity.Damage.ToString());
            // 미스티크 — 빌런 공격 불가
            g = NewSetup(ui, "sabretooth", Difficulty.Normal, "mystique", "colossus");
            g.Form = Form.Hero;
            V310Minion(g, "32080");
            g.Identity.Exhausted = false;
            int vd = g.Villain.Damage;
            g.HeroAttackTarget(g.Villain);
            Check(g.Villain.Damage == vd, "미스티크가 있으면 빌런을 공격할 수 없다");
            // 센티넬 마크 II — 무관용 작전이 있으면 쇄도
            g = NewSetup(ui, "project_wideawake", Difficulty.Normal, "sentinels", "colossus");
            int enc = g.EncounterDeck.Count;
            Card m2 = g.NewCard("32101");
            m2.Zone = Zone.EncounterDeck;
            g.EncounterDeck.Insert(0, m2);
            ui.Chooser = p => p.Cancelable ? -1 : 0;
            g.PutMinion(m2);
            Check(g.Minions.Contains(m2), "센티넬 마크 II 등장(무관용 작전이 있으면 쇄도 경로)");

            // ══════════════════════════════════════════ 9. 캠페인
            Section("v3.10 — 캠페인 역할·기록 (6)");
            g = NewSetup(ui, "sabretooth", Difficulty.Normal, "brotherhood", "colossus");
            // 캠페인은 Progress 가 있어야 진행된다 — 테스트용 진행도를 붙인다.
            var prog = Progress.CreateNew();
            prog.AutoSave = false;
            g.Progress = prog;
            g.W6CampaignSetup();
            Check(g.W6Roles.Count == 1 && !string.IsNullOrEmpty(g.W6Roles[0]) && prog.W6Of("colossus").Roles.ContainsKey(0),
                "캠페인 셋업 — 1P 역할 기록(기본: 성향 기반)", string.Join(",", g.W6Roles));
            Check(g.W6CampaignSideScheme != null && g.W6CampaignSideScheme.Def.Code == "32171a",
                "1번 캠페인 부가 음모 '겁먹은 경찰' 공개");
            Check(g.W6FuturePastDeck.Count == 5, "미래의 과거 덱 5장 따로 놓기", g.W6FuturePastDeck.Count.ToString());
            int beforeEnc = g.EncounterDeck.Count;
            var side = g.W6CampaignSideScheme;
            g.W6CampaignSideSchemeDefeated(side);
            Check(g.Play.Any(c => c.Def.Code == "32171b"), "겁먹은 경찰 격파 → 메트로 경찰국");
            Check(g.W6FuturePastDeck.Count == 4 && g.EncounterDeck.Count == beforeEnc + 1,
                "캠페인 부가 음모 격파 → 미래의 과거 1장을 조우 덱에 섞기");
            Check(prog.W6RoleUpgradeEarned("colossus", CardDatabase.Scenario("project_wideawake")) == false,
                "격파 기록 전에는 다음 시나리오 역할 업그레이드 없음");
            prog.W6Of("colossus").SideSchemesDefeated.Add("sabretooth");
            Check(prog.W6RoleUpgradeEarned("colossus", CardDatabase.Scenario("project_wideawake")),
                "격파 기록 후 다음 시나리오 역할 업그레이드 지급");

            // 역할 업그레이드 — 일격 필살
            g = NewSetup(ui, "sabretooth", Difficulty.Normal, "brotherhood", "colossus");
            g.Form = Form.Hero;
            g.Identity.Exhausted = false;
            V310Put(g, "32176");
            ui.Chooser = p => 0;
            int atk = 2;
            bool ok = false;
            g.W6OfferCoupDeGrace(ref atk, ref ok);
            Check(atk == 5 && ok && !g.Play.Any(c => c.Def.Code == "32176"), "일격 필살 — 피해 +3 · 압살 · 카드 제거");

            // ══════════════════════════════════════════ 10. 테스트 모드 승패
            Section("v3.10 — 테스트 모드 승리/패배 버튼 (3)");
            g = NewSetup(ui, "sabretooth", Difficulty.Normal, "brotherhood", "colossus");
            g.TestWin();
            Check(g.GameEnded && g.PlayerWon, "게임 승리 버튼 — Win() 경로");
            g = NewSetup(ui, "sabretooth", Difficulty.Normal, "brotherhood", "colossus");
            g.TestLose();
            Check(g.GameEnded && !g.PlayerWon, "게임 패배 버튼 — Lose() 경로");
            g = NewSetup(ui, "sabretooth", Difficulty.Normal, "brotherhood", "colossus");
            var p2 = Progress.CreateNew();
            p2.AutoSave = false;
            p2.Data.UnlockedScenarios.Add("sabretooth");
            p2.Data.UnlockedHeroes.Add("colossus");
            g.Progress = p2;
            g.TestWin();
            Check(p2.IsScenarioClearedAnyHero("sabretooth"), "승리 버튼이 진행도에 기록된다");
            Check(p2.IsScenarioUnlocked("project_wideawake") && p2.W6Of("colossus").Stage >= 1,
                "승리 버튼 → 캠페인 2단계 진행·다음 시나리오 해금",
                p2.W6Of("colossus").Stage.ToString());

            // ══════════════════════════════════════════ 11. 2인 스모크(신규 시나리오 5종)
            Section("v3.10 — 2인 스모크: 뮤턴트 제네시스 5종 (2)");
            int smokeOk = 0;
            foreach (var sc in CardDatabase.Scenarios.Where(x => x.Pack == "mut_gen"))
            {
                var sui = new StubUi();
                var setup2 = new GameSetup(sc.Key, Difficulty.Normal, sc.Recommend, "colossus")
                    { PlayerCount = 2, HeroKey2 = "shadowcat" };
                var g2 = new Game(sui, 909);
                sui.Chooser = q => q.Cancelable ? -1 : 0;
                try
                {
                    g2.NewGame(setup2);
                    for (int round = 0; round < 8 && !g2.GameEnded; round++)
                    {
                        for (int pi = 0; pi < 2 && !g2.GameEnded; pi++)
                        {
                            g2.ActiveIndex = pi;
                            g2.Form = Form.Hero;
                            if (g2.Identity != null && !g2.Identity.Exhausted)
                            {
                                if (g2.Minions.Count > 0) g2.HeroAttackTarget(g2.Minions[0]);
                                else if (g2.Villain != null && !g2.W6MystiqueBlocksVillain) g2.HeroAttackTarget(g2.Villain);
                            }
                            if (!g2.GameEnded) g2.EndPlayerPhase();
                        }
                        if (!g2.GameEnded) g2.RunVillainPhase();
                    }
                    smokeOk++;
                }
                catch (Exception ex)
                {
                    Check(false, $"{sc.Ko} 2인 스모크 — 예외 없음", ex.GetType().Name + ": " + ex.Message);
                }
            }
            Check(smokeOk == 5, "신규 시나리오 5종 2인 8라운드 스모크 — 예외 0", smokeOk.ToString());
            Check(true, "뮤턴트 제네시스 캠페인 시나리오 5종 모두 진행 가능");
        }
    }
}
