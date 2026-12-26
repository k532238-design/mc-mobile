using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// v1.9.1 — 원작 룰 대원칙 5가지(CARD_RULES.md §0-1) 상시 검증.
    ///  1. 화살표(→) 비용 선불 & 불가 시 발동 불가
    ///  2. 공격 vs 비공격 엄격 구분 (경호·보복은 공격에만)
    ///  3. 타이밍·폼·대상 제한
    ///  4. 필드 이탈 시 완전 리셋
    ///  5. 카드 복사 금지(실제 객체 이동)
    /// </summary>
    public static partial class Program
    {
        private static void ClearHand(Game g)
        {
            foreach (Card c in g.Hand.ToList()) g.DiscardFromHand(c);
        }

        private static void V191(StubUi ui)
        {
            Game g;

            // ══════════════════════════════════════════ 1. 화살표 비용 선불
            Section("v1.9.1 — 원칙 1: 화살표(→) 비용 선불 (1)");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.Form = Form.Hero;
            g.Play.Clear();
            ClearHand(g);
            Card will = g.NewCard("01093");           // 불굴의 의지 — [physical] 자원 → 준비
            will.Zone = Zone.Play;
            g.Play.Add(will);
            g.Identity.Exhausted = true;

            string block = g.AbilityBlockReason(will);
            Check(block != null, "육체 자원이 없으면 발동이 사전 차단된다", block ?? "차단되지 않음");
            g.ActivateCard(will);
            Check(g.Play.Contains(will) && g.Identity.Exhausted,
                "차단되면 카드·히어로 상태가 발동 전 그대로다");

            Card str = g.NewCard("01090");            // 힘 — 육체 ×2
            str.Zone = Zone.Hand;
            g.Hand.Add(str);
            Check(g.AbilityBlockReason(will) == null, "육체 자원이 있으면 발동할 수 있다",
                g.AbilityBlockReason(will) ?? "");
            g.ActivateCard(will);
            Check(!g.Identity.Exhausted, "불굴의 의지: 히어로 준비");
            Check(!g.Play.Contains(will) && g.Discard.Contains(will), "불굴의 의지: 발동 후 버려진다");
            Check(g.Discard.Contains(str), "육체 자원을 지불했다");

            // 사전 차단이 정상 발동을 막지 않는다 — 자원이 넉넉하면 '부족' 사유가 나오면 안 된다
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.Form = Form.Hero;
            g.Play.Clear();
            ClearHand(g);
            for (int i = 0; i < 10; i++)
            {
                Card wild = g.NewCard("01044");       // 비브라늄 — 만능 ×2
                wild.Zone = Zone.Hand;
                g.Hand.Add(wild);
            }
            var falseBlocks = new List<string>();
            foreach (CardDef d in CardDatabase.All.Values)
            {
                if (d.Kind != CardType.Upgrade && d.Kind != CardType.Support && d.Kind != CardType.Ally) continue;
                Card probe = g.NewCard(d.Code);
                probe.Zone = Zone.Play;
                probe.Counters = 5;
                probe.MaxHp = d.Hp;
                g.Play.Add(probe);
                string why = g.AbilityBlockReason(probe);
                if (why != null && why.Contains("부족")) falseBlocks.Add(d.Code + " " + d.Ko + " — " + why);
                g.Play.Remove(probe);
            }
            Check(falseBlocks.Count == 0, "자원이 넉넉할 때 '자원 부족'으로 잘못 막는 카드가 없다",
                string.Join(" / ", falseBlocks.Take(6)));

            // 발동 도중 취소 → 발동 전 상태로 롤백
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.Form = Form.Hero;
            g.Play.Clear();
            ClearHand(g);
            Card tac = g.NewCard("01056");            // 전술공격팀 — 소진 + 카운터 → 피해 2
            tac.Zone = Zone.Play;
            tac.Counters = 3;
            g.Play.Add(tac);
            ui.Chooser = p => p.Mode == ChoiceMode.TargetEnemy ? -1 : 0;
            g.ActivateCard(tac);
            Check(tac.Counters == 3 && !tac.Exhausted && g.Play.Contains(tac),
                "발동 중 대상 선택을 취소하면 카운터·소진이 되돌아간다",
                $"카운터 {tac.Counters}, 소진 {tac.Exhausted}");
            Check(g.Log.Any(l => l.Contains("취소")), "취소 안내가 로그에 남는다");

            // 캠페인 기술 업그레이드 — 화살표 왼쪽(버리고 기록에서 제거)을 실행한다
            var techProg = CampaignProgress("crossbones");
            techProg.TakeCampaignUpgrade("hawkeye", "04155");
            var techUi = new StubUi();
            var techGame = new Game(techUi, 501) { Progress = techProg };
            techGame.NewGame(new GameSetup("crossbones", Difficulty.Normal, "hydra_assault", "hawkeye"));
            techGame.Form = Form.Hero;
            Card adren = techGame.Play.FirstOrDefault(x => x.Def.Code == "04155");
            Check(adren != null, "캠페인 카드가 셋업에 놓인다");
            techGame.Identity.Damage = 6;
            techGame.Identity.Exhausted = true;
            techUi.Chooser = p => 0;
            techGame.ActivateCard(adren);
            Check(!techGame.Identity.Exhausted && techGame.Identity.Damage == 1,
                "아드레날린 자극제: 준비 + 피해 5 치료",
                $"소진 {techGame.Identity.Exhausted}, 피해 {techGame.Identity.Damage}");
            Check(!techGame.Play.Contains(adren) && !techGame.Discard.Contains(adren) && adren.Zone == Zone.Removed && techGame.RemovedFromGame.Contains(adren), "아드레날린 자극제: 발동 후 게임에서 제거된다(버린 더미 아님)");
            Check(!techProg.CampaignCards("hawkeye").Contains("04155"), "아드레날린 자극제: 캠페인 기록에서 제거된다");

            var techProg2 = CampaignProgress("crossbones");
            techProg2.TakeCampaignUpgrade("hawkeye", "04156");
            var techGame2 = new Game(new StubUi(), 502) { Progress = techProg2 };
            techGame2.NewGame(new GameSetup("crossbones", Difficulty.Normal, "hydra_assault", "hawkeye"));
            techGame2.Form = Form.Hero;
            int handBeforeTech = techGame2.Hand.Count;
            techGame2.ActivateCard(techGame2.Play.First(x => x.Def.Code == "04156"));
            Check(techGame2.Hand.Count == Math.Min(20, handBeforeTech + 5), "전술 스캐너: 카드 5장을 뽑는다",
                handBeforeTech + " → " + techGame2.Hand.Count);

            var techProg3 = CampaignProgress("crossbones");
            techProg3.TakeCampaignUpgrade("hawkeye", "04158");
            var techGame3 = new Game(new StubUi(), 503) { Progress = techProg3 };
            techGame3.NewGame(new GameSetup("crossbones", Difficulty.Normal, "hydra_assault", "hawkeye"));
            techGame3.Form = Form.Hero;
            techGame3.Minions.Clear();
            Card dummyMinion = techGame3.NewCard("01129");
            dummyMinion.Zone = Zone.Play;
            dummyMinion.MaxHp = 20;
            techGame3.Minions.Add(dummyMinion);
            Card laser = techGame3.Play.First(x => x.Def.Code == "04158");
            techGame3.ActivateCard(laser);
            Check(dummyMinion.Damage == 5, "레이저 캐논: 교전 중인 적에게 피해 5", dummyMinion.Damage.ToString());
            Check(laser.Zone == Zone.Removed && techGame3.RemovedFromGame.Contains(laser)
                && !techGame3.Discard.Contains(laser) && !techGame3.Deck.Contains(laser),
                "레이저 캐논: 버린 더미·덱 재섞기에 들어가지 않고 게임에서 제거된다");
            Check(!techProg3.CampaignCards("hawkeye").Contains("04158"), "레이저 캐논: 캠페인 기록에서 제거된다");

            // ══════════════════════════════════════════ 2. 경호는 공격만 막는다
            Section("v1.9.1 — 원칙 2: 비공격 피해는 경호를 무시한다 (2)");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.Form = Form.Hero;
            g.Minions.Clear();
            PutMinionForTest(g, "01120");             // 무장 경비원(경호)
            Check(g.GuardMinionInPlay, "경호 하수인이 필드에 있다");

            tac = g.NewCard("01056");
            tac.Zone = Zone.Play;
            tac.Counters = 3;
            g.Play.Add(tac);
            ui.Prompts.Clear();
            ui.Chooser = p => 0;
            g.ActivateCard(tac);
            ChoicePrompt tacPrompt = ui.Prompts.FirstOrDefault(p => p.Title != null && p.Title.StartsWith("전술공격팀"));
            Check(tacPrompt != null && tacPrompt.Options.Any(o => ReferenceEquals(o.Tag, g.Villain)),
                "전술공격팀(피해 효과)은 경호 중에도 빌런을 고를 수 있다",
                tacPrompt == null ? "선택 창 없음" : string.Join(" / ", tacPrompt.Options.Select(o => o.Label)));

            // 헐크 — 공격 뒤 강제 반응의 '적 하나에게 피해 2'
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.Form = Form.Hero;
            g.Minions.Clear();
            PutMinionForTest(g, "01120");
            Card hulk = g.NewCard("01050");
            hulk.Zone = Zone.Play;
            hulk.MaxHp = hulk.Def.Hp;
            g.Play.Add(hulk);
            g.Deck.Clear();
            Card physical = g.NewCard("01090");
            physical.Zone = Zone.Deck;
            g.Deck.Add(physical);
            ui.Prompts.Clear();
            ui.Chooser = p => 0;
            g.AllyAttack(hulk);
            ChoicePrompt hulkPrompt = ui.Prompts.FirstOrDefault(p => p.Title != null && p.Title.StartsWith("헐크 — 피해"));
            Check(hulkPrompt != null && hulkPrompt.Options.Any(o => ReferenceEquals(o.Tag, g.Villain)),
                "헐크의 피해 2도 경호 중 빌런을 고를 수 있다",
                hulkPrompt == null ? "선택 창 없음" : string.Join(" / ", hulkPrompt.Options.Select(o => o.Label)));

            // 닉 퓨리 — '적 하나에게 피해 4'
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.Form = Form.Hero;
            g.Minions.Clear();
            PutMinionForTest(g, "01120");
            Card fury = g.NewCard("08019");
            fury.Zone = Zone.Play;
            fury.MaxHp = fury.Def.Hp;
            g.Play.Add(fury);
            ui.Prompts.Clear();
            ui.Chooser = p => p.Title == "닉 퓨리" ? 2 : 0;
            g.OnAllyEnter(fury);
            ChoicePrompt furyPrompt = ui.Prompts.FirstOrDefault(p => p.Title != null && p.Title.StartsWith("닉 퓨리 — 피해"));
            Check(furyPrompt != null && furyPrompt.Options.Any(o => ReferenceEquals(o.Tag, g.Villain)),
                "닉 퓨리의 피해 4도 경호 중 빌런을 고를 수 있다",
                furyPrompt == null ? "선택 창 없음" : string.Join(" / ", furyPrompt.Options.Select(o => o.Label)));

            // ══════════════════════════════════════════ 3. 타이밍·폼·대상
            Section("v1.9.1 — 원칙 3: 폼 조건 전수 검사 (3)");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            var alterBad = new List<string>();
            var heroBad = new List<string>();
            foreach (CardDef d in CardDatabase.All.Values)
            {
                if (d.Kind != CardType.Event) continue;
                string text = d.Text ?? "";
                // Wave 11 — 일상·히어로 행동을 모두 가진 이벤트(61019 전략 회의)는 양쪽 형태에서 플레이할 수 있다.
                bool dualForm = text.IndexOf("<b>히어로 행동</b>", StringComparison.Ordinal) >= 0 &&
                                text.IndexOf("<b>일상 행동</b>", StringComparison.Ordinal) >= 0;
                if (dualForm) continue;
                if (text.IndexOf("<b>히어로 행동</b>", StringComparison.Ordinal) >= 0)
                {
                    g.Form = Form.AlterEgo;
                    if (g.PlayBlockReason(g.NewCard(d.Code)) == null) alterBad.Add(d.Code + " " + d.Ko);
                }
                if (text.IndexOf("<b>일상 행동</b>", StringComparison.Ordinal) >= 0)
                {
                    g.Form = Form.Hero;
                    if (g.PlayBlockReason(g.NewCard(d.Code)) == null) heroBad.Add(d.Code + " " + d.Ko);
                }
            }
            Check(alterBad.Count == 0, "히어로 행동 이벤트는 일상 형태에서 플레이할 수 없다",
                string.Join(", ", alterBad.Take(10)));
            Check(heroBad.Count == 0, "일상 행동 이벤트는 히어로 형태에서 플레이할 수 없다",
                string.Join(", ", heroBad.Take(10)));

            // 행동 할인은 카드 플레이에만 (능력 비용에는 붙지 않는다)
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.Form = Form.Hero;
            g.Play.Clear();
            ClearHand(g);
            Card channel = g.NewCard("01018");        // 에너지 채널
            channel.Zone = Zone.Play;
            g.Play.Add(channel);
            Card energy = g.NewCard("01088");
            energy.Zone = Zone.Hand;
            g.Hand.Add(energy);
            ui.Pays.Clear();
            ui.Prompts.Clear();
            ui.Chooser = p => 0;
            g.ActivateCard(channel);
            PaymentRequest abilityPay = ui.Pays.FirstOrDefault(r => r.Title != null && r.Title.Contains("에너지 채널"));
            Check(abilityPay != null && !abilityPay.DiscountAllowed,
                "능력 비용에는 헬리캐리어 할인이 붙지 않는다",
                abilityPay == null ? "결제 창 없음" : "DiscountAllowed=" + abilityPay.DiscountAllowed);

            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.Form = Form.Hero;
            Card forJustice = GiveCard(g, "01060");   // 정의를 위해! (비용 1)
            ui.Pays.Clear();
            ui.Chooser = p => 0;
            g.PlayCard(forJustice);
            PaymentRequest playPay = ui.Pays.FirstOrDefault(r => r.Title != null && r.Title.Contains("플레이"));
            Check(playPay != null && playPay.DiscountAllowed, "카드 플레이 결제에는 할인이 허용된다",
                playPay == null ? "결제 창 없음" : "DiscountAllowed=" + playPay.DiscountAllowed);

            // 인쇄된 'play' 조건(특성) — 아무 영웅이나 플레이하지 못한다
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "ms-marvel");
            g.Form = Form.Hero;
            Check(g.PlayBlockReason(g.NewCard("08023")) != null,
                "퀀캐리어: [[어벤져]]가 아니면 플레이할 수 없다");
            Check(g.PlayBlockReason(g.NewCard("09026")) != null,
                "최고 마법사: [[신비]]가 아니면 플레이할 수 없다");
            Check(g.PlayBlockReason(g.NewCard("08018")) != null,
                "첩보술: [[스파이]] 캐릭터가 없으면 플레이할 수 없다");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.Form = Form.Hero;
            Check(g.PlayBlockReason(g.NewCard("08023")) == null, "퀀캐리어: [[어벤져]] 영웅은 플레이할 수 있다",
                g.PlayBlockReason(g.NewCard("08023")) ?? "");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "drs");
            g.Form = Form.Hero;
            Check(g.PlayBlockReason(g.NewCard("09026")) == null, "최고 마법사: [[신비]] 영웅은 플레이할 수 있다",
                g.PlayBlockReason(g.NewCard("09026")) ?? "");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "bwid");
            g.Form = Form.Hero;
            Check(g.PlayBlockReason(g.NewCard("08018")) == null, "첩보술: [[스파이]] 영웅은 플레이할 수 있다",
                g.PlayBlockReason(g.NewCard("08018")) ?? "");

            // '다른 적' — 난투는 첫 대상과 다른 적만 고른다
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.Form = Form.Hero;
            g.Minions.Clear();
            PutMinionForTest(g, "01129");
            PutMinionForTest(g, "01130");
            Card brawl = GiveCard(g, "05030");
            ui.Prompts.Clear();
            ui.Chooser = p => 0;
            g.PlayCard(brawl);
            var brawlPrompts = ui.Prompts.Where(p => p.Title != null && p.Title.StartsWith("난투 — ")).ToList();
            Check(brawlPrompts.Count == 2, "난투: 대상 선택 창이 두 번 뜬다", brawlPrompts.Count.ToString());
            if (brawlPrompts.Count == 2)
                Check(brawlPrompts[1].Options.Count == brawlPrompts[0].Options.Count - 1,
                    "난투: 두 번째 선택에서 첫 대상이 빠진다",
                    brawlPrompts[0].Options.Count + " → " + brawlPrompts[1].Options.Count);

            // 썬더클랩 — '서로 다른 적' 최대 3명
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "hulk");
            g.Form = Form.Hero;
            g.Minions.Clear();
            PutMinionForTest(g, "01129");
            PutMinionForTest(g, "01130");
            Card thunder = GiveCard(g, "10005");
            ui.Prompts.Clear();
            ui.Chooser = p => 0;
            g.PlayCard(thunder);
            var thunderPrompts = ui.Prompts.Where(p => p.Title != null && p.Title.StartsWith("썬더클랩")).ToList();
            Check(thunderPrompts.Count >= 2 && thunderPrompts[1].Options.Count == thunderPrompts[0].Options.Count - 1,
                "썬더클랩: 이미 고른 적은 다음 선택에서 빠진다",
                thunderPrompts.Count < 2 ? "선택 창 부족" : thunderPrompts[0].Options.Count + " → " + thunderPrompts[1].Options.Count);

            // ══════════════════════════════════════════ 4. 필드 이탈 리셋
            Section("v1.9.1 — 원칙 4: 필드 이탈 시 완전 리셋 (4)");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.Play.Clear();
            Card host = g.NewCard("01002");
            host.Zone = Zone.Play;
            host.MaxHp = host.Def.Hp;
            g.Play.Add(host);
            Card upg = g.NewCard("03031");            // 격노(장착 업그레이드)
            upg.Zone = Zone.Play;
            upg.Host = host;
            host.Attachments.Add(upg);
            upg.GrantedTraits.Add("Avenger");
            upg.Counters = 2;
            upg.Status = Status.Tough;
            upg.TempAtk = 3;
            upg.TempDef = 2;
            upg.Exhausted = true;
            upg.Damage = 1;
            g.DiscardFromPlay(upg, "테스트");
            Check(upg.Host == null && !host.Attachments.Contains(upg), "장착 관계가 끊긴다");
            Check(upg.GrantedTraits.Count == 0, "부여 특성이 사라진다");
            Check(upg.Counters == 0 && upg.Status == Status.None && upg.TempAtk == 0 && upg.TempDef == 0 &&
                  !upg.Exhausted && upg.Damage == 0, "카운터·상태이상·임시 버프·피해·소진이 0으로 돌아간다");

            // ══════════════════════════════════════════ 5. 카드 복사 금지
            Section("v1.9.1 — 원칙 5: 카드 복사 금지 — 실제 객체 이동 (5)");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.Form = Form.Hero;
            g.Minions.Clear();
            g.EncounterDeck.Clear();
            Card merchant = g.NewCard("01121");       // 무기 상인 — ★: 플레이에 놓는다
            merchant.Zone = Zone.EncounterDeck;
            g.EncounterDeck.Add(merchant);
            ui.Chooser = p => 0;
            g.DrawBoostCards(1, "테스트", BoostKind.Attack, 0);
            g.ResolveBoostEffects(false);
            Check(g.Minions.Any(m => ReferenceEquals(m, merchant)),
                "무기 상인은 부스트로 공개된 그 카드가 플레이에 놓인다");
            Check(!g.EncounterDiscard.Contains(merchant), "같은 카드가 조우 버린 더미에 남지 않는다");

            // 언론 보도 — 배반 카드를 복사하지 않고 그 카드로 한 번 더 해결한다
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.Form = Form.Hero;
            g.Play.Clear();
            ClearHand(g);
            PutPlay(g, "03009");                     // 업그레이드 1
            PutPlay(g, "01008");                     // 업그레이드 2
            Card media = g.NewCard("02049");          // 언론 보도
            media.Zone = Zone.Play;
            g.Play.Add(media);
            Card sabotage = g.NewCard("01188");       // 허를 찔림 — 업그레이드/서포트 하나를 버린다
            sabotage.Zone = Zone.EncounterDeck;
            ui.Chooser = p => 0;
            g.ResolveEncounter(sabotage);
            Check(g.EncounterDiscard.Count(x => ReferenceEquals(x, sabotage)) == 1,
                "언론 보도: 같은 배반 카드가 버린 더미에 두 번 들어가지 않는다");
            Check(!g.Play.Any(c => c.Def.Code == "03009" || c.Def.Code == "01008"),
                "언론 보도: '공개될 때'를 한 번 더 해결한다 (업그레이드 둘 다 버림)");

            // 둠스데이 체어 → M.O.D.O.K.
            g = NewSetup(ui, "klaw", Difficulty.Normal, "masters_of_evil", "spider-man");
            g.Minions.Clear();
            Card modok = g.NewCard("01184");
            modok.Zone = Zone.EncounterDeck;
            g.EncounterDeck.Insert(0, modok);
            Card chair = g.NewCard("01183");
            g.PutSideScheme(chair, "테스트");
            Check(g.Minions.Any(m => ReferenceEquals(m, modok)),
                "M.O.D.O.K.는 조우 덱의 그 카드가 필드로 온다");
            Check(!g.EncounterDeck.Contains(modok), "M.O.D.O.K. 카드가 조우 덱에 남지 않는다");

            // 고블린 하수인 — 버린 카드 그 자체가 교전 상태로
            g = NewSetup(ui, "mutagen_formula", Difficulty.Normal, "goblin_gimmicks", "spider-man");
            g.Minions.Clear();
            g.EncounterDeck.Clear();
            Card knight = g.NewCard("02022");         // 고블린 기사
            knight.Zone = Zone.EncounterDeck;
            g.EncounterDeck.Add(knight);
            Card taken = g.DiscardTopEncounterForGoblin("테스트");
            Check(ReferenceEquals(taken, knight) && g.Minions.Contains(knight),
                "고블린 하수인은 그 카드 자체가 교전 상태로 놓인다");
            Check(!g.EncounterDiscard.Contains(knight), "같은 카드가 조우 버린 더미에 남지 않는다");
        }
    }
}
