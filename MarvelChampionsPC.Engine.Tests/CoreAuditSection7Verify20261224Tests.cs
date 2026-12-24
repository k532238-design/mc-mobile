using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>2026-12-24 구간 7 재검수에서 찾은 구멍 회귀 테스트.</summary>
    public static partial class Program
    {
        private static void CoreAuditSection7Verify20261224(StubUi ui)
        {
            Section("구간7 재검수 (2026-12-24)");

            // 데이터: 04130 체력 인당 / 04114~16 특성 Mutate / 2인 시작 위협 인당
            {
                Game g = NewDuo(ui, "red_skull", Difficulty.Normal, "hydra_assault", "spider-man", "iron-man");
                Check(g.NewCard("04130").Def.HpPerHero, "잠자는 자: 체력 5 인당 데이터");
                Check(new[] { "04114", "04115", "04116" }.All(c => g.NewCard(c).Def.Traits.Contains("Mutate")),
                    "졸라 돌연변이 3장: 특성 Mutate");
                Check(g.SideSchemeBaseThreat(g.NewCard("04108")) == 4
                   && g.SideSchemeBaseThreat(g.NewCard("04124")) == 6
                   && g.SideSchemeBaseThreat(g.NewCard("04154")) == 4,
                    "부가 음모 시작 위협: 2인 인당 적용");
            }

            // 04108·04124 본문 무효 — 강제 반응 없음
            {
                Game g = NewSetup(ui, "zola", Difficulty.Normal, "hydra_patrol", "spider-man");
                g.Form = Form.Hero; g.Minions.Clear(); g.EncounterDiscard.Clear();
                Card camp = g.NewCard("04108"); camp.Zone = Zone.Play; camp.Threat = 2; g.SideSchemes.Add(camp);
                Card exp = g.NewCard("04124"); exp.Zone = Zone.Play; exp.Threat = 3; g.SideSchemes.Add(exp);
                Card tech = g.NewCard("04117"); tech.Zone = Zone.EncounterDiscard; g.EncounterDiscard.Add(tech);
                g.VivianBlankedCards.Add(camp); g.VivianBlankedCards.Add(exp);
                Card m = g.NewCard("04152"); m.Zone = Zone.Play; m.MaxHp = m.Def.Hp; g.Minions.Add(m);
                ui.Chooser = p => 0;
                g.OnWave2MinionEnter(m, false);
                Check(!m.Tough, "훈련 캠프 본문 무효: 강인함 없음");
                Check(m.Attachments.Count == 0 && g.EncounterDiscard.Contains(tech),
                    "졸라의 실험 본문 무효: 테크 장착 없음");
            }

            // 04139 본문 무효 — 레드 스컬 피해 면역 없음
            {
                Game g = NewSetup(ui, "red_skull", Difficulty.Normal, "hydra_assault", "spider-man");
                g.Form = Form.Hero;
                Card house = g.SideSchemes.FirstOrDefault(s => s.Def.Code == "04139");
                if (house == null)
                {
                    house = g.NewCard("04139"); house.Zone = Zone.Play; house.Threat = 3; g.SideSchemes.Add(house);
                }
                int before = g.Villain.Damage;
                g.DealDamage(g.Villain, 2, false, "검수");
                Check(g.Villain.Damage == before, "레드 하우스: 레드 스컬 피해 면역");
                g.VivianBlankedCards.Add(house);
                g.DealDamage(g.Villain, 2, false, "검수");
                Check(g.Villain.Damage == before + 2, "레드 하우스 본문 무효: 피해 받음");
            }

            // 개량 업그레이드 본문 무효 — 드로우 반응 없음
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
                g.Form = Form.Hero; g.Play.Clear(); g.Hand.Clear();
                PutPlay(g, "04161b"); Card up = g.Play.First(c => c.Def.Code == "04161b");
                g.VivianBlankedCards.Add(up);
                ui.Chooser = p => 0;
                g.OfferCampaignImprovedDraw("04161b", "방어");
                Check(!up.Exhausted && g.Hand.Count == 0, "개량 방어 업그레이드 본문 무효: 드로우 없음");
            }

            // 04145 — 피해 0으로 줄어도 방어되지 않은 공격이면 서포트 버림 / 본문 무효면 없음
            {
                Game g = NewSetup(ui, "red_skull", Difficulty.Normal, "hydra_assault", "spider-man");
                g.Form = Form.Hero; g.Play.Clear(); g.Minions.Clear();
                PutPlay(g, "01092"); Card sup = g.Play.First(c => c.Def.Code == "01092");
                Card flame = g.NewCard("04145"); flame.Zone = Zone.Play; flame.MaxHp = flame.Def.Hp; g.Minions.Add(flame);
                ui.Chooser = p => 0;
                g.V311AfterUndefendedAttack(flame, 0);
                Check(!g.Play.Contains(sup), "화염 병사: 피해 0이어도 방어되지 않은 공격 뒤 서포트 버림");

                PutPlay(g, "01092"); Card sup2 = g.Play.First(c => c.Def.Code == "01092");
                g.VivianBlankedCards.Add(flame);
                g.V311AfterUndefendedAttack(flame, 3);
                Check(g.Play.Contains(sup2), "화염 병사 본문 무효: 강제 반응 없음");
                Check(!g.V311BoostEffect(flame, false, true), "화염 병사 본문 무효: 부스트 효과 없음");
            }

            // 04161b — 다른 플레이어 동료가 방어하면 그 플레이어 기준으로 제시
            {
                Game g = NewDuo(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", "iron-man");
                var p2 = g.Players[1];
                p2.Form = Form.Hero; p2.Play.Clear(); p2.Hand.Clear();
                Card up = g.NewCard("04161b"); up.Zone = Zone.Play; p2.Play.Add(up);
                Card ally = g.NewCard("01030"); ally.Zone = Zone.Play; ally.MaxHp = ally.Def.Hp; p2.Play.Add(ally);
                g.ActiveIndex = 0; g.Form = Form.Hero;
                ui.Chooser = p => 0;
                g.W73AfterAllyDefended(ally);
                Check(up.Exhausted && p2.Hand.Count == 1, "개량 방어 업그레이드: 동료 조종자 기준으로 드로우");
            }
        }
    }
}
