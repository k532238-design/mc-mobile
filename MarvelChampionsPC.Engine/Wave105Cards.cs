using System;
using System.Collections.Generic;
using System.Linq;

namespace MarvelChampionsPC.Engine
{
    /// <summary>
    /// Wave 10 구간 E — 원더맨 영웅 팩(코드 58) 카드별 효과.
    /// 공용 상태·훅은 Wave105.cs, 등록은 Cards/Handlers/Wave105Handlers.cs.
    /// </summary>
    public sealed partial class Game
    {
        // ══════════════════════════════════════════════ 이벤트

        public void W105ResolveEvent(Card card)
        {
            if (card == null || card.Def == null || GameEnded) return;
            switch (card.Def.Code)
            {
                case "58003": // 능동적 이타주의 — 위협 1 + 초과 [energy]마다 2 (최대 2개)
                {
                    int over = W105Overpay(card, 2, true, "능동적 이타주의");
                    int amount = 1 + over * 2;
                    Card scheme = PickSchemeForThreatRemoval(amount);
                    if (scheme != null)
                    {
                        Say("능동적 이타주의: 위협 " + amount + "개를 제거합니다.");
                        RemoveThreat(scheme, amount, "능동적 이타주의", ThreatRemovalSource.HeroThwart);
                    }
                    break;
                }
                case "58004": // 이온 블라스트 — 피해 3 + 초과 [energy]마다 2 (최대 3개)
                {
                    int over = W105Overpay(card, 3, true, "이온 블라스트");
                    int amount = 3 + over * 2;
                    Card target = PickEnemy("이온 블라스트 — 피해 " + amount);
                    if (target != null)
                    {
                        Ui.Animate(AnimKind.HeroStrike, target.Uid, amount.ToString());
                        Ui.Pause(220);
                        DealDamage(target, amount, false, "이온 블라스트", true);
                    }
                    break;
                }
                case "58005": // 별에 홀린 — 공격 수치만큼 피해, [energy] 초과 지불 시 기절
                {
                    int over = W105Overpay(card, 1, true, "별에 홀린");
                    int amount = HeroAtk;
                    Card target = PickEnemy("별에 홀린 — 피해 " + amount);
                    if (target != null)
                    {
                        Ui.Animate(AnimKind.HeroStrike, target.Uid, amount.ToString());
                        Ui.Pause(220);
                        DealDamage(target, amount, false, "별에 홀린", true);
                        if (!GameEnded && over > 0 && Enemies.Contains(target))
                        {
                            Say("별에 홀린: [energy] 자원으로 초과 지불해 " + target.Name +
                                "을(를) 기절 상태로 만듭니다.");
                            AddStatus(target, Status.Stunned, "기절");
                        }
                    }
                    break;
                }
                case "58016": // 전장의 자비 — 적 피해 2 치료 → 혼란
                {
                    var enemies = Enemies.Where(e => e != null && e.Def != null).ToList();
                    if (enemies.Count == 0) { Say("전장의 자비: 대상 적이 없습니다."); break; }
                    Card target = enemies.Count == 1 ? enemies[0]
                        : PickCharacter("전장의 자비 — 피해 2점을 치료하고 혼란시킬 적", enemies);
                    if (target == null) break;
                    int healed = Math.Min(2, target.Damage);
                    target.Damage -= healed;
                    Say("전장의 자비: " + target.Name + "의 피해 " + healed +
                        "점을 치료하고 혼란 상태로 만듭니다.");
                    AddStatus(target, Status.Confused, "혼란");
                    break;
                }
                case "58017": // 폭탄 투하 — 재판(42029) 기존 구현 재사용
                    W73BombsAway();
                    break;
                case "58018": // 모든 곳에서 동시에 — X 비용, 음모 X개에서 위협 2 (초과 지불 시 3)
                {
                    var schemes = new List<Card>();
                    if (MainScheme != null) schemes.Add(MainScheme);
                    schemes.AddRange(SideSchemes.Where(s => s != null && s.Def != null));
                    if (schemes.Count == 0) { Say("모든 곳에서 동시에: 선택할 음모가 없습니다."); break; }
                    var prompt = new ChoicePrompt
                    {
                        Title = "모든 곳에서 동시에 — X",
                        Message = "선택할 음모 수 X를 고르세요. 비용은 X입니다. (초과 지불하면 음모마다 위협 3개 제거)",
                        PreviewCode = "58018",
                        Cancelable = false
                    };
                    for (int n = 0; n <= schemes.Count; n++) prompt.Add("X = " + n, n);
                    int pick = Choose(prompt);
                    int x = pick >= 0 && pick < prompt.Options.Count ? (int)prompt.Options[pick].Tag : 0;
                    var chosen = new List<Card>();
                    var pool = schemes.ToList();
                    while (chosen.Count < x && pool.Count > 0)
                    {
                        Card sel = pool.Count == 1 ? pool[0]
                            : PickCharacter("모든 곳에서 동시에 — 음모 선택 (" + chosen.Count + "/" + x + ")", pool);
                        if (sel == null) break;
                        chosen.Add(sel);
                        pool.Remove(sel);
                    }
                    if (chosen.Count == 0) break;
                    if (chosen.Count > 0)
                    {
                        var req = new PaymentRequest
                        {
                            Title = "모든 곳에서 동시에",
                            CardKo = card.Def.Ko,
                            Message = "X 비용 " + chosen.Count + "을(를) 지불하세요.",
                            Card = card.Def,
                            PlayingCard = card,
                            Cost = chosen.Count
                        };
                        req.Options.AddRange(BuildPaymentOptions(card));
                        PaymentResult pay = Ui.Pay(req);
                        if (pay == null || pay.Cancelled || !PaymentMeets(req, pay))
                        {
                            Say("모든 곳에서 동시에: X 비용을 내지 않아 효과가 해결되지 않습니다.");
                            break;
                        }
                        ApplyPayment(pay, chosen.Count);
                    }
                    int over = W105Overpay(card, 1, false, "모든 곳에서 동시에");
                    int amount = over > 0 ? 3 : 2;
                    foreach (Card scheme in chosen)
                    {
                        if (GameEnded) break;
                        Say("모든 곳에서 동시에: " + scheme.Name + "에서 위협 " + amount + "개를 제거합니다.");
                        RemoveThreat(scheme, amount, "모든 곳에서 동시에", ThreatRemovalSource.HeroThwart);
                    }
                    break;
                }
                case "58019": // 뭉치면 강하다 — 히어로 난입 전용(W105ReduceDamage)
                case "58020": // 합동 공격 — 히어로 난입 전용(W105OfferUnifiedStrike)
                case "58033": // 무력화 방어 — 히어로 난입 전용(W105OfferDisarmingDefense)
                    Say(card.Name + "은(는) 히어로 난입이라 해당 시점에만 사용할 수 있습니다.");
                    Ui.Sound(SoundKind.Deny);
                    break;
            }
            Ui.Refresh();
        }

        /// <summary>플레이 제한 — 형태·특성·장착 대상·난입 전용·평화주의.</summary>
        public string W105PlayBlock(Card card)
        {
            if (card == null || card.Def == null) return null;
            switch (card.Def.Code)
            {
                case "58002":
                    return "이온 신체 구조는 셋업으로 플레이 영역에 놓이는 영속 카드입니다.";
                case "58003":
                case "58004":
                case "58005":
                case "58016":
                case "58017":
                case "58018":
                    if (Form != Form.Hero)
                        return card.Name + "은(는) 히어로 행동이라 히어로 형태에서만 플레이할 수 있습니다.";
                    if ((card.Def.Code == "58004" || card.Def.Code == "58005") && W105CannotAttack())
                        return "평화주의: 원더맨은 공격할 수 없습니다.";
                    if (card.Def.Code == "58018" && !Aerial &&
                        !(Identity != null && HasTrait(Identity, "Aerial")))
                        return "모든 곳에서 동시에: 아이덴티티가 [[비행]] 특성을 가질 때만 플레이할 수 있습니다.";
                    return null;
                case "58019":
                case "58020":
                case "58033":
                    return card.Name + "은(는) 히어로 난입이라 해당 시점에만 사용할 수 있습니다.";
                case "58030":
                    if (!Minions.Any(m => m != null && !HasTrait(m, "Elite") &&
                                          !m.Attachments.Any(a => W105Code(a, "58030"))))
                        return "십자포화: 장착할 [[엘리트]]가 아닌 하수인이 없습니다.";
                    return null;
                case "58031":
                    return "카메오는 셋업 카드라 손에서 플레이할 수 없습니다.";
                case "58032":
                    if (W105EncounterCardsInPlay().Count == 0)
                        return "합동 작전: 장착할 플레이 영역의 조우 카드가 없습니다.";
                    return null;
                case "58034":
                    if (HeroDef == null || !TraitsContain(HeroDef.Traits, "Avenger"))
                        return "어벤져스 본부: 아이덴티티가 [[어벤져]] 특성을 가질 때만 플레이할 수 있습니다.";
                    return null;
                default:
                    return null;
            }
        }

        /// <summary>합동 작전(58032) 장착 후보 — 플레이 영역의 조우 카드(합동 작전이 없는 것).</summary>
        public List<Card> W105EncounterCardsInPlay()
        {
            var list = new List<Card>();
            if (Villain != null) list.Add(Villain);
            list.AddRange(Minions.Where(m => m != null && m.Def != null));
            if (MainScheme != null) list.Add(MainScheme);
            list.AddRange(SideSchemes.Where(s => s != null && s.Def != null));
            return list.Where(c => !c.Attachments.Any(a => W105Code(a, "58032"))).ToList();
        }

        /// <summary>
        /// 합동 작전(58032) — 장착된 조우 카드의 비용을 지불할 때 어느 플레이어든 도울 수 있다.
        /// 중앙 병합: AddHelpPaymentOptions의 대납 허용 판정에 이 함수를 연결한다.
        /// </summary>
        public bool W105CoordinatedHelpAllows(Card host) =>
            host != null && host.Attachments.Any(a => W105Code(a, "58032") && !IsTextBlanked(a));

        // ══════════════════════════════════════════════ 서포트·업그레이드·의무 활성화

        public void W105Activate(Card card)
        {
            if (card == null || card.Def == null || GameEnded) return;
            PlayerState controller = ControllerOf(card) ?? card.Owner ?? Active;
            using (As(controller))
            {
                switch (card.Def.Code)
                {
                    case "58007": // 원더 팬클럽 — 일상 행동: 소진 → 끼우기 또는 드로우
                    {
                        if (Form != Form.AlterEgo) { Say("원더 팬클럽: 일상 형태에서만 사용할 수 있습니다."); Ui.Sound(SoundKind.Deny); return; }
                        if (card.Exhausted) { Say("원더 팬클럽은 이미 소진되었습니다."); Ui.Sound(SoundKind.Deny); return; }
                        var cands = Discard.Where(c => c.Def != null &&
                            c.Def.Kind == CardType.Event && W105HasPrintedEnergy(c.Def)).ToList();
                        bool canTuck = W105Ionic(controller) != null &&
                                       W105TuckedCount(controller) < 3 && cands.Count > 0;
                        var prompt = new ChoicePrompt
                        {
                            Title = "원더 팬클럽",
                            Message = "원더 팬클럽을 소진해 다음 중 하나를 선택하세요.",
                            PreviewCode = "58007",
                            CancelLabel = "넘어간다"
                        };
                        if (canTuck) prompt.Add("버린 더미의 [energy] 이벤트를 이온 신체 구조 아래에 끼운다", "tuck");
                        prompt.Add("카드 1장을 뽑는다", "draw");
                        int pick = Choose(prompt);
                        if (pick < 0 || pick >= prompt.Options.Count) return;
                        card.Exhausted = true;
                        if ((string)prompt.Options[pick].Tag == "tuck")
                        {
                            Card sel = cands.Count == 1 ? cands[0]
                                : PickCharacter("원더 팬클럽 — 끼울 이벤트", cands);
                            if (sel != null)
                            {
                                Discard.Remove(sel);
                                W105Tuck(controller, sel, "원더 팬클럽");
                            }
                        }
                        else
                        {
                            Say("원더 팬클럽: 카드 1장을 뽑습니다.");
                            DrawToHand(1);
                        }
                        break;
                    }
                    case "58025": // 평화주의 — 일상 행동: 사이먼 소진 또는 끼워진 카드 3장 버리기 → 버리기
                    {
                        if (Form != Form.AlterEgo) { Say("평화주의: 일상 형태에서만 버릴 수 있습니다."); Ui.Sound(SoundKind.Deny); return; }
                        bool canExhaust = Identity != null && !Identity.Exhausted;
                        bool canTucked = W105TuckedCount(controller) >= 3;
                        if (!canExhaust && !canTucked)
                        {
                            Say("평화주의: 사이먼 윌리엄스를 소진할 수도, 끼워진 카드 3장을 버릴 수도 없습니다.");
                            Ui.Sound(SoundKind.Deny);
                            return;
                        }
                        var prompt = new ChoicePrompt
                        {
                            Title = "평화주의",
                            Message = "평화주의를 버리는 비용을 고르세요.",
                            PreviewCode = "58025",
                            CancelLabel = "넘어간다"
                        };
                        if (canExhaust) prompt.Add("사이먼 윌리엄스를 소진한다", "exhaust");
                        if (canTucked) prompt.Add("이온 신체 구조 아래에 끼워진 카드 3장을 버린다", "tucked");
                        int pick = Choose(prompt);
                        if (pick < 0 || pick >= prompt.Options.Count) return;
                        if ((string)prompt.Options[pick].Tag == "exhaust")
                        {
                            Identity.Exhausted = true;
                            Say("평화주의: 사이먼 윌리엄스를 소진해 평화주의를 버립니다.");
                        }
                        else
                        {
                            for (int i = 0; i < 3; i++)
                                if (!W105DiscardTucked(controller, "평화주의")) break;
                            Say("평화주의: 끼워진 카드 3장을 버려 평화주의를 버립니다.");
                        }
                        controller.Play.Remove(card);
                        ResetCard(card);
                        card.Zone = Zone.EncounterDiscard;
                        EncounterDiscard.Add(card);
                        break;
                    }
                    case "58034": // 어벤져스 본부 — 행동: 소진 → 동료 끼우기 또는 끼워진 동료 플레이
                    {
                        if (card.Exhausted) { Say("어벤져스 본부는 이미 소진되었습니다."); Ui.Sound(SoundKind.Deny); return; }
                        var tuckedAllies = card.Attachments
                            .Where(c => c != null && c.Def != null && c.Def.Kind == CardType.Ally).ToList();
                        if (tuckedAllies.Count > 0)
                        {
                            Card ally = tuckedAllies[0];
                            if (!W105Ask("어벤져스 본부",
                                    "어벤져스 본부를 소진해 끼워진 " + ally.Name +
                                    "을(를) 손에 있는 것처럼 플레이할까요? (비용 지불)",
                                    "58034", "플레이한다"))
                                return;
                            int cost = ComputeCost(ally.Def);
                            if (cost > 0)
                            {
                                if (!CanAfford(cost, ally))
                                {
                                    Say("어벤져스 본부: " + ally.Name + " 비용 " + cost +
                                        "을(를) 지불할 자원이 부족합니다.");
                                    Ui.Sound(SoundKind.Deny);
                                    return;
                                }
                                var req = new PaymentRequest
                                {
                                    Title = "어벤져스 본부",
                                    CardKo = ally.Def.Ko,
                                    Message = ally.Name + " 비용 " + cost + "을(를) 지불하세요.",
                                    Card = ally.Def,
                                    PlayingCard = ally,
                                    Cost = cost
                                };
                                req.Options.AddRange(BuildPaymentOptions(ally));
                                PaymentResult pay = Ui.Pay(req);
                                if (pay == null || pay.Cancelled) return;
                                ApplyPayment(pay, cost);
                            }
                            card.Exhausted = true;
                            card.Attachments.Remove(ally);
                            ally.Host = null;
                            ResetCard(ally);
                            Say("어벤져스 본부: 끼워진 " + ally.Name + "을(를) 플레이합니다.");
                            W71PutCardIntoPlay(ally, "어벤져스 본부");
                        }
                        else
                        {
                            var allies = Hand.Where(c => c.Def != null &&
                                                         c.Def.Kind == CardType.Ally).ToList();
                            if (allies.Count == 0)
                            {
                                Say("어벤져스 본부: 손에 끼울 동료가 없습니다.");
                                Ui.Sound(SoundKind.Deny);
                                return;
                            }
                            Card sel = allies.Count == 1 ? allies[0]
                                : PickCharacter("어벤져스 본부 — 끼울 동료", allies);
                            if (sel == null) return;
                            card.Exhausted = true;
                            Hand.Remove(sel);
                            ResetCard(sel);
                            sel.Zone = Zone.Play;
                            sel.Host = card;
                            sel.Owner = controller;
                            card.Attachments.Add(sel);
                            Say("어벤져스 본부: " + sel.Name + "을(를) 어벤져스 본부 아래에 끼웁니다.");
                        }
                        break;
                    }
                    default:
                        Say(card.Name + ": 지금 클릭으로 발동하는 능력이 없습니다. (지속·반응·난입·자원으로 해결됩니다)");
                        break;
                }
            }
            Ui.Refresh();
        }

        // ══════════════════════════════════════════════ 동료 등장

        public void W105AllyEnter(Card ally)
        {
            if (ally == null || ally.Def == null || GameEnded || IsTextBlanked(ally)) return;
            PlayerState controller = ControllerOf(ally) ?? ally.Owner ?? Active;
            using (As(controller))
            {
                switch (ally.Def.Code)
                {
                    case "58012": // 파이어버드 — 초과 지불했다면 부활 카운터 1개
                    {
                        if (!AllyEnteringByPlay) break;
                        int over = W105Overpay(ally, 1, false, "파이어버드");
                        if (over > 0)
                        {
                            ally.Counters += 1;
                            Say("파이어버드: 초과 지불해 부활 카운터 1개를 놓습니다.");
                        }
                        break;
                    }
                    case "58013": // 호크아이 — 화살 카운터 4개(데이터 defaultCounters)
                        if (ally.Counters <= 0) ally.Counters = 4;
                        Say("호크아이: 화살 카운터 " + ally.Counters + "개를 놓고 들어옵니다.");
                        break;
                    case "58014": // 스칼렛 위치 — 플레이한 뒤 조우 덱 맨 위 버리기, 배반이면 공개될 때 해결
                    {
                        if (!AllyEnteringByPlay) break;
                        Card top = TopEncounter();
                        if (top == null) { Say("스칼렛 위치: 조우 덱이 비어 있습니다."); break; }
                        Say("스칼렛 위치: 조우 덱 맨 위 카드 " + top.Name + "을(를) 버립니다. (강제 반응)");
                        if (top.Def != null && top.Def.Kind == CardType.Treachery)
                        {
                            Say("스칼렛 위치: 배반 카드라 \"공개될 때\" 능력을 해결합니다.");
                            ResolveTreachery(top);
                        }
                        else
                        {
                            ToEncounterDiscard(top);
                        }
                        break;
                    }
                    case "58015": // 센트리 — 조우 덱에서 부가 음모 찾아 공개, 없으면 메인 음모 위협 6
                    {
                        Say("센트리: 조우 덱에서 부가 음모를 찾아 공개합니다. (강제 반응)");
                        if (!Wave4BRevealSideSchemeFromDeck("센트리"))
                        {
                            Say("센트리: 공개된 부가 음모가 없어 메인 음모에 위협 6개를 놓습니다.");
                            if (MainScheme != null) PlaceThreat(MainScheme, 6, "센트리");
                        }
                        break;
                    }
                }
            }
            Ui.Refresh();
        }

        // ══════════════════════════════════════════════ 장착 (십자포화 · 합동 작전)

        public bool W105Attach(Card card)
        {
            if (card == null || card.Def == null) return false;
            if (W105Code(card, "58030"))
            {
                var cands = Minions.Where(m => m != null && !HasTrait(m, "Elite") &&
                    !m.Attachments.Any(a => W105Code(a, "58030"))).ToList();
                if (cands.Count == 0) return false;
                Card host = cands.Count == 1 ? cands[0]
                    : PickCharacter("십자포화 — 장착할 하수인", cands);
                if (host == null) return false;
                card.Zone = Zone.Play;
                card.Host = host;
                card.Owner = Active;
                host.Attachments.Add(card);
                Say("십자포화: " + host.Name + "에게 장착합니다.");
                Ui.Refresh();
                return true;
            }
            if (W105Code(card, "58032"))
            {
                var cands = W105EncounterCardsInPlay();
                if (cands.Count == 0) return false;
                Card host = cands.Count == 1 ? cands[0]
                    : PickCharacter("합동 작전 — 장착할 조우 카드", cands);
                if (host == null) return false;
                card.Zone = Zone.Play;
                card.Host = host;
                card.Owner = Active;
                host.Attachments.Add(card);
                Say("합동 작전: " + host.Name + "에 장착합니다. 이 카드의 비용은 어느 플레이어든 도울 수 있습니다.");
                Ui.Refresh();
                return true;
            }
            return false;
        }

        // ══════════════════════════════════════════════ 자원 (제트 벨트)

        /// <summary>
        /// 제트 벨트(58008) 히어로 자원 — 소진해 이벤트용 [energy] 1개,
        /// 또는 소진+끼워진 카드 버리기로 [energy] 1개. 한 번에 한 선택지만 제시한다.
        /// </summary>
        public bool W105AddResourceOption(Card card, Card playing, List<ResourceOption> opts)
        {
            if (!W105Code(card, "58008") || card.Exhausted || IsTextBlanked(card)) return false;
            if (Form != Form.Hero) return false;
            PlayerState controller = ControllerOf(card) ?? card.Owner ?? Active;
            if (controller != Active) return false;
            if (playing != null && playing.Def != null && playing.Def.Kind == CardType.Event)
            {
                opts.Add(new ResourceOption
                {
                    Id = "w105jetbelt:" + card.Uid,
                    Label = "제트 벨트 (소진 → 에너지 1, 이벤트 전용)",
                    Type = "energy",
                    Value = 1,
                    Card = card,
                    Source = "w105jetbelt"
                });
                return true;
            }
            if (W105TuckedCount(controller) > 0)
            {
                opts.Add(new ResourceOption
                {
                    Id = "w105jetbelt-tucked:" + card.Uid,
                    Label = "제트 벨트 (소진+끼워진 카드 버리기 → 에너지 1)",
                    Type = "energy",
                    Value = 1,
                    Card = card,
                    Source = "w105jetbelt-tucked"
                });
                return true;
            }
            return false;
        }

        // ══════════════════════════════════════════════ 배반 · 부스트 (네메시스)

        public void W105Treachery(Card card)
        {
            if (card == null || card.Def == null || GameEnded) return;
            switch (card.Def.Code)
            {
                case "58028": // 낫 일격 — 그림 리퍼 활성화, 없으면 간접 피해 2
                    if (W105GrimReaper() != null)
                    {
                        Say("낫 일격: 그림 리퍼가 당신을 상대로 활성화합니다.");
                        W105GrimReaperActivates(Active);
                    }
                    else
                    {
                        Say("낫 일격: 그림 리퍼가 플레이 영역에 없어 간접 피해 2점을 받습니다.");
                        AssignDamage(2, "낫 일격");
                    }
                    break;
                case "58029": // 죽음은 죽지 않는다 — 활성화, 없으면 찾아 공개(신속 공격)
                    if (W105GrimReaper() != null)
                    {
                        Say("죽음은 죽지 않는다: 그림 리퍼가 당신을 상대로 활성화합니다.");
                        W105GrimReaperActivates(Active);
                    }
                    else
                    {
                        W105FindAndRevealGrimReaper(Active);
                    }
                    break;
            }
            Ui.Refresh();
        }

        /// <summary>죽음은 죽지 않는다 ★부스트 — 그림 리퍼가 있으면 이번 활성화 뒤 활성화(근사: 즉시).</summary>
        public void W105Boost(Card boost)
        {
            if (!W105Code(boost, "58029") || GameEnded) return;
            if (W105GrimReaper() == null)
            {
                Say("죽음은 죽지 않는다: 그림 리퍼가 플레이 영역에 없어 부스트 효과가 없습니다.");
                return;
            }
            Say("죽음은 죽지 않는다: 그림 리퍼가 당신을 상대로 활성화합니다. (부스트)");
            W105GrimReaperActivates(Active);
            Ui.Refresh();
        }
    }
}
