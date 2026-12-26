using System;
using System.Collections.Generic;
using System.Linq;

namespace MarvelChampionsPC.Engine
{
    /// <summary>
    /// Wave 10 구간 D — 신서조이드 스맥다운(코드 57, 88면).
    /// 쉬헐크·비전 리더 시나리오(협동 모드: 리더 = 빌런), 등록 찬성파/저항군 메인 음모,
    /// 모듈러 8종(S.H.I.E.L.D. 작전·썬더볼츠·태스크마스터·데들리 듀오·영 어벤져스·
    /// 스칼렛 쌍둥이·문 나이트·왕실 근위대), 표준 PVP 2벌, 리더 플레이어 카드 57032~57035·57074~57077.
    /// 카드별 효과는 Wave104Cards.cs, 등록은 Cards/Handlers/Wave104Handlers.cs.
    /// 데이터는 tools/wave10_57_fragment.json 조각으로 병합한다(cards.json 직접 편집 금지 구간).
    ///
    /// ── 공용 파일 훅 호출 지점(중앙 병합 담당) ──
    ///  1. Game.cs 셋업(RunW103ScenarioSetup 옆):            RunW104ScenarioSetup();
    ///  2. Encounter.cs SideSchemeBaseThreat 인당 표 추가:
    ///        57012 → 3, 57054 → 3, 57039a → 4, 57081a → 4
    ///     (실물 인쇄 3[per_hero]/4[per_hero] 이미지 확인. 나머지 부가 음모는
    ///      고정 3 + 방해 1[per_hero] — MarvelCDB base_threat_fixed=true.)
    ///  3. Game.cs DealDamage 피해 확정 전(W103DamageImmune 옆):
    ///        if (W104DamageImmune(target)) { Say(...); return 0; }
    ///        amount = W104CapAttackDamage(target, amount, isAttack); // 편 가르기 상한 2
    ///        amount = W104ReduceDamage(target, amount); // 태스크마스터의 방패·비실체 -1
    ///     (isAttack 판정이 없는 지점에서는 공격 피해 경로에서만 true로 넘긴다.
    ///      질량 증가(57049) 방지·기절은 W104TryMassIncrease(attacker, target, amount)
    ///      를 공격 피해 확정 직전에 불러 true면 그 공격 피해를 0으로 한다.)
    ///  4. 확고 판정(W103IsStalwart 옆):                    W104IsStalwart(target)
    ///     침착 판정(W103IsSteady 옆):                       W104IsSteady(target)
    ///     보복 계산: retaliate += W104RetaliateBonus(target); // 비전의 망토
    ///     특성 부여(HasTrait):                              W104GrantedTrait(c, trait) // [[추적당함]]
    ///  5. 형태 전환 뒤(일상→히어로):                        W104AfterFormChange(player, toHero);
    ///     (쉬헐크 강제 반응 피해 1 · 법률 실무 일상 반응 제안)
    ///  6. VillainPhase.cs 빌런 단계 1단계(위협 배치) 해결 뒤:
    ///                                                        W104AfterVillainPhaseStep1();
    ///     (비전 질량 형태 뒤집기 · 비밀 신원 보호 덱 버리기)
    ///     단계 종료(플레이어/빌런):                        W104EndOfPhase();
    ///  7. VillainPhase.cs 적 공격력 계산:
    ///        atk += W104LeaderAttackBonus(attacker, undefended); // 마이티 어벤져스
    ///     압살/관통/원거리 판정: W104AttackOverkill(attacker) · W104AttackPiercing(attacker)
    ///        · W104AttackRanged(attacker)
    ///     적 공격 종료 뒤(W103AfterEnemyAttack 옆):         W104AfterEnemyAttack(attacker);
    ///     적 암약 종료 뒤(W103AfterLeaderSchemes 옆):       W104AfterLeaderSchemes();
    ///     비전 활성화 개시 전(밀도 제어):                   W104BeforeVisionActivation(isAttack);
    ///  8. PlayerActions.cs 히어로/동료 기본 공격 피해 확정 뒤:
    ///                                                        W104AfterBasicAttack(attacker, target, dealt);
    ///     (태양 보석·비전의 망토 히어로 반응 · 날 화나게 해 봐 강제 반응)
    ///     위협 제거 차단(RemoveThreat 진입):               W104ThreatRemovalBlocked(scheme, via)
    ///     동료 등장 뒤(OnAllyEnter):                        W104OnAllyEntered(ally); // 월권 폭로
    ///     카드 플레이 개시 전(주문 시전):                   if (W104TrySpellcasting(card)) { 취소·버리기; return; }
    ///  9. Encounter.cs 하수인 공개 뒤:                      W104OnMinionRevealed(minion);
    ///     (국토 안보·영 어벤져스 — 매 라운드 처음 공개되는 하수인 쇄도)
    ///     ResolveObligation(W103 옆):                      if (W104ResolveObligation(c)) { Ui.Refresh(); return; }
    /// 10. PlayerActions.cs ActivateCardCore(W103CardAction 옆):
    ///        if (W104CardAction(c)) { Ui.Refresh(); return; }
    ///     발동 가능 판정(W103IsActivatable 옆):             W104IsActivatable(c)
    ///     플레이 차단(PlayBlockReason):                     W104PlayBlock(card)
    ///     카드 플레이 뒤(W103PlayerEvent 연결 지점 옆):     W104PlayerEvent(card, pay);
    ///                                                        W104UpgradePlayed(card);
    ///     ApplyPayment 자원 사용 뒤:                        W104ResourceUsed(o.Card);
    ///     메인 음모 위협 배치 전(PlaceThreat):              amount -= W104OfferThreatPrevention(scheme, amount);
    /// 11. Core.cs PackOwner "57"→"synthezoid" · Ui/Menu.cs PackNameKo "synthezoid"
    ///     Progress.cs 해금 사슬(쉬헐크/비전 시나리오 unlockAfter는 웨이브10 전체와
    ///     합칠 때 확정 — 조각에는 비워 둠)
    /// 12. 재판 별칭: 없음. 57007~57012·57046a/b~57054는 플레이어 카드 재판이 아니라
    ///     조우 카드로 재설계된 카드라 원본 핸들러를 공유하지 않는다. 정당한 대의 등
    ///     표준 PVP(57036~57039b·57078~57081b)도 시빌 워 카드와 이름만 같고 코드가
    ///     달라 이 구간 핸들러가 따로 맡는다.
    /// </summary>
    public sealed partial class Game
    {
        // ────────────────────────────────────────── 식별

        public bool IsW104SheHulkScenario =>
            Scenario != null && Scenario.Key == "she_hulk_leader";

        public bool IsW104VisionScenario =>
            Scenario != null && Scenario.Key == "vision_leader";

        public bool IsW104SynthezoidScenario => IsW104SheHulkScenario || IsW104VisionScenario;

        public bool W104Expert => Setup != null && Setup.Difficulty == Difficulty.Expert;

        public static bool W104Code(Card c, string code) =>
            c != null && c.Def != null && c.Def.Code == code;

        public static bool W104IsSheHulkLeader(Card c) =>
            c != null && c.Def != null &&
            (c.Def.Code == "57001" || c.Def.Code == "57002" ||
             c.Def.Code == "57003" || c.Def.Code == "57004");

        public static bool W104IsVisionLeader(Card c) =>
            c != null && c.Def != null &&
            (c.Def.Code == "57040" || c.Def.Code == "57041" ||
             c.Def.Code == "57042" || c.Def.Code == "57043");

        public static bool W104IsLeader(Card c) => W104IsSheHulkLeader(c) || W104IsVisionLeader(c);

        /// <summary>적 리더 = 빌런 자리. 모듈러만 다른 시나리오에 넣어도 리더 판정은 빌런 기준이다.</summary>
        public Card W104EnemyLeader => Villain;

        // ────────────────────────────────────────── 상태

        /// <summary>
        /// 아군(당신의) 리더 — 대전(PvP) 모드 전용 자리. 협동 모드에서는 null이며,
        /// "당신의 리더"를 지칭하는 효과는 카드 문구대로 리더가 없는 경우로 해결한다.
        /// </summary>
        public Card W104OwnLeader;

        /// <summary>아군 리더의 메인 음모 위협(PvP 추상 추적 — 협동 모드에서는 쓰지 않는다).</summary>
        public int W104OwnMainThreat;

        /// <summary>따로 빼 둔 리더 플레이어 카드(쉬헐크 57032~57035 / 비전 57074~57077).</summary>
        public readonly List<Card> W104SetAsidePlayerCards = new List<Card>();

        /// <summary>리더 II/IV 공개될 때 — 이번 단계 동안 리더는 피해를 받지 않는다.</summary>
        public bool W104LeaderDamageImmuneThisPhase;

        /// <summary>면역이 걸린 단계 스탬프(Round/Phase) — 단계가 바뀌면 자동으로 풀린다.</summary>
        public int W104LeaderDamageImmuneStamp = -1;

        /// <summary>국토 안보/영 어벤져스 — 쇄도를 준 라운드(매 라운드 처음 공개되는 하수인).</summary>
        public int W104FirstMinionSurgeRound = -1;

        /// <summary>날 화나게 해 봐(57034) 강제 반응 재귀 방지.</summary>
        public bool W104MakeMeAngryResolving;

        // ────────────────────────────────────────── 공용 헬퍼

        public bool W104Ask(string title, string message, string previewCode, string yesLabel)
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
        public Card W104FindEncounter(Func<Card, bool> pred)
        {
            Card c = EncounterDeck.FirstOrDefault(x => x != null && x.Def != null && pred(x));
            if (c != null) { EncounterDeck.Remove(c); return c; }
            c = EncounterDiscard.FirstOrDefault(x => x != null && x.Def != null && pred(x));
            if (c != null) { EncounterDiscard.Remove(c); return c; }
            return null;
        }

        /// <summary>찾은 조우 카드를 Active 플레이어에게 공개한다.</summary>
        public void W104RevealFound(Card c, string source)
        {
            if (c == null) return;
            Say($"{source}: {Josa.QEul(c.Name)} 찾아 공개합니다.");
            c.Zone = Zone.EncounterDeck;
            EncounterDeck.Insert(0, c);
            RevealEncounterCard(source, Active);
        }

        /// <summary>뒷면 조우 카드로 나눠준다.</summary>
        public void W104GiveFacedown(Card c, PlayerState p, string source)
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
        public void W104GiveLeaderFacedownBoost(string source)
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

        /// <summary>조우 덱 맨 위 카드를 뒷면 조우 카드로 나눠준다.
        /// 묶음3 B10 결정(2026-12-25) — 적 팀 탐색은 맨 위부터 한 장씩(선택·섞기 없음).
        /// playerChooses는 플레이어 본인이 찾는 카드(계산된 위험 57074)만 true로,
        /// 그쪽은 원문대로 맨 위 N장에서 골라 나머지를 섞는다.</summary>
        public void W104SearchTopDealFacedown(int n, PlayerState target, string source,
            bool playerChooses = false)
        {
            if (!playerChooses)
            {
                Card topCard = TopEncounter();
                if (topCard == null)
                {
                    Say($"{source}: 조우 덱에 카드가 없습니다.");
                    return;
                }
                EncounterDeck.Remove(topCard);
                W104GiveFacedown(topCard, target, source);
                return;
            }
            var top = EncounterDeck.Take(Math.Min(n, EncounterDeck.Count)).ToList();
            if (top.Count == 0)
            {
                Say($"{source}: 조우 덱에 카드가 없습니다.");
                return;
            }
            Card pick = top.Count == 1 ? top[0]
                : PickCharacter(source + $" — 맨 위 {top.Count}장에서 나눠줄 카드", top, true) ?? top[0];
            EncounterDeck.Remove(pick);
            Shuffle(EncounterDeck);
            W104GiveFacedown(pick, target, source);
        }

        /// <summary>지정 자원 소비(장착 히어로 행동 등).</summary>
        public bool W104SpendMix(string mix, string title, string previewCode, Card exclude = null)
        {
            return W93SpendMix(mix, title, previewCode, false, exclude);
        }

        /// <summary>장착물 버리기 공통 — 호스트에서 떼고 조우 버린 더미로.</summary>
        public void W104DiscardAttachment(Card c, string source)
        {
            if (c == null) return;
            if (c.Host != null) c.Host.Attachments.Remove(c);
            c.Host = null;
            ResetCard(c);
            ToEncounterDiscard(c);
            Say($"{source}: {Josa.QEul(c.Name)} 버립니다.");
            Ui.Refresh();
        }

        /// <summary>비전의 질량 형태 장착물(밀집 57046a/비실체 57046b).</summary>
        public Card W104MassForm =>
            Villain == null ? null
                : Villain.Attachments.FirstOrDefault(a => W104Code(a, "57046a") || W104Code(a, "57046b"));

        public bool W104IsDense => W104Code(W104MassForm, "57046a");
        public bool W104IsIntangible => W104Code(W104MassForm, "57046b");

        /// <summary>질량 형태를 뒤집는다. 뒤집혔으면 true.</summary>
        public bool W104FlipMassForm(string source)
        {
            Card mass = W104MassForm;
            if (mass == null)
            {
                Say($"{source}: 비전의 질량 형태 장착물이 플레이에 없습니다.");
                return false;
            }
            string next = W104Code(mass, "57046a") ? "57046b" : "57046a";
            mass.Def = CardDatabase.Get(next);
            Say($"{source}: 비전의 질량 형태가 {Josa.QEuro(mass.Name)} 뒤집힙니다.");
            Ui.Refresh();
            return true;
        }

        /// <summary>질량 형태를 지정 면으로 뒤집는다(이미 그 면이면 그대로). 뒤집혔으면 true.</summary>
        public bool W104FlipMassFormTo(string code, string source)
        {
            Card mass = W104MassForm;
            if (mass == null || W104Code(mass, code)) return false;
            return W104FlipMassForm(source);
        }

        // ────────────────────────────────────────── 셋업

        public void RunW104ScenarioSetup()
        {
            if (Scenario == null || GameEnded) return;
            if (!IsW104SynthezoidScenario) return;
            W104OwnLeader = null;
            W104OwnMainThreat = 0;
            W104LeaderDamageImmuneThisPhase = false;
            W104LeaderDamageImmuneStamp = -1;
            W104FirstMinionSurgeRound = -1;
            W104MakeMeAngryResolving = false;
            W104SetAsidePlayerCards.Clear();

            // 리더 플레이어 카드를 따로 빼 둔다(이젠 사적인 일이야로 손에 더한다).
            string[] playerCards = IsW104SheHulkScenario
                ? new[] { "57032", "57033", "57034", "57035" }
                : new[] { "57074", "57075", "57076", "57077" };
            foreach (string code in playerCards)
            {
                Card c = NewCard(code);
                c.Zone = Zone.SetAside;
                W104SetAsidePlayerCards.Add(c);
            }

            if (IsW104SheHulkScenario)
            {
                // 셋업(I/III): 적 팀이 초인적 힘을 찾아 쉬헐크에게 장착한다.
                Card strength = W104FindEncounter(c => W104Code(c, "57007")) ?? NewCard("57007");
                if (Villain != null)
                {
                    strength.Zone = Zone.Play;
                    strength.Host = Villain;
                    strength.Owner = Active;
                    Villain.Attachments.Add(strength);
                    Say("셋업: 초인적 힘이 쉬헐크에게 장착됩니다.");
                }
                // 협동 모드 셋업: 선택한 리더의 부가 음모를 찾아 공개한다.
                W104RevealLeaderSideScheme("57012");
            }
            else
            {
                // 셋업(I/III): 적 팀이 질량 형태 장착물을 찾아 밀집 면으로 비전에게 장착한다.
                Card mass = W104FindEncounter(c => W104Code(c, "57046a")) ?? NewCard("57046a");
                if (Villain != null)
                {
                    mass.Zone = Zone.Play;
                    mass.Host = Villain;
                    mass.Owner = Active;
                    Villain.Attachments.Add(mass);
                    Say("셋업: 비전의 질량 형태 장착물이 밀집 면으로 장착됩니다.");
                }
                W104RevealLeaderSideScheme("57054");
            }

            // 메인 음모 1B 방해: 팀에 플레이어가 2명 이상이면 방해 2[per_hero].
            // 구간12 — 쉬헐크·비전도 같은 진영 메인 음모를 고를 수 있어
            // 시빌 워 1단계 8종까지 전부 같은 방해 문구를 가진다.
            if (PlayerCount > 1 && MainScheme != null && MainScheme.Def != null &&
                (MainScheme.Def.Code == "56063b" || MainScheme.Def.Code == "56096b" ||
                 MainScheme.Def.Code == "56121b" || MainScheme.Def.Code == "56122b" ||
                 MainScheme.Def.Code == "56141b" || MainScheme.Def.Code == "56172b" ||
                 MainScheme.Def.Code == "56199b" || MainScheme.Def.Code == "56200b" ||
                 MainScheme.Def.Code == "57005b" || MainScheme.Def.Code == "57044b"))
            {
                int hinder = 2 * PlayerCount;
                PlaceThreat(MainScheme, hinder, "방해", allowInterrupt: false);
                Say($"셋업: 메인 음모가 방해 2[per_hero]를 얻어 위협 {hinder}개를 놓고 시작합니다. (위협 {Threat})");
            }
            // 구간12 — 고른 1단계의 공개될 때 효과(셋업에서 해결).
            if (MainScheme != null && W104Code(MainScheme, "56096b"))
                W102MainSchemeRevealed(MainScheme);
            if (MainScheme != null && W104Code(MainScheme, "56141b"))
                W103MainSchemeRevealed(MainScheme);
            Ui.Refresh();
        }

        private void W104RevealLeaderSideScheme(string code)
        {
            Card scheme = W104FindEncounter(c => W104Code(c, code));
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
        public bool W104DamageImmune(Card target)
        {
            if (target == null || GameEnded) return false;
            return target == Villain && W104LeaderDamageImmuneThisPhase &&
                   W104LeaderDamageImmuneStamp == W71PhaseStamp && W104IsLeader(target);
        }

        /// <summary>편 가르기(57039a/57081a): 적 리더는 각 공격으로 피해 2점을 초과해 받지 않는다.</summary>
        public int W104CapAttackDamage(Card target, int amount, bool isAttack)
        {
            if (!isAttack || target == null || target != Villain || amount <= 2) return amount;
            if (!SideSchemes.Any(s => (W104Code(s, "57039a") || W104Code(s, "57081a")) &&
                                      !IsTextBlanked(s))) return amount;
            Say($"편 가르기: 적 리더가 받는 공격 피해를 {amount}점에서 2점으로 제한합니다.");
            return 2;
        }

        /// <summary>태스크마스터의 방패(57024)·비실체(57046b): 받는 피해 -1.</summary>
        public int W104ReduceDamage(Card target, int amount)
        {
            if (target == null || amount <= 0 || target.Attachments == null) return amount;
            int reduce = 0;
            if (target.Attachments.Any(a => W104Code(a, "57024") && !IsTextBlanked(a))) reduce += 1;
            if (W104IsVisionLeader(target) && W104IsIntangible &&
                W104MassForm != null && !IsTextBlanked(W104MassForm)) reduce += 1;
            if (reduce <= 0) return amount;
            int real = Math.Min(amount, reduce);
            Say($"{target.Name}: 장착 효과로 받는 피해를 {real}점 줄입니다.");
            return amount - real;
        }

        /// <summary>
        /// 질량 증가(57049) 강제 난입 — 밀집 면인 비전을 공격하면 피해 전부 방지,
        /// 공격 캐릭터 기절, 이 카드 버리기. 처리했으면 true(공격 피해 0).
        /// </summary>
        public bool W104TryMassIncrease(Card attacker, Card target)
        {
            if (attacker == null || target == null || target != Villain) return false;
            if (!W104IsVisionLeader(target) || !W104IsDense) return false;
            Card mass = target.Attachments.FirstOrDefault(a => W104Code(a, "57049"));
            if (mass == null || IsTextBlanked(mass)) return false;
            Say($"질량 증가: 밀집 면인 비전을 향한 공격의 피해를 전부 방지하고 {Josa.QEul(attacker.Name)} 기절시킵니다.");
            AddStatus(attacker, Status.Stunned, "질량 증가");
            W104DiscardAttachment(mass, "질량 증가");
            Ui.Refresh();
            return true;
        }

        /// <summary>확고 부여: 집중된 분노(57008)·태양 보석(57047)·매드 잭의 발판(57029).</summary>
        public bool W104IsStalwart(Card c)
        {
            if (c == null || c.Attachments == null) return false;
            return c.Attachments.Any(a =>
                (W104Code(a, "57008") || W104Code(a, "57047") || W104Code(a, "57029")) &&
                !IsTextBlanked(a));
        }

        /// <summary>침착 부여: 법 집행(57005b) 메인 음모 — 적 리더는 침착을 얻는다.</summary>
        public bool W104IsSteady(Card c)
        {
            if (c == null || c != Villain) return false;
            return MainScheme != null && W104Code(MainScheme, "57005b") && !IsTextBlanked(MainScheme);
        }

        /// <summary>비전의 망토(57048) 보복 1.</summary>
        public int W104RetaliateBonus(Card c)
        {
            if (c == null || c.Attachments == null) return 0;
            Card cape = c.Attachments.FirstOrDefault(a => W104Code(a, "57048"));
            return cape != null && !IsTextBlanked(cape) ? 1 : 0;
        }

        /// <summary>피의 빚(57072): 장착된 플레이어의 아이덴티티는 [[추적당함]] 특성을 얻는다.</summary>
        public bool W104GrantedTrait(Card c, string trait)
        {
            if (c == null) return false;
            if (!string.Equals(trait, "Hunted", StringComparison.OrdinalIgnoreCase) &&
                trait != "추적당함") return false;
            return Players.Any(p => p != null && p.Identity == c &&
                p.Play.Any(x => W104Code(x, "57072") && !IsTextBlanked(x)));
        }

        /// <summary>
        /// 위협 제거 차단 — 법률 실무(57012)는 히어로/동료로 제거 불가,
        /// 썬더볼츠(57021)는 [[썬더볼트]] 하수인이 있으면 제거 불가.
        /// via가 기본 저지/공격 계열일 때만 법률 실무를 막는다(카드 효과 제거는 허용).
        /// </summary>
        public bool W104ThreatRemovalBlocked(Card scheme, ThreatRemovalSource via)
        {
            if (scheme == null || IsTextBlanked(scheme)) return false;
            if (W104Code(scheme, "57012"))
                return via == ThreatRemovalSource.HeroThwart ||
                       via == ThreatRemovalSource.AllyThwart;
            if (W104Code(scheme, "57021"))
                return Minions.Any(m => HasTrait(m, "Thunderbolt") && !IsTextBlanked(m));
            return false;
        }

        /// <summary>마이티 어벤져스(57006b): 적 리더 공격력 +1(방어되지 않으면 +2).</summary>
        public int W104LeaderAttackBonus(Card attacker, bool undefended)
        {
            if (attacker == null || attacker != Villain) return 0;
            if (MainScheme == null || !W104Code(MainScheme, "57006b") || IsTextBlanked(MainScheme)) return 0;
            return undefended ? 2 : 1;
        }

        /// <summary>압살 부여: 초인적 힘(57007) 장착 중 쉬헐크 공격.</summary>
        public bool W104AttackOverkill(Card attacker)
        {
            if (attacker == null || attacker.Attachments == null) return false;
            return attacker.Attachments.Any(a => W104Code(a, "57007") && !IsTextBlanked(a));
        }

        /// <summary>관통 부여: 태스크마스터의 검(57023)·초승달 다트(57066)·호크아이(57056).</summary>
        public bool W104AttackPiercing(Card attacker)
        {
            if (attacker == null) return false;
            if (W104Code(attacker, "57056") && !IsTextBlanked(attacker)) return true;
            if (attacker.Attachments == null) return false;
            return attacker.Attachments.Any(a =>
                (W104Code(a, "57023") || W104Code(a, "57066")) && !IsTextBlanked(a));
        }

        /// <summary>원거리 부여: 초승달 다트(57066)·호크아이(57056).</summary>
        public bool W104AttackRanged(Card attacker)
        {
            if (attacker == null) return false;
            if (W104Code(attacker, "57056") && !IsTextBlanked(attacker)) return true;
            if (attacker.Attachments == null) return false;
            return attacker.Attachments.Any(a => W104Code(a, "57066") && !IsTextBlanked(a));
        }

        // ────────────────────────────────────────── 타이밍 훅

        /// <summary>
        /// 형태 전환 뒤 — 쉬헐크 강제 반응(일상→히어로 피해 1),
        /// 법률 실무 일상 반응 제안(형태 전환 뒤 아이덴티티 소진 → 위협 3 제거).
        /// </summary>
        public void W104AfterFormChange(PlayerState player, bool toHero)
        {
            if (player == null || GameEnded) return;
            if (toHero && Villain != null && W104IsSheHulkLeader(Villain) && !IsTextBlanked(Villain))
            {
                Say($"쉬헐크: {Josa.Iga(player.Label)} 히어로 형태로 전환해 피해 1점을 받습니다.");
                DealDamage(player.Identity, 1, false, "쉬헐크");
                if (GameEnded) return;
            }
            Card legal = SideSchemes.FirstOrDefault(s => W104Code(s, "57012") && !IsTextBlanked(s));
            if (!toHero && legal != null && legal.Threat > 0 && player.Identity != null && !player.Identity.Exhausted)
            {
                using (As(player))
                {
                    if (W104Ask("법률 실무",
                            "일상 반응: 아이덴티티를 소진해 법률 실무에서 위협 3개를 제거하겠습니까?",
                            "57012", "아이덴티티를 소진한다 (위협 3 제거)"))
                    {
                        player.Identity.Exhausted = true;
                        RemoveThreat(legal, 3, "법률 실무");
                    }
                }
            }
            Ui.Refresh();
        }

        /// <summary>
        /// 빌런 단계 1단계 해결 뒤 — 비전 강제 반응(질량 형태 뒤집기),
        /// 비밀 신원 보호(57044b) 강제 반응(각 플레이어 덱 맨 위 3장 버리기).
        /// </summary>
        public void W104AfterVillainPhaseStep1()
        {
            if (GameEnded) return;
            if (Villain != null && W104IsVisionLeader(Villain) && !IsTextBlanked(Villain))
                W104FlipMassForm("비전");
            if (MainScheme != null && W104Code(MainScheme, "57044b") && !IsTextBlanked(MainScheme))
            {
                Say("비밀 신원 보호: 각 플레이어는 자신의 덱 맨 위 카드 3장을 버립니다.");
                foreach (PlayerState p in LivingPlayersFromFirst())
                {
                    using (As(p)) DiscardTopCards(3, "비밀 신원 보호");
                }
            }
            Ui.Refresh();
        }

        /// <summary>단계 종료 — 리더 피해 면역 해제.</summary>
        public void W104EndOfPhase()
        {
            W104LeaderDamageImmuneThisPhase = false;
            W104LeaderDamageImmuneStamp = -1;
        }

        /// <summary>적 공격 종료 뒤 — 초인적 힘·초승달 다트 버리기.</summary>
        public void W104AfterEnemyAttack(Card attacker)
        {
            if (attacker == null || attacker.Attachments == null) return;
            foreach (string code in new[] { "57007", "57066" })
            {
                Card att = attacker.Attachments.FirstOrDefault(a => W104Code(a, code));
                if (att != null && !IsTextBlanked(att))
                    W104DiscardAttachment(att, att.Name);
            }
            Ui.Refresh();
        }

        /// <summary>적 리더 암약 뒤 — 집중된 분노(57008) 버리기.</summary>
        public void W104AfterLeaderSchemes()
        {
            if (Villain == null) return;
            Card rage = Villain.Attachments.FirstOrDefault(a => W104Code(a, "57008"));
            if (rage != null && !IsTextBlanked(rage))
                W104DiscardAttachment(rage, "집중된 분노");
            Ui.Refresh();
        }

        /// <summary>
        /// 밀도 제어(57050) 강제 난입 — 비전 활성화 시 암약이면 비실체, 공격이면 밀집으로
        /// 뒤집고, 뒤집혔으면 이 카드를 버린다.
        /// </summary>
        public void W104BeforeVisionActivation(bool isAttack)
        {
            if (Villain == null || !W104IsVisionLeader(Villain)) return;
            Card control = Villain.Attachments.FirstOrDefault(a => W104Code(a, "57050"));
            if (control == null || IsTextBlanked(control)) return;
            bool flipped = W104FlipMassFormTo(isAttack ? "57046a" : "57046b", "밀도 제어");
            if (flipped) W104DiscardAttachment(control, "밀도 제어");
            Ui.Refresh();
        }

        /// <summary>
        /// 히어로/동료 기본 공격 뒤 — 태양 보석·비전의 망토 히어로 반응 제안,
        /// 날 화나게 해 봐(57034) 강제 반응(쉬헐크가 공격자를 공격).
        /// </summary>
        public void W104AfterBasicAttack(Card attacker, Card target, int dealt)
        {
            if (attacker == null || target == null || GameEnded) return;
            // 구간59 E1 — "After you make a basic attack"의 you는 플레이어 아이덴티티다.
            // 동료 기본 공격에는 태양 보석·비전의 망토 반응을 제시하지 않는다.
            if (target == Villain && W104IsVisionLeader(target)
                && Players.Any(p => p != null && p.Identity == attacker))
            {
                foreach (var (code, mix, label) in new[]
                {
                    ("57047", "ep", "[energy] [physical]"),
                    ("57048", "em", "[energy] [mental]"),
                })
                {
                    Card att = target.Attachments.FirstOrDefault(a => W104Code(a, code));
                    if (att == null || IsTextBlanked(att)) continue;
                    if (Form != Form.Hero) continue;
                    if (!W104Ask(att.Name,
                            $"히어로 반응: {label} 자원을 소비해 이 카드를 버리고 비전의 질량 형태를 뒤집겠습니까?",
                            code, "자원을 소비한다")) continue;
                    if (!W104SpendMix(mix, att.Name, code)) continue;
                    W104DiscardAttachment(att, att.Name);
                    W104FlipMassForm(att.Name);
                    if (GameEnded) return;
                }
            }
            // 날 화나게 해 봐: 아군 쉬헐크 리더(협동 근사: 적 리더 자리)가 공격자를 공격한다.
            Card angry = null;
            Card host = null;
            if (W104OwnLeader != null)
            {
                angry = W104OwnLeader.Attachments.FirstOrDefault(a => W104Code(a, "57034"));
                host = W104OwnLeader;
            }
            if (angry != null && host == target && !IsTextBlanked(angry) && !W104MakeMeAngryResolving)
            {
                W104MakeMeAngryResolving = true;
                try
                {
                    Say($"날 화나게 해 봐: 쉬헐크가 {Josa.QEul(attacker.Name)} 공격합니다.");
                    DealDamage(attacker, host.Def.Atk, false, "날 화나게 해 봐");
                    host.Attachments.Remove(angry);
                    angry.Host = null;
                    ResetCard(angry);
                    PlayerState owner = angry.Owner ?? Active;
                    owner.Discard.Add(angry);
                    angry.Zone = Zone.Discard;
                    Say("날 화나게 해 봐: 이 카드를 버립니다.");
                }
                finally { W104MakeMeAngryResolving = false; }
            }
            Ui.Refresh();
        }

        /// <summary>월권 폭로(57045b): 동료는 소진한 채로 플레이에 들어온다.</summary>
        public void W104OnAllyEntered(Card ally)
        {
            if (ally == null || GameEnded) return;
            if (MainScheme != null && W104Code(MainScheme, "57045b") && !IsTextBlanked(MainScheme))
            {
                ally.Exhausted = true;
                Say($"월권 폭로: 동료 {Josa.QIga(ally.Name)} 소진한 채로 플레이에 들어옵니다.");
                Ui.Refresh();
            }
        }

        /// <summary>
        /// 주문 시전(57063) 강제 난입 — 의무가 플레이에 있는 플레이어가 카드를 플레이하면
        /// 효과를 취소하고 그 카드를 버린 뒤 이 카드를 버린다. 처리했으면 true.
        /// </summary>
        public bool W104TrySpellcasting(Card card)
        {
            if (card == null || GameEnded) return false;
            Card obligation = Play.FirstOrDefault(c => W104Code(c, "57063") && !IsTextBlanked(c));
            if (obligation == null) return false;
            Say($"주문 시전: '{card.Name}'의 효과를 취소하고 그 카드를 버립니다. 그 뒤, 주문 시전을 버립니다.");
            Play.Remove(obligation);
            ResetCard(obligation);
            ToEncounterDiscard(obligation);
            Ui.Refresh();
            return true;
        }

        /// <summary>국토 안보(57016)·영 어벤져스(57059): 매 라운드 처음 공개되는 하수인은 쇄도.</summary>
        public void W104OnMinionRevealed(Card minion)
        {
            if (minion == null || GameEnded) return;
            bool active = SideSchemes.Any(s =>
                (W104Code(s, "57016") || W104Code(s, "57059")) && !IsTextBlanked(s));
            if (!active) return;
            if (W104FirstMinionSurgeRound == Round) return;
            W104FirstMinionSurgeRound = Round;
            Say($"국토 안보/영 어벤져스: 이번 라운드 처음 공개된 하수인 {Josa.QEun(minion.Name)} 쇄도를 얻습니다.");
            Surge(minion.Name);
            Ui.Refresh();
        }

        /// <summary>
        /// 질서를 어겼어!(57032) 난입 제안 — 메인 음모 위협 배치 전, 손에 있으면
        /// 비용 1을 지불하고 위협 3개를 방지한다. 방지한 양을 돌려준다.
        /// </summary>
        public int W104OfferThreatPrevention(Card scheme, int amount)
        {
            if (scheme == null || amount <= 0 || GameEnded) return 0;
            if (MainScheme == null || scheme != MainScheme) return 0;
            foreach (PlayerState p in LivingPlayersFromFirst())
            {
                Card card = p.Hand.FirstOrDefault(c => W104Code(c, "57032"));
                if (card == null) continue;
                using (As(p))
                {
                    if (!W104Ask("질서를 어겼어!",
                            $"난입: \"이의 있습니다!\" — 비용 1을 지불해 메인 음모에 놓이는 위협 {amount}개 중 3개를 방지하겠습니까?",
                            "57032", "비용 1을 지불한다 (위협 3 방지)")) continue;
                    if (!W104SpendMix("a", "질서를 어겼어!", "57032", card)) continue;   // 구간58 E3 — 비용 1은 종류 무관
                    DiscardFromHand(card, "질서를 어겼어!");
                    int prevented = Math.Min(3, amount);
                    Say($"질서를 어겼어!: 위협 {prevented}개를 방지합니다.");
                    Ui.Refresh();
                    return prevented;
                }
            }
            return 0;
        }
    }
}
