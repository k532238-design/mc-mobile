using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine.Cards;

namespace MarvelChampionsPC.Engine
{
    /// <summary>
    /// v3.14 (Wave 6-5) — 갬빗 · 로그 영웅 팩의 카드 밖 규칙.
    ///  · 갬빗: 전하 카운터(카드 충전 · 카드 투척) · 뛰어난 도둑(조우 덱 2장 보기) ·
    ///    충전된 카드의 원거리·관통·압살 · 비숍 에너지 카운터 · 도둑 길드
    ///  · 로그: 접촉(38002) 한 장을 캐릭터 사이로 옮기며 대상의 특성을 얻는다 —
    ///    하수인=로그 공격 압살 / 빌런=보복 1 / 동료=비행 / 히어로=완강 · 로그의 재킷 +1
    ///  · 조우: 벨라도나 일가(암살자 길드) · 엑소더스(사이오닉 방패) · 미스티크(현혹) · 레이버(팀워크)
    ///
    /// 원작 근거(FFG 룰 인서트 · RRG 1.6):
    ///  · "Limit once per round" — 라운드마다 한 번, 라운드가 끝나면 다시 쓸 수 있다.
    ///  · "You gain each of the attached character's traits until the end of the round" —
    ///    특성은 인쇄 특성 전체를 얻고, 라운드 종료에 사라진다(부여 특성과 같은 취급).
    ///  · 팀워크(특성) — 하수인이 플레이 영역에 들어와 교전한 뒤, 같은 특성의 다른 하수인이
    ///    플레이 영역에 있으면 그 하수인이 교전한 플레이어를 상대로 활성화한다(2024-03-29 개정).
    ///  · 카드가 플레이 영역을 떠나면 장착·카운터·부여 특성이 초기화된다(CARD_RULES §0-1 4).
    /// </summary>
    public sealed partial class Game
    {
        // ══════════════════════════════════════════════════════ 신원 판정

        public bool IsGambit => HeroDef != null && HeroDef.Code == "37001a";
        public bool IsRogue => HeroDef != null && HeroDef.Code == "38001a";

        public static bool IsGambitPackCode(string code) => code != null && code.StartsWith("37", StringComparison.Ordinal);
        public static bool IsRoguePackCode(string code) => code != null && code.StartsWith("38", StringComparison.Ordinal);

        // ══════════════════════════════════════════════════════ 전하 카운터

        /// <summary>지금 플레이어의 아이덴티티에 있는 전하 카운터.</summary>
        public int W65ChargeCount => Identity != null ? Identity.Counters : 0;

        public void W65AddCharge(int n, string reason)
        {
            if (Identity == null || n <= 0) return;
            Identity.Counters += n;
            Say($"{reason}: 갬빗에 전하 카운터 +{n} (총 {Identity.Counters})");
            Ui.Refresh();
        }

        /// <summary>37001a 카드 충전 — 행동: 전하 카운터 1개(라운드당 1회).</summary>
        public bool W65ChargeDeCard()
        {
            if (!IsGambit) return false;
            if (!RequirePlayerPhase()) return true;
            if (Identity != null && IsTextBlanked(Identity)) { Say("카드 충전: 본문이 무효입니다."); Ui.Sound(SoundKind.Deny); return true; }
            if (Form != Form.Hero)
            {
                Say("카드 충전은 히어로 형태에서만 사용할 수 있습니다.");
                Ui.Sound(SoundKind.Deny);
                return true;
            }
            // v3.15.18 — Limit once per 공용 게이트로 이관(RRG p.26-27). W65ChargeUsed 쓰기는 골든·테스트 호환용으로만 남긴다.
            if (!LimitUsage.CanUse(Cards.LimitRegistry.ForAbility("37001a", "charge-de-card"), Identity, Active))
            {
                Say("카드 충전은 라운드당 1회만 사용할 수 있습니다.");
                Ui.Sound(SoundKind.Deny);
                return true;
            }
            LimitUsage.TryConsume(Cards.LimitRegistry.ForAbility("37001a", "charge-de-card"), Identity, Active);
            Active.W65ChargeUsed = true;
            W65AddCharge(1, "카드 충전");
            Ui.Animate(AnimKind.Banner, null, "전하 +1");
            Ui.Sound(SoundKind.Transform);
            return true;
        }

        /// <summary>
        /// 카드 투척 — [[공격]] 이벤트를 플레이할 때 전하 카운터를 최대 3개 제거해
        /// 그 이벤트의 피해를 +1씩 올린다. 이벤트 해결이 끝나면 EndEventBoost 가 정리한다.
        /// </summary>
        public void W65OfferThrowDeCard(Card evt)
        {
            W65ThrowBonus = 0;
            if (evt == null || evt.Def == null || !IsGambit) return;
            if (Form != Form.Hero) return;
            if (Identity != null && IsTextBlanked(Identity)) return;
            if (!HasTrait(evt, "Attack")) return;
            if (Identity == null) return;
            int have = W65ChargeCount;
            if (have <= 0) return;
            int max = Math.Min(3, have);
            var p = new ChoicePrompt
            {
                Title = "카드 투척",
                Message = $"'{evt.Name}'의 피해를 전하 카운터로 늘립니다. 제거할 카운터 수를 고르세요. (보유 {have})",
                PreviewCode = "37001a",
                CancelLabel = "그대로 둔다"
            };
            for (int i = 0; i <= max; i++)
                p.Add(i == 0 ? "제거하지 않는다" : $"카운터 {i}개 제거 — 피해 +{i}", i);
            int pick = Choose(p);
            int n = pick >= 0 && pick < p.Options.Count ? (int)p.Options[pick].Tag : 0;
            if (n <= 0) return;
            Identity.Counters -= n;
            W65ThrowBonus = n;
            // 웨이브6 검수 — 원거리·관통·압살은 충전된 카드(37006) 본문이지 카드 투척 자체가 아니다.
            bool charged = evt.Def.Code == "37006";
            W65ThrowRanged = charged && n >= 1;
            W65ThrowPiercing = charged && n >= 2;
            W65ThrowOverkill = charged && n >= 3;
            Say($"카드 투척: 전하 카운터 {n}개 제거 → 이 이벤트는 피해 +{n}" +
                (charged ? $", {(W65ThrowOverkill ? "원거리·관통·압살" : W65ThrowPiercing ? "원거리·관통" : "원거리")} 획득" : ""));
            Ui.Animate(AnimKind.Banner, null, "카드 투척!");
            Ui.Sound(SoundKind.HitLight);
            Ui.Refresh();
        }

        /// <summary>이번 [[공격]] 이벤트에 붙은 카드 투척 보정.</summary>
        public int W65ThrowBonus;
        public bool W65ThrowRanged, W65ThrowPiercing, W65ThrowOverkill;

        /// <summary>이벤트 피해에 카드 투척 보정을 더한다.</summary>
        public int W65ApplyThrowBonus(int amount, string source)
        {
            if (W65ThrowBonus <= 0) return amount;
            if (!IsBonusSource(source)) return amount;
            Say($"카드 투척: 피해 +{W65ThrowBonus}");
            return amount + W65ThrowBonus;
        }

        public void W65EndThrowBonus()
        {
            W65ThrowBonus = 0;
            W65ThrowRanged = W65ThrowPiercing = W65ThrowOverkill = false;
        }

        // ══════════════════════════════════════════════════════ 셋업

        public void W65HeroSetup(PlayerState p)
        {
            if (p == null || p.HeroDef == null) return;
            if (p.HeroDef.Code != "38001a") return;
            if (W65TouchedCard != null) return;
            using (As(p))
            {
                Card t = NewCard("38002");
                t.Zone = Zone.SetAside;
                t.MaxHp = 0;
                W65TouchedCard = t;
                SetAside.Add(t);
                Say("셋업: 접촉을 따로 빼 둡니다.");
                Ui.Refresh();
            }
        }

        // ══════════════════════════════════════════════════════ 뛰어난 도둑(37001b)

        public bool W65ThiefExtraordinaire()
        {
            if (!IsGambit) return false;
            if (!RequirePlayerPhase()) return true;
            if (Identity != null && IsTextBlanked(Identity)) { Say("뛰어난 도둑: 본문이 무효입니다."); Ui.Sound(SoundKind.Deny); return true; }
            if (Form != Form.AlterEgo)
            {
                Say("뛰어난 도둑은 일상 형태에서만 사용할 수 있습니다.");
                Ui.Sound(SoundKind.Deny);
                return true;
            }
            // 구간5B — (저지) 행동이라 바론 제모와 교전 중이면 발동 자체가 막힌다.
            if (ThwartBlockedByZemo)
            {
                Say("바론 제모와 교전 중이라 저지할 수 없습니다.");
                Ui.Sound(SoundKind.Deny);
                return true;
            }
            // 구간35 P3 — (저지) 행동이라 혼란이면 혼란 카드를 버리고 저지하지 못한다.
            if (Identity != null && Identity.Confused)
            {
                Identity.Status &= ~Status.Confused;
                Identity.Exhausted = true;
                Say("혼란 상태라 뛰어난 도둑으로 저지하지 못하고 혼란을 제거합니다.");
                W6WhiteQueenEnsureConfused(Active);
                Ui.Animate(AnimKind.Status, Identity.Uid, "혼란!");
                Ui.Refresh();
                return true;
            }
            if (Identity == null || Identity.Exhausted)
            {
                Say("레미 르보가 이미 소진되어 있습니다.");
                Ui.Sound(SoundKind.Deny);
                return true;
            }
            Identity.Exhausted = true;
            // 정리1C 근사16 — 보기(look)는 덱이 비어도 재섞어 보지 않는다(있는 만큼만).
            if (EncounterDeck.Count == 0)
            {
                Say("뛰어난 도둑: 조우 덱이 비어 있습니다.");
                Ui.Refresh();
                return true;
            }
            int n = Math.Min(2, EncounterDeck.Count);
            var peek = EncounterDeck.Take(n).ToList();
            var p = new ChoicePrompt
            {
                Title = "뛰어난 도둑",
                Message = "조우 덱 맨 위에서 본 카드 중 1장을 버립니다.",
                Cancelable = false
            };
            foreach (Card c in peek)
                p.Add($"{c.Name} (부스트 {c.Def.Boost} · 위협 {Math.Max(0, c.Def.Boost)} 제거)", c);
            int i = Choose(p);
            Card disc = i >= 0 && i < peek.Count ? peek[i] : peek[0];
            EncounterDeck.Remove(disc);
            ToEncounterDiscard(disc);
            Say($"뛰어난 도둑: {Josa.QEul(disc.Name)} 버립니다. (부스트 아이콘 {disc.Def.Boost})");
            int icons = CountBoostIcons(Math.Max(0, disc.Def.Boost), new List<Card> { disc });   // 구간14 재검수 A
            if (icons > 0)
            {
                Card scheme = PickSchemeForThreatRemoval(icons, true);
                if (scheme != null)
                {
                    Say($"뛰어난 도둑: '{scheme.Name}'에서 위협 {icons} 제거");
                    RemoveThreat(scheme, icons, "뛰어난 도둑", ThreatRemovalSource.HeroThwart);
                }
            }
            Ui.Refresh();
            W65ThievesGuildResponse();
            return true;
        }

        /// <summary>37003 도둑 길드 — 뛰어난 도둑을 해결한 뒤 위협 1(마지막이면 1장).</summary>
        private void W65ThievesGuildResponse()
        {
            if (GameEnded || Form != Form.AlterEgo) return;
            Card guild = Play.FirstOrDefault(c => c.Def != null && c.Def.Code == "37003" && !c.Exhausted && !IsTextBlanked(c));
            if (guild == null) return;
            var p = new ChoicePrompt
            {
                Title = "도둑 길드",
                Message = "도둑 길드를 소진해 음모 하나에서 위협 1을 제거할까요?",
                PreviewCode = "37003",
                CancelLabel = "넘어간다"
            };
            p.Add("사용한다 — 위협 1 제거");
            if (Choose(p) != 0) return;
            Card scheme = PickSchemeForThreatRemoval(1);
            if (scheme == null) return;
            guild.Exhausted = true;
            int before = scheme.Threat;
            Say($"도둑 길드: '{scheme.Name}'에서 위협 1 제거");
            RemoveThreat(scheme, 1, "도둑 길드");
            if (before > 0 && scheme.Threat <= 0) DrawToHand(1);
            Ui.Refresh();
        }

        // ══════════════════════════════════════════════════════ 접촉(38002) — 로그

        /// <summary>로그의 접촉 업그레이드 카드(게임에 한 장).</summary>
        public Card W65TouchedCard { get; set; }

        public Card W65TouchedHost => W65TouchedCard != null ? W65TouchedCard.Host : null;

        public bool W65TouchedOnMinion => W65TouchedHost != null && W65TouchedHost.Def != null &&
                                          W65TouchedHost.Def.Kind == CardType.Minion;
        public bool W65TouchedOnVillain => W65TouchedHost != null && W65TouchedHost == Villain;
        public bool W65TouchedOnAlly => W65TouchedHost != null && W65TouchedHost.Def != null &&
                                        W65TouchedHost.Def.Kind == CardType.Ally;
        public bool W65TouchedOnHero => W65TouchedHost != null && W65TouchedHost.Def != null &&
                                        (W65TouchedHost.Def.Kind == CardType.Hero || W65TouchedHost.Def.Kind == CardType.AlterEgo);
        /// <summary>아군 캐릭터(동료·아군 히어로)에게 붙어 있는가.</summary>
        public bool W65TouchedOnFriendly => W65TouchedOnAlly || W65TouchedOnHero;
        /// <summary>적 캐릭터(빌런·하수인)에게 붙어 있는가.</summary>
        public bool W65TouchedOnEnemy => W65TouchedOnVillain || W65TouchedOnMinion;

        private bool W65JacketInPlay => Play.Any(c => c.Def != null && c.Def.Code == "38004" && !IsTextBlanked(c));

        /// <summary>접촉을 붙일 수 있는 캐릭터 — 로그 자신은 뺀다.</summary>
        private List<Card> W65TouchedTargets()
        {
            var list = new List<Card>();
            // 웨이브6 로그 검수 — 다른 플레이어의 동료도 "다른 캐릭터"다(Play는 Active 영역뿐).
            foreach (Card c in AllPlay)
                if (c.Def != null && c.Def.Kind == CardType.Ally && !MtsCannotHaveCardsAttached(c) && !list.Contains(c)) list.Add(c);   // 구간21 재검수 — 오딘 포로
            if (Villain != null && !list.Contains(Villain)) list.Add(Villain);
            foreach (Card m in Minions) if (!list.Contains(m)) list.Add(m);
            if (PlayerCount > 1)
            {
                foreach (PlayerState p in PlayersInPlayerOrder())
                {
                    if (p == null || p.Defeated || p.Identity == null) continue;
                    if (p == Active) continue;                    // 로그 자신
                    if (!list.Contains(p.Identity)) list.Add(p.Identity);
                }
            }
            return list;
        }

        /// <summary>접촉을 대상에게 장착한다(옮겨 붙이기 포함).</summary>
        public void W65AttachTouched(Card host, string reason)
        {
            if (host == null) return;
            Card t = W65TouchedCard;
            if (t == null) return;
            if (t.Host != null)
            {
                t.Host.Attachments.Remove(t);
                t.Host = null;
            }
            SetAside.Remove(t);
            Play.Remove(t);
            Discard.Remove(t);      // 어느 더미로 잘못 가도 되찾는다
            Deck.Remove(t);
            t.Zone = Zone.Play;
            t.FaceDown = false;
            t.MaxHp = 0;
            t.Host = host;
            if (!host.Attachments.Contains(t)) host.Attachments.Add(t);
            Say($"{reason}: 접촉을 '{host.Name}'에게 장착합니다.");
            Ui.Animate(AnimKind.Banner, null, "접촉");
            Ui.Sound(SoundKind.Transform);
            RefreshGrantedTraits();
            RecalcIdentity();
            Ui.Refresh();
        }

        /// <summary>접촉을 따로 빼 둔다(플레이어 단계 시작 · 일상 전환 · 셋업).</summary>
        public void W65SetAsideTouched(string reason)
        {
            Card t = W65TouchedCard;
            if (t == null) return;
            if (t.Host != null)
            {
                t.Host.Attachments.Remove(t);
                t.Host = null;
            }
            Play.Remove(t);
            Discard.Remove(t);
            Deck.Remove(t);
            t.Zone = Zone.SetAside;
            t.MaxHp = 0;
            if (!SetAside.Contains(t)) SetAside.Add(t);
            Active.W65CopiedTraits.Clear();
            Say($"{reason}: 접촉을 따로 빼 둡니다.");
            RefreshGrantedTraits();
            RecalcIdentity();
            Ui.Refresh();
        }

        /// <summary>장착된 캐릭터의 특성을 라운드가 끝날 때까지 얻는다.</summary>
        public void W65CopyTraits(Card host)
        {
            if (host == null || host.Def == null || Identity == null) return;
            // 웨이브6 로그 검수 — 인쇄 특성만이 아니라 부여된 특성(명예 엑스맨 등)도 얻는다.
            var names = (host.Def.Traits ?? "").Split('.').Concat(host.GrantedTraits).ToArray();
            var gained = new List<string>();
            foreach (string raw in names)
            {
                string t = raw.Trim();
                if (t.Length == 0) continue;
                if (!Active.W65CopiedTraits.Contains(t)) Active.W65CopiedTraits.Add(t);
                gained.Add(TraitNameKo(t));
            }
            RefreshGrantedTraits();
            if (gained.Count > 0)
                Say($"피부 접촉: '{host.Name}'의 특성({string.Join(", ", gained)})을 라운드가 끝날 때까지 얻습니다.");
            Ui.Refresh();
        }

        /// <summary>38001a 피부 접촉 — 행동: 접촉을 다른 캐릭터에게(라운드당 1회).</summary>
        public bool W65SkinContact()
        {
            if (!IsRogue) return false;
            if (!RequirePlayerPhase()) return true;
            if (Form != Form.Hero)
            {
                Say("피부 접촉은 히어로 형태에서만 사용할 수 있습니다.");
                Ui.Sound(SoundKind.Deny);
                return true;
            }
            // v3.15.18 — Limit once per 공용 게이트로 이관(RRG p.26-27). W65SkinContactUsed 쓰기는 골든·테스트 호환용으로만 남긴다.
            //   차감은 대상을 고른 뒤에 한다 — 옛 코드는 대상 고르기를 취소해도 한도가 소진됐다.
            if (!LimitUsage.CanUse(Cards.LimitRegistry.ForAbility("38001a", "skin-contact"), Identity, Active))
            {
                Say("피부 접촉은 라운드당 1회만 사용할 수 있습니다.");
                Ui.Sound(SoundKind.Deny);
                return true;
            }
            if (W65TouchedCard == null)
            {
                Card t = NewCard("38002");
                t.Zone = Zone.SetAside;
                t.MaxHp = 0;
                W65TouchedCard = t;
                SetAside.Add(t);
            }
            var pool = W65TouchedTargets();
            if (pool.Count == 0)
            {
                Say("피부 접촉: 접촉을 붙일 다른 캐릭터가 없습니다.");
                Ui.Sound(SoundKind.Deny);
                return true;
            }
            Card host = pool.Count == 1 ? pool[0] : PickCharacter("피부 접촉 — 장착할 캐릭터", pool);
            if (host == null) return true;
            LimitUsage.TryConsume(Cards.LimitRegistry.ForAbility("38001a", "skin-contact"), Identity, Active);
            Active.W65SkinContactUsed = true;
            W65AttachTouched(host, "피부 접촉");
            W65CopyTraits(host);
            return true;
        }

        /// <summary>38007 에너지 전이 — 접촉을 옮기고 피해 2 · 로그 치료 2 · 준비.</summary>
        public void W65EnergyTransfer()
        {
            if (W65TouchedCard == null) { Say("에너지 전이: 접촉이 없습니다."); return; }
            var pool = W65TouchedTargets();
            if (pool.Count == 0)
            {
                Say("에너지 전이: 접촉을 붙일 다른 캐릭터가 없습니다.");
                return;
            }
            Card host = pool.Count == 1 ? pool[0] : PickCharacter("에너지 전이 — 장착할 캐릭터", pool);
            if (host == null) return;
            W65AttachTouched(host, "에너지 전이");
            Say($"에너지 전이: '{host.Name}'에게 피해 2점");
            Ui.Animate(AnimKind.HeroStrike, host.Uid, "2");
            DealDamage(host, 2, false, "에너지 전이", true);
            if (Identity != null)
            {
                Heal(Identity, 2);
                TryReady(Identity, "에너지 전이", Active);   // 웨이브6 로그 검수 — 준비 금지를 우회하지 않는다
                Say("에너지 전이: 로그의 피해 2점을 치료하고 로그를 준비시킵니다.");
            }
            W65CopyTraits(host);
            Ui.Refresh();
        }

        /// <summary>38024 치명적인 접촉(의무) — 아군에게 붙어 있으면 피해 2, 아니면 위협 2.</summary>
        public void W65DeadlyTouch(Card obligation)
        {
            if (W65TouchedOnFriendly)
            {
                Card host = W65TouchedHost;
                Say($"치명적인 접촉: 아군 '{host.Name}'에게 피해 2점");
                DealDamage(host, 2, false, "치명적인 접촉", true);
            }
            else if (MainScheme != null)
            {
                Say("치명적인 접촉: 메인 음모에 위협 2");
                PlaceThreat(MainScheme, 2, "치명적인 접촉");
            }
            if (obligation != null) EncounterDiscard.Add(obligation);
            Ui.Refresh();
        }

        // ══════════════════════════════════════════════════════ 갬빗 이벤트

        /// <summary>37006 충전된 카드 — 피해 4 + 카드 투척 수치에 따른 원거리·관통·압살.</summary>
        public void W65ChargedCard()
        {
            Card target = PickEnemy("충전된 카드 — 피해 4", true, true, false);
            if (target == null) return;
            bool ranged = W65ThrowRanged, piercing = W65ThrowPiercing, overkill = W65ThrowOverkill;
            if (ranged) Say("충전된 카드: 이 공격은 원거리를 얻습니다.");
            if (piercing) Say("충전된 카드: 이 공격은 관통을 얻습니다.");
            if (overkill) Say("충전된 카드: 이 공격은 압살을 얻습니다.");
            // v3.15.17 — 관통 벗기기는 StrikeAndRetaliate 안에서 피해 직전에 한다
            //   (0피해면 강인함을 남겨야 한다 — RRG Piercing p.32).
            Ui.Animate(AnimKind.HeroStrike, target.Uid, "4");
            // 피해 보정(카드 투척)은 DealDamage 안에서 붙는다 — 여기서는 인쇄 피해 4만 넘긴다.
            StrikeAndRetaliate(Identity, target, 4, "충전된 카드", false, overkill, piercing, ranged);
            Ui.Refresh();
        }

        /// <summary>37007 로열 플러시 — 전하 1 + 피해 0인 공격 3회.</summary>
        public void W65RoyalFlush()
        {
            W65AddCharge(1, "로열 플러시");
            for (int i = 0; i < 3 && !GameEnded; i++)
            {
                Card target = PickEnemy($"로열 플러시 — {i + 1}번째 피해", true, true, false);
                if (target == null) break;
                Ui.Animate(AnimKind.HeroStrike, target.Uid, "0");
                StrikeAndRetaliate(Identity, target, 0, "로열 플러시", false);   // 웨이브6 검수 — 투척 보정은 DealDamage가 붙인다(이중 계산 방지)
            }
            Ui.Refresh();
        }

        /// <summary>37009 크리올 매력남 — 위협 3, 마지막 위협이면 빌런 혼란.</summary>
        public void W65CreoleCharmer()
        {
            Card scheme = PickSchemeForThreatRemoval(3);
            if (scheme == null) return;
            int before = scheme.Threat;
            Say($"크리올 매력남: '{scheme.Name}'에서 위협 3 제거");
            RemoveThreat(scheme, 3, "크리올 매력남");
            if (before > 0 && scheme.Threat <= 0 && Villain != null && !GameEnded)
            {
                Say("크리올 매력남: 마지막 위협을 제거해 빌런이 혼란 상태가 됩니다.");
                AddStatus(Villain, Status.Confused, "혼란");
            }
            Ui.Refresh();
        }

        /// <summary>37005 갬빗의 길드 아머 — 피해 없이 방어한 뒤 준비.</summary>
        public void W65AfterNoDamageDefense(Card attacker, int real)
        {
            if (GameEnded || real > 0) return;
            if (!IsGambit || Form != Form.Hero) return;
            Card armor = Play.FirstOrDefault(c => c.Def != null && c.Def.Code == "37005" && !c.Exhausted && !IsTextBlanked(c));
            if (armor == null) return;
            var p = new ChoicePrompt
            {
                Title = "갬빗의 길드 아머",
                Message = "피해 없이 방어했습니다. 갬빗의 길드 아머를 소진해 갬빗을 준비시킬까요?",
                PreviewCode = "37005",
                CancelLabel = "넘어간다"
            };
            p.Add("사용한다 — 갬빗 준비");
            if (Choose(p) != 0) return;
            armor.Exhausted = true;
            if (Identity != null) TryReady(Identity, "카드 효과");   // 구간12 — 11016 등 준비 대체·금지 적용
            Say("갬빗의 길드 아머: 갬빗을 준비시킵니다.");
            Ui.Animate(AnimKind.Banner, null, "준비!");
            Ui.Refresh();
        }

        // ══════════════════════════════════════════════════════ 로그 이벤트

        /// <summary>38005 로그답게 — 위협 3 + 보유 특성에 따른 분기.</summary>
        public void W65GoinRogue()
        {
            Card scheme = PickSchemeForThreatRemoval(3);
            if (scheme == null) return;
            Say($"로그답게: '{scheme.Name}'에서 위협 3 제거");
            RemoveThreat(scheme, 3, "로그답게");
            if (Aerial)
            {
                Say("로그답게: [[비행]] — 위협 2를 추가로 제거합니다.");
                RemoveThreat(scheme, 2, "로그답게");
            }
            if (HeroRetaliate > 0)
            {
                // 웨이브6 로그 검수 — 원문은 "적 하나"라 빌런 고정이 아니다(공격이 아니라 경호 무시).
                Card enemy = PickEnemy("로그답게 — 혼란", true, true, true);
                if (enemy != null)
                {
                    Say($"로그답게: 보복 — {Josa.Eul(enemy.Name)} 혼란 상태로 만듭니다.");
                    AddStatus(enemy, Status.Confused, "혼란");
                }
            }
            if (IsStalwartAny(Identity)) DrawToHand(1);
            Ui.Refresh();
        }

        /// <summary>38006 서던 크로스 — 피해 6 + 보유 특성에 따른 분기.</summary>
        public void W65SouthernCross()
        {
            Card target = PickEnemy("서던 크로스 — 피해 6", true, true, false);
            if (target == null) return;
            int dmg = 6;
            if (Aerial)
            {
                dmg += 2;
                Say("서던 크로스: [[비행]] — 피해 +2");
            }
            Ui.Animate(AnimKind.HeroStrike, target.Uid, dmg.ToString());
            StrikeAndRetaliate(Identity, target, dmg, "서던 크로스", false);
            if (!GameEnded && target != null)
            {
                if (HeroRetaliate > 0)
                {
                    Say("서던 크로스: 보복 — 그 적을 기절 상태로 만듭니다.");
                    AddStatus(target, Status.Stunned, "기절");
                }
                if (IsStalwartAny(Identity)) DrawToHand(1);
            }
            Ui.Refresh();
        }

        /// <summary>38009 초능력 적응 — 아군에게 붙은 접촉의 분류와 같은 이벤트 1장을 손에.</summary>
        public void W65SuperpowerAdaptation()
        {
            Card host = W65TouchedHost;
            if (host == null || !W65TouchedOnFriendly)
            {
                Say("초능력 적응: 접촉이 아군 캐릭터에게 장착되어 있어야 합니다.");
                return;
            }
            PlayerState owner = PlayerOf(host) ?? Active;
            List<Card> pool;
            using (As(owner))
            {
                var list = new List<Card>();
                foreach (Card c in Discard)
                {
                    if (c.Def == null || c.Def.Kind != CardType.Event) continue;
                    if (!W65SameClassAs(c.Def, host.Def)) continue;
                    list.Add(c);
                }
                pool = list;
            }
            if (pool.Count == 0)
            {
                Say("초능력 적응: 조건에 맞는 이벤트가 버린 카드 더미에 없습니다.");
                return;
            }
            Card pick = pool.Count == 1 ? pool[0] : PickCharacter(host.Name + " — 분류가 같은 이벤트", pool);
            if (pick == null) return;
            using (As(owner)) Discard.Remove(pick);
            ResetCard(pick);
            pick.Zone = Zone.Hand;
            EnterHand(Active, pick);
            Say($"초능력 적응: 버린 카드 더미에서 {Josa.QEul(pick.Name)} 손에 넣습니다.");
            Ui.Refresh();
        }

        /// <summary>두 카드의 분류(아이덴티티 고유·성향·공용)가 같은가.</summary>
        private bool W65SameClassAs(CardDef eventDef, CardDef sourceDef)
        {
            string a = DeckRules.IdentityOwner(eventDef.Code) != null ? "identity"
                     : eventDef.Faction == Faction.Basic ? "basic" : "aspect:" + eventDef.Faction;
            string b = DeckRules.IdentityOwner(sourceDef.Code) != null ? "identity"
                     : sourceDef.Faction == Faction.Basic ? "basic" : "aspect:" + sourceDef.Faction;
            // 웨이브6 로그 검수 — 성향 분류는 같은 성향끼리만(보호 동료면 보호 이벤트).
            return a == b;
        }

        // ══════════════════════════════════════════════════════ 동료 · 업그레이드 · 서포트

        /// <summary>37002 로그 동료 — 전하 카운터 1개마다 비용 -1.</summary>
        public int W65RogueAllyCost(int baseCost)
        {
            if (!IsGambit) return baseCost;
            int have = W65ChargeCount;
            return Math.Max(0, baseCost - have);
        }

        /// <summary>37011 비숍 ★난입 — 에너지 카운터를 모두 제거해 공격 +2씩(최대 +6).</summary>
        public int W65BishopAttackBonus(Card bishop)
        {
            if (bishop == null || bishop.Def == null || bishop.Def.Code != "37011" || IsTextBlanked(bishop)) return 0;
            if (bishop.Counters <= 0) return 0;
            // 구간35 E8 — ★난입은 선택이다. 상한 +6이라 카운터는 최대 3개만 제거한다.
            var pBishop = new ChoicePrompt
            {
                Title = "비숍",
                Message = $"에너지 카운터를 제거해 이번 공격 +{Math.Min(6, bishop.Counters * 2)}을 얻을까요? (카운터 {bishop.Counters}개)",
                PreviewCode = "37011",
                Mode = ChoiceMode.Interrupt,
                CancelLabel = "넘어간다"
            };
            pBishop.Add($"사용한다 — 공격 +{Math.Min(6, bishop.Counters * 2)}");
            if (Choose(pBishop) != 0) return 0;
            int remove = Math.Min(3, bishop.Counters);
            int bonus = remove * 2;
            Say($"비숍: 에너지 카운터 {remove}개 제거 → 이번 공격 +{bonus}");
            bishop.Counters -= remove;
            Ui.Refresh();
            return bonus;
        }

        /// <summary>37011 비숍 — 적이 당신을 공격한 뒤 에너지 카운터 1개(선택 반응).</summary>
        public void W65OfferBishop()
        {
            if (GameEnded) return;
            Card bishop = Play.FirstOrDefault(c => c.Def != null && c.Def.Code == "37011" && !IsTextBlanked(c));
            if (bishop == null) return;
            var p = new ChoicePrompt
            {
                Title = "비숍",
                Message = "적이 당신을 공격했습니다. 비숍에 에너지 카운터 1개를 놓을까요?",
                PreviewCode = "37011",
                CancelLabel = "넘어간다"
            };
            p.Add("사용한다 — 에너지 카운터 +1");
            if (Choose(p) != 0) return;
            bishop.Counters++;
            Say($"비숍: 에너지 카운터 +1 (총 {bishop.Counters})");
            Ui.Refresh();
        }

        /// <summary>38003 갬빗 동료(로그 팩) ★난입 — 전하 카운터 1개 제거 → 적 하나에게 피해 1.</summary>
        public int W65GambitAllyAttackBonus(Card ally, Card target)
        {
            if (ally == null || ally.Def == null || ally.Def.Code != "38003" || ally.Counters <= 0) return 0;
            if (IsTextBlanked(ally)) return 0;
            // 웨이브6 로그 검수 — 난입은 선택이다(전에는 자동 소모).
            var pGambit = new ChoicePrompt
            {
                Title = "갬빗",
                Message = $"전하 카운터 1개를 제거해 적 하나에게 피해 1점을 줄까요? (남은 {ally.Counters})",
                PreviewCode = "38003",
                Mode = ChoiceMode.Interrupt,
                CancelLabel = "넘어간다"
            };
            pGambit.Add("사용한다 — 피해 1");
            if (Choose(pGambit) != 0) return 0;
            ally.Counters--;
            Say($"갬빗: 전하 카운터 1개 제거 → 적 하나에게 피해 1 (남은 {ally.Counters})");
            Card extra = PickEnemy("갬빗 — 추가 피해 1", true, true, true);
            if (extra != null)
            {
                Ui.Animate(AnimKind.HeroStrike, extra.Uid, "1");
                DealDamage(extra, 1, false, "갬빗", true);
            }
            Ui.Refresh();
            return 0;
        }

        /// <summary>37013 요원 스킬 — 기본 저지 난입: 요원 카운터 1개 → 위협 +1.</summary>
        public void W65OfferOperativeSkill(ref int amount)
        {
            if (GameEnded) return;   // 구간35 P8 — 원문에 히어로 제한 없음
            Card op = Play.FirstOrDefault(c => c.Def != null && c.Def.Code == "37013" && c.Counters > 0 && !IsTextBlanked(c));
            if (op == null) return;
            var p = new ChoicePrompt
            {
                Title = "요원 스킬",
                Message = "요원 카운터 1개를 제거해 이번 저지가 위협을 1 더 제거하게 할까요?",
                PreviewCode = "37013",
                Mode = ChoiceMode.Interrupt,
                CancelLabel = "넘어간다"
            };
            p.Add("사용한다 — 위협 +1");
            if (Choose(p) != 0) return;
            op.Counters--;
            amount += 1;
            Say($"요원 스킬: 이번 저지 위협 +1 (요원 카운터 {op.Counters})");
            if (op.Counters <= 0) DiscardFromPlay(op, "요원 카운터 소진");
            Ui.Refresh();
        }

        /// <summary>37012 대즐러 — 등장 뒤 적 하나를 혼란.</summary>
        public void W65Dazzler()
        {
            Card dazzler = Play.FirstOrDefault(c => c.Def != null && c.Def.Code == "37012");
            if (dazzler != null && IsTextBlanked(dazzler)) return;
            var ask = new ChoicePrompt { Title = "대즐러", Message = "적 하나를 혼란 상태로 만들까요?", PreviewCode = "37012", CancelLabel = "넘어간다" };
            ask.Add("사용한다 — 적 하나 혼란");
            if (Choose(ask) != 0) return;
            Card target = PickEnemy("대즐러 — 혼란", true, true, true);
            if (target == null) return;
            Say($"대즐러: {Josa.Eul(target.Name)} 혼란 상태로 만듭니다.");
            AddStatus(target, Status.Confused, "혼란");
            Ui.Refresh();
        }

        /// <summary>38010 아이스맨 — 하수인 등장 뒤 빙결 카운터 1개로 기절.</summary>
        /// <summary>38010 아이스맨 — 하수인 등장 뒤 전 플레이어 영역의 아이스맨에게 제시.</summary>
        public void W65OfferIceman(Card minion)
        {
            if (minion == null || GameEnded || !Minions.Contains(minion)) return;
            foreach (PlayerState p in PlayersInPlayerOrder())
            {
                if (p == null || p.Defeated) continue;
                Card ice = p.Play.FirstOrDefault(c => c.Def != null && c.Def.Code == "38010" && c.Counters > 0 && !IsTextBlanked(c));
                if (ice == null) continue;
                using (As(p)) W65Iceman(ice, minion);
                if (!Minions.Contains(minion)) return;
            }
        }

        public void W65Iceman(Card iceman, Card minion)
        {
            if (iceman == null || minion == null || iceman.Counters <= 0) return;
            if (IsTextBlanked(iceman)) return;
            if (!Minions.Contains(minion)) return;
            var p = new ChoicePrompt
            {
                Title = "아이스맨",
                Message = $"{Josa.Iga(minion.Name)} 등장했습니다. 빙결 카운터 1개를 제거해 기절시킬까요?",
                PreviewCode = "38010",
                CancelLabel = "넘어간다"
            };
            p.Add("사용한다 — 기절");
            if (Choose(p) != 0) return;
            iceman.Counters--;
            AddStatus(minion, Status.Stunned, "기절");
            Say($"아이스맨: {Josa.Eul(minion.Name)} 기절 상태로 만듭니다. (남은 빙결 카운터 {iceman.Counters})");
            Ui.Refresh();
        }

        /// <summary>38011 카르마 — [[정예]]가 아닌 하수인을 [[지배됨]] 동료로.</summary>
        public void W65Karma(Card karma)
        {
            if (IsTextBlanked(karma)) return;
            var pool = Minions.Where(m => m.Def != null && !HasTrait(m, "Elite")).ToList();
            if (pool.Count == 0)
            {
                Say("카르마: 조종할 하수인이 없습니다.");
                return;
            }
            // 웨이브6 로그 검수 — 반응은 선택이다.
            var pKarma = new ChoicePrompt
            {
                Title = "카르마",
                Message = "[[정예]]가 아닌 하수인 하나를 조종할까요?",
                PreviewCode = "38011",
                CancelLabel = "넘어간다"
            };
            pKarma.Add("조종한다");
            if (Choose(pKarma) != 0) return;
            Card minion = pool.Count == 1 ? pool[0] : PickCharacter("카르마 — 조종할 하수인", pool);
            if (minion == null) return;
            Card ally = W63ConvertMinionToAlly(minion, "카르마");
            if (ally == null) return;
            ally.Def.AtkConseq = 2;
            ally.Def.ThwConseq = 2;
            // v3.14.1 — 카르마가 플레이를 떠나면 이 동료를 하수인으로 되돌린다.
            W65KarmaCard = karma;
            W65KarmaControlled = ally;
            W65KarmaOwner = Active;
            Say($"카르마: {Josa.Eul(ally.Name)} 조종합니다. (본문 없음 · 저지 {ally.Def.Thw} · 결과 피해 2)");
            RefreshGrantedTraits();
            Ui.Refresh();
        }

        /// <summary>38019 X-유전자 — [wild] 자원 1개(아이덴티티 고유 이벤트용).</summary>
        public bool W65XGeneResource(Card gene, List<ResourceOption> opts)
        {
            if (gene == null || gene.Exhausted || opts == null) return false;
            if (IsTextBlanked(gene)) return false;
            // 구간35 E1·E2 — 옵션 제시만 한다. 소진은 ApplyPayment에서, 뮤턴트 검사는
            //  플레이 조건(RequiredPlayTrait)이라 자원 능력에는 걸지 않는다(히어로 면 사용 가능).
            opts.Add(new ResourceOption { Id = "w65gene:" + gene.Uid, Label = "X-유전자 ([wild] 1 · 소진)", Type = "wild", Value = 1, Source = "w65gene", Card = gene });
            return true;
        }

        // ══════════════════════════════════════════════════════ 방어 보정 · 공격 난입

        /// <summary>방어 보정 난입 — 타고난 민첩함 · 유도 스킬 · 오늘은 안 돼!.</summary>
        public void W65AddDefenseOffers(List<ReactionOffer> offers, int[] box)
        {
            if (offers == null || box == null) return;

            // 37008 타고난 민첩함 — 전하 1개를 놓고, 있는 카운터만큼 방어 +N.
            offers.Add(new ReactionOffer
            {
                Name = "타고난 민첩함",
                Label = "전하 +1 · 방어 +(카운터 수)",
                Detail = "타고난 민첩함 (손패)",
                Code = "37008",
                Title = "타고난 민첩함",
                MessageOf = () => $"갬빗에 전하 카운터를 놓고 방어 +{W65ChargeCount + 1}을 얻을까요? (방어력 {box[0]})",
                Available = () =>
                {
                    if (GameEnded || !IsGambit || Form != Form.Hero) return false;
                    Card c = HandLikeCards().FirstOrDefault(x => x.Def != null && x.Def.Code == "37008");
                    return c != null && CanAfford(ComputeCost(c.Def));
                },
                Use = () =>
                {
                    Card c = HandLikeCards().FirstOrDefault(x => x.Def != null && x.Def.Code == "37008");
                    if (c == null) return false;
                    int cost = ComputeCost(c.Def);
                    bool paid;
                    using (RecordDefensePaymentAs("타고난 민첩함"))   // 큰 변경 — 간접 전환 시 결제·카드 복원
                        paid = PayThenDiscard(c, "타고난 민첩함", cost);
                    if (!paid) return false;
                    W65AddCharge(1, "타고난 민첩함");
                    Card gambitId = Identity;
                    RecordDefenseRestore("타고난 민첩함 전하", () =>
                    {
                        if (gambitId != null && gambitId.Counters > 0) gambitId.Counters--;
                    });
                    int bonus = W65ChargeCount;
                    box[0] += bonus;
                    Say($"타고난 민첩함: 방어 +{bonus} (총 {box[0]})");
                    return true;
                }
            });

            // 38014 유도 스킬 — 유도 카운터 1개 → 그 공격에 대해 적 공격 -2.
            offers.Add(new ReactionOffer
            {
                Name = "유도 스킬",
                Label = "공격하는 적 공격 -2",
                Detail = "유도 스킬 (플레이 영역)",
                Code = "38014",
                Title = "유도 스킬",
                MessageOf = () => $"유도 카운터 1개를 제거해 그 공격의 피해를 2 줄일까요? (방어력 {box[0]})",
                Available = () => !GameEnded && Form == Form.Hero &&
                    Play.Any(c => c.Def != null && c.Def.Code == "38014" && c.Counters > 0 && !IsTextBlanked(c)),
                Use = () =>
                {
                    Card j = Play.FirstOrDefault(c => c.Def != null && c.Def.Code == "38014" && c.Counters > 0 && !IsTextBlanked(c));
                    if (j == null) return false;
                    j.Counters--;
                    box[0] += 2;   // 공격 -2 = 이번 공격 피해 -2
                    Say($"유도 스킬: 그 공격의 공격 -2 → 피해 2 감소 (유도 카운터 {j.Counters})");
                    if (j.Counters <= 0) DiscardFromPlay(j, "유도 카운터 소진");
                    // 큰 변경 — 간접 전환 시 유도 카운터 복원(버려졌으면 플레이로 복귀).
                    PlayerState judoOwner = Active;
                    RecordDefenseRestore("유도 스킬", () =>
                    {
                        if (judoOwner.Discard.Remove(j))
                        {
                            j.Zone = Zone.Play;
                            judoOwner.Play.Add(j);
                        }
                        j.Counters++;
                    });
                    return true;
                }
            });

            // 38016 오늘은 안 돼! — 방어 +2, 피해 0이면 위협 2 제거.
            offers.Add(new ReactionOffer
            {
                Name = "오늘은 안 돼!",
                Label = "방어 +2 (피해 0이면 위협 2)",
                Detail = "오늘은 안 돼! (손패)",
                Code = "38016",
                Title = "오늘은 안 돼!",
                MessageOf = () => $"방어 +2를 얻을까요? (방어력 {box[0]} → {box[0] + 2})",
                Available = () =>
                {
                    if (GameEnded || Form != Form.Hero) return false;
                    Card c = HandLikeCards().FirstOrDefault(x => x.Def != null && (x.Def.Code == "38016" || x.Def.Code == "52015"));   // Wave 9 — 재판 52015
                    return c != null && CanAfford(ComputeCost(c.Def));
                },
                Use = () =>
                {
                    Card c = HandLikeCards().FirstOrDefault(x => x.Def != null && (x.Def.Code == "38016" || x.Def.Code == "52015"));   // Wave 9 — 재판 52015
                    if (c == null) return false;
                    int cost = ComputeCost(c.Def);
                    bool paid;
                    using (RecordDefensePaymentAs("오늘은 안 돼!"))   // 큰 변경 — 간접 전환 시 결제·카드 복원
                        paid = PayThenDiscard(c, "오늘은 안 돼!", cost);
                    if (!paid) return false;
                    box[0] += 2;
                    Active.W65NotToday = true;
                    PlayerState notTodayOwner = Active;
                    RecordDefenseRestore("오늘은 안 돼! 후속", () => { notTodayOwner.W65NotToday = false; });
                    Say($"오늘은 안 돼!: 방어 +2 (총 {box[0]})");
                    return true;
                }
            });
        }

        /// <summary>방어가 끝난 뒤 — 오늘은 안 돼!의 '피해를 받지 않았다면 위협 2'.</summary>
        public void W65AfterDefenseResolved(Card attacker, int real)
        {
            if (GameEnded || !Active.W65NotToday) return;
            Active.W65NotToday = false;
            if (real > 0) return;
            Card scheme = PickSchemeForThreatRemoval(2);
            if (scheme == null) return;
            Say($"오늘은 안 돼!: 피해를 받지 않아 '{scheme.Name}'에서 위협 2 제거");
            RemoveThreat(scheme, 2, "오늘은 안 돼!");
            Ui.Refresh();
        }

        /// <summary>공격 난입 — 갬빗의 스태프 · 방탄 미녀.</summary>
        public List<ReactionOffer> W65AttackInterruptOffers(int[] box, Card attacker)
        {
            var list = new List<ReactionOffer>();
            if (box == null || attacker == null) return list;

            // 37004 갬빗의 스태프 — 소진 → 공격한 적에게 피해 1.
            list.Add(new ReactionOffer
            {
                Name = "갬빗의 스태프",
                Label = "공격한 적에게 피해 1",
                Detail = "갬빗의 스태프 (플레이 영역)",
                Code = "37004",
                Title = "갬빗의 스태프",
                MessageOf = () => $"{Josa.Iga(attacker.Name)} 공격합니다. 스태프를 소진해 피해 1점을 줄까요?",
                // 웨이브6 검수 — "적이 공격할 때"라 다른 플레이어가 공격받아도 갬빗이 쓸 수 있다.
                Available = () => !GameEnded && Players.Any(pl => !pl.Defeated && pl.HeroDef != null &&
                    pl.HeroDef.Code == "37001a" && pl.Form == Form.Hero &&
                    pl.Play.Any(c => c.Def != null && c.Def.Code == "37004" && !c.Exhausted && !IsTextBlanked(c))),
                Use = () =>
                {
                    Card staff = Players.Where(pl => !pl.Defeated && pl.HeroDef != null && pl.HeroDef.Code == "37001a" && pl.Form == Form.Hero)
                        .SelectMany(pl => pl.Play).FirstOrDefault(c => c.Def != null && c.Def.Code == "37004" && !c.Exhausted && !IsTextBlanked(c));
                    if (staff == null) return false;
                    staff.Exhausted = true;
                    Say($"갬빗의 스태프: {attacker.Name}에게 피해 1점");
                    Ui.Animate(AnimKind.HeroStrike, attacker.Uid, "1");
                    DealDamage(attacker, 1, false, "갬빗의 스태프", true);
                    return true;
                }
            });

            // 38008 방탄 미녀 — 접촉이 붙은 적이 공격하면 피해 전부 방지 + 강인함.
            list.Add(new ReactionOffer
            {
                Name = "방탄 미녀",
                Label = "공격 피해 전부 방지 + 강인함",
                Detail = "방탄 미녀 (손패)",
                Code = "38008",
                Title = "방탄 미녀",
                MessageOf = () => $"접촉이 붙은 적이 공격합니다. 피해 {box[0]}점을 모두 막고 강인함을 얻을까요?",
                Available = () =>
                {
                    if (GameEnded || !IsRogue || Form != Form.Hero) return false;
                    if (W65TouchedHost == null || W65TouchedHost != attacker) return false;
                    Card c = HandLikeCards().FirstOrDefault(x => x.Def != null && x.Def.Code == "38008");
                    return c != null && CanAfford(ComputeCost(c.Def));
                },
                Use = () =>
                {
                    Card c = HandLikeCards().FirstOrDefault(x => x.Def != null && x.Def.Code == "38008");
                    if (c == null) return false;
                    int cost = ComputeCost(c.Def);
                    if (!PayThenDiscard(c, "방탄 미녀", cost)) return false;
                    box[0] = 0;
                    // 구간35 E4 — 부스트 공개 뒤 아이콘이 다시 더해지지 않게 공격 전체 방지.
                    PreventCurrentAttackDamage(attacker);
                    AddStatus(Identity, Status.Tough, "강인함");
                    Say("방탄 미녀: 이 공격의 피해를 모두 방지하고 강인함 상태가 됩니다.");
                    Ui.Animate(AnimKind.Banner, null, "방탄 미녀!");
                    return true;
                }
            });

            return list;
        }

        // ══════════════════════════════════════════════════════ 조우 — 갬빗 네메시스

        /// <summary>37029 암살 시도 — 암살자 하수인이 모두 활성화, 없으면 1장 찾아 공개.</summary>
        public void W65AssassinationAttempt()
        {
            var assassins = Minions.Where(m => HasTrait(m, "Assassin")).ToList();
            if (assassins.Count == 0)
            {
                Say("암살 시도: 플레이 영역에 [[암살자]] 하수인이 없어 조우 덱에서 찾습니다.");
                Card found = W65FindEncounter(c => HasTrait(c, "Assassin"), shuffle: true);   // v3.15.18 — 37029 탐색(RRG p.39)
                if (found == null)
                {
                    // 구간35 P1 — 원문에 쇄도가 없어 아무 효과 없이 끝난다.
                    Say("암살 시도: [[암살자]] 하수인을 찾지 못했습니다.");
                    return;
                }
                // v3.15.18 — 공개 유사 경로(F, RRG v1.8 p.38 REVEAL): 카드 본문이 "공개"라
                //   직접 ResolveEncounter()로 여는 공개에도 스코프를 열어, 이 공개의 반응이
                //   공개 1~4단계가 끝날 때까지 대기하게 한다. 이미 공개 중이면 중첩돼
                //   바깥 공개가 끝날 때 함께 플러시된다.
                BeginRevealScope();
                try { ResolveEncounter(found); }
                finally { EndRevealScope(); }
                return;
            }
            foreach (Card m in assassins.ToList())
            {
                if (GameEnded) break;
                if (!Minions.Contains(m)) continue;
                Say($"암살 시도: {Josa.Iga(m.Name)} 당신을 공격합니다.");
                // 웨이브6 검수 — 일상 형태여도 공격하고, 소진 상태와 무관한 카드 효과 공격이다.
                MinionAttack(m, activation: false, forceAttack: true);
            }
            Ui.Refresh();
        }

        // ══════════════════════════════════════════════════════ 조우 — 엑소더스 모듈러

        /// <summary>37032 엑소더스 — 공개될 때 사이오닉 방패를 찾아 장착.</summary>
        public void W65ExodusEnter(Card exodus)
        {
            Card shield = W65FindEncounter(c => c.Def != null && c.Def.Code == "37034", shuffle: true);
            if (shield == null)
            {
                Say("엑소더스: 사이오닉 방패를 찾지 못했습니다.");
                return;
            }
            W65AttachToMinion(shield, exodus, "엑소더스");
        }

        /// <summary>37033 아발론의 전령 — 격파될 때 엑소더스를 찾아 공개.</summary>
        public void W65HeraldDefeated()
        {
            Card exodus = W65FindEncounter(c => c.Def != null && c.Def.Code == "37032", shuffle: true);
            if (exodus == null)
            {
                Say("아발론의 전령: 엑소더스를 찾지 못했습니다.");
                return;
            }
            Say("아발론의 전령: 엑소더스를 찾아 공개합니다.");
            // v3.15.18 — 공개 유사 경로(F, RRG v1.8 p.38 REVEAL): 카드 본문이 "공개"라
            //   직접 ResolveEncounter()로 여는 공개에도 스코프를 열어, 이 공개의 반응이
            //   공개 1~4단계가 끝날 때까지 대기하게 한다. 이미 공개 중이면 중첩돼
            //   바깥 공개가 끝날 때 함께 플러시된다.
            BeginRevealScope();
            try { ResolveEncounter(exodus); }
            finally { EndRevealScope(); }
            Ui.Refresh();
        }

        /// <summary>37034 사이오닉 방패 — 하수인에게 장착, 없으면 쇄도.</summary>
        public void W65AttachPsionicShield(Card shield)
        {
            var pool = Minions.ToList();   // 구간35 P6 — 겹쳐 장착 가능(원문에 중첩 금지 없음)
            if (pool.Count == 0)
            {
                Say("사이오닉 방패: 장착할 하수인이 없어 쇄도를 얻습니다.");
                ToEncounterDiscard(shield);
                Surge("사이오닉 방패");
                return;
            }
            Card m = pool.Count == 1 ? pool[0] : PickCharacter("사이오닉 방패 — 장착할 하수인", pool, true);
            if (m == null) { ToEncounterDiscard(shield); return; }
            W65AttachToMinion(shield, m, "사이오닉 방패");
        }

        /// <summary>
        /// 37034 사이오닉 방패 이탈 대신 훅(근사 정리 항목10) — 강제 난입:
        /// 장착된 하수인이 플레이 영역을 떠나려 할 때(격파·버리기·섞기·제거·
        /// 뒷면 조우행 등 경로 무관) 대신 피해를 모두 치료하고 이 장착물을 버린다.
        /// 반환 true = 이탈이 취소됐으니 호출부는 이탈 처리를 중단해야 한다.
        /// 겹쳐 장착돼 있으면 한 번의 이탈에 1장만 소모된다(대체 뒤에는 더 이상
        /// 떠나려 하지 않으므로). 본문이 무효인 방패는 발동하지 않는다.
        /// 호출부가 이미 Minions에서 뺀 뒤 부른 경우(후드 핸들러 등)에는
        /// 하수인을 Minions로 되돌린다. 임무 지역 하수인은 그 자리에 남는다.
        /// </summary>
        public bool W65PsionicShieldSave(Card minion)
        {
            if (minion == null || minion.Def == null) return false;
            bool inPlay = Minions.Contains(minion) || W83MissionMinions.Contains(minion) ||
                (minion.Zone == Zone.Play && (minion.Def.Kind == CardType.Minion || minion.AsMinion));
            if (!inPlay) return false;
            Card shield = minion.Attachments.FirstOrDefault(a => a.Def != null && a.Def.Code == "37034" && !IsTextBlanked(a));
            if (shield == null) return false;
            Say($"사이오닉 방패: {minion.Name}의 피해를 모두 치료하고 장착물을 버립니다.");
            minion.Damage = 0;
            minion.Attachments.Remove(shield);
            shield.Host = null;
            // 호출부가 먼저 Minions에서 뺐으면 되돌린다(임무 지역은 제외).
            if (!Minions.Contains(minion) && !W83MissionMinions.Contains(minion) &&
                (minion.Def.Kind == CardType.Minion || minion.AsMinion))
            {
                Minions.Add(minion);
                if (minion.EngagedWith == null) minion.EngagedWith = Active;
            }
            ToEncounterDiscard(shield);
            Ui.Animate(AnimKind.Banner, null, "사이오닉 방패!");
            Ui.Refresh();
            return true;
        }

        /// <summary>37035 어콜라이트의 광기 — 교전 중인 아콜라이트가 활성화, 없으면 쇄도.</summary>
        public void W65AcolyteFrenzy()
        {
            var engaged = Minions.Where(m => HasTrait(m, "Acolyte") && m.EngagedWith == Active).ToList();
            if (engaged.Count == 0)
            {
                Say("어콜라이트의 광기: 교전 중인 [[아콜라이트]]가 없어 쇄도를 얻습니다.");
                Surge("어콜라이트의 광기");
                return;
            }
            foreach (Card m in engaged.ToList())
            {
                if (GameEnded) break;
                if (!Minions.Contains(m)) continue;
                Say($"어콜라이트의 광기: {Josa.Iga(m.Name)} 활성화합니다.");
                MinionActivation(m);
            }
            Ui.Refresh();
        }

        // ══════════════════════════════════════════════════════ 조우 — 로그 네메시스

        /// <summary>38025 미스티크 — 교전한 뒤 현혹을 찾아 덱에 섞는다.</summary>
        public void W65MystiqueEngages(Card mystique = null)
        {
            // 웨이브6 로그 검수 — 탐색 범위에 따로 빼 둔 카드 포함, 덱은 교전한 플레이어의 것.
            Card misled = W65FindEncounter(c => c.Def != null && c.Def.Code == "38027", shuffle: true, includeSetAside: true);
            if (misled == null)
            {
                Say("미스티크: 현혹을 찾지 못했습니다.");
                return;
            }
            PlayerState owner = (mystique != null ? mystique.EngagedWith : null) ?? Active;
            using (As(owner))
            {
                misled.Zone = Zone.Deck;
                Deck.Add(misled);
                Shuffle(Deck);
            }
            Say("미스티크: 현혹을 당신의 덱에 섞어 넣습니다.");
            Ui.Refresh();
        }

        /// <summary>38026 미스티크의 계략 — 격파될 때 현혹을 덱에 섞는다.</summary>
        public void W65MystiqueSchemeDefeated()
        {
            Card misled = W65FindEncounter(c => c.Def != null && c.Def.Code == "38027", shuffle: true);
            if (misled == null)
            {
                Say("미스티크의 계략: 현혹을 찾지 못했습니다.");
                return;
            }
            // 웨이브6 로그 검수 — "당신의 덱"은 음모를 격파한 플레이어의 덱이다.
            PlayerState owner = LastSchemeDefeatCredit ?? Active;
            using (As(owner))
            {
                misled.Zone = Zone.Deck;
                Deck.Add(misled);
                Shuffle(Deck);
            }
            Say("미스티크의 계략: 현혹을 당신의 덱에 섞어 넣습니다.");
            Ui.Refresh();
        }

        /// <summary>38027 속아 넘어감 — 덱으로 돌아가고 쇄도를 얻는다.</summary>
        public void W65Misled(Card misled)
        {
            EncounterDiscard.Remove(misled);
            misled.Zone = Zone.Deck;
            Deck.Add(misled);
            Shuffle(Deck);
            Say("현혹: 이 카드를 당신의 덱에 섞어 넣고 쇄도를 얻습니다.");
            Surge("현혹");
            Ui.Refresh();
        }

        // ══════════════════════════════════════════════════════ 조우 — 레이버 모듈러

        /// <summary>레이버 하수인 등장 뒤 팀워크 — 같은 특성의 다른 하수인이 있으면 활성화.</summary>
        public void W65Teamwork(Card minion)
        {
            if (minion == null || GameEnded) return;
            if (IsW6Box) return;   // 뮤턴트 제네시스 시나리오에서는 공용 협동 처리가 맡는다(이중 활성화 방지)
            // 웨이브6 로그 검수 — 팀워크: 등장한 하수인이 아니라, 같은 플레이어와 교전 중인
            //  다른 [[레이버]] 하수인들이 그 플레이어에게 활성화한다.
            PlayerState owner = minion.EngagedWith ?? Active;
            var mates = Minions.Where(m => m != minion && HasTrait(m, "Reaver") && m.EngagedWith == owner).ToList();
            foreach (Card m in mates)
            {
                if (GameEnded || !Minions.Contains(m)) continue;   // 소진해도 팀워크 활성화는 한다(2026-12-24 결정)
                Say($"팀워크: {Josa.Iga(m.Name)} 활성화합니다.");
                using (As(owner)) MinionActivation(m);
            }
            Ui.Refresh();
        }

        /// <summary>38029 도널드 피어스 — 교전한 뒤 버린 더미의 레이버 하수인을 공개.</summary>
        public void W65DonaldPierce()
        {
            Card found = EncounterDiscard.LastOrDefault(c => c.Def != null && c.Def.Kind == CardType.Minion &&
                                                             HasTrait(c, "Reaver"));
            if (found == null)
            {
                Say("도널드 피어스: 버린 카드 더미에 [[레이버]] 하수인이 없습니다.");
                return;
            }
            EncounterDiscard.Remove(found);
            Say($"도널드 피어스: 버린 카드 더미에서 {Josa.QEul(found.Name)} 공개합니다.");
            // v3.15.18 — 공개 유사 경로(F, RRG v1.8 p.38 REVEAL): 카드 본문이 "공개"라
            //   직접 ResolveEncounter()로 여는 공개에도 스코프를 열어, 이 공개의 반응이
            //   공개 1~4단계가 끝날 때까지 대기하게 한다. 이미 공개 중이면 중첩돼
            //   바깥 공개가 끝날 때 함께 플러시된다.
            BeginRevealScope();
            try { ResolveEncounter(found); }
            finally { EndRevealScope(); }
            Ui.Refresh();
        }

        /// <summary>38030 스컬버스터 — 교전한 뒤 교전 중인 레이버 수만큼 메인 음모 위협.</summary>
        public void W65Skullbuster()
        {
            // 웨이브6 로그 검수 — 교전 상대 플레이어 기준(Active 고정 아님).
            PlayerState owner = null;
            Card self = Minions.FirstOrDefault(m => m.Def != null && m.Def.Code == "38030");
            if (self != null) owner = self.EngagedWith;
            if (owner == null) owner = Active;
            int n = Minions.Count(m => HasTrait(m, "Reaver") && m.EngagedWith == owner);
            if (n <= 0 || MainScheme == null) return;
            Say($"스컬버스터: 교전 중인 [[레이버]] {n}명 → 메인 음모에 위협 {n}");
            PlaceThreat(MainScheme, n, "스컬버스터");
            Ui.Refresh();
        }

        /// <summary>38031 본브레이커 — 교전한 뒤 교전 중인 레이버 수만큼 간접 피해.</summary>
        public void W65Bonebreaker()
        {
            Card self = Minions.FirstOrDefault(m => m.Def != null && m.Def.Code == "38031");
            PlayerState owner = (self != null ? self.EngagedWith : null) ?? Active;
            int n = Minions.Count(m => HasTrait(m, "Reaver") && m.EngagedWith == owner);
            if (n <= 0) return;
            Say($"본브레이커: 교전 중인 [[레이버]] {n}명 → 간접 피해 {n}");
            using (As(owner)) AssignDamage(n, "본브레이커");
            Ui.Refresh();
        }

        /// <summary>38032 · 38033 — 공개될 때 사이버네틱 강화를 찾아 장착.</summary>
        public void W65ReaverCybernetics(Card minion)
        {
            if (minion == null) return;
            Card enh = W65FindEncounter(c => c.Def != null && c.Def.Code == "38035", shuffle: true);
            if (enh == null)
            {
                Say("사이버네틱 강화: 장착물을 찾지 못했습니다.");
                return;
            }
            W65AttachToMinion(enh, minion, minion.Name);
        }

        /// <summary>38034 리버즈 — 격파될 때 레이버 하수인이 나올 때까지 조우 덱을 버린다.</summary>
        public void W65TheReaversDefeated()
        {
            // 전수 검사 — 가드 30까지 재셔플해 다시 뒤지던 것을 공용
            // DiscardEncounterUntil(지금 덱 한 바퀴)로 교체한다.
            Card found = DiscardEncounterUntil(
                c => c.Def.Kind == CardType.Minion && HasTrait(c, "Reaver"), "리버즈");
            if (found == null)
            {
                Say("리버즈: [[레이버]] 하수인을 찾지 못했습니다.");
                return;
            }
            Say($"리버즈: {Josa.QEul(found.Name)} 공개합니다.");
            // v3.15.18 — 공개 유사 경로(F, RRG v1.8 p.38 REVEAL): 카드 본문이 "공개"라
            //   직접 ResolveEncounter()로 여는 공개에도 스코프를 열어, 이 공개의 반응이
            //   공개 1~4단계가 끝날 때까지 대기하게 한다. 이미 공개 중이면 중첩돼
            //   바깥 공개가 끝날 때 함께 플러시된다.
            BeginRevealScope();
            try { ResolveEncounter(found); }
            finally { EndRevealScope(); }
            Ui.Refresh();
        }

        /// <summary>38035 사이버네틱 강화 — 장착된 하수인은 피해를 받지 않는다.</summary>
        public bool W65DamageImmune(Card target)
        {
            if (target == null) return false;
            return target.Attachments.Any(a => a.Def != null && a.Def.Code == "38035" && !IsTextBlanked(a));
        }

        // ══════════════════════════════════════════════════════ 공용 조회 · 부여

        /// <summary>조우 덱·버린 더미에서 조건에 맞는 카드를 찾아 낸다.</summary>
        private Card W65FindEncounter(Func<Card, bool> match, bool shuffle = false, bool includeSetAside = false)
        {
            Card found = EncounterDeck.FirstOrDefault(match);
            if (found == null) found = EncounterDiscard.FirstOrDefault(match);
            if (found == null && includeSetAside) found = SetAside.FirstOrDefault(match);
            if (found == null)
            {
                if (shuffle) Shuffle(EncounterDeck);
                return null;
            }
            EncounterDeck.Remove(found);
            EncounterDiscard.Remove(found);
            SetAside.Remove(found);
            found.Zone = Zone.EncounterDeck;
            if (shuffle) Shuffle(EncounterDeck);
            return found;
        }

        /// <summary>조우 장착물을 하수인에게 붙인다.</summary>
        private void W65AttachToMinion(Card attachment, Card minion, string reason)
        {
            if (attachment == null || minion == null) return;
            attachment.Zone = Zone.Play;
            attachment.Host = minion;
            if (!minion.Attachments.Contains(attachment)) minion.Attachments.Add(attachment);
            Say($"{reason}: {Josa.QEul(attachment.Name)} '{minion.Name}'에게 장착합니다.");
            Ui.Refresh();
        }

        // ══════════════════════════════════════════════════════ 재판 카드 · 공용 효과

        /// <summary>37014 기습(재판) — 피해 4, 격파하면 위협 2 제거.</summary>
        public void W65StealthStrike()
        {
            Card target = PickEnemy("기습 — 대상");
            if (target == null) return;
            int stage = VillainStage;
            Ui.Animate(AnimKind.HeroStrike, target.Uid, "4");
            StrikeAndRetaliate(Identity, target, 4, "기습", false);
            bool defeated = (target.Def != null && target.Def.Kind == CardType.Minion && !Minions.Contains(target)) ||
                            (target == Villain && VillainStage != stage);
            if (defeated && !GameEnded)
            {
                Card sch = PickSchemeForThreatRemoval(2);
                if (sch != null) RemoveThreat(sch, 2, "기습");
            }
            Ui.Refresh();
        }

        /// <summary>37017 프로페서 X(재판) — 혼란·기절·준비 중 하나.</summary>
        public void W65ProfessorX(Card professor)
        {
            if (professor != null) professor.Counters = 1;   // 웨이브6 검수 — 라운드 끝에 버린다
            if (professor != null && IsTextBlanked(professor)) return;
            var p = new ChoicePrompt
            {
                Title = "프로페서 X",
                Message = "하나를 정합니다.",
                PreviewCode = "37017",
                Cancelable = false
            };
            p.Add("빌런을 혼란 상태로");
            p.Add("하수인 하나를 기절 상태로");
            p.Add("[[엑스맨]] 캐릭터 하나를 준비");
            int pick = Choose(p);
            if (pick < 0 || pick > 2) pick = 0;   // 2026-12-26 — 강제 반응 취소 누수 가드(빌런 혼란)
            if (pick == 0 && Villain != null)
            {
                AddStatus(Villain, Status.Confused, "혼란");
                Say("프로페서 X: 빌런을 혼란 상태로 만듭니다.");
            }
            else if (pick == 1)
            {
                Card m = Minions.Count == 0 ? null : PickEnemy("프로페서 X — 기절", false, true, true);
                if (m != null)
                {
                    AddStatus(m, Status.Stunned, "기절");
                    Say($"프로페서 X: {Josa.Eul(m.Name)} 기절 상태로 만듭니다.");
                }
            }
            else if (pick == 2)
            {
                // 웨이브6 검수 — 본판(32019)과 동일하게 전 플레이어 [[엑스맨]] 캐릭터, 준비 금지 존중.
                var pool = new List<Card>();
                foreach (PlayerState pl in Players)
                {
                    // 구간35 P9 — 이미 준비된 캐릭터는 후보에서 제외.
                    if (pl.Identity != null && pl.Identity.Exhausted && HasTrait(pl.Identity, "X-Men")) pool.Add(pl.Identity);
                    pool.AddRange(pl.Play.Where(c => c.Def != null && c.Def.Kind == CardType.Ally && c.Exhausted && HasTrait(c, "X-Men")));
                }
                Card c = pool.Count == 0 ? null : pool.Count == 1 ? pool[0] : PickCharacter("프로페서 X — 준비시킬 캐릭터", pool);
                if (c != null) { TryReady(c, "프로페서 X"); Say($"프로페서 X: {Josa.Eul(c.Name)} 준비시킵니다."); }
            }
            Ui.Refresh();
        }

        /// <summary>37018 엑스맨션(재판) — 일상 행동: 소진 → 피해 1 치료.</summary>
        public void W65XMansion(Card mansion)
        {
            if (mansion == null || mansion.Exhausted || IsTextBlanked(mansion)) return;
            // 웨이브6 검수 — 본판(32049)과 동일: 일상 형태가 [[뮤턴트]]인 플레이어만 발동.
            bool allowed = Form == Form.AlterEgo && HasTrait(Identity, "Mutant");
            if (!allowed)
            {
                Say("엑스맨션: 일상 형태가 [[뮤턴트]] 특성을 가진 플레이어만 발동할 수 있습니다.");
                Ui.Sound(SoundKind.Deny);
                return;
            }
            var pool = new List<Card>();
            foreach (PlayerState pl in Players)
            {
                if (pl.Identity != null && pl.Identity.Damage > 0 &&
                    (HasTrait(pl.Identity, "Mutant") || HasTrait(pl.Identity, "X-Men") ||
                     (pl.AlterDef != null && TraitsContain(pl.AlterDef.Traits ?? "", "Mutant")))) pool.Add(pl.Identity);
                pool.AddRange(pl.Play.Where(c => c.Def != null && c.Def.Kind == CardType.Ally && c.Damage > 0 &&
                    (HasTrait(c, "Mutant") || HasTrait(c, "X-Men"))));
            }
            if (pool.Count == 0) { Say("엑스맨션: 치료할 피해가 있는 [[뮤턴트]]·[[엑스맨]] 캐릭터가 없습니다."); return; }
            Card target = pool.Count == 1 ? pool[0] : PickCharacter("엑스맨션 — 치료할 캐릭터", pool);
            if (target == null) return;
            mansion.Exhausted = true;
            Heal(target, 1);
            Say($"엑스맨션: {target.Name}의 피해 1점을 치료합니다.");
            Ui.Refresh();
        }

        /// <summary>37020 치고 빠지기(재판) — 피해 2 + 위협 2.
        /// 정리2 묶음1 C3 — Hero Action (attack/thwart)이라 원본 18020과 통일한다:
        /// 공격 대상이 없어도 위협 제거는 진행하고, 위협 제거는 저지 라벨이라
        /// 순찰·위기가 후보 선택부터 적용된다(전에는 후보에 메인 음모가 뜨고
        /// RemoveThreat에서 막혀 제거량이 사라졌다).</summary>
        public void W65HitAndRun()
        {
            Card target = PickEnemy("치고 빠지기 — 피해 2", true, true, false);
            if (target != null)
            {
                Ui.Animate(AnimKind.HeroStrike, target.Uid, "2");
                StrikeAndRetaliate(Identity, target, 2, "치고 빠지기", false);
            }
            if (GameEnded) return;
            Card scheme = PickSchemeForThreatRemoval(2, true);
            if (scheme != null)
            {
                Say($"치고 빠지기: '{scheme.Name}'에서 위협 2 제거");
                RemoveThreat(scheme, 2, "치고 빠지기", ThreatRemovalSource.HeroThwart);
            }
            Ui.Refresh();
        }

        /// <summary>37019 · 38020 미녀와 도둑 — 피해 4 + 위협 4.</summary>
        public void W65BeautyAndTheThief()
        {
            Card target = PickEnemy("미녀와 도둑 — 피해 4", true, true, false);
            if (target != null)
            {
                Ui.Animate(AnimKind.HeroStrike, target.Uid, "4");
                StrikeAndRetaliate(Identity, target, 4, "미녀와 도둑", false);
            }
            if (GameEnded) return;
            Card scheme = PickSchemeForThreatRemoval(4);
            if (scheme != null)
            {
                Say($"미녀와 도둑: '{scheme.Name}'에서 위협 4 제거");
                RemoveThreat(scheme, 4, "미녀와 도둑");
            }
            Ui.Refresh();
        }

        /// <summary>37025 길드 업무 — 레미 르보 소진 + [energy] → 게임에서 제거.</summary>
        public void W65RemoveObligation(Card obligation)
        {
            if (obligation == null) return;
            if (Form != Form.AlterEgo)
            {
                Say("길드 업무: 일상 행동입니다.");
                Ui.Sound(SoundKind.Deny);
                return;
            }
            if (Identity == null || Identity.Exhausted)
            {
                Say("길드 업무: 레미 르보가 이미 소진되었습니다.");
                Ui.Sound(SoundKind.Deny);
                return;
            }
            var opts = BuildPaymentOptions(null).Where(o => o.Type == "energy" || o.Type == "wild").ToList();
            if (opts.Count == 0)
            {
                Say("길드 업무: [energy] 자원이 없습니다.");
                Ui.Sound(SoundKind.Bad);
                return;
            }
            var req = new PaymentRequest
            {
                Title = "길드 업무",
                CardKo = "길드 업무",
                Card = HeroDef,
                Message = "[energy] 자원 1개를 소비해 길드 업무를 게임에서 제거합니다.",
                Cost = 1
            };
            req.Options.AddRange(opts);
            PaymentResult pay = Ui.Pay(req);
            if (pay == null || pay.Cancelled)
            {
                Say("길드 업무: 취소합니다.");
                return;
            }
            ApplyPayment(pay, 1);
            Identity.Exhausted = true;
            EncounterDiscard.Remove(obligation);
            ResetCard(obligation);
            obligation.Zone = Zone.Removed;
            Say("길드 업무: 게임에서 제거합니다.");
            Ui.Animate(AnimKind.Banner, null, "길드 업무 해결");
            Ui.Refresh();
        }

        /// <summary>37035 ★부스트 — 기절 및 혼란.</summary>
        public void W65StunAndConfuse()
        {
            Say("어콜라이트의 광기: 당신은 기절 및 혼란 상태가 됩니다.");
            if (Identity == null) return;
            AddStatus(Identity, Status.Stunned, "기절");
            AddStatus(Identity, Status.Confused, "혼란");
            Ui.Refresh();
        }

        /// <summary>38035 사이버네틱 강화 — 하수인에게 장착, 없으면 쇄도.</summary>
        public void W65AttachCybernetics(Card attachment)
        {
            var pool = Minions.ToList();   // 웨이브6 로그 검수 — 같은 하수인에게 겹쳐 장착할 수 있다
            if (pool.Count == 0)
            {
                Say("사이버네틱 강화: 장착할 하수인이 없어 쇄도를 얻습니다.");
                ToEncounterDiscard(attachment);
                Surge("사이버네틱 강화");
                return;
            }
            Card m = pool.Count == 1 ? pool[0] : PickCharacter("사이버네틱 강화 — 장착할 하수인", pool, true);
            if (m == null) { ToEncounterDiscard(attachment); return; }
            W65AttachToMinion(attachment, m, "사이버네틱 강화");
        }

        /// <summary>이벤트 비용으로 카드를 쓴 뒤 — 분자 가속 · 정의에 대한 열정 · 방어 에너지.</summary>
        public void W65AfterEventPayment(Card eventCard, PaymentResult pay)
        {
            if (eventCard == null || pay == null || eventCard.Def == null) return;
            bool attack = HasTrait(eventCard, "Attack");
            bool thwart = HasTrait(eventCard, "Thwart");
            bool defense = HasTrait(eventCard, "Defense");
            foreach (ResourceOption o in pay.Used)
            {
                if (o.Source != "hand" || o.Card == null || o.Card.Def == null) continue;
                string code = o.Card.Def.Code;
                if ((code == "37016" || code == "34020") && thwart && !IsTextBlanked(o.Card))   // 구간33 본문 무효
                {
                    EventThreatBonus += 1;
                    Say("정의에 대한 열정: 이 [[저지]] 이벤트의 위협 제거 +1");
                }
                // 정리2 묶음2 C13 — 방어 에너지(32018·38017)는 W6OnEventPayment 공용.
                // 여기서 또 처리하면 일반 플레이 경로에서 두 번 뽑는다.
            }
            // 웨이브6 검수 — 요원 스킬(37013)은 기본 저지뿐 아니라 [[저지]] 이벤트로 저지할 때도 쓴다.
            if (thwart)   // 구간35 P8 — 히어로 제한 없음
            {
                Card op = Play.FirstOrDefault(c => c.Def != null && c.Def.Code == "37013" && c.Counters > 0 && !IsTextBlanked(c));
                if (op != null)
                {
                    var p = new ChoicePrompt { Title = "요원 스킬", Message = "요원 카운터 1개를 제거해 이 저지 이벤트가 위협을 1 더 제거하게 할까요?", PreviewCode = "37013", Mode = ChoiceMode.Interrupt, CancelLabel = "넘어간다" };
                    p.Add("사용한다 — 위협 +1");
                    if (Choose(p) == 0)
                    {
                        op.Counters--;
                        EventThreatBonus += 1;
                        Say($"요원 스킬: 이 저지 이벤트 위협 +1 (요원 카운터 {op.Counters})");
                        if (op.Counters <= 0) DiscardFromPlay(op, "요원 카운터 소진");
                    }
                }
            }
        }

        /// <summary>37015 무단 침입 — 위협 3 제거.</summary>
        public void W65BreakingAndEntering()
        {
            Card scheme = PickSchemeForThreatRemoval(3);
            if (scheme == null) return;
            Say($"무단 침입: '{scheme.Name}'에서 위협 3 제거");
            RemoveThreat(scheme, 3, "무단 침입");
            Ui.Refresh();
        }

        /// <summary>37021 뮤턴트 교육 · 37031 엑스맨의 가르침 — 버린 더미에서 최대 2장을 덱에 섞는다.</summary>
        public void W65MutantEducation(bool xmenAllies)
        {
            string name = xmenAllies ? "엑스맨의 가르침" : "뮤턴트 교육";
            for (int n = 0; n < 2; n++)
            {
                var pool = Discard.Where(c => c.Def != null && (xmenAllies
                    ? c.Def.Kind == CardType.Ally && HasTrait(c, "X-Men")
                    : DeckRules.IdentityOwner(c.Def.Code) != null)).ToList();
                if (pool.Count == 0) break;
                var p = new ChoicePrompt { Title = name, Message = $"덱에 섞을 카드를 고르세요. ({n}/2)", PreviewCode = xmenAllies ? "37031" : "37021", CancelLabel = "그만 고른다" };
                foreach (Card c in pool) p.Add(c.Name, c);
                int i = Choose(p);
                if (i < 0 || i >= pool.Count) break;
                Card pick = pool[i];
                Discard.Remove(pick);
                ResetCard(pick);
                pick.Zone = Zone.Deck;
                Deck.Add(pick);
                Say($"{name}: {Josa.QEul(pick.Name)} 덱에 섞습니다.");
            }
            Shuffle(Deck);
            if (Players.Any(pl => pl.Play.Any(c => c.Def != null &&
                (c.Def.Code == "32049" || c.Def.Code == "36025" || c.Def.Code == "37018"))))
            {
                Say($"{name}: 엑스맨션이 플레이 영역에 있어 카드 1장을 뽑습니다.");
                DrawToHand(1);
            }
            Ui.Refresh();
        }

        // ── 수치 부여

        private bool W65TouchedTextActive => W65TouchedCard != null && !IsTextBlanked(W65TouchedCard);

        public int W65HeroAtkBonus()
        {
            if (!IsRogue || !W65TouchedTextActive) return 0;
            return W65JacketInPlay && W65TouchedOnEnemy ? 1 : 0;
        }

        public int W65HeroThwBonus()
        {
            if (!IsRogue || !W65TouchedTextActive) return 0;
            return W65JacketInPlay && W65TouchedOnFriendly ? 1 : 0;
        }

        public int W65HeroRetaliateBonus()
        {
            if (!IsRogue || !W65TouchedTextActive) return 0;
            return W65TouchedOnVillain ? 1 : 0;
        }

        /// <summary>접촉이 동료에게 붙어 있으면 로그는 [[비행]]을 얻는다.</summary>
        public bool W65TouchedAerial()
        {
            return IsRogue && W65TouchedTextActive && W65TouchedOnAlly;
        }

        /// <summary>접촉이 히어로에게 붙어 있으면 로그는 완강을 얻는다.</summary>
        public bool W65IsStalwart(Card c)
        {
            return c != null && c == Identity && IsRogue && W65TouchedTextActive && W65TouchedOnHero;
        }

        /// <summary>접촉이 하수인에게 붙어 있으면 로그의 공격은 압살을 얻는다.</summary>
        public bool W65TouchedOverkill()
        {
            return IsRogue && Form == Form.Hero && W65TouchedTextActive && W65TouchedOnMinion;
        }

        // ── 라운드 · 단계 훅

        /// <summary>플레이어 단계 시작 — 접촉을 따로 빼 둔다(38001a 강제 반응).</summary>
        public void W65PlayerPhaseBegin()
        {
            if (!IsRogue || W65TouchedCard == null) return;
            if (W65TouchedCard.Host == null && W65TouchedCard.Zone == Zone.SetAside) return;
            W65SetAsideTouched("플레이어 단계 시작");
        }

        /// <summary>형태 전환 뒤 — 일상으로 가면 접촉을 따로 빼 둔다(38001b 속내).</summary>
        public void W65AfterFormChanged()
        {
            if (AlterDef == null || AlterDef.Code != "38001b") return;
            if (Form != Form.AlterEgo) return;
            if (W65TouchedCard == null) return;
            if (W65TouchedCard.Host == null && W65TouchedCard.Zone == Zone.SetAside) return;
            W65SetAsideTouched("속내");
        }

        /// <summary>라운드 종료 — 얻어 온 특성·1회 플래그를 되돌린다.</summary>
        public void W65RoundReset(PlayerState p)
        {
            if (p == null) return;
            p.W65ChargeUsed = false;
            p.W65SkinContactUsed = false;
            p.W65NotToday = false;
            if (p.W65CopiedTraits.Count > 0)
            {
                p.W65CopiedTraits.Clear();
                using (As(p)) RefreshGrantedTraits();
            }
        }
    }
}
