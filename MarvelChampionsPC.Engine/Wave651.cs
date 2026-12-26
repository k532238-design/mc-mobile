using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine.Cards;

namespace MarvelChampionsPC.Engine
{
    /// <summary>
    /// v3.14.1 — v3.14(Wave 6-5 갬빗 · 로그)에서 남겨 둔 투두 8건.
    ///  · 37026 벨라도나 · 37027 암살자 길드 · 37028 길드 암살자 — "공격해 캐릭터를 격파한 뒤" 강제 반응
    ///  · 38035 사이버네틱 강화 — 장착된 하수인이 공격한 뒤 이 장착물을 버린다
    ///  · 38027 속아 넘어감 — 손에 들어온 뒤 메인 음모에 위협 2
    ///  · 38011 카르마 — 카르마가 플레이를 떠나면 조종한 동료를 하수인으로 되돌린다
    ///  · 38028 의무실 — 결과 피해로 격파된 동료를 이 카드 위에 두고, 일상 행동으로 다시 플레이
    ///  · 37030 작전실 — 동료가 하수인을 격파한 뒤 위협 1 제거
    ///  · 38018 모이라 맥태거트 — [[뮤턴트]] 일상 캐릭터가 히어로로 전환한 뒤 1장 드로우
    ///  · 37018 엑스맨션(재판) — 일상 형태에서만 발동(원문 그대로)
    ///
    /// 원작 근거(FFG 룰 인서트 · RRG 1.6):
    ///  · "...attacks and defeats a character" — 그 활성화의 공격 피해로 캐릭터(영웅·동료)가 격파된 경우에만
    ///    반응한다. 공격이 격파하지 못했으면(피해 0·강인함·방지) 발동하지 않는다.
    ///  · "Alter-Ego Action" — 일상 형태에서만 발동할 수 있다(히어로 형태에서는 발동 불가).
    ///  · "place it here" — 카드는 서포트 위에 놓이며, 서포트가 플레이를 떠나면 함께 버려진다(CARD_RULES §0-1 4).
    ///  · "play the ally here as if it was in your hand" — 비용을 지불하고 플레이하며, 소진 상태로 등장한다.
    ///  · 조종([[지배됨]]) 동료는 조종원이 플레이를 떠나면 원래 하수인 카드로 돌아와 다시 교전한다.
    /// </summary>
    public sealed partial class Game
    {
        // ══════════════════════════════════════════════════════ 하수인 공격 · 격파 window

        /// <summary>지금 활성화 중인 하수인(없으면 null). '공격해 격파한 뒤' 판정의 창을 연다.</summary>
        public Card W65AttackingMinion;

        /// <summary>이번 하수인의 공격으로 캐릭터(영웅·동료)가 격파되었는가.</summary>
        public bool W65AttackDefeatedCharacter;

        /// <summary>구간45 E5 — 이번 하수인의 공격으로 동료가 격파되었는가
        /// (45136·45160은 동료 격파만, 45182b는 캐릭터 격파를 본다).</summary>
        public bool W65AttackDefeatedAlly;

        /// <summary>하수인의 공격을 시작할 때 창을 연다(공격 피해 전).</summary>
        public void W65BeginMinionAttack(Card minion)
        {
            W65AttackingMinion = minion;
            W65AttackDefeatedCharacter = false;
            W65AttackDefeatedAlly = false;
        }

        /// <summary>하수인의 공격이 끝난 뒤 — 37026 · 37028 · 37027 강제 반응과 38035 버리기.</summary>
        public void W65EndMinionAttack(Card minion)
        {
            bool defeated = W65AttackDefeatedCharacter;
            W65AttackingMinion = null;
            W65AttackDefeatedCharacter = false;
            W65AttackDefeatedAlly = false;
            if (GameEnded) return;

            // 38035 사이버네틱 강화 — 장착된 하수인이 공격한 뒤 이 장착물을 버린다.
            if (minion != null && minion.Def != null)
            {
                Card enh = minion.Attachments.FirstOrDefault(a => a.Def != null && a.Def.Code == "38035");
                if (enh != null)
                {
                    minion.Attachments.Remove(enh);
                    enh.Host = null;
                    ToEncounterDiscard(enh);
                    Say($"사이버네틱 강화: {Josa.Iga(minion.Name)} 공격했으므로 이 카드를 버립니다.");
                    Ui.Refresh();
                }
            }
            if (!defeated || minion == null || minion.Def == null) return;

            // 37026 벨라도나 · 37028 길드 암살자 — 공격해 캐릭터를 격파한 뒤 메인 음모에 위협.
            if (minion.Def.Code == "37026")
            {
                Say("벨라도나: 공격으로 캐릭터를 격파해 메인 음모에 위협 2를 놓습니다.");
                if (MainScheme != null) PlaceThreat(MainScheme, 2, "벨라도나");
                Ui.Animate(AnimKind.Banner, null, "위협 +2");
            }
            else if (minion.Def.Code == "37028")
            {
                Say("길드 암살자: 공격으로 캐릭터를 격파해 메인 음모에 위협 1을 놓습니다.");
                if (MainScheme != null) PlaceThreat(MainScheme, 1, "길드 암살자");
            }

            // 37027 암살자 길드 — [[암살자]] 하수인이 캐릭터를 격파한 뒤 이 음모에 위협 2.
            if (HasTrait(minion, "Assassin"))
            {
                Card guild = SideSchemes.FirstOrDefault(s => s.Def != null && s.Def.Code == "37027" && !IsTextBlanked(s));
                if (guild != null)
                {
                    Say($"암살자 길드: {Josa.Iga(minion.Name)} 캐릭터를 격파해 위협 2를 놓습니다.");
                    PlaceThreat(guild, 2, "암살자 길드");
                }
            }
            Ui.Refresh();
        }

        // ══════════════════════════════════════════════════════ 38027 속아 넘어감

        /// <summary>38027 속아 넘어감 — 손에 들어온 뒤 메인 음모에 위협 2(강제 반응).</summary>
        public void W65MisledEnteredHand(Card misled)
        {
            if (misled == null || GameEnded) return;
            Say("현혹: 손에 들어와 메인 음모에 위협 2를 놓습니다.");
            if (MainScheme != null) PlaceThreat(MainScheme, 2, "현혹");
            Ui.Animate(AnimKind.Banner, null, "현혹!");
            Ui.Refresh();
        }

        // ══════════════════════════════════════════════════════ 38011 카르마

        /// <summary>카르마가 조종 중인 동료(하수인이 변한 카드).</summary>
        public Card W65KarmaControlled;

        /// <summary>카르마 카드(38011).</summary>
        public Card W65KarmaCard;

        /// <summary>조종 중인 동료를 둔 플레이어.</summary>
        public PlayerState W65KarmaOwner;

        /// <summary>38011 카르마가 플레이를 떠났을 때 — 조종한 동료를 다시 하수인으로 되돌린다.</summary>
        public void W65KarmaLeavesPlay()
        {
            Card ctrl = W65KarmaControlled;
            PlayerState owner = W65KarmaOwner;
            W65KarmaControlled = null;
            W65KarmaCard = null;
            W65KarmaOwner = null;
            if (ctrl == null || ctrl.Def == null) return;
            if (owner == null) owner = PlayerOf(Identity);
            if (owner == null) return;
            // 이미 격파·다른 경로로 플레이를 떠났으면 돌려놓을 것이 없다.
            if (!owner.Play.Contains(ctrl)) return;
            owner.Play.Remove(ctrl);
            if (Play.Contains(ctrl)) Play.Remove(ctrl);
            // 하수인으로 돌아가므로 장착·업그레이드는 정상 경로로 버리고, 받은 피해는 그대로 둔다.
            int carriedDamage = ctrl.Damage;
            foreach (Card a in ctrl.Attachments.ToList()) DiscardFromPlay(a);
            ResetCard(ctrl);                 // Def 를 원래 하수인 카드로 되돌린다
            ctrl.Zone = Zone.Play;
            ctrl.MaxHp = ctrl.Def.Hp;
            ctrl.Damage = Math.Max(0, Math.Min(carriedDamage, ctrl.MaxHp));
            ctrl.Exhausted = false;
            ctrl.Owner = null;
            ctrl.EngagedWith = owner;
            if (!Minions.Contains(ctrl)) Minions.Add(ctrl);
            Say($"카르마가 플레이를 떠나 조종하던 {Josa.QIga(ctrl.Name)} 하수인으로 돌아와 다시 교전 상태가 됩니다.");
            Ui.Animate(AnimKind.Banner, null, "조종 해제");
            using (As(owner)) { RecalcIdentity(); }
            Ui.Refresh();
        }

        // ══════════════════════════════════════════════════════ 38028 의무실

        /// <summary>의무실 위에 놓인 동료(없으면 null).</summary>
        public Card W65MedLabHeld(Card lab)
        {
            if (lab == null) return null;
            return lab.Attachments.FirstOrDefault(a => a.Def != null && a.Def.Kind == CardType.Ally);
        }

        /// <summary>
        /// 38028 의무실 — 결과 피해로 동료가 격파된 뒤: 의무실을 소진해 그 동료를 이 카드 위에 놓는다.
        /// (한 번에 1명)
        /// </summary>
        public bool W65OfferMedLab(Card defeated, PlayerState allyOwner)
        {
            if (defeated == null || defeated.Def == null || GameEnded) return false;
            if (defeated.Def.Kind != CardType.Ally) return false;
            foreach (PlayerState p in PlayersInPlayerOrder())
            {
                if (p == null || p.Defeated) continue;
                Card lab = p.Play.FirstOrDefault(c => c.Def != null && c.Def.Code == "38028" &&
                                                      !c.Exhausted && !IsTextBlanked(c));
                if (lab == null) continue;
                if (W65MedLabHeld(lab) != null) continue;      // 한 번에 1명
                using (As(p))
                {
                    var prompt = new ChoicePrompt
                    {
                        Title = "의무실",
                        Message = $"{Josa.Iga(defeated.Name)} 결과 피해로 쓰러졌습니다. 의무실을 소진해 이 동료를 의무실 위에 놓을까요?",
                        PreviewCode = "38028",
                        CancelLabel = "넘어간다"
                    };
                    prompt.Add("놓는다 — 의무실 위로");
                    if (Choose(prompt) != 0) continue;
                    PlayerState owner = allyOwner ?? p;
                    if (!owner.Discard.Remove(defeated)) Discard.Remove(defeated);
                    Discard.Remove(defeated);
                    defeated.Host = lab;
                    defeated.Zone = Zone.Play;
                    if (!lab.Attachments.Contains(defeated)) lab.Attachments.Add(defeated);
                    lab.Exhausted = true;
                    Say($"의무실: {Josa.Eul(defeated.Name)} 의무실 위에 놓습니다.");
                    Ui.Animate(AnimKind.Banner, null, "의무실");
                    Ui.Refresh();
                    return true;
                }
            }
            return false;
        }

        /// <summary>38028 의무실 — 일상 행동: 소진 → 위에 놓인 동료를 손에서 낸 것처럼 플레이(소진 상태로 등장).</summary>
        public void W65MedLabPlay(Card lab)
        {
            if (lab == null || GameEnded) return;
            if (IsTextBlanked(lab))
            {
                Say("의무실: 본문이 무효입니다.");
                Ui.Sound(SoundKind.Deny);
                return;
            }
            if (Form != Form.AlterEgo)
            {
                Say("의무실: 일상 행동입니다.");
                Ui.Sound(SoundKind.Deny);
                return;
            }
            if (lab.Exhausted)
            {
                Say("의무실이 이미 소진되었습니다.");
                Ui.Sound(SoundKind.Deny);
                return;
            }
            Card held = W65MedLabHeld(lab);
            if (held == null)
            {
                Say("의무실: 위에 놓인 동료가 없습니다.");
                Ui.Sound(SoundKind.Deny);
                return;
            }
            if (AllyCount >= AllyLimit)
            {
                Say("의무실: 동료 한도에 도달해 플레이할 수 없습니다.");
                Ui.Sound(SoundKind.Deny);
                return;
            }
            string reqTrait = Cards.CardLookup.RequiredPlayTrait(held.Def.Code);
            if (reqTrait != null && !HasTrait(Identity, reqTrait))
            {
                Say($"의무실: {Josa.Eun(held.Name)} [[{reqTrait}]] 아이덴티티만 플레이할 수 있습니다.");
                Ui.Sound(SoundKind.Deny);
                return;
            }
            if (held.Def.Unique && DuplicateUniqueInPlay(held))
            {
                Say($"{Josa.Eun(held.Name)} 고유 카드입니다. 이미 같은 카드가 플레이 영역에 있습니다.");
                Ui.Sound(SoundKind.Deny);
                return;
            }
            int cost = ComputeCost(held.Def);
            PaymentResult medPay = new PaymentResult();   // 구간35 P7 — 손에서 플레이 취급
            if (!CanAfford(cost, held))
            {
                Say($"{held.Name}: 비용 {cost}를 지불할 자원이 부족합니다.");
                Ui.Sound(SoundKind.Bad);
                return;
            }
            if (cost > 0)
            {
                var req = new PaymentRequest
                {
                    Title = held.Def.Ko + " (의무실)",
                    CardKo = held.Def.Ko,
                    Message = $"비용 {Josa.Eul(cost)} 지불하세요.",
                    Card = held.Def,
                    PlayingCard = held,
                    Cost = cost,
                    DiscountInfo = HelicarrierBonus,   // 표시 전용 — Cost 에 이미 반영됨(UX 2차 섹션 5)
                    DiscountAllowed = true      // 행동 타이밍의 카드 플레이
                };
                req.Options.AddRange(BuildPaymentOptions(held));
                PaymentResult pay = Ui.Pay(req);
                if (pay == null || pay.Cancelled)
                {
                    Say("의무실: 플레이 취소");
                    return;
                }
                ApplyPayment(pay, cost, held);
                medPay = pay;
            }
            else ConsumeOneShotDiscounts(held);
            lab.Attachments.Remove(held);
            held.Host = null;
            Discard.Remove(held);
            Play.Remove(held);
            ResetCard(held);
            held.Zone = Zone.Play;
            Play.Add(held);
            held.Owner = Active;
            InitEntryCounters(held);
            held.Exhausted = true;         // 소진 상태로 등장한다
            lab.Exhausted = true;
            Say($"{held.Name}: 의무실에서 플레이! (소진 상태로 등장)");
            Ui.Animate(AnimKind.Banner, null, held.Name + "!");
            // 구간35 P7 — "손에서 낸 것처럼"이라 손 플레이 반응(카르마 등)이 발동한다.
            var prevPay = Active.PlayingPayment;
            bool prevFromHand = AllyEnteringFromHand;
            bool prevByPlay = AllyEnteringByPlay;
            var prevPlayedBy = AllyEnteringPlayedBy;
            Active.PlayingPayment = medPay;
            AllyEnteringFromHand = true;
            AllyEnteringByPlay = true;
            AllyEnteringPlayedBy = Active;
            try { OnAllyEnter(held); }
            finally
            {
                Active.PlayingPayment = prevPay; AllyEnteringFromHand = prevFromHand;
                AllyEnteringByPlay = prevByPlay; AllyEnteringPlayedBy = prevPlayedBy;
            }
            RefreshGrantedTraits();
            Ui.Refresh();
        }

        // ══════════════════════════════════════════════════════ 37030 작전실

        /// <summary>37030 작전실 — 동료가 하수인을 격파한 뒤: 소진 → 음모 하나에서 위협 1 제거.</summary>
        public void W65OfferWarRoom(Card attacker)
        {
            if (GameEnded) return;
            foreach (PlayerState p in PlayersInPlayerOrder())
            {
                if (p == null || p.Defeated) continue;
                Card room = p.Play.FirstOrDefault(c => c.Def != null && c.Def.Code == "37030" &&
                                                      !c.Exhausted && !IsTextBlanked(c));
                if (room == null) continue;
                using (As(p))
                {
                    var prompt = new ChoicePrompt
                    {
                        Title = "작전실",
                        Message = $"{Josa.Iga((attacker != null ? attacker.Name : "동료"))} 하수인을 격파했습니다. 작전실을 소진해 음모 하나에서 위협 1을 제거할까요?",
                        PreviewCode = "37030",
                        CancelLabel = "넘어간다"
                    };
                    prompt.Add("사용한다 — 위협 1 제거");
                    if (Choose(prompt) != 0) continue;
                    Card scheme = PickSchemeForThreatRemoval(1);
                    if (scheme == null) continue;
                    room.Exhausted = true;
                    Say($"작전실: '{scheme.Name}'에서 위협 1 제거");
                    RemoveThreat(scheme, 1, "작전실");
                    Ui.Refresh();
                }
            }
        }

        // ══════════════════════════════════════════════════════ 38018 모이라 맥태거트

        /// <summary>38018 모이라 맥태거트 — [[뮤턴트]] 일상 캐릭터가 히어로로 전환한 뒤 그 플레이어가 1장 드로우.</summary>
        public void W65OfferMoira(PlayerState flipping)
        {
            if (GameEnded || flipping == null) return;
            // 웨이브6 로그 검수 — 전환한 플레이어의 일상 면 특성으로 판정(Active 면 아님).
            // 구간35 P5 — 다른 효과로 얻은 뮤턴트 특성(접촉 복사·부여 특성)도 인정한다.
            bool mutantAlter = flipping.AlterDef != null && TraitsContain(flipping.AlterDef.Traits ?? "", "Mutant");
            if (!mutantAlter && flipping.W65CopiedTraits.Any(t => string.Equals(t, "Mutant", StringComparison.OrdinalIgnoreCase))) mutantAlter = true;
            if (!mutantAlter && flipping.Identity != null && flipping.Identity.GrantedTraits.Any(t => string.Equals(t, "Mutant", StringComparison.OrdinalIgnoreCase))) mutantAlter = true;
            if (!mutantAlter) return;
            foreach (PlayerState p in PlayersInPlayerOrder())
            {
                if (p == null || p.Defeated) continue;
                Card moira = p.Play.FirstOrDefault(c => c.Def != null && c.Def.Code == "38018" &&
                                                       !c.Exhausted && !IsTextBlanked(c));
                if (moira == null) continue;
                using (As(p))
                {
                    var prompt = new ChoicePrompt
                    {
                        Title = "모이라 맥태거트",
                        Message = "[[뮤턴트]] 일상 캐릭터가 히어로로 전환했습니다. 모이라 맥태거트를 소진해 그 플레이어가 카드 1장을 뽑게 할까요?",
                        PreviewCode = "38018",
                        CancelLabel = "넘어간다"
                    };
                    prompt.Add("사용한다 — 카드 1장");
                    if (Choose(prompt) != 0) continue;
                    moira.Exhausted = true;
                    Say("모이라 맥태거트: 카드 1장을 뽑습니다.");
                    DrawFor(flipping, 1);
                    Ui.Refresh();
                }
            }
        }
    }
}
