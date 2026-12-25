using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using MarvelChampionsPC.Engine;
using MarvelChampionsPC.Mobile.Bridge;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// 전수조사 구간53 묶음1 — E1·P1·P2·P3·P5·A4·A5·A7 (2026-12-25).
    /// 윈터 솔저 팩(54) 중 해당 항목만. PC 버튼 자체는 PC 컴파일로 확인하고,
    /// 여기서는 버튼 Used·모바일 사용 표시가 공유하는 엔진 판정을 검증한다.
    /// </summary>
    public static partial class Program
    {
        private static Card S53PutPlay(Game g, string code, PlayerState owner = null)
        {
            Card c = g.NewCard(code);
            c.Zone = Zone.Play;
            c.Owner = owner ?? g.Active;
            if (c.Def.Hp > 0) c.MaxHp = c.Def.Hp;
            (owner ?? g.Active).Play.Add(c);
            return c;
        }

        private static Card S53Attach(Game g, Card host, string code)
        {
            Card a = g.NewCard(code);
            a.Zone = Zone.Play;
            a.Owner = g.Active;
            a.Host = host;
            host.Attachments.Add(a);
            return a;
        }

        private static Card S53Hand(Game g, string code)
        {
            Card c = g.NewCard(code);
            c.Zone = Zone.Hand;
            g.Hand.Add(c);
            return c;
        }

        private static void CoreAuditSection53A20261225(StubUi ui)
        {
            Section("전수조사 구간53 묶음1 E1·P1·P2·P3·P5·A4·A5·A7 (2026-12-25)");
            ui.MultiChooser = null; ui.PayOverride = null;
            ui.Chooser = p => p.Cancelable ? -1 : 0;

            // E1/A5 — 버키 반스(54001b) 사이버네틱 강화: 팔이 덱에 있으면 사용 가능
            // 표시, 플레이 영역에 들어간 뒤에는 사용 완료 표시(모바일·PC 공용 판정).
            // 이미 있으면 행동이 자원 지불 전에 막히는 현행(A5)도 함께 고정한다.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "winter-soldier", 53);
                g.Form = Form.AlterEgo; g.RecalcIdentity();
                g.Hand.Clear(); g.Deck.Clear(); g.Discard.Clear();
                Card res = S53Hand(g, "54024");                 // 에너지 자원
                Card arm = g.NewCard("54002"); arm.Zone = Zone.Deck; g.Deck.Add(arm);
                ui.Chooser = p => p.Cancelable ? -1 : 0;

                Check(!g.W98BuckyActionUnavailable(g.Active),
                    "E1 팔이 덱에 있으면 사이버네틱 강화 사용 가능 판정");
                JsonObject snap0 = BoardSnapshot.Build(g, 0, false);
                Check(snap0["heroPowerName"]?.GetValue<string>() == "사이버네틱 강화" &&
                      !(snap0["powerUsed"] != null && snap0["powerUsed"].GetValue<bool>()),
                    "E1 모바일 버튼 이름·사용 전 활성 표시",
                    snap0["heroPowerName"]?.GetValue<string>());

                g.AlterEgoSpecial();
                Check(g.Play.Contains(arm) && !g.Hand.Contains(res),
                    "E1 자원 1 소비해 덱에서 사이버네틱 팔을 플레이 영역에 놓음");
                Check(g.W98BuckyActionUnavailable(g.Active),
                    "E1 팔이 플레이 영역에 있으면 사용 완료 판정");
                JsonObject snap1 = BoardSnapshot.Build(g, 0, false);
                Check(snap1["powerUsed"] != null && snap1["powerUsed"].GetValue<bool>(),
                    "E1 모바일 사용 완료 표시 켜짐");

                // A5 — 이미 플레이 영역에 있으면 결제 창 없이 막힌다(자원 낭비 없음).
                Card res2 = S53Hand(g, "54024");
                int paysBefore = ui.Pays.Count;
                g.AlterEgoSpecial();
                Check(g.Hand.Contains(res2) && ui.Pays.Count == paysBefore,
                    "A5 팔이 이미 있으면 자원 지불 전에 차단(현행 유지)");

                // 본문 무효 — 아이덴티티 본문이 무효면 행동도, 표시도 막힌다.
                Game g2 = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "winter-soldier", 53);
                g2.Form = Form.AlterEgo; g2.RecalcIdentity();
                g2.Hand.Clear(); g2.Deck.Clear(); g2.Discard.Clear();
                Card res3 = S53Hand(g2, "54024");
                Card arm2 = g2.NewCard("54002"); arm2.Zone = Zone.Discard; g2.Discard.Add(arm2);
                S53Attach(g2, g2.Identity, "40092");            // 억제 목걸이 — 아이덴티티 본문 무효
                Check(g2.IsTextBlanked(g2.Identity) && g2.W98BuckyActionUnavailable(g2.Active),
                    "E1 본문 무효면 사이버네틱 강화 사용 불가 판정");
                g2.AlterEgoSpecial();
                Check(g2.Discard.Contains(arm2) && g2.Hand.Contains(res3),
                    "E1 본문 무효면 팔을 가져오지 않고 자원도 쓰지 않음");
            }

            // P1 — 사이버네틱 팔(54002) "That event deals 1 additional damage."는
            // 이벤트 총 1점이다. 하나씩(54015) 첫 피해 2+1로 격파해도 후속 피해는
            // 2 그대로여야 한다(커져라!식 인스턴스마다 증가가 아님).
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "winter-soldier", 53);
                g.Form = Form.Hero; g.RecalcIdentity();
                g.Hand.Clear(); g.Discard.Clear();
                g.Threat = 0;
                Card arm = S53PutPlay(g, "54002");
                Card minion = g.NewCard("54031");               // 하이드라 용병 HP 3
                g.PutMinion(minion, false);
                Card ev = S53Hand(g, "54015");                  // 하나씩 비용 1
                ui.PayOverride = r =>
                {
                    var res = new PaymentResult();
                    ResourceOption opt = r.Options.FirstOrDefault(o => o.Source == "w98arm");
                    if (opt != null) res.Used.Add(opt);
                    else res.Cancelled = true;
                    return res;
                };
                int pick = 0;
                ui.Chooser = p =>
                {
                    Card want = pick++ == 0 ? minion : g.Villain;
                    int i = p.Options.FindIndex(o => ReferenceEquals(o.Tag, want));
                    return i >= 0 ? i : (p.Cancelable ? -1 : 0);
                };
                g.PlayCard(ev);
                ui.PayOverride = null;
                Check(arm.Exhausted && !g.Minions.Contains(minion),
                    "P1 팔로 지불한 하나씩 첫 피해 2+1=3으로 하수인 격파");
                Check(g.Villain.Damage == 2,
                    "P1 후속 피해에는 +1이 붙지 않음(빌런 피해 2)",
                    g.Villain.Damage.ToString());

                // 본문 무효 — 기술 절도(12026)가 있으면 팔 자원 자체가 제시되지 않는다.
                Game g2 = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "winter-soldier", 53);
                g2.Form = Form.Hero; g2.RecalcIdentity();
                S53PutPlay(g2, "54002");
                Card theft = g2.NewCard("12026"); theft.Zone = Zone.Play; g2.SideSchemes.Add(theft);
                Card punch = g2.NewCard("54005");
                Check(g2.IsTextBlanked(g2.Play.First(c => c.Def.Code == "54002")) &&
                      !g2.BuildPaymentOptions(punch).Any(o => o.Source == "w98arm"),
                    "P1 본문 무효인 사이버네틱 팔은 자원으로 제시되지 않음");
            }

            // P2 — 팔 방어(54004) (attack/defense): 기절해도 피격 방어로서 제시되지만,
            // RRG Labeled Ability대로 비용을 낸 뒤 능력 전체가 취소되고 기절이 제거된다.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "winter-soldier", 53);
                g.Form = Form.Hero; g.RecalcIdentity();
                g.Hand.Clear(); g.Discard.Clear();
                Card ab = S53Hand(g, "54004");
                Card pay = S53Hand(g, "54024");
                g.Identity.Status |= Status.Stunned;
                g.Identity.StunCards = 1;
                int[] box = { 3 };
                ReactionOffer offer = g.W98AttackInterruptOffers(box, g.Villain)[0];
                Check(offer.Available(),
                    "P2 기절 상태에서도 팔 방어가 제시됨");
                bool used = offer.Use();
                Check(used && !g.Identity.Stunned && g.Identity.StunCards == 0,
                    "P2 기절 중 사용 시 기절 상태 카드 제거");
                Check(g.Villain.Damage == 0 && box[0] == 3,
                    "P2 능력 전체 취소 — 적 피해 0·공격 피해 방지 없음",
                    "villain=" + g.Villain.Damage + " box=" + box[0]);
                Check(g.Discard.Contains(ab) && g.Discard.Contains(pay),
                    "P2 취소돼도 비용은 지불됨(팔 방어·자원 버림)");

                // 대조 — 기절이 아니면 정상 해결된다.
                Game g2 = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "winter-soldier", 53);
                g2.Form = Form.Hero; g2.RecalcIdentity();
                g2.Hand.Clear(); g2.Discard.Clear();
                S53Hand(g2, "54004");
                S53Hand(g2, "54024");
                int[] box2 = { 3 };
                ReactionOffer offer2 = g2.W98AttackInterruptOffers(box2, g2.Villain)[0];
                Check(offer2.Available() && offer2.Use() && g2.Villain.Damage == 3,
                    "P2 기절이 아니면 팔 방어 피해 3 정상 해결",
                    g2.Villain.Damage.ToString());
            }

            // P3 — 슈퍼 솔저스(54022) 강인함: 이름 일치 캐릭터 전부(동명 동료+
            // 아이덴티티 둘 다). 일상 면은 타이틀이 달라 제외(RRG Identity).
            {
                var g = new Game(ui, 53);
                g.NewGame(new GameSetup("rhino", Difficulty.Normal, "bomb_scare", "winter-soldier")
                    { PlayerCount = 2, HeroKey2 = "captain-america" });
                foreach (PlayerState p in g.Players) { p.Form = Form.Hero; p.Hand.Clear(); }
                g.ActiveIndex = 0; g.RecalcIdentity();
                Card capAlly = S53PutPlay(g, "54012");          // 캡틴 아메리카 동료
                Card wsAlly = S53PutPlay(g, "53035");           // 윈터 솔저 동료
                foreach (Card c in new[] { g.Players[0].Identity, g.Players[1].Identity, capAlly, wsAlly })
                { c.Status &= ~Status.Tough; c.ToughCards = 0; }
                ui.Chooser = p =>
                {
                    int i = p.Options.FindIndex(o => ReferenceEquals(o.Tag, g.Villain));
                    return i >= 0 ? i : (p.Cancelable ? -1 : 0);
                };
                g.W98SuperSoldiers();
                Check(g.Players[0].Identity.Tough && wsAlly.Tough,
                    "P3 윈터 솔저 아이덴티티와 동명 동료 둘 다 강인함");
                Check(g.Players[1].Identity.Tough && capAlly.Tough,
                    "P3 캡틴 아메리카 아이덴티티와 동명 동료 둘 다 강인함");
                Check(g.Villain.Damage == 6, "P3 슈퍼 솔저스 피해 6 정상",
                    g.Villain.Damage.ToString());

                // 일상 면(스티브 로저스)은 타이틀이 달라 강인함을 받지 않는다.
                g.Players[1].Play.Remove(capAlly);
                g.Players[1].Form = Form.AlterEgo;
                foreach (Card c in new[] { g.Players[0].Identity, g.Players[1].Identity, wsAlly })
                { c.Status &= ~Status.Tough; c.ToughCards = 0; }
                g.W98SuperSoldiers();
                Check(!g.Players[1].Identity.Tough && g.Players[0].Identity.Tough && wsAlly.Tough,
                    "P3 일상 면 스티브 로저스는 제외, 윈터 솔저 둘은 강인함");
            }

            // P5 — 닉 퓨리 시니어(54021): 불가 선택지는 목록에서 빼고, 자동 대체 없음.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "winter-soldier", 53);
                g.Form = Form.Hero; g.RecalcIdentity();
                g.Threat = 0;
                foreach (Card s in g.SideSchemes) s.Threat = 0;
                Card nick = S53PutPlay(g, "54021");
                List<string> tags = null;
                ui.Chooser = p =>
                {
                    if (p.Title == "닉 퓨리 시니어")
                    {
                        tags = p.Options.Select(o => (string)o.Tag).ToList();
                        return p.Options.FindIndex(o => (string)o.Tag == "draw");
                    }
                    return p.Cancelable ? -1 : 0;
                };
                int handBefore = g.Hand.Count;
                g.W98NickFurySrEnter(nick);
                Check(tags != null && !tags.Contains("threat") && tags.Contains("draw") && tags.Contains("tough"),
                    "P5 위협이 없으면 위협 제거 선택지가 목록에 없음",
                    tags == null ? "no prompt" : string.Join(",", tags));
                Check(g.Hand.Count == handBefore + 2,
                    "P5 뽑기를 고르면 카드 2장(자동 대체가 아님)");

                // 위협이 있으면 선택지가 있고, 고르면 위협만 줄고 뽑지 않는다.
                Game g2 = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "winter-soldier", 53);
                g2.Form = Form.Hero; g2.RecalcIdentity();
                g2.Threat = 5;
                Card nick2 = S53PutPlay(g2, "54021");
                ui.Chooser = p =>
                {
                    if (p.Title == "닉 퓨리 시니어")
                        return p.Options.FindIndex(o => (string)o.Tag == "threat");
                    return p.Cancelable ? -1 : 0;
                };
                int hand2 = g2.Hand.Count;
                g2.W98NickFurySrEnter(nick2);
                Check(g2.Threat == 2 && g2.Hand.Count == hand2,
                    "P5 위협 제거를 고르면 위협 5→2, 카드 뽑기 없음",
                    "threat=" + g2.Threat + " hand=" + g2.Hand.Count + "/" + hand2);

                // [[S.H.I.E.L.D.]] 캐릭터가 없으면 강인함 선택지도 빠진다.
                Game g3 = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 53);
                g3.Form = Form.Hero; g3.RecalcIdentity();
                g3.Threat = 0;
                foreach (Card s in g3.SideSchemes) s.Threat = 0;
                Card nick3 = g3.NewCard("54021");               // 플레이 영역 밖 — 자기 자신도 후보 아님
                List<string> tags3 = null;
                int asks = 0;
                ui.Chooser = p =>
                {
                    if (p.Title == "닉 퓨리 시니어")
                    {
                        tags3 = p.Options.Select(o => (string)o.Tag).ToList();
                        return asks++ == 0 ? -1 : 0;            // 유효하지 않은 응답 뒤 재질문
                    }
                    return p.Cancelable ? -1 : 0;
                };
                int hand3 = g3.Hand.Count;
                g3.W98NickFurySrEnter(nick3);
                Check(tags3 != null && tags3.Count == 1 && tags3[0] == "draw",
                    "P5 위협·S.H.I.E.L.D. 캐릭터가 모두 없으면 뽑기만 남음",
                    tags3 == null ? "no prompt" : string.Join(",", tags3));
                Check(asks == 2 && g3.Hand.Count == hand3 + 2,
                    "P5 유효하지 않은 응답은 대체하지 않고 다시 물음");

                // 본문 무효인 닉 퓨리는 강제 반응 자체가 없다.
                Game g4 = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "winter-soldier", 53);
                g4.Form = Form.Hero; g4.RecalcIdentity();
                Card nick4 = S53PutPlay(g4, "54021");
                g4.VivianBlankedCards.Add(nick4);
                int promptsBefore = ui.Prompts.Count;
                int hand4 = g4.Hand.Count;
                g4.W98NickFurySrEnter(nick4);
                Check(ui.Prompts.Count == promptsBefore && g4.Hand.Count == hand4,
                    "P5 본문 무효인 닉 퓨리 시니어는 강제 반응 없음");
            }

            // A4 — 보조 무기(54020) 캐릭터당 최대 1장: 이미 장착된 캐릭터는
            // 호스트 후보에서 빠져 플레이가 취소되지 않는다.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "winter-soldier", 53);
                g.Form = Form.Hero; g.RecalcIdentity();
                g.Hand.Clear(); g.Discard.Clear();
                S53Attach(g, g.Identity, "54020");              // 아이덴티티에 이미 보조 무기
                Card nick = S53PutPlay(g, "54021");             // [[S.H.I.E.L.D.]] 동료
                Card gun = S53Hand(g, "54020");
                S53Hand(g, "54024");
                List<Card> hostOptions = null;
                ui.Chooser = p =>
                {
                    int i = p.Options.FindIndex(o => ReferenceEquals(o.Tag, nick));
                    if (i >= 0)
                    {
                        hostOptions = p.Options.Select(o => o.Tag as Card).ToList();
                        return i;
                    }
                    return p.Cancelable ? -1 : 0;
                };
                g.PlayCard(gun);
                Check(hostOptions != null && !hostOptions.Contains(g.Identity) && hostOptions.Contains(nick),
                    "A4 이미 보조 무기가 있는 캐릭터는 호스트 후보에서 제외");
                Check(nick.Attachments.Contains(gun),
                    "A4 다른 합법 대상에게 정상 장착(플레이 취소 없음)");
            }

            // A7 — 기절 시 공격 이벤트: 플레이 자체는 허용되고(차단 문구 없음),
            // 비용을 낸 뒤 효과는 기절 제거로 대체된다(엔진 전반 기존 처리).
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "winter-soldier", 53);
                g.Form = Form.Hero; g.RecalcIdentity();
                Card punch = GiveCard(g, "54005");              // 금속 펀치 비용 3 + 자원 카드들
                g.Identity.Status |= Status.Stunned;
                g.Identity.StunCards = 2;                       // 침착 대기분 포함 전부 제거돼야 한다
                Check(g.PlayBlockReason(punch) == null,
                    "A7 기절 중에도 공격 이벤트 플레이 시도 자체는 차단되지 않음",
                    g.PlayBlockReason(punch) ?? "");
                int handBefore = g.Hand.Count;
                int discardBefore = g.Discard.Count;
                ui.Chooser = p => p.Cancelable ? -1 : 0;
                g.PlayCard(punch);
                Check(g.Villain.Damage == 0 && !g.Identity.Stunned && g.Identity.StunCards == 0,
                    "A7 기절로 대체 — 피해 0, 기절 상태 카드 전부 제거",
                    "villain=" + g.Villain.Damage + " stunCards=" + g.Identity.StunCards);
                Check(g.Discard.Contains(punch) && g.Hand.Count < handBefore &&
                      g.Discard.Count > discardBefore + 1,
                    "A7 비용은 지불됨(이벤트와 자원 카드 버림)",
                    "hand=" + g.Hand.Count + "/" + handBefore +
                    " discard=" + g.Discard.Count + "/" + discardBefore);
            }

            ui.PayOverride = null;
            ui.Chooser = p => p.Cancelable ? -1 : 0;
        }
    }
}
