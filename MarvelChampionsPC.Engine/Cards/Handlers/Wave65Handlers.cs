using System;
using System.Collections.Generic;
using System.Linq;

namespace MarvelChampionsPC.Engine.Cards.Handlers
{
    // ════════════════════════════════════════════════════════════════════════
    //  v3.14 — 갬빗 · 로그 영웅 팩 (Wave 6-5)
    //  규칙 본체는 Wave65.cs 의 W65* 헬퍼가 갖고, 핸들러는 그 입구만 부른다.
    // ════════════════════════════════════════════════════════════════════════

    // ── 갬빗 (37xxx) ─────────────────────────────────────────────

    /// <summary>37004 갬빗의 스태프 — 적이 공격할 때 난입(공격 난입 창에서 쓴다).</summary>
    [CardHandler("37004", Trigger = CardTrigger.Activate)]
    public sealed class GambitStaffHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card)
        {
            rt.Say("갬빗의 스태프: 적이 공격할 때 난입으로 사용합니다.");
        }
    }

    /// <summary>37005 갬빗의 길드 아머 — 피해 없이 방어한 뒤 반응.</summary>
    [CardHandler("37005", Trigger = CardTrigger.Activate)]
    public sealed class GambitGuildArmorHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card)
        {
            rt.Say("갬빗의 길드 아머: 방어로 피해를 받지 않은 뒤 자동으로 물어봅니다.");
        }
    }

    /// <summary>37006 충전된 카드 — 피해 4 + 카드 투척에 따른 키워드.</summary>
    [CardHandler("37006", Trigger = CardTrigger.Event)]
    public sealed class ChargedCardHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay) { rt.Game.W65ChargedCard(); }
    }

    /// <summary>37007 로열 플러시 — 전하 1 + 피해 0인 공격 3회.</summary>
    [CardHandler("37007", Trigger = CardTrigger.Event)]
    public sealed class RoyalFlushHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay) { rt.Game.W65RoyalFlush(); }
    }

    /// <summary>37008 타고난 민첩함 — 방어 난입에서만 쓴다.</summary>
    [CardHandler("37008", Trigger = CardTrigger.PlayBlock)]
    public sealed class NaturalAgilityBlockHandler : IPlayBlockHandler
    {
        public string BlockReason(CardRuntime rt, Card card)
        {
            return "타고난 민첩함: 공격을 방어할 때 방어 난입으로 사용합니다.";
        }
    }

    /// <summary>37008 타고난 민첩함 — 방어 난입 밖에서 내면 효과가 없다.</summary>
    [CardHandler("37008", Trigger = CardTrigger.Event)]
    public sealed class NaturalAgilityHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            rt.Say("타고난 민첩함은 공격에 대한 방어 난입으로 사용합니다.");
        }
    }

    /// <summary>37009 크리올 매력남 — 위협 3, 마지막 위협이면 빌런 혼란.</summary>
    [CardHandler("37009", Trigger = CardTrigger.Event)]
    public sealed class CreoleCharmerHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay) { rt.Game.W65CreoleCharmer(); }
    }

    /// <summary>37012 대즐러 — 등장 뒤 적 하나 혼란.</summary>
    [CardHandler("37012", Trigger = CardTrigger.AllyEnter)]
    public sealed class DazzlerHandler : IAllyEnterHandler
    {
        public void OnEnterPlay(CardRuntime rt, Card ally) { rt.Game.W65Dazzler(); }
    }

    /// <summary>37014 기습(재판) — 피해 4, 격파하면 위협 2 제거.</summary>
    [CardHandler("37014", Trigger = CardTrigger.Event)]
    public sealed class StealthStrikeReprintHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay) { rt.Game.W65StealthStrike(); }
    }

    /// <summary>37015 무단 침입 — [[스파이]]·[[도둑]] 아이덴티티만, 위협 3 제거.</summary>
    [CardHandler("37015", Trigger = CardTrigger.PlayBlock)]
    public sealed class BreakingAndEnteringBlockHandler : IPlayBlockHandler
    {
        public string BlockReason(CardRuntime rt, Card card)
        {
            Game g = rt.Game;
            return g.Identity != null && (g.HasTrait(g.Identity, "Spy") || g.HasTrait(g.Identity, "Thief"))
                ? null : "무단 침입: 아이덴티티가 [[스파이]] 또는 [[도둑]] 특성을 가졌을 때만 플레이할 수 있습니다.";
        }
    }

    [CardHandler("37015", Trigger = CardTrigger.Event)]
    public sealed class BreakingAndEnteringHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay) { rt.Game.W65BreakingAndEntering(); }
    }

    /// <summary>37021 뮤턴트 교육 · 37031 엑스맨의 가르침 — [[뮤턴트]] 아이덴티티만.</summary>
    [CardHandler("37021", Trigger = CardTrigger.PlayBlock)]
    [CardHandler("37031", Trigger = CardTrigger.PlayBlock)]
    public sealed class MutantEducationBlockHandler : IPlayBlockHandler
    {
        public string BlockReason(CardRuntime rt, Card card)
        {
            Game g = rt.Game;
            return g.Identity != null && g.HasTrait(g.Identity, "Mutant")
                ? null : $"{card.Name}: 아이덴티티가 [[뮤턴트]] 특성을 가졌을 때만 플레이할 수 있습니다.";
        }
    }

    [CardHandler("37021", Trigger = CardTrigger.Event)]
    public sealed class MutantEducationHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay) { rt.Game.W65MutantEducation(false); }
    }

    [CardHandler("37031", Trigger = CardTrigger.Event)]
    public sealed class XMenInstructionHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay) { rt.Game.W65MutantEducation(true); }
    }

    /// <summary>37017 프로페서 X(재판) — 등장 뒤 혼란·기절·준비 중 하나, 라운드 끝에 떠난다.</summary>
    [CardHandler("37017", Trigger = CardTrigger.AllyEnter)]
    public sealed class ProfessorXReprintHandler : IAllyEnterHandler
    {
        public void OnEnterPlay(CardRuntime rt, Card ally)
        {
            // 웨이브6 검수 — 강제 반응이라 공개 과정 반응 대기를 거친다(본판 32019와 동일).
            Game g = rt.Game;
            if (g.TryDeferRevealResponse("프로페서 X", "동료가 들어온 뒤", () => { g.W65ProfessorX(ally); return true; }, forced: true)) return;
            g.W65ProfessorX(ally);
        }
    }

    /// <summary>37018 엑스맨션(재판) — 일상 행동: 소진 → 피해 1 치료.</summary>
    [CardHandler("37018", Trigger = CardTrigger.Activate)]
    public sealed class XMansionReprintHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card) { rt.Game.W65XMansion(card); }
    }

    /// <summary>37019 미녀와 도둑 — 피해 4 + 위협 4.</summary>
    [CardHandler("37019", Trigger = CardTrigger.Event)]
    [CardHandler("38020", Trigger = CardTrigger.Event)]
    public sealed class BeautyAndTheThiefHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay) { rt.Game.W65BeautyAndTheThief(); }
    }

    /// <summary>37020 치고 빠지기(재판) — 피해 2 + 위협 2.</summary>
    [CardHandler("37020", Trigger = CardTrigger.Event)]
    public sealed class HitAndRunReprintHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay) { rt.Game.W65HitAndRun(); }
    }

    /// <summary>37025 길드 업무 — 의무. 원문에 두 선택지가 없고 플레이 영역에 남는다
    /// (일상 행동: 레미 르보 소진 + [energy] → 게임에서 제거).</summary>
    [CardHandler("37025", Trigger = CardTrigger.Obligation)]
    public sealed class GuildBusinessHandler : IObligationHandler
    {
        public void ResolveSecondOption(CardRuntime rt, Card obligation)
        {
            // 웨이브6 검수 — "레미 르보 플레이어에게 줍니다": 공개한 플레이어가 달라도 갬빗에게 간다.
            PlayerState remy = rt.Game.Players.FirstOrDefault(pl => pl.HeroDef != null && pl.HeroDef.Code == "37001a") ?? rt.Game.Active;
            if (!remy.Play.Contains(obligation))
            {
                obligation.Zone = Zone.Play;
                remy.Play.Add(obligation);
            }
            rt.Say("길드 업무: 플레이 영역에 놓입니다. (일상 행동으로 레미 르보를 소진하고 [energy] 자원을 소비해 게임에서 제거합니다)");
        }
    }

    /// <summary>37025 길드 업무 — 일상 행동: 레미 르보 소진 + [energy] → 게임에서 제거.</summary>
    [CardHandler("37025", Trigger = CardTrigger.Activate)]
    public sealed class GuildBusinessActivateHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card)
        {
            rt.Game.W65RemoveObligation(card);
            // 제거됐으면 플레이 목록에서도 뺀다(상시 효과·클릭 대상에 남지 않게).
            if (card.Zone == Zone.Removed)
                foreach (PlayerState p in rt.Game.Players) p.Play.Remove(card);
        }
    }

    /// <summary>37029 암살 시도 — 암살자 하수인이 모두 활성화.</summary>
    [CardHandler("37029", Trigger = CardTrigger.Treachery)]
    public sealed class AssassinationAttemptHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery) { rt.Game.W65AssassinationAttempt(); }
    }

    // ── 엑소더스 모듈러 ─────────────────────────────────────────

    /// <summary>37032 엑소더스 — 공개될 때 사이오닉 방패를 찾아 장착.</summary>
    [CardHandler("37032", Trigger = CardTrigger.MinionEnter)]
    public sealed class ExodusEnterHandler : IMinionEnterHandler
    {
        public void OnMinionEnter(CardRuntime rt, Card minion)
        {
            if (!rt.IsRevealed) return;   // v3.15.8 — When Revealed 전용: 찾아서 놓기(put into play)에는 발동하지 않는다
            rt.Game.W65ExodusEnter(minion);
        }
    }

    /// <summary>37033 아발론의 전령 — 격파될 때 엑소더스 공개.</summary>
    [CardHandler("37033", Trigger = CardTrigger.SideSchemeDefeat)]
    public sealed class HeraldOfAvalonHandler : ISideSchemeDefeatHandler
    {
        public void OnSideSchemeDefeated(CardRuntime rt, Card scheme) { rt.Game.W65HeraldDefeated(); }
    }

    /// <summary>37034 사이오닉 방패 — 하수인에게 장착(없으면 쇄도).</summary>
    [CardHandler("37034", Trigger = CardTrigger.Attach)]
    public sealed class PsionicShieldAttachHandler : IAttachHandler
    {
        public bool Attach(CardRuntime rt, Card attachment)
        {
            rt.Game.W65AttachPsionicShield(attachment);
            return true;
        }
    }

    /// <summary>37035 어콜라이트의 광기 — 교전 중인 아콜라이트가 활성화.</summary>
    [CardHandler("37035", Trigger = CardTrigger.Treachery)]
    public sealed class AcolyteFrenzyHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery) { rt.Game.W65AcolyteFrenzy(); }
    }

    /// <summary>37035 어콜라이트의 광기 — ★부스트: 기절 및 혼란.</summary>
    [CardHandler("37035", Trigger = CardTrigger.Boost)]
    public sealed class AcolyteFrenzyBoostHandler : IBoostHandler
    {
        public void ResolveBoost(CardRuntime rt, Card boost, bool attackDealtDamage)
        {
            rt.Game.W65StunAndConfuse();
        }
    }

    // ── 로그 (38xxx) ─────────────────────────────────────────────

    /// <summary>38003 갬빗 동료 — 전하 카운터 3개를 가진 채로 등장.</summary>
    [CardHandler("38003", Trigger = CardTrigger.AllyEnter)]
    public sealed class RogueGambitAllyHandler : IAllyEnterHandler
    {
        public void OnEnterPlay(CardRuntime rt, Card ally)
        {
            if (ally.Counters < 3)
            {
                ally.Counters = 3;
                rt.Say("갬빗: 전하 카운터 3개를 가진 채로 등장합니다.");
                rt.Refresh();
            }
        }
    }

    /// <summary>38005 로그답게 — 위협 3 + 특성 분기.</summary>
    [CardHandler("38005", Trigger = CardTrigger.Event)]
    public sealed class GoinRogueHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay) { rt.Game.W65GoinRogue(); }
    }

    /// <summary>38006 서던 크로스 — 피해 6 + 특성 분기.</summary>
    [CardHandler("38006", Trigger = CardTrigger.Event)]
    public sealed class SouthernCrossHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay) { rt.Game.W65SouthernCross(); }
    }

    /// <summary>38007 에너지 전이 — 접촉 이동 + 피해 2 + 치료 2 + 준비.</summary>
    [CardHandler("38007", Trigger = CardTrigger.Event)]
    public sealed class EnergyTransferHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay) { rt.Game.W65EnergyTransfer(); }
    }

    /// <summary>38008 방탄 미녀 — 공격 난입에서만 쓴다.</summary>
    [CardHandler("38008", Trigger = CardTrigger.PlayBlock)]
    public sealed class BulletproofBelleBlockHandler : IPlayBlockHandler
    {
        public string BlockReason(CardRuntime rt, Card card)
        {
            return "방탄 미녀: 접촉이 붙은 적이 공격할 때 방어 난입으로 사용합니다.";
        }
    }

    /// <summary>38008 방탄 미녀 — 난입 밖에서 내면 효과가 없다.</summary>
    [CardHandler("38008", Trigger = CardTrigger.Event)]
    public sealed class BulletproofBelleHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            rt.Say("방탄 미녀는 접촉이 붙은 적의 공격에 대한 방어 난입으로 사용합니다.");
        }
    }

    /// <summary>38009 초능력 적응 — 분류가 같은 이벤트를 손에.</summary>
    [CardHandler("38009", Trigger = CardTrigger.Event)]
    public sealed class SuperpowerAdaptationHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay) { rt.Game.W65SuperpowerAdaptation(); }
    }

    /// <summary>38010 아이스맨 — 하수인 등장 뒤 빙결 카운터로 기절.</summary>
    [CardHandler("38010", Trigger = CardTrigger.AllyEnter)]
    public sealed class IcemanAllyHandler : IAllyEnterHandler
    {
        public void OnEnterPlay(CardRuntime rt, Card ally)
        {
            if (ally.Counters < 3)
            {
                ally.Counters = 3;
                rt.Say("아이스맨: 빙결 카운터 3개를 가진 채로 등장합니다.");
            }
            rt.Refresh();
        }
    }

    /// <summary>38011 카르마 — [[정예]]가 아닌 하수인을 조종.</summary>
    [CardHandler("38011", Trigger = CardTrigger.AllyEnter)]
    public sealed class RogueKarmaHandler : IAllyEnterHandler
    {
        public void OnEnterPlay(CardRuntime rt, Card ally)
        {
            if (rt.Game.PlayingPayment == null) return;   // 손에서 플레이한 경우에만
            rt.Game.W65Karma(ally);
        }
    }

    /// <summary>38016 오늘은 안 돼! — 방어 난입에서만 쓴다.</summary>
    [CardHandler("38016", Trigger = CardTrigger.PlayBlock)]
    [CardHandler("52015", Trigger = CardTrigger.PlayBlock)]   // Wave 9 — 실크 팩 재판
    public sealed class NotTodayBlockHandler : IPlayBlockHandler
    {
        public string BlockReason(CardRuntime rt, Card card)
        {
            return "오늘은 안 돼!: 히어로가 공격을 방어할 때 방어 난입으로 사용합니다.";
        }
    }

    /// <summary>38016 오늘은 안 돼! — 난입 밖에서 내면 효과가 없다.</summary>
    [CardHandler("38016", Trigger = CardTrigger.Event)]
    [CardHandler("52015", Trigger = CardTrigger.Event)]   // Wave 9 — 실크 팩 재판
    public sealed class NotTodayHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            rt.Say("오늘은 안 돼!는 방어 난입으로 사용합니다.");
        }
    }

    /// <summary>38019 X-유전자 — [wild] 자원 1개(아이덴티티 고유 이벤트용).</summary>
    [CardHandler("38019", Trigger = CardTrigger.Resource)]
    public sealed class RogueXGeneHandler : IResourceHandler
    {
        public bool AddResourceOption(CardRuntime rt, Card card, Card playing, List<ResourceOption> opts)
        {
            if (playing == null || playing.Def == null) return false;
            if (playing.Def.Kind != CardType.Event) return false;   // 웨이브6 로그 검수 — 이벤트만
            if (DeckRules.IdentityOwner(playing.Def.Code) == null) return false;   // 아이덴티티 고유 이벤트만
            return rt.Game.W65XGeneResource(card, opts);
        }
    }

    /// <summary>38024 치명적인 접촉 — 의무. 선택지가 아니라 조건 분기다:
    /// 현혹이 아군에게 붙어 있으면 그 캐릭터에게 피해 2, 아니면 메인 음모 위협 2. 어느 쪽이든 버린다.</summary>
    [CardHandler("38024", Trigger = CardTrigger.Obligation)]
    public sealed class DeadlyTouchHandler : IObligationHandler
    {
        public void ResolveSecondOption(CardRuntime rt, Card obligation)
        {
            rt.Game.W65DeadlyTouch(obligation);
            foreach (PlayerState p in rt.Game.Players) p.Play.Remove(obligation);
            obligation.Zone = Zone.EncounterDiscard;
            if (!rt.Game.EncounterDiscard.Contains(obligation)) rt.Game.EncounterDiscard.Add(obligation);
        }
    }

    /// <summary>38025 미스티크 — 교전한 뒤 현혹을 덱에 섞는다.</summary>
    [CardHandler("38025", Trigger = CardTrigger.MinionEnter)]
    public sealed class RogueMystiqueEnterHandler : IMinionEnterHandler
    {
        public void OnMinionEnter(CardRuntime rt, Card minion) { rt.Game.W65MystiqueEngages(minion); }
    }

    /// <summary>38026 미스티크의 계략 — 격파될 때 현혹을 덱에.</summary>
    [CardHandler("38026", Trigger = CardTrigger.SideSchemeDefeat)]
    public sealed class RogueMystiqueSchemeHandler : ISideSchemeDefeatHandler
    {
        public void OnSideSchemeDefeated(CardRuntime rt, Card scheme) { rt.Game.W65MystiqueSchemeDefeated(); }
    }

    /// <summary>38027 속아 넘어감 — 덱으로 돌아가고 쇄도.</summary>
    [CardHandler("38027", Trigger = CardTrigger.Treachery)]
    public sealed class MisledHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery) { rt.Game.W65Misled(treachery); }
    }

    // ── 레이버 모듈러 ────────────────────────────────────────────

    /// <summary>38029~38033 레이버 — 팀워크(레이버).</summary>
    [CardHandler("38029", Trigger = CardTrigger.MinionEnter)]
    [CardHandler("38030", Trigger = CardTrigger.MinionEnter)]
    [CardHandler("38031", Trigger = CardTrigger.MinionEnter)]
    [CardHandler("38032", Trigger = CardTrigger.MinionEnter)]
    [CardHandler("38033", Trigger = CardTrigger.MinionEnter)]
    public sealed class ReaverTeamworkHandler : IMinionEnterHandler
    {
        public void OnMinionEnter(CardRuntime rt, Card minion)
        {
            string code = minion.Def != null ? minion.Def.Code : "";
            if (code == "38029") rt.Game.W65DonaldPierce();
            else if (code == "38030") rt.Game.W65Skullbuster();
            else if (code == "38031") rt.Game.W65Bonebreaker();
            // v3.15.8 — 38032·38033 의 사이버네틱 강화는 '공개될 때'다. 찾아서 놓기에는 발동하지 않는다.
            else if ((code == "38032" || code == "38033") && rt.IsRevealed) rt.Game.W65ReaverCybernetics(minion);
            // 38032·38033 은 '공개될 때'가 먼저, 팀워크가 나중이다(2024-03-29 개정).
            rt.Game.W65Teamwork(minion);
        }
    }

    /// <summary>38034 리버즈 — 격파될 때 레이버 하수인이 나올 때까지 조우 덱을 버린다.</summary>
    [CardHandler("38034", Trigger = CardTrigger.SideSchemeDefeat)]
    public sealed class ReaversSchemeHandler : ISideSchemeDefeatHandler
    {
        public void OnSideSchemeDefeated(CardRuntime rt, Card scheme) { rt.Game.W65TheReaversDefeated(); }
    }

    /// <summary>38035 사이버네틱 강화 — 하수인에게 장착.</summary>
    [CardHandler("38035", Trigger = CardTrigger.Attach)]
    public sealed class CyberneticEnhancementsHandler : IAttachHandler
    {
        public bool Attach(CardRuntime rt, Card attachment)
        {
            rt.Game.W65AttachCybernetics(attachment);
            return true;
        }
    }

    /// <summary>38028 의무실 — 일상 행동: 소진 → 위에 놓인 동료를 다시 플레이(소진 상태로 등장).</summary>
    [CardHandler("38028", Trigger = CardTrigger.Activate)]
    public sealed class Wave651MedLabHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card) { rt.Game.W65MedLabPlay(card); }
    }
}
