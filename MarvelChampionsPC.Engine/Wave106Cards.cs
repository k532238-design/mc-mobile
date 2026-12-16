using System;
using System.Collections.Generic;
using System.Linq;

namespace MarvelChampionsPC.Engine
{
    /// <summary>
    /// Wave 10 구간 F — 헤라클레스 영웅 팩(코드 59) 카드별 효과.
    /// 공용 상태·수치·반응 훅은 Wave106.cs, 등록은 Cards/Handlers/Wave106Handlers.cs.
    /// </summary>
    public sealed partial class Game
    {
        // ══════════════════════════════════════════════ 이벤트

        public void W106ResolveEvent(Card card)
        {
            if (card == null || card.Def == null || GameEnded) return;
            PlayerState p = Active;
            switch (card.Def.Code)
            {
                case "59009":   // 전투의 선물 — 적에게 피해 5
                {
                    Card target = PickEnemy("전투의 선물 — 피해 5점을 줄 적");
                    if (target != null)
                        StrikeAndRetaliate(p.Identity, target, 5, "전투의 선물", false);
                    break;
                }
                case "59010":   // 제우스의 아들 — 준비 + 선물 수 누적 보너스
                {
                    if (p.Identity != null) TryReady(p.Identity, "제우스의 아들", p);
                    int gifts = W106GiftCount(p);
                    if (gifts >= 1)
                    {
                        var ups = p.Play.Where(c => c.Def != null &&
                            c.Def.Kind == CardType.Upgrade &&
                            c.Def.Set == "hercules" && c.Exhausted).ToList();
                        Card pick = ups.Count == 0 ? null
                            : W106PickCard("제우스의 아들 — 준비시킬 아이덴티티 고유 업그레이드",
                                           ups, "59010", optional: true);
                        if (pick != null) TryReady(pick, "제우스의 아들", p);
                    }
                    if (gifts >= 2 && p.Identity != null)
                        AddStatus(p.Identity, Status.Tough, "강인함");
                    if (gifts >= 3) DrawToHand(1);
                    Say($"제우스의 아들: 헤라클레스를 준비시킵니다. (선물 {gifts}장)");
                    break;
                }
                case "59011":   // 아테나의 지혜 — 음모 위협 4 제거(저지)
                {
                    var schemes = new List<Card>();
                    if (MainScheme != null) schemes.Add(MainScheme);
                    schemes.AddRange(SideSchemes);
                    if (schemes.Count == 0) break;
                    Card scheme = schemes.Count == 1 ? schemes[0]
                        : PickSchemeList("아테나의 지혜 — 위협 4를 제거할 음모", schemes);
                    if (scheme != null)
                        RemoveThreat(scheme, 4, "아테나의 지혜",
                                     ThreatRemovalSource.HeroThwart);
                    break;
                }
                case "59026":   // 오래된 라이벌 — 버린 더미 탐색 + 헤라클레스·토르 준비
                {
                    var ups = p.Discard.Where(c => c.Def != null &&
                        c.Def.Kind == CardType.Upgrade &&
                        c.Def.Set == "hercules").ToList();
                    Card pick = ups.Count == 0 ? null
                        : W106PickCard("오래된 라이벌 — 손에 넣을 아이덴티티 고유 업그레이드",
                                       ups, "59026", optional: true);
                    if (pick != null)
                    {
                        p.Discard.Remove(pick);
                        pick.Zone = Zone.Hand;
                        p.Hand.Add(pick);
                        Say($"오래된 라이벌: {pick.Name}을(를) 손에 넣습니다.");
                    }
                    foreach (PlayerState pp in Players)
                    {
                        if (W106IsHercules(pp) && pp.Identity != null)
                            TryReady(pp.Identity, "오래된 라이벌", p);
                        if (pp.HeroDef != null && pp.HeroDef.En == "Thor" &&
                            pp.Identity != null)
                            TryReady(pp.Identity, "오래된 라이벌", p);
                    }
                    foreach (Card ally in AllPlay.Where(c => c.Def != null &&
                                 c.Def.Kind == CardType.Ally &&
                                 c.Def.En == "Thor").ToList())
                        TryReady(ally, "오래된 라이벌", p);
                    Say("오래된 라이벌: 헤라클레스와 토르를 준비시킵니다.");
                    break;
                }
                case "59027":   // 무한한 체력 — 히어로 준비
                    if (p.Identity != null) TryReady(p.Identity, "무한한 체력", p);
                    Say("무한한 체력: 히어로를 준비시킵니다.");
                    break;
            }
            Ui.Refresh();
        }

        // ══════════════════════════════════════════════ 활성화(클릭)

        public void W106Activate(Card card)
        {
            if (card == null || card.Def == null || GameEnded) return;
            PlayerState p = ControllerOf(card) ?? card.Owner ?? Active;
            using (As(p))
            {
                switch (card.Def.Code)
                {
                    case "59008":   // 아마데우스 조 — 소진 → 카드 1장 드로우
                        if (card.Exhausted)
                        {
                            Say("아마데우스 조가 이미 소진되었습니다.");
                            break;
                        }
                        card.Exhausted = true;
                        Say("아마데우스 조: 소진해 카드 1장을 뽑습니다.");
                        DrawToHand(1);
                        break;
                    case "59012":
                        Say("올림푸스: 비용을 지불할 때 소진해 조종 중인 [[선물]] 카드마다 [wild] 자원을 생성합니다.");
                        break;
                    case "59013":
                        Say("헤라클레스의 건틀릿: 헤라클레스가 공격을 방어할 때 소진해 선물마다 보복 1을 얻습니다.");
                        break;
                    case "59014":
                        Say("황금 메이스: 헤라클레스가 기본 공격을 할 때 소진해 선물마다 공격력 +1과 압살을 얻습니다.");
                        break;
                    case "59015":
                        Say("헤라클레스의 투구: 빌런이 공격할 때 소진해 그 공격 피해를 1 감소시킵니다.");
                        break;
                    case "59016":
                        Say("올림푸스의 사자: 임시 — 라운드가 끝날 때 버려지며, 그동안 저지/공격/방어 +1을 줍니다.");
                        break;
                    case "59017":
                        Say("힘의 왕자: 헤라클레스가 공격해 적을 격파한 뒤 소진해 초과 피해만큼 치료합니다.");
                        break;
                    case "59023":   // 신병 모집 — 버리고 플레이어 선택, 다음 동료 비용 0
                    {
                        if (p.Form != Form.AlterEgo)
                        {
                            Say("신병 모집은 일상 형태 전용입니다.");
                            break;
                        }
                        DiscardFromPlay(card, "신병 모집");
                        PlayerState target = W91PickPlayer("신병 모집 — 동료 비용을 0으로 만들 플레이어");
                        W106SetRecruitDiscount(target);
                        Say($"신병 모집: {target.Label}이(가) 이번 단계에 플레이하는 다음 동료의 비용이 0이 됩니다.");
                        break;
                    }
                    case "59024":
                        Say("\"내 복수를 해줘!\": 장착된 동료가 격파될 때 카드 2장을 뽑습니다.");
                        break;
                    case "59032":   // 어벤져스 본부 — 동료 끼우기/플레이
                        W106AvengersHQ(card, p);
                        break;
                    case "59033":   // 헬리캐리어 — 소진 → 플레이어 선택, 다음 카드 비용 -1
                    {
                        if (card.Exhausted)
                        {
                            Say("헬리캐리어가 이미 소진되었습니다.");
                            break;
                        }
                        card.Exhausted = true;
                        PlayerState target = W91PickPlayer("헬리캐리어 — 비용을 감소시킬 플레이어");
                        target.HelicarrierBonus++;
                        Say($"헬리캐리어: {target.Label}이(가) 이번 단계에 플레이하는 다음 카드의 비용이 1 감소합니다.");
                        break;
                    }
                    case "59034":
                        Say("퀀캐리어: 비용을 지불할 때 소진해 [wild] 자원 1개를 생성합니다.");
                        break;
                    case "59035":   // 아테나에게 호소 — 일상 행동으로 게임에서 제거
                        W106AppealToAthena(card, p);
                        break;
                    default:
                        Say($"{card.Name}은(는) 직접 사용하는 능력이 없습니다.");
                        break;
                }
            }
            Ui.Refresh();
        }

        private void W106AvengersHQ(Card hq, PlayerState p)
        {
            if (hq.Exhausted)
            {
                Say("어벤져스 본부가 이미 소진되었습니다.");
                return;
            }
            Card tucked = hq.Attachments.FirstOrDefault(c => c.Def != null &&
                c.Def.Kind == CardType.Ally);
            if (tucked == null)
            {
                var allies = p.Hand.Where(c => c.Def != null &&
                    c.Def.Kind == CardType.Ally).ToList();
                if (allies.Count == 0)
                {
                    Say("어벤져스 본부: 손패에 끼워 넣을 동료가 없습니다.");
                    return;
                }
                Card pick = W106PickCard("어벤져스 본부 — 끼워 넣을 동료", allies,
                                         "59032", optional: true);
                if (pick == null) return;
                hq.Exhausted = true;
                p.Hand.Remove(pick);
                pick.Host = hq;
                pick.Zone = Zone.SetAside;
                hq.Attachments.Add(pick);
                Say($"어벤져스 본부: {pick.Name}을(를) 끼워 넣습니다.");
                return;
            }

            // 근사: 끼워진 동료를 손에 있는 것처럼 플레이 — 결제 창 + 진입 처리로 재현한다.
            int cost = ComputeCost(tucked.Def);
            if (cost > 0)
            {
                var req = new PaymentRequest
                {
                    Title = "어벤져스 본부",
                    Message = $"{tucked.Name}을(를) 플레이하는 비용을 지불하세요.",
                    CardKo = tucked.Name,
                    Card = tucked.Def,
                    Cost = cost,
                    CancelLabel = "취소"
                };
                req.Options.AddRange(BuildPaymentOptions(tucked));
                PaymentResult pay = Ui.Pay(req);
                if (pay == null || pay.Cancelled || !PaymentMeets(req, pay))
                {
                    Say("어벤져스 본부: 비용을 지불하지 않아 동료를 플레이하지 않습니다.");
                    return;
                }
                ApplyPayment(pay, cost);
            }
            hq.Exhausted = true;
            hq.Attachments.Remove(tucked);
            tucked.Host = null;
            tucked.Zone = Zone.Hand;
            Say($"어벤져스 본부: 끼워 넣은 {tucked.Name}을(를) 플레이합니다.");
            W71PutCardIntoPlay(tucked, "어벤져스 본부");
        }

        private void W106AppealToAthena(Card obligation, PlayerState p)
        {
            if (p.Form != Form.AlterEgo)
            {
                Say("아테나에게 호소: 일상 행동이라 일상 형태에서만 사용할 수 있습니다.");
                return;
            }
            var prompt = new ChoicePrompt
            {
                Title = "아테나에게 호소",
                Message = "의무 카드를 게임에서 제거하는 방법을 정하세요.",
                PreviewCode = "59035",
                CancelLabel = "넘어간다"
            };
            bool canExhaust = p.Identity != null && !p.Identity.Exhausted;
            prompt.Add("헤라클레스 소진", "exhaust", null, canExhaust);
            prompt.Add("[mental] [mental] 소비", "pay");
            int i = Choose(prompt);
            if (i < 0 || i >= prompt.Options.Count) return;
            string mode = prompt.Options[i].Tag as string;
            if (mode == "exhaust")
            {
                if (!canExhaust) return;
                p.Identity.Exhausted = true;
            }
            else if (!W93SpendMix("mm", "아테나에게 호소", "59035"))
            {
                return;
            }
            p.Play.Remove(obligation);
            obligation.Zone = Zone.Removed;
            Say("아테나에게 호소: 의무 카드를 게임에서 제거합니다.");
        }

        // ══════════════════════════════════════════════ 조우 카드

        /// <summary>전쟁의 신(59040): 각 하수인이 교전 플레이어를 공격, 없으면 하수인 공개.</summary>
        public void W106Treachery(Card card)
        {
            if (!W106Code(card, "59040") || GameEnded) return;
            bool anyActivated = false;
            foreach (Card minion in Minions.ToList())
            {
                if (GameEnded) break;
                if (!Minions.Contains(minion)) continue;
                PlayerState engaged = minion.EngagedWith ?? Active;
                if (engaged == null || engaged.Defeated) continue;
                bool canActivate = !minion.Exhausted && !minion.Stunned;
                using (As(engaged))
                    MinionAttack(minion, false, true, 0, true);
                if (canActivate) anyActivated = true;
            }
            if (anyActivated || GameEnded) return;

            int guard = 0;
            while (guard++ < 200 && !GameEnded)
            {
                if (EncounterDeck.Count == 0)
                {
                    if (EncounterDiscard.Count == 0) break;
                    foreach (Card c in EncounterDiscard)
                    {
                        c.Zone = Zone.EncounterDeck;
                        EncounterDeck.Add(c);
                    }
                    EncounterDiscard.Clear();
                    Shuffle(EncounterDeck);
                }
                Card top = EncounterDeck[0];
                EncounterDeck.RemoveAt(0);
                if (top.Def != null && top.Def.Kind == CardType.Minion)
                {
                    Say($"전쟁의 신: 활성화한 하수인이 없어 {top.Name}을(를) 공개합니다.");
                    PutMinion(top, true);
                    break;
                }
                ToEncounterDiscard(top);
            }
            Ui.Refresh();
        }

        /// <summary>헤카테(59042) 공개될 때: 만인 대 만인을 찾아 공개한다.</summary>
        public void W106MinionEnter(Card minion, bool isRevealed)
        {
            if (!isRevealed) return;
            if (W106Code(minion, "59042"))
                W106FindAllVersusAll("헤카테");
        }

        /// <summary>헤카테(59042) 격파될 때: 만인 대 만인을 찾아 공개한다.</summary>
        public void W106MinionDefeat(Card minion)
        {
            if (W106Code(minion, "59042"))
                W106FindAllVersusAll("헤카테");
        }

        /// <summary>올림푸스의 불화(59038) 공개될 때: [[올림푸스]] 카드마다 위협 1 추가.</summary>
        public void W106SideSchemeEnter(Card scheme, bool isRevealed)
        {
            if (!isRevealed || !W106Code(scheme, "59038") || GameEnded) return;
            int n = AllPlay.Count(c => c != null && HasTrait(c, "Olympus"));
            if (Villain != null && HasTrait(Villain, "Olympus")) n++;
            n += Minions.Count(m => HasTrait(m, "Olympus"));
            n += SideSchemes.Count(s => s != scheme && HasTrait(s, "Olympus"));
            if (n > 0)
            {
                Say($"올림푸스의 불화: [[올림푸스]] 카드 {n}장만큼 위협 {n}을 추가합니다.");
                PlaceThreat(scheme, n, "올림푸스의 불화");
            }
        }

        /// <summary>만인 대 만인(59041)은 따로 빼 두고, 떠도는 폭도들(59045)은 만인 대 만인을 공개한다.</summary>
        public void W106SideSchemeDefeat(Card scheme)
        {
            if (scheme == null || scheme.Def == null) return;
            if (W106Code(scheme, "59041"))
            {
                SideSchemes.Remove(scheme);
                ResetCard(scheme);
                scheme.Zone = Zone.SetAside;
                if (!SetAside.Contains(scheme)) SetAside.Add(scheme);
                Say("만인 대 만인: 격파되어 따로 빼 둡니다.");
                Ui.Refresh();
            }
            else if (W106Code(scheme, "59045"))
            {
                W106FindAllVersusAll("떠도는 폭도들");
            }
        }

        /// <summary>아레스의 도끼(59039): 아레스에게, 없으면 빌런에게 장착한다.</summary>
        public bool W106Attach(Card attachment)
        {
            if (!W106Code(attachment, "59039")) return false;
            Card host = Minions.FirstOrDefault(m => W106Code(m, "59036")) ?? Villain;
            if (host == null) return false;
            attachment.Host = host;
            attachment.Zone = Zone.Play;
            if (!host.Attachments.Contains(attachment))
                host.Attachments.Add(attachment);
            Say($"아레스의 도끼: {host.Name}에게 장착합니다. (공격력 +2)");
            Ui.Refresh();
            return true;
        }
    }
}
