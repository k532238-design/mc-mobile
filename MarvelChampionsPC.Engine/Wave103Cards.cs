using System;
using System.Collections.Generic;
using System.Linq;

namespace MarvelChampionsPC.Engine
{
    /// <summary>
    /// Wave 10 구간 C — 시빌 워 저항군 리더부 + PvP 공용 카드별 효과 본체.
    /// 등록은 Cards/Handlers/Wave103Handlers.cs, 공용 상태·훅은 Wave103.cs.
    /// 협동 모드 기준: 적 리더 = 빌런, 당신의 리더는 없다(W103OwnLeader == null).
    /// "당신의 리더" 문구는 리더가 없는 경우로 해결하고, 대전 모드 전용 부분은
    /// 아군 리더 자리가 채워졌을 때 그대로 동작한다.
    /// </summary>
    public sealed partial class Game
    {
        // ────────────────────────────────────────── 리더·메인 음모 공개

        /// <summary>리더 II/IV 공개될 때 — 각 플레이어에게 조우 카드, 이번 단계 피해 면역.</summary>
        public void W103LeaderRevealed(Card leader)
        {
            if (leader == null || IsTextBlanked(leader)) return;
            string code = leader.Def.Code;
            if (code != "56138" && code != "56140" && code != "56169" && code != "56171") return;
            W103LeaderDamageImmuneThisPhase = true;
            W103LeaderDamageImmuneStamp = W71PhaseStamp;
            Say($"{leader.Name}: 공개될 때 — 각 플레이어에게 조우 카드 1장을 나눠줍니다. {Josa.Eun(leader.Name)} 이번 단계 동안 피해를 받지 않습니다.");
            foreach (PlayerState p in LivingPlayersFromFirst())
            {
                Card top = TopEncounter();
                if (top == null) break;
                EncounterDeck.Remove(top);
                W103GiveFacedown(top, p, leader.Name);
            }
            Ui.Refresh();
        }

        /// <summary>메인 음모 공개될 때 — 지지 세력 규합(56141b)·이웃의 수호자(56173b).</summary>
        public void W103MainSchemeRevealed(Card scheme)
        {
            if (scheme == null || IsTextBlanked(scheme)) return;
            if (W103Code(scheme, "56141b"))
            {
                // 적 팀이 조우 덱에서 하수인 1[per_hero]명을 찾아 각 플레이어에게 뒷면으로 나눠준다.
                // 구간56 A3 — 적 팀 선택은 정밀 타격 결정과 같은 적응으로, 새 선택
                // 로직 없이 덱 위쪽부터 처음 만나는 하수인을 나눠준다(플레이어 선택 아님).
                foreach (PlayerState p in LivingPlayersFromFirst())
                {
                    Card pick = EncounterDeck
                        .FirstOrDefault(c => c.Def != null && c.Def.Kind == CardType.Minion);
                    if (pick == null)
                    {
                        Say("지지 세력 규합: 조우 덱에 하수인이 없습니다.");
                        break;
                    }
                    EncounterDeck.Remove(pick);
                    W103GiveFacedown(pick, p, "지지 세력 규합");
                }
                Shuffle(EncounterDeck);
            }
            else if (W103Code(scheme, "56173b"))
            {
                foreach (PlayerState p in LivingPlayersFromFirst())
                {
                    var schemes = EncounterDeck.Concat(EncounterDiscard)
                        .Where(c => c.Def != null && c.Def.Kind == CardType.SideScheme).ToList();
                    if (schemes.Count == 0)
                    {
                        Say("이웃의 수호자: 조우 덱과 버린 카드 더미에 부가 음모가 없습니다.");
                        break;
                    }
                    Card pick = schemes.Count == 1 ? schemes[0]
                        : PickCharacter($"이웃의 수호자 — {p.Label}에게 나눠줄 부가 음모", schemes, true) ?? schemes[0];
                    EncounterDeck.Remove(pick);
                    EncounterDiscard.Remove(pick);
                    W103GiveFacedown(pick, p, "이웃의 수호자");
                }
                Shuffle(EncounterDeck);
            }
            Ui.Refresh();
        }

        // ────────────────────────────────────────── 장착

        public bool W103Attach(Card attachment)
        {
            if (attachment == null || attachment.Def == null) return false;
            string code = attachment.Def.Code;
            switch (code)
            {
                case "56143": // 캡의 방패 — 캡틴 아메리카에게(영속)
                    W103AttachCapShield(Villain, "캡의 방패");
                    return true;
                case "56144": // 캡의 헬멧
                case "56145": // 슈퍼 솔저 세럼
                case "56175": // 감염 면역
                    AttachToVillain(attachment);
                    return true;
                case "56174": // 멋진 기교 — 스파이더우먼에게(영속)
                    attachment.Zone = Zone.Play;
                    attachment.Host = Villain;
                    attachment.Owner = Active;
                    attachment.Counters = 0;
                    if (Villain != null && !Villain.Attachments.Contains(attachment))
                        Villain.Attachments.Add(attachment);
                    Say("멋진 기교가 스파이더우먼에게 장착됩니다.");
                    Ui.Refresh();
                    return true;
                case "56161": // 넵튠의 삼지창 — 네이머, 없으면 적 리더
                case "56162": // 프로테우스의 뿔피리 — 네이머, 없으면 적 리더
                {
                    Card namor = Minions.FirstOrDefault(m => W103Code(m, "56160"));
                    Card host = namor ?? Villain;
                    if (host == null) return false;
                    attachment.Zone = Zone.Play;
                    attachment.Host = host;
                    attachment.Owner = Active;
                    host.Attachments.Add(attachment);
                    Say($"{Josa.QIga(attachment.Name)} '{host.Name}'에게 장착됩니다.");
                    Ui.Refresh();
                    return true;
                }
                case "56181": // 얽혀 버림 — 당신의 리더, 없으면 당신의 히어로
                {
                    Card host = W103OwnLeader ?? Identity;
                    if (host == null) return false;
                    attachment.Zone = Zone.Play;
                    attachment.Host = host;
                    attachment.Owner = Active;
                    host.Attachments.Add(attachment);
                    Say($"얽혀 버림이 '{host.Name}'에게 장착됩니다.");
                    Ui.Refresh();
                    return true;
                }
                case "56191": // 저항군 투사 — 적 팀이 선택한 하수인, 없으면 쇄도
                {
                    if (Minions.Count == 0)
                    {
                        Say("저항군 투사: 장착할 하수인이 없어 쇄도를 얻습니다.");
                        ResetCard(attachment);
                        ToEncounterDiscard(attachment);
                        Surge("저항군 투사");
                        return true;
                    }
                    // 근사: 적 팀의 선택을 플레이어가 대신 고른다.
                    Card host = Minions.Count == 1 ? Minions[0]
                        : PickCharacter("저항군 투사 — 장착할 하수인", Minions.ToList(), true) ?? Minions[0];
                    attachment.Zone = Zone.Play;
                    attachment.Host = host;
                    attachment.Owner = Active;
                    host.Attachments.Add(attachment);
                    Say($"저항군 투사가 '{host.Name}'에게 장착됩니다. (체력 +4, 확고)");
                    Ui.Refresh();
                    return true;
                }
                case "56196": // 다크포스 — 적 리더에게 + 강인함
                    AttachToVillain(attachment);
                    if (Villain != null) AddStatus(Villain, Status.Tough, "다크포스");
                    return true;
            }
            return false;
        }

        /// <summary>장착물 버리기 공통 — 호스트에서 떼고 조우 버린 더미로.</summary>
        public void W103DiscardAttachment(Card c, string source)
        {
            if (c == null) return;
            if (c.Host != null) c.Host.Attachments.Remove(c);
            c.Host = null;
            ResetCard(c);
            ToEncounterDiscard(c);
            Say($"{source}: {Josa.QEul(c.Name)} 버립니다.");
            Ui.Refresh();
        }

        // ────────────────────────────────────────── 클릭 행동(장착·의무·업그레이드)

        public bool W103IsActivatable(Card c) => c != null && c.Def != null &&
            (W103Code(c, "56161") || W103Code(c, "56162") || W103Code(c, "56206b"));

        /// <summary>ActivateCardCore 훅 — 삼지창/뿔피리 히어로 행동 · 이젠 사적인 일이야 행동.</summary>
        public bool W103CardAction(Card c)
        {
            if (c == null || c.Def == null || GameEnded) return false;
            string code = c.Def.Code;
            if (code == "56161" || code == "56162")
            {
                if (Form != Form.Hero)
                {
                    Say($"{c.Name}: 히어로 행동이라 히어로 형태에서만 발동할 수 있습니다.");
                    Ui.Sound(SoundKind.Deny);
                    return true;
                }
                string mix = code == "56161" ? "ep" : "mp";
                if (!W103SpendMix(mix, c.Name, code)) return true;
                W103DiscardAttachment(c, c.Name);
                return true;
            }
            if (code == "56206b")
            {
                W103NowItsPersonal(c);
                return true;
            }
            return false;
        }

        /// <summary>이젠 사적인 일이야(56206b) 행동 — 게임에서 제거, 각 플레이어가 리더 플레이어 카드 2장 선택.</summary>
        public void W103NowItsPersonal(Card obligation)
        {
            if (obligation == null) return;
            // 묶음3 B7 — 취소 가능은 앞군(56128b) 기준: 확인 질문에서 취소하면 그대로 남는다.
            if (!W103Ask("이젠 사적인 일이야",
                    "행동: 이 카드를 게임에서 제거하고 각 플레이어가 리더의 따로 빼 둔 플레이어 카드 2장을 골라 손에 더하겠습니까?",
                    "56206b", "제거한다")) return;
            foreach (PlayerState p in Players)
                p.Play.Remove(obligation);
            ResetCard(obligation);
            obligation.Zone = Zone.Removed;
            Say("이젠 사적인 일이야: 이 카드를 게임에서 제거합니다. 각 플레이어는 따로 빼 둔 리더 플레이어 카드 중 2장을 골라 손에 더합니다.");
            if (W103SetAsidePlayerCards.Count == 0)
                Say("이젠 사적인 일이야: 따로 빼 둔 리더 플레이어 카드가 없어 아무것도 받지 못합니다.");
            foreach (PlayerState p in LivingPlayersFromFirst())
            {
                for (int i = 0; i < 2 && W103SetAsidePlayerCards.Count > 0; i++)
                {
                    Card pick;
                    using (As(p))
                    {
                        pick = W103SetAsidePlayerCards.Count == 1
                            ? W103SetAsidePlayerCards[0]
                            : PickCharacter($"이젠 사적인 일이야 — {Josa.Iga(p.Label)} 손에 더할 카드",
                                W103SetAsidePlayerCards.ToList()) ?? W103SetAsidePlayerCards[0];
                    }
                    W103SetAsidePlayerCards.Remove(pick);
                    pick.Zone = Zone.Hand;
                    pick.Owner = p;
                    EnterHand(p, pick);
                    Say($"이젠 사적인 일이야: {Josa.Iga(p.Label)} {Josa.QEul(pick.Name)} 손에 더합니다.");
                }
            }
            Ui.Refresh();
        }

        /// <summary>의무 공개 해결 — 이젠 사적인 일이야는 선 플레이어 앞에 놓인다.</summary>
        public bool W103ResolveObligation(Card c)
        {
            if (!W103Code(c, "56206b")) return false;
            PlayerState first = Players[Math.Max(0, Math.Min(Players.Count - 1, FirstPlayerIndex))];
            c.Zone = Zone.Play;
            c.Owner = first;
            if (!first.Play.Contains(c)) first.Play.Add(c);
            Say($"의무 카드 '이젠 사적인 일이야'를 선 플레이어({first.Label})에게 줍니다. 행동으로 발동할 수 있습니다.");
            Ui.Refresh();
            return true;
        }

        // ────────────────────────────────────────── 하수인 등장/격파

        public void W103MinionRevealed(Card minion)
        {
            if (minion == null || IsTextBlanked(minion)) return;
            switch (minion.Def.Code)
            {
                case "56160": // 네이머 — 당신을 상대로 활성화
                    Say("네이머: 당신을 상대로 활성화합니다.");
                    MinionActivation(minion);
                    break;
                case "56165": // 아틀란티스 경비병 — 덱 맨 위 3장 버리기
                    DiscardTopCards(3, "아틀란티스 경비병");
                    break;
                case "56180": // 스파이더맨 — 얽혀 버림 장착 캐릭터 공격, 없으면 찾아 뒷면으로
                {
                    // 구간57 E1 — 협동에서는 얽혀 버림이 히어로(아이덴티티)에 붙는데
                    // AllPlay는 플레이 영역만 봐서 아이덴티티를 놓쳤다. 아이덴티티와
                    // 아군 리더까지 포함하고, 직접 피해가 아니라 실제 공격으로 해결한다(A1).
                    var tangledHosts = AllPlay
                        .Concat(Players.Select(p => p.Identity))
                        .Concat(W103OwnLeader != null ? new[] { W103OwnLeader } : new Card[0])
                        .Where(c => c != null && c.Attachments != null &&
                                    c.Attachments.Any(a => W103Code(a, "56181")))
                        .Distinct()
                        .ToList();
                    bool madeAttack = false;
                    foreach (Card host in tangledHosts)
                    {
                        if (GameEnded) return;
                        if (!Minions.Contains(minion)) break;
                        Say($"스파이더맨: 얽혀 버림이 장착된 {Josa.QEul(host.Name)} 공격합니다.");
                        if (host == W103OwnLeader)
                        {
                            DealDamage(host, minion.Def.Atk, false, "스파이더맨");
                            madeAttack = true;
                        }
                        else
                        {
                            PlayerState owner = Players.FirstOrDefault(p =>
                                p.Identity == host || p.Play.Contains(host)) ?? Active;
                            bool isIdentity = owner.Identity == host;
                            using (As(owner))
                                MinionAttack(minion, false, false, 0, true,
                                    isIdentity ? null : host);
                            if (LastMinionAttackMade) madeAttack = true;
                        }
                    }
                    if (!madeAttack)
                    {
                        Card tangled = W103FindEncounter(c => W103Code(c, "56181"));
                        if (tangled != null)
                        {
                            Shuffle(EncounterDeck);
                            W103GiveFacedown(tangled, Active, "스파이더맨");
                        }
                        else Say("스파이더맨: 조우 덱과 버린 카드 더미에서 얽혀 버림을 찾지 못했습니다.");
                    }
                    break;
                }
                case "56184": // 루크 케이지 — 당신의 리더 기절, 없으면 당신 기절
                    if (W103OwnLeader != null) AddStatus(W103OwnLeader, Status.Stunned, "루크 케이지");
                    else AddStatus(Identity, Status.Stunned, "루크 케이지");
                    break;
                case "56185": // 제시카 존스 — 당신의 리더 혼란, 없으면 당신 혼란
                    if (W103OwnLeader != null) AddStatus(W103OwnLeader, Status.Confused, "제시카 존스");
                    else AddStatus(Identity, Status.Confused, "제시카 존스");
                    break;
                case "56189": // 데어데블 — 적 팀이 당신이 조종하는 캐릭터 소진
                    W103ExhaustControlledCharacter("데어데블");
                    break;
                case "56190": // 아이언 피스트 — 당신의 리더 공격, 없으면 당신을 상대로 활성화
                    if (W103OwnLeader != null)
                    {
                        Say("아이언 피스트: 당신의 리더를 공격합니다.");
                        DealDamage(W103OwnLeader, minion.Def.Atk, false, "아이언 피스트");
                    }
                    else
                    {
                        Say("아이언 피스트: 당신을 상대로 활성화합니다.");
                        MinionActivation(minion);
                    }
                    break;
                case "56194": // 클록 — 음모에 위협 2
                    W103PlaceThreatOnSchemeChoice(2, "클록");
                    break;
                case "56195": // 대거 — 적 리더 치료 2, 당신이 조종하는 캐릭터 피해 2
                    if (Villain != null) Heal(Villain, 2);
                    W103DamageControlledCharacter(2, "대거");
                    break;
            }
            Ui.Refresh();
        }

        /// <summary>격파될 때 적 리더의 뒷면 부스트가 되는 하수인(뉴/시크릿 어벤저스).</summary>
        public void W103MinionDefeated(Card minion)
        {
            if (minion == null || minion.Def == null || IsTextBlanked(minion)) return;
            switch (minion.Def.Code)
            {
                case "56150":
                case "56151":
                case "56152":
                case "56155":
                case "56156":
                    W103GiveCardAsLeaderBoost(minion, minion.Name);
                    break;
            }
            Ui.Refresh();
        }

        // ────────────────────────────────────────── 부가 음모 등장/격파

        public void W103SideSchemeRevealed(Card scheme)
        {
            if (scheme == null || IsTextBlanked(scheme)) return;
            switch (scheme.Def.Code)
            {
                case "56167": // 아틀란티스의 공격 — 덱 맨 위 1[per_hero]장, 종류마다 가속 토큰
                {
                    var gone = DiscardTopCards(PlayerCount, "아틀란티스의 공격");
                    int types = gone.Where(c => c.Def != null)
                        .Select(c => c.Def.Kind).Distinct().Count();
                    if (types > 0)
                    {
                        scheme.Counters += types; // 가속 토큰 수(빌런 단계 위협 훅에서 합산)
                        Say($"아틀란티스의 공격: 버린 서로 다른 카드 종류 {types}가지만큼 가속 토큰 {types}개를 놓습니다.");
                    }
                    break;
                }
                case "56183": // 동네 영웅 — 협동: 위협 2[per_hero] 추가
                    if (W103OwnLeader == null)
                    {
                        int extra = 2 * PlayerCount;
                        PlaceThreat(scheme, extra, "동네 영웅");
                        Say($"동네 영웅: 여기에 위협 {extra}개를 추가로 놓습니다. (위협 {scheme.Threat})");
                    }
                    else
                    {
                        int move = Math.Min(2, W103OwnMainThreat);
                        W103OwnMainThreat -= move;
                        PlaceThreat(scheme, move, "동네 영웅");
                        Say($"동네 영웅: 당신의 리더의 메인 음모에서 위협 {move}개를 이 음모로 옮깁니다.");
                    }
                    break;
            }
            Ui.Refresh();
        }

        public void W103SideSchemeDefeated(Card scheme)
        {
            if (scheme == null || scheme.Def == null) return;
            PlayerState credit = CurrentDefeatCredit() ?? Active;
            switch (scheme.Def.Code)
            {
                case "56149": // 불굴의 결의 — 방패 장착 후 격파한 플레이어를 상대로 활성화
                    if (!IsTextBlanked(scheme) && Villain != null && !GameEnded)
                    {
                        W103AttachCapShield(Villain, "불굴의 결의");
                        Say($"불굴의 결의: 캡틴 아메리카가 {Josa.Eul(credit.Label)} 상대로 활성화합니다.");
                        using (As(credit))
                        {
                            if (Form == Form.Hero) VillainAttacks("불굴의 결의");
                            else VillainScheming("불굴의 결의");
                        }
                    }
                    break;
                case "56154": // 뉴 어벤저스 — 버린 더미 하수인 전부 섞어 넣기
                {
                    var minions = EncounterDiscard
                        .Where(c => c.Def != null && c.Def.Kind == CardType.Minion).ToList();
                    foreach (Card m in minions)
                    {
                        EncounterDiscard.Remove(m);
                        ResetCard(m);
                        m.Zone = Zone.EncounterDeck;
                        EncounterDeck.Add(m);
                    }
                    if (minions.Count > 0)
                    {
                        Shuffle(EncounterDeck);
                        Say($"뉴 어벤저스: 조우 버린 카드 더미의 하수인 {minions.Count}명을 조우 덱에 섞어 넣습니다.");
                    }
                    break;
                }
                case "56159": // 시크릿 어벤저스 — 맨 위 5장에서 찾아 뒷면 부스트
                    W103SearchTopLeaderBoost(5, "시크릿 어벤저스");
                    break;
                case "56198": // 클록과 대거 — 적 리더 치료 3 + 강인함
                    if (Villain != null)
                    {
                        Heal(Villain, 3);
                        AddStatus(Villain, Status.Tough, "클록과 대거");
                    }
                    break;
                case "56206a": // 편 가르기 — 맨 위 5장에서 1[per_hero]장 나눠주고 뒤집기
                    W103ChoosingSidesDefeated(scheme);
                    break;
            }
            Ui.Refresh();
        }

        /// <summary>편 가르기 강제 반응 — 나눠준 뒤 뒤집어 의무(이젠 사적인 일이야)로 선 플레이어에게.</summary>
        public void W103ChoosingSidesDefeated(Card scheme)
        {
            foreach (PlayerState p in LivingPlayersFromFirst())
                W103SearchTopDealFacedown(5, p, "편 가르기");
            SideSchemes.Remove(scheme);
            EncounterDiscard.Remove(scheme);
            ResetCard(scheme);
            scheme.Def = CardDatabase.Get("56206b");
            PlayerState first = Players[Math.Max(0, Math.Min(Players.Count - 1, FirstPlayerIndex))];
            scheme.Zone = Zone.Play;
            scheme.Owner = first;
            if (!first.Play.Contains(scheme)) first.Play.Add(scheme);
            Say($"편 가르기: 카드를 뒤집어 '이젠 사적인 일이야'를 선 플레이어({first.Label})에게 줍니다.");
            Ui.Refresh();
        }

        // ────────────────────────────────────────── 배반

        public void W103Treachery(Card treachery)
        {
            if (treachery == null || treachery.Def == null) return;
            bool hero = Form == Form.Hero;
            switch (treachery.Def.Code)
            {
                case "56146": // 방패 방어 — 방패 있으면 강인함+부스트, 없으면 장착+부스트
                    if (W103CapShieldHost == Villain && Villain != null)
                    {
                        AddStatus(Villain, Status.Tough, "방패 방어");
                        W103GiveLeaderFacedownBoost("방패 방어");
                    }
                    else
                    {
                        W103AttachCapShield(Villain, "방패 방어");
                        W103GiveLeaderFacedownBoost("방패 방어");
                    }
                    break;
                case "56147": // 방패 던지기
                    if (!hero)
                    {
                        Say("방패 던지기: 캡틴 아메리카가 암약합니다.");
                        VillainScheming("방패 던지기");
                    }
                    else if (W103CapShieldHost == Villain)
                    {
                        Say("방패 던지기: 당신이 조종하는 각 캐릭터에게 피해 2점을 줍니다.");
                        foreach (Card c in W103ControlledCharacters())
                        {
                            if (GameEnded) return;
                            DealDamage(c, 2, false, "방패 던지기");
                        }
                    }
                    else W103AttachCapShield(Villain, "방패 던지기");
                    break;
                case "56148": // 영웅적 일격
                    if (!hero) W103DiscardAllyOrUpgrade("영웅적 일격");
                    else
                    {
                        Say("영웅적 일격: 캡틴 아메리카가 당신을 공격합니다. 피해를 준 캐릭터는 기절합니다.");
                        VillainAttacks("영웅적 일격", stunOnDamage: true);
                    }
                    break;
                case "56153": // 자유의 투사(뉴 어벤저스)
                case "56157": // 자유의 투사(시크릿 어벤저스)
                    W103FreedomFighters(Minions.ToList());
                    break;
                case "56158": // 편 바꾸기 — 동료 버리기, 없으면 쇄도
                {
                    Card ally = W103DiscardAlly("편 바꾸기");
                    if (ally == null)
                    {
                        Say("편 바꾸기: 버릴 동료가 없어 쇄도를 얻습니다.");
                        Surge("편 바꾸기");
                    }
                    // 대전 모드 적 팀 영입은 아군 리더 자리가 있을 때만 의미가 있어 협동에서는 버리기로 끝난다.
                    break;
                }
                case "56163": // 임페리우스 렉스!
                {
                    Card namor = Minions.FirstOrDefault(m => W103Code(m, "56160"));
                    if (namor != null)
                    {
                        Say("임페리우스 렉스!: 네이머가 당신을 상대로 활성화합니다.");
                        MinionActivation(namor);
                    }
                    else
                    {
                        Say("임페리우스 렉스!: 적 리더가 당신을 상대로 활성화합니다.");
                        W103LeaderActivates("임페리우스 렉스!");
                    }
                    break;
                }
                case "56166": // 아틀란티스인 — 덱 맨 위 3장, 종류 수만큼 위협/간접 피해
                {
                    var gone = DiscardTopCards(3, "아틀란티스인");
                    int types = gone.Where(c => c.Def != null)
                        .Select(c => c.Def.Kind).Distinct().Count();
                    if (types > 0)
                    {
                        if (!hero)
                        {
                            Say($"아틀란티스인: 서로 다른 카드 종류 {types}가지만큼 메인 음모에 위협 {types}개를 놓습니다.");
                            PlaceThreat(MainScheme, types, "아틀란티스인");
                        }
                        else
                        {
                            Say($"아틀란티스인: 서로 다른 카드 종류 {types}가지만큼 간접 피해 {types}점을 받습니다.");
                            AssignDamage(types, "아틀란티스인");
                        }
                    }
                    break;
                }
                case "56176": // 페로몬 — 기절+혼란, 기술 카운터 1
                    AddStatus(Identity, Status.Stunned, "페로몬");
                    AddStatus(Identity, Status.Confused, "페로몬");
                    W103PlaceSkillCounters(1, "페로몬");
                    break;
                case "56177": // 베놈 블라스트
                    if (!hero)
                    {
                        Say("베놈 블라스트: 쇄도를 얻습니다.");
                        Surge("베놈 블라스트");
                    }
                    else
                    {
                        Say("베놈 블라스트: 스파이더우먼이 당신을 공격합니다.");
                        W103VenomBlastAttack = true;
                        VillainAttacks("베놈 블라스트");
                    }
                    break;
                case "56178": // 눈에 띄지 않기 — 최고 비용 카드 버리기 또는 암약
                {
                    var controlled = Play.Where(c => c.Def != null && !c.Def.Permanent &&
                        c.Def.Kind != CardType.Obligation).ToList();
                    bool discard = false;
                    if (controlled.Count > 0)
                    {
                        discard = W103Ask("눈에 띄지 않기",
                            "비용이 가장 높은 조종 카드 1장을 버리겠습니까? 넘어가면 스파이더우먼이 암약합니다.",
                            "56178", "버린다");
                    }
                    if (discard)
                    {
                        int maxCost = controlled.Max(c => Math.Max(0, c.Def.Cost));
                        var pool = controlled.Where(c => Math.Max(0, c.Def.Cost) == maxCost).ToList();
                        Card pick = pool.Count == 1 ? pool[0]
                            : PickCharacter("눈에 띄지 않기 — 버릴 카드", pool, true) ?? pool[0];
                        Say($"눈에 띄지 않기: 비용이 가장 높은 {Josa.QEul(pick.Name)} 버립니다.");
                        DiscardFromPlay(pick, "눈에 띄지 않기");
                    }
                    else
                    {
                        Say("눈에 띄지 않기: 스파이더우먼이 암약합니다.");
                        VillainScheming("눈에 띄지 않기");
                    }
                    break;
                }
                case "56182": // 스펙태큘러! — 메인 음모 위협 2
                    PlaceThreat(MainScheme, 2, "스펙태큘러!");
                    if (W103OwnLeader != null)
                        W103OwnMainThreat = Math.Max(0, W103OwnMainThreat - 2);
                    break;
                case "56186": // 무고한 이들을 지켜라 — 리더+각 하수인 강인함, 이미 강인하면 쇄도
                {
                    bool leaderWasTough = Villain != null && Villain.Tough;
                    if (Villain != null) AddStatus(Villain, Status.Tough, "무고한 이들을 지켜라");
                    foreach (Card m in Minions.ToList())
                        AddStatus(m, Status.Tough, "무고한 이들을 지켜라");
                    if (leaderWasTough)
                    {
                        Say("무고한 이들을 지켜라: 적 리더가 이미 강인함 상태라 쇄도를 얻습니다.");
                        Surge("무고한 이들을 지켜라");
                    }
                    break;
                }
                case "56187": // 거리의 디펜더스
                case "56192":
                    W103StreetDefenders();
                    break;
                case "56197": // 라이트포스 — 적 리더 치료 3, 간접 피해 3
                    if (Villain != null) Heal(Villain, 3);
                    AssignDamage(3, "라이트포스");
                    break;
                case "56203": // 정당한 대의 — 적 리더 암약(+2인 이상 부스트 추가)
                    if (PlayerCount > 1) VillainExtraBoostCards += 1;
                    Say("정당한 대의: 적 리더가 암약합니다.");
                    VillainScheming("정당한 대의");
                    break;
                case "56204": // 어떤 대가를 치르더라도
                    if (!hero)
                    {
                        if (W103OwnLeader != null)
                        {
                            // 묶음3 B12 — 피해 수치는 현재 공격력(앞군 56126 기준).
                            Say("어떤 대가를 치르더라도: 적 리더가 당신의 리더를 공격합니다.");
                            DealDamage(W103OwnLeader, VillainAtk, false, "어떤 대가를 치르더라도");
                        }
                        else
                            // 묶음3 B12 결정(2026-12-25) — '당신의 리더' 참조 해결 불가라
                            // 무효다. 암약 대체 같은 본문에 없는 효과는 없다.
                            Say("어떤 대가를 치르더라도: 당신의 리더가 없어 해결할 수 없습니다. (협동 모드)");
                    }
                    else
                    {
                        Say("어떤 대가를 치르더라도: 적 리더가 당신을 공격합니다.");
                        VillainAttacks("어떤 대가를 치르더라도");
                    }
                    break;
                case "56205": // 정밀 타격 — 맨 위 5장에서 찾아 뒷면 조우 카드로
                    W103SearchTopDealFacedown(5, Active, "정밀 타격");
                    break;
            }
            Ui.Refresh();
        }

        /// <summary>자유의 투사 — 대상 하수인들의 부스트 능력을 해결, 없으면 쇄도.</summary>
        public bool W103FreedomFighters(List<Card> minions)
        {
            int resolved = 0;
            foreach (Card m in minions)
            {
                if (GameEnded) break;
                if (W103HasBoostAbility(m))
                {
                    Say($"자유의 투사: '{m.Name}'의 부스트 능력을 해결합니다.");
                    W103Boost(m, false);
                    resolved++;
                }
            }
            if (resolved == 0)
            {
                Say("자유의 투사: 해결한 부스트 능력이 없어 쇄도를 얻습니다.");
                Surge("자유의 투사");
                return false;
            }
            return true;
        }

        public static bool W103HasBoostAbility(Card c)
        {
            if (c == null || c.Def == null) return false;
            switch (c.Def.Code)
            {
                case "56150": case "56151": case "56152":
                case "56155": case "56156":
                case "56184": case "56185": case "56189": case "56190":
                case "56194": case "56195":
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>거리의 디펜더스 — 각 하수인 활성화, 없으면 적 리더 활성화(부스트 없음).</summary>
        public void W103StreetDefenders()
        {
            if (Minions.Count == 0)
            {
                Say("거리의 디펜더스: 하수인이 없어 적 리더가 당신을 상대로 활성화합니다. (부스트 카드 없음)");
                W103LeaderActivatesNoBoost("거리의 디펜더스");
                return;
            }
            foreach (Card m in Minions.ToList())
            {
                if (GameEnded || !Minions.Contains(m)) continue;
                PlayerState engaged = m.EngagedWith ?? Active;
                Say($"거리의 디펜더스: {Josa.QIga(m.Name)} {Josa.Eul(engaged.Label)} 상대로 활성화합니다. (부스트 카드 없음)");
                // 구간57 E3 — 악당 하수인도 이 활성화에는 부스트 카드를 주지 않는다.
                // 활성화가 취소돼 플래그가 남으면 다음 활성화로 새지 않게 거둔다.
                W84SkipMinionBoost = m;
                using (As(engaged)) MinionActivation(m);
                if (W84SkipMinionBoost == m) W84SkipMinionBoost = null;
            }
        }

        /// <summary>적 리더 활성화 — 히어로면 공격, 일상이면 암약.</summary>
        public void W103LeaderActivates(string source)
        {
            if (Form == Form.Hero) VillainAttacks(source);
            else VillainScheming(source);
        }

        /// <summary>적 리더 활성화(부스트 카드 없음) — 묶음3 B13: 공격·암약 모두
        /// 부스트를 주지 않는다(거리의 디펜더스 56187·56192, 번개 같은 정의와 동일 문구).</summary>
        public void W103LeaderActivatesNoBoost(string source)
        {
            if (Form == Form.Hero) Wave2SkipBoostForAttack = true;
            else SkipBoostForScheme = true;
            W103LeaderActivates(source);
        }

        // ────────────────────────────────────────── ★부스트

        public void W103Boost(Card boost, bool attackDealtDamage)
        {
            if (boost == null || boost.Def == null) return;
            switch (boost.Def.Code)
            {
                case "56144": // 캡의 헬멧
                case "56145": // 슈퍼 솔저 세럼
                case "56175": // 감염 면역
                    Say($"{boost.Name}: 부스트로 공개되어 이 카드를 공개합니다.");
                    W103RevealFound(boost, boost.Name);
                    break;
                case "56150": // 팔콘 — 혼란, 이미 혼란이면 [boost][boost](아이콘은 데이터/훅)
                    if (!Identity.Confused && !Identity.PendingConfuse)
                        AddStatus(Identity, Status.Confused, "팔콘");
                    else Say("팔콘: 이미 혼란 상태라 이 카드는 [boost][boost]를 얻습니다.");
                    break;
                case "56151": // 헤라클레스 — 기절, 이미 기절이면 [boost][boost]
                    if (!Identity.Stunned && !Identity.PendingStun)
                        AddStatus(Identity, Status.Stunned, "헤라클레스");
                    else Say("헤라클레스: 이미 기절 상태라 이 카드는 [boost][boost]를 얻습니다.");
                    break;
                case "56152": // 골리앗 — 적 리더 강인함, 이미 강인하면 [boost][boost]
                    if (Villain != null && !Villain.Tough)
                        AddStatus(Villain, Status.Tough, "골리앗");
                    else Say("골리앗: 적 리더가 이미 강인함 상태라 이 카드는 [boost][boost]를 얻습니다.");
                    break;
                case "56153": // 자유의 투사 — 당신과 교전 중인 각 하수인의 부스트 능력
                case "56157":
                    W103FreedomFighters(Minions.Where(m => m.EngagedWith == Active).ToList());
                    break;
                case "56155": // 블랙 팬서 — 조종하는 각 업그레이드 소진
                    foreach (Card u in Play.Where(c => c.Def != null &&
                                 c.Def.Kind == CardType.Upgrade && !c.Exhausted).ToList())
                    {
                        u.Exhausted = true;
                        Say($"블랙 팬서: {Josa.QEul(u.Name)} 소진합니다.");
                    }
                    break;
                case "56156": // 스펙트럼 — 조종하는 캐릭터 1명 소진
                    W103ExhaustControlledCharacter("스펙트럼");
                    break;
                case "56163": // 임페리우스 렉스! — 활성화하는 적에게 부스트 추가
                    // 구간57 E4 — 추가 부스트는 ExtraBoostCount가 같은 배치에서 뽑는다.
                    // VillainExtraBoostCards에 쌓으면 다음 활성화로 이월돼 틀린다.
                    Say("임페리우스 렉스!: 활성화하는 적에게 부스트 카드를 1장 추가로 줍니다.");
                    break;
                case "56176": // 페로몬 — 기절, 이미 기절이면 혼란
                    if (!Identity.Stunned && !Identity.PendingStun)
                        AddStatus(Identity, Status.Stunned, "페로몬");
                    else AddStatus(Identity, Status.Confused, "페로몬");
                    break;
                case "56178": // 눈에 띄지 않기 — 상태 카드마다 [boost](아이콘은 훅)
                    Say($"눈에 띄지 않기: 아이덴티티의 상태 카드 수만큼 [boost]를 얻습니다. (기절 {(Identity.Stunned ? 1 : 0)}·혼란 {(Identity.Confused ? 1 : 0)}·강인함 {(Identity.Tough ? 1 : 0)})");
                    break;
                case "56181": // 얽혀 버림 — 스파이더맨이 있으면 공개
                    if (Minions.Any(m => W103Code(m, "56180")))
                    {
                        Say("얽혀 버림: 스파이더맨 하수인이 플레이에 있어 이 카드를 공개합니다.");
                        W103RevealFound(boost, "얽혀 버림");
                    }
                    break;
                case "56184": // 루크 케이지
                    if (W103OwnLeader != null) AddStatus(W103OwnLeader, Status.Stunned, "루크 케이지");
                    else AddStatus(Identity, Status.Stunned, "루크 케이지");
                    break;
                case "56185": // 제시카 존스
                    if (W103OwnLeader != null) AddStatus(W103OwnLeader, Status.Confused, "제시카 존스");
                    else AddStatus(Identity, Status.Confused, "제시카 존스");
                    break;
                case "56189": // 데어데블
                    W103ExhaustControlledCharacter("데어데블");
                    break;
                case "56190": // 아이언 피스트 — 적 리더가 당신의 리더 공격(부스트 없음)
                    if (W103OwnLeader != null && Villain != null)
                    {
                        Say("아이언 피스트: 적 리더가 당신의 리더를 공격합니다. (부스트 카드 없음)");
                        DealDamage(W103OwnLeader, Villain.Def.Atk, false, "아이언 피스트");
                    }
                    else Say("아이언 피스트: 당신의 리더가 없어 효과가 없습니다. (협동 모드)");
                    break;
                case "56191": // 저항군 투사 — 당신과 교전 중인 하수인에게 장착
                {
                    var engaged = Minions.Where(m => m.EngagedWith == Active).ToList();
                    if (engaged.Count == 0)
                    {
                        Say("저항군 투사: 당신과 교전 중인 하수인이 없습니다.");
                        break;
                    }
                    Card host = engaged.Count == 1 ? engaged[0]
                        : PickCharacter("저항군 투사 — 장착할 하수인", engaged, true) ?? engaged[0];
                    boost.Zone = Zone.Play;
                    boost.Host = host;
                    boost.Owner = Active;
                    host.Attachments.Add(boost);
                    Say($"저항군 투사가 '{host.Name}'에게 장착됩니다. (체력 +4, 확고)");
                    break;
                }
                case "56194": // 클록 — 대거가 있으면 클록 공개, 없으면 음모 위협 1
                    if (Minions.Any(m => W103Code(m, "56195")))
                    {
                        Card cloak = W103FindEncounter(c => W103Code(c, "56194"));
                        if (cloak != null) W103RevealFound(cloak, "클록");
                        else Say("클록: 조우 덱과 버린 카드 더미에서 클록을 찾지 못했습니다.");
                    }
                    else W103PlaceThreatOnSchemeChoice(1, "클록");
                    break;
                case "56195": // 대거 — 클록이 있으면 대거 공개, 없으면 조종 캐릭터 피해 1
                    if (Minions.Any(m => W103Code(m, "56194")))
                    {
                        Card dagger = W103FindEncounter(c => W103Code(c, "56195"));
                        if (dagger != null) W103RevealFound(dagger, "대거");
                        else Say("대거: 조우 덱과 버린 카드 더미에서 대거를 찾지 못했습니다.");
                    }
                    else W103DamageControlledCharacter(1, "대거");
                    break;
                case "56205": // 정밀 타격 — 팀 플레이어마다 [boost](아이콘은 훅)
                    Say($"정밀 타격: 당신의 팀의 플레이어 {PlayerCount}명만큼 [boost]를 얻습니다.");
                    break;
            }
            Ui.Refresh();
        }

        /// <summary>부스트 아이콘 추가분 — 상태 카드/플레이어 수 비례 ★부스트.</summary>
        public int W103ExtraBoostIcons(Card boost)
        {
            if (boost == null || boost.Def == null) return 0;
            switch (boost.Def.Code)
            {
                case "56150": return Identity != null && (Identity.Confused || Identity.PendingConfuse) ? 2 : 0;
                case "56151": return Identity != null && (Identity.Stunned || Identity.PendingStun) ? 2 : 0;
                case "56152": return Villain != null && Villain.Tough ? 2 : 0;
                case "56178":
                    if (Identity == null) return 0;
                    return (Identity.Stunned ? 1 : 0) + (Identity.Confused ? 1 : 0) +
                           (Identity.Tough ? 1 : 0);
                case "56205": return PlayerCount;
                default: return 0;
            }
        }

        // ────────────────────────────────────────── 공용 선택 헬퍼

        /// <summary>Active 플레이어가 조종하는 캐릭터(아이덴티티+동료).</summary>
        public List<Card> W103ControlledCharacters()
        {
            var list = new List<Card>();
            if (Identity != null) list.Add(Identity);
            list.AddRange(Play.Where(c => c.Def != null && c.Def.Kind == CardType.Ally));
            return list;
        }

        public void W103ExhaustControlledCharacter(string source)
        {
            var ready = W103ControlledCharacters().Where(c => !c.Exhausted).ToList();
            if (ready.Count == 0)
            {
                Say($"{source}: 소진할 수 있는 조종 캐릭터가 없습니다.");
                return;
            }
            Card pick = ready.Count == 1 ? ready[0]
                : PickCharacter(source + " — 소진할 캐릭터", ready, true) ?? ready[0];
            pick.Exhausted = true;
            Say($"{source}: {Josa.QEul(pick.Name)} 소진합니다.");
            Ui.Refresh();
        }

        public void W103DamageControlledCharacter(int amount, string source)
        {
            var chars = W103ControlledCharacters();
            if (chars.Count == 0) return;
            Card pick = chars.Count == 1 ? chars[0]
                : PickCharacter(source + $" — 피해 {amount}점을 받을 캐릭터", chars, true) ?? chars[0];
            DealDamage(pick, amount, false, source);
        }

        public void W103PlaceThreatOnSchemeChoice(int amount, string source)
        {
            var schemes = new List<Card>();
            if (MainScheme != null) schemes.Add(MainScheme);
            schemes.AddRange(SideSchemes);
            if (schemes.Count == 0) return;
            Card pick = schemes.Count == 1 ? schemes[0]
                : PickCharacter(source + $" — 위협 {amount}개를 놓을 음모", schemes, true) ?? schemes[0];
            PlaceThreat(pick, amount, source);
            if (W103OwnLeader != null)
                W103OwnMainThreat = Math.Max(0, W103OwnMainThreat - amount);
        }

        /// <summary>조종하는 동료 1명을 버린다. 버린 동료를 돌려준다(없으면 null).</summary>
        public Card W103DiscardAlly(string source)
        {
            var allies = Play.Where(c => c.Def != null && !c.Def.Permanent && c.Def.Kind == CardType.Ally).ToList(); // 영속 제외
            if (allies.Count == 0) return null;
            Card pick = allies.Count == 1 ? allies[0]
                : PickCharacter(source + " — 버릴 동료", allies, true) ?? allies[0];
            Say($"{source}: 동료 {Josa.QEul(pick.Name)} 버립니다.");
            DiscardFromPlay(pick, source);
            return pick;
        }

        public void W103DiscardAllyOrUpgrade(string source)
        {
            var pool = Play.Where(c => c.Def != null && !c.Def.Permanent &&
                (c.Def.Kind == CardType.Ally || c.Def.Kind == CardType.Upgrade)).ToList();
            if (pool.Count == 0)
            {
                Say($"{source}: 버릴 동료나 업그레이드가 없습니다.");
                return;
            }
            Card pick = pool.Count == 1 ? pool[0]
                : PickCharacter(source + " — 버릴 동료/업그레이드", pool, true) ?? pool[0];
            Say($"{source}: {Josa.QEul(pick.Name)} 버립니다.");
            DiscardFromPlay(pick, source);
        }

        // ────────────────────────────────────────── 리더 플레이어 카드(56207~56214)

        /// <summary>플레이 조건 — 아군 리더 전용 카드는 협동 모드에서도 낼 수 있게 근사 허용한다.</summary>
        public string W103PlayBlock(Card card)
        {
            if (card == null || card.Def == null) return null;
            switch (card.Def.Code)
            {
                case "56209": // 캡의 영입 — 당신과 교전 중인 하수인이 있어야 한다
                    return Minions.Any(m => m.EngagedWith == Active)
                        ? null : "캡의 영입: 당신과 교전 중인 하수인이 없습니다.";
                case "56211": // 이중 첩자 — 메인 음모에 위협이 있어야 한다
                    return Threat > 0 ? null : "이중 첩자: 메인 음모에 제거할 위협이 없습니다.";
                default:
                    return null;
            }
        }

        public void W103PlayerEvent(Card card, PaymentResult pay)
        {
            if (card == null || card.Def == null || GameEnded) return;
            switch (card.Def.Code)
            {
                case "56208": // 비겁하게 싸우기 — 아군 캡 리더가 적 리더 공격
                {
                    int atk = W103OwnLeader != null && W103IsCapLeader(W103OwnLeader)
                        ? W103OwnLeader.Def.Atk : 2;
                    Say($"비겁하게 싸우기: 당신의 캡틴 아메리카 리더가 적 리더를 공격합니다. (공격력 {atk})" +
                        (W103OwnLeader == null ? " (협동 모드 근사: 피해로 해결)" : ""));
                    if (Villain != null) DealDamage(Villain, atk, false, "비겁하게 싸우기");
                    if (pay != null && pay.HasType("physical") && Villain != null && !GameEnded)
                    {
                        Say("비겁하게 싸우기: [physical] 자원을 지불해 적 리더를 기절시킵니다.");
                        AddStatus(Villain, Status.Stunned, "비겁하게 싸우기");
                    }
                    break;
                }
                case "56209": // 캡의 영입 — 교전 하수인을 적 팀 플레이어와 교전
                {
                    var engaged = Minions.Where(m => m.EngagedWith == Active).ToList();
                    if (engaged.Count == 0)
                    {
                        Say("캡의 영입: 당신과 교전 중인 하수인이 없습니다.");
                        break;
                    }
                    Card minion = engaged.Count == 1 ? engaged[0]
                        : PickCharacter("캡의 영입 — 옮길 하수인", engaged, true) ?? engaged[0];
                    PlayerState other = Players.FirstOrDefault(p => p != Active && !p.Defeated);
                    if (other == null)
                    {
                        Say("캡의 영입: 적 팀 플레이어가 없어 하수인은 그대로 교전합니다. (협동 1인 근사)");
                        break;
                    }
                    minion.EngagedWith = other;
                    Say($"캡의 영입: '{minion.Name}' 하수인이 {Josa.Wa(other.Label)} 교전합니다.");
                    break;
                }
                case "56211": // 이중 첩자 — 메인 위협 2 제거, 아군 리더 메인에 2
                    RemoveThreat(MainScheme, 2, "이중 첩자");
                    if (W103OwnLeader != null)
                    {
                        W103OwnMainThreat += 2;
                        Say($"이중 첩자: 당신의 리더의 메인 음모에 위협 2개를 놓습니다. (위협 {W103OwnMainThreat})");
                    }
                    else Say("이중 첩자: 당신의 리더가 없어 위협을 놓을 메인 음모가 없습니다. (협동 모드 근사)");
                    break;
                case "56212": // 스파이더 블라스트 — 아군 스파이더우먼 리더가 적 리더 공격
                {
                    int atk = W103OwnLeader != null && W103IsSpiderWomanLeader(W103OwnLeader)
                        ? W103OwnLeader.Def.Atk : 2;
                    Say($"스파이더 블라스트: 당신의 스파이더우먼 리더가 적 리더를 공격합니다. (공격력 {atk})" +
                        (W103OwnLeader == null ? " (협동 모드 근사: 피해로 해결)" : ""));
                    if (Villain != null) DealDamage(Villain, atk, false, "스파이더 블라스트");
                    if (pay != null && pay.HasType("mental") && Villain != null && !GameEnded)
                    {
                        Say("스파이더 블라스트: [mental] 자원을 지불해 적 리더를 혼란시킵니다.");
                        AddStatus(Villain, Status.Confused, "스파이더 블라스트");
                    }
                    break;
                }
            }
            Ui.Refresh();
        }

        /// <summary>
        /// 업그레이드 등장 — 아니, 네가 비켜!(56207)는 플레이 영역에 놓이고,
        /// 맞히기 힘든 상대(56213)는 아군 스파이더우먼 리더에게 장착한다.
        /// 협동 모드에서는 아이덴티티에게 장착하는 것으로 근사한다.
        /// </summary>
        public void W103UpgradePlayed(Card card)
        {
            if (card == null || card.Def == null) return;
            if (W103Code(card, "56213"))
            {
                Card host = W103OwnLeader != null && W103IsSpiderWomanLeader(W103OwnLeader)
                    ? W103OwnLeader : Identity;
                if (host != null && !host.Attachments.Contains(card))
                {
                    Play.Remove(card);
                    card.Host = host;
                    card.Zone = Zone.Play;
                    host.Attachments.Add(card);
                    Say($"맞히기 힘든 상대가 '{host.Name}'에게 장착됩니다." +
                        (host == Identity ? " (협동 모드 근사: 아이덴티티에게 장착)" : ""));
                    AddStatus(host, Status.Tough, "맞히기 힘든 상대");
                }
            }
            Ui.Refresh();
        }

        /// <summary>
        /// 맞히기 힘든 상대(56213) 강제 반응 — 장착된 스파이더우먼이 공격을 해결한 뒤
        /// 멋진 기교에 기술 카운터 2개, 이 카드 버리기. 아군 리더 공격 뒤 훅에서 부른다.
        /// </summary>
        public void W103AfterOwnLeaderAttack()
        {
            if (W103OwnLeader == null) return;
            Card upgrade = W103OwnLeader.Attachments.FirstOrDefault(a => W103Code(a, "56213"));
            if (upgrade == null || IsTextBlanked(upgrade)) return;
            Card finesse = W103OwnLeader.Attachments.FirstOrDefault(a => W103Code(a, "56174"));
            if (finesse != null)
            {
                finesse.Counters = Math.Min(3, finesse.Counters + 2);
                Say($"맞히기 힘든 상대: 멋진 기교에 기술 카운터 2개를 놓습니다. (기술 카운터 {finesse.Counters}개)");
            }
            W103OwnLeader.Attachments.Remove(upgrade);
            upgrade.Host = null;
            ResetCard(upgrade);
            PlayerState owner = upgrade.Owner ?? Active;
            owner.Discard.Add(upgrade);
            upgrade.Zone = Zone.Discard;
            Say("맞히기 힘든 상대: 이 카드를 버립니다.");
            Ui.Refresh();
        }
    }
}
