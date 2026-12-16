using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// v2.6 (Wave 3 1/3) — 해금 규칙 통일.
    ///  · 사용자 확정 규칙(2026-12-04): 영웅 팩 보상은 **그 웨이브 시나리오를 익스로 깬 서로 다른 영웅 수**만큼.
    ///  · Wave 3: 캉 클리어 → 갤럭시의 수배자들 5개 시나리오 순차 해금, 드랭 해금 시 그루트·로켓 동봉 해금.
    /// </summary>
    public static partial class Program
    {
        private static void V26Wave3()
        {
            Progress p;
            VictoryReport rep;

            // ══════════════════════════════════════════ 1. Wave 1 — 서로 다른 영웅 수
            Section("v2.6 — Wave 1 보상은 '서로 다른 영웅' 수 (1)");

            p = Progress.CreateNew(); p.AutoSave = false;
            p.ApplyVictory("spider-man", "rhino", Difficulty.Expert, 7);
            p.ApplyVictory("spider-man", "klaw", Difficulty.Expert, 7);
            p.ApplyVictory("spider-man", "ultron", Difficulty.Expert, 7);
            // v3.7 (1-2) — 시나리오별로 영웅당 1회. 한 영웅이 3개를 깨면 3회(상한 2).
            Check(p.Wave1RewardsEarned == 2 && p.PendingHeroChoices(Progress.Wave1Pack) == 2,
                "한 영웅이 코어 3개를 익스로 깨면 3회 인정(상한 2)",
                p.Wave1RewardsEarned + "/" + p.PendingHeroChoices(Progress.Wave1Pack));
            p.ApplyVictory("captain-marvel", "ultron", Difficulty.Expert, 7);
            Check(p.Wave1RewardsEarned == 2, "상한 2를 넘지 않는다", p.Wave1RewardsEarned.ToString());

            p = Progress.CreateNew(); p.AutoSave = false;
            p.ApplyVictory("spider-man", "risky_business", Difficulty.Expert, 6);
            p.ApplyVictory("spider-man", "mutagen_formula", Difficulty.Expert, 6);
            p.ApplyVictory("spider-man", "wrecking_crew", Difficulty.Expert, 6);
            Check(p.Wave1bRewardsEarned() == 3, "Wave 1B 도 시나리오마다 1회", p.Wave1bRewardsEarned().ToString());
            p.ApplyVictory("captain-marvel", "risky_business", Difficulty.Expert, 6);
            p.ApplyVictory("she-hulk", "mutagen_formula", Difficulty.Expert, 6);
            p.ApplyVictory("iron-man", "wrecking_crew", Difficulty.Expert, 6);
            Check(p.Wave1bRewardsEarned() == 4, "시나리오×영웅 6회 → 상한 4", p.Wave1bRewardsEarned().ToString());

            // ══════════════════════════════════════════ 2. Wave 2 — 캠페인 6개 시나리오 풀
            Section("v2.6 — Wave 2 보상은 '서로 다른 영웅' 수 (최대 4) (2)");

            p = Progress.CreateNew(); p.AutoSave = false;
            foreach (string key in new[] { "crossbones", "absorbing_man", "taskmaster", "zola", "red_skull", "kang" })
                p.Data.UnlockedScenarios.Add(key);
            p.ApplyVictory("spider-man", "crossbones", Difficulty.Expert, 9);
            p.ApplyVictory("spider-man", "absorbing_man", Difficulty.Expert, 9);
            p.ApplyVictory("spider-man", "kang", Difficulty.Expert, 9);
            Check(p.Wave2RewardsEarned() == 3, "한 영웅이 3개 시나리오를 익스로 깨면 3회", p.Wave2RewardsEarned().ToString());
            Check(!p.IsHeroUnlocked("hawkeye") || p.PendingHeroChoices(Progress.Wave2Pack) > 0,
                "레드 스컬 팩 동봉 영웅은 따로 해금된다");
            p.ApplyVictory("captain-marvel", "crossbones", Difficulty.Expert, 9);
            p.ApplyVictory("she-hulk", "zola", Difficulty.Expert, 9);
            p.ApplyVictory("iron-man", "red_skull", Difficulty.Expert, 9);
            Check(p.Wave2RewardsEarned() == 4, "시나리오×영웅 6회 → 상한 4", p.Wave2RewardsEarned().ToString());

            // ══════════════════════════════════════════ 3. Wave 3 — 캉 → 드랭 → … → 로난
            Section("v2.6 — Wave 3 해금 사슬 (캉 → 드랭 → 컬렉터1·2 → 네뷸라 → 로난) (3)");

            p = Progress.CreateNew(); p.AutoSave = false;
            foreach (string key in new[] { "rhino", "klaw", "ultron", "risky_business", "mutagen_formula", "wrecking_crew",
                                           "crossbones", "absorbing_man", "taskmaster", "zola", "red_skull" })
                p.ApplyVictory("spider-man", key, Difficulty.Normal, 6);
            Check(p.IsScenarioUnlocked("kang") && !p.IsScenarioUnlocked("drang"),
                "캉은 열렸지만 드랭은 아직 잠김");
            Check(!p.IsScenarioVisible(CardDatabase.Scenario("drang")), "미해금 드랭은 목록에 보이지 않는다");

            rep = p.ApplyVictory("spider-man", "kang", Difficulty.Normal, 6);
            Check(p.IsScenarioUnlocked("drang") && rep.UnlockedScenarios.Contains("drang"),
                "캉 클리어 → 드랭 해금", string.Join(",", rep.UnlockedScenarios));
            Check(p.IsHeroUnlocked("groot") && p.IsHeroUnlocked("rocket"),
                "드랭 해금 → 동봉 영웅 그루트·로켓 자동 해금",
                $"groot={p.IsHeroUnlocked("groot")}, rocket={p.IsHeroUnlocked("rocket")}");
            Check(!p.IsScenarioUnlocked("collector1") && !p.IsScenarioUnlocked("ronan"), "다음 시나리오는 아직 잠김");

            p.ApplyVictory("spider-man", "drang", Difficulty.Normal, 7);
            Check(p.IsScenarioUnlocked("collector1") && !p.IsScenarioUnlocked("collector2"), "드랭 → 박물관 잠입");
            p.ApplyVictory("spider-man", "collector1", Difficulty.Normal, 7);
            Check(p.IsScenarioUnlocked("collector2") && !p.IsScenarioUnlocked("nebula"), "박물관 잠입 → 탈출");
            p.ApplyVictory("spider-man", "collector2", Difficulty.Normal, 7);
            Check(p.IsScenarioUnlocked("nebula") && !p.IsScenarioUnlocked("ronan"), "탈출 → 네뷸라");
            p.ApplyVictory("spider-man", "nebula", Difficulty.Normal, 7);
            Check(p.IsScenarioUnlocked("ronan"), "네뷸라 → 로난");

            // ══════════════════════════════════════════ 4. Wave 3 영웅 팩 보상
            Section("v2.6 — Wave 3 영웅 팩 보상은 '서로 다른 영웅' 수 (최대 4) (4)");

            Check(p.LockedWave3Heroes().Count == 4, "스타로드·가모라·드랙스·베놈 4명이 후보",
                p.LockedWave3Heroes().Count.ToString());
            p.ApplyVictory("spider-man", "drang", Difficulty.Expert, 8);
            Check(p.Wave3RewardsEarned() == 1 && p.PendingHeroChoices(Progress.Wave3Pack) == 1,
                "드랭 익스 1명 → 영웅 택1", p.PendingHeroChoices(Progress.Wave3Pack).ToString());
            Check(p.HasPendingWave3Choice, "Wave 3 택1 대기");
            p.ApplyVictory("spider-man", "nebula", Difficulty.Expert, 8);
            Check(p.Wave3RewardsEarned() == 2, "같은 영웅도 시나리오가 다르면 보상 1개 더", p.Wave3RewardsEarned().ToString());
            Check(p.ChooseWave3Hero("star-lord") && p.IsHeroUnlocked("star-lord"), "스타로드 선택");
            Check(!p.IsHeroUnlocked("gamora"), "한 명만 해금");

            Check(p.ChooseWave3Hero("gamora") && p.IsHeroUnlocked("gamora"), "가모라 해금");
            p.ApplyVictory("captain-marvel", "drang", Difficulty.Expert, 8);
            Check(p.ChooseWave3Hero("drax") && p.IsHeroUnlocked("drax"), "드랙스 해금");
            p.ApplyVictory("she-hulk", "ronan", Difficulty.Expert, 8);
            Check(p.IsHeroUnlocked("venom"), "4회째 보상 → 남은 베놈 자동 해금",
                p.Wave3RewardsEarned().ToString());
            Check(p.Wave3RewardsEarned() == 4 && p.LockedWave3Heroes().Count == 0, "보상 4회 · 후보 0명");

            // 세이브 호환 — wave3Choices 가 없던 예전 파일도 열린다.
            string oldFile = Path.Combine(Path.GetTempPath(), "mc_wave3_progress.json");
            File.WriteAllText(oldFile,
                "{\"version\":1,\"unlockedScenarios\":[\"rhino\",\"klaw\",\"ultron\",\"risky_business\",\"mutagen_formula\"," +
                "\"wrecking_crew\",\"crossbones\",\"absorbing_man\",\"taskmaster\",\"zola\",\"red_skull\",\"kang\",\"drang\"]," +
                "\"unlockedHeroes\":[\"spider-man\",\"captain-marvel\",\"she-hulk\",\"iron-man\",\"black-panther\",\"groot\",\"rocket\"]," +
                "\"heroes\":{\"spider-man\":{\"scenarios\":{\"drang\":{\"normal\":true,\"expert\":true}}}}}");
            Progress loaded = ProgressStore.Load(oldFile);
            Check(loaded.IsScenarioUnlocked("drang") && loaded.IsScenarioUnlocked("kang"), "예전 세이브: Wave 3 해금 유지");
            Check(loaded.IsHeroUnlocked("groot") && loaded.IsHeroUnlocked("rocket"), "예전 세이브: 동봉 영웅 유지");
            Check(loaded.Wave3RewardsEarned() == 1 && loaded.PendingHeroChoices(Progress.Wave3Pack) == 1,
                "예전 세이브: 익스 기록만큼 Wave 3 보상 따라잡기",
                loaded.Wave3RewardsEarned() + "/" + loaded.PendingHeroChoices(Progress.Wave3Pack));
            try { File.Delete(oldFile); } catch { }

            // ══════════════════════════════════════════ 5. 카드 사용 가능 범위
            Section("v2.6 — Wave 3 카드 사용 가능 범위 (5)");

            Progress locked = Progress.CreateNew(); locked.AutoSave = false;
            Check(!locked.IsCardAvailable("17002") && locked.CardLockReason("17002").Contains("해금 필요"),
                "스타로드 카드는 영웅 해금 전 사용 불가", locked.CardLockReason("17002"));
            Check(!locked.IsCardAvailable("16117"), "갤럭시 모듈러 카드는 캠페인 해금 전 사용 불가");
            Check(locked.IsCardAvailable("01088"), "코어 자원 카드는 그대로 사용 가능");

            Progress opened = Progress.CreateNew(); opened.AutoSave = false;
            opened.ApplyVictory("spider-man", "rhino", Difficulty.Normal, 6);
            opened.Data.UnlockedScenarios.Add("drang");
            opened.UnlockCampaignBundledHeroes();
            Check(opened.IsCardAvailable("16117"), "드랭 해금 → 갤럭시 모듈러 카드 사용 가능");
            Check(opened.IsCardAvailable("16002"), "드랭 해금 → 그루트 고유 카드 사용 가능(동봉 해금)");
            Check(!opened.IsCardAvailable("18002"), "가모라 카드는 아직 잠김");

            // ══════════════════════════════════════════ 6. Wave 3 영웅 기본 덱
            Section("v2.6 — Wave 3 영웅 기본 덱 40장 · 덱 규칙 (6)");

            foreach (string hero in new[] { "groot", "rocket", "star-lord", "gamora", "drax", "venom" })
            {
                HeroDeckInfo info = CardDatabase.HeroDeck(hero);
                var list = CardDatabase.DeckCards(info.Deck);
                Check(list.Count == 40, info.Ko + " 기본 덱 40장", list.Count.ToString());
                // 덱 빌딩 상태에는 영웅 고유 15장을 빼고 성향·공용 카드만 담는다(고유는 자동).
                var sig = new HashSet<string>(DeckRules.Signature(hero).Select(e => e.Code));
                var deck = new DeckDefinition { Name = info.Ko, HeroKey = hero };
                foreach (var g in list.Where(c => !sig.Contains(c)).GroupBy(c => c)) deck.Set(g.Key, g.Count());
                DeckCheck dc = DeckRules.Check(deck);
                Check(dc.Valid, info.Ko + " 기본 덱이 덱 규칙을 통과한다", string.Join(" / ", dc.Problems));
                int sigCount = DeckRules.Signature(hero).Sum(e => e.Count);
                Check(sigCount == 15, info.Ko + " 고유 15장", sigCount.ToString());
                Check(deck.Total == 40, info.Ko + " 총 40장(고유 포함)", deck.Total.ToString());
            }
        }
    }
}
