using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// 정리 2단계 묶음3(2026-12-25) — 웨이브10 PvP 적응.
    /// 재판 B7 이젠 사적인 일이야(56128b/56206b·57039b·57081b),
    /// B10 정밀 타격(56127/56205·57038·57080)+편 가르기 강제 반응,
    /// B11 정당한 대의(56125·56203/57036·57078),
    /// B12 어떤 대가를 치르더라도(56126/56204·57037·57079),
    /// B13 번개 같은 정의(56089/57020), C17 아틀란티스인(56166/57071).
    /// 결정(2026-12-25): 적 팀 탐색은 맨 위부터 한 장씩, '당신의 리더' 참조는
    /// 해결 불가면 무효(대체 보상·암약 대체 없음).
    /// </summary>
    public static partial class Program
    {
        private static List<Card> S4Deck(Game g, params string[] codes)
        {
            g.EncounterDeck.Clear();
            g.EncounterDiscard.Clear();
            var cards = new List<Card>();
            foreach (string code in codes)
            {
                Card c = g.NewCard(code);
                c.Zone = Zone.EncounterDeck;
                g.EncounterDeck.Add(c);
                cards.Add(c);
            }
            return cards;
        }

        private static Game S4Solo(StubUi ui)
        {
            Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 42);
            ui.MultiChooser = null; ui.PayOverride = null; ui.Chooser = p => 0;
            g.Minions.Clear();
            g.Threat = 0;
            g.Active.Hand.Clear();
            return g;
        }

        private static void CleanupStage2Bundle3_20261225(StubUi ui)
        {
            Section("정리 2단계 묶음3 — 웨이브10 PvP 적응 (2026-12-25)");

            // ── B13 번개 같은 정의: 일상 형태 암약에도 부스트 없음 (56089·57020)
            foreach (string code in new[] { "56089", "57020" })
            {
                Game g = S4Solo(ui);
                g.Form = Form.AlterEgo; g.RecalcIdentity();
                var deck = S4Deck(g, "01118", "01119");   // 부스트 아이콘 있는 카드가 맨 위
                int sch = g.VillainScheme;
                if (code == "56089") g.W102Treachery(g.NewCard(code));
                else g.W104Treachery(g.NewCard(code));
                Check(g.Threat == sch && g.EncounterDeck.Count == 2 &&
                      g.EncounterDeck[0] == deck[0] && !g.SkipBoostForScheme,
                    "B13 " + code + " 일상 암약 부스트 없음(위협=암약력만, 덱 그대로)",
                    "threat=" + g.Threat + " sch=" + sch +
                    " deck=" + g.EncounterDeck.Count);
            }
            // B13 히어로 형태 공격도 부스트 없음 (57020 — 종전 근사였던 쪽)
            {
                Game g = S4Solo(ui);
                g.Form = Form.Hero; g.RecalcIdentity();
                var deck = S4Deck(g, "01118", "01119");
                g.W104Treachery(g.NewCard("57020"));
                Check(g.LastVillainAttackMade && g.EncounterDeck.Count == 2 &&
                      g.EncounterDeck[0] == deck[0],
                    "B13 57020 히어로 공격 부스트 없음",
                    "deck=" + g.EncounterDeck.Count);
            }
            // B13 거리의 디펜더스(56187)도 같은 문구라 같은 처리
            {
                Game g = S4Solo(ui);
                g.Form = Form.AlterEgo; g.RecalcIdentity();
                S4Deck(g, "01118", "01119");
                int sch = g.VillainScheme;
                g.W103Treachery(g.NewCard("56187"));
                Check(g.Threat == sch && g.EncounterDeck.Count == 2,
                    "B13 56187 거리의 디펜더스 일상 암약 부스트 없음",
                    "threat=" + g.Threat + " sch=" + sch);
            }

            // ── B11 정당한 대의: 2인이면 이번 암약에 부스트 추가 (57036·57078)
            foreach (string code in new[] { "57036", "57078" })
            {
                Game g = CaDuo(ui);
                ui.Chooser = p => 0;
                g.Minions.Clear();
                g.Threat = 0;
                var deck = S4Deck(g, "01118", "01119", "01149");
                int icons = deck[0].Def.Boost + deck[1].Def.Boost;
                int sch = g.VillainScheme;
                g.W104Treachery(g.NewCard(code));
                Check(g.Threat == sch + icons &&
                      g.Villain.FacedownBoosts.Count == 0 &&
                      g.VillainExtraBoostCards == 0,
                    "B11 " + code + " 2인 이번 암약에 부스트 2장(뒷면 부스트로 넘기지 않음)",
                    "threat=" + g.Threat + " sch=" + sch + " icons=" + icons +
                    " facedown=" + g.Villain.FacedownBoosts.Count);
            }
            // B11 솔로면 추가 부스트 없음
            {
                Game g = S4Solo(ui);
                var deck = S4Deck(g, "01118", "01119");
                int sch = g.VillainScheme;
                g.W104Treachery(g.NewCard("57036"));
                Check(g.Threat == sch + deck[0].Def.Boost &&
                      g.EncounterDeck.Count == 1,
                    "B11 57036 솔로 추가 부스트 없음",
                    "threat=" + g.Threat);
            }

            // ── B10 정밀 타격: 맨 위 카드 그대로, 선택·섞기 없음 (네 재판)
            foreach (string code in new[] { "56127", "56205", "57038", "57080" })
            {
                Game g = S4Solo(ui);
                var deck = S4Deck(g, "01118", "01119", "01149", "01150", "01151", "01156");
                int prompts = 0;
                ui.Chooser = p => { prompts++; return 0; };
                if (code == "56127") g.W102Treachery(g.NewCard(code));
                else if (code == "56205") g.W103Treachery(g.NewCard(code));
                else g.W104Treachery(g.NewCard(code));
                Check(g.Active.FacedownEncounters.Contains(deck[0]) &&
                      g.EncounterDeck.Count == 5 && g.EncounterDeck[0] == deck[1] &&
                      g.EncounterDeck[4] == deck[5] && prompts == 0,
                    "B10 " + code + " 맨 위 카드 나눠줌(선택 창 없음, 나머지 순서 유지)",
                    "prompts=" + prompts + " deck=" + g.EncounterDeck.Count);
            }
            // B10 편 가르기 강제 반응: 플레이어 순서대로 맨 위부터 한 장씩
            {
                Game g = CaDuo(ui);
                ui.Chooser = p => 0;
                var deck = S4Deck(g, "01118", "01119", "01149");
                Card scheme = g.NewCard("56206a");
                g.SideSchemes.Add(scheme);
                g.W103ChoosingSidesDefeated(scheme);
                Check(g.Players[0].FacedownEncounters.Contains(deck[0]) &&
                      g.Players[1].FacedownEncounters.Contains(deck[1]) &&
                      g.EncounterDeck.Count == 1 && scheme.Def.Code == "56206b",
                    "B10 편 가르기(56206a) 맨 위부터 한 장씩 나눠주고 뒤집힘");
            }
            // B10 시크릿 어벤저스(56159) 적 팀 탐색도 맨 위 카드가 뒷면 부스트
            {
                Game g = S4Solo(ui);
                var deck = S4Deck(g, "01118", "01119");
                g.W103SearchTopLeaderBoost(5, "시크릿 어벤저스");
                Check(g.Villain.FacedownBoosts.Contains(deck[0]) &&
                      g.EncounterDeck.Count == 1 && g.EncounterDeck[0] == deck[1],
                    "B10 56159 맨 위 카드가 뒷면 부스트(선택·섞기 없음)");
            }

            // ── B12 어떤 대가를 치르더라도: 일상+리더 없음=무효, 암약 대체 없음
            foreach (string code in new[] { "56126", "56204", "57037", "57079" })
            {
                Game g = S4Solo(ui);
                g.Form = Form.AlterEgo; g.RecalcIdentity();
                S4Deck(g, "01118", "01119");
                int dmg = g.Identity.Damage;
                if (code == "56126") g.W102Treachery(g.NewCard(code));
                else if (code == "56204") g.W103Treachery(g.NewCard(code));
                else g.W104Treachery(g.NewCard(code));
                Check(g.Threat == 0 && g.Identity.Damage == dmg &&
                      g.EncounterDeck.Count == 2,
                    "B12 " + code + " 일상·리더 없음 무효(암약 대체 없음)",
                    "threat=" + g.Threat);
            }
            // B12 히어로 형태는 정상 공격
            foreach (string code in new[] { "56204", "57037" })
            {
                Game g = S4Solo(ui);
                g.Form = Form.Hero; g.RecalcIdentity();
                S4Deck(g, "01118", "01119");
                if (code == "56204") g.W103Treachery(g.NewCard(code));
                else g.W104Treachery(g.NewCard(code));
                Check(g.LastVillainAttackMade, "B12 " + code + " 히어로 형태 적 리더 공격 정상");
            }
            // B12 리더가 있으면 현재 공격력으로 피해 (인쇄 공격력 아님)
            {
                Game g = S4Solo(ui);
                g.Form = Form.AlterEgo; g.RecalcIdentity();
                Card boost = g.NewCard("57007");   // 초인적 힘 공격 +2
                boost.Zone = Zone.Play; boost.Host = g.Villain;
                g.Villain.Attachments.Add(boost);
                Card leader = CaPlay(g, g.Active, "01020");
                leader.MaxHp = 20;
                g.W104OwnLeader = leader;
                int atk = g.VillainAtk;
                g.W104Treachery(g.NewCard("57037"));
                Check(atk == g.Villain.Def.Atk + 2 && leader.Damage == atk,
                    "B12 57037 리더 피해는 현재 공격력",
                    "atk=" + atk + " dmg=" + leader.Damage);
            }

            // ── B7 이젠 사적인 일이야: 취소 가능(앞군), 비면 무효·카드 생성 없음
            foreach (string code in new[] { "56128b", "56206b", "57039b", "57081b" })
            {
                Game g = S4Solo(ui);
                g.W102SetAsidePlayerCards.Clear();
                g.W103SetAsidePlayerCards.Clear();
                g.W104SetAsidePlayerCards.Clear();
                Card obl = g.NewCard(code);
                obl.Zone = Zone.Play; obl.Owner = g.Active;
                g.Active.Play.Add(obl);
                ui.Chooser = p => -1;   // 확인 질문 취소
                if (code == "56128b") g.W102CardAction(obl);
                else if (code == "56206b") g.W103CardAction(obl);
                else g.W104CardAction(obl);
                Check(g.Active.Play.Contains(obl) && obl.Zone == Zone.Play,
                    "B7 " + code + " 확인 질문 취소하면 그대로 남음");
                ui.Chooser = p => 0;    // 제거 확정
                int hand = g.Active.Hand.Count;
                if (code == "56128b") g.W102CardAction(obl);
                else if (code == "56206b") g.W103CardAction(obl);
                else g.W104CardAction(obl);
                Check(!g.Active.Play.Contains(obl) && obl.Zone == Zone.Removed &&
                      g.Active.Hand.Count == hand &&
                      g.W102SetAsidePlayerCards.Count == 0 &&
                      g.W103SetAsidePlayerCards.Count == 0 &&
                      g.W104SetAsidePlayerCards.Count == 0,
                    "B7 " + code + " 빼 둔 카드 비면 제거만 되고 보상·카드 생성 없음");
            }
            // B7 빼 둔 카드가 있으면 각 플레이어 2장 선택해 손에 더함
            {
                Game g = S4Solo(ui);
                g.W103SetAsidePlayerCards.Clear();
                foreach (string c in new[] { "56207", "56208", "56209", "56210" })
                {
                    Card card = g.NewCard(c);
                    card.Zone = Zone.SetAside;
                    g.W103SetAsidePlayerCards.Add(card);
                }
                Card obl = g.NewCard("56206b");
                obl.Zone = Zone.Play; obl.Owner = g.Active;
                g.Active.Play.Add(obl);
                ui.Chooser = p => 0;
                int hand = g.Active.Hand.Count;
                g.W103CardAction(obl);
                Check(g.Active.Hand.Count == hand + 2 &&
                      g.W103SetAsidePlayerCards.Count == 2,
                    "B7 56206b 빼 둔 카드 2장 손에 더함");
            }

            // ── C17 아틀란티스인: 간접 피해 공용 배정(강인함 1장이 전부 막음)
            foreach (string code in new[] { "56166", "57071" })
            {
                Game g = S4Solo(ui);
                g.Form = Form.Hero; g.RecalcIdentity();
                g.Active.Deck.Clear();
                foreach (string c in new[] { "01051", "01020", "01069" })   // 이벤트·동료·업그레이드
                {
                    Card card = g.NewCard(c);
                    card.Zone = Zone.Deck;
                    g.Active.Deck.Add(card);
                }
                g.Identity.Status |= Status.Tough;
                ui.Chooser = p => 0;   // 전부 아이덴티티에 배정
                if (code == "56166") g.W103Treachery(g.NewCard(code));
                else g.W104Treachery(g.NewCard(code));
                Check(g.Identity.Damage == 0 && !g.Identity.Tough,
                    "C17 " + code + " 간접 피해 3점 배정 전부 강인함 1장으로 막힘",
                    "dmg=" + g.Identity.Damage);
            }
            // C17 배정 상한: 남은 체력 2인 동료에게는 2점까지만 배정 가능
            {
                Game g = S4Solo(ui);
                g.Form = Form.Hero; g.RecalcIdentity();
                Card ally = CaPlay(g, g.Active, "01020");
                ally.MaxHp = 2; ally.Damage = 0;
                var optionCounts = new List<int>();
                ui.Chooser = p =>
                {
                    if (p.Title != "아틀란티스인") return 0;
                    optionCounts.Add(p.Options.Count);
                    for (int i = 0; i < p.Options.Count; i++)
                        if (p.Options[i].Tag == ally) return i;
                    return 0;
                };
                g.W104IndirectDamage(3, "아틀란티스인");
                Check(optionCounts.Count == 3 && optionCounts[2] == 1 &&
                      g.Identity.Damage == 1,
                    "C17 57071 배정 상한 — 동료 만피 배정 뒤에는 후보에서 빠짐",
                    "prompts=" + string.Join(",", optionCounts) +
                    " idDmg=" + g.Identity.Damage);
            }
        }
    }
}
