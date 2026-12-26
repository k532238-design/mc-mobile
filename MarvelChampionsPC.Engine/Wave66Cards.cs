using System;
using System.Collections.Generic;
using System.Linq;

namespace MarvelChampionsPC.Engine
{
    /// <summary>
    /// v3.15 (Wave 6-6) — 모조매니아 카드별 효과.
    ///  · 마고그 세트: 조건 장착 · 깜짝 도전자 · 관중 열기 고조 · 배반 3종
    ///  · 스파이럴 세트: 스파이럴 추적 · 궁지에 몰리다! · 스파이럴의 검 · 불규칙 순간이동 · 쇼는 계속돼야 한다 · 완전 무장
    ///  · 모조 세트: 메이저 도모 · 독침 꼬리 · 조연 배우 · 파파라치 · 잠입 모조 · 배반 3종
    ///  · 장르 모듈러 6종 · 롱샷
    /// 근사 처리한 항목은 TODO.md 에 적는다.
    /// </summary>
    public sealed partial class Game
    {
        // ══════════════════════════════════════════════ 공통

        /// <summary>조우 장착 카드를 빌런(또는 지정 대상)에게 붙인다.</summary>
        public bool W66AttachToVillain(Card attachment)
        {
            if (attachment == null || Villain == null) return false;
            attachment.Zone = Zone.Play;
            InitEntryCounters(attachment);
            attachment.Host = Villain;
            Villain.Attachments.Add(attachment);
            Say($"{Josa.Iga(attachment.Name)} {Villain.Name}에게 장착됩니다.");
            Ui.Animate(AnimKind.Attach, Villain.Uid, attachment.Def.Code);
            Ui.Refresh();
            return true;
        }

        /// <summary>이번 공격이 관통인가(39051 뱀파이어 판정 — StrikeAndRetaliate 가 피해 직전에 세운다).</summary>
        public bool W66CurrentAttackPiercing;

        /// <summary>이번 피해의 출처 카드가 인쇄 자원을 가졌는가.
        /// 정리2 묶음2 근사10 — 판정 본체는 공용 SourceHasPrintedResource로 옮겼고
        /// (노출된 저거너트 40122b와 같은 판정), 여기는 이름 폴백까지 넘기는 위임만 남긴다.
        /// 범위를 열지 않는 직접 DealDamage 경로는 이름이 안 맞으면 근사로 남는다.</summary>
        private bool W66SourceHasResource(string type, string source = null)
        {
            return SourceHasPrintedResource(type, source);
        }

        /// <summary>피해를 대신 받는 카드(독침 꼬리 · 잠입 모조). true 면 피해가 모두 처리됐다.</summary>
        public bool W66TryRedirectDamage(Card target, ref int amount, string source)
        {
            if (!IsMojoMania || target == null || amount <= 0) return false;
            if (target.Tough) return false;   // 강인함이 대신 받기 강제 난입보다 먼저 막는다
            // 39028 독침 꼬리 — 모조가 받을 피해를 이 카드가 대신 받는다.
            if (target == Villain && Villain != null)
            {
                Card tail = Villain.Attachments.FirstOrDefault(a => a.Def != null && a.Def.Code == "39028" && !IsTextBlanked(a));
                if (tail != null)
                {
                    tail.Damage += amount;
                    Say($"독침 꼬리가 피해 {amount}점을 대신 받습니다. ({tail.Damage}/5)");
                    if (tail.Damage >= 5)
                    {
                        Villain.Attachments.Remove(tail);
                        tail.Host = null;
                        ToEncounterDiscard(tail);
                        Say("독침 꼬리가 잘렸습니다! (피해 5)");
                    }
                    return true;
                }
                // 39031 잠입 모조 — 피해 대신 같은 양의 위협을 이 음모에서 제거한다.
                // 위협이 피해보다 적으면 있는 만큼만 제거하고 남은 피해는 모조가 받는다.
                // 구간36 P1 — 가능한 만큼 해결하는 RRG 원칙대로 부분 대체로 확정(공식 재정 없음).
                Card mole = SideSchemes.FirstOrDefault(s => s.Def != null && s.Def.Code == "39031" && !IsTextBlanked(s));
                if (mole != null && mole.Threat > 0)
                {
                    int n = Math.Min(amount, mole.Threat);
                    mole.Threat -= n;
                    Say($"잠입 모조: 모조에게 줄 피해 {amount}점 대신 이 음모의 위협 {n}을 제거합니다. ({mole.Threat} 남음)");
                    if (mole.Threat <= 0) W66DefeatSideScheme(mole, "잠입 모조");
                    amount -= n;
                    return amount <= 0;
                }
            }
            // 스파이럴 [[도주]] 면 — 피해를 받지 않는다.
            if (target == Villain && IsSpiralScenario && W66SpiralEscaped && !IsTextBlanked(Villain))
            {
                Say("스파이럴은 [[도주]] 면이라 피해를 받지 않습니다.");
                Ui.Sound(SoundKind.Deny);
                return true;
            }
            // 39039 포위망 — 빌런은 피해를 받을 수 없다.
            if (target == Villain && W66VillainDamageImmune)
            {
                Say("포위망: 빌런은 피해를 받을 수 없습니다.");
                return true;
            }
            // 39043 고블린 — 인쇄 [physical] 자원이 있는 카드에게서만 피해를 받는다.
            if (target.Def != null && target.Def.Code == "39043" && Minions.Contains(target) && !IsTextBlanked(target))
            {
                if (!W66SourceHasResource("physical", source))
                {
                    Say("고블린: 인쇄 [physical] 자원이 있는 카드가 아니어서 피해를 받지 않습니다.");
                    return true;
                }
            }
            return false;
        }

        /// <summary>피해량 보정(용·트롤·블롭·서부극).</summary>
        public int W66AdjustDamage(Card target, int amount, string source)
        {
            if (target == null || target.Def == null || amount <= 0) return amount;
            // 39042 드래곤 — 인쇄 [energy] 자원이 있는 카드에게 받는 피해 2배.
            if (target.Def.Code == "39042" && !IsTextBlanked(target) && W66SourceHasResource("energy", source))
            {
                Say("드래곤: [energy] 자원 카드의 피해가 2배가 됩니다.");
                amount *= 2;
            }
            // 39044 트롤 — 인쇄 [mental] 자원이 있는 카드에게 피해 +1.
            if (target.Def.Code == "39044" && !IsTextBlanked(target) && W66SourceHasResource("mental", source))
            {
                Say("트롤: [mental] 자원 카드에게 피해 +1.");
                amount += 1;
            }
            // 39051 뱀파이어 — 관통 공격은 피해를 2배로 준다.
            // 정리4 묶음A — 범위/sourceCard로 확정된 공격 카드의 관통도 본다
            // (해결 중 이벤트가 아닌 반응·능력 공격의 직접 피해 포함).
            Card scopeSrc = CurrentEffectSourceCard;
            bool piercingAttack = W66CurrentAttackPiercing ||
                (ResolvingEventCard != null && ResolvingEventCard.Def != null &&
                 ResolvingEventCard.Def.Piercing && HasTrait(ResolvingEventCard, "Attack")) ||
                (scopeSrc != null && scopeSrc.Def != null && scopeSrc.Def.Piercing &&
                 (HasTrait(scopeSrc, "Attack") || CurrentAbilityIsAttack));
            if (target.Def.Code == "39051" && !IsTextBlanked(target) && piercingAttack)
            {
                Say("뱀파이어: 관통 공격의 피해가 2배가 됩니다.");
                amount *= 2;
            }
            // 서부극 [[배경]] — 캐릭터가 받는 피해 +1.
            int west = W66DamageIncrease(target);
            if (west > 0)
            {
                amount += west;
                Say($"와일드 와일드 모조: 받는 피해 +{west}.");
            }
            // 39055 블롭 3.14 — 각 **공격**에서 2점을 넘게 받지 않는다(공격 아닌 피해에는 상한 없음).
            // 서부극 +1까지 포함해 최종 2점이 상한이다.
            bool fromAttack = GmwCurrentStrikeAttacker != null ||
                (ResolvingEventCard != null && HasTrait(ResolvingEventCard, "Attack")) ||
                CurrentAbilityIsAttack;   // 정리4 묶음A — (attack) 라벨 능력의 직접 피해도 공격이다
            if (fromAttack && target.Def.Code == "39055" && Minions.Contains(target) &&
                !IsTextBlanked(target) && amount > 2)
            {
                Say("블롭 3.14: 한 번의 공격에서 피해를 2점까지만 받습니다.");
                amount = 2;
            }
            return amount;
        }

        /// <summary>위협 제거를 막는 카드.</summary>
        public bool W66BlocksThreatRemoval(Card scheme, bool silent = false)
        {
            if (!IsMojoMania || scheme == null || scheme.Def == null) return false;
            // 스파이럴 [[도주]] 면 — 메인 음모의 위협은 제거할 수 없다.
            if (IsSpiralScenario && W66SpiralEscaped && !IsTextBlanked(Villain) && scheme == MainScheme)
            {
                if (!silent) { Say("스파이럴이 [[도주]] 면인 동안 메인 음모의 위협은 제거할 수 없습니다."); Ui.Sound(SoundKind.Bad); }
                return true;
            }
            // 39037 범죄 현장 수사 — 다른 음모의 위협은 제거할 수 없다.
            Card csi = SideSchemes.FirstOrDefault(s => s.Def != null && s.Def.Code == "39037" && !IsTextBlanked(s));
            if (csi != null && !ReferenceEquals(csi, scheme))
            {
                if (!silent) { Say("범죄 현장 수사: 다른 음모의 위협은 제거할 수 없습니다."); Ui.Sound(SoundKind.Bad); }
                return true;
            }
            return false;
        }

        /// <summary>부가 음모를 격파 처리한다(위협 0).
        /// 공용 CompleteSideScheme 을 거쳐야 '격파될 때' 핸들러뿐 아니라
        /// 39036 사건 구성의 단서 카운터·격파 반응까지 함께 발동한다.</summary>
        public void W66DefeatSideScheme(Card scheme, string why,
            ThreatRemovalSource via = ThreatRemovalSource.Direct)
        {
            if (scheme == null || !SideSchemes.Contains(scheme)) return;
            Say($"{Josa.QIga(scheme.Name)} 격파됩니다. ({why})");
            CompleteSideScheme(scheme, via);
            Ui.Refresh();
        }

        /// <summary>대상이 적(빌런·하수인)인가.</summary>
        private bool W66IsEnemy(Card c) => c != null && Enemies.Contains(c);

        /// <summary>적 하나를 고른다.</summary>
        private Card W66PickEnemy(string title, bool includeVillain = true, bool includeMinion = true)
        {
            var list = new List<Card>();
            if (includeVillain && Villain != null) list.Add(Villain);
            if (includeMinion) list.AddRange(Minions);
            if (list.Count == 0) return null;
            return PickCharacter(title, list);
        }

        // ══════════════════════════════════════════════ 마고그 세트

        /// <summary>39007 깜짝 도전자 — 격파 시 도전자들에 평점.</summary>
        public void W66SurpriseContenderDefeat(Card minion)
        {
            if (!IsMagogScenario || IsTextBlanked(minion)) return;
            W66AddRatings(W66Challengers, 2 * PlayerCount, "깜짝 도전자 격파");
        }

        /// <summary>39008 관중 열기 고조 — 등장/격파.</summary>
        public void W66PumpUpCrowdEnter(Card scheme)
        {
            if (!IsMagogScenario || scheme == null || IsTextBlanked(scheme)) return;
            if (W66Champion != null && W66Champion.Def.Code == "39003b")
            {
                // 구간36 A6 — 음모에 놓는 위협은 PlaceThreat 경로(위협 배치 난입 창).
                PlaceThreat(scheme, 1 * PlayerCount, "관중 열기 고조");
                Say($"관중 열기 고조: '챔피언'이 환호하는 관중 면이라 위협 1[per_hero] 추가 → {scheme.Threat}");
            }
        }

        public void W66PumpUpCrowdDefeat(Card scheme)
        {
            if (!IsMagogScenario || IsTextBlanked(scheme)) return;
            W66AddRatings(W66Challengers, 1 * PlayerCount, "관중 열기 고조 격파");
        }

        /// <summary>39009 행운을 빌어!</summary>
        public void W66BreakALeg(Card c)
        {
            AddStatus(Identity, Status.Stunned, "기절");
            bool behind = W66Ratings(W66Challengers) > W66Ratings(W66Champion);
            int dmg = behind ? 4 : 2;
            // '챔피언'에 평점을 놓아 피해를 줄인다.
            int max = W66Champion != null ? dmg : 0;   // 원하는 만큼 놓을 수 있다(뒤집힘 기준에서 자르지 않는다)
            if (max > 0)
            {
                var p = new ChoicePrompt
                {
                    Title = "행운을 빌어!",
                    Message = $"피해 {dmg}점을 받습니다. '챔피언'에 평점 카운터를 놓아 1개당 피해 1점을 줄일 수 있습니다. (최대 {max}개)",
                    PreviewCode = c != null ? c.Def.Code : null,
                    CancelLabel = "그만 놓는다"
                };
                for (int i = 0; i <= max; i++) p.Add(i == 0 ? "놓지 않는다" : $"평점 카운터 {i}개 (피해 {dmg - i}점)");
                int pick = Choose(p);
                if (pick > 0) { W66AddRatings(W66Champion, pick, "행운을 빌어!"); dmg -= pick; }
            }
            if (dmg > 0) HitIdentity(dmg, "행운을 빌어!");
            Ui.Refresh();
        }

        /// <summary>39010 타이틀 방어.</summary>
        public void W66DefendTheTitle(Card c)
        {
            if (!IsMagogScenario) return;
            if (Form == Form.AlterEgo)
            {
                W66AddRatings(W66Champion, 2, "타이틀 방어 (일상)");
                return;
            }
            Say("타이틀 방어: 마고그가 당신을 공격합니다.");
            W66MagogAttackYou();
            if (GameEnded) return;
            // 히어로가 방어자로 선언됐고 그 히어로가 이번 공격으로 피해를 받지 않았을 때만.
            Card defender = LastDefendingCharacter;
            bool heroDefended = defender != null && defender.Def != null &&
                (defender.Def.Kind == CardType.Hero || defender.Def.Kind == CardType.AlterEgo);
            if (heroDefended && !LastAttackDamagedCharacters.Contains(defender))
            {
                Say("히어로가 방어해 피해를 받지 않았습니다 — '도전자들'에 평점 카운터 2개.");
                W66AddRatings(W66Challengers, 2, "타이틀 방어 — 방어 성공");
            }
            Ui.Refresh();
        }

        private void W66MagogAttackYou()
        {
            if (Villain == null) return;
            // 정식 공격 활성화(추가 부스트·공격 뒤 평점 포함).
            VillainAttacks("타이틀 방어");
            Ui.Refresh();
        }

        /// <summary>39011 무대 공포증.</summary>
        public void W66StageFright(Card c)
        {
            AddStatus(Identity, Status.Confused, "혼란");
            bool behind = W66Ratings(W66Challengers) > W66Ratings(W66Champion);
            PlaceThreat(MainScheme, behind ? 4 : 2, "무대 공포증");
            Ui.Refresh();
        }

        // ══════════════════════════════════════════════ 스파이럴 세트

        /// <summary>39016 스파이럴 추적 — 히어로 행동: 피해 2 → 위협 3 제거.</summary>
        public void W66SearchForSpiralAction(Card scheme)
        {
            if (Form != Form.Hero) { Say("스파이럴 추적: 히어로 행동입니다."); Ui.Sound(SoundKind.Deny); return; }
            var p = new ChoicePrompt
            {
                Title = "스파이럴 추적",
                Message = "피해 2점을 받고 이 음모의 위협 3을 제거할까요?",
                PreviewCode = "39016",
                CancelLabel = "그만둔다"
            };
            p.Add("피해 2점을 받는다 → 위협 3 제거");
            if (Choose(p) != 0) return;
            DealDamage(Identity, 2, false, "스파이럴 추적");   // 비용 피해 — 공격 난입으로 막지 않는다
            if (GameEnded) return;
            RemoveThreat(scheme, 3, "스파이럴 추적");
            Ui.Refresh();
        }

        /// <summary>39017 궁지에 몰리다! — 궁지 면으로 뒤집고 쇼 덱 맨 위 공개, 이 카드는 쇼 덱에 섞는다.</summary>
        public void W66CorneredTreachery(Card c)
        {
            if (IsSpiralScenario && Villain != null && W66SpiralEscaped) W66SpiralFlip(true);
            W66RevealShowDeck("궁지에 몰리다!");
            if (c != null)
            {
                EncounterDiscard.Remove(c);
                EncounterDeck.Remove(c);
                c.Zone = Zone.SetAside;
                c.FaceDown = true;
                if (!W66ShowDeck.Contains(c)) W66ShowDeck.Add(c);
                Shuffle(W66ShowDeck);
                Say("궁지에 몰리다!: 이 카드를 쇼 덱에 섞어 넣습니다.");
            }
            Ui.Refresh();
        }

        /// <summary>39018 스파이럴의 검 — 히어로 행동: [physical][physical] → 검 카운터 1개 제거.</summary>
        public void W66SwordsAction(Card sword)
        {
            if (Form != Form.Hero) { Say("스파이럴의 검: 히어로 행동입니다."); Ui.Sound(SoundKind.Deny); return; }
            if (!W66SpiralCornered) { Say("스파이럴의 검: 스파이럴이 [[궁지]] 면일 때만 쓸 수 있습니다."); Ui.Sound(SoundKind.Deny); return; }
            if (sword.Counters <= 0) { Say("스파이럴의 검: 검 카운터가 없습니다."); Ui.Sound(SoundKind.Deny); return; }
            var opts = BuildPaymentOptions(null).Where(o => o.Type == "physical" || o.Type == "wild").ToList();
            if (opts.Sum(o => o.Value) < 2) { Say("스파이럴의 검: [physical] 자원 2개가 필요합니다."); Ui.Sound(SoundKind.Bad); return; }
            var req = new PaymentRequest
            {
                Title = "스파이럴의 검",
                Message = "[physical] 자원 2개를 소비해 검 카운터 1개를 제거합니다.",
                Card = sword.Def,
                Cost = 2,
                CancelLabel = "취소"
            };
            req.Options.AddRange(opts);
            PaymentResult pay = Ui.Pay(req);
            if (pay == null || pay.Cancelled || pay.Total < 2) return;
            ApplyPayment(pay, 2);
            sword.Counters -= 1;
            Say($"스파이럴의 검: 검 카운터 1개 제거 → {sword.Counters} (스파이럴 공격력 -1)");
            if (sword.Counters <= 0)
            {
                // Uses — 마지막 카운터가 제거되면 버린다.
                if (Villain != null) Villain.Attachments.Remove(sword);
                sword.Host = null;
                ToEncounterDiscard(sword);
                Say("스파이럴의 검: 검 카운터가 모두 사라져 버립니다. (Uses)");
            }
            Ui.Refresh();
        }

        /// <summary>39019 불규칙 순간이동.</summary>
        public void W66ErraticTeleportation(Card c)
        {
            if (!IsSpiralScenario || Villain == null) return;
            if (W66SpiralCornered)
            {
                Villain.Counters += 1;
                Say($"불규칙 순간이동: 궁지 면 — 순간이동 카운터 1개 → {Villain.Counters}/{W66TeleportThreshold}");
                if (!IsTextBlanked(Villain) && W66TeleportThreshold > 0 && Villain.Counters >= W66TeleportThreshold)
                {
                    Villain.Counters = 0;
                    Say("순간이동 카운터가 가득 차 스파이럴이 [[도주]] 면으로 뒤집힙니다.");
                    W66SpiralFlip(false);
                }
                return;
            }
            if (W66ShowDeck.Count == 0) { Say("불규칙 순간이동: 쇼 덱이 비어 있습니다."); return; }
            var opts = BuildPaymentOptions(null).Where(o => o.Type == "mental" || o.Type == "wild").ToList();
            if (opts.Count == 0) { Say("불규칙 순간이동: [mental] 자원이 없어 쇼 덱을 보지 않습니다."); return; }
            var p = new ChoicePrompt
            {
                Title = "불규칙 순간이동",
                Message = "[mental] 자원 1개를 소비해 쇼 덱 맨 위 카드를 보고 위/아래를 정할까요?",
                PreviewCode = "39019",
                CancelLabel = "그만둔다"
            };
            p.Add("자원을 소비한다");
            if (Choose(p) != 0) return;
            var req = new PaymentRequest
            {
                Title = "불규칙 순간이동",
                Message = "[mental] 자원 1개를 소비합니다.",
                Card = c != null ? c.Def : null,
                Cost = 1,
                CancelLabel = "취소"
            };
            req.Options.AddRange(opts);
            PaymentResult pay = Ui.Pay(req);
            if (pay == null || pay.Cancelled || pay.Total < 1) return;
            ApplyPayment(pay, 1);
            if (W66ShowDeck.Count == 0) { Say("불규칙 순간이동: 쇼 덱이 비어 있습니다."); return; }
            Card top = W66ShowDeck[0];
            W66ShowDeck.RemoveAt(0);
            var q = new ChoicePrompt
            {
                Title = "쇼 덱 맨 위",
                Message = $"'{top.Name}' — 어디에 놓을까요?",
                PreviewCode = top.Def.Code,
                Cancelable = false, CancelLabel = null   // 2026-12-24 — 맨 위/맨 아래 중 반드시 고른다
            };
            q.Add("맨 위에 놓는다");
            q.Add("맨 아래에 놓는다");
            int pick = Choose(q);
            if (pick == 1) W66ShowDeck.Add(top); else W66ShowDeck.Insert(0, top);
            Ui.Refresh();
        }

        /// <summary>39020 쇼는 계속돼야 한다 — 현재 쇼 환경의 세트 카드를 뒷면 조우 카드로.</summary>
        public void W66ShowMustGoOn(Card c)
        {
            if (!IsSpiralScenario) return;
            Card show = W66AllPlay.FirstOrDefault(x => x.Def != null && W66IsShowEnvironment(x.Def.Code));
            string set = show != null ? show.Def.Set : "";
            foreach (PlayerState p in LivingPlayersFromFirst())
            {
                if (string.IsNullOrEmpty(set))
                {
                    Say($"{p.Label}: 현재 [[쇼]] 환경이 없어 찾을 카드가 없습니다.");
                    continue;
                }
                var candidates = EncounterDeck.Concat(EncounterDiscard)
                    .Where(x => x.Def != null && x.Def.Set == set).ToList();
                if (candidates.Count == 0)
                {
                    // 해당 세트 카드가 없으면 아무것도 받지 않는다(무작위 카드로 대체하지 않는다).
                    Say($"{p.Label}: 조우 덱과 버린 더미에 '{set}' 세트 카드가 없습니다.");
                    continue;
                }
                Card found;
                using (As(p))
                    found = candidates.Count == 1 ? candidates[0]
                        : PickCharacter("쇼는 계속돼야 한다 — 뒷면 조우 카드로 받을 카드", candidates, true) ?? candidates[0];
                EncounterDeck.Remove(found);
                EncounterDiscard.Remove(found);
                found.Zone = Zone.SetAside;
                found.FaceDown = true;
                W97DealFacedownEncounter(p, found);
                Say($"{p.Label}: '{set}' 세트의 {Josa.QEul(found.Name)} 뒷면 조우 카드로 받습니다.");
            }
            Shuffle(EncounterDeck);
            Ui.Refresh();
        }

        /// <summary>39021 완전 무장 — 검 장착 여부에 따라 공격 또는 검 소환.</summary>
        public void W66WellArmed(Card c)
        {
            if (!IsSpiralScenario || Villain == null) return;
            bool armed = Villain.Attachments.Any(a => a.Def != null && a.Def.Code == "39018");
            if (armed)
            {
                Say("완전 무장: 스파이럴에게 검이 있습니다 — 그녀가 당신을 공격합니다 (일상 형태여도).");
                // 정식 공격 활성화 — [[도주]] 면이면 강제 난입으로 암약으로 대체된다.
                VillainAttacks("완전 무장");
                return;
            }
            Card sword = TakeFromEncounter("39018");
            if (sword == null)
            {
                sword = EncounterDiscard.FirstOrDefault(x => x.Def != null && x.Def.Code == "39018");
                if (sword != null) EncounterDiscard.Remove(sword);
            }
            if (sword == null)
            {
                Say("완전 무장: 조우 덱과 버린 더미에 '스파이럴의 검'이 없습니다.");
                Shuffle(EncounterDeck);   // v3.15.18 — 39021 탐색(RRG p.39)
                return;
            }
            Shuffle(EncounterDeck);   // v3.15.18 — 39021 탐색(RRG p.39)
            W66AttachToVillain(sword);
        }

        // ══════════════════════════════════════════════ 모조 세트

        /// <summary>39027 메이저 도모 — 히어로 행동: 세 자원 → 이 카드를 버린다.</summary>
        public void W66MajorDomoAction(Card c)
        {
            if (Form != Form.Hero) { Say("메이저 도모: 히어로 행동입니다."); Ui.Sound(SoundKind.Deny); return; }
            var opts = BuildPaymentOptions(null);
            if (opts.Count < 3) { Say("메이저 도모: 자원 3개가 필요합니다."); Ui.Sound(SoundKind.Bad); return; }
            var req = new PaymentRequest
            {
                Title = "메이저 도모",
                Message = "[energy][mental][physical] 자원 3개를 소비해 이 카드를 버립니다.",
                Card = c.Def,
                Cost = 3,
                RequireMix = "emp",
                CancelLabel = "취소"
            };
            req.Options.AddRange(opts);
            PaymentResult pay = Ui.Pay(req);
            if (pay == null || pay.Cancelled || pay.Total < 3 || !PaymentMeets(req, pay)) return;
            ApplyPayment(pay, 3);
            if (c.Host != null) { c.Host.Attachments.Remove(c); c.Host = null; }
            ToEncounterDiscard(c);
            Say("메이저 도모를 버립니다.");
            Ui.Refresh();
        }

        /// <summary>모조 (II)/(III) 공개될 때 — 각 아군 캐릭터에 위협 2/3.</summary>
        public void W66MojoVillainReveal(Card villain)
        {
            if (!IsMojoScenario || villain == null || villain.Def == null) return;
            int n = villain.Def.Code == "39024" ? 3 : villain.Def.Code == "39023" ? 2 : 0;
            if (n <= 0) return;
            Say($"{villain.Name} 공개: 각 아군 캐릭터에 위협 {n}");
            W66ThreatEachAllFriendly(n, villain.Def.Ko);
        }

        /// <summary>39029 조연 배우 — 활성화한 뒤 이곳에 위협 2.</summary>
        public void W66SupportingActorAfterActivation(Card minion)
        {
            if (minion == null || !Minions.Contains(minion)) return;
            minion.Threat += 2;
            Say($"조연 배우: 활성화한 뒤 이곳에 위협 2 → {minion.Threat}");
        }

        /// <summary>39030 파파라치 — 일상 행동/행동: 위협 제거.</summary>
        public void W66PaparazziAction(Card c)
        {
            var p = new ChoicePrompt
            {
                Title = "파파라치",
                Message = $"이곳의 위협 {c.Threat}을 줄입니다. 하나를 고르세요.",
                PreviewCode = "39030",
                CancelLabel = "그만둔다"
            };
            bool canExhaustChar = (Identity != null && !Identity.Exhausted)
                || Play.Any(x => x.Def.Kind == CardType.Ally && !x.Exhausted);
            bool canDiscard = Hand.Count > 0;
            if (!canExhaustChar && !canDiscard)
            {
                Say("파파라치: 소진할 캐릭터도, 버릴 카드도 없습니다.");
                Ui.Sound(SoundKind.Deny);
                return;
            }
            p.Add("캐릭터 1명을 소진한다", "exhaust",
                canExhaustChar ? null : "소진할 수 있는 캐릭터가 없어 고를 수 없습니다", canExhaustChar);
            p.Add("손에서 카드 1장을 버린다", "discard",
                canDiscard ? null : "손에 카드가 없어 고를 수 없습니다", canDiscard);
            int pick = Choose(p);
            if (pick < 0) return;
            if (pick == 0 && !canExhaustChar) pick = 1;
            if (pick == 1 && !canDiscard) pick = 0;
            if (pick == 0)
            {
                var chars = new List<Card>();
                if (Identity != null && !Identity.Exhausted) chars.Add(Identity);
                chars.AddRange(Play.Where(x => x.Def.Kind == CardType.Ally && !x.Exhausted));
                Card who = PickCharacter("소진할 캐릭터", chars);
                if (who == null) return;
                who.Exhausted = true;
            }
            else
            {
                if (Hand.Count == 0) { Say("파파라치: 손에 카드가 없습니다."); return; }
                Card drop = PickCharacter("버릴 카드", Hand.ToList());
                if (drop == null) return;
                DiscardFromHand(drop, "파파라치");
            }
            int n = Form == Form.AlterEgo ? 3 : 2;
            c.Threat = Math.Max(0, c.Threat - n);
            Say($"파파라치: 위협 {n} 제거 → {c.Threat}");
            Ui.Refresh();
        }

        /// <summary>39030 파파라치 — 턴이 끝나면 위협을 메인 음모로 옮기고 버린다.</summary>
        public void W66PaparazziEndOfTurn(PlayerState p)
        {
            foreach (Card c in p.Play.Where(x => x.Def != null && x.Def.Code == "39030").ToList())
            {
                if (c.Threat > 0)
                {
                    int moved = c.Threat;
                    c.Threat = 0;
                    // 위협 이동은 목적지에 위협을 놓는 것으로 처리한다(방지 난입 창 포함).
                    using (As(p)) PlaceThreat(MainScheme, moved, "파파라치");
                    Say($"파파라치: 위협 {Josa.Eul(moved)} 메인 음모로 옮깁니다. → {Threat}/{MainSchemeMax}");
                }
                p.Play.Remove(c);
                ResetCard(c);
                c.Zone = Zone.EncounterDiscard;
                EncounterDiscard.Add(c);
                Say("파파라치를 버립니다.");
            }
        }

        /// <summary>39032 커튼 콜 — 위협이 가장 많은 캐릭터(적 포함, 동률이면 공개한 플레이어가 고른다).</summary>
        public void W66CurtainCall(Card c)
        {
            var chars = W66AllFriendlyCharacters();
            if (Villain != null) chars.Add(Villain);
            chars.AddRange(Minions);
            int max = chars.Count == 0 ? 0 : chars.Max(x => x.Threat);
            var ties = chars.Where(x => x.Threat == max).ToList();
            Card top = ties.Count == 1 ? ties[0]
                : ties.Count > 1 && max > 0 ? PickCharacter("커튼 콜 — 위협을 옮길 캐릭터", ties, true) : ties.FirstOrDefault();
            if (top != null && top.Threat > 0)
            {
                int n = top.Threat;
                top.Threat = 0;
                W66MoveThreatToMainScheme(n,
                    $"커튼 콜: '{top.Name}'의 위협 {Josa.Eul(n)} 메인 음모로 옮깁니다. → {Threat + n}/{MainSchemeMax}");
            }
            else
            {
                W66ThreatEachFriendly(1, "커튼 콜");
            }
            Ui.Refresh();
        }

        /// <summary>39033 감독의 지시.</summary>
        public void W66DirectorsDirections(Card c)
        {
            var opts = BuildPaymentOptions(null);
            // 서로 다른 자원 2개 — 만능은 어느 종류로도 셀 수 있다.
            // 구간36 P4 — 같은 카드의 서로 다른 자원 옵션(다중 자원 카드 한 장)은 두 번 낼 수 없으므로,
            // 서로 다른 출처의 옵션 쌍이 실제로 존재할 때만 활성화한다.
            bool canPay = false;
            for (int i = 0; i < opts.Count && !canPay; i++)
                for (int j = 0; j < opts.Count; j++)
                {
                    if (i == j) continue;
                    ResourceOption a = opts[i], b = opts[j];
                    if (a.Value <= 0 || b.Value <= 0 || a.Type == "none" || b.Type == "none") continue;
                    if (a.Card != null && ReferenceEquals(a.Card, b.Card)) continue;
                    if (a.Type == b.Type && a.Type != "wild") continue;
                    canPay = true; break;
                }
            var p = new ChoicePrompt
            {
                Title = "감독의 지시",
                Message = "하나를 고르세요.",
                PreviewCode = "39033",
                Cancelable = false, CancelLabel = null   // 2026-12-24 — 선택지 중에서만 고른다
            };
            p.Add("서로 다른 자원 2개를 소비한다", "pay",
                canPay ? null : "서로 다른 자원 2개를 낼 수 없습니다", canPay);
            p.Add("모조가 암약한다", "scheme");
            p.Add("아이덴티티 위협만큼 피해를 받는다", "damage");
            int pick = Choose(p);
            if (pick == 1)
            {
                VillainScheming("감독의 지시");
                return;
            }
            if (pick == 2)
            {
                int n = Identity.Threat;
                if (n > 0) HitIdentity(n, "감독의 지시");
                if (n < 2) Surge("감독의 지시");
                Ui.Refresh();
                return;
            }
            if (!canPay) { Say("감독의 지시: 서로 다른 자원을 낼 수 없어 모조가 암약합니다."); VillainScheming("감독의 지시"); return; }
            var req = new PaymentRequest
            {
                Title = "감독의 지시",
                Message = "서로 다른 자원 2개를 소비합니다.",
                Card = c != null ? c.Def : null,
                Cost = 2,
                CancelLabel = null   // 2026-12-24 — 소비 분기를 골랐으면 결제 취소로 암약 분기에 떨어지지 않는다
            };
            req.Options.AddRange(opts);
            // 구간36 P4 — 같은 종류로 잘못 골랐으면 암약으로 떨어뜨리지 않고 다시 고르게 한다.
            // (선택지 활성화 판정이 서로 다른 2개를 낼 수 있음을 보장한다.)
            PaymentResult pay = null;
            bool different = false;
            for (int attempt = 0; attempt < 20 && !different; attempt++)
            {
                pay = Ui.Pay(req);
                if (pay == null || pay.Cancelled) break;
                // 같은 카드를 두 옵션으로 중복 지불한 경우도 무효다.
                var usedCards = pay.Used.Where(o => o.Card != null).Select(o => o.Card).ToList();
                if (usedCards.Count != usedCards.Distinct().Count()) { Say("감독의 지시: 같은 카드를 두 번 낼 수 없습니다. 다시 고르세요."); continue; }
                var kinds = new List<string>();
                foreach (ResourceOption o in pay.Used)
                    for (int i = 0; i < o.Value; i++) kinds.Add(o.Type);
                different = pay.Total >= 2 && kinds.Where(t => t != "wild").Distinct().Count()
                            + kinds.Count(t => t == "wild") >= 2;
                if (!different) Say("감독의 지시: 서로 다른 자원 2개를 골라야 합니다. 다시 고르세요.");
            }
            if (!different)
            {
                Say("감독의 지시: 서로 다른 자원을 내지 않아 모조가 암약합니다.");
                VillainScheming("감독의 지시");
                return;
            }
            ApplyPayment(pay, 2);
            Ui.Refresh();
        }

        /// <summary>39034 톱 빌링.</summary>
        public void W66TopBilling(Card c)
        {
            foreach (Card ch in W66FriendlyCharacters()) Heal(ch, 1);
            W66ThreatEachFriendly(2, "톱 빌링");
            Ui.Refresh();
        }

        /// <summary>내가 조종하는 캐릭터(히어로 + 동료).</summary>
        private List<Card> W66FriendlyCharacters()
        {
            var list = new List<Card>();
            if (Identity != null) list.Add(Identity);
            list.AddRange(Play.Where(x => x.Def != null && x.Def.Kind == CardType.Ally));
            return list;
        }

        private void W66ThreatEachFriendly(int n, string why)
        {
            if (n <= 0) return;
            foreach (Card ch in W66FriendlyCharacters())
            {
                ch.Threat += n;
                Say($"{why}: '{ch.Name}'에 위협 {n} → {ch.Threat}");
            }
            Ui.Refresh();
        }

        /// <summary>모든 플레이어의 아군 캐릭터(선 플레이어 순서).</summary>
        private List<Card> W66AllFriendlyCharacters()
        {
            var list = new List<Card>();
            foreach (PlayerState p in LivingPlayersFromFirst())
            {
                if (p.Identity != null) list.Add(p.Identity);
                list.AddRange(p.Play.Where(x => x.Def != null && x.Def.Kind == CardType.Ally));
            }
            return list;
        }

        /// <summary>각 아군 캐릭터에 위협(39023·39024 공개될 때 — 전 플레이어).</summary>
        private void W66ThreatEachAllFriendly(int n, string why)
        {
            if (n <= 0) return;
            foreach (Card ch in W66AllFriendlyCharacters())
            {
                ch.Threat += n;
                Say($"{why}: '{ch.Name}'에 위협 {n} → {ch.Threat}");
            }
            Ui.Refresh();
        }

        // ══════════════════════════════════════════════ 범죄 모듈러

        /// <summary>부가 음모가 격파되면 플레이 영역의 '사건 구성'에 단서 카운터.</summary>
        public void W66BuildTheCaseInPlay()
        {
            if (!IsMojoMania) return;
            foreach (Card ob in W66AllPlay.Where(c => c.Def != null && c.Def.Code == "39036").ToList())
                W66BuildTheCase(ob);
        }

        /// <summary>39036 사건 구성 — 부가 음모가 격파된 뒤 단서 카운터.</summary>
        public void W66BuildTheCase(Card obligation)
        {
            if (obligation == null) return;
            obligation.Counters += 1;
            Say($"사건 구성: 단서 카운터 1개 → {obligation.Counters}/3");
            if (obligation.Counters >= 3)
            {
                // 웨이브6 검수 A — 자동 버리기도 '의무를 버린 뒤'라 39060 모조는 못말려 반응이 열린다.
                PlayerState owner = obligation.Owner ??
                    Players.FirstOrDefault(pl => pl.Play.Contains(obligation));
                foreach (PlayerState pl in Players) pl.Play.Remove(obligation);
                Play.Remove(obligation);
                ResetCard(obligation);
                obligation.Zone = Zone.EncounterDiscard;
                EncounterDiscard.Add(obligation);
                Say("사건 구성: 단서 카운터 3개 — 이 의무 카드를 버립니다.");
                W66AfterObligationDiscarded(owner, obligation.Name);
            }
            Ui.Refresh();
        }

        /// <summary>39037·39038·39039 — 자원 X개를 소비해 위협 X 제거.</summary>
        public void W66SpendThreatAction(Card scheme, string resName)
        {
            if (scheme == null || !SideSchemes.Contains(scheme)) return;
            if (Form != Form.Hero) { Say($"{scheme.Name}: 히어로 행동입니다."); Ui.Sound(SoundKind.Deny); return; }
            if (scheme.Threat <= 0) { Say($"{scheme.Name}: 위협이 없습니다."); Ui.Sound(SoundKind.Deny); return; }
            // 39037이 있으면 다른 음모의 위협은 제거할 수 없다 — 자원을 내기 전에 막는다.
            if (scheme.Def.Code != "39037" && SideSchemes.Any(x => x.Def != null && x.Def.Code == "39037" && !IsTextBlanked(x)))
            { Say("범죄 현장 수사: 다른 음모의 위협은 제거할 수 없습니다."); Ui.Sound(SoundKind.Deny); return; }
            int max = Math.Min(scheme.Threat, BuildPaymentOptions(null).Where(o => o.Type == resName || o.Type == "wild").Sum(o => o.Value));
            if (max <= 0) { Say($"{scheme.Name}: 쓸 자원이 없습니다."); Ui.Sound(SoundKind.Bad); return; }
            var p = new ChoicePrompt
            {
                Title = scheme.Name,
                Message = $"{resName} 자원 X개를 소비해 위협 X를 제거합니다.",
                PreviewCode = scheme.Def.Code
            };
            for (int i = 1; i <= max; i++) p.Add($"X = {i} (위협 {i} 제거)", i);
            int pick = Choose(p);
            if (pick < 0) return;
            int x = (int)p.Options[pick].Tag;
            var opts = BuildPaymentOptions(null).Where(o => o.Type == resName || o.Type == "wild").ToList();
            var req = new PaymentRequest
            {
                Title = scheme.Name,
                Message = $"자원 {x}개를 소비합니다.",
                Card = scheme.Def,
                Cost = x,
                CancelLabel = "취소"
            };
            req.Options.AddRange(opts);
            PaymentResult pay = Ui.Pay(req);
            if (pay == null || pay.Cancelled || pay.Total < x) return;
            ApplyPayment(pay, x);
            RemoveThreat(scheme, x, scheme.Name);
            Ui.Refresh();
        }

        /// <summary>39040 모조는 기본이지.</summary>
        public void W66Elementary(Card c)
        {
            var p = new ChoicePrompt
            {
                Title = "모조는 기본이지",
                Message = "하나를 고르세요.",
                PreviewCode = "39040",
                Cancelable = false, CancelLabel = null   // 2026-12-24 — 둘 중 하나를 반드시 고른다
            };
            // 구간36 E2 — RRG MOVE: 음모에서 옮긴 위협은 그 음모에서 제거된 것으로 본다.
            // 39037 범죄 현장 수사가 도는 동안 다른 음모는 후보에서 제외한다(39037 자신은 허용).
            bool hasScheme = VisibleSideSchemes().Any(s => !W66BlocksThreatRemoval(s, true)); // 구간11 재검수 B: 3B 제외
            p.Add("부가 음모 하나의 위협을 메인 음모로 옮긴다", "move",
                hasScheme ? null : "플레이 영역에 부가 음모가 없습니다", hasScheme);
            p.Add("부가 음모가 나올 때까지 조우 덱을 버리고 공개한다", "dig");
            int pick = Choose(p);
            if (pick == 0)
            {
                var schemes = VisibleSideSchemes().Where(s => !W66BlocksThreatRemoval(s, true)).ToList();
                if (schemes.Count == 0) { Say("모조는 기본이지: 위협을 옮길 수 있는 부가 음모가 없습니다."); return; }
                Card s = schemes.Count == 1 ? schemes[0] : PickCharacter("위협을 옮길 부가 음모", schemes, true);
                if (s == null) return;
                int n = s.Threat;
                s.Threat = 0;
                W66MoveThreatToMainScheme(n,
                    $"모조는 기본이지: '{s.Name}'의 위협 {Josa.Eul(n)} 메인 음모로 옮깁니다. (부가 음모 격파)");
                if (!GameEnded) W66DefeatSideScheme(s, "모조는 기본이지");
                return;
            }
            // 덱이 비면 그 자리에서 끝난다(버린 더미를 섞어 이어서 버리지 않는다).
            // 구간36 A3 — 끝난 뒤 재섞기+가속 토큰은 공용 관례대로 처리한다.
            while (EncounterDeck.Count > 0 && !GameEnded)
            {
                Card top = TopEncounter();
                if (top == null) break;
                ToEncounterDiscard(top);
                Say($"모조는 기본이지: {Josa.QEul(top.Name)} 버립니다.");
                if (top.Def.Kind == CardType.SideScheme)
                {
                    // 버린 그 부가 음모를 공개한다. RevealEncounterCard 는 덱 맨 위
                    // 다른 카드를 뽑아 공개하므로, 버린 더미에서 뺀 이 음모가
                    // 어느 구역에도 남지 않아 증발했다(39031·39038·39039).
                    EncounterDiscard.Remove(top);
                    RevealDealtEncounterCard(top, "모조는 기본이지", Active);
                    return;
                }
            }
            ResetEncounterDeckIfEmpty();
            Ui.Refresh();
        }

        // ══════════════════════════════════════════════ 판타지 모듈러

        public void W66DragonDefeat(Card minion)
        {
            foreach (PlayerState p in LivingPlayersFromFirst())
            {
                using (As(p)) DrawToHand(4);
            }
            Say("드래곤: 격파 — 각 플레이어가 카드를 4장 뽑습니다.");
        }

        public void W66GoblinDefeat(Card minion)
        {
            PlayerState who = LastMinionDefeatCredit ?? Active;
            using (As(who))
            {
                Card sch = PickSchemeForThreatRemoval(2);
                if (sch != null) RemoveThreat(sch, 2, "고블린");
            }
        }

        public void W66TrollDefeat(Card minion)
        {
            PlayerState who = LastMinionDefeatCredit ?? Active;
            using (As(who))
            {
                var allies = Discard.Where(c => c.Def != null && c.Def.Kind == CardType.Ally).ToList();
                if (allies.Count == 0) { Say("트롤: 버린 더미에 동료가 없습니다."); return; }
                var p = new ChoicePrompt
                {
                    Title = "트롤",
                    Message = "버린 더미의 동료 1명을 플레이 영역에 놓을까요?",
                    PreviewCode = "39044",
                    CancelLabel = "그만둔다"
                };
                p.Add("놓는다");
                if (Choose(p) != 0) return;
                Card ally = allies.Count == 1 ? allies[0]
                    : PickCharacter("트롤 — 플레이에 놓을 동료", allies);
                if (ally == null) return;
                Discard.Remove(ally);
                ResetCard(ally);
                ally.Zone = Zone.Play;
                ally.MaxHp = ally.Def.Hp;
                ally.Damage = 0;
                ally.Exhausted = false;
                ally.Owner = who;
                Play.Add(ally);
                Say($"트롤: 버린 더미에서 {Josa.QEul(ally.Name)} 플레이에 놓습니다.");
                // 구간37 E5 — 동료 한도는 진입 능력 해결 전에 정리한다(RRG ALLY LIMIT).
                EnforceAllyLimitAfterPlay(ally);
                if (Play.Contains(ally)) OnAllyEnter(ally);
                Ui.Refresh();
            }
        }

        public void W66FetchQuestDefeat(Card scheme)
        {
            foreach (PlayerState p in LivingPlayersFromFirst())
            {
                if (GameEnded) break;
                using (As(p))
                {
                    if (Deck.Count == 0) continue;
                    // 플레이할 수 있는 카드만 후보 — 자원 카드·난입 전용·요구 자원 카드는 제외
                    // (혼돈 마법 15003과 같은 기준).
                    var pool = Deck.Where(x => x.Def != null && x.Def.Faction != Faction.Encounter
                        && x.Def.Kind != CardType.Resource
                        && PlayBlockReason(x) == null
                        && string.IsNullOrEmpty(RequirementMixOf(x.Def.Code))).ToList();
                    if (pool.Count == 0) { Shuffle(Deck); continue; }
                    var p2 = new ChoicePrompt
                    {
                        Title = "심부름 퀘스트",
                        Message = "덱에서 카드 1장을 찾아 무료로 플레이합니다.",
                        PreviewCode = "39045",
                        CancelLabel = "그만둔다"
                    };
                    foreach (Card c in pool) p2.Add(c.Name, c);
                    int pick = Choose(p2);
                    if (pick < 0) { Shuffle(Deck); continue; }
                    Card found = (Card)p2.Options[pick].Tag;
                    Deck.Remove(found);
                    found.Zone = Zone.Hand;
                    EnterHand(Active, found);
                    Shuffle(Deck);
                    Say($"심부름 퀘스트: 덱에서 {Josa.QEul(found.Name)} 찾아 무료로 플레이합니다.");
                    PlayCardFree(found, fromHand: false);   // 구간37 E7 — 덱에서 플레이, 손에서 플레이 아님
                }
            }
            Ui.Refresh();
        }

        public void W66ManaDrain(Card c)
        {
            var types = new[] { "energy", "mental", "physical" };
            var names = new[] { "[energy] 에너지", "[mental] 정신", "[physical] 육체" };
            var p = new ChoicePrompt
            {
                Title = "마나 흡수",
                Message = "버릴 자원 종류를 고르세요.",
                PreviewCode = "39046",
                Cancelable = false   // 구간3 — 강제 선택, 취소로 건너뛰기 금지
            };
            for (int i = 0; i < types.Length; i++) p.Add(names[i], types[i]);
            int pick = Choose(p);
            if (pick < 0) return;
            string type = (string)p.Options[pick].Tag;
            foreach (PlayerState pl in LivingPlayersFromFirst())
            {
                using (As(pl))
                {
                    DrawToHand(2);
                    foreach (Card h in Hand.Where(x => x.Def.Res.Contains(type)).ToList())
                    {
                        DiscardFromHand(h, "마나 흡수");
                        Say($"마나 흡수: {Josa.QEul(h.Name)} 버립니다.");
                    }
                }
            }
            Ui.Refresh();
        }

        // ══════════════════════════════════════════════ 호러 모듈러

        /// <summary>39048 말뚝 탄띠 — 공개 시 선택 장착.</summary>
        public void W66BandolierReveal(Card c)
        {
            var opts = BuildPaymentOptions(null);
            if (opts.Count > 0)
            {
                var p = new ChoicePrompt
                {
                    Title = "말뚝 탄띠",
                    Message = "자원 1개를 소비해 이 카드를 아이덴티티에 장착할까요?",
                    PreviewCode = "39048",
                    CancelLabel = "버린다"
                };
                p.Add("장착한다");
                if (Choose(p) == 0)
                {
                    var req = new PaymentRequest
                    {
                        Title = "말뚝 탄띠",
                        Message = "자원 1개를 소비합니다.",
                        Card = c.Def,
                        Cost = 1,
                        CancelLabel = "취소"
                    };
                    req.Options.AddRange(opts);
                    PaymentResult pay = Ui.Pay(req);
                    if (pay != null && !pay.Cancelled && pay.Total >= 1)
                    {
                        ApplyPayment(pay, 1);
                        c.Zone = Zone.Play;
                        InitEntryCounters(c);   // 사용 (말뚝 카운터 3) — 다시 공개돼도 채운다
                        c.Host = Identity;
                        Identity.Attachments.Add(c);
                        Say("말뚝 탄띠를 아이덴티티에 장착합니다. (말뚝 카운터 3)");
                        Ui.Refresh();
                        return;
                    }
                }
            }
            ToEncounterDiscard(c);
            Say("말뚝 탄띠를 버립니다.");
            Ui.Refresh();
        }

        /// <summary>39048 말뚝 탄띠 — 카드 클릭 시 안내(실제 사용은 기본 공격 중 난입).</summary>
        public void W66BandolierAction(Card c)
        {
            Ui.Refresh();
        }

        /// <summary>39048 — 기본 공격 중 난입 제안. 쓰면 공격력 +1·관통.</summary>
        public void W66OfferBandolier(ref int atkValue, ref bool piercing)
        {
            if (Form != Form.Hero || Identity == null) return;
            Card c = Identity.Attachments.FirstOrDefault(a => a.Def != null && a.Def.Code == "39048"
                && a.Counters > 0 && !IsTextBlanked(a));
            if (c == null) return;
            var p = new ChoicePrompt
            {
                Title = "말뚝 탄띠",
                Message = $"말뚝 카운터 1개를 제거해 이번 기본 공격의 공격력 +1, 관통을 얻을까요? (남은 카운터 {c.Counters})",
                PreviewCode = "39048",
                Mode = ChoiceMode.Interrupt,
                CancelLabel = "그만둔다"
            };
            p.Add("카운터를 제거한다 — 공격력 +1 · 관통");
            if (Choose(p) != 0) return;
            c.Counters -= 1;
            atkValue += 1;
            piercing = true;
            Say($"말뚝 탄띠: 말뚝 카운터 1개 제거 → 이번 기본 공격 공격력 +1 · 관통 (남은 {c.Counters})");
            if (c.Counters <= 0)
            {
                Identity.Attachments.Remove(c);
                c.Host = null;
                ToEncounterDiscard(c);
                Say("말뚝 탄띠: 마지막 카운터가 제거되어 이 카드를 버립니다. (사용)");
            }
            Ui.Refresh();
        }

        /// <summary>
        /// 39049 광신도의 강제 반응이 해결되는 동안 신속 해결을 미뤄 둔 하수인(크라켄).
        /// PutMinion 끝의 ResolveQuickstrike가 이 카드를 보면 지금은 공격하지 않고,
        /// 광신도를 버린 뒤 W66CultistAfterActivation이 직접 ResolveQuickstrike를 부른다.
        /// </summary>
        private Card _w66DeferredQuickstrike;

        /// <summary>이 하수인의 신속이 39049 강제 반응 완료 뒤로 미뤄져 있는가(Encounter.ResolveQuickstrike).</summary>
        public bool W66IsQuickstrikeDeferred(Card minion) =>
            minion != null && ReferenceEquals(minion, _w66DeferredQuickstrike);

        /// <summary>39049 광신도 — 활성화 뒤 크라켄 소환 후 자신은 버려진다.</summary>
        public void W66CultistAfterActivation(Card minion)
        {
            if (minion == null || !Minions.Contains(minion)) return;
            Card k = TakeFromEncounter("39050");
            if (k == null)
            {
                k = EncounterDiscard.FirstOrDefault(x => x.Def != null && x.Def.Code == "39050");
                if (k != null) EncounterDiscard.Remove(k);
            }
            if (k != null)
            {
                k.Zone = Zone.Play;
                // 크라켄의 신속(호러 배경 39047이 각 하수인에게 부여하는 경우 포함)은
                // 이 강제 반응이 끝난 뒤(크라켄을 놓고 광신도를 버린 뒤)에 해결한다.
                // PutMinion 안의 등장 반응 순서는 그대로 두고 신속만 미룬다.
                Card prevDeferred = _w66DeferredQuickstrike;
                _w66DeferredQuickstrike = k;
                try { PutMinion(k, false); }   // v3.15.8 — 플레이에 놓는다
                finally { _w66DeferredQuickstrike = prevDeferred; }
                Say("광신도: '크라켄'을 당신과 교전하도록 플레이에 놓습니다.");
            }
            else Say("광신도: 조우 덱과 버린 더미에 '크라켄'이 없습니다.");
            Shuffle(EncounterDeck);   // v3.15.18 — 39049 탐색(RRG p.39)
            if (!W65PsionicShieldSave(minion))   // 항목10 — 버림 대신 치료(위협 이동도 없음)
            {
                W66MoveCharacterThreat(minion);   // 39025b — 플레이를 떠나면 위협을 메인 음모로
                DiscardAttachmentsOf(minion, "광신도 버림"); // 봇 전 조합 — 장착물(사이버 개조) 유실 방지
                W5FDiscardFacedownBoosts(minion);
                Minions.Remove(minion);
                ResetCard(minion);
                minion.Zone = Zone.EncounterDiscard;
                EncounterDiscard.Add(minion);
                Say("광신도를 버립니다.");
            }
            Ui.Refresh();
            // 강제 반응 완료 — 미뤄 둔 크라켄 신속을 이제 해결한다.
            // 공개 중이면 PutMinion이 신속을 공개 대기 큐에 이미 담아 두었으므로
            // 여기서 또 부르면 두 번 공격한다. 그 경우 큐의 신속이 공개 종료 뒤
            // (광신도 버림 뒤이기도 하다) 한 번만 해결된다.
            if (k != null && !IsRevealing && !GameEnded && Minions.Contains(k))
                ResolveQuickstrike(k);
        }

        public void W66KrakenAfterActivation(Card minion)
        {
            foreach (Card ch in W66AllCharacters().Where(x => x != minion).ToList())
                DealDamage(ch, 1, false, "크라켄", true);
            Ui.Refresh();
        }

        public void W66KrakenDefeat(Card minion)
        {
            foreach (Card ch in W66AllFriendlyCharacters()) Heal(ch, 1);
            Say("크라켄: 격파 — 각 아군 캐릭터의 피해를 1 회복합니다.");
            Ui.Refresh();
        }

        public void W66VampireAfterAttack(Card minion, bool dealt)
        {
            if (minion == null || !Minions.Contains(minion) || !dealt || IsTextBlanked(minion)) return;
            if (minion.Damage > 0)
            {
                int before = minion.Damage;
                minion.Damage = 0;
                Say($"뱀파이어: 피해를 준 뒤 피해 {before}를 모두 회복합니다.");
            }
            else
            {
                AddStatus(minion, Status.Tough, "강인함");
                Say("뱀파이어: 회복한 피해가 없어 강인함 상태 카드를 받습니다.");
            }
            Ui.Refresh();
        }

        public void W66WerewolfEnter(Card minion)
        {
            if (minion == null) return;
            var allies = Play.Where(x => x.Def.Kind == CardType.Ally && !x.Def.Permanent).ToList(); // 영속 제외
            if (allies.Count == 0) { Say("늑대인간 무리: 격파할 동료가 없습니다."); return; }
            Card ally = allies.Count == 1 ? allies[0]
                : PickCharacter("늑대인간 무리 아래에 뒷면으로 놓을 동료", allies, true);
            if (ally == null) return;
            // 구간37 E6 — 카드 능력으로 격파돼도 격파다. 일반 격파 경로를 타서
            // "격파될 때" 반응·이탈 훅이 발동하게 하고, 목적지만 아래 뒷면으로 바꾼다.
            // 격파가 대체·구제돼 버린 더미로 가지 않았으면 아래에 놓지 않는다.
            DefeatAlly(ally);
            bool inDiscard = EncounterDiscard.Contains(ally) ||
                Players.Any(p => p != null && p.Discard.Contains(ally));
            if (inDiscard)
            {
                EncounterDiscard.Remove(ally);
                foreach (PlayerState p in Players) if (p != null) p.Discard.Remove(ally);
                ResetCard(ally);
                ally.Zone = Zone.SetAside;
                ally.FaceDown = true;
                ally.Host = minion;
                minion.Attachments.Add(ally);
                Say($"늑대인간 무리: {Josa.QEul(ally.Name)} 이 하수인 아래에 뒷면으로 놓습니다.");
            }
            Ui.Refresh();
        }

        /// <summary>39052 늑대인간 무리 — 격파될 상황이면 아래 동료를 버리고 피해를 회복한다.</summary>
        public bool W66WerewolfWouldBeDefeated(Card minion)
        {
            if (minion == null || minion.Def == null || minion.Def.Code != "39052") return false;
            Card under = minion.Attachments.FirstOrDefault(a => a.FaceDown
                && a.Def != null && a.Def.Kind == CardType.Ally);
            if (under == null) return false;
            minion.Attachments.Remove(under);
            under.Host = null;
            under.FaceDown = false;
            ResetCard(under);
            under.Zone = Zone.Discard;
            PlayerState underOwner = under.Owner != null && Players.Contains(under.Owner) ? under.Owner : Active;
            underOwner.Discard.Add(under);
            minion.Damage = 0;
            Say("늑대인간 무리: 격파 대신 아래의 동료를 버리고 피해를 모두 회복합니다.");
            Ui.Refresh();
            return true;
        }

        /// <summary>모든 캐릭터(히어로·동료·빌런·하수인).</summary>
        private List<Card> W66AllCharacters()
        {
            var list = W66AllFriendlyCharacters();
            if (Villain != null) list.Add(Villain);
            list.AddRange(Minions);
            return list;
        }

        // ══════════════════════════════════════════════ SF 모듈러

        public void W66AvalancheEngage(Card minion)
        {
            if (minion == null || IsTextBlanked(minion)) return;
            // 소진할 수 있는(준비된) 캐릭터만 고를 수 있다.
            var chars = new List<Card>();
            if (Identity != null && !Identity.Exhausted) chars.Add(Identity);
            chars.AddRange(Play.Where(x => x.Def.Kind == CardType.Ally && !x.Exhausted && x.MaxHp > x.Damage));
            if (chars.Count == 0) return;
            Card who = PickCharacter("아발란체 9.0 — 소진할 캐릭터", chars, true) ?? chars[0];   // 강제 반응 — 취소로 피할 수 없다
            who.Exhausted = true;
            DealDamage(who, 1, false, "아발란체 9.0", true);
            Say($"아발란체 9.0: {Josa.QEul(who.Name)} 소진하고 피해 1");
            Ui.Refresh();
        }

        public void W66MagnetoAfterActivation(Card minion)
        {
            if (minion == null || !Minions.Contains(minion) || IsTextBlanked(minion)) return;
            minion.Counters += 1;
            Say($"매그니토 2.6: 자기 카운터 1개 → {minion.Counters}");
            for (int i = 0; i < minion.Counters && Hand.Count > 0; i++)
            {
                Card drop = PickCharacter("매그니토 2.6 — 버릴 카드", Hand.ToList(), true) ?? Hand[0];   // 강제 — 취소 불가
                DiscardFromHand(drop, "매그니토 2.6");
                Say($"매그니토 2.6: 손에서 {Josa.QEul(drop.Name)} 버립니다.");
            }
            Ui.Refresh();
        }

        /// <summary>
        /// 공격이 아닌 활성화(암약) 뒤의 '활성화한 뒤' 강제 반응.
        /// <paramref name="activationCancelled"/>가 true면 활성화 자체가 없었던 것으로 본다 —
        /// 기절·혼란으로 취소된 활성화(24018 그림 형제 전례)와, 신속·카드 효과 공격처럼
        /// 활성화가 아닌데 암약으로 대체된 경우다. 이때 39029·39049·39050·39056은 발동하지 않는다.
        /// 정상 공격 활성화는 W66AfterMinionAttack이 activation 인자로 같은 판정을 한다.
        /// </summary>
        public void W66AfterMinionActivation(Card minion, bool activationCancelled = false)
        {
            if (!IsMojoMania || minion == null || minion.Def == null || GameEnded) return;
            if (activationCancelled) return;
            // 암약 활성화 뒤에도 '활성화한 뒤' 강제 반응은 발동한다.
            if (IsTextBlanked(minion)) return;
            switch (minion.Def.Code)
            {
                case "39029": W66SupportingActorAfterActivation(minion); break;
                case "39049": W66CultistAfterActivation(minion); break;
                case "39050": W66KrakenAfterActivation(minion); break;
                case "39056": W66MagnetoAfterActivation(minion); break;
            }
        }

        public void W66PyroAttacks(Card minion)
        {
            if (minion == null || IsTextBlanked(minion)) return;
            Say("파이로 4.0: 공격할 때 간접 피해 2.");
            AssignDamage(2, "파이로 4.0");
            Ui.Refresh();
        }

        /// <summary>지금 플레이어가 조종하는 업그레이드 전부(장착된 업그레이드 포함).</summary>
        private List<Card> W66ControlledUpgrades()
        {
            var list = new List<Card>();
            foreach (Card c in Play)
            {
                if (c == null || c.Def == null) continue;
                if (c.Def.Kind == CardType.Upgrade && !list.Contains(c)) list.Add(c);
                foreach (Card a in c.Attachments)
                    if (a != null && a.Def != null && a.Def.Kind == CardType.Upgrade && !list.Contains(a)) list.Add(a);
            }
            if (Identity != null)
                foreach (Card a in Identity.Attachments)
                    if (a != null && a.Def != null && a.Def.Kind == CardType.Upgrade && !list.Contains(a)) list.Add(a);
            return list;
        }

        public void W66ToadEngage(Card minion)
        {
            if (minion == null || IsTextBlanked(minion)) return;
            var ups = W66ControlledUpgrades().Where(x => !x.Def.Permanent).ToList(); // 영속 제외
            if (ups.Count == 0) { Say("토드 2.0: 가져갈 업그레이드가 없습니다."); return; }
            Card up = PickCharacter("토드 2.0 아래에 뒷면으로 놓을 업그레이드", ups, true) ?? ups[0];   // 강제 반응
            if (up.Owner == null) up.Owner = Active;
            Play.Remove(up);
            if (up.Host != null) { up.Host.Attachments.Remove(up); up.Host = null; }
            foreach (Card a in up.Attachments.ToList()) DiscardFromPlay(a);
            ResetCard(up);
            up.Zone = Zone.SetAside;
            up.FaceDown = true;
            up.Host = minion;
            minion.Attachments.Add(up);
            Say($"토드 2.0: {Josa.QEul(up.Name)} 이 하수인 아래에 뒷면으로 놓습니다.");
            Ui.Refresh();
        }

        public void W66ToadDefeat(Card minion)
        {
            if (minion == null) return;
            // 토드 아래 뒷면으로 놓인 카드만 소유자의 손으로 돌아간다(다른 장착물은 평소대로 정리).
            foreach (Card c in minion.Attachments.Where(a => a != null && a.FaceDown).ToList())
            {
                minion.Attachments.Remove(c);
                c.Host = null;
                ResetCard(c);
                c.FaceDown = false;
                c.Zone = Zone.Hand;
                PlayerState who = c.Owner != null && Players.Contains(c.Owner) ? c.Owner : Active;
                EnterHand(who, c);
                Say($"토드 2.0: {Josa.QEul(c.Name)} 소유자의 손으로 되돌립니다.");
            }
            Ui.Refresh();
        }

        /// <summary>39059 아이스-테로이드 M — 라운드 끝에 선 플레이어가 하수인을 찾아 교전.</summary>
        public void W66IceTeroidEndOfRound()
        {
            if (!IsMojoMania || !SideSchemes.Any(s => s.Def != null && s.Def.Code == "39059" && !IsTextBlanked(s))) return;   // 구간37 A4 — 본문 무효면 라운드 끝 소환도 없다
            PlayerState first = Players[Math.Max(0, Math.Min(Players.Count - 1, FirstPlayerIndex))];
            using (As(first))
            {
                // 선 플레이어가 조우 덱과 버린 더미에서 하수인 1명을 골라 찾는다.
                var pool = EncounterDeck.Concat(EncounterDiscard)
                    .Where(x => x.Def != null && x.Def.Kind == CardType.Minion).ToList();
                Card m = pool.Count == 0 ? null
                    : PickCharacter("아이스-테로이드 M — 찾아 교전할 하수인", pool, true) ?? pool[0];
                if (m != null)
                {
                    EncounterDeck.Remove(m);
                    EncounterDiscard.Remove(m);
                    m.Zone = Zone.Play;
                    PutMinion(m, false);   // v3.15.8 — 찾아서 놓기
                    Say($"아이스-테로이드 M: 선 플레이어가 {Josa.QEul(m.Name)} 찾아 교전 상태로 놓습니다.");
                }
                else Say("아이스-테로이드 M: 조우 덱과 버린 더미에 하수인이 없습니다.");
                Shuffle(EncounterDeck);
            }
            Ui.Refresh();
        }

        // ══════════════════════════════════════════════ 시트콤 모듈러 (의무 5종)

        public bool W66ResolveObligation(Card c)
        {
            if (!IsMojoMania || c == null || c.Def == null) return false;
            string code = c.Def.Code;
            if (code != "39030" && code != "39036" && code != "39061" && code != "39062" &&
                code != "39063" && code != "39064" && code != "39065") return false;
            if (!Play.Contains(c))
            {
                c.Zone = Zone.Play;
                Play.Add(c);
            }
            // 의무는 공개한 플레이어의 것이다(상시 효과·일상 행동의 기준).
            c.Owner = Active;
            if (code == "39030")
            {
                c.Threat = 10;
                Say("파파라치: 이곳에 위협 10으로 플레이에 놓입니다. (턴이 끝나면 메인 음모로 옮겨집니다)");
            }
            else if (code == "39036")
            {
                c.Counters = 0;
                Say("사건 구성: 부가 음모가 격파될 때마다 단서 카운터가 쌓입니다. (3개면 버립니다)");
            }
            else if (code == "39065")
            {
                // 정리1D — 선동 3은 공용 선동 경로로 해결한다. 수동으로 위협을 놓으면
                // 범죄 장르(39035)의 "다른 각 조우 카드 선동 +1"이 이 카드에만 안 붙었다.
                ApplyIncite(c);
            }
            else Say($"{c.Name}: 플레이 영역에 놓입니다. (일상 행동으로 버립니다)");
            // 39063 별난 커플 — 한도가 줄어든 즉시 초과 동료를 버린다.
            if (code == "39063")
            {
                int guard = 0;
                while (AllyCount > AllyLimit && guard++ < 8)
                {
                    // 구간37 A5 — 한도에 세는 동료만 버릴 후보(AllyCount와 같은 기준).
                    var allies = Play.Where(x => CountsTowardAllyLimit(Active, x)).ToList();
                    if (allies.Count == 0) break;
                    Card drop = PickCharacter("별난 커플 — 동료 한도를 넘어 버릴 동료", allies, true) ?? allies[0];
                    Say($"별난 커플: 동료 한도({AllyLimit})를 넘어 {Josa.QEul(drop.Name)} 버립니다.");
                    DiscardFromPlay(drop, "동료 한도 초과");
                }
            }
            Ui.Refresh();
            return true;
        }

        /// <summary>의무 카드를 버린다(소유자 지정).</summary>
        private void W66DiscardObligation(Card c, PlayerState owner, string why)
        {
            if (c == null) return;
            PlayerState who = owner ?? Active;
            who.Play.Remove(c);
            ResetCard(c);
            c.Zone = Zone.EncounterDiscard;
            EncounterDiscard.Add(c);
            Say($"{c.Name}: {why} → 이 의무 카드를 버립니다.");
            W66AfterObligationDiscarded(who, c.Name);
            Ui.Refresh();
        }

        public void W66ObligationAction(Card c)
        {
            if (c == null || c.Def == null) return;
            string code = c.Def.Code;
            // 구간36 E4 — RRG Ability: 의무 능력은 그 의무를 가진 플레이어만 발동할 수 있다.
            // 39030은 Action이라 일상 형태 제한은 없지만 소유자 검사는 같다.
            if (code == "39030")
            {
                if (!Play.Contains(c))
                {
                    Say($"{c.Name}: 이 의무를 가진 플레이어만 행동을 쓸 수 있습니다.");
                    Ui.Sound(SoundKind.Deny);
                    return;
                }
                W66PaparazziAction(c);
                return;
            }
            // 시트콤 의무의 일상 행동은 그 의무를 가진 플레이어만 쓸 수 있다.
            if (!Play.Contains(c))
            {
                Say($"{c.Name}: 이 의무를 가진 플레이어만 일상 행동을 쓸 수 있습니다.");
                Ui.Sound(SoundKind.Deny);
                return;
            }
            // 정리1D — 39065는 강제 난입(규칙을 찾아보면 혼란) 수동 선언이 형태와
            // 무관하므로 일상 형태 검사 전에 따로 연다.
            if (code == "39065")
            {
                W66WatchMePlayAction(c);
                return;
            }
            if (Form != Form.AlterEgo)
            {
                Say($"{c.Name}: 일상 행동입니다. 일상 형태에서만 쓸 수 있습니다.");
                Ui.Sound(SoundKind.Deny);
                return;
            }
            switch (code)
            {
                case "39061":   // 가족 문제 — 아이덴티티와 각 서포트 소진
                {
                    if (Identity.Exhausted) { Say("가족 문제: 아이덴티티가 이미 소진되었습니다."); Ui.Sound(SoundKind.Deny); return; }
                    if (Play.Any(x => x.Def.Kind == CardType.Support && x.Exhausted)) { Say("가족 문제: 이미 소진된 서포트가 있어 각 서포트를 소진할 수 없습니다."); Ui.Sound(SoundKind.Deny); return; }
                    var p = new ChoicePrompt { Title = "가족 문제", Message = "아이덴티티와 서포트를 모두 소진해 이 의무를 버릴까요?", PreviewCode = code, CancelLabel = "그만둔다" };
                    p.Add("소진한다");
                    if (Choose(p) != 0) return;
                    Identity.Exhausted = true;
                    foreach (Card s in Play.Where(x => x.Def.Kind == CardType.Support)) s.Exhausted = true;
                    W66DiscardObligation(c, c.Owner, "아이덴티티와 서포트를 소진");
                    return;
                }
                case "39062":   // 성장통
                {
                    var ups = W66ControlledUpgrades().Where(x => !x.Def.Permanent).ToList();   // 장착된 업그레이드 포함 · 영속 제외
                    var handUps = Hand.Where(x => x.Def.Kind == CardType.Upgrade).ToList();
                    if (ups.Count == 0 && handUps.Count == 0)
                    {
                        Say("성장통: 버릴 업그레이드가 없습니다.");
                        Ui.Sound(SoundKind.Deny);
                        return;
                    }
                    var pool = new List<Card>();
                    pool.AddRange(ups);
                    pool.AddRange(handUps);
                    Card drop = PickCharacter("버릴 업그레이드", pool);
                    if (drop == null) return;
                    if (ups.Contains(drop)) DiscardFromPlay(drop, "성장통");
                    else DiscardFromHand(drop, "성장통");
                    Say($"성장통: 업그레이드 {Josa.QEul(drop.Name)} 버립니다.");
                    if (Discard.Count(x => x.Def.Kind == CardType.Upgrade) >
                        W66ControlledUpgrades().Count)
                        W66DiscardObligation(c, c.Owner, "버린 더미의 업그레이드가 더 많음");
                    Ui.Refresh();
                    return;
                }
                case "39063":   // 별난 커플
                {
                    var chars = new List<Card>();
                    if (!Identity.Exhausted) chars.Add(Identity);
                    chars.AddRange(Play.Where(x => x.Def.Kind == CardType.Ally && !x.Exhausted));
                    if (chars.Count < 2) { Say("별난 커플: 소진할 캐릭터가 2명 미만입니다."); Ui.Sound(SoundKind.Deny); return; }
                    var p = new ChoicePrompt { Title = "별난 커플", Message = "캐릭터 2명을 소진하고 버린 더미의 동료 1명을 덱에 섞어 넣을까요?", PreviewCode = code, CancelLabel = "그만둔다" };
                    p.Add("그렇게 한다");
                    if (Choose(p) != 0) return;
                    var picked = new List<Card>();
                    for (int i = 0; i < 2; i++)
                    {
                        Card who = PickCharacter("소진할 캐릭터", chars.Where(x => !picked.Contains(x)).ToList());
                        if (who == null) return;   // 2명을 소진하지 않으면 의무를 버릴 수 없다
                        picked.Add(who);
                    }
                    foreach (Card who in picked) who.Exhausted = true;
                    var discardAllies = Discard.Where(x => x.Def.Kind == CardType.Ally).ToList();
                    Card ally = discardAllies.Count == 0 ? null
                        : PickCharacter("덱에 섞어 넣을 동료", discardAllies, true) ?? discardAllies[0];
                    if (ally != null)
                    {
                        Discard.Remove(ally);
                        ResetCard(ally);
                        ally.Zone = Zone.Deck;
                        Deck.Add(ally);
                        Shuffle(Deck);
                        Say($"별난 커플: 버린 더미의 {Josa.QEul(ally.Name)} 덱에 섞어 넣습니다.");
                    }
                    W66DiscardObligation(c, c.Owner, "캐릭터 2명을 소진");
                    return;
                }
                case "39064":   // 이별 에피소드
                {
                    if (Hand.Count < 3) { Say("이별 에피소드: 손에 카드가 3장 미만입니다."); Ui.Sound(SoundKind.Deny); return; }
                    var p = new ChoicePrompt { Title = "이별 에피소드", Message = "손에서 카드 3장을 버리고 이 의무를 버릴까요?", PreviewCode = code, CancelLabel = "그만둔다" };
                    p.Add("버린다");
                    if (Choose(p) != 0) return;
                    var drops = new List<Card>();
                    for (int i = 0; i < 3; i++)
                    {
                        Card drop = PickCharacter("버릴 카드", Hand.Where(x => !drops.Contains(x)).ToList());
                        if (drop == null) return;   // 3장을 버리지 않으면 의무를 버릴 수 없다
                        drops.Add(drop);
                    }
                    foreach (Card drop in drops) DiscardFromHand(drop, "이별 에피소드");
                    Card target = (Players.Count > 1 ? PickCharacter("카드를 뽑을 플레이어", Players.Where(x => !x.Defeated).Select(x => x.Identity).ToList()) : null);
                    PlayerState who = Active;
                    if (target != null) who = Players.FirstOrDefault(pl => pl.Identity == target) ?? Active;
                    using (As(who)) DrawToHand(1);
                    W66DiscardObligation(c, c.Owner, "손에서 카드 3장을 버림");
                    return;
                }
                default:
                    Say($"{c.Name}: 아직 처리기가 없습니다.");
                    return;
            }
        }

        /// <summary>
        /// 정리1D — 39065 선택창이 열려 있는 동안의 재진입 가드.
        /// 프롬프트 대기 중에 의무 카드를 다시 눌러 선언 창이 겹쳐 뜨는 것을 막는다.
        /// </summary>
        private bool _w66WatchMePlayPromptOpen;

        /// <summary>
        /// 39065 내가 하는 거 봐 — 의무 카드 선택창.
        /// 강제 난입 "당신이 규칙을 찾아보면, 당신은 혼란합니다"는 게임 밖 행위라
        /// 엔진이 감지할 수 없어 수동 선언으로 받는다(2026-12-25 결정 (a)안).
        /// 선언은 형태와 무관하게 가능하고, 확인 문구를 거쳐 로그에 남긴 뒤
        /// 공용 상태 부여(AddStatus)로 혼란을 준다(확고·침착 등 상태 규칙 적용).
        /// 일상 행동(아이덴티티 소진+혼란 상태 카드 버리기→의무 버림)은 일상
        /// 형태에서만 쓸 수 있어 조건이 안 맞으면 비활성으로 보여 준다.
        /// </summary>
        public void W66WatchMePlayAction(Card c)
        {
            if (c == null || c.Def == null) return;
            if (_w66WatchMePlayPromptOpen)
            {
                Say("내가 하는 거 봐: 이미 선택창이 열려 있습니다.");
                Ui.Sound(SoundKind.Deny);
                return;
            }
            _w66WatchMePlayPromptOpen = true;
            try
            {
                bool canDiscard = Form == Form.AlterEgo && Identity.Confused && !Identity.Exhausted;
                string discardDetail = Form != Form.AlterEgo
                    ? "일상 행동 — 일상 형태에서만 쓸 수 있습니다."
                    : !Identity.Confused
                        ? "일상 행동 — 아이덴티티에 혼란 상태가 없습니다."
                        : Identity.Exhausted
                            ? "일상 행동 — 아이덴티티가 이미 소진되었습니다."
                            : "일상 행동 — 아이덴티티를 소진하고 혼란 상태 카드를 버립니다.";
                var p = new ChoicePrompt
                {
                    Title = "내가 하는 거 봐",
                    Message = "강제 난입: 당신이 규칙을 찾아보면, 당신은 혼란합니다.\n" +
                              "일상 행동: 아이덴티티를 소진하고 그 아이덴티티에서 혼란 상태 카드를 버립니다 → 이 의무 카드를 버립니다.",
                    PreviewCode = c.Def.Code,
                    CancelLabel = "그만둔다"
                };
                // 봇은 규칙을 찾아보지 않으므로 선언 선택지는 봇 답변 후보에서
                // 제외한다(BotSim·모바일 봇이 이 태그/문구로 거른다).
                p.Add("규칙을 찾아봤다 — 혼란을 받는다", "ruleLookup39065",
                      "규칙을 찾아봤다고 선언합니다. 확인 뒤 혼란 상태가 됩니다.");
                p.Add("일상 행동으로 버린다", "discard39065", discardDetail, canDiscard);
                int pick = Choose(p);
                if (pick == p.IndexOfTag("ruleLookup39065"))
                {
                    var confirm = new ChoicePrompt
                    {
                        Title = "내가 하는 거 봐",
                        Message = "정말 규칙을 찾아보셨나요?\n선언하면 아이덴티티가 혼란 상태가 되고, 이 선언은 로그에 남습니다.",
                        PreviewCode = c.Def.Code,
                        CancelLabel = "그만둔다"
                    };
                    confirm.Add("규칙을 찾아봤다 — 혼란을 받는다", "ruleLookup39065Confirm");
                    if (Choose(confirm) != 0) return;
                    Say("내가 하는 거 봐: 규칙을 찾아봤다고 선언합니다 — 강제 난입으로 혼란합니다.");
                    AddStatus(Identity, Status.Confused, "혼란");
                    Ui.Refresh();
                    return;
                }
                if (pick == p.IndexOfTag("discard39065"))
                {
                    // 선택창이 떠 있는 사이 상태가 바뀌었을 수 있어 다시 검사한다.
                    if (Form != Form.AlterEgo || !Identity.Confused || Identity.Exhausted)
                    {
                        Say("내가 하는 거 봐: 지금은 일상 행동으로 버릴 수 없습니다.");
                        Ui.Sound(SoundKind.Deny);
                        return;
                    }
                    Identity.Exhausted = true;
                    Identity.Status &= ~Status.Confused;
                    W66DiscardObligation(c, c.Owner, "혼란을 버림");
                    return;
                }
            }
            finally
            {
                _w66WatchMePlayPromptOpen = false;
            }
        }

        // ══════════════════════════════════════════════ 서부극 모듈러

        /// <summary>39067 생사 불문 — 인쇄 체력이 가장 높은 하수인에게 장착.</summary>
        public bool W66BountyAttach(Card c)
        {
            int topHp = Minions.Where(m => m.Def != null).Select(m => m.Def.Hp).DefaultIfEmpty(0).Max();
            var tied = Minions.Where(m => m.Def != null && m.Def.Hp == topHp).ToList();
            Card target = tied.Count == 0 ? null
                : tied.Count == 1 ? tied[0]
                : PickCharacter("생사 불문 — 인쇄 체력이 가장 높은 하수인", tied, true) ?? tied[0];
            if (target == null)
            {
                Say("생사 불문: 하수인이 없어 쇄도를 얻습니다.");
                Surge("생사 불문");
                ToEncounterDiscard(c);
                return true;
            }
            c.Zone = Zone.Play;
            c.Host = target;
            target.Attachments.Add(c);
            // 잔존 근사 11 — 39067 +3[per_hero]는 MaxHp 게터 동적 보정
            Say($"생사 불문: '{target.Name}'에게 장착 — 체력 +{3 * PlayerCount} → {target.MaxHp}");
            Ui.Refresh();
            return true;
        }

        public void W66BountyDefeat(Card attachment)
        {
            if (attachment == null || IsTextBlanked(attachment)) return;
            // 선 플레이어부터 각 플레이어가 자기 버린 더미에서 카드 1장을 골라 손에 넣는다(강제).
            foreach (PlayerState p in LivingPlayersFromFirst())
            {
                if (p.Defeated) continue;
                using (As(p))
                {
                    if (Discard.Count == 0) continue;
                    Card pick = PickCharacter("생사 불문 — 손에 넣을 카드", Discard.ToList(), true) ?? Discard[Discard.Count - 1];
                    Discard.Remove(pick);
                    ResetCard(pick);
                    pick.FaceDown = false;
                    pick.Zone = Zone.Hand;
                    EnterHand(Active, pick);
                    Say($"생사 불문: 버린 더미에서 {Josa.QEul(pick.Name)} 손에 넣습니다.");
                }
            }
            Ui.Refresh();
        }

        public void W66CardSharkAfterAttack(Card minion)
        {
            if (minion == null || IsTextBlanked(minion)) return;
            var gone = DiscardTopCards(3, "카드 도박꾼");
            var types = new HashSet<string>();
            foreach (Card c in gone)
                foreach (string r in c.Def.Res)
                    if (r != "wild") types.Add(r);
                    else types.Add("wild");
            int dmg = types.Count;
            if (dmg > 0)
            {
                Say($"카드 도박꾼: 서로 다른 자원 {dmg}가지 → 간접 피해 {dmg}");
                AssignDamage(dmg, "카드 도박꾼");
            }
            Ui.Refresh();
        }

        public void W66GunslingerEngage(Card minion)
        {
            if (minion == null || IsTextBlanked(minion)) return;
            var opts = BuildPaymentOptions(null).Where(o => o.Type == "energy" || o.Type == "wild").ToList();
            if (opts.Count < 2) return;
            var p = new ChoicePrompt
            {
                Title = "총잡이",
                Message = $"[energy][energy] 자원을 소비해 이 하수인에게 히어로 공격력({HeroAtk})만큼 피해를 줄까요?",
                PreviewCode = "39069",
                CancelLabel = "그만둔다"
            };
            p.Add("자원을 소비한다");
            if (Choose(p) != 0) return;
            var req = new PaymentRequest
            {
                Title = "총잡이",
                Message = "[energy] 자원 2개를 소비합니다.",
                Card = minion.Def,
                Cost = 2,
                CancelLabel = "취소"
            };
            req.Options.AddRange(opts);
            PaymentResult pay = Ui.Pay(req);
            if (pay == null || pay.Cancelled || pay.Total < 2) return;
            ApplyPayment(pay, 2);
            int atk = HeroAtk;
            Say($"총잡이: 히어로 공격력 {atk}만큼 피해.");
            DealDamage(minion, atk, false, "총잡이", true);
            Ui.Refresh();
        }

        public void W66GameOfCards(Card c)
        {
            DrawToHand(5);
            var discarded = new List<Card>();
            for (int i = 0; i < 5 && Hand.Count > 0; i++)
            {
                Card drop = PickCharacter("카드 한 판 — 버릴 카드", Hand.ToList(), true) ?? Hand[0];   // 강제 — 5장 버린다
                discarded.Add(drop);
                DiscardFromHand(drop, "카드 한 판");
            }
            var types = new HashSet<string>();
            foreach (Card x in discarded)
                foreach (string r in x.Def.Res) types.Add(r);
            int n = types.Count;
            Say($"카드 한 판: 버린 카드의 서로 다른 자원 {n}가지");
            for (int i = 0; i < n; i++)
            {
                var pool = W66ControlledUpgrades()
                    .Concat(Play.Where(x => x.Def.Kind == CardType.Support))
                    .Where(x => x.Def != null && !x.Def.Permanent).Distinct().ToList(); // 영속 제외
                if (pool.Count == 0) break;
                Card target = PickCharacter("버릴 업그레이드·서포트", pool, true) ?? pool[0];   // 강제
                DiscardFromPlay(target, "카드 한 판");
            }
            Ui.Refresh();
        }

        // ══════════════════════════════════════════════ 롱샷 · 부스트

        /// <summary>39071 롱샷 — 공개되면 조종 아래 플레이에 놓이고 쇄도.</summary>
        public void W66LongshotReveal(Card c)
        {
            if (c == null) return;
            PlayerState who = Active;
            c.Zone = Zone.Play;
            c.Owner = who;
            c.MaxHp = c.Def.Hp;
            c.Damage = 0;
            c.Exhausted = false;
            who.Play.Add(c);
            Say($"롱샷이 {who.Label}의 조종 아래 플레이에 들어옵니다. (동료 한도 제외)");
            OnAllyEnter(c);
            Surge("롱샷");
            Ui.Refresh();
        }

        // ══════════════════════════════════════════════ 하수인 활성화 훅

        /// <summary>하수인이 공격하기 전 난입 — 파이로 4.0.</summary>
        public void W66BeforeMinionAttack(Card minion)
        {
            if (!IsMojoMania || minion == null || minion.Def == null) return;
            if (minion.Def.Code == "39057" && Form == Form.Hero) W66PyroAttacks(minion);
        }

        /// <summary>하수인이 공격한 뒤 — 모조매니아 하수인의 강제 반응.</summary>
        /// <param name="activation">빌런 단계 활성화인가(신속·효과 공격은 활성화가 아니다).</param>
        /// <param name="attacked">이번 활성화가 공격이었는가(암약이면 false).</param>
        public void W66AfterMinionAttack(Card minion, bool dealt, bool activation = true, bool attacked = true)
        {
            if (!IsMojoMania || minion == null || minion.Def == null || GameEnded) return;
            bool damagedCharacter = dealt || LastAttackDamagedCharacters.Count > 0;
            switch (minion.Def.Code)
            {
                case "39007":   // 깜짝 도전자 — 공격해 피해를 준 뒤 챔피언에 평점 1
                    if (attacked && damagedCharacter && !IsTextBlanked(minion))
                        W66AddRatings(W66Champion, 1, "깜짝 도전자의 공격");
                    break;
                case "39029":   // 조연 배우 — 활성화한 뒤(공격·암약 모두)
                    if (activation && !IsTextBlanked(minion)) W66SupportingActorAfterActivation(minion);
                    break;
                case "39049":   // 광신도 — 활성화한 뒤(공격·암약 모두)
                    if (activation && !IsTextBlanked(minion)) W66CultistAfterActivation(minion);
                    break;
                case "39050":   // 크라켄 — 활성화한 뒤(공격·암약 모두)
                    if (activation && !IsTextBlanked(minion)) W66KrakenAfterActivation(minion);
                    break;
                case "39056":   // 매그니토 2.6 — 활성화한 뒤(공격·암약 모두)
                    if (activation && !IsTextBlanked(minion)) W66MagnetoAfterActivation(minion);
                    break;
                case "39051":   // 뱀파이어 — 공격해 캐릭터에게 피해를 준 뒤(방어 동료 포함)
                    if (attacked) W66VampireAfterAttack(minion, damagedCharacter);
                    break;
                case "39068":   // 카드 도박꾼
                    W66CardSharkAfterAttack(minion);
                    break;
            }
        }

        /// <summary>★부스트 — 모조매니아 카드.</summary>
        public bool W66BoostEffect(Card boost, bool attackDealtDamage)
        {
            if (boost == null || boost.Def == null) return false;
            switch (boost.Def.Code)
            {
                case "39005":
                case "39006":
                    Say($"{boost.Name} ★부스트: 이 카드를 공개합니다.");
                    RevealDealtEncounterCard(boost, boost.Name + " ★부스트", null);
                    return true;
                case "39011":
                    Say("무대 공포증 ★부스트: 당신은 혼란합니다.");
                    AddStatus(Identity, Status.Confused, "혼란");
                    return true;
                case "39028":
                    Say("독침 꼬리 ★부스트: 이 카드를 모조에게 장착합니다.");
                    if (Villain != null) W66AttachToVillain(boost);
                    return true;
                case "39029":
                    W66ThreatEachFriendly(1, "조연 배우 ★부스트");
                    return true;
                case "39032":
                    Say("커튼 콜 ★부스트: 이 카드를 공개합니다.");
                    // "이 카드"를 공개한다 — RevealEncounterCard 는 덱 맨 위 다른 카드를 뽑는다.
                    RevealDealtEncounterCard(boost, boost.Name + " ★부스트", null);
                    return true;
                case "39034":
                    W66ThreatEachFriendly(1, "톱 빌링 ★부스트");
                    return true;
                case "39045":
                    Say("심부름 퀘스트 ★부스트: 이 카드를 플레이에 놓습니다.");
                    boost.Zone = Zone.Play;
                    PutSideScheme(boost, "심부름 퀘스트 ★부스트", false);   // v3.15.8 — ★부스트: 플레에 놓기
                    return true;
                case "39046":
                    if (Hand.Count > 0)
                    {
                        Card lost = Hand.Count == 1 ? Hand[0]
                            : PickCharacter("마나 흡수 ★부스트 — 버릴 카드", Hand.ToList(), true) ?? Hand[0];
                        DiscardFromHand(lost, "마나 흡수 ★부스트");
                        Say($"마나 흡수 ★부스트: 손에서 {Josa.QEul(lost.Name)} 버립니다.");
                    }
                    return true;
                case "39054":
                {
                    var chars = new List<Card>();
                    if (Identity != null && !Identity.Exhausted) chars.Add(Identity);
                    chars.AddRange(Play.Where(x => x.Def.Kind == CardType.Ally && !x.Exhausted));
                    if (chars.Count > 0)
                    {
                        Card who = PickCharacter("아발란체 9.0 ★부스트 — 소진할 캐릭터", chars, true) ?? chars[0];
                        who.Exhausted = true;
                        Say($"아발란체 9.0 ★부스트: {Josa.QEul(who.Name)} 소진합니다.");
                    }
                    return true;
                }
                case "39055":
                    AddStatus(Identity, Status.Stunned, "기절");
                    Say("블롭 3.14 ★부스트: 당신은 기절합니다.");
                    return true;
                case "39057":
                    Say("파이로 4.0 ★부스트: 간접 피해 2.");
                    AssignDamage(2, "파이로 4.0 ★부스트");
                    return true;
                default:
                    return false;
            }
        }
    }
}
