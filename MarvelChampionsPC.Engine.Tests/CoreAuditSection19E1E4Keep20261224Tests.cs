using System;
using System.Linq;
using MarvelChampionsPC.Engine;
using MarvelChampionsPC.Engine.Cards;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// 전수조사 구간19 일부 E1~E4 킵 수정(2026-12-24) 회귀 테스트.
    /// E1 21043·21050·21055·21061 playBlock 무조건 차단 제거(신비 조건부 검사만)
    /// E2 화이트 타이거(21013) 단계 숫자 = 인쇄 단계 기준
    /// E3 위기 무시 후보 필터(21008 이미 포톤 · 26010 통과하기)
    /// E4 (thwart) 순찰 필터 21008·21039·21049·21050
    /// </summary>
    public static partial class Program
    {
        private static Card S19Minion(Game g, string code, int hp)
        {
            Card m = g.NewCard(code);
            m.Zone = Zone.Play; m.MaxHp = hp; m.Damage = 0; m.EngagedWith = g.Active;
            g.Minions.Add(m);
            return m;
        }

        private static Card S19Scheme(Game g, string code, int threat)
        {
            Card s = g.NewCard(code);
            s.Zone = Zone.Play; s.Threat = threat;
            g.SideSchemes.Add(s);
            return s;
        }

        private static void CoreAuditSection19E1E4Keep20261224(StubUi ui)
        {
            Section("전수조사 구간19 E1~E4 킵 (2026-12-24)");
            ui.MultiChooser = null; ui.PayOverride = null;
            ui.Chooser = p => 0;

            // ── E1: 신비 아이덴티티(아담 워록)는 네 장 모두 데이터 playBlock에 막히지 않는다
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "adam-warlock");
                g.Form = Form.Hero;
                foreach (string code in new[] { "21043", "21050", "21055", "21061" })
                    Check(CardSystem.PlayBlock(g, g.NewCard(code)) == null,
                        $"E1 {code}: 신비 아이덴티티에게 무조건 playBlock 없음");
                foreach (string code in new[] { "21043", "21050", "21055" })
                {
                    Card c = GiveCard(g, code);
                    Check(g.PlayBlockReason(c) == null,
                        $"E1 {code}: 아담 워록(신비)은 플레이 가능", g.PlayBlockReason(c) ?? "");
                }
                // 비신비(스펙트럼)는 조건부 검사로 여전히 막힌다
                Game g2 = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spectrum");
                g2.Form = Form.Hero;
                foreach (string code in new[] { "21043", "21050", "21055", "21061" })
                {
                    Card c = GiveCard(g2, code);
                    string reason = g2.PlayBlockReason(c);
                    // 21061은 난입 전용이라 시점 차단 문구가 먼저 나온다 — 차단 자체를 본다.
                    Check(reason != null && (code == "21061" || reason.Contains("신비")),
                        $"E1 {code}: 비신비 아이덴티티는 플레이 차단", reason ?? "(null)");
                }
            }

            // ── E2: 단계 숫자는 인덱스가 아니라 인쇄 단계
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Expert, "bomb_scare", "spectrum");
                Check(g.VillainStage == 0 && g.VillainStageNumber() == 2,
                    "E2 전문가 시작(II)은 단계 숫자 2", g.VillainStageNumber().ToString());
                var cases = new[]
                {
                    ("01135", 2), ("01136", 3),          // 울트론 II·III (stage 빈 데이터)
                    ("32061", 2), ("32062", 3),          // 세이버투스 II·III
                    ("32085", 2), ("32110", 2),          // 센티넬·마스터 몰드 II
                    ("32139", 2), ("32140", 3),          // 매그니토 II·III
                    ("39013a", 2), ("39024", 3),         // 스파이럴 II·모조 III
                    ("21136a", 1), ("21137a", 1),        // 헬라 A1→B1 모두 1
                    ("32121a", 1), ("39001a", 1),        // 단계 숫자 없음 → 1
                };
                foreach (var (code, want) in cases)
                {
                    g.Villain = g.NewCard(code);
                    Check(g.VillainStageNumber() == want,
                        $"E2 {code} 인쇄 단계 숫자 {want}", g.VillainStageNumber().ToString());
                }
                // 화이트 타이거 실제 드로우 — 전문가 라이노(II)면 2장
                Game g2 = NewSetup(ui, "rhino", Difficulty.Expert, "bomb_scare", "spectrum");
                g2.Form = Form.Hero; g2.Minions.Clear();
                Card tiger = GiveCard(g2, "21013");
                int hand0 = g2.Hand.Count;   // 타이거 포함
                ui.Chooser = p => 0;   // 반응 수락
                g2.PlayCardFree(tiger);
                Check(g2.Hand.Count == hand0 - 1 + 2,
                    "E2 화이트 타이거: 전문가 II단계에서 2장 드로우",
                    "hand " + hand0 + "→" + g2.Hand.Count);
            }

            // ── E3: 이미 포톤인 포톤 스피드는 위기 아이콘이 있어도 메인 음모 후보에 들어간다
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spectrum");
                g.Form = Form.Hero; g.Minions.Clear(); g.Threat = 10;
                g.MtsChangeForm("21003", "테스트");   // 이미 포톤
                Card crisis = S19Scheme(g, "01108", 3);   // 군중 통제 — 위기
                Check(g.CrisisInPlay, "E3 위기 아이콘 음모 존재");
                bool mainOffered = false;
                ui.Chooser = p =>
                {
                    if (p.Options.Any(o => o.Tag == g.MainScheme)) mainOffered = true;
                    int i = p.Options.FindIndex(o => o.Tag == g.MainScheme);
                    return i >= 0 ? i : 0;
                };
                Card ev = GiveCard(g, "21008");
                g.PlayCardFree(ev);
                // 위협 4 + 포톤 형태 반응 1 = 5 제거
                Check(mainOffered && g.Threat == 5,
                    "E3 21008 이미 포톤: 위기 무시하고 메인 음모 위협 제거(10→5)",
                    "mainOffered=" + mainOffered + " threat=" + g.Threat);
            }

            // ── E3 같은 뿌리: 26010 통과하기 — 위기+순찰이어도 메인 음모 후보·제거
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "vision");
                g.FlipForm();   // 투과 상태 셋업
                g.Minions.Clear(); g.Threat = 10;
                S19Minion(g, "16119", 6);          // 순찰
                S19Scheme(g, "01108", 3);          // 위기
                bool mainOffered = false;
                ui.Chooser = p =>
                {
                    if (p.Options.Any(o => o.Tag == g.MainScheme)) mainOffered = true;
                    int i = p.Options.FindIndex(o => o.Tag == g.MainScheme);
                    return i >= 0 ? i : 0;
                };
                Card ev = GiveCard(g, "26010");
                g.PlayCardFree(ev);
                Check(mainOffered && g.Threat == 7,
                    "E3 26010 통과하기: 위기·순찰 무시하고 메인 위협 3 제거(10→7)",
                    "mainOffered=" + mainOffered + " threat=" + g.Threat);
            }

            // ── E4: (thwart) 4장 — 순찰 중 메인 음모 후보 제외, 부가 음모는 제거
            foreach (string code in new[] { "21008", "21039", "21049", "21050" })
            {
                string hero = code == "21008" ? "spectrum" : "adam-warlock";
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", hero);
                g.Form = Form.Hero; g.Minions.Clear(); g.Threat = 10;
                if (code == "21008") g.MtsChangeForm("21003", "테스트");
                S19Minion(g, "16119", 6);          // 순찰
                Card side = S19Scheme(g, "01127", 10);
                bool mainOffered = false;
                ui.Chooser = p =>
                {
                    if (p.Options.Any(o => o.Tag == g.MainScheme)) mainOffered = true;
                    int i = p.Options.FindIndex(o => o.Tag == side);
                    return i >= 0 ? i : 0;   // 버릴 장수 선택은 첫 옵션(최대)
                };
                Card ev = GiveCard(g, code);
                g.PlayCardFree(ev);
                // 21008은 포톤 형태 반응(저지 아님) 1만 메인에서 빠진다.
                Check(!mainOffered && g.Threat == (code == "21008" ? 9 : 10) && side.Threat < 10,
                    $"E4 {code}: 순찰 중 메인 음모 후보 제외, 부가 음모 위협 제거",
                    "mainOffered=" + mainOffered + " threat=" + g.Threat + " side=" + side.Threat);
            }
            ui.Chooser = p => 0;
        }
    }
}
