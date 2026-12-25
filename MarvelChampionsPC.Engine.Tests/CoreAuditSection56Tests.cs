using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// 전수조사 구간56 — 시빌 워 캡틴 마블·캡틴 아메리카 리더 (2026-12-25).
    /// E1은 정리 2단계 B13 수정 확인, E2 1B 공개 셋업, E3 버린 더미 탐색,
    /// E4 에너지 채널 압살, P2 고정 모듈, A1/A3/A4/A5, T3 이야기 문단.
    /// </summary>
    public static partial class Program
    {
        private static void CoreAuditSection56_20261225(StubUi ui)
        {
            Section("전수조사 구간56 (2026-12-25)");
            ui.MultiChooser = null; ui.PayOverride = null;
            ui.Chooser = p => 0;

            // E1 — 번개 같은 정의 일상 형태 책략에도 부스트 카드 없음(기수정 확인).
            {
                Game g = NewSetup(ui, "iron_man_leader", Difficulty.Normal, "mighty_avengers", "spider-man", 56);
                g.Minions.Clear();
                g.Villain.Attachments.Clear();
                g.Form = Form.AlterEgo;
                int threatBefore = g.Threat;
                int deckBefore = g.EncounterDeck.Count;
                g.W102Treachery(g.NewCard("56089"));
                Check(g.Threat == threatBefore + g.Villain.Def.Sch,
                    "E1 일상 형태 책략은 부스트 없이 암약 수치만 위협");
                Check(g.EncounterDeck.Count == deckBefore,
                    "E1 일상 형태 책략에 부스트 카드 미소비");
            }

            // E2 — 셋업에서 1B 공개될 때 해결(캡틴 마블·캡틴 아메리카).
            {
                Game g = NewSetup(ui, "captain_marvel_leader", Difficulty.Normal, "cape_killer", "spider-man", 56);
                Check(g.Active.FacedownEncounters.Count == 1,
                    "E2 캡틴 마블 셋업 1B 공개로 뒷면 조우 1장");
                Game g2 = NewSetup(ui, "captain_america_leader", Difficulty.Normal, "new_avengers", "spider-man", 56);
                Check(g2.Active.FacedownEncounters.Count == 1,
                    "E2 캡틴 아메리카 셋업 1B 공개로 뒷면 조우 1장");
                // P2 — 고정 모듈 4개가 조우 덱 구성에 들어간다.
                var scenario = CardDatabase.Scenarios.First(s => s.Key == "captain_america_leader");
                Check(scenario.FixedModules.Count == 4 &&
                      scenario.FixedModules.Contains("new_avengers") &&
                      scenario.FixedModules.Contains("atlanteans"),
                    "P2 캡틴 아메리카 고정 모듈 4개");
            }

            // E3 — 이니셔티브는 버린 카드 더미의 부가 음모도 찾는다.
            {
                Game g = NewSetup(ui, "captain_marvel_leader", Difficulty.Normal, "cape_killer", "spider-man", 56);
                g.EncounterDeck.RemoveAll(c => c.Def != null && c.Def.Kind == CardType.SideScheme);
                Card scheme = g.NewCard("56104");
                g.EncounterDiscard.Add(scheme);
                int before = g.Active.FacedownEncounters.Count;
                g.W102MainSchemeRevealed(g.NewCard("56123b"));
                Check(g.Active.FacedownEncounters.Count == before + 1 &&
                      !g.EncounterDiscard.Contains(scheme),
                    "E3 이니셔티브가 버린 더미 부가 음모를 찾아 나눠줌");
            }

            // E4 — 에너지 채널 반격이 아이덴티티를 향해도 압살(동료 방어 초과 피해).
            {
                Game g = NewSetup(ui, "captain_marvel_leader", Difficulty.Normal, "cape_killer", "spider-man", 56);
                g.Form = Form.Hero;
                Card ally = g.NewCard("01002");   // 블랙 캣
                ally.Zone = Zone.Play;
                ally.Owner = g.Active;
                ally.MaxHp = 1;
                g.Play.Add(ally);
                // 부스트 0 카드만 남겨 공격력을 인쇄값으로 고정한다.
                g.EncounterDeck.RemoveAll(c => c.Def == null || c.Def.Boost > 0);
                int identityDamageBefore = g.Identity.Damage;
                g.Hand.Clear();
                ui.Chooser = p =>
                {
                    int i = p.Options.FindIndex(o => (o.Label ?? "").Contains("동료가 방어") ||
                                                     (o.Label ?? "").Contains(ally.Name));
                    return i >= 0 ? i : 0;
                };
                g.W102LeaderAttacksCharacter(g.Identity, "에너지 채널", overkill: true);
                ui.Chooser = p => 0;
                Check(!g.Play.Contains(ally) && g.Discard.Contains(ally), "E4 방어 동료 격파");
                Check(g.Identity.Damage > identityDamageBefore,
                    "E4 압살 초과 피해가 아이덴티티에게 넘어감");
            }

            // A1 — 목록 밖 모듈러 하수인의 공개될 때도 재해결한다.
            {
                Game g = NewSetup(ui, "iron_man_leader", Difficulty.Normal, "mighty_avengers", "spider-man", 56);
                g.Form = Form.Hero;
                Card minion = g.NewCard("45056");   // 심: 공개될 때 메인 음모 위협 2
                minion.Zone = Zone.Play;
                minion.MaxHp = minion.Def.Hp;
                minion.EngagedWith = g.Active;
                g.Minions.Add(minion);
                int threatBefore = g.Threat;
                int facedownBefore = g.Active.FacedownEncounters.Count;
                g.W102Treachery(g.NewCard("56076"));
                Check(g.Threat == threatBefore + 2,
                    "A1 마이티 어벤져스가 목록 밖 하수인 공개될 때도 해결");
                Check(g.Active.FacedownEncounters.Count == facedownBefore,
                    "A1 해결한 능력이 있어 쇄도 없음");
            }

            // A3 — 지지 세력 규합은 플레이어 선택 없이 위쪽 하수인부터 나눠준다.
            {
                Game g = NewSetup(ui, "captain_america_leader", Difficulty.Normal, "new_avengers", "spider-man", 56);
                int promptsBefore = ui.Prompts.Count;
                int before = g.Active.FacedownEncounters.Count;
                g.W103MainSchemeRevealed(g.NewCard("56141b"));
                Check(g.Active.FacedownEncounters.Count == before + 1 &&
                      ui.Prompts.Count == promptsBefore,
                    "A3 지지 세력 규합 선택 창 없이 나눠줌");
            }

            // A4 — 에너지 채널은 이벤트 공격 뒤에도 카운터가 놓인다(공용 경로 1회).
            {
                Game g = NewSetup(ui, "captain_marvel_leader", Difficulty.Normal, "cape_killer", "spider-man", 56);
                Card channel = g.W102EnergyChannel;
                Check(channel != null, "A4 에너지 채널 장착 확인");
                int before = channel.Counters;
                g.W102AfterAnyAttack(g.Identity, g.Villain);
                Check(channel.Counters == before + 1,
                    "A4 모든 공격 뒤 에너지 카운터 +1");
            }

            // A5 — (attack) 라벨 능력 피해는 디코이가 방지한다.
            {
                Game g = NewSetup(ui, "iron_man_leader", Difficulty.Normal, "mighty_avengers", "spider-man", 56);
                Card decoy = g.NewCard("56084");
                decoy.Zone = Zone.Play;
                decoy.Host = g.Villain;
                g.Villain.Attachments.Add(decoy);
                int damageBefore = g.Villain.Damage;
                using (g.EffectScope(g.NewCard("01018")))
                    g.DealDamage(g.Villain, 3, false, "시험 (attack)");
                Check(g.Villain.Damage == damageBefore &&
                      !g.Villain.Attachments.Contains(decoy),
                    "A5 라벨 공격 피해를 디코이가 방지하고 버려짐");
            }

            // T3 — 2A 이야기 문단은 flavor 한글, text는 비어 있다.
            Check(string.IsNullOrEmpty(CardDatabase.Get("56097a").Text) &&
                  (CardDatabase.Get("56097a").Flavor ?? "").Contains("아이언맨"),
                "T3 등록 찬성파 전술 2A 이야기 flavor 한글");
            Check(string.IsNullOrEmpty(CardDatabase.Get("56142a").Text) &&
                  (CardDatabase.Get("56142a").Flavor ?? "").Contains("캡틴 아메리카"),
                "T3 저항군 전술 2A 이야기 flavor 한글");
        }
    }
}
