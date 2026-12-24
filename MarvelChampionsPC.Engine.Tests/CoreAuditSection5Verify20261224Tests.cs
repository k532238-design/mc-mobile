using System;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>2026-12-24 구간 5 재검수에서 찾은 구멍 회귀 테스트.</summary>
    public static partial class Program
    {
        private static void CoreAuditSection5Verify20261224(StubUi ui)
        {
            Section("구간5 재검수 (2026-12-24)");

            // 1. 모킹버드 피해 방지 — 공격은 이루어진 것으로 남는다.
            //    2026-12-24 사용자 정정으로 옛 기대값(공격이 없었던 것)을 교체했다:
            //    원문은 "prevent all damage from this attack"이라 공격 취소가 아니다.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "hawkeye", 51504);
                g.Form = Form.Hero;
                g.Play.Clear(); g.Minions.Clear(); g.Hand.Clear();
                Card mb = g.NewCard("04004"); mb.Zone = Zone.Play; mb.MaxHp = mb.Def.Hp; g.Play.Add(mb);
                Card res = g.NewCard("01088"); res.Zone = Zone.Hand; g.Hand.Add(res);
                int dmg0 = g.Identity.Damage;
                ui.Chooser = p => p.Title == "모킹버드" ? 0
                    : p.Mode == ChoiceMode.Defense ? p.IndexOfTag("none")
                    : p.Cancelable ? -1 : 0;
                g.VillainAttacks("테스트");
                Check(g.LastVillainAttackMade, "04004 재검수: 피해만 방지되고 공격은 이루어진 것");
                Check(g.Identity.Damage == dmg0, "04004 재검수: 공격 피해 0");
                Check(g.Hand.Contains(mb), "04004 재검수: 손으로 복귀");
            }

            // 2. 팔콘 — 첫 음모 선택 취소 시 남은 제거도 접는다
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "captain-america", 51511);
                g.Form = Form.Hero;
                g.Play.Clear(); g.Minions.Clear(); g.Hand.Clear();
                g.EncounterDeck.Clear();
                for (int i = 0; i < 2; i++)
                {
                    Card tr = g.NewCard("01104"); tr.Zone = Zone.EncounterDeck; g.EncounterDeck.Add(tr);
                }
                Card filler = g.NewCard("01153"); filler.Zone = Zone.EncounterDeck; g.EncounterDeck.Add(filler);
                g.Threat = 5;
                ui.Chooser = p => p.Mode == ChoiceMode.TargetScheme ? -1 : 0;
                Card falcon = g.NewCard("03011"); falcon.Zone = Zone.Play; falcon.MaxHp = falcon.Def.Hp;
                g.Play.Add(falcon);
                g.OnAllyEnter(falcon);
                Check(g.Threat == 5, "03011 재검수: 대상 취소 시 남은 위협 제거도 없음",
                    "threat=" + g.Threat);
            }

            // 3. 명예 어벤져 본문 무효 — 특성·체력 보정 없음
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "captain-america", 51525);
                g.Form = Form.Hero;
                g.Play.Clear(); g.Minions.Clear(); g.Hand.Clear();
                Card ally = g.NewCard("01002"); ally.Zone = Zone.Play; ally.MaxHp = ally.Def.Hp; g.Play.Add(ally);
                Card honorary = g.NewCard("03025"); honorary.Zone = Zone.Play; honorary.Host = ally;
                ally.Attachments.Add(honorary);
                g.RefreshGrantedTraits();
                Check(g.HasTrait(ally, "Avenger") && ally.MaxHp == ally.Def.Hp + 1,
                    "03025 재검수: 장착 시 [[어벤져]]·체력 +1");
                g.VivianBlankedCards.Add(honorary);
                g.RefreshGrantedTraits();
                Check(!g.HasTrait(ally, "Avenger"), "03025 재검수: 본문 무효면 [[어벤져]] 없음");
                Check(ally.MaxHp == ally.Def.Hp, "03025 재검수: 본문 무효면 체력 +1 없음",
                    "maxHp=" + ally.MaxHp);
            }

            // 4. 바론 제모 본문 무효 — 저지 차단·신속 없음
            {
                Game g = NewSetup(ui, "crossbones", Difficulty.Normal, "hydra_assault", "iron-man", 51528);
                g.Form = Form.Hero;
                g.Play.Clear(); g.Minions.Clear();
                Card zemo = g.NewCard("03028");
                g.PutMinion(zemo);
                Check(g.ThwartBlockedByZemo, "03028 재검수: 교전 중 저지 차단");
                g.VivianBlankedCards.Add(zemo);
                Check(!g.ThwartBlockedByZemo, "03028 재검수: 본문 무효면 저지 차단 없음");
                int dmg0 = g.Identity.Damage;
                ui.Chooser = p => 0;
                g.ResolveQuickstrike(zemo);
                Check(g.Identity.Damage == dmg0, "03028 재검수: 본문 무효면 신속 공격 없음");
            }

            // 5. 폭발 화살 1인 — 교전하지 않은 하수인은 맞지 않는다
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "hawkeye", 51506);
                g.Form = Form.Hero;
                g.Play.Clear(); g.Minions.Clear(); g.Hand.Clear();
                Card bow = g.NewCard("04002"); bow.Zone = Zone.Play; g.Play.Add(bow);
                Card engaged = g.NewCard("01101"); engaged.Zone = Zone.Play; engaged.MaxHp = engaged.Def.Hp;
                g.Minions.Add(engaged);
                Card apart = g.NewCard("01101"); apart.Zone = Zone.Play; apart.MaxHp = apart.Def.Hp;
                apart.EngagedWith = new PlayerState(g, 99);
                g.Minions.Add(apart);
                ui.Chooser = p => 0;
                Card arrow = GiveCard(g, "04006");
                g.PlayCard(arrow);
                Check(engaged.Damage >= 3 || !g.Minions.Contains(engaged),
                    "04006 재검수: 교전 중인 하수인은 피해 3");
                Check(apart.Damage == 0, "04006 재검수: 교전하지 않은 하수인은 맞지 않는다");
            }

            // 6. 단계 보정 — 동료가 떠나면 단계 끝 이중 차감 없음
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "captain-america", 51515);
                g.Form = Form.Hero;
                g.Play.Clear(); g.Minions.Clear();
                Card ally = g.NewCard("04014"); ally.Zone = Zone.Play; ally.MaxHp = ally.Def.Hp; g.Play.Add(ally);
                g.W5FAddPhaseTemp(ally, 1, 1);
                Check(ally.TempAtk == 1 && ally.TempThw == 1, "03015 재검수: 단계 보정 +1/+1");
                g.ResetCard(ally);
                g.W5FClearPhaseTemp();
                Check(ally.TempAtk == 0 && ally.TempThw == 0,
                    "03015 재검수: 떠난 동료 단계 보정 이중 차감 없음",
                    $"temp {ally.TempAtk}/{ally.TempThw}");
            }

            // 7. 헬멧 — 다른 플레이어 아이덴티티 치명 피해에도 제시
            {
                Game g = NewDuo(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", "captain-america");
                BothHeroes(g);
                PlayerState cap = g.Players[1];
                Card helmet = g.NewCard("03008"); helmet.Zone = Zone.Play; cap.Play.Add(helmet);
                using (g.As(cap)) g.RecalcIdentity();
                cap.Identity.Damage = cap.Identity.MaxHp - 1;
                ui.Chooser = p => 0;
                using (g.As(g.Players[0])) g.DealDamage(cap.Identity, 3, false, "테스트", true);
                Check(!g.GameEnded && !cap.Defeated, "03008 재검수: 다른 플레이어 차례 치명 피해도 헬멧이 구한다");
                Check(cap.Identity.MaxHp - cap.Identity.Damage == 1,
                    "03008 재검수: 체력 1로 버틴다",
                    $"hp={cap.Identity.MaxHp - cap.Identity.Damage}/{cap.Identity.MaxHp}");
            }
        }
    }
}
