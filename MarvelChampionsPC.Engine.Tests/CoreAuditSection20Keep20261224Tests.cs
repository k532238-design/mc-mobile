using System;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>전수조사 구간 20 확정 E1-E7·판단 P1-P6 킵 수정(2026-12-24) 회귀 테스트.</summary>
    public static partial class Program
    {
        private static void CoreAuditSection20Keep20261224(StubUi ui)
        {
            Section("전수조사 구간20 확정·판단 킵 (2026-12-24)");
            ui.MultiChooser = null; ui.PayOverride = null;
            ui.Chooser = p => p.Cancelable ? -1 : 0;

            // E1 — 신비 아이덴티티는 소환/수호 주문을 플레이할 수 있다
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "adam-warlock");
                g.Form = Form.Hero;
                Check(g.PlayBlockReason(GiveCard(g, "21055")) == null, "E1 소환 주문 신비 플레이 가능");
                Check(MarvelChampionsPC.Engine.Cards.CardSystem.PlayBlock(g, GiveCard(g, "21061")) == null, "E1 수호 주문 무조건 차단 해제(난입 전용)");
            }
            // E1 — 비신비는 차단
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
                g.Form = Form.Hero;
                Check(g.PlayBlockReason(GiveCard(g, "21055")) != null, "E1 소환 주문 비신비 차단");
            }
            // E2 — 코스믹 심문 선동 2
            {
                Game g = NewSetup(ui, "ebony_maw", Difficulty.Normal, "black_order", "adam-warlock");
                int before = g.Threat;
                Card c = g.NewCard("21070");
                g.ResolveEncounter(c);
                Check(g.Threat >= before + 2, "E2 코스믹 심문 선동 2", before + "→" + g.Threat);
            }
            // E4 — 속박 후보 없으면 버려지고 빌런에게 안 붙는다
            {
                Game g = NewSetup(ui, "ebony_maw", Difficulty.Normal, "black_order", "adam-warlock");
                g.Form = Form.AlterEgo;
                foreach (Card a in g.Play.Where(c => c.Def.Kind == CardType.Ally).ToList()) g.Play.Remove(a);
                Card bind = g.NewCard("21083");
                g.AttachEncounter(bind);
                Check(g.Villain == null || !g.Villain.Attachments.Contains(bind), "E4 속박 후보 없으면 빌런 장착 아님");
                Check(g.EncounterDiscard.Contains(bind), "E4 속박 후보 없으면 버림");
            }
            // P6 — 보존 피해 0이어도 제시(취소 선택으로 종료 확인)
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "adam-warlock");
                g.Form = Form.Hero; g.Identity.Damage = 0;
                bool asked = false;
                ui.Chooser = p => { if (p.Title.Contains("보존")) asked = true; return p.Cancelable ? -1 : 0; };
                g.MtsAfterResourceSpent(g.NewCard("21064"));
                Check(asked, "P6 보존 피해 0 제시");
                ui.Chooser = p => p.Cancelable ? -1 : 0;
            }
        }
    }
}
