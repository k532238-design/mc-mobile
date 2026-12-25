using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// 전수조사 구간55 묶음4 — 근사 A2~A10 + 번역·데이터 T1~T5 (2026-12-25).
    /// A2 56019 섞기 없음(순서 보존)·56042 섞기 있음·덱 부족 시 있는 만큼만 ·
    /// A3 56012 전술 장착 판정은 실제 장착 경로(HostPick 표+58030·58032) 기준 ·
    /// A4 56041 패트리어트 반응 선택 질문 · A5 56056 카드 단위 후크 동치 ·
    /// A6 56007 추가 비용은 비용 시점(취소하면 카드가 손에 남음) ·
    /// A7 패트리어트 교전 변경 경로·더 후드/직소 카드 효과 공격 경로 ·
    /// A8 56065~68 자원 있을 때만 제시 · A9 56070 덱 버리기 재섞기 중단 ·
    /// A10 56063b 공개 대상 플레이어 기준 ·
    /// T3 56069 강제 반응 · T2 56064a 이야기 문단 대칭화 · T1/T4/T5 현행 확인.
    /// </summary>
    public static partial class Program
    {
        private static Card S55DPlay(Game g, string code)
        {
            Card c = g.NewCard(code);
            c.Zone = Zone.Play;
            c.Owner = g.Active;
            c.MaxHp = c.Def.Hp;
            if (c.Def.DefaultCounters > 0) c.Counters = c.Def.DefaultCounters;
            g.Play.Add(c);
            return c;
        }

        private static Card S55DHand(Game g, string code)
        {
            Card c = g.NewCard(code);
            c.Zone = Zone.Hand;
            c.Owner = g.Active;
            g.Hand.Add(c);
            return c;
        }

        private static Card S55DMinion(Game g, string code)
        {
            Card m = g.NewCard(code);
            m.Zone = Zone.Play;
            m.MaxHp = m.Def.Hp;
            m.EngagedWith = g.Active;
            g.Minions.Add(m);
            return m;
        }

        private static void CoreAuditSection55D20261225(StubUi ui)
        {
            Section("전수조사 구간55 묶음4 A2~A10+T1~T5 (2026-12-25)");
            ui.MultiChooser = null; ui.PayOverride = null;
            ui.Chooser = p =>
            {
                int none = p.Options.FindIndex(o => (o.Tag as string) == "none");
                if (none >= 0 && p.Title.Contains("방어")) return none;
                return 0;
            };

            // ── A2 — 옐로재킷(56019): 섞기 없이 본 순서 그대로 되돌린다.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "tigra", 55);
                g.Hand.Clear(); g.Deck.Clear(); g.Discard.Clear();
                string[] codes = { "01088", "56014", "01089", "01090", "01091", "01092", "01093" };
                var deckCards = codes.Select(code =>
                {
                    Card c = g.NewCard(code);
                    c.Zone = Zone.Deck; c.Owner = g.Active;
                    g.Deck.Add(c);
                    return c;
                }).ToList();
                ui.Chooser = p =>
                {
                    int pick = p.Options.FindIndex(o => o.Label.Contains("제압 사격"));
                    return pick >= 0 ? pick : 0;
                };
                Card found = g.W101SearchTopToHand(g.Active, 5,
                    c => c.Def.Kind == CardType.Upgrade, "옐로재킷", "56019", shuffleAfter: false);
                Check(found == deckCards[1] && g.Hand.Contains(found),
                    "A2 옐로재킷: 덱 위 5장에서 업그레이드를 찾아 손에 넣음");
                Check(g.Deck.SequenceEqual(new[] { deckCards[0], deckCards[2], deckCards[3],
                        deckCards[4], deckCards[5], deckCards[6] }),
                    "A2 옐로재킷: 섞지 않아 찾지 않은 카드 순서와 나머지 덱 순서 보존");
            }
            {
                // 찾지 않아도 순서 보존 + 덱이 5장보다 적으면 있는 만큼만 본다.
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "tigra", 55);
                g.Hand.Clear(); g.Deck.Clear(); g.Discard.Clear();
                Card discardCard = g.NewCard("56014");
                discardCard.Zone = Zone.Discard; discardCard.Owner = g.Active;
                g.Discard.Add(discardCard);
                var deckCards = new[] { "01088", "01089", "01090" }.Select(code =>
                {
                    Card c = g.NewCard(code);
                    c.Zone = Zone.Deck; c.Owner = g.Active;
                    g.Deck.Add(c);
                    return c;
                }).ToList();
                int seen = -1;
                ui.Chooser = p => { seen = p.Options.Count; return -1; };
                Card found = g.W101SearchTopToHand(g.Active, 5,
                    c => c.Def.Kind == CardType.Upgrade, "옐로재킷", "56019", shuffleAfter: false);
                Check(found == null && seen == 3,
                    "A2 덱이 3장이면 재섞지 않고 3장만 확인", "seen=" + seen);
                Check(g.Deck.SequenceEqual(deckCards) && g.Discard.Contains(discardCard),
                    "A2 찾지 않은 경우에도 덱 순서 보존·버린 더미 재섞기 없음");
            }
            {
                // 브라더 부두(56042): 원문대로 섞는다(카드 집합은 보존).
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "hulkling", 55);
                g.Hand.Clear(); g.Deck.Clear(); g.Discard.Clear();
                var deckCards = new[] { "56037", "01088", "01089", "01090", "01091", "01092" }
                    .Select(code =>
                    {
                        Card c = g.NewCard(code);
                        c.Zone = Zone.Deck; c.Owner = g.Active;
                        g.Deck.Add(c);
                        return c;
                    }).ToList();
                ui.Chooser = p =>
                {
                    int pick = p.Options.FindIndex(o => o.Label.Contains("형태 변환 일격"));
                    return pick >= 0 ? pick : 0;
                };
                Card found = g.W101SearchTopToHand(g.Active, 5,
                    c => c.Def.Kind == CardType.Event, "브라더 부두", "56042", shuffleAfter: true);
                Check(found == deckCards[0] && g.Hand.Contains(found) &&
                      g.Deck.Count == 5 && deckCards.Skip(1).All(c => g.Deck.Contains(c)),
                    "A2 브라더 부두: 이벤트를 찾고 나머지 카드는 덱에 섞어 넣음");
            }
            ui.Chooser = p =>
            {
                int none = p.Options.FindIndex(o => (o.Tag as string) == "none");
                if (none >= 0 && p.Title.Contains("방어")) return none;
                return 0;
            };

            // ── A3 — 전술 장착 판정은 실제 장착 경로 기준.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "tigra", 55);
                Card minion = S55DMinion(g, "01182");
                Check(g.W101TacticAttachable(g.NewCard("56014"), minion),
                    "A3 제압 사격(하수인 장착)은 장착 가능");
                Check(g.W101TacticAttachable(g.NewCard("33005"), minion),
                    "A3 약점 공략(적 장착)은 하수인에게도 장착 가능");
                Check(!g.W101TacticAttachable(g.NewCard("42019"), minion),
                    "A3 봉쇄 전략(부가 음모 장착)은 하수인에게 장착 불가");
                Check(!g.W101TacticAttachable(g.NewCard("08030"), minion),
                    "A3 반격(장착 아님)은 장착 불가");
                Check(g.W101TacticAttachable(g.NewCard("58030"), minion),
                    "A3 십자포화(정예 아닌 하수인 장착)는 장착 가능");
                Card elite = S55DMinion(g, "56055");   // 슈퍼 스크럴 [[정예]]
                Check(!g.W101TacticAttachable(g.NewCard("58030"), elite),
                    "A3 십자포화는 [[정예]] 하수인에게 장착 불가");
                Check(g.W101TacticAttachable(g.NewCard("58032"), minion),
                    "A3 합동 작전(조우 카드 장착)은 하수인에게도 장착 가능");
                Card attached = g.NewCard("56014");
                attached.Host = minion;
                minion.Attachments.Add(attached);
                Check(!g.W101TacticAttachable(g.NewCard("56014"), minion),
                    "A3 하수인당 최대 1장인 카드는 이미 붙은 하수인에게 장착 불가");
            }

            // ── A4/A7 — 패트리어트: 선택 질문 + 교전 변경 경로.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "hulkling", 55);
                g.Form = Form.Hero;
                g.Hand.Clear();
                Card patriot = S55DPlay(g, "56041");
                bool asked = false;
                ui.Chooser = p =>
                {
                    if (p.Title == "패트리어트") { asked = true; return -1; }
                    int none = p.Options.FindIndex(o => (o.Tag as string) == "none");
                    return none >= 0 ? none : 0;
                };
                Card minion = g.NewCard("01182");
                g.PutMinion(minion, false);
                Check(asked && !patriot.Tough,
                    "A4 패트리어트: 교전 뒤 선택 질문이 뜨고 거절하면 강인함 없음");
                ui.Chooser = p => 0;
                Card minion2 = g.NewCard("01184");
                g.PutMinion(minion2, false);
                Check(patriot.Tough,
                    "A4 패트리어트: 수락하면 강인함 상태 카드를 받음");
            }
            {
                // 이미 플레이 중인 하수인의 교전 상대가 바뀌어도 반응한다(2인).
                var setup = new GameSetup("rhino", Difficulty.Normal, "bomb_scare", "hulkling")
                    { PlayerCount = 2, HeroKey2 = "tigra" };
                Game g = new Game(ui, 55);
                g.NewGame(setup);
                g.Hand.Clear();
                Card patriot = g.NewCard("56041");
                patriot.Zone = Zone.Play; patriot.Owner = g.Players[0]; patriot.MaxHp = patriot.Def.Hp;
                g.Players[0].Play.Add(patriot);
                Card minion = g.NewCard("01182");
                minion.Zone = Zone.Play; minion.MaxHp = minion.Def.Hp;
                minion.EngagedWith = g.Players[1];
                g.Minions.Add(minion);
                ui.Chooser = p => 0;
                minion.EngagedWith = g.Players[0];
                Check(patriot.Tough,
                    "A7 패트리어트: 교전 상대 변경(등장 아님)으로도 반응");
            }

            // ── A5 — 스크럴 비즈니스: 묶음 버리기도 전부 음모 아래로.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "hulkling", 55);
                g.Hand.Clear();
                Card scheme = g.NewCard("56056");
                scheme.Zone = Zone.Play; scheme.Threat = 5;
                g.SideSchemes.Add(scheme);
                var top = g.Deck.Take(3).ToList();
                var gone = g.DiscardTopCards(3, "테스트");
                Check(gone.Count == 3 && top.All(c => g.W101UnderSkrullBusiness.Contains(c)) &&
                      top.All(c => !g.Discard.Contains(c) && c.FaceDown),
                    "A5 스크럴 비즈니스: 한 번에 버린 3장이 전부 음모 아래 뒷면으로");
                g.W101SideSchemeDefeat(scheme);
                Check(top.All(c => g.Discard.Contains(c) && !c.FaceDown) &&
                      g.W101UnderSkrullBusiness.Count == 0,
                    "A5 스크럴 비즈니스 격파 시 아래 카드가 버린 더미로 복귀");
            }

            // ── A6 — 사냥당함 추가 비용은 비용 시점.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "tigra", 55);
                g.Form = Form.Hero;
                g.Hand.Clear();
                Card hunted = S55DHand(g, "56007");
                g.EncounterDeck.Clear(); g.EncounterDiscard.Clear();
                Card hood = g.NewCard("56024");
                hood.Zone = Zone.EncounterDeck;
                g.EncounterDeck.Add(hood);
                Card jigsaw = g.NewCard("56028");
                jigsaw.Zone = Zone.EncounterDiscard;
                g.EncounterDiscard.Add(jigsaw);
                ui.Chooser = p => p.Title == "사냥당함" ? -1 : 0;
                bool played = g.PlayCard(hunted);
                Check(!played && g.Hand.Contains(hunted) && g.Minions.Count == 0,
                    "A6 사냥당함: 하수인을 고르지 않으면 플레이 취소·카드가 손에 남음");
                ui.Chooser = p =>
                {
                    int pick = p.Options.FindIndex(o => o.Label.Contains("직소"));
                    return pick >= 0 ? pick : 0;
                };
                played = g.PlayCard(hunted);
                Check(played && g.Minions.Contains(jigsaw) && jigsaw.Attachments.Contains(hunted) &&
                      jigsaw.Stunned && !g.Hand.Contains(hunted),
                    "A6 사냥당함: 비용으로 불러온 하수인에게 장착하고 기절시킴");
            }

            // ── A7 — 더 후드·직소: 카드 효과 공격(AttackPlayer 직접) 뒤에도 강제 반응.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "tigra", 55);
                g.Form = Form.Hero;
                g.Hand.Clear();
                Card scheme = g.NewCard("56025");
                scheme.Zone = Zone.Play; scheme.Threat = 4;
                g.SideSchemes.Add(scheme);
                Card hood = S55DMinion(g, "56024");
                ui.Chooser = p =>
                {
                    int none = p.Options.FindIndex(o => (o.Tag as string) == "none");
                    return none >= 0 ? none : 0;
                };
                g.AttackPlayer(1, false, false, "테스트 공격", true, hood);
                Check(scheme.Threat == 5,
                    "A7 더 후드: 카드 효과 공격 뒤에도 범죄 지하세계에 위협 1",
                    "threat=" + scheme.Threat);
                g.MinionActivation(hood);
                Check(scheme.Threat == 6,
                    "A7 더 후드: 활성화 공격에서는 한 번만 위협 1(이중 발동 없음)",
                    "threat=" + scheme.Threat);
                hood.Status |= Status.Stunned;
                g.MinionActivation(hood);
                Check(scheme.Threat == 6 && !hood.Stunned,
                    "A7 더 후드: 기절로 취소된 활성화에서는 위협 없음·기절 제거");
                Card jigsaw = S55DMinion(g, "56028");
                int dmgBefore = g.Identity.Damage;
                g.AttackPlayer(2, false, false, "테스트 공격", true, jigsaw);
                Check(g.Identity.Damage > dmgBefore && scheme.Threat == 8,
                    "A7 직소: 카드 효과 공격으로 피해를 주면 위협 2",
                    "threat=" + scheme.Threat);
                g.AttackPlayer(0, false, false, "테스트 공격", true, jigsaw);
                Check(scheme.Threat == 8,
                    "A7 직소: 피해가 없는 공격에서는 위협 없음");
            }

            // ── A8 — 장착물 반응은 낼 자원이 있을 때만 제시.
            {
                Game g = NewSetup(ui, "iron_man_leader", Difficulty.Normal, "mighty_avengers", "spider-man", 55);
                g.Form = Form.Hero;
                g.Hand.Clear();
                g.Villain.Attachments.Clear();   // 셋업 장착물이 먼저 반응하지 않게
                Card boots = g.NewCard("56066");
                boots.Zone = Zone.Play; boots.Host = g.Villain;
                g.Villain.Attachments.Add(boots);
                S55DHand(g, "56021");   // 천재 [mental][mental] — [energy][physical] 불가
                int promptsBefore = ui.Prompts.Count(p => p.Title == "로켓 부츠");
                g.W102AfterBasicAttack(g.Identity, g.Villain);
                Check(ui.Prompts.Count(p => p.Title == "로켓 부츠") == promptsBefore &&
                      g.Villain.Attachments.Contains(boots),
                    "A8 로켓 부츠: 낼 자원이 없으면 반응을 제시하지 않음");
                S55DHand(g, "56020");   // 에너지 [energy][energy]
                S55DHand(g, "56022");   // 힘 [physical][physical]
                ui.Chooser = p => 0;
                g.W102AfterBasicAttack(g.Identity, g.Villain);
                Check(ui.Prompts.Count(p => p.Title == "로켓 부츠") == promptsBefore + 1 &&
                      !g.Villain.Attachments.Contains(boots),
                    "A8 로켓 부츠: 자원이 있으면 제시하고 내면 버려짐",
                    "prompts=" + ui.Prompts.Count(p => p.Title == "로켓 부츠") +
                    " attached=" + g.Villain.Attachments.Contains(boots) +
                    " hand=" + string.Join(",", g.Hand.Select(c => c.Def.Code)));
            }

            // ── A9 — 리펄서 블래스트: 덱이 모자라면 재섞어 마저 버리지 않는다.
            {
                Game g = NewSetup(ui, "iron_man_leader", Difficulty.Normal, "mighty_avengers", "spider-man", 55);
                g.Form = Form.Hero;
                g.Hand.Clear(); g.Deck.Clear(); g.Discard.Clear();
                foreach (string code in new[] { "56020", "56018" })   // [energy][energy] + [wild] = 3
                {
                    Card c = g.NewCard(code);
                    c.Zone = Zone.Deck; c.Owner = g.Active;
                    g.Deck.Add(c);
                }
                for (int i = 0; i < 3; i++)
                {
                    Card c = g.NewCard("56020");
                    c.Zone = Zone.Discard; c.Owner = g.Active;
                    g.Discard.Add(c);
                }
                int dmgBefore = g.Identity.Damage;
                g.W102Treachery(g.NewCard("56070"));
                Check(g.Identity.Damage - dmgBefore == 3,
                    "A9 리펄서 블래스트: 덱 2장만 버려 아이콘 3개만큼 피해(재섞어 마저 버리지 않음)",
                    "dmg=" + (g.Identity.Damage - dmgBefore));
            }
            {
                Game g = NewSetup(ui, "iron_man_leader", Difficulty.Normal, "mighty_avengers", "spider-man", 55);
                g.Form = Form.Hero;
                g.Hand.Clear(); g.Deck.Clear(); g.Discard.Clear();
                for (int i = 0; i < 4; i++)
                {
                    Card c = g.NewCard("56018");   // [wild] 1개씩
                    c.Zone = Zone.Deck; c.Owner = g.Active;
                    g.Deck.Add(c);
                }
                int dmgBefore = g.Identity.Damage;
                g.W102Treachery(g.NewCard("56070"));
                Check(g.Identity.Damage - dmgBefore == 4 && g.Deck.Count == 4 && g.Discard.Count == 0,
                    "A9 리펄서 블래스트: 4장 버려 피해 4, 빈 덱은 버린 더미를 섞어 재충전");
            }

            // ── A10 — 지원 차단: 공개 대상 플레이어 기준(단계당 플레이어마다 1회).
            {
                var setup = new GameSetup("iron_man_leader", Difficulty.Normal, "mighty_avengers", "spider-man")
                    { PlayerCount = 2, HeroKey2 = "captain-marvel" };
                Game g = new Game(ui, 55);
                g.NewGame(setup);
                Check(g.MainScheme != null && g.MainScheme.Def.Code == "56063b",
                    "A10 셋업: 메인 음모가 지원 차단(56063b)이다",
                    g.MainScheme != null ? g.MainScheme.Def.Code : "null");
                ui.Chooser = p =>
                {
                    int none = p.Options.FindIndex(o => (o.Tag as string) == "none");
                    return none >= 0 ? none : 0;
                };
                int threatBefore = g.Threat;
                g.RevealDealtEncounterCard(g.NewCard("56070"), "테스트 공개", g.Players[1]);
                Check(g.Threat == threatBefore + 1 &&
                      g.W102CutOffSupportUsed.Contains(g.Players[1]) &&
                      !g.W102CutOffSupportUsed.Contains(g.Players[0]),
                    "A10 지원 차단: P2가 공개하면 P2 기준으로 위협 1(Active인 P1 아님)",
                    "threat " + threatBefore + "->" + g.Threat +
                    " used=" + string.Join(",", g.W102CutOffSupportUsed.Select(p => p.Index)) +
                    " active=" + g.ActiveIndex + " ended=" + g.GameEnded);
                g.RevealDealtEncounterCard(g.NewCard("56070"), "테스트 공개", g.Players[1]);
                Check(g.Threat == threatBefore + 1,
                    "A10 지원 차단: 같은 단계 P2 두 번째 배반은 위협 없음");
                g.RevealDealtEncounterCard(g.NewCard("56070"), "테스트 공개", g.Players[0]);
                Check(g.Threat == threatBefore + 2,
                    "A10 지원 차단: P1이 공개하면 P1 몫으로 위협 1 추가");
            }

            // ── T1~T5 — 번역·데이터.
            {
                var armor = CardDatabase.Get("56069");
                Check(armor.Text.Contains("<b>강제 반응</b>") && !armor.Text.Contains("강제 난입") &&
                      armor.TextEn.Contains("<b>Forced Response</b>"),
                    "T3 마크 V 아머: 한글 강제 반응 = 영문 Forced Response");
                var tactics = CardDatabase.Get("56064a");
                Check(string.IsNullOrEmpty(tactics.Text) && string.IsNullOrEmpty(tactics.TextEn) &&
                      tactics.Flavor.Contains("등록하기를 거부"),
                    "T2 등록 찬성파 전술(2A): 이야기 문단은 flavor로, 본문 한/영 대칭");
                Check(CardDatabase.Get("56063b").Flavor.Contains("사회는 더 이상"),
                    "T2 지원 차단(1B): flavor 인용문 한글 번역");
                Check(!CardDatabase.Get("56023").TextEn.Contains("engage3d"),
                    "T1 너무 깊이 빠짐: 영문 오타 없음(CDB 쪽 문제, 현행 유지)");
                Check(!string.IsNullOrEmpty(CardDatabase.Get("56026").BoostText) &&
                      !string.IsNullOrEmpty(CardDatabase.Get("56027").BoostText),
                    "T1 더 후드의 망토·마담 마스크: 부스트 문단은 boostText로 분리(현행 유지)");
                Check(CardDatabase.Get("56011").TextEn == CardDatabase.Get("04040").TextEn,
                    "T4 스파이더걸 재판: 원판(04040)과 영문 문구 동일");
                Check(CardDatabase.Get("56041").Text.Contains("강인함") &&
                      CardDatabase.Get("56056").Text.Contains("강제 반응"),
                    "T5 용어 일관: 강인함·강제 반응 표기 유지");
            }
        }
    }
}
