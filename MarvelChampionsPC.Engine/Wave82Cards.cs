using System;
using System.Collections.Generic;
using System.Linq;

namespace MarvelChampionsPC.Engine
{
    /// <summary>
    /// v3.16.9 (Wave 8-2) — 에이지 오브 아포칼립스 카드별 효과.
    /// 공용 상태·수치 훅은 Wave82.cs, 등록은 Cards/Handlers/Wave82Handlers.cs.
    /// </summary>
    public sealed partial class Game
    {
        // ══════════════════════════════════════════════ 비숍 시그니처

        /// <summary>45007 충격 폭발 — 피해 6, 자원 카드로 비용을 냈으면 비숍 준비.</summary>
        public void W82ConcussiveBlast(PaymentResult pay)
        {
            Card target = PickEnemy("충격 폭발 — 피해 6점을 줄 적");
            if (target == null) return;
            Say($"충격 폭발: {target.Name}에게 피해 6점");
            Ui.Animate(AnimKind.HeroStrike, target.Uid, "6");
            Ui.Pause(240);
            StrikeAndRetaliate(Identity, target, 6, "충격 폭발", true);
            if (W82PaidWithResourceCard(pay) && W82IsBishop(Active) && !GameEnded && Form == Form.Hero)
            {
                Say("충격 폭발: 자원 카드로 비용을 지불해 비숍을 준비시킵니다.");
                TryReady(Identity, "충격 폭발", Active);
            }
            Ui.Refresh();
        }

        /// <summary>45008 지휘 권한 — 위협 3 제거, 자원 카드로 냈으면 1장.</summary>
        public void W82CommandAuthority(PaymentResult pay)
        {
            Card scheme = PickSchemeForThreatRemoval(3, true);
            if (scheme == null) return;
            Say($"지휘 권한: '{scheme.Name}'에서 위협 3 제거");
            RemoveThreat(scheme, 3, "지휘 권한", ThreatRemovalSource.HeroThwart);
            if (W82PaidWithResourceCard(pay) && !GameEnded)
            {
                Say("지휘 권한: 자원 카드로 비용을 지불해 카드 1장을 뽑습니다.");
                DrawToHand(1);
            }
            Ui.Refresh();
        }

        /// <summary>이 이벤트 비용을 자원 카드로 지불했는가.
        /// 구간43 P1 — "If you paid ... with a resource card"라 다른 플레이어의
        /// 도움 결제(HelpFrom)로 낸 자원 카드는 내가 낸 것으로 세지 않는다.</summary>
        public static bool W82PaidWithResourceCard(PaymentResult pay)
        {
            if (pay == null || pay.Used == null) return false;
            return pay.Used.Any(o => o != null && o.Card != null && o.HelpFrom == null &&
                                     o.Source != "help" && W82IsResourceCard(o.Card));
        }

        // ══════════════════════════════════════════════ 비숍 동료(행동) · 매직 서포트

        /// <summary>45002 맬컴 · 45003 랜들 — 자원 카드를 버려 준비(아이콘에 따라 치료).</summary>
        public void W82TemporalAllyAction(Card ally)
        {
            if (ally == null || ally.Def == null || GameEnded) return;
            if (IsTextBlanked(ally)) { Say(TextBlankBlock(ally)); Ui.Sound(SoundKind.Deny); return; }
            bool isMalcolm = ally.Def.Code == "45002";
            string icon = isMalcolm ? "physical" : "energy";
            var rule = Cards.LimitRegistry.ForAbility(ally.Def.Code, "action");
            if (!LimitUsage.CanUse(rule, ally, Active))
            {
                Say($"{ally.Name}: 이번 단계에 이미 사용했습니다.");
                Ui.Sound(SoundKind.Deny);
                return;
            }
            if (Hand.All(c => !W82IsResourceCard(c)))
            {
                Say($"{ally.Name}: 손에 자원 카드가 없습니다.");
                Ui.Sound(SoundKind.Deny);
                return;
            }
            if (!ally.Exhausted)
            {
                var ask = new ChoicePrompt
                {
                    Title = ally.Name,
                    Message = "아직 준비 상태입니다. 그래도 자원 카드를 버려 사용할까요?",
                    PreviewCode = ally.Def.Code,
                    CancelLabel = "넘어간다"
                };
                ask.Add("사용한다");
                if (Choose(ask) != 0) return;
            }
            Card res = W82PickResourceCardInHand(ally.Name + " — 버릴 자원 카드");
            if (res == null) return;
            if (!LimitUsage.TryConsume(rule, ally, Active)) return;
            bool heal = W82HasPrintedIcon(res.Def, icon);
            DiscardFromHand(res, ally.Name);
            bool readied = TryReady(ally, ally.Name, Active);
            Say(readied
                ? $"{ally.Name}: {Josa.QEul(res.Name)} 버려 준비시킵니다."
                : $"{ally.Name}: {Josa.QEul(res.Name)} 버렸지만 준비 금지로 준비되지 않습니다.");
            if (heal)
            {
                Heal(ally, 1);
                Say($"{ally.Name}: 인쇄 [{icon}] 아이콘이 있어 피해 1점을 치료합니다.");
            }
            Ui.Refresh();
        }

        // ══════════════════════════════════════════════ 매직 시그니처 이벤트

        /// <summary>45036 점술 — 덱 맨 위 3장을 보고 1장 뽑기·1장 버리기·1장 맨 위.</summary>
        public void W82Scrying()
        {
            var seen = new List<Card>();
            for (int i = 0; i < 3; i++)
            {
                if (Deck.Count == 0 && !RefillPlayerDeckIfEmpty()) break;
                if (Deck.Count == 0) break;
                Card c = Deck[0];
                Deck.RemoveAt(0);
                seen.Add(c);
            }
            if (seen.Count == 0) { Say("점술: 덱에 카드가 없습니다."); return; }
            Say($"점술: 덱 맨 위 {seen.Count}장 — {string.Join(", ", seen.Select(c => c.Name))}");
            // 1장은 손으로
            Card toHand = seen.Count == 1 ? seen[0] : PickCharacter("점술 — 손에 넣을 카드", seen, true);
            if (toHand == null) toHand = seen[0];
            seen.Remove(toHand);
            ResetCard(toHand);
            toHand.Zone = Zone.Hand;
            Hand.Add(toHand);
            Say($"점술: {Josa.QEul(toHand.Name)} 손에 넣습니다.");
            // 1장은 버린다
            if (seen.Count > 0)
            {
                Card toDiscard = seen.Count == 1 ? seen[0] : PickCharacter("점술 — 버릴 카드", seen, true);
                if (toDiscard == null) toDiscard = seen[0];
                seen.Remove(toDiscard);
                ResetCard(toDiscard);
                toDiscard.Zone = Zone.Discard;
                Discard.Add(toDiscard);
                Say($"점술: {Josa.QEul(toDiscard.Name)} 버립니다.");
            }
            // 남은 1장은 덱 맨 위로(고른 순서의 역순으로 넣어 맨 위가 먼저 남은 카드가 되게 한다)
            for (int i = seen.Count - 1; i >= 0; i--)
            {
                Card c = seen[i];
                ResetCard(c);
                c.Zone = Zone.Deck;
                Deck.Insert(0, c);
                Say($"점술: {Josa.QEul(c.Name)} 덱 맨 위에 놓습니다.");
            }
            Ui.Refresh();
        }

        /// <summary>45037 스테핑 디스크 — 히어로 준비 + 매직 카드 1장을 덱 맨 위로.</summary>
        public void W82SteppingDisc()
        {
            if (Form != Form.Hero) { Say("스테핑 디스크는 히어로 형태에서만 쓸 수 있습니다."); return; }
            Say("스테핑 디스크: 히어로를 준비시킵니다.");
            TryReady(Identity, "스테핑 디스크", Active);
            var cands = Discard.Where(c => c.Def != null && c.Def.Set == "magik" &&
                c.Def.Faction == Faction.Hero && c.Def.Code != "45037").ToList();
            if (cands.Count == 0) { Say("스테핑 디스크: 버린 더미에 다른 매직 카드가 없습니다."); Ui.Refresh(); return; }
            Card pick = cands.Count == 1 ? cands[0] : PickCharacter("스테핑 디스크 — 덱 맨 위에 놓을 매직 카드", cands, true);
            if (pick == null) pick = cands[0];
            Discard.Remove(pick);
            ResetCard(pick);
            pick.Zone = Zone.Deck;
            Deck.Insert(0, pick);
            Say($"스테핑 디스크: {Josa.QEul(pick.Name)} 덱 맨 위에 놓습니다.");
            Ui.Refresh();
        }

        /// <summary>45038 퇴마 — 위협 4, 맨 위 카드가 [mental]/[wild]면 빌런 혼란.</summary>
        public void W82Exorcism()
        {
            Card scheme = PickSchemeForThreatRemoval(4, true);
            if (scheme == null) return;
            Say($"퇴마: '{scheme.Name}'에서 위협 4 제거");
            RemoveThreat(scheme, 4, "퇴마", ThreatRemovalSource.HeroThwart);
            if (GameEnded) return;
            if (W82TopHasIcon("mental", "wild"))
            {
                if (Villain != null)
                {
                    Say("퇴마: 덱 맨 위 카드에 [mental]/[wild] 아이콘 → 빌런을 혼란 상태로 만듭니다.");
                    AddStatus(Villain, Status.Confused, "혼란");
                }
            }
            else Say("퇴마: 덱 맨 위 카드에 [mental]/[wild] 아이콘이 없어 혼란은 없습니다.");
            Ui.Refresh();
        }

        /// <summary>45039 영혼 강타 — 피해 4, 맨 위 카드가 [physical]/[wild]면 기절.</summary>
        public void W82SoulStrike()
        {
            Card target = PickEnemy("영혼 강타 — 피해 4점을 줄 적");
            if (target == null) return;
            bool stun = W82TopHasIcon("physical", "wild");
            Say($"영혼 강타: {target.Name}에게 피해 4점" + (stun ? " (기절 예정)" : ""));
            Ui.Animate(AnimKind.HeroStrike, target.Uid, "4");
            Ui.Pause(240);
            StrikeAndRetaliate(Identity, target, 4, "영혼 강타", false);
            if (!GameEnded && stun && target != null && EnemyAsSameCharacter(target) != null)
            {
                Say("영혼 강타: 덱 맨 위 카드에 [physical]/[wild] 아이콘 → 대상이 기절합니다.");
                AddStatus(target, Status.Stunned, "기절");
            }
            Ui.Refresh();
        }

        /// <summary>45030b 히어로 전환 반응은 Wave82.cs 의 W82AfterFormChange 가 맡는다.</summary>

        // ══════════════════════════════════════════════ 지휘 성향

        /// <summary>45016 나란히 — 사이드킥 준비 → 히어로 준비 + 하나 선택.</summary>
        public void W82SideBySide()
        {
            Card side = W82SidekickOf(Active);
            if (side == null)
            {
                Say("나란히: 조종 중인 사이드킥이 없습니다.");
                Ui.Sound(SoundKind.Deny);
                return;
            }
            if (Form != Form.Hero) { Say("나란히는 히어로 형태에서만 쓸 수 있습니다."); Ui.Sound(SoundKind.Deny); return; }
            if (!side.Exhausted)
            {
                Say("나란히: 사이드킥이 소진 상태여야 비용으로 준비시킬 수 있습니다.");
                Ui.Sound(SoundKind.Deny);
                return;
            }
            if (!TryReady(side, "나란히", Active))
            {
                Say("나란히: 사이드킥을 준비시킬 수 없어 나머지 효과를 해결하지 않습니다.");
                Ui.Refresh();
                return;
            }
            Say($"나란히: 사이드킥 {Josa.QEul(side.Name)} 준비시킵니다.");
            TryReady(Identity, "나란히", Active);
            var prompt = new ChoicePrompt
            {
                Title = "나란히",
                Message = "하나를 선택하세요.",
                PreviewCode = "45016",
                Cancelable = false
            };
            prompt.Add("두 캐릭터의 피해 1점씩 치료");
            prompt.Add("두 캐릭터 저지 +1·공격 +1 (이번 단계)");
            int pick = Choose(prompt);
            if (pick < 0 || pick > 1) pick = 0;
            if (pick == 0)
            {
                Heal(Identity, 1);
                if (Play.Contains(side)) Heal(side, 1);
                Say("나란히: 두 캐릭터의 피해 1점씩 치료합니다.");
            }
            else if (pick == 1)
            {
                W5FAddPhaseTemp(Identity, 1, 1);   // 구간5B — 단계 끝까지
                W5FAddPhaseTemp(side, 1, 1);
                Say("나란히: 두 캐릭터가 이번 단계가 끝날 때까지 저지 +1·공격 +1을 얻습니다.");
            }
            Ui.Refresh();
        }

        /// <summary>45017 출동 준비 — 덱·버린 더미에서 동료 1장과 그 동료에게 붙일 업그레이드 1장.</summary>
        public void W82SuitUp()
        {
            if (Form != Form.AlterEgo) { Say("출동 준비는 일상 형태에서만 쓸 수 있습니다."); Ui.Sound(SoundKind.Deny); return; }
            var allyCands = Deck.Concat(Discard).Where(c => c.Def != null && c.Def.Kind == CardType.Ally).ToList();
            if (allyCands.Count == 0) { Say("출동 준비: 덱과 버린 더미에 동료가 없습니다."); Ui.Sound(SoundKind.Deny); return; }
            Card ally = allyCands.Count == 1 ? allyCands[0] : PickCharacter("출동 준비 — 손에 넣을 동료", allyCands);
            if (ally == null) return;
            var upCands = Deck.Concat(Discard)
                .Where(c => c.Def != null && c.Def.Kind == CardType.Upgrade &&
                            W82UpgradeCanAttachToAlly(ally, c))
                .ToList();
            Card up = null;
            if (upCands.Count > 0)
                up = upCands.Count == 1 ? upCands[0] : PickCharacter("출동 준비 — 손에 넣을 업그레이드", upCands);
            foreach (Card c in new[] { ally, up })
            {
                if (c == null) continue;
                Deck.Remove(c);
                Discard.Remove(c);
                ResetCard(c);
                c.Zone = Zone.Hand;
                Hand.Add(c);
                Say($"출동 준비: {Josa.QEul(c.Name)} 찾아 손에 넣습니다.");
            }
            Shuffle(Deck);
            Ui.Refresh();
        }

        bool W82UpgradeCanAttachToAlly(Card ally, Card upgrade)
        {
            if (ally == null || ally.Def == null || upgrade == null || upgrade.Def == null) return false;
            string code = upgrade.Def.Code;
            if (code == "45014") return HasTrait(ally, "X-Force") || HasTrait(ally, "X-Men");
            if (code == "45015")
            {
                if (!DeckRules.IsIdentitySpecific(ally.Def)) return false;
                return !AllPlay.Any(c => c != null && c.Def != null &&
                    (c.Def.Code == "45015" || c.Attachments.Any(a => a.Def != null && a.Def.Code == "45015")));
            }

            // 구간43 P4 — 장착 문구의 [[특성]] 제한은 목록을 고정하지 않고 전부
            // 인쇄 특성으로 대조한다(예: [[Aerial]] 동료 전용 윙맨 53024는 HostPick
            // 표에도 있어 표 경로에서도 이 검사를 거쳐야 한다).
            // "[[X]] or [[Y]]" 대안은 45014뿐이라 위에서 따로 처리했다.
            string text = (upgrade.Def.TextEn ?? "").ToLowerInvariant();
            int attach = text.IndexOf("attach to", StringComparison.Ordinal);
            string head = attach >= 0
                ? text.Substring(attach, Math.Min(120, text.Length - attach)) : "";
            bool traitOk = true;
            foreach (System.Text.RegularExpressions.Match m in
                     System.Text.RegularExpressions.Regex.Matches(head, @"\[\[([^\]]+)\]\]"))
            {
                string trait = m.Groups[1].Value.Trim();
                if (trait.Length > 0 && !HasTrait(ally, trait)) traitOk = false;
            }

            var rule = Cards.CardLookup.HostPick(code);
            if (rule != null)
            {
                switch (rule.Kind)
                {
                    case Cards.CardLookup.HostPickKind.Ally:
                    case Cards.CardLookup.HostPickKind.SuitAlly:
                    case Cards.CardLookup.HostPickKind.Character:
                        return traitOk;
                    case Cards.CardLookup.HostPickKind.AvengerAlly:
                        return HasTrait(ally, "Avenger");
                    case Cards.CardLookup.HostPickKind.GuardianAlly:
                        return HasTrait(ally, "Guardian");
                    case Cards.CardLookup.HostPickKind.XMenTrainingAlly:
                        return HasTrait(ally, "X-Men");
                    case Cards.CardLookup.HostPickKind.XForceAlly:
                        return HasTrait(ally, "X-Force") || HasTrait(ally, "X-Men");
                    case Cards.CardLookup.HostPickKind.IdentityAlly:
                        return DeckRules.IsIdentitySpecific(ally.Def);
                    default:
                        return false;
                }
            }

            if (attach < 0) return false;
            if (head.Contains("enemy") || head.Contains("minion") || head.Contains("scheme") ||
                head.Contains("your hero") || head.Contains("your identity")) return false;
            if (!head.Contains("ally") && !head.Contains("character")) return false;
            return traitOk;
        }

        /// <summary>45018 선두 지휘(재판 01070) — 플레이어 1명의 캐릭터 저지·공격 +1.</summary>
        public void W82LeadFromTheFront()
        {
            PlayerState chosen = Active;
            if (PlayerCount > 1)
            {
                var prompt = new ChoicePrompt
                {
                    Title = "선두 지휘",
                    Message = "저지 +1·공격 +1을 줄 플레이어를 정하세요.",
                    PreviewCode = "45018",
                    CancelLabel = null   // 구간2 재검수 — 이미 낸 이벤트의 대상 선택이라 취소 불가(01070·04018과 통일)
                };
                foreach (PlayerState p in PlayersInPlayerOrder().Where(x => x != null && !x.Defeated))
                    prompt.Add(p.Label + " (" + p.IdentityName + ")", p, "플레이어 선택");
                int i = Choose(prompt);
                if (i >= 0 && i < prompt.Options.Count)
                    chosen = prompt.Options[i].Tag as PlayerState ?? Active;
            }
            if (chosen == null) chosen = Active;
            chosen.LeadFromTheFront += 1;
            Say($"선두 지휘: {chosen.Label}의 각 캐릭터가 이번 단계가 끝날 때까지 저지 +1·공격 +1을 얻습니다.");
            Ui.Refresh();
        }

        // ══════════════════════════════════════════════ 공격 성향 · 기본

        /// <summary>45045 전신 돌격 — 피해 8, 남은 체력이 시작 체력의 절반 미만이면 압살.</summary>
        public void W82FullBodyCharge()
        {
            Card target = PickEnemy("전신 돌격 — 피해 8점을 줄 적");
            if (target == null) return;
            int start = HeroDef != null ? HeroDef.Hp : (Identity != null ? Identity.MaxHp : 0);
            bool overkill = Identity != null && (Identity.MaxHp - Identity.Damage) < (start / 2.0);
            Say($"전신 돌격: {target.Name}에게 피해 8점" + (overkill ? " (압살)" : ""));
            Ui.Animate(AnimKind.HeroStrike, target.Uid, "8");
            Ui.Pause(240);
            StrikeAndRetaliate(Identity, target, 8, "전신 돌격", true, overkill);
            Ui.Refresh();
        }

        /// <summary>45046 강타(재판 18012) — 피해 3, 이번 라운드 첫 카드면 손으로.</summary>
        public void W82Clobber(Card card)
        {
            Card target = PickEnemy("강타 — 피해 3점을 줄 적");
            if (target != null)
            {
                Ui.Animate(AnimKind.HeroStrike, target.Uid, "3");
                Ui.Pause(220);
                StrikeAndRetaliate(Identity, target, 3, "강타", false);
            }
            if (card != null && CardsPlayedThisRound == 1 && Discard.Contains(card))
            {
                Discard.Remove(card);
                ResetCard(card);
                card.Zone = Zone.Hand;
                Hand.Add(card);
                Say("강타: 이번 라운드 첫 카드 → 손으로 되돌립니다.");
            }
            Ui.Refresh();
        }

        /// <summary>45048 트리아지 — 등장 뒤 [[엑스맨]] 캐릭터 1명 피해 2 치료.</summary>
        public void W82TriageEnter(Card ally)
        {
            if (ally == null || GameEnded) return;
            var cands = new List<Card>();
            foreach (PlayerState p in PlayersInPlayerOrder())
                if (p != null && !p.Defeated && p.Identity != null && HasTrait(p.Identity, "X-Men")) cands.Add(p.Identity);
            cands.AddRange(AllPlay.Where(c => c.Def != null && c.Def.Kind == CardType.Ally && HasTrait(c, "X-Men")));
            if (cands.Count == 0) { Say("트리아지: [[엑스맨]] 캐릭터가 없습니다."); return; }
            var prompt = new ChoicePrompt
            {
                Title = "트리아지",
                Message = "[[엑스맨]] 캐릭터 하나의 피해 2점을 치료할까요?",
                PreviewCode = "45048",
                CancelLabel = "넘어간다"
            };
            prompt.Add("치료한다");
            if (Choose(prompt) != 0) return;
            Card pick = cands.Count == 1 ? cands[0] : PickCharacter("트리아지 — 피해 2점을 치료할 [[엑스맨]]", cands);
            if (pick == null) return;
            Heal(pick, 2);
            Say($"트리아지: '{pick.Name}'의 피해 2점을 치료합니다.");
            Ui.Refresh();
        }

        /// <summary>45021 매로우 — 등장 뒤 적 하나에게 피해 2.</summary>
        public void W82MarrowEnter(Card ally)
        {
            if (ally == null || GameEnded || IsTextBlanked(ally)) return;
            var prompt = new ChoicePrompt
            {
                Title = "매로우",
                Message = "적 하나에게 피해 2점을 줄까요?",
                PreviewCode = "45021",
                CancelLabel = "넘어간다"
            };
            prompt.Add("피해 2점");
            if (Choose(prompt) != 0) return;
            Card target = PickEnemy("매로우 — 피해 2점을 줄 적", true, true, true);
            if (target == null) return;
            Say($"매로우: {target.Name}에게 피해 2점");
            DealDamage(target, 2, false, "매로우", true);
            Ui.Refresh();
        }

        /// <summary>45051 기본 주문 — 하나 선택: 치료 3 / 위협 3 / 피해 3.</summary>
        public void W82BasicSpell()
        {
            if (Form != Form.Hero) { Say("기본 주문은 히어로 형태에서만 쓸 수 있습니다."); Ui.Sound(SoundKind.Deny); return; }
            var prompt = new ChoicePrompt
            {
                Title = "기본 주문",
                Message = "하나를 선택하세요.",
                PreviewCode = "45051",
                Cancelable = false
            };
            prompt.Add("아이덴티티 하나의 피해 3점 치료");
            prompt.Add("음모 하나에서 위협 3 제거");
            prompt.Add("적 하나에게 피해 3점");
            int pick = Choose(prompt);
            if (pick < 0 || pick > 2) pick = 0;
            if (pick == 0)
            {
                var cands = new List<Card>();
                foreach (PlayerState p in PlayersInPlayerOrder())
                    if (p != null && !p.Defeated && p.Identity != null) cands.Add(p.Identity);
                if (cands.Count == 0) { Say("기본 주문: 치료할 아이덴티티가 없습니다."); return; }
                Card target = cands.Count == 1 ? cands[0] : PickCharacter("기본 주문 — 치료할 아이덴티티", cands, true);
                if (target == null) target = cands[0];
                Heal(target, 3);
                Say($"기본 주문: '{target.Name}'의 피해 3점을 치료합니다.");
            }
            else if (pick == 1)
            {
                // 저지 능력이 아닌 직접 위협 제거라 순찰에 막히지 않는다.
                Card scheme = PickSchemeForThreatRemoval(3, false);
                if (scheme == null) return;
                Say($"기본 주문: '{scheme.Name}'에서 위협 3 제거");
                RemoveThreat(scheme, 3, "기본 주문", ThreatRemovalSource.Direct);
            }
            else if (pick == 2)
            {
                // 공격이 아닌 피해 효과라 경호·보복이 적용되지 않는다.
                Card target = PickEnemy("기본 주문 — 피해 3점을 줄 적", true, true, true);
                if (target == null) target = Enemies.FirstOrDefault();
                if (target == null) return;
                Say($"기본 주문: {target.Name}에게 피해 3점");
                DealDamage(target, 3, false, "기본 주문", true);
            }
            Ui.Refresh();
        }

        // ══════════════════════════════════════════════ 의무 — 미래에 대한 두려움 · 다크차일드

        public bool W82ResolveObligation(Card c)
        {
            if (c == null || c.Def == null) return false;
            if (c.Def.Code != "45025" && c.Def.Code != "45053") return false;
            PlayerState owner = c.Def.Code == "45025" ? W82BishopPlayer() : W82MagikPlayer();
            if (owner == null)
            {
                Say($"{c.Name}: 대상 플레이어가 없어 효과를 해결하지 않고 버립니다.");
                ToEncounterDiscard(c);
                Ui.Refresh();
                return true;
            }
            c.Owner = owner;
            c.Zone = Zone.Play;
            if (!owner.Play.Contains(c)) owner.Play.Add(c);
            Say((c.Def.Code == "45025" ? "미래에 대한 두려움" : "다크차일드") +
                $": {owner.Label}({owner.IdentityName}) 플레이어에게 줍니다.");
            Ui.Refresh();
            // 이 카드는 공개될 때 선택을 즉시 묻는다(강제 반응이 아니라 선택지 해결).
            using (As(owner))
            {
                if (Form == Form.Hero)
                {
                    var flip = new ChoicePrompt
                    {
                        Title = c.Name,
                        Message = "히어로 형태입니다. 일상 형태로 전환할까요?",
                        PreviewCode = c.Def.Code,
                        CancelLabel = "전환하지 않음"
                    };
                    flip.Add("일상 형태로 전환");
                    if (Choose(flip) == 0 && ChangeFormByEffect()) Say($"{c.Name}: 일상 형태로 전환합니다.");
                }
                bool canExhaustAlterEgo = Form == Form.AlterEgo && owner.Identity != null && !owner.Identity.Exhausted;
                string secondLabel = c.Def.Code == "45025"
                    ? "이 카드와 손의 자원 카드를 모두 버림 (자원 카드가 없으면 쇄도)"
                    : "조종하는 각 캐릭터에게 피해 1점, 이 카드를 버림";
                var prompt = new ChoicePrompt
                {
                    Title = c.Name,
                    Message = "하나를 선택하세요.",
                    PreviewCode = c.Def.Code,
                    Cancelable = false
                };
                prompt.Add(Josa.Eul(owner.IdentityName) + " 소진해 이 카드를 게임에서 제거" +
                    (canExhaustAlterEgo ? "" : " (일상 형태·준비 상태 필요)"), null, null, canExhaustAlterEgo);
                prompt.Add(secondLabel);
                int pick = Choose(prompt);
                if (pick == 0 && canExhaustAlterEgo)
                {
                    owner.Identity.Exhausted = true;
                    owner.Play.Remove(c);
                    c.Zone = Zone.Removed;
                    Say($"{c.Name}: {Josa.Eul(owner.IdentityName)} 소진해 게임에서 제거합니다.");
                    Ui.Refresh();
                    return true;
                }
                W82ObligationSecondOption(c, owner);
            }
            Ui.Refresh();
            return true;
        }

        /// <summary>의무의 두 번째 선택지.</summary>
        public void W82ObligationSecondOption(Card c, PlayerState owner)
        {
            if (c == null || owner == null) return;
            using (As(owner))
            {
                if (c.Def.Code == "45025")
                {
                    int discarded = 0;
                    foreach (Card r in owner.Hand.Where(W82IsResourceCard).ToList())
                    {
                        DiscardFromHand(r, "미래에 대한 두려움");
                        discarded++;
                    }
                    owner.Play.Remove(c);
                    ToEncounterDiscard(c);
                    Say($"미래에 대한 두려움: 자원 카드 {discarded}장과 이 카드를 버립니다.");
                    if (discarded == 0) Surge("미래에 대한 두려움");
                }
                else
                {
                    foreach (Card ch in new List<Card>(AllFriendlyCharactersOf(owner)))
                    {
                        if (GameEnded) break;
                        DealDamage(ch, 1, false, "다크차일드");
                    }
                    owner.Play.Remove(c);
                    ToEncounterDiscard(c);
                    Say("다크차일드: 조종하는 각 캐릭터에게 피해 1점을 주고 이 의무를 버립니다.");
                }
                Ui.Refresh();
            }
        }

        IEnumerable<Card> AllFriendlyCharactersOf(PlayerState p)
        {
            if (p == null) yield break;
            if (p.Identity != null) yield return p.Identity;
            foreach (Card c in p.Play)
                if (c.Def != null && c.Def.Kind == CardType.Ally) yield return c;
        }

        // ══════════════════════════════════════════════ 네메시스 — 비숍(시간 통로)

        /// <summary>'시간 통로'(45027)를 찾아 공개한다(없으면 조우 덱/버린 더미에서).</summary>
        public Card W82FindPortalThroughTime()
        {
            Card inPlay = SideSchemes.FirstOrDefault(c => c.Def != null && c.Def.Code == "45027");
            if (inPlay != null) return inPlay;
            Card c = SetAside.FirstOrDefault(x => x.Def != null && x.Def.Code == "45027");
            if (c != null) { SetAside.Remove(c); return c; }
            c = EncounterDeck.FirstOrDefault(x => x.Def != null && x.Def.Code == "45027");
            if (c != null)
            {
                EncounterDeck.Remove(c);
                Shuffle(EncounterDeck);
                return c;
            }
            c = EncounterDiscard.FirstOrDefault(x => x.Def != null && x.Def.Code == "45027");
            if (c != null) EncounterDiscard.Remove(c);
            return c;
        }

        /// <summary>45028 밴텀 공개 — 시간 통로가 있으면 위협 2, 없으면 찾아 공개.</summary>
        public void W82BantamRevealed()
        {
            Card portal = W82FindPortalThroughTime();
            if (portal != null && SideSchemes.Contains(portal))
            {
                PlaceThreat(portal, 2, "밴텀");
                Say("밴텀: '시간 통로'에 위협 2를 놓습니다.");
            }
            else if (portal != null)
            {
                Say("밴텀: '시간 통로'를 찾아 공개합니다.");
                RevealDealtEncounterCard(portal, "밴텀", Active);
            }
            else Say("밴텀: '시간 통로'를 찾지 못했습니다.");
            Ui.Refresh();
        }

        /// <summary>45026 트레버 피츠로이 — 공격해 동료를 격파한 뒤 시간 통로 위협 2/찾아 공개.</summary>
        public void W82FitzroyAfterAllyDefeat()
        {
            if (GameEnded) return;
            W82BantamRevealed();
            Say("트레버 피츠로이: 동료를 격파한 뒤의 강제 반응.");
        }

        /// <summary>지금 StrikeTarget으로 실제 공격 피해를 주는 중인 공격자.</summary>
        public Card W82CurrentAttacker;

        /// <summary>
        /// 동료가 격파된 순간의 네메시스 강제 반응. 과거 공격자 기록이 아니라
        /// 현재 공격 피해 해결 중인 공격자만 본다.
        /// </summary>
        public void W82AfterAllyDefeated(Card ally)
        {
            if (ally == null || GameEnded) return;
            Card attacker = W82CurrentAttacker;
            if (attacker == null || attacker.Def == null || IsTextBlanked(attacker)) return;
            if (attacker.Def.Code == "45026" && Minions.Contains(attacker)) W82FitzroyAfterAllyDefeat();
            else if (attacker.Def.Code == "45057" && Minions.Contains(attacker)) W82LimboMinionThreat(1, "위치파이어");
        }

        /// <summary>45029 시간 속임수 — 인쇄 자원 아이콘이 가장 많은 손패 1장을 버리고 각 음모에 위협.</summary>
        public void W82TemporalTrickery()
        {
            if (Hand.Count == 0) { Say("시간 속임수: 손에 카드가 없습니다."); return; }
            int best = Hand.Max(W82PrintedIconCount);
            var cands = Hand.Where(c => W82PrintedIconCount(c) == best).ToList();
            Card pick = cands.Count == 1 ? cands[0] : PickCharacter("시간 속임수 — 버릴 카드", cands, true);
            if (pick == null) pick = cands[0];
            int icons = W82PrintedIconCount(pick);
            DiscardFromHand(pick, "시간 속임수");
            Say($"시간 속임수: {Josa.QEul(pick.Name)} 버립니다. (자원 아이콘 {icons}개)");
            if (icons <= 0) return;
            if (MainScheme != null) PlaceThreat(MainScheme, icons, "시간 속임수");
            foreach (Card s in VisibleSideSchemes()) // 구간11 재검수 B: 각 음모(3B 중복·타시간대 제외)
                if (icons > 0 && s != null) PlaceThreat(s, icons, "시간 속임수");
            Ui.Refresh();
        }

        // ══════════════════════════════════════════════ 네메시스 — 매직(림보의 지배자)

        public Card W82FindLimbo()
        {
            Card inPlay = AllPlay.FirstOrDefault(c => c.Def != null && c.Def.Code == "45032");
            if (inPlay != null) return inPlay;
            Card attached = SideSchemes.SelectMany(s => s.Attachments)
                .FirstOrDefault(c => c.Def != null && c.Def.Code == "45032");
            if (attached != null) return attached;
            Card setAside = SetAside.FirstOrDefault(c => c.Def != null && c.Def.Code == "45032");
            if (setAside != null) return setAside;
            foreach (PlayerState p in Players)
            {
                Card c = p.Hand.FirstOrDefault(x => x.Def != null && x.Def.Code == "45032")
                       ?? p.Deck.FirstOrDefault(x => x.Def != null && x.Def.Code == "45032")
                       ?? p.Discard.FirstOrDefault(x => x.Def != null && x.Def.Code == "45032");
                if (c != null) return c;
            }
            return null;
        }

        /// <summary>45055 림보의 지배자 공개 — 림보를 찾아 뒷면으로 장착.</summary>
        public void W82RulerOfLimboRevealed()
        {
            Card limbo = W82FindLimbo();
            Card scheme = SideSchemes.FirstOrDefault(c => c.Def != null && c.Def.Code == "45055");
            if (limbo != null && scheme != null && !scheme.Attachments.Contains(limbo))
            {
                PlayerState owner = limbo.Owner ?? ControllerOf(limbo) ?? W82MagikPlayer() ?? Active;
                foreach (PlayerState p in Players)
                {
                    p.Hand.Remove(limbo);
                    p.Deck.Remove(limbo);
                    p.Discard.Remove(limbo);
                    p.Play.Remove(limbo);
                }
                SetAside.Remove(limbo);
                if (limbo.Host != null) limbo.Host.Attachments.Remove(limbo);
                ResetCard(limbo);
                limbo.Owner = owner;
                limbo.Zone = Zone.Play;
                limbo.FaceDown = true;
                limbo.Host = scheme;
                scheme.Attachments.Add(limbo);
                Say("림보의 지배자: '림보'를 찾아 이 음모에 뒷면으로 장착합니다.");
            }
            else Say("림보의 지배자: '림보'를 찾지 못했습니다.");
            Ui.Refresh();
        }

        /// <summary>45055 격파 — 장착된 림보를 소유자의 조종으로 플레이에 놓는다.</summary>
        public void W82RulerOfLimboDefeated(Card scheme)
        {
            if (scheme == null) return;
            foreach (Card a in scheme.Attachments.ToList())
            {
                if (a.Def == null) continue;
                if (a.Def.Code != "45032")
                {
                    // 벨라스코가 뒷면으로 붙인 플레이어 카드는 음모 격파 시
                    // 손으로 돌아가지 않고 소유자 버린 더미로 간다.
                    if (a.FaceDown && a.Def.Faction != Faction.Encounter)
                    {
                        scheme.Attachments.Remove(a);
                        PlayerState cardOwner = a.Owner ?? Active;
                        ResetCard(a);
                        a.FaceDown = false;
                        a.Host = null;
                        a.Zone = Zone.Discard;
                        cardOwner.Discard.Add(a);
                    }
                    continue;
                }
                scheme.Attachments.Remove(a);
                PlayerState owner = a.Owner ?? W82MagikPlayer() ?? Active;
                ResetCard(a);
                a.FaceDown = false;
                a.Host = null;
                a.Exhausted = false;
                a.Zone = Zone.Play;
                a.Owner = owner;
                if (!owner.Play.Contains(a)) owner.Play.Add(a);
                Say("림보의 지배자: 격파되어 '림보'를 소유자의 조종으로 플레이에 놓습니다.");
            }
            Ui.Refresh();
        }

        /// <summary>45054 벨라스코 — 활성화한 뒤 덱 위 3장을 버려 림보의 지배자에 뒷면 장착.</summary>
        public void W82BelascoAfterActivation(Card belasco = null, PlayerState target = null)
        {
            if (GameEnded) return;
            if (belasco != null && (belasco.Def == null || belasco.Def.Code != "45054" || IsTextBlanked(belasco))) return;
            PlayerState p = target ?? Active;
            if (p == null || p.Defeated) return;
            using (As(p))
            {
                var scheme = SideSchemes.FirstOrDefault(c => c.Def != null && c.Def.Code == "45055");
                int n = 0;
                // 구간43 덱 버리기 멈춤 — 버리는 도중 덱이 비면 재셔플 뒤 더 버리지 않는다.
                if (Deck.Count == 0) RefillPlayerDeckIfEmpty();
                for (int i = 0; i < 3 && Deck.Count > 0; i++)
                {
                    Card c = Deck[0];
                    Deck.RemoveAt(0);
                    n++;
                    if (scheme != null)
                    {
                        ResetCard(c);
                        c.Owner = p;
                        c.Zone = Zone.Play;
                        c.FaceDown = true;
                        c.Host = scheme;
                        scheme.Attachments.Add(c);
                    }
                    else
                    {
                        ResetCard(c);
                        c.Zone = Zone.Discard;
                        Discard.Add(c);
                    }
                }
                if (n > 0 && Deck.Count == 0) RefillPlayerDeckIfEmpty();
                Say(scheme != null
                    ? $"벨라스코: 덱 맨 위 {n}장을 '림보의 지배자'에 뒷면으로 장착합니다."
                    : $"벨라스코: 덱 맨 위 {n}장을 버립니다.");
                Ui.Refresh();
            }
        }

        /// <summary>45056 심 공개 · 45057 위치파이어 반응 — 림보의 지배자/메인 음모에 위협.</summary>
        public void W82LimboMinionThreat(int amount, string source)
        {
            if (GameEnded || amount <= 0) return;
            var scheme = SideSchemes.FirstOrDefault(c => c.Def != null && c.Def.Code == "45055");
            if (scheme != null)
            {
                PlaceThreat(scheme, amount, source);
                Say($"{source}: '림보의 지배자'에 위협 {amount}를 놓습니다.");
            }
            else if (MainScheme != null)
            {
                PlaceThreat(MainScheme, amount, source);
                Say($"{source}: 메인 음모에 위협 {amount}를 놓습니다.");
            }
            Ui.Refresh();
        }

        /// <summary>45058 림보 쟁탈전 — 플레이 영역의 [[림보]] 하수인 각각이 교전 상대를 공격.</summary>
        public void W82BattleForLimbo()
        {
            var limboMinions = Minions.Where(m => m.Def != null && HasTrait(m, "Limbo")).ToList();
            int activated = 0;
            foreach (Card m in limboMinions)
            {
                if (GameEnded) return;
                if (!Minions.Contains(m)) continue;
                PlayerState target = m.EngagedWith ?? Active;
                using (As(target))
                {
                    Say($"림보 쟁탈전: {Josa.Iga(m.Name)} {Josa.Eul(target.Label)} 상대로 활성화합니다.");
                    SmMinionActivationProceeded = false;
                    MinionActivation(m);
                    if (SmMinionActivationProceeded) activated++;
                }
            }
            if (activated == 0 && !GameEnded)
            {
                Say("림보 쟁탈전: 활성화한 [[림보]] 하수인이 없어 쇄도를 얻습니다.");
                Surge("림보 쟁탈전");
            }
            Ui.Refresh();
        }

        /// <summary>45058 부스트 — 림보의 지배자가 있으면 위협 2.</summary>
        public void W82BattleForLimboBoost()
        {
            var scheme = SideSchemes.FirstOrDefault(c => c.Def != null && c.Def.Code == "45055");
            if (scheme == null) return;
            PlaceThreat(scheme, 2, "림보 쟁탈전 (부스트)");
            Say("림보 쟁탈전(부스트): '림보의 지배자'에 위협 2를 놓습니다.");
        }

        /// <summary>45027 시간 통로 강제 난입 — [[시간적]] 카드가 공개되면 쇄도(단계당 1회).</summary>
        public void W82PortalGrantsSurge(Card revealed)
        {
            if (revealed == null || revealed.Def == null || GameEnded) return;
            if (!TraitsContain(revealed.Def.Traits ?? "", "Temporal")) return;
            var portal = SideSchemes.FirstOrDefault(c => c.Def != null && c.Def.Code == "45027");
            if (portal == null || IsTextBlanked(portal)) return;
            var rule = Cards.LimitRegistry.ForAbility("45027", "surge");
            // 단계당 1회는 공개한 플레이어별이 아니라 시간 통로 전체 기준이다.
            PlayerState limitPlayer = Players.Count > 0 ? Players[0] : Active;
            if (!LimitUsage.CanUse(rule, portal, limitPlayer)) return;
            LimitUsage.TryConsume(rule, portal, limitPlayer);
            Say("시간 통로: [[시간적]] 카드가 공개되어 쇄도를 얻습니다.");
            Surge("시간 통로");
        }
    }
}
