using System.Linq;
using System.Reflection;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// 봇 전 조합 이상 3건(2026-12-26) 원인 확정·수정.
    /// 1) captain-marvel vs stop_the_presses expert seed 5046629 — 전진(01186) 유실.
    /// 3) adam-warlock vs stop_the_presses normal seed 33182836 — 허를 찔림(01188) 유실.
    ///    조우 단계에서 로비 로버트슨 반응으로 체력 카운터가 0이 돼 데일리 뷰글
    ///    서포트가 떠나 패배했는데, 호출처가 뒷면 목록에서 뺀 카드를 공개하려다
    ///    RevealDealtEncounterCard 가 GameEnded 로 조기 반환해 카드가 증발했다.
    /// 2) echo vs thunderbolts normal seed 31013030 — 문스톤(50139) 중복.
    ///    취소된 플레이/발동 안에서 지원대 하수인이 교전해 포인터가 지워진 뒤
    ///    롤백이 장착물 목록만 되돌리고 EngagedWith·W93SupportMinion 을
    ///    되돌리지 않아, 교전 중이면서 지원대 부착물인 상태가 남았다.
    /// 검사기 오탐이 아니라 둘 다 실제 상태 버그였다.
    /// </summary>
    public static partial class Program
    {
        private static void BotSimAnomaly20261226(StubUi ui)
        {
            Section("봇 이상 2026-12-26 — 로비 패배 유실·지원대 롤백 중복");
            ui.MultiChooser = null; ui.PayOverride = null; ui.OptionalDiscardChooser = null;
            ui.Chooser = p => 0;

            // ── 1·3) 로비 반응 도중 패배 — 배분된 뒷면 카드는 뒷면 목록에 남는다.
            {
                Game g = NewSetup(ui, "stop_the_presses", Difficulty.Normal, "tombstone", "spider-man", 62630);
                g.Form = Form.Hero;
                g.Play.RemoveAll(c => new[] { "60153", "60154", "60155", "60156" }.Contains(c.Def.Code));
                Card robbie = g.NewCard("60156");
                robbie.Zone = Zone.Play;
                robbie.Owner = g.Active;
                robbie.Counters = 1;   // 반응 1회로 체력 카운터 0 → 서포트 이탈 패배
                g.Play.Add(robbie);
                Card dealt = g.EncounterDeck[0];
                g.DealEncounterCards();
                Check(g.GameEnded, "로비 카운터 0 — 데일리 뷰글 이탈로 패배");
                Check(g.Active.FacedownEncounters.Contains(dealt) && g.IsCardInAnyZone(dealt),
                    "로비 패배 — 배분된 뒷면 조우 카드가 유실되지 않음",
                    $"facedown={g.Active.FacedownEncounters.Count}");
            }

            // ── 1·3 안전망) 게임 종료 상태로 공개를 시도한 고아 카드는 보관소에 남는다.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 62631);
                Card orphan = g.EncounterDeck[0];
                g.EncounterDeck.RemoveAt(0);
                g.GameEnded = true;
                g.RevealDealtEncounterCard(orphan, "조우 카드", g.Active);
                Check(g.DealtEncounterCards.Contains(orphan) && g.IsCardInAnyZone(orphan),
                    "종료 상태 공개 시도 — 고아 카드가 배분 보관소에 남음");
                Card inPlay = g.NewCard("01121");
                inPlay.Zone = Zone.Play;
                g.Minions.Add(inPlay);
                g.RevealDealtEncounterCard(inPlay, "조우 카드", g.Active);
                Check(!g.DealtEncounterCards.Contains(inPlay) && g.Minions.Contains(inPlay),
                    "종료 상태 공개 시도 — 이미 구역에 있는 카드는 중복 보관하지 않음");
            }

            // ── 2) 취소 롤백 — 지원대 하수인의 교전·포인터까지 되돌아온다.
            {
                Game g = NewSetup(ui, "thunderbolts", Difficulty.Normal, "gravitational_pull", "spider-man", 62632);
                Card support = g.W93Support;
                Card attached = g.W93SupportMinion;
                Check(support != null && attached != null && support.Attachments.Contains(attached)
                      && attached.EngagedWith == null,
                    "썬더볼트 셋업 — 지원대 장착 하수인 확인");
                if (support != null && attached != null)
                {
                    MethodInfo snapshot = typeof(Game).GetMethod("SnapshotPlay",
                        BindingFlags.NonPublic | BindingFlags.Instance);
                    MethodInfo restore = typeof(Game).GetMethod("RestorePlay",
                        BindingFlags.NonPublic | BindingFlags.Instance);
                    object txn = snapshot.Invoke(g, null);
                    // 취소된 플레이 안에서 일어난 일을 재현: 공격받아 지원대에서 교전.
                    g.W93EngageFromSupport(attached, g.Active);
                    Check(g.W93SupportMinion == null && attached.EngagedWith == g.Active
                          && !support.Attachments.Contains(attached),
                        "지원대 교전 — 장착 해제·포인터 비움·교전 상대 설정");
                    restore.Invoke(g, new[] { txn });
                    Check(g.W93SupportMinion == attached && attached.EngagedWith == null
                          && support.Attachments.Contains(attached) && attached.Host == support
                          && g.W93IsSupportMinion(attached),
                        "취소 롤백 — 지원대 장착·포인터·교전 상대가 함께 복원됨",
                        $"pointer={(g.W93SupportMinion != null ? g.W93SupportMinion.Name : "-")}, " +
                        $"engaged={(attached.EngagedWith != null ? attached.EngagedWith.Label : "-")}");
                }
            }
            ui.Chooser = p => 0;
        }
    }
}
