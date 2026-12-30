using System;
using System.Collections.Generic;
using System.Linq;

namespace MarvelChampionsPC.Engine
{
    /// <summary>
    /// v1.7.0 Wave 1 — 캡틴 아메리카 · 미즈 마블 · 그린 고블린(위험한 사업 · 돌연변이 화학식) · 모듈러 4종.
    /// 기존 엔진(코어 세트)은 카드 코드별 처리를 각 파일에 두고, 이 파일은 Wave 1 카드만 다룬다.
    /// </summary>
    public sealed partial class Game
    {
        // ────────────────────────────────────────── 공용 상태

        /// <summary>언론 보도 — '공개될 때'를 두 번 해결하는 중인가(재귀 방지).</summary>
        private bool _mediaRepeat;
        /// <summary>이번 활성화에 빌런이 받는 추가 부스트 카드(위협·부스트 카드 효과).</summary>
        public int VillainExtraBoostCards;

        public bool IsWave1Hero
        {
            get { return HeroDeck != null && HeroDeck.Pack == "wave1"; }
        }

        // ══════════════════════════════════════════ 1. 캡틴 아메리카 / 미즈 마블 — 지속 능력

        /// <summary>스티브 로저스의 '살아 있는 전설' — 이번 라운드 첫 동료 비용 -1.</summary>
        /// <remarks>v3.15.6 — 03001b(스티브 로저스 면)의 지속 능력은 **일상 형태 전용**이다.
        ///  히어로 형태에서는 할인을 주지 않는다(원문: 스티브 로저스 면의 지속 능력).</remarks>
        public int Wave1CostReduction(CardDef def)
        {
            if (def == null) return 0;
            int r = 0;
            if (def.Kind == CardType.Ally && AlterDef != null &&
                AlterDef.Code == "03001b" && Form == Form.AlterEgo && !AllyDiscountUsed) r += 1;
            if (def.Kind == CardType.Ally && AvengerAllyDiscount > 0 &&
                HasTraitForDef(def, "Avenger")) r += AvengerAllyDiscount;   // 잔존 근사 30 — 부여 [[어벤져]] 포함
            return Math.Min(r, Math.Max(0, def.Cost));
        }

        /// <summary>비용을 지불한 뒤 할인 표시를 소모한다.</summary>
        public void ConsumeWave1Discount(CardDef def)
        {
            if (def == null) return;
            // v3.15.20 — 할인은 일상 형태에서만 받지만, '이번 라운드 처음 플레이하는 동료'
            //  판정은 형태와 무관하다. FAQ Appendix IV(Steve Rogers): 캡틴 아메리카 형태로
            //  동료를 먼저 플레이한 뒤 스티브 로저스로 바꿔도 다음 동료에 할인이 붙지 않는다.
            //  (전에는 히어로 형태로 낸 첫 동료가 판정을 소모하지 않아 두 번째 동료가 할인됐다.)
            if (def.Kind == CardType.Ally && AlterDef != null && AlterDef.Code == "03001b")
                AllyDiscountUsed = true;
            if (def.Kind == CardType.Ally && HasTraitForDef(def, "Avenger")) AvengerAllyDiscount = 0;
        }

        /// <summary>잔존 근사 29·30 — 실물 기준 소모(부여 [[어벤져]] 포함).</summary>
        public void ConsumeWave1Discount(Card card)
        {
            if (card == null || card.Def == null) return;
            if (card.Def.Kind == CardType.Ally && AlterDef != null && AlterDef.Code == "03001b")
                AllyDiscountUsed = true;
            if (card.Def.Kind == CardType.Ally && HasTrait(card, "Avenger")) AvengerAllyDiscount = 0;
        }

        /// <summary>히어로/일상 고유 행동 — 캡틴 아메리카, 카말라 칸.</summary>
        public bool Wave1HeroSpecial()
        {
            if (!RequirePlayerPhase()) return true;
            if (HeroDef.Code == "03001a")
            {
                if (Form != Form.Hero) { Say("'난 하루 종일이라도 할 수 있어!'는 히어로 형태에서만 사용할 수 있습니다."); return true; }
                // v3.15.6 — 꽁꽁 묶인(02048): 장착된 캐릭터는 준비될 수 없다.
                if (TiedUpInPlay) { Say("꽁꽁 묶인: 캡틴 아메리카는 준비될 수 없습니다."); Ui.Sound(SoundKind.Deny); return true; }
                // v3.15.17 — Limit once per 공용 게이트로 이관(RRG p.26-27). 차감은 카드 버린 뒤(옛 플래그 자리)에서 한다.
                if (!LimitUsage.CanUse(Cards.LimitRegistry.ForAbility("03001a", "all-day"), Identity, Active)) { Say("이 능력은 라운드당 1회만 사용할 수 있습니다."); Ui.Sound(SoundKind.Deny); return true; }
                if (Hand.Count == 0) { Say("버릴 손패가 없습니다."); Ui.Sound(SoundKind.Deny); return true; }
                var p = new ChoicePrompt
                {
                    Title = "난 하루 종일이라도 할 수 있어!",
                    Message = "손에서 버릴 카드를 고르세요. 캡틴 아메리카가 준비됩니다.",
                    PreviewCode = "03001a",
                    Mode = ChoiceMode.TargetHand,
                    CancelLabel = "취소"
                };
                foreach (Card h in Hand) p.Add(h.Name, h);
                int i = Choose(p);
                if (i < 0) return true;
                Card drop = (Card)p.Options[i].Tag;
                DiscardFromHand(drop);
                // v3.15.17 — Limit once per 공용 게이트로 이관(RRG p.26-27).
                LimitUsage.TryConsume(Cards.LimitRegistry.ForAbility("03001a", "all-day"), Identity, Active);
                HeroAbilityUsed = true;
                TryReady(Identity, "카드 효과");   // 구간12 — 11016 등 준비 대체·금지 적용
                Say($"난 하루 종일이라도 할 수 있어!: {Josa.Eul(drop.Name)} 버리고 캡틴 아메리카 준비!");
                Ui.Animate(AnimKind.Banner, null, "준비!");
                Ui.Refresh();
                return true;
            }
            if (AlterDef.Code == "05001b")
            {
                if (Form != Form.AlterEgo) { Say("십 대의 기운은 일상 형태에서만 사용할 수 있습니다."); return true; }
                // v3.15.17 — Limit once per 공용 게이트로 이관(RRG p.26-27).
                if (!LimitUsage.CanUse(Cards.LimitRegistry.ForAbility("05001b", "teen-spirit"), Identity, Active)) { Say("십 대의 기운은 라운드당 1회만 사용할 수 있습니다."); Ui.Sound(SoundKind.Deny); return true; }
                LimitUsage.TryConsume(Cards.LimitRegistry.ForAbility("05001b", "teen-spirit"), Identity, Active);
                HeroAbilityUsed = true;
                Card found = null;
                var discardedList = new List<Card>();
                // v3.15.19 — 원문은 '덱 맨 위에서 미즈 마블 카드가 버려질 때까지'다. 덱이 비면
                //  버린 더미를 섞어 계속 버리는 것이 아니라 거기서 멈추고, 덱 재순환 규칙대로
                //  버린 더미를 섞어 새 덱을 만들고 뒷면 조우 카드 1장을 받는다(RRG 덱 소진).
                //  (전에는 방금 버린 카드까지 섞어 다시 버려, 미즈 마블 카드가 덱에 없으면
                //   상한 60장까지 반복하고 버린 더미에 있던 카드도 찾을 수 있었다.)
                while (Deck.Count > 0)
                {
                    Card top = Deck[0];
                    Deck.RemoveAt(0);
                    // 봇 검수 — 거울의 미로 강제 난입(덱에서 조우 카드 버리기).
                    if (SmMazeOfMirrorsInterrupt(top)) continue;
                    Say($"십 대의 기운: {Josa.Eul(top.Name)} 버립니다.");
                    if (top.Def.Set == "ms_marvel" && top.Def.Code != AlterDef.Code)
                    {
                        found = top;
                        top.Zone = Zone.Hand;
                        EnterHand(Active, top);
                        Say($"십 대의 기운: 미즈 마블 카드 {Josa.QEul(top.Name)} 손에 넣습니다.");
                        break;
                    }
                    top.Zone = Zone.Discard;
                    Discard.Add(top);
                    discardedList.Add(top);
                }
                if (Deck.Count == 0 && Discard.Count > 0)
                    RefillPlayerDeckIfEmpty();   // 2026-12-24 — 공용 재순환(해결 중 이벤트 제외)
                if (discardedList.Count > 0) Ui.RevealTaken(discardedList, found != null
                    ? $"십 대의 기운 — 미즈 마블 카드 '{found.Name}'을(를) 찾아 손에 넣음 (버린 카드 {discardedList.Count}장)"
                    : $"십 대의 기운 — 미즈 마블 카드를 찾지 못함 (버린 카드 {discardedList.Count}장)");
                if (found == null) Say("십 대의 기운: 미즈 마블 카드를 찾지 못했습니다.");
                Ui.Refresh();
                return true;
            }
            return false;
        }

        // ══════════════════════════════════════════ 2. 결제 — 자원 업그레이드

        /// <summary>플레이 영역의 '자원' 업그레이드를 결제 후보로 추가한다.</summary>
        public void AddWave1ResourceOptions(List<ResourceOption> opts, Card playing)
        {
            foreach (Card c in Play)
            {
                if (c.Exhausted || IsTextBlanked(c)) continue;
                string code = c.Def.Code;
                string type = null;
                string label = c.Name;
                // v3.15.19 — 03010만 '<b>Resource</b>'이고 03034·05024·05009는 '<b>Hero Resource</b>'라
                //  히어로 형태에서만 자원을 생성한다. (전에는 일상 형태에서도 쓸 수 있었다.)
                if (code == "03010") { type = "physical"; label += " (육체 1)"; }
                else if (code == "03034") { if (Form != Form.Hero || c.Counters <= 0) continue; type = "mental"; label += $" (정신 1, 카운터 {c.Counters})"; }
                else if (code == "05024") { if (Form != Form.Hero || c.Counters <= 0) continue; type = "energy"; label += $" (에너지 1, 카운터 {c.Counters})"; }
                else if (code == "05009")
                {
                    if (Form != Form.Hero || playing == null || playing.Def.Kind != CardType.Event) continue;
                    type = "wild"; label += " (만능 1, 이벤트)";
                }
                else continue;
                opts.Add(new ResourceOption
                {
                    Id = "upg:" + c.Uid,
                    Label = label,
                    Type = type,
                    Value = 1,
                    Card = c,
                    Source = "upgrade"
                });
            }
        }

        // ══════════════════════════════════════════ 3. 이벤트

        // v2.1 3단계-① — Wave 1 플레이어 이벤트(03006·03015·03017·03016)는 새 카드 등록 시스템
        // (`Cards/Handlers/Wave1Handlers.cs`)으로 이관했다. 여기에 남은 처리는 없다.

        /// <summary>
        /// 내가 조종하는 카드 찾기 — 플레이 영역과 아이덴티티 장착을 모두 본다(v1.8.3).
        /// (커져라!·작아져라!가 어디에 붙어 있든 발동하게.)
        /// </summary>
        public Card FindOwned(string code)
        {
            Card c = Play.FirstOrDefault(x => x.Def.Code == code && !x.Exhausted);
            if (c != null) return c;
            if (Identity != null)
                c = Identity.Attachments.FirstOrDefault(x => x.Def.Code == code && !x.Exhausted);
            return c;
        }

        /// <summary>웨이브 1 이벤트의 지속 업그레이드 난입 — 커져라! / 작아져라!.</summary>
        public void OfferEventBoost(Card eventCard)
        {
            EventDamageBonus = 0;
            EventThreatBonus = 0;
            AttackEnergyBonusPending = 0;   // 구간53 — 이전 이벤트 잔여가 새지 않게
            Active._bonusDamageName = "";
            Active._bonusThreatName = "";
            // v3.15.19 — 커져라!(05010)·작아져라!(05011)는 모두 '<b>Hero Interrupt</b>'라
            //  일상 형태에서 [[공격]]/[[저지]] 이벤트를 플레이해도 발동하지 않는다.
            if (Form != Form.Hero) return;
            _bonusSource = eventCard.Def.Ko;
            if (HasTrait(eventCard, "Attack"))
            {
                Card emb = FindOwned("05010");
                if (emb != null)
                {
                    var p = new ChoicePrompt
                    {
                        Title = "커져라!",
                        Message = $"{Josa.QIga(eventCard.Name)} 주는 피해를 2 늘릴까요? (커져라! 소진)",
                        PreviewCode = "05010",
                        CancelLabel = "넘어간다"
                    };
                    p.Add("커져라! 사용 — 피해 +2");
                    p.Add("넘어간다");
                    if (Choose(p) == 0)
                    {
                        emb.Exhausted = true;
                        EventDamageBonus = 2;
                        Active._bonusDamageName = "커져라!";
                        Say("커져라!: 이번 이벤트의 피해 +2");
                        Ui.Animate(AnimKind.Banner, null, "커져라!");
                    }
                }
            }
            W6OfferCoupDeGraceForAttackEvent(eventCard);   // 구간32 P1
            if (HasTrait(eventCard, "Thwart"))
            {
                Card sh = FindOwned("05011");
                if (sh != null)
                {
                    var p = new ChoicePrompt
                    {
                        Title = "작아져라!",
                        Message = $"{Josa.QIga(eventCard.Name)} 제거하는 위협을 2 늘릴까요? (작아져라! 소진)",
                        PreviewCode = "05011",
                        CancelLabel = "넘어간다"
                    };
                    p.Add("작아져라! 사용 — 위협 +2");
                    p.Add("넘어간다");
                    if (Choose(p) == 0)
                    {
                        sh.Exhausted = true;
                        EventThreatBonus = 2;
                        Active._bonusThreatName = "작아져라!";
                        Say("작아져라!: 이번 이벤트가 제거하는 위협 +2");
                        Ui.Animate(AnimKind.Banner, null, "작아져라!");
                    }
                }
            }
        }

        /// <summary>이벤트의 피해 보정을 적용한다 — 그 이벤트가 해결되는 동안 모든 피해에 적용된다.</summary>
        public int ApplyEventDamageBonus(int amount, string source)
        {
            if (EventDamageBonus > 0 && IsBonusSource(source))
            {
                Say($"{(string.IsNullOrEmpty(Active._bonusDamageName) ? "이벤트 피해 보정" : Active._bonusDamageName)}: 피해 +{EventDamageBonus}");
                return amount + EventDamageBonus;
            }
            return amount;
        }

        /// <summary>이벤트의 위협 보정을 적용한다 — 그 이벤트가 해결되는 동안 모든 위협 제거에 적용된다.</summary>
        public int ApplyEventThreatBonus(int amount, string source)
        {
            if (EventThreatBonus > 0 && IsBonusSource(source))
            {
                Say($"{(string.IsNullOrEmpty(Active._bonusThreatName) ? "이벤트 위협 보정" : Active._bonusThreatName)}: 위협 제거 +{EventThreatBonus}");
                return amount + EventThreatBonus;
            }
            return amount;
        }

        /// <summary>이 피해·위협이 지금 해결 중인 이벤트에서 나온 것인가.</summary>
        private bool IsBonusSource(string source)
        {
            if (string.IsNullOrEmpty(_bonusSource) || string.IsNullOrEmpty(source)) return false;
            return source == _bonusSource || source.StartsWith(_bonusSource, StringComparison.Ordinal);
        }

        /// <summary>이벤트 해결이 끝났다 — 커져라!·작아져라! 보정을 거둔다.</summary>
        public void EndEventBoost()
        {
            if (EventDamageBonus > 0 || EventThreatBonus > 0)
                Say("이벤트 해결 종료 — 피해·위협 보정이 끝납니다.");
            EventDamageBonus = 0;
            EventThreatBonus = 0;
            AttackEnergyBonusPending = 0;   // 구간53 — 피해 없이 끝난 이벤트의 +1은 소멸
            Active._bonusDamageName = "";
            Active._bonusThreatName = "";
            _bonusSource = "";
            W6CoupEventOverkill = false;   // 구간32 P1
        }

        /// <summary>미즈 마블의 '형태 유전' — 이벤트를 손으로 되돌린다.</summary>
        public void OfferMorphogenetics(Card eventCard)
        {
            if (HeroDef == null || HeroDef.Code != "05001a") return;
            if (Form != Form.Hero || Identity == null || Identity.Exhausted) return;
            if (IsTextBlanked(Identity)) return;   // 구간8 재검수 — 아이덴티티 본문 무효면 형태 유전 없음
            if (HeroTriggersBlocked) return;   // v3.5 27153
            if (eventCard == null) return;
            // 코어 확인 필요 정리 — 01012·01013처럼 특성이 한글로 들어온 카드도 별칭으로 판정한다.
            if (!HasTrait(eventCard, "Attack") && !HasTrait(eventCard, "Thwart")
                && !HasTrait(eventCard, "Defense")) return;
            if (!Discard.Contains(eventCard)) return;
            var p = new ChoicePrompt
            {
                Title = "형태 유전",
                Message = $"{Josa.QEul(eventCard.Name)} 손으로 되돌릴까요? (미즈 마블 소진)",
                PreviewCode = "05001a",
                // 출처는 방금 플레이한 이벤트가 아니라 미즈 마블 본인이다.
                // 이 창은 이벤트 플레이 범위(EffectScope=이벤트 카드) 안에서 뜨고
                // 제목이 카드명이 아닌 능력명이라, 명시하지 않으면 FillEffectSource가
                // 바깥 이벤트(몰래 지나가기 등)를 출처로 실어 반응 창에 그 카드가 뜬다.
                EffectSource = "미즈 마블",
                EffectSourceCode = "05001a",
                CancelLabel = "넘어간다"
            };
            p.Add("형태 유전 사용 — 이벤트를 손으로");
            p.Add("넘어간다");
            if (Choose(p) != 0) return;
            Discard.Remove(eventCard);
            ResetCard(eventCard);
            eventCard.Zone = Zone.Hand;
            EnterHand(Active, eventCard);
            Identity.Exhausted = true;
            Say($"형태 유전: {Josa.Eul(eventCard.Name)} 손으로 되돌립니다. (미즈 마블 소진)");
            Ui.Animate(AnimKind.Banner, null, "형태 유전!");
            Ui.Refresh();
        }

        // ══════════════════════════════════════════ 4. 업그레이드 · 서포트

        /// <summary>Wave 1 업그레이드/서포트의 행동 — 처리했으면 true.</summary>
        /// <remarks>
        /// v2.1 3단계-① — Wave 1 의 발동 카드(03019·03034·05024·03010·05006·05007·05009·02048·02049)는
        /// 새 카드 등록 시스템(`Cards/Handlers/Wave1Handlers.cs`)으로 이관했다.
        /// 이 메서드에는 **소진 중인 카드는 발동할 수 없다**는 공용 관문만 남는다
        /// (등록 카드도 핸들러에서 같은 문구로 같은 관문을 건다).
        /// </remarks>
        public bool ActivateWave1(Card c)
        {
            if (c.Exhausted && c.Def.Code != "01068")
            {
                Say($"{Josa.Iga(c.Name)} 이미 소진되었습니다.");
                Ui.Sound(SoundKind.Deny);
                return true;
            }
            return false;
        }

        /// <summary>동료 격파 시 Wave 1 반응 — 레드 대거.</summary>
        public bool OfferRedDaggerSave(Card ally)
        {
            if (ally == null || ally.Def.Code != "05002" || IsTextBlanked(ally)) return false;   // 구간8 재검수 — 본문 무효면 난입 없음
            var opts = BuildPaymentOptions(null);
            if (opts.Count == 0) return false;
            var p = new ChoicePrompt
            {
                Title = "레드 대거",
                Message = "레드 대거가 격파되려 합니다. 서로 다른 종류의 자원 2개를 소비해 피해 2점을 주고 그를 손으로 되돌릴까요?",
                PreviewCode = "05002",
                CancelLabel = "넘어간다"
            };
            p.Add("사용한다 — 자원 2개 소비");
            p.Add("넘어간다");
            if (Choose(p) != 0) return false;
            // v1.9.1 (원칙 1) — 대상을 먼저 고른다. 자원을 낸 뒤 대상 선택을 취소해
            // 자원만 사라지는 일이 없도록, 지불은 대상이 정해진 뒤에 한다.
            Card target = PickEnemy("레드 대거 — 피해 2", true, true, true);   // 피해 효과는 공격이 아니다
            if (target == null) { Say("레드 대거: 대상이 없어 자원을 소비하지 않습니다."); return false; }
            var req = new PaymentRequest
            {
                Title = "레드 대거",
                Message = "서로 다른 종류의 자원 2개를 소비하세요.",
                Card = ally.Def,
                Cost = 2,
                CancelLabel = "취소"
            };
            req.Options.AddRange(opts);
            PaymentResult pay = Pay(req);
            if (pay == null || pay.Cancelled || pay.Total < 2) return false;
            // v3.15.6 — "서로 다른 종류의 자원 2개": 같은 종류 2개로는 살릴 수 없다.
            //  만능([wild])은 원하는 종류로 낼 수 있으므로, 그것으로 다른 종류를 채울 수 있으면 인정한다.
            // 구간8 재검수 — 자원 선택지 1개가 2개를 생성할 수 있으므로 개수가 아니라
            // 생성량으로 센다. 만능 2개는 서로 다른 두 종류로 지정할 수 있다.
            int distinctTypes = pay.Used.Where(o => o.Type != "wild" && o.Value > 0)
                .Select(o => o.Type).Distinct().Count();
            int wildUnits = pay.Used.Where(o => o.Type == "wild").Sum(o => o.Value);
            bool twoDifferent = distinctTypes >= 2 || (distinctTypes == 1 && wildUnits >= 1) || wildUnits >= 2;
            if (!twoDifferent) return false;
            ApplyPayment(pay, 2);
            DealDamage(target, 2, false, "레드 대거", true);
            // 전수조사 구간8 — 조종권이 넘어간 경우에도 소유자의 손으로 돌아간다(FAQ 01071).
            PlayerState daggerOwner = ally.Owner != null && Players.Contains(ally.Owner) ? ally.Owner : Active;
            foreach (PlayerState pp in Players) pp.Play.Remove(ally);
            // v3.15.19 — 손으로 돌아가면 장착물은 버려진다. (전에는 ResetCard가 목록만 비워
            //  장착 카드가 어느 구역에도 없이 사라졌다.)
            foreach (Card a in ally.Attachments.ToList()) DiscardFromPlay(a);
            ResetCard(ally);
            ally.Zone = Zone.Hand;
            EnterHand(daggerOwner, ally);
            Say("레드 대거: 자원을 소비해 소유자의 손으로 되돌아갑니다.");
            W92TryAbductReturnedAlly(ally);   // 구간49 A2 — 손행도 플레이 이탈이다
            Ui.Refresh();
            return true;
        }

        // ══════════════════════════════════════════ 5. 하수인 · 부가 음모 · 장착 · 배반

        /// <summary>Wave 1 하수인이 등장했을 때.</summary>
        /// <remarks>v2.1 3단계-① — 02007·02025 는 새 카드 등록 시스템(MinionEnter)으로 이관했다. 나머지는 인쇄 데이터만.
        /// v3.15.8 — `isRevealed` 를 그대로 넘겨 '찾아서 놓기'에는 공개 효과가 발동하지 않게 한다.</remarks>
        public void OnWave1MinionEnter(Card c, bool isRevealed = true)
        {
            Cards.CardSystem.TryMinionEnter(this, c, null, "kang", isRevealed);
        }

        /// <summary>Wave 1 하수인이 격파되었을 때.</summary>
        /// <remarks>v2.1 3단계-① — 02023·03029 는 새 카드 등록 시스템(MinionDefeat)으로 이관했다.</remarks>
        public void OnWave1MinionDefeated(Card minion)
        {
            Cards.CardSystem.TryMinionDefeat(this, minion);
        }

        /// <summary>Wave 1 부가 음모가 등장했을 때.</summary>
        /// <remarks>v2.1 3단계-① — 6종의 등장 효과는 새 카드 등록 시스템(SideSchemeEnter)으로 이관했다.
        /// v3.15.8 — `isRevealed` 를 넘겨 '플레이에 놓기'에는 '공개될 때' 능력이 발동하지 않게 한다.</remarks>
        public void OnWave1SideSchemeEnter(Card c, bool isRevealed = true)
        {
            Cards.CardSystem.TrySideSchemeEnter(this, c, "wave1", isRevealed);
        }

        /// <summary>부가 음모가 격파되었을 때 — 등록 핸들러 단일 디스패치.</summary>
        /// <remarks>v2.1 3단계-① — 02041·02028 은 새 카드 등록 시스템(SideSchemeDefeat)으로 이관했다.
        /// 봇 시뮬레이션 검수(2026-12-15) — 전에는 이 자리에서 팩 구분 없이(exceptPack: kang)
        /// 디스패치한 뒤 CompleteSideScheme 가 kang·gmw·CoreOnly·mojo 를 다시 불러, 팩 미지정·
        /// gmw 핸들러가 두 번 실행됐다(주빌리 복제·마스터 몰드 승리 영역 중복). pack=null 은
        /// 전 팩 + 정형 효과를 한 번에 실행하므로 이 호출 하나로 끝낸다. 팩별 재호출 금지.</remarks>
        public void OnWave1SideSchemeDefeated(Card scheme)
        {
            Cards.CardSystem.TrySideSchemeDefeat(this, scheme);
        }

        /// <summary>Wave 1 장착 카드의 부착 대상 처리 — 처리했으면 true.</summary>
        /// <remarks>
        /// v2.1 3단계-① — 장착 6종의 부착 대상은 새 카드 등록 시스템(Attach)으로 이관했다.
        /// v2.4 — 디스패치 자리를 `AttachEncounter` 의 옛 switch 위치 한 곳으로 모았다(이중 실행 방지).
        /// 이 메서드는 예전 호출부를 위한 진입점으로만 남긴다.
        /// </remarks>
        public bool AttachWave1(Card c)
        {
            return Cards.CardSystem.TryAttach(this, c);
        }

        /// <summary>꽁꽁 묶인 — 준비/형태 변경을 막는다.</summary>
        public bool TiedUpInPlay
        {
            get { return Play.Any(c => c.Def.Code == "02048" && !IsTextBlanked(c)); }   // 구간4 재검수 — 본문 무효면 제한 없음
        }

        /// <summary>구간4 — 꽁꽁 묶인이 붙은 플레이어의 아이덴티티 준비 잠금을 현재 플레이 영역과 맞춘다.
        /// 직접 대입(Identity.Exhausted = false) 준비 경로까지 전부 막기 위한 동기화다.
        /// 구간54 E7 — 사슬에 묶이다(55035)도 같은 잠금을 쓰므로 함께 계산한다
        /// (한쪽 동기화가 다른 쪽 잠금을 지우지 않게).</summary>
        public void SyncTiedUpLocks()
        {
            foreach (PlayerState p in Players)
            {
                if (p.Identity == null) continue;
                p.Identity.CannotReadyLocked =
                    p.Play.Any(c => c.Def != null && c.Def.Code == "02048" && !IsTextBlanked(c)) ||
                    p.Identity.Attachments.Any(a => a.Def != null && a.Def.Code == "55035" && !IsTextBlanked(a));
            }
        }

        /// <summary>Wave 1 배반 카드 효과 — 처리했으면 true.</summary>
        /// <remarks>v2.1 3단계-① — 배반 15종의 '공개될 때'는 새 카드 등록 시스템(Treachery)으로 이관했다.</remarks>
        public bool ResolveWave1Treachery(Card c)
        {
            // v2.5 — 이 자리는 팩 구분 없는 마지막 배반 디스패처다.
            //   캉 배반(`Pack = "kang"`)은 `ResolveV192Encounter` 가 공개 즉시 처리하므로 여기서는 뺀다
            //   (여기서도 처리하면 golden 뿐 아니라 실제 흐름에서도 두 번 실행된다).
            return Cards.CardSystem.TryTreachery(this, c, null, "kang");
        }

        /// <summary>Wave 1 의무 카드의 두 번째 선택지 — 처리했으면 true.</summary>
        /// <remarks>v2.1 3단계-① — 03026·05025 는 새 카드 등록 시스템(Obligation)으로 이관했다.</remarks>
        public bool ResolveWave1Obligation(Card c)
        {
            return Cards.CardSystem.TryObligation(this, c);
        }

        // ══════════════════════════════════════════ 7. 위험한 사업 — 악명 ↔ 광기

        public bool IsRiskyBusiness
        {
            get { return Scenario != null && Scenario.Key == "risky_business"; }
        }

        public bool IsNormanSide
        {
            get { return Villain != null && (Villain.Def.Code == "02001a" || Villain.Def.Code == "02002a" || Villain.Def.Code == "02003a"); }
        }

        public bool IsGoblinSide
        {
            get { return Villain != null && (Villain.Def.Code == "02001b" || Villain.Def.Code == "02002b" || Villain.Def.Code == "02003b"); }
        }

        /// <summary>플레이 영역의 범죄 조직 / 광기의 상태 환경 카드.</summary>
        public Card GoblinEnv
        {
            get { return Play.FirstOrDefault(c => c.Def.Code == "02006a" || c.Def.Code == "02006b"); }
        }

        public int Infamy
        {
            get
            {
                Card env = Play.FirstOrDefault(c => c.Def.Code == "02006a");
                return env == null ? 0 : env.Counters;
            }
        }

        public int Madness
        {
            get
            {
                Card env = Play.FirstOrDefault(c => c.Def.Code == "02006b");
                return env == null ? 0 : env.Counters;
            }
        }

        /// <summary>악명 카운터를 놓는다. 범죄 조직이 없으면(광기 상태) 대신 광기를 제거한다.</summary>
        public bool AddInfamy(int n)
        {
            Card env = Play.FirstOrDefault(c => c.Def.Code == "02006a");
            if (env == null) return false;
            env.Counters += n;
            Say($"범죄 조직: 악명 카운터 +{n} (총 {env.Counters})");
            Ui.Animate(AnimKind.Flash, env.Uid, null);
            Ui.Refresh();
            return true;
        }

        /// <summary>광기 카운터를 제거한다. 0이 되면 노먼 오스본으로 뒤집는다.</summary>
        public void RemoveMadness(int n)
        {
            Card env = Play.FirstOrDefault(c => c.Def.Code == "02006b");
            if (env == null) return;
            int real = Math.Min(n, env.Counters);
            env.Counters -= real;
            Say($"광기의 상태: 광기 카운터 -{real} (총 {env.Counters})");
            if (env.Counters <= 0) FlipGoblinForm(false);
        }

        /// <summary>악명 카운터를 제거한다. 0이 되면 그린 고블린으로 뒤집는다.</summary>
        public int RemoveInfamy(int n)
        {
            Card env = Play.FirstOrDefault(c => c.Def.Code == "02006a");
            if (env == null) return 0;
            int real = Math.Min(n, env.Counters);
            env.Counters -= real;
            Say($"범죄 조직: 악명 카운터 -{real} (총 {env.Counters})");
            if (env.Counters <= 0) FlipGoblinForm(true);
            return real;
        }

        /// <summary>노먼 오스본 ↔ 그린 고블린 / 범죄 조직 ↔ 광기의 상태를 뒤집는다.</summary>
        public void FlipGoblinForm(bool toGoblin)
        {
            if (Villain == null || !IsRiskyBusiness) return;
            string twin = TwinOf(Villain.Def.Code);
            if (string.IsNullOrEmpty(twin) || !CardDatabase.All.ContainsKey(twin)) return;

            Card old = Villain;
            Card next = NewCard(twin);
            next.Zone = Zone.Play;
            next.MaxHp = next.Def.Hp * PlayerCount;   // v2.0 Phase 2 — 위험한 사업 빌런 양면 전환 체력 (H3)
            next.Damage = Math.Min(old.Damage, next.MaxHp);
            next.Status = old.Status;
            next.Exhausted = old.Exhausted;
            foreach (Card a in old.Attachments.ToList())
            {
                old.Attachments.Remove(a);
                next.Attachments.Add(a);
                a.Host = next;
            }
            Villain = next;

            Card env = GoblinEnv;
            if (env != null) Play.Remove(env);
            PreserveReplacedFace(env);   // 환경 옛 면 보존(빌런 옛 면은 단계 교체라 제외)
            Card newEnv = NewCard(toGoblin ? "02006b" : "02006a");
            newEnv.Zone = Zone.Play;
            // v1.9.14 — 인쇄값 2[per_hero] (1인 = 2개).
            newEnv.Counters = 2 * PlayerCount;
            Play.Add(newEnv);

            Say(toGoblin
                ? $"노먼 오스본의 가면이 벗겨집니다! 그린 고블린 등장 — 광기의 상태 (광기 {newEnv.Counters})"
                : $"그린 고블린이 물러나고 노먼 오스본이 돌아옵니다 — 범죄 조직 (악명 {newEnv.Counters})");
            Ui.Animate(AnimKind.BigBanner, null, toGoblin ? "그린 고블린!" : "노먼 오스본");
            Ui.Sound(SoundKind.Transform);
            Ui.Refresh();
            Ui.Pause(420);
            // v1.8.5 — 그린 고블린 면으로 공개될 때의 '공개될 때' 효과(간접 피해)를 처리한다.
            if (toGoblin && !GameEnded)
            {
                OnVillainRevealed(old);
                Ui.Refresh();
            }
        }

        private static string TwinOf(string code)
        {
            switch (code)
            {
                case "02001a": return "02001b";
                case "02001b": return "02001a";
                case "02002a": return "02002b";
                case "02002b": return "02002a";
                case "02003a": return "02003b";
                case "02003b": return "02003a";
                default: return "";
            }
        }

        /// <summary>위험한 사업 셋업 — 범죄 조직을 악명 2개로 놓는다.</summary>
        public void SetupRiskyBusiness()
        {
            if (GoblinEnv != null) return;
            Card env = NewCard("02006a");
            env.Zone = Zone.Play;
            // v1.9.14 — 인쇄값 2[per_hero] (1인 = 2개).
            env.Counters = 2 * PlayerCount;
            Play.Add(env);
            Say($"범죄 조직 환경 카드를 악명 카운터 {env.Counters}개와 함께 플레이에 놓습니다.");
            Ui.Refresh();
        }

        /// <summary>위험한 사업의 빌런 활성화 — 처리했으면 true.</summary>
        public bool RiskyBusinessActivation()
        {
            if (Villain == null) return true;
            string vname = Villain.Def.Code.EndsWith("a") ? "노먼 오스본" : "그린 고블린";
            if (IsNormanSide)
            {
                if (Form == Form.Hero)
                {
                    // v3.15.6 — 상태 카드가 다른 모든 능력보다 먼저다(공식 FAQ: 기절이면 노먼의 활성화 자체가 막힌다).
                    if (Villain.Stunned)
                    {
                        Villain.Status &= ~Status.Stunned;
                        Say($"{Josa.Iga(vname)} 기절 상태라 활성화하지 못합니다. (기절 제거)");
                        Ui.Animate(AnimKind.Status, Villain.Uid, "기절!");
                        Ui.Refresh();
                        Ui.Pause(320);
                        return true;
                    }
                    // v3.15.6 — 악명 수치가 단계별로 다르다: (I) 1 / (II) 2 / (III) 3 (조우 카드 공격 경로와 같은 계산).
                    int inf = Villain.Def.Code == "02003a" ? 3 : Villain.Def.Code == "02002a" ? 2 : 1;
                    Say($"{Josa.Eun(vname)} 공격하는 대신 사업을 확장합니다. 범죄 조직에 악명 카운터 {inf}개.");
                    AddInfamy(inf);
                    Ui.Refresh();
                    Ui.Pause(300);
                    return true;
                }
                if (Villain.Confused)
                {
                    Villain.Status &= ~Status.Confused;
                    Say($"{Josa.Iga(vname)} 혼란 상태라 암약하지 못합니다. (혼란 제거)");
                    Ui.Animate(AnimKind.Status, Villain.Uid, "혼란!");
                    Ui.Refresh();
                    Ui.Pause(320);
                    return true;
                }
                int icons = DrawBoostCards(1 + VillainExtraBoostCards, vname + " 활성화", BoostKind.Scheme, VillainScheme);
                VillainExtraBoostCards = 0;
                // v3.15.17 — RRG Scheme 2단계: ★능력은 위협을 놓기(3단계) 전에 해결한다.
                //   (전에는 위협을 놓은 뒤 ResolveBoostEffects로 해결했다. 피해 조건부 ★는
                //    ResolveBoostEffects(false)에서 그대로 처리된다 — 암약은 피해를 주지 않으므로 조건이 안 맞는다.)
                ResolveBoostEffectsPreDamage();
                int threat = VillainScheme + icons;
                threat = OfferEmergencyInterrupt(threat, vname);
                Say($"{vname} 암약 (암약 {VillainScheme} + 부스트 {icons} = 위협 {threat})");
                PlaceThreat(MainScheme, threat, vname + " 암약", activationThreat: true, sourceCharacter: Villain);
                ResolveBoostEffects(false);
                AfterVillainSchemed();
                Ui.Refresh();
                return true;
            }

            // 그린 고블린 — 암약하려 하면 대신 광기를 제거한다.
            // v3.13.3 — 혼란을 먼저 본다. 혼란이면 암약 '시도' 자체가 혼란 제거로 대체되므로
            //  "would scheme … instead"(광기 카운터 제거)도 발동하지 않는다.
            if (Form == Form.AlterEgo)
            {
                if (Villain.Confused)
                {
                    Villain.Status &= ~Status.Confused;
                    Say($"{Josa.Iga(vname)} 혼란 상태라 암약하지 못합니다. (혼란 제거)");
                    Ui.Animate(AnimKind.Status, Villain.Uid, "혼란!");
                    Ui.Refresh();
                    Ui.Pause(320);
                    return true;
                }
                int n = Villain.Def.Code == "02003b" ? 2 : 1;
                Say($"그린 고블린은 암약하는 대신 광기의 상태에서 광기 카운터 {n}개를 제거합니다.");
                RemoveMadness(n);
                Ui.Refresh();
                return true;
            }

            // 공격
            if (Villain.Stunned)
            {
                Villain.Status &= ~Status.Stunned;
                Say("그린 고블린이 기절 상태라 공격하지 못합니다. (기절 제거)");
                Ui.Animate(AnimKind.Status, Villain.Uid, "기절!");
                Ui.Refresh();
                Ui.Pause(320);
                return true;
            }
            // v1.8.5 — 위험한 사업에서도 거미줄 포획이 공격을 취소한다(예전에는 이 경로에서 검사가 빠졌다).
            if (TryWebTrap(Villain)) return true;
            // 코어 확인 필요 정리 — 이 경로에서도 스파이더센스(01001a)는 부스트 전에 해결한다.
            if (OfferSpiderSenseInterrupt()) { Ui.Refresh(); return true; }   // 휘감는 촉수 — 공격 취소
            if (GameEnded) return true;
            int boosts = 1 + VillainExtraBoostCards + Wave1ExtraBoostCards();
            VillainExtraBoostCards = 0;
            int boostsDeferred = boosts;
            DeferAttackBoost(Villain, boostsDeferred, () => DrawBoostCards(boostsDeferred, vname + " 활성화", BoostKind.Attack, VillainAtk));   // 구간5B
            int dmg = VillainAtk;
            int before = Identity.Damage;
            AttackPlayer(dmg, false, false, vname, true, Villain);
            bool dealt = Identity != null && Identity.Damage > before;
            ResolveBoostEffects(dealt);
            AfterVillainAttackWave1(dealt, vname);
            Ui.Refresh();
            return true;
        }

        /// <summary>
        /// 돌연변이 화학식 — 빌런 '공개될 때' 효과.
        /// v2.4 — 02015·02016 본문은 핸들러(`Cards/Handlers/CoreVillainHandlers.cs`, VillainReveal)로 옮겼다.
        /// 이 메서드는 예전 호출부를 위한 진입점이다(팩 wave1 만 디스패치 — 다른 팩 카드를 가로부르지 않는다).
        /// </summary>
        public void OnMutagenVillainRevealed()
        {
            if (Villain == null) return;
            Cards.CardSystem.TryVillainReveal(this, Villain, "wave1");
        }

        /// <summary>돌연변이 화학식 셋업 — 고블린 노예를 교전 상태로 놓는다.</summary>
        public void SetupMutagenFormula()
        {
            // v2.0 Phase 2 — 원작 셋업: '각 플레이어'가 고블린 노예와 교전한 채로 시작한다.
            int n = PlayerCount > 1 ? PlayerCount : 1;
            for (int i = 0; i < n; i++)
            {
                PlayerState p = Players[Math.Min(i, Players.Count - 1)];
                using (As(p))
                {
                    Card thrall = TakeFromEncounter("02024") ?? NewCard("02024");
                    thrall.Zone = Zone.Play;
                    PutMinion(thrall, false);   // v3.15.8 — 1B: put into play
                }
            }
            Say(PlayerCount > 1
                ? "고블린 노예가 각 플레이어와 교전한 채로 게임을 시작합니다."
                : "고블린 노예가 당신과 교전한 채로 게임을 시작합니다.");
            Ui.Refresh();
        }

        /// <summary>빌런 공격 뒤 — 호박 폭탄 · 그린 고블린의 강제 반응.</summary>
        public void AfterVillainAttackWave1(bool dealt, string vname)
        {
            if (GameEnded || Villain == null) return;
            if ((Villain.Def.Code == "02014" || Villain.Def.Code == "02015" || Villain.Def.Code == "02016")
                && !IsTextBlanked(Villain))   // 구간4 재검수 — 본문 무효면 강제 반응 없음
            {
                if (dealt)
                {
                    int t = Villain.Def.Code == "02016" ? 2 : 1;
                    Say($"그린 고블린: 공격해 피해를 입혔으므로 메인 음모에 위협 {t}");
                    PlaceThreat(MainScheme, t, "그린 고블린");
                }
            }
            // 구간4 재검수 — 호박 폭탄이 두 장 붙어 있으면 각각 폭발하고, 본문 무효면 폭발하지 않는다.
            foreach (Card bombs in Villain.Attachments
                         .Where(a => (a.Def.Code == "02021" || a.Def.Code == "02034") && !IsTextBlanked(a)).ToList())
            {
                if (GameEnded) break;
                Villain.Attachments.Remove(bombs);
                bombs.Host = null;
                ToEncounterDiscard(bombs);
                Say("호박 폭탄이 폭발합니다! 간접 피해 2점.");
                Ui.Animate(AnimKind.Banner, null, "호박 폭탄!");
                AssignDamage(2, "호박 폭탄");   // v1.8.9 — 간접 피해는 나누어 받는다
            }
        }

        /// <summary>위험한 사업 메인 음모 1B 완료.</summary>
        public void OnRiskyBusinessStageCompleted()
        {
            // v1.9.14 — B4: 인쇄 문구는 '플레이어당 악명 카운터 1개' (1[per_hero]). 1인 = 1개.
            AddInfamy(PlayerCount);
            int n = Infamy;
            DiscardTopCards(n, "적대적 인수 (1B)");
            Say($"적대적 인수 (1B) 완료: 악명 {n}개만큼 덱 맨 위 카드를 버립니다.");
        }

        /// <summary>돌연변이 화학식 메인 음모 1B 완료.</summary>
        public void OnMutagenStageCompleted()
        {
            Say("뮤타젠 방출 (1B) 완료: 조우 덱에서 카드 3장을 버립니다.");
            // v3.13.3 — 3장을 버리고 그중 첫 [[고블린]] 하수인 1장만 교전 배치한다(공개 효과 없음).
            ResolveMutagenFormulaDiscard("뮤타젠 방출");
        }

        // ══════════════════════════════════════════ 8. 부스트 카드 효과

        /// <summary>
        /// v1.8.9 — 부스트 카드 '그 자체'를 조우 덱에 섞는다(복사본을 만들지 않는다).
        /// ResolveBoostEffects 마지막의 "부스트 카드는 버린다" 에서는 빠진다.
        /// </summary>
        public void ShuffleBoostCardIntoEncounterDeck(Card boost, string reason)
        {
            if (boost == null) return;
            boost.Zone = Zone.EncounterDeck;
            if (!EncounterDeck.Contains(boost)) EncounterDeck.Add(boost);
            Shuffle(EncounterDeck);
            Say($"{reason}: {Josa.Eul(boost.Name)} 조우 덱에 섞습니다.");
        }

        /// <summary>Wave 1 부스트 카드의 ★ 효과 — 처리했으면 true.</summary>
        /// <remarks>v2.1 3단계-① — 부스트 ★ 효과는 새 카드 등록 시스템(Boost)으로 이관했다.</remarks>
        public bool ResolveWave1Boost(Card boost, bool attackDealtDamage)
        {
            if (boost == null) return false;
            return Cards.CardSystem.TryBoost(this, boost, attackDealtDamage, Cards.CardSystem.CoreOnly);
        }

        /// <summary>이번 활성화의 추가 부스트 카드 수 — 히스테리.</summary>
        public int Wave1ExtraBoostCards()
        {
            if (Villain != null && Villain.Attachments.Any(a => a.Def.Code == "02020")) return 1;
            return 0;
        }

        // ══════════════════════════════════════════ 9. 피해 방지 / 대체

        /// <summary>캡틴 아메리카의 헬멧 — 쓰러지려 할 때 체력을 1로.</summary>
        public bool TryCaptainHelmet()
        {
            // v3.15.19 — 원문은 "When Captain America would be defeated"라 히어로 형태 전용이다.
            //  (전에는 스티브 로저스(일상) 형태에서 쓰러져도 헬멧이 발동했다.)
            if (Form != Form.Hero) return false;
            Card helmet = Play.FirstOrDefault(c => c.Def.Code == "03008" && !IsTextBlanked(c));
            if (helmet == null || Identity == null) return false;
            if (Identity.Damage < Identity.MaxHp) return false;
            var p = new ChoicePrompt
            {
                Title = "캡틴 아메리카의 헬멧",
                Message = "캡틴 아메리카가 쓰러지려 합니다. 헬멧을 버리고 체력을 1로 만들까요?",
                PreviewCode = "03008",
                CancelLabel = "그냥 쓰러진다"
            };
            p.Add("헬멧을 버리고 버틴다");
            p.Add("그냥 쓰러진다");
            if (Choose(p) != 0) return false;
            // v1.8.5 — 체력을 먼저 1로 만든 뒤 헬멧을 버린다.
            // (버리기 → RecalcIdentity 가 먼저 돌면 '최대 체력 = 누적 피해'로 즉시 패배 판정이 난다.)
            Identity.Damage = Math.Max(0, Identity.MaxHp - 1);
            DiscardFromPlay(helmet, "캡틴 아메리카의 헬멧");
            Say("캡틴 아메리카의 헬멧: 쓰러지지 않고 체력 1로 버팁니다!");
            Ui.Animate(AnimKind.Banner, null, "헬멧!");
            Ui.Refresh();
            return true;
        }

        /// <summary>노먼 오스본은 피해 대신 악명 카운터를 제거한다.</summary>
        public int AbsorbDamageAsNorman(int amount)
        {
            if (!IsNormanSide || amount <= 0) return amount;
            int removed = RemoveInfamy(amount);
            Say($"노먼 오스본: 피해 {amount}점 대신 범죄 조직의 악명 카운터 {removed}개를 제거합니다.");
            return Math.Max(0, amount - removed);
        }

        /// <summary>Wave 1 캐릭터의 피해 면역 — 에디슨 계열.</summary>
        public bool Wave1DamageImmune(Card target)
        {
            if (target == null) return false;
            if (target.Def.Code == "05027" && !IsTextBlanked(target)) // 토머스 에디슨 (구간8 재검수 — 본문 무효면 면역 없음)
            {
                // v3.15.19 — "while you are engaged with another minion": 에디슨과 교전 중인
                //  플레이어가 다른 하수인과도 교전 중일 때만 면역이다.
                //  (전에는 다른 플레이어와 교전 중인 하수인만 있어도 면역이었다.)
                // 구간8 — 교전 상대가 없으면 "다른 하수인과 교전 중"이 아니므로 면역 없음.
                bool otherEngaged = target.EngagedWith != null
                    && Minions.Any(m => m != target && m.EngagedWith == target.EngagedWith);
                if (otherEngaged) { Say("토머스 에디슨: 다른 하수인과 교전 중이라 피해를 받지 않습니다."); return true; }
            }
            if (target.Def.Code == "05028") // 에디슨의 거대 로봇
            {
                // v3.15.6 — 면역은 '인쇄된 본문'이다. 히어로 행동(정신 자원 1)으로 이번 단계 본문을 무효로 만들면 피해를 받는다.
                if (!IsTextBlanked(target)) { Say("에디슨의 거대 로봇은 피해를 받지 않습니다."); return true; }
            }
            return false;
        }

        // ══════════════════════════════════════════ 9-b. 이번 단계 본문 무효 (v3.15.6 · 05028)

        /// <summary>이번 단계가 끝날 때까지 본문이 무효가 된 카드(05028 에디슨의 거대 로봇).</summary>
        private readonly HashSet<Card> _wave1BlankedThisPhase = new HashSet<Card>();

        /// <summary>이번 단계 동안 그 카드의 인쇄된 본문을 무효로 만든다(05028 히어로 행동).</summary>
        public void Wave1BlankTextThisPhase(Card c)
        {
            if (c == null) return;
            _wave1BlankedThisPhase.Add(c);
        }

        /// <summary>이번 단계 본문 무효 대상인가(05028). <see cref="IsTextBlanked(Card)"/> 가 함께 본다.</summary>
        public bool Wave1IsBlankedThisPhase(Card c)
        {
            return c != null && _wave1BlankedThisPhase.Contains(c);
        }

        /// <summary>단계가 끝날 때 본문 무효 표시를 지운다.</summary>
        public void Wave1ClearBlankedThisPhase()
        {
            _wave1BlankedThisPhase.Clear();
        }

        /// <summary>피해를 받기 전 Wave 1 방지 카드 — 남은 피해를 돌려준다.</summary>
        /// <remarks>
        /// v1.8.6 — 방패 방어·여유 공간·에너지 배리어를 한 반응 창에 모아 보여 준다(여러 장 이어 쓰기).
        /// 에너지 배리어는 원작 판정대로 "피해 1건당 배리어 1장당 1회"만 발동한다.
        /// </remarks>
        public int OfferWave1Prevention(int amount)
        {
            if (GameEnded || amount <= 0) return amount;
            var box = new int[] { amount };
            var usedBarriers = new HashSet<string>();   // 이번 피해 이벤트에 이미 쓴 배리어
            // v3.15.17 — 항목 I: 피해 방지 난입을 공용 큐로 해결한다(RRG p.5 2단계 Interrupt).
            //   옛 직접 RunReactions와 같은 창(난입! · 여러 장 한 번에 고르기, 1장이면 그 카드 창).
            ResolveOffersViaQueue(Wave1DamagePreventionOffers(box, usedBarriers), "피해를 받으려 할 때",
                TriggerKind.Interrupt, StageLabel + " 난입!",
                () => $"피해 {box[0]}점을 받으려 합니다. 쓸 난입 카드를 고르세요.");
            return box[0];
        }

        /// <summary>정리1A C9 — 에너지 배리어 공용 offer(05017·31018 동일 처리).</summary>
        public ReactionOffer EnergyBarrierOffer(string code, int[] box, HashSet<string> usedBarriers)
        {
            Func<Card> pick = () => Play.FirstOrDefault(c => c.Def != null && c.Def.Code == code &&
                !IsTextBlanked(c) && c.Counters > 0 && !usedBarriers.Contains(c.Uid));
            return new ReactionOffer
            {
                Name = "에너지 배리어",
                Label = "피해 1 방지 + 반격 1",
                Detail = "에너지 배리어 (필드)",
                Code = code,
                Title = "에너지 배리어",
                MessageOf = () =>
                {
                    Card b = pick();
                    return $"피해 {box[0]}점 중 1점을 방지하고 적 하나에게 피해 1점을 줄까요? (반사 카운터 {(b != null ? b.Counters : 0)})";
                },
                Available = () => !GameEnded && box[0] > 0 && pick() != null,
                Use = () =>
                {
                    Card eb = pick();
                    if (eb == null) return false;
                    usedBarriers.Add(eb.Uid);   // 격발 1회당 사본마다 한 번
                    eb.Counters--;
                    box[0] = Math.Max(0, box[0] - 1);
                    Card t = PickEnemy("에너지 배리어 — 피해 1", true, true, true);   // 반사 피해는 공격이 아니다(경호 무시)
                    if (t != null) DealDamage(t, 1, false, "에너지 배리어");
                    Say($"에너지 배리어: 피해 1점 방지 (남은 피해 {box[0]}, 반사 카운터 {eb.Counters})");
                    if (eb.Counters <= 0) DiscardFromPlay(eb, "반사 카운터 소진");   // Uses 마지막 카운터 제거 시 버림
                    return true;
                }
            };
        }

        /// <summary>Wave 1 방지 카드의 반응 목록 — 방패 방어 · 여유 공간 · 에너지 배리어.</summary>
        public List<ReactionOffer> Wave1DamagePreventionOffers(int[] box, HashSet<string> usedBarriers, bool allowDefenseOnly = true, bool identityTarget = true)
        {
            var list = new List<ReactionOffer>();

            // 방패 방어 (03005 손패 + 03009 방패 소진) — 피해 전부 방지
            // v3.13.3 — 간접 피해처럼 방어가 아닌 피해(allowDefenseOnly=false)에는
            //  '(방어)' 난입인 방패 방어·여유 공간을 제시하지 않는다.
            if (allowDefenseOnly)
            {
            list.Add(new ReactionOffer
            {
                Name = "방패 방어",
                Label = "피해 모두 방지",
                Detail = "방패 방어 (손패)",
                Code = "03005",
                Title = "방패 방어",
                MessageOf = () => $"피해 {box[0]}점을 받으려 합니다. 방패를 소진하고 방패 방어를 써서 모두 막을까요?",
                // v3.15.19 — 원문은 '<b>Interrupt</b> <i>(defense)</i>'로 Hero Interrupt가 아니라
                //  스티브 로저스(일상) 형태에서도 방패가 플레이 영역에 있으면 쓸 수 있다.
                Available = () => !GameEnded && box[0] > 0 &&
                    HandLikeCards().Any(c => c.Def.Code == "03005") &&
                    Play.Any(c => c.Def.Code == "03009" && !c.Exhausted),
                Use = () =>
                {
                    Card sb = HandLikeCards().FirstOrDefault(c => c.Def.Code == "03005");
                    Card shield = Play.FirstOrDefault(c => c.Def.Code == "03009" && !c.Exhausted);
                    if (sb == null || shield == null) return false;
                    DiscardFromHand(sb);
                    shield.Exhausted = true;
                    box[0] = 0;
                    Say("방패 방어: 모든 피해를 방지합니다.");
                    OfferMorphogenetics(sb);   // 구간8 — [[방어]] 이벤트 플레이 뒤 형태 유전
                    Ui.Animate(AnimKind.Banner, null, "방패 방어!");
                    Ui.Sound(SoundKind.Thwart);
                    return true;
                }
            });
            }

            // 여유 공간 (05005) — 피해 3 방지 + 1장 드로우
            if (allowDefenseOnly)
            {
            list.Add(new ReactionOffer
            {
                Name = "여유 공간",
                Label = "피해 3 방지 + 1장 드로우",
                Detail = "여유 공간 (손패)",
                Code = "05005",
                Title = "여유 공간",
                MessageOf = () => $"피해 {box[0]}점 중 3점을 방지하고 카드 1장을 뽑을까요?",
                Available = () => !GameEnded && box[0] > 0 && Form == Form.Hero &&
                    HandLikeCards().Any(c => c.Def.Code == "05005"),
                Use = () =>
                {
                    Card wr = HandLikeCards().FirstOrDefault(c => c.Def.Code == "05005");
                    if (wr == null) return false;
                    DiscardFromHand(wr);
                    box[0] = Math.Max(0, box[0] - 3);
                    DrawToHand(1);
                    Say($"여유 공간: 피해 3점 방지 (남은 피해 {box[0]})");
                    // v3.15.19 — [[방어]] 이벤트를 플레이했으므로 형태 유전(05001a) 반응을 제시한다.
                    //  (전에는 플레이어 페이즈에 낸 이벤트에서만 제시됐다.)
                    OfferMorphogenetics(wr);
                    return true;
                }
            });
            }

            // 정리1A C9 — 에너지 배리어(05017·31018) 공용 처리: 아이덴티티가 받는 피해에만 제시,
            //   격발 1회당 사본마다 한 번(usedBarriers), 본문 무효 사본은 제시·사용 모두 불가.
            if (identityTarget)
            {
                list.Add(EnergyBarrierOffer("05017", box, usedBarriers));
                list.Add(EnergyBarrierOffer("31018", box, usedBarriers));
            }

            return list;
        }

        /// <summary>노바 — 적이 공격할 때 에너지 자원을 소비해 그 적에게 피해 2.</summary>
        public int OfferNovaInterrupt(int amount, Card attacker)
        {
            if (GameEnded || attacker == null) return amount;
            if (!Play.Any(c => c.Def.Code == "05012")) return amount;
            // v3.15.17 — 항목 I: 노바(05012, 원문 Interrupt — "When an enemy initiates an attack")를
            //   공용 큐로 해결한다. 1장뿐이라 옛 RunReactions(interrupt=false)와 보이는 동작이 같다
            //   (1장이면 OfferSingle로 그 카드 창이 뜬다). 종류 태그만 원문대로 Interrupt로 바로잡았다.
            ResolveOffersViaQueue(new List<ReactionOffer> { NovaInterruptOffer(attacker) }, "공격받으려 할 때",
                TriggerKind.Interrupt, StageLabel + " 난입!");
            return amount;
        }

        /// <summary>노바의 반응 — 공격 직전에 에너지 자원을 소비해 피해 2.</summary>
        public ReactionOffer NovaInterruptOffer(Card attacker)
        {
            // 2026-12-24 제보 — 소진 비용이 없어 사용 뒤에도 Available이 살아 있어
            // RunReactions 반복 창이 같은 공격에 계속 다시 물었다(에너지가 있는 한 무한).
            // RRG v1.8: 난입 능력은 격발 조건 1회당 한 번만 발동할 수 있으므로,
            // 이 공격(offer 1건)에서는 한 번 쓴 뒤 제시를 닫는다.
            bool used = false;
            return new ReactionOffer
            {
                Name = "노바",
                Label = "에너지 소비, 피해 2",
                Detail = "노바 (필드)",
                Code = "05012",
                Title = "노바",
                MessageOf = () => $"{Josa.Iga(attacker.Name)} 공격하려 합니다. 에너지 자원을 소비해 피해 2점을 줄까요?",
                Available = () => !used && !GameEnded && attacker != null &&
                    Play.Any(c => c.Def.Code == "05012" && !IsTextBlanked(c)) &&
                    BuildPaymentOptions(null).Any(o => o.Type == "energy" || o.Type == "wild"),
                Use = () =>
                {
                    if (used) return false;
                    Card nova = Play.FirstOrDefault(c => c.Def.Code == "05012" && !IsTextBlanked(c));
                    if (nova == null) return false;
                    var energy = BuildPaymentOptions(null).Where(o => o.Type == "energy" || o.Type == "wild").ToList();
                    if (energy.Count == 0) return false;
                    var req = new PaymentRequest
                    {
                        Title = "노바",
                        Message = "에너지 자원 1개를 소비합니다.",
                        Card = nova.Def,
                        Cost = 1,
                        RequireMix = "e",
                        CancelLabel = "취소"
                    };
                    req.Options.AddRange(energy);
                    PaymentResult pay = Pay(req);
                    if (pay == null || pay.Cancelled || !PaymentMeets(req, pay)) return false;
                    used = true;
                    ApplyPayment(pay, 1);
                    Say("노바: 공격 직전에 반격합니다! 피해 2");
                    Ui.Animate(AnimKind.HeroStrike, attacker.Uid, "2");
                    Ui.Pause(200);
                    DealDamage(attacker, 2, false, "노바", true);
                    return true;
                }
            };
        }

        /// <summary>선제 공격 — 빌런 공격의 부스트 아이콘을 취소하고 그 수만큼 피해.</summary>
        public int ApplyPreemptiveStrike(int damage)
        {
            if (Form != Form.Hero || damage <= 0 || BoostIcons <= 0) return damage;
            // v3.15.20 — 격발 조건은 "부스트 카드가 공개될 때"라 부스트 카드가 여러 장이면
            //  카드마다 선제 공격을 쓸 수 있다(손패에 여러 장 있을 때). 이미 취소한 카드는
            //  다시 고를 수 없고, 아이콘이 0개인 카드는 취소 대상이 아니다
            //  (FAQ Appendix IV Attacrobatics: 아이콘이 없으면 유효한 대상이 없다).
            //  (전에는 공격 1회당 한 번만 제시했고 0개짜리 카드도 고를 수 있었다.)
            var cancelled = new HashSet<Card>();
            while (!GameEnded)
            {
                // 웨이브6 로그 검수 — 재판본 38015 포함, 조캐스타 등 장착 이벤트도 손패처럼.
                Card ev = HandLikeCards().FirstOrDefault(c => c.Def.Code == "05014" || c.Def.Code == "38015");
                if (ev == null) break;
                // v3.15.19 — 인쇄 비용 1을 실제로 지불한다. (전에는 비용 없이 버리기만 했다.)
                int cost = ComputeCost(ev.Def);
                if (!CanAfford(cost, ev)) break;
                // v3.15.19 — 원문은 "cancel all boost icons on that card"로 부스트 카드 1장의
                //  아이콘만 취소한다. 부스트 카드가 여러 장이면 취소할 카드를 고른다.
                var boosts = BoostCards.Where(b => b != null && b.Def != null && b.Def.Boost > 0
                                                   && !cancelled.Contains(b)).ToList();
                if (boosts.Count == 0 && cancelled.Count > 0) break;
                var p = new ChoicePrompt
                {
                    Title = "선제 공격",
                    Message = boosts.Count > 1
                        ? "부스트 아이콘을 취소할 부스트 카드를 고르세요. 취소한 아이콘 수만큼 빌런에게 피해를 줍니다."
                        : $"부스트 아이콘 {(boosts.Count == 1 ? boosts[0].Def.Boost : BoostIcons)}개를 취소하고 빌런에게 피해 {(boosts.Count == 1 ? boosts[0].Def.Boost : BoostIcons)}점을 줄까요?",
                    PreviewCode = "05014",
                    CancelLabel = "넘어간다",
                    Mode = ChoiceMode.Interrupt
                };
                if (boosts.Count > 1)
                {
                    foreach (Card b in boosts) p.Add($"{b.Name} — 부스트 아이콘 {b.Def.Boost}개 취소", b, "부스트 카드");
                }
                else p.Add($"사용한다 — 부스트 아이콘 {(boosts.Count == 1 ? boosts[0].Def.Boost : BoostIcons)}개 취소, 빌런에게 피해 {(boosts.Count == 1 ? boosts[0].Def.Boost : BoostIcons)}", ev, ev.Name + " (손패)");
                int pick = Choose(p);
                if (pick < 0 || pick >= p.Options.Count) break;
                if (!HandLikeCards().Contains(ev)) break;
                Card target = boosts.Count > 1 ? boosts[pick] : (boosts.Count == 1 ? boosts[0] : null);
                int icons = target != null ? target.Def.Boost : BoostIcons;
                if (!PayThenDiscard(ev, "선제 공격", cost)) break;
                if (target != null) cancelled.Add(target);
                Say($"선제 공격: 부스트 아이콘 {icons}개를 취소합니다.");
                damage = Math.Max(0, damage - icons);
                if (icons > 0 && Villain != null) DealDamage(Villain, icons, false, "선제 공격", true);
                // v3.15.19 — [[방어]] 이벤트를 플레이했으므로 형태 유전(05001a) 반응을 제시한다.
                OfferMorphogenetics(ev);
                if (target == null) break;
            }
            return damage;
        }

        // ══════════════════════════════════════════ 10. 기타 지속 효과

        /// <summary>동료 공격의 추가 비용 — 원더맨.</summary>
        public bool PayWonderManCost(Card ally)
        {
            if (ally == null || ally.Def.Code != "03014") return true;
            if (Hand.Count == 0) { Say("원더맨: 공격 비용으로 버릴 손패가 없습니다."); Ui.Sound(SoundKind.Deny); return false; }
            var p = new ChoicePrompt
            {
                Title = "원더맨",
                Message = "공격하는 추가 비용으로 손에서 카드 1장을 버리세요.",
                PreviewCode = "03014",
                Mode = ChoiceMode.TargetHand,
                CancelLabel = "공격 취소"
            };
            foreach (Card h in Hand) p.Add(h.Name, h);
            int i = Choose(p);
            if (i < 0) return false;
            DiscardFromHand((Card)p.Options[i].Tag);
            return true;
        }

        /// <summary>동료 공격력 보정 — 격노.</summary>
        public int Wave1AllyAtkBonus(Card ally)
        {
            int v = 0;
            foreach (Card a in ally.Attachments)
                if (a.Def.Code == "03031") v += 2;
            return v;
        }

        public int Wave1AllyConseqBonus(Card ally)
        {
            return ally.Attachments.Any(a => a.Def.Code == "03031") ? 1 : 0;
        }

        /// <summary>메이크 더 콜(01071·03016·21056·23020 공용) — 아무 플레이어의
        /// 버린 더미 동료의 인쇄 비용을 지불하고 내 조종으로 플레이 영역에 놓는다.
        /// 정리 3단계 항목9 C16 통일: 소유자는 원래 버린 더미 플레이어, 조종만
        /// 지금 플레이어로 이동, 진입 카운터 초기화, 성향 자원 2배(앞군 기준),
        /// 탈락한 플레이어의 버린 더미는 후보에서 제외(뒤군 23020에서 가져옴).</summary>
        public void ResolveMakeTheCall(string previewCode = "01071")
        {
            // v2.0 Phase 2 — 인쇄 문구는 '플레이어의 버린 카드 더미'다. 2인에서는 어느 플레이어의 버린 더미든 고를 수 있다.
            var allies = new List<Card>();
            var from = new List<List<Card>>();
            foreach (PlayerState p in PlayersInPlayerOrder())
                if (!p.Defeated) from.Add(p.Discard);   // 항목9 C16 — 탈락자 더미 제외
            foreach (List<Card> pile in from)
                // v3.15.19 — 고유 동료는 같은 고유 카드가 이미 플레이 영역에 있으면 놓을 수 없다.
                foreach (Card c in pile) if (c.Def.Kind == CardType.Ally && !DuplicateUniqueInPlay(c)) allies.Add(c);
            if (allies.Count == 0) { Say("버린 카드 더미에 동료가 없습니다."); AbortPlayIfCanceled(-1); return; }
            // 2026-12-17 — 버린 더미 동료는 보드에 없어 PickCharacter(TargetCharacter,
            // 보드 탭 방식)로는 모바일에서 고를 수 없었다(안내만 뜨고 탭할 카드가 없음).
            // 선택 창(카드 목록)으로 고르게 하고 인쇄 비용을 함께 보여 준다.
            var prompt = new ChoicePrompt
            {
                Title = "메이크 더 콜 — 불러올 동료",
                Message = "버린 더미에서 동료 1장을 골라 인쇄 비용을 지불하고 플레이에 놓습니다.",
                PreviewCode = previewCode,
                CancelLabel = "취소"
            };
            foreach (Card c in allies)
            {
                PlayerState pileOwner0 = Players.FirstOrDefault(p => p.Discard.Contains(c));
                string label = $"{c.Name} (비용 {Math.Max(0, c.Def.Cost)})";
                if (PlayerCount > 1 && pileOwner0 != null) label += " — " + pileOwner0.Label;
                prompt.Add(label, c);
            }
            int pick = Choose(prompt);
            if (pick < 0 || pick >= prompt.Options.Count) { AbortPlayIfCanceled(-1); return; }
            Card target = (Card)prompt.Options[pick].Tag;
            int cost = Math.Max(0, target.Def.Cost);
            // 항목9 C16 — 성향 2배 등 대상 동료 기준 조건부 자원까지 합산해 판정한다.
            if (!CanAfford(cost, target))
            {
                Say($"{target.Name}의 비용 {cost}를 지불할 자원이 부족합니다.");
                AbortPlayIfCanceled(-1);
                return;
            }
            if (cost > 0)
            {
                var req = new PaymentRequest
                {
                    Title = "메이크 더 콜 — " + target.Name,
                    CardKo = target.Name,
                    Message = $"비용 {Josa.Eul(cost)} 지불하세요.",
                    Card = target.Def,
                    Cost = cost,
                    Discount = 0
                };
                // v3.12.1 — 재정: 동료의 인쇄 비용을 내는 것이므로, 성향이 맞으면 "○○의 힘"이 자원 2를 낸다.
                req.Options.AddRange(BuildPaymentOptions(target));
                PaymentResult pay = Pay(req);
                if (pay == null || pay.Cancelled || !PaymentMeets(req, pay))
                {
                    Say("메이크 더 콜 취소");
                    AbortPlayIfCanceled(-1);   // 결제 취소 시 이벤트 카드도 손으로 돌아간다(21056과 동일)
                    return;
                }
                ApplyPayment(pay, cost);
            }
            // 코어 확인 필요 정리 — 조종은 지금 플레이어지만 소유자는 원래 버린 더미의
            // 플레이어다(RRG v1.8 p.31 Ownership and Control). 떠날 때 소유자의 버린 더미로 돌아간다.
            PlayerState pileOwner = Players.FirstOrDefault(p => p.Discard.Contains(target)) ?? Active;
            foreach (List<Card> pile in from) pile.Remove(target);
            ResetCard(target);
            target.Zone = Zone.Play;
            target.Owner = pileOwner;
            Play.Add(target);
            InitEntryCounters(target);
            Say($"메이크 더 콜: 버린 더미에서 {Josa.Eul(target.Name)} 불러냅니다!");
            // 동료 진입 시 "○○ 참전!" 배너는 띄우지 않는다(사용자 요청 2026-12-18).
            // v3.15.17 — 동료 한도(RRG p.7): "This occurs before abilities that resolve upon
            //   entering play." 진입 능력을 해결하기 전에 한도 초과 동료를 먼저 버린다.
            //   PlayCardCore 동료 분기(v3.15.15)와 같은 순서. 새로 낸 동료가 버려지면
            //   그 동료의 진입 능력은 해결하지 않는다.
            EnforceAllyLimitAfterPlay(target);
            if (Play.Contains(target)) OnAllyEnter(target);
            Ui.Refresh();
        }

        /// <summary>동료 한도 보정 — 어벤져스 타워(모든 동료가 [[어벤져]]).
        /// 정리1A C15 — 03024·04021·21020 공용 처리: 사본마다 +1이라 2장이면 조합 무관 +2,
        /// 본문 무효·뒷면 사본은 세지 않는다.</summary>
        public int Wave1AllyLimitBonus()
        {
            int towers = Play.Count(c => c.Def != null && !c.FaceDown && !IsTextBlanked(c) &&
                (c.Def.Code == "03024" || c.Def.Code == "04021" || c.Def.Code == "21020"));
            if (towers == 0) return 0;
            // v3.15.7 — "If each of your allies has the [[Avenger]] trait" — 동료가 0명이면 공허참으로 +1(원작).
            var allies = Play.Where(c => c.Def.Kind == CardType.Ally).ToList();
            if (allies.All(a => HasTrait(a, "Avenger"))) return towers;
            return 0;
        }

        /// <summary>바론 제모와 교전 중이면 저지할 수 없다.</summary>
        public bool ThwartBlockedByZemo
        {
            // v3.15.19 — "While Baron Zemo is engaged with you": 지금 플레이어와 교전 중일 때만이다.
            //  (전에는 다른 플레이어와 교전 중인 제모도 저지를 막았다.)
            get { return Minions.Any(m => m.Def.Code == "03028" && !IsTextBlanked(m) && (m.EngagedWith == Active || (PlayerCount <= 1 && m.EngagedWith == null))); } // 구간5 재검수 — 본문 무효면 차단 없음, 교전 상대 없음은 1인에서만 자기 교전
        }

        // ────────────────────────────────────────── 록죠 — 버린 더미에서 플레이

        public bool CanPlayLockjawFromDiscard
        {
            get { return DiscardLockjaw != null; }
        }

        /// <summary>지금 버린 카드 더미에서 플레이할 수 있는 록죠 카드(없으면 null).</summary>
        public Card DiscardLockjaw
        {
            get { return Discard.FirstOrDefault(c => CanPlayFromDiscard(c)); }
        }

        public void PlayLockjawFromDiscard()
        {
            Card lockjaw = Discard.FirstOrDefault(c => c.Def.Code == "05018");
            if (lockjaw == null)
            {
                Say("버린 카드 더미에 록죠가 없습니다.");
                Ui.Sound(SoundKind.Deny);
                return;
            }
            PlayFromDiscard(lockjaw);
        }

        /// <summary>이벤트 '공격'으로 취급되는 카드인가.</summary>
        public static bool IsAttackEvent(CardDef d)
        {
            return d != null && d.Kind == CardType.Event && TraitsContain(d.Traits, "Attack");   // 한글 특성 별칭 포함(01013)
        }
    }
}
