using System;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// 전수조사 구간 14 덩어리 B 확정 오류 8~14 킵 수정(2026-12-24) 회귀 테스트.
    /// 8) 15007 덱 맨 아래 순서 9) 16039 본문 무효 비행 10) 16033 대납 인양
    /// 11) 15025·16027 취소된 활성화 12) 16042 초과 피해
    /// 13) 15008 2인 마법 방패 14) 15015 기절 전세 역전 + 번역·데이터 표.
    /// </summary>
    public static partial class Program
    {
        private static Card S14BPlay(Game g, string code)
        {
            Card c = g.NewCard(code);
            c.Zone = Zone.Play;
            g.Play.Add(c);
            return c;
        }

        private static Card S14BMinion(Game g, string code, int hp)
        {
            Card m = g.NewCard(code);
            m.Zone = Zone.Play; m.MaxHp = hp; m.Damage = 0; m.EngagedWith = g.Active;
            g.Minions.Add(m);
            return m;
        }

        private static void CoreAuditSection14BConfirmedKeep20261224(StubUi ui)
        {
            Section("전수조사 구간14 덩어리B 확정 오류 8~14 킵 (2026-12-24)");
            ui.MultiChooser = null; ui.PayOverride = null;

            // 8) 15007 아가사 — 먼저 고른 카드가 더 아래(덱 맨 끝)로 간다
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "scarlet-witch");
                g.Form = Form.AlterEgo;
                Card agatha = S14BPlay(g, "15007");
                Card topA = g.NewCard("01088"); topA.Zone = Zone.Deck;
                Card topB = g.NewCard("01089"); topB.Zone = Zone.Deck;
                Card topC = g.NewCard("01090"); topC.Zone = Zone.Deck;
                g.Deck.Insert(0, topC); g.Deck.Insert(0, topB); g.Deck.Insert(0, topA);
                ui.Chooser = p =>
                {
                    // 첫 창: topA를 손으로. 둘째 창(맨 아래 순서): topC를 먼저 고른다.
                    int i = p.Options.FindIndex(o => o.Tag == topA);
                    if (i >= 0 && p.Message.Contains("손으로")) return i;
                    i = p.Options.FindIndex(o => o.Tag == topC);
                    if (i >= 0) return i;
                    return p.Cancelable ? -1 : 0;
                };
                g.ActivateCard(agatha);
                Check(g.Hand.Contains(topA), "15007: 고른 카드가 손으로");
                Check(g.Deck.Count >= 2 && g.Deck[g.Deck.Count - 1] == topC &&
                      g.Deck[g.Deck.Count - 2] == topB,
                    "15007: 먼저 고른 카드가 덱 맨 아래(안내와 일치)",
                    "tail=" + string.Join(",", g.Deck.Skip(Math.Max(0, g.Deck.Count - 2)).Select(c => c.Def.Code)));
            }

            // 9) 16039 추진 부츠 — 기술 절도(12026)로 본문 무효면 비행 특성도 없음
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "rocket");
                g.Form = Form.Hero;
                g.Play.Clear();
                S14BPlay(g, "16039");
                Check(g.Aerial, "16039: 히어로 형태에서 비행 특성");
                Card theft = g.NewCard("12026");
                theft.Zone = Zone.Play; theft.Threat = 2;
                g.SideSchemes.Add(theft);
                Check(!g.Aerial, "16039: 본문 무효(기술 절도)면 비행 특성 없음");
                Check(g.HeroThw == g.Active.HeroDef.Thw, "16039: 본문 무효면 저지 +1도 없음",
                    g.HeroThw + " vs " + g.Active.HeroDef.Thw);
            }

            // 10) 16033 인양 — 2인 대납으로 소비하면 소비한 플레이어 기준으로 발동
            {
                Game g = NewDuo(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", "rocket");
                PlayerState p1 = g.Players[0], p2 = g.Players[1];
                p1.Form = Form.Hero; p2.Form = Form.Hero;
                ClearHand(g, p1); ClearHand(g, p2);
                Card salvage = g.NewCard("16033");
                salvage.Zone = Zone.Hand; salvage.Owner = p2;
                p2.Hand.Add(salvage);
                Card tech2 = g.NewCard("16034");   // P2 버린 더미의 [[기술]] 업그레이드
                tech2.Zone = Zone.Discard; p2.Discard.Add(tech2);
                Card tech1 = g.NewCard("16035");   // P1 버린 더미 미끼 — 건드리면 안 됨
                tech1.Zone = Zone.Discard; p1.Discard.Add(tech1);
                Card playMe = g.NewCard("01006");  // 메이 숙부 비용 1
                playMe.Zone = Zone.Hand; playMe.Owner = p1;
                p1.Hand.Add(playMe);
                ui.Chooser = p =>
                {
                    if (p.Title.Contains("인양"))
                    {
                        int ti = p.Options.FindIndex(o => o.Tag == tech2);
                        return ti >= 0 ? ti : 0;
                    }
                    if (p.Mode == ChoiceMode.Interrupt && p.Cancelable) return -1;
                    for (int i = 0; i < p.Options.Count; i++) if (p.Options[i].Enabled) return i;
                    return 0;
                };
                using (g.As(p1)) g.PlayCard(playMe);
                Check(p2.Discard.Contains(salvage), "16033: 대납한 인양은 소비한 플레이어 버린 더미로");
                Check(p2.Deck.Count > 0 && p2.Deck[0] == tech2,
                    "16033: 대납 소비 시 소비한 플레이어의 기술 업그레이드가 그 덱 맨 위로");
                Check(p1.Discard.Contains(tech1), "16033: 다른 플레이어 버린 더미는 건드리지 않음");
            }

            // 11a) 16027 퍼낙스 — 기절로 취소된 활성화에서는 간접 피해 없음
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "groot");
                g.Form = Form.Hero; g.Minions.Clear(); g.SideSchemes.Clear();
                Card furnax = S14BMinion(g, "16027", 5);
                furnax.Status |= Status.Stunned;
                ui.Chooser = p => p.IndexOfTag("none") >= 0 ? p.IndexOfTag("none") : (p.Cancelable ? -1 : 0);
                int dmg = g.Identity.Damage;
                g.MinionActivation(furnax);
                Check(!furnax.Stunned && g.Identity.Damage == dmg &&
                      !g.Log.Any(l => l.Contains("퍼낙스: 활성화한 뒤")),
                    "16027: 기절로 취소된 활성화에서는 강제 반응 없음",
                    "dmg " + dmg + "→" + g.Identity.Damage);
            }

            // 11b) 15025 루미너스 — 기절로 취소된 활성화에서는 조우 덱을 버리지 않음
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "scarlet-witch");
                g.Form = Form.Hero; g.Minions.Clear(); g.SideSchemes.Clear();
                Card luminous = S14BMinion(g, "15025", 4);
                luminous.Status |= Status.Stunned;
                ui.Chooser = p => p.IndexOfTag("none") >= 0 ? p.IndexOfTag("none") : (p.Cancelable ? -1 : 0);
                int encDeck = g.EncounterDeck.Count, encDiscard = g.EncounterDiscard.Count;
                g.MinionActivation(luminous);
                Check(!luminous.Stunned && g.EncounterDeck.Count == encDeck &&
                      g.EncounterDiscard.Count == encDiscard &&
                      !g.Log.Any(l => l.Contains("루미너스: 조우 덱")),
                    "15025: 기절로 취소된 활성화에서는 강제 반응 없음",
                    $"enc {encDeck}→{g.EncounterDeck.Count}, discard {encDiscard}→{g.EncounterDiscard.Count}");
            }

            // 12a) 16042 난전 속으로 — 강인함이 막으면 초과 피해 0, 위협 그대로
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "rocket");
                g.Form = Form.Hero; g.Minions.Clear(); g.Threat = 5;
                Card m = S14BMinion(g, "01121", 2);
                m.Status |= Status.Tough;
                Card ev = GiveCard(g, "16042");
                ui.Chooser = p =>
                {
                    int i = p.Options.FindIndex(o => o.Tag == m);
                    if (i >= 0) return i;
                    return p.Cancelable ? -1 : 0;
                };
                g.PlayCardFree(ev);
                Check(g.Minions.Contains(m) && g.Threat == 5,
                    "16042: 강인함 방지 시 위협 제거 없음", "threat=" + g.Threat);
            }

            // 12b) 16042 — 정상 초과 피해 4만큼 위협 제거
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "rocket");
                g.Form = Form.Hero; g.Minions.Clear(); g.Threat = 5;
                Card m = S14BMinion(g, "01121", 2);
                Card ev = GiveCard(g, "16042");
                ui.Chooser = p =>
                {
                    int i = p.Options.FindIndex(o => o.Tag == m);
                    if (i >= 0) return i;
                    return p.Cancelable ? -1 : 0;
                };
                g.PlayCardFree(ev);
                Check(!g.Minions.Contains(m) && g.Threat == 1,
                    "16042: 초과 피해 4만큼 메인 위협 제거(5→1)", "threat=" + g.Threat);
            }

            // 12c) 16042 + 후속타(16045) — 초과 피해 +1이 반영돼 위협 5 제거
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "rocket");
                g.Form = Form.Hero; g.Minions.Clear(); g.Threat = 10;
                S14BPlay(g, "16045");
                Card m = S14BMinion(g, "01121", 2);
                Card ev = GiveCard(g, "16042");
                ui.Chooser = p =>
                {
                    if (p.Title == "후속타") return 0;   // 구간14 덩어리D — 선택 난입 확인 창 수락
                    int i = p.Options.FindIndex(o => o.Tag == m);
                    if (i >= 0) return i;
                    return p.Cancelable ? -1 : 0;
                };
                g.PlayCardFree(ev);
                Check(!g.Minions.Contains(m) && g.Threat == 5,
                    "16042+16045: 후속타 초과 +1 반영해 위협 5 제거(10→5)", "threat=" + g.Threat);
            }

            // 13) 15008 마법 방패 — 다른 플레이어 동료 피해에 다른 플레이어 방패 제시
            {
                Game g = NewDuo(ui);
                PlayerState p1 = g.Players[0], p2 = g.Players[1];
                p1.Form = Form.Hero; p2.Form = Form.Hero;
                Card ally2 = PutPlayFor(g, p2, "01002");
                Card shield2 = PutPlayFor(g, p2, "15008");
                ui.Chooser = p => p.Title.Contains("마법 방패") ? 0 : (p.Cancelable ? -1 : 0);
                int left;
                using (g.As(p1)) left = g.V192PreventDamage(4, ally2, "테스트");
                Check(left == 1 && p2.Discard.Contains(shield2) && !p2.Play.Contains(shield2),
                    "15008: 다른 플레이어 동료 피해에 그 플레이어 방패 제시·소유자 버린 더미로",
                    "left=" + left);

                // 내 동료 피해에 다른 플레이어 방패도 제시된다
                Card ally1 = PutPlayFor(g, p1, "01068");   // 비전 동료
                Card shield2b = PutPlayFor(g, p2, "15008");
                using (g.As(p1)) left = g.V192PreventDamage(3, ally1, "테스트");
                Check(left == 0 && p2.Discard.Contains(shield2b),
                    "15008: 내 동료 피해에 다른 플레이어 방패 제시", "left=" + left);

                // 방패 소유자가 일상 형태면 제시하지 않는다(Hero Interrupt)
                p2.Form = Form.AlterEgo;
                Card shield2c = PutPlayFor(g, p2, "15008");
                using (g.As(p1)) left = g.V192PreventDamage(3, ally1, "테스트");
                Check(left == 3 && p2.Play.Contains(shield2c),
                    "15008: 소유자 일상 형태면 제시 없음", "left=" + left);
            }

            // 14a) 15015 전세 역전 — 기절 상태면 기절만 제거, 피해 없음
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "scarlet-witch");
                g.Form = Form.Hero; g.Minions.Clear(); g.Threat = 0;
                g.Identity.Status |= Status.Stunned;
                Card ev = GiveCard(g, "15015");
                ui.Chooser = p =>
                {
                    if (p.Title.Contains("전세 역전")) return 0;
                    int i = p.Options.FindIndex(o => o.Tag == g.Villain);
                    return i >= 0 ? i : (p.Cancelable ? -1 : 0);
                };
                int vdmg = g.Villain.Damage;
                g.V193OfferTotalDomination(g.MainScheme);
                Check(!g.Identity.Stunned && g.Villain.Damage == vdmg && !g.Hand.Contains(ev),
                    "15015: 기절 상태면 비용 지불·기절만 제거·피해 없음",
                    "villainDmg " + vdmg + "→" + g.Villain.Damage);
            }

            // 14b) 15015 — 기절 아니면 정상 피해 3
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "scarlet-witch");
                g.Form = Form.Hero; g.Minions.Clear(); g.Threat = 0;
                Card ev = GiveCard(g, "15015");
                ui.Chooser = p =>
                {
                    if (p.Title.Contains("전세 역전")) return 0;
                    int i = p.Options.FindIndex(o => o.Tag == g.Villain);
                    return i >= 0 ? i : (p.Cancelable ? -1 : 0);
                };
                int vdmg = g.Villain.Damage;
                g.V193OfferTotalDomination(g.MainScheme);
                Check(g.Villain.Damage == vdmg + 3 && !g.Hand.Contains(ev),
                    "15015: 기절 아니면 적에게 피해 3", "villainDmg " + vdmg + "→" + g.Villain.Damage);
            }

            // 번역·데이터 표 — 15026·16027·15023·16044
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "scarlet-witch");
                Check(!g.NewCard("15026").Def.TextEn.Contains("\n. "),
                    "15026: textEn 줄머리 마침표 없음");
                string t16027 = g.NewCard("16027").Def.Text;
                Check(!t16027.Contains("<i></i>") && !t16027.Contains("네메시스 하수인.)"),
                    "16027: 한글 빈 태그 제거(네메시스 표기 생략 관행)");
                string t15023 = g.NewCard("15023").Def.Text;
                Check(t15023.Contains("하나를 선택합니다:") && t15023.Contains("\n• "),
                    "15023: 한글 선택지 구조 복원");
                Check(g.NewCard("16044").Def.Text.Contains("(이 공격의 초과 피해는 빌런에게 줍니다.)"),
                    "16044: 한글 압살 괄호 설명 있음");
            }

            ui.Chooser = p => p.Cancelable ? -1 : 0;
        }
    }
}
