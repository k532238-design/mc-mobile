using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// 부스트 카드 조우 버린 더미행 정리 회귀 테스트.
    /// ResolveBoostEffects 를 타지 않는 우회 경로(ClearBoostState·중첩 활성화·
    /// 라운드 종료)에서도 부스트 카드가 목록만 비워져 증발하지 않아야 한다.
    /// 봇 CheckInvariants 의 조우 카드 유실 검사가 이 정리를 전제로 한다.
    /// </summary>
    public static partial class Program
    {
        private static void BoostDiscardRouting(StubUi ui)
        {
            Section("부스트 정리 — ClearBoostState 가 부스트 카드를 조우 버린 더미로 보낸다");
            Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.Form = Form.Hero;
            ui.Chooser = p => 0;
            Card boost = g.NewCard("01191");   // 탈진 — ★부스트 효과 없음
            g.EncounterDeck.Insert(0, boost);
            g.DrawBoostCards(1, "부스트 정리 테스트");
            Check(g.BoostCards.Contains(boost), "부스트 카드를 뽑았다");
            g.ClearBoostState();
            Check(g.BoostCards.Count == 0, "ClearBoostState 뒤 부스트 목록이 비었다");
            Check(g.EncounterDiscard.Count(c => ReferenceEquals(c, boost)) == 1,
                "ClearBoostState: 부스트 카드가 조우 버린 더미에 정확히 1장",
                g.EncounterDiscard.Count(c => ReferenceEquals(c, boost)).ToString());
            Check(boost.Zone == Zone.EncounterDiscard, "ClearBoostState: Zone 도 조우 버린 더미");

            Section("부스트 정리 — 중첩 활성화의 바깥 부스트는 버리지 않고 되돌린다");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.Form = Form.Hero;
            ui.Chooser = p => 0;
            Card outer = g.NewCard("01191");
            Card inner = g.NewCard("01191");
            g.EncounterDeck.Insert(0, inner);
            g.EncounterDeck.Insert(0, outer);
            g.DrawBoostCards(1, "바깥 활성화");
            g.DrawBoostCards(1, "안쪽 활성화");
            Check(g.BoostCards.Contains(inner) && !g.EncounterDiscard.Contains(outer),
                "중첩 뽑기: 바깥 부스트는 스택에 보관되고 버려지지 않는다");
            g.ResolveBoostEffects(false);
            Check(g.EncounterDiscard.Count(c => ReferenceEquals(c, inner)) == 1,
                "안쪽 해결: 안쪽 부스트만 조우 버린 더미로");
            Check(g.BoostCards.Contains(outer) && !g.EncounterDiscard.Contains(outer),
                "안쪽 해결 뒤 바깥 부스트 상태가 되돌아온다");
            g.ClearBoostState();
            Check(g.EncounterDiscard.Count(c => ReferenceEquals(c, outer)) == 1,
                "바깥 부스트도 ClearBoostState 로 조우 버린 더미에 정확히 1장");

            Section("부스트 정리 — 중첩 상태에서 바로 비워도 쌓인 카드까지 버린다");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.Form = Form.Hero;
            ui.Chooser = p => 0;
            Card outer2 = g.NewCard("01191");
            Card inner2 = g.NewCard("01191");
            g.EncounterDeck.Insert(0, inner2);
            g.EncounterDeck.Insert(0, outer2);
            g.DrawBoostCards(1, "바깥 활성화");
            g.DrawBoostCards(1, "안쪽 활성화");
            g.ClearBoostState();
            Check(g.EncounterDiscard.Count(c => ReferenceEquals(c, outer2)) == 1 &&
                  g.EncounterDiscard.Count(c => ReferenceEquals(c, inner2)) == 1,
                "중첩 ClearBoostState: 바깥·안쪽 부스트 모두 조우 버린 더미로");

            Section("부스트 정리 — 이미 다른 구역에 놓인 카드는 그대로 둔다");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.Form = Form.Hero;
            ui.Chooser = p => 0;
            Card inPlay = g.NewCard("01121");   // 무기 상인 — ★부스트로 플레이에 놓이는 모양
            inPlay.Zone = Zone.Play;
            g.Minions.Add(inPlay);
            Card stale = g.NewCard("01191");
            stale.Zone = Zone.Deck;   // 표식만 남고 실제 플레이어 덱에는 없는 카드
            g.BoostCards.Add(inPlay);
            g.BoostCards.Add(stale);
            g.ClearBoostState();
            Check(g.Minions.Contains(inPlay) && !g.EncounterDiscard.Contains(inPlay),
                "플레이 영역에 놓인 부스트 카드는 버리지 않는다");
            Check(g.EncounterDiscard.Count(c => ReferenceEquals(c, stale)) == 1,
                "낡은 Zone 표식만 남은 부스트 카드는 조우 버린 더미로 보낸다");
        }
    }
}
