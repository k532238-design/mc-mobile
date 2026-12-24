using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>2026-12-24 구간 8 재검수(원문·코드 직접 대조)에서 찾은 구멍 회귀 테스트.</summary>
    public static partial class Program
    {
        private static void CoreAuditSection8Verify20261224(StubUi ui)
        {
            Section("전수조사 구간8 재검수 (2026-12-24)");

            // 1. 형태 유전(05001a) — 아이덴티티 본문 무효면 반응 없음
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "ms-marvel");
                g.Form = Form.Hero;
                Card ev = g.NewCard("05003"); ev.Zone = Zone.Discard; g.Discard.Add(ev);
                g.VivianBlankedCards.Add(g.Identity);
                ui.Prompts.Clear();
                ui.Chooser = p => 0;
                g.OfferMorphogenetics(ev);
                Check(!ui.Prompts.Any(p => p.Title == "형태 유전") && g.Discard.Contains(ev),
                    "형태 유전: 아이덴티티 본문 무효면 제시 없음");
            }

            // 2. 레드 대거(05002) — 본문 무효면 난입 없음 / 만능 2개는 서로 다른 종류로 인정
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "ms-marvel");
                Card dagger = g.NewCard("05002"); dagger.Zone = Zone.Play; g.Play.Add(dagger);
                g.VivianBlankedCards.Add(dagger);
                ui.Prompts.Clear();
                ui.Chooser = p => 0;
                Check(!g.OfferRedDaggerSave(dagger) && !ui.Prompts.Any(p => p.Title == "레드 대거"),
                    "레드 대거: 본문 무효면 제시 없음");

                Game g2 = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "ms-marvel");
                Card dagger2 = g2.NewCard("05002"); dagger2.Zone = Zone.Play; g2.Play.Add(dagger2);
                g2.Hand.Clear();
                Card wild2 = g2.NewCard("01044"); wild2.Zone = Zone.Hand; g2.Hand.Add(wild2); // 비브라늄 만능 2
                ui.Chooser = p => 0;
                ui.PayOverride = r =>
                {
                    if (r.Title != "레드 대거") return null;
                    var res = new PaymentResult();
                    var w = r.Options.FirstOrDefault(o => o.Type == "wild" && o.Value >= 2);
                    if (w != null) res.Used.Add(w);
                    return res;
                };
                bool saved = g2.OfferRedDaggerSave(dagger2);
                ui.PayOverride = null;
                Check(saved && g2.Hand.Contains(dagger2),
                    "레드 대거: 만능 자원 2개로 서로 다른 종류 2개를 채울 수 있음");
            }

            // 3. 레이디 시프(06002) — 본문 무효면 반응 없음 / 다른 플레이어 토르 준비
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "thor");
                g.Form = Form.Hero;
                g.Identity.Exhausted = true;
                Card sif = GiveCard(g, "06002");
                g.VivianBlankedCards.Add(sif);
                ui.Prompts.Clear();
                ui.Chooser = p => 0;
                g.PlayCard(sif);
                Check(!ui.Prompts.Any(p => p.Title.Contains("레이디 시프")) && g.Identity.Exhausted,
                    "레이디 시프: 본문 무효면 제시 없음");

                Game g2 = NewDuo(ui, "rhino", Difficulty.Normal, "bomb_scare", "thor", "spider-man");
                using (g2.As(g2.Players[0])) { g2.Form = Form.Hero; g2.Identity.Exhausted = true; }
                using (g2.As(g2.Players[1]))
                {
                    Card sif2 = GiveCard(g2, "06002");
                    ui.Chooser = p => 0;
                    g2.PlayCard(sif2);
                }
                Check(!g2.Players[0].Identity.Exhausted,
                    "레이디 시프: 다른 플레이어가 써도 토르를 준비시킴");
            }

            // 4. 발키리(06012) — 본문 무효면 등장 반응 없음
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "thor");
                g.Form = Form.Hero;
                Card minion = g.NewCard("01124"); minion.Zone = Zone.Play; g.Minions.Add(minion);
                Card valk = GiveCard(g, "06012");
                g.VivianBlankedCards.Add(valk);
                ui.Prompts.Clear();
                ui.Chooser = p => 0;
                g.PlayCard(valk);
                Check(!ui.Prompts.Any(p => p.Title.Contains("발키리")) && minion.Damage == 0,
                    "발키리: 본문 무효면 제시 없음");
            }

            // 5. 토머스 에디슨(05027) — 본문 무효면 면역 없음
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "ms-marvel");
                Card ed = g.NewCard("05027"); ed.Zone = Zone.Play; ed.EngagedWith = g.Active; g.Minions.Add(ed);
                Card other = g.NewCard("01124"); other.Zone = Zone.Play; other.EngagedWith = g.Active; g.Minions.Add(other);
                Check(g.Wave1DamageImmune(ed), "토머스 에디슨: 다른 하수인과 교전 중이면 면역");
                g.VivianBlankedCards.Add(ed);
                Check(!g.Wave1DamageImmune(ed), "토머스 에디슨: 본문 무효면 면역 없음");
            }
        }
    }
}
