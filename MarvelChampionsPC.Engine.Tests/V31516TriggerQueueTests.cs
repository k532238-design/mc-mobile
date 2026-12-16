using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// v3.15.16 — 동시 격발 우선순위 공용 큐 (RRG v1.8 p.5 · p.13 · p.20).
    ///  · TriggerQueue 정렬: 상수 → 상태 강제 난입 → 강제 난입 → 난입 → 부스트/공개
    ///    → 강제 반응 → 반응 → 결과 피해. 같은 등급 안은 접수 순서(FIFO).
    ///  · ResolveTriggerQueue: 강제 항목은 선택 창 없이 자동 해결, 선택형은 한 창에 모아 묻는다.
    ///  · 공격 해결: 강제(보복) → 일반 반응(승리의 순간) 순서 + 보복으로 쓰러진 헐크의 강제 반응.
    ///  · 조우 공개: 2인 조우 단계에서 서지 연쇄도 같은 플레이어 차례 안에서 공개된다.
    /// 빌드/테스트 실행은 이 환경에서 불가(.NET SDK 없음) — 작성만 하고 돌리지 않았다.
    /// </summary>
    public static partial class Program
    {
        private static void V31516TriggerQueue(StubUi ui)
        {
            // ══════════════════════════════════════════ 1. 큐 정렬 — RRG p.5 전 등급
            Section("v3.15.16 — 공용 큐: RRG p.5 등급 순서");
            {
                var order = new List<string>();
                var q = new TriggerQueue();
                Func<string, TriggerKind, bool, bool, TriggeredAbility> mk = (name, kind, forced, status) =>
                    new TriggeredAbility
                    {
                        Name = name, Kind = kind, Forced = forced, StatusCard = status,
                        Resolve = () => { order.Add(name); return true; }
                    };
                // 일부러 뒤섞어서 넣는다 — 정렬이 등급을 바로잡아야 한다.
                q.Enqueue(mk("response", TriggerKind.Response, false, false));
                q.Enqueue(mk("forced-response", TriggerKind.Response, true, false));
                q.Enqueue(mk("interrupt", TriggerKind.Interrupt, false, false));
                q.Enqueue(mk("forced-interrupt", TriggerKind.Interrupt, true, false));
                q.Enqueue(mk("status-forced-interrupt", TriggerKind.Interrupt, true, true));
                q.Enqueue(mk("when-revealed", TriggerKind.BoostOrWhenRevealed, false, false));
                q.Enqueue(mk("consequential", TriggerKind.Consequential, false, false));
                q.Enqueue(mk("constant", TriggerKind.Constant, false, false));
                q.ResolveAll();
                Check(string.Join(",", order) ==
                    "constant,status-forced-interrupt,forced-interrupt,interrupt,when-revealed,forced-response,response,consequential",
                    "큐 정렬: 상수 → 상태 강제 난입 → 강제 난입 → 난입 → 공개 → 강제 반응 → 반응 → 결과 피해",
                    string.Join(",", order));
                Check(q.IsEmpty, "큐 정렬: 해결 뒤 큐가 빈다");
            }

            // ══════════════════════════════════════════ 2. 같은 등급 안은 접수 순서(FIFO)
            {
                var order = new List<string>();
                var q = new TriggerQueue();
                q.Enqueue(TriggeredAbility.OptionalResponse("first", "after attack",
                    () => { order.Add("first"); return true; }));
                q.Enqueue(TriggeredAbility.OptionalResponse("second", "after attack",
                    () => { order.Add("second"); return true; }));
                q.Enqueue(TriggeredAbility.OptionalResponse("third", "after attack",
                    () => { order.Add("third"); return true; }));
                q.ResolveAll();
                Check(string.Join(",", order) == "first,second,third",
                    "같은 등급 안은 먼저 들어온 순서대로", string.Join(",", order));
            }

            // ══════════════════════════════════════════ 3. 강제 먼저 — 선택형 거절해도 강제만 해결
            Section("v3.15.16 — 공용 큐: 강제 자동 해결(RRG p.20)");
            {
                var u = new StubUi();
                Game g = NewSetup(u, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
                var order = new List<string>();
                int promptsBefore = u.Prompts.Count;
                int promptsAtForced = -1;
                var forcedOffer = new ReactionOffer
                {
                    Name = "강제 반응", Label = "자동 해결", Code = "test-forced",
                    Kind = TriggerKind.Response, IsForced = true,
                    Available = () => true,
                    Use = () => { promptsAtForced = u.Prompts.Count - promptsBefore; order.Add("forced"); return true; }
                };
                var optionalOffer = new ReactionOffer
                {
                    Name = "선택 반응", Label = "거절됨", Code = "test-optional",
                    Kind = TriggerKind.Response, IsForced = false,
                    Available = () => true,
                    Use = () => { order.Add("optional"); return true; }
                };
                var q = new TriggerQueue();
                q.EnqueueOffer(optionalOffer, "after attack");   // 선택형을 먼저 넣어도
                q.EnqueueOffer(forcedOffer, "after attack");     // 강제가 먼저 해결돼야 한다
                u.Chooser = p => -1;   // 선택형은 전부 거절
                g.ResolveTriggerQueue(q);
                Check(order.Count == 1 && order[0] == "forced",
                    "강제 반응이 선택 반응보다 먼저, 선택형을 거절해도 강제는 해결된다",
                    string.Join(",", order));
                Check(promptsAtForced == 0, "강제 반응은 선택 창이 뜨기 전에 해결된다",
                    promptsAtForced.ToString());
                Check(q.IsEmpty, "강제+선택 해결 뒤 큐가 빈다");
            }

            // ══════════════════════════════════════════ 4. 공격 해결 — 격파된 보복 하수인은 보복하지 않는다
            // RRG Retaliate: "공격이 해결된 뒤에도 플레이 영역에 있어야" 보복 피해를 준다.
            // 보복 1 하수인(01172 위플래시, 체력 1로 맞춤)을 격파하면 보복은 발동하지 않고,
            // 승리의 순간(초과 피해 1만큼 치료)은 치료할 피해가 없어 최종 피해 0으로 남는다.
            // (보복→반응 순서는 아래 5번 헐크 케이스가 살아남은 보복 대상으로 검증한다.)
            Section("v3.15.16 — 공격 해결: 보복(강제) → 승리의 순간(선택)");
            {
                var u = new StubUi();
                Game g = NewSetup(u, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
                g.Form = Form.Hero;
                u.Chooser = p => 0;   // 승리의 순간을 쓴다
                Card moment = g.NewCard("12030");
                moment.Zone = Zone.Hand;
                g.Hand.Add(moment);
                Card victim = g.NewCard("01172");   // 위플래시 — 보복 1, 체력 4 → 1로 맞춤
                victim.Zone = Zone.Play;
                g.Minions.Add(victim);
                victim.MaxHp = 1;
                victim.Damage = 0;
                g.Identity.Damage = 0;
                g.Identity.Exhausted = false;
                g.HeroAttackTarget(victim);
                Check(!g.Minions.Contains(victim), "보복 하수인 격파", g.Minions.Contains(victim).ToString());
                Check(g.Identity.Damage == 0,
                    "격파된 보복 하수인은 보복하지 않아 최종 히어로 피해 0",
                    g.Identity.Damage.ToString());
                Check(!g.Hand.Contains(moment) && g.Discard.Contains(moment), "승리의 순간은 쓰고 버려진다");
                Check(!g.Log.Any(l => l.Contains("보복 1:")), "격파된 하수인의 보복 로그가 없다");
            }

            // ══════════════════════════════════════════ 5. 보복으로 쓰러진 헐크의 강제 반응
            // 헐크(01050, 체력 5)를 피해 4인 상태로 위플래시(보복 1)에 공격시키면 보복으로 격파되지만,
            // "공격한 뒤" 강제 반응은 격발돼 덱 맨 위 카드를 버려야 한다(2026-12-12 결정).
            Section("v3.15.16 — 보복으로 쓰러져도 동료의 공격한 뒤 강제 반응은 발동한다");
            {
                var u = new StubUi();
                Game g = NewSetup(u, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
                g.Form = Form.Hero;
                u.Chooser = p => 0;
                Card hulk = g.NewCard("01050");
                hulk.Zone = Zone.Play;
                g.Play.Add(hulk);
                hulk.MaxHp = hulk.Def.Hp;
                hulk.Damage = 4;   // 남은 체력 1
                Card whip = g.NewCard("01172");   // 위플래시 — 보복 1, 체력 4
                whip.Zone = Zone.Play;
                g.Minions.Add(whip);
                whip.MaxHp = whip.Def.Hp;
                whip.Damage = 0;
                Card top = g.Deck[0];
                int discardBefore = g.Discard.Count;
                g.AllyAttack(hulk, whip);
                Check(!g.Play.Contains(hulk), "헐크는 보복 1로 격파된다");
                Check(g.Discard.Count > discardBefore && g.Discard.Contains(top),
                    "보복으로 쓰러져도 헐크 강제 반응이 덱 맨 위 카드를 버린다",
                    "버린 더미 +" + (g.Discard.Count - discardBefore));
                Check(g.Log.Any(l => l.Contains("헐크 — 덱 맨 위")), "헐크 강제 반응 로그가 남는다");
                int retaliateAt = g.Log.FindIndex(l => l.Contains("보복"));
                int hulkAt = g.Log.FindIndex(l => l.Contains("헐크 — 덱 맨 위"));
                Check(retaliateAt >= 0 && hulkAt > retaliateAt,
                    "로그 순서: 보복 → 헐크 강제 반응",
                    retaliateAt + " < " + hulkAt);
            }

            // ══════════════════════════════════════════ 6. 조우 공개 — 2인 서지 연쇄
            // 배분은 전원에게 먼저 하고(원작 조우 단계) 공개는 플레이어 순서대로 한다.
            // P1이 01106(쇄도)을 공개하면 뒷면으로 01102를 받고, 같은 P1 차례 안에서
            // 뒷면 줄을 비운 뒤에야 P2 차례(배분 때 받은 01101)로 넘어간다.
            Section("v3.15.16 — 조우 공개: 서지 연쇄도 같은 플레이어 차례 안에서");
            {
                var u = new StubUi();
                Game g = NewDuoForV201(u);
                g.TestFreePlay = true;
                g.SideSchemes.Clear();
                foreach (PlayerState p in g.Players) p.Play.RemoveAll(c => c.Def != null && c.Def.Hazard > 0);
                g.FirstPlayerIndex = 0;
                g.Players[0].Form = Form.AlterEgo;
                g.EncounterDeck.Clear();
                g.EncounterDiscard.Clear();
                // 덱 맨 위부터: P1 배분 01106(쇄도) → P2 배분 01101 → 쇄도로 P1 뒷면 01102
                foreach (string code in new[] { "01102", "01101", "01106" })
                {
                    Card c = g.NewCard(code);
                    c.Zone = Zone.EncounterDeck;
                    g.EncounterDeck.Insert(0, c);
                }
                int revBefore = u.Prompts.Count(p => p.Mode == ChoiceMode.EncounterReveal);
                g.DealEncounterCards();
                List<ChoicePrompt> reveals = u.Prompts.Skip(revBefore)
                    .Where(p => p.Mode == ChoiceMode.EncounterReveal).ToList();
                List<string> codes = reveals.Select(p => p.PickedCard != null ? p.PickedCard.Def.Code : "?").ToList();
                List<int> owners = reveals.Select(p => p.PlayerIndex).ToList();
                Check(reveals.Count == 3, "2인 조우: 3장이 모두 공개된다", reveals.Count.ToString());
                Check(codes.Count == 3 && codes[0] == "01106" && codes[1] == "01102" && codes[2] == "01101",
                    "2인 조우: P1 쇄도 카드 → 그 플레이어의 서지 카드 → P2 카드 순서",
                    string.Join(",", codes));
                Check(owners.Count == 3 && owners[0] == 0 && owners[1] == 0 && owners[2] == 1,
                    "2인 조우: P1 카드를 다 공개한 뒤 P2 차례", string.Join(",", owners));
                Check(g.Players[0].FacedownEncounters.Count == 0 && g.Players[1].FacedownEncounters.Count == 0,
                    "2인 조우: 공개 뒤 양쪽 뒷면 줄이 빈다");
            }
        }
    }
}
