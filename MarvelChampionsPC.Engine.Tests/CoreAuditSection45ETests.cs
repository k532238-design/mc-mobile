using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// 전수조사 구간45 일부 — 확정 오류 E1~E4 · 판단 P1~P3 (2026-12-25).
    /// 보고서 v3.17.11 기준을 현재 코드에 대조해 맞는 것만 고친 회귀 테스트.
    /// </summary>
    public static partial class Program
    {
        private static Game S45Game(StubUi ui)
        {
            ui.MultiChooser = null; ui.PayOverride = null; ui.Chooser = p => 0;
            return NewSetup(ui, "en_sabah_nur", Difficulty.Normal,
                CardDatabase.Scenario("en_sabah_nur").Recommend, "bishop", 45);
        }

        private static void S45EncounterDeck(Game g, params string[] codes)
        {
            g.EncounterDeck.Clear();
            foreach (string code in codes)
            {
                Card c = g.NewCard(code);
                c.Zone = Zone.EncounterDeck;
                g.EncounterDeck.Add(c);
            }
        }

        private static Card S45AttachToVillain(Game g, string code)
        {
            Card c = g.NewCard(code);
            c.Zone = Zone.Play;
            c.Host = g.Villain;
            g.Villain.Attachments.Add(c);
            return c;
        }

        private static void CoreAuditSection45E20261225(StubUi ui)
        {
            Section("전수조사 구간45 E1~E4·P1~P3 (2026-12-25)");

            // E1 45150~52 — 해당 형태면 "활성화": 일상=암약(위협), 히어로=공격(피해)
            foreach (var (code, formDef) in new[]
                     { ("45150", "45184a"), ("45151", "45184b"), ("45152", "45184c") })
            {
                Game g = S45Game(ui);
                g.Villain.Def = CardDatabase.Get(formDef);   // 형태만 맞추고 강제 반응은 건너뜀
                g.Form = Form.AlterEgo;
                g.Threat = 1;
                g.Identity.Damage = 0;
                S45EncounterDeck(g, "45158", "45158");   // 부스트 아이콘 1
                int sch = g.Villain.Def.Sch;
                g.ResolveEncounter(g.NewCard(code));
                Check(g.Threat == 1 + sch + 1 && g.Identity.Damage == 0,
                    $"E1 {code} 일상 형태: 공격이 아니라 암약(위협 +{sch}+부스트1)",
                    "threat=" + g.Threat + " dmg=" + g.Identity.Damage);
            }
            {
                Game g = S45Game(ui);
                g.Form = Form.Hero;
                g.Identity.Exhausted = true;   // 방어 선언 불가
                g.Identity.Damage = 0;
                int threat = g.Threat;
                S45EncounterDeck(g, "45158", "45158");
                g.ResolveEncounter(g.NewCard("45150"));
                Check(g.Identity.Damage > 0 && g.Threat == threat,
                    "E1 45150 히어로 형태: 암약이 아니라 공격(피해)",
                    "threat=" + g.Threat + " dmg=" + g.Identity.Damage);
            }

            // E2 바이오모프 형태 강제 반응 — 간접 피해는 총 n점 배분
            {
                Game g = S45Game(ui);
                Card ally = g.NewCard("01002");
                ally.Zone = Zone.Play;
                ally.MaxHp = Math.Max(1, ally.Def.Hp);
                g.Play.Add(ally);
                g.Villain.Def = CardDatabase.Get("45184b");
                g.Identity.Damage = 0; ally.Damage = 0;
                g.W83SetApocForm("biomorph", "테스트");
                Check(g.Identity.Damage + ally.Damage == 1,
                    "E2 바이오모프 I: 간접 피해 총 1점(전원 1점씩 아님)",
                    "id=" + g.Identity.Damage + " ally=" + ally.Damage);

                g.Villain.Def = CardDatabase.Get("45185b");
                g.Identity.Damage = 0; ally.Damage = 0;
                g.W83SetApocForm("biomorph", "테스트");
                Check(g.Identity.Damage + ally.Damage == 2,
                    "E2 바이오모프 II: 간접 피해 총 2점",
                    "id=" + g.Identity.Damage + " ally=" + ally.Damage);
            }

            // E3 45163 고대 의식 — 어떤 경로로 위협이 놓여도 임계 강제 반응
            {
                Game g = S45Game(ui);
                Card ritual = g.W83Ritual;
                Check(ritual != null, "E3 셋업: 고대 의식 플레이에 있음");
                int facedown = g.Active.FacedownEncounters.Count;
                ritual.Threat = 9;
                g.PlaceThreat(ritual, 1, "테스트");
                Check(ritual.Threat == 5 &&
                      g.Active.FacedownEncounters.Count == facedown + 1,
                    "E3 일반 PlaceThreat로 9→10: 5 제거+뒷면 조우 1장",
                    "threat=" + ritual.Threat + " fd=" + g.Active.FacedownEncounters.Count);

                // 사이버패스 형태 강제 반응(각 음모 위협 +1) 경로
                facedown = g.Active.FacedownEncounters.Count;
                ritual.Threat = 9;
                g.Threat = 0;
                g.W83SetApocForm("cyberpath", "테스트");
                Check(ritual.Threat == 5 && g.Threat == 1 &&
                      g.Active.FacedownEncounters.Count == facedown + 1,
                    "E3 사이버패스 각 음모 +1: 의식 9→10 임계 발동, 메인 +1",
                    "ritual=" + ritual.Threat + " main=" + g.Threat);

                // 전용 경로는 이중 발동하지 않는다
                facedown = g.Active.FacedownEncounters.Count;
                ritual.Threat = 5;
                g.W83PlaceRitualThreat(5, "테스트");
                Check(ritual.Threat == 5 &&
                      g.Active.FacedownEncounters.Count == facedown + 1,
                    "E3 전용 경로 5→10: 한 번만 발동(위협 5·뒷면 1장)",
                    "threat=" + ritual.Threat + " fd=" + g.Active.FacedownEncounters.Count);

                // 본문 무효면 발동하지 않는다
                facedown = g.Active.FacedownEncounters.Count;
                ritual.Threat = 9;
                g.VivianBlankedCards.Add(ritual);
                g.PlaceThreat(ritual, 1, "테스트");
                Check(ritual.Threat == 10 &&
                      g.Active.FacedownEncounters.Count == facedown,
                    "E3 본문 무효 고대 의식: 위협 10이어도 강제 반응 없음",
                    "threat=" + ritual.Threat);
                g.VivianBlankedCards.Remove(ritual);
            }

            // E4/P3 45158 셀레스티얼 기술 — 장착물 강제 난입 효과만 해결
            {
                Game g = S45Game(ui);
                S45AttachToVillain(g, "45156");
                g.Villain.Damage = 3;
                g.Threat = 1;
                g.Deck.Clear();
                Card energy = g.NewCard("01088"); energy.Zone = Zone.Deck; g.Deck.Add(energy);
                Card spare = g.NewCard("01088"); spare.Zone = Zone.Deck; g.Deck.Add(spare);
                S45EncounterDeck(g, "45162", "45162", "45162");
                g.ResolveEncounter(g.NewCard("45158"));
                Check(g.Villain.Damage == 1 && g.Threat == 1 && g.EncounterDeck.Count == 3,
                    "E4 갑옷만: 치료 2만, 빌런 암약 위협·부스트 뽑기 없음",
                    "villainDmg=" + g.Villain.Damage + " threat=" + g.Threat +
                    " encDeck=" + g.EncounterDeck.Count);
            }
            {
                Game g = S45Game(ui);
                S45AttachToVillain(g, "45157");
                g.Identity.Damage = 0;
                int hand = g.Hand.Count;
                g.Deck.Clear();
                Card mental = g.NewCard("01089"); mental.Zone = Zone.Deck; g.Deck.Add(mental);
                Card spare = g.NewCard("01088"); spare.Zone = Zone.Deck; g.Deck.Add(spare);
                S45EncounterDeck(g, "45162", "45162", "45162");
                g.ResolveEncounter(g.NewCard("45158"));
                Check(g.Hand.Count == hand - 1 && g.Identity.Damage == 0 &&
                      g.EncounterDeck.Count == 3,
                    "E4 무기만: 손 1장 버림만, 빌런 공격 피해·부스트 뽑기 없음",
                    "hand=" + g.Hand.Count + "/" + hand + " dmg=" + g.Identity.Damage);
            }
            {
                Game g = S45Game(ui);
                Card armor = S45AttachToVillain(g, "45156");
                g.VivianBlankedCards.Add(armor);
                g.Villain.Damage = 3;
                int deck = g.Deck.Count;
                g.ResolveEncounter(g.NewCard("45158"));
                Check(g.Villain.Damage == 3 && g.Deck.Count == deck,
                    "E4 본문 무효 갑옷: 강제 난입 효과 없음(덱 위도 안 버림)",
                    "villainDmg=" + g.Villain.Damage + " deck=" + g.Deck.Count + "/" + deck);
            }

            // P1 초능력까지 버리기 — 상한 40 없음, 덱 비면 멈추고 재섞기+가속은 그 뒤
            {
                Game g = S45Game(ui);
                g.Form = Form.AlterEgo;
                g.MainScheme.Counters = 3;
                g.MainAccel = 0;
                var codes = new List<string>();
                for (int i = 0; i < 45; i++) codes.Add("45158");
                codes.Add("45150");   // 46번째 — 옛 상한 40이면 못 찾는다
                S45EncounterDeck(g, codes.ToArray());
                g.EncounterDiscard.Clear();
                g.W83AfterVillainPhaseStepOne();
                Check(g.MainScheme.Counters == 0 &&
                      g.EncounterDiscard.Any(c => c.Def != null && c.Def.Code == "45150") &&
                      g.MainAccel >= 1,
                    "P1 권능 카운터: 46번째 초능력까지 버려 공개, 덱 소진 재섞기+가속",
                    "counters=" + g.MainScheme.Counters + " accel=" + g.MainAccel +
                    " disc=" + g.EncounterDiscard.Count);
            }
            {
                Game g = S45Game(ui);
                g.MainScheme.Counters = 3;
                g.MainAccel = 0;
                S45EncounterDeck(g, "45158", "45158", "45158");
                g.EncounterDiscard.Clear();
                for (int i = 0; i < 5; i++)
                {
                    Card c = g.NewCard("45162");
                    c.Zone = Zone.EncounterDiscard;
                    g.EncounterDiscard.Add(c);
                }
                g.W83AfterVillainPhaseStepOne();
                Check(g.MainScheme.Counters == 0 && g.EncounterDeck.Count == 8 &&
                      g.EncounterDiscard.Count == 0 && g.MainAccel == 1,
                    "P1 초능력 없음: 덱 3장 버리고 멈춤, 그 뒤 재섞기+가속 1",
                    "deck=" + g.EncounterDeck.Count + " disc=" + g.EncounterDiscard.Count +
                    " accel=" + g.MainAccel);
            }
            {
                // 본문 무효 메인 음모는 권능 카운터 강제 반응 없음
                Game g = S45Game(ui);
                g.MainScheme.Counters = 3;
                g.VivianBlankedCards.Add(g.MainScheme);
                g.W83AfterVillainPhaseStepOne();
                Check(g.MainScheme.Counters == 3,
                    "P1 본문 무효 메인 음모: 권능 카운터 쌓이지 않음",
                    "counters=" + g.MainScheme.Counters);
            }

            // P2 45149 ★부스트 — 이번 활성화가 끝난 뒤 그 자리에서 공개
            {
                Game g = S45Game(ui);
                g.Form = Form.Hero;
                g.Identity.Exhausted = true;
                g.Identity.Damage = 0;
                g.Villain.Damage = 2;
                int facedown = g.Active.FacedownEncounters.Count;
                S45EncounterDeck(g, "45149", "45158", "45158");
                g.VillainAttacks("테스트");
                Check(g.Villain.Attachments.Any(a => a.Def != null && a.Def.Code == "45149") &&
                      g.W83ApocForm == "giant" &&
                      g.Active.FacedownEncounters.Count == facedown &&
                      g.Identity.Damage == 2 && !g.Identity.Stunned,
                    "P2 공격 부스트 45149: 활성화 뒤 공개·장착·자이언트, 뒷면 대기 없음",
                    "form=" + g.W83ApocForm + " dmg=" + g.Identity.Damage +
                    " fd=" + g.Active.FacedownEncounters.Count + "/" + facedown);
            }
            {
                Game g = S45Game(ui);
                g.Form = Form.AlterEgo;
                g.Threat = 0;
                int facedown = g.Active.FacedownEncounters.Count;
                S45EncounterDeck(g, "45149", "45158", "45158");
                g.VillainActivation();
                Check(g.Threat == 1 &&
                      g.Villain.Attachments.Any(a => a.Def != null && a.Def.Code == "45149") &&
                      g.W83ApocForm == "giant" &&
                      g.Active.FacedownEncounters.Count == facedown,
                    "P2 암약 부스트 45149: 암약 뒤 공개·장착·자이언트, 뒷면 대기 없음",
                    "threat=" + g.Threat + " form=" + g.W83ApocForm);
            }
        }
    }
}
