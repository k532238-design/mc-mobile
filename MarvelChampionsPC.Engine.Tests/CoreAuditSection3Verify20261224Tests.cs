using System;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>2026-12-24 구간 3 재검수에서 찾은 구멍 회귀 테스트.</summary>
    public static partial class Program
    {
        private static void CoreAuditSection3Verify20261224(StubUi ui)
        {
            Section("구간3 재검수 (2026-12-24)");

            // 1. 강화 드론 — 환경이 없으면 버리고 끝(빌런 장착 중복 없음)
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
                g.Form = Form.Hero; g.Hand.Clear();
                ui.Chooser = p => 0;
                Card att = g.NewCard("01142");
                g.ResolveEncounter(att);
                Check(g.EncounterDiscard.Contains(att), "강화 드론: 환경 없으면 조우 버린 더미로");
                Check(!g.Villain.Attachments.Contains(att), "강화 드론: 빌런에게 중복 장착 없음");
            }

            // 2. 울트론 드론 환경 — 2인에서 다른 플레이어가 활성일 때도 찾음 + 본문 무효 강화 드론 보정 없음
            {
                Game g = NewDuo(ui);
                BothHeroes(g);
                Card env = g.NewCard("01140"); env.Zone = Zone.Play;
                g.Players[0].Play.Add(env);
                Card att = g.NewCard("01142"); att.Zone = Zone.Play; att.Host = env;
                env.Attachments.Add(att);
                using (g.As(g.Players[1]))
                {
                    Check(g.UltronDronesEnv == env, "울트론 드론: 다른 플레이어 영역 환경도 찾음");
                    Check(g.DroneBonus == 1, "강화 드론: 2인 다른 활성에서도 +1/+1");
                    g.VivianBlankedCards.Add(att);
                    Check(g.DroneBonus == 0, "강화 드론 본문 무효: +1/+1 없음");
                }
            }

            // 3. 비브라늄 아머·마담 하이드라·휠윈드 본문 무효
            {
                Game g = NewSetup(ui, "ultron", Difficulty.Normal, "under_attack", "spider-man");
                g.Form = Form.Hero; g.Hand.Clear();
                Card armor = g.NewCard("01152"); armor.Zone = Zone.Play; armor.Host = g.Villain;
                g.Villain.Attachments.Add(armor);
                g.VivianBlankedCards.Add(armor);
                ui.Chooser = p => 0;
                g.DealDamage(g.Villain, 1, false, "테스트");
                Check(!g.Villain.Tough, "비브라늄 아머 본문 무효: 강인함 없음");
            }
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "legions_of_hydra", "spider-man");
                g.Form = Form.Hero; g.Hand.Clear(); g.Minions.Clear();
                Card legion = g.NewCard("01180"); legion.Zone = Zone.Play; legion.Threat = 3;
                g.SideSchemes.Add(legion);
                PutMinionForTest(g, "01181");
                Card mh = g.Minions.Last();
                g.VivianBlankedCards.Add(mh);
                ui.Chooser = p => 0;
                g.DealDamage(mh, 1, false, "테스트");
                Check(mh.Damage == 1, "마담 하이드라 본문 무효: 피해 면역 없음");
                g.MinionAttack(mh, false, false);
                Check(legion.Threat == 3, "마담 하이드라 본문 무효: 공격 뒤 위협 없음");
            }
            {
                Game g = NewDuo(ui);
                BothHeroes(g);
                PutMinionForTest(g, "01130");
                Card ww = g.Minions.Last();
                ww.EngagedWith = g.Players[0];
                g.VivianBlankedCards.Add(ww);
                int other = g.Players[1].Identity.Damage;
                ui.Chooser = p => 0;
                using (g.As(g.Players[0])) g.MinionAttack(ww, false, false);
                Check(g.Players[1].Identity.Damage == other, "휠윈드 본문 무효: 다른 히어로 공격 없음");
            }

            // 4. 급강하 습격 부스트 — 다른 플레이어 캐릭터가 피해를 입어도 기절
            {
                Game g = NewDuo(ui);
                BothHeroes(g);
                g.LastAttackDamagedCharacter = g.Players[1].Identity;
                ui.Chooser = p => 0;
                g.BoostCards.Clear(); g.BoostCards.Add(g.NewCard("01168"));
                using (g.As(g.Players[0]))
                    g.ResolveBoostEffects(false);
                Check(g.Players[1].Identity.Stunned,
                    "급강하 습격 부스트: 다른 플레이어 히어로도 기절");
            }

            // 5. 거미줄 결박 취소 — 직전 공격 판정이 남지 않음
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "masters_of_evil", "ghost-spider", 25);
                g.Form = Form.Hero; g.Hand.Clear(); g.Minions.Clear();
                PutMinionForTest(g, "01129");
                Card m = g.Minions.Last();
                g.LastMinionAttackMade = true;   // 직전 공격이 있었다고 가정
                g.TestAddToHand("27006");
                g.TestAddToHand("27021");   // 정신 자원(요구 자원)
                ui.Chooser = p => 0;   // 거미줄 결박 사용
                g.MinionAttack(m, false, false);
                Check(!g.LastMinionAttackMade,
                    "거미줄 결박 취소: LastMinionAttackMade가 직전 값으로 남지 않음");
            }

            // 6. 전기 채찍·허를 찔림 — 다른 플레이어 동료에게 장착했지만 조종자는 나인 업그레이드 포함
            {
                Game g = NewDuo(ui);
                BothHeroes(g);
                Card ally = g.NewCard("01050"); ally.Zone = Zone.Play; ally.MaxHp = ally.Def.Hp;
                g.Players[1].Play.Add(ally);
                Card up = g.NewCard("01074"); up.Zone = Zone.Play; up.Host = ally;
                up.Owner = g.Players[0];
                ally.Attachments.Add(up);
                ui.Chooser = p => 0;   // 피해 선택
                using (g.As(g.Players[0]))
                {
                    Check(g.HoodControlledCards(CardType.Upgrade).Contains(up),
                        "조종 업그레이드: 다른 플레이어 동료 장착분 포함");
                    g.ResolveEncounter(g.NewCard("01173"));
                    Check(g.Players[0].Identity.Damage == 1,
                        "전기 채찍: 다른 플레이어 동료 장착 업그레이드도 장수 포함",
                        g.Players[0].Identity.Damage.ToString());
                }
            }

            // 7. 울트론의 분노 히어로 — 실제 입힌 피해만큼 버림(측정 프레임)
            {
                Game g = NewSetup(ui, "ultron", Difficulty.Normal, "under_attack", "spider-man");
                g.Form = Form.Hero; g.Hand.Clear(); g.Minions.Clear();
                g.EncounterDeck.Clear();
                for (int i = 0; i < 8; i++) { Card f = g.NewCard("01098"); f.Zone = Zone.EncounterDeck; g.EncounterDeck.Add(f); }
                int deck = g.Deck.Count;
                int discard = g.Discard.Count;
                ui.Chooser = p => 0;
                g.ResolveEncounter(g.NewCard("01145"));
                int dealt = g.LastActivationMeasure.DamageDealt;
                // 덱은 드론 등장 등으로도 줄 수 있어 버린 더미 증가분으로 본다.
                Check(dealt > 0 && g.Discard.Count - discard >= dealt,
                    "울트론의 분노: 입힌 피해만큼 버림",
                    "dealt=" + dealt + " deck " + deck + "→" + g.Deck.Count);
            }
        }
    }
}
