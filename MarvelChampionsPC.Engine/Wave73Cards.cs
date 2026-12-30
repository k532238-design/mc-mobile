using System;
using System.Collections.Generic;
using System.Linq;

namespace MarvelChampionsPC.Engine
{
    /// <summary>
    /// v3.16.2 (Wave 7-3) — 사일록 · 엔젤 카드별 효과.
    /// 공용 상태·형태 전환은 Wave73.cs, 등록은 Cards/Handlers/Wave73Handlers.cs.
    /// </summary>
    public sealed partial class Game
    {
        // ══════════════════════════════════════════════ 공용 도우미

        /// <summary>내 덱에서 조건에 맞는 카드 1장을 찾아 손에 넣는다(섞는다).</summary>
        public Card W73SearchDeckToHand(string title, Func<Card, bool> predicate)
        {
            var cands = Deck.Where(c => c != null && c.Def != null && predicate(c)).ToList();
            if (cands.Count == 0)
            {
                Say($"{title}: 덱에 조건에 맞는 카드가 없습니다.");
                Shuffle(Deck);
                return null;
            }
            Card found = cands.Count == 1 ? cands[0] : PickCharacter(title + " — 가져올 카드", cands);
            Shuffle(Deck);
            if (found == null) return null;
            Deck.Remove(found);
            ResetCard(found);
            found.Zone = Zone.Hand;
            EnterHand(Active, found);
            Say($"{title}: 덱에서 {Josa.QEul(found.Name)} 찾아 손에 넣습니다.");
            Ui.Refresh();
            return found;
        }

        /// <summary>이 카드가 아이덴티티 전용 이벤트인가(같은 영웅 세트의 이벤트).</summary>
        public bool W73IsIdentitySpecificEvent(CardDef d)
        {
            if (d == null || d.Kind != CardType.Event) return false;
            if (string.IsNullOrEmpty(d.Set)) return false;
            return HeroDef != null && d.Set == HeroDef.Set;
        }

        /// <summary>손에서 카드 1장을 고르게 한다(없으면 null).</summary>
        public Card W73PickHandCard(string title, string message)
        {
            if (Hand.Count == 0) return null;
            var p = new ChoicePrompt
            {
                Title = title,
                Message = message,
                Mode = ChoiceMode.TargetHand,
                CancelLabel = "취소"
            };
            foreach (Card c in Hand) p.Add(c.Name, c);
            int i = Choose(p);
            if (i < 0 || i >= p.Options.Count) return null;
            return p.Options[i].Tag as Card;
        }

        /// <summary>덱 맨 위에서 이벤트가 나올 때까지 버리고, 그 이벤트의 기본 비용을 돌려준다.</summary>
        public int W73DiscardUntilEvent(string source, bool surgeIfAerial, out Card foundEvent, out bool surge)
        {
            surge = false;
            foundEvent = null;
            int guard = 0;
            // 코드42 검수 — 덱이 비면 버린 더미를 섞어(뒷면 조우 1장) 계속 버린다.
            // 전에는 재섞기만 하고 멈춰 이벤트를 찾지 못한 것으로 끝났다.
            while (guard++ < 200)
            {
                if (Deck.Count == 0)
                {
                    RefillPlayerDeckIfEmpty();
                    if (Deck.Count == 0) break;
                }
                Card top = TopDiscardCandidate();   // 봇 검수(별건) — 공용 덱 위 버리기(거울의 미로·재순환·반응)
                if (top == null) break;
                if (top.Def != null && top.Def.Kind == CardType.Event)
                {
                    foundEvent = top;
                    if (surgeIfAerial && HasTrait(top, "Aerial")) surge = true;
                    Say($"{source}: '{top.Name}' 이벤트를 버립니다. (기본 비용 {top.Def.Cost})");
                    return Math.Max(0, top.Def.Cost);
                }
            }
            Say($"{source}: 덱에서 이벤트를 찾지 못했습니다.");
            return 0;
        }

        // ══════════════════════════════════════════════ 사일록 — 이벤트

        /// <summary>41004 칼날 세례 — 피해 2 + 나이프마다 혼란 + 카타나마다 피해 2.</summary>
        public void W73FlurryOfBlades()
        {
            Card target = PickEnemy("칼날 세례 — 공격 대상");
            if (target == null) return;
            Say("칼날 세례: 피해 2");
            StrikeAndRetaliate(Identity, target, 2, "칼날 세례", true);
            int knives = W73KnifeCount;
            for (int i = 0; i < knives; i++)
            {
                if (GameEnded) return;
                Card t = PickEnemy("칼날 세례 — 혼란", true, true, true);
                if (t == null) break;
                AddStatus(t, Status.Confused, "혼란");
                Say($"칼날 세례: {Josa.Eul(t.Name)} 혼란 상태로 만듭니다.");
            }
            int katanas = W73KatanaCount;
            for (int i = 0; i < katanas; i++)
            {
                if (GameEnded) return;
                Card t = PickEnemy("칼날 세례 — 피해 2 (" + (i + 1) + "/" + katanas + ")", true, true, true);
                if (t == null) break;
                Say($"칼날 세례: {t.Name}에게 피해 2");
                // 웨이브7 검수 — 같은 공격 이벤트의 대상이라 보복을 받는다(거인의 발구르기 전례).
                StrikeAndRetaliate(Identity, t, 2, "칼날 세례", true);
            }
            Ui.Refresh();
        }

        /// <summary>41005 정신 탐지 — 위협 1 + 나이프마다 같은 음모 위협 2 + 카타나마다 1장.</summary>
        public void W73MentalDetection()
        {
            Card sch = PickSchemeForThreatRemoval(1);
            if (sch == null) return;
            int amount = 1 + 2 * W73KnifeCount;
            Say($"정신 탐지: 위협 {amount} 제거 (나이프 {W73KnifeCount})");
            RemoveThreat(sch, amount, "정신 탐지", ThreatRemovalSource.HeroThwart);
            int katanas = W73KatanaCount;
            if (katanas > 0 && !GameEnded)
            {
                Say($"정신 탐지: 카타나 {katanas}장 → 카드 {katanas}장");
                DrawToHand(katanas);
            }
            Ui.Refresh();
        }

        /// <summary>41008 훈련 과정 — [[스킬]] 카드 탐색(히어로 형태면 손에서 1장 버린다).</summary>
        public void W73TrainingRegimen(Card card)
        {
            if (card == null || card.Exhausted) { Ui.Sound(SoundKind.Deny); return; }
            if (!RequirePlayerPhase()) return;
            card.Exhausted = true;
            Card found = W73SearchDeckToHand("훈련 과정", c => HasTrait(c, "Skill"));
            // 웨이브7 검수 — 탐색에 실패해도 히어로 형태면 손에서 1장 버리는 것은 별개 지시다.
            if (Form == Form.Hero && Hand.Count > 0)
            {
                var dp = new ChoicePrompt
                {
                    Title = "훈련 과정",
                    Message = "히어로 형태입니다. 손에서 카드 1장을 버리세요.",
                    PreviewCode = "41008",
                    Mode = ChoiceMode.TargetHand,
                    CancelLabel = null,
                    Cancelable = false
                };
                foreach (Card h in Hand) dp.Add(h.Name, h);
                int di = Choose(dp);
                Card drop = di >= 0 && di < dp.Options.Count ? dp.Options[di].Tag as Card : Hand[0];
                if (drop != null) DiscardFromHand(drop, "훈련 과정");
            }
            Ui.Refresh();
        }

        /// <summary>41019 집중된 힘 — 키워드(압살·관통·원거리)가 있는 히어로 공격 +2 (공격당 1회).</summary>
        public int W73OfferDirectedForce(int amount, bool overkill, bool piercing, bool ranged, Card target)
        {
            if (GameEnded || amount <= 0) return amount;
            if (!overkill && !piercing && !ranged) return amount;
            // 웨이브7 검수 — "당신의 히어로"라 공격한 히어로의 조종자 손패에서 찾는다(2인 포함).
            PlayerState owner = ControllerOf(Identity) ?? Active;
            using (As(owner)) return W73OfferDirectedForceCore(amount, target);
        }

        private int W73OfferDirectedForceCore(int amount, Card target)
        {
            Card ev = HandLikeCards().FirstOrDefault(c => c.Def.Code == "41019");
            if (ev == null) return amount;
            if (!CanAfford(ComputeCost(ev.Def))) return amount;
            var p = new ChoicePrompt
            {
                Title = "집중된 힘",
                Message = $"키워드가 있는 공격입니다. 집중된 힘을 써서 피해 2점을 추가로 줄까요? (피해 {amount} → {amount + 2})",
                PreviewCode = "41019",
                Mode = ChoiceMode.Interrupt,
                CancelLabel = "넘어간다"
            };
            p.Add("사용한다 — 피해 +2");
            if (Choose(p) != 0) return amount;
            if (!MtsPayAndDiscard(ev, "집중된 힘")) return amount;
            Say($"집중된 힘: 이번 공격 피해 +2 ({amount} → {amount + 2})");
            W73AfterEventPlayed(ev, null);
            Ui.Refresh();
            return amount + 2;
        }

        /// <summary>41017 나비처럼 날아 — 혼란한 적을 공격할 때 피해 +1(선택 난입, 사본마다).</summary>
        public int W73FloatLikeButterflyBonus(Card attacker, Card target)
        {
            if (GameEnded || attacker == null || target == null) return 0;
            if (!target.Confused) return 0;
            PlayerState owner = ControllerOf(attacker);
            if (owner == null) return 0;
            int bonus = 0;
            using (As(owner))
            {
                // 웨이브7 검수 — 강제 난입이 아니므로 사본마다 사용 여부를 묻는다.
                foreach (Card up in Play.Where(c => c.Def != null && c.Def.Code == "41017" && !IsTextBlanked(c)).ToList())
                {
                    var p = new ChoicePrompt
                    {
                        Title = "나비처럼 날아",
                        Message = $"혼란 상태인 {target.Name}에 대한 이번 공격의 피해를 1점 늘릴까요?",
                        PreviewCode = "41017",
                        Mode = ChoiceMode.Interrupt,
                        CancelLabel = "넘어간다"
                    };
                    p.Add("피해 +1");
                    if (Choose(p) == 0) bonus++;
                }
            }
            if (bonus > 0) Say($"나비처럼 날아: 혼란한 적에 대한 공격 피해 +{bonus}");
            return bonus;
        }

        /// <summary>42023 곡예 비행 — [[비행]] 캐릭터의 기본 능력 +1(소진, 이번 사용).</summary>
        public int W73OfferSoaringAcrobatics(Card character, string kind, int value)
        {
            if (GameEnded || character == null) return value;
            if (!HasTrait(character, "Aerial")) return value;
            PlayerState owner = ControllerOf(character);
            if (owner == null) return value;
            using (As(owner))
            {
                if (Form != Form.Hero) return value;   // 코드42 검수 — 히어로 난입이라 일상 형태에서는 안 된다
                Card up = Play.FirstOrDefault(c => c.Def != null && c.Def.Code == "42023" && !c.Exhausted && !IsTextBlanked(c));
                if (up == null) return value;
                var p = new ChoicePrompt
                {
                    Title = "곡예 비행",
                    Message = $"곡예 비행을 소진해 이번 {kind}에 +1을 받을까요? ({value} → {value + 1})",
                    PreviewCode = "42023",
                    CancelLabel = "넘어간다"
                };
                p.Add("소진한다 — +1");
                if (Choose(p) != 0) return value;
                up.Exhausted = true;
                Say($"곡예 비행: 이번 {kind} +1 ({value} → {value + 1})");
                Ui.Refresh();
                return value + 1;
            }
        }

        /// <summary>41030 사이보우 공격 / 41032 사이 도리깨 강타 / 41033 염동력 — [[사이오닉]] 히어로 전용.</summary>
        public bool W73PlayRequiresPsionicHero(out string reason)
        {
            reason = null;
            if (Form == Form.Hero && Identity != null && HasTrait(Identity, "Psionic")) return true;
            reason = "히어로가 [[사이오닉]] 특성을 가졌을 때만 플레이할 수 있습니다.";
            return false;
        }

        // ══════════════════════════════════════════════ 엔젤 — 이벤트

        /// <summary>42003 적응형 깃털 — 엔젤: 위협 3 + 혼란 / 아크엔젤: 피해 4 + 기절.</summary>
        public void W73AdaptivePlumage()
        {
            // 큰 변경 — 능력 단위 라벨: 엔젤 면은 (thwart), 아크엔젤 면은 (attack).
            if (W73IsAngelFace)
            {
              using (EventAbilityLabelScope(attack: false, thwart: true))
              {
                Card sch = PickSchemeForThreatRemoval(3);
                if (sch == null) return;
                Say("적응형 깃털: 위협 3 제거");
                RemoveThreat(sch, 3, "적응형 깃털", ThreatRemovalSource.HeroThwart);
                Card t = PickEnemy("적응형 깃털 — 혼란", true, true, true);
                if (t != null)
                {
                    AddStatus(t, Status.Confused, "혼란");
                    Say($"적응형 깃털: {Josa.Eul(t.Name)} 혼란 상태로 만듭니다.");
                }
              }
            }
            else if (W73IsArchangelFace)
            {
              using (EventAbilityLabelScope(attack: true, thwart: false))
              {
                Card target = PickEnemy("적응형 깃털 — 공격 대상");
                if (target == null) return;
                Say("적응형 깃털: 피해 4");
                StrikeAndRetaliate(Identity, target, 4, "적응형 깃털", true);
                if (!GameEnded && EnemyAsSameCharacter(target) != null)
                {
                    AddStatus(target, Status.Stunned, "기절");
                    Say($"적응형 깃털: {Josa.Eul(target.Name)} 기절 상태로 만듭니다.");
                }
              }
            }
            else
            {
                Say("적응형 깃털: 엔젤 또는 아크엔젤 형태에서만 사용할 수 있습니다.");
                Ui.Sound(SoundKind.Deny);
            }
            Ui.Refresh();
        }

        /// <summary>42006 타고난 비행 — 위협 4, 엔젤이면 위기·순찰 무시.</summary>
        public void W73NaturalFlight()
        {
            bool ignore = W73IsAngelFace;
            bool prevCrisis = W73IgnoreCrisisThisThwart, prevPatrol = W73IgnorePatrolThisThwart;   // 구간41 E1 — 중첩 복원
            W73IgnoreCrisisThisThwart = ignore;
            W73IgnorePatrolThisThwart = ignore;
            try
            {
                Card sch = PickSchemeForThreatRemoval(4);
                if (sch == null) return;
                Say("타고난 비행: 위협 4 제거" + (ignore ? " (위기·순찰 무시)" : ""));
                RemoveThreat(sch, 4, "타고난 비행", ThreatRemovalSource.HeroThwart);
            }
            finally
            {
                W73IgnoreCrisisThisThwart = prevCrisis;
                W73IgnorePatrolThisThwart = prevPatrol;
            }
            Ui.Refresh();
        }

        /// <summary>42007 칼날 급강하 — 피해 6, 아크엔젤이면 압살·관통.</summary>
        public void W73RazorDive()
        {
            Card target = PickEnemy("칼날 급강하 — 공격 대상");
            if (target == null) return;
            bool arch = W73IsArchangelFace;
            Say($"칼날 급강하: 피해 6" + (arch ? " (압살·관통)" : ""));
            StrikeAndRetaliate(Identity, target, 6, "칼날 급강하", true, arch, arch);
            Ui.Refresh();
        }

        /// <summary>42029 폭탄 투하 — [[비행]] 캐릭터 소진 + 플레이어 선택 → 빌런과 그 플레이어와 교전한 하수인에게 피해 3.</summary>
        public void W73BombsAway()
        {
            // 코드42 검수 — 플레이어를 먼저 고르고 소진한다. 빌런 피해는 선택이 아니다.
            PlayerState p = ChooseOnePlayer("폭탄 투하 — 플레이어");
            if (p == null) return;
            Card aerial = W73ExhaustAerial("폭탄 투하");
            if (aerial == null) return;
            var targets = new List<Card>();
            Card v = PickVillainForEffect("폭탄 투하 — 빌런") ?? Villain;
            if (v != null && Enemies.Contains(v)) targets.Add(v);
            targets.AddRange(Minions.Where(m => m != null && m.EngagedWith == p));
            foreach (Card t in targets)
            {
                if (GameEnded) break;
                Say($"폭탄 투하: {t.Name}에게 피해 3");
                DealDamage(t, 3, false, "폭탄 투하", true);
            }
            if (targets.Count == 0) Say("폭탄 투하: 피해를 줄 대상이 없습니다.");
            Ui.Refresh();
        }

        /// <summary>42031 비행 대형 — 최대 3명의 [[비행]] 캐릭터를 준비.</summary>
        public void W73FlyingFormation()
        {
            // 코드42 검수 — "최대 3명의 [[비행]] 캐릭터"라 다른 플레이어의 캐릭터도 된다.
            var chars = new List<Card>();
            foreach (PlayerState p in PlayersInPlayerOrder())
            {
                if (p == null || p.Defeated) continue;
                if (p.Identity != null && p.Form == Form.Hero && HasTrait(p.Identity, "Aerial")) chars.Add(p.Identity);
                chars.AddRange(p.Play.Where(c => c.Def != null && c.Def.Kind == CardType.Ally && HasTrait(c, "Aerial")));
            }
            var ready = chars.Where(c => c.Exhausted).ToList();
            if (ready.Count == 0) { Say("비행 대형: 준비시킬 [[비행]] 캐릭터가 없습니다."); return; }
            int n = 0;
            while (n < 3 && ready.Count > 0)
            {
                Card pick = ready.Count == 1 ? ready[0] : PickCharacter($"비행 대형 — 준비시킬 캐릭터 ({n}/3)", ready);
                if (pick == null) break;
                ready.Remove(pick);
                TryReady(pick, "비행 대형");
                n++;
            }
            Say($"비행 대형: [[비행]] 캐릭터 {n}명을 준비시킵니다.");
            Ui.Refresh();
        }

        /// <summary>42016 도발 — 빌런이 공격, 다른 캐릭터 방어 불가, 카드 3장.</summary>
        public void W73Taunt()
        {
            Say("도발: 빌런이 당신을 공격합니다. (다른 캐릭터는 방어할 수 없습니다.)");
            bool prev = W73NoOtherDefenders;
            W73NoOtherDefenders = true;
            try
            {
                if (Villain != null) VillainAttacks("도발");
            }
            finally { W73NoOtherDefenders = prev; }
            if (!GameEnded) { Say("도발: 카드 3장을 뽑습니다."); DrawToHand(3); }
            Ui.Refresh();
        }

        /// <summary>41020 · 42021 비상하는 마음 — 버린 더미의 아이덴티티 전용 이벤트 1장을 손으로, 엔젤·사일록 준비.</summary>
        public void W73SoaringHearts()
        {
            var cands = Discard.Where(c => c.Def != null && W73IdentityEventForSoaringHearts(c.Def)).ToList();
            // 코드42 검수 — "아이덴티티 전용 이벤트"는 플레이한 플레이어의 세트만.
            string mySet = HeroDef != null ? HeroDef.Set : null;
            if (mySet == "angel" || mySet == "psylocke")
                cands = cands.Where(c => c.Def.Set == mySet).ToList();
            if (cands.Count > 0)
            {
                Card found = cands.Count == 1 ? cands[0] : PickCharacter("비상하는 마음 — 가져올 이벤트", cands);
                if (found != null)
                {
                    Discard.Remove(found);
                    ResetCard(found);
                    found.Zone = Zone.Hand;
                    EnterHand(Active, found);
                    Say($"비상하는 마음: {Josa.QEul(found.Name)} 손에 넣습니다.");
                }
            }
            else Say("비상하는 마음: 버린 더미에 아이덴티티 전용 이벤트가 없습니다.");
            W73ReadyAngelAndPsylocke();
            Ui.Refresh();
        }

        /// <summary>비상하는 마음이 가져올 수 있는 이벤트 — 사일록·엔젤 세트의 이벤트.</summary>
        private bool W73IdentityEventForSoaringHearts(CardDef d)
        {
            if (d == null || d.Kind != CardType.Event) return false;
            if (string.IsNullOrEmpty(d.Set)) return false;
            return d.Set == "psylocke" || d.Set == "angel";
        }

        /// <summary>엔젤(아이덴티티·동료)과 사일록(아이덴티티·동료)을 준비시킨다.</summary>
        public void W73ReadyAngelAndPsylocke()
        {
            // 2026-12-24 — 아이덴티티는 Play에 없어 AllPlay만 돌면 준비되지 않던 것을 고치고,
            // 동료 재판(엔젤 33019·사일록 35013)도 추가.
            foreach (PlayerState p in PlayersInPlayerOrder())
            {
                if (p == null || p.Defeated || p.Identity == null) continue;
                // 코드42 검수 — "엔젤"은 엔젤 형태/동료만(아크엔젤 형태는 아니다).
                bool angel = p.Form == Form.Hero && p.HeroDef != null && p.HeroDef.Code == "42001a";
                bool psylocke = p.Form == Form.Hero && p.HeroDef != null && p.HeroDef.Code == "41001a";
                if ((angel || psylocke) && p.Identity.Exhausted)
                    using (As(p)) TryReady(p.Identity, "비상하는 마음");
            }
            foreach (Card c in AllPlay.ToList())
            {
                if (c == null || c.Def == null) continue;
                bool angel = c.Def.Code == "41003" || c.Def.Code == "33019";
                bool psylocke = c.Def.Code == "42002" || c.Def.Code == "35013";
                if (!angel && !psylocke) continue;
                if (c.Exhausted) TryReady(c, "비상하는 마음");
            }
        }

        // ══════════════════════════════════════════════ 사일록 — 서포트 · 업그레이드

        /// <summary>41022 IPAC — 소진 + 플레이어에게 뒷면 조우 1장 → 그 플레이어 2장.</summary>
        public void W73Ipac(Card card)
        {
            if (card == null || card.Exhausted) { Ui.Sound(SoundKind.Deny); return; }
            if (!RequirePlayerPhase()) return;
            // 웨이브7 검수(43) — IPAC(43025)은 히어로 행동이다.
            if (Form != Form.Hero) { Say("IPAC은 히어로 형태에서만 사용할 수 있습니다."); Ui.Sound(SoundKind.Deny); return; }
            PlayerState p = PlayerCount > 1 ? ChooseOnePlayer("IPAC — 카드를 뽑을 플레이어") : Active;
            if (p == null) p = Active;
            card.Exhausted = true;
            Wave3GiveFacedownEncounter(p, "IPAC");
            Say($"IPAC: {Josa.Iga(p.Label)} 카드 2장을 뽑습니다.");
            DrawFor(p, 2);
            Ui.Refresh();
        }

        /// <summary>41023 엑스 벙커 — [[뮤턴트]] 플레이어가 덱 맨 위 X장 중 1장을 찾는다.</summary>
        public void W73XBunker(Card card)
        {
            if (card == null || card.Exhausted) { Ui.Sound(SoundKind.Deny); return; }
            if (!RequirePlayerPhase()) return;
            PlayerState p = Active;
            if (PlayerCount > 1)
            {
                var mutants = Players.Where(x => !x.Defeated && x.Identity != null && HasTrait(x.Identity, "Mutant")).ToList();
                if (mutants.Count == 0) { Say("엑스 벙커: [[뮤턴트]] 아이덴티티 플레이어가 없습니다."); Ui.Sound(SoundKind.Deny); return; }
                p = mutants.Count == 1 ? mutants[0] : ChooseOnePlayer("엑스 벙커 — [[뮤턴트]] 플레이어", null, x => mutants.Contains(x));   // 웨이브7 검수(43) — 뮤턴트만 고를 수 있다
                if (p == null) return;
            }
            else if (Identity == null || !HasTrait(Identity, "Mutant"))
            {
                Say("엑스 벙커: [[뮤턴트]] 특성을 가진 아이덴티티에서만 사용할 수 있습니다.");
                Ui.Sound(SoundKind.Deny);
                return;
            }
            card.Exhausted = true;
            int x = W71VictorySideSchemeCount;
            if (x <= 0) { Say("엑스 벙커: 승리 영역에 부가 음모가 없어 아무것도 찾지 않습니다. (섞습니다.)"); Shuffle(p.Deck); return; }
            using (As(p))
            {
                // 정리1C 근사16 — 덱 확인은 있는 만큼만 본다(재섞어 마저 보지 않음).
                var peek = TakeTopPlayerCards(x);
                if (peek.Count == 0) { Say("엑스 벙커: 덱이 비어 있습니다."); return; }
                Say($"엑스 벙커: 덱 맨 위 {peek.Count}장을 봅니다 — " + string.Join(", ", peek.Select(c => c.Name)));
                var pr = new ChoicePrompt
                {
                    Title = "엑스 벙커",
                    Message = $"덱 맨 위 {peek.Count}장 중 가져올 카드를 고르세요.",
                    PreviewCode = "41023",
                    CancelLabel = "넘어간다"
                };
                foreach (Card c in peek) pr.Add(c.Name, c);
                int i = Choose(pr);
                Card found = null;
                if (i >= 0 && i < pr.Options.Count) found = pr.Options[i].Tag as Card;
                foreach (Card c in peek)
                {
                    if (c == found) continue;
                    c.Zone = Zone.Deck;
                    Deck.Add(c);
                }
                if (found != null)
                {
                    ResetCard(found);
                    found.Zone = Zone.Hand;
                    EnterHand(Active, found);
                    Say($"엑스 벙커: {Josa.QEul(found.Name)} 손에 넣습니다.");
                }
                Shuffle(Deck);
            }
            Ui.Refresh();
        }

        /// <summary>41024 텔레파시 / 41033 염동력 — 소진 + [mental][mental] → 위협 2 / 피해 3.</summary>
        public void W73MentalUpgradeAction(Card card)
        {
            if (card == null || card.Def == null || card.Exhausted) { Ui.Sound(SoundKind.Deny); return; }
            if (!RequirePlayerPhase()) return;
            if (Form != Form.Hero) { Say($"{Josa.Eun(card.Name)} 히어로 형태에서만 사용할 수 있습니다."); Ui.Sound(SoundKind.Deny); return; }
            if (Identity == null || !HasTrait(Identity, "Psionic"))
            {
                Say($"{card.Name}: 히어로가 [[사이오닉]] 특성을 가졌을 때만 사용할 수 있습니다.");
                Ui.Sound(SoundKind.Deny);
                return;
            }
            var mental = BuildPaymentOptions(null).Where(o => o.Type == "mental" || o.Type == "wild").ToList();
            int need = 2;
            if (mental.Sum(o => o.Value) < need) { Say($"{card.Name}: [mental] 자원 2개가 필요합니다."); Ui.Sound(SoundKind.Bad); return; }
            var req = new PaymentRequest
            {
                Title = card.Name,
                Message = "[mental] 자원 2개를 소비합니다.",
                Card = card.Def,
                Cost = need,
                RequireMix = "mm"
            };
            req.Options.AddRange(mental);
            PaymentResult pay = Pay(req);
            if (pay == null || pay.Cancelled) return;
            ApplyPayment(pay, need);
            card.Exhausted = true;
            // 구간40 E6 — (저지)/(공격) 행동이라 혼란·기절이면 상태만 제거하고 효과 없음.
            if (card.Def.Code == "41024" && Identity.Confused)
            {
                Identity.Status &= ~Status.Confused;
                Say("혼란 상태라 텔레파시의 효과가 없습니다. (혼란 제거)");
                Ui.Animate(AnimKind.Status, Identity.Uid, "혼란!");
                Ui.Refresh();
                return;
            }
            if (card.Def.Code == "41033" && Identity.Stunned)
            {
                Identity.Status &= ~Status.Stunned;
                Say("기절 상태라 염동력의 효과가 없습니다. (기절 제거)");
                Ui.Animate(AnimKind.Status, Identity.Uid, "기절!");
                Ui.Refresh();
                return;
            }
            if (card.Def.Code == "41024")
            {
                Card sch = PickSchemeForThreatRemoval(2);
                if (sch != null)
                {
                    RemoveThreat(sch, 2, "텔레파시", ThreatRemovalSource.HeroThwart);
                    if (!GameEnded) W73AfterHeroThwart(sch);   // 구간40 E7
                }
            }
            else
            {
                Card target = PickEnemy("염동력 — 공격 대상");
                if (target != null)
                {
                    Say("염동력: 피해 3");
                    StrikeAndRetaliate(Identity, target, 3, "염동력", true);
                    if (!GameEnded) W73OfferAfterHeroAttack();   // 구간40 E7
                }
            }
            Ui.Refresh();
        }

        /// <summary>41003 엔젤(동료) — 손에서 플레이한 뒤 아이덴티티 준비.</summary>
        public void W73AngelAllyEnter(Card ally)
        {
            if (ally == null || IsTextBlanked(ally)) return;
            // 웨이브7 검수 — "손에서 플레이한 뒤"라 놓기(put into play)로는 발동하지 않는다.
            if (!AllyEnteringFromHand) return;
            if (Identity == null || !Identity.Exhausted) return;
            W73Opt("엔젤", "당신의 아이덴티티를 준비시킵니다.", "41003", () =>
            {
                TryReady(Identity, "엔젤");
                Say("엔젤: 당신의 아이덴티티를 준비시킵니다.");
                Ui.Animate(AnimKind.Banner, null, "준비!");
            });
        }

        /// <summary>41018 피트 위즈덤 — 배반의 "공개될 때" 해결 뒤 피해 1 치료.</summary>
        public void W73AfterTreacheryRevealed(Card treachery)
        {
            if (GameEnded || treachery == null || treachery.Def == null) return;
            if (treachery.Def.Kind != CardType.Treachery) return;
            // 구간40 P3 — "you resolve"는 배반을 해결한 플레이어(Active)의 피트만.
            foreach (PlayerState p in new[] { Active }.Where(x => x != null && !x.Defeated))
            {
                using (As(p))
                {
                    Card pete = Play.FirstOrDefault(c => c.Def != null && c.Def.Code == "41018" && !IsTextBlanked(c) && c.Damage > 0);
                    if (pete == null) continue;
                    var pr = new ChoicePrompt
                    {
                        Title = "피트 위즈덤",
                        Message = $"배반 {Josa.QEul(treachery.Name)} 해결했습니다. 피트 위즈덤의 피해 1점을 치료할까요?",
                        PreviewCode = "41018",
                        CancelLabel = "넘어간다"
                    };
                    pr.Add("치료한다");
                    if (Choose(pr) == 0) Heal(pete, 1);
                }
            }
        }

        /// <summary>41031 도미노(동료) — 기본 능력 사용 뒤 손패 1장과 덱 맨 위 교환.</summary>
        public void W73AfterAllyBasicPower(Card ally)
        {
            if (GameEnded || ally == null || ally.Def == null) return;
            if (ally.Def.Code != "41031" || IsTextBlanked(ally)) return;
            if (Hand.Count == 0) return;
            if (Deck.Count == 0) RefillPlayerDeckIfEmpty();   // 웨이브7 검수 — 덱 소진 시 재섞기+뒷면 조우
            if (Deck.Count == 0) return;
            var p = new ChoicePrompt
            {
                Title = "도미노",
                Message = "손에서 카드 1장을 골라 덱 맨 위 카드와 교환할까요?",
                PreviewCode = "41031",
                Mode = ChoiceMode.TargetHand,
                CancelLabel = "넘어간다"
            };
            foreach (Card h in Hand) p.Add(h.Name, h);
            int i = Choose(p);
            if (i < 0 || i >= p.Options.Count) return;
            Card handCard = p.Options[i].Tag as Card;
            if (handCard == null) return;
            Card top = Deck[0];
            Deck.RemoveAt(0);
            Hand.Remove(handCard);
            ResetCard(handCard);
            handCard.Zone = Zone.Deck;
            Deck.Insert(0, handCard);
            ResetCard(top);
            top.Zone = Zone.Hand;
            EnterHand(Active, top);
            Say($"도미노: {Josa.QEul(handCard.Name)} 덱 맨 위로, {Josa.QEul(top.Name)} 손으로 교환합니다.");
            Ui.Refresh();
        }

        /// <summary>42009 워딩턴 인더스트리 — [[비행]] 카드를 덱에 섞고, 일상이면 1장.</summary>
        public void W73WorthingtonIndustries(Card card)
        {
            if (card == null || card.Exhausted) { Ui.Sound(SoundKind.Deny); return; }
            if (!RequirePlayerPhase()) return;
            var cands = Discard.Where(c => c.Def != null && HasTrait(c, "Aerial")).ToList();
            Card pick = null;
            if (cands.Count > 0)
            {
                pick = cands.Count == 1 ? cands[0] : PickCharacter("워딩턴 인더스트리 — 덱에 섞을 카드", cands);
                // 코드42 검수 — 고르지 않으면 소진도, 일상 드로우도 없다.
                if (pick == null) return;
            }
            card.Exhausted = true;
            if (pick != null)
            {
                Discard.Remove(pick);
                ResetCard(pick);
                pick.Zone = Zone.Deck;
                Deck.Add(pick);
                Shuffle(Deck);
                Say($"워딩턴 인더스트리: {Josa.QEul(pick.Name)} 덱에 섞어 넣습니다.");
            }
            else Say("워딩턴 인더스트리: 버린 더미에 [[비행]] 카드가 없습니다.");
            if (Form == Form.AlterEgo)
            {
                Say("워딩턴 인더스트리: 일상 형태라 카드 1장을 뽑습니다.");
                DrawToHand(1);
            }
            Ui.Refresh();
        }

        /// <summary>42010 테크노 오가닉 날개 — 엔젤: 준비 / 아크엔젤: 다음 [[비행]] 이벤트 -2.</summary>
        public void W73TechnoOrganicWings(Card card)
        {
            if (card == null || card.Exhausted) { Ui.Sound(SoundKind.Deny); return; }
            if (!RequirePlayerPhase()) return;
            if (Form != Form.Hero) { Say("테크노 오가닉 날개는 히어로 형태에서만 사용할 수 있습니다."); Ui.Sound(SoundKind.Deny); return; }
            card.Exhausted = true;
            if (W73IsAngelFace)
            {
                TryReady(Identity, "테크노 오가닉 날개");   // 코드42 검수 — 준비 금지 존중
                Say("테크노 오가닉 날개: 히어로를 준비시킵니다.");
                Ui.Animate(AnimKind.Banner, null, "준비!");
            }
            else if (W73IsArchangelFace)
            {
                W73AerialEventDiscount = 2;
                W73AerialEventDiscountOwner = Active;   // 구간41 E12 — 할인 소유 플레이어
                W73AerialEventDiscountStamp = W71PhaseStamp;   // 코드42 검수 — 이번 단계만
                Say("테크노 오가닉 날개: 이번 단계에 플레이하는 다음 [[비행]] 이벤트의 비용 -2.");
            }
            Ui.Refresh();
        }

        /// <summary>42018 엔젤의 보금자리 — 일상 행동: 피로 카운터를 모두 제거하고 그만큼 치료.</summary>
        public void W73AngelsAerie(Card card)
        {
            if (card == null) { Ui.Sound(SoundKind.Deny); return; }
            if (!RequirePlayerPhase()) return;
            if (Form != Form.AlterEgo) { Say("엔젤의 보금자리는 일상 형태에서만 사용할 수 있습니다."); Ui.Sound(SoundKind.Deny); return; }
            // 코드42 검수 — 카운터 0개여도 개시는 허용한다(효과 없음).
            int n = card.Counters;
            card.Counters = 0;
            Say($"엔젤의 보금자리: 피로 카운터 {n}개를 제거하고 피해 {n}점을 치료합니다.");
            Heal(Identity, n);
            Ui.Refresh();
        }

        // ══════════════════════════════════════════════ 네메시스 · 의무

        /// <summary>의무 카드의 "공개될 때" — 41025 육체 교환 · 42024 아포칼립스의 영향.</summary>
        public bool W73ResolveObligation(Card c)
        {
            if (c == null || c.Def == null) return false;
            switch (c.Def.Code)
            {
                case "41025":   // 육체 교환 — 사이 에너지를 모두 카타나 면으로 뒤집고 소진한다.
                    c.Zone = Zone.Play;
                    Play.Add(c);
                    foreach (Card psi in W73PsiUpgrades.ToList())
                    {
                        W73FlipPsi(psi, true, "육체 교환", true);
                        psi.Exhausted = true;
                    }
                    Say("육체 교환: [[사이 에너지]] 업그레이드를 모두 사이-카타나 면으로 뒤집고 소진시킵니다. (일상 행동으로 해제)");
                    Ui.Refresh();
                    return true;
                case "42024":   // 아포칼립스의 영향 — 아크엔젤이면 위협 2, 아니면 아크엔젤 형태로.
                    c.Zone = Zone.Play;
                    Play.Add(c);
                    if (W73IsArchangelFace)
                    {
                        Say("아포칼립스의 영향: 아크엔젤 형태라 메인 음모에 위협 2를 놓습니다.");
                        if (MainScheme != null) PlaceThreat(MainScheme, 2, "아포칼립스의 영향");
                    }
                    else if (IsAngelThreeForm)
                    {
                        Say("아포칼립스의 영향: 아크엔젤 형태로 전환합니다.");
                        ChangeAngelFormByEffect("archangel");
                    }
                    Say("아포칼립스의 영향: 이 카드는 플레이 영역에 남습니다. (일상 행동으로 해제)");
                    Ui.Refresh();
                    return true;
            }
            return false;
        }

        /// <summary>41025 육체 교환 — 일상 행동: [[사이오닉]] 카드 1장을 버려 이 의무를 버린다.</summary>
        public bool W73BodySwappedDiscard()
        {
            Card ob = ObligationInPlay("41025");
            if (ob == null) return false;
            if (Form != Form.AlterEgo) return false;
            if (!RequirePlayerPhase()) return false;
            var psionic = Hand.Where(c => c.Def != null && HasTrait(c, "Psionic")).ToList();
            if (psionic.Count == 0) { Say("육체 교환: 손에 [[사이오닉]] 카드가 없습니다."); Ui.Sound(SoundKind.Deny); return true; }
            Card pick = psionic.Count == 1 ? psionic[0] : W73PickHandCard("육체 교환", "버릴 [[사이오닉]] 카드를 고르세요.");
            if (pick == null) return true;
            DiscardFromHand(pick, "육체 교환");
            DiscardFromPlay(ob, "육체 교환");
            Say("육체 교환: 의무 카드를 버립니다.");
            Ui.Refresh();
            return true;
        }

        /// <summary>42024 아포칼립스의 영향 — 일상 행동: 첫 번째 플레이어에게 조우 1장 → 이 카드를 버린다.</summary>
        public bool W73ApocalypticInfluenceDiscard()
        {
            Card ob = ObligationInPlay("42024");
            if (ob == null) return false;
            if (Form != Form.AlterEgo) return false;
            if (!RequirePlayerPhase()) return false;
            PlayerState first = FirstPlayer ?? Active;   // 코드42 검수 — 좌석 첫 플레이어가 아니라 실제 첫 번째 플레이어
            Wave3GiveFacedownEncounter(first, "아포칼립스의 영향");
            DiscardFromPlay(ob, "아포칼립스의 영향");
            Say("아포칼립스의 영향: 첫 번째 플레이어에게 조우 카드 1장. 이 카드를 버립니다.");
            Ui.Refresh();
            return true;
        }

        /// <summary>42025 하푼 — 공개될 때: 이벤트가 나올 때까지 버리고 그 비용만큼 간접 피해.</summary>
        public void W73HarpoonReveal(Card minion)
        {
            if (minion == null || !Enemies.Contains(minion)) return;
            bool surge;
            Card ev;
            int dmg = W73DiscardUntilEvent("하푼", false, out ev, out surge);
            if (dmg > 0)
            {
                Say($"하푼: 간접 피해 {dmg}점");
                AssignDamage(dmg, "하푼");
            }
            Ui.Refresh();
        }

        /// <summary>42028 작살 사격 — 공개될 때: 이벤트까지 버리고 그 비용만큼 간접 피해(비행이면 쇄도).</summary>
        public void W73SpearShot()
        {
            bool surge;
            Card ev;
            int dmg = W73DiscardUntilEvent("작살 사격", true, out ev, out surge);
            if (dmg > 0)
            {
                Say($"작살 사격: 간접 피해 {dmg}점");
                AssignDamage(dmg, "작살 사격");
            }
            if (surge && !GameEnded)
            {
                Say("작살 사격: 버린 이벤트가 [[비행]]이라 이 카드는 쇄도를 얻습니다.");
                Surge("작살 사격");   // 코드42 검수 — 쇄도는 뒷면 조우 카드를 받는 것(RRG v1.8)
            }
            Ui.Refresh();
        }

        /// <summary>42027 하푼의 작살 — 하푼이 없으면 찾아 공개·장착, 없으면 쇄도.</summary>
        public bool W73AttachHarpoonHarpoon(Card card)
        {
            if (card == null) return false;
            Card harpoon = Enemies.FirstOrDefault(c => c.Def != null && c.Def.Code == "42025");   // 구간41 E7 — 조우 하수인
            if (harpoon != null)
            {
                card.Zone = Zone.Play;
                card.Host = harpoon;
                harpoon.Attachments.Add(card);
                Say("하푼의 작살: 하푼에게 장착합니다.");
                return true;
            }
            Card found = TakeFromEncounter("42025")
                ?? EncounterDeck.FirstOrDefault(c => c.Def != null && c.Def.Code == "42025")
                ?? EncounterDiscard.FirstOrDefault(c => c.Def != null && c.Def.Code == "42025");
            if (found == null)
            {
                Say("하푼의 작살: 하푼을 찾을 수 없어 쇄도를 얻습니다.");
                Shuffle(EncounterDeck);   // 코드42 검수 — 조우 덱을 찾았으면 섞는다
                Surge("하푼의 작살");   // 코드42 검수 — 쇄도는 뒷면 조우 카드
                ToEncounterDiscard(card);
                return true;
            }
            bool fromDeck = EncounterDeck.Contains(found);
            EncounterDeck.Remove(found);
            EncounterDiscard.Remove(found);
            if (fromDeck) Shuffle(EncounterDeck);   // 코드42 검수 — 찾은 뒤 조우 덱을 섞는다
            PutMinion(found, true);
            harpoon = Enemies.FirstOrDefault(c => c.Def != null && c.Def.Code == "42025");   // 구간41 E7
            if (harpoon != null)
            {
                card.Zone = Zone.Play;
                card.Host = harpoon;
                harpoon.Attachments.Add(card);
                Say("하푼의 작살: 하푼을 찾아 공개하고 이 카드를 장착합니다.");
                return true;
            }
            Say("하푼의 작살: 하푼을 놓지 못해 쇄도를 얻습니다.");
            Surge("하푼의 작살");
            ToEncounterDiscard(card);
            return true;
        }

        /// <summary>
        /// 41028 사이오닉 환영 — 적을 공격할 때 자원 종류를 말하고 덱 맨 위를 버린다.
        /// 그 카드에 말한 자원이 없으면 이번 공격의 대상을 아군 캐릭터로 바꾸고 이 카드를 버린다.
        /// 정리 3단계 항목12 — 종전에는 여기서 일반 피해 1회로 끝내 보복·공격한 뒤 반응·
        /// 공격 기록이 빠졌다. 이제 대상만 바꾸고 true를 돌려줘, 호출부(StrikeAndRetaliate)가
        /// 같은 공격 흐름 안에서 아군 대상으로 계속 진행한다. 사본이 여럿이면 tried로
        /// 이미 해결한 사본을 건너뛰어 사본마다 강제 난입을 해결한다.
        /// </summary>
        public bool W73PsionicIllusionRedirect(ref Card target, ref int amount,
            HashSet<Card> tried = null)
        {
            if (GameEnded || Identity == null || target == null || !Enemies.Contains(target))
                return false;
            Card ill = Identity.Attachments.FirstOrDefault(a => a.Def != null && a.Def.Code == "41028" &&
                !IsTextBlanked(a) && (tried == null || !tried.Contains(a)));
            if (ill == null) return false;
            if (tried != null) tried.Add(ill);
            var p = new ChoicePrompt
            {
                Title = "사이오닉 환영",
                Message = "자원 종류 하나를 말합니다. 그 뒤 덱 맨 위 카드를 버립니다.",
                PreviewCode = "41028",
                CancelLabel = null,
                Cancelable = false
            };
            p.Add("육체");
            p.Add("정신");
            p.Add("에너지");
            p.Add("만능");   // 구간40 P2 — wild도 자원 종류다
            int i = Choose(p);
            if (i < 0 || i >= p.Options.Count) i = 0;
            string named = i == 1 ? "mental" : i == 2 ? "energy" : i == 3 ? "wild" : "physical";
            Card top = Deck.Count > 0 ? Deck[0] : null;
            if (top == null) { RefillPlayerDeckIfEmpty(); top = Deck.Count > 0 ? Deck[0] : null; }
            if (top == null)
            {
                Say("사이오닉 환영: 덱이 비어 아무 것도 버리지 못합니다.");
                return false;
            }
            top = TopDiscardCandidate();   // 봇 검수(별건) — 공용 덱 위 버리기
            if (top == null) return false;
            // 인쇄된 [wild] 자원은 말한 종류가 wild일 때만 일치한다.
            bool has = top.Def != null && top.Def.Res.Any(r => r == named);
            // 아이콘 검사 문구 명시 — 실제 자원 목록을 적고, [wild]는 말한
            // 종류가 만능일 때만 일치함을 밝힌다.
            Say($"사이오닉 환영: {Josa.QEul(top.Name)} 버립니다. (자원: {PrintedResourceLabel(top)} — 말한 {ResName(named)} 자원 {(has ? "있음" : "없음")})"
                + (named != "wild" && top.Def != null && top.Def.Res != null && top.Def.Res.Contains("wild")
                    ? " ([wild]는 말한 종류로 세지 않음)" : ""));
            if (has) return false;
            // 구간40 A3 — "a friendly character"는 전 플레이어 아이덴티티·동료다.
            var chars = new List<Card>();
            foreach (PlayerState fp in PlayersInPlayerOrder().Where(x => x != null && !x.Defeated))
            {
                if (fp.Identity != null && fp.Form == Form.Hero) chars.Add(fp.Identity);
                chars.AddRange(fp.Play.Where(c => c.Def != null && c.Def.Kind == CardType.Ally));
            }
            if (chars.Count == 0) { Say("사이오닉 환영: 공격 대상을 바꿀 아군 캐릭터가 없습니다."); return false; }
            Card newTarget = chars.Count == 1 ? chars[0] : PickCharacter("사이오닉 환영 — 공격 대상이 될 아군", chars);
            if (newTarget == null) return false;
            Say($"사이오닉 환영: 이번 공격의 대상이 {Josa.Euro(newTarget.Name)} 바뀝니다. (피해 {amount})");
            DiscardFromPlay(ill, "사이오닉 환영");
            // 피해는 여기서 주지 않는다 — 공격 흐름이 아군 대상으로 이어져
            // 보복·공격한 뒤 반응·공격 기록·방지 난입을 정상으로 탄다.
            target = newTarget;
            Ui.Refresh();
            return true;
        }

        // 구간40 A4 — 키메라 보정은 아래 W73MinionAtkBonus/SchBonus가 활성화 계산에서 적용한다(죽은 코드 제거).

        /// <summary>42027 하푼의 작살 — 하푼이 당신을 공격한 뒤 간접 피해 2(강제 반응, 사본마다).</summary>
        public void W73AfterHarpoonAttackedYou(Card attacker)
        {
            if (GameEnded || attacker == null || attacker.Def == null || attacker.Def.Code != "42025") return;
            int n = attacker.Attachments.Count(a => a.Def != null && a.Def.Code == "42027" && !IsTextBlanked(a));
            for (int i = 0; i < n && !GameEnded; i++)
            {
                Say("하푼의 작살: 간접 피해 2점을 받습니다.");
                AssignDamage(2, "하푼의 작살");
            }
        }

        /// <summary>하수인 공격력 보정 — 41026 키메라 · 42025 하푼([[비행]] +1).</summary>
        public int W73MinionAtkBonus(Card minion)
        {
            if (minion == null || minion.Def == null || IsTextBlanked(minion)) return 0;
            if (minion.Def.Code == "41026") return W73MentalIconCount;
            if (minion.Def.Code == "42025")
            {
                bool aerial = Identity != null && Form == Form.Hero && HasTrait(Identity, "Aerial");
                if (!aerial && LastDefender != null) aerial = HasTrait(LastDefender, "Aerial");
                return aerial ? 1 : 0;
            }
            return 0;
        }

        /// <summary>하수인 암약력 보정 — 41026 키메라.</summary>
        public int W73MinionSchBonus(Card minion)
        {
            if (minion == null || minion.Def == null || IsTextBlanked(minion)) return 0;
            if (minion.Def.Code == "41026") return W73MentalIconCount;
            return 0;
        }
    }
}
