using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// 시나리오 구성 전수조사 구간6 (2026-12-26) — 미스테리오·시니스터 식스·
    /// 베놈 고블린·세이버투스·프로젝트 와이드어웨이크와 모듈러 59~69
    /// (그림자 왕~군용 등급).
    /// 확정 오류 수정분: 베놈 고블린 캠페인 사회봉사 제외, 사악한 동기
    /// 익스퍼트 캠페인 체력 이월 순서 제한, 뮤턴트 제네시스 #1 역할
    /// 업그레이드 지급, 포로 동료 "들어온" 기록, 롱샷·장르 모듈러
    /// 일반 시나리오 처리(공개·쇄도·강인함·범죄 선동·의무·사건 구성).
    /// </summary>
    public static partial class Program
    {
        private static void ScenarioAudit6_20261226(StubUi ui)
        {
            Section("시나리오 구성 전수조사 구간6 — 미스테리오~프로젝트 와이드어웨이크·모듈러 59~69");
            ui.Chooser = p => 0;

            // ── 구성 장수 (룰북 Encounter Deck 세트 대조)
            var scenTotals = new Dictionary<string, int>
            {
                { "mysterio", 18 }, { "sinister_six", 23 }, { "venom_goblin", 21 },
                { "sabretooth", 11 }, { "project_wideawake", 16 },
            };
            foreach (var kv in scenTotals)
                Check(CardDatabase.Scenario(kv.Key).Encounter.Count == kv.Value,
                    $"구간6 {kv.Key} 조우 세트 {kv.Value}장",
                    CardDatabase.Scenario(kv.Key).Encounter.Count.ToString());
            var modTotals = new Dictionary<string, int>
            {
                { "shadow_king", 5 }, { "exodus", 6 }, { "reavers", 8 },
                { "crime", 6 }, { "fantasy", 6 }, { "horror", 6 }, { "sci_fi", 7 },
                { "sitcom", 6 }, { "western", 6 }, { "longshot", 1 },
                { "military_grade", 5 },
            };
            foreach (var kv in modTotals)
                Check(CardDatabase.Module(kv.Key).Cards.Count == kv.Value,
                    $"구간6 모듈러 {kv.Key} {kv.Value}장",
                    CardDatabase.Module(kv.Key).Cards.Count.ToString());

            // ── 빌런 단계·메인 음모·고정 모듈러 (룰북 대조)
            Check(CardDatabase.Scenario("mysterio").Normal.SequenceEqual(new[] { "27084", "27085" }) &&
                  CardDatabase.Scenario("mysterio").Expert.SequenceEqual(new[] { "27085", "27086" }) &&
                  CardDatabase.Scenario("mysterio").FixedModules.SequenceEqual(new[] { "whispers_of_paranoia" }) &&
                  CardDatabase.Scenario("mysterio").Main.Select(m => m.Threat).SequenceEqual(new[] { 8, 9 }),
                "미스테리오 빌런 I·II / 전문가 II·III, 고정 편집증의 속삭임, 메인 목표 8/9");
            Check(CardDatabase.Scenario("sinister_six").Normal.SequenceEqual(
                      new[] { "27094", "27095", "27096", "27097", "27098", "27099" }) &&
                  CardDatabase.Scenario("sinister_six").Main.Select(m => m.Threat).SequenceEqual(new[] { 8, 7 }),
                "시니스터 식스 빌런 6명 (I), 메인 목표 8/7");
            Check(CardDatabase.Scenario("venom_goblin").Normal.SequenceEqual(new[] { "27113", "27114" }) &&
                  CardDatabase.Scenario("venom_goblin").Expert.SequenceEqual(new[] { "27114", "27115" }) &&
                  CardDatabase.Scenario("venom_goblin").FixedModules.SequenceEqual(new[] { "goblin_gear" }) &&
                  CardDatabase.Scenario("venom_goblin").Main.Select(m => m.Threat).SequenceEqual(new[] { 11, 12, 10 }),
                "베놈 고블린 빌런 I·II / 전문가 II·III, 고정 고블린 장비, 메인 목표 11/12/10");
            Check(CardDatabase.Scenario("sabretooth").Normal.SequenceEqual(new[] { "32060", "32061" }) &&
                  CardDatabase.Scenario("sabretooth").Expert.SequenceEqual(new[] { "32061", "32062" }) &&
                  CardDatabase.Scenario("sabretooth").FixedModules.SequenceEqual(new[] { "brotherhood", "mystique" }),
                "세이버투스 빌런 I·II / 전문가 II·III, 고정 형제단·미스티크");
            Check(CardDatabase.Scenario("project_wideawake").Normal.SequenceEqual(new[] { "32084", "32085" }) &&
                  CardDatabase.Scenario("project_wideawake").Expert.SequenceEqual(new[] { "32085", "32086" }) &&
                  CardDatabase.Scenario("project_wideawake").FixedModules.SequenceEqual(
                      new[] { "sentinels", "zero_tolerance" }),
                "프로젝트 와이드어웨이크 센티넬 I·II / 전문가 II·III, 고정 센티넬즈·무관용 작전");

            // ── 셋업 카드 배치
            Game myst = NewSetup(ui, "mysterio", Difficulty.Normal, "whispers_of_paranoia", "ghost-spider", 601);
            Check(myst.Minions.Count(m => m.Def.Code == "27091") == 1,
                "미스테리오 셋업: 변화하는 환영 1장이 교전 상태로 놓임");
            Game six = NewSetup(ui, "sinister_six", Difficulty.Normal, "", "ghost-spider", 602);
            Check(six.CrewVillains.Count == 2 &&
                  six.SideSchemes.Any(s => s.Def.Code == "27102a"),
                "시니스터 식스 셋업: 솔로 빌런 2명 + 끝의 빛(함정!) 공개",
                six.CrewVillains.Count.ToString());
            Game vg = NewSetup(ui, "venom_goblin", Difficulty.Normal, "goblin_gear", "ghost-spider", 603);
            Check(vg.SmMains.Count == 3 && vg.SmGliderIndex == 1,
                "베놈 고블린 셋업: 메인 음모 3장, 글라이더는 미드타운");
            Game saber = NewSetup(ui, "sabretooth", Difficulty.Normal, "brotherhood", "colossus", 604);
            Check(saber.SideSchemes.Any(s => s.Def.Code == "32065a") &&
                  saber.AllPlay.Any(c => c.Def.Code == "32066"),
                "세이버투스 셋업: 의원 찾기 공개 + 로버트 켈리 부착");
            Game wide = NewSetup(ui, "project_wideawake", Difficulty.Normal, "sentinels", "colossus", 605);
            Check(wide.SideSchemes.Any(s => s.Def.Code == "32104") &&
                  wide.SideSchemes.Any(s => s.Def.Code == "32088a") &&
                  wide.SetAside.Count(c => new[] { "32089", "32090", "32091", "32092" }.Contains(c.Def.Code)) == 4,
                "프로젝트 와이드어웨이크 셋업: 무관용 작전·쇼핑몰 공개, 포로 4명 따로 놓음");

            // ── 확정: 베놈 고블린 캠페인에는 사회봉사를 섞지 않음
            var vgGame = new Game(ui, 606);
            vgGame.Progress = new Progress(new ProgressData()) { AutoSave = false };
            vgGame.Progress.Data.UnlockedHeroes.Add("ghost-spider");
            vgGame.Progress.Data.UnlockedScenarios.Add("sandman");
            vgGame.Progress.SmOf("ghost-spider").Stage = 4;
            vgGame.NewGame(new GameSetup("venom_goblin", Difficulty.Normal, "goblin_gear", "ghost-spider"));
            Check(vgGame.SmCommunityServiceCode == null &&
                  !vgGame.EncounterDeck.Any(c => new[] { "27176", "27177", "27178", "27179", "27180" }
                      .Contains(c.Def.Code)),
                "캠페인 베놈 고블린: 사회봉사 부가 음모를 조우 덱에 섞지 않음");
            Check(vgGame.EncounterDeck.Any(c => c.Def.Code == "27175"),
                "캠페인 베놈 고블린: 비방 캠페인은 조우 덱에 섞음");

            // ── 확정: 사악한 동기 익스퍼트 캠페인 체력 이월은 #2부터
            var sandGame = new Game(ui, 607);
            sandGame.Progress = new Progress(new ProgressData()) { AutoSave = false };
            sandGame.Progress.Data.UnlockedHeroes.Add("ghost-spider");
            sandGame.Progress.Data.UnlockedScenarios.Add("sandman");
            var sandSave = sandGame.Progress.SmOf("ghost-spider");
            sandSave.ExpertCampaign = true;
            sandSave.PartyHp = new List<int> { 3 };
            sandGame.NewGame(new GameSetup("sandman", Difficulty.Normal, "down_to_earth", "ghost-spider"));
            Check(sandGame.Players[0].Identity.Damage == 0,
                "익스퍼트 캠페인 #1 샌드맨: 기록 체력이 있어도 최대 체력으로 시작",
                sandGame.Players[0].Identity.Damage.ToString());

            // ── 확정: 뮤턴트 제네시스 #1 역할 업그레이드 지급
            var saberCamp = new Game(ui, 608);
            saberCamp.Progress = new Progress(new ProgressData()) { AutoSave = false };
            saberCamp.Progress.Data.UnlockedHeroes.Add("colossus");
            saberCamp.Progress.Data.UnlockedScenarios.Add("sabretooth");
            saberCamp.NewGame(new GameSetup("sabretooth", Difficulty.Normal, "brotherhood", "colossus"));
            Check(saberCamp.W6RoleUpgradesInPlay.Count == 1 &&
                  saberCamp.AllPlay.Contains(saberCamp.W6RoleUpgradesInPlay[0]),
                "캠페인 세이버투스 셋업: 역할 업그레이드 1장을 무작위로 받아 플레이에 놓음",
                saberCamp.W6RoleUpgradesInPlay.Count.ToString());
            Check(saberCamp.SideSchemes.Any(s => s.Def.Code == "32171a"),
                "캠페인 세이버투스 셋업: 겁먹은 경찰 공개");

            // ── 확정: 포로 동료는 들어왔다가 떠나도 캠페인 기록에 남음
            var wideCamp = new Game(ui, 609);
            wideCamp.Progress = new Progress(new ProgressData()) { AutoSave = false };
            wideCamp.Progress.Data.UnlockedHeroes.Add("colossus");
            wideCamp.Progress.Data.UnlockedScenarios.Add("sabretooth");
            wideCamp.Progress.W6Of("colossus").Stage = 1;
            wideCamp.NewGame(new GameSetup("project_wideawake", Difficulty.Normal, "sentinels", "colossus"));
            Card captive = wideCamp.W6TakeCaptive();
            Check(captive != null, "프로젝트 와이드어웨이크: 따로 놓인 포로 동료를 꺼냄");
            if (captive != null)
            {
                string code = captive.Def.Code;
                captive.Zone = Zone.EncounterDiscard;   // 들어왔다가 떠난 상태
                wideCamp.EncounterDiscard.Add(captive);
                wideCamp.W6RecordCampaignVictory();
                Check(wideCamp.Progress.W6Of("colossus").Captives.Contains(code),
                    "캠페인 승리 기록: 플레이에 들어온 포로 동료는 떠나도 기록됨", code);
            }

            // ── 확정: 롱샷 모듈러 일반 시나리오 공개
            Game klawLong = NewSetup(ui, "klaw", Difficulty.Normal, "longshot", "spider-man", 610);
            Card longshot = klawLong.EncounterDeck.FirstOrDefault(c => c.Def.Code == "39071");
            Check(longshot != null, "일반 시나리오 롱샷: 조우 덱에 섞임");
            if (longshot != null)
            {
                klawLong.EncounterDeck.Remove(longshot);
                int facedownBefore = klawLong.Active.FacedownEncounters.Count;
                klawLong.ResolveEncounter(longshot);
                Check(klawLong.AllPlay.Any(c => c.Def.Code == "39071") &&
                      klawLong.Active.FacedownEncounters.Count == facedownBefore + 1,
                    "일반 시나리오 롱샷: 공개되면 조종 아래 플레이에 놓이고 쇄도");
            }

            // ── 확정: 장르 환경 일반 시나리오 공개 (쇄도·SF 강인함·범죄 선동·의무)
            Game klawSciFi = NewSetup(ui, "klaw", Difficulty.Normal, "sci_fi", "spider-man", 611);
            Card ally = klawSciFi.NewCard("01002");   // 블랙 캣 동료
            ally.Zone = Zone.Play;
            ally.Owner = klawSciFi.Players[0];
            ally.MaxHp = ally.Def.Hp;
            klawSciFi.Players[0].Play.Add(ally);
            Card sciFi = klawSciFi.EncounterDeck.FirstOrDefault(c => c.Def.Code == "39053");
            if (sciFi != null)
            {
                klawSciFi.EncounterDeck.Remove(sciFi);
                int facedownBefore = klawSciFi.Active.FacedownEncounters.Count;
                klawSciFi.ResolveEncounter(sciFi);
                Check(klawSciFi.AllPlay.Any(c => c.Def.Code == "39053") &&
                      klawSciFi.Active.FacedownEncounters.Count == facedownBefore + 1,
                    "일반 시나리오 SF: 쇼 환경 공개 시 쇄도");
                Check(ally.Tough, "일반 시나리오 SF: 지금 있는 동료가 강인함을 얻음");
            }
            else Check(false, "일반 시나리오 SF: 쇼 환경이 조우 덱에 있음");

            Game klawCrime = NewSetup(ui, "klaw", Difficulty.Normal, "crime", "spider-man", 612);
            Card crime = klawCrime.EncounterDeck.FirstOrDefault(c => c.Def.Code == "39035")
                ?? klawCrime.AllPlay.FirstOrDefault(c => c.Def.Code == "39035");
            Card buildCase = klawCrime.EncounterDeck.FirstOrDefault(c => c.Def.Code == "39036")
                ?? klawCrime.EncounterDiscard.FirstOrDefault(c => c.Def.Code == "39036");
            if (crime != null && buildCase != null)
            {
                if (klawCrime.EncounterDeck.Remove(crime))
                    klawCrime.ResolveEncounter(crime);
                int threatBefore = klawCrime.Threat;
                klawCrime.EncounterDeck.Remove(buildCase);
                klawCrime.EncounterDiscard.Remove(buildCase);
                klawCrime.ResolveEncounter(buildCase);
                Check(klawCrime.AllPlay.Any(c => c.Def.Code == "39036"),
                    "일반 시나리오 범죄: 사건 구성 의무가 플레이에 놓임");
                Check(klawCrime.Threat == threatBefore + 1,
                    "일반 시나리오 범죄: 다른 조우 카드 선동 +1 적용",
                    $"{threatBefore} -> {klawCrime.Threat}");
                klawCrime.W66BuildTheCaseInPlay();
                Check(buildCase.Counters == 1,
                    "일반 시나리오 범죄: 부가 음모 격파 시 사건 구성 단서 카운터",
                    buildCase.Counters.ToString());
            }
            else Check(false, "일반 시나리오 범죄: 환경·의무가 조우 덱에 있음");

            Game klawSitcom = NewSetup(ui, "klaw", Difficulty.Normal, "sitcom", "spider-man", 613);
            Card family = klawSitcom.EncounterDeck.FirstOrDefault(c => c.Def.Code == "39061");
            if (family != null)
            {
                klawSitcom.EncounterDeck.Remove(family);
                klawSitcom.ResolveEncounter(family);
                Check(klawSitcom.AllPlay.Any(c => c.Def.Code == "39061"),
                    "일반 시나리오 시트콤: 가족 문제 의무가 플레이에 놓임");
            }
            else Check(false, "일반 시나리오 시트콤: 의무가 조우 덱에 있음");
        }
    }
}
