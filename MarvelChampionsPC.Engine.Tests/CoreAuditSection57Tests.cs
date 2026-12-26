using System;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// 전수조사 구간57 — 시빌 워 스파이더우먼 리더·표준 PVP 저항군 (2026-12-25).
    /// E1 스파이더맨 아이덴티티 공격, E2 뿔피리 강제 난입, E3 거리의 디펜더스
    /// 부스트 없음, E4 임페리우스 렉스 이번 활성화 부스트, P1 변형 선택,
    /// P2 스파이더우먼 고정 모듈.
    /// </summary>
    public static partial class Program
    {
        private static void CoreAuditSection57_20261225(StubUi ui)
        {
            Section("전수조사 구간57 (2026-12-25)");
            ui.MultiChooser = null; ui.PayOverride = null;
            ui.Chooser = p =>
            {
                int i = p.Options.FindIndex(o => (o.Label ?? "").Contains("그냥 맞는다"));
                return i >= 0 ? i : 0;
            };

            // E1 — 얽혀 버림이 아이덴티티에 붙어 있어도 스파이더맨이 공격한다.
            {
                Game g = NewSetup(ui, "spider_woman_leader", Difficulty.Normal,
                    "spider_man_modular", "spider-man", 57);
                g.Form = Form.Hero;
                g.Hand.Clear();
                g.Identity.Status = Status.None;
                Card tangled = g.NewCard("56181");
                tangled.Host = g.Identity;
                g.Identity.Attachments.Add(tangled);
                Card spidey = g.NewCard("56180");
                spidey.Zone = Zone.Play;
                spidey.EngagedWith = g.Active;
                g.Minions.Add(spidey);
                int damageBefore = g.Identity.Damage;
                int facedownBefore = g.Active.FacedownEncounters.Count;
                g.W103MinionRevealed(spidey);
                Check(g.Identity.Damage == damageBefore + 2,
                    "E1 스파이더맨이 얽혀 버림 장착 아이덴티티를 공격해 피해 2",
                    $"damage {damageBefore}->{g.Identity.Damage}");
                Check(g.Active.FacedownEncounters.Count == facedownBefore,
                    "E1 공격이 이루어져 뒷면 조우 지급 분기로 가지 않음");
            }

            // E1b — 얽혀 버림이 아무 데도 없으면 덱에서 찾아 뒷면으로 준다(기존 동작 유지).
            {
                Game g = NewSetup(ui, "spider_woman_leader", Difficulty.Normal,
                    "spider_man_modular", "spider-man", 57);
                g.Form = Form.Hero;
                g.EncounterDeck.RemoveAll(c => c.Def != null && c.Def.Code == "56181");
                g.EncounterDeck.Insert(0, g.NewCard("56181"));
                Card spidey = g.NewCard("56180");
                spidey.Zone = Zone.Play;
                spidey.EngagedWith = g.Active;
                g.Minions.Add(spidey);
                int facedownBefore = g.Active.FacedownEncounters.Count;
                g.W103MinionRevealed(spidey);
                Check(g.Active.FacedownEncounters.Count == facedownBefore + 1,
                    "E1b 공격 대상이 없으면 얽혀 버림을 찾아 뒷면 조우로 지급");
            }

            // E2 — 뿔피리 장착 캐릭터가 암약하면 강인함을 얻는다(네이머·적 리더).
            {
                Game g = NewSetup(ui, "captain_america_leader", Difficulty.Normal,
                    "new_avengers", "spider-man", 57);
                g.Form = Form.AlterEgo;
                Card namor = g.NewCard("56160");
                namor.Zone = Zone.Play;
                namor.EngagedWith = g.Active;
                namor.Status = Status.None;
                Card horn = g.NewCard("56162");
                horn.Host = namor;
                namor.Attachments.Add(horn);
                g.Minions.Add(namor);
                g.MinionActivation(namor);
                Check(namor.Tough, "E2 네이머가 암약하면 뿔피리 강제 난입으로 강인함");

                g.Villain.Status = Status.None;
                Card horn2 = g.NewCard("56162");
                horn2.Host = g.Villain;
                g.Villain.Attachments.Add(horn2);
                g.VillainScheming("구간57 테스트");
                Check(g.Villain.Tough, "E2 적 리더가 암약하면 뿔피리 강제 난입으로 강인함");
            }

            // E3 — 거리의 디펜더스: 하수인 없으면 적 리더 활성화에 부스트 없음(기수정 확인),
            // 악당 하수인 활성화에도 부스트 없음.
            {
                Game g = NewSetup(ui, "spider_woman_leader", Difficulty.Normal,
                    "spider_man_modular", "spider-man", 57);
                g.Form = Form.Hero;
                g.Hand.Clear();
                g.Identity.Status = Status.None;
                g.Minions.Clear();
                g.EncounterDeck.Insert(0, g.NewCard("56146"));   // 부스트 3
                int deckBefore = g.EncounterDeck.Count;
                int damageBefore = g.Identity.Damage;
                g.W103StreetDefenders();
                Check(g.EncounterDeck.Count == deckBefore,
                    "E3 하수인 없을 때 적 리더 활성화에 부스트 카드 미소비");
                Check(g.Identity.Damage == damageBefore + g.Villain.Def.Atk,
                    "E3 적 리더 공격 피해는 인쇄 공격력만",
                    $"damage {damageBefore}->{g.Identity.Damage}");

                Card namor = g.NewCard("56160");   // 악당(Villainous)
                namor.Zone = Zone.Play;
                namor.EngagedWith = g.Active;
                namor.Status = Status.None;
                g.Minions.Add(namor);
                deckBefore = g.EncounterDeck.Count;
                damageBefore = g.Identity.Damage;
                g.W103StreetDefenders();
                Check(g.EncounterDeck.Count == deckBefore,
                    "E3 악당 하수인 활성화에도 부스트 카드 미소비");
                Check(g.Identity.Damage == damageBefore + namor.Def.Atk,
                    "E3 악당 하수인 공격 피해는 인쇄 공격력만",
                    $"damage {damageBefore}->{g.Identity.Damage}");
                Check(g.W84SkipMinionBoost == null,
                    "E3 부스트 금지 플래그가 다음 활성화로 새지 않음");
            }

            // E4 — 임페리우스 렉스 ★부스트는 이번 활성화에 부스트 1장을 더한다.
            {
                Game g = NewSetup(ui, "captain_america_leader", Difficulty.Normal,
                    "new_avengers", "spider-man", 57);
                g.Form = Form.Hero;
                g.Hand.Clear();
                g.Identity.Status = Status.None;
                g.Minions.Clear();
                g.EncounterDeck.Insert(0, g.NewCard("56146"));   // 부스트 3 (추가분)
                g.EncounterDeck.Insert(0, g.NewCard("56163"));   // 부스트 1 + ★추가
                int damageBefore = g.Identity.Damage;
                g.VillainAttacks("구간57 테스트");
                // 셋업 부가 음모의 증폭 1이 부스트 카드 2장마다 +1씩 붙는다.
                Check(g.Identity.Damage == damageBefore + g.Villain.Def.Atk + 1 + 3 + 2,
                    "E4 이번 활성화에 부스트 2장(1+3, 증폭 +2)이 모두 반영",
                    $"damage {damageBefore}->{g.Identity.Damage}");
                Check(g.VillainExtraBoostCards == 0,
                    "E4 추가 부스트가 다음 활성화로 이월되지 않음");
            }

            // P1 — 저항군 변형 메인 음모도 게임 시작 때 고를 수 있다(메인 음모 선택).
            {
                Game g = NewSetupMainScheme(ui, "spider_woman_leader", "spider_man_modular",
                    "56199b", "56202b");
                Check(g.MainScheme.Def.Code == "56199b" && g.MainStages[1].Code == "56202b"
                      && g.MainStages[1].Lose,
                    "P1 스파이더우먼 변형 메인 음모(단결 촉구·탈옥 작전) 선택 가능");
            }

            // P2 — 스파이더우먼 사전 구성 고정 모듈 4개.
            {
                var scenario = CardDatabase.Scenarios.First(s => s.Key == "spider_woman_leader");
                Check(scenario.FixedModules.Count == 4 &&
                      scenario.FixedModules.Contains("spider_man_modular") &&
                      scenario.FixedModules.Contains("defenders") &&
                      scenario.FixedModules.Contains("hells_kitchen") &&
                      scenario.FixedModules.Contains("cloak_and_dagger_modular"),
                    "P2 스파이더우먼 고정 모듈 4개");
            }

            ui.Chooser = p => 0;
        }
    }
}
