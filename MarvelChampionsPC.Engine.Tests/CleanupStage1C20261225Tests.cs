using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    public static partial class Program
    {
        // 조우 덱을 keep장만 남기고 나머지는 버린 더미로 옮긴다(보기 부족 상황 재현).
        // 반환값은 옮긴 뒤 버린 더미 장수 — 재섞기가 일어나면 이 수가 줄고 가속이 붙는다.
        private static int CcTrimEncounter(Game g, int keep)
        {
            var rest = g.EncounterDeck.Skip(keep).ToList();
            g.EncounterDeck.RemoveRange(keep, rest.Count);
            foreach (Card c in rest) { c.Zone = Zone.EncounterDiscard; g.EncounterDiscard.Add(c); }
            g.MainAccel = 0;
            return g.EncounterDiscard.Count;
        }

        private static int CcCompassionOffers(StubUi ui)
        {
            return ui.Prompts.Count(p => (p.PreviewCode == "32182" || p.PreviewCode == "32192") &&
                                         p.Message != null && p.Message.Contains("회복한 뒤입니다"));
        }

        private static void CleanupStage1C20261225(StubUi ui)
        {
            Section("정리 1단계 묶음 C — 연민 회복 반응·조우 덱 보기·Elite 부여 현행 (2026-12-25)");
            ui.MultiChooser = null; ui.PayOverride = null; ui.Chooser = p => 0;

            // ── 근사13 연민: 카드 효과 회복 뒤에도 제시 (32182·32192 양쪽)
            foreach (string code in new[] { "32182", "32192" })
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 42);
                g.Form = Form.AlterEgo; g.RecalcIdentity();
                g.Identity.Damage = 5;
                Card ally = CaPlay(g, g.Active, "01020"); ally.Damage = 2;
                Card comp = CaPlay(g, g.Active, code);
                int hand0 = g.Hand.Count;
                ui.Prompts.Clear(); ui.Chooser = p => 0;
                g.Heal(g.Identity, 1);   // 카드 효과 회복을 공용 Heal로 재현
                Check(CcCompassionOffers(ui) == 1 && !g.Play.Contains(comp) &&
                      comp.Zone == Zone.Removed && g.Identity.Damage == 1 &&
                      ally.Damage == 2 && g.Hand.Count == hand0 + 1,
                    "근사13 " + code + " 카드 효과 회복 뒤 연민 제시·피해 3 회복·1장 드로우",
                    "offers=" + CcCompassionOffers(ui) + " idDmg=" + g.Identity.Damage +
                    " hand " + hand0 + "->" + g.Hand.Count);
            }

            // 근사13: 기본 회복에서는 Heal 훅+명시 제시가 겹치지 않고 한 번만 제시
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 42);
                g.Form = Form.AlterEgo; g.RecalcIdentity();
                g.Identity.Damage = 5; g.Identity.Exhausted = false;
                Card comp = CaPlay(g, g.Active, "32182");
                ui.Prompts.Clear();
                ui.Chooser = p => (p.PreviewCode == "32182" &&
                                   p.Message != null && p.Message.Contains("회복한 뒤입니다")) ? -1 : 0;
                g.Recover();
                Check(CcCompassionOffers(ui) == 1 && g.Play.Contains(comp) && g.Identity.Damage < 5,
                    "근사13 기본 회복 연민 제시 1회만(이중 제시 없음), 거절하면 남음",
                    "offers=" + CcCompassionOffers(ui) + " idDmg=" + g.Identity.Damage);
            }

            // 근사13: 다른 플레이어의 연민도 그 플레이어 기준으로 제시·드로우
            {
                Game g = CaDuo(ui);
                PlayerState p2 = g.Players[1];
                p2.Form = Form.AlterEgo;
                p2.Identity.Damage = 5;
                Card comp = CaPlay(g, p2, "32192");
                int hand0 = g.Players[0].Hand.Count, hand1 = p2.Hand.Count;
                ui.Prompts.Clear(); ui.Chooser = p => 0;
                g.Heal(p2.Identity, 1);
                Check(CcCompassionOffers(ui) == 1 && !p2.Play.Contains(comp) &&
                      p2.Identity.Damage == 1 && p2.Hand.Count == hand1 + 1 &&
                      g.Players[0].Hand.Count == hand0 && g.ActiveIndex == 0,
                    "근사13 다른 플레이어 연민 제시, 그 플레이어가 회복·드로우",
                    "offers=" + CcCompassionOffers(ui) + " p2Dmg=" + p2.Identity.Damage +
                    " p2Hand " + hand1 + "->" + p2.Hand.Count);
            }

            // 근사13: 사본 둘 다 같은 회복에 각각 한 번씩 (연민 자신의 회복으로 재제시 없음)
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 42);
                g.Form = Form.AlterEgo; g.RecalcIdentity();
                g.Identity.Damage = 8;
                Card c1 = CaPlay(g, g.Active, "32182");
                Card c2 = CaPlay(g, g.Active, "32192");
                int hand0 = g.Hand.Count;
                ui.Prompts.Clear(); ui.Chooser = p => 0;
                g.Heal(g.Identity, 1);
                Check(CcCompassionOffers(ui) == 2 && !g.Play.Contains(c1) && !g.Play.Contains(c2) &&
                      g.Identity.Damage == 1 && g.Hand.Count == hand0 + 2,
                    "근사13 연민 사본 2장 각각 제시, 자기 회복으로 이중 제시 없음",
                    "offers=" + CcCompassionOffers(ui) + " idDmg=" + g.Identity.Damage);
            }

            // 근사13: 히어로 형태·동료만 회복·실제 회복량 0이면 제시 없음
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 42);
                g.Form = Form.Hero; g.RecalcIdentity();
                g.Identity.Damage = 5;
                Card comp = CaPlay(g, g.Active, "32182");
                ui.Prompts.Clear(); ui.Chooser = p => 0;
                g.Heal(g.Identity, 1);
                Check(CcCompassionOffers(ui) == 0 && g.Play.Contains(comp),
                    "근사13 히어로 형태에서는 연민 미제시(일상 반응)");
            }
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 42);
                g.Form = Form.AlterEgo; g.RecalcIdentity();
                g.Identity.Damage = 0;
                Card ally = CaPlay(g, g.Active, "01020"); ally.Damage = 2;
                Card comp = CaPlay(g, g.Active, "32182");
                ui.Prompts.Clear(); ui.Chooser = p => 0;
                g.Heal(ally, 1);
                g.Heal(g.Identity, 2);   // 실제 회복량 0
                Check(CcCompassionOffers(ui) == 0 && g.Play.Contains(comp),
                    "근사13 동료만 회복·회복량 0이면 연민 미제시");
            }

            // ── 근사16 조우 덱 보기: 모자라도 재섞지 않고 있는 카드만 본다
            // 블라인드폴드 33014 — 덱 2장(<5)
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 42);
                int disc0 = CcTrimEncounter(g, 2);
                Card ally = CaPlay(g, g.Active, "33014");
                ui.Prompts.Clear(); ui.Chooser = p => 0;
                new MarvelChampionsPC.Engine.Cards.Handlers.BlindfoldHandler()
                    .OnEnterPlay(MarvelChampionsPC.Engine.Cards.CardSystem.Runtime(g), ally);
                var dropPrompt = ui.Prompts.LastOrDefault(p => p.PreviewCode == "33014" &&
                                                                p.Mode == ChoiceMode.TargetHand);
                Check(dropPrompt != null && dropPrompt.Options.Count == 2 &&
                      g.EncounterDeck.Count == 1 && g.EncounterDiscard.Count == disc0 + 1 &&
                      g.MainAccel == 0,
                    "근사16 블라인드폴드 덱 2장만 보고 1장 버림, 재섞기·가속 없음",
                    "deck=" + g.EncounterDeck.Count + " disc " + disc0 + "->" + g.EncounterDiscard.Count +
                    " accel=" + g.MainAccel);
            }
            // 팔콘 23014 — 덱 2장(<3)
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 42);
                int disc0 = CcTrimEncounter(g, 2);
                Card ally = CaPlay(g, g.Active, "23014");
                ui.Prompts.Clear(); ui.Chooser = p => 0;
                new MarvelChampionsPC.Engine.Cards.Handlers.W4BFalcon()
                    .OnEnterPlay(MarvelChampionsPC.Engine.Cards.CardSystem.Runtime(g), ally);
                Check(g.EncounterDeck.Count == 2 && g.EncounterDiscard.Count == disc0 && g.MainAccel == 0,
                    "근사16 팔콘(23014) 덱 2장만 보고 되돌림, 재섞기 없음",
                    "deck=" + g.EncounterDeck.Count + " disc=" + g.EncounterDiscard.Count);
            }
            // 적진으로 16161 — 덱 1장(<2)
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 42);
                int disc0 = CcTrimEncounter(g, 1);
                int hand0 = g.Hand.Count;
                ui.Prompts.Clear();
                ui.Chooser = p => p.Message != null && p.Message.Contains("버릴 카드를 고르세요") ? -1 : 0;
                new MarvelChampionsPC.Engine.Cards.Handlers.GmwMarket_16161()
                    .ResolveEvent(MarvelChampionsPC.Engine.Cards.CardSystem.Runtime(g),
                                  g.NewCard("16161"), null);
                Check(g.EncounterDeck.Count == 1 && g.EncounterDiscard.Count == disc0 &&
                      g.MainAccel == 0 && g.Hand.Count == hand0 + 1,
                    "근사16 적진으로 덱 1장만 보고 되돌림·드로우, 재섞기 없음",
                    "deck=" + g.EncounterDeck.Count + " disc=" + g.EncounterDiscard.Count);
            }
            // 넓은 자세 22008 — 덱 2장(<3)
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 42);
                int disc0 = CcTrimEncounter(g, 2);
                ui.Prompts.Clear(); ui.Chooser = p => 0;
                g.NebulaGlanceTop(3, "넓은 자세");
                Check(g.EncounterDeck.Count == 1 && g.EncounterDiscard.Count == disc0 + 1 &&
                      g.MainAccel == 0,
                    "근사16 넓은 자세 덱 2장만 보고 1장 버림, 재섞기 없음");
            }
            // 갬빗 동료 48021 — 덱 2장(<3)
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 42);
                int disc0 = CcTrimEncounter(g, 2);
                Card ally = CaPlay(g, g.Active, "48021");
                ui.Prompts.Clear(); ui.Chooser = p => 0;
                g.W84GambitEnter(ally);
                Check(g.EncounterDeck.Count == 1 && ally.Attachments.Count == 1 &&
                      g.EncounterDiscard.Count == disc0 && g.MainAccel == 0,
                    "근사16 갬빗(48021) 덱 2장만 보고 1장 아래에 둠, 재섞기 없음");
            }
            // 멜린다 메이 50023 — 덱 0장
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 42);
                int disc0 = CcTrimEncounter(g, 0);
                Card ally = CaPlay(g, g.Active, "50023");
                ui.Prompts.Clear(); ui.Chooser = p => 0;
                g.W91AfterAllyBasicPower(ally);
                Check(!ui.Prompts.Any(p => p.Title == "멜린다 메이") &&
                      g.EncounterDeck.Count == 0 && g.EncounterDiscard.Count == disc0 &&
                      g.MainAccel == 0,
                    "근사16 멜린다 메이 덱 비면 재섞어 보지 않음");
            }
            // 위장 잠입 51016 — 덱 2장(<5)
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 42);
                int disc0 = CcTrimEncounter(g, 2);
                Card scheme = g.NewCard("51016"); scheme.Zone = Zone.Play;
                ui.Prompts.Clear(); ui.Chooser = p => p.Cancelable ? -1 : 0;
                g.W95PlayerSideSchemeReward(scheme, g.Active);
                Check(g.EncounterDeck.Count == 2 && g.EncounterDiscard.Count == disc0 &&
                      g.MainAccel == 0,
                    "근사16 위장 잠입 덱 2장만 보고 되돌림, 재섞기 없음");
            }
            // 특종을 잡아라 52005 — 덱 1장(<2), 실크
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "silk", 42);
                int disc0 = CcTrimEncounter(g, 1);
                Card scheme = g.NewCard("52005"); scheme.Zone = Zone.Play;
                ui.Prompts.Clear(); ui.Chooser = p => 0;
                g.W96PlayerSideSchemeReward(scheme, g.Active);
                Check(g.EncounterDeck.Count == 0 && g.W96TuckedOf(g.Active).Count == 1 &&
                      g.EncounterDiscard.Count == disc0 && g.MainAccel == 0,
                    "근사16 특종을 잡아라 덱 1장만 보고 끼워 넣음, 재섞기 없음");
            }
            // 마담 웹 52021 — 덱 1장
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 42);
                int disc0 = CcTrimEncounter(g, 1);
                Card ally = CaPlay(g, g.Active, "52021");
                ui.Prompts.Clear(); ui.Chooser = p => p.Cancelable ? -1 : 0;
                g.W96MadameWebEnter(ally);
                Check(g.EncounterDeck.Count == 1 && g.EncounterDiscard.Count == disc0 &&
                      g.MainAccel == 0,
                    "근사16 마담 웹 덱 1장만 보고 되돌림, 재섞기 없음");
            }
            // 뛰어난 도둑 37001b — 덱 0장, 갬빗 일상
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "gambit", 42);
                g.Form = Form.AlterEgo; g.RecalcIdentity();
                g.Identity.Exhausted = false;
                int disc0 = CcTrimEncounter(g, 0);
                ui.Prompts.Clear(); ui.Chooser = p => 0;
                g.W65ThiefExtraordinaire();
                Check(g.EncounterDeck.Count == 0 && g.EncounterDiscard.Count == disc0 &&
                      g.MainAccel == 0,
                    "근사16 뛰어난 도둑 덱 비면 재섞어 보지 않음");
            }
            // 이중 요원 04031b — 내 덱·조우 덱 모두 비고 버린 더미만 있음
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-woman", 42);
                g.Form = Form.AlterEgo; g.RecalcIdentity();
                int disc0 = CcTrimEncounter(g, 0);
                foreach (Card c in g.Deck.ToList()) { c.Zone = Zone.Discard; g.Discard.Add(c); }
                g.Deck.Clear();
                int ownDisc0 = g.Discard.Count;
                ui.Prompts.Clear(); ui.Chooser = p => 0;
                g.Wave2AlterEgoSpecial();
                Check(g.Deck.Count == 0 && g.EncounterDeck.Count == 0 &&
                      g.Discard.Count == ownDisc0 && g.EncounterDiscard.Count == disc0 &&
                      g.MainAccel == 0,
                    "근사16 이중 요원 빈 덱은 재섞어 보지 않음(고를 덱 없음)");
            }
            // 안젤라 18011 맨 위 10장 탐색 — 덱 3장(하수인 없음)
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 42);
                var nonMinions = g.EncounterDeck.Where(c => c.Def.Kind != CardType.Minion).Take(3).ToList();
                g.EncounterDeck.RemoveAll(c => nonMinions.Contains(c));
                g.EncounterDeck.InsertRange(0, nonMinions);
                int disc0 = CcTrimEncounter(g, 3);
                Card ally = CaPlay(g, g.Active, "18011");
                ui.Prompts.Clear(); ui.Chooser = p => 0;
                new MarvelChampionsPC.Engine.Cards.Handlers.GamAlly_18011()
                    .OnEnterPlay(MarvelChampionsPC.Engine.Cards.CardSystem.Runtime(g), ally);
                Check(g.EncounterDeck.Count == 3 && g.EncounterDiscard.Count == disc0 &&
                      g.MainAccel == 0 && !g.Play.Contains(ally),
                    "근사16 안젤라 맨 위 탐색 덱 3장만, 재섞어 채우지 않음·하수인 없어 버려짐",
                    "deck=" + g.EncounterDeck.Count + " disc=" + g.EncounterDiscard.Count);
            }
            // 이미 있던 보기 카드 회귀 — 팔콘 03011·헤임달 06020 덱 2장
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 42);
                int disc0 = CcTrimEncounter(g, 2);
                Card ally = CaPlay(g, g.Active, "03011");
                ui.Prompts.Clear(); ui.Chooser = p => 0;
                new MarvelChampionsPC.Engine.Cards.Handlers.FalconHandler()
                    .OnEnterPlay(MarvelChampionsPC.Engine.Cards.CardSystem.Runtime(g), ally);
                Check(g.EncounterDeck.Count == 2 && g.EncounterDiscard.Count == disc0 &&
                      g.MainAccel == 0,
                    "근사16 팔콘(03011) 기존 보기 유지 — 덱 2장만");
            }
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 42);
                int disc0 = CcTrimEncounter(g, 2);
                Card ally = CaPlay(g, g.Active, "06020");
                ui.Prompts.Clear(); ui.Chooser = p => 0;
                new MarvelChampionsPC.Engine.Cards.Handlers.Wave1BAlly_06020()
                    .OnEnterPlay(MarvelChampionsPC.Engine.Cards.CardSystem.Runtime(g), ally);
                Check(g.EncounterDeck.Count == 1 && g.EncounterDiscard.Count == disc0 + 1 &&
                      g.MainAccel == 0,
                    "근사16 헤임달 기존 보기 유지 — 덱 2장만 보고 1장 버림");
            }

            // ── 근사4 Elite 부여: 사용자 결정 현행대로 — 수정 없이 동작 고정
            // 이미 Elite 하수인이 있어도 플레이 중 하수인에게 Elite를 부여해 2명이 공존한다.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "hercules", 42);
                g.W106HeroSetup(g.Active);
                Card elite = g.NewCard("01102"); elite.Zone = Zone.Play; elite.EngagedWith = g.Active;
                g.PutMinion(elite);                       // 샌드맨 — 인쇄 Elite
                Card whirl = g.NewCard("01130"); whirl.Zone = Zone.Play; whirl.EngagedWith = g.Active;
                g.PutMinion(whirl);                       // 휠윈드 — 체력 6, Elite 아님
                var laborDeck = g.W106LaborDeck(g.Active);
                Card labor = laborDeck.First(c => c.Def.Code == "59002");
                laborDeck.Remove(labor); laborDeck.Insert(0, labor);
                ui.Prompts.Clear();
                ui.Chooser = p =>
                {
                    int i = p.Options.FindIndex(o => ReferenceEquals(o.Tag, whirl));
                    return i >= 0 ? i : 0;
                };
                g.W106RevealLabor(g.Active);
                Check(g.Minions.Contains(elite) && g.Minions.Contains(whirl) &&
                      g.HasTrait(elite, "Elite") && g.HasTrait(whirl, "Elite") &&
                      g.Minions.Count(m => g.HasTrait(m, "Elite")) == 2 &&
                      whirl.Attachments.Contains(labor),
                    "근사4 히드라를 처치하라 — 기존 Elite 있어도 부여해 Elite 2명 공존(현행 고정)",
                    "elites=" + g.Minions.Count(m => g.HasTrait(m, "Elite")));
                // 결정(2026-12-25): 이름 다른 인쇄 Elite도 진입해 공존한다.
                Card late = g.NewCard("01129"); late.Zone = Zone.Play; late.EngagedWith = g.Active;
                ui.Chooser = p => 0;
                g.PutMinion(late);                        // 라디오액티브 맨 — 인쇄 Elite
                Check(g.Minions.Contains(late),
                    "근사4 이름 다른 인쇄 Elite 진입·공존(결정)");
            }
            ui.Chooser = p => 0;
        }
    }
}
