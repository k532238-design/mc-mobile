using System;
using System.Collections.Generic;
using System.Linq;

namespace MarvelChampionsPC.Engine
{
    /// <summary>
    /// Wave 11 구간 C — Fear No Evil(코드 60) 시나리오 뒷부분 + 캠페인 + 모듈러
    /// (60121~60210, 111면). 미술관 강도·도주·보호비 갈취·래프트 탈옥·
    /// 인쇄를 멈춰라!·킹핀 시나리오, 모듈러 6종(재난·경찰·주행·아울·툼스톤·
    /// 츄리닝 마피아), 캠페인 환경 5종(완료/실패)과 캠페인 동료 타이포이드 메리.
    /// 카드별 효과는 Wave113Cards.cs, 등록은 Cards/Handlers/Wave113Handlers.cs.
    /// 데이터는 tools/wave11_60c_fragment.json 조각으로 병합한다(cards.json 직접 편집 금지 구간).
    /// 앞쪽 [[부하]] 빌런 5종(60065~60120)은 구간 B 담당 — 이 구간은 셋업에서
    /// 선택한 빌런으로 교체하고 그 빌런 세트 조우 카드를 조우 덱에 넣는다.
    ///
    /// ── 공용 파일 훅 호출 지점(중앙 병합 담당) ──
    ///  1. Game.cs 셋업(RunW104ScenarioSetup 옆):            RunW113ScenarioSetup();
    ///  2. Encounter.cs SideSchemeBaseThreat 인당 표 추가:  60173 → 2, 60174 → 3, 60199 → 3, 60204 → 3
    ///     (실물 인쇄 2[per_hero]/3[per_hero]/3[per_hero]/3[per_hero] 이미지 확인.
    ///      60131·60157·60180·60185·60189는 고정 시작 위협 + 방해(60131 1·60180 2·60185 1·60189 2[per_hero])라
    ///      인당 표에 넣지 않는다. 방해 표(SideSchemeHinderPerHero)에도 같은 값 추가.)
    ///  3. Game.cs DealDamage 피해 확정 전(W103DamageImmune 옆):
    ///        if (W113DamageImmune(target)) { Say(...); return 0; }
    ///        if (W113TryDamageRedirect(target, amount, source)) return 0;
    ///     (선두 60129a 위협 제거 대체 · 근육 덩어리 60167/차량 60186~60188 피해 놓기 ·
    ///      스팟 60171 공격자 반사 · 스틸트맨 60172 죽마 카운터 대체 · 접힌 탱크로리 60131 빌런 피해 불가)
    ///  4. 확고/침착 판정(W103IsStalwart/W103IsSteady 옆):
    ///        W113IsStalwart(c)  (영감을 주는 도자기 60123 · 킹핀 1면)
    ///        W113IsSteady(c)    (킹핀 2면)
    ///     경호 판정:             W113MinionHasGuard(minion)  (최종 국면 60162b · 경찰 저지선 60185)
    ///     순찰 판정:             W113MinionHasPatrol(minion) (호위 차량 60130 속도 3/6/9 키워드 포함 —
    ///                             강인함/신속/쇄도는 W113EscortKeyword(minion, "tough"/"quickstrike"/"surge"))
    ///     보복 계산:             retaliate += W113RetaliateBonus(target);  (근육 덩어리 60167)
    ///     암약력/공격력 보정:    sch += W113SchemeBonus(enemy); atk += W113AttackBonus(enemy);
    ///                             (장착물 인쇄 sch/atk는 데이터가 이미 더하면 중복 주의 — 스틸트맨 60172 죽마만)
    ///  5. VillainPhase.cs 적 활성화 개시(방어 창 전):
    ///        if (W113TryCopSchemeRedirect(attacker)) { 빌런 공격으로 대체; }
    ///        int w113Atk = W113BeforeEnemyAttack(attacker); // 다이아몬드백 피해1·프록시마 선택·아울/미스터 피시 관통 등
    ///        atk += w113Atk;  관통/원거리/압살: W113AttackPiercing(attacker)·W113AttackRanged(attacker)·W113AttackOverkill(attacker)
    ///     적 암약 개시:          W113BeforeEnemySchemes(enemy);
    ///     적 공격 종료 뒤(W103AfterEnemyAttack 옆):   W113AfterEnemyAttack(attacker);
    ///     적 암약 종료 뒤:       W113AfterEnemySchemes(enemy);
    ///     (맨불 초과 피해 위협 · 드랭 탄막 · 미스테리오 배반 뒷면 · 마스터 키 하수인 뒷면 ·
    ///      이반/클라운 가속·부스트 · 얼음처럼 차가운/대리석처럼 단단한 후속)
    ///  6. VillainPhase.cs 빌런 단계 시작:              W113VillainPhaseBegin();   // 대중의 지지 뒤집기
    ///     빌런 단계 1단계 위협:  esc X는 V311EscalationX에 60121b → W113EscalationX() 연결.
    ///     라운드 종료:           W113EndOfRound();        // 도주 속도 카운터·선두 복귀
    ///     단계 종료:             W113EndOfPhase();
    ///  7. 방어되지 않은 공격 뒤(Wave2AfterUndefendedAttack 옆):
    ///                             W113AfterUndefendedAttack(attacker);
    ///     (미술관 강도 미술품 회수 · 인쇄를 멈춰라! 위협/체력 카운터 선택)
    ///  8. 하수인 격파 확정 뒤(DefeatMinion 안, 격파 반응 자리):
    ///                             W113AfterMinionDefeated(minion);
    ///     (래프트 탈옥 위협 제거 · 대중의 지지 지지 카운터 · 경찰/부패 경찰 격파 효과 ·
    ///      츄리닝 끼우기/섞기) — 단, 츄리닝 60202/60203은 핸들러(MinionDefeat)도 등록돼 있어
    ///      둘 중 한 자리만 연결한다(핸들러 우선, 이 훅은 래프트/대중의 지지/경찰용).
    ///     동료가 플레이를 떠날 때: W113AfterAllyLeavesPlay(ally);  // 가게 주인 위협 4
    ///     캐릭터가 플레이에 들어온 뒤: W113AfterCharacterEntersPlay(card); // 빨래널기
    ///     장착물/업그레이드가 들어온 뒤: W113AfterAttachmentOrUpgradeEntersPlay(card); // 전당포 대결
    ///     초과 피해 확정 지점:   W113ExcessDamageDealt(target, excess); // 도자기 가게의 황소·맨불
    ///     격파 확정 지점:        W113AfterCharacterDefeated(defeater, defeated); // 피자 한 조각
    ///  9. Encounter.cs 조우 카드 공개 해결 시작:        W113OnEncounterRevealed(card, Active);
    ///     (츄리닝 마피아 끼운 하수인 공개 · 캠페인 동료 메리 뒤집기)
    ///     의무 해결(W103 옆):    if (W113ResolveObligation(c)) { Ui.Refresh(); return; }
    ///     PlayerActions.cs ActivateCardCore(W103CardAction 옆):
    ///        if (W113CardAction(c)) { Ui.Refresh(); return; }
    ///     발동 가능 판정:        W113IsActivatable(c)
    ///     형태 변경 차단:        W113CannotChangeForm()  (투옥됨 60150 · 베어 허그 60164)
    ///     기본 공격/저지 개시 전: if (W113TryBearHug(Identity)) { 그 사용 취소; return; }
    ///     투옥됨 저지/공격 차단:  W113CannotThwartOrAttack()
    /// 10. 비용 계산(ComputeCost): cost += W113CostDelta(def);  // 전당포 대결 첫 업그레이드 -1
    ///     준비 처리:             W113SupportCannotReady(card)  // 단독 인터뷰 60157
    ///     위협 제거 차단(RemoveThreat 진입): W113ThreatRemovalBlocked(scheme) // 교통 체증은 아래 11
    /// 11. PlaceThreat/RemoveThreat 진입: 교통 체증(60189) 차량 장착 캐릭터의 위협 이동 대체 —
    ///        scheme = W113TrafficJamRedirect(scheme, sourceCharacter)  // 출처 캐릭터를 아는 자리에서만
    ///     (출처를 모르는 자리는 근사로 그대로 둔다.)
    /// 12. VillainPhase.cs PreDamageBoostCodes에 ★부스트 코드 추가 + switch에
    ///        Cards.CardSystem.TryBoost(this, boost, false);
    ///     대상: 60126 60140 60141 60149 60150 60158 60165 60166 60168 60170 60175 60176
    ///           60181 60183 60193 60198 (전부 피해/위협 계산 전 해결이 맞는 카드)
    /// 13. Wave2.cs PutEnvironment 환경 버리기 루프 조건에
    ///        &amp;&amp; !W113IsProtectedEnv(other) 추가
    ///     (캠페인 환경·재난·데일리 뷰글·대중의 지지는 서로 밀어내지 않는다.)
    /// 14. Game.cs VillainDefeated 맨 앞:
    ///        if (W113VillainDefeatIntercept()) return;
    ///     (선택한 [[부하]] 단계 진행/승리 · 킹핀 1면은 피해 불가라 도달하지 않음)
    ///     CurrentVillainStages(V192Kang.cs) 맨 앞:
    ///        var w113 = W113CurrentVillainStages(); if (w113 != null) return w113;
    /// 15. 캠페인: Progress.cs IsCampaignScenarioOpen/CampaignExpert/SetCampaignExpert/
    ///     CampaignStageFor/IsCampaignCompleted/IsCampaignDuo 분기에
    ///     FneCampaignKey("fne") → Fne* 메서드 연결(W83/W94 패턴). 저장/읽기(Progress.cs
    ///     Write/Read)에 FneCampaigns 직렬화 추가(필드는 아래 클래스 참조).
    ///     Game.cs RecordVictory(W94RecordCampaignVictory 옆): W113RecordCampaignVictory();
    ///     Game.cs Lose(W94OnCampaignDefeat 옆):              W113OnCampaignDefeat();
    ///     Core.cs PackOwner "60"→"fne" · Ui/Menu.cs PackNameKo "fne" ·
    ///     TraitNameKo: Art→미술품, Prisoner→수감자, Daily Bugle→데일리 뷰글, Disaster→재난,
    ///     Completed→완료, Failed→실패, Tracksuit→츄리닝, Underling→부하, Police→경찰,
    ///     Vehicle→차량, Thief→도둑, Deceived→속은, Low→낮음, High→높음, Martial Artist→무술가
    /// 16. 해금 사슬(제안): protection_racket이 웨이브10 마지막 시나리오 뒤에 열리고,
    ///     이후 raft_breakout → art_museum_heist → the_getaway → stop_the_presses → kingpin.
    ///     원작 캠페인은 5개 시나리오 순서 자유 + 진행 마크 3개면 실패라, 선형 해금은 근사다.
    ///     조각에는 unlockAfter를 이 순서로 넣어 뒀고 첫 시나리오 unlockAfter는 비워 뒀다
    ///     (중앙 병합에서 웨이브10 마지막 키로 연결).
    /// </summary>
    public sealed class FneCampaign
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
        /// <summary>시나리오 키 → "completed"/"failed" (해결된 5개 시나리오).</summary>
        public Dictionary<string, string> Results { get; set; } =
            new Dictionary<string, string>(StringComparer.Ordinal);
        /// <summary>시나리오 키 → 진행 마크(체크) 수. 3개면 실패.</summary>
        public Dictionary<string, int> ProgressMarks { get; set; } =
            new Dictionary<string, int>(StringComparer.Ordinal);
        /// <summary>
        /// 웨이브11 외부감사 §2-3 — 캠페인 첫 시나리오 전 진행(원작 Campaign Setup 1~3단계)을
        /// 이미 했는가. 첫 셋업에서 한 번만 진행하고, 재시작·다른 첫 시나리오 선택 때
        /// 중복 진행하지 않게 세이브에 남긴다. 이후 진행은 게임 종료 기록 시점에 한다.
        /// </summary>
        public bool InitialProgressionDone { get; set; }
        /// <summary>시나리오 키 → 그 시나리오에 배정된 [[부하]] 빌런 키.</summary>
        public Dictionary<string, string> VillainByScenario { get; set; } =
            new Dictionary<string, string>(StringComparer.Ordinal);
        /// <summary>신뢰 구축됨(메리 동료 사용 가능).</summary>
        public bool TrustEstablished { get; set; }
        /// <summary>메리 격파됨(동료 사용 불가).</summary>
        public bool MaryDefeated { get; set; }
        /// <summary>캠페인에서 제거된 고유 동료/서포트 제목.</summary>
        public List<string> RemovedTitles { get; set; } = new List<string>();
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
        public Dictionary<int, FneCampaign> Snapshots { get; set; } = new Dictionary<int, FneCampaign>();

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

        public void MigrateLegacy(string ownerKey)
        {
            if (string.IsNullOrEmpty(ownerKey)) return;
            if (PlayerDeckCards.Count == 0 && DeckCards.Count > 0)
                PlayerDeckCards[ownerKey] = new List<string>(DeckCards);
            if (PlayerAllies.Count == 0 && CampaignAllies.Count > 0)
                PlayerAllies[ownerKey] = new List<string>(CampaignAllies);
        }

        public void SyncLegacy(string ownerKey)
        {
            if (string.IsNullOrEmpty(ownerKey)) return;
            if (PlayerDeckCards.TryGetValue(ownerKey, out List<string> d) && d != null)
                DeckCards = new List<string>(d);
            if (PlayerAllies.TryGetValue(ownerKey, out List<string> a) && a != null)
                CampaignAllies = new List<string>(a);
        }

        public FneCampaign Clone()
        {
            var c = new FneCampaign
            {
                Stage = Stage, Completed = Completed, Failed = Failed,
                ExpertCampaign = ExpertCampaign, VillainExpert = VillainExpert, Duo = Duo,
                PartyHp = new List<int>(PartyHp),
                TrustEstablished = TrustEstablished, MaryDefeated = MaryDefeated,
                InitialProgressionDone = InitialProgressionDone,
                RemovedTitles = new List<string>(RemovedTitles),
                DeckCards = new List<string>(DeckCards),
                CampaignAllies = new List<string>(CampaignAllies),
            };
            foreach (var kv in Results) c.Results[kv.Key] = kv.Value;
            foreach (var kv in ProgressMarks) c.ProgressMarks[kv.Key] = kv.Value;
            foreach (var kv in VillainByScenario) c.VillainByScenario[kv.Key] = kv.Value;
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
        /// <summary>영웅 키 → Fear No Evil 캠페인.</summary>
        public Dictionary<string, FneCampaign> FneCampaigns { get; set; } =
            new Dictionary<string, FneCampaign>(StringComparer.Ordinal);
    }

    public sealed partial class Progress
    {
        public const string FneCampaignKey = "fne";

        public static readonly string[] FneScenarioKeys =
            { "protection_racket", "raft_breakout", "art_museum_heist",
              "the_getaway", "stop_the_presses", "kingpin" };

        /// <summary>교체 가능한 5개 시나리오(킹핀 제외).</summary>
        public static readonly string[] FneInterchangeableKeys =
            { "protection_racket", "raft_breakout", "art_museum_heist",
              "the_getaway", "stop_the_presses" };

        public FneCampaign FneOf(string heroKey)
        {
            if (string.IsNullOrEmpty(heroKey)) heroKey = "";
            if (!Data.FneCampaigns.TryGetValue(heroKey, out FneCampaign c) || c == null)
            {
                c = new FneCampaign();
                Data.FneCampaigns[heroKey] = c;
            }
            return c;
        }

        public FneCampaign FindFne(string heroKey)
        {
            if (string.IsNullOrEmpty(heroKey)) return null;
            return Data.FneCampaigns.TryGetValue(heroKey, out FneCampaign c) ? c : null;
        }

        public int FneStageOf(string heroKey)
        {
            FneCampaign c = FindFne(heroKey);
            return c != null ? c.Stage : 0;
        }

        /// <summary>
        /// 이 영웅이 그 캠페인 시나리오를 시작할 수 있는가.
        /// 원작은 5개 시나리오 순서 자유라, 해결되지 않은 시나리오는 모두 열리고
        /// 킹핀은 5개가 모두 해결된 뒤에만 열린다.
        /// </summary>
        public bool IsFneScenarioOpen(string heroKey, ScenarioInfo s)
        {
            if (s == null) return false;
            if (!CampaignVisible(s)) return false;
            FneCampaign c = FindFne(heroKey);
            if (c != null && c.Completed) return false;
            if (s.Key == "kingpin")
                return c != null && FneInterchangeableKeys.All(k => c.Results.ContainsKey(k));
            return c == null || !c.Results.ContainsKey(s.Key);
        }

        public bool IsFneCampaignCompleted(string heroKey)
        {
            FneCampaign c = FindFne(heroKey);
            return c != null && c.Completed;
        }

        public bool IsFneCampaignFailed(string heroKey)
        {
            FneCampaign c = FindFne(heroKey);
            return c != null && c.Failed;
        }

        /// <summary>초기화 — target 단계부터 다시 할 수 있게 되돌린다(W83 패턴).</summary>
        public bool FneRollback(string heroKey, int target)
        {
            FneCampaign c = FindFne(heroKey);
            if (c == null) return false;
            int stage = Math.Max(0, Math.Min(c.Stage, target - 1));
            if (stage > 0 && c.Snapshots.TryGetValue(stage, out FneCampaign snap) && snap != null)
            {
                var keepSnaps = new Dictionary<int, FneCampaign>();
                foreach (var kv in c.Snapshots)
                    if (kv.Key <= stage && kv.Value != null) keepSnaps[kv.Key] = kv.Value.Clone();
                FneCampaign restored = snap.Clone();
                restored.Snapshots = keepSnaps;
                restored.Stage = stage;
                restored.Completed = false;
                restored.Failed = false;
                Data.FneCampaigns[heroKey] = restored;
                return true;
            }
            if (stage == 0)
            {
                bool? expert = target <= 1 ? null : c.ExpertCampaign;
                bool? villainExpert = target <= 1 ? null : c.VillainExpert;
                Data.FneCampaigns[heroKey] = new FneCampaign { ExpertCampaign = expert, VillainExpert = villainExpert };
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
        // ────────────────────────────────────────── 식별

        public bool IsW113Scenario => Scenario != null && Scenario.Pack == "fne";
        public bool IsW113KingpinScenario => Scenario != null && Scenario.Key == "kingpin";
        public bool IsW113ProtectionScenario => Scenario != null && Scenario.Key == "protection_racket";
        public bool W113Expert => Setup != null && Setup.Difficulty == Difficulty.Expert;

        public static bool W113Code(Card c, string code) =>
            c != null && c.Def != null && c.Def.Code == code;

        /// <summary>
        /// 따로 빼 둔 카드 중 해당 플레이어의 네메시스 세트 카드만.
        /// SetAside는 네메시스 세트와 과업 덱·닌자 덱·동상 등이 함께 쓰는 공용
        /// 보관소라, "네메시스 세트에서 무작위" 효과(온갖 술수 60175)가 전체에서
        /// 뽑으면 과업·닌자 카드를 가져가 덱 목록과 중복된다(강화 봇 구간 C).
        /// </summary>
        public List<Card> W113NemesisSetAside(PlayerState player)
        {
            if (player == null || player.HeroDeck == null) return new List<Card>();
            var codes = new HashSet<string>(CardDatabase.NemesisSet(player.HeroDeck.Key));
            if (codes.Count == 0) return new List<Card>();
            return SetAside.Where(c => c != null && c.Def != null && codes.Contains(c.Def.Code)).ToList();
        }

        public static bool W113IsKingpin(Card c) =>
            c != null && c.Def != null &&
            (c.Def.Code == "60159a" || c.Def.Code == "60159b" ||
             c.Def.Code == "60160a" || c.Def.Code == "60160b");

        /// <summary>킹핀 1면(뒤에서 조종)인가 — 피해 불가·업그레이드 장착 불가·공격 대신 암약.</summary>
        public static bool W113KingpinSide1(Card c) =>
            c != null && c.Def != null && (c.Def.Code == "60159a" || c.Def.Code == "60160a");

        /// <summary>[[부하]] 빌런 키 → (한글명, 일반 단계, 전문가 단계, 조우 세트 코드+수량).</summary>
        public static readonly Dictionary<string, string[]> W113UnderlingStages =
            new Dictionary<string, string[]>
            {
                { "hammerhead", new[] { "60086", "60087", "60087", "60088" } },
                { "bullseye",   new[] { "60065", "60066", "60066", "60067" } },
                { "electro",    new[] { "60076", "60077", "60077", "60078" } },
                { "purple_man", new[] { "60097", "60098", "60098", "60099" } },
                { "typhoid_mary", new[] { "60110a", "60111a" } }, // A/B 뒤집기 — 구간 B 담당
            };

        public static readonly string[] W113UnderlingKeys =
            { "hammerhead", "bullseye", "electro", "purple_man", "typhoid_mary" };

        public static string W113UnderlingKo(string key)
        {
            switch (key)
            {
                case "hammerhead": return "해머헤드";
                case "bullseye": return "불스아이";
                case "electro": return "일렉트로";
                case "purple_man": return "퍼플맨";
                case "typhoid_mary": return "타이포이드 메리";
                default: return key;
            }
        }

        /// <summary>빌런 세트 조우 카드(코드, 수량) — 셋업에서 조우 덱에 넣는다.</summary>
        public static List<KeyValuePair<string, int>> W113UnderlingEncounter(string key)
        {
            var list = new List<KeyValuePair<string, int>>();
            void Add(string code, int n) => list.Add(new KeyValuePair<string, int>(code, n));
            switch (key)
            {
                case "bullseye":
                    Add("60068a", 1); Add("60069", 1); Add("60070", 1); Add("60071", 3);
                    Add("60072", 1); Add("60073", 1); Add("60074", 1); Add("60075", 2);
                    break;
                case "electro":
                    Add("60079", 1); Add("60080", 1); Add("60081", 1); Add("60082", 2);
                    Add("60083", 2); Add("60084", 2); Add("60085", 2);
                    break;
                case "hammerhead":
                    Add("60089", 1); Add("60090", 1); Add("60091", 1); Add("60092", 2);
                    Add("60093", 2); Add("60094", 1); Add("60095", 1); Add("60096", 2);
                    break;
                case "purple_man":
                    Add("60100", 1); Add("60101", 2); Add("60102", 1); Add("60103", 1);
                    Add("60104", 1); Add("60105", 1); Add("60106", 1); Add("60107", 1);
                    Add("60108", 1); Add("60109", 2);
                    break;
                case "typhoid_mary":
                    Add("60114", 1); Add("60115", 2); Add("60116", 1); Add("60117", 1);
                    Add("60118", 2); Add("60119", 1); Add("60120", 3);
                    break;
            }
            return list;
        }

        // ────────────────────────────────────────── 상태

        /// <summary>이번 판 선택한 [[부하]] 빌런 키(킹핀 시나리오에서는 빈 문자열).</summary>
        public string W113UnderlingKey = "";

        /// <summary>보호비 갈취 — 플레이어별 메인 음모(플레이어 순서, 1인에서는 1장).</summary>
        public readonly List<Card> W113ProtectionSchemes = new List<Card>();

        /// <summary>보호비 갈취 — 따로 빼 둔 메인 음모(재판지 변경 대상).</summary>
        public readonly List<Card> W113SetAsideSchemes = new List<Card>();

        /// <summary>보데가에서의 전투(60134b) 단계당 1회 사용 기록(일반 모드).</summary>
        public readonly HashSet<Card> W113BodegaUsedThisPhase = new HashSet<Card>();

        /// <summary>전당포 대결(60137b) — 이번 라운드 첫 업그레이드 비용 감소 사용 여부.</summary>
        public bool W113PawnDiscountUsedThisRound;

        /// <summary>이번 공격에서 맨불이 준 초과 피해(공격 종료 뒤 위협 배치용).</summary>
        public int W113ManBullExcessThisAttack = -1;

        // 구간62 E12 — 맨불(60140) 본체·★부스트 공용 초과 피해 기록.
        // ★부스트는 활성화하는 적이 맨불이 아니어도 발동하므로 공격자 무관하게
        // 이번 적 공격의 초과 피해를 공격자와 함께 기록한다(-1 = 없음).
        public int W113AttackExcessThisAttack = -1;
        public Card W113AttackExcessAttacker;

        /// <summary>적 공격 시작 — 이전 공격의 초과 피해 기록을 비운다.</summary>
        public void W113BeginAttackExcessRecord()
        {
            W113AttackExcessThisAttack = -1;
            W113AttackExcessAttacker = null;
            W113ManBullExcessThisAttack = -1;
        }

        /// <summary>이번 적 공격이 준 초과 피해를 누적 기록한다(맨불 본체·★부스트용).</summary>
        public void W113RecordAttackExcess(Card attacker, int excess)
        {
            if (attacker == null || excess <= 0) return;
            if (W113AttackExcessAttacker != attacker)
            {
                W113AttackExcessAttacker = attacker;
                W113AttackExcessThisAttack = 0;
            }
            W113AttackExcessThisAttack += excess;
            if (attacker.Def != null && attacker.Def.Code == "60140")
                W113ManBullExcessThisAttack = W113AttackExcessThisAttack;
        }

        /// <summary>이번 활성화에서 아울/미스터 피시/급강하가 부여한 키워드.</summary>
        public bool W113ActivationPiercing;
        public bool W113ActivationRanged;
        public bool W113ActivationOverkill;
        public int W113ActivationAtkBonus;
        public int W113ActivationSchBonus;

        /// <summary>캠페인 환경 카드(플레이 중).</summary>
        public readonly List<Card> W113CampaignEnvs = new List<Card>();
        // 구간63 A5 — "멀리건 해결 뒤" 캠페인 환경 탐색(60206a·60207a·60208a) 연기 큐.
        public readonly List<Card> W113DeferredCampaignSearch = new List<Card>();
        // 시나리오 구성 전수조사 구간13 — 미술관 강도 캠페인 진행 마크 위협은
        // 셋업 중에 바로 놓으면 뒤이어 도는 V36PlaceMainSchemeStartThreat가
        // 시작 위협(1[per_hero])으로 덮어써 사라진다. 시작 위협 뒤에 놓도록 지연한다.
        private int _w113PendingCampaignThreat;

        /// <summary>이번 판이 캠페인 모드인가(캠페인 기록이 있거나 5개 시나리오 중 하나).</summary>
        public bool W113InCampaign =>
            IsW113Scenario && Scenario.CampaignKey == Progress.FneCampaignKey &&
            (W113Camp != null || !IsW113KingpinScenario);

        public FneCampaign W113Camp =>
            Progress != null && Setup != null ? Progress.FindFne(Setup.HeroKey) : null;

        // ────────────────────────────────────────── 공용 헬퍼

        public bool W113Ask(string title, string message, string previewCode, string yesLabel)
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
        public Card W113FindEncounter(Func<Card, bool> pred)
        {
            Card c = EncounterDeck.FirstOrDefault(x => x != null && x.Def != null && pred(x));
            if (c != null) { EncounterDeck.Remove(c); return c; }
            c = EncounterDiscard.FirstOrDefault(x => x != null && x.Def != null && pred(x));
            if (c != null) { EncounterDiscard.Remove(c); return c; }
            return null;
        }

        /// <summary>찾은 조우 카드를 Active 플레이어에게 공개한다.</summary>
        public void W113RevealFound(Card c, string source)
        {
            if (c == null) return;
            Say($"{source}: {Josa.QEul(c.Name)} 찾아 공개합니다.");
            c.Zone = Zone.EncounterDeck;
            EncounterDeck.Insert(0, c);
            RevealEncounterCard(source, Active);
        }

        /// <summary>뒷면 조우 카드로 나눠준다.</summary>
        public void W113GiveFacedown(Card c, PlayerState p, string source)
        {
            if (c == null || p == null) return;
            ResetCard(c);
            c.Zone = Zone.SetAside;
            c.FaceDown = true;
            W97DealFacedownEncounter(p, c);
            Say($"{source}: {Josa.QEul(c.Name)} {p.Label}에게 뒷면 조우 카드로 나눠줍니다.");
            Ui.Refresh();
        }

        /// <summary>적에게 뒷면 부스트 카드 1장(조우 덱 맨 위).</summary>
        public void W113GiveFacedownBoost(Card enemy, string source)
        {
            if (enemy == null) return;
            if (W113TryPublicSupportReplace(enemy)) return;   // Wave 11 중앙 검수 — 대중의 지지(60163b) 대체
            Card top = TopEncounter();
            if (top == null)
            {
                Say($"{source}: 조우 덱이 비어 뒷면 부스트 카드를 줄 수 없습니다.");
                return;
            }
            EncounterDeck.Remove(top);
            top.FaceDown = true;
            top.Zone = Zone.SetAside;
            enemy.FacedownBoosts.Add(top);
            Say($"{source}: '{enemy.Name}'에게 뒷면 부스트 카드 1장을 줍니다. (뒷면 부스트 {enemy.FacedownBoosts.Count}장)");
            Ui.Refresh();
        }

        /// <summary>환경 카드를 밀어내지 않고 플레이에 놓는다(캠페인·재난·데일리 뷰글·대중의 지지).</summary>
        public Card W113PutEnvironment(Card c, string source)
        {
            if (c == null) return null;
            foreach (PlayerState p in Players) p.Play.Remove(c);
            c.Zone = Zone.Play;
            c.Owner = Players.Count > 0 ? Players[0] : Active;
            InitEntryCounters(c);
            if (!Play.Contains(c)) Play.Add(c);
            Say($"{source}: 환경 카드 {Josa.QIga(c.Name)} 플레이에 들어옵니다.");
            Ui.Refresh();
            return c;
        }

        /// <summary>PutEnvironment가 밀어내면 안 되는 환경인가(중앙 훅용).</summary>
        public bool W113IsProtectedEnv(Card c)
        {
            if (c == null || c.Def == null || c.Def.Kind != CardType.Environment) return false;
            string code = c.Def.Code;
            // 구간62 E16 — 불안정한 정신(60112)은 승리 조건 환경이라 다른
            // 환경(재난 등)이 공개돼도 밀려나면 안 된다.
            return code == "60112" || code.StartsWith("6020") || code == "60152" ||
                   code == "60163a" || code == "60163b" ||
                   code == "60177" || code == "60178" || code == "60179" ||
                   HasTrait(c, "Completed") || HasTrait(c, "Failed") || HasTrait(c, "Disaster");
        }

        /// <summary>플레이 중인 환경 중 코드가 맞는 것.</summary>
        public Card W113EnvInPlay(string code) =>
            AllPlay.FirstOrDefault(c => W113Code(c, code));

        /// <summary>장착물을 호스트에게 붙인다(기존 호스트에서 떼어 옮긴다).</summary>
        public void W113AttachTo(Card attachment, Card host, string source)
        {
            if (attachment == null || host == null) return;
            if (attachment.Host != null) attachment.Host.Attachments.Remove(attachment);
            foreach (PlayerState p in Players) p.Play.Remove(attachment);
            attachment.Zone = Zone.Play;
            attachment.Host = host;
            attachment.Owner = Active;
            if (!host.Attachments.Contains(attachment)) host.Attachments.Add(attachment);
            Say($"{source}: {Josa.QIga(attachment.Name)} '{host.Name}'에게 장착됩니다.");
            Ui.Refresh();
        }

        /// <summary>장착물 버리기 공통 — 호스트에서 떼고 조우 버린 더미로.</summary>
        public void W113DiscardAttachment(Card c, string source)
        {
            if (c == null) return;
            if (c.Host != null) c.Host.Attachments.Remove(c);
            c.Host = null;
            ResetCard(c);
            ToEncounterDiscard(c);
            Say($"{source}: {Josa.QEul(c.Name)} 버립니다.");
            Ui.Refresh();
        }

        /// <summary>Active 플레이어가 조종하는 캐릭터(아이덴티티+동료).</summary>
        public List<Card> W113ControlledCharacters()
        {
            var list = new List<Card>();
            if (Identity != null) list.Add(Identity);
            list.AddRange(Play.Where(c => c.Def != null && c.Def.Kind == CardType.Ally));
            return list;
        }

        /// <summary>모든 플레이어의 아이덴티티+동료.</summary>
        public List<Card> W113AllFriendlyCharacters()
        {
            var list = new List<Card>();
            foreach (PlayerState p in Players)
            {
                if (p.Identity != null) list.Add(p.Identity);
                list.AddRange(p.Play.Where(c => c.Def != null && c.Def.Kind == CardType.Ally));
            }
            return list;
        }

        /// <summary>캐릭터가 속한 플레이 영역의 주인.</summary>
        public PlayerState W113PlayAreaOwner(Card c)
        {
            if (c == null) return null;
            foreach (PlayerState p in Players)
                if (p.Identity == c || p.Play.Contains(c)) return p;
            // 구간62 E10·E11 — 하수인은 교전 중인 플레이어의 플레이 영역에 있다
            // (Owner가 없어 빨래널기·피자 한 조각이 하수인에게 발동하지 않던 문제).
            if (Minions.Contains(c) && c.EngagedWith != null) return c.EngagedWith;
            if (c.Host != null)
            {
                PlayerState hostOwner = W113PlayAreaOwner(c.Host);
                if (hostOwner != null) return hostOwner;
            }
            return c.Owner;
        }

        /// <summary>구간62 E1 — 이 카드가 보호비 갈취의 플레이어별 메인 음모인가.
        /// 위협의 정본은 각 음모 카드의 Threat이고 Game.Threat는 첫 음모의 거울이다.</summary>
        public bool W113IsProtectionScheme(Card s) =>
            IsW113ProtectionScenario && s != null && W113ProtectionSchemes.Contains(s);

        /// <summary>보호비 갈취 메인 음모의 완료 임계치(인쇄 위협 10).</summary>
        public static int W113ProtectionThreatCap(Card s) =>
            s != null && s.Def != null && s.Def.Threat > 0 ? s.Def.Threat : 10;

        /// <summary>그 플레이어의 메인 음모(보호비 갈취에서는 자기 음모, 그 외 공용 메인 음모).</summary>
        public Card W113MainSchemeFor(PlayerState p)
        {
            if (IsW113ProtectionScenario && p != null &&
                p.Index >= 0 && p.Index < W113ProtectionSchemes.Count)
                return W113ProtectionSchemes[p.Index];
            return MainScheme;
        }

        /// <summary>메인 음모에 위협을 놓는다(보호비 갈취 2인에서는 각 음모에 — 빌런/환경 출처).</summary>
        public void W113PlaceThreatOnMain(int amount, string source, PlayerState only = null)
        {
            if (amount <= 0) return;
            if (IsW113ProtectionScenario && only == null && W113ProtectionSchemes.Count > 1)
            {
                foreach (Card s in W113ProtectionSchemes.ToList())
                    PlaceThreat(s, amount, source);
                W113SyncProtectionThreat();
                return;
            }
            Card scheme = W113MainSchemeFor(only ?? Active);
            if (scheme != null) PlaceThreat(scheme, amount, source);
            W113SyncProtectionThreat();
        }

        /// <summary>보호비 갈취 — 엔진 공용 Threat를 첫 음모 위협과 맞추고 완료를 판정한다.</summary>
        public void W113SyncProtectionThreat()
        {
            if (!IsW113ProtectionScenario) return;
            if (W113ProtectionSchemes.Count > 0)
                Threat = W113ProtectionSchemes[0].Threat;
            foreach (Card s in W113ProtectionSchemes)
            {
                if (!GameEnded && s.Threat >= W113ProtectionThreatCap(s))
                {
                    ConfirmSchemeCompletion(s, "메인 음모 완성!");
                    Lose($"메인 음모 {Josa.QIga(s.Name)} 완료됐습니다.");
                    return;
                }
            }
        }

        // ────────────────────────────────────────── 셋업

        public void RunW113ScenarioSetup()
        {
            if (Scenario == null || GameEnded || !IsW113Scenario) return;
            W113UnderlingKey = "";
            W113ProtectionSchemes.Clear();
            W113SetAsideSchemes.Clear();
            W113BodegaUsedThisPhase.Clear();
            W113CampaignEnvs.Clear();
            W113DeferredCampaignSearch.Clear();
            _w113PendingCampaignThreat = 0;
            W113PawnDiscountUsedThisRound = false;
            W113ManBullExcessThisAttack = -1;
            W113ClearActivationBonuses();

            if (!IsW113KingpinScenario)
                W113ChooseUnderlingVillain();
            else
            {
                W113KingpinSetup();
                // 메인 음모 1B 공개 효과 — 대중의 지지(60163a) 배치(핸들러는 단계 진행 때만 불린다).
                W113MainSchemeRevealed(MainScheme);
            }

            // 시나리오별 셋업
            switch (Scenario.Key)
            {
                case "art_museum_heist": W113ArtMuseumSetup(); break;
                case "the_getaway": W113GetawaySetup(); break;
                case "protection_racket": W113ProtectionSetup(); break;
                case "raft_breakout": W113RaftSetup(); break;
                case "stop_the_presses": W113StopPressesSetup(); break;
            }

            // 캠페인 환경(완료/실패)·메리 동료·진행 마크 셋업 효과
            if (W113InCampaign) W113CampaignSetup();
            Ui.Refresh();
        }

        /// <summary>선택한 [[부하]] 빌런으로 교체하고 그 세트 조우 카드를 섞어 넣는다.</summary>
        public void W113ChooseUnderlingVillain()
        {
            string chosen = null;
            FneCampaign camp = W113Camp;
            if (camp != null && camp.VillainByScenario.TryGetValue(Scenario.Key, out string recorded) &&
                W113UnderlingStages.ContainsKey(recorded))
                chosen = recorded;
            if (chosen == null)
            {
                var used = camp != null
                    ? new HashSet<string>(camp.VillainByScenario.Values)
                    : new HashSet<string>();
                var options = W113UnderlingKeys.Where(k => !used.Contains(k)).ToList();
                if (options.Count == 0) options = W113UnderlingKeys.ToList();
                if (options.Count == 1) chosen = options[0];
                else
                {
                    var p = new ChoicePrompt
                    {
                        Title = "부하 빌런 선택",
                        Message = "이 시나리오에서 상대할 [[부하]] 빌런을 고르세요.",
                        PreviewCode = MainScheme != null && MainScheme.Def != null ? MainScheme.Def.Code : null,
                        CancelLabel = W113UnderlingKo(options[0]) + " (추천 순서)",
                        PlayerIndex = ActiveIndex,
                    };
                    foreach (string k in options) p.Add(W113UnderlingKo(k));
                    int pick = Choose(p);
                    chosen = pick >= 0 && pick < options.Count ? options[pick] : options[0];
                }
                if (camp != null) camp.VillainByScenario[Scenario.Key] = chosen;
            }
            W113UnderlingKey = chosen;
            Say($"선택한 부하 빌런: {W113UnderlingKo(chosen)}");

            // 빌런 교체(타이포이드 메리는 A/B 뒤집기라 구간 B 셋업이 최종 확정한다)
            List<string> stages = W113CurrentVillainStages();
            if (stages != null && stages.Count > 0 && CardDatabase.All.ContainsKey(stages[0]))
            {
                Card villain = NewCard(stages[0]);
                villain.Zone = Zone.Play;
                villain.MaxHp = villain.Def.Hp * PlayerCount;
                if (villain.Def.ToughOnEntry) villain.Status |= Status.Tough;
                Villain = villain;
                VillainStage = 0;
                Say($"{villain.Name} HP {villain.MaxHp}로 시작합니다.");
            }

            // 빌런 세트 조우 카드를 조우 덱에 섞어 넣는다
            int added = 0;
            foreach (var kv in W113UnderlingEncounter(chosen))
            {
                if (!CardDatabase.All.ContainsKey(kv.Key)) continue;
                for (int i = 0; i < kv.Value; i++)
                {
                    Card c = NewCard(kv.Key);
                    c.Zone = Zone.EncounterDeck;
                    EncounterDeck.Add(c);
                    added++;
                }
            }
            if (added > 0) Shuffle(EncounterDeck);
        }

        /// <summary>현재 빌런 단계 목록(중앙 훅 CurrentVillainStages용). 해당 없으면 null.</summary>
        public List<string> W113CurrentVillainStages()
        {
            if (!IsW113Scenario || IsW113KingpinScenario) return null;
            if (string.IsNullOrEmpty(W113UnderlingKey) ||
                !W113UnderlingStages.TryGetValue(W113UnderlingKey, out string[] stages))
                return null;
            if (W113UnderlingKey == "typhoid_mary")
                return new List<string> { W113Expert ? stages[1] : stages[0] };
            return W113Expert
                ? new List<string> { stages[2], stages[3] }
                : new List<string> { stages[0], stages[1] };
        }

        /// <summary>빌런 격파 인터셉트 — 선택한 [[부하]] 단계 진행/승리.</summary>
        public bool W113VillainDefeatIntercept()
        {
            if (!IsW113Scenario || Villain == null) return false;
            if (IsW113KingpinScenario)
            {
                // 킹핀 2면 격파 = 승리. 1면은 피해를 받지 않아 여기 도달하지 않는다.
                if (W113KingpinSide1(Villain)) return true;
                Win("킹핀을 쓰러뜨렸습니다!");
                return true;
            }
            List<string> stages = W113CurrentVillainStages();
            if (stages == null || stages.Count == 0) return false;
            if (W113UnderlingKey == "typhoid_mary") return false; // 구간 B(불안정한 정신 토큰) 담당
            if (VillainStage < stages.Count - 1)
            {
                // 구간62 E11 — 빌런(캐릭터) 격파도 피자 한 조각(60138b) 대상이다.
                // 단계 전환으로 Villain이 교체되기 전에 격파자 기준으로 해결한다.
                // (최종 단계 격파는 곧 승리라 게임이 끝나므로 해결하지 않는다.)
                PlayerState credit = CurrentDefeatCredit();
                W113AfterCharacterDefeated(
                    GmwCurrentStrikeAttacker ?? (credit != null ? credit.Identity : null), Villain);
                if (!GameEnded) AdvanceVillain("다음 단계!");
                return true;
            }
            Win($"{Josa.Eul(W113UnderlingKo(W113UnderlingKey))} 쓰러뜨렸습니다!");
            return true;
        }

        private void W113ArtMuseumSetup()
        {
            var arts = new List<Card>();
            foreach (string code in new[] { "60122", "60123", "60124", "60125" })
            {
                Card c = W113FindEncounter(x => W113Code(x, code));
                if (c != null) arts.Add(c);
            }
            if (arts.Count == 0)
            {
                Say("셋업: [[미술품]] 장착물을 조우 덱에서 찾지 못했습니다.");
                return;
            }
            Card pick = arts[Rng.Next(arts.Count)];
            arts.Remove(pick);
            foreach (Card c in arts)
            {
                c.Zone = Zone.EncounterDeck;
                EncounterDeck.Add(c);
            }
            Shuffle(EncounterDeck);
            Say($"셋업: [[미술품]] 장착물 중 무작위로 {Josa.QEul(pick.Name)} 빌런에게 장착합니다.");
            W113AttachArt(pick, Villain, "셋업");
        }

        private void W113GetawaySetup()
        {
            if (MainScheme != null)
            {
                MainScheme.Counters = W113Expert ? 2 : 1; // 속도 카운터
                Say($"셋업: 메인 음모에 속도 카운터 {MainScheme.Counters}개를 놓습니다.");
            }
            Card outFront = NewCard("60129a");
            W113AttachTo(outFront, Villain, "셋업");
        }

        private void W113ProtectionSetup()
        {
            string[] codes = { "60134b", "60135b", "60136b", "60137b", "60138b" };
            var pool = codes.ToList();
            foreach (PlayerState p in LivingPlayersFromFirst())
            {
                string pick;
                if (W113Expert || pool.Count == 1)
                {
                    pick = pool[Rng.Next(pool.Count)];
                }
                else
                {
                    var prompt = new ChoicePrompt
                    {
                        Title = "보호비 갈취 — 메인 음모 선택",
                        Message = $"{p.Label}의 플레이 영역에 놓을 메인 음모를 고르세요.",
                        PreviewCode = pool[0],
                        CancelLabel = "무작위",
                        PlayerIndex = p.Index,
                    };
                    foreach (string code in pool)
                    {
                        CardDef def = CardDatabase.Get(code);
                        prompt.Add(def != null ? def.Ko : code);
                    }
                    int sel = Choose(prompt);
                    pick = sel >= 0 && sel < pool.Count ? pool[sel] : pool[Rng.Next(pool.Count)];
                }
                pool.Remove(pick);
                Card scheme = NewCard(pick);
                scheme.Zone = Zone.Play;
                scheme.Owner = p;
                scheme.Threat = 0;
                W113ProtectionSchemes.Add(scheme);
                Say($"셋업: {p.Label}의 메인 음모는 '{scheme.Name}'입니다. (목표 위협 10)");
            }
            foreach (string code in pool)
            {
                Card aside = NewCard(code);
                aside.Zone = Zone.SetAside;
                W113SetAsideSchemes.Add(aside);
            }
            if (W113ProtectionSchemes.Count > 0)
            {
                MainScheme = W113ProtectionSchemes[0];
                Threat = 0;
            }
        }

        private void W113RaftSetup()
        {
            Card key = W113FindEncounter(c => W113Code(c, "60143")) ?? NewCard("60143");
            W113AttachTo(key, Villain, "셋업");
            foreach (PlayerState p in LivingPlayersFromFirst())
            {
                Card prisoner = null;
                while (EncounterDeck.Count > 0)
                {
                    Card top = TopEncounter();
                    EncounterDeck.Remove(top);
                    if (top.Def != null && top.Def.Kind == CardType.Minion && HasTrait(top, "Prisoner"))
                    {
                        prisoner = top;
                        break;
                    }
                    ToEncounterDiscard(top);
                }
                if (prisoner == null)
                {
                    Say($"셋업: {Josa.Iga(p.Label)} 버릴 [[수감자]] 하수인이 조우 덱에 없습니다.");
                    continue;
                }
                Say($"셋업: {Josa.Iga(p.Label)} [[수감자]] 하수인 {Josa.QEul(prisoner.Name)} 공개합니다.");
                using (As(p)) PutMinion(prisoner, true);
            }
        }

        private void W113StopPressesSetup()
        {
            W113PutEnvironment(NewCard("60152"), "셋업");
            var supports = new List<string> { "60153", "60154", "60155", "60156" };
            foreach (PlayerState p in LivingPlayersFromFirst())
            {
                if (supports.Count == 0) break;
                string code = supports[Rng.Next(supports.Count)];
                supports.Remove(code);
                Card support = NewCard(code);
                support.Zone = Zone.Play;
                support.Owner = p;
                InitEntryCounters(support); // 체력 카운터 3개
                p.Play.Add(support);
                Say($"셋업: {Josa.Iga(p.Label)} [[데일리 뷰글]] 서포트 {Josa.QEul(support.Name)} 플레이에 놓습니다. (체력 카운터 {support.Counters}개)");
            }
            // 남은 서포트는 게임에서 제거한다(조우 덱에 넣지 않았으므로 그대로 둔다).
            Ui.Refresh();
        }

        private void W113KingpinSetup()
        {
            // 스탠다드 세트를 쓰지 않는다(전문가 세트는 전문가 모드에서 유지).
            int removed = EncounterDeck.RemoveAll(c => c != null && c.Def != null &&
                (c.Def.Set == "standard" || c.Def.Set == "standard_ii"));   // 결정 사안 13 — 표준 II로 교체했어도 같은 처리
            if (removed > 0)
            {
                Shuffle(EncounterDeck);
                Say($"셋업: 킹핀 시나리오는 스탠다드 세트를 쓰지 않아 조우 덱에서 {removed}장을 제거합니다.");
            }
            // 각 플레이어는 따로 빼 둔 네메시스 하수인을 공개한다.
            foreach (PlayerState p in LivingPlayersFromFirst())
            {
                Card nemesis = W113NemesisSetAside(p).FirstOrDefault(c =>
                    c.Def.Kind == CardType.Minion);
                bool titleClash = nemesis != null && nemesis.Def != null &&
                    W113TitleInPlay(nemesis.Def.En);
                if (nemesis != null && !titleClash)
                {
                    SetAside.Remove(nemesis);
                    Say($"셋업: {p.Label}의 네메시스 하수인 {Josa.QEul(nemesis.Name)} 공개합니다.");
                    using (As(p)) PutMinion(nemesis, true);
                }
                else
                {
                    if (nemesis != null)
                    {
                        SetAside.Remove(nemesis);
                        nemesis.Zone = Zone.Removed;
                        Say($"셋업: {p.Label}의 네메시스 하수인 {Josa.QEun(nemesis.Name)} 플레이 중인 캐릭터와 제목이 같아 게임에서 제거합니다.");
                    }
                    Card underling = W113FindEncounter(c => c.Def.Kind == CardType.Minion &&
                        HasTrait(c, "Underling"));
                    if (underling != null)
                    {
                        Shuffle(EncounterDeck);
                        Say($"셋업: {Josa.Iga(p.Label)} 플레이 중이 아닌 [[부하]] 하수인 {Josa.QEul(underling.Name)} 찾아 공개합니다.");
                        using (As(p)) PutMinion(underling, true);
                    }
                    else Say($"셋업: {Josa.Iga(p.Label)} 찾을 [[부하]] 하수인이 없습니다.");
                }
            }
        }

        /// <summary>제목이 같은 캐릭터가 플레이 중인가(킹핀 네메시스 제목 충돌).</summary>
        public bool W113TitleInPlay(string title)
        {
            if (string.IsNullOrEmpty(title)) return false;
            var chars = new List<Card>();
            if (Villain != null) chars.Add(Villain);
            chars.AddRange(Minions);
            chars.AddRange(W113AllFriendlyCharacters());
            return chars.Any(c => c.Def != null &&
                string.Equals(c.Def.En, title, StringComparison.OrdinalIgnoreCase));
        }

        // ────────────────────────────────────────── 캠페인

        /// <summary>시나리오 키 → 캠페인 환경 앞면(완료) 코드.</summary>
        public static string W113CampaignEnvCode(string scenarioKey)
        {
            switch (scenarioKey)
            {
                case "art_museum_heist": return "60205a";
                case "the_getaway": return "60206a";
                case "protection_racket": return "60207a";
                case "raft_breakout": return "60208a";
                case "stop_the_presses": return "60209a";
                default: return null;
            }
        }

        /// <summary>
        /// 캠페인 셋업 — 완료/실패 환경 배치와 셋업 효과, 메리 동료, 진행 마크 효과.
        /// 멀리건 뒤 효과(업그레이드/서포트/동료 찾기)는 근사로 셋업 시점에 해결한다.
        /// </summary>
        public void W113CampaignSetup()
        {
            FneCampaign camp = Progress != null && Setup != null
                ? Progress.FneOf(Setup.HeroKey) : null;
            if (camp == null) return;
            // 웨이브11 외부감사 §2-3 — 원작은 첫 시나리오를 고르기 전에도 해결 안 된
            // 시나리오 2개를 무작위로 진행한다(Campaign Setup 1~3단계). 앱은 시나리오를
            // 이미 고른 뒤 셋업이 돌므로 첫 셋업 시점에 한 번만 진행한다(플래그로 재시작
            // 중복 방지). 이미 진행 중인 구 세이브(해결·마크 있음)는 건너뛴다.
            // 이후 시나리오 사이 진행은 게임 종료 기록 시점(W113RecordCampaignVictory·
            // W113OnCampaignDefeat)에 하므로 셋업에서 다시 진행하지 않는다.
            if (!camp.InitialProgressionDone && !IsW113KingpinScenario)
            {
                camp.InitialProgressionDone = true;
                if (camp.Results.Count == 0 && camp.ProgressMarks.Count == 0)
                    W113ProgressAndLog(camp);
            }
            camp.MigrateLegacy(Setup.HeroKey);
            if (PlayerCount > 1) camp.Duo = true;

            // 캠페인에서 제거된 고유 동료/서포트는 덱에서 뺀다.
            if (camp.RemovedTitles.Count > 0)
            {
                foreach (PlayerState p in Players)
                {
                    var gone = p.Deck.Where(c => c.Def != null &&
                        camp.RemovedTitles.Contains(c.Def.En)).ToList();
                    foreach (Card c in gone)
                    {
                        p.Deck.Remove(c);
                        c.Zone = Zone.Removed;
                        Say($"캠페인: {Josa.QEun(c.Name)} 캠페인에서 제거되어 덱에서 뺍니다.");
                    }
                    if (gone.Count > 0) Shuffle(p.Deck);
                }
            }

            // 완료/실패 환경 배치
            foreach (string key in Progress.FneInterchangeableKeys)
            {
                if (!camp.Results.TryGetValue(key, out string result)) continue;
                string front = W113CampaignEnvCode(key);
                if (front == null) continue;
                string code = result == "completed" ? front : front.Replace("a", "b");
                Card env = W113PutEnvironment(NewCard(code), "캠페인");
                W113CampaignEnvs.Add(env);
                W113ResolveCampaignEnvSetup(env);
            }

            // 메리 동료
            if (camp.TrustEstablished && !camp.MaryDefeated)
            {
                Card mary = NewCard("60210a");
                mary.Zone = Zone.Play;
                mary.MaxHp = mary.Def.Hp;
                mary.Owner = Players[0];
                Players[0].Play.Add(mary);
                Say("캠페인: 타이포이드 메리 동료를 플레이에 놓습니다.");
            }

            // 진행 마크 셋업 효과(현재 시나리오)
            int marks = camp.ProgressMarks.TryGetValue(Scenario.Key, out int m) ? m : 0;
            if (marks > 0) W113ProgressMarkSetup(marks);

            // 킹핀 캠페인 셋업 — 완료 환경 수
            if (IsW113KingpinScenario)
            {
                int completed = W113CampaignEnvs.Count(e => HasTrait(e, "Completed"));
                if (completed >= 3)
                {
                    foreach (Card minion in Minions.ToList())
                        AddStatus(minion, Status.Tough, "캠페인");
                    Say("캠페인: 완료 환경이 3장 이상이라 플레이 중인 각 하수인에게 강인함 상태 카드를 줍니다.");
                }
                if (completed >= 4)
                {
                    Card wesley = W113FindEncounter(c => W113Code(c, "60165"));
                    if (wesley != null) W113RevealFound(wesley, "캠페인");
                }
            }
            Ui.Refresh();
        }

        private void W113ProgressMarkSetup(int marks)
        {
            switch (Scenario.Key)
            {
                case "protection_racket":
                    foreach (Card s in W113ProtectionSchemes)
                        PlaceThreat(s, marks * (W113Expert ? 2 : 1), "캠페인 진행");
                    W113SyncProtectionThreat();
                    break;
                case "art_museum_heist":
                    // 시작 위협(1[per_hero]) 배치 뒤에 더한다 — 지금 놓으면 덮인다.
                    _w113PendingCampaignThreat += marks * (W113Expert ? 2 : 1);
                    break;
                case "raft_breakout":
                    foreach (Card minion in Minions.Where(x => HasTrait(x, "Prisoner")).ToList())
                    {
                        AddStatus(minion, Status.Tough, "캠페인 진행");
                        if (marks >= 2) W113GiveFacedownBoost(minion, "캠페인 진행");
                    }
                    break;
                case "the_getaway":
                    Card truck = W113FindEncounter(c => W113Code(c, "60131"));
                    if (truck != null)
                    {
                        W113RevealFound(truck, "캠페인 진행");
                        if (marks >= 2)
                            PlaceThreat(truck, W113Expert ? 2 : 1, "캠페인 진행");
                    }
                    break;
                case "stop_the_presses":
                    foreach (Card support in AllPlay.Where(c => HasTrait(c, "Daily Bugle")).ToList())
                        W113RemoveStamina(support, marks, "캠페인 진행");
                    break;
            }
        }

        /// <summary>
        /// 시나리오 구성 전수조사 구간13 — 지연해 둔 미술관 강도 캠페인 진행 위협을
        /// 메인 음모 시작 위협이 놓인 뒤에 한 번만 더한다(Game.cs 셋업 끝에서 호출).
        /// 셋업 중 배치라 위협 방지 난입은 열지 않는다(SmApplyPendingSetupThreat와 같은 처리).
        /// </summary>
        public void W113ApplyPendingCampaignThreat()
        {
            if (_w113PendingCampaignThreat <= 0 || GameEnded || MainScheme == null) return;
            int n = _w113PendingCampaignThreat;
            _w113PendingCampaignThreat = 0;
            PlaceThreat(MainScheme, n, "캠페인 진행", allowInterrupt: false);
            Ui.Refresh();
        }

        /// <summary>캠페인 환경 셋업 효과 해결.</summary>
        public void W113ResolveCampaignEnvSetup(Card env)
        {
            if (env == null || env.Def == null) return;
            switch (env.Def.Code)
            {
                case "60205a": // 미술관 강도 완료 — 각 아이덴티티 강인함
                    foreach (PlayerState p in LivingPlayersFromFirst())
                        if (p.Identity != null) AddStatus(p.Identity, Status.Tough, env.Name);
                    break;
                case "60205b": // 미술관 강도 실패 — 기절/혼란 선택(전문가 둘 다)
                    foreach (PlayerState p in LivingPlayersFromFirst())
                    {
                        if (p.Identity == null) continue;
                        if (W113Expert)
                        {
                            AddStatus(p.Identity, Status.Stunned, env.Name);
                            AddStatus(p.Identity, Status.Confused, env.Name);
                        }
                        else
                        {
                            bool stun;
                            using (As(p))
                                stun = W113Ask(env.Name, "아이덴티티를 기절시키겠습니까? 넘어가면 혼란시킵니다.",
                                    env.Def.Code, "기절시킨다");
                            AddStatus(p.Identity, stun ? Status.Stunned : Status.Confused, env.Name);
                        }
                    }
                    break;
                case "60206a": // 도주 완료 — 업그레이드 찾기(멀리건 뒤)
                    if (_deferPlayerSetupAbilities) W113DeferredCampaignSearch.Add(env);
                    else W113CampaignSearchToHand(CardType.Upgrade, env);
                    break;
                case "60207a": // 보호비 갈취 완료 — 서포트 찾기(멀리건 뒤)
                    if (_deferPlayerSetupAbilities) W113DeferredCampaignSearch.Add(env);
                    else W113CampaignSearchToHand(CardType.Support, env);
                    break;
                case "60208a": // 래프트 탈옥 완료 — 동료 찾기(멀리건 뒤)
                    if (_deferPlayerSetupAbilities) W113DeferredCampaignSearch.Add(env);
                    else W113CampaignSearchToHand(CardType.Ally, env);
                    break;
                case "60206b": // 도주 실패 — 장착물 찾아 공개, 못 찾으면 뒷면 조우 카드
                    foreach (PlayerState p in LivingPlayersFromFirst())
                    {
                        Card att = null;
                        using (As(p))
                        {
                            att = W113FindEncounter(c => c.Def.Kind == CardType.Attachment);
                            if (att != null)
                            {
                                Shuffle(EncounterDeck);
                                W113RevealFound(att, env.Name);
                            }
                            else
                            {
                                Card top = TopEncounter();
                                if (top != null)
                                {
                                    EncounterDeck.Remove(top);
                                    W113GiveFacedown(top, p, env.Name);
                                }
                            }
                        }
                    }
                    break;
                case "60207b": // 보호비 갈취 실패 — 손에서 버리기
                    foreach (PlayerState p in LivingPlayersFromFirst())
                    {
                        using (As(p)) W93DiscardFromHand(W113Expert ? 2 : 1, env.Name);
                    }
                    break;
                case "60208b": // 래프트 탈옥 실패 — 수감자 하수인 섞기(전문가 뒷면 지급)
                {
                    string[] prisoners = { "60144", "60145", "60146", "60147", "60148", "60149" };
                    var pool = prisoners.Where(code => CardDatabase.All.ContainsKey(code)).ToList();
                    if (W113Expert)
                    {
                        foreach (PlayerState p in LivingPlayersFromFirst())
                        {
                            if (pool.Count == 0) break;
                            string code = pool[Rng.Next(pool.Count)];
                            pool.Remove(code);
                            W113GiveFacedown(NewCard(code), p, env.Name);
                        }
                    }
                    foreach (string code in pool)
                    {
                        Card c = NewCard(code);
                        c.Zone = Zone.EncounterDeck;
                        EncounterDeck.Add(c);
                    }
                    Shuffle(EncounterDeck);
                    Say($"{env.Name}: 래프트 탈옥 세트의 하수인들을 조우 덱에 섞어 넣습니다.");
                    break;
                }
                case "60209a": // 인쇄를 멈춰라! 완료 — 데일리 뷰글 서포트 플레이에 놓기
                {
                    // 구간63 A6 — 캠페인에서 제거된 서포트는 다시 놓지 않는다.
                    var removedTitles = W113Camp != null ? W113Camp.RemovedTitles : null;
                    var supports = new List<string> { "60153", "60154", "60155", "60156" }
                        .Where(code => !AllPlay.Any(c => W113Code(c, code)) &&
                            (removedTitles == null ||
                             !removedTitles.Contains(CardDatabase.Get(code).En))).ToList();
                    foreach (PlayerState p in LivingPlayersFromFirst())
                    {
                        if (supports.Count == 0) break;
                        string code = supports[Rng.Next(supports.Count)];
                        supports.Remove(code);
                        Card support = NewCard(code);
                        support.Zone = Zone.Play;
                        support.Owner = p;
                        InitEntryCounters(support);
                        p.Play.Add(support);
                        Say($"{env.Name}: {Josa.Iga(p.Label)} [[데일리 뷰글]] 서포트 {Josa.QEul(support.Name)} 플레이에 놓습니다.");
                    }
                    break;
                }
                case "60209b": // 인쇄를 멈춰라! 실패 — 뒷면 조우 카드
                    foreach (PlayerState p in LivingPlayersFromFirst())
                    {
                        for (int i = 0; i < (W113Expert ? 2 : 1); i++)
                        {
                            Card top = TopEncounter();
                            if (top == null) break;
                            EncounterDeck.Remove(top);
                            W113GiveFacedown(top, p, env.Name);
                        }
                    }
                    break;
            }
            Ui.Refresh();
        }

        /// <summary>구간63 A5 — 멀리건 뒤 캠페인 환경 탐색 해결(ResolvePlayerSetupAbilities에서 호출).</summary>
        public void W113ResolveDeferredCampaignSearch()
        {
            foreach (Card env in W113DeferredCampaignSearch.ToList())
            {
                W113DeferredCampaignSearch.Remove(env);
                if (GameEnded) return;
                CardType kind = env.Def.Code == "60206a" ? CardType.Upgrade
                              : env.Def.Code == "60207a" ? CardType.Support : CardType.Ally;
                W113CampaignSearchToHand(kind, env);
            }
        }

        private void W113CampaignSearchToHand(CardType kind, Card env)
        {
            foreach (PlayerState p in LivingPlayersFromFirst())
            {
                using (As(p))
                {
                    var pool = Deck.Concat(Discard)
                        .Where(c => c.Def != null && c.Def.Kind == kind).ToList();
                    if (pool.Count == 0)
                    {
                        Say($"{env.Name}: {p.Label}의 덱과 버린 카드 더미에 찾을 카드가 없습니다.");
                        continue;
                    }
                    if (!W113Ask(env.Name, $"덱과 버린 카드 더미에서 카드 1장을 찾아 손에 더하겠습니까? ({p.Label})",
                            env.Def.Code, "찾는다"))
                        continue;
                    Card pick = pool.Count == 1 ? pool[0]
                        : PickCharacter(env.Name + " — 손에 더할 카드", pool, true) ?? pool[0];
                    Deck.Remove(pick);
                    Discard.Remove(pick);
                    ResetCard(pick);
                    pick.Zone = Zone.Hand;
                    pick.Owner = p;
                    EnterHand(Active, pick);
                    Shuffle(Deck);
                    Say($"{env.Name}: {Josa.Iga(p.Label)} {Josa.QEul(pick.Name)} 찾아 손에 더합니다.");
                    if (W113Expert) W93DiscardFromHand(1, env.Name);
                }
            }
        }

        /// <summary>캠페인 승리 기록(중앙 훅 RecordVictory용).</summary>
        public void W113RecordCampaignVictory()
        {
            if (!W113InCampaign || Progress == null || Setup == null) return;
            FneCampaign camp = Progress.FneOf(Setup.HeroKey);
            if (IsW113KingpinScenario)
            {
                camp.Completed = true;
                camp.Stage = 6;
                Say("캠페인: 킹핀을 쓰러뜨리고 캠페인을 승리했습니다!");
                W113SaveCampaign();
                return;
            }
            // 불안정한 정신(60112)에 위협 토큰 2개 이상이면 신뢰 구축
            Card psyche = W113EnvInPlay("60112");
            // 웨이브11 검수 — 위협 토큰은 Threat 필드가 아니라 W112PsycheThreatTokens에 기록된다.
            if (psyche != null && W112PsycheThreatTokens >= 2)
            {
                camp.TrustEstablished = true;
                Say("캠페인: 신뢰가 구축됐습니다. 이후 시나리오에서 타이포이드 메리 동료를 쓸 수 있습니다.");
            }
            if (VictoryDisplay.Any(c => W113Code(c, "60210a") || W113Code(c, "60210b")))
            {
                camp.MaryDefeated = true;
                Say("캠페인: 메리가 격파되어 이후 시나리오에서 동료를 쓸 수 없습니다.");
            }
            W113RecordRemovedTitles(camp);
            camp.Results[Scenario.Key] = "completed";
            Say($"캠페인: '{Scenario.Ko}' 완료를 기록합니다.");
            // 웨이브11 외부감사 §2-3 — 다음 시나리오를 고르기 전 진행(원작 Campaign Setup
            // 1~3단계)을 게임 종료 기록 시점에 한다. Win은 GameEnded 가드로 한 번만
            // 기록되므로 중복 진행이 없고, 스냅샷에 진행 마크·자동 실패까지 포함된다.
            W113ProgressAndLog(camp);
            camp.Stage = camp.Results.Count;
            camp.Snapshots[camp.Stage] = camp.Clone();
            Say($"캠페인: 해결 {camp.Results.Count}/5 — 다음 시나리오를 고르세요.");
            W113SaveCampaign();
        }

        /// <summary>캠페인 패배 기록(중앙 훅 Lose용).</summary>
        public void W113OnCampaignDefeat()
        {
            if (!W113InCampaign || Progress == null || Setup == null) return;
            FneCampaign camp = Progress.FneOf(Setup.HeroKey);
            if (IsW113KingpinScenario)
            {
                if (camp.ExpertCampaign == true)
                {
                    var completedKeys = camp.Results
                        .Where(kv => kv.Value == "completed").Select(kv => kv.Key).ToList();
                    if (completedKeys.Count == 0)
                    {
                        camp.Failed = true;
                        Say("캠페인: 익스퍼트 캠페인에서 킹핀에게 패배했고 뒤집을 완료 환경이 없어 캠페인을 패배했습니다.");
                    }
                    else
                    {
                        string flip = completedKeys[Rng.Next(completedKeys.Count)];
                        camp.Results[flip] = "failed";
                        Say($"캠페인: 익스퍼트 캠페인 패배로 완료 환경 1장을 실패로 뒤집고 킹핀 시나리오를 다시 합니다. ({flip})");
                    }
                }
                else Say("캠페인: 킹핀 시나리오를 다시 합니다.");
                W113SaveCampaign();
                return;
            }
            if (camp.ExpertCampaign == true)
            {
                int marks = (camp.ProgressMarks.TryGetValue(Scenario.Key, out int m) ? m : 0) + 1;
                camp.ProgressMarks[Scenario.Key] = marks;
                Say($"캠페인: 익스퍼트 캠페인 패배로 {Josa.QEul(Scenario.Ko)} 진행합니다. (진행 마크 {marks}/3)");
                if (marks >= 3)
                {
                    camp.Results[Scenario.Key] = "failed";
                    camp.Stage = camp.Results.Count;
                    Say($"캠페인: {Josa.QIga(Scenario.Ko)} 실패로 해결됐습니다.");
                }
            }
            else Say($"캠페인: {Josa.QEul(Scenario.Ko)} 다시 도전할 수 있습니다.");
            // 웨이브11 외부감사 §2-3 — 패배 뒤에도 다음 시나리오 선택 전 진행은 일어난다
            // (원작: 패배 지시 뒤 Campaign Setup으로). 익스퍼트 패배의 현재 시나리오
            // 진행과 별개로, 해결 안 된 시나리오 2개를 무작위로 진행한다. Lose는
            // GameEnded 가드로 한 번만 기록되므로 중복 진행이 없다.
            W113ProgressAndLog(camp);
            W113SaveCampaign();
        }

        private void W113RecordRemovedTitles(FneCampaign camp)
        {
            // 게임에서 제거된 고유 동료/서포트 제목 기록 — 제거 영역을 직접 볼 수 없어
            // 승리 영역·제거 표시 카드에서 근사로 수집한다.
            foreach (Card c in VictoryDisplay)
            {
                if (c.Def == null || !c.Def.Unique) continue;
                // 웨이브11 외부감사 §1-5 — 캠페인 동료 메리(60210a/b)는 승리 -1로 승리
                // 영역에 있는 것이지 게임에서 제거된 게 아니다(MaryDefeated로 따로 기록).
                if (W113Code(c, "60210a") || W113Code(c, "60210b")) continue;
                if (c.Def.Kind != CardType.Ally && c.Def.Kind != CardType.Support) continue;
                if (!camp.RemovedTitles.Contains(c.Def.En))
                {
                    camp.RemovedTitles.Add(c.Def.En);
                    Say($"캠페인: {Josa.QEun(c.Name)} 캠페인에서 제거된 것으로 기록합니다.");
                }
            }
        }

        /// <summary>
        /// 캠페인 진행 단계 — 해결되지 않은 시나리오 2개를 무작위로 진행한다(원작 Campaign
        /// Setup 1~3단계: 남은 게 1개면 그 하나에 마크 2개). 진행 마크 3개면 실패로 해결.
        /// 호출 지점(웨이브11 외부감사 §2-3): 첫 시나리오 셋업 1회(InitialProgressionDone
        /// 플래그) + 이후 게임 종료 기록 시점(승리·패배). 셋업마다 부르면 재시작 때
        /// 중복 진행하므로 그렇게 하지 않는다.
        /// </summary>
        public List<string> W113ProgressCampaignScenarios(FneCampaign camp)
        {
            var progressed = new List<string>();
            if (camp == null) return progressed;
            var remaining = Progress.FneInterchangeableKeys
                .Where(k => !camp.Results.ContainsKey(k)).ToList();
            if (remaining.Count == 0) return progressed;
            var pool = remaining.ToList();
            int draws = Math.Min(2, pool.Count);
            for (int i = 0; i < draws; i++)
            {
                string key = pool[Rng.Next(pool.Count)];
                pool.Remove(key);
                int add = remaining.Count == 1 ? 2 : 1;
                int marks = (camp.ProgressMarks.TryGetValue(key, out int m) ? m : 0) + add;
                camp.ProgressMarks[key] = marks;
                progressed.Add(key);
                if (marks >= 3)
                {
                    camp.Results[key] = "failed";
                    camp.Stage = camp.Results.Count;
                }
            }
            return progressed;
        }

        /// <summary>시나리오 키 → 한글명(진행 로그용).</summary>
        private static string W113ScenarioKo(string key)
        {
            switch (key)
            {
                case "protection_racket": return "보호비 갈취";
                case "raft_breakout": return "래프트 탈옥";
                case "art_museum_heist": return "미술관 강도";
                case "the_getaway": return "도주";
                case "stop_the_presses": return "인쇄를 멈춰라!";
                case "kingpin": return "킹핀";
                default: return key;
            }
        }

        /// <summary>캠페인 진행을 실행하고 결과를 로그로 알린 뒤 저장한다(§2-3 배선용).</summary>
        private void W113ProgressAndLog(FneCampaign camp)
        {
            foreach (string key in W113ProgressCampaignScenarios(camp))
            {
                int marks = camp.ProgressMarks.TryGetValue(key, out int m) ? m : 0;
                bool failed = camp.Results.TryGetValue(key, out string r) && r == "failed";
                Say($"캠페인 진행: '{W113ScenarioKo(key)}' 진행 마크 {Math.Min(marks, 3)}/3" +
                    (failed ? " — 실패로 해결됐습니다. (실패 환경이 이후 게임에 놓입니다)" : ""));
            }
            W113SaveCampaign();
        }

        /// <summary>캠페인 기록 저장(자동 저장이 켜진 경우만 — 다른 캠페인 기록과 같은 방식).</summary>
        private void W113SaveCampaign()
        {
            if (Progress != null && Progress.AutoSave)
            {
                try { ProgressStore.Save(Progress); } catch { }
            }
        }

        // ────────────────────────────────────────── 상시 효과 판정(훅)

        /// <summary>피해 불가: 킹핀 1면 · 접힌 탱크로리(60131) 빌런.</summary>
        public bool W113DamageImmune(Card target)
        {
            if (target == null || GameEnded) return false;
            if (target == Villain && W113KingpinSide1(target) && !IsTextBlanked(target))
                return true;
            if (target == Villain && SideSchemes.Any(s => W113Code(s, "60131") && !IsTextBlanked(s)))
                return true;
            return false;
        }

        /// <summary>
        /// 피해 대체 강제 난입 — 처리했으면 true(원래 피해는 주지 않는다).
        /// 선두(60129a) 위협 제거 · 근육 덩어리(60167)/차량(60186~60188) 피해 놓기 ·
        /// 스팟(60171) 공격자 반사 · 스틸트맨(60172) 죽마 카운터 제거.
        /// </summary>
        public bool W113TryDamageRedirect(Card target, int amount, string source)
        {
            if (target == null || amount <= 0 || GameEnded) return false;
            // 웨이브11 검수 — 강인함이 "피해를 받으려 할 때" 먼저 막으므로 대체 난입보다 우선한다.
            // (관통 공격은 피해 전에 강인함을 벗기므로 이 경로에 걸리지 않는다.)
            if (target.Tough) return false;

            // 선두: 빌런이 받을 피해만큼 메인 음모 위협 제거(위기 무시)
            if (target == Villain && Villain.Attachments.Any(a => W113Code(a, "60129a") && !IsTextBlanked(a)))
            {
                int remove = Math.Min(amount, Threat);
                Say($"선두: 빌런이 받을 피해 {amount}점 대신 메인 음모에서 위협 {remove}개를 제거합니다.");
                if (remove > 0) RemoveThreat(MainScheme, remove, "선두", ThreatRemovalSource.Encounter);
                W113CheckOutFrontFlip();
                Ui.Refresh();
                return true;
            }

            // 근육 덩어리 / 차량: 장착물에 피해 놓기
            Card soak = target.Attachments.FirstOrDefault(a =>
                (W113Code(a, "60167") || W113Code(a, "60186") ||
                 W113Code(a, "60187") || W113Code(a, "60188")) && !IsTextBlanked(a));
            if (soak != null)
            {
                soak.Counters += amount;
                int limit = soak.Def.Code == "60167" ? 8 :
                            soak.Def.Code == "60186" ? 4 :
                            soak.Def.Code == "60187" ? 3 : 6;
                Say($"{soak.Name}: {Josa.QIga(target.Name)} 받을 피해 {amount}점을 여기에 놓습니다. (피해 {soak.Counters}점)");
                if (soak.Counters >= limit) W113DiscardAttachment(soak, soak.Name);
                Ui.Refresh();
                return true;
            }

            // 스팟: 공격 피해 반사 / 스팟 카운터 놓기
            if (W113Code(target, "60171") && !IsTextBlanked(target))
            {
                Card attacker = W113CurrentAttacker();
                if (attacker != null)
                {
                    if (target.Counters >= 1)
                    {
                        target.Counters--;
                        Say($"스팟: 스팟 카운터 1개를 제거하고 공격자 '{attacker.Name}'에게 피해 {amount}점을 줍니다.");
                        DealDamage(attacker, amount, false, "스팟");
                    }
                    else
                    {
                        target.Counters++;
                        Say($"스팟: 여기에 스팟 카운터 1개를 놓습니다. (스팟 카운터 {target.Counters}개)");
                        // 카운터만 놓고 피해는 그대로 받는다.
                        return false;
                    }
                    Ui.Refresh();
                    return true;
                }
            }

            // 스틸트맨: 죽마 카운터 제거로 피해 대체
            if (W113Code(target, "60172") && !IsTextBlanked(target) && target.Counters >= 1)
            {
                target.Counters--;
                Say($"스틸트맨: 받을 피해 {amount}점 대신 죽마 카운터 1개를 제거합니다. (죽마 카운터 {target.Counters}개)");
                Ui.Refresh();
                return true;
            }
            return false;
        }

        /// <summary>지금 공격 중인 캐릭터(스팟 반사용 근사 — 기본 공격/이벤트 출처).</summary>
        public Card W113CurrentAttacker()
        {
            // 웨이브11 검수 — 실제 공격 추적 필드를 우선 쓴다. 공격이 아닌 피해에는 반사하지 않는다.
            if (GmwCurrentStrikeAttacker != null) return GmwCurrentStrikeAttacker;
            if (ResolvingEventCard != null && HasTrait(ResolvingEventCard, "Attack")) return Identity;
            return null;
        }

        /// <summary>선두 뒤집기 판정 — 메인 음모 위협이 없으면 나란히로.</summary>
        public void W113CheckOutFrontFlip()
        {
            if (Villain == null || GameEnded) return;
            Card outFront = Villain.Attachments.FirstOrDefault(a => W113Code(a, "60129a"));
            if (outFront == null || IsTextBlanked(outFront) || Threat > 0) return;
            outFront.Def = CardDatabase.Get("60129b");
            Say("선두: 메인 음모에 위협이 없어 나란히 면으로 뒤집힙니다.");
            foreach (PlayerState p in LivingPlayersFromFirst())
            {
                if (GameEnded) return;
                using (As(p)) AssignDamage(1, "나란히");
            }
            if (!GameEnded && Villain != null) DealDamage(Villain, 2 * PlayerCount, false, "나란히");
            Ui.Refresh();
        }

        public bool W113IsStalwart(Card c)
        {
            if (c == null) return false;
            if (W113KingpinSide1(c) && !IsTextBlanked(c)) return true;
            return c.Attachments != null && c.Attachments.Any(a =>
                W113Code(a, "60123") && !IsTextBlanked(a));
        }

        public bool W113IsSteady(Card c)
        {
            return c != null && c == Villain && W113IsKingpin(c) &&
                   !W113KingpinSide1(c) && !IsTextBlanked(c);
        }

        public bool W113MinionHasGuard(Card minion)
        {
            if (minion == null || minion.Def == null || minion.Def.Kind != CardType.Minion) return false;
            if (MainScheme != null && W113Code(MainScheme, "60162b") && !IsTextBlanked(MainScheme))
                return true;
            if (HasTrait(minion, "Police") &&
                SideSchemes.Any(s => W113Code(s, "60185") && !IsTextBlanked(s)))
                return true;
            // 바론 제모(60145): 위협이 놓인 동료는 속은 하수인 — 경호 아님.
            return false;
        }

        public bool W113MinionHasPatrol(Card minion)
        {
            if (minion == null || minion.Def == null) return false;
            if (W113Code(minion, "60130")) return true;
            if (HasTrait(minion, "Police") &&
                SideSchemes.Any(s => W113Code(s, "60185") && !IsTextBlanked(s)))
                return true;
            return false;
        }

        /// <summary>호위 차량(60130) 속도 카운터 키워드.</summary>
        public bool W113EscortKeyword(Card minion, string keyword)
        {
            if (!W113Code(minion, "60130") || MainScheme == null) return false;
            int speed = MainScheme.Counters;
            switch (keyword)
            {
                case "tough": return speed >= 3;
                case "quickstrike": return speed >= 6;
                case "surge": return speed >= 9;
                default: return false;
            }
        }

        /// <summary>
        /// 구간62 E9 — 호위 차량(60130): 속도 카운터가 나중에 3 이상이 되면
        /// 그때 강인함을 얻는다(공개 시점에만 붙이던 문제). 신속·쇄도는
        /// 공개 시점 판정이라 나중에 얻지 않는다.
        /// </summary>
        public void W113GrantEscortToughness()
        {
            if (GameEnded || MainScheme == null || MainScheme.Counters < 3) return;
            foreach (Card m in Minions.Where(m => W113Code(m, "60130") && !IsTextBlanked(m)).ToList())
            {
                if (m.Tough) continue;
                m.Status |= Status.Tough;
                Say($"호위 차량: 속도 카운터가 {MainScheme.Counters}개라 강인함을 얻습니다.");
            }
            Ui.Refresh();
        }

        public int W113RetaliateBonus(Card c)
        {
            if (c == null || c.Attachments == null) return 0;
            int bonus = 0;
            if (c.Attachments.Any(a => W113Code(a, "60167") && !IsTextBlanked(a))) bonus += 1;
            return bonus;
        }

        /// <summary>스틸트맨(60172) 죽마 카운터당 암약력 +1.</summary>
        public int W113SchemeBonus(Card enemy)
        {
            if (W113Code(enemy, "60172") && !IsTextBlanked(enemy))
                return Math.Max(0, enemy.Counters);
            return 0;
        }

        /// <summary>스틸트맨(60172) 죽마 카운터당 공격력 +1.</summary>
        public int W113AttackBonus(Card enemy)
        {
            if (W113Code(enemy, "60172") && !IsTextBlanked(enemy))
                return Math.Max(0, enemy.Counters);
            return 0;
        }

        /// <summary>미술관 강도 에스컬레이션 X = 빌런의 미술품 수 + 1.</summary>
        public int W113EscalationX()
        {
            if (MainScheme == null || !W113Code(MainScheme, "60121b")) return 0;
            int art = Villain != null
                ? Villain.Attachments.Count(a => HasTrait(a, "Art"))
                : 0;
            return art + 1;
        }

        /// <summary>구간63 E3 — 킹핀 1면(60159a·60160a)은 업그레이드를 장착할 수 없다.</summary>
        public bool W113CannotAttachUpgrade(Card c) =>
            c != null && (W113Code(c, "60159a") || W113Code(c, "60160a")) && !IsTextBlanked(c);

        /// <summary>단독 인터뷰(60157) — 데일리 뷰글 서포트는 준비될 수 없다.</summary>
        public bool W113SupportCannotReady(Card c)
        {
            if (c == null || !HasTrait(c, "Daily Bugle")) return false;
            return SideSchemes.Any(s => W113Code(s, "60157") && !IsTextBlanked(s));
        }

        /// <summary>전당포 대결(60137b) — 라운드 첫 업그레이드 비용 -1.</summary>
        public int W113CostDelta(CardDef def)
        {
            if (def == null || def.Kind != CardType.Upgrade) return 0;
            if (W113PawnDiscountUsedThisRound) return 0;
            Card pawn = W113ProtectionSchemes.FirstOrDefault(s => W113Code(s, "60137b"));
            if (pawn == null || IsTextBlanked(pawn)) return 0;
            // 자기 플레이 영역의 음모일 때만(1인에서는 항상).
            PlayerState owner = W113PlayAreaOwner(pawn);
            if (owner != null && owner != Active) return 0;
            return -1;
        }

        /// <summary>교통 체증(60189) — 차량 장착 캐릭터의 위협 이동을 교통 체증으로 돌린다.</summary>
        public Card W113TrafficJamRedirect(Card scheme, Card sourceCharacter)
        {
            if (scheme == null || sourceCharacter == null) return scheme;
            Card jam = SideSchemes.FirstOrDefault(s => W113Code(s, "60189") && !IsTextBlanked(s));
            if (jam == null || scheme == jam) return scheme;
            bool hasVehicle = sourceCharacter.Attachments != null &&
                sourceCharacter.Attachments.Any(a => HasTrait(a, "Vehicle"));
            return hasVehicle ? jam : scheme;
        }

        public bool W113CannotChangeForm()
        {
            if (Play.Any(c => W113Code(c, "60150"))) return true;
            if (Identity != null && Identity.Attachments.Any(a => W113Code(a, "60164")))
                return true;
            return false;
        }

        public bool W113CannotThwartOrAttack() =>
            Play.Any(c => W113Code(c, "60150"));

        /// <summary>베어 허그(60164) 강제 난입 — 저지/공격 대신 악력 카운터 제거. true면 사용 취소.</summary>
        public bool W113TryBearHug(Card character)
        {
            if (character == null || character.Attachments == null) return false;
            Card hug = character.Attachments.FirstOrDefault(a => W113Code(a, "60164") && !IsTextBlanked(a));
            if (hug == null) return false;
            hug.Counters = Math.Max(0, hug.Counters - 1);
            Say($"베어 허그: {Josa.QIga(character.Name)} 저지/공격하는 대신 악력 카운터 1개를 제거합니다. (악력 카운터 {hug.Counters}개)");
            if (hug.Counters <= 0) W113DiscardAttachment(hug, "베어 허그");
            Ui.Refresh();
            return true;
        }

        // ────────────────────────────────────────── 타이밍 훅

        public void W113ClearActivationBonuses()
        {
            W113ActivationPiercing = false;
            W113ActivationRanged = false;
            W113ActivationOverkill = false;
            W113ActivationAtkBonus = 0;
            W113ActivationSchBonus = 0;
        }

        /// <summary>활성화 키워드 플래그만 지운다 — 급강하(60194)의 비행 +2는
        /// 빌런·하수인 연속 활성화 내내 유지돼야 하므로 공격/암약 전후에는 이쪽을 쓴다(웨이브11 검수).</summary>
        public void W113ClearActivationFlags()
        {
            W113ActivationPiercing = false;
            W113ActivationRanged = false;
            W113ActivationOverkill = false;
        }

        /// <summary>빌런 단계 시작 — 대중의 지지(60163a) 뒤집기 판정.</summary>
        public void W113VillainPhaseBegin()
        {
            if (GameEnded || !IsW113KingpinScenario) return;
            Card support = W113EnvInPlay("60163a");
            if (support == null || IsTextBlanked(support)) return;
            int need = 2 * PlayerCount + 2;
            if (support.Counters < need) return;
            Say($"대중의 지지: 지지 카운터 {support.Counters}개가 모여 킹핀을 뒤집고 메인 음모를 최종 국면으로 진행합니다.");
            if (Villain != null && W113KingpinSide1(Villain))
            {
                string next = Villain.Def.Code == "60159a" ? "60159b" : "60160b";
                Villain.Def = CardDatabase.Get(next);
                Villain.MaxHp = Villain.Def.Hp * PlayerCount;
                Say($"킹핀: {Villain.Name} 면으로 뒤집힙니다. (HP {Villain.MaxHp})");
            }
            AdvanceMainScheme();
            support.Def = CardDatabase.Get("60163b");
            Say("대중의 지지: 높음 면으로 뒤집힙니다.");
            Ui.Refresh();
        }

        /// <summary>라운드 종료 — 도주 속도 카운터와 선두 복귀.</summary>
        public void W113EndOfRound()
        {
            W113PawnDiscountUsedThisRound = false;
            if (GameEnded || Scenario == null || Scenario.Key != "the_getaway") return;
            if (MainScheme == null || Threat <= 0) return;
            MainScheme.Counters++;
            Say($"도주: 라운드가 끝나 메인 음모에 속도 카운터 1개를 놓습니다. (속도 카운터 {MainScheme.Counters}개)");
            Card alongside = Villain != null
                ? Villain.Attachments.FirstOrDefault(a => W113Code(a, "60129b"))
                : null;
            if (alongside != null)
            {
                alongside.Def = CardDatabase.Get("60129a");
                Say("도주: 나란히가 선두 면으로 뒤집힙니다.");
            }
            else
            {
                MainScheme.Counters++;
                Say($"도주: 나란히가 플레이 중이 아니라 속도 카운터 1개를 추가로 놓습니다. (속도 카운터 {MainScheme.Counters}개)");
            }
            W113GrantEscortToughness();   // 구간62 E9
            Ui.Refresh();
        }

        public void W113EndOfPhase()
        {
            W113BodegaUsedThisPhase.Clear();
            W113ClearActivationBonuses();
        }

        /// <summary>방어되지 않은 공격 뒤 — 미술품 회수 / 데일리 뷰글 선택.</summary>
        public void W113AfterUndefendedAttack(Card attacker)
        {
            if (GameEnded || attacker == null) return;
            // 미술관 강도(60121b)
            if (MainScheme != null && W113Code(MainScheme, "60121b") && !IsTextBlanked(MainScheme))
            {
                Card art = Identity != null
                    ? Identity.Attachments.FirstOrDefault(a => HasTrait(a, "Art"))
                    : null;
                if (art != null && Villain != null)
                {
                    Say($"미술관 강도: 방어되지 않은 공격 뒤 {Josa.QEul(art.Name)} 빌런에게 장착합니다.");
                    W113AttachArt(art, Villain, "미술관 강도");
                }
            }
            // 인쇄를 멈춰라!(60151b)
            if (MainScheme != null && W113Code(MainScheme, "60151b") && !IsTextBlanked(MainScheme))
            {
                var supports = Play.Where(c => HasTrait(c, "Daily Bugle")).ToList();
                bool placeThreat = supports.Count == 0 ||
                    W113Ask("인쇄를 멈춰라!",
                        $"메인 음모에 위협 {(W113Expert ? 3 : 2)}개를 놓겠습니까? 넘어가면 데일리 뷰글 서포트의 체력 카운터 1개를 제거합니다.",
                        "60151b", "위협을 놓는다");
                if (placeThreat)
                    PlaceThreat(MainScheme, W113Expert ? 3 : 2, "인쇄를 멈춰라!");
                else
                {
                    Card support = supports.Count == 1 ? supports[0]
                        : PickCharacter("인쇄를 멈춰라! — 체력 카운터를 제거할 서포트", supports, true) ?? supports[0];
                    W113RemoveStamina(support, 1, "인쇄를 멈춰라!");
                }
            }
            Ui.Refresh();
        }

        /// <summary>데일리 뷰글 서포트 체력 카운터 제거 — 0개면 버리고, 인쇄를 멈춰라!에서는 패배.</summary>
        public void W113RemoveStamina(Card support, int amount, string source)
        {
            if (support == null || amount <= 0) return;
            support.Counters = Math.Max(0, support.Counters - amount);
            Say($"{source}: '{support.Name}'에서 체력 카운터 {amount}개를 제거합니다. (체력 카운터 {support.Counters}개)");
            if (support.Counters <= 0)
            {
                PlayerState owner = W113PlayAreaOwner(support);
                if (owner != null) owner.Play.Remove(support);
                ResetCard(support);
                support.Zone = Zone.EncounterDiscard;
                EncounterDiscard.Add(support);
                Say($"{source}: 체력 카운터가 없어 {Josa.QEul(support.Name)} 버립니다.");
                if (MainScheme != null && W113Code(MainScheme, "60151b") && !GameEnded)
                    Lose("데일리 뷰글 서포트가 플레이를 떠났습니다.");
            }
            Ui.Refresh();
        }


        // 구간63 E13 — 로비 교체로 새로 나눠주는 카드에 반응이 재귀하지 않게 막는다.
        private bool _w113RobbieResolving;

        /// <summary>
        /// 구간63 E13 — 로비 로버트슨(60156) 반응: 플레이어가 뒷면 조우 카드를 받은 뒤
        /// 소진+체력 카운터 1개 제거로 그 카드를 보고, 버리고 다른 카드를 나눠줄 수 있다.
        /// dealtCard가 dealtTo의 뒷면 목록에 있는 경로용. 교체했으면 새 카드를 돌려준다.
        /// </summary>
        public bool W113RobbieAvailable() =>
            !_w113RobbieResolving && !GameEnded && PlayersInPlayerOrder().Any(p => p != null && !p.Defeated &&
                p.Play.Any(c => W113Code(c, "60156") && !c.Exhausted && c.Counters > 0 && !IsTextBlanked(c)));

        public Card W113OfferRobbieResponse(PlayerState dealtTo, Card dealtCard)
        {
            if (_w113RobbieResolving || GameEnded || dealtTo == null || dealtCard == null)
                return dealtCard;
            PlayerState owner = PlayersInPlayerOrder().FirstOrDefault(p => p != null && !p.Defeated &&
                p.Play.Any(c => W113Code(c, "60156") && !c.Exhausted && c.Counters > 0 && !IsTextBlanked(c)));
            if (owner == null) return dealtCard;
            Card robbie = owner.Play.First(c => W113Code(c, "60156"));
            bool use;
            using (As(owner))
                use = W113Ask("로비 로버트슨",
                    Josa.QIga(dealtTo.Label) + " 뒷면 조우 카드를 받았습니다. 로비 로버트슨을 소진하고 체력 카운터 1개를 제거해 그 카드를 보겠습니까?",
                    "60156", "본다");
            if (!use) return dealtCard;
            robbie.Exhausted = true;
            Say($"로비 로버트슨: {dealtTo.Label}의 뒷면 조우 카드는 '{dealtCard.Name}'입니다.");
            bool discard;
            using (As(owner))
                discard = W113Ask("로비 로버트슨",
                    "그 카드를 버리고 " + dealtTo.Label + "에게 다른 뒷면 조우 카드를 나눠주겠습니까?",
                    "60156", "교체한다");
            W113RemoveStamina(robbie, 1, "로비 로버트슨");
            if (!discard || GameEnded) return dealtCard;
            dealtTo.FacedownEncounters.Remove(dealtCard);
            DealtEncounterCards.Remove(dealtCard);
            ResetCard(dealtCard);
            ToEncounterDiscard(dealtCard);
            Card top = TopEncounter();
            if (top == null) return null;
            top.Zone = Zone.SetAside;
            top.FaceDown = true;
            _w113RobbieResolving = true;
            try { dealtTo.FacedownEncounters.Add(top); }
            finally { _w113RobbieResolving = false; }
            Say($"로비 로버트슨: {dealtTo.Label}에게 다른 뒷면 조우 카드를 나눠줍니다.");
            Ui.Refresh();
            return top;
        }

        /// <summary>
        /// Wave 11 중앙 검수 — 베티 브랜트(60154) 난입: 부스트 카드가 뒤집힐 때
        /// 소진하고 체력 카운터 1개를 제거해 그 카드의 부스트 아이콘·능력을 취소하고
        /// 활성화하는 적에게 다른 부스트 카드 1장을 준다. DrawBoostCards에서
        /// 추가 부스트를 다 뽑은 뒤, 아이콘 합산 전에 부른다.
        /// </summary>
        /// <returns>구간22 재검수 P1 — 교체로 새로 공개된 부스트 카드(없으면 null).
        /// 호출부가 그 카드에도 레이스·목표 확보·아이콘 취소 창을 열고 추가 부스트를 뽑는다.</returns>
        public Card W113OfferBettyBoost()
        {
            if (GameEnded || BoostCards.Count == 0) return null;
            foreach (PlayerState owner in PlayersInPlayerOrder().Where(p => p != null && !p.Defeated).ToList())
            {
                Card betty = owner.Play.FirstOrDefault(c => W113Code(c, "60154") &&
                                                            !c.Exhausted && c.Counters > 0 && !IsTextBlanked(c));
                if (betty == null) continue;
                using (As(owner))
                {
                    Card pick = null;
                    if (BoostCards.Count == 1)
                    {
                        if (!W113Ask("베티 브랜트",
                                "부스트 카드 '" + Josa.QIga(BoostCards[0].Name) + " 뒤집혔습니다. 베티 브랜트를 소진하고 체력 카운터 1개를 제거해 그 부스트를 취소하고 다른 부스트 카드 1장을 주겠습니까?",
                                "60154", "취소하고 교체한다"))
                            continue;
                        pick = BoostCards[0];
                    }
                    else
                    {
                        var prompt = new ChoicePrompt
                        {
                            Title = "베티 브랜트",
                            Message = "부스트 카드가 뒤집혔습니다. 베티 브랜트를 소진하고 체력 카운터 1개를 제거해 취소할 부스트 카드를 고르세요. 활성화하는 적은 다른 부스트 카드 1장을 받습니다.",
                            PreviewCode = "60154",
                            CancelLabel = "넘어간다",
                            Mode = ChoiceMode.Interrupt
                        };
                        foreach (Card b in BoostCards) prompt.Add(b.Name + " (부스트 아이콘 " + b.Def.Boost + ")", b);
                        int i = Choose(prompt);
                        if (i < 0 || i >= prompt.Options.Count) continue;
                        pick = (Card)prompt.Options[i].Tag;
                    }
                    betty.Exhausted = true;
                    BoostCards.Remove(pick);
                    Say("베티 브랜트: '" + pick.Name + "'의 부스트 아이콘과 부스트 능력을 취소합니다.");
                    ToEncounterDiscard(pick);
                    W113RemoveStamina(betty, 1, "베티 브랜트");
                    // 구간63 E5 — 교체 카드 지급도 대중의 지지 대체 대상이다.
                    if (W113TryPublicSupportReplace(BoostActivatingEnemy ?? Villain))
                    {
                        Ui.Refresh();
                        return null;
                    }
                    Card replacement = TopEncounter();
                    if (replacement != null)
                    {
                        BoostCards.Add(replacement);
                        Say("베티 브랜트: 활성화하는 적이 다른 부스트 카드 1장을 받습니다.");
                        // 정리 3단계 항목12 — 교체 부스트도 주어진 카드라 하늘 높이 제시
                        // (암약이면 LastBoostKind가 걸러 낸다). 반환값이 교체 후 카드다.
                        replacement = W97OfferUpUpAway(LastBoostKind, replacement, BoostCards,
                            BoostActivatingEnemy);
                    }
                    Ui.Refresh();
                    return replacement;   // 베티는 소진됐으므로 이번 부스트 공개에서는 한 번만
                }
            }
            return null;
        }

        /// <summary>
        /// Wave 11 중앙 검수 — 대중의 지지 높음 면(60163b) 난입: 적이 뒷면 부스트 카드를
        /// 받을 때 대신 지지 카운터 1[per_hero]개를 제거한다. 대체했으면 true.
        /// </summary>
        // 구간63 E5 — 공격 개시 시점(DeferAttackBoost)에 대중의 지지로 대체된 장수.
        // 지연 공개(DrawBoostCards)에서 그만큼 새로 뽑지 않게 기록한다.
        public readonly Dictionary<Card, int> W113PublicSupportReplaced = new Dictionary<Card, int>();

        public int W113TakePublicSupportReplaced(Card enemy)
        {
            if (enemy == null) return 0;
            int n = W113PublicSupportReplaced.TryGetValue(enemy, out int v) ? v : 0;
            W113PublicSupportReplaced.Remove(enemy);
            return n;
        }

        public bool W113TryPublicSupportReplace(Card enemy)
        {
            if (GameEnded || enemy == null) return false;
            Card support = W113EnvInPlay("60163b");
            if (support == null || IsTextBlanked(support)) return false;
            int cost = PlayerCount;
            if (support.Counters < cost) return false;
            if (!W113Ask("대중의 지지",
                    Josa.QIga(enemy.Name) + " 뒷면 부스트 카드를 받으려 합니다. 대신 대중의 지지에서 지지 카운터 " +
                    cost + "개를 제거하겠습니까? (지지 카운터 " + support.Counters + "개)",
                    "60163b", "카운터를 제거한다 — 뒷면 부스트 없음"))
                return false;
            support.Counters -= cost;
            Say("대중의 지지: 지지 카운터 " + cost + "개를 제거해 뒷면 부스트 카드를 주지 않습니다. (지지 카운터 " +
                support.Counters + "개)");
            Ui.Refresh();
            return true;
        }

        /// <summary>
        /// 투옥됨(60150)은 [[공격]]·[[저지]] 이벤트 플레이를 막는다.
        /// 항목25 — 베어 허그(60164)는 플레이를 막지 않는다. 원문 강제 난입
        /// ("저지하거나 공격하려 할 때, 대신 악력 카운터 1개 제거")대로 이벤트를
        /// 내고 비용을 낸 뒤, 효과 해결 대신 카운터가 준다
        /// (W113TryBearHugEvent, ExecuteCard 진입 지점).
        /// </summary>
        public string W113PlayBlock(Card card)
        {
            if (card == null || card.Def == null || card.Def.Kind != CardType.Event) return null;
            if (!HasTrait(card, "Attack") && !HasTrait(card, "Thwart")) return null;
            if (Play.Any(c => W113Code(c, "60150") && !IsTextBlanked(c)))
                return "투옥됨: 저지하거나 공격할 수 없어 [[공격]]·[[저지]] 이벤트를 플레이할 수 없습니다.";
            return null;
        }

        /// <summary>
        /// 항목25 — 베어 허그(60164) 강제 난입(이벤트): [[공격]]·[[저지]] 이벤트를
        /// 플레이해 비용을 낸 뒤 효과 대신 악력 카운터 1개를 제거한다.
        /// true면 이벤트 효과는 해결되지 않고 카드는 버려진다(플레이한 카드로
        /// 취급해 "플레이한 뒤" 반응은 주문 시전 취소 경로와 같이 격발한다).
        /// </summary>
        public bool W113TryBearHugEvent(Card card)
        {
            if (card == null || card.Def == null || card.Def.Kind != CardType.Event) return false;
            if (!HasTrait(card, "Attack") && !HasTrait(card, "Thwart")) return false;
            if (Identity == null) return false;
            if (!W113TryBearHug(Identity)) return false;
            Say($"베어 허그: {card.Name}의 효과 대신 악력 카운터가 줄어듭니다.");
            return true;
        }

        /// <summary>
        /// Wave 11 중앙 검수 — 바론 제모(60145): 위협이 놓인 동료는 본문이 비어 있는
        /// [[속은]] 하수인으로 취급한다(SCH = 기본 THW, 결과 피해 없음 — AsMinion 공용 경로).
        /// 제모가 없거나 위협이 사라지면 동료로 돌아온다. RefreshGrantedTraits에서 동기화한다.
        /// </summary>
        public void W113SyncDeceivedAllies()
        {
            if (GameEnded) return;
            bool zemo = Minions.Any(m => W113Code(m, "60145") && !IsTextBlanked(m));
            if (zemo)
            {
                foreach (PlayerState owner in Players.Where(p => p != null).ToList())
                {
                    foreach (Card ally in owner.Play.Where(c => c.Def != null &&
                        c.Def.Kind == CardType.Ally && c.Threat > 0).ToList())
                    {
                        owner.Play.Remove(ally);
                        ally.AsMinion = true;
                        ally.EngagedWith = owner;
                        if (!ally.GrantedTraits.Contains("Deceived")) ally.GrantedTraits.Add("Deceived");
                        if (!Minions.Contains(ally)) Minions.Add(ally);
                        Say("바론 제모: '" + Josa.QEun(ally.Name) + " 위협이 놓여 [[속은]] 하수인으로 취급합니다.");
                    }
                }
            }
            foreach (Card m in Minions.Where(m => m.AsMinion && m.Def != null &&
                m.Def.Kind == CardType.Ally && m.GrantedTraits.Contains("Deceived") &&
                (!zemo || m.Threat <= 0)).ToList())
            {
                Minions.Remove(m);
                m.AsMinion = false;
                m.EngagedWith = null;
                m.GrantedTraits.Remove("Deceived");
                PlayerState owner = m.Owner != null && Players.Contains(m.Owner) ? m.Owner : Active;
                m.Zone = Zone.Play;
                if (owner != null && !owner.Play.Contains(m)) owner.Play.Add(m);
                Say("바론 제모: '" + Josa.QIga(m.Name) + " 동료로 돌아옵니다.");
            }
        }

        /// <summary>하수인 격파 뒤 — 래프트 탈옥 위협 제거, 대중의 지지, 경찰 격파 효과.</summary>
        public void W113AfterMinionDefeated(Card minion)
        {
            if (minion == null || GameEnded) return;
            // 구간63 A2 — 바론 제모(60145)가 격파되면 [[속은]] 동료가 즉시 돌아온다.
            W113SyncDeceivedAllies();
            if (MainScheme != null && W113Code(MainScheme, "60142b") && !IsTextBlanked(MainScheme))
            {
                int remove = HasTrait(minion, "Elite") ? 2 : 1;
                Say($"래프트 탈옥: 하수인이 격파되어 메인 음모에서 위협 {remove}개를 제거합니다.");
                RemoveThreat(MainScheme, remove, "래프트 탈옥", ThreatRemovalSource.Encounter);
            }
            Card support = W113EnvInPlay("60163a") ?? W113EnvInPlay("60163b");
            if (support != null && !IsTextBlanked(support))
            {
                support.Counters++;
                Say($"대중의 지지: 하수인이 격파되어 지지 카운터 1개를 놓습니다. (지지 카운터 {support.Counters}개)");
            }
            Ui.Refresh();
        }

        /// <summary>동료가 플레이를 떠날 때 — 가게 주인(60139) 위협 4.</summary>
        public void W113AfterAllyLeavesPlay(Card ally)
        {
            if (!W113Code(ally, "60139") || GameEnded) return;
            PlayerState owner = ally.Owner ?? Active;
            Card scheme = W113MainSchemeFor(owner);
            if (scheme != null)
            {
                Say("가게 주인: 동료가 플레이를 떠나 메인 음모에 위협 4개를 놓습니다.");
                PlaceThreat(scheme, 4, "가게 주인");
                W113SyncProtectionThreat();
            }
        }

        /// <summary>캐릭터가 플레이에 들어온 뒤 — 빨래널기(60136b).</summary>
        public void W113AfterCharacterEntersPlay(Card card)
        {
            if (card == null || GameEnded || !IsW113ProtectionScenario) return;
            // 큰 변경 2 — 빨래널기(60136b) 강제 반응도 공개 중에는 연기 큐로.
            if (IsRevealing)
            {
                DeferOtherAllyEnterReaction("빨래널기", card, true,
                    () => W113AfterCharacterEntersPlayCore(card));
                return;
            }
            W113AfterCharacterEntersPlayCore(card);
        }

        private void W113AfterCharacterEntersPlayCore(Card card)
        {
            if (card == null || GameEnded || !IsW113ProtectionScenario) return;
            PlayerState owner = W113PlayAreaOwner(card);
            Card scheme = owner != null ? W113MainSchemeFor(owner) : null;
            if (scheme == null || !W113Code(scheme, "60136b") || IsTextBlanked(scheme)) return;
            if (card.Def.Kind != CardType.Ally && card.Def.Kind != CardType.Minion) return;
            // 구간62 E10 — 실제로 플레이에 들어온 캐릭터만(진입 능력으로 이미 떠났으면 제외).
            bool inPlay = card.Def.Kind == CardType.Minion
                ? Minions.Contains(card)
                : Players.Any(p => p.Play.Contains(card));
            if (!inPlay) return;
            Say($"빨래널기: 캐릭터가 플레이에 들어와 '{card.Name}'에게 피해 1점을 주고 위협 1개를 놓습니다.");
            DealDamage(card, 1, false, "빨래널기");
            PlaceThreat(scheme, 1, "빨래널기");
            W113SyncProtectionThreat();
        }

        /// <summary>장착물/업그레이드가 들어온 뒤 — 전당포 대결(60137b).</summary>
        public void W113AfterAttachmentOrUpgradeEntersPlay(Card card)
        {
            if (card == null || GameEnded || !IsW113ProtectionScenario) return;
            PlayerState owner = W113PlayAreaOwner(card) ??
                (card.Host != null ? W113PlayAreaOwner(card.Host) : null);
            Card scheme = owner != null ? W113MainSchemeFor(owner) : null;
            if (scheme == null || !W113Code(scheme, "60137b") || IsTextBlanked(scheme)) return;
            Say("전당포 대결: 장착물/업그레이드가 플레이에 들어와 위협 1개를 놓습니다.");
            PlaceThreat(scheme, 1, "전당포 대결");
            W113SyncProtectionThreat();
        }

        /// <summary>초과 피해 — 도자기 가게의 황소(60135b).</summary>
        public void W113ExcessDamageDealt(Card target, int excess, PlayerState capturedOwner = null)
        {
            if (target == null || excess <= 0 || GameEnded || !IsW113ProtectionScenario) return;
            bool isAlly = target.Def != null && target.Def.Kind == CardType.Ally;
            bool isMinion = target.Def != null && target.Def.Kind == CardType.Minion;
            if (!isAlly && !(W113Expert && isMinion)) return;
            // 구간62 — 격파 뒤에는 영역 판정이 사라질 수 있어 캡처한 주인을 우선한다.
            PlayerState owner = capturedOwner ?? W113PlayAreaOwner(target) ??
                (target.EngagedWith ?? Active);
            Card scheme = W113MainSchemeFor(owner);
            if (scheme == null || !W113Code(scheme, "60135b") || IsTextBlanked(scheme)) return;
            Say($"도자기 가게의 황소: 초과 피해 {excess}점만큼 이 음모에 위협을 놓습니다.");
            PlaceThreat(scheme, excess, "도자기 가게의 황소");
            W113SyncProtectionThreat();
        }

        /// <summary>격파 뒤 — 피자 한 조각(60138b) 치료+위협.</summary>
        public void W113AfterCharacterDefeated(Card defeater, Card defeated)
        {
            if (defeater == null || GameEnded || !IsW113ProtectionScenario) return;
            PlayerState owner = W113PlayAreaOwner(defeater);
            Card scheme = owner != null ? W113MainSchemeFor(owner) : null;
            if (scheme == null || !W113Code(scheme, "60138b") || IsTextBlanked(scheme)) return;
            Say($"피자 한 조각: '{defeater.Name}'의 피해 1점을 치료하고 위협 1개를 놓습니다.");
            Heal(defeater, 1);
            PlaceThreat(scheme, 1, "피자 한 조각");
            W113SyncProtectionThreat();
        }

        /// <summary>조우 카드 공개 시작 — 츄리닝 끼운 하수인, 캠페인 동료 메리 뒤집기.</summary>
        public void W113OnEncounterRevealed(Card card, PlayerState revealer)
        {
            if (card == null || card.Def == null || GameEnded) return;
            // 츄리닝 마피아(60204): 츄리닝 하수인 공개 뒤 끼운 하수인 공개
            if (card.Def.Kind == CardType.Minion && HasTrait(card, "Tracksuit"))
            {
                Card scheme = SideSchemes.FirstOrDefault(s => W113Code(s, "60204") && !IsTextBlanked(s));
                if (scheme != null && scheme.Attachments.Count > 0)
                {
                    Card tucked = scheme.Attachments[0];
                    scheme.Attachments.Remove(tucked);
                    tucked.Host = null;
                    Say($"츄리닝 마피아: 끼워 둔 하수인 {Josa.QEul(tucked.Name)} 공개합니다.");
                    using (As(revealer ?? Active)) PutMinion(tucked, true);
                }
            }
            // 캠페인 동료 메리 뒤집기
            Card mary = AllPlay.FirstOrDefault(c => W113Code(c, "60210a") || W113Code(c, "60210b"));
            if (mary != null && revealer != null && W113PlayAreaOwner(mary) == revealer)
            {
                bool flip = (W113Code(mary, "60210a") && card.Def.Kind == CardType.Minion) ||
                            (W113Code(mary, "60210b") && card.Def.Kind == CardType.SideScheme);
                if (flip)
                {
                    mary.Damage = 0;
                    mary.Def = CardDatabase.Get(W113Code(mary, "60210a") ? "60210b" : "60210a");
                    mary.MaxHp = mary.Def.Hp;
                    Say($"메리: 모든 피해를 제거하고 '{mary.Name}' 면으로 뒤집힙니다.");
                }
            }
            Ui.Refresh();
        }
    }
}
