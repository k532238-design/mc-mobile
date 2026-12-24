using System;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>2026-12-24 구간 4 재검수에서 찾은 구멍 회귀 테스트.</summary>
    public static partial class Program
    {
        private static void CoreAuditSection4Verify20261224(StubUi ui)
        {
            Section("구간4 재검수 (2026-12-24)");

            // 1. 꼬리 휘두르기 — 소진한 스콜피온도 카드 효과로 공격한다
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "a_mess_of_things", "spider-man");
                g.Form = Form.Hero; g.Hand.Clear(); g.Minions.Clear();
                PutMinionForTest(g, "02038");
                Card scorpion = g.Minions.Last(); scorpion.EngagedWith = g.Active;
                scorpion.Exhausted = true;
                int dmg = g.Identity.Damage;
                ui.Chooser = p => p.Mode == ChoiceMode.Defense ? p.IndexOfTag("none") : 0;
                g.ResolveEncounter(g.NewCard("02040"));
                Check(g.Identity.Damage > dmg, "꼬리 휘두르기: 소진한 스콜피온도 공격",
                    (g.Identity.Damage - dmg).ToString());
                Check(scorpion.Exhausted, "꼬리 휘두르기: 소진 상태 유지");
            }

            // 2. 꼬리 휘두르기 — 공격이 취소되면 당신은 기절한다
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "a_mess_of_things", "spider-man");
                g.Form = Form.Hero; g.Hand.Clear(); g.Minions.Clear();
                PutMinionForTest(g, "02038");
                Card scorpion = g.Minions.Last(); scorpion.EngagedWith = g.Active;
                Card web = g.NewCard("01009"); web.Zone = Zone.Play; web.Host = scorpion;
                scorpion.Attachments.Add(web);
                ui.Chooser = p => p.Mode == ChoiceMode.Defense ? p.IndexOfTag("none") : 0;
                g.ResolveEncounter(g.NewCard("02040"));
                Check(g.Identity.Stunned, "꼬리 휘두르기: 공격 취소 시 기절");
            }

            // 3. 협박 — 실제 뒷면 부스트 카드가 빌런에게 간다
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "running_interference", "spider-man");
                g.Form = Form.Hero; g.Hand.Clear();
                int deck = g.EncounterDeck.Count;
                ui.Chooser = p => 0;
                ui.PayOverride = r => new PaymentResult { Cancelled = true };
                g.ResolveEncounter(g.NewCard("02035"));
                ui.PayOverride = null;
                Check(g.Villain.FacedownBoosts.Count == 1 && g.EncounterDeck.Count == deck - 1,
                    "협박: 뒷면 부스트 카드 1장을 빌런에게 줌",
                    g.Villain.FacedownBoosts.Count + "/" + g.EncounterDeck.Count);
                Check(g.VillainExtraBoostCards == 0, "협박: 카운터 방식 아님");
            }

            // 4. 고블린 네이션 본문 무효 — +1 ATK 없음 (빌런·하수인·표시값)
            {
                Game g = NewSetup(ui, "mutagen_formula", Difficulty.Normal, "goblin_gimmicks", "spider-man");
                g.Form = Form.Hero; g.Hand.Clear(); g.Minions.Clear();
                Card nation = g.NewCard("02027"); nation.Zone = Zone.Play; nation.Threat = 3;
                g.SideSchemes.Add(nation);
                PutMinionForTest(g, "02023");
                Card goblin = g.Minions.Last();
                int villainAtk = g.VillainAtk;
                int minionAtk = g.MinionAtk(goblin);
                g.VivianBlankedCards.Add(nation);
                Check(g.VillainAtk == villainAtk - 1, "고블린 네이션 본문 무효: 빌런 +1 없음");
                Check(g.MinionAtk(goblin) == minionAtk - 1, "고블린 네이션 본문 무효: 하수인 표시 +1 없음");
            }

            // 5. 꽁꽁 묶인 본문 무효 — 준비·형태 제한 없음
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "a_mess_of_things", "spider-man");
                g.Form = Form.Hero; g.Hand.Clear();
                ui.Chooser = p => 0;
                g.ResolveEncounter(g.NewCard("02048"));
                Card tied = g.Play.FirstOrDefault(c => c.Def.Code == "02048");
                g.VivianBlankedCards.Add(tied);
                g.SyncTiedUpLocks();
                Check(!g.TiedUpInPlay && !g.Identity.CannotReadyLocked,
                    "꽁꽁 묶인 본문 무효: 제한 없음");
                g.Identity.Exhausted = true;
                g.Identity.Exhausted = false;
                Check(!g.Identity.Exhausted, "꽁꽁 묶인 본문 무효: 준비 가능");
            }

            // 6. 호박 폭탄 두 장 — 각각 폭발, 본문 무효면 폭발 없음
            {
                Game g = NewSetup(ui, "mutagen_formula", Difficulty.Normal, "goblin_gimmicks", "spider-man");
                g.Form = Form.AlterEgo; g.Hand.Clear(); g.Minions.Clear();
                foreach (string code in new[] { "02021", "02034" })
                {
                    Card bomb = g.NewCard(code); bomb.Zone = Zone.Play; bomb.Host = g.Villain;
                    g.Villain.Attachments.Add(bomb);
                }
                ui.Chooser = p => 0;
                g.AfterVillainAttackWave1(false, "테스트");
                Check(!g.Villain.Attachments.Any(a => a.Def.Code == "02021" || a.Def.Code == "02034"),
                    "호박 폭탄: 두 장 모두 폭발해 버려짐");
                Check(g.Identity.Damage >= 4, "호박 폭탄: 간접 피해 2+2",
                    g.Identity.Damage.ToString());
            }

            // 7. 스콜피온 본문 무효 — 공격 뒤 기절 강제 반응 없음
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "a_mess_of_things", "spider-man");
                g.Form = Form.Hero; g.Hand.Clear(); g.Minions.Clear();
                PutMinionForTest(g, "02038");
                Card scorpion = g.Minions.Last(); scorpion.EngagedWith = g.Active;
                g.VivianBlankedCards.Add(scorpion);
                ui.Chooser = p => p.Mode == ChoiceMode.Defense ? p.IndexOfTag("none") : 0;
                g.MinionAttack(scorpion, false, false);
                Check(g.Identity.Damage > 0 && !g.Identity.Stunned,
                    "스콜피온 본문 무효: 피해는 입고 기절은 없음");
            }
        }
    }
}
