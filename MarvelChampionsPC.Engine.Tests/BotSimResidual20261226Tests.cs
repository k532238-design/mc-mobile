using System;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// 봇 전 조합 잔여 이상 2건(2026-12-26) 원인 확정·수정.
    /// 1) 피닉스 vs hela expert seed 3130231 — 전사한 전사로 하수인이 된
    ///    플레이어 동료(밴시 34014)가 정신 지배로 다시 동료가 된 뒤 격파되면
    ///    조우 버린 더미로 가 재섞여 조우 덱을 오염시켰다. 구원(51036)도 같은 패턴.
    /// 2) 스파이더햄 vs kang normal seed 26404172 — 캉 (I) 격파 시 메인 음모가
    ///    시나리오 전용 경로로 교체돼 이전 단계 장착물(감시 30019)이 증발했다.
    /// </summary>
    public static partial class Program
    {
        private static void BotSimResidual20261226(StubUi ui)
        {
            Section("봇 잔여 이상 2026-12-26 — 전환 동료 버림·메인 음모 교체 장착물");
            ui.MultiChooser = null; ui.PayOverride = null; ui.OptionalDiscardChooser = null;
            ui.Chooser = p => p.Cancelable ? -1 : 0;

            // ── 1a) 동료 → 하수인 → 정신 지배 동료 → 격파 버림: 소유자 버린 더미.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "", "spider-man", 62620);
                Card banshee = g.NewCard("34014");
                banshee.Zone = Zone.Play;
                banshee.Owner = g.Active;
                g.Play.Add(banshee);
                Card fallen = g.NewCard("21153");
                g.V35TurnAllyIntoMinion(banshee, fallen, "Undead", g.Active, "전사한 전사");
                Check(banshee.AsMinion && g.Minions.Contains(banshee),
                    "전사한 전사 — 동료가 하수인이 됨");
                g.W63ConvertMinionToAlly(banshee);
                Check(g.Play.Contains(banshee) && banshee.OriginalDef != null,
                    "정신 지배 — 하수인이 지배 동료가 됨");
                g.W63DiscardControlledAlly(banshee);
                Check(g.Active.Discard.Contains(banshee) && !g.EncounterDiscard.Contains(banshee)
                      && !banshee.AsMinion && banshee.Def.Kind == CardType.Ally,
                    "지배 동료 격파 — 플레이어 동료는 소유자 버린 더미로",
                    $"zone={banshee.Zone}");
            }

            // ── 1b) 조우 하수인 → 정신 지배 동료 → 격파 버림: 조우 버린 더미 유지.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "", "spider-man", 62621);
                Card minion = g.NewCard("01101");   // 하이드라 용병(조우 하수인)
                minion.Zone = Zone.Play;
                minion.EngagedWith = g.Active;
                g.Minions.Add(minion);
                g.W63ConvertMinionToAlly(minion);
                g.W63DiscardControlledAlly(minion);
                Check(g.EncounterDiscard.Contains(minion) && !g.Active.Discard.Contains(minion),
                    "지배 동료 격파 — 조우 하수인은 조우 버린 더미로",
                    $"zone={minion.Zone}");
            }

            // ── 1c) 동료 → 하수인 → 구원 동료 → 격파: 소유자 버린 더미, 구원은 승리 영역.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "", "spider-man", 62622);
                Card ally = g.NewCard("34014");
                ally.Zone = Zone.Play;
                ally.Owner = g.Active;
                g.Play.Add(ally);
                Card fallen = g.NewCard("21153");
                g.V35TurnAllyIntoMinion(ally, fallen, "Undead", g.Active, "전사한 전사");
                Card redemption = g.NewCard("51036");
                redemption.Zone = Zone.Play;
                redemption.Owner = g.Active;
                redemption.Host = ally;
                ally.Attachments.Add(redemption);
                g.W95ConvertToRedeemedAlly(ally, g.Active);
                bool handled = g.W95RedeemedDefeated(ally);
                Check(handled && g.Active.Discard.Contains(ally)
                      && !g.EncounterDiscard.Contains(ally)
                      && g.VictoryDisplay.Contains(redemption),
                    "구원 동료 격파 — 플레이어 동료는 소유자 버린 더미, 구원은 승리 영역",
                    $"zone={ally.Zone}");
            }

            // ── 2) 메인 음모 교체 장착물 정리: 감시는 소유자 버린 더미,
            //       감시 아래는 새 단계로 이월.
            {
                Game g = NewSetup(ui, "kang", Difficulty.Normal, "", "spider-ham", 62623);
                Card overwatch = g.NewCard("30019");
                overwatch.Zone = Zone.Play;
                overwatch.Owner = g.Active;
                overwatch.Host = g.MainScheme;
                g.MainScheme.Attachments.Add(overwatch);
                Card under = g.NewCard("06031");
                under.Zone = Zone.Play;
                under.Owner = g.Active;
                under.Host = g.MainScheme;
                g.MainScheme.Attachments.Add(under);
                Card previous = g.MainScheme;
                Card next = g.NewCard(g.MainStages[1].Code);
                next.Zone = Zone.Play;
                g.DiscardAttachmentsOnMainSchemeAdvance(previous, next);
                Check(g.Active.Discard.Contains(overwatch) && overwatch.Host == null,
                    "메인 음모 교체 — 감시는 소유자 버린 더미로",
                    $"zone={overwatch.Zone}");
                Check(next.Attachments.Contains(under) && under.Host == next,
                    "메인 음모 교체 — 감시 아래는 새 단계로 이월");
            }
        }
    }
}
