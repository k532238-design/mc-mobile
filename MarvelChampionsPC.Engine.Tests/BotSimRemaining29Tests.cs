using System.Linq;
using MarvelChampionsPC.Engine;
using MarvelChampionsPC.Engine.Cards;
using MarvelChampionsPC.Engine.Cards.Handlers;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// 봇 전 조합 재실행 잔여 이상 29건 회귀 테스트.
    /// ① 미스테리오 버린더미 환영 27건 — 26건은 미스테리오 (I) 원문대로 [[환영]]
    ///    부스트를 버린 더미에 놓는 정상 동작(BotSim 예외를 환영 특성으로 좁힘),
    ///    1건(마일즈·공포 조장자 27093)은 전 세계 물류로 덱에서 버릴 때 거울의
    ///    미로 강제 난입을 우회한 진짜 버그 → DiscardFromPlayerDeck 공용 경로.
    /// ② 위협 임계치 초과 2건 — 커튼 콜·모조는 기본이지의 위협 이동이 직접 대입이라
    ///    임계치 판정을 우회 → W66MoveThreatToMainScheme 공용 경로.
    /// </summary>
    public static partial class Program
    {
        private static void BotSimRemaining29(StubUi ui)
        {
            Game g;
            ui.Chooser = p => 0;

            // ── ①-a 환영 부스트는 버린 더미에 놓이는 것이 원문대로다 (오탐 근거)
            Section("봇 잔여29 ① 환영 부스트 — 버린 더미 잔류는 정상");
            g = NewSetup(ui, "mysterio", Difficulty.Normal, "whispers_of_paranoia", "spider-man");
            g.Form = Form.Hero;
            Check(g.Villain.Def.Code == "27084", "① 미스테리오 (I)로 시작");
            Card illusion = g.NewCard("27091");
            illusion.Zone = Zone.EncounterDeck;
            g.EncounterDeck.Add(illusion);
            g.SmNoteBoostCardsDrawn(new[] { illusion }, null);   // 구간26 A1 — 미스테리오 활성화 부스트로 기록
            Check(g.SmMysterioIllusionBoost(illusion, "테스트") && g.Discard.Contains(illusion),
                "① 환영 부스트: 미스테리오 (I) 원문대로 버린 더미에 놓임");
            Check(g.HasTrait(illusion, "Illusion"),
                "① BotSim 버린더미 예외는 [[환영]] 특성 카드로만 좁혀짐");

            // ── ①-b 전 세계 물류로 덱에서 버리는 조우 카드는 미로를 거친다
            Section("봇 잔여29 ① 전 세계 물류 — 덱에서 버릴 때 미로 난입");
            g = NewSetup(ui, "mysterio", Difficulty.Normal, "whispers_of_paranoia", "spider-man");
            g.Form = Form.Hero;
            g.Play.Clear(); g.Hand.Clear(); g.Deck.Clear(); g.Discard.Clear();
            Card shield = BsrCard(g, "01083", Zone.Play, g.Play);   // 모킹버드 [[S.H.I.E.L.D.]]
            shield.MaxHp = shield.Def.Hp;
            Card fear = BsrCard(g, "27093", Zone.Deck, g.Deck);     // 공포 조장자(환영 아님)
            for (int i = 0; i < 6; i++) BsrCard(g, "01083", Zone.Deck, g.Deck);
            int facedown0 = g.Active.FacedownEncounters.Count;
            ui.Chooser = p => 0;   // 내 덱 선택, 각 카드 "버린다"
            new GlobalLogisticsHandler().ResolveEvent(CardSystem.Runtime(g), g.NewCard("27043"), null);
            Check(g.Active.FacedownEncounters.Contains(fear) &&
                  g.Active.FacedownEncounters.Count == facedown0 + 1,
                "① 전 세계 물류: 덱에서 버린 조우 카드가 뒷면 조우 카드로 전환됨");
            Check(!g.Discard.Contains(fear),
                "① 전 세계 물류: 조우 카드가 버린 더미로 직접 가지 않음");
            Check(g.Hand.Count == 1, "① 전 세계 물류: 미로 대체 드로우 1장",
                g.Hand.Count.ToString());

            // ── ①-c 퓨처리스트 나머지 버리기도 같은 공용 경로를 거친다
            Section("봇 잔여29 ① 퓨처리스트 — 나머지 버릴 때 미로 난입");
            g = NewSetup(ui, "mysterio", Difficulty.Normal, "whispers_of_paranoia", "iron-man");
            g.Form = Form.AlterEgo;
            g.Hand.Clear(); g.Deck.Clear(); g.Discard.Clear();
            BsrCard(g, "01083", Zone.Deck, g.Deck);                 // 손으로 가져올 카드
            fear = BsrCard(g, "27093", Zone.Deck, g.Deck);
            BsrCard(g, "01083", Zone.Deck, g.Deck);
            for (int i = 0; i < 3; i++) BsrCard(g, "01083", Zone.Deck, g.Deck);
            facedown0 = g.Active.FacedownEncounters.Count;
            ui.Chooser = p => 0;
            g.Futurist();
            Check(g.Active.FacedownEncounters.Contains(fear) &&
                  g.Active.FacedownEncounters.Count == facedown0 + 1,
                "① 퓨처리스트: 덱에서 버린 조우 카드가 뒷면 조우 카드로 전환됨");
            Check(!g.Discard.Contains(fear),
                "① 퓨처리스트: 조우 카드가 버린 더미로 직접 가지 않음");

            // ── ②-a 커튼 콜 위협 이동이 임계치를 넘으면 즉시 패배한다 (40/25 사례)
            Section("봇 잔여29 ② 커튼 콜 — 위협 이동 임계치 판정");
            g = NewSetup(ui, "mojo", Difficulty.Expert, "sitcom", "captain-america");
            g.Form = Form.Hero;
            g.Threat = g.MainSchemeMax - 3;
            g.Identity.Threat = 13;
            ui.Chooser = p => 0;
            g.W66CurtainCall(g.NewCard("39032"));
            Check(g.GameEnded && !g.PlayerWon,
                "② 커튼 콜: 위협 13 이동으로 임계치 초과 → 즉시 패배",
                $"threat={g.Threat}/{g.MainSchemeMax}");

            // 임계치 아래 이동은 게임을 끝내지 않는다.
            g = NewSetup(ui, "mojo", Difficulty.Normal, "sitcom", "spider-man");
            g.Form = Form.Hero;
            int threat0 = g.Threat;
            g.Identity.Threat = 2;
            g.W66CurtainCall(g.NewCard("39032"));
            Check(!g.GameEnded && g.Threat == threat0 + 2 && g.Identity.Threat == 0,
                "② 커튼 콜: 임계치 아래 이동은 위협만 옮김",
                $"threat {threat0}->{g.Threat}");

            // ── ②-b 모조는 기본이지 부가 음모 위협 이동 (21/19 사례)
            Section("봇 잔여29 ② 모조는 기본이지 — 위협 이동 임계치 판정");
            g = NewSetup(ui, "spiral", Difficulty.Normal, "horror", "nick-fury");
            g.Form = Form.Hero;
            g.SideSchemes.Clear();
            Card side = BsrCard(g, "39016", Zone.Play, g.SideSchemes);
            side.Threat = 3;
            g.Threat = g.MainSchemeMax - 1;
            ui.Chooser = p => 0;   // 위협 이동 선택
            g.W66Elementary(g.NewCard("39040"));
            Check(g.GameEnded && !g.PlayerWon,
                "② 모조는 기본이지: 부가 음모 위협 3 이동으로 임계치 초과 → 즉시 패배",
                $"threat={g.Threat}/{g.MainSchemeMax}");

            // ── ②-c 모조 1B 캐릭터 위협 이동도 같은 판정을 거친다
            Section("봇 잔여29 ② 모조 1B — 캐릭터 위협 이동 임계치 판정");
            g = NewSetup(ui, "mojo", Difficulty.Normal, "sitcom", "spider-man");
            g.Form = Form.Hero;
            Card ally = BsrCard(g, "01083", Zone.Play, g.Play);
            ally.Threat = 5;
            g.Threat = g.MainSchemeMax - 2;
            g.W66MoveCharacterThreat(ally);
            Check(g.GameEnded && !g.PlayerWon && ally.Threat == 0,
                "② 모조 1B: 캐릭터 위협 5 이동으로 임계치 초과 → 즉시 패배",
                $"threat={g.Threat}/{g.MainSchemeMax}");
        }
    }
}
