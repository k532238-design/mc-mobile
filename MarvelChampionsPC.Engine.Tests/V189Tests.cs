using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>v1.8.9 — 실기 피드백 17건 중 엔진·데이터로 검증할 수 있는 항목.</summary>
    public static partial class Program
    {
        private static void V189(StubUi ui)
        {
            Game g;

            // ══════════════════════════════════════════ 2·3. 인쇄 카운터(아이언 피스트 · 야간 간호사)
            Section("v1.8.9 — 아이언 피스트·야간 간호사 카운터 (2·3)");
            Check(Game.PrintedCounters("09014") == 2, "아이언 피스트는 신비 카운터 2개", Game.PrintedCounters("09014").ToString());
            Check(Game.PrintedCounters("09019") == 3, "야간 간호사는 의료 카운터 3개", Game.PrintedCounters("09019").ToString());
            Check(Game.PrintedCounters("06034") == 3, "향상된 체격은 육체 카운터 3개(스모크 테스트가 찾은 누락)", Game.PrintedCounters("06034").ToString());

            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.Form = Form.Hero;
            g.Minions.Clear();
            Card iron = GiveCard(g, "09014");
            ui.Chooser = p => 0;
            g.PlayCard(iron);
            Check(g.Play.Contains(iron) && iron.Counters == 2, "아이언 피스트가 카운터 2개로 등장", "counters=" + iron.Counters);

            PutMinionForTest(g, "01099", 0);
            Card goon = g.Minions.FirstOrDefault(m => m.Def.Kind == CardType.Minion) ?? g.Minions[0];
            goon.MaxHp = 8; goon.Damage = 0;
            ui.Chooser = p => p.Title == "아이언 피스트" ? 0 : 0;
            g.AllyAttack(iron, goon);
            Check(iron.Counters == 1, "난입 사용 시 신비 카운터 1개 소모", "counters=" + iron.Counters);
            Check(goon.Stunned, "아이언 피스트 난입: 그 적이 기절한다");
            Check(goon.Damage == 3, "아이언 피스트 난입: 공격 2 + 피해 1 = 3", "damage=" + goon.Damage);

            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.Form = Form.Hero;
            g.Play.Clear();
            Card nurse = GiveCard(g, "09019");
            ui.Chooser = p => 0;
            g.PlayCard(nurse);
            Check(g.Play.Contains(nurse) && nurse.Counters == 3, "야간 간호사가 의료 카운터 3개로 등장", "counters=" + nurse.Counters);
            g.Identity.Damage = 3;
            g.ActivateCard(nurse);
            Check(nurse.Counters == 2, "야간 간호사 사용 → 카운터 2", "counters=" + nurse.Counters);
            Check(g.Identity.Damage == 2, "야간 간호사: 피해 1 치료", "damage=" + g.Identity.Damage);

            // ══════════════════════════════════════════ 5. 압도 — 버린 고블린 하수인은 '그 카드'를 놓는다
            Section("v1.8.9 — 조우 덱 '본다/버린다' vs '준다' (5)");
            g = NewSetup(ui, "risky_business", Difficulty.Normal, "goblin_gimmicks", "spider-man");
            g.Form = Form.Hero;
            g.EncounterDeck.Clear();
            Card goblinA = g.NewCard("02023");     // 고블린 병사
            Card goblinB = g.NewCard("02024");     // 고블린 노예
            Card trick = g.NewCard("01130");
            g.EncounterDeck.Add(trick);
            g.EncounterDeck.Add(goblinA);
            g.EncounterDeck.Add(goblinB);
            int deckBefore = g.EncounterDeck.Count;
            Card overrun = g.NewCard("02028");
            g.OnWave1SideSchemeDefeated(overrun);
            Check(g.Minions.Any(m => ReferenceEquals(m, goblinA)),
                "압도: 버린 고블린 하수인이 그대로 플레이에 놓인다");
            Check(!g.EncounterDiscard.Any(c => ReferenceEquals(c, goblinA)),
                "압도: 같은 카드가 버린 더미에 남지 않는다(복사본 금지)");
            Check(g.Minions.Count(m => m.Def.Code == "02023") == 1 &&
                  g.Discard.All(c => c.Def.Code != "02023") &&
                  g.EncounterDeck.All(c => c.Def.Code != "02023") &&
                  g.EncounterDiscard.All(c => c.Def.Code != "02023"),
                "압도: 하수인 카드가 필드/버린 더미/덱에 중복으로 존재하지 않는다");
            Check(g.EncounterDiscard.Any(c => ReferenceEquals(c, trick)), "압도: 하수인이 아닌 카드는 버린다");
            Check(g.EncounterDeck.Count == deckBefore - 2, "압도: 조우 덱에서 정확히 2장이 빠진다", g.EncounterDeck.Count.ToString());

            // 사악한 야망(02032) — 버린 고블린을 '놓는' 선택도 같은 카드로
            g = NewSetup(ui, "risky_business", Difficulty.Normal, "goblin_gimmicks", "spider-man");
            g.Form = Form.Hero;
            g.VillainStage = 0;
            g.EncounterDeck.Clear();
            Card goblinC = g.NewCard("02023");
            g.EncounterDeck.Add(goblinC);
            g.EncounterDeck.Add(g.NewCard("01130"));
            ui.Chooser = p => p.Title == "사악한 야망" ? 1 : 0;   // 그 하수인을 교전 상태로 놓는다
            g.ResolveWave1Treachery(g.NewCard("02032"));
            Check(g.Minions.Any(m => ReferenceEquals(m, goblinC)), "사악한 야망: 버린 고블린을 그 카드 그대로 놓는다");
            Check(!g.EncounterDiscard.Any(c => ReferenceEquals(c, goblinC)), "사악한 야망: 복사본이 남지 않는다");

            // 부스트 카드도 '그 자체'가 움직인다(고블린 노예·괴물)
            g = NewSetup(ui, "risky_business", Difficulty.Normal, "goblin_gimmicks", "spider-man");
            g.Form = Form.Hero;
            // v3.13.3 — 기본 셋업은 노먼 오스본 면이라 '공격하려 하면 악명'으로 대체된다.
            //  부스트 카드 검증이므로 그린 고블린 면으로 바꾼 뒤 공격시킨다.
            g.FlipGoblinForm(true);
            g.Identity.MaxHp = 40;
            g.Minions.Clear();
            g.EncounterDeck.Clear();
            Card thrall = g.NewCard("02024");
            g.EncounterDeck.Add(thrall);
            ui.Chooser = p => p.Mode == ChoiceMode.Defense ? p.IndexOfTag("none") : 0;
            g.VillainAttacks("테스트");
            Check(g.Minions.Any(m => ReferenceEquals(m, thrall)),
                "고블린 노예(부스트): 부스트 카드 그 자체가 교전 상태로 등장");
            Check(!g.EncounterDiscard.Any(c => ReferenceEquals(c, thrall)),
                "고블린 노예(부스트): 버린 더미에 복사본이 남지 않는다");

            g.Minions.Clear();
            g.EncounterDeck.Clear();
            Card monster = g.NewCard("02025");
            g.EncounterDeck.Add(monster);
            ui.Chooser = p => p.Mode == ChoiceMode.Defense ? p.IndexOfTag("none") : 0;
            g.VillainAttacks("테스트");
            Check(g.EncounterDeck.Any(c => ReferenceEquals(c, monster)) &&
                  !g.EncounterDiscard.Any(c => ReferenceEquals(c, monster)),
                "괴물(부스트): '이 카드를 조우 덱에 섞는다' 를 그 카드로 처리");

            // ══════════════════════════════════════════ 6·12. 멜터 · 소진된 영웅 클릭
            Section("멜터: 동료가 없으면 히어로 방어·그냥 맞기 모두 자유 (01132 원문)");
            g = NewSetup(ui, "klaw", Difficulty.Normal, "masters_of_evil", "spider-man");
            g.Form = Form.Hero;
            g.Identity.Exhausted = false;
            g.Play.Clear();
            PutMinionForTest(g, "01132");
            Card melter = g.Minions.First(m => m.Def.Code == "01132");
            ui.Prompts.Clear();
            ui.Chooser = TakeHit;
            g.MinionAttack(melter);
            ChoicePrompt dp = ui.Prompts.LastOrDefault(p => p.Mode == ChoiceMode.Defense);
            Check(dp != null, "멜터 공격에 방어 선택 창이 뜬다");
            if (dp != null)
            {
                int heroOpt = dp.IndexOfTag("hero");
                int noneOpt = dp.IndexOfTag("none");
                Check(heroOpt >= 0 && dp.Options[heroOpt].Enabled, "동료가 없을 때 영웅 방어가 가능하다");
                // 01132: "must defend ... with an ally they control, if able" — 동료가 없으면 강제 자체가 없다.
                Check(noneOpt >= 0 && dp.Options[noneOpt].Enabled, "동료가 없으면 '그냥 맞기'도 가능하다");
            }

            g.Play.Clear();
            Card ally = g.NewCard("01083"); ally.Zone = Zone.Play; ally.MaxHp = ally.Def.Hp; g.Play.Add(ally);
            ui.Prompts.Clear();
            ui.Chooser = p => 0;
            g.MinionAttack(melter);
            dp = ui.Prompts.LastOrDefault(p => p.Mode == ChoiceMode.Defense);
            if (dp != null)
            {
                int heroOpt = dp.IndexOfTag("hero");
                int noneOpt = dp.IndexOfTag("none");
                int allyOpt = dp.IndexOfTag("ally");
                Check(heroOpt >= 0 && !dp.Options[heroOpt].Enabled, "동료가 있으면 멜터는 동료로만 방어한다(영웅 방어 막힘)");
                Check(allyOpt >= 0 && dp.Options[allyOpt].Enabled, "동료 방어는 가능하다");
                Check(noneOpt >= 0 && !dp.Options[noneOpt].Enabled, "동료가 있으면 그냥 맞을 수 없다");
            }

            // 소진된 영웅 — 방어 불가, '그냥 맞기' 가능(UI 가 영웅 클릭을 그냥 맞기로 보낸다)
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.Form = Form.Hero;
            g.Identity.Exhausted = true;
            g.Play.Clear();
            ui.Prompts.Clear();
            ui.Chooser = TakeHit;
            g.AttackPlayerCore(3, false, false, "테스트 공격");
            dp = ui.Prompts.LastOrDefault(p => p.Mode == ChoiceMode.Defense);
            if (dp != null)
            {
                int heroOpt = dp.IndexOfTag("hero");
                int noneOpt = dp.IndexOfTag("none");
                Check(heroOpt >= 0 && !dp.Options[heroOpt].Enabled, "소진된 영웅은 방어할 수 없다");
                Check(noneOpt >= 0 && dp.Options[noneOpt].Enabled, "소진된 영웅일 때는 '그냥 맞기'가 가능하다");
            }

            // ══════════════════════════════════════════ 7. 집단의 힘 — 0명이면 취소
            Section("v1.8.9 — 집단의 힘: 동료 0명 처리 (7)");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "captain-america");
            g.Form = Form.Hero;
            g.Play.Clear();
            Card sinon = GiveCard(g, "03017");
            int handBefore = g.Hand.Count;
            ui.Chooser = p => p.Title == "집단의 힘" ? -1 : 0;
            g.PlayCard(sinon);
            Check(g.Hand.Contains(sinon), "소진할 동료가 없으면 카드가 손으로 돌아온다(플레이 취소)");
            Check(g.Hand.Count == handBefore, "취소하면 비용도 복구된다", g.Hand.Count + " vs " + handBefore);
            Check(!g.Discard.Contains(sinon), "취소하면 버린 더미에 남지 않는다");

            g.Play.Clear();
            Card a1 = g.NewCard("01083"); a1.Zone = Zone.Play; a1.MaxHp = a1.Def.Hp; g.Play.Add(a1);
            sinon = GiveCard(g, "03017");
            handBefore = g.Hand.Count;
            ui.Chooser = p => p.Title == "집단의 힘" ? -1 : 0;   // 동료가 있어도 '그만 소진한다'
            g.PlayCard(sinon);
            Check(g.Hand.Contains(sinon) && !a1.Exhausted, "소진 0명으로 그만두면 플레이가 취소된다");
            Check(g.Hand.Count == handBefore, "0명 취소 시 손패 수가 그대로다", g.Hand.Count + " vs " + handBefore);

            g.Play.Clear();
            a1 = g.NewCard("01083"); a1.Zone = Zone.Play; a1.MaxHp = a1.Def.Hp; g.Play.Add(a1);
            sinon = GiveCard(g, "03017");
            int handBefore2 = g.Hand.Count;
            ui.Chooser = p => p.Title == "집단의 힘" ? 0 : 0;
            g.PlayCard(sinon);
            Check(a1.Exhausted, "동료를 고르면 소진된다");
            Check(g.Hand.Count >= handBefore2 - 0 && !g.Hand.Contains(sinon), "카드를 1장 뽑고 카드는 버려진다", g.Hand.Count.ToString());

            // ══════════════════════════════════════════ 8. 비브라늄 슈트 — 피해 이동도 '입힌 피해'
            Section("v1.8.9/v3.12.1 — 비브라늄 슈트: 이동된 피해도 입힌 피해로 처리 (8)");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "black-panther");
            g.Form = Form.Hero;
            g.Minions.Clear();
            g.Play.Clear();
            PutMinionForTest(g, "01099");
            Card toughMinion = g.Minions[0];
            toughMinion.MaxHp = 10; toughMinion.Damage = 1;
            g.AddStatus(toughMinion, Status.Tough, "강인함");
            int moved = g.MoveDamage(toughMinion, 2, "비브라늄 슈트");
            // v3.12.1 — 공식 FAQ: 이동된 피해도 '입힌 피해'다. 강인함이 막고 상태 카드가 버려진다.
            Check(moved == 0 && toughMinion.Damage == 1, "강인함이 이동된 피해를 막는다", "damage=" + toughMinion.Damage);
            Check(!toughMinion.Tough, "피해 이동으로 강인함 상태 카드가 버려진다");
            int moved2 = g.MoveDamage(toughMinion, 2, "비브라늄 슈트");
            Check(moved2 == 2 && toughMinion.Damage == 3, "강인함이 없으면 피해가 그대로 이동한다", "damage=" + toughMinion.Damage);

            // ══════════════════════════════════════════ 9. 플레이매트를 벗어난 카드 초기화
            Section("v1.8.9 — 플레이매트를 벗어난 카드는 초기 상태로 (9)");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.Form = Form.Hero;
            g.Play.Clear();
            Card dirty = g.NewCard("01083");
            dirty.Zone = Zone.Play; dirty.MaxHp = dirty.Def.Hp; g.Play.Add(dirty);
            dirty.Counters = 2; dirty.Status = Status.Tough; dirty.TempAtk = 3; dirty.TempThw = 1;
            dirty.Exhausted = true; dirty.Damage = 1;
            g.DiscardFromPlay(dirty, "테스트");
            Check(dirty.Counters == 0 && dirty.Status == Status.None && !dirty.Exhausted && dirty.Damage == 0 &&
                  dirty.TempAtk == 0 && dirty.TempThw == 0, "버린 카드는 카운터·상태이상·피해·임시 버프가 모두 0");

            Card stray = g.NewCard("01056");
            stray.Zone = Zone.Discard; stray.Counters = 3; stray.Status = Status.Stunned; stray.TempDef = 2;
            g.Discard.Add(stray);
            int fixedCount = g.NormalizeOffFieldCards();
            Check(fixedCount >= 1 && stray.Counters == 0 && stray.Status == Status.None && stray.TempDef == 0,
                "덱·버린 더미의 낡은 상태도 안전망이 초기화한다", "fixed=" + fixedCount);

            // 안전망은 정상 게임 상태를 훼손하지 않는다(손패·덱·플레이 영역 그대로)
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            int hand0 = g.Hand.Count, deck0 = g.Deck.Count, play0 = g.Play.Count;
            Card keep = g.NewCard("01056");
            keep.Zone = Zone.Play; keep.Counters = 3; g.Play.Add(keep);
            g.NormalizeOffFieldCards();
            Check(g.Hand.Count == hand0 && g.Deck.Count == deck0 && g.Play.Count == play0 + 1,
                "NormalizeOffFieldCards 는 존을 건드리지 않는다");
            Check(keep.Counters == 3, "플레이 영역 카드의 카운터는 그대로다");
            Check(g.Identity != null && g.Villain != null && g.Identity.Damage == 0, "아이덴티티·빌런 상태는 그대로다");

            // ══════════════════════════════════════════ 11. 비전 — 에너지 소비해서 +2
            Section("v1.8.9 — 비전: 에너지 자원을 소비해 +2 (11)");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.Form = Form.Hero;
            g.Play.Clear();
            Card vision = GiveCard(g, "01068");
            ui.Chooser = p => 0;
            g.PlayCard(vision);
            Check(g.Play.Contains(vision), "비전이 플레이 영역에 있다");
            Check(g.CanActivate(vision), "비전은 클릭해서 능력을 쓸 수 있는 동료로 인식된다(UI 화이트리스트 누락 수정)");
            vision.Exhausted = true;                    // 소진 중에도 '행동'은 쓸 수 있다
            int energyBefore = g.Hand.Count(c => c.Def.Res.Contains("energy") || c.Def.Res.Contains("wild"));
            ui.Chooser = p => 0;                        // 저지 +2
            ui.Prompts.Clear();
            g.ActivateCard(vision);
            Check(vision.TempThw == 2, "비전: 저지 +2", "thw=" + vision.TempThw);
            Check(vision.Counters == 1, "비전: 라운드당 1회 표시");
            Check(g.Hand.Count < energyBefore + 1, "에너지 자원을 소비했다", "hand=" + g.Hand.Count);

            // ══════════════════════════════════════════ 13. 그린 고블린 (I/II/III) 간접 피해 조건
            Section("v1.8.9 — 그린 고블린 단계별 '공개될 때' 피해 (13)");
            g = NewSetup(ui, "risky_business", Difficulty.Normal, "goblin_gimmicks", "spider-man");
            g.Form = Form.AlterEgo;
            Card gg1 = g.NewCard("02001b");
            g.Villain = gg1;
            g.Identity.Damage = 0;
            ui.Chooser = p => 0;
            g.OnVillainRevealed(gg1);
            Check(g.Identity.Damage == 0, "그린 고블린 (I): 일상 형태에서는 피해를 받지 않는다", "damage=" + g.Identity.Damage);

            g = NewSetup(ui, "risky_business", Difficulty.Normal, "goblin_gimmicks", "spider-man");
            g.Form = Form.AlterEgo;
            Card gg2 = g.NewCard("02002b");
            g.Villain = gg2;
            g.Identity.Damage = 0;
            ui.Chooser = p => 0;
            ui.Prompts.Clear();
            g.OnVillainRevealed(gg2);
            Check(g.Identity.Damage == 3, "그린 고블린 (II): 일상 형태에서도 간접 피해 3", "damage=" + g.Identity.Damage);
            Check(ui.Prompts.Any(p => p.Mode == ChoiceMode.TargetCharacter), "그린 고블린 (II): 간접 피해를 나누어 배분한다");

            g = NewSetup(ui, "risky_business", Difficulty.Normal, "goblin_gimmicks", "spider-man");
            g.Form = Form.Hero;
            Card gg3 = g.NewCard("02003b");
            g.Villain = gg3;
            g.Identity.Damage = 0;
            Card ally3 = g.NewCard("01083"); ally3.Zone = Zone.Play; ally3.MaxHp = ally3.Def.Hp; g.Play.Add(ally3);
            ui.Prompts.Clear();
            g.OnVillainRevealed(gg3);
            Check(g.Identity.Damage == 4, "그린 고블린 (III): 피해 4는 나누지 않고 히어로가 받는다", "damage=" + g.Identity.Damage);
            Check(!ui.Prompts.Any(p => p.Mode == ChoiceMode.TargetCharacter), "그린 고블린 (III): 배분 선택 창이 없다");

            // ══════════════════════════════════════════ 14. 단계 전환 배너
            Section("v1.8.9 — 단계 전환 배너 5종 (14)");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.Form = Form.Hero;
            g.Play.Clear(); g.Minions.Clear();
            ui.Anims.Clear();
            ui.Chooser = p => p.Mode == ChoiceMode.Defense ? p.IndexOfTag("none") : 0;
            g.EndPlayerPhase();
            var want = new[] { "적군 턴!", "위험 단계", "빌런 단계", "조우 단계", "플레이어 턴!" };
            var bannerTexts = ui.Anims.Where(a => a.StartsWith("Banner|") || a.StartsWith("BigBanner|"))
                                      .Select(a => a.Substring(a.IndexOf('|') + 1)).ToList();
            int searchFrom = 0;
            bool ordered = true;
            foreach (string w in want)
            {
                int at = bannerTexts.FindIndex(searchFrom, t => t == w);
                if (at < 0) { ordered = false; break; }
                searchFrom = at + 1;
            }
            Check(ordered, "배너가 적군 턴! → 위험 단계 → 빌런 단계 → 조우 단계 → 플레이어 턴! 순서로 뜬다",
                string.Join(" / ", bannerTexts));

            // 번개(02044)는 '간접 피해'라 나누어 받는다(히어로 고정 피해가 아니다)
            g = NewSetup(ui, "risky_business", Difficulty.Normal, "goblin_gimmicks", "spider-man");
            g.Form = Form.Hero;
            g.Play.Clear(); g.Minions.Clear();
            g.EncounterDeck.Clear();
            g.EncounterDeck.Add(g.NewCard("02044"));   // 부스트 1
            g.EncounterDeck.Add(g.NewCard("02044"));   // 부스트 1
            Card bolt = g.NewCard("02044");
            ui.Prompts.Clear();
            ui.Chooser = p => 0;
            g.ResolveWave1Treachery(bolt);
            Check(ui.Prompts.Any(p => p.Mode == ChoiceMode.TargetCharacter && p.Title == "번개"),
                "번개: 간접 피해를 나누어 배분한다(대상 선택 창)");

            // ══════════════════════════════════════ 15. 간접 피해 진행률
            Section("v1.8.9 — 간접 피해 배분 진행률 0/3 → 2/3 (15)");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.Form = Form.AlterEgo;
            g.Play.Clear();
            ui.Prompts.Clear();
            ui.Chooser = p => 0;
            g.AssignDamage(3, "테스트");
            var msgs = ui.Prompts.Where(p => p.Title == "테스트").Select(p => p.Message).ToList();
            Check(msgs.Count >= 3, "간접 피해를 한 점씩 3번 묻는다", msgs.Count.ToString());
            Check(msgs.Count > 0 && msgs[0].Contains("0/3"), "첫 선택 창에 0/3", msgs.FirstOrDefault());
            Check(msgs.Count > 1 && msgs[1].Contains("1/3"), "두 번째에 1/3", msgs.Count > 1 ? msgs[1] : "");
            Check(msgs.Count > 2 && msgs[2].Contains("2/3"), "세 번째에 2/3", msgs.Count > 2 ? msgs[2] : "");

            // ══════════════════════════════════════════ 4. 조우 카드를 해결하는 동안 필드에 유지
            Section("v1.8.9 — 조우 카드는 효과를 다 해결할 때까지 필드에 남는다 (4)");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.Form = Form.Hero;
            g.Play.Clear(); g.Minions.Clear();
            g.EncounterDeck.Clear();
            Card treach = g.NewCard("01133");   // 대혼란의 지배자들 (배반)
            g.EncounterDeck.Add(treach);
            string focusDuring = null, focusAfter = "?";
            ui.Chooser = p =>
            {
                if (p.Mode == ChoiceMode.EncounterReveal) focusDuring = g.FocusCard != null ? g.FocusCard.Def.Code : "null";
                return 0;
            };
            g.RevealEncounterCard("테스트");
            ui.Chooser = p => 0;
            focusAfter = g.FocusCard == null ? "null" : g.FocusCard.Def.Code;
            Check(focusDuring == "01133", "조우 카드 공개 중 FocusCard 가 그 카드다", focusDuring ?? "없음");
            Check(focusAfter == "null", "효과 해결이 끝나면 필드에서 비운다", focusAfter);

            // 하수인은 그 자체가 보드에 남으므로 Focus 로 잡지 않는다(중복 방지)
            g.EncounterDeck.Clear();
            Card minionCard = g.NewCard("01101");
            g.EncounterDeck.Add(minionCard);
            bool minionFocused = false;
            ui.Chooser = p => { if (p.Mode == ChoiceMode.EncounterReveal) minionFocused = g.FocusCard != null; return 0; };
            g.RevealEncounterCard("테스트");
            ui.Chooser = p => 0;
            Check(!minionFocused, "하수인 카드는 필드에 남기지 않는다(보드 카드와 중복)");
        }
    }
}
