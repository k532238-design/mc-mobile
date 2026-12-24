using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// v3.15.17 — 남은 규칙 항목 I: RunReactions 직접 호출처의 공용 TriggerQueue 이관.
    ///  · 옮긴 호출처(11곳): Wave1 피해 방지·노바, Wave1B 피해 방지·방어력 보정·공격받은 뒤 반응·
    ///    부스트 공개 난입(+레이스)·배반 취소, VillainPhase 나이트크롤러·방어한 뒤 반응,
    ///    V192 형태 전환 뒤 반응. 모두 Reactions.cs의 ResolveOffersViaQueue 다리를 쓴다.
    ///  · Duo 연결: ResolveTriggerQueue가 같은 등급 묶음을 꺼낸 직후(대기 판정 뒤)
    ///    ChooseSimultaneousOrder를 불러, 2인에서 선 플레이어가 해결 순서를 정한다(RRG p.5 · p.40).
    ///  · 종류 태그는 원문대로: 08024 목표 확보만 Response("After a boost card is turned faceup")라
    ///    부스트 창에서 난입 등급 뒤에 따로 해결된다(RRG p.5 — 난입이 반응보다 먼저).
    /// 빌드/테스트 실행은 이 환경에서 불가(.NET SDK 없음) — 작성만 하고 돌리지 않았다.
    /// </summary>
    public static partial class Program
    {
        private static void V31517ITriggerQueueMigration(StubUi ui)
        {
            // ══════════════════════════════════════════ I-1. Duo 순서 연결 — 큐를 타면 선 플레이어부터
            Section("v3.15.17 — I: ResolveTriggerQueue에서 2인 동시 격발 순서 결정(RRG p.40)");
            {
                var u = new StubUi();
                Game g = NewDuo(u);
                PlayerState p1 = g.Players[0], p2 = g.Players[1];
                var order = new List<string>();
                var q = new TriggerQueue();
                // 일부러 2P 것부터 접수한다 — 큐가 선 플레이어(1P) 것부터로 바로잡아야 한다.
                q.EnqueueOffer(new ReactionOffer
                {
                    Name = "p2 능력", Card = p2.Hand[0], Kind = TriggerKind.Response, IsForced = true,
                    Available = () => true,
                    Use = () => { order.Add("p2 능력"); return true; }
                }, "테스트 격발");
                q.EnqueueOffer(new ReactionOffer
                {
                    Name = "p1 능력", Card = p1.Hand[0], Kind = TriggerKind.Response, IsForced = true,
                    Available = () => true,
                    Use = () => { order.Add("p1 능력"); return true; }
                }, "테스트 격발");
                int promptsBefore = u.Prompts.Count;
                g.ResolveTriggerQueue(q);
                Check(string.Join(",", order) == "p1 능력,p2 능력",
                    "큐 해결: 2P 것을 먼저 넣어도 선 플레이어(1P) 능력부터 해결된다",
                    string.Join(",", order));
                ChoicePrompt shown = u.Prompts.Skip(promptsBefore)
                    .FirstOrDefault(p => p.Title != null && p.Title.StartsWith("동시 격발 순서"));
                Check(shown != null && shown.PlayerIndex == 0,
                    "큐 해결: 두 플레이어 능력이 섞이면 선 플레이어에게 순서 선택 창이 뜬다",
                    shown == null ? "창 없음" : "PlayerIndex=" + shown.PlayerIndex);
                Check(q.IsEmpty, "큐 해결 뒤 큐가 빈다");
            }

            // ══════════════════════════════════════════ I-2. 1인에서는 순서 창 없이 접수 순서
            {
                var u = new StubUi();
                Game g = NewSetup(u, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
                var order = new List<string>();
                var q = new TriggerQueue();
                q.Enqueue(TriggeredAbility.ForcedResponse("a", "x", () => { order.Add("a"); return true; }));
                q.Enqueue(TriggeredAbility.ForcedResponse("b", "x", () => { order.Add("b"); return true; }));
                int promptsBefore = u.Prompts.Count;
                g.ResolveTriggerQueue(q);
                Check(string.Join(",", order) == "a,b" && u.Prompts.Count == promptsBefore,
                    "1인 큐 해결: 순서 선택 창 없이 접수 순서대로",
                    "order=" + string.Join(",", order) + " prompts+" + (u.Prompts.Count - promptsBefore));
            }

            // ══════════════════════════════════════════ I-3. 방어력 보정 난입이 큐를 탄다(전문 방어)
            Section("v3.15.17 — I: 방어력 보정 난입 — 공용 큐(전문 방어 03033)");
            {
                var u = new StubUi();
                Game g = NewSetup(u, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
                g.Hand.Clear();   // 시작 손패의 무작위 카드(필사의 방어 등)가 끼어들지 않게 비운다
                g.TestAddToHand("03033");
                u.Chooser = p => 0;
                int defense = g.OfferDefenseBoosts(1);
                Check(defense == 4 && !g.Hand.Any(c => c.Def.Code == "03033"),
                    "전문 방어: 큐를 타도 방어력 +3(1→4) 후 손패에서 버려진다",
                    "defense=" + defense);
            }

            // ══════════════════════════════════════════ I-4. 공격받은 뒤 반응이 큐를 탄다(반격)
            Section("v3.15.17 — I: 공격받은 뒤 반응 — 공용 큐(반격 08030)");
            {
                var u = new StubUi();
                Game g = NewSetup(u, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
                g.Form = Form.Hero;
                g.Hand.Clear();   // 시작 손패의 "그 값 치를 거야!"가 끼어들지 않게 비운다
                PutPlay(g, "08030");
                u.Chooser = p => 0;
                g.Villain.Damage = 0;
                g.AfterWave1BEnemyAttack(g.Villain, 2, true);
                Check(g.Villain.Damage == 2 && !g.Play.Any(c => c.Def.Code == "08030"),
                    "반격: 큐를 타도 받은 피해 2를 그대로 돌려주고 준비 카드를 버린다",
                    "villainDamage=" + g.Villain.Damage);
            }

            // ══════════════════════════════════════════ I-5. 배반 취소 난입은 공개 스코프 안에서도 바로 해결
            Section("v3.15.17 — I: 배반 취소 난입 — 공개 중에도 대기하지 않고 바로 해결(그래플링 훅)");
            {
                var u = new StubUi();
                Game g = NewSetup(u, "rhino", Difficulty.Normal, "bomb_scare", "bwid");
                g.Form = Form.Hero;
                PutPlay(g, "08008");
                Card tre = g.NewCard("01122");
                u.Chooser = p => 0;
                g.BeginRevealScope();
                bool cancelled = g.OfferWave1BTreacheryCancel(tre);
                g.EndRevealScope();
                Check(cancelled && !g.Play.Any(c => c.Def.Code == "08008")
                    && g.EncounterDiscard.Contains(tre),
                    "그래플링 훅: 공개 스코프 안에서도 큐를 타 바로 취소된다(Interrupt는 대기 대상이 아니다)",
                    "cancelled=" + cancelled);
            }

            // ══════════════════════════════════════════ I-6. 부스트 창 — 08024 목표 확보는 Response 등급으로 나중에
            Section("v3.15.17 — I: 부스트 공개 — 난입 먼저, 목표 확보(Response)는 나중에");
            {
                var u = new StubUi();
                Game g = NewSetup(u, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
                g.TestFreePlay = true;
                g.Form = Form.Hero;
                PutPlay(g, "08006");
                PutPlay(g, "08024");
                Card boost = g.NewCard("01099");   // 돌진 — 부스트 아이콘 2개 + ★부스트 능력 (01123은 아이콘 0개라 공중 곡예가 제시되지 않는다)
                u.Chooser = p => 0;
                int promptsBefore = u.Prompts.Count;
                int iconsAfter = g.OfferWave1BBoostInterrupt(2, boost, false);
                Check(iconsAfter == 0 && g.BoostAbilityCanceled(boost),
                    "부스트 공개: 공중 곡예로 아이콘 취소 + 목표 확보로 능력 취소(끝 상태는 옛 한 창과 같다)",
                    "icons=" + iconsAfter + " cancel=" + g.BoostAbilityCanceled(boost));
                int acro = u.Prompts.Skip(promptsBefore).ToList()
                    .FindIndex(p => p.Options.Any(o => o.Label != null && o.Label.Contains("공중 곡예")));
                int target = u.Prompts.Skip(promptsBefore).ToList()
                    .FindIndex(p => p.Options.Any(o => o.Label != null && o.Label.Contains("목표 확보")));
                Check(acro >= 0 && target >= 0 && acro < target,
                    "부스트 공개: 난입(공중 곡예) 창이 반응(목표 확보) 창보다 먼저 뜬다(RRG p.5)",
                    "acro=" + acro + " target=" + target);
            }

            // ══════════════════════════════════════════ I-7. 나이트크롤러 — 큐를 타도 "썼는가"가 공격 흐름에 그대로 전달
            Section("v3.15.17 — I: 나이트크롤러(동료 방어) — 큐 이관 뒤에도 피해 전부 방지");
            {
                var u = new StubUi();
                Game g = NewSetup(u, "rhino", Difficulty.Normal, "bomb_scare", "colossus");
                g.Form = Form.Hero;
                Card nc = g.NewCard("32011");
                nc.Zone = Zone.Play; nc.MaxHp = nc.Def.Hp; g.Play.Add(nc);
                g.Hand.Clear();
                g.TestAddToHand("01088");   // 에너지 자원
                g.Identity.Damage = 0;
                u.Chooser = p => p.Mode == ChoiceMode.Defense ? p.IndexOfTag("ally") : 0;
                g.AttackPlayerCore(3, false, false, "테스트");
                Check(g.Hand.Any(c => c.Def.Code == "32011") && !g.Play.Any(c => c.Def.Code == "32011"),
                    "나이트크롤러: 동료 방어에서 피해를 모두 방지하고 손으로 돌아간다",
                    "hand=" + g.Hand.Any(c => c.Def.Code == "32011"));
                Check(g.Identity.Damage == 0,
                    "나이트크롤러: 방지 뒤 히어로는 피해를 받지 않는다",
                    "damage=" + g.Identity.Damage);
            }
        }
    }
}
