using System;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// v3.15.18 — 남은 규칙 항목 E(단건 Choose 반응 큐 이관) · F(핸들러 밖 직접 공개 스코프).
    ///  · E: OfferBlackWidow(01075)·OfferGetBehindMe(01078/05013)·V38TryCancelTreachery(26020)·
    ///    W5FOfferEncounterCancel(30005/31020)·V193OfferEncounterCancel(15006/14018·15018)·
    ///    OfferWave1BSurgeDraw(08033)·V38DefendWithAtk(25020)는 원문이 Interrupt라 공용 격발
    ///    큐에 Interrupt 등급으로 태그해 공개 도중에 해결하고, V192OfferMoxie(12016)는 원문이
    ///    Hero Response라 Response 등급으로 태그해 공개 중이면 공개 뒤로 미룬다
    ///    (RRG v1.8 p.5 동시 타이밍 우선순위 · p.38 REVEAL). 다리는 Reactions.cs의
    ///    ResolveSingleOfferViaQueue — 한 번만 묻고(같은 카드가 또 있어도 재질문 없음),
    ///    두 장 순차 취소(현실 왜곡→질서와 혼돈)는 거절 시 다음 카드를 묻는 옛 흐름 유지.
    ///  · F: DuoCards(11029·04111)·Hood(24018)·Wave64(36032·36036)·Wave65(37029·37033·
    ///    38029·38034)·Wave6Scenarios(자석 카운터·W6RevealFromEncounter)의 직접
    ///    ResolveEncounter() 공개에 BeginRevealScope/EndRevealScope(try/finally)를 적용.
    /// 등록: Program.cs의 실행 목록에 V31518EF(ui); 한 줄을 추가할 것(이 파일은 등록만
    /// 남기고 Program.cs는 건드리지 않았다 — 다른 에이전트 담당 파일과 겹치지 않게).
    /// 빌드/테스트 실행은 사용자 결정으로 하지 않았다 — 작성만 했다.
    /// </summary>
    public static partial class Program
    {
        private static void V31518EF(StubUi ui)
        {
            // ══════════════════════════════════════════ E-1. 다리 자체 — Interrupt는 공개 도중, Response는 공개 뒤
            Section("v3.15.18 — E: 단건 offer 다리 — 등급별 공개 중 해결/대기(RRG p.5 · p.38)");
            {
                var u = new StubUi();
                Game g = NewSetup(u, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
                u.Chooser = p => 0;

                int interruptUses = 0;
                g.BeginRevealScope();
                bool interruptUsed = g.ResolveSingleOfferViaQueue(new ReactionOffer
                {
                    Label = "사용한다",
                    Title = "테스트 난입",
                    Available = () => true,   // 써도 계속 쓸 수 있는 것처럼 둔다 — 재질문 방지 확인용
                    Use = () => { interruptUses++; return true; }
                }, "테스트 격발", TriggerKind.Interrupt);
                Check(interruptUsed && interruptUses == 1,
                    "Interrupt 단건: 공개 스코프 안에서도 바로 해결되고, Available이 계속 참이어도 한 번만 묻는다",
                    "used=" + interruptUsed + " uses=" + interruptUses);

                int responseUses = 0;
                bool responseUsedNow = g.ResolveSingleOfferViaQueue(new ReactionOffer
                {
                    Label = "사용한다",
                    Title = "테스트 반응",
                    Available = () => true,
                    Use = () => { responseUses++; return true; }
                }, "테스트 격발", TriggerKind.Response);
                Check(!responseUsedNow && responseUses == 0,
                    "Response 단건: 공개 중에는 해결하지 않고 대기한다(패기 12016이 이 경로)",
                    "usedNow=" + responseUsedNow + " uses=" + responseUses);
                g.EndRevealScope();
                Check(responseUses == 1,
                    "Response 단건: 공개가 끝나면 대기 큐에서 한 번 해결된다",
                    "uses=" + responseUses);
            }

            // ══════════════════════════════════════════ E-2. 블랙 위도우 취소 — 공개 도중 해결
            Section("v3.15.18 — E: 블랙 위도우(01075) 취소 난입 — 큐를 타도 공개 도중 해결");
            {
                var u = new StubUi();
                Game g = NewSetup(u, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
                g.Form = Form.Hero;
                PutPlay(g, "01075");
                Card bw = g.Play.First(c => c.Def.Code == "01075");
                bw.MaxHp = bw.Def.Hp;
                g.Hand.Clear();
                Card men = g.NewCard("01089"); men.Zone = Zone.Hand; g.Hand.Add(men);   // 천재 = 정신 2
                Card tre = g.NewCard("01186"); g.EncounterDeck.Insert(0, tre);          // 전진 (배반)
                Card second = g.NewCard("01101"); g.EncounterDeck.Insert(1, second);    // 하이드라 용병
                u.Chooser = p => 0;
                g.RevealEncounterCard("테스트 공개");
                Check(bw.Exhausted && g.EncounterDiscard.Contains(tre) && g.Minions.Any(m => m.Def.Code == "01101"),
                    "블랙 위도우: 큐를 타도 취소 후 소진·취소 카드 버림·대신 공개한 카드 처리");
                Check(u.Prompts.Count(p => p.Title == "블랙 위도우") == 1,
                    "블랙 위도우: 창은 한 번만 뜬다",
                    "prompts=" + u.Prompts.Count(p => p.Title == "블랙 위도우"));
            }

            // ══════════════════════════════════════════ E-3. 현실 왜곡 거절 → 질서와 혼돈 순차 질문
            Section("v3.15.18 — E: 현실 왜곡(15006) 거절 시 질서와 혼돈(14018)을 이어서 묻는다");
            {
                var u = new StubUi();
                Game g = NewSetup(u, "rhino", Difficulty.Normal, "bomb_scare", "scarlet-witch");
                g.Form = Form.Hero;
                PutPlay(g, "15002");   // 퀵실버 동료 — 질서와 혼돈(14018)은 팀업(퀵실버+스칼렛 위치)이라 둘 다 플레이에 있어야 한다
                Card reality = GiveCard(g, "15006");
                Card chaos = g.TestAddToHand("14018");
                Card treach = g.NewCard("01133");   // 대혼란의 지배자들 (배반)
                int vBefore = g.Villain.Damage;
                u.Chooser = p => p.Title == "현실 왜곡" ? -1 : (p.Title == "질서와 혼돈" ? 0 : -1);
                bool canceled = g.V193OfferEncounterCancel(treach);
                Check(canceled && g.Hand.Contains(reality) && !g.Hand.Contains(chaos)
                      && g.EncounterDiscard.Contains(treach) && g.Villain.Damage == vBefore + 2,
                    "현실 왜곡 거절 → 질서와 혼돈으로 취소 + 빌런 피해 2 (순차 질문 유지)");
            }

            // ══════════════════════════════════════════ E-4. 첩보 · 최선의 방어
            Section("v3.15.18 — E: 첩보(08033) 쇄도 난입 · 최선의 방어(25020) 방어 난입");
            {
                var u = new StubUi();
                Game g = NewSetup(u, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
                g.Form = Form.Hero;
                PutPlay(g, "08033");
                int handBefore = g.Hand.Count;
                u.Chooser = p => 0;
                bool drew = g.OfferWave1BSurgeDraw();
                Check(drew && g.Hand.Count == handBefore + 2 && !g.Play.Any(c => c.Def.Code == "08033"),
                    "첩보: 큐를 타도 버리고 카드 2장",
                    "hand " + handBefore + "→" + g.Hand.Count);

                var u2 = new StubUi();
                Game g2 = NewSetup(u2, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
                g2.TestFreePlay = true;
                g2.Form = Form.Hero;
                g2.TestAddToHand("25020");
                u2.Chooser = p => p.Options.Count > 0 ? 0 : -1;
                int defense;
                bool best = g2.V38DefendWithAtk(out defense);
                Check(best && defense == g2.HeroAtk,
                    "최선의 방어: 큐를 타도 방어 값 대신 공격 값",
                    defense + "/" + g2.HeroAtk);
            }

            // ══════════════════════════════════════════ F-1. 직접 공개 스코프 — 해결 후 깊이 균형·중첩
            Section("v3.15.18 — F: 핸들러 밖 직접 공개 스코프(Wave65 아발론의 전령 · Wave6 찾아 공개)");
            {
                var u = new StubUi();
                Game g = NewSetup(u, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
                g.Form = Form.Hero;
                u.Chooser = p => 0;
                Card exodus = g.NewCard("37032"); exodus.Zone = Zone.EncounterDeck;
                g.EncounterDeck.Insert(0, exodus);
                g.W65HeraldDefeated();
                Check(g.Minions.Contains(exodus) && !g.IsRevealing,
                    "아발론의 전령(37033): 엑소더스를 찾아 공개해 교전시키고, 공개 스코프가 닫힌다");

                // 이미 공개 중이면 중첩 — 바깥 스코프가 닫힐 때까지 IsRevealing 유지.
                Card minion = g.NewCard("01101"); minion.Zone = Zone.EncounterDeck;
                g.EncounterDeck.Insert(0, minion);
                g.BeginRevealScope();
                bool found = g.W6RevealFromEncounter("01101", "테스트");
                Check(found && g.Minions.Contains(minion) && g.IsRevealing,
                    "찾아 공개(W6RevealFromEncounter): 바깥 공개 안에서는 중첩돼 스코프가 유지된다");
                g.EndRevealScope();
                Check(!g.IsRevealing, "바깥 공개가 끝나면 스코프가 닫히고 대기 반응이 플러시된다");
            }
        }
    }
}
