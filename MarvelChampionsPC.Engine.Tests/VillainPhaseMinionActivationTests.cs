using System;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// 빌런 페이즈 2단계 — 활성화 도중 교전 상태로 나온 하수인도 같은 단계에서 활성화한다.
    /// (1) 빌런 활성화의 부스트 ★능력으로 나온 하수인
    /// (2) 악당(Villainous — 빌런처럼 부스트 카드를 받는) 하수인의 부스트로 나온 하수인
    /// 이미 활성화한 하수인은 교전 상대가 바뀌어도 다시 활성화하지 않는다.
    /// 2인에서는 새로 나온 하수인이 교전 플레이어의 차례 안에서 활성화해야 한다
    /// (다음 플레이어의 빌런 활성화 뒤로 밀리면 순서가 깨진다).
    ///
    /// 재료: 무기 상인(01121) — ★부스트: 이 카드를 교전 상태로 놓는다.
    ///       에보니 모(21127) — 악당. 그 외 본문 없음.
    ///       무장 경비원(01120) — 부스트 능력 없는 무해한 채움 카드.
    /// 조우 덱은 맨 앞이 먼저 뽑힌다.
    /// </summary>
    public static partial class Program
    {
        private static void SetEncounterDeckTop(Game g, params string[] codes)
        {
            g.EncounterDeck.Clear();
            g.EncounterDiscard.Clear();
            foreach (string code in codes)
            {
                Card c = g.NewCard(code);
                c.Zone = Zone.EncounterDeck;
                g.EncounterDeck.Add(c);
            }
        }

        private static int ActivationLogCount(Game g, string ko)
        {
            return g.Log.Count(l => l == ko + " 활성화");
        }

        private static void VillainPhaseMinionActivation(StubUi ui)
        {
            Section("빌런 페이즈 2단계 — 활성화 도중 나온 하수인 활성화");
            ui.Chooser = DefaultDuoChoice;

            // (1) 빌런 부스트로 나온 하수인 활성화 (1인)
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
                g.Form = Form.Hero;
                g.Minions.Clear();
                g.SideSchemes.Clear();
                // 빌런 부스트 = 무기 상인 → 교전 상태로 놓임. 나머지는 조우 단계용 채움.
                SetEncounterDeckTop(g, "01121", "01120", "01120", "01120");
                g.RunVillainPhase();
                Check(g.Minions.Any(m => m.Def.Code == "01121"),
                    "빌런 부스트로 나온 무기 상인이 교전 상태로 플레이에 남는다");
                Check(ActivationLogCount(g, "무기 상인") == 1,
                    "빌런 부스트로 나온 하수인도 같은 단계에서 활성화",
                    "count=" + ActivationLogCount(g, "무기 상인"));
            }

            // (2) 악당 하수인 부스트로 나온 하수인 활성화 (1인)
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
                g.Form = Form.Hero;
                g.Minions.Clear();
                g.SideSchemes.Clear();
                Card ebony = g.NewCard("21127");
                g.PutMinion(ebony);
                Check(g.V311IsVillainous(ebony), "에보니 모(21127)는 악당 — 활성화 시 부스트 카드를 받는다");
                // 빌런 부스트 = 무장 경비원(무해), 에보니 모 부스트 = 무기 상인 → 교전 상태로 놓임.
                SetEncounterDeckTop(g, "01120", "01121", "01120", "01120", "01120");
                g.RunVillainPhase();
                Check(ActivationLogCount(g, "에보니 모") == 1,
                    "악당 하수인 자신이 활성화한다",
                    "count=" + ActivationLogCount(g, "에보니 모"));
                Check(ActivationLogCount(g, "무기 상인") == 1,
                    "악당 하수인 부스트로 나온 하수인도 같은 단계에서 활성화",
                    "count=" + ActivationLogCount(g, "무기 상인"));
            }

            // (2-순서) 2인 — P1의 악당 하수인 부스트로 나온 하수인은 P1 차례 안에서 활성화한다.
            //          P2 빌런 활성화 뒤로 밀리면 플레이어별 순서가 깨진다.
            {
                Game g = NewDuo(ui);
                BothHeroes(g);
                g.Minions.Clear();
                g.SideSchemes.Clear();
                Card ebony = g.NewCard("21127");
                using (g.As(g.Players[0])) g.PutMinion(ebony);
                // P1 빌런 부스트 = 무장 경비원, 에보니 모 부스트 = 무기 상인,
                // P2 빌런 부스트 = 무장 경비원, 나머지는 조우 단계용 채움.
                SetEncounterDeckTop(g, "01120", "01121", "01120", "01120", "01120", "01120");
                g.RunVillainPhase();
                var villainIdx = g.Log
                    .Select((l, i) => new { l, i })
                    .Where(x => x.l.StartsWith("2) ") && x.l.EndsWith("활성화"))
                    .Select(x => x.i).ToList();
                int armsIdx = g.Log.FindIndex(l => l == "무기 상인 활성화");
                Check(ActivationLogCount(g, "무기 상인") == 1,
                    "2인 — 악당 하수인 부스트로 나온 하수인이 활성화한다",
                    "count=" + ActivationLogCount(g, "무기 상인"));
                Check(villainIdx.Count == 2 && armsIdx > villainIdx[0] && armsIdx < villainIdx[1],
                    "2인 — 새로 나온 하수인은 교전 플레이어(P1) 차례 안에서, P2 빌런 활성화 전에 활성화",
                    $"villain=[{string.Join(",", villainIdx)}], arms={armsIdx}");
            }

            // (3) 이미 활성화한 하수인은 교전 상대가 바뀌어도 재활성화하지 않는다 (2인).
            //     P1 차례에 활성화한 무장 경비원을 P2 빌런 공격 중에 P2 교전으로 옮긴다
            //     (교전 상대를 바꾸는 카드 효과를 흉내낸다).
            {
                Game g = NewDuo(ui);
                BothHeroes(g);
                g.Minions.Clear();
                g.SideSchemes.Clear();
                Card guard = g.NewCard("01120");
                using (g.As(g.Players[0])) g.PutMinion(guard);
                SetEncounterDeckTop(g, "01120", "01120", "01120", "01120",
                                       "01120", "01120", "01120", "01120");
                int defensePrompts = 0;
                ui.Chooser = p =>
                {
                    // 방어 창 순서: 1=P1 빌런 공격, 2=P1 하수인 공격, 3=P2 빌런 공격.
                    if (p.Title == "방어 선택" && ++defensePrompts == 3)
                        guard.EngagedWith = g.Players[1];
                    return DefaultDuoChoice(p);
                };
                g.RunVillainPhase();
                ui.Chooser = DefaultDuoChoice;
                Check(guard.EngagedWith == g.Players[1],
                    "재활성화 검사 전제 — 하수인이 P2 교전으로 옮겨졌다");
                Check(ActivationLogCount(g, "무장 경비원") == 1,
                    "이미 활성화한 하수인은 교전 상대가 바뀌어도 재활성화 없음",
                    "count=" + ActivationLogCount(g, "무장 경비원"));
            }

            // (2-전용 루프) 렉킹 크루 빌런 페이즈에서도 악당 하수인 부스트로 나온 하수인이 활성화한다.
            {
                Game g = NewSetup(ui, "wrecking_crew", Difficulty.Normal, "", "spider-man");
                g.Form = Form.Hero;
                g.Minions.Clear();
                Card ebony = g.NewCard("21127");
                g.PutMinion(ebony);
                // 크루 빌런 부스트 = 무장 경비원, 에보니 모 부스트 = 무기 상인.
                SetEncounterDeckTop(g, "01120", "01121", "01120", "01120", "01120");
                g.RunVillainPhase();
                Check(ActivationLogCount(g, "무기 상인") == 1,
                    "렉킹 크루 — 악당 하수인 부스트로 나온 하수인도 같은 단계에서 활성화",
                    "count=" + ActivationLogCount(g, "무기 상인"));
            }
        }
    }
}
