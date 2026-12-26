using System;
using System.Collections.Generic;
using System.Linq;

namespace MarvelChampionsPC.Engine
{
    /// <summary>
    /// v3.16.14 (Wave 9-2) — 블랙 위도우·바트록·모듈러 3종 카드 효과 본체.
    /// 등록은 Cards/Handlers/Wave92Handlers.cs, 시나리오 공용 처리는 Wave92.cs.
    /// '당신'은 카드를 공개한 플레이어(Active)다.
    /// </summary>
    public sealed partial class Game
    {
        // ────────────────────────────────────────── 블랙 위도우 빌런·장착

        /// <summary>블랙 위도우 (II)/(III) 공개될 때 — 메인 음모에 위협 2/3[per_hero].</summary>
        private readonly HashSet<string> _w92WidowRevealedOnce = new HashSet<string>();

        public void W92BlackWidowRevealed(Card villain)
        {
            if (villain == null || villain.Def == null || IsTextBlanked(villain)) return;
            // 전문가 2인 셋업은 플레이어마다 공개 처리를 부르므로 같은 단계는 한 번만 놓는다.
            if (!_w92WidowRevealedOnce.Add(villain.Uid + ":" + villain.Def.Code)) return;
            int per = villain.Def.Code == "50066" ? 3 : villain.Def.Code == "50065" ? 2 : 0;
            if (per <= 0 || MainScheme == null) return;
            int n = per * PlayerCount;
            Say($"{villain.Name} 공개될 때: 메인 음모에 위협 {n}개를 놓습니다.");
            PlaceThreat(MainScheme, n, villain.Def.Ko);
        }

        /// <summary>장착 대상 — 건틀릿·그래플링 훅·야간 투시경은 블랙 위도우, 기절 그물은 아이덴티티.</summary>
        public bool W92Attach(Card attachment)
        {
            if (attachment == null || attachment.Def == null) return false;
            string code = attachment.Def.Code;
            if (code == "50071")
            {
                if (Identity == null) return false;
                attachment.Zone = Zone.Play;
                attachment.Host = Identity;
                Identity.Attachments.Add(attachment);
                Say("기절 그물이 당신의 아이덴티티에 장착됩니다. 장착된 캐릭터는 공격할 수 없습니다.");
                Ui.Refresh();
                return true;
            }
            if (code == "50068" || code == "50069" || code == "50070" || code == "50092")
            {
                if (Villain == null) return false;
                attachment.Zone = Zone.Play;
                InitEntryCounters(attachment);
                attachment.Host = Villain;
                Villain.Attachments.Add(attachment);
                if (code == "50070") W92StampPreparationSource(attachment);
                Say($"{Josa.Iga(attachment.Name)} {Villain.Name}에게 장착됩니다.");
                Ui.Refresh();
                return true;
            }
            return false;
        }

        /// <summary>
        /// 기절 그물(50071) 히어로 행동 — 조종하는 캐릭터 1명을 소진해 버린다.
        /// 아무 플레이어나 발동할 수 있으나, 엔진 UI상 활성 플레이어 차례에 발동한다.
        /// </summary>
        public void W92StunNetAction(Card net)
        {
            if (net == null || GameEnded) return;
            if (Form != Form.Hero)
            {
                Say("기절 그물: 히어로 형태에서만 발동할 수 있습니다.");
                Ui.Sound(SoundKind.Deny);
                return;
            }
            var ready = W92CharactersOf(Active).Where(c => !c.Exhausted).ToList();
            if (ready.Count == 0)
            {
                Say("기절 그물: 소진할 수 있는 캐릭터가 없습니다.");
                Ui.Sound(SoundKind.Deny);
                return;
            }
            Card pick = ready.Count == 1
                ? ready[0]
                : PickCharacter("기절 그물 — 소진할 캐릭터", ready);
            if (pick == null) return;
            pick.Exhausted = true;
            if (net.Host != null) net.Host.Attachments.Remove(net);
            net.Host = null;
            ToEncounterDiscard(net);
            Say($"기절 그물: {Josa.QEul(pick.Name)} 소진하고 이 카드를 버립니다.");
            Ui.Refresh();
        }

        // ────────────────────────────────────────── 블랙 위도우 배반

        /// <summary>공중 곡예(50076) — 일상 형태면 히어로 전환, 블랙 위도우가 부스트 1장 추가로 공격.</summary>
        public void W92Attacrobatics()
        {
            if (Form == Form.AlterEgo)
            {
                Say("공중 곡예: 히어로 형태로 전환합니다.");
                ChangeFormByEffect();
            }
            if (GameEnded || Villain == null) return;
            VillainExtraBoostCards += 1;
            Say("공중 곡예: 블랙 위도우가 당신을 공격합니다. (부스트 카드 1장 추가)");
            VillainAttacks("공중 곡예");
        }

        /// <summary>비밀 작전(50077) — 혼란 상태가 되고 블랙 위도우가 음모를 꾸민다.</summary>
        public void W92CovertOps()
        {
            if (Identity != null && !Identity.Confused)
                AddStatus(Identity, Status.Confused, "혼란");
            else if (Identity != null)
                Say("비밀 작전: 이미 혼란 상태입니다.");
            if (!GameEnded && Villain != null) VillainScheming("비밀 작전");
        }

        /// <summary>죽음의 춤(50078) — 캐릭터 1명에게 1, 다른 1명에게 2, 또 다른 1명에게 3.</summary>
        public void W92DanceOfDeath()
        {
            var chars = W92CharactersOf(Active);
            int[] amounts = { 1, 2, 3 };
            foreach (int amount in amounts)
            {
                if (GameEnded) return;
                var pool = chars.Where(c =>
                    c == Identity || AllPlay.Contains(c)).ToList();
                if (pool.Count == 0)
                {
                    Say($"죽음의 춤: 피해 {amount}점을 입힐 캐릭터가 없습니다.");
                    continue;
                }
                Card pick = pool.Count == 1
                    ? pool[0]
                    : PickCharacter($"죽음의 춤 — 피해 {amount}점을 입힐 캐릭터", pool, true);
                if (pick == null) pick = pool[0];
                chars.Remove(pick);
                Say($"죽음의 춤: '{pick.Name}'에게 피해 {amount}점.");
                DealDamage(pick, amount, false, "죽음의 춤");
            }
        }

        /// <summary>위도우의 이빨(50079) — 기절 상태가 되고 피해 1( 이미 기절이면 2).</summary>
        public void W92WidowsBite()
        {
            bool already = Identity != null && Identity.Stunned;
            if (!already && Identity != null)
                AddStatus(Identity, Status.Stunned, "기절");
            int amount = already ? 2 : 1;
            Say($"위도우의 이빨: 피해 {amount}점을 입습니다." +
                (already ? " (이미 기절 상태)" : ""));
            if (Identity != null) DealDamage(Identity, amount, false, "위도우의 이빨");
        }

        // ────────────────────────────────────────── A.I.M. 유괴

        /// <summary>
        /// A.I.M. 유괴범(50080) 공개될 때 — 남은 체력이 가장 많은 동료를 초인 유괴 아래에
        /// 끼워 넣고, 없으면 초인 유괴에 위협 2개. 초인 유괴가 없으면 먼저 찾아 놓는다.
        /// </summary>
        public void W92AbductorRevealed(Card minion)
        {
            if (minion == null || IsTextBlanked(minion)) return;
            Card scheme = W92EnsureAbductScheme();
            if (scheme == null) return;
            var allies = Active.Play
                .Where(c => c.Def != null && c.Def.Kind == CardType.Ally && c.Def.Code != "50091")
                .ToList();
            if (allies.Count == 0)
            {
                Say("A.I.M. 유괴범: 끼워 넣을 동료가 없어 초인 유괴에 위협 2개를 놓습니다.");
                PlaceThreat(scheme, 2, "A.I.M. 유괴범");
                return;
            }
            int best = allies.Max(c => c.MaxHp - c.Damage);
            var pool = allies.Where(c => c.MaxHp - c.Damage == best).ToList();
            Card pick = pool.Count == 1
                ? pool[0]
                : PickCharacter("A.I.M. 유괴범 — 끼워 넣을 동료", pool, true);
            if (pick == null) pick = pool[0];
            W92TuckAllyUnderAbduct(pick, scheme);
        }

        /// <summary>초인 유괴(50081) 격파될 때 — 끼워진 동료를 소유자 조종 아래 플레이에 놓는다.</summary>
        public void W92AbductDefeated(Card scheme)
        {
            if (scheme == null) return;
            var tucked = scheme.Attachments
                .Where(c => c.Def != null && c.Def.Kind == CardType.Ally).ToList();
            foreach (Card ally in tucked)
            {
                scheme.Attachments.Remove(ally);
                ally.Host = null;
                PlayerState owner = ally.Owner != null && Players.Contains(ally.Owner) && !ally.Owner.Defeated
                    ? ally.Owner : Active;
                ResetCard(ally);
                ally.Owner = owner;
                ally.Zone = Zone.Play;
                ally.Exhausted = false;
                if (!owner.Play.Contains(ally)) owner.Play.Add(ally);
                Say($"초인 유괴 격파: {Josa.QIga(ally.Name)} {owner.Label}의 조종 아래 플레이에 들어옵니다.");
                using (As(owner)) OnAllyEnter(ally);
            }
            Ui.Refresh();
        }

        /// <summary>
        /// 붙잡혔다!(50082) — 초인 유괴를 찾아 놓고, 동료가 버려질 때까지 덱을 버려
        /// 그 동료를 아래에 끼워 넣는다(비용만큼 위협+가속 토큰).
        /// </summary>
        public void W92Nabbed()
        {
            Card scheme = W92EnsureAbductScheme();
            if (scheme == null) return;
            Card found = null;
            // 전수 검사 — 덱+버린 더미에 동료가 없으면 가드 200까지 재순환을
            // 반복하던 것을 한 바퀴(덱+버린 더미 장수)로 제한한다.
            int guard = Deck.Count + Discard.Count;
            while (guard-- > 0)
            {
                if (Deck.Count == 0)
                {
                    if (!RefillPlayerDeckIfEmpty()) break;
                    if (Deck.Count == 0) break;
                }
                Card top = Deck[0];
                if (top.Def != null && top.Def.Kind == CardType.Ally)
                {
                    Deck.RemoveAt(0);
                    found = top;
                    break;
                }
                top = TopDiscardCandidate();   // 봇 검수(별건) — 공용 덱 위 버리기
                if (top == null) break;
                Say($"붙잡혔다!: {Josa.QEul(top.Name)} 버립니다.");
            }
            if (found == null)
            {
                Say("붙잡혔다!: 덱에서 동료를 찾지 못했습니다.");
                Ui.Refresh();
                return;
            }
            found.Owner = Active;
            Say($"붙잡혔다!: 동료 {Josa.QIga(found.Name)} 버려져 초인 유괴 아래에 끼워집니다.");
            W92TuckAllyUnderAbduct(found, scheme);
        }

        // ────────────────────────────────────────── A.I.M. 과학

        /// <summary>
        /// A.I.M. 병사(50084) 공개될 때 — A.I.M. 과학자를 찾아 교전 상태로 놓고,
        /// 이미 있으면 당신과 교전시킨다. 이런 식으로 들어오지 않았으면 메인 음모 위협 1.
        /// </summary>
        public void W92SoldierRevealed(Card minion)
        {
            if (minion == null || IsTextBlanked(minion)) return;
            Card scientist = Minions.FirstOrDefault(m => W92Code(m, "50083"));
            bool entered = false;
            if (scientist != null)
            {
                scientist.EngagedWith = Active;
                Say($"A.I.M. 병사: A.I.M. 과학자가 {Josa.Wa(Active.Label)} 교전합니다.");
            }
            else
            {
                Card found = W92FindEncounterCard("50083");
                if (found != null)
                {
                    Say("A.I.M. 병사: A.I.M. 과학자를 찾아 교전 상태로 플레이에 놓습니다.");
                    PutMinion(found, false);
                    entered = Minions.Contains(found);
                }
                else Say("A.I.M. 병사: A.I.M. 과학자를 찾을 수 없습니다.");
            }
            if (!entered && MainScheme != null)
            {
                Say("A.I.M. 병사: 과학자가 이런 식으로 들어오지 않아 메인 음모에 위협 1개를 놓습니다.");
                PlaceThreat(MainScheme, 1, "A.I.M. 병사");
            }
            Ui.Refresh();
        }

        // ────────────────────────────────────────── 바트록 카드

        /// <summary>포로 구출 (3A) 공개될 때 — 경계 수준 상태에 따라 분기, 전문가 위협 2[per_hero].</summary>
        public void W92ExtractCaptivesRevealed()
        {
            Card alert = W92Alert;
            if (alert != null && alert.Def.Code == "50090b")
            {
                Say("포로 구출: 경계 수준이 높음 면이라 각 플레이어에게 뒷면 조우 카드 1장을 줍니다.");
                foreach (PlayerState p in PlayersInPlayerOrder())
                {
                    if (p == null || p.Defeated) continue;
                    Wave3GiveFacedownEncounter(p, "포로 구출 (3A)");
                }
            }
            else if (alert != null)
            {
                alert.Threat = 0;
                alert.Def = CardDatabase.Get("50090b");
                Say("포로 구출: 경계 수준의 위협을 모두 제거하고 높음 면으로 뒤집습니다.");
                Ui.Animate(AnimKind.Banner, null, "경계 수준 — 높음!");
            }
            if (W92Expert)
                W92PlaceAlertThreat(2 * PlayerCount, "포로 구출 (전문가)");
            Ui.Refresh();
        }

        /// <summary>경계 수준 히어로 행동 — 자원 1개로 위협 1개 제거.</summary>
        public void W92AlertAction(Card alert)
        {
            if (alert == null || GameEnded) return;
            if (Form != Form.Hero)
            {
                Say("경계 수준: 히어로 형태에서만 발동할 수 있습니다.");
                Ui.Sound(SoundKind.Deny);
                return;
            }
            if (alert.Threat <= 0)
            {
                Say("경계 수준: 제거할 위협이 없습니다.");
                Ui.Sound(SoundKind.Deny);
                return;
            }
            if (!W92SpendResources(1, "경계 수준", alert.Def.Code)) return;
            W92RemoveAlertThreat(1, "경계 수준 (히어로 행동)");
        }

        /// <summary>구출된 포로 히어로 행동 — 소진해 메인 음모 위협 1[per_hero] 제거.</summary>
        public void W92CaptiveAction(Card captive)
        {
            if (captive == null || GameEnded) return;
            PlayerState controller = ControllerOf(captive) ?? Active;
            if (controller.Form != Form.Hero)
            {
                Say("구출된 포로: 히어로 형태에서만 발동할 수 있습니다.");
                Ui.Sound(SoundKind.Deny);
                return;
            }
            if (captive.Exhausted)
            {
                Say("구출된 포로: 이미 소진되었습니다.");
                Ui.Sound(SoundKind.Deny);
                return;
            }
            if (MainScheme == null || Threat <= 0)
            {
                Say("구출된 포로: 메인 음모에 제거할 위협이 없습니다.");
                Ui.Sound(SoundKind.Deny);
                return;
            }
            captive.Exhausted = true;
            Say($"구출된 포로: 소진해 메인 음모에서 위협 {PlayerCount}개를 제거합니다.");
            RemoveThreat(MainScheme, PlayerCount, "구출된 포로", ThreatRemovalSource.Direct);
            Ui.Refresh();
        }

        /// <summary>대사관 경비원·순찰대 격파될 때 — 경계 수준에 위협 1개.</summary>
        public void W92EmbassyDefeated(Card minion)
        {
            if (minion == null || IsTextBlanked(minion)) return;
            W92PlaceAlertThreat(1, minion.Name + " 격파");
        }

        /// <summary>경비실 장악(50095) 등장/격파.</summary>
        public void W92SecurityOfficeEntered(Card scheme, bool isRevealed)
        {
            if (scheme == null || !isRevealed || IsTextBlanked(scheme)) return;
            if (W92AlertHigh) W92PlaceAccelToken(scheme, "경비실 장악");
        }

        public void W92SecurityOfficeDefeated(Card scheme)
        {
            if (scheme == null || IsTextBlanked(scheme)) return;
            W92RemoveAlertThreat(PlayerCount, "경비실 장악 격파");
        }

        /// <summary>도약 발차기(50096) — 일상: 바트록 암약, 히어로: 체력 최다 동료 공격(압도).</summary>
        public void W92LeapingKick()
        {
            if (Villain == null) return;
            if (Form == Form.AlterEgo)
            {
                Say("도약 발차기: 바트록이 음모를 꾸밉니다.");
                VillainScheming("도약 발차기");
                return;
            }
            var allies = Active.Play
                .Where(c => c.Def != null && c.Def.Kind == CardType.Ally).ToList();
            if (allies.Count == 0)
            {
                Say("도약 발차기: 동료가 없어 바트록이 당신을 공격합니다.");
                VillainAttacks("도약 발차기");
                return;
            }
            int best = allies.Max(c => c.MaxHp - c.Damage);
            var pool = allies.Where(c => c.MaxHp - c.Damage == best).ToList();
            Card target = pool.Count == 1
                ? pool[0]
                : PickCharacter("도약 발차기 — 바트록이 공격할 동료", pool, true);
            if (target == null) target = pool[0];
            if (Villain.Stunned)
            {
                Villain.Status &= ~Status.Stunned;
                Say("도약 발차기: 바트록이 기절 상태라 공격하지 못합니다. (기절 제거)");
                Ui.Animate(AnimKind.Status, Villain.Uid, "기절!");
                Ui.Refresh();
                Ui.Pause(320);
                return;
            }
            // 결정(2026-12-26) — 부스트 전부 금지 예약이 있으면 이 공격도 추가분까지 금지.
            bool allyBoostForbidden = Wave2SkipBoostForAttack;
            Wave2SkipBoostForAttack = false;
            int boostN = allyBoostForbidden ? 0 : 1 + ExtraBoostCards() + VillainExtraBoostCards;
            VillainExtraBoostCards = 0;
            DeferAttackBoost(Villain, boostN, () => DrawBoostCards(boostN, "도약 발차기", BoostKind.Attack, VillainAtk, boostForbidden: allyBoostForbidden), allyBoostForbidden);   // 구간5B
            Say($"도약 발차기: 바트록이 {Josa.QEul(target.Name)} 공격합니다. (압도)");
            AttackPlayer(VillainAtk, true, false, "도약 발차기", true, Villain, target);
            ResolveBoostEffects(Identity != null && Identity.Damage > 0);
        }

        /// <summary>
        /// 보안 카메라(50097) — 일상: 경계 수준 위협 1 제거+쇄도.
        /// 히어로: 조종하는 각 캐릭터마다 소진하거나 경계 수준 위협 1(높음이면 2).
        /// </summary>
        public void W92SecurityCameras()
        {
            if (Form == Form.AlterEgo)
            {
                Say("보안 카메라: 경계 수준에서 위협 1개를 제거합니다. 이 카드는 쇄도를 얻습니다.");
                W92RemoveAlertThreat(1, "보안 카메라");
                Surge("보안 카메라");
                return;
            }
            foreach (Card ch in W92CharactersOf(Active))
            {
                if (GameEnded) return;
                // 구간49 E3 — 해결 도중 경계 수준이 높음 면으로 뒤집히면 그 뒤
                // 캐릭터부터는 2개다. 캐릭터마다 현재 면으로 다시 계산한다.
                int threat = W92AlertHigh ? 2 : 1;
                if (ch != Identity && !AllPlay.Contains(ch)) continue;
                if (ch.Exhausted)
                {
                    Say($"보안 카메라: {Josa.QEun(ch.Name)} 이미 소진되어 경계 수준에 위협 {threat}개를 놓습니다.");
                    W92PlaceAlertThreat(threat, "보안 카메라");
                    continue;
                }
                var p = new ChoicePrompt
                {
                    Title = "보안 카메라",
                    Message = $"{Josa.QEul(ch.Name)} 소진하거나, 경계 수준에 위협 {threat}개를 놓습니다.",
                    PreviewCode = "50097",
                    Cancelable = false,
                };
                p.Add($"{Josa.QEul(ch.Name)} 소진한다", ch);
                p.Add($"경계 수준에 위협 {threat}개를 놓는다");
                if (Choose(p) == 0)
                {
                    ch.Exhausted = true;
                    Say($"보안 카메라: {Josa.QEul(ch.Name)} 소진합니다.");
                }
                else W92PlaceAlertThreat(threat, "보안 카메라");
            }
            Ui.Refresh();
        }

        /// <summary>강화된 반사신경 ★부스트 — 바트록에게 장착.</summary>
        public void W92ReflexesBoost(Card boost)
        {
            if (boost == null || Villain == null) return;
            if (Villain.Attachments.Any(a => W92Code(a, "50092")))
            {
                Say("강화된 반사신경 (부스트): 이미 장착되어 있습니다.");
                return;
            }
            EncounterDiscard.Remove(boost);
            boost.Zone = Zone.Play;
            InitEntryCounters(boost);
            boost.Host = Villain;
            Villain.Attachments.Add(boost);
            Say("강화된 반사신경 (부스트): 바트록에게 장착됩니다.");
            Ui.Refresh();
        }

        // ────────────────────────────────────────── 바트록의 여단

        /// <summary>마체테(50098) 격파될 때 — 조우 덱에 섞어 넣는다.</summary>
        public void W92MacheteDefeated(Card minion)
        {
            if (minion == null || IsTextBlanked(minion)) return;
            EncounterDiscard.Remove(minion);
            ResetCard(minion);
            minion.Zone = Zone.EncounterDeck;
            EncounterDeck.Add(minion);
            Shuffle(EncounterDeck);
            Say("마체테: 격파되어 조우 덱에 섞여 들어갑니다.");
            Ui.Refresh();
        }

        /// <summary>라피도(50099) 공개될 때·★부스트 — 조종하는 각 캐릭터에게 피해 1.</summary>
        public void W92RapidoDamage(string source)
        {
            Say($"{source}: 당신이 조종하는 각 캐릭터에게 피해 1점.");
            foreach (Card ch in W92CharactersOf(Active))
            {
                if (GameEnded) return;
                if (ch != Identity && !AllPlay.Contains(ch)) continue;
                DealDamage(ch, 1, false, source);
            }
        }

        /// <summary>
        /// 자란(50100) 공개될 때 — [[무기]] 업그레이드 1장을 아래에 끼워 넣고,
        /// 없으면 덱 맨 위 카드를 끼워 넣는다.
        /// </summary>
        public void W92ZaranRevealed(Card minion)
        {
            if (minion == null || IsTextBlanked(minion)) return;
            var weapons = Active.Play
                .Where(c => c.Def != null && !c.Def.Permanent && c.Def.Kind == CardType.Upgrade && HasTrait(c, "Weapon")) // 영속 제외
                .ToList();
            Card pick = null;
            if (weapons.Count > 0)
            {
                pick = weapons.Count == 1
                    ? weapons[0]
                    : PickCharacter("자란 — 아래에 끼워 넣을 [[무기]] 업그레이드", weapons, true);
                if (pick == null) pick = weapons[0];
                Active.Play.Remove(pick);
                foreach (Card a in pick.Attachments.ToList()) DiscardFromPlay(a);
                pick.Attachments.Clear();
            }
            else
            {
                if (Deck.Count == 0) RefillPlayerDeckIfEmpty();
                if (Deck.Count > 0)
                {
                    pick = Deck[0];
                    Deck.RemoveAt(0);
                }
            }
            if (pick == null)
            {
                Say("자란: 끼워 넣을 카드가 없습니다.");
                return;
            }
            ResetCard(pick);
            pick.Owner = Active;
            pick.Zone = Zone.Play;
            pick.Host = minion;
            minion.Attachments.Add(pick);
            Say($"자란: {Josa.QEul(pick.Name)} 아래에 끼워 넣습니다. (공격 +{Math.Max(0, pick.Def.Cost)})");
            Ui.Refresh();
        }

        /// <summary>바트록의 여단(50101) 공개될 때 — 각 적에게 강인함.</summary>
        public void W92BrigadeRevealed(Card scheme, bool isRevealed)
        {
            if (scheme == null || !isRevealed || IsTextBlanked(scheme)) return;
            Say("바트록의 여단: 각 적에게 강인함 상태 카드를 줍니다.");
            if (Villain != null && !Villain.Tough) AddStatus(Villain, Status.Tough, "강인함");
            foreach (Card m in Minions.ToList())
                if (!m.Tough) AddStatus(m, Status.Tough, "강인함");
            Ui.Refresh();
        }

        /// <summary>
        /// 용병들(50102) 공개될 때 — 자원 3개를 내거나 [[용병]] 하수인을 찾아 공개한다.
        /// 들어온 하수인이 없으면 쇄도.
        /// </summary>
        public void W92SoldiersOfFortune()
        {
            var p = new ChoicePrompt
            {
                Title = "용병들",
                Message = "선택합니다 — 아무 종류의 자원 3개를 소비하거나, [[용병]] 하수인을 찾아 공개합니다.",
                PreviewCode = "50102",
                Cancelable = false,
            };
            p.Add("자원 3개를 소비한다");
            p.Add("[[용병]] 하수인을 찾아 공개한다");
            if (Choose(p) == 0 && W92SpendResources(3, "용병들", "50102"))
            {
                Say("용병들: 자원 3개를 소비했습니다.");
                return;
            }
            Card found = W92FindEncounterCard(c =>
                c.Def.Kind == CardType.Minion && HasTrait(c, "Mercenary"));
            if (found == null)
            {
                Say("용병들: 찾을 [[용병]] 하수인이 없어 쇄도를 얻습니다.");
                Surge("용병들");
                return;
            }
            Say($"용병들: [[용병]] 하수인 {Josa.QEul(found.Name)} 찾아 공개합니다.");
            ResolveEncounter(found);
            if (!Minions.Contains(found) && !GameEnded)
            {
                Say("용병들: 플레이에 들어온 하수인이 없어 쇄도를 얻습니다.");
                Surge("용병들");
            }
        }
    }
}
