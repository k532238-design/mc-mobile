using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>전수조사 구간49 B묶음(바트록·M.O.D.O.K.) — E3·E4·E5·P2·P3·P4·A1·A2·A3·T1·T2·D1 (2026-12-25).</summary>
    public static partial class Program
    {
        private static Game S49BGame(StubUi ui, string scenario, string module,
            Difficulty diff = Difficulty.Normal, int players = 1)
        {
            ui.MultiChooser = null; ui.PayOverride = null; ui.Chooser = p => 0;
            ui.Prompts.Clear();
            var g = new Game(ui, 49);
            var setup = new GameSetup(scenario, diff, module, "spider-man");
            if (players > 1) { setup.PlayerCount = players; setup.HeroKey2 = "captain-marvel"; }
            g.NewGame(setup);
            g.Form = Form.Hero;
            g.RecalcIdentity();
            g.Hand.Clear();   // 손패 난입이 판정을 흔들지 않게
            return g;
        }

        private static Card S49BAlly(Game g, string code)
        {
            Card c = g.NewCard(code);
            c.Zone = Zone.Play;
            c.MaxHp = c.Def.Hp;
            c.Owner = g.Active;
            g.Play.Add(c);
            return c;
        }

        private static void CoreAuditSection49B20261225(StubUi ui)
        {
            Section("전수조사 구간49 B묶음 바트록·M.O.D.O.K. E3·E4·E5·P2·P3·P4·A1·A2·A3·T·D (2026-12-25)");

            // ── E4 50086a/b 바트록 HP 고정 (2인·전문가 2인)
            {
                Game g = S49BGame(ui, "batroc", "batrocs_brigade", Difficulty.Normal, 2);
                Check(g.Villain.Def.Code == "50086a" && g.Villain.MaxHp == 8,
                    "E4 바트록 (A) 2인 체력 8 고정", g.Villain.MaxHp.ToString());
            }
            {
                Game g = S49BGame(ui, "batroc", "batrocs_brigade", Difficulty.Expert, 2);
                Check(g.Villain.Def.Code == "50086b" && g.Villain.MaxHp == 12,
                    "E4 바트록 (B) 전문가 2인 체력 12 고정", g.Villain.MaxHp.ToString());
            }

            // ── E3 50097 도중 뒤집힘: 첫 캐릭터 위협 1로 4/4 뒤집힌 뒤 둘째는 2
            {
                Game g = S49BGame(ui, "batroc", "batrocs_brigade");
                Card ally = S49BAlly(g, "01002");   // 블랙 캣 — 조종 캐릭터 2명
                Card alert = g.W92Alert;
                Check(alert != null && alert.Def.Code == "50090a", "E3 경계 수준 낮음 면 시작");
                alert.Threat = 3;
                // 선택지 순서: 0=소진, 1=위협 놓기. 둘 다 위협을 고른다.
                ui.Chooser = p => p.Title == "보안 카메라" ? 1 : 0;
                g.W92SecurityCameras();
                ui.Chooser = p => 0;
                Check(g.W92AlertHigh, "E3 도중 높음 면으로 뒤집힘");
                Check(g.W92Alert.Threat == 2,
                    "E3 뒤집힌 뒤 캐릭터는 위협 2 (기대 2/4)", g.W92Alert.Threat.ToString());
                Check(!g.Identity.Exhausted && !ally.Exhausted, "E3 둘 다 소진 대신 위협 선택");
            }
            // E3 본문 무효: 경계 수준 무효면 높음 판정 없음(위협 1씩)
            {
                Game g = S49BGame(ui, "batroc", "batrocs_brigade");
                S49BAlly(g, "01002");
                g.W92Alert.Threat = 3;
                g.VivianBlankedCards.Add(g.W92Alert);
                ui.Chooser = p => p.Title == "보안 카메라" ? 1 : 0;
                g.W92SecurityCameras();
                ui.Chooser = p => 0;
                Check(!g.W92AlertHigh, "E3 경계 수준 본문 무효면 높음 면 아님");
            }

            // ── E5 50104a 셋업: 2인이면 어댑토이드 2명 공개
            {
                Game g = S49BGame(ui, "modok", "scientist_supreme", Difficulty.Normal, 2);
                int adaptoids = g.Minions.Count(m => m.Def.Code == "50113");
                Check(adaptoids == 2, "E5 M.O.D.O.K. 2인 셋업 어댑토이드 2명", adaptoids.ToString());
                Check(g.Villain.MaxHp == 10, "E5 M.O.D.O.K. 체력 10 고정 유지", g.Villain.MaxHp.ToString());
            }
            {
                Game g = S49BGame(ui, "modok", "scientist_supreme");
                Check(g.Minions.Count(m => m.Def.Code == "50113") == 1,
                    "E5 M.O.D.O.K. 1인 셋업 어댑토이드 1명");
            }

            // ── P2 50113 격파: 잠금 카운터는 다목적이 아니다
            {
                Game g = S49BGame(ui, "modok", "scientist_supreme");
                g.Minions.Clear();
                Card cell = g.W93HoldingCell;
                Check(cell != null && cell.Counters == 2, "P2 구금실 잠금 카운터 2 시작",
                    cell == null ? "null" : cell.Counters.ToString());
                Card adaptoid = g.NewCard("50113");
                adaptoid.Zone = Zone.Play; adaptoid.MaxHp = adaptoid.Def.Hp;
                g.Minions.Add(adaptoid);
                g.DealDamage(adaptoid, 99, false, "시험");
                Check(cell.Counters == 2, "P2 어댑토이드 격파로 잠금 카운터 제거 안 됨",
                    cell.Counters.ToString());
            }
            // P2 다목적 카운터가 있는 환경에서는 제거된다
            {
                Game g = S49BGame(ui, "modok", "scientist_supreme");
                g.Minions.Clear();
                Card env = g.AllPlay.FirstOrDefault(c => c.Def != null &&
                    c.Def.Kind == CardType.Environment &&
                    new[] { "50109", "50110", "50111", "50112" }.Contains(c.Def.Code));
                Check(env != null, "P2 어댑토이드 개조 환경 1장 플레이 중");
                if (env != null)
                {
                    env.Counters = 2;
                    Card adaptoid = g.NewCard("50113");
                    adaptoid.Zone = Zone.Play; adaptoid.MaxHp = adaptoid.Def.Hp;
                    g.Minions.Add(adaptoid);
                    g.DealDamage(adaptoid, 99, false, "시험");
                    Check(env.Counters == 1, "P2 환경 다목적 카운터 2→1", env.Counters.ToString());
                    Check(g.W93HoldingCell.Counters == 2, "P2 잠금 카운터는 그대로 2");
                }
            }

            // ── P3 50121 인질 동료는 피해·격파 대상 (아직 플레이에 있다)
            {
                Game g = S49BGame(ui, "modok", "scientist_supreme");
                g.Minions.Clear();
                Card ally = S49BAlly(g, "50105b");   // 비행 인휴먼 5HP
                Card scheme = g.NewCard("50121");
                scheme.Zone = Zone.Play; scheme.Threat = 3;
                g.SideSchemes.Add(scheme);
                g.W93SideSchemeEnter(scheme);
                Check(g.W93IsHostageAlly(ally), "P3 구출 동료가 인질극에 장착됨");
                Check(g.DealDamage(g.Villain, 3, false, "시험") == 0 && g.Villain.Damage == 0,
                    "P3 인질극 동안 M.O.D.O.K. 피해 불가 유지");
                int dealt = g.DealDamage(ally, 3, false, "시험");
                Check(dealt == 3 && ally.Damage == 3, "P3 인질 동료 피해 3 정상 적용",
                    dealt + "/" + ally.Damage);
                g.DealDamage(ally, 99, false, "시험");
                Check(!scheme.Attachments.Contains(ally) && ally.Host == null,
                    "P3 인질 동료 격파 시 장착 해제");
                Check(g.W93HoldingDeck.Any(c => c.Def.Code == "50105a"),
                    "P3 격파된 구출 동료는 구금실 덱으로 복귀");
            }

            // ── P4 50103 격파 난입: 잠금 카운터 1개여도 리셋(승리 아님)
            {
                Game g = S49BGame(ui, "modok", "scientist_supreme");
                g.Minions.Clear();
                Card cell = g.W93HoldingCell;
                cell.Counters = 1;
                g.DealDamage(g.Villain, 99, false, "시험");
                Check(!g.GameEnded, "P4 잠금 카운터 1에서 격파해도 승리 아님");
                Check(g.Villain.Damage == 0 && g.Villain.MaxHp == 10,
                    "P4 M.O.D.O.K. 체력 10으로 리셋", g.Villain.Damage + "/" + g.Villain.MaxHp);
            }
            // P4 구금실이 없으면 승리
            {
                Game g = S49BGame(ui, "modok", "scientist_supreme");
                g.Minions.Clear();
                Card cell = g.W93HoldingCell;
                g.Play.Remove(cell);
                g.W93HoldingCell = null;
                g.DealDamage(g.Villain, 99, false, "시험");
                Check(g.GameEnded, "P4 구금실 없을 때 격파하면 게임 종료(승리)");
            }
            // P4 본문 무효: M.O.D.O.K. 무효면 난입 없이 격파 처리
            {
                Game g = S49BGame(ui, "modok", "scientist_supreme");
                g.Minions.Clear();
                g.VivianBlankedCards.Add(g.Villain);
                g.DealDamage(g.Villain, 99, false, "시험");
                Check(g.GameEnded, "P4 M.O.D.O.K. 본문 무효면 격파 난입 없음");
            }

            // ── A1 50120 간수: 실제 공격(방어 선언 가능), 공개될 때만
            {
                Game g = S49BGame(ui, "modok", "scientist_supreme");
                g.Minions.Clear();
                Card ally = S49BAlly(g, "50105b");
                ally.Damage = 3;   // 남은 체력 2 — 최소
                Card jailer = g.NewCard("50120");
                jailer.Zone = Zone.Play; jailer.MaxHp = jailer.Def.Hp;
                jailer.EngagedWith = g.Active;
                g.Minions.Add(jailer);
                int promptsBefore = ui.Prompts.Count;
                g.W93MinionEnter(jailer, true);
                Check(ally.Damage == 5 || !g.Play.Contains(ally),
                    "A1 간수 공격 피해 2로 동료 격파(남은 2)", ally.Damage.ToString());
                Check(ui.Prompts.Count > promptsBefore, "A1 간수 공격에 방어 창 제시됨");
            }
            // A1 방어 선언: 히어로가 대신 맞으면 동료 무피해
            {
                Game g = S49BGame(ui, "modok", "scientist_supreme");
                g.Minions.Clear();
                Card ally = S49BAlly(g, "50105b");
                Card jailer = g.NewCard("50120");
                jailer.Zone = Zone.Play; jailer.MaxHp = jailer.Def.Hp;
                jailer.EngagedWith = g.Active;
                g.Minions.Add(jailer);
                // 방어 창에서 히어로 방어 선택지를 고른다(있으면).
                ui.Chooser = p =>
                {
                    for (int i = 0; i < p.Options.Count; i++)
                        if (p.Options[i].Label.Contains("방어")) return i;
                    return 0;
                };
                int heroBefore = g.Identity.Damage;
                g.W93MinionEnter(jailer, true);
                ui.Chooser = p => 0;
                // 스파이더맨 방어력 3이라 간수 공격 2는 0으로 줄지만, 방어 선언으로
                // 히어로가 소진되고 동료는 맞지 않는다.
                Check(ally.Damage == 0 && g.Identity.Exhausted,
                    "A1 히어로 방어 선언 시 동료 무피해·히어로 소진",
                    ally.Damage + "/" + g.Identity.Damage + "/" + g.Identity.Exhausted);
            }
            // A1 놓기로 들어오면 공개 효과 없음
            {
                Game g = S49BGame(ui, "modok", "scientist_supreme");
                g.Minions.Clear();
                Card ally = S49BAlly(g, "50105b");
                Card jailer = g.NewCard("50120");
                jailer.Zone = Zone.Play; jailer.MaxHp = jailer.Def.Hp;
                g.Minions.Add(jailer);
                g.W93MinionEnter(jailer, false);
                Check(ally.Damage == 0 && g.Identity.Damage == 0,
                    "A1 간수 놓기 진입은 공격 없음");
            }
            // A1 구출 동료 없으면 잠금 카운터 +1 (기존 동작 유지)
            {
                Game g = S49BGame(ui, "modok", "scientist_supreme");
                g.Minions.Clear();
                Card jailer = g.NewCard("50120");
                jailer.Zone = Zone.Play; jailer.MaxHp = jailer.Def.Hp;
                g.Minions.Add(jailer);
                g.W93MinionEnter(jailer, true);
                Check(g.W93HoldingCell.Counters == 3, "A1 구출 동료 없으면 잠금 카운터 2→3",
                    g.W93HoldingCell.Counters.ToString());
            }

            // ── A2 50081 손으로 되돌린 동료도 끼워 넣는다
            {
                Game g = S49BGame(ui, "black_widow_villain", "aim_abduction");
                g.Minions.Clear();
                Card scheme = g.NewCard("50081");
                scheme.Zone = Zone.Play; scheme.Threat = 2;
                g.SideSchemes.Add(scheme);
                Card ally = S49BAlly(g, "01002");   // 블랙 캣 비용 2
                // 재집결(19032)을 플레이에 두고 공격 격파 상황에서 구출 선택
                Card regroup = g.NewCard("19032");
                regroup.Zone = Zone.Play; regroup.Owner = g.Active;
                g.Play.Add(regroup);
                bool saved = g.Wave3OfferRegroup(ally);
                Check(saved, "A2 재집결 구출 선택 실행");
                Check(scheme.Attachments.Contains(ally) && !g.Hand.Contains(ally),
                    "A2 손으로 돌아간 동료가 초인 유괴 아래 끼워짐");
                Check(scheme.Threat == 2 + Math.Max(0, ally.Def.Cost),
                    "A2 끼워 넣으며 비용만큼 위협", scheme.Threat.ToString());
            }
            // A2 본문 무효: 초인 유괴 무효면 끼워 넣지 않음
            {
                Game g = S49BGame(ui, "black_widow_villain", "aim_abduction");
                g.Minions.Clear();
                Card scheme = g.NewCard("50081");
                scheme.Zone = Zone.Play; scheme.Threat = 2;
                g.SideSchemes.Add(scheme);
                g.VivianBlankedCards.Add(scheme);
                Card ally = S49BAlly(g, "01002");
                g.Play.Remove(ally);
                ally.Zone = Zone.Hand;
                g.Hand.Add(ally);
                Check(!g.W92TryAbductReturnedAlly(ally) && g.Hand.Contains(ally),
                    "A2 초인 유괴 본문 무효면 손행 동료 그대로");
            }

            // ── A3 50109 선동은 공개될 때만 / 50112 강인함은 놓기에도
            {
                Game g = S49BGame(ui, "modok", "scientist_supreme");
                g.Minions.Clear();
                // 비행·근력 개조를 플레이에 강제 배치
                foreach (string code in new[] { "50109", "50112" })
                {
                    if (g.AllPlay.Any(c => c.Def.Code == code)) continue;
                    Card env = g.NewCard(code);
                    env.Zone = Zone.Play;
                    g.Play.Add(env);
                }
                int threatBefore = g.Threat;
                Card put = g.NewCard("50113");
                put.Zone = Zone.Play; put.MaxHp = put.Def.Hp;
                g.Minions.Add(put);
                g.W93MinionEnter(put, false);
                Check(g.Threat == threatBefore, "A3 놓기로 들어온 어댑토이드는 선동 없음",
                    g.Threat + "/" + threatBefore);
                Check(put.Tough, "A3 놓기로 들어와도 근력 개조 강인함 적용");
                Card revealed = g.NewCard("50113");
                revealed.Zone = Zone.Play; revealed.MaxHp = revealed.Def.Hp;
                g.Minions.Add(revealed);
                g.W93MinionEnter(revealed, true);
                Check(g.Threat == threatBefore + 1, "A3 공개로 들어온 어댑토이드는 선동 1",
                    g.Threat + "/" + threatBefore);
            }

            // ── T1·T2·D1 데이터
            Check(CardDatabase.Get("50069").TextEn.StartsWith("Attach to Black Widow."),
                "T1 50069 textEn Attach");
            Check(CardDatabase.Get("50070").TextEn.StartsWith("Attach to Black Widow."),
                "T1 50070 textEn Attach");
            Check(!CardDatabase.Get("50126").TextEn.Contains("Victory -1. Villainous."),
                "T2 50126 textEn 유령 Villainous 없음");
            Check(CardDatabase.Get("50126").TextEn.Contains("gains villainous"),
                "T2 50126 조건부 악당 문장 유지");
            foreach (string code in new[] { "50063", "50092", "50099", "50102", "50113", "50117", "50118", "50122" })
            {
                var def = CardDatabase.Get(code);
                Check(!string.IsNullOrEmpty(def.BoostText) &&
                      !def.BoostText.StartsWith("[star]") &&
                      !def.BoostText.Contains("<b>부스트</b>"),
                    "D1 " + code + " boostText 접두 없음", def.BoostText);
                Check(!def.Text.Contains("<b>부스트</b>"),
                    "D1 " + code + " 본문에 부스트 문단 없음");
            }
        }
    }
}
