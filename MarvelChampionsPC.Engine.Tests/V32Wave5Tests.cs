using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// v3.2 (Wave 5 1/3) — 사악한 동기 5팩 데이터 · 이미지 · 해금 규칙.
    ///  · ① 데이터: 고스트 스파이더·마일즈 + 영웅 팩 4종 + 시나리오 5종·모듈러 13종.
    ///  · ② 해금: 더 후드 클리어 → 샌드맨 + 동봉 영웅, Wave 5 익스 클리어 수만큼 영웅 팩 택1.
    /// </summary>
    public static partial class Program
    {
        private static void V32Wave5(StubUi ui)
        {
            Progress p;
            VictoryReport rep;

            // ══════════════════════════════════════════ 1. 데이터
            Section("v3.2 — Wave 5 데이터: 카드 4,644장(현행 전체) · 영웅 6명 · 시나리오 5종 (1)");

            Check(CardDatabase.All.Count == 4644, "카드 4,644장(현행 전체)", CardDatabase.All.Count.ToString());
            int w5 = CardDatabase.All.Values.Count(d => d.Code.Length >= 2 &&
                ((d.Code[0] == '2' && d.Code[1] >= '7' && d.Code[1] <= '9') || (d.Code[0] == '3' && d.Code[1] >= '0' && d.Code[1] <= '1')));
            Check(w5 == 361, "Wave 5 카드 361장", w5.ToString());

            Check(CardDatabase.HeroDeck("ghost-spider").Hero == "27001a" &&
                  CardDatabase.HeroDeck("miles-morales").Hero == "27030a" &&
                  CardDatabase.HeroDeck("nova").Hero == "28001a" &&
                  CardDatabase.HeroDeck("ironheart").Hero == "29001a" &&
                  CardDatabase.HeroDeck("spider-ham").Hero == "30001a" &&
                  CardDatabase.HeroDeck("spdr").Hero == "31001a",
                "영웅 6명 등록(고스트 스파이더·마일즈·노바·아이언하트·스파이더햄·SP//dr)");
            foreach (string key in new[] { "ghost-spider-protection", "miles-morales-justice", "nova-aggression",
                                           "ironheart-leadership", "spider-ham-justice", "spdr-protection" })
                Check(CardDatabase.DeckCards(key).Count == 40, $"{key} 추천 덱 40장", CardDatabase.DeckCards(key).Count.ToString());

            // 아이언하트 3버전 — 영웅 면 3장 + 일상 면 3장이 모두 데이터에 있다.
            Check(CardDatabase.Get("29001a") != null && CardDatabase.Get("29002a") != null && CardDatabase.Get("29003a") != null &&
                  CardDatabase.Get("29001b") != null && CardDatabase.Get("29002b") != null && CardDatabase.Get("29003b") != null,
                "아이언하트 버전 1·2·3 히어로 면 + 리리 윌리엄스 일상 면 3장");
            Check(CardDatabase.Get("29002a").Thw == 2 && CardDatabase.Get("29003a").Thw == 3 &&
                  CardDatabase.Get("29001a").Hand == 4 && CardDatabase.Get("29003a").Hand == 6,
                "아이언하트 버전별 저지·손패(1:1/4 · 2:2/5 · 3:3/6)");

            // SP//dr — 4면(슈트 활성/비활성 · 페니 파커 · 조종 업그레이드)
            Check(CardDatabase.Get("31001a").Kind == CardType.Hero && CardDatabase.Get("31001b").Kind == CardType.Support &&
                  CardDatabase.Get("31002a").Kind == CardType.AlterEgo && CardDatabase.Get("31002b").Kind == CardType.Upgrade,
                "SP//dr 4면(활성 슈트·비활성 슈트·페니 파커·조종 업그레이드)");
            Check(CardDatabase.HeroDeck("spdr").Alter == "31002a", "SP//dr 일상 면 = 페니 파커(31002a)");
            Check(DeckRules.Signature("spdr").Sum(e => e.Count) == 15 &&
                  !DeckRules.Signature("spdr").Any(e => e.Code == "31001b" || e.Code == "31002b"),
                "SP//dr 영웅 시그니처 15장 — 슈트 상태 카드(31001b·31002b)는 덱 카드가 아니다",
                DeckRules.Signature("spdr").Sum(e => e.Count).ToString());

            // 시니스터 식스 — 빌런 6명이 모두 등록
            foreach (string code in new[] { "27094", "27095", "27096", "27097", "27098", "27099" })
                Check(CardDatabase.Get(code).Kind == CardType.Villain, $"시니스터 식스 빌런 {code} 등록");

            // 시나리오 5종
            foreach (var kv in new[]
            {
                ("sandman", "27061"), ("venom", "27073"), ("mysterio", "27084"),
                ("sinister_six", "27094"), ("venom_goblin", "27113"),
            })
            {
                ScenarioInfo sc = CardDatabase.Scenario(kv.Item1);
                Check(sc != null && sc.Pack == "sm", $"시나리오 {kv.Item1} 등록 · 팩 표기(sm)", sc == null ? "없음" : sc.Pack);
                Check(sc != null && sc.Normal.Contains(kv.Item2), $"시나리오 {kv.Item1} 빌런 {kv.Item2}");
            }
            ScenarioInfo sandy = CardDatabase.Scenario("sandman");
            Check(sandy.Main.Count == 1 && sandy.Main[0].Threat == 9 && sandy.Main[0].Lose,
                "샌드맨 — 1B 위협 9(완료 시 패배)");
            ScenarioInfo myst = CardDatabase.Scenario("mysterio");
            Check(myst.Main.Count == 2 && myst.Main[0].Threat == 8 && myst.Main[1].Threat == 9 && myst.Main[1].Lose,
                "미스테리오 — 1B 8 · 2B 9(완료 시 패배)");

            // 모듈러 13종
            foreach (string key in new[] { "city_in_chaos", "down_to_earth", "goblin_gear", "guerrilla_tactics",
                                           "osborn_tech", "personal_nightmare", "sinister_assault", "symbiotic_strength",
                                           "whispers_of_paranoia", "armadillo", "zzzax", "inheritors", "ironspider_sinister" })
                Check(CardDatabase.Module(key) != null && CardDatabase.Module(key).Cards.Count > 0,
                    $"모듈러 {key} 카드가 있다", CardDatabase.Module(key) == null ? "없음" : CardDatabase.Module(key).Cards.Count.ToString());

            // 조우 덱 구성이 예외 없이 만들어지는가
            foreach (string key in new[] { "sandman", "venom", "mysterio", "sinister_six", "venom_goblin" })
            {
                ScenarioInfo sc = CardDatabase.Scenario(key);
                int n = CardDatabase.BuildEncounter(sc, null, CardDatabase.HeroDeck("ghost-spider")).Count;
                Check(n > 20, $"{key} 조우 덱이 만들어진다", n.ToString());
            }

            // ══════════════════════════════════════════ 2. 해금 사슬
            Section("v3.2 — Wave 5 해금 사슬(더 후드 → 샌드맨 → … → 베놈 고블린) (2)");

            p = Progress.CreateNew(); p.AutoSave = false;
            p.Data.UnlockedScenarios.Add("the_hood");
            Check(!p.IsScenarioUnlocked("sandman"), "샌드맨은 더 후드를 깨기 전에는 잠김");

            rep = p.ApplyVictory("spider-man", "the_hood", Difficulty.Normal, 8);
            Check(p.IsScenarioUnlocked("sandman") && rep.UnlockedScenarios.Contains("sandman"),
                "더 후드 클리어 → 샌드맨 해금", string.Join(",", rep.UnlockedScenarios));
            Check(p.IsHeroUnlocked("ghost-spider") && p.IsHeroUnlocked("miles-morales"),
                "샌드맨 해금 → 동봉 영웅 고스트 스파이더·마일즈 자동 해금",
                $"ghost-spider={p.IsHeroUnlocked("ghost-spider")}, miles={p.IsHeroUnlocked("miles-morales")}");
            Check(!p.IsScenarioUnlocked("venom"), "다음 시나리오(베놈)는 아직 잠김");

            p.ApplyVictory("spider-man", "sandman", Difficulty.Normal, 7);
            Check(p.IsScenarioUnlocked("venom"), "샌드맨 클리어 → 베놈");
            p.ApplyVictory("spider-man", "venom", Difficulty.Normal, 7);
            Check(p.IsScenarioUnlocked("mysterio"), "베놈 클리어 → 미스테리오");
            p.ApplyVictory("spider-man", "mysterio", Difficulty.Normal, 7);
            Check(p.IsScenarioUnlocked("sinister_six"), "미스테리오 클리어 → 시니스터 식스");
            p.ApplyVictory("spider-man", "sinister_six", Difficulty.Normal, 7);
            Check(p.IsScenarioUnlocked("venom_goblin"), "시니스터 식스 클리어 → 베놈 고블린");

            // ══════════════════════════════════════════ 3. 영웅 팩 택1 보상
            Section("v3.2 — Wave 5 영웅 팩 택1 보상(익스 클리어 서로 다른 영웅 수) (3)");

            p = Progress.CreateNew(); p.AutoSave = false;
            foreach (string key in new[] { "sandman", "venom", "mysterio", "sinister_six", "venom_goblin" })
                p.Data.UnlockedScenarios.Add(key);
            p.ApplyVictory("spider-man", "sandman", Difficulty.Expert, 9);
            p.ApplyVictory("spider-man", "venom", Difficulty.Expert, 9);
            // v3.7 (1-2) — 시나리오별로 영웅당 1회.
            Check(p.Wave5RewardsEarned() == 2 && p.PendingHeroChoices(Progress.Wave5Pack) == 2,
                "한 영웅이 두 시나리오를 익스로 깨면 2회",
                p.Wave5RewardsEarned() + "/" + p.PendingHeroChoices(Progress.Wave5Pack));
            Check(p.HasPendingWave5Choice && p.LockedWave5Heroes().Count == 4,
                "Wave 5 영웅 팩 후보 4명(노바·아이언하트·스파이더햄·SP//dr)", p.LockedWave5Heroes().Count.ToString());
            Check(!p.IsHeroUnlocked("nova") && !p.IsCardAvailable("28001a"), "노바 팩 카드는 해금 전 사용 불가");

            Check(p.ChooseWave5Hero("nova") && p.IsHeroUnlocked("nova"), "노바 해금");
            Check(p.IsCardAvailable("28001a") && p.IsCardAvailable("28016"),
                "노바 해금 → 그 팩 카드 사용 가능(영웅·공용)");

            p.ApplyVictory("captain-marvel", "mysterio", Difficulty.Expert, 9);
            p.ApplyVictory("she-hulk", "sinister_six", Difficulty.Expert, 9);
            p.ApplyVictory("iron-man", "venom_goblin", Difficulty.Expert, 9);
            Check(p.Wave5RewardsEarned() == 4, "서로 다른 영웅 4명이면 4회(최대)", p.Wave5RewardsEarned().ToString());
            Check(p.LockedWave5Heroes().Count == 3, "남은 후보 3명", p.LockedWave5Heroes().Count.ToString());

            // sm 박스 공용 카드 사용 조건 — 박스가 열려 있으면 공용 카드는 쓸 수 있고,
            // 영웅 고유 카드는 그 영웅이 잠겨 있으면 막힌다.
            Check(p.IsCardAvailable("27191"), "사악한 동기 공용 카드(심비오트 슈트)는 박스가 열리면 사용 가능");
            Check(p.IsCardAvailable("27107"), "사악한 동기 조우 카드도 팩이 열리면 사용 가능");
            p.Data.UnlockedHeroes.Remove("ghost-spider");
            Check(!p.IsCardAvailable("27002"), "고스트 스파이더 고유 카드는 그 영웅이 잠기면 사용 불가");
            Check(p.CardLockReason("27002").Contains("고스트 스파이더"),
                "잠금 사유에 영웅 이름이 나온다", p.CardLockReason("27002"));
            Check(p.CardLockReason("27191") == "", "공용 카드는 잠금 사유가 없다", p.CardLockReason("27191"));

            // 같은 영문명·다른 수치의 '스파이더맨' 동료는 재판으로 묶이지 않고 팩별로 따로 판정된다.
            var p2 = Progress.CreateNew(); p2.AutoSave = false;
            p2.Data.UnlockedScenarios.Add("sandman");
            Check(p2.IsCardAvailable("27017") && !p2.IsCardAvailable("31022"),
                "같은 이름의 스파이더맨 동료도 팩별로 따로 판정(27017 사용 가능 · 31022 잠김)",
                $"27017={p2.IsCardAvailable("27017")}, 31022={p2.IsCardAvailable("31022")}");

            // 저장·불러오기 — Wave 5 택1 횟수가 남는다(자동 선택 안전장치는 이 검사에서 끈다).
            p.Data.PendingAutoPick = false;
            string tmp = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "wave5_progress.json");
            ProgressStore.Save(p, tmp);
            Progress loaded = ProgressStore.Load(tmp);
            Check(loaded.Wave5RewardsEarned() == 4 && loaded.Data.Wave5ChoiceGrants == 4 &&
                  loaded.PendingHeroChoices(Progress.Wave5Pack) == 3,
                "저장/불러오기 — Wave 5 보상 횟수·남은 택1 유지",
                loaded.Wave5RewardsEarned() + "/" + loaded.Data.Wave5ChoiceGrants + "/" + loaded.PendingHeroChoices(Progress.Wave5Pack));

            // ══════════════════════════════════════════ 4. 1인 스모크
            Section("v3.2 — 1인 스모크: 사악한 동기 5시나리오 × 신규 영웅 (4)");

            foreach (var pair in new[]
            {
                ("sandman", "ghost-spider"), ("venom", "miles-morales"), ("mysterio", "nova"),
                ("sinister_six", "ironheart"), ("venom_goblin", "spider-ham"),
            })
            {
                int errors = 0;
                for (int seed = 0; seed < 2; seed++)
                {
                    try
                    {
                        var s = new StubUi();
                        var game = new Game(s, 5300 + seed * 97 + pair.Item1.Length);
                        s.Chooser = p => p.Options.FindIndex(o => o.Enabled) >= 0
                            ? p.Options.FindIndex(o => o.Enabled)
                            : (p.Options.Count > 0 ? 0 : -1);
                        game.NewGame(new GameSetup(pair.Item1, Difficulty.Normal, null, pair.Item2));
                        V31RunTurns(game, 20);
                    }
                    catch (Exception ex)
                    {
                        errors++;
                        Check(false, $"{pair.Item1} / {pair.Item2} seed {seed} — 스모크", ex.GetType().Name + ": " + ex.Message);
                    }
                }
                Check(errors == 0, $"{pair.Item1} / {pair.Item2} — 2시드 0예외", errors.ToString());
            }
        }
    }
}
