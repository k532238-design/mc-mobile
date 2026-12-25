using System;
using System.Collections.Generic;
using System.Linq;

namespace MarvelChampionsPC.Engine.Cards.Handlers
{

    /// <summary>
    /// 과거와 미래의 캉 시나리오 조우 카드 핸들러 — `V192Kang.cs` 의 옛 switch 를 옮긴 것이다.
    ///  · `ResolveV192Encounter`       → 배반 · 하수인 · 부가 음모의 '공개될 때'
    ///  · `V192KangSideSchemeDefeated` → 부가 음모 '격파될 때'
    ///
    /// 팩은 `kang` 으로 격리한다. 하수인 '공개될 때'는 **필드에 놓인 뒤**(ResolveEncounter 의
    /// V192 자리)에 처리하는 기존 순서를 지키려고 일반 하수인 등장 디스패치에서 뺐다
    /// (`CardSystem.TryMinionEnter(..., exceptPack: "kang")`).
    /// 본문·문구·호출 순서는 그대로다.
    /// </summary>
    public static class KangHandlers
    {
    }

    [CardHandler("11026", Trigger = CardTrigger.Treachery, Pack = "kang")]
    // 11026 에너지 폭발
    public sealed class KangTreachery_11026 : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery)
        {
            Game g = rt.Game;
            Card c = treachery;
            if (g.Form == Form.AlterEgo)
            {
                var cands = g.Play.Where(x => !x.Def.Permanent && (x.Def.Kind == CardType.Ally || x.Def.Kind == CardType.Support)).ToList(); // 영속 제외
                if (cands.Count == 0) { g.Surge(c.Name); return; }
                // 구간12 판단1 — 강제 버리기: 취소 불가(mandatory) + UI 누수 시 첫 후보 폴백.
                Card pick = cands.Count == 1 ? cands[0] : g.PickCharacter("에너지 폭발", cands, true) ?? cands[0];
                g.DiscardFromPlay(pick, "에너지 폭발");
            }
            else
            {
                g.Say("에너지 폭발: 캉이 공격합니다.");
                g.VillainAttacks("에너지 폭발");
            }
            return;
        }
    }

    [CardHandler("11027", Trigger = CardTrigger.Treachery, Pack = "kang")]
    // 11027 조작된 시간의 흐름
    public sealed class KangTreachery_11027 : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery)
        {
            Game g = rt.Game;
            Card c = treachery;
            var events = g.Hand.Where(h => h.Def.Kind == CardType.Event).ToList();
            if (events.Count == 0) { g.Surge(c.Name); return; }
            foreach (Card e in events) g.DiscardFromHand(e, "조작된 시간의 흐름");
            g.Say($"조작된 시간의 흐름: 이벤트 {events.Count}장을 버립니다.");
            return;
        }
    }

    [CardHandler("11028", Trigger = CardTrigger.Treachery, Pack = "kang")]
    // 11028 시간 여행 전술 — 의무 카드당 간접 피해 1
    public sealed class KangTreachery_11028 : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery)
        {
            Game g = rt.Game;
            // 구간12 근사2 — "의무 카드당": 플레이 영역 + 아이덴티티 장착 의무까지 센다(2인 경로와 동일).
            int n = g.Play.Count(x => x.Def.Kind == CardType.Obligation)
                  + (g.Identity != null ? g.Identity.Attachments.Count(x => x.Def.Kind == CardType.Obligation) : 0);
            if (n > 0) g.AssignDamage(n, "시간 여행 전술");
            return;
        }
    }

    [CardHandler("11029", Trigger = CardTrigger.Treachery, Pack = "kang")]
    // 11029 과거의 음모 — 의무 카드 공개
    public sealed class KangTreachery_11029 : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery)
        {
            Game g = rt.Game;
            // 웨이브2 재검사 — "search ... for a different obligation": 의무 카드를 골라 공개한다(첫 장 고정 아님).
            var cands = g.EncounterDeck.Concat(g.EncounterDiscard).Where(x => x.Def.Kind == CardType.Obligation).ToList();
            Card ob = cands.Count == 0 ? null : cands.Count == 1 ? cands[0]
                : g.PickSearchCandidate("과거의 음모 — 공개할 의무 카드", cands);
            g.EncounterDeck.Remove(ob); g.EncounterDiscard.Remove(ob);
            if (ob != null) ob.Zone = Zone.EncounterDeck;   // 구간12 판단3 — 2인 경로와 Zone 설정 통일(PickSearchCandidate는 취소 불가)
            g.Shuffle(g.EncounterDeck);   // v3.15.18 — 11029 탐색(RRG p.39): 찾지 못해도 섞는다
            if (ob != null)
            {
                g.Say($"과거의 음모: '{ob.Name}' 의무 카드를 공개합니다.");
                // v3.15.17 — 공개 유사 경로(H, RRG p.38): 직접 ResolveEncounter()로 공개하므로
                //   공개 스코프를 열어, 이 공개의 반응이 공개가 끝날 때까지 대기하게 한다.
                //   (이미 공개 중이면 중첩돼 바깥 공개가 끝날 때 함께 플러시된다.)
                g.BeginRevealScope();
                try { g.ResolveEncounter(ob); }
                finally { g.EndRevealScope(); }
            }
            return;
        }
    }

    [CardHandler("11046", Trigger = CardTrigger.Treachery, Pack = "kang")]
    // 11046 캉의 선택받은 자 — 시간적 하수인 공개
    public sealed class KangTreachery_11046 : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery)
        {
            Game g = rt.Game;
            // 구간12 판단7 — 공용 DiscardEncounterUntil: 덱 소진 시 효과 종료 후 재섞기+가속 1.
            Card top = g.DiscardEncounterUntil(
                c => c.Def.Kind == CardType.Minion && g.HasTrait(c, "Temporal"), "캉의 선택받은 자");
            if (top == null) return;
            g.Say($"캉의 선택받은 자: '{top.Name}' 공개!");
            // v3.15.17 — 공개 유사 경로(H, RRG p.38): 직접 ResolveEncounter()로 공개하므로
            //   공개 스코프를 열어, 이 공개의 반응이 공개가 끝날 때까지 대기하게 한다.
            g.BeginRevealScope();
            try { g.ResolveEncounter(top); }
            finally { g.EndRevealScope(); }
            return;
        }
    }

    [CardHandler("11051", Trigger = CardTrigger.Treachery, Pack = "kang")]
    // 11051 오래된 원한 — 캉 (시간의 지배자) 활성화
    public sealed class KangTreachery_11051 : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery)
        {
            Game g = rt.Game;
            Card mot = g.Minions.FirstOrDefault(m => m.Def.Code == "11047");
            if (mot == null)
            {
                // 웨이브2 재검사 — 플레이 영역에 없으면 찾아 교전 상태로 놓는 것으로 끝난다.
                //  활성화는 이미 플레이 영역에 있었을 때만이다(원문 두 문장 구조).
                Card found = g.TakeFromEncounter("11047");
                g.Shuffle(g.EncounterDeck);   // v3.15.18 — 11051 탐색(RRG p.39)
                if (found != null) g.PutMinion(found, false);   // v3.15.8 — put into play
                return;
            }
            // 구간12 판단8 — MinionActivation은 교전 상대가 아니라 지금 공개한 플레이어(Active)를
            //   상대로 공격/암약하고, 11047 보정도 Active 의무 기준(Wave1B)이라 원문 "against you"대로다.
            g.Say($"오래된 원한: 캉 (시간의 지배자)가 {Josa.Eul(g.Active.Label)} 상대로 활성화합니다.");
            g.MinionActivation(mot);
            return;
        }
    }

    // 11031 치타우리 병사 — ★강제 난입(공격할 때)은 `VillainPhase.MinionAttack` 이 처리한다.
    //  v3.15.10 — 전에는 빈 몸통 핸들러만 있어 "구현됐다"는 흔적만 남았다(공개 시 효과는 없다).

    [CardHandler("11040", Trigger = CardTrigger.MinionEnter, Pack = "kang")]
    // 11040 아포크리푸스
    public sealed class KangMinionReveal_11040 : IMinionEnterHandler
    {
        public void OnMinionEnter(CardRuntime rt, Card minion)
        {
            if (!rt.IsRevealed) return;   // v3.15.8 — When Revealed 전용: 찾아서 놓기(put into play)에는 발동하지 않는다
            Game g = rt.Game;
            var cands = g.Play.Where(x => !x.Def.Permanent && (x.Def.Kind == CardType.Ally || x.Def.Kind == CardType.Support)).ToList(); // 영속 제외
            if (cands.Count == 0) return;
            // 구간12 판단2 — 강제 버리기: 취소 불가(mandatory) + 폴백. 영속 제외는 11026과 동일.
            Card pick = cands.Count == 1 ? cands[0] : g.PickCharacter("아포크리푸스", cands, true) ?? cands[0];
            g.DiscardFromPlay(pick, "아포크리푸스");
            return;
        }
    }

    [CardHandler("11044", Trigger = CardTrigger.MinionEnter, Pack = "kang")]
    // 11044 와일드런
    public sealed class KangMinionReveal_11044 : IMinionEnterHandler
    {
        public void OnMinionEnter(CardRuntime rt, Card minion)
        {
            if (!rt.IsRevealed) return;   // v3.15.8 — When Revealed 전용: 찾아서 놓기(put into play)에는 발동하지 않는다
            Game g = rt.Game;
            if (g.Hand.Count == 0) return;
            Card lost = g.Hand[g.Rng.Next(g.Hand.Count)];
            g.DiscardFromHand(lost, "와일드런");
            return;
        }
    }

    [CardHandler("11022", Trigger = CardTrigger.SideSchemeEnter, Pack = "kang")]
    // 11022 오염된 시간의 흐름
    public sealed class KangSideSchemeEnter_11022 : ISideSchemeEnterHandler
    {
        public void OnSideSchemeEnter(CardRuntime rt, Card scheme)
        {
            if (!rt.IsRevealed) return;   // v3.15.8 — When Revealed 전용: 찾아서 놓기(put into play)에는 발동하지 않는다
            Game g = rt.Game;
            Card c = scheme;
            // 웨이브2 재검사 — 원문은 "Each player must either discard..."라 각 플레이어가 고른다.
            g.ForEachPlayer(pl =>
            {
                if (g.Hand.Count == 0) { g.PlaceThreat(c, 2, c.Name); return; }
                var p = new ChoicePrompt
                {
                    Title = "오염된 시간의 흐름",
                    Message = "손패에서 무작위 카드 1장을 버리거나 이 음모에 위협 2를 놓습니다.",
                    PreviewCode = "11022",
                    Cancelable = false
                };
                p.Add("무작위 카드 1장 버리기");
                p.Add("위협 2 놓기");
                if (g.Choose(p) == 0)
                {
                    Card lost = g.Hand[g.Rng.Next(g.Hand.Count)];
                    g.DiscardFromHand(lost, "오염된 시간의 흐름");
                }
                else g.PlaceThreat(c, 2, c.Name);
            });
            return;
        }
    }

    [CardHandler("11024", Trigger = CardTrigger.SideSchemeEnter, Pack = "kang")]
    // 11024 고립 — 의무 카드당 위협 2
    public sealed class KangSideSchemeEnter_11024 : ISideSchemeEnterHandler
    {
        public void OnSideSchemeEnter(CardRuntime rt, Card scheme)
        {
            if (!rt.IsRevealed) return;   // v3.15.8 — When Revealed 전용: 찾아서 놓기(put into play)에는 발동하지 않는다
            Game g = rt.Game;
            Card c = scheme;
            // v3.15.10 — 인쇄: "의무 카드 1장마다 이 음모에 위협 2". 기본 위협 2는 PutSideScheme 이 이미 놓았으므로
            //  여기서는 2×의무수만 더한다(전에는 2×(의무+1)로 항상 2 많았다).
            // 구간12 판단4 — 같은 캉 시간대의 플레이어 의무만 센다(다른 영역 카드는 영향 불가).
            //   장착 의무도 "in play"라 아이덴티티 장착분까지 포함한다(11028과 동일 기준).
            int n = g.Players.Where(p => g.KangSameZone(p, g.Active)).Sum(p =>
                        p.Play.Count(x => x.Def.Kind == CardType.Obligation)
                        + (p.Identity != null ? p.Identity.Attachments.Count(x => x.Def.Kind == CardType.Obligation) : 0));
            if (n > 0) g.PlaceThreat(c, 2 * n, c.Name);
            g.Say($"고립: 의무 카드 {n}장 → 위협 {2 * n} 추가");
            return;
        }
    }

    [CardHandler("11050", Trigger = CardTrigger.SideSchemeEnter, Pack = "kang")]
    // 11050 세기의 빛의 구체 — 격파 시 처리는 OnWave2SideSchemeDefeated 대신 여기서 등록
    public sealed class KangSideSchemeEnter_11050 : ISideSchemeEnterHandler
    {
        public void OnSideSchemeEnter(CardRuntime rt, Card scheme)
        {
            Game g = rt.Game;
            return;
        }
    }

    [CardHandler("11023", Trigger = CardTrigger.SideSchemeDefeat, Pack = "kang")]
    // 11023 캉의 지배 — 격파한 플레이어에게 조우 카드 1장
    public sealed class KangSideSchemeDefeat_11023 : ISideSchemeDefeatHandler
    {
        public void OnSideSchemeDefeated(CardRuntime rt, Card scheme)
        {
            Game g = rt.Game;
            // 구간12 판단5 — "격파한 플레이어"는 LastSchemeDefeatCredit 추적값을 쓴다(없으면 Active 폴백).
            PlayerState defeater = g.LastSchemeDefeatCredit ?? g.Active;
            g.Say($"캉의 지배: 격파 → {Josa.Iga(defeater.Label)} 조우 카드 1장을 뒷면으로 받습니다.");
            // 웨이브2 재검사 — 원문 "Deal ... an encounter card"는 뒷면으로 주는 것이지 즉시 공개가 아니다.
            g.Wave3GiveFacedownEncounter(defeater, "캉의 지배");
            return;
        }
    }

    [CardHandler("11025", Trigger = CardTrigger.SideSchemeDefeat, Pack = "kang")]
    [CardHandler("11050", Trigger = CardTrigger.SideSchemeDefeat, Pack = "kang")]
    // 11025 폭주 — 하수인을 교전 상태로
    public sealed class KangSideSchemeDefeat_11025 : ISideSchemeDefeatHandler
    {
        public void OnSideSchemeDefeated(CardRuntime rt, Card scheme)
        {
            Game g = rt.Game;
            Card s = scheme;
            // 구간12 판단6 — 격파한 플레이어 기준 교전 + 공용 DiscardEncounterUntil로
            //   덱 소진 시 효과 종료 후 재섞기+가속 1까지 처리한다.
            PlayerState defeater = g.LastSchemeDefeatCredit ?? g.Active;
            Card top = g.DiscardEncounterUntil(c => c.Def.Kind == CardType.Minion, s.Name);
            if (top == null) return;
            g.Say($"{s.Name}: {Josa.QEul(top.Name)} {Josa.Wa(defeater.Label)} 교전 상태로 놓습니다.");
            using (g.As(defeater)) g.PutMinion(top, false);   // v3.15.8 — put into play(공개 아님)
            return;
        }
    }

    [CardHandler("11045", Trigger = CardTrigger.SideSchemeDefeat, Pack = "kang")]
    // 11045 아나크로너츠 — [[시간적]] 카드를 조우 덱에 섞는다
    public sealed class KangSideSchemeDefeat_11045 : ISideSchemeDefeatHandler
    {
        public void OnSideSchemeDefeated(CardRuntime rt, Card scheme)
        {
            Game g = rt.Game;
            var temporal = g.EncounterDiscard.Where(c => g.HasTrait(c, "Temporal")).ToList();
            foreach (Card t in temporal)
            {
                g.EncounterDiscard.Remove(t);
                t.Zone = Zone.EncounterDeck;
                g.EncounterDeck.Add(t);
            }
            g.Shuffle(g.EncounterDeck);
            g.Say($"아나크로너츠: 시간적 카드 {temporal.Count}장을 조우 덱에 섞습니다.");
            return;
        }
    }

}
