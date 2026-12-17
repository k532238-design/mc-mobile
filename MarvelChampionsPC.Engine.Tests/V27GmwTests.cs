using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// v2.7 (Wave 3 2/3) — 갤럭시의 수배자들 박스·캠페인.
    /// 그루트 성장 · 로켓 초과 피해 · 밀라노 · 컬렉션 · 파워 스톤 · 5시나리오 · 캠페인 유닛/마켓.
    /// </summary>
    public static partial class Program
    {
        private static Game GmwGame(StubUi ui, string scenario, string hero, Difficulty diff = Difficulty.Normal, int seed = 4242)
        {
            var g = new Game(ui, seed);
            g.NewGame(new GameSetup(scenario, diff, null, hero));
            return g;
        }

        private static void V27Gmw()
        {
            var ui = new StubUi();
            ui.Chooser = p => { for (int i = 0; i < p.Options.Count; i++) if (p.Options[i].Enabled) return i; return 0; };

            // ══════════════════════════════════════════ 1. 시나리오 5종 준비
            Section("v2.7 — 갤럭시 시나리오 5종 준비 (1)");

            Game g = GmwGame(ui, "drang", "groot");
            Check(g.Villain != null && g.Villain.Def.Code == "16058", "드랭 (I) 배치", g.Villain == null ? "-" : g.Villain.Def.Code);
            Check(g.MainScheme.Def.Code == "16061b", "지구 침공 (1B)", g.MainScheme.Def.Code);
            Check(g.GmwEnvironment("16063") != null, "바둔 함선 환경이 플레이에 있음");
            Check(g.GmwMilano != null, "밀라노가 플레이에 있음");
            Check(g.GmwMilano.Owner == g.Players[0], "밀라노는 첫 번째 플레이어가 조종");

            g = GmwGame(ui, "collector1", "groot");
            Check(g.Villain.Def.Code == "16070", "컬렉터 (I) 배치");
            Check(g.Collection.Count == 1, "박물관 잠입 셋업 — 각 플레이어 덱 맨 위 1장이 수집품에", g.Collection.Count.ToString());
            Check(g.GmwCollectionActive, "수집품 강제 난입 활성");

            g = GmwGame(ui, "collector2", "groot");
            Check(g.Villain.Def.Code == "16080a", "컬렉터 (A1) 배치");
            Check(g.GmwEnvironment("16085a") != null, "도서관 미궁이 플레이에 있음");
            Check(g.SetAside.Any(c => c.Def.Code == "16143"), "함선 지휘 조우 세트를 따로 빼 둠", g.SetAside.Count.ToString());

            g = GmwGame(ui, "nebula", "groot");
            Check(g.Villain.Def.Code == "16088", "네뷸라 (I) 배치");
            Check(g.GmwEnvironment("16093") != null, "네뷸라의 함선 환경이 있음");
            Check(g.Villain.Attachments.Any(a => a.Def.Code == "16149"), "파워 스톤이 네뷸라에게 장착");

            g = GmwGame(ui, "ronan", "groot");
            Check(g.Villain.Def.Code == "16103", "로난 (I) 배치");
            Check(g.Villain.Tough, "로난은 강인함을 가진 채 등장");
            Check(g.Villain.Attachments.Any(a => a.Def.Code == "16109"), "유니버설 웨폰를 로난에게 장착");
            Check(g.Identity.Attachments.Any(a => a.Def.Code == "16149"), "파워 스톤을 첫 번째 플레이어에게 장착");

            // ══════════════════════════════════════════ 2. 그루트 성장 카운터
            Section("v2.7 — 그루트 성장 카운터 (2)");

            g = GmwGame(ui, "drang", "groot");
            g.Form = Form.Hero;   // 식물 거인은 히어로 면 능력
            g.Identity.Counters = 5;
            int dmg0 = g.Identity.Damage;
            g.DealDamage(g.Identity, 3, false, "테스트");
            Check(g.Identity.Damage == dmg0 && g.Identity.Counters == 2,
                "성장 카운터 3개로 피해 3을 모두 방지", $"피해 {g.Identity.Damage - dmg0} / 성장 {g.Identity.Counters}");

            g = GmwGame(ui, "drang", "groot");
            g.Form = Form.Hero;
            g.Identity.Counters = 3;
            dmg0 = g.Identity.Damage;
            g.DealDamage(g.Identity, 5, false, "테스트");
            Check(g.Identity.Damage - dmg0 == 2 && g.Identity.Counters == 0,
                "카운터가 부족하면 남은 피해만 받는다", $"피해 {g.Identity.Damage - dmg0} / 성장 {g.Identity.Counters}");

            g = GmwGame(ui, "drang", "groot");
            g.Identity.Counters = 4;
            g.AddStatus(g.Identity, Status.Tough, "강인함");
            dmg0 = g.Identity.Damage;
            g.DealDamage(g.Identity, 4, false, "테스트");
            Check(g.Identity.Damage == dmg0 && g.Identity.Counters == 4 && !g.Identity.Tough,
                "강인함이 먼저 막으면 성장 카운터는 그대로");

            g = GmwGame(ui, "drang", "groot");
            Check(g.Form == Form.AlterEgo, "그루트는 일상 형태로 시작");
            g.AlterEgoSpecial();
            Check(g.Identity.Counters == 2, "급성장 — 성장 카운터 2개", g.Identity.Counters.ToString());
            g.AlterEgoSpecial();
            Check(g.Identity.Counters == 2, "급성장은 라운드당 1회");

            g = GmwGame(ui, "drang", "groot");
            g.Identity.Counters = 9;
            g.GmwAddGrowth(5, "테스트");
            Check(g.Identity.Counters == 10, "성장 카운터는 최대 10", g.Identity.Counters.ToString());

            // 16002 결실 — 핸들러로 성장 +2
            g = GmwGame(ui, "drang", "groot");
            g.Form = Form.Hero;
            Card fruition = GiveCard(g, "16002");
            g.PlayCard(fruition);
            Check(g.Identity.Counters == 2, "결실 — 성장 카운터 +2", g.Identity.Counters.ToString());

            // ══════════════════════════════════════════ 3. 로켓 초과 피해
            Section("v2.7 — 로켓 라쿤 초과 피해 드로우 (3)");

            g = GmwGame(ui, "drang", "rocket");
            g.Form = Form.Hero;
            Card small = g.NewCard("01101");
            small.Zone = Zone.Play;
            small.MaxHp = 1;
            g.Minions.Add(small);
            int handBefore = g.Hand.Count;
            g.DealDamage(small, 3, true, "테스트");
            Check(!g.Minions.Contains(small), "1 체력 하수인 격파");
            Check(g.Hand.Count >= handBefore, "초과 피해 → 카드 드로우(핸드 감소 없음)", $"{handBefore}→{g.Hand.Count}");

            g = GmwGame(ui, "drang", "rocket");
            g.Form = Form.Hero;
            Card big = g.NewCard("01101");
            big.Zone = Zone.Play;
            big.MaxHp = 10;
            g.Minions.Add(big);
            handBefore = g.Hand.Count;
            g.DealDamage(big, 3, false, "테스트");
            Check(g.Hand.Count == handBefore, "초과 피해가 없으면 드로우하지 않는다");

            g = GmwGame(ui, "drang", "rocket");
            g.Form = Form.AlterEgo;
            PutPlay(g, "16038");
            Card pistol = g.Play.First(c => c.Def.Code == "16038");
            Check(pistol.Counters == 3, "로켓의 권총 — 충전 카운터 3", pistol.Counters.ToString());
            g.Identity.Damage = 2;
            g.AlterEgoSpecial();
            Check(!g.Play.Any(c => c.Def.Code == "16038"), "만지작거리기 — 기술 업그레이드를 버림");
            Check(g.Hand.Count >= 2, "만지작거리기 — 카드 2장 드로우");

            // ══════════════════════════════════════════ 4. 밀라노
            Section("v2.7 — 밀라노 공유 서포트 (4)");

            g = GmwGame(ui, "drang", "groot");
            Check(g.BuildPaymentOptions(null).Any(o => o.Source == "milano"), "밀라노가 결제 자원 목록에 있음");
            Card milano = g.GmwMilano;
            var opt = g.BuildPaymentOptions(null).First(o => o.Source == "milano");
            var pay = new PaymentResult();
            pay.Used.Add(opt);
            g.ApplyPayment(pay, 1);
            Check(milano.Exhausted, "밀라노로 자원을 내면 소진");
            Check(!g.BuildPaymentOptions(null).Any(o => o.Source == "milano"), "소진된 밀라노는 다시 못 쓴다");

            var ui2 = new StubUi();
            ui2.Chooser = p => { for (int i = 0; i < p.Options.Count; i++) if (p.Options[i].Enabled) return i; return 0; };
            var duo = new Game(ui2, 777);
            duo.NewGame(new GameSetup("drang", Difficulty.Normal, null, "groot") { PlayerCount = 2, HeroKey2 = "rocket" });
            duo.FirstPlayerIndex = 0;
            duo.ActiveIndex = 0;
            duo.EndOfVillainPhase();
            Check(duo.FirstPlayerIndex == 1, "2인 — 라운드 종료에 선 플레이어가 넘어간다", duo.FirstPlayerIndex.ToString());
            Check(duo.GmwMilano != null && duo.GmwMilano.Owner == duo.Players[1], "밀라노 조종권이 새 선 플레이어에게");

            // ══════════════════════════════════════════ 5. 수집품
            Section("v2.7 — 컬렉션(수집품) 영역 (5)");

            g = GmwGame(ui, "collector1", "groot");
            int start = g.Collection.Count;
            Card up = g.NewCard("16007");
            up.Zone = Zone.Play;
            g.Play.Add(up);
            g.DiscardFromPlay(up, "테스트");
            Check(g.Collection.Contains(up) && !g.Discard.Contains(up), "플레이 영역 → 버린 더미 대신 수집품");
            Check(g.Collection.Count == start + 1, "수집품 장수 증가", g.Collection.Count.ToString());

            Card handCard = GiveCard(g, "16002");
            g.DiscardFromHand(handCard);
            Check(!g.Collection.Contains(handCard) && g.Discard.Contains(handCard), "손에서 버린 카드는 수집품으로 가지 않는다");

            g = GmwGame(ui, "collector1", "groot");
            g.GmwDiscardFromCollection(g.Collection[0]);
            Check(g.Collection.Count == 0, "수집품에서 카드를 버리면 장수가 줄어든다");

            g = GmwGame(ui, "collector1", "groot");
            for (int i = 0; i < 5 && !g.GameEnded; i++)
            {
                Card c = g.NewCard("16007");
                c.Zone = Zone.Play;
                g.Play.Add(c);
                g.DiscardFromPlay(c, "테스트");
            }
            Check(g.GameEnded && !g.PlayerWon, "수집품이 5×플레이어 수에 닿으면 패배", g.EndReason);

            g = GmwGame(ui, "drang", "groot");
            Card normal = g.NewCard("16007");
            normal.Zone = Zone.Play;
            g.Play.Add(normal);
            g.DiscardFromPlay(normal, "테스트");
            Check(!g.Collection.Contains(normal) && g.Discard.Contains(normal), "다른 시나리오에서는 수집품을 쓰지 않는다");

            // ══════════════════════════════════════════ 6. 파워 스톤
            Section("v2.7 — 파워 스톤 (6)");

            g = GmwGame(ui, "ronan", "groot");
            Card stone = g.Identity.Attachments.First(a => a.Def.Code == "16149");
            int atkBase = g.HeroAtk;
            g.DealDamage(g.Villain, 1, false, "테스트");
            Check(g.HeroAtk == atkBase, "파워 스톤은 히어로 공격 +1(이미 반영)", g.HeroAtk.ToString());

            g = GmwGame(ui, "ronan", "groot");
            g.Villain.Status &= ~Status.Tough;
            Card vs = g.GmwPowerStoneCard();
            vs.Host.Attachments.Remove(vs);
            int vAtk0 = g.VillainAtk;
            int vSch0 = g.VillainScheme;
            vs.Host = g.Villain;
            g.Villain.Attachments.Add(vs);
            int vAtk = g.VillainAtk;
            int vSch = g.VillainScheme;
            // 실물 인쇄 +1 ATK/+1 SCH(2026-12-17 전수 대조 — 예전 '보정 없음'은 MarvelCDB 누락을 따른 오판).
            Check(vAtk == vAtk0 + 1, "파워 스톤은 빌런 공격 +1(실물 인쇄 아이콘)", vAtk0 + " → " + vAtk);
            Check(vSch == vSch0 + 1, "파워 스톤은 빌런 암약 +1(실물 인쇄 아이콘)", vSch0 + " → " + vSch);
            int hpBefore = g.Villain.Damage;
            g.DealDamage(g.Villain, 3, false, "테스트");
            // v2.8 — 파워 스톤은 '단일 공격'으로 3점 이상을 줬을 때만 움직인다(피해만으로는 그대로).
            Check(g.Villain.Attachments.Any(a => a.Def.Code == "16149"), "피해만으로는 파워 스톤이 움직이지 않는다");
            g.GmwPowerStoneAfterAttack(g.Identity, g.Villain, 3);
            Check(g.Identity.Attachments.Any(a => a.Def.Code == "16149"), "단일 공격 3점을 준 히어로에게 파워 스톤 이동");
            Check(!g.Villain.Attachments.Any(a => a.Def.Code == "16149"), "빌런에게서는 떨어진다");

            g = GmwGame(ui, "ronan", "groot");
            g.Villain.Status &= ~Status.Tough;
            Card vs2 = g.GmwPowerStoneCard();
            if (vs2.Host != null) vs2.Host.Attachments.Remove(vs2);
            vs2.Host = g.Villain;
            g.Villain.Attachments.Add(vs2);
            g.MainStageIndex = 1;
            g.MainScheme = g.NewCard("16107b");
            g.Threat = 3;
            int threatBefore = g.Threat;
            g.RemoveThreat(g.MainScheme, 2, "테스트");
            Check(g.Threat == threatBefore, "파워 스톤이 로난에게 있으면 2B 위협을 제거할 수 없다", g.Threat.ToString());

            // ══════════════════════════════════════════ 7. 바둔 함선 · 네뷸라 기법
            Section("v2.7 — 바둔 함선 충전 · 네뷸라 기법 (7)");

            g = GmwGame(ui, "drang", "groot");
            Card ship = g.GmwEnvironment("16063");
            g.GmwChargeUp("테스트");
            g.GmwChargeUp("테스트");
            g.GmwChargeUp("테스트");
            Check(ship.Counters == 3, "포격 카운터 3개", ship.Counters.ToString());
            g.Identity.Damage = 0;
            g.GmwChargeUp("테스트");
            Check(ship.Counters == 0, "4개째에 포격 후 카운터 초기화", ship.Counters.ToString());

            g = GmwGame(ui, "nebula", "groot");
            var techs = g.Villain.Attachments.Where(a => GmwIsTechniqueCode(a.Def.Code)).ToList();
            if (techs.Count == 0)
            {
                Card t = g.NewCard("16097");
                t.Zone = Zone.Play;
                t.Host = g.Villain;
                g.Villain.Attachments.Add(t);
                techs.Add(t);
            }
            int before = g.Villain.Attachments.Count(a => GmwIsTechniqueCode(a.Def.Code));
            g.GmwResolveNebulaTechniques(g.Active);
            Check(g.Villain.Attachments.All(a => !GmwIsTechniqueCode(a.Def.Code)), "기법은 활성화 때 특수를 처리하고 버려진다",
                before.ToString());

            // ══════════════════════════════════════════ 8. 컬렉터 (A/B) 뒤집기
            Section("v2.7 — 박물관 탈출 컬렉터 (A→B) (8)");

            g = GmwGame(ui, "collector2", "groot");
            // v3.7 (3-2) — 1B 는 마지막 위협이 사라지면 다음 단계로 진행하므로,
            //  진행이 일어나지 않을 만큼 위협을 두고 뒤집기만 확인한다.
            g.Threat = 5;
            g.Villain.Damage = g.Villain.MaxHp - 1;
            g.DealDamage(g.Villain, 5, false, "테스트");
            Check(g.Villain.Def.Code == "16080b", "격파 대신 뒤집힘 (B1)", g.Villain.Def.Code);
            Check(g.GmwInfiniteVillainHp, "B면은 무한 체력");
            Check(g.Threat == 2, "뒤집힐 때 메인 음모 위협 3 제거", g.Threat.ToString());
            g.DealDamage(g.Villain, 50, false, "테스트");
            Check(g.Villain.Def.Code == "16080b" && !g.GameEnded, "무한 체력은 격파되지 않는다");
            g.EndOfVillainPhase();
            Check(g.Villain.Def.Code == "16080a", "라운드가 끝나면 앞면으로 돌아온다", g.Villain.Def.Code);
            Check(g.Villain.Damage == 0, "앞면으로 돌아올 때 체력 회복", g.Villain.Damage.ToString());

            g = GmwGame(ui, "collector2", "groot");
            g.MainStageIndex = 2;
            g.MainScheme = g.NewCard("16084b");
            g.Threat = 0;
            g.GmwHandleMainSchemeThreshold();
            Check(g.GameEnded && g.PlayerWon, "위대한 탈출 (3B) 위협 0 → 승리", g.EndReason);

            // ══════════════════════════════════════════ 9. 캠페인 — 유닛 · 마켓 · 저장
            Section("v2.7 — 갤럭시 캠페인 유닛·마켓 (9)");

            Check(Progress.GmwMarketCost("16150") == 1 && Progress.GmwMarketCost("16154") == 2 &&
                  Progress.GmwMarketCost("16162") == 4 && Progress.GmwMarketCost("16175") == 7,
                "마켓 카드 유닛 비용 표", $"{Progress.GmwMarketCost("16150")}/{Progress.GmwMarketCost("16154")}/{Progress.GmwMarketCost("16162")}/{Progress.GmwMarketCost("16175")}");
            Check(Progress.GmwMarketPool().Count == 28, "마켓 카드 28장", Progress.GmwMarketPool().Count.ToString());

            Progress p = Progress.CreateNew();
            p.AutoSave = false;
            foreach (string key in new[] { "rhino", "klaw", "ultron", "risky_business", "mutagen_formula", "wrecking_crew",
                                           "crossbones", "absorbing_man", "taskmaster", "zola", "red_skull", "kang", "drang" })
                if (!p.Data.UnlockedScenarios.Contains(key)) p.Data.UnlockedScenarios.Add(key);
            p.UnlockCampaignBundledHeroes();
            ScenarioInfo drang = CardDatabase.Scenario("drang");
            Check(drang.IsCampaign && drang.CampaignKey == "gmw" && drang.CampaignOrder == 1, "드랭은 갤럭시 캠페인 1번");
            Check(CardDatabase.Scenario("ronan").CampaignOrder == 5, "로난은 갤럭시 캠페인 5번");
            Check(p.IsCampaignScenarioOpen("groot", drang), "1번 시나리오는 바로 열린다");
            Check(!p.IsCampaignScenarioOpen("groot", CardDatabase.Scenario("collector1")), "2번은 1번 클리어 전 잠김");

            GmwVictory gv = p.ApplyGmwVictory("groot", drang, 4, new List<int> { 7 }, null, null, 0, "", false, false);
            Check(gv.Applied && gv.Stage == 1, "캠페인 1단계 클리어", gv.Stage.ToString());
            Check(p.FindGmw("groot").Units == 4, "유닛 4 획득", p.FindGmw("groot").Units.ToString());
            Check(p.IsCampaignScenarioOpen("groot", CardDatabase.Scenario("collector1")), "1번 클리어 → 2번 열림");
            Check(p.GmwBuyMarket("groot", "16162"), "유닛 4로 유닛 비용 4 카드 구매");
            Check(p.FindGmw("groot").Units == 0 && p.FindGmw("groot").Market.Contains("16162"), "유닛 차감·마켓 기록");
            Check(!p.GmwBuyMarket("groot", "16152"), "유닛이 없으면 구매 불가");
            Check(!p.GmwBuyMarket("groot", "16150"), "유닛이 없으면 저가 카드도 구매 불가");

            GmwVictory gv2 = p.ApplyGmwVictory("groot", CardDatabase.Scenario("collector1"), 3,
                new List<int> { 6 }, new List<string> { "16007" }, null, 0, "", false, false);
            Check(gv2.Stage == 2 && p.FindGmw("groot").CollectionCards.Contains("16007"),
                "수집품에 남은 플레이어 카드를 기록", string.Join(",", p.FindGmw("groot").CollectionCards));

            // 저장/불러오기 왕복
            string path = Path.Combine(Path.GetTempPath(), "mc_gmw_progress.json");
            p.Data.UnlockedScenarios.Add("collector1");
            ProgressStore.Save(p, path);
            Progress loaded = ProgressStore.Load(path);
            Check(loaded.FindGmw("groot") != null && loaded.FindGmw("groot").Stage == 2,
                "저장/불러오기 — 캠페인 단계", loaded.FindGmw("groot") == null ? "-" : loaded.FindGmw("groot").Stage.ToString());
            Check(loaded.FindGmw("groot").Market.Contains("16162"), "저장/불러오기 — 마켓 카드");
            Check(loaded.FindGmw("groot").CollectionCards.Contains("16007"), "저장/불러오기 — 수집품 기록");
            try { File.Delete(path); } catch { }

            // 되돌리기
            p.RollbackGmw("groot", 2);
            Check(p.FindGmw("groot").Stage == 1, "2번 시나리오부터 되돌리면 1단계", p.FindGmw("groot").Stage.ToString());
            Check(p.FindGmw("groot").Market.Contains("16162"), "되돌려도 1단계 클리어 때 산 마켓 카드는 유지");

            // ══════════════════════════════════════════ 10. 캠페인 조우 카드
            Section("v2.7 — 캠페인 조우 카드 (10)");

            Check(GmwVictoryValueOf("16178a") == 1 && GmwVictoryValueOf("16183") == 2 && GmwVictoryValueOf("16127") == 0,
                "승리 X 값 — 챌린지 1 · 현상금 사냥꾼 2 · 은하계 유물 0");

            g = GmwGame(ui, "drang", "groot");
            Card blitz = g.NewCard("16178a");
            g.PutSideScheme(blitz, "테스트");
            Card blitzInPlay = g.SideSchemes.FirstOrDefault(s => s.Def.Code == "16178a");
            // v3.15.9 — Hinder는 시작 위협에 더한다: 시작 2 + 방해 3×1인 = 5.
            Check(blitzInPlay != null && blitzInPlay.Threat == 5, "바둔의 맹공(표준) — 위협 2 + 방해 3 = 5", blitzInPlay == null ? "-" : blitzInPlay.Threat.ToString());
            if (blitzInPlay != null)
            {
                g.RemoveThreat(blitzInPlay, 10, "테스트");
                Check(g.VictoryDisplay.Any(c => c.Def.Code == "16178a"), "승리 1 부가 음모는 승리 영역으로");
            }

            g = GmwGame(ui, "drang", "groot");
            Card hh = g.NewCard("16183");
            g.PutMinion(hh);
            g.DealDamage(hh, 20, false, "테스트");
            Check(g.VictoryDisplay.Any(c => c.Def.Code == "16183"), "바둔 현상금 사냥꾼 — 승리 2로 승리 영역");

            // ══════════════════════════════════════════ 11b. 캠페인 진행 — 게임에서 승리 → 유닛·마켓
            Section("v2.7 — 캠페인 승리 기록·마켓 구매 (11b)");

            Progress cp = Progress.CreateNew();
            cp.AutoSave = false;
            foreach (string key in new[] { "rhino", "klaw", "ultron", "risky_business", "mutagen_formula", "wrecking_crew",
                                           "crossbones", "absorbing_man", "taskmaster", "zola", "red_skull", "kang", "drang" })
                if (!cp.Data.UnlockedScenarios.Contains(key)) cp.Data.UnlockedScenarios.Add(key);
            cp.UnlockCampaignBundledHeroes();
            // 이전 캠페인에서 산 마켓 카드가 덱에 들어가는지.
            cp.GmwOf("groot").Market.Add("16162");
            var cu = new StubUi();
            cu.Chooser = q => q.Title == "마켓" ? -1 :
                (q.Cancelable ? -1 : (q.Options.Count > 0 ? 0 : -1));
            var cg = new Game(cu, 123123);
            cg.Progress = cp;
            cg.NewGame(new GameSetup("drang", Difficulty.Normal, null, "groot"));
            Check(cg.Deck.Concat(cg.Hand).Any(c => c.Def.Code == "16162"), "캠페인 마켓 카드가 덱에 들어간다");
            Check(cg.SideSchemes.Any(s => s.Def.Code == "16178a"), "캠페인 셋업 — 바둔의 맹공(표준) 공개");
            Check(cg.EncounterDeck.Any(c => c.Def.Code == "16183"), "캠페인 셋업 — 바둔 현상금 사냥꾼을 조우 덱에");
            for (int i = 0; i < 3 && !cg.GameEnded; i++)
            {
                cg.Villain.Damage = cg.Villain.MaxHp;
                cg.DealDamage(cg.Villain, 30, false, "테스트");
            }
            Check(cg.GameEnded && cg.PlayerWon, "드랭 격파 → 승리", cg.EndReason);
            GmwCampaign saved = cp.FindGmw("groot");
            Check(saved != null && saved.Stage == 1, "승리 기록 — 캠페인 1단계", saved == null ? "-" : saved.Stage.ToString());
            Check(saved != null && saved.Units >= 1, "승리 기록 — 유닛 획득", saved == null ? "-" : saved.Units.ToString());
            Check(cp.IsCampaignScenarioOpen("groot", CardDatabase.Scenario("collector1")), "드랭 클리어 → 박물관 잠입 열림");

            // ══════════════════════════════════════════ 12. 2인 스모크 (GMW 5종)
            Section("v2.7 — GMW 2인 스모크 (11)");

            foreach (string key in new[] { "drang", "collector1", "collector2", "nebula", "ronan" })
            {
                bool ok = true;
                string err = "";
                try
                {
                    var su = new StubUi();
                    su.Chooser = q => { for (int i = 0; i < q.Options.Count; i++) if (q.Options[i].Enabled) return i; return q.Options.Count > 0 ? 0 : -1; };
                    var dg = new Game(su, 5150);
                    dg.NewGame(new GameSetup(key, Difficulty.Normal, null, "groot") { PlayerCount = 2, HeroKey2 = "rocket" });
                    for (int r = 0; r < 6 && !dg.GameEnded; r++)
                    {
                        if (dg.Phase != Phase.Player) break;
                        dg.EndPlayerPhase();
                    }
                }
                catch (Exception ex) { ok = false; err = ex.GetType().Name + ": " + ex.Message; }
                Check(ok, "2인 스모크 — " + key, err);
            }
        }

        private static bool GmwIsTechniqueCode(string code)
        {
            return code == "16094" || code == "16095" || code == "16096" || code == "16097" || code == "16098";
        }

        private static int GmwVictoryValueOf(string code) => Game.GmwVictoryValue(code);
    }
}
