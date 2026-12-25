using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine.Cards;

namespace MarvelChampionsPC.Engine
{
    /// <summary>
    /// v3.10 — 뮤턴트 제네시스 조우 카드의 '활성화 뒤'·'등장 뒤' 반응과 새 키워드.
    /// 카드 핸들러(Wave6M62*Handlers)가 게임 프리미티브를 부르고, 엔진 훅이 여기를 부른다.
    /// </summary>
    public sealed partial class Game
    {
        /// <summary>지금 적의 공격을 해결하는 중인가(무관용 작전의 동료 격파 판정).</summary>
        public bool W6InEnemyAttack { get; set; }

        /// <summary>미스티크(32080)가 플레이에 있으면 플레이어는 빌런을 공격할 수 없다.</summary>
        public bool W6MystiqueBlocksVillain =>
            Minions.Any(m => m.Def != null && m.Def.Code == "32080" && !m.FaceDown && !IsTextBlanked(m));

        /// <summary>금속에 휘감기다(32150) — 저지·공격·방어·회복 불가.</summary>
        public bool W6WrappedInMetal =>
            Identity != null && Identity.Attachments.Any(a => a.Def != null && a.Def.Code == "32150" && !IsTextBlanked(a));   // 구간32 A2

        /// <summary>
        /// 결정8-8(2026-12-24) — 금속에 휘감기다는 기본 행동만이 아니라 공격·저지·방어·회복
        /// 라벨 능력까지 전부 막는다. 라벨 판정은 인쇄 특성(Attack/Thwart/Defense)과
        /// 본문 라벨((attack)/(thwart)/(defense)/(recover), 복합 표기 포함)으로 한다.
        /// 회복 라벨·특성이 있는 카드는 데이터에 없어 치료 이벤트 전체는 막지 않는다.
        /// </summary>
        public bool W6WrappedBlocksLabel(CardDef def)
        {
            if (!W6WrappedInMetal || def == null) return false;
            if (HasTrait(def, "Attack") || HasTrait(def, "Thwart") || HasTrait(def, "Defense")) return true;
            string t = (def.TextEn ?? "").ToLowerInvariant();
            return t.Contains("(attack") || t.Contains("/attack") ||
                   t.Contains("(thwart") || t.Contains("/thwart") ||
                   t.Contains("(defense") || t.Contains("/defense") ||
                   t.Contains("(recover") || t.Contains("/recover");
        }

        public bool W6WrappedBlocksOffer(ReactionOffer o)
        {
            if (!W6WrappedInMetal || o == null || o.IsForced) return false;
            CardDef def = o.Card != null ? o.Card.Def : (o.Code != null ? CardDatabase.Get(o.Code) : null);
            return W6WrappedBlocksLabel(def);
        }

        /// <summary>적응형 장갑(32096) — 빌런 최대 체력 +8. 단계 전환 승계 때도 쓴다.</summary>
        public int W6VillainHpBonus(Card v)
        {
            if (v == null) return 0;
            int n = 0;
            if (v.Attachments.Any(a => a.Def != null && a.Def.Code == "32096")) n += 8;
            return n;
        }

        /// <summary>하수인 장착물의 최대 체력 보정(32077 +5 · 32115 +2 · 32170 +4).</summary>
        public int W6MinionHpBonus(Card m)
        {
            if (m == null || m.Def == null) return 0;
            int n = 0;
            if (m.Attachments.Any(a => a.Def != null && a.Def.Code == "32077")) n += 5;
            if (m.Attachments.Any(a => a.Def != null && a.Def.Code == "32115")) n += 2;
            if (m.Attachments.Any(a => a.Def != null && a.Def.Code == "32170")) n += 4;
            return n;
        }

        /// <summary>
        /// 웨이브6 검수 B — 최대 체력을 주는 장착물(32077·32096·32115)이 플레이를 떠나면
        /// 그만큼 최대 체력을 되돌린다. 줄어든 최대 체력 이하로 남은 체력이 없으면 격파한다.
        /// </summary>
        public void W6OnHpAttachmentDiscarded(Card attachment, Card host)
        {
            if (attachment == null || attachment.Def == null || host == null) return;
            // 구간31 P2 — 32096은 빌런에게 붙었을 때만 최대 체력 +8이 적용됐으므로,
            //   하수인에게 붙어 있던 경우 버릴 때 최대 체력을 깎지 않는다.
            int bonus = attachment.Def.Code == "32077" ? 5
                : attachment.Def.Code == "32096" && (host == Villain || W97IsFixerRedirected(attachment)) ? 8
                : attachment.Def.Code == "32115" ? 2
                : attachment.Def.Code == "32170" ? 4 : 0;   // 구간32 E5 — 나노 센티넬 기술 +4 되돌리기
            if (bonus <= 0) return;
            host.MaxHp = Math.Max(1, host.MaxHp - bonus);
            Say($"{attachment.Name}: {host.Name}의 최대 체력이 {host.MaxHp}로 줄어듭니다.");
            if (GameEnded || host.Damage < host.MaxHp) return;
            if (host == Villain) VillainDefeated();
            else if (Minions.Contains(host)) DefeatMinion(host);
        }

        /// <summary>웨이브6 검수 B — 보복 1(32095 학습 AI · 32115 유닛 업그레이드).
        /// 구간30 E1 — 세이버투스 III(32062)의 인쇄 보복 1은 키워드 파싱값(Def.Retaliate)으로
        /// 이미 합산되므로 여기서 또 더하면 2가 된다.</summary>
        public int W6RetaliateBonus(Card c)
        {
            if (c == null || c.Def == null) return 0;
            int n = 0;
            // 구간31 P2 — 32095는 "빌런은 보복 1"이라 빌런에게 붙었을 때만(하수인에 붙으면 꺼짐, 결정 사안).
            if ((c == Villain || c.Attachments.Any(a => W97IsFixerRedirected(a))) && c.Attachments.Any(a => a.Def != null && a.Def.Code == "32095" && !IsTextBlanked(a))) n += 1;   // 구간52 P7
            if (c.Attachments.Any(a => a.Def != null && a.Def.Code == "32115" && !IsTextBlanked(a))) n += 1;
            return n;
        }

        /// <summary>웨이브6 검수 B — 관통 부여(32067 아다만티움 발톱 · 32094 건틀릿 빔).</summary>
        public bool W6AttackPiercing(Card attacker)
        {
            if (attacker == null) return false;
            // 구간52 P7 — 32094가 픽서에게 붙으면 픽서 공격이 관통을 얻는다.
            return attacker.Attachments.Any(a => a.Def != null &&
                ((a.Def.Code == "32067" && attacker == Villain) ||
                 (a.Def.Code == "32094" && (attacker == Villain || W97IsFixerRedirected(a)))) &&
                !IsTextBlanked(a));
        }

        /// <summary>웨이브6 검수 B — 원거리 부여(32094 건틀릿 빔).</summary>
        public bool W6AttackRanged(Card attacker)
        {
            if (attacker == null) return false;
            return attacker.Attachments.Any(a => a.Def != null && a.Def.Code == "32094" &&
                (attacker == Villain || W97IsFixerRedirected(a)) && !IsTextBlanked(a));   // 구간52 P7
        }

        /// <summary>웨이브6 검수 B — 제거 대상 지정(32107): 센티넬과 교전 중 히어로→일상 전환 불가.</summary>
        public bool W6TargetedBlocksFlip()
        {
            if (Form != Form.Hero || Identity == null) return false;
            if (!Identity.Attachments.Any(a => a.Def != null && a.Def.Code == "32107" && !IsTextBlanked(a))) return false;
            return Minions.Any(m => m.EngagedWith == Active && HasTrait(m, "Sentinel"));
        }

        /// <summary>웨이브6 검수 B — 가차없는 로봇들(32108): 센티넬과 교전 중 이 음모 저지 불가.</summary>
        public bool W6RelentlessBlocksThwart(Card scheme)
        {
            if (scheme == null || scheme.Def == null || scheme.Def.Code != "32108") return false;
            if (IsTextBlanked(scheme)) return false;
            return Minions.Any(m => m.EngagedWith == Active && HasTrait(m, "Sentinel"));
        }

        /// <summary>웨이브6 검수 B — 캐논볼(32091): 공격해 하수인을 격파하면 결과 피해 -1.</summary>
        public int W6AllyConseqReduction(Card ally, Card target)
        {
            if (ally == null || ally.Def == null || ally.Def.Code != "32091" || IsTextBlanked(ally)) return 0;
            if (target == null || target.Def == null || target.Def.Kind != CardType.Minion) return 0;
            return Minions.Contains(target) ? 0 : 1;
        }

        /// <summary>회복·저지·방어의 형태 제한과 별개로, 매그니토 카드가 주는 제한.</summary>
        public bool W6IdentityActionBlocked(string what)
        {
            if (!W6WrappedInMetal) return false;
            Say($"금속에 휘감기다: 아이덴티티는 {Josa.Eul(what)} 할 수 없습니다.");
            Ui.Sound(SoundKind.Deny);
            return true;
        }

        /// <summary>
        /// 부가 음모의 '방해 X[per_hero]' — 뮤턴트 제네시스 카드만.
        /// v3.15.9 — 시작 위협에 **더한다**(전에는 덮어썼다). 실제 계산은 `PutSideScheme` 의
        ///  `SideSchemeHinderThreat` 가 팩 구분 없이 한 번에 한다.
        /// </summary>
        public int W6SideSchemeThreat(Card c, int fallback)
        {
            if (!IsW6Box || c == null || c.Def == null) return fallback;
            if (c.Def.HinderPerHero > 0) return fallback + c.Def.HinderPerHero * PlayerCount;
            return fallback;
        }

        // ══════════════════════════════════════════════════════ 새 키워드

        /// <summary>악당(Villainous) — 하수인이 활성화할 때 부스트 카드 1장을 더 받는다.</summary>
        public bool W6IsVillainous(Card c)
        {
            if (c == null || c.Def == null) return false;
            return c.Def.Villainous;
        }

        /// <summary>
        /// 협동(Teamwork (트레이트)) — RRG p.43: 이 하수인이 등장해 교전한 뒤, 같은 트레이트의
        /// 다른 하수인이 플레이 영역에 있으면 <b>등장한 이 하수인</b>이 교전 중인 플레이어에게 활성화한다.
        /// (웨이브6 검수 C — 전에는 같은 트레이트의 협동 하수인 전원과 본인이 모두 활성화했다.)
        /// </summary>
        public void W6TeamworkAfterEnter(Card minion)
        {
            if (GameEnded || minion == null || minion.Def == null) return;
            string trait = minion.Def.TeamworkTrait;
            if (string.IsNullOrEmpty(trait)) return;
            if (!Minions.Contains(minion)) return;
            bool mate = Minions.Any(m => m != minion && m.Def != null && HasTrait(m, trait));
            if (!mate)
            {
                Say($"협동({trait}): 같은 특성의 다른 하수인이 없어 활성화하지 않습니다.");
                return;
            }
            PlayerState owner = minion.EngagedWith ?? Active;
            Say($"협동({trait}): {Josa.Iga(minion.Name)} 교전 중인 플레이어에게 활성화합니다.");
            using (As(owner)) MinionActivation(minion);
            Ui.Refresh();
        }

        /// <summary>형제단 부가 음모(32079) — [[뮤턴트 형제단]] 하수인은 신속을 얻는다.</summary>
        public bool W6BrotherhoodQuickstrike(Card m)
        {
            if (m == null || m.Def == null) return false;
            if (!HasTrait(m, "Brotherhood of Mutants")) return false;
            return SideSchemes.Any(s => s.Def != null && s.Def.Code == "32079" && !IsTextBlanked(s));
        }

        /// <summary>섬광선·기습 광선(32116) — 장착된 하수인이 공격해 피해를 준 캐릭터를 기절.
        /// 웨이브6 검수 B — 실제 호출처가 없어 W6AfterMinionAttackedResponse가 맡는다(이 함수는 호환용).</summary>
        public void W6OnMinionDamagedCharacter(Card minion, Card target, bool dealt)
        {
            if (GameEnded || minion == null || target == null || !dealt) return;
            if (minion.Attachments.Any(a => a.Def != null && a.Def.Code == "32116"))
            {
                Say("기절 광선: 피해를 준 캐릭터를 기절시킵니다.");
                AddStatus(target, Status.Stunned, "기절");
            }
        }

        // ══════════════════════════════════════════════════════ 세이버투스

        /// <summary>세이버투스가 활성화한 뒤 — 조우 덱 위 카드를 버려 부스트 아이콘만큼 회복.</summary>
        public void W6SabretoothAfterActivation(Card villain)
        {
            if (GameEnded || villain == null || !IsSabretoothScenario) return;
            // 웨이브6 검수 B — 누적 피해가 없어도 강제 반응이라 조우 덱 위 카드는 버린다(회복만 0).
            Card top;
            int icons = V192DiscardTopBoost(out top);   // 구간14 재검수 A
            if (top == null) return;
            Say($"세이버투스: {Josa.Eul(top.Name)} 버립니다. (부스트 아이콘 {icons})");
            if (icons > 0)
            {
                Heal(villain, icons);
                Say($"세이버투스의 피해를 {icons} 회복합니다. (남은 피해 {villain.Damage})");
            }
            Ui.Refresh();
        }

        /// <summary>
        /// 웨이브6 검수 B — 카드 효과로 빌런이 암약한다(32070 일상 · 32117 일상).
        /// 혼란 취소, 마스터 몰드 강제 난입(센티넬 소환·부스트 없음), 부스트 ★ 위협 배치 전 해결,
        /// 세이버투스 활성화 뒤 회복까지 빌런 단계 암약과 같은 순서로 처리한다.
        /// </summary>
        public void W6VillainSchemesByEffect(string source, int schBonus)
        {
            if (GameEnded || Villain == null) return;
            // 구간25 재검수 — 카드 효과 암약도 활성화다: 거미줄 결박(27006)·완전 동결(46007) 창을 연다.
            bool webCancelled = false;
            if (SmOfferWebBinding(Villain, out webCancelled) && webCancelled) return;
            if (W81FrozenSolidCancelsActivation(Villain)) { Ui.Refresh(); return; }
            // 구간43 근사 A1 — 템퍼스(45042): 이 경로의 카드 효과 암약도 취소할 수 있다.
            if (W82TempusCancelsVillainScheme()) { Ui.Refresh(); return; }
            if (Villain.Confused)
            {
                Villain.Status &= ~Status.Confused;
                Say($"{Josa.Iga(Villain.Name)} 혼란 상태라 암약하지 못합니다. (혼란 제거) ({source})");
                Ui.Animate(AnimKind.Status, Villain.Uid, "혼란!");
                Ui.Refresh();
                Ui.Pause(320);
                return;
            }
            W6BeforeVillainScheme();
            if (GameEnded || Villain == null) return;
            int skip = W6SkipBoostThisActivation ? 1 : 0;
            W6SkipBoostThisActivation = false;
            int icons = DrawBoostCards(Math.Max(0, 1 - skip), source, BoostKind.Scheme, VillainScheme + schBonus);
            ResolveBoostEffectsPreDamage();
            int threat = VillainScheme + schBonus + icons;
            threat = OfferEmergencyInterrupt(threat, Villain.Def.Ko);   // 비상사태 — 카드 효과 암약도 빌런 암약이다
            Say($"{Villain.Name} 암약 (암약 {VillainScheme + schBonus} + 부스트 {icons} = 위협 {threat}) ({source})");
            PlaceThreat(MainScheme, threat, source, activationThreat: true, sourceCharacter: Villain);   // 구간9 근사 — 크루 암약 리다이렉트용 출처
            ResolveBoostEffects(false);
            if (!GameEnded) W6SabretoothAfterActivation(Villain);
            Ui.Refresh();
        }

        /// <summary>웨이브6 검수 B — 부스트 카드를 빌런에게 장착한다(32067·32068·32095·32096).</summary>
        public void W6AttachBoostToVillain(Card boost)
        {
            if (boost == null || Villain == null) return;
            if (Villain.Attachments.Contains(boost)) return;
            if (W97TryRedirectTechAttach(boost)) return;   // 구간52 P7
            boost.Zone = Zone.Play;
            boost.FaceDown = false;
            boost.Host = Villain;
            Villain.Attachments.Add(boost);
            if (boost.Def.Code == "32096") Villain.MaxHp += 8;
            Say($"{boost.Name}(부스트): 빌런에게 장착합니다.");
            Ui.Refresh();
        }

        /// <summary>웨이브6 검수 B — 부스트 카드를 하수인에게 장착한다(32077 우월한 유전자 · 32115 유닛 업그레이드).</summary>
        public void W6AttachBoostToMinion(Card boost, bool sentinelOnly, bool tough, int hpBonus)
        {
            if (boost == null) return;
            var pool = Minions.Where(m => !sentinelOnly || HasTrait(m, "Sentinel")).ToList();
            if (pool.Count == 0) { Say($"{boost.Name}(부스트): 붙일 하수인이 없습니다."); return; }
            Card target = pool.Count == 1 ? pool[0] : PickCharacter(boost.Name + " (부스트) — 붙일 하수인", pool, true);
            if (target == null) target = pool[0];
            boost.Zone = Zone.Play;
            boost.FaceDown = false;
            boost.Host = target;
            target.Attachments.Add(boost);
            if (hpBonus > 0) target.MaxHp += hpBonus;
            if (tough) AddStatus(target, Status.Tough, "강인함");
            Say($"{boost.Name}(부스트): {target.Name}에게 장착합니다.");
            Ui.Refresh();
        }

        // ══════════════════════════════════════════════════════ 빌런 활성화 뒤 반응

        /// <summary>빌런(또는 맨션 어택 빌런)이 공격한 뒤의 강제 반응.</summary>
        public void W6AfterVillainAttackedResponse(Card villain, bool dealt)
        {
            if (GameEnded || villain == null || IsTextBlanked(villain)) return;
            string code = villain.Def.Code;
            // 매그니토 — 공격한 뒤 메인 음모에 자석 카운터 1개.
            if (IsMagnetoScenario && (code == "32138" || code == "32139" || code == "32140"))
            {
                W6PlaceMagnetCounter(1, "매그니토의 공격");
                return;
            }
            if (!IsMansionScenario) return;
            switch (code)
            {
                case "32121a":
                case "32121b":   // 아발란체 — 동료 하나 소진
                {
                    // 구간31 E1 — 부가 음모에 붙어 있는 켈리(Host != null)는 조종 동료가 아니다.
                    var allies = Active.Play.Where(c => c.Def != null && c.Def.Kind == CardType.Ally && !c.Exhausted && c.Host == null).ToList();
                    if (allies.Count == 1) { allies[0].Exhausted = true; Say($"아발란체: {Josa.Eul(allies[0].Name)} 소진합니다."); }
                    else if (allies.Count > 1)
                    {
                        Card pick = PickCharacter("아발란체 — 소진할 동료", allies, true);
                        if (pick != null) { pick.Exhausted = true; Say($"아발란체: {Josa.Eul(pick.Name)} 소진합니다."); }
                    }
                    break;
                }
                case "32122a":
                case "32122b":   // 블롭 — 공격해 피해를 준 캐릭터 기절(동료가 방어했으면 동료)
                {
                    // 웨이브6 확인 필요 2 — 단수 표기지만 피해를 입은 캐릭터 각자에게
                    //   적용되는 강제 반응으로 해석해, 이번 공격으로 피해를 입은 전원을 기절시킨다.
                    var victims = LastAttackDamagedCharacters
                        .Where(c => c != null && (Players.Any(p => p.Identity == c) || AllPlay.Contains(c)))
                        .Distinct().ToList();
                    if (victims.Count == 0 && LastAttackDamagedCharacter != null &&
                        (Players.Any(p => p.Identity == LastAttackDamagedCharacter) || AllPlay.Contains(LastAttackDamagedCharacter)))
                        victims.Add(LastAttackDamagedCharacter);
                    foreach (Card victim in victims)
                    {
                        AddStatus(victim, Status.Stunned, "기절");
                        Say($"블롭: 공격으로 피해를 입은 {Josa.Iga(victim.Name)} 기절합니다.");
                    }
                    break;
                }
                case "32123a":
                case "32123b":   // 파이로 — 덱 위 2장 버리고 인쇄 자원 아이콘만큼 간접 피해
                {
                    var gone = DiscardTopCards(2, "파이로");
                    int n = gone.Sum(c => W71ResourceIconCount(c));   // 웨이브7 확인 필요 5 — 도미노 [wild] 2배는 누구의 덱이든 적용
                    Say($"파이로: 버린 카드의 인쇄 자원 아이콘 {n}개 → 간접 피해 {n}");
                    if (n > 0) AssignDamage(n, "파이로");
                    break;
                }
                case "32124a":
                case "32124b":   // 토드 — 조종 캐릭터에게 피해를 줬으면 손에서 무작위 1장 버리기
                    // 웨이브6 검수 C — 동료가 방어해 피해를 입은 경우도 포함한다(dealt는 아이덴티티 피해만 본다).
                    if ((dealt || LastAttackDamagedCharacter != null) && Hand.Count > 0)
                    {
                        Card lost = Hand[Rng.Next(Hand.Count)];
                        DiscardFromHand(lost, "토드");
                        Say($"토드: 손에서 {Josa.QEul(lost.Name)} 무작위로 버립니다.");
                    }
                    break;
            }
        }

        /// <summary>하수인이 공격한 뒤의 강제 반응(형제단 등).
        /// 웨이브6 검수 B — 피해받은 캐릭터는 LastAttackDamagedCharacter로 본다(동료 방어 포함).
        /// dealt는 아이덴티티 피해 여부라 블롭·토드·기절 광선 판정에 쓰면 동료 방어를 놓친다.</summary>
        public void W6AfterMinionAttackedResponse(Card minion, bool dealt)
        {
            if (GameEnded || minion == null) return;
            string code = minion.Def.Code;
            Card hurt = LastAttackDamagedCharacter;
            // 구간31 — 본문이 무효면 하수인 자신의 강제 반응은 없지만, 장착물(32116·32103)은 별개로 발동한다.
            switch (IsTextBlanked(minion) ? "" : code)
            {
                case "32073":   // 아발란체 — 당신이 조종하는 캐릭터 하나를 소진(아이덴티티 포함)
                {
                    var chars = new List<Card>();
                    if (Identity != null && !Identity.Exhausted) chars.Add(Identity);
                    chars.AddRange(Active.Play.Where(c => c.Def != null && c.Def.Kind == CardType.Ally && !c.Exhausted && c.Host == null));   // 구간31 E1 — 붙어 있는 켈리 제외
                    if (chars.Count == 0) { Say("아발란체: 소진할 준비 상태 캐릭터가 없습니다."); break; }
                    Card pick = chars.Count == 1 ? chars[0] : PickCharacter("아발란체 — 소진할 캐릭터", chars, true);
                    if (pick != null) { pick.Exhausted = true; Say($"아발란체: {Josa.Eul(pick.Name)} 소진합니다."); }
                    break;
                }
                case "32074":   // 블롭 — 공격해 피해를 준 캐릭터를 기절
                {
                    // 웨이브6 확인 필요 2 — 빌런 블롭(32122)과 동일하게 피해 입은 전원 기절.
                    var victims = LastAttackDamagedCharacters
                        .Where(c => c != null && (Players.Any(p => p.Identity == c) || AllPlay.Contains(c)))
                        .Distinct().ToList();
                    if (victims.Count == 0 && hurt != null &&
                        (Players.Any(p => p.Identity == hurt) || AllPlay.Contains(hurt)))
                        victims.Add(hurt);
                    foreach (Card victim in victims)
                    {
                        Say($"블롭: 피해를 입은 {Josa.Iga(victim.Name)} 기절합니다.");
                        AddStatus(victim, Status.Stunned, "기절");
                    }
                    break;
                }
                case "32075":   // 파이로
                {
                    var gone = DiscardTopCards(2, "파이로");
                    int n = gone.Sum(c => W71ResourceIconCount(c));   // 웨이브7 확인 필요 5 — 도미노 [wild] 2배는 누구의 덱이든 적용
                    Say($"파이로: 버린 카드의 인쇄 자원 아이콘 {n}개 → 간접 피해 {n}");
                    if (n > 0) AssignDamage(n, "파이로");
                    break;
                }
                case "32076":   // 토드 — 공격해 당신이 조종하는 캐릭터에게 피해를 준 뒤 손 무작위 1장 버림
                    if (hurt != null && (hurt == Identity || (Active.Play.Contains(hurt) && hurt.Host == null)) && Hand.Count > 0)
                    {
                        Card lost = Hand[Rng.Next(Hand.Count)];
                        DiscardFromHand(lost, "토드");
                        Say($"토드: 손에서 {Josa.QEul(lost.Name)} 무작위로 버립니다.");
                    }
                    break;
            }
            if (GameEnded) return;
            // 기절 광선(32116) — 공격해 피해를 준 캐릭터를 기절
            if (hurt != null && (hurt == Identity || Active.Play.Contains(hurt)) &&
                minion.Attachments.Any(a => a.Def != null && a.Def.Code == "32116" && !IsTextBlanked(a)))
            {
                Say($"기절 광선: 피해를 입은 {Josa.Iga(hurt.Name)} 기절합니다.");
                AddStatus(hurt, Status.Stunned, "기절");
            }
            // 에너지 배리어(32103) — 장착된 하수인이 공격한 뒤 그 하수인에게 강인함
            if (Minions.Contains(minion) &&
                minion.Attachments.Any(a => a.Def != null && a.Def.Code == "32103" && !IsTextBlanked(a)))
            {
                Say("에너지 배리어: 공격한 하수인에게 강인함 상태 카드를 줍니다.");
                AddStatus(minion, Status.Tough, "강인함");
            }
        }

        // ══════════════════════════════════════════════════════ 매그니토

        /// <summary>매그니토에게 피해를 주기 전 상한·자기 방울을 적용한다.</summary>
        public int W6MagnetoDamageBefore(Card target, int amount)
        {
            if (!IsMagnetoScenario || target == null || Villain == null || target != Villain || amount <= 0) return amount;
            // 웨이브6 검수 C — 강인함이 먼저 피해를 막는다(RRG 피해 우선순위). 방울이 강인함을 대신 소모하지 않는다.
            if (target.Tough) return amount;
            // 웨이브6 검수 C — 자기 방울이 대신 받는 피해는 누적 피해가 아니므로 상한보다 먼저 적용한다.
            if (W6MagneticBubbleAbsorb(target, ref amount)) return amount;
            int cap = W6MagnetoDamageCap();
            if (target.Damage >= cap)
            {
                Say($"매그니토는 누적 피해 {cap}을 넘게 받을 수 없습니다 — 피해가 들어가지 않습니다.");
                return 0;
            }
            if (target.Damage + amount > cap)
            {
                Say($"매그니토 누적 피해 상한 {cap} — 피해 {amount} → {cap - target.Damage}만 들어갑니다.");
                amount = cap - target.Damage;
            }
            return amount;
        }

        /// <summary>매그니토의 투구·갑옷 — 혼란·기절을 막고, 육체적 한계는 침착을 없앤다.</summary>
        public bool W6StatusBlocked(Card target, Status st)
        {
            if (target == null || Villain == null || target != Villain) return false;
            if (st == Status.Confused && Villain.Attachments.Any(a => a.Def != null && a.Def.Code == "32147" && !IsTextBlanked(a)))   // 구간32 A2
            {
                Say("매그니토의 투구: 매그니토는 혼란될 수 없습니다.");
                return true;
            }
            if (st == Status.Stunned && Villain.Attachments.Any(a => a.Def != null && a.Def.Code == "32148" && !IsTextBlanked(a)))   // 구간32 A2
            {
                Say("매그니토의 갑옷: 매그니토는 기절할 수 없습니다.");
                return true;
            }
            // 웨이브6 검수 B — 짐승의 포악함(32068): 세이버투스는 완강을 얻는다.
            if ((st == Status.Stunned || st == Status.Confused) &&
                Villain.Attachments.Any(a => a.Def != null && a.Def.Code == "32068" && !IsTextBlanked(a)))
            {
                Say("짐승의 포악함: 세이버투스는 완강이라 기절·혼란 상태가 되지 않습니다.");
                return true;
            }
            return false;
        }

        public bool W6IsSteady(Card c)
        {
            if (c == null || c.Def == null) return false;
            // 웨이브6 검수 C — 육체적 한계(32145b)가 침착을 없애는 판정을 인쇄 침착보다 먼저 본다
            //   (전에는 Def.Steady에서 바로 true라 매그니토가 침착을 잃지 않았다).
            if (c == Villain && Villain != null && Villain.Attachments.Any(a => a.Def != null && a.Def.Code == "32145b" && !IsTextBlanked(a))) return false;
            if (c.Def.Steady) return true;
            if (W6MansionSteadyAura) return true;
            return false;
        }

        /// <summary>징벌형 부가 음모(394)가 아니라, 메인 음모 위협이 놓인 직후의 훅.</summary>
        public void W6AfterThreatPlaced(string source)
        {
            W6AfterThreatPlacedOnMain(0, source);
        }

        // ══════════════════════════════════════════════════════ 맨션 어택 보정

        /// <summary>메인 음모 2B '안뜰' — 각 캐릭터 공격 +1.</summary>
        public int W6MansionCharacterAtk(Card c)
        {
            if (!W6MansionAtkAura || c == null) return 0;
            return 1;
        }

        /// <summary>동료가 공격한 뒤의 반응 — 릭터(32089) · 붐붐(32090). 둘 다 선택 반응이다.</summary>
        public void W6AfterAllyAttackResponse(Card ally, Card target = null)
        {
            if (GameEnded || ally == null || ally.Def == null || IsTextBlanked(ally)) return;
            if (ally.Def.Code == "32089")
            {
                var p = new ChoicePrompt
                {
                    Title = ally.Name,
                    Message = "릭터가 공격했습니다. 반응으로 빌런과 당신과 교전 중인 하수인 각각에게 피해 1점을 줄까요?",
                    PreviewCode = "32089", CancelLabel = "넘어간다"
                };
                p.Add("반응 사용 — 각각 피해 1");
                if (Choose(p) != 0) return;
                Say("릭터: 빌런과 교전 중인 하수인 각각에게 피해 1점.");
                if (Villain != null && Enemies.Contains(Villain)) DealDamage(Villain, 1, false, ally.Name);
                foreach (Card m in Minions.Where(x => x.EngagedWith == Active).ToList())
                {
                    if (GameEnded) return;
                    DealDamage(m, 1, false, ally.Name);
                }
                return;
            }
            if (ally.Def.Code == "32090" && target != null && Enemies.Contains(target))
            {
                var p = new ChoicePrompt
                {
                    Title = ally.Name,
                    Message = $"붐붐이 {Josa.Eul(target.Name)} 공격했습니다. 반응으로 그 적에게 폭탄 카운터 1개를 놓을까요?",
                    PreviewCode = "32090", CancelLabel = "넘어간다"
                };
                p.Add("반응 사용 — 폭탄 카운터 1개");
                if (Choose(p) != 0) return;
                // 구간31 A5 — 적의 일반 Counters와 섞지 않고 전용 필드에 쌓는다(표시는 스냅샷·토큰이 합산).
                target.BombCounters += 1;
                Say($"붐붐: {target.Name}에게 폭탄 카운터 1개 (총 {target.BombCounters}개). 플레이어 단계 끝에 카운터마다 피해 2점.");
                Ui.Refresh();
            }
        }

        /// <summary>붐붐(32090) — 플레이어 단계 끝: 폭탄 카운터를 모두 제거하고 카운터마다 그 적에게 피해 2점.</summary>
        public void W6BoomBoomEndOfPlayerPhase()
        {
            if (GameEnded) return;
            foreach (Card e in Enemies.Where(x => x != null && x.BombCounters > 0).ToList())
            {
                int n = e.BombCounters;
                e.BombCounters = 0;
                Say($"붐붐: {e.Name}의 폭탄 카운터 {n}개를 제거해 피해 {2 * n}점.");
                DealDamage(e, 2 * n, false, "붐붐");
                if (GameEnded) return;
            }
        }

        /// <summary>동료들에게 경고하다(32099) — 당신의 턴이 끝난 뒤 뒷면으로 무관용 작전 아래에 놓는다.</summary>
        public void W6WarnTheOthersAfterTurn(PlayerState owner)
        {
            if (GameEnded || owner == null) return;
            var cards = owner.Play.Where(c => c.Def != null && c.Def.Code == "32099").ToList();
            if (cards.Count == 0) return;
            Card ozt = W6OperationZeroTolerance;
            if (ozt == null || !SideSchemes.Contains(ozt))
            {
                Say("동료들에게 경고하다: '무관용 작전'이 플레이에 없어 그대로 남습니다.");
                return;
            }
            foreach (Card card in cards)   // 2026-12-15 의무 감사 — 2장이면 둘 다 이동
            {
                owner.Play.Remove(card);
                card.Zone = Zone.SetAside;
                card.FaceDown = true;
                ozt.Counters += 1;
                Say($"동료들에게 경고하다: 턴이 끝나 뒷면으로 '무관용 작전' 아래에 놓입니다. ({ozt.Counters}/{PlayerCount + 3})");
            }
            W6CheckOperationZeroTolerance();
            Ui.Refresh();
        }

        // 구간31 A2 — 손에 들어온 뒤 강제 반응을 이미 해결한 카드(Uid). 손을 떠나면 지운다.
        private readonly HashSet<string> _w6ShapeshifterHandSeen = new HashSet<string>();
        private bool _w6ShapeshifterFlushing;

        /// <summary>구간31 A2 — 탐색·되돌리기 등 드로우 아닌 경로로 손에 들어온 32082·32083도
        /// 다음 선택 창 직전(Choose)·드로우 시점에 강제 반응을 해결한다.</summary>
        public void W6FlushShapeshifterHandTriggers()
        {
            if (_w6ShapeshifterFlushing || GameEnded || Players == null || Players.Count == 0) return;
            // 손을 떠난 카드는 기록을 지워 다시 들어오면 또 발동하게 한다.
            var inHands = new HashSet<string>(Players.SelectMany(p => p.Hand).Select(c => c.Uid));
            _w6ShapeshifterHandSeen.RemoveWhere(uid => !inHands.Contains(uid));
            _w6ShapeshifterFlushing = true;
            try
            {
                foreach (PlayerState owner in Players.ToList())
                {
                    foreach (Card card in owner.Hand.ToList())
                    {
                        if (GameEnded) return;
                        if (card.Def == null || (card.Def.Code != "32082" && card.Def.Code != "32083")) continue;
                        if (!_w6ShapeshifterHandSeen.Add(card.Uid)) continue;
                        using (As(owner)) W6ShapeshifterEnteredHand(card);
                    }
                }
            }
            finally { _w6ShapeshifterFlushing = false; }
        }

        public void W6ForgetShapeshifterHand(Card card)
        {
            if (card != null) _w6ShapeshifterHandSeen.Remove(card.Uid);
        }

        /// <summary>
        /// 잠입(32082) · 변신자의 기습(32083) — 이 카드가 손에 들어온 뒤의 강제 반응.
        /// </summary>
        public void W6ShapeshifterEnteredHand(Card card)
        {
            if (GameEnded || card == null || card.Def == null) return;
            if (card.Def.Code == "32082")
            {
                // 구간31 E1 — 부가 음모에 붙어 있는 켈리(Host != null)는 조종 동료가 아니라 버릴 수 없다.
                var pool = Active.Play.Where(c => c.Def != null && !c.Def.Permanent && c.Host == null &&
                    (c.Def.Kind == CardType.Ally || c.Def.Kind == CardType.Support)).ToList(); // 영속 제외
                if (pool.Count == 0) { Say("잠입: 버릴 동료나 서포트가 없습니다."); return; }
                Card pick = pool.Count == 1 ? pool[0] : PickCharacter("잠입 — 버릴 동료나 서포트", pool, true);
                if (pick == null) pick = pool[0];
                Say($"잠입: {Josa.QEul(pick.Name)} 버립니다.");
                DiscardFromPlay(pick, "잠입");
                Ui.Refresh();
                return;
            }
            if (card.Def.Code == "32083")
            {
                Card mystique = Minions.FirstOrDefault(m => m.Def != null && m.Def.Code == "32080");
                if (mystique != null)
                {
                    Say("변신자의 기습: 미스티크가 당신에게 활성화합니다.");
                    MinionAttack(mystique, false, false);
                    return;
                }
                Say("변신자의 기습: 미스티크를 찾아 공개합니다.");
                W6RevealFromEncounter("32080", "변신자의 기습");
            }
        }
        // ══════════════════════════════════════════════════════ 님로드 · 매그니토 장비 (웨이브6 검수 C)

        private int _w6NimrodPhaseKey = -1;
        private int _w6NimrodDamageThisPhase;

        /// <summary>님로드(32166) — 각 단계마다 피해를 3점보다 많이 받을 수 없다. 실제로 입은 피해만 센다.</summary>
        public int W6NimrodDamageCap(Card target, int amount)
        {
            if (target == null || target.Def == null || target.Def.Code != "32166" || amount <= 0) return amount;
            if (IsTextBlanked(target)) return amount;
            int key = Round * 10 + (int)Phase;
            if (key != _w6NimrodPhaseKey) { _w6NimrodPhaseKey = key; _w6NimrodDamageThisPhase = 0; }
            int room = Math.Max(0, 3 - _w6NimrodDamageThisPhase);
            if (amount > room)
            {
                Say($"님로드: 이번 단계 피해 상한 3 — 피해 {amount} → {room}만 들어갑니다.");
                amount = room;
            }
            _w6NimrodDamageThisPhase += amount;
            return amount;
        }

        /// <summary>
        /// 매그니토의 투구(32147)·갑옷(32148) — 히어로 반응: 히어로가 매그니토에게 기본 공격을 한 뒤
        /// [energy][mental][physical] 자원을 소비해 이 카드를 버릴 수 있다.
        /// </summary>
        public void W6AfterHeroBasicAttackOnMagneto(Card target)
        {
            if (GameEnded || target == null || Villain == null || target != Villain || Form != Form.Hero) return;
            var gear = Villain.Attachments.Where(a => a.Def != null &&
                (a.Def.Code == "32147" || a.Def.Code == "32148") && !IsTextBlanked(a)).ToList();
            foreach (Card g in gear)
            {
                if (GameEnded) break;
                var p = new ChoicePrompt
                {
                    Title = g.Name,
                    Message = "기본 공격을 했습니다. [energy] [mental] [physical] 자원을 소비해 이 카드를 버릴까요?",
                    PreviewCode = g.Def.Code,
                    CancelLabel = "넘어간다"
                };
                p.Add("버린다 — 에너지·정신·육체 자원 각 1개 소비");
                if (Choose(p) != 0) continue;
                var req = new PaymentRequest
                {
                    Title = g.Name, CardKo = g.Def.Ko, Message = "[energy] [mental] [physical] 자원을 소비하세요.",
                    Card = g.Def, Cost = 3, RequireMix = "emp", CancelLabel = "취소"
                };
                req.Options.AddRange(BuildPaymentOptions(null));
                PaymentResult pay = Ui.Pay(req);
                if (pay == null || pay.Cancelled || !PaymentMeets(req, pay)) continue;
                ApplyPayment(pay, 3);
                DiscardFromPlay(g, g.Name);
                Say($"{Josa.Eul(g.Name)} 버렸습니다.");
            }
        }

    }
}
