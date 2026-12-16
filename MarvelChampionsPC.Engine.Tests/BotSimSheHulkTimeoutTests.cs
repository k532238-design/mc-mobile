using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// 강화 봇 구간 B — she_hulk_leader 타임아웃 7건(무한 루프) 회귀 테스트.
    /// 원인: 신속 대응(57015) "하수인이 버려질 때까지 버린다"가 TopEncounter로 뽑아,
    /// 덱+버린 더미에 하수인이 없으면(전부 플레이/뒷면 등) 버린 더미 재셔플을
    /// 무한 반복했다. 같은 패턴인 콘슈의 화신(57068)·징집(56080)·신속 대응(56110)도
    /// 공용 DiscardEncounterUntil(지금 덱 범위만 뒤지고, 덱이 비면 효과 종료 후
    /// 재셔플+가속 토큰 1개 — ResetEncounterDeckIfEmpty 판정)로 교체했다.
    /// </summary>
    public static partial class Program
    {
        private static List<Card> ShSetEncounter(Game g, string[] deck, string[] discard)
        {
            g.EncounterDeck.Clear();
            g.EncounterDiscard.Clear();
            var cards = new List<Card>();
            foreach (string code in deck)
            {
                Card c = g.NewCard(code);
                c.Zone = Zone.EncounterDeck;
                g.EncounterDeck.Add(c);
                cards.Add(c);
            }
            foreach (string code in discard)
            {
                Card c = g.NewCard(code);
                c.Zone = Zone.EncounterDiscard;
                g.EncounterDiscard.Add(c);
                cards.Add(c);
            }
            return cards;
        }

        private static void BotSimSheHulkTimeout(StubUi ui)
        {
            Game g;
            ui.Chooser = p => 0;

            // ── ① 신속 대응(57015): 덱+버린 더미에 하수인 없음 → 멈추지 않고 종료+재셔플
            Section("강화 봇 B ① 신속 대응 57015 — 하수인 없으면 무한 루프 없이 종료");
            g = NewSetup(ui, "she_hulk_leader", Difficulty.Normal, "shield_ops", "spider-man");
            g.Form = Form.Hero;
            ShSetEncounter(g, new[] { "57009", "57014" }, new[] { "57010" });
            int accelBefore = g.MainAccel, dmgBefore = g.Identity.Damage;
            g.W104Treachery(g.NewCard("57015"));
            Check(g.Identity.Damage == dmgBefore,
                "① 하수인 없음: 히어로 피해 없음");
            Check(g.MainAccel == accelBefore + 1,
                "① 덱 소진: 재셔플+가속 토큰 정확히 1개", "가속 " + g.MainAccel);
            Check(g.EncounterDeck.Count == 3 && g.EncounterDiscard.Count == 0,
                "① 버린 카드 전부 새 덱으로 재셔플",
                $"덱 {g.EncounterDeck.Count} 버린더미 {g.EncounterDiscard.Count}");

            // ── ② 신속 대응(57015) 정상: 하수인에서 멈추고 공격력만큼 피해
            Section("강화 봇 B ② 신속 대응 57015 — 하수인 버려지면 형태별 효과");
            g = NewSetup(ui, "she_hulk_leader", Difficulty.Normal, "shield_ops", "spider-man");
            g.Form = Form.Hero;
            var dug = ShSetEncounter(g, new[] { "57009", "57013", "57014" }, new string[0]);
            accelBefore = g.MainAccel; dmgBefore = g.Identity.Damage;
            g.W104Treachery(g.NewCard("57015"));
            Check(g.Identity.Damage == dmgBefore + 2,
                "② 히어로 형태: 하수인(S.H.I.E.L.D. 요원) 공격력 2 피해",
                "피해 " + g.Identity.Damage);
            Check(g.EncounterDiscard.Contains(dug[1]) && g.EncounterDeck.Count == 1 &&
                  g.EncounterDeck[0] == dug[2] && g.MainAccel == accelBefore,
                "② 하수인까지만 버리고 나머지는 덱에 그대로(재셔플 없음)");

            // 일상 형태: 암약력만큼 위협
            g = NewSetup(ui, "she_hulk_leader", Difficulty.Normal, "shield_ops", "spider-man");
            g.Form = Form.AlterEgo;
            ShSetEncounter(g, new[] { "57013" }, new[] { "57009" });
            int threatBefore = g.Threat;
            g.W104Treachery(g.NewCard("57015"));
            Check(g.Threat == threatBefore + 2,
                "② 일상 형태: 하수인 암약력 2만큼 메인 음모 위협", "위협 " + g.Threat);

            // ── ③ 콘슈의 화신(57068): 배반 없음 → 종료, 배반 있으면 공개될 때 해결
            Section("강화 봇 B ③ 콘슈의 화신 57068 — 배반 없으면 무한 루프 없이 종료");
            g = NewSetup(ui, "she_hulk_leader", Difficulty.Normal, "shield_ops", "spider-man");
            g.Form = Form.Hero;
            ShSetEncounter(g, new[] { "57013", "57016" }, new[] { "57013" });
            accelBefore = g.MainAccel;
            g.W104SideSchemeDefeated(g.NewCard("57068"));
            Check(g.MainAccel == accelBefore + 1 && g.EncounterDeck.Count == 3,
                "③ 배반 없음: 덱 소진 후 재셔플+가속 1개로 종료",
                $"가속 {g.MainAccel} 덱 {g.EncounterDeck.Count}");

            g = NewSetup(ui, "she_hulk_leader", Difficulty.Normal, "shield_ops", "spider-man");
            g.Form = Form.Hero;
            ShSetEncounter(g, new[] { "57014" }, new[] { "57009" });
            g.W104SideSchemeDefeated(g.NewCard("57068"));
            Check(g.Villain.Tough,
                "③ 배반(전략적 엄호) 버려지면 공개될 때 해결 — 빌런 강인함");

            // ── ④ 같은 패턴 Wave102: 징집(56080)·신속 대응(56110) 하수인 없음
            Section("강화 봇 B ④ 징집 56080·신속 대응 56110 — 하수인 없으면 종료");
            g = NewSetup(ui, "she_hulk_leader", Difficulty.Normal, "shield_ops", "spider-man");
            g.Form = Form.Hero;
            ShSetEncounter(g, new[] { "57009" }, new[] { "57014" });
            accelBefore = g.MainAccel;
            Card recruit = g.NewCard("56080");
            bool handled = g.W102Attach(recruit);
            Check(handled && g.EncounterDiscard.Contains(recruit) &&
                  g.MainAccel == accelBefore + 1,
                "④ 징집: 하수인 없으면 징집을 버리고 재셔플+가속 1개");

            g = NewSetup(ui, "she_hulk_leader", Difficulty.Normal, "shield_ops", "spider-man");
            g.Form = Form.Hero;
            ShSetEncounter(g, new[] { "57009", "57010" }, new string[0]);
            accelBefore = g.MainAccel; dmgBefore = g.Identity.Damage;
            g.W102Treachery(g.NewCard("56110"));
            Check(g.Identity.Damage == dmgBefore && g.MainAccel == accelBefore + 1,
                "④ 신속 대응 56110: 하수인 없으면 피해 없이 재셔플+가속 1개");
        }
    }
}
