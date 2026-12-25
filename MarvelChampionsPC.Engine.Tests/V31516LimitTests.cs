using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;
using MarvelChampionsPC.Engine.Cards;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// v3.15.16 — Limit once per 공용 게이트(RRG p.26-27 Limit).
    ///
    /// 확인하는 것:
    ///  1. cards.json 전수 추출 표(78장 · 79개 능력, Wave 9까지)가 코드와 어긋나지 않는다.
    ///     (구간52 E1 — 추출에서 빠져 있던 53001b 같은 깃털의 새들을 등록해 77/78 → 78/79)
    ///  2. card_effects.json "limit" 선택 필드가 기존 스키마 1을 깨지 않고 파싱된다.
    ///  3. 디스패치 게이트가 개시 시점에 차감하고, 두 번째 사용을 플레이 전에 막는다(17015·19030·14005).
    ///  4. 단계 한도는 페이즈가 바뀌면 다시 쓸 수 있다(19030 에포크 · 가모라 기교 페이즈 종료 초기화).
    ///  5. 취소돼도 한도가 소진된다(가모라 기교 — 대상 고르기 취소 후에도 소진 유지).
    /// </summary>
    public static partial class Program
    {
        private static void V31516LimitOncePer(StubUi ui)
        {
            // ══════════════════════════════════════════ 1. 레지스트리 전수
            Section("v3.15.16 — Limit 표: 78장 · 79개 능력");
            Check(LimitRegistry.ByCode.Count == 80, "Limit 표 80장(Wave 10 티그라·헐클링 일상 행동 2장 포함, 구간55 E11)", LimitRegistry.ByCode.Count.ToString());
            Check(LimitRegistry.RuleCount == 81, "Limit 규칙 81개(가모라 기교·정밀함 2개 포함, Wave 10까지)",
                LimitRegistry.RuleCount.ToString());
            foreach (KeyValuePair<string, List<LimitRule>> kv in LimitRegistry.ByCode)
            {
                Check(CardDatabase.All.ContainsKey(kv.Key), "Limit 카드 존재 " + kv.Key);
                foreach (LimitRule r in kv.Value)
                    Check(r.Max == 1, "Limit 횟수 1회 " + kv.Key + "/" + r.Ability, r.Max.ToString());
            }
            LimitRule blaze = LimitRegistry.For("17015", CardTrigger.Event);
            Check(blaze != null && blaze.Period == LimitPeriod.Round && blaze.Scope == LimitScope.PerTitle,
                "17015 영광의 불꽃 — 라운드·제목별");
            LimitRule bringIt = LimitRegistry.For("19030", CardTrigger.Event);
            Check(bringIt != null && bringIt.Period == LimitPeriod.Phase && bringIt.Scope == LimitScope.PerTitle,
                "19030 덤벼! — 단계·제목별");
            LimitRule finesse = LimitRegistry.ForAbility("18001a", "finesse");
            LimitRule precision = LimitRegistry.ForAbility("18001a", "precision");
            Check(finesse != null && precision != null && !object.ReferenceEquals(finesse, precision) &&
                finesse.Period == LimitPeriod.Phase && precision.Period == LimitPeriod.Phase,
                "18001a 가모라 — 기교·정밀함 각 단계 1회");
            Check(LimitRegistry.ByCode["04031a"][0].Scope == LimitScope.PerAspect,
                "04031a 스파이더우먼 — 성향마다 따로");
            Check(LimitRegistry.ByCode["04104"][0].Enforced == false &&
                LimitRegistry.ByCode["04134"][0].Enforced == false,
                "04104·04134 공격/활성화당 1회 — 강제하지 않음(해결 뒤 스스로 버려짐)");
            int eventRules = 0;
            foreach (List<LimitRule> v in LimitRegistry.ByCode.Values)
                foreach (LimitRule r in v)
                    if (r.Trigger.HasValue && r.Trigger.Value == CardTrigger.Event)
                    {
                        eventRules++;
                        Check(CardDatabase.All[r.Code].Kind == CardType.Event, "게이트 대상은 이벤트 " + r.Code);
                    }
            Check(eventRules == 9, "디스패치 게이트 대상 이벤트 9장", eventRules.ToString());

            // ══════════════════════════════════════════ 2. card_effects.json "limit" 스키마
            Section("v3.15.16 — card_effects.json limit 필드(스키마 1 호환)");
            var parsed = CardEffectParser.Parse(
                "{\"schema\":1,\"cards\":{\"01005\":{\"note\":\"t\"," +
                "\"limit\":{\"ability\":\"event\",\"trigger\":\"event\",\"period\":\"phase\",\"max\":1,\"scope\":\"title\"}," +
                "\"event\":[{\"op\":\"say\",\"text\":\"x\"}]}}}");
            Check(parsed["01005"].Limits.Count == 1, "limit 객체 1개 파싱");
            Check(parsed["01005"].Limits[0].Period == LimitPeriod.Phase &&
                parsed["01005"].Limits[0].Scope == LimitScope.PerTitle &&
                parsed["01005"].Limits[0].Trigger == CardTrigger.Event,
                "limit — 단계·제목별·이벤트 시점");
            var parsed2 = CardEffectParser.Parse(
                "{\"schema\":1,\"cards\":{\"01005\":{\"note\":\"t\"," +
                "\"limit\":[{\"ability\":\"finesse\",\"period\":\"phase\"},{\"ability\":\"precision\",\"period\":\"phase\"}]," +
                "\"event\":[{\"op\":\"say\",\"text\":\"x\"}]}}}");
            Check(parsed2["01005"].Limits.Count == 2, "limit 배열 2개 파싱(가모라식)");
            var parsed3 = CardEffectParser.Parse(
                "{\"schema\":1,\"cards\":{\"01005\":{\"note\":\"t\",\"event\":[{\"op\":\"say\",\"text\":\"x\"}]}}}");
            Check(parsed3["01005"].Limits.Count == 0, "limit 없음 — 빈 목록(기존 JSON 그대로 동작)");

            // ══════════════════════════════════════════ 3. 17015 — 라운드 게이트
            Section("v3.15.16 — 17015 영광의 불꽃: 라운드 1장 게이트");
            Game g;
            ui.Chooser = p => 0;
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "star-lord", 4242);
            g.TestFreePlay = true;
            g.ChangeHeroForm(false);
            Card ally = g.NewCard("17002");
            ally.Zone = Zone.Play;
            g.Play.Add(ally);
            g.RefreshGrantedTraits();
            Card ev = g.TestAddToHand("17015");
            g.PlayCard(ev);
            Check(ally.TempAtk == 2, "영광의 불꽃 — 가디언 공격 +2", ally.TempAtk.ToString());
            Check(g.LimitUsage.Used(LimitRegistry.For("17015", CardTrigger.Event), null, g.Active) == 1,
                "17015 — 1회 차감");
            Card ev2 = g.TestAddToHand("17015");
            string block = g.PlayBlockReason(ev2);
            Check(block != null, "17015 — 두 번째는 플레이 전에 막힌다", block ?? "막히지 않음");
            int handBefore = g.Hand.Count;
            g.PlayCard(ev2);
            Check(g.Hand.Contains(ev2) && g.Hand.Count == handBefore, "막혔을 때 카드가 손에 남는다");
            Check(!LimitUsage.CanUseEvent(g, "17015"), "17015 — 같은 라운드 재사용 불가");
            g.LimitUsage.ResetRoundCounts();
            Check(LimitUsage.CanUseEvent(g, "17015"), "17015 — 라운드 초기화 뒤 다시 사용 가능");

            // ══════════════════════════════════════════ 4. 19030 — 단계 한도 + 효과 없어도 소진
            Section("v3.15.16 — 19030 덤벼!: 단계 1장, 플레이만으로 소진");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "drax", 4242);
            ui.Chooser = p => 0;
            g.TestFreePlay = true;
            g.ChangeHeroForm(false);
            g.Minions.Clear();
            Card b = g.TestAddToHand("19030");
            g.PlayCard(b);
            Check(g.LimitUsage.Used(LimitRegistry.For("19030", CardTrigger.Event), null, g.Active) == 1,
                "덤벼! — 하수인 없어 효과가 없어도 플레이한 것만으로 1회 소진");
            Card b2 = g.TestAddToHand("19030");
            Check(g.PlayBlockReason(b2) != null, "덤벼! — 같은 단계 두 번째는 막힌다");
            g.Phase = Phase.Villain;
            Check(LimitUsage.CanUseEvent(g, "19030"), "덤벼! — 단계가 바뀌면(빌런 단계) 다시 사용 가능");
            g.Phase = Phase.Player;
            g.LimitUsage.ResetPhaseCounts();
            Check(LimitUsage.CanUseEvent(g, "19030"), "덤벼! — 페이즈 초기화 뒤 다시 사용 가능");

            // ══════════════════════════════════════════ 5. 14005 — 기존 강제 없음 → 게이트가 막는다
            Section("v3.15.16 — 14005 최고 속도: 단계 1장 게이트 신규 강제");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "quicksilver");
            ui.Chooser = p => 0;
            g.TestFreePlay = true;
            g.ChangeHeroForm(false);
            int atk0 = g.V192RoundAtk;
            Card m = g.TestAddToHand("14005");
            g.PlayCard(m);
            Check(g.V192RoundAtk == atk0 + 2, "최고 속도 — 첫 사용 +2", g.V192RoundAtk.ToString());
            Card m2 = g.TestAddToHand("14005");
            Check(g.PlayBlockReason(m2) != null, "최고 속도 — 같은 단계 두 번째는 막힌다");
            g.PlayCard(m2);
            Check(g.V192RoundAtk == atk0 + 2, "최고 속도 — 막힌 두 번째는 보정 없음", g.V192RoundAtk.ToString());

            // ══════════════════════════════════════════ 6. 03015 — 게이트 + 기존 bool 이중 강제
            Section("v3.15.16 — 03015 어벤져스 집결!: 게이트에도 차감");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "captain-america");
            ui.Chooser = p => 0;
            g.TestFreePlay = true;
            g.Form = Form.Hero;
            Card a = g.TestAddToHand("03015");
            g.PlayCard(a);
            Check(g.LimitUsage.Used(LimitRegistry.For("03015", CardTrigger.Event), null, g.Active) == 1,
                "어벤져스 집결! — 게이트에도 1회 차감");
            Card a2 = g.TestAddToHand("03015");
            Check(g.PlayBlockReason(a2) != null, "어벤져스 집결! — 두 번째는 막힌다");

            // ══════════════════════════════════════════ 7. 가모라 기교 — 페이즈 초기화
            Section("v3.15.16 — 가모라 기교: 페이즈 종료 뒤 다시 사용");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "gamora", 4242);
            ui.Chooser = p => 0;
            g.TestFreePlay = true;
            g.ChangeHeroForm(false);
            g.Threat = 3;
            int threat0 = g.Threat;
            Card rock = g.TestAddToHand("18003");
            g.PlayCard(rock);
            Check(!g.LimitUsage.CanUse(finesse, g.Identity, g.Active), "기교 — 공격 이벤트 뒤 발동(공용 한도 소진)");
            Check(g.Threat == threat0 - 1, "기교 — 위협 1 제거", threat0 + "→" + g.Threat);
            Card rock2 = g.TestAddToHand("18003");
            g.PlayCard(rock2);
            Check(g.Threat == threat0 - 1, "기교 — 같은 페이즈 두 번째 공격 이벤트에는 발동하지 않는다",
                threat0 + "→" + g.Threat);
            g.EndOfPlayerPhase();
            Check(g.LimitUsage.CanUse(finesse, g.Identity, g.Active), "기교 — 페이즈가 끝나면 다시 사용 가능");

            // ══════════════════════════════════════════ 8. 가모라 정밀함 — 취소해도 소진
            //   (PickEnemy 는 취소 시 PlayCanceledException 을 던져 카드·비용이 롤백되지만,
            //   LimitUsage 는 스냅샷 대상이 아니라서 소진이 남는다. 기교의 음모 고르기는
            //   취소 시 첫 음모를 대신 고르는 구조라 이 경로의 검증은 정밀함으로 한다.)
            Section("v3.15.16 — 가모라 정밀함: 대상 고르기 취소 후에도 소진");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "gamora", 4242);
            ui.Chooser = p => p.Title == "정밀함 — 피해 1" ? -1 : 0;
            g.TestFreePlay = true;
            g.ChangeHeroForm(false);
            g.Threat = 3;
            int hp0 = g.Villain.Damage;
            Card pace = g.TestAddToHand("18005");
            g.PlayCard(pace);
            Check(!g.Hand.Contains(pace), "구간17 E4 — 정밀함 대상 취소는 반응만 취소, 이벤트는 해결됨");
            Check(g.LimitUsage.Used(precision, g.Identity, g.Active) == 1,
                "정밀함 — 대상 고르다 취소해도 한도 1회 소진(RRG p.26-27)");
            Check(!g.LimitUsage.CanUse(precision, g.Identity, g.Active), "정밀함 — 취소 뒤 같은 페이즈 재사용 불가");
            Check(g.Threat == 2, "구간17 E4 — 저지한 위협은 그대로 제거됨", g.Threat.ToString());
            Check(g.Villain.Damage == hp0, "정밀함 — 취소됐으니 피해 없음", g.Villain.Damage.ToString());

            // ══════════════════════════════════════════ 9. 22015 — PlayBlock 사전 차단 배선
            Section("v3.15.16 — 22015 어느 쪽이든: 사전 차단 배선");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "nebula");
            ui.Chooser = p => 0;
            g.TestFreePlay = true;
            g.ChangeHeroForm(false);
            Card w = g.TestAddToHand("22015");
            Check(g.PlayBlockReason(w) == null, "어느 쪽이든 — 처음에는 막히지 않는다");
            Check(g.LimitUsage.TryConsume(LimitRegistry.For("22015", CardTrigger.Event), null, g.Active),
                "어느 쪽이든 — 게이트 차감");
            Check(g.PlayBlockReason(w) != null, "어느 쪽이든 — 소진 뒤에는 플레이 전에 막힌다");
            Check(!g.LimitUsage.TryConsume(LimitRegistry.For("22015", CardTrigger.Event), null, g.Active),
                "어느 쪽이든 — 두 번째 차감 실패");
        }
    }
}
