using System;
using System.Collections.Generic;
using System.Linq;

namespace MarvelChampionsPC.Engine
{
    /// <summary>
    /// v1.8.0 Wave 1 완결 — 토르 · 블랙 위도우 · 닥터 스트레인지 · 헐크의 카드 규칙.
    /// (렉킹 크루 시나리오는 WreckingCrew.cs.)
    /// </summary>
    public sealed partial class Game
    {
        // ────────────────────────────────────────── 상태
        // v2.0 Phase 1 — InvocationDeck/InvocationDiscard · 페이즈·라운드 1회 플래그 · AttackBoost ·
        // EnemyAttackDamage · CancelBoostAbility · EventCostPenalty 는 Players.cs 의 PlayerState 로 이동(호환 프로퍼티).
        public bool IsWave1BHero
        {
            get { return HeroDeck != null && HeroDeck.Pack == "wave1b"; }
        }

        /// <summary>닥터 스트레인지 셋업 — 인보케이션 덱 5장을 섞어 만든다.</summary>
        public void SetupInvocationDeck()
        {
            InvocationDeck.Clear();
            InvocationDiscard.Clear();
            foreach (CardDef d in CardDatabase.All.Values)
                if (d.Set == "doctor_strange_invocation_deck")
                    InvocationDeck.Add(NewCard(d.Code));
            Shuffle(InvocationDeck);
            foreach (Card c in InvocationDeck) c.Zone = Zone.SetAside;
            Say($"인보케이션 덱 {InvocationDeck.Count}장을 준비합니다. 맨 위: {InvocationTop?.Name}");
        }

        /// <summary>
        /// 인보케이션 덱이 비었으면 버린 더미를 섞어 다시 만든다(공식 인서트 룰:
        /// 맨 위 카드는 항상 앞면으로 두고, 덱이 비면 버린 더미를 섞어 다시 만들며
        /// 조우 카드를 더 받는 페널티는 없다). 덱이 비는 모든 경로에서 즉시 호출해
        /// 빈 덱 상태로 남기지 않는다(v3.16.39 — 지연 재셔플이면 마지막 카드를 쓴
        /// 직후 화면에서 덱이 사라져 보인다). 카드를 하나도 못 만들면 false.
        /// </summary>
        public bool EnsureInvocationDeck()
        {
            if (InvocationDeck.Count > 0) return true;
            if (InvocationDiscard.Count == 0) return false;
            foreach (Card c in InvocationDiscard) InvocationDeck.Add(c);
            InvocationDiscard.Clear();
            foreach (Card c in InvocationDeck) c.Zone = Zone.SetAside;
            Shuffle(InvocationDeck);
            Say("인보케이션 덱이 비어 버린 더미를 섞어 다시 만듭니다. (조우 카드 추가 없음)");
            Ui.Refresh();
            return InvocationDeck.Count > 0;
        }

        /// <summary>인보케이션 덱 맨 위 카드를 버린다.</summary>
        public Card DiscardInvocation(string reason)
        {
            EnsureInvocationDeck();
            if (InvocationDeck.Count == 0) return null;
            Card top = InvocationDeck[0];
            InvocationDeck.RemoveAt(0);
            InvocationDiscard.Add(top);
            if (!string.IsNullOrEmpty(reason)) Say($"{reason}: 인보케이션 {Josa.QEul(top.Name)} 버립니다.");
            EnsureInvocationDeck();   // v3.16.39 — 마지막 카드를 버리면 즉시 재셔플
            Ui.Refresh();
            return top;
        }

        /// <summary>
        /// 인보케이션 카드의 '특별' 능력을 처리한다.
        /// <paramref name="reshuffleIfEmpty"/>가 false면 덱이 비어도 섞지 않는다 —
        /// 신비술의 대가(09005)는 처리 후 카드를 맨 위로 되돌리며, 공식 판정상
        /// 그 사이에 재셔플 창이 없다(섞으면 되돌리는 카드가 중복된다).
        /// </summary>
        public void ResolveInvocationSpecial(Card inv, bool reshuffleIfEmpty = true)
        {
            if (inv == null) return;
            switch (inv.Def.Code)
            {
                case "09032": // 시토락의 크림슨 밴드
                {
                    Card t = PickEnemy("시토락의 크림슨 밴드 — 대상", true, true, true);   // 기절+피해는 공격이 아니다
                    if (t != null)
                    {
                        AddStatus(t, Status.Stunned, "기절");
                        Ui.Animate(AnimKind.HeroStrike, t.Uid, "7");
                        Ui.Pause(240);
                        DealDamage(t, 7, false, "시토락의 크림슨 밴드", true);
                    }
                    break;
                }
                case "09033": // 이콘의 환영
                {
                    if (Villain != null) AddStatus(Villain, Status.Confused, "혼란");
                    Card s = PickSchemeForThreatRemoval(4);
                    if (s != null) RemoveThreat(s, 4, "이콘의 환영");
                    break;
                }
                case "09034": // 라가도르의 일곱 고리
                {
                    // 전수 재검사 — 원문은 "up to 3 characters"라 다른 플레이어의
                    //   히어로·동료와 적 캐릭터도 고를 수 있다.
                    var chars = new List<Card>();
                    foreach (PlayerState p in PlayersInPlayerOrder())
                    {
                        if (p.Defeated || p.Identity == null) continue;
                        chars.Add(p.Identity);
                        chars.AddRange(p.Play.Where(c => c.Def.Kind == CardType.Ally));
                    }
                    if (Villain != null) chars.Add(Villain);
                    chars.AddRange(Minions);
                    int n = 0;
                    while (n < 3 && chars.Count > 0)
                    {
                        Card pick = PickCharacter($"라가도르의 일곱 고리 ({n + 1}/3)", chars);
                        if (pick == null) break;
                        AddStatus(pick, Status.Tough, "강인함");
                        chars.Remove(pick);
                        n++;
                    }
                    break;
                }
                case "09035": // 발토르의 증기
                {
                    var targets = new List<Card>();
                    // 전수 재검사 — "a status card in play"라 다른 플레이어 쪽도 포함한다.
                    foreach (PlayerState p in PlayersInPlayerOrder())
                    {
                        if (p.Defeated || p.Identity == null) continue;
                        if (p.Identity.Status != Status.None) targets.Add(p.Identity);
                        targets.AddRange(p.Play.Where(c => c.Def.Kind == CardType.Ally && c.Status != Status.None));
                    }
                    if (Villain != null && Villain.Status != Status.None) targets.Add(Villain);
                    targets.AddRange(Minions.Where(m => m.Status != Status.None));
                    if (targets.Count == 0) { Say("발토르의 증기: 바꿀 상태 카드가 없습니다."); break; }
                    Card pick = PickCharacter("발토르의 증기 — 상태를 바꿀 캐릭터", targets);
                    if (pick == null) break;
                    // v3.12.1 — 재정: 버릴 상태 카드와 새 상태 카드를 플레이어가 각각 고른다.
                    //   이미 가진 상태는 다시 줄 수 없고(교체 불가), 새 상태는 버린 것과 달라야 한다.
                    var have = new List<Status>();
                    if (pick.Stunned) have.Add(Status.Stunned);
                    if (pick.Confused) have.Add(Status.Confused);
                    if (pick.Tough) have.Add(Status.Tough);
                    if (have.Count == 0) { Say("발토르의 증기: 바꿀 상태 카드가 없습니다."); break; }
                    Status drop = have[0];
                    if (have.Count > 1)
                    {
                        var pd = new ChoicePrompt { Title = "발토르의 증기 — 버릴 상태", PreviewCode = "09035" };
                        foreach (Status s in have) pd.Add(StatusKo(s));
                        int di = Choose(pd);
                        if (di < 0 || di >= pd.Options.Count) break;
                        drop = have[di];
                    }
                    var candidates = new List<Status>();
                    foreach (Status s in new[] { Status.Stunned, Status.Confused, Status.Tough })
                        if (!have.Contains(s)) candidates.Add(s);
                    if (candidates.Count == 0)
                    {
                        Say("발토르의 증기: 이미 모든 상태를 가지고 있어 다른 상태로 교체할 수 없습니다.");
                        Ui.Sound(SoundKind.Deny);
                        break;
                    }
                    Status next = candidates[0];
                    if (candidates.Count > 1)
                    {
                        var pn = new ChoicePrompt { Title = "발토르의 증기 — 새 상태", PreviewCode = "09035" };
                        foreach (Status s in candidates) pn.Add(StatusKo(s));
                        int ni = Choose(pn);
                        if (ni < 0 || ni >= pn.Options.Count) break;
                        next = candidates[ni];
                    }
                    pick.Status &= ~drop;
                    pick.Status |= next;
                    Say($"발토르의 증기: {pick.Name}의 {StatusKo(drop)} 상태 카드를 {Josa.Euro(StatusKo(next))} 교체합니다.");
                    break;
                }
                case "09036": // 와툼의 바람
                    DrawToHand(3);
                    break;
            }
            // 인보케이션 덱 버린 더미로
            if (InvocationDeck.Remove(inv)) { }
            else InvocationDiscard.Remove(inv);
            ResetCard(inv);
            inv.Zone = Zone.SetAside;
            InvocationDiscard.Add(inv);
            if (reshuffleIfEmpty) EnsureInvocationDeck();   // v3.16.39 — 마지막 카드를 쓰면 즉시 재셔플
            Ui.Refresh();
        }

        // ══════════════════════════════════════════ 1. 지속 능력 · 스탯

        /// <summary>v3.12.1 — 상태 이름(로그·선택지).</summary>
        public static string StatusKo(Status s)
        {
            switch (s)
            {
                case Status.Stunned: return "기절";
                case Status.Confused: return "혼란";
                case Status.Tough: return "강인함";
                default: return "상태";
            }
        }

        /// <summary>v1.8.0 업그레이드가 주는 공격 보정.</summary>
        public int Wave1BHeroAtkBonus()
        {
            int v = 0;
            if (Play.Any(c => c.Def.Code == "06009" && !IsTextBlanked(c))) v += 1;   // 묠니르 (구간10 재검수 — 본문 무효면 보정 없음)
            if (Play.Any(c => c.Def.Code == "10009" && !IsTextBlanked(c))) v += 1;   // 무한한 분노
            v += Play.Count(c => c.Def.Code == "09010" && !IsTextBlanked(c));   // 마법 강화 — 고유·플레이어당 최대 제한이 없어 2장이면 +2
            return v;
        }

        public int Wave1BHeroDefBonus()
        {
            int v = 0;
            if (Play.Any(c => c.Def.Code == "08009" && !IsTextBlanked(c))) v += 1;   // 합성 슈트 (기술 절도 시 본문 무효)
            v += Play.Count(c => c.Def.Code == "09010" && !IsTextBlanked(c));   // 마법 강화 — 2장이면 +2
            return v;
        }

        public int Wave1BHeroThwBonus()
        {
            return Play.Count(c => c.Def.Code == "09010" && !IsTextBlanked(c));   // 마법 강화 — 2장이면 +2
        }

        public bool Wave1BAerial
        {
            get
            {
                // 구간10 — 본문이 무효면 비행 특성 부여도 꺼진다.
                return Play.Any(c => c.Def.Code == "06009" && !IsTextBlanked(c))       // 묠니르
                    || Play.Any(c => c.Def.Code == "09009" && !IsTextBlanked(c));      // 레비테이션 망토
            }
        }

        /// <summary>히어로 체력 보정 — 토르의 투구 +5, 움직이지 않는 물체 +4.</summary>
        public int Wave1BHeroHpBonus()
        {
            int v = 0;
            if (Play.Any(c => c.Def.Code == "06010" && !IsTextBlanked(c))) v += 5;
            if (Play.Any(c => c.Def.Code == "10010" && !IsTextBlanked(c))) v += 4;
            return v;
        }

        public int Wave1BHandBonus
        {
            get
            {
                int v = 0;
                if (HeroDef != null && HeroDef.Code == "06001a" && Play.Any(c => c.Def.Code == "06007" && !IsTextBlanked(c))) v += 1;  // 아스가르드
                if (Form == Form.Hero && Play.Any(c => c.Def.Code == "09026" && !IsTextBlanked(c))) v += 1;   // 구간10 재검수 — 본문 무효면 손패 보정 없음                            // 최고 마법사
                return v;
            }
        }

        /// <summary>동료에게 장착하는 업그레이드(장착 대상 고르기 표가 동료인 카드) — 09039 아이언맨 할인 판정용.</summary>
        public static bool IsAllyHostUpgrade(string code)
        {
            return code == "01074" || code == "03031" || code == "04015" || code == "12018";
        }

        /// <summary>v1.8.0 카드의 비용 할인 — 윈터 솔저 · 헤라클레스 · 아이언맨 업그레이드.</summary>
        /// <param name="hostTarget">
        /// v3.14.4 — 장착형 카드에서 실제로 고른 대상(없으면 null). 아이언맨(09039) 할인은
        /// **그 아이언맨에게 붙일 때만** 적용된다. null 이면 사전 판정 경로이므로
        /// 아이언맨이 필드에 있는지만 보고 가능성을 막지 않는다.
        /// </param>
        public int Wave1BCostReduction(CardDef def, Card hostTarget = null)
        {
            if (def == null) return 0;
            int r = 0;
            if (def.Code == "08002")   // 윈터 솔저 — 준비 카드 1장마다 -1
                r += Play.Count(c => HasTrait(c, "Preparation"));
            if (def.Code == "06011")   // 헤라클레스 — "engaged with you"인 하수인 1명마다 -1
                r += MinionsEngagedWith(Active).Count;
            if (def.Kind == CardType.Upgrade && def.Cost > 0)
            {
                // v3.14.4 — 원문: "아이언맨에게 장착하는 각 업그레이드의 비용을 1 감소시킵니다."
                //  필드에 아이언맨이 있다는 것만으로 다른 동료에게 붙이는 업그레이드까지 깎지 않는다.
                // 전수 재검사 — 실제로 고른 대상이 아이언맨이면 표(IsAllyHostUpgrade)에
                //   없는 업그레이드라도 할인한다. 사전 판정(hostTarget 없음)만 표로 제한한다.
                if (hostTarget != null)
                {
                    if (hostTarget.Def != null && hostTarget.Def.Code == "09039" && !IsTextBlanked(hostTarget)) r += 1;   // 구간10 재검수 — 본문 무효면 할인 없음
                }
                else if (IsAllyHostUpgrade(def.Code) && Play.Any(c => c.Def.Code == "09039" && !IsTextBlanked(c)))
                {
                    r += 1;
                }
            }
            return Math.Max(0, Math.Min(r, Math.Max(0, def.Cost)));
        }

        // ══════════════════════════════════════════ 2. 고유 행동

        /// <summary>v1.8.0 히어로 고유 행동 — 처리했으면 true.</summary>
        public bool Wave1BHeroSpecial()
        {
            if (HeroDef.Code == "09001a")   // 주문 숙련
            {
                if (!RequirePlayerPhase()) return true;
                EnsureInvocationDeck();
                Card top = InvocationTop;
                if (top == null) { Say("인보케이션 덱이 비어 있습니다."); Ui.Sound(SoundKind.Deny); return true; }
                if (Identity.Exhausted) { Say($"{Josa.Iga(HeroName)} 이미 소진되었습니다."); Ui.Sound(SoundKind.Deny); return true; }
                int cost = Math.Max(0, top.Def.Cost);
                var p = new ChoicePrompt
                {
                    Title = "주문 숙련",
                    Message = $"인보케이션 덱 맨 위 '{top.Name}' (비용 {cost})의 특별 능력을 처리할까요?",
                    PreviewCode = "09001a",
                    CancelLabel = "넘어간다"
                };
                p.Add($"사용한다 — {top.Name} (비용 {cost})", top, top.Name);
                if (Choose(p) != 0) return true;
                if (cost > 0)
                {
                    if (!CanAfford(cost)) { Say($"비용 {cost}를 지불할 자원이 부족합니다."); Ui.Sound(SoundKind.Bad); return true; }
                    var req = new PaymentRequest
                    {
                        Title = "주문 숙련 — " + top.Name,
                        CardKo = top.Name,
                        Message = $"인보케이션 비용 {Josa.Eul(cost)} 지불하세요.",
                        Card = top.Def,
                        Cost = cost
                    };
                    req.Options.AddRange(BuildPaymentOptions(null));
                    PaymentResult pay = Pay(req);
                    if (pay == null || pay.Cancelled) return true;
                    ApplyPayment(pay, cost);
                }
                Identity.Exhausted = true;
                Say($"주문 숙련: '{top.Name}'의 특별 능력!");
                Ui.Animate(AnimKind.Banner, null, top.Name + "!");
                Ui.Sound(SoundKind.Phase);
                ResolveInvocationSpecial(top);
                return true;
            }
            if (HeroDef.Code == "10001a")
            {
                Say("헐크에게는 특별한 행동이 없습니다. 기본 공격과 카드로 밀어붙이세요.");
                Ui.Sound(SoundKind.Deny);
                return true;
            }
            if (HeroDef.Code == "06001a")
            {
                Say("토르의 능력은 반응으로 자동 발동합니다. 하수인과 교전하면 카드 2장을 뽑습니다.");
                return true;
            }
            if (HeroDef.Code == "08001a")
            {
                Say("블랙 위도우는 [[준비]] 카드로 반응합니다. 카드를 미리 깔아 두세요.");
                return true;
            }
            return false;
        }

        /// <summary>v1.8.0 일상 고유 행동 — 처리했으면 true.</summary>
        public bool Wave1BAlterEgoSpecial()
        {
            // 구간11 판단8 — 아이덴티티 본문 무효(타불라 라사·억제 목걸이 등)면 일상 능력도 없다.
            if (AlterDef != null && (AlterDef.Code == "06001b" || AlterDef.Code == "09001b" || AlterDef.Code == "10001b") &&
                IsTextBlanked(Identity))
            { Say("아이덴티티 본문이 무효라 이 능력을 사용할 수 없습니다."); Ui.Sound(SoundKind.Deny); return true; }
            if (AlterDef.Code == "06001b")   // 자격
            {
                // v3.15.18 — Limit once per 공용 게이트로 이관(RRG p.26-27). OdinsonUsed 쓰기는 골든·테스트 호환용으로만 남긴다.
                if (!LimitUsage.CanUse(Cards.LimitRegistry.ForAbility("06001b", "worthy"), Identity, Active)) { Say("자격은 라운드당 1회만 사용할 수 있습니다."); Ui.Sound(SoundKind.Deny); return true; }
                Card mj = Deck.FirstOrDefault(c => c.Def.Code == "06009") ?? Discard.FirstOrDefault(c => c.Def.Code == "06009");
                if (mj == null) { Say("덱과 버린 카드 더미에 묠니르가 없습니다."); Shuffle(Deck); Ui.Sound(SoundKind.Bad); return true; }   // v3.15.18 — 06001b 탐색(RRG p.39)
                Deck.Remove(mj); Discard.Remove(mj);
                ResetCard(mj); mj.Zone = Zone.Hand; EnterHand(Active, mj);
                Shuffle(Deck);
                LimitUsage.TryConsume(Cards.LimitRegistry.ForAbility("06001b", "worthy"), Identity, Active);
                OdinsonUsed = true;
                Say("자격: 덱에서 묠니르를 찾아 손에 넣습니다.");
                Ui.Animate(AnimKind.Banner, null, "묠니르!");
                Ui.Refresh();
                return true;
            }
            if (AlterDef.Code == "09001b")   // 타고난 재능
            {
                // v3.15.18 — Limit once per 공용 게이트로 이관(RRG p.26-27). Wave1BPhaseUsed 쓰기는 골든·테스트 호환용으로만 남긴다.
                if (!LimitUsage.CanUse(Cards.LimitRegistry.ForAbility("09001b", "natural-talent"), Identity, Active)) { Say("타고난 재능은 페이즈당 1회만 사용할 수 있습니다."); Ui.Sound(SoundKind.Deny); return true; }
                LimitUsage.TryConsume(Cards.LimitRegistry.ForAbility("09001b", "natural-talent"), Identity, Active);
                Wave1BPhaseUsed = true;
                DiscardInvocation("타고난 재능");
                return true;
            }
            if (AlterDef.Code == "10001b")   // 실험 연구
            {
                if (Form != Form.AlterEgo) { Say("실험 연구는 일상 형태에서만 사용할 수 있습니다."); Ui.Sound(SoundKind.Deny); return true; }
                // v3.15.18 — Limit once per 공용 게이트로 이관(RRG p.26-27). BannerResearchUsed 쓰기는 골든·테스트 호환용으로만 남긴다.
                if (!LimitUsage.CanUse(Cards.LimitRegistry.ForAbility("10001b", "experimental-research"), Identity, Active)) { Say("실험 연구는 라운드당 1회만 사용할 수 있습니다."); Ui.Sound(SoundKind.Deny); return true; }
                LimitUsage.TryConsume(Cards.LimitRegistry.ForAbility("10001b", "experimental-research"), Identity, Active);
                BannerResearchUsed = true;
                DrawToHand(1);
                Ui.Refresh();
                if (Hand.Count > 0)
                {
                    var p = new ChoicePrompt
                    {
                        Title = "실험 연구",
                        Message = "손에서 버릴 카드를 고르세요. (필수)",
                        PreviewCode = "10001b",
                        Mode = ChoiceMode.TargetHand,
                        Cancelable = false,
                        CancelLabel = null
                    };
                    foreach (Card h in Hand) p.Add(h.Name, h);
                    int i = Choose(p);
                    if (i < 0 || i >= p.Options.Count) i = 0;
                    Card drop = (Card)p.Options[i].Tag;
                    DiscardFromHand(drop);
                    Say($"실험 연구: {Josa.Eul(drop.Name)} 버립니다.");
                }
                Ui.Refresh();
                return true;
            }
            return false;
        }

        /// <summary>턴 종료 시 강제 효과 — 헐크의 손패 버리기.</summary>
        public void Wave1BEndOfPlayerPhase()
        {
            // v3.14.3 — '격노'는 헐크(히어로)의 강제 난입이다. 일상(브루스 배너) 상태에서는 손패를 버리지 않는다.
            if (HeroDef != null && HeroDef.Code == "10001a" && Form == Form.Hero && Hand.Count > 0 && !HeroTriggersBlocked && !IsTextBlanked(Identity))   // v3.5 27153 · 구간11 판단8 본문 무효
            {
                int n = Hand.Count;
                foreach (Card c in Hand.ToList()) DiscardFromHand(c);
                Say($"격노: 턴이 끝나 손패 {n}장을 모두 버립니다.");
                Ui.Animate(AnimKind.Banner, null, "격노!");
                Ui.Sound(SoundKind.Bad);
                Ui.Refresh();
            }
        }

        /// <summary>라운드 종료 시 버려지는 카드 — 마법 강화.</summary>
        public void Wave1BEndOfRound()
        {
            foreach (Card c in Play.Where(x => x.Def.Code == "09010" && !IsTextBlanked(x)).ToList())   // 구간10 재검수 — 본문 무효면 강제 버림 없음
            {
                DiscardFromPlay(c, "라운드 종료");
                Say("마법 강화: 라운드가 끝나 버려집니다.");
            }
            foreach (Card c in Play.Where(x => x.Def.Code == "08019" && !IsTextBlanked(x)).ToList())
            {
                DiscardFromPlay(c, "라운드 종료");
                Say("닉 퓨리: 라운드가 끝나 떠납니다.");
            }
        }

        // ══════════════════════════════════════════ 3. 결제 — 자원

        /// <summary>v1.8.0 자원 업그레이드를 결제 후보로 추가한다.</summary>
        public void AddWave1BResourceOptions(List<ResourceOption> opts, Card playing)
        {
            foreach (Card c in Play)
            {
                if (c.Exhausted) continue;
                // v2.2 3단계-② — 카드별 자원 능력은 자원 트리거 핸들러(Wave1BResourceHandlers.cs)가 맡는다.
                Cards.CardSystem.TryResourceOption(this, c, playing, opts, "wave1b");
            }
            // 임기응변(Resourceful) — 플레이 영역에서 버려 만능 1.
            // 전수 재검사 — 전에는 손패만 훑어(손패 자원 옵션과 중복) 정작 플레이 영역에
            //   낸 임기응변은 자원으로 쓸 수 없었다. 손패에서는 일반 자원 아이콘으로 쓴다.
            foreach (Card c in Play)
            {
                if (c.Def.Code != "10032") continue;
                opts.Add(new ResourceOption
                {
                    Id = "w1bplay:" + c.Uid,
                    Label = c.Name + " (만능 1, 버림)",
                    Type = "wild",
                    Value = 1,
                    Card = c,
                    Source = "wave3discard"
                });
            }
        }

        // ══════════════════════════════════════════ 4. 이벤트

        public bool ResolveWave1BEvent(Card card, PaymentResult pay)
        {
            return Cards.CardSystem.TryResolveEvent(this, card, pay, "wave1b");
        }

        // ══════════════════════════════════════════ 5. 업그레이드 · 서포트 · 동료

        public bool ActivateWave1B(Card c)
        {
            return Cards.CardSystem.TryActivate(this, c, "wave1b");
        }

        /// <summary>동료가 플레이 영역에 들어올 때의 v1.8.0 반응.</summary>
        public void OnWave1BAllyEnter(Card ally)
        {
            Cards.CardSystem.TryAllyEnter(this, ally, "wave1b");
        }

        /// <summary>동료가 공격한 뒤의 v1.8.0 반응.
        /// <paramref name="wasLiveBeforeStrike"/>는 공격 직전 스냅샷 — 보복으로 격파돼
        /// 플레이 영역을 떠났어도 "공격한 뒤" 선택 반응은 제시한다(2026-12-12 결정, 구간11 재검수 A).</summary>
        public void AfterWave1BAllyAttack(Card ally, bool wasLiveBeforeStrike = false)
        {
            if (ally == null) return;
            if (ally.Def.Code == "10011" && !GameEnded &&
                (wasLiveBeforeStrike || (Play.Contains(ally) && !IsTextBlanked(ally))))   // 브론 — 선택 반응(구간11)
            {
                var offer = new ChoicePrompt { Title = "브론", Message = "브론이 공격했습니다. 반응으로 음모에서 위협 1을 제거할까요?", PreviewCode = "10011" };
                offer.Add("반응 사용 — 위협 1 제거"); offer.Add("넘어간다");
                if (Choose(offer) == 0)
                {
                    Card sch = PickSchemeForThreatRemoval(1);
                    if (sch != null) RemoveThreat(sch, 1, "브론");
                }
            }
        }

        /// <summary>동료가 격파될 때의 v1.8.0 난입/대체.
        /// 구간10 판단5 — 신속 대응(08031)은 "당신이 조종하는 동료가 격파된 뒤, 그 동료를
        /// 당신의 버린 더미에서"라, 격파 직전 조종자(<paramref name="controller"/>)의 신속 대응만
        /// 제시하고 그 플레이어 범위에서 해결한다. 전에는 지금 플레이어 필드만 봐서 다른 플레이어
        /// 동료 격파에도 제시되고, 정작 동료 주인의 신속 대응은 제시되지 않을 수 있었다.</summary>
        public bool OfferWave1BAllyDefeat(Card ally, PlayerState controller = null)
        {
            if (ally == null) return false;
            if (ally.Def.Code == "09013")   // 클레아 — 덱에 섞는다
            {
                // 전수 재검사 — 난입이라 선택할 수 있고, 이미 버린 더미에 들어간
                //   카드를 빼서 소유자의 덱에 섞는다(중복 존재 방지).
                var pc = new ChoicePrompt
                {
                    Title = "클레아",
                    Message = "클레아가 격파되었습니다. 소유자의 덱에 섞어 넣을까요?",
                    PreviewCode = "09013",
                    Mode = ChoiceMode.Interrupt,
                    CancelLabel = "넘어간다"
                };
                pc.Add("덱에 섞는다");
                if (Choose(pc) != 0) return false;
                PlayerState owner = ally.Owner != null && Players.Contains(ally.Owner) ? ally.Owner : Active;
                Play.Remove(ally);
                Discard.Remove(ally);
                owner.Discard.Remove(ally);
                foreach (Card a in ally.Attachments.ToList()) DiscardFromPlay(a);
                ResetCard(ally);
                ally.Zone = Zone.Deck;
                owner.Deck.Add(ally);
                Shuffle(owner.Deck);
                Say("클레아: 격파 대신 소유자의 덱에 섞입니다.");
                return true;
            }
            PlayerState rapidOwner = controller ??
                Players.FirstOrDefault(pl => pl.Play.Contains(ally)) ??
                (ally.Owner != null && Players.Contains(ally.Owner) ? ally.Owner : Active);
            if (rapidOwner == null) return false;
            using (As(rapidOwner))
            {
                Card rapid = Play.FirstOrDefault(c => c.Def.Code == "08031" && !IsTextBlanked(c));
                // 동료가 신속 대응 소유자의 버린 더미에 있을 때만 되살릴 수 있다.
                if (rapid == null || Form != Form.Hero || !rapidOwner.Discard.Contains(ally)) return false;
                var p = new ChoicePrompt
                {
                    Title = "신속 대응",
                    Message = $"{Josa.Iga(ally.Name)} 격파되었습니다. 신속 대응을 버리고 그 동료를 되살릴까요?",
                    PreviewCode = "08031",
                    CancelLabel = "넘어간다"
                };
                p.Add("되살린다 — 피해 1점을 준 상태로");
                if (Choose(p) != 0) return false;
                DiscardFromPlay(rapid, "신속 대응");   // 버리는 것이 비용이라 먼저 치른다
                rapidOwner.Discard.Remove(ally);
                ResetCard(ally);
                ally.Zone = Zone.Play;
                Play.Add(ally);
                ally.MaxHp = ally.Def.Hp;
                ally.Damage = 1;
                Say($"신속 대응: {Josa.Iga(ally.Name)} 피해 1점을 입은 채로 돌아옵니다.");
                if (ally.Damage >= ally.MaxHp) DefeatAlly(ally);   // 체력 1 동료는 피해 1로 다시 격파된다
                else
                {
                    EnforceAllyLimitAfterPlay(ally);
                    if (Play.Contains(ally)) OnAllyEnter(ally);   // put into play라 등장 능력이 발동한다
                }
                // RRG Appendix IV Errata(08001a·08009): 위도우메이커·합성 슈트는 준비 카드의
                //   능력을 "발동한 뒤"가 아니라 "해결한 뒤"다. 동료 복귀·등장 능력까지 끝낸 뒤에 묻는다.
                AfterPreparationTriggered(rapid, rapidOwner);
                Ui.Refresh();
                return true;
            }
        }

        // ══════════════════════════════════════════ 6. 준비(Preparation) 카드

        /// <summary>
        /// 준비 카드의 능력을 발동하고 버린다. 발동했으면 true.
        /// <paramref name="resolve"/>가 준비 카드 능력의 실제 해결이다. 위도우메이커(08001a)·
        /// 합성 슈트(08009)는 RRG Appendix IV Errata로 "After you resolve the ability"라
        /// resolve가 끝난 뒤에야 묻는다(전에는 버리는 즉시 물어 준비 효과보다 먼저 발동했다).
        /// </summary>
        public bool TriggerPreparation(string code, string reason, Action resolve = null)
        {
            Card prep = Play.FirstOrDefault(c => c.Def.Code == code);
            if (prep == null) return false;
            // v1.9.3 — 기술 절도: [[기술]] 준비 카드(그래플링 훅·위도우의 이빨)의 본문은 무효다.
            if (IsTextBlanked(prep)) { Say($"{prep.Name}: 기술 절도로 본문이 무효입니다."); return false; }
            PlayerState prepOwner = Active;
            DiscardFromPlay(prep, reason);
            Say($"{prep.Name} 발동! ({reason})");
            Ui.Animate(AnimKind.Banner, null, prep.Name + "!");
            Ui.Sound(SoundKind.Phase);
            // 정리2 묶음1 — 준비 카드 능력 해결은 그 카드의 효과 범위 안에서 한다
            // ((attack) 라벨 준비 카드의 직접 피해 판정·프롬프트 출처).
            if (resolve != null) { using (EffectScope(prep)) resolve(); }
            AfterPreparationTriggered(prep, prepOwner);
            return true;
        }

        /// <summary>준비 카드를 발동한 뒤 블랙 위도우의 반응(피해 1 · 합성 슈트 준비).</summary>
        /// <remarks>
        /// v3.13.3 — 위도우메이커(08001a)는 <b>히어로 반응</b>이다. 일상 형태에서는 발동하지 않는다.
        /// 그리고 이 함수는 **실제로 준비 카드의 능력을 발동했을 때(TriggerPreparation)** 만 부른다 —
        /// 자원을 내려고 카드를 버렸거나 다른 효과로 버린 경우에는 부르지 않는다.
        /// </remarks>
        public void AfterPreparationTriggered(Card prep, PlayerState controller = null)
        {
            if (prep == null || prep.Def == null || GameEnded) return;
            if (!HasTrait(prep, "Preparation")) return;
            // 구간10 근사1 — 준비 카드를 조종하던 플레이어 범위에서 반응을 해결한다.
            // 블랙 위도우가 지금 플레이어가 아니어도, 자기 준비 카드를 해결했으면 발동한다.
            PlayerState owner = controller ??
                Players.FirstOrDefault(pl => pl.Play.Contains(prep)) ??
                (prep.Owner != null && Players.Contains(prep.Owner) ? prep.Owner : Active);
            if (owner == null) return;
            using (As(owner)) AfterPreparationTriggeredCore(prep);
        }

        private void AfterPreparationTriggeredCore(Card prep)
        {
            // 구간48 E5 — 비밀 요원(50046)·마스터 플랜(50058)은 웨이브 9 준비 카드뿐
            // 아니라 이전 웨이브 준비 카드(08024 등)를 해결·버린 뒤에도 발동한다.
            // 공용 훅(As(owner) 안이라 Active가 조종자)에서 한 번만 부른다.
            W91AfterPreparationResolved(prep, Active);
            W98AfterPreparationResolved(prep);   // Wave 9 — 화이트 위도우(54032) 치료 반응
            if (HeroDef == null || HeroDef.Code != "08001a") return;
            if (IsTextBlanked(Identity)) return;   // 구간10 재검수 — 아이덴티티 본문 무효면 위도우메이커 없음
            if (Form != Form.Hero) return;
            if (GameEnded) return;
            if (HeroTriggersBlocked) return;   // v3.5 27153
            Card target = Villain;
            var p = new ChoicePrompt
            {
                Title = "위도우메이커",
                Message = "준비 카드를 발동했습니다. 적 하나에게 피해 1점을 줄까요?",
                PreviewCode = "08001a",
                CancelLabel = "넘어간다"
            };
            p.Add("적 하나에게 피해 1");
            if (Choose(p) == 0)
            {
                Card t = PickEnemy("위도우메이커 — 피해 1", true, true, true);   // 피해 효과는 공격이 아니다(경호 무시, v1.9.1)
                if (t != null) DealDamage(t, 1, false, "위도우메이커");
            }
            Card suit = Play.FirstOrDefault(c => c.Def.Code == "08009" && !c.Exhausted);
            if (suit != null && !IsTextBlanked(suit))
            {
                var p2 = new ChoicePrompt
                {
                    Title = "합성 슈트",
                    Message = "합성 슈트를 소진해 블랙 위도우를 준비시킬까요?",
                    PreviewCode = "08009",
                    CancelLabel = "넘어간다"
                };
                p2.Add("준비시킨다");
                if (Choose(p2) == 0)
                {
                    suit.Exhausted = true;
                    TryReady(Identity, "카드 효과");   // 구간12 — 11016 등 준비 대체·금지 적용
                    Say("합성 슈트: 블랙 위도우 준비!");
                }
            }
        }

        /// <summary>하수인이 등장했을 때의 준비 반응 — 위도우의 이빨.
        /// 구간10 판단6 — 원문에 "you" 제한이 없어 다른 플레이어 필드의 위도우의 이빨도
        /// 반응할 수 있다. 선 플레이어 순서로 전 플레이어를 순회해 각 소유자 범위에서 제시한다.</summary>
        public void OfferPreparationMinionEnter(Card minion)
        {
            if (minion == null) return;
            foreach (PlayerState owner in PlayersInPlayerOrder())
            {
                if (GameEnded || !Minions.Contains(minion)) return;
                if (owner.Defeated || owner.Form != Form.Hero) continue;   // 히어로 반응
                // 구간10 재검수 — 플레이어당 제한이 없어 같은 플레이어의 여러 장이 각각 반응한다.
                while (!GameEnded && Minions.Contains(minion) &&
                       owner.Play.Any(c => c.Def.Code == "08010" && !IsTextBlanked(c)))
                using (As(owner))
                {
                    var p = new ChoicePrompt
                    {
                        Title = "위도우의 이빨",
                        Message = $"{Josa.Iga(minion.Name)} 등장했습니다. 이 카드를 버리고 피해 2점을 주고 기절시킬까요?",
                        PreviewCode = "08010",
                        Mode = ChoiceMode.Interrupt,
                        CancelLabel = "넘어간다"
                    };
                    p.Add("사용한다 — 피해 2 + 기절");
                    if (Choose(p) != 0) break;   // 거절하면 같은 플레이어의 다른 장도 다시 묻지 않는다
                    TriggerPreparation("08010", "위도우의 이빨", () =>
                    {
                        // Hero Response (attack)이라 기절 상태면 효과 대신 기절을 버린다.
                        if (Identity != null && Identity.Stunned)
                        {
                            Identity.Status &= ~Status.Stunned;
                            Say("위도우의 이빨: 기절 상태라 공격하지 못하고 기절을 제거합니다.");
                            return;
                        }
                        if (Minions.Contains(minion))
                        {
                            DealDamage(minion, 2, false, "위도우의 이빨");
                            if (Minions.Contains(minion)) AddStatus(minion, Status.Stunned, "기절");
                        }
                    });
                }
            }
        }

        /// <summary>퀘이크(08012·50048) — 하수인이 암약한 뒤 소진해 그 하수인에게 피해 2.
        /// 구간10 판단6·근사3 — 원문에 "you" 제한이 없어 전 플레이어 퀘이크를 순회하고,
        /// 암약 활성화뿐 아니라 카드 효과로 하수인이 암약하는 경로에서도 이 메서드를 부른다.
        /// 정리1A A8 — 두 재판 공용 처리: 본문 무효 검사, 암약 활성화 종료 뒤 시점
        /// (50048의 위협 배치 직후 이른 제시를 이 지점으로 옮겼다).</summary>
        public void OfferQuakeAfterMinionSchemes(Card minion)
        {
            if (minion == null || GameEnded) return;
            foreach (PlayerState owner in PlayersInPlayerOrder())
            {
                if (GameEnded || !Minions.Contains(minion)) return;
                if (owner.Defeated) continue;
                Card quake = owner.Play.FirstOrDefault(c => c.Def != null && (c.Def.Code == "08012" || c.Def.Code == "50048") && c.Def.Kind == CardType.Ally && !c.FaceDown && !c.Exhausted && !IsTextBlanked(c));
                if (quake == null) continue;
                using (As(owner))
                {
                    var pq = new ChoicePrompt
                    {
                        Title = "퀘이크",
                        Message = $"{Josa.Iga(minion.Name)} 암약했습니다. 퀘이크를 소진해 피해 2점을 줄까요?",
                        PreviewCode = quake.Def.Code,
                        CancelLabel = "넘어간다"
                    };
                    pq.Add("사용한다 — 피해 2");
                    if (Choose(pq) != 0) continue;
                    quake.Exhausted = true;
                    Say($"퀘이크: {minion.Name}에게 피해 2");
                    DealDamage(minion, 2, false, "퀘이크");
                }
            }
        }

        // ══════════════════════════════════════════ 7. 난입 훅

        /// <summary>묵직한 일격(06015) 소진 후보 — 재판 35019와 같은 조건.</summary>
        private List<Card> MeanSwingWeapons()
        {
            var weapons = Play.Where(c => c.Def != null && c.Def.Kind == CardType.Upgrade &&
                                          HasTrait(c, "Weapon") && !c.Exhausted && !IsTextBlanked(c)).ToList();
            if (Identity != null)
                weapons.AddRange(Identity.Attachments.Where(c => c.Def != null && c.Def.Kind == CardType.Upgrade &&
                                          HasTrait(c, "Weapon") && !c.Exhausted && !IsTextBlanked(c) && !weapons.Contains(c)));
            return weapons;
        }

        /// <summary>기본 공격 전에 붙는 난입 — 처리했으면 true.</summary>
        public void OfferWave1BAttackInterrupts()
        {
            AttackBoost = 0;
            AttackBoostOverkill = false;
            _teamworkAlly = null;
            if (Form != Form.Hero || GameEnded) return;

            // 소진할 [[무기]]가 없으면 비용을 치를 수 없어 아예 제안하지 않는다.
            // 묵직한 일격(06015)은 장수 제한이 없어, 손에 여러 장이면 같은 기본 공격에 각각 쓸 수 있다.
            // 구간8 — 재판 35019와 통일: 아이덴티티 장착 무기 포함, 본문 무효 무기 제외.
            while (MeanSwingWeapons().Count > 0 &&
                   OfferInterruptCard("06015", "묵직한 일격",
                    "[[무기]] 업그레이드 하나를 소진해 공격력 +3을 얻을까요?",
                    () =>
                    {
                        var weapons = MeanSwingWeapons();
                        if (weapons.Count == 0) { Say("묵직한 일격: 소진할 [[무기]] 업그레이드가 없습니다."); return false; }
                        Card weapon = weapons[0];
                        if (weapons.Count > 1)
                        {
                            var wp = new ChoicePrompt
                            {
                                Title = "묵직한 일격 — 소진할 [[무기]]",
                                PreviewCode = "06015",
                                Mode = ChoiceMode.Interrupt,
                                Cancelable = false,
                                CancelLabel = null
                            };
                            foreach (Card w in weapons) wp.Add(w.Name, w);
                            int wi = Choose(wp);
                            if (wi >= 0 && wi < wp.Options.Count) weapon = (Card)wp.Options[wi].Tag;
                        }
                        weapon.Exhausted = true;
                        AttackBoost += 3;
                        return true;
                    })) { }
            OfferInterruptCard("09037", "능숙한 일격",
                "공격력 +2를 얻을까요?", () => { AttackBoost += 2; return true; });
            if (HeroDef.Code == "10001a")
            {
                OfferInterruptCard("10003", "헐크 스매시",
                    "공격력 +10을 얻을까요? ([physical]만으로 지불하면 압살)",
                    pay =>
                    {
                        AttackBoost += 10;
                        bool allPhysical = pay != null && !pay.Cancelled && pay.Used.Count > 0 && pay.Used.All(o => o.Type == "physical" || o.Type == "wild");   // RRG Wild Resource(p.48): 만능은 지불할 때 육체로 지정할 수 있다
                        if (allPhysical)
                        {
                            AttackBoostOverkill = true;
                            Say("헐크 스매시: [physical] 자원만으로 지불해 압살을 얻습니다!");
                        }
                        return true;
                    });
            }
            // 팀워크 — 동료의 공격력을 더한다. 장수 제한이 없어 여러 장을 각각 쓸 수 있다.
            while (!GameEnded)
            {
                Card tw = Hand.FirstOrDefault(c => c.Def.Code == "06032");
                if (tw == null) break;
                // 구간8 — 공격 경로도 비용을 검사·지불한다(저지 경로와 통일).
                if (!CanAfford(ComputeCost(tw.Def), tw)) break;
                var allies = Play.Where(c => c.Def.Kind == CardType.Ally && !c.Exhausted).ToList();
                if (allies.Count == 0) break;
                {
                    var p = new ChoicePrompt
                    {
                        Title = "팀워크",
                        Message = "소진할 동료를 골라 이번 기본 행동에 그 동료의 공격력을 더할까요?",
                        PreviewCode = "06032",
                        Mode = ChoiceMode.Interrupt,
                        CancelLabel = "넘어간다"
                    };
                    foreach (Card a in allies) p.Add($"{a.Name} (공격 {AllyAtk(a)})", a);
                    int i = Choose(p);
                    if (i < 0 || i >= p.Options.Count || !Hand.Contains(tw)) break;
                    Card ally = (Card)p.Options[i].Tag;
                    int twCost = ComputeCost(tw.Def);
                    if (twCost > 0 && !MtsPayAndDiscard(tw, "팀워크", twCost)) break;
                    if (twCost <= 0 && Hand.Contains(tw)) { ConsumeOneShotDiscounts(tw); DiscardFromHand(tw); }
                    ally.Exhausted = true;
                    AttackBoost += AllyAtk(ally);
                    _teamworkAlly = ally;
                    Say($"팀워크: {ally.Name}의 공격력을 더합니다 (+{AllyAtk(ally)}).");
                }
            }
        }

        private bool OfferInterruptCard(string code, string title, string message, Func<bool> effect)
            => OfferInterruptCard(code, title, message, _ => effect());

        /// <summary>난입 카드를 제안한다. 실제로 냈으면 true(거절·낼 수 없으면 false).</summary>
        private bool OfferInterruptCard(string code, string title, string message, Func<PaymentResult, bool> effect)
        {
            Card c = Hand.FirstOrDefault(x => x.Def.Code == code);
            if (c == null) return false;
            int cost = ComputeCost(c.Def);
            if (!CanAfford(cost, c)) return false;
            var p = new ChoicePrompt
            {
                Title = title,
                Message = message,
                PreviewCode = code,
                Mode = ChoiceMode.Interrupt,
                CancelLabel = "넘어간다"
            };
            p.Add("사용한다", c, c.Name + " (손패)");
            if (Choose(p) != 0) return false;
            if (!Hand.Contains(c)) return false;
            PaymentResult pay = null;
            if (cost > 0)
            {
                var req = new PaymentRequest
                {
                    Title = title,
                    CardKo = c.Def.Ko,
                    Message = $"비용 {Josa.Eul(cost)} 지불하세요.",
                    Card = c.Def,
                    PlayingCard = c,
                    Cost = cost
                };
                req.Options.AddRange(BuildPaymentOptions(c));
                pay = Pay(req);
                if (pay == null || pay.Cancelled) return false;
                ApplyPayment(pay, cost, c);
            }
            else ConsumeOneShotDiscounts(c);   // 큰 변경 — 비용 0 난입도 일회성 할인 소모(잔존 근사 29)
            DiscardFromHand(c);
            if (pay != null) W6OnEventPayment(c, pay);   // 정리2 묶음2 C13 — 방어 에너지(32018·38017) 등 결제 반응
            Wave2OnAspectCardPlayed(c);   // v3.13.9 — 스파이더우먼 '초인적 민첩'(난입 성향 카드 포함)
            // 전수 재검사 — 난입 이벤트도 09030 주문 무효화·09027 신체적 피로를 탄다.
            if (Wave1BEventPlayedSideEffects(c)) return true;
            if (!effect(pay))
            {
                Say($"{title}: 효과를 적용하지 못했습니다.");
                return true;
            }
            Say($"{title} 발동!");
            Ui.Animate(AnimKind.Banner, null, title + "!");
            return true;
        }

        /// <summary>준비 카드를 플레이한 뒤 나타샤 로마노프의 '임무 준비' — 카드 1장 (페이즈당 1회).</summary>
        public void OnPreparationPlayed(Card prep)
        {
            if (prep == null || AlterDef == null || AlterDef.Code != "08001b") return;
            // v3.13.3 — 임무 준비는 <b>일상 반응</b>이다. 히어로 형태에서는 발동하지 않는다.
            if (Form != Form.AlterEgo) return;
            // v3.15.18 — Limit once per 공용 게이트로 이관(RRG p.26-27). 원문은 단계당 1회인데
            //   옛 MissionPrepUsed 는 라운드 끝에서만 풀려 사실상 라운드당 1회였다. 쓰기는 골든·테스트 호환용으로만 남긴다.
            if (!LimitUsage.CanUse(Cards.LimitRegistry.ForAbility("08001b", "mission-prep"), Identity, Active)) return;
            // 원문은 선택 반응(Response)이다 — 자동 발동하면 단계당 1회 한도를 원치 않게 소모한다.
            var p = new ChoicePrompt
            {
                Title = "임무 준비",
                Message = "준비 카드를 플레이했습니다. 카드 1장을 뽑을까요? (단계당 1회)",
                PreviewCode = "08001b",
                CancelLabel = "넘어간다"
            };
            p.Add("카드 1장을 뽑는다");
            if (Choose(p) != 0) return;
            LimitUsage.TryConsume(Cards.LimitRegistry.ForAbility("08001b", "mission-prep"), Identity, Active);
            MissionPrepUsed = true;
            Say("임무 준비: 준비 카드를 플레이해 카드 1장을 뽑습니다.");
            DrawToHand(1);
        }

        /// <summary>형태를 바꾼 뒤 버려지는 카드 — 무한한 분노.</summary>
        public void OnFormChanged()
        {
            foreach (Card c in Play.Where(x => x.Def.Code == "10009").ToList())
            {
                DiscardFromPlay(c, "형태 변경");
                Say("무한한 분노: 형태를 바꿔 버려집니다.");
            }
            MtsOnFormChangedResponses();   // v3.0 모의(--> 21017) · 결전 준비(21022)
            Wave4OnFormChanged();          // v3.1 워 머신 장전 · 비전 밀집 반응
            W6OnFormChanged();             // v3.9 콜로서스 강철 피부·화가 지망생 / 결전 준비·인내
            W101AfterFormChanged(Active);  // Wave 10 — 비밀 기지(56043) 일상 반응: 형태 변경 뒤 강인함
        }

        /// <summary>형태를 바꾼 뒤의 반응 — 투지(21017, 손패) · 결전 준비(21022, 업그레이드).</summary>
        public void MtsOnFormChangedResponses()
        {
            if (GameEnded) return;
            // 결전 준비 — 히어로 반응이라 히어로 형태로 바꾼 뒤에만, 본문이 무효면 발동하지 않는다.
            Card rtr = Play.FirstOrDefault(c => c.Def.Code == "21022" && !IsTextBlanked(c));
            // v3.6 — 24027 추가 비용을 낼 수 없으면 준비 선택 자체를 보여 주지 않는다.
            if (rtr != null && Form == Form.Hero && Identity != null && Identity.Exhausted && ReadyOptionAllowed(Identity))   // 구간19 P3 — 소진일 때만(재판 32051과 동일)
            {
                var p = new ChoicePrompt
                {
                    Title = "결전 준비",
                    Message = "형태를 바꿨습니다. 결전 준비를 버리고 히어로를 준비시길까요?",
                    PreviewCode = "21022",
                    CancelLabel = "넘어간다"
                };
                p.Add("버리고 준비한다");
                if (Choose(p) == 0)
                {
                    DiscardFromPlay(rtr, "결전 준비");
                    TryReady(Identity, "결전 준비");   // v3.6 — 24027 추가 비용도 이 경로로
                    Say("결전 준비: 히어로를 준비시킵니다.");
                    Ui.Refresh();
                }
            }
            // 투지 — 손에서 내어 이번 라운드 저지/공격/방어 +1.
            Card moxie = Hand.FirstOrDefault(c => c.Def.Code == "21017");
            if (moxie != null && Form == Form.Hero)
            {
                var p = new ChoicePrompt
                {
                    Title = "투지",
                    Message = "형태를 바꿨습니다. 투지를 내어 이번 라운드 저지 +1, 공격 +1, 방어 +1을 얻을까요?",
                    PreviewCode = "21017",
                    CancelLabel = "넘어간다"
                };
                p.Add("낸다 (비용 " + ComputeCost(moxie.Def) + ")");
                if (Choose(p) == 0 && MtsPayAndDiscard(moxie, "투지"))
                {
                    Identity.TempAtk += 1;
                    Identity.TempThw += 1;
                    Identity.TempDef += 1;
                    Say("투지: 이번 라운드 저지 +1, 공격 +1, 방어 +1");
                    Ui.Animate(AnimKind.Banner, null, "투지!");
                    Ui.Refresh();
                }
            }
        }

        // v3.15.21 — 공격 해결 공용 경로(StrikeAndRetaliate)에서 이미 제시한 야른비외른·
        //   전투의 분노를 이벤트 종료 시점에 또 제시하지 않기 위한 기록.
        //   공격 이벤트를 낼 때(PlayerActions) 비우고, 이벤트 종료 반응 뒤에도 비운다.
        internal readonly HashSet<Card> HeroStrikeJarnOffered = new HashSet<Card>();
        internal bool HeroStrikeFuryOffered;
        // 전수조사 구간9 — 도발(07035) 반응을 공격 능력 공용 경로에서 이미
        // 제시했으면 이벤트 종료 시점에 또 제시하지 않기 위한 기록.
        internal bool CrewTauntOfferedThisEvent;

        /// <summary>
        /// v3.15.21 — 히어로 공격 하나가 해결된 직후의 반응(야른비외른 · 전투의 분노).
        /// StrikeAndRetaliate(기본 공격·공격 이벤트·공격 능력 공용 경로)와 와칸다 포에버!
        /// Special (attack) 단계가 공격마다 부른다. 개별 공격이 나뉜 이벤트에서는 공격과
        /// 공격 사이에, 동시 공격 이벤트에서는 대상마다 제시된다.
        /// </summary>
        public void Wave1BAfterHeroStrike(Card target, bool minionDefeated)
        {
            if (GameEnded || target == null) return;
            HeroStrikeJarnOffered.Add(target);
            // 전수조사 구간9 — 도발(07035)은 기본 공격·공격 이벤트만이 아니라
            // (attack) 능력으로 파일드라이버를 공격한 뒤에도 제시한다.
            if (OfferCrewTauntsResponse(new List<Card> { target }))
                CrewTauntOfferedThisEvent = true;
            if (GameEnded) return;
            // 구간44 P3 — 황금마(45090)·금속 날개(45091): "After you attack"라
            // 기본 공격·[[공격]] 이벤트만이 아니라 (attack) 라벨 능력으로
            // 공격한 뒤에도 제시한다. 이 공용 경로가 그 전부를 지난다.
            W83HorseWingOfferedThisEvent.Add(target);
            W83OfferHorseWing(target);
            if (GameEnded) return;
            OfferJarnbjorn(target);
            if (GameEnded || !minionDefeated) return;
            if (OfferBattleFury()) HeroStrikeFuryOffered = true;
        }

        /// <summary>히어로가 적을 공격한 뒤의 v1.8.0 반응 — 야른비외른 · 전투의 분노.</summary>
        public void OfferWave1BAfterHeroAttack(Card target, bool minionDefeated, List<Card> attackedEnemies = null,
            bool skipJarnAndFury = false)
        {
            if (GameEnded) return;
            // 도발(07035) 반응 — 히어로가 파일드라이버를 공격한 뒤 [physical][physical]로 버린다.
            // 공용 공격 경로(Wave1BAfterHeroStrike)에서 이미 제시했으면 중복 제시하지 않는다.
            if (!skipJarnAndFury && !CrewTauntOfferedThisEvent)
                OfferCrewTauntsResponse(attackedEnemies != null && attackedEnemies.Count > 0
                    ? attackedEnemies
                    : (target != null ? new List<Card> { target } : null));
            if (GameEnded || skipJarnAndFury) return;
            // RRG Appendix IV FAQ(06019): 공격 이벤트가 여러 적에게 피해를 주면 각 적이
            //   공격받은 것으로 쳐 야른비외른을 적마다 발동할 수 있다.
            //   공용 경로에서 이미 제시한 적은 건너뛴다(DealDamage로만 피해를 준 적만 여기서 제시).
            if (attackedEnemies != null && attackedEnemies.Count > 0)
            {
                foreach (Card attacked in attackedEnemies)
                {
                    if (GameEnded) return;
                    if (!HeroStrikeJarnOffered.Contains(attacked)) OfferJarnbjorn(attacked);
                }
            }
            else if (!HeroStrikeJarnOffered.Contains(target)) OfferJarnbjorn(target);
            if (!minionDefeated || HeroStrikeFuryOffered) return;
            OfferBattleFury();
        }

        /// <summary>전투의 분노(06018·35015) — 히어로가 공격해 하수인을 격파한 뒤 제시. 제시했으면 true.</summary>
        public bool OfferBattleFury()
        {
            if (GameEnded) return false;
            Card fury = Play.FirstOrDefault(c => (c.Def.Code == "06018" || c.Def.Code == "35015") && !IsTextBlanked(c));
            if (fury == null) return false;
            var p2 = new ChoicePrompt
            {
                Title = "전투의 분노",
                Message = "하수인을 격파했습니다. 전투의 분노를 버리고 피해 1점을 받아 히어로를 준비시킬까요?",
                PreviewCode = "06018",
                CancelLabel = "넘어간다"
            };
            p2.Add("사용한다 — 피해 1, 준비");
            if (Choose(p2) != 0) return true;
            // 피해 비용 판정 — 강인함이 피해를 막아도(강인함 상태 카드가 버려져도)
            //   피해 1점 비용을 지불한 것으로 인정한다(2026-12-15 오상님 결정).
            // 구간8 — 다른 카드로 피해를 방지하면 비용 미지불이라 준비되지 않는다(FAQ 160).
            bool hadTough = Identity != null && Identity.Tough;
            int furyReal = DealDamage(Identity, 1, false, "전투의 분노");
            if (GameEnded) return true;
            bool furyPaid = furyReal > 0 || (hadTough && Identity != null && !Identity.Tough);
            if (!furyPaid)
            {
                Say("전투의 분노: 피해가 방지되어 비용을 지불하지 못했습니다. 준비되지 않습니다.");
                Ui.Refresh();
                return true;
            }
            DiscardFromPlay(fury, "전투의 분노");
            TryReady(Identity, "전투의 분노");   // 웨이브6 검수 — 준비 금지 우회 방지
            Say("전투의 분노: 히어로 준비!");
            Ui.Animate(AnimKind.Banner, null, "준비!");
            Ui.Refresh();
            return true;
        }

        /// <summary>v3.12.1 — 야른비외른(06019): 히어로의 공격 뒤(기본 공격·공격 이벤트 모두) 피해 2.</summary>
        public void OfferJarnbjorn(Card target)
        {
            if (GameEnded) return;
            Card jarn = Play.FirstOrDefault(c => c.Def.Code == "06019" && !IsTextBlanked(c));   // 구간8 — 본문 무효 검사
            if (jarn == null) return;
            var phys = BuildPaymentOptions(null).Where(o => o.Type == "physical" || o.Type == "wild").ToList();
            if (phys.Count == 0) return;
            if (!Enemies.Any()) return;
            var p = new ChoicePrompt
            {
                Title = "야른비외른",
                Message = (target != null ? Josa.Eul(target.Name) + " 공격했습니다. " : "") +
                    "적 하나에게 피해 2점을 더 줄까요? ([physical] 자원 1개 소비)",
                PreviewCode = "06019",
                Mode = ChoiceMode.Interrupt,
                CancelLabel = "넘어간다"
            };
            p.Add("사용한다 — 피해 2", jarn, jarn.Name);
            if (Choose(p) != 0) return;
            // 피해 효과라 경호에 막히지 않고, 대상은 사용을 정한 뒤에 고른다.
            Card pick = target != null && Enemies.Contains(target) && Enemies.Count() == 1
                ? target
                : PickEnemy("야른비외른 — 피해를 줄 적", true, true, true);
            if (pick == null) return;
            var req = new PaymentRequest
            {
                Title = "야른비외른", CardKo = jarn.Def.Ko, Message = "[physical] 자원 1개를 소비합니다.",
                Card = jarn.Def, Cost = 1, RequireMix = "p", CancelLabel = "취소"
            };
            req.Options.AddRange(phys);
            PaymentResult pay = Pay(req);
            if (pay == null || pay.Cancelled || !PaymentMeets(req, pay)) return;
            ApplyPayment(pay, 1);
            // v3.14.3 — 야른비외른은 소진이 아니라 [physical] 자원을 낼 때마다 쓸 수 있다(공격마다).
            Say("야른비외른: 피해 2");
            DealDamage(pick, 2, false, "야른비외른", true);
        }

        /// <summary>
        /// v3.12.1 — 초인적 힘(01028) 강제 반응: 쉬헐크가 공격한 뒤 반드시 이 카드를 버리고 공격한 적을 기절시킨다.
        /// (선택이 아니다 — 대상이 이미 기절이어도 버려야 한다. 공격 이벤트로도 발동한다.)
        /// </summary>
        public void Wave1BForcedSuperhumanStrength(Card target, List<Card> attacked = null)
        {
            if (GameEnded) return;
            // 코어 재검사 — 초인적 힘 여러 장이 플레이에 있으면 각 장의 강제 반응이 모두 발동해
            // 전부 버려진다(한 장만 버리고 나머지가 남으면 안 된다).
            // 구간1 재검수 — 각 장이 따로 발동하므로, 다중 대상 공격이면 장마다
            // 공격받은 적 중 기절시킬 적을 고른다(마지막 대상만 기절시키던 구멍).
            var rages = Play.Where(c => c.Def.Code == "01028" && !IsTextBlanked(c)).ToList();
            if (rages.Count == 0) return;
            var candidates = (attacked != null && attacked.Count > 0 ? attacked : new List<Card> { target })
                .Where(t => t != null && Enemies.Contains(t)).Distinct().ToList();
            var stunnedNames = new List<string>();
            foreach (Card rage in rages)
            {
                DiscardFromPlay(rage, "초인적 힘");
                Card pick = candidates.Count == 1 ? candidates[0] : null;
                if (candidates.Count > 1)
                {
                    var p = new ChoicePrompt
                    {
                        Title = "초인적 힘",
                        Message = "강제 반응: 공격받은 적 중 기절시킬 적을 고르세요.",
                        PreviewCode = "01028",
                        Mode = ChoiceMode.TargetEnemy,
                        Cancelable = false
                    };
                    foreach (Card t in candidates) p.Add(t.Name, t);
                    int i = Choose(p);
                    pick = i >= 0 && i < p.Options.Count ? (Card)p.Options[i].Tag : candidates[0];
                }
                if (pick != null)
                {
                    if (pick.Stunned) Say($"초인적 힘: {Josa.Eun(pick.Name)} 이미 기절 상태입니다.");
                    else { AddStatus(pick, Status.Stunned, "기절"); stunnedNames.Add(pick.Name); }
                }
            }
            Say("초인적 힘: 강제 반응 — 카드를 버립니다.");
            string stunnedName = stunnedNames.Count > 0 ? string.Join(", ", stunnedNames) : null;
            // v3.12.1 — 강제 반응은 선택지 없이 발동한다. 플레이어에게는 결과만 알리는 확인창 하나를 보여 준다.
            var notice = new ChoicePrompt
            {
                Title = "초인적 힘",
                Message = "강제 반응: 쉬헐크가 공격한 뒤, 초인적 힘을 버리고 공격한 적을 기절시킵니다.\n\n" +
                    (stunnedName != null
                        ? $"→ 초인적 힘을 버리고 {Josa.Eul(stunnedName)} 기절시켰습니다."
                        : "→ 초인적 힘을 버렸습니다." + (target != null ? $" ({Josa.Eun(target.Name)} 기절 상태가 아닙니다)" : "")),
                PreviewCode = "01028",
                Mode = ChoiceMode.Dialog,
                Cancelable = false,
                CancelLabel = null
            };
            notice.Add("확인");
            Choose(notice);
            Ui.Refresh();
        }

        /// <summary>v3.12.1 — 공격 이벤트 해결 뒤의 반응(공격한 적 기준).</summary>
        public void Wave1BAfterHeroAttackEvent(Card ev)
        {
            if (GameEnded) return;
            Card target = LastAttackEventTarget;
            LastAttackEventTarget = null;
            var attacked = new List<Card>(LastAttackEventTargets);
            LastAttackEventTargets.Clear();
            if (attacked.Count == 0 && target != null) attacked.Add(target);
            Wave1BForcedSuperhumanStrength(target, attacked);
            if (GameEnded) return;
            // v3.14.3 — 공격 이벤트로 적을 격파해도 '공격 뒤' 반응(야른비외른 · 전투의 분노)이 열린다.
            //   다중 대상이면 마지막 대상이 아니라 공격한 적 중 하나라도 격파됐는지 본다.
            bool minionDefeated = attacked.Any(t => t != null && t.Def != null &&
                t.Def.Kind == CardType.Minion && !Minions.Contains(t));
            OfferWave1BAfterHeroAttack(target, minionDefeated, attacked);
            HeroStrikeJarnOffered.Clear();
            HeroStrikeFuryOffered = false;
            CrewTauntOfferedThisEvent = false;
            // v3.14.3 — 적을 추적하다(06013): 공격 이벤트로 적을 격파한 뒤에도 위협 2 제거 창을 연다.
            if (!GameEnded && attacked.Any(t => t != null && !Enemies.Contains(t))) V38OfferPursuit();
        }

        /// <summary>방어 후 피해를 받지 않았을 때 — 침착함.</summary>
        public void OfferWave1BUnflappable()
        {
            // 웨이브6 로그 검수 — 본문 무효면 발동하지 않고, 여러 장이면 각각 제시한다.
            foreach (Card uf in Play.Where(c => (c.Def.Code == "09020" || c.Def.Code == "38013") && !c.Exhausted && !IsTextBlanked(c)).ToList())
            {
                var p = new ChoicePrompt
                {
                    Title = "침착함",
                    Message = "방어에 성공했습니다. 침착함을 소진해 카드 1장을 뽑을까요?",
                    PreviewCode = uf.Def.Code,
                    CancelLabel = "넘어간다"
                };
                p.Add("사용한다 — 카드 1장");
                if (Choose(p) != 0) continue;
                uf.Exhausted = true;
                DrawToHand(1);
                Say("침착함: 카드 1장");
            }
        }

        /// <summary>v3.14.3 — 09027 신체적 피로: 다음 이벤트를 플레이한 뒤 의무 카드를 버린다.</summary>
        public void Wave1BAfterEventObligation()
        {
            Card ob = Active != null ? Active.Wave1BPendingObligation : null;
            if (ob == null) return;
            Active.Wave1BPendingObligation = null;
            if (Play.Contains(ob)) DiscardFromPlay(ob, "신체적 피로");
            else if (ob.Zone != Zone.Removed)
            {
                ob.Zone = Zone.EncounterDiscard;
                EncounterDiscard.Add(ob);
            }
            Say("신체적 피로: 이벤트를 플레이해 의무 카드를 버립니다.");
            Ui.Refresh();
        }

        /// <summary>공격이 끝나면 난입 보정을 거둔다.</summary>
        public void ClearAttackBoost()
        {
            AttackBoost = 0;
            AttackBoostOverkill = false;
            _teamworkAlly = null;
        }

        /// <summary>피해를 받으려 할 때의 v1.8.0 난입 — 남은 피해를 돌려준다.</summary>
        public int OfferWave1BPrevention(int amount)
        {
            if (amount <= 0 || GameEnded) return amount;
            var box = new int[] { amount };
            // v3.15.17 — 항목 I: 피해 방지 난입을 공용 큐로 해결한다(RRG p.5 2단계 Interrupt).
            //   옛 직접 RunReactions와 같은 창(난입! · 여러 장 한 번에 고르기, 1장이면 그 카드 창).
            ResolveOffersViaQueue(Wave1BDamagePreventionOffers(box, Identity), "피해를 받으려 할 때",
                TriggerKind.Interrupt, StageLabel + " 난입!",
                () => $"피해 {box[0]}점을 받으려 합니다. 쓸 난입 카드를 고르세요.");
            return box[0];
        }

        /// <summary>Wave 1B 방지 카드의 반응 목록 — 방어 태세 · 경고 · v1.9.3 사이드 스텝·마법 방패 (v1.8.6).</summary>
        public List<ReactionOffer> Wave1BDamagePreventionOffers(int[] box, Card target = null)
        {
            var list = new List<ReactionOffer>();

            // 방어 태세 (08032) — 피해 3 방지
            list.Add(new ReactionOffer
            {
                Name = "방어 태세",
                Label = "피해 3 방지",
                Detail = "방어 태세 (필드)",
                Code = "08032",
                Title = "방어 태세",
                MessageOf = () => $"피해 {box[0]}점을 받으려 합니다. 방어 태세를 버리고 3점을 방지할까요?",
                Available = () => !GameEnded && Form == Form.Hero && box[0] > 0 && Play.Any(c => c.Def.Code == "08032" && !IsTextBlanked(c)),   // 구간10 재검수   // Hero Interrupt
                Use = () =>
                {
                    return TriggerPreparation("08032", "방어 태세", () =>
                    {
                        box[0] = Math.Max(0, box[0] - 3);
                        Say($"방어 태세: 피해 3 방지 (남은 피해 {box[0]})");
                    });
                }
            });

            // 경고 (09021) — 피해 1 감소.
            // v3.15.22 항목 18 — 원문 "When a hero would take any amount of damage"라
            //   피해 받는 플레이어만이 아니라 전 플레이어 손패에서 쓸 수 있다.
            //   비용·버리기는 카드 소유 플레이어 기준으로 처리한다.
            list.Add(new ReactionOffer
            {
                Name = "경고",
                Label = "피해 1 감소",
                Detail = "경고 (손패)",
                Code = "09021",
                Title = "경고",
                MessageOf = () =>
                {
                    Card w = FindInterruptHandCard("09021", false, out PlayerState owner);
                    string who = w != null && owner != null && owner != Active
                        ? $" ({owner.Label}의 경고)" : "";
                    return $"피해 {box[0]}점을 1 줄일까요?{who}";
                },
                Available = () =>
                {
                    if (GameEnded || box[0] <= 0) return false;
                    return FindInterruptHandCard("09021", false, out _) != null;
                },
                Use = () =>
                {
                    Card warn = FindInterruptHandCard("09021", false, out PlayerState owner);
                    if (warn == null) return false;
                    using (As(owner))
                    {
                        int cost = ComputeCost(warn.Def);
                        if (!PayThenDiscard(warn, "경고", cost)) return false;
                    }
                    box[0] = Math.Max(0, box[0] - 1);
                    Say($"경고: 피해 1 감소 (남은 {box[0]})");
                    return true;
                }
            });

            // v1.9.3 — 사이드 스텝(14015) · 마법 방패(15008)
            list.AddRange(V193DamagePreventionOffers(box, target ?? Identity));

            return list;
        }

        /// <summary>
        /// 방어 중 방어력 보정 난입 — 전문 방어(03033) · 필사의 방어(09015)를 한 창에 모아 보여 준다(v1.8.6).
        /// 총 방어력을 돌려준다.
        /// </summary>
        public int OfferDefenseBoosts(int defense, bool defenseIsAtk = false)
        {
            defense += W116HeroBasicPowerBonus("방어");   // Wave 11 구간 F — 엘렉트라 악당 부스트 뒤집기(1회 가드 내장)
            DesperateDefenseUsed = false;
            V192NoDamageStun = false;   // 14014 — 이번 방어에서 쓴 경우에만 다시 세운다
            var box = new int[] { defense };
            var offers = new List<ReactionOffer>();

            // 전문 방어 (03033) — 방어력 +3
            offers.Add(new ReactionOffer
            {
                Name = "전문 방어",
                Label = "방어력 +3",
                Detail = "전문 방어 (손패)",
                Code = "03033",
                Title = "전문 방어",
                MessageOf = () => $"방어력 +3을 얻어 피해를 줄일까요? (방어력 {box[0]} → {box[0] + 3})",
                Available = () => !GameEnded && HandLikeCards().Any(c => c.Def.Code == "03033"),
                Use = () =>
                {
                    Card ed = HandLikeCards().FirstOrDefault(c => c.Def.Code == "03033");
                    if (ed == null) return false;
                    DiscardFromHand(ed);
                    RecordExpertDefenseUse(ed);   // 정리3 항목13 — 간접 전환 시 되돌리기 기록
                    box[0] += 3;
                    Say($"전문 방어: 이번 방어의 방어력 +3 (총 {box[0]})");
                    // v3.15.19 — [[방어]] 이벤트를 플레이했으므로 형태 유전(05001a) 반응을 제시한다.
                    OfferMorphogenetics(ed);
                    return true;
                }
            });

            // 필사의 방어 (09015) — 방어력 +2, 피해를 받지 않으면 준비
            offers.Add(new ReactionOffer
            {
                Name = "필사의 방어",
                Label = "방어력 +2",
                Detail = "필사의 방어 (손패)",
                Code = "09015",
                Title = "필사의 방어",
                MessageOf = () => $"방어력 +2를 얻을까요? (방어력 {box[0]} → {box[0] + 2})",
                Available = () =>
                {
                    if (GameEnded) return false;
                    Card dd = HandLikeCards().FirstOrDefault(c => c.Def.Code == "09015");
                    return dd != null && CanAfford(ComputeCost(dd.Def));
                },
                Use = () =>
                {
                    Card dd = HandLikeCards().FirstOrDefault(c => c.Def.Code == "09015");
                    if (dd == null) return false;
                    int cost = ComputeCost(dd.Def);
                    if (!PayThenDiscard(dd, "필사의 방어", cost)) return false;
                    DesperateDefenseUsed = true;
                    box[0] += 2;
                    Say($"필사의 방어: 방어력 +2 (총 {box[0]})");
                    return true;
                }
            });

            // v1.9.2 — 물러서지 않는다(14014): 방어 +2, 피해를 받지 않으면 공격한 적을 기절
            offers.Add(new ReactionOffer
            {
                Name = "물러서지 않는다",
                Label = "방어력 +2 (피해 0이면 적 기절)",
                Detail = "물러서지 않는다 (손패)",
                Code = "14014",
                Title = "물러서지 않는다",
                MessageOf = () => $"방어력 +2를 얻을까요? (방어력 {box[0]} → {box[0] + 2})",
                Available = () =>
                {
                    if (GameEnded) return false;
                    Card nb = HandLikeCards().FirstOrDefault(c => c.Def.Code == "14014");
                    return nb != null && CanAfford(ComputeCost(nb.Def));
                },
                Use = () =>
                {
                    Card nb = HandLikeCards().FirstOrDefault(c => c.Def.Code == "14014");
                    if (nb == null) return false;
                    int cost = ComputeCost(nb.Def);
                    if (!PayThenDiscard(nb, "물러서지 않는다", cost)) return false;
                    box[0] += 2;
                    V192NoDamageStun = true;
                    Say($"물러서지 않는다: 방어력 +2 (총 {box[0]})");
                    return true;
                }
            });

            // 나이트크롤러 검수 — 되받아치기(48018): 방어할 때 방어 +2,
            // 이 공격으로 피해를 받지 않으면 공격한 적에게 피해 3(실제 피해 확정 뒤 해결).
            offers.Add(new ReactionOffer
            {
                Name = "되받아치기",
                Label = "방어력 +2 (피해 0이면 적에게 피해 3)",
                Detail = "되받아치기 (손패)",
                Code = "48018",
                Title = "되받아치기",
                MessageOf = () => $"방어력 +2를 얻을까요? (방어력 {box[0]} → {box[0] + 2}) 피해를 받지 않으면 공격한 적에게 피해 3점을 줍니다.",
                Available = () =>
                {
                    if (GameEnded || Form != Form.Hero) return false;
                    Card rp = HandLikeCards().FirstOrDefault(c => c.Def.Code == "48018");
                    return rp != null && CanAfford(ComputeCost(rp.Def));
                },
                Use = () =>
                {
                    Card rp = HandLikeCards().FirstOrDefault(c => c.Def.Code == "48018");
                    if (rp == null) return false;
                    if (!PayThenDiscard(rp, "되받아치기", ComputeCost(rp.Def))) return false;
                    box[0] += 2;
                    W84RiposteAttacker = V38LastAttacker;
                    Say($"되받아치기: 방어력 +2 (총 {box[0]})");
                    return true;
                }
            });

            // v2.7 — 갤럭시의 수배자들: 덩굴 방패(16010) · 필사의 방어(16013).
            GmwAddDefenseOffers(offers, box);
            offers.AddRange(W5FDefenseOffers(box));   // v3.4 스피드 메탈 합금
            W65AddDefenseOffers(offers, box);         // v3.14 타고난 민첩함 · 유도 스킬 · 오늘은 안 돼!
            W96AddDefenseOffers(offers, box);         // Wave 9 — 거미 반사신경(52012)
            MtsAddDefenseOffers(offers, box, defenseIsAtk);         // 구간19 E5 — 펄서 실드(21009)는 방어 선언 뒤에만

            // v1.9.9 — 방어력 보정은 난입 타이밍 — `난입!` 창에서 여러 장을 한 번에 고를 수 있다.
            // v3.15.17 — 항목 I: 공용 큐로 해결한다(RRG p.5 2단계 Interrupt — 전문 방어·필사의
            //   방어·물러서지 않는다·덩굴 방패·스피드 메탈 합금·타고난 민첩함 등 원문이 모두 Interrupt).
            //   옛 직접 RunReactions(interrupt=true)와 같은 창·같은 다중 선택. DesperateDefenseUsed
            //   플래그는 Use 안에서 그대로 세운다.
            ResolveOffersViaQueue(offers, "방어할 때", TriggerKind.Interrupt, StageLabel + " 난입!");
            return box[0];
        }

        /// <summary>
        /// 웨이브2 확인 필요 44 — 물러서지 않는다(14014)만 따로 제시한다.
        /// 최선의 방어…(25020)·방패 여전사(25011)처럼 히어로가 방어자로 선언되지만
        /// OfferDefenseBoosts를 거치지 않는 특수 방어 모드에서도 "공격에 방어할 때"라 제시한다.
        /// (방어자 선언 없이 피해만 방지하는 모드는 방어한 것이 아니라 제시하지 않는다.)
        /// </summary>
        public int OfferNeverBackDownOnly(int defense)
        {
            V192NoDamageStun = false;
            Card nb = HandLikeCards().FirstOrDefault(c => c.Def.Code == "14014");
            if (GameEnded || nb == null || !CanAfford(ComputeCost(nb.Def))) return defense;
            var box = new int[] { defense };
            ResolveSingleOfferViaQueue(new ReactionOffer
            {
                Name = "물러서지 않는다",
                Label = "방어력 +2 (피해 0이면 적 기절)",
                Detail = "물러서지 않는다 (손패)",
                Card = nb,
                Code = "14014",
                Title = "물러서지 않는다",
                Message = $"방어력 +2를 얻을까요? (방어력 {defense} → {defense + 2})",
                Available = () =>
                {
                    Card card = HandLikeCards().FirstOrDefault(c => c.Def.Code == "14014");
                    return !GameEnded && card != null && CanAfford(ComputeCost(card.Def));
                },
                Use = () =>
                {
                    Card card = HandLikeCards().FirstOrDefault(c => c.Def.Code == "14014");
                    if (card == null) return false;
                    if (!PayThenDiscard(card, "물러서지 않는다", ComputeCost(card.Def))) return false;
                    box[0] += 2;
                    V192NoDamageStun = true;
                    Say($"물러서지 않는다: 방어력 +2 (총 {box[0]})");
                    return true;
                }
            }, "방어할 때", TriggerKind.Interrupt);
            return box[0];
        }

        /// <summary>물러서지 않는다 후처리 — 실제 피해 0이면 공격한 적 기절(플래그는 항상 거둔다).</summary>
        public void ResolveNeverBackDownStun(Card src, int actualTaken)
        {
            if (!V192NoDamageStun) return;
            V192NoDamageStun = false;
            if (actualTaken <= 0 && !GameEnded && src != null && Enemies.Contains(src))
            {
                AddStatus(src, Status.Stunned, "기절");
                Say("물러서지 않는다: 피해를 받지 않아 공격한 적이 기절합니다.");
            }
        }

        /// <summary>필사의 방어(09015) 후처리 — 피해를 받지 않았으면 히어로를 준비한다.
        /// 구간10 재검수 — 기본 방어뿐 아니라 방어자로 선언되는 특수 방어 모드에서도
        /// OfferDefenseBoosts를 거쳤다면 같은 후처리를 해야 한다(플래그는 항상 거둔다).</summary>
        public void ResolveDesperateDefenseReady(int actualTaken)
        {
            if (!DesperateDefenseUsed) return;
            DesperateDefenseUsed = false;
            if (actualTaken <= 0 && !GameEnded && Identity != null && Identity.Exhausted)
            {
                TryReady(Identity, "필사의 방어");
                Say("필사의 방어: 피해를 받지 않아 히어로가 준비됩니다.");
            }
        }

        /// <summary>방어력 보정 난입 — 예전 이름(호환용).</summary>
        public int OfferWave1BDefenseBoost(int defense)
        {
            return OfferDefenseBoosts(defense);
        }

        /// <summary>적의 공격으로 피해를 받은 뒤 — 반격 · "그 값 치를 거야!" (v1.8.6 — 한 창에 모아 보여 준다).</summary>
        public void AfterWave1BEnemyAttack(Card attacker, int damage, bool heroForm, int actualTaken = -1)
        {
            if (GameEnded || damage <= 0 || attacker == null) return;
            // 전수 재검사 — 10016은 "damage you took"라 강인함·방지로 줄어든 뒤의
            //   실제 피해 기준이다(동료가 방어했으면 0). 호출부가 실제값을 넘긴다.
            int taken = actualTaken >= 0 ? actualTaken : damage;
            var offers = new List<ReactionOffer>();

            // 반격 (08030) — 같은 양의 피해를 돌려준다
            offers.Add(new ReactionOffer
            {
                Name = "반격",
                Label = "같은 양의 피해",
                Detail = "반격 (필드)",
                Code = "08030",
                Title = "반격",
                MessageOf = () => $"{attacker.Name}에게 피해 {taken}점을 돌려줄까요?",
                // "after you take damage"라 실제로 받은 피해(taken)가 있을 때만, 그만큼 돌려준다.
                Available = () => !GameEnded && heroForm && taken > 0 && Play.Any(c => c.Def.Code == "08030" && !IsTextBlanked(c)),   // 구간10 재검수
                Use = () =>
                {
                    return TriggerPreparation("08030", "반격", () =>
                    {
                        // Hero Response (attack)이라 기절 상태면 효과 대신 기절을 버린다.
                        if (Identity != null && Identity.Stunned)
                        {
                            Identity.Status &= ~Status.Stunned;
                            Say("반격: 기절 상태라 공격하지 못하고 기절을 제거합니다.");
                            return;
                        }
                        if (Enemies.Contains(attacker)) DealDamage(attacker, taken, false, "반격", true);
                    });
                }
            });

            // "그 값 치를 거야!" (10016) — 받은 피해만큼 위협 제거
            offers.Add(new ReactionOffer
            {
                Name = "\"그 값 치를 거야!\"",
                Label = "위협 " + Math.Min(5, taken) + " 제거",
                Detail = "\"그 값 치를 거야!\" (손패)",
                Code = "10016",
                Title = "\"그 값 치를 거야!\"",
                MessageOf = () => $"공격으로 받은 피해만큼 위협을 제거할까요? (위협 {Math.Min(5, taken)} 제거)",
                Available = () =>
                {
                    // 2026-12-16 — 다중 빌런(레킹 크루 등)에서는 공격한 빌런이 Villain 객체가 아닐 수 있다.
                    if (GameEnded || !heroForm || taken <= 0 || attacker.Def == null || attacker.Def.Kind != CardType.Villain) return false;
                    Card pb = Hand.FirstOrDefault(c => c.Def.Code == "10016");
                    // 2026-12-24 결정7 — 제거할 음모 후보가 없어도 제시한다.
                    //   혼란 상태면 혼란 버리기만으로 제시 가능하고, 후보가 없으면
                    //   비용을 내고 효과 없이 끝나는 것도 플레이어 선택이다.
                    return pb != null && CanAfford(ComputeCost(pb.Def));
                },
                Use = () =>
                {
                    Card payback = Hand.FirstOrDefault(c => c.Def.Code == "10016");
                    if (payback == null) return false;
                    int threat = Math.Min(5, taken);
                    // 전수 재검사 — 비용 1을 지불한다(전에는 공짜로 버려졌다).
                    if (!PayThenDiscard(payback, "\"그 값 치를 거야!\"", ComputeCost(payback.Def))) return false;
                    // Hero Response (thwart)라 혼란 상태면 위협 제거 대신 혼란만 버린다.
                    if (Identity != null && Identity.Confused)
                    {
                        Identity.Status &= ~Status.Confused;
                        Say("\"그 값 치를 거야!\": 혼란 상태라 위협을 제거하지 못하고 혼란만 제거합니다.");
                        return true;
                    }
                    Card sch = PickSchemeForThreatRemoval(threat, true); // 구간11: (thwart) 반응
                    if (sch != null) RemoveThreat(sch, threat, "\"그 값 치를 거야!\"", ThreatRemovalSource.HeroThwart);
                    return true;
                }
            });

            // v3.15.17 — 항목 I: 공격받은 뒤 반응을 공용 큐로 해결한다(RRG p.5 4단계 Response —
            //   반격 08030·"그 값 치를 거야!" 10016 원문이 모두 Response). 옛 직접 RunReactions와
            //   같은 창(반응! · 한 장씩, 1장이면 그 카드 창). 반환값은 호출처가 쓰지 않는다(void 메서드).
            ResolveOffersViaQueue(offers, "공격으로 피해를 받은 뒤", TriggerKind.Response, StageLabel + " 반응!");
        }

        /// <summary>적의 공격으로 피해를 받은 뒤 — 반격 · "그 값 치를 거야!" (v1.8.6 — 한 창에 모아 보여 준다).</summary>
        /// <summary>
        /// 부스트 카드가 공개된 뒤의 준비 난입 — 공중 곡예 · 목표 확보 · 무산!
        /// v1.8.6 — 셋을 한 창에 모아 보여 주고, 이어서 쓸 수 있게 한다.
        /// </summary>
        /// <param name="candidates">구간22 재검수 P1 — 이번에 새로 공개된 부스트 카드만 후보로
        /// 제한한다(★추가·베티 교체 카드의 난입 창). null이면 BoostCards 전체(기존 호출).</param>
        public int OfferWave1BBoostInterrupt(int icons, Card boost, bool scheme, List<Card> candidates = null)
        {
            if (GameEnded || boost == null) return icons;
            var box = new int[] { icons };
            var offers = new List<ReactionOffer>();
            // v3.15.22 항목 20 — 부스트 카드가 여러 장이면 무산!로 어느 카드의 아이콘을
            //   취소할지 고른다. 카드별로 이미 취소한 아이콘 수를 기록해, 공중 곡예·무산!을
            //   이어 써도 같은 카드 아이콘을 두 번 취소하지 않는다.
            //   직접 호출(테스트 등)이라 BoostCards에 boost가 없으면 그 카드 1장만 후보로 본다.
            var boostCandidates = candidates != null
                ? candidates.Where(b => b != null && b.Def != null && BoostCards.Contains(b)).ToList()
                : BoostCards.Where(b => b != null && b.Def != null).ToList();
            if (candidates == null && !boostCandidates.Contains(boost)) boostCandidates = new List<Card> { boost };
            if (boostCandidates.Count == 0) return icons;
            // 직접 호출이라 BoostCards에 후보가 없을 때도 그 카드를 후보로 인정한다.
            Func<Card, bool> inBoost = b => BoostCards.Count == 0 || BoostCards.Contains(b);
            var canceledByCard = new Dictionary<Card, int>();
            // 구간22 재검수 P1 — 노스타 등으로 이미 취소된 아이콘은 다시 취소할 수 없다.
            foreach (Card b in boostCandidates)
            {
                int pre = BoostIconsCanceledOf(b);
                if (pre > 0) canceledByCard[b] = pre;
            }
            Func<Card, int> remainingIcons = b =>
                Math.Max(0, b.Def.Boost - (canceledByCard.TryGetValue(b, out int done) ? done : 0));
            // 구간10 판단1 — 부스트 카드가 여러 장이면 어느 카드에 쓸지 고르는 창을 띄운다
            // (무산!과 같은 방식). 후보가 1장이면 창 없이 그 카드, 취소하면 비용 없이 넘어간다.
            Func<string, string, List<Card>, Func<Card, string>, Card> pickBoostCard =
                (title, preview, targets, labelOf) =>
                {
                    if (targets == null || targets.Count == 0) return null;
                    if (targets.Count == 1) return targets[0];
                    var prompt = new ChoicePrompt
                    {
                        Title = title,
                        Message = "부스트 카드를 고르세요.",
                        PreviewCode = preview,
                        CancelLabel = "넘어간다",
                        Mode = ChoiceMode.Interrupt
                    };
                    foreach (Card b in targets) prompt.Add(labelOf(b), b, "부스트 카드");
                    int pick = Choose(prompt);
                    return pick < 0 || pick >= prompt.Options.Count ? null : targets[pick];
                };

            // 공중 곡예 (08006) — 부스트 아이콘 취소 + 빌런에게 피해
            // 구간10 재검수 — 원문에 "you" 제한이 없어 다른 플레이어 필드의 장도 난입할 수 있다.
            foreach (PlayerState prepOwnerRaw in PlayersInPlayerOrder())
            {
            PlayerState prepOwner = prepOwnerRaw;
            offers.Add(new ReactionOffer
            {
                Name = "공중 곡예",
                Label = "부스트 취소 + 피해",
                Detail = PlayerCount > 1 ? $"공중 곡예 ({prepOwner.Label} 필드)" : "공중 곡예 (필드)",
                Code = "08006",
                Title = "공중 곡예",
                MessageOf = () =>
                {
                    var targets = boostCandidates.Where(b => remainingIcons(b) > 0 && inBoost(b)).ToList();
                    return targets.Count > 1
                        ? "부스트 카드가 여러 장입니다. 공중 곡예로 어느 카드의 아이콘을 취소할까요?"
                        : $"부스트 아이콘 {(targets.Count == 1 ? Math.Min(box[0], remainingIcons(targets[0])) : 0)}개를 취소하고 빌런에게 피해를 줄까요?";
                },
                // Hero Interrupt (attack): 암약 활성화의 부스트에도 쓸 수 있고, 취소하는 것은
                // 그 카드의 아이콘뿐이다(부스트 카드가 여러 장이면 나머지는 남는다).
                // 전수조사 구간9 — 전체가 공격이라 도발(07035) 중 다른 빌런에게는 쓸 수 없다
                // (공식 재정). 파일드라이버 본인의 부스트에는 사용 가능.
                // 구간10 판단1 — 여러 장이면 취소할 카드를 고른다(전에는 첫 장만 취소됐다).
                Available = () => !GameEnded && !prepOwner.Defeated && prepOwner.Form == Form.Hero && box[0] > 0 &&
                    boostCandidates.Any(b => remainingIcons(b) > 0 && inBoost(b)) &&
                    prepOwner.Play.Any(c => c.Def.Code == "08006" && !IsTextBlanked(c))
                    && !CrewAttackBlocked(Villain, true),
                Use = () =>
                {
                    using (As(prepOwner))
                    {
                    var targets = boostCandidates.Where(b => remainingIcons(b) > 0 && inBoost(b)).ToList();
                    Card target = pickBoostCard("공중 곡예", "08006", targets,
                        b => $"{b.Name} — 부스트 아이콘 {remainingIcons(b)}개 취소 + 빌런에게 피해 {remainingIcons(b)}");
                    if (target == null) return false;
                    return TriggerPreparation("08006", "공중 곡예", () =>
                    {
                        if (Identity != null && Identity.Stunned)
                        {
                            Identity.Status &= ~Status.Stunned;
                            Say("공중 곡예: 기절 상태라 공격하지 못하고 기절을 제거합니다.");
                            return;
                        }
                        int canceled = Math.Min(box[0], remainingIcons(target));
                        if (canceled > 0 && Villain != null) DealDamage(Villain, canceled, false, "공중 곡예", true);
                        canceledByCard[target] = (canceledByCard.TryGetValue(target, out int prev) ? prev : 0) + canceled;
                        RecordBoostIconsCanceled(target, canceled);   // 구간22 재검수 P1
                        box[0] -= canceled;
                    });
                    }
                }
            });
            }

            // 목표 확보 (08024) — 부스트 능력 취소 (구간10 재검수 — 다른 플레이어 필드도 제시)
            foreach (PlayerState prepOwnerRaw in PlayersInPlayerOrder())
            {
            PlayerState prepOwner = prepOwnerRaw;
            offers.Add(new ReactionOffer
            {
                Name = "목표 확보",
                Label = "부스트 능력 취소",
                Detail = PlayerCount > 1 ? $"목표 확보 ({prepOwner.Label} 필드)" : "목표 확보 (필드)",
                Code = "08024",
                Title = "목표 확보",
                MessageOf = () =>
                {
                    var targets = boostCandidates.Where(b => inBoost(b) && !BoostAbilityCanceled(b)).ToList();
                    return targets.Count > 1
                        ? "부스트 카드가 여러 장입니다. 목표 확보로 어느 카드의 부스트 능력을 취소할까요?"
                        : $"{(targets.Count == 1 ? targets[0].Name : boost.Name)}의 부스트 능력을 취소할까요?";
                },
                // 구간10 판단1 — "그 카드"의 능력만 취소한다. 여러 장이면 고르고,
                // 다른 부스트 카드의 ★능력은 그대로 해결된다(전역 플래그 폐지).
                Available = () => !GameEnded && !prepOwner.Defeated && prepOwner.Form == Form.Hero &&
                    prepOwner.Play.Any(c => c.Def.Code == "08024" && !IsTextBlanked(c)) &&
                    boostCandidates.Any(b => inBoost(b) && !BoostAbilityCanceled(b)),
                Use = () =>
                {
                    using (As(prepOwner))
                    {
                    var targets = boostCandidates.Where(b => inBoost(b) && !BoostAbilityCanceled(b)).ToList();
                    Card target = pickBoostCard("목표 확보", "08024", targets,
                        b => $"{b.Name} — 부스트 능력 취소");
                    if (target == null) return false;
                    return TriggerPreparation("08024", "목표 확보", () =>
                    {
                        CancelBoostAbilityOf(target);
                        Say($"목표 확보: {target.Name}의 부스트 능력을 취소합니다.");
                    });
                    }
                }
            });
            }

            // 무산! (09038) — 암약 부스트 아이콘 취소
            offers.Add(new ReactionOffer
            {
                Name = "무산!",
                Label = "부스트 취소",
                Detail = "무산! (손패)",
                Code = "09038",
                Title = "무산!",
                MessageOf = () =>
                {
                    var targets = boostCandidates.Where(b => remainingIcons(b) > 0).ToList();
                    return targets.Count > 1
                        ? "부스트 카드가 여러 장입니다. 무산!로 어느 카드의 아이콘을 취소할까요?"
                        : $"이 부스트 카드의 아이콘 {(targets.Count == 1 ? Math.Min(box[0], remainingIcons(targets[0])) : 0)}개를 취소할까요?";
                },
                Available = () =>
                {
                    // 원문은 "cancel its boost icons" — 부스트 카드 1장의 아이콘만 취소한다
                    //   (추가 부스트 카드의 아이콘까지 지우지 않는다).
                    if (GameEnded || !scheme || box[0] <= 0) return false;
                    if (!boostCandidates.Any(b => remainingIcons(b) > 0)) return false;
                    Card f = Hand.FirstOrDefault(c => c.Def.Code == "09038");
                    return f != null && CanAfford(ComputeCost(f.Def));
                },
                Use = () =>
                {
                    Card foiled = Hand.FirstOrDefault(c => c.Def.Code == "09038");
                    if (foiled == null) return false;
                    var targets = boostCandidates.Where(b => remainingIcons(b) > 0).ToList();
                    if (targets.Count == 0) return false;
                    // v3.15.22 항목 20 — 취소할 부스트 카드가 여럿이면 고르는 창을 띄운다.
                    //   고르기 전이라 창을 닫으면 비용을 내지 않고 넘어간다.
                    Card target = targets[0];
                    if (targets.Count > 1)
                    {
                        var prompt = new ChoicePrompt
                        {
                            Title = "무산!",
                            Message = "부스트 아이콘을 취소할 부스트 카드를 고르세요.",
                            PreviewCode = "09038",
                            CancelLabel = "넘어간다",
                            Mode = ChoiceMode.Interrupt
                        };
                        foreach (Card b in targets)
                            prompt.Add($"{b.Name} — 부스트 아이콘 {remainingIcons(b)}개 취소", b, "부스트 카드");
                        int pick = Choose(prompt);
                        if (pick < 0 || pick >= prompt.Options.Count) return false;
                        target = targets[pick];
                    }
                    int cost = ComputeCost(foiled.Def);
                    if (!PayThenDiscard(foiled, "무산!", cost)) return false;
                    int canceled = Math.Min(box[0], remainingIcons(target));
                    canceledByCard[target] = (canceledByCard.TryGetValue(target, out int prev) ? prev : 0) + canceled;
                    RecordBoostIconsCanceled(target, canceled);   // 구간22 재검수 P1
                    Say($"무산!: {target.Name}의 부스트 아이콘 {canceled}개를 취소합니다.");
                    box[0] -= canceled;
                    return true;
                }
            });

            // v2.8 — 위기일발(16158): 부스트 능력과 아이콘을 모두 취소하고 그 카드를 버린 뒤 카드 1장.
            offers.Add(new ReactionOffer
            {
                Name = "위기일발",
                Label = "부스트 취소 + 버리기 + 카드 1장",
                Detail = "위기일발 (손패)",
                Code = "16158",
                Title = "위기일발",
                MessageOf = () =>
                {
                    var targets = boostCandidates.Where(b => inBoost(b)).ToList();
                    return targets.Count > 1
                        ? "부스트 카드가 여러 장입니다. 위기일발로 어느 카드를 취소하고 버릴까요?"
                        : $"{boost.Name}의 부스트 능력과 아이콘 {remainingIcons(boost)}개를 모두 취소하고 그 카드를 버릴까요?";
                },
                Available = () =>
                {
                    if (GameEnded || Form != Form.Hero) return false;
                    Card ev = Hand.FirstOrDefault(c => c.Def.Code == "16158");
                    return ev != null && CanAfford(ComputeCost(ev.Def));
                },
                Use = () =>
                {
                    Card ev = Hand.FirstOrDefault(c => c.Def.Code == "16158");
                    if (ev == null) return false;
                    // 구간10 — 같은 패턴이라 위기일발도 고르는 창을 띄우고 그 카드만 취소한다.
                    var targets = boostCandidates.Where(b => inBoost(b)).ToList();
                    Card target = pickBoostCard("위기일발", "16158", targets,
                        b => $"{b.Name} — 부스트 능력·아이콘 {remainingIcons(b)}개 취소 후 버리기");
                    if (target == null) return false;
                    int cost = ComputeCost(ev.Def);
                    if (!PayThenDiscard(ev, "위기일발", cost)) return false;
                    // 웨이브3 재검사 — 취소하는 것은 이 카드의 아이콘뿐이다(추가 부스트 카드는 남는다).
                    int canceled = Math.Min(box[0], remainingIcons(target));
                    canceledByCard[target] = (canceledByCard.TryGetValue(target, out int prev16158) ? prev16158 : 0) + canceled;
                    RecordBoostIconsCanceled(target, canceled);   // 구간22 재검수 P1
                    box[0] -= canceled;
                    CancelBoostAbilityOf(target);
                    BoostCards.Remove(target);
                    if (BoostCard == target) BoostCard = null;
                    ToEncounterDiscard(target);
                    Say("위기일발: 부스트 능력과 아이콘을 모두 취소하고 그 카드를 버립니다. 카드 1장을 뽑습니다.");
                    DrawToHand(1);
                    return true;
                }
            });

            // v3.15.17 — 항목 I: 부스트 공개 난입을 공용 큐로 해결한다. 종류는 원문대로 나눈다 —
            //   공중 곡예 08006·무산! 09038·위기일발 16158은 Interrupt(2단계), 목표 확보 08024는
            //   원문이 "Hero Response: After a boost card is turned faceup"라 Response(4단계)다.
            //   그래서 큐는 난입 창을 먼저(여러 장 한 번에 고르기), 목표 확보 창을 나중에 띄운다.
            //   제목은 null로 넘겨 등급별 기본 제목이 나오게 한다(난입 등급 → "난입!", 반응 등급 →
            //   "반응!" — RunReactions가 interrupt면 제목을 강제하고 아니면 기본값을 쓴다).
            //   옛 한 창에서는 사용자가 네 장을 아무 순서로나 고를 수 있었으나, 원문 우선순위는
            //   난입이 반응보다 먼저다(RRG p.5). 끝 상태는 같다: 목표 확보의 Available은 부스트
            //   아이콘·CancelBoostAbility에 달려 있지 않아, 위기일발을 먼저 써도 여전히 고를 수 있다
            //   (옛 재질문 루프에서도 같은 낭비가 가능했다).
            ResolveOffersViaQueue(offers, "부스트 카드가 공개될 때", TriggerKind.Interrupt,
                null,
                () => $"{Josa.Iga(boost.Name)} 부스트로 공개되었습니다. 쓸 난입 카드를 고르세요.",
                "넘어간다",
                o => o != null && o.Code == "08024" ? TriggerKind.Response : TriggerKind.Interrupt);
            // v3.8 — 레이스(22012): 부스트 카드가 앞면으로 공개될 때 부스트 효과를 취소.
            // v3.15.17 — 항목 I: 레이스도 공용 큐로 해결한다(원문 Hero Interrupt).
            //   옛 코드대로 첫 창에서 이미 부스트 능력을 취소했으면(!CancelBoostAbility 검사)
            //   묻지 않는다 — 별도 큐 호출로 나눠 게이트를 그대로 유지한다.
            // 구간10 — 카드별 취소라, 아직 취소되지 않은 부스트 카드가 남아 있으면 묻는다.
            if (boostCandidates.Any(b => inBoost(b) && !BoostAbilityCanceled(b)))
                ResolveOffersViaQueue(new List<ReactionOffer> { V38WraithBoostOffer(boost, boostCandidates) },
                    "부스트 카드가 공개될 때", TriggerKind.Interrupt, StageLabel + " 난입!");
            return box[0];
        }

        /// <summary>
        /// 배반 카드 공개 시 난입 — 그래플링 훅 · 보호의 결계 · 첩보술.
        /// v1.8.6 — 조건 없이 발동하는 준비 카드는 그대로 자동으로 쓰고, 고를 수 있는 카드(보호의 결계·첩보술)는
        /// 한 창에 모아 보여 준다.
        /// </summary>
        public bool OfferWave1BTreacheryCancel(Card treachery)
        {
            if (GameEnded || treachery == null) return false;
            var box = new bool[] { false };
            var offers = new List<ReactionOffer>();

            // 그래플링 훅 (08008) — <b>히어로 난입</b>. 강제가 아니므로 플레이어가 쓰고 말고를 고른다.
            // v3.13.3 — 예전에는 배반이 공개되면 조건 없이 자동으로 발동해, 다른 난입을 쓰려 해도
            //  훅이 먼저 버려지고 위도우메이커까지 발동했다. 이제 '난입!' 창의 한 선택지로 보여 준다.
            offers.Add(new ReactionOffer
            {
                Name = "그래플링 훅",
                Label = "배반 취소",
                Detail = "그래플링 훅 (필드)",
                Code = "08008",
                Title = "그래플링 훅",
                MessageOf = () => $"{treachery.Name}의 효과를 취소할까요? (그래플링 훅을 버립니다)",
                Available = () => !GameEnded && Form == Form.Hero && treachery.Def.Kind == CardType.Treachery &&
                    Play.Any(c => c.Def.Code == "08008" && !IsTextBlanked(c)),
                Use = () =>
                {
                    return TriggerPreparation("08008", "그래플링 훅", () =>
                    {
                        ToEncounterDiscard(treachery);
                        Say("그래플링 훅: 배반 카드의 효과를 취소합니다.");
                        box[0] = true;
                    });
                }
            });

            // 보호의 결계 (09007) — 히어로 난입
            offers.Add(new ReactionOffer
            {
                Name = "보호의 결계",
                Label = "배반 효과 취소",
                Detail = "보호의 결계 (손패)",
                Code = "09007",
                Title = "보호의 결계",
                MessageOf = () => $"{treachery.Name}의 효과를 취소할까요?",
                // 구간10 재검수 — 원문에 "you" 제한이 없어 다른 플레이어 손패의 결계도 난입할 수 있다.
                Available = () => !GameEnded && treachery.Def.Kind == CardType.Treachery &&
                    FindInterruptHandCard("09007", true, out _) != null,
                Use = () =>
                {
                    Card ward = FindInterruptHandCard("09007", true, out PlayerState wardOwner);
                    if (ward == null) return false;
                    using (As(wardOwner))
                    {
                        int cost = ComputeCost(ward.Def);
                        if (!PayThenDiscard(ward, "보호의 결계", cost)) return false;
                    }
                    ToEncounterDiscard(treachery);
                    Say("보호의 결계: 배반 카드의 효과를 취소합니다.");
                    box[0] = true;
                    return true;
                }
            });

            // 첩보술 (08018) — 취소하고 다른 조우 카드를 공개
            offers.Add(new ReactionOffer
            {
                Name = "첩보술",
                Label = "취소 후 다시 공개",
                Detail = "첩보술 (필드)",
                Code = "08018",
                Title = "첩보술",
                MessageOf = () => $"{treachery.Name}의 효과를 취소하고 다른 조우 카드를 공개할까요?",
                Available = () => !GameEnded && Play.Any(c => c.Def.Code == "08018" && !IsTextBlanked(c)),   // 구간10 재검수
                Use = () =>
                {
                    return TriggerPreparation("08018", "첩보술", () =>
                    {
                        ToEncounterDiscard(treachery);
                        RevealEncounterCard("첩보술");
                        box[0] = true;
                    });
                }
            });

            // v1.9.9 — 배반 카드 공개 전 난입도 `난입!` 창에서 여러 장을 한 번에 고를 수 있다.
            // v3.15.17 — 항목 I: 배반 취소 난입을 공용 큐로 해결한다(RRG p.5 2단계 Interrupt —
            //   그래플링 훅 08008·보호의 결계 09007·첩보술 08018 원문이 모두 Interrupt).
            //   이 메서드는 조우 공개 스코프 안(BeginRevealScope, Encounter.cs)에서 불린다:
            //   Interrupt 등급은 공개 대기 규칙(41 이상만 대기)에 걸리지 않아 도중에 바로
            //   해결된다 — 옛 RunReactions(interrupt=true)가 대기 분기를 타지 않던 것과 같다.
            //   첩보술의 Use가 여는 중첩 공개(RevealEncounterCard)는 옛 동작과 같은 동기 구간이다.
            if (!offers.Any(o => o.Available != null && o.Available())) return false;
            ResolveOffersViaQueue(offers, "조우 카드가 공개될 때", TriggerKind.Interrupt, StageLabel + " 난입!");
            return box[0];
        }

        /// <summary>
        /// 쇄도 처리 전 — 첩보(08033).
        /// v3.15.18 — 항목 E: 원문이 "Interrupt: When the surge keyword on an encounter card
        /// would be resolved..."라 공용 격발 큐에 Interrupt 등급으로 태그해 해결한다
        /// (RRG p.5 2단계). 쇄도는 공개 과정 안에서 처리되지만 난입은 대기하지 않으므로
        /// 뒷면 조우 카드를 받기 전에 그대로 묻는다.
        /// </summary>
        public bool OfferWave1BSurgeDraw()
        {
            // 첩보(08033)에는 플레이어당 1장 제한이 없어, 같은 쇄도에 여러 장이 각각 격발할 수 있다.
            // 구간10 재검수 — 원문에 "you" 제한이 없어 전 플레이어 필드를 선 플레이어 순서로 순회한다.
            bool usedAny = false;
            foreach (PlayerState owner in PlayersInPlayerOrder())
            {
                if (owner.Defeated) continue;
                while (!GameEnded)
                {
                    Card esp = owner.Play.FirstOrDefault(c => c.Def.Code == "08033" && !IsTextBlanked(c));
                    if (esp == null) break;
                    bool used;
                    using (As(owner))
                    {
                        used = ResolveSingleOfferViaQueue(new ReactionOffer
                        {
                            Label = "사용한다 — 카드 2장",
                            Card = esp,
                            Code = "08033",
                            Title = "첩보",
                            Message = "쇄도가 처리되려 합니다. 이 카드를 버리고 카드 2장을 뽑을까요?",
                            Available = () => !GameEnded && Play.Any(c => c.Def.Code == "08033" && !IsTextBlanked(c)),
                            Use = () => TriggerPreparation("08033", "첩보", () => DrawToHand(2))
                        }, "쇄도가 처리되려 할 때", TriggerKind.Interrupt);
                    }
                    if (!used) break;   // 한 장을 거절하면 같은 플레이어에게는 다시 묻지 않는다
                    usedAny = true;
                }
            }
            return usedAny;
        }

        /// <summary>방어 선택에 끼어드는 방어 태세 · 카운터 등은 아니고, 준비 카드의 피해 방지.</summary>
        public int OfferWave1BDefenseInterrupt(int amount)
        {
            return OfferWave1BPrevention(amount);
        }

        // ══════════════════════════════════════════ 8. 조우 카드 (의무 · 네메시스)

        public bool ResolveWave1BObligation(Card c)
        {
            return Cards.CardSystem.TryObligation(this, c, "wave1b");
        }

        /// <summary>의무 카드 때문에 형태를 바꾼다(라운드 제한 무시).</summary>
        public void FlipFormIfPossible()
        {
            // 전수 재검사 — 카드 효과 전환은 형태 변경 반응(10009 무한한 분노 등)을
            //   태우고 '형태를 바꿀 수 없음' 효과도 지키되, 라운드 1회 자발 전환에는
            //   세지 않는다(RRG Form).
            if (!ChangeFormByEffect()) Say("형태를 바꿀 수 없습니다.");
        }

        /// <summary>
        /// 전수 재검사 — 난입/반응 이벤트를 플레이했을 때의 공통 뒷처리.
        /// 09030 주문 무효화(강제 난입: 이벤트 효과 취소 후 자신도 버림)와
        /// 09027 신체적 피로(추가 비용 소모 + 의무 버림)를 적용한다.
        /// 주문 무효화로 취소됐으면 true(호출부는 효과를 적용하지 않는다).
        /// </summary>
        public bool Wave1BEventPlayedSideEffects(Card ev)
        {
            if (ev == null || ev.Def == null || ev.Def.Kind != CardType.Event) return false;
            if (EventCostPenalty > 0) { EventCostPenalty = 0; Say("신체적 피로: 추가 비용을 소모했습니다."); }
            Card nullify = Identity != null
                ? Identity.Attachments.FirstOrDefault(a => a.Def != null && a.Def.Code == "09030" && !IsTextBlanked(a))
                  ?? Play.FirstOrDefault(a => a.Def != null && a.Def.Code == "09030" && !IsTextBlanked(a))
                : null;   // 구간10 재검수 — 본문 무효면 강제 난입 없음
            if (nullify != null)
            {
                Say($"주문 무효화: {ev.Name}의 효과를 취소하고 카드를 버립니다.");
                Ui.Animate(AnimKind.Banner, null, "주문 무효화!");
                DiscardFromPlay(nullify, "주문 무효화");
                Say("주문 무효화: 이 카드를 버립니다.");
                Wave1BAfterEventObligation();
                Ui.Refresh();
                return true;
            }
            Wave1BAfterEventObligation();
            return false;
        }

        public void OnWave1BMinionDefeated(Card minion)
        {
            if (minion == null) return;
            // v3.12.1 — 로키(06028)의 강제 난입은 이제 DefeatMinion 입구에서 "격파되려 할 때"로 처리된다.
            //   (예전에는 이미 격파 처리된 뒤에 되살려, 격파 반응·영광 카운터가 먼저 발동했다.)
        }

        /// <summary>
        /// v3.12.1 — 로키(06028) 강제 난입: 조우 덱 맨 위 카드를 버리고, 그것이 배반이면 피해를 모두 치료해 살아남는다.
        /// 살아남았으면 true. 격파 처리 자체를 중단한다.
        /// </summary>
        public bool Wave1BLokiSurvivesDefeat(Card minion)
        {
            if (minion == null) return false;
            Card top = TopEncounter();
            if (top == null) return false;   // 조우 덱이 바우면 치료할 카드가 없다 — 그래도 살아남는다
            bool treach = top.Def.Kind == CardType.Treachery;
            ToEncounterDiscard(top);
            Say($"로키: 조우 덱 맨 위 {Josa.Eul(top.Name)} 버립니다.");
            if (!treach) return false;
            Heal(minion, minion.Damage);
            minion.Damage = 0;
            Say("로키: 배반 카드가 나와 모든 피해를 치료하고 살아남습니다!");
            Ui.Animate(AnimKind.Banner, null, "로키의 계략!");
            Ui.Refresh();
            return true;
        }


        /// <summary>Wave 1B 부가 음모 '공개될 때' — 3단계-② 에서 카드 등록 시스템(SideSchemeEnter)으로 이관.</summary>
        /// <remarks>v3.15.8 — `isRevealed` 를 넘겨 '플레이에 놓기'에는 '공개될 때' 능력이 발동하지 않게 한다.</remarks>
        public void OnWave1BSideSchemeEnter(Card c, bool isRevealed = true)
        {
            Cards.CardSystem.TrySideSchemeEnter(this, c, "wave1b", isRevealed);
        }

        public void OnWave1BSideSchemeDefeated(Card c)
        {
            if (c != null && c.Def.Code == "09029")
            {
                // 전수 재검사 — 인보케이션 카드만, 닥터 스트레인지 플레이어의 덱으로.
                //   (다른 장착물까지 삼키거나, 저지한 다른 플레이어의 덱에 넣지 않는다.)
                PlayerState owner = Players.FirstOrDefault(p => p.HeroDef != null && p.HeroDef.Code == "09001a") ?? Active;
                bool any = false;
                foreach (Card a in c.Attachments.Where(a => a.Def != null && a.Def.Set == "doctor_strange_invocation_deck").ToList())
                {
                    c.Attachments.Remove(a);
                    a.Host = null;
                    ResetCard(a);
                    a.Zone = Zone.SetAside;
                    owner.InvocationDeck.Add(a);
                    any = true;
                }
                if (any)
                {
                    Shuffle(owner.InvocationDeck);
                    Say("어둠의 차원을 열다: 인보케이션 카드를 덱에 섞습니다.");
                }
            }
        }

        /// <summary>그 플레이어가 조종하는 업그레이드 수(장착된 업그레이드 포함).</summary>
        public int UpgradesControlledBy(PlayerState p)
        {
            if (p == null) return 0;
            int n = p.Play.Count(x => x.Def != null && x.Def.Kind == CardType.Upgrade);
            if (p.Identity != null)
                n += p.Identity.Attachments.Count(a => a.Def != null && a.Def.Kind == CardType.Upgrade);
            foreach (Card c in p.Play)
                n += c.Attachments.Count(a => a.Def != null && a.Def.Kind == CardType.Upgrade);
            return n;
        }

        /// <summary>네메시스 하수인의 지속 능력 — 태스크마스터.</summary>
        public int Wave1BMinionAtkBonus(Card m)
        {
            if (m == null) return 0;
            // "upgrades you control"의 you는 교전 중인 플레이어다.
            if (m.Def.Code == "08026") return UpgradesControlledBy(m.EngagedWith ?? Active);
            // 웨이브2 재검사 — 11047 캉 (시간의 지배자): 의무 카드 1장마다 암약 +1, 공격 +1 (암약 쪽이 빠져 있었다).
            if (m.Def.Code == "11047")
            {
                // FFG #270 — 교전 상대가 아니라 활성화 대상 플레이어(Active)의 의무를 센다.
                // 구간12 — 장착 의무도 플레이 영역 의무라 함께 센다(11028 기준과 통일, 표시 MinionAtk도 이 경로).
                return Play.Count(c => c.Def.Kind == CardType.Obligation)
                     + (Identity != null ? Identity.Attachments.Count(c => c.Def.Kind == CardType.Obligation) : 0);
            }
            return 0;
        }

        /// <summary>하수인의 현재 공격력(화면 표시·배지용, v1.8.7).</summary>
        public int MinionAtk(Card minion)
        {
            if (minion == null) return 0;
            // v3.13 — 인쇄 공격력이 X(-1)인 하수인(타이타니아 01162)은 남은 체력이 공격력이다.
            if (minion.Def.Code == "01162") return Math.Max(0, minion.MaxHp - minion.Damage);
            // 구간31 A4 — 미스티크(32080) 표시·판정 공격력도 빌런과 같게(장착 보정은 아래 일반 경로와 동일하게 더함).
            if (minion.Def.Code == "32080" && Villain != null && !IsTextBlanked(minion))
            {
                int copy = VillainAtk;
                foreach (Card a in minion.Attachments)
                    if (a != null && a.Def != null && a.Def.Kind == CardType.Attachment && !IsTextBlanked(a)) copy += a.Def.Atk;
                return Math.Max(0, copy);
            }
            int atk = (minion.Def.Atk < 0 ? 0 : minion.Def.Atk) + Wave1BMinionAtkBonus(minion) + V192MinionAtkBonus(minion);
            // 웨이브8 검수 A — 하수인 장착물의 인쇄 +N 공격도 더한다(빌런 공격·하수인 암약과 같은 규칙).
            //   예: 유전자 실험(45066) +1 ATK, 아합의 에너지 창(45099) +2 ATK. 본문 무효면 해제.
            foreach (Card a in minion.Attachments)
                if (a != null && a.Def != null && a.Def.Kind == CardType.Attachment && !IsTextBlanked(a)) atk += a.Def.Atk;
            if (SideSchemes.Any(s => s.Def.Code == "02027" && !IsTextBlanked(s)) && HasTrait(minion, "Goblin")) atk += 1;
            atk += DroneTraitBonus(minion);   // v3.15.5 — 울트론 (III)의 [[드론]] 공격력 +1
            atk += Wave3EnemyAtkBonus();      // v3.15.11 — 약자를 솎아내다(19026): 각각의 적 +2
            atk += GmwAlarmBonus();           // 구간16 A5 — 경보를 울려라(16140): 각각의 적 +1 (표시값도 실제 공격과 같게)
            atk += SmMinionAtkBonus(minion);  // 모래 분신(27067) X = 모래 카운터 수
            atk += W72MinionAtkBonus(minion, false);   // 웨이브7 검수 C — 시니스터 병사 표시값
            atk -= W81EnemyStatPenalty(minion);   // Wave 8 — 동상(46002)
            atk += W116MinionStatBonus(minion);   // Wave 11 구간 F — 핸드에 맞는 주먹·핸드 검객 공격 +1
            if (W117SteelSerpentBonusTarget == minion) atk += W117SteelSerpentBonusValue;   // 구간65 P4 — 이번 공격 +3 표시
            atk += W6MansionAtkBonus(minion);   // 구간31 A3 — 안뜰(32129b) 표시·판정에도 반영
            atk += W64WeatherAtkMod(minion);    // 구간34 E6 — 뇌우/눈보라 각 캐릭터 보정은 MinionAtk 값에도 반영
            atk += W73MinionAtkBonus(minion);   // 구간41 E13 — 하푼 [[비행]] +1 · 키메라 표시값
            atk += W113AttackBonus(minion);     // 구간63 E9 — 스틸트맨(60172) 죽마 카운터 표시값
            atk += W114MinionAtkBonus(minion);  // 구간64 E5 — 퍼플 맨(61031) ★공격 표시값(실제 공격 합산과 동일)
            return Math.Max(0, atk);
        }

        public int Wave1BMinionSchBonus(Card m)
        {
            if (m == null) return 0;
            if (m.Def.Code == "08026") return UpgradesControlledBy(m.EngagedWith ?? Active);
            // 웨이브2 재검사 — 11047 캉 (시간의 지배자): 의무 카드 1장마다 암약 +1, 공격 +1 (암약 쪽이 빠져 있었다).
            if (m.Def.Code == "11047")
            {
                // FFG #270 — 교전 상대가 아니라 활성화 대상 플레이어(Active)의 의무를 센다.
                // 구간12 — 장착 의무도 플레이 영역 의무라 함께 센다(11028 기준과 통일, 표시 MinionAtk도 이 경로).
                return Play.Count(c => c.Def.Kind == CardType.Obligation)
                     + (Identity != null ? Identity.Attachments.Count(c => c.Def.Kind == CardType.Obligation) : 0);
            }
            return 0;
        }

        /// <summary>
        /// 전수 재검사 — 09028 모르도 남작은 강제 <b>난입</b>("When Baron Mordo attacks you")이라
        /// 공격이 해결되기 전에 처리한다. MinionAttack 이 AttackPlayer 직전에 부른다.
        /// </summary>
        public void OnWave1BMinionAttackInterrupt(Card m)
        {
            if (m == null || m.Def.Code != "09028") return;
            {
                Card top = TopDiscardCandidate();
                if (top == null) return;
                string res = top.Def.Res.Count == 0 ? "없음" : string.Join("·", top.Def.Res.Select(ResName));
                bool ph = top.Def.Res.Contains("physical") || top.Def.Res.Contains("wild");
                bool en = top.Def.Res.Contains("energy") || top.Def.Res.Contains("wild");
                bool me = top.Def.Res.Contains("mental") || top.Def.Res.Contains("wild");
                int reps = W71PresenceRepetitions(top, Active, ph || en || me);
                var applied = new List<string>();
                if (ph) applied.Add("기절");
                if (en) applied.Add("피해 2");
                if (me) applied.Add("혼란");
                string effectText = applied.Count > 0 ? string.Join(" + ", applied) + (reps > 1 ? $" (×{reps})" : "") : "적용되는 효과 없음";
                string wildNote = top.Def.Res.Contains("wild") ? " (만능 — 세 효과 모두)" + W71WildDoublingNote(new[] { top }, Active) : "";
                string who = Identity != null ? Identity.Name : "당신";
                Ui.RevealTaken(new List<Card> { top }, $"모르도 남작 난입 — 덱 맨 위 카드 자원 {res}{wildNote} → {who}에게 적용: {effectText}");
                Say($"모르도 남작: 덱 맨 위 {Josa.Eul(top.Name)} 버립니다. (자원: {res}) → {who}에게 적용: {effectText}");
                for (int i = 0; i < reps && !GameEnded; i++)
                {
                    if (ph) AddStatus(Identity, Status.Stunned, "기절");
                    if (en) HitIdentity(2, "모르도 남작");
                    if (me) AddStatus(Identity, Status.Confused, "혼란");
                }
            }
        }

        /// <summary>네메시스 하수인이 공격한 뒤의 강제 반응 — 10026 어보미네이션.</summary>
        public void OnWave1BMinionAttackedYou(Card m)
        {
            if (m == null) return;
            if (false)   // 09028은 난입이라 OnWave1BMinionAttackInterrupt 로 이동
            {
                Card top = TopDiscardCandidate();
                if (top == null) return;
                string res = top.Def.Res.Count == 0 ? "없음" : string.Join("·", top.Def.Res.Select(ResName));
                bool ph = top.Def.Res.Contains("physical") || top.Def.Res.Contains("wild");
                bool en = top.Def.Res.Contains("energy") || top.Def.Res.Contains("wild");
                bool me = top.Def.Res.Contains("mental") || top.Def.Res.Contains("wild");
                var applied = new List<string>();
                if (ph) applied.Add("기절");
                if (en) applied.Add("피해 2");
                if (me) applied.Add("혼란");
                string effectText = applied.Count > 0 ? string.Join(" + ", applied) : "적용되는 효과 없음";
                Ui.RevealTaken(new List<Card> { top }, "적용: " + effectText);
                Say($"모르도 남작: 덱 맨 위 {Josa.Eul(top.Name)} 버립니다. (자원: {res}) → 적용: {effectText}");
                if (ph) AddStatus(Identity, Status.Stunned, "기절");
                if (en) HitIdentity(2, "모르도 남작");
                if (me) AddStatus(Identity, Status.Confused, "혼란");
            }
            if (m.Def.Code == "10026" && !IsTextBlanked(m))   // 어보미네이션 (구간11 판단8 본문 무효)
            {
                Card top = TopDiscardCandidate();
                if (top != null)
                {
                    bool phys = top.Def.Res.Contains("physical");   // RRG Wild Resource(p.48): 지불 중이 아닌 만능은 만능 특성만 가진다(09004·09028은 원문에 [wild] 분기가 따로 있다)
                    string res = top.Def.Res.Count == 0 ? "없음" : string.Join("·", top.Def.Res.Select(ResName));
                    bool wildOnly = top.Def.Res.Contains("wild") && !phys;
                    string who = Identity != null ? Identity.Name : "당신";
                    Ui.RevealTaken(new List<Card> { top }, phys
                        ? $"어보미네이션 — 덱 맨 위 카드 자원 {res} (육체) → {who}에게 피해 2"
                        : $"어보미네이션 — 덱 맨 위 카드 자원 {res} → 적용되는 효과 없음" + (wildOnly ? " (만능은 육체로 세지 않음)" : ""));
                    if (phys)
                    {
                        Say("어보미네이션: 육체 자원이 버려져 피해 2점!");
                        HitIdentity(2, "어보미네이션");
                    }
                    else Say("어보미네이션: 육체 자원이 아니라 적용되는 효과가 없습니다." + (wildOnly ? " (만능은 육체로 세지 않음)" : ""));
                }
            }
        }

        public bool ResolveWave1BTreachery(Card c)
        {
            return Cards.CardSystem.TryTreachery(this, c, "wave1b");
        }
        /// <summary>
        /// Wave 1B 부스트 ★ 효과.
        ///
        /// 3단계-② 에서 옮기지 않은 2장이 남아 있다 — 부스트 해결(ResolveBoostEffects)이
        /// **부스트 능력 취소 전/후 두 바퀴**로 나뉘어 있어, 같은 카드를 카드 등록 시스템에 넣으면
        /// 두 바퀴 모두에서 디스패치되어 ★ 효과가 두 번 실행된다. 새 시스템에 '두 바퀴' 개념을
        /// 넣기 전까지는 여기에 둔다(동작 보존).
        /// </summary>
        public bool ResolveWave1BBoost(Card boost, bool attackDealtDamage)
        {
            if (boost == null) return false;
            switch (boost.Def.Code)
            {
                case "06029": // 서리 거인
                    // v3.14.3 — 원문: "★: If the villain's attack deals damage to a character, stun that character."
                    //   (히어로만·피해 여부와 무관하게 아이덴티티를 기절시키던 것을 바로잡는다.)
                    if (LastAttackFromVillain)
                    {
                        var victims = LastAttackDamagedCharacters != null && LastAttackDamagedCharacters.Count > 0
                            ? LastAttackDamagedCharacters.Distinct().ToList()
                            : (LastAttackDamagedCharacter != null ? new List<Card> { LastAttackDamagedCharacter } : new List<Card>());
                        foreach (Card victim in victims)
                        {
                            AddStatus(victim, Status.Stunned, "기절");
                            Say($"서리 거인(부스트): 피해를 받은 {Josa.Iga(victim.Name)} 기절합니다.");
                        }
                    }
                    return true;
                case "08026": // 태스크마스터
                    Say($"태스크마스터(부스트): 이번 활성화 동안 빌런의 암약력·공격력 +{Play.Count(x => x.Def.Kind == CardType.Upgrade)}");
                    return true;
            }
            return false;
        }
    }
}
