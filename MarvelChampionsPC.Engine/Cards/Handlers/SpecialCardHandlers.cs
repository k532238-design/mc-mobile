using System;
using System.Collections.Generic;
using System.Linq;

namespace MarvelChampionsPC.Engine.Cards.Handlers
{
    /// <summary>
    /// 특수 카드 핸들러 모음 — 정형 효과(JSON)로 표현하기 어려운 "흐름이 있는" 카드.
    ///
    /// 카드 하나의 규칙이 한 클래스에 모이도록 한다(플레이·발동·등장). 여기 있는 카드는
    /// 카드 이름이 코드에 등장하는 유일한 장소이며, 그 밖의 카드는 card_effects.json 이 맡는다.
    /// 각 핸들러는 기존 switch 의 본문을 그대로 옮긴 것이라 로그·상태가 1비트도 바뀌지 않는다
    /// (카드 골든 765/765 로 검증).
    /// </summary>
    public static class SpecialCardHandlers
    {
    }

    /// <summary>눈에 띄지 않기(04038) — 음모들에서 위협을 합계 3까지 나눠 제거한다.</summary>
    [CardHandler("04038", Trigger = CardTrigger.Event)]
    public sealed class InvisibilityHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            // 웨이브2 재검사 — "Remove a total of 3 threat from among schemes"는
            //  음모마다 제거량을 나눠 고를 수 있어야 한다. 전에는 첫 음모에서 남은 양을
            //  전부 제거해 분배가 불가능했고, 부가 음모가 격파되면 남은 양까지 버렸다.
            int left = 3;
            int guard = 0;
            while (left > 0 && guard++ < 6 && !rt.GameEnded)
            {
                // 두 번째부터는 의무 선택 — 첫 음모 격파 선택지(찻주전자 치료 등)를
                // 고른 뒤 남은 제거량 창이 취소로 지나가 버리던 제보(2026-12-21).
                // 2026-12-24 전수조사 구간6: (thwart) 분류라 순찰·위협 제거 차단을 우회하지 않는다.
                Card sch = rt.Game.PickSchemeForThreatRemoval(left, true, $"남은 제거량 {left}/3", left < 3);
                if (sch == null) break;
                int before = sch == rt.MainScheme ? rt.Threat : sch.Threat;
                int max = Math.Min(left, before);
                if (max <= 0) break;
                int amount = max;
                if (max > 1)
                {
                    var p = new ChoicePrompt
                    {
                        Title = "눈에 띄지 않기",
                        Message = $"'{(sch == rt.MainScheme ? "메인 음모" : sch.Name)}'에서 위협을 몇 개 제거할까요? (남은 제거량 {left})",
                        PreviewCode = "04038",
                        Cancelable = false
                    };
                    for (int n = max; n >= 1; n--) p.Add($"위협 {n} 제거", n);
                    int i = rt.Choose(p);
                    if (i >= 0 && i < p.Options.Count) amount = (int)p.Options[i].Tag;
                }
                rt.RemoveThreat(sch, amount, "눈에 띄지 않기", true);
                int after = sch == rt.MainScheme ? rt.Threat : Math.Max(0, sch.Threat);
                int removed = Math.Min(amount, Math.Max(0, before - after));
                // 제거가 막힌 음모(제거 불가 등)를 다시 고르는 무한 반복 방지.
                left -= removed > 0 ? removed : amount;
            }
        }
    }

    /// <summary>썬더클랩(10005) — 서로 다른 적을 최대 3명까지 골라 각각 피해 3.</summary>
    [CardHandler("10005", Trigger = CardTrigger.Event)]
    public sealed class ThunderclapHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            var chosen = new List<Card>();
            for (int n = 0; n < 3 && !rt.GameEnded; n++)
            {
                // 구간11 재검수 A — "different enemies": 빌런 단계가 전환돼 새 단계 카드가
                // 들어와도 같은 빌런이라 다시 고를 수 없다(난투 05030과 같은 판정).
                var excl = new List<Card>(chosen);
                foreach (Card c in chosen)
                {
                    if (c == null || c.Def == null || c.Def.Kind != CardType.Villain) continue;
                    Card same = rt.EnemyAsSameCharacter(c);
                    if (same != null && !excl.Contains(same)) excl.Add(same);
                    string baseName = BrawlHandler.BaseVillainName(c.Name);
                    foreach (Card e in rt.Enemies.ToList())
                        if (e != null && e.Def != null && e.Def.Kind == CardType.Villain &&
                            BrawlHandler.BaseVillainName(e.Name) == baseName && !excl.Contains(e))
                            excl.Add(e);
                }
                // v3.14.3 — '적'은 경호 하수인과 교전 중에도 고를 수 있다(경호 무시).
                // 구간11: "최대 3명" — 이미 고른 뒤 취소하면 롤백 없이 여기서 끝낸다.
                if (chosen.Count > 0) rt.Game.SuppressPlayCancelDepth++;
                Card t;
                try { t = rt.PickEnemy("썬더클랩 (" + (n + 1) + "/3) — 피해 3", true, true, true, excl); }
                finally { if (chosen.Count > 0) rt.Game.SuppressPlayCancelDepth--; }
                if (t == null) break;
                chosen.Add(t);
                rt.Animate(AnimKind.HeroStrike, t.Uid, "3");
                rt.Pause(180);
                // 전수 재검사 — 썬더클랩은 [[공격]] 특성이 없어 공격이 아니다(보복 없음).
                rt.DealDamage(t, 3, "썬더클랩", true);
            }
        }
    }

    /// <summary>난투(05030) — 서로 다른 적 둘에게 차례로 피해 3.</summary>
    [CardHandler("05030", Trigger = CardTrigger.Event)]
    public sealed class BrawlHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            Card first = rt.PickEnemy("난투 — 첫 번째 대상");
            if (first == null) { rt.Say("대상이 없어 효과가 사라집니다."); return; }
            rt.Animate(AnimKind.HeroStrike, first.Uid, "3");
            rt.Pause(220);
            rt.StrikeAndRetaliate(rt.Identity, first, 3, "난투", true);
            if (rt.GameEnded) return;

            // v1.9.1 (원칙 3) — '다른 적 하나'는 첫 번째 대상과 다른 적만 고를 수 있다.
            // v3.12.1 — 같은 빌런의 다른 단계는 "다른 적"이 아니다(공식 FAQ).
            var excl = new List<Card> { first };
            if (first.Def != null && first.Def.Kind == CardType.Villain)
            {
                string baseName = BaseVillainName(first.Name);
                foreach (Card e in rt.Enemies.ToList())
                    if (e != null && e.Def != null && e.Def.Kind == CardType.Villain && BaseVillainName(e.Name) == baseName)
                        if (!excl.Contains(e)) excl.Add(e);
            }
            Card second = rt.PickEnemy("난투 — 두 번째 대상", true, true, false, excl);
            if (second == null) { rt.Say("난투: 두 번째 대상이 없습니다."); return; }
            rt.Animate(AnimKind.HeroStrike, second.Uid, "3");
            rt.Pause(220);
            rt.StrikeAndRetaliate(rt.Identity, second, 3, "난투", true);
        }

        /// <summary>v3.12.1 — 빌런 단계 표기를 떼어 같은 빌런인지 비교한다("클로 (II)" → "클로").
        /// 구간11 재검수 A — 썬더클랩(10005)도 같은 판정을 쓴다.</summary>
        internal static string BaseVillainName(string name)
        {
            if (string.IsNullOrEmpty(name)) return "";
            return name.Replace(" (I)", "").Replace(" (II)", "").Replace(" (III)", "").Trim();
        }
    }
}
