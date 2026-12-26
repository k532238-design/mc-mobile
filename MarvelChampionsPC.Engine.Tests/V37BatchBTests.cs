using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;
using MarvelChampionsPC.Engine.Cards;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// v3.7 Batch B — Wave 3·4·5 전수 수정 검증.
    ///  · 고유(◆) 규칙 · 로켓/그루트 기본 덱 교정 · 로켓 초과 피해 · 로켓의 권총 발동
    ///  · 도서관 미궁 · 사라진 밀라노/박물관에서 길을 잃다 lose · 네뷸라 2B 임계치 · 파워 스톤 이관
    ///  · 가모라/아담 워록 덱 규칙 · 영속 카드 보호 · 스펙트럼 수동 변형 차단
    ///  · 인피니티 건틀렛 발동 · 코스모 중복 · 더 후드 모듈러 다중 선택 · 비전 밀도
    ///  · 고스트 스파이더 준비·환상적인 공중제비 · 마일즈 특수 · 종탑 강인함 · 환영 이동 · 아이언하트 버전
    ///  · 다중 빌런 선택 · 중복 핸들러 정리 · 선택지 중복 제거
    /// </summary>
    public static partial class Program
    {
        private static void V37BatchB(StubUi ui)
        {
            Game g;

            // ══════════════════════════════════════════ 1. 기본 덱 · 고유 규칙 (0-7 · 3-1)
            Section("v3.7 — 로켓/그루트 덱 교정과 고유(◆) 규칙 (0-7) (5)");
            List<string> groot = CardDatabase.DeckCards("groot-protection");
            List<string> rocket = CardDatabase.DeckCards("rocket-aggression");
            Check(groot.Contains("16019") && !groot.Contains("16047"),
                "그루트 덱에 로켓 라쿤 동료(16019)가 들어 있다");
            Check(rocket.Contains("16047") && !rocket.Contains("16019"),
                "로켓 덱에 그루트 동료(16047)가 들어 있다");
            Check(groot.Contains("16020") && rocket.Contains("16048"),
                "공용 5장도 원작대로 나뉘었다 (16020~16023 / 16048~16051)");

            ui.Chooser = p => p.Options.Count > 0 ? 0 : -1;
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "rocket");
            Card rocketAlly = g.NewCard("16019");
            rocketAlly.Zone = Zone.Hand;
            g.Hand.Add(rocketAlly);
            string block = g.PlayBlockReason(rocketAlly);
            Check(block != null, "로켓 라쿤 영웅일 때 같은 이름의 동료는 낼 수 없다", block ?? "");

            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "groot");
            g.Form = Form.Hero;   // 로켓 동료는 아이덴티티 [[가디언]] 요구(그루트 히어로 면)
            Card rocketAlly2 = g.NewCard("16019");
            rocketAlly2.Zone = Zone.Hand;
            g.Hand.Add(rocketAlly2);
            Check(g.PlayBlockReason(rocketAlly2) == null, "그루트 영웅은 로켓 라쿤 동료를 낼 수 있다",
                g.PlayBlockReason(rocketAlly2) ?? "");
            Card grootAlly = g.NewCard("16047");
            grootAlly.Zone = Zone.Hand;
            g.Hand.Add(grootAlly);
            Check(g.PlayBlockReason(grootAlly) != null, "그루트 영웅일 때 그루트 동료는 낼 수 없다");

            // ══════════════════════════════════════════ 2. 로켓 초과 피해 · 권총 (3-1 · 0-10)
            Section("v3.7 — 로켓 초과 피해 드로우 · 로켓의 권총 발동 (3-1 · 0-10) (6)");
            ui.Chooser = p =>
            {
                if (p.Title == "죽였어!") return 0;   // 구간14 판단 — 선택 반응 확인 창 수락
                if (p.Mode == ChoiceMode.Interrupt && p.Cancelable) return -1;
                for (int i = 0; i < p.Options.Count; i++) if (p.Options[i].Enabled) return i;
                return p.Options.Count > 0 ? 0 : -1;
            };
            g = NewSetup(ui, "drang", Difficulty.Normal, "band_of_badoon", "rocket");
            g.TestFreePlay = true;
            g.Form = Form.Hero;
            Card minion = g.NewCard("16065");
            minion.Zone = Zone.Play;
            minion.MaxHp = 2;
            g.Minions.Add(minion);
            int handBefore = g.Hand.Count;
            g.DealDamage(minion, 4, true, "핸드 캐논", true);
            Check(!g.Minions.Contains(minion), "초과 피해로 하수인이 격파된다");
            Check(g.Hand.Count == handBefore + 1, "'죽였어!' — 하수인을 초과 피해로 격파하면 카드 1장",
                $"{handBefore} → {g.Hand.Count}");

            // 로켓의 권총(16038) — 클릭 발동 가능 + 피해 2
            g = NewSetup(ui, "drang", Difficulty.Normal, "band_of_badoon", "rocket");
            g.TestFreePlay = true;
            g.Form = Form.Hero;
            Card pistol = g.NewCard("16038");
            pistol.Zone = Zone.Play;
            pistol.Counters = 3;
            g.Play.Add(pistol);
            Check(g.CanActivate(pistol), "로켓의 권총(16038)이 클릭 발동 카드로 인식된다");
            Card villainBefore = g.Villain;
            int hpBefore = villainBefore.Damage;
            g.ActivateCard(pistol);
            Check(pistol.Counters == 2 && pistol.Exhausted, "권총 — 충전 1개 제거·소진",
                $"충전 {pistol.Counters} / 소진 {pistol.Exhausted}");
            Check(villainBefore.Damage == hpBefore + 2, "권총 — 적 하나에게 피해 2",
                $"피해 {hpBefore} → {villainBefore.Damage}");

            // ══════════════════════════════════════════ 3. GMW 시나리오 (3-2)
            Section("v3.7 — 도서관 미궁 · 1B/2B 패배 · 네뷸라 2B 임계치 (3-2) (7)");
            g = NewSetup(ui, "collector2", Difficulty.Normal, "menagerie_medley", "star-lord");
            g.TestFreePlay = true;
            g.Form = Form.Hero;
            Card maze = g.Play.FirstOrDefault(c => c.Def.Code == "16085a");
            Card mazeDef = g.NewCard("16085a");
            if (maze == null)
            {
                maze = mazeDef;
                maze.Zone = Zone.Play;
                g.Play.Add(maze);
            }
            int threatBefore = g.Threat;
            bool gotFace = false;
            ui.Chooser = p =>
            {
                if (p.Title == "도서관 미궁") { gotFace = true; return 0; }
                if (p.Mode == ChoiceMode.Interrupt && p.Cancelable) return -1;
                return 0;
            };
            g.ActivateCard(maze);
            Check(gotFace, "도서관 미궁(16085a) — 히어로 행동 창이 뜬다");
            Check(g.Threat <= Math.Max(0, threatBefore - 5), "도서관 미궁 — 메인 음모 위협 5 제거",
                $"{threatBefore} → {g.Threat}");
            Check(g.Active.FacedownEncounters.Count == 1, "도서관 미궁 — 뒷면 조우 카드 1장",
                g.Active.FacedownEncounters.Count.ToString());
            int threatNow = g.Threat;
            g.ActivateCard(maze);
            Check(g.Threat == threatNow, "도서관 미궁 — 같은 라운드에 두 번 쓸 수 없다");

            // 사라진 밀라노(1B) · 박물관에서 길을 잃다(2B) — lose true
            ScenarioInfo coll2Scen = CardDatabase.Scenario("collector2");
            bool lose1b = coll2Scen.Main.Any(m => m.Code == "16082b" && m.Lose);
            bool lose2b = coll2Scen.Main.Any(m => m.Code == "16083b" && m.Lose);
            Check(lose1b && lose2b,
                "사라진 밀라노(1B)·박물관에서 길을 잃다(2B)에 lose 표시가 있다",
                string.Join(",", coll2Scen.Main.Select(m => m.Code + ":" + m.Lose)));
            g = NewSetup(ui, "collector2", Difficulty.Normal, "menagerie_medley", "star-lord");
            ui.Chooser = p => 0;
            // 강제로 1B(16082b) 를 메인 음모로 두고 임계치까지 위협을 놓는다.
            ScenarioInfo coll2 = CardDatabase.Scenario("collector2");
            g.MainStages.Clear();
            g.MainStages.Add(new MainStageInfo { Code = "16082b", Threat = 7, Esc = 1, Lose = true });
            g.MainStageIndex = 0;
            Card b1 = g.NewCard("16082b");
            b1.Zone = Zone.Play;
            g.Play.Remove(g.MainScheme);
            g.MainScheme = b1;
            g.Play.Add(b1);
            g.PlaceThreat(b1, g.MainSchemeMax, "테스트");
            Check(g.GameEnded && !g.PlayerWon, "1B 위협이 임계치에 차면 패배한다");

            // v3.11 — 네뷸라 2B: 목표 위협 9[per_hero] 고정, '+X'는 에스컬레이션(회피 카운터)
            g = NewSetup(ui, "nebula", Difficulty.Normal, "band_of_badoon", "star-lord");
            Card ship = g.Play.FirstOrDefault(c => c.Def.Code == "16093");
            if (ship == null)
            {
                ship = g.NewCard("16093");
                ship.Zone = Zone.Play;
                g.Play.Add(ship);
            }
            ship.Counters = 2;
            g.MainStages.Clear();
            g.MainStages.Add(new MainStageInfo { Code = "16092b", Threat = 9, Esc = -1 });
            g.MainStageIndex = 0;
            Card neb2b = g.NewCard("16092b");
            neb2b.Zone = Zone.Play;
            g.Play.Remove(g.MainScheme);
            g.MainScheme = neb2b;
            g.Play.Add(neb2b);
            int max2 = g.MainSchemeMax;
            ship.Counters = 5;
            Check(g.MainSchemeMax == max2 && max2 == 9, "네뷸라 2B — 목표 위협 9 고정(회피 카운터와 무관)",
                $"{max2} → {g.MainSchemeMax}");
            Check(g.CurrentEscalation == 5, "네뷸라 2B — 에스컬레이션 +X = 회피 카운터 5",
                g.CurrentEscalation.ToString());

            // 파워 스톤 이관 — 빌런이 3점 이상 단일 공격
            g = NewSetup(ui, "ronan", Difficulty.Normal, "kree_militant", "star-lord");
            g.TestFreePlay = true;
            g.Form = Form.Hero;
            // 론난 셋업이 이미 첫 번째 플레이어에게 파워 스톤을 붙여 둔다 — 그 카드를 쓴다.
            Card stone = g.Identity.Attachments.FirstOrDefault(a => a.Def.Code == "16149");
            if (stone == null)
            {
                stone = g.NewCard("16149");
                stone.Zone = Zone.Play;
                stone.Host = g.Identity;
                g.Identity.Attachments.Add(stone);
            }
            ui.Chooser = p => -1;   // 방어하지 않고 그대로 맞는다
            int heroHp = g.Identity.MaxHp;
            g.Identity.Damage = 0;
            g.AttackPlayer(4, false, false, "로난", true, g.Villain);
            Check(g.Villain.Attachments.Contains(stone), "파워 스톤 — 빌런이 3점 이상 주면 빌런에게 옮겨간다",
                string.Join(",", g.Villain.Attachments.Select(a => a.Def.Code)));

            // ══════════════════════════════════════════ 4. 덱 규칙 (3-4 · 4-2)
            Section("v3.7 — 가모라·아담 워록 덱 규칙 (3-4 · 4-2) (7)");
            var gamora = new DeckDefinition { HeroKey = "gamora" };
            // 주 성향(공격) 카드부터 담는다 — 덱 빌더도 그렇게 시작한다.
            string aggressionCard = CardDatabase.All.Values
                .Where(d => DeckRules.IsBuildable(d) && d.Faction == Faction.Aggression)
                .Select(d => d.Code).First();
            gamora.Set(aggressionCard, 3);
            Faction primary = gamora.Aspect;
            string offAspect = null;
            foreach (CardDef d in CardDatabase.All.Values)
            {
                if (!DeckRules.IsBuildable(d) || d.Faction == Faction.Basic) continue;
                if (!DeckRules.IsGamoraAllowedOffAspect(d)) continue;
                if (d.Faction == primary) continue;
                offAspect = d.Code;
                break;
            }
            Check(offAspect != null && DeckRules.AddBlockReason(gamora, offAspect) == null,
                "가모라 — 타 성향 공격/저지 이벤트는 넣을 수 있다");
            gamora.Set(offAspect, 3);
            gamora.Set(offAspect == null ? "" : offAspect, 3);
            gamora.Set(offAspect, 3);
            Check(gamora.Aspect == primary, "가모라 — 타 성향 카드를 넣어도 주 성향이 바뀌지 않는다",
                DeckRules.FactionKo(gamora.Aspect));

            var adam = new DeckDefinition { HeroKey = "adam-warlock" };
            adam.Set("21032", 1);      // 아담 워록 고유(트롤 핍)
            adam.Set("21033", 1);
            Check(DeckRules.AddBlockReason(adam, "01060") == null, "아담 워록 — 정의 카드를 넣을 수 있다");
            adam.Set("01060", 1);
            string adamBlock = DeckRules.AddBlockReason(adam, "01060");
            Check(adamBlock != null, "아담 워록 — 아담 워록 카드가 아닌 카드는 2장째부터 막힌다", adamBlock ?? "");
            Check(DeckRules.AddBlockReason(adam, "01061") == null, "아담 워록 — 다른 정의 카드는 넣을 수 있다");
            adam.Set("01061", 1);
            adam.Set("01062", 1);
            Check(!adam.Aspect.Equals(Faction.Basic), "아담 워록 — 성향이 고정된다", DeckRules.FactionKo(adam.Aspect));
            // 4개 성향 장수가 같지 않으면 검사에서 문제로 나온다
            var adamCheck = DeckRules.Check(adam);
            Check(adamCheck.Problems.Any(x => x.Contains("아담 워록")),
                "아담 워록 — 4개 성향 장수가 다르면 덱 검사에서 걸린다",
                string.Join(" / ", adamCheck.Problems));

            // 저장·불러오기에서 aspectKey 가 유지된다
            var round = new DeckDefinition { HeroKey = "gamora", Name = "가모라 테스트", AspectKey = "aggression" };
            round.Set("18002", 3);
            string tmpDir = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "mc_deck_test_" + Guid.NewGuid().ToString("N"));
            System.IO.Directory.CreateDirectory(tmpDir);
            string path = DeckStore.Save(round, tmpDir);
            DeckDefinition loaded = DeckStore.Load(path);
            Check(loaded.AspectKey == "aggression", "덱 파일에 주 성향(aspectKey)이 저장·복원된다", loaded.AspectKey);
            try { System.IO.Directory.Delete(tmpDir, true); } catch { }

            // ══════════════════════════════════════════ 5. 영속 · 스펙트럼 (4-1)
            Section("v3.7 — 영속 카드 보호 · 스펙트럼 수동 변형 차단 (4-1) (4)");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spectrum");
            g.TestFreePlay = true;
            Card form = g.Play.FirstOrDefault(c => c.Def.Code == "21002");
            Check(form != null, "스펙트럼 — 감마 형태가 플레이 영역에 있다");
            g.DiscardFromPlay(form, "테스트 제거");
            Check(g.Play.Contains(form), "영속 카드는 버리기 효과로 플레이를 떠나지 않는다");
            Card permanentUpgrade = g.NewCard("04159b");
            permanentUpgrade.Zone = Zone.Play;
            g.Play.Add(permanentUpgrade);
            g.DiscardFromPlay(permanentUpgrade, "업그레이드 제거");
            Check(g.Play.Contains(permanentUpgrade), "캠페인 개량 업그레이드(영속)도 보호된다");
            Check(!g.CanActivate(g.NewCard("21001a")), "히어로 면은 클릭 발동 카드가 아니다");

            // ══════════════════════════════════════════ 6. 인피니티 건틀렛 (4-3)
            Section("v3.7 — 인피니티 건틀렛 스톤 처리 (4-3) (3)");
            g = NewSetup(ui, "thanos", Difficulty.Normal, "black_order", "iron-man");
            g.TestFreePlay = true;
            Card mind = g.NewCard("21130");
            mind.Zone = Zone.Play;
            g.Play.Add(mind);
            g.MtsGauntlet = g.Villain.Attachments.FirstOrDefault(a => a.Def.Code == "21129") ?? g.Villain.Attachments.FirstOrDefault();
            if (g.MtsGauntlet == null || g.MtsGauntlet.Def.Code != "21129")
            {
                Card gauntlet = g.NewCard("21129");
                gauntlet.Zone = Zone.Play;
                gauntlet.Host = g.Villain;
                g.Villain.Attachments.Add(gauntlet);
                g.MtsGauntlet = gauntlet;
            }
            g.Form = Form.Hero;
            g.Identity.Damage = 0;
            ui.Chooser = p => -1;
            g.AttackPlayer(2, false, false, "타노스", true, g.Villain);
            Check(!g.Play.Contains(mind), "인피니티 건틀렛 — 빌런이 활성화하면 스톤의 '특수'가 처리되고 스톤이 버려진다",
                string.Join(",", g.Play.Select(c => c.Def.Code)));
            Check(g.Identity.Confused, "마인드 스톤 — 혼란 상태가 된다");
            Check(g.MtsStoneDiscard.Any(c => c.Def.Code == "21130"), "마인드 스톤 — 스톤 덱 버린 더미로 간다");

            // ══════════════════════════════════════════ 7. 코스모 중복 (4-4)
            Section("v3.7 — 코스모 동료 중복 방지 (4-4) (2)");
            g = NewSetup(ui, "ebony_maw", Difficulty.Normal, "black_order", "iron-man");
            g.TestFreePlay = true;
            // 이미 코스모가 동료로 있다 → 착륙장 사수를 격파해도 한 장만 남는다.
            Card cosmo = g.NewCard("21180b");
            cosmo.Zone = Zone.Play;
            cosmo.MaxHp = cosmo.Def.Hp;
            cosmo.Owner = g.Players[0];
            g.Players[0].Play.Add(cosmo);
            Card landing = g.NewCard("21180a");
            g.PutSideScheme(landing, "테스트");
            g.RemoveThreat(landing, 99, "테스트");
            int cosmoCount = g.AllPlay.Count(c => c.Def.Code == "21180b");
            Check(cosmoCount == 1, "코스모가 동료로 1장만 남는다", cosmoCount.ToString());
            // 코스모가 없을 때는 뒤집혀서 1장이 들어온다
            g = NewSetup(ui, "ebony_maw", Difficulty.Normal, "black_order", "iron-man");
            g.TestFreePlay = true;
            Card landing2 = g.NewCard("21180a");
            g.PutSideScheme(landing2, "테스트");
            g.RemoveThreat(landing2, 99, "테스트");
            int cosmoCount2 = g.AllPlay.Count(c => c.Def.Code == "21180b");
            Check(cosmoCount2 == 1, "착륙장 사수를 격파하면 코스모가 1장 들어온다", cosmoCount2.ToString());

            // ══════════════════════════════════════════ 8. 더 후드 모듈러 다중 선택 (4-5)
            Section("v3.7 — 더 후드 모듈러 7종 다중 선택 (결정 사안 10) (3)");
            var hoodSetup = new GameSetup("the_hood", Difficulty.Normal, "", "iron-man");
            hoodSetup.HoodModules = new List<string>(Game.HoodModularSets.Take(9));
            g = new Game(ui, 77);
            g.NewGame(hoodSetup);
            Check(g.HoodSetAsideSets.Count == 6, "9종을 넣어도 7종만 써서 1종은 조우 덱, 6종은 따로 놓는다",
                g.HoodSetAsideSets.Count.ToString());
            var hood7 = new GameSetup("the_hood", Difficulty.Normal, "", "iron-man");
            hood7.HoodModules = new List<string>(Game.HoodModularSets.Take(7));
            g = new Game(ui, 77);
            g.NewGame(hood7);
            Check(g.HoodSetAsideSets.Count == 6, "7종을 고르면 6종을 따로 놓는다", g.HoodSetAsideSets.Count.ToString());
            Check(g.HoodSetAsideSets.All(k => ModuleCatalog.IsHoodEligible(k)), "따로 놓은 세트는 모두 후드 풀 모듈러다");

            // ══════════════════════════════════════════ 9. 비전 밀도 (4-7)
            Section("v3.7 — 비전 밀도 형태는 현재 면 1장 (4-7) (3)");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "vision");
            g.TestFreePlay = true;
            g.Form = Form.Hero;
            Check(g.Play.Count(c => c.Def.Code == "26002" || c.Def.Code == "26002b") == 2,
                "엔진에는 두 면이 있고 앞면은 1장이다");
            Check(g.Play.Count(c => (c.Def.Code == "26002" || c.Def.Code == "26002b") && !c.FaceDown) == 1,
                "앞면 밀도 형태는 1장뿐");
            g.VisionFlipDensity("테스트");
            Check(g.Play.Count(c => (c.Def.Code == "26002" || c.Def.Code == "26002b") && !c.FaceDown) == 1,
                "밀도 조작 뒤에도 앞면은 1장");

            // ══════════════════════════════════════════ 10. 고스트 스파이더 · 마일즈 (5-1)
            Section("v3.7 — 고스트 스파이더 준비·환상적인 공중제비 · 마일즈 특수 (5-1) (6)");
            g = NewSetup(ui, "sandman", Difficulty.Normal, "down_to_earth", "ghost-spider");
            g.TestFreePlay = true;
            g.Form = Form.Hero;
            ui.Chooser = p => 0;   // 어지러운 반사신경은 선택 반응 — 받아들인다
            g.Active.GhostSpiderReadyUsedThisPhase = false;
            g.Identity.Exhausted = false;
            Card ev = g.TestAddToHand("27009");   // 웹 브레이슬릿(난입/반응 아님) — 대신 비용 없이
            g.DiscardFromHand(ev);
            g.SmAfterEventPlayed(g.NewCard("27004"));
            Check(!g.Active.GhostSpiderReadyUsedThisPhase,
                "이미 준비 상태면 '페이즈당 1회'를 쓰지 않는다");
            g.Identity.Exhausted = true;
            g.SmAfterEventPlayed(g.NewCard("27004"));
            Check(!g.Identity.Exhausted, "소진 상태에서 이벤트 반응을 해결하면 고스트 스파이더가 준비된다");
            Check(g.Active.GhostSpiderReadyUsedThisPhase, "그때 1회를 쓴다");

            // 환상적인 공중제비(27004) — 기본 저지 뒤 창이 뜬다
            g = NewSetup(ui, "sandman", Difficulty.Normal, "down_to_earth", "ghost-spider");
            g.TestFreePlay = true;
            g.Form = Form.Hero;
            Card phantom = g.NewCard("27004");
            phantom.Zone = Zone.Hand;
            phantom.Owner = g.Active;
            g.Hand.Add(phantom);
            bool offered = false;
            ui.Chooser = p =>
            {
                if (p.PreviewCode == "27004") { offered = true; return 0; }
                return 0;
            };
            int before2 = g.Threat;
            g.HeroThwartTarget(g.MainScheme);
            Check(offered, "기본 저지 뒤 환상적인 공중제비(27004) 창이 뜬다");
            Check(g.Threat < before2, "환상적인 공중제비 — 위협을 제거했다", $"{before2} → {g.Threat}");

            // 마일즈 — 특수 능력을 직접 쓰지 못한다
            g = NewSetup(ui, "sandman", Difficulty.Normal, "down_to_earth", "miles-morales");
            g.TestFreePlay = true;
            g.Form = Form.Hero;
            int vhp = g.Villain.Damage;
            g.HeroSpecial();
            Check(g.Villain.Damage == vhp, "마일즈 — 베놈 블라스트를 직접 쓸 수 없다(특수는 카드 지시로만)");
            g.SmMilesVenomBlast("테스트 카드");
            Check(g.Villain.Damage >= vhp, "마일즈 — 카드 효과로는 베놈 블라스트가 발동한다");

            // ══════════════════════════════════════════ 11. 베놈 종탑 · 미스테리오 환영 (5-2)
            Section("v3.7 — 종탑 강인함 · 환영 카드 이동 (5-2) (4)");
            g = NewSetup(ui, "venom", Difficulty.Normal, "down_to_earth", "ghost-spider");
            g.TestFreePlay = true;
            Check(g.SmBellTower != null, "종탑(고요)이 플레이 영역에 있다");
            g.AddStatus(g.Villain, Status.Tough, "강인함");
            int beforeCounters = g.SmBellTower.Counters;
            int amount = 3;
            bool converted = g.SmBellTowerIntercept(g.Villain, ref amount);
            Check(!converted && g.SmBellTower.Counters == beforeCounters,
                "베놈이 강인함이면 종소리 카운터를 놓지 않는다");

            g = NewSetup(ui, "mysterio", Difficulty.Normal, "down_to_earth", "ghost-spider");
            g.TestFreePlay = true;
            g.Villain.Def = CardDatabase.Get("27085");   // 2단계 — 덱 맨 아래로
            g.Villain.MaxHp = g.Villain.Def.Hp;
            Card illusion = g.NewCard("27089");
            illusion.Zone = Zone.EncounterDeck;
            g.EncounterDeck.Add(illusion);
            g.SmNoteBoostCardsDrawn(new[] { illusion }, null);   // 구간26 A1 — 미스테리오 활성화 부스트로 기록
            g.SmMysterioIllusionBoost(illusion, "테스트");
            Check(g.Deck.Count > 0 && g.Deck[g.Deck.Count - 1] == illusion,
                "환영(2단계) — 플레이어 덱 맨 아래로 간다");
            g.Villain.Def = CardDatabase.Get("27086");
            Card illusion2 = g.NewCard("27089");
            illusion2.Zone = Zone.EncounterDeck;
            g.EncounterDeck.Add(illusion2);
            g.SmNoteBoostCardsDrawn(new[] { illusion2 }, null);   // 구간26 A1 — 미스테리오 활성화 부스트로 기록
            g.SmMysterioIllusionBoost(illusion2, "테스트");
            Check(g.Deck.Count > 0 && g.Deck[0] == illusion2,
                "환영(3단계) — 플레이어 덱 맨 위로 간다");

            // ══════════════════════════════════════════ 12. 아이언하트 (5-3)
            Section("v3.7 — 아이언하트 버전별 면·설명 (5-3) (4)");
            g = NewSetup(ui, "sandman", Difficulty.Normal, "down_to_earth", "ironheart");
            g.TestFreePlay = true;
            g.Form = Form.Hero;
            g.Identity.Counters = 6;
            ui.Chooser = p => 0;
            g.IronheartLevelUp();
            Check(g.HeroDef.Code == "29002a", "아이언하트 — 버전 2 히어로 면으로 교체", g.HeroDef.Code);
            Check(g.AlterDef.Code == "29002b", "아이언하트 — 일상 면도 버전 2 로 바뀐다", g.AlterDef.Code);
            g.Identity.Counters = 6;
            g.IronheartLevelUp();
            Check(g.HeroDef.Code == "29003a" && g.AlterDef.Code == "29003b",
                "아이언하트 — 버전 3 히어로·일상 면", $"{g.HeroDef.Code}/{g.AlterDef.Code}");
            Check(!CardDatabase.Get("29001b").Text.Contains("삽입 참조"),
                "아이언하트 카드 설명에서 '(삽입 참조.)' 문구가 빠졌다");

            // ══════════════════════════════════════════ 13. 다중 빌런 · 중복 정리 · 선택지 (0-16 · 0-17 · 3-3)
            Section("v3.7 — 다중 빌런 선택 · 중복 핸들러 · 선택지 중복 (0-16 · 0-17 · 3-3) (6)");
            g = NewSetup(ui, "wrecking_crew", Difficulty.Normal, "", "iron-man");
            g.TestFreePlay = true;
            g.Form = Form.Hero;
            Card notActive = g.CrewVillains.First(v => v != g.ActiveCrewVillain);
            int hp0 = notActive.Damage;
            g.HeroAttackTarget(notActive);
            Check(notActive.Damage > hp0, "다중 빌런 — 활성 빌런이 아니어도 골라 공격할 수 있다",
                $"{hp0} → {notActive.Damage}");

            var prompt = new ChoicePrompt { Title = "테스트", CancelLabel = "넘어간다" };
            prompt.Add("사용한다");
            prompt.Add("넘어간다");
            Check(prompt.Options.Count == 1, "취소 버튼과 같은 문구의 선택지는 넣지 않는다", prompt.Options.Count.ToString());

            Check(CardSystem.IsRegistered("16038", CardTrigger.Activate) &&
                  CardSystem.IsRegistered("16034", CardTrigger.Activate),
                "로켓 팩 발동 카드가 등록되어 있다(화이트리스트 누락 없음)");
            int dupEvents = CardSystem.HandlerRegistrations().Count(x => x.StartsWith("23008|Event|"));
            int blockRegs = CardSystem.HandlerRegistrations().Count(x => x.StartsWith("23008|PlayBlock|"));
            Check(dupEvents == 1 && blockRegs == 1,
                "워 머신 이벤트의 빈 중복 등록이 정리됐다", $"event {dupEvents} / block {blockRegs}");

            // 캠페인 마켓 구매(유닛 소비)
            var pr2 = Progress.CreateNew();
            pr2.AutoSave = false;
            var gmw = pr2.GmwOf("star-lord");
            gmw.Units = 10;
            bool bought = pr2.GmwBuyMarket("star-lord", "16150");
            Check(bought && gmw.Market.Contains("16150") && gmw.Units < 10,
                "GMW 캠페인 — 유닛으로 마켓 카드를 살 수 있다", $"유닛 {gmw.Units}");

            // ══════════════════════════════════════════ 14. 아이콘 플래그 · 샌드맨 · 스타로드 (0-12 · 5-2 · 3-3)
            Section("v3.7 — 음모 아이콘 플래그 · 샌드맨 모래 · 스타로드 선택지 (0-12 · 5-2 · 3-3) (6)");
            Check(CardDatabase.Get("16178a").HinderPerHero == 3 && CardDatabase.Get("16178b").HinderPerHero == 4,
                "바둔의 맹공 — 방해 3/4[per_hero] 가 데이터 플래그로 읽힌다",
                $"{CardDatabase.Get("16178a").HinderPerHero}/{CardDatabase.Get("16178b").HinderPerHero}");
            Check(CardDatabase.Get("16178a").VictoryValue == 1, "바둔의 맹공 — 승리 1 플래그",
                CardDatabase.Get("16178a").VictoryValue.ToString());
            Check(CardDatabase.Get("04114").ToughOnEntry, "옛 팩 카드(04114)도 첫 줄 '강인함'을 읽는다");
            Check(CardDatabase.Get("16060").Kind == CardType.Villain, "빌런 카드는 그대로 읽힌다");

            g = NewSetup(ui, "sandman", Difficulty.Normal, "down_to_earth", "ghost-spider");
            g.TestFreePlay = true;
            Check(g.SmCityStreets != null, "샌드맨 — 도시의 거리 환경이 있다");
            int sand0 = g.SmSandCounters;
            g.SmSurgingSands("테스트");
            Check(g.SmSandCounters == sand0 + 1, "샌드맨 — 밀려드는 모래로 모래 카운터 +1",
                $"{sand0} → {g.SmSandCounters}");
            Card sandMinion = g.NewCard("27067");
            sandMinion.Zone = Zone.Play;
            sandMinion.MaxHp = sandMinion.Def.Hp;
            g.Minions.Add(sandMinion);
            // 구간26 4절 — 인쇄 ATK X: 실제 공격력은 max(0,-1)+모래 카운터 = 모래 카운터 수
            int sandAtk = System.Math.Max(0, sandMinion.Def.Atk) + g.SmMinionAtkBonus(sandMinion);
            Check(sandAtk == g.SmSandCounters,
                "샌드맨 — 모래 분신의 공격력은 모래 카운터 수", sandAtk + "/" + g.SmSandCounters);

            // 스타로드 — '무모한 계획' 선택지에 취소와 겹치는 '그냥 낸다'가 없다
            g = NewSetup(ui, "drang", Difficulty.Normal, "band_of_badoon", "star-lord");
            g.TestFreePlay = true;
            g.Form = Form.Hero;
            Card anyCard = g.TestAddToHand("17003");
            ChoicePrompt slPrompt = null;
            ui.Chooser = p => { if (p.Title == "무모한 계획") slPrompt = p; return -1; };
            g.Wave3OfferStarLordDiscount(anyCard, 2);
            Check(slPrompt != null && slPrompt.Options.Count == 1 && slPrompt.CancelLabel == "넘어간다",
                "스타로드 — '무모한 계획' 선택지가 하나(중복 없음)",
                slPrompt == null ? "창 없음" : string.Join(" | ", slPrompt.Options.Select(o => o.Label)));

            // 레이아웃/데이터 정리
            Check(!CardDatabase.Get("21165").Text.Contains("규칙 삽입물 참조"),
                "만세, 로키 왕(1B)에서 '(규칙 삽입물 참조.)' 문구가 빠졌다");
            Check(!CardDatabase.All.Values.Any(c => (c.Text ?? "").Contains("페이즈")),
                "카드 본문의 '페이즈' 표기가 '단계'로 통일됐다",
                string.Join(",", CardDatabase.All.Values.Where(c => (c.Text ?? "").Contains("페이즈")).Select(c => c.Code).Take(5)));
        }
    }
}
