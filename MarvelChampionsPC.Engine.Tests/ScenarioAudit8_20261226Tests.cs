using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// 시나리오 구성 전수조사 구간8 (2026-12-26) — 모조·모록 공성전·도주 중·
    /// 저거너트·미스터 시니스터와 모듈러 81~91(디스토피아 악몽~감독관).
    /// 확정 오류 수정분: 모조 entries 중복 정규화, 도주 중 캠페인 격파 약탈자
    /// 제외, 블랙 톰 캠페인 카드 중복 제거, 순간이동으로 사라짐 환경당 위협
    /// 고정+카드 중복 제거, AoA 모듈러 Setup 카드 일반 셋업 배치(유전자 풀·
    /// 배경 환경·고대 의식), 캠페인 부가 음모 재선택 금지, 익스퍼트 캠페인
    /// 체력 이월, 구한 몰록 카드 찾기 선택.
    /// </summary>
    public static partial class Program
    {
        private static Game Audit8CampaignGame(StubUi ui, string scenario, int seed,
            Action<W72Campaign> prep, bool duo = false)
        {
            var setup = duo
                ? new GameSetup(scenario, Difficulty.Normal, "military_grade", "cable", "domino")
                : new GameSetup(scenario, Difficulty.Normal, "military_grade", "cable");
            var g = new Game(ui, seed);
            g.Progress = new Progress(new ProgressData()) { AutoSave = false };
            foreach (string k in new[] { "morlock_siege", "on_the_run", "juggernaut", "mister_sinister" })
                g.Progress.Data.UnlockedScenarios.Add(k);
            g.Progress.Data.UnlockedHeroes.Add("cable");
            g.Progress.Data.UnlockedHeroes.Add("domino");
            var camp0 = g.Progress.NeOf("cable");
            camp0.Stage = scenario == "on_the_run" ? 1
                : scenario == "juggernaut" ? 2
                : scenario == "mister_sinister" ? 3 : 0;
            camp0.Duo = duo;
            if (prep != null) prep(camp0);
            g.NewGame(setup);
            return g;
        }

        private static void ScenarioAudit8_20261226(StubUi ui)
        {
            Section("시나리오 구성 전수조사 구간8 — 모조~미스터 시니스터·모듈러 81~91");

            // ── 구성 장수 (1A Contents·룰북 세트 대조)
            var scenTotals = new Dictionary<string, int>
            {
                { "mojo", 11 }, { "morlock_siege", 11 }, { "on_the_run", 8 },
                { "juggernaut", 13 }, { "mister_sinister", 9 },
            };
            foreach (var kv in scenTotals)
                Check(CardDatabase.Scenario(kv.Key).Encounter.Count == kv.Value,
                    $"구간8 {kv.Key} 조우 세트 {kv.Value}장",
                    CardDatabase.Scenario(kv.Key).Encounter.Count.ToString());
            var modTotals = new Dictionary<string, int>
            {
                { "dystopian_nightmare", 6 }, { "hounds", 7 }, { "dark_riders", 6 },
                { "savage_land", 8 }, { "genosha", 8 }, { "blue_moon", 8 },
                { "celestial_tech", 4 }, { "clan_akkaba", 7 },
                { "age_of_apocalypse", 4 }, { "prelates", 5 }, { "overseer", 5 },
            };
            foreach (var kv in modTotals)
                Check(CardDatabase.Module(kv.Key).Cards.Count == kv.Value,
                    $"구간8 모듈러 {kv.Key} {kv.Value}장",
                    CardDatabase.Module(kv.Key).Cards.Count.ToString());

            // ── 빌런 단계·고정 모듈러 (1A Contents 대조)
            Check(CardDatabase.Scenario("mojo").Normal.SequenceEqual(new[] { "39022", "39023" }) &&
                  CardDatabase.Scenario("mojo").Expert.SequenceEqual(new[] { "39023", "39024" }),
                "모조 빌런 I·II / 전문가 II·III");
            Check(CardDatabase.Scenario("juggernaut").FixedModules.SequenceEqual(
                      new[] { "hope_summers", "black_tom_cassidy" }) &&
                  CardDatabase.Scenario("mister_sinister").FixedModules.SequenceEqual(
                      new[] { "hope_summers", "nasty_boys" }),
                "저거너트·미스터 시니스터 고정 모듈러");

            // ── 확정: 모조 entries 중복 분할 정규화 (총 11장 동일)
            var mojoCodes = CardDatabase.Scenario("mojo").Encounter.ToList();
            Check(mojoCodes.Count(c => c == "39029") == 2 &&
                  mojoCodes.Count(c => c == "39032") == 2 &&
                  mojoCodes.Count(c => c == "39033") == 2,
                "모조 조연 배우·커튼 콜·감독의 지시 각 2장");

            // ── 넘김 3: 인피니트 모듈러를 일반 시나리오에 넣으면 유전자 풀 셋업 배치
            Game klawInf = NewSetup(ui, "klaw", Difficulty.Normal, "infinites", "bishop", 801);
            Check(klawInf.GenePool != null && klawInf.GenePool.Threat == 5,
                "일반 시나리오 인피니트: 유전자 풀 위협 5(인쇄 4+표준 권고 1)",
                klawInf.GenePool == null ? "null" : klawInf.GenePool.Threat.ToString());
            Check(!klawInf.EncounterDeck.Any(c => c.Def.Code == "45071"),
                "일반 시나리오 유전자 풀은 조우 덱에 섞이지 않음");
            Game klawInfEx = NewSetup(ui, "klaw", Difficulty.Expert, "infinites", "bishop", 802);
            Check(klawInfEx.GenePool != null && klawInfEx.GenePool.Threat == 6,
                "일반 시나리오 인피니트 전문가: 유전자 풀 위협 6(인쇄 4+전문가 권고 2)",
                klawInfEx.GenePool == null ? "null" : klawInfEx.GenePool.Threat.ToString());

            // ── 확정: 배경 환경·고대 의식 Setup 카드 일반 셋업 배치
            Game klawSav = NewSetup(ui, "klaw", Difficulty.Normal, "savage_land", "bishop", 803);
            Check(klawSav.Play.Any(c => c.Def.Code == "45127") &&
                  !klawSav.EncounterDeck.Any(c => c.Def.Code == "45127"),
                "일반 시나리오 세비지 랜드: 배경 환경 셋업 배치",
                "play=" + string.Join(",", klawSav.Play.Select(c => c.Def.Code)) +
                " discard=" + string.Join(",", klawSav.EncounterDiscard.Select(c => c.Def.Code)) +
                " log=" + string.Join(" / ", ui.Lines.Where(l => l.Contains("세비지") || l.Contains("환경")).TakeLast(6)));
            Game klawClan = NewSetup(ui, "klaw", Difficulty.Normal, "clan_akkaba", "bishop", 804);
            Card ritual = klawClan.SideSchemes.FirstOrDefault(s => s.Def.Code == "45163");
            Check(ritual != null && ritual.Threat == 5 &&
                  !klawClan.EncounterDeck.Any(c => c.Def.Code == "45163"),
                "일반 시나리오 아카바 일족: 고대 의식 셋업 배치·위협 5 고정",
                ritual == null ? "null" : ritual.Threat.ToString());
            // ── 넘김 1: 고대 의식 시작 위협 고정 플래그
            Check(CardDatabase.Get("45163").BaseThreatFixed,
                "고대 의식 45163 baseThreatFixed (시작 위협 5 고정 판단)");

            // ── 확정: 도주 중 캠페인 — 격파한 약탈자는 빌런 후보에서 제외
            string survivor = CardDatabase.Get("40070a").En;
            Game run = Audit8CampaignGame(ui, "on_the_run", 805, camp =>
            {
                foreach (string code in Game.W72MarauderVillainsA.Skip(1))
                    camp.MaraudersDefeated.Add(CardDatabase.Get(code).En);
            });
            Check(run.Villain != null && run.Villain.Def.En == survivor,
                "도주 중 캠페인: 격파 기록된 약탈자 6명 제외, 남은 1명만 등장",
                run.Villain == null ? "null" : run.Villain.Def.En);

            // ── 확정: 캠페인 부가 음모 재선택 금지 (격파 못 한 것도 다시 못 고름)
            Game run2 = Audit8CampaignGame(ui, "on_the_run", 806, camp =>
            {
                camp.Chosen[1] = "40190a";
            });
            Check(run2.Progress.NeOf("cable").Chosen[2] != "40190a",
                "캠페인 부가 음모: 이전 시나리오에서 고른 것은 다시 고르지 않음",
                run2.Progress.NeOf("cable").Chosen[2]);

            // ── 확정: 구한 몰록 카드 찾기 — 덱에서 골라 손에 넣음 (덱 1장 감소)
            Game run3 = Audit8CampaignGame(ui, "on_the_run", 807, camp =>
            {
                camp.MorlocksSaved = 1;
            });
            Game run0 = Audit8CampaignGame(ui, "on_the_run", 807, null);
            Check(run3.Players[0].Deck.Count == run0.Players[0].Deck.Count - 1 &&
                  run3.Players[0].Hand.Count == run0.Players[0].Hand.Count + 1,
                "구한 몰록 1명: 덱에서 카드 1장을 찾아 손에 넣음",
                $"deck {run0.Players[0].Deck.Count}->{run3.Players[0].Deck.Count} " +
                $"hand {run0.Players[0].Hand.Count}->{run3.Players[0].Hand.Count}");

            // ── 확정: 익스퍼트 캠페인 체력 이월 (회복 거절 시 남은 체력으로 시작)
            var prevChooser = ui.Chooser;
            ui.Chooser = p => p.Title == "체력 회복 선택" ? -1 : 0;
            Game runEx = Audit8CampaignGame(ui, "on_the_run", 808, camp =>
            {
                camp.ExpertCampaign = true;
                camp.PartyHp = new List<int> { 5 };
            });
            ui.Chooser = prevChooser;
            Check(runEx.Players[0].Identity.MaxHp - runEx.Players[0].Identity.Damage == 5,
                "익스퍼트 캠페인: 기록된 남은 체력 5로 시작",
                (runEx.Players[0].Identity.MaxHp - runEx.Players[0].Identity.Damage).ToString());
            // 회복 선택(기본 Chooser=0) 시 가속 토큰 1개 + 최대 체력
            Game runHeal = Audit8CampaignGame(ui, "on_the_run", 809, camp =>
            {
                camp.ExpertCampaign = true;
                camp.PartyHp = new List<int> { 5 };
            });
            Check(runHeal.Players[0].Identity.Damage == 0 && runHeal.MainAccel >= 1,
                "익스퍼트 캠페인: 가속 토큰 1개 놓고 최대 체력 회복",
                $"damage={runHeal.Players[0].Identity.Damage} accel={runHeal.MainAccel}");

            // ── 확정: 저거너트 캠페인 블랙 톰 — 덱 카드 재사용, 중복 없음 (2인)
            Game jug = Audit8CampaignGame(ui, "juggernaut", 810, null, duo: true);
            int willowDeck = jug.EncounterDeck.Count(c => c.Def.Code == "40133");
            int tomDeck = jug.EncounterDeck.Count(c => c.Def.Code == "40132");
            int facedown = jug.Players.Sum(p => p.FacedownEncounters.Count);
            Check(tomDeck == 0 && willowDeck == 3 && facedown == 2,
                "저거너트 캠페인: 블랙 톰·버드나무 1장을 덱에서 꺼내 각자 뒷면 1장(중복 없음)",
                $"tomDeck={tomDeck} willowDeck={willowDeck} facedown={facedown}");

            // ── 넘김 2: 미스터 시니스터 캠페인 순간이동으로 사라짐 (2인, 환경 2개)
            Game sin = Audit8CampaignGame(ui, "mister_sinister", 811, camp =>
            {
                camp.Earned.Add("40190b");
                camp.Earned.Add("40191b");
            }, duo: true);
            Card away = sin.SideSchemes.FirstOrDefault(s => s.Def.Code == "40146");
            // 시작 위협 3 고정 + 방해 1[인당]×2 + 환경 2개×1 = 7 (인원 곱이면 9)
            Check(away != null && away.Threat == 7,
                "순간이동으로 사라짐: 환경당 위협 1 고정(2인전도 곱하지 않음)",
                away == null ? "null" : away.Threat.ToString());
            Check(sin.SideSchemes.Count(s => s.Def.Code == "40146") == 1 &&
                  !sin.EncounterDeck.Any(c => c.Def.Code == "40146"),
                "순간이동으로 사라짐: 덱 원본을 꺼내 놓아 중복 없음");
        }
    }
}
