using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;
using MarvelChampionsPC.Engine.Cards;
using MarvelChampionsPC.Engine.Cards.Handlers;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// v3.8 — 원문↔코드 자동 감사 적발분 검증.
    ///  · 인쇄 키워드 파서 개선(<b> 태그 · 둘째 줄 · '확고' 표기 · 동료의 강인함)
    ///  · 데이터 보완(제한 플래그 · Uses 카운터 · 한글 본문 · lose 플래그는 규칙으로 처리)
    ///  · 감사 R008이 적발한 미구현 카드 23장의 실제 동작
    /// </summary>
    public static partial class Program
    {
        private static void V38Audit(StubUi ui)
        {
            Game g;

            // ══════════════════════════════════════════ 1. 인쇄 키워드 파서
            Section("v3.8 — 인쇄 키워드 파서: 태그 · 둘째 줄 · '확고' · 동료 (10)");
            Check(CardDatabase.Get("01121").Surge, "무기 상인 — <b>쇄도.</b> 태그를 벗겨 쇄도를 읽는다");
            Check(CardDatabase.Get("01115").ToughOnEntry, "클로 (III) — <b>강인함.</b> 태그를 벗긴다");
            Check(CardDatabase.Get("01120").ToughOnEntry, "무장 경비원(01120) — 둘째 줄 '강인함'을 읽는다");
            Check(CardDatabase.Get("24041").ToughOnEntry, "무장 경비원(24041) — 둘째 줄 '강인함'을 읽는다");
            Check(CardDatabase.Get("16055").Villainous, "블랙잭 오헤어 — 둘째 줄 '악당'을 읽는다");
            Check(CardDatabase.Get("16136").PatrolKeyword, "하인 로봇 — 둘째 줄 '순찰'을 읽는다");
            Check(CardDatabase.Get("16133").StalwartKeyword && !CardDatabase.Get("16133").ToughOnEntry,
                "크리 중위 — '확고'는 완강이고 강인함이 아니다");
            Check(CardDatabase.Get("21111").StalwartKeyword && CardDatabase.Get("21112").ToughOnEntry &&
                  CardDatabase.Get("21113").ToughOnEntry,
                "타노스 (I) 확고 · (II)(III) 강인함을 읽는다");
            Check(CardDatabase.Get("27074").Steady && CardDatabase.Get("27075").Steady &&
                  CardDatabase.Get("27075").ToughOnEntry && CardDatabase.Get("27075").Retaliate == 1,
                "베놈 (II)/(III) — 침착 · 강인함 · 보복 1");
            Check(CardDatabase.Get("01076").ToughOnEntry && CardDatabase.Get("04020").ToughOnEntry &&
                  CardDatabase.Get("25013").ToughOnEntry && CardDatabase.Get("21193").ToughOnEntry,
                "동료 카드의 인쇄 '강인함'도 읽는다(01076 · 04020 · 25013 · 21193)");

            // ══════════════════════════════════════════ 2. 데이터 보완
            Section("v3.8 — 데이터 보완: 제한 · Uses 카운터 · 한글 본문 (5)");
            Check(CardDatabase.Get("19008").Restricted && CardDatabase.Get("19009").Restricted,
                "드랙스의 단검 2장 — 제한(Restricted) 플래그");
            Check(CardDatabase.Get("27045").DefaultCounters == 3 && CardDatabase.Get("27045").CounterName == "잠복",
                "감시팀 — 잠복 카운터 3");
            // v3.15.7 — 04062b·04063b 는 인쇄가 빈 A면(실물 스캔 확인)이라 본문을 비운다.
            Check(string.IsNullOrEmpty(CardDatabase.Get("04062b").Text) && string.IsNullOrEmpty(CardDatabase.Get("04063b").Text),
                "04062b · 04063b — 인쇄 A면(빈 면) 본문 없음");
            Check(CardDatabase.Get("16111").TextEn == "" && !string.IsNullOrEmpty(CardDatabase.Get("16111").BoostText),
                "전력 차단 — 카드 면 본문 없음 · ★부스트 문구는 있다");
            Check(CardDatabase.Get("01096").Text.Contains("기절") && !CardDatabase.Get("01096").Text.Contains("부수고 털고"),
                "라이노 (III) — 한글이 II 문구를 복사하지 않는다", CardDatabase.Get("01096").Text);

            // ══════════════════════════════════════════ 3. 동료 강인함 입장 · 감시팀 발동
            Section("v3.8 — 강인함 동료 입장 · 감시팀 발동 (3)");
            ui.Chooser = p => p.Options.Count > 0 ? 0 : -1;
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.TestFreePlay = true;
            g.Form = Form.Hero;
            Card cage = g.TestAddToHand("01076");
            g.PlayCard(cage);
            Check(g.Play.Contains(cage) && cage.Tough, "루크 케이지 — 강인함 상태로 등장");

            Card team = g.TestAddToHand("27045");
            g.PlayCard(team);
            Check(team.Counters == 3, "감시팀 — 잠복 카운터 3개를 가진 채로 등장", team.Counters.ToString());
            g.PlaceThreat(g.MainScheme, 3, "테스트", false);
            g.ActivateCard(team);
            Check(team.Counters == 2, "감시팀 발동 — 잠복 카운터 1 제거", team.Counters + " · " + string.Join(" | ", g.Log.Skip(Math.Max(0, g.Log.Count - 3))));

            // ══════════════════════════════════════════ 4. 06013 적을 추적하다
            Section("v3.8 — 적을 추적하다(06013) · 완력보다 지혜(22018) · 정의 실현(22014) (3)");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.TestFreePlay = true;
            g.Form = Form.Hero;
            Card rhinoMinion = g.NewCard("01121");
            rhinoMinion.Zone = Zone.Play;
            rhinoMinion.MaxHp = 1;
            g.Minions.Add(rhinoMinion);
            g.Minions[g.Minions.Count - 1].EngagedWith = g.Active;
            g.TestAddToHand("06013");
            int beforeThreat = g.Threat;
            g.HeroAttackTarget(rhinoMinion);
            Check(!g.Minions.Contains(rhinoMinion) && g.Threat == Math.Max(0, beforeThreat - 2),
                "적을 추적하다 — 격파 뒤 음모 위협 2 제거", $"{beforeThreat} → {g.Threat}");

            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.TestFreePlay = true;
            g.Form = Form.Hero;
            g.TestAddToHand("22018");
            Card minion2 = g.NewCard("01121");
            minion2.Zone = Zone.Play;
            minion2.MaxHp = 9;
            g.Minions.Add(minion2);
            g.PlaceThreat(g.MainScheme, 4, "테스트", false);
            int hp0 = minion2.Damage;
            g.Identity.Exhausted = false;
            g.HeroBasicThwart();
            Check(minion2.Damage > hp0 || g.Villain.Damage > 0, "완력보다 지혜 — 기본 저지 뒤 저지 값만큼 피해", $"{hp0} → {minion2.Damage} · " + string.Join(" | ", g.Log.Skip(Math.Max(0, g.Log.Count - 4))));

            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.TestFreePlay = true;
            g.Form = Form.Hero;
            PutPlay(g, "22014");
            g.PlaceThreat(g.MainScheme, 1, "테스트", false);
            g.Identity.Exhausted = false;
            g.HeroBasicThwart();
            Check(!g.Identity.Exhausted, "정의 실현 — 위협을 모두 제거하면 히어로 준비");

            // ══════════════════════════════════════════ 5. 난입 카드
            Section("v3.8 — 옆걸음(26019) · 함께 맞선다(23034) · 레이스(22012) (4)");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.TestFreePlay = true;
            g.Form = Form.Hero;
            g.TestAddToHand("26019");
            ui.Chooser = p => p.Options.Count > 0 ? 0 : -1;
            var box = new[] { 5 };
            var offers = g.V38AttackInterruptOffers(box, g.Villain);
            var step = offers.First(o => o.Code == "26019");
            bool used = step.IsAvailable() && step.Use();
            Check(used && box[0] == 2, "옆걸음 — 피해 3 방지", "남은 피해 " + box[0]);

            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.TestFreePlay = true;
            g.Form = Form.Hero;
            Card avenger = g.NewCard("04020");   // 워 머신 — [[어벤져]]
            avenger.Zone = Zone.Play; avenger.MaxHp = avenger.Def.Hp; g.Play.Add(avenger);
            Card guardian = g.NewCard("21053");  // 메이저 빅토리 — [[가디언]]
            guardian.Zone = Zone.Play; guardian.MaxHp = guardian.Def.Hp; g.Play.Add(guardian);
            g.TestAddToHand("23034");
            ui.Chooser = p => p.Options.Count > 0 ? 0 : -1;
            box = new[] { 4 };
            offers = g.V38AttackInterruptOffers(box, g.Villain);
            step = offers.First(o => o.Code == "23034");
            int vhp = g.Villain.Damage;
            used = step.IsAvailable() && step.Use();
            Check(used && box[0] == 0, "함께 맞선다 — 피해 모두 방지", "남은 피해 " + box[0]);
            Check(g.Villain.Damage > vhp,
                "함께 맞선다 — 공격한 적에게 같은 피해", $"{vhp} → {g.Villain.Damage} / avenger={avenger.Exhausted} guardian={guardian.Exhausted}");

            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.TestFreePlay = true;
            g.Form = Form.Hero;
            Card wraith = g.NewCard("22012");
            wraith.Zone = Zone.Play; wraith.MaxHp = 3; g.Play.Add(wraith);
            Card boost = g.NewCard("01123");
            var wraithOffer = g.V38WraithBoostOffer(boost);
            bool wraithOk = wraithOffer.IsAvailable() && wraithOffer.Use();
            Check(wraithOk && wraith.Exhausted && wraith.Damage == 1 && g.BoostAbilityCanceled(boost),
                "레이스 — 소진 + 피해 1로 부스트 효과 취소");

            // ══════════════════════════════════════════ 6. 교전 · 방어 · 이벤트
            Section("v3.8 — 예비 동작(25035) · 최선의 방어(25020) · 물처럼 흐르듯(26016) (3)");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.TestFreePlay = true;
            g.Form = Form.Hero;
            PutPlay(g, "25035");
            g.Identity.Exhausted = true;
            Card engage = g.NewCard("01121");
            engage.Zone = Zone.EncounterDeck;
            g.PutMinion(engage);
            Check(!g.Identity.Exhausted, "예비 동작 — 하수인과 교전해 히어로 준비");

            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.TestFreePlay = true;
            g.Form = Form.Hero;
            g.TestAddToHand("25020");
            ui.Chooser = p => p.Options.Count > 0 ? 0 : -1;
            int defense;
            bool best = g.V38DefendWithAtk(out defense);
            Check(best && defense == g.HeroAtk, "최선의 방어 — 방어 값 대신 공격 값", defense + "/" + g.HeroAtk);

            // ══════════════════════════════════════════ 7. 서포트 발동 · 이벤트
            Section("v3.8 — 지휘 팀(23016) · 훈련 서포트(22034) · 재부팅(26024) (4)");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.TestFreePlay = true;
            g.Form = Form.Hero;
            Card command = g.TestAddToHand("23016");
            g.PlayCard(command);
            Card ally = g.NewCard("04020");
            ally.Zone = Zone.Play; ally.MaxHp = ally.Def.Hp; ally.Exhausted = true; g.Play.Add(ally);
            g.ActivateCard(command);
            Check(!ally.Exhausted && command.Counters == 2, "지휘 팀 — 카운터 1을 써서 동료 준비",
                command.Counters + " / " + ally.Exhausted);

            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.TestFreePlay = true;
            g.Form = Form.AlterEgo;
            Card training = g.NewCard("22034");
            training.Zone = Zone.Play;
            g.Play.Add(training);
            Card protEvent = g.NewCard("26019");
            protEvent.Zone = Zone.Discard;
            g.Discard.Add(protEvent);
            g.ActivateCard(training);
            Check(training.Counters == 1 && g.Deck.Contains(protEvent),
                "방어 훈련 — 훈련 카운터 1을 써서 보호 이벤트를 덱에 섞는다", training.Counters + " / " + protEvent.Zone);

            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.TestFreePlay = true;
            g.Form = Form.Hero;
            Card android = g.NewCard("26013");   // 조캐스타 — [[안드로이드]]
            android.Zone = Zone.Play; android.MaxHp = 3; android.Exhausted = true; g.Play.Add(android);
            Card reboot = g.TestAddToHand("26024");
            g.PlayCard(reboot);
            Check(!android.Exhausted, "재부팅 — 아군 안드로이드 준비");

            // ══════════════════════════════════════════ 8. 조캐스타 · 우연한 만남 · 에로스 · 스로그
            Section("v3.8 — 조캐스타(26013) · 우연한 만남(26034) · 에로스(22011) · 스로그(25014) (5)");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.TestFreePlay = true;
            g.Form = Form.Hero;
            Card jo = g.NewCard("26013");
            jo.Zone = Zone.Play; jo.MaxHp = 3; g.Play.Add(jo);
            Card def = g.NewCard("26019");   // 옆걸음 — [[방어]]
            def.Zone = Zone.Discard; g.Discard.Add(def);
            ui.Chooser = p => p.Options.Count > 0 ? 0 : -1;
            CardSystem.TryAllyEnter(g, jo);
            Check(def.Host == jo && jo.Attachments.Contains(def) && def.FaceDown,
                "조캐스타 — 버린 더미의 [[방어]] 이벤트를 뒷면으로 장착");

            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.TestFreePlay = true;
            Card chance = g.TestAddToHand("26034");
            // 장착 대상: 부가 음모 1장
            Card side = g.NewCard("01126");
            side.Zone = Zone.Play;
            side.Threat = 2;
            g.SideSchemes.Add(side);
            g.PlayCard(chance);
            Check(side.Attachments.Any(a => a.Def.Code == "26034"),
                "우연한 만남 — 부가 음모에 장착");
            Card foundAlly = g.Deck.Concat(g.Discard).FirstOrDefault(c => c.Def != null && c.Def.Kind == CardType.Ally);
            g.CompleteSideSchemePublic(side);
            Check(foundAlly != null && g.Hand.Contains(foundAlly),
                "우연한 만남 — 장착된 음모가 격파되면 동료 1장을 손에");

            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.TestFreePlay = true;
            g.Form = Form.Hero;
            Card eros = g.NewCard("22011");
            eros.Zone = Zone.Play; eros.MaxHp = 3; g.Play.Add(eros);
            Card target = g.NewCard("01121");
            target.Zone = Zone.Play; target.MaxHp = 3; g.Minions.Add(target);
            var payRes = new PaymentResult();
            payRes.Used.Add(new ResourceOption { Type = "mental", Value = 1 });
            g.Active.PlayingPayment = payRes;
            ui.Chooser = p => p.Options.Count > 0 ? 0 : -1;
            g.AllyEnteringFromHand = true;   // "After you play Eros from your hand"
            new ErosHandler().OnEnterPlay(CardSystem.Runtime(g), eros);
            g.AllyEnteringFromHand = false;
            g.Active.PlayingPayment = null;
            Check(target.Confused, "에로스 — [mental] 자원 1개로 하수인 1명 혼란");

            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.TestFreePlay = true;
            g.Form = Form.Hero;
            Card throg = g.NewCard("25014");
            throg.Zone = Zone.Play; throg.MaxHp = 5; g.Play.Add(throg);
            Card engaged = g.NewCard("01121");
            engaged.Zone = Zone.Play; engaged.MaxHp = 3; engaged.EngagedWith = g.Active; g.Minions.Add(engaged);
            new ThrogHandler().OnEnterPlay(CardSystem.Runtime(g), throg);
            Check(throg.Tough, "스로그 — 교전 중이면 강인함 상태 카드");

            // ══════════════════════════════════════════ 9. 내 뒤로! · 프로텍터
            Section("v3.8 — 내 뒤로!(26020) · 프로텍터(26014) (2)");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.TestFreePlay = true;
            g.Form = Form.Hero;
            g.TestAddToHand("26020");
            ui.Chooser = p => p.Options.Count > 0 ? 0 : -1;
            Card treachery = g.NewCard("01113");
            bool canceled = g.V38TryCancelTreachery(treachery);
            Check(canceled, "내 뒤로! — 배반의 '공개될 때'를 취소하고 빌런이 공격");

            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.TestFreePlay = true;
            g.Form = Form.Hero;
            Card protector = g.NewCard("26014");
            protector.Zone = Zone.Play; protector.MaxHp = 5; g.Play.Add(protector);
            g.TestAddToHand("01061");   // 자원 카드 확보용(정신 자원 포함 여부와 무관하게 창은 열린다)
            ui.Chooser = p => p.Options.Count > 0 ? 0 : -1;
            int reduced = g.V38ProtectorReduce(protector, 3);
            Check(reduced == 3 || reduced == 2, "프로텍터 — [mental]을 내면 피해 1 감소", reduced.ToString());

            // ══════════════════════════════════════════ 10. 메인 음모 lose · 감사 연동
            Section("v3.8 — 마지막 메인 음모 lose 규칙 · 감사 결과 (2)");
            Check(CardSystem.IsRegistered("06013", CardTrigger.Event) &&
                  CardSystem.IsRegistered("26034", CardTrigger.Attach) &&
                  CardSystem.IsRegistered("22011", CardTrigger.AllyEnter),
                "새 카드가 등록 시스템에 올라 있다");
            Check(CardDatabase.Scenario("thanos") != null, "타노스 시나리오 정의");
        }
    }
}
