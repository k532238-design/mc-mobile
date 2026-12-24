using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>전수조사 구간 21 재검수 — 남은 구멍 수정 킵(2026-12-24).</summary>
    public static partial class Program
    {
        private static void CoreAuditSection21Verify20261224(StubUi ui)
        {
            Section("전수조사 구간21 재검수 (2026-12-24)");
            ui.MultiChooser = null; ui.PayOverride = null;
            ui.Chooser = p => p.Cancelable ? -1 : 0;

            // E2 — 폭풍은 모듈러로 다른 시나리오에 넣어도 적용, 일상 형태는 막지 않는다.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
                Card storm = g.NewCard("21159"); g.PutSideScheme(storm, "테스트");
                g.Form = Form.Hero; g.Identity.Exhausted = true;
                Check(!g.TryReady(g.Identity, "테스트"), "구간21 재검수 E2 — 비MTS 시나리오에서도 폭풍 준비 차단");
                g.Form = Form.AlterEgo;
                Check(g.TryReady(g.Identity, "테스트") && !g.Identity.Exhausted,
                    "구간21 재검수 E2 — 일상 형태 아이덴티티는 폭풍이 막지 않음");
            }

            // E3 — 간접 피해로 나뉜 피해자 전원 기절(21157·06029 공통 기록).
            {
                Game g = NewSetup(ui, "hela", Difficulty.Normal, "frost_giants", "spectrum");
                Card ally = g.NewCard("04032"); ally.Zone = Zone.Play; g.Play.Add(ally);
                g.LastAttackDamagedCharacters = new List<Card> { ally, g.Identity };
                g.LastAttackDamagedCharacter = g.Identity;
                g.LastBoostKind = BoostKind.Attack;
                g.BoostActivatingEnemy = g.Villain;
                Card boost = g.NewCard("21157");
                g.ResolveMtsBoost(boost, true);
                Check(ally.Stunned && g.Identity.Stunned,
                    "구간21 재검수 E3 — 간접 피해 피해자 전원 기절");
            }

            // P1 — 동료 기본 공격(타격 주체 기록)도 환영의 대가 발동.
            {
                Game g = NewSetup(ui, "loki", Difficulty.Normal, "enchantress", "spectrum");
                if (g.Villain.Def.Code == "21160") g.MtsSwapLoki("테스트");
                Card illusion = g.NewCard("21173"); illusion.Zone = Zone.Play;
                illusion.Host = g.Villain; g.Villain.Attachments.Add(illusion);
                Card top = g.NewCard("21174"); top.Zone = Zone.EncounterDeck;
                g.EncounterDeck.Insert(0, top);
                Card ally = g.NewCard("04032"); ally.Zone = Zone.Play; g.Play.Add(ally);
                int before = g.Villain.Damage;
                g.GmwCurrentStrikeAttacker = ally;
                g.DealDamage(g.Villain, 2, false, ally.Name);
                g.GmwCurrentStrikeAttacker = null;
                Check(g.Villain.Damage == before && !g.Villain.Attachments.Contains(illusion),
                    "구간21 재검수 P1 — 동료 기본 공격에도 환영의 대가 발동");
            }

            // 덱 버리기 — 조우 덱이 비어 시작하면 재섞기만 하고 찾지 않는다.
            {
                Game g = NewSetup(ui, "loki", Difficulty.Normal, "enchantress", "spectrum");
                Card side = g.NewCard("21174"); side.Zone = Zone.EncounterDiscard;
                g.EncounterDeck.Clear(); g.EncounterDiscard.Clear(); g.EncounterDiscard.Add(side);
                Card found = g.MtsDigEncounter(c => c.Def.Code == "21174", "테스트");
                Check(found == null && g.EncounterDeck.Contains(side),
                    "구간21 재검수 — 조우 덱 버리기 시작 시 빈 덱은 재섞기만 하고 종료");
            }

            // A2 — 변환 동료의 인쇄 악당은 본문 무효라 부스트를 받지 않는다.
            {
                Game g = NewSetup(ui, "hela", Difficulty.Normal, "frost_giants", "spectrum");
                Card cat = g.NewCard("63016"); cat.AsMinion = true;
                Check(!g.V311IsVillainous(cat),
                    "구간21 재검수 A2 — 변환 동료 인쇄 악당 무효");
            }

            // A3/P2 — 오딘 조우 장착 불가 판정.
            {
                Game g = NewSetup(ui, "hela", Difficulty.Normal, "frost_giants", "spectrum");
                Card odinB = g.NewCard("21139b");
                Check(g.MtsCannotHaveEncounterAttached(odinB),
                    "구간21 재검수 A3 — 오딘 왕 조우 장착 불가");
            }

            // 데이터 — ★Boost 줄 복원.
            {
                Check(CardDatabase.All["21125"].TextEn.Contains("Boost")
                        && CardDatabase.All["21171"].TextEn.Contains("Boost")
                        && CardDatabase.All["21175"].TextEn.Contains("Boost"),
                    "구간21 재검수 데이터 — textEn Boost 줄 복원");
            }
        }
    }
}
