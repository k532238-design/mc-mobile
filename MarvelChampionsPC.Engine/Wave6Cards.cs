using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine.Cards;

namespace MarvelChampionsPC.Engine
{
    /// <summary>
    /// v3.9 (Wave 6-1) — 콜로서스·섀도우캣 카드의 규칙 보조(공격 난입 목록 · 의무 · 부착 · 결제 훅).
    /// 카드별 본문은 `Cards/Handlers/Wave6*Handlers.cs` 가 갖고, 여러 카드가 함께 쓰는 판정만 여기에 모은다.
    /// </summary>
    public sealed partial class Game
    {
        // ══════════════════════════════════════════════════════ 공용 판정

        /// <summary>아이덴티티가 [[뮤턴트]] 또는 [[엑스맨]]인가(콜로서스 동료 비용 감소 · 엑스맨션).</summary>
        public bool W6IdentityIsMutantOrXMen =>
            Identity != null && (HasTrait(Identity, "Mutant") || HasTrait(Identity, "X-Men"));

        /// <summary>플레이 영역의 [[엑스맨]] 캐릭터 전부(전 플레이어 아이덴티티·동료).
        /// 웨이브6 검수 A — 폴라리스·프로페서 X 원문은 "an [[X-MEN]] character"라 다른 플레이어 캐릭터도 대상이다.</summary>
        public List<Card> W6XMenCharacters()
        {
            var list = new List<Card>();
            foreach (PlayerState pl in PlayersInPlayerOrder())
            {
                if (pl.Defeated || pl.Identity == null) continue;
                using (As(pl))
                {
                    if (HasTrait(Identity, "X-Men")) list.Add(Identity);
                    list.AddRange(Play.Where(c => c.Def != null && c.Def.Kind == CardType.Ally && HasTrait(c, "X-Men")));
                }
            }
            return list;
        }

        /// <summary>콜로서스 동료(32048) 비용 -1.</summary>
        public int W6CostReduction(CardDef def)
        {
            if (def != null && (def.Code == "32048" || def.Code == "35021") && W6IdentityIsMutantOrXMen) return 1;
            return 0;
        }

        /// <summary>콜로서스 또는 섀도우캣인가(팀업 카드 판정).</summary>
        public bool W6IsColossusOrShadowcat => IsColossus || IsShadowcat;

        /// <summary>팀업 카드(그림자와 강철 32021·32050)인가.</summary>
        public static bool W6IsTeamUp(string code) => code == "32021" || code == "32050";

        /// <summary>이 카드가 격파될 때 메인 음모 위협을 4 제거하는 게이트키퍼(32044)가 붙어 있는가.</summary>
        public bool W6HasGatekeeper(Card c) =>
            c != null && c.Attachments.Any(a => a.Def != null && a.Def.Code == "32044");

        // ══════════════════════════════════════════════════════ 강인함 도우미

        /// <summary>아군 캐릭터(아이덴티티 + 동료)의 강인함 상태 카드를 모두 버린다 — 날뛰는 저거너트.</summary>
        public int W6StripAllFriendlyTough()
        {
            // 웨이브6 검수 A — "each friendly character"는 전 플레이어 캐릭터다.
            var chars = new List<Card>();
            foreach (PlayerState pl in PlayersInPlayerOrder())
            {
                if (pl.Defeated) continue;
                if (pl.Identity != null) chars.Add(pl.Identity);
                chars.AddRange(pl.Play.Where(c => c.Def != null && c.Def.Kind == CardType.Ally));
            }
            int n = 0;
            foreach (Card c in chars)
            {
                int guard = 0;
                while (c.Tough && guard++ < 10) { StripTough(c); n++; }
            }
            return n;
        }

        /// <summary>히어로에게서 강인함 상태 카드를 1장 버린다(선택). 버렸으면 true.</summary>
        public bool W6DiscardToughFromHero(string reason)
        {
            if (Identity == null || !Identity.Tough) return false;
            StripTough(Identity);
            Say($"{reason}: 강인함 상태 카드를 1장 버립니다." + (Identity.Tough ? $" (남은 {Identity.ToughCards}장)" : ""));
            Ui.Refresh();
            return true;
        }

        // ══════════════════════════════════════════════════════ 덱 탐색

        /// <summary>덱 맨 위에서 조건에 맞는 카드가 나올 때까지 버리고 그 카드를 손에 넣는다(피오트르의 작업실).
        /// 웨이브6 검수 A — 원문에 덱 섞기가 없어 마지막 Shuffle 을 뺐다. 덱 소진 재섞기·조우 카드는
        /// 공용 경로(TopDiscardCandidate)를 타고, 찾을 카드가 덱+버린 더미에 없으면 덱만 버리고 멈춘다.</summary>
        public Card W6DiscardUntilToHand(Func<Card, bool> match, string reason)
        {
            var gone = new List<Card>();
            Card found = null;
            bool exists = Deck.Any(match) || Discard.Any(match);
            int guard = 0;
            while (found == null && guard++ < 120 && !GameEnded)
            {
                if (Deck.Count == 0 && !exists) break;
                Card top = TopDiscardCandidate();
                if (top == null) break;
                if (match(top)) { found = top; break; }
                gone.Add(top);
            }
            if (gone.Count > 0)
                Say($"{reason}: 덱 맨 위에서 {gone.Count}장을 버립니다 — {string.Join(", ", gone.Select(c => c.Name))}");
            if (found != null)
            {
                Discard.Remove(found);
                ResetCard(found);
                found.Zone = Zone.Hand;
                EnterHand(Active, found);
                Say($"{reason}: {Josa.QEul(found.Name)} 손에 넣습니다.");
            }
            else Say($"{reason}: 해당 카드를 찾지 못했습니다.");
            Ui.Refresh();
            return found;
        }

        // ══════════════════════════════════════════════════════ 공격 난입 (32011·32014·32017·32021·32040)

        /// <summary>
        /// 적이 공격할 때 쓸 수 있는 웨이브 6 난입 카드를 한 목록으로 돌려준다.
        ///  · 나이트크롤러(32011) — [energy]를 내고 손으로 되돌려 피해 전부 방지(대상이 [[엑스맨]])
        ///  · 강력한 펀치(32014) — 공격한 적에게 피해 4
        ///  · 뮤턴트 수호자들(32017) — 손의 [[엑스맨]] 동료를 방어자로
        ///  · 그림자와 강철(32021·32050) — 피해 전부 방지 + 적에게 피해 4
        ///  · 퀵 시프트(32040) — 고체 상태면 위상 상태로 / 위상 상태면 카드 2장
        /// </summary>
        public List<ReactionOffer> W6AttackInterruptOffers(int[] box, Card attacker)
        {
            var list = new List<ReactionOffer>();
            // 웨이브6 검수 A — 공격이 아닌 피해(HitIdentity 경로, attacker=null)에는
            // "적이 공격할 때" 난입(나이트크롤러·뮤턴트 수호자들·퀵 시프트)을 제시하지 않는다.
            if (box == null || attacker == null) return list;

            // 나이트크롤러 (32011) — 필드의 동료.
            list.Add(W6NightcrawlerOffer(box));

            // 강력한 펀치 (32014) — 공격한 적에게 피해 4.
            list.Add(new ReactionOffer
            {
                Name = "강력한 펀치",
                Label = "공격한 적에게 피해 4",
                Detail = "강력한 펀치 (손패)",
                Code = "32014",
                Title = "강력한 펀치",
                MessageOf = () => (attacker != null ? $"{Josa.Iga(attacker.Name)} 공격합니다. 강력한 펀치로 그 적에게 피해 4점을 줄까요?" : "강력한 펀치를 사용할까요?"),
                Available = () =>
                {
                    if (GameEnded || Form != Form.Hero || attacker == null) return false;
                    // 구간53 같은 패턴 — (attack/defense)라 기절 중에도 제시한다.
                    // 비용을 낸 뒤 기절 때문에 능력 전체가 취소되고 기절만 제거된다
                    // (팔 방어 54004·강력한 펀치 48017과 같은 처리).
                    if (!Enemies.Contains(attacker)) return false;
                    Card pp = HandLikeCards().FirstOrDefault(c => c.Def.Code == "32014");
                    return pp != null && CanAfford(ComputeCost(pp.Def));
                },
                Use = () =>
                {
                    Card pp = HandLikeCards().FirstOrDefault(c => c.Def.Code == "32014");
                    if (pp == null) return false;
                    int cost = ComputeCost(pp.Def);
                    if (!PayThenDiscard(pp, "강력한 펀치", cost)) return false;
                    if (Identity != null && Identity.Stunned)
                    {
                        Identity.Status &= ~Status.Stunned;
                        AttackEnergyBonusPending = 0;
                        EventDamageBonus = 0;
                        Say("강력한 펀치: 기절 상태라 능력이 취소되고 기절만 제거됩니다.");
                        return true;
                    }
                    if (attacker != null && Enemies.Contains(attacker))
                    {
                        // 구간53 — 공격 에너지 +1은 DealDamage가 첫 피해에 붙인다.
                        int dmg = 4 + Math.Max(0, EventDamageBonus); EventDamageBonus = 0;
                        Say($"강력한 펀치: {attacker.Name}에게 피해 {dmg + AttackEnergyBonusPending}점");
                        Ui.Animate(AnimKind.HeroStrike, attacker.Uid, dmg.ToString());
                        // 구간30 E4 — (attack) 라벨이라 보복이 발동하고, 섀도우캣이면
                        // 공격한 것으로 쳐 질량 형태 전환 반응이 열린다(FAQ Powerful Punch).
                        StrikeAndRetaliate(Identity, attacker, dmg, "강력한 펀치", true);
                        if (!GameEnded) W6AfterAttackResolved();
                    }
                    return true;
                }
            });

            // 뮤턴트 수호자들 (32017) — 손의 [[엑스맨]] 동료를 방어자로 세운다.
            list.Add(new ReactionOffer
            {
                Name = "뮤턴트 수호자들",
                Label = "[[엑스맨]] 동료를 방어자로",
                Detail = "뮤턴트 수호자들 (손패)",
                Code = "32017",
                Title = "뮤턴트 수호자들",
                MessageOf = () => $"피해 {box[0]}점을 받으려 합니다. 손의 [[엑스맨]] 동료를 방어자로 세울까요?",
                Available = () =>
                {
                    if (GameEnded || Form != Form.Hero) return false;
                    if (Identity == null || !HasTrait(Identity, "X-Men")) return false;
                    Card mp = HandLikeCards().FirstOrDefault(c => c.Def.Code == "32017");
                    if (mp == null || !CanAfford(ComputeCost(mp.Def))) return false;
                    return Hand.Any(c => c.Def.Kind == CardType.Ally && HasTrait(c, "X-Men") && !DuplicateUniqueInPlay(c));
                },
                Use = () =>
                {
                    Card mp = HandLikeCards().FirstOrDefault(c => c.Def.Code == "32017");
                    if (mp == null) return false;
                    var allies = Hand.Where(c => c.Def.Kind == CardType.Ally && HasTrait(c, "X-Men") && !DuplicateUniqueInPlay(c)).ToList();
                    if (allies.Count == 0) return false;
                    Card ally = allies.Count == 1 ? allies[0] : PickCharacter("뮤턴트 수호자들 — 방어자", allies);
                    if (ally == null) return false;
                    int cost = ComputeCost(mp.Def);
                    // 봇 검수 — 방어자로 고른 동료가 비용 자원으로 버려지면 버린 더미와
                    // 플레이 영역에 동시에 남는다. 결제 동안 손에서 빼 둔다.
                    Hand.Remove(ally);
                    if (!PayThenDiscard(mp, "뮤턴트 수호자들", cost))
                    {
                        if (!Hand.Contains(ally)) EnterHand(Active, ally, false);   // 잔존 근사 17 — 결제 실패 반환은 진입이 아니다
                        return false;
                    }
                    int dmg = box[0];
                    RemoveCardFromAllZones(ally);
                    ResetCard(ally);
                    ally.Zone = Zone.Play;
                    ally.MaxHp = ally.Def.Hp;
                    ally.Exhausted = true;
                    Play.Add(ally);
                    Say($"뮤턴트 수호자들: {Josa.Iga(ally.Name)} 방어자로 나섭니다. (공격 피해 {dmg})");
                    box[0] = 0;
                    // 웨이브6 검수 A — 플레이 영역에 들어온 동료의 등장 능력(폴라리스·프로페서 X 등)과
                    // 동료 한도를 처리한다. "손에서 플레이"가 아니라 놓기라 매직(32042)은 발동하지 않는다.
                    EnforceAllyLimitAfterPlay(ally);
                    if (Play.Contains(ally)) OnAllyEnter(ally);
                    Ui.Refresh();
                    if (dmg > 0 && Play.Contains(ally))
                    {
                        LastDefender = ally;
                        int hpLeft = ally.MaxHp - ally.Damage;
                        DealDamage(ally, dmg, false, "방어");
                        // 압살 공격이면 초과 피해가 히어로에게 간다(공격 압살 여부는 EnemyAttackHasOverkill).
                        if (attacker != null && EnemyAttackHasOverkill(attacker) && !Play.Contains(ally) && dmg > hpLeft)
                        {
                            Say($"압살! 초과 피해 {dmg - hpLeft}점이 {HeroName}에게");
                            DealDamage(Identity, dmg - hpLeft, false, "압살");
                        }
                        else if (Play.Contains(ally) && RetaliateOf(ally) > 0 && attacker != null && Enemies.Contains(attacker))
                        {
                            Say($"보복 {RetaliateOf(ally)}: {attacker.Name}에게 피해 {RetaliateOf(ally)}점");
                            DealDamage(attacker, RetaliateOf(ally), false, "보복", sourceCard: ally);
                        }
                    }
                    return true;
                }
            });

            // 그림자와 강철 (32021 · 32050) — 피해 전부 방지 + 적에게 피해 4.
            list.Add(new ReactionOffer
            {
                Name = "그림자와 강철",
                Label = "피해 전부 방지 + 적에게 피해 4",
                Detail = "그림자와 강철 (손패)",
                Code = "32021",
                Title = "그림자와 강철",
                MessageOf = () => "이 공격의 피해를 모두 방지하고 공격한 적에게 피해 4점을 줄까요?",
                Available = () =>
                {
                    if (GameEnded || Form != Form.Hero || attacker == null) return false;
                    // 구간53 같은 패턴 — (attack/defense)라 기절 중에도 제시하고,
                    // 비용 지불 뒤 능력 전체 취소+기절 제거로 처리한다.
                    if (!Enemies.Contains(attacker)) return false;
                    Card ss = Hand.FirstOrDefault(c => W6IsTeamUp(c.Def.Code));
                    // 웨이브6 검수 A — 팀업은 콜로서스와 섀도우캣이 모두 플레이에 있어야 한다.
                    return ss != null && CanAfford(ComputeCost(ss.Def)) && W63TeamUpCharactersInPlay(ss.Def.Code);
                },
                Use = () =>
                {
                    Card ss = Hand.FirstOrDefault(c => W6IsTeamUp(c.Def.Code));
                    if (ss == null) return false;
                    int cost = ComputeCost(ss.Def);
                    if (!PayThenDiscard(ss, "그림자와 강철", cost)) return false;
                    if (Identity != null && Identity.Stunned)
                    {
                        Identity.Status &= ~Status.Stunned;
                        AttackEnergyBonusPending = 0;
                        EventDamageBonus = 0;
                        Say("그림자와 강철: 기절 상태라 능력이 취소되고 기절만 제거됩니다. 피해 방지와 피해는 일어나지 않습니다.");
                        return true;
                    }
                    box[0] = 0;
                    Say("그림자와 강철: 이 공격의 피해를 모두 방지합니다.");
                    Ui.Animate(AnimKind.Banner, null, "그림자와 강철!");
                    if (attacker != null && Enemies.Contains(attacker))
                    {
                        int dmg = 4 + Math.Max(0, EventDamageBonus); EventDamageBonus = 0;
                        Say($"그림자와 강철: {attacker.Name}에게 피해 {dmg + AttackEnergyBonusPending}점");
                        // 구간30 E4 — (attack) 라벨이라 보복·질량 형태 전환이 적용된다.
                        StrikeAndRetaliate(Identity, attacker, dmg, "그림자와 강철", true);
                        if (!GameEnded) W6AfterAttackResolved();
                    }
                    return true;
                }
            });

            // 퀵 시프트 (32040) — 방어 난입.
            list.Add(new ReactionOffer
            {
                Name = "퀵 시프트",
                Label = "고체 상태→위상 상태 / 위상 상태면 카드 2장",
                Detail = "퀵 시프트 (손패)",
                Code = "32040",
                Title = "퀵 시프트",
                MessageOf = () => W6Solid
                    ? "퀵 시프트: 위상 상태 질량 형태로 전환해 이 공격을 무형으로 흘려보낼까요?"
                    : "퀵 시프트: 카드 2장을 뽑을까요?",
                Available = () =>
                {
                    if (GameEnded || !IsShadowcat || Form != Form.Hero) return false;
                    Card q = HandLikeCards().FirstOrDefault(c => c.Def.Code == "32040");
                    if (q == null || !CanAfford(ComputeCost(q.Def))) return false;
                    return W6Solid || W6Phased;
                },
                Use = () =>
                {
                    Card q = HandLikeCards().FirstOrDefault(c => c.Def.Code == "32040");
                    if (q == null) return false;
                    int cost = ComputeCost(q.Def);
                    if (!PayThenDiscard(q, "퀵 시프트", cost)) return false;
                    if (W6Solid) W6FlipMassForm("퀵 시프트");
                    else { Say("퀵 시프트: 카드 2장을 뽑습니다."); DrawToHand(2); }
                    return true;
                }
            });

            return list;
        }

        /// <summary>나이트크롤러 단독 목록(동료 방어에도 같은 창을 연다).</summary>
        public List<ReactionOffer> W6NightcrawlerOffers(int[] box)
        {
            var list = new List<ReactionOffer>();
            list.Add(W6NightcrawlerOffer(box));
            return list;
        }

        /// <summary>
        /// 나이트크롤러(32011) — [[엑스맨]] 캐릭터가 적의 공격으로 피해를 받으려 할 때,
        /// [energy] 자원 1개를 소비하고 나이트크롤러를 손으로 되돌려 그 피해를 모두 방지한다.
        /// </summary>
        public ReactionOffer W6NightcrawlerOffer(int[] box)
        {
            return new ReactionOffer
            {
                Name = "나이트크롤러",
                Label = "피해 전부 방지 (에너지 1 · 손으로)",
                Detail = "나이트크롤러 (필드)",
                Code = "32011",
                Title = "나이트크롤러",
                MessageOf = () => $"피해 {box[0]}점을 받으려 합니다. [energy] 자원 1개를 내고 나이트크롤러를 손으로 되돌려 피해를 모두 방지할까요?",
                Available = () =>
                {
                    if (GameEnded || box[0] <= 0) return false;
                    // 웨이브6 검수 A — 피해를 받을 [[엑스맨]] 캐릭터가 아이덴티티인 경로다.
                    // 동료가 방어하는 경우는 방어 선언 뒤 별도 창(VillainPhase)이 연다.
                    if (Identity == null || !HasTrait(Identity, "X-Men")) return false;
                    if (!Play.Any(c => c.Def != null && c.Def.Code == "32011" && !IsTextBlanked(c))) return false;
                    return BuildPaymentOptions(null).Any(o => o.Type == "energy" || o.Type == "wild");
                },
                Use = () =>
                {
                    Card nc = Play.FirstOrDefault(c => c.Def != null && c.Def.Code == "32011" && !IsTextBlanked(c));
                    if (nc == null) return false;
                    var energy = BuildPaymentOptions(null).Where(o => o.Type == "energy" || o.Type == "wild").ToList();
                    var req = new PaymentRequest
                    {
                        Title = "나이트크롤러", CardKo = "나이트크롤러",
                        Message = "[energy] 자원 1개를 소비하고 나이트크롤러를 손으로 되돌립니다.",
                        Cost = 1, RequireEnergy = true, EnergyNeeded = 1
                    };
                    req.Options.AddRange(energy);
                    PaymentResult pay = Ui.Pay(req);
                    if (pay == null || pay.Cancelled || !pay.HasType("energy")) return false;
                    ApplyPayment(pay, 1);
                    // 대기 3번 — 손행도 이탈이라 초인 유괴가 먼저 끼워 넣는다(피해 방지는 그대로).
                    if (AllyLeavesPlay(nc, "손")) { box[0] = 0; Ui.Refresh(); return true; }
                    Play.Remove(nc);
                    // 웨이브6 검수 A — 붙어 있던 업그레이드는 소유자 버린 더미로 간다(사라지지 않는다).
                    foreach (Card a in nc.Attachments.ToList())
                    {
                        a.Host = null; ResetCard(a); a.Zone = Zone.Discard;
                        ((a.Owner ?? Active).Discard).Add(a);
                    }
                    ResetCard(nc);
                    nc.Zone = Zone.Hand;
                    EnterHand(Active, nc);
                    box[0] = 0;
                    Say("나이트크롤러: 피해를 모두 방지하고 손으로 돌아갑니다.");
                    Ui.Animate(AnimKind.Banner, null, "나이트크롤러!");
                    Ui.Refresh();
                    return true;
                }
            };
        }

        // ══════════════════════════════════════════════════════ 멈출 수 없는 힘 (32028)

        /// <summary>장착된 적의 공격이 압살·관통을 얻는가(멈출 수 없는 힘).</summary>
        public bool W6HasUnstoppable(Card attacker) =>
            attacker != null && attacker.Attachments.Any(a => a.Def != null && a.Def.Code == "32028" && !IsTextBlanked(a));

        /// <summary>이번 활성화의 부스트 카드가 압살을 주는가 — 저거너트(32026) ★부스트.</summary>
        public bool W6BoostGrantsOverkill() =>
            BoostCards.Any(b => b != null && b.Def != null && b.Def.Code == "32026" && !IsTextBlanked(b));

        /// <summary>이번 활성화의 부스트 카드가 관통을 주는가 — 저거너트(32026) ★부스트.</summary>
        public bool W6BoostGrantsPiercing() =>
            BoostCards.Any(b => b != null && b.Def != null && b.Def.Code == "32026" && !IsTextBlanked(b));

        /// <summary>공격이 끝나면 멈출 수 없는 힘을 버린다.</summary>
        public void W6AfterEnemyAttack(Card attacker)
        {
            if (GameEnded || attacker == null) return;
            var unst = attacker.Attachments.Where(a => a.Def != null && a.Def.Code == "32028").ToList();
            foreach (Card a in unst)
            {
                attacker.Attachments.Remove(a);
                a.Host = null;
                ResetCard(a);
                ToEncounterDiscard(a);
                Say("멈출 수 없는 힘: 공격이 끝나 카드를 버립니다.");
            }
        }

        // ══════════════════════════════════════════════════════ 위상 상태와 혼란 (32036)

        /// <summary>장착된 적이 공격하려 할 때 이 카드를 버리고 그 적을 혼란시킨다 — 처리했으면 true.</summary>
        public bool W6PhasedAndConfusedCancels(Card attacker)
        {
            if (GameEnded || attacker == null) return false;
            var pc = attacker.Attachments.FirstOrDefault(a => a.Def != null && a.Def.Code == "32036" && !IsTextBlanked(a));
            if (pc == null) return false;
            attacker.Attachments.Remove(pc);
            pc.Host = null;
            PlayerState pcOwner = pc.Owner ?? Active;
            ResetCard(pc);
            pc.Zone = Zone.Discard;
            pcOwner.Discard.Add(pc);
            Say($"위상 상태와 혼란: {attacker.Name}의 공격을 취소하고 이 카드를 버립니다.");
            AddStatus(attacker, Status.Confused, "혼란");
            Ui.Refresh();
            return true;
        }

        // ══════════════════════════════════════════════════════ 의무 (32025 · 32055)

        /// <summary>웨이브 6 의무 카드 — 처리했으면 true.</summary>
        public bool W6ResolveObligation(Card c)
        {
            if (c == null || c.Def == null) return false;
            switch (c.Def.Code)
            {
                case "32025":   // 향수병
                    {
                        // 원문: 일상 형태로 전환할 수 있다. 선택 — 피오트르 라스푸틴(일상) 소진 → 제거 /
                        // 이 카드와 아이덴티티의 강인함을 모두 버리고, 버린 강인함이 없으면 쇄도.
                        // 두 번째 선택지는 항상 가능하므로(강인함이 없으면 쇄도) 둘 다 불가인 경우는 없다.
                        if (Form == Form.Hero)
                        {
                            var pf = new ChoicePrompt
                            {
                                Title = "향수병",
                                Message = "일상 형태로 전환할 수 있습니다. 전환할까요?",
                                PreviewCode = "32025",
                                Cancelable = false
                            };
                            pf.Add("일상 형태로 전환한다");
                            pf.Add("히어로 형태를 유지한다");
                            if (Choose(pf) == 0 && !ChangeFormByEffect())
                                Say("향수병: 형태를 바꾸지 못합니다.");
                        }
                        bool canExhaust = Form == Form.AlterEgo && Identity != null && !Identity.Exhausted;
                        var p = new ChoicePrompt { Title = "향수병", PreviewCode = "32025", Cancelable = false };
                        p.Add("피오트르 라스푸틴을 소진 → 게임에서 제거", "remove",
                            canExhaust ? null : "일상 형태가 아니거나 이미 소진되어 고를 수 없습니다", canExhaust);
                        p.Add("이 카드와 아이덴티티의 강인함을 모두 버린다 (없으면 쇄도)", "second");
                        int i = Choose(p);
                        if (i == 0 && canExhaust)
                        {
                            Identity.Exhausted = true;
                            c.Zone = Zone.Removed;
                            if (!RemovedFromGame.Contains(c)) RemovedFromGame.Add(c);   // 구간30 A1
                            Say("향수병: 게임에서 제거합니다.");
                        }
                        else
                        {
                            // 원문은 아이덴티티의 강인함만 버린다(동료의 강인함은 그대로).
                            int n = 0;
                            if (Identity != null)
                            {
                                int guard = 0;
                                while (Identity.Tough && guard++ < 10) { StripTough(Identity); n++; }
                            }
                            // 이 카드 자체도 게임에서 제거되지는 않는다 — 조우 버린 더미로.
                            ToEncounterDiscard(c);
                            if (n == 0) Surge("향수병");
                            Ui.Refresh();
                        }
                        return true;
                    }
                case "32055":   // 영구 위상 상태 — 공개될 때 질량 형태를 위상 상태로 고정하고 플레이 영역에 남긴다.
                    W6RevealPermanentPhased(c);
                    return true;
            }
            return false;
        }

        /// <summary>영구 위상 상태가 공개될 때 — 질량 형태를 '위상 상태'로 뒤집고 플레이 영역에 남긴다.</summary>
        public void W6RevealPermanentPhased(Card c)
        {
            if (c == null) return;
            c.Zone = Zone.Play;
            if (!Play.Contains(c)) Play.Add(c);
            W6ApplyPermanentPhased(c);
            Say("영구 위상 상태: 플레이 영역에 놓이고 질량 형태가 '위상 상태'로 고정됩니다. (일상 행동으로 해제)");
            Ui.Refresh();
        }

        /// <summary>영구 위상 상태가 붙을 때 — 질량 형태를 '위상 상태'로 뒤집는다.</summary>
        public void W6ApplyPermanentPhased(Card attachment)
        {
            if (!IsShadowcat) return;
            bool wasSolid = W6Solid;
            bool wasExhausted = W6MassFormCard != null && W6MassFormCard.Exhausted;
            var forms = Play.Where(x => x.Def != null && IsMassForm(x.Def.Code)).ToList();
            foreach (Card f in forms) { f.FaceDown = f.Def.Code != "32031b"; f.Exhausted = wasExhausted; }
            Say("영구 위상 상태: 질량 형태가 '위상 상태'로 고정됩니다.");
            RecalcIdentity();
            Ui.Refresh();
            if (wasSolid) W6FormChangeResponses();
        }

        // ══════════════════════════════════════════════════════ 결제 훅 (방어 에너지 · 공격 에너지)

        /// <summary>
        /// 이벤트를 낼 때 그 비용으로 쓴 자원 카드의 반응 —
        ///  · 방어 에너지(32018·38017): [[방어]] 이벤트에 쓰면 카드 1장
        ///  · 공격 에너지(32047): [[공격]] 이벤트에 쓰면 피해 +1
        /// 정리2 묶음2 C13 — 방어 에너지는 두 재판 모두 여기서 처리한다.
        /// 이 훅은 일반 플레이(ExecuteCard)·난입/반응 결제(PayThenDiscard)·
        /// 형태 전환 반응 결제(V192AfterPaidCardPlayed)가 모두 타므로,
        /// 종전처럼 38017이 일반 플레이 경로에만 걸리는 차이가 없어진다.
        /// 다른 플레이어가 대납(Source="help")한 경우도 "그 카드를 소비한"
        /// 플레이어가 히어로 형태면 그 플레이어가 뽑는다.
        /// </summary>
        public void W6OnEventPayment(Card eventCard, PaymentResult pay)
        {
            if (eventCard == null || pay == null || eventCard.Def == null) return;
            bool defense = HasTrait(eventCard, "Defense");
            bool attack = HasTrait(eventCard, "Attack");
            foreach (ResourceOption o in pay.Used)
            {
                if (o.Card == null || o.Card.Def == null) continue;
                bool fromHand = o.Source == "hand";
                bool fromHelp = o.Source == "help" && o.HelpFrom != null;
                if (!fromHand && !fromHelp) continue;
                // 방어 에너지는 히어로 난입이라 소비한 플레이어가 히어로 형태일 때만 발동한다.
                if ((o.Card.Def.Code == "32018" || o.Card.Def.Code == "38017") && defense)
                {
                    PlayerState spender = fromHelp ? o.HelpFrom : Active;
                    if (spender != null && spender.Form == Form.Hero)
                    {
                        Say("방어 에너지: [[방어]] 이벤트의 비용으로 써서 카드 1장을 뽑습니다.");
                        using (As(spender)) DrawToHand(1);
                    }
                }
                // 웨이브6 검수 — 공격 에너지는 히어로 난입이라 히어로 형태에서만 발동한다.
                // 구간53 같은 패턴 — 32047·35020 원문 "that event deals 1 additional
                // damage"는 사이버네틱 팔(54002)과 같은 문구라 이벤트 총 +1이다.
                // 인스턴스마다 붙는 EventDamageBonus(커져라!)에 섞지 않고 전용
                // 대기값에 쌓아 첫 피해 인스턴스에만 붙인다. 두 장이면 총 +2.
                else if (fromHand && (o.Card.Def.Code == "32047" || o.Card.Def.Code == "35020") && attack && Form == Form.Hero)
                {
                    AttackEnergyBonusPending += 1;
                    Say("공격 에너지: 이 [[공격]] 이벤트는 피해 1점을 추가로 입힙니다.");
                }
            }
        }

        /// <summary>
        /// 구간53 같은 패턴 — 공격 에너지 대기 보너스를 첫 피해 인스턴스에 붙인다.
        /// 적 또는 얼음에 갇히다(하수인처럼 공격)를 대상으로 한 피해에만 붙고,
        /// 압살 초과 피해에는 붙지 않는다. 붙인 만큼 대기값을 비운다.
        /// </summary>
        public int AttackEnergyDamageBonus(Card target, int amount, string source)
        {
            if (AttackEnergyBonusPending <= 0 || amount <= 0 || target == null) return 0;
            if (!Enemies.Contains(target) && !W98IsEncasedIce(target)) return 0;
            if (source != null && source.Contains("압살")) return 0;
            int bonus = AttackEnergyBonusPending;
            AttackEnergyBonusPending = 0;
            Say($"공격 에너지: 이 이벤트의 피해 +{bonus} (피해 {amount + bonus})");
            return bonus;
        }

        /// <summary>구간30 P2 — 화이트 퀸과 교전 중인 플레이어에게 혼란 상태 카드를
        /// 더 놓을 수 없을 때까지 놓는다(침착이면 2장). 확고면 AddStatus가 막는다.</summary>
        public void W6WhiteQueenEnsureConfused(PlayerState player)
        {
            if (GameEnded || player == null || player.Identity == null) return;
            bool queenEngaged = Minions.Any(m => m.Def != null && m.Def.Code == "32056" && !IsTextBlanked(m) &&
                                                 (m.EngagedWith ?? Active) == player);
            if (!queenEngaged) return;
            int guard = 0;
            while (!player.Identity.Confused && guard++ < 2)
            {
                int before = player.Identity.ConfuseCards;
                using (As(player)) AddStatus(player.Identity, Status.Confused, "혼란");
                if (player.Identity.ConfuseCards <= before && !player.Identity.Confused) break;
            }
        }

        /// <summary>턴이 시작될 때의 웨이브 6 반응 — 울버린 피해 1 치료(선택 반응) · 화이트 퀸 혼란 유지.</summary>
        public void W6OnTurnStart()
        {
            if (GameEnded || Identity == null) return;
            foreach (Card w in Play.Where(c => c.Def != null && c.Def.Code == "32041" && c.Damage > 0 && !IsTextBlanked(c)).ToList())
            {
                var p = new ChoicePrompt
                {
                    Title = "울버린",
                    Message = "당신의 턴이 시작됐습니다. 울버린의 피해 1점을 치료할까요?",
                    PreviewCode = "32041",
                    CancelLabel = "넘어간다"
                };
                p.Add("피해 1점을 치료한다");
                if (Choose(p) == 0)
                {
                    Heal(w, 1);
                    Say("울버린: 턴이 시작되어 피해 1점을 치료합니다.");
                }
            }
            // 구간30 P2 — 화이트 퀸(32056) FAQ: 교전 중에는 혼란 상태 카드를
            // 더 놓을 수 없을 때까지 계속 놓고, 떠나도 놓인 카드는 남는다.
            W6WhiteQueenEnsureConfused(Active);
        }

        /// <summary>동료 울버린의 공격은 관통을 얻는다.</summary>
        public bool W6AllyAttackPiercing(Card ally) =>
            ally != null && ally.Def != null && ally.Def.Code == "32041" && !IsTextBlanked(ally);

        // ══════════════════════════════════════════════════════ 조우 카드 부착·격파 보조

        /// <summary>적 하나에게서 "히어로 행동/히어로 반응" 문구가 있는 장착 카드 1장을 골라 버린다 — 위상 타격.</summary>
        public bool W6DiscardHostileAttachment(Card enemy)
        {
            if (enemy == null) return false;
            var list = enemy.Attachments.Where(a => a.Def != null && !a.Def.Permanent && // 영속 제외
                ((a.Def.TextEn ?? "").Contains("Hero Action") || (a.Def.TextEn ?? "").Contains("Hero Response") ||
                 (a.Def.Text ?? "").Contains("히어로 행동") || (a.Def.Text ?? "").Contains("히어로 반응"))).ToList();
            if (list.Count == 0) return false;
            Card drop = list.Count == 1 ? list[0] : PickCharacter("버릴 장착 카드", list);
            if (drop == null) return false;
            enemy.Attachments.Remove(drop);
            drop.Host = null;
            if (drop.Def.Faction == Faction.Encounter) { ResetCard(drop); ToEncounterDiscard(drop); }
            else
            {
                PlayerState dropOwner = drop.Owner ?? Active;
                ResetCard(drop); drop.Zone = Zone.Discard; dropOwner.Discard.Add(drop);
            }
            Say($"장착 카드 {Josa.QEul(drop.Name)} 버립니다.");
            Ui.Refresh();
            return true;
        }

        /// <summary>헬파이어 졸병을 조우 덱·버린 더미·따로 놓인 영역에서 찾아 교전시킨다 — 헬파이어 클럽.
        /// 웨이브6 검수 A — 등장 처리는 PutMinion 공용 경로(체력·교전·등장 효과)를 타고, 탐색 뒤 조우 덱을 섞는다.</summary>
        public void W6FetchHellfirePawn(PlayerState owner)
        {
            Card found = null;
            foreach (var zone in new[] { EncounterDeck, EncounterDiscard, SetAside })
            {
                found = zone.FirstOrDefault(c => c.Def != null && c.Def.Code == "32058");
                if (found != null) { zone.Remove(found); break; }
            }
            if (found == null)
            {
                Say("헬파이어 클럽: 헬파이어 졸병을 찾지 못했습니다.");
                Shuffle(EncounterDeck);
                return;
            }
            ResetCard(found);
            PlayerState target = owner ?? Active;
            using (As(target)) PutMinion(found, false);   // put into play — 쇄도 등 공개 효과 없음
            Say($"헬파이어 클럽: 헬파이어 졸병이 {target.Label}과 교전합니다.");
            Shuffle(EncounterDeck);
            Ui.Refresh();
        }

        /// <summary>하수인이 격파될 때(장착물 정리 전) — 게이트키퍼(32044) 위협 제거 · 화이트 퀸(32056) 혼란 해제.
        /// 웨이브6 검수 A — 게이트키퍼 핸들러는 하수인 코드로 디스패치되지 않아 죽어 있었다.</summary>
        public void W6OnMinionDefeated(Card minion)
        {
            if (minion == null || minion.Def == null) return;
            int gatekeepers = minion.Attachments.Count(a => a.Def != null && a.Def.Code == "32044" && !IsTextBlanked(a));
            if (gatekeepers > 0 && MainScheme != null && !GameEnded)
            {
                Say($"게이트키퍼: 하수인이 격파되어 메인 음모에서 위협 {4 * gatekeepers}를 제거합니다.");
                RemoveThreat(MainScheme, 4 * gatekeepers, "게이트키퍼", ThreatRemovalSource.Direct);
            }
            // 구간30 P2 — 화이트 퀸이 떠나도 이미 놓인 혼란 상태 카드는 남는다(FAQ).
        }
    }
}
