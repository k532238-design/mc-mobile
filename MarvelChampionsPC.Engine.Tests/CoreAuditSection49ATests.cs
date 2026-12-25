using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>전수조사 구간49 A묶음(블랙 위도우) — E1·E2·P1·A4 (2026-12-25).</summary>
    public static partial class Program
    {
        private static Game S49AGame(StubUi ui, Difficulty diff = Difficulty.Normal, int players = 1)
        {
            ui.MultiChooser = null; ui.PayOverride = null; ui.Chooser = p => 0;
            ui.Prompts.Clear();
            var g = new Game(ui, 49);
            var setup = new GameSetup("black_widow_villain", diff, "aim_abduction", "spider-man");
            if (players > 1) { setup.PlayerCount = players; setup.HeroKey2 = "captain-marvel"; }
            g.NewGame(setup);
            g.Form = Form.Hero;
            g.RecalcIdentity();
            g.Minions.Clear();   // 셋업 교전 하수인은 이 묶음 판정과 무관
            g.Hand.Clear();   // 손패 난입(큰 힘에는…)이 위협 판정을 흔들지 않게
            return g;
        }

        private static Card S49AAttach(Game g, string code)
        {
            Card c = g.NewCard(code);
            c.Zone = Zone.Play;
            c.Host = g.Villain;
            g.Villain.Attachments.Add(c);
            return c;
        }

        private static void S49ASetThreat(Game g, int n)
        {
            g.Threat = n;
            if (g.MainScheme != null) g.MainScheme.Threat = n;
        }

        private static Card S49ATop(Game g, string code)
        {
            g.EncounterDeck.Clear();
            Card c = g.NewCard(code);
            c.Zone = Zone.EncounterDeck;
            g.EncounterDeck.Add(c);
            return c;
        }

        private static int S49AGauntletPrompts(StubUi ui) =>
            ui.Prompts.Count(p => p.Title == "블랙 위도우의 건틀릿");

        private static void CoreAuditSection49A20261225(StubUi ui)
        {
            Section("전수조사 구간49 A묶음 블랙 위도우 E1·E2·P1·A4 (2026-12-25)");

            // ── E1 50065 전문가 시작: 시작 위협 2 + 공개될 때 2 = 4 (1인) / 4+4=8 (2인)
            {
                Game g = S49AGame(ui, Difficulty.Expert);
                Check(g.Villain.Def.Code == "50065", "E1 전문가 시작 빌런 50065", g.Villain.Def.Code);
                Check(g.Threat == 4, "E1 50065 전문가 1인 위협 2(시작)+2(공개)=4", g.Threat.ToString());
            }
            {
                Game g = S49AGame(ui, Difficulty.Expert, 2);
                Check(g.Threat == 8, "E1 50065 전문가 2인 위협 4(시작)+4(공개)=8", g.Threat.ToString());
            }
            {
                Game g = S49AGame(ui, Difficulty.Normal);
                Check(g.Villain.Def.Code == "50064" && g.Threat == 2,
                    "E1 일반 시작 50064·시작 위협 2만", g.Villain.Def.Code + "/" + g.Threat);
            }

            // ── E2 50068 건틀릿: 위협 0이라 준비가 해결되지 않아도 반응 제시
            {
                Game g = S49AGame(ui);
                Card gauntlet = S49AAttach(g, "50068");
                S49ASetThreat(g, 0);
                int promptsBefore = S49AGauntletPrompts(ui);
                g.StrikeAndRetaliate(g.Identity, g.Villain, 2, "기본 공격", false);
                Check(S49AGauntletPrompts(ui) == promptsBefore + 1,
                    "E2 50068 위협 0 공격 뒤 건틀릿 반응 제시됨");
                Check(!g.Villain.Attachments.Contains(gauntlet) && g.EncounterDiscard.Contains(gauntlet),
                    "E2 50068 수락하면 건틀릿 버려짐");
                Check(g.Villain.Damage == 2, "E2 위협 0 공격 피해 2 정상", g.Villain.Damage.ToString());
                Check(g.Identity.Damage == 1, "E2 건틀릿 보복 1이 반응보다 먼저 적용됨",
                    g.Identity.Damage.ToString());
            }
            // E2 위기 아이콘으로 (II) 준비가 막힌 공격도 건틀릿 제시
            {
                Game g = S49AGame(ui, Difficulty.Expert);
                Card gauntlet = S49AAttach(g, "50068");
                Card crisis = g.NewCard("50075");   // 증거 인멸 — 위기
                crisis.Zone = Zone.Play; crisis.Threat = 4;
                g.SideSchemes.Add(crisis);
                S49ASetThreat(g, 3);
                Card top = S49ATop(g, "50077");
                int promptsBefore = S49AGauntletPrompts(ui);
                g.StrikeAndRetaliate(g.Identity, g.Villain, 2, "기본 공격", false);
                Check(g.Threat == 3 && g.EncounterDeck.Contains(top),
                    "E2 위기 시 (II) 준비 미해결(위협·덱 그대로)", g.Threat.ToString());
                Check(S49AGauntletPrompts(ui) == promptsBefore + 1 &&
                      !g.Villain.Attachments.Contains(gauntlet),
                    "E2 위기 차단 공격 뒤에도 건틀릿 반응 제시·버림");
            }
            // E2 준비가 해결되면 건틀릿 제시 없음 + 강제 난입은 취소 불가
            {
                Game g = S49AGame(ui);
                Card gauntlet = S49AAttach(g, "50068");
                S49ASetThreat(g, 2);
                Card top = S49ATop(g, "50077");   // 준비: 각 음모 위협 1
                ui.Chooser = p => -1;   // 모든 선택 취소 시도 — 강제 난입은 그래도 해결
                int promptsBefore = S49AGauntletPrompts(ui);
                g.StrikeAndRetaliate(g.Identity, g.Villain, 2, "기본 공격", false);
                Check(!g.EncounterDeck.Contains(top) && g.EncounterDiscard.Contains(top),
                    "E2/강제반응 준비 강제 난입은 취소 선택으로도 막히지 않음");
                Check(g.Threat == 2, "E2 준비 해결: 위협 2-1(비용)+1(50077)=2", g.Threat.ToString());
                Check(S49AGauntletPrompts(ui) == promptsBefore &&
                      g.Villain.Attachments.Contains(gauntlet),
                    "E2 준비 해결 시 건틀릿 반응 없음");
                ui.Chooser = p => 0;
            }
            // E2 본문 무효: 건틀릿 무효면 반응 없음 / 빌런 무효면 준비 없음+건틀릿 제시
            {
                Game g = S49AGame(ui);
                Card gauntlet = S49AAttach(g, "50068");
                g.VivianBlankedCards.Add(gauntlet);
                S49ASetThreat(g, 0);
                int promptsBefore = S49AGauntletPrompts(ui);
                g.StrikeAndRetaliate(g.Identity, g.Villain, 2, "기본 공격", false);
                Check(S49AGauntletPrompts(ui) == promptsBefore &&
                      g.Villain.Attachments.Contains(gauntlet),
                    "E2 50068 본문 무효면 건틀릿 반응 없음");
            }
            {
                Game g = S49AGame(ui);
                Card gauntlet = S49AAttach(g, "50068");
                g.VivianBlankedCards.Add(g.Villain);
                S49ASetThreat(g, 2);
                Card top = S49ATop(g, "50077");
                int promptsBefore = S49AGauntletPrompts(ui);
                g.StrikeAndRetaliate(g.Identity, g.Villain, 2, "기본 공격", false);
                Check(g.Threat == 2 && g.EncounterDeck.Contains(top),
                    "E2 50064 본문 무효면 준비 강제 난입 없음");
                Check(S49AGauntletPrompts(ui) == promptsBefore + 1 &&
                      !g.Villain.Attachments.Contains(gauntlet),
                    "E2 빌런 본문 무효로 준비 미해결이면 건틀릿 제시");
            }

            // ── P1 50076 전문가: that much = 이 준비가 방지한 양
            {
                Game g = S49AGame(ui, Difficulty.Expert);
                Card goggles = S49AAttach(g, "50070");
                S49ASetThreat(g, 5);
                S49ATop(g, "50076");   // 인쇄 준비 보유 — 야간 투시경 부여 대상이 아님
                g.StrikeAndRetaliate(g.Identity, g.Villain, 3, "기본 공격", false);
                Check(g.Villain.Damage == 0, "P1 50076 준비가 공격 피해 3 전부 방지",
                    g.Villain.Damage.ToString());
                Check(g.Identity.Damage == 3, "P1 50076 전문가 반격은 방지한 3만큼",
                    g.Identity.Damage.ToString());
                Check(g.Villain.Attachments.Contains(goggles),
                    "P1 인쇄 준비 카드에는 야간 투시경 부여 준비가 붙지 않음(누적 방지 불가)");
            }

            // ── A4 (attack) 라벨 능력의 직접 피해도 준비 트리거
            {
                Game g = S49AGame(ui);
                S49ASetThreat(g, 2);
                Card top = S49ATop(g, "50077");
                Card src = g.NewCard("01005");   // 거미줄 날아차기 — [[Attack]] 이벤트 정의
                using (g.EffectScope(src.Name, src.Def.Code, null, src, true))
                    g.DealDamage(g.Villain, 2, false, "시험 공격 능력");
                Check(!g.EncounterDeck.Contains(top) && g.Threat == 2,
                    "A4 (attack) 라벨 능력 직접 피해에 준비 발동(위협 2-1+1=2)",
                    g.Threat.ToString());
                Check(g.Villain.Damage == 2, "A4 준비 뒤 피해 2 정상", g.Villain.Damage.ToString());
            }
            // A4 같은 능력 범위 안 두 번째 피해 패킷은 준비를 다시 발동하지 않음
            {
                Game g = S49AGame(ui);
                S49ASetThreat(g, 3);
                Card top = S49ATop(g, "50077");
                Card second = g.NewCard("50078");
                second.Zone = Zone.EncounterDeck;
                g.EncounterDeck.Add(second);
                Card src = g.NewCard("01005");
                using (g.EffectScope(src.Name, src.Def.Code, null, src, true))
                {
                    g.DealDamage(g.Villain, 1, false, "시험 공격 능력");
                    g.DealDamage(g.Villain, 1, false, "시험 공격 능력");
                }
                Check(g.EncounterDeck.Contains(second),
                    "A4 같은 공격 능력의 두 번째 패킷은 준비 재발동 없음");
            }
            // A4 압살 초과 피해는 블랙 위도우 공격이 아니므로 준비 없음
            {
                Game g = S49AGame(ui);
                S49ASetThreat(g, 2);
                Card top = S49ATop(g, "50077");
                Card src = g.NewCard("01005");
                using (g.EffectScope(src.Name, src.Def.Code, null, src, true))
                    g.DealDamage(g.Villain, 2, false, "시험 (압살)");
                Check(g.Threat == 2 && g.EncounterDeck.Contains(top) && g.Villain.Damage == 2,
                    "A4 압살 초과 피해에는 준비 발동 없음");
            }
            // A4/E2 직접 공격 피해 + 위협 0 → 건틀릿 제시
            {
                Game g = S49AGame(ui);
                Card gauntlet = S49AAttach(g, "50068");
                S49ASetThreat(g, 0);
                Card src = g.NewCard("01005");
                int promptsBefore = S49AGauntletPrompts(ui);
                using (g.EffectScope(src.Name, src.Def.Code, null, src, true))
                    g.DealDamage(g.Villain, 2, false, "시험 공격 능력");
                Check(S49AGauntletPrompts(ui) == promptsBefore + 1 &&
                      !g.Villain.Attachments.Contains(gauntlet),
                    "A4/E2 직접 공격 피해 위협 0에서도 건틀릿 제시·버림");
            }
        }
    }
}
