using System;
using System.Linq;
using System.Text.Json.Nodes;
using MarvelChampionsPC.Engine;
using MarvelChampionsPC.Mobile.Bridge;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>UI 버튼 전수 점검(2026-12-26) — 버튼 없음/눌러도 무효인 경로 수정 검증.
    /// PC 버튼 목록 자체는 엔진 테스트에서 컴파일되지 않으므로 PC 컴파일과 코드 대조로
    /// 확인하고, 여기서는 엔진 디스패치·스냅샷 경로가 실제로 닿는지를 검증한다.</summary>
    public static partial class Program
    {
        private static string LogSince(Game g, int before)
        {
            return string.Join(" / ", g.Log.Skip(Math.Max(0, before)));
        }

        private static void UiButtonAudit20261226(StubUi ui)
        {
            Section("UI 버튼 전수 점검 (2026-12-26)");
            ui.MultiChooser = null; ui.PayOverride = null;
            ui.Chooser = p =>
            {
                for (int i = 0; i < p.Options.Count; i++) if (p.Options[i].Enabled) return i;
                return p.Options.Count > 0 ? 0 : -1;
            };

            // 1) 모바일 영능 디스패치 8종 — 전에는 "특별한 행동이 없습니다"만 나왔다.
            var mobileDispatch = new[]
            {
                ("adam-warlock", true, "21031a 아담 워록 전투 마법사"),
                ("adam-warlock", false, "21031b 아담 워록 생명의 화신"),
                ("war-machine", false, "23001b 제임스 로즈"),
                ("valkyrie", true, "25001a 발키리 죽음의 감지"),
                ("valkyrie", false, "25001b 브룬힐데 오늘은 아니야"),
                ("vision", true, "26001a 비전 밀도 조작"),
                ("ghost-spider", false, "27001b 그웬 스테이시 멀티버스"),
                ("magik", true, "45030a 매직 덱 맨 위 플레이"),
            };
            foreach (var (hero, heroForm, label) in mobileDispatch)
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", hero, 626);
                g.Active.Form = heroForm ? Form.Hero : Form.AlterEgo;
                int before = g.Log.Count;
                if (heroForm) g.HeroSpecial(); else g.AlterEgoSpecial();
                string log = LogSince(g, before);
                Check(!log.Contains("특별한 행동이 없습니다"),
                    "모바일 영능 연결: " + label, log);
            }

            // 2) PC 버튼이 없던 아이덴티티 행동 8종 — 엔진 행동 자체가 동작하는지.
            var pcButtons = new[]
            {
                ("domino", true, "40037a 도미노 카드 교환"),
                ("domino", false, "40037b 니나 서먼 카드 교환"),
                ("daredevil", true, "60001a 데어데블 초인적인 감각"),
                ("x23", false, "43001b 로라 키니 버린 더미 섞기"),
                ("deadpool", false, "44001b 웨이드 윌슨 네 번째 벽 부수기"),
                ("jessica-jones", false, "61001b 제시카 존스 잠행 모드"),
                ("luke-cage", false, "62001b 루크 케이지 버스타인 프로세스 찾기"),
                ("iron-fist", false, "64001b 대니 랜드 명상"),
            };
            foreach (var (hero, heroForm, label) in pcButtons)
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", hero, 627);
                g.Active.Form = heroForm ? Form.Hero : Form.AlterEgo;
                int before = g.Log.Count;
                if (heroForm) g.HeroSpecial(); else g.AlterEgoSpecial();
                string log = LogSince(g, before);
                Check(!log.Contains("특별한 행동이 없습니다"),
                    "PC 버튼 추가 행동 동작: " + label, log);
            }

            // 3) 시스템 충격(21185) — PlayCard(모바일 손패 탭)가 일상 행동으로 돌린다.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 628);
                g.Active.Form = Form.AlterEgo;
                foreach (Card c in g.Hand.ToList()) g.DiscardFromHand(c);
                Card shock = g.NewCard("21185");
                shock.Zone = Zone.Hand; shock.Owner = g.Active; g.Active.Hand.Add(shock);
                Card mental = g.NewCard("01089");   // 천재(정신 자원 2)
                mental.Zone = Zone.Hand; mental.Owner = g.Active; g.Active.Hand.Add(mental);
                int before = g.Log.Count;
                bool played = g.PlayCard(shock);
                string log = LogSince(g, before);
                Check(played && !g.Active.Hand.Contains(shock),
                    "21185 시스템 충격: PlayCard로 일상 행동이 발동돼 손을 떠남", log);
                Check(log.Contains("시스템 충격") && !log.Contains("발동하지 않습니다"),
                    "21185 시스템 충격: 효과 없이 소모되지 않음", log);
            }

            // 4) 아이덴티티 비업그레이드 장착물(유혹 25032)이 모바일 스냅샷 업그레이드
            //    더미에 activatable로 실린다(전에는 hero.attachments에만 있어 안 보였다).
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 629);
                g.Active.Form = Form.AlterEgo;
                Card sed = g.NewCard("25032");
                sed.Zone = Zone.Play; sed.Host = g.Identity; g.Identity.Attachments.Add(sed);
                JsonObject snap = BoardSnapshot.Build(g, 0, false);
                var ups = snap["upgrades"] as JsonArray;
                JsonObject row = ups == null ? null
                    : ups.OfType<JsonObject>().FirstOrDefault(o => (string)o["uid"] == sed.Uid);
                Check(row != null, "25032 유혹: 모바일 스냅샷 업그레이드 더미에 실림");
                Check(row != null && row["activatable"] != null && (bool)row["activatable"],
                    "25032 유혹: 일상 형태에서 activatable");
                Check(g.CanActivate(sed) && g.AbilityBlockReason(sed) == null,
                    "25032 유혹: 일상 행동 해제 판정(PC 형태 게이트 제거 근거)");
            }

            // 5) 동료 장착 행동 업그레이드(스카이 사이클 04015) 발동 가능 판정
            //    (PC 장착 탭 클릭 일반화 근거).
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 630);
                g.Active.Form = Form.Hero;
                Card ally = g.NewCard("01020");
                ally.Zone = Zone.Play; ally.Owner = g.Active; g.Active.Play.Add(ally);
                ally.Exhausted = true;
                Card cycle = g.NewCard("04015");
                cycle.Zone = Zone.Play; cycle.Host = ally; ally.Attachments.Add(cycle);
                Check(g.CanActivate(cycle), "04015 스카이 사이클: 동료 장착 상태에서 발동 가능");
                g.ActivateCard(cycle);
                Check(!ally.Exhausted, "04015 스카이 사이클: 장착된 동료 준비");
            }

            // 6) 환경 카드는 상대 플레이어 영역에 있어도 스냅샷에 실린다.
            {
                Game g = NewDuo(ui, "rhino", Difficulty.Normal, "bomb_scare",
                    "spider-man", "captain-marvel", 631);
                g.ActiveIndex = 0;
                Card env = g.NewCard("01140");   // 울트론 드론(환경)
                env.Zone = Zone.Play; env.Owner = g.Players[1]; g.Players[1].Play.Add(env);
                JsonObject snap = BoardSnapshot.Build(g, 0, false);
                var envs = snap["environments"] as JsonArray;
                Check(envs != null && envs.OfType<JsonObject>()
                        .Any(o => (string)o["uid"] == env.Uid),
                    "환경 카드: 상대 영역에 있어도 모바일 선반에 실림");
            }
        }
    }
}
