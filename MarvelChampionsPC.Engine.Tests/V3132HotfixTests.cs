using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// v3.13.2 — 대혼란의 지배자들(01133) 핫픽스 회귀 테스트.
    ///
    /// 원작(Masters of Mayhem): "When Revealed: Each [[Masters of Evil]] minion attacks the hero it is
    /// engaged with. If no attacks were made this way, search the encounter deck and discard pile for a
    /// [[Masters of Evil]] minion and put it into play engaged with you, then shuffle the encounter deck."
    ///
    /// v3.13.1 까지는 코드 순서(01129→01132)로 첫 하수인을 자동으로 가져왔고, 조우 덱을 섞지 않았다.
    /// </summary>
    public static partial class Program
    {
        private static Card EncDeckCard(Game g, string code)
        {
            Card c = g.NewCard(code);
            c.Zone = Zone.EncounterDeck;
            g.EncounterDeck.Add(c);
            return c;
        }

        private static Card EncDiscardCard(Game g, string code)
        {
            Card c = g.NewCard(code);
            c.Zone = Zone.EncounterDiscard;
            g.EncounterDiscard.Add(c);
            return c;
        }

        private static Card EngagedMinion(Game g, string code, int playerIndex = 0)
        {
            Card c = g.NewCard(code);
            c.Zone = Zone.Play;
            c.MaxHp = c.Def.Hp;
            c.EngagedWith = g.Players[playerIndex];
            g.Minions.Add(c);
            return c;
        }

        private static void PickCard(StubUi ui, string code)
        {
            ui.Chooser = p =>
            {
                for (int i = 0; i < p.Options.Count; i++)
                {
                    Card c = p.Options[i].Tag as Card;
                    if (c != null && c.Def != null && c.Def.Code == code) return i;
                }
                return 0;
            };
        }

        private static string DeckOrder(Game g)
        {
            return string.Join(",", g.EncounterDeck.Select(c => c.Def.Code));
        }

        private static void V3132Hotfix(StubUi ui)
        {
            Game g;

            // ══════════════════════════════════════════ 1. 조우 덱·버린 더미에서 플레이어가 고른다
            Section("v3.13.2 — 대혼란의 지배자들(01133) 탐색·선택 (1)");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "masters_of_evil", "spider-man");
            g.Form = Form.AlterEgo;          // 공격이 없어야 탐색 분기가 온다
            g.Minions.Clear();
            g.EncounterDeck.Clear();
            g.EncounterDiscard.Clear();
            Card radio = EncDeckCard(g, "01129");      // 라디오액티브 맨 — 조우 덱
            EncDeckCard(g, "01122"); EncDeckCard(g, "01122"); EncDeckCard(g, "01122");
            Card tiger = EncDiscardCard(g, "01131");   // 타이거 샤크 — 조우 버린 더미
            int promptsBefore = ui.Prompts.Count;
            PickCard(ui, "01131");

            g.ResolveEncounter(g.NewCard("01133"));

            var prompt = ui.Prompts.Skip(promptsBefore).FirstOrDefault();
            Check(prompt != null && prompt.Options.Count == 2,
                "01133 — 조우 덱·버린 더미 후보를 모두 보여 주고 1장을 고르게 한다",
                prompt == null ? "선택 창 없음" : prompt.Options.Count.ToString());
            Check(prompt != null && prompt.Options.Any(o => o.Label.Contains("[조우 덱]")) &&
                  prompt.Options.Any(o => o.Label.Contains("[버린 더미]")),
                "01133 — 선택지에 카드명과 위치([조우 덱]/[버린 더미])를 적는다",
                prompt == null ? "선택 창 없음" : string.Join(" / ", prompt.Options.Select(o => o.Label)));
            Check(prompt != null && prompt.Options.All(o => !string.IsNullOrEmpty(o.CardCode)),
                "01133 — 선택지마다 카드 코드(미리보기)가 붙는다");
            Check(g.Minions.Any(m => m.Def.Code == "01131") && !g.Minions.Any(m => m.Def.Code == "01129"),
                "01133 — 고른 01131만 필드에 놓인다(자동으로 01129를 꺼내지 않는다)",
                string.Join(",", g.Minions.Select(m => m.Def.Code)));
            Card placed = g.Minions.FirstOrDefault(m => m.Def.Code == "01131");
            Check(placed != null && placed.Zone == Zone.Play && placed.EngagedWith == g.Active,
                "01133 — 고른 하수인은 나와 교전 상태로 놓인다",
                placed == null ? "없음" : placed.Zone.ToString());
            Check(!g.EncounterDiscard.Contains(tiger), "01133 — 버린 더미에서 꺼낸 카드는 버린 더미에서 빠진다");
            Check(g.EncounterDeck.Contains(radio), "01133 — 탐색은 1장만 가져간다(나머지는 조우 덱에 남는다)");

            // ══════════════════════════════════════════ 2. 조우 덱에 없으면 버린 더미에서
            Section("v3.13.2 — 대혼란의 지배자들(01133) 조우 버린 더미 탐색 (2)");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "masters_of_evil", "captain-marvel");
            g.Form = Form.AlterEgo;
            g.Minions.Clear();
            g.EncounterDeck.Clear();
            g.EncounterDiscard.Clear();
            EncDeckCard(g, "01122"); EncDeckCard(g, "01123"); EncDeckCard(g, "01124"); EncDeckCard(g, "01125");
            string deckBefore2 = DeckOrder(g);
            Card melter = EncDiscardCard(g, "01132");   // 멜터 — 버린 더미에만 있다
            promptsBefore = ui.Prompts.Count;
            ui.Chooser = p => 0;

            g.ResolveEncounter(g.NewCard("01133"));

            prompt = ui.Prompts.Skip(promptsBefore).FirstOrDefault();
            Check(prompt != null && prompt.Options.Count == 1 && prompt.Options[0].Label.Contains("[버린 더미]"),
                "01133 — 조우 덱에 악의 지배자들이 없으면 버린 더미에서 찾는다(후보 1장)",
                prompt == null ? "선택 창 없음" : string.Join(" / ", prompt.Options.Select(o => o.Label)));
            Check(g.Minions.Any(m => m.Def.Code == "01132") && !g.EncounterDiscard.Contains(melter),
                "01133 — 1장뿐이어도 선택 창을 거쳐 버린 더미의 하수인을 놓는다",
                string.Join(",", g.Minions.Select(m => m.Def.Code)));
            Check(DeckOrder(g) != deckBefore2, "01133 — 찾은 뒤 조우 덱을 섞는다(순서가 바뀐다)",
                deckBefore2 + " → " + DeckOrder(g));

            // ══════════════════════════════════════════ 3. 후보가 없어도 탐색하고 섞는다
            Section("v3.13.2 — 대혼란의 지배자들(01133) 후보 없음·빈 덱 (3)");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "masters_of_evil", "spider-man");
            g.Form = Form.AlterEgo;
            g.Minions.Clear();
            g.EncounterDeck.Clear();
            g.EncounterDiscard.Clear();
            EncDeckCard(g, "01122"); EncDeckCard(g, "01122"); EncDeckCard(g, "01122");
            string deckBefore3 = DeckOrder(g);
            int minionsBefore3 = g.Minions.Count;
            promptsBefore = ui.Prompts.Count;

            g.ResolveEncounter(g.NewCard("01133"));

            Check(g.Minions.Count == minionsBefore3, "01133 — 후보가 없으면 하수인을 놓지 않는다");
            Check(g.Log.Any(l => l.Contains("찾지 못했습니다")), "01133 — 찾지 못했다고 알린다");
            Check(g.Log.Any(l => l.Contains("조우 덱을 섞습니다")), "01133 — 찾지 못해도 조우 덱을 섞는다");
            Check(ui.Prompts.Count == promptsBefore, "01133 — 후보가 없으면 선택 창을 띄우지 않는다");

            g.EncounterDeck.Clear();
            g.EncounterDiscard.Clear();
            int logBefore = g.Log.Count;
            g.ResolveEncounter(g.NewCard("01133"));
            Check(g.Log.Skip(logBefore).Any(l => l.Contains("조우 덱을 섞습니다")),
                "01133 — 조우 덱·버린 더미가 모두 비어도 예외 없이 섞기 로그를 남긴다");

            // ══════════════════════════════════════════ 4. 공격이 있었으면 탐색하지 않는다
            Section("v3.13.2 — 대혼란의 지배자들(01133) 공격이 있으면 탐색 없음 (4)");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "masters_of_evil", "spider-man");
            g.Form = Form.Hero;
            g.Minions.Clear();
            g.EncounterDeck.Clear();
            g.EncounterDiscard.Clear();
            EngagedMinion(g, "01129");
            EncDeckCard(g, "01122"); EncDeckCard(g, "01122"); EncDeckCard(g, "01122"); EncDeckCard(g, "01122");
            EncDiscardCard(g, "01131");
            string deckBefore4 = DeckOrder(g);
            int dmgBefore4 = g.Identity.Damage;
            promptsBefore = ui.Prompts.Count;
            ui.Chooser = p => 0;

            g.ResolveEncounter(g.NewCard("01133"));

            Check(g.Identity.Damage > dmgBefore4, "01133 — 히어로 형태면 하수인이 공격한다",
                $"{dmgBefore4} → {g.Identity.Damage}");
            Check(!g.Minions.Any(m => m.Def.Code == "01131") && g.EncounterDiscard.Any(c => c.Def.Code == "01131"),
                "01133 — 공격이 있었으면 탐색하지 않는다");
            Check(DeckOrder(g) == deckBefore4 && !g.Log.Any(l => l.Contains("조우 덱을 섞습니다")),
                "01133 — 공격이 있었으면 조우 덱을 섞지 않는다");

            // ══════════════════════════════════════════ 5. 기절한 하수인은 '공격'이 아니고, 소진한 하수인은 카드 효과 공격을 한다
            Section("v3.13.2 — 대혼란의 지배자들(01133) 기절·소진 하수인 (5)");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "masters_of_evil", "spider-man");
            g.Form = Form.Hero;
            g.Minions.Clear();
            g.EncounterDeck.Clear();
            g.EncounterDiscard.Clear();
            Card stunned = EngagedMinion(g, "01129");
            stunned.Status |= Status.Stunned;
            EncDiscardCard(g, "01131");
            dmgBefore4 = g.Identity.Damage;
            ui.Chooser = p => 0;

            g.ResolveEncounter(g.NewCard("01133"));

            Check(g.Identity.Damage == dmgBefore4 && !stunned.Stunned,
                "01133 — 기절한 하수인은 공격하지 않고 기절만 제거된다",
                $"{dmgBefore4} → {g.Identity.Damage}");
            Check(g.Minions.Any(m => m.Def.Code == "01131"),
                "01133 — 기절로 공격이 없었으면 대체 효과(탐색)를 해결한다",
                string.Join(",", g.Minions.Select(m => m.Def.Code)));

            g = NewSetup(ui, "rhino", Difficulty.Normal, "masters_of_evil", "spider-man");
            g.Form = Form.Hero;
            g.Minions.Clear();
            g.EncounterDeck.Clear();
            g.EncounterDiscard.Clear();
            Card tired = EngagedMinion(g, "01129");
            tired.Exhausted = true;
            EncDiscardCard(g, "01132");
            dmgBefore4 = g.Identity.Damage;
            ui.Chooser = p => 0;

            g.ResolveEncounter(g.NewCard("01133"));

            Check(g.Identity.Damage > dmgBefore4 && tired.Exhausted,
                "01133 — 소진한 하수인도 카드 효과 공격을 하고 소진은 유지된다",
                $"{dmgBefore4} → {g.Identity.Damage}");
            Check(!g.Minions.Any(m => m.Def.Code == "01132"), "01133 — 소진 공격이 있었으면 탐색하지 않는다");

            // ══════════════════════════════════════════ 6. 2인 — '교전 중인 히어로'를 공격한다
            Section("v3.13.2 — 대혼란의 지배자들(01133) 2인 교전 대상 (6)");
            var setup = new GameSetup("rhino", Difficulty.Normal, "masters_of_evil", "spider-man")
            { PlayerCount = 2, HeroKey2 = "captain-marvel" };
            g = new Game(ui, 77);
            g.NewGame(setup);
            g.Players[0].Form = Form.Hero;
            g.Players[1].Form = Form.Hero;
            g.Minions.Clear();
            g.EncounterDeck.Clear();
            g.EncounterDiscard.Clear();
            EngagedMinion(g, "01129", 1);       // 라디오액티브 맨 — 2P와 교전
            EncDiscardCard(g, "01131");
            int p1Dmg = g.Players[0].Identity.Damage;
            int p2Dmg = g.Players[1].Identity.Damage;
            promptsBefore = ui.Prompts.Count;
            ui.Chooser = p => 0;

            g.ResolveEncounter(g.NewCard("01133"));

            Check(g.LastDefenderPlayer == g.Players[1],
                "01133 — 2인: 하수인은 자기가 교전한 플레이어를 공격한다",
                g.LastDefenderPlayer == null ? "없음" : g.LastDefenderPlayer.Label);
            Check(g.Players[1].Identity.Damage > p2Dmg && g.Players[0].Identity.Damage == p1Dmg,
                "01133 — 2인: 공격은 교전한 2P에게만 들어간다",
                $"P1 {p1Dmg}→{g.Players[0].Identity.Damage} · P2 {p2Dmg}→{g.Players[1].Identity.Damage}");
            Check(!g.Minions.Any(m => m.Def.Code == "01131"),
                "01133 — 2인: 공격이 있었으므로 탐색하지 않는다");

            var setup2 = new GameSetup("rhino", Difficulty.Normal, "masters_of_evil", "spider-man")
            { PlayerCount = 2, HeroKey2 = "captain-marvel" };
            g = new Game(ui, 77);
            g.NewGame(setup2);
            g.Players[0].Form = Form.Hero;
            g.Players[1].Form = Form.AlterEgo;   // 교전한 2P가 일상 형태
            g.Minions.Clear();
            g.EncounterDeck.Clear();
            g.EncounterDiscard.Clear();
            EngagedMinion(g, "01130", 1);       // 휠윈드 — 2P와 교전
            EncDiscardCard(g, "01132");
            p1Dmg = g.Players[0].Identity.Damage;
            p2Dmg = g.Players[1].Identity.Damage;
            ui.Chooser = p => 0;

            g.ResolveEncounter(g.NewCard("01133"));

            Check(g.Players[0].Identity.Damage == p1Dmg && g.Players[1].Identity.Damage == p2Dmg,
                "01133 — 2인: 교전한 플레이어가 일상 형태면 그 하수인은 공격하지 않는다",
                $"P1 {p1Dmg}→{g.Players[0].Identity.Damage} · P2 {p2Dmg}→{g.Players[1].Identity.Damage}");
            Check(g.Minions.Any(m => m.Def.Code == "01132"),
                "01133 — 2인: 공격이 없었으므로 탐색한다(일상 형태 플레이어와 교전한 하수인은 암약도 하지 않는다)");
            Check(g.Log.Any(l => l.Contains("일상 형태")),
                "01133 — 2인: 일상 형태라 공격하지 않는다고 알린다");

            // ══════════════════════════════════════════ 7. 하수인 강제 반응(MinionAttack 경로)
            Section("v3.13.2 — 대혼란의 지배자들(01133) 하수인 공격 강제 반응 (7)");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "masters_of_evil", "spider-man");
            g.Form = Form.Hero;
            g.Minions.Clear();
            g.EncounterDeck.Clear();
            g.EncounterDiscard.Clear();
            EngagedMinion(g, "01129");                    // 라디오액티브 맨 — 공격 뒤 손패 1장 무작위 버림
            var handBefore = g.Hand.ToList();
            dmgBefore4 = g.Identity.Damage;
            ui.Chooser = p => p.Mode == ChoiceMode.Defense ? p.IndexOfTag("none") : 0;

            g.ResolveEncounter(g.NewCard("01133"));

            int lost = handBefore.Count(c => !g.Hand.Contains(c));
            Check(g.Identity.Damage > dmgBefore4,
                "01133 — 라디오액티브 맨의 공격이 실제로 들어간다(하수인 공격 경로)",
                $"{dmgBefore4} → {g.Identity.Damage}");
            Check(handBefore.Count > 0 && lost == 1,
                "01133 — 라디오액티브 맨(01129)의 공격 뒤 강제 반응으로 손패 1장을 무작위로 버린다",
                $"손패 {handBefore.Count}장 중 {lost}장 버림");
            Check(g.Log.Any(l => l.Contains("라디오액티브 맨: 손에서")),
                "01133 — 강제 반응 로그가 남는다");

            g = NewSetup(ui, "rhino", Difficulty.Normal, "masters_of_evil", "spider-man");
            g.Form = Form.Hero;
            g.Minions.Clear();
            g.EncounterDeck.Clear();
            g.EncounterDiscard.Clear();
            Card shark = EngagedMinion(g, "01131");       // 타이거 샤크 — 공격 뒤 강인함
            ui.Chooser = p => p.Mode == ChoiceMode.Defense ? p.IndexOfTag("none") : 0;

            g.ResolveEncounter(g.NewCard("01133"));

            Check(shark.Tough, "01133 — 타이거 샤크(01131)는 공격한 뒤 강인함을 얻는다(하수인 공격 경로)");

            // ══════════════════════════════════════════ 8. 01042 선조의 지혜 — 자기 자신 제외
            Section("v3.13.2 — 01042 선조의 지혜: 방금 플레이한 자기 자신 제외 (8)");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "black-panther");
            g.Form = Form.AlterEgo;
            g.Play.Clear();
            Card wisdom = GiveCard(g, "01042");   // 손패 정리 후 01042 + 자원 8장
            g.Discard.Clear();
            Card oldCopy = g.NewCard("01042");     // 이미 버린 더미에 있던 다른 사본
            oldCopy.Zone = Zone.Discard;
            g.Discard.Add(oldCopy);
            Card otherCard = g.NewCard("01083");
            otherCard.Zone = Zone.Discard;
            g.Discard.Add(otherCard);
            bool selfOffered = false;
            bool oldOffered = false;
            ui.Chooser = p =>
            {
                if (p.Title != "선조의 지혜") return 0;   // 방어 등 다른 창
                selfOffered = selfOffered || p.Options.Any(o => ReferenceEquals(o.Tag, wisdom));
                for (int i = 0; i < p.Options.Count; i++)
                    if (ReferenceEquals(p.Options[i].Tag, oldCopy)) { oldOffered = true; return i; }
                return -1;
            };

            g.PlayCard(wisdom);

            Check(!selfOffered, "01042 — 방금 플레이한 자기 자신은 덱으로 되돌릴 후보에 나오지 않는다");
            Check(oldOffered, "01042 — 이미 버린 더미에 있던 다른 사본은 후보에 나온다");
            Check(g.Deck.Contains(oldCopy), "01042 — 고른 다른 사본은 덱으로 돌아간다",
                string.Join(",", g.Deck.Select(d => d.Def.Code)));
            Check(g.Discard.Contains(wisdom), "01042 — 방금 쓴 카드 자신은 버린 더미에 남는다");

            // ══════════════════════════════════════════ 9. 클로 암약은 부스트 1장
            Section("v3.13.2 — 클로(01113) 암약·공격 부스트 장수 (9)");
            g = NewSetup(ui, "klaw", Difficulty.Normal, "masters_of_evil", "spider-man");
            g.Minions.Clear();
            g.EncounterDeck.Clear();
            for (int i = 0; i < 8; i++) EncDeckCard(g, "01122");   // 부스트 아이콘 0 · 추가 부스트 능력 없음
            g.Form = Form.AlterEgo;
            ui.Chooser = p => 0;
            int encA = g.EncounterDeck.Count;
            int boostsA = ui.Boosts.Count;

            g.VillainActivation();

            Check(g.EncounterDeck.Count == encA - 1 && ui.Boosts.Count - boostsA == 1,
                "01113 클로 — 암약할 때는 부스트 카드 1장만 받는다",
                $"조우 덱 {encA}→{g.EncounterDeck.Count} · 부스트 창 {ui.Boosts.Count - boostsA}회");

            g.Form = Form.Hero;
            for (int i = 0; i < 8; i++) EncDeckCard(g, "01122");
            ui.Chooser = p => p.Mode == ChoiceMode.Defense ? p.IndexOfTag("none") : 0;
            int encB = g.EncounterDeck.Count;
            int boostsB = ui.Boosts.Count;

            g.VillainActivation();

            Check(g.EncounterDeck.Count == encB - 2 && ui.Boosts.Count - boostsB == 2,
                "01113 클로 — 공격할 때는 부스트 카드 2장을 받는다",
                $"조우 덱 {encB}→{g.EncounterDeck.Count} · 부스트 창 {ui.Boosts.Count - boostsB}회");
        }
    }
}
