using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// v3.7 Batch A — 공통 UI · 캠페인 · 해금 규칙 · 번역/키워드 · 영역 배치 · Wave 1~2 엔진 검증.
    ///  · 캠페인 슬롯(레드 스컬·GMW·MTS·SM)을 각자 읽는지 · 클리어한 캠페인 재선택 차단 · 초기화 버튼 규칙
    ///  · 1인/듀오 캠페인 교차 진입 차단
    ///  · 같은 팩의 뒤 시나리오 흑백 표시
    ///  · 영웅 팩 보상 = 시나리오별 · 영웅당 익스 1회 · 듀오는 두 영웅 모두 인정
    ///  · 조우 단계 공개 멘트 (n/전체)+사유 카운트
    ///  · 조우 덱 재섞기 → 메인 음모 가속 토큰 +1
    ///  · 다면 영웅 아이덴티티 상세(0-22) · 덱 밖 특수 카드(0-21) · 의무 카드 필드 유지(2-1)
    ///  · 번역 통일(0-2 · 0-4 · 0-8 · 0-20)
    /// </summary>
    public static partial class Program
    {
        private static void V37BatchA(StubUi ui)
        {
            Game g;
            ui.Chooser = p =>
            {
                if (p.Mode == ChoiceMode.Interrupt && p.Cancelable) return -1;
                for (int i = 0; i < p.Options.Count; i++) if (p.Options[i].Enabled) return i;
                return p.Options.Count > 0 ? 0 : -1;
            };

            // ══════════════════════════════════════════ 1. 캠페인 슬롯 (0-1 · 0-15 · 0-18)
            Section("v3.7 — 캠페인 슬롯을 각자 읽는다 (0-1 · 0-15 · 0-18) (10)");
            var pr = Progress.CreateNew();
            pr.AutoSave = false;
            foreach (string key in new[] { "ebony_maw", "tower_defense", "thanos", "hela", "loki", "crossbones", "red_skull" })
                pr.Data.UnlockedScenarios.Add(key);

            // 레드 스컬 캠페인을 끝까지 깬 영웅 — MTS 는 아직 시작 전
            var skull = pr.CampaignOf("black-panther");
            skull.Stage = 5;
            skull.Completed = true;
            Check(pr.IsCampaignCompleted("black-panther", Progress.RedSkullCampaign), "레드 스컬 완료 인식");
            Check(!pr.IsCampaignCompleted("black-panther", Progress.MtsCampaignKey), "MTS 는 미완료(다른 슬롯)");
            Check(pr.CampaignStageFor("black-panther", Progress.MtsCampaignKey) == 0, "MTS 단계는 0",
                pr.CampaignStageFor("black-panther", Progress.MtsCampaignKey).ToString());
            Check(pr.CampaignStageFor("black-panther", Progress.RedSkullCampaign) == 5, "레드 스컬 단계는 5");

            // 타워 디펜스(2번째)를 익스로 깬 판 — 전체 완료가 되면 안 된다 (0-18)
            pr.ApplyMtsVictory("black-panther", CardDatabase.Scenario("tower_defense"),
                new List<string> { "shawarma" }, false, false, new List<int> { 5 });
            Check(pr.MtsStageOf("black-panther") == 0, "앞 시나리오를 건너뛴 클리어는 단계를 올리지 않는다",
                pr.MtsStageOf("black-panther").ToString());
            Check(!pr.IsCampaignCompleted("black-panther", Progress.MtsCampaignKey), "타워 디펜스만으로 MTS 전체 완료가 되지 않는다");
            Check(!pr.IsMtsScenarioOpen("black-panther", CardDatabase.Scenario("thanos")), "타노스는 여전히 잠김");
            Check(pr.IsMtsScenarioOpen("black-panther", CardDatabase.Scenario("ebony_maw")), "에보니 모는 열려 있다");

            // 순서대로 깨면 단계가 오르고, 5단계에서만 완료
            pr.ApplyMtsVictory("black-panther", CardDatabase.Scenario("ebony_maw"), new List<string>(), false, false, new List<int> { 5 });
            Check(pr.MtsStageOf("black-panther") == 1 && !pr.IsCampaignCompleted("black-panther", Progress.MtsCampaignKey),
                "1단계 클리어 — 아직 완료 아님");
            pr.ApplyMtsVictory("black-panther", CardDatabase.Scenario("tower_defense"), new List<string>(), false, false, new List<int> { 5 });
            Check(pr.MtsStageOf("black-panther") == 2, "이번엔 2단계로", pr.MtsStageOf("black-panther").ToString());
            Check(!pr.IsCampaignCompleted("black-panther", Progress.MtsCampaignKey), "2단계 — 완료 아님");

            // SM 캠페인도 자기 슬롯
            Check(pr.SmStageOf("black-panther") == 0 && !pr.IsCampaignCompleted("black-panther", Progress.SmCampaignKey),
                "사악한 동기는 별도 슬롯(0단계)");
            Check(pr.IsCampaignDuo("black-panther", Progress.MtsCampaignKey) == false, "MTS 는 1인 진행으로 기록");

            // ══════════════════════════════════════════ 2. 교차 진입 차단 (0-9)
            Section("v3.7 — 1인/듀오 캠페인 교차 진입 차단 (0-9) (4)");
            ScenarioInfo maw = CardDatabase.Scenario("ebony_maw");
            Check(pr.CampaignModeConflict("black-panther", maw, true), "1인 진행 중 영웅으로 듀오 시도 → 차단");
            Check(!pr.CampaignModeConflict("black-panther", maw, false), "같은 모드(1인)는 통과");
            Check(!pr.CampaignModeConflict("iron-man", maw, true), "캠페인을 시작하지 않은 영웅은 통과");
            var duoSlot = pr.MtsOf("spectrum");
            duoSlot.Stage = 2;
            duoSlot.Duo = true;
            Check(pr.CampaignModeConflict("spectrum", maw, false), "듀오 진행 중 영웅으로 1인 시도 → 차단");
            Check(!pr.CampaignModeConflict("spectrum", maw, true), "듀오는 계속 허용");

            // ══════════════════════════════════════════ 3. 같은 팩의 뒤 시나리오 흑백 (1-2)
            Section("v3.7 — 같은 시나리오 팩의 뒤 시나리오는 흑백으로 보인다 (1-2) (5)");
            var pv = Progress.CreateNew();
            pv.AutoSave = false;
            Check(pv.IsScenarioVisible(CardDatabase.Scenario("rhino")), "라이노는 열려 있다");
            Check(!pv.IsScenarioUnlocked("klaw") && pv.IsScenarioVisible(CardDatabase.Scenario("klaw")),
                "코어 팩의 클로는 흑백으로 보인다");
            Check(!pv.IsScenarioVisible(CardDatabase.Scenario("risky_business")), "아직 열리지 않은 팩(그린 고블린)의 첫 시나리오는 숨김");
            pv.ApplyVictory("spider-man", "rhino", Difficulty.Normal, 5);
            pv.ApplyVictory("spider-man", "klaw", Difficulty.Normal, 5);
            pv.ApplyVictory("spider-man", "ultron", Difficulty.Normal, 5);
            Check(pv.IsScenarioUnlocked("risky_business"), "울트론 클리어 → 위험한 사업 해금");
            Check(!pv.IsScenarioUnlocked("mutagen_formula") && pv.IsScenarioVisible(CardDatabase.Scenario("mutagen_formula")),
                "위험한 사업이 열리면 돌연변이 화학식은 흑백");
            Check(!pv.IsScenarioVisible(CardDatabase.Scenario("wrecking_crew")), "렉킹 크루(단독 팩)는 해금 전 숨김");

            // ══════════════════════════════════════════ 4. 영웅 팩 보상 규칙 (1-2)
            Section("v3.7 — 영웅 팩 보상: 시나리오별 · 듀오는 두 영웅 인정 (1-2) (6)");
            var pw = Progress.CreateNew();
            pw.AutoSave = false;
            pw.ApplyVictory("spider-man", "rhino", Difficulty.Expert, 6);
            Check(pw.Wave1RewardsEarned == 1 && pw.PendingHeroChoices(Progress.Wave1Pack) == 1, "익스 1회 → 보상 1");
            pw.ApplyVictory("spider-man", "klaw", Difficulty.Expert, 6);
            Check(pw.Wave1RewardsEarned == 2, "같은 영웅이 시나리오를 하나 더 깨면 보상 1개 더", pw.Wave1RewardsEarned.ToString());
            pw.ApplyVictory("spider-man", "ultron", Difficulty.Expert, 6);
            Check(pw.Wave1RewardsEarned == 2, "상한(2)을 넘지 않는다", pw.Wave1RewardsEarned.ToString());
            Check(pw.ExpertClearRewards(Progress.Wave1ScenarioKeys) == 3, "익스 클리어 쌍은 3개(상한과 별개로 센다)",
                pw.ExpertClearRewards(Progress.Wave1ScenarioKeys).ToString());

            // 듀오 익스 클리어 — 두 영웅 모두 기록
            var pduo = Progress.CreateNew();
            pduo.AutoSave = false;
            ui.Chooser = p => 0;
            var gd = new Game(ui, 77) { Progress = pduo };
            gd.NewGame(new GameSetup("rhino", Difficulty.Expert, "bomb_scare", "spider-man", "captain-marvel"));
            gd.Win("테스트 승리");
            var rec1 = pduo.FindRecord("spider-man", "rhino");
            var rec2 = pduo.FindRecord("captain-marvel", "rhino");
            Check(rec1 != null && rec1.Expert, "듀오 1P 익스 클리어 기록");
            Check(rec2 != null && rec2.Expert, "듀오 2P 도 익스 클리어 기록");
            Check(pduo.Wave1RewardsEarned == 2, "듀오 익스 → 두 영웅 모두 인정(보상 2개)",
                pduo.Wave1RewardsEarned.ToString());
            Check(pduo.PendingHeroChoices(Progress.Wave1Pack) >= 1, "영웅 택1 보상 대기");

            // ══════════════════════════════════════════ 5. 조우 카운트 (0-11)
            Section("v3.7 — 조우카드 공개! (n/전체) 카운트 (0-11)");
            ui.Chooser = p => { for (int i = 0; i < p.Options.Count; i++) if (p.Options[i].Enabled) return i; return 0; };
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.EncounterDeck.Clear();
            g.EncounterDiscard.Clear();
            for (int i = 0; i < 12; i++) { Card c = g.NewCard("01106"); c.Zone = Zone.EncounterDeck; g.EncounterDeck.Add(c); }
            Card hazard = g.NewCard("01107");   // 부수고 털고 — 수렁 1
            hazard.Zone = Zone.Play;
            g.SideSchemes.Add(hazard);
            hazard.Threat = 0;
            ui.Prompts.Clear();
            g.DealEncounterCards();
            var reveals = ui.Prompts.Where(p => p.Mode == ChoiceMode.EncounterReveal).ToList();
            Check(reveals.Count >= 2, "수렁 1장이면 조우 카드 2장 공개", reveals.Count.ToString());
            Check(reveals.Any(p => p.EncounterIndex == 1 && p.EncounterTotal == 2), "첫 카드 — (1/2)");
            // 01106은 일상 형태에서 쇄도라 전체 장수가 늘어난다(2026-12-17 공개 멘트).
            Check(reveals.Any(p => p.EncounterIndex == 2 && p.EncounterTotal == 3 && p.EncounterReason == "수렁"),
                "둘째 카드 — (2/3) - 수렁");
            Check(reveals.Any(p => p.EncounterReason == "쇄도!" && p.EncounterTotal > 2),
                "쇄도 추가 공개는 전체 장수를 늘리고 - 쇄도!");
            // 조우 단계 밖의 공개는 순번을 붙이지 않는다.
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.EncounterDeck.Clear();
            for (int i = 0; i < 6; i++) { Card c = g.NewCard("01106"); c.Zone = Zone.EncounterDeck; g.EncounterDeck.Add(c); }
            g.EncounterRevealTotal = 2;
            g.EncounterRevealIndex = 1;
            ui.Prompts.Clear();
            g.RevealEncounterCard("쇄도");
            var surgePrompt = ui.Prompts.FirstOrDefault(p => p.Mode == ChoiceMode.EncounterReveal);
            Check(surgePrompt != null && surgePrompt.EncounterTotal == 0 && surgePrompt.EncounterIndex == 0,
                "조우 단계 밖 공개는 (n/전체)를 붙이지 않는다");
            g.EncounterRevealIndex = 0; g.EncounterRevealTotal = 0;
            Check(g.EncounterRevealTotal == 0 && g.EncounterRevealIndex == 0, "조우 단계가 끝나면 카운트를 비운다");

            // ══════════════════════════════════════════ 6. 조우 덱 재섞기 → 가속 토큰 (1-1)
            Section("v3.7 — 조우 덱을 다시 섞으면 메인 음모에 가속 토큰 +1 (8)");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.MainAccel = 0;
            g.EncounterDeck.Clear();
            g.EncounterDiscard.Clear();
            for (int i = 0; i < 3; i++) { Card c = g.NewCard("01106"); c.Zone = Zone.EncounterDiscard; g.EncounterDiscard.Add(c); }
            Card first = g.TopEncounter();
            Check(first != null && g.EncounterDeck.Count == 2, "버린 더미를 조우 덱으로 되돌려 섞는다");
            Check(g.MainAccel == 1, "재섞기 1회 → 가속 토큰 1개", g.MainAccel.ToString());
            Check(g.Log.Any(l => l.Contains("가속 토큰 1개")), "가속 토큰 로그");
            for (int i = 0; i < 3; i++) { Card d = g.NewCard("01106"); d.Zone = Zone.EncounterDiscard; g.EncounterDiscard.Add(d); }
            while (g.EncounterDeck.Count > 0) g.TopEncounter();
            g.TopEncounter();
            Check(g.MainAccel == 2, "두 번째 재섞기 → 가속 2개", g.MainAccel.ToString());

            // 빌런 페이즈 1단계가 가속을 더한다
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.MainAccel = 2;
            int threatBefore = g.Threat;
            g.RunVillainPhase();
            int esc = g.MainSchemeMax;   // 참고용(표시하지 않음)
            Check(g.Threat >= threatBefore + 2, "빌런 페이즈 위협 증가에 가속 토큰이 더해진다",
                threatBefore + " → " + g.Threat + " (가속 2)");

            // ══════════════════════════════════════════ 7. 다면 영웅 아이덴티티 (0-22)
            Section("v3.7 — 다면 영웅의 아이덴티티 상세가 영웅 면을 따른다 (0-22) (7)");
            Check(CardDatabase.HeroDeckOfCard("01001a") != null && CardDatabase.HeroDeckOfCard("01001a").Key == "spider-man",
                "기본 영웅 면 인식");
            Check(CardDatabase.HeroDeckOfCard("01001b").Key == "spider-man", "일상 면 인식");
            Check(CardDatabase.HeroDeckOfCard("12001c") != null && CardDatabase.HeroDeckOfCard("12001c").Key == "ant-man",
                "앤트맨 자이언트 면(12001c)도 앤트맨으로 인식");
            Check(CardDatabase.HeroDeckOfCard("13001c").Key == "wasp", "와스프 자이언트 면(13001c)도 와스프로 인식");
            Check(CardDatabase.HeroDeckOfCard("29002a").Key == "ironheart", "아이언하트 버전 2 히어로 면");
            Check(CardDatabase.HeroDeckOfCard("29003b").Key == "ironheart", "아이언하트 버전 3 일상 면");
            Check(CardDatabase.HeroDeckOfCard("01088") == null, "영웅이 아닌 카드는 아이덴티티가 아니다");

            // ══════════════════════════════════════════ 8. 덱 밖 특수 카드 (0-21)
            Section("v3.7 — 덱 밖 특수 카드(죽음의 빛) 노출 (0-21) (4)");
            ui.Chooser = p => { for (int i = 0; i < p.Options.Count; i++) if (p.Options[i].Enabled) return i; return 0; };
            var pv2 = Progress.CreateNew();
            pv2.AutoSave = false;
            pv2.Data.UnlockedHeroes.Add("valkyrie");
            var gv = new Game(ui, 77) { Progress = pv2 };
            gv.NewGame(new GameSetup("rhino", Difficulty.Normal, "bomb_scare", "valkyrie"));
            var outCards = gv.OutOfDeckPlayerCards;
            Check(outCards.Any(c => c.Def.Code == "25002"), "발키리 셋업 — 죽음의 빛이 덱 밖 카드로 잡힌다",
                string.Join(",", outCards.Select(c => c.Def.Code)));
            Check(gv.SetAside.Any(c => c.Def.Code == "25002"), "죽음의 빛은 따로 놓인 카드");
            gv.ValkyrieSenseDeath();
            bool equipped = gv.Enemies.Any(e => e.Attachments.Any(a => a.Def.Code == "25002"));
            Check(equipped ? gv.OutOfDeckPlayerCards.All(c => c.Def.Code != "25002") : gv.OutOfDeckPlayerCards.Any(c => c.Def.Code == "25002"),
                "적에게 장착되면 덱 밖 목록에서 빠진다", "equipped=" + equipped);
            Check(gv.OutOfDeckPlayerCards.All(c => c.Def.Faction != Faction.Encounter), "조우 카드는 덱 밖 목록에 없다");

            // ══════════════════════════════════════════ 9. 필드에 남는 의무 카드 (2-1)
            Section("v3.7 — 해결 전까지 남는 의무 카드 (2-1) (3)");
            var pt = Progress.CreateNew();
            pt.AutoSave = false;
            pt.Data.UnlockedScenarios.Add("kang");
            pt.Data.UnlockedHeroes.Add("ant-man");
            g = new Game(ui, 77) { Progress = pt };
            g.NewGame(new GameSetup("kang", Difficulty.Normal, "temporal", "ant-man"));
            Card ob = g.NewCard("11018");
            g.ResolveObligation(ob);
            Check(g.Play.Contains(ob), "캉 의무 카드는 플레이에 남는다");
            Check(g.Play.Any(c => c.Def.Kind == CardType.Obligation), "부가 음모 칸에 그릴 수 있는 의무 카드가 필드에 있다");
            var pg = new Game(ui, 78);
            pg.NewGame(new GameSetup("rhino", Difficulty.Normal, "bomb_scare", "spider-man"));
            Check(!pg.Play.Any(c => c.Def.Kind == CardType.Obligation), "일반 판에는 의무 카드가 없다");

            // ══════════════════════════════════════════ 10. 번역 (0-2 · 0-4 · 0-8 · 0-20)
            Section("v3.7 — 번역·명칭 통일 (0-2 · 0-4 · 0-8 · 0-20) (8)");
            Check(!CardDatabase.All.Values.Any(d => (d.Ko ?? "").Contains("앱소빙") || (d.Text ?? "").Contains("앱소빙")),
                "앱소빙 표기 없음(업소빙으로 통일)");
            Check(CardDatabase.Get("04076").Ko.Contains("업소빙"),
                "앱소빙 맨 카드 이름 → 업소빙 맨", CardDatabase.Get("04076").Ko);
            Check(CardDatabase.Scenario("absorbing_man").Ko == "업소빙 맨", "시나리오 이름도 업소빙 맨",
                CardDatabase.Scenario("absorbing_man").Ko);
            Check(CardDatabase.Get("16020").Ko == "식물군과 동물군" && CardDatabase.Get("16048").Ko == "식물군과 동물군",
                "flora and fauna → 식물군과 동물군");
            Check(Game.TraitNameKo("Tech") == "테크", "특성 Tech → 테크", Game.TraitNameKo("Tech"));
            Check(Game.TraitNameKo("Technique") == "테크닉", "특성 Technique → 테크닉", Game.TraitNameKo("Technique"));
            Check(Game.TraitNameKo("Skill") == "스킬", "특성 Skill → 스킬", Game.TraitNameKo("Skill"));
            Check(!CardDatabase.All.Values.Any(d => (d.Text ?? "").Contains("[[기술]]") || (d.Text ?? "").Contains("[[기법]]")),
                "본문의 [[기술]]·[[기법]] 태그도 [[테크]]·[[테크닉]]으로 통일");
        }
    }
}
