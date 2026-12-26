using System;
using System.Collections.Generic;
using System.Linq;

namespace MarvelChampionsPC.Engine
{
    /// <summary>
    /// Wave 9 — 팔콘 영웅 팩(코드 53) 카드별 효과.
    /// 공용 상태·훅은 Wave97.cs, 등록은 Cards/Handlers/Wave97Handlers.cs.
    /// </summary>
    public sealed partial class Game
    {
        // ══════════════════════════════════════════════ 시그니처 이벤트

        /// <summary>53003 랩터 — 피해 4 + 선택 버리기로 아이콘만큼 추가 피해.</summary>
        public void W97BirdOfPrey()
        {
            Card target = PickEnemy("랩터 — 피해 4점을 줄 적");
            if (target == null) return;
            // 구간52 E4 — (attack) 라벨이라 공용 공격 경로를 타 보복·공격 이벤트 대상 기록(A5)이 적용된다.
            //   추가 피해는 같은 공격의 일부라 보복을 다시 발동시키지 않게 DealDamage 로 잇는다.
            StrikeAndRetaliate(Identity, target, 4, "랩터", true);
            if (GameEnded || !Enemies.Contains(target)) return;
            var p = new ChoicePrompt
            {
                Title = "랩터",
                Message = "조우 덱 맨 위 카드를 버려, 그 카드의 부스트 아이콘 1개마다 " + target.Name +
                          "에게 피해 1점을 추가로 줄까요?",
                PreviewCode = "53003",
                CancelLabel = "넘어간다"
            };
            p.Add("버린다");
            p.Add("넘어간다");
            if (Choose(p) != 0) return;
            Card discarded = W97DiscardTopEncounter("랩터");
            int icons = CountBoostAreaIcons(discarded);   // 구간14 재검수 A
            if (icons > 0 && Enemies.Contains(target))
                DealDamage(target, icons, false, "랩터", icons >= 3);
        }

        /// <summary>53004 조감도 — 위협 3 제거 + 선택 버리기로 아이콘만큼 추가 제거.</summary>
        public void W97BirdsEyeView()
        {
            Card scheme = PickSchemeForThreatRemoval(3);
            if (scheme == null) return;
            RemoveThreat(scheme, 3, "조감도", ThreatRemovalSource.Direct);
            if (GameEnded) return;
            bool schemeGone = scheme != MainScheme && !SideSchemes.Contains(scheme);
            if (schemeGone) return;
            var p = new ChoicePrompt
            {
                Title = "조감도",
                Message = "조우 덱 맨 위 카드를 버려, 그 카드의 부스트 아이콘 1개마다 위협 1을 추가로 제거할까요?",
                PreviewCode = "53004",
                CancelLabel = "넘어간다"
            };
            p.Add("버린다");
            p.Add("넘어간다");
            if (Choose(p) != 0) return;
            Card discarded = W97DiscardTopEncounter("조감도");
            int icons = CountBoostAreaIcons(discarded);   // 구간14 재검수 A
            if (icons > 0 && (scheme == MainScheme || SideSchemes.Contains(scheme)))
                RemoveThreat(scheme, icons, "조감도", ThreatRemovalSource.Direct);
        }

        /// <summary>53019 다양성의 힘 — 아군 캐릭터들의 서로 다른 특성 1개마다 위협 제거/피해 선택.</summary>
        public void W97StrengthInDiversity()
        {
            var traits = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (PlayerState pl in PlayersInPlayerOrder().Where(x => x != null && !x.Defeated))
            {
                if (pl.Identity != null)
                    foreach (string t in GetTraits(pl.Identity)) traits.Add(t);
                foreach (Card ally in pl.Play.Where(c => c.Def != null &&
                                                         c.Def.Kind == CardType.Ally))
                    foreach (string t in GetTraits(ally)) traits.Add(t);
            }
            int n = traits.Count;
            Say("다양성의 힘: 아군 캐릭터들의 서로 다른 특성 " + n + "개 (" +
                string.Join(", ", traits.Select(TraitNameKo)) + ")");
            for (int i = 0; i < n && !GameEnded; i++)
            {
                bool canThreat = MainScheme != null || VisibleSideSchemes().Count > 0;
                bool canDamage = Enemies.Any();
                if (!canThreat && !canDamage) break;
                var p = new ChoicePrompt
                {
                    Title = "다양성의 힘 (" + (i + 1) + "/" + n + ")",
                    Message = "하나를 정하세요.",
                    PreviewCode = "53019",
                    // 구간52 P2 — "for each different [[Trait]] … choose" 필수 선택이라 취소 없음.
                    CancelLabel = null
                };
                if (canThreat) p.Add("음모 하나에서 위협 1 제거", "threat");
                if (canDamage) p.Add("적 하나에게 피해 1점", "damage");
                int pick = Choose(p);
                if (pick < 0 || pick >= p.Options.Count) continue;
                if ((string)p.Options[pick].Tag == "threat")
                {
                    Card scheme = PickSchemeForThreatRemoval(1, null, true);   // 구간52 P2 필수
                    if (scheme != null) RemoveThreat(scheme, 1, "다양성의 힘",
                                                     ThreatRemovalSource.Direct);
                }
                else
                {
                    Card enemy = PickEnemy("다양성의 힘 — 피해 1점을 줄 적", true, true, true, null, true);   // 구간52 P2 필수
                    if (enemy != null) DealDamage(enemy, 1, false, "다양성의 힘");
                }
            }
        }

        // ══════════════════════════════════════════════ 동료 발동 · 등장

        /// <summary>53002 레드윙 — 소진·손으로 반환·조우 덱 맨 위 버리기 → 아이콘만큼 피해/위협.</summary>
        public void W97Redwing(Card ally)
        {
            if (ally == null || ally.Exhausted) return;
            PlayerState owner = ControllerOf(ally) ?? Active;
            var p = new ChoicePrompt
            {
                Title = "레드윙",
                Message = "레드윙을 소진해 손으로 되돌리고 조우 덱 맨 위 카드를 버립니다. 버린 카드의 부스트 아이콘만큼 피해나 위협 제거를 합니다.",
                PreviewCode = "53002",
                CancelLabel = "취소"
            };
            p.Add("사용한다");
            int pick = Choose(p);
            if (pick != 0) return;
            ally.Exhausted = true;
            using (As(owner))
            {
                DiscardAttachmentsOf(ally, "레드윙");
                RemoveCardFromAllZones(ally);   // 봇 검수 — 음모 아래 포로 상태 잔재 제거
                ResetCard(ally);
                ally.FaceDown = false;
                ally.Zone = Zone.Hand;
                if (!owner.Hand.Contains(ally)) EnterHand(owner, ally);
                Say("레드윙: 손으로 되돌립니다.");
                W92TryAbductReturnedAlly(ally);   // 잔존 근사 19 — 손행도 플레이 이탈이다
                Card discarded = W97DiscardTopEncounter("레드윙");
                int x = CountBoostAreaIcons(discarded);   // 구간14 재검수 A
                if (x <= 0 || GameEnded)
                {
                    Say("레드윙: 버린 카드의 아이콘이 없어 효과가 없습니다.");
                    Ui.Refresh();
                    return;
                }
                var q = new ChoicePrompt
                {
                    Title = "레드윙",
                    Message = "아이콘 " + x + "개 — 하나를 정하세요.",
                    PreviewCode = "53002",
                    CancelLabel = "넘어간다"
                };
                if (Enemies.Any()) q.Add("적 하나에게 피해 " + x + "점", "damage");
                q.Add("음모 하나에서 위협 " + x + " 제거", "threat");
                int i = Choose(q);
                if (i < 0 || i >= q.Options.Count) return;
                if ((string)q.Options[i].Tag == "damage")
                {
                    Card enemy = PickEnemy("레드윙 — 피해 " + x + "점을 줄 적", true, true, true);
                    if (enemy != null) DealDamage(enemy, x, false, "레드윙", x >= 3);
                }
                else
                {
                    Card scheme = PickSchemeForThreatRemoval(x);
                    if (scheme != null) RemoveThreat(scheme, x, "레드윙",
                                                     ThreatRemovalSource.Direct);
                }
            }
            Ui.Refresh();
        }

        /// <summary>53015 에어로 — 플레이어 1명의 [[비행]] 캐릭터 공격 +1(이번 단계).</summary>
        public void W97Aero(Card ally)
        {
            if (ally == null || ally.Exhausted) return;
            PlayerState t = Active;
            if (PlayerCount > 1)
            {
                t = ChooseOnePlayer("에어로", "이번 단계 동안 [[비행]] 캐릭터가 공격력 +1을 받을 플레이어를 정합니다.");
                if (t == null) return;
            }
            ally.Exhausted = true;
            using (As(t))
            {
                if (HasTrait(Identity, "Aerial")) W5FAddPhaseTemp(Identity, 1, 0);
                foreach (Card a in Play.Where(c => c.Def.Kind == CardType.Ally &&
                                                   HasTrait(c, "Aerial")))
                    W5FAddPhaseTemp(a, 1, 0);
                Say("에어로: " + t.Label + "의 [[비행]] 캐릭터가 이번 단계 공격력 +1을 받습니다.");
            }
            Ui.Refresh();
        }

        /// <summary>53016 클라우드 9(재판) — 플레이어 1명의 [[비행]] 캐릭터 저지 +1(이번 단계).</summary>
        public void W97Cloud9(Card ally)
        {
            if (ally == null || ally.Exhausted) return;
            PlayerState t = Active;
            if (PlayerCount > 1)
            {
                t = ChooseOnePlayer("클라우드 9", "이번 단계 동안 [[비행]] 캐릭터가 저지 +1을 받을 플레이어를 정합니다.");
                if (t == null) return;
            }
            ally.Exhausted = true;
            using (As(t))
            {
                if (HasTrait(Identity, "Aerial")) W5FAddPhaseTemp(Identity, 0, 1);
                foreach (Card a in Play.Where(c => c.Def.Kind == CardType.Ally &&
                                                   HasTrait(c, "Aerial")))
                    W5FAddPhaseTemp(a, 0, 1);
                Say("클라우드 9: " + t.Label + "의 [[비행]] 캐릭터가 이번 단계 저지 +1을 받습니다.");
            }
            Ui.Refresh();
        }

        /// <summary>
        /// 53017 후긴과 무닌 — 등장한 뒤 조우 덱 맨 위 10장에서 하수인을 찾아 교전 상태로 놓고,
        /// 그 하수인의 부스트 아이콘 1개마다 조종 캐릭터 하나를 준비시킨다(선택 반응).
        /// </summary>
        public void W97HuginMuninEnter(Card ally)
        {
            if (ally == null || GameEnded) return;
            PlayerState owner = ControllerOf(ally) ?? Active;
            var top = EncounterDeck.Take(10).ToList();
            var minions = top.Where(c => c.Def != null && c.Def.Kind == CardType.Minion).ToList();
            if (minions.Count == 0)
            {
                Say("후긴과 무닌: 조우 덱 맨 위 10장에 하수인이 없습니다.");
                return;
            }
            using (As(owner))
            {
                var p = new ChoicePrompt
                {
                    Title = "후긴과 무닌",
                    Message = "조우 덱 맨 위 10장에서 하수인 1명을 찾아 당신과 교전 중인 상태로 플레이 영역에 놓을까요?",
                    PreviewCode = "53017",
                    CancelLabel = "넘어간다"
                };
                p.Add("찾아 놓는다");
                p.Add("넘어간다");
                if (Choose(p) != 0) return;
                Card minion = minions.Count == 1 ? minions[0]
                    : PickCharacter("후긴과 무닌 — 플레이 영역에 놓을 하수인", minions);
                if (minion == null) return;
                EncounterDeck.Remove(minion);
                int icons = CountBoostAreaIcons(minion);   // 구간14 재검수 A
                PutMinion(minion, false);
                if (Minions.Contains(minion)) minion.EngagedWith = owner;
                Say("후긴과 무닌: " + Josa.Eul(minion.Name) + " 교전 상태로 놓습니다. (부스트 아이콘 " +
                    icons + "개)");
                for (int i = 0; i < icons && !GameEnded; i++)
                {
                    var chars = new List<Card>();
                    if (owner.Identity != null && owner.Identity.Exhausted) chars.Add(owner.Identity);
                    chars.AddRange(owner.Play.Where(c => c.Def != null &&
                        c.Def.Kind == CardType.Ally && c.Exhausted));
                    if (chars.Count == 0) break;
                    Card t = chars.Count == 1 ? chars[0]
                        : PickCharacter("후긴과 무닌 — 준비시킬 캐릭터 (" + (i + 1) + "/" + icons + ")",
                                        chars);
                    if (t == null) break;
                    if (TryReady(t, "후긴과 무닌", owner))
                        Say("후긴과 무닌: " + Josa.Eul(t.Name) + " 준비시킵니다.");
                }
            }
            Ui.Refresh();
        }

        /// <summary>
        /// 53018 스펙트럼 — 플레이한 뒤 비용으로 쓴 카드 1장을 아래에 끼워 넣는다(선택 반응).
        /// 끼워 넣은 카드의 기본 자원에 따라 저지/공격/체력 +2 (만능이면 모두).
        /// </summary>
        public void W97SpectrumEnter(Card ally)
        {
            if (ally == null || GameEnded || PlayingPayment == null) return;
            PlayerState owner = ControllerOf(ally) ?? Active;
            var paid = PlayingPayment.Used
                .Where(o => o.Card != null && o.Card.Def != null &&
                            o.Card.Def.Faction != Faction.Encounter &&
                            o.Card.Def.Res.Count > 0 &&
                            (owner.Discard.Contains(o.Card) ||
                             Players.Any(pl => pl != null && pl.Discard.Contains(o.Card))))
                .Select(o => o.Card).Distinct().ToList();
            if (paid.Count == 0) return;
            using (As(owner))
            {
                var p = new ChoicePrompt
                {
                    Title = "스펙트럼",
                    Message = "스펙트럼의 비용을 지불하는 데 쓴 카드 1장을 그녀 아래에 끼워 넣을까요? " +
                              "([mental] 저지 +2 · [physical] 공격 +2 · [energy] 체력 +2 · [wild] 모두)",
                    PreviewCode = "53018",
                    CancelLabel = "넘어간다"
                };
                p.Add("끼워 넣는다");
                p.Add("넘어간다");
                if (Choose(p) != 0) return;
                Card tucked = paid.Count == 1 ? paid[0]
                    : PickCharacter("스펙트럼 — 아래에 끼워 넣을 카드", paid);
                if (tucked == null) return;
                foreach (PlayerState pl in Players) pl.Discard.Remove(tucked);
                ResetCard(tucked);
                tucked.FaceDown = true;
                tucked.Zone = Zone.Play;
                tucked.Host = ally;
                ally.Attachments.Add(tucked);
                string res = string.Join("/", tucked.Def.Res.Distinct());
                Say("스펙트럼: " + tucked.Name + " (" + res + ")" + Josa.EulP(tucked.Name) + " 아래에 끼워 넣습니다.");
                if (tucked.Def.Res.Contains("wild") || tucked.Def.Res.Contains("energy"))
                    Say("스펙트럼: 체력 +2 (HP " + (ally.MaxHp - ally.Damage) + "/" + ally.MaxHp + ")");
            }
            Ui.Refresh();
        }

        // ══════════════════════════════════════════════ 서포트 · 업그레이드 발동

        /// <summary>53007 급식소 — 샘 윌슨과 급식소 소진 → 회복 수치만큼 치료 + 다음 동료/서포트 -2.</summary>
        public void W97SoupKitchen(Card card)
        {
            if (card == null || card.Exhausted) return;
            PlayerState owner = ControllerOf(card) ?? Active;
            if (!W97IsFalcon(owner) || owner.Form != Form.AlterEgo)
            {
                Say("급식소는 샘 윌슨의 일상 행동이라 일상 형태에서만 사용할 수 있습니다.");
                Ui.Sound(SoundKind.Deny);
                return;
            }
            if (owner.Identity.Exhausted)
            {
                Say("급식소: 샘 윌슨이 이미 소진되어 사용할 수 없습니다.");
                Ui.Sound(SoundKind.Deny);
                return;
            }
            using (As(owner))
            {
                owner.Identity.Exhausted = true;
                card.Exhausted = true;
                int rec = HeroRec;
                Heal(owner.Identity, rec);
                W97SoupDiscount[owner] = 2;
                Say("급식소: 샘 윌슨의 피해를 " + rec +
                    "점까지 치료하고, 이번 단계에 다음으로 플레이하는 동료나 서포트의 비용이 2 감소합니다.");
            }
            Ui.Refresh();
        }

        /// <summary>53009 공중 정찰 — 소진 + 플레이어 1명에게 뒷면 조우 카드 → 정찰 카운터 1개.</summary>
        public void W97AerialRecon(Card card)
        {
            if (card == null || card.Exhausted) return;
            PlayerState owner = ControllerOf(card) ?? Active;
            if (owner.Form != Form.Hero)
            {
                Say("공중 정찰은 히어로 행동이라 히어로 형태에서만 사용할 수 있습니다.");
                Ui.Sound(SoundKind.Deny);
                return;
            }
            PlayerState target = owner;
            if (PlayerCount > 1)
            {
                target = ChooseOnePlayer("공중 정찰", "뒷면 조우 카드 1장을 받을 플레이어를 정합니다.");
                if (target == null) return;
            }
            card.Exhausted = true;
            W97ReconSelfDeal = true;
            bool dealt;
            try { dealt = Wave3GiveFacedownEncounter(target, "공중 정찰"); }
            finally { W97ReconSelfDeal = false; }
            if (!dealt)
            {
                card.Exhausted = false;
                Say("공중 정찰: 조우 덱이 비어 뒷면 조우 카드를 줄 수 없습니다.");
                Ui.Refresh();
                return;
            }
            card.Counters++;
            Say("공중 정찰: " + target.Label + "에게 뒷면 조우 카드 1장을 주고 정찰 카운터 1개를 놓습니다. (카운터 " +
                card.Counters + "개)");
            Ui.Refresh();
        }

        /// <summary>53021 자원 비축 — 소진 → 손의 자원 카드 1장을 아래에 끼워 넣는다(최대 1장).</summary>
        public void W97ResourceReserve(Card card)
        {
            if (card == null || card.Exhausted) return;
            PlayerState owner = ControllerOf(card) ?? Active;
            if (card.Attachments.Any(a => a != null && a.Def != null &&
                                          a.Def.Kind == CardType.Resource))
            {
                Say("자원 비축: 이미 자원 카드가 끼워져 있습니다. (최대 1장)");
                Ui.Sound(SoundKind.Deny);
                return;
            }
            var resources = owner.Hand.Where(c => c.Def != null &&
                                                  c.Def.Kind == CardType.Resource).ToList();
            if (resources.Count == 0)
            {
                Say("자원 비축: 손에 자원 카드가 없습니다.");
                Ui.Sound(SoundKind.Bad);
                return;
            }
            Card tucked = resources.Count == 1 ? resources[0]
                : PickCharacter("자원 비축 — 아래에 끼워 넣을 자원 카드", resources);
            if (tucked == null) return;
            card.Exhausted = true;
            owner.Hand.Remove(tucked);
            ResetCard(tucked);
            tucked.FaceDown = true;
            tucked.Owner = owner;
            tucked.Zone = Zone.Play;
            tucked.Host = card;
            card.Attachments.Add(tucked);
            Say("자원 비축: " + Josa.Eul(tucked.Name) + " 아래에 끼워 넣습니다. 아무 플레이어나 이 자원을 손에 있는 것처럼 소비할 수 있습니다.");
            Ui.Refresh();
        }

        /// <summary>
        /// 53023 캡틴 아메리카(칭호) — 소진 + [physical] 1개 → 방패를 찾아 손에 넣는다.
        /// 방패가 플레이 영역을 떠나는 방법으로 찾았으면 적에게 피해 4점.
        /// </summary>
        public void W97CaptainAmericaTitle(Card card)
        {
            if (card == null || card.Exhausted) return;
            PlayerState owner = ControllerOf(card) ?? Active;
            if (owner.Form != Form.Hero)
            {
                Say("캡틴 아메리카는 히어로 행동이라 히어로 형태에서만 사용할 수 있습니다.");
                Ui.Sound(SoundKind.Deny);
                return;
            }
            Card shield = null;
            bool fromPlay = false;
            foreach (PlayerState pl in PlayersInPlayerOrder().Where(x => x != null && !x.Defeated))
            {
                shield = pl.Play.FirstOrDefault(c => c.Def != null && c.Def.Code == "53034");
                if (shield != null) { fromPlay = true; break; }
                shield = pl.Hand.FirstOrDefault(c => c.Def != null && c.Def.Code == "53034") ??
                         pl.Deck.FirstOrDefault(c => c.Def != null && c.Def.Code == "53034") ??
                         pl.Discard.FirstOrDefault(c => c.Def != null && c.Def.Code == "53034");
                if (shield != null) break;
            }
            if (shield == null)
                shield = SetAside.FirstOrDefault(c => c.Def != null && c.Def.Code == "53034");
            if (shield == null)
            {
                Say("캡틴 아메리카: 캡틴 아메리카의 방패를 찾을 수 없습니다.");
                Ui.Sound(SoundKind.Bad);
                return;
            }
            using (As(owner))
            {
                if (!W91CanSpendResource("physical"))
                {
                    Say("캡틴 아메리카: [physical] 자원이 없어 사용할 수 없습니다.");
                    Ui.Sound(SoundKind.Bad);
                    return;
                }
                if (!W91SpendResource("physical", "캡틴 아메리카",
                        "[physical] 자원 1개를 소비해 캡틴 아메리카의 방패를 찾아 손에 넣습니다.",
                        card.Def))
                    return;
                card.Exhausted = true;
                foreach (PlayerState pl in Players)
                {
                    pl.Play.Remove(shield);
                    pl.Hand.Remove(shield);
                    pl.Deck.Remove(shield);
                    pl.Discard.Remove(shield);
                }
                SetAside.Remove(shield);
                if (shield.Host != null) { shield.Host.Attachments.Remove(shield); shield.Host = null; }
                foreach (Card a in shield.Attachments.ToList()) DiscardFromPlay(a);
                shield.Attachments.Clear();
                ResetCard(shield);
                shield.Owner = owner;
                shield.Zone = Zone.Hand;
                EnterHand(owner, shield);
                Say("캡틴 아메리카: 캡틴 아메리카의 방패를 찾아 손에 넣습니다.");
                if (fromPlay && Enemies.Any() && !GameEnded)
                {
                    Card enemy = PickEnemy("캡틴 아메리카 — 피해 4점을 줄 적", true, true, true);
                    if (enemy != null) DealDamage(enemy, 4, false, "캡틴 아메리카", true);
                }
            }
            Ui.Refresh();
        }

        // ══════════════════════════════════════════════ 의무

        /// <summary>53029 할렘의 수호자 — 샘 윌슨에게 주고 비상 카운터 3개로 플레이 영역에 남는다.</summary>
        public bool W97ResolveObligation(Card c)
        {
            if (c == null || c.Def == null || c.Def.Code != "53029") return false;
            PlayerState sam = W97FalconPlayer() ?? Active;
            c.Owner = sam;
            c.Zone = Zone.Play;
            InitEntryCounters(c);
            if (!sam.Play.Contains(c)) sam.Play.Add(c);
            Say("할렘의 수호자: 샘 윌슨 플레이어에게 줍니다. 비상 카운터 " + c.Counters +
                "개 — 일상 행동으로 자원 1개를 소비해 카운터 1개를 제거합니다. 승리 0.");
            Ui.Refresh();
            return true;
        }

        /// <summary>53029 일상 행동 — 자원 1개 소비 → 비상 카운터 1개 제거. 다 제거하면 승리 영역으로.</summary>
        public void W97HarlemProtector(Card card)
        {
            if (card == null) return;
            PlayerState owner = ControllerOf(card) ?? Active;
            if (owner.Form != Form.AlterEgo)
            {
                Say("할렘의 수호자는 일상 행동이라 일상 형태에서만 사용할 수 있습니다.");
                Ui.Sound(SoundKind.Deny);
                return;
            }
            using (As(owner))
            {
                var opts = BuildPaymentOptions(null);
                if (opts.Count == 0)
                {
                    Say("할렘의 수호자: 소비할 자원이 없습니다.");
                    Ui.Sound(SoundKind.Bad);
                    return;
                }
                var req = new PaymentRequest
                {
                    Title = "할렘의 수호자",
                    Message = "아무 종류의 자원 1개를 소비해 비상 카운터 1개를 제거합니다.",
                    Card = card.Def,
                    Cost = 1,
                    CancelLabel = "취소"
                };
                req.Options.AddRange(opts);
                PaymentResult pay = Ui.Pay(req);
                if (pay == null || pay.Cancelled || !PaymentMeets(req, pay)) return;
                ApplyPayment(pay, 1);
                card.Counters = Math.Max(0, card.Counters - 1);
                Say("할렘의 수호자: 비상 카운터 1개를 제거합니다. (남은 카운터 " + card.Counters + "개)");
                if (card.Counters <= 0)
                {
                    foreach (PlayerState pl in Players) pl.Play.Remove(card);
                    ResetCard(card);
                    card.Zone = Zone.Victory;
                    VictoryDisplay.Add(card);
                    Say("할렘의 수호자: 비상 카운터를 모두 제거해 승리 영역에 넣습니다. (승리 0)");
                }
            }
            Ui.Refresh();
        }

        // ══════════════════════════════════════════════ 네메시스 · 테크노

        /// <summary>53033 살모사 광고 — 조우 버린 더미의 각 [[서펜트 소사이어티]] 하수인을 섞어 넣는다.</summary>
        public void W97AdderTisement()
        {
            var serpents = EncounterDiscard.Where(c => c.Def != null &&
                c.Def.Kind == CardType.Minion &&
                HasTrait(c, "Serpent Society")).ToList();
            if (serpents.Count == 0)
            {
                Say("살모사 광고: 조우 버린 더미에 [[서펜트 소사이어티]] 하수인이 없습니다.");
                return;
            }
            foreach (Card c in serpents)
            {
                EncounterDiscard.Remove(c);
                ResetCard(c);
                c.Zone = Zone.EncounterDeck;
                EncounterDeck.Add(c);
            }
            Shuffle(EncounterDeck);
            Say("살모사 광고: " + Josa.Eul(string.Join(", ", serpents.Select(c => c.Name))) + " 조우 덱에 섞습니다.");
            Ui.Refresh();
        }

        /// <summary>53041 기술 혁신 — [[테크]] 장착 카드를 찾아 공개하고, 플레이 영역 [[테크]]마다 위협 +1.</summary>
        public void W97TechInnovation(Card scheme)
        {
            Card found = Wave2SearchEncounter("기술 혁신 — [[테크]] 장착 카드 찾기",
                d => d.Kind == CardType.Attachment && TraitsContain(d.Traits, "Tech"));
            if (found != null)
            {
                Say("기술 혁신: " + Josa.Eul(found.Name) + " 찾아 공개합니다.");
                RevealDealtEncounterCard(found, "기술 혁신", Active);
            }
            else Say("기술 혁신: 조우 덱과 버린 더미에 [[테크]] 장착 카드가 없습니다.");
            if (GameEnded || scheme == null || !SideSchemes.Contains(scheme)) return;
            int tech = 0;
            foreach (Card c in AllPlay)
                if (c.Def != null && HasTrait(c, "Tech")) tech++;
            foreach (Card e in Enemies)
            {
                if (HasTrait(e, "Tech")) tech++;
                tech += e.Attachments.Count(a => a.Def != null && HasTrait(a, "Tech"));
            }
            foreach (Card s in SideSchemes)
                if (s.Def != null && HasTrait(s, "Tech")) tech++;
            if (tech > 0)
            {
                PlaceThreat(scheme, tech, "기술 혁신", false);
                Say("기술 혁신: 플레이 영역의 [[테크]] 카드 " + tech + "장만큼 위협을 추가로 놓습니다.");
            }
            Ui.Refresh();
        }

        /// <summary>53039 제트 팩 · 53040 테크 팩 — 픽서에게, 없으면 빌런에게 장착.</summary>
        public bool W97TechAttach(Card attachment)
        {
            Card fixer = Minions.FirstOrDefault(m => m.Def != null && m.Def.Code == "53038");
            Card host = fixer ?? Villain;
            if (host == null) return false;
            attachment.Zone = Zone.Play;
            attachment.Host = host;
            host.Attachments.Add(attachment);
            Say(Josa.Eul(attachment.Name) + " " + host.Name + "에게 장착합니다.");
            Ui.Animate(AnimKind.Attach, host.Uid, attachment.Def.Code);
            Ui.Refresh();
            return true;
        }

        /// <summary>
        /// 53042 테크노 — 픽서를 찾아 공개하고 당신을 상대로 활성화시킨다.
        /// 활성화한 적이 없으면 쇄도를 얻는다.
        /// </summary>
        public void W97TechnoTreachery()
        {
            Card fixer = Minions.FirstOrDefault(m => m.Def != null && m.Def.Code == "53038");
            if (fixer == null)
            {
                fixer = Wave2SearchEncounter("테크노 — 픽서 찾기", d => d.Code == "53038");
                if (fixer != null)
                {
                    Say("테크노: 픽서를 찾아 공개합니다.");
                    RevealDealtEncounterCard(fixer, "테크노", Active);
                    if (!Minions.Contains(fixer)) fixer = null;
                }
            }
            if (fixer == null || GameEnded)
            {
                Say("테크노: 활성화할 픽서가 없어 쇄도를 얻습니다.");
                Surge("테크노");
                return;
            }
            fixer.EngagedWith = Active;
            Say("테크노: 픽서가 당신과 교전하며 활성화합니다.");
            bool wasExhausted = fixer.Exhausted;
            if (wasExhausted) fixer.Exhausted = false;
            MinionActivation(fixer);
        }

        /// <summary>53032 서펜트 병사 ★부스트 — 추가 부스트 카드는 ExtraBoostCount가 뽑는다.</summary>
        public void W97SerpentSoldierBoost()
        {
            Say("서펜트 병사(부스트): 활성화한 적에게 부스트 카드 1장을 추가로 줍니다.");
        }

        /// <summary>53042 테크노 ★부스트 — 이번 활성화가 공격이면 관통.</summary>
        public void W97TechnoBoost()
        {
            if (LastBoostKind != BoostKind.Attack)
            {
                Say("테크노(부스트): 이번 활성화가 공격이 아니라 관통을 얻지 않습니다.");
                return;
            }
            Say("테크노(부스트): 이번 공격은 관통을 얻습니다.");
        }

        /// <summary>클릭 활성화 가능 여부(중앙 CanActivate 훅용, 2026-12-18).</summary>
        public bool W97IsActivatable(Card c) => c != null && c.Def != null &&
            (c.Def.Code == "53040" || c.Def.Code == "53029");

        /// <summary>장착물·의무 클릭 라우팅 — 테크 팩(53040) 히어로 행동, 할렘의 수호자(53029) 일상 행동.</summary>
        public bool W97CardAction(Card c)
        {
            if (c == null || c.Def == null) return false;
            if (c.Def.Code == "53040") return W97TechPacAction(c);
            if (c.Def.Code == "53029") { W97HarlemProtector(c); return true; }
            return false;
        }
    }
}
