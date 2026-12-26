using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// 정리 3단계 항목12(2026-12-25) — 근사14 하늘 높이(53005) + 근사12 사이오닉 환영(41028).
    /// (a) 하늘 높이: 초기 부스트 첫 장에만 제시·교환하던 것을, 주어진 부스트 카드마다
    ///     제시하고 교환 대상을 그 카드로 특정한다. ★추가 부스트·베티 교체·운도 실력·
    ///     하푼 지연 공개 목록·베놈 아이덴티티 부스트 이동까지 같은 제시를 탄다.
    /// (b) 사이오닉 환영: 대상 변경 시 일반 피해로 끝나던 것을 공격 흐름 안에서
    ///     아군 대상으로 교체해 보복·공격한 뒤 반응·공격 기록이 정상으로 돈다.
    /// </summary>
    public static partial class Program
    {
        private static Card I12GiveHand(Game g, PlayerState p, string code)
        {
            Card c = g.NewCard(code);
            c.Zone = Zone.Hand;
            c.Owner = p;
            p.Hand.Add(c);
            return c;
        }

        private static Card I12PutPlay(Game g, PlayerState p, string code)
        {
            Card c = g.NewCard(code);
            c.Zone = Zone.Play;
            c.Owner = p;
            p.Play.Add(c);
            return c;
        }

        private static Card I12Attach(Game g, Card host, string code)
        {
            Card a = g.NewCard(code);
            a.Zone = Zone.Play;
            a.Host = host;
            host.Attachments.Add(a);
            return a;
        }

        // 조우 덱 맨 위에 지정 순서대로 카드를 쌓는다(첫 인자가 맨 위).
        private static List<Card> I12StackEncounter(Game g, params string[] codes)
        {
            var cards = codes.Select(c => g.NewCard(c)).ToList();
            for (int i = cards.Count - 1; i >= 0; i--) g.EncounterDeck.Insert(0, cards[i]);
            return cards;
        }

        // 플레이어 덱 맨 위에 지정 순서대로 카드를 쌓는다(첫 인자가 맨 위).
        private static void I12StackDeck(Game g, params string[] codes)
        {
            for (int i = codes.Length - 1; i >= 0; i--)
            {
                Card c = g.NewCard(codes[i]);
                c.Zone = Zone.Deck;
                g.Deck.Insert(0, c);
            }
        }

        private static Game I12Falcon(StubUi ui, int seed)
        {
            Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "falcon", seed);
            g.Form = Form.Hero;
            g.Hand.Clear();
            g.Minions.Clear();
            return g;
        }

        private static void CleanupStage3Item12_20261225(StubUi ui)
        {
            Section("정리 3단계 항목12 — 하늘 높이 추가 부스트 · 사이오닉 환영 공격 흐름 (2026-12-25)");
            ui.MultiChooser = null; ui.PayOverride = null; ui.OptionalDiscardChooser = null;

            // ── (a1) 하푼 지연 공개: 나중 추가 부스트에 제시, 지연 목록 안에서 교환
            {
                Game g = I12Falcon(ui, 61201);
                Card sky = I12GiveHand(g, g.Active, "53005");
                // 초기 부스트(아이콘1) · 추가 부스트(아이콘3) · 조우 덱 맨 위(아이콘0)
                var stacked = I12StackEncounter(g, "01110", "01193", "01123");
                ui.Prompts.Clear();
                int skyPrompts = 0;
                ui.Chooser = p =>
                {
                    // 근사 구조 개선 — 초기 부스트도 주어진 직후 제시되므로 첫 제시는 거절하고
                    // 하푼 추가 부스트 제시에서 사용한다.
                    if (p.Title == "하늘 높이") return ++skyPrompts == 1 ? Decline(p) : 0;
                    if (p.Title.Contains("교환")) return 0;
                    return Decline(p);
                };
                g.DeferAttackBoost(g.Villain, 1,
                    () => g.DrawBoostCards(1, "항목12 테스트", BoostKind.Attack, 2, g.Villain));
                bool given = g.GiveAdditionalPendingBoost(g.Villain);
                Check(given && ui.Prompts.Count(p => p.Title == "하늘 높이") == 2 &&
                      g.Active.Discard.Contains(sky),
                    "항목12 하늘 높이 — 지연 공개 중 추가 부스트(하푼)에 제시·사용");
                Check(g.EncounterDeck.Count > 0 && g.EncounterDeck[0] == stacked[1],
                    "항목12 하늘 높이 — 추가 부스트 카드가 조우 덱 맨 위와 교환됨",
                    g.EncounterDeck.Count > 0 ? g.EncounterDeck[0].Def.Code : "empty");
                int icons = g.RevealPendingAttackBoostAmount(g.Villain, 2);
                Check(icons == 1,
                    "항목12 하늘 높이 — 공개 아이콘은 초기1+교환된 추가0=1",
                    icons.ToString());
                Check(g.BoostCards.Contains(stacked[2]) && !g.BoostCards.Contains(stacked[1]),
                    "항목12 하늘 높이 — 공개 목록에 교환된 카드가 들어감");
            }

            // ── (a2) ★추가 부스트: 초기 거절 뒤 추가 부스트에 다시 제시
            {
                Game g = I12Falcon(ui, 61202);
                Card sky = I12GiveHand(g, g.Active, "53005");
                // 초기 서펜트 병사(★추가 부스트, 아이콘0) · 추가(아이콘3) · 덱 맨 위(아이콘0)
                var stacked = I12StackEncounter(g, "53032", "01193", "01123");
                int skyOffers = 0;
                ui.Prompts.Clear();
                ui.Chooser = p =>
                {
                    if (p.Title == "하늘 높이") return ++skyOffers == 1 ? 1 : 0;   // 초기 거절, 추가 사용
                    if (p.Title.Contains("교환")) return 0;
                    return Decline(p);
                };
                int icons = g.DrawBoostCards(1, "항목12 테스트", BoostKind.Attack, 2, g.Villain);
                Check(skyOffers == 2 && g.Active.Discard.Contains(sky),
                    "항목12 하늘 높이 — ★추가 부스트에도 제시(초기 거절 뒤 재제시)",
                    skyOffers.ToString());
                Check(icons == 0 && g.BoostCards.Contains(stacked[2]) &&
                      g.EncounterDeck[0] == stacked[1],
                    "항목12 하늘 높이 — ★추가 부스트 교환으로 아이콘 3→0",
                    icons.ToString());
            }

            // ── (a3) 초기 부스트 여러 장: 교환 대상은 첫 장이 아니라 제시된 그 카드
            {
                Game g = I12Falcon(ui, 61203);
                I12GiveHand(g, g.Active, "53005");
                var stacked = I12StackEncounter(g, "01110", "01193", "01123");   // 아이콘 1·3, 덱 위 0
                int skyOffers = 0;
                ui.Prompts.Clear();
                ui.Chooser = p =>
                {
                    if (p.Title == "하늘 높이") return ++skyOffers == 1 ? 1 : 0;
                    if (p.Title.Contains("교환")) return 0;
                    return Decline(p);
                };
                int icons = g.DrawBoostCards(2, "항목12 테스트", BoostKind.Attack, 2, g.Villain);
                Check(skyOffers == 2 && icons == 1 &&
                      g.BoostCards.Contains(stacked[0]) && g.BoostCards.Contains(stacked[2]) &&
                      g.EncounterDeck[0] == stacked[1],
                    "항목12 하늘 높이 — 두 번째 부스트만 교환(첫 장 유지, 아이콘 1+0)",
                    icons.ToString());
            }

            // ── (a4) 암약 부스트에는 제시하지 않는다
            {
                Game g = I12Falcon(ui, 61204);
                Card sky = I12GiveHand(g, g.Active, "53005");
                I12StackEncounter(g, "01193", "01123");
                ui.Prompts.Clear();
                ui.Chooser = p => Decline(p);
                g.DrawBoostCards(1, "항목12 테스트", BoostKind.Scheme, 1, g.Villain);
                Check(!ui.Prompts.Any(p => p.Title == "하늘 높이") && g.Active.Hand.Contains(sky),
                    "항목12 하늘 높이 — 암약 부스트에는 제시 없음");
            }

            // ── (a5) 운도 실력(40047)으로 더 받은 부스트에도 제시
            {
                Game g = I12Falcon(ui, 61210);
                Card sky = I12GiveHand(g, g.Active, "53005");
                I12PutPlay(g, g.Active, "40047");
                // 초기(아이콘2, 취소 대상) · 더 받은 부스트(아이콘3) · 덱 맨 위(아이콘0)
                var stacked = I12StackEncounter(g, "01102", "01193", "01123");
                int skyOffers = 0;
                ui.Prompts.Clear();
                ui.Chooser = p =>
                {
                    if (p.Title == "하늘 높이") return ++skyOffers == 1 ? 1 : 0;
                    if (p.Title.Contains("교환")) return 0;
                    if (p.Title == "운도 실력") return 0;
                    return Decline(p);
                };
                int icons = g.DrawBoostCards(1, "항목12 테스트", BoostKind.Attack, 2, g.Villain);
                Check(skyOffers == 2 && g.Active.Discard.Contains(sky) && icons == 0 &&
                      g.BoostCards.Contains(stacked[2]) && g.EncounterDeck[0] == stacked[1],
                    "항목12 하늘 높이 — 운도 실력 추가 부스트 교환(취소2+교환0)",
                    skyOffers + "/" + icons);
            }

            // ── (b1) 환영: 아군 동료 대상으로 교체, 보복·공격 기록·반환 피해
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 61205);
                g.Form = Form.Hero; g.Hand.Clear(); g.Minions.Clear();
                Card ill = I12Attach(g, g.Identity, "41028");
                Card ally = I12PutPlay(g, g.Active, "04014");   // U.S. 에이전트 보복 1
                I12StackDeck(g, "01015");   // 정신 자원 — 육체 선언과 불일치
                g.W72NoteHeroBasic(false);   // 저지 기록 — 공격 기록이 붙으면 둘 다 한 것으로
                int villainBefore = g.Villain.Damage;
                ui.Prompts.Clear();
                ui.Chooser = p =>
                {
                    if (p.Title == "사이오닉 환영") return 0;   // 육체 선언
                    if (p.Title.Contains("공격 대상이 될 아군"))
                        return p.Options.FindIndex(o => o.Tag == ally);
                    return Decline(p);
                };
                int dealt = g.StrikeAndRetaliate(g.Identity, g.Villain, 3, "기본 공격", false);
                Check(dealt == 3 && ally.Damage == 3 && g.Villain.Damage == villainBefore,
                    "항목12 환영 — 공격 피해가 아군 동료에게, 빌런 무피해",
                    dealt + "/" + ally.Damage + "/" + g.Villain.Damage);
                Check(g.Identity.Damage == 1,
                    "항목12 환영 — 대상 동료의 보복 1이 공격자에게 적용",
                    g.Identity.Damage.ToString());
                Check(g.LastStrikeRedirectedTo == ally && g.W72HeroAttackedAndThwarted,
                    "항목12 환영 — 교체 대상 기록·공격 기록이 남음");
                Check(!g.Identity.Attachments.Contains(ill),
                    "항목12 환영 — 사용한 환영은 버려짐");
            }

            // ── (b2) 환영: 자원 일치면 대상 유지, 환영도 남음
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 61206);
                g.Form = Form.Hero; g.Hand.Clear(); g.Minions.Clear();
                Card ill = I12Attach(g, g.Identity, "41028");
                I12StackDeck(g, "01013");   // 육체 자원 — 선언과 일치
                int villainBefore = g.Villain.Damage;
                ui.Chooser = p => p.Title == "사이오닉 환영" ? 0 : Decline(p);
                int dealt = g.StrikeAndRetaliate(g.Identity, g.Villain, 3, "기본 공격", false);
                Check(dealt == 3 && g.Villain.Damage == villainBefore + 3 &&
                      g.Identity.Attachments.Contains(ill) && g.LastStrikeRedirectedTo == null,
                    "항목12 환영 — 자원 일치 시 원래 대상 공격·환영 유지",
                    dealt + "/" + g.Villain.Damage);
            }

            // ── (b3) 환영 사본 2장: 첫 사본 일치, 둘째 사본 불일치로 교체
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 61207);
                g.Form = Form.Hero; g.Hand.Clear(); g.Minions.Clear();
                Card ill1 = I12Attach(g, g.Identity, "41028");
                Card ill2 = I12Attach(g, g.Identity, "41028");
                Card ally = I12PutPlay(g, g.Active, "04014");
                I12StackDeck(g, "01013", "01015");   // 육체(일치) → 정신(불일치)
                ui.Chooser = p =>
                {
                    if (p.Title == "사이오닉 환영") return 0;
                    if (p.Title.Contains("공격 대상이 될 아군"))
                        return p.Options.FindIndex(o => o.Tag == ally);
                    return Decline(p);
                };
                int dealt = g.StrikeAndRetaliate(g.Identity, g.Villain, 2, "기본 공격", false);
                Check(dealt == 2 && ally.Damage == 2 && g.Identity.Damage == 1 &&
                      g.Identity.Attachments.Contains(ill1) &&
                      !g.Identity.Attachments.Contains(ill2),
                    "항목12 환영 — 사본마다 해결, 교체한 사본만 버려짐",
                    dealt + "/" + ally.Damage + "/" + g.Identity.Damage);
            }

            // ── (b4) 환영: 자기 아이덴티티 대상이면 히어로 보복까지 적용
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 61208);
                g.Form = Form.Hero; g.Hand.Clear(); g.Minions.Clear();
                I12Attach(g, g.Identity, "41028");
                I12PutPlay(g, g.Active, "03009");   // 보복 1 부여(히어로 보복 계산 포함)
                I12StackDeck(g, "01015");
                ui.Chooser = p =>
                {
                    if (p.Title == "사이오닉 환영") return 0;
                    if (p.Title.Contains("공격 대상이 될 아군"))
                        return p.Options.FindIndex(o => o.Tag == g.Identity);
                    return Decline(p);
                };
                int dealt = g.StrikeAndRetaliate(g.Identity, g.Villain, 3, "기본 공격", false);
                Check(dealt == 3 && g.Identity.Damage == 4 && g.Villain.Damage == 0,
                    "항목12 환영 — 아이덴티티 대상 피해3+히어로 보복1",
                    dealt + "/" + g.Identity.Damage + "/" + g.Villain.Damage);
            }

            // ── (b5) 기본 공격 전체 흐름: 공격한 뒤 반응(DWI)까지 이어짐
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "drax", 61209);
                g.Form = Form.Hero; g.Hand.Clear(); g.Minions.Clear();
                I12Attach(g, g.Identity, "41028");
                I12PutPlay(g, g.Active, "19010");   // DWI 시트 숙련 — 기본 공격 뒤 드로우
                Card ally = I12PutPlay(g, g.Active, "04014");
                I12StackDeck(g, "01015");
                int handBefore = g.Hand.Count;
                ui.Prompts.Clear();
                ui.Chooser = p =>
                {
                    if (p.Title == "사이오닉 환영") return 0;
                    if (p.Title.Contains("공격 대상이 될 아군"))
                        return p.Options.FindIndex(o => o.Tag == ally);
                    if (p.Title.Contains("DWI")) return 0;
                    return Decline(p);
                };
                g.HeroAttackTarget(g.Villain);
                Check(ally.Damage > 0 && g.Villain.Damage == 0 && g.Identity.Damage == 1,
                    "항목12 환영(기본 공격) — 아군 피해·보복 적용",
                    ally.Damage + "/" + g.Villain.Damage + "/" + g.Identity.Damage);
                Check(ui.Prompts.Any(p => p.Title.Contains("DWI")) && g.Hand.Count == handBefore + 1,
                    "항목12 환영(기본 공격) — 공격한 뒤 반응 제시·드로우",
                    g.Hand.Count.ToString());
            }
        }
    }
}
