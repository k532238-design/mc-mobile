using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// v3.15.16 — 공개 과정 반응 대기 큐(항목 5) + 해결 기록 장부(항목 4).
    ///  · 공개 중: Response·결과 피해 등급은 대기, 난입·공개될 때는 지금 해결. 공개가 끝나면
    ///    대기한 반응을 순서대로 해결한다(RRG v1.8 p.38 REVEAL).
    ///  · 장부: 같은 활성화의 부스트 ★를 두 번 해결하지 않고, 같은 공개의 When Revealed를
    ///    두 번 디스패치하지 않는다. 의도된 재해결(언론 보도)은 세대를 올린다.
    /// 빌드/테스트 실행은 이 환경에서 불가(.NET SDK 없음) — 작성만 하고 돌리지 않았다.
    /// </summary>
    public static partial class Program
    {
        private static void V31516LedgerReveal(StubUi ui)
        {
            // ══════════════════════════════════════════ 1. 공개 중 공용 큐 — 반응은 대기, 난입·공개는 즉시
            Section("v3.15.16 — 공개 대기: 반응은 대기, 난입·공개될 때는 지금 해결");
            {
                var u = new StubUi();
                Game g = NewSetup(u, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
                var order = new List<string>();
                g.BeginRevealScope();
                var q = new TriggerQueue();
                q.Enqueue(TriggeredAbility.OptionalResponse("response", "after reveal",
                    () => { order.Add("response"); return true; }));
                q.Enqueue(TriggeredAbility.ForcedInterrupt("interrupt", "when would take damage",
                    () => { order.Add("interrupt"); return true; }));
                q.Enqueue(TriggeredAbility.WhenRevealed("when-revealed", "reveal",
                    () => { order.Add("when-revealed"); return true; }));
                g.ResolveTriggerQueue(q);
                Check(string.Join(",", order) == "interrupt,when-revealed",
                    "공개 중: 난입·공개될 때는 해결되고 반응은 아직 해결되지 않는다",
                    string.Join(",", order));
                Check(q.IsEmpty, "공개 중: 반응 등급은 대기 큐로 옮겨져 원래 큐가 빈다");
                Check(g.IsRevealing, "공개 중: 공개 범위가 열려 있다");
                g.EndRevealScope();
                Check(string.Join(",", order) == "interrupt,when-revealed,response",
                    "공개 뒤: 대기한 반응이 순서대로 해결된다",
                    string.Join(",", order));
                Check(!g.IsRevealing, "공개 뒤: 공개 범위가 닫힌다");
            }

            // ══════════════════════════════════════════ 2. 공개 중 반응 창 — 직접 RunReactions도 대기, 난입은 통과
            Section("v3.15.16 — 공개 대기: 직접 반응 창도 대기, 난입 창은 통과");
            {
                var u = new StubUi();
                u.Chooser = p => 0;
                Game g = NewSetup(u, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
                bool responseUsed = false;
                var offer = new ReactionOffer
                {
                    Name = "테스트 반응", Label = "대기 뒤 해결", Code = "test-response",
                    Kind = TriggerKind.Response, IsForced = false,
                    Available = () => true,
                    Use = () => { responseUsed = true; return true; }
                };
                g.BeginRevealScope();
                bool r = g.RunReactions("반응!", new List<ReactionOffer> { offer });
                Check(!r && !responseUsed, "공개 중 반응 창은 대기하고 바로 쓰지 않는다");
                g.EndRevealScope();
                Check(responseUsed, "공개 뒤 대기한 반응이 해결된다");

                bool interruptUsed = false;
                var ioffer = new ReactionOffer
                {
                    Name = "테스트 난입", Label = "바로 해결", Code = "test-interrupt",
                    Kind = TriggerKind.Interrupt, IsForced = false,
                    Available = () => true,
                    Use = () => { interruptUsed = true; return true; }
                };
                g.BeginRevealScope();
                bool r2 = g.RunReactions("난입!", new List<ReactionOffer> { ioffer }, "넘어간다", null, true);
                Check(r2 && interruptUsed, "공개 중 난입 창은 도중에 해결된다");
                g.EndRevealScope();
                Check(!g.IsRevealing, "난입 뒤에도 공개 범위가 닫힌다");
            }

            // ══════════════════════════════════════════ 3. 장부 기본 동작 — 기록·차단·범위별 비우기
            Section("v3.15.16 — 장부: 기록·차단·범위별 비우기");
            {
                var u = new StubUi();
                Game g = NewSetup(u, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
                Check(g.TryMarkResolved("boost:unit-test-1"), "장부: 처음 기록은 성공한다");
                Check(!g.TryMarkResolved("boost:unit-test-1"), "장부: 같은 키 두 번은 차단된다");
                Check(g.IsResolved("boost:unit-test-1"), "장부: 기록된 키는 해결됐다고 조회된다");
                Check(!g.IsResolved("boost:other"), "장부: 기록 안 된 키는 해결 안 됐다고 조회된다");
                Check(!g.TryMarkResolved(null) && !g.TryMarkResolved(""), "장부: 빈 키는 기록하지 않는다");
                Check(g.TryMarkResolved("reveal:keep-1"), "장부: 다른 범위 키도 기록된다");
                g.ClearResolveLedger("boost");
                Check(g.TryMarkResolved("boost:unit-test-1"), "장부: 범위 비우기 뒤 같은 키를 다시 기록할 수 있다");
                Check(g.IsResolved("reveal:keep-1"), "장부: 범위 비우기는 다른 범위를 건드리지 않는다");
            }

            // ══════════════════════════════════════════ 4. 부스트 실경로 — 피해 전 해결 뒤 본 해결이 또 놓지 않는다
            // 무기 상인(01121)은 피해 전 해결(PreDamage)과 본 해결 인라인 switch 양쪽에 있다.
            // 장부 없이 본 해결이 또 PutMinion을 부르면 같은 하수인이 Minions에 두 번 들어간다.
            Section("v3.15.16 — 장부: 부스트 무기 상인을 두 번 놓지 않는다");
            {
                var u = new StubUi();
                u.Chooser = p => 0;
                Game g = NewSetup(u, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
                g.Form = Form.Hero;
                Card dealer = g.NewCard("01121");
                g.BoostCards.Add(dealer);
                g.ResolveBoostEffectsPreDamage();
                Check(g.Minions.Count(m => ReferenceEquals(m, dealer)) == 1,
                    "피해 전 해결: 무기 상인이 하수인으로 1번 들어온다",
                    g.Minions.Count(m => ReferenceEquals(m, dealer)).ToString());
                Check(g.IsResolved("boost:" + dealer.Uid), "피해 전 해결: 장부에 기록된다");
                g.ResolveBoostEffects(false);
                Check(g.Minions.Count(m => ReferenceEquals(m, dealer)) == 1,
                    "본 해결: 이미 해결한 무기 상인을 또 놓지 않는다",
                    g.Minions.Count(m => ReferenceEquals(m, dealer)).ToString());
                Check(g.BoostCards.Count == 0, "본 해결 뒤 부스트 줄이 비워진다");
            }

            // ══════════════════════════════════════════ 5. 공개 시 장부 배선 — 같은 공개에서 쇼커 When Revealed 두 번 디스패치
            // 쇼커(01103): 공개될 때 히어로 형태면 피해 1. 같은 세대에서는 두 번째 디스패치가 막히고,
            // 세대를 올리면(언론 보도 재해결 모형) 다시 해결된다.
            Section("v3.15.16 — 장부: 같은 공개의 When Revealed를 두 번 해결하지 않는다");
            {
                var u = new StubUi();
                u.Chooser = p => 0;
                Game g = NewSetup(u, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
                g.Form = Form.Hero;
                g.Identity.Damage = 0;
                g.BeginRevealScope();
                Card shocker = g.NewCard("01103");
                bool h1 = MarvelChampionsPC.Engine.Cards.CardSystem.TryMinionEnter(g, shocker, null, null, true);
                Check(h1, "쇼커 When Revealed 디스패치가 처리된다");
                Check(g.Identity.Damage == 1, "첫 디스패치: 피해 1", g.Identity.Damage.ToString());
                bool h2 = MarvelChampionsPC.Engine.Cards.CardSystem.TryMinionEnter(g, shocker, null, null, true);
                Check(h2, "같은 공개에서 두 번째 디스패치는 이미 해결됐다고 돌려준다");
                Check(g.Identity.Damage == 1, "두 번째 디스패치는 피해를 또 주지 않는다", g.Identity.Damage.ToString());
                g.NextRevealGeneration();
                bool h3 = MarvelChampionsPC.Engine.Cards.CardSystem.TryMinionEnter(g, shocker, null, null, true);
                Check(h3 && g.Identity.Damage == 2, "새 세대(언론 보도 재해결 모형)에서는 다시 해결된다",
                    g.Identity.Damage.ToString());
                g.EndRevealScope();
            }

            // ══════════════════════════════════════════ 6. 실제 공개 스모크 — 쇼커를 진짜로 공개한다
            Section("v3.15.16 — 실제 공개: 쇼커 공개가 한 번만 해결되고 범위가 닫힌다");
            {
                var u = new StubUi();
                u.Chooser = p => 0;
                Game g = NewSetup(u, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
                g.Form = Form.Hero;
                g.Identity.Damage = 0;
                int genBefore = g.RevealGeneration;
                Card shocker = g.NewCard("01103");
                shocker.Zone = Zone.EncounterDeck;
                g.RevealDealtEncounterCard(shocker, "테스트 공개", null);
                Check(g.Minions.Contains(shocker), "실제 공개: 쇼커가 하수인으로 플레이에 들어온다");
                Check(g.RevealGeneration == genBefore + 1, "실제 공개: 세대가 1 오른다",
                    genBefore + "→" + g.RevealGeneration);
                Check(!g.IsRevealing, "실제 공개: 끝나면 공개 범위가 닫힌다");
                Check(g.Identity.Damage == 1, "실제 공개: 쇼커 When Revealed 피해 1이 한 번만 들어간다",
                    g.Identity.Damage.ToString());
            }
        }
    }
}
