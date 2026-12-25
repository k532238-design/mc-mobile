using System;
using System.Collections.Generic;
using System.Linq;

namespace MarvelChampionsPC.Engine.Cards.Handlers
{
    // ════════════════════════════════════════════════════════════════════════
    //  Wave 9 — 윈터 솔저 영웅 팩(코드 54)
    //  규칙 본체는 Wave98.cs · Wave98Cards.cs 의 W98* 헬퍼가 갖고, 핸들러는 입구만 부른다.
    // ════════════════════════════════════════════════════════════════════════

    // ── 이벤트

    /// <summary>54005 금속 펀치.</summary>
    [CardHandler("54005", Trigger = CardTrigger.Event)]
    public sealed class W98MetalPunchHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay) { rt.Game.W98MetalPunch(pay); }
    }

    /// <summary>54006 전기 방전.</summary>
    [CardHandler("54006", Trigger = CardTrigger.Event)]
    public sealed class W98ElectricalDischargeHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay) { rt.Game.W98ElectricalDischarge(pay); }
    }

    /// <summary>54014 화력.</summary>
    [CardHandler("54014", Trigger = CardTrigger.Event)]
    public sealed class W98FirepowerHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay) { rt.Game.W98Firepower(); }
    }

    /// <summary>54015 하나씩 (재판 28014).</summary>
    [CardHandler("54015", Trigger = CardTrigger.Event)]
    public sealed class W98OneByOneHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay) { rt.Game.W98OneByOne(); }
    }

    /// <summary>54016 싸움을 벼르다.</summary>
    [CardHandler("54016", Trigger = CardTrigger.Event)]
    public sealed class W98SpoilingForAFightHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay) { rt.Game.W98SpoilingForAFight(); }
    }

    /// <summary>54022 슈퍼 솔저스 (팀업).</summary>
    [CardHandler("54022", Trigger = CardTrigger.Event)]
    public sealed class W98SuperSoldiersHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay) { rt.Game.W98SuperSoldiers(); }
    }

    /// <summary>54023 겨울, 과부, 병사, 스파이 (팀업).</summary>
    [CardHandler("54023", Trigger = CardTrigger.Event)]
    public sealed class W98WinterWidowSoldierSpyHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay) { rt.Game.W98WinterWidowSoldierSpy(); }
    }

    // ── 플레이 조건

    /// <summary>히어로 행동 이벤트는 히어로 형태에서만.</summary>
    [CardHandler("54005", Trigger = CardTrigger.PlayBlock)]
    [CardHandler("54006", Trigger = CardTrigger.PlayBlock)]
    [CardHandler("54014", Trigger = CardTrigger.PlayBlock)]
    [CardHandler("54015", Trigger = CardTrigger.PlayBlock)]
    [CardHandler("54016", Trigger = CardTrigger.PlayBlock)]
    [CardHandler("54022", Trigger = CardTrigger.PlayBlock)]
    [CardHandler("54023", Trigger = CardTrigger.PlayBlock)]
    public sealed class W98HeroActionBlock : IPlayBlockHandler
    {
        public string BlockReason(CardRuntime rt, Card card)
        {
            return rt.Form == Form.Hero ? null
                : Josa.Eun(card.Name) + " 히어로 행동이라 히어로 형태에서만 플레이할 수 있습니다.";
        }
    }

    /// <summary>54019 벽 위의 사나이 — 아이덴티티에 [[군인]] 특성이 있을 때만.</summary>
    [CardHandler("54019", Trigger = CardTrigger.PlayBlock)]
    public sealed class W98ManOnTheWallBlock : IPlayBlockHandler
    {
        public string BlockReason(CardRuntime rt, Card card)
        {
            return rt.Game.HasTrait(rt.Identity, "Soldier") ? null
                : "벽 위의 사나이: 아이덴티티가 [[군인]] 특성을 가졌을 때만 플레이할 수 있습니다.";
        }
    }

    /// <summary>54033 S.H.I.E.L.D. 부국장 — 아이덴티티에 [[S.H.I.E.L.D.]] 특성이 있을 때만.</summary>
    [CardHandler("54033", Trigger = CardTrigger.PlayBlock)]
    public sealed class W98ShieldDeputyBlock : IPlayBlockHandler
    {
        public string BlockReason(CardRuntime rt, Card card)
        {
            return rt.Game.HasTrait(rt.Identity, "S.H.I.E.L.D.") ? null
                : "S.H.I.E.L.D. 부국장: 아이덴티티가 [[S.H.I.E.L.D.]] 특성을 가졌을 때만 플레이할 수 있습니다.";
        }
    }

    /// <summary>54018 밤비노 · 54020 보조 무기 — 장착할 [[S.H.I.E.L.D.]] 캐릭터가 있어야 한다.</summary>
    [CardHandler("54018", Trigger = CardTrigger.PlayBlock)]
    [CardHandler("54020", Trigger = CardTrigger.PlayBlock)]
    public sealed class W98ShieldAttachBlock : IPlayBlockHandler
    {
        public string BlockReason(CardRuntime rt, Card card)
        {
            var chars = rt.Game.W98ShieldCharacters();
            if (card.Def.Code == "54020")
                chars = chars.Where(c => !c.Attachments.Any(a => a.Def != null &&
                    a.Def.Code == "54020")).ToList();
            return chars.Count > 0 ? null
                : card.Name + ": 장착할 [[S.H.I.E.L.D.]] 캐릭터가 없습니다.";
        }
    }

    // ── 동료 등장

    /// <summary>54003 블랙 위도우.</summary>
    [CardHandler("54003", Trigger = CardTrigger.AllyEnter)]
    public sealed class W98BlackWidowEnterHandler : IAllyEnterHandler
    {
        public void OnEnterPlay(CardRuntime rt, Card ally) { rt.Game.W98BlackWidowEnter(ally); }
    }

    /// <summary>54012 캡틴 아메리카.</summary>
    [CardHandler("54012", Trigger = CardTrigger.AllyEnter)]
    public sealed class W98CaptainAmericaEnterHandler : IAllyEnterHandler
    {
        public void OnEnterPlay(CardRuntime rt, Card ally) { rt.Game.W98CaptainAmericaEnter(ally); }
    }

    /// <summary>54013 데스록.</summary>
    [CardHandler("54013", Trigger = CardTrigger.AllyEnter)]
    public sealed class W98DeathlokEnterHandler : IAllyEnterHandler
    {
        public void OnEnterPlay(CardRuntime rt, Card ally) { rt.Game.W98DeathlokEnter(ally); }
    }

    /// <summary>54021 닉 퓨리 시니어 (재판 50054).</summary>
    [CardHandler("54021", Trigger = CardTrigger.AllyEnter)]
    public sealed class W98NickFurySrEnterHandler : IAllyEnterHandler
    {
        public void OnEnterPlay(CardRuntime rt, Card ally) { rt.Game.W98NickFurySrEnter(ally); }
    }

    // ── 서포트/업그레이드 활성화

    /// <summary>54007 제30 안전가옥.</summary>
    [CardHandler("54007", Trigger = CardTrigger.Activate)]
    public sealed class W98SafeHouseHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card) { rt.Game.W98SafeHouse(card); }
    }

    /// <summary>54019 벽 위의 사나이.</summary>
    [CardHandler("54019", Trigger = CardTrigger.Activate)]
    public sealed class W98ManOnTheWallHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card) { rt.Game.W98ManOnTheWall(card); }
    }

    /// <summary>54002 사이버네틱 팔 — 자원 능력이라 클릭 발동이 아니다.</summary>
    [CardHandler("54002", Trigger = CardTrigger.Activate)]
    public sealed class W98CyberneticArmInfoHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card)
        {
            rt.Game.W98InterruptOnlyInfo(card,
                "사이버네틱 팔: [[공격]] 이벤트 비용을 지불할 때 소진해 [wild] 자원 1개를 생성합니다. 그 이벤트는 피해 1점을 추가로 입힙니다.");
        }
    }

    /// <summary>54011 윈터 라이플 — 기본 공격 난입이라 클릭 발동이 아니다.</summary>
    [CardHandler("54011", Trigger = CardTrigger.Activate)]
    public sealed class W98WinterRifleInfoHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card)
        {
            rt.Game.W98InterruptOnlyInfo(card,
                "윈터 라이플: 윈터 솔저가 기본 공격을 할 때 소진해 공격력 +2, 관통과 원거리를 얻는 히어로 난입입니다.");
        }
    }

    /// <summary>54018 밤비노 — 기본 공격 난입이라 클릭 발동이 아니다.</summary>
    [CardHandler("54018", Trigger = CardTrigger.Activate)]
    public sealed class W98BambinoInfoHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card)
        {
            rt.Game.W98InterruptOnlyInfo(card,
                "밤비노: 장착된 캐릭터가 기본 공격을 할 때 탄약 카운터 1개를 제거해 피해 +3, 압살을 얻는 난입입니다.");
        }
    }

    /// <summary>54020 S.H.I.E.L.D. 보조 무기 — 기본 공격 난입이라 클릭 발동이 아니다.</summary>
    [CardHandler("54020", Trigger = CardTrigger.Activate)]
    public sealed class W98SidearmInfoHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card)
        {
            rt.Game.W98InterruptOnlyInfo(card,
                "S.H.I.E.L.D. 보조 무기: 장착된 캐릭터가 기본 공격을 할 때 소진하고 탄약 카운터 1개를 제거해 적 1명에게 피해 1점을 주는 난입입니다.");
        }
    }

    // ── 네메시스 · 모듈러 조우

    /// <summary>54029 하이드라 암살조 등장 — [[하이드라]] 하수인 체력 보정 재계산.</summary>
    [CardHandler("54029", Trigger = CardTrigger.SideSchemeEnter)]
    public sealed class W98HydraHitSquadEnterHandler : ISideSchemeEnterHandler
    {
        public void OnSideSchemeEnter(CardRuntime rt, Card scheme) { rt.Game.W5FRefreshEnemyHp(); }
    }

    /// <summary>54029 하이드라 암살조 격파.</summary>
    [CardHandler("54029", Trigger = CardTrigger.SideSchemeDefeat)]
    public sealed class W98HydraHitSquadDefeatHandler : ISideSchemeDefeatHandler
    {
        public void OnSideSchemeDefeated(CardRuntime rt, Card scheme)
        {
            rt.Game.W98HydraHitSquadDefeated(scheme);
        }
    }

    /// <summary>54030 첨단 무장 장착.</summary>
    [CardHandler("54030", Trigger = CardTrigger.Attach)]
    public sealed class W98HighTechArmamentAttachHandler : IAttachHandler
    {
        public bool Attach(CardRuntime rt, Card attachment)
        {
            return rt.Game.W98AttachHighTechArmament(attachment);
        }
    }

    /// <summary>54035 얼음에 갇히다 장착.</summary>
    [CardHandler("54035", Trigger = CardTrigger.Attach)]
    public sealed class W98EncasedInIceAttachHandler : IAttachHandler
    {
        public bool Attach(CardRuntime rt, Card attachment)
        {
            return rt.Game.W98AttachEncasedInIce(attachment);
        }
    }

    /// <summary>54037 화이트아웃 공개.</summary>
    [CardHandler("54037", Trigger = CardTrigger.Treachery)]
    public sealed class W98WhiteoutHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery) { rt.Game.W98Whiteout(); }
    }

    /// <summary>54037 화이트아웃 ★부스트.</summary>
    [CardHandler("54037", Trigger = CardTrigger.Boost)]
    public sealed class W98WhiteoutBoostHandler : IBoostHandler
    {
        public void ResolveBoost(CardRuntime rt, Card boost, bool attackDealtDamage)
        {
            rt.Game.W98WhiteoutBoost();
        }
    }
}
