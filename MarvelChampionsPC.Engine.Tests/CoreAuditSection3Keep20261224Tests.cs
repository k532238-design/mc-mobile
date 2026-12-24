using System;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// 2026-12-24 코어 구간 3 전수조사 후속 킵 수정 회귀 테스트.
    /// 울트론의 분노·급강하 습격·전기 채찍·허를 찔림·마담 하이드라·대혼란/무리 공격·
    /// 비브라늄 아머·울트론 드론·악의 지배자들·휠윈드·번역 데이터.
    /// </summary>
    public static partial class Program
    {
        private static void CoreAuditSection3Keep20261224(StubUi ui)
        {
            Section("코어 전수조사 구간3 후속 킵 (2026-12-24)");

            // 1. 울트론의 분노 — 음모 진행 시에도 실제 놓인 위협만큼만 버린다
            {
                Game g = NewSetup(ui, "ultron", Difficulty.Normal, "under_attack", "spider-man");
                g.Form = Form.AlterEgo; g.Hand.Clear();
                // 메인 음모를 완료 직전으로: 암약 1로 진행되면 위협이 다음 단계 시작값으로 바뀐다.
                g.Threat = Math.Max(0, g.MainSchemeMax - 1);
                g.EncounterDeck.Clear();
                for (int i = 0; i < 8; i++) { Card f = g.NewCard("01098"); f.Zone = Zone.EncounterDeck; g.EncounterDeck.Add(f); }   // 부스트 0
                int deck = g.Deck.Count;
                ui.Chooser = p => 0;
                g.ResolveEncounter(g.NewCard("01145"));
                Check(g.LastActivationMeasure.ThreatPlaced == 1 && g.Deck.Count == deck - 2,   // 버리기 1 + 2A 드론 1
                    "울트론의 분노: 음모 진행 시에도 놓인 위협만큼만 버림",
                    "deck " + deck + "→" + g.Deck.Count + " threat=" + g.Threat + " placed=" + g.LastActivationMeasure.ThreatPlaced + " scheme=" + g.MainScheme.Def.Code + " villainSch=" + g.VillainScheme);
            }

            // 2. 급강하 습격 — 일상 형태에서는 기절 없음, 히어로 형태에서는 기절
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
                g.Form = Form.AlterEgo; g.Hand.Clear(); g.Minions.Clear();
                ui.Chooser = p => 0;
                g.ResolveEncounter(g.NewCard("01168"));
                Check(!g.Identity.Stunned, "급강하 습격: 일상 형태에서는 기절 안 걸림");
                g.Form = Form.Hero;
                g.ResolveEncounter(g.NewCard("01168"));
                Check(g.Identity.Stunned, "급강하 습격: 히어로 형태에서는 기절");
            }

            // 2b. 휠윈드 부스트 — 1인 일상 형태 제외
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "masters_of_evil", "spider-man");
                g.Form = Form.AlterEgo; g.Hand.Clear();
                int dmg = g.Identity.Damage;
                g.DuoHitEachHero(1, "휠윈드 (부스트)");
                Check(g.Identity.Damage == dmg, "휠윈드: 1인 일상 형태에는 각 히어로 피해 없음");
                g.Form = Form.Hero;
                g.DuoHitEachHero(1, "휠윈드 (부스트)");
                Check(g.Identity.Damage == dmg + 1, "휠윈드: 히어로 형태에는 피해 1");
            }

            // 3. 전기 채찍 공격 — 동료 장착 업그레이드 포함 (피해 장수·버림 후보)
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
                g.Form = Form.Hero; g.Hand.Clear(); g.Play.Clear(); g.Minions.Clear();
                Card ally = g.NewCard("01050"); ally.Zone = Zone.Play; ally.MaxHp = ally.Def.Hp; g.Play.Add(ally);
                Card up = g.NewCard("01074"); up.Zone = Zone.Play; up.Host = ally; ally.Attachments.Add(up);
                ui.Chooser = p => 0;   // 피해 선택
                g.ResolveEncounter(g.NewCard("01173"));
                Check(g.Identity.Damage == 1,
                    "전기 채찍: 동료 장착 업그레이드도 피해 장수에 포함", g.Identity.Damage.ToString());

                g.Identity.Damage = 0;
                ui.Prompts.Clear();
                ui.Chooser = p => p.PreviewCode == "01173" ? 1 : 0;   // 버리기 선택
                g.ResolveEncounter(g.NewCard("01173"));
                Check(!ally.Attachments.Contains(up),
                    "전기 채찍: 동료 장착 업그레이드를 버릴 수 있음");
            }

            // 4. 허를 찔림 — 동료 장착 업그레이드만 있어도 버림 (쇄도 아님)
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
                g.Form = Form.Hero; g.Hand.Clear(); g.Play.Clear(); g.Minions.Clear();
                Card ally = g.NewCard("01050"); ally.Zone = Zone.Play; ally.MaxHp = ally.Def.Hp; g.Play.Add(ally);
                Card up = g.NewCard("01074"); up.Zone = Zone.Play; up.Host = ally; ally.Attachments.Add(up);
                int facedown = g.Active.FacedownEncounters.Count;
                ui.Prompts.Clear();
                ui.Chooser = p => 0;
                g.ResolveEncounter(g.NewCard("01188"));
                Check(ui.Prompts.Any(p => p.Title == "버릴 업그레이드/서포트" && !p.Cancelable),
                    "강제 선택: 버리기 창은 취소 불가");
                Check(!ally.Attachments.Contains(up), "허를 찔림: 동료 장착 업그레이드 버림");
                Check(g.Active.FacedownEncounters.Count == facedown, "허를 찔림: 버렸으므로 쇄도 없음");
            }

            // 5. 마담 하이드라 — 군단 두 장이면 고르는 창, 고른 장에만 위협 2
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "legions_of_hydra", "spider-man");
                g.Form = Form.Hero; g.Hand.Clear();
                Card legion1 = g.NewCard("01180"); legion1.Zone = Zone.Play; legion1.Threat = 3; g.SideSchemes.Add(legion1);
                Card legion2 = g.NewCard("01180"); legion2.Zone = Zone.Play; legion2.Threat = 5; g.SideSchemes.Add(legion2);
                ui.Prompts.Clear();
                ui.Chooser = p => p.Title == "마담 하이드라" ? 1 : 0;
                g.MadameHydraLegionThreat();
                Check(ui.Prompts.Any(p => p.Title == "마담 하이드라" && !p.Cancelable),
                    "마담 하이드라: 두 장이면 취소 없는 고르는 창");
                Check(legion2.Threat == 7 && legion1.Threat == 3,
                    "마담 하이드라: 고른 군단에만 위협 2",
                    legion1.Threat + "/" + legion2.Threat);
            }

            // 6. 대혼란의 지배자들 — 거미줄 포획으로 공격이 가로채지면 대체 탐색
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "masters_of_evil", "spider-man");
                g.Form = Form.Hero; g.Hand.Clear(); g.Minions.Clear();
                PutMinionForTest(g, "01129");   // 라디오액티브 맨
                Card m = g.Minions.Last();
                Card web = g.NewCard("01009"); web.Zone = Zone.Play; web.Host = m; m.Attachments.Add(web);
                int dmg = g.Identity.Damage;
                int minionsBefore = g.Minions.Count;
                ui.Chooser = p => 0;
                g.ResolveEncounter(g.NewCard("01133"));
                Check(g.Identity.Damage == dmg, "대혼란: 거미줄 포획으로 공격 없음");
                Check(g.Minions.Count > minionsBefore || g.Log.Any(l => l.Contains("찾지 못했습니다")),
                    "대혼란: 실제 공격이 없었으므로 대체 탐색 발동", "minions=" + g.Minions.Count);
            }

            // 6b. 무리 공격 — 드론 공격이 가로채지면 대체 드론 등장
            {
                Game g = NewSetup(ui, "ultron", Difficulty.Normal, "under_attack", "spider-man");
                g.Form = Form.Hero; g.Hand.Clear(); g.Minions.Clear();
                g.PutDroneIntoPlay("테스트");
                Card drone = g.Minions.Last();
                Card web = g.NewCard("01009"); web.Zone = Zone.Play; web.Host = drone; drone.Attachments.Add(web);
                int before = g.Minions.Count;
                ui.Chooser = p => 0;
                g.ResolveEncounter(g.NewCard("01147"));
                Check(g.Minions.Count > before,
                    "무리 공격: 공격이 가로채지면 대체 드론 등장", "minions " + before + "→" + g.Minions.Count);
            }

            // 7. 비브라늄 아머 — 치명 피해 시 강인함 부여·다음 단계 승계 현행 유지
            {
                Game g = NewSetup(ui, "ultron", Difficulty.Normal, "under_attack", "spider-man");
                g.Form = Form.Hero; g.Hand.Clear();
                Card armor = g.NewCard("01152"); armor.Zone = Zone.Play; armor.Host = g.Villain; g.Villain.Attachments.Add(armor);
                g.Villain.Damage = g.Villain.MaxHp - 1;
                ui.Chooser = p => 0;
                g.DealDamage(g.Villain, 5, false, "테스트");
                Check(g.Villain.Tough,
                    "비브라늄 아머: 치명 피해에도 강인함 부여·승계 유지 (현행)");
            }

            // 8. 울트론 드론 — 원본 카드가 소유주 버린 더미로
            {
                Game g = NewDuo(ui);
                g.Players[0].Form = Form.Hero; g.Players[1].Form = Form.Hero;
                Card drone;
                using (g.As(g.Players[1])) drone = g.PutDroneIntoPlay("테스트");
                Card origin = drone.Origin;
                ui.Chooser = p => 0;
                using (g.As(g.Players[0])) g.DefeatMinion(drone);
                Check(g.Players[1].Discard.Contains(origin),
                    "울트론 드론: 원본이 소유주(2P) 버린 더미로");
                Check(!g.Players[0].Discard.Contains(origin),
                    "울트론 드론: 격파한 플레이어 버린 더미가 아님");
            }

            // 9. 악의 지배자들 — put into play는 공개가 아님 (쇄도 하수인이어도 쇄도 없음)
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "masters_of_evil", "spider-man");
                g.Form = Form.Hero; g.Hand.Clear(); g.Minions.Clear();
                Card runner = g.NewCard("01121");   // 무기 상인 — 쇄도 보유
                int facedown = g.Active.FacedownEncounters.Count;
                ui.Chooser = p => 0;
                g.PutMinionForFirstPlayer(runner, false);
                Check(g.Minions.Contains(runner), "악의 지배자들: 하수인이 플레이에 놓임");
                Check(g.Active.FacedownEncounters.Count == facedown,
                    "악의 지배자들: put into play라 쇄도 발동 없음");
            }

            // 11. 번역·데이터
            {
                Check(CardDatabase.Get("01137a").Text.Contains("전문가 모드에서는 대신 울트론"),
                    "데이터: 01137a 한글 전문가 문장");
                Check(CardDatabase.Get("01174").Text.Contains("기본 [energy]"),
                    "데이터: 01174 printed=기본");
                Check(CardDatabase.Get("01121").Surge, "데이터: 01121 surge 필드");
            }
        }
    }
}
