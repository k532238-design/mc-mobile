using System;
using System.Collections.Generic;
using System.Linq;

namespace MarvelChampionsPC.Engine
{
    /// <summary>
    /// Wave 11 구간 B — Fear No Evil(코드 60) [[부하]] 빌런 5종
    /// (60065~60120, 60면): 불스아이·일렉트로·해머헤드·퍼플맨·타이포이드 메리.
    /// 카드별 효과는 Wave112Cards.cs, 등록은 Cards/Handlers/Wave112Handlers.cs.
    /// 데이터는 tools/wave11_60b_fragment.json 조각으로 병합한다(cards.json 직접 편집 금지 구간).
    /// 시나리오(메인 음모 5종+킹핀)·캠페인·모듈러는 구간 C(Wave113)가 맡고,
    /// 이 구간은 선택된 [[부하]] 빌런의 셋업(공개될 때)·카드 효과를 맡는다.
    /// 조각의 scenarios/mainScheme/mainSchemeA는 비워 두고 villainStages만
    /// 빌런 키(bullseye/electro/hammerhead/purple_man/typhoid_mary)로 넣었다
    /// (구간 C 조각이 시나리오 키로 같은 단계를 이미 등록하므로 병합 시 중복 주의).
    ///
    /// ── 공용 파일 훅 호출 지점(중앙 병합 담당) ──
    ///  1. Game.cs 셋업(RunW113ScenarioSetup 뒤 — 빌런 선택이 끝난 뒤여야 한다):
    ///                                                        RunW112ScenarioSetup();
    ///     Encounter.cs SideSchemeHinderPerHero 전문가 게이트: 60113a도 55061처럼
    ///     전문가 모드에서만 방해 3[per_hero] (본문 파서가 조건 없이 읽으므로 여기서 가린다).
    ///     인당 시작 위협 표 추가는 없다(부가 음모 전부 고정 시작 위협+방해/증폭).
    ///  2. 빌런 활성화 개시 3곳(VillainPhase.VillainActivation / Encounter.VillainAttacksCore /
    ///     VillainPhase.VillainSchemingCore) 맨 앞:  if (W112VillainCannotActivate()) return;
    ///     // 메리 워커(60113b) 장착 빌런은 활성화할 수 없다
    ///  3. 빌런 공격 부스트 장수(VillainActivation 공격 분기 boostCount /
    ///     VillainAttacksCore boostN의 비-skip 부분):  += W112VillainAttackExtraBoost();
    ///     // 판돈 올리기(60069) +1 · 전기 충전(60079) 충전 카운터 제거 시 +1·압살
    ///     DrawBoostCards 아이콘 합산(W102BoostIconBonus 옆):
    ///                                                        icons += W112BoostIconBonus(activatingEnemy);
    ///     // 불스아이 활성화 시 부스트 카드마다 아이콘 +1
    ///     ExtraBoostCount에 추가:  case "60074": case "60120": return W112ExtraBoostCount(boost);
    ///     // 모든 것이 무기다(불스아이 공격 중 +1장) · 핸드의 감시자(+1장)
    ///     PreDamageBoostCodes에 추가 + switch에 Cards.CardSystem.TryBoost(this, boost, false);
    ///     대상: 60074 60075 60090 60114 60115 60116 60117 60118 60119 60120
    ///     (전부 피해/위협 계산 전 해결이 맞는 ★부스트. 60073·퍼플맨 세트 ★는
    ///      "이 활성화 뒤"라 기존 ResolveBoostEffects 경로가 맞다.)
    ///  4. AttackPlayer 진입부(W106RedirectVillainAttack 옆):
    ///        targetedAlly = W112RedirectVillainAttack(attacker, targetedAlly);
    ///        overkill = overkill || W112PursuitOverkill(attacker, targetedAlly);
    ///     // 끈질긴 추격(60071) 동료로 돌리고 압살
    ///     AttackPlayer 말미(W102AfterEnemyAttack 옆):  W112AfterEnemyAttack(src, targetedAlly);
    ///     // 레이디 불스아이 추가 부스트 · 치명적인 사이 히어로 반응 · 추격 동료 제거
    ///     빌런 공격 종료 뒤 2곳(VillainActivation 공격 분기·VillainAttacksCore,
    ///     ResolveBoostEffects 뒤):                  W112AfterVillainAttack();
    ///     // 판돈 올리기 정리 · 에너지 개틀링건 재공격 · 해머헤드 기절
    ///     빌런 암약 종료 뒤 2곳(암약 분기·VillainSchemingCore, ResolveBoostEffects 뒤):
    ///                                                        W112AfterVillainSchemes();
    ///     // 일렉트로 충전 카운터 · 손상된 척추 피해 제거/뒤집기
    ///  5. Game.cs DealDamage(ApplyEventDamageBonus 뒤):
    ///        amount = W112AdjustVillainDamage(target, amount);
    ///        if (amount &lt;= 0) { Ui.Refresh(); return 0; }
    ///     // 아다만티움 척추(60068a) 3점 상한 · 조립 갑옷(60117) 전부 대신 받기
    ///     실제 피해 확정 뒤(W93AfterDamageDealt 옆):  if (real &gt; 0) W112AfterDamageDealt(target, real);
    ///     // 메리 워커 강제 반응(뒷면 조우 카드+뒤집기)
    ///     Game.cs VillainDefeated 맨 앞(W113 인터셉트 앞):
    ///        if (W112VillainDefeatIntercept()) return;
    ///     // 타이포이드/블러디 메리 격파 대신 토큰+체력 초기화, 토큰 3개면 승리
    ///  6. EndOfVillainPhase 맨 앞:                  W112EndOfVillainPhase();
    ///     // 불안정한 정신: 빌런 뒤집기 · 메리 워커 라운드 종료 뒤집기
    ///     단계 종료 공용 지점(W102EndOfPhase 옆):    W112EndOfPhase();
    ///     // 전기 충전 압살·강제 압살·추격 대상 플래그 정리(안전망)
    ///  7. 키워드/수치 판정:
    ///     V35 EnemySchemeValue:   v += W112MinionSchBonus(enemy);
    ///     // 카멜레온 +X · 마지아 행동대원 암약=마지아 적 수
    ///     V311IsVillainous:       || W112GrantVillainous(m)   // 퍼플맨 II/III [[조종]] 악당
    ///     V311DrawMinionBoost:    count += W112MinionExtraBoost(minion);
    ///     // 마지아 부두목: 당신이 기절이면 부스트 +1장
    ///     Game.cs 경호 판정:      || W112HasGuard(m)          // 퍼플맨 [[조종]] 경호
    ///     Gmw PatrolBlocksMainAgainstActive: || W112HasPatrol(m)  // 퍼플맨 III [[조종]] 순찰
    ///     Wave2 AttackHasPiercing:  if (W112AttackPiercing(attacker)) return true;
    ///     Wave2 AttackHasRanged:    if (W112AttackRanged(attacker)) return true;
    ///     VillainPhase EnemyAttackHasOverkill: if (W112AttackOverkill(enemy)) return true;
    ///     Game.cs 확고 판정:      || W112IsStalwart(target)   // 고집 센 머리(60090)
    ///     Game.cs AddStatus 말미(W92AfterStatusAdded 옆): W112AfterStatusAdded(target, st);
    ///     // 취약(60101~60104) 기절·혼란이면 버림
    ///     Game.cs HasTrait 부여 특성: if (W112GrantedTrait(c, key)) return true;
    ///     // 암시의 힘(60108) 각 하수인 [[조종]]
    ///     TraitNameKo 추가: Hand→핸드, Maggia→마지아, Influenced→조종, Ninja→닌자
    ///     (Underling→부하는 구간 C 목록과 공통)
    ///  8. Encounter.cs ResolveObligation(W102 옆):
    ///        if (W112ResolveObligation(c)) { Ui.Refresh(); return; }
    ///     // "싸워라/보호하라/섬겨라"(60105~60107) 플레이 영역에 남음(강제 행동 클릭)
    ///     VillainPhase 준비 처리(Play 카드 준비 루프 조건):
    ///        &amp;&amp; W112UpgradeReadyAllowed(c)
    ///     // 전력 고갈(60080) 업그레이드 준비 강제 난입(준비 단계 기준 근사)
    ///     PlayerActions StrikeAndRetaliate 피해 직전(W92BeforePlayerAttack 옆):
    ///        W112WhenAttacked(attacker, target);
    ///     // 위플래시(60081) 공격받을 때 충전 카운터 제거→공격자 피해
    ///  9. Game.cs DefeatMinion(격파 카드 버린 뒤, AsMinion 조기 반환 앞,
    ///     SmAfterMinionDefeat 옆):                  W112AfterMinionDefeated(minion);
    ///     // 권력 공고화(60094) 격파된 하수인을 빌런 뒷면 부스트로
    ///     Game.cs DiscardFromPlay 장착물 이탈 시 동료 복귀 목록(27171·47027)에
    ///     "60100" 추가. // 조종이 떠나면 동료로 복귀
    ///     Encounter.cs DiscardTreacheryAfterResolve: 빌런 FacedownBoosts에 있으면
    ///     버리지 않음 조건 추가. // 빗나가지 않는 욕망(60075) 뒷면 부스트 선택
    /// 10. 해금 사슬은 구간 C 조각이 이미 선형으로 넣어 뒀다
    ///     (protection_racket → raft_breakout → art_museum_heist → the_getaway →
    ///      stop_the_presses → kingpin). 원작 캠페인은 5개 시나리오 순서 자유라
    ///     선형 해금은 근사이며, 첫 시나리오 unlockAfter 연결은 중앙 병합 몫이다.
    /// </summary>
    public sealed partial class Game
    {
        // ────────────────────────────────────────── 식별

        public bool W112Expert => Setup != null && Setup.Difficulty == Difficulty.Expert;

        public static bool W112Code(Card c, string code) =>
            c != null && c.Def != null && c.Def.Code == code;

        public static bool W112IsBullseye(Card c) =>
            c != null && c.Def != null &&
            (c.Def.Code == "60065" || c.Def.Code == "60066" || c.Def.Code == "60067");

        public static bool W112IsElectro(Card c) =>
            c != null && c.Def != null &&
            (c.Def.Code == "60076" || c.Def.Code == "60077" || c.Def.Code == "60078");

        public static bool W112IsHammerhead(Card c) =>
            c != null && c.Def != null &&
            (c.Def.Code == "60086" || c.Def.Code == "60087" || c.Def.Code == "60088");

        public static bool W112IsPurpleMan(Card c) =>
            c != null && c.Def != null &&
            (c.Def.Code == "60097" || c.Def.Code == "60098" || c.Def.Code == "60099");

        public static bool W112IsTyphoidSide(Card c) =>
            c != null && c.Def != null &&
            (c.Def.Code == "60110a" || c.Def.Code == "60111a");

        public static bool W112IsBloodySide(Card c) =>
            c != null && c.Def != null &&
            (c.Def.Code == "60110b" || c.Def.Code == "60111b");

        public static bool W112IsMaryVillain(Card c) =>
            W112IsTyphoidSide(c) || W112IsBloodySide(c);

        /// <summary>구간 B [[부하]] 빌런인가(셋업 대상 판정).</summary>
        public static bool W112IsUnderlingVillain(Card c) =>
            W112IsBullseye(c) || W112IsElectro(c) || W112IsHammerhead(c) ||
            W112IsPurpleMan(c) || W112IsMaryVillain(c);

        /// <summary>불스아이 단계 번호(60065=1, 60066=2, 60067=3).</summary>
        public int W112BullseyeStage =>
            Villain == null || Villain.Def == null ? 0 :
            Villain.Def.Code == "60065" ? 1 :
            Villain.Def.Code == "60066" ? 2 :
            Villain.Def.Code == "60067" ? 3 : 0;

        // ────────────────────────────────────────── 상태

        /// <summary>셋업을 이미 실행한 빌런 Uid(중복 실행 방지).</summary>
        public string W112SetupVillainUid = "";

        /// <summary>판돈 올리기(60069) — 이번 공격 해결 뒤 정리할 장착물.</summary>
        public Card W112RaiseStakesCard;

        /// <summary>판돈 올리기 공격 개시 시점의 아군 캐릭터(격파 판정용).</summary>
        public readonly List<Card> W112RaiseSnapshot = new List<Card>();

        /// <summary>전기 충전(60079)으로 이번 공격이 압살을 얻었는가.</summary>
        public bool W112ElectricOverkill;

        /// <summary>"머리부터!"(60096) 등 이번 빌런 공격 한정 압살.</summary>
        public bool W112ForceOverkillNextAttack;

        /// <summary>끈질긴 추격(60071)으로 이번 공격 대상이 된 동료.</summary>
        public Card W112PursuitAlly;

        /// <summary>불안정한 정신(60112) 피해 토큰 수(캠페인 기록용).</summary>
        public int W112PsycheDamageTokens;

        /// <summary>불안정한 정신(60112) 위협 토큰 수(캠페인 기록용).</summary>
        public int W112PsycheThreatTokens;

        /// <summary>메리 워커 뒤집기 재진입 방지.</summary>
        public bool W112MaryFlipInProgress;

        /// <summary>직전 빌런 공격에서 공격받은 캐릭터(에너지 개틀링건 판정용).</summary>
        public Card W112LastAttackedCharacter;

        /// <summary>에너지 개틀링건 재공격 재진입 방지.</summary>
        public bool W112GatlingInProgress;

        // ────────────────────────────────────────── 공용 헬퍼

        /// <summary>빌런에 장착된 구간 B 장착물(본문 무효면 null).</summary>
        public Card W112VillainAttachment(string code)
        {
            if (Villain == null) return null;
            Card a = Villain.Attachments.FirstOrDefault(x => W112Code(x, code));
            return a != null && !IsTextBlanked(a) ? a : null;
        }

        /// <summary>플레이 영역의 구간 B 부가 음모(본문 무효면 null).</summary>
        public Card W112SideSchemeInPlay(string code)
        {
            Card s = SideSchemes.FirstOrDefault(x => W112Code(x, code));
            return s != null && !IsTextBlanked(s) ? s : null;
        }

        /// <summary>불안정한 정신(60112) 환경 카드.</summary>
        public Card W112Psyche()
        {
            foreach (PlayerState p in Players)
            {
                Card c = p.Play.FirstOrDefault(x => W112Code(x, "60112"));
                if (c != null) return c;
            }
            return null;
        }

        /// <summary>조우 덱·버린 더미에서 카드를 찾아 꺼낸다(찾아내기).</summary>
        public Card W112FindEncounter(string code)
        {
            Card c = EncounterDeck.FirstOrDefault(x => W112Code(x, code));
            if (c != null) { EncounterDeck.Remove(c); Shuffle(EncounterDeck); return c; }
            c = EncounterDiscard.FirstOrDefault(x => W112Code(x, code));
            if (c != null) { EncounterDiscard.Remove(c); return c; }
            return null;
        }

        /// <summary>찾은 조우 카드를 Active 플레이어에게 공개한다.</summary>
        public void W112RevealFound(Card c, string source)
        {
            if (c == null) return;
            Say($"{source}: {Josa.QEul(c.Name)} 찾아 공개합니다.");
            c.FaceDown = false;
            RevealDealtEncounterCard(c, source, Active);
        }

        /// <summary>카드를 게임에서 제거한다(어느 더미에도 남기지 않는다).</summary>
        public void W112RemoveFromGame(Card c, string source)
        {
            if (c == null) return;
            // 대기 3번 — 플레이 중인 동료의 게임 제거도 이탈이라 초인 유괴가 먼저 끼워 넣는다.
            if (AllPlay.Contains(c) && AllyLeavesPlay(c, "게임에서 제거")) return;
            if (Minions.Contains(c) && W65PsionicShieldSave(c)) return;   // 항목10 — 제거 대신 치료
            EncounterDeck.Remove(c);
            EncounterDiscard.Remove(c);
            SetAside.Remove(c);
            Minions.Remove(c);
            SideSchemes.Remove(c);
            if (c.Host != null) { c.Host.Attachments.Remove(c); c.Host = null; }
            foreach (PlayerState p in Players)
            {
                p.Play.Remove(c);
                p.Hand.Remove(c);
                p.Deck.Remove(c);
                p.Discard.Remove(c);
                p.FacedownEncounters.Remove(c);
                if (p.Identity != null) p.Identity.Attachments.Remove(c);
            }
            if (Villain != null)
            {
                Villain.Attachments.Remove(c);
                Villain.FacedownBoosts.Remove(c);
            }
            ResetCard(c);
            c.Zone = Zone.Removed;
            Say($"{source}: {Josa.QEul(c.Name)} 게임에서 제거합니다.");
            Ui.Refresh();
        }

        /// <summary>장착물을 버린다(호스트에서 떼어 조우 버린 더미로).</summary>
        public void W112DiscardAttachment(Card a, string source)
        {
            if (a == null) return;
            if (a.Host != null) { a.Host.Attachments.Remove(a); a.Host = null; }
            Say($"{source}: {Josa.QEul(a.Name)} 버립니다.");
            ToEncounterDiscard(a);
            Ui.Refresh();
        }

        /// <summary>빌런에게 뒷면 부스트 카드로 준다.</summary>
        public void W112GiveFacedownBoostToVillain(Card c, string source)
        {
            if (c == null || Villain == null) return;
            // Wave 11 중앙 검수 — 대중의 지지(60163b) 대체 시 그 카드는 주어지지 않고 버려진다.
            if (W113TryPublicSupportReplace(Villain))
            {
                EncounterDeck.Remove(c);
                EncounterDiscard.Remove(c);
                SetAside.Remove(c);
                if (c.Host != null) { c.Host.Attachments.Remove(c); c.Host = null; }
                ResetCard(c);
                ToEncounterDiscard(c);
                Ui.Refresh();
                return;
            }
            EncounterDeck.Remove(c);
            EncounterDiscard.Remove(c);
            SetAside.Remove(c);
            if (c.Host != null) { c.Host.Attachments.Remove(c); c.Host = null; }
            ResetCard(c);
            c.Zone = Zone.SetAside;
            c.FaceDown = true;
            if (!Villain.FacedownBoosts.Contains(c)) Villain.FacedownBoosts.Add(c);
            Say($"{source}: {Josa.QEul(c.Name)} {Villain.Name}에게 뒷면 부스트 카드로 줍니다.");
            Ui.Refresh();
        }

        /// <summary>에너지 1개 또는 종류 무관 2개 소비 선택(전기 충전·전력 고갈 공용).</summary>
        public bool W112SpendEnergyOrTwo(string title, string previewCode)
        {
            if (GameEnded) return false;
            var p = new ChoicePrompt
            {
                Title = title,
                Message = "[energy] 자원 1개 또는 종류 무관 자원 2개를 소비합니다.",
                PreviewCode = previewCode,
                Mode = ChoiceMode.Interrupt,
                CancelLabel = "소비하지 않는다",
                PlayerIndex = ActiveIndex,
            };
            p.Add("[energy] 자원 1개를 소비한다");
            p.Add("종류 무관 자원 2개를 소비한다");
            int pick = Choose(p);
            if (pick == 0) return W93SpendMix("e", title, previewCode);
            if (pick == 1) return W93SpendMix("aa", title, previewCode);
            return false;
        }

        // ────────────────────────────────────────── 셋업

        /// <summary>
        /// 구간 B 셋업 — 구간 C가 [[부하]] 빌런을 교체한 뒤 부른다.
        /// 불스아이/일렉트로는 시작 단계의 "공개될 때"를, 타이포이드 메리는
        /// 불안정한 정신·신뢰 구축 배치와 무작위 면 공개를 처리한다.
        /// </summary>
        public void RunW112ScenarioSetup()
        {
            if (GameEnded || Villain == null || !W112IsUnderlingVillain(Villain)) return;
            if (W112SetupVillainUid == Villain.Uid) return;
            W112SetupVillainUid = Villain.Uid;
            W112RaiseStakesCard = null;
            W112RaiseSnapshot.Clear();
            W112ElectricOverkill = false;
            W112ForceOverkillNextAttack = false;
            W112PursuitAlly = null;
            W112PsycheDamageTokens = 0;
            W112PsycheThreatTokens = 0;
            W112MaryFlipInProgress = false;

            if (W112IsMaryVillain(Villain)) W112TyphoidSetup();
            else W112VillainRevealed(Villain);
            Ui.Refresh();
        }

        /// <summary>타이포이드 메리 셋업 — 환경·부가 음모 배치, 무작위 면 공개.</summary>
        public void W112TyphoidSetup()
        {
            // 불안정한 정신(60112) — 다른 환경을 밀어내지 않게 직접 놓는다.
            if (W112Psyche() == null && CardDatabase.All.ContainsKey("60112"))
            {
                Card psyche = NewCard("60112");
                psyche.Zone = Zone.Play;
                psyche.Counters = 0;
                Play.Add(psyche);
                Say("셋업: 불안정한 정신을 플레이 영역에 놓습니다.");
            }
            // 신뢰 구축(60113a) — 영속 부가 음모로 공개 배치(시작 위협 8, 전문가 방해).
            if (W112SideSchemeInPlay("60113a") == null &&
                Villain.Attachments.All(a => !W112Code(a, "60113b")) &&
                CardDatabase.All.ContainsKey("60113a"))
            {
                Card trust = NewCard("60113a");
                PutSideScheme(trust, "셋업");
            }
            // 빌런을 무작위 면으로 공개한다. 전문가 B면 블러디 메리면
            // "공개될 때"와 강인함(타이포이드 B면)도 함께 해결한다.
            bool bloody = Rng.Next(2) == 0;
            string want = W112Expert
                ? (bloody ? "60111b" : "60111a")
                : (bloody ? "60110b" : "60110a");
            if (!W112Code(Villain, want) && CardDatabase.All.ContainsKey(want))
                Villain.Def = CardDatabase.Get(want);
            Villain.MaxHp = Villain.Def.Hp * PlayerCount;
            Villain.Damage = 0;
            if (W112Code(Villain, "60111a")) AddStatus(Villain, Status.Tough, "강인함");
            // 구간62 E18 — 전문가 시작 면이 블러디 메리(60111b)면, 단계 카드
            // 60111a로 만들 때 붙은 강인함이 남지 않게 지운다(60111b엔 강인함이 없다).
            else Villain.Status &= ~Status.Tough;
            Say($"셋업: {Villain.Name} 면으로 공개됩니다. (HP {Villain.MaxHp})");
            if (W112Code(Villain, "60111b") && !IsTextBlanked(Villain))
            {
                Say("블러디 메리(B) 공개: 각 아이덴티티에게 피해 1점.");
                foreach (PlayerState p in LivingPlayersFromFirst())
                {
                    if (GameEnded) break;
                    if (p.Identity != null) DealDamage(p.Identity, 1, false, "블러디 메리 (B)");
                }
            }
            Ui.Refresh();
        }

        // ────────────────────────────────────────── 활성화·부스트 훅

        /// <summary>메리 워커(60113b) 장착 빌런은 활성화할 수 없다.</summary>
        public bool W112VillainCannotActivate()
        {
            if (Villain == null || W112VillainAttachment("60113b") == null) return false;
            Say($"메리 워커: {Josa.Eun(Villain.Name)} 활성화할 수 없습니다.");
            Ui.Refresh();
            return true;
        }

        /// <summary>
        /// 빌런 공격 시 추가 부스트 장수 — 판돈 올리기(60069)·전기 충전(60079).
        /// 전기 충전은 충전 카운터가 있을 때 강제 난입으로 1개를 제거한다.
        /// (공격이 뒤늦게 취소돼도 카운터는 이미 제거된 근사다.)
        /// </summary>
        public int W112VillainAttackExtraBoost()
        {
            int extra = 0;
            W112ElectricOverkill = false;
            if (Villain == null || GameEnded) return 0;

            Card raise = W112VillainAttachment("60069");
            if (raise != null)
            {
                extra += 1;
                W112RaiseStakesCard = raise;
                W112RaiseSnapshot.Clear();
                foreach (PlayerState p in PlayersInPlayerOrder())
                {
                    if (p == null || p.Defeated) continue;
                    if (p.Identity != null) W112RaiseSnapshot.Add(p.Identity);
                    W112RaiseSnapshot.AddRange(p.Play.Where(c =>
                        c != null && c.Def != null && c.Def.Kind == CardType.Ally && !c.AsMinion));
                }
                Say("판돈 올리기: 불스아이에게 부스트 카드 1장을 추가로 줍니다.");
            }

            Card charge = W112VillainAttachment("60079");
            if (charge != null && charge.Counters > 0)
            {
                charge.Counters--;
                extra += 1;
                W112ElectricOverkill = true;
                Say($"전기 충전: 충전 카운터 1개 제거(남은 {charge.Counters}) — 부스트 카드 1장 추가, 이 공격은 압살을 얻습니다.");
            }
            return extra;
        }

        /// <summary>불스아이 활성화 시 부스트 카드마다 아이콘 +1.</summary>
        public int W112BoostIconBonus(Card activatingEnemy)
        {
            Card enemy = activatingEnemy ?? Villain;
            if (!W112IsBullseye(enemy) || IsTextBlanked(enemy)) return 0;
            if (BoostCards.Count == 0) return 0;
            Say($"불스아이: 부스트 카드 {BoostCards.Count}장마다 아이콘 +1 (총 +{BoostCards.Count})");
            return BoostCards.Count;
        }

        /// <summary>★부스트 추가 부스트 장수(60074·60120).</summary>
        public int W112ExtraBoostCount(Card boost)
        {
            if (boost == null || boost.Def == null) return 0;
            if (W112Code(boost, "60120")) return 1;
            if (W112Code(boost, "60074"))
                return LastBoostKind == BoostKind.Attack && W112IsBullseye(Villain) ? 1 : 0;
            return 0;
        }

        /// <summary>마지아 부두목(60093) — 당신이 기절이면 부스트 +1장.</summary>
        public int W112MinionExtraBoost(Card minion)
        {
            if (!W112Code(minion, "60093") || IsTextBlanked(minion)) return 0;
            PlayerState engaged = minion.EngagedWith ?? Active;
            if (engaged == null || engaged.Identity == null || !engaged.Identity.Stunned) return 0;
            Say("마지아 부두목: 당신이 기절 상태라 부스트 카드 1장을 추가로 받습니다.");
            return 1;
        }

        // ────────────────────────────────────────── 공격 대상·키워드 훅

        /// <summary>끈질긴 추격(60071) — 빌런이 당신을 공격하려 하면 장착 동료를 공격한다.</summary>
        public Card W112RedirectVillainAttack(Card attacker, Card targetedAlly)
        {
            if (attacker == null || attacker != Villain || targetedAlly != null) return targetedAlly;
            Card ally = Play.FirstOrDefault(c =>
                c != null && c.Def != null && c.Def.Kind == CardType.Ally && !c.AsMinion &&
                c.Attachments.Any(a => W112Code(a, "60071") && !IsTextBlanked(a)));
            if (ally == null) return targetedAlly;
            W112PursuitAlly = ally;
            Say($"끈질긴 추격: 빌런이 당신 대신 {Josa.Eul(ally.Name)} 공격합니다. 이 공격은 압살을 얻습니다.");
            return ally;
        }

        /// <summary>끈질긴 추격으로 돌려진 공격은 압살을 얻는다.</summary>
        public bool W112PursuitOverkill(Card attacker, Card targetedAlly)
        {
            return attacker != null && attacker == Villain &&
                   targetedAlly != null && targetedAlly == W112PursuitAlly;
        }

        /// <summary>관통 — 치명적인 사이·소방관·모든 것이 무기다 ★부스트.</summary>
        public bool W112AttackPiercing(Card attacker)
        {
            if (attacker == null || attacker.Def == null) return false;
            if (W112Code(attacker, "60101") && !IsTextBlanked(attacker)) return true;
            if (attacker == Villain && W112VillainAttachment("60070") != null) return true;
            if (attacker == Villain && W112IsBullseye(Villain) &&
                LastBoostKind == BoostKind.Attack &&
                BoostCards.Any(b => W112Code(b, "60074"))) return true;
            return false;
        }

        /// <summary>원거리 — 불스아이 공격(치명적인 사이 장착 시 상실).</summary>
        public bool W112AttackRanged(Card attacker)
        {
            if (attacker == null || attacker != Villain) return false;
            if (!W112IsBullseye(Villain) || IsTextBlanked(Villain)) return false;
            return W112VillainAttachment("60070") == null;
        }

        /// <summary>압살 — 전기 충전·"머리부터!"·빗나가지 않는 욕망 ★부스트.</summary>
        public bool W112AttackOverkill(Card enemy)
        {
            if (enemy == null) return false;
            // 전기 충전·"머리부터!"는 빌런(일렉트로·해머헤드) 공격 전용이다.
            if (enemy == Villain && (W112ElectricOverkill || W112ForceOverkillNextAttack)) return true;
            // 구간62 E17 — 빗나가지 않는 욕망(60075) ★부스트는 "이 활성화가
            // 공격이면"이라 악당 하수인의 공격에도 압살을 준다.
            if (LastBoostKind == BoostKind.Attack &&
                BoostCards.Any(b => W112Code(b, "60075"))) return true;
            return false;
        }

        /// <summary>확고 — 고집 센 머리(60090) 장착 해머헤드.</summary>
        public bool W112IsStalwart(Card c)
        {
            return c != null && c == Villain && W112IsHammerhead(Villain) &&
                   W112VillainAttachment("60090") != null;
        }

        /// <summary>경호 부여 — 퍼플맨 아래 [[조종]] 하수인.</summary>
        public bool W112HasGuard(Card minion)
        {
            return W112IsInfluencedMinion(minion) && W112IsPurpleMan(Villain) &&
                   !IsTextBlanked(Villain);
        }

        /// <summary>순찰 부여 — 퍼플맨 III 아래 [[조종]] 하수인.</summary>
        public bool W112HasPatrol(Card minion)
        {
            return W112IsInfluencedMinion(minion) && W112Code(Villain, "60099") &&
                   !IsTextBlanked(Villain);
        }

        /// <summary>악당 부여 — 퍼플맨 II/III 아래 [[조종]] 하수인.</summary>
        public bool W112GrantVillainous(Card minion)
        {
            return W112IsInfluencedMinion(minion) && Villain != null &&
                   (W112Code(Villain, "60098") || W112Code(Villain, "60099")) &&
                   !IsTextBlanked(Villain);
        }

        /// <summary>[[조종]] 하수인인가(인쇄 특성·조종 장착·암시의 힘 포함).</summary>
        public bool W112IsInfluencedMinion(Card minion)
        {
            if (minion == null || minion.Def == null || !Minions.Contains(minion)) return false;
            return HasTrait(minion, "Influenced");
        }

        /// <summary>암시의 힘(60108) — 각 하수인은 [[조종]] 특성을 얻는다.</summary>
        public bool W112GrantedTrait(Card c, string key)
        {
            if (c == null || !string.Equals(key, "Influenced", StringComparison.OrdinalIgnoreCase))
                return false;
            return Minions.Contains(c) && W112SideSchemeInPlay("60108") != null;
        }

        /// <summary>하수인 암약 보정 — 카멜레온(60091)·마지아 행동대원(60092).</summary>
        public int W112MinionSchBonus(Card enemy)
        {
            if (enemy == null || enemy.Def == null || IsTextBlanked(enemy)) return 0;
            if (W112Code(enemy, "60091"))
            {
                // 구간62 P4 — "highest THW value among characters in play"는
                // 인쇄값이 아니라 보정이 반영된 현재 저지 수치다(61031과 같은 기준).
                // 일상 형태 아이덴티티는 저지 수치가 없어 세지 않는다.
                int best = 0;
                foreach (PlayerState p in PlayersInPlayerOrder())
                {
                    if (p == null || p.Defeated) continue;
                    if (p.Form == Form.Hero) best = Math.Max(best, p.HeroThw);
                    foreach (Card a in p.Play.Where(c => c != null && c.Def != null &&
                                 c.Def.Kind == CardType.Ally && !c.AsMinion))
                        best = Math.Max(best, AllyThw(a));
                }
                return best;
            }
            if (W112Code(enemy, "60092"))
            {
                int n = 0;
                if (Villain != null && HasTrait(Villain, "Maggia")) n++;
                n += Minions.Count(m => m != null && HasTrait(m, "Maggia"));
                // 인쇄 암약이 0이라 보정이 곧 암약 값이다.
                return n;
            }
            return 0;
        }

        /// <summary>취약 — 기절·혼란 상태가 되면 버린다(격파가 아니므로 "격파될 때" 효과는 발동하지 않는다).
        /// 웨이브11 검수 — DefeatMinion 경유로 격파 효과가 잘못 발동하던 것을 버림으로 고치고,
        /// 취약 카드 60182·60183·60202·60203도 대상에 넣었다.</summary>
        public void W112AfterStatusAdded(Card target, Status st)
        {
            if (target == null || target.Def == null || GameEnded) return;
            if (st != Status.Stunned && st != Status.Confused) return;
            string code = target.Def.Code;
            if (code != "60101" && code != "60102" && code != "60103" && code != "60104" &&
                code != "60182" && code != "60183" && code != "60202" && code != "60203") return;
            if (!Minions.Contains(target) || IsTextBlanked(target)) return;
            if (W65PsionicShieldSave(target)) return;   // 항목10 — 버림 대신 치료
            Say($"취약: {Josa.Iga(target.Name)} {(st == Status.Stunned ? "기절" : "혼란")} 상태가 되어 버려집니다.");
            Minions.Remove(target);
            foreach (Card a in target.Attachments.ToList()) DiscardFromPlay(a);
            target.Attachments.Clear();
            target.EngagedWith = null;
            ResetCard(target);
            ToEncounterDiscard(target);
            Ui.Refresh();
        }

        // ────────────────────────────────────────── 피해 훅

        /// <summary>
        /// 빌런 피해 조정 — 아다만티움 척추(60068a) 3점 상한+방지분 적립/뒤집기,
        /// 조립 갑옷(60117) 전부 대신 받기/파괴. 강인함이 먼저 막는 경로는 건드리지 않는다.
        /// </summary>
        public int W112AdjustVillainDamage(Card target, int amount, bool unpreventable = false)
        {
            // 구간62 P2 — 강인함이 먼저다(RRG 피해 순서: 2단계 강인함 →
            // 3단계 "피해를 받으려 할 때" 능력이라 플레이어 선택이 아니다).
            // 단, 방지 불가 피해는 강인함을 무시하므로 갑옷이 대신 받는다.
            if (target == null || target != Villain || amount <= 0) return amount;
            if (target.Tough && !unpreventable) return amount;

            Card armor = W112VillainAttachment("60117");
            if (armor != null)
            {
                armor.Counters += amount;
                int limit = W112Expert ? 8 : 5;
                Say($"조립 갑옷: 피해 {amount}점을 대신 받습니다. (갑옷 피해 {armor.Counters}/{limit})");
                Ui.Animate(AnimKind.Damage, Villain.Uid, amount.ToString());
                if (armor.Counters >= limit)
                    W112DiscardAttachment(armor, "조립 갑옷 파괴");
                return 0;
            }

            Card spine = W112VillainAttachment("60068a");
            // 척추는 피해 방지라 방지 불가 피해에는 적용되지 않는다.
            if (!unpreventable && spine != null && amount > 3)
            {
                int prevented = amount - 3;
                spine.Counters += prevented;
                Say($"아다만티움으로 보강된 척추: 피해 {prevented}점을 방지해 이곳에 놓습니다. (척추 피해 {spine.Counters}/6)");
                if (spine.Counters >= 6) W112FlipSpine(spine, "60068b");
                return 3;
            }
            return amount;
        }

        /// <summary>척추 뒤집기 — 적립된 피해는 그대로 유지한다.</summary>
        public void W112FlipSpine(Card spine, string toCode)
        {
            if (spine == null || !CardDatabase.All.ContainsKey(toCode)) return;
            spine.Def = CardDatabase.Get(toCode);
            Say($"척추가 뒤집힙니다: {spine.Name} (피해 {spine.Counters}점 유지)");
            Ui.Refresh();
        }

        /// <summary>메리 워커(60113b) 강제 반응 — 빌런이 피해를 받은 뒤.</summary>
        public void W112AfterDamageDealt(Card target, int real)
        {
            if (target == null || target != Villain || real <= 0 || GameEnded) return;
            if (W112VillainAttachment("60113b") == null) return;
            W112FlipMaryWalker("메리 워커");
        }

        /// <summary>
        /// 메리 워커 뒤집기 — 신뢰 구축으로 뒤집어 공개한다.
        /// 뒷면 조우 카드 지급은 메리 워커 강제 반응(피해/라운드 종료)일 때만이다.
        /// 사이오닉 베기·칼날 세례의 뒤집기는 지급 없이 뒤집기만 한다.
        /// </summary>
        public void W112FlipMaryWalker(string source, bool dealFacedown = true)
        {
            if (W112MaryFlipInProgress || Villain == null) return;
            Card mary = Villain.Attachments.FirstOrDefault(a => W112Code(a, "60113b"));
            if (mary == null) return;
            W112MaryFlipInProgress = true;
            try
            {
                Say(dealFacedown
                    ? $"{source}: 각 플레이어에게 뒷면 조우 카드 1장을 주고 신뢰 구축으로 뒤집습니다."
                    : $"{source}: 메리 워커를 뒤집어 신뢰 구축을 공개합니다.");
                if (dealFacedown)
                    foreach (PlayerState p in LivingPlayersFromFirst())
                    {
                        if (GameEnded) break;
                        W6DealFacedownEncounter(p, source);
                    }
                Villain.Attachments.Remove(mary);
                mary.Host = null;
                mary.Def = CardDatabase.Get("60113a");
                mary.Threat = 0;
                PutSideScheme(mary, source);
            }
            finally { W112MaryFlipInProgress = false; }
            Ui.Refresh();
        }

        /// <summary>
        /// 타이포이드/블러디 메리 격파 인터셉트 — 토큰 1개+체력 초기화, 토큰 3개면 승리.
        /// true면 격파 처리를 여기서 끝낸다.
        /// </summary>
        public bool W112VillainDefeatIntercept()
        {
            if (Villain == null || !W112IsMaryVillain(Villain) || IsTextBlanked(Villain))
                return false;
            // 불안정한 정신(60112) 본문이 무효면 토큰·승리 조건도 없다.
            Card psycheCard = W112Psyche();
            if (psycheCard != null && IsTextBlanked(psycheCard)) return false;
            W112PsycheDamageTokens++;
            if (psycheCard != null) psycheCard.Counters = W112PsycheDamageTokens + W112PsycheThreatTokens;
            int total = W112PsycheDamageTokens + W112PsycheThreatTokens;
            Villain.Damage = 0;
            Villain.MaxHp = Villain.Def.Hp * PlayerCount;
            Say($"{Josa.Iga(Villain.Name)} 격파되는 대신 불안정한 정신에 피해 토큰 1개를 놓고 체력을 {Villain.MaxHp}로 초기화합니다. (토큰 {total}/3)");
            Ui.Refresh();
            if (total >= 3) Win("불안정한 정신에 토큰이 3개 놓였습니다!");
            return true;
        }

        /// <summary>불안정한 정신 토큰 추가(신뢰 구축 위협 토큰 등)와 승리 판정.</summary>
        public void W112AddPsycheToken(bool threatToken, string source)
        {
            if (threatToken) W112PsycheThreatTokens++;
            else W112PsycheDamageTokens++;
            Card psyche = W112Psyche();
            int total = W112PsycheDamageTokens + W112PsycheThreatTokens;
            if (psyche != null) psyche.Counters = total;
            Say($"{source}: 불안정한 정신에 {(threatToken ? "위협" : "피해")} 토큰 1개. (토큰 {total}/3)");
            Ui.Refresh();
            if (total >= 3 && !GameEnded && psyche != null && !IsTextBlanked(psyche)) Win("불안정한 정신에 토큰이 3개 놓였습니다!");
        }

        // ────────────────────────────────────────── 단계 종료

        /// <summary>
        /// 빌런 단계 종료 — 메리 워커 라운드 종료 뒤집기, 불안정한 정신 빌런 뒤집기.
        /// 뒤집힌 면의 "공개될 때"/강인함도 해결한다(FAQ).
        /// </summary>
        public void W112EndOfVillainPhase()
        {
            if (GameEnded || Villain == null) return;
            if (W112VillainAttachment("60113b") != null)
                W112FlipMaryWalker("메리 워커 (라운드 종료)");
            Card psyche = W112Psyche();
            if (GameEnded || !W112IsMaryVillain(Villain) || psyche == null || IsTextBlanked(psyche)) return;
            string next = W112Code(Villain, "60110a") ? "60110b" :
                          W112Code(Villain, "60110b") ? "60110a" :
                          W112Code(Villain, "60111a") ? "60111b" : "60111a";
            if (!CardDatabase.All.ContainsKey(next)) return;
            Villain.Def = CardDatabase.Get(next);
            Say($"불안정한 정신: 빌런이 {Villain.Name} 면으로 뒤집힙니다.");
            if (W112Code(Villain, "60111a")) AddStatus(Villain, Status.Tough, "강인함");
            if (W112Code(Villain, "60111b") && !IsTextBlanked(Villain))
            {
                Say("블러디 메리(B) 공개: 각 아이덴티티에게 피해 1점.");
                foreach (PlayerState p in LivingPlayersFromFirst())
                {
                    if (GameEnded) break;
                    if (p.Identity != null) DealDamage(p.Identity, 1, false, "블러디 메리 (B)");
                }
            }
            Ui.Refresh();
        }

        /// <summary>단계 종료 정리 — 공격 한정 플래그 해제.</summary>
        public void W112EndOfPhase()
        {
            W112ElectricOverkill = false;
            W112ForceOverkillNextAttack = false;
            W112PursuitAlly = null;
        }
    }
}
