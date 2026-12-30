using System;
using System.Collections.Generic;
using System.Linq;

namespace MarvelChampionsPC.Engine
{
    /// <summary>
    /// v3.16.11 (Wave 8-4) — 주빌리 · 나이트크롤러 · 매그니토 카드별 효과.
    /// 공용 상태·수치 훅은 Wave84.cs, 등록은 Cards/Handlers/Wave84Handlers.cs.
    /// </summary>
    public sealed partial class Game
    {
        // ══════════════════════════════════════════════ 주빌리 — 이벤트 비용의 자원 종류

        /// <summary>
        /// 이벤트를 플레이한 뒤 — 47004 코트(저지) · 47005 선글라스(공격) · 47023 외출 금지.
        /// </summary>
        public void W84AfterCardPlayed(Card card, PaymentResult pay)
        {
            if (card == null || card.Def == null || GameEnded) return;
            if (card.Def.Kind != CardType.Event) return;
            int types = W84DistinctTypes(pay);
            // 47023 외출 금지 — 반응(선택): 주빌리 이벤트를 플레이한 뒤 게임에서 제거
            if (W84IsJubilee(Active))
            {
                Card obl = Play.FirstOrDefault(c => c.Def != null && c.Def.Code == "47023");
                if (obl != null && DeckRules.IdentityOwner(card.Def.Code) == "jubilee")
                {
                    var ask = new ChoicePrompt
                    {
                        Title = "외출 금지",
                        Message = "주빌리 이벤트를 플레이했습니다. 반응으로 이 의무를 게임에서 제거할까요?",
                        PreviewCode = "47023",
                        CancelLabel = "넘어간다"
                    };
                    ask.Add("반응 사용 — 게임에서 제거", obl, "반응");
                    if (Choose(ask) == 0)
                    {
                        Play.Remove(obl);
                        obl.Zone = Zone.Removed;
                        Say("외출 금지: 주빌리 이벤트를 플레이해 이 의무를 게임에서 제거합니다.");
                        Ui.Refresh();
                    }
                }
            }
            // 47014 매복 — (저지) 이벤트로 히어로가 저지한 뒤에도 반응 창이 열린다.
            if (HasTrait(card, "Thwart") && Form == Form.Hero && card.Def.Code != "47014")
            {
                bool cleared = W84HeroThwartClearedPending;
                W84HeroThwartClearedPending = false;
                W84AfterHeroThwart(null, cleared);
            }
            if (!W84IsJubilee(Active) || Form != Form.Hero || types <= 0) return;
            bool thwart = HasTrait(card, "Thwart");
            bool attack = HasTrait(card, "Attack");
            using (As(Active))
            {
                // 47004 주빌리의 코트
                Card coat = Play.FirstOrDefault(c => c.Def != null && c.Def.Code == "47004" && !c.Exhausted && !IsTextBlanked(c));
                if (thwart && coat != null)
                {
                    var p = new ChoicePrompt
                    {
                        Title = "주빌리의 코트",
                        Message = $"[[저지]] 이벤트를 서로 다른 자원 {types}종류로 지불했습니다. 코트를 소진해 음모에서 위협 {Josa.Eul(types)} 제거할까요?",
                        PreviewCode = "47004",
                        CancelLabel = "넘어간다"
                    };
                    p.Add("소진하고 위협 제거", coat, "히어로 반응");
                    if (Choose(p) == 0)
                    {
                        Card sch = PickSchemeForThreatRemoval(types);
                        if (sch != null)
                        {
                            coat.Exhausted = true;
                            // 결정8-2 — (thwart) 표기 없는 위협 제거는 비저지다.
                            RemoveThreat(sch, types, "주빌리의 코트", ThreatRemovalSource.Direct);
                        }
                    }
                }
                // 47005 주빌리의 선글라스
                Card glass = Play.FirstOrDefault(c => c.Def != null && c.Def.Code == "47005" && !c.Exhausted && !IsTextBlanked(c));
                if (attack && glass != null)
                {
                    var p = new ChoicePrompt
                    {
                        Title = "주빌리의 선글라스",
                        Message = $"[[공격]] 이벤트를 서로 다른 자원 {types}종류로 지불했습니다. 선글라스를 소진해 적에게 피해 {types}점을 줄까요?",
                        PreviewCode = "47005",
                        CancelLabel = "넘어간다"
                    };
                    p.Add("소진하고 피해", glass, "히어로 반응");
                    if (Choose(p) == 0)
                    {
                        Card target = PickEnemy("주빌리의 선글라스 — 피해 " + types);
                        if (target != null)
                        {
                            glass.Exhausted = true;
                            Say($"주빌리의 선글라스: {target.Name}에게 피해 {types}점");
                            StrikeAndRetaliate(Identity, target, types, "주빌리의 선글라스", false);
                        }
                    }
                }
                Ui.Refresh();
            }
        }

        /// <summary>47006 눈부신 섬광 — 지불한 자원 종류 수만큼 적을 정해 기절·혼란.</summary>
        public void W84BlindingFlash(PaymentResult pay)
        {
            int n = W84DistinctTypes(pay);
            if (n <= 0) { Say("눈부신 섬광: 서로 다른 자원 종류가 없어 적을 정할 수 없습니다."); return; }
            var used = new List<Card>();
            for (int i = 0; i < n; i++)
            {
                if (GameEnded) return;
                var cands = Enemies.Where(e => !used.Contains(e)).ToList();
                if (cands.Count == 0) break;
                Card target = cands.Count == 1 ? cands[0] : PickEnemy($"눈부신 섬광 — {i + 1}/{n}번째 적", exclude: used);   // 구간46 E9 — 서로 다른 적
                if (target == null) break;
                used.Add(target);
                AddStatus(target, Status.Stunned, "기절");
                AddStatus(target, Status.Confused, "혼란");
                Say($"눈부신 섬광: {Josa.Eul(target.Name)} 기절·혼란 상태로 만듭니다.");
            }
            Ui.Refresh();
        }

        /// <summary>47007 폭죽 — 피해 4, 서로 다른 자원 2종류로 지불했으면 기절.</summary>
        public void W84Firecracker(PaymentResult pay)
        {
            Card target = PickEnemy("폭죽 — 피해 4점을 줄 적");
            if (target == null) return;
            bool stun = W84DistinctTypes(pay) >= 2;
            Say($"폭죽: {target.Name}에게 피해 4점" + (stun ? " (기절)" : ""));
            Ui.Animate(AnimKind.HeroStrike, target.Uid, "4");
            Ui.Pause(220);
            StrikeAndRetaliate(Identity, target, 4, "폭죽", false);
            if (!GameEnded && stun && EnemyAsSameCharacter(target) != null) AddStatus(target, Status.Stunned, "기절");
            Ui.Refresh();
        }

        /// <summary>47008 빛의 섬광 — 위협 3, 서로 다른 자원 2종류면 혼란.</summary>
        public void W84FlashOfLight(PaymentResult pay)
        {
            Card scheme = PickSchemeForThreatRemoval(3, true);
            if (scheme == null) return;
            bool confuse = W84DistinctTypes(pay) >= 2;
            Say($"빛의 섬광: '{scheme.Name}'에서 위협 3 제거" + (confuse ? " (혼란)" : ""));
            RemoveThreat(scheme, 3, "빛의 섬광", ThreatRemovalSource.HeroThwart);
            if (!GameEnded && confuse)
            {
                Card target = PickEnemy("빛의 섬광 — 혼란 상태로 만들 적");
                if (target != null) AddStatus(target, Status.Confused, "혼란");
            }
            Ui.Refresh();
        }

        /// <summary>47009 대단원 — 피해 2 + 지불한 종류마다 적을 정해 피해 2.</summary>
        public void W84GrandeFinale(PaymentResult pay)
        {
            Card first = PickEnemy("대단원 — 피해 2점을 줄 적");
            if (first == null) return;
            Say($"대단원: {first.Name}에게 피해 2점");
            StrikeAndRetaliate(Identity, first, 2, "대단원", false);
            int n = W84DistinctTypes(pay);
            for (int i = 0; i < n; i++)
            {
                if (GameEnded) return;
                Card t = PickEnemy($"대단원 — {i + 1}/{n}번째 적 (피해 2)");
                if (t == null) break;
                Say($"대단원: {t.Name}에게 피해 2점");
                StrikeAndRetaliate(Identity, t, 2, "대단원", false);
            }
            Ui.Refresh();
        }

        /// <summary>47014 매복 — 히어로가 저지한 뒤 적에게 피해 4(마지막 위협을 제거했으면 7).</summary>
        public void W84AfterHeroThwart(Card scheme, bool removedLast)
        {
            W84HeroThwartClearedPending = false;
            if (GameEnded || Form != Form.Hero) return;
            var cands = HandLikeCards().Where(c => c.Def != null && c.Def.Code == "47014").ToList();
            if (cands.Count == 0) return;
            int dmg = removedLast ? 7 : 4;
            var p = new ChoicePrompt
            {
                Title = "매복",
                Message = $"저지한 뒤입니다. 매복을 써서 적 하나에게 피해 {dmg}점을 줄까요?",
                PreviewCode = "47014",
                CancelLabel = "넘어간다"
            };
            p.Add("사용한다 — 피해 " + dmg, cands[0], "히어로 반응");
            if (Choose(p) != 0) return;
            Card ev = cands[0];
            Card target = PickEnemy("매복 — 피해 " + dmg);
            if (target == null) return;
            int cost = ComputeCost(ev.Def);
            if (cost > 0) { if (!MtsPayAndDiscard(ev, "매복", cost)) return; }
            else if (Hand.Contains(ev)) { ConsumeOneShotDiscounts(ev); DiscardFromHand(ev, "매복"); }
            Say($"매복: {target.Name}에게 피해 {dmg}점");
            Ui.Animate(AnimKind.HeroStrike, target.Uid, dmg.ToString());
            Ui.Pause(200);
            StrikeAndRetaliate(Identity, target, dmg, "매복", false);
            Ui.Refresh();
        }

        /// <summary>47015 세 걸음 앞서 — 지불한 종류마다 음모를 정해 위협 2.</summary>
        public void W84ThreeStepsAhead(PaymentResult pay)
        {
            int n = W84DistinctTypes(pay);
            if (n <= 0) { Say("세 걸음 앞서: 서로 다른 자원 종류가 없습니다."); return; }
            for (int i = 0; i < n; i++)
            {
                if (GameEnded) return;
                Card sch = PickSchemeForThreatRemoval(2, true, n > 1 ? $"{i + 1}/{n}" : null);
                if (sch == null) break;
                Say($"세 걸음 앞서: '{sch.Name}'에서 위협 2 제거");
                RemoveThreat(sch, 2, "세 걸음 앞서", ThreatRemovalSource.HeroThwart);
            }
            Ui.Refresh();
        }

        /// <summary>47013 변장 — 변장과 아이덴티티를 소진해 위협 2 제거.</summary>
        public void W84DisguiseAction(Card up)
        {
            if (up == null || GameEnded) return;
            if (IsTextBlanked(up)) { Say(TextBlankBlock(up)); Ui.Sound(SoundKind.Deny); return; }
            if (up.Exhausted || Identity == null || Identity.Exhausted)
            {
                Say("변장: 변장과 아이덴티티가 모두 준비 상태여야 쓸 수 있습니다.");
                Ui.Sound(SoundKind.Deny);
                return;
            }
            Card sch = PickSchemeForThreatRemoval(2);
            if (sch == null) return;
            up.Exhausted = true;
            Identity.Exhausted = true;
            Say($"변장: '{sch.Name}'에서 위협 2 제거");
            // 결정8-2 — (thwart) 표기 없는 위협 제거는 비저지다.
            RemoveThreat(sch, 2, "변장", ThreatRemovalSource.Direct);
            Ui.Refresh();
        }

        /// <summary>47019 휴대전화 — 충전 카운터 1개를 써 캐릭터 하나의 기본 공격/저지 +1.
        /// 기본 능력이라 기절·혼란 대체, 동료 결과 피해, 수치 보정(AllyAtk/AllyThw·제너레이션 X)을 모두 따른다.</summary>
        public void W84CellPhoneAction(Card up)
        {
            if (up == null || GameEnded) return;
            if (IsTextBlanked(up)) { Say(TextBlankBlock(up)); Ui.Sound(SoundKind.Deny); return; }
            if (up.Exhausted) { Say("휴대전화가 이미 소진되었습니다."); Ui.Sound(SoundKind.Deny); return; }
            if (up.Counters <= 0) { Say("휴대전화: 충전 카운터가 없습니다."); Ui.Sound(SoundKind.Deny); return; }
            PlayerState owner = Active;
            if (PlayerCount > 1)
            {
                owner = ChooseOnePlayer("휴대전화", "기본 능력을 쓸 플레이어를 정하세요.");
                if (owner == null) return;
            }
            using (As(owner))
            {
                var chars = new List<Card>();
                // 아이덴티티의 기본 공격/저지는 히어로 형태에서만 가능하다.
                if (owner.Identity != null && !owner.Identity.Exhausted && owner.Form == Form.Hero) chars.Add(owner.Identity);
                chars.AddRange(owner.Play.Where(c => c.Def != null && c.Def.Kind == CardType.Ally && !c.AsMinion && !c.Exhausted));
                if (chars.Count == 0) { Say("휴대전화: 준비된 캐릭터가 없습니다."); return; }
                Card ch = chars.Count == 1 ? chars[0] : PickCharacter("휴대전화 — 기본 능력을 쓸 캐릭터", chars);
                if (ch == null) return;
                var p = new ChoicePrompt
                {
                    Title = "휴대전화",
                    Message = $"{ch.Name}으로 기본 공격이나 기본 저지를 합니다. (이번 사용 +1)",
                    PreviewCode = "47019",
                    CancelLabel = "취소"
                };
                p.Add("기본 공격");
                p.Add("기본 저지");
                int pick = Choose(p);
                if (pick < 0) return;
                bool isIdentity = ch == owner.Identity;
                // 구간46 E5 — 눈 클론은 저지 수치가 없어 기본 저지 불가(전화 소모 전 차단).
                if (pick == 1 && !isIdentity && W81CannotThwart(ch))
                { Say("눈 클론은 저지 수치가 없어(—) 기본 저지를 할 수 없습니다."); Ui.Sound(SoundKind.Deny); return; }
                // 대상을 먼저 정한다 — 대상이 없으면 전화·카운터를 쓰지 않는다.
                Card target = null;
                Card sch = null;
                if (pick == 0 && !ch.Stunned)
                {
                    target = PickEnemy("휴대전화 — 기본 공격");
                    if (target == null) return;
                }
                if (pick == 1 && !ch.Confused)
                {
                    sch = PickSchemeForThreatRemoval(1, true);
                    if (sch == null) return;
                }
                up.Exhausted = true;
                up.Counters -= 1;
                ch.Exhausted = true;
                if (pick == 0)
                {
                    if (ch.Stunned)
                    {
                        ch.Status &= ~Status.Stunned;
                        Say($"휴대전화: {Josa.Eun(ch.Name)} 기절 상태라 공격하지 못하고 기절을 제거합니다.");
                        Ui.Refresh();
                        return;
                    }
                    int atk = (isIdentity ? HeroAtk : AllyAtk(ch)) + 1;
                    if (isIdentity)
                    {
                        W81OfferFreeze(target);            // 구간46 E5 — 얼어붙어라! (소진 비용은 이미 치름)
                        atk += W81OfferSurpriseMove(target); // 구간46 E5 — 기습 동작
                        atk += W84OfferSynch("공격");
                    }
                    else
                    {
                        atk += W84OfferHusk(ch);
                        atk += W84OfferSynch("공격");      // 구간46 E5 — 동료 기본 공격에도 싱크
                        atk += W81SharkGirlAtkBonus(ch, target);   // 구간46 E5 — 샤크걸
                    }
                    Say($"휴대전화: {ch.Name} 기본 공격 {atk}");
                    StrikeAndRetaliate(ch, target, atk, "휴대전화", false);
                    if (!isIdentity && Play.Contains(ch) && !GameEnded)
                    {
                        ConsequentialDamage(ch, Math.Max(0, ch.Def.AtkConseq - W84AllyConseqReduction(ch, target) - W66AllyConseqReduction(ch, target) - W81SnowCloneConsequentialReduction(ch, target)), "공격");   // 구간37 A8·구간46 E5
                        W84AfterHuskUse(ch);
                    }
                    if (isIdentity && !GameEnded)
                    {
                        SmOfferBasicPowerResponse("attack");   // 구간46 E5 — 기본 공격 뒤 반응
                        if (!GameEnded) W81AfterBasicAttack(target);
                        if (!GameEnded) W95AfterHeroBasicPower();
                        if (!GameEnded) W114AfterBasicPower(owner);
                    }
                }
                else
                {
                    if (ch.Confused)
                    {
                        ch.Status &= ~Status.Confused;
                        Say($"휴대전화: {Josa.Eun(ch.Name)} 혼란 상태라 저지하지 못하고 혼란을 제거합니다.");
                        Ui.Refresh();
                        return;
                    }
                    int thw = (isIdentity ? HeroThw : AllyThw(ch)) + 1 + W84ThwartBonus(sch, ch);
                    if (isIdentity) thw += W84OfferSynch("저지");
                    else { thw += W84OfferHusk(ch); thw += W84OfferSynch("저지"); }   // 구간46 E5 — 동료 기본 저지에도 싱크
                    Say($"휴대전화: {ch.Name} 기본 저지 {thw}");
                    int threatBefore = SchemeThreatOf(sch);
                    RemoveThreat(sch, thw, "휴대전화", isIdentity ? ThreatRemovalSource.HeroThwart : ThreatRemovalSource.AllyThwart);
                    if (!isIdentity && Play.Contains(ch) && !GameEnded)
                    {
                        ConsequentialDamage(ch, ch.Def.ThwConseq, "저지");
                        W84AfterHuskUse(ch);
                    }
                    if (isIdentity && !GameEnded)
                    {
                        SmOfferBasicPowerResponse("thwart");   // 구간46 E5/A3 — 기본 저지 뒤 반응·매복
                        if (!GameEnded) W84AfterHeroThwart(sch, threatBefore > 0 && SchemeThreatOf(sch) <= 0);
                        if (!GameEnded) W95AfterHeroBasicPower();
                        if (!GameEnded) W114AfterBasicPower(owner);
                    }
                }
                Ui.Refresh();
            }
        }

        /// <summary>47021 다재다능 — 지불한 [physical]/[mental]/[energy]에 따라 세 효과.
        /// 만능 자원은 한 종류로만 센다(쓴 만능 1개당 없는 종류 하나를 채울 수 있고, 셋 다 발동하지 않는다).</summary>
        public void W84Multitalented(PaymentResult pay)
        {
            var kinds = new List<string>();
            int wilds = 0;
            if (pay != null && pay.Used != null)
                foreach (ResourceOption o in pay.Used)
                {
                    if (o == null) continue;
                    if (o.Type == "wild") wilds += Math.Max(1, o.Value);
                    else if ((o.Type == "physical" || o.Type == "mental" || o.Type == "energy") && !kinds.Contains(o.Type))
                        kinds.Add(o.Type);
                }
            // 만능으로 채울 종류를 플레이어가 고른다.
            while (wilds > 0 && kinds.Count < 3 && !GameEnded)
            {
                var missing = new[] { "physical", "mental", "energy" }.Where(t => !kinds.Contains(t)).ToList();
                if (missing.Count == 0) break;
                var ask = new ChoicePrompt
                {
                    Title = "다재다능",
                    Message = "만능 자원을 어느 종류로 셀까요?",
                    PreviewCode = "47021",
                    CancelLabel = "세지 않음"
                };
                foreach (string t in missing)
                    // Add(label, tag, detail) — 종류는 Tag로 넘겨야 아래에서 읽힌다(Detail에 넣으면 Tag가 null이라 아무 효과도 발동하지 않음).
                    ask.Add(t == "physical" ? "[physical] — 적에게 피해 2" : t == "mental" ? "[mental] — 위협 2 제거" : "[energy] — 피해 2 치료", t);
                int pick = Choose(ask);
                if (pick < 0 || pick >= ask.Options.Count) break;
                kinds.Add(ask.Options[pick].Tag as string);
                wilds--;
            }
            if (kinds.Contains("physical"))
            {
                Card t = PickEnemy("다재다능 — 피해 2점을 줄 적");
                if (t != null) { Say($"다재다능: {t.Name}에게 피해 2점"); StrikeAndRetaliate(Identity, t, 2, "다재다능", false); }
            }
            if (GameEnded) return;
            if (kinds.Contains("mental"))
            {
                Card s = PickSchemeForThreatRemoval(2, true);
                if (s != null) { Say($"다재다능: '{s.Name}'에서 위협 2 제거"); RemoveThreat(s, 2, "다재다능", ThreatRemovalSource.HeroThwart); }
            }
            if (GameEnded) return;
            if (kinds.Contains("energy"))
            {
                Say("다재다능: 아이덴티티 피해 2점을 치료합니다.");
                Heal(Identity, 2);
            }
            Ui.Refresh();
        }

        /// <summary>47022 뜻밖의 콤비 — 적 하나 혼란, 혼란 상태인 적에게 피해 4.</summary>
        public void W84UnlikelyDuo()
        {
            Card first = PickEnemy("뜻밖의 콤비 — 혼란 상태로 만들 적");
            if (first == null) return;
            AddStatus(first, Status.Confused, "혼란");
            Say($"뜻밖의 콤비: {Josa.Eul(first.Name)} 혼란 상태로 만듭니다.");
            if (GameEnded) return;
            var confused = Enemies.Where(e => e.Confused).ToList();
            if (confused.Count == 0) { Say("뜻밖의 콤비: 혼란 상태인 적이 없어 피해를 주지 않습니다."); return; }
            Card target = confused.Count == 1 ? confused[0] : PickCharacter("뜻밖의 콤비 — 혼란 상태인 적에게 피해 4", confused);
            if (target == null) return;
            Say($"뜻밖의 콤비: {target.Name}에게 피해 4점");
            StrikeAndRetaliate(Identity, target, 4, "뜻밖의 콤비", false);
            Ui.Refresh();
        }

        /// <summary>47028 뮤턴트 소동 — 엑스포스·엑스맨 동료를 손으로 되돌려 무료로 플레이.</summary>
        public void W84MutantMayhem()
        {
            var xf = AllPlay.Where(c => c.Def != null && c.Def.Kind == CardType.Ally && HasTrait(c, "X-Force") && !c.AsMinion).ToList();
            var xm = AllPlay.Where(c => c.Def != null && c.Def.Kind == CardType.Ally && HasTrait(c, "X-Men") && !c.AsMinion).ToList();
            if (xf.Count == 0 || xm.Count == 0)
            {
                Say("뮤턴트 소동: 플레이 영역에 [[엑스포스]] 동료와 [[엑스맨]] 동료가 모두 있어야 합니다.");
                return;
            }
            // 구간22 재검수 C P2 — 첫 선택 후보는 골라도 상대([[엑스맨]])가 남는 동료로 좁힌다.
            // 두 특성을 모두 가진 동료가 유일한 [[엑스맨]]인데 먼저 골라 버리면 두 번째 후보가
            // 없어 막다른 선택이 된다. 두 특성을 모두 가진 동료 한 명으로 두 자리를 채울 수
            // 없다 — 서로 다른 동료 2명이다.
            var xfFirst = xf.Where(c => xm.Any(o => o != c)).ToList();
            if (xfFirst.Count == 0) { Say("뮤턴트 소동: 서로 다른 [[엑스포스]] 동료와 [[엑스맨]] 동료가 필요합니다."); return; }
            Card a = xfFirst.Count == 1 ? xfFirst[0] : PickCharacter("뮤턴트 소동 — [[엑스포스]] 동료", xfFirst);
            if (a == null) return;
            xm = xm.Where(c => c != a).ToList();
            if (xm.Count == 0) { Say("뮤턴트 소동: [[엑스포스]] 동료와 다른 [[엑스맨]] 동료가 필요합니다."); return; }
            Card b = xm.Count == 1 ? xm[0] : PickCharacter("뮤턴트 소동 — [[엑스맨]] 동료", xm);
            if (b == null) return;
            foreach (Card ally in new[] { a, b })
            {
                if (ally == null) continue;
                foreach (Card att in ally.Attachments.ToList()) DiscardFromPlay(att, "뮤턴트 소동");
                foreach (PlayerState p in Players) p.Play.Remove(ally);
                ResetCard(ally);
                ally.Zone = Zone.Hand;
                PlayerState owner = ally.Owner ?? Active;
                ally.Owner = owner;
                if (owner != null) EnterHand(owner, ally);
                Say($"뮤턴트 소동: {Josa.QEul(ally.Name)} 손으로 되돌립니다.");
                W92TryAbductReturnedAlly(ally);   // 잔존 근사 19 — 손행도 플레이 이탈이다(끼워지면 재플레이 없음)
            }
            foreach (Card ally in new[] { a, b })
            {
                if (GameEnded || ally == null) continue;
                PlayerState owner = ally.Owner ?? Active;
                if (owner == null || !owner.Hand.Contains(ally)) continue;
                using (As(owner))
                {
                    owner.Hand.Remove(ally);
                    W84PutAllyIntoPlay(ally, "뮤턴트 소동");
                }
            }
            Ui.Refresh();
        }

        /// <summary>알리를 손에서 자원 비용 없이 플레이 영역에 놓는다(진입 효과 포함).</summary>
        public void W84PutAllyIntoPlay(Card ally, string source)
        {
            if (ally == null || ally.Def == null) return;
            ally.Zone = Zone.Play;
            if (ally.Owner == null) ally.Owner = Active;
            if (!Play.Contains(ally)) Play.Add(ally);
            if (ally.MaxHp <= 0) ally.MaxHp = ally.Def.Hp;
            if (ally.Def.ToughOnEntry) AddStatus(ally, Status.Tough, "강인함");
            Say($"{source}: {Josa.QEul(ally.Name)} 비용 없이 플레이합니다.");
            // 구간53 A6 — 동료 한도를 진입 능력보다 먼저 적용하고, 카드별
            // 핸들러만이 아니라 공용 등장 반응까지 전체 OnAllyEnter를 탄다.
            EnforceAllyLimitAfterPlay(ally);
            if (Play.Contains(ally) && !GameEnded)
            {
                // 구간46 P2 — 뮤턴트 소동은 "play those allies"라 손에서 플레이한 뒤 반응이 발동한다.
                bool prevFromHand = AllyEnteringFromHand;
                bool prevByPlay = AllyEnteringByPlay;
                AllyEnteringFromHand = source == "뮤턴트 소동";
                AllyEnteringByPlay = source == "뮤턴트 소동";
                try { OnAllyEnter(ally); }
                finally { AllyEnteringFromHand = prevFromHand; AllyEnteringByPlay = prevByPlay; }
            }
            Ui.Refresh();
        }

        /// <summary>47029 봉사와 보호 — 메인 음모 위협을 방지하고 두 캐릭터에게 강인함.
        /// 연합·히어로 난입이라 히어로 형태인 어느 플레이어의 손패에서도 쓸 수 있고,
        /// 소진 비용은 준비된 서로 다른 [[엑스포스]]·[[엑스맨]] 캐릭터로 낸다.</summary>
        public int W84ServeAndProtect(int amount)
        {
            if (GameEnded || amount <= 0) return amount;
            foreach (PlayerState owner in LivingPlayersFromFirst())
            {
                if (GameEnded) return amount;
                if (owner == null || owner.Form != Form.Hero) continue;
                Card ev = owner.Hand.FirstOrDefault(c => c.Def != null && c.Def.Code == "47029");
                if (ev == null) continue;
                var xf = AllPlay.Where(c => c.Def != null && c.Def.Kind == CardType.Ally && !c.Exhausted && !c.AsMinion && HasTrait(c, "X-Force")).ToList();
                var xm = AllPlay.Where(c => c.Def != null && c.Def.Kind == CardType.Ally && !c.Exhausted && !c.AsMinion && HasTrait(c, "X-Men")).ToList();
                // 아이덴티티도 캐릭터다.
                foreach (PlayerState q in PlayersInPlayerOrder())
                {
                    if (q == null || q.Defeated || q.Identity == null || q.Identity.Exhausted) continue;
                    if (HasTrait(q.Identity, "X-Force") && !xf.Contains(q.Identity)) xf.Add(q.Identity);
                    if (HasTrait(q.Identity, "X-Men") && !xm.Contains(q.Identity)) xm.Add(q.Identity);
                }
                if (xf.Count == 0 || xm.Count == 0) continue;
                // 구간22 재검수 C P2 — 첫 선택 후보는 골라도 상대([[엑스맨]])가 남는 캐릭터로
                // 좁힌다(두 특성을 모두 가진 캐릭터가 유일한 [[엑스맨]]이면 먼저 고를 수 없다).
                // 서로 다른 2명을 소진하는 결정은 그대로다.
                var xfFirst = xf.Where(c => xm.Any(o => o != c)).ToList();
                if (xfFirst.Count == 0) continue;
                using (As(owner))
                {
                    var p = new ChoicePrompt
                    {
                        Title = "봉사와 보호",
                        Message = $"메인 음모에 위협 {Josa.Iga(amount)} 놓이려 합니다. 엑스포스·엑스맨 캐릭터를 소진해 방지할까요?",
                        PreviewCode = "47029",
                        Mode = ChoiceMode.Interrupt,
                        CancelLabel = "넘어간다"
                    };
                    p.Add("소진하고 방지", ev, "히어로 난입");
                    if (Choose(p) != 0) continue;
                    Card xfPick = xfFirst.Count == 1 ? xfFirst[0] : PickCharacter("봉사와 보호 — [[엑스포스]] 캐릭터", xfFirst);
                    if (xfPick == null) continue;
                    var xmCands = xm.Where(c => c != xfPick).ToList();
                    if (xmCands.Count == 0) { Say("봉사와 보호: 서로 다른 두 캐릭터가 필요합니다."); continue; }
                    Card xmPick = xmCands.Count == 1 ? xmCands[0] : PickCharacter("봉사와 보호 — [[엑스맨]] 캐릭터", xmCands);
                    if (xmPick == null) continue;
                    int cost = ComputeCost(ev.Def);
                    if (cost > 0) { if (!MtsPayAndDiscard(ev, "봉사와 보호", cost)) continue; }
                    else if (Hand.Contains(ev)) { ConsumeOneShotDiscounts(ev); DiscardFromHand(ev, "봉사와 보호"); }
                    xfPick.Exhausted = true;
                    xmPick.Exhausted = true;
                    AddStatus(xfPick, Status.Tough, "강인함");
                    AddStatus(xmPick, Status.Tough, "강인함");
                    Say($"봉사와 보호: 위협 {Josa.Eul(amount)} 방지하고 두 캐릭터에게 강인함을 줍니다.");
                    Ui.Refresh();
                    return 0;
                }
            }
            return amount;
        }

        // ══════════════════════════════════════════════ 주빌리 — 쇼핑 삼매경 · 제너레이션 X

        /// <summary>47001b 몰 타운 — 덱에서 쇼핑 삼매경을 찾아 플레이에 놓는다(단계당 1회).</summary>
        public void W84MallRat()
        {
            if (GameEnded) return;
            if (!W84IsJubilee(Active) || Form != Form.AlterEgo) { Say("몰 타운은 주빌리의 일상 형태에서만 쓸 수 있습니다."); Ui.Sound(SoundKind.Deny); return; }
            if (Identity != null && IsTextBlanked(Identity)) { Say(TextBlankBlock(Identity)); Ui.Sound(SoundKind.Deny); return; }
            var rule = Cards.LimitRegistry.ForAbility("47001b", "mallrat");
            if (!LimitUsage.CanUse(rule, Identity, Active)) { Say("몰 타운: 이번 단계에 이미 사용했습니다."); Ui.Sound(SoundKind.Deny); return; }
            if (SideSchemes.Any(c => c.Def != null && c.Def.Code == "47003"))
            {
                Say("몰 타운: 쇼핑 삼매경이 이미 플레이에 있습니다.");
                Ui.Sound(SoundKind.Deny);
                return;
            }
            Card found = Deck.FirstOrDefault(c => c.Def != null && c.Def.Code == "47003");
            // 찾지 못해도 탐색은 개시된 것이라 단계당 1회 제한을 쓴다.
            LimitUsage.TryConsume(rule, Identity, Active);
            if (found == null) { Say("몰 타운: 덱에 쇼핑 삼매경이 없습니다. (덱을 섞습니다)"); Shuffle(Deck); return; }
            Deck.Remove(found);
            ResetCard(found);
            W71PlayPlayerSideScheme(found);
            Shuffle(Deck);
            Ui.Refresh();
        }

        /// <summary>47003 쇼핑 삼매경 — 일상 행동: 아이덴티티를 소진해 위협 1 제거.</summary>
        public void W84ShoppingSpreeAction(Card scheme)
        {
            if (scheme == null || GameEnded) return;
            if (Form != Form.AlterEgo) { Say("쇼핑 삼매경: 일상 형태에서만 쓸 수 있습니다."); Ui.Sound(SoundKind.Deny); return; }
            if (Identity == null || Identity.Exhausted) { Say("쇼핑 삼매경: 아이덴티티가 이미 소진되었습니다."); Ui.Sound(SoundKind.Deny); return; }
            if (SchemeThreatOf(scheme) <= 0) { Say("쇼핑 삼매경: 위협이 없습니다."); return; }
            Identity.Exhausted = true;
            Say("쇼핑 삼매경: 아이덴티티를 소진해 위협 1을 제거합니다.");
            RemoveThreat(scheme, 1, "쇼핑 삼매경", ThreatRemovalSource.Direct);
            Ui.Refresh();
        }

        /// <summary>47003 격파 — 덱·버린 더미에서 [[아이템]] 카드 1장을 찾아 플레이.</summary>
        public void W84ShoppingSpreeDefeat(PlayerState credit)
        {
            PlayerState p = credit ?? Active;
            using (As(p))
            {
                // 원문은 강제 탐색이다(선택 아님). 고유·플레이어당 최대 1장으로 못 놓는 후보는 제외한다.
                Card found = W71SearchPutIntoPlay("쇼핑 삼매경",
                    c => c.Def.Kind == CardType.Upgrade && HasTrait(c, "Item") &&
                         !(c.Def.Unique && AllPlay.Any(x => x.Def != null && x.Def.Code == c.Def.Code)) &&
                         !(c.Def.MaxOnePerPlayer && Play.Any(x => x.Def != null && x.Def.Code == c.Def.Code)), false);
                Shuffle(Deck);
                if (found == null) Say("쇼핑 삼매경: 찾은 [[아이템]] 카드가 없습니다.");
                Ui.Refresh();
            }
        }

        /// <summary>47016 제너레이션 X 격파 — 각 플레이어가 고유 이벤트를 찾아 손에.</summary>
        public void W84GenerationXDefeat()
        {
            foreach (PlayerState p in LivingPlayersFromFirst())
            {
                if (GameEnded) break;
                using (As(p))
                {
                    string heroKey = p.HeroDeck != null ? p.HeroDeck.Key : null;
                    var cands = Deck.Concat(Discard)
                        .Where(c => c.Def != null && c.Def.Kind == CardType.Event &&
                                    DeckRules.IdentityOwner(c.Def.Code) != null &&
                                    (heroKey == null || DeckRules.IdentityOwner(c.Def.Code) == heroKey))
                        .ToList();
                    if (cands.Count == 0) { Shuffle(Deck); continue; }
                    // 원문 "may search" — 후보가 1장이어도 거절할 수 있다.
                    var ask = new ChoicePrompt
                    {
                        Title = "제너레이션 X",
                        Message = "덱과 버린 더미에서 아이덴티티 고유 이벤트를 찾아 손에 넣을까요?",
                        PreviewCode = "47016",
                        CancelLabel = "넘어간다"
                    };
                    ask.Add("찾아 손에 넣는다");
                    if (Choose(ask) != 0) { Shuffle(Deck); continue; }
                    Card pick = cands.Count == 1 ? cands[0] : PickCharacter("제너레이션 X — 손에 넣을 이벤트", cands);
                    if (pick != null)
                    {
                        Deck.Remove(pick);
                        Discard.Remove(pick);
                        ResetCard(pick);
                        pick.Zone = Zone.Hand;
                        EnterHand(Active, pick);
                        Say($"제너레이션 X: {Josa.QEul(pick.Name)} 찾아 손에 넣습니다.");
                    }
                    Shuffle(Deck);
                }
            }
            Ui.Refresh();
        }

        // ══════════════════════════════════════════════ 주빌리 네메시스 · 아케이드 모듈러

        /// <summary>47024 내니 — 공격한 뒤 동료가 있으면 "잃어버린" 아이를 찾아 공개.</summary>
        public void W84NannyAfterAttack(Card nanny)
        {
            if (nanny == null || GameEnded || IsTextBlanked(nanny)) return;
            if (Play.All(c => c.Def == null || c.Def.Kind != CardType.Ally || c.AsMinion)) return;
            Card lost = TakeFromEncounter("47027");
            if (lost == null)
            {
                lost = SetAside.FirstOrDefault(c => c.Def != null && c.Def.Code == "47027");
                if (lost != null) SetAside.Remove(lost);
            }
            Shuffle(EncounterDeck);   // 조우 덱을 탐색했으면 섞는다
            if (lost == null)
            {
                Say("내니: \"잃어버린\" 아이를 찾지 못했습니다.");
                return;
            }
            Say("내니: \"잃어버린\" 아이를 찾아 공개합니다.");
            RevealDealtEncounterCard(lost, "내니", Active);
            Ui.Refresh();
        }

        /// <summary>47025 말 안 듣는 아이들 — 손의 카드 서로 다른 자원 종류만큼 위협.</summary>
        public void W84NaughtyChildrenRevealed(Card scheme)
        {
            if (scheme == null) return;
            var types = new List<string>();
            foreach (Card c in Hand)
            {
                if (c.Def == null || c.Def.Res == null) continue;
                foreach (string r in c.Def.Res)
                    if (!types.Contains(r)) types.Add(r);
            }
            int n = types.Count;
            if (n <= 0) return;
            PlaceThreat(scheme, n, "말 안 듣는 아이들");
            Say($"말 안 듣는 아이들: 손의 서로 다른 자원 {n}종류 → 위협 {n}");
            Ui.Refresh();
        }

        /// <summary>47026 전투 슈트 — 남은 체력이 가장 적은 하수인에게 장착(+3 체력 · 비행).</summary>
        public bool W84BattleSuitAttach(Card attachment)
        {
            if (attachment == null) return false;
            var cands = Minions.Where(m => m.Def != null && !m.Attachments.Any(a => a.Def != null && a.Def.Code == "47026")).ToList();
            if (cands.Count == 0) { Say("전투 슈트: 장착할 하수인이 없어 쇄도를 얻습니다."); Surge("전투 슈트"); ToEncounterDiscard(attachment); return true; }   // 구간46 E6
            int minHp = cands.Min(m => Math.Max(0, m.MaxHp - m.Damage));
            var few = cands.Where(m => Math.Max(0, m.MaxHp - m.Damage) == minHp).ToList();
            Card host = few.Count == 1 ? few[0] : PickCharacter("전투 슈트 — 장착할 하수인", few, true);
            if (host == null) { ToEncounterDiscard(attachment); return true; }
            attachment.Zone = Zone.Play;
            attachment.Host = host;
            if (!host.Attachments.Contains(attachment)) host.Attachments.Add(attachment);
            // 구간46 A1 — 체력 +3은 MaxHp 게터 동적 보정
            if (!host.GrantedTraits.Contains("Aerial")) host.GrantedTraits.Add("Aerial");
            Say($"전투 슈트: {host.Name}에게 장착합니다. (체력 +3 · 비행)");
            Ui.Refresh();
            return true;
        }

        /// <summary>47027 "잃어버린" 아이 — 비용이 가장 높은 동료를 퇴행 하수인으로.</summary>
        public bool W84LostChildAttach(Card attachment)
        {
            if (attachment == null) return false;
            var cands = new List<Card>();
            foreach (PlayerState p in Players)
                if (p != null)
                    cands.AddRange(p.Play.Where(c => c.Def != null && c.Def.Kind == CardType.Ally && !c.AsMinion && !MtsCannotHaveEncounterAttached(c) &&
                                                     !c.Attachments.Any(a => a.Def != null && a.Def.Code == "47027")));
            if (cands.Count == 0) { Say("\"잃어버린\" 아이: 장착할 동료가 없어 쇄도를 얻습니다."); Surge("\"잃어버린\" 아이"); ToEncounterDiscard(attachment); return true; }   // 구간46 E6
            int maxCost = cands.Max(c => c.Def.Cost);
            var top = cands.Where(c => c.Def.Cost == maxCost).ToList();
            Card host = top.Count == 1 ? top[0] : PickCharacter("\"잃어버린\" 아이 — 장착할 동료", top, true);
            if (host == null) { ToEncounterDiscard(attachment); return true; }
            PlayerState owner = PlayerOf(host) ?? Active;
            V35TurnAllyIntoMinion(host, attachment, "Regressed", owner, "\"잃어버린\" 아이");
            // 장착된 하수인은 결과 피해를 받지 않는다(하수인 규칙과 같다).
            Ui.Refresh();
            return true;
        }

        /// <summary>47030 아케이드 — [[함정!]] 음모가 있는 동안 피해를 받지 않는다.</summary>
        public bool W84ArcadeImmune(Card c)
        {
            return c != null && c.Def != null && c.Def.Code == "47030" && !IsTextBlanked(c) &&
                   SideSchemes.Any(s => s.Def != null && HasTrait(s, "Trap!"));
        }

        /// <summary>47030 아케이드 공개 — [[함정!]] 부가 음모가 나올 때까지 조우 덱을 버려 공개.</summary>
        public void W84ArcadeRevealed()
        {
            if (GameEnded) return;
            // 구간46 E12 — 공용 DiscardEncounterUntil 사용: 덱이 비면 그 자리에서 멈추고
            // 재섞기+가속은 그 뒤(확정 판정). 상한 40장 임의 제한 제거.
            Card c = DiscardEncounterUntil(
                x => x.Def != null && x.Def.Kind == CardType.SideScheme && HasTrait(x, "Trap!"),
                "아케이드");
            if (c != null)
            {
                Say($"아케이드: {Josa.QEul(c.Name)} 찾아 공개합니다.");
                RevealDealtEncounterCard(c, "아케이드", Active);
            }
            else Say("아케이드: [[함정!]] 부가 음모를 찾지 못했습니다.");
            Ui.Refresh();
        }

        /// <summary>47031~47033 함정 부가 음모의 '격파될 때'.</summary>
        public void W84TrapDefeated(Card scheme, PlayerState credit)
        {
            if (scheme == null || scheme.Def == null || IsTextBlanked(scheme)) return;
            PlayerState p = credit ?? Active;
            using (As(p))
            {
                switch (scheme.Def.Code)
                {
                    case "47031":
                        Say("머더월드에 어서 오세요: 격파한 플레이어가 피해 2점을 받습니다.");
                        DealDamage(p.Identity, 2, false, "머더월드에 어서 오세요");
                        break;
                    case "47032":
                        if (p.Identity != null && p.Identity.Stunned)
                        {
                            var drops = new List<Card>();
                            drops.AddRange(p.Play.Where(c => c.Def != null && !c.Def.Permanent && (c.Def.Kind == CardType.Ally || c.Def.Kind == CardType.Upgrade))); // 영속 제외
                            if (drops.Count > 0)
                            {
                                Card d = drops.Count == 1 ? drops[0] : PickCharacter("아케이드의 놀이터 — 버릴 카드", drops, true);
                                if (d != null) DiscardFromPlay(d, "아케이드의 놀이터");
                            }
                        }
                        else if (p.Identity != null) AddStatus(p.Identity, Status.Stunned, "기절");
                        break;
                    case "47033":
                        if (p.Identity != null && p.Identity.Confused)
                        {
                            if (MainScheme != null) PlaceThreat(MainScheme, 2, "거울의 방");
                        }
                        else if (p.Identity != null) AddStatus(p.Identity, Status.Confused, "혼란");
                        break;
                }
                Ui.Refresh();
            }
        }

        /// <summary>47034 정교한 함정 — 각 [[함정!]] 음모의 격파 능력을 해결.</summary>
        public void W84ElaborateTrapRevealed()
        {
            var traps = SideSchemes.Where(s => s.Def != null && HasTrait(s, "Trap!") && !IsTextBlanked(s)).ToList();
            if (traps.Count == 0)
            {
                Say("정교한 함정: [[함정!]] 부가 음모가 없어 조우 덱을 버립니다.");
                W84ArcadeRevealed();
                return;
            }
            foreach (Card t in traps)
            {
                if (GameEnded) return;
                if (!SideSchemes.Contains(t)) continue;
                W84TrapDefeated(t, Active);
            }
            Ui.Refresh();
        }

        /// <summary>47023 외출 금지 — 자기 차례에 히어로 형태로 전환하는 추가 비용:
        /// 같은 종류의 자원 2개를 낸다(만능은 어느 종류로도 셀 수 있다). 냈거나 의무가 없으면 true.</summary>
        public bool W84PayGroundedCost()
        {
            Card obl = Play.FirstOrDefault(c => c.Def != null && c.Def.Code == "47023");
            if (obl == null || !W84IsJubilee(Active)) return true;
            var req = new PaymentRequest
            {
                Title = "외출 금지",
                Message = "히어로 형태로 전환하려면 같은 종류의 자원 2개를 내야 합니다.",
                CardKo = "외출 금지",
                Card = obl.Def,
                PlayingCard = null,
                Cost = 2
            };
            req.Options.AddRange(BuildPaymentOptions(null));
            PaymentResult pay = Pay(req);
            if (pay == null || pay.Cancelled) return false;
            var types = W84PaidTypes(pay).Where(t => t != "wild").Distinct().ToList();
            if (pay.Total < 2 || types.Count > 1)
            {
                Say("외출 금지: 같은 종류의 자원 2개를 내야 합니다. 전환을 취소합니다.");
                Ui.Sound(SoundKind.Deny);
                return false;
            }
            ApplyPayment(pay, 2);
            Say("외출 금지: 같은 종류의 자원 2개를 내고 히어로 형태로 전환합니다.");
            return true;
        }

        // ══════════════════════════════════════════════ 나이트크롤러

        /// <summary>48001a 빠른 순간이동 — 자원 1개를 내고 버린 더미의 밤프!를 손으로.</summary>
        public void W84RapidTeleport()
        {
            if (GameEnded) return;
            if (!W84IsNightcrawler(Active) || Form != Form.Hero) { Say("빠른 순간이동은 나이트크롤러 히어로 형태에서만 쓸 수 있습니다."); Ui.Sound(SoundKind.Deny); return; }
            if (Identity != null && IsTextBlanked(Identity)) { Say(TextBlankBlock(Identity)); Ui.Sound(SoundKind.Deny); return; }
            var rule = Cards.LimitRegistry.ForAbility("48001a", "teleport");
            if (!LimitUsage.CanUse(rule, Identity, Active)) { Say("빠른 순간이동: 이번 단계에 이미 사용했습니다."); Ui.Sound(SoundKind.Deny); return; }
            Card bamf = Discard.FirstOrDefault(W84IsBamf);
            if (bamf == null) { Say("빠른 순간이동: 버린 더미에 밤프!가 없습니다."); Ui.Sound(SoundKind.Deny); return; }
            var req = new PaymentRequest
            {
                Title = "빠른 순간이동",
                CardKo = "빠른 순간이동",
                Card = Identity != null ? Identity.Def : null,
                PlayingCard = null,
                Cost = 1
            };
            req.Options.AddRange(BuildPaymentOptions(null));
            PaymentResult pay = Pay(req);
            if (pay == null || pay.Cancelled) return;
            ApplyPayment(pay, 1);
            LimitUsage.TryConsume(rule, Identity, Active);
            Discard.Remove(bamf);
            ResetCard(bamf);
            bamf.Zone = Zone.Hand;
            bamf.Owner = Active;
            EnterHand(Active, bamf);
            Say("빠른 순간이동: 버린 더미에서 밤프!를 손에 넣습니다.");
            Ui.Refresh();
        }


        /// <summary>48001b 커트 바그너 — 덱에서 밤프!를 찾아 손에(라운드당 1회).</summary>
        public void W84KurtSearchBamf()
        {
            if (GameEnded) return;
            if (!W84IsNightcrawler(Active) || Form != Form.AlterEgo) { Say("커트 바그너의 행동은 일상 형태에서만 쓸 수 있습니다."); Ui.Sound(SoundKind.Deny); return; }
            if (Identity != null && IsTextBlanked(Identity)) { Say(TextBlankBlock(Identity)); Ui.Sound(SoundKind.Deny); return; }
            var rule = Cards.LimitRegistry.ForAbility("48001b", "search");
            if (!LimitUsage.CanUse(rule, Identity, Active)) { Say("커트 바그너: 이번 라운드에 이미 사용했습니다."); Ui.Sound(SoundKind.Deny); return; }
            // 나이트크롤러 검수 — 찾지 못해도 행동을 개시했으므로 라운드 한도를 쓰고 덱을 섞는다.
            LimitUsage.TryConsume(rule, Identity, Active);
            Card bamf = Deck.FirstOrDefault(W84IsBamf);
            if (bamf == null) { Say("커트 바그너: 덱에 밤프!가 없습니다. (덱을 섞습니다)"); Shuffle(Deck); return; }
            Deck.Remove(bamf);
            ResetCard(bamf);
            bamf.Zone = Zone.Hand;
            bamf.Owner = Active;
            EnterHand(Active, bamf);
            Shuffle(Deck);
            Say("커트 바그너: 덱에서 밤프!를 찾아 손에 넣습니다.");
            Ui.Refresh();
        }


        /// <summary>48002 데이트리퍼 — 등장 뒤 밤프! 장착 + 장착된 적에게 피해 1.</summary>
        public void W84DaytripperEnter(Card ally)
        {
            if (ally == null || GameEnded || IsTextBlanked(ally)) return;
            // 나이트크롤러 검수 — 선택 반응이다. 이미 밤프!가 붙은 적이 있어도
            // 밤프! 없는 다른 적에게 새로 장착하고, 그 뒤 장착된 적 각각에게 피해 1.
            var prompt = new ChoicePrompt
            {
                Title = "데이트리퍼",
                Message = "데이트리퍼가 등장했습니다. 덱·버린 더미에서 밤프!를 찾아 적에게 장착하고, 밤프!가 장착된 적 각각에게 피해 1점을 줄까요?",
                PreviewCode = "48002",
                CancelLabel = "넘어간다"
            };
            prompt.Add("사용한다", ally, "반응");
            if (Choose(prompt) != 0) return;
            var cands = Enemies.Where(e => W84BamfOn(e) == null &&
                                           !(e.Def != null && e.Def.Code == "48027" && !IsTextBlanked(e))).ToList();
            if (cands.Count > 0 && (Deck.Any(W84IsBamf) || Discard.Any(W84IsBamf)))
            {
                Card target = cands.Count == 1 ? cands[0] : PickCharacter("데이트리퍼 — 밤프!를 장착할 적", cands);
                if (target != null) W84AttachBamfFromDeck(target, "데이트리퍼");
            }
            else Shuffle(Deck);   // 덱을 찾았으면 섞는다
            if (!GameEnded) W84DamageBamfEnemies(1, "데이트리퍼");
        }


        /// <summary>48003 커트의 예배당 — 기본 회복 뒤 카드 1장.</summary>
        public void W84AfterBasicRecovery()
        {
            if (GameEnded) return;
            // 나이트크롤러 검수 — "당신이 기본 회복을 한 뒤"라 회복한 플레이어(Active)가
            // 조종하는 예배당만 반응한다. 다른 플레이어의 회복에는 발동하지 않는다.
            PlayerState p = Active;
            if (p == null || p.Defeated || Form != Form.AlterEgo) return;
            Card chapel = p.Play.FirstOrDefault(c => c.Def != null && c.Def.Code == "48003" && !c.Exhausted && !IsTextBlanked(c));
            if (chapel == null) return;
            var prompt = new ChoicePrompt
            {
                Title = "커트의 예배당",
                Message = "기본 회복을 했습니다. 커트의 예배당을 소진해 플레이어 하나가 카드 1장을 뽑게 할까요?",
                PreviewCode = "48003",
                CancelLabel = "넘어간다"
            };
            prompt.Add("소진하고 뽑기", chapel, "일상 반응");
            if (Choose(prompt) != 0) return;
            chapel.Exhausted = true;
            PlayerState drawFor = p;
            if (PlayerCount > 1)
                drawFor = ChooseOnePlayer("커트의 예배당", "카드를 뽑을 플레이어를 정하세요.") ?? p;
            DrawFor(drawFor, 1);
            Say($"커트의 예배당: {Josa.Iga(drawFor.Label)} 카드 1장을 뽑습니다.");
            Ui.Refresh();
        }

        /// <summary>48007 순간이동 펀치 — 적 하나에 3, 밤프! 장착 적 각각에 3.</summary>
        public void W84PortAndPunch()
        {
            Card target = PickEnemy("순간이동 펀치 — 피해 3점을 줄 적");
            if (target != null)
            {
                Say($"순간이동 펀치: {target.Name}에게 피해 3점");
                StrikeAndRetaliate(Identity, target, 3, "순간이동 펀치", false);
            }
            if (!GameEnded) W84DamageBamfEnemies(3, "순간이동 펀치");
            Ui.Refresh();
        }

        /// <summary>48008 순간이동 강하 — 밤프!를 버리고 그 적에게 피해 8 + 기절.</summary>
        public void W84TeleportDrop()
        {
            if (W84BamfEnemies().Count == 0) { Say("순간이동 강하: 밤프!가 장착된 적이 없습니다."); Ui.Sound(SoundKind.Deny); return; }
            Card enemy = W84DiscardBamfFromEnemy("순간이동 강하");
            if (enemy == null || GameEnded) return;
            Say($"순간이동 강하: {enemy.Name}에게 피해 8점 (기절)");
            Ui.Animate(AnimKind.HeroStrike, enemy.Uid, "8");
            Ui.Pause(240);
            StrikeAndRetaliate(Identity, enemy, 8, "순간이동 강하", true);
            if (!GameEnded && EnemyAsSameCharacter(enemy) != null) AddStatus(enemy, Status.Stunned, "기절");
            Ui.Refresh();
        }


        /// <summary>48009 정찰 — 위협 3, 손의 밤프!를 버려 다른 음모에서 위협 3.</summary>
        public void W84ScoutAhead()
        {
            Card scheme = PickSchemeForThreatRemoval(3, true);
            if (scheme == null) return;
            Say($"정찰: '{scheme.Name}'에서 위협 3 제거");
            RemoveThreat(scheme, 3, "정찰", ThreatRemovalSource.HeroThwart);
            if (GameEnded) return;
            Card bamf = Hand.FirstOrDefault(W84IsBamf);
            if (bamf == null) return;
            // 나이트크롤러 검수 — "다른 음모"라 첫 음모는 후보에서 빼고,
            // 다른 음모가 없으면 밤프!를 버리라고 묻지 않는다.
            var others = new List<Card>();
            if (MainScheme != null && MainScheme != scheme && Threat > 0 && !CrisisInPlay &&
                !PatrolBlocksMainAgainstActive())
                others.Add(MainScheme);
            others.AddRange(SideSchemes.Where(x => x != scheme && SchemeThreatOf(x) > 0));
            if (others.Count == 0) return;
            var p = new ChoicePrompt
            {
                Title = "정찰",
                Message = "손에서 밤프!를 버려 다른 음모에서 위협 3을 제거할까요?",
                PreviewCode = "48009",
                CancelLabel = "넘어간다"
            };
            p.Add("버리고 위협 제거", bamf, "히어로 행동");
            if (Choose(p) != 0) return;
            W84DiscardBamfFromHand("정찰");
            Card other = others.Count == 1 ? others[0] : PickSchemeList("정찰 — 다른 음모", others);
            if (other == null) return;
            Say($"정찰: '{other.Name}'에서 위협 3 제거");
            RemoveThreat(other, 3, "정찰", ThreatRemovalSource.HeroThwart);
            Ui.Refresh();
        }


        /// <summary>48010 순간이동 철수 — 손의 밤프!를 버려 형태 전환 + 준비.</summary>
        public void W84PortAway()
        {
            if (!Hand.Any(W84IsBamf)) { Say("순간이동 철수: 손에 밤프!가 없습니다."); Ui.Sound(SoundKind.Deny); return; }
            // 나이트크롤러 검수 — 형태를 바꿀 수 없으면 비용(밤프! 버리기)을 내기 전에 막는다.
            if (TiedUpInPlay || (Form == Form.AlterEgo && W64CannotChangeToHero()) ||
                (Active != null && (Active.SmFormLockedNextTurn || Active.V192FormLockedNextTurn)) ||
                W6TargetedBlocksFlip())
            {
                Say("순간이동 철수: 형태를 바꿀 수 없습니다.");
                Ui.Sound(SoundKind.Deny);
                return;
            }
            W84DiscardBamfFromHand("순간이동 철수");
            bool toAlter = Form == Form.Hero;
            if (!ChangeFormByEffect()) { Say("순간이동 철수: 형태를 바꿀 수 없습니다."); return; }
            Say($"순간이동 철수: {(toAlter ? "일상" : "히어로")} 형태로 전환하고 아이덴티티를 준비시킵니다.");
            if (Identity != null && Identity.Exhausted) TryReady(Identity, "순간이동 철수", Active);
            Ui.Refresh();
        }


        /// <summary>48012 로그 — 다른 아군 캐릭터에게 피해 1, 그 캐릭터의 특성·수치를 얻는다(라운드 1회).</summary>
        public void W84RogueAction(Card rogue)
        {
            if (rogue == null || GameEnded) return;
            if (IsTextBlanked(rogue)) { Say(TextBlankBlock(rogue)); Ui.Sound(SoundKind.Deny); return; }
            PlayerState rogueOwner = ControllerOf(rogue) ?? Active;
            var rule = Cards.LimitRegistry.ForAbility("48012", "action");
            if (!LimitUsage.CanUse(rule, rogue, rogueOwner)) { Say("로그: 이번 라운드에 이미 사용했습니다."); Ui.Sound(SoundKind.Deny); return; }
            // 나이트크롤러 검수 — "다른 아군 캐릭터"라 다른 플레이어의 아이덴티티·동료도 대상이다.
            var cands = new List<Card>();
            foreach (PlayerState q in PlayersInPlayerOrder())
            {
                if (q == null || q.Defeated) continue;
                if (q.Identity != null) cands.Add(q.Identity);
                cands.AddRange(q.Play.Where(c => c.Def != null && c.Def.Kind == CardType.Ally && c != rogue));
            }
            cands = cands.Where(c => c.Damage < c.MaxHp).ToList();
            if (cands.Count == 0) { Say("로그: 피해를 줄 다른 아군 캐릭터가 없습니다."); Ui.Sound(SoundKind.Deny); return; }
            Card src = cands.Count == 1 ? cands[0] : PickCharacter("로그 — 특성을 얻을 아군 캐릭터", cands);
            if (src == null) return;
            // 인쇄 수치·특성은 피해로 그 캐릭터가 쓰러지기 전에 확정한다.
            PlayerState srcOwner = ControllerOf(src);
            bool srcIsIdentity = srcOwner != null && srcOwner.Identity == src;
            int printedAtk, printedThw;
            if (srcIsIdentity && srcOwner.HeroDef != null)
            {
                printedAtk = srcOwner.HeroDef.Atk;
                printedThw = srcOwner.HeroDef.Thw;
            }
            else if (src.Def != null && src.Def.Code == "48021")
            {
                // 갬빗의 인쇄 X는 아래 카드의 부스트 아이콘 수다.
                printedAtk = printedThw = src.Attachments.Where(a => a != null && a.Def != null).Sum(a => a.Def.Boost);
            }
            else
            {
                printedAtk = src.Def != null ? Math.Max(0, src.Def.Atk) : 0;
                printedThw = src.Def != null ? Math.Max(0, src.Def.Thw) : 0;
            }
            var traits = new List<string>();
            if (!IsTextBlanked(src))
            {
                foreach (string t in (src.Def != null ? src.Def.Traits ?? "" : "").Split(new[] { '.', ' ' }, StringSplitOptions.RemoveEmptyEntries))
                    if (!traits.Contains(t)) traits.Add(t);
                foreach (string t in src.GrantedTraits)
                    if (!traits.Contains(t)) traits.Add(t);
            }
            LimitUsage.TryConsume(rule, rogue, rogueOwner);
            DealDamage(src, 1, false, "로그");
            rogue.TempAtk += printedAtk;
            rogue.TempThw += printedThw;
            if (!W84RogueTraits.TryGetValue(rogue, out List<string> kept))
            {
                kept = new List<string>();
                W84RogueTraits[rogue] = kept;
            }
            foreach (string t in traits)
            {
                if (!kept.Contains(t)) kept.Add(t);
                if (!rogue.GrantedTraits.Contains(t)) rogue.GrantedTraits.Add(t);
            }
            Say($"로그: '{src.Name}'의 특성과 인쇄 저지·공격을 이번 라운드 얻습니다.");
            Ui.Refresh();
        }


        /// <summary>48013 노스타 — 부스트 아이콘을 취소한다. 취소한 아이콘 수를 돌려준다.</summary>
        public int W84OfferNorthstar(List<Card> boosts)
        {
            if (GameEnded || boosts == null || boosts.Count == 0) return 0;
            int canceled = 0;
            // 나이트크롤러 검수 — 부스트 카드가 공개될 때마다 따로 난입할 수 있다(피해 1씩).
            foreach (Card boost in boosts.ToList())
            {
                if (GameEnded) break;
                if (boost == null || boost.Def == null || boost.Def.Boost <= 0) continue;
                Card north = AllPlay.FirstOrDefault(c => c.Def != null && c.Def.Code == "48013" && !IsTextBlanked(c));
                if (north == null || north.Damage >= north.MaxHp) break;
                PlayerState owner = ControllerOf(north) ?? Active;
                using (As(owner))
                {
                    var p = new ChoicePrompt
                    {
                        Title = "노스타",
                        Message = $"부스트 카드 '{boost.Name}'의 아이콘 {boost.Def.Boost}개를 취소할까요? (노스타에게 피해 1)",
                        PreviewCode = "48013",
                        Mode = ChoiceMode.Interrupt,
                        CancelLabel = "넘어간다"
                    };
                    p.Add("피해 1을 받고 취소", north, "난입");
                    if (Choose(p) != 0) continue;
                    DealDamage(north, 1, false, "노스타");
                    canceled += boost.Def.Boost;
                    RecordBoostIconsCanceled(boost, boost.Def.Boost);   // 구간22 재검수 P1 — 이중 취소 방지
                    Say($"노스타: '{boost.Name}'의 부스트 아이콘 {boost.Def.Boost}개를 취소합니다.");
                    Ui.Refresh();
                }
            }
            return canceled;
        }


        /// <summary>48014 운명의 전환 — 빌런 단계에 적을 격파한 뒤 2장.</summary>
        public void W84AfterEnemyDefeated(PlayerState credit = null)
        {
            if (GameEnded || Phase != Phase.Villain) return;
            // 나이트크롤러 검수 — "당신이 격파한 뒤"라 격파한 플레이어의 운명의 전환만 반응한다.
            // 구간47 E5 — 빌런(단계) 격파도 적 격파라 VillainDefeated에서 credit을 넘긴다.
            PlayerState p = credit ?? LastMinionDefeatCredit;
            if (p == null || p.Defeated) return;
            Card up = p.Play.FirstOrDefault(c => c.Def != null && c.Def.Code == "48014" && !c.Exhausted && !IsTextBlanked(c));
            if (up == null) return;
            using (As(p))
            {
                var prompt = new ChoicePrompt
                {
                    Title = "운명의 전환",
                    Message = "적을 격파했습니다. 운명의 전환을 소진해 카드 2장을 뽑을까요?",
                    PreviewCode = "48014",
                    CancelLabel = "넘어간다"
                };
                prompt.Add("소진하고 뽑기", up, "반응");
                if (Choose(prompt) != 0) return;
                up.Exhausted = true;
                DrawFor(p, 2);
                Say($"운명의 전환: {Josa.Iga(p.Label)} 카드 2장을 뽑습니다.");
                Ui.Refresh();
            }
        }


        /// <summary>48015 완전 제압 · 48020 어스토니싱 엑스맨 — 방어해 피해를 받지 않은 뒤.</summary>
        public void W84AfterHeroDefended(Card attacker, int damageTaken)
        {
            W84AfterDefended(attacker, damageTaken, Identity);
        }

        public void W84AfterDefended(Card attacker, int damageTaken, Card defender)
        {
            if (GameEnded || damageTaken > 0 || attacker == null || defender == null) return;
            // 48015 완전 제압 — 히어로가 방어했을 때만, 선택 반응.
            bool defenderIsHero = Players.Any(q => q != null && q.Identity == defender && q.Form == Form.Hero);
            Card under = attacker.Attachments.FirstOrDefault(a => a.Def != null && a.Def.Code == "48015" && !IsTextBlanked(a));
            if (defenderIsHero && under != null && Enemies.Contains(attacker))
            {
                PlayerState owner = under.Owner ?? ControllerOf(defender) ?? Active;
                using (As(owner))
                {
                    var prompt = new ChoicePrompt
                    {
                        Title = "완전 제압",
                        Message = $"히어로가 {attacker.Name}의 공격을 방어해 피해를 받지 않았습니다. {attacker.Name}에게 피해 4점을 줄까요?",
                        PreviewCode = "48015",
                        CancelLabel = "넘어간다"
                    };
                    prompt.Add("피해 4점", under, "반응");
                    if (Choose(prompt) == 0 && Enemies.Contains(attacker))
                    {
                        Say($"완전 제압: {attacker.Name}에게 피해 4점");
                        DealDamage(attacker, 4, false, "완전 제압", true);
                    }
                }
            }
            if (GameEnded) return;
            // 48020 어스토니싱 엑스맨 — [[엑스맨]] 캐릭터(히어로·동료)가 방어했을 때, 선택 반응.
            Card pss = SideSchemes.FirstOrDefault(x => x.Def != null && x.Def.Code == "48020" && !IsTextBlanked(x));
            if (pss != null && HasTrait(defender, "X-Men") && SchemeThreatOf(pss) > 0)
            {
                PlayerState owner = pss.Owner ?? ControllerOf(defender) ?? Active;
                using (As(owner))
                {
                    var prompt = new ChoicePrompt
                    {
                        Title = "어스토니싱 엑스맨",
                        Message = "[[엑스맨]] 캐릭터가 방어해 피해를 받지 않았습니다. 이 음모에서 위협 1을 제거할까요?",
                        PreviewCode = "48020",
                        CancelLabel = "넘어간다"
                    };
                    prompt.Add("위협 1 제거", pss, "반응");
                    if (Choose(prompt) == 0 && SideSchemes.Contains(pss))
                    {
                        Say("어스토니싱 엑스맨: 피해를 받지 않은 방어 → 위협 1 제거");
                        RemoveThreat(pss, 1, "어스토니싱 엑스맨", ThreatRemovalSource.Direct);
                    }
                }
            }
            Ui.Refresh();
        }


        /// <summary>48016 "덤벼, 버브!" — 하수인을 찾아 교전, 피해 3 치료 + 강인함.</summary>
        public void W84ComeGetMe()
        {
            // 나이트크롤러 검수 — 하수인은 "공개"가 아니라 당신과 교전하도록 플레이에 놓는다.
            // 공개될 때 효과·쇄도는 발동하지 않고, 신속만 교전 뒤 발동한다.
            // 구간47 E6 — 덱 버리기는 비면 멈춘다(RRG: 새 덱으로 이어 버리지 않음).
            // 재섞기+가속은 공용 헬퍼가 버리기 종료 뒤에 처리한다.
            Card minion = DiscardEncounterUntil(
                c => c.Def != null && c.Def.Kind == CardType.Minion, "덤벼, 버브!");
            if (minion == null)
            {
                Say("덤벼, 버브!: 하수인을 찾지 못했습니다.");
                return;
            }
            Say($"덤벼, 버브!: {Josa.QEul(minion.Name)} 당신과 교전하도록 놓습니다.");
            PutMinion(minion, false);
            if (GameEnded) return;
            Heal(Identity, 3);
            AddStatus(Identity, Status.Tough, "강인함");
            Ui.Refresh();
        }


        /// <summary>48017 강력한 펀치 — 공격 개시 난입. 48018 되받아치기는 방어 창(Wave1B)에서 제안한다.</summary>
        public List<ReactionOffer> W84AttackInterruptOffers(int[] box, Card attacker)
        {
            var list = new List<ReactionOffer>();
            if (GameEnded || box == null || attacker == null) return list;
            // 나이트크롤러 검수 — 히어로 난입이라 히어로 형태인 소유자만, 다른 플레이어 손패도 가능.
            // 엔진 구조상 부스트 공개 뒤·방어 선언 전 창에서 제안하는 근사다.
            // 적을 격파하면 공격이 중단되는 검사는 호출부(VillainPhase)에 있다.
            Card found = FindInterruptHandCard("48017", true, out PlayerState owner);
            if (found == null) return list;
            list.Add(new ReactionOffer
            {
                Name = "강력한 펀치",
                Label = "공격한 적에게 피해 4",
                Detail = "강력한 펀치 (손패)",
                Code = "48017",
                Title = "강력한 펀치",
                MessageOf = () => $"{Josa.Iga(attacker.Name)} 공격을 개시했습니다. 강력한 펀치로 피해 4점을 줄까요?",
                Available = () => !GameEnded && Enemies.Contains(attacker) &&
                                  FindInterruptHandCard("48017", true, out _) != null,
                Use = () =>
                {
                    Card ev = FindInterruptHandCard("48017", true, out PlayerState evOwner);
                    if (ev == null || evOwner == null) return false;
                    using (As(evOwner))
                    {
                        if (!MtsPayAndDiscard(ev, "강력한 펀치")) return false;
                        // [[공격]] 이벤트라 소유 히어로가 기절이면 피해 대신 기절만 제거한다.
                        if (evOwner.Identity != null && evOwner.Identity.Stunned)
                        {
                            evOwner.Identity.Status &= ~Status.Stunned;
                            Say("강력한 펀치: 기절 상태라 피해 대신 기절을 제거합니다.");
                            Ui.Refresh();
                            return true;
                        }
                        Say($"강력한 펀치: {attacker.Name}에게 피해 4점");
                        Ui.Animate(AnimKind.HeroStrike, attacker.Uid, "4");
                        Ui.Pause(200);
                        DealDamage(attacker, 4, false, "강력한 펀치", true);
                        Ui.Refresh();
                        return true;
                    }
                }
            });
            return list;
        }


        /// <summary>48021 갬빗 — 조우 덱 위 3장 중 1장을 부스트 칸만 보이게 아래에 둔다.</summary>
        public void W84GambitEnter(Card ally)
        {
            if (ally == null || GameEnded || IsTextBlanked(ally)) return;
            // 나이트크롤러 검수 — 선택 반응. 남은 카드는 섞지 않고 원래 순서대로 덱 맨 위에 되돌린다.
            var prompt = new ChoicePrompt
            {
                Title = "갬빗",
                Message = "갬빗이 등장했습니다. 조우 덱 위 3장을 보고 1장을 부스트 칸만 보이게 갬빗 아래에 둘까요?",
                PreviewCode = "48021",
                CancelLabel = "넘어간다"
            };
            prompt.Add("사용한다", ally, "반응");
            if (Choose(prompt) != 0) return;
            // 정리1C 근사16 — 보기(look)는 모자라도 재섞어 마저 보지 않는다(있는 만큼만).
            var seen = TakeTopEncounterCards(3);
            if (seen.Count == 0) return;
            Card pick = seen.Count == 1 ? seen[0] : PickCharacter("갬빗 — 아래에 둘 조우 카드", seen, true);
            if (pick == null) pick = seen[0];
            seen.Remove(pick);
            for (int i = seen.Count - 1; i >= 0; i--) EncounterDeck.Insert(0, seen[i]);
            pick.Zone = Zone.Play;
            pick.FaceDown = true;
            pick.Host = ally;
            if (!ally.Attachments.Contains(pick)) ally.Attachments.Add(pick);
            Say($"갬빗: 조우 카드 1장을 부스트 칸만 보이게 아래에 둡니다. (부스트 아이콘 {(pick.Def != null ? pick.Def.Boost : 0)})");
            Ui.Refresh();
        }

        /// <summary>48026 신앙의 위기 — 두 번째 선택지.</summary>
        public void W84CrisisOfFaithSecond(Card c, PlayerState owner)
        {
            if (c == null || owner == null) return;
            using (As(owner))
            {
                int n = 0;
                foreach (Card e in owner.Hand.Where(x => x.Def != null && x.Def.Kind == CardType.Event &&
                                                         (HasTrait(x, "Attack") || HasTrait(x, "Defense"))).ToList())
                {
                    if (e.Def != null && (HasTrait(e, "Attack") || HasTrait(e, "Defense")))
                    {
                        DiscardFromHand(e, "신앙의 위기");
                        n++;
                    }
                }
                owner.Play.Remove(c);
                DiscardPlayerCard(c);
                Say($"신앙의 위기: [[공격]]·[[방어]] 이벤트 {n}장과 이 의무를 버립니다.");
                Ui.Refresh();
            }
        }

        // ══════════════════════════════════════════════ 나이트크롤러 네메시스


        /// <summary>아자젤을 찾는다(플레이 중이면 그 카드, 아니면 조우 덱·버린 더미·따로 빼 둔 곳·뒷면 조우 카드).</summary>
        public Card W84FindAzazel()
        {
            Card inPlay = Minions.FirstOrDefault(m => m.Def != null && m.Def.Code == "48027");
            if (inPlay != null) return inPlay;
            return W84TakeAzazelOutOfPlay();
        }

        /// <summary>나이트크롤러 검수 — 플레이 중이 아닌 아자젤을 모든 영역에서 꺼낸다. 덱을 찾았으면 섞는다.</summary>
        public Card W84TakeAzazelOutOfPlay()
        {
            bool searchedDeck = EncounterDeck.Any(c => c.Def != null && c.Def.Code == "48027") ||
                                !EncounterDeck.Concat(EncounterDiscard).Any(c => c.Def != null && c.Def.Code == "48027");
            Card az = TakeFromEncounter("48027");
            if (az == null)
            {
                az = SetAside.FirstOrDefault(c => c.Def != null && c.Def.Code == "48027");
                if (az != null) SetAside.Remove(az);
            }
            if (az == null)
            {
                foreach (PlayerState q in Players)
                {
                    az = q.FacedownEncounters.FirstOrDefault(c => c.Def != null && c.Def.Code == "48027");
                    if (az != null) { q.FacedownEncounters.Remove(az); break; }
                }
            }
            if (az != null && searchedDeck) Shuffle(EncounterDeck);
            return az;
        }


        /// <summary>48028 유황 차원 격파 — 아자젤을 찾아 격파한 플레이어에게 뒷면 조우 카드로.</summary>
        public void W84BrimstoneDimensionDefeat(PlayerState credit)
        {
            PlayerState p = credit ?? Active;
            Card az = W84TakeAzazelOutOfPlay();
            if (az == null) { Say("유황 차원: 아자젤을 찾지 못했습니다."); return; }
            Say("유황 차원: 아자젤을 찾아 격파한 플레이어에게 뒷면 조우 카드로 줍니다.");
            W84DealFacedown(az, p, "유황 차원");
            Ui.Refresh();
        }


        /// <summary>48030 유황 강타 — 아자젤을 찾아 공개(일상이면 암약).</summary>
        public void W84BrimstoneStrike()
        {
            Card az = W84FindAzazel();
            if (az == null) { Say("유황 강타: 아자젤을 찾지 못했습니다."); return; }
            if (!Minions.Contains(az)) RevealDealtEncounterCard(az, "유황 강타", Active);
            if (GameEnded) return;
            if (Form == Form.AlterEgo && Minions.Contains(az))
            {
                PlayerState target = az.EngagedWith ?? Active;
                using (As(target)) MinionAttack(az, false, false);
            }
            Ui.Refresh();
        }


        /// <summary>48029 아자젤의 검 장착.</summary>
        public bool W84AzazelSwordAttach(Card attachment)
        {
            if (attachment == null) return false;
            Card az = Minions.FirstOrDefault(m => m.Def != null && m.Def.Code == "48027");
            Card host = az ?? Villain;
            if (host == null) return false;
            attachment.Zone = Zone.Play;
            attachment.Host = host;
            if (!host.Attachments.Contains(attachment)) host.Attachments.Add(attachment);
            Say($"아자젤의 검: {host.Name}에게 장착합니다. (공격 관통)");
            Ui.Refresh();
            return true;
        }

        /// <summary>48029 아자젤의 검 — 장착된 적이 당신을 공격한 뒤 손에서 무작위 1장을 버려 이 카드를 버린다.</summary>
        public void W84OfferAzazelSwordResponse(Card attacker, PlayerState targetPlayer)
        {
            if (GameEnded || attacker == null || targetPlayer == null || targetPlayer.Defeated) return;
            Card sword = attacker.Attachments.FirstOrDefault(a => a.Def != null && a.Def.Code == "48029" && !IsTextBlanked(a));
            if (sword == null || targetPlayer.Form != Form.Hero || targetPlayer.Hand.Count == 0) return;
            using (As(targetPlayer))
            {
                var prompt = new ChoicePrompt
                {
                    Title = "아자젤의 검",
                    Message = $"{Josa.Iga(attacker.Name)} 당신을 공격했습니다. 손에서 무작위 카드 1장을 버려 아자젤의 검을 버릴까요?",
                    PreviewCode = "48029",
                    CancelLabel = "넘어간다"
                };
                prompt.Add("무작위 1장을 버리고 검을 버린다", sword, "히어로 반응");
                if (Choose(prompt) != 0) return;
                if (Hand.Count > 0)
                {
                    Card random = Hand[Rng.Next(Hand.Count)];
                    DiscardFromHand(random, "아자젤의 검");
                }
                if (attacker.Attachments.Contains(sword))
                {
                    attacker.Attachments.Remove(sword);
                    sword.Host = null;
                    ToEncounterDiscard(sword);
                }
                Say("아자젤의 검을 버립니다.");
                Ui.Refresh();
            }
        }

        // ══════════════════════════════════════════════ 연합 · 크레이지 갱


        /// <summary>48031 힘을 모아 — 엑스포스·엑스맨 캐릭터를 소진해 정예가 아닌 하수인 격파.</summary>
        public void W84CombineForces()
        {
            var xf = V38ReadyTraitCharacters("X-Force");
            var xm = V38ReadyTraitCharacters("X-Men");
            if (!xf.Any(a => xm.Any(b => b != a)))
            { Say("힘을 모아: 준비된 [[엑스포스]]와 [[엑스맨]] 캐릭터가 각각 있어야 합니다."); return; }
            var cands = Minions.Where(m => m.Def != null && !HasTrait(m, "Elite")).ToList();
            if (cands.Count == 0) { Say("힘을 모아: 정예가 아닌 하수인이 없습니다."); return; }
            var xfPick = xf.Where(a => xm.Any(b => b != a)).ToList();
            Card a = xfPick.Count == 1 ? xfPick[0] : PickCharacter("힘을 모아 — [[엑스포스]] 캐릭터", xfPick);
            if (a == null) return;
            var xmPick = xm.Where(b => b != a).ToList();
            Card b = xmPick.Count == 1 ? xmPick[0] : PickCharacter("힘을 모아 — [[엑스맨]] 캐릭터", xmPick);
            if (b == null) return;
            Card target = cands.Count == 1 ? cands[0] : PickCharacter("힘을 모아 — 격파할 하수인", cands);
            if (target == null) return;
            a.Exhausted = true;
            b.Exhausted = true;
            Say($"힘을 모아: {Josa.Wa(a.Name)} {Josa.Eul(b.Name)} 소진해 {Josa.Eul(target.Name)} 격파합니다.");
            target.Damage = Math.Max(target.Damage, target.MaxHp);
            DefeatMinion(target);
            Ui.Refresh();
        }


        /// <summary>48032 함포 외교 — 두 캐릭터의 저지 합계 X만큼 위협 제거하고, 따로 피해 X를 분배한다.</summary>
        public void W84GunboatDiplomacy()
        {
            var xf = V38ReadyTraitCharacters("X-Force");
            var xm = V38ReadyTraitCharacters("X-Men");
            if (!xf.Any(a => xm.Any(b => b != a)))
            { Say("함포 외교: 준비된 [[엑스포스]]와 [[엑스맨]] 캐릭터가 각각 있어야 합니다."); return; }
            var xfPick = xf.Where(a => xm.Any(b => b != a)).ToList();
            Card a = xfPick.Count == 1 ? xfPick[0] : PickCharacter("함포 외교 — [[엑스포스]] 캐릭터", xfPick);
            if (a == null) return;
            var xmPick = xm.Where(b => b != a).ToList();
            Card b = xmPick.Count == 1 ? xmPick[0] : PickCharacter("함포 외교 — [[엑스맨]] 캐릭터", xmPick);
            if (b == null) return;
            int x = W84CurrentThw(a) + W84CurrentThw(b);
            a.Exhausted = true;
            b.Exhausted = true;
            Say($"함포 외교: 저지 합계 X = {x} — 위협 {x} 제거, 피해 {x} 분배");
            int left = x;
            int guard = 0;
            while (left > 0 && guard++ < 20 && !GameEnded)
            {
                Card sch = PickSchemeForThreatRemoval(left, true, $"남은 제거량 {left}/{x}", left < x);
                if (sch == null) break;
                int max = Math.Min(left, SchemeThreatOf(sch));
                if (max <= 0) break;
                int n = max;
                if (max > 1)
                {
                    var pr = new ChoicePrompt
                    {
                        Title = "함포 외교",
                        Message = $"남은 위협 제거 {left} 중 얼마를 '{sch.Name}'에서 제거할까요?",
                        PreviewCode = "48032",
                        CancelLabel = "그만둔다"
                    };
                    for (int k = 1; k <= max; k++) pr.Add(k + " 제거");
                    int pick = Choose(pr);
                    if (pick < 0) break;
                    n = pick + 1;
                }
                RemoveThreat(sch, n, "함포 외교", ThreatRemovalSource.HeroThwart);
                left -= n;
            }
            left = x;
            guard = 0;
            while (left > 0 && guard++ < 20 && !GameEnded)
            {
                var es = Enemies.ToList();
                if (es.Count == 0) break;
                Card target = es.Count == 1 ? es[0] : PickEnemy($"함포 외교 — 피해 {left}점을 나눠 줄 적");
                if (target == null) break;
                int max = Math.Min(left, Math.Max(1, target.MaxHp - target.Damage));
                int n = max;
                if (max > 1)
                {
                    var pr = new ChoicePrompt
                    {
                        Title = "함포 외교",
                        Message = $"남은 피해 {left}점 중 얼마를 {target.Name}에게 줄까요?",
                        PreviewCode = "48032",
                        CancelLabel = "그만둔다"
                    };
                    for (int k = 1; k <= max; k++) pr.Add(k + "점");
                    int pick = Choose(pr);
                    if (pick < 0) break;
                    n = pick + 1;
                }
                DealDamage(target, n, false, "함포 외교", true);
                left -= n;
            }
            Ui.Refresh();
        }

        /// <summary>함포 외교용 현재 저지 수치(아이덴티티·동료 공통).</summary>
        public int W84CurrentThw(Card c)
        {
            if (c == null) return 0;
            PlayerState owner = ControllerOf(c);
            if (owner != null && owner.Identity == c)
            {
                using (As(owner)) return Math.Max(0, HeroThw);
            }
            return Math.Max(0, AllyThw(c));
        }


        /// <summary>48033 크레이지 갱 — 정예가 아닌 하수인이 암약한 뒤 뒷면 조우 카드로.</summary>
        public void W84CrazyGangResponse(Card minion)
        {
            if (GameEnded || minion == null || minion.Def == null) return;
            if (HasTrait(minion, "Elite")) return;
            var scheme = SideSchemes.FirstOrDefault(x => x.Def != null && x.Def.Code == "48033" && !IsTextBlanked(x));
            if (scheme == null || !Minions.Contains(minion)) return;
            PlayerState target = minion.EngagedWith ?? Active;
            PlayerState recipient = target;
            if (PlayerCount > 1)
            {
                int idx = Players.IndexOf(target);
                for (int step = 1; step <= Players.Count; step++)
                {
                    PlayerState next = Players[(idx + step) % Players.Count];
                    if (next != null && !next.Defeated) { recipient = next; break; }
                }
            }
            Say($"크레이지 갱: {Josa.Iga(minion.Name)} 암약해 {recipient.Label}에게 뒷면 조우 카드로 갑니다.");
            foreach (Card att in minion.Attachments.ToList())
            {
                minion.Attachments.Remove(att);
                att.Host = null;
                if (att.Owner != null) DiscardPlayerCard(att);
                else ToEncounterDiscard(att);
            }
            W84DealFacedown(minion, recipient, "크레이지 갱");
            Ui.Refresh();
        }


        /// <summary>48034 하트 여왕 — 크레이지 갱 음모를 찾아 공개.</summary>
        public void W84QueenOfHeartsRevealed()
        {
            if (GameEnded) return;
            if (SideSchemes.Any(x => x.Def != null && x.Def.Code == "48033"))
            {
                Say("하트 여왕: 크레이지 갱이 이미 플레이에 있어 뒷면 조우 카드 1장을 받습니다.");
                Wave3GiveFacedownEncounter(Active, "하트 여왕");
                return;
            }
            Card c = EncounterDeck.FirstOrDefault(x => x.Def != null && x.Def.Code == "48033")
                  ?? EncounterDiscard.FirstOrDefault(x => x.Def != null && x.Def.Code == "48033");
            if (c == null) { Say("하트 여왕: 크레이지 갱을 찾지 못했습니다."); Shuffle(EncounterDeck); return; }
            EncounterDeck.Remove(c);
            EncounterDiscard.Remove(c);
            ResetCard(c);
            Say("하트 여왕: 크레이지 갱을 찾아 공개합니다.");
            RevealDealtEncounterCard(c, "하트 여왕", Active);
            Shuffle(EncounterDeck);
            Ui.Refresh();
        }


        /// <summary>48035 광대 · 48037 트위들도프 — 혼란/기절, 이미 있으면 서포트/업그레이드 버리기.</summary>
        public void W84JesterOrTweedledope(bool confused)
        {
            if (GameEnded || Identity == null) return;
            bool already = confused ? Identity.Confused : Identity.Stunned;
            if (!already)
            {
                AddStatus(Identity, confused ? Status.Confused : Status.Stunned, confused ? "혼란" : "기절");
                return;
            }
            CardType kind = confused ? CardType.Support : CardType.Upgrade;
            var cands = Play.Where(c => c.Def != null && !c.Def.Permanent && c.Def.Kind == kind).ToList(); // 영속 제외
            if (!confused)
            {
                foreach (Card host in Enemies.Concat(Players.Where(q => q != null && q.Identity != null).Select(q => q.Identity)))
                    cands.AddRange(host.Attachments.Where(a => a.Def != null && !a.Def.Permanent && a.Def.Kind == CardType.Upgrade &&
                                                               a.Owner == Active && !cands.Contains(a)));
                foreach (PlayerState q in Players)
                    if (q != null)
                        foreach (Card ally in q.Play.Where(c => c.Def != null && c.Def.Kind == CardType.Ally))
                            cands.AddRange(ally.Attachments.Where(a => a.Def != null && !a.Def.Permanent && a.Def.Kind == CardType.Upgrade &&
                                                                       a.Owner == Active && !cands.Contains(a)));
            }
            if (cands.Count == 0) { Say("버릴 카드가 없습니다."); return; }
            Card d = cands.Count == 1 ? cands[0] : PickCharacter((confused ? "광대" : "트위들도프") + " — 버릴 카드", cands, true);
            if (d == null) return;
            if (d.Host != null)
            {
                d.Host.Attachments.Remove(d);
                d.Host = null;
                DiscardPlayerCard(d);
            }
            else DiscardFromPlay(d, confused ? "광대" : "트위들도프");
            Ui.Refresh();
        }


        /// <summary>48036 집행자 — 남은 체력이 가장 적은 아군 캐릭터를 공격.</summary>
        public void W84ExecutionerRevealed(Card minion)
        {
            if (GameEnded || minion == null) return;
            var cands = new List<Card>();
            foreach (PlayerState q in PlayersInPlayerOrder())
            {
                if (q == null || q.Defeated) continue;
                if (q.Identity != null) cands.Add(q.Identity);
                cands.AddRange(q.Play.Where(c => c.Def != null && c.Def.Kind == CardType.Ally));
            }
            if (cands.Count == 0) return;
            int minHp = cands.Min(c => Math.Max(0, c.MaxHp - c.Damage));
            var few = cands.Where(c => Math.Max(0, c.MaxHp - c.Damage) == minHp).ToList();
            Card target = few.Count == 1 ? few[0] : PickCharacter("집행자 — 공격할 아군 캐릭터", few, true);
            if (target == null) return;
            PlayerState targetOwner = ControllerOf(target) ?? Active;
            bool wasAlly = target.Def != null && target.Def.Kind == CardType.Ally;
            int atk = MinionAtk(minion);
            Say($"집행자: {Josa.Eul(target.Name)} 공격합니다.");
            using (As(targetOwner))
            {
                AttackPlayer(atk, false, false, "집행자", true, minion, wasAlly ? target : null);
            }
            // 잔존 근사 19 — 초인 유괴(50081)에 끼워진 동료는 게임에서 제거하지 않는다.
            bool abducted = wasAlly && W92AbductScheme != null &&
                W92AbductScheme.Attachments.Contains(target);
            if (!GameEnded && wasAlly && !abducted && Players.All(q => q == null || !q.Play.Contains(target)))
            {
                foreach (PlayerState q in Players)
                {
                    if (q == null) continue;
                    q.Discard.Remove(target);
                    q.Deck.Remove(target);
                    q.Hand.Remove(target);
                }
                SetAside.Remove(target);
                target.Zone = Zone.Removed;
                Say($"집행자: {Josa.Eul(target.Name)} 게임에서 제거합니다.");
            }
            Ui.Refresh();
        }


        /// <summary>48038 "목을 쳐라!" — 하수인 각각이 교전 상대를 활성화. 없으면 하수인을 찾아 공개.</summary>
        public void W84OffWithHisHead()
        {
            int activated = 0;
            foreach (Card m in Minions.ToList())
            {
                if (GameEnded) return;
                if (!Minions.Contains(m)) continue;
                if (W84WrappedInMetal(m)) continue;
                PlayerState target = m.EngagedWith ?? Active;
                using (As(target))
                {
                    Say($"목을 쳐라!: {Josa.Iga(m.Name)} 활성화합니다.");
                    SmMinionActivationProceeded = false;
                    MinionAttack(m, false, false);
                    // 구간47 A3 — 기절·완전 동결 등으로 취소되면 "이렇게 활성화"가 아니므로 폴백 판정에서 제외
                    if (SmMinionActivationProceeded) activated++;
                }
            }
            if (activated > 0 || GameEnded) { Ui.Refresh(); return; }
            // 구간47 E9 — 덱 버리기는 비면 멈춘다(새 덱으로 이어 찾지 않음).
            Card found = DiscardEncounterUntil(
                c => c.Def != null && c.Def.Kind == CardType.Minion, "목을 쳐라!");
            if (found != null)
            {
                RevealDealtEncounterCard(found, "목을 쳐라!", Active);
                return;
            }
            Say("목을 쳐라!: 하수인을 찾지 못했습니다.");
            Ui.Refresh();
        }

        /// <summary>49001a 자기 끌어당기기 — [[자성]] 카드가 나올 때까지 덱 위를 버려 손에(라운드 1회).
        /// 찾은 카드는 버린 것이 아니다. 못 찾아도 능력은 해결된 것이므로 갑옷·망토·묵은 원한이 격발한다.
        /// 강제 반응(묵은 원한)이 선택 반응(갑옷·망토)보다 먼저 해결된다.</summary>
        public void W84MagneticPull()
        {
            if (GameEnded) return;
            PlayerState magneto = W84MagnetoPlayer();
            if (magneto == null || magneto != Active || !W84MagnetoInHero())
            { Say("자기 끌어당기기는 매그니토 히어로 형태에서 자기 턴에만 쓸 수 있습니다."); Ui.Sound(SoundKind.Deny); return; }
            var rule = Cards.LimitRegistry.ForAbility("49001a", "pull");
            if (!LimitUsage.CanUse(rule, Identity, Active)) { Say("자기 끌어당기기: 이번 라운드에 이미 사용했습니다."); Ui.Sound(SoundKind.Deny); return; }
            LimitUsage.TryConsume(rule, Identity, Active);
            int discarded;
            W84DigUntil("자기 끌어당기기", W84IsMagnetic, out discarded);
            var discardedCards = W84LastDigDiscarded.ToList();
            // 49027 묵은 원한 — 강제 반응: 실제로 버린 카드 1장마다 피해 1
            Card obl = Play.FirstOrDefault(c => c.Def != null && c.Def.Code == "49027");
            if (obl != null && discarded > 0 && !GameEnded)
            {
                Say($"묵은 원한: 버린 카드 {discarded}장 → 피해 {discarded}");
                DealDamage(Identity, discarded, false, "묵은 원한");
            }
            if (GameEnded) return;
            // 49004 갑옷 — 선택 반응: 버린 아이콘 종류마다 이번 라운드 +1
            Card armor = Play.FirstOrDefault(c => c.Def != null && c.Def.Code == "49004" && !IsTextBlanked(c));
            if (armor != null && discarded > 0)
            {
                var types = new List<string>();
                foreach (Card d in discardedCards)
                {
                    if (d == null || d.Def == null || d.Def.Res == null) continue;
                    foreach (string r in d.Def.Res)
                        if ((r == "mental" || r == "physical" || r == "energy") && !types.Contains(r)) types.Add(r);
                }
                // 아이콘 검사 문구 명시 — 종류는 한국어로 적고, [wild]는
                // 어느 종류로도 세지 않음을 밝힌다.
                bool wildExcluded = discardedCards.Any(d => d != null && d.Def != null
                    && d.Def.Res != null && d.Def.Res.Contains("wild"));
                string typeLabel = string.Join("·", types.Select(ResName));
                if (types.Count > 0)
                {
                    var ap = new ChoicePrompt
                    {
                        Title = "매그니토의 갑옷",
                        Message = $"버린 아이콘 종류 {typeLabel} — 이번 라운드 수치 보정을 받을까요?"
                            + (wildExcluded ? " ([wild]는 어느 종류로도 세지 않습니다)" : ""),
                        PreviewCode = "49004",
                        CancelLabel = "넘어간다"
                    };
                    ap.Add("보정을 받는다", armor, "반응");
                    if (Choose(ap) == 0)
                    {
                        if (types.Contains("mental")) W84MagnetoArmorThw += 1;
                        if (types.Contains("physical")) W84MagnetoArmorAtk += 1;
                        if (types.Contains("energy")) W84MagnetoArmorDef += 1;
                        Say($"매그니토의 갑옷: 버린 아이콘 종류 {typeLabel} → 이번 라운드 보정"
                            + (wildExcluded ? " ([wild] 제외)" : ""));
                    }
                }
                else if (wildExcluded)
                    Say("매그니토의 갑옷: 버린 카드에 [wild]만 있어 보정 종류가 없습니다. ([wild]는 어느 종류로도 세지 않음)");
            }
            // 49005 망토 — 선택 반응: 소진해 매그니토 준비
            Card cape = Play.FirstOrDefault(c => c.Def != null && c.Def.Code == "49005" && !c.Exhausted && !IsTextBlanked(c));
            if (cape != null && !GameEnded)
            {
                var p = new ChoicePrompt
                {
                    Title = "매그니토의 망토",
                    Message = "자기 끌어당기기를 해결했습니다. 망토를 소진해 매그니토를 준비시킬까요?",
                    PreviewCode = "49005",
                    CancelLabel = "넘어간다"
                };
                p.Add("소진하고 준비", cape, "반응");
                if (Choose(p) == 0)
                {
                    cape.Exhausted = true;
                    TryReady(Identity, "매그니토의 망토", Active);
                }
            }
            Ui.Refresh();
        }

        /// <summary>49002 소행성 M — 일상 행동: [[자성]] 카드를 덱에 섞고 피해 1 치료.</summary>
        public void W84AsteroidMAction(Card support)
        {
            if (support == null || GameEnded) return;
            if (IsTextBlanked(support)) { Say(TextBlankBlock(support)); Ui.Sound(SoundKind.Deny); return; }
            if (Form != Form.AlterEgo) { Say("소행성 M: 일상 형태에서만 쓸 수 있습니다."); Ui.Sound(SoundKind.Deny); return; }
            if (support.Exhausted) { Say("소행성 M이 이미 소진되었습니다."); Ui.Sound(SoundKind.Deny); return; }
            Card mag = null;
            for (int i = Discard.Count - 1; i >= 0; i--)
                if (W84IsMagnetic(Discard[i])) { mag = Discard[i]; break; }
            support.Exhausted = true;
            if (mag != null)
            {
                Discard.Remove(mag);
                ResetCard(mag);
                mag.Zone = Zone.Deck;
                Deck.Add(mag);
                Shuffle(Deck);
                Say($"소행성 M: {Josa.QEul(mag.Name)} 덱에 섞고 피해 1점을 치료합니다.");
            }
            else Say("소행성 M: 버린 더미에 [[자성]] 카드가 없어 피해 1점만 치료합니다.");
            Heal(Identity, 1);
            Ui.Refresh();
        }

        /// <summary>49004 매그니토의 갑옷 보정(이번 라운드).</summary>
        public int W84HeroThwStatic(PlayerState p)
        {
            if (p == null || !W84IsMagneto(p)) return 0;
            return W84MagnetoArmorThw;
        }

        public int W84HeroAtkStatic(PlayerState p)
        {
            if (p == null || !W84IsMagneto(p)) return 0;
            return W84MagnetoArmorAtk;
        }

        public int W84HeroDefStatic(PlayerState p)
        {
            if (p == null || !W84IsMagneto(p)) return 0;
            return W84MagnetoArmorDef;
        }

        /// <summary>구간47 A1 — "Hero Action"/"Hero Response" 능력 라벨이 본문에 있는가.
        /// 단순 문자열 검색은 인용·부정 문맥까지 걸리므로 라벨 형태(콜론 앞)로 좁힌다.</summary>
        public static bool W84HasHeroActionOrResponseText(CardDef def)
        {
            if (def == null || string.IsNullOrEmpty(def.TextEn)) return false;
            return System.Text.RegularExpressions.Regex.IsMatch(def.TextEn,
                @"(?:<b>\s*)?Hero (?:Action|Response)\s*(?:</b>)?\s*(?:\([^)]*\))?\s*:");
        }

        /// <summary>49008 전자기 폭발 — 위협 3, 마지막 위협을 제거했으면 플레이에 있는
        /// "히어로 행동"/"히어로 반응" 장착물 1장을 버릴 수 있다(적·아군·음모 어디에 붙었든).</summary>
        public void W84ElectromagneticBlast()
        {
            Card scheme = PickSchemeForThreatRemoval(3, true);
            if (scheme == null) return;
            int before = SchemeThreatOf(scheme);
            Say($"전자기 폭발: '{scheme.Name}'에서 위협 3 제거");
            RemoveThreat(scheme, 3, "전자기 폭발", ThreatRemovalSource.HeroThwart);
            if (GameEnded || before <= 0 || before > 3) return;
            if (SchemeThreatOf(scheme) > 0) return;   // 제거가 막혔으면 마지막 위협을 제거한 것이 아니다
            var attach = new List<Card>();
            var hosts = new List<Card>();
            hosts.AddRange(Enemies);
            if (MainScheme != null) hosts.Add(MainScheme);
            hosts.AddRange(SideSchemes);
            foreach (PlayerState pl in Players)
            {
                if (pl == null) continue;
                if (pl.Identity != null) hosts.Add(pl.Identity);
                hosts.AddRange(pl.Play);
            }
            foreach (Card h in hosts.Distinct())
                attach.AddRange(h.Attachments.Where(a => a.Def != null && !a.Def.Permanent && !a.FaceDown && // 영속 제외
                    W84HasHeroActionOrResponseText(a.Def)));   // 구간47 A1 — 능력 라벨 형태만(문자열 오탐 방지)
            if (attach.Count == 0) return;
            var p = new ChoicePrompt
            {
                Title = "전자기 폭발",
                Message = "음모의 마지막 위협을 제거했습니다. \"히어로 행동\"·\"히어로 반응\" 장착물 1장을 버릴까요?",
                PreviewCode = "49008",
                CancelLabel = "넘어간다"
            };
            p.Add("버린다", attach[0], "장착물");
            if (Choose(p) != 0) return;
            Card pick = attach.Count == 1 ? attach[0] : PickCharacter("전자기 폭발 — 버릴 장착물", attach);
            if (pick == null) return;
            PlayerState owner = pick.Owner != null && Players.Contains(pick.Owner) ? pick.Owner : Active;
            using (As(owner)) DiscardFromPlay(pick, "전자기 폭발");
            Say($"전자기 폭발: {Josa.QEul(pick.Name)} 버립니다.");
            Ui.Refresh();
        }

        /// <summary>49009 금속 파편 — 피해 7, 격파하면 강인함.</summary>
        public void W84MetalShards()
        {
            Card target = W84CannotAttackVillain(Active)
                ? PickEnemy("금속 파편 — 피해 7점을 줄 적", false, true)
                : PickEnemy("금속 파편 — 피해 7점을 줄 적");
            if (target == null) return;
            Say($"금속 파편: {target.Name}에게 피해 7점");
            Ui.Animate(AnimKind.HeroStrike, target.Uid, "7");
            Ui.Pause(240);
            StrikeAndRetaliate(Identity, target, 7, "금속 파편", true);
            if (!GameEnded && !Enemies.Contains(target))
            {
                AddStatus(Identity, Status.Tough, "강인함");
                Say("금속 파편: 적을 격파해 강인함 상태 카드를 얻습니다.");
            }
            Ui.Refresh();
        }

        /// <summary>49010 자기 미사일 — 금속에 휘감긴 하수인을 버리고 적에게 피해 5 + 기절.
        /// [[공격]] 특성이 없는 피해 효과라 경호를 무시하고 보복도 받지 않는다.</summary>
        public void W84MagneticMissile()
        {
            var cands = Minions.Where(m => m.Attachments.Any(a => a.Def != null && a.Def.Code == "49007")).ToList();
            if (cands.Count == 0) { Say("자기 미사일: 금속에 휘감기다가 장착된 하수인이 없습니다."); Ui.Sound(SoundKind.Deny); return; }
            Card victim = cands.Count == 1 ? cands[0] : PickCharacter("자기 미사일 — 버릴 하수인", cands);
            if (victim == null) return;
            Card target = PickEnemy("자기 미사일 — 피해 5점을 줄 적", true, true, true, new List<Card> { victim });
            if (target == null) return;
            // 항목10 — 사이오닉 방패가 있으면 버림 대신 치료하고 피해는 진행한다.
            bool victimSaved = W65PsionicShieldSave(victim);
            // 비용: 휘감긴 하수인과 그 장착물을 모두 버린다(격파가 아니므로 승리 점수 없음).
            foreach (Card a in victimSaved ? new List<Card>() : victim.Attachments.ToList())
            {
                victim.Attachments.Remove(a);
                a.Host = null;
                PlayerState aOwner = a.Owner != null && Players.Contains(a.Owner) ? a.Owner : Active;
                ResetCard(a);
                if (a.Def != null && a.Def.Faction == Faction.Encounter)
                {
                    a.Zone = Zone.EncounterDiscard;
                    EncounterDiscard.Add(a);
                }
                else
                {
                    a.Zone = Zone.Discard;
                    aOwner.Discard.Add(a);
                }
            }
            if (!victimSaved)
            {
                Minions.Remove(victim);
                ResetCard(victim);
                victim.Zone = Zone.EncounterDiscard;
                EncounterDiscard.Add(victim);
                Say($"자기 미사일: {Josa.Eul(victim.Name)} 버립니다.");
            }
            if (GameEnded || !Enemies.Contains(target)) return;
            Say($"자기 미사일: {target.Name}에게 피해 5점 (기절)");
            DealDamage(target, 5, false, "자기 미사일", true);
            if (!GameEnded && EnemyAsSameCharacter(target) != null) AddStatus(target, Status.Stunned, "기절");
            Ui.Refresh();
        }

        // ══════════════════════════════════════════════ 매그니토 동료 · 성향

        /// <summary>49012 M — 선택 반응: M보다 남은 체력이 적은 하수인 1명을 격파한다(강인함 무관).</summary>
        public void W84MEnter(Card ally)
        {
            if (ally == null || GameEnded || IsTextBlanked(ally)) return;
            var cands = Minions.Where(m => m.Def != null && (m.MaxHp - m.Damage) < (ally.MaxHp - ally.Damage)).ToList();
            if (cands.Count == 0) { Say("M: M보다 남은 체력이 적은 하수인이 없습니다."); return; }
            var prompt = new ChoicePrompt
            {
                Title = "M",
                Message = "M이 플레이에 들어왔습니다. M보다 남은 체력이 적은 하수인 1명을 격파할까요?",
                PreviewCode = "49012",
                CancelLabel = "넘어간다"
            };
            prompt.Add("격파한다", ally, "반응");
            if (Choose(prompt) != 0) return;
            Card target = cands.Count == 1 ? cands[0] : PickCharacter("M — 격파할 하수인", cands);
            if (target == null || !Minions.Contains(target)) return;
            Say($"M: {Josa.Eul(target.Name)} 격파합니다.");
            DefeatMinion(target);
            Ui.Refresh();
        }

        /// <summary>49013 키드 오메가 — 선택 반응: [energy] 소비해 적 각각 피해 1, 또는 [mental] 소비해 음모 각각 위협 1 제거.</summary>
        public void W84KidOmegaEnter(Card ally)
        {
            if (ally == null || GameEnded || IsTextBlanked(ally)) return;
            bool canEnergy = BuildPaymentOptions(null).Any(o => o.Type == "energy" || o.Type == "wild");
            bool canMental = BuildPaymentOptions(null).Any(o => o.Type == "mental" || o.Type == "wild");
            if (!canEnergy && !canMental) { Say("키드 오메가: 소비할 자원이 없습니다."); return; }
            var p = new ChoicePrompt
            {
                Title = "키드 오메가",
                Message = "하나를 고르세요.",
                PreviewCode = "49013",
                CancelLabel = "넘어간다"
            };
            if (canEnergy) p.Add("[energy] 자원을 소비 — 적 각각에게 피해 1", "energy", "반응");   // 구간47 E8 — 종류는 Tag로
            if (canMental) p.Add("[mental] 자원을 소비 — 음모 각각에서 위협 1 제거", "mental", "반응");
            int pick = Choose(p);
            if (pick < 0 || pick >= p.Options.Count) return;
            string kind = p.Options[pick].Tag as string;
            if (!W84PayOne("키드 오메가", kind)) return;
            if (kind == "energy")
            {
                foreach (Card e in Enemies.ToList())
                {
                    if (GameEnded) return;
                    if (Enemies.Contains(e)) DealDamage(e, 1, false, "키드 오메가", true);
                }
            }
            else
            {
                if (MainScheme != null && SchemeThreatOf(MainScheme) > 0)
                    RemoveThreat(MainScheme, 1, "키드 오메가", ThreatRemovalSource.Direct);
                foreach (Card sc in VisibleSideSchemes()) // 구간11 재검수 B: 음모 각각(3B 중복 제외)
                    if (sc != null && SchemeThreatOf(sc) > 0)
                        RemoveThreat(sc, 1, "키드 오메가", ThreatRemovalSource.Direct);
            }
            Ui.Refresh();
        }

        /// <summary>종류 1개(또는 만능) 자원을 낸다. 냈으면 true.</summary>
        public bool W84PayOne(string title, string type)
        {
            var req = new PaymentRequest
            {
                Title = title,
                CardKo = title,
                Card = null,
                PlayingCard = null,
                Cost = 1
            };
            var opts = BuildPaymentOptions(null).Where(o => o.Type == type || o.Type == "wild").ToList();
            if (opts.Count == 0) { Say($"{title}: 낼 {PaymentRules.Describe(type == "energy" ? "e" : "m")} 자원이 없습니다."); return false; }
            req.Options.AddRange(opts);
            PaymentResult pay = Pay(req);
            if (pay == null || pay.Cancelled) return false;
            ApplyPayment(pay, 1);
            return true;
        }

        /// <summary>49014 피닉스 — 선택 반응: [[엑스맨]] 동료 1명(자신 포함)을 준비시키고 피해 1 치료.</summary>
        public void W84PhoenixEnter(Card ally)
        {
            if (ally == null || GameEnded || IsTextBlanked(ally)) return;
            var cands = AllPlay.Where(c => c.Def != null && c.Def.Kind == CardType.Ally && HasTrait(c, "X-Men")).ToList();
            if (cands.Count == 0) { Say("피닉스: 준비시킬 [[엑스맨]] 동료가 없습니다."); return; }
            var prompt = new ChoicePrompt
            {
                Title = "피닉스",
                Message = "피닉스가 플레이에 들어왔습니다. [[엑스맨]] 동료 1명을 준비시키고 피해 1점을 치료할까요?",
                PreviewCode = "49014",
                CancelLabel = "넘어간다"
            };
            prompt.Add("사용한다", ally, "반응");
            if (Choose(prompt) != 0) return;
            Card target = cands.Count == 1 ? cands[0] : PickCharacter("피닉스 — 준비시킬 [[엑스맨]] 동료", cands);
            if (target == null) return;
            TryReady(target, "피닉스", Active);
            Heal(target, 1);
            Say($"피닉스: {Josa.QEul(target.Name)} 준비시키고 피해 1점을 치료합니다.");
            Ui.Refresh();
        }

        /// <summary>49015 사이클롭스 — 선택 반응: 적 1명을 골라 이번 단계 그 적이 각 공격으로 받는 피해 +1.</summary>
        public void W84CyclopsEnter(Card ally)
        {
            if (ally == null || GameEnded || IsTextBlanked(ally)) return;
            if (!Enemies.Any()) return;
            var prompt = new ChoicePrompt
            {
                Title = "사이클롭스",
                Message = "사이클롭스가 플레이에 들어왔습니다. 적 1명을 골라 이번 단계 그 적이 각 공격으로 받는 피해를 1 늘릴까요?",
                PreviewCode = "49015",
                CancelLabel = "넘어간다"
            };
            prompt.Add("사용한다", ally, "반응");
            if (Choose(prompt) != 0) return;
            Card target = PickEnemy("사이클롭스 — 이번 단계 피해 +1 대상", true, true, true);
            if (target == null) return;
            W84CyclopsTargets.Add(target);
            Say($"사이클롭스: 이번 단계 {Josa.Iga(target.Name)} 공격으로 받는 피해 +1");
            Ui.Refresh();
        }

        /// <summary>49035 블링! — [[뮤턴트]]·[[엑스맨]] 아이덴티티면 강인함을 얻는다(등장 시).</summary>
        public void W84BlingEnter(Card ally)
        {
            if (ally == null || GameEnded || IsTextBlanked(ally)) return;
            PlayerState owner = ControllerOf(ally) ?? ally.Owner ?? Active;
            if (owner == null || owner.Identity == null) return;
            if (!HasTrait(owner.Identity, "Mutant") && !HasTrait(owner.Identity, "X-Men")) return;
            AddStatus(ally, Status.Tough, "강인함");
            Say("블링!: 강인함을 얻습니다.");
            Ui.Refresh();
        }

        /// <summary>49021 화이트 퀸 — 선택 반응: 캐릭터 1명에서 상태 카드 1장을 버린다.</summary>
        public void W84WhiteQueenEnter(Card ally)
        {
            if (ally == null || GameEnded || IsTextBlanked(ally)) return;
            var cands = new List<Card>();
            foreach (Card e in Enemies)
                if (e.Stunned || e.Confused || e.Tough) cands.Add(e);
            foreach (PlayerState pl in Players)
            {
                if (pl == null) continue;
                if (pl.Identity != null && (pl.Identity.Stunned || pl.Identity.Confused || pl.Identity.Tough)) cands.Add(pl.Identity);
                cands.AddRange(pl.Play.Where(c => c.Def != null && c.Def.Kind == CardType.Ally &&
                    (c.Stunned || c.Confused || c.Tough)));
            }
            if (cands.Count == 0) { Say("화이트 퀸: 버릴 상태 카드가 없습니다."); return; }
            var prompt = new ChoicePrompt
            {
                Title = "화이트 퀸",
                Message = "화이트 퀸이 플레이에 들어왔습니다. 캐릭터 1명에서 상태 카드 1장을 버릴까요?",
                PreviewCode = "49021",
                CancelLabel = "넘어간다"
            };
            prompt.Add("사용한다", ally, "반응");
            if (Choose(prompt) != 0) return;
            Card target = cands.Count == 1 ? cands[0] : PickCharacter("화이트 퀸 — 상태 카드를 버릴 캐릭터", cands);
            if (target == null) return;
            var kinds = new List<string>();
            if (target.Stunned) kinds.Add("stunned");
            if (target.Confused) kinds.Add("confused");
            if (target.Tough) kinds.Add("tough");
            string kind = kinds[0];
            if (kinds.Count > 1)
            {
                var kp = new ChoicePrompt
                {
                    Title = "화이트 퀸",
                    Message = $"{target.Name}에서 버릴 상태 카드를 고르세요.",
                    PreviewCode = "49021",
                    Cancelable = false
                };
                foreach (string k in kinds)
                    kp.Add(k == "stunned" ? "기절" : k == "confused" ? "혼란" : "강인함", null, k);
                int ki = Choose(kp);
                if (ki >= 0 && ki < kp.Options.Count) kind = kp.Options[ki].Tag as string;
            }
            if (kind == "stunned")
            {
                if (target.StunCards > 0) target.StunCards--;
                if (target.StunCards <= 0) target.Status &= ~Status.Stunned;
            }
            else if (kind == "confused")
            {
                if (target.ConfuseCards > 0) target.ConfuseCards--;
                if (target.ConfuseCards <= 0) target.Status &= ~Status.Confused;
            }
            else StripTough(target);
            Say($"화이트 퀸: {target.Name}의 상태 카드 1장을 버립니다.");
            Ui.Refresh();
        }

        /// <summary>49016 쓰러지지 않아 — 일상 행동: 이 카드를 버려 버린 더미의 [[엑스포스]]·[[엑스맨]] 동료를 손으로.</summary>
        public void W84WontStayDownAction(Card support)
        {
            if (support == null || GameEnded) return;
            if (IsTextBlanked(support)) { Say(TextBlankBlock(support)); Ui.Sound(SoundKind.Deny); return; }
            if (Form != Form.AlterEgo) { Say("쓰러지지 않아: 일상 형태에서만 쓸 수 있습니다."); Ui.Sound(SoundKind.Deny); return; }
            Card found = W84TakeFromDiscard("쓰러지지 않아",
                c => c.Def.Kind == CardType.Ally && (HasTrait(c, "X-Force") || HasTrait(c, "X-Men")));
            if (found == null) { Say("쓰러지지 않아: 버린 더미에 해당 동료가 없습니다."); return; }
            DiscardFromPlay(support, "쓰러지지 않아");
            Ui.Refresh();
        }

        /// <summary>49017 정면 대결 — 하수인이 버려질 때까지 조우 덱을 버려 그 하수인을 교전 상태로
        /// 플레이에 놓고(공개가 아니다 — 공개될 때·쇄도 없음, 신속은 발동), 손의 동료를 비용 -3으로 플레이한다.</summary>
        public void W84SquaredOff()
        {
            Card minion = null;
            int guard = 0;
            while (guard++ < 60 && EncounterDeck.Count > 0)
            {
                Card c = EncounterDeck[0];
                EncounterDeck.RemoveAt(0);
                if (c.Def != null && c.Def.Kind == CardType.Minion) { minion = c; break; }
                ToEncounterDiscard(c);
            }
            if (minion == null)
            {
                Say("정면 대결: 조우 덱에 하수인이 없습니다.");
                ResetEncounterDeckIfEmpty();
                return;
            }
            ResetEncounterDeckIfEmpty();
            PutMinion(minion, false);
            if (GameEnded) return;
            var allies = Hand.Where(c => c.Def != null && c.Def.Kind == CardType.Ally).ToList();
            if (allies.Count == 0) { Say("정면 대결: 손에 동료가 없습니다."); return; }
            Card pick = allies.Count == 1 ? allies[0] : PickCharacter("정면 대결 — 비용 -3으로 낼 동료", allies);
            if (pick == null) return;
            int beforeDiscount = NextAllyDiscount;
            NextAllyDiscount += 3;
            PlayCard(pick);
            // 플레이가 취소·실패했으면 할인을 남기지 않는다(다음 동료에 새지 않게).
            if (Hand.Contains(pick)) NextAllyDiscount = beforeDiscount;
            Ui.Refresh();
        }

        /// <summary>49018 고귀한 희생 — 동료를 버리고 그 체력만큼 치료 + 강인함.</summary>
        public void W84NobleSacrifice()
        {
            // 봇 검수 — '의원 찾기'에 붙은 로버트 켈리는 어느 플레이어의 조종도 아니므로
            // "조종하는 동료"를 버리는 이 카드의 대상이 될 수 없다(32063a 셋업 문구).
            var cands = Play.Where(c => c.Def != null && !c.Def.Permanent && c.Def.Kind == CardType.Ally &&
                                        !(c.Def.Code == "32066" && c.Host != null)).ToList(); // 영속 제외
            if (cands.Count == 0) { Say("고귀한 희생: 버릴 동료가 없습니다."); Ui.Sound(SoundKind.Deny); return; }
            Card ally = cands.Count == 1 ? cands[0] : PickCharacter("고귀한 희생 — 버릴 동료", cands);
            if (ally == null) return;
            int hp = ally.Def != null ? ally.Def.Hp : 0;
            DiscardPlayerCard(ally);
            Heal(Identity, hp);
            AddStatus(Identity, Status.Tough, "강인함");
            Say($"고귀한 희생: {Josa.QEul(ally.Name)} 버려 피해 {hp}점을 치료하고 강인함을 얻습니다.");
            Ui.Refresh();
        }

        /// <summary>49019 "넌 할 수 있어!" — 히어로 반응: 기본 저지·공격으로 소진한 뒤 동료를 버려
        /// 그 동료의 대응 능력치를 이번 사용에 더하고 히어로를 준비시킨다.
        /// 기본 능력 수치 계산 지점에서 제시해 보정값을 돌려주고, 준비는 사용이 끝난 뒤 적용한다.</summary>
        public bool W84YouGotThisReadyPending;

        public int W84OfferYouGotThis(bool attack)
        {
            if (GameEnded || Form != Form.Hero) return 0;
            int bonus = 0;
            int guard = 0;
            while (!GameEnded && guard++ < 3)
            {
                var ev = HandLikeCards().FirstOrDefault(c => c.Def != null && c.Def.Code == "49019");
                if (ev == null) break;
                var allies = Play.Where(c => c.Def != null && !c.Def.Permanent && c.Def.Kind == CardType.Ally).ToList(); // 영속 제외
                if (allies.Count == 0) break;
                var prompt = new ChoicePrompt
                {
                    Title = "\"넌 할 수 있어!\"",
                    Message = $"기본 {(attack ? "공격" : "저지")}을 합니다. 동료 1명을 버려 그 동료의 {(attack ? "공격력" : "저지력")}을 이번 사용에 더하고 히어로를 준비시킬까요?",
                    PreviewCode = "49019",
                    CancelLabel = "넘어간다"
                };
                prompt.Add("사용한다", ev, "히어로 반응");
                if (Choose(prompt) != 0) break;
                Card ally = allies.Count == 1 ? allies[0] : PickCharacter("\"넌 할 수 있어!\" — 버릴 동료", allies);
                if (ally == null) break;
                int power = attack ? AllyAtk(ally) : AllyThw(ally);
                if (!MtsPayAndDiscard(ev, "\"넌 할 수 있어!\"")) break;
                DiscardPlayerCard(ally);
                bonus += power;
                W84YouGotThisReadyPending = true;
                Say($"\"넌 할 수 있어!\": {Josa.QEul(ally.Name)} 버려 이번 사용 +{power}, 히어로를 준비시킵니다.");
            }
            return bonus;
        }

        /// <summary>기본 능력 사용이 끝난 뒤 — "넌 할 수 있어!"의 준비를 적용한다.</summary>
        public void W84AfterBasicPower()
        {
            if (!W84YouGotThisReadyPending) return;
            W84YouGotThisReadyPending = false;
            if (GameEnded || Identity == null) return;
            TryReady(Identity, "\"넌 할 수 있어!\"", Active);
            Ui.Refresh();
        }

        /// <summary>49020 신병 모집 격파 — 각 플레이어가 따로 빼 둔 [[뉴]] 동료 1명을 골라 손에 넣는다.</summary>
        public void W84NewRecruitsDefeat()
        {
            foreach (PlayerState pl in LivingPlayersFromFirst())
            {
                if (GameEnded) break;
                using (As(pl))
                {
                    var cands = SetAside.Where(c => c.Def != null && c.Def.Kind == CardType.Ally && HasTrait(c, "New")).ToList();
                    if (cands.Count == 0) continue;
                    Card pick = cands.Count == 1 ? cands[0] : PickCharacter("신병 모집 — 손에 넣을 [[뉴]] 동료", cands);
                    if (pick == null) continue;
                    SetAside.Remove(pick);
                    ResetCard(pick);
                    pick.Zone = Zone.Hand;
                    pick.Owner = pl;
                    EnterHand(pl, pick);
                    Say($"신병 모집: {Josa.QEul(pick.Name)} 손에 넣습니다.");
                }
            }
            Ui.Refresh();
        }

        /// <summary>49022 과거와 대면 — 네메시스 하수인을 찾아 공개 → 히어로 준비 + 3장 뽑기,
        /// 이번 단계 빌런 공격 불가, 이 카드는 게임에서 제거한다. 이미 플레이에 있으면 공개할 수 없어
        /// 화살표 뒤 효과도 해결되지 않는다(플레이 차단도 함께 건다).</summary>
        public void W84FaceThePast(Card card = null)
        {
            string nemCode = null;
            foreach (HeroDeckInfo h in CardDatabase.HeroDecks)
                if (HeroDef != null && h.Hero == HeroDef.Code) nemCode = h.NemesisMinion;
            if (string.IsNullOrEmpty(nemCode)) { Say("과거와 대면: 이 영웅의 네메시스 하수인을 찾을 수 없습니다."); return; }
            if (Minions.Any(m => m.Def != null && m.Def.Code == nemCode))
            {
                Say("과거와 대면: 네메시스 하수인이 이미 플레이에 있어 공개할 수 없습니다.");
                return;
            }
            Card nem = SetAside.FirstOrDefault(c => c.Def != null && c.Def.Code == nemCode)
                   ?? EncounterDeck.FirstOrDefault(c => c.Def != null && c.Def.Code == nemCode)
                   ?? EncounterDiscard.FirstOrDefault(c => c.Def != null && c.Def.Code == nemCode);
            if (nem == null)
            {
                Say("과거와 대면: 네메시스 하수인을 찾지 못했습니다.");
                return;
            }
            bool searchedDeck = EncounterDeck.Contains(nem);
            SetAside.Remove(nem);
            EncounterDeck.Remove(nem);
            EncounterDiscard.Remove(nem);
            if (searchedDeck) Shuffle(EncounterDeck);   // 덱을 탐색했으면 섞는다
            ResetCard(nem);
            RevealDealtEncounterCard(nem, "과거와 대면", Active);
            Say($"과거와 대면: 네메시스 하수인 {Josa.QEul(nem.Name)} 찾았습니다.");
            if (GameEnded) return;
            if (Identity != null && Identity.Exhausted) TryReady(Identity, "과거와 대면", Active);
            DrawToHand(3);
            W84CannotAttackVillainPlayers.Add(Active);
            Card me = card ?? Discard.FirstOrDefault(c => c.Def != null && c.Def.Code == "49022")
                      ?? HandLikeCards().FirstOrDefault(c => c.Def != null && c.Def.Code == "49022");
            if (me != null)
            {
                Hand.Remove(me);
                Discard.Remove(me);
                me.Zone = Zone.Removed;
            }
            Say("과거와 대면: 이번 단계에는 빌런을 공격할 수 없습니다. 이 카드를 게임에서 제거합니다.");
            Ui.Refresh();
        }

        /// <summary>49023 능숙한 집중 — 히어로 행동: 소진해 이번 턴 다음 [[초능력]] 카드 비용 -1(플레이어별·누적).</summary>
        public void W84DeftFocusAction(Card up)
        {
            if (up == null || GameEnded) return;
            if (IsTextBlanked(up)) { Say(TextBlankBlock(up)); Ui.Sound(SoundKind.Deny); return; }
            if (up.Exhausted) { Say("능숙한 집중이 이미 소진되었습니다."); Ui.Sound(SoundKind.Deny); return; }
            if (Form != Form.Hero) { Say("능숙한 집중은 히어로 형태에서만 쓸 수 있습니다."); Ui.Sound(SoundKind.Deny); return; }
            up.Exhausted = true;
            // 정리2 묶음2 C12 — 플레이어별 공용 저장소에 쌓는다(16024와 동일).
            PlayerState owner = ControllerOf(up) ?? Active;
            AddDeftFocusDiscount(owner);
            Say("능숙한 집중: 이번 턴 다음 [[초능력]] 카드의 비용 -1");
            Ui.Refresh();
        }

        /// <summary>정리2 묶음2 C12 — 비용 감소는 GmwCostReduction이 공용 저장소로
        /// 계산한다. 이 메서드는 기존 호출·테스트용 조회로만 남긴다(이중 차감 금지).</summary>
        public int W84DeftFocusCostReduction(CardDef def)
        {
            if (def == null || Active == null) return 0;
            return IsSuperpowerCard(def) ? DeftFocusDiscountFor(Active) : 0;
        }

        /// <summary>정리2 묶음2 C12 — 소모는 GmwConsumeDiscounts가 공용으로 한다.</summary>
        public void W84ConsumeDeftFocus(CardDef played)
        {
            if (played == null || Active == null) return;
            if (!IsSuperpowerCard(played)) return;
            ExpireDeftFocusDiscount(Active);
        }

        /// <summary>49037 원자의 아이들 — 특성 부여는 RefreshGrantedTraitsCore의 W84RefreshChildrenTraits가
        /// 상시 재계산한다(등장·이탈·본문 무효에 자동 대응). 여기서는 즉시 반영만 한다.</summary>
        public void W84AfterCardPlayedTraits(Card card)
        {
            if (card == null || card.Def == null || card.Def.Code != "49037") return;
            RefreshGrantedTraits();
            Say("원자의 아이들: 조종 중인 [[엑스팩터]]·[[엑스포스]]·[[엑스맨]] 캐릭터가 세 특성을 모두 얻습니다.");
            Ui.Refresh();
        }

        // ══════════════════════════════════════════════ 매그니토 네메시스 · 헬파이어

        /// <summary>49028 엑소더스 · 49031 프렌지 — 공격한 뒤 덱을 버린다.
        /// 엑소더스는 인쇄 공격력이 아니라 부스트·보정을 포함한 총 공격력만큼 버린다.</summary>
        public void W84AfterMinionAttack(Card minion, bool dealt, int totalAtk = -1)
        {
            if (GameEnded || minion == null || minion.Def == null) return;
            switch (minion.Def.Code)
            {
                case "47024":   // 내니
                    W84NannyAfterAttack(minion);
                    break;
                case "49028":
                    if (!IsTextBlanked(minion))
                        W84DiscardDeckTop(Math.Max(0, totalAtk >= 0 ? totalAtk : minion.Def.Atk), "엑소더스");
                    break;
                case "49031":
                    if (!IsTextBlanked(minion)) W84DiscardDeckTop(2, "프렌지");
                    break;
                case "49038":   // 세바스찬 쇼 — 공격받은 뒤는 StrikeAndRetaliate 큐에서 처리
                    break;
            }
        }

        public void W84DiscardDeckTop(int n, string source)
        {
            int discarded = 0;
            for (int i = 0; i < n; i++)
            {
                if (Deck.Count == 0 && !RefillPlayerDeckIfEmpty()) break;
                if (Deck.Count == 0) break;
                Card c = TopDiscardCandidate();   // 봇 검수(별건) — 공용 덱 위 버리기(거울의 미로·재순환·반응)
                if (c == null) break;
                discarded++;
            }
            if (discarded > 0) Say($"{source}: 덱 맨 위 {discarded}장을 버립니다.");
            Ui.Refresh();
        }

        /// <summary>49029 뮤턴트 순교자 격파 — 격파한 플레이어가 덱 위 9장을 버린다.</summary>
        public void W84MartyrDefeat(PlayerState credit)
        {
            PlayerState p = credit ?? Active;
            using (As(p)) W84DiscardDeckTop(9, "뮤턴트 순교자");
        }

        /// <summary>49030 파비안 코르테스 격파 — 4장. ★부스트도 4장.</summary>
        public void W84FabianDefeat(PlayerState credit)
        {
            PlayerState p = credit ?? Active;
            using (As(p)) W84DiscardDeckTop(4, "파비안 코르테스");
        }

        /// <summary>49032 분노한 아콜라이트 — 플레이어와 교전 중인 [[아콜라이트]] 하수인 각각이
        /// 그 플레이어 상대로 활성화한다. 아무도 활성화하지 않으면 조우 덱에서 [[아콜라이트]]
        /// 하수인이 버려질 때까지 버리고 그 하수인을 공개한다.</summary>
        public void W84AngryAcolyte()
        {
            var apos = Minions.Where(m => m.Def != null && m.EngagedWith != null && HasTrait(m, "Acolyte")).ToList();
            bool anyActivated = false;
            foreach (Card m in apos)
            {
                if (GameEnded) return;
                if (!Minions.Contains(m) || m.EngagedWith == null) continue;
                // 금속에 휘감긴 하수인은 활성화할 수 없다 — 활성화로 세지 않는다.
                // 소진한 하수인은 카드 효과 활성화를 한다(2026-12-24 결정).
                if (W84WrappedInMetal(m)) continue;
                PlayerState target = m.EngagedWith;
                using (As(target))
                {
                    Say($"분노한 아콜라이트: {Josa.Iga(m.Name)} 활성화합니다.");
                    MinionAttack(m);
                }
                // 구간48 P4 — 기절·혼란·완전 동결 등으로 활성화가 취소되면
                // "이렇게 활성화한 하수인"으로 세지 않아 폴백이 뜬다.
                if (SmMinionActivationProceeded) anyActivated = true;
            }
            if (anyActivated || GameEnded) { Ui.Refresh(); return; }
            int guard = 0;
            while (guard++ < 80 && EncounterDeck.Count > 0)
            {
                Card c = EncounterDeck[0];
                EncounterDeck.RemoveAt(0);
                if (c.Def != null && c.Def.Kind == CardType.Minion && HasTrait(c, "Acolyte"))
                {
                    ResetEncounterDeckIfEmpty();
                    RevealDealtEncounterCard(c, "분노한 아콜라이트", Active);
                    return;
                }
                ToEncounterDiscard(c);
            }
            ResetEncounterDeckIfEmpty();
            Ui.Refresh();
        }

        /// <summary>49038 세바스찬 쇼 — 공격받은 뒤 뒷면 부스트 카드 1장을 얻고,
        /// 이번 단계 다시 공격받을 수 없다(활성화 자체는 막지 않는다).</summary>
        public void W84AfterSebastianShawAttacked(Card minion)
        {
            if (minion == null || minion.Def == null || minion.Def.Code != "49038" || GameEnded) return;
            if (!Minions.Contains(minion) || IsTextBlanked(minion)) return;
            Card b = TopEncounter();
            if (b != null)
            {
                // 구간48 E3 — 뒷면 부스트 정식 보관소(FacedownBoosts+SetAside, 솔루스 30037 형식).
                // Attachments+Zone.Play로 두면 다음 활성화 부스트 판정(W5FHasFacedownBoost)에서 빠진다.
                b.Zone = Zone.SetAside;
                b.FaceDown = true;
                b.Host = minion;
                minion.FacedownBoosts.Add(b);
            }
            W84ShawAttackedThisPhase.Add(minion);
            Say("세바스찬 쇼: 공격받아 뒷면 부스트 카드를 얻고 이번 단계 다시 공격받을 수 없습니다.");
            Ui.Refresh();
        }

        /// <summary>49039 셀린 — 동료는 공격할 수 없다.</summary>
        public bool W84AllyCannotAttack(Card enemy)
        {
            return enemy != null && enemy.Def != null && enemy.Def.Code == "49039" && !IsTextBlanked(enemy);
        }

        /// <summary>49041 이너 서클 — [[헬파이어]] 카드마다 위협 2.</summary>
        public void W84InnerCircleRevealed(Card scheme)
        {
            if (scheme == null) return;
            int n = CardsInPlay().Count(c => c.Def != null && !c.FaceDown && HasTrait(c, "Hellfire"));
            if (n <= 0) return;
            PlaceThreat(scheme, 2 * n, "이너 서클");
            Say($"이너 서클: [[헬파이어]] 카드 {n}장 → 위협 {2 * n}");
            Ui.Refresh();
        }

        /// <summary>49042 권력과 퇴폐 — 빌런 강인함 + 이 카드를 뒷면 부스트로.</summary>
        public void W84PowerAndDecadence(Card card)
        {
            if (Villain != null)
            {
                AddStatus(Villain, Status.Tough, "강인함");
                if (card != null)
                {
                    // 구간48 E3 — 뒷면 부스트 정식 보관소(FacedownBoosts+SetAside).
                    // Host를 유지해 DiscardTreacheryAfterResolve가 버리지 않게 한다.
                    ResetCard(card);
                    card.Zone = Zone.SetAside;
                    card.FaceDown = true;
                    card.Host = Villain;
                    Villain.FacedownBoosts.Add(card);
                }
                Say("권력과 퇴폐: 빌런이 강인함을 얻고 이 카드가 뒷면 부스트 카드로 붙습니다.");
            }
            Ui.Refresh();
        }

        /// <summary>49042 권력과 퇴폐 ★부스트 — 이번 활성화가 끝난 뒤 활성화한 적이 다시 활성화한다.
        /// 그 활성화에는 부스트 카드를 주지 않는다. 부스트 해결 시점에 바로 재활성화하면
        /// 현재 활성화의 부스트 정리와 겹치므로, 지연 횟수를 남기고 ResolveBoostEffects 끝에서 처리한다.</summary>
        public int W84PowerDecadencePending;
        public Card W84PowerDecadenceEnemy;

        public void W84PowerAndDecadenceBoost()
        {
            Card enemy = BoostActivatingEnemy ?? Villain;
            if (enemy == null || GameEnded) return;
            W84PowerDecadenceEnemy = enemy;
            W84PowerDecadencePending++;
            Say($"권력과 퇴폐 (부스트): 이번 활성화 뒤 {Josa.Iga(enemy.Name)} 다시 활성화합니다. (부스트 카드 없음)");
        }

        /// <summary>부스트 정리가 끝난 뒤 — 권력과 퇴폐의 재활성화를 부스트 없이 처리한다.</summary>
        public void W84ResolvePowerDecadence()
        {
            while (W84PowerDecadencePending > 0 && !GameEnded)
            {
                W84PowerDecadencePending--;
                Card enemy = W84PowerDecadenceEnemy;
                if (W84PowerDecadencePending == 0) W84PowerDecadenceEnemy = null;
                if (enemy == null) continue;
                if (enemy == Villain)
                {
                    if (Form == Form.Hero)
                    {
                        Wave2SkipBoostForAttack = true;
                        VillainAttacks("권력과 퇴폐 (부스트)");
                    }
                    else
                    {
                        // 암약 활성화에는 부스트 카드를 주지 않는다.
                        W84SkipVillainSchemeBoost = true;
                        VillainActivation();
                        W84SkipVillainSchemeBoost = false;
                    }
                }
                else if (Minions.Contains(enemy))
                {
                    PlayerState target = enemy.EngagedWith ?? Active;
                    using (As(target))
                    {
                        W84SkipMinionBoost = enemy;
                        MinionAttack(enemy, false, false);
                        if (W84SkipMinionBoost == enemy) W84SkipMinionBoost = null;
                    }
                }
            }
        }

        /// <summary>권력과 퇴폐 재활성화에서 부스트를 건너뛸 하수인(악당 키워드).</summary>
        public Card W84SkipMinionBoost;

        /// <summary>권력과 퇴폐 재활성화(빌런 암약)에서 부스트 카드를 주지 않는다.</summary>
        public bool W84SkipVillainSchemeBoost;

        /// <summary>49027 묵은 원한 — 일상 행동: 에릭을 소진해 이 의무를 버린다.</summary>
        public void W84OldGrievancesAction(Card obligation)
        {
            if (obligation == null || GameEnded) return;
            PlayerState owner = ControllerOf(obligation) ?? obligation.Owner ?? W84MagnetoPlayer() ?? Active;
            if (owner == null) return;
            using (As(owner))
            {
                if (Form != Form.AlterEgo)
                {
                    Say("묵은 원한: 일상 형태에서만 버릴 수 있습니다.");
                    Ui.Sound(SoundKind.Deny);
                    return;
                }
                if (Identity == null || Identity.Exhausted)
                {
                    Say("묵은 원한: 아이덴티티가 이미 소진되어 있습니다.");
                    Ui.Sound(SoundKind.Deny);
                    return;
                }
                Identity.Exhausted = true;
                owner.Play.Remove(obligation);
                DiscardPlayerCard(obligation);
                Say("묵은 원한: 아이덴티티를 소진해 이 의무를 버립니다.");
                Ui.Refresh();
            }
        }

        // ══════════════════════════════════════════════ 의무

        /// <summary>Wave 8-4 의무 — 47023 외출 금지 · 48026 신앙의 위기 · 49027 묵은 원한.</summary>
        public bool W84ResolveObligation(Card c)
        {
            if (c == null || c.Def == null) return false;
            if (c.Def.Code != "47023" && c.Def.Code != "48026" && c.Def.Code != "49027") return false;
            PlayerState owner = c.Def.Code == "47023" ? (W84JubileePlayer() ?? Active)
                              : c.Def.Code == "48026" ? (W84NightcrawlerPlayer() ?? Active)
                              : (W84MagnetoPlayer() ?? Active);
            c.Owner = owner;
            c.Zone = Zone.Play;
            if (!owner.Play.Contains(c)) owner.Play.Add(c);
            using (As(owner))
            {
                Say($"{c.Name}: {owner.Label}({owner.IdentityName}) 플레이어에게 줍니다.");
                if (c.Def.Code == "47023")
                {
                    if (Form == Form.Hero && ChangeFormByEffect()) Say("외출 금지: 일상 형태로 전환합니다.");
                    Ui.Refresh();
                    return true;
                }
                if (c.Def.Code == "49027")
                {
                    // 묵은 원한은 공개 즉시 선택지가 없다 — 플레이에 남아 일상 행동으로 버린다.
                    Say("묵은 원한: 자기 끌어당기기를 쓸 때마다 버린 카드 수만큼 피해를 받습니다.");
                    Ui.Refresh();
                    return true;
                }
                if (c.Def.Code == "48026" && Form == Form.Hero)
                {
                    var flip = new ChoicePrompt
                    {
                        Title = c.Name,
                        Message = "일상 형태로 전환할까요?",
                        PreviewCode = c.Def.Code,
                        CancelLabel = "전환하지 않음"
                    };
                    flip.Add("일상 형태로 전환");
                    if (Choose(flip) == 0 && ChangeFormByEffect()) Say("신앙의 위기: 일상 형태로 전환합니다.");
                }
                var prompt = new ChoicePrompt
                {
                    Title = c.Name,
                    Message = "하나를 선택하세요.",
                    PreviewCode = c.Def.Code,
                    Cancelable = false
                };
                // 나이트크롤러 검수 — 신앙의 위기 첫 선택지는 커트 바그너(일상 형태)가
                // 준비 상태일 때만 고를 수 있다. 두 번째 선택지는 해당 이벤트가 없어도 해결된다.
                bool firstEnabled = c.Def.Code != "48026" ||
                    (owner.Form == Form.AlterEgo && owner.Identity != null && !owner.Identity.Exhausted);
                prompt.Add(Josa.Eul(owner.IdentityName) + " 소진해 이 카드를 게임에서 제거", null,
                    firstEnabled ? null : "일상 형태에서 준비 상태여야 합니다", firstEnabled);
                prompt.Add("두 번째 선택지 해결");
                int pick = Choose(prompt);
                if (pick == 0)
                {
                    if (owner.Identity != null) owner.Identity.Exhausted = true;
                    owner.Play.Remove(c);
                    c.Zone = Zone.Removed;
                    Say($"{c.Name}: {Josa.Eul(owner.IdentityName)} 소진해 게임에서 제거합니다.");
                    Ui.Refresh();
                    return true;
                }
                if (c.Def.Code == "48026") W84CrisisOfFaithSecond(c, owner);
                Ui.Refresh();
                return true;
            }
        }

        // ══════════════════════════════════════════════ 플레이어 부가 음모 보상

        /// <summary>Wave 8-4 플레이어 부가 음모 격파 보상.</summary>
        public bool W84PlayerSideSchemeReward(Card scheme, PlayerState credit)
        {
            if (scheme == null || scheme.Def == null) return false;
            switch (scheme.Def.Code)
            {
                case "47003": W84ShoppingSpreeDefeat(credit); return true;
                case "47016": W84GenerationXDefeat(); return true;
                case "48020":
                    foreach (Card e in Enemies.ToList())
                    {
                        if (GameEnded) return true;
                        if (!Enemies.Contains(e)) continue;
                        AddStatus(e, Status.Stunned, "기절");
                        AddStatus(e, Status.Confused, "혼란");
                    }
                    Say("어스토니싱 엑스맨: 플레이에 있는 적 각각을 기절·혼란 상태로 만듭니다.");
                    Ui.Refresh();
                    return true;
                case "49020": W84NewRecruitsDefeat(); return true;
                default: return false;
            }
        }
    }
}
