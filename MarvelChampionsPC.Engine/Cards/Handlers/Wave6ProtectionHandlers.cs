using System;
using System.Collections.Generic;
using System.Linq;

namespace MarvelChampionsPC.Engine.Cards.Handlers
{
    /// <summary>
    /// v3.9 — 뮤턴트 제네시스 프로텍션 카드.
    ///  32012 폴라리스 · 32013 방어 훈련 · 32015 미끼와 교체
    ///  (32011 나이트크롤러 · 32014 강력한 펀치 · 32017 뮤턴트 수호자들 · 32018 방어 에너지는 엔진의 난입 목록이 처리)
    /// </summary>
    public static class Wave6Protection
    {
        /// <summary>X-MEN 동료에게 붙는 훈련 업그레이드(32013·32043)를 이미 가진 동료인가.</summary>
        internal static bool HasTraining(Card ally)
        {
            return ally != null && ally.Attachments.Any(a => a.Def != null &&
                (a.Def.Code == "32013" || a.Def.Code == "32043" ||
                 Game.TraitsContain(a.Def.Traits ?? "", "Training") || a.GrantedTraits.Contains("Training")));
        }
    }

    /// <summary>32012 폴라리스 — 등장 뒤: [[엑스맨]] 캐릭터 하나에게 강인함 1장.</summary>
    [CardHandler("32012", Trigger = CardTrigger.AllyEnter)]
    public sealed class PolarisEnterHandler : IAllyEnterHandler
    {
        public void OnEnterPlay(CardRuntime rt, Card ally)
        {
            // v3.15.17 — 공개 과정 반응 연기(G, RRG v1.8 p.38): 이 반응이 공개 과정 중에
            //   격발되면 공개 1~4단계가 끝날 때까지 대기한다. 공개 밖이면 바로 해결한다.
            Game g = rt.Game;
            if (g.TryDeferRevealResponse("폴라리스", "동료가 들어온 뒤", () => { ResolveEnter(rt, ally); return true; })) return;
            ResolveEnter(rt, ally);
        }

        private void ResolveEnter(CardRuntime rt, Card ally)
        {
            Game g = rt.Game;
            if (g.IsTextBlanked(ally)) return;
            var list = g.W6XMenCharacters();
            if (list.Count == 0) return;
            // 웨이브6 검수 A — 선택 반응이라 쓸지 먼저 묻는다.
            var prompt = new ChoicePrompt
            {
                Title = "폴라리스",
                Message = "[[엑스맨]] 캐릭터 하나에게 강인함 상태 카드를 1장 줄까요?",
                PreviewCode = "32012",
                CancelLabel = "넘어간다"
            };
            prompt.Add("강인함 1장을 준다");
            if (rt.Choose(prompt) != 0) return;
            Card target = list.Count == 1 ? list[0] : rt.PickCharacter("폴라리스 — 강인함을 줄 캐릭터", list, true);
            if (target == null) target = list[0];
            rt.Say($"폴라리스: {target.Name}에게 강인함 상태 카드를 1장 줍니다.");
            g.AddStatus(target, Status.Tough, "강인함");
            rt.Refresh();
        }
    }

    /// <summary>32013 방어 훈련 — [[엑스맨]] 동료에게 장착(동료당 훈련 1장). 체력 +3.</summary>
    [CardHandler("32013", Trigger = CardTrigger.Attach)]
    public sealed class ProtectiveTrainingAttachHandler : IAttachHandler
    {
        public bool Attach(CardRuntime rt, Card attachment)
        {
            Game g = rt.Game;
            var list = g.AllPlay.Where(c => c.Def != null && c.Def.Kind == CardType.Ally &&
                                         g.HasTrait(c, "X-Men") && !Wave6Protection.HasTraining(c)).ToList();
            if (list.Count == 0)
            {
                rt.Say("방어 훈련: 장착할 수 있는 [[엑스맨]] 동료가 없습니다. (동료당 훈련 1장)");
                return true;
            }
            Card host = list.Count == 1 ? list[0] : rt.PickCharacter("방어 훈련 — 장착할 동료", list);
            if (host == null) return true;
            attachment.Owner = rt.Active;
            attachment.Zone = Zone.Play;
            attachment.Host = host;
            host.Attachments.Add(attachment);
            rt.Say($"방어 훈련을 {host.Name}에게 장착합니다. (체력 +3)");
            g.RefreshGrantedTraits();
            rt.Refresh();
            return true;
        }
    }

    /// <summary>32013 방어 훈련 — 붙일 수 있는 동료가 없으면 플레이 전에 막는다.</summary>
    [CardHandler("32013", Trigger = CardTrigger.PlayBlock)]
    public sealed class ProtectiveTrainingBlockHandler : IPlayBlockHandler
    {
        public string BlockReason(CardRuntime rt, Card card)
        {
            Game g = rt.Game;
            bool any = g.AllPlay.Any(c => c.Def != null && c.Def.Kind == CardType.Ally &&
                                       g.HasTrait(c, "X-Men") && !Wave6Protection.HasTraining(c));
            return any ? null : "방어 훈련: 장착할 수 있는 [[엑스맨]] 동료가 없습니다. (동료당 훈련 1장)";
        }
    }

    /// <summary>32015 미끼와 교체 — 빌런이 당신을 공격합니다. 메인 음모에서 위협 4 제거.</summary>
    [CardHandler("32015", Trigger = CardTrigger.Event)]
    public sealed class Wave6BaitAndSwitchHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            Game g = rt.Game;
            rt.Say($"{card.Name}: 빌런이 당신을 공격합니다.");
            if (rt.Villain != null && !g.GameEnded) g.VillainAttacks(card.Name);
            if (g.GameEnded) return;
            if (g.MainScheme != null)
            {
                rt.Say($"{card.Name}: 메인 음모에서 위협 4 제거");
                g.RemoveThreat(g.MainScheme, 4, card.Name, ThreatRemovalSource.HeroThwart);
            }
            rt.Refresh();
        }
    }
}
