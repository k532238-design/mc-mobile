using System;
using System.Collections.Generic;
using System.Linq;

namespace MarvelChampionsPC.Engine.Cards.Handlers
{
    /// <summary>
    /// Wave 1B 자원 카드 핸들러 — 결제할 때 카드를 자원으로 쓰는 능력(자원 트리거, 3단계-②에서 새로 추가).
    ///
    /// 기존 `AddWave1BResourceOptions` 의 `switch (c.Def.Code)` 를 그대로 옮긴 것이다.
    /// 호출 자리(플레이 영역을 훑는 바로 그 루프)가 같아 선택지 순서도 예전과 같다.
    /// </summary>
    public static class Wave1BResourceHandlers
    {
        internal static void Add(Game g, Card card, List<ResourceOption> opts, string label, string type)
        {
            opts.Add(new ResourceOption
            {
                Id = "w1b:" + card.Uid,
                Label = card.Name + label,
                Type = type,
                Value = 1,
                Card = card,
                Source = "upgrade"
            });
        }
    }

    /// <summary>06008 천둥의 신 — [energy] 1.</summary>
    [CardHandler("06008", Trigger = CardTrigger.Resource, Pack = "wave1b")]
    public sealed class ThunderGodHandler : IResourceHandler
    {
        public bool AddResourceOption(CardRuntime rt, Card card, Card playing, List<ResourceOption> opts)
        {
            // v3.14.3 — '히어로 자원'은 히어로 형태에서만 쓴다.
            if (rt.Form != Form.Hero) return false;
            if (rt.Game.IsTextBlanked(card)) return false;   // 구간8 — 본문 무효 검사
            Wave1BResourceHandlers.Add(rt.Game, card, opts, " (에너지 1)", "energy");
            return true;
        }
    }

    /// <summary>09011 아가모토의 눈 — [wild] 1.</summary>
    [CardHandler("09011", Trigger = CardTrigger.Resource, Pack = "wave1b")]
    public sealed class EyeOfAgamottoHandler : IResourceHandler
    {
        public bool AddResourceOption(CardRuntime rt, Card card, Card playing, List<ResourceOption> opts)
        {
            // v3.14.3 — '히어로 자원'은 히어로 형태에서만 쓴다.
            if (rt.Form != Form.Hero) return false;
            Wave1BResourceHandlers.Add(rt.Game, card, opts, " (만능 1)", "wild");
            return true;
        }
    }

    /// <summary>08007 건틀릿 — [wild] 1, [[준비]] 카드를 낼 때만. (기술 절도로 본문이 무효면 쓰지 못한다)</summary>
    [CardHandler("08007", Trigger = CardTrigger.Resource, Pack = "wave1b")]
    public sealed class GauntletsHandler : IResourceHandler
    {
        public bool AddResourceOption(CardRuntime rt, Card card, Card playing, List<ResourceOption> opts)
        {
            Game g = rt.Game;
            if (g.IsTextBlanked(card)) return false;
            if (playing == null || !g.HasTrait(playing, "Preparation")) return false;
            Wave1BResourceHandlers.Add(g, card, opts, " (만능 1, 준비)", "wild");
            return true;
        }
    }

    /// <summary>10008 배너의 연구소 — 일상 형태에서 [mental] 1.</summary>
    [CardHandler("10008", Trigger = CardTrigger.Resource, Pack = "wave1b")]
    public sealed class BannerLabHandler : IResourceHandler
    {
        public bool AddResourceOption(CardRuntime rt, Card card, Card playing, List<ResourceOption> opts)
        {
            Game g = rt.Game;
            if (g.Form != Form.AlterEgo || g.IsTextBlanked(card)) return false; // 구간11 본문 무효
            Wave1BResourceHandlers.Add(g, card, opts, " (정신 1)", "mental");
            return true;
        }
    }

    /// <summary>06034 향상된 체격 — 카운터가 남아 있으면 [physical] 1.</summary>
    [CardHandler("06034", Trigger = CardTrigger.Resource, Pack = "wave1b")]
    public sealed class EnhancedPhysiqueHandler : IResourceHandler
    {
        public bool AddResourceOption(CardRuntime rt, Card card, Card playing, List<ResourceOption> opts)
        {
            Game g = rt.Game;
            if (card.Exhausted || card.FaceDown || g.IsTextBlanked(card)) return false;   // 구간8 본문 무효 · 정리1A D3 소진/뒷면 검사(19033과 통일)
            if (card.Counters <= 0) return false;
            // v3.14.3 — '히어로 자원'은 히어로 형태에서만 쓴다.
            if (g.Form != Form.Hero) return false;
            Wave1BResourceHandlers.Add(g, card, opts, $" (육체 1, 카운터 {card.Counters})", "physical");
            return true;
        }
    }

    /// <summary>08023 퀀캐리어 — [wild] 1.</summary>
    [CardHandler("08023", Trigger = CardTrigger.Resource, Pack = "wave1b")]
    public sealed class Wave1BQuinjetHandler : IResourceHandler
    {
        public bool AddResourceOption(CardRuntime rt, Card card, Card playing, List<ResourceOption> opts)
        {
            // v3.15.4 — '소진 →' 비용인데 이미 소진된 카드도 선택지에 올라가 있었다(결제하면 다시 소진).
            //  본문이 무효(기술 절도 12026)일 때도 자원 생성이 없다.
            if (card == null) return false;
            if (card.Exhausted || card.FaceDown || rt.Game.IsTextBlanked(card)) return false;
            Wave1BResourceHandlers.Add(rt.Game, card, opts, " (만능 1)", "wild");
            return true;
        }
    }

    /// <summary>10018 무술의 기예 — [[공격]] 이벤트를 낼 때 [physical] 1.</summary>
    [CardHandler("10018", Trigger = CardTrigger.Resource, Pack = "wave1b")]
    public sealed class MartialArtsHandler : IResourceHandler
    {
        public bool AddResourceOption(CardRuntime rt, Card card, Card playing, List<ResourceOption> opts)
        {
            Game g = rt.Game;
            if (playing == null || playing.Def.Kind != CardType.Event ||
                !Game.TraitsContain(playing.Def.Traits, "Attack")) return false;
            Wave1BResourceHandlers.Add(g, card, opts, " (육체 1, 공격 이벤트)", "physical");
            return true;
        }
    }

    /// <summary>10007 한계 없는 힘 — 히어로 형태에서 [physical] 1.</summary>
    [CardHandler("10007", Trigger = CardTrigger.Resource, Pack = "wave1b")]
    public sealed class BoundlessStrengthHandler : IResourceHandler
    {
        public bool AddResourceOption(CardRuntime rt, Card card, Card playing, List<ResourceOption> opts)
        {
            Game g = rt.Game;
            if (g.Form != Form.Hero) return false;
            Wave1BResourceHandlers.Add(g, card, opts, " (육체 1)", "physical");
            return true;
        }
    }
}
