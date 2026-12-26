using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// 시나리오 구성 전수조사 구간7 (2026-12-26) — 마스터 몰드·맨션 어택·매그니토·
    /// 마고그·스파이럴과 모듈러 70~80(뮤턴트 사냥꾼~인피니트).
    /// 확정 오류 수정분: 마고그·스파이럴 entries 중복 정규화, 호프 서머스·
    /// 비행/괴력/텔레파시 Setup 카드 일반 모듈러 셋업 배치, 뮤턴트 제네시스
    /// 캠페인 쥬빌리·포로 동료 승계와 승리 기록, 익스퍼트 캠페인 재합류 비용,
    /// 맨션 어택 빌런 순서 로그 노출 제거.
    /// </summary>
    public static partial class Program
    {
        private static Game Audit7CampaignGame(StubUi ui, string scenario, int seed,
            Action<W6Campaign> prep)
        {
            var g = new Game(ui, seed);
            g.Progress = new Progress(new ProgressData()) { AutoSave = false };
            foreach (string k in new[] { "venom_goblin", "sabretooth", "project_wideawake",
                                         "master_mold", "mansion_attack", "magneto" })
                g.Progress.Data.UnlockedScenarios.Add(k);
            g.Progress.Data.UnlockedHeroes.Add("colossus");
            var camp0 = g.Progress.W6Of("colossus");
            camp0.Stage = scenario == "master_mold" ? 2
                : scenario == "mansion_attack" ? 3 : 4;
            if (prep != null) prep(camp0);
            g.NewGame(new GameSetup(scenario, Difficulty.Normal, "zero_tolerance", "colossus"));
            return g;
        }

        private static void ScenarioAudit7_20261226(StubUi ui)
        {
            Section("시나리오 구성 전수조사 구간7 — 마스터 몰드~스파이럴·모듈러 70~80");
            ui.Chooser = p => 0;

            // ── 구성 장수 (1A Contents·룰북 세트 대조)
            var scenTotals = new Dictionary<string, int>
            {
                { "master_mold", 13 }, { "mansion_attack", 16 }, { "magneto", 22 },
                { "magog", 8 }, { "spiral", 6 },
            };
            foreach (var kv in scenTotals)
                Check(CardDatabase.Scenario(kv.Key).Encounter.Count == kv.Value,
                    $"구간7 {kv.Key} 조우 세트 {kv.Value}장",
                    CardDatabase.Scenario(kv.Key).Encounter.Count.ToString());
            var modTotals = new Dictionary<string, int>
            {
                { "mutant_slayers", 10 }, { "nasty_boys", 6 }, { "hope_summers", 2 },
                { "black_tom_cassidy", 7 }, { "extreme_measures", 5 },
                { "mutant_insurrection", 5 }, { "flight", 5 }, { "super_strength", 5 },
                { "telepathy", 5 }, { "sauron", 6 }, { "infinites", 8 },
            };
            foreach (var kv in modTotals)
                Check(CardDatabase.Module(kv.Key).Cards.Count == kv.Value,
                    $"구간7 모듈러 {kv.Key} {kv.Value}장",
                    CardDatabase.Module(kv.Key).Cards.Count.ToString());

            // ── 빌런 단계·메인 음모·고정 모듈러 (1A Contents 대조)
            Check(CardDatabase.Scenario("master_mold").Normal.SequenceEqual(new[] { "32109", "32110" }) &&
                  CardDatabase.Scenario("master_mold").Expert.SequenceEqual(new[] { "32110", "32111" }) &&
                  CardDatabase.Scenario("master_mold").FixedModules.SequenceEqual(
                      new[] { "zero_tolerance", "sentinels" }),
                "마스터 몰드 빌런 I·II / 전문가 II·III, 고정 무관용 작전·센티넬즈");
            Check(CardDatabase.Scenario("mansion_attack").Normal.SequenceEqual(
                      new[] { "32121a", "32122a", "32123a", "32124a" }) &&
                  CardDatabase.Scenario("mansion_attack").Expert.SequenceEqual(
                      new[] { "32121b", "32122b", "32123b", "32124b" }) &&
                  CardDatabase.Scenario("mansion_attack").FixedModules.SequenceEqual(
                      new[] { "mystique", "brotherhood" }),
                "맨션 어택 빌런 4명 A면 / 전문가 B면, 고정 미스티크·형제단");
            Check(CardDatabase.Scenario("magneto").Normal.SequenceEqual(new[] { "32138", "32139" }) &&
                  CardDatabase.Scenario("magneto").Expert.SequenceEqual(new[] { "32139", "32140" }) &&
                  CardDatabase.Scenario("magneto").Main.Select(m => m.Threat).SequenceEqual(new[] { 5, 6, 7 }),
                "매그니토 빌런 I·II / 전문가 II·III, 메인 음모 목표 5/6/7");
            Check(CardDatabase.Scenario("magog").Normal.SequenceEqual(new[] { "39001a" }) &&
                  CardDatabase.Scenario("magog").Expert.SequenceEqual(new[] { "39001b" }) &&
                  CardDatabase.Scenario("spiral").Normal.SequenceEqual(new[] { "39012a", "39013a" }) &&
                  CardDatabase.Scenario("spiral").Expert.SequenceEqual(new[] { "39013a", "39014a" }),
                "마고그 A/B면, 스파이럴 I·II / 전문가 II·III");

            // ── 확정: 마고그·스파이럴 entries 중복 분할 정규화 (총 장수 동일)
            Check(CardDatabase.Scenario("magog").Encounter.Count(c => c == "39010") == 2 &&
                  CardDatabase.Scenario("spiral").Encounter.Count(c => c == "39018") == 2 &&
                  CardDatabase.Scenario("spiral").Encounter.Count(c => c == "39019") == 2,
                "마고그 타이틀 방어 2장, 스파이럴 검·불규칙 순간이동 각 2장");

            // ── 확정: 호프 서머스 모듈러를 일반 시나리오에 넣으면 셋업 배치
            Game klawHope = NewSetup(ui, "klaw", Difficulty.Normal, "hope_summers", "bishop", 701);
            Check(klawHope.AllPlay.Any(c => c.Def.Code == "40130") &&
                  !klawHope.EncounterDeck.Any(c => c.Def.Code == "40130"),
                "일반 시나리오 호프 서머스: Setup 동료가 플레이에 있고 덱에 없음");
            Check(klawHope.EncounterDeck.Any(c => c.Def.Code == "40131"),
                "일반 시나리오 호프 서머스: 붙잡힌 호프는 조우 덱에 남음");

            // ── 확정: 비행/괴력/텔레파시 Setup·영속 장착 일반 셋업 배치
            foreach (var pair in new[]
                     {
                         new[] { "flight", "40151" }, new[] { "super_strength", "40155" },
                         new[] { "telepathy", "40159" },
                     })
            {
                Game g = NewSetup(ui, "klaw", Difficulty.Normal, pair[0], "bishop", 702);
                Check(g.Villain != null &&
                      g.Villain.Attachments.Any(a => a.Def.Code == pair[1]) &&
                      !g.EncounterDeck.Any(c => c.Def.Code == pair[1]),
                    $"일반 시나리오 {pair[0]}: Setup 장착 {pair[1]}이 빌런에게 붙고 덱에 없음");
            }

            // ── 확정: 캠페인 쥬빌리·포로 동료 승계 (시나리오 #3 마스터 몰드)
            Game mold = Audit7CampaignGame(ui, "master_mold", 703, camp =>
            {
                camp.Jubilee = true;
                camp.Captives.Add("32089");
            });
            Check(mold.AllPlay.Any(c => c.Def.Code == "32088b"),
                "캠페인 마스터 몰드: 기록된 쥬빌리가 플레이에 있음");
            Check(mold.Players[0].Deck.Any(c => c.Def.Code == "32089"),
                "캠페인 마스터 몰드: 기록된 포로 동료 릭터를 덱에 섞음");
            Check(mold.AllPlay.Any(c => c.Def.Code == "32172b"),
                "마스터 몰드 셋업: 매그니토 동료가 선 플레이어 조종으로 플레이에 있음");

            // ── 확정: '죄수들을 찾아라' 아래 남은 포로는 캠페인 기록에서 제거
            Card findPrisoners = mold.SideSchemes.FirstOrDefault(s => s.Def.Code == "32173a");
            Check(findPrisoners != null, "캠페인 마스터 몰드: 죄수들을 찾아라 공개");
            if (findPrisoners != null)
            {
                Card under = mold.NewCard("32089");
                under.Zone = Zone.SetAside;
                under.FaceDown = true;
                findPrisoners.Attachments.Add(under);
                mold.W6RecordCampaignVictory();
                Check(!mold.Progress.W6Of("colossus").Captives.Contains("32089"),
                    "캠페인 마스터 몰드 승리 기록: 음모 아래 남은 포로는 남은 캠페인에서 제외");
                Check(mold.Progress.W6Of("colossus").Jubilee,
                    "캠페인 마스터 몰드 승리 기록: 플레이에 남은 쥬빌리 기록 유지");
            }

            // ── 확정: 익스퍼트 캠페인 — 쓰러졌던 플레이어는 가속 토큰 내고 재합류
            Game moldEx = Audit7CampaignGame(ui, "master_mold", 704, camp =>
            {
                camp.ExpertCampaign = true;
                camp.PartyHp = new List<int> { 0 };
            });
            Check(moldEx.Players[0].Identity.Damage == 0 && moldEx.MainAccel >= 1,
                "익스퍼트 캠페인: 기록 체력 0이면 가속 토큰 1개 놓고 최대 체력 재합류",
                $"damage={moldEx.Players[0].Identity.Damage} accel={moldEx.MainAccel}");
            // 남은 체력 기록은 그대로 이월 (회복 거절)
            ui.Chooser = p => p.Title == "체력 회복 선택" ? -1 : 0;
            Game moldCarry = Audit7CampaignGame(ui, "master_mold", 705, camp =>
            {
                camp.ExpertCampaign = true;
                camp.PartyHp = new List<int> { 5 };
            });
            ui.Chooser = p => 0;
            Check(moldCarry.Players[0].Identity.MaxHp - moldCarry.Players[0].Identity.Damage == 5,
                "익스퍼트 캠페인: 기록된 남은 체력 5로 시작",
                (moldCarry.Players[0].Identity.MaxHp - moldCarry.Players[0].Identity.Damage).ToString());

            // ── 확정: 맨션 어택 빌런 순서를 로그에 노출하지 않음
            ui.Lines.Clear();
            Game mansion = NewSetup(ui, "mansion_attack", Difficulty.Normal, "mystique", "colossus", 706);
            Check(mansion.W6MansionOrder.Count == 3 &&
                  !ui.Lines.Any(l => l.Contains("빌런 순서")),
                "맨션 어택: 남은 빌런 3명 순서를 로그에 적지 않음",
                string.Join(" / ", ui.Lines.Where(l => l.Contains("빌런 순서"))));
            Check(mansion.AllPlay.Any(c => c.Def.Code == "32130"),
                "맨션 어택 셋업: 학교를 지켜라 환경이 플레이에 있음");
        }
    }
}
