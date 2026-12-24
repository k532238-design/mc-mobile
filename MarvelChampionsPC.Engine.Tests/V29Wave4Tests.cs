using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// v2.9 (Wave 4 1/3) — 매드 타이탄의 그림자 6팩 데이터 · 해금 규칙 · 미스터 나이프(17026) 쇄도.
    ///  · ① 미스터 나이프: 교전 중인 플레이어가 각 빌런 페이즈에 **처음** 공개하는 배반에만 쇄도.
    ///  · ② 데이터: 스펙트럼·아담 워록·네뷸라·워 머신·발키리·비전 + 시나리오 6종·모듈러 18종.
    ///  · ③ 해금: 로난 클리어 → 에보니 모 + 동봉 영웅, Wave 4 익스 클리어 수만큼 영웅 팩 택1.
    /// </summary>
    public static partial class Program
    {
        private static void V29Wave4(StubUi ui)
        {
            Game g;
            Progress p;
            VictoryReport rep;

            // ══════════════════════════════════════════ 1. 데이터
            Section("v2.9 — Wave 4 데이터: 카드 1,689장 · 영웅 6명 · 시나리오 6종 (1)");

            Check(CardDatabase.All.Count == 4644, "카드 4,644장(Wave 11까지)", CardDatabase.All.Count.ToString());
            int w4 = CardDatabase.All.Values.Count(d => d.Code.Length >= 2 && d.Code[0] == '2' && d.Code[1] >= '1' && d.Code[1] <= '6');
            Check(w4 == 435, "Wave 4 카드 435장", w4.ToString());

            Check(CardDatabase.HeroDeck("spectrum").Hero == "21001a" && CardDatabase.HeroDeck("adam-warlock").Hero == "21031a" &&
                  CardDatabase.HeroDeck("nebula").Hero == "22001a" && CardDatabase.HeroDeck("war-machine").Hero == "23001a" &&
                  CardDatabase.HeroDeck("valkyrie").Hero == "25001a" && CardDatabase.HeroDeck("vision").Hero == "26001a",
                "영웅 6명 등록(스펙트럼·아담 워록·네뷸라·워 머신·발키리·비전)");
            foreach (string key in new[] { "spectrum-leadership", "adam-warlock-leadership", "nebula-justice",
                                           "war-machine-leadership", "valkyrie-aggression", "vision-protection" })
                Check(CardDatabase.DeckCards(key).Count == 40, $"{key} 추천 덱 40장", CardDatabase.DeckCards(key).Count.ToString());

            // 스펙트럼 — 에너지 형태 3장이 영속 업그레이드
            Check(CardDatabase.Get("21002").Permanent && CardDatabase.Get("21003").Permanent && CardDatabase.Get("21004").Permanent,
                "스펙트럼 에너지 형태 3종(감마·포톤·펄서)은 영속");
            Check(CardDatabase.Get("21001b").Text.Contains("셋업") && CardDatabase.Get("21001b").Text.Contains("뒷면"),
                "모니카 램보 — 셋업으로 에너지 형태를 뒷면에 놓는다");

            // 비전 — 밀도 형태 두 면
            Check(CardDatabase.Get("26002").Text.Contains("공격하거나 방어할 수 없습니다") && CardDatabase.Get("26002b") != null,
                "비전 — 투과(26002) · 밀집(26002b) 두 면이 데이터에 있다");
            Check(CardDatabase.Get("26002b").Text.Contains("공격 +2") && CardDatabase.Get("26002b").Text.Contains("방어 +2"),
                "밀집 면 — 히어로 형태에서 공격 +2 · 방어 +2");

            // 시나리오 6종
            foreach (var kv in new[]
            {
                ("ebony_maw", "21071"), ("tower_defense", "21092"), ("thanos", "21111"),
                ("hela", "21136a"), ("loki", "21160"), ("the_hood", "24001"),
            })
            {
                ScenarioInfo sc = CardDatabase.Scenario(kv.Item1);
                Check(sc != null && sc.Pack == (kv.Item1 == "the_hood" ? "hood" : "mts"),
                    $"시나리오 {kv.Item1} 등록 · 팩 표기", sc == null ? "없음" : sc.Pack);
                Check(sc != null && sc.Normal.Contains(kv.Item2), $"시나리오 {kv.Item1} 빌런 {kv.Item2}");
            }
            ScenarioInfo maw = CardDatabase.Scenario("ebony_maw");
            Check(maw.Main.Count == 2 && maw.Main[0].Threat == 6 && maw.Main[1].Threat == 9 && maw.Main[1].Lose,
                "에보니 모 — 1B 위협 6 · 2B 위협 9(완료 시 패배)");
            ScenarioInfo hood = CardDatabase.Scenario("the_hood");
            Check(hood.Main.Count == 3 && hood.Main[0].Threat == 5 && hood.Main[2].Threat == 10,
                "더 후드 — 3단계 메인 음모(5/8/10)");

            // 모듈러 18종
            foreach (string key in new[] { "black_order", "armies_of_titan", "children_of_thanos", "infinity_gauntlet",
                                           "legions_of_hel", "frost_giants", "enchantress", "beasty_boys", "brothers_grimm",
                                           "crossfire_crew", "mister_hyde", "ransacked_armory", "sinister_syndicate",
                                           "state_of_emergency", "streets_of_mayhem", "wrecking_crew_modular",
                                           "standard_ii", "expert_ii" })
                Check(CardDatabase.Module(key) != null && CardDatabase.Module(key).Cards.Count > 0,
                    $"모듈러 {key} 카드가 있다", CardDatabase.Module(key) == null ? "없음" : CardDatabase.Module(key).Cards.Count.ToString());
            Check(CardDatabase.Module("infinity_gauntlet").Cards.Count == 6, "인피니티 건틀렛 — 셋업 1장을 뺀 스톤 6장",
                CardDatabase.Module("infinity_gauntlet").Cards.Count.ToString());

            // 조우 덱 구성이 예외 없이 만들어지는가
            int encMaw = CardDatabase.BuildEncounter(CardDatabase.Scenario("ebony_maw"), null, CardDatabase.HeroDeck("spectrum")).Count;
            Check(encMaw > 20, "에보니 모 조우 덱 구성", encMaw.ToString());
            int encHood = CardDatabase.BuildEncounter(CardDatabase.Scenario("the_hood"), null, CardDatabase.HeroDeck("vision")).Count;
            Check(encHood > 15, "더 후드 조우 덱 구성", encHood.ToString());

            // 캠페인 카드는 덱 빌딩 풀에서 빠진다
            Check(CardDatabase.Get("21187a").CampaignOnly, "노른 스톤(21187a)은 캠페인 전용");
            p = Progress.CreateNew(); p.AutoSave = false;
            foreach (string hero in new[] { "spectrum" }) p.Data.UnlockedHeroes.Add(hero);
            p.Data.UnlockedScenarios.Add("ebony_maw");
            Check(!p.IsCardAvailable("21187a"), "캠페인 카드는 해금 뒤에도 덱에 넣을 수 없다");

            // ══════════════════════════════════════════ 2. 미스터 나이프(17026)
            Section("v2.9 — 미스터 나이프(17026): 교전 중 첫 배반에만 쇄도 (2)");

            ui.Chooser = prompt => 0;

            // (1) 교전 중 + 빌런 페이즈 + 첫 배반 → 쇄도 1회
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "star-lord", 4242);
            g.Phase = Phase.Villain;
            g.Players[0].MisterKnifeTreacherySurgedThisPhase = false;
            Card knife = g.NewCard("17026");
            knife.Zone = Zone.Play;
            g.Minions.Add(knife);
            knife.EngagedWith = g.Players[0];
            g.EncounterDeck.Clear();
            g.EncounterDeck.Add(g.NewCard("01154"));   // 충격 폭발(배반, 구간23 E2 이후 24050은 부스트를 뽑아 장수 계산에서 제외)
            g.EncounterDeck.Add(g.NewCard("01154"));
            g.EncounterDeck.Add(g.NewCard("01154"));
            int before = g.EncounterDeck.Count;
            g.RevealEncounterCard("테스트");
            int used = before - g.EncounterDeck.Count;
            Check(g.Players[0].MisterKnifeTreacherySurgedThisPhase, "첫 배반에 미스터 나이프 쇄도 발동 표시");
            Check(used == 2, "첫 배반 → 조우 카드 2장 공개(1 + 쇄도 1)", used.ToString());

            // (2) 같은 빌런 페이즈의 두 번째 배반 → 쇄도 없음
            before = g.EncounterDeck.Count;
            g.RevealEncounterCard("테스트");
            used = before - g.EncounterDeck.Count;
            Check(used == 1, "두 번째 배반 → 쇄도 없음(1장만 공개)", used.ToString());

            // (3) 미스터 나이프와 교전하지 않으면 발동하지 않는다
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "star-lord", 4242);
            g.Phase = Phase.Villain;
            g.Players[0].MisterKnifeTreacherySurgedThisPhase = false;
            g.EncounterDeck.Clear();
            g.EncounterDeck.Add(g.NewCard("01154"));
            g.EncounterDeck.Add(g.NewCard("01154"));
            before = g.EncounterDeck.Count;
            g.RevealEncounterCard("테스트");
            used = before - g.EncounterDeck.Count;
            Check(!g.Players[0].MisterKnifeTreacherySurgedThisPhase && used == 1,
                "교전 중이 아니면 쇄도 없음", used.ToString());

            // (4) 하수인이 다른 플레이어와 교전 중이면 그 플레이어에게만 발동
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "star-lord", 4242);
            g.Phase = Phase.Villain;
            g.Players[0].MisterKnifeTreacherySurgedThisPhase = false;
            knife = g.NewCard("17026");
            knife.Zone = Zone.Play;
            g.Minions.Add(knife);
            knife.EngagedWith = null;                  // 교전 대상 없음(빌런과 교전)
            g.EncounterDeck.Clear();
            g.EncounterDeck.Add(g.NewCard("01154"));
            g.EncounterDeck.Add(g.NewCard("01154"));
            before = g.EncounterDeck.Count;
            g.RevealEncounterCard("테스트");
            used = before - g.EncounterDeck.Count;
            Check(!g.Players[0].MisterKnifeTreacherySurgedThisPhase && used == 1,
                "빌런과 교전 중인 하수인(플레이어와 교전 아님)은 쇄도를 주지 않는다", used.ToString());

            // (5) 빌런 페이즈가 아니면 발동하지 않는다
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "star-lord", 4242);
            g.Phase = Phase.Player;
            g.Players[0].MisterKnifeTreacherySurgedThisPhase = false;
            knife = g.NewCard("17026");
            knife.Zone = Zone.Play;
            g.Minions.Add(knife);
            knife.EngagedWith = g.Players[0];
            g.EncounterDeck.Clear();
            g.EncounterDeck.Add(g.NewCard("01154"));
            g.EncounterDeck.Add(g.NewCard("01154"));
            before = g.EncounterDeck.Count;
            g.RevealEncounterCard("테스트");
            used = before - g.EncounterDeck.Count;
            Check(!g.Players[0].MisterKnifeTreacherySurgedThisPhase && used == 1,
                "플레이어 페이즈의 배반에는 쇄도 없음", used.ToString());

            // (6) 인쇄된 쇄도가 있는 배반 — 인쇄 쇄도 1장 + 미스터 나이프 1장 = 2장 더
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "star-lord", 4242);
            g.Phase = Phase.Villain;
            g.Players[0].MisterKnifeTreacherySurgedThisPhase = false;
            knife = g.NewCard("17026");
            knife.Zone = Zone.Play;
            g.Minions.Add(knife);
            knife.EngagedWith = g.Players[0];
            g.EncounterDeck.Clear();
            g.EncounterDeck.Add(g.NewCard("24054"));   // 전면 분쇄(인쇄 쇄도)
            g.EncounterDeck.Add(g.NewCard("01154"));
            g.EncounterDeck.Add(g.NewCard("01154"));
            before = g.EncounterDeck.Count;
            g.RevealEncounterCard("테스트");
            used = before - g.EncounterDeck.Count;
            Check(used == 3, "인쇄 쇄도 + 미스터 나이프 쇄도 = 조우 카드 3장 공개", used.ToString());

            // ══════════════════════════════════════════ 3. 해금 규칙
            Section("v2.9 — Wave 4 해금 사슬(로난 → 에보니 모 → … → 로키) (3)");

            p = Progress.CreateNew(); p.AutoSave = false;
            foreach (string key in new[] { "rhino", "klaw", "ultron", "risky_business", "mutagen_formula", "wrecking_crew",
                                           "crossbones", "absorbing_man", "taskmaster", "zola", "red_skull",
                                           "kang", "drang", "collector1", "collector2", "nebula" })
                p.ApplyVictory("spider-man", key, Difficulty.Normal, 6);
            Check(p.IsScenarioUnlocked("ronan") && !p.IsScenarioUnlocked("ebony_maw"),
                "로난까지 열렸고 에보니 모는 아직 잠김");

            rep = p.ApplyVictory("spider-man", "ronan", Difficulty.Normal, 8);
            Check(p.IsScenarioUnlocked("ebony_maw") && rep.UnlockedScenarios.Contains("ebony_maw"),
                "로난 클리어 → 에보니 모 해금", string.Join(",", rep.UnlockedScenarios));
            Check(p.IsHeroUnlocked("spectrum") && p.IsHeroUnlocked("adam-warlock"),
                "에보니 모 해금 → 동봉 영웅 스펙트럼·아담 워록 자동 해금",
                $"spectrum={p.IsHeroUnlocked("spectrum")}, adam-warlock={p.IsHeroUnlocked("adam-warlock")}");
            Check(!p.IsScenarioUnlocked("tower_defense") && !p.IsScenarioUnlocked("the_hood"), "다음 시나리오는 아직 잠김");

            p.ApplyVictory("spider-man", "ebony_maw", Difficulty.Normal, 7);
            Check(p.IsScenarioUnlocked("tower_defense"), "에보니 모 클리어 → 타워 디펜스");
            p.ApplyVictory("spider-man", "tower_defense", Difficulty.Normal, 7);
            Check(p.IsScenarioUnlocked("thanos"), "타워 디펜스 클리어 → 타노스");
            p.ApplyVictory("spider-man", "thanos", Difficulty.Normal, 7);
            Check(p.IsScenarioUnlocked("hela"), "타노스 클리어 → 헬라");
            p.ApplyVictory("spider-man", "hela", Difficulty.Normal, 7);
            Check(p.IsScenarioUnlocked("loki"), "헬라 클리어 → 로키");
            p.ApplyVictory("spider-man", "loki", Difficulty.Normal, 7);
            Check(p.IsScenarioUnlocked("the_hood"), "로키 클리어 → 더 후드");

            Section("v2.9 — Wave 4 영웅 팩 택1 보상(익스 클리어 서로 다른 영웅 수) (4)");

            p = Progress.CreateNew(); p.AutoSave = false;
            foreach (string key in new[] { "ebony_maw", "tower_defense", "thanos", "hela", "loki", "the_hood" })
                p.Data.UnlockedScenarios.Add(key);
            p.ApplyVictory("spider-man", "ebony_maw", Difficulty.Expert, 9);
            p.ApplyVictory("spider-man", "thanos", Difficulty.Expert, 9);
            // v3.7 (1-2) — 시나리오별로 영웅당 1회.
            Check(p.Wave4RewardsEarned() == 2 && p.PendingHeroChoices(Progress.Wave4Pack) == 2,
                "한 영웅이 두 시나리오를 익스로 깨면 2회",
                p.Wave4RewardsEarned() + "/" + p.PendingHeroChoices(Progress.Wave4Pack));
            Check(p.HasPendingWave4Choice && p.LockedWave4Heroes().Count == 4,
                "Wave 4 영웅 팩 후보 4명(네뷸라·워 머신·발키리·비전)", p.LockedWave4Heroes().Count.ToString());
            Check(!p.IsHeroUnlocked("nebula") && !p.IsCardAvailable("22001a"),
                "네뷸라 팩 카드는 해금 전 사용 불가");

            Check(p.ChooseWave4Hero("nebula") && p.IsHeroUnlocked("nebula"), "네뷸라 해금");
            Check(p.IsCardAvailable("22001a") && p.IsCardAvailable("22033"),
                "네뷸라 해금 → 그 팩 카드 사용 가능(영웅·공용)");

            p.ApplyVictory("captain-marvel", "hela", Difficulty.Expert, 9);
            p.ApplyVictory("she-hulk", "the_hood", Difficulty.Expert, 9);
            p.ApplyVictory("iron-man", "loki", Difficulty.Expert, 9);
            Check(p.Wave4RewardsEarned() == 4, "서로 다른 영웅 4명이면 4회(최대)", p.Wave4RewardsEarned().ToString());
            Check(p.LockedWave4Heroes().Count == 3, "남은 후보 3명", p.LockedWave4Heroes().Count.ToString());

            // mts·hood 성향·공용 카드 사용 조건 — 박스가 열려 있으면 공용 카드는 쓸 수 있고,
            // 영웅 고유 카드는 그 영웅이 잠겨 있으면 막힌다.
            Check(p.IsCardAvailable("21015"), "매드 타이탄의 그림자 공용 카드는 박스가 열리면 사용 가능");
            Check(p.IsCardAvailable("24050"), "더 후드 조우 카드도 팩이 열리면 사용 가능");
            p.Data.UnlockedHeroes.Remove("spectrum");
            Check(!p.IsCardAvailable("21002"), "스펙트럼 고유 카드는 스펙트럼이 잠기면 사용 불가");
            Check(p.CardLockReason("21002").Contains("스펙트럼"),
                "잠금 사유에 영웅 이름이 나온다", p.CardLockReason("21002"));

            // 저장·불러오기 — Wave 4 택1 횟수가 남는다(자동 선택 안전장치는 이 검사에서 끈다).
            p.Data.PendingAutoPick = false;
            string tmp = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "wave4_progress.json");
            ProgressStore.Save(p, tmp);
            Progress loaded = ProgressStore.Load(tmp);
            Check(loaded.Wave4RewardsEarned() == 4 && loaded.Data.Wave4ChoiceGrants == 4 &&
                  loaded.PendingHeroChoices(Progress.Wave4Pack) == 3,
                "저장/불러오기 — Wave 4 보상 횟수·남은 택1 유지",
                loaded.Wave4RewardsEarned() + "/" + loaded.Data.Wave4ChoiceGrants + "/" + loaded.PendingHeroChoices(Progress.Wave4Pack));
        }
    }
}
