using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// 장착물 버리기 소유권 라우팅 — 붙은 대상이 아니라 원 소유주의 버린 더미로 간다.
    /// 조우 장착물이 아이덴티티에 붙었다 버려지면 조우 버린 더미로,
    /// 플레이어 업그레이드가 적에게 붙었다 버려지면 그 소유자 플레이어 버린 더미로 가야 한다.
    /// (DiscardAnyInPlay 가 장착물을 무조건 Active 플레이어 버린 더미로 보내던 회귀 방지.)
    /// </summary>
    public static partial class Program
    {
        private static void EncounterAttachmentDiscardRouting(StubUi ui)
        {
            Section("장착물 버리기 라우팅 — 조우 장착물은 조우 버린 더미로");
            Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.Form = Form.Hero;
            ui.Chooser = p => 0;

            // 제거 대상 지정(32107) — 조우 장착물이 아이덴티티에 붙은 상태.
            Card marked = g.NewCard("32107");
            marked.Zone = Zone.Play;
            marked.Host = g.Identity;
            g.Identity.Attachments.Add(marked);
            int playerDiscardBefore = g.Discard.Count;
            int encounterDiscardBefore = g.EncounterDiscard.Count;

            g.DiscardAnyInPlay(marked, "라우팅 테스트");

            Check(g.EncounterDiscard.Count(c => ReferenceEquals(c, marked)) == 1,
                "아이덴티티에 붙은 조우 장착물은 조우 버린 더미에 정확히 1장",
                g.EncounterDiscard.Count(c => ReferenceEquals(c, marked)).ToString());
            Check(!g.Discard.Contains(marked) && g.Discard.Count == playerDiscardBefore,
                "플레이어 버린 더미에는 들어가지 않는다");
            Check(g.EncounterDiscard.Count == encounterDiscardBefore + 1,
                "카드 보존 — 조우 버린 더미가 정확히 1장 늘어난다");
            Check(marked.Zone == Zone.EncounterDiscard && marked.Host == null &&
                  !g.Identity.Attachments.Contains(marked),
                "Zone·장착 관계도 조우 버린 더미로 정리된다");

            Section("장착물 버리기 라우팅 — 플레이어 장착물은 소유자 버린 더미로 (반대 방향)");
            // 2인: 두 번째 플레이어의 스파이더 추적기(01007)가 빌런에게 붙은 상태.
            // Active 가 첫 번째 플레이어여도 소유자(두 번째) 버린 더미로 가야 한다.
            Game duo = NewDuo(ui);
            BothHeroes(duo);
            duo.ActiveIndex = 0;
            PlayerState owner = duo.Players[1];
            Card tracker = duo.NewCard("01007");
            tracker.Zone = Zone.Play;
            tracker.Owner = owner;
            tracker.Host = duo.Villain;
            duo.Villain.Attachments.Add(tracker);
            int firstDiscardBefore = duo.Players[0].Discard.Count;
            int ownerDiscardBefore = owner.Discard.Count;

            duo.DiscardAnyInPlay(tracker, "라우팅 테스트");

            Check(owner.Discard.Count(c => ReferenceEquals(c, tracker)) == 1 &&
                  owner.Discard.Count == ownerDiscardBefore + 1,
                "적에게 붙은 플레이어 장착물은 소유자 버린 더미에 정확히 1장");
            Check(!duo.Players[0].Discard.Contains(tracker) &&
                  duo.Players[0].Discard.Count == firstDiscardBefore,
                "Active 플레이어 버린 더미에는 들어가지 않는다");
            Check(!duo.EncounterDiscard.Contains(tracker),
                "조우 버린 더미에도 들어가지 않는다");
            Check(tracker.Zone == Zone.Discard && tracker.Host == null &&
                  !duo.Villain.Attachments.Contains(tracker),
                "Zone·장착 관계도 소유자 버린 더미로 정리된다");
        }
    }
}
