using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// Wave 11 구간 C — Fear No Evil 시나리오 뒷부분 + 캠페인 + 모듈러(60121~60210).
    /// 실행은 사용자 몫(빌드/테스트 미실행 규칙) — 등록·수치·셋업·핵심 헬퍼만 확인한다.
    /// Program 등록: V316Wave113(ui); 한 줄 추가 필요(중앙 병합 담당).
    /// 전제: tools/wave11_60c_fragment.json이 cards.json에 병합되고, 구간 B의
    /// [[부하]] 빌런(60065~60120)이 등록되고, Wave113.cs 머리말의 공용 훅이 연결된 상태.
    /// </summary>
    public static partial class Program
    {
        private static void V316Wave113(StubUi ui)
        {
            Section("Wave 11 구간 C — Fear No Evil 뒷부분 + 캠페인 + 모듈러");

            // 111면 등록(60121a~60210b)
            string[] must =
            {
                "60121a", "60121b", "60122", "60123", "60124", "60125", "60126", "60127",
                "60128a", "60128b", "60129a", "60129b", "60130", "60131", "60132", "60133",
                "60134a", "60134b", "60135a", "60135b", "60136a", "60136b", "60137a", "60137b",
                "60138a", "60138b", "60139", "60140", "60141", "60142a", "60142b", "60143",
                "60144", "60145", "60146", "60147", "60148", "60149", "60150", "60151a",
                "60151b", "60152", "60153", "60154", "60155", "60156", "60157", "60158",
                "60159a", "60159b", "60160a", "60160b", "60161a", "60161b", "60162a", "60162b",
                "60163a", "60163b", "60164", "60165", "60166", "60167", "60168", "60169",
                "60170", "60171", "60172", "60173", "60174", "60175", "60176", "60177",
                "60178", "60179", "60180", "60181", "60182", "60183", "60184", "60185",
                "60186", "60187", "60188", "60189", "60190", "60191", "60192", "60193",
                "60194", "60195", "60196", "60197", "60198", "60199", "60200", "60201",
                "60202", "60203", "60204", "60205a", "60205b", "60206a", "60206b", "60207a",
                "60207b", "60208a", "60208b", "60209a", "60209b", "60210a", "60210b",
            };
            int missing = must.Count(c => !CardDatabase.All.ContainsKey(c));
            Check(missing == 0 && must.Length == 111, "Fear No Evil 뒷부분 111면 등록", "없는 코드 " + missing);

            // 킹핀·메인 음모 수치(MarvelCDB·이미지 대조, HP는 인당)
            Check(CardDatabase.Get("60159a").Hp == 25 && CardDatabase.Get("60159a").Sch == 2 &&
                  CardDatabase.Get("60159b").Atk == 2 && CardDatabase.Get("60160a").Hp == 28 &&
                  CardDatabase.Get("60160b").Sch == 3 && CardDatabase.Get("60160b").Atk == 3,
                "킹핀 A1 HP25·암약2 / A2 공격2 / B1 HP28 / B2 암약3·공격3");
            Check(CardDatabase.Get("60121b").Threat == 9 && CardDatabase.Get("60121b").BaseThreat == 1 &&
                  CardDatabase.Get("60128b").Threat == 9 && CardDatabase.Get("60128b").Esc == 2 &&
                  CardDatabase.Get("60142b").Threat == 11 && CardDatabase.Get("60151b").Threat == 9 &&
                  CardDatabase.Get("60161b").Threat == 11 && CardDatabase.Get("60161b").BaseThreat == 3 &&
                  CardDatabase.Get("60162b").Threat == 7,
                "메인 음모 목표 위협 미술관9·도주9(esc2)·래프트11·인쇄9·킹의 도박수11·최종 국면7");
            // 인당 시작 위협 부가 음모 4장 + 고정 시작 위협(방해 별도) 5장
            Check(CardDatabase.Get("60173").BaseThreat == 2 && CardDatabase.Get("60174").BaseThreat == 3 &&
                  CardDatabase.Get("60199").BaseThreat == 3 && CardDatabase.Get("60204").BaseThreat == 3,
                "인당 시작 위협: 킹핀의 영향력2 · 조직 범죄3 · 암살 명단3 · 츄리닝 마피아3");
            Check(CardDatabase.Get("60131").BaseThreat == 2 && CardDatabase.Get("60157").BaseThreat == 6 &&
                  CardDatabase.Get("60180").BaseThreat == 1 && CardDatabase.Get("60185").BaseThreat == 3 &&
                  CardDatabase.Get("60189").BaseThreat == 2,
                "고정 시작 위협: 접힌 탱크로리2 · 단독 인터뷰6 · 붕괴하는 다리1 · 경찰 저지선3 · 교통 체증2");
            Check(CardDatabase.Get("60129a").Ko == "선두" &&
                  CardDatabase.Get("60204").Ko == "츄리닝 마피아" &&
                  CardDatabase.Get("60210a").Ko.Contains("메리 워커") &&
                  CardDatabase.Get("60142b").Ko.Contains("래프트 탈옥"), "확정 한글명");
            Check(Game.W113CampaignEnvCode("art_museum_heist") == "60205a" &&
                  Game.W113CampaignEnvCode("stop_the_presses") == "60209a" &&
                  Game.W113CampaignEnvCode("kingpin") == null, "캠페인 환경 코드 대응");

            // 미술관 강도 셋업: [[미술품]] 1장 빌런 장착, 에스컬레이션 X = 미술품 수+1
            Game g = NewSetup(ui, "art_museum_heist", Difficulty.Normal, "cops", "spider-man");
            ui.Chooser = p => 0;
            Check(g.Villain != null && g.W113ArtOn(g.Villain).Count == 1, "미술관 셋업: 미술품 1장 빌런 장착");
            Check(g.W113EscalationX() == 2, "미술관 에스컬레이션 X = 미술품 1 + 1");
            Check(g.CurrentEscalationTotal == 2, "미술관 1인 에스컬레이션 총량 = X 2",
                "total=" + g.CurrentEscalationTotal);

            // 시나리오 구성 전수조사 구간13 — 60121b 가속 '+X'는 인당 아이콘이 없는
            // 고정 총량이다. 2인전에서도 미술품 1장 기준 2만 놓아야 한다(4 아님).
            Game gArtDuo = NewDuo(ui, "art_museum_heist", Difficulty.Normal, "cops",
                "spider-man", "captain-marvel");
            Check(gArtDuo.PlayerCount == 2 && gArtDuo.W113ArtOn(gArtDuo.Villain).Count == 1 &&
                  gArtDuo.CurrentEscalation == 2 && gArtDuo.CurrentEscalationTotal == 2,
                "미술관 2인 에스컬레이션 총량 = X 2 (인원 곱셈 없음)",
                "esc=" + gArtDuo.CurrentEscalation + " total=" + gArtDuo.CurrentEscalationTotal);
            Check(gArtDuo.CurrentEscalationNote.Contains("미술품+1"),
                "미술관 에스컬레이션 표시 문구", gArtDuo.CurrentEscalationNote);

            // 시나리오 구성 전수조사 구간13 — 캠페인 진행 마크 위협은 시작 위협에
            // 덮이지 않고 더해진다. 표준 1인: 시작 1 + 마크 2×1 = 3.
            // 전문가 2인: 시작 1×2 + 마크 2×2 = 6.
            Game NewArtCampaign(Difficulty diff, int marks, bool duo)
            {
                var progress = Progress.CreateNew();
                progress.AutoSave = false;
                foreach (string key in Progress.FneScenarioKeys)
                    if (!progress.Data.UnlockedScenarios.Contains(key))
                        progress.Data.UnlockedScenarios.Add(key);
                foreach (string hero in new[] { "spider-man", "captain-marvel" })
                    if (!progress.Data.UnlockedHeroes.Contains(hero))
                        progress.Data.UnlockedHeroes.Add(hero);
                FneCampaign camp = progress.FneOf("spider-man");
                camp.InitialProgressionDone = true;
                camp.ProgressMarks["art_museum_heist"] = marks;
                camp.VillainByScenario["art_museum_heist"] = "hammerhead";
                var setup = new GameSetup("art_museum_heist", diff, "cops", "spider-man");
                if (duo) { setup.PlayerCount = 2; setup.HeroKey2 = "captain-marvel"; }
                ui.Chooser = p => p.Mode == ChoiceMode.Interrupt && p.Cancelable ? -1 : 0;
                var game = new Game(ui, 13013) { Progress = progress };
                game.NewGame(setup);
                return game;
            }
            Game gArtCamp = NewArtCampaign(Difficulty.Normal, 2, false);
            Check(gArtCamp.MainScheme != null && gArtCamp.MainScheme.Threat == 3 &&
                  gArtCamp.Threat == 3,
                "미술관 캠페인 표준 1인: 시작 위협 1 + 진행 마크 위협 2 = 3",
                "scheme=" + (gArtCamp.MainScheme?.Threat.ToString() ?? "null") +
                " mirror=" + gArtCamp.Threat);
            Game gArtCampExpert = NewArtCampaign(Difficulty.Expert, 2, true);
            Check(gArtCampExpert.PlayerCount == 2 && gArtCampExpert.MainScheme != null &&
                  gArtCampExpert.MainScheme.Threat == 6 && gArtCampExpert.Threat == 6,
                "미술관 캠페인 전문가 2인: 시작 위협 2 + 진행 마크 위협 4 = 6",
                "scheme=" + (gArtCampExpert.MainScheme?.Threat.ToString() ?? "null") +
                " mirror=" + gArtCampExpert.Threat);
            // 지연분은 한 번만 적용된다(재호출해도 늘지 않음).
            gArtCampExpert.W113ApplyPendingCampaignThreat();
            Check(gArtCampExpert.MainScheme.Threat == 6,
                "미술관 캠페인 진행 위협 지연분 멱등", "threat=" + gArtCampExpert.MainScheme.Threat);

            // 도주 셋업: 속도 카운터 1개(일반), 선두 빌런 장착
            Game g2 = NewSetup(ui, "the_getaway", Difficulty.Normal, "drive", "spider-man");
            ui.Chooser = p => 0;
            Check(g2.MainScheme != null && g2.MainScheme.Counters == 1, "도주 셋업: 속도 카운터 1개");
            Check(g2.Villain != null &&
                  g2.Villain.Attachments.Any(a => a.Def.Code == "60129a"), "도주 셋업: 선두 장착");

            // 보호비 갈취 셋업: 플레이어별 메인 음모(1인 1장), 나머지는 따로 빼 둠
            Game g3 = NewSetup(ui, "protection_racket", Difficulty.Normal, "disasters", "spider-man");
            ui.Chooser = p => 0;
            Check(g3.W113ProtectionSchemes.Count == g3.PlayerCount, "보호비 셋업: 플레이어별 메인 음모");
            Check(g3.W113SetAsideSchemes.Count == 5 - g3.PlayerCount, "보호비 셋업: 남은 음모 따로 빼 둠");
            Check(g3.MainScheme == g3.W113ProtectionSchemes[0], "보호비: MainScheme은 첫 플레이어 음모와 동기화");

            // 시나리오 구성 전수조사 구간12 — 보호비 갈취 캠페인 진행 마크 위협.
            // 시작 위협 0이라 시작 위협 대입(V36PlaceMainSchemeStartThreat, t<=0이면
            // 건너뜀)에 덮이지 않고, 룰북대로 각 메인 음모마다 놓인다.
            // 표준 1인 마크 2개 = 음모에 2, 전문가 2인 마크 2개 = 각 음모에 4.
            Game NewProtectionCampaign(Difficulty diff, int marks, bool duo)
            {
                var progress = Progress.CreateNew();
                progress.AutoSave = false;
                foreach (string key in Progress.FneScenarioKeys)
                    if (!progress.Data.UnlockedScenarios.Contains(key))
                        progress.Data.UnlockedScenarios.Add(key);
                foreach (string hero in new[] { "spider-man", "captain-marvel" })
                    if (!progress.Data.UnlockedHeroes.Contains(hero))
                        progress.Data.UnlockedHeroes.Add(hero);
                FneCampaign camp = progress.FneOf("spider-man");
                camp.InitialProgressionDone = true;
                camp.ProgressMarks["protection_racket"] = marks;
                camp.VillainByScenario["protection_racket"] = "hammerhead";
                var setup = new GameSetup("protection_racket", diff, "disasters", "spider-man");
                if (duo) { setup.PlayerCount = 2; setup.HeroKey2 = "captain-marvel"; }
                ui.Chooser = p => p.Mode == ChoiceMode.Interrupt && p.Cancelable ? -1 : 0;
                var game = new Game(ui, 12060) { Progress = progress };
                game.NewGame(setup);
                return game;
            }
            Game gProtCamp = NewProtectionCampaign(Difficulty.Normal, 2, false);
            Check(gProtCamp.W113ProtectionSchemes.Count == 1 &&
                  gProtCamp.W113ProtectionSchemes[0].Threat == 2,
                "보호비 캠페인 표준 1인: 진행 마크 위협 2 (시작 위협 0에 덮이지 않음)",
                "threat=" + gProtCamp.W113ProtectionSchemes[0].Threat);
            Game gProtCampExpert = NewProtectionCampaign(Difficulty.Expert, 2, true);
            Check(gProtCampExpert.W113ProtectionSchemes.Count == 2 &&
                  gProtCampExpert.W113ProtectionSchemes.All(s => s.Threat == 4),
                "보호비 캠페인 전문가 2인: 각 메인 음모에 진행 마크 위협 4",
                "threats=" + string.Join(",", gProtCampExpert.W113ProtectionSchemes.Select(s => s.Threat)));

            // 래프트 탈옥 셋업: 마스터 키 빌런 장착
            Game g4 = NewSetup(ui, "raft_breakout", Difficulty.Normal, "the_owl", "spider-man");
            ui.Chooser = p => 0;
            Check(g4.Villain != null &&
                  g4.Villain.Attachments.Any(a => a.Def.Code == "60143"), "래프트 셋업: 마스터 키 장착");

            // 인쇄를 멈춰라! 셋업: 데일리 뷰글 환경 + 플레이어마다 서포트 1장(체력 카운터 3)
            Game g5 = NewSetup(ui, "stop_the_presses", Difficulty.Normal, "tombstone", "spider-man");
            ui.Chooser = p => 0;
            Check(g5.W113EnvInPlay("60152") != null, "인쇄 셋업: 데일리 뷰글 환경 배치");
            Check(g5.Play.Any(c => new[] { "60153", "60154", "60155", "60156" }.Contains(c.Def.Code) &&
                  c.Counters == 3), "인쇄 셋업: 데일리 뷰글 서포트 체력 카운터 3");

            // 킹핀 셋업: A1 시작·1면 피해 면역, 스탠다드 세트 제거
            Game g6 = NewSetup(ui, "kingpin", Difficulty.Normal, "tracksuit_mafia", "spider-man");
            ui.Chooser = p => 0;
            Check(g6.Villain != null && g6.Villain.Def.Code == "60159a", "킹핀 (A1) 시작");
            Check(g6.W113DamageImmune(g6.Villain), "킹핀 1면: 피해 면역");
            Check(!g6.EncounterDeck.Any(c => c.Def != null && c.Def.Set == "standard"),
                "킹핀 셋업: 스탠다드 세트 제거");
            Check(g6.CurrentVillainStages().SequenceEqual(new[] { "60159a", "60159b" }),
                "킹핀 단계 목록 A1→A2");

            Audit62Protection(ui);
        }
        // ────────────────────────────────────────── 구간62 보호비 갈취 클러스터
        // E1·E2·E10·E11·E12·E13·E14·E15·P7 회귀 테스트.
        internal static void Audit62Protection(StubUi ui)
        {
            Section("구간62 — 보호비 갈취 클러스터 (E1·E2·E10·E11·E12·E13·E14·E15·P7)");
            Func<ChoicePrompt, int> chooser = p =>
                p.Title == "방어 선택" ? p.IndexOfTag("none")
                : p.Mode == ChoiceMode.Interrupt && p.Cancelable ? -1 : 0;
            ui.Chooser = chooser;

            Card SetScheme(Game g, int idx, string code)
            {
                Card s = g.NewCard(code);
                s.Zone = Zone.Play;
                s.Owner = g.Players[idx];
                s.Threat = 0;
                g.W113ProtectionSchemes[idx] = s;
                if (idx == 0) { g.MainScheme = s; g.Threat = 0; }
                return s;
            }
            Card PutAlly(Game g, PlayerState owner, string code)
            {
                Card a = g.NewCard(code);
                a.Zone = Zone.Play;
                a.Owner = owner;
                a.MaxHp = a.Def.Hp > 0 ? a.Def.Hp : 3;
                owner.Play.Add(a);
                return a;
            }

            // E1 — 위협 정본 일원화: 배치·동기화·제거·완료
            {
                Game g = NewSetup(ui, "protection_racket", Difficulty.Normal, "disasters", "spider-man");
                ui.Chooser = chooser;
                Card s = g.W113ProtectionSchemes[0];
                g.PlaceThreat(s, 3, "테스트");
                Check(s.Threat == 3 && g.Threat == 3, "E1 위협 배치 후 음모·거울 모두 3",
                    $"scheme={s.Threat} mirror={g.Threat}");
                g.W113SyncProtectionThreat();
                Check(s.Threat == 3 && g.Threat == 3, "E1 Sync가 위협을 0으로 덮지 않음");
                g.RemoveThreat(s, 1, "테스트");
                Check(s.Threat == 2 && g.Threat == 2, "E1 위협 제거도 음모 정본 기준",
                    $"scheme={s.Threat} mirror={g.Threat}");
                g.W113PlaceThreatOnMain(2, "테스트", g.Players[0]);
                Check(s.Threat == 4 && g.Threat == 4, "E1 W113PlaceThreatOnMain 누적 유지");
            }
            {
                Game g = NewSetup(ui, "protection_racket", Difficulty.Normal, "disasters", "spider-man");
                ui.Chooser = chooser;
                Card s = g.W113ProtectionSchemes[0];
                s.Threat = 9; g.Threat = 9;
                g.PlaceThreat(s, 1, "테스트");
                Check(g.GameEnded && s.Threat == 10, "E1 위협 10 도달 시 완료 패배",
                    $"ended={g.GameEnded} threat={s.Threat}");
            }
            // E1 — 1B 강제 반응들의 위협이 실제로 쌓인다 (60134b·60135b·60137b)
            {
                Game g = NewSetup(ui, "protection_racket", Difficulty.Normal, "disasters", "spider-man");
                ui.Chooser = chooser;
                Card s = SetScheme(g, 0, "60134b");
                int villainDmg = g.Villain.Damage;
                g.W113AfterEnemyAttack(g.Villain);
                Check(s.Threat == 1 && g.Villain.Damage == villainDmg + 1,
                    "E1 보데가(60134b) 공격자 피해1+위협1", $"threat={s.Threat}");
            }
            {
                Game g = NewSetup(ui, "protection_racket", Difficulty.Normal, "disasters", "spider-man");
                ui.Chooser = chooser;
                Card s = SetScheme(g, 0, "60135b");
                Card ally = PutAlly(g, g.Players[0], "01020");
                ally.Damage = ally.MaxHp - 1;
                g.DealDamage(ally, 3, false, "테스트");
                Check(s.Threat == 2, "E1 도자기 가게(60135b) 초과 피해 2만큼 위협",
                    $"threat={s.Threat}");
            }
            {
                Game g = NewSetup(ui, "protection_racket", Difficulty.Normal, "disasters", "spider-man");
                ui.Chooser = chooser;
                Card s = SetScheme(g, 0, "60137b");
                Card up = g.NewCard("01023");
                up.Zone = Zone.Play; up.Owner = g.Players[0];
                g.Players[0].Play.Add(up);
                g.W113AfterAttachmentOrUpgradeEntersPlay(up);
                Check(s.Threat == 1, "E1 전당포(60137b) 업그레이드 진입 위협1",
                    $"threat={s.Threat}");
            }

            // E2 — 가게 주인 조우 공개 시 동료 진입 + 쇄도 1회
            {
                Game g = NewSetup(ui, "protection_racket", Difficulty.Normal, "disasters", "spider-man");
                ui.Chooser = chooser;
                Card shop = g.NewCard("60139");
                shop.Zone = Zone.EncounterDeck;
                g.EncounterDeck.Insert(0, shop);
                int facedown0 = g.Players[0].FacedownEncounters.Count;
                g.RevealEncounterCard("테스트");
                Check(g.Players[0].Play.Contains(shop) && shop.MaxHp == shop.Def.Hp,
                    "E2 가게 주인(60139) 공개 시 동료로 진입");
                Check(g.Players[0].FacedownEncounters.Count == facedown0 + 1,
                    "E2 가게 주인 쇄도 정확히 1장",
                    $"facedown {facedown0}->{g.Players[0].FacedownEncounters.Count}");
                Check(!g.EncounterDiscard.Contains(shop), "E2 가게 주인이 조우 버린 더미로 가지 않음");
            }

            // E10 — 빨래널기: 하수인 입장·카드 효과 동료 입장
            {
                Game g = NewSetup(ui, "protection_racket", Difficulty.Normal, "disasters", "spider-man");
                ui.Chooser = chooser;
                Card s = SetScheme(g, 0, "60136b");
                Card minion = g.NewCard("60140");
                g.PutMinion(minion, false);
                Check(minion.Damage == 1 && s.Threat == 1,
                    "E10 빨래널기(60136b) 하수인 입장 피해1+위협1",
                    $"dmg={minion.Damage} threat={s.Threat}");
                Card shop = g.NewCard("60139");
                g.W113ShopProprietorRevealed(shop);
                Check(shop.Damage == 1 && s.Threat == 2,
                    "E10 빨래널기 카드 효과 동료(60139) 입장 피해1+위협1",
                    $"dmg={shop.Damage} threat={s.Threat}");
            }

            // E11 — 피자 한 조각: 하수인 격파자·빌런 격파
            {
                Game g = NewSetup(ui, "protection_racket", Difficulty.Normal, "disasters", "spider-man");
                ui.Chooser = chooser;
                Card s = SetScheme(g, 0, "60138b");
                Card minion = g.NewCard("60140");
                g.PutMinion(minion, false);
                minion.Damage = 2;
                Card ally = PutAlly(g, g.Players[0], "01020");
                g.W113AfterCharacterDefeated(minion, ally);
                Check(minion.Damage == 1 && s.Threat == 1,
                    "E11 피자(60138b) 하수인 격파자 치료1+위협1",
                    $"dmg={minion.Damage} threat={s.Threat}");
            }
            {
                Game g = NewSetup(ui, "protection_racket", Difficulty.Normal, "disasters", "spider-man");
                ui.Chooser = chooser;
                Card s = SetScheme(g, 0, "60138b");
                g.Identity.Damage = 2;
                g.GmwCurrentStrikeAttacker = g.Identity;
                int stage0 = g.VillainStage;
                g.VillainDefeated();
                Check(g.Identity.Damage == 1 && s.Threat == 1 && g.VillainStage == stage0 + 1,
                    "E11 피자(60138b) 빌런 격파(단계 전환) 치료1+위협1",
                    $"dmg={g.Identity.Damage} threat={s.Threat} stage={g.VillainStage}");
                g.GmwCurrentStrikeAttacker = null;
            }

            // E12 — 맨불 본체·★부스트 초과 피해 위협
            {
                Game g = NewSetup(ui, "protection_racket", Difficulty.Normal, "disasters", "spider-man");
                ui.Chooser = chooser;
                Card s = SetScheme(g, 0, "60137b");
                Card manBull = g.NewCard("60140");
                g.PutMinion(manBull, false);
                Card ally = PutAlly(g, g.Players[0], "01020");
                ally.Damage = ally.MaxHp - 1;   // 남은 체력 1, 공격 4 → 초과 3
                g.AttackPlayer(4, false, false, "맨불", true, manBull, ally);
                Check(s.Threat == 3, "E12 맨불(60140) 공격 초과 피해 3만큼 위협",
                    $"threat={s.Threat}");
            }
            {
                Game g = NewSetup(ui, "protection_racket", Difficulty.Normal, "disasters", "spider-man");
                ui.Chooser = chooser;
                Card s = SetScheme(g, 0, "60137b");
                Card ally = PutAlly(g, g.Players[0], "01020");
                ally.Damage = ally.MaxHp - 1;
                g.AttackPlayer(4, false, false, "빌런", true, g.Villain, ally);
                Check(s.Threat == 0, "E12 맨불 부스트 전에는 위협 없음", $"threat={s.Threat}");
                g.LastBoostKind = BoostKind.Attack;
                g.BoostActivatingEnemy = g.Villain;
                g.W113Boost(g.NewCard("60140"), true);
                Check(s.Threat == 3, "E12 맨불 ★부스트 초과 피해 3만큼 위협",
                    $"threat={s.Threat}");
            }

            // E13·E14·E15 — 2인 보호비 갈취
            {
                Game g = NewDuo(ui, "protection_racket", Difficulty.Normal, "disasters",
                    "spider-man", "captain-marvel");
                ui.Chooser = chooser;
                Check(g.W113ProtectionSchemes.Count == 2, "E13 2인 플레이어별 메인 음모 2장");
                Card s1 = g.W113ProtectionSchemes[0];
                Card s2 = g.W113ProtectionSchemes[1];
                s1.Threat = 0; s2.Threat = 0; g.Threat = 0;

                Card judge = g.NewCard("60102");
                judge.Zone = Zone.Play; judge.MaxHp = judge.Def.Hp;
                judge.EngagedWith = g.Players[1];
                g.Minions.Add(judge);
                g.W112MinionDefeated(judge);
                Check(s2.Threat == 3 && s1.Threat == 0,
                    "E13 판사(60102) p2 영역 격파 → p2 음모 +3",
                    $"p1={s1.Threat} p2={s2.Threat}");

                Card serve = g.NewCard("60107");
                serve.Zone = Zone.Play; serve.Owner = g.Players[1]; serve.Counters = 3;
                g.Players[1].Play.Add(serve);
                using (g.As(g.Players[1])) g.W112CardAction(serve);
                Check(s2.Threat == 5 && s1.Threat == 0,
                    "E13 섬겨라(60107) p2 의무 → p2 음모 +2",
                    $"p1={s1.Threat} p2={s2.Threat}");

                Card chameleon = g.NewCard("60091");
                chameleon.Zone = Zone.Play; chameleon.MaxHp = chameleon.Def.Hp;
                chameleon.EngagedWith = g.Players[1];
                g.Minions.Add(chameleon);
                int s2Before = s2.Threat;
                g.W112MinionRevealed(chameleon);
                Check(s2.Threat > s2Before && s1.Threat == 0,
                    "E13 카멜레온(60091) p2 앞 공개 암약 → p2 음모",
                    $"p1={s1.Threat} p2={s2Before}->{s2.Threat}");

                g.MainScheme.Counters = 1;   // 속도 카운터 1개 상황 재현
                s2Before = s2.Threat;
                using (g.As(g.Players[1])) g.W113Treachery(g.NewCard("60132"));
                Check(s2.Threat == s2Before + 1 && s1.Threat == 0,
                    "E13 불타는 바퀴(60132) p2 공개 → p2 음모 +1",
                    $"p1={s1.Threat} p2={s2Before}->{s2.Threat}");

                s2Before = s2.Threat;
                using (g.As(g.Players[1]))
                    g.PlaceThreat(g.MainScheme, 2, "빌런 암약", activationThreat: true,
                        sourceCharacter: g.Villain);
                Check(s2.Threat == s2Before + 2 && s1.Threat == 0,
                    "E13 계열 빌런 암약 위협은 활성화 대상 플레이어 음모에",
                    $"p1={s1.Threat} p2={s2Before}->{s2.Threat}");
            }
            {
                Game g = NewDuo(ui, "protection_racket", Difficulty.Normal, "disasters",
                    "spider-man", "captain-marvel");
                ui.Chooser = chooser;
                BothHeroes(g);
                g.SideSchemes.Clear();
                g.Minions.Clear();
                foreach (Card s in g.W113ProtectionSchemes) s.Threat = 0;
                g.Threat = 0;
                g.MainAccel = 1;   // 가속 토큰 1개
                g.EncounterDeck.Clear();
                for (int i = 0; i < 12; i++)
                {
                    Card c = g.NewCard("01109");
                    c.Zone = Zone.EncounterDeck;
                    g.EncounterDeck.Add(c);
                }
                if (g.Villain != null) g.Villain.Status |= Status.Stunned;
                g.RunVillainPhase();
                Check(g.W113ProtectionSchemes.All(s => s.Threat >= 2),
                    "E14 빌런 페이즈 1단계 에스컬레이션1+가속1이 각 음모에",
                    string.Join(",", g.W113ProtectionSchemes.Select(s => s.Threat)));
            }
            {
                Game g = NewDuo(ui, "protection_racket", Difficulty.Normal, "disasters",
                    "spider-man", "captain-marvel");
                ui.Chooser = chooser;
                g.DefeatPlayer(g.Players[1], "테스트");
                Check(g.GameEnded, "E15 보호비 갈취 플레이어 탈락 시 패배");
            }

            // P7 — 재판지 변경: 이전 음모 장착물 버리기 + 위협 유지
            {
                Game g = NewSetup(ui, "protection_racket", Difficulty.Normal, "disasters", "spider-man");
                ui.Chooser = chooser;
                Card s = g.W113ProtectionSchemes[0];
                s.Threat = 4; g.Threat = 4;
                Card att = g.NewCard("01023");
                att.Zone = Zone.Play; att.Owner = g.Players[0]; att.Host = s;
                s.Attachments.Add(att);
                g.Players[0].Play.Add(att);
                g.W113ChangeOfVenue(g.Players[0], "재판지 변경");
                Card next = g.W113ProtectionSchemes[0];
                Check(next != s && next.Threat == 4 && g.Threat == 4,
                    "P7 재판지 변경(60141) 위협 4 유지",
                    $"next={next.Def.Code} threat={next.Threat}");
                Check(s.Attachments.Count == 0 && !g.Players[0].Play.Contains(att) &&
                      g.Players[0].Discard.Contains(att),
                    "P7 재판지 변경 이전 음모 장착물 버리기");
            }
            ui.Chooser = p => 0;
        }
    }
}
