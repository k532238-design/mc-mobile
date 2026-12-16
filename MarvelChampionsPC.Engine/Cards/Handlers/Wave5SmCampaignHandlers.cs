using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine.Cards;

namespace MarvelChampionsPC.Engine.Cards.Handlers
{
    // ══════════════════════════════════════════════════════════════════════
    // v3.3 (Wave 5 2/3) — 사악한 동기 캠페인 카드
    //   공개적 분노 · 비방 캠페인 · 사회봉사 5종 · 밀고자 · S.H.I.E.L.D. 기술 8종
    //   평판·악명·기술 지급은 SmCampaign.cs
    // ══════════════════════════════════════════════════════════════════════

    /// <summary>비방 캠페인(27175) — 공개적 분노가 있으면 악명 2, 없으면 메인 위협 2.</summary>
    [CardHandler("27175", Trigger = CardTrigger.Treachery)]
    public sealed class SmearCampaignHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery)
        {
            Game g = rt.Game;
            Card outcry = g.SmBadPublicity;
            if (outcry != null && outcry.Zone == Zone.Play)
            {
                outcry.Counters += 2;
                rt.Say($"비방 캠페인: 공개적 분노에 악명 카운터 2개 (총 {outcry.Counters}) — 이 카드를 게임에서 제거합니다.");
                g.EncounterDiscard.Remove(treachery);
                treachery.Zone = Zone.Removed;
                if (g.Setup != null && g.Setup.Difficulty == Difficulty.Expert) g.Surge("비방 캠페인 (전문가)");
                return;
            }
            rt.Say("비방 캠페인: 공개적 분노가 없어 메인 음모에 위협 2");
            g.PlaceThreat(g.MainScheme, 2, "비방 캠페인");
            if (g.Setup != null && g.Setup.Difficulty == Difficulty.Expert) g.Surge("비방 캠페인 (전문가)");
        }
    }

    /// <summary>사회봉사 5종 — 공개: 승리 1 · 쇄도(데이터).</summary>
    [CardHandler("27176", Trigger = CardTrigger.SideSchemeEnter)]
    [CardHandler("27177", Trigger = CardTrigger.SideSchemeEnter)]
    [CardHandler("27178", Trigger = CardTrigger.SideSchemeEnter)]
    [CardHandler("27179", Trigger = CardTrigger.SideSchemeEnter)]
    [CardHandler("27180", Trigger = CardTrigger.SideSchemeEnter)]
    public sealed class CommunityServiceHandler : ISideSchemeEnterHandler
    {
        public void OnSideSchemeEnter(CardRuntime rt, Card scheme)
        {
            rt.Say($"{scheme.Name}: 사회봉사 — 격파하면 승리 영역에 넣습니다. (승리 1)");
        }
    }

    /// <summary>밀고자는 맞는다(27181) — 베놈(에디 브록)에게 장착.</summary>
    [CardHandler("27181", Trigger = CardTrigger.Attach)]
    public sealed class SnitchesGetStitchesHandler : IAttachHandler
    {
        public bool Attach(CardRuntime rt, Card attachment)
        {
            Game g = rt.Game;
            Card venom = g.AllPlay.FirstOrDefault(c => c.Def.Code == "27190");
            if (venom == null)
            {
                rt.Say("밀고자는 맞는다: 베놈이 없어 쇄도를 얻습니다.");
                g.Surge("밀고자는 맞는다");
                return true;
            }
            attachment.Zone = Zone.Play;
            attachment.Host = venom;
            venom.Attachments.Add(attachment);
            rt.Say($"밀고자는 맞는다: 베놈에게 장착합니다. (승리 -1)");
            return true;
        }
    }

    // ─────────────────────────────────────────────── S.H.I.E.L.D. 기술

    /// <summary>소형 다트(27182a) — 일상 행동: 자원 1 소비 → 다트 카운터 3.</summary>
    [CardHandler("27182a", Trigger = CardTrigger.Activate)]
    [CardHandler("27182b", Trigger = CardTrigger.Activate)]
    public sealed class CompactDartsHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card)
        {
            Game g = rt.Game;
            if (rt.Form != Form.AlterEgo) { rt.Say($"{card.Name}은(는) 일상 행동입니다."); return; }
            // v3.15.17 — Limit once per 공용 게이트로 이관(RRG p.26-27). 옛 공용 bool 은
            //   소형 다트(27182a)와 개량(27182b)이 공유해 둘째 장까지 막았으나, 원문은
            //   카드별·인스턴스별 한도라 각자 라운드당 1회씩 쓸 수 있다.
            //   차감은 자원 결제 성공 뒤(옛 플래그 자리)에서 한다 — 결제 전 취소는 소진하지 않는다.
            if (!g.LimitUsage.CanUse(LimitRegistry.ForAbility(card.Def.Code, "response"), card, rt.Active)) { rt.Say($"{card.Name}: 이번 라운드에는 이미 사용했습니다."); return; }
            if (!g.SmPayResource(1, card.Name)) return;
            g.LimitUsage.TryConsume(LimitRegistry.ForAbility(card.Def.Code, "response"), card, rt.Active);
            card.Counters += 3;
            rt.Say($"{card.Name}: 다트 카운터 3개를 놓습니다. (총 {card.Counters})");
            rt.Refresh();
        }
    }

    /// <summary>추진 건틀릿(27185a/b) — 히어로 행동: 소진 + 간접 피해 2 → 히어로 준비.</summary>
    [CardHandler("27185a", Trigger = CardTrigger.Activate)]
    [CardHandler("27185b", Trigger = CardTrigger.Activate)]
    public sealed class PropulsionGauntletHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card)
        {
            Game g = rt.Game;
            if (rt.Form != Form.Hero) { rt.Say($"{card.Name}은(는) 히어로 행동입니다."); return; }
            if (card.Exhausted) { rt.Say($"{card.Name}은(는) 이미 소진되었습니다."); return; }
            card.Exhausted = true;
            rt.Say($"{card.Name}: 간접 피해 2점을 받고 히어로를 준비시킵니다.");
            g.AssignDamage(2, card.Name);
            if (g.GameEnded) return;
            if (rt.Identity != null)
            {
                bool _frWas = rt.Identity.Exhausted;
                rt.Identity.Exhausted = false;
                g.OfferFrictionResistance(_frWas);   // 14009 — 직접 준비 경로도 반응 연결(결정 42)
            }
            if (card.Def.Code == "27185b" && rt.Identity != null)
            {
                rt.Identity.TempThw += 1;
                rt.Identity.TempAtk += 1;
                rt.Identity.TempDef += 1;
                rt.Say("추진 건틀릿 (개량): 이번 페이즈가 끝날 때까지 저지·공격·방어 +1");
            }
            rt.Refresh();
        }
    }

    /// <summary>망막 디스플레이(27186a/b) — 발동은 없지만 안내.</summary>
    [CardHandler("27186a", Trigger = CardTrigger.Activate)]
    [CardHandler("27186b", Trigger = CardTrigger.Activate)]
    public sealed class RetinalDisplayHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card)
        {
            rt.Say($"{card.Name}: 위협이 가장 많은 음모에만 기본 저지를 할 수 있고, 위기 아이콘을 무시합니다.");
        }
    }

    /// <summary>손목 항법 장치(27189a/b) — 강제 반응(엔진 후크) 안내.</summary>
    [CardHandler("27189a", Trigger = CardTrigger.Activate)]
    [CardHandler("27189b", Trigger = CardTrigger.Activate)]
    public sealed class WristNavigatorHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card)
        {
            rt.Say($"{card.Name}: 하수인·부가 음모가 등장하면 자동으로 그 카드에 장착됩니다.");
        }
    }
}
