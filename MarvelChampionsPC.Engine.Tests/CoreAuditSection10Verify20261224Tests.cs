using System;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// 2026-12-24 전수조사 구간 10 재검수 — 영문 원문·현재 코드 직접 대조에서 찾은
    /// 남은 구멍(본문 무효·다른 플레이어 범위·여러 장·특수 방어 후처리) 회귀 테스트.
    /// </summary>
    public static partial class Program
    {
        private static void CoreAuditSection10Verify20261224(StubUi ui)
        {
            Section("전수조사 구간10 재검수 (2026-12-24)");
            ui.MultiChooser = null;
            ui.PayOverride = null;

            // 마법 강화(09010)·최고 마법사(09026) — 본문 무효면 상시 보정 없음
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "doctor-strange");
                g.Form = Form.Hero;
                Card enh = g.NewCard("09010"); enh.Zone = Zone.Play; g.Play.Add(enh);
                Card supreme = g.NewCard("09026"); supreme.Zone = Zone.Play; g.Play.Add(supreme);
                Check(g.Wave1BHeroAtkBonus() == 1 && g.Wave1BHeroDefBonus() == 1
                      && g.Wave1BHeroThwBonus() == 1 && g.Wave1BHandBonus == 1,
                    "마법 강화·최고 마법사: 상시 보정 적용");
                g.Wave1BlankTextThisPhase(enh);
                g.Wave1BlankTextThisPhase(supreme);
                Check(g.Wave1BHeroAtkBonus() == 0 && g.Wave1BHeroDefBonus() == 0
                      && g.Wave1BHeroThwBonus() == 0 && g.Wave1BHandBonus == 0,
                    "마법 강화·최고 마법사: 본문 무효면 보정 없음");
                ui.Chooser = p => p.Cancelable ? -1 : 0;
                g.Wave1BEndOfRound();
                Check(g.Play.Contains(enh),
                    "마법 강화: 본문 무효면 라운드 종료 강제 버림 없음");
            }

            // 아이언맨 동료(09039) 할인·주문 무효화(09030) — 본문 무효면 없음
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "doctor-strange");
                g.Form = Form.Hero;
                Card im = g.NewCard("09039"); im.Zone = Zone.Play; g.Play.Add(im);
                Card upDef = g.NewCard("09010");   // 업그레이드(비용 2)
                Check(g.Wave1BCostReduction(upDef.Def, im) >= 1,
                    "아이언맨 동료: 동료 장착 할인 적용");
                g.Wave1BlankTextThisPhase(im);
                Check(g.Wave1BCostReduction(upDef.Def, im) == 0,
                    "아이언맨 동료: 본문 무효면 할인 없음");

                Card nullify = g.NewCard("09030"); nullify.Zone = Zone.Play; g.Play.Add(nullify);
                Card ev = GiveCard(g, "09004");
                g.Wave1BlankTextThisPhase(nullify);
                Check(!g.Wave1BEventPlayedSideEffects(ev) && g.Play.Contains(nullify),
                    "주문 무효화: 본문 무효면 강제 난입 없음");
            }

            // 위도우의 이빨(08010) — 같은 플레이어의 여러 장이 각각 반응
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "bwid");
                g.Form = Form.Hero;
                Card bite1 = g.NewCard("08010"); bite1.Zone = Zone.Play; g.Play.Add(bite1);
                Card bite2 = g.NewCard("08010"); bite2.Zone = Zone.Play; g.Play.Add(bite2);
                Card minion = g.NewCard("01129"); minion.Zone = Zone.Play; g.Minions.Add(minion);   // 체력 7 — 2장 다 맞아도 남음
                ui.Chooser = p => p.Title == "위도우의 이빨" ? 0 : (p.Cancelable ? -1 : 0);
                g.OfferPreparationMinionEnter(minion);
                Check(minion.Damage == 4 && minion.Stunned
                      && g.Discard.Contains(bite1) && g.Discard.Contains(bite2),
                    "위도우의 이빨: 2장이 각각 피해 2+기절",
                    "dmg=" + minion.Damage);
            }

            // 첩보(08033) — 다른 플레이어 필드에서도 제시, 뽑기는 소유자
            {
                Game g = NewDuo(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", "bwid");
                var p1 = g.Players[0]; var p2 = g.Players[1];
                Card esp = PutPlayFor(g, p2, "08033");
                int hand2 = p2.Hand.Count;
                ui.Chooser = p => p.Title == "첩보" ? 0 : (p.Cancelable ? -1 : 0);
                bool used;
                using (g.As(p1)) used = g.OfferWave1BSurgeDraw();
                Check(used && p2.Discard.Contains(esp) && p2.Hand.Count == hand2 + 2,
                    "첩보: 다른 플레이어 필드에서 소유자가 2장 뽑음",
                    hand2 + "→" + p2.Hand.Count);
            }

            // 보호의 결계(09007) — 다른 플레이어 손패에서도 난입
            {
                Game g = NewDuo(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", "doctor-strange");
                var p1 = g.Players[0]; var p2 = g.Players[1];
                p1.Form = Form.Hero; p2.Form = Form.Hero;
                Card ward = PutHandFor(g, p2, "09007");
                PutHandFor(g, p2, "01088");   // 에너지 자원(비용 1)
                Card treachery = g.NewCard("01122");
                ui.Chooser = p =>
                {
                    int pick = p.Options.FindIndex(o => o.Tag is ReactionOffer ro && ro.Code == "09007");
                    if (pick >= 0) return pick;
                    return p.Cancelable ? -1 : 0;
                };
                bool canceled;
                using (g.As(p1)) canceled = g.OfferWave1BTreacheryCancel(treachery);
                Check(canceled && p2.Discard.Contains(ward),
                    "보호의 결계: 다른 플레이어 손패에서 배반 취소");
            }

            // 공중 곡예(08006) — 다른 플레이어 필드에서도 부스트 난입, 본문 무효면 제시 없음
            {
                Game g = NewDuo(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", "bwid");
                var p1 = g.Players[0]; var p2 = g.Players[1];
                p1.Form = Form.Hero; p2.Form = Form.Hero;
                Card acro = PutPlayFor(g, p2, "08006");
                Card b1 = g.NewCard("01124");   // 부스트 아이콘 2
                g.BoostCards.Clear(); g.BoostCards.Add(b1);
                int villainDmg = g.Villain.Damage;
                ui.Chooser = p =>
                {
                    int pick = p.Options.FindIndex(o => o.Tag is ReactionOffer ro && ro.Code == "08006");
                    if (pick >= 0) return pick;
                    return p.Cancelable ? -1 : 0;
                };
                int icons;
                using (g.As(p1)) icons = g.OfferWave1BBoostInterrupt(2, b1, false);
                Check(icons == 0 && g.Villain.Damage == villainDmg + 2 && p2.Discard.Contains(acro),
                    "공중 곡예: 다른 플레이어 필드에서 아이콘 취소·피해 2",
                    "icons=" + icons + " dmg=" + (g.Villain.Damage - villainDmg));

                Card acro2 = PutPlayFor(g, p2, "08006");
                g.Wave1BlankTextThisPhase(acro2);
                ui.Prompts.Clear();
                ui.Chooser = p => p.Cancelable ? -1 : 0;
                using (g.As(p1)) g.OfferWave1BBoostInterrupt(2, b1, false);
                Check(!ui.Prompts.Any(p => p.Options.Any(o => o.Tag is ReactionOffer ro && ro.Code == "08006")),
                    "공중 곡예: 본문 무효면 제시 창에 없음");
            }

            // 블랙 위도우 아이덴티티 본문 무효 — 위도우메이커 없음
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "bwid");
                g.Form = Form.Hero;
                Card prep = g.NewCard("08033");
                int villainDmg = g.Villain.Damage;
                ui.Prompts.Clear();
                ui.Chooser = p => 0;
                g.Wave1BlankTextThisPhase(g.Identity);
                g.AfterPreparationTriggered(prep, g.Active);
                Check(g.Villain.Damage == villainDmg
                      && !ui.Prompts.Any(p => p.Title == "위도우메이커"),
                    "위도우메이커: 아이덴티티 본문 무효면 제시 없음");
            }

            // 필사의 방어(09015) 후처리 공용 — 피해 0이면 준비, 피해 있으면 플래그만 거둠
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "doctor-strange");
                g.Form = Form.Hero;
                g.Identity.Exhausted = true;
                g.DesperateDefenseUsed = true;
                ui.Chooser = p => p.Cancelable ? -1 : 0;
                g.ResolveDesperateDefenseReady(0);
                Check(!g.Identity.Exhausted && !g.DesperateDefenseUsed,
                    "필사의 방어: 특수 방어 후처리로 준비");
                g.Identity.Exhausted = true;
                g.DesperateDefenseUsed = true;
                g.ResolveDesperateDefenseReady(2);
                Check(g.Identity.Exhausted && !g.DesperateDefenseUsed,
                    "필사의 방어: 피해 받으면 준비 없음·플래그 거둠");
            }
        }
    }
}
