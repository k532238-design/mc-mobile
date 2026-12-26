using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// 시나리오 구성 전수조사 구간4 (2026-12-26) — 네뷸라·고발자 로난·
    /// 에보니 모·타워 디펜스·타노스와 모듈러 37~47(개인적인 악몽~긴급 상황).
    /// 확정 오류 수정분: MTS 체력 이월 #1 제외, 전문가 에보니 모/타노스
    /// 시작 단계 '공개될 때' 누락·순서, GMW 익스퍼트 캠페인 셋업 지시
    /// (네뷸라 테크닉·로난 위협)가 승리 때 실행되던 것, 함선 지휘 모듈러의
    /// 밀라노 누락(GMW 밖), 로난 탐색 부가 음모 중복 생성.
    /// </summary>
    public static partial class Program
    {
        private static void ScenarioAudit4_20261226(StubUi ui)
        {
            Section("시나리오 구성 전수조사 구간4 — 네뷸라~타노스·모듈러 37~47");
            ui.Chooser = p => p.Cancelable ? -1 : 0;

            // ── 구성 장수 (1A Contents·룰북 세트 대조)
            var scenTotals = new Dictionary<string, int>
            {
                { "nebula", 16 }, { "ronan", 14 }, { "ebony_maw", 17 },
                { "tower_defense", 19 }, { "thanos", 14 },
            };
            foreach (var kv in scenTotals)
                Check(CardDatabase.Scenario(kv.Key).Encounter.Count == kv.Value,
                    $"구간4 {kv.Key} 조우 세트 {kv.Value}장",
                    CardDatabase.Scenario(kv.Key).Encounter.Count.ToString());
            var modTotals = new Dictionary<string, int>
            {
                { "personal_nightmare", 7 }, { "power_drain", 5 },
                { "ransacked_armory", 7 }, { "running_interference", 5 },
                { "sentinels", 7 }, { "ship_command", 6 },
                { "sinister_assault", 6 }, { "sinister_syndicate", 7 },
                { "space_pirates", 8 }, { "standard_ii", 10 },
                { "state_of_emergency", 6 },
            };
            foreach (var kv in modTotals)
                Check(CardDatabase.Module(kv.Key).Cards.Count == kv.Value,
                    $"구간4 모듈러 {kv.Key} {kv.Value}장",
                    CardDatabase.Module(kv.Key).Cards.Count.ToString());

            // ── 빌런 단계·메인 음모·고정 모듈러 (1A Contents 대조)
            Check(CardDatabase.Scenario("nebula").Normal.SequenceEqual(new[] { "16088", "16089" }) &&
                  CardDatabase.Scenario("nebula").Expert.SequenceEqual(new[] { "16089", "16090" }) &&
                  CardDatabase.Scenario("nebula").FixedModules.SequenceEqual(
                      new[] { "ship_command", "space_pirates" }) &&
                  CardDatabase.Scenario("nebula").Main.Select(m => m.Threat).SequenceEqual(new[] { 6, 9 }),
                "네뷸라 빌런 I·II / 전문가 II·III, 고정 함선 지휘·우주 해적, 메인 목표 6/9");
            Check(CardDatabase.Scenario("ronan").Normal.SequenceEqual(new[] { "16103", "16104" }) &&
                  CardDatabase.Scenario("ronan").Expert.SequenceEqual(new[] { "16104", "16105" }) &&
                  CardDatabase.Scenario("ronan").FixedModules.SequenceEqual(
                      new[] { "ship_command", "kree_militant" }) &&
                  CardDatabase.Scenario("ronan").Main.Select(m => m.Threat).SequenceEqual(new[] { 7, 10 }),
                "로난 빌런 I·II / 전문가 II·III, 고정 함선 지휘·크리 무장대, 메인 목표 7/10");
            Check(CardDatabase.Scenario("ebony_maw").Normal.SequenceEqual(new[] { "21071", "21072" }) &&
                  CardDatabase.Scenario("ebony_maw").Expert.SequenceEqual(new[] { "21072", "21073" }) &&
                  CardDatabase.Scenario("ebony_maw").FixedModules.SequenceEqual(
                      new[] { "black_order", "armies_of_titan" }) &&
                  CardDatabase.Scenario("ebony_maw").Main.Select(m => m.Threat).SequenceEqual(new[] { 6, 9 }),
                "에보니 모 빌런 I·II / 전문가 II·III, 고정 블랙 오더·타이탄의 군대, 메인 목표 6/9");
            Check(CardDatabase.Scenario("tower_defense").FixedModules.SequenceEqual(
                      new[] { "armies_of_titan" }) &&
                  CardDatabase.Scenario("tower_defense").Main.Select(m => m.Threat).SequenceEqual(new[] { 6, 6 }),
                "타워 디펜스 고정 타이탄의 군대, 메인 음모 2개 목표 6/6");
            Check(CardDatabase.Scenario("thanos").Normal.SequenceEqual(new[] { "21111", "21112" }) &&
                  CardDatabase.Scenario("thanos").Expert.SequenceEqual(new[] { "21112", "21113" }) &&
                  CardDatabase.Scenario("thanos").FixedModules.SequenceEqual(
                      new[] { "black_order", "children_of_thanos" }) &&
                  CardDatabase.Scenario("thanos").Main.Select(m => m.Threat).SequenceEqual(new[] { 12, 12 }),
                "타노스 빌런 I·II / 전문가 II·III, 고정 블랙 오더·타노스의 아이들, 메인 목표 12/12");

            // ── 확정: 전문가 에보니 모 (II) '공개될 때' — 1B 주문 + (II) 주문 = 2장
            Game ebony = NewSetup(ui, "ebony_maw", Difficulty.Normal, "black_order", "spider-man", 401);
            Check(ebony.AllPlay.Count(c => c.Def.Kind == CardType.Environment &&
                      ebony.HasTrait(c, "Spell")) == 1,
                "에보니 모 표준 셋업: 주문 환경 1장(1B 공개)",
                ebony.AllPlay.Count(c => ebony.HasTrait(c, "Spell")).ToString());
            Game ebonyEx = NewSetup(ui, "ebony_maw", Difficulty.Expert, "black_order", "spider-man", 402);
            Check(ebonyEx.Villain.Def.Code == "21072" &&
                  ebonyEx.AllPlay.Count(c => c.Def.Kind == CardType.Environment &&
                      ebonyEx.HasTrait(c, "Spell")) == 2,
                "에보니 모 전문가 셋업: 주문 환경 2장(1B + (II) 공개될 때)",
                ebonyEx.AllPlay.Count(c => ebonyEx.HasTrait(c, "Spell")).ToString());

            // ── 확정: 전문가 타노스 (II) '공개될 때' — 타노스의 투구 탐색·장착
            Game thanosEx = NewSetup(ui, "thanos", Difficulty.Expert, "black_order", "spider-man", 403);
            Check(thanosEx.Villain.Def.Code == "21112" &&
                  thanosEx.Villain.Attachments.Any(c => c.Def.Code == "21118"),
                "타노스 전문가 셋업: (II) 공개될 때로 타노스의 투구(21118) 장착",
                string.Join(",", thanosEx.Villain.Attachments.Select(c => c.Def.Code)));
            Game thanos = NewSetup(ui, "thanos", Difficulty.Normal, "black_order", "spider-man", 404);
            Check(!thanos.Villain.Attachments.Any(c => c.Def.Code == "21118") &&
                  thanos.SideSchemes.Any(s => s.Def.Code == "21116"),
                "타노스 표준 셋업: 투구는 덱에 남고 생크추어리(21116) 공개");

            // ── 타워 디펜스 셋업: 빌런 2명·메인 음모 2개·타워·포위병
            Game tower = NewSetup(ui, "tower_defense", Difficulty.Normal, "armies_of_titan", "spider-man", 405);
            Check(tower.TdSchemes.Count == 2 &&
                  tower.AllPlay.Any(c => c.Def.Code == "21100a") &&
                  tower.Minions.Any(m => m.Def.Code == "21102"),
                "타워 디펜스 셋업: 메인 음모 2개, 어벤져스 타워(요새), 블랙 오더 포위병 교전");

            // ── 확정: 함선 지휘 모듈러를 GMW 밖 시나리오에 넣으면 밀라노가 플레이에 들어감
            Game rhinoShip = NewSetup(ui, "rhino", Difficulty.Normal, "ship_command", "spider-man", 406);
            Check(rhinoShip.GmwMilano != null,
                "라이노+함선 지휘: 밀라노(16142)가 첫 번째 플레이어 조종 아래 플레이에 들어감");
            Game collector2 = NewSetup(ui, "collector2", Difficulty.Normal, "ship_command", "spider-man", 407);
            Check(collector2.GmwMilano == null,
                "박물관 탈출 셋업: 밀라노는 따로 빼 둔 상태라 플레이에 없음(회귀 확인)");

            // ── 확정: 로난 탐색은 이미 플레이 중인 유일 부가 음모를 중복 생성하지 않음
            Game ronan = NewSetup(ui, "ronan", Difficulty.Normal, "kree_militant", "spider-man", 408);
            Card cut = ronan.EncounterDeck.FirstOrDefault(c => c.Def.Code == "16111");
            if (cut != null) { ronan.EncounterDeck.Remove(cut); ronan.PutSideScheme(cut, "테스트"); }
            ronan.AdvanceVillain();
            Check(ronan.Villain.Def.Code == "16104" &&
                  ronan.SideSchemes.Count(s => s.Def.Code == "16111") == 1,
                "로난 (II) 공개: 전력 차단(16111)이 이미 플레이 중이면 중복 생성하지 않음",
                ronan.SideSchemes.Count(s => s.Def.Code == "16111").ToString());
            Game ronanEx = NewSetup(ui, "ronan", Difficulty.Expert, "kree_militant", "spider-man", 413);
            Card tac = ronanEx.EncounterDeck.FirstOrDefault(c => c.Def.Code == "16113");
            if (tac != null) { ronanEx.EncounterDeck.Remove(tac); ronanEx.PutSideScheme(tac, "테스트"); }
            ronanEx.AdvanceVillain();
            Check(ronanEx.Villain.Def.Code == "16105" &&
                  ronanEx.SideSchemes.Count(s => s.Def.Code == "16113") == 1,
                "로난 (III) 공개: 우월한 전술(16113)이 이미 플레이 중이면 중복 생성하지 않음",
                ronanEx.SideSchemes.Count(s => s.Def.Code == "16113").ToString());

            // ── 확정: MTS 익스퍼트 캠페인 체력 이월은 #2부터
            Game mtsFirst = MtsExpertCampaignGame(ui, "ebony_maw", 0, 409);
            Check(mtsFirst.Players[0].Identity.Damage == 0,
                "MTS 익스퍼트 캠페인 #1 에보니 모: 기록 체력이 있어도 최대 체력으로 시작",
                mtsFirst.Players[0].Identity.Damage.ToString());
            Game mtsSecond = MtsExpertCampaignGame(ui, "tower_defense", 1, 410);
            Check(mtsSecond.Players[0].Identity.MaxHp - mtsSecond.Players[0].Identity.Damage == 3,
                "MTS 익스퍼트 캠페인 #2 타워 디펜스: 기록 체력 3으로 이월(회복 거절)",
                (mtsSecond.Players[0].Identity.MaxHp - mtsSecond.Players[0].Identity.Damage).ToString());

            // ── 확정: GMW 익스퍼트 캠페인 셋업 지시(네뷸라 테크닉·로난 위협 +1)
            Game nebulaCamp = GmwExpertCampaignGame(ui, "nebula", 3, 411);
            Check(nebulaCamp.Log.Any(l => l.Contains("익스퍼트 캠페인") && l.Contains("테크닉")) &&
                  nebulaCamp.Villain.Attachments.Any(c => Game.GmwIsTechnique(c.Def.Code)),
                "네뷸라 익스퍼트 캠페인 셋업: 테크닉 장착 1장을 추가로 붙임");
            Game ronanCamp = GmwExpertCampaignGame(ui, "ronan", 4, 412);
            Check(ronanCamp.Threat == 3,
                "로난 익스퍼트 캠페인 셋업: 메인 음모 위협 시작 2 + 익스퍼트 1 = 3",
                ronanCamp.Threat.ToString());
        }

        private static Game MtsExpertCampaignGame(StubUi ui, string scenario, int stage, int seed)
        {
            var g = new Game(ui, seed);
            g.Progress = new Progress(new ProgressData()) { AutoSave = false };
            g.Progress.Data.UnlockedHeroes.Add("spider-man");
            g.Progress.Data.UnlockedScenarios.Add("ebony_maw");
            g.Progress.Data.UnlockedScenarios.Add(scenario);
            var save = g.Progress.MtsOf("spider-man");
            save.Stage = stage;
            save.ExpertCampaign = true;
            save.PartyHp = new List<int> { 3 };
            g.NewGame(new GameSetup(scenario, Difficulty.Expert, "black_order", "spider-man"));
            return g;
        }

        private static Game GmwExpertCampaignGame(StubUi ui, string scenario, int stage, int seed)
        {
            Progress cp = Progress.CreateNew();
            cp.AutoSave = false;
            if (!cp.Data.UnlockedHeroes.Contains("spider-woman")) cp.Data.UnlockedHeroes.Add("spider-woman");
            foreach (string key in new[] { "rhino", "klaw", "ultron", "risky_business", "mutagen_formula",
                                           "wrecking_crew", "crossbones", "absorbing_man", "taskmaster",
                                           "zola", "red_skull", "kang", "drang", "collector1",
                                           "collector2", "nebula", "ronan" })
                if (!cp.Data.UnlockedScenarios.Contains(key)) cp.Data.UnlockedScenarios.Add(key);
            GmwCampaign save = cp.GmwOf("spider-woman");
            save.Stage = stage;
            save.ExpertCampaign = true;
            save.VillainExpert = true;
            save.PartyHp = new List<int> { 11 };
            save.SyncLegacy("spider-woman");
            var g = new Game(ui, seed);
            g.Progress = cp;
            g.NewGame(new GameSetup(scenario, Difficulty.Expert, null, "spider-woman"));
            return g;
        }
    }
}
