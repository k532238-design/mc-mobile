using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>전수조사 구간 21 덩어리 C — E7·E8·E9·P4·번역/데이터 킵 수정(2026-12-24) 회귀 테스트.</summary>
    public static partial class Program
    {
        private static void CoreAuditSection21CKeep20261224(StubUi ui)
        {
            Section("전수조사 구간21 덩어리C E7-E9·P4 킵 (2026-12-24)");
            ui.MultiChooser = null; ui.PayOverride = null;
            ui.Chooser = p => p.Cancelable ? -1 : 0;

            // E7 — 21188 소환되어 돌아가다: 2인에서 공개한 플레이어 본인의 네메시스만 소환
            {
                Game g = NewDuo(ui, "rhino", Difficulty.Normal, "bomb_scare", "spectrum", "captain-marvel");
                ui.Chooser = p => p.Cancelable ? -1 : 0;
                // 캡틴 마블(플레이어 2, 네메시스 01177)이 공개 — 스펙트럼의 21027이 나오면 안 된다
                using (g.As(g.Players[1])) g.ResolveEncounter(g.NewCard("21188"));
                Check(g.Minions.Any(m => m.Def.Code == "01177"), "E7 21188 본인 네메시스(01177) 소환");
                Check(!g.Minions.Any(m => m.Def.Code == "21027"), "E7 21188 남의 네메시스(21027) 미소환");
            }

            // E8 — hpPerHero 데이터 4장 + 2인 최대 체력
            {
                foreach (string code in new[] { "21143", "21144", "21145", "21182b" })
                    Check(CardDatabase.Get(code).HpPerHero, "E8 " + code + " hpPerHero 데이터");
                Game g = NewDuo(ui, "hela", Difficulty.Normal, "legions_of_hel", "spectrum", "captain-marvel");
                ui.Chooser = p => p.Cancelable ? -1 : 0;
                Card garm = g.Minions.FirstOrDefault(m => m.Def.Code == "21143");
                Check(garm != null && garm.MaxHp == 8, "E8 가름 2인 체력 8",
                    garm == null ? "없음" : garm.MaxHp.ToString());
                foreach ((string code, int hp) in new[] { ("21144", 10), ("21145", 12), ("21182b", 8) })
                {
                    g.Minions.Clear();   // Elite 중복 진입 차단 회피
                    Card m = g.NewCard(code);
                    g.PutMinion(m);
                    Check(g.Minions.Contains(m) && m.MaxHp == hp, "E8 " + code + " 2인 체력 " + hp,
                        m.MaxHp.ToString());
                }
            }

            // E9 — 21148 헬라의 망토 ★부스트 장착(AttachToVillain 경로) 시 확고 획득으로 기절·혼란 제거
            {
                Game g = NewSetup(ui, "hela", Difficulty.Normal, "legions_of_hel", "spectrum");
                g.AddStatus(g.Villain, Status.Stunned, "기절");
                g.AddStatus(g.Villain, Status.Confused, "혼란");
                Card cloak = g.NewCard("21148");
                g.AttachToVillain(cloak);
                Check(g.Villain.Attachments.Contains(cloak), "E9 망토 장착");
                Check(!g.Villain.Stunned && !g.Villain.Confused
                      && g.Villain.StunCards == 0 && g.Villain.ConfuseCards == 0,
                    "E9 확고 획득 — 기절·혼란 상태 제거");
            }

            // P4 — 로키 장비(21170·21171·21172) 해제 비용: 타 플레이어 대납 없음, 본인 자원 유지
            {
                Game g = NewDuo(ui, "loki", Difficulty.Normal, "enchantress", "spectrum", "captain-marvel");
                g.Form = Form.Hero;
                Card web = PutPlayFor(g, g.Players[0], "01008");   // 웹슈터 — 본인 플레이 영역 자원
                web.Exhausted = false; web.Counters = 3;
                foreach (string code in new[] { "21170", "21171", "21172" })
                {
                    Card gear = g.NewCard(code);
                    gear.Zone = Zone.Play; gear.Host = g.Villain;
                    g.Villain.Attachments.Add(gear);
                }
                var requests = new List<PaymentRequest>();
                ui.Chooser = p => 0;   // "버린다" 선택
                ui.PayOverride = r => { requests.Add(r); return new PaymentResult { Cancelled = true }; };
                using (g.As(g.Players[0])) g.MtsAfterHeroBasicAttackOnVillain(g.Villain);
                ui.PayOverride = null;
                Check(requests.Count == 3, "P4 로키 장비 3장 결제창", requests.Count.ToString());
                Check(requests.All(r => r.Options.All(o => o.Source != "help")),
                    "P4 로키 장비 해제 — 대납 옵션 없음");
                Check(requests.All(r => r.Options.Any(o => o.Source == "hand")),
                    "P4 로키 장비 해제 — 본인 손패 자원 유지");
                Check(requests.All(r => r.Options.Any(o => o.Source == "webshooter")),
                    "P4 로키 장비 해제 — 본인 플레이 영역 자원 유지");
            }

            // P4 — 레이디 시프(21190) 준비 비용: 대납 없음
            {
                Game g = NewDuo(ui, "rhino", Difficulty.Normal, "bomb_scare", "spectrum", "captain-marvel");
                Card sif = PutPlayFor(g, g.Players[0], "21190");
                sif.Exhausted = true;
                PaymentRequest captured = null;
                ui.Chooser = p => p.Cancelable ? -1 : 0;
                ui.PayOverride = r => { captured = r; return new PaymentResult { Cancelled = true }; };
                using (g.As(g.Players[0])) g.ActivateCard(sif);
                ui.PayOverride = null;
                Check(captured != null, "P4 시프 결제창 제시");
                Check(captured != null && captured.Options.All(o => o.Source != "help"),
                    "P4 시프 준비 — 대납 옵션 없음");
                Check(captured != null && captured.Options.Any(o => o.Source == "hand"),
                    "P4 시프 준비 — 본인 손패 자원 유지");
            }

            // P4 — 시스템 충격(21185) 제거 비용: 대납 없음
            {
                Game g = NewDuo(ui, "rhino", Difficulty.Normal, "bomb_scare", "spectrum", "captain-marvel");
                using (g.As(g.Players[0]))
                {
                    g.Form = Form.AlterEgo;
                    Card sys = PutHand(g, "21185");
                    PaymentRequest captured = null;
                    ui.PayOverride = r => { captured = r; return new PaymentResult { Cancelled = true }; };
                    g.V35SystemShockAction(sys);
                    ui.PayOverride = null;
                    Check(captured != null, "P4 시스템 충격 결제창 제시");
                    Check(captured != null && captured.Options.All(o => o.Source != "help"),
                        "P4 시스템 충격 — 대납 옵션 없음");
                    Check(captured != null && captured.Options.Any(o => o.Source == "hand"),
                        "P4 시스템 충격 — 본인 손패 자원 유지");
                }
            }

            // 번역·데이터 — 21146 boostText 카드 이름과 통일
            Check(CardDatabase.Get("21146").BoostText.Contains("나이트소드")
                  && !CardDatabase.Get("21146").BoostText.Contains("밤의 검"),
                "번역 21146 boostText 나이트소드");
        }
    }
}
