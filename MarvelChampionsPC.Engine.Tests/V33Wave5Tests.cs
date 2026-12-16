using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// v3.3 (Wave 5 2/3) — 사악한 동기 박스·시나리오 5종·캠페인.
    ///  · 고스트 스파이더 · 스파이더맨(마일즈) · 웹 워리어/S.H.I.E.L.D. 연동
    ///  · 샌드맨(모래)·베놈(종탑)·미스테리오(환영)·시니스터 식스(활성 카운터)·베놈 고블린(글라이더)
    ///  · 인쇄 키워드 플래그 · 캠페인 평판·사회봉사·S.H.I.E.L.D. 기술
    /// </summary>
    public static partial class Program
    {
        private static void V33Wave5(StubUi ui)
        {
            Game g;

            // ══════════════════════════════════════════ 1. 등록
            Section("v3.3 — 사악한 동기 카드 등록(플레이어·조우·캠페인) (1)");
            foreach (string code in new[]
            {
                "27002", "27003", "27004", "27005", "27007", "27008", "27010", "27011",
                "27013", "27015", "27016", "27018", "27019", "27024", "27031", "27032", "27033",
                "27034", "27035", "27036", "27037", "27038", "27039", "27040", "27042", "27043",
                "27045", "27054", "27062", "27063", "27069", "27070", "27071", "27072",
                "27078", "27079", "27082", "27083", "27085", "27086", "27089", "27091", "27092",
                "27093", "27103", "27104", "27105", "27106", "27108", "27109", "27110", "27111",
                "27112", "27114", "27115", "27120", "27125", "27126",
                "27128", "27129", "27130", "27132", "27134", "27135", "27136", "27137", "27138",
                "27139", "27141", "27143", "27144", "27145", "27146", "27147", "27148", "27149",
                "27150", "27151", "27152", "27153", "27155", "27156", "27157", "27158", "27159",
                "27160", "27161", "27162", "27163", "27164", "27165", "27166", "27167", "27168",
                "27169", "27170", "27171", "27172", "27173", "27026", "27027", "27028", "27029",
                "27057", "27058", "27059", "27060", "27175", "27176", "27177", "27178", "27179",
                "27180", "27181", "27182a", "27182b", "27185a", "27185b", "27186a", "27186b",
                "27189a", "27189b"
            })
                Check(MarvelChampionsPC.Engine.Cards.CardSystem.IsRegistered(code), $"{code} 등록", "미등록");

            // ══════════════════════════════════════════ 2. 인쇄 키워드
            Section("v3.3 — 인쇄 키워드 플래그 (2)");
            Check(CardDatabase.Get("27113").Steady, "베놈 고블린 (I) — 침착");
            Check(CardDatabase.Get("27122").Steady && CardDatabase.Get("27122").Retaliate == 1, "심비오트 괴수 — 침착·보복 1");
            Check(CardDatabase.Get("27058").StalwartKeyword, "프라울러 — 완강");
            Check(CardDatabase.Get("27115").StalwartKeyword, "베놈 고블린 (III) — 완강");
            Check(CardDatabase.Get("27073").ToughOnEntry, "베놈 (I) — 강인함 인쇄");
            Check(CardDatabase.Get("27123").Guard && CardDatabase.Get("27123").PatrolKeyword == false,
                "심비오트 노예 — 경호(순찰은 심비오트 환경 조건)");
            Check(CardDatabase.Get("27160").PatrolKeyword, "홉고블린 하수인 — 순찰");
            Check(CardDatabase.Get("27158").Villainous, "닥터 옥토퍼스 하수인 — 악당");
            Check(CardDatabase.Get("27102a").HinderPerHero == 10, "끝의 빛 (함정!) — 방해 10[per_hero]",
                CardDatabase.Get("27102a").HinderPerHero.ToString());
            Check(CardDatabase.Get("27125").HinderPerHero == 2, "즐거운 드라이브 — 방해 2[per_hero]");
            Check(CardDatabase.Get("27176").VictoryValue == 1, "골목 강도 — 승리 1");
            Check(CardDatabase.Get("27181").VictoryValue == -1, "밀고자는 맞는다 — 승리 -1");
            Check(CardDatabase.Get("27107").VictoryValue == 1, "무력 돌격 방벽 — 승리 1");

            // ══════════════════════════════════════════ 3. 샌드맨
            Section("v3.3 — 샌드맨: 도시의 거리 모래 카운터 (3)");
            g = NewSetup(ui, "sandman", Difficulty.Normal, "down_to_earth", "ghost-spider");
            Check(g.IsSandmanScenario, "샌드맨 시나리오 인식");
            Check(g.SmCityStreets != null && g.SmCityStreets.Counters == 4, "셋업 — 도시의 거리 모래 카운터 4",
                g.SmSandCounters.ToString());
            int enc0 = g.EncounterDiscard.Count;
            g.SmSurgingSands("테스트");
            Check(g.SmCityStreets.Counters == 5, "밀려드는 모래 — 카운터 +1");
            Check(g.EncounterDiscard.Count >= enc0 + 5 || g.EncounterDeck.Count == 0,
                "밀려드는 모래 — 카운터 수만큼 조우 덱 위를 버린다",
                $"{g.EncounterDiscard.Count - enc0}");
            // 히어로 행동 — 캐릭터 소진으로 카운터 제거
            g.FlipForm();
            ui.Chooser = p => 0;
            int before = g.SmSandCounters;
            g.SmCityStreetsAction();
            Check(g.SmSandCounters < before, "도시의 거리 — 캐릭터 소진으로 모래 카운터 제거",
                $"{before} → {g.SmSandCounters}");
            Check(g.Active.SmCityStreetsUsedThisRound, "도시의 거리 — 플레이어당 라운드당 1회");
            // 모래 분신 공격력 = 모래 카운터
            Card mirage = g.NewCard("27067");
            mirage.Zone = Zone.Play;
            g.Minions.Add(mirage);
            mirage.MaxHp = mirage.Def.Hp;
            Check(g.SmMinionAtkBonus(mirage) == g.SmSandCounters - Math.Max(0, mirage.Def.Atk),
                "모래 분신 — 공격 수치 X = 모래 카운터", g.SmMinionAtkBonus(mirage).ToString());

            // ══════════════════════════════════════════ 4. 베놈
            Section("v3.3 — 베놈: 종탑 고요 ↔ 울림 (4)");
            g = NewSetup(ui, "venom", Difficulty.Normal, "down_to_earth", "miles-morales");
            Check(g.SmBellTower != null && !g.SmBellRinging, "셋업 — 종탑 [고요]");
            Check(g.Villain.Def.ToughOnEntry && g.Villain.Tough, "베놈 — 강인함 상태로 등장");
            g.SmBellTower.Counters = g.SmBellLimit;
            g.SmFlipBellTower("테스트");
            Check(g.SmBellRinging, "종소리 3[per_hero] 도달 — [울림]으로 뒤집힘");
            g.Villain.Status &= ~Status.Tough;
            int hpBefore = g.Villain.MaxHp - g.Villain.Damage;
            g.DealDamage(g.Villain, 3, false, "테스트");
            Check(g.Villain.MaxHp - g.Villain.Damage == Math.Max(0, hpBefore - 4) || g.GameEnded,
                "울림 — 베놈이 받는 피해 +1");
            // 아이덴티티의 뒷면 부스트 카드
            g.SmPlaceBoostOnIdentity("복수");
            Check(g.Active.SmIdentityBoosts.Count == 1, "복수 — 아이덴티티에 뒷면 부스트 카드");
            int moved = g.SmMoveIdentityBoostsToVenom();
            Check(moved >= 0 && g.Active.SmIdentityBoosts.Count == 0, "우리 좀 내버려 둬! — 부스트 카드를 베놈에게");

            // ══════════════════════════════════════════ 5. 미스테리오
            Section("v3.3 — 미스테리오: 환영·거울의 미로 (5)");
            g = NewSetup(ui, "mysterio", Difficulty.Normal, "whispers_of_paranoia", "nova");
            Check(g.Minions.Any(m => m.Def.Code == "27091"), "셋업 — 변화하는 환영이 교전 상태로");
            Check(g.Minions.First(m => m.Def.Code == "27091").EngagedWith == g.Active, "변화하는 환영 — 공개한 플레이어와 교전");
            int handBefore = g.Hand.Count;
            ui.Chooser = p => 0;
            Card top = g.TopEncounter();
            bool intercepted = g.SmMazeOfMirrorsInterrupt(top);
            Check(intercepted && g.Active.FacedownEncounters.Count >= 1, "거울의 미로 — 조우 카드를 뒷면으로 받고 1장 드로우");
            Check(g.Hand.Count == handBefore + 1, "거울의 미로 — 카드 1장", (g.Hand.Count - handBefore).ToString());

            // ══════════════════════════════════════════ 6. 시니스터 식스
            Section("v3.3 — 시니스터 식스: 활성 카운터·매복·탈출 (6)");
            g = NewSetup(ui, "sinister_six", Difficulty.Normal, "", "ironheart");
            Check(g.IsSinisterSix, "시니스터 식스 인식");
            Check(g.CrewVillains.Count == 2, "셋업 — 플레이어 수 + 1명(1인 = 2명)", g.CrewVillains.Count.ToString());
            Check(g.SetAside.Count(c => c.Def.Kind == CardType.Villain) == 4, "셋업 — 따로 놓인 빌런 4명",
                g.SetAside.Count(c => c.Def.Kind == CardType.Villain).ToString());
            Check(g.ActiveCrewVillain == g.Villain, "활성 빌런 = 활성 카운터가 놓인 빌런");
            Check(Game.SmActivationOrder(g.Villain) == g.CrewVillains.Min(v => Game.SmActivationOrder(v)),
                "활성 카운터 — 활성화 순서가 가장 낮은 빌런", Game.SmActivationOrder(g.Villain).ToString());
            // v3.15.9 — 시작 위협 10 + 방해 10×1인 = 20 (원작: Hinder는 시작 위협에 더한다).
            Check(g.SmLightAtTheEnd != null && g.SmLightAtTheEnd.Threat == 20, "끝의 빛 (함정!) — 위협 10 + 방해 10 = 20",
                g.SmLightAtTheEnd != null ? g.SmLightAtTheEnd.Threat.ToString() : "없음");
            string firstName = g.Villain.Def.Ko;
            g.SmMoveActiveCounter("테스트");
            Check(g.Villain.Def.Ko != firstName, "활성 카운터가 다음 빌런으로 이동", g.Villain.Def.Ko);
            // 빌런 격파 — 부가 음모 위협 제거 + 따로 놓기
            int sideBefore = g.SideSchemes.Where(s => s.Def.Code != "27102a").Sum(s => s.Threat);
            g.CrewVillains[0].Damage = g.CrewVillains[0].MaxHp;
            g.SmSinisterSixDefeated(g.CrewVillains[0]);
            Check(g.CrewVillains.Count == 1, "격파 — 남은 빌런 1명");
            Check(g.SetAside.Any(c => c.Def.Kind == CardType.Villain), "격파 — 따로 놓기 목록으로");
            // 매복! — 플레이 영역에 빌런이 없으면 따로 놓인 빌런이 나온다.
            g.CrewVillains.Clear();
            Card amb = g.SmAmbush("테스트");
            Check(amb != null && g.CrewVillains.Count == 1, "매복! — 따로 놓인 빌런을 놓고 활성 카운터");
            // 탈출 — 추격! 면
            g.LightAtTheEndEscaped = true;
            g.SmLightAtTheEndLastThreat(g.SmLightAtTheEnd);
            Check(g.SmLightAtTheEnd.Def.Code == "27102b", "끝의 빛 — 함정!에서 추격!으로 뒤집힘");

            // ══════════════════════════════════════════ 7. 베놈 고블린
            Section("v3.3 — 베놈 고블린: 메인 음모 3장·글라이더 (7)");
            g = NewSetup(ui, "venom_goblin", Difficulty.Normal, "goblin_gear", "spider-ham");
            Check(g.IsVenomGoblin, "베놈 고블린 인식");
            Check(g.SmMains.Count == 3, "셋업 — 메인 음모 3장", g.SmMains.Count.ToString());
            Check(g.MainScheme.Def.Code == "27118a" && g.SmGliderIndex == 1, "셋업 — 글라이더 카운터는 미드타운");
            Check(g.MainSchemeMax == 12, "메인 음모 임계치 — 미드타운 12", g.MainSchemeMax.ToString());
            g.PlaceThreat(g.MainScheme, 3, "테스트");
            // v3.6 — 미드타운 맨해튼 시작 위협 2[per_hero] +3 = 5.
            Check(g.Threat == 5, "메인 음모에 놓는 위협은 글라이더 음모로", g.Threat.ToString());
            g.SmMoveGlider(0, "테스트");
            Check(g.MainScheme.Def.Code == "27117a" && g.Threat == 1, "글라이더 이동 — 로어 맨해튼(시작 위협 1)");
            Check(g.SmMains[1].Threat == 5, "이전 음모의 위협은 카드에 보존", g.SmMains[1].Threat.ToString());
            ui.Chooser = p => 0;
            g.SmSchemeSpecial(0, "테스트");
            Check(g.SmMains[0].Threat >= 1 || g.Threat >= 1, "로어 맨해튼 특수 — 음모 각각에 위협 1");
            // 완료 — 환경 면으로 뒤집힌다.
            g.PlaceThreat(g.MainScheme, g.MainSchemeMax, "테스트");
            Check(g.SmMains.Count == 2, "메인 음모 완료 — 환경 면으로 뒤집혀 3장 중 1장이 환경이 된다",
                g.SmMains.Count.ToString());
            Check(g.SmSymbioteEnvironments().Count == 1, "완료된 음모는 [[심비오트]] 환경");
            Check(!g.GameEnded, "심비오트 환경 1장 — 아직 패배 아님");
            // 하나 더 뒤집히면 2장 → 패배.
            g.SmCompleteMainScheme(0, "테스트");
            Check(g.GameEnded && !g.PlayerWon, "심비오트 환경 2장 — 플레이어 패배");

            // ══════════════════════════════════════════ 8. 고스트 스파이더
            Section("v3.3 — 고스트 스파이더: 어지러운 반사신경·조지 스테이시 (8)");
            g = NewSetup(ui, "sandman", Difficulty.Normal, "down_to_earth", "ghost-spider");
            g.FlipForm();
            g.Identity.Exhausted = true;
            Card ev = g.NewCard("27002");
            ev.Zone = Zone.Discard;
            g.Discard.Add(ev);
            g.SmAfterEventPlayed(ev);
            Check(!g.Identity.Exhausted, "어지러운 반사신경 — 이벤트 난입/반응 뒤 준비");
            Check(g.Active.GhostSpiderReadyUsedThisPhase, "어지러운 반사신경 — 페이즈당 1회");
            Card george = g.NewCard("27007");
            george.Zone = Zone.Play;
            g.Play.Add(george);
            Check(g.GeorgeStacy != null, "조지 스테이시 — 플레이 영역");
            Card ev2 = g.NewCard("27004");
            ev2.Zone = Zone.Hand;
            g.Hand.Add(ev2);
            g.SmAttachEventToGeorgeStacy(ev2, "테스트");
            Check(george.Attachments.Count == 1 && ev2.FaceDown, "조지 스테이시 — 이벤트를 뒷면으로 장착");

            // ══════════════════════════════════════════ 9. 스파이더맨(마일즈)
            Section("v3.3 — 스파이더맨(마일즈): 베놈 블라스트·스파이더 위장 (9)");
            g = NewSetup(ui, "venom", Difficulty.Normal, "down_to_earth", "miles-morales");
            g.FlipForm();
            Card m1 = g.NewCard("01102");
            m1.Zone = Zone.Play;
            g.Minions.Add(m1);
            m1.MaxHp = m1.Def.Hp;
            ui.Chooser = p => 0;
            g.Villain.Status &= ~Status.Tough;
            int vhp = g.Villain.MaxHp - g.Villain.Damage;
            g.SmMilesVenomBlast();
            Check(g.Villain.MaxHp - g.Villain.Damage <= vhp - 2 && g.Villain.Stunned,
                "베놈 블라스트 — 피해 2 · 기절",
                $"dmg {vhp - (g.Villain.MaxHp - g.Villain.Damage)} stun {g.Villain.Stunned}");
            Check(g.Identity.Tough == false, "스파이더 위장 전에는 강인함 없음");
            g.SmMilesCamouflage();
            Check(g.Identity.Tough, "스파이더 위장 — 스파이더맨 강인함");
            // 웹슈터 자원
            g.FlipForm();
            Card ws = g.NewCard("27039");
            ws.Zone = Zone.Play;
            g.Play.Add(ws);
            g.InitEntryCounters(ws);
            Check(ws.Counters == 3, "웹슈터 — 웹 카운터 3", ws.Counters.ToString());

            // ══════════════════════════════════════════ 10. 키워드 동작
            Section("v3.3 — 키워드 동작: 침착·완강·순찰 (10)");
            g = NewSetup(ui, "venom_goblin", Difficulty.Normal, "goblin_gear", "spider-ham");
            Card gob = g.NewCard("27122");
            gob.Zone = Zone.Play;
            g.Minions.Add(gob);
            gob.MaxHp = gob.Def.Hp;
            g.AddStatus(gob, Status.Stunned, "기절");
            Check(!gob.Stunned && gob.StunCards == 1, "침착 — 기절 카드 1장(아직 기절 아님)");
            g.AddStatus(gob, Status.Stunned, "기절");
            Check(gob.Stunned, "침착 — 2장이 모여 기절");
            Card prowler = g.NewCard("27058");
            prowler.Zone = Zone.Play;
            g.Minions.Add(prowler);
            prowler.MaxHp = prowler.Def.Hp;
            g.AddStatus(prowler, Status.Stunned, "기절");
            Check(!prowler.Stunned, "완강 — 기절 상태가 되지 않는다");

            // ══════════════════════════════════════════ 11. 캠페인
            Section("v3.3 — 사악한 동기 캠페인: 평판·사회봉사·S.H.I.E.L.D. 기술 (11)");
            var progress = Progress.CreateNew();
            progress.Data.UnlockedScenarios.Add("sandman");
            progress.Data.UnlockedHeroes.Add("ghost-spider");
            progress.Data.UnlockedHeroes.Add("miles-morales");
            g = new Game(ui, 77);
            g.Progress = progress;
            g.NewGame(new GameSetup("sandman", Difficulty.Normal, "down_to_earth", "ghost-spider"));
            Check(g.IsSmCampaign, "캠페인 시나리오로 인식");
            Check(g.SmBadPublicity != null && g.SmBadPublicity.Counters == 2, "셋업 — 공개적 분노(표준) 악명 카운터 2",
                g.SmBadPublicity != null ? g.SmBadPublicity.Counters.ToString() : "없음");
            Check(g.EncounterDeck.Any(c => c.Def.Code == "27175"), "셋업 — 비방 캠페인을 조우 덱에");
            Check(g.SmCommunityServiceCode != null, "셋업 — 사회봉사 부가 음모 1장", g.SmCommunityServiceCode);
            // 웨이브5 검수 — S.H.I.E.L.D. 기술은 평판 1 노드 기록 후 다음 셋업부터 나온다.
            // 평판 0인 시나리오 #1 셋업에는 플레이 영역에 없어야 한다(원작).
            Check(!g.Play.Any(c => c.Def.Code.EndsWith("a") && c.Def.Code.StartsWith("2718")),
                "셋업 — 평판 0 시나리오 #1에는 S.H.I.E.L.D. 기술 없음");
            // 승리 — 평판 조건
            List<string> conds, lastOnes;
            string community;
            int nightmare;
            List<int> partyHp;
            int rep = g.SmEarnedReputation(out conds, out community, out nightmare, out lastOnes, out partyHp);
            Check(rep >= 3, "평판 — 조건(하수인·부가 음모·위협·가속·쓰러짐)을 계산", rep.ToString());
            var scSand = CardDatabase.Scenario("sandman");
            SmVictory sv = progress.ApplySmVictory("ghost-spider", scSand, rep, conds, null, -1, null, null, partyHp);
            Check(sv.Applied && sv.Stage == 1, "캠페인 1단계 기록");
            Check(progress.SmOf("ghost-spider").Reputation == rep, "평판 저장");
            Check(!progress.IsSmScenarioOpen("ghost-spider", CardDatabase.Scenario("mysterio")), "미스테리오는 아직 잠김");
            progress.ApplySmVictory("ghost-spider", CardDatabase.Scenario("venom"), 2, new List<string>(), "27176", 3, null, null, partyHp);
            Check(progress.IsSmScenarioOpen("ghost-spider", CardDatabase.Scenario("mysterio")), "베놈 클리어 → 미스테리오 열림");
            Check(progress.SmOf("ghost-spider").CommunityService.Contains("27176"), "사회봉사 기록");
            Check(progress.SmOf("ghost-spider").WakingNightmare == 3, "악몽(환영 수) 기록");
            // 저장/불러오기
            string tmp = Path.Combine(Path.GetTempPath(), "sm_progress_test.json");
            ProgressStore.Save(progress, tmp);
            Progress loaded = ProgressStore.Load(tmp);
            Check(loaded.SmOf("ghost-spider").Stage == 2, "저장 — 단계 유지", loaded.SmOf("ghost-spider").Stage.ToString());
            Check(loaded.SmOf("ghost-spider").Reputation == rep + 2, "저장 — 평판 유지");
            // 웨이브5 검수 — 기술 선택은 평판 1 노드를 넘은 승리 기록/다음 셋업 보정에서 기록된다.
            // ApplySmVictory 직접 호출 경로는 노드 기록을 거치지 않으므로 여기서는 아직 비어 있을 수 있다.
            try { File.Delete(tmp); } catch { }
            // 미스테리오 캠페인 셋업 — 베놈 동료·밀고자
            g = new Game(ui, 77);
            g.Progress = progress;
            g.NewGame(new GameSetup("mysterio", Difficulty.Normal, "whispers_of_paranoia", "ghost-spider"));
            Check(g.Play.Any(c => c.Def.Code == "27190"), "미스테리오 셋업 — 베놈 동료가 첫 번째 플레이어 조종으로");
            Check(g.EncounterDeck.Any(c => c.Def.Code == "27181"), "미스테리오 셋업 — 밀고자는 맞는다");
            Check(progress.SmOf("ghost-spider").ShieldTech.Count >= 1
                && g.Play.Any(c => c.Def.Code.EndsWith("a") && c.Def.Code.StartsWith("2718")),
                "미스테리오 셋업 — 평판 1 노드 S.H.I.E.L.D. 기술 기록·배치");

            // ══════════════════════════════════════════ 12. 1인 스모크
            Section("v3.3 — 1인 스모크: 사악한 동기 5시나리오 (12)");
            ui.Chooser = p => 0;
            foreach (string sc in new[] { "sandman", "venom", "mysterio", "sinister_six", "venom_goblin" })
            {
                bool ok = true;
                for (int seed = 0; seed < 3; seed++) ok &= SmokePlay(sc, "ghost-spider", seed);
                Check(ok, $"{sc} / ghost-spider — 3시드 0예외");
            }

            ui.Chooser = p => 0;   // 공유 StubUi — 다음 테스트가 쓸 수 있게 기본 선택으로 되돌린다(null이면 NRE)
        }
    }
}
