using System;
using System.Collections.Generic;
using System.Linq;

namespace MarvelChampionsPC.Engine
{
    /// <summary>
    /// Wave 11 구간 F — 엘렉트라 영웅 팩(코드 63) 카드별 효과.
    /// 공용 상태·수치·반응 훅은 Wave116.cs, 등록은 Cards/Handlers/Wave116Handlers.cs.
    /// </summary>
    public sealed partial class Game
    {
        // ══════════════════════════════════════════════ 이벤트

        public void W116ResolveEvent(Card card)
        {
            if (card == null || card.Def == null || GameEnded) return;
            PlayerState p = Active;
            switch (card.Def.Code)
            {
                case "63006":   // 곡예 실력 — 준비 + 뒷면 부스트 1장
                    if (p.Identity != null) TryReady(p.Identity, "곡예 실력", p);
                    Say("곡예 실력: 엘렉트라를 준비시킵니다.");
                    W116DealFacedownBoost(p, "곡예 실력");
                    break;
                case "63007":   // 치명적인 일격 — 최대 피해 5, 격파하면 닌자 섞기
                {
                    Card target = PickEnemy("치명적인 일격 — 피해를 줄 적");
                    if (target == null) break;
                    int amount = W116PickAmount("치명적인 일격", "줄 피해량을 정하세요.", 5, "63007");
                    int hpBefore = target.MaxHp - target.Damage;
                    int stageBefore = VillainStage;
                    StrikeAndRetaliate(p.Identity, target, amount, "치명적인 일격", false);
                    // 빌런 단계 격파도 그 적을 격파한 것으로 센다.
                    if (hpBefore > 0 && (!Enemies.Contains(target) ||
                                         (target == Villain && VillainStage != stageBefore)))
                        W116ShuffleNinjaIntoEncounter(p, "치명적인 일격");
                    break;
                }
                case "63008":   // 은밀한 이동 — 위협 최대 4 제거 + 닌자 섞기
                {
                    var schemes = new List<Card>();
                    if (MainScheme != null) schemes.Add(MainScheme);
                    schemes.AddRange(SideSchemes);
                    if (schemes.Count == 0) break;
                    Card scheme = schemes.Count == 1 ? schemes[0]
                        : PickSchemeList("은밀한 이동 — 위협을 제거할 음모", schemes);
                    if (scheme != null)
                    {
                        int amount = W116PickAmount("은밀한 이동", "제거할 위협을 정하세요.", 4, "63008");
                        RemoveThreat(scheme, amount, "은밀한 이동",
                                     ThreatRemovalSource.HeroThwart);
                    }
                    W116ShuffleNinjaIntoEncounter(p, "은밀한 이동");
                    break;
                }
                case "63009":   // 사이 일격 — 피해 3, 사이마다 닌자 섞기
                {
                    Card target = PickEnemy("사이 일격 — 피해 3점을 줄 적");
                    if (target != null)
                        StrikeAndRetaliate(p.Identity, target, 3, "사이 일격", false);
                    int sais = p.Play.Count(c => W116Code(c, "63012"));
                    for (int i = 0; i < sais && !GameEnded; i++)
                        W116ShuffleNinjaIntoEncounter(p, "사이 일격");
                    break;
                }
                case "63017":   // 콤보 공격 — 피해 2(무술가면 3) 나눠 주기
                {
                    int total = p.Identity != null &&
                                HasTrait(p.Identity, "Martial Artist") ? 3 : 2;
                    Say($"콤보 공격: 적들에게 피해 {total}점을 나눠 줍니다.");
                    // 나눠 주는 피해는 대상마다 한 번에 배정한다(1점씩 나누면
                    // 강인함·보복·정확 격파 판정이 대상마다 쪼개진다).
                    int left = total;
                    var chosen = new List<Card>();
                    while (left > 0 && !GameEnded && Enemies.Any())
                    {
                        Card target = PickEnemy($"콤보 공격 — 남은 피해 {left}",
                                                true, true, false,
                                                chosen.Count > 0 ? chosen : null);
                        if (target == null) break;
                        int amount = left == 1 ? 1
                            : W116PickAmount("콤보 공격",
                                             $"{target.Name}에게 줄 피해를 정하세요. (남은 {left})",
                                             left, "63017");
                        StrikeAndRetaliate(p.Identity, target, amount, "콤보 공격", false);
                        chosen.Add(target);
                        left -= amount;
                    }
                    break;
                }
                case "63018":   // 연쇄 반응 — 2 → 격파하면 2 → 격파하면 3
                {
                    int[] amounts = { 2, 2, 3 };
                    var hit = new List<Card>();
                    for (int i = 0; i < amounts.Length && !GameEnded && Enemies.Any(); i++)
                    {
                        // 두 번째·세 번째 적은 앞의 적과 다른 적이어야 한다.
                        Card target = PickEnemy($"연쇄 반응 — 피해 {amounts[i]}점을 줄 적",
                                                true, true, false,
                                                hit.Count > 0 ? hit : null);
                        if (target == null) break;
                        int stageBefore = VillainStage;
                        StrikeAndRetaliate(p.Identity, target, amounts[i],
                                           "연쇄 반응", false);
                        hit.Add(target);
                        // 빌런 단계 격파도 격파로 센다(다음 단계는 같은 적이라 다시 고를 수 없다).
                        bool defeated = !Enemies.Contains(target) ||
                                        (target == Villain && VillainStage != stageBefore);
                        if (!defeated) break;
                    }
                    break;
                }
                case "63019":   // 신경 타격 — 피해 2 + 기절/혼란
                {
                    Card target = PickEnemy("신경 타격 — 피해 2점을 줄 적");
                    if (target == null) break;
                    StrikeAndRetaliate(p.Identity, target, 2, "신경 타격", false);
                    if (!GameEnded && Enemies.Contains(target))
                    {
                        var prompt = new ChoicePrompt
                        {
                            Title = "신경 타격",
                            Message = $"{target.Name}을(를) 기절시키거나 혼란 상태로 만드세요.",
                            PreviewCode = "63019",
                            Cancelable = false
                        };
                        prompt.Add("기절시킨다", "stun");
                        prompt.Add("혼란 상태로 만든다", "confuse");
                        int i = Choose(prompt);
                        string mode = i >= 0 && i < prompt.Options.Count
                            ? prompt.Options[i].Tag as string : "stun";
                        AddStatus(target,
                                  mode == "confuse" ? Status.Confused : Status.Stunned,
                                  mode == "confuse" ? "혼란" : "기절");
                    }
                    break;
                }
                case "63023":   // 그림자 사냥 — 조우 덱 맨 위 8장에서 1장을 맨 위에
                {
                    var top = EncounterDeck.Take(8).ToList();
                    if (top.Count == 0)
                    {
                        Say("그림자 사냥: 조우 덱에 카드가 없습니다.");
                        break;
                    }
                    Card pick = W116PickCard("그림자 사냥 — 조우 덱 맨 위에 놓을 카드",
                                             top, "63023");
                    if (pick == null) break;
                    EncounterDeck.Remove(pick);
                    Shuffle(EncounterDeck);
                    pick.Zone = Zone.EncounterDeck;
                    EncounterDeck.Insert(0, pick);
                    Say($"그림자 사냥: 조우 덱을 섞고 {pick.Name}을(를) 맨 위에 놓습니다.");
                    break;
                }
            }
            Ui.Refresh();
        }

        private int W116PickAmount(string title, string message, int max, string code)
        {
            if (max <= 1) return max;
            var prompt = new ChoicePrompt
            {
                Title = title,
                Message = message,
                PreviewCode = code,
                Cancelable = false
            };
            for (int i = max; i >= 1; i--) prompt.Add(i.ToString(), i);
            int idx = Choose(prompt);
            return idx >= 0 && idx < prompt.Options.Count
                ? (int)prompt.Options[idx].Tag : max;
        }

        // ══════════════════════════════════════════════ 활성화(클릭)

        public void W116Activate(Card card)
        {
            if (card == null || card.Def == null || GameEnded) return;
            PlayerState p = ControllerOf(card) ?? card.Owner ?? Active;
            using (As(p))
            {
                switch (card.Def.Code)
                {
                    case "63010":
                        Say("부활 제단: 격파되려 할 때 게임에서 제거해 체력을 9로 맞추고 의무 카드를 공개합니다.");
                        break;
                    case "63011":
                        Say("화이트 타이거: 히어로 형태로 전환한 뒤 닌자 덱 맨 위를 조우 덱에 섞습니다. 닌자 덱이 비었으면 뒷면 부스트 1장을 받습니다.");
                        break;
                    case "63012":   // 엘렉트라의 사이 — 소진 → 피해 1 + 다음 이벤트 -1
                    {
                        if (p.Form != Form.Hero)
                        {
                            Say("엘렉트라의 사이: 히어로 행동이라 히어로 형태에서만 사용할 수 있습니다.");
                            break;
                        }
                        if (card.Exhausted)
                        {
                            Say("엘렉트라의 사이가 이미 소진되었습니다.");
                            break;
                        }
                        Card target = PickEnemy("엘렉트라의 사이 — 피해 1점을 줄 적");
                        if (target == null) break;
                        card.Exhausted = true;
                        StrikeAndRetaliate(p.Identity, target, 1, "엘렉트라의 사이", false);
                        W116SetSaiDiscount(p);
                        Say("엘렉트라의 사이: 이번 단계에 플레이하는 다음 [[곡예]]/[[공격]] 이벤트 비용 -1");
                        break;
                    }
                    case "63013":
                        Say("핸드와의 과거: 손패 크기 +1. 형태를 전환하면 버려집니다. 증폭 아이콘이 있습니다.");
                        break;
                    case "63014":
                        Say("은신 숙련: 공격하거나 공격받을 때 강제 난입으로 그 공격 피해를 ±3 하고 덱 맨 위에 놓입니다.");
                        break;
                    case "63015":   // 샹치 — 링 카운터 제거 → 피해 1 (라운드당 2회)
                    {
                        if (card.Counters <= 0)
                        {
                            Say("샹치: 링 카운터가 없습니다.");
                            break;
                        }
                        if (!W116ShangChiCanUse(p))
                        {
                            Say("샹치: 이번 라운드에 이미 2회 사용했습니다.");
                            break;
                        }
                        Card target = PickEnemy("샹치 — 피해 1점을 줄 적");
                        if (target == null) break;
                        card.Counters--;
                        W116ShangChiUsed(p);
                        Say($"샹치: 링 카운터 1개 제거 (남은 {card.Counters}개)");
                        DealDamage(target, 1, false, "샹치");
                        break;
                    }
                    case "63020":
                        Say("전투의 흐름: 공격해 적을 정확히 격파한 뒤 버리면 카드 3장을 뽑습니다.");
                        break;
                    case "63021":   // 수리검 — 카운터 제거 → 피해 1
                    {
                        if (p.Form != Form.Hero)
                        {
                            Say("수리검: 히어로 행동이라 히어로 형태에서만 사용할 수 있습니다.");
                            break;
                        }
                        if (card.Counters <= 0)
                        {
                            Say("수리검: 수리검 카운터가 없습니다.");
                            break;
                        }
                        Card target = PickEnemy("수리검 — 피해 1점을 줄 적");
                        if (target == null) break;
                        card.Counters--;
                        Say($"수리검: 수리검 카운터 1개 제거 (남은 {card.Counters}개)");
                        DealDamage(target, 1, false, "수리검");
                        if (card.Counters <= 0 && p.Play.Contains(card))
                            DiscardFromPlay(card, "수리검");
                        break;
                    }
                    case "63027":   // 악마와의 춤 — 버리고 장착된 적에게 피해 3
                    {
                        if (p.Form != Form.Hero)
                        {
                            Say("악마와의 춤: 히어로 행동이라 히어로 형태에서만 사용할 수 있습니다.");
                            break;
                        }
                        Card host = card.Host;
                        DiscardFromPlay(card, "악마와의 춤");
                        if (host != null && Enemies.Contains(host))
                            StrikeAndRetaliate(p.Identity, host, 3, "악마와의 춤", false);
                        else
                            Say("악마와의 춤: 장착된 적이 없어 피해가 없습니다.");
                        break;
                    }
                    case "63028":   // 핸드의 세뇌 — 일상 행동: 아이덴티티 소진 → 버리기
                    {
                        if (p.Form != Form.AlterEgo)
                        {
                            Say("핸드의 세뇌: 일상 행동이라 일상 형태에서만 사용할 수 있습니다.");
                            break;
                        }
                        if (p.Identity == null || p.Identity.Exhausted)
                        {
                            Say("핸드의 세뇌: 아이덴티티가 이미 소진되었습니다.");
                            break;
                        }
                        p.Identity.Exhausted = true;
                        DiscardFromPlay(card, "핸드의 세뇌");
                        Say("핸드의 세뇌: 아이덴티티를 소진해 의무 카드를 버립니다.");
                        break;
                    }
                    case "63031":   // 핸드 카타나 — 자원 2 소비 → 버리기
                    {
                        if (p.Form != Form.Hero)
                        {
                            Say("핸드 카타나: 히어로 행동이라 히어로 형태에서만 사용할 수 있습니다.");
                            break;
                        }
                        var req = new PaymentRequest
                        {
                            Title = "핸드 카타나",
                            Message = "아무 종류의 자원 2개를 소비하세요.",
                            CardKo = card.Name,
                            Card = card.Def,
                            Cost = 2,
                            CancelLabel = "취소"
                        };
                        req.Options.AddRange(BuildPaymentOptions(null));
                        PaymentResult pay = Ui.Pay(req);
                        if (pay == null || pay.Cancelled || !PaymentMeets(req, pay))
                        {
                            Say("핸드 카타나: 자원을 내지 않았습니다.");
                            break;
                        }
                        ApplyPayment(pay, 2);
                        DiscardFromPlay(card, "핸드 카타나");
                        Say("핸드 카타나: 자원 2개를 소비해 버립니다.");
                        break;
                    }
                    default:
                        Say($"{card.Name}은(는) 직접 사용하는 능력이 없습니다.");
                        break;
                }
            }
            Ui.Refresh();
        }

        // ══════════════════════════════════════════════ 동료 등장·기본 능력 뒤

        public void W116AllyEnter(Card ally)
        {
            if (W116Code(ally, "63015"))
            {
                ally.Counters = 10;
                Say("샹치: 링 카운터 10개를 놓은 채로 플레이 영역에 들어옵니다.");
            }
        }

        /// <summary>데어데블(63005) 반응: 기본 능력 뒤 조우 버린 더미 카드 1장을 조우 덱 맨 위에.</summary>
        public void W116AfterAllyBasicPower(Card ally)
        {
            if (GameEnded || !W116Code(ally, "63005") || IsTextBlanked(ally)) return;
            if (EncounterDiscard.Count == 0) return;
            PlayerState p = ControllerOf(ally) ?? ally.Owner ?? Active;
            using (As(p))
            {
                if (!W116Ask("데어데블",
                        "조우 버린 더미의 카드 1장을 조우 덱 맨 위에 놓을까요?",
                        "63005", "맨 위에 놓는다"))
                    return;
                Card pick = W116PickCard("데어데블 — 조우 덱 맨 위에 놓을 카드",
                                         EncounterDiscard.ToList(), "63005");
                if (pick == null) return;
                EncounterDiscard.Remove(pick);
                pick.Zone = Zone.EncounterDeck;
                EncounterDeck.Insert(0, pick);
                Say($"데어데블: {pick.Name}을(를) 조우 덱 맨 위에 놓습니다.");
            }
            Ui.Refresh();
        }

        /// <summary>문 나이트(63039) 난입: 방어할 때 자원 최대 3개 소비, 종류별 효과.</summary>
        public int W116MoonKnightDefend(Card ally, Card attacker, int amount)
        {
            if (GameEnded || !W116Code(ally, "63039") || IsTextBlanked(ally))
                return amount;
            PlayerState p = ControllerOf(ally) ?? ally.Owner ?? Active;
            using (As(p))
            {
                var prompt = new ChoicePrompt
                {
                    Title = "문 나이트",
                    Message = "자원을 소비해 방어 효과를 얻을까요? ([energy] 피해 2 방지 · [mental] 공격자 부스트 1장 버리기 · [physical] 공격자에게 피해 2)",
                    PreviewCode = "63039",
                    CancelLabel = "넘어간다"
                };
                prompt.Add("자원을 소비한다");
                if (Choose(prompt) != 0) return amount;

                // 소비할 자원 종류를 고른다(종류마다 최대 1개, 총 최대 3개).
                var kinds = new List<string>();
                foreach (var (label, mix) in new[]
                         { ("[energy] — 피해 2 방지", "e"),
                           ("[mental] — 공격자 부스트 카드 1장 버리기", "m"),
                           ("[physical] — 공격자에게 피해 2점", "p") })
                {
                    if (W116Ask("문 나이트", label + " 효과를 위해 자원을 소비할까요?",
                                "63039", "소비한다"))
                        kinds.Add(mix);
                }
                if (kinds.Count == 0) return amount;
                string mixAll = string.Concat(kinds);
                if (!W93SpendMix(mixAll, "문 나이트", "63039")) return amount;

                if (kinds.Contains("e"))
                {
                    amount = Math.Max(0, amount - 2);
                    Say($"문 나이트: [energy] — 이 공격의 피해를 2 방지합니다. (남은 피해 {amount})");
                }
                if (kinds.Contains("m") && attacker != null)
                {
                    Card boost = attacker.FacedownBoosts.FirstOrDefault(IsFacedownBoostCard);
                    bool counted = false;
                    if (boost == null && BoostCards.Count > 0)
                    {
                        // 이미 뒤집힌 부스트는 아이콘이 공격 피해에 들어가 있어,
                        // 버리면 그만큼 피해도 줄여야 한다(뒤집히기 전 버리는 것과 같은 결과).
                        boost = BoostCards.Count == 1 ? BoostCards[0]
                            : W116PickCard("문 나이트 — 버릴 부스트 카드",
                                           BoostCards.ToList(), "63039") ?? BoostCards[0];
                        counted = true;
                    }
                    if (boost != null)
                    {
                        attacker.FacedownBoosts.Remove(boost);
                        BoostCards.Remove(boost);
                        boost.Host = null;
                        boost.FaceDown = false;
                        ToEncounterDiscard(boost);
                        Say($"문 나이트: [mental] — 공격자의 부스트 카드 {boost.Name}을(를) 버립니다.");
                        if (counted)
                        {
                            int cut = boost.Def.Boost;
                            if (BoostCards.Count == 0) cut += AmplifyIconsInPlay();
                            if (cut > 0)
                            {
                                amount = Math.Max(0, amount - cut);
                                Say($"문 나이트: 버린 부스트 아이콘만큼 공격 피해 -{cut} (남은 피해 {amount})");
                            }
                        }
                    }
                    else Say("문 나이트: [mental] — 버릴 부스트 카드가 없습니다.");
                }
                if (kinds.Contains("p") && attacker != null && Enemies.Contains(attacker))
                {
                    Say("문 나이트: [physical] — 공격자에게 피해 2점을 줍니다.");
                    DealDamage(attacker, 2, false, "문 나이트");
                    // 방어 난입 피해로 공격자가 격파되면 공격은 여기서 끝난다.
                    if (!Enemies.Contains(attacker))
                    {
                        Say("문 나이트: 공격자가 격파되어 공격이 끝납니다.");
                        amount = 0;
                    }
                }
            }
            Ui.Refresh();
            return amount;
        }

        // ══════════════════════════════════════════════ 조우 카드

        /// <summary>닌자 배반·이중 배신 연결 배반 공개될 때.</summary>
        public void W116Treachery(Card card)
        {
            if (card == null || card.Def == null || GameEnded) return;
            switch (card.Def.Code)
            {
                case "63002":
                case "63003":
                case "63004":
                    // 쇄도는 공개 경로가 Def.Surge로 처리한다(Zone이 SetAside가 아니어야 한다).
                    W116GiveFacedownBoost(card, card.Name);
                    break;
                case "63035":   // 배후 공격 — 빌런 피해 4, 쇄도 획득
                    if (Villain != null)
                        DealDamage(Villain, 4, false, "배후 공격");
                    Say("배후 공격: 쇄도를 얻습니다.");
                    Surge(card.Name);
                    break;
                case "63036":   // 주의 돌리기 — 아이덴티티 피해 4 치료, 쇄도 획득
                {
                    var ids = Players.Where(q => q != null && !q.Defeated &&
                                                 q.Identity != null &&
                                                 q.Identity.Damage > 0)
                                     .Select(q => q.Identity).ToList();
                    Card target = ids.Count == 0 ? Identity
                        : ids.Count == 1 ? ids[0]
                        : PickCharacter("주의 돌리기 — 피해 4점을 치료할 아이덴티티", ids);
                    if (target != null) Heal(target, 4);
                    Say("주의 돌리기: 쇄도를 얻습니다.");
                    Surge(card.Name);
                    break;
                }
                case "63037":   // 파괴 공작 — 메인 음모 위협 3 제거, 쇄도 획득
                    if (MainScheme != null)
                        RemoveThreat(MainScheme, 3, "파괴 공작");
                    Say("파괴 공작: 쇄도를 얻습니다.");
                    Surge(card.Name);
                    break;
            }
            Ui.Refresh();
        }

        /// <summary>
        /// 적 활성화 부스트로 뒤집힌 닌자·아카·연결 배반 ★부스트.
        /// 엘렉트라가 기본 방어 중이면 닌자 혜택이 발동하고, 아니면 엘렉트라에게 뒷면 부스트로 간다.
        /// </summary>
        public void W116Boost(Card boost, bool attackDealtDamage)
        {
            if (boost == null || boost.Def == null || GameEnded) return;
            PlayerState elektra = W116ElektraPlayer();
            bool elektraDefending = elektra != null && elektra.Identity != null &&
                                    LastDefendingCharacter == elektra.Identity;
            switch (boost.Def.Code)
            {
                case "63002":
                case "63003":
                case "63004":
                    if (elektraDefending)
                    {
                        // 닌자 일격의 +3은 방어 수치 확정(OfferDefenseBoosts)에서 합산한다.
                        int gain = W116ResolveBoostAbility(elektra, elektra.Identity, boost, "방어");
                        if (gain > 0) _w116PendingDefenseBonus += gain;
                    }
                    else
                        W116GiveFacedownBoost(boost, boost.Name + " (부스트)");
                    break;
                case "63029":
                    W116DealFacedownEncounter(boost, "아카 (부스트)");
                    break;
                case "63035":
                {
                    Card enemy = BoostActivatingEnemy ?? Villain;
                    if (enemy != null && Enemies.Contains(enemy))
                    {
                        Say($"배후 공격 (부스트): 활성화 중인 {enemy.Name}에게 피해 2점을 줍니다.");
                        DealDamage(enemy, 2, false, "배후 공격 (부스트)");
                    }
                    break;
                }
                case "63036":
                {
                    Card enemy = PickEnemy("주의 돌리기 (부스트) — 기절시킬 적");
                    if (enemy != null) AddStatus(enemy, Status.Stunned, "기절");
                    break;
                }
                case "63037":
                {
                    Card enemy = PickEnemy("파괴 공작 (부스트) — 혼란 상태로 만들 적");
                    if (enemy != null) AddStatus(enemy, Status.Confused, "혼란");
                    break;
                }
            }
            Ui.Refresh();
        }

        /// <summary>핸드 카타나(63031): 인쇄 체력이 가장 높은 [[핸드]] 하수인, 없으면 빌런에게 장착.</summary>
        public bool W116Attach(Card attachment)
        {
            if (!W116Code(attachment, "63031")) return false;
            var handMinions = Minions.Where(m => HasTrait(m, "Hand")).ToList();
            Card host = null;
            if (handMinions.Count > 0)
            {
                int top = handMinions.Max(m => m.Def.Hp);
                var tied = handMinions.Where(m => m.Def.Hp == top).ToList();
                // 인쇄 체력이 가장 높은 하수인이 여럿이면 플레이어가 고른다.
                host = tied.Count == 1 ? tied[0]
                    : PickCharacter("핸드 카타나 — 장착할 [[핸드]] 하수인", tied, true) ?? tied[0];
            }
            host = host ?? Villain;
            if (host == null) return false;
            attachment.Host = host;
            attachment.Zone = Zone.Play;
            if (!host.Attachments.Contains(attachment))
                host.Attachments.Add(attachment);
            Say($"핸드 카타나: {host.Name}에게 장착합니다. (공격력 +2)");
            Ui.Refresh();
            return true;
        }
    }
}
