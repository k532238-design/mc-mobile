using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// v1.9.13 — 패치 5건 중 엔진에서 검증할 수 있는 부분.
    ///   · ① 아이언맨 손패 = 1 + [[기술]] 업그레이드 수(최대 7)
    ///   · ② 조우 덱에서 꺼내 바로 필드에 놓는 경로도 인쇄 카운터로 시작한다
    ///        (크로스본즈의 기관총 04064 탄약 2 — 크로스본즈 (II) 공개 / 장착 카드·환경 전수)
    ///   · ③ 캠페인 영웅 자유 전환 — 영웅별 슬롯이 따로 저장된다
    ///   · ④ 캠페인 부분 되돌리기 — 단계별 클리어 스냅샷, `초기화`는 그 빌런부터만 되돌린다
    ///       (progress.json 저장·재로드 포함)
    /// 나머지(호버 문구 · 초기화 버튼 노출 · 배지 통일 · 미해금 호버 차단)는 화면 코드라
    /// verify_ui_v1913.py 로 검사한다.
    /// </summary>
    public static partial class Program
    {
        /// <summary>아이언맨 카드의 기술 업그레이드를 n장 플레이 영역에 놓는다.</summary>
        private static void PutTechUpgrades(Game g, int n)
        {
            List<CardDef> tech = CardDatabase.All.Values
                .Where(d => d.Kind == CardType.Upgrade && d.Faction != Faction.Encounter &&
                            (d.Traits ?? "").Contains("Tech"))
                .OrderBy(d => d.Code)
                .ToList();
            for (int i = 0; i < n && i < tech.Count; i++)
            {
                Card c = g.NewCard(tech[i].Code);
                c.Zone = Zone.Play;
                g.Play.Add(c);
            }
        }

        private static void V1913(StubUi ui)
        {
            // ══════════════════════════════════════════ ① 아이언맨 손패 실측
            Section("v1.9.13 — ① 아이언맨 손패 = 1 + 기술 업그레이드 수(최대 7)");
            {
                var u = new StubUi();
                Game g = NewSetup(u, "rhino", Difficulty.Normal, "bomb_scare", "iron-man");
                Check(g.HeroDef.Code == "01029a", "아이언맨 셋업", g.HeroDef.Code);
                g.Form = Form.Hero;
                g.Play.Clear();
                Check(g.TechUpgradeCount == 0, "처음에는 기술 업그레이드 0장", g.TechUpgradeCount.ToString());
                Check(g.HeroHandSize == 1, "기술 업그레이드 0장 → 히어로 손패 1", g.HeroHandSize.ToString());
                Check(g.MaxHandSize == 1, "히어로 형태 손패 크기 1", g.MaxHandSize.ToString());

                PutTechUpgrades(g, 3);
                Check(g.TechUpgradeCount == 3, "기술 업그레이드 3장", g.TechUpgradeCount.ToString());
                Check(g.HeroHandSize == 4, "기술 3장이면 손패 4 (호버에 '손패 4'로 보이는 값)", g.HeroHandSize.ToString());
                Check(g.MaxHandSize == 4, "히어로 형태 최종 손패 4", g.MaxHandSize.ToString());

                PutTechUpgrades(g, 10);
                Check(g.TechUpgradeCount >= 13, "기술 업그레이드를 10장 더", g.TechUpgradeCount.ToString());
                Check(g.HeroHandSize == 7, "아무리 많아도 최대 7", g.HeroHandSize.ToString());

                // 일상 형태는 아이언맨의 기술 보정을 받지 않는다(토니 스타크 인쇄 손패).
                g.Form = Form.AlterEgo;
                Check(g.MaxHandSize == g.AlterDef.Hand, "일상 형태는 인쇄 손패 그대로", g.MaxHandSize.ToString());

                // 다른 영웅은 기술 업그레이드를 세지 않는다
                var u2 = new StubUi();
                Game g2 = NewSetup(u2, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
                g2.Form = Form.Hero;
                g2.Play.Clear();
                int before = g2.HeroHandSize;
                PutTechUpgrades(g2, 3);
                Check(g2.HeroHandSize == before, "다른 영웅은 기술 업그레이드로 손패가 늘지 않는다",
                    before + " → " + g2.HeroHandSize);
            }

            // ══════════════════════════════════════════ ② 인쇄 카운터 누락
            Section("v1.9.13 — ② 크로스본즈의 기관총(04064) 탄약 카운터 2");
            {
                var u = new StubUi();
                Game g = NewSetup(u, "crossbones", Difficulty.Normal, "hydra_assault", "hawkeye");
                Check(Game.PrintedCounters("04064") == 2, "기관총 인쇄 카운터 2", Game.PrintedCounters("04064").ToString());

                // 크로스본즈 (II) 공개 → 조우 덱에서 꺼내 바로 장착
                Card boss = g.NewCard("04059");
                boss.Zone = Zone.Play;
                boss.MaxHp = boss.Def.Hp;
                g.Villain = boss;
                if (!g.EncounterDeck.Concat(g.EncounterDiscard).Any(c => c.Def.Code == "04064"))
                    g.EncounterDeck.Insert(0, g.NewCard("04064"));
                u.Prompts.Clear();
                g.Wave2OnVillainRevealed(boss);
                Card gun = boss.Attachments.FirstOrDefault(a => a.Def.Code == "04064");
                Check(gun != null, "크로스본즈 (II) → 기관총 장착");
                Check(gun != null && gun.Counters == 2, "장착된 기관총의 탄약 카운터 2",
                    gun == null ? "없음" : gun.Counters.ToString());
                Check(gun != null && gun.Host == boss, "장착 대상(Host) = 빌런");
                Check(gun != null && gun.Zone == Zone.Play, "필드(Play)에 있음");

                // 카운터를 쓰고 다시 장착하면 인쇄값으로 돌아온다
                if (gun != null) { gun.Counters = 0; g.AttachToVillain(gun); }
                Check(gun != null && gun.Counters == 2, "떼었다 다시 장착해도 탄약 2로 시작", gun == null ? "없음" : gun.Counters.ToString());

                // ── 실제 빌런 단계 전환 경로(진짜 게임 흐름)로도 확인
                var u5 = new StubUi();
                Game g5 = NewSetup(u5, "crossbones", Difficulty.Normal, "hydra_assault", "hawkeye");
                u5.Chooser = p => 0;
                Check(g5.Villain.Def.Code == "04058", "크로스본즈 (I)로 시작", g5.Villain.Def.Code);
                g5.TestAdvanceVillain();
                Card gun5 = g5.Villain.Attachments.FirstOrDefault(a => a.Def.Code == "04064");
                Check(g5.Villain.Def.Code == "04059", "2페이즈 — 크로스본즈 (II)", g5.Villain.Def.Code);
                Check(gun5 != null && gun5.Counters == 2, "단계 전환으로 장착된 기관총도 탄약 2",
                    gun5 == null ? "기관총 없음" : gun5.Counters.ToString());

                // ── 전수 점검: 조우 덱에서 꺼내 필드에 놓는 카드 중 인쇄 카운터가 있는 것 전부
                List<CardDef> withCounters = CardDatabase.All.Values
                    .Where(d => d.Faction == Faction.Encounter && d.DefaultCounters > 0)
                    .OrderBy(d => d.Code)
                    .ToList();
                Check(withCounters.Count >= 2, "인쇄 카운터가 있는 조우 카드 목록", withCounters.Count.ToString());
                int attachChecked = 0, envChecked = 0, obligationChecked = 0, otherKinds = 0;
                foreach (CardDef d in withCounters)
                {
                    var uu = new StubUi();
                    Game gg = NewSetup(uu, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
                    var c = new Card(d) { Uid = "x-" + d.Code };   // 카운터 0에서 시작
                    // v3.8 — 인원수 카운터: [per_hero] N(04064)은 ×플레이어 수, 광신(16110)은 '1 + 플레이어당 1'.
                    int expect = Game.IsPerHeroCounters(d.Code) ? d.DefaultCounters * gg.PlayerCount
                               : d.Code == "16110" ? d.DefaultCounters + gg.PlayerCount
                               : d.DefaultCounters;
                    if (d.Kind == CardType.Attachment)
                    {
                        // Wave 11 — 베어 허그(60164)는 킹핀이 [[무술가]]일 때만 히어로에게 장착된다.
                        if (d.Code == "60164") gg.Villain.GrantedTraits.Add("Martial Artist");
                        gg.AttachEncounter(c);
                        Check(c.Counters == expect, $"{d.Code} {d.Ko} — 장착 시 인쇄 카운터 {expect}",
                            c.Counters + " / " + c.Zone + (c.Host == null ? " / 호스트 없음" : " / " + c.Host.Name));
                        attachChecked++;
                    }
                    else if (d.Kind == CardType.Environment)
                    {
                        gg.PutEnvironment(c);
                        Check(c.Counters == expect, $"{d.Code} {d.Ko} — 환경 진입 시 인쇄 카운터 {expect}",
                            c.Counters.ToString());
                        envChecked++;
                    }
                    else if (d.Kind == CardType.Obligation)
                    {
                        // Wave 9 — 사용 카운터가 있는 의무(50134 무고한 행인들 · 51031 티찰라의 그림자 ·
                        // 53029 할렘의 수호자)는 의무 해결 경로가 인쇄 카운터로 플레이 영역에 놓는다.
                        gg.ResolveObligation(c);
                        Check(c.Counters == expect, $"{d.Code} {d.Ko} — 의무 해결 시 인쇄 카운터 {expect}",
                            c.Counters + " / " + c.Zone);
                        obligationChecked++;
                    }
                    else if (d.Kind == CardType.Support || d.Kind == CardType.Minion)
                    {
                        // Wave 11 — 데일리 뷰글 서포트(60153~60156)는 시나리오 셋업이, 스팟·스틸트맨
                        //  (60171·60172)은 하수인 등장 처리가 인쇄 카운터를 놓는다. 생성 경로(NewCard)도
                        //  defaultCounters를 그대로 얹는지 확인한다.
                        Card nc = gg.NewCard(d.Code);
                        Check(nc.Counters == expect, $"{d.Code} {d.Ko} — 생성 시 인쇄 카운터 {expect}",
                            nc.Counters.ToString());
                        otherKinds++;
                    }
                    else
                    {
                        otherKinds++;
                        Check(false, $"{d.Code} {d.Ko} — 처리 경로가 없는 종류({d.Kind})의 인쇄 카운터", d.DefaultCounters.ToString());
                    }
                }
                Check(attachChecked >= 1 && envChecked >= 1 && obligationChecked >= 1,
                    "장착·환경·의무 경로 모두 검사됨",
                    $"장착 {attachChecked} · 환경 {envChecked} · 의무 {obligationChecked} · 그 밖 {otherKinds}");
                Check(otherKinds == 6, "서포트·하수인 인쇄 카운터 6장(Wave 11 데일리 뷰글 4 · 스팟 · 스틸트맨)", otherKinds.ToString());

                // 플레이어 카드는 NewCard(진입 카운터) 경로로 들어온다
                Check(g.NewCard("04042").Counters == 3, "전술 공격팀(04042) 카운터 3", g.NewCard("04042").Counters.ToString());
            }

            // ══════════════════════════════════════════ ③ 캠페인 영웅 자유 전환
            Section("v1.9.13 — ③ 캠페인 영웅 자유 전환(영웅별 슬롯)");
            {
                var prog = CampaignProgress("crossbones", "absorbing_man", "taskmaster", "zola", "red_skull");
                prog.ApplyVictory("hawkeye", "crossbones", Difficulty.Normal, 5);
                prog.ApplyCampaignVictory("hawkeye", CardDatabase.Scenario("crossbones"), 6, 0);
                prog.TakeCampaignUpgrade("hawkeye", "04155");
                prog.ApplyCampaignVictory("hawkeye", CardDatabase.Scenario("absorbing_man"), 5, 2);
                prog.ApplyCampaignVictory("hawkeye", CardDatabase.Scenario("taskmaster"), 4, 0);
                Check(prog.CampaignStageOf("hawkeye") == 3, "호크아이 3단계", prog.CampaignStageOf("hawkeye").ToString());

                // 다른 영웅은 자기 슬롯에서 1번부터 — 잠기지 않는다
                Check(prog.IsCampaignScenarioOpen("spider-woman", CardDatabase.Scenario("crossbones")),
                    "스파이더우먼은 1번(크로스본즈)을 시작할 수 있다");
                Check(!prog.IsCampaignScenarioOpen("spider-woman", CardDatabase.Scenario("absorbing_man")),
                    "다른 영웅의 2번은 여전히 잠김(영웅별 진행)");

                var u = new StubUi();
                var sw = new Game(u, 11) { Progress = prog };
                sw.NewGame(new GameSetup("crossbones", Difficulty.Normal, "hydra_assault", "spider-woman"));
                Check(sw.Scenario.Key == "crossbones" && sw.HeroDeck.Key == "spider-woman",
                    "캠페인 진행 중에도 다른 영웅으로 시작할 수 있다");

                Check(prog.CampaignStageOf("hawkeye") == 3, "다른 영웅으로 플레이해도 호크아이 진도는 3 그대로",
                    prog.CampaignStageOf("hawkeye").ToString());
                Check(prog.CampaignCards("hawkeye").Contains("04155"), "호크아이 캠페인 카드도 그대로");
                Check(prog.IsCampaignScenarioOpen("hawkeye", CardDatabase.Scenario("zola")),
                    "호크아이는 4번(졸라)에서 이어갈 수 있다");
                var hk = new Game(new StubUi(), 12) { Progress = prog };
                hk.NewGame(new GameSetup("zola", Difficulty.Normal, "", "hawkeye"));
                Check(hk.Scenario.Key == "zola", "호크아이로 4번 시작", hk.Scenario.Key);
            }

            // ══════════════════════════════════════════ ④ 캠페인 부분 되돌리기
            Section("v1.9.13 — ④ 캠페인 초기화는 그 빌런 단계부터만 되돌린다(스냅샷)");
            {
                var prog = CampaignProgress("crossbones", "absorbing_man", "taskmaster", "zola", "red_skull");
                var hero = "hawkeye";

                // 1단계 — 남은 체력 6, 기술 업그레이드 1장
                prog.ApplyVictory(hero, "crossbones", Difficulty.Normal, 5);
                CampaignVictory cv1 = prog.ApplyCampaignVictory(hero, CardDatabase.Scenario("crossbones"), 6, 0);
                prog.TakeCampaignUpgrade(hero, "04155");
                prog.CaptureCampaignSnapshot(hero);   // 실제 게임 흐름(RecordCampaignVictory)과 같은 시점
                CampaignSave save = prog.FindCampaign(hero);
                Check(cv1.FirstClearOfStage && save.Snapshots.ContainsKey(1), "1단계 클리어 스냅샷");
                Check(save.Snapshots[1].Hp == 6 && save.Snapshots[1].Upgrades.Contains("04155"),
                    "1단계 스냅샷 — 체력 6 · 기술 업그레이드 포함",
                    $"hp {save.Snapshots[1].Hp} / {string.Join(",", save.Snapshots[1].Upgrades)}");

                // 2단계 — 남은 체력 4, 지연 카운터 3, 기본 업그레이드 1장
                prog.ApplyVictory(hero, "absorbing_man", Difficulty.Normal, 6);
                prog.ApplyCampaignVictory(hero, CardDatabase.Scenario("absorbing_man"), 4, 3);
                prog.TakeCampaignUpgrade(hero, "04159a");
                prog.CaptureCampaignSnapshot(hero);
                Check(save.Snapshots[2].Hp == 4 && save.Snapshots[2].DelayCounters == 3,
                    "2단계 스냅샷 — 체력 4 · 지연 3", $"hp {save.Snapshots[2].Hp} / delay {save.Snapshots[2].DelayCounters}");

                // 3단계 — 구출 동료 1명
                prog.ApplyVictory(hero, "taskmaster", Difficulty.Normal, 7);
                prog.ApplyCampaignVictory(hero, CardDatabase.Scenario("taskmaster"), 5, 0);
                prog.TakeCampaignAlly(hero, "04097");
                prog.CaptureCampaignSnapshot(hero);
                Check(save.Snapshots[3].Allies.Contains("04097"), "3단계 스냅샷 — 구출 동료 포함");

                // 4단계 — 개량 업그레이드로 교체
                prog.ApplyVictory(hero, "zola", Difficulty.Normal, 8);
                CampaignVictory cv4 = prog.ApplyCampaignVictory(hero, CardDatabase.Scenario("zola"), 3, 0);
                Check(cv4.Stage == 4 && prog.CampaignCards(hero).Contains("04159b"), "4단계 — 개량 업그레이드",
                    string.Join(",", prog.CampaignCards(hero)));

                // ── '3단계 태스크마스터 이후 진행을 초기화' → 2단계 클리어 상태로
                CampaignRollback rb = prog.RollbackCampaign(hero, 3);
                save = prog.FindCampaign(hero);
                Check(rb.Applied && rb.Stage == 2 && save.Stage == 2, "되돌린 단계 = 2", save.Stage.ToString());
                Check(rb.SnapshotRestored, "2단계 스냅샷으로 복원");
                Check(save.Hp == 4, "남은 체력 4로 복원", save.Hp.ToString());
                Check(save.DelayCounters == 3, "지연 카운터 3으로 복원", save.DelayCounters.ToString());
                Check(save.Upgrades.Count == 2 && save.Upgrades.Contains("04155") && save.Upgrades.Contains("04159a"),
                    "업그레이드는 2단계 시점 것으로 복원", string.Join(",", save.Upgrades));
                Check(!save.Upgrades.Contains("04159b"), "4단계 개량 업그레이드는 사라진다");
                Check(save.Allies.Count == 0, "3단계에서 데려간 동료는 사라진다", string.Join(",", save.Allies));
                Check(!save.Completed, "완료 아님");
                Check(!save.Snapshots.ContainsKey(3) && !save.Snapshots.ContainsKey(4),
                    "3단계 이후 스냅샷은 지운다", string.Join(",", save.Snapshots.Keys));
                Check(save.Snapshots.ContainsKey(2), "2단계 스냅샷은 남는다");

                // 3번부터 다시, 4·5번은 다시 잠긴다
                Check(prog.IsCampaignScenarioOpen(hero, CardDatabase.Scenario("taskmaster")), "3번(태스크마스터) 다시 열림");
                Check(!prog.IsCampaignScenarioOpen(hero, CardDatabase.Scenario("zola")), "4번은 다시 잠김");
                Check(!prog.IsCampaignScenarioOpen(hero, CardDatabase.Scenario("red_skull")), "5번도 다시 잠김");
                Check(prog.IsCleared(hero, "zola", Difficulty.Normal), "시나리오 클리어 기록은 그대로 남는다");

                // ── 1번 빌런 초기화 → 0단계(처음)
                CampaignRollback rb1 = prog.RollbackCampaign(hero, 1);
                Check(rb1.Applied && prog.CampaignStageOf(hero) == 0, "1번 초기화 → 0단계", prog.CampaignStageOf(hero).ToString());
                Check(prog.CampaignCards(hero).Count == 0, "캠페인 카드도 비운다");
                Check(prog.FindCampaign(hero).Hp == -1 && prog.FindCampaign(hero).DelayCounters == 0, "체력·지연 카운터 초기화");
                Check(prog.FindCampaign(hero).Snapshots.Count == 0, "스냅샷도 비운다");

                // ══ 5단계 완료 후 5번 초기화
                var prog2 = CampaignProgress("crossbones", "absorbing_man", "taskmaster", "zola", "red_skull");
                string h2 = "spider-woman";
                foreach (string sk in new[] { "crossbones", "absorbing_man", "taskmaster", "zola", "red_skull" })
                {
                    prog2.ApplyVictory(h2, sk, Difficulty.Normal, 5);
                    prog2.ApplyCampaignVictory(h2, CardDatabase.Scenario(sk), 5, 0);
                    prog2.CaptureCampaignSnapshot(h2);
                }
                Check(prog2.FindCampaign(h2).Completed, "5단계 완료 상태");
                CampaignRollback rb5 = prog2.RollbackCampaign(h2, 5);
                Check(rb5.Stage == 4 && !prog2.FindCampaign(h2).Completed, "5번 초기화 → 4단계 · 완료 해제",
                    prog2.CampaignStageOf(h2) + " / " + prog2.FindCampaign(h2).Completed);
                Check(prog2.IsCampaignScenarioOpen(h2, CardDatabase.Scenario("red_skull")), "5번 다시 열림");
                Check(prog2.FindCampaign(h2).Hp == 5, "4단계 클리어 체력으로 복원", prog2.FindCampaign(h2).Hp.ToString());

                // ══ 이미 깬 단계를 다시 플레이해도 스냅샷은 덮어쓰지 않는다
                var prog3 = CampaignProgress("crossbones", "absorbing_man", "taskmaster");
                prog3.ApplyVictory(hero, "crossbones", Difficulty.Normal, 5);
                prog3.ApplyCampaignVictory(hero, CardDatabase.Scenario("crossbones"), 6, 0);
                prog3.CaptureCampaignSnapshot(hero);
                prog3.ApplyVictory(hero, "absorbing_man", Difficulty.Normal, 5);
                prog3.ApplyCampaignVictory(hero, CardDatabase.Scenario("absorbing_man"), 4, 1);
                prog3.CaptureCampaignSnapshot(hero);
                CampaignVictory replay = prog3.ApplyCampaignVictory(hero, CardDatabase.Scenario("crossbones"), 2, 0);
                Check(!replay.FirstClearOfStage, "이미 깬 1번 재플레이는 단계가 오르지 않는다");
                Check(prog3.FindCampaign(hero).Snapshots[1].Hp == 6, "1단계 스냅샷은 재플레이로 덮어쓰지 않는다",
                    prog3.FindCampaign(hero).Snapshots[1].Hp.ToString());

                // ══ 구버전 세이브(스냅샷 없음) — 단계만 되돌린다
                var pd = new ProgressData();
                foreach (string s in Progress.DefaultHeroKeys()) pd.UnlockedHeroes.Add(s);
                pd.UnlockedHeroes.Add("hawkeye");
                foreach (string s in new[] { "crossbones", "absorbing_man", "taskmaster", "zola", "red_skull" })
                    pd.UnlockedScenarios.Add(s);
                var legacy = new Progress(pd) { AutoSave = false };
                CampaignSave ls = legacy.CampaignOf("hawkeye");
                ls.Stage = 3; ls.Completed = false; ls.Hp = 2; ls.Upgrades.Add("04155");
                CampaignRollback lr = legacy.RollbackCampaign("hawkeye", 3);
                Check(lr.Applied && lr.Stage == 2 && !lr.SnapshotRestored, "구버전 세이브 — 단계만 되돌린다",
                    lr.Stage + " / restored " + lr.SnapshotRestored);
                Check(legacy.CampaignCards("hawkeye").Contains("04155"), "구버전 세이브 — 카드 목록은 최소 정리(그대로)");
                Check(legacy.IsCampaignScenarioOpen("hawkeye", CardDatabase.Scenario("taskmaster")), "구버전 세이브 — 3번 다시 열림");

                // ══ 아직 깨지 않은 단계(뒤 빌런)의 되돌리기는 아무 일도 하지 않는다
                var prog5 = CampaignProgress("crossbones", "absorbing_man", "taskmaster");
                prog5.ApplyVictory(hero, "crossbones", Difficulty.Normal, 5);
                prog5.ApplyCampaignVictory(hero, CardDatabase.Scenario("crossbones"), 6, 0);
                CampaignRollback far = prog5.RollbackCampaign(hero, 4);
                Check(!far.Applied && prog5.CampaignStageOf(hero) == 1, "깨지 않은 4번 되돌리기는 무시",
                    far.Applied + " / " + prog5.CampaignStageOf(hero));

                // ══ progress.json 저장·재로드 — 스냅샷까지 보존된다
                var prog4 = CampaignProgress("crossbones", "absorbing_man", "taskmaster");
                prog4.ApplyVictory(hero, "crossbones", Difficulty.Normal, 5);
                prog4.ApplyCampaignVictory(hero, CardDatabase.Scenario("crossbones"), 6, 0);
                prog4.TakeCampaignUpgrade(hero, "04156");
                prog4.CaptureCampaignSnapshot(hero);
                prog4.ApplyVictory(hero, "absorbing_man", Difficulty.Normal, 5);
                prog4.ApplyCampaignVictory(hero, CardDatabase.Scenario("absorbing_man"), 3, 4);
                prog4.CaptureCampaignSnapshot(hero);
                string tmp = Path.Combine(Path.GetTempPath(), "mc_v1913_progress_" + Guid.NewGuid().ToString("N") + ".json");
                try
                {
                    ProgressStore.Save(prog4, tmp);
                    Progress loaded = ProgressStore.Load(tmp);
                    CampaignSave lcs = loaded.FindCampaign(hero);
                    Check(lcs != null && lcs.Stage == 2, "저장·재로드 — 단계 2", lcs == null ? "없음" : lcs.Stage.ToString());
                    Check(lcs != null && lcs.Snapshots.ContainsKey(1) && lcs.Snapshots.ContainsKey(2),
                        "저장·재로드 — 스냅샷 1·2 보존",
                        lcs == null ? "없음" : string.Join(",", lcs.Snapshots.Keys));
                    Check(lcs != null && lcs.Snapshots[1].Hp == 6 && lcs.Snapshots[1].Upgrades.Contains("04156"),
                        "저장·재로드 — 1단계 스냅샷 내용(체력 6 · 04156)");
                    Check(lcs != null && lcs.Snapshots[2].DelayCounters == 4, "저장·재로드 — 2단계 지연 4",
                        lcs == null ? "없음" : lcs.Snapshots[2].DelayCounters.ToString());
                    CampaignRollback rr = loaded.RollbackCampaign(hero, 2);
                    Check(rr.SnapshotRestored && loaded.FindCampaign(hero).Hp == 6,
                        "재로드한 진행도에서도 되돌리기가 복원된다", loaded.FindCampaign(hero).Hp.ToString());

                    // ══ 구버전 progress.json(snapshots 항목 자체가 없음)도 그대로 읽힌다
                    File.WriteAllText(tmp, "{\"version\":1,\"unlockedScenarios\":[\"crossbones\",\"absorbing_man\"]," +
                        "\"unlockedHeroes\":[\"hawkeye\"],\"heroes\":{\"hawkeye\":{\"campaign\":{" +
                        "\"key\":\"redskull\",\"stage\":2,\"hp\":4,\"delay\":3,\"completed\":false," +
                        "\"upgrades\":[\"04155\",\"04159a\"],\"obligations\":[],\"allies\":[\"04097\"]}}}}");
                    Progress old = ProgressStore.Load(tmp);
                    CampaignSave ocs = old.FindCampaign(hero);
                    Check(ocs != null && ocs.Stage == 2 && ocs.Hp == 4 && ocs.DelayCounters == 3,
                        "구버전 progress.json — 단계·체력·지연 그대로 읽힘", ocs == null ? "없음" : ocs.Stage + " / " + ocs.Hp);
                    Check(ocs != null && ocs.Upgrades.Count == 2 && ocs.Allies.Contains("04097"),
                        "구버전 progress.json — 카드·동료 목록 그대로", ocs == null ? "없음" : string.Join(",", ocs.Upgrades));
                    Check(ocs != null && ocs.Snapshots.Count == 0, "구버전 progress.json — 스냅샷은 비어 있다",
                        ocs == null ? "없음" : ocs.Snapshots.Count.ToString());
                    CampaignRollback orr = old.RollbackCampaign(hero, 2);
                    Check(orr.Applied && !orr.SnapshotRestored && old.CampaignStageOf(hero) == 1,
                        "구버전 파일에서 되돌리기 — 단계만 되돌린다", old.CampaignStageOf(hero).ToString());
                }
                finally
                {
                    try { if (File.Exists(tmp)) File.Delete(tmp); } catch { }
                }
            }
        }
    }
}
