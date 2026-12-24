using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>v2.0 Phase 3 — 다인 카드 A(각 플레이어 59장) · B(각 히어로 4장) · C(다른 히어로 1장) · F(첫 번째 플레이어 15장).</summary>
    public static partial class Program
    {
        // ══════════════════════════════════════════════════════════ A. 각 플레이어 — 59장

        private static void DuoCardsA()
        {
            Section("P3 · A. 각 플레이어 (59장)");

            // 01067 마리아 힐 — 각 플레이어 1장
            {
                var ui = new StubUi(); Game g = NewDuo(ui); BothHeroes(g);
                Card ally = HandCardFor(g, g.Players[0], "01067");
                int h1 = g.Players[0].Hand.Count, h2 = g.Players[1].Hand.Count;
                using (g.As(g.Players[0])) g.PlayCard(ally);
                Dc("01067", g.Players[1].Hand.Count == h2 + 1 && g.Players[0].Hand.Count == h1 - 1,
                    "A-01067 마리아 힐 — 각 플레이어가 1장 (P2 +1)", $"P1 {h1}→{g.Players[0].Hand.Count}, P2 {h2}→{g.Players[1].Hand.Count}");
            }

            // 01137b · 01138a · 01139a — 각 플레이어 드론
            foreach (string code in new[] { "01137b", "01138a", "01139a" })
            {
                var ui = new StubUi(); Game g = NewDuo(ui);
                Card s = g.NewCard(code);
                g.DuoEachPlayerMainSchemeRevealed(s);
                Dc(code, g.Drones.Count == 2,
                    $"A-{code} {CardDatabase.Get(code).Ko} — 각 플레이어가 드론 1명씩", "drones=" + g.Drones.Count);
            }

            // 01138b NORAD 공격 (2B) — 각자 위협 2 또는 드론
            {
                var ui = new StubUi(); Game g = NewDuo(ui);
                g.MainScheme = g.NewCard("01138b");
                int before = g.Threat;
                ui.Chooser = p => 0;
                g.DuoVillainPhaseStepOne();
                Dc("01138b", g.Threat == before + 4,
                    "A-01138b NORAD 공격 (2B) — 각 플레이어가 위협 2씩", $"{before} → {g.Threat}");
            }

            // 01144a · b · c 안드로이드의 효율성 — 각 플레이어 드론 (v3.15.5 — 부스트 없는 중복 사본 01144 삭제)
            foreach (string code in new[] { "01144a", "01144b", "01144c" })
            {
                var ui = new StubUi(); Game g = NewDuo(ui);
                Card c = g.NewCard(code); c.Zone = Zone.EncounterDeck;
                g.ResolveEncounter(c);
                Dc(code, g.Drones.Count == 2,
                    $"A-{code} 안드로이드의 효율성 — 각 플레이어가 드론 1명씩", "drones=" + g.Drones.Count);
            }

            // 01148 드론 공장 — 각자 드론 + 드론 수만큼 위협
            {
                var ui = new StubUi(); Game g = NewDuo(ui);
                Card s = g.NewCard("01148"); s.Zone = Zone.EncounterDeck;
                g.PutSideScheme(s, "테스트");
                Dc("01148", g.Drones.Count == 2 && s.Threat == s.Def.BaseThreat + 2,
                    "A-01148 드론 공장 — 각자 드론 1명, 드론 수만큼 위협", $"drones={g.Drones.Count}, threat={s.Threat}");
            }

            // 01149 침투형 AI — 각자 덱 맨 위 3장
            {
                var ui = new StubUi(); Game g = NewDuo(ui);
                // [energy] 없는 카드로 채워 피해 반응이 덱 수에 끼지 않게 한다.
                foreach (PlayerState p in g.Players)
                {
                    p.Deck.Clear();
                    for (int i = 0; i < 10; i++) { Card f = g.NewCard("01090"); f.Zone = Zone.Deck; p.Deck.Add(f); }
                }
                Card s = g.NewCard("01149"); s.Zone = Zone.EncounterDeck;
                g.PutSideScheme(s, "테스트");
                Dc("01149", g.Players[0].Deck.Count == 7 && g.Players[1].Deck.Count == 7,
                    "A-01149 침투형 AI — 각 플레이어가 덱 맨 위 3장을 버린다",
                    $"P1 {g.Players[0].Deck.Count}, P2 {g.Players[1].Deck.Count}");
            }

            // 01151 습격 — 각자 위협 2 또는 피해 3
            {
                var ui = new StubUi(); Game g = NewDuo(ui); BothHeroes(g);
                // 코어 검수 — PlaceThreat 경유로 위협 방지 난입 창이 열리므로 난입은 거절한다.
                ui.Chooser = p => p.Mode == ChoiceMode.Interrupt ? -1 : 0;
                Card s = g.NewCard("01151"); s.Zone = Zone.EncounterDeck;
                g.PutSideScheme(s, "테스트");
                Dc("01151", s.Threat == s.Def.BaseThreat + 4,
                    "A-01151 습격 — 각 플레이어가 위협 2씩 추가", $"{s.Def.BaseThreat} → {s.Threat}");
            }

            // 01166 고속도로 강도 — 각자 손에서 1장을 이 음모에
            {
                var ui = new StubUi(); Game g = NewDuo(ui);
                Card s = g.NewCard("01166"); s.Zone = Zone.EncounterDeck;
                int h1 = g.Players[0].Hand.Count, h2 = g.Players[1].Hand.Count;
                g.PutSideScheme(s, "테스트");
                Dc("01166", g.Players[0].Hand.Count == h1 - 1 && g.Players[1].Hand.Count == h2 - 1 && s.Attachments.Count == 2,
                    "A-01166 고속도로 강도 — 각 플레이어가 손에서 1장씩",
                    $"P1 {h1}→{g.Players[0].Hand.Count}, P2 {h2}→{g.Players[1].Hand.Count}, attach={s.Attachments.Count}");
            }

            // 01169 벌처의 계획 — 각자 무작위 1장, 서로 다른 자원 종류만큼 위협
            {
                var ui = new StubUi(); Game g = NewDuo(ui);
                requireFiller(g, g.Players[0], 2); requireFiller(g, g.Players[1], 2);
                int h1 = g.Players[0].Hand.Count, h2 = g.Players[1].Hand.Count;
                Card c = g.NewCard("01169"); c.Zone = Zone.EncounterDeck;
                g.ResolveEncounter(c);
                Dc("01169", g.Players[0].Hand.Count == h1 - 1 && g.Players[1].Hand.Count == h2 - 1,
                    "A-01169 벌처의 계획 — 각 플레이어가 손에서 1장씩 버린다",
                    $"P1 {h1}→{g.Players[0].Hand.Count}, P2 {h2}→{g.Players[1].Hand.Count}");
            }

            // 01174 전자기 반동 — 각자 덱 맨 위 5장
            {
                var ui = new StubUi(); Game g = NewDuo(ui); BothHeroes(g);
                FillDeck(g, g.Players[0], 10); FillDeck(g, g.Players[1], 10);
                // FillDeck 채움 카드(01088 에너지 [energy]x2) 그대로면 버린 5장 = 피해 10이라
                // 스파이더맨이 격파돼 덱이 정리된다 — 버린 장수만 보려고 [mental] 카드로 바꾼다.
                foreach (PlayerState pl in g.Players)
                    for (int i = 0; i < pl.Deck.Count; i++)
                    {
                        pl.Deck[i] = g.NewCard("01089");
                        pl.Deck[i].Zone = Zone.Deck;
                    }
                Card c = g.NewCard("01174"); c.Zone = Zone.EncounterDeck;
                g.ResolveEncounter(c);
                Dc("01174", g.Players[0].Deck.Count == 5 && g.Players[1].Deck.Count == 5,
                    "A-01174 전자기 반동 — 각 플레이어가 덱 맨 위 5장을 버린다",
                    $"P1 {g.Players[0].Deck.Count}, P2 {g.Players[1].Deck.Count}");
            }

            // 02001b · 02002b · 02003b 그린 고블린 — 각 플레이어 피해
            foreach (string code in new[] { "02001b", "02002b", "02003b" })
            {
                var ui = new StubUi(); Game g = NewDuo(ui); BothHeroes(g);
                g.Villain = g.NewCard(code);
                int d1 = g.Players[0].Identity.Damage, d2 = g.Players[1].Identity.Damage;
                ui.Chooser = p => 0;   // 간접 피해는 아이덴티티부터
                g.OnVillainRevealed(null);
                Dc(code, g.Players[0].Identity.Damage > d1 && g.Players[1].Identity.Damage > d2,
                    $"A-{code} {CardDatabase.Get(code).Ko} — 각 플레이어가 피해를 받는다",
                    $"P1 {d1}→{g.Players[0].Identity.Damage}, P2 {d2}→{g.Players[1].Identity.Damage}");
            }

            // 02004 · 02004b 적대적 인수 — 완료 시 각자 덱 버리기
            foreach (string code in new[] { "02004", "02004b" })
            {
                var ui = new StubUi(); Game g = NewDuo(ui, "risky_business", Difficulty.Normal, "goblin_gimmicks", "spider-man", "captain-marvel");
                Card env = g.Play.FirstOrDefault(x => x.Def.Code == "02006a");
                if (env != null) env.Counters = 2;
                FillDeck(g, g.Players[0], 10); FillDeck(g, g.Players[1], 10);
                g.DuoEachPlayerMainSchemeCompleted(code);
                // 완료 시 먼저 플레이어당 악명 1개(총 2+2=4)를 놓고, 그 수만큼 각자 버린다.
                Dc(code, g.Players[0].Deck.Count == 6 && g.Players[1].Deck.Count == 6,
                    $"A-{code} 적대적 인수 — 악명을 놓고 그 총수만큼 각 플레이어의 덱을 버린다",
                    $"P1 {g.Players[0].Deck.Count}, P2 {g.Players[1].Deck.Count}");
            }

            // 02006a 범죄 조직 — 셋업 악명 4 (H 에서도 같은 검사를 한다)
            {
                var ui = new StubUi(); Game g = NewDuo(ui, "risky_business", Difficulty.Normal, "goblin_gimmicks", "spider-man", "captain-marvel");
                Card env = g.Play.FirstOrDefault(x => x.Def.Code == "02006a");
                Dc("02006a", env != null && env.Counters == 4,
                    "A-02006a 범죄 조직 — 각 플레이어 악명 2씩 (총 4)", env != null ? env.Counters.ToString() : "none");
            }

            // 02015 · 02016 그린 고블린 (뮤타젠) — 각자 조우 카드 2/3장
            foreach (string code in new[] { "02015", "02016" })
            {
                var ui = new StubUi(); Game g = NewDuo(ui); BothHeroes(g);
                g.Villain = g.NewCard(code);
                int n = code == "02016" ? 3 : 2;
                ui.Chooser = p => p.Cancelable ? -1 : 0;
                g.OnVillainRevealed(null);
                // "Deal" — 즉시 공개가 아니라 각 플레이어가 뒷면으로 받는다.
                Dc(code, g.Players[0].FacedownEncounters.Count == n && g.Players[1].FacedownEncounters.Count == n,
                    $"A-{code} {CardDatabase.Get(code).Ko} — 각 플레이어에게 뒷면 조우 카드 {n}장",
                    $"P1 {g.Players[0].FacedownEncounters.Count}, P2 {g.Players[1].FacedownEncounters.Count}");
            }

            // 02017 · 02017b 뮤타젠 방출 — 완료 시 고블린과 교전 중이 아닌 각 플레이어가 3장
            foreach (string code in new[] { "02017", "02017b" })
            {
                var ui = new StubUi(); Game g = NewDuo(ui); BothHeroes(g);
                SetDuoEncounterDeck(g, "01088", "01088", "01088", "01088", "01088", "01088", "01088");
                int before = g.EncounterDeck.Count;
                ui.Chooser = p => 0;
                g.DuoEachPlayerMainSchemeCompleted(code);
                Dc(code, before - g.EncounterDeck.Count >= 6,
                    $"A-{code} 뮤타젠 방출 — 교전 중이 아닌 각 플레이어가 조우 덱 3장",
                    $"encounter deck {before}→{g.EncounterDeck.Count}");
            }

            // 02017a 뮤타젠 방출 (1A) — 셋업: 각 플레이어와 교전하는 고블린 노예
            {
                var ui = new StubUi();
                Game g = NewDuo(ui, "mutagen_formula", Difficulty.Normal, "goblin_gimmicks", "spider-man", "captain-marvel");
                int e1 = g.Minions.Count(m => m.EngagedWith == g.Players[0]);
                int e2 = g.Minions.Count(m => m.EngagedWith == g.Players[1]);
                Dc("02017a", e1 >= 1 && e2 >= 1, "A-02017a 뮤타젠 방출 (1A) — 셋업에서 각 플레이어와 교전", $"P1 {e1}, P2 {e2}");
            }

            // 02028 압도 — 격파 시 각자 조우 덱 2장
            {
                var ui = new StubUi(); Game g = NewDuo(ui); BothHeroes(g);
                Card s = g.NewCard("02028"); s.Zone = Zone.Play; s.Threat = 0;
                g.SideSchemes.Add(s);
                int before = g.EncounterDeck.Count;
                ui.Chooser = p => 0;
                g.RemoveThreat(s, 5, "테스트", ThreatRemovalSource.HeroThwart);
                Dc("02028", before - g.EncounterDeck.Count >= 4,
                    "A-02028 압도 — 각 플레이어가 조우 덱 2장씩", $"deck {before}→{g.EncounterDeck.Count}");
            }

            // 02041 전력 흡수 — 격파 시 각자 자원 카드 버리기
            {
                var ui = new StubUi(); Game g = NewDuo(ui); BothHeroes(g);
                requireFiller(g, g.Players[0], 3); requireFiller(g, g.Players[1], 3);
                SetDuoEncounterDeck(g, "01103", "01103");   // 부스트 2씩
                Card s = g.NewCard("02041"); s.Zone = Zone.Play; s.Threat = 0;
                g.SideSchemes.Add(s);
                int h1 = g.Players[0].Hand.Count, h2 = g.Players[1].Hand.Count;
                ui.Chooser = p => 0;
                g.RemoveThreat(s, 5, "테스트", ThreatRemovalSource.HeroThwart);
                Dc("02041", g.Players[0].Hand.Count < h1 && g.Players[1].Hand.Count < h2,
                    "A-02041 전력 흡수 — 각 플레이어가 자기 손에서 자원을 버린다",
                    $"P1 {h1}→{g.Players[0].Hand.Count}, P2 {h2}→{g.Players[1].Hand.Count}");
            }

            // 02046 방해 공작 — 각자 자원 또는 위협 2 (자원이 없으면 위협)
            //  시작 위협 1[per_hero] (2인: 1×2=2) + 각 플레이어 위협 2씩(4) → 총 6.
            //  (인당 시작 위협 수정으로 기대값 갱신)
            {
                var ui = new StubUi(); Game g = NewDuo(ui); BothHeroes(g);
                ClearHand(g, g.Players[0]); ClearHand(g, g.Players[1]);
                Card s = g.NewCard("02046"); s.Zone = Zone.EncounterDeck;
                g.PutSideScheme(s, "테스트");
                Dc("02046", s.Threat == s.Def.BaseThreat * 2 + 4,
                    "A-02046 방해 공작 — 시작 1[per_hero], 자원이 없으면 각 플레이어가 위협 2씩 (2인 총 6)",
                    $"{s.Def.BaseThreat} → {s.Threat}");
            }

            // 03027 암살조 — 플레이어 순서로 각자 조우 덱 1장
            {
                var ui = new StubUi(); Game g = NewDuo(ui); BothHeroes(g);
                Card s = g.NewCard("03027"); s.Zone = Zone.EncounterDeck;
                int before = g.EncounterDeck.Count;
                g.PutSideScheme(s, "테스트");
                Dc("03027", before - g.EncounterDeck.Count == 2,
                    "A-03027 암살조 — 각 플레이어가 조우 덱 1장씩", $"deck {before}→{g.EncounterDeck.Count}");
            }

            // 03030 · 04057 · 04147 하이드라 만세! — 공격받지 않은 각 플레이어가 하이드라 하수인과 교전
            foreach (string code in new[] { "03030", "04057", "04147" })
            {
                var ui = new StubUi(); Game g = NewDuo(ui); BothHeroes(g);
                g.Minions.Clear();
                int before = g.Minions.Count;
                // v3.15.19 — 조우 덱·버린 더미에서 [[하이드라]] 하수인을 찾아 놓는다(없으면 만들지 않는다).
                for (int i = 0; i < 2; i++) { Card h = g.NewCard("03029"); h.Zone = Zone.EncounterDeck; g.EncounterDeck.Add(h); }
                Card c = g.NewCard(code); c.Zone = Zone.EncounterDeck;
                ui.Chooser = p => 0;
                g.ResolveEncounter(c);
                Dc(code, g.Minions.Count == before + 2,
                    $"A-{code} 하이드라 만세! — 공격받지 않은 각 플레이어가 하이드라 하수인 1장",
                    $"minions {before}→{g.Minions.Count}");
            }

            // 04077 업소빙 맨 (II) — 초흡수 능력이 있으면 각자 1장
            {
                var ui = new StubUi(); Game g = NewDuo(ui); BothHeroes(g);
                Card super = g.NewCard("04092"); super.Zone = Zone.Play;
                g.SideSchemes.Add(super);
                g.Villain = g.NewCard("04077");
                ui.Chooser = p => p.Cancelable ? -1 : 0;
                g.OnVillainRevealed(null);
                // v3.15.24 — 원문 "deal"이라 즉시 공개가 아니라 뒷면으로 받는다.
                int dealt = g.Players.Sum(pl => pl.FacedownEncounters.Count);
                Dc("04077", dealt == 2,
                    "A-04077 업소빙 맨 (II) — 각 플레이어에게 뒷면 조우 카드 1장", "dealt=" + dealt);
            }

            // 04091 눈사태! — 각자 자원 또는 간접 피해 (자원이 없으면 피해)
            {
                var ui = new StubUi(); Game g = NewDuo(ui); BothHeroes(g);
                ClearHand(g, g.Players[0]); ClearHand(g, g.Players[1]);
                Card s = g.NewCard("04091"); s.Zone = Zone.EncounterDeck;
                ui.Chooser = p => p.Mode == ChoiceMode.TargetCharacter ? 0 : 1;   // 간접 피해 → 대상은 아이덴티티
                g.PutSideScheme(s, "테스트");
                Dc("04091", g.Players[0].Identity.Damage >= 2 && g.Players[1].Identity.Damage >= 2,
                    "A-04091 눈사태! — 각 플레이어가 간접 피해 2",
                    $"P1 {g.Players[0].Identity.Damage}, P2 {g.Players[1].Identity.Damage}");
            }

            // 04094 · 04095 · 04126 · 04127 — 각 플레이어에게 조우 카드 1장
            foreach (string code in new[] { "04094", "04095", "04126", "04127" })
            {
                var ui = new StubUi(); Game g = NewDuo(ui); BothHeroes(g);
                g.Villain = g.NewCard(code);
                ui.Chooser = p => p.Cancelable ? -1 : 0;
                g.OnVillainRevealed(null);
                // 쇄도 확정 — "준다(deal)"는 뒷면으로 받고 즉시 공개하지 않는다.
                int dealt = g.Players.Sum(pl => pl.FacedownEncounters.Count);
                Dc(code, dealt == 2,
                    $"A-{code} {CardDatabase.Get(code).Ko} — 각 플레이어에게 뒷면 조우 카드 1장",
                    "dealt=" + dealt);
            }

            // 04096 · 04096b 히어로 사냥 — 히어로 형태인 각 플레이어가 위협 1 또는 피해 1
            foreach (string code in new[] { "04096", "04096b" })
            {
                var ui = new StubUi(); Game g = NewDuo(ui); BothHeroes(g);
                g.MainScheme = g.NewCard(code);
                int before = g.Threat;
                ui.Chooser = p => p.Cancelable ? -1 : 0;
                g.DuoVillainPhaseStepOne();
                // 04096b(1A면)는 다인 목록 밖이라 커버리지에 넣지 않는다.
                if (code == "04096") Dc(code, g.Threat == before + 2,
                    $"A-{code} 히어로 사냥 — 히어로 형태인 각 플레이어가 위협 1씩",
                    $"{before} → {g.Threat}");
                else Check(g.Threat == before + 2,
                    $"A-{code} 히어로 사냥 — 히어로 형태인 각 플레이어가 위협 1씩",
                    $"{before} → {g.Threat}, forms {g.Players[0].Form}/{g.Players[1].Form}, log={string.Join(" | ", g.Log.Skip(Math.Max(0, g.Log.Count - 4)))}");
            }

            // 04106 하이드라에게 쫓기다 — 히어로 형태인 각 플레이어 피해 1 + 1장 버리기
            {
                var ui = new StubUi(); Game g = NewDuo(ui); BothHeroes(g);
                requireFiller(g, g.Players[0], 2); requireFiller(g, g.Players[1], 2);
                int d1 = g.Players[0].Identity.Damage, d2 = g.Players[1].Identity.Damage;
                Card c = g.NewCard("04106"); c.Zone = Zone.EncounterDeck;
                g.ResolveEncounter(c);
                Dc("04106", g.Players[0].Identity.Damage >= d1 + 1 && g.Players[1].Identity.Damage >= d2 + 1,
                    "A-04106 하이드라에게 쫓기다 — 히어로인 각 플레이어가 피해 1",
                    $"P1 {d1}→{g.Players[0].Identity.Damage}, P2 {d2}→{g.Players[1].Identity.Damage}");
            }

            // 04111 졸라 (III) — 각자 하수인 1장을 찾아 공개
            {
                var ui = new StubUi(); Game g = NewDuo(ui); BothHeroes(g);
                g.Villain = g.NewCard("04111");
                g.Minions.Clear();
                ui.Chooser = p => 0;
                g.OnVillainRevealed(null);
                Dc("04111", g.Minions.Count >= 2, "A-04111 졸라 (III) — 각 플레이어가 하수인을 찾아 공개", "minions=" + g.Minions.Count);
            }

            // 04112 · 04112b · 04113 · 04113b 졸라 — 실험 카운터, 3개면 첫 번째 플레이어와 교전
            foreach (string code in new[] { "04112", "04112b", "04113", "04113b" })
            {
                var ui = new StubUi(); Game g = NewDuo(ui); BothHeroes(g);
                g.MainScheme = g.NewCard(code);
                g.MainScheme.Counters = 2;
                SetDuoEncounterDeck(g, "02024");   // 고블린 노예(하수인)
                g.FirstPlayerIndex = 1;
                ui.Chooser = p => 0;
                g.DuoVillainPhaseStepOne();
                bool engagedWithFirst = g.Minions.Any(m => m.EngagedWith == g.Players[1]);
                Dc(code, engagedWithFirst && g.MainScheme.Counters == 0,
                    $"A-{code} {CardDatabase.Get(code).Ko} — 실험 3개 → 첫 번째 플레이어와 교전",
                    $"engaged={engagedWithFirst}, counters={g.MainScheme.Counters}");
            }

            // 04122 하이드라 감옥 — 각자 영웅 전용 동료 1장을 아래에
            {
                var ui = new StubUi(); Game g = NewDuo(ui);
                // 각 플레이어 덱에 영웅 전용 동료가 있도록
                Card a1 = g.NewCard("01002"); a1.Zone = Zone.Deck; g.Players[0].Deck.Insert(0, a1);
                Card a2 = g.NewCard("01011"); a2.Zone = Zone.Deck; g.Players[1].Deck.Insert(0, a2);
                Card s = g.NewCard("04122"); s.Zone = Zone.EncounterDeck;
                g.PutSideScheme(s, "테스트");
                Dc("04122", s.Attachments.Count >= 2,
                    "A-04122 하이드라 감옥 — 각 플레이어의 영웅 전용 동료를 아래에", "attached=" + s.Attachments.Count);
            }

            // 04142 과거 말살 — 격파 시 각자 버린 더미에서 최대 3장
            {
                var ui = new StubUi(); Game g = NewDuo(ui); BothHeroes(g);
                FillDeck(g, g.Players[0], 5); FillDeck(g, g.Players[1], 5);
                for (int i = 0; i < 3; i++)
                {
                    Card c1 = g.NewCard("01088"); c1.Zone = Zone.Discard; g.Players[0].Discard.Add(c1);
                    Card c2 = g.NewCard("01088"); c2.Zone = Zone.Discard; g.Players[1].Discard.Add(c2);
                }
                Card s = g.NewCard("04142"); s.Zone = Zone.Play; s.Threat = 0;
                g.SideSchemes.Add(s);
                ui.Chooser = p => 0;
                g.RemoveThreat(s, 5, "테스트", ThreatRemovalSource.HeroThwart);
                Dc("04142", g.Players[0].Deck.Count == 8 && g.Players[1].Deck.Count == 8,
                    "A-04142 과거 말살 — 각 플레이어가 버린 더미 3장을 덱에 섞는다",
                    $"P1 {g.Players[0].Deck.Count}, P2 {g.Players[1].Deck.Count}");
            }

            // 04144 대혼란 — 각자 덱 맨 위 5장, 서로 다른 자원 종류당 위협
            {
                var ui = new StubUi(); Game g = NewDuo(ui);
                FillDeck(g, g.Players[0], 10); FillDeck(g, g.Players[1], 10);
                Card s = g.NewCard("04144"); s.Zone = Zone.EncounterDeck;
                g.PutSideScheme(s, "테스트");
                Dc("04144", g.Players[0].Deck.Count == 5 && g.Players[1].Deck.Count == 5 && s.Threat > s.Def.BaseThreat,
                    "A-04144 대혼란 — 각 플레이어가 덱 맨 위 5장", $"P1 {g.Players[0].Deck.Count}, P2 {g.Players[1].Deck.Count}, threat {s.Threat}");
            }

            // 04154 하이드라 순찰 — 격파 시 각자 하이드라 하수인
            {
                var ui = new StubUi(); Game g = NewDuo(ui); BothHeroes(g);
                g.Minions.Clear();
                SetDuoEncounterDeck(g, "04152", "04153");
                Card s = g.NewCard("04154"); s.Zone = Zone.Play; s.Threat = 0;
                g.SideSchemes.Add(s);
                ui.Chooser = p => 0;
                g.RemoveThreat(s, 5, "테스트", ThreatRemovalSource.HeroThwart);
                Dc("04154", g.Minions.Count >= 1, "A-04154 하이드라 순찰 — 각자 하이드라 하수인", "minions=" + g.Minions.Count);
            }

            // 05026 제너레이션 와이? — 동료·페르소나 수만큼 각자 덱 버리기
            {
                var ui = new StubUi(); Game g = NewDuo(ui);
                PutPlayFor(g, g.Players[0], "01002");
                FillDeck(g, g.Players[0], 10); FillDeck(g, g.Players[1], 10);
                Card s = g.NewCard("05026"); s.Zone = Zone.EncounterDeck;
                g.PutSideScheme(s, "테스트");
                Dc("05026", g.Players[0].Deck.Count == 9 && g.Players[1].Deck.Count == 9,
                    "A-05026 제너레이션 와이? — 동료 1명 → 각 플레이어 1장",
                    $"P1 {g.Players[0].Deck.Count}, P2 {g.Players[1].Deck.Count}");
            }

            // 07034 · 07048 렉킹 크루 부가 음모 — 강타자: 각 플레이어
            {
                var ui = new StubUi();
                Game g = NewDuo(ui, "wrecking_crew", Difficulty.Normal, "bomb_scare", "spider-man", "captain-marvel");
                // 07034: 비용이 가장 높은 업그레이드/서포트
                Card up1 = PutPlayFor(g, g.Players[0], "01039");
                Card up2 = PutPlayFor(g, g.Players[1], "01039");
                Card s = g.CrewSchemes.FirstOrDefault(x => x.Def.Code == "07034");
                if (s != null)
                {
                    int idx = g.CrewSchemeIndex(s);
                    s.Threat = 9;
                    ui.Chooser = p => 0;
                    g.AddCrewThreat(idx, 1, "테스트");
                }
                Dc("07034", s != null && !g.Players[0].Play.Contains(up1) && !g.Players[1].Play.Contains(up2),
                    "A-07034 쌓아 올려라! — 강타자: 각 플레이어가 가장 비싼 업그레이드/서포트를 버린다",
                    s == null ? "scheme none" : $"P1 {g.Players[0].Play.Count}, P2 {g.Players[1].Play.Count}");
            }
            {
                var ui = new StubUi();
                Game g = NewDuo(ui, "wrecking_crew", Difficulty.Normal, "bomb_scare", "spider-man", "captain-marvel");
                FillDeck(g, g.Players[0], 12); FillDeck(g, g.Players[1], 12);
                Card s = g.CrewSchemes.FirstOrDefault(x => x.Def.Code == "07048");
                if (s != null)
                {
                    int idx = g.CrewSchemeIndex(s);
                    s.Threat = 9;
                    ui.Chooser = p => 0;
                    g.AddCrewThreat(idx, 1, "테스트");
                }
                Dc("07048", s != null && g.Players[0].Deck.Count == 2 && g.Players[1].Deck.Count == 2,
                    "A-07048 길을 치워라 — 강타자: 각 플레이어가 덱 맨 위 10장을 버린다",
                    s == null ? "scheme none" : $"P1 {g.Players[0].Deck.Count}, P2 {g.Players[1].Deck.Count}");
            }

            // 11007 · 11007a · 11008a · 11013 캉
            foreach (string code in new[] { "11007", "11007a" })
            {
                var ui = new StubUi(); Game g = NewDuo(ui, "kang", Difficulty.Normal, "temporal", "spider-man", "captain-marvel"); BothHeroes(g);
                ui.Chooser = p => p.Cancelable ? -1 : 0;
                foreach (var pl in g.Players) pl.FacedownEncounters.Clear();
                g.V192KangRevealMainScheme1B();
                int reveals = g.Players.Sum(pl => pl.FacedownEncounters.Count);
                Dc(code, reveals == 2,
                    $"A-{code} {CardDatabase.Get(code).Ko} — 각 플레이어에게 조우 카드 1장",
                    "reveals=" + reveals);
            }
            {
                var ui = new StubUi(); Game g = NewDuo(ui);
                Card s = g.NewCard("01109"); s.Zone = Zone.Play; s.Threat = 1;
                g.SideSchemes.Add(s);
                g.DuoEachPlayerMainSchemeRevealed(g.NewCard("11008a"));
                Dc("11008a", !g.SideSchemes.Any(x => x.Def.Code == "01109"),
                    "A-11008a 시간의 지배자 (2A) — 부가 음모를 모두 버리고 각 플레이어가 3A 공개", "sideSchemes=" + g.SideSchemes.Count);
            }
            {
                var ui = new StubUi(); Game g = NewDuo(ui); BothHeroes(g);
                g.Minions.Clear();
                ui.Chooser = p => 0;
                g.DuoEachPlayerMainSchemeRevealed(g.NewCard("11013"));
                Dc("11013", g.Minions.Count >= 2,
                    "A-11013 캉의 분노 (4B) — 각 플레이어가 자기 네메시스 하수인을 소환", "minions=" + g.Minions.Count);
            }

            // 11022 오염된 시간의 흐름 — 각자 무작위 버리기 또는 위협 2
            {
                var ui = new StubUi(); Game g = NewDuo(ui);
                ClearHand(g, g.Players[0]); ClearHand(g, g.Players[1]);
                Card s = g.NewCard("11022"); s.Zone = Zone.EncounterDeck;
                ui.Chooser = p => 0;   // 손이 비면 위협으로 떨어진다
                g.PutSideScheme(s, "테스트");
                Dc("11022", s.Threat == s.Def.BaseThreat + 4,
                    "A-11022 오염된 시간의 흐름 — 손이 비면 각 플레이어가 위협 2씩", $"{s.Def.BaseThreat} → {s.Threat}");
            }

            // 11028 시간 여행 전술 — 각자 의무 1장당 간접 피해 1
            {
                var ui = new StubUi(); Game g = NewDuo(ui); BothHeroes(g);
                Card ob1 = g.NewCard(g.Players[0].HeroDeck.Obligation); ob1.Zone = Zone.Play; g.Players[0].Play.Add(ob1);
                Card ob2 = g.NewCard(g.Players[1].HeroDeck.Obligation); ob2.Zone = Zone.Play; g.Players[1].Play.Add(ob2);
                int d1 = g.Players[0].Identity.Damage, d2 = g.Players[1].Identity.Damage;
                ui.Chooser = p => 0;
                Card c = g.NewCard("11028"); c.Zone = Zone.EncounterDeck;
                g.ResolveEncounter(c);
                Dc("11028", g.Players[0].Identity.Damage > d1 && g.Players[1].Identity.Damage > d2,
                    "A-11028 시간 여행 전술 — 각 플레이어가 의무 1장당 간접 피해 1",
                    $"P1 {d1}→{g.Players[0].Identity.Damage}, P2 {d2}→{g.Players[1].Identity.Damage}");
            }

            // 11029 과거의 음모 — 각자 서로 다른 의무를 찾아 공개
            {
                var ui = new StubUi(); Game g = NewDuo(ui); BothHeroes(g);
                Card c = g.NewCard("11029"); c.Zone = Zone.EncounterDeck;
                ui.Chooser = p => 0;
                int before = g.EncounterDiscard.Count + g.SideSchemes.Count + g.Minions.Count;
                g.ResolveEncounter(c);
                Dc("11029", g.Log.Any(l => l.Contains("과거의 음모")),
                    "A-11029 과거의 음모 — 각 플레이어가 의무 카드를 찾아 공개한다",
                    string.Join(" / ", g.Log.Where(l => l.Contains("과거의 음모")).Take(3)));
            }

            // 14026 아발란체 — 각자 간접 피해 2 또는 아이덴티티 소진
            {
                var ui = new StubUi(); Game g = NewDuo(ui); BothHeroes(g);
                Card m = g.NewCard("14026"); m.Zone = Zone.Play;
                ui.Chooser = p => p.PreviewCode == "14026" ? 1 : 0;   // 소진을 고른다
                g.PutMinion(m);
                Dc("14026", g.Players[0].Identity.Exhausted && g.Players[1].Identity.Exhausted,
                    "A-14026 아발란체 — 각 플레이어가 간접 피해 2 또는 아이덴티티 소진",
                    $"P1 exh={g.Players[0].Identity.Exhausted}, P2 exh={g.Players[1].Identity.Exhausted}");
            }
        }

        /// <summary>손패를 자원 카드로 채운다(손패에서 버리는 효과 검사용).</summary>
        private static void requireFiller(Game g, PlayerState p, int n)
        {
            for (int i = 0; i < n; i++) PutHandFor(g, p, "01088");
        }

        // ══════════════════════════════════════════════════════════ B · C · F

        private static void DuoCardsBCF()
        {
            Section("P3 · B·C·F. 각 히어로 · 다른 히어로 · 첫 번째 플레이어");

            // B-01096 라이노 (III) — 각 히어로 기절
            {
                var ui = new StubUi(); Game g = NewDuo(ui); BothHeroes(g);
                g.Villain = g.NewCard("01096");
                ui.Chooser = p => 0;
                g.OnVillainRevealed(null);
                Dc("01096", g.Players[0].Identity.Stunned && g.Players[1].Identity.Stunned,
                    "B-01096 라이노 (III) — 각 히어로를 기절시킨다",
                    $"P1 {g.Players[0].Identity.Stunned}, P2 {g.Players[1].Identity.Stunned}");
            }

            // B-01103 쇼커 — 각 히어로에게 피해 1
            {
                var ui = new StubUi(); Game g = NewDuo(ui); BothHeroes(g);
                Card m = g.NewCard("01103"); m.Zone = Zone.Play;
                int d1 = g.Players[0].Identity.Damage, d2 = g.Players[1].Identity.Damage;
                g.PutMinion(m);
                Dc("01103", g.Players[0].Identity.Damage == d1 + 1 && g.Players[1].Identity.Damage == d2 + 1,
                    "B-01103 쇼커 — 각 히어로에게 피해 1",
                    $"P1 {d1}→{g.Players[0].Identity.Damage}, P2 {d2}→{g.Players[1].Identity.Damage}");
            }

            // B · C-01130 휠윈드 — 당신을 공격할 때 다른 각 히어로에게도
            {
                var ui = new StubUi(); Game g = NewDuo(ui); BothHeroes(g);
                Card ww = g.NewCard("01130"); ww.Zone = Zone.Play; ww.MaxHp = 6;
                using (g.As(g.Players[0])) g.PutMinion(ww);
                int d1 = g.Players[0].Identity.Damage, d2 = g.Players[1].Identity.Damage;
                ui.Chooser = p => p.Cancelable ? -1 : 0;   // 방어하지 않는다
                using (g.As(g.Players[0])) g.MinionAttack(ww);
                Dc("01130", g.Players[0].Identity.Damage > d1 && g.Players[1].Identity.Damage > d2,
                    "B·C-01130 휠윈드 — 다른 히어로에게도 공격을 처리한다",
                    $"P1 {d1}→{g.Players[0].Identity.Damage}, P2 {d2}→{g.Players[1].Identity.Damage}");
            }

            // B-13027 어머니의 명령 — 각 히어로의 기본 공격에 추가 자원
            {
                var ui = new StubUi(); Game g = NewDuo(ui); BothHeroes(g);
                Card s = g.NewCard("13027"); s.Zone = Zone.Play;
                g.SideSchemes.Add(s);
                bool p1paid, p2paid;
                int p1pays = ui.Pays.Count;
                using (g.As(g.Players[0])) p1paid = g.V192PayMothersOrders();
                int afterP1 = ui.Pays.Count;
                using (g.As(g.Players[1])) p2paid = g.V192PayMothersOrders();
                Dc("13027", p1paid && p2paid && afterP1 > p1pays && ui.Pays.Count > afterP1,
                    "B-13027 어머니의 명령 — 각 히어로가 기본 공격에 자원 1을 낸다",
                    $"P1 {p1paid}/{p1pays}→{afterP1}, P2 {p2paid}/{afterP1}→{ui.Pays.Count}");
            }

            // F-01116b · 01117a — 첫 번째 플레이어와 교전
            foreach (string code in new[] { "01116b", "01117a" })
            {
                var ui = new StubUi(); Game g = NewDuo(ui);
                g.FirstPlayerIndex = 1;
                SetDuoEncounterDeck(g, "02024");
                ui.Chooser = p => 0;
                g.DuoEachPlayerMainSchemeRevealed(g.NewCard(code));
                Dc(code, g.Minions.Any(m => m.EngagedWith == g.Players[1]),
                    $"F-{code} {CardDatabase.Get(code).Ko} — 하수인이 첫 번째 플레이어와 교전",
                    string.Join(",", g.Minions.Select(m => m.Def.Code + "@" + (m.EngagedWith != null ? m.EngagedWith.Index : -1))));
            }

            // F-01128 악의 지배자들 — 첫 번째 플레이어와 교전
            {
                var ui = new StubUi(); Game g = NewDuo(ui);
                g.FirstPlayerIndex = 1;
                SetDuoEncounterDeck(g, "01129");
                Card s = g.NewCard("01128"); s.Zone = Zone.EncounterDeck;
                g.PutSideScheme(s, "테스트");
                Dc("01128", g.Minions.Any(m => m.EngagedWith == g.Players[1]),
                    "F-01128 악의 지배자들 — 하수인이 첫 번째 플레이어와 교전",
                    string.Join(",", g.Minions.Select(m => m.Def.Code + "@" + (m.EngagedWith != null ? m.EngagedWith.Index : -1))));
            }

            // F-01150 울트론의 명령 — 첫 번째 플레이어가 2장
            {
                var ui = new StubUi(); Game g = NewDuo(ui);
                g.FirstPlayerIndex = 1;
                Card s = g.NewCard("01150"); s.Zone = Zone.EncounterDeck;
                g.PutSideScheme(s, "테스트");
                int a = g.Drones.Count(m => m.EngagedWith == g.Players[0]);
                int b = g.Drones.Count(m => m.EngagedWith == g.Players[1]);
                Dc("01150", b == 2 && a == 0, "F-01150 울트론의 명령 — 첫 번째 플레이어가 드론 2명", $"P1 {a}, P2 {b}");
            }

            // F-04123 실험체 / 04130 잠자는 자 / 04135 뒤틀린 현실 / 04140 깨어난 잠자는 자
            {
                var ui = new StubUi(); Game g = NewDuo(ui);
                g.FirstPlayerIndex = 1;
                SetDuoEncounterDeck(g, "02024");
                Card s = g.NewCard("04123"); s.Zone = Zone.Play; s.Threat = 0;
                g.SideSchemes.Add(s);
                ui.Chooser = p => 0;
                g.RemoveThreat(s, 5, "테스트", ThreatRemovalSource.HeroThwart);
                Dc("04123", g.Minions.Any(m => m.EngagedWith == g.Players[1]),
                    "F-04123 실험체 — 첫 번째 플레이어가 하수인을 공개",
                    string.Join(",", g.Minions.Select(m => m.Def.Code + "@" + (m.EngagedWith != null ? m.EngagedWith.Index : -1))));
            }
            {
                var ui = new StubUi(); Game g = NewDuo(ui); BothHeroes(g);
                g.FirstPlayerIndex = 1;
                Card m = g.NewCard("04130"); m.Zone = Zone.Play;
                ui.Chooser = p => 0;
                g.PutMinion(m);
                Dc("04130", m.EngagedWith == g.Players[1],
                    "F-04130 잠자는 자 — 첫 번째 플레이어와 교전",
                    "engaged=" + (m.EngagedWith != null ? m.EngagedWith.Index : -1));
            }
            {
                var ui = new StubUi(); Game g = NewDuo(ui); BothHeroes(g);
                g.FirstPlayerIndex = 1;
                Card ss = g.NewCard("01109"); ss.Zone = Zone.Play; ss.Threat = 1;
                g.SideSchemes.Add(ss);
                Card att = g.NewCard("04135"); att.Zone = Zone.Play;
                att.Host = ss; ss.Attachments.Add(att);
                int before = g.EncounterDeck.Count;
                ui.Chooser = p => p.Cancelable ? -1 : 0;
                g.RemoveThreat(ss, 5, "테스트", ThreatRemovalSource.HeroThwart);
                Dc("04135", before - g.EncounterDeck.Count >= 1,
                    "F-04135 뒤틀린 현실 — 격파 시 첫 번째 플레이어에게 조우 카드 1장",
                    $"deck {before}→{g.EncounterDeck.Count}");
            }
            {
                var ui = new StubUi(); Game g = NewDuo(ui); BothHeroes(g);
                g.FirstPlayerIndex = 1;
                SetAsideNone(g);
                SetDuoEncounterDeck(g, "04130");
                Card s = g.NewCard("04140"); s.Zone = Zone.EncounterDeck;
                ui.Chooser = p => 0;
                g.PutSideScheme(s, "테스트");
                Dc("04140", g.Minions.Any(m => m.Def.Code == "04130" && m.EngagedWith == g.Players[1]),
                    "F-04140 깨어난 잠자는 자 — 첫 번째 플레이어와 교전",
                    string.Join(",", g.Minions.Select(m => m.Def.Code + "@" + (m.EngagedWith != null ? m.EngagedWith.Index : -1))));
            }

            // F-07001 · 07001b 탈옥 — 1단계 뒤 각 부가 음모에 위협 1
            foreach (string code in new[] { "07001", "07001b" })
            {
                var ui = new StubUi(); Game g = NewDuo(ui); BothHeroes(g);
                g.MainScheme = g.NewCard(code);
                Card ss = g.NewCard("01109"); ss.Zone = Zone.Play; ss.Threat = 0;
                g.SideSchemes.Add(ss);
                int before = ss.Threat;
                ui.Chooser = p => p.Cancelable ? -1 : 0;
                g.DuoVillainPhaseStepOne();
                Dc(code, ss.Threat == before + 1,
                    $"F-{code} 탈옥 — 각 부가 음모에 위협 1",
                    $"{before} → {ss.Threat}, code={g.MainScheme.Def.Code}, log={string.Join(" | ", g.Log.Skip(Math.Max(0, g.Log.Count - 3)))}");
            }

            // F-10028 타이탄들의 충돌 — 공격력이 가장 높은 히어로를 공격 (첫 번째 플레이어가 동률 결정)
            {
                var ui = new StubUi(); Game g = NewDuo(ui); BothHeroes(g);
                int atk1 = g.Players[0].HeroAtk, atk2 = g.Players[1].HeroAtk;
                int d1 = g.Players[0].Identity.Damage, d2 = g.Players[1].Identity.Damage;
                ui.Chooser = p => p.Cancelable ? -1 : 0;
                Card c = g.NewCard("10028"); c.Zone = Zone.EncounterDeck;
                g.ResolveEncounter(c);
                int hi = atk2 > atk1 ? 1 : 0;
                Dc("10028", hi == 0 ? g.Players[0].Identity.Damage > d1 : g.Players[1].Identity.Damage > d2,
                    "F-10028 타이탄들의 충돌 — 공격력이 가장 높은 히어로를 공격",
                    $"atk P1 {atk1}/P2 {atk2}, dmg P1 {d1}→{g.Players[0].Identity.Damage}, P2 {d2}→{g.Players[1].Identity.Damage}");
            }
        }

        /// <summary>셋어사이드를 비운다(04140 이 조우 덱에서 잠자는 자를 찾도록).</summary>
        private static void SetAsideNone(Game g)
        {
            g.SetAside.RemoveAll(c => c.Def.Code == "04130");
        }
    }
}
