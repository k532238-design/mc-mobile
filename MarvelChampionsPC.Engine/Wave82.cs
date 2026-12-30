using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine.Cards;

namespace MarvelChampionsPC.Engine
{
    /// <summary>
    /// v3.16.9 (Wave 8-2) — 에이지 오브 아포칼립스: 비숍 · 매직 · 성향/기본 플레이어 카드의
    /// 공용 상태·수치·반응 훅.
    ///
    ///  · <b>자원 카드</b>는 원작 RRG 의 플레이어 카드 종류(Resource)다. 비숍 덱의 '자원 카드를 버린다 /
    ///    자원 카드마다 / 자원 카드를 손에 넣는다'는 모두 이 종류를 가리킨다(Energy·Genius·Strength·
    ///    The Power of X·축적된 에너지).  에너지 흡수는 공격으로 받은 피해만큼 덱 위에서 버리고
    ///    그중 자원 카드를 손에 넣는다.
    ///  · <b>매직</b>은 덱 맨 위 카드를 앞면으로 둔 채 플레이한다. 단계당 1회 그 카드를 손에 있는 것처럼
    ///    비용 -1 로 플레이할 수 있고, 왕관·소울소드·갑옷은 맨 위 카드의 인쇄 자원 아이콘을 본다.
    ///    카드별 효과는 Wave82Cards.cs, 등록은 Cards/Handlers/Wave82Handlers.cs.
    /// </summary>
    public sealed partial class Game
    {
        // ══════════════════════════════════════════════ 아이덴티티 판정

        public bool W82IsBishop(PlayerState p)
        {
            return p != null && p.HeroDef != null && p.HeroDef.Code == "45001a";
        }

        public bool W82IsMagik(PlayerState p)
        {
            return p != null && p.HeroDef != null && p.HeroDef.Code == "45030a";
        }

        public PlayerState W82BishopPlayer()
        {
            return Players.FirstOrDefault(p => p != null && !p.Defeated && W82IsBishop(p));
        }

        public PlayerState W82MagikPlayer()
        {
            return Players.FirstOrDefault(p => p != null && !p.Defeated && W82IsMagik(p));
        }

        // ══════════════════════════════════════════════ 자원 카드(플레이어 카드 종류 Resource)

        public static bool W82IsResourceCard(Card c)
        {
            return c != null && c.Def != null && c.Def.Kind == CardType.Resource;
        }

        public int W82ResourceCardsInHand(PlayerState p = null)
        {
            PlayerState q = p ?? Active;
            return q == null ? 0 : q.Hand.Count(W82IsResourceCard);
        }

        /// <summary>이 카드 정의에 그 인쇄 자원 아이콘이 있는가.</summary>
        public static bool W82HasPrintedIcon(CardDef d, string icon)
        {
            if (d == null || d.Res == null || string.IsNullOrEmpty(icon)) return false;
            return d.Res.Any(r => string.Equals(r, icon, StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>이 카드에 인쇄된 자원 아이콘 수.</summary>
        public static int W82PrintedIconCount(Card c)
        {
            return c == null || c.Def == null || c.Def.Res == null ? 0 : c.Def.Res.Count;
        }

        static readonly string[] W82AllIcons = { "energy", "mental", "physical", "wild" };

        /// <summary>이 카드에 인쇄된 자원 아이콘 종류(첫 번째). 없으면 빈 문자열.</summary>
        public static string W82FirstPrintedIcon(Card c)
        {
            if (c == null || c.Def == null || c.Def.Res == null) return "";
            foreach (string r in c.Def.Res)
                foreach (string k in W82AllIcons)
                    if (string.Equals(r, k, StringComparison.OrdinalIgnoreCase)) return k;
            return "";
        }

        /// <summary>손에서 자원 카드 1장을 골라 버린다(없으면 null).</summary>
        public Card W82PickResourceCardInHand(string title, PlayerState p = null)
        {
            PlayerState q = p ?? Active;
            var cands = q.Hand.Where(W82IsResourceCard).ToList();
            if (cands.Count == 0) return null;
            return cands.Count == 1 ? cands[0] : PickCharacter(title, cands);
        }

        /// <summary>덱 맨 위 카드를 앞면으로 둔 채 보는 상태인가(매직 히어로 형태).</summary>
        public bool W82MagikTopFaceup(PlayerState p = null)
        {
            PlayerState q = p ?? Active;
            if (!W82IsMagik(q) || q.Form != Form.Hero || q.Identity == null) return false;
            return !IsTextBlanked(q.Identity);
        }

        public Card W82TopOfDeck(PlayerState p = null)
        {
            PlayerState q = p ?? Active;
            return q != null && q.Deck.Count > 0 ? q.Deck[0] : null;
        }

        /// <summary>매직의 덱 맨 위 카드에 두 아이콘 중 하나라도 인쇄돼 있는가.</summary>
        public bool W82TopHasIcon(string a, string b, PlayerState p = null)
        {
            PlayerState q = p ?? Active;
            // 매직 본문이 무효면 덱 맨 위가 앞면이 아니므로 아이콘 조건도 성립하지 않는다.
            if (W82IsMagik(q) && !W82MagikTopFaceup(q)) return false;
            Card top = W82TopOfDeck(q);
            if (top == null || top.Def == null) return false;
            return W82HasPrintedIcon(top.Def, a) || W82HasPrintedIcon(top.Def, b);
        }

        // ══════════════════════════════════════════════ 비숍 — 에너지 흡수(45001a)

        /// <summary>
        /// 공격으로 아이덴티티가 피해를 받은 뒤 — 비숍이면 에너지 흡수를 묻는다(선택 반응).
        /// StrikeTarget 이 실제 피해를 준 뒤 호출한다.
        /// </summary>
        public void W82AfterAttackDamage(Card target, Card attacker, int dealt)
        {
            if (target == null || dealt <= 0 || GameEnded || attacker == null) return;
            if (attacker.Def == null) return;
            if (attacker.Def.Kind != CardType.Villain && attacker.Def.Kind != CardType.Minion) return;
            PlayerState p = PlayerOf(target);
            if (p == null || p.Defeated || !W82IsBishop(p) || p.Form != Form.Hero || p.Identity == null) return;
            if (p.Identity.Damage >= p.Identity.MaxHp) return;
            if (IsTextBlanked(p.Identity)) return;
            using (As(p))
            {
                var prompt = new ChoicePrompt
                {
                    Title = "에너지 흡수",
                    Message = $"공격으로 피해 {dealt}점을 받았습니다. 덱 맨 위에서 {dealt}장을 버리고 그중 자원 카드를 손에 넣을까요?",
                    PreviewCode = "45001a",
                    Mode = ChoiceMode.Interrupt,
                    CancelLabel = "넘어간다"
                };
                prompt.Add("에너지 흡수 해결");
                if (Choose(prompt) != 0) return;
                W82ResolveEnergyAbsorption(p, dealt);
            }
        }

        /// <summary>에너지 흡수 본체 — 덱 위에서 n장을 버리고 그중 자원 카드를 손에 넣는다.</summary>
        public void W82ResolveEnergyAbsorption(PlayerState p, int n)
        {
            if (p == null || n <= 0 || GameEnded) return;
            using (As(p))
            {
                var gained = new List<Card>();
                int discarded = 0;
                // 구간43 덱 버리기 멈춤 — RRG PLAYER DECK: 버리는 도중 덱이 비면
                // 재셔플 뒤 새 덱에서 더 버리지 않는다. 처음부터 비어 있으면 재순환부터 한다.
                if (p.Deck.Count == 0) RefillPlayerDeckIfEmpty();
                for (int i = 0; i < n && p.Deck.Count > 0; i++)
                {
                    Card c = p.Deck[0];
                    p.Deck.RemoveAt(0);
                    // 봇 검수 — 거울의 미로(27087) 강제 난입: 덱에서 조우 카드를
                    // 버리려 하면 대신 뒷면 조우 카드로 받고 1장 뽑는다.
                    if (SmMazeOfMirrorsInterrupt(c)) continue;
                    discarded++;
                    if (W82IsResourceCard(c))
                    {
                        ResetCard(c);
                        c.Zone = Zone.Hand;
                        EnterHand(p, c);
                        gained.Add(c);
                    }
                    else
                    {
                        ResetCard(c);
                        c.Zone = Zone.Discard;
                        p.Discard.Add(c);
                    }
                }
                if (discarded > 0 && p.Deck.Count == 0) RefillPlayerDeckIfEmpty();
                string names = gained.Count > 0 ? string.Join(", ", gained.Select(c => c.Name)) : "없음";
                Say($"에너지 흡수: 덱 맨 위 {discarded}장을 버리고 자원 카드 {gained.Count}장을 손에 넣습니다. ({names})");
                Ui.Refresh();
                W82OfferBishopUniform(p);
            }
        }

        /// <summary>45005 비숍의 제복 — 에너지 흡수 해결 뒤 소진 → 손의 자원 카드 수만큼 치료.</summary>
        public void W82OfferBishopUniform(PlayerState p)
        {
            if (p == null || GameEnded) return;
            Card uni = p.Play.FirstOrDefault(c => c.Def != null && c.Def.Code == "45005" && !c.Exhausted && !IsTextBlanked(c));
            if (uni == null) return;
            using (As(p))
            {
                int heal = W82ResourceCardsInHand(p);
                var prompt = new ChoicePrompt
                {
                    Title = "비숍의 제복",
                    Message = $"비숍의 제복을 소진해 비숍의 피해 {heal}점을 치료할까요? (손의 자원 카드 {heal}장)",
                    PreviewCode = "45005",
                    CancelLabel = "사용하지 않음"
                };
                prompt.Add("소진하고 치료");
                if (Choose(prompt) != 0) return;
                uni.Exhausted = true;
                Heal(p.Identity, heal);
                Say($"비숍의 제복: 피해 {heal}점을 치료합니다.");
                Ui.Refresh();
            }
        }

        // ══════════════════════════════════════════════ 형태 전환 반응 — 비숍 일상 · 매직 일상

        /// <summary>
        /// 형태를 바꾼 뒤의 반응 — 45001b 시간적 전이(일상 전환) · 45030b 주문 회수(히어로 전환).
        /// </summary>
        public void W82AfterFormChange(PlayerState p, bool toAlterEgo)
        {
            if (p == null || GameEnded || p.Identity == null) return;
            if (toAlterEgo)
            {
                if (!W82IsBishop(p) || IsTextBlanked(p.Identity)) return;
                var cands = p.Discard.Where(c => c.Def != null && HasTrait(c, "Temporal")).ToList();
                if (cands.Count == 0) return;
                using (As(p))
                {
                    var prompt = new ChoicePrompt
                    {
                        Title = "시간적 전이",
                        Message = "버린 더미에서 [[시간적]] 카드 1장을 손에 넣을까요?",
                        PreviewCode = "45001b",
                        CancelLabel = "넘어간다"
                    };
                    prompt.Add("손에 넣는다");
                    if (Choose(prompt) != 0) return;
                    Card pick = cands.Count == 1 ? cands[0] : PickCharacter("시간적 전이 — 가져올 [[시간적]] 카드", cands);
                    if (pick == null) return;
                    p.Discard.Remove(pick);
                    ResetCard(pick);
                    pick.Zone = Zone.Hand;
                    EnterHand(p, pick);
                    Say($"시간적 전이: 버린 더미에서 {Josa.QEul(pick.Name)} 손에 넣습니다.");
                    Ui.Refresh();
                }
                return;
            }
            // 히어로로 전환 — 매직: 버린 더미의 [[주문]] 1장을 덱 맨 위에(단계당 1회)
            if (!W82IsMagik(p) || IsTextBlanked(p.Identity)) return;
            var rule = LimitRegistry.ForAbility("45030b", "hero-form");
            if (!LimitUsage.CanUse(rule, p.Identity, p)) return;
            var spells = p.Discard.Where(c => c.Def != null && HasTrait(c, "Spell")).ToList();
            if (spells.Count == 0) return;
            using (As(p))
            {
                var prompt = new ChoicePrompt
                {
                    Title = "일리아나 라스푸틴",
                    Message = "버린 더미에서 [[주문]] 카드 1장을 골라 덱 맨 위에 놓을까요? (단계당 1회)",
                    PreviewCode = "45030b",
                    Mode = ChoiceMode.Interrupt,
                    CancelLabel = "넘어간다"
                };
                prompt.Add("덱 맨 위에 놓는다");
                if (Choose(prompt) != 0) return;
                Card pick = spells.Count == 1 ? spells[0] : PickCharacter("일리아나 라스푸틴 — 덱 맨 위에 놓을 [[주문]]", spells);
                if (pick == null) return;
                if (!LimitUsage.TryConsume(rule, p.Identity, p)) return;
                p.Discard.Remove(pick);
                ResetCard(pick);
                pick.Zone = Zone.Deck;
                p.Deck.Insert(0, pick);
                Say($"일리아나 라스푸틴: {Josa.QEul(pick.Name)} 덱 맨 위에 놓습니다.");
                Ui.Refresh();
            }
        }

        // ══════════════════════════════════════════════ 매직 — 덱 맨 위 카드 플레이

        /// <summary>덱 맨 위 카드를 손에 있는 것처럼 플레이할 때 그 카드(비용 -1 판정용).</summary>
        public Card W82MagikDiscountCard;

        /// <summary>45030a — 단계당 1회, 덱 맨 위 카드를 비용 -1 로 플레이한다.</summary>
        public void W82MagikPlayTop()
        {
            if (GameEnded || Phase != Phase.Player) { Say("지금은 플레이어 페이즈가 아닙니다."); return; }
            PlayerState p = Active;
            if (!W82IsMagik(p) || p.Form != Form.Hero || p.Identity == null)
            {
                Say("덱 맨 위 플레이는 매직(히어로 형태)만 쓸 수 있습니다.");
                Ui.Sound(SoundKind.Deny);
                return;
            }
            if (IsTextBlanked(p.Identity)) { Say(TextBlankBlock(p.Identity)); Ui.Sound(SoundKind.Deny); return; }
            var rule = LimitRegistry.ForAbility("45030a", "top-play");
            if (!LimitUsage.CanUse(rule, p.Identity, p))
            {
                Say("덱 맨 위 플레이: 이번 단계에 이미 사용했습니다.");
                Ui.Sound(SoundKind.Deny);
                return;
            }
            // 덱이 비어 있으면 버린 더미를 섞어 새 덱을 만든 뒤 맨 위를 본다.
            if (p.Deck.Count == 0) RefillPlayerDeckIfEmpty();
            if (p.Deck.Count == 0) { Say("덱이 비어 있습니다."); Ui.Sound(SoundKind.Deny); return; }
            Card top = p.Deck[0];
            if (top.Def == null) return;
            if (top.Def.Kind == CardType.Resource)
            {
                Say($"덱 맨 위는 자원 카드({top.Name})라 플레이할 수 없습니다.");
                Ui.Sound(SoundKind.Deny);
                return;
            }
            string block = PlayBlockReason(top);
            if (block != null)
            {
                Say(block);
                Ui.Sound(SoundKind.Deny);
                return;
            }
            var prompt = new ChoicePrompt
            {
                Title = "덱 맨 위 플레이",
                Message = $"덱 맨 위 {Josa.QEul(top.Name)} 손에 있는 것처럼 플레이할까요? (자원 비용 -1 · 단계당 1회)",
                PreviewCode = top.Def.Code,
                CancelLabel = "넘어간다"
            };
            prompt.Add("플레이한다");
            if (Choose(prompt) != 0) return;
            int playedBefore = p.CardsPlayedThisRound;
            p.Deck.RemoveAt(0);
            ResetCard(top);
            top.Zone = Zone.Hand;
            EnterHand(p, top);
            W82MagikDiscountCard = top;
            Say($"덱 맨 위: {Josa.QEul(top.Name)} 플레이합니다. (비용 -1)");
            try
            {
                PlayCard(top);
            }
            finally
            {
                W82MagikDiscountCard = null;
            }
            bool played = p.CardsPlayedThisRound > playedBefore;
            if (played)
            {
                // 실제로 플레이한 경우에만 단계당 1회를 소모한다. 강타처럼 손으로
                // 되돌아온 카드도 플레이된 것이므로 덱으로 되돌리지 않는다.
                LimitUsage.TryConsume(rule, p.Identity, p);
            }
            else if (p.Hand.Contains(top))
            {
                // 플레이하지 못했으면(비용 부족·취소) 덱 맨 위로 돌려놓는다.
                p.Hand.Remove(top);
                ResetCard(top);
                top.Zone = Zone.Deck;
                p.Deck.Insert(0, top);
                Say($"{Josa.QEul(top.Name)} 플레이하지 않아 덱 맨 위로 돌려놓습니다.");
            }
            Ui.Refresh();
        }

        /// <summary>ComputeCost 보정 — 덱 맨 위에서 플레이하는 카드만 -1.</summary>
        public int W82MagikTopPlayDiscount(CardDef def)
        {
            if (def == null || W82MagikDiscountCard == null) return 0;
            if (!ReferenceEquals(W82MagikDiscountCard.Def, def)) return 0;
            return 1;
        }

        // ══════════════════════════════════════════════ 매직 — 맨 위 카드 아이콘 보정

        /// <summary>45033 매직의 왕관 — 침착.</summary>
        public bool W82IsSteady(Card c)
        {
            if (c == null || c.Def == null) return false;
            PlayerState p = PlayerOf(c);
            if (p == null || c != p.Identity || !W82IsMagik(p)) return false;
            return p.Play.Any(x => x.Def != null && x.Def.Code == "45033" && !IsTextBlanked(x));
        }

        public int W82HeroThwBonus(PlayerState p)
        {
            if (p == null || !W82IsMagik(p) || p.Form != Form.Hero) return 0;
            if (!p.Play.Any(c => c.Def != null && c.Def.Code == "45033" && !IsTextBlanked(c))) return 0;
            return W82TopHasIcon("mental", "wild", p) ? 1 : 0;
        }

        public int W82HeroAtkBonus(PlayerState p)
        {
            if (p == null || !W82IsMagik(p) || p.Form != Form.Hero) return 0;
            if (!p.Play.Any(c => c.Def != null && c.Def.Code == "45034" && !IsTextBlanked(c))) return 0;
            return W82TopHasIcon("physical", "wild", p) ? 1 : 0;
        }

        public int W82HeroDefBonus(PlayerState p)
        {
            if (p == null || !W82IsMagik(p) || p.Form != Form.Hero) return 0;
            if (!p.Play.Any(c => c.Def != null && c.Def.Code == "45035" && !IsTextBlanked(c))) return 0;
            return W82TopHasIcon("energy", "wild", p) ? 1 : 0;
        }

        /// <summary>45035 신비한 갑옷 — 보복 1.</summary>
        public int W82HeroRetaliateBonus(PlayerState p)
        {
            if (p == null || !W82IsMagik(p) || p.Form != Form.Hero) return 0;
            return p.Play.Any(c => c.Def != null && c.Def.Code == "45035" && !IsTextBlanked(c)) ? 1 : 0;
        }

        /// <summary>45034 소울소드 — 기본 공격 관통.</summary>
        public bool W82BasicAttackPiercing(PlayerState p = null)
        {
            PlayerState q = p ?? Active;
            if (q == null || !W82IsMagik(q) || q.Form != Form.Hero) return false;
            return q.Play.Any(c => c.Def != null && c.Def.Code == "45034" && !IsTextBlanked(c));
        }

        // ══════════════════════════════════════════════ 비숍 소총 · 과충전 · 나란히 등 수치 훅

        /// <summary>45004 비숍의 소총 — 손의 자원 카드 수만큼 피해(원거리).</summary>
        public void W82BishopRifle(Card rifle)
        {
            if (rifle == null || rifle.Def == null || GameEnded) return;
            if (IsTextBlanked(rifle)) { Say(TextBlankBlock(rifle)); Ui.Sound(SoundKind.Deny); return; }
            if (Form != Form.Hero) { Say("비숍의 소총은 히어로 형태에서만 쓸 수 있습니다."); Ui.Sound(SoundKind.Deny); return; }
            if (rifle.Exhausted) { Say("비숍의 소총이 이미 소진되었습니다."); Ui.Sound(SoundKind.Deny); return; }
            int dmg = W82ResourceCardsInHand(Active);
            // 구간43 E4 — 원거리(Ranged)는 보복 무시일 뿐 경호(Guard)를 무시하지 않는다.
            // 자원 카드가 0장이어도 효과 없는 공격으로 개시할 수 있다(소진 비용과 대상은 그대로 필요하다).
            Card target = PickEnemy("비숍의 소총 — 피해를 줄 적", true, true, false);
            if (target == null) return;
            rifle.Exhausted = true;
            Say($"비숍의 소총: 손의 자원 카드 {dmg}장 → {target.Name}에게 피해 {dmg}점 (원거리)");
            Ui.Animate(AnimKind.HeroStrike, target.Uid, dmg.ToString());
            Ui.Pause(220);
            StrikeAndRetaliate(Identity, target, dmg, rifle.Name, false, false, false, true);
            Ui.Refresh();
        }

        /// <summary>45006 과충전 — 손의 자원 카드 1장을 버려 아이콘 수만큼 충전 카운터.</summary>
        public void W82SuperChargedAction(Card up)
        {
            if (up == null || up.Def == null || GameEnded) return;
            if (IsTextBlanked(up)) { Say(TextBlankBlock(up)); Ui.Sound(SoundKind.Deny); return; }
            Card res = W82PickResourceCardInHand("과충전 — 버릴 자원 카드");
            if (res == null) { Say("과충전: 손에 자원 카드가 없습니다."); Ui.Sound(SoundKind.Deny); return; }
            int icons = W82PrintedIconCount(res);
            DiscardFromHand(res, "과충전");
            up.Counters += icons;
            Say($"과충전: {Josa.QEul(res.Name)} 버려 충전 카운터 {icons}개를 놓습니다. (총 {up.Counters})");
            Ui.Refresh();
        }

        /// <summary>45006 난입 — 기본 공격 전에 과충전을 버려 충전 카운터당 공격 +2(최대 +8).</summary>
        public int W82OfferSuperCharged()
        {
            if (GameEnded || Form != Form.Hero) return 0;
            int total = 0;
            // 복사본마다 별도 난입이다. 한 장을 거절해도 다른 복사본은 다시 묻는다.
            foreach (Card up in Play.Where(c => c.Def != null && c.Def.Code == "45006" && c.Counters > 0 && !IsTextBlanked(c)).ToList())
            {
                if (GameEnded || !Play.Contains(up)) continue;
                int bonus = Math.Min(8, up.Counters * 2);
                var prompt = new ChoicePrompt
                {
                    Title = "과충전",
                    Message = $"과충전을 버려 이번 기본 공격에 공격 +{bonus}를 얻을까요? (충전 카운터 {up.Counters})",
                    PreviewCode = "45006",
                    Mode = ChoiceMode.Interrupt,
                    CancelLabel = "넘어간다"
                };
                prompt.Add("버리고 공격 +" + bonus);
                if (Choose(prompt) != 0) continue;
                Play.Remove(up);
                DiscardPlayerCard(up);
                Say($"과충전: 충전 카운터 {up.Counters}개 → 이번 공격 +{bonus}");
                total += bonus;
            }
            return total;
        }

        // ══════════════════════════════════════════════ 사이드킥 · 팀 훈련

        /// <summary>45015 사이드킥이 장착된 동료(없으면 null).</summary>
        public Card W82SidekickOf(PlayerState p)
        {
            if (p == null) return null;
            foreach (Card c in p.Play)
            {
                if (c.Def == null || c.Def.Kind != CardType.Ally) continue;
                if (c.Attachments.Any(a => a.Def != null && a.Def.Code == "45015" && !IsTextBlanked(a))) return c;
            }
            return null;
        }

        /// <summary>45013 팀 훈련 — 이 플레이어가 조종하는 동료 체력 +1.</summary>
        public bool W82TeamTrainingInPlay
        {
            get { return Play.Any(c => c.Def != null && (c.Def.Code == "45013") && !IsTextBlanked(c)); }
        }

        /// <summary>45015 사이드킥 반응 — 기본 회복 뒤 장착 동료 피해 2 치료.
        /// 구간43 E2 — "After you make a basic recovery"라 회복한 플레이어의
        /// 사이드킥만 제시한다(다른 플레이어 회복에 내 사이드킥이 뜨지 않는다).</summary>
        public void W82AfterBasicRecovery(PlayerState recovering = null)
        {
            if (GameEnded) return;
            PlayerState p = recovering ?? Active;
            if (p == null || p.Defeated) return;
            Card side = W82SidekickOf(p);
            if (side == null) return;
            using (As(p))
            {
                var prompt = new ChoicePrompt
                {
                    Title = "사이드킥",
                    Message = $"기본 회복을 했습니다. 사이드킥 '{side.Name}'의 피해 2점을 치료할까요?",
                    PreviewCode = "45015",
                    CancelLabel = "넘어간다"
                };
                prompt.Add("2점 치료");
                if (Choose(prompt) != 0) return;
                Heal(side, 2);
                Say($"사이드킥: '{side.Name}'의 피해 2점을 치료합니다.");
                Ui.Refresh();
            }
        }

        /// <summary>45014 첨단 슈트 반응 — 장착된 동료가 하수인·부가 음모를 격파한 뒤.</summary>
        public void W82AdvancedSuitAfterAllyDefeat(Card ally)
        {
            if (ally == null || GameEnded) return;
            Card suit = ally.Attachments.FirstOrDefault(a => a.Def != null && a.Def.Code == "45014" && !IsTextBlanked(a));
            if (suit == null) return;
            // "your hand"는 슈트 조종자의 손이다. 다른 플레이어 동료에게 붙였으면
            // 동료 조종자가 아니라 슈트를 낸 플레이어 기준으로 해결한다.
            PlayerState owner = suit.Owner ?? ControllerOf(ally) ?? Active;
            if (owner == null || owner.Defeated) return;
            using (As(owner))
            {
                var cands = Hand.ToList();
                if (cands.Count == 0) return;
                var prompt = new ChoicePrompt
                {
                    Title = "첨단 슈트",
                    Message = $"{Josa.QIga(ally.Name)} 격파했습니다. 손에서 카드 1장을 버려 그 카드의 자원 1개마다 피해 1점을 치료할까요?",
                    PreviewCode = "45014",
                    CancelLabel = "넘어간다"
                };
                prompt.Add("버리고 치료");
                if (Choose(prompt) != 0) return;
                Card pick = cands.Count == 1 ? cands[0] : PickCharacter("첨단 슈트 — 버릴 카드", cands);
                if (pick == null) return;
                int heal = W82PrintedIconCount(pick);
                DiscardFromHand(pick, "첨단 슈트");
                Heal(ally, heal);
                Say($"첨단 슈트: {Josa.QEul(pick.Name)} 버려 '{ally.Name}'의 피해 {heal}점을 치료합니다.");
                Ui.Refresh();
            }
        }

        // ══════════════════════════════════════════════ 성향·기본 동료 반응

        /// <summary>45020 리전 — 기본 능력을 사용한 뒤 덱 맨 위를 버려 아이콘에 따라 효과.</summary>
        public void W82AfterAllyBasicPower(Card ally)
        {
            if (ally == null || ally.Def == null || GameEnded) return;
            if (ally.Def.Code != "45020" || !Play.Contains(ally) || IsTextBlanked(ally)) return;
            var prompt = new ChoicePrompt
            {
                Title = "리전",
                Message = "기본 능력을 사용했습니다. 덱 맨 위 카드를 버려 그 자원 아이콘에 따라 효과를 해결할까요?",
                PreviewCode = "45020",
                CancelLabel = "넘어간다"
            };
            prompt.Add("덱 맨 위를 버린다");
            if (Choose(prompt) != 0) return;
            if (Deck.Count == 0 && !RefillPlayerDeckIfEmpty()) return;
            if (Deck.Count == 0) return;
            Card top = TopDiscardCandidate();   // 봇 검수(별건) — 공용 덱 위 버리기(거울의 미로·재순환·반응)
            if (top == null) return;
            Say($"리전: 덱 맨 위 {Josa.QEul(top.Name)} 버립니다. (자원: {PrintedResourceLabel(top)})");
            bool any = false;
            // 복수 아이콘이 인쇄된 카드는 해당 항목을 각각 한 번씩 해결한다.
            // 피해 효과는 공격이 아니므로 경호를 무시한다.
            if (W82HasPrintedIcon(top.Def, "energy"))
            {
                any = true;
                Card target = PickEnemy("리전 — 피해 2점을 줄 적", true, true, true);
                if (target != null) DealDamage(target, 2, false, "리전", true);
            }
            if (W82HasPrintedIcon(top.Def, "mental"))
            {
                any = true;
                Card sch = PickSchemeForThreatRemoval(2);
                if (sch != null) RemoveThreat(sch, 2, "리전", ThreatRemovalSource.Direct);
            }
            if (W82HasPrintedIcon(top.Def, "physical"))
            {
                any = true;
                if (Play.Contains(ally)) Heal(ally, 2);
            }
            // 아이콘 검사 문구 명시 — [wild]만으로는 어느 분기도 발생하지 않는다.
            if (!any) Say("리전: 에너지·정신·육체 인쇄 아이콘이 없어 추가 효과가 없습니다."
                + (top.Def.Res != null && top.Def.Res.Contains("wild") ? " ([wild]는 어느 효과로도 세지 않음)" : ""));
            Ui.Refresh();
        }

        /// <summary>45012 X-23 — 공격해 적을 격파한 뒤 준비.</summary>
        public void W82AfterAllyAttack(Card ally, Card target)
        {
            if (ally == null || ally.Def == null || GameEnded) return;
            if (ally.Def.Code != "45012" || !Play.Contains(ally) || IsTextBlanked(ally)) return;
            if (target == null || Enemies.Contains(target)) return;
            var prompt = new ChoicePrompt
            {
                Title = "X-23",
                Message = "적을 격파했습니다. X-23을 준비시킬까요?",
                PreviewCode = "45012",
                CancelLabel = "넘어간다"
            };
            prompt.Add("준비시킨다");
            if (Choose(prompt) != 0) return;
            TryReady(ally, "X-23", Active);
            Say("X-23: 적을 격파해 준비합니다.");
            Ui.Refresh();
        }

        /// <summary>45011 케이블 — 부가 음모를 격파한 뒤 카드 1장.</summary>
        public void W82AfterAllyThwartDefeatedScheme(Card ally, bool sideSchemeDefeated)
        {
            if (ally == null || ally.Def == null || GameEnded || !sideSchemeDefeated) return;
            if (ally.Def.Code != "45011" || !Play.Contains(ally) || IsTextBlanked(ally)) return;
            var prompt = new ChoicePrompt
            {
                Title = "케이블",
                Message = "부가 음모를 격파했습니다. 카드 1장을 뽑을까요?",
                PreviewCode = "45011",
                CancelLabel = "넘어간다"
            };
            prompt.Add("카드 1장을 뽑는다");
            if (Choose(prompt) != 0) return;
            DrawToHand(1);
            Say("케이블: 부가 음모를 격파해 카드 1장을 뽑습니다.");
            Ui.Refresh();
        }

        /// <summary>45041 골드볼즈 — 공격할 때 덱 위에서 최대 3장을 버려 +X.</summary>
        public int W82OfferGoldballs(Card ally)
        {
            if (ally == null || ally.Def == null || GameEnded) return 0;
            if (ally.Def.Code != "45041" || !Play.Contains(ally) || IsTextBlanked(ally)) return 0;
            if (Deck.Count == 0 && !RefillPlayerDeckIfEmpty()) return 0;
            if (Deck.Count == 0) return 0;
            var prompt = new ChoicePrompt
            {
                Title = "골드볼즈",
                Message = "덱 맨 위에서 몇 장을 버려 이번 공격에 공격 +1씩 얻을까요? (최대 3장)",
                PreviewCode = "45041",
                Mode = ChoiceMode.Interrupt,
                CancelLabel = "넘어간다"
            };
            for (int i = 1; i <= 3; i++) prompt.Add(i + "장 버리고 공격 +" + i);
            int chosen = Choose(prompt);
            if (chosen < 0 || chosen >= 3) return 0;
            int want = chosen + 1;
            int n = 0;
            // 구간43 덱 버리기 멈춤 — 버리는 도중 덱이 비면 재셔플 뒤 더 버리지 않는다.
            while (n < want && Deck.Count > 0)
            {
                Card c = TopDiscardCandidate();   // 봇 검수(별건) — 공용 덱 위 버리기(거울의 미로·재순환·반응)
                if (c == null) break;
                n++;
                Say($"골드볼즈: {Josa.QEul(c.Name)} 버립니다.");
            }
            if (n > 0 && Deck.Count == 0) RefillPlayerDeckIfEmpty();
            if (n > 0) Say($"골드볼즈: {n}장을 버려 이번 공격 +{n}");
            Ui.Refresh();
            return n;
        }

        /// <summary>45052 영적 명상 — 카드 2장 뽑고 1장 버린다.</summary>
        public void W82SpiritualMeditation()
        {
            DrawToHand(2);
            if (Hand.Count == 0) return;
            var cands = Hand.ToList();
            Card pick = cands.Count == 1 ? cands[0] : PickCharacter("영적 명상 — 버릴 카드", cands, true);
            if (pick == null) pick = cands[0];
            DiscardFromHand(pick, "영적 명상");
            Say($"영적 명상: 카드 2장을 뽑고 {Josa.QEul(pick.Name)} 버립니다.");
            Ui.Refresh();
        }

        // ══════════════════════════════════════════════ 공격 이벤트 반응 · 기본 공격 반응

        /// <summary>45044 방어 시험 — [[공격]] 이벤트를 플레이한 뒤 시험 카운터.</summary>
        public void W82AfterCardPlayed(Card card)
        {
            if (card == null || card.Def == null || GameEnded) return;
            if (card.Def.Kind != CardType.Event || !HasTrait(card, "Attack")) return;
            var tests = Play.Where(c => c.Def != null && c.Def.Code == "45044" && !IsTextBlanked(c)).ToList();
            foreach (Card up in tests)
            {
                if (GameEnded) return;
                var prompt = new ChoicePrompt
                {
                    Title = "방어 시험",
                    Message = $"[[공격]] 이벤트를 플레이했습니다. 시험 카운터 1개를 놓을까요? (현재 {up.Counters}/5)",
                    PreviewCode = "45044",
                    CancelLabel = "넘어간다"
                };
                prompt.Add("카운터를 놓는다");
                if (Choose(prompt) != 0) continue;
                up.Counters += 1;
                Say($"방어 시험: 시험 카운터 {up.Counters}/5");
                if (up.Counters >= 5)
                {
                    Play.Remove(up);
                    DiscardPlayerCard(up);
                    // 피해 효과는 공격이 아니므로 경호를 무시한다. 대상 선택을
                    // 취소해도 강제 부분은 기본 대상으로 해결한다.
                    Card target = PickEnemy("방어 시험 — 피해 5점을 줄 적", true, true, true);
                    if (target == null) target = Enemies.FirstOrDefault();
                    if (target != null)
                    {
                        Say($"방어 시험: 카운터 5개 → {target.Name}에게 피해 5점");
                        DealDamage(target, 5, false, "방어 시험", true);
                    }
                }
                Ui.Refresh();
            }
        }

        /// <summary>45043 피의 분노 — 기본 공격으로 적을 격파한 뒤 소진 + 피해 1 → 1장.</summary>
        public void W82AfterBasicAttack(Card target)
        {
            if (target == null || GameEnded) return;
            if (Enemies.Contains(target)) return;
            Card rage = Play.FirstOrDefault(c => c.Def != null && c.Def.Code == "45043" && !c.Exhausted && !IsTextBlanked(c));
            if (rage == null) return;
            var prompt = new ChoicePrompt
            {
                Title = "피의 분노",
                Message = "기본 공격으로 적을 격파했습니다. 피의 분노를 소진하고 피해 1점을 받아 카드 1장을 뽑을까요?",
                PreviewCode = "45043",
                CancelLabel = "넘어간다"
            };
            prompt.Add("소진하고 뽑는다");
            if (Choose(prompt) != 0) return;
            rage.Exhausted = true;
            Say("피의 분노: 피해 1점을 받고 카드 1장을 뽑습니다.");
            DealDamage(Identity, 1, false, "피의 분노");
            if (!GameEnded && Identity != null && Identity.Damage < Identity.MaxHp && !Active.Defeated) DrawToHand(1);
            Ui.Refresh();
        }

        // ══════════════════════════════════════════════ 난입 — 에너지 전환 · 마법 장벽 · 콜로서스

        /// <summary>이번 공격에서 45009 에너지 전환을 썼는가(3 초과 피해 금지).</summary>
        public bool W82EnergyConversionThisAttack;
        public PlayerState W82EnergyConversionPlayer;
        public Card W82EnergyConversionAttacker;

        public void W82ClearEnergyConversion()
        {
            W82EnergyConversionThisAttack = false;
            W82EnergyConversionPlayer = null;
            W82EnergyConversionAttacker = null;
        }

        /// <summary>
        /// 45009 에너지 전환 — 방어 선언·방어력 적용 뒤 비숍 아이덴티티가 실제로
        /// 받으려는 피해에만 상한 3을 적용한다. 동료가 방어하면 그 동료에게는
        /// 적용하지 않고, 압살로 아이덴티티에게 넘어온 피해에는 적용한다.
        /// </summary>
        public int W82ApplyEnergyConversionCap(Card target, Card attacker, int damage)
        {
            if (!W82EnergyConversionThisAttack || target == null || damage <= 0) return damage;
            if (W82EnergyConversionAttacker != null && attacker != W82EnergyConversionAttacker) return damage;
            PlayerState p = PlayerOf(target);
            if (p == null || p != W82EnergyConversionPlayer || target != p.Identity) return damage;
            int capped = Math.Min(damage, 3);
            if (capped < damage) Say($"에너지 전환: 비숍이 이 공격으로 받는 피해를 {damage} → {capped}로 제한합니다.");
            W82ClearEnergyConversion();
            return capped;
        }

        public List<ReactionOffer> W82AttackInterruptOffers(int[] box, Card attacker)
        {
            var list = new List<ReactionOffer>();
            // 구간43 E1 — 기본 공격력 0이어도 지연 부스트가 있으면 난입을 제시한다.
            if (GameEnded || attacker == null || (box[0] <= 0 && !HasPendingAttackBoostFor(attacker))) return list;
            // ── 45009 에너지 전환 (비숍)
            if (Form == Form.Hero && W82IsBishop(Active) && Identity != null && !IsTextBlanked(Identity) &&
                !W82EnergyConversionThisAttack &&
                HandLikeCards().Any(c => c.Def != null && c.Def.Code == "45009"))
            {
                var resCards = Discard.Where(W82IsResourceCard).ToList();
                list.Add(new ReactionOffer
                {
                    Name = "에너지 전환",
                    Label = "자원 카드를 덱에 섞고 피해 3 초과 금지",
                    Detail = "에너지 전환 (손패)",
                    Code = "45009",
                    Title = "에너지 전환",
                    MessageOf = () => $"버린 더미의 자원 카드 {resCards.Count}장을 덱에 섞어 넣고, 이 공격으로 3점을 초과하는 피해를 받지 않겠습니까?",
                    Available = () => !GameEnded && (box[0] > 0 || HasPendingAttackBoostFor(attacker)) &&
                        Form == Form.Hero && W82IsBishop(Active) &&
                        HandLikeCards().Any(c => c.Def != null && c.Def.Code == "45009"),
                    Use = () =>
                    {
                        Card ev = HandLikeCards().FirstOrDefault(c => c.Def != null && c.Def.Code == "45009");
                        if (ev == null) return false;
                        if (!MtsPayAndDiscard(ev, "에너지 전환")) return false;
                        int n = 0;
                        foreach (Card c in Discard.Where(W82IsResourceCard).ToList())
                        {
                            Discard.Remove(c);
                            ResetCard(c);
                            c.Zone = Zone.Deck;
                            Deck.Add(c);
                            n++;
                        }
                        if (n > 0) Shuffle(Deck);
                        W82EnergyConversionThisAttack = true;
                        W82EnergyConversionPlayer = Active;
                        W82EnergyConversionAttacker = attacker;
                        Say($"에너지 전환: 자원 카드 {n}장을 덱에 섞어 넣습니다. 비숍은 이 공격으로 3점을 초과하는 피해를 받지 않습니다.");
                        Ui.Refresh();
                        return true;
                    }
                });
            }
            // ── 45040 마법 장벽 (매직)
            // 구간43 E3 — "When an enemy initiates an attack"이라 공격받는 플레이어가
            // 아니어도 매직 플레이어가 자기 손패로 쓸 수 있다. 비용·덱 맨 위 아이콘은
            // 매직 플레이어 기준이다.
            foreach (PlayerState magik in PlayersInPlayerOrder()
                         .Where(q => q != null && !q.Defeated && q.Form == Form.Hero && W82IsMagik(q) &&
                                     q.Identity != null && !IsTextBlanked(q.Identity) &&
                                     HandLikeCards(q).Any(c => c.Def != null && c.Def.Code == "45040"))
                         .ToList())
            {
                PlayerState owner = magik;
                bool zaps = W82TopHasIcon("energy", "wild", owner);
                list.Add(new ReactionOffer
                {
                    Name = "마법 장벽",
                    Label = "피해 3 방지" + (zaps ? " + 공격한 적에게 피해 3" : ""),
                    Detail = owner == Active ? "마법 장벽 (손패)" : $"마법 장벽 ({owner.Label} 손패)",
                    Code = "45040",
                    Owner = owner,
                    Title = "마법 장벽",
                    MessageOf = () => zaps
                        ? $"이 공격의 피해 3점을 방지하고 공격한 적에게 피해 3점을 줄까요? (맨 위 카드 아이콘)"
                        : "이 공격의 피해 3점을 방지할까요?",
                    Available = () => !GameEnded && (box[0] > 0 || HasPendingAttackBoostFor(attacker)) &&
                        owner.Form == Form.Hero && W82IsMagik(owner) && owner.Identity != null &&
                        !IsTextBlanked(owner.Identity) &&
                        HandLikeCards(owner).Any(c => c.Def != null && c.Def.Code == "45040"),
                    Use = () =>
                    {
                        Card ev = HandLikeCards(owner).FirstOrDefault(c => c.Def != null && c.Def.Code == "45040");
                        if (ev == null) return false;
                        bool paid;
                        using (As(owner)) paid = MtsPayAndDiscard(ev, "마법 장벽");
                        if (!paid) return false;
                        // 구간43 E1 — 부스트가 아직 공개 전이면 방지 3점을 예약해
                        // 부스트·★까지 붙은 최종 피해에서 막는다(구간42 E2와 같은 방식).
                        if (HasPendingAttackBoostFor(attacker))
                        {
                            ReserveMagicBarrierForCurrentAttack(attacker, 3);
                            Say("마법 장벽: 부스트 공개 뒤 최종 피해에서 3점까지 방지합니다.");
                        }
                        else
                        {
                            int real = Math.Min(box[0], 3);
                            box[0] -= real;
                            Say($"마법 장벽: 피해 {real}점 방지 (남은 {box[0]})");
                        }
                        if (zaps && attacker != null && Enemies.Contains(attacker))
                        {
                            Say("마법 장벽: 공격한 적에게 피해 3점");
                            DealDamage(attacker, 3, false, "마법 장벽", true);
                        }
                        Ui.Refresh();
                        return true;
                    }
                });
            }
            // ── 45031 콜로서스 — 손에서 플레이하고 소진 없이 방어자 선언(방어 선택 창에서 처리)
            return list;
        }

        /// <summary>45031 콜로서스 — 손에서 낼 수 있는가(방어 선택 창 판정).</summary>
        public bool W82CanOfferColossus()
        {
            if (GameEnded) return false;
            // 고유 동료라 이미 플레이 영역에 있으면 또 낼 수 없다. 원문은
            // Hero Interrupt가 아니라 Interrupt라 일상 형태에서도 쓸 수 있다.
            if (AllPlay.Any(c => c.Def != null && c.Def.Code == "45031")) return false;
            Card card = Hand.FirstOrDefault(c => c.Def != null && c.Def.Code == "45031");
            if (card == null) return false;
            return CanAfford(ComputeCost(card.Def), card);
        }

        /// <summary>45031 콜로서스 — 손에서 비용을 내고 소진 없이 방어자로 놓는다. 성공하면 그 동료.</summary>
        public Card W82PlayColossusAsDefender()
        {
            Card card = Hand.FirstOrDefault(c => c.Def != null && c.Def.Code == "45031");
            if (card == null || AllPlay.Any(c => c.Def != null && c.Def.Code == "45031")) return null;
            int cost = ComputeCost(card.Def);
            if (!MtsPayAndDiscard(card, "콜로서스", cost)) return null;
            // MtsPayAndDiscard 는 버린 더미로 보낸다 — 플레이 영역으로 옮긴다.
            if (Discard.Contains(card)) Discard.Remove(card);
            ResetCard(card);
            card.Zone = Zone.Play;
            Play.Add(card);
            card.Owner = Active;
            InitEntryCounters(card);
            Wave3OnCardPlayed(card);
            if (card.Def.ToughOnEntry && !card.Tough) AddStatus(card, Status.Tough, "강인함");
            EnforceAllyLimitAfterPlay(card);
            if (!Play.Contains(card))
            {
                Say("콜로서스: 동료 한도로 플레이 영역을 떠나 방어자로 선언할 수 없습니다.");
                Ui.Refresh();
                return null;
            }
            // 구간22 재검수 E8 — 중첩 시 이전 값 복원, 플레이한 플레이어 기록.
            bool prevByPlay = AllyEnteringByPlay;
            bool prevFromHand = AllyEnteringFromHand;
            PlayerState prevPlayedBy = AllyEnteringPlayedBy;
            AllyEnteringByPlay = true;
            AllyEnteringFromHand = true;
            AllyEnteringPlayedBy = Active;
            try { OnAllyEnter(card); }
            finally { AllyEnteringByPlay = prevByPlay; AllyEnteringFromHand = prevFromHand; AllyEnteringPlayedBy = prevPlayedBy; }
            if (!Play.Contains(card)) return null;
            Say("콜로서스: 손에서 플레이해 소진하지 않은 채 방어자로 선언합니다.");
            Ui.Refresh();
            return card;
        }

        // ══════════════════════════════════════════════ 템퍼스 · 림보 · 스텝퍼드 쿠쿠스

        /// <summary>45042 템퍼스 — 빌런이 암약하려 할 때 버려 활성화를 취소.</summary>
        public bool W82TempusCancelsVillainScheme()
        {
            if (GameEnded || Villain == null) return false;
            foreach (PlayerState p in PlayersInPlayerOrder().Where(q => q != null && !q.Defeated &&
                q.Play.Any(c => c.Def != null && c.Def.Code == "45042" && !IsTextBlanked(c))).ToList())
            {
                using (As(p))
                {
                    var prompt = new ChoicePrompt
                    {
                        Title = "템퍼스",
                        Message = "빌런이 암약하려 합니다. 템퍼스를 버려 그 활성화를 취소할까요? (뒷면 조우 카드 1장)",
                        PreviewCode = "45042",
                        Mode = ChoiceMode.Interrupt,
                        CancelLabel = "넘어간다"
                    };
                    prompt.Add("취소한다");
                    if (Choose(prompt) != 0) continue;
                    Card t = p.Play.First(c => c.Def != null && c.Def.Code == "45042");
                    if (!AllyLeavesPlay(t, "버린 더미"))
                    {
                        p.Play.Remove(t);
                        ResetCard(t);
                        t.Zone = Zone.Discard;
                        p.Discard.Add(t);
                    }
                    Say("템퍼스: 빌런의 암약 활성화를 취소합니다.");
                    Wave3GiveFacedownEncounter(p, "템퍼스");
                    Ui.Refresh();
                    return true;
                }
            }
            return false;
        }

        /// <summary>45032 림보 — 손의 카드 1장과 덱 맨 위를 교환한다.</summary>
        public void W82LimboSwap(Card limbo)
        {
            if (limbo == null || GameEnded) return;
            if (limbo.Exhausted) { Say("림보가 이미 소진되었습니다."); Ui.Sound(SoundKind.Deny); return; }
            if (Deck.Count == 0 && !RefillPlayerDeckIfEmpty()) { Say("림보: 덱이 비어 교환할 수 없습니다."); return; }
            if (Deck.Count == 0) { Say("림보: 덱이 비어 교환할 수 없습니다."); return; }
            if (Hand.Count == 0) { Say("림보: 손에 교환할 카드가 없습니다."); Ui.Sound(SoundKind.Deny); return; }
            var cands = Hand.ToList();
            Card pick = cands.Count == 1 ? cands[0] : PickCharacter("림보 — 덱 맨 위와 교환할 카드", cands);
            if (pick == null) return;
            Card top = Deck[0];
            Deck.RemoveAt(0);
            Hand.Remove(pick);
            ResetCard(top);
            top.Zone = Zone.Hand;
            EnterHand(Active, top);
            ResetCard(pick);
            pick.Zone = Zone.Deck;
            Deck.Insert(0, pick);
            limbo.Exhausted = true;
            Say($"림보: {Josa.QEul(pick.Name)} 덱 맨 위로, {Josa.QEul(top.Name)} 손으로 교환합니다.");
            Ui.Refresh();
        }

        /// <summary>빌런 페이즈가 시작한 뒤 — 45032 림보 반응.</summary>
        public void W82VillainPhaseBegin()
        {
            if (GameEnded) return;
            foreach (PlayerState p in PlayersInPlayerOrder())
            {
                if (p == null || p.Defeated) continue;
                Card limbo = p.Play.FirstOrDefault(c => c.Def != null && c.Def.Code == "45032" && !c.Exhausted && !IsTextBlanked(c));
                if (limbo == null) continue;
                using (As(p))
                {
                    var prompt = new ChoicePrompt
                    {
                        Title = "림보",
                        Message = "빌런 단계가 시작했습니다. 림보를 소진해 손의 카드 1장과 덱 맨 위를 교환할까요?",
                        PreviewCode = "45032",
                        CancelLabel = "넘어간다"
                    };
                    prompt.Add("교환한다");
                    if (Choose(prompt) != 0) continue;
                    W82LimboSwap(limbo);
                }
            }
        }

        /// <summary>45049 스텝퍼드 쿠쿠스가 취소한 카드(공개 해결에서 버리고 다시 공개).</summary>
        public Card W82CuckoosSuppressed;

        /// <summary>45049 스텝퍼드 쿠쿠스 — 배반 공개를 취소하고 버린 뒤 그 플레이어가 다시 공개.</summary>
        public bool W82OfferCuckoosCancel(Card revealed)
        {
            if (revealed == null || revealed.Def == null || GameEnded) return false;
            if (revealed.Def.Kind != CardType.Treachery) return false;
            foreach (PlayerState p in PlayersInPlayerOrder().Where(q => q != null && !q.Defeated &&
                q.Play.Any(c => c.Def != null && c.Def.Code == "45049" && !c.Exhausted && c.Counters > 0 && !IsTextBlanked(c))).ToList())
            {
                Card sup = p.Play.First(c => c.Def != null && c.Def.Code == "45049" && !c.Exhausted && c.Counters > 0 && !IsTextBlanked(c));
                using (As(p))
                {
                    var prompt = new ChoicePrompt
                    {
                        Title = "스텝퍼드 쿠쿠스",
                        Message = $"'{revealed.Name}'의 효과를 취소하고 버릴까요? (사이 카운터 {sup.Counters})",
                        PreviewCode = "45049",
                        Mode = ChoiceMode.Interrupt,
                        CancelLabel = "넘어간다"
                    };
                    prompt.Add("취소하고 버린다");
                    if (Choose(prompt) != 0) continue;
                    sup.Exhausted = true;
                    sup.Counters -= 1;
                    W82CuckoosSuppressed = revealed;
                    Say($"스텝퍼드 쿠쿠스: '{revealed.Name}'의 효과를 취소하고 버립니다. (사이 카운터 {sup.Counters})");
                    if (sup.Counters <= 0)
                    {
                        p.Play.Remove(sup);
                        DiscardPlayerCard(sup);
                        Say("스텝퍼드 쿠쿠스: 사이 카운터를 모두 써서 이 카드를 버립니다.");
                    }
                    Ui.Refresh();
                    return true;
                }
            }
            return false;
        }

        // ══════════════════════════════════════════════ 자원 — 블러드젬(45050)

        /// <summary>45050 블러드젬 — 소진 + 피해 2 → [wild] 1.</summary>
        public void W82AddResourceOptions(List<ResourceOption> opts, Card playing)
        {
            if (opts == null || GameEnded) return;
            Card gem = Play.FirstOrDefault(c => c.Def != null && c.Def.Code == "45050" && !c.Exhausted && !IsTextBlanked(c));
            // 피해 2 비용은 강인함이 막아도 지불한 것으로 인정한다(2026-12-15 결정).
            // 결정(2026-12-25): 남은 체력 2 이하·강인함이 없어도 자기 격파를 감수하고
            // 사용할 수 있다(부활 카드가 발동할 수 있음). 제시를 막지 않는다.
            if (gem == null || Identity == null) return;
            opts.Add(new ResourceOption
            {
                Id = "w82gem:" + gem.Uid,
                Label = "블러드젬 ([wild] 1 · 피해 2)",
                Type = "wild",
                Value = 1,
                Card = gem,
                Source = "w82gem"
            });
        }

        public void W82ResourceUsed(Card c, string source)
        {
            if (c == null) return;
            if (source == "w82gem")
            {
                c.Exhausted = true;
                Say("블러드젬: 소진하고 피해 2점을 받아 [wild] 자원 1개를 생성합니다.");
                if (Identity != null) DealDamage(Identity, 2, false, "블러드젬");
                Ui.Refresh();
            }
        }

        // ══════════════════════════════════════════════ 발동형 카드의 조건 안내

        /// <summary>45015 사이드킥을 붙일 수 있는 동료 — 아이덴티티 전용 동료.</summary>
        public bool W82CanAttachSidekick(Card ally)
        {
            return ally != null && ally.Def != null && ally.Def.Kind == CardType.Ally &&
                   DeckRules.IsIdentitySpecific(ally.Def) &&
                   !ally.Attachments.Any(a => a.Def != null && a.Def.Code == "45015");
        }

        /// <summary>45014 첨단 슈트를 붙일 수 있는 동료 — [[엑스포스]] 또는 [[엑스맨]].</summary>
        public bool W82CanAttachAdvancedSuit(Card ally)
        {
            if (ally == null || ally.Def == null || ally.Def.Kind != CardType.Ally) return false;
            if (ally.Attachments.Any(a => a.Def != null && a.Def.Code == "45014")) return false;
            return HasTrait(ally, "X-Force") || HasTrait(ally, "X-Men");
        }
    }
}
