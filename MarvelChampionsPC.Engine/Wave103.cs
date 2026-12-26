using System;
using System.Collections.Generic;
using System.Linq;

namespace MarvelChampionsPC.Engine
{
    /// <summary>
    /// Wave 10 구간 C — 시빌 워 저항군 리더부 + PvP 공용(코드 56137~56214, 87면).
    /// 캡틴 아메리카·스파이더우먼 리더 시나리오(협동 모드: 리더 = 빌런),
    /// 저항군 모듈러 8종(뉴 어벤저스·시크릿 어벤저스·네이머·아틀란티스인·스파이더맨·
    /// 디펜더스·헬스키친·클록 &amp; 대거), 표준 PVP, 리더 플레이어 카드 56207~56214.
    /// 카드별 효과는 Wave103Cards.cs, 등록은 Cards/Handlers/Wave103Handlers.cs.
    /// 데이터는 tools/wave10_56c_fragment.json 조각으로 병합한다(cards.json 직접 편집 금지 구간).
    ///
    /// ── 공용 파일 훅 호출 지점(중앙 병합 담당) ──
    ///  1. Game.cs 셋업(RunW99ScenarioSetup 옆):            RunW103ScenarioSetup();
    ///  2. Encounter.cs SideSchemeBaseThreat 인당 표 추가:  56149 → 3, 56179 → 3, 56206a → 4
    ///     (실물 인쇄 3[per_hero]/3[per_hero]/4[per_hero] 이미지 확인. 나머지 부가 음모는
    ///      고정 3 + 방해 1[per_hero], 56183은 고정 2 + 공개될 때 2[per_hero].)
    ///  3. Game.cs DealDamage 피해 확정 전(W99DamageImmune 옆):
    ///        if (W103DamageImmune(target)) { Say(...); return 0; }
    ///        amount = W103CapAttackDamage(target, amount, isAttack); // 편 가르기 상한 2
    ///        amount = W103ReduceLeaderAttackDamage(target, amount, isAttack); // 자체 추진 활공
    ///     (isAttack 판정이 없는 지점에서는 공격 피해 경로에서만 true로 넘긴다.)
    ///  4. Game.cs AddStatus 상태 확정 뒤:                  W103AfterStatusPlaced(target);
    ///     확고 판정(W99VillainStalwart 옆):                W103IsStalwart(target)
    ///     침착 판정(W99IsSteady 옆):                       W103IsSteady(target)
    ///     단, 감염 면역(56175) 강제 난입은 AddStatus 진입 전:
    ///        if (W103TryContaminantImmunity(target, st)) return;
    ///  5. Encounter.cs 배반 공개 해결 시작:                W103OnTreacheryRevealed(Active);
    ///     (멋진 기교 기술 카운터 + 공개반란 위협. Active = 공개한 플레이어)
    ///  6. VillainPhase.cs 빌런 단계 1단계(위협 배치) 해결 뒤:
    ///                                                        W103AfterVillainPhaseStep1();
    ///     단계 종료(플레이어/빌런):                        W103EndOfPhase();
///     1단계 위협 배치량에 가속 토큰 합산:               threat += W103AccelTokenThreat();
    ///  7. VillainPhase.cs 적 공격 개시(공격자 확정 직후, 방어 창 전):
    ///        int w103Bonus = W103BeforeLeaderAttack(attacker); // 스파이더우먼 기술 카운터
    ///        if (W103TryNoYouMove(attacker)) { 공격 대상을 아군 리더로 교체/취소; }
    ///     공격력 계산: atk += W103LeaderAttackBonus(attacker, undefended);
    ///     압살/관통/원거리 판정: W103AttackOverkill(attacker) · W103AttackPiercing(attacker)
    ///        · W103AttackRanged(attacker) · W103AttackLosesPiercing(target)
    ///     보복 계산: retaliate += W103RetaliateBonus(target);
    ///     적 공격 종료 뒤(W99AfterEnemyAttack 옆):         W103AfterEnemyAttack(attacker);
    ///     적 암약 위협 배치 뒤(W99AfterVillainSchemes 옆):  W103AfterLeaderSchemes(placedThreat);
    ///  8. PlayerActions.cs 히어로/동료 기본 공격 피해 확정 뒤:
    ///                                                        W103AfterBasicAttack(attacker, target, dealt);
    ///     (캡의 방패 이동 강제 반응 · 캡의 헬멧 히어로 반응)
    ///     기본 공격/저지/암약 개시 전(얽혀 버림 강제 난입):
    ///        if (W103TryTangledUp(character)) { 그 사용을 취소; return; }
    ///  9. 경호 판정:                                       W103MinionHasGuard(minion)
    ///     위협 제거 차단(RemoveThreat 진입):               W103ThreatRemovalBlocked(scheme)
    /// 10. Encounter.cs ResolveObligation(W99 옆):          if (W103ResolveObligation(c)) { Ui.Refresh(); return; }
    ///     PlayerActions.cs ActivateCardCore(W99CardAction 옆):
    ///        if (W103CardAction(c)) { Ui.Refresh(); return; }
    ///     발동 가능 판정(W99IsActivatable 옆):             W103IsActivatable(c)
    /// 11. PlayerActions.cs ApplyPayment 자원 사용 뒤:      W103ResourceUsed(o.Card);
    ///     (국민 영웅·비밀 연락망 히어로 반응 — 손에서 소비된 자원 카드 기준)
///     PlayerActions.cs 카드 플레이 뒤(W91AfterCardPlayed 옆): W103UpgradePlayed(card);
///     (맞히기 힘든 상대 56213 장착 — AllyEnter 핸들러는 보조 등록)
    /// 12. Core.cs PackOwner "56"→"cw" · Ui/Menu.cs PackNameKo "cw" ·
    ///     Progress.cs 해금 사슬(캡틴 아메리카/스파이더우먼 시나리오 unlockAfter는
    ///     등록 찬성파 구간과 합칠 때 확정 — 조각에는 비워 둠)
    /// 13. 재판 별칭: 없음. 56145·56146·56147·56148·56149·56174~56178·56205는
    ///     플레이어 카드 재판이 아니라 조우 카드로 재설계된 카드라 원본 핸들러를
    ///     공유하지 않고 이 구간 핸들러가 따로 맡는다.
    /// 14. 메인 음모 변형(56199b 단결 촉구·56200b 잠적·56201b 게릴라전·56202b 탈옥 작전):
    ///     카드 효과 구현 완료. 게임 시작 때 같은 진영 1단계/2단계에서 고를 수 있고
    ///     (사전 구성=추천), 선택 적용은 Game.ApplyCivilWarMainSchemeChoice 가 맡는다(2026-12-25).
    /// </summary>
    public sealed partial class Game
    {
        // ────────────────────────────────────────── 식별

        public bool IsW103CapScenario =>
            Scenario != null && Scenario.Key == "captain_america_leader";

        public bool IsW103SpiderWomanScenario =>
            Scenario != null && Scenario.Key == "spider_woman_leader";

        public bool IsW103ResistanceScenario => IsW103CapScenario || IsW103SpiderWomanScenario;

        public bool W103Expert => Setup != null && Setup.Difficulty == Difficulty.Expert;

        public static bool W103Code(Card c, string code) =>
            c != null && c.Def != null && c.Def.Code == code;

        public static bool W103IsCapLeader(Card c) =>
            c != null && c.Def != null &&
            (c.Def.Code == "56137" || c.Def.Code == "56138" ||
             c.Def.Code == "56139" || c.Def.Code == "56140");

        public static bool W103IsSpiderWomanLeader(Card c) =>
            c != null && c.Def != null &&
            (c.Def.Code == "56168" || c.Def.Code == "56169" ||
             c.Def.Code == "56170" || c.Def.Code == "56171");

        /// <summary>적 리더 = 빌런 자리. 모듈러만 다른 시나리오에 넣어도 리더 판정은 빌런 기준이다.</summary>
        public Card W103EnemyLeader => Villain;

        // ────────────────────────────────────────── 상태

        /// <summary>
        /// 아군(당신의) 리더 — 대전(PvP) 모드 전용 자리. 협동 모드에서는 null이며,
        /// "당신의 리더"를 지칭하는 효과는 카드 문구대로 리더가 없는 경우로 해결한다.
        /// </summary>
        public Card W103OwnLeader;

        /// <summary>아군 리더의 메인 음모 위협(PvP 추상 추적 — 협동 모드에서는 쓰지 않는다).</summary>
        public int W103OwnMainThreat;

        /// <summary>따로 빼 둔 리더 플레이어 카드(캡 56207~56210 / 스파이더우먼 56211~56214).</summary>
        public readonly List<Card> W103SetAsidePlayerCards = new List<Card>();

        /// <summary>리더 II/IV 공개될 때 — 이번 단계 동안 리더는 피해를 받지 않는다.</summary>
        public bool W103LeaderDamageImmuneThisPhase;

        /// <summary>면역이 걸린 단계 스탬프(Round/Phase) — 단계가 바뀌면 자동으로 풀린다.</summary>
        public int W103LeaderDamageImmuneStamp = -1;

        /// <summary>공개반란(56172b) — 이번 단계에 이미 위협을 놓은 플레이어(플레이어마다 단계당 1회).</summary>
        public readonly HashSet<PlayerState> W103OpenRebellionUsed = new HashSet<PlayerState>();

        /// <summary>이번 스파이더우먼 공격에서 제거한 기술 카운터 수(베놈 블라스트 키워드 판정).</summary>
        public int W103SkillCountersRemovedThisAttack = -1;

        /// <summary>베놈 블라스트로 개시한 공격인가(키워드 부여 대상 공격).</summary>
        public bool W103VenomBlastAttack;

        // ────────────────────────────────────────── 공용 헬퍼

        public bool W103Ask(string title, string message, string previewCode, string yesLabel)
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
        public Card W103FindEncounter(Func<Card, bool> pred)
        {
            Card c = EncounterDeck.FirstOrDefault(x => x != null && x.Def != null && pred(x));
            if (c != null) { EncounterDeck.Remove(c); return c; }
            c = EncounterDiscard.FirstOrDefault(x => x != null && x.Def != null && pred(x));
            if (c != null) { EncounterDiscard.Remove(c); return c; }
            return null;
        }

        /// <summary>찾은 조우 카드를 Active 플레이어에게 공개한다.</summary>
        public void W103RevealFound(Card c, string source)
        {
            if (c == null) return;
            Say($"{source}: {Josa.QEul(c.Name)} 찾아 공개합니다.");
            c.Zone = Zone.EncounterDeck;
            EncounterDeck.Insert(0, c);
            RevealEncounterCard(source, Active);
        }

        /// <summary>뒷면 조우 카드로 나눠준다.</summary>
        public void W103GiveFacedown(Card c, PlayerState p, string source)
        {
            if (c == null || p == null) return;
            ResetCard(c);
            c.Zone = Zone.SetAside;
            c.FaceDown = true;
            W97DealFacedownEncounter(p, c);
            Say($"{source}: {Josa.QEul(c.Name)} {p.Label}에게 뒷면 조우 카드로 나눠줍니다.");
            Ui.Refresh();
        }

        /// <summary>적 리더에게 뒷면 부스트 카드 1장(조우 덱 맨 위).</summary>
        public void W103GiveLeaderFacedownBoost(string source)
        {
            if (Villain == null) return;
            Card top = TopEncounter();
            if (top == null)
            {
                Say($"{source}: 조우 덱이 비어 뒷면 부스트 카드를 줄 수 없습니다.");
                return;
            }
            EncounterDeck.Remove(top);
            top.FaceDown = true;
            top.Zone = Zone.SetAside;
            Villain.FacedownBoosts.Add(top);
            Say($"{source}: 적 리더에게 뒷면 부스트 카드 1장을 줍니다. (뒷면 부스트 {Villain.FacedownBoosts.Count}장)");
            Ui.Refresh();
        }

        /// <summary>특정 카드를 적 리더의 뒷면 부스트 카드로 준다(격파된 하수인 등).</summary>
        public void W103GiveCardAsLeaderBoost(Card c, string source)
        {
            if (c == null || Villain == null) return;
            EncounterDiscard.Remove(c);
            ResetCard(c);
            c.FaceDown = true;
            c.Zone = Zone.SetAside;
            Villain.FacedownBoosts.Add(c);
            Say($"{source}: {Josa.QEul(c.Name)} 적 리더에게 뒷면 부스트 카드로 줍니다. (뒷면 부스트 {Villain.FacedownBoosts.Count}장)");
            Ui.Refresh();
        }

        /// <summary>조우 덱 맨 위 카드를 뒷면 조우 카드로 나눠준다.
        /// 묶음3 B10 결정(2026-12-25) — 적 팀 탐색은 맨 위부터 한 장씩(선택·섞기 없음).</summary>
        public void W103SearchTopDealFacedown(int n, PlayerState target, string source)
        {
            Card pick = TopEncounter();
            if (pick == null)
            {
                Say($"{source}: 조우 덱에 카드가 없습니다.");
                return;
            }
            EncounterDeck.Remove(pick);
            W103GiveFacedown(pick, target, source);
        }

        /// <summary>조우 덱 맨 위 카드를 적 리더의 뒷면 부스트로 준다.
        /// 묶음3 B10 결정과 같은 적응 — 적 팀 탐색(시크릿 어벤저스 56159)도 맨 위부터.</summary>
        public void W103SearchTopLeaderBoost(int n, string source)
        {
            Card pick = Villain == null ? null : TopEncounter();
            if (pick == null)
            {
                Say($"{source}: 조우 덱에 카드가 없습니다.");
                return;
            }
            EncounterDeck.Remove(pick);
            pick.FaceDown = true;
            pick.Zone = Zone.SetAside;
            Villain.FacedownBoosts.Add(pick);
            Say($"{source}: {Josa.QEul(pick.Name)} 적 리더에게 뒷면 부스트 카드로 줍니다.");
            Ui.Refresh();
        }

        /// <summary>같은 종류의 자원 3개 소비(캡의 헬멧 히어로 반응).</summary>
        public bool W103SpendSameType3(string title, string previewCode)
        {
            var p = new ChoicePrompt
            {
                Title = title, Message = "같은 종류의 자원 3개를 소비하세요. 종류를 고르세요.",
                PreviewCode = previewCode, CancelLabel = "취소", PlayerIndex = ActiveIndex,
            };
            p.Add("[energy] 에너지 3개");
            p.Add("[mental] 정신 3개");
            p.Add("[physical] 육체 3개");
            int pick = Choose(p);
            if (pick < 0 || pick > 2) return false;
            string mix = pick == 0 ? "eee" : pick == 1 ? "mmm" : "ppp";
            return W93SpendMix(mix, title, previewCode);
        }

        /// <summary>지정 자원 2종 소비(삼지창·뿔피리 히어로 행동).</summary>
        public bool W103SpendMix(string mix, string title, string previewCode)
        {
            return W93SpendMix(mix, title, previewCode);
        }

        // ────────────────────────────────────────── 캡의 방패 · 멋진 기교

        /// <summary>
        /// 플레이에 있는 캡의 방패(56143). 방패는 호스트의 Attachments에만 있고
        /// 플레이어 Play(AllPlay)에는 들어가지 않으므로, 장착될 수 있는 캐릭터
        /// (적/아군 리더·하수인·아이덴티티·동료)의 장착물을 직접 본다.
        /// (AllPlay만 보면 셋업 장착·이동·재장착이 전부 보이지 않아 방패가 복제됐다.)
        /// </summary>
        public Card W103CapShieldInPlay
        {
            get
            {
                var hosts = new List<Card>();
                if (Villain != null) hosts.Add(Villain);
                if (W103OwnLeader != null) hosts.Add(W103OwnLeader);
                hosts.AddRange(Minions);
                foreach (PlayerState p in Players)
                {
                    if (p.Identity != null) hosts.Add(p.Identity);
                    hosts.AddRange(p.Play.Where(c => c != null && c.Def != null &&
                        c.Def.Kind == CardType.Ally));
                }
                foreach (Card host in hosts)
                {
                    Card shield = host.Attachments.FirstOrDefault(a => W103Code(a, "56143"));
                    if (shield != null)
                    {
                        if (shield.Host == null) shield.Host = host;
                        return shield;
                    }
                }
                // 구 경로 호환: 플레이어 Play에 직접 놓인 방패.
                return AllPlay.FirstOrDefault(c => W103Code(c, "56143") && c.Host != null);
            }
        }

        /// <summary>캡의 방패가 장착된 캐릭터.</summary>
        public Card W103CapShieldHost => W103CapShieldInPlay?.Host;

        /// <summary>
        /// 캡의 방패를 대상에게 장착한다. 이미 다른 캐릭터에게 있으면 옮긴다.
        /// 캡틴 아메리카에게 장착되면 강제 반응으로 강인함 상태 카드를 준다.
        /// </summary>
        public void W103AttachCapShield(Card host, string source)
        {
            if (host == null) return;
            Card shield = W103CapShieldInPlay
                ?? W103FindEncounter(c => W103Code(c, "56143"))
                ?? NewCard("56143");
            if (shield.Host == host)
            {
                Say($"{source}: 캡의 방패는 이미 '{host.Name}'에게 장착되어 있습니다.");
                return;
            }
            if (shield.Host != null) shield.Host.Attachments.Remove(shield);
            foreach (PlayerState p in Players) p.Play.Remove(shield);
            shield.Zone = Zone.Play;
            shield.Host = host;
            shield.Owner = Active;
            if (!host.Attachments.Contains(shield)) host.Attachments.Add(shield);
            Say($"{source}: 캡의 방패가 '{host.Name}'에게 장착됩니다.");
            if (W103IsCapLeader(host) && !IsTextBlanked(host))
            {
                Say("캡틴 아메리카: 캡의 방패가 장착되어 강인함 상태 카드를 얻습니다.");
                AddStatus(host, Status.Tough, "캡틴 아메리카");
            }
            Ui.Refresh();
        }

        /// <summary>플레이에 있는 멋진 기교(56174).</summary>
        public Card W103FinesseInPlay =>
            Villain == null ? null
                : Villain.Attachments.FirstOrDefault(c => W103Code(c, "56174"));

        /// <summary>멋진 기교의 기술 카운터 수.</summary>
        public int W103SkillCounters => W103FinesseInPlay?.Counters ?? 0;

        /// <summary>멋진 기교에 기술 카운터를 놓는다(최대 3개).</summary>
        public void W103PlaceSkillCounters(int amount, string source)
        {
            Card finesse = W103FinesseInPlay;
            if (finesse == null || amount <= 0)
            {
                if (finesse == null) Say($"{source}: 플레이에 멋진 기교가 없어 기술 카운터를 놓을 수 없습니다.");
                return;
            }
            int before = finesse.Counters;
            finesse.Counters = Math.Min(3, finesse.Counters + amount);
            Say($"{source}: 멋진 기교에 기술 카운터 {finesse.Counters - before}개를 놓습니다. (기술 카운터 {finesse.Counters}개)");
            Ui.Refresh();
        }

        // ────────────────────────────────────────── 셋업

        public void RunW103ScenarioSetup()
        {
            if (Scenario == null || GameEnded) return;
            if (!IsW103ResistanceScenario) return;
            W103OwnLeader = null;
            W103OwnMainThreat = 0;
            W103LeaderDamageImmuneThisPhase = false;
            W103LeaderDamageImmuneStamp = -1;
            W103OpenRebellionUsed.Clear();
            W103SetAsidePlayerCards.Clear();

            // 리더 플레이어 카드를 따로 빼 둔다(이젠 사적인 일이야로 손에 더한다).
            string[] playerCards = IsW103CapScenario
                ? new[] { "56207", "56208", "56209", "56210" }
                : new[] { "56211", "56212", "56213", "56214" };
            foreach (string code in playerCards)
            {
                Card c = NewCard(code);
                c.Zone = Zone.SetAside;
                W103SetAsidePlayerCards.Add(c);
            }

            if (IsW103CapScenario)
            {
                // 셋업: 적 팀이 캡의 방패를 찾아 캡틴 아메리카에게 장착한다(+강인함).
                if (Villain != null) W103AttachCapShield(Villain, "셋업");
                // 협동 모드 셋업: 선택한 리더의 부가 음모를 찾아 공개한다.
                W103RevealLeaderSideScheme("56149");
            }
            else
            {
                // 셋업: 적 팀이 멋진 기교를 찾아 스파이더우먼에게 장착한다.
                Card finesse = W103FindEncounter(c => W103Code(c, "56174")) ?? NewCard("56174");
                if (Villain != null)
                {
                    finesse.Zone = Zone.Play;
                    finesse.Host = Villain;
                    finesse.Owner = Active;
                    finesse.Counters = 0;
                    Villain.Attachments.Add(finesse);
                    Say("셋업: 멋진 기교가 스파이더우먼에게 장착됩니다.");
                }
                W103RevealLeaderSideScheme("56179");
            }

            // 메인 음모 1B 방해: 팀에 플레이어가 2명 이상이면 방해 2[per_hero].
            if (PlayerCount > 1 && MainScheme != null && MainScheme.Def != null &&
                (MainScheme.Def.Code == "56141b" || MainScheme.Def.Code == "56172b" ||
                 MainScheme.Def.Code == "56199b" || MainScheme.Def.Code == "56200b" ||
                 MainScheme.Def.Code == "57044b"))
            {
                int hinder = 2 * PlayerCount;
                PlaceThreat(MainScheme, hinder, "방해", allowInterrupt: false);
                Say($"셋업: 메인 음모가 방해 2[per_hero]를 얻어 위협 {hinder}개를 놓고 시작합니다. (위협 {Threat})");
            }
            // 구간56 E2 — 메인 음모 1B 공개될 때(RRG Appendix II 12b)는 셋업에서 해결한다.
            if (MainScheme != null && W103Code(MainScheme, "56141b"))
                W103MainSchemeRevealed(MainScheme);
            Ui.Refresh();
        }

        private void W103RevealLeaderSideScheme(string code)
        {
            Card scheme = W103FindEncounter(c => W103Code(c, code));
            if (scheme == null)
            {
                Say($"셋업: 리더의 부가 음모({code})를 조우 덱에서 찾지 못했습니다.");
                return;
            }
            Say($"셋업(협동 모드): 리더의 부가 음모 {Josa.QEul(scheme.Name)} 찾아 공개합니다.");
            PutSideScheme(scheme, "셋업", true);
        }

        // ────────────────────────────────────────── 상시 효과 판정(훅)

        /// <summary>리더가 이번 단계 피해를 받지 않는가(II/IV 공개될 때).</summary>
        public bool W103DamageImmune(Card target)
        {
            if (target == null || GameEnded) return false;
            if (target == Villain && W103LeaderDamageImmuneThisPhase &&
                W103LeaderDamageImmuneStamp == W71PhaseStamp &&
                (W103IsCapLeader(target) || W103IsSpiderWomanLeader(target)))
                return true;
            // 아틀란티스의 지배자(56164): 각 [[아틀란티스]] 하수인은 피해를 받지 않는다.
            if (target.Def != null && target.Def.Kind == CardType.Minion &&
                HasTrait(target, "Atlantis") &&
                SideSchemes.Any(s => W103Code(s, "56164") && !IsTextBlanked(s)))
                return true;
            return false;
        }

        /// <summary>편 가르기(56206a): 적 리더는 각 공격으로 피해 2점을 초과해 받지 않는다.</summary>
        public int W103CapAttackDamage(Card target, int amount, bool isAttack)
        {
            if (!isAttack || target == null || target != Villain || amount <= 2) return amount;
            if (!SideSchemes.Any(s => W103Code(s, "56206a") && !IsTextBlanked(s))) return amount;
            Say($"편 가르기: 적 리더가 받는 공격 피해를 {amount}점에서 2점으로 제한합니다.");
            return 2;
        }

        /// <summary>자체 추진 활공(56179): 스파이더우먼이 공격 피해를 기술 카운터만큼 덜 받는다.</summary>
        public int W103ReduceLeaderAttackDamage(Card target, int amount, bool isAttack)
        {
            if (!isAttack || target == null || target != Villain || amount <= 0) return amount;
            if (!W103IsSpiderWomanLeader(target)) return amount;
            if (!SideSchemes.Any(s => W103Code(s, "56179") && !IsTextBlanked(s))) return amount;
            int reduce = Math.Min(amount, W103SkillCounters);
            if (reduce <= 0) return amount;
            Say($"자체 추진 활공: 기술 카운터 {W103SkillCounters}개만큼 스파이더우먼이 받는 공격 피해를 {reduce}점 줄입니다.");
            return amount - reduce;
        }

        /// <summary>확고 부여: 캡의 헬멧(56144)·저항군 투사(56191).</summary>
        public bool W103IsStalwart(Card c)
        {
            if (c == null || c.Attachments == null) return false;
            return c.Attachments.Any(a =>
                (W103Code(a, "56144") || W103Code(a, "56191")) && !IsTextBlanked(a));
        }

        /// <summary>침착 부여: 잠적(56200b) 메인 음모.</summary>
        public bool W103IsSteady(Card c)
        {
            if (c == null || c != Villain) return false;
            return MainScheme != null && W103Code(MainScheme, "56200b") && !IsTextBlanked(MainScheme);
        }

        /// <summary>경호 부여: 디펜더스(56188)·단결 촉구(56199b).</summary>
        public bool W103MinionHasGuard(Card minion)
        {
            if (minion == null || minion.Def == null || minion.Def.Kind != CardType.Minion) return false;
            if (SideSchemes.Any(s => W103Code(s, "56188") && !IsTextBlanked(s))) return true;
            if (MainScheme != null && W103Code(MainScheme, "56199b") && !IsTextBlanked(MainScheme)) return true;
            return false;
        }

        /// <summary>헬스키친을 지켜라(56193): [[디펜더]] 하수인이 있으면 위협 제거 불가.</summary>
        public bool W103ThreatRemovalBlocked(Card scheme)
        {
            if (!W103Code(scheme, "56193") || IsTextBlanked(scheme)) return false;
            return Minions.Any(m => HasTrait(m, "Defender") && !IsTextBlanked(m));
        }

        /// <summary>캡의 방패 보복 1.</summary>
        public int W103RetaliateBonus(Card c)
        {
            if (c == null || c.Attachments == null) return 0;
            Card shield = c.Attachments.FirstOrDefault(a => W103Code(a, "56143"));
            return shield != null && !IsTextBlanked(shield) ? 1 : 0;
        }

        /// <summary>캡의 방패: 장착된 캐릭터를 향한 공격은 관통을 잃는다.</summary>
        public bool W103AttackLosesPiercing(Card target)
        {
            if (target == null || target.Attachments == null) return false;
            return target.Attachments.Any(a => W103Code(a, "56143") && !IsTextBlanked(a));
        }

        /// <summary>시크릿 어벤저스(56142b) 메인 음모: 적 리더 공격력 +1(방어되지 않으면 +2).</summary>
        public int W103LeaderAttackBonus(Card attacker, bool undefended)
        {
            if (attacker == null || attacker != Villain) return 0;
            if (MainScheme == null || !W103Code(MainScheme, "56142b") || IsTextBlanked(MainScheme)) return 0;
            return undefended ? 2 : 1;
        }

        /// <summary>압살 부여: 슈퍼 솔저 세럼(56145)·베놈 블라스트 기술 카운터 3개 이상.</summary>
        public bool W103AttackOverkill(Card attacker)
        {
            if (attacker == null || attacker != Villain) return false;
            if (attacker.Attachments.Any(a => W103Code(a, "56145") && !IsTextBlanked(a))) return true;
            return W103VenomBlastAttack && W103SkillCountersRemovedThisAttack >= 3;
        }

        /// <summary>관통 부여: 넵튠의 삼지창(56161)·베놈 블라스트 기술 카운터 2개 이상.</summary>
        public bool W103AttackPiercing(Card attacker)
        {
            if (attacker == null) return false;
            if (attacker.Attachments != null &&
                attacker.Attachments.Any(a => W103Code(a, "56161") && !IsTextBlanked(a))) return true;
            return attacker == Villain && W103VenomBlastAttack && W103SkillCountersRemovedThisAttack >= 2;
        }

        /// <summary>원거리 부여: 베놈 블라스트 기술 카운터 1개 이상.</summary>
        public bool W103AttackRanged(Card attacker)
        {
            return attacker != null && attacker == Villain &&
                   W103VenomBlastAttack && W103SkillCountersRemovedThisAttack >= 1;
        }

        // ────────────────────────────────────────── 타이밍 훅

        /// <summary>
        /// 적 리더 공격 개시 직전 — 스파이더우먼 강제 난입(기술 카운터 전부 제거, 그만큼 공격력 +).
        /// 돌려주는 값을 이번 공격력에 더한다.
        /// </summary>
        public int W103BeforeLeaderAttack(Card attacker)
        {
            W103SkillCountersRemovedThisAttack = -1;
            if (attacker == null || attacker != Villain || !W103IsSpiderWomanLeader(attacker)) return 0;
            if (IsTextBlanked(attacker)) return 0;
            Card finesse = W103FinesseInPlay;
            if (finesse == null || finesse.Counters <= 0)
            {
                W103SkillCountersRemovedThisAttack = 0;
                return 0;
            }
            int removed = finesse.Counters;
            finesse.Counters = 0;
            W103SkillCountersRemovedThisAttack = removed;
            Say($"스파이더우먼: 멋진 기교의 기술 카운터 {removed}개를 모두 제거해 이번 공격의 공격력 +{removed}을 얻습니다.");
            Ui.Refresh();
            return removed;
        }

        /// <summary>적 공격 종료 뒤 — 슈퍼 솔저 세럼 버리기 · 베놈 블라스트 키워드 정리.</summary>
        public void W103AfterEnemyAttack(Card attacker)
        {
            if (attacker != null && attacker == Villain && attacker.Attachments != null)
            {
                Card serum = attacker.Attachments.FirstOrDefault(a => W103Code(a, "56145"));
                if (serum != null && !IsTextBlanked(serum))
                {
                    attacker.Attachments.Remove(serum);
                    serum.Host = null;
                    ResetCard(serum);
                    ToEncounterDiscard(serum);
                    Say("슈퍼 솔저 세럼: 공격이 끝나 이 카드를 버립니다.");
                }
            }
            W103VenomBlastAttack = false;
            W103SkillCountersRemovedThisAttack = -1;
            Ui.Refresh();
        }

        /// <summary>
        /// 구간57 E2 — 프로테우스의 뿔피리(56162) 강제 난입: 장착된 캐릭터가
        /// 암약할 때 그 캐릭터에게 강인함 상태 카드를 준다. 혼란으로 암약이
        /// 취소되는 경우에는 부르지 않는다(암약 성립 뒤 호출).
        /// </summary>
        public void W103HornOfProteusSchemes(Card character)
        {
            if (character == null || GameEnded || character.Attachments == null) return;
            Card horn = character.Attachments.FirstOrDefault(a => W103Code(a, "56162"));
            if (horn == null || IsTextBlanked(horn)) return;
            Say($"프로테우스의 뿔피리: 강제 난입으로 {Josa.QIga(character.Name)} 강인함 상태 카드를 얻습니다.");
            AddStatus(character, Status.Tough, "프로테우스의 뿔피리");
        }

        /// <summary>적 리더 암약 뒤 — 다크포스(56196) 강제 반응.</summary>
        public void W103AfterLeaderSchemes(int placedThreat)
        {
            if (Villain == null || placedThreat <= 0) return;
            Card dark = Villain.Attachments.FirstOrDefault(a => W103Code(a, "56196"));
            if (dark == null || IsTextBlanked(dark)) return;
            int remove = Math.Min(placedThreat, W103OwnMainThreat);
            W103OwnMainThreat -= remove;
            Say($"다크포스: 당신의 리더의 메인 음모에서 위협 {remove}개를 제거합니다. 이 카드를 버립니다.");
            Villain.Attachments.Remove(dark);
            dark.Host = null;
            ResetCard(dark);
            ToEncounterDiscard(dark);
            Ui.Refresh();
        }

        /// <summary>
        /// 배반 카드가 공개될 때 — 멋진 기교 기술 카운터 1개(강제 난입),
        /// 공개반란(56172b) 위협 1개(플레이어마다 단계당 1회).
        /// </summary>
        public void W103OnTreacheryRevealed(PlayerState revealer)
        {
            if (GameEnded) return;
            if (W103FinesseInPlay != null && !IsTextBlanked(W103FinesseInPlay))
                W103PlaceSkillCounters(1, "멋진 기교");
            if (MainScheme != null && W103Code(MainScheme, "56172b") && !IsTextBlanked(MainScheme) &&
                revealer != null && !W103OpenRebellionUsed.Contains(revealer))
            {
                W103OpenRebellionUsed.Add(revealer);
                Say("공개반란: 배반 카드가 공개되어 메인 음모에 위협 1개를 놓습니다.");
                PlaceThreat(MainScheme, 1, "공개반란");
            }
        }

        /// <summary>상태 카드가 놓인 뒤 — 게릴라전(56201b) 강제 반응.</summary>
        public void W103AfterStatusPlaced(Card target)
        {
            if (target == null || target != Villain || GameEnded) return;
            if (MainScheme == null || !W103Code(MainScheme, "56201b") || IsTextBlanked(MainScheme)) return;
            Say("게릴라전: 적 리더에게 상태 카드가 놓여 메인 음모에 위협 1개를 놓습니다.");
            PlaceThreat(MainScheme, 1, "게릴라전");
        }

        /// <summary>
        /// 감염 면역(56175) 강제 난입 — 스파이더우먼이 기절/혼란하려 하면 대신 버리고 강인함.
        /// 처리했으면 true(AddStatus를 중단한다).
        /// </summary>
        public bool W103TryContaminantImmunity(Card target, Status st)
        {
            if (target == null || target != Villain) return false;
            if (st != Status.Stunned && st != Status.Confused) return false;
            Card immunity = target.Attachments.FirstOrDefault(a => W103Code(a, "56175"));
            if (immunity == null || IsTextBlanked(immunity)) return false;
            target.Attachments.Remove(immunity);
            immunity.Host = null;
            ResetCard(immunity);
            ToEncounterDiscard(immunity);
            Say("감염 면역: 스파이더우먼이 기절/혼란하는 대신 이 카드를 버리고 강인함 상태 카드를 얻습니다.");
            AddStatus(target, Status.Tough, "감염 면역");
            Ui.Refresh();
            return true;
        }

        /// <summary>
        /// 얽혀 버림(56181) 강제 난입 — 장착된 캐릭터가 암약/저지/공격하려 하면 대신 버린다.
        /// true면 그 사용을 취소한다.
        /// </summary>
        public bool W103TryTangledUp(Card character)
        {
            if (character == null || character.Attachments == null) return false;
            Card tangled = character.Attachments.FirstOrDefault(a => W103Code(a, "56181"));
            if (tangled == null || IsTextBlanked(tangled)) return false;
            character.Attachments.Remove(tangled);
            tangled.Host = null;
            ResetCard(tangled);
            ToEncounterDiscard(tangled);
            Say($"얽혀 버림: {Josa.QIga(character.Name)} 암약/저지/공격하는 대신 이 카드를 버립니다.");
            Ui.Refresh();
            return true;
        }

        /// <summary>빌런 단계 1단계 해결 뒤 — 슈퍼히어로 탈옥 작전(56202b) 강제 반응.</summary>
        public void W103AfterVillainPhaseStep1()
        {
            if (GameEnded) return;
            if (MainScheme == null || !W103Code(MainScheme, "56202b") || IsTextBlanked(MainScheme)) return;
            foreach (PlayerState p in LivingPlayersFromFirst())
            {
                if (GameEnded) return;
                Card top = TopEncounter();
                if (top == null) return;
                EncounterDeck.Remove(top);
                Say($"슈퍼히어로 탈옥 작전: {Josa.Iga(p.Label)} 조우 덱 맨 위 {Josa.QEul(top.Name)} 버립니다.");
                if (top.Def != null && top.Def.Kind == CardType.Minion)
                {
                    using (As(p)) PutMinion(top, false);
                    Say($"슈퍼히어로 탈옥 작전: '{top.Name}' 하수인이 {Josa.Wa(p.Label)} 교전한 상태로 플레이에 들어옵니다.");
                }
                else ToEncounterDiscard(top);
            }
            Ui.Refresh();
        }

        /// <summary>아틀란티스의 공격(56167) 가속 토큰 합계 — 빌런 단계 1단계 위협에 더한다.</summary>
        public int W103AccelTokenThreat()
        {
            return SideSchemes.Where(s => W103Code(s, "56167") && !IsTextBlanked(s))
                .Sum(s => Math.Max(0, s.Counters));
        }

        /// <summary>단계 종료 정리 — 리더 피해 면역·공개반란 제한 초기화.</summary>
        public void W103EndOfPhase()
        {
            W103LeaderDamageImmuneThisPhase = false;
            W103LeaderDamageImmuneStamp = -1;
            W103OpenRebellionUsed.Clear();
        }

        /// <summary>
        /// 기본 공격 뒤 — 캡의 방패 강제 반응(피해 준 공격자/리더에게 이동),
        /// 캡의 헬멧 히어로 반응(같은 종류 자원 3개로 버리기 제안).
        /// </summary>
        public void W103AfterBasicAttack(Card attacker, Card target, int dealt)
        {
            if (attacker == null || target == null || GameEnded) return;
            // 아이덴티티 카드는 형태에 따라 Def가 일상/히어로 면으로 바뀌므로
            // Kind(Hero)만 보면 일상 면일 때 히어로 공격자를 놓친다. 기본 공격
            // 뒤에만 불리는 훅이라 아이덴티티 카드 자체로 판정한다(동료 제외).
            PlayerState attackerOwner = Players.FirstOrDefault(p => p.Identity == attacker);
            bool attackerIsIdentity = attackerOwner != null ||
                (attacker.Def != null && attacker.Def.Kind == CardType.Hero);
            bool attackerIsHero = attackerOwner != null
                ? attackerOwner.Form == Form.Hero
                : attacker.Def != null && attacker.Def.Kind == CardType.Hero;
            // 웨이브10 검수 — 맞히기 힘든 상대(56213): 협동 근사로 아이덴티티에 장착된 경우
            //  기본 공격 해결 뒤 강제 반응으로 버린다(멋진 기교 카운터는 적 리더 장착물이라 생략).
            if (attackerIsIdentity)
            {
                Card hard = attacker.Attachments.FirstOrDefault(a => W103Code(a, "56213"));
                if (hard != null && !IsTextBlanked(hard))
                {
                    attacker.Attachments.Remove(hard);
                    hard.Host = null;
                    ResetCard(hard);
                    PlayerState hardOwner = hard.Owner ?? Active;
                    hardOwner.Discard.Add(hard);
                    hard.Zone = Zone.Discard;
                    Say("맞히기 힘든 상대: 강제 반응으로 이 카드를 버립니다.");
                    Ui.Refresh();
                }
            }
            Card shield = W103CapShieldInPlay;
            if (shield != null && shield.Host == target && dealt > 0 && !IsTextBlanked(shield) &&
                (attackerIsIdentity || W103IsCapLeader(attacker)))
            {
                Say($"캡의 방패: 공격해 피해를 준 '{attacker.Name}'에게 캡의 방패가 이동합니다.");
                W103AttachCapShield(attacker, "캡의 방패");
            }
            if (W103IsCapLeader(target) && attackerIsHero)
            {
                Card helmet = target.Attachments.FirstOrDefault(a => W103Code(a, "56144"));
                if (helmet != null && !IsTextBlanked(helmet) &&
                    W103Ask("캡의 헬멧", "히어로 반응: 같은 종류의 자원 3개를 소비해 캡의 헬멧을 버리겠습니까?",
                        "56144", "소비한다") &&
                    W103SpendSameType3("캡의 헬멧", "56144"))
                {
                    target.Attachments.Remove(helmet);
                    helmet.Host = null;
                    ResetCard(helmet);
                    ToEncounterDiscard(helmet);
                    Say("캡의 헬멧을 버립니다.");
                    Ui.Refresh();
                }
            }
        }

        /// <summary>
        /// 아니, 네가 비켜!(56207) 강제 난입 — 아군 리더가 있을 때만 발동한다.
        /// true면 공격을 아군 리더 상대로 해결해야 한다(호출 쪽이 대상 교체).
        /// </summary>
        public bool W103TryNoYouMove(Card attacker)
        {
            if (attacker == null || attacker != Villain || W103OwnLeader == null) return false;
            Card upgrade = Play.FirstOrDefault(c => W103Code(c, "56207") && !IsTextBlanked(c));
            if (upgrade == null) return false;
            Play.Remove(upgrade);
            ResetCard(upgrade);
            Active.Discard.Add(upgrade);
            upgrade.Zone = Zone.Discard;
            Say("아니, 네가 비켜!: 캡의 방패를 당신의 캡틴 아메리카 리더에게 장착하고, 이 공격을 대신 그를 상대로 해결합니다. 이 카드를 버립니다.");
            W103AttachCapShield(W103OwnLeader, "아니, 네가 비켜!");
            Ui.Refresh();
            return true;
        }

        /// <summary>자원 카드 소비 뒤 히어로 반응 — 국민 영웅(56210)·비밀 연락망(56214).</summary>
        public void W103ResourceUsed(Card card)
        {
            if (card == null || card.Def == null || GameEnded) return;
            if (Form != Form.Hero) return;
            if (W103Code(card, "56210"))
            {
                if (W103OwnLeader != null)
                {
                    Card top = TopEncounter();
                    if (top != null)
                    {
                        EncounterDeck.Remove(top);
                        top.FaceDown = true;
                        top.Zone = Zone.SetAside;
                        W103OwnLeader.FacedownBoosts.Add(top);
                        Say("국민 영웅: 당신의 캡틴 아메리카 리더에게 뒷면 부스트 카드 1장을 줍니다.");
                    }
                }
                else Say("국민 영웅: 당신의 리더가 없어 뒷면 부스트 카드를 줄 수 없습니다. (협동 모드)");
            }
            else if (W103Code(card, "56214"))
            {
                // 협동 모드에서는 적 스파이더우먼의 멋진 기교가 아니라 아군 리더의 것에 놓는다.
                Card finesse = W103OwnLeader?.Attachments.FirstOrDefault(a => W103Code(a, "56174"));
                if (finesse != null)
                {
                    finesse.Counters = Math.Min(3, finesse.Counters + 2);
                    Say($"비밀 연락망: 당신의 스파이더우먼 리더의 멋진 기교에 기술 카운터 2개를 놓습니다. (기술 카운터 {finesse.Counters}개)");
                }
                else Say("비밀 연락망: 당신의 리더의 멋진 기교가 없어 기술 카운터를 놓을 수 없습니다. (협동 모드)");
            }
            Ui.Refresh();
        }
    }
}
