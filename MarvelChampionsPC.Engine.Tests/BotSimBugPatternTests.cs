using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// 봇 시뮬레이션(2026-12-15) 진짜 버그 패턴 ①②⑥ 회귀 테스트.
    /// ① 부가 음모 격파 핸들러 이중 디스패치 ② 코스믹 존재 버린 더미 미제거
    /// ⑥ 고유 동료 플레이 검사 구멍 + 포로 FaceDown 미설정.
    /// </summary>
    public static partial class Program
    {
        private static void BotSimBugPatterns016(StubUi ui)
        {
            Section("봇 검수 ① 부가 음모 격파 핸들러는 한 번만 실행된다");
            Game g;

            // 주빌리(32088b) — 쇼핑몰의 뮤턴트들 격파 시 복제되지 않는다.
            g = NewSetup(ui, "project_wideawake", Difficulty.Normal, "sentinels", "colossus");
            g.Form = Form.Hero;
            ui.Chooser = p => 0;
            Card mall = g.SideSchemes.First(s => s.Def.Code == "32088a");
            g.CompleteSideSchemePublic(mall);
            Check(g.Play.Count(c => c.Def.Code == "32088b") == 1,
                "① 쇼핑몰 격파: 쥬빌리가 플레이 영역에 정확히 1장",
                g.Play.Count(c => c.Def.Code == "32088b").ToString());
            Check(!g.EncounterDiscard.Any(c => c.Def.Code == "32088b") &&
                  !g.SetAside.Any(c => c.Def.Code == "32088b"),
                "① 쇼핑몰 격파: 쥬빌리가 조우 버린 더미/따로 놓기에 남지 않는다");
            Check(g.EncounterDiscard.Count(c => ReferenceEquals(c, mall)) == 1,
                "① 쇼핑몰 격파: 음모 자체도 조우 버린 더미에 1장만");

            // 마스터 몰드 파괴(32144b) — 승선조→파괴→궤도 붕괴가 각 1장씩만 생긴다.
            g = NewSetup(ui, "magneto", Difficulty.Normal, "acolytes", "colossus");
            g.Form = Form.Hero;
            ui.Chooser = p => 0;
            Card boarding = g.SideSchemes.First(s => s.Def.Code == "32144a");
            g.CompleteSideSchemePublic(boarding);
            Check(g.SideSchemes.Count(s => s.Def.Code == "32144b") == 1,
                "① 승선조 격파: 마스터 몰드 파괴가 정확히 1장",
                g.SideSchemes.Count(s => s.Def.Code == "32144b").ToString());
            Card sabotage = g.SideSchemes.First(s => s.Def.Code == "32144b");
            g.CompleteSideSchemePublic(sabotage);
            Check(g.VictoryDisplay.Count(c => ReferenceEquals(c, sabotage)) == 1,
                "① 마스터 몰드 파괴 격파: 승리 영역에 정확히 1장",
                g.VictoryDisplay.Count(c => ReferenceEquals(c, sabotage)).ToString());
            Check(!g.EncounterDiscard.Any(c => ReferenceEquals(c, sabotage)),
                "① 마스터 몰드 파괴 격파: 조우 버린 더미와 겹치지 않는다");
            Check(g.SideSchemes.Count(s => s.Def.Code == "32145a") == 1,
                "① 마스터 몰드 파괴 격파: 궤도 붕괴가 정확히 1장");

            // 팩 핸들러(kang·gmw)도 한 번만 — 캉의 지배(11023)는 뒷면 조우 카드 1장만 준다.
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.Form = Form.Hero;
            ui.Chooser = p => 0;
            Card kangScheme = g.NewCard("11023");
            kangScheme.Zone = Zone.Play;
            kangScheme.Threat = 1;
            g.SideSchemes.Add(kangScheme);
            int facedownBefore = g.Active.FacedownEncounters.Count;
            g.CompleteSideSchemePublic(kangScheme);
            Check(g.Active.FacedownEncounters.Count == facedownBefore + 1,
                "① 캉의 지배 격파: 뒷면 조우 카드 정확히 1장",
                (g.Active.FacedownEncounters.Count - facedownBefore).ToString());

            // gmw 핸들러(16178a 바둔의 맹공) — 각 플레이어 1장 드로우만.
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.Form = Form.Hero;
            ui.Chooser = p => 0;
            Card blitz = g.NewCard("16178a");
            blitz.Zone = Zone.Play;
            blitz.Threat = 1;
            g.SideSchemes.Add(blitz);
            int handBefore = g.Hand.Count;
            g.CompleteSideSchemePublic(blitz);
            Check(g.Hand.Count == handBefore + 1,
                "① 바둔의 맹공 격파: 카드 정확히 1장 드로우",
                (g.Hand.Count - handBefore).ToString());

            Section("봇 검수 ② 코스믹 존재·제로 — 빼지 않고 옮기면 복제된다");

            // 인비트위너(21042) — 플레이하면 조우 덱에만 있어야 한다.
            g = NewSetup(ui, "ebony_maw", Difficulty.Normal, "black_order", "adam-warlock");
            g.Form = Form.Hero;
            ui.Chooser = p => 0;
            Card cosmic = GiveCard(g, "21042");
            g.PlayCard(cosmic);
            Check(g.EncounterDeck.Count(c => ReferenceEquals(c, cosmic)) == 1,
                "② 인비트위너 플레이: 조우 덱에 정확히 1장");
            Check(!g.Discard.Contains(cosmic) && !g.Hand.Contains(cosmic) &&
                  !g.EncounterDiscard.Contains(cosmic),
                "② 인비트위너 플레이: 버린 더미·손패에 남지 않는다");

            // 제로(40174) — 격파 시 조우 덱으로 섞이면 조우 버린 더미에 남지 않는다.
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.Form = Form.Hero;
            ui.Chooser = p => 0;
            g.Hand.Clear();
            Card zero = g.NewCard("40174");
            zero.Zone = Zone.Play;
            zero.MaxHp = zero.Def.Hp;
            zero.EngagedWith = g.Active;
            g.Minions.Add(zero);
            g.DefeatMinion(zero);
            Check(g.EncounterDeck.Count(c => ReferenceEquals(c, zero)) == 1 &&
                  !g.EncounterDiscard.Contains(zero),
                "② 제로 격파: 조우 덱에만 있고 조우 버린 더미와 겹치지 않는다");

            Section("봇 검수 ⑥ 고유 동료 플레이 검사 + 포로 FaceDown");

            // 네뷸라 하수인이 먼저 있으면 네뷸라 동료를 낼 수 없다.
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.Form = Form.Hero;
            Card nebulaMinion = g.NewCard("18026");
            nebulaMinion.Zone = Zone.Play;
            nebulaMinion.MaxHp = nebulaMinion.Def.Hp;
            nebulaMinion.EngagedWith = g.Active;
            g.Minions.Add(nebulaMinion);
            Card nebulaAlly = GiveCard(g, "18002");
            Check(g.DuplicateUniqueInPlay(nebulaAlly),
                "⑥ 네뷸라 하수인이 있으면 네뷸라 동료는 고유 중복");
            Check(g.PlayBlockReason(nebulaAlly) != null,
                "⑥ 네뷸라 동료 플레이가 사전 차단된다");

            // 가모라 하수인이 먼저 있으면 가모라 동료를 낼 수 없다.
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.Form = Form.Hero;
            Card gamoraMinion = g.NewCard("22028");
            gamoraMinion.Zone = Zone.Play;
            gamoraMinion.MaxHp = gamoraMinion.Def.Hp;
            gamoraMinion.EngagedWith = g.Active;
            g.Minions.Add(gamoraMinion);
            Card gamoraAlly = GiveCard(g, "22002");
            Check(g.DuplicateUniqueInPlay(gamoraAlly) && g.PlayBlockReason(gamoraAlly) != null,
                "⑥ 가모라 하수인이 있으면 가모라 동료 플레이가 차단된다");

            // 빌런과 같은 이름의 동료는 허용된다(빌런 예외 유지).
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.Form = Form.Hero;
            Card nebulaVillain = g.NewCard("16088");
            nebulaVillain.Zone = Zone.Play;
            nebulaVillain.MaxHp = nebulaVillain.Def.Hp;
            g.Villain = nebulaVillain;
            Card nebulaAlly2 = GiveCard(g, "18002");
            Check(!g.DuplicateUniqueInPlay(nebulaAlly2),
                "⑥ 빌런 네뷸라와 같은 이름의 동료는 허용된다");

            // 포로 동료(04107) — 음모 아래 뒷면이고 고유 검사를 막지 않는다.
            g = NewSetup(ui, "taskmaster", Difficulty.Normal, "hydra_patrol", "hawkeye");
            g.Form = Form.Hero;
            ui.Chooser = p => 0;
            Card captured = g.NewCard("04107");
            g.PutSideScheme(captured, "테스트", true);
            Card captive = captured.Attachments.FirstOrDefault();
            Check(captive != null && captive.FaceDown,
                "⑥ 히드라에게 붙잡히다: 포로 동료가 뒷면으로 놓인다");
            if (captive != null)
            {
                Card sameName = g.NewCard(captive.Def.Code);
                Check(!g.DuplicateUniqueInPlay(sameName),
                    "⑥ 뒷면 포로 동료는 같은 이름 카드의 진입을 막지 않는다");
            }

            // 하이드라 감옥(04122)·고속도로 강도(01166) — 아래 뒷면 카드 FaceDown.
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.Form = Form.Hero;
            ui.Chooser = p => 0;
            Card prison = g.NewCard("04122");
            g.PutSideScheme(prison, "테스트", true);
            Check(prison.Attachments.Count > 0 && prison.Attachments.All(a => a.FaceDown),
                "⑥ 하이드라 감옥: 아래 동료가 뒷면으로 놓인다");

            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.Form = Form.Hero;
            ui.Chooser = p => 0;
            Card robbery = g.NewCard("01166");
            g.PutSideScheme(robbery, "테스트", true);
            Check(robbery.Attachments.Count > 0 && robbery.Attachments.All(a => a.FaceDown),
                "⑥ 고속도로 강도: 손패 카드가 뒷면으로 놓인다");
            // 격파해 손으로 돌아오면 앞면으로 풀린다(ResetCard).
            Card hidden = robbery.Attachments.FirstOrDefault();
            g.CompleteSideSchemePublic(robbery);
            Check(hidden == null || (g.Hand.Contains(hidden) && !hidden.FaceDown),
                "⑥ 고속도로 강도 격파: 뒷면 카드가 앞면으로 손에 돌아온다");
        }
    }
}
