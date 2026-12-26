using System;
using System.Collections.Generic;
using System.Linq;

namespace MarvelChampionsPC.Engine
{
    /// <summary>
    /// Wave 10 구간 D — 신서조이드 스맥다운 카드별 효과 본체.
    /// 등록은 Cards/Handlers/Wave104Handlers.cs, 공용 상태·훅은 Wave104.cs.
    /// 협동 모드 기준: 적 리더 = 빌런, 당신의 리더는 없다(W104OwnLeader == null).
    /// "당신의 리더" 문구는 리더가 없는 경우로 해결하고, 대전 모드 전용 부분은
    /// 아군 리더 자리가 채워졌을 때 그대로 동작한다.
    /// </summary>
    public sealed partial class Game
    {
        // ────────────────────────────────────────── 리더·메인 음모 공개

        /// <summary>리더 II/IV 공개될 때 — 각 플레이어에게 조우 카드, 이번 단계 피해 면역.</summary>
        public void W104LeaderRevealed(Card leader)
        {
            if (leader == null || IsTextBlanked(leader)) return;
            string code = leader.Def.Code;
            if (code != "57002" && code != "57004" && code != "57041" && code != "57043") return;
            W104LeaderDamageImmuneThisPhase = true;
            W104LeaderDamageImmuneStamp = W71PhaseStamp;
            Say($"{leader.Name}: 공개될 때 — 각 플레이어에게 조우 카드 1장을 나눠줍니다. {Josa.Eun(leader.Name)} 이번 단계 동안 피해를 받지 않습니다.");
            foreach (PlayerState p in LivingPlayersFromFirst())
            {
                Card top = TopEncounter();
                if (top == null) break;
                EncounterDeck.Remove(top);
                W104GiveFacedown(top, p, leader.Name);
            }
            Ui.Refresh();
        }

        // ────────────────────────────────────────── 장착

        public bool W104Attach(Card attachment)
        {
            if (attachment == null || attachment.Def == null) return false;
            string code = attachment.Def.Code;
            switch (code)
            {
                case "57007": // 초인적 힘 — 쉬헐크에게
                case "57008": // 집중된 분노 — 쉬헐크에게
                case "57047": // 태양 보석 — 비전에게
                case "57048": // 비전의 망토 — 비전에게
                case "57049": // 질량 증가 — 비전에게
                case "57050": // 밀도 제어 — 비전에게(쇄도)
                    AttachToVillain(attachment);
                    if (code == "57050" && !IsTextBlanked(attachment)) Surge("밀도 제어");
                    return true;
                case "57046a": // 밀집 — 비전에게(영속, 질량 형태)
                case "57046b": // 비실체 — 비전에게(영속, 질량 형태)
                {
                    Card mass = W104MassForm;
                    if (mass != null && mass != attachment)
                    {
                        // 질량 형태는 1장만 — 이미 있으면 그 면으로 뒤집고 이 카드는 버린다.
                        W104FlipMassFormTo(code, attachment.Name);
                        ResetCard(attachment);
                        ToEncounterDiscard(attachment);
                        return true;
                    }
                    attachment.Zone = Zone.Play;
                    attachment.Host = Villain;
                    attachment.Owner = Active;
                    if (Villain != null && !Villain.Attachments.Contains(attachment))
                        Villain.Attachments.Add(attachment);
                    Say($"비전의 질량 형태가 '{attachment.Name}' 면으로 장착됩니다.");
                    Ui.Refresh();
                    return true;
                }
                case "57023": // 태스크마스터의 검 — 태스크마스터, 없으면 적 리더
                case "57024": // 태스크마스터의 방패 — 태스크마스터, 없으면 적 리더
                {
                    Card taskmaster = Minions.FirstOrDefault(m => W104Code(m, "57022"));
                    Card host = taskmaster ?? Villain;
                    if (host == null) return false;
                    attachment.Zone = Zone.Play;
                    attachment.Host = host;
                    attachment.Owner = Active;
                    host.Attachments.Add(attachment);
                    Say($"{Josa.QIga(attachment.Name)} '{host.Name}'에게 장착됩니다.");
                    Ui.Refresh();
                    return true;
                }
                case "57029": // 매드 잭의 발판 — 적 팀이 선택한 하수인, 없으면 쇄도
                {
                    if (Minions.Count == 0)
                    {
                        Say("매드 잭의 발판: 장착할 하수인이 없어 쇄도를 얻습니다.");
                        ResetCard(attachment);
                        ToEncounterDiscard(attachment);
                        Surge("매드 잭의 발판");
                        return true;
                    }
                    // 근사: 적 팀의 선택을 플레이어가 대신 고른다.
                    Card host = Minions.Count == 1 ? Minions[0]
                        : PickCharacter("매드 잭의 발판 — 장착할 하수인", Minions.ToList(), true) ?? Minions[0];
                    attachment.Zone = Zone.Play;
                    attachment.Host = host;
                    attachment.Owner = Active;
                    host.Attachments.Add(attachment);
                    // 잔존 근사 11 — 57029 +4는 MaxHp 게터 동적 보정
                    Say($"매드 잭의 발판이 '{host.Name}'에게 장착됩니다. (체력 +4, 확고)");
                    Ui.Refresh();
                    return true;
                }
                case "57066": // 초승달 다트 — 문 나이트, 없으면 적 리더
                {
                    Card moon = Minions.FirstOrDefault(m => W104Code(m, "57065"));
                    Card host = moon ?? Villain;
                    if (host == null) return false;
                    attachment.Zone = Zone.Play;
                    attachment.Host = host;
                    attachment.Owner = Active;
                    host.Attachments.Add(attachment);
                    Say($"{Josa.QIga(attachment.Name)} '{host.Name}'에게 장착됩니다.");
                    Ui.Refresh();
                    return true;
                }
            }
            return false;
        }

        // ────────────────────────────────────────── 클릭 행동(장착·의무)

        public bool W104IsActivatable(Card c) => c != null && c.Def != null &&
            (W104Code(c, "57023") || W104Code(c, "57024") ||
             W104Code(c, "57039b") || W104Code(c, "57081b") ||
             W104Code(c, "57072"));

        /// <summary>ActivateCardCore 훅 — 검/방패 히어로 행동 · 이젠 사적인 일이야 · 피의 빚 일상 행동.</summary>
        public bool W104CardAction(Card c)
        {
            if (c == null || c.Def == null || GameEnded) return false;
            string code = c.Def.Code;
            if (code == "57023" || code == "57024")
            {
                if (Form != Form.Hero)
                {
                    Say($"{c.Name}: 히어로 행동이라 히어로 형태에서만 발동할 수 있습니다.");
                    Ui.Sound(SoundKind.Deny);
                    return true;
                }
                if (!W104SpendMix("mp", c.Name, code)) return true;
                W104DiscardAttachment(c, c.Name);
                return true;
            }
            if (code == "57039b" || code == "57081b")
            {
                W104NowItsPersonal(c);
                return true;
            }
            if (code == "57072")
            {
                if (Form != Form.AlterEgo)
                {
                    Say("피의 빚: 일상 행동이라 일상 형태에서만 발동할 수 있습니다.");
                    Ui.Sound(SoundKind.Deny);
                    return true;
                }
                DiscardTopCards(8, "피의 빚");
                Play.Remove(c);
                ResetCard(c);
                ToEncounterDiscard(c);
                Say("피의 빚: 덱 맨 위 카드 8장을 버리고 이 카드를 버립니다.");
                Ui.Refresh();
                return true;
            }
            return false;
        }

        /// <summary>이젠 사적인 일이야 행동 — 게임에서 제거, 각 플레이어가 리더 플레이어 카드 2장 선택.</summary>
        public void W104NowItsPersonal(Card obligation)
        {
            if (obligation == null) return;
            // 묶음3 B7 — 취소 가능은 앞군(56128b) 기준: 확인 질문에서 취소하면 그대로 남는다.
            if (!W104Ask("이젠 사적인 일이야",
                    "행동: 이 카드를 게임에서 제거하고 각 플레이어가 리더의 따로 빼 둔 플레이어 카드 2장을 골라 손에 더하겠습니까?",
                    obligation.Def != null ? obligation.Def.Code : "57039b", "제거한다")) return;
            foreach (PlayerState p in Players)
                p.Play.Remove(obligation);
            ResetCard(obligation);
            obligation.Zone = Zone.Removed;
            Say("이젠 사적인 일이야: 이 카드를 게임에서 제거합니다. 각 플레이어는 따로 빼 둔 리더 플레이어 카드 중 2장을 골라 손에 더합니다.");
            if (W104SetAsidePlayerCards.Count == 0)
                Say("이젠 사적인 일이야: 따로 빼 둔 리더 플레이어 카드가 없어 아무것도 받지 못합니다.");
            foreach (PlayerState p in LivingPlayersFromFirst())
            {
                for (int i = 0; i < 2 && W104SetAsidePlayerCards.Count > 0; i++)
                {
                    Card pick;
                    using (As(p))
                    {
                        pick = W104SetAsidePlayerCards.Count == 1
                            ? W104SetAsidePlayerCards[0]
                            : PickCharacter($"이젠 사적인 일이야 — {Josa.Iga(p.Label)} 손에 더할 카드",
                                W104SetAsidePlayerCards.ToList()) ?? W104SetAsidePlayerCards[0];
                    }
                    W104SetAsidePlayerCards.Remove(pick);
                    pick.Zone = Zone.Hand;
                    pick.Owner = p;
                    EnterHand(p, pick);
                    Say($"이젠 사적인 일이야: {Josa.Iga(p.Label)} {Josa.QEul(pick.Name)} 손에 더합니다.");
                }
            }
            Ui.Refresh();
        }

        /// <summary>의무 공개 해결 — 이젠 사적인 일이야는 선 플레이어, 주문 시전·피의 빚은 공개한 플레이어 앞에 놓인다.</summary>
        public bool W104ResolveObligation(Card c)
        {
            if (c == null || c.Def == null) return false;
            if (W104Code(c, "57039b") || W104Code(c, "57081b"))
            {
                PlayerState first = Players[Math.Max(0, Math.Min(Players.Count - 1, FirstPlayerIndex))];
                c.Zone = Zone.Play;
                c.Owner = first;
                if (!first.Play.Contains(c)) first.Play.Add(c);
                Say($"의무 카드 '이젠 사적인 일이야'를 선 플레이어({first.Label})에게 줍니다. 행동으로 발동할 수 있습니다.");
                Ui.Refresh();
                return true;
            }
            if (W104Code(c, "57063") || W104Code(c, "57072"))
            {
                c.Zone = Zone.Play;
                c.Owner = Active;
                if (!Play.Contains(c)) Play.Add(c);
                Say($"의무 카드 {Josa.QIga(c.Name)} {Active.Label} 앞에 놓입니다.");
                Ui.Refresh();
                return true;
            }
            return false;
        }

        // ────────────────────────────────────────── 하수인 등장

        public void W104MinionRevealed(Card minion)
        {
            if (minion == null || IsTextBlanked(minion)) return;
            switch (minion.Def.Code)
            {
                case "57013": // S.H.I.E.L.D. 요원 — 메인 음모 위협 2
                    PlaceThreat(MainScheme, 2, "S.H.I.E.L.D. 요원");
                    break;
                case "57017": // 아틀라스 — 당신의 리더 기절, 없으면 당신 기절
                    if (W104OwnLeader != null) AddStatus(W104OwnLeader, Status.Stunned, "아틀라스");
                    else AddStatus(Identity, Status.Stunned, "아틀라스");
                    break;
                case "57018": // 송버드 — 당신의 리더 혼란, 없으면 당신 혼란
                    if (W104OwnLeader != null) AddStatus(W104OwnLeader, Status.Confused, "송버드");
                    else AddStatus(Identity, Status.Confused, "송버드");
                    break;
                case "57019": // 페넌스 — 당신의 리더 피해 2, 없으면 조종 캐릭터 피해 2
                    if (W104OwnLeader != null) DealDamage(W104OwnLeader, 2, false, "페넌스");
                    else W104DamageControlledCharacter(2, "페넌스");
                    break;
                case "57022": // 태스크마스터 — 당신을 상대로 활성화
                    Say("태스크마스터: 당신을 상대로 활성화합니다.");
                    MinionActivation(minion);
                    break;
                case "57027": // 광대 — 덱 3장, 종류마다 간접 피해 1
                {
                    var gone = DiscardTopCards(3, "광대");
                    int types = gone.Where(c => c.Def != null).Select(c => c.Def.Kind).Distinct().Count();
                    if (types > 0) W104IndirectDamage(types, "광대");
                    break;
                }
                case "57028": // 잭 오 랜턴 — 덱 3장, 종류마다 메인 위협 1
                {
                    var gone = DiscardTopCards(3, "잭 오 랜턴");
                    int types = gone.Where(c => c.Def != null).Select(c => c.Def.Kind).Distinct().Count();
                    if (types > 0) PlaceThreat(MainScheme, types, "잭 오 랜턴");
                    break;
                }
                case "57055": // 패트리어트 — 적 리더 강인함
                    if (Villain != null) AddStatus(Villain, Status.Tough, "패트리어트");
                    break;
                case "57056": // 호크아이 — 조종하는 업그레이드 버리기
                    W104DiscardControlledKind(CardType.Upgrade, "호크아이");
                    break;
                case "57057": // 스태처 — 조종하는 서포트 버리기
                    W104DiscardControlledKind(CardType.Support, "스태처");
                    break;
                case "57060": // 스피드 — 당신 기절, 이미 기절이면 아이덴티티 피해 2
                    if (!Identity.Stunned && !Identity.PendingStun)
                        AddStatus(Identity, Status.Stunned, "스피드");
                    else DealDamage(Identity, 2, false, "스피드");
                    break;
                case "57061": // 위칸 — 당신 혼란, 이미 혼란이면 메인 위협 2
                    if (!Identity.Confused && !Identity.PendingConfuse)
                        AddStatus(Identity, Status.Confused, "위칸");
                    else PlaceThreat(MainScheme, 2, "위칸");
                    break;
                case "57065": // 문 나이트 — 버린 더미 맨 위 배반의 공개될 때 해결
                    W104ResolveTopTreachery("문 나이트");
                    break;
                case "57069": // 야누스 — [[추적당함]]이면 활성화, 아니면 덱 2장 버리기
                case "57070": // 아미르 — [[추적당함]]이면 활성화, 아니면 덱 2장 버리기
                    if (HasTrait(Identity, "Hunted"))
                    {
                        Say($"{minion.Name}: 당신이 [[추적당함]] 특성을 가져 당신을 상대로 활성화합니다.");
                        MinionActivation(minion);
                    }
                    else DiscardTopCards(2, minion.Name);
                    break;
            }
            Ui.Refresh();
        }

        // 봇 전 조합(2026-12-26) — 문 나이트(57065)가 버린 더미 맨 위 배반
        // 십대 슈퍼히어로들(57058)을 해결하면 그 배반이 각 하수인의 공개될 때를
        // 다시 해결하고, 문 나이트가 같은 배반을 또 해결하는 무한 고리가 된다
        // (스택 오버플로로 프로세스 종료). 같은 배반 인스턴스가 이미 해결 중이면
        // 재진입을 끊는다 — 실물에서도 무한 반복이라 한 번만 해결하는 근사다.
        private readonly HashSet<Card> _w104ResolvingTopTreachery = new HashSet<Card>();

        /// <summary>조우 버린 더미에서 가장 위의 배반 카드를 찾아 공개될 때 능력을 해결한다.</summary>
        public void W104ResolveTopTreachery(string source)
        {
            Card treachery = EncounterDiscard
                .LastOrDefault(c => c.Def != null && c.Def.Kind == CardType.Treachery);
            if (treachery == null)
            {
                Say($"{source}: 조우 버린 카드 더미에 배반 카드가 없습니다.");
                return;
            }
            if (!_w104ResolvingTopTreachery.Add(treachery))
            {
                Say($"{source}: '{treachery.Name}'의 공개될 때 능력이 이미 해결 중이라 무한 반복을 끊습니다.");
                return;
            }
            try
            {
                Say($"{source}: 조우 버린 카드 더미 맨 위 배반 '{treachery.Name}'의 공개될 때 능력을 해결합니다.");
                // 구간59 E3 — 표준·전문가 세트 배반도 해결되게 범용 디스패처를 쓴다.
                ResolveTreachery(treachery);
            }
            finally { _w104ResolvingTopTreachery.Remove(treachery); }
        }

        // ────────────────────────────────────────── 부가 음모 격파

        public void W104SideSchemeDefeated(Card scheme)
        {
            if (scheme == null || scheme.Def == null) return;
            PlayerState credit = CurrentDefeatCredit() ?? Active;
            switch (scheme.Def.Code)
            {
                case "57026": // 태스크마스터의 아카데미 — 적 리더 강인함+뒷면 부스트
                    if (Villain != null)
                    {
                        AddStatus(Villain, Status.Tough, "태스크마스터의 아카데미");
                        W104GiveLeaderFacedownBoost("태스크마스터의 아카데미");
                    }
                    break;
                case "57031": // 데들리 듀오 — 각 플레이어 덱 맨 위 8장 버리기
                    foreach (PlayerState p in LivingPlayersFromFirst())
                    {
                        using (As(p)) DiscardTopCards(8, "데들리 듀오");
                    }
                    break;
                case "57039a": // 편 가르기
                case "57081a":
                    W104ChoosingSidesDefeated(scheme);
                    break;
                case "57054": // 통과하기 — 격파한 플레이어 혼란, 이미 혼란이면 기절
                {
                    Card identity = credit.Identity;
                    if (identity != null && !identity.Confused && !identity.PendingConfuse)
                        AddStatus(identity, Status.Confused, "통과하기");
                    else if (identity != null)
                        AddStatus(identity, Status.Stunned, "통과하기");
                    break;
                }
                case "57064": // 초능력 남매 — 격파한 플레이어 손에서 1장 버리기
                    using (As(credit)) W104DiscardRandomHand(1, "초능력 남매", choose: true);
                    break;
                case "57068": // 콘슈의 화신 — 배반이 버려질 때까지 버리고 공개될 때 해결
                {
                    Card found = DiscardEncounterUntil(
                        c => c.Def.Kind == CardType.Treachery, "콘슈의 화신");
                    if (found != null)
                    {
                        Say($"콘슈의 화신: 조우 덱 맨 위 {Josa.QEul(found.Name)} 버립니다.");
                        ToEncounterDiscard(found);
                        Say($"콘슈의 화신: '{found.Name}'의 공개될 때 능력을 해결합니다.");
                        // 구간59 E3 — 표준·전문가 세트 배반도 해결되게 범용 디스패처를 쓴다.
                        ResolveTreachery(found);
                    }
                    else Say("콘슈의 화신: 조우 덱에서 배반 카드가 버려지지 않았습니다.");
                    break;
                }
                case "57073": // 왕실 근위대 — 피의 빚을 찾아 격파한 플레이어에게 뒷면으로
                {
                    Card debt = W104FindEncounter(c => W104Code(c, "57072"));
                    if (debt != null)
                    {
                        Shuffle(EncounterDeck);
                        W104GiveFacedown(debt, credit, "왕실 근위대");
                    }
                    else Say("왕실 근위대: 조우 덱과 버린 카드 더미에서 피의 빚을 찾지 못했습니다.");
                    break;
                }
            }
            Ui.Refresh();
        }

        /// <summary>편 가르기 강제 반응 — 나눠준 뒤 뒤집어 의무(이젠 사적인 일이야)로 선 플레이어에게.</summary>
        public void W104ChoosingSidesDefeated(Card scheme)
        {
            string back = W104Code(scheme, "57039a") ? "57039b" : "57081b";
            foreach (PlayerState p in LivingPlayersFromFirst())
                W104SearchTopDealFacedown(5, p, "편 가르기");
            SideSchemes.Remove(scheme);
            EncounterDiscard.Remove(scheme);
            ResetCard(scheme);
            scheme.Def = CardDatabase.Get(back);
            PlayerState first = Players[Math.Max(0, Math.Min(Players.Count - 1, FirstPlayerIndex))];
            scheme.Zone = Zone.Play;
            scheme.Owner = first;
            if (!first.Play.Contains(scheme)) first.Play.Add(scheme);
            Say($"편 가르기: 카드를 뒤집어 '이젠 사적인 일이야'를 선 플레이어({first.Label})에게 줍니다.");
            Ui.Refresh();
        }

        // ────────────────────────────────────────── 배반

        public void W104Treachery(Card treachery)
        {
            if (treachery == null || treachery.Def == null || IsTextBlanked(treachery)) return;
            bool hero = Form == Form.Hero;
            switch (treachery.Def.Code)
            {
                case "57009": // 원투 펀치
                    if (hero) VillainAttacks("원투 펀치");
                    else VillainScheming("원투 펀치");
                    if (Villain != null && !GameEnded) AddStatus(Villain, Status.Tough, "원투 펀치");
                    break;
                case "57010": // 지면 강타 — 조종하는 각 캐릭터 소진, 없으면 쇄도
                {
                    var ready = W104ControlledCharacters().Where(c => !c.Exhausted).ToList();
                    if (ready.Count == 0)
                    {
                        Say("지면 강타: 소진할 캐릭터가 없어 쇄도를 얻습니다.");
                        Surge("지면 강타");
                    }
                    else
                    {
                        foreach (Card c in ready)
                        {
                            c.Exhausted = true;
                            Say($"지면 강타: {Josa.QEul(c.Name)} 소진합니다.");
                        }
                    }
                    break;
                }
                case "57011": // 감마 슬램 — 최고 비용 동료/서포트 버리고 비용만큼 위협, 없으면 쇄도
                {
                    Card pick = W104DiscardHighestCost(
                        c => c.Def.Kind == CardType.Ally || c.Def.Kind == CardType.Support, "감마 슬램");
                    if (pick != null && pick.Def.Cost > 0)
                        PlaceThreat(MainScheme, pick.Def.Cost, "감마 슬램");
                    else
                    {
                        Say("감마 슬램: 메인 음모에 위협이 놓이지 않아 쇄도를 얻습니다.");
                        Surge("감마 슬램");
                    }
                    break;
                }
                case "57014": // 전략적 엄호 — 적 리더와 각 하수인 강인함
                    if (Villain != null) AddStatus(Villain, Status.Tough, "전략적 엄호");
                    foreach (Card m in Minions.ToList()) AddStatus(m, Status.Tough, "전략적 엄호");
                    break;
                case "57015": // 신속 대응 — 하수인이 버려질 때까지 버리기
                {
                    Card found = DiscardEncounterUntil(
                        c => c.Def.Kind == CardType.Minion, "신속 대응");
                    if (found != null)
                    {
                        Say($"신속 대응: 조우 덱 맨 위 {Josa.QEul(found.Name)} 버립니다.");
                        ToEncounterDiscard(found);
                        if (hero) DealDamage(Identity, found.Def.Atk, false, "신속 대응");
                        else PlaceThreat(MainScheme, found.Def.Sch, "신속 대응");
                    }
                    else Say("신속 대응: 조우 덱에서 하수인이 버려지지 않았습니다.");
                    break;
                }
                case "57020": // 번개 같은 정의 — 각 하수인 활성화, 없으면 적 리더 활성화(부스트 없음)
                    if (Minions.Count == 0)
                    {
                        Say("번개 같은 정의: 하수인이 없어 적 리더가 당신을 상대로 활성화합니다. (부스트 카드 없음)");
                        W104LeaderActivatesNoBoost("번개 같은 정의");
                    }
                    else
                    {
                        foreach (Card m in Minions.ToList())
                        {
                            if (GameEnded || !Minions.Contains(m)) continue;
                            PlayerState engaged = m.EngagedWith ?? Active;
                            Say($"번개 같은 정의: {Josa.QIga(m.Name)} {Josa.Eul(engaged.Label)} 상대로 활성화합니다. (부스트 카드 없음)");
                            // 구간58 E4 — 악당 하수인도 이 활성화에는 부스트 카드를 받지 않는다.
                            W84SkipMinionBoost = m;
                            try { using (As(engaged)) MinionActivation(m); }
                            finally { if (W84SkipMinionBoost == m) W84SkipMinionBoost = null; }
                        }
                    }
                    break;
                case "57025": // 모방 — 태스크마스터가 당신의 리더 공격, 없으면 적 리더 강인함+부스트
                {
                    Card taskmaster = Minions.FirstOrDefault(m => W104Code(m, "57022"));
                    if (taskmaster != null && W104OwnLeader != null)
                    {
                        Say("모방: 태스크마스터가 당신의 리더를 공격합니다.");
                        DealDamage(W104OwnLeader, taskmaster.Def.Atk, false, "모방");
                    }
                    else if (taskmaster != null)
                    {
                        Say("모방: 당신의 리더가 없어 태스크마스터가 당신을 상대로 활성화합니다. (협동 모드 근사)");
                        MinionActivation(taskmaster);
                    }
                    else if (Villain != null)
                    {
                        AddStatus(Villain, Status.Tough, "모방");
                        W104GiveLeaderFacedownBoost("모방");
                    }
                    break;
                }
                case "57030": // 광대의 요요 — 최고 비용 조종 카드 버리기, 없으면 쇄도
                {
                    Card pick = W104DiscardHighestCost(c => !c.Def.Permanent, "광대의 요요");
                    if (pick == null)
                    {
                        Say("광대의 요요: 버릴 카드가 없어 쇄도를 얻습니다.");
                        Surge("광대의 요요");
                    }
                    break;
                }
                case "57036": // 정당한 대의
                case "57078":
                    // 묶음3 B11 — "for this activation": 이번 암약에 부스트를 추가한다(앞군 기준).
                    // 암약 뒤 뒷면 부스트를 줘 다음 활성화로 넘기던 처리는 폐기.
                    if (PlayerCount > 1) VillainExtraBoostCards += 1;
                    Say("정당한 대의: 적 리더가 암약합니다.");
                    VillainScheming("정당한 대의");
                    break;
                case "57037": // 어떤 대가를 치르더라도
                case "57079":
                    if (hero) VillainAttacks("어떤 대가를 치르더라도");
                    else if (W104OwnLeader != null && Villain != null)
                    {
                        // 묶음3 B12 — 피해 수치는 현재 공격력(앞군 56126 기준).
                        Say("어떤 대가를 치르더라도: 적 리더가 당신의 리더를 공격합니다.");
                        DealDamage(W104OwnLeader, VillainAtk, false, "어떤 대가를 치르더라도");
                    }
                    else
                        // 묶음3 B12 결정 — '당신의 리더' 참조 해결 불가라 무효, 암약 대체 없음.
                        Say("어떤 대가를 치르더라도: 당신의 리더가 없어 해결할 수 없습니다. (협동 모드)");
                    break;
                case "57038": // 정밀 타격 — 맨 위 5장에서 찾아 뒷면 조우 카드로
                case "57080":
                    W104SearchTopDealFacedown(5, Active, "정밀 타격");
                    break;
                case "57051": // 태양 광선 — 질량 형태에 따라 +1
                    if (hero) VillainAttacks("태양 광선", false, W104IsDense ? 1 : 0);
                    else VillainScheming("태양 광선", W104IsIntangible ? 1 : 0);
                    break;
                case "57052": // 밀집 타격 — 조종 캐릭터 소진, 밀집이면 피해 2, 비실체면 뒤집기
                {
                    Card exhausted = W104ExhaustControlledCharacter("밀집 타격");
                    if (exhausted != null && W104IsDense)
                        DealDamage(exhausted, 2, false, "밀집 타격");
                    if (W104IsIntangible) W104FlipMassForm("밀집 타격");
                    break;
                }
                case "57053": // 위상 붕괴 — 업그레이드 소진/버리기, 밀집이면 뒤집기
                {
                    var upgrades = Play.Where(c => c.Def != null &&
                        c.Def.Kind == CardType.Upgrade && !c.Def.Permanent).ToList();
                    if (upgrades.Count == 0)
                        Say("위상 붕괴: 당신이 조종하는 업그레이드가 없습니다.");
                    else
                    {
                        // 근사: 적 팀의 선택을 플레이어가 대신 고른다.
                        Card pick = upgrades.Count == 1 ? upgrades[0]
                            : PickCharacter("위상 붕괴 — 소진/버릴 업그레이드", upgrades, true) ?? upgrades[0];
                        if (W104IsIntangible)
                        {
                            Say($"위상 붕괴: 업그레이드 {Josa.QEul(pick.Name)} 버립니다.");
                            DiscardFromPlay(pick, "위상 붕괴");
                        }
                        else
                        {
                            pick.Exhausted = true;
                            Say($"위상 붕괴: 업그레이드 {Josa.QEul(pick.Name)} 소진합니다.");
                        }
                    }
                    if (W104IsDense) W104FlipMassForm("위상 붕괴");
                    break;
                }
                case "57058": // 십대 슈퍼히어로들 — 각 하수인 공개될 때 해결, 없으면 쇄도
                {
                    int resolved = 0;
                    foreach (Card m in Minions.ToList())
                    {
                        if (GameEnded) break;
                        if (W104HasWhenRevealed(m))
                        {
                            Say($"십대 슈퍼히어로들: '{m.Name}'의 공개될 때 능력을 해결합니다.");
                            PlayerState engaged = m.EngagedWith ?? Active;
                            using (As(engaged)) W104MinionRevealed(m);
                            resolved++;
                        }
                        else if (!IsTextBlanked(m) && m.Def.TextEn != null
                                 && m.Def.TextEn.Contains("When Revealed")
                                 && Cards.CardSystem.IsRegistered(m.Def.Code, Cards.CardTrigger.MinionEnter))
                        {
                            // 구간59 P2 — 네메시스 등 다른 세트 하수인의 공개될 때도 해결한다.
                            Say($"십대 슈퍼히어로들: '{m.Name}'의 공개될 때 능력을 해결합니다.");
                            PlayerState engaged = m.EngagedWith ?? Active;
                            using (As(engaged)) Cards.CardSystem.TryMinionEnter(this, m, null, "kang", true);
                            resolved++;
                        }
                    }
                    if (resolved == 0)
                    {
                        Say("십대 슈퍼히어로들: 해결한 공개될 때 능력이 없어 쇄도를 얻습니다.");
                        Surge("십대 슈퍼히어로들");
                    }
                    break;
                }
                case "57062": // 슈퍼스피드 — 무작위 1장 버리고 비용만큼 간접 피해
                {
                    Card gone = W104DiscardRandomHand(1, "슈퍼스피드", choose: false);
                    if (gone != null && gone.Def.Cost > 0)
                        W104IndirectDamage(gone.Def.Cost, "슈퍼스피드");
                    break;
                }
                case "57067": // 콘슈의 주먹 — 아이덴티티 소진 + 피해 2
                    Identity.Exhausted = true;
                    Say("콘슈의 주먹: 아이덴티티를 소진합니다.");
                    DealDamage(Identity, 2, false, "콘슈의 주먹");
                    break;
                case "57071": // 아틀란티스인 — 덱 3장, 형태에 따라 종류마다 위협/간접 피해
                {
                    var gone = DiscardTopCards(3, "아틀란티스인");
                    int types = gone.Where(c => c.Def != null).Select(c => c.Def.Kind).Distinct().Count();
                    if (types > 0)
                    {
                        if (hero) W104IndirectDamage(types, "아틀란티스인");
                        else PlaceThreat(MainScheme, types, "아틀란티스인");
                    }
                    break;
                }
            }
            Ui.Refresh();
        }

        public static bool W104HasWhenRevealed(Card c)
        {
            if (c == null || c.Def == null) return false;
            switch (c.Def.Code)
            {
                case "57013": case "57017": case "57018": case "57019": case "57022":
                case "57027": case "57028": case "57055": case "57056": case "57057":
                case "57060": case "57061": case "57065": case "57069": case "57070":
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>적 리더 활성화 — 히어로면 공격, 일상이면 암약.</summary>
        public void W104LeaderActivates(string source)
        {
            if (Form == Form.Hero) VillainAttacks(source);
            else VillainScheming(source);
        }

        /// <summary>적 리더 활성화(부스트 카드 없음) — 묶음3 B13: 공격·암약 모두
        /// 부스트를 주지 않는다(번개 같은 정의 57020).</summary>
        public void W104LeaderActivatesNoBoost(string source)
        {
            if (Form == Form.Hero) Wave2SkipBoostForAttack = true;
            else SkipBoostForScheme = true;
            W104LeaderActivates(source);
        }

        // ────────────────────────────────────────── ★부스트

        public void W104Boost(Card boost, bool attackDealtDamage)
        {
            if (boost == null || boost.Def == null || IsTextBlanked(boost)) return;
            switch (boost.Def.Code)
            {
                case "57007": // 초인적 힘
                case "57008": // 집중된 분노
                case "57047": // 태양 보석
                case "57048": // 비전의 망토
                    Say($"{boost.Name}: 부스트로 공개되어 이 카드를 공개합니다.");
                    W104RevealFound(boost, boost.Name);
                    break;
                case "57010": // 지면 강타 — 조종 캐릭터 1명 소진
                    W104ExhaustControlledCharacter("지면 강타");
                    break;
                case "57014": // 전략적 엄호 — 활성화 중인 적 강인함 (구간58 E2)
                {
                    Card tgt = BoostActivatingEnemy ?? Villain;
                    if (tgt != null) AddStatus(tgt, Status.Tough, "전략적 엄호");
                    break;
                }
                case "57017": // 아틀라스 — 당신의 리더 기절, 없으면 당신 기절
                    if (W104OwnLeader != null) AddStatus(W104OwnLeader, Status.Stunned, "아틀라스");
                    else AddStatus(Identity, Status.Stunned, "아틀라스");
                    break;
                case "57018": // 송버드 — 당신의 리더 혼란, 없으면 당신 혼란
                    if (W104OwnLeader != null) AddStatus(W104OwnLeader, Status.Confused, "송버드");
                    else AddStatus(Identity, Status.Confused, "송버드");
                    break;
                case "57019": // 페넌스 — 당신의 리더 피해 2, 없으면 조종 캐릭터 피해 1
                    if (W104OwnLeader != null) DealDamage(W104OwnLeader, 2, false, "페넌스");
                    else W104DamageControlledCharacter(1, "페넌스");
                    break;
                case "57025": // 모방 — 활성화 중인 적에게 부스트 추가 (구간58 E1: ExtraBoostCount가 이번 활성화에 뽑음)
                    Say("모방: 활성화 중인 적에게 부스트 카드를 1장 추가로 줍니다.");
                    break;
                case "57029": // 매드 잭의 발판 — 교전 하수인에게 장착
                {
                    var engaged = Minions.Where(m => m.EngagedWith == Active).ToList();
                    if (engaged.Count == 0)
                    {
                        Say("매드 잭의 발판: 당신과 교전 중인 하수인이 없습니다.");
                        break;
                    }
                    Card host = engaged.Count == 1 ? engaged[0]
                        : PickCharacter("매드 잭의 발판 — 장착할 하수인", engaged, true) ?? engaged[0];
                    boost.Zone = Zone.Play;
                    boost.Host = host;
                    boost.Owner = Active;
                    host.Attachments.Add(boost);
                    // 잔존 근사 11 — 57029 +4는 MaxHp 게터 동적 보정
                    Say($"매드 잭의 발판이 '{host.Name}'에게 장착됩니다. (체력 +4, 확고)");
                    break;
                }
                case "57030": // 광대의 요요 — 조종하는 업그레이드 버리기
                    W104DiscardControlledKind(CardType.Upgrade, "광대의 요요");
                    break;
                case "57038": // 정밀 타격 — 팀 플레이어마다 [boost](아이콘은 훅)
                case "57080":
                    Say($"정밀 타격: 당신의 팀의 플레이어 {PlayerCount}명만큼 [boost]를 얻습니다.");
                    break;
                case "57062": // 슈퍼스피드 — 손에서 1장 버리기
                    W104DiscardRandomHand(1, "슈퍼스피드", choose: true);
                    break;
                case "57067": // 콘슈의 주먹 — 아이덴티티 소진
                    Identity.Exhausted = true;
                    Say("콘슈의 주먹: 아이덴티티를 소진합니다.");
                    break;
            }
            Ui.Refresh();
        }

        /// <summary>부스트 아이콘 추가분 — 정밀 타격 플레이어 수 비례.</summary>
        public int W104ExtraBoostIcons(Card boost)
        {
            if (boost == null || boost.Def == null) return 0;
            if (boost.Def.Code == "57038" || boost.Def.Code == "57080") return PlayerCount;
            return 0;
        }

        // ────────────────────────────────────────── 공용 선택 헬퍼

        /// <summary>Active 플레이어가 조종하는 캐릭터(아이덴티티+동료).</summary>
        public List<Card> W104ControlledCharacters()
        {
            var list = new List<Card>();
            if (Identity != null) list.Add(Identity);
            list.AddRange(Play.Where(c => c.Def != null && c.Def.Kind == CardType.Ally));
            return list;
        }

        public Card W104ExhaustControlledCharacter(string source)
        {
            var ready = W104ControlledCharacters().Where(c => !c.Exhausted).ToList();
            if (ready.Count == 0)
            {
                Say($"{source}: 소진할 수 있는 조종 캐릭터가 없습니다.");
                return null;
            }
            Card pick = ready.Count == 1 ? ready[0]
                : PickCharacter(source + " — 소진할 캐릭터", ready, true) ?? ready[0];
            pick.Exhausted = true;
            Say($"{source}: {Josa.QEul(pick.Name)} 소진합니다.");
            Ui.Refresh();
            return pick;
        }

        public void W104DamageControlledCharacter(int amount, string source)
        {
            var chars = W104ControlledCharacters();
            if (chars.Count == 0) return;
            Card pick = chars.Count == 1 ? chars[0]
                : PickCharacter(source + $" — 피해 {amount}점을 받을 캐릭터", chars, true) ?? chars[0];
            DealDamage(pick, amount, false, source);
        }

        /// <summary>간접 피해 — 묶음3 C17: 공용 배정 경로(AssignDamage)로 통일한다.
        /// 배정 상한(남은 체력)·모아 둔 뒤 동시 해결·강인함 1장 처리·방지 난입이
        /// 앞군 56166과 같아진다. 1점씩 즉시 피해 주던 자체 처리는 폐기.
        /// 같은 헬퍼를 쓰는 광대(57027)·슈퍼스피드(57062)도 같은 간접 피해라 함께 맞는다.</summary>
        public void W104IndirectDamage(int amount, string source)
        {
            if (amount > 0) AssignDamage(amount, source);
        }

        /// <summary>조종하는 특정 종류 카드 1장을 버린다.</summary>
        public Card W104DiscardControlledKind(CardType kind, string source)
        {
            var pool = Play.Where(c => c.Def != null && c.Def.Kind == kind && !c.Def.Permanent).ToList();
            if (pool.Count == 0)
            {
                Say($"{source}: 버릴 카드가 없습니다.");
                return null;
            }
            Card pick = pool.Count == 1 ? pool[0]
                : PickCharacter(source + " — 버릴 카드", pool, true) ?? pool[0];
            Say($"{source}: {Josa.QEul(pick.Name)} 버립니다.");
            DiscardFromPlay(pick, source);
            return pick;
        }

        /// <summary>조건에 맞는 조종 카드 중 비용이 가장 높은 카드를 버린다(동률이면 선택).</summary>
        public Card W104DiscardHighestCost(Func<Card, bool> pred, string source)
        {
            var pool = Play.Where(c => c.Def != null && !c.Def.Permanent && pred(c)).ToList(); // 영속 카드는 버림 대상이 될 수 없다
            if (pool.Count == 0) return null;
            int max = pool.Max(c => c.Def.Cost);
            var top = pool.Where(c => c.Def.Cost == max).ToList();
            Card pick = top.Count == 1 ? top[0]
                : PickCharacter(source + " — 버릴 카드", top, true) ?? top[0];
            Say($"{source}: 비용이 가장 높은 '{pick.Name}'(비용 {pick.Def.Cost}){Josa.EulP(pick.Name)} 버립니다.");
            DiscardFromPlay(pick, source);
            return pick;
        }

        /// <summary>손에서 카드 1장을 버린다(choose면 선택, 아니면 무작위).</summary>
        public Card W104DiscardRandomHand(int count, string source, bool choose)
        {
            Card last = null;
            for (int i = 0; i < count; i++)
            {
                if (Hand.Count == 0)
                {
                    Say($"{source}: 손에 버릴 카드가 없습니다.");
                    break;
                }
                Card pick = choose
                    ? (Hand.Count == 1 ? Hand[0]
                        : PickCharacter(source + " — 버릴 카드", Hand.ToList(), true) ?? Hand[0])
                    : Hand[Rng.Next(Hand.Count)];
                Say($"{source}: 손에서 {Josa.QEul(pick.Name)} 버립니다.");
                DiscardFromHand(pick, source);
                last = pick;
            }
            Ui.Refresh();
            return last;
        }

        // ────────────────────────────────────────── 리더 플레이어 카드(57032~57035·57074~57077)

        /// <summary>플레이 조건 — 아군 리더 전용 카드는 협동 모드에서도 낼 수 있게 근사 허용한다.</summary>
        public string W104PlayBlock(Card card)
        {
            if (card == null || card.Def == null) return null;
            switch (card.Def.Code)
            {
                case "57076": // 위상 이탈 — 적 리더 장착물 중 히어로 반응/난입 문구가 있어야 한다
                    return Villain != null && Villain.Attachments.Any(a =>
                        (a.Def.TextEn ?? "").Contains("Hero Response") ||
                        (a.Def.TextEn ?? "").Contains("Hero Interrupt"))
                        ? null : "위상 이탈: 적 리더에게 버릴 장착물이 없습니다.";
                default:
                    return null;
            }
        }

        public void W104PlayerEvent(Card card, PaymentResult pay)
        {
            if (card == null || card.Def == null || GameEnded) return;
            switch (card.Def.Code)
            {
                case "57032": // 질서를 어겼어! — 난입 전용이라 직접 플레이 시 효과 없음
                    Say("질서를 어겼어!: 메인 음모에 위협이 놓일 때 난입으로 사용합니다.");
                    break;
                case "57033": // 쉬헐크스매시 — 아군 쉬헐크 리더가 적 리더 공격
                {
                    int atk = W104OwnLeader != null && W104IsSheHulkLeader(W104OwnLeader)
                        ? W104OwnLeader.Def.Atk : 3;
                    Say($"쉬헐크스매시: 당신의 쉬헐크 리더가 적 리더를 공격합니다. (공격력 {atk})" +
                        (W104OwnLeader == null ? " (협동 모드 근사: 피해로 해결)" : ""));
                    if (Villain != null) DealDamage(Villain, atk, false, "쉬헐크스매시");
                    if (pay != null && pay.HasType("physical") && Villain != null && !GameEnded)
                    {
                        Say("쉬헐크스매시: [physical] 자원을 지불해 적 리더를 기절시킵니다.");
                        AddStatus(Villain, Status.Stunned, "쉬헐크스매시");
                    }
                    break;
                }
                case "57074": // 계산된 위험 — 리더 조우 덱 맨 위 5장에서 찾아 적 팀 선 플레이어에게 뒷면으로
                {
                    // 협동 근사: 조우 덱 맨 위 5장에서 찾아 Active에게 뒷면 조우 카드로 나눠준다.
                    Say("계산된 위험: 조우 덱 맨 위 5장에서 카드 1장을 찾아 뒷면 조우 카드로 나눠줍니다. (협동 모드 근사)");
                    W104SearchTopDealFacedown(5, Active, "계산된 위험", playerChooses: true);   // 본인이 찾는 카드라 선택 유지
                    break;
                }
                case "57075": // 신서조이드 타격 — 아군 비전 리더가 적 리더 공격
                {
                    int atk = W104OwnLeader != null && W104IsVisionLeader(W104OwnLeader)
                        ? W104OwnLeader.Def.Atk : 2;
                    bool piercing = false;
                    if (W104IsDense) { atk += 1; piercing = true; }
                    else if (W104IsIntangible) W104FlipMassFormTo("57046a", "신서조이드 타격");
                    Say($"신서조이드 타격: 당신의 비전 리더가 적 리더를 공격합니다. (공격력 {atk}" +
                        (piercing ? ", 관통" : "") + ")" +
                        (W104OwnLeader == null ? " (협동 모드 근사: 피해로 해결)" : ""));
                    if (Villain != null) DealDamage(Villain, atk, false, "신서조이드 타격");
                    break;
                }
                case "57076": // 위상 이탈 — 적 리더 장착물(히어로 반응/난입 문구) 버리기
                {
                    var pool = Villain == null ? new List<Card>()
                        : Villain.Attachments.Where(a => a.Def != null && !a.Def.Permanent &&
                            ((a.Def.TextEn ?? "").Contains("Hero Response") ||
                            (a.Def.TextEn ?? "").Contains("Hero Interrupt"))).ToList(); // 영속 제외
                    if (pool.Count == 0)
                    {
                        Say("위상 이탈: 적 리더에게 버릴 장착물이 없습니다.");
                        break;
                    }
                    Card pick = pool.Count == 1 ? pool[0]
                        : PickCharacter("위상 이탈 — 버릴 장착물", pool, true) ?? pool[0];
                    W104DiscardAttachment(pick, "위상 이탈");
                    break;
                }
            }
            Ui.Refresh();
        }

        /// <summary>
        /// 업그레이드 등장 — 날 화나게 해 봐(57034)는 아군 쉬헐크 리더에게 장착한다.
        /// 협동 모드에서는 아이덴티티에게 장착하는 것으로 근사한다.
        /// </summary>
        public void W104UpgradePlayed(Card card)
        {
            if (card == null || card.Def == null) return;
            if (W104Code(card, "57034"))
            {
                Card host = W104OwnLeader != null && W104IsSheHulkLeader(W104OwnLeader)
                    ? W104OwnLeader : Identity;
                if (host != null && !host.Attachments.Contains(card))
                {
                    Play.Remove(card);
                    card.Host = host;
                    card.Zone = Zone.Play;
                    host.Attachments.Add(card);
                    Say($"날 화나게 해 봐가 '{host.Name}'에게 장착됩니다." +
                        (host == Identity ? " (협동 모드 근사: 아이덴티티에게 장착)" : ""));
                }
            }
            Ui.Refresh();
        }

        /// <summary>자원 카드 사용 뒤 — 법률 자문(57035)·안드로이드 지원(57077).</summary>
        public void W104ResourceUsed(Card card)
        {
            if (card == null || card.Def == null || GameEnded) return;
            if (W104Code(card, "57035"))
            {
                if (Form != Form.Hero)
                {
                    Say("법률 자문: 히어로 반응이라 히어로 형태에서만 발동할 수 있습니다.");
                    return;
                }
                if (Threat > 0 && MainScheme != null)
                {
                    RemoveThreat(MainScheme, 1, "법률 자문");
                    if (W104OwnLeader != null)
                    {
                        W104OwnMainThreat += 1;
                        Say($"법률 자문: 메인 음모의 위협 1개를 당신의 리더의 메인 음모로 옮깁니다. (위협 {W104OwnMainThreat})");
                    }
                    else Say("법률 자문: 당신의 리더가 없어 위협을 옮길 메인 음모가 없습니다. (협동 모드 근사)");
                }
                else Say("법률 자문: 메인 음모에 옮길 위협이 없습니다.");
            }
            else if (W104Code(card, "57077"))
            {
                if (Form != Form.Hero)
                {
                    Say("안드로이드 지원: 히어로 난입이라 히어로 형태에서만 발동할 수 있습니다.");
                    return;
                }
                W104FlipMassForm("안드로이드 지원");
            }
            Ui.Refresh();
        }
    }
}
