using System;
using System.Collections.Generic;
using System.Linq;

namespace MarvelChampionsPC.Engine
{
    /// <summary>
    /// Wave 10 구간 B — 시빌 워 등록 찬성파 리더부(코드 56059~56136, 87면).
    /// 아이언맨·캡틴 마블 리더 시나리오(협동 모드: 리더 = 빌런 자리),
    /// 등록 찬성파 모듈러 8종(마이티 어벤져스·이니셔티브·마리아 힐·위험한 신병들·
    /// 케이프 킬러·계엄령·용병 히어로·팔라딘), 등록 찬성파 메인 음모 변형 8장,
    /// 표준 PVP(56125~56128), 리더 플레이어 카드 56129~56136.
    /// 카드별 효과는 Wave102Cards.cs, 등록은 Cards/Handlers/Wave102Handlers.cs.
    /// 데이터는 tools/wave10_56b_fragment.json 조각으로 병합한다(cards.json 직접 편집 금지 구간).
    ///
    /// 협동 모드 기준(룰북): 적 리더 = 빌런, "적 팀" = 플레이어들(엄격한 규칙으로
    /// 적에게 유리하게 선택), "당신의 리더"는 없어 그 문구는 해결할 수 없고
    /// 대체 문구("그렇지 않다면")가 있으면 그쪽을 해결한다. 리더 플레이어 카드
    /// (56129~56136)는 대전 전용이라 협동에서는 근사로 해결한다(Wave103 구간 C와 같은 기준).
    ///
    /// ── 공용 파일 훅 호출 지점(중앙 병합 담당) ──
    ///  1. Game.cs 셋업(RunW99ScenarioSetup 옆):            RunW102ScenarioSetup();
    ///  2. Encounter.cs SideSchemeBaseThreat 인당 표 추가:  56072 → 3, 56104 → 3, 56128a → 4
    ///     (실물 인쇄 3[per_hero]/3[per_hero]/4[per_hero] 이미지 확인. 나머지 부가 음모는
    ///      고정 3 + 방해 1[per_hero]. 56108 체포 명령의 방해 1[per_hero]는 MarvelCDB
    ///      본문에 빠져 있어 실물 이미지 기준으로 데이터 본문에 보완했다.)
    ///  3. Game.cs VillainScheme 합산:                      v += W102VillainSchBonus();
    ///     // 아이언맨 [[테크]] 장착물마다 암약 +1(최대 +3)
    ///     Game.cs MainSchemeMax 합산:                      v += W102MainSchemeMaxDelta();
    ///     // 네거티브 존 감옥(56064b) 아래 뒷면 카드마다 목표 위협 -1
    ///     Game.cs HasTrait 부여 특성(W99GrantedTrait 옆):  if (W102GrantedTrait(c, key)) return true;
    ///     // [[미등록]] · [[비행]](로켓 부츠) · [[어벤져]](징집)
    ///     TraitAliases/TraitNameKo 추가: "미등록"→Unregistered, "용병 히어로"→Hero for Hire,
    ///     "썬더볼트"→Thunderbolt (표시명도 같은 표기)
    ///  4. Game.cs DealDamage 피해 확정 전(W99DamageImmune 옆):
    ///        if (W102DamageImmune(target)) { Say(...); return 0; }
    ///        // 리더 II/IV 공개된 단계 동안 피해 불가
    ///        amount = W102AdjustEnemyDamage(target, amount, isAttack);
    ///        // 마크 V 아머(56069) 피해 대신 카운터 · 라이프 모델 디코이(56084) 공격 피해 방지 ·
    ///        // 코스믹 플라이트(56100) 공격 피해 3 상한 · 편 가르기(56128a) 공격 피해 2 상한
    ///     (isAttack 판정이 없는 지점에서는 공격 피해 경로에서만 true로 넘긴다.
    ///      마크 V 아머는 공격 여부와 무관하게 적용된다.)
    ///     확고 판정(W99VillainStalwart 옆):                W102IsStalwart(target)
    ///     // 마크 V 헬멧·캡틴 마블의 헬멧·라이프 모델 디코이 · 지구 최강의 히어로들 키워드 공유
    ///     침착 판정(W99IsSteady 옆):                       W102IsSteady(target)
    ///     경호 판정(GuardMinionInPlay):                    W102HasGuard(minion)
    ///     // S.H.I.E.L.D. 순찰대(56111)·국토 안보(56121b) 각 하수인 경호 · 키워드 공유
    ///     보복 계산(RetaliateOf):                          v += W102RetaliateBonus(c);
    ///     // 아크 원자로(56068) 보복 1은 데이터 retaliate로도 넣었으니 중복 합산 주의 —
    ///     // 이 훅은 지구 최강의 히어로들(56077) 키워드 공유분만 돌려준다.
    ///  5. Encounter.cs 배반 공개 해결 시작:                W102OnTreacheryRevealed(revealer ?? Active);  // 구간55 A10 공개 대상 기준
    ///     // 지원 차단(56063b) 강제 난입 — 플레이어마다 단계당 1회 위협 1
    ///     Encounter.cs ResolveObligation(W99 옆):          if (W102ResolveObligation(c)) { Ui.Refresh(); return; }
    ///     // 미등록 초인(56106·56114) 플레이 영역에 남음 · 이젠 사적인 일이야(56128b)
    ///  6. VillainPhase.cs 빌런 단계 1단계(위협 배치) 해결 뒤:
    ///                                                        W102AfterVillainPhaseStep1();
    ///     // 대중의 분노(56122b) 각 플레이어 덱 맨 위 3장 버리기
    ///     단계 종료(플레이어/빌런):                        W102EndOfPhase();
    ///     // 리더 피해 불가 해제 · 지원 차단 단계당 제한 초기화
    ///     적 공격 개시(공격자 확정 직후):                  atk += W102EnemyAtkBonus(attacker, targetIdentity);
    ///     // 케이프 킬러(56105) [[미등록]] 아이덴티티 공격 시 +2
    ///     압살/관통/원거리 판정: W102AttackOverkill(attacker) · W102AttackPiercing(attacker)
    ///        · W102AttackRanged(attacker)
    ///     // 베놈 관통 · 동력 건틀릿/팔라딘의 권총 원거리(+압살) · 에너지 채널 반격 압살
    ///     적 공격 종료 뒤(W99AfterEnemyAttack 옆):         W102AfterEnemyAttack(attacker);
    ///     // 팔라딘의 권총(56118) 공격 뒤 버리기 · 과잉 진압(56090) ★부스트 후속 공격
    ///     적 리더 공격 선언 직후(방어 창 전):             if (W102TryProvokedResponse(attacker)) { 공격 취소; return; }
    ///     // 도발 대응(56133) 강제 난입
    ///     부스트 아이콘 합산:                              icons += W102BoostIconBonus(boostCard);
    ///     // 행정 명령(56085) 마리아 힐 있으면 +3 · 정밀 타격(56127) 플레이어마다 +1
    ///     하수인 등장(PutMinion 말미, 공개 여부 무관):     W102MinionEntered(minion, isRevealed);
    ///     // 지구 최강의 히어로들 키워드 공유(강인함·신속) · 반란 히어로 사냥(56097b) [[미등록]] 부여 카드 공개 반응
    ///  7. PlayerActions.cs 히어로/동료 기본 공격 피해 확정 뒤:
    ///                                                        W102AfterBasicAttack(attacker, target);
    ///     // 아이언맨·캡틴 마블 장착물 히어로 반응(자원 내고 버리기) · 에너지 채널(56098) 강제 반응
    ///     공격 이벤트로 적 리더를 공격한 뒤도 같은 훅을 부르면 에너지 채널이 정확해진다.
    ///     동료 등장(OnAllyEnter 말미):                     W102OnAllyEntered(ally);
    ///     // 돌이킬 수 없다(56124b) 동료 소진 상태로 등장
    ///     Game.cs DefeatAlly 말미:                         W102AfterAllyDefeated(ally);
    ///     // 네거티브 존 감옥 아래 뒷면으로 · 캡틴 마블이 공격해 격파한 뒤 에너지 카운터
    ///     Game.cs RemoveThreat 위협 제거 확정 뒤(영속 격파 판정 앞):
    ///        if (W102AfterThreatRemoved(scheme, cleared)) { Ui.Refresh(); return; }
    ///     // 편 가르기(56128a) 마지막 위협 제거 → 뒷면 조우 카드 나눠주고 뒤집기
    ///     PlayerActions.cs ActivateCardCore(W99CardAction 옆):
    ///        if (W102CardAction(c)) { Ui.Refresh(); return; }
    ///     발동 가능 판정(W99IsActivatable 옆):             W102IsActivatable(c)
    ///     PlayerActions.cs ApplyPayment 자원 사용 뒤:      W102ResourceUsed(o.Card);
    ///     // 출동 준비(56132)·순수한 힘(56136) 히어로 반응
    ///  8. Core.cs PackOwner "56"→"cw" · Ui/Menu.cs PackNameKo "cw" ·
    ///     Progress.cs 해금 사슬(아이언맨/캡틴 마블 시나리오 unlockAfter는 다른 구간과
    ///     합칠 때 확정 — 조각에는 비워 둠)
    ///  9. 재판 별칭: 없음. 56065~56072·56098~56104 등은 플레이어 카드 재판이 아니라
    ///     조우 카드로 재설계된 카드라 원본 핸들러를 공유하지 않고 이 구간 핸들러가 맡는다.
    /// 10. 메인 음모 변형(56121b 국토 안보·56122b 대중의 분노·56123b 이니셔티브·
    ///     56124b 돌이킬 수 없다): 카드 효과 구현 완료. 게임 시작 때 같은 진영
    ///     1단계/2단계에서 고를 수 있고(사전 구성=추천), 선택 적용은
    ///     Game.ApplyCivilWarMainSchemeChoice 가 맡는다(2026-12-25).
    /// </summary>
    public sealed partial class Game
    {
        // ────────────────────────────────────────── 식별

        public bool IsW102IronManScenario =>
            Scenario != null && Scenario.Key == "iron_man_leader";

        public bool IsW102CaptainMarvelScenario =>
            Scenario != null && Scenario.Key == "captain_marvel_leader";

        public bool IsW102RegistrationScenario => IsW102IronManScenario || IsW102CaptainMarvelScenario;

        public bool W102Expert => Setup != null && Setup.Difficulty == Difficulty.Expert;

        public static bool W102Code(Card c, string code) =>
            c != null && c.Def != null && c.Def.Code == code;

        public static bool W102IsIronManLeader(Card c) =>
            c != null && c.Def != null &&
            (c.Def.Code == "56059" || c.Def.Code == "56060" ||
             c.Def.Code == "56061" || c.Def.Code == "56062");

        public static bool W102IsCaptainMarvelLeader(Card c) =>
            c != null && c.Def != null &&
            (c.Def.Code == "56092" || c.Def.Code == "56093" ||
             c.Def.Code == "56094" || c.Def.Code == "56095");

        /// <summary>적 리더 = 빌런 자리. 모듈러만 다른 시나리오에 넣어도 리더 판정은 빌런 기준이다.</summary>
        public Card W102EnemyLeader => Villain;

        // ────────────────────────────────────────── 상태

        /// <summary>
        /// 아군(당신의) 리더 — 대전(PvP) 모드 전용 자리. 협동 모드에서는 null이며,
        /// "당신의 리더"를 지칭하는 효과는 카드 문구대로 리더가 없는 경우로 해결한다.
        /// </summary>
        public Card W102OwnLeader;

        /// <summary>따로 빼 둔 리더 플레이어 카드(아이언맨 56129~56132 / 캡틴 마블 56133~56136).</summary>
        public readonly List<Card> W102SetAsidePlayerCards = new List<Card>();

        /// <summary>리더 II/IV 공개될 때 — 이번 단계 동안 리더는 피해를 받지 않는다.</summary>
        public bool W102LeaderDamageImmuneThisPhase;

        /// <summary>면역이 걸린 단계 스탬프(Round/Phase) — 단계가 바뀌면 자동으로 풀린다.</summary>
        public int W102LeaderDamageImmuneStamp = -1;

        /// <summary>지원 차단(56063b) — 이번 단계에 이미 위협을 놓은 플레이어(플레이어마다 단계당 1회).</summary>
        public readonly HashSet<PlayerState> W102CutOffSupportUsed = new HashSet<PlayerState>();

        /// <summary>네거티브 존 감옥(56064b) 아래 뒷면으로 놓인 동료들.</summary>
        public readonly List<Card> W102NegativeZonePrisoners = new List<Card>();

        /// <summary>에너지 채널 반격 공격인가(압살 판정용).</summary>
        public bool W102EnergyChannelAttack;

        // ────────────────────────────────────────── 공용 헬퍼

        public bool W102Ask(string title, string message, string previewCode, string yesLabel)
        {
            if (GameEnded) return false;
            var p = new ChoicePrompt
            {
                Title = title, Message = message, PreviewCode = previewCode,
                Mode = ChoiceMode.Interrupt, CancelLabel = "넘어간다",
                PlayerIndex = ActiveIndex,
            };
            p.Add(yesLabel);
            return Choose(p) == 0;
        }

        /// <summary>조우 덱·버린 더미에서 조건에 맞는 카드를 찾아 꺼낸다(찾아내기).</summary>
        public Card W102FindEncounter(Func<Card, bool> pred)
        {
            Card c = EncounterDeck.FirstOrDefault(x => x != null && x.Def != null && pred(x));
            if (c != null) { EncounterDeck.Remove(c); return c; }
            c = EncounterDiscard.FirstOrDefault(x => x != null && x.Def != null && pred(x));
            if (c != null) { EncounterDiscard.Remove(c); return c; }
            return null;
        }

        /// <summary>찾은 조우 카드를 Active 플레이어에게 공개한다(종류별 공개 경로).</summary>
        public void W102RevealFound(Card c, string source)
        {
            if (c == null) return;
            Say($"{source}: {Josa.QEul(c.Name)} 찾아 공개합니다.");
            c.Zone = Zone.EncounterDeck;
            EncounterDeck.Insert(0, c);
            RevealEncounterCard(source, Active);
        }

        /// <summary>뒷면 조우 카드로 주기(쇄도와 같은 뒷면 경로).</summary>
        public void W102GiveFacedown(Card c, PlayerState p, string source)
        {
            if (c == null || p == null) return;
            ResetCard(c);
            c.Zone = Zone.SetAside;
            c.FaceDown = true;
            W97DealFacedownEncounter(p, c);
            Say($"{source}: {Josa.QEul(c.Name)} {p.Label}에게 뒷면 조우 카드로 줍니다.");
            Ui.Refresh();
        }

        /// <summary>조우 덱 맨 위 카드를 뒷면 조우 카드로 나눠준다.
        /// 묶음3 B10 결정(2026-12-25) — "적 팀이 맨 위 5장에서 찾는다"는 협동에서
        /// 새 선택 로직 없이 맨 위부터 한 장씩 나눠주는 것으로 적응한다
        /// (적 유리 판정도, 플레이어 선택도, 섞기도 없음). n은 원문 장수 표기용.</summary>
        public void W102DealFromTop(int n, PlayerState p, string source)
        {
            Card pick = TopEncounter();
            if (pick == null)
            {
                Say($"{source}: 조우 덱에 카드가 없습니다.");
                return;
            }
            EncounterDeck.Remove(pick);
            W102GiveFacedown(pick, p, source);
        }

        /// <summary>장착물 버리기 공통 — 호스트에서 떼고 조우 버린 더미로.</summary>
        public void W102DiscardAttachment(Card c, string source)
        {
            if (c == null) return;
            // 징집(56080) — 장착이 떠나면 체력 +2가 사라진다. 줄어든 최대 체력
            // 이하로 남은 체력이 없으면 격파되며, 격파자는 플레이어다(결정 2026-12-26).
            // 잔존 근사 11 — +2는 MaxHp 게터 동적 보정이라 떼어내면 저절로 빠진다.
            // 직접 깎으면 본문 무효(보정 0)일 때 기본값까지 줄어든다.
            Card draftedHost = W102Code(c, "56080") ? c.Host : null;
            if (c.Host != null) c.Host.Attachments.Remove(c);
            if (Villain != null) Villain.Attachments.Remove(c);
            foreach (Card m in Minions) m.Attachments.Remove(c);
            foreach (PlayerState p in Players) p.Play.Remove(c);
            Play.Remove(c);
            c.Host = null;
            ResetCard(c);
            ToEncounterDiscard(c);
            Say($"{source}: {Josa.QEul(c.Name)} 버립니다.");
            if (draftedHost != null && !GameEnded && Minions.Contains(draftedHost) &&
                draftedHost.Damage >= draftedHost.MaxHp)
                WithMaxHpDefeatCredit(() => DefeatMinion(draftedHost));
            Ui.Refresh();
        }

        /// <summary>에너지 채널(56098) — 캡틴 마블에게 장착된 것.</summary>
        public Card W102EnergyChannel =>
            Villain == null ? null
                : Villain.Attachments.FirstOrDefault(a => W102Code(a, "56098"));

        /// <summary>
        /// 에너지 카운터 배치. attacker가 있으면 에너지 채널(56098) 강제 반응
        /// (리더/히어로/동료가 캡틴 마블을 공격한 뒤)이라, 4개 이상이면 모두 제거하고
        /// 캡틴 마블이 그 캐릭터를 공격한다. 다른 카드 효과로 놓는 경우(attacker == null)에는
        /// 4개 이상이 돼도 제거·반격이 일어나지 않는다(다음 공격 반응 때 판정한다).
        /// </summary>
        public void W102PlaceEnergyCounters(int amount, string source, Card attacker = null)
        {
            Card channel = W102EnergyChannel;
            if (channel == null || amount <= 0 || GameEnded)
            {
                if (channel == null && amount > 0)
                    Say($"{source}: 에너지 채널이 플레이에 없어 에너지 카운터를 놓지 못합니다.");
                return;
            }
            channel.Counters += amount;
            Say($"{source}: 에너지 채널에 에너지 카운터 {amount}개 → {channel.Counters}개");
            // 알파 플라이트 대원(56135) 반응 — 장착된 동료 치료.
            foreach (PlayerState p in LivingPlayersFromFirst())
            {
                foreach (Card ally in p.Play.Where(c => c.Def != null && c.Def.Kind == CardType.Ally).ToList())
                {
                    Card recruit = ally.Attachments.FirstOrDefault(a => W102Code(a, "56135") && !IsTextBlanked(a));
                    if (recruit == null || ally.Damage <= 0) continue;
                    using (As(p))
                    {
                        if (W102Ask("알파 플라이트 대원",
                                $"반응: 에너지 카운터가 놓인 뒤 '{ally.Name}'의 피해 1점을 치료하겠습니까?",
                                "56135", "치료한다"))
                            Heal(ally, 1);
                    }
                }
            }
            Ui.Refresh();
            if (channel.Counters >= 4 && !IsTextBlanked(channel) && attacker != null && !GameEnded)
            {
                channel.Counters = 0;
                Say("에너지 채널: 에너지 카운터가 4개 이상이라 모두 제거하고 캡틴 마블이 그 캐릭터를 공격합니다. (압살)");
                W102LeaderAttacksCharacter(attacker, "에너지 채널", overkill: true);
            }
        }

        /// <summary>리더가 특정 캐릭터(아이덴티티/동료)를 공격한다 — 부스트 포함.</summary>
        public void W102LeaderAttacksCharacter(Card target, string source, bool overkill = false, bool skipBoost = false)
        {
            if (GameEnded || Villain == null || target == null) return;
            PlayerState owner = Players.FirstOrDefault(p => p.Identity == target) ??
                                Players.FirstOrDefault(p => p.Play.Contains(target)) ?? Active;
            using (As(owner))
            {
                if (target.Def != null && target.Def.Kind == CardType.Ally)
                {
                    if (Villain.Stunned)
                    {
                        Villain.Status &= ~Status.Stunned;
                        Say($"{Josa.Iga(Villain.Name)} 기절 상태라 공격하지 못합니다. (기절 제거)");
                        Ui.Animate(AnimKind.Status, Villain.Uid, "기절!");
                        Ui.Refresh();
                        Ui.Pause(320);
                        return;
                    }
                    // 결정1(2026-12-25) — 부스트 금지는 새로 주는 단계만 막는다.
                    //   이미 쌓인 뒷면 부스트는 이번 공격의 뒤집기 단계에서 공개되므로
                    //   skipBoost여도 0장으로 지연 공개를 등록한다(DrawBoostCards가
                    //   뒷면 부스트를 가져간다). 종전에는 등록 자체를 건너뛰어
                    //   동료 대상 공격에서만 뒷면 부스트가 남았다.
                    {
                        int boostN = skipBoost ? 0 : 1 + VillainExtraBoostCards;
                        DeferAttackBoost(Villain, boostN, () => DrawBoostCards(boostN, source, BoostKind.Attack, VillainAtk, boostForbidden: skipBoost), skipBoost);   // 구간5B
                    }
                    VillainExtraBoostCards = 0;
                    bool prev = W102EnergyChannelAttack;
                    W102EnergyChannelAttack = overkill;
                    try { AttackPlayer(VillainAtk, overkill || W102AttackOverkill(Villain), false, source, true, Villain, target); }
                    finally { W102EnergyChannelAttack = prev; }
                }
                else
                {
                    if (skipBoost) Wave2SkipBoostForAttack = true;
                    // 구간56 E4 — 에너지 채널 반격 압살은 아이덴티티 대상에서도 적용된다.
                    bool prev = W102EnergyChannelAttack;
                    W102EnergyChannelAttack = overkill;
                    try { VillainAttacks(source); }
                    finally { W102EnergyChannelAttack = prev; }
                }
            }
        }

        /// <summary>[[미등록]] 특성을 가진 아이덴티티인가.</summary>
        public bool W102IsUnregistered(PlayerState p)
        {
            if (p == null || p.Identity == null) return false;
            if (HasTrait(p.Identity, "Unregistered")) return true;
            // 반란 히어로 사냥(56097b): 각 히어로는 [[미등록]] 특성을 얻는다.
            if (p.Form == Form.Hero && MainScheme != null && W102Code(MainScheme, "56097b") && !IsTextBlanked(MainScheme))
                return true;
            // 정부 청부업자(56120): 각 아이덴티티는 [[미등록]] 특성을 얻는다.
            if (SideSchemes.Any(s => W102Code(s, "56120") && !IsTextBlanked(s))) return true;
            return false;
        }

        /// <summary>HasTrait 훅 — 의무·장착물이 주는 특성.</summary>
        public bool W102GrantedTrait(Card c, string trait)
        {
            if (c == null) return false;
            if (string.Equals(trait, "Unregistered", StringComparison.OrdinalIgnoreCase))
            {
                PlayerState p = Players.FirstOrDefault(x => x.Identity == c);
                if (p == null) return false;
                if (p.Play.Any(x => (W102Code(x, "56106") || W102Code(x, "56114")) && !IsTextBlanked(x)))
                    return true;
                if (p.Form == Form.Hero && MainScheme != null && W102Code(MainScheme, "56097b") && !IsTextBlanked(MainScheme))
                    return true;
                if (SideSchemes.Any(s => W102Code(s, "56120") && !IsTextBlanked(s))) return true;
                return false;
            }
            if (c.Attachments == null) return false;
            if (string.Equals(trait, "Aerial", StringComparison.OrdinalIgnoreCase))
                return c.Attachments.Any(a => W102Code(a, "56066") && !IsTextBlanked(a));
            if (string.Equals(trait, "Avenger", StringComparison.OrdinalIgnoreCase))
                return c.Attachments.Any(a => W102Code(a, "56080") && !IsTextBlanked(a));
            return false;
        }

        // ────────────────────────────────────────── 셋업

        public void RunW102ScenarioSetup()
        {
            if (!IsW102RegistrationScenario || GameEnded) return;
            W102SetAsidePlayerCards.Clear();
            W102NegativeZonePrisoners.Clear();
            W102LeaderDamageImmuneThisPhase = false;
            W102LeaderDamageImmuneStamp = -1;
            W102CutOffSupportUsed.Clear();
            // 리더 플레이어 카드는 대전 전용 — 따로 빼 둔다(이젠 사적인 일이야로 손에 넣을 수 있다).
            string[] playerCards = IsW102IronManScenario
                ? new[] { "56129", "56130", "56131", "56132" }
                : new[] { "56133", "56134", "56135", "56136" };
            foreach (string code in playerCards)
            {
                Card c = NewCard(code);
                c.Zone = Zone.SetAside;
                W102SetAsidePlayerCards.Add(c);
            }
            // 메인 음모 1B: 팀에 플레이어가 2명 이상이면 방해 2[per_hero].
            if (PlayerCount > 1 && MainScheme != null)
            {
                int hinder = 2 * PlayerCount;
                PlaceThreat(MainScheme, hinder, "방해", allowInterrupt: false);
                Say($"{MainScheme.Name}: 플레이어가 2명 이상이라 방해 2[per_hero]로 시작 위협 {hinder}개를 놓습니다.");
            }
            // 협동 모드 셋업: 선택한 리더의 부가 음모를 찾아 공개한다.
            string leaderScheme = IsW102IronManScenario ? "56072" : "56104";
            Card scheme = W102FindEncounter(c => W102Code(c, leaderScheme));
            if (scheme != null)
            {
                Say($"셋업(협동): 리더의 부가 음모 {Josa.QEul(scheme.Name)} 찾아 공개합니다.");
                PutSideScheme(scheme, "셋업", true);
                Shuffle(EncounterDeck);
            }
            // 리더 셋업 능력(I/III): 아이언맨 장착물 공개 / 에너지 채널 장착.
            if (Villain != null && !IsTextBlanked(Villain))
            {
                if (W102IsIronManLeader(Villain) &&
                    (W102Code(Villain, "56059") || W102Code(Villain, "56061")))
                    W102RevealIronManAttachment("아이언맨 (셋업)");
                else if (W102IsCaptainMarvelLeader(Villain) &&
                         (W102Code(Villain, "56092") || W102Code(Villain, "56094")))
                    W102AttachEnergyChannel("캡틴 마블 (셋업)");
            }
            // 구간56 E2 — 메인 음모 1B 공개될 때(RRG Appendix II 12b)는 셋업에서 해결한다.
            if (MainScheme != null && W102Code(MainScheme, "56096b"))
                W102MainSchemeRevealed(MainScheme);
            Ui.Refresh();
        }

        /// <summary>아이언맨 장착물을 찾아 공개한다(셋업·스타크 타워 격파).</summary>
        public void W102RevealIronManAttachment(string source)
        {
            var candidates = EncounterDeck.Concat(EncounterDiscard)
                .Where(c => c != null && c.Def != null && c.Def.Kind == CardType.Attachment &&
                            c.Def.Set == "iron_man_leader").ToList();
            if (candidates.Count == 0)
            {
                Say($"{source}: 조우 덱과 버린 카드 더미에 아이언맨 장착물이 없습니다.");
                return;
            }
            // 협동 모드 "적 팀이 찾는다" — 엄격한 규칙으로 적에게 유리한 쪽(공격 보정 큰 쪽)을 고른다.
            Card pick = candidates.OrderByDescending(c => c.Def.Atk + c.Def.Sch).First();
            EncounterDeck.Remove(pick);
            EncounterDiscard.Remove(pick);
            Shuffle(EncounterDeck);
            W102RevealFound(pick, source);
        }

        /// <summary>에너지 채널을 찾아 캡틴 마블에게 장착한다(셋업).</summary>
        public void W102AttachEnergyChannel(string source)
        {
            if (W102EnergyChannel != null) return;
            Card channel = W102FindEncounter(c => W102Code(c, "56098"));
            if (channel == null)
            {
                Say($"{source}: 조우 덱과 버린 카드 더미에서 에너지 채널을 찾지 못했습니다.");
                return;
            }
            Shuffle(EncounterDeck);
            channel.Zone = Zone.Play;
            channel.Host = Villain;
            channel.Counters = 0;
            if (Villain != null && !Villain.Attachments.Contains(channel))
                Villain.Attachments.Add(channel);
            Say($"{source}: 에너지 채널을 찾아 캡틴 마블에게 장착합니다.");
            Ui.Refresh();
        }

        // ────────────────────────────────────────── 수치·키워드 훅

        /// <summary>아이언맨 암약 보정 — [[테크]] 장착물마다 +1(최대 +3). 첨단 슈트(56131)도 [[테크]]로 취급.</summary>
        public int W102VillainSchBonus()
        {
            if (Villain == null || !W102IsIronManLeader(Villain) || IsTextBlanked(Villain)) return 0;
            int tech = Villain.Attachments.Count(a => a != null && a.Def != null && !IsTextBlanked(a) &&
                (HasTrait(a, "Tech") || W102Code(a, "56131")));
            return Math.Min(3, tech);
        }

        /// <summary>네거티브 존 감옥(56064b) 목표 위협 보정 — 아래 뒷면 카드마다 -1.</summary>
        public int W102MainSchemeMaxDelta()
        {
            if (MainScheme == null || !W102Code(MainScheme, "56064b") || IsTextBlanked(MainScheme)) return 0;
            return -W102NegativeZonePrisoners.Count;
        }

        /// <summary>리더 피해 불가(II/IV 공개된 단계).</summary>
        public bool W102DamageImmune(Card target)
        {
            return target != null && target == Villain && W102LeaderDamageImmuneThisPhase &&
                   W102LeaderDamageImmuneStamp == W71PhaseStamp;
        }

        /// <summary>
        /// 적 피해 조정 — 마크 V 아머(56069, 모든 피해) · 라이프 모델 디코이(56084, 공격) ·
        /// 코스믹 플라이트(56100, 공격 3 상한) · 편 가르기(56128a, 공격 2 상한).
        /// </summary>
        public int W102AdjustEnemyDamage(Card target, int amount, bool isAttack)
        {
            if (target == null || amount <= 0 || GameEnded) return amount;
            // 마크 V 아머: 아이언맨이 받을 피해를 대신 여기에 놓는다. 5점 이상이면 버린다.
            Card armor = target.Attachments.FirstOrDefault(a => W102Code(a, "56069") && !IsTextBlanked(a));
            if (armor != null && W102IsIronManLeader(target))
            {
                armor.Counters += amount;
                Say($"마크 V 아머: 아이언맨이 받을 피해 {amount}점을 대신 여기에 놓습니다. (누적 {armor.Counters}점)");
                if (armor.Counters >= 5) W102DiscardAttachment(armor, "마크 V 아머");
                Ui.Refresh();
                return 0;
            }
            if (!isAttack) return amount;
            // 라이프 모델 디코이: 공격 피해를 방지하고 버린다.
            Card decoy = target.Attachments.FirstOrDefault(a => W102Code(a, "56084") && !IsTextBlanked(a));
            if (decoy != null)
            {
                Say($"라이프 모델 디코이: {Josa.QIga(target.Name)} 공격으로 받을 피해 {amount}점을 방지하고 이 카드를 버립니다.");
                W102DiscardAttachment(decoy, "라이프 모델 디코이");
                return 0;
            }
            // 코스믹 플라이트: 캡틴 마블이 공격으로 3점을 초과해 받으려 하면 3으로 줄이고 버린다.
            Card flight = target.Attachments.FirstOrDefault(a => W102Code(a, "56100") && !IsTextBlanked(a));
            if (flight != null && W102IsCaptainMarvelLeader(target) && amount > 3)
            {
                Say($"코스믹 플라이트: 캡틴 마블이 공격으로 받을 피해 {amount}점을 3점으로 줄이고 이 카드를 버립니다.");
                W102DiscardAttachment(flight, "코스믹 플라이트");
                amount = 3;
            }
            // 편 가르기: 적 리더는 각 공격으로 피해 2점을 초과해 받지 않는다.
            if (target == Villain && amount > 2 &&
                SideSchemes.Any(s => W102Code(s, "56128a") && !IsTextBlanked(s)))
            {
                Say($"편 가르기: 적 리더가 이 공격으로 받는 피해를 2점으로 제한합니다. ({amount} → 2)");
                amount = 2;
            }
            return amount;
        }

        /// <summary>지구 최강의 히어로들(56077) — [[어벤져]] 하수인이 다른 [[어벤져]] 하수인의 인쇄 키워드를 얻는가.</summary>
        public bool W102AvengerKeywordShare(Card minion, Func<Card, bool> hasKeyword)
        {
            if (minion == null || !Minions.Contains(minion)) return false;
            if (!SideSchemes.Any(s => W102Code(s, "56077") && !IsTextBlanked(s))) return false;
            if (!HasTrait(minion, "Avenger")) return false;
            return Minions.Any(m => m != minion && !IsTextBlanked(m) &&
                                    HasTrait(m, "Avenger") && hasKeyword(m));
        }

        public bool W102IsStalwart(Card c)
        {
            if (c == null) return false;
            if (c.Attachments != null && c.Attachments.Any(a =>
                    (W102Code(a, "56067") || W102Code(a, "56099") || W102Code(a, "56084")) && !IsTextBlanked(a)))
                return true;
            return W102AvengerKeywordShare(c, m => m.Def.StalwartKeyword);
        }

        public bool W102IsSteady(Card c)
        {
            return W102AvengerKeywordShare(c, m => m.Def.Steady);
        }

        public bool W102HasGuard(Card minion)
        {
            if (minion == null || !Minions.Contains(minion)) return false;
            if (SideSchemes.Any(s => W102Code(s, "56111") && !IsTextBlanked(s))) return true;
            if (MainScheme != null && W102Code(MainScheme, "56121b") && !IsTextBlanked(MainScheme)) return true;
            return W102AvengerKeywordShare(minion, m => m.Def.Guard);
        }

        /// <summary>키워드 공유 보복분만(아크 원자로는 데이터 retaliate로 합산된다).</summary>
        public int W102RetaliateBonus(Card c)
        {
            if (c == null) return 0;
            int best = 0;
            if (W102AvengerKeywordShare(c, m => m.Def.Retaliate > 0))
                best = Minions.Where(m => m != c && HasTrait(m, "Avenger"))
                              .Select(m => m.Def.Retaliate).DefaultIfEmpty(0).Max();
            return best;
        }

        public int W102EnemyAtkBonus(Card attacker, Card targetIdentity)
        {
            if (attacker == null || IsTextBlanked(attacker)) return 0;
            // 케이프 킬러: [[미등록]] 아이덴티티를 공격할 때 공격력 +2.
            if (W102Code(attacker, "56105") && targetIdentity != null)
            {
                PlayerState p = Players.FirstOrDefault(x => x.Identity == targetIdentity);
                if (p != null && W102IsUnregistered(p)) return 2;
            }
            return 0;
        }

        public bool W102AttackOverkill(Card attacker)
        {
            if (attacker == null) return false;
            if (attacker == Villain && W102EnergyChannelAttack) return true;
            return attacker.Attachments != null &&
                   attacker.Attachments.Any(a => W102Code(a, "56118") && !IsTextBlanked(a));
        }

        public bool W102AttackPiercing(Card attacker)
        {
            if (attacker == null || IsTextBlanked(attacker)) return false;
            if (W102Code(attacker, "56087")) return true;   // 베놈
            // 초음속 펀치(56071) 히어로 공개 — 아이언맨에게 [[테크]] 장착물이 있으면 관통.
            if (attacker == Villain && W102PiercingNextVillainAttack) return true;
            return W102AvengerKeywordShare(attacker, m => m.Def.Piercing);
        }

        public bool W102AttackRanged(Card attacker)
        {
            if (attacker == null) return false;
            if (attacker.Attachments != null && attacker.Attachments.Any(a =>
                    (W102Code(a, "56065") || W102Code(a, "56118")) && !IsTextBlanked(a)))
                return true;
            return W102AvengerKeywordShare(attacker, m => m.Def.Ranged);
        }

        // ────────────────────────────────────────── 단계·공개 훅

        /// <summary>지원 차단(56063b) 강제 난입 — 배반 공개 시 위협 1(플레이어마다 단계당 1회).</summary>
        public void W102OnTreacheryRevealed(PlayerState revealer)
        {
            if (GameEnded || MainScheme == null || !W102Code(MainScheme, "56063b") || IsTextBlanked(MainScheme))
                return;
            PlayerState p = revealer ?? Active;
            if (p == null || W102CutOffSupportUsed.Contains(p)) return;
            W102CutOffSupportUsed.Add(p);
            Say($"지원 차단: {Josa.Iga(p.Label)} 배반 카드를 공개해 메인 음모에 위협 1개를 놓습니다.");
            PlaceThreat(MainScheme, 1, "지원 차단");
            Ui.Refresh();
        }

        /// <summary>대중의 분노(56122b) — 빌런 단계 1단계 뒤 각 플레이어 덱 맨 위 3장 버리기.</summary>
        public void W102AfterVillainPhaseStep1()
        {
            if (GameEnded || MainScheme == null || !W102Code(MainScheme, "56122b") || IsTextBlanked(MainScheme))
                return;
            Say("대중의 분노: 빌런 단계 1단계를 해결한 뒤 각 플레이어는 덱 맨 위 카드 3장을 버립니다.");
            foreach (PlayerState p in LivingPlayersFromFirst())
            {
                if (GameEnded) return;
                using (As(p)) DiscardTopCards(3, "대중의 분노");
            }
            Ui.Refresh();
        }

        public void W102EndOfPhase()
        {
            W102LeaderDamageImmuneThisPhase = false;
            W102LeaderDamageImmuneStamp = -1;
            W102CutOffSupportUsed.Clear();
        }

        /// <summary>적 공격 뒤 — 팔라딘의 권총 버리기 · 과잉 진압 ★부스트 후속 · 초음속 펀치 관통 해제.</summary>
        public void W102AfterEnemyAttack(Card attacker)
        {
            if (attacker == null || GameEnded) return;
            Card pistol = attacker.Attachments.FirstOrDefault(a => W102Code(a, "56118"));
            if (pistol != null) W102DiscardAttachment(pistol, "팔라딘의 권총");
            W102PiercingNextVillainAttack = false;
            W102ResolvePendingLeaderAttack();
        }

        /// <summary>초음속 펀치(56071) 히어로 공개 — 이번 아이언맨 공격은 관통을 얻는다.</summary>
        public bool W102PiercingNextVillainAttack;

        /// <summary>
        /// 하수인 등장 — 지구 최강의 히어로들 키워드 공유(강인함·신속)와
        /// 반란 히어로 사냥(56097b)의 [[미등록]] 부여 카드 공개 반응.
        /// </summary>
        public void W102MinionEntered(Card minion, bool isRevealed)
        {
            if (minion == null || GameEnded) return;
            if (W102AvengerKeywordShare(minion, m => m.Def.ToughOnEntry) && !minion.Tough)
            {
                Say($"지구 최강의 히어로들: {Josa.QEun(minion.Name)} 다른 [[어벤져]] 하수인의 강인함 키워드를 얻어 강인함 상태 카드를 받습니다.");
                AddStatus(minion, Status.Tough, "지구 최강의 히어로들");
            }
            if (isRevealed && !minion.Def.Quickstrike &&
                W102AvengerKeywordShare(minion, m => m.Def.Quickstrike))
            {
                Say($"지구 최강의 히어로들: {Josa.QEun(minion.Name)} 신속 키워드를 얻어 곧바로 활성화합니다.");
                MinionActivation(minion);
            }
        }

        /// <summary>[[미등록]] 특성을 주는 카드가 공개된 뒤 — 반란 히어로 사냥(56097b) 강제 반응.</summary>
        public void W102AfterUnregisteredGranted(Card revealed)
        {
            if (GameEnded || revealed == null) return;
            if (MainScheme == null || !W102Code(MainScheme, "56097b") || IsTextBlanked(MainScheme)) return;
            if (W102Code(revealed, "56097b")) return;   // "다른 카드"만
            bool grants = W102Code(revealed, "56106") || W102Code(revealed, "56114") ||
                          W102Code(revealed, "56120");
            if (!grants) return;
            Say("반란 히어로 사냥: [[미등록]] 특성을 주는 카드가 공개되어 그 히어로 각각에게 피해 2점을 줍니다.");
            foreach (PlayerState p in LivingPlayersFromFirst())
            {
                if (GameEnded) return;
                if (p.Form == Form.Hero && W102IsUnregistered(p))
                    DealDamage(p.Identity, 2, false, "반란 히어로 사냥");
            }
            Ui.Refresh();
        }

        /// <summary>동료 등장 — 돌이킬 수 없다(56124b): 동료는 소진된 상태로 들어온다.</summary>
        public void W102OnAllyEntered(Card ally)
        {
            if (ally == null || GameEnded) return;
            if (MainScheme != null && W102Code(MainScheme, "56124b") && !IsTextBlanked(MainScheme) &&
                !ally.Exhausted)
            {
                ally.Exhausted = true;
                Say($"돌이킬 수 없다: '{ally.Name}' 동료는 소진된 상태로 플레이에 들어옵니다.");
                Ui.Refresh();
            }
        }

        /// <summary>
        /// 동료 격파 뒤 — 네거티브 존 감옥(56064b) 아래 뒷면으로,
        /// 캡틴 마블이 공격해 격파했으면 에너지 카운터 1개.
        /// </summary>
        public void W102AfterAllyDefeated(Card ally)
        {
            if (ally == null || GameEnded) return;
            Card attacker = W82CurrentAttacker;
            if (attacker != null && attacker == Villain && W102IsCaptainMarvelLeader(Villain) &&
                !IsTextBlanked(Villain))
                // 이 배치는 캡틴 마블 본인의 강제 반응이지 에너지 채널(56098)의
                // "공격한 뒤" 반응이 아니므로, 4개가 돼도 제거·반격이 일어나지 않는다.
                W102PlaceEnergyCounters(1, "캡틴 마블");
            if (MainScheme != null && W102Code(MainScheme, "56064b") && !IsTextBlanked(MainScheme) &&
                attacker != null && (attacker == Villain || Minions.Contains(attacker)))
            {
                foreach (PlayerState p in Players)
                {
                    p.Play.Remove(ally);
                    p.Discard.Remove(ally);
                }
                Play.Remove(ally);
                foreach (Card a in ally.Attachments.ToList()) DiscardFromPlay(a);
                ally.Attachments.Clear();
                ResetCard(ally);
                ally.Zone = Zone.SetAside;
                ally.FaceDown = true;
                ally.Host = MainScheme;
                W102NegativeZonePrisoners.Add(ally);
                Say($"네거티브 존 감옥: 적의 공격으로 격파된 {Josa.QEul(ally.Name)} 메인 음모 아래에 뒷면으로 놓습니다. (목표 위협 -{W102NegativeZonePrisoners.Count})");
                Ui.Refresh();
            }
        }

        /// <summary>
        /// 위협 제거 뒤 — 편 가르기(56128a·56206a·57039a·57081a) 마지막 위협이 제거되면
        /// 뒷면 조우 카드를 나눠주고 뒤집어 이젠 사적인 일이야를 선 플레이어에게 준다.
        /// 편 가르기는 영속이라 일반 부가 음모 격파 경로(CompleteSideScheme)를 타지 않으므로,
        /// 네 복사본 모두 여기서 강제 반응을 해결해야 한다. 처리했으면 true.
        /// </summary>
        public bool W102AfterThreatRemoved(Card scheme, bool cleared)
        {
            if (!cleared || scheme == null || scheme.Def == null || IsTextBlanked(scheme))
                return false;
            if (W102Code(scheme, "56206a")) { W103ChoosingSidesDefeated(scheme); return true; }
            if (W102Code(scheme, "57039a") || W102Code(scheme, "57081a"))
            {
                W104ChoosingSidesDefeated(scheme);
                return true;
            }
            if (!W102Code(scheme, "56128a")) return false;
            SideSchemes.Remove(scheme);
            Say("편 가르기: 마지막 위협이 제거되어 조우 덱 맨 위부터 각 플레이어에게 뒷면 조우 카드를 1장씩 나눠줍니다.");
            foreach (PlayerState p in LivingPlayersFromFirst())
                W102DealFromTop(5, p, "편 가르기");
            scheme.Def = CardDatabase.Get("56128b");
            scheme.Threat = 0;
            scheme.FaceDown = false;
            PlayerState first = Players[Math.Max(0, Math.Min(Players.Count - 1, FirstPlayerIndex))];
            scheme.Zone = Zone.Play;
            scheme.Owner = first;
            if (!first.Play.Contains(scheme)) first.Play.Add(scheme);
            Say($"편 가르기가 뒤집혀 '이젠 사적인 일이야'가 되어 선 플레이어({first.Label})에게 갑니다.");
            Ui.Refresh();
            return true;
        }
    }
}
