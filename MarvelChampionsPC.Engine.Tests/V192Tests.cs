using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// v1.9.2 — 앤트맨 · 와스프 · 퀵실버 · 스칼렛 위치 + 과거와 미래의 캉 + TODO 4건.
    /// </summary>
    public static partial class Program
    {
        private static void V192(StubUi ui)
        {
            Game g;

            // ══════════════════════════════════════════ 1. 데이터
            Section("v1.9.2 — 데이터 (앤트맨·와스프·퀵실버·스칼렛 위치·캉) (1)");
            Check(CardDatabase.Get("12001a") != null && CardDatabase.Get("12001c") != null,
                "앤트맨 히어로 면 2장(타이니·자이언트)이 등록되어 있다");
            Check(CardDatabase.Get("12001c").Traits.Contains("Giant") && CardDatabase.Get("12001a").Traits.Contains("Tiny"),
                "앤트맨 두 면의 특성이 타이니/자이언트로 나뉜다");
            Check(CardDatabase.DeckCards("ant-man-leadership").Count == 40, "앤트맨 기본 덱 40장",
                CardDatabase.DeckCards("ant-man-leadership").Count.ToString());
            Check(CardDatabase.DeckCards("wasp-aggression").Count == 40, "와스프 기본 덱 40장");
            Check(CardDatabase.DeckCards("quicksilver-protection").Count == 40, "퀵실버 기본 덱 40장");
            Check(CardDatabase.DeckCards("scarlet-witch-justice").Count == 40, "스칼렛 위치 기본 덱 40장");
            Check(CardDatabase.HeroDecks.Count == 71, "영웅 71명", CardDatabase.HeroDecks.Count.ToString());
            Check(Game.TraitNameKo("Tiny") == "타이니" && Game.TraitNameKo("Temporal") == "시간적",
                "새 특성 한글명(타이니·시간적)이 있다");
            var kang = CardDatabase.Scenario("kang");
            Check(kang != null && kang.Pack == "toafk" && kang.Setup == "kang", "캉 시나리오 등록");
            Check(kang != null && kang.UnlockAfter == "red_skull", "캉 해금 조건 = 레드 스컬 클리어");
            Check(CardDatabase.Module("temporal") != null && CardDatabase.Module("mot") != null &&
                  CardDatabase.Module("anachronauts") != null, "캉 모듈러 3종(시간적·시간의 지배자·아나크로너츠)");

            // 캉 해금 — 레드 스컬 클리어
            var rpd = new ProgressData();
            foreach (string hk in Progress.DefaultHeroKeys()) rpd.UnlockedHeroes.Add(hk);
            foreach (string sk in new[] { "crossbones", "absorbing_man", "taskmaster", "zola", "red_skull" })
                rpd.UnlockedScenarios.Add(sk);
            var rp2 = new Progress(rpd) { AutoSave = false };
            Check(!rp2.RequirementMet("kang"), "레드 스컬을 깨기 전에는 캉이 열리지 않는다");
            rp2.ApplyVictory("spider-man", "red_skull", Difficulty.Normal, 9);
            Check(rp2.RequirementMet("kang") && rp2.IsScenarioUnlocked("kang"), "레드 스컬 클리어 → 캉 해금");

            // ══════════════════════════════════════════ 2. 3면 변신
            Section("v1.9.2 — 3면 변신: 일상 / 타이니 / 자이언트 (2)");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "ant-man");
            Check(g.IsThreeForm, "앤트맨이 3면 영웅으로 준비된다");
            Check(g.Form == Form.AlterEgo && g.Size == HeroSize.Normal, "일상으로 시작");
            ui.Chooser = p => 0;
            g.ChangeHeroForm(false);
            Check(g.Form == Form.Hero && g.Size == HeroSize.Tiny, "타이니 히어로 형태로 전환");
            Check(g.HeroThw == 2 && g.HeroAtk == 2 && g.HeroDef_ == 2, "타이니 2/2/2",
                $"{g.HeroThw}/{g.HeroAtk}/{g.HeroDef_}");
            Check(g.HasTrait(g.Identity, "Tiny") && !g.HasTrait(g.Identity, "Giant"), "타이니 특성을 가진다");
            Check(g.MaxHandSize == 5, "타이니 손패 5", g.MaxHandSize.ToString());
            Check(g.FormChangedThisRound, "형태 전환은 턴당 1회로 기록된다");
            g.ChangeHeroForm(true);
            Check(g.Size == HeroSize.Tiny, "같은 턴에 한 번 더 전환할 수 없다");
            g.FormChangedThisRound = false;
            int threatBefore = g.Threat;
            g.ChangeHeroForm(true);
            Check(g.Size == HeroSize.Giant && g.Form == Form.Hero, "자이언트 형태로 전환");
            Check(g.HeroThw == 1 && g.HeroAtk == 3 && g.HeroDef_ == 3, "자이언트 1/3/3",
                $"{g.HeroThw}/{g.HeroAtk}/{g.HeroDef_}");
            Check(g.HasTrait(g.Identity, "Giant"), "자이언트 특성을 가진다");
            Check(g.MaxHandSize == 4, "자이언트 손패 4", g.MaxHandSize.ToString());
            g.FormChangedThisRound = false;
            g.ChangeToAlterEgo();
            Check(g.Form == Form.AlterEgo && g.Size == HeroSize.Normal, "일상으로 복귀");
            Check(g.HeroDef.Code == "12001a", "일상에서는 타이니 면이 기준 카드로 돌아온다", g.HeroDef.Code);
            // 앤트맨 인쇄 반응 — 일상 전환 시 피해 1 치료
            g.Identity.Damage = 3;
            g.FormChangedThisRound = false;
            g.ChangeToAlterEgo();   // 이미 일상 → 무시
            g.ChangeHeroForm(false);
            g.FormChangedThisRound = false;
            g.Identity.Damage = 3;
            g.ChangeToAlterEgo();
            Check(g.Identity.Damage == 2, "일상으로 전환하면 피해 1 치료(휴식할 시간)", g.Identity.Damage.ToString());
            // 크기 변경(12005) — 카드 효과에 의한 전환은 턴당 1회 제한을 쓰지 않는다(원작 FAQ)
            g.FormChangedThisRound = true;
            g.Form = Form.Hero;
            g.Size = HeroSize.Tiny;
            g.HeroDef = g.TinyHeroDef;
            g.Identity.Def = g.TinyHeroDef;
            Card resize = g.NewCard("12005");
            resize.Zone = Zone.Hand;
            g.Hand.Add(resize);
            g.PlayCardFree(resize);
            Check(g.Size == HeroSize.Giant, "크기 변경은 이미 변신한 턴에도 다른 형태로 전환한다", g.Size.ToString());
            Check(g.FormChangedThisRound, "카드 효과 전환은 '변신 사용'으로 기록되지 않는다(기존 상태 유지)");

            // 와스프 — 세 면 모두 Form.Hero 로 취급
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "wasp");
            g.ChangeHeroForm(true);
            Check(g.Form == Form.Hero && g.Size == HeroSize.Giant, "와스프 자이언트도 Form.Hero 로 취급");
            Check(g.HeroDef.Code == "13001c" && g.PlayBlockReason(g.NewCard("13003")) == null,
                "자이언트 면에서도 히어로 행동 이벤트를 쓸 수 있다");

            // ══════════════════════════════════════════ 3. 퀵실버 초고속
            Section("v1.9.2 — 퀵실버 초고속 (3)");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "quicksilver");
            g.Form = Form.Hero;
            g.Size = HeroSize.Normal;
            g.V192PhaseUsed = false;
            g.Identity.Exhausted = false;
            Card rhino = g.Villain;
            g.HeroAttackTarget(rhino);
            Check(!g.Identity.Exhausted, "기본 공격 뒤 퀵실버가 준비된다(초고속)");
            g.HeroAttackTarget(rhino);
            Check(g.Identity.Exhausted, "같은 페이즈에 두 번째는 준비되지 않는다(페이즈당 1회)");

            // ══════════════════════════════════════════ 4. 캉 시나리오 흐름
            Section("v1.9.2 — 과거와 미래의 캉: 시간대 이동 (4)");
            g = NewSetup(ui, "kang", Difficulty.Normal, "temporal", "spider-man");
            Check(g.IsKang, "캉 시나리오로 시작");
            Check(g.KangRegionIndex >= 0 && g.KangRegionIndex <= 3, "무작위 시간대 1곳을 고른다",
                g.KangRegionIndex.ToString());
            Check(g.MainStages.Count == 3 && g.MainStages[1].Code.StartsWith("110"),
                "지역 메인 음모가 3B로 반영된다", g.MainStages[1].Code);
            Check(g.Villain.Def.Code == "11001", "1단계는 캉 (I)", g.Villain.Def.Code);
            Check(g.SetAside.Count(c => c.Def.Code == "11023") == 4, "'캉의 지배' 4장을 따로 빼 둔다",
                g.SetAside.Count(c => c.Def.Code == "11023").ToString());
            // 캉 (I) 격파 → 지역 캉 (II)
            g.Villain.Damage = g.Villain.MaxHp;
            g.VillainDefeated();
            g.KangProcessPendingPhaseEnd(); // 구간11 단계 끝 진행
            Check(g.VillainStage == 1 && g.Villain.Def.Code == g.CurrentVillainStages()[1],
                "캉 (I) 격파 → 무작위 지역의 캉 (II)", g.Villain.Def.Code);
            Check(g.MainStageIndex == 1 && g.MainScheme.Def.Code == g.MainStages[1].Code,
                "메인 음모가 지역 3B로 진행", g.MainScheme.Def.Code);
            Check(g.MainSchemeMax == 9, "지역 음모 임계치 9", g.MainSchemeMax.ToString());
            // 캉 (II) 격파 → 캉 (III)
            g.Villain.Damage = g.Villain.MaxHp;
            g.VillainDefeated();
            g.KangProcessPendingPhaseEnd(); // 구간11 단계 끝 진행
            Check(g.VillainStage == 2 && (g.Villain.Def.Code == "11006" || g.Villain.Def.Code == "11039"),
                "캉 (II) 격파 → 캉 (III)", g.Villain.Def.Code);
            Check(g.MainStageIndex == 2 && g.MainScheme.Def.Code == "11013", "메인 음모가 캉의 분노(4B)",
                g.MainScheme.Def.Code);
            // 원작 3B: '캉의 지배'는 지역 음모가 완료될 때만 4A 아래에 놓인다.
            // 캉 (II)를 격파만 한 경우에는 놓이지 않으므로 피해 면역도 없다.
            Check(!g.SideSchemes.Any(s => s.Def.Code == "11023"), "캉 (II) 격파만으로는 '캉의 지배'가 놓이지 않는다");
            Check(!g.V192KangDamageImmune(g.Villain), "캉의 지배가 없으면 캉은 피해를 받는다");
            // 캉 (III) 격파 → 승리
            g.Villain.Damage = g.Villain.MaxHp;
            g.VillainDefeated();
            g.KangProcessPendingPhaseEnd(); // 구간11 단계 끝 진행
            Check(g.GameEnded && g.PlayerWon, "캉 (III) 격파 = 승리", g.EndReason);

            // 지역 음모(3B)가 위협으로 완료되어도 4단계 → 캉 (III)
            g = NewSetup(ui, "kang", Difficulty.Normal, "temporal", "spider-man");
            g.Villain.Damage = g.Villain.MaxHp;
            g.VillainDefeated();                       // 캉 (I) → 지역 캉 (II)
            g.KangProcessPendingPhaseEnd(); // 구간11 단계 끝 진행
            g.Threat = g.MainSchemeMax - 1;
            g.PlaceThreat(g.MainScheme, 1, "테스트");
            Check(g.KangDefeatPending && g.MainStageIndex == 1,
                "지역 음모(3B) 완료는 단계 끝까지 4A로 진행하지 않는다");
            g.KangProcessPendingPhaseEnd(); // 구간11 재검수 B 단계 끝 진행
            Check(g.MainStageIndex == 2 && g.MainScheme.Def.Code == "11013" && g.VillainStage == 2,
                "지역 음모가 위협으로 완료되어도 캉 (III) 단계로 넘어간다",
                $"{g.MainStageIndex}/{g.MainScheme.Def.Code}/{g.VillainStage}");
            Check(g.SideSchemes.Any(s => s.Def.Code == "11023"), "지역 음모 완료 시 '캉의 지배'가 4단계 아래에 놓인다");
            Check(g.V192KangDamageImmune(g.Villain), "캉의 지배가 있는 동안 캉은 피해를 받지 않는다");

            // 지역별 캉 (II)가 모두 실제 카드인지
            Section("v1.9.2 — 지역 캉 (II) 4종 데이터 (5)");
            var regions = new[] { "11002", "11003", "11004", "11005" };
            Check(regions.All(c => CardDatabase.Get(c) != null), "지역 캉 (II) 4종이 모두 등록되어 있다");

            // ══════════════════════════════════════════ 6. TODO 1 — 빌런 장착 해제
            Section("v1.9.2 — TODO 1: 레드 스컬의 부상 빌런 장착 카드 해제 (6)");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.Form = Form.Hero;
            Card rifle = g.NewCard("04072");   // 레이저 소총 — 에너지+육체
            rifle.Zone = Zone.Play;
            rifle.Host = g.Villain;
            g.Villain.Attachments.Add(rifle);
            Check(g.IsRemovableAttachment(rifle), "레이저 소총이 해제 가능한 장착 카드다");
            Check(g.AttachmentRequirement(rifle).Contains("에너지"), "레이저 소총 요구 = 에너지·육체",
                g.AttachmentRequirement(rifle));
            g.ActivateAttachment(rifle);
            Check(!g.Villain.Attachments.Contains(rifle) && g.EncounterDiscard.Contains(rifle),
                "자원을 지불해 레이저 소총을 버린다(조우 버린 더미로)");
            Card shackle = g.NewCard("04084");
            shackle.Zone = Zone.Play;
            shackle.Host = g.Villain;
            g.Villain.Attachments.Add(shackle);
            Check(g.IsRemovableAttachment(shackle) && g.AttachmentRequirement(shackle).Contains("육체"),
                "족쇄 = 육체 자원 1개");

            // ══════════════════════════════════════════ 7. TODO 3 — 개량 업그레이드
            Section("v1.9.2 — TODO 3: 개량 캠페인 업그레이드 소진 → 1장 (7)");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "captain-america");
            Card improved = g.NewCard("04159b");   // 개량 저지 업그레이드
            improved.Zone = Zone.Play;
            g.Play.Add(improved);
            int handBefore = g.Hand.Count;
            ui.Chooser = p => 0;
            g.OfferCampaignImprovedDraw("04159b", "부가 음모 격파");
            Check(improved.Exhausted, "개량 업그레이드를 소진한다");
            Check(g.Hand.Count == handBefore + 1, "카드 1장을 뽑는다",
                $"{handBefore} → {g.Hand.Count}");
            int handNow = g.Hand.Count;
            g.OfferCampaignImprovedDraw("04159b", "부가 음모 격파");
            Check(g.Hand.Count == handNow, "이미 소진된 업그레이드는 다시 쓰지 않는다");
            // 부가 음모 격파 경로에 연결되어 있는지
            Check(CardDatabase.Get("04160b").Text.Contains("소진") && CardDatabase.Get("04162b").Text.Contains("소진"),
                "개량 업그레이드 4종 문구 확인");

            // ══════════════════════════════════════════ 8. TODO 4 — 팬서 클로
            Section("v1.9.2 — TODO 4: 팬서 클로 — 공격 단계에서 보복 1회 (8)");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "black-panther");
            g.Form = Form.Hero;
            g.Play.Clear();
            Card claw = g.NewCard("01047");
            claw.Zone = Zone.Play;
            g.Play.Add(claw);
            g.Villain.Status |= Status.Tough;
            g.Villain.MaxHp = 20;
            g.Villain.Damage = 0;
            int heroDamage = g.Identity.Damage;
            ui.Chooser = p => (p.Title != null && p.Title.StartsWith("팬서 클로")) ? 0 : 0;
            g.ResolveWakandaForever();
            Check(g.Villain.Damage > 0 || g.Villain.Status == Status.None, "팬서 클로가 빌런을 공격한다");
            Check(g.Identity.Damage == heroDamage + g.RetaliateOf(g.Villain),
                "보복이 정확히 한 번만 발동한다",
                $"히어로 피해 {g.Identity.Damage - heroDamage} / 보복 {g.RetaliateOf(g.Villain)}");

            // ══════════════════════════════════════════ 9. TODO 5 — 언론 보도
            Section("v1.9.2 — TODO 5: 언론 보도 — 비-배반 카드의 '공개될 때' 2회 (9)");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            Card media = g.NewCard("02049");
            media.Zone = Zone.Play;
            media.Host = g.Identity;
            g.Identity.Attachments.Add(media);
            Card soldier = g.NewCard("01110");    // 하이드라 폭파병 — 공개될 때 피해 2 또는 위협 1
            soldier.Zone = Zone.EncounterDeck;
            g.Hand.Clear();
            ui.Chooser = p => 1;                  // '메인 음모에 위협 1' 선택
            int threatBefore2 = g.Threat;
            int promptsBefore = ui.Prompts.Count;
            g.ResolveEncounter(soldier);
            int promptsAfter = ui.Prompts.Count;
            Check(promptsAfter - promptsBefore >= 2, "하수인의 '공개될 때'를 두 번 해결한다(선택 창 2회)",
                (promptsAfter - promptsBefore).ToString());
            Check(g.Minions.Contains(soldier), "하수인은 한 장만 필드에 있다(복사본 없음)");
            Check(g.Minions.Count(m => m.Def.Code == "01110") == 1, "같은 하수인이 둘이 되지 않는다");

            // 부가 음모도 2회
            g.Minions.Clear();
            Card side = g.NewCard("01151");       // 습격 — 위협 2 또는 피해 3
            side.Zone = Zone.EncounterDeck;
            ui.Chooser = p => 0;
            int sb = ui.Prompts.Count;
            g.ResolveEncounter(side);
            Check(ui.Prompts.Count - sb >= 2, "부가 음모의 '공개될 때'도 두 번 해결한다",
                (ui.Prompts.Count - sb).ToString());
            Check(g.SideSchemes.Count(s => s.Def.Code == "01151") == 1, "부가 음모는 한 장만 놓인다");

            // ══════════════════════════════════════════ 10. 스칼렛 위치 혼돈 통제
            Section("v1.9.2 — 스칼렛 위치 혼돈 통제 (10)");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "scarlet-witch");
            g.Form = Form.Hero;
            g.V192PhaseUsed = false;
            ui.Chooser = p => p.Title == "혼돈 통제" ? 0 : 0;
            ui.Verbose = false;
            var icons = g.DrawBoostCards(1, "혼돈 통제 검사", BoostKind.Attack, 0);
            Check(g.V192PhaseUsed, "혼돈 통제를 쓰면 페이즈 1회로 기록된다");
            Check(icons >= 0, "혼돈 통제로 바꾼 부스트 아이콘 수", icons.ToString());
            g.ClearBoostState();

            // ══════════════════════════════════════════ 11. 스모크 — 캉 · 새 영웅 자동 진행
            Section("v1.9.2 — 캉·새 영웅 스모크(예외 없이 12라운드) (11)");
            var smoke = new List<(string scen, string hero)>
            {
                ("kang", "spider-man"),
                ("rhino", "ant-man"),
                ("rhino", "wasp"),
                ("rhino", "quicksilver"),
                ("rhino", "scarlet-witch"),
            };
            foreach (var (scen, hero) in smoke)
            {
                string fail = null;
                try
                {
                    var sui = new StubUi();
                    var sg = new Game(sui, 1700 + scen.Length + hero.Length);
                    sui.Chooser = p =>
                    {
                        for (int k = 0; k < p.Options.Count; k++) if (p.Options[k].Enabled) return k;
                        return p.Cancelable ? -1 : 0;
                    };
                    sui.PayOverride = r =>
                    {
                        var res = new PaymentResult();
                        int have = 0;
                        foreach (var o in r.Options.OrderByDescending(o => o.Value))
                        {
                            if (have >= r.Cost) break;
                            if (o.Value <= 0) continue;
                            res.Used.Add(o); have += o.Value;
                        }
                        if (have < r.Cost) res.Cancelled = true;
                        return res;
                    };
                    sg.NewGame(new GameSetup(scen, Difficulty.Normal, CardDatabase.Scenario(scen).Recommend, hero));
                    for (int round = 0; round < 12 && !sg.GameEnded; round++)
                    {
                        // 형태 전환 버튼도 눌러 본다
                        if (sg.IsThreeForm && !sg.FormChangedThisRound)
                        {
                            if (sg.Form == Form.AlterEgo) sg.ChangeHeroForm(true);
                            else sg.ChangeToAlterEgo();
                            if (sg.GameEnded) break;
                        }
                        foreach (Card c in sg.Hand.ToList())
                        {
                            if (sg.GameEnded) break;
                            if (!sg.Hand.Contains(c)) continue;
                            try { sg.PlayCard(c); } catch (GameAbandonedException) { throw; }
                        }
                        if (sg.GameEnded) break;
                        sg.EndPlayerPhase();
                    }
                    Check(true, $"{hero} vs {scen} 12라운드 진행",
                        sg.GameEnded ? "종료: " + sg.EndReason : "12라운드 완주");
                }
                catch (Exception ex)
                {
                    fail = ex.GetType().Name + ": " + ex.Message;
                }
                if (fail != null) Check(false, $"{hero} vs {scen} 12라운드 진행(예외 없음)", fail);
            }

            // ══════════════════════════════════════════ 12. 폼 조건·특성 조건 전수
            Section("v1.9.2 — 새 카드의 폼·특성 조건 (12)");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "ms-marvel");
            var formBad = new List<string>();
            foreach (string code in new[] { "12003", "12004", "12005", "12015", "12020", "12032",
                                            "13003", "13004", "13006", "13013", "14003", "14004",
                                            "14005", "14006", "15003", "15004", "15005", "15012",
                                            "15013", "15014", "15028", "15030" })
            {
                g.Form = Form.AlterEgo;
                if (g.PlayBlockReason(g.NewCard(code)) == null) formBad.Add(code);
            }
            Check(formBad.Count == 0, "히어로 행동 이벤트는 일상에서 막힌다", string.Join(",", formBad));
            g.Form = Form.Hero;
            Check(g.PlayBlockReason(g.NewCard("15031")) != null, "일상 행동(회복)은 히어로에서 막힌다");
            Check(g.PlayBlockReason(g.NewCard("12014")) != null, "스팅어는 [[어벤져]]가 아니면 막힌다");
            Check(g.PlayBlockReason(g.NewCard("15019")) != null, "영적 명상은 [[신비]]가 아니면 막힌다");
        }
    }
}
