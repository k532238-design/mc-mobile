using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// 2026-12-17 전수 카드 검사 고장 수정 회귀 테스트.
    /// ① 55021 끌림의 법칙 — [[매료된]] 하수인이 덱+버린 더미에 없으면 무한 루프였다.
    /// ② 59021 팀워크 — 재판 별칭 누락으로 기본 공격·저지 난입 제안이 뜨지 않았다.
    /// ③ 같은 패턴: 가드 상한까지 재셔플해 다시 뒤지던 조우/플레이어 덱 탐색 루프,
    ///    44048 멀리건 자기 차단,
    ///    난입 전용 카드 직접 플레이 차단 누락(review/timing 패턴).
    /// </summary>
    public static partial class Program
    {
        private static void CardSweepFaults(StubUi ui)
        {
            Section("전수 검사 고장 — 끌림의 법칙·팀워크·탐색 루프·별칭 (2026-12-17)");
            ui.MultiChooser = null;
            ui.Chooser = p => 0;
            Game g;

            // ── ① 55021: 매료된 하수인 없음 → 멈추지 않고 종료+재셔플+가속 1개
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            ShSetEncounter(g, new[] { "01104", "01105" }, new[] { "01106" });
            int accelBefore = g.MainAccel;
            g.W99SideSchemeRevealed(g.NewCard("55021"));
            Check(g.MainAccel == accelBefore + 1,
                "① 끌림의 법칙: 매료된 하수인 없으면 재셔플+가속 토큰 정확히 1개로 종료",
                "가속 " + g.MainAccel);
            Check(g.EncounterDeck.Count == 3 && g.EncounterDiscard.Count == 0,
                "① 끌림의 법칙: 버린 카드 전부 새 덱으로 재셔플",
                $"덱 {g.EncounterDeck.Count} 버린더미 {g.EncounterDiscard.Count}");

            // ── ① 55021 정상: 덱에서 매료된 하수인을 찾아 공개한다
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            ShSetEncounter(g, new[] { "01104", "55017", "01105" }, new string[0]);
            g.W99SideSchemeRevealed(g.NewCard("55021"));
            Check(g.Minions.Any(m => m.Def.Code == "55017"),
                "① 끌림의 법칙: 매료된 졸개(55017)를 찾아 공개해 교전시킨다");
            Check(g.EncounterDeck.Count == 1,
                "① 끌림의 법칙: 하수인 뒤 카드는 덱에 그대로 남는다",
                "덱 " + g.EncounterDeck.Count);

            // ── ② 59021 팀워크: 기본 공격·저지 모두 제안되고 동료 능력치를 더한다
            foreach (bool attack in new[] { true, false })
            {
                g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
                g.Form = Form.Hero;
                foreach (Card c in g.Play.Where(c => c.Def.Kind == CardType.Ally).ToList())
                    g.Play.Remove(c);
                Card ally = g.NewCard("01002");   // 블랙 캣 공격 1·저지 1
                ally.Zone = Zone.Play;
                ally.MaxHp = ally.Def.Hp;
                g.Play.Add(ally);
                Card tw = GiveCard(g, "59021");
                ui.Prompts.Clear();
                int result = g.W63OfferTeamwork(2, attack);
                Check(ui.Prompts.Any(p => p.PreviewCode == "59021"),
                    "② 팀워크(59021) " + (attack ? "기본 공격" : "기본 저지") + " 난입 창이 뜬다");
                Check(result == 3 && ally.Exhausted && !g.Hand.Contains(tw),
                    "② 팀워크(59021) 동료 소진 + 능력치 +1 적용",
                    "결과 " + result);
            }

            // ── ③ 조우 탐색 루프 표본: 싸움을 벼르다(54016) 하수인 없음 → 가속 1개로 종료
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.Form = Form.Hero;
            ShSetEncounter(g, new[] { "01104", "01105" }, new[] { "01106" });
            accelBefore = g.MainAccel;
            g.W98SpoilingForAFight();
            Check(g.MainAccel == accelBefore + 1 && g.EncounterDeck.Count == 3,
                "③ 싸움을 벼르다: 하수인 없으면 덱 한 바퀴 뒤 재셔플+가속 1개로 종료",
                $"가속 {g.MainAccel} 덱 {g.EncounterDeck.Count}");

            // ── ③ 플레이어 덱 탐색: 조건 카드가 없으면 덱+버린 더미 한 바퀴만 버린다
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.Deck.Clear();
            g.Discard.Clear();
            for (int i = 0; i < 2; i++)
            {
                Card c = g.NewCard("01088");
                c.Zone = Zone.Deck;
                g.Deck.Add(c);
            }
            Card dc = g.NewCard("01088");
            dc.Zone = Zone.Discard;
            g.Discard.Add(dc);
            int facedownBefore = g.Active.FacedownEncounters.Count;
            Card dug = g.W84DigUntil("테스트 탐색", c => false, out int discarded);
            Check(dug == null && discarded == 3,
                "③ 덱 탐색: 조건 카드 없으면 덱+버린 더미 3장만 버리고 종료",
                "버린 장수 " + discarded);
            Check(g.Active.FacedownEncounters.Count == facedownBefore + 1,
                "③ 덱 탐색: 재순환은 한 번만(뒷면 조우 카드 1장)",
                "뒷면 " + g.Active.FacedownEncounters.Count);

            // ── ③ 05031 충격타 원본: 정형 효과(card_effects.json)로 혼란 적용
            //    (review에서 로그가 없어 의심했으나 효과 자체는 적용 중임을 고정)
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.Form = Form.Hero;
            Card head = GiveCard(g, "05031");
            g.PlayCard(head);
            Check(g.Villain.Confused,
                "③ 충격타(05031) 원본도 적을 혼란 상태로 만든다");

            // ── ③ 44048 멀리건: 첫 카드로 내면 자기 자신을 막지 않고 손패를 새로 뽑는다
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.Form = Form.Hero;
            g.CardsPlayedThisRound = 0;
            Card mull = GiveCard(g, "44048");
            g.PlayCard(mull);
            Check(g.Log.Any(l => l.Contains("멀리건: 손패를 버리고 새로 뽑습니다")),
                "③ 멀리건(44048) 첫 카드로 내면 효과가 해결된다");
            Check(g.Hand.Count == g.MaxHandSize,
                "③ 멀리건: 손패 상한까지 새로 뽑는다",
                $"손패 {g.Hand.Count}/{g.MaxHandSize}");

            // ── ③ 난입/반응/특수 전용 카드 직접 플레이 차단(review/timing 패턴)
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.Form = Form.Hero;
            string[] interruptOnly =
            {
                "03033", "09032", "09033", "09034", "09035", "09036", "13005",
                "15006", "15018", "15029", "16153", "16158", "16167", "26012",
                "26018", "28003", "30005", "30015", "30016", "38015", "41006",
                "41007", "42014", "44005", "44017", "44022", "44047", "47029",
                "57032",
            };
            var unblocked = interruptOnly
                .Where(code => g.PlayBlockReason(g.NewCard(code)) == null)
                .ToList();
            Check(unblocked.Count == 0,
                "③ 난입 전용 " + interruptOnly.Length + "장 전부 직접 플레이 차단",
                string.Join(",", unblocked));
        }
    }
}
