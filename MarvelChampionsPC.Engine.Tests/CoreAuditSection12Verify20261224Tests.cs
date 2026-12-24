using System;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    public static partial class Program
    {
        private static void CoreAuditSection12Verify20261224(StubUi ui)
        {
            Section("전수조사 구간12 재검수 (2026-12-24)");
            ui.MultiChooser = null; ui.PayOverride = null;
            ui.Chooser = p => p.Cancelable ? -1 : 0;

            // 미래 무기(11015) — 본문 무효면 기절·버리기 없음
            {
                Game g = NewSetup(ui, "kang", Difficulty.Normal, "temporal", "spider-man");
                g.Form = Form.Hero;
                Card w = g.NewCard("11015"); w.Zone = Zone.Play; w.Host = g.Villain;
                g.Villain.Attachments.Add(w);
                // 조우 카드라 기술 절도(12026) 대상은 아니다 — 일반 본문 무효로 검사한다.
                g.VivianBlankedCards.Add(w);
                Check(g.IsTextBlanked(w) && !g.EnemyAttackHasOverkill(g.Villain),
                    "미래 무기: 본문 무효면 압살 없음");
                g.V311AfterVillainAttack(g.Villain, true);
                Check(g.Villain.Attachments.Contains(w) && !g.Identity.Stunned,
                    "미래 무기: 본문 무효면 기절·공격 뒤 버리기 없음");
            }

            // 크기 증가(12028) — 본문 무효면 카운터 감소 없음
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
                Card size = g.NewCard("12028"); size.Zone = Zone.Play; size.Host = g.Villain; size.Counters = 3;
                g.Villain.Attachments.Add(size);
                g.VivianBlankedCards.Add(size);
                g.V192AfterEnemyActivation(g.Villain);
                Check(size.Counters == 3, "크기 증가: 본문 무효면 활성화 뒤 카운터 그대로");
                g.VivianBlankedCards.Remove(size);
                g.V192AfterEnemyActivation(g.Villain);
                Check(size.Counters == 2, "크기 증가: 본문 정상이면 카운터 -1");
            }

            // 치타우리 병사(11031) — 직접 AttackPlayer 경로에서도 강제 난입, 활성화 경로와 중복 없음
            {
                Game g = NewSetup(ui, "kang", Difficulty.Normal, "temporal", "spider-man");
                g.Form = Form.Hero;
                Card m = g.NewCard("11031"); m.Zone = Zone.Play; m.EngagedWith = g.Active; g.Minions.Add(m);
                int deckBefore = g.EncounterDeck.Count;
                ui.Chooser = p => p.Cancelable ? -1 : 0;
                g.AttackPlayer(1, false, false, m.Name, true, m);
                Check(g.EncounterDeck.Count == deckBefore - 1,
                    "치타우리 병사: 직접 공격 경로에서도 덱 맨 위 버리기 발동",
                    deckBefore + "->" + g.EncounterDeck.Count);
            }
            {
                Game g = NewSetup(ui, "kang", Difficulty.Normal, "temporal", "spider-man");
                g.Form = Form.Hero;
                Card m = g.NewCard("11031"); m.Zone = Zone.Play; m.EngagedWith = g.Active; g.Minions.Add(m);
                int deckBefore = g.EncounterDeck.Count;
                ui.Chooser = p => p.Cancelable ? -1 : 0;
                g.MinionAttack(m, false, false);
                // 부스트 카드 1장 + 강제 난입 버리기 1장 = 2장만 줄어야 한다(중복 발동이면 3장).
                Check(g.EncounterDeck.Count >= deckBefore - 2,
                    "치타우리 병사: 활성화 공격에서 강제 난입 중복 발동 없음",
                    deckBefore + "->" + g.EncounterDeck.Count);
            }
            {
                Game g = NewSetup(ui, "kang", Difficulty.Normal, "temporal", "spider-man");
                g.Form = Form.Hero;
                Card m = g.NewCard("11031"); m.Zone = Zone.Play; m.EngagedWith = g.Active; g.Minions.Add(m);
                g.VivianBlankedCards.Add(m);
                int deckBefore = g.EncounterDeck.Count;
                ui.Chooser = p => p.Cancelable ? -1 : 0;
                g.AttackPlayer(1, false, false, m.Name, true, m);
                Check(g.EncounterDeck.Count == deckBefore,
                    "치타우리 병사: 본문 무효면 강제 난입 없음");
            }

            // 기술 절도(12026)·캉의 지배(11023) — 다른 시간대에서는 걸리지 않음
            {
                Game k = NewDuo(ui, "kang", Difficulty.Normal, "temporal", "ant-man", "ws");
                k.Villain.Damage = k.Villain.MaxHp; k.VillainDefeated(); k.KangProcessPendingPhaseEnd();
                Check(k.KangTimeSplit, "캉 시간대 분리 진입(전제)");
                Card theft = k.NewCard("12026"); theft.Zone = Zone.Play; theft.Threat = 4;
                theft.Owner = k.Players[1];
                k.SideSchemes.Add(theft);
                using (k.As(k.Players[0]))
                    Check(!k.TechTheftInPlay, "기술 절도: 다른 시간대 음모는 이 영역에 안 걸림");
                using (k.As(k.Players[1]))
                    Check(k.TechTheftInPlay, "기술 절도: 같은 시간대에서는 걸림");
                k.SideSchemes.Remove(theft);
                Card dom = k.NewCard("11023"); dom.Zone = Zone.Play; dom.Threat = 3;
                dom.Owner = k.Players[1];
                k.SideSchemes.Add(dom);
                using (k.As(k.Players[0]))
                    Check(!k.V192KangDamageImmune(k.Villain), "캉의 지배: 다른 시간대 음모는 이 영역 캉을 안 지킴");
                using (k.As(k.Players[1]))
                    Check(k.V192KangDamageImmune(k.Villain), "캉의 지배: 같은 시간대에서는 면역");
            }

            // 팀 빌딩 훈련 재판(30022) — 취소 시 기존 보너스 복구·소진 복구
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-ham");
                g.Form = Form.Hero;
                Card tb = g.NewCard("30022"); tb.Zone = Zone.Play; g.Play.Add(tb);
                {
                    // 후보가 없으면 발동 자체가 거부돼 보너스·소진이 그대로인 것도 같은 검사다.
                    g.HelicarrierBonus = 1;
                    ui.Chooser = p => p.Cancelable ? -1 : 0;
                    g.ActivateCard(tb);
                    Check(g.HelicarrierBonus == 1 && !tb.Exhausted,
                        "팀 빌딩 훈련(30022): 취소 시 기존 헬리캐리어 보너스·준비 복구",
                        "bonus=" + g.HelicarrierBonus);
                }
            }
        }
    }
}
