using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// v1.9.10 — 피드백 10건 중 엔진에서 검증할 수 있는 부분.
    ///   · ④ 난이도 정식 표기 — 클리어 기록·기록 요약의 '스탠'
    ///   · ⑤ 보복 발동 시 별도 연출(영웅·동료 카드가 날아가 때리는 모션) 없음
    ///   · ⑧ 단계 전환(플레이어 ↔ 빌런) 시 '단계전환!' 연출
    ///   · ⑨ 조우 카드 추가 공개 문구의 '수렁' 표기
    /// 나머지(칸 크기·간격·배지 배경·토큰·심볼·버튼 위치·확대)는 화면 코드라 verify_ui_v1910.py 로 검사한다.
    /// </summary>
    public static partial class Program
    {
        private static void V1910(StubUi ui)
        {
            Section("v1.9.10 — ④ 난이도 정식 표기(스탠/익스)");
            {
                var prog = Progress.CreateNew();
                prog.AutoSave = false;
                prog.ApplyVictory("spider-man", "rhino", Difficulty.Normal, 12);
                prog.ApplyVictory("spider-man", "rhino", Difficulty.Expert, 9);
                Check(prog.ClearBadge("spider-man", "rhino") == "스탠 12턴 · 익스 9턴",
                    "아이템 4: 클리어 배지가 '스탠 12턴 · 익스 9턴'", prog.ClearBadge("spider-man", "rhino"));
                Check(!prog.ClearBadge("spider-man", "rhino").Contains("노말"),
                    "아이템 4: '노말' 표기가 남지 않는다");

                VictoryReport last = prog.ApplyVictory("captain-marvel", "rhino", Difficulty.Expert, 8);
                Check(last.RecordText == "익스 8턴",
                    "아이템 4: 기록 요약도 '익스 …턴'으로 표기", last.RecordText);
                Check(last.DifficultyName == "익스", "아이템 4: 익스퍼트 판은 '익스'", last.DifficultyName);

                VictoryReport normalRun = prog.ApplyVictory("she-hulk", "rhino", Difficulty.Normal, 7);
                Check(normalRun.DifficultyName == "스탠",
                    "아이템 4: 스탠다드 판은 '스탠'", normalRun.DifficultyName);
                Check(normalRun.RecordText == "스탠 7턴",
                    "아이템 4: 기록 요약도 '스탠 7턴'", normalRun.RecordText);
            }

            Section("v1.9.10 — ⑤ 보복 발동 연출 없음");
            {
                // 블랙 팬서(보복 1) — 빌런의 공격을 그냥 맞으면 빌런이 1 피해를 받는다.
                ui = new StubUi();
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "black-panther");
                g.Form = Form.Hero;
                g.Play.Clear();
                g.Minions.Clear();
                g.Hand.Clear();
                Check(g.HeroRetaliate > 0, "아이템 5: 블랙 팬서는 보복을 가진다", g.HeroRetaliate.ToString());

                ui.Chooser = p => p.Mode == ChoiceMode.Defense ? p.IndexOfTag("none") : 0;
                int hp0 = g.Identity.Damage;
                int villainDmg0 = g.Villain.Damage;
                ui.Anims.Clear();
                g.Log.Clear();
                g.AttackPlayer(3, false, false, "테스트 공격");

                Check(g.Identity.Damage - hp0 == 3, "아이템 5: 공격 피해 3은 그대로 들어간다",
                    (g.Identity.Damage - hp0).ToString());
                Check(g.Villain.Damage - villainDmg0 == 1, "아이템 5: 보복 1 피해는 그대로 준다",
                    (g.Villain.Damage - villainDmg0).ToString());
                Check(!ui.Anims.Any(a => a.StartsWith("HeroStrike|")),
                    "아이템 5: 보복용 영웅 카드 비행 연출(HeroStrike)이 재생되지 않는다",
                    string.Join(" / ", ui.Anims));
                Check(g.Log.Any(l => l.Contains("보복 1")),
                    "아이템 5: 보복 로그는 남는다", string.Join(" / ", g.Log));
            }

            Section("v1.9.10 — ⑧ 단계전환! (플레이어 ↔ 빌런)");
            {
                ui = new StubUi();
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
                g.Form = Form.Hero;
                g.Play.Clear();
                g.Minions.Clear();
                ui.Chooser = p => p.Mode == ChoiceMode.Defense ? p.IndexOfTag("none") : 0;
                ui.Anims.Clear();
                g.EndPlayerPhase();

                List<string> anims = ui.Anims;
                int toVillain = anims.FindIndex(a => a == "PhaseChange|단계전환!");
                int villainTurn = anims.FindIndex(a => a == "BigBanner|적군 턴!");
                int backToPlayer = anims.FindLastIndex(a => a == "PhaseChange|단계전환!");
                int playerTurn = anims.FindIndex(a => a == "Banner|플레이어 페이즈");

                Check(toVillain >= 0, "아이템 8: 빌런 단계로 넘어갈 때 '단계전환!' 연출", string.Join(" / ", anims));
                Check(toVillain >= 0 && villainTurn >= 0 && toVillain < villainTurn,
                    "아이템 8: '단계전환!' 이 '적군 턴!' 보다 먼저 뜬다");
                Check(backToPlayer >= 0 && backToPlayer != toVillain,
                    "아이템 8: 플레이어 단계로 돌아올 때도 '단계전환!' 이 뜬다");
                Check(backToPlayer >= 0 && playerTurn >= 0 && backToPlayer < playerTurn,
                    "아이템 8: '단계전환!' 이 '플레이어 페이즈' 배너보다 먼저 뜬다");
                Check(anims.Count(a => a == "PhaseChange|단계전환!") == 2,
                    "아이템 8: 한 라운드에 두 번(빌런 진입·플레이어 복귀)",
                    anims.Count(a => a == "PhaseChange|단계전환!").ToString());
            }

            Section("v1.9.10 — ⑨ 조우 카드 추가 공개는 '수렁'");
            {
                ui = new StubUi();
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
                g.Form = Form.Hero;
                g.Play.Clear();
                g.Minions.Clear();
                // 불법 무기 공장(01126) — 수렁(조우 카드 +1장)
                Card scheme = g.NewCard("01126");
                g.PutSideScheme(scheme, "테스트");
                Check(g.SideSchemes.Sum(s => s.Def.Hazard) == 1, "아이템 9: 수렁 1이면 조우 카드가 1장 더");

                ui.Chooser = p => p.Mode == ChoiceMode.Defense ? p.IndexOfTag("none") : 0;
                g.Log.Clear();
                g.EndPlayerPhase();

                Check(g.Log.Any(l => l.Contains("추가 조우 카드(수렁)")),
                    "아이템 9: 추가 공개 문구가 '추가 조우 카드(수렁)'",
                    string.Join(" / ", g.Log.Where(l => l.Contains("조우"))));
                Check(!g.Log.Any(l => l.Contains("하자드")),
                    "아이템 9: '하자드' 문구가 남지 않는다");
            }
        }
    }
}
