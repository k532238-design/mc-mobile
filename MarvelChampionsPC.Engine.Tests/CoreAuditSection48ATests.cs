using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>전수조사 구간48 부분작업 A — E1·E2·E3·E6 (2026-12-25).</summary>
    public static partial class Program
    {
        private static Game S48AGame(StubUi ui, string hero)
        {
            ui.MultiChooser = null; ui.PayOverride = null; ui.Chooser = p => 0;
            Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", hero, 48);
            g.Form = Form.Hero;
            g.RecalcIdentity();
            return g;
        }

        private static Card S48APlay(Game g, string code)
        {
            Card c = g.NewCard(code);
            c.Zone = Zone.Play;
            if (c.Def.Kind == CardType.Ally) c.MaxHp = Math.Max(1, c.Def.Hp);
            g.Play.Add(c);
            return c;
        }

        private static Card S48AMinion(Game g, string code)
        {
            Card c = g.NewCard(code);
            c.Zone = Zone.Play;
            c.MaxHp = Math.Max(1, c.Def.Hp);
            c.EngagedWith = g.Active;
            g.Minions.Add(c);
            return c;
        }

        private static void CoreAuditSection48A20261225(StubUi ui)
        {
            Section("전수조사 구간48 부분작업 A E1·E2·E3·E6 (2026-12-25)");

            // ── E1 49033 서지 +1 ATK · 49034 아놀 +1 THW ([[뮤턴트]]/[[엑스맨]] 조종자)
            {
                Game g = S48AGame(ui, "magneto");   // X-Men·Mutant
                Card surge = S48APlay(g, "49033");
                Card anole = S48APlay(g, "49034");
                Check(g.AllyAtk(surge) == 3, "E1 49033 서지 매그니토 조종 시 공격 2+1=3", g.AllyAtk(surge).ToString());
                Check(g.AllyThw(anole) == 3, "E1 49034 아놀 매그니토 조종 시 저지 2+1=3", g.AllyThw(anole).ToString());
                Check(g.W84AllyStatBonus(surge, false) == 0, "E1 49033 서지는 저지 보정 없음");
                Check(g.W84AllyStatBonus(anole, true) == 0, "E1 49034 아놀은 공격 보정 없음");
                // 본문 무효면 보정 없음
                g.VivianBlankedCards.Add(surge);
                g.VivianBlankedCards.Add(anole);
                Check(g.W84AllyStatBonus(surge, true) == 0, "E1 49033 본문 무효면 공격 보정 없음");
                Check(g.W84AllyStatBonus(anole, false) == 0, "E1 49034 본문 무효면 저지 보정 없음");
            }
            {
                Game g = S48AGame(ui, "spider-man");   // 비뮤턴트·비엑스맨
                Card surge = S48APlay(g, "49033");
                Card anole = S48APlay(g, "49034");
                Check(g.AllyAtk(surge) == 2, "E1 49033 서지 비뮤턴트 조종 시 공격 2 그대로", g.AllyAtk(surge).ToString());
                Check(g.AllyThw(anole) == 2, "E1 49034 아놀 비뮤턴트 조종 시 저지 2 그대로", g.AllyThw(anole).ToString());
            }

            // ── E2 49028 엑소더스 — 공격 뒤 총 공격력(부스트 포함)만큼 덱 버림
            {
                Game g = S48AGame(ui, "spider-man");
                g.Hand.Clear();
                g.Deck.Clear(); g.Discard.Clear();
                for (int i = 0; i < 10; i++) { Card c = g.NewCard("01090"); c.Zone = Zone.Deck; g.Deck.Add(c); }
                g.EncounterDeck.Clear(); g.EncounterDiscard.Clear();
                Card boost = g.NewCard("49029"); boost.Zone = Zone.EncounterDeck; g.EncounterDeck.Add(boost);   // 부스트 3
                for (int i = 0; i < 5; i++) { Card c = g.NewCard("01104"); c.Zone = Zone.EncounterDeck; g.EncounterDeck.Add(c); }
                Card exodus = S48AMinion(g, "49028");   // 공격 2·악당
                g.MinionAttack(exodus);
                Check(g.Deck.Count == 5, "E2 49028 총 공격력 2+부스트3=5장 버림", g.Deck.Count.ToString());
            }
            {
                Game g = S48AGame(ui, "spider-man");
                g.Hand.Clear();
                g.Deck.Clear(); g.Discard.Clear();
                for (int i = 0; i < 10; i++) { Card c = g.NewCard("01090"); c.Zone = Zone.Deck; g.Deck.Add(c); }
                g.EncounterDeck.Clear(); g.EncounterDiscard.Clear();
                for (int i = 0; i < 6; i++) { Card c = g.NewCard("01104"); c.Zone = Zone.EncounterDeck; g.EncounterDeck.Add(c); }   // 부스트 0
                Card exodus = S48AMinion(g, "49028");
                g.MinionAttack(exodus);
                Check(g.Deck.Count == 8, "E2 49028 부스트 0이면 공격력 2장만 버림", g.Deck.Count.ToString());
            }
            {
                Game g = S48AGame(ui, "spider-man");
                g.Hand.Clear();
                g.Deck.Clear(); g.Discard.Clear();
                for (int i = 0; i < 10; i++) { Card c = g.NewCard("01090"); c.Zone = Zone.Deck; g.Deck.Add(c); }
                g.EncounterDeck.Clear(); g.EncounterDiscard.Clear();
                Card boost = g.NewCard("49029"); boost.Zone = Zone.EncounterDeck; g.EncounterDeck.Add(boost);
                for (int i = 0; i < 5; i++) { Card c = g.NewCard("01104"); c.Zone = Zone.EncounterDeck; g.EncounterDeck.Add(c); }
                Card exodus = S48AMinion(g, "49028");
                g.VivianBlankedCards.Add(exodus);   // 본문 무효 — 강제 반응 없음
                g.MinionAttack(exodus);
                Check(g.Deck.Count == 10, "E2 49028 본문 무효면 덱을 버리지 않음", g.Deck.Count.ToString());
            }

            // ── E3 49038 세바스찬 쇼 · 49042 권력과 퇴폐 — 뒷면 부스트 정식 보관소
            {
                Game g = S48AGame(ui, "spider-man");
                g.Hand.Clear();
                g.EncounterDeck.Clear(); g.EncounterDiscard.Clear();
                Card facedown = g.NewCard("49029"); facedown.Zone = Zone.EncounterDeck; g.EncounterDeck.Add(facedown);   // 부스트 3
                for (int i = 0; i < 5; i++) { Card c = g.NewCard("01104"); c.Zone = Zone.EncounterDeck; g.EncounterDeck.Add(c); }
                Card shaw = S48AMinion(g, "49038");   // 강인함·악당
                g.W84AfterSebastianShawAttacked(shaw);
                Check(shaw.FacedownBoosts.Count == 1 && shaw.FacedownBoosts[0] == facedown,
                    "E3 49038 뒷면 부스트가 FacedownBoosts에 들어감");
                Check(facedown.FaceDown && facedown.Zone == Zone.SetAside && shaw.Attachments.Count == 0,
                    "E3 49038 뒷면 부스트는 SetAside·장착물이 아님");
                Check(g.W5FHasFacedownBoost(shaw), "E3 49038 다음 활성화 부스트로 인식됨");
                // 실제 활성화 — 악당 새 부스트(01104 부스트0) + 뒷면 부스트(49029 부스트3) 공개·소모
                int dmgBefore = g.Identity.Damage;
                g.MinionAttack(shaw);
                Check(shaw.FacedownBoosts.Count == 0, "E3 49038 활성화 때 뒷면 부스트 소모됨");
                Check(g.EncounterDiscard.Contains(facedown), "E3 49038 소모된 뒷면 부스트는 조우 버린 더미로");
                Check(g.Identity.Damage >= dmgBefore, "E3 49038 활성화 정상 진행(피해 계산 도달)");
                // 본문 무효면 뒷면 부스트를 얻지 않음
                Game g2 = S48AGame(ui, "spider-man");
                Card shaw2 = S48AMinion(g2, "49038");
                g2.VivianBlankedCards.Add(shaw2);
                g2.W84AfterSebastianShawAttacked(shaw2);
                Check(shaw2.FacedownBoosts.Count == 0, "E3 49038 본문 무효면 뒷면 부스트 없음");
            }
            {
                Game g = S48AGame(ui, "spider-man");
                Card card = g.NewCard("49042");
                g.W84PowerAndDecadence(card);
                Check(g.Villain.FacedownBoosts.Contains(card), "E3 49042 빌런 FacedownBoosts에 들어감");
                Check(card.FaceDown && card.Zone == Zone.SetAside && !g.Villain.Attachments.Contains(card),
                    "E3 49042 뒷면 부스트는 SetAside·장착물이 아님");
                Check(g.W5FHasFacedownBoost(g.Villain), "E3 49042 다음 빌런 활성화 부스트로 인식됨");
                Check(g.Villain.Tough, "E3 49042 빌런 강인함 부여 유지");
                var into = new List<Card>();
                int taken = g.W5FTakeFacedownBoosts(g.Villain, into);
                Check(taken == 1 && into.Contains(card) && g.Villain.FacedownBoosts.Count == 0,
                    "E3 49042 활성화 부스트로 가져가짐");
            }

            // ── E6 50054 닉 퓨리 시니어 — Nick Fury와 다른 고유 인물(쉼표 뒤도 제목)
            {
                Game g = S48AGame(ui, "nick-fury");
                Card sr = g.NewCard("50054"); sr.Zone = Zone.Hand; g.Hand.Add(sr);
                Check(!g.DuplicateUniqueInPlay(sr), "E6 50054 Nick Fury 히어로와 고유 중복 아님");
                string block = g.PlayBlockReason(sr);
                Check(block == null || !block.Contains("고유"), "E6 50054 고유 사유로 막히지 않음", block ?? "null");
            }
            {
                Game g = S48AGame(ui, "spider-man");
                S48APlay(g, "50002");   // 닉 퓨리 동료
                Card sr = g.NewCard("50054"); sr.Zone = Zone.Hand; g.Hand.Add(sr);
                Check(!g.DuplicateUniqueInPlay(sr), "E6 50054 닉 퓨리 동료(50002)와도 중복 아님");
                Card nick = g.NewCard("01084"); nick.Zone = Zone.Hand; g.Hand.Add(nick);
                Check(g.DuplicateUniqueInPlay(nick), "E6 닉 퓨리 동료끼리(01084 vs 50002)는 여전히 중복");
            }
            {
                Game g = S48AGame(ui, "spider-man");
                Check(!Game.SameUniqueCardForTest(g.NewCard("50054").Def, g.NewCard("50034a").Def),
                    "E6 제목 대조 Nick Fury, Sr. != Nick Fury(히어로)");
                Check(Game.SameUniqueCardForTest(g.NewCard("50054").Def, g.NewCard("54021").Def),
                    "E6 제목 대조 Nick Fury, Sr. 재판끼리는 같은 제목");
                Check(!Game.SameUniqueCardForTest(g.NewCard("55027a").Def, g.NewCard("06028").Def),
                    "E6 쉼표 회귀 Loki, God of Lies != Loki(하수인)");
                Check(Game.SameUniqueCardForTest(g.NewCard("44043").Def, g.NewCard("44043").Def),
                    "E6 쉼표 회귀 Bob, Agent of Hydra 자기 자신은 같은 제목");
                Check(Game.SameUniqueCardForTest(g.NewCard("01084").Def, g.NewCard("08019").Def),
                    "E6 Nick Fury 동료 재판끼리는 같은 제목");
            }
        }
    }
}
