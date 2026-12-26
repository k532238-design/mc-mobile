using System;
using System.Collections.Generic;
using System.Linq;

namespace MarvelChampionsPC.Engine
{
    /// <summary>
    /// Wave 9 구간(d) — 에이전트 오브 S.H.I.E.L.D.(코드 50) 캠페인 슬롯(영웅마다 하나).
    /// 바론 제모 시나리오 본체는 Wave94.cs, 카드별 효과는 Wave94Cards.cs,
    /// 등록은 Cards/Handlers/Wave94Handlers.cs. 데이터는 조각(/tmp/wave9/frag_d.json)으로 병합한다.
    ///
    /// ── 공용 파일 훅 호출 지점 — v3.16.14 병합 시 26건 전부 연결 완료(캠페인 저장/읽기·메뉴 포함) ──
    ///  1. Game.cs RunScenarioSetup(RunW83ScenarioSetup 옆):        RunW94ScenarioSetup();
    ///  2. Game.cs ResolvePlayerSetupAbilities 끝(플레이어 루프 뒤): W94ResolveEvidenceSetup();
    ///  3. Game.cs RecordVictory(W83RecordCampaignVictory 옆):      W94RecordCampaignVictory();
    ///  4. Game.cs Lose(W83OnCampaignDefeat 옆):                    W94OnCampaignDefeat();
    ///  5. Game.cs VillainDefeated 맨 앞:                           if (W94ZemoDefeatIntercept()) return;
    ///  6. Game.cs DefeatMinion 맨 앞:                              if (W94ReluctantFoeDefeated(minion)) return;
    ///  7. Game.cs PlaceThreat(W84ServeAndProtect 옆):
    ///        if (allowInterrupt &amp;&amp; scheme == MainScheme) amount = W94BattleOfWitsPrevent(amount);
    ///  8. Game.cs AddStatus 끝(Status 적용 뒤):                    W94VulnerableCheck(target, st);
    ///  9. Game.cs TraitNameKo: Board Member→이사, Unmasked→가면 벗음, Thunderbolt→썬더볼트
    /// 10. Progress.cs IsCampaignScenarioOpen/CampaignExpert/SetCampaignExpert/CampaignStageFor/
    ///     IsCampaignCompleted 분기에 AoSCampaignKey("aos") → AoS* 메서드 연결(W83 패턴).
    /// 11. VillainPhase.cs EndOfPlayerPhase 끝(Ui.Refresh 앞):      W94AfterPlayerPhase();
    /// 12. VillainPhase.cs VillainActivation 암약 분기(혼란 취소 뒤·부스트 수 계산 앞)과
    ///     공격 분기(거미줄 포획 뒤·boostCount 계산 앞):            W94ZemoActivationInterrupt();
    /// 13. VillainPhase.cs VillainSchemingCore(혼란 취소 뒤·DrawBoostCards 앞):
    ///                                                               W94ZemoActivationInterrupt();
    /// 14. Encounter.cs VillainAttacksCore(거미줄 포획 뒤·boostN 계산 앞):
    ///                                                               W94ZemoActivationInterrupt();
    /// 15. VillainPhase.cs MinionActivation(MinionAttack 호출 앞):  W94AgentActivation(minion);
    /// 16. VillainPhase.cs AfterVillainDamagedCharacter 맨 앞:      W94SwordAfterAttack(target, damage, attacker);
    /// 17. VillainPhase.cs 방어 창: defenders 구성 뒤
    ///        if (W94DividedLoyaltiesInPlay &amp;&amp; !CanAfford(1)) defenders.Clear();
    ///     교차 방어 동료 선택지도 같은 조건으로 막고, preAlly 확정 지점에서
    ///        if (preAlly != null &amp;&amp; !W94PayDividedLoyalties(preAlly)) mode = "none";
    ///     를 preAlly.Exhausted = true 앞에 둔다.
    /// 18. VillainPhase.cs PreDamageBoostCodes에 "50184a","50184b","50184c" 추가 +
    ///     ResolveBoostEffectsPreDamage switch에 같은 코드로 Cards.CardSystem.TryBoost(this, boost, false);
    /// 19. Encounter.cs ResolveObligation(W84ResolveObligation 옆):
    ///        if (W94ResolveObligation(c)) { Ui.Refresh(); return; }
    /// 20. PlayerActions.cs ActivateCardCore(W72CardAction 옆):    if (W94CardAction(c)) { Ui.Refresh(); return; }
    /// 21. PlayerActions.cs AllyAttack/AllyThwart(ally.Exhausted = true 앞):
    ///        if (!W94PayDividedLoyalties(ally)) return;   (저지는 MtsIgnoreCrisis 복원 주의)
    /// 22. PlayerActions.cs ComputeCost(W66UpgradeCostIncrease 옆): c += W94DisavowedCostIncrease(def);
    /// 23. V35.cs ReadyExtraCost: return Wave4ReadyExtraCost(c, reason) &amp;&amp; W94SupportReadyExtraCost(c);
    /// 24. Wave2.cs PutEnvironment 환경 버리기 루프 조건에
    ///        &amp;&amp; !TraitsContain(x.Def.Traits, "Board Member") 추가(이사 환경은 밀려나지 않는다).
    /// 25. V311Cards.cs V311IsVillainous에 || W94IsReluctantFoe(m) 추가.
    /// 26. Core.cs PackOwner "50"→"aos" · Ui/Menu.cs PackNameKo "aos" · Progress 해금(Wave8 패턴).
    ///     병합 시 키 통일 완료: black_widow_villain/batroc/modok/thunderbolts/baron_zemo,
    ///     모듈러 scientist_supreme(최고 과학자)/shield/shield_executive_board.
    /// </summary>
    public sealed class AoSCampaign
    {
        public int Stage { get; set; }
        public bool Completed { get; set; }
        public bool Failed { get; set; }
        public bool? ExpertCampaign { get; set; }
        /// <summary>v3.16.40 — 캠페인 빌런 난이도 고정값(true=익스퍼트, false=스탠다드, null=아직 정하지 않음). 처음 시작 때 정해 캠페인 내내 유지한다.</summary>
        public bool? VillainExpert { get; set; }
        public bool Duo { get; set; }
        /// <summary>익스퍼트 캠페인 남은 체력(플레이어 순서).</summary>
        public List<int> PartyHp { get; set; } = new List<int>();
        /// <summary>이사별 비밀 카운터 기록(환경 앞면 코드 50181a~50183a → 개수).</summary>
        public Dictionary<string, int> BoardCounters { get; set; } =
            new Dictionary<string, int>(StringComparer.Ordinal);
        /// <summary>이미 장착 면으로 뒤집힌 이사(환경 앞면 코드).</summary>
        public List<string> BoardFlipped { get; set; } = new List<string>();
        /// <summary>A.I.M. 봉투 증거 3장(수단·동기·기회 코드). 플레이어에게 보이지 않는 숨은 정보다.</summary>
        public List<string> AimEnvelope { get; set; } = new List<string>();
        /// <summary>S.H.I.E.L.D. 봉투에 남은 증거 코드.</summary>
        public List<string> ShieldEnvelope { get; set; } = new List<string>();
        /// <summary>획득한 증거 코드(소거 정보 + 셋업 능력).</summary>
        public List<string> GainedEvidence { get; set; } = new List<string>();
        /// <summary>시나리오 1 승리 시 플레이 중이던 하수인+부가 음모 총수.</summary>
        public int Scenario1Count { get; set; }
        /// <summary>시나리오 2 승리 시 플레이 중이던 구출된 포로 동료 수.</summary>
        public int Scenario2Rescued { get; set; }
        /// <summary>시나리오 3 승리 시 플레이 중이던 어댑토이드 환경 코드.</summary>
        public List<string> AdaptoidEnvironments { get; set; } = new List<string>();
        /// <summary>시나리오 4 승리 시 플레이 중이던 썬더볼트 하수인 코드.</summary>
        public List<string> SurvivingThunderbolts { get; set; } = new List<string>();
        /// <summary>비밀 카운터 없는 이사 환경이 있었던 시나리오 순서(제모 재도전 증거 획득 수).</summary>
        public List<int> EvidenceGainScenarios { get; set; } = new List<int>();
        /// <summary>캠페인 내내 덱에 넣는 카드. 구형식 — 슬롯 주인(1P) 사본.</summary>
        public List<string> DeckCards { get; set; } = new List<string>();
        /// <summary>획득한 캠페인 동료(코드). 구형식 — 슬롯 주인(1P) 사본.</summary>
        public List<string> CampaignAllies { get; set; } = new List<string>();
        /// <summary>플레이어별 덱 추가 카드(영웅 키 → 코드).</summary>
        public Dictionary<string, List<string>> PlayerDeckCards { get; set; } =
            new Dictionary<string, List<string>>(StringComparer.Ordinal);
        /// <summary>플레이어별 캠페인 동료(영웅 키 → 코드).</summary>
        public Dictionary<string, List<string>> PlayerAllies { get; set; } =
            new Dictionary<string, List<string>>(StringComparer.Ordinal);
        /// <summary>단계별 클리어 스냅샷 — 초기화(롤백) 때 그 단계 직후 상태로 되돌린다.</summary>
        public Dictionary<int, AoSCampaign> Snapshots { get; set; } = new Dictionary<int, AoSCampaign>();

        public List<string> DeckCardsFor(string playerKey)
        {
            if (string.IsNullOrEmpty(playerKey)) playerKey = "";
            if (!PlayerDeckCards.TryGetValue(playerKey, out List<string> list) || list == null)
            {
                list = new List<string>();
                PlayerDeckCards[playerKey] = list;
            }
            return list;
        }

        public List<string> AlliesFor(string playerKey)
        {
            if (string.IsNullOrEmpty(playerKey)) playerKey = "";
            if (!PlayerAllies.TryGetValue(playerKey, out List<string> list) || list == null)
            {
                list = new List<string>();
                PlayerAllies[playerKey] = list;
            }
            return list;
        }

        /// <summary>구형식(플레이어 분리 전) 기록을 슬롯 주인 기록으로 옮긴다.</summary>
        public void MigrateLegacy(string ownerKey)
        {
            if (string.IsNullOrEmpty(ownerKey)) return;
            if (PlayerDeckCards.Count == 0 && DeckCards.Count > 0)
                PlayerDeckCards[ownerKey] = new List<string>(DeckCards);
            if (PlayerAllies.Count == 0 && CampaignAllies.Count > 0)
                PlayerAllies[ownerKey] = new List<string>(CampaignAllies);
        }

        /// <summary>구형식 필드를 슬롯 주인 기록과 맞춘다.</summary>
        public void SyncLegacy(string ownerKey)
        {
            if (string.IsNullOrEmpty(ownerKey)) return;
            if (PlayerDeckCards.TryGetValue(ownerKey, out List<string> d) && d != null)
                DeckCards = new List<string>(d);
            if (PlayerAllies.TryGetValue(ownerKey, out List<string> a) && a != null)
                CampaignAllies = new List<string>(a);
        }

        public AoSCampaign Clone()
        {
            var c = new AoSCampaign
            {
                Stage = Stage, Completed = Completed, Failed = Failed, ExpertCampaign = ExpertCampaign, VillainExpert = VillainExpert,
                Duo = Duo,
                PartyHp = new List<int>(PartyHp),
                BoardFlipped = new List<string>(BoardFlipped),
                AimEnvelope = new List<string>(AimEnvelope),
                ShieldEnvelope = new List<string>(ShieldEnvelope),
                GainedEvidence = new List<string>(GainedEvidence),
                Scenario1Count = Scenario1Count,
                Scenario2Rescued = Scenario2Rescued,
                AdaptoidEnvironments = new List<string>(AdaptoidEnvironments),
                SurvivingThunderbolts = new List<string>(SurvivingThunderbolts),
                EvidenceGainScenarios = new List<int>(EvidenceGainScenarios),
                DeckCards = new List<string>(DeckCards),
                CampaignAllies = new List<string>(CampaignAllies)
            };
            foreach (var kv in BoardCounters) c.BoardCounters[kv.Key] = kv.Value;
            foreach (var kv in PlayerDeckCards)
                if (kv.Value != null) c.PlayerDeckCards[kv.Key] = new List<string>(kv.Value);
            foreach (var kv in PlayerAllies)
                if (kv.Value != null) c.PlayerAllies[kv.Key] = new List<string>(kv.Value);
            foreach (var kv in Snapshots)
                if (kv.Value != null) c.Snapshots[kv.Key] = kv.Value.Clone();
            return c;
        }
    }

    public sealed partial class ProgressData
    {
        /// <summary>영웅 키 → 에이전트 오브 S.H.I.E.L.D. 캠페인.</summary>
        public Dictionary<string, AoSCampaign> AoSCampaigns { get; set; } =
            new Dictionary<string, AoSCampaign>(StringComparer.Ordinal);
    }

    public sealed partial class Progress
    {
        public const string AoSCampaignKey = "aos";

        public static readonly string[] AoSScenarioKeys =
            { "black_widow_villain", "batroc", "modok", "thunderbolts", "baron_zemo" };

        public AoSCampaign AoSOf(string heroKey)
        {
            if (string.IsNullOrEmpty(heroKey)) heroKey = "";
            if (!Data.AoSCampaigns.TryGetValue(heroKey, out AoSCampaign c) || c == null)
            {
                c = new AoSCampaign();
                Data.AoSCampaigns[heroKey] = c;
            }
            return c;
        }

        public AoSCampaign FindAoS(string heroKey)
        {
            if (string.IsNullOrEmpty(heroKey)) return null;
            return Data.AoSCampaigns.TryGetValue(heroKey, out AoSCampaign c) ? c : null;
        }

        public int AoSStageOf(string heroKey)
        {
            AoSCampaign c = FindAoS(heroKey);
            return c != null ? c.Stage : 0;
        }

        /// <summary>이 영웅이 그 캠페인 시나리오를 시작할 수 있는가 — 다음 단계 하나만.</summary>
        public bool IsAoSScenarioOpen(string heroKey, ScenarioInfo s)
        {
            if (s == null) return false;
            AoSCampaign c = FindAoS(heroKey);
            if (!CampaignVisible(s)) return false;
            if (c != null && c.Completed) return false;
            return AoSStageOf(heroKey) + 1 == s.CampaignOrder;
        }

        public bool IsAoSCampaignCompleted(string heroKey)
        {
            AoSCampaign c = FindAoS(heroKey);
            return c != null && c.Completed;
        }

        public bool IsAoSCampaignFailed(string heroKey)
        {
            AoSCampaign c = FindAoS(heroKey);
            return c != null && c.Failed;
        }

        /// <summary>초기화 — target 단계부터 다시 할 수 있게 되돌린다(W83 패턴).</summary>
        public bool AoSRollback(string heroKey, int target)
        {
            AoSCampaign c = FindAoS(heroKey);
            if (c == null) return false;
            int stage = Math.Max(0, Math.Min(c.Stage, target - 1));
            if (stage > 0 && c.Snapshots.TryGetValue(stage, out AoSCampaign snap) && snap != null)
            {
                var keepSnaps = new Dictionary<int, AoSCampaign>();
                foreach (var kv in c.Snapshots)
                    if (kv.Key <= stage && kv.Value != null) keepSnaps[kv.Key] = kv.Value.Clone();
                AoSCampaign restored = snap.Clone();
                restored.Snapshots = keepSnaps;
                restored.Stage = stage;
                restored.Completed = false;
                restored.Failed = false;
                Data.AoSCampaigns[heroKey] = restored;
                return true;
            }
            if (stage == 0)
            {
                bool? expert = target <= 1 ? null : c.ExpertCampaign;
                bool? villainExpert = target <= 1 ? null : c.VillainExpert;
                Data.AoSCampaigns[heroKey] = new AoSCampaign { ExpertCampaign = expert, VillainExpert = villainExpert };
                return true;
            }
            foreach (int ord in c.Snapshots.Keys.Where(k => k > stage).ToList())
                c.Snapshots.Remove(ord);
            c.Stage = stage;
            c.Completed = false;
            c.Failed = false;
            return true;
        }
    }

    public sealed partial class Game
    {
        // ══════════════════════════════════════════════ AoS 캠페인 공용 상태

        /// <summary>이사 환경 앞면 코드(의료·감시·전술).</summary>
        public static readonly string[] W94BoardFronts = { "50181a", "50182a", "50183a" };
        /// <summary>증거 코드 — 수단 3 · 동기 3 · 기회 3.</summary>
        public static readonly string[] W94EvidenceMeans = { "50185", "50186", "50187" };
        public static readonly string[] W94EvidenceMotive = { "50188", "50189", "50190" };
        public static readonly string[] W94EvidenceOpportunity = { "50191", "50192", "50193" };

        /// <summary>플레이 중인 이사 카드(환경 또는 빌런 장착물).</summary>
        public readonly List<Card> W94BoardCards = new List<Card>();
        /// <summary>이번 판 A.I.M. 봉투 증거(숨은 정보 — 로그에 내지 않는다).</summary>
        public readonly List<string> W94AimEvidence = new List<string>();
        /// <summary>이번 판 S.H.I.E.L.D. 봉투에 남은 증거.</summary>
        public readonly List<string> W94ShieldEvidence = new List<string>();
        /// <summary>이번 판까지 획득한 증거(소거 정보).</summary>
        public readonly List<string> W94GainedEvidence = new List<string>();
        private bool _w94EvidenceSetupPending;
        private bool _w94BoardSetupDone;
        /// <summary>시나리오 2 구간이 세팅하는 구출된 포로 수(승리 기록용).</summary>
        public int W94RescuedCaptivesThisGame;

        public bool W94IsAoS => Scenario != null && Scenario.CampaignKey == Progress.AoSCampaignKey;
        public bool W94IsZemoScenario => Scenario != null && Scenario.Key == "baron_zemo";

        public AoSCampaign W94Camp =>
            Progress != null && Setup != null ? Progress.FindAoS(Setup.HeroKey) : null;

        /// <summary>
        /// 이번 판이 캠페인 모드인가. 시나리오 1~4는 항상 캠페인이고,
        /// 바론 제모는 캠페인 기록(4단계 클리어·봉투 준비)이 있을 때만 캠페인이다.
        /// 그 외 제모는 단독 플레이(증거 새로 준비·이사 환경마다 비밀 카운터 2개).
        /// </summary>
        public bool W94InCampaign
        {
            get
            {
                if (!W94IsAoS) return false;
                if (Scenario.CampaignOrder < 5) return true;
                AoSCampaign camp = W94Camp;
                return camp != null && (camp.Stage >= 4 || camp.AimEnvelope.Count == 3);
            }
        }

        public static string W94PlayerKey(PlayerState p) =>
            p != null && p.HeroDeck != null && !string.IsNullOrEmpty(p.HeroDeck.Key) ? p.HeroDeck.Key : "";

        /// <summary>증거 준비 — 종류별로 1장씩 A.I.M. 봉투, 나머지 6장은 S.H.I.E.L.D. 봉투.</summary>
        public void W94PrepareEvidence(List<string> aim, List<string> shield)
        {
            aim.Clear(); shield.Clear();
            foreach (string[] pool in new[] { W94EvidenceMeans, W94EvidenceMotive, W94EvidenceOpportunity })
            {
                var rest = pool.ToList();
                string picked = rest[Rng.Next(rest.Count)];
                aim.Add(picked);
                rest.Remove(picked);
                shield.AddRange(rest);
            }
            // S.H.I.E.L.D. 봉투는 섞어 둔다(획득 순서가 정해져 있지 않다).
            for (int i = shield.Count - 1; i > 0; i--)
            {
                int j = Rng.Next(i + 1);
                string t = shield[i]; shield[i] = shield[j]; shield[j] = t;
            }
        }

        /// <summary>S.H.I.E.L.D. 봉투에서 증거 n장을 얻는다. 얻은 증거는 공개 정보다.</summary>
        public List<string> W94GainEvidence(int n, string source)
        {
            var gained = new List<string>();
            for (int i = 0; i < n && W94ShieldEvidence.Count > 0; i++)
            {
                string code = W94ShieldEvidence[0];
                W94ShieldEvidence.RemoveAt(0);
                if (!W94GainedEvidence.Contains(code)) W94GainedEvidence.Add(code);
                gained.Add(code);
                CardDef def = CardDatabase.Get(code);
                Say($"{source}: 증거 {Josa.QEul((def != null ? def.Ko : code))} 얻습니다. " +
                    $"(내통자의 증거가 아닙니다 — 남은 S.H.I.E.L.D. 봉투 {W94ShieldEvidence.Count}장)");
            }
            if (gained.Count == 0) Say($"{source}: S.H.I.E.L.D. 봉투에 증거가 남아 있지 않습니다.");
            Ui.Refresh();
            return gained;
        }

        /// <summary>
        /// 캠페인 공통 셋업 — 이사 환경 배치 · A.I.M. 방해 3장 섞기 · 증거 셋업 예약 · 익스퍼트 체력.
        /// 시나리오 1은 증거 준비와 이사 환경마다 비밀 카운터 2개부터 시작한다.
        /// </summary>
        public void W94CampaignSetup()
        {
            if (!W94InCampaign || Progress == null || _w94BoardSetupDone) return;
            AoSCampaign camp = Progress.AoSOf(Setup.HeroKey);
            camp.MigrateLegacy(Setup.HeroKey);
            if (PlayerCount > 1) camp.Duo = true;
            int order = Scenario.CampaignOrder;

            if (order == 1 && camp.AimEnvelope.Count != 3)
            {
                W94PrepareEvidence(camp.AimEnvelope, camp.ShieldEnvelope);
                camp.GainedEvidence.Clear();
                camp.BoardCounters.Clear();
                camp.BoardFlipped.Clear();
                foreach (string front in W94BoardFronts) camp.BoardCounters[front] = 2;
                Say("캠페인: 증거를 준비합니다. (수단·동기·기회 각 1장은 A.I.M. 봉투, 나머지는 S.H.I.E.L.D. 봉투)");
            }
            // 제모 재도전(일반 캠페인 패배 뒤) — 봉투가 비어 있으면 새로 준비하고
            // 비밀 카운터 없는 이사 환경이 있었던 시나리오 수만큼 증거를 얻는다.
            bool zemoRetry = order >= 5 && camp.AimEnvelope.Count != 3;
            if (zemoRetry)
            {
                W94PrepareEvidence(camp.AimEnvelope, camp.ShieldEnvelope);
                camp.GainedEvidence.Clear();
                Say("캠페인: 증거를 새 캠페인처럼 다시 준비합니다.");
            }

            W94AimEvidence.Clear(); W94AimEvidence.AddRange(camp.AimEnvelope);
            W94ShieldEvidence.Clear(); W94ShieldEvidence.AddRange(camp.ShieldEnvelope);
            W94GainedEvidence.Clear(); W94GainedEvidence.AddRange(camp.GainedEvidence);

            // 플레이어별 캠페인 덱 카드·동료를 각자 덱에 섞는다.
            foreach (PlayerState p in Players)
            {
                string key = W94PlayerKey(p);
                var codes = new List<string>();
                if (camp.PlayerDeckCards.TryGetValue(key, out List<string> dc) && dc != null) codes.AddRange(dc);
                if (camp.PlayerAllies.TryGetValue(key, out List<string> al) && al != null) codes.AddRange(al);
                foreach (string code in codes)
                {
                    Card c = NewCard(code);
                    c.Zone = Zone.Deck;
                    c.Owner = p;
                    p.Deck.Add(c);
                }
                if (codes.Count > 0)
                {
                    Shuffle(p.Deck);
                    Say($"캠페인: {p.Label}의 덱에 캠페인 카드 {codes.Count}장을 섞습니다.");
                }
            }

            W94SetupBoard(camp.BoardCounters, camp.BoardFlipped);
            W94ShuffleAimInterference();
            // 시나리오 구성 전수조사 구간10 — 캠페인 승계 적용(기록만 하고 쓰지 않던 값).
            // 바트록: 경계 수준에 시나리오 1 종료 시 하수인+부가 음모 수만큼 위협을 놓는다.
            if (order == 2 && camp.Scenario1Count > 0 && W92Alert != null)
                W92PlaceAlertThreat(camp.Scenario1Count, "캠페인 승계 (시나리오 1 기록)");
            // M.O.D.O.K.: 구금실 맨 위에 잠금 카운터 3개를 더 놓고, 시나리오 2에서
            // 구출한 포로 수만큼 제거한다.
            if (order == 3 && W93HoldingCell != null)
            {
                W93HoldingCell.Counters += 3;
                Say($"캠페인 승계: 구금실에 잠금 카운터 3개를 더 놓습니다. (총 {W93HoldingCell.Counters}개)");
                if (camp.Scenario2Rescued > 0)
                    W93RemoveLockCounters(W93HoldingCell, camp.Scenario2Rescued,
                        "캠페인 승계 (구출된 포로)");
            }
            if (zemoRetry && camp.EvidenceGainScenarios.Count > 0)
                W94GainEvidence(camp.EvidenceGainScenarios.Count, "캠페인 재도전");
            _w94EvidenceSetupPending = W94GainedEvidence.Count > 0;
            W94ApplyExpertCampaignHp(camp, order);
            Ui.Refresh();
        }

        /// <summary>이사 3명을 기록된 비밀 카운터·뒤집힘 상태로 플레이에 놓는다.</summary>
        public void W94SetupBoard(Dictionary<string, int> counters, List<string> flipped)
        {
            if (_w94BoardSetupDone) return;
            _w94BoardSetupDone = true;
            foreach (string front in W94BoardFronts)
            {
                int n = counters != null && counters.TryGetValue(front, out int v) ? Math.Max(0, v) : 0;
                bool isFlipped = flipped != null && flipped.Contains(front);
                Card c = NewCard(isFlipped ? front.Substring(0, 5) + "b" : front);
                c.Zone = Zone.Play;
                c.Counters = n;
                if (isFlipped && Villain != null)
                {
                    c.Host = Villain;
                    Villain.Attachments.Add(c);
                    Say($"캠페인: {Josa.QEun(c.Name)} 이미 빌런에게 장착되어 있습니다. (비밀 카운터 {n}개)");
                }
                else
                {
                    // 이사 환경은 서로를 밀어내지 않는다 — PutEnvironment를 거치지 않고 직접 놓는다.
                    Players[0].Play.Add(c);
                    Say($"셋업: 이사 환경 {Josa.QEul(c.Name)} 플레이에 놓습니다. (비밀 카운터 {n}개)");
                }
                W94BoardCards.Add(c);
            }
            // 기록된 카운터가 이미 임계치 이상이면 뒤집는다.
            foreach (Card c in W94BoardCards.ToList()) W94CheckBoardFlip(c);
        }

        /// <summary>A.I.M. 방해 3장을 조우 덱에 섞는다(이미 있으면 중복으로 넣지 않는다).</summary>
        public void W94ShuffleAimInterference()
        {
            bool added = false;
            foreach (string code in new[] { "50184a", "50184b", "50184c" })
            {
                bool exists = EncounterDeck.Any(c => c.Def != null && c.Def.Code == code)
                    || EncounterDiscard.Any(c => c.Def != null && c.Def.Code == code)
                    || SideSchemes.Any(c => c.Def != null && c.Def.Code == code)
                    || Minions.Any(c => c.Def != null && c.Def.Code == code);
                if (exists) continue;
                Card c = NewCard(code);
                c.Zone = Zone.EncounterDeck;
                EncounterDeck.Add(c);
                added = true;
            }
            if (added)
            {
                Shuffle(EncounterDeck);
                Say("캠페인: A.I.M. 방해 3장을 조우 덱에 섞습니다.");
            }
        }

        /// <summary>
        /// 익스퍼트 캠페인 — 기록된 남은 체력으로 시작하고, 이사 환경에 비밀 카운터 1개를
        /// 놓아 REC만큼 치료하는 선택을 반복할 수 있다(탈락자 재합류 포함).
        /// </summary>
        private void W94ApplyExpertCampaignHp(AoSCampaign camp, int order)
        {
            if (camp.ExpertCampaign != true || order <= 1 || camp.PartyHp.Count == 0) return;
            for (int i = 0; i < Players.Count && i < camp.PartyHp.Count; i++)
            {
                PlayerState p = Players[i];
                if (p.Identity == null) continue;
                int baseHp = p.HeroDef != null ? p.HeroDef.Hp : p.Identity.MaxHp;
                int remain = Math.Min(camp.PartyHp[i], baseHp);
                if (remain > 0 && remain < baseHp)
                    p.Identity.Damage = Math.Max(p.Identity.Damage, baseHp - remain);
                else if (remain <= 0)
                    p.Identity.Damage = baseHp;
                if (p.Identity.Damage <= 0) continue;
                int rec = Math.Max(1, p.AlterDef != null ? p.AlterDef.Rec : 3);
                while (p.Identity.Damage > 0 && W94BoardEnvironments().Count > 0 && !GameEnded)
                {
                    var q = new ChoicePrompt
                    {
                        Title = "익스퍼트 캠페인",
                        Message = $"{p.Label}의 남은 체력은 {p.Identity.MaxHp - p.Identity.Damage}/{p.Identity.MaxHp}입니다. " +
                                  $"이사 환경에 비밀 카운터 1개를 놓고 {rec}점 치료할까요?",
                        Cancelable = false, PlayerIndex = p.Index, PlayerLabel = p.Label
                    };
                    q.Add("비밀 카운터 1개를 놓고 치료한다");
                    q.Add(remain <= 0 ? "재합류하지 않는다" : "남은 체력으로 시작한다");
                    if (Choose(q) != 0) break;
                    using (As(p))
                    {
                        Card env = W94PickBoardEnvironment("익스퍼트 캠페인 — 비밀 카운터를 놓을 이사 환경");
                        if (env == null) break;
                        W94PlaceSecretCounters(env, 1, "익스퍼트 캠페인");
                    }
                    p.Defeated = false;
                    Heal(p.Identity, rec);
                    Say($"익스퍼트 캠페인: {Josa.Iga(p.Label)} {rec}점 치료합니다. (남은 체력 {p.Identity.MaxHp - p.Identity.Damage})");
                }
                if (remain <= 0 && p.Identity.Damage >= p.Identity.MaxHp) p.Defeated = true;
            }
        }

        /// <summary>멀리건 뒤 획득한 증거의 셋업 능력을 해결한다(ResolvePlayerSetupAbilities 훅).</summary>
        public void W94ResolveEvidenceSetup()
        {
            if (!_w94EvidenceSetupPending) return;
            _w94EvidenceSetupPending = false;
            if (GameEnded) return;
            foreach (string code in W94GainedEvidence.ToList())
            {
                if (GameEnded) return;
                W94ResolveEvidenceCard(code);
            }
            Ui.Refresh();
        }

        /// <summary>현재 이사 상태를 캠페인 슬롯에 기록한다(승리 기록에서 부른다).</summary>
        private void W94RecordBoardState(AoSCampaign camp)
        {
            foreach (Card c in W94BoardCards)
            {
                if (c == null || c.Def == null) continue;
                string front = c.Def.Code.Substring(0, 5) + "a";
                camp.BoardCounters[front] = Math.Max(0, c.Counters);
                bool flipped = c.Def.Code.EndsWith("b", StringComparison.Ordinal);
                if (flipped && !camp.BoardFlipped.Contains(front)) camp.BoardFlipped.Add(front);
                if (!flipped) camp.BoardFlipped.Remove(front);
            }
        }

        /// <summary>캠페인 승리 기록 — RecordVictory에서 부른다.</summary>
        public void W94RecordCampaignVictory()
        {
            if (!W94InCampaign || Progress == null || Scenario == null) return;
            AoSCampaign camp = Progress.AoSOf(Setup.HeroKey);
            camp.MigrateLegacy(Setup.HeroKey);
            if (PlayerCount > 1) camp.Duo = true;
            int order = Scenario.CampaignOrder;

            W94RecordBoardState(camp);
            camp.AimEnvelope = new List<string>(W94AimEvidence);
            camp.ShieldEnvelope = new List<string>(W94ShieldEvidence);
            camp.GainedEvidence = new List<string>(W94GainedEvidence);

            // 시나리오별 로그 기록.
            if (order == 1) camp.Scenario1Count = Minions.Count + TrueSideSchemes().Count;
            if (order == 2) camp.Scenario2Rescued = W94RescuedCaptivesThisGame;
            if (order == 3)
                camp.AdaptoidEnvironments = AllPlay
                    .Where(c => c.Def != null && c.Def.Kind == CardType.Environment && HasTrait(c, "Adaptoid"))
                    .Select(c => c.Def.Code).Distinct().ToList();
            if (order == 4)
                camp.SurvivingThunderbolts = Minions
                    .Where(m => m.Def != null && HasTrait(m, "Thunderbolt"))
                    .Select(m => m.Def.Code).Distinct().ToList();

            // 비밀 카운터 없는 이사 환경이 있으면 증거 1장 획득(제모 시나리오 제외 — 캠페인 종료).
            if (order < 5 && W94BoardEnvironments().Any(c => c.Counters <= 0))
            {
                if (!camp.EvidenceGainScenarios.Contains(order)) camp.EvidenceGainScenarios.Add(order);
                W94GainEvidence(1, "캠페인 승리");
                camp.ShieldEnvelope = new List<string>(W94ShieldEvidence);
                camp.GainedEvidence = new List<string>(W94GainedEvidence);
            }

            if (camp.ExpertCampaign == true)
            {
                camp.PartyHp = Players.Select(p => p.Identity == null ? 0
                    : Math.Max(0, Math.Min(p.HeroDef != null ? p.HeroDef.Hp : p.Identity.MaxHp,
                        p.Identity.MaxHp - p.Identity.Damage))).ToList();
            }
            if (order > camp.Stage) camp.Stage = order;
            if (order >= 5) camp.Completed = true;
            camp.SyncLegacy(Setup.HeroKey);
            if (camp.Stage > 0)
            {
                AoSCampaign snap = camp.Clone();
                snap.Snapshots = new Dictionary<int, AoSCampaign>();
                camp.Snapshots[camp.Stage] = snap;
            }
            Say(order >= 5
                ? "캠페인 완료! 내통자를 밝혀내고 바론 제모를 쓰러뜨렸습니다."
                : $"캠페인 로그 기록: {order}번째 시나리오 클리어. (획득한 증거 {camp.GainedEvidence.Count}장)");
            SaveProgressQuietly();
        }

        /// <summary>캠페인 패배 처리 — Lose에서 부른다.</summary>
        public void W94OnCampaignDefeat()
        {
            if (!W94InCampaign || Progress == null || Scenario == null) return;
            AoSCampaign camp = Progress.AoSOf(Setup.HeroKey);
            int order = Scenario.CampaignOrder;
            if (order >= 5)
            {
                if (camp.ExpertCampaign == true)
                {
                    camp.Failed = true;
                    Say("익스퍼트 캠페인: 마지막 시나리오에서 패배해 캠페인 패배입니다.");
                }
                else
                {
                    // 일반 캠페인 재도전 — 증거를 새로 준비한다(다음 셋업에서 처리).
                    camp.AimEnvelope.Clear();
                    camp.ShieldEnvelope.Clear();
                    camp.GainedEvidence.Clear();
                    Say("캠페인: 바론 제모 시나리오를 다시 시도할 수 있습니다. 증거는 새로 준비합니다.");
                }
                SaveProgressQuietly();
            }
            // 시나리오 1~4 패배는 벌칙 없이 같은 시나리오 재도전(기록은 승리 때만 남는다).
        }
    }
}
