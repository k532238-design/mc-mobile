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
                    schemes.AddRange(VisibleSideSchemes()); // 구간11 재검수 B: 3B 중복 제외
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
                    // 2026-12-24 — 탐색 세트는 낸 플레이어의 아이덴티티 고유 세트(토르가 내면 thor).
                    var ups = p.Discard.Where(c => c.Def != null &&
                        c.Def.Kind == CardType.Upgrade &&
                        p.HeroDef != null && c.Def.Set == p.HeroDef.Set).ToList();
                    Card pick = ups.Count == 0 ? null
                        : W106PickCard("오래된 라이벌 — 손에 넣을 아이덴티티 고유 업그레이드",
                                       ups, "59026", optional: true);
                    if (pick != null)
                    {
                        p.Discard.Remove(pick);
                        pick.Zone = Zone.Hand;
                        EnterHand(p, pick);
                        Say($"오래된 라이벌: {Josa.Eul(pick.Name)} 손에 넣습니다.");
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
                                 (c.Def.En == "Thor" || c.Def.Code == "06011")).ToList())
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
                        break;
                    case "59013":
                        break;
                    case "59014":
                        break;
                    case "59015":
                        break;
                    case "59016":
                        break;
                    case "59017":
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
                        Say($"신병 모집: {Josa.Iga(target.Label)} 이번 단계에 플레이하는 다음 동료의 비용이 0이 됩니다.");
                        break;
                    }
                    case "59024":
                        break;
                    case "59032":   // 어벤져스 본부 — 정리 3단계 항목9 B2: 58034와 공용 처리
                        ResolveAvengersCompound(card, p);
                        break;
                    case "59033":   // 헬리캐리어 — 소진 → 플레이어 선택, 다음 카드 비용 -1
                    {
                        if (card.Exhausted)
                        {
                            Say("헬리캐리어가 이미 소진되었습니다.");
                            break;
                        }
                        // 정리1B B3 — 대상 먼저 고르고 취소하면 소진도 보너스도 없음(29026 기준).
                        PlayerState target = ChooseOnePlayer("헬리캐리어 — 비용을 감소시킬 플레이어",
                            "그 플레이어가 이번 단계에 다음으로 플레이하는 카드의 비용이 1 감소합니다.", null, true);
                        if (target == null) break;
                        card.Exhausted = true;
                        target.HelicarrierBonus++;
                        Say($"헬리캐리어: {Josa.Iga(target.Label)} 이번 단계에 플레이하는 다음 카드의 비용이 1 감소합니다.");
                        break;
                    }
                    case "59034":
                        break;
                    case "59035":   // 아테나에게 호소 — 일상 행동으로 게임에서 제거
                        W106AppealToAthena(card, p);
                        break;
                    default:
                        break;
                }
            }
            Ui.Refresh();
        }

        /// <summary>
        /// 어벤져스 본부(58034·59032 공용) — 정리 3단계 항목9 B2 통일.
        /// 행동: 본부 소진 → 끼운 동료가 없으면 손패 동료 1장을 본부 아래에 끼우고,
        /// 있으면 끼운 동료를 손에 있는 것처럼 플레이한다.
        ///  · 끼운 카드는 플레이 영역이 아닌 별도 보관 존(Zone.SetAside, 본부
        ///    Attachments에 보관)에 둔다(종전 58034는 Zone.Play였다).
        ///  · 비용(본부 소진·동료 비용)을 내기 전에 취소할 수 있다: 끼우기는
        ///    후보가 1장이어도 고르기 창에서 취소 가능하고(종전 58034 자동 선택),
        ///    플레이는 비용 0이어도 사전 질문에서 취소 가능하며(종전 59032는
        ///    질문 없이 결제부터), 결제 취소 시 본부 소진도 되돌리고 동료는
        ///    다시 끼워진 상태로 돌아간다.
        ///  · 끼운 동료 플레이는 '놓기'가 아니라 정식 PlayCard를 태운다(비용
        ///    보정·플레이 차단·손패 플레이 반응이 공용 경로를 거친다).
        ///  · 소유자는 끼울 때·플레이할 때 모두 원래 소유자를 유지하고 조종만
        ///    본부 조종자에게 있다(항목9 소유/조종 분리).
        /// 호출부는 As(본부 조종자) 맥락이어야 한다.
        /// </summary>
        public void ResolveAvengersCompound(Card hq, PlayerState p)
        {
            if (hq == null || p == null) return;
            // 근사 구조 개선 — 본문이 무효면 행동 자체가 없다(양쪽 재판 공통).
            if (IsTextBlanked(hq))
            {
                Say("어벤져스 본부의 본문이 무효라 행동할 수 없습니다.");
                Ui.Sound(SoundKind.Deny);
                return;
            }
            if (hq.Exhausted)
            {
                Say("어벤져스 본부가 이미 소진되었습니다.");
                Ui.Sound(SoundKind.Deny);
                return;
            }
            Card tucked = hq.Attachments.FirstOrDefault(c => c != null && c.Def != null &&
                c.Def.Kind == CardType.Ally);
            if (tucked == null)
            {
                var allies = p.Hand.Where(c => c != null && c.Def != null &&
                    c.Def.Kind == CardType.Ally).ToList();
                if (allies.Count == 0)
                {
                    Say("어벤져스 본부: 손패에 끼워 넣을 동료가 없습니다.");
                    Ui.Sound(SoundKind.Deny);
                    return;
                }
                // 후보 1장이어도 취소할 수 있게 항상 고르기 창을 띄운다(비용 전 취소).
                Card pick = W106PickCard("어벤져스 본부 — 끼워 넣을 동료", allies,
                                         hq.Def.Code, optional: true);
                if (pick == null) return;
                hq.Exhausted = true;
                p.Hand.Remove(pick);
                ResetCard(pick);
                pick.Host = hq;
                pick.Zone = Zone.SetAside;   // 별도 보관 존(플레이 영역 아님)
                hq.Attachments.Add(pick);
                Say($"어벤져스 본부: {Josa.Eul(pick.Name)} 어벤져스 본부 아래에 끼워 넣습니다.");
                return;
            }

            // 끼운 동료 플레이 — 비용을 내기 전에 먼저 묻는다(비용 0이어도 취소 가능).
            var ask = new ChoicePrompt
            {
                Title = "어벤져스 본부",
                Message = "어벤져스 본부를 소진해 끼워진 " + Josa.Eul(tucked.Name) + " 손에 있는 것처럼 플레이할까요? (비용 지불)",
                PreviewCode = hq.Def.Code,
                CancelLabel = "넘어간다"
            };
            ask.Add("플레이한다");
            if (Choose(ask) != 0) return;

            hq.Attachments.Remove(tucked);
            tucked.Host = null;
            ResetCard(tucked);
            tucked.Zone = Zone.Hand;
            if (!p.Hand.Contains(tucked)) EnterHand(p, tucked);
            hq.Exhausted = true;   // 행동 비용 — 플레이가 취소되면 아래에서 되돌린다
            Say($"어벤져스 본부: 끼워 넣은 {Josa.Eul(tucked.Name)} 플레이합니다.");
            bool played = PlayCard(tucked);
            if (played)
            {
                // 조종은 본부 조종자, 소유자는 원래 소유자 유지
                // (큰 변경 — PlayCard 일반 동작이 소유자를 덮지 않는다).
                return;
            }
            // 결제 취소·플레이 차단 — 본부 소진을 되돌리고 동료를 다시 끼운다.
            hq.Exhausted = false;
            if (p.Hand.Contains(tucked))
            {
                p.Hand.Remove(tucked);
                ResetCard(tucked);
                tucked.Host = hq;
                tucked.Zone = Zone.SetAside;
                if (!hq.Attachments.Contains(tucked)) hq.Attachments.Add(tucked);
                Say($"어벤져스 본부: {Josa.Eul(tucked.Name)} 플레이하지 않아 다시 끼워 둡니다.");
            }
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
                bool canActivate = !minion.Stunned;   // 소진해도 카드 효과 활성화는 한다(2026-12-24 결정)
                using (As(engaged))
                    MinionAttack(minion, false, true, 0, true);
                if (canActivate)
                {
                    anyActivated = true;
                    // 구간60 E16 — 헤카테·키크노스 활성화 뒤 강제 반응.
                    if (Minions.Contains(minion)) W106AfterMinionActivation(minion);
                }
            }
            if (anyActivated || GameEnded) return;

            // 전수 검사 — 가드 200까지 재셔플(가속 토큰 누락)해 다시 뒤지던 것을
            // 공용 DiscardEncounterUntil(지금 덱 한 바퀴)로 교체한다.
            Card top = DiscardEncounterUntil(
                c => c.Def.Kind == CardType.Minion, "전쟁의 신");
            if (top != null)
            {
                Say($"전쟁의 신: 활성화한 하수인이 없어 {Josa.Eul(top.Name)} 공개합니다.");
                PutMinion(top, true);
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
            // 구간60 E14 — 아이덴티티도 플레이 영역의 [[올림푸스]] 카드다.
            n += Players.Count(pp => pp.Identity != null && !pp.Defeated &&
                                     HasTrait(pp.Identity, "Olympus"));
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
