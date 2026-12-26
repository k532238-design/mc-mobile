using System;
using System.Collections.Generic;
using System.Linq;

namespace MarvelChampionsPC.Engine
{
    /// <summary>
    /// v3.16.14 (Wave 9-3) — 구간 (c) 카드 효과 본체.
    /// 등록은 Cards/Handlers/Wave93Handlers.cs, 시나리오 상태는 Wave93.cs.
    /// 선택 반응은 선택 창, 쇄도는 뒷면 조우 카드(Surge), 본문 무효·2인 조종자·
    /// 격파 출처(LastSchemeDefeatCredit)를 지킨다.
    /// </summary>
    public sealed partial class Game
    {
        // ────────────────────────────────────────── 장착

        /// <summary>장착 대상 지정. 붙였으면 true, false면 기본 경로(빌런 장착).</summary>
        public bool W93Attach(Card attachment)
        {
            if (attachment == null || attachment.Def == null) return false;
            string code = attachment.Def.Code;
            switch (code)
            {
                // M.O.D.O.K. 장착 6종 — 빌런에게.
                case "50114": case "50115": case "50116":
                case "50117": case "50118": case "50119":
                    if (Villain == null) return false;
                    W93AttachTo(attachment, Villain);
                    if (code == "50119") W93ReverseEngineering(attachment);
                    return true;
                // 시티즌 V의 검 — 장착하고 그가 당신에게 활성화.
                case "50132":
                    if (Villain == null) return false;
                    W93AttachTo(attachment, Villain);
                    Say("시티즌 V의 검: 시티즌 V가 당신에게 활성화합니다.");
                    VillainActivation();
                    return true;
                // 고체 음파 구조물 — 송버드, 없으면 빌런.
                case "50144":
                {
                    Card host = Minions.FirstOrDefault(m => W93Code(m, "50143")) ?? Villain;
                    if (host == null) return false;
                    W93AttachTo(attachment, host);
                    return true;
                }
                // 손짚고 돌기 — 블랙 위도우, 없으면 빌런.
                case "50149":
                {
                    Card host = Minions.FirstOrDefault(m => W93Code(m, "50148")) ?? Villain;
                    if (host == null) return false;
                    W93AttachTo(attachment, host);
                    return true;
                }
                // 블래스터 — MACH-IV, 없으면 공격력이 가장 높은 적.
                case "50157":
                {
                    Card host = Minions.FirstOrDefault(m => W93Code(m, "50156"));
                    if (host == null)
                    {
                        var enemies = Enemies.ToList();
                        if (enemies.Count == 0) return false;
                        int best = enemies.Max(e => e == Villain ? VillainAtk : e.Def.Atk + W93MinionAtkBonus(e));
                        var ties = enemies.Where(e => (e == Villain ? VillainAtk : e.Def.Atk + W93MinionAtkBonus(e)) == best).ToList();
                        host = ties.Count == 1 ? ties[0]
                            : PickCharacter("블래스터 — 장착할 적(공격력 최고)", ties);
                        if (host == null) return false;
                    }
                    W93AttachTo(attachment, host);
                    return true;
                }
                // 열추적 미사일 — MACH-IV, 없으면 빌런. 미사일 카운터 4개.
                case "50158":
                {
                    Card host = Minions.FirstOrDefault(m => W93Code(m, "50156")) ?? Villain;
                    if (host == null) return false;
                    attachment.Counters = 4;
                    W93AttachTo(attachment, host);
                    return true;
                }
                // 단단한 음파 속박 · 방사선 피폭 — 당신의 아이덴티티에.
                case "50145": case "50153":
                    if (Identity == null) return false;
                    W93AttachTo(attachment, Identity);
                    return true;
            }
            return false;
        }

        private void W93AttachTo(Card attachment, Card host)
        {
            attachment.Zone = Zone.Play;
            attachment.Host = host;
            host.Attachments.Add(attachment);
            Say($"{Josa.Iga(attachment.Name)} {host.Name}에게 장착됩니다.");
            Ui.Animate(AnimKind.Attach, host.Uid, attachment.Def.Code);
            Ui.Sound(SoundKind.PlayCard);
            Ui.Refresh();
        }

        /// <summary>역공학 공개될 때 — 조종하는 업그레이드 1장, 없으면 덱 맨 위를 아래에 넣는다.</summary>
        private void W93ReverseEngineering(Card attachment)
        {
            var upgrades = Play.Where(c => c.Def != null && !c.Def.Permanent && c.Def.Kind == CardType.Upgrade).ToList(); // 영속 제외
            Card under;
            if (upgrades.Count > 0)
            {
                under = upgrades.Count == 1 ? upgrades[0]
                    : PickCharacter("역공학 — 아래에 넣어 둘 업그레이드", upgrades);
                if (under == null) return;
                Play.Remove(under);
                Say($"역공학: {Josa.QEul(under.Name)} 아래에 넣어 둡니다. (인쇄 비용 {under.Def.Cost}만큼 암약·공격 증가)");
            }
            else
            {
                if (Deck.Count == 0 && !RefillPlayerDeckIfEmpty()) return;
                if (Deck.Count == 0) return;
                under = Deck[0];
                Deck.RemoveAt(0);
                Say($"역공학: 덱 맨 위 {Josa.QEul(under.Name)} 아래에 넣어 둡니다. (인쇄 비용 {under.Def.Cost}만큼 암약·공격 증가)");
            }
            under.Owner = Active;
            under.Zone = Zone.SetAside;
            under.Host = attachment;
            attachment.Attachments.Add(under);
            Ui.Refresh();
        }

        // ────────────────────────────────────────── 하수인 등장 · 격파

        public void W93MinionEnter(Card minion, bool isRevealed = true)
        {
            if (minion == null || GameEnded) return;
            W93AdaptoidEntered(minion, isRevealed);
            // 구간49 A1 — 간수 능력은 '공개될 때'다. 놓기로 들어오면 발동하지 않는다.
            if (isRevealed && W93Code(minion, "50120") && !IsTextBlanked(minion))
            {
                // A.I.M. 간수: 남은 체력이 가장 적은 구출됨 동료를 공격.
                var rescued = W93RescuedAlliesInPlay()
                    .Where(a => a.MaxHp - a.Damage > 0).ToList();
                if (rescued.Count == 0)
                {
                    if (W93HoldingCell != null)
                    {
                        W93HoldingCell.Counters += 1;
                        Say($"A.I.M. 간수: 구출된 동료가 없어 구금실에 잠금 카운터 1개를 놓습니다. (총 {W93HoldingCell.Counters}개)");
                    }
                    else Say("A.I.M. 간수: 구출된 동료도 구금실도 없습니다.");
                    return;
                }
                int least = rescued.Min(a => a.MaxHp - a.Damage);
                var ties = rescued.Where(a => a.MaxHp - a.Damage == least).ToList();
                Card target = ties.Count == 1 ? ties[0]
                    : PickCharacter("A.I.M. 간수 — 공격할 구출된 동료", ties, true);
                if (target == null) return;
                int atk = minion.Def.Atk + W93MinionAtkBonus(minion);
                Say($"A.I.M. 간수: {Josa.Eul(target.Name)} 공격합니다. (공격력 {atk})");
                // 구간49 A1 — '공격한다'는 방어 창·공격 트리거가 있는 실제 적 공격이다
                // (도약 발차기 50096의 동료 대상 공격과 같은 경로). 부스트 카드는
                // 원문에 없으므로 받지 않는다. 인질 동료도 대상이 될 수 있다(P3).
                AttackPlayer(atk, false, false, "A.I.M. 간수", true, minion, target);
            }
        }

        public void W93MinionDefeated(Card minion)
        {
            if (minion == null || GameEnded) return;
            // 지원대에 있던 하수인이 격파되면 지원대를 비운다.
            if (W93SupportMinion == minion)
            {
                if (W93Support != null) W93Support.Attachments.Remove(minion);
                W93SupportMinion = null;
            }
            if (IsTextBlanked(minion)) return;
            if (W93Code(minion, "50113"))
            {
                // 어댑토이드 격파될 때: 환경에서 다목적 카운터 1개 제거.
                // 구간49 P2 — 구금실의 잠금 카운터는 종류가 정의된 카운터라
                // 다목적 카운터가 아니다(AoS 룰북 ALL-PURPOSE COUNTERS). 제외한다.
                var envs = AllPlay.Where(c => c.Def != null
                    && c.Def.Kind == CardType.Environment
                    && !W93CodeIn(c, "50105a", "50106a", "50107a", "50108a")
                    && (c.Counters > 0 || W91AllPurposeCount(c) > 0)).ToList();
                if (envs.Count == 0)
                {
                    Say("어댑토이드: 다목적 카운터가 있는 환경이 없습니다.");
                    return;
                }
                Card pick = envs.Count == 1 ? envs[0]
                    : PickCharacter("어댑토이드 — 카운터를 제거할 환경", envs, true);
                if (pick == null) return;
                if (W91AllPurposeCount(pick) > 0)
                {
                    W91RemoveAllPurpose(pick, 1);
                    Say($"어댑토이드: {pick.Name}에서 다목적 카운터 1개를 제거합니다. (남은 {W91AllPurposeCount(pick)}개)");
                }
                else
                {
                    pick.Counters--;
                    Say($"어댑토이드: {pick.Name}에서 다목적 카운터 1개를 제거합니다. (남은 {pick.Counters}개)");
                }
            }
            else if (W93Code(minion, "50133"))
            {
                Say("졸트: 격파될 때 메인 음모에 위협 3을 놓습니다.");
                PlaceThreat(MainScheme, 3, "졸트");
            }
        }

        // ────────────────────────────────────────── 부가 음모

        public void W93SideSchemeEnter(Card scheme)
        {
            if (scheme == null || GameEnded || IsTextBlanked(scheme)) return;
            switch (scheme.Def.Code)
            {
                case "50121":
                {
                    // 인질극: 구출됨 동료 1장을 앞면으로 장착(조종자 없음).
                    var rescued = W93RescuedAlliesInPlay()
                        .Where(a => a.Host == null).ToList();
                    if (rescued.Count == 0)
                    {
                        Say("인질극: 장착할 구출된 동료가 없습니다.");
                        return;
                    }
                    Card pick = rescued.Count == 1 ? rescued[0]
                        : PickCharacter("인질극 — 장착할 구출된 동료", rescued, true);
                    if (pick == null) return;
                    // 대기 3번 — 구출된 동료가 인질극에 장착되는 것도 이탈이라 유괴가 먼저다.
                    if (AllyLeavesPlay(pick, "인질극 장착")) break;
                    foreach (PlayerState p in Players) p.Play.Remove(pick);
                    pick.Host = scheme;
                    scheme.Attachments.Add(pick);
                    Say($"인질극: {Josa.Eul(pick.Name)} 앞면으로 장착합니다. 어느 플레이어의 조종도 받지 않습니다.");
                    break;
                }
                case "50127":
                {
                    int n = W93VictoryAimMinions;
                    scheme.Counters += n;
                    Say($"외교 면책: 승리 영역의 [[A.I.M.]] 하수인 {n}명 → 가속 토큰 {n}개를 놓습니다.");
                    break;
                }
                case "50135":
                case "50136":
                    W93EngageSwap(scheme.Name);
                    break;
                case "50150":
                {
                    int n = CardsInPlay().Count(c => c != null && c.Def != null
                        && HasTrait(c, "Preparation"));
                    if (n > 0)
                    {
                        scheme.Threat += n;
                        Say($"레드 룸의 자부심: 플레이에 있는 [[준비]] 카드 {n}장 → 추가 위협 {n} (위협 {scheme.Threat})");
                    }
                    break;
                }
            }
            Ui.Refresh();
        }

        /// <summary>각 플레이어는 시계 방향 플레이어와 교전 중인 각 하수인과 교전한다.</summary>
        public void W93EngageSwap(string sourceName)
        {
            var living = Players.Where(p => !p.Defeated).ToList();
            if (living.Count < 2)
            {
                Say($"{sourceName}: 플레이어가 한 명이라 교전이 바뀌지 않습니다.");
                return;
            }
            // 동시 처리 — 현재 교전 상태를 스냅샷으로 뜬다.
            var snapshot = Minions
                .Where(m => m.EngagedWith != null && !W93IsSupportMinion(m))
                .Select(m => new KeyValuePair<Card, PlayerState>(m, m.EngagedWith))
                .ToList();
            // 큰 변경 1 — 동시 교전 교체라 대입을 연기 구간으로 감싸 전부
            // 바꾼 뒤 교전 반응(바트록·짜릿한 사랑·신속 등)을 해결한다.
            using (DeferEngagementHook())
            {
                foreach (var pair in snapshot)
                {
                    int i = living.IndexOf(pair.Value);
                    if (i < 0) continue;
                    // 시계 방향 플레이어와 교전 중이던 하수인은 그 반대쪽 플레이어와 교전한다.
                    PlayerState next = living[(i + living.Count - 1) % living.Count];
                    Say($"{sourceName}: {Josa.Iga(pair.Key.Name)} {Josa.Wa(next.Label)} 교전합니다.");
                    pair.Key.EngagedWith = next;
                }
            }
            Ui.Refresh();
        }

        public void W93SideSchemeDefeated(Card scheme)
        {
            if (scheme == null || GameEnded) return;
            if (!W93Code(scheme, "50121")) return;
            Card ally = scheme.Attachments.FirstOrDefault(c => W93IsRescuedAlly(c));
            if (ally == null) return;
            scheme.Attachments.Remove(ally);
            ally.Host = null;
            PlayerState credit = LastSchemeDefeatCredit ?? Active;
            ally.Owner = credit;
            ally.Zone = Zone.Play;
            if (!credit.Play.Contains(ally)) credit.Play.Add(ally);
            Say($"인질극 격파: 격파한 {credit.Label}가 {Josa.Eul(ally.Name)} 조종합니다.");
            Ui.Refresh();
        }

        // ────────────────────────────────────────── 배반

        public void W93Treachery(Card treachery)
        {
            if (treachery == null || GameEnded) return;
            switch (treachery.Def.Code)
            {
                case "50123":
                {
                    // "살아 있다!": 각 플레이어는 어댑토이드를 찾아 공개.
                    foreach (PlayerState p in PlayersInPlayerOrder())
                    {
                        if (p.Defeated || GameEnded) continue;
                        using (As(p))
                        {
                            Card m = W93FindInEncounter(c => W93Code(c, "50113"));
                            if (m != null)
                            {
                                Say($"\"살아 있다!\": {p.Label}가 어댑토이드를 찾아 공개합니다.");
                                PutMinion(m);
                            }
                            else
                            {
                                Say($"\"살아 있다!\": {p.Label}는 이 방식으로 하수인과 교전하지 않아 뒷면 조우 카드 1장을 받습니다.");
                                Surge("\"살아 있다!\"");
                            }
                        }
                    }
                    Shuffle(EncounterDeck);
                    break;
                }
                case "50124":
                    if (Form == Form.AlterEgo)
                    {
                        Say("사이오닉 폭발: 혼란 상태가 됩니다. M.O.D.O.K.이 암약합니다.");
                        AddStatus(Identity, Status.Confused, "혼란");
                        if (Villain != null && !GameEnded)
                        {
                            int icons = DrawBoostCards(1, "M.O.D.O.K. 암약", BoostKind.Scheme, VillainScheme, Villain);
                            ResolveBoostEffectsPreDamage();
                            int threat = VillainScheme + icons;
                            threat = OfferEmergencyInterrupt(threat, "M.O.D.O.K.");   // 비상사태 — 카드 효과 암약도 제안한다
                            Say($"M.O.D.O.K. 암약 (암약 {VillainScheme} + 부스트 {icons} = 위협 {threat})");
                            PlaceThreat(MainScheme, threat, "M.O.D.O.K. 암약", activationThreat: true);
                            ResolveBoostEffects(false);
                            W93AfterVillainActivation();
                        }
                    }
                    else
                    {
                        int x = Villain != null ? VillainScheme : 0;
                        Say($"사이오닉 폭발: 간접 피해 {x}점을 받습니다. 이 방식으로 피해를 받은 각 캐릭터는 혼란 상태가 됩니다.");
                        var before = W93FriendlyDamageSnapshot();
                        if (x > 0) AssignDamage(x, "사이오닉 폭발");
                        foreach (Card ch in W93FriendlyCharacters())
                            if (before.TryGetValue(ch, out int dmg) && ch.Damage > dmg
                                && W93FriendlyInPlay(ch))
                                AddStatus(ch, Status.Confused, "혼란");
                    }
                    break;
                case "50128":
                {
                    int n = W93VictoryAimMinions;
                    Say($"외교 제재: 승리 영역의 [[A.I.M.]] 하수인 {n}명 → 손에서 카드 {n}장을 버립니다.");
                    W93DiscardFromHand(n, "외교 제재"); // 인쇄 쇄도는 공용 공개 경로가 처리(구간50 E6)
                    break;
                }
                case "50137":
                {
                    var pool = VictoryDisplay.Where(c => c != null && c.Def != null
                        && c.Def.Kind == CardType.Minion && HasTrait(c, "Thunderbolt")).ToList();
                    if (pool.Count == 0)
                    {
                        Say("쓰러져도 끝이 아니다: 승리 영역에 [[썬더볼트]] 하수인이 없어 쇄도를 얻습니다.");
                        Surge("쓰러져도 끝이 아니다");
                    }
                    else
                    {
                        Card minion = pool[Rng.Next(pool.Count)];
                        VictoryDisplay.Remove(minion);
                        ResetCard(minion);
                        Say($"쓰러져도 끝이 아니다: 승리 영역에서 {Josa.Eul(minion.Name)} 골라 공개합니다.");
                        PutMinion(minion);
                        if (Minions.Contains(minion))
                        {
                            int dmg = Math.Max(0, minion.MaxHp - 5);
                            minion.Damage = dmg;
                            Say($"{minion.Name}의 남은 체력이 5가 되도록 피해 {dmg}점을 놓습니다.");
                        }
                        else Surge("쓰러져도 끝이 아니다");
                    }
                    treachery.Zone = Zone.Removed;
                    Say("쓰러져도 끝이 아니다: 이 카드를 게임에서 제거합니다.");
                    break;
                }
                case "50138":
                {
                    var pool = Minions.Where(m => W93IsThunderbolt(m) && m.EngagedWith != Active).ToList();
                    Card chosen = null;
                    if (pool.Count > 0)
                    {
                        int least = pool.Min(m => m.Damage);
                        var ties = pool.Where(m => m.Damage == least).ToList();
                        chosen = ties.Count == 1 ? ties[0]
                            : PickCharacter("교대 투입 — 피해가 가장 적은 썬더볼트 하수인", ties);
                    }
                    bool activated = false;
                    if (chosen != null)
                    {
                        if (W93IsSupportMinion(chosen)) W93EngageFromSupport(chosen, Active);
                        else W93Engage(chosen, Active);
                        Say($"교대 투입: {Josa.Wa(chosen.Name)} 교전합니다. 그 하수인이 당신에게 활성화합니다.");
                        // 활성화 자체는 이뤄진 것으로 본다 — 기절·혼란으로 공격/암약이
                        // 대체돼도 시티즌 V까지 넘어가지 않는다(사용자 결정).
                        activated = true;
                        W93ActivateMinion(chosen);
                    }
                    if (!activated && Villain != null && !GameEnded)
                    {
                        Say("교대 투입: 활성화한 하수인이 없어 시티즌 V가 당신에게 활성화합니다.");
                        VillainActivation();
                    }
                    break;
                }
                case "50141": W93FindAndActivate("50139", "중력 끌어당기기"); break;
                case "50142":
                    if (Form == Form.AlterEgo)
                    {
                        var pool = Play.Where(c => c.Def != null && !c.Def.Permanent
                            && (c.Def.Kind == CardType.Ally || c.Def.Kind == CardType.Support)).ToList(); // 영속 제외
                        if (pool.Count == 0)
                        {
                            Say("심리 조작: 버릴 동료·서포트가 없어 쇄도를 얻습니다.");
                            Surge("심리 조작");
                        }
                        else
                        {
                            Card pick = pool.Count == 1 ? pool[0]
                                : PickCharacter("심리 조작 — 버릴 동료 또는 서포트", pool, true);
                            if (pick != null)
                            {
                                Say($"심리 조작: {Josa.QEul(pick.Name)} 버립니다.");
                                DiscardFromPlay(pick, "심리 조작");
                            }
                        }
                    }
                    else
                    {
                        var chars = W93FriendlyCharacters(); // 구간50 P2 — 전 플레이어 우호적 캐릭터
                        if (chars.Count == 0) break;
                        int least = chars.Min(c => c.MaxHp - c.Damage);
                        var ties = chars.Where(c => c.MaxHp - c.Damage == least).ToList();
                        Card target = ties.Count == 1 ? ties[0]
                            : PickCharacter("심리 조작 — 피해를 줄 아군 캐릭터", ties, true);
                        if (target != null)
                        {
                            Say($"심리 조작: {target.Name}에게 피해 {HeroAtk}점 (히어로 공격력)");
                            DealDamage(target, HeroAtk, false, "심리 조작");
                        }
                    }
                    break;
                case "50147": W93FindAndActivate("50143", "단단한 음파"); break;
                case "50151": W93FindAndActivate("50148", "창백한 작은 거미"); break;
                case "50155": W93FindAndActivate("50152", "원자의 힘"); break;
                case "50160": W93FindAndActivate("50156", "초음속"); break;
                case "50163": W93FindAndActivate("50161", "도약하는 바트록"); break;
                case "50164":
                    W93EngageSwap("장애물 코스"); // 인쇄 쇄도는 공용 공개 경로가 처리(구간50 E6)
                    break;
            }
            Ui.Refresh();
        }

        private List<Card> W93FriendlyCharacters()
        {
            var list = new List<Card>();
            foreach (PlayerState p in PlayersInPlayerOrder())
            {
                if (p.Defeated) continue;
                if (p.Identity != null) list.Add(p.Identity);
                list.AddRange(p.Play.Where(c => c.Def != null && c.Def.Kind == CardType.Ally));
            }
            return list;
        }

        private Dictionary<Card, int> W93FriendlyDamageSnapshot()
        {
            var map = new Dictionary<Card, int>();
            foreach (Card c in W93FriendlyCharacters()) map[c] = c.Damage;
            return map;
        }

        private bool W93FriendlyInPlay(Card c) =>
            c != null && (Players.Any(p => p.Identity == c) || AllPlay.Contains(c));

        // ────────────────────────────────────────── 의무 · 발동

        /// <summary>무고한 행인들(50134) — 플레이 영역에 놓고 행인 카운터 4개.</summary>
        public bool W93ResolveObligation(Card c)
        {
            if (!W93Code(c, "50134")) return false;
            c.Zone = Zone.Play;
            c.Counters = 4;
            c.Owner = Active;
            Play.Add(c);
            Say("의무 카드 '무고한 행인들'이 플레이 영역에 놓입니다. (행인 카운터 4개)");
            Ui.Refresh();
            return true;
        }

        /// <summary>구금실 히어로 행동 · 졸트 히어로 행동.</summary>
        public void W93Activate(Card card)
        {
            if (card == null || GameEnded) return;
            if (W93CodeIn(card, "50105a", "50106a", "50107a", "50108a"))
            {
                if (Form != Form.Hero)
                {
                    Say("구금실: 히어로 형태에서만 발동할 수 있습니다.");
                    Ui.Sound(SoundKind.Deny);
                    return;
                }
                if (card != W93HoldingCell || card.Counters <= 0)
                {
                    Say("구금실: 제거할 잠금 카운터가 없습니다.");
                    Ui.Sound(SoundKind.Deny);
                    return;
                }
                string mix = card.Def.Code == "50105a" ? "ee"
                    : card.Def.Code == "50106a" ? "mm"
                    : card.Def.Code == "50107a" ? "w" : "pp";
                string mixKo = mix == "ee" ? "[energy] [energy]"
                    : mix == "mm" ? "[mental] [mental]"
                    : mix == "w" ? "[wild]" : "[physical] [physical]";
                var prompt = new ChoicePrompt
                {
                    Title = "구금실",
                    Message = $"{mixKo} 자원 또는 아무 종류 자원 3개를 소비해 잠금 카운터 1개를 제거합니다. (남은 {card.Counters}개)",
                    PreviewCode = card.Def.Code,
                    CancelLabel = "취소",
                };
                prompt.Add($"{mixKo} 자원을 소비한다");
                prompt.Add("아무 종류 자원 3개를 소비한다");
                int pick = Choose(prompt);
                bool paid = pick == 0 ? W93SpendMix(mix, "구금실", card.Def.Code)
                    : pick == 1 && SmPayResource(3, "구금실");
                if (!paid) return;
                W93RemoveLockCounters(card, 1, "구금실");
                return;
            }
            if (W93Code(card, "50133"))
            {
                if (Form != Form.Hero)
                {
                    Say("졸트: 히어로 형태에서만 발동할 수 있습니다.");
                    Ui.Sound(SoundKind.Deny);
                    return;
                }
                if (Identity == null || Identity.Exhausted)
                {
                    Say("졸트: 히어로가 이미 소진되었습니다.");
                    Ui.Sound(SoundKind.Deny);
                    return;
                }
                if (!Minions.Contains(card)) return;
                Identity.Exhausted = true;
                card.Counters++;
                Say($"졸트: 히어로를 소진해 설득 카운터 1개를 놓습니다. (총 {card.Counters}개)");
                if (card.Counters >= 3 && !W65PsionicShieldSave(card))   // 항목10 — 제거 대신 치료
                {
                    Minions.Remove(card);
                    foreach (Card a in card.Attachments.ToList()) DiscardFromPlay(a);
                    card.Attachments.Clear();
                    card.EngagedWith = null;
                    ResetCard(card);
                    card.Zone = Zone.Removed;
                    Say("졸트: 설득 카운터가 3개 이상이 되어 게임에서 제거됩니다. (격파된 것이 아닙니다)");
                }
                Ui.Refresh();
            }
        }

        // ────────────────────────────────────────── 부스트 ★

        public void W93Boost(Card boost, bool attackDealtDamage)
        {
            if (boost == null || boost.Def == null || GameEnded) return;
            Card enemy = BoostActivatingEnemy ?? Villain;
            switch (boost.Def.Code)
            {
                case "50113":
                    // 이 활성화 뒤에 어댑토이드를 조우 덱에 섞는다.
                    if (enemy != null && W93Code(enemy, "50113") && Minions.Contains(enemy) && !W65PsionicShieldSave(enemy))   // 항목10 — 섞기 대신 치료
                    {
                        Minions.Remove(enemy);
                        foreach (Card a in enemy.Attachments.ToList()) DiscardFromPlay(a);
                        enemy.Attachments.Clear();
                        enemy.EngagedWith = null;
                        ResetCard(enemy);
                        enemy.Zone = Zone.EncounterDeck;
                        EncounterDeck.Add(enemy);
                        Shuffle(EncounterDeck);
                        Say("어댑토이드(부스트): 이 활성화 뒤에 어댑토이드를 조우 덱에 섞습니다.");
                    }
                    break;
                case "50117":
                    if (enemy != null && Enemies.Contains(enemy)
                        && !enemy.Attachments.Any(a => W93Code(a, "50117")))
                    {
                        boost.Zone = Zone.Play;
                        boost.Host = enemy;
                        enemy.Attachments.Add(boost);
                        Say($"사이오닉 역장(부스트): 활성화한 {enemy.Name}에게 장착합니다.");
                    }
                    break;
                case "50118":
                    Say("사이오닉 마체테(부스트): 이 활성화가 공격이면 그 공격은 관통을 얻습니다.");
                    break;
                case "50122":
                case "50147":
                    Say($"{boost.Name}(부스트): 활성화한 적에게 추가 부스트 카드 1장을 줍니다.");
                    break;
                case "50128":
                    Say("외교 제재(부스트): 승리 영역의 [[A.I.M.]] 하수인 수만큼 부스트 아이콘이 늘어납니다.");
                    break;
                case "50140":
                    Say("하늘의 지배자(부스트): 활성화한 적이 [[비행]]이면 추가 부스트 카드 1장을 줍니다.");
                    break;
                case "50141":
                {
                    var chars = W93FriendlyCharacters()
                        .Where(c => (c == Identity || c.Owner == Active) && !c.Exhausted).ToList();
                    if (chars.Count == 0)
                    {
                        Say("중력 끌어당기기(부스트): 소진할 수 있는 캐릭터가 없습니다.");
                        break;
                    }
                    Card pick = chars.Count == 1 ? chars[0]
                        : PickCharacter("중력 끌어당기기(부스트) — 소진할 캐릭터", chars, true);
                    if (pick != null)
                    {
                        pick.Exhausted = true;
                        Say($"중력 끌어당기기(부스트): {Josa.Eul(pick.Name)} 소진합니다.");
                    }
                    break;
                }
                case "50145":
                    if (Identity != null && Identity.Stunned)
                        Say("단단한 음파 속박(부스트): 이미 기절 상태라 활성화한 적에게 추가 부스트 카드 1장을 줍니다.");
                    else
                    {
                        Say("단단한 음파 속박(부스트): 기절 상태가 됩니다.");
                        AddStatus(Identity, Status.Stunned, "기절");
                    }
                    break;
                case "50151":
                    if (Identity != null && Identity.Confused)
                    {
                        Say("창백한 작은 거미(부스트): 이미 혼란 상태라 메인 음모에 위협 1을 놓습니다.");
                        PlaceThreat(MainScheme, 1, "창백한 작은 거미 (부스트)");
                    }
                    else
                    {
                        Say("창백한 작은 거미(부스트): 혼란 상태가 됩니다.");
                        AddStatus(Identity, Status.Confused, "혼란");
                    }
                    break;
                case "50155":
                    Say("원자의 힘(부스트): 간접 피해 2점을 받습니다.");
                    AssignDamage(2, "원자의 힘 (부스트)");
                    break;
                case "50160":
                    Say("초음속(부스트): 이 활성화가 공격이면 그 공격은 압살과 원거리를 얻습니다.");
                    break;
                case "50163":
                    Say("도약하는 바트록(부스트): 손에서 카드 1장을 버립니다.");
                    W93DiscardFromHand(1, "도약하는 바트록 (부스트)");
                    break;
                case "50164":
                {
                    var pool = Minions.Where(m => m.EngagedWith != Active
                        && !W93IsSupportMinion(m)).ToList();
                    if (pool.Count == 0)
                    {
                        Say("장애물 코스(부스트): 교전할 다른 하수인이 없습니다.");
                        break;
                    }
                    Card pick = pool.Count == 1 ? pool[0]
                        : PickCharacter("장애물 코스(부스트) — 교전할 하수인", pool, true);
                    if (pick != null)
                    {
                        Say($"장애물 코스(부스트): {Josa.Wa(pick.Name)} 교전합니다.");
                        W93Engage(pick, Active);
                    }
                    break;
                }
            }
            Ui.Refresh();
        }
    }
}
