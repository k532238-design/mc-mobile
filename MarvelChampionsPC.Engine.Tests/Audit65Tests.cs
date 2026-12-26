using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// 전수조사 구간65(62032~64033) 검수·수정 (2026-12-26).
    /// 보고서 전제를 믿지 않고 textEn·RRG v1.8·현재 코드에 대조한 결과만 고정한다.
    /// </summary>
    public static partial class Program
    {
        private static Card PutPlay65(Game g, PlayerState p, string code)
        {
            Card c = g.NewCard(code);
            c.Zone = Zone.Play;
            c.Owner = p;
            c.MaxHp = c.Def.Hp;
            p.Play.Add(c);
            return c;
        }

        private static Card Minion65(Game g, string code)
        {
            Card m = g.NewCard(code);
            m.Zone = Zone.Play;
            m.MaxHp = m.Def.Hp;
            m.EngagedWith = g.Active;
            g.Minions.Add(m);
            return m;
        }

        private static Game Setup65(StubUi ui, string hero)
        {
            ui.Chooser = p => 0;
            ui.MultiChooser = null;
            ui.PayOverride = null;
            Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", hero, 65);
            ui.Chooser = p => 0;
            g.Form = Form.Hero;
            g.RecalcIdentity();
            g.Hand.Clear();
            g.Minions.Clear();
            return g;
        }

        // 방어 창에서 지정한 태그(none/hero 등)를 고르고, 나머지는 첫 선택지.
        private static Func<ChoicePrompt, int> DefenseChooser65(string tag)
        {
            return p =>
            {
                for (int i = 0; i < p.Options.Count; i++)
                    if (p.Options[i].Tag as string == tag) return i;
                return 0;
            };
        }

        // 적 대상 선택에서 지정한 카드를 고르고, 나머지는 첫 선택지.
        private static Func<ChoicePrompt, int> TargetChooser65(Card target)
        {
            return p =>
            {
                for (int i = 0; i < p.Options.Count; i++)
                    if (p.Options[i].Tag is Card c && c == target) return i;
                return 0;
            };
        }

        private static void Audit65(StubUi ui)
        {
            Section("전수조사 구간65 E1~E6·P1~P6·A1~A7 (2026-12-26)");

            // E1 — 닌자 일격(63003) ★부스트: 기본 방어 중 +3이 이번 방어에 적용되고
            // 다음 방어로 새지 않는다. 라이노 공격 2, 엘렉트라 방어 1+3=4 → 피해 0.
            {
                Game g = Setup65(ui, "elektra");
                g.EncounterDeck.Clear();
                // 맨 위부터: 빌런 부스트(63003), 악당 부스트 뒤집기용 무해 카드,
                // 두 번째 공격용 부스트·뒤집기용 무해 카드.
                foreach (string code in new[] { "63003", "01186", "01186", "01186" })
                {
                    Card c = g.NewCard(code);
                    c.Zone = Zone.EncounterDeck;
                    g.EncounterDeck.Add(c);
                }
                ui.Chooser = DefenseChooser65("hero");
                g.VillainAttacks("테스트");
                Check(g.Identity.Damage == 0,
                    "E1 닌자 일격 +3이 이번 기본 방어에 적용(피해 0)",
                    g.Identity.Damage.ToString());
                g.Identity.Exhausted = false;
                g.VillainAttacks("테스트");
                Check(g.Identity.Damage == 1,
                    "E1 다음 방어에는 +3이 새지 않음(공격2-방어1=피해1)",
                    g.Identity.Damage.ToString());
            }

            // E1 부수 — 비기본 방어(공중제비)에서는 닌자 혜택이 아니라 뒷면 부스트로 간다.
            {
                Game g = Setup65(ui, "elektra");
                Card backflip = g.NewCard("01003");
                backflip.Zone = Zone.Hand;
                backflip.Owner = g.Active;
                g.Hand.Add(backflip);
                g.EncounterDeck.Clear();
                foreach (string code in new[] { "63002", "01186" })
                {
                    Card c = g.NewCard(code);
                    c.Zone = Zone.EncounterDeck;
                    g.EncounterDeck.Add(c);
                }
                int handBefore = g.Hand.Count;
                ui.Chooser = DefenseChooser65("backflip");
                g.VillainAttacks("테스트");
                Check(g.Hand.Count == handBefore - 1,
                    "E1 공중제비 방어에서는 표창 드로우 없음(뒷면 부스트행)",
                    g.Hand.Count.ToString());
                Check(g.Identity.FacedownBoosts.Any(c => c.Def.Code == "63002"),
                    "E1 표창이 엘렉트라에게 뒷면 부스트로 감");
            }

            // E2 — 흐름을 느껴라(64010)·계속 덤벼라(64011): 기가 있으면 발동 가능.
            {
                Game g = Setup65(ui, "iron-fist");
                g.Identity.Counters = 3;
                g.Threat = 5;
                Card flow = PutPlay65(g, g.Active, "64010");
                Check(string.IsNullOrEmpty(g.AbilityBlockReason(flow)),
                    "E2 64010 차단 사유 없음", g.AbilityBlockReason(flow) ?? "");
                ui.Chooser = p => 0;
                g.ActivateCard(flow);
                Check(g.Threat == 4 && g.Identity.Counters == 2,
                    "E2 64010 기 1 제거·위협 1 제거",
                    g.Threat + "/" + g.Identity.Counters);
                Card keep = PutPlay65(g, g.Active, "64011");
                g.Identity.Exhausted = true;
                Check(string.IsNullOrEmpty(g.AbilityBlockReason(keep)),
                    "E2 64011 차단 사유 없음", g.AbilityBlockReason(keep) ?? "");
                g.ActivateCard(keep);
                Check(!g.Identity.Exhausted && g.Identity.Counters == 0,
                    "E2 64011 기 2 제거·준비",
                    g.Identity.Exhausted + "/" + g.Identity.Counters);
            }

            // E3 — 톤파(64020) 2장을 한 공격에 모두 사용(방어+1, 보복1).
            {
                Game g = Setup65(ui, "iron-fist");
                Card t1 = PutPlay65(g, g.Active, "64020");
                Card t2 = PutPlay65(g, g.Active, "64020");
                int prompts = 0;
                ui.Chooser = p =>
                {
                    if (p.Title == "톤파") { prompts++; return prompts == 1 ? 0 : 1; }
                    for (int i = 0; i < p.Options.Count; i++)
                        if (p.Options[i].Tag as string == "hero") return i;
                    return 0;
                };
                g.VillainAttacks("테스트");   // 라이노 공격 2, 아이언 피스트 방어 2+1
                Check(prompts == 2 && t1.Exhausted && t2.Exhausted,
                    "E3 톤파 2장 모두 제시·소진", prompts.ToString());
                Check(g.Identity.Damage == 0 && g.Villain.Damage == 1,
                    "E3 방어+1로 피해 0, 보복 1로 빌런 피해 1",
                    g.Identity.Damage + "/" + g.Villain.Damage);
            }

            // P1 — 톤파는 무방비 공격에서도 보복을 노려 쓸 수 있다.
            {
                Game g = Setup65(ui, "iron-fist");
                Card tonfa = PutPlay65(g, g.Active, "64020");
                ui.Chooser = p =>
                {
                    if (p.Title == "톤파") return 1;   // 보복 1
                    for (int i = 0; i < p.Options.Count; i++)
                        if (p.Options[i].Tag as string == "none") return i;
                    return 0;
                };
                g.VillainAttacks("테스트");
                Check(tonfa.Exhausted && g.Villain.Damage == 1,
                    "P1 무방비 공격에서 톤파 보복 1",
                    tonfa.Exhausted + "/" + g.Villain.Damage);
                Check(g.Identity.Damage > 0, "P1 무방비 피해는 그대로 받음",
                    g.Identity.Damage.ToString());
            }

            // E4 — 정권 지르기(64023) 공격 이벤트가 은신 숙련(63014)을 발동시킨다.
            {
                Game g = Setup65(ui, "elektra");
                Card stealth = PutPlay65(g, g.Active, "63014");
                Card minion = Minion65(g, "01103");   // HP 3
                ui.Chooser = TargetChooser65(minion);   // 은신 숙련 +3, 대상은 하수인
                g.W117AttackPings(2, "정권 지르기, 역정권 지르기", "64023");
                Check(!g.Play.Contains(stealth) && g.Deck.Count > 0 &&
                      g.Deck[0].Def.Code == "63014",
                    "E4 은신 숙련 발동·덱 맨 위로");
                Check(!g.Minions.Contains(minion),
                    "E4 첫 타격 1+3으로 하수인 격파");
            }

            // E4 — 전투의 흐름(63020): 64023 첫 타격으로 정확히 격파하면 반응 제시.
            {
                Game g = Setup65(ui, "elektra");
                Card flow = PutPlay65(g, g.Active, "63020");
                Card minion = Minion65(g, "01103");
                minion.Damage = minion.MaxHp - 1;   // 남은 체력 1
                int handBefore = g.Hand.Count;
                ui.Chooser = TargetChooser65(minion);   // 전투의 흐름 수락
                g.W117AttackPings(2, "정권 지르기, 역정권 지르기", "64023");
                Check(!g.Play.Contains(flow) && g.Hand.Count == handBefore + 3,
                    "E4 전투의 흐름 버리고 3장 드로우",
                    g.Hand.Count.ToString());
            }

            // A3 — 다중 타격 보복은 공격 전체에 적마다 한 번.
            {
                Game g = Setup65(ui, "iron-fist");
                Card minion = Minion65(g, "01103");
                // 보복 1 장착물 대신 빌런(보복 없음) 대신 하수인에 보복 부여:
                // RetaliateOf가 읽는 장착물 보복을 쓴다(01119 보복 1 장착).
                Card ret = g.NewCard("01119");
                ret.Zone = Zone.Play;
                ret.Host = minion;
                minion.Attachments.Add(ret);
                ui.Chooser = TargetChooser65(minion);
                // 두 타격 모두 같은 하수인(HP3, 피해 2로 생존)
                g.W117AttackPings(2, "정권 지르기, 역정권 지르기", "64023");
                Check(g.Identity.Damage == 1,
                    "A3 같은 적 두 타격에도 보복은 한 번",
                    g.Identity.Damage.ToString());
            }

            // E5 — 스승(64032): 플레이어 부가 음모 정확히 격파에도 결과 피해 -2.
            {
                Game g = Setup65(ui, "iron-fist");
                PutPlay65(g, g.Active, "64032");
                Card ally = PutPlay65(g, g.Active, "64014");   // 린 리 [[무술가]]
                Card pss = g.NewCard("63034");
                pss.Zone = Zone.Play;
                pss.Threat = 1;
                // 훅은 저지 해결 뒤라 격파된 음모는 이미 SideSchemes를 떠났다.
                g.W117AfterAllyBasicThwart(ally, pss, 1, 1);
                int reduction = g.W117AllyConseqReduction(ally, "저지");
                Check(reduction == 2,
                    "E5 플레이어 부가 음모 정확 격파 시 스승 -2",
                    reduction.ToString());
            }

            // E6 — 명상 사용 표시(엔진 헬퍼, PC·모바일 공용).
            {
                Game g = Setup65(ui, "iron-fist");
                g.Form = Form.AlterEgo;
                g.RecalcIdentity();
                Check(!g.W117MeditationUsed(g.Active), "E6 명상 사용 전 표시 꺼짐");
                Card technique = g.NewCard("64010");
                technique.Zone = Zone.Discard;
                technique.Owner = g.Active;
                g.Active.Discard.Add(technique);
                ui.Chooser = p => 0;
                g.AlterEgoSpecial();
                Check(g.W117MeditationUsed(g.Active), "E6 명상 사용 후 표시 켜짐");
                Check(g.Play.Any(c => c.Def != null &&
                                      (c.Def.Traits ?? "").Contains("Technique")),
                    "E6 명상으로 테크닉을 플레이 영역에 놓음",
                    string.Join(",", g.Play.Select(c => c.Def.Code)));
            }

            // P3 — 파워 맨과 아이언 피스트(64024) 강인함 후보에 적 캐릭터 포함.
            {
                Game g = Setup65(ui, "iron-fist");
                PutPlay65(g, g.Active, "64022");   // 루크 케이지 동료(팀업 성립)
                Card card = g.NewCard("64024");
                card.Owner = g.Active;
                bool villainOffered = false;
                ui.Chooser = p =>
                {
                    foreach (var o in p.Options)
                        if (o.Tag is Card c && c == g.Villain) villainOffered = true;
                    // 강인함 대상은 빌런을 고른다(후보에 있는지만 확인)
                    for (int i = 0; i < p.Options.Count; i++)
                        if (p.Options[i].Tag is Card cc && cc == g.Villain) return i;
                    return 0;
                };
                g.W117ResolveEvent(card);
                Check(villainOffered && g.Villain.Tough,
                    "P3 강인함 후보에 빌런 포함");
            }

            // P4 — 강철 뱀(64029) +3이 이번 공격 표시 공격력에 반영되고 끝나면 거둔다.
            {
                Game g = Setup65(ui, "iron-fist");
                Card davos = Minion65(g, "64027");
                Card crane = g.NewCard("64028");
                crane.Zone = Zone.Play;
                crane.Host = davos;
                davos.Attachments.Add(crane);
                Card scheme = g.NewCard("64029");
                scheme.Zone = Zone.Play;
                scheme.Threat = 4;
                g.SideSchemes.Add(scheme);
                Check(g.MinionAtk(davos) == 2, "P4 공격 전 표시 공격력 2",
                    g.MinionAtk(davos).ToString());
                int atkDuring = -1;
                ui.Chooser = p =>
                {
                    atkDuring = g.MinionAtk(davos);
                    for (int i = 0; i < p.Options.Count; i++)
                        if (p.Options[i].Tag as string == "none") return i;
                    return 0;
                };
                g.MinionAttack(davos);
                Check(atkDuring == 5, "P4 공격 중 표시 공격력 2+3=5",
                    atkDuring.ToString());
                Check(g.MinionAtk(davos) == 2, "P4 공격 뒤 표시 공격력 복귀",
                    g.MinionAtk(davos).ToString());
            }

            // P5 — 인당 위협 분모(엔진 값): 2인에서 63030=6·63034=4·64029=8.
            {
                ui.Chooser = p => 0;
                var setup = new GameSetup("rhino", Difficulty.Normal, "bomb_scare", "elektra")
                {
                    PlayerCount = 2,
                    HeroKey2 = "iron-fist"
                };
                Game g = new Game(ui, 65);
                g.NewGame(setup);
                ui.Chooser = p => 0;
                Check(g.SideSchemeBaseThreat(g.NewCard("63030")) == 6 &&
                      g.SideSchemeBaseThreat(g.NewCard("63034")) == 4 &&
                      g.SideSchemeBaseThreat(g.NewCard("64029")) == 8,
                    "P5 2인 인당 시작 위협 총량 6/4/8");
            }

            // P6 — 핸드의 세뇌(63028): 의무 소유자 히어로 형태·플레이어 단계 끝 강제.
            {
                Game g = Setup65(ui, "elektra");
                Card obligation = PutPlay65(g, g.Active, "63028");
                Card ally = PutPlay65(g, g.Active, "63038");   // 문드래곤 동료(HP 5)
                ui.Chooser = p => -1;   // 취소하려 해도 강제라 대상이 정해진다
                g.W116EndOfPlayerPhase();
                Check(ally.Damage == 3,
                    "P6 강제 반응이라 취소 불가·동료 피해 3",
                    ally.Damage + " form=" + g.Active.Form + " ended=" + g.GameEnded + " play=" + string.Join(",", g.Active.Play.Select(c => c.Def.Code)) + " lines=" + string.Join(" | ", ui.Lines.Skip(Math.Max(0, ui.Lines.Count - 5))));
                g.Form = Form.AlterEgo;
                g.RecalcIdentity();
                ally.Damage = 0;
                g.W116EndOfPlayerPhase();
                Check(ally.Damage == 0, "P6 일상 형태에서는 발동 안 함");
            }

            // A2 — 콤보 공격(63017) 분배: 한 적에게 전부 줄 수 있어 중복 선택 금지는 손실 없음.
            {
                Game g = Setup65(ui, "elektra");
                Card minion = Minion65(g, "01103");   // HP3, 무술가 총 3
                ui.Chooser = TargetChooser65(minion);
                Card card = g.NewCard("63017");
                card.Owner = g.Active;
                g.W116ResolveEvent(card);
                Check(!g.Minions.Contains(minion),
                    "A2 콤보 공격 3점을 한 적에게 전부 배정해 격파");
            }

            // A4/A5 — 심호흡(64002): 자기 자신이 아이언 피스트 카드라 덱을 다 뒤져도
            // 결국 손에 들어오고, 린 리(64014, 기본 동료)는 아이언 피스트 카드가 아니다.
            {
                Game g = Setup65(ui, "iron-fist");
                g.Deck.Clear();
                g.Active.Discard.Clear();
                Card lin = g.NewCard("64014");
                lin.Zone = Zone.Deck;
                lin.Owner = g.Active;
                g.Deck.Add(lin);
                Card breath = g.NewCard("64002");
                breath.Zone = Zone.Discard;
                breath.Owner = g.Active;
                g.Active.Discard.Add(breath);
                ui.Chooser = p => 0;
                g.W117ResolveEvent(breath);
                Check(g.Hand.Contains(breath),
                    "A4 심호흡 자신이 아이언 피스트 카드라 손에 들어옴");
                Check(!g.Hand.Contains(lin), "A5 린 리는 아이언 피스트 카드 아님");
            }

            // A6 — 천둥 도장(64025): 공격 이벤트 1장만 있어도 고르지 않을 수 있다.
            {
                Game g = Setup65(ui, "iron-fist");
                g.Form = Form.AlterEgo;
                g.RecalcIdentity();
                Card dojo = PutPlay65(g, g.Active, "64025");
                Card attack = g.NewCard("64023");
                attack.Zone = Zone.Discard;
                attack.Owner = g.Active;
                g.Active.Discard.Add(attack);
                ui.Chooser = p => -1;   // 섞을 카드 선택 취소
                g.W117Activate(dojo);
                Check(g.Active.Discard.Contains(attack),
                    "A6 최대 2장이라 1장도 안 섞을 수 있음");
            }

            // A7 — 부활 제단(63010): 의무가 버린 더미에 있으면 덱을 뒤지지 않는다.
            {
                Game g = Setup65(ui, "elektra");
                PutPlay65(g, g.Active, "63010");
                Card obligation = g.NewCard("63028");
                obligation.Zone = Zone.Discard;
                obligation.Owner = g.Active;
                g.Active.Discard.Add(obligation);
                var deckBefore = g.Deck.ToList();
                ui.Chooser = p => 0;
                bool used = g.W116TryResurrectionAltar();
                Check(used && g.Play.Contains(obligation),
                    "A7 의무를 찾아 공개");
                Check(g.Deck.SequenceEqual(deckBefore),
                    "A7 버린 더미에서 찾으면 플레이어 덱 순서 유지");
            }
        }
    }
}
