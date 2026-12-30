using System;
using System.Collections.Generic;
using System.Linq;

namespace MarvelChampionsPC.Engine
{
    /// <summary>
    /// Wave 10 구간 B — 시빌 워 등록 찬성파 카드별 효과 본체.
    /// 등록은 Cards/Handlers/Wave102Handlers.cs, 공용 상태·훅은 Wave102.cs.
    /// 협동 모드: 적 리더 = 빌런, "적 팀"의 선택은 엄격한 규칙(적에게 유리하게),
    /// "당신의 리더"는 없어 대체 문구가 있으면 그쪽을 해결한다.
    /// </summary>
    public sealed partial class Game
    {
        /// <summary>과잉 진압(56090) ★부스트 — 이 활성화 뒤 적 리더가 당신의 리더를 공격한다.</summary>
        public bool W102PendingLeaderAttack;

        // ────────────────────────────────────────── 리더·메인 음모 공개

        /// <summary>리더 II/IV 공개될 때 — 각 플레이어에게 조우 카드 1장, 이번 단계 피해 불가.</summary>
        public void W102LeaderRevealed(Card villain)
        {
            if (villain == null || IsTextBlanked(villain)) return;
            if (!(W102Code(villain, "56060") || W102Code(villain, "56062") ||
                  W102Code(villain, "56093") || W102Code(villain, "56095"))) return;
            W102LeaderDamageImmuneThisPhase = true;
            W102LeaderDamageImmuneStamp = W71PhaseStamp;
            Say($"{villain.Name} 공개: 각 플레이어에게 조우 카드 1장을 나눠줍니다. {Josa.Eun(villain.Name)} 이번 단계 동안 피해를 받지 않습니다.");
            foreach (PlayerState p in LivingPlayersFromFirst())
            {
                Card top = TopEncounter();
                if (top == null) break;
                EncounterDeck.Remove(top);
                W102GiveFacedown(top, p, villain.Name);
            }
            Ui.Refresh();
        }

        public void W102MainSchemeRevealed(Card scheme)
        {
            if (scheme == null || IsTextBlanked(scheme)) return;
            switch (scheme.Def.Code)
            {
                case "56096b": // S.H.I.E.L.D. 신병들 — 하수인 1[per_hero]명 찾아 각 플레이어에게 뒷면으로
                    W102SearchDealFacedown(c => c.Def.Kind == CardType.Minion, "S.H.I.E.L.D. 신병들");
                    break;
                case "56123b": // 이니셔티브 — 부가 음모 1[per_hero]장 찾아 각 플레이어에게 뒷면으로
                    W102SearchDealFacedown(c => c.Def.Kind == CardType.SideScheme, "이니셔티브", includeDiscard: true);
                    break;
            }
            Ui.Refresh();
        }

        /// <summary>조우 덱에서 조건 카드 1[per_hero]장을 찾아 각 플레이어에게 뒷면 조우 카드로 나눠준다.
        /// 구간56 E3 — 이니셔티브(56123b)는 원문이 조우 덱과 버린 카드 더미를 모두 찾는다.</summary>
        private void W102SearchDealFacedown(Func<Card, bool> pred, string source, bool includeDiscard = false)
        {
            foreach (PlayerState p in LivingPlayersFromFirst())
            {
                Card found = EncounterDeck.FirstOrDefault(c => c != null && c.Def != null && pred(c))
                    ?? (includeDiscard
                        ? EncounterDiscard.FirstOrDefault(c => c != null && c.Def != null && pred(c))
                        : null);
                if (found == null)
                {
                    Say($"{source}: 조우 덱에서 나눠줄 카드를 찾지 못했습니다.");
                    break;
                }
                EncounterDeck.Remove(found);
                EncounterDiscard.Remove(found);
                W102GiveFacedown(found, p, source);
            }
            Shuffle(EncounterDeck);
        }

        // ────────────────────────────────────────── 장착

        public bool W102Attach(Card attachment)
        {
            if (attachment == null || attachment.Def == null) return false;
            string code = attachment.Def.Code;
            switch (code)
            {
                case "56065": case "56066": case "56067": case "56068": case "56069":
                case "56099": case "56100":
                    // 아이언맨/캡틴 마블에게 장착(협동에서는 적 리더 자리).
                    AttachToVillain(attachment);
                    if ((code == "56067" || code == "56068") && Villain != null && !IsTextBlanked(attachment))
                    {
                        Say($"{attachment.Name}: {Villain.Name}에게 강인함 상태 카드를 줍니다.");
                        AddStatus(Villain, Status.Tough, attachment.Name);
                    }
                    return true;
                case "56098": // 에너지 채널 — 영속, 캡틴 마블에게 장착
                    attachment.Zone = Zone.Play;
                    attachment.Host = Villain;
                    attachment.Counters = 0;
                    if (Villain != null && !Villain.Attachments.Contains(attachment))
                        Villain.Attachments.Add(attachment);
                    Say("에너지 채널이 캡틴 마블에게 장착됩니다. (영속)");
                    Ui.Refresh();
                    return true;
                case "56080": // 징집 — 하수인이 버려질 때까지 버리고 그 하수인을 공개해 장착
                {
                    Card minion = DiscardEncounterUntil(
                        c => c.Def.Kind == CardType.Minion, "징집");
                    if (minion == null)
                    {
                        Say("징집: 조우 덱에서 하수인을 찾지 못해 징집을 버립니다.");
                        ResetCard(attachment);
                        ToEncounterDiscard(attachment);
                        Ui.Refresh();
                        return true;
                    }
                    W102RevealFound(minion, "징집");
                    if (Minions.Contains(minion))
                    {
                        attachment.Zone = Zone.Play;
                        attachment.Host = minion;
                        minion.Attachments.Add(attachment);
                        // 잔존 근사 11 — 56080 +2는 MaxHp 게터 동적 보정
                        Say($"징집이 '{minion.Name}'에게 장착됩니다. (체력 +2, [[어벤져]] 특성)");
                    }
                    else
                    {
                        Say("징집: 공개한 하수인이 플레이에 들어오지 않아 징집을 버립니다.");
                        ResetCard(attachment);
                        ToEncounterDiscard(attachment);
                    }
                    Ui.Refresh();
                    return true;
                }
                case "56084": // 라이프 모델 디코이 — 하수인이나 적 리더에게(캐릭터당 최대 1장)
                {
                    var hosts = new List<Card>();
                    if (Villain != null && !Villain.Attachments.Any(a => W102Code(a, "56084")))
                        hosts.Add(Villain);
                    hosts.AddRange(Minions.Where(m => !m.Attachments.Any(a => W102Code(a, "56084"))));
                    if (hosts.Count == 0)
                    {
                        Say("라이프 모델 디코이: 장착할 캐릭터가 없어 버립니다.");
                        ResetCard(attachment);
                        ToEncounterDiscard(attachment);
                        Ui.Refresh();
                        return true;
                    }
                    // 적 팀이 장착한다 — 엄격한 규칙으로 적 리더를 우선한다.
                    Card host = hosts[0];
                    attachment.Zone = Zone.Play;
                    attachment.Host = host;
                    host.Attachments.Add(attachment);
                    Say($"라이프 모델 디코이가 '{host.Name}'에게 장착됩니다. (확고)");
                    Ui.Refresh();
                    return true;
                }
                case "56118": // 팔라딘의 권총 — 팔라딘, 그렇지 않다면 적 리더
                {
                    Card paladin = Minions.FirstOrDefault(m => W102Code(m, "56117"));
                    Card host = paladin ?? Villain;
                    if (host == null) return false;
                    attachment.Zone = Zone.Play;
                    attachment.Host = host;
                    host.Attachments.Add(attachment);
                    Say($"팔라딘의 권총이 '{host.Name}'에게 장착됩니다. (공격력 +2)");
                    Ui.Refresh();
                    return true;
                }
                case "56131": // 첨단 슈트 — 당신의 아이언맨 리더에게(협동 근사: 아이덴티티)
                {
                    Card host = W102OwnLeader ?? Identity;
                    attachment.Zone = Zone.Play;
                    attachment.Host = host;
                    attachment.Owner = Active;
                    host.Attachments.Add(attachment);
                    Say("첨단 슈트가 장착됩니다. [[테크]] 장착물로 취급합니다." +
                        (W102OwnLeader == null ? " (협동 모드 근사: 아이덴티티에게 장착)" : ""));
                    Ui.Refresh();
                    return true;
                }
                case "56135": // 알파 플라이트 대원 — 동료에게 장착
                {
                    var allies = Play.Where(c => c.Def != null && c.Def.Kind == CardType.Ally).ToList();
                    if (allies.Count == 0) return false;
                    Card ally = allies.Count == 1 ? allies[0]
                        : PickCharacter("알파 플라이트 대원 — 장착할 동료", allies, true) ?? allies[0];
                    attachment.Zone = Zone.Play;
                    attachment.Host = ally;
                    attachment.Owner = Active;
                    ally.Attachments.Add(attachment);
                    Say($"알파 플라이트 대원이 '{ally.Name}'에게 장착됩니다.");
                    Ui.Refresh();
                    return true;
                }
            }
            return false;
        }

        // ────────────────────────────────────────── 기본 공격 뒤 반응

        /// <summary>
        /// 히어로/동료 기본 공격 뒤 — 에너지 채널 강제 반응과
        /// 아이언맨·캡틴 마블 장착물 히어로 반응(자원 내고 버리기).
        /// </summary>
        /// <summary>구간56 A4 — 에너지 채널 강제 반응은 기본 공격만이 아니라
        /// 리더/히어로/동료의 모든 공격 뒤에 발동한다(공용 공격 경로에서 호출).</summary>
        public void W102AfterAnyAttack(Card attacker, Card target)
        {
            if (GameEnded || attacker == null || target == null || target != Villain) return;
            if (W102IsCaptainMarvelLeader(Villain) && W102EnergyChannel != null)
                W102PlaceEnergyCounters(1, "에너지 채널", attacker);
        }

        public void W102AfterBasicAttack(Card attacker, Card target)
        {
            if (GameEnded || attacker == null || target == null || target != Villain) return;
            // 에너지 채널은 W102AfterAnyAttack(공용 공격 경로)에서 처리한다 — 중복 방지.
            if (GameEnded) return;
            // 히어로 반응은 기본 공격을 한 히어로 본인만.
            PlayerState p = Players.FirstOrDefault(x => x.Identity == attacker);
            if (p == null || p.Form != Form.Hero) return;
            using (As(p))
            {
                foreach (Card att in Villain.Attachments.ToList())
                {
                    if (GameEnded) return;
                    if (IsTextBlanked(att)) continue;   // 본문 무효면 히어로 반응 없음
                    string mix = null;
                    string label = null;
                    switch (att.Def.Code)
                    {
                        case "56065": case "56066": mix = "ep"; label = "[energy] [physical] 자원"; break;
                        case "56067": case "56068": mix = "mp"; label = "[mental] [physical] 자원"; break;
                        case "56099": mix = "same3"; label = "같은 종류의 자원 3개"; break;
                        default: continue;
                    }
                    // 구간55 A8 — 낼 자원이 없으면 반응 자체를 제시하지 않는다
                    // (질문 뒤 지불 실패로 아무 일 없는 창을 띄우지 않는다).
                    var payOpts = BuildPaymentOptions(null);
                    bool canPay = mix == "same3"
                        ? PaymentRules.Satisfied("eee", payOpts) ||
                          PaymentRules.Satisfied("mmm", payOpts) ||
                          PaymentRules.Satisfied("ppp", payOpts)
                        : PaymentRules.Satisfied(mix, payOpts);
                    if (!canPay) continue;
                    if (!W102Ask(att.Name,
                            $"히어로 반응: 기본 공격 뒤 {label}을 소비해 이 카드를 버리겠습니까?",
                            att.Def.Code, "자원을 내고 버린다")) continue;
                    bool paid;
                    if (mix == "same3")
                    {
                        var prompt = new ChoicePrompt
                        {
                            Title = att.Name, Message = "소비할 자원의 종류를 고르세요.",
                            PreviewCode = att.Def.Code, CancelLabel = "취소", PlayerIndex = ActiveIndex,
                        };
                        prompt.Add("[energy] 에너지 3개");
                        prompt.Add("[mental] 정신 3개");
                        prompt.Add("[physical] 육체 3개");
                        int pick = Choose(prompt);
                        paid = pick >= 0 && pick <= 2 &&
                               W93SpendMix(pick == 0 ? "eee" : pick == 1 ? "mmm" : "ppp", att.Name, att.Def.Code);
                    }
                    else paid = W93SpendMix(mix, att.Name, att.Def.Code);
                    if (paid) W102DiscardAttachment(att, att.Name);
                }
            }
            Ui.Refresh();
        }

        /// <summary>도발 대응(56133) 강제 난입 — 적 리더 공격을 아군 리더에게 돌린다(협동 근사: 공격 무효).</summary>
        public bool W102TryProvokedResponse(Card attacker)
        {
            if (GameEnded || attacker == null || attacker != Villain) return false;
            Card upgrade = AllPlay.FirstOrDefault(c => W102Code(c, "56133") && !IsTextBlanked(c));
            if (upgrade == null) return false;
            PlayerState owner = upgrade.Owner ?? Active;
            owner.Play.Remove(upgrade);
            Play.Remove(upgrade);
            ResetCard(upgrade);
            owner.Discard.Add(upgrade);
            upgrade.Zone = Zone.Discard;
            if (W102OwnLeader != null)
            {
                Say("도발 대응: 적 리더가 당신 대신 당신의 캡틴 마블 리더를 공격합니다. (피해 최대 3)");
                // 아군 리더 피해는 공격력 수치로 근사한다(부스트 제외, 최대 3).
                DealDamage(W102OwnLeader, Math.Min(3, VillainAtk), false, "도발 대응");
            }
            else
            {
                Say("도발 대응: 적 리더의 공격이 당신의 캡틴 마블 리더에게 향합니다. (협동 모드 근사: 공격이 당신에게 닿지 않습니다)");
            }
            Ui.Refresh();
            return true;
        }

        // ────────────────────────────────────────── 하수인 등장

        public void W102MinionRevealed(Card minion)
        {
            if (minion == null || IsTextBlanked(minion)) return;
            switch (minion.Def.Code)
            {
                case "56073": // 옐로재킷 — 적 리더 강인함
                    if (Villain != null) AddStatus(Villain, Status.Tough, "옐로재킷");
                    break;
                case "56074": // 와스프 — 메인 음모 위협 1
                    PlaceThreat(MainScheme, 1, "와스프");
                    break;
                case "56075": // U.S. 에이전트 — 아이덴티티 피해 1
                    DealDamage(Identity, 1, false, "U.S. 에이전트");
                    break;
                case "56078": // 닥 샘슨 — 혼란, 이미 혼란이면 위협 2
                    if (!Identity.Confused && !Identity.PendingConfuse)
                        AddStatus(Identity, Status.Confused, "닥 샘슨");
                    else
                    {
                        Say("닥 샘슨: 이미 혼란 상태라 메인 음모에 위협 2개를 놓습니다.");
                        PlaceThreat(MainScheme, 2, "닥 샘슨");
                    }
                    break;
                case "56079": // 헬캣 — 기절, 이미 기절이면 간접 피해 2
                    if (!Identity.Stunned && !Identity.PendingStun)
                        AddStatus(Identity, Status.Stunned, "헬캣");
                    else
                    {
                        Say("헬캣: 이미 기절 상태라 간접 피해 2점을 받습니다.");
                        AssignDamage(2, "헬캣");
                    }
                    break;
                case "56083": // 마리아 힐 — 라이프 모델 디코이 찾아 장착
                {
                    Card decoy = W102FindEncounter(c => W102Code(c, "56084"));
                    if (decoy == null)
                    {
                        Say("마리아 힐: 조우 덱과 버린 카드 더미에서 라이프 모델 디코이를 찾지 못했습니다.");
                        break;
                    }
                    Shuffle(EncounterDeck);
                    decoy.Zone = Zone.Play;
                    decoy.Host = minion;
                    minion.Attachments.Add(decoy);
                    Say("마리아 힐: 라이프 모델 디코이를 찾아 마리아 힐에게 장착합니다.");
                    break;
                }
                case "56087": // 베놈 — 당신의 리더를 공격, 그렇지 않다면 당신에게 활성화
                    if (W102OwnLeader != null)
                    {
                        Say("베놈: 당신의 리더를 공격합니다. (관통)");
                        DealDamage(W102OwnLeader, minion.Def.Atk, false, "베놈");
                    }
                    else
                    {
                        Say("베놈: 당신의 리더가 없어 당신에게 활성화합니다.");
                        MinionActivation(minion);
                    }
                    break;
                case "56088": // 불스아이 — 당신의 리더 장착물, 그렇지 않다면 업그레이드 버리기
                    W102DiscardUpgrade("불스아이", enemyChooses: false);
                    break;
                case "56109": // S.H.I.E.L.D. 병사 — 버린 더미 가장 위 [[S.H.I.E.L.D.]] 하수인 등장
                {
                    Card found = EncounterDiscard.LastOrDefault(c => c != null && c.Def != null &&
                        c.Def.Kind == CardType.Minion && HasTrait(c, "S.H.I.E.L.D."));
                    if (found == null)
                    {
                        Say("S.H.I.E.L.D. 병사: 조우 버린 카드 더미에 [[S.H.I.E.L.D.]] 하수인이 없습니다.");
                        break;
                    }
                    EncounterDiscard.Remove(found);
                    Say($"S.H.I.E.L.D. 병사: 버린 카드 더미 가장 위의 {Josa.QEul(found.Name)} 당신과 교전한 상태로 플레이에 놓습니다.");
                    PutMinion(found, false);
                    break;
                }
                case "56112": // 콜린 윙 — 동료 버리기([[미등록]]이면 적 팀이 정함)
                    W102DiscardAlly("콜린 윙", W102IsUnregistered(Active));
                    break;
                case "56113": // 샹치 — 업그레이드 버리기([[미등록]]이면 적 팀이 정함)
                    W102DiscardUpgrade("샹치", W102IsUnregistered(Active));
                    break;
                case "56117": // 팔라딘 — 손에서 1장 버리기([[미등록]]이면 무작위)
                    W102DiscardFromHand("팔라딘", W102IsUnregistered(Active));
                    break;
            }
            Ui.Refresh();
        }

        /// <summary>조종하는 동료 1명 버리기. 적 팀이 정하면 비용이 가장 높은 쪽(엄격한 규칙).</summary>
        public bool W102DiscardAlly(string source, bool enemyChooses)
        {
            var allies = Play.Where(c => c.Def != null && c.Def.Kind == CardType.Ally && !c.Def.Permanent).ToList();
            if (allies.Count == 0)
            {
                Say($"{source}: 버릴 동료가 없습니다.");
                return false;
            }
            Card pick = enemyChooses
                ? allies.OrderByDescending(c => c.Def.Cost).First()
                : allies.Count == 1 ? allies[0]
                : PickCharacter(source + " — 버릴 동료", allies, true) ?? allies[0];
            Say($"{source}: 동료 {Josa.QEul(pick.Name)} 버립니다." + (enemyChooses ? " (적 팀이 정함)" : ""));
            DiscardFromPlay(pick, source);
            return true;
        }

        /// <summary>조종하는 업그레이드 1장 버리기.</summary>
        public bool W102DiscardUpgrade(string source, bool enemyChooses)
        {
            var upgrades = Play.Where(c => c.Def != null && c.Def.Kind == CardType.Upgrade && !c.Def.Permanent)
                .Concat(Identity != null
                    ? Identity.Attachments.Where(c => c.Def != null && c.Def.Kind == CardType.Upgrade && !c.Def.Permanent)
                    : Enumerable.Empty<Card>()).ToList();
            if (upgrades.Count == 0)
            {
                Say($"{source}: 버릴 업그레이드가 없습니다.");
                return false;
            }
            Card pick = enemyChooses
                ? upgrades.OrderByDescending(c => c.Def.Cost).First()
                : upgrades.Count == 1 ? upgrades[0]
                : PickCharacter(source + " — 버릴 업그레이드", upgrades, true) ?? upgrades[0];
            Say($"{source}: 업그레이드 {Josa.QEul(pick.Name)} 버립니다." + (enemyChooses ? " (적 팀이 정함)" : ""));
            DiscardFromPlay(pick, source);
            return true;
        }

        /// <summary>손에서 카드 1장 버리고 그 카드를 돌려준다.</summary>
        public Card W102DiscardFromHand(string source, bool random)
        {
            if (Hand.Count == 0)
            {
                Say($"{source}: 손에 버릴 카드가 없습니다.");
                return null;
            }
            Card pick = random ? Hand[Rng.Next(Hand.Count)]
                : Hand.Count == 1 ? Hand[0]
                : PickCharacter(source + " — 버릴 카드", Hand.ToList(), true) ?? Hand[0];
            Say($"{source}: 손에서 {Josa.QEul(pick.Name)} 버립니다." + (random ? " (무작위)" : ""));
            DiscardFromHand(pick, source);
            return pick;
        }

        // ────────────────────────────────────────── 부가 음모 등장/격파

        public void W102SideSchemeRevealed(Card scheme)
        {
            if (scheme == null || IsTextBlanked(scheme)) return;
            if (W102Code(scheme, "56077"))
            {
                // 지구 최강의 히어로들 — 이미 플레이에 있는 [[어벤져]] 하수인에게 강인함 키워드 공유.
                foreach (Card m in Minions.ToList())
                {
                    if (!m.Tough && W102AvengerKeywordShare(m, x => x.Def.ToughOnEntry))
                    {
                        Say($"지구 최강의 히어로들: {Josa.QEun(m.Name)} 강인함 키워드를 얻어 강인함 상태 카드를 받습니다.");
                        AddStatus(m, Status.Tough, "지구 최강의 히어로들");
                    }
                }
            }
            if (W102Code(scheme, "56120"))
                W102AfterUnregisteredGranted(scheme);
            Ui.Refresh();
        }

        public void W102SideSchemeDefeated(Card scheme)
        {
            if (scheme == null || scheme.Def == null) return;
            PlayerState credit = LastSchemeDefeatCredit ?? CurrentDefeatCredit() ?? Active;
            switch (scheme.Def.Code)
            {
                case "56072": // 스타크 타워 — 아이언맨 장착물 찾아 공개
                    W102RevealIronManAttachment("스타크 타워");
                    break;
                case "56082": // 50개 주 이니셔티브 — 버린 더미 [[어벤져]] 하수인 섞어 넣기
                {
                    var avengers = EncounterDiscard
                        .Where(c => c != null && c.Def != null && c.Def.Kind == CardType.Minion &&
                                    HasTrait(c, "Avenger")).ToList();
                    foreach (Card m in avengers)
                    {
                        EncounterDiscard.Remove(m);
                        ResetCard(m);
                        m.Zone = Zone.EncounterDeck;
                        EncounterDeck.Add(m);
                    }
                    if (avengers.Count > 0)
                    {
                        Shuffle(EncounterDeck);
                        Say($"50개 주 이니셔티브: 조우 버린 카드 더미의 [[어벤져]] 하수인 {avengers.Count}명을 조우 덱에 섞어 넣습니다.");
                    }
                    else Say("50개 주 이니셔티브: 조우 버린 카드 더미에 [[어벤져]] 하수인이 없습니다.");
                    break;
                }
                case "56086": // S.H.I.E.L.D. 헬리캐리어 — 격파한 플레이어의 캐릭터·교전 하수인에게 피해 1
                {
                    Say($"S.H.I.E.L.D. 헬리캐리어: {Josa.Iga(credit.Label)} 조종하는 각 캐릭터와 교전 중인 각 하수인에게 피해 1점을 줍니다.");
                    var targets = new List<Card>();
                    if (credit.Identity != null) targets.Add(credit.Identity);
                    targets.AddRange(credit.Play.Where(c => c.Def != null && c.Def.Kind == CardType.Ally));
                    targets.AddRange(Minions.Where(m => m.EngagedWith == credit));
                    foreach (Card t in targets)
                    {
                        if (GameEnded) break;
                        DealDamage(t, 1, false, "S.H.I.E.L.D. 헬리캐리어");
                    }
                    break;
                }
                case "56104": // 알파 플라이트 스테이션 — 에너지 카운터 3개
                    W102PlaceEnergyCounters(3, "알파 플라이트 스테이션");
                    break;
                case "56108": // 체포 명령 — 가장 위 [[S.H.I.E.L.D.]] 하수인을 격파한 플레이어에게 뒷면으로
                {
                    Card found = EncounterDiscard.LastOrDefault(c => c != null && c.Def != null &&
                        c.Def.Kind == CardType.Minion && HasTrait(c, "S.H.I.E.L.D."));
                    if (found == null)
                    {
                        Say("체포 명령: 조우 버린 카드 더미에 [[S.H.I.E.L.D.]] 하수인이 없습니다.");
                        break;
                    }
                    EncounterDiscard.Remove(found);
                    W102GiveFacedown(found, credit, "체포 명령");
                    break;
                }
                case "56116": // 용병 히어로 — 미등록 초인 찾아 격파한 플레이어에게 뒷면으로
                {
                    Card found = W102FindEncounter(c => W102Code(c, "56106") || W102Code(c, "56114"));
                    if (found == null)
                    {
                        Say("용병 히어로: 조우 덱과 버린 카드 더미에서 미등록 초인을 찾지 못했습니다.");
                        break;
                    }
                    Shuffle(EncounterDeck);
                    W102GiveFacedown(found, credit, "용병 히어로");
                    break;
                }
            }
            Ui.Refresh();
        }

        // ────────────────────────────────────────── 배반

        public void W102Treachery(Card treachery)
        {
            if (treachery == null || treachery.Def == null) return;
            switch (treachery.Def.Code)
            {
                case "56070": // 리펄서 블래스트
                    if (Form == Form.AlterEgo)
                    {
                        var candidates = Play.Where(c => c.Def != null &&
                            (c.Def.Kind == CardType.Upgrade || c.Def.Kind == CardType.Support) &&
                            !c.Def.Permanent).ToList();
                        if (candidates.Count == 0) Say("리펄서 블래스트: 버릴 업그레이드나 서포트가 없습니다.");
                        else
                        {
                            Card pick = candidates.Count == 1 ? candidates[0]
                                : PickCharacter("리펄서 블래스트 — 버릴 카드", candidates, true) ?? candidates[0];
                            Say($"리펄서 블래스트: {Josa.QEul(pick.Name)} 버립니다.");
                            DiscardFromPlay(pick, "리펄서 블래스트");
                        }
                    }
                    else
                    {
                        var gone = DiscardTopCards(4, "리펄서 블래스트");
                        int icons = gone.Sum(c => W71ResourceTypeCount(c, Active, "energy", "wild"));
                        if (icons > 0)
                        {
                            Say($"리펄서 블래스트: 버려진 인쇄 [energy]/[wild] 자원 {icons}개{W71WildDoublingNote(gone, Active)}만큼 히어로에게 피해 {icons}점을 줍니다.");
                            DealDamage(Identity, icons, false, "리펄서 블래스트");
                        }
                        else Say("리펄서 블래스트: 버려진 카드에 [energy]/[wild] 자원이 없습니다.");
                    }
                    break;
                case "56071": // 초음속 펀치
                    if (Form == Form.AlterEgo)
                    {
                        VillainScheming("초음속 펀치");
                        if (!GameEnded && Villain != null && W102VillainSchBonus() > 0)
                        {
                            Say("초음속 펀치: 아이언맨에게 [[테크]] 장착물이 있어 당신은 혼란합니다.");
                            AddStatus(Identity, Status.Confused, "초음속 펀치");
                        }
                    }
                    else
                    {
                        if (Villain != null && W102VillainSchBonus() > 0)
                        {
                            W102PiercingNextVillainAttack = true;
                            Say("초음속 펀치: 아이언맨에게 [[테크]] 장착물이 있어 이 공격은 관통을 얻습니다.");
                        }
                        // 구간55 E9 — 관통 플래그는 이 공격 한 번만이다. 기절·거미줄·
                        // 스파이더센스 등으로 공격이 취소돼 AttackPlayer 말미
                        // (W102AfterEnemyAttack)에 닿지 않아도 여기서 해제해
                        // 다음 아이언맨 공격으로 새지 않게 한다.
                        try { VillainAttacks("초음속 펀치"); }
                        finally { W102PiercingNextVillainAttack = false; }
                    }
                    break;
                case "56076": case "56081": // 마이티 어벤져스 — 각 하수인 공개될 때 재해결
                {
                    // 이 구간에서 "공개될 때" 능력이 있는 하수인 코드.
                    string[] whenRevealed = { "56073", "56074", "56075", "56078", "56079", "56083",
                                              "56087", "56088", "56109", "56112", "56113", "56117" };
                    int resolved = 0;
                    foreach (Card m in Minions.ToList())
                    {
                        if (GameEnded) break;
                        if (IsTextBlanked(m)) continue;
                        PlayerState engaged = m.EngagedWith ?? Active;
                        if (whenRevealed.Contains(m.Def.Code))
                        {
                            using (As(engaged)) W102MinionRevealed(m);
                            resolved++;
                        }
                        // 구간56 A1 — 다른 모듈러 하수인도 원문에 공개될 때 능력이 있으면
                        // 공용 하수인 진입 디스패처로 재해결한다(목록 밖이라 쇄도하던 근사 해소).
                        else if ((m.Def.TextEn ?? "").Contains("When Revealed"))
                        {
                            bool handled;
                            using (As(engaged))
                                handled = Cards.CardSystem.TryMinionEnter(this, m);
                            if (handled) resolved++;
                        }
                    }
                    if (resolved == 0)
                    {
                        Say("마이티 어벤져스: 해결한 \"공개될 때\" 능력이 없어 쇄도를 얻습니다.");
                        Surge("마이티 어벤져스");
                    }
                    break;
                }
                case "56085": // 행정 명령 — 각 음모 위협 2, 마리아 힐 있으면 쇄도
                    PlaceThreat(MainScheme, 2, "행정 명령");
                    foreach (Card s in SideSchemes.ToList())
                        PlaceThreat(s, 2, "행정 명령");
                    if (Minions.Any(m => W102Code(m, "56083")))
                    {
                        Say("행정 명령: 마리아 힐이 플레이에 있어 쇄도를 얻습니다.");
                        Surge("행정 명령");
                    }
                    break;
                case "56089": // 번개 같은 정의 — 각 하수인 활성화, 없으면 적 리더 활성화(부스트 없음)
                    if (Minions.Count > 0)
                    {
                        foreach (Card m in Minions.ToList())
                        {
                            if (GameEnded) break;
                            PlayerState engaged = m.EngagedWith ?? Active;
                            using (As(engaged)) MinionActivation(m);
                        }
                    }
                    else
                    {
                        Say("번개 같은 정의: 하수인이 없어 적 리더가 당신에게 활성화합니다. (부스트 카드 없음)");
                        // 묶음3 B13 — 부스트 금지는 리더 활성화 전체(공격·암약)에 걸린다.
                        if (Form == Form.Hero)
                        {
                            Wave2SkipBoostForAttack = true;
                            VillainAttacks("번개 같은 정의");
                        }
                        else
                        {
                            SkipBoostForScheme = true;
                            VillainScheming("번개 같은 정의");
                        }
                    }
                    break;
                case "56090": // 과잉 진압 — 하수인마다 위협 1, 없으면 쇄도
                    if (Minions.Count > 0)
                        PlaceThreat(MainScheme, Minions.Count, "과잉 진압");
                    else
                    {
                        Say("과잉 진압: 플레이에 하수인이 없어 쇄도를 얻습니다.");
                        Surge("과잉 진압");
                    }
                    break;
                case "56101": // 광자 폭발
                    if (Form == Form.AlterEgo)
                    {
                        var candidates = Play.Where(c => c.Def != null &&
                            (c.Def.Kind == CardType.Ally || c.Def.Kind == CardType.Support) &&
                            !c.Def.Permanent).ToList();
                        if (candidates.Count == 0) Say("광자 폭발: 버릴 동료나 서포트가 없습니다.");
                        else
                        {
                            Card pick = candidates.Count == 1 ? candidates[0]
                                : PickCharacter("광자 폭발 — 버릴 카드", candidates, true) ?? candidates[0];
                            Say($"광자 폭발: {Josa.QEul(pick.Name)} 버립니다.");
                            DiscardFromPlay(pick, "광자 폭발");
                        }
                    }
                    else
                    {
                        VillainAttacks("광자 폭발");
                        if (!GameEnded) W102PlaceEnergyCounters(1, "광자 폭발");
                    }
                    break;
                case "56102": // 위기 개입
                    if (Form == Form.AlterEgo)
                    {
                        VillainScheming("위기 개입");
                        if (!GameEnded) W102PlaceEnergyCounters(1, "위기 개입");
                    }
                    else
                    {
                        PlaceThreat(MainScheme, 2, "위기 개입");
                        foreach (Card s in SideSchemes.ToList())
                            PlaceThreat(s, 2, "위기 개입");
                    }
                    break;
                case "56103": // 에너지 흡수 — 카운터 1개, 카운터마다 캡틴 마블 치료 1
                    W102PlaceEnergyCounters(1, "에너지 흡수");
                    if (Villain != null && W102EnergyChannel != null)
                        Heal(Villain, W102EnergyChannel.Counters);
                    break;
                case "56107": // 연행하라 — [[미등록]] 아이덴티티 소진, 없으면 미등록 초인 뒷면으로
                {
                    var unregistered = LivingPlayersFromFirst().Where(p => W102IsUnregistered(p)).ToList();
                    if (unregistered.Count > 0)
                    {
                        foreach (PlayerState p in unregistered)
                        {
                            p.Identity.Exhausted = true;
                            Say($"연행하라: [[미등록]] 아이덴티티({p.Label})를 소진합니다.");
                        }
                    }
                    else
                    {
                        Card found = W102FindEncounter(c => W102Code(c, "56106") || W102Code(c, "56114"));
                        if (found == null) Say("연행하라: 조우 덱과 버린 카드 더미에서 미등록 초인을 찾지 못했습니다.");
                        else
                        {
                            Shuffle(EncounterDeck);
                            W102GiveFacedown(found, Active, "연행하라");
                        }
                    }
                    break;
                }
                case "56110": // 신속 대응 — 하수인 버려질 때까지 버리고 형태별 효과
                {
                    Card minion = DiscardEncounterUntil(
                        c => c.Def.Kind == CardType.Minion, "신속 대응");
                    if (minion != null)
                    {
                        Say($"신속 대응: 조우 덱 맨 위 {Josa.QEul(minion.Name)} 버립니다.");
                        ToEncounterDiscard(minion);
                    }
                    if (minion == null) Say("신속 대응: 조우 덱에서 하수인이 버려지지 않았습니다.");
                    else if (Form == Form.AlterEgo)
                        PlaceThreat(MainScheme, minion.Def.Sch, "신속 대응");
                    else
                        DealDamage(Identity, minion.Def.Atk, false, "신속 대응");
                    break;
                }
                case "56115": case "56119": // 현상금 사냥 — 손 1장 버리고 자원 아이콘마다 위협 1
                {
                    Card dropped = W102DiscardFromHand("현상금 사냥", W102IsUnregistered(Active));
                    if (dropped != null && dropped.Def.Res.Count > 0)
                        PlaceThreat(MainScheme, dropped.Def.Res.Count, "현상금 사냥");
                    break;
                }
                case "56125": // 정당한 대의 — 적 리더 책략(2인 이상이면 부스트 추가)
                    if (PlayerCount > 1) VillainExtraBoostCards += 1;
                    VillainScheming("정당한 대의");
                    break;
                case "56126": // 어떤 대가를 치르더라도
                    if (Form == Form.AlterEgo)
                    {
                        if (W102OwnLeader != null)
                        {
                            Say("어떤 대가를 치르더라도: 적 리더가 당신의 리더를 공격합니다.");
                            DealDamage(W102OwnLeader, VillainAtk, false, "어떤 대가를 치르더라도");
                        }
                        else Say("어떤 대가를 치르더라도: 당신의 리더가 없어 해결할 수 없습니다. (협동 모드)");
                    }
                    else VillainAttacks("어떤 대가를 치르더라도");
                    break;
                case "56127": // 정밀 타격 — 맨 위 5장에서 1장 찾아 뒷면으로
                    W102DealFromTop(5, Active, "정밀 타격");
                    break;
            }
            Ui.Refresh();
        }

        // ────────────────────────────────────────── 부스트

        /// <summary>★부스트 아이콘 보정 — 행정 명령(56085) +3 · 정밀 타격(56127) 플레이어마다 +1.</summary>
        public int W102BoostIconBonus(Card boost)
        {
            if (boost == null || boost.Def == null) return 0;
            if (W102Code(boost, "56085") && Minions.Any(m => W102Code(m, "56083"))) return 3;
            if (W102Code(boost, "56127")) return PlayerCount;
            return 0;
        }

        public void W102Boost(Card boost, bool attackDealtDamage)
        {
            if (boost == null || boost.Def == null) return;
            switch (boost.Def.Code)
            {
                case "56065": case "56066": case "56069": case "56099": case "56100":
                    Say($"{boost.Name} ★부스트: 이 카드를 공개합니다.");
                    RevealDealtEncounterCard(boost, boost.Name + " ★부스트", Active);
                    break;
                case "56073":
                    if (Villain != null) AddStatus(Villain, Status.Tough, "옐로재킷 (부스트)");
                    break;
                case "56074":
                    PlaceThreat(MainScheme, 1, "와스프 (부스트)");
                    break;
                case "56075":
                    DealDamage(Identity, 1, false, "U.S. 에이전트 (부스트)");
                    break;
                case "56078":
                    AddStatus(Identity, Status.Confused, "닥 샘슨 (부스트)");
                    break;
                case "56079":
                    AddStatus(Identity, Status.Stunned, "헬캣 (부스트)");
                    break;
                case "56085":
                    Say(Minions.Any(m => W102Code(m, "56083"))
                        ? "행정 명령 ★부스트: 마리아 힐이 플레이에 있어 [boost][boost][boost]를 얻습니다."
                        : "행정 명령 ★부스트: 마리아 힐이 플레이에 없습니다.");
                    break;
                case "56090":
                    W102PendingLeaderAttack = true;
                    Say("과잉 진압 ★부스트: 이 활성화 뒤 적 리더가 당신의 리더를 공격합니다. (부스트 카드 없음)");
                    break;
                case "56103":
                    W102PlaceEnergyCounters(1, "에너지 흡수 (부스트)");
                    break;
                case "56109":
                    Say("S.H.I.E.L.D. 병사 ★부스트: 이 하수인을 당신과 교전한 상태로 플레이에 놓습니다.");
                    PutMinion(boost, false);
                    break;
                case "56127":
                    Say($"정밀 타격 ★부스트: 플레이어 {PlayerCount}명만큼 [boost]를 얻습니다.");
                    break;
            }
            Ui.Refresh();
        }

        /// <summary>과잉 진압 ★부스트 후속 — 적 공격 종료 뒤 당신의 리더를 공격한다.</summary>
        public void W102ResolvePendingLeaderAttack()
        {
            if (!W102PendingLeaderAttack || GameEnded) return;
            W102PendingLeaderAttack = false;
            if (W102OwnLeader != null)
            {
                Say("과잉 진압: 적 리더가 당신의 리더를 공격합니다. (부스트 카드 없음)");
                DealDamage(W102OwnLeader, VillainAtk, false, "과잉 진압 (부스트)");
            }
            else Say("과잉 진압: 당신의 리더가 없어 공격이 해결되지 않습니다. (협동 모드)");
            Ui.Refresh();
        }

        // ────────────────────────────────────────── 의무

        /// <summary>미등록 초인(56106·56114)·이젠 사적인 일이야(56128b) — 플레이 영역에 남는다.</summary>
        public bool W102ResolveObligation(Card c)
        {
            if (c == null || c.Def == null) return false;
            if (W102Code(c, "56106") || W102Code(c, "56114"))
            {
                c.Zone = Zone.Play;
                c.Owner = Active;
                if (!Play.Contains(c)) Play.Add(c);
                Say($"미등록 초인: {Active.Label}의 아이덴티티는 [[미등록]] 특성을 얻습니다. (일상 행동: 아이덴티티 전용 카드를 버려 해제)");
                W102AfterUnregisteredGranted(c);
                Ui.Refresh();
                return true;
            }
            if (W102Code(c, "56128b"))
            {
                PlayerState first = Players[Math.Max(0, Math.Min(Players.Count - 1, FirstPlayerIndex))];
                c.Zone = Zone.Play;
                c.Owner = first;
                if (!first.Play.Contains(c)) first.Play.Add(c);
                Say($"이젠 사적인 일이야: 선 플레이어({first.Label})에게 갑니다.");
                Ui.Refresh();
                return true;
            }
            return false;
        }

        // ────────────────────────────────────────── 클릭 행동

        public bool W102IsActivatable(Card c) => c != null && c.Def != null &&
            new[] { "56065", "56066", "56067", "56068", "56069", "56098", "56099", "56100",
                    "56106", "56114", "56128b", "56131", "56133", "56135" }.Contains(c.Def.Code);

        /// <summary>ActivateCardCore 훅 — 의무·업그레이드 클릭 행동. 처리했으면 true.</summary>
        public bool W102CardAction(Card c)
        {
            if (c == null || c.Def == null) return false;
            string code = c.Def.Code;
            if (code == "56106" || code == "56114")
            {
                PlayerState owner = c.Owner ?? Active;
                if (owner != Active)
                {
                    Say("미등록 초인은 붙은 플레이어만 해제할 수 있습니다.");
                    Ui.Sound(SoundKind.Deny);
                    return true;
                }
                if (Form != Form.AlterEgo)
                {
                    Say("미등록 초인은 일상 행동으로만 해제할 수 있습니다.");
                    Ui.Sound(SoundKind.Deny);
                    return true;
                }
                var candidates = Hand.Where(x => x.Def != null && DeckRules.IsIdentitySpecific(x.Def)).ToList();
                if (candidates.Count == 0)
                {
                    Say("미등록 초인: 손에 버릴 아이덴티티 전용 카드가 없습니다.");
                    Ui.Sound(SoundKind.Deny);
                    return true;
                }
                Card pick = candidates.Count == 1 ? candidates[0]
                    : PickCharacter("미등록 초인 — 버릴 아이덴티티 전용 카드", candidates);
                if (pick == null) return true;
                DiscardFromHand(pick, "미등록 초인");
                Play.Remove(c);
                c.Owner = null;
                ResetCard(c);
                ToEncounterDiscard(c);
                Say("미등록 초인을 버립니다. 아이덴티티는 [[미등록]] 특성을 잃습니다.");
                Ui.Refresh();
                return true;
            }
            if (code == "56128b")
            {
                if (!W102Ask("이젠 사적인 일이야",
                        "행동: 이 카드를 게임에서 제거하고 각 플레이어가 리더의 따로 빼 둔 플레이어 카드 2장을 골라 손에 더하겠습니까?",
                        code, "제거한다")) return true;
                foreach (PlayerState p in Players) p.Play.Remove(c);
                Play.Remove(c);
                ResetCard(c);
                c.Zone = Zone.Removed;
                // 묶음3 B7 결정(2026-12-25) — 빼 둔 카드가 비면 '당신의 리더' 참조는
                // 해결 불가라 아무것도 받지 못한다. 없는 카드를 만들어 채우지 않는다.
                if (W102SetAsidePlayerCards.Count == 0)
                    Say("이젠 사적인 일이야: 따로 빼 둔 리더 플레이어 카드가 없어 아무것도 받지 못합니다.");
                foreach (PlayerState p in LivingPlayersFromFirst())
                {
                    for (int i = 0; i < 2 && W102SetAsidePlayerCards.Count > 0; i++)
                    {
                        Card pick;
                        using (As(p))
                        {
                            pick = W102SetAsidePlayerCards.Count == 1 ? W102SetAsidePlayerCards[0]
                                : PickCharacter("이젠 사적인 일이야 — 손에 더할 카드",
                                    W102SetAsidePlayerCards.ToList()) ?? W102SetAsidePlayerCards[0];
                        }
                        W102SetAsidePlayerCards.Remove(pick);
                        pick.Zone = Zone.Hand;
                        pick.Owner = p;
                        EnterHand(p, pick);
                        Say($"이젠 사적인 일이야: {Josa.Iga(p.Label)} {Josa.QEul(pick.Name)} 손에 더합니다.");
                    }
                }
                Ui.Refresh();
                return true;
            }
            if (code == "56131")
            {
                if (Form != Form.Hero)
                {
                    Say("첨단 슈트는 히어로 행동으로만 버릴 수 있습니다.");
                    Ui.Sound(SoundKind.Deny);
                    return true;
                }
                if (!W93SpendMix("em", "첨단 슈트", code)) return true;
                if (c.Host != null) c.Host.Attachments.Remove(c);
                c.Host = null;
                Play.Remove(c);
                ResetCard(c);
                (c.Owner ?? Active).Discard.Add(c);
                c.Zone = Zone.Discard;
                Say("첨단 슈트를 버립니다.");
                Ui.Refresh();
                return true;
            }
            if (code == "56065" || code == "56066" || code == "56067" || code == "56068" || code == "56099")
            {
                Say($"{Josa.Eun(c.Name)} 적 리더에게 기본 공격을 한 뒤 히어로 반응으로 자원을 내고 버릴 수 있습니다.");
                return true;
            }
            if (code == "56069")
            {
                Say($"마크 V 아머: 피해 카운터 {c.Counters}점 (5점 이상이면 버립니다).");
                return true;
            }
            if (code == "56098")
            {
                Say($"에너지 채널: 에너지 카운터 {c.Counters}개 (공격 뒤 4개 이상이면 반격합니다).");
                return true;
            }
            if (code == "56100")
            {
                Say("코스믹 플라이트: 캡틴 마블이 공격으로 피해 3점을 초과해 받으려 하면 3점으로 줄이고 버립니다.");
                return true;
            }
            if (code == "56133")
            {
                Say("도발 대응: 적 리더가 당신을 공격하려 할 때 강제 난입으로 발동합니다.");
                return true;
            }
            if (code == "56135")
            {
                Say("알파 플라이트 대원: 에너지 채널에 에너지 카운터가 놓인 뒤 반응으로 장착된 동료를 치료합니다.");
                return true;
            }
            return false;
        }

        // ────────────────────────────────────────── 리더 플레이어 카드

        /// <summary>리더 플레이어 이벤트(56129·56130·56134) — 협동 근사 해결.</summary>
        public void W102PlayerEvent(Card card, PaymentResult pay)
        {
            if (card == null || card.Def == null || GameEnded) return;
            switch (card.Def.Code)
            {
                case "56129": // 미래주의자 — 당신의 아이언맨 리더가 책략(협동 근사: 메인 위협 1 제거)
                    Say("미래주의자: 당신의 아이언맨 리더가 책략을 씁니다." +
                        (W102OwnLeader == null ? " (협동 모드 근사: 메인 음모에서 위협 1개 제거)" : ""));
                    if (W102OwnLeader == null) RemoveThreat(MainScheme, 1, "미래주의자");
                    break;
                case "56130": // 목표 고정 — 당신의 아이언맨 리더가 적 리더 공격
                {
                    int atk = W102OwnLeader != null && W102IsIronManLeader(W102OwnLeader)
                        ? W102OwnLeader.Def.Atk : 1;
                    Say($"목표 고정: 당신의 아이언맨 리더가 적 리더를 공격합니다. (공격력 {atk})" +
                        (W102OwnLeader == null ? " (협동 모드 근사: 피해로 해결)" : ""));
                    if (Villain != null) DealDamage(Villain, atk, false, "목표 고정");
                    if (pay != null && pay.HasType("mental") && Villain != null && !GameEnded)
                    {
                        var targets = Villain.Attachments.Where(a => a.Def != null && !a.Def.Permanent &&
                            (a.Def.Text.Contains("<b>히어로 반응</b>") ||
                             a.Def.Text.Contains("<b>히어로 난입</b>"))).ToList();
                        if (targets.Count > 0)
                        {
                            Card pick = targets.Count == 1 ? targets[0]
                                : PickCharacter("목표 고정 — 버릴 장착물", targets, true) ?? targets[0];
                            Say($"목표 고정: [mental] 자원을 지불해 {Josa.QEul(pick.Name)} 버립니다.");
                            W102DiscardAttachment(pick, "목표 고정");
                        }
                        else Say("목표 고정: 적 리더에게 \"히어로 반응/난입\" 문구가 있는 장착물이 없습니다.");
                    }
                    break;
                }
                case "56134": // 네가 먼저 시작했어 — 당신의 캡틴 마블 리더가 적 리더 공격
                {
                    int atk = W102OwnLeader != null && W102IsCaptainMarvelLeader(W102OwnLeader)
                        ? W102OwnLeader.Def.Atk : 2;
                    Say($"네가 먼저 시작했어: 당신의 캡틴 마블 리더가 적 리더를 공격합니다. (공격력 {atk})" +
                        (W102OwnLeader == null ? " (협동 모드 근사: 피해로 해결)" : ""));
                    if (Villain != null) DealDamage(Villain, atk, false, "네가 먼저 시작했어");
                    if (pay != null && pay.HasType("energy") && Villain != null && !GameEnded)
                    {
                        Say("네가 먼저 시작했어: [energy] 자원을 지불해 적 리더를 혼란시킵니다.");
                        AddStatus(Villain, Status.Confused, "네가 먼저 시작했어");
                    }
                    break;
                }
            }
            Ui.Refresh();
        }

        /// <summary>자원 카드 소비 뒤 히어로 반응 — 출동 준비(56132)·순수한 힘(56136).</summary>
        public void W102ResourceUsed(Card card)
        {
            if (card == null || card.Def == null || GameEnded) return;
            if (W102Code(card, "56132") && Form == Form.Hero)
            {
                if (!W102Ask("출동 준비",
                        "히어로 반응: 이 자원을 소비한 뒤 당신의 아이언맨 리더에게 강인함 상태 카드를 주겠습니까?",
                        "56132", "강인함을 준다")) return;
                Card target = W102OwnLeader ?? Identity;
                Say("출동 준비: 강인함 상태 카드를 줍니다." +
                    (W102OwnLeader == null ? " (협동 모드 근사: 아이덴티티)" : ""));
                AddStatus(target, Status.Tough, "출동 준비");
            }
            else if (W102Code(card, "56136") && Form == Form.Hero)
            {
                if (W102EnergyChannel == null)
                {
                    Say("순수한 힘: 에너지 채널이 플레이에 없어 카운터를 놓지 못합니다.");
                    return;
                }
                if (!W102Ask("순수한 힘",
                        "히어로 반응: 이 자원을 소비한 뒤 에너지 채널에 에너지 카운터 2개를 놓겠습니까?",
                        "56136", "카운터를 놓는다")) return;
                W102PlaceEnergyCounters(2, "순수한 힘");
            }
            Ui.Refresh();
        }
    }
}
