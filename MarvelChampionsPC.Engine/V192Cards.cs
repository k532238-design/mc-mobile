using System;
using System.Collections.Generic;
using System.Linq;

namespace MarvelChampionsPC.Engine
{
    /// <summary>
    /// v1.9.2 — 앤트맨 · 와스프 · 퀵실버 · 스칼렛 위치 카드 처리기.
    /// </summary>
    public sealed partial class Game
    {
        // ══════════════════════════════════════════════ 능력치 보정

        internal int V192HeroAtkBonus()
        {
            int v = V192TurnAtk + V192RoundAtk;
            foreach (Card c in Play)
            {
                switch (c.Def.Code)
                {
                    case "13010": if (IsTiny && !IsTextBlanked(c)) v += 1; break;                          // 와스프의 헬멧 — 타이니 공격 +1
                    case "14011": if (!IsTextBlanked(c)) v += 1; break;                                      // 강화 힘줄
                    case "14029": if (!IsTextBlanked(c)) v += 1; break;                                      // 무력
                }
            }
            return v;
        }

        internal int V192HeroThwBonus()
        {
            int v = V192TurnThw + V192RoundThw;
            foreach (Card c in Play)
            {
                switch (c.Def.Code)
                {
                    case "13010": if (IsGiant && !IsTextBlanked(c)) v += 1; break;                         // 와스프의 헬멧 — 자이언트 저지 +1
                    case "14010": if (!IsTextBlanked(c)) v += 1; break;                                      // 초감각
                    case "15017": if (!IsTextBlanked(c)) v += 1; break;   // 정리1A C7 본문 무효 시 보정 없음                                      // 히어로의 직감
                }
            }
            return v;
        }

        internal int V192HeroDefBonus()
        {
            int v = V192RoundDef;
            foreach (Card c in Play)
            {
                switch (c.Def.Code)
                {
                    case "14008": if (!IsTextBlanked(c)) v += 1; break;   // 가속 반사
                    case "14016": if (!IsTextBlanked(c)) v += 1; break;   // 방탄조끼
                }
            }
            return v;
        }

        internal int V192HeroRetaliateBonus()
        {
            if (IsGiant && Play.Any(c => c.Def.Code == "13008" && !IsTextBlanked(c))) return 1;   // 레드 룸 훈련
            return 0;
        }

        /// <summary>동료 공격력 보정 — v1.9.2 카드.</summary>
        private int V192AllyAtkBonus(Card ally)
        {
            int v = 0;
            switch (ally.Def.Code)
            {
                case "12012": if (ally.MaxHp - ally.Damage >= 3) v += 2; break;    // 자이언트맨
                case "12013": if (!IsTextBlanked(ally) && ally.Attachments.Any(a => a.Def != null && a.Def.Kind == CardType.Upgrade)) v += 1; break;   // 로닌 — 업그레이드가 장착된 동안만 (근사5: 본문 무효면 보정 없음)
                case "13002":
                    // 구간13 — 「당신」은 Active가 아니라 이 동료를 조종하는 플레이어다.
                    if ((ControllerOf(ally) ?? Active).IsGiant && !IsTextBlanked(ally)) v += 1;
                    break;
                case "13011": break;
            }
            // 구간13 — 신병 훈련소(13016): 「Each ally you control」이라 조종자 플레이 영역 기준.
            if ((ControllerOf(ally) ?? Active).Play.Any(c => c.Def.Code == "13016" && !IsTextBlanked(c))) v += 1;
            return v;
        }

        private int V192AllyThwBonus(Card ally)
        {
            int v = 0;
            switch (ally.Def.Code)
            {
                case "12013": if (!IsTextBlanked(ally) && ally.Attachments.Any(a => a.Def != null && a.Def.Kind == CardType.Upgrade)) v += 1; break;   // 로닌 — 업그레이드가 장착된 동안만 (근사5: 본문 무효면 보정 없음)
                case "13002": if ((ControllerOf(ally) ?? Active).IsTiny && !IsTextBlanked(ally)) v += 1; break;     // 앤트맨(동료) — 조종자 기준
                // 구간13 — 13019 스파이더맨의 TempThw는 AllyThwBonus가 이미 더한다.
                // 여기서 또 더해 저지 +2가 +4로 이중 가산되고 있었다(공격 쪽은 단일).
            }
            return v;
        }

        /// <summary>기본 공격이 관통을 얻는가 — 레드 룸 훈련(타이니) · 무력.</summary>
        private bool V192BasicAttackPiercing()
        {
            if (IsTiny && Play.Any(c => c.Def.Code == "13008" && !IsTextBlanked(c))) return true;
            if (Play.Any(c => c.Def.Code == "14029" && !IsTextBlanked(c))) return true;
            return false;
        }

        // ══════════════════════════════════════════════ 이벤트 처리기


        /// <summary>비용 없이 손패의 카드를 플레이한다(혼돈 마법).</summary>
        public void PlayCardFree(Card card, bool fromHand = true)
        {
            if (card == null || !Hand.Contains(card)) return;
            // 큰 변경(2026-12-25) 소유/조종 분리 — PlayCard와 같은 규칙:
            // 소유자는 덮지 않고, 비어 있을 때만 낸 플레이어로 채운다.
            if (card.Owner == null) card.Owner = Active;
            ExecuteCard(card, new PaymentResult(), null, fromHand);
        }

        /// <summary>지금 낼 수 있는 자원 수(대략).</summary>
        public int MaxPayable()
        {
            return BuildPaymentOptions(null).Sum(o => o.Value);
        }

        /// <summary>빌런이 암약한다(스칼라 카드용).</summary>
        internal void VillainSchemeAct()
        {
            if (Villain == null || Villain.Exhausted) return;
            Villain.Exhausted = true;
            PlaceThreat(MainScheme, VillainScheme, Villain.Def.Ko, activationThreat: true, sourceCharacter: Villain);   // 구간9 근사 — 크루 암약 리다이렉트
        }

        // ══════════════════════════════════════════════ 업그레이드·서포트 능력


        /// <summary>히어로와 특성을 공유하는 손패 카드인가.</summary>
        internal bool SharesTraitWithHero(Card h)
        {
            if (h == null || HeroDef == null) return false;
            foreach (string t in TraitList(h.Def.Traits))
                if (TraitList(HeroDef.Traits).Contains(t)) return true;
            return false;
        }

        /// <summary>자원 조건(pp/mm/ee/emp)을 지불한다. 취소하면 false.</summary>
        internal bool V192PayNeed(string title, string need, Card source)
        {
            var req = new PaymentRequest
            {
                Title = title,
                Message = "",
                Card = source != null ? source.Def : null,
                Cost = need.Length,
                RequireMix = need,
                CancelLabel = "취소"
            };
            req.Options.AddRange(BuildPaymentOptions(null));
            PaymentResult pay = Pay(req);
            if (pay == null || pay.Cancelled) { Say(title + ": 취소"); return false; }
            if (!PaymentMeets(req, pay))
            {
                Say($"{title}: 자원이 부족합니다.");
                Ui.Sound(SoundKind.Bad);
                return false;
            }
            ApplyPayment(pay, pay.Total);
            return true;
        }

        // ══════════════════════════════════════════════ 조우 카드 (캉 제외)


        /// <summary>스칼렛 위치(동료 14002) — 기본 능력 사용 시 조우 덱 카드의 부스트 아이콘만큼 +.</summary>
        public int V192SWAllyBonus(Card ally, string kind)
        {
            if (ally == null || ally.Def.Code != "14002" || GameEnded || IsTextBlanked(ally)) return 0;   // 웨이브2 재검사 — 본문 무효면 난입 없음
            var p = new ChoicePrompt
            {
                Title = "스칼렛 위치",
                Message = "기본 능력을 사용합니다. 조우 덱 맨 위 카드를 버리고 그 부스트 아이콘만큼 이번 사용에 +할까요?",
                PreviewCode = "14002",
                Mode = ChoiceMode.Interrupt,
                CancelLabel = "넘어간다"
            };
            p.Add("카드를 버리고 부스트 아이콘만큼 +");
            if (Choose(p) != 0) return 0;
            Card c;
            // 구간14 확정1 — 버린 카드의 아이콘 세기에 다음 진화(+1)·문장(±1)·
            //   혼돈 통제(대체) 보정이 모두 걸린다(FFG #203). 옛 수동 문장 처리는
            //   공용 보정과 중복이라 제거했다.
            int n = V192DiscardTopBoost(out c);
            // v3.15.5 — 조우 덱 맨 위에서 어떤 카드가 나왔는지 화면으로 보여 준다(부스트 아이콘을 세는 근거).
            if (c != null)
            {
                int printed = Math.Max(0, c.Def.Boost);
                string corr = n != printed ? $" (인쇄 {printed}개에서 보정)" : "";
                string star = HasStarBoostIcon(c.Def) ? ", ★ 효과는 실행하지 않음" : "";
                string kindKo = kind == "attack" ? "공격" : kind == "defense" ? "방어" : "저지";
                // 캡션에 "부스트"를 넣으면 모바일이 실행되지 않는 ★ 효과 본문을 띄우므로 [boost]로 적는다.
                Ui.RevealTaken(new List<Card> { c }, $"스칼렛 위치 — [boost] 아이콘 {n}개{corr} → {kindKo} +{n}{star}");
            }
            Say($"스칼렛 위치: {(kind == "attack" ? "공격" : kind == "defense" ? "방어" : "저지")} +{n}");
            return n;
        }


        /// <summary>동료가 공격·저지한 뒤 — 파워 글러브.</summary>
        /// <param name="hadPowerGloves">v3.15.16 — 공격 직전 파워 글러브(12017)가 장착돼 있었는지.
        /// 보복으로 동료가 격파되면 장착물이 함께 버려져 아래 장착 검사가 실패하므로, AllyAttack이
        /// 보복 전에 확정해 넘긴다. 사용자 결정 2026-12-12: 보복으로 쓰러져도 "공격한 뒤" 반응 해결.</param>
        public void V192AfterAllyAction(Card ally, string kind, Card target, bool hadPowerGloves = false)
        {
            if (ally == null || GameEnded) return;
            if (hadPowerGloves || ally.Attachments.Any(a => a.Def.Code == "12017" && !IsTextBlanked(a)) || (ally.Host != null && ally.Host.Def.Code == "12017" && !IsTextBlanked(ally.Host)))
            {
                Card t = PickEnemy("파워 글러브 — 피해 1", true, true, true);
                if (t != null)
                {
                    Say($"{ally.Name}의 파워 글러브: {t.Name}에게 피해 1");
                    DealDamage(t, 1, false, "파워 글러브");
                }
            }
        }

        /// <summary>하수인이 등장했을 때 — 매복 · 마더스 오더 등.</summary>
        public void V192OnMinionEnter(Card m)
        {
            if (m == null || GameEnded) return;
            // 매복 (13017) — 하수인과 교전하게 되면 버리고 피해 3
            // 구간13 — 「당신」은 교전 상대 플레이어다. 2인에서 다른 플레이어와
            // 교전하게 된 하수인에도 그 플레이어의 매복이 제시된다(히어로 형태일 때).
            PlayerState engaged = m.EngagedWith ?? Active;
            if (engaged == null || engaged.Form != Form.Hero) return;
            using (As(engaged))
            {
                foreach (Card lie in Play.Where(c => c.Def.Code == "13017" && !IsTextBlanked(c)).ToList())
                {
                    if (GameEnded) break;
                    var p = new ChoicePrompt
                    {
                        Title = "매복",
                        Message = $"{Josa.Iga(m.Name)} 교전하게 되었습니다. 매복을 버리고 피해 3을 줄까요?",
                        PreviewCode = "13017",
                        CancelLabel = "넘어간다"
                    };
                    p.Add("버리고 피해 3");
                    if (Choose(p) != 0) continue;
                    DiscardFromPlay(lie, "매복");
                    // 구간13 재검수 — 원문은 Hero Response (attack)이라 공격 능력이다.
                    // 기절한 히어로가 발동하면 기절을 버리는 것으로 대체되고 피해는 없고,
                    // 살아남은 하수인의 보복도 공격 뒤에 발동한다.
                    if (Identity != null && Identity.Stunned)
                    {
                        Identity.Status &= ~Status.Stunned;
                        Say("매복: 기절 상태라 공격 대신 기절을 버립니다.");
                    }
                    else if (Minions.Contains(m)) StrikeAndRetaliate(Identity, m, 3, "매복", false);
                    AfterPreparationTriggered(lie, engaged);   // 구간10 근사1 — 위도우메이커·합성 슈트 통지
                }
            }
        }

        /// <summary>하수인이 격파된 뒤 — 와스프(타이니) · 승리의 순간 · 캠페인 개량 공격.
        /// 2026-12-26 — 전부 선택 반응이라 공개 과정 중이면 강제 반응 뒤로 연기한다
        /// (직접 Choose로 끼어들어 강제 반응보다 먼저 해결되던 문제, 포로 수용소 제보).
        /// 격파자 판정은 연기 시점에 캡처한다(플러시 때 전역값이 바뀌어 있을 수 있다).</summary>
        public void V192AfterMinionDefeated(Card m)
        {
            if (GameEnded) return;
            PlayerState owner = Active;
            bool credit = LastMinionDefeatCredit == Active;
            bool byIdentity = LastMinionDefeatByIdentityOrEvent;
            if (TryDeferRevealResponse("하수인 격파 반응", "하수인이 격파된 뒤",
                    () => { using (As(owner)) V192AfterMinionDefeatedNow(credit, byIdentity); return true; }))
                return;
            V192AfterMinionDefeatedNow(credit, byIdentity);
        }

        private void V192AfterMinionDefeatedNow(bool credit, bool byIdentity)
        {
            if (GameEnded) return;
            // 웨이브2 재검사 — 작지만 강하다는 선택 반응이고, 와스프/내 이벤트가 격파했을 때만.
            // 구간13 — 격파자 플레이어뿐 아니라 격파 주체(와스프 본인/플레이한 이벤트)까지
            // 본다. 동료 공격·서포트 효과로 격파하면 발동하지 않는다.
            if (HeroIs("13001a") && IsTiny && Villain != null && credit &&
                byIdentity && !IsTextBlanked(Identity))   // 구간13 재검수 — 아이덴티티 본문 무효
            {
                var p = new ChoicePrompt
                {
                    Title = "작지만 강하다",
                    Message = "하수인을 격파했습니다. 빌런에게 피해 1을 줄까요?",
                    PreviewCode = "13001a",
                    CancelLabel = "넘어간다"
                };
                p.Add("빌런에게 피해 1");
                if (Choose(p) == 0)
                {
                    Say("작지만 강하다: 하수인 격파 → 빌런에게 피해 1");
                    DealDamage(Villain, 1, false, "작지만 강하다");
                }
            }
            // 웨이브2 재검사 — "After you defeat a minion": 내가 격파했을 때만 제시한다.
            if (credit && Form == Form.Hero) OfferCampaignImprovedDraw("04160b", "하수인 격파");
        }

        /// <summary>부가 음모가 격파된 뒤 — 와스프(타이니) · 캠페인 개량 저지.
        /// 2026-12-26 — 전부 선택 반응이라 공개 과정 중이면 강제 반응(격파될 때·
        /// 동료 등장 강제 반응) 뒤로 연기한다. 전에는 직접 Choose로 끼어들어
        /// 포로 수용소(04141) 강제 효과로 나온 문 나이트(56002) 강제 반응보다
        /// 개량 저지 창이 먼저 떴고, 그 탭이 다음 강제 탐색 창 취소로 새면
        /// 강제 반응이 사라졌다. 격파자 판정은 연기 시점에 캡처한다.</summary>
        public void V192AfterSideSchemeDefeated(Card scheme)
        {
            if (GameEnded) return;
            PlayerState owner = Active;
            bool credit = LastSchemeDefeatCredit == Active;
            bool byIdentity = LastSchemeDefeatByIdentityOrEvent;
            if (TryDeferRevealResponse("부가 음모 격파 반응", "부가 음모가 격파된 뒤",
                    () => { using (As(owner)) V192AfterSideSchemeDefeatedNow(credit, byIdentity); return true; }))
                return;
            V192AfterSideSchemeDefeatedNow(credit, byIdentity);
        }

        private void V192AfterSideSchemeDefeatedNow(bool credit, bool byIdentity)
        {
            if (GameEnded) return;
            // 웨이브2 결정 34 — 부가 음모 격파 출처 추적(LastSchemeDefeatCredit)으로
            // 본인이 격파했을 때만 제시한다.
            if (HeroIs("13001a") && IsTiny && Villain != null && credit &&
                byIdentity && !IsTextBlanked(Identity))   // 구간13 — 동료 저지·서포트 효과 격파 제외 + 재검수 본문 무효
            {
                var p = new ChoicePrompt
                {
                    Title = "작지만 강하다",
                    Message = "부가 음모를 격파했습니다. 빌런에게 피해 1을 줄까요?",
                    PreviewCode = "13001a",
                    CancelLabel = "넘어간다"
                };
                p.Add("빌런에게 피해 1");
                if (Choose(p) == 0)
                {
                    Say("작지만 강하다: 부가 음모 격파 → 빌런에게 피해 1");
                    DealDamage(Villain, 1, false, "작지만 강하다");
                }
            }
            // 웨이브2 결정 34 — "After you defeat a side scheme": 격파 출처가 본인일 때만.
            if (credit) OfferCampaignImprovedDraw("04159b", "부가 음모 격파");
        }

        // ══════════════════════════════════════════════ 캠페인 개량 업그레이드 (TODO 3)

        /// <summary>
        /// 개량 캠페인 업그레이드(04159b~04162b)의 '소진 → 카드 1장' 반응.
        /// 조건이 맞으면 소진하고 1장을 뽑는다.
        /// </summary>
        public void OfferCampaignImprovedDraw(string code, string reason)
        {
            if (GameEnded) return;
            // 2026-12-26 — 선택 반응이라 공개 과정 중이면 강제 반응 뒤로 연기한다
            // (방어·회복·하수인 격파 경로 포함, 소유자는 연기 시점에 캡처).
            PlayerState owner = Active;
            if (TryDeferRevealResponse("개량 업그레이드", reason + " 뒤",
                    () => { using (As(owner)) OfferCampaignImprovedDrawNow(code, reason); return true; }))
                return;
            OfferCampaignImprovedDrawNow(code, reason);
        }

        private void OfferCampaignImprovedDrawNow(string code, string reason)
        {
            if (GameEnded) return;
            Card up = Play.FirstOrDefault(c => c.Def.Code == code && !c.Exhausted && !IsTextBlanked(c));
            if (up == null) return;
            var p = new ChoicePrompt
            {
                Title = up.Name,
                Message = $"{reason} — 이 카드를 소진하고 카드 1장을 뽑을까요?",
                PreviewCode = code,
                CancelLabel = "넘어간다"
            };
            p.Add("소진하고 1장 뽑기");
            if (Choose(p) != 0) return;
            up.Exhausted = true;
            DrawToHand(1);
            Say($"{up.Name}: 소진 → 카드 1장");
        }

        // ══════════════════════════════════════════════ 의무 카드 (캉)

        /// <summary>캉의 의무 카드 — 일상 행동으로 자원을 버리고 해제한다.</summary>
        public bool V192ActivateObligation(Card c)
        {
            if (Form != Form.AlterEgo)
            {
                Say($"{c.Name}의 '일상 행동'은 일상 형태에서만 사용할 수 있습니다.");
                Ui.Sound(SoundKind.Deny);
                return true;
            }
            if (SideSchemes.Any(s => s.Def.Code == "11022"))
            {
                Say("오염된 시간의 흐름 때문에 의무 카드의 일상 행동을 사용할 수 없습니다.");
                Ui.Sound(SoundKind.Deny);
                return true;
            }
            string need = c.Def.Code == "11018" ? "physical" : c.Def.Code == "11019" ? "mental" : c.Def.Code == "11021" ? "energy" : "any";
            if (c.Def.Code == "11049")
            {
                // 웨이브2 재검사 — 일상 행동: 손패에서 무작위 카드 1장을 버림 → 이 의무를 버린다.
                if (Hand.Count == 0) { Say("캉에 대한 두려움: 버릴 손패가 없습니다."); Ui.Sound(SoundKind.Bad); return true; }
                DiscardFromHand(Hand[Rng.Next(Hand.Count)], "캉에 대한 두려움");
            }
            if (c.Def.Code == "11020")
            {
                var cands = Hand.Where(h => DeckRules.IsHeroSpecific(h.Def)).ToList();
                if (cands.Count == 0) { Say("능력 상실: 손패에 히어로 전용 카드가 없습니다."); Ui.Sound(SoundKind.Bad); return true; }
                Card pick = cands.Count == 1 ? cands[0] : PickCharacter("능력 상실 — 버릴 카드", cands);
                if (pick == null) return true;
                DiscardFromHand(pick, "능력 상실");
            }
            else if (c.Def.Code != "11049" && !V192DiscardResourceFromHand(need, c.Name))
            {
                return true;
            }
            // 이 카드 아래의 뒷면 카드를 버린다
            foreach (Card a in c.Attachments.ToList())
            {
                c.Attachments.Remove(a);
                ResetCard(a);
                a.Zone = Zone.Discard;
                Discard.Add(a);
                Say($"{Josa.Eul(a.Name)} 버립니다.");
            }
            DiscardFromPlay(c, c.Name);
            Say($"{c.Name}: 의무 카드를 버렸습니다.");
            return true;
        }
    }
}
