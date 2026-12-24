using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// 전수조사 구간14 재검수 구멍 묶음 A 킵 수정(2026-12-24) 회귀 테스트.
    /// 1) 부스트 아이콘 세기 전 경로 보정 + 문장/혼돈 통제 순서 선택·카드별 추적
    /// 2) 롱샷·베놈 동료·엘렉트라 ★ 판정(HasStarBoostIcon)
    /// 3) 조우 덱 버리기 시작 시 빈 덱(DiscardTopEncounterCards/DiscardEncounterUntil)
    /// 4) 헥스 볼트 강인함 최대 시 선택지 비활성
    /// </summary>
    public static partial class Program
    {
        private static void S14VTop(Game g, params string[] codes)
        {
            for (int i = codes.Length - 1; i >= 0; i--)
            {
                Card c = g.NewCard(codes[i]);
                c.Zone = Zone.EncounterDeck;
                g.EncounterDeck.Insert(0, c);
            }
        }

        private static Card S14VScheme(Game g, string code, int threat)
        {
            Card s = g.NewCard(code);
            s.Zone = Zone.Play; s.Threat = threat;
            g.SideSchemes.Add(s);
            return s;
        }

        private static Card S14VMinion(Game g, string code, int hp)
        {
            Card m = g.NewCard(code);
            m.Zone = Zone.Play; m.MaxHp = hp; m.Damage = 0; m.EngagedWith = g.Active;
            g.Minions.Add(m);
            return m;
        }

        /// <summary>스칼렛 위치 + 문장 셋업에서 분자 붕괴(15005)를 해결한다.</summary>
        private static int S14VMolecular(StubUi ui, Func<ChoicePrompt, int> chooser,
            out Card crest, params string[] topCodes)
        {
            Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "scarlet-witch");
            g.Form = Form.Hero; g.Minions.Clear(); g.Play.Clear();
            crest = g.NewCard("15009"); crest.Zone = Zone.Play; g.Play.Add(crest);
            S14VTop(g, topCodes);
            Card ev = GiveCard(g, "15005");
            ui.Chooser = p =>
            {
                int i = chooser(p);
                if (i != int.MinValue) return i;
                int v = p.Options.FindIndex(o => o.Tag == g.Villain);
                return v >= 0 ? v : (p.Cancelable ? -1 : 0);
            };
            int before = g.Villain.Damage;
            g.PlayCardFree(ev);
            return g.Villain.Damage - before;
        }

        private static void CoreAuditSection14AVerify20261224(StubUi ui)
        {
            Section("전수조사 구간14 재검수 묶음A 킵 (2026-12-24)");
            ui.MultiChooser = null; ui.PayOverride = null;

            // 1a) 순서 선택 — 혼돈 통제 먼저(인쇄 0 → 대체 3), 그 뒤 문장 -1 → 아이콘 2, 피해 7
            {
                int dmg = S14VMolecular(ui, p =>
                {
                    if (p.Title.Contains("순서")) return 1;          // 혼돈 통제 먼저
                    if (p.Title == "혼돈 통제") return 0;
                    if (p.Title.Contains("교체할")) return 0;
                    if (p.Title == "스칼렛 위치의 문장") return 1;   // 1 줄인다
                    if (p.Title.Contains("대상 카드")) return 0;     // 대체된 카드
                    return int.MinValue;
                }, out Card crest, "01121", "01123", "01118");      // 버릴 0,0 / 대체 3
                Check(dmg == 7 && crest.Exhausted,
                    "순서 선택: 혼돈 통제 먼저 뒤 문장 -1 → 아이콘 2, 피해 5+2=7",
                    "damage=" + dmg);
            }

            // 1b) 순서 선택 — 문장 먼저 -1은 인쇄 0 카드에서 잘리고, 혼돈 통제 대체 3이 그대로 → 피해 8
            {
                int dmg = S14VMolecular(ui, p =>
                {
                    if (p.Title.Contains("순서")) return 0;          // 문장 먼저
                    if (p.Title == "스칼렛 위치의 문장") return 1;
                    if (p.Title.Contains("대상 카드")) return 0;
                    if (p.Title == "혼돈 통제") return 0;
                    if (p.Title.Contains("교체할")) return 0;
                    return int.MinValue;
                }, out Card crest, "01121", "01123", "01118");
                Check(dmg == 8 && crest.Exhausted,
                    "순서 선택: 문장 -1 먼저는 0에 잘리고 대체 3 유지 → 피해 5+3=8",
                    "damage=" + dmg);
            }

            // 1c) 카드별 추적 — 문장 -1을 인쇄 0 카드에 쓰면 다른 카드(인쇄 2)는 줄지 않는다
            {
                int dmg = S14VMolecular(ui, p =>
                {
                    if (p.Title.Contains("순서")) return 0;
                    if (p.Title == "스칼렛 위치의 문장") return 1;
                    if (p.Title.Contains("대상 카드")) return 0;     // 인쇄 0 카드
                    if (p.Title == "혼돈 통제") return -1;
                    return int.MinValue;
                }, out Card crest, "01121", "01100");               // 버릴 0,2
                Check(dmg == 7,
                    "카드별 추적: 인쇄 0 카드의 문장 -1이 합계에서 다른 카드를 깎지 않음 → 피해 5+2=7",
                    "damage=" + dmg);
            }

            // 1d) 혼돈 통제 — 조우 덱이 비어도 버린 더미가 있으면 재섞은 뒤 대체 카드를 버린다
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "scarlet-witch");
                g.Form = Form.Hero; g.Minions.Clear();
                g.EncounterDeck.Clear(); g.EncounterDiscard.Clear();
                Card repl = g.NewCard("01118");   // 부스트 3
                repl.Zone = Zone.EncounterDiscard; g.EncounterDiscard.Add(repl);
                Card counted = g.NewCard("01121");   // 인쇄 0
                ui.Chooser = p => p.Title == "혼돈 통제" ? 0 : (p.Cancelable ? -1 : 0);
                int accelBefore = g.MainAccel;
                int icons = g.CountBoostIcons(0, new List<Card> { counted });
                Check(icons == 3 && g.MainAccel > accelBefore,
                    "혼돈 통제: 덱이 비면 재섞기+가속 뒤 대체 카드(3)를 버려 센다",
                    "icons=" + icons + " accel=" + g.MainAccel);
            }

            // 1e) 혼돈 통제 — 덱·버린 더미가 모두 비면 제시하지 않는다
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "scarlet-witch");
                g.Form = Form.Hero; g.Minions.Clear();
                g.EncounterDeck.Clear(); g.EncounterDiscard.Clear();
                Card counted = g.NewCard("01101");   // 인쇄 1
                bool chaosOffered = false;
                ui.Chooser = p =>
                {
                    if (p.Title.Contains("혼돈 통제")) chaosOffered = true;
                    return p.Cancelable ? -1 : 0;
                };
                int icons = g.CountBoostIcons(1, new List<Card> { counted });
                Check(icons == 1 && !chaosOffered,
                    "혼돈 통제: 대체할 카드가 없으면 제시하지 않음",
                    "icons=" + icons + " offered=" + chaosOffered);
            }

            // 1f) DiscardTopBoostIcons — 2장 합계에 다음 진화 +1씩
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
                g.Form = Form.Hero; g.Minions.Clear();
                S14VScheme(g, "15024", 2);
                S14VTop(g, "01101", "01110");   // 부스트 1,1
                ui.Chooser = p => p.Cancelable ? -1 : 0;
                int icons = g.DiscardTopBoostIcons(2, "검사");
                Check(icons == 4,
                    "DiscardTopBoostIcons: 버린 2장 1+1에 다음 진화 +1씩 → 4",
                    "icons=" + icons);
            }

            // 1g) 태스크마스터 강제 반응 — 다음 진화 보정
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
                g.Form = Form.Hero; g.Minions.Clear();
                g.Villain = g.NewCard("04093");
                S14VScheme(g, "15024", 2);
                S14VTop(g, "01101");   // 부스트 1
                ui.Chooser = p => 0;
                int before = g.Identity.Damage;
                g.Wave2OnFormChanged();
                Check(g.Identity.Damage == before + 2,
                    "태스크마스터: 부스트 1에 다음 진화 +1 → 피해 2",
                    "damage=" + (g.Identity.Damage - before));
            }

            // 1h) 위험에 맞서기(16159) — 다음 진화 보정
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
                g.Form = Form.Hero; g.Minions.Clear();
                S14VScheme(g, "15024", 2);
                S14VTop(g, "01101");   // 부스트 1
                Card ev = GiveCard(g, "16159");
                ui.Chooser = p =>
                {
                    int v = p.Options.FindIndex(o => o.Tag == g.Villain);
                    return v >= 0 ? v : (p.Cancelable ? -1 : 0);
                };
                int before = g.Identity.Damage;
                g.PlayCardFree(ev);
                Check(g.Identity.Damage == before + 2,
                    "위험에 맞서기: 부스트 1에 다음 진화 +1 → 자해 2",
                    "damage=" + (g.Identity.Damage - before));
            }

            // 1i) 몰린 직원들(04071) — 다음 진화 보정 (시작 위협 3 + 아이콘 2)
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
                g.Form = Form.Hero; g.Minions.Clear();
                S14VScheme(g, "15024", 2);
                S14VTop(g, "01101");   // 부스트 1
                ui.Chooser = p => p.Cancelable ? -1 : 0;
                Card scheme = g.NewCard("04071");
                g.ResolveEncounter(scheme);
                Check(g.SideSchemes.Contains(scheme) && scheme.Threat == 5,
                    "몰린 직원들: 시작 위협 3 + (부스트 1+다음 진화 1) = 위협 5",
                    "threat=" + scheme.Threat);
            }

            // 1j) 부스트 영역 아이콘 — ★(데이터 누락 카드) + 다음 진화
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
                g.Form = Form.Hero; g.Minions.Clear();
                S14VScheme(g, "15024", 2);
                ui.Chooser = p => p.Cancelable ? -1 : 0;
                Card c = g.NewCard("49030");   // 인쇄 0, 원문 [star] Boost
                int icons = g.CountBoostAreaIcons(c);
                Check(icons == 2,
                    "영역 아이콘: 인쇄 0 + ★ 1 + 다음 진화 1 = 2",
                    "icons=" + icons);
            }

            // 2a) 롱샷(35033) — boostText 없는 ★ 카드도 격파
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
                g.Form = Form.Hero; g.Minions.Clear();
                Card ally = g.NewCard("35033");
                ally.Zone = Zone.Play; ally.MaxHp = 3; g.Play.Add(ally);
                Card target = S14VMinion(g, "01101", 5);
                S14VTop(g, "49030");
                ui.Chooser = p => 0;
                g.W64AfterLongshot(ally, target);
                Check(!g.Minions.Contains(target),
                    "롱샷: 원문 [star] Boost 카드(49030)면 하수인 격파");
            }

            // 2b) 베놈 동료(27190) — ★ + 다음 진화까지 센다
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
                g.Form = Form.Hero; g.Minions.Clear();
                Card venom = g.NewCard("27190");
                venom.Zone = Zone.Play; venom.MaxHp = 5; g.Play.Add(venom);
                S14VScheme(g, "15024", 2);
                Card revealed = g.NewCard("49030");   // 인쇄 0 + ★
                ui.Chooser = p =>
                {
                    if (p.Title == "베놈") return 0;
                    int v = p.Options.FindIndex(o => o.Tag == g.Villain);
                    return v >= 0 ? v : (p.Cancelable ? -1 : 0);
                };
                int before = g.Villain.Damage;
                g.SmOfferVenomAllyResponse(revealed);
                Check(g.Villain.Damage == before + 2 && venom.Damage == 1,
                    "베놈 동료: 영역 아이콘 ★1+다음 진화1=2 피해, 자신 피해 1",
                    "villainDamage=" + (g.Villain.Damage - before) + " venomDamage=" + venom.Damage);
            }

            // 2c) 엘렉트라(63001a) — boostText 없는 ★ 부스트도 살인 본능 제시
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "elektra");
                g.Form = Form.Hero; g.Minions.Clear();
                S14VTop(g, "49030");   // 인쇄 0 + ★
                bool asked = false;
                ui.Chooser = p =>
                {
                    if (p.Title == "살인 본능") { asked = true; return 0; }
                    return p.Cancelable ? -1 : 0;
                };
                int bonus = g.W116FlipVillainousBoosts(g.Active, g.Identity, "공격");
                Check(asked && bonus == 1,
                    "엘렉트라: 원문 [star] Boost면 살인 본능 취소로 [boost] +1",
                    "asked=" + asked + " bonus=" + bonus);
            }

            // 3a) DiscardTopEncounterCards — 시작 시 비면 재섞은 덱에서 N장 버린다
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
                g.EncounterDeck.Clear(); g.EncounterDiscard.Clear();
                foreach (string code in new[] { "01121", "01123", "01127" })
                {
                    Card c = g.NewCard(code);
                    c.Zone = Zone.EncounterDiscard; g.EncounterDiscard.Add(c);
                }
                ui.Chooser = p => p.Cancelable ? -1 : 0;
                int accelBefore = g.MainAccel;
                var discarded = g.DiscardTopEncounterCards(2, "검사");
                Check(discarded.Count == 2 && g.EncounterDeck.Count == 1 && g.MainAccel == accelBefore + 1,
                    "DiscardTop: 시작 시 비면 재섞기+가속 뒤 2장 버림",
                    "discarded=" + discarded.Count + " deck=" + g.EncounterDeck.Count + " accel=" + g.MainAccel);
            }

            // 3b) DiscardTopEncounterCards — 버리는 도중 비면 멈춘다
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
                g.EncounterDeck.Clear(); g.EncounterDiscard.Clear();
                Card top = g.NewCard("01121");
                top.Zone = Zone.EncounterDeck; g.EncounterDeck.Add(top);
                foreach (string code in new[] { "01123", "01127", "01101" })
                {
                    Card c = g.NewCard(code);
                    c.Zone = Zone.EncounterDiscard; g.EncounterDiscard.Add(c);
                }
                ui.Chooser = p => p.Cancelable ? -1 : 0;
                var discarded = g.DiscardTopEncounterCards(3, "검사");
                Check(discarded.Count == 1 && g.EncounterDeck.Count == 4,
                    "DiscardTop: 도중 비면 1장만 버리고 멈춘 뒤 재섞기",
                    "discarded=" + discarded.Count + " deck=" + g.EncounterDeck.Count);
            }

            // 3c) DiscardEncounterUntil — 시작 시 비면 재섞기+가속만 하고 탐색 종료
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
                g.EncounterDeck.Clear(); g.EncounterDiscard.Clear();
                foreach (string code in new[] { "01101", "01121", "01123" })   // 하수인 포함
                {
                    Card c = g.NewCard(code);
                    c.Zone = Zone.EncounterDiscard; g.EncounterDiscard.Add(c);
                }
                ui.Chooser = p => p.Cancelable ? -1 : 0;
                int accelBefore = g.MainAccel;
                Card found = g.DiscardEncounterUntil(c => c.Def.Kind == CardType.Minion, "검사");
                Check(found == null && g.EncounterDeck.Count == 3 && g.MainAccel == accelBefore + 1,
                    "DiscardUntil: 시작 시 비면 재섞기+가속만, 새 덱에서 탐색하지 않음",
                    "found=" + (found != null) + " deck=" + g.EncounterDeck.Count + " accel=" + g.MainAccel);
            }

            // 3d) DiscardEncounterUntil — 덱이 있으면 기존대로 찾는다
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
                g.EncounterDeck.Clear(); g.EncounterDiscard.Clear();
                S14VTop(g, "01123", "01101", "01121");   // 배반 → 하수인
                ui.Chooser = p => p.Cancelable ? -1 : 0;
                Card found = g.DiscardEncounterUntil(c => c.Def.Kind == CardType.Minion, "검사");
                Check(found != null && found.Def.Code == "01101" && g.EncounterDiscard.Count == 1,
                    "DiscardUntil: 덱이 있으면 조건 카드까지 버리고 찾음",
                    "found=" + (found != null ? found.Def.Code : "null") + " discard=" + g.EncounterDiscard.Count);
            }

            // 4) 헥스 볼트(15004) — 강인함 최대인 캐릭터에게는 강인함 선택지 비활성
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "scarlet-witch");
                g.Form = Form.Hero; g.Minions.Clear();
                g.Identity.Status |= Status.Tough;
                g.Identity.ToughCards = 1;
                S14VTop(g, "01118", "01118", "01118");   // 각 부스트 3 → 상태 카드
                Card ev = GiveCard(g, "15004");
                bool toughDisabledSeen = false;
                ui.Chooser = p =>
                {
                    if (p.Title == "헥스 볼트 — 상태 카드" && p.Options.Any(o => o.Label == "강인함"))
                    {
                        var opt = p.Options.First(o => o.Label == "강인함");
                        if (!opt.Enabled) toughDisabledSeen = true;
                        return 0;   // 기절
                    }
                    if (p.Title.Contains("혼돈 통제")) return -1;
                    int i = p.Options.FindIndex(o => o.Tag == g.Identity);
                    return i >= 0 ? i : (p.Cancelable ? -1 : 0);
                };
                g.PlayCardFree(ev);
                Check(toughDisabledSeen && g.Identity.ToughCards == 1,
                    "헥스 볼트: 강인함 최대면 강인함 선택지 비활성(조용한 무효 방지)",
                    "disabledSeen=" + toughDisabledSeen + " toughCards=" + g.Identity.ToughCards);
            }
        }
    }
}
