using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine.Cards;

namespace MarvelChampionsPC.Engine
{
    /// <summary>
    /// v4.16.11 (Wave 8-4) — 주빌리 · 나이트크롤러 · 매그니토 영웅 팩 3종과
    /// 모듈러 3종(아케이드 · 크레이지 갱 · 헬파이어)의 공용 상태·수치·반응 훅.
    ///
    ///  · <b>주빌리</b>는 '이 카드의 비용을 지불하는 데 쓴 서로 다른 자원 종류 수'를 본다
    ///    (PaymentResult.Used 의 종류를 센다 — 만능([wild])은 그 자체로 한 종류다).
    ///  · <b>나이트크롤러</b>의 중심은 밤프!(48006) 3장이다. 적에게 장착해 두고, 그 적이 공격할 때
    ///    버려 소진 없이 방어자로 서며, 손·버린 더미·덱에서 다시 회수한다.
    ///  · <b>매그니토</b>는 [[자성]] 카드를 덱 위에서 찾아 손에 넣는 '자기 끌어당기기'(49001a)와
    ///    그 뒤에 켜지는 투구·갑옷·망토·방울의 반응을 중심으로 한다.
    ///
    /// 카드별 효과 본체는 Wave84Cards.cs, 등록은 Cards/Handlers/Wave84Handlers.cs.
    /// </summary>
    public sealed partial class Game
    {
        // ══════════════════════════════════════════════ 아이덴티티 판정

        public bool W84IsJubilee(PlayerState p)
        {
            return p != null && p.HeroDef != null && p.HeroDef.Code == "47001a";
        }

        public bool W84IsNightcrawler(PlayerState p)
        {
            return p != null && p.HeroDef != null && p.HeroDef.Code == "48001a";
        }

        public bool W84IsMagneto(PlayerState p)
        {
            return p != null && p.HeroDef != null && p.HeroDef.Code == "49001a";
        }

        public PlayerState W84JubileePlayer()
        {
            return Players.FirstOrDefault(p => p != null && !p.Defeated && W84IsJubilee(p));
        }

        public PlayerState W84NightcrawlerPlayer()
        {
            return Players.FirstOrDefault(p => p != null && !p.Defeated && W84IsNightcrawler(p));
        }

        public PlayerState W84MagnetoPlayer()
        {
            return Players.FirstOrDefault(p => p != null && !p.Defeated && W84IsMagneto(p));
        }

        // ══════════════════════════════════════════════ 지불한 자원 종류 수(주빌리)

        /// <summary>이 결제에 쓴 서로 다른 자원 종류 목록 — energy·mental·physical·wild.</summary>
        public static List<string> W84PaidTypes(PaymentResult pay)
        {
            var list = new List<string>();
            if (pay == null || pay.Used == null) return list;
            foreach (ResourceOption o in pay.Used)
            {
                if (o == null) continue;
                string t = o.Type == "metal" ? "mental" : o.Type;
                if (string.IsNullOrEmpty(t)) continue;
                if (!list.Contains(t)) list.Add(t);
            }
            return list;
        }

        /// <summary>47014 매복 — 직전 히어로 저지가 음모의 마지막 위협을 제거했는가(RemoveThreat가 기록).</summary>
        public bool W84HeroThwartClearedPending;

        public static int W84DistinctTypes(PaymentResult pay)
        {
            return W84PaidTypes(pay).Count;
        }

        /// <summary>그 종류(또는 만능)로 비용을 냈는가.</summary>
        public static bool W84PaidWith(PaymentResult pay, string type)
        {
            if (pay == null || pay.Used == null || string.IsNullOrEmpty(type)) return false;
            foreach (ResourceOption o in pay.Used)
            {
                if (o == null) continue;
                if (o.Type == type || o.Type == "wild") return true;
            }
            return false;
        }

        // ══════════════════════════════════════════════ 밤프! (48006)

        public static bool W84IsBamf(Card c)
        {
            return c != null && c.Def != null && c.Def.Code == "48006";
        }

        /// <summary>그 적에게 장착된 밤프!(없으면 null).</summary>
        public Card W84BamfOn(Card enemy)
        {
            if (enemy == null || enemy.Attachments == null) return null;
            return enemy.Attachments.FirstOrDefault(a => W84IsBamf(a));   // 나이트크롤러 검수 — 본문 무효여도 장착된 복사본이다(최대 1장·피해 대상)
        }

        /// <summary>밤프!가 장착된 적들.</summary>
        public List<Card> W84BamfEnemies()
        {
            var list = new List<Card>();
            foreach (Card e in Enemies)
                if (W84BamfOn(e) != null) list.Add(e);
            return list;
        }

        /// <summary>밤프!가 장착된 적에게 피해를 준다(48002·48007).</summary>
        public void W84DamageBamfEnemies(int amount, string source)
        {
            if (amount <= 0 || GameEnded) return;
            foreach (Card e in W84BamfEnemies())
            {
                if (GameEnded) return;
                if (!Enemies.Contains(e)) continue;
                Say($"{source}: 밤프!가 장착된 {e.Name}에게 피해 {amount}점");
                DealDamage(e, amount, false, source, true);
            }
        }

        /// <summary>덱·버린 더미에서 밤프! 1장을 찾아 그 적에게 장착한다(48002).</summary>
        public Card W84AttachBamfFromDeck(Card enemy, string source)
        {
            if (enemy == null || GameEnded || !Enemies.Contains(enemy)) return null;
            if (enemy.Def != null && enemy.Def.Code == "48027" && !IsTextBlanked(enemy))
            {
                Say($"{source}: 아자젤에게는 업그레이드를 장착할 수 없습니다.");
                return null;
            }
            if (W84BamfOn(enemy) != null)
            {
                Say($"{source}: {enemy.Name}에게는 이미 밤프!가 장착되어 있습니다.");
                return null;
            }
            Card bamf = Deck.FirstOrDefault(W84IsBamf) ?? Discard.FirstOrDefault(W84IsBamf);
            if (bamf == null)
            {
                Say($"{source}: 덱과 버린 더미에 밤프!가 없습니다.");
                return null;
            }
            Deck.Remove(bamf);
            Discard.Remove(bamf);
            Shuffle(Deck);   // 나이트크롤러 검수 — 덱을 찾았으면 섞는다
            ResetCard(bamf);
            bamf.Owner = Active;   // 덱·버린 더미의 주인
            bamf.Zone = Zone.Play;
            bamf.Host = enemy;
            enemy.Attachments.Add(bamf);
            Say($"{source}: 덱에서 밤프!를 찾아 {enemy.Name}에게 장착합니다.");
            Ui.Refresh();
            return bamf;
        }

        /// <summary>손에서 밤프! 1장을 버린다(48009·48010). 없으면 null.</summary>
        public Card W84DiscardBamfFromHand(string source)
        {
            Card bamf = HandLikeCards().FirstOrDefault(W84IsBamf);
            if (bamf == null) return null;
            if (Hand.Contains(bamf)) DiscardFromHand(bamf, source);
            else DiscardPlayerCard(bamf);
            Say($"{source}: 손에서 밤프!를 버립니다.");
            return bamf;
        }

        /// <summary>적에게서 밤프! 1장을 버린다(48008). 고른 적을 돌려준다.</summary>
        public Card W84DiscardBamfFromEnemy(string source)
        {
            var cands = W84BamfEnemies();
            if (cands.Count == 0) return null;
            Card enemy = cands.Count == 1 ? cands[0] : PickCharacter("밤프!를 버릴 적", cands);
            if (enemy == null) return null;
            Card bamf = W84BamfOn(enemy);
            if (bamf == null) return null;
            enemy.Attachments.Remove(bamf);
            bamf.Host = null;
            ResetCard(bamf);
            PlayerState owner = bamf.Owner ?? W84NightcrawlerPlayer() ?? Active;
            bamf.Zone = Zone.Discard;
            if (owner != null) owner.Discard.Add(bamf);
            Say($"{source}: {enemy.Name}에게서 밤프!를 버립니다.");
            Ui.Refresh();
            return enemy;
        }

        /// <summary>장착된 밤프!를 손으로 되돌린다(48011 탤리 호!).</summary>
        public void W84ReturnBamfToHand(Card bamf, string source)
        {
            if (bamf == null) return;
            if (bamf.Host != null)
            {
                bamf.Host.Attachments.Remove(bamf);
                bamf.Host = null;
            }
            foreach (PlayerState p in Players) { p.Discard.Remove(bamf); p.Hand.Remove(bamf); p.Play.Remove(bamf); }
            ResetCard(bamf);
            PlayerState owner = bamf.Owner ?? W84NightcrawlerPlayer() ?? Active;
            bamf.Owner = owner;
            bamf.Zone = Zone.Hand;
            if (owner != null) EnterHand(owner, bamf);
            Say($"{source}: 밤프!를 손으로 되돌립니다.");
            Ui.Refresh();
        }

        /// <summary>
        /// 밤프! 방어 — 공격받을 때 장착된 밤프!를 버려 소진 없이 방어자로 선언한다.
        /// 방어 선택 창에서 부른다. 성공하면 방어한 것으로 처리한다(호출부가 피해를 계산).
        /// </summary>
        public bool W84CanOfferBamf(Card attacker)
        {
            return W84CanOfferBamfFor(Active, attacker);
        }

        /// <summary>
        /// 나이트크롤러 검수 — 밤프!는 "장착된 적이 공격할 때"라 공격 대상이 다른 플레이어여도
        /// 나이트크롤러가 방어자로 설 수 있다(교차 방어). 소진 상태여도 선언할 수 있다.
        /// </summary>
        public bool W84CanOfferBamfFor(PlayerState defender, Card attacker)
        {
            if (GameEnded || attacker == null || defender == null) return false;
            if (!W84IsNightcrawler(defender) || defender.Form != Form.Hero || defender.Identity == null) return false;
            if (IsTextBlanked(defender.Identity)) return false;
            Card bamf = W84BamfOn(attacker);
            if (bamf == null || IsTextBlanked(bamf)) return false;
            return true;
        }

        public bool W84UseBamfDefense(Card attacker)
        {
            Card bamf = W84BamfOn(attacker);
            if (bamf == null) return false;
            attacker.Attachments.Remove(bamf);
            bamf.Host = null;
            ResetCard(bamf);
            bamf.Zone = Zone.Discard;
            PlayerState owner = bamf.Owner ?? W84NightcrawlerPlayer() ?? Active;
            bamf.Owner = owner;
            if (owner != null) owner.Discard.Add(bamf);
            // 큰 변경 — 간접 전환 시 밤프!를 공격자에게 다시 장착(탤리 호!로 이미
            // 손으로 돌아갔으면 반격 피해가 해결된 것이라 복원하지 않는다).
            Card bamfCard = bamf;
            PlayerState bamfOwner = owner;
            RecordDefenseRestore("밤프!", () =>
            {
                if (bamfOwner != null && bamfOwner.Discard.Remove(bamfCard) &&
                    attacker != null && Enemies.Contains(attacker))
                {
                    bamfCard.Host = attacker;
                    bamfCard.Zone = Zone.Play;
                    attacker.Attachments.Add(bamfCard);
                }
            });
            Say($"밤프!: {attacker.Name}의 공격에 나이트크롤러를 소진하지 않고 방어자로 선언합니다.");
            // 48011 탤리 호! — 밤프!가 방어자를 만든 뒤 손으로 되돌리고 공격한 적에게 피해 3.
            // 나이트크롤러 검수 — 교차 방어면 탤리 호!는 나이트크롤러 플레이어의 손패·자원으로 낸다.
            if (owner != null && owner != Active) { using (As(owner)) W84OfferTallyHo(bamf, attacker); }
            else W84OfferTallyHo(bamf, attacker);
            Ui.Refresh();
            return true;
        }

        /// <summary>48011 탤리 호! — 반응: 그 밤프!를 손으로 되돌리고 공격한 적에게 피해 3.</summary>
        public void W84OfferTallyHo(Card bamf, Card attacker)
        {
            if (GameEnded || bamf == null || attacker == null) return;
            if (Form != Form.Hero) return;
            var cands = HandLikeCards().Where(c => c.Def != null && c.Def.Code == "48011" &&
                                                   CanAfford(ComputeCost(c.Def), c)).ToList();   // 구간47 E4 — 자기 아이콘 제외
            if (cands.Count == 0) return;
            var p = new ChoicePrompt
            {
                Title = "탤리 호!",
                Message = $"밤프!가 방어자를 만들었습니다. 탤리 호!를 써서 밤프!를 손으로 되돌리고 {attacker.Name}에게 피해 3점을 줄까요?",
                PreviewCode = "48011",
                Mode = ChoiceMode.Interrupt,
                CancelLabel = "넘어간다"
            };
            p.Add("사용한다", cands[0], "방어 난입");
            if (Choose(p) != 0) return;
            Card ev = cands[0];
            int cost = ComputeCost(ev.Def);
            if (cost > 0)
            {
                if (!MtsPayAndDiscard(ev, "탤리 호!", cost)) return;
            }
            else if (Hand.Contains(ev)) DiscardFromHand(ev, "탤리 호!");
            W84ReturnBamfToHand(bamf, "탤리 호!");
            Say($"탤리 호!: {attacker.Name}에게 피해 3점");
            Ui.Animate(AnimKind.HeroStrike, attacker.Uid, "3");
            Ui.Pause(200);
            DealDamage(attacker, 3, false, "탤리 호!", true);
            Ui.Refresh();
        }

        // ══════════════════════════════════════════════ 주빌리 수치 훅

        /// <summary>47004 코트(저지 +1) · 47005 선글라스(공격 +1).</summary>
        public int W84HeroThwBonus(PlayerState p)
        {
            if (p == null || !W84IsJubilee(p) || p.Form != Form.Hero) return 0;
            return p.Play.Any(c => c.Def != null && c.Def.Code == "47004" && !IsTextBlanked(c)) ? 1 : 0;
        }

        public int W84HeroAtkBonus(PlayerState p)
        {
            if (p == null || p.Form != Form.Hero) return 0;
            int n = 0;
            if (W84IsJubilee(p) && p.Play.Any(c => c.Def != null && c.Def.Code == "47005" && !IsTextBlanked(c))) n += 1;   // 선글라스
            if (W84IsNightcrawler(p) && p.Play.Any(c => c.Def != null && c.Def.Code == "48004" && !IsTextBlanked(c))) n += 1;   // 커틀러스
            return n;
        }

        /// <summary>48004 커틀러스 — 공격 +1 · 방어 +1 · 보복 1.</summary>
        public int W84HeroDefBonus(PlayerState p)
        {
            if (p == null || !W84IsNightcrawler(p) || p.Form != Form.Hero) return 0;
            return p.Play.Any(c => c.Def != null && c.Def.Code == "48004" && !IsTextBlanked(c)) ? 1 : 0;
        }

        public int W84RetaliateBonus(Card c)
        {
            if (c == null || c.Def == null) return 0;
            PlayerState p = PlayerOf(c);
            if (p == null || c != p.Identity) return 0;
            int n = 0;
            if (p.HeroDef != null && p.HeroDef.Code == "48001a" && p.Form == Form.Hero &&
                p.Play.Any(x => x.Def != null && x.Def.Code == "48004" && !IsTextBlanked(x))) n += 1;   // 커틀러스
            if (p.HeroDef != null && p.HeroDef.Code == "49001a" && p.Form == Form.Hero &&
                p.Play.Any(x => x.Def != null && x.Def.Code == "49006" && !IsTextBlanked(x))) n += 1;   // 자기 방울
            return n;
        }

        /// <summary>47016 제너레이션 X — [[엑스맨]] 캐릭터의 이 음모 기본 저지 +1.</summary>
        public int W84ThwartBonus(Card scheme)
        {
            return W84ThwartBonus(scheme, Identity);
        }

        public int W84ThwartBonus(Card scheme, Card character)
        {
            if (scheme == null || scheme.Def == null || scheme.Def.Code != "47016" || IsTextBlanked(scheme)) return 0;
            if (character == null) return 0;
            return HasTrait(character, "X-Men") ? 1 : 0;
        }

        // ══════════════════════════════════════════════ 매그니토 — 자성 카드 술어

        public static bool W84IsMagnetic(Card c)
        {
            if (c == null || c.Def == null) return false;
            return TraitsContain(c.Def.Traits ?? "", "Magnetic") || c.GrantedTraits.Contains("Magnetic");   // 잔존 근사 30
        }

        public bool W84MagnetoInHero()
        {
            PlayerState p = W84MagnetoPlayer();
            return p != null && p.Form == Form.Hero && p.Identity != null && !IsTextBlanked(p.Identity);
        }

        /// <summary>49003 투구 — 침착.</summary>
        public bool W84IsSteady(Card c)
        {
            if (c == null) return false;
            PlayerState p = PlayerOf(c);
            // "Magneto gains steady" — 히어로 이름이라 히어로 형태에서만 적용된다.
            if (p == null || c != p.Identity || !W84IsMagneto(p) || p.Form != Form.Hero) return false;
            return p.Play.Any(x => x.Def != null && x.Def.Code == "49003" && !IsTextBlanked(x));
        }

        /// <summary>49005 망토 — [[비행]] 특성.</summary>
        public bool W84GrantsAerial(PlayerState p)
        {
            if (p == null || !W84IsMagneto(p) || p.Form != Form.Hero) return false;
            return p.Play.Any(c => c.Def != null && c.Def.Code == "49005" && !IsTextBlanked(c));
        }

        /// <summary>49004 갑옷 반응 — 자기 끌어당기기로 버린 아이콘에 따라 이번 라운드 수치 보정.</summary>
        public int W84MagnetoArmorThw;
        public int W84MagnetoArmorAtk;
        public int W84MagnetoArmorDef;

        /// <summary>49006 자기 방울 — 피해를 대신 받는 난입. 받았으면 true(피해 0 처리).</summary>
        public bool W84TryMagneticBubble(Card target, ref int amount, string source)
        {
            if (amount <= 0 || target == null || GameEnded) return false;
            PlayerState p = W84MagnetoPlayer();
            if (p == null || target != p.Identity) return false;
            if (target.Tough) return false;   // 구간47 P2 — 대신 효과는 강인함 먼저(얼음 벽 결정 유지): 강인함 소모, 방울 미적재
            Card bubble = p.Play.FirstOrDefault(c => c.Def != null && c.Def.Code == "49006" && !IsTextBlanked(c));
            if (bubble == null) return false;
            // 원문: 받을 피해 전부를 이 카드에 놓는다(6점을 넘어도 아이덴티티로 새지 않는다).
            int taken = amount;
            bubble.Damage += taken;
            amount = 0;
            Say($"자기 방울: 피해 {taken}점을 대신 받습니다. ({bubble.Damage}/6)");
            Ui.Animate(AnimKind.Shake, target.Uid, taken.ToString());
            if (bubble.Damage >= 6)
            {
                p.Play.Remove(bubble);
                ResetCard(bubble);
                bubble.Zone = Zone.Discard;
                p.Discard.Add(bubble);
                Say("자기 방울: 피해가 6점 이상 쌓여 버립니다.");
            }
            Ui.Refresh();
            return amount <= 0;
        }

        /// <summary>49007 금속에 휘감기다 — 장착된 하수인은 활성화할 수 없다.</summary>
        public bool W84WrappedInMetal(Card minion)
        {
            if (minion == null || minion.Def == null) return false;
            return minion.Attachments.Any(a => a.Def != null && a.Def.Code == "49007" && !IsTextBlanked(a));
        }

        // ══════════════════════════════════════════════ 형태 전환 반응

        /// <summary>
        /// 형태를 바꾼 뒤 — 47001b? 없음 · 48001b 없음 · 49001b 생존자(버린 더미 맨 위 3장을 덱에 섞는다).
        /// 48022 모이라 맥태거트는 히어로로 전환한 플레이어가 [[뮤턴트]]일 때 카드 1장을 뽑는다.
        /// </summary>
        public void W84AfterFormChange(PlayerState p, bool toAlterEgo)
        {
            if (p == null || GameEnded || p.Identity == null) return;
            if (toAlterEgo)
            {
                // 47002 울버린 — 반응(선택): 조종자가 일상 형태로 전환한 뒤 울버린의 피해 3점 치료.
                //   원문 "After you change"라 울버린 조종자 본인이 전환했을 때만, 묻고 해결한다.
                if (!p.Defeated)
                {
                    Card wolv = p.Play.FirstOrDefault(c => c.Def != null && c.Def.Code == "47002" && !c.AsMinion && !IsTextBlanked(c));
                    if (wolv != null)
                    {
                        var ask = new ChoicePrompt
                        {
                            Title = "울버린",
                            Message = "일상 형태로 전환했습니다. 반응으로 울버린의 피해 3점을 치료할까요?",
                            PreviewCode = "47002",
                            CancelLabel = "넘어간다"
                        };
                        ask.Add("반응 사용 — 피해 3 치료", wolv, "반응");
                        if (Choose(ask) == 0)
                        {
                            Heal(wolv, 3);
                            Say("울버린: 일상 형태로 전환해 울버린의 피해 3점을 치료합니다.");
                            Ui.Refresh();
                        }
                    }
                }
                if (GameEnded) return;
                // 49001b 생존자 — 이 형태로 바꾼 뒤 버린 더미 맨 위 3장을 덱에 섞는다.
                if (!W84IsMagneto(p) || IsTextBlanked(p.Identity)) return;
                if (p.Discard.Count == 0) return;
                var survivorPrompt = new ChoicePrompt
                {
                    Title = "생존자",
                    Message = "일상 형태로 전환했습니다. 버린 더미 맨 위 3장을 덱에 섞어 넣을까요?",
                    PreviewCode = "49001b",
                    CancelLabel = "넘어간다"
                };
                survivorPrompt.Add("섞어 넣는다", p.Identity, "반응");
                if (Choose(survivorPrompt) != 0) return;
                using (As(p))
                {
                    int n = 0;
                    var top = new List<Card>();
                    for (int i = Discard.Count - 1; i >= 0 && n < 3; i--, n++) top.Add(Discard[i]);
                    foreach (Card c in top)
                    {
                        Discard.Remove(c);
                        ResetCard(c);
                        c.Zone = Zone.Deck;
                        Deck.Add(c);
                    }
                    if (n > 0) Shuffle(Deck);
                    Say($"생존자: 버린 더미 맨 위 {n}장을 덱에 섞어 넣습니다.");
                    Ui.Refresh();
                }
                return;
            }
            // 히어로 전환 — 48022 모이라 맥태거트.
            // 나이트크롤러 검수 — 판정은 전환한 플레이어(p)의 일상 면 [[뮤턴트]] 특성이고,
            // 모이라 조종자가 선택 반응으로 소진하면 전환한 히어로의 조종자(p)가 뽑는다.
            // (전에는 모이라 조종자 본인의 특성을 보고 선택 없이 자동 발동했다.)
            if (!((p.AlterDef != null && TraitsContain(p.AlterDef.Traits ?? "", "Mutant")) ||
                  (p.Identity != null && p.Identity.GrantedTraits.Contains("Mutant")))) return;
            foreach (PlayerState q in PlayersInPlayerOrder())
            {
                if (q == null || q.Defeated) continue;
                Card moira = q.Play.FirstOrDefault(c => c.Def != null && c.Def.Code == "48022" && !c.Exhausted && !IsTextBlanked(c));
                if (moira == null) continue;
                using (As(q))
                {
                    var prompt = new ChoicePrompt
                    {
                        Title = "모이라 맥태거트",
                        Message = "[[뮤턴트]] 일상 캐릭터가 히어로로 전환했습니다. 모이라 맥태거트를 소진해 그 플레이어가 카드 1장을 뽑게 할까요?",
                        PreviewCode = "48022",
                        CancelLabel = "넘어간다"
                    };
                    prompt.Add("사용한다 — 카드 1장");
                    if (Choose(prompt) != 0) continue;
                    moira.Exhausted = true;
                    Say("모이라 맥태거트: 카드 1장을 뽑습니다.");
                    DrawFor(p, 1);
                    Ui.Refresh();
                }
            }
        }

        // ══════════════════════════════════════════════ 동료 수치 · 결과 피해 훅

        /// <summary>47011 체임버 — 혼란 상태인 적을 공격한 결과 피해 -1.</summary>
        public int W84AllyConseqReduction(Card ally, Card target)
        {
            if (ally == null || ally.Def == null || ally.Def.Code != "47011" || IsTextBlanked(ally)) return 0;
            if (target == null) return 0;
            return target.Confused ? 1 : 0;
        }

        /// <summary>48021 갬빗 — 공격·저지 X(아래 카드의 부스트 아이콘 수) · 신병 모집 연결 동료 보정.</summary>
        public int W84AllyStatBonus(Card ally, bool attack)
        {
            if (ally == null || ally.Def == null) return 0;
            if (ally.Def.Code == "48021")
            {
                if (IsTextBlanked(ally)) return 0;
                int icons = 0;
                // 나이트크롤러 검수 — 아래에 둔 조우 카드는 종류와 무관하게 부스트 아이콘 수가 X다.
                foreach (Card a in ally.Attachments)
                    if (a != null && a.Def != null) icons += a.Def.Boost;
                return Math.Max(0, icons);
            }
            // 49033 서지(공격 +1) · 49034 아놀(저지 +1) — [[뮤턴트]]·[[엑스맨]] 아이덴티티일 때
            if (IsTextBlanked(ally)) return 0;
            // 구간48 E1 — PlayerOf는 아이덴티티 카드 전용이라 동료를 넘기면 항상 null이었다.
            // "If you have the trait"의 you는 동료의 조종자다(플레이 영역 기준, 없으면 소유자).
            PlayerState owner = ControllerOf(ally);
            if (owner == null || owner.Identity == null) return 0;
            bool mutant = HasTrait(owner.Identity, "Mutant") || HasTrait(owner.Identity, "X-Men");
            if (!mutant) return 0;
            if (attack && ally.Def.Code == "49033") return 1;
            if (!attack && ally.Def.Code == "49034") return 1;
            return 0;
        }

        /// <summary>신병 모집 연결 동료(49033~49036) — 뮤턴트·엑스맨이면 동료 한도에 포함되지 않는다.</summary>
        public bool W84LinkedAllyFree(PlayerState p, Card ally)
        {
            if (p == null || ally == null || ally.Def == null) return false;
            if (ally.Def.Code != "49033" && ally.Def.Code != "49034" && ally.Def.Code != "49035" && ally.Def.Code != "49036") return false;
            if (IsTextBlanked(ally)) return false;
            if (p.Identity == null) return false;
            return HasTrait(p.Identity, "Mutant") || HasTrait(p.Identity, "X-Men");
        }

        /// <summary>소진 카드가 붙은 상태로 동료 한도 판정을 다시 하게 한다(플레이 뒤 안전망용).</summary>
        public void W84RefreshLinkedAllies() { }

        /// <summary>
        /// 47018 싱크 — 당신이 기본 능력을 사용할 때 싱크를 소진해 그 능력 +1.
        /// </summary>
        public int W84OfferSynch(string power)
        {
            // 원문에 히어로 형태 제한이 없다 — 기본 회복(일상)·기본 방어에서도 쓸 수 있다.
            if (GameEnded) return 0;
            Card synch = Play.FirstOrDefault(c => c.Def != null && c.Def.Code == "47018" && !c.AsMinion && !c.Exhausted && !IsTextBlanked(c));
            if (synch == null) return 0;
            var p = new ChoicePrompt
            {
                Title = "싱크",
                Message = $"기본 {Josa.Eul(power)} 합니다. 싱크를 소진해 이번 사용에 +1을 얻을까요?",
                PreviewCode = "47018",
                Mode = ChoiceMode.Interrupt,
                CancelLabel = "넘어간다"
            };
            p.Add("소진하고 +1", synch, "난입");
            if (Choose(p) != 0) return 0;
            synch.Exhausted = true;
            Say($"싱크: 이번 기본 {power} +1");
            return 1;
        }

        /// <summary>48012 허스크가 이번 사용 뒤 준비되어야 하는가.</summary>
        public Card W84HuskReadyPending;

        /// <summary>
        /// 47012 허스크 — 기본 능력을 사용할 때 자원을 최대 3개 소비한다.
        /// [energy] 이번 사용 +1 · [mental] 피해 1 치료 · [physical] 사용 뒤 준비.
        /// 소비한 [energy] 수만큼의 보정을 돌려준다.
        /// </summary>
        public int W84OfferHusk(Card ally)
        {
            if (ally == null || ally.Def == null || ally.Def.Code != "47012" || IsTextBlanked(ally) || GameEnded) return 0;
            var prompt = new ChoicePrompt
            {
                Title = "허스크",
                Message = "자원을 최대 3개 소비합니다. [energy]=이번 사용 +1 · [mental]=피해 1 치료 · [physical]=사용 뒤 준비",
                PreviewCode = "47012",
                Mode = ChoiceMode.Interrupt,
                CancelLabel = "쓰지 않음"
            };
            prompt.Add("[energy] 1 소비 — 이번 사용 +1", "energy");
            prompt.Add("[mental] 1 소비 — 피해 1 치료", "mental");
            prompt.Add("[physical] 1 소비 — 사용 뒤 준비", "physical");
            int bonus = 0;
            int guard = 0;
            var spentKinds = new List<string>();
            while (guard++ < 3 && !GameEnded)
            {
                int pick = Choose(prompt);
                if (pick < 0 || pick >= prompt.Options.Count) break;
                string kind = prompt.Options[pick].Tag as string;
                // 원문은 자원 최대 3개 — 종류별 효과는 각각 1회다(같은 종류 2개로 +2/치료 2 불가).
                if (spentKinds.Contains(kind)) { Say("허스크: 같은 종류의 효과는 이번 사용에 한 번만 적용됩니다."); continue; }
                if (!W84PayOne("허스크", kind)) break;
                spentKinds.Add(kind);
                prompt.Options.RemoveAt(pick);   // 같은 종류는 다시 고를 수 없다
                if (kind == "energy") { bonus += 1; Say("허스크: 이번 사용 +1"); }
                else if (kind == "mental") { Heal(ally, 1); Say("허스크: 피해 1점을 치료합니다."); }
                else { W84HuskReadyPending = ally; Say("허스크: 이번 사용 뒤 준비합니다."); }
            }
            Ui.Refresh();
            return bonus;
        }

        /// <summary>허스크의 [physical] 소비 — 사용 뒤 준비.</summary>
        public void W84AfterHuskUse(Card ally)
        {
            if (ally == null || W84HuskReadyPending == null) return;
            if (!ReferenceEquals(ally, W84HuskReadyPending)) return;
            W84HuskReadyPending = null;
            if (GameEnded) return;
            TryReady(ally, "허스크", Active);
            Say("허스크: 준비시킵니다.");
            Ui.Refresh();
        }

        /// <summary>49015 사이클롭스 — 이번 단계 그 적이 각 공격으로 받는 피해 +1(공격 경로에서만 더한다).</summary>
        public int W84EnemyDamageBonus(Card enemy)
        {
            if (enemy == null) return 0;
            return W84CyclopsTargets.Count(t => ReferenceEquals(t, enemy));
        }

        public readonly List<Card> W84CyclopsTargets = new List<Card>();

        /// <summary>49038 세바스찬 쇼 — 이번 단계 다시 공격받을 수 없는 쇼.</summary>
        public readonly HashSet<Card> W84ShawAttackedThisPhase = new HashSet<Card>();

        public bool W84ShawCannotBeAttacked(Card enemy)
        {
            return enemy != null && enemy.Def != null && enemy.Def.Code == "49038" &&
                   W84ShawAttackedThisPhase.Contains(enemy) && !IsTextBlanked(enemy);
        }

        /// <summary>49022 과거와 대면 — 이번 단계 빌런을 공격할 수 없는 플레이어.</summary>
        public readonly HashSet<PlayerState> W84CannotAttackVillainPlayers = new HashSet<PlayerState>();

        public bool W84CannotAttackVillain(PlayerState p)
        {
            return p != null && W84CannotAttackVillainPlayers.Contains(p);
        }

        // ══════════════════════════════════════════════ 덱·버린 더미 도우미

        /// <summary>버린 더미에서 조건에 맞는 카드 1장을 골라 손에 넣는다.</summary>
        public Card W84TakeFromDiscard(string title, Func<Card, bool> predicate)
        {
            var cands = Discard.Where(c => c != null && c.Def != null && predicate(c)).ToList();
            if (cands.Count == 0) return null;
            Card pick = cands.Count == 1 ? cands[0] : PickCharacter(title, cands);
            if (pick == null) return null;
            Discard.Remove(pick);
            ResetCard(pick);
            pick.Zone = Zone.Hand;
            EnterHand(Active, pick);
            Say($"{title}: 버린 더미에서 {Josa.QEul(pick.Name)} 손에 넣습니다.");
            Ui.Refresh();
            return pick;
        }

        /// <summary>직전 W84DigUntil 로 실제로 버린 카드들(찾은 카드는 포함하지 않는다).</summary>
        public readonly List<Card> W84LastDigDiscarded = new List<Card>();

        /// <summary>덱 위에서 조건에 맞는 카드가 나올 때까지 버리고, 그 카드를 손에 넣는다(자기 끌어당기기).
        /// discarded 는 실제로 버린 장수다 — 찾은 카드는 버린 것이 아니므로 세지 않는다(갑옷·묵은 원한 판정).</summary>
        public Card W84DigUntil(string title, Func<Card, bool> predicate, out int discarded)
        {
            discarded = 0;
            W84LastDigDiscarded.Clear();
            Card found = null;
            // 전수 검사 — 조건 카드가 덱+버린 더미에 없으면 가드 60까지 재순환을
            // 반복하던 것을 한 바퀴(덱+버린 더미 장수)로 제한한다.
            int guard = Deck.Count + Discard.Count;
            while (!GameEnded && guard-- > 0)
            {
                if (Deck.Count == 0 && !RefillPlayerDeckIfEmpty()) break;
                if (Deck.Count == 0) break;
                Card top = Deck[0];
                Deck.RemoveAt(0);
                // 봇 검수 — 거울의 미로 강제 난입: 버리려던 조우 카드는 뒷면 조우
                // 카드가 되고, 버린 장수에도 세지 않는다.
                if (!predicate(top) && SmMazeOfMirrorsInterrupt(top)) continue;
                if (predicate(top))
                {
                    found = top;
                    break;
                }
                discarded++;
                W84LastDigDiscarded.Add(top);
                ResetCard(top);
                top.Zone = Zone.Discard;
                Discard.Add(top);
            }
            if (found != null)
            {
                ResetCard(found);
                found.Zone = Zone.Hand;
                EnterHand(Active, found);
                Say($"{title}: 덱 맨 위 {discarded}장을 버리고 {Josa.QEul(found.Name)} 손에 넣습니다.");
            }
            else Say($"{title}: 덱 맨 위 {discarded}장을 버렸지만 조건에 맞는 카드가 없습니다.");
            Ui.Refresh();
            return found;
        }

        // ══════════════════════════════════════════════ 플레이 제한 도우미

        /// <summary>48005 붙잡는 꼬리 — 제한 업그레이드를 1장 더 조종할 수 있다.</summary>
        public bool W84ExtraRestricted
        {
            get
            {
                return Play.Any(c => c != null && c.Def != null && c.Def.Code == "48005" && !IsTextBlanked(c));   // 나이트크롤러 검수 — 꼬리 조종자만
            }
        }

        /// <summary>47020 X-유전자 · 48005 꼬리 · 49003 투구 — 소진해서 만능 자원.</summary>
        public void W84AddResourceOptions(List<ResourceOption> opts, Card playing)
        {
            if (opts == null || GameEnded) return;
            // 47001a 주빌리 — 소진 → [wild] (히어로 형태)
            if (Form == Form.Hero && W84IsJubilee(Active) && Identity != null &&
                !Identity.Exhausted && !IsTextBlanked(Identity))
            {
                opts.Add(new ResourceOption
                {
                    Id = "w84jubilee:" + Identity.Uid,
                    Label = "주빌리 ([wild] 1 · 소진)",
                    Type = "wild",
                    Value = 1,
                    Card = Identity,
                    Source = "w84jubilee"
                });
            }
            // 47020 X-유전자 — 아이덴티티 고유 이벤트용
            Card gene = Play.FirstOrDefault(c => c.Def != null && c.Def.Code == "47020" && !c.Exhausted && !IsTextBlanked(c));
            if (gene != null && playing != null && playing.Def != null && playing.Def.Kind == CardType.Event &&
                DeckRules.IdentityOwner(playing.Def.Code) != null)
            {
                opts.Add(new ResourceOption
                {
                    Id = "w84xgene:" + gene.Uid,
                    Label = "X-유전자 ([wild] 1 · 소진)",
                    Type = "wild",
                    Value = 1,
                    Card = gene,
                    Source = "w84xgene"
                });
            }
            // 48005 붙잡는 꼬리 — 이벤트용
            Card tail = Play.FirstOrDefault(c => c.Def != null && c.Def.Code == "48005" && !c.Exhausted && !IsTextBlanked(c));
            if (tail != null && playing != null && playing.Def != null && playing.Def.Kind == CardType.Event)
            {
                opts.Add(new ResourceOption
                {
                    Id = "w84tail:" + tail.Uid,
                    Label = "붙잡는 꼬리 ([wild] 1 · 소진)",
                    Type = "wild",
                    Value = 1,
                    Card = tail,
                    Source = "w84tail"
                });
            }
            // 49003 매그니토의 투구 — [[자성]] 카드용
            Card helmet = Play.FirstOrDefault(c => c.Def != null && c.Def.Code == "49003" && !c.Exhausted && !IsTextBlanked(c));
            if (helmet != null && playing != null && playing.Def != null && HasTrait(playing, "Magnetic"))
            {
                opts.Add(new ResourceOption
                {
                    Id = "w84helmet:" + helmet.Uid,
                    Label = "매그니토의 투구 ([wild] 1 · 소진)",
                    Type = "wild",
                    Value = 1,
                    Card = helmet,
                    Source = "w84helmet"
                });
            }
        }

        public void W84ResourceUsed(Card c, string source)
        {
            if (c == null || source == null) return;
            switch (source)
            {
                case "w84jubilee":
                    c.Exhausted = true;
                    Say("주빌리: 소진해 [wild] 자원 1개를 생성합니다.");
                    Ui.Refresh();
                    break;
                case "w84xgene":
                case "w84tail":
                case "w84helmet":
                    c.Exhausted = true;
                    Say($"{c.Name}: 소진해 [wild] 자원 1개를 생성합니다.");
                    Ui.Refresh();
                    break;
            }
        }

        // ══════════════════════════════════════════════ 나이트크롤러 검수 헬퍼

        /// <summary>48003 커트의 예배당 — 커트 바그너 회복 +1(본문 무효면 없음).</summary>
        public int W84ChapelRecBonus(PlayerState p)
        {
            if (p == null || !W84IsNightcrawler(p)) return 0;
            return p.Play.Any(c => c.Def != null && c.Def.Code == "48003" && !IsTextBlanked(c)) ? 1 : 0;
        }

        /// <summary>48012 로그가 이번 라운드 얻은 특성 — RefreshGrantedTraits가 지우지 않게 따로 보관한다.</summary>
        public readonly Dictionary<Card, List<string>> W84RogueTraits = new Dictionary<Card, List<string>>();

        public void W84ReapplyRogueTraits()
        {
            foreach (var kv in W84RogueTraits)
            {
                if (kv.Key == null || IsTextBlanked(kv.Key)) continue;
                if (!AllPlay.Contains(kv.Key)) continue;
                foreach (string t in kv.Value)
                    if (!kv.Key.GrantedTraits.Contains(t)) kv.Key.GrantedTraits.Add(t);
            }
        }

        /// <summary>48018 되받아치기 — 방어 난입으로 쓴 뒤, 실제 피해가 0이면 공격한 적에게 피해 3.</summary>
        public Card W84RiposteAttacker;

        public void W84ResolveRiposte(int actualDamage)
        {
            Card attacker = W84RiposteAttacker;
            W84RiposteAttacker = null;
            if (attacker == null || GameEnded || actualDamage > 0) return;
            if (!Enemies.Contains(attacker)) return;
            Say($"되받아치기: 피해를 받지 않아 {attacker.Name}에게 피해 3점");
            DealDamage(attacker, 3, false, "되받아치기", true);
            Ui.Refresh();
        }

        /// <summary>카드를 그 플레이어에게 뒷면 조우 카드로 준다(즉시 공개하지 않는다).</summary>
        public void W84DealFacedown(Card c, PlayerState target, string source)
        {
            if (c == null || target == null) return;
            foreach (PlayerState q in Players) q.FacedownEncounters.Remove(c);
            EncounterDeck.Remove(c);
            EncounterDiscard.Remove(c);
            SetAside.Remove(c);
            Minions.Remove(c);   // 구간47 E7 — 크레이지 갱: 플레이 영역에서도 떠난다
            SideSchemes.Remove(c);
            foreach (PlayerState q in Players) q.Play.Remove(c);
            if (c.Host != null) { c.Host.Attachments.Remove(c); c.Host = null; }
            ResetCard(c);
            c.Zone = Zone.SetAside;
            c.FaceDown = true;
            W97DealFacedownEncounter(target, c);
            Say($"{source}: {target.Label}에게 뒷면 조우 카드 1장을 줍니다. (앞 뒷면 조우 {target.FacedownEncounters.Count}장)");
            Ui.Refresh();
        }

        // ══════════════════════════════════════════════ 라운드 종료 정리

        /// <summary>단계가 끝날 때 — 사이클롭스 표적 · 쇼 재공격 금지 · 과거와 대면 제한은 "이번 단계"까지다.</summary>
        public void W84EndOfPhase()
        {
            W84CyclopsTargets.Clear();
            W84ShawAttackedThisPhase.Clear();
            W84CannotAttackVillainPlayers.Clear();
            ClearDeftFocusDiscounts();   // 정리2 묶음2 C12 — 능숙한 집중(16024·49023)은 "이번 턴"까지, 단계 종료로도 만료
        }

        /// <summary>한 플레이어의 턴이 끝날 때 — 능숙한 집중(16024·49023) 할인 만료.</summary>
        public void W84EndOfTurn(PlayerState p)
        {
            ExpireDeftFocusDiscount(p);   // 정리2 묶음2 C12 — 그 플레이어 할인만 만료
        }

        /// <summary>라운드가 끝날 때 — 매그니토 갑옷 보정과 단계 한정 효과를 지운다.</summary>
        public void W84EndOfRound()
        {
            W84MagnetoArmorThw = 0;
            W84MagnetoArmorAtk = 0;
            W84MagnetoArmorDef = 0;
            W84RogueTraits.Clear();   // 나이트크롤러 검수 — 로그의 복사 특성은 라운드 끝까지
            RefreshGrantedTraits();   // 구간47 P4 — 라운드 종료 즉시 복사 특성을 지운다(다음 새로고침까지 잔존 방지)
            W84RiposteAttacker = null;
            W84EndOfPhase();
        }

        /// <summary>49020 신병 모집 연결 동료 셋업 — 덱에 신병 모집이 있으면 [[뉴]] 동료 4명을 따로 빼 둔다.</summary>
        public void W84HeroSetup(PlayerState player)
        {
            if (player == null) return;
            bool hasRecruits = player.Deck.Any(c => c.Def != null && c.Def.Code == "49020")
                            || player.Hand.Any(c => c.Def != null && c.Def.Code == "49020")
                            || player.Play.Any(c => c.Def != null && c.Def.Code == "49020");
            if (!hasRecruits) return;
            foreach (string code in new[] { "49033", "49034", "49035", "49036" })
            {
                if (SetAside.Any(c => c.Def != null && c.Def.Code == code)) continue;
                if (!CardDatabase.All.TryGetValue(code, out CardDef d)) continue;
                Card c = new Card(d) { Uid = NextUid(), Zone = Zone.SetAside };
                ResetCard(c);
                c.Zone = Zone.SetAside;
                SetAside.Add(c);
            }
            Say("연결: 신병 모집의 [[뉴]] 동료 4명을 따로 빼 둡니다.");
        }

        /// <summary>49037 원자의 아이들 — 조종 캐릭터(아이덴티티·동료)가 [[엑스팩터]]·[[엑스포스]]·[[엑스맨]]
        /// 중 하나라도 가지면 세 특성을 모두 얻는다. RefreshGrantedTraitsCore 가 부른다.</summary>
        public void W84RefreshChildrenTraits()
        {
            string[] trio = { "X-Factor", "X-Force", "X-Men" };
            foreach (PlayerState p in PlayersInPlayerOrder())
            {
                if (p == null || p.Defeated) continue;
                bool hasChildren = p.Play.Any(c => c.Def != null && c.Def.Code == "49037" && !IsTextBlanked(c));
                var chars = new List<Card>();
                if (p.Identity != null) chars.Add(p.Identity);
                chars.AddRange(p.Play.Where(c => c.Def != null && c.Def.Kind == CardType.Ally));
                foreach (Card c in chars)
                {
                    bool qualifies = hasChildren && trio.Any(t =>
                        TraitsContain(c.Def.Traits ?? "", t) ||
                        (t == "X-Men" && c.Attachments.Any(a => a.Def != null && a.Def.Code == "33035" && !IsTextBlanked(a))) ||
                        (t == "X-Force" && c.Attachments.Any(a => a.Def != null && a.Def.Code == "42032" && !IsTextBlanked(a))));
                    foreach (string t in trio)
                    {
                        if (qualifies)
                        {
                            if (!c.GrantedTraits.Contains(t)) c.GrantedTraits.Add(t);
                        }
                        else if (!TraitsContain(c.Def.Traits ?? "", t) &&
                                 !(t == "X-Men" && c.Attachments.Any(a => a.Def != null && a.Def.Code == "33035" && !IsTextBlanked(a))) &&
                                 !(t == "X-Force" && c.Attachments.Any(a => a.Def != null && a.Def.Code == "42032" && !IsTextBlanked(a))))
                        {
                            // 원자의 아이들이 사라졌으면 부여분만 거둔다(인쇄·명예 엑스맨분은 남긴다).
                            if (!hasChildren) c.GrantedTraits.Remove(t);
                        }
                    }
                }
            }
        }
    }
}
