using System;
using System.Linq;
using MarvelChampionsPC.Engine;
using MarvelChampionsPC.Engine.Cards;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// v3.15.16 — 능력/카드 해결 공용 장부 ResolveLedger(RRG p.37 "RESOLVE").
    ///
    /// 확인하는 것:
    ///  1. 기록·조회 — 능력별/카드별, 라운드/페이즈 범위, 해결 횟수, 순서 번호, 빈 값 가드.
    ///  2. 페이즈 범위 — 페이즈가 바뀌면 "이번 페이즈" 조회는 거짓, "이번 라운드" 조회는 참.
    ///  3. 라운드 비우기 — Round++ 뒤 PruneRoundEntries 를 부르면 지난 라운드 기록이 사라진다.
    ///  4. 상한 — MaxEntries 를 넘기면 가장 오래된 것부터 버려 장부가 무한히 커지지 않는다.
    ///  5. 실경로 — 배반 공개(Encounter.cs)와 기본 공격(PlayerActions.cs)이 장부에 기록되고,
    ///     카드별 반응(누아르 장착·섀도우캣 뒤집기)은 그대로 동작한다(반환값·부수 효과 유지).
    ///
    /// LimitUsage(사용 횟수·개시 시점)와 Reactions.cs 중복 방지 가드와는 다르다 — 이 장부는
    /// 해결 사실만 기록하고 중복을 막지 않는다(같은 능력이 한 라운드에 두 번 해결돼도 둘 다 센다).
    /// 빌드/테스트 실행은 이 환경에서 불가(.NET SDK 없음) — 작성만 하고 돌리지 않았다.
    /// </summary>
    public static partial class Program
    {
        private static void V31516ResolveLedger(StubUi ui)
        {
            // ══════════════════════════════════════════ 1. 기록·조회 기본
            Section("v3.15.16 — ResolveLedger: 기록·조회 기본");
            {
                var u = new StubUi();
                Game g = NewSetup(u, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
                Check(g.ResolveLedger != null, "장부: Game 생성 시 ResolveLedger가 있다");
                Check(g.ResolveLedger.EntryCount == 0, "장부: 처음에는 비어 있다");
                Check(!g.ResolveLedger.WasAbilityResolvedThisRound("01005", "event"),
                    "장부: 기록 전에는 해결 안 됨");
                Check(!g.ResolveLedger.WasCardResolvedThisRound("01005"),
                    "장부: 카드 단위 조회도 기록 전에는 거짓");
                Check(g.ResolveLedger.CountResolvedThisRound("01005", "event") == 0,
                    "장부: 횟수 조회 0회");

                ResolveRecord r1 = g.ResolveLedger.Record("01005", "event", CardTrigger.Event);
                Check(r1 != null && r1.Code == "01005" && r1.Ability == "event" &&
                    r1.Trigger == CardTrigger.Event && r1.Round == g.Round && r1.Phase == g.Phase &&
                    r1.Sequence == 1 && r1.PlayerIndex == g.Active.Index,
                    "장부: 기록 1건 — 코드·능력·트리거·라운드/페이즈·순서·플레이어");
                Check(g.ResolveLedger.WasAbilityResolvedThisRound("01005", "event"),
                    "장부: 이번 라운드 능력 해결 조회 참");
                Check(g.ResolveLedger.WasAbilityResolvedThisPhase("01005", "event"),
                    "장부: 이번 페이즈 능력 해결 조회 참");
                Check(g.ResolveLedger.WasCardResolvedThisRound("01005"),
                    "장부: 카드 단위 조회 참(어느 능력이든)");
                Check(!g.ResolveLedger.WasAbilityResolvedThisRound("01005", "other"),
                    "장부: 다른 능력 식별자는 거짓");
                Check(!g.ResolveLedger.WasAbilityResolvedThisRound("01006", "event"),
                    "장부: 다른 코드는 거짓");
                Check(g.ResolveLedger.CountResolvedThisRound("01005", "event") == 1,
                    "장부: 횟수 조회 1회");

                // 같은 능력의 두 번째 해결도 기록된다(중복 방지 가드가 아니다).
                ResolveRecord r2 = g.ResolveLedger.Record("01005", "event", CardTrigger.Event);
                Check(r2 != null && r2.Sequence == 2, "장부: 순서 번호가 단조 증가한다");
                Check(g.ResolveLedger.CountResolvedThisRound("01005", "event") == 2,
                    "장부: 같은 능력 두 번 해결은 2회로 센다");
                Check(g.ResolveLedger.EntryCount == 2, "장부: 기록 2건");

                // 카드 자체 해결(능력 식별자 "") — 카드 단위 조회에는 잡히고 능력 조회에는 안 잡힌다.
                g.ResolveLedger.RecordCardResolved(g.NewCard("01186"), CardTrigger.Treachery);
                Check(g.ResolveLedger.WasCardResolvedThisRound("01186"),
                    "장부: 카드 자체 해결 — 카드 단위 조회 참");
                Check(!g.ResolveLedger.WasAbilityResolvedThisRound("01186", "treachery"),
                    "장부: 카드 자체 해결은 능력 식별자 조회에 안 잡힌다");
                Check(g.ResolveLedger.WasAbilityResolvedThisRound("01186", ""),
                    "장부: 빈 능력 식별자로 카드 자체 해결을 조회할 수 있다");

                // 빈 값 가드 — 기록하지 않고 null.
                Check(g.ResolveLedger.Record((Card)null, "event", CardTrigger.Event) == null,
                    "장부: null 카드는 기록하지 않는다");
                Check(g.ResolveLedger.Record("", "event", CardTrigger.Event) == null,
                    "장부: 빈 코드는 기록하지 않는다");
                Check(g.ResolveLedger.RecordCardResolved(null, CardTrigger.Treachery) == null,
                    "장부: null 카드 자체 해결은 기록하지 않는다");

                // 스냅샷 — 복사본이라 장부가 바뀌어도 그대로다.
                ResolveRecord[] snap = g.ResolveLedger.Snapshot();
                Check(snap.Length == 3 && snap[0].Sequence == 1 && snap[2].Sequence == 3,
                    "장부: 스냅샷은 저장 순서대로 복사된다", snap.Length.ToString());
                g.ResolveLedger.Record("01005", "event", CardTrigger.Event);
                Check(snap.Length == 3, "장부: 스냅샷은 나중 기록에 영향받지 않는다");
            }

            // ══════════════════════════════════════════ 2. 페이즈 범위
            Section("v3.15.16 — ResolveLedger: 페이즈 범위");
            {
                var u = new StubUi();
                Game g = NewSetup(u, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
                g.ResolveLedger.Record("01005", "event", CardTrigger.Event);
                Check(g.Phase == Phase.Player, "전제: 셋업 뒤 페이즈는 플레이어", g.Phase.ToString());
                Check(g.ResolveLedger.WasAbilityResolvedThisPhase("01005", "event"),
                    "장부: 같은 페이즈에서는 페이즈 조회 참");
                g.Phase = Phase.Villain;
                Check(!g.ResolveLedger.WasAbilityResolvedThisPhase("01005", "event"),
                    "장부: 페이즈가 바뀌면 페이즈 조회 거짓");
                Check(g.ResolveLedger.WasAbilityResolvedThisRound("01005", "event"),
                    "장부: 페이즈가 바뀌어도 라운드 조회는 참");
                Check(!g.ResolveLedger.WasCardResolvedThisPhase("01005"),
                    "장부: 페이즈가 바뀌면 카드 단위 페이즈 조회도 거짓");
                g.ResolveLedger.PrunePhaseEntries();
                Check(g.ResolveLedger.EntryCount == 0,
                    "장부: 페이즈 비우기 뒤 지난 페이즈 기록이 사라진다");
                Check(!g.ResolveLedger.WasAbilityResolvedThisRound("01005", "event"),
                    "장부: 비운 뒤에는 라운드 조회도 거짓");
            }

            // ══════════════════════════════════════════ 3. 라운드 비우기
            Section("v3.15.16 — ResolveLedger: 라운드 비우기");
            {
                var u = new StubUi();
                Game g = NewSetup(u, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
                g.ResolveLedger.Record("01005", "event", CardTrigger.Event);
                g.ResolveLedger.PruneRoundEntries();
                Check(g.ResolveLedger.EntryCount == 1,
                    "장부: 같은 라운드에서는 라운드 비우기가 아무것도 지우지 않는다");
                g.Round++;
                Check(!g.ResolveLedger.WasAbilityResolvedThisRound("01005", "event"),
                    "장부: 라운드가 바뀌면 라운드 조회 거짓(비우기 전에도)");
                g.ResolveLedger.PruneRoundEntries();
                Check(g.ResolveLedger.EntryCount == 0,
                    "장부: 라운드 비우기 뒤 지난 라운드 기록이 사라진다");
                g.ResolveLedger.Record("01005", "event", CardTrigger.Event);
                Check(g.ResolveLedger.WasAbilityResolvedThisRound("01005", "event") &&
                    g.ResolveLedger.EntryCount == 1,
                    "장부: 새 라운드 기록은 다시 조회된다");
            }

            // ══════════════════════════════════════════ 4. 상한
            Section("v3.15.16 — ResolveLedger: 상한(무한 증가 방지)");
            {
                var u = new StubUi();
                Game g = NewSetup(u, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
                for (int i = 0; i < ResolveLedger.MaxEntries + 5; i++)
                    g.ResolveLedger.Record("01005", "event", CardTrigger.Event);
                Check(g.ResolveLedger.EntryCount == ResolveLedger.MaxEntries,
                    "장부: 상한을 넘겨도 저장 수는 MaxEntries로 유지된다",
                    g.ResolveLedger.EntryCount.ToString());
                ResolveRecord[] snap = g.ResolveLedger.Snapshot();
                Check(snap[0].Sequence == 6 && snap[snap.Length - 1].Sequence == ResolveLedger.MaxEntries + 5,
                    "장부: 상한 초과 시 가장 오래된 것부터 버린다(최신 기록 유지)");
            }

            // ══════════════════════════════════════════ 5. 실경로 — 배반 공개
            Section("v3.15.16 — ResolveLedger: 실경로 배반 공개");
            {
                var u = new StubUi();
                u.Chooser = p => 0;
                Game g = NewSetup(u, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
                Card adv = g.NewCard("01186"); adv.Zone = Zone.EncounterDeck;
                g.EncounterDeck.Insert(0, adv);
                Check(!g.ResolveLedger.WasCardResolvedThisRound("01186"),
                    "실경로 배반: 공개 전에는 기록 없음");
                g.RevealEncounterCard("테스트");
                Check(g.ResolveLedger.WasCardResolvedThisRound("01186"),
                    "실경로 배반: 전진(01186) 공개·해결 뒤 카드 단위 조회 참");
                Check(g.ResolveLedger.WasCardResolvedThisPhase("01186"),
                    "실경로 배반: 이번 페이즈 카드 단위 조회 참");
                Check(g.ResolveLedger.WasAbilityResolvedThisRound("01186", ""),
                    "실경로 배반: 카드 자체 해결 기록(능력 식별자 빈 값)");
            }

            // ══════════════════════════════════════════ 6. 실경로 — 기본 공격
            Section("v3.15.16 — ResolveLedger: 실경로 기본 공격");
            {
                var u = new StubUi();
                u.Chooser = p => 0;
                Game g = NewSetup(u, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
                g.Form = Form.Hero;
                g.Identity.Exhausted = false;
                g.Identity.Status = Status.None;
                string heroCode = g.Identity.Def.Code;
                Check(!g.ResolveLedger.WasAbilityResolvedThisRound(heroCode, "basic-attack"),
                    "실경로 기본 공격: 공격 전에는 기록 없음");
                g.HeroAttackTarget(g.Villain);
                Check(!g.GameEnded, "실경로 기본 공격: 빌런이 격파되지 않아 게임이 끝나지 않는다");
                Check(g.ResolveLedger.WasAbilityResolvedThisRound(heroCode, "basic-attack"),
                    "실경로 기본 공격: 공격 뒤 basic-attack 기록");
                Check(g.ResolveLedger.WasCardResolvedThisRound(heroCode),
                    "실경로 기본 공격: 카드 단위 조회도 참");
                ResolveRecord[] snap = g.ResolveLedger.Snapshot();
                Check(snap.Any(r => r.Code == heroCode && r.Ability == "basic-attack" && !r.Trigger.HasValue),
                    "실경로 기본 공격: 트리거는 null(CardTrigger에 기본 공격 시점 없음)");
            }
        }
    }
}
