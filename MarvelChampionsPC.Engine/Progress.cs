using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace MarvelChampionsPC.Engine
{
    /// <summary>영웅 한 명 × 시나리오 하나의 클리어 기록.</summary>
    public sealed class ScenarioClearRecord
    {
        /// <summary>스커미시(맨션 어택)/루키(로키)로 깼는가 — 결정 사안 5·6.</summary>
        public bool Low { get; set; }
        /// <summary>일반 난이도로 깼는가. 난이도별 기록은 따로 남긴다.</summary>
        public bool Normal { get; set; }
        /// <summary>전문가(익스) 난이도로 깼는가.</summary>
        public bool Expert { get; set; }
        /// <summary>히로익(맨션 어택·로키)으로 깼는가 — 결정 사안 5·6.</summary>
        public bool Heroic { get; set; }
        /// <summary>난이도별 최단 클리어 턴수(0 = 기록 없음).</summary>
        public int LowBestTurns { get; set; }
        public int NormalBestTurns { get; set; }
        public int ExpertBestTurns { get; set; }
        public int HeroicBestTurns { get; set; }
        /// <summary>최단 기록을 세운 덱 이름(표시용).</summary>
        public string LowBestDeck { get; set; } = "";
        public string NormalBestDeck { get; set; } = "";
        public string ExpertBestDeck { get; set; } = "";
        public string HeroicBestDeck { get; set; } = "";
        /// <summary>향후 캠페인 진행도 — 이 영웅으로 이 시나리오까지 진행한 캠페인 단계.</summary>
        public int CampaignStage { get; set; }
        /// <summary>향후 캠페인 클리어 횟수.</summary>
        public int CampaignWins { get; set; }

        // 익스트림 클리어는 기록에서 제외한다(기존 결정 유지).
        public bool IsCleared(Difficulty d) =>
            d == Difficulty.Low ? Low :
            d == Difficulty.Expert ? Expert :
            d == Difficulty.Heroic ? Heroic :
            d == Difficulty.Extreme ? false : Normal;

        public int BestTurns(Difficulty d) =>
            d == Difficulty.Low ? LowBestTurns :
            d == Difficulty.Expert ? ExpertBestTurns :
            d == Difficulty.Heroic ? HeroicBestTurns :
            d == Difficulty.Extreme ? 0 : NormalBestTurns;

        /// <summary>어느 난이도로든 깼는가(해금 조건용).</summary>
        public bool AnyClear => Low || Normal || Expert || Heroic;

        /// <summary>전문가 이상으로 깼는가 — 히로익 클리어도 전문가 보상·해금에 포함한다.</summary>
        public bool ExpertOrHeroic => Expert || Heroic;

        /// <summary>
        /// 화면에 보여 줄 클리어 기록 — 상위 2개 난이도만(결정 사안 5·6 공통).
        /// 난이도가 3개(렉킹 크루)·4개(맨션 어택·로키)인 시나리오도 마찬가지다.
        /// 표시 순서는 낮은 난이도부터다.
        /// </summary>
        public List<(Difficulty Difficulty, int BestTurns)> TopTwoRecords()
        {
            var all = new List<(Difficulty, int)>();
            foreach (Difficulty d in new[] { Difficulty.Low, Difficulty.Normal, Difficulty.Expert, Difficulty.Heroic, Difficulty.Extreme })
                if (IsCleared(d)) all.Add((d, BestTurns(d)));
            return all.OrderByDescending(x => DifficultyRules.Rank(x.Item1))
                      .Take(2)
                      .OrderBy(x => DifficultyRules.Rank(x.Item1))
                      .ToList();
        }

        public ScenarioClearRecord Clone()
        {
            return new ScenarioClearRecord
            {
                Low = Low, Normal = Normal, Expert = Expert, Heroic = Heroic,
                LowBestTurns = LowBestTurns, NormalBestTurns = NormalBestTurns,
                ExpertBestTurns = ExpertBestTurns, HeroicBestTurns = HeroicBestTurns,
                LowBestDeck = LowBestDeck, NormalBestDeck = NormalBestDeck,
                ExpertBestDeck = ExpertBestDeck, HeroicBestDeck = HeroicBestDeck,
                CampaignStage = CampaignStage, CampaignWins = CampaignWins
            };
        }
    }

    /// <summary>영웅 한 명의 진행도(시나리오별 기록 + 캠페인 진행도).</summary>
    public sealed class HeroProgress
    {
        public Dictionary<string, ScenarioClearRecord> Scenarios { get; } =
            new Dictionary<string, ScenarioClearRecord>(StringComparer.Ordinal);
        /// <summary>캠페인 키 → 진행 단계(향후 캠페인 모드용).</summary>
        public Dictionary<string, int> Campaigns { get; } =
            new Dictionary<string, int>(StringComparer.Ordinal);
        /// <summary>v1.9.0 — 레드 스컬의 부상 캠페인 저장(영웅마다 하나).</summary>
        public CampaignSave Campaign { get; set; }

        public ScenarioClearRecord Record(string scenarioKey)
        {
            if (!Scenarios.TryGetValue(scenarioKey, out ScenarioClearRecord rec))
            {
                rec = new ScenarioClearRecord();
                Scenarios[scenarioKey] = rec;
            }
            return rec;
        }
    }

    /// <summary>플레이어 한 명의 레드 스컬 캠페인 기록(업그레이드·구출 동료·의무). 룰북대로 각자 따로 받는다.</summary>
    public sealed class CampaignPlayerRecord
    {
        public List<string> Upgrades { get; set; } = new List<string>();
        public List<string> Allies { get; set; } = new List<string>();
        public List<string> Obligations { get; set; } = new List<string>();
        public CampaignPlayerRecord Clone() => new CampaignPlayerRecord
        {
            Upgrades = new List<string>(Upgrades),
            Allies = new List<string>(Allies),
            Obligations = new List<string>(Obligations)
        };
    }

    /// <summary>
    /// v1.9.13 — 캠페인 단계별 클리어 스냅샷.
    /// 그 단계를 깨고 난 직후의 상태(남은 체력·지연 카운터·캠페인 카드·의무·구출 동료)를 담아 둔다.
    /// '초기화'로 k번 빌런부터 되돌릴 때 k-1 단계 스냅샷을 그대로 복원한다.
    /// </summary>
    public sealed class CampaignSnapshot
    {
        /// <summary>이 스냅샷을 남긴 단계(1~5) = 그때까지 클리어한 시나리오 수.</summary>
        public int Stage { get; set; }
        /// <summary>그 단계를 마쳤을 때의 남은 체력(-1 = 기록 없음).</summary>
        public int Hp { get; set; } = -1;
        /// <summary>그 단계까지 기록된 지연 카운터.</summary>
        public int DelayCounters { get; set; }
        /// <summary>그 단계까지 덱에 들어간 캠페인 전용 카드(업그레이드).</summary>
        public List<string> Upgrades { get; set; } = new List<string>();
        /// <summary>그 단계까지 덱에 섞인 의무 카드.</summary>
        public List<string> Obligations { get; set; } = new List<string>();
        /// <summary>그 단계까지 데려가는 구출 동료.</summary>
        public List<string> Allies { get; set; } = new List<string>();
        /// <summary>v2.0 P5 — 듀오 캠페인의 플레이어별 남은 체력(1P, 2P 순서). 비어 있으면 1인 기록이다.</summary>
        public List<int> PartyHp { get; set; } = new List<int>();
        /// <summary>플레이어별 기록(영웅 키 → 업그레이드·동료·의무).</summary>
        public Dictionary<string, CampaignPlayerRecord> Players { get; set; } =
            new Dictionary<string, CampaignPlayerRecord>(StringComparer.Ordinal);

        public CampaignSnapshot Clone()
        {
            var c = new CampaignSnapshot
            {
                Stage = Stage, Hp = Hp, DelayCounters = DelayCounters,
                Upgrades = new List<string>(Upgrades), Obligations = new List<string>(Obligations),
                Allies = new List<string>(Allies), PartyHp = new List<int>(PartyHp)
            };
            foreach (KeyValuePair<string, CampaignPlayerRecord> kv in Players)
                if (kv.Value != null) c.Players[kv.Key] = kv.Value.Clone();
            return c;
        }
    }

    /// <summary>
    /// 레드 스컬의 부상 캠페인 저장 — 영웅마다 하나.
    /// 원작 캠페인 기록처럼 진행 단계·남은 체력·지연 카운터·캠페인 전용 카드를 담는다.
    /// </summary>
    public sealed class CampaignSave
    {
        /// <summary>캠페인 키("redskull").</summary>
        public string Key { get; set; } = "redskull";
        /// <summary>클리어한 시나리오 수(0~5). 다음에 할 수 있는 시나리오 = Stage+1.</summary>
        public int Stage { get; set; }
        /// <summary>직전 시나리오를 마쳤을 때의 남은 체력(-1 = 기록 없음). 익스퍼트 캠페인에서 이월한다.</summary>
        public int Hp { get; set; } = -1;
        /// <summary>업소빙 맨 시나리오에서 기록한 메인 음모의 지연 카운터(레드 스컬 셋업에 쓴다).</summary>
        public int DelayCounters { get; set; }
        /// <summary>캠페인을 끝까지 깼는가.</summary>
        public bool Completed { get; set; }
        /// <summary>v3.11 — 익스퍼트 캠페인 패배(원작: 마지막 시나리오 패배 = 캠페인 패배).</summary>
        public bool Failed { get; set; }
        /// <summary>
        /// v3.15.3 — 이 캠페인을 '익스퍼트 캠페인 모드'로 하는가.
        /// 1단계(첫 빌런) 시작 때 한 번만 묻고 저장한다(빌런 난이도와 별개).
        /// null = 아직 정하지 않은 구버전 세이브 — 그때는 빌런 난이도를 따른다.
        /// </summary>
        public bool? ExpertCampaign { get; set; }
        /// <summary>v3.16.40 — 캠페인 빌런 난이도 고정값(true=익스퍼트, false=스탠다드, null=아직 정하지 않음). 처음 시작 때 정해 캠페인 내내 유지한다.</summary>
        public bool? VillainExpert { get; set; }
        /// <summary>v3.11 — 캠페인 로그에 기록한 실험용 무기(부착물) 코드.</summary>
        public List<string> Experiments { get; set; } = new List<string>();
        /// <summary>v3.11 — 졸라에서 히드라 감옥 아래 남은 동료(캠페인에서 사용 불가).</summary>
        public List<string> RemovedAllies { get; set; } = new List<string>();
        /// <summary>v3.11 — 졸라 승리 때 적과 교전 중이던 플레이어 번호(0~3).</summary>
        public List<int> Engaged { get; set; } = new List<int>();
        /// <summary>덱에 추가된 캠페인 전용 카드 코드(기술 업그레이드·기본/개량 업그레이드·구출 동료).</summary>
        public List<string> Upgrades { get; set; } = new List<string>();
        /// <summary>익스퍼트 캠페인에서 덱에 넣은 의무 카드 코드.</summary>
        public List<string> Obligations { get; set; } = new List<string>();
        /// <summary>3번(태스크마스터)에서 구출해 다음 시나리오로 데려가는 동료 카드 코드.</summary>
        public List<string> Allies { get; set; } = new List<string>();
        /// <summary>
        /// v2.0 P5 (D-1) — 이 슬롯이 **듀오 캠페인**으로 진행되었는가.
        /// 듀오 캠페인은 1P(먼저 고른 영웅)의 슬롯 하나에 저장하되, 1P 가 솔로로 진행 중인
        /// 캠페인(Stage &gt; 0 · Duo=false)이면 2인 캠페인을 시작할 수 없다.
        /// </summary>
        public bool Duo { get; set; }
        /// <summary>
        /// v2.0 P5 — 듀오 캠페인의 플레이어별 남은 체력(1P, 2P 순서).
        /// 1인 값은 <see cref="Hp"/> 와 같고, 익스퍼트 캠페인의 체력 이월은 이 값을 플레이어별로 쓴다.
        /// </summary>
        public List<int> PartyHp { get; set; } = new List<int>();
        /// <summary>
        /// v1.9.13 — 단계(1~5)별 클리어 스냅샷. '초기화'로 그 단계부터 되돌릴 때 쓴다.
        /// 구버전 progress.json 에는 이 항목이 없으므로 비어 있을 수 있다(그때는 단계만 되돌린다).
        /// </summary>
        public Dictionary<int, CampaignSnapshot> Snapshots { get; set; } = new Dictionary<int, CampaignSnapshot>();
        /// <summary>플레이어별 기록(영웅 키 → 업그레이드·구출 동료·의무). 위 Upgrades 등은 슬롯 주인(1P) 사본.</summary>
        public Dictionary<string, CampaignPlayerRecord> Players { get; set; } =
            new Dictionary<string, CampaignPlayerRecord>(StringComparer.Ordinal);

        public CampaignPlayerRecord RecordFor(string playerKey)
        {
            if (string.IsNullOrEmpty(playerKey)) playerKey = "";
            if (!Players.TryGetValue(playerKey, out CampaignPlayerRecord r) || r == null)
            {
                r = new CampaignPlayerRecord();
                Players[playerKey] = r;
            }
            return r;
        }

        public CampaignPlayerRecord FindRecord(string playerKey)
        {
            if (string.IsNullOrEmpty(playerKey)) return null;
            return Players.TryGetValue(playerKey, out CampaignPlayerRecord r) ? r : null;
        }

        /// <summary>구형식 필드를 슬롯 주인 기록과 맞춘다.</summary>
        public void SyncLegacy(string ownerKey)
        {
            CampaignPlayerRecord r = FindRecord(ownerKey);
            if (r == null) return;
            Upgrades = new List<string>(r.Upgrades);
            Allies = new List<string>(r.Allies);
            Obligations = new List<string>(r.Obligations);
        }

        public CampaignSave Clone()
        {
            var copy = new CampaignSave
            {
                Key = Key, Stage = Stage, Hp = Hp, DelayCounters = DelayCounters, Completed = Completed,
                Duo = Duo, Failed = Failed, ExpertCampaign = ExpertCampaign, VillainExpert = VillainExpert,
                Upgrades = new List<string>(Upgrades), Obligations = new List<string>(Obligations),
                Experiments = new List<string>(Experiments), RemovedAllies = new List<string>(RemovedAllies),
                Engaged = new List<int>(Engaged),
                Allies = new List<string>(Allies), PartyHp = new List<int>(PartyHp)
            };
            foreach (KeyValuePair<string, CampaignPlayerRecord> kv in Players)
                if (kv.Value != null) copy.Players[kv.Key] = kv.Value.Clone();
            foreach (KeyValuePair<int, CampaignSnapshot> kv in Snapshots)
                if (kv.Value != null) copy.Snapshots[kv.Key] = kv.Value.Clone();
            return copy;
        }
    }

    /// <summary>캠페인 '초기화' 결과 — 몇 단계로 되돌렸고, 스냅샷으로 정확히 복원했는지.</summary>
    public sealed class CampaignRollback
    {
        /// <summary>되돌리기를 실제로 수행했는가.</summary>
        public bool Applied { get; set; }
        /// <summary>되돌린 뒤의 단계(0~4).</summary>
        public int Stage { get; set; }
        /// <summary>되돌린 단계의 스냅샷이 있어 체력·카드까지 복원했는가.</summary>
        public bool SnapshotRestored { get; set; }
        /// <summary>되돌린 단계의 스냅샷이 파일에 있었는가(구버전 세이브에서는 false).</summary>
        public bool SnapshotExisted { get; set; }
    }

    /// <summary>캠페인 시나리오 승리의 결과 — 다음에 고를 보상 종류.</summary>
    public enum CampaignRewardKind
    {
        None,
        /// <summary>1번(크로스본즈) 클리어 — 기술 업그레이드 4종 중 택1.</summary>
        Tech,
        /// <summary>2번(업소빙 맨) 클리어 — 기본 조건 업그레이드 4종 중 택1.</summary>
        Basic
    }

    public sealed class CampaignVictory
    {
        public bool Applied { get; set; }
        public int Stage { get; set; }
        public int Order { get; set; }
        public bool FirstClearOfStage { get; set; }
        public bool CampaignCompleted { get; set; }
        public CampaignRewardKind Reward { get; set; }
        public List<string> RewardPool { get; } = new List<string>();
        /// <summary>4번 클리어로 기본 업그레이드가 개량판으로 바뀐 카드 설명.</summary>
        public List<string> Improved { get; } = new List<string>();
    }

    /// <summary>progress.json 으로 저장되는 전체 진행도.</summary>
    public sealed partial class ProgressData
    {
        public int Version { get; set; } = 1;
        /// <summary>해금된 시나리오 키 목록(최초에는 라이노 하나).</summary>
        public List<string> UnlockedScenarios { get; set; } = new List<string>();
        /// <summary>해금된 영웅 키 목록(코어 5영웅은 처음부터 해금).</summary>
        public List<string> UnlockedHeroes { get; set; } = new List<string>();
        /// <summary>영웅 키 → 진행도.</summary>
        public Dictionary<string, HeroProgress> Heroes { get; set; } =
            new Dictionary<string, HeroProgress>(StringComparer.Ordinal);
        /// <summary>영웅 팩 키 → 아직 고르지 않은 '택1' 해금 횟수(Wave 확장팩 보상용).</summary>
        public Dictionary<string, int> HeroChoices { get; set; } =
            new Dictionary<string, int>(StringComparer.Ordinal);
        /// <summary>캠페인 키 → 최고 진행 단계(향후 캠페인 저장 필드).</summary>
        public Dictionary<string, int> Campaigns { get; set; } =
            new Dictionary<string, int>(StringComparer.Ordinal);
        /// <summary>Wave 1 영웅 택1 보상 중 이미 지급한 횟수(코어 빌런 서로 다른 익스 클리어 수와 맞춘다).</summary>
        public int Wave1ChoiceGrants { get; set; }
        /// <summary>v1.8.0 — 그린 고블린·렉킹 크루 보상으로 지급한 영웅 택1 횟수(최대 4).</summary>
        public int Wave1bChoiceGrants { get; set; }
        /// <summary>v1.9.0 — 레드 스컬 익스 클리어 보상으로 지급한 영웅 택1 횟수(최대 2).</summary>
        public int Wave2ChoiceGrants { get; set; }
        /// <summary>
        /// v2.6(Wave 3) — 갤럭시의 수배자들 시나리오를 익스로 깬 서로 다른 영웅 수만큼 지급한
        /// 영웅 팩(스타로드·가모라·드랙스·베놈) 택1 횟수(최대 4).
        /// </summary>
        public int Wave3ChoiceGrants { get; set; }
        /// <summary>
        /// v2.9(Wave 4) — 매드 타이탄의 그림자·더 후드 시나리오를 익스로 깬 서로 다른 영웅 수만큼 지급한
        /// 영웅 팩(네뷸라·워 머신·발키리·비전) 택1 횟수(최대 4).
        /// </summary>
        public int Wave4ChoiceGrants { get; set; }
        /// <summary>
        /// v3.2(Wave 5) — 사악한 동기 시나리오를 익스로 깬 서로 다른 영웅 수만큼 지급한
        /// 영웅 팩(노바·아이언하트·스파이더햄·SP//dr) 택1 횟수(최대 4).
        /// </summary>
        public int Wave5ChoiceGrants { get; set; }
        /// <summary>
        /// v3.12(Wave 6) — 뮤턴트 제네시스 시나리오를 익스로 깬 서로 다른 영웅 수만큼 지급한
        /// 영웅 팩(사이클롭스·피닉스) 택1 횟수.
        /// </summary>
        public int Wave6ChoiceGrants { get; set; }
        /// <summary>v3.16.3 — Wave 7(넥스트 에볼루션) 영웅 팩 보상 사용 횟수.</summary>
        public int Wave7ChoiceGrants { get; set; }
        /// <summary>v3.16.11 — Wave 8(에이지 오브 아포칼립스 박스 + 영웅 팩) 보상 사용 횟수.</summary>
        public int Wave8ChoiceGrants { get; set; }
        /// <summary>Wave 9(에이전트 오브 S.H.I.E.L.D. 박스 + 영웅 팩) 보상 사용 횟수.</summary>
        public int Wave9ChoiceGrants { get; set; }
        /// <summary>Wave 10(시빌 워·신서조이드 스맥다운 + 영웅 팩) 보상 사용 횟수.</summary>
        public int Wave10ChoiceGrants { get; set; }
        /// <summary>Wave 11(악을 두려워 말라 + 영웅 팩) 보상 사용 횟수.</summary>
        public int Wave11ChoiceGrants { get; set; }
        /// <summary>
        /// v1.8.1 — 영웅 택1 보상을 고르지 않고 앱을 끌 경우 다음 실행에서 첫 번째 후보 영웅을 자동 해금하기 위한 안전장치.
        /// 보상이 지급될 때 true 가 되고, 플레이어가 직접 고르면 false 가 된다.
        /// </summary>
        public bool PendingAutoPick { get; set; }
        /// <summary>
        /// 잔존 근사 14(2026-12-26) — 직전 게임 승패(Git Gud 44028 비용 -2 판정).
        /// null이면 기록 없음(첫 게임·구세이브)이라 원문 "지난번 게임에서 이기지
        /// 못했다면"에 해당해 할인을 적용한다.
        /// </summary>
        public bool? LastGameWon { get; set; }
        /// <summary>
        /// 멀티 M-5a — 듀오 캠페인 영웅 쌍. 키는 "캠페인키|호스트(1P) 영웅키",
        /// 값은 [호스트 영웅키, 게스트(2P) 영웅키]다. 캠페인 진행도는 호스트 슬롯
        /// 하나에만 저장되므로, 다음 시나리오 로비에서 2P 영웅을 자동 선택하려면
        /// 쌍 자체를 호스트 진행도에 따로 남겨야 한다. 구세이브에는 없으므로 빈 사전이다.
        /// </summary>
        public Dictionary<string, List<string>> CampaignDuoHeroes { get; set; } =
            new Dictionary<string, List<string>>(StringComparer.Ordinal);
    }

    /// <summary>승리 한 판의 진행도 결과 — 새 기록과 새 해금.</summary>
    public sealed class VictoryReport
    {
        public string HeroKey { get; set; } = "";
        public string HeroKo { get; set; } = "";
        public string ScenarioKey { get; set; } = "";
        public string ScenarioKo { get; set; } = "";
        public Difficulty Difficulty { get; set; }
        public int Turns { get; set; }

        public bool FirstLowClear { get; set; }
        public bool FirstNormalClear { get; set; }
        public bool FirstExpertClear { get; set; }
        public bool FirstHeroicClear { get; set; }
        public bool NewBestLow { get; set; }
        public bool NewBestNormal { get; set; }
        public bool NewBestExpert { get; set; }
        public bool NewBestHeroic { get; set; }

        public int LowBestTurns { get; set; }
        public int NormalBestTurns { get; set; }
        public int ExpertBestTurns { get; set; }
        public int HeroicBestTurns { get; set; }

        /// <summary>이번 승리로 새로 열린 시나리오 키.</summary>
        public List<string> UnlockedScenarios { get; } = new List<string>();

        /// <summary>이번 승리로 새로 해금된 영웅 키.</summary>
        public List<string> UnlockedHeroes { get; } = new List<string>();

        /// <summary>영웅 택1 보상을 기다리고 있는가(승리 화면 안내용).</summary>
        public bool HeroChoicePending { get; set; }

        public bool HasUnlock => UnlockedScenarios.Count > 0;

        public bool Any =>
            FirstLowClear || FirstNormalClear || FirstExpertClear || FirstHeroicClear ||
            NewBestLow || NewBestNormal || NewBestExpert || NewBestHeroic || HasUnlock ||
            UnlockedHeroes.Count > 0 || HeroChoicePending;

        /// <summary>해금된 영웅 이름을 이어 붙인다.</summary>
        public string UnlockHeroNames
        {
            get
            {
                var names = new List<string>();
                foreach (string key in UnlockedHeroes)
                {
                    HeroDeckInfo h = CardDatabase.HeroDeck(key);
                    names.Add(h != null && h.Key == key ? h.Ko : key);
                }
                return string.Join(", ", names);
            }
        }

        /// <summary>"클로, 울트론" 처럼 해금된 시나리오 이름을 이어 붙인다.</summary>
        public string UnlockNames
        {
            get
            {
                var names = new List<string>();
                foreach (string key in UnlockedScenarios)
                {
                    ScenarioInfo sc = CardDatabase.Scenario(key);
                    names.Add(sc != null && sc.Key == key ? sc.Ko : key);
                }
                return string.Join(", ", names);
            }
        }

        /// <summary>해금 알림 문구(없으면 빈 문자열).</summary>
        public string UnlockText => HasUnlock ? "새 시나리오 해금: " + UnlockNames : "";

        /// <summary>난이도 이름 — 기록 배지 표기(스커미시/루키·스탠·익스·히로익).</summary>
        public string DifficultyName => DifficultyRules.BadgeKo(ScenarioKey, Difficulty);

        /// <summary>이번 판 기록 요약 — 상위 2개 난이도만 "익스 8턴 · 히로익 9턴"처럼.</summary>
        public string RecordText
        {
            get
            {
                var rec = new ScenarioClearRecord
                {
                    Low = LowBestTurns > 0, Normal = NormalBestTurns > 0,
                    Expert = ExpertBestTurns > 0, Heroic = HeroicBestTurns > 0,
                    LowBestTurns = LowBestTurns, NormalBestTurns = NormalBestTurns,
                    ExpertBestTurns = ExpertBestTurns, HeroicBestTurns = HeroicBestTurns
                };
                return string.Join(" · ", rec.TopTwoRecords()
                    .Select(x => $"{DifficultyRules.BadgeKo(ScenarioKey, x.Difficulty)} {x.BestTurns}턴"));
            }
        }
    }

    /// <summary>
    /// 진행도·해금 규칙과 영웅별 업적 기록. 순수 로직이라 파일은 <see cref="ProgressStore"/> 가 맡는다.
    /// </summary>
    public sealed partial class Progress
    {
        /// <summary>코어 세트 팩 키 — 이 팩의 영웅은 처음부터 해금된다.</summary>
        public const string CorePack = "core";

        /// <summary>처음부터 해금되는 팩. Wave 확장팩은 여기에 넣지 않는다.</summary>
        public static readonly string[] DefaultUnlockedPacks = { CorePack };

        /// <summary>직접 정의한 해금 규칙(데이터에 없을 때 쓰는 코어 기본값).</summary>
        private static readonly Dictionary<string, string> CoreUnlockRules = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            { "klaw", "rhino" },
            { "ultron", "klaw" },
        };

        public ProgressData Data { get; set; } = new ProgressData();

        /// <summary>승리 기록 후 progress.json 에 바로 저장할지(테스트는 끈다).</summary>
        public bool AutoSave { get; set; } = true;

        public Progress() { }

        public Progress(ProgressData data)
        {
            Data = data ?? new ProgressData();
        }

        // ────────────────────────────────────────── 최초 상태 / 초기화

        /// <summary>최초 진행도 — 라이노만 해금 + 코어 영웅 해금.</summary>
        public static Progress CreateNew()
        {
            var p = new Progress();
            p.ResetToDefault();
            return p;
        }

        /// <summary>progress.json 을 최초 상태로 되돌린다(라이노만 해금).</summary>
        public void ResetToDefault()
        {
            var data = new ProgressData();
            foreach (string hero in DefaultHeroKeys()) data.UnlockedHeroes.Add(hero);
            // v3.9 — 뮤턴트 제네시스 박스 동봉 영웅(콜로서스·섀도우캣)은 박스 시나리오가 없는 동안 함께 해금한다.
            if (Wave6BoxScenariosMissing)
                foreach (string hero in Wave6BundledHeroes)
                    if (!data.UnlockedHeroes.Contains(hero)) data.UnlockedHeroes.Add(hero);
            // 해금 규칙: 캠페인 박스 동봉 영웅(케이블·도미노·비숍·매직·마리아 힐·닉 퓨리)은
            //  박스 첫 시나리오가 열릴 때 함께 해금되고, 단독 영웅 팩(아이스맨·블랙 팬서(슈리)·실크 등)은
            //  해당 웨이브 시나리오 익스 클리어 택1 보상으로만 해금된다. 초기화 시에는 열지 않는다.
            string first = FirstScenarioKey();
            if (!string.IsNullOrEmpty(first)) data.UnlockedScenarios.Add(first);
            Data = data;
        }

        /// <summary>해금이 필요 없는 기본 시나리오(선행 조건이 없는 첫 시나리오).</summary>
        public static string FirstScenarioKey()
        {
            foreach (ScenarioInfo s in CardDatabase.Scenarios)
                if (string.IsNullOrEmpty(UnlockAfterOf(s))) return s.Key;
            return CardDatabase.Scenarios.Count > 0 ? CardDatabase.Scenarios[0].Key : "";
        }

        /// <summary>기본 팩에 속한 영웅(코어 5명).</summary>
        public static List<string> DefaultHeroKeys()
        {
            var list = new List<string>();
            foreach (HeroDeckInfo h in CardDatabase.HeroDecks)
            {
                string pack = string.IsNullOrEmpty(h.Pack) ? CorePack : h.Pack;
                if (Array.IndexOf(DefaultUnlockedPacks, pack) >= 0) list.Add(h.Key);
            }
            if (list.Count == 0)
                foreach (HeroDeckInfo h in CardDatabase.HeroDecks) list.Add(h.Key);
            return list;
        }

        // ────────────────────────────────────────── 해금 상태

        public bool IsHeroUnlocked(string heroKey) => Data.UnlockedHeroes.Contains(heroKey);

        public bool IsScenarioUnlocked(string scenarioKey) => Data.UnlockedScenarios.Contains(scenarioKey);

        /// <summary>
        /// 이 카드를 덱에 쓸 수 있는가 — 카드가 속한 팩(영웅팩·시나리오팩)을 해금해야 쓸 수 있다.
        /// 코어(01xxx)와 재판 통합 카드는 항상 사용 가능(v1.8.1).
        /// </summary>
        public bool IsCardAvailable(string code)
        {
            // 캠페인 전용 카드는 덱 빌딩 풀에 넣지 않는다(캠페인 진행에서만 덱에 들어간다).
            if (!string.IsNullOrEmpty(code) && CardDatabase.All.TryGetValue(code, out CardDef cd) && cd.CampaignOnly) return false;
            string owner = CardDatabase.PackOwner(code);
            if (string.IsNullOrEmpty(owner) || owner == CorePack) return true;
            // 그린 고블린 팩은 시나리오 두 개 중 하나라도 열려 있으면 사용 가능
            if (owner == "gob") return IsScenarioUnlocked("risky_business") || IsScenarioUnlocked("mutagen_formula");
            // v2.6 — 갤럭시의 수배자들 모듈러·캠페인 카드는 캠페인(드랭)이 열리면 사용 가능
            if (owner == "gmw") return PackStarted("gmw");
            // v2.9 — 매드 타이탄의 그림자 · 더 후드의 성향·공용 카드는 그 팩이 열리면 사용 가능
            if (owner == "mts") return PackStarted("mts");
            if (owner == "hood") return PackStarted("hood");
            // v3.2 — 사악한 동기 캠페인 박스의 성향·공용 카드는 첫 시나리오(샌드맨)가 열리면 사용 가능
            if (owner == "sm") return PackStarted("sm");
            // v3.9 — 뮤턴트 제네시스(Wave 6) 성향·공용 카드는 박스가 열리거나, 박스 시나리오가 아직 없는
            //  Wave 6-1 단계에서 동봉 영웅(콜로서스·섀도우캣)이 해금되면 사용 가능하다.
            if (owner == "mut_gen")
                return PackStarted("mut_gen") || Wave6BoxScenariosMissing ||
                       IsHeroUnlocked("colossus") || IsHeroUnlocked("shadowcat");
            // v3.15 — 모조매니아 시나리오 팩(모듈러·롱샷)은 팩의 시나리오 중 하나라도 열리면 사용 가능.
            if (owner == "mojo") return PackStarted("mojo");
            // Wave 9 — 트릭스터 테이크오버 시나리오 팩은 팩의 시나리오 중 하나라도 열리면 사용 가능.
            if (owner == "tt") return PackStarted("tt");
            // v3.16 — 넥스트 에볼루션 성향·공용 카드는 박스가 열리거나, 박스 시나리오가 아직 없는 Wave 7-1에서
            //  동봉 영웅(케이블·도미노)이 해금되면 사용 가능하다.
            if (owner == "next_evol")
                return PackStarted("next_evol") || Wave7BoxScenariosMissing ||
                       IsHeroUnlocked("cable") || IsHeroUnlocked("domino");
            // v3.16.9 — 에이지 오브 아포칼립스 성향·기본 카드는 박스 시나리오가 아직 없으므로
            //  동봉 영웅(비숍·매직)이 해금되면 사용 가능하다.
            if (owner == "aoa")
                return PackStarted("aoa") || Wave8BoxScenariosMissing ||
                       IsHeroUnlocked("bishop") || IsHeroUnlocked("magik");
            // v3.16.14 — 에이전트 오브 S.H.I.E.L.D. 성향·기본 카드는 박스가 열리면 사용 가능하다.
            if (owner == "aos")
                return PackStarted("aos") || Wave9BoxScenariosMissing ||
                       IsHeroUnlocked("maria-hill") || IsHeroUnlocked("nick-fury");
            // Wave 10 — 시빌 워 성향·기본 카드는 박스가 열리면(첫 시나리오 해금) 사용 가능하다.
            if (owner == "cw")
                return PackStarted("cw") ||
                       IsHeroUnlocked("tigra") || IsHeroUnlocked("hulkling");
            // Wave 10 — 신서조이드 스맥다운 성향·기본 카드는 팩이 열리면 사용 가능하다.
            if (owner == "synthezoid") return PackStarted("synthezoid");
            // Wave 11 — 악을 두려워 말라 성향·기본 카드는 박스가 열리면(첫 시나리오 해금) 사용 가능하다.
            if (owner == "fne")
                return PackStarted("fne") ||
                       IsHeroUnlocked("daredevil") || IsHeroUnlocked("echo");
            // Wave 10 — 원더맨 시그니처 세트 소유 표기(wonder_man)는 영웅 해금으로 판정한다.
            if (owner == "wonder_man") return IsHeroUnlocked("wonder-man");
            // v1.9.0 — 레드 스컬의 부상 성향·공용 카드는 캠페인팩이 열리거나 새 영웅이 해금되면 사용 가능
            if (owner == "trors")
                return IsScenarioUnlocked("crossbones") || IsHeroUnlocked("hawkeye") || IsHeroUnlocked("spider-woman");
            foreach (HeroDeckInfo h in CardDatabase.HeroDecks)
                if (h.Key == owner) return IsHeroUnlocked(owner);
            return IsScenarioUnlocked(owner);
        }

        /// <summary>이 카드를 쓰려면 해금해야 하는 팩의 표시 이름(코어·사용 가능이면 빈 문자열).</summary>
        public string CardLockReason(string code)
        {
            if (IsCardAvailable(code)) return "";
            string owner = CardDatabase.PackOwner(code);
            if (owner == "gmw") return "갤럭시의 수배자들 해금 필요";
            if (owner == "mts") return "매드 타이탄의 그림자 해금 필요";
            if (owner == "hood") return "더 후드 해금 필요";
            if (owner == "sm") return "사악한 동기 해금 필요";
            if (owner == "mut_gen") return "뮤턴트 제네시스 해금 필요";
            if (owner == "mojo") return "모조매니아 해금 필요";
            if (owner == "tt") return "트릭스터 테이크오버 해금 필요";   // Wave 9 코드 55
            if (owner == "next_evol") return "넥스트 에볼루션 해금 필요";
            if (owner == "aoa") return "에이지 오브 아포칼립스 해금 필요";   // v3.16.9
            if (owner == "aos") return "에이전트 오브 S.H.I.E.L.D. 해금 필요";   // v3.16.14
            if (owner == "cw") return "시빌 워 해금 필요";   // Wave 10
            if (owner == "synthezoid") return "신서조이드 스맥다운 해금 필요";   // Wave 10
            if (owner == "fne") return "악을 두려워 말라 해금 필요";   // Wave 11
            if (owner == "wonder_man") return "원더맨 해금 필요";   // Wave 10
            foreach (HeroDeckInfo h in CardDatabase.HeroDecks)
                if (h.Key == owner) return h.Ko + " 해금 필요";
            ScenarioInfo sc = FindScenario(owner == "gob" ? "risky_business" : owner == "trors" ? "crossbones" : owner);
            if (sc != null) return (sc.Pack == "gob" ? "그린 고블린 팩" : sc.Ko) + " 해금 필요";
            return "미해금 팩 카드";
        }

        /// <summary>
        /// 캠페인 팩에 **동봉된 영웅** — 팩이 열릴 때(첫 시나리오가 해금될 때) 함께 해금된다.
        /// 사용자 확정 규칙(2026-12-03): "캠페인 팩에 같이 들어있는 영웅들은 캠페인팩 열릴 때 같이 열리는 게 룰"
        /// 키 = 캠페인의 첫 시나리오 키, 값 = 그 팩에 동봉된 영웅 키.
        /// 새 캠페인 팩을 추가할 때는 여기에 한 줄만 추가하면 된다(그 외 코드는 자동으로 따라간다).
        /// </summary>
        public static readonly Dictionary<string, string[]> CampaignBundledHeroes =
            new Dictionary<string, string[]>(StringComparer.Ordinal)
            {
                // 레드 스컬의 부상 — 호크아이 · 스파이더우먼이 함께 들어 있다.
                { "crossbones", new[] { "hawkeye", "spider-woman" } },
                // 갤럭시의 수배자들 — 그루트 · 로켓 라쿤이 함께 들어 있다(v2.6).
                { "drang", new[] { "groot", "rocket" } },
                // 매드 타이탄의 그림자 — 스펙트럼 · 아담 워록이 함께 들어 있다(v2.9).
                { "ebony_maw", new[] { "spectrum", "adam-warlock" } },
                // 사악한 동기 — 고스트 스파이더 · 스파이더맨(마일스 모랄레스)이 함께 들어 있다(v3.2).
                { "sandman", new[] { "ghost-spider", "miles-morales" } },
                // v3.10 — 뮤턴트 제네시스 — 콜로서스 · 섀도우캣이 박스에 함께 들어 있다(세이버투스가 열릴 때).
                { "sabretooth", new[] { "colossus", "shadowcat" } },
                // v3.16.1 — 넥스트 에볼루션 — 케이블 · 도미노가 박스에 함께 들어 있다(모록 공성전이 열릴 때).
                { "morlock_siege", new[] { "cable", "domino" } },
                // v3.16.10 — 에이지 오브 아포칼립스 — 비숍 · 매직이 박스에 함께 들어 있다(우누스가 열릴 때).
                { "unus", new[] { "bishop", "magik" } },
                // v3.16.14 — 에이전트 오브 S.H.I.E.L.D. — 마리아 힐 · 닉 퓨리가 박스에 함께 들어 있다(블랙 위도우가 열릴 때).
                { "black_widow_villain", new[] { "maria-hill", "nick-fury" } },
                // Wave 10 — 시빌 워 — 티그라 · 헐클링이 박스에 함께 들어 있다(아이언맨이 열릴 때).
                { "iron_man_leader", new[] { "tigra", "hulkling" } },
                // Wave 11 — 악을 두려워 말라 — 데어데블 · 에코가 박스에 함께 들어 있다(보호비 갈취가 열릴 때).
                { "protection_racket", new[] { "daredevil", "echo" } },
            };

        /// <summary>
        /// v3.9 — 뮤턴트 제네시스(Wave 6) 박스에 동봉된 영웅 2명.
        /// 이번 단계(Wave 6-1)는 **영웅 팩 두 개만 먼저** 들어와 박스 시나리오가 아직 없다.
        /// 그래서 "박스가 열리면 동봉 영웅도 해금" 규칙을 그대로 따르되, 열릴 시나리오가 아직 없으므로
        /// 박스가 들어오는 순간과 같은 효과로 둘을 해금한다(아무 것도 해금할 수 없는 상태를 만들지 않는다).
        /// </summary>
        public static readonly string[] Wave6BundledHeroes = { "colossus", "shadowcat" };

        /// <summary>
        /// v3.16 — 넥스트 에볼루션(Wave 7) 박스에 동봉된 영웅 2명. Wave 7-1 단계에서는 박스 시나리오가
        /// 아직 없으므로 둘을 해금해 둔다(뮤턴트 제네시스 6-1과 같은 규칙).
        /// </summary>
        public static readonly string[] Wave7BundledHeroes = { "cable", "domino" };

        /// <summary>
        /// v3.16.9 — 에이지 오브 아포칼립스(Wave 8-2) 박스 동봉 영웅 2명. 박스 시나리오가 아직 없으므로
        /// 뮤턴트 제네시스 6-1·넥스트 에볼루션 7-1과 같은 규칙으로 둘을 해금해 둔다.
        /// </summary>
        public static readonly string[] Wave8BundledHeroes = { "bishop", "magik" };

        /// <summary>v3.16.14 — 에이전트 오브 S.H.I.E.L.D.(Wave 9) 박스 동봉 영웅 2명.</summary>
        public static readonly string[] Wave9BundledHeroes = { "maria-hill", "nick-fury" };

        /// <summary>Wave 10 — 시빌 워 박스 동봉 영웅 2명(첫 시나리오가 열릴 때 함께 해금).</summary>
        public static readonly string[] Wave10BundledHeroes = { "tigra", "hulkling" };

        /// <summary>Wave 11 — 악을 두려워 말라 박스 동봉 영웅 2명(첫 시나리오가 열릴 때 함께 해금).</summary>
        public static readonly string[] Wave11BundledHeroes = { "daredevil", "echo" };

        /// <summary>에이전트 오브 S.H.I.E.L.D. 박스 시나리오가 아직 없는가(Wave 9).</summary>
        public static bool Wave9BoxScenariosMissing
        {
            get
            {
                foreach (ScenarioInfo s in CardDatabase.Scenarios)
                    if (s.Pack == "aos") return false;
                return true;
            }
        }

        /// <summary>에이지 오브 아포칼립스 박스 시나리오가 아직 없는가(Wave 8-2).</summary>
        public static bool Wave8BoxScenariosMissing
        {
            get
            {
                foreach (ScenarioInfo s in CardDatabase.Scenarios)
                    if (s.Pack == "aoa") return false;
                return true;
            }
        }

        /// <summary>넥스트 에볼루션 박스 시나리오가 아직 없는가(Wave 7-1).</summary>
        public static bool Wave7BoxScenariosMissing
        {
            get
            {
                foreach (ScenarioInfo s in CardDatabase.Scenarios)
                    if (s.Pack == "next_evol") return false;
                return true;
            }
        }

        /// <summary>뮤턴트 제네시스 박스 시나리오가 이 게임에 아직 없는가(Wave 6-1).</summary>
        public static bool Wave6BoxScenariosMissing
        {
            get
            {
                foreach (ScenarioInfo s in CardDatabase.Scenarios)
                    if (s.Pack == "mut_gen") return false;
                return true;
            }
        }

        /// <summary>
        /// 캠페인 팩이 이미 열려 있는데 동봉 영웅이 잠겨 있는 상태(예전 세이브·손으로 고친 파일)를 바로잡는다.
        /// 새로 연 영웅 키를 돌려준다.
        /// </summary>
        public List<string> UnlockCampaignBundledHeroes(List<string> unlockedHeroes = null)
        {
            var opened = new List<string>();
            foreach (var kv in CampaignBundledHeroes)
            {
                if (!IsScenarioUnlocked(kv.Key)) continue;
                foreach (string hero in kv.Value)
                {
                    if (string.IsNullOrEmpty(hero) || IsHeroUnlocked(hero)) continue;
                    Data.UnlockedHeroes.Add(hero);
                    opened.Add(hero);
                    if (unlockedHeroes != null) unlockedHeroes.Add(hero);
                }
            }
            // v3.9 — 뮤턴트 제네시스: 박스가 열렸거나, 박스 시나리오가 아직 없는 동안(Wave 6-1)은 동봉 영웅을 연다.
            if (PackStarted("mut_gen") || Wave6BoxScenariosMissing)
            {
                foreach (string hero in Wave6BundledHeroes)
                {
                    if (string.IsNullOrEmpty(hero) || IsHeroUnlocked(hero)) continue;
                    Data.UnlockedHeroes.Add(hero);
                    opened.Add(hero);
                    if (unlockedHeroes != null) unlockedHeroes.Add(hero);
                }
            }
            // v3.16.14 — 에이전트 오브 S.H.I.E.L.D. 동봉 영웅(마리아 힐·닉 퓨리).
            if (PackStarted("aos") || Wave9BoxScenariosMissing)
            {
                foreach (string hero in Wave9BundledHeroes)
                {
                    if (string.IsNullOrEmpty(hero) || IsHeroUnlocked(hero)) continue;
                    Data.UnlockedHeroes.Add(hero);
                    opened.Add(hero);
                    if (unlockedHeroes != null) unlockedHeroes.Add(hero);
                }
            }
            // Wave 10 — 시빌 워 동봉 영웅(티그라·헐클링)은 첫 시나리오가 열리면 함께 해금한다.
            if (PackStarted("cw"))
            {
                foreach (string hero in Wave10BundledHeroes)
                {
                    if (string.IsNullOrEmpty(hero) || IsHeroUnlocked(hero)) continue;
                    Data.UnlockedHeroes.Add(hero);
                    opened.Add(hero);
                    if (unlockedHeroes != null) unlockedHeroes.Add(hero);
                }
            }
            // Wave 11 — 악을 두려워 말라 동봉 영웅(데어데블·에코)은 첫 시나리오가 열리면 함께 해금한다.
            if (PackStarted("fne"))
            {
                foreach (string hero in Wave11BundledHeroes)
                {
                    if (string.IsNullOrEmpty(hero) || IsHeroUnlocked(hero)) continue;
                    Data.UnlockedHeroes.Add(hero);
                    opened.Add(hero);
                    if (unlockedHeroes != null) unlockedHeroes.Add(hero);
                }
            }
            return opened;
        }

        /// <summary>
        /// 예전 버전이 무조건 해금해 둔 영웅을 해금 규칙에 맞게 되돌린다(세이브 보정).
        /// 동봉 영웅은 박스 첫 시나리오가 열려 있을 때만, 단독 영웅 팩은 지급된 택1 보상 횟수 안에서만 유지한다.
        /// </summary>
        public void RemoveIllegitimateHeroUnlocks()
        {
            // 동봉 영웅 중 예전 버전이 무조건 열었던 넷: 첫 시나리오가 안 열렸으면 잠근다.
            // (호크아이처럼 택1 보상으로도 얻을 수 있는 동봉 영웅은 건드리지 않는다.)
            if (!IsScenarioUnlocked("morlock_siege"))
                foreach (string hero in Wave7BundledHeroes) Data.UnlockedHeroes.Remove(hero);
            if (!IsScenarioUnlocked("unus"))
                foreach (string hero in Wave8BundledHeroes) Data.UnlockedHeroes.Remove(hero);
            // 단독 영웅 팩(Wave 8·9): 해금된 수가 지급된 보상 횟수를 넘으면
            //  무조건 해금됐던 영웅(아이스맨·블랙 팬서(슈리)·실크)부터 잠근다.
            TrimChoiceUnlocks(Wave8HeroKeys(), Data.Wave8ChoiceGrants, new[] { "iceman" });
            TrimChoiceUnlocks(Wave9HeroKeys(), Data.Wave9ChoiceGrants, new[] { "black-panther-shuri", "silk" });
            // Wave 10 — 시빌 워 동봉 영웅은 첫 시나리오가 안 열렸으면 잠그고,
            //  단독 영웅 팩(원더맨·헤라클레스)은 지급된 택1 보상 횟수 안에서만 유지한다.
            if (!IsScenarioUnlocked("iron_man_leader"))
                foreach (string hero in Wave10BundledHeroes) Data.UnlockedHeroes.Remove(hero);
            TrimChoiceUnlocks(Wave10HeroKeys(), Data.Wave10ChoiceGrants, new string[0]);
            // Wave 11 — 악을 두려워 말라 동봉 영웅은 첫 시나리오가 안 열렸으면 잠그고,
            //  단독 영웅 팩(제시카 존스·루크 케이지·엘렉트라·아이언 피스트)은 지급된 택1 보상 횟수 안에서만 유지한다.
            if (!IsScenarioUnlocked("protection_racket"))
                foreach (string hero in Wave11BundledHeroes) Data.UnlockedHeroes.Remove(hero);
            TrimChoiceUnlocks(Wave11HeroKeys(), Data.Wave11ChoiceGrants, new string[0]);
        }

        private void TrimChoiceUnlocks(List<string> heroKeys, int grants, string[] removeFirst)
        {
            var unlocked = heroKeys.FindAll(IsHeroUnlocked);
            int excess = unlocked.Count - Math.Max(0, grants);
            foreach (string hero in removeFirst)
            {
                if (excess <= 0) break;
                if (Data.UnlockedHeroes.Remove(hero)) excess--;
            }
            foreach (string hero in unlocked)
            {
                if (excess <= 0) break;
                if (Data.UnlockedHeroes.Remove(hero)) excess--;
            }
        }

        /// <summary>해금 조건이 되는 선행 시나리오 키(없으면 빈 문자열).</summary>
        public static string UnlockAfterOf(ScenarioInfo s)
        {
            if (s == null) return "";
            if (!string.IsNullOrEmpty(s.UnlockAfter)) return s.UnlockAfter;
            return CoreUnlockRules.TryGetValue(s.Key, out string req) ? req : "";
        }

        /// <summary>
        /// 이 시나리오가 해금 조건을 충족했는가(어느 영웅이든 클리어 — 난이도 무관).
        /// </summary>
        public bool RequirementMet(string scenarioKey)
        {
            ScenarioInfo s = FindScenario(scenarioKey);
            string req = UnlockAfterOf(s);
            if (string.IsNullOrEmpty(req)) return true;
            // 선행 시나리오가 먼저 열려 있어야 한다(해금 순서가 건너뛰지 않게).
            if (!IsScenarioUnlocked(req)) return false;
            return IsScenarioClearedAnyHero(req);
        }

        /// <summary>어떤 영웅이든 그 시나리오를 스탠다드로 깼는가.</summary>
        public bool IsScenarioClearedNormalAnyHero(string scenarioKey)
        {
            foreach (HeroProgress hp in Data.Heroes.Values)
                if (hp.Scenarios.TryGetValue(scenarioKey, out ScenarioClearRecord rec) && rec.Normal) return true;
            return false;
        }

        /// <summary>어떤 영웅이든 그 시나리오를 스탠다드든 익스퍼트든 깼는가(해금 조건 판정용).</summary>
        public bool IsScenarioClearedAnyHero(string scenarioKey)
        {
            foreach (HeroProgress hp in Data.Heroes.Values)
                if (hp.Scenarios.TryGetValue(scenarioKey, out ScenarioClearRecord rec) && rec.AnyClear) return true;
            return false;
        }

        /// <summary>
        /// 미해금 시나리오를 목록에 보여 줄지 — v1.8.6 부터는 **해금된 시나리오만** 보인다.
        /// (그린 고블린 시나리오 1을 깨면 2가 열리고, 2까지 깨야 렉킹 크루가 목록에 나타난다.)
        /// 잠긴 시나리오는 흑백으로도, 개방 조건으로도 미리 노출하지 않는다.
        /// </summary>
        public bool IsScenarioVisible(ScenarioInfo s)
        {
            if (s == null) return false;
            // v1.9.0 — 캠페인 시나리오 5개는 팩이 열리면 모두 목록에 보여 주고, 잠금은 영웅별로 표시한다.
            if (s.IsCampaign) return CampaignVisible(s);
            if (IsScenarioUnlocked(s.Key)) return true;
            // v3.7 (0-2/1-2 확정 규칙) — 같은 시나리오 팩에 시나리오가 둘 이상이면,
            //  팩의 첫 시나리오가 열린 뒤 나머지 시나리오는 **흑백(잠김)으로 목록에 보여 준다**.
            //  (그린 고블린: 위험한 사업을 열면 돌연변이 화학식이 흑백으로 보인다.)
            if (string.IsNullOrEmpty(s.Pack)) return false;
            int inPack = 0;
            foreach (ScenarioInfo x in CardDatabase.Scenarios)
                if ((x.Pack ?? "") == s.Pack) inPack++;
            return inPack > 1 && PackStarted(s.Pack);
        }

        /// <summary>그 팩의 시나리오를 하나라도 해금했는가.</summary>
        public bool PackStarted(string pack)
        {
            if (string.IsNullOrEmpty(pack)) return true;
            foreach (string key in Data.UnlockedScenarios)
            {
                ScenarioInfo s = FindScenario(key);
                if (s != null && s.Pack == pack) return true;
            }
            return false;
        }

        /// <summary>미해금 시나리오의 개방 조건 문구 — "개방 조건: 라이노 일반".</summary>
        public string UnlockRequirementText(string scenarioKey)
        {
            ScenarioInfo s = FindScenario(scenarioKey);
            string req = UnlockAfterOf(s);
            if (string.IsNullOrEmpty(req)) return "";
            ScenarioInfo r = FindScenario(req);
            string name = r != null && r.Key == req ? r.Ko : req;
            return "개방 조건: " + name + " 클리어";
        }

        // ────────────────────────────────────────── 기록

        public HeroProgress HeroRecord(string heroKey, bool create = true)
        {
            if (string.IsNullOrEmpty(heroKey)) heroKey = CardDatabase.HeroDecks.Count > 0 ? CardDatabase.HeroDecks[0].Key : "";
            if (Data.Heroes.TryGetValue(heroKey, out HeroProgress hp)) return hp;
            if (!create) return null;
            hp = new HeroProgress();
            Data.Heroes[heroKey] = hp;
            return hp;
        }

        /// <summary>영웅 × 시나리오 기록(없으면 만든다).</summary>
        public ScenarioClearRecord Record(string heroKey, string scenarioKey)
        {
            return HeroRecord(heroKey).Record(scenarioKey);
        }

        /// <summary>만들지 않고 읽기만 한다(없으면 null).</summary>
        public ScenarioClearRecord FindRecord(string heroKey, string scenarioKey)
        {
            HeroProgress hp = HeroRecord(heroKey, false);
            if (hp == null) return null;
            return hp.Scenarios.TryGetValue(scenarioKey, out ScenarioClearRecord rec) ? rec : null;
        }

        public bool IsCleared(string heroKey, string scenarioKey, Difficulty d)
        {
            ScenarioClearRecord rec = FindRecord(heroKey, scenarioKey);
            return rec != null && rec.IsCleared(d);
        }

        public int BestTurns(string heroKey, string scenarioKey, Difficulty d)
        {
            ScenarioClearRecord rec = FindRecord(heroKey, scenarioKey);
            return rec == null ? 0 : rec.BestTurns(d);
        }

        /// <summary>그 영웅으로 그 시나리오를 깬 기록 배지 — 상위 2개 난이도만 "익스 8턴 · 히로익 9턴".</summary>
        public string ClearBadge(string heroKey, string scenarioKey)
        {
            ScenarioClearRecord rec = FindRecord(heroKey, scenarioKey);
            if (rec == null) return "";
            return string.Join(" · ", rec.TopTwoRecords().Select(x =>
                x.BestTurns > 0
                    ? $"{DifficultyRules.BadgeKo(scenarioKey, x.Difficulty)} {x.BestTurns}턴"
                    : $"{DifficultyRules.BadgeKo(scenarioKey, x.Difficulty)} 클리어"));
        }

        /// <summary>이 영웅이 아무 시나리오든 깬 적이 있는가(영웅 카드 표시용).</summary>
        public int ClearedScenarioCount(string heroKey, bool expertOnly = false)
        {
            HeroProgress hp = HeroRecord(heroKey, false);
            if (hp == null) return 0;
            int n = 0;
            foreach (ScenarioClearRecord rec in hp.Scenarios.Values)
                if (expertOnly ? rec.ExpertOrHeroic : rec.AnyClear) n++;
            return n;
        }

        // ────────────────────────────────────────── 승리 반영 / 해금

        /// <summary>
        /// 승리 한 판을 진행도에 반영한다. 전문가 클리어는 일반 클리어 보상도 함께 달성하며,
        /// 최단 턴수를 갱신하고 새로 열리는 시나리오를 돌려준다.
        /// </summary>
        public VictoryReport ApplyVictory(string heroKey, string scenarioKey, Difficulty difficulty, int turns)
        {
            ScenarioInfo sc = FindScenario(scenarioKey);
            HeroDeckInfo hd = CardDatabase.HeroDeck(heroKey);
            var rep = new VictoryReport
            {
                HeroKey = hd != null ? hd.Key : heroKey,
                HeroKo = hd != null ? hd.Ko : heroKey,
                ScenarioKey = sc != null ? sc.Key : scenarioKey,
                ScenarioKo = sc != null ? sc.Ko : scenarioKey,
                Difficulty = difficulty,
                Turns = turns
            };

            ScenarioClearRecord rec = Record(rep.HeroKey, rep.ScenarioKey);

            // 익스트림(렉킹 크루 전용) 클리어는 클리어 기록·해금·보상에서 제외한다.
            if (difficulty == Difficulty.Extreme)
            {
                rep.LowBestTurns = rec.LowBestTurns;
                rep.NormalBestTurns = rec.NormalBestTurns;
                rep.ExpertBestTurns = rec.ExpertBestTurns;
                rep.HeroicBestTurns = rec.HeroicBestTurns;
                return rep;
            }

            // v1.8.1 — 난이도마다 따로 기록한다(히로익 클리어가 익스 기록을 겸하지 않는다.
            // 다만 전문가 보상·해금 판정은 ExpertOrHeroic로 히로익도 포함한다).
            if (difficulty == Difficulty.Low)
            {
                if (!rec.Low) { rec.Low = true; rep.FirstLowClear = true; }
                if (turns > 0 && (rec.LowBestTurns == 0 || turns < rec.LowBestTurns))
                {
                    rec.LowBestTurns = turns; rep.NewBestLow = true;
                }
            }
            else if (difficulty == Difficulty.Expert)
            {
                if (!rec.Expert) { rec.Expert = true; rep.FirstExpertClear = true; }
                if (turns > 0 && (rec.ExpertBestTurns == 0 || turns < rec.ExpertBestTurns))
                {
                    rec.ExpertBestTurns = turns; rep.NewBestExpert = true;
                }
            }
            else if (difficulty == Difficulty.Heroic)
            {
                if (!rec.Heroic) { rec.Heroic = true; rep.FirstHeroicClear = true; }
                if (turns > 0 && (rec.HeroicBestTurns == 0 || turns < rec.HeroicBestTurns))
                {
                    rec.HeroicBestTurns = turns; rep.NewBestHeroic = true;
                }
            }
            else
            {
                if (!rec.Normal) { rec.Normal = true; rep.FirstNormalClear = true; }
                if (turns > 0 && (rec.NormalBestTurns == 0 || turns < rec.NormalBestTurns))
                {
                    rec.NormalBestTurns = turns; rep.NewBestNormal = true;
                }
            }

            rep.LowBestTurns = rec.LowBestTurns;
            rep.NormalBestTurns = rec.NormalBestTurns;
            rep.ExpertBestTurns = rec.ExpertBestTurns;
            rep.HeroicBestTurns = rec.HeroicBestTurns;

            // 해금 — 조건을 충족한 시나리오를 모두 연다(연쇄도 함께).
            bool changed = true;
            int guard = 0;
            while (changed && guard++ < 20)
            {
                changed = false;
                foreach (ScenarioInfo s in CardDatabase.Scenarios)
                {
                    if (IsScenarioUnlocked(s.Key)) continue;
                    if (!RequirementMet(s.Key)) continue;
                    Data.UnlockedScenarios.Add(s.Key);
                    rep.UnlockedScenarios.Add(s.Key);
                    changed = true;
                }
            }
            // Wave 1 영웅 보상 — 코어 빌런 익스 클리어 수에 맞춰 지급
            // 사용자 규칙 — 캠페인 팩이 열리면 동봉 영웅도 함께 해금한다(레드 스컬 → 호크아이·스파이더우먼).
            UnlockCampaignBundledHeroes(rep.UnlockedHeroes);
            GrantWave1Rewards(rep.UnlockedHeroes);
            // v1.8.0 — 그린 고블린(익스)·렉킹 크루(익스) 보상
            GrantWave1bRewards(rep.UnlockedHeroes);
            // v1.9.0 — 레드 스컬(캠페인) 익스 클리어 보상
            GrantWave2Rewards(rep.UnlockedHeroes);
            // v2.6 — 갤럭시의 수배자들 익스 클리어 보상(스타로드·가모라·드랙스·베놈)
            GrantWave3Rewards(rep.UnlockedHeroes);
            // v2.9 — 매드 타이탄의 그림자·더 후드 익스 클리어 보상(네뷸라·워 머신·발키리·비전)
            GrantWave4Rewards(rep.UnlockedHeroes);
            // v3.2 — 사악한 동기 익스 클리어 보상(노바·아이언하트·스파이더햄·SP//dr)
            GrantWave5Rewards(rep.UnlockedHeroes);
            // v3.12 — 뮤턴트 제네시스 익스 클리어 보상(사이클롭스·피닉스)
            GrantWave6Rewards(rep.UnlockedHeroes);
            // v3.16.3 — Wave 7(넥스트 에볼루션) 익스 클리어 보상(사일록·엔젤·X-23·데드풀)
            GrantWave7Rewards(rep.UnlockedHeroes);
            // v3.16.11 — Wave 8(에이지 오브 아포칼립스) 익스 클리어 보상(주빌리·나이트크롤러·매그니토)
            GrantWave8Rewards(rep.UnlockedHeroes);
            // Wave 9 — 에이전트 오브 S.H.I.E.L.D. 익스 클리어 보상(블랙 팬서(슈리)·실크·팔콘·윈터 솔저)
            GrantWave9Rewards(rep.UnlockedHeroes);
            // Wave 10 — 시빌 워·신서조이드 스맥다운 익스 클리어 보상(원더맨·헤라클레스)
            GrantWave10Rewards(rep.UnlockedHeroes);
            // Wave 11 — 악을 두려워 말라 익스 클리어 보상(제시카 존스·루크 케이지·엘렉트라·아이언 피스트)
            GrantWave11Rewards(rep.UnlockedHeroes);
            rep.HeroChoicePending = HasPendingWave1Choice || HasPendingWave1bChoice || HasPendingWave2Choice ||
                                    HasPendingWave3Choice || HasPendingWave4Choice || HasPendingWave5Choice ||
                                    HasPendingWave6Choice || HasPendingWave7Choice || HasPendingWave8Choice || HasPendingWave9Choice ||
                                    HasPendingWave10Choice || HasPendingWave11Choice;
            // v1.8.1 안전장치 — 이번 승리로 보상이 생겼다면, 보상창을 끝까지 보지 않고 꺼도
            // 다음 실행에서 남은 택1 보상을 첫 번째 후보 영웅으로 자동 해금한다(창에서 직접 고르면 그 영웅으로 확정).
            if (rep.HeroChoicePending) Data.PendingAutoPick = true;
            return rep;
        }

        /// <summary>
        /// v2.0 P5 — 2인 게임에서 1P 외 플레이어의 **클리어 기록만** 남긴다.
        /// 해금·보상(시나리오/영웅)은 1P 승리 처리에서 한 번만 지급되므로 이중 지급되지 않는다.
        /// </summary>
        public void RecordClearOnly(string heroKey, string scenarioKey, Difficulty difficulty, int turns)
        {
            if (difficulty == Difficulty.Extreme) return;   // 익스트림은 기록 제외
            ScenarioInfo sc = FindScenario(scenarioKey);
            if (sc == null || string.IsNullOrEmpty(heroKey)) return;
            ScenarioClearRecord rec = Record(heroKey, sc.Key);
            if (difficulty == Difficulty.Low)
            {
                rec.Low = true;
                if (turns > 0 && (rec.LowBestTurns == 0 || turns < rec.LowBestTurns)) rec.LowBestTurns = turns;
            }
            else if (difficulty == Difficulty.Expert)
            {
                rec.Expert = true;
                if (turns > 0 && (rec.ExpertBestTurns == 0 || turns < rec.ExpertBestTurns)) rec.ExpertBestTurns = turns;
            }
            else if (difficulty == Difficulty.Heroic)
            {
                rec.Heroic = true;
                if (turns > 0 && (rec.HeroicBestTurns == 0 || turns < rec.HeroicBestTurns)) rec.HeroicBestTurns = turns;
            }
            else
            {
                rec.Normal = true;
                if (turns > 0 && (rec.NormalBestTurns == 0 || turns < rec.NormalBestTurns)) rec.NormalBestTurns = turns;
            }
        }

        /// <summary>조건을 충족한 미해금 시나리오를 모두 연다(진행도 화면에서 호출).</summary>
        public List<string> UnlockEligibleScenarios()
        {
            var opened = new List<string>();
            bool changed = true;
            int guard = 0;
            while (changed && guard++ < 20)
            {
                changed = false;
                foreach (ScenarioInfo s in CardDatabase.Scenarios)
                {
                    if (IsScenarioUnlocked(s.Key) || !RequirementMet(s.Key)) continue;
                    Data.UnlockedScenarios.Add(s.Key);
                    opened.Add(s.Key);
                    changed = true;
                }
            }
            UnlockCampaignBundledHeroes();
            return opened;
        }


        // ────────────────────────────────────────── Wave 1 영웅 택1 보상

        /// <summary>Wave 1 영웅 팩 키 — 캡틴 아메리카 · 미즈 마블.</summary>
        public const string Wave1Pack = "wave1";

        /// <summary>코어 빌런 키 — 이 빌런들의 익스 클리어가 영웅 보상 조건이다.</summary>
        public static readonly string[] CoreVillainKeys = { "rhino", "klaw", "ultron" };

        /// <summary>불러올 때 지급된 보상이 있어 파일을 다시 써야 하는가.</summary>
        public bool ReconciledOnLoad { get; internal set; }

        /// <summary>
        /// v2.6 — 사용자 확정 규칙(2026-12-04): 영웅 팩 보상은 **그 웨이브 시나리오를 익스퍼트로
        /// 깬 서로 다른 영웅 수**만큼 지급한다. (Wave 1·2·3 모두 같은 규칙)
        /// 한 영웅이 여러 시나리오를 깨도 1회, 여러 영웅이 같은 시나리오를 깨도 각각 1회다.
        /// </summary>
        public static readonly string[] Wave1ScenarioKeys = { "rhino", "klaw", "ultron" };
        public static readonly string[] Wave1bScenarioKeys = { "risky_business", "mutagen_formula", "wrecking_crew" };
        public static readonly string[] Wave2ScenarioKeys = { "crossbones", "absorbing_man", "taskmaster", "zola", "red_skull", "kang" };
        public static readonly string[] Wave3ScenarioKeys = { "drang", "collector1", "collector2", "nebula", "ronan" };
        /// <summary>v2.9 — Wave 4: 매드 타이탄의 그림자 5시나리오 + 더 후드.</summary>
        public static readonly string[] Wave4ScenarioKeys = { "ebony_maw", "tower_defense", "thanos", "hela", "loki", "the_hood" };
        /// <summary>v3.2 — Wave 5: 사악한 동기 5시나리오.</summary>
        public static readonly string[] Wave5ScenarioKeys = { "sandman", "venom", "mysterio", "sinister_six", "venom_goblin" };
        /// <summary>v3.12 — Wave 6: 뮤턴트 제네시스 5시나리오.</summary>
        public static readonly string[] Wave6ScenarioKeys = { "sabretooth", "project_wideawake", "master_mold", "mansion_attack", "magneto" };

        /// <summary>그 시나리오들 중 하나라도 익스로 깬 서로 다른 영웅 수.</summary>
        public int DistinctExpertHeroes(IEnumerable<string> scenarioKeys)
        {
            var keys = new HashSet<string>(scenarioKeys ?? Array.Empty<string>(), StringComparer.Ordinal);
            var heroes = new HashSet<string>(StringComparer.Ordinal);
            foreach (KeyValuePair<string, HeroProgress> kv in Data.Heroes)
            {
                if (kv.Value == null) continue;
                foreach (KeyValuePair<string, ScenarioClearRecord> sc in kv.Value.Scenarios)
                {
                    if (sc.Value != null && sc.Value.ExpertOrHeroic && keys.Contains(sc.Key)) { heroes.Add(kv.Key); break; }
                }
            }
            return heroes.Count;
        }

        /// <summary>
        /// v3.7 (1-2 확정 규칙) — 영웅 팩 보상은 **시나리오별로, 그 영웅이 익스로 깬 1회마다 1개**다.
        /// (한 영웅이 여러 시나리오를 익스로 깨면 그 수만큼 보상을 받는다. 듀오로 깨면 두 영웅 모두 인정.)
        /// </summary>
        public int ExpertClearRewards(IEnumerable<string> scenarioKeys)
        {
            var keys = new HashSet<string>(scenarioKeys ?? Array.Empty<string>(), StringComparer.Ordinal);
            int n = 0;
            foreach (KeyValuePair<string, HeroProgress> kv in Data.Heroes)
            {
                if (kv.Value == null) continue;
                foreach (KeyValuePair<string, ScenarioClearRecord> sc in kv.Value.Scenarios)
                    if (sc.Value != null && sc.Value.ExpertOrHeroic && keys.Contains(sc.Key)) n++;
            }
            return n;
        }

        /// <summary>서로 다른 코어 시나리오를 익스로 깬 수(0~3) — 기록 표시용.</summary>
        public int DistinctCoreExpertClears()
        {
            int n = 0;
            foreach (string key in CoreVillainKeys)
            {
                bool any = false;
                foreach (HeroProgress hp in Data.Heroes.Values)
                {
                    if (hp.Scenarios.TryGetValue(key, out ScenarioClearRecord rec) && rec.ExpertOrHeroic) { any = true; break; }
                }
                if (any) n++;
            }
            return n;
        }

        /// <summary>지금까지 받아야 하는 Wave 1 영웅 보상 횟수(최대 2) — 코어 시나리오를 익스로 깬 서로 다른 영웅 수.</summary>
        public int Wave1RewardsEarned => Math.Min(2, ExpertClearRewards(Wave1ScenarioKeys));

        /// <summary>아직 해금되지 않은 Wave 1 영웅.</summary>
        public List<string> LockedWave1Heroes()
        {
            var list = new List<string>();
            foreach (string key in HeroKeysInPack(Wave1Pack))
                if (!IsHeroUnlocked(key)) list.Add(key);
            return list;
        }

        /// <summary>고를 수 있는 영웅 택1 보상이 남아 있는가.</summary>
        public bool HasPendingWave1Choice => PendingHeroChoices(Wave1Pack) > 0 && LockedWave1Heroes().Count > 0;

        /// <summary>
        /// 코어 빌런 익스 클리어 수에 맞춰 Wave 1 영웅 보상을 지급한다.
        /// 1명째: 택1 보상 / 2명째(남은 1명): 자동 해금.
        /// </summary>
        public List<string> GrantWave1Rewards(List<string> unlockedHeroes = null)
        {
            var log = new List<string>();
            int earned = Wave1RewardsEarned;
            int guard = 0;
            while (Data.Wave1ChoiceGrants < earned && guard++ < 4)
            {
                Data.Wave1ChoiceGrants++;
                List<string> locked = LockedWave1Heroes();
                if (locked.Count == 0) break;
                if (locked.Count == 1)
                {
                    Data.UnlockedHeroes.Add(locked[0]);
                    Data.HeroChoices[Wave1Pack] = 0;
                    if (unlockedHeroes != null) unlockedHeroes.Add(locked[0]);
                    log.Add("새 영웅 해금: " + HeroNameOf(locked[0]));
                }
                else
                {
                    GrantHeroChoice(Wave1Pack, 1);
                    log.Add("영웅 택1 보상 획득: 캡틴 아메리카 / 미즈 마블");
                }
            }
            return log;
        }

        /// <summary>택1 보상으로 Wave 1 영웅을 고른다(남은 1명이면 자동 해금).</summary>
        public bool ChooseWave1Hero(string heroKey)
        {
            if (!ChooseHero(Wave1Pack, heroKey)) return false;
            List<string> locked = LockedWave1Heroes();
            if (PendingHeroChoices(Wave1Pack) > 0 && locked.Count == 1)
            {
                Data.HeroChoices[Wave1Pack] = 0;
                Data.UnlockedHeroes.Add(locked[0]);
            }
            return true;
        }

        // ────────────────────────────────────────── v1.8.0 영웅 택1 보상 (토르·블위·닥스·헐크)

        /// <summary>v1.8.0 영웅 팩 키.</summary>
        public const string Wave1bPack = "wave1b";

        /// <summary>아직 해금되지 않은 v1.8.0 영웅 4명.</summary>
        public List<string> LockedWave1bHeroes()
        {
            var list = new List<string>();
            foreach (string key in HeroKeysInPack(Wave1bPack))
                if (!IsHeroUnlocked(key)) list.Add(key);
            return list;
        }

        /// <summary>어떤 영웅이든 그 시나리오를 전문가로 깬 적이 있는가.</summary>
        public bool IsScenarioClearedExpertAnyHero(string scenarioKey)
        {
            foreach (HeroProgress hp in Data.Heroes.Values)
                if (hp.Scenarios.TryGetValue(scenarioKey, out ScenarioClearRecord rec) && rec.ExpertOrHeroic) return true;
            return false;
        }

        /// <summary>렉킹 크루 익스 클리어 수(영웅별 기록 1회씩).</summary>
        public int WreckingCrewExpertClears()
        {
            int n = 0;
            foreach (HeroProgress hp in Data.Heroes.Values)
                if (hp.Scenarios.TryGetValue("wrecking_crew", out ScenarioClearRecord rec) && rec.Expert) n++;
            return n;
        }

        /// <summary>
        /// 지금까지 받아야 하는 v1.8.0 영웅 보상 횟수(최대 4) —
        /// 위험한 사업·돌연변이 화학식·렉킹 크루 중 하나라도 익스로 깬 서로 다른 영웅 수(v2.6 통일 규칙).
        /// </summary>
        public int Wave1bRewardsEarned() => Math.Min(4, ExpertClearRewards(Wave1bScenarioKeys));

        public bool HasPendingWave1bChoice => PendingHeroChoices(Wave1bPack) > 0 && LockedWave1bHeroes().Count > 0;

        /// <summary>v1.8.0 영웅 보상을 지급한다. 남은 후보가 1명이면 자동 해금.</summary>
        public List<string> GrantWave1bRewards(List<string> unlockedHeroes = null)
        {
            var log = new List<string>();
            int earned = Wave1bRewardsEarned();
            int guard = 0;
            while (Data.Wave1bChoiceGrants < earned && guard++ < 8)
            {
                Data.Wave1bChoiceGrants++;
                List<string> locked = LockedWave1bHeroes();
                if (locked.Count == 0) break;
                if (locked.Count == 1)
                {
                    Data.UnlockedHeroes.Add(locked[0]);
                    Data.HeroChoices[Wave1bPack] = 0;
                    if (unlockedHeroes != null) unlockedHeroes.Add(locked[0]);
                    log.Add("새 영웅 해금: " + HeroNameOf(locked[0]));
                }
                else
                {
                    GrantHeroChoice(Wave1bPack, 1);
                    log.Add("영웅 택1 보상 획득");
                }
            }
            return log;
        }

        /// <summary>v1.8.0 영웅을 택1 보상으로 고른다(남은 1명이면 자동 해금).</summary>
        public bool ChooseWave1bHero(string heroKey)
        {
            if (!ChooseHero(Wave1bPack, heroKey)) return false;
            List<string> locked = LockedWave1bHeroes();
            if (PendingHeroChoices(Wave1bPack) > 0 && locked.Count == 1)
            {
                Data.HeroChoices[Wave1bPack] = 0;
                Data.UnlockedHeroes.Add(locked[0]);
            }
            return true;
        }

        private static string HeroNameOf(string key)
        {
            HeroDeckInfo h = CardDatabase.HeroDeck(key);
            return h != null && h.Key == key ? h.Ko : key;
        }

        // ────────────────────────────────────────── 향후 확장(Wave 영웅 택1 보상)

        /// <summary>영웅 팩 하나를 열고 그 팩의 영웅 중 1명을 고를 수 있게 한다(Wave 1/2 보상 구조).</summary>
        public void GrantHeroChoice(string pack, int count = 1)
        {
            if (string.IsNullOrEmpty(pack) || count <= 0) return;
            Data.HeroChoices.TryGetValue(pack, out int have);
            Data.HeroChoices[pack] = have + count;
        }

        /// <summary>그 팩에서 아직 고르지 않은 선택 횟수.</summary>
        public int PendingHeroChoices(string pack)
        {
            return Data.HeroChoices.TryGetValue(pack, out int n) ? n : 0;
        }

        /// <summary>그 팩의 해금 후보 영웅 키.</summary>
        public static List<string> HeroKeysInPack(string pack)
        {
            var list = new List<string>();
            foreach (HeroDeckInfo h in CardDatabase.HeroDecks)
                if ((string.IsNullOrEmpty(h.Pack) ? CorePack : h.Pack) == pack) list.Add(h.Key);
            return list;
        }

        /// <summary>택1 보상으로 그 팩의 영웅 한 명을 고른다.</summary>
        public bool ChooseHero(string pack, string heroKey)
        {
            if (PendingHeroChoices(pack) <= 0) return false;
            bool allowed = HeroKeysInPack(pack).Contains(heroKey) ||
                           (pack == Wave2Pack && Wave2HeroKeys().Contains(heroKey)) ||
                           (pack == Wave3Pack && Wave3HeroKeys().Contains(heroKey)) ||
                           (pack == Wave4Pack && Wave4HeroKeys().Contains(heroKey)) ||
                           (pack == Wave5Pack && Wave5HeroKeys().Contains(heroKey)) ||
                           (pack == Wave6Pack && Wave6HeroKeys().Contains(heroKey)) ||
                           (pack == Wave7Pack && Wave7HeroKeys().Contains(heroKey)) ||
                           (pack == Wave8Pack && Wave8HeroKeys().Contains(heroKey)) ||
                           (pack == Wave9Pack && Wave9HeroKeys().Contains(heroKey)) ||
                           (pack == Wave10Pack && Wave10HeroKeys().Contains(heroKey)) ||
                           (pack == Wave11Pack && Wave11HeroKeys().Contains(heroKey));
            if (!allowed) return false;
            if (IsHeroUnlocked(heroKey)) return false;
            Data.HeroChoices[pack] = PendingHeroChoices(pack) - 1;
            Data.UnlockedHeroes.Add(heroKey);
            if (TotalPendingChoices() == 0) Data.PendingAutoPick = false;
            return true;
        }

        /// <summary>모든 팩에 남은 택1 선택 횟수 합계.</summary>
        public int TotalPendingChoices()
        {
            int n = 0;
            foreach (KeyValuePair<string, int> kv in Data.HeroChoices) n += Math.Max(0, kv.Value);
            return n;
        }

        /// <summary>
        /// 그 팩 택1 보상의 후보 영웅(아직 잠긴 것만, 화면에 보이는 순서 그대로).
        /// 모바일 해금 창·PC 팝업·자동 해금이 모두 이 순서를 써서 "첫 번째 후보"가 일치한다.
        /// </summary>
        public List<string> LockedChoiceHeroes(string pack)
        {
            switch (pack)
            {
                case Wave1Pack: return LockedWave1Heroes();
                case Wave1bPack: return LockedWave1bHeroes();
                case Wave2Pack: return LockedWave2Heroes();
                case Wave3Pack: return LockedWave3Heroes();
                case Wave4Pack: return LockedWave4Heroes();
                case Wave5Pack: return LockedWave5Heroes();
                case Wave6Pack: return LockedWave6Heroes();
                case Wave7Pack: return LockedWave7Heroes();
                case Wave8Pack: return LockedWave8Heroes();
                case Wave9Pack: return LockedWave9Heroes();
                case Wave10Pack: return LockedWave10Heroes();
                case Wave11Pack: return LockedWave11Heroes();
                default:
                    var list = new List<string>();
                    foreach (string key in HeroKeysInPack(pack))
                        if (!IsHeroUnlocked(key)) list.Add(key);
                    return list;
            }
        }

        /// <summary>
        /// 해금 창을 띄운 상태로 비정상 종료돼도 보상이 대기 상태로 남지 않게,
        /// 창을 보여 주는 쪽에서 자동 해금을 예약하고 저장한다(2026-12-17).
        /// 이미 예약됐거나 남은 선택이 없으면 false.
        /// </summary>
        public bool ArmPendingAutoPick()
        {
            if (Data.PendingAutoPick || TotalPendingChoices() <= 0) return false;
            Data.PendingAutoPick = true;
            return true;
        }

        /// <summary>
        /// v1.8.1 안전장치 — 보상창에서 고르지 않고 앱을 끈 경우, 남은 택1 보상을
        /// 첫 번째 후보 영웅으로 자동 해금한다(2026-12-17 무작위에서 변경).
        /// (창에서 직접 골랐다면 그 영웅으로 이미 확정되어 있을 것이므로 여기서는 고를 것이 없다)
        /// </summary>
        public bool AutoPickPendingChoices()
        {
            if (!Data.PendingAutoPick) return false;
            bool picked = false;
            foreach (string pack in new[] { Wave1Pack, Wave1bPack, Wave2Pack, Wave3Pack, Wave4Pack, Wave5Pack, Wave6Pack, Wave7Pack, Wave8Pack, Wave9Pack, Wave10Pack, Wave11Pack })
            {
                int guard = 0;
                while (PendingHeroChoices(pack) > 0 && guard++ < 8)
                {
                    List<string> locked = LockedChoiceHeroes(pack);
                    if (locked.Count == 0) { Data.HeroChoices[pack] = 0; break; }
                    string pick = locked[0];   // 첫 번째 후보 영웅 자동 해금
                    bool okc = ChooseHero(pack, pick);
                    if (!okc) { Data.HeroChoices[pack] = Math.Max(0, PendingHeroChoices(pack) - 1); }
                    picked = true;
                }
            }
            Data.PendingAutoPick = false;
            return picked;
        }

        /// <summary>캠페인 진행 단계 읽기(향후 캠페인 모드).</summary>
        public int CampaignStage(string campaignKey)
        {
            return Data.Campaigns.TryGetValue(campaignKey, out int stage) ? stage : 0;
        }
        public void SetCampaignStage(string campaignKey, int stage)
        {
            if (string.IsNullOrEmpty(campaignKey) || stage < 0) return;
            if (CampaignStage(campaignKey) >= stage) return;
            Data.Campaigns[campaignKey] = stage;
        }

        public const string RedSkullCampaign = "redskull";

        /// <summary>v1.9.0 — 레드 스컬의 부상 영웅 택1 보상 팩.</summary>
        public const string Wave2Pack = "wave2";

        /// <summary>캠페인 1번 클리어 보상 — 기술 업그레이드 4종.</summary>
        public static readonly string[] CampaignTechPool = { "04155", "04156", "04157", "04158" };

        /// <summary>캠페인 2번 클리어 보상 — 기본 조건 업그레이드 4종.</summary>
        public static readonly string[] CampaignBasicPool = { "04159a", "04160a", "04161a", "04162a" };

        /// <summary>기본 → 개량 업그레이드 대응(4번 클리어 보상).</summary>
        private static readonly Dictionary<string, string> CampaignImproved = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            { "04159a", "04159b" }, { "04160a", "04160b" }, { "04161a", "04161b" }, { "04162a", "04162b" },
        };

        /// <summary>익스퍼트 캠페인에서 섞는 의무 카드 4종.</summary>
        public static readonly string[] CampaignObligations = { "04163", "04164", "04165", "04166" };

        /// <summary>구형식(플레이어별 기록 없음) 저장을 슬롯 주인(1P) 기록으로 마이그레이션한다.</summary>
        internal static void MigrateCampaignPlayers(string ownerKey, CampaignSave c, bool repairObligations = false)
        {
            if (c == null || string.IsNullOrEmpty(ownerKey)) return;
            if (c.Players.Count == 0 && (c.Upgrades.Count > 0 || c.Allies.Count > 0 || c.Obligations.Count > 0))
                c.Players[ownerKey] = new CampaignPlayerRecord
                {
                    Upgrades = new List<string>(c.Upgrades),
                    Allies = new List<string>(c.Allies),
                    Obligations = new List<string>(c.Obligations)
                };
            foreach (CampaignSnapshot snap in c.Snapshots.Values)
            {
                if (snap == null) continue;
                if (snap.Players.Count == 0
                    && (snap.Upgrades.Count > 0 || snap.Allies.Count > 0 || snap.Obligations.Count > 0))
                    snap.Players[ownerKey] = new CampaignPlayerRecord
                    {
                        Upgrades = new List<string>(snap.Upgrades),
                        Allies = new List<string>(snap.Allies),
                        Obligations = new List<string>(snap.Obligations)
                    };
                if (!repairObligations) continue;
                int snapMax = Math.Max(0, snap.Stage - 1);
                foreach (CampaignPlayerRecord rec in snap.Players.Values)
                {
                    if (rec != null && rec.Obligations.Count > snapMax)
                        rec.Obligations.RemoveRange(snapMax, rec.Obligations.Count - snapMax);
                }
                if (snap.Obligations.Count > snapMax)
                    snap.Obligations.RemoveRange(snapMax, snap.Obligations.Count - snapMax);
            }
            // 구세이브 복구(2026-12-23) — 셋업 치료 비용이 선택 즉시 기록되던 시절
            // (2026-12-21 수정 전) 치료하고 끄기를 반복하면 의무가 단계상 가능한 수보다
            // 많이 쌓여, 의무 4장이 다 소모된 것으로 보여 치료 선택지가 영영 안 떴다.
            // 플레이어 한 명이 승리로 확정할 수 있는 의무는 최대 (Stage-1)장이다
            // (치료는 2~5단계 셋업에서 단계마다 1장, 확정은 그 단계 승리 때).
            // 그보다 많은 기록은 버린 판에서 새어 들어간 것이므로 뒤쪽부터 덜어 낸다.
            if (!repairObligations) return;
            int maxObligations = Math.Max(0, c.Stage - 1);
            foreach (CampaignPlayerRecord rec in c.Players.Values)
            {
                if (rec != null && rec.Obligations.Count > maxObligations)
                    rec.Obligations.RemoveRange(maxObligations, rec.Obligations.Count - maxObligations);
            }
            if (c.Obligations.Count > maxObligations)
                c.Obligations.RemoveRange(maxObligations, c.Obligations.Count - maxObligations);
        }

        /// <summary>이 영웅의 레드 스컬 캠페인 저장(없으면 만든다).</summary>
        public CampaignSave CampaignOf(string heroKey)
        {
            HeroProgress hp = HeroRecord(heroKey);
            if (hp.Campaign == null) hp.Campaign = new CampaignSave();
            MigrateCampaignPlayers(heroKey, hp.Campaign);
            return hp.Campaign;
        }

        /// <summary>만들지 않고 읽기만 한다(없으면 null).</summary>
        public CampaignSave FindCampaign(string heroKey)
        {
            HeroProgress hp = HeroRecord(heroKey, false);
            if (hp == null || hp.Campaign == null) return null;
            MigrateCampaignPlayers(heroKey, hp.Campaign);
            return hp.Campaign;
        }

        /// <summary>이 영웅의 캠페인 진행 단계(클리어한 시나리오 수).</summary>
        public int CampaignStageOf(string heroKey)
        {
            CampaignSave c = FindCampaign(heroKey);
            return c == null ? 0 : c.Stage;
        }

        /// <summary>
        /// v2.0 P5 (D-1) — 이 슬롯을 듀오 캠페인으로 표시한다(1P 슬롯 하나에 듀오 진행을 담는다).
        /// 이미 솔로로 진행 중인 슬롯(Stage &gt; 0 · Duo=false)이면 표시하지 않고 false 를 돌려준다.
        /// </summary>
        public bool MarkCampaignDuo(string heroKey)
        {
            if (string.IsNullOrEmpty(heroKey)) return false;
            CampaignSave save = CampaignOf(heroKey);
            if (save.Stage > 0 && !save.Duo) return false;   // 1P 가 솔로로 진행 중 → 2인 캠페인 불가
            save.Duo = true;
            return true;
        }

        /// <summary>
        /// v2.0 P5 — 이 영웅의 슬롯으로 2인 캠페인을 시작할 수 있는가.
        /// 1P 가 솔로 캠페인을 진행 중이면 안 된다(진행 중이 아니면 새 듀오 캠페인으로 시작).
        /// </summary>
        public bool CanStartDuoCampaign(string heroKey)
        {
            CampaignSave save = FindCampaign(heroKey);
            return save == null || save.Stage <= 0 || save.Duo;
        }

        /// <summary>듀오 캠페인으로 플레이어별 남은 체력을 기록한다(값이 없으면 -1).</summary>
        public void SetCampaignPartyHp(string heroKey, IList<int> hpByPlayer)
        {
            CampaignSave save = CampaignOf(heroKey);
            save.PartyHp = new List<int>();
            if (hpByPlayer != null) foreach (int v in hpByPlayer) save.PartyHp.Add(v);
            RefreshSnapshot(save);
        }

        /// <summary>캠페인을 처음부터 다시 — 그 영웅의 진행·체력·캠페인 카드를 모두 지운다.</summary>
        public void ResetCampaign(string heroKey)
        {
            HeroProgress hp = HeroRecord(heroKey);
            hp.Campaign = new CampaignSave();
            ClearCampaignDuoHeroes(RedSkullCampaign, heroKey);
        }

        /// <summary>
        /// v1.9.13 — 지금 상태를 '이 단계를 깬 직후'의 스냅샷으로 저장한다.
        /// (RecordCampaignVictory 가 보상 선택까지 끝낸 뒤 부른다.)
        /// </summary>
        public void CaptureCampaignSnapshot(string heroKey)
        {
            CampaignSave save = FindCampaign(heroKey);
            if (save == null || save.Stage < 1) return;
            save.Snapshots[save.Stage] = SnapshotOf(save);
        }

        private static CampaignSnapshot SnapshotOf(CampaignSave save)
        {
            var snap = new CampaignSnapshot
            {
                Stage = save.Stage,
                Hp = save.Hp,
                DelayCounters = save.DelayCounters,
                Upgrades = new List<string>(save.Upgrades),
                Obligations = new List<string>(save.Obligations),
                Allies = new List<string>(save.Allies),
                PartyHp = new List<int>(save.PartyHp)
            };
            foreach (KeyValuePair<string, CampaignPlayerRecord> kv in save.Players)
                if (kv.Value != null) snap.Players[kv.Key] = kv.Value.Clone();
            return snap;
        }

        /// <summary>보상 카드·동료를 받은 직후, 그 단계의 스냅샷도 같이 맞춘다(있을 때만).</summary>
        private static void RefreshSnapshot(CampaignSave save)
        {
            if (save == null || save.Stage < 1) return;
            if (!save.Snapshots.ContainsKey(save.Stage)) return;
            save.Snapshots[save.Stage] = SnapshotOf(save);
        }

        /// <summary>
        /// v1.9.13 — k번 빌런 단계부터 되돌린다: Stage = k-1, Completed = false,
        /// k-1 단계 스냅샷이 있으면 체력·지연 카운터·캠페인 카드·의무·동료를 그 상태로 복원한다.
        ///  · k 이후 단계(후속 빌런)의 스냅샷은 지운다 — 그 진행은 취소된다.
        ///  · k=1 이면 0단계(처음)로 되돌린다.
        ///  · 구버전 세이브(k-1 스냅샷 없음)는 단계·완료 여부만 최소 정리한다(카드 목록은 그대로).
        /// 시나리오 클리어 기록(Record)은 건드리지 않는다.
        /// </summary>
        public CampaignRollback RollbackCampaign(string heroKey, int stage)
        {
            var result = new CampaignRollback();
            if (string.IsNullOrEmpty(heroKey) || stage < 1) return result;

            HeroProgress hp = HeroRecord(heroKey);
            CampaignSave save = hp.Campaign;
            if (save == null) save = hp.Campaign = new CampaignSave();
            // 아직 깨지 않은 단계(뒤 빌런)는 되돌릴 진행이 없다 — 그대로 둔다.
            if (stage > save.Stage) return result;
            int target = stage - 1;

            // 이 단계 이후의 진행은 취소된다 — 그 단계들의 스냅샷도 함께 지운다.
            foreach (int key in save.Snapshots.Keys.Where(k => k >= stage).ToList())
                save.Snapshots.Remove(key);

            if (target <= 0)
            {
                // k=1 → 0단계(스냅샷 없음). 새 캠페인으로 깨끗하게 되돌린다.
                hp.Campaign = new CampaignSave();
                ClearCampaignDuoHeroes(RedSkullCampaign, heroKey);
                result.SnapshotExisted = true;
                result.SnapshotRestored = true;
                result.Applied = true;
                result.Stage = 0;
                return result;
            }

            if (save.Snapshots.TryGetValue(target, out CampaignSnapshot snap) && snap != null)
            {
                save.Hp = snap.Hp;
                save.DelayCounters = snap.DelayCounters;
                save.Players = new Dictionary<string, CampaignPlayerRecord>(StringComparer.Ordinal);
                foreach (KeyValuePair<string, CampaignPlayerRecord> kv in snap.Players)
                    if (kv.Value != null) save.Players[kv.Key] = kv.Value.Clone();
                save.Upgrades = new List<string>(snap.Upgrades);
                save.Obligations = new List<string>(snap.Obligations);
                save.Allies = new List<string>(snap.Allies);
                save.PartyHp = new List<int>(snap.PartyHp);
                MigrateCampaignPlayers(heroKey, save);
                save.SyncLegacy(heroKey);
                result.SnapshotExisted = true;
                result.SnapshotRestored = true;
            }
            else
            {
                // 구버전 세이브 — 정확한 복원이 불가능하므로 단계만 되돌린다.
                result.SnapshotExisted = false;
                result.SnapshotRestored = false;
            }

            save.Stage = target;
            save.Completed = false;
            save.Failed = false;   // v3.15.3 — 초기화하면 패배 잠금도 풀린다
            result.Applied = true;
            result.Stage = target;
            return result;
        }

        /// <summary>그 캠페인의 N번째 시나리오.</summary>
        public static ScenarioInfo CampaignScenario(string campaignKey, int order)
        {
            foreach (ScenarioInfo s in CardDatabase.Scenarios)
                if (s.CampaignKey == campaignKey && s.CampaignOrder == order) return s;
            return null;
        }

        /// <summary>
        /// 캠페인 시나리오가 목록에 보이는가 — 캠페인의 첫 시나리오가 해금되면 5개 모두 보여 준다.
        /// (잠금은 영웅별 단계로 표시한다: <see cref="IsCampaignScenarioOpen"/>)
        /// </summary>
        public bool CampaignVisible(ScenarioInfo s)
        {
            if (s == null || !s.IsCampaign) return false;
            ScenarioInfo first = CampaignScenario(s.CampaignKey, 1) ?? s;
            return IsScenarioUnlocked(first.Key);
        }

        /// <summary>
        /// 이 영웅이 그 캠페인 시나리오를 시작할 수 있는가 — 영웅별 순차 해금.
        /// v3.15.3 — **지금 진행 차례인 다음 단계 하나만** 열린다(Stage + 1 == CampaignOrder).
        ///  이미 클리어한 단계는 초기화 전까지 다시 플레이할 수 없다(재플레이 차단).
        /// </summary>
        public bool IsCampaignScenarioOpen(string heroKey, ScenarioInfo s)
        {
            if (s == null) return false;
            if (!s.IsCampaign) return IsScenarioUnlocked(s.Key);
            // v2.7 — 갤럭시의 수배자들 캠페인은 자기 슬롯(GmwCampaigns)으로 단계를 센다.
            if (s.CampaignKey == GmwCampaignKey) return IsGmwScenarioOpen(heroKey, s);
            // v3.0 — 매드 타이탄의 그림자 캠페인.
            if (s.CampaignKey == MtsCampaignKey) return IsMtsScenarioOpen(heroKey, s);
            // v3.3 — 사악한 동기 캠페인.
            if (s.CampaignKey == SmCampaignKey) return IsSmScenarioOpen(heroKey, s);
            // v3.10 — 뮤턴트 제네시스 캠페인.
            if (s.CampaignKey == W6CampaignKey) return IsW6ScenarioOpen(heroKey, s);
            // v3.16.1 — 넥스트 에볼루션 캠페인.
            if (s.CampaignKey == NeCampaignKey) return IsNeScenarioOpen(heroKey, s);
            if (s.CampaignKey == AoACampaignKey) return IsAoAScenarioOpen(heroKey, s);   // v3.16.10
            if (s.CampaignKey == AoSCampaignKey) return IsAoSScenarioOpen(heroKey, s);   // v3.16.14
            if (s.CampaignKey == FneCampaignKey) return IsFneScenarioOpen(heroKey, s);   // Wave 11
            if (s.CampaignKey == MojoCampaignKey) return IsMojoScenarioOpen(heroKey, s);   // 모조매니아 미니 캠페인
            // v3.11 — 익스퍼트 캠페인 패배는 이어서 할 수 없다(초기화 후 다시 시작).
            CampaignSave rs = FindCampaign(heroKey);
            // v3.16.11 — 패배해도 그 시나리오부터 다시 도전할 수 있다(Failed 는 잠금 조건이 아니다).
            if (!CampaignVisible(s)) return false;
            // v3.15.3 — 현재 진행 차례의 다음 단계만 열린다(이미 깬 단계는 잠김).
            return CampaignStageOf(heroKey) + 1 == s.CampaignOrder;
        }

        /// <summary>
        /// v3.15.3 — 그 단계를 이미 클리어했는가(재플레이 잠금 안내용).
        /// </summary>
        public bool IsCampaignStageCleared(string heroKey, ScenarioInfo s)
        {
            if (s == null || !s.IsCampaign) return false;
            return CampaignStageFor(heroKey, s.CampaignKey) >= s.CampaignOrder;
        }

        /// <summary>
        /// v3.15.3 — 그 캠페인이 익스퍼트 캠페인 패배로 잠겼는가.
        /// v3.16.11 — 사용자 요청: 시나리오에서 패배해도 캠페인을 잠그지 않고 **패배한 그 시나리오부터**
        ///   다시 도전할 수 있게 한다. 그래서 이 값은 이제 기록용이며 잠금 조건으로 쓰지 않는다
        ///   (예전 세이브에 failed: true 가 남아 있어도 열린다).
        /// </summary>
        public bool IsCampaignFailed(string heroKey, string campaignKey)
        {
            // v3.16.11 — 사용자 요청: 시나리오에서 패배해도 캠페인을 잠그지 않고, 패배한 그
            //   시나리오부터 바로 다시 도전할 수 있다. 저장된 failed:true 는 기록으로만 남기고
            //   잠금 조건으로 쓰지 않는다(예전 세이브도 그대로 열린다).
            return false;
        }

        // ────────────────────────────────────────── v3.15.3 — 익스퍼트 캠페인 모드(1회 선택)

        /// <summary>
        /// 그 캠페인의 익스퍼트 캠페인 모드 여부(null = 아직 정하지 않음 — 구버전 세이브).
        /// </summary>
        public bool? CampaignExpert(string heroKey, string campaignKey)
        {
            if (string.IsNullOrEmpty(campaignKey)) return null;
            if (campaignKey == GmwCampaignKey) { GmwCampaign g = FindGmw(heroKey); return g != null ? g.ExpertCampaign : null; }
            if (campaignKey == MtsCampaignKey) { MtsCampaign m = FindMts(heroKey); return m != null ? m.ExpertCampaign : null; }
            if (campaignKey == SmCampaignKey) { SmCampaign s = FindSm(heroKey); return s != null ? s.ExpertCampaign : null; }
            if (campaignKey == W6CampaignKey) { W6Campaign w = FindW6(heroKey); return w != null ? w.ExpertCampaign : null; }
            if (campaignKey == NeCampaignKey) { W72Campaign n = FindNe(heroKey); return n != null ? n.ExpertCampaign : null; }
            if (campaignKey == AoACampaignKey) { AoACampaign a = FindAoA(heroKey); return a != null ? a.ExpertCampaign : null; }   // v3.16.10
            if (campaignKey == AoSCampaignKey) { AoSCampaign a = FindAoS(heroKey); return a != null ? a.ExpertCampaign : null; }   // v3.16.14
            if (campaignKey == FneCampaignKey) { FneCampaign a = FindFne(heroKey); return a != null ? a.ExpertCampaign : null; }   // Wave 11
            if (campaignKey == MojoCampaignKey) { MojoCampaign a = FindMojo(heroKey); return a != null ? a.ExpertCampaign : null; }
            CampaignSave c = FindCampaign(heroKey);
            return c != null ? c.ExpertCampaign : null;
        }

        /// <summary>그 캠페인의 익스퍼트 캠페인 모드를 저장한다(1단계 시작 때 한 번).</summary>
        public void SetCampaignExpert(string heroKey, string campaignKey, bool expert)
        {
            if (string.IsNullOrEmpty(campaignKey)) return;
            if (campaignKey == GmwCampaignKey) { GmwOf(heroKey).ExpertCampaign = expert; return; }
            if (campaignKey == MtsCampaignKey) { MtsOf(heroKey).ExpertCampaign = expert; return; }
            if (campaignKey == SmCampaignKey) { SmOf(heroKey).ExpertCampaign = expert; return; }
            if (campaignKey == W6CampaignKey) { W6Of(heroKey).ExpertCampaign = expert; return; }
            if (campaignKey == NeCampaignKey) { NeOf(heroKey).ExpertCampaign = expert; return; }
            if (campaignKey == AoACampaignKey) { AoAOf(heroKey).ExpertCampaign = expert; return; }   // v3.16.10
            if (campaignKey == AoSCampaignKey) { AoSOf(heroKey).ExpertCampaign = expert; return; }   // v3.16.14
            if (campaignKey == FneCampaignKey) { FneOf(heroKey).ExpertCampaign = expert; return; }   // Wave 11
            if (campaignKey == MojoCampaignKey) { MojoOf(heroKey).ExpertCampaign = expert; return; }
            CampaignOf(heroKey).ExpertCampaign = expert;
        }

        /// <summary>
        /// v3.16.40 — 그 캠페인의 빌런 난이도 고정값(null = 아직 정하지 않음).
        /// true = 익스퍼트, false = 스탠다드. 캠페인 모드(ExpertCampaign)와 별개로,
        /// 빌런 단계·조우 세트 구성을 정하는 난이도 자체를 캠페인 내내 고정한다.
        /// </summary>
        public bool? CampaignVillainExpert(string heroKey, string campaignKey)
        {
            if (string.IsNullOrEmpty(campaignKey)) return null;
            if (campaignKey == GmwCampaignKey) { GmwCampaign g = FindGmw(heroKey); return g != null ? g.VillainExpert : null; }
            if (campaignKey == MtsCampaignKey) { MtsCampaign m = FindMts(heroKey); return m != null ? m.VillainExpert : null; }
            if (campaignKey == SmCampaignKey) { SmCampaign s = FindSm(heroKey); return s != null ? s.VillainExpert : null; }
            if (campaignKey == W6CampaignKey) { W6Campaign w = FindW6(heroKey); return w != null ? w.VillainExpert : null; }
            if (campaignKey == NeCampaignKey) { W72Campaign n = FindNe(heroKey); return n != null ? n.VillainExpert : null; }
            if (campaignKey == AoACampaignKey) { AoACampaign a = FindAoA(heroKey); return a != null ? a.VillainExpert : null; }
            if (campaignKey == AoSCampaignKey) { AoSCampaign a = FindAoS(heroKey); return a != null ? a.VillainExpert : null; }
            if (campaignKey == FneCampaignKey) { FneCampaign a = FindFne(heroKey); return a != null ? a.VillainExpert : null; }
            if (campaignKey == MojoCampaignKey) { MojoCampaign a = FindMojo(heroKey); return a != null ? a.VillainExpert : null; }
            CampaignSave c = FindCampaign(heroKey);
            return c != null ? c.VillainExpert : null;
        }

        private void SetCampaignVillainExpert(string heroKey, string campaignKey, bool? expert)
        {
            if (string.IsNullOrEmpty(campaignKey)) return;
            if (campaignKey == GmwCampaignKey) { GmwOf(heroKey).VillainExpert = expert; return; }
            if (campaignKey == MtsCampaignKey) { MtsOf(heroKey).VillainExpert = expert; return; }
            if (campaignKey == SmCampaignKey) { SmOf(heroKey).VillainExpert = expert; return; }
            if (campaignKey == W6CampaignKey) { W6Of(heroKey).VillainExpert = expert; return; }
            if (campaignKey == NeCampaignKey) { NeOf(heroKey).VillainExpert = expert; return; }
            if (campaignKey == AoACampaignKey) { AoAOf(heroKey).VillainExpert = expert; return; }
            if (campaignKey == AoSCampaignKey) { AoSOf(heroKey).VillainExpert = expert; return; }
            if (campaignKey == FneCampaignKey) { FneOf(heroKey).VillainExpert = expert; return; }
            if (campaignKey == MojoCampaignKey) { MojoOf(heroKey).VillainExpert = expert; return; }
            CampaignOf(heroKey).VillainExpert = expert;
        }

        /// <summary>
        /// v3.16.40 — 캠페인 빌런 난이도를 처음 정한 값으로 고정한다.
        /// 이미 고정돼 있으면 요청한 난이도와 달라도 고정값을 돌려준다(중간 변경 불가).
        /// 아직 정하지 않았으면(새 캠페인·구버전 세이브) 이번 시작 난이도로 확정한다.
        /// </summary>
        public Difficulty LockCampaignVillainDifficulty(string heroKey, string campaignKey, Difficulty requested)
        {
            if (string.IsNullOrEmpty(campaignKey)) return requested;
            bool? locked = CampaignVillainExpert(heroKey, campaignKey);
            if (locked.HasValue)
            {
                // 결정 사안 5·6 — 맨션 어택·로키의 스커미시/루키(표준 구성)·히로익(전문가 구성)은
                // 캠페인 고정 구성과 같은 쪽일 때만 그대로 쓰고, 반대쪽이면 고정 난이도로 되돌린다.
                if (locked.Value && DifficultyRules.IsExpertBase(requested)) return requested;
                if (!locked.Value && DifficultyRules.IsNormalBase(requested)) return requested;
                return locked.Value ? Difficulty.Expert : Difficulty.Normal;
            }
            SetCampaignVillainExpert(heroKey, campaignKey, DifficultyRules.IsExpertBase(requested));
            return requested;
        }

        /// <summary>v3.16.40 — 캠페인을 처음부터 다시 시작할 때 빌런 난이도 고정을 푼다.</summary>
        public void ClearCampaignVillainDifficulty(string heroKey, string campaignKey)
        {
            SetCampaignVillainExpert(heroKey, campaignKey, null);
        }

        /// <summary>이 영웅이 그 시나리오를 캠페인으로 아직 깨지 않았는가(다음 차례).</summary>
        public bool IsNextCampaignStage(string heroKey, ScenarioInfo s)
        {
            if (s == null || !s.IsCampaign) return false;
            return CampaignStageFor(heroKey, s.CampaignKey) + 1 == s.CampaignOrder;
        }

        // ────────────────────────────────────────── v3.7 — 캠페인 슬롯 공용 접근

        /// <summary>
        /// v3.7 — 캠페인 키에 따른 그 영웅의 진행 단계.
        /// (4개 캠페인은 슬롯을 따로 저장하므로 화면도 각자의 슬롯을 읽어야 한다.)
        /// </summary>
        public int CampaignStageFor(string heroKey, string campaignKey)
        {
            if (string.IsNullOrEmpty(campaignKey)) return 0;
            if (campaignKey == GmwCampaignKey) return GmwStageOf(heroKey);
            if (campaignKey == MtsCampaignKey) return MtsStageOf(heroKey);
            if (campaignKey == SmCampaignKey) return SmStageOf(heroKey);
            if (campaignKey == W6CampaignKey) return W6StageOf(heroKey);
            if (campaignKey == NeCampaignKey) return NeStageOf(heroKey);
            if (campaignKey == AoACampaignKey) return AoAStageOf(heroKey);   // v3.16.10
            if (campaignKey == AoSCampaignKey) return AoSStageOf(heroKey);   // v3.16.14
            if (campaignKey == FneCampaignKey) return FneStageOf(heroKey);   // Wave 11
            if (campaignKey == MojoCampaignKey) return MojoStageOf(heroKey);
            return CampaignStageOf(heroKey);
        }

        /// <summary>그 영웅이 그 캠페인을 끝까지 깼는가(완료 직후 자동 초기화되므로 보통은 false).</summary>
        public bool IsCampaignCompleted(string heroKey, string campaignKey)
        {
            if (string.IsNullOrEmpty(campaignKey)) return false;
            if (campaignKey == GmwCampaignKey)
            {
                GmwCampaign g = FindGmw(heroKey);
                return g != null && g.Completed;
            }
            if (campaignKey == MtsCampaignKey)
            {
                MtsCampaign m = FindMts(heroKey);
                return m != null && m.Completed;
            }
            if (campaignKey == SmCampaignKey)
            {
                SmCampaign s = FindSm(heroKey);
                return s != null && s.Completed;
            }
            if (campaignKey == W6CampaignKey)
            {
                W6Campaign w = FindW6(heroKey);
                return w != null && w.Completed;
            }
            if (campaignKey == NeCampaignKey) return IsNeCampaignCompleted(heroKey);
            if (campaignKey == AoACampaignKey) return IsAoACampaignCompleted(heroKey);   // v3.16.10
            if (campaignKey == AoSCampaignKey) return IsAoSCampaignCompleted(heroKey);   // v3.16.14
            if (campaignKey == FneCampaignKey) return IsFneCampaignCompleted(heroKey);   // Wave 11
            if (campaignKey == MojoCampaignKey)
            {
                MojoCampaign a = FindMojo(heroKey);
                return a != null && a.Completed;
            }
            CampaignSave c = FindCampaign(heroKey);
            return c != null && c.Completed;
        }

        /// <summary>
        /// 2026-12-26 — 끝까지 깬 캠페인 슬롯만 처음 상태로 자동 초기화한다.
        /// 완료 상태(Stage=마지막·Completed=true)에서는 다음 차례가 없어
        /// IsCampaignScenarioOpen 이 전부 닫히고, PC·모바일 선택 화면도
        /// "이미 클리어한 캠페인입니다"로 막아 다시 시작할 길이 없었다.
        /// 초기화 대상은 캠페인 진행 슬롯뿐이다 — 시나리오별 클리어 기록
        /// (스탠/익스·최단 턴·덱 이름)과 해금·영웅 보상은 그대로 남는다.
        /// 진행 중인 캠페인(Completed=false)은 건드리지 않으므로 순차 잠금은 유지된다.
        /// heroKey/campaignKey 를 주면 그 슬롯만, 비우면 전체를 본다.
        /// 초기화한 슬롯 수를 돌려준다(저장 필요 여부 판단용).
        /// </summary>
        public int ResetCompletedCampaigns(string heroKey = null, string campaignKey = null)
        {
            int reset = 0;
            bool Want(string key) => string.IsNullOrEmpty(campaignKey) || campaignKey == key;
            bool Hero(string key) => string.IsNullOrEmpty(heroKey) || heroKey == key;

            if (Want(RedSkullCampaign))
                foreach (KeyValuePair<string, HeroProgress> kv in Data.Heroes.ToList())
                {
                    if (!Hero(kv.Key) || kv.Value == null) continue;
                    if (kv.Value.Campaign != null && kv.Value.Campaign.Completed)
                    {
                        kv.Value.Campaign = new CampaignSave();
                        ClearCampaignDuoHeroes(RedSkullCampaign, kv.Key);
                        reset++;
                    }
                }
            if (Want(GmwCampaignKey)) reset += ResetCompletedSlots(Data.GmwCampaigns, c => c.Completed, () => new GmwCampaign(), Hero, h => ClearCampaignDuoHeroes(GmwCampaignKey, h));
            if (Want(MtsCampaignKey)) reset += ResetCompletedSlots(Data.MtsCampaigns, c => c.Completed, () => new MtsCampaign(), Hero, h => ClearCampaignDuoHeroes(MtsCampaignKey, h));
            if (Want(SmCampaignKey)) reset += ResetCompletedSlots(Data.SmCampaigns, c => c.Completed, () => new SmCampaign(), Hero, h => ClearCampaignDuoHeroes(SmCampaignKey, h));
            if (Want(W6CampaignKey)) reset += ResetCompletedSlots(Data.W6Campaigns, c => c.Completed, () => new W6Campaign(), Hero, h => ClearCampaignDuoHeroes(W6CampaignKey, h));
            if (Want(NeCampaignKey)) reset += ResetCompletedSlots(Data.W72Campaigns, c => c.Completed, () => new W72Campaign(), Hero, h => ClearCampaignDuoHeroes(NeCampaignKey, h));
            if (Want(AoACampaignKey)) reset += ResetCompletedSlots(Data.AoACampaigns, c => c.Completed, () => new AoACampaign(), Hero, h => ClearCampaignDuoHeroes(AoACampaignKey, h));
            if (Want(AoSCampaignKey)) reset += ResetCompletedSlots(Data.AoSCampaigns, c => c.Completed, () => new AoSCampaign(), Hero, h => ClearCampaignDuoHeroes(AoSCampaignKey, h));
            if (Want(FneCampaignKey)) reset += ResetCompletedSlots(Data.FneCampaigns, c => c.Completed, () => new FneCampaign(), Hero, h => ClearCampaignDuoHeroes(FneCampaignKey, h));
            if (Want(MojoCampaignKey)) reset += ResetCompletedSlots(Data.MojoCampaigns, c => c.Completed, () => new MojoCampaign(), Hero, h => ClearCampaignDuoHeroes(MojoCampaignKey, h));
            return reset;
        }

        private static int ResetCompletedSlots<T>(Dictionary<string, T> slots,
            Func<T, bool> completed, Func<T> fresh, Func<string, bool> hero,
            Action<string> onReset = null) where T : class
        {
            if (slots == null) return 0;
            int reset = 0;
            foreach (string key in slots.Keys.ToList())
            {
                if (!hero(key)) continue;
                T slot = slots[key];
                if (slot == null || !completed(slot)) continue;
                slots[key] = fresh();
                if (onReset != null) onReset(key);
                reset++;
            }
            return reset;
        }

        /// <summary>v3.7 — 그 영웅이 그 캠페인을 2인(듀오)으로 진행 중인가.
        /// 일부 구세이브는 Duo 표시가 없어 플레이어별 체력 2개로도 추론한다.</summary>
        public bool IsCampaignDuo(string heroKey, string campaignKey)
        {
            if (string.IsNullOrEmpty(campaignKey)) return false;
            if (campaignKey == GmwCampaignKey)
            {
                GmwCampaign g = FindGmw(heroKey);
                return g != null && (g.Duo || (g.PartyHp != null && g.PartyHp.Count > 1));
            }
            if (campaignKey == MtsCampaignKey)
            {
                MtsCampaign m = FindMts(heroKey);
                return m != null && (m.Duo || (m.PartyHp != null && m.PartyHp.Count > 1));
            }
            if (campaignKey == SmCampaignKey)
            {
                SmCampaign s = FindSm(heroKey);
                return s != null && (s.Duo || (s.PartyHp != null && s.PartyHp.Count > 1));
            }
            if (campaignKey == W6CampaignKey)
            {
                W6Campaign w = FindW6(heroKey);
                return w != null && (w.Duo || (w.PartyHp != null && w.PartyHp.Count > 1));
            }
            if (campaignKey == NeCampaignKey)
            {
                W72Campaign n = FindNe(heroKey);
                // 구세이브에는 Duo 표시가 없어, 플레이어별 체력 2개로 듀오 진행을 추론한다.
                return n != null && (n.Duo || (n.PartyHp != null && n.PartyHp.Count > 1));
            }
            if (campaignKey == AoACampaignKey)
            {
                AoACampaign a = FindAoA(heroKey);
                return a != null && (a.Duo || (a.PartyHp != null && a.PartyHp.Count > 1));
            }
            if (campaignKey == AoSCampaignKey)   // v3.16.14
            {
                AoSCampaign a = FindAoS(heroKey);
                return a != null && (a.Duo || (a.PartyHp != null && a.PartyHp.Count > 1));
            }
            if (campaignKey == FneCampaignKey)   // Wave 11
            {
                FneCampaign a = FindFne(heroKey);
                return a != null && (a.Duo || (a.PartyHp != null && a.PartyHp.Count > 1));
            }
            if (campaignKey == MojoCampaignKey)
            {
                MojoCampaign a = FindMojo(heroKey);
                return a != null && (a.Duo || (a.PartyHp != null && a.PartyHp.Count > 1));
            }
            CampaignSave c = FindCampaign(heroKey);
            return c != null && (c.Duo || (c.PartyHp != null && c.PartyHp.Count > 1));
        }

        /// <summary>
        /// v3.7 (0-9·0-15) — 이 영웅이 그 시나리오의 캠페인을 **반대 모드로** 진행 중인가.
        ///  · 1인 캠페인을 진행 중인 영웅으로 듀오를 시도하면 duo=true 로 안내.
        ///  · 듀오 캠페인을 진행 중인 영웅으로 솔로를 시도하면 duo=false 로 안내.
        /// </summary>
        public bool CampaignModeConflict(string heroKey, ScenarioInfo s, bool duo)
        {
            if (s == null || !s.IsCampaign) return false;
            int stage = CampaignStageFor(heroKey, s.CampaignKey);
            if (stage <= 0) return false;
            return IsCampaignDuo(heroKey, s.CampaignKey) != duo;
        }

        private static string CampaignDuoHeroKey(string campaignKey, string hostHeroKey)
        {
            return (campaignKey ?? "") + "|" + (hostHeroKey ?? "");
        }

        /// <summary>
        /// 멀티 M-5a — 듀오 캠페인 시작 때 호스트(1P)·게스트(2P) 영웅 쌍을
        /// 호스트 진행도에 기록하고, 해당 캠페인 슬롯도 듀오로 표시한다.
        /// 게스트 기기에는 캠페인 진행도를 저장하지 않는다. 게스트의 보상·마켓·
        /// 의무 같은 플레이어별 기록은 기존처럼 호스트 슬롯 안의 게스트 영웅 키
        /// 기록(CampaignPlayerKey)으로 들어간다.
        /// </summary>
        public void RecordCampaignDuoHeroes(string campaignKey, string hostHeroKey, string guestHeroKey)
        {
            if (string.IsNullOrEmpty(campaignKey) || string.IsNullOrEmpty(hostHeroKey) ||
                string.IsNullOrEmpty(guestHeroKey)) return;
            if (Data.CampaignDuoHeroes == null)
                Data.CampaignDuoHeroes = new Dictionary<string, List<string>>(StringComparer.Ordinal);
            Data.CampaignDuoHeroes[CampaignDuoHeroKey(campaignKey, hostHeroKey)] =
                new List<string> { hostHeroKey, guestHeroKey };
            SetCampaignDuoFlag(campaignKey, hostHeroKey);
        }

        private void SetCampaignDuoFlag(string campaignKey, string hostHeroKey)
        {
            if (campaignKey == GmwCampaignKey) { GmwOf(hostHeroKey).Duo = true; return; }
            if (campaignKey == MtsCampaignKey) { MtsOf(hostHeroKey).Duo = true; return; }
            if (campaignKey == SmCampaignKey) { SmOf(hostHeroKey).Duo = true; return; }
            if (campaignKey == W6CampaignKey) { W6Of(hostHeroKey).Duo = true; return; }
            if (campaignKey == NeCampaignKey) { NeOf(hostHeroKey).Duo = true; return; }
            if (campaignKey == AoACampaignKey) { AoAOf(hostHeroKey).Duo = true; return; }
            if (campaignKey == AoSCampaignKey) { AoSOf(hostHeroKey).Duo = true; return; }
            if (campaignKey == FneCampaignKey) { FneOf(hostHeroKey).Duo = true; return; }
            if (campaignKey == MojoCampaignKey) { MojoOf(hostHeroKey).Duo = true; return; }
            CampaignOf(hostHeroKey).Duo = true;
        }

        /// <summary>캠페인 초기화·완료 자동 초기화 때 저장된 듀오 영웅 쌍도 지운다.</summary>
        public void ClearCampaignDuoHeroes(string campaignKey, string hostHeroKey)
        {
            if (Data.CampaignDuoHeroes == null) return;
            Data.CampaignDuoHeroes.Remove(CampaignDuoHeroKey(campaignKey, hostHeroKey));
        }

        /// <summary>
        /// v3.17.21 (2026-12-31) — 캠페인을 시작만 하고 나갔거나 패배해 남은 '듀오 시도 흔적'을 지운다.
        ///  · 0단계: 듀오 캠페인은 시작하는 순간 Duo.cs 가 Duo 표시와 영웅 쌍을 미리 저장하므로,
        ///    이기지 못하고 끝난 판의 흔적이 남으면 나중에 '듀오 진행'으로 잘못 보인다. 0단계면 지운다.
        ///  · 1단계 이상: 진행 중인 캠페인이라 함부로 건드리지 않되, Duo 표시만 있고 짝(저장된 영웅 쌍·
        ///    상대 플레이어 기록)이 전혀 없으며 파티 체력도 1인분이면 옛 버그로 남은 흔적이므로 지운다.
        /// 1인 캠페인을 시작할 때 불러 정리한다. 지운 것이 있으면 true.
        /// </summary>
        public bool ClearStaleDuoAttempt(string heroKey, string campaignKey)
        {
            if (string.IsNullOrEmpty(heroKey) || string.IsNullOrEmpty(campaignKey)) return false;
            int stage;
            try { stage = CampaignStageFor(heroKey, campaignKey); } catch { return false; }
            bool duo;
            try { duo = IsCampaignDuo(heroKey, campaignKey); } catch { duo = false; }
            bool stale = stage <= 0;
            if (!stale && duo)
            {
                // 1단계 이상인데 듀오 근거가 없으면(짝 없음 · 파티 체력 1인분) 옛 흔적이다.
                List<string> pair = null;
                try { pair = CampaignDuoHeroPair(campaignKey, heroKey); } catch { }
                stale = pair == null && PartyHpCount(campaignKey, heroKey) <= 1;
            }
            if (!stale) return false;
            bool changed = false;
            if (Data.CampaignDuoHeroes != null && Data.CampaignDuoHeroes.Remove(CampaignDuoHeroKey(campaignKey, heroKey))) changed = true;
            if (campaignKey == GmwCampaignKey) { GmwCampaign c = FindGmw(heroKey); if (c != null && c.Duo) { c.Duo = false; changed = true; } }
            else if (campaignKey == MtsCampaignKey) { MtsCampaign c = FindMts(heroKey); if (c != null && c.Duo) { c.Duo = false; changed = true; } }
            else if (campaignKey == SmCampaignKey) { SmCampaign c = FindSm(heroKey); if (c != null && c.Duo) { c.Duo = false; changed = true; } }
            else if (campaignKey == W6CampaignKey) { W6Campaign c = FindW6(heroKey); if (c != null && c.Duo) { c.Duo = false; changed = true; } }
            else if (campaignKey == NeCampaignKey) { W72Campaign c = FindNe(heroKey); if (c != null && c.Duo) { c.Duo = false; changed = true; } }
            else if (campaignKey == AoACampaignKey) { AoACampaign c = FindAoA(heroKey); if (c != null && c.Duo) { c.Duo = false; changed = true; } }
            else if (campaignKey == AoSCampaignKey) { AoSCampaign c = FindAoS(heroKey); if (c != null && c.Duo) { c.Duo = false; changed = true; } }
            else if (campaignKey == FneCampaignKey) { FneCampaign c = FindFne(heroKey); if (c != null && c.Duo) { c.Duo = false; changed = true; } }
            else if (campaignKey == MojoCampaignKey) { MojoCampaign c = FindMojo(heroKey); if (c != null && c.Duo) { c.Duo = false; changed = true; } }
            else { CampaignSave c = FindCampaign(heroKey); if (c != null && c.Duo) { c.Duo = false; changed = true; } }
            return changed;
        }

        /// <summary>그 캠페인 슬롯에 기록된 파티 체력 개수(1인·기록 없음 = 0·1).</summary>
        private int PartyHpCount(string campaignKey, string heroKey)
        {
            if (campaignKey == GmwCampaignKey) { GmwCampaign c = FindGmw(heroKey); return c != null && c.PartyHp != null ? c.PartyHp.Count : 0; }
            if (campaignKey == MtsCampaignKey) { MtsCampaign c = FindMts(heroKey); return c != null && c.PartyHp != null ? c.PartyHp.Count : 0; }
            if (campaignKey == SmCampaignKey) { SmCampaign c = FindSm(heroKey); return c != null && c.PartyHp != null ? c.PartyHp.Count : 0; }
            if (campaignKey == W6CampaignKey) { W6Campaign c = FindW6(heroKey); return c != null && c.PartyHp != null ? c.PartyHp.Count : 0; }
            if (campaignKey == NeCampaignKey) { W72Campaign c = FindNe(heroKey); return c != null && c.PartyHp != null ? c.PartyHp.Count : 0; }
            if (campaignKey == AoACampaignKey) { AoACampaign c = FindAoA(heroKey); return c != null && c.PartyHp != null ? c.PartyHp.Count : 0; }
            if (campaignKey == AoSCampaignKey) { AoSCampaign c = FindAoS(heroKey); return c != null && c.PartyHp != null ? c.PartyHp.Count : 0; }
            if (campaignKey == FneCampaignKey) { FneCampaign c = FindFne(heroKey); return c != null && c.PartyHp != null ? c.PartyHp.Count : 0; }
            if (campaignKey == MojoCampaignKey) { MojoCampaign c = FindMojo(heroKey); return c != null && c.PartyHp != null ? c.PartyHp.Count : 0; }
            CampaignSave s = FindCampaign(heroKey);
            return s != null && s.PartyHp != null ? s.PartyHp.Count : 0;
        }

        /// <summary>
        /// 멀티 M-5a — 이 호스트 영웅 슬롯의 듀오 캠페인 영웅 쌍 [호스트, 게스트].
        /// 저장된 쌍이 없으면 구세이브 폴백으로 레드 스컬·GMW의 플레이어별 기록
        /// 키에서 게스트 영웅을 추론한다. 솔로로 진행 중인 슬롯에서는 돌려주지 않는다.
        /// </summary>
        public List<string> CampaignDuoHeroPair(string campaignKey, string hostHeroKey)
        {
            if (string.IsNullOrEmpty(campaignKey) || string.IsNullOrEmpty(hostHeroKey)) return null;
            int stage = CampaignStageFor(hostHeroKey, campaignKey);
            bool duo = IsCampaignDuo(hostHeroKey, campaignKey);
            if (stage > 0 && !duo) return null;

            List<string> pair;
            if (Data.CampaignDuoHeroes != null &&
                Data.CampaignDuoHeroes.TryGetValue(CampaignDuoHeroKey(campaignKey, hostHeroKey), out pair) &&
                pair != null && pair.Count == 2 && pair[0] == hostHeroKey &&
                !string.IsNullOrEmpty(pair[1]))
                return new List<string>(pair);

            if (!duo) return null;
            string guest = null;
            if (campaignKey == RedSkullCampaign)
            {
                CampaignSave save = FindCampaign(hostHeroKey);
                if (save != null) guest = GuestHeroFromRecordKeys(save.Players.Keys, hostHeroKey);
            }
            else if (campaignKey == GmwCampaignKey)
            {
                GmwCampaign save = FindGmw(hostHeroKey);
                if (save != null) guest = GuestHeroFromRecordKeys(save.Players.Keys, hostHeroKey);
            }
            return string.IsNullOrEmpty(guest) ? null : new List<string> { hostHeroKey, guest };
        }

        private static string GuestHeroFromRecordKeys(IEnumerable<string> keys, string hostHeroKey)
        {
            string sameHeroGuest = null;
            foreach (string key in keys ?? Enumerable.Empty<string>())
            {
                if (string.IsNullOrEmpty(key) || key == hostHeroKey) continue;
                if (key == hostHeroKey + "#2") { sameHeroGuest = hostHeroKey; continue; }
                return key.EndsWith("#2", StringComparison.Ordinal)
                    ? key.Substring(0, key.Length - 2) : key;
            }
            return sameHeroGuest;
        }

        /// <summary>캠페인 키의 호스트 영웅별 듀오 영웅 쌍(메뉴 campHeroesByHero용).</summary>
        public Dictionary<string, List<string>> CampaignDuoHeroPairs(string campaignKey)
        {
            var result = new Dictionary<string, List<string>>(StringComparer.Ordinal);
            if (string.IsNullOrEmpty(campaignKey)) return result;
            var hosts = new HashSet<string>(StringComparer.Ordinal);
            if (Data.CampaignDuoHeroes != null)
            {
                string prefix = campaignKey + "|";
                foreach (string key in Data.CampaignDuoHeroes.Keys)
                    if (key != null && key.StartsWith(prefix, StringComparison.Ordinal))
                        hosts.Add(key.Substring(prefix.Length));
            }
            foreach (string host in Data.Heroes.Keys) hosts.Add(host);
            foreach (string host in hosts)
            {
                List<string> pair = CampaignDuoHeroPair(campaignKey, host);
                if (pair != null && pair.Count == 2) result[host] = pair;
            }
            return result;
        }

        /// <summary>
        /// 캠페인 시나리오 승리를 기록한다.
        ///  · 순서대로 깼을 때만 단계가 올라간다(이미 깬 시나리오 재플레이는 기록만).
        ///  · 남은 체력·지연 카운터를 저장하고, 정해진 보상(택1) 종류를 돌려준다.
        /// </summary>
        public CampaignVictory ApplyCampaignVictory(string heroKey, ScenarioInfo s, int hpLeft, int delayCounters,
            bool hydraPrisonInPlay = false, IList<string> experiments = null,
            IList<int> engaged = null, IList<string> removedAllies = null,
            IList<string> improvedPlayerKeys = null)
        {
            var result = new CampaignVictory();
            if (s == null || !s.IsCampaign) return result;
            CampaignSave save = CampaignOf(heroKey);
            int order = s.CampaignOrder;
            result.Order = order;
            bool firstClear = order == save.Stage + 1;
            if (firstClear)
            {
                save.Stage = order;
                result.FirstClearOfStage = true;
                if (order == 2) save.DelayCounters = Math.Max(0, delayCounters);
                if (order >= 5) save.Completed = true;
                if (order == 1)
                {
                    result.Reward = CampaignRewardKind.Tech;
                    // 업그레이드는 플레이어마다 고른다 — 이미 가진 것 제외는 고르는 쪽에서 플레이어별로 한다.
                    result.RewardPool.AddRange(CampaignTechPool);
                }
                else if (order == 2)
                {
                    result.Reward = CampaignRewardKind.Basic;
                    result.RewardPool.AddRange(CampaignBasicPool);
                }
                else if (order == 4 && !hydraPrisonInPlay)
                {
                    // 4번(졸라) 클리어 — **히드라 감옥이 플레이에 없을 때만** 기본 조건 업그레이드를 개량판으로.
                    // 플레이어별 기록 전부에 적용한다.
                    foreach (var kv in save.Players)
                    {
                        // 시나리오 구성 전수조사 구간2 — 룰북 p.12: 히어로 형태인
                        // 플레이어만, 원하면(may) 개량판으로 바꾼다. 호출 쪽이
                        // 형태·선택을 확인한 플레이어 키만 넘긴다(null이면 기존 동작).
                        if (improvedPlayerKeys != null && !improvedPlayerKeys.Contains(kv.Key))
                            continue;
                        CampaignPlayerRecord rec = kv.Value;
                        for (int i = 0; i < rec.Upgrades.Count; i++)
                        {
                            string code = rec.Upgrades[i];
                            if (!CampaignImproved.TryGetValue(code, out string improved)) continue;
                            rec.Upgrades[i] = improved;
                            string line = code + "->" + improved;
                            if (!result.Improved.Contains(line)) result.Improved.Add(line);
                        }
                    }
                    save.SyncLegacy(heroKey);
                }
            }
            if (experiments != null)
                foreach (string code in experiments)
                    if (!string.IsNullOrEmpty(code) && !save.Experiments.Contains(code)) save.Experiments.Add(code);
            if (engaged != null) save.Engaged = new List<int>(engaged);
            if (removedAllies != null)
                foreach (string code in removedAllies)
                    if (!string.IsNullOrEmpty(code) && !save.RemovedAllies.Contains(code)) save.RemovedAllies.Add(code);
            if (hpLeft >= 0) save.Hp = hpLeft;
            result.Applied = true;
            result.Stage = save.Stage;
            result.CampaignCompleted = save.Completed && firstClear;
            // v1.9.13 — 순서대로 깬 단계에만 '클리어 직후' 스냅샷을 남긴다.
            //   (이미 깬 단계를 다시 플레이해도 스냅샷을 덮어쓰지 않는다 — 되돌리기 기준이 흔들리지 않게.)
            if (firstClear) save.Snapshots[order] = SnapshotOf(save);
            return result;
        }

        /// <summary>캠페인 보상으로 고른 카드를 그 플레이어 기록에 남긴다.</summary>
        public void TakeCampaignUpgrade(string heroKey, string code, string playerKey = null)
        {
            if (string.IsNullOrEmpty(code)) return;
            CampaignSave save = CampaignOf(heroKey);
            CampaignPlayerRecord rec = save.RecordFor(string.IsNullOrEmpty(playerKey) ? heroKey : playerKey);
            if (!rec.Upgrades.Contains(code)) rec.Upgrades.Add(code);
            save.SyncLegacy(heroKey);
            RefreshSnapshot(save);   // v1.9.13 — 보상도 그 단계의 클리어 상태에 포함된다
        }

        /// <summary>구출한 동료를 데려갈 플레이어 기록에 남긴다(그 플레이어 덱에 들어간다).</summary>
        public void TakeCampaignAlly(string heroKey, string code, string playerKey = null)
        {
            if (string.IsNullOrEmpty(code)) return;
            CampaignSave save = CampaignOf(heroKey);
            CampaignPlayerRecord rec = save.RecordFor(string.IsNullOrEmpty(playerKey) ? heroKey : playerKey);
            if (!rec.Allies.Contains(code)) rec.Allies.Add(code);
            save.SyncLegacy(heroKey);
            RefreshSnapshot(save);   // v1.9.13 — 데려갈 동료도 그 단계의 클리어 상태에 포함된다
        }

        /// <summary>그 플레이어가 데려가는 구출 동료.</summary>
        public List<string> CampaignAllies(string heroKey, string playerKey = null)
        {
            CampaignSave c = FindCampaign(heroKey);
            if (c == null) return new List<string>();
            CampaignPlayerRecord rec = c.FindRecord(string.IsNullOrEmpty(playerKey) ? heroKey : playerKey);
            return rec == null ? new List<string>() : new List<string>(rec.Allies);
        }

        /// <summary>그 플레이어의 캠페인 카드 목록(덱에 추가된 것).</summary>
        public List<string> CampaignCards(string heroKey, string playerKey = null)
        {
            CampaignSave c = FindCampaign(heroKey);
            if (c == null) return new List<string>();
            CampaignPlayerRecord rec = c.FindRecord(string.IsNullOrEmpty(playerKey) ? heroKey : playerKey);
            return rec == null ? new List<string>() : new List<string>(rec.Upgrades);
        }

        /// <summary>캠페인 4번 보상 — 기본 업그레이드를 개량판으로 바꿨는가.</summary>
        public static bool IsImprovedCampaignCard(string code)
        {
            foreach (string v in CampaignImproved.Values)
                if (v == code) return true;
            return false;
        }

        // ────────────────────────────────────────── v1.9.0 레드 스컬 영웅 택1 보상

        /// <summary>아직 해금되지 않은 레드 스컬 영웅(호크아이·스파이더우먼).</summary>
        public List<string> LockedWave2Heroes()
        {
            var list = new List<string>();
            foreach (string key in Wave2HeroKeys())
                if (!IsHeroUnlocked(key)) list.Add(key);
            return list;
        }

        /// <summary>
        /// v1.9.2 — 레드 스컬 익스 클리어 보상 후보: 호크아이·스파이더우먼 + 앤트맨·와스프·퀵실버·스칼렛 위치.
        /// (네 영웅은 각자의 영웅 팩에 들어 있지만 보상 풀은 하나로 묶는다.)
        /// </summary>
        public static readonly string[] Wave2ChoicePacks = { "wave2", "ant", "wsp", "qsv", "scw" };

        public static List<string> Wave2HeroKeys()
        {
            var list = new List<string>();
            foreach (string pack in Wave2ChoicePacks) list.AddRange(HeroKeysInPack(pack));
            return list;
        }

        /// <summary>레드 스컬 시나리오를 익스로 깬 고유 시나리오 수(0~5).</summary>
        public int RedSkullExpertClears()
        {
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (ScenarioInfo s in CardDatabase.Scenarios)
            {
                if (!s.IsCampaign) continue;
                foreach (HeroProgress hp in Data.Heroes.Values)
                {
                    if (hp.Scenarios.TryGetValue(s.Key, out ScenarioClearRecord rec) && rec.ExpertOrHeroic)
                    {
                        seen.Add(s.Key);
                        break;
                    }
                }
            }
            return seen.Count;
        }

        /// <summary>
        /// 지금까지 받아야 하는 레드 스컬·캉 영웅 보상 횟수(최대 4) —
        /// Wave 2 시나리오 6개 중 하나라도 익스로 깬 서로 다른 영웅 수(v2.6 통일 규칙).
        /// </summary>
        public int Wave2RewardsEarned() => Math.Min(4, ExpertClearRewards(Wave2ScenarioKeys));

        public bool HasPendingWave2Choice => PendingHeroChoices(Wave2Pack) > 0 && LockedWave2Heroes().Count > 0;

        /// <summary>레드 스컬 익스 클리어 수에 맞춰 영웅 택1 보상을 지급한다(남은 후보 1명이면 자동 해금).</summary>
        public List<string> GrantWave2Rewards(List<string> unlockedHeroes = null)
        {
            var log = new List<string>();
            int earned = Wave2RewardsEarned();
            int guard = 0;
            while (Data.Wave2ChoiceGrants < earned && guard++ < 4)
            {
                Data.Wave2ChoiceGrants++;
                List<string> locked = LockedWave2Heroes();
                if (locked.Count == 0) break;
                if (locked.Count == 1)
                {
                    Data.UnlockedHeroes.Add(locked[0]);
                    Data.HeroChoices[Wave2Pack] = 0;
                    if (unlockedHeroes != null) unlockedHeroes.Add(locked[0]);
                    log.Add("새 영웅 해금: " + HeroNameOf(locked[0]));
                }
                else
                {
                    GrantHeroChoice(Wave2Pack, 1);
                    log.Add("영웅 택1 보상 획득");
                }
            }
            return log;
        }

        /// <summary>레드 스컬 영웅을 택1 보상으로 고른다(남은 1명이면 자동 해금).</summary>
        public bool ChooseWave2Hero(string heroKey)
        {
            if (!ChooseHero(Wave2Pack, heroKey)) return false;
            List<string> locked = LockedWave2Heroes();
            if (PendingHeroChoices(Wave2Pack) > 0 && locked.Count == 1)
            {
                Data.HeroChoices[Wave2Pack] = 0;
                Data.UnlockedHeroes.Add(locked[0]);
            }
            return true;
        }

        // ────────────────────────────────────────── v2.6 Wave 3 (갤럭시의 수배자들) 영웅 팩 보상

        /// <summary>Wave 3 영웅 팩 보상 팩 키.</summary>
        public const string Wave3Pack = "wave3";

        /// <summary>Wave 3 영웅 팩 4종(스타로드·가모라·드랙스·베놈). 그루트·로켓은 캠페인 동봉 영웅이다.</summary>
        public static readonly string[] Wave3ChoicePacks = { "stld", "gam", "drax", "vnm" };

        public static List<string> Wave3HeroKeys()
        {
            var list = new List<string>();
            foreach (string pack in Wave3ChoicePacks) list.AddRange(HeroKeysInPack(pack));
            return list;
        }

        /// <summary>아직 해금되지 않은 Wave 3 영웅 팩 4종.</summary>
        public List<string> LockedWave3Heroes()
        {
            var list = new List<string>();
            foreach (string key in Wave3HeroKeys())
                if (!IsHeroUnlocked(key)) list.Add(key);
            return list;
        }

        public bool HasPendingWave3Choice => PendingHeroChoices(Wave3Pack) > 0 && LockedWave3Heroes().Count > 0;

        /// <summary>지금까지 받아야 하는 Wave 3 영웅 보상 횟수(최대 4) — 갤럭시의 수배자들 시나리오를 익스로 깬 서로 다른 영웅 수.</summary>
        public int Wave3RewardsEarned() => Math.Min(4, ExpertClearRewards(Wave3ScenarioKeys));

        /// <summary>
        /// 갤럭시의 수배자들 시나리오를 익스로 깬 서로 다른 영웅 수만큼 영웅 택1 보상을 지급한다(남은 후보 1명이면 자동 해금).
        /// </summary>
        public List<string> GrantWave3Rewards(List<string> unlockedHeroes = null)
        {
            var log = new List<string>();
            int earned = Math.Min(4, ExpertClearRewards(Wave3ScenarioKeys));
            int guard = 0;
            while (Data.Wave3ChoiceGrants < earned && guard++ < 8)
            {
                Data.Wave3ChoiceGrants++;
                List<string> locked = LockedWave3Heroes();
                if (locked.Count == 0) break;
                if (locked.Count == 1)
                {
                    Data.UnlockedHeroes.Add(locked[0]);
                    Data.HeroChoices[Wave3Pack] = 0;
                    if (unlockedHeroes != null) unlockedHeroes.Add(locked[0]);
                    log.Add("새 영웅 해금: " + HeroNameOf(locked[0]));
                }
                else
                {
                    GrantHeroChoice(Wave3Pack, 1);
                    log.Add("영웅 택1 보상 획득");
                }
            }
            return log;
        }

        /// <summary>Wave 3 영웅을 택1 보상으로 고른다(남은 1명이면 자동 해금).</summary>
        public bool ChooseWave3Hero(string heroKey)
        {
            if (!ChooseHero(Wave3Pack, heroKey)) return false;
            List<string> locked = LockedWave3Heroes();
            if (PendingHeroChoices(Wave3Pack) > 0 && locked.Count == 1)
            {
                Data.HeroChoices[Wave3Pack] = 0;
                Data.UnlockedHeroes.Add(locked[0]);
            }
            return true;
        }

        // ────────────────────────────────────────── v2.9 Wave 4 (매드 타이탄의 그림자 · 더 후드) 영웅 팩 보상

        /// <summary>Wave 4 영웅 팩 보상 팩 키.</summary>
        public const string Wave4Pack = "wave4";

        /// <summary>Wave 4 영웅 팩 4종(네뷸라·워 머신·발키리·비전). 스펙트럼·아담 워록은 캠페인 동봉 영웅이다.</summary>
        public static readonly string[] Wave4ChoicePacks = { "nebu", "warm", "valk", "vision" };

        public static List<string> Wave4HeroKeys()
        {
            var list = new List<string>();
            foreach (string pack in Wave4ChoicePacks) list.AddRange(HeroKeysInPack(pack));
            return list;
        }

        /// <summary>아직 해금되지 않은 Wave 4 영웅 팩 4종.</summary>
        public List<string> LockedWave4Heroes()
        {
            var list = new List<string>();
            foreach (string key in Wave4HeroKeys())
                if (!IsHeroUnlocked(key)) list.Add(key);
            return list;
        }

        public bool HasPendingWave4Choice => PendingHeroChoices(Wave4Pack) > 0 && LockedWave4Heroes().Count > 0;

        /// <summary>지금까지 받아야 하는 Wave 4 영웅 보상 횟수(최대 4) — 매드 타이탄·더 후드 시나리오를 익스로 깬 서로 다른 영웅 수.</summary>
        public int Wave4RewardsEarned() => Math.Min(4, ExpertClearRewards(Wave4ScenarioKeys));

        /// <summary>
        /// 매드 타이탄의 그림자·더 후드 시나리오를 익스로 깬 서로 다른 영웅 수만큼 영웅 택1 보상을 지급한다
        /// (남은 후보 1명이면 자동 해금).
        /// </summary>
        public List<string> GrantWave4Rewards(List<string> unlockedHeroes = null)
        {
            var log = new List<string>();
            int earned = Math.Min(4, ExpertClearRewards(Wave4ScenarioKeys));
            int guard = 0;
            while (Data.Wave4ChoiceGrants < earned && guard++ < 8)
            {
                Data.Wave4ChoiceGrants++;
                List<string> locked = LockedWave4Heroes();
                if (locked.Count == 0) break;
                if (locked.Count == 1)
                {
                    Data.UnlockedHeroes.Add(locked[0]);
                    Data.HeroChoices[Wave4Pack] = 0;
                    if (unlockedHeroes != null) unlockedHeroes.Add(locked[0]);
                    log.Add("새 영웅 해금: " + HeroNameOf(locked[0]));
                }
                else
                {
                    GrantHeroChoice(Wave4Pack, 1);
                    log.Add("영웅 택1 보상 획득");
                }
            }
            return log;
        }

        /// <summary>Wave 4 영웅을 택1 보상으로 고른다(남은 1명이면 자동 해금).</summary>
        public bool ChooseWave4Hero(string heroKey)
        {
            if (!ChooseHero(Wave4Pack, heroKey)) return false;
            List<string> locked = LockedWave4Heroes();
            if (PendingHeroChoices(Wave4Pack) > 0 && locked.Count == 1)
            {
                Data.HeroChoices[Wave4Pack] = 0;
                Data.UnlockedHeroes.Add(locked[0]);
            }
            return true;
        }

        // ────────────────────────────────────────── v3.2 Wave 5 (사악한 동기) 영웅 팩 보상

        /// <summary>Wave 5 영웅 팩 보상 팩 키.</summary>
        public const string Wave5Pack = "wave5";

        /// <summary>Wave 5 영웅 팩 4종(노바·아이언하트·스파이더햄·SP//dr). 고스트 스파이더·마일즈는 캠페인 동봉 영웅이다.</summary>
        public static readonly string[] Wave5ChoicePacks = { "nova", "ironheart", "spiderham", "spdr" };

        public static List<string> Wave5HeroKeys()
        {
            var list = new List<string>();
            foreach (string pack in Wave5ChoicePacks) list.AddRange(HeroKeysInPack(pack));
            return list;
        }

        /// <summary>아직 해금되지 않은 Wave 5 영웅 팩 4종.</summary>
        public List<string> LockedWave5Heroes()
        {
            var list = new List<string>();
            foreach (string key in Wave5HeroKeys())
                if (!IsHeroUnlocked(key)) list.Add(key);
            return list;
        }

        public bool HasPendingWave5Choice => PendingHeroChoices(Wave5Pack) > 0 && LockedWave5Heroes().Count > 0;

        /// <summary>지금까지 받아야 하는 Wave 5 영웅 보상 횟수(최대 4) — 사악한 동기 시나리오를 익스로 깬 서로 다른 영웅 수.</summary>
        public int Wave5RewardsEarned() => Math.Min(4, ExpertClearRewards(Wave5ScenarioKeys));

        /// <summary>
        /// 사악한 동기 시나리오를 익스로 깬 서로 다른 영웅 수만큼 영웅 택1 보상을 지급한다
        /// (남은 후보 1명이면 자동 해금).
        /// </summary>
        public List<string> GrantWave5Rewards(List<string> unlockedHeroes = null)
        {
            var log = new List<string>();
            int earned = Math.Min(4, ExpertClearRewards(Wave5ScenarioKeys));
            int guard = 0;
            while (Data.Wave5ChoiceGrants < earned && guard++ < 8)
            {
                Data.Wave5ChoiceGrants++;
                List<string> locked = LockedWave5Heroes();
                if (locked.Count == 0) break;
                if (locked.Count == 1)
                {
                    Data.UnlockedHeroes.Add(locked[0]);
                    Data.HeroChoices[Wave5Pack] = 0;
                    if (unlockedHeroes != null) unlockedHeroes.Add(locked[0]);
                    log.Add("새 영웅 해금: " + HeroNameOf(locked[0]));
                }
                else
                {
                    GrantHeroChoice(Wave5Pack, 1);
                    log.Add("영웅 택1 보상 획득");
                }
            }
            return log;
        }

        /// <summary>Wave 5 영웅을 택1 보상으로 고른다(남은 1명이면 자동 해금).</summary>
        public bool ChooseWave5Hero(string heroKey)
        {
            if (!ChooseHero(Wave5Pack, heroKey)) return false;
            List<string> locked = LockedWave5Heroes();
            if (PendingHeroChoices(Wave5Pack) > 0 && locked.Count == 1)
            {
                Data.HeroChoices[Wave5Pack] = 0;
                Data.UnlockedHeroes.Add(locked[0]);
            }
            return true;
        }

        // ────────────────────────────────────────── v3.12 Wave 6 (뮤턴트 제네시스) 영웅 팩 보상

        /// <summary>Wave 6 영웅 팩 보상 팩 키.</summary>
        public const string Wave6Pack = "wave6";

        /// <summary>
        /// Wave 6 영웅 팩(사이클롭스·피닉스·울버린·스톰·갬빗·로그). 콜로서스·섀도우캣은 박스 동봉 영웅이다.
        /// (v3.14 — 갬빗·로그 팩을 추가하며 최대 보상 횟수를 6으로 늘렸다.)
        /// </summary>
        public static readonly string[] Wave6ChoicePacks =
            { "cyclops", "phoenix", "wolverine", "storm", "gambit", "rogue" };

        public static List<string> Wave6HeroKeys()
        {
            var list = new List<string>();
            foreach (string pack in Wave6ChoicePacks) list.AddRange(HeroKeysInPack(pack));
            return list;
        }

        /// <summary>아직 해금되지 않은 Wave 6 영웅 팩.</summary>
        public List<string> LockedWave6Heroes()
        {
            var list = new List<string>();
            foreach (string key in Wave6HeroKeys())
                if (!IsHeroUnlocked(key)) list.Add(key);
            return list;
        }

        public bool HasPendingWave6Choice => PendingHeroChoices(Wave6Pack) > 0 && LockedWave6Heroes().Count > 0;

        /// <summary>지금까지 받아야 하는 Wave 6 영웅 보상 횟수(최대 6) — 뮤턴트 제네시스 시나리오를 익스로 깬 서로 다른 영웅 수.</summary>
        public int Wave6RewardsEarned() => Math.Min(6, ExpertClearRewards(Wave6ScenarioKeys));

        /// <summary>
        /// 뮤턴트 제네시스 시나리오를 익스로 깬 서로 다른 영웅 수만큼 영웅 택1 보상을 지급한다
        /// (남은 후보 1명이면 자동 해금).
        /// </summary>
        public List<string> GrantWave6Rewards(List<string> unlockedHeroes = null)
        {
            var log = new List<string>();
            int earned = Math.Min(6, ExpertClearRewards(Wave6ScenarioKeys));
            int guard = 0;
            while (Data.Wave6ChoiceGrants < earned && guard++ < 10)
            {
                Data.Wave6ChoiceGrants++;
                List<string> locked = LockedWave6Heroes();
                if (locked.Count == 0) break;
                if (locked.Count == 1)
                {
                    Data.UnlockedHeroes.Add(locked[0]);
                    Data.HeroChoices[Wave6Pack] = 0;
                    if (unlockedHeroes != null) unlockedHeroes.Add(locked[0]);
                    log.Add("새 영웅 해금: " + HeroNameOf(locked[0]));
                }
                else
                {
                    GrantHeroChoice(Wave6Pack, 1);
                    log.Add("영웅 택1 보상 획득");
                }
            }
            return log;
        }

        /// <summary>Wave 6 영웅을 택1 보상으로 고른다(남은 1명이면 자동 해금).</summary>
        public bool ChooseWave6Hero(string heroKey)
        {
            if (!ChooseHero(Wave6Pack, heroKey)) return false;
            List<string> locked = LockedWave6Heroes();
            if (PendingHeroChoices(Wave6Pack) > 0 && locked.Count == 1)
            {
                Data.HeroChoices[Wave6Pack] = 0;
                Data.UnlockedHeroes.Add(locked[0]);
            }
            return true;
        }

        // ────────────────────────────────────────── v3.16.3 Wave 7 (넥스트 에볼루션) 영웅 팩 보상

        /// <summary>Wave 7 영웅 팩 보상 팩 키.</summary>
        public const string Wave7Pack = "wave7";

        /// <summary>
        /// Wave 7 영웅 팩(사일록·엔젤·X-23·데드풀). 케이블·도미노는 박스 동봉 영웅이다.
        /// v3.16.2에서 사일록·엔젤을 넣을 때 보상 경로를 연결하지 않아 두 영웅이 잠긴 채 남아 있었다(이번에 추가).
        /// </summary>
        public static readonly string[] Wave7ChoicePacks = { "psylocke", "angel", "x23", "deadpool" };

        /// <summary>v3.16.3 — Wave 7: 넥스트 에볼루션 5시나리오.</summary>
        public static readonly string[] Wave7ScenarioKeys = { "morlock_siege", "on_the_run", "juggernaut", "mister_sinister", "stryfe" };

        public static List<string> Wave7HeroKeys()
        {
            var list = new List<string>();
            foreach (string pack in Wave7ChoicePacks) list.AddRange(HeroKeysInPack(pack));
            return list;
        }

        /// <summary>아직 해금되지 않은 Wave 7 영웅 팩.</summary>
        public List<string> LockedWave7Heroes()
        {
            var list = new List<string>();
            foreach (string key in Wave7HeroKeys())
                if (!IsHeroUnlocked(key)) list.Add(key);
            return list;
        }

        public bool HasPendingWave7Choice => PendingHeroChoices(Wave7Pack) > 0 && LockedWave7Heroes().Count > 0;

        /// <summary>Wave 7 영웅 보상 횟수(최대 4) — 넥스트 에볼루션 시나리오를 익스로 깬 수.</summary>
        public int Wave7RewardsEarned() => Math.Min(4, ExpertClearRewards(Wave7ScenarioKeys));

        /// <summary>넥스트 에볼루션 시나리오를 익스로 깬 만큼 영웅 택1 보상을 지급한다(남은 1명이면 자동 해금).</summary>
        public List<string> GrantWave7Rewards(List<string> unlockedHeroes = null)
        {
            var log = new List<string>();
            int earned = Math.Min(4, ExpertClearRewards(Wave7ScenarioKeys));
            int guard = 0;
            while (Data.Wave7ChoiceGrants < earned && guard++ < 8)
            {
                Data.Wave7ChoiceGrants++;
                List<string> locked = LockedWave7Heroes();
                if (locked.Count == 0) break;
                if (locked.Count == 1)
                {
                    Data.UnlockedHeroes.Add(locked[0]);
                    Data.HeroChoices[Wave7Pack] = 0;
                    if (unlockedHeroes != null) unlockedHeroes.Add(locked[0]);
                    log.Add("새 영웅 해금: " + HeroNameOf(locked[0]));
                }
                else
                {
                    GrantHeroChoice(Wave7Pack, 1);
                    log.Add("영웅 택1 보상 획득");
                }
            }
            return log;
        }

        /// <summary>Wave 7 영웅을 택1 보상으로 고른다(남은 1명이면 자동 해금).</summary>
        public bool ChooseWave7Hero(string heroKey)
        {
            if (!ChooseHero(Wave7Pack, heroKey)) return false;
            List<string> locked = LockedWave7Heroes();
            if (PendingHeroChoices(Wave7Pack) > 0 && locked.Count == 1)
            {
                Data.HeroChoices[Wave7Pack] = 0;
                Data.UnlockedHeroes.Add(locked[0]);
            }
            return true;
        }

        // ────────────────────────────────────────── v3.16.11 Wave 8 (에이지 오브 아포칼립스) 영웅 팩 보상

        /// <summary>Wave 8 영웅 팩 보상 팩 키.</summary>
        public const string Wave8Pack = "wave8";

        /// <summary>
        /// Wave 8 영웅 팩 — 아이스맨 · 주빌리 · 나이트크롤러 · 매그니토.
        /// 전부 에이지 오브 아포칼립스 익스 클리어 택1 보상으로만 해금된다.
        /// </summary>
        public static readonly string[] Wave8ChoicePacks = { "iceman", "jubilee", "ncrawler", "magneto" };

        /// <summary>v3.16.11 — Wave 8: 에이지 오브 아포칼립스 5시나리오.</summary>
        public static readonly string[] Wave8ScenarioKeys = { "unus", "four_horsemen", "apocalypse", "dark_beast", "en_sabah_nur" };

        public static List<string> Wave8HeroKeys()
        {
            var list = new List<string>();
            foreach (string pack in Wave8ChoicePacks) list.AddRange(HeroKeysInPack(pack));
            return list;
        }

        /// <summary>아직 해금되지 않은 Wave 8 영웅 팩.</summary>
        public List<string> LockedWave8Heroes()
        {
            var list = new List<string>();
            foreach (string key in Wave8HeroKeys())
                if (!IsHeroUnlocked(key)) list.Add(key);
            return list;
        }

        public bool HasPendingWave8Choice => PendingHeroChoices(Wave8Pack) > 0 && LockedWave8Heroes().Count > 0;

        /// <summary>Wave 8 영웅 보상 횟수(최대 4) — 에이지 오브 아포칼립스 시나리오를 익스로 깬 수.</summary>
        public int Wave8RewardsEarned() => Math.Min(4, ExpertClearRewards(Wave8ScenarioKeys));

        /// <summary>에이지 오브 아포칼립스 시나리오를 익스로 깬 만큼 영웅 택1 보상을 지급한다(남은 1명이면 자동 해금).</summary>
        public List<string> GrantWave8Rewards(List<string> unlockedHeroes = null)
        {
            var log = new List<string>();
            int earned = Wave8RewardsEarned();
            int guard = 0;
            while (Data.Wave8ChoiceGrants < earned && guard++ < 8)
            {
                Data.Wave8ChoiceGrants++;
                List<string> locked = LockedWave8Heroes();
                if (locked.Count == 0) break;
                if (locked.Count == 1)
                {
                    Data.UnlockedHeroes.Add(locked[0]);
                    Data.HeroChoices[Wave8Pack] = 0;
                    if (unlockedHeroes != null) unlockedHeroes.Add(locked[0]);
                    log.Add("새 영웅 해금: " + HeroNameOf(locked[0]));
                }
                else
                {
                    GrantHeroChoice(Wave8Pack, 1);
                    log.Add("영웅 택1 보상 획득");
                }
            }
            return log;
        }

        /// <summary>Wave 8 영웅을 택1 보상으로 고른다(남은 1명이면 자동 해금).</summary>
        public bool ChooseWave8Hero(string heroKey)
        {
            if (!ChooseHero(Wave8Pack, heroKey)) return false;
            List<string> locked = LockedWave8Heroes();
            if (PendingHeroChoices(Wave8Pack) > 0 && locked.Count == 1)
            {
                Data.HeroChoices[Wave8Pack] = 0;
                Data.UnlockedHeroes.Add(locked[0]);
            }
            return true;
        }


        // ────────────────────────────────────────── Wave 9 (에이전트 오브 S.H.I.E.L.D.) 영웅 팩 보상

        public const string Wave9Pack = "wave9";

        /// <summary>Wave 9 영웅 팩 — 블랙 팬서(슈리) · 실크 · 팔콘 · 윈터 솔저.</summary>
        public static readonly string[] Wave9ChoicePacks = { "bp", "silk", "falcon", "winter" };

        /// <summary>Wave 9: 에이전트 오브 S.H.I.E.L.D. 5시나리오.</summary>
        public static readonly string[] Wave9ScenarioKeys = { "black_widow_villain", "batroc", "modok", "thunderbolts", "baron_zemo" };

        public static List<string> Wave9HeroKeys()
        {
            var list = new List<string>();
            foreach (string pack in Wave9ChoicePacks) list.AddRange(HeroKeysInPack(pack));
            return list;
        }

        public List<string> LockedWave9Heroes()
        {
            var list = new List<string>();
            foreach (string key in Wave9HeroKeys())
                if (!IsHeroUnlocked(key)) list.Add(key);
            return list;
        }

        public bool HasPendingWave9Choice => PendingHeroChoices(Wave9Pack) > 0 && LockedWave9Heroes().Count > 0;

        public int Wave9RewardsEarned() => Math.Min(4, ExpertClearRewards(Wave9ScenarioKeys));

        public List<string> GrantWave9Rewards(List<string> unlockedHeroes = null)
        {
            var log = new List<string>();
            int earned = Wave9RewardsEarned();
            int guard = 0;
            while (Data.Wave9ChoiceGrants < earned && guard++ < 8)
            {
                Data.Wave9ChoiceGrants++;
                List<string> locked = LockedWave9Heroes();
                if (locked.Count == 0) break;
                if (locked.Count == 1)
                {
                    Data.UnlockedHeroes.Add(locked[0]);
                    Data.HeroChoices[Wave9Pack] = 0;
                    if (unlockedHeroes != null) unlockedHeroes.Add(locked[0]);
                    log.Add("새 영웅 해금: " + HeroNameOf(locked[0]));
                }
                else
                {
                    GrantHeroChoice(Wave9Pack, 1);
                    log.Add("영웅 택1 보상 획득");
                }
            }
            return log;
        }

        public bool ChooseWave9Hero(string heroKey)
        {
            if (!ChooseHero(Wave9Pack, heroKey)) return false;
            List<string> locked = LockedWave9Heroes();
            if (PendingHeroChoices(Wave9Pack) > 0 && locked.Count == 1)
            {
                Data.HeroChoices[Wave9Pack] = 0;
                Data.UnlockedHeroes.Add(locked[0]);
            }
            return true;
        }


        // ────────────────────────────────────────── Wave 10 (시빌 워·신서조이드 스맥다운) 영웅 팩 보상

        public const string Wave10Pack = "wave10";

        /// <summary>Wave 10 영웅 팩 — 원더맨 · 헤라클레스(herodecks pack 값).</summary>
        public static readonly string[] Wave10ChoicePacks = { "wonder_man", "hercules" };

        /// <summary>Wave 10: 시빌 워 4시나리오 + 신서조이드 스맥다운 2시나리오.</summary>
        public static readonly string[] Wave10ScenarioKeys = { "iron_man_leader", "captain_marvel_leader", "captain_america_leader", "spider_woman_leader", "she_hulk_leader", "vision_leader" };

        public static List<string> Wave10HeroKeys()
        {
            var list = new List<string>();
            foreach (string pack in Wave10ChoicePacks) list.AddRange(HeroKeysInPack(pack));
            return list;
        }

        public List<string> LockedWave10Heroes()
        {
            var list = new List<string>();
            foreach (string key in Wave10HeroKeys())
                if (!IsHeroUnlocked(key)) list.Add(key);
            return list;
        }

        public bool HasPendingWave10Choice => PendingHeroChoices(Wave10Pack) > 0 && LockedWave10Heroes().Count > 0;

        public int Wave10RewardsEarned() => Math.Min(2, ExpertClearRewards(Wave10ScenarioKeys));

        public List<string> GrantWave10Rewards(List<string> unlockedHeroes = null)
        {
            var log = new List<string>();
            int earned = Wave10RewardsEarned();
            int guard = 0;
            while (Data.Wave10ChoiceGrants < earned && guard++ < 8)
            {
                Data.Wave10ChoiceGrants++;
                List<string> locked = LockedWave10Heroes();
                if (locked.Count == 0) break;
                if (locked.Count == 1)
                {
                    Data.UnlockedHeroes.Add(locked[0]);
                    Data.HeroChoices[Wave10Pack] = 0;
                    if (unlockedHeroes != null) unlockedHeroes.Add(locked[0]);
                    log.Add("새 영웅 해금: " + HeroNameOf(locked[0]));
                }
                else
                {
                    GrantHeroChoice(Wave10Pack, 1);
                    log.Add("영웅 택1 보상 획득");
                }
            }
            return log;
        }

        public bool ChooseWave10Hero(string heroKey)
        {
            if (!ChooseHero(Wave10Pack, heroKey)) return false;
            List<string> locked = LockedWave10Heroes();
            if (PendingHeroChoices(Wave10Pack) > 0 && locked.Count == 1)
            {
                Data.HeroChoices[Wave10Pack] = 0;
                Data.UnlockedHeroes.Add(locked[0]);
            }
            return true;
        }


        // ────────────────────────────────────────── Wave 11 (악을 두려워 말라) 영웅 팩 보상

        public const string Wave11Pack = "wave11";

        /// <summary>Wave 11 영웅 팩 — 제시카 존스 · 루크 케이지 · 엘렉트라 · 아이언 피스트(herodecks pack 값).</summary>
        public static readonly string[] Wave11ChoicePacks = { "jessica_jones", "luke_cage", "elektra", "iron_fist" };

        /// <summary>Wave 11: 악을 두려워 말라 6시나리오.</summary>
        public static readonly string[] Wave11ScenarioKeys = { "protection_racket", "raft_breakout", "art_museum_heist", "the_getaway", "stop_the_presses", "kingpin" };

        public static List<string> Wave11HeroKeys()
        {
            var list = new List<string>();
            foreach (string pack in Wave11ChoicePacks) list.AddRange(HeroKeysInPack(pack));
            return list;
        }

        public List<string> LockedWave11Heroes()
        {
            var list = new List<string>();
            foreach (string key in Wave11HeroKeys())
                if (!IsHeroUnlocked(key)) list.Add(key);
            return list;
        }

        public bool HasPendingWave11Choice => PendingHeroChoices(Wave11Pack) > 0 && LockedWave11Heroes().Count > 0;

        public int Wave11RewardsEarned() => Math.Min(4, ExpertClearRewards(Wave11ScenarioKeys));

        public List<string> GrantWave11Rewards(List<string> unlockedHeroes = null)
        {
            var log = new List<string>();
            int earned = Wave11RewardsEarned();
            int guard = 0;
            while (Data.Wave11ChoiceGrants < earned && guard++ < 8)
            {
                Data.Wave11ChoiceGrants++;
                List<string> locked = LockedWave11Heroes();
                if (locked.Count == 0) break;
                if (locked.Count == 1)
                {
                    Data.UnlockedHeroes.Add(locked[0]);
                    Data.HeroChoices[Wave11Pack] = 0;
                    if (unlockedHeroes != null) unlockedHeroes.Add(locked[0]);
                    log.Add("새 영웅 해금: " + HeroNameOf(locked[0]));
                }
                else
                {
                    GrantHeroChoice(Wave11Pack, 1);
                    log.Add("영웅 택1 보상 획득");
                }
            }
            return log;
        }

        public bool ChooseWave11Hero(string heroKey)
        {
            if (!ChooseHero(Wave11Pack, heroKey)) return false;
            List<string> locked = LockedWave11Heroes();
            if (PendingHeroChoices(Wave11Pack) > 0 && locked.Count == 1)
            {
                Data.HeroChoices[Wave11Pack] = 0;
                Data.UnlockedHeroes.Add(locked[0]);
            }
            return true;
        }

        private static ScenarioInfo FindScenario(string key)
        {
            foreach (ScenarioInfo s in CardDatabase.Scenarios)
                if (s.Key == key) return s;
            return null;
        }    }

    /// <summary>
    /// 세이브(progress.json·decks) 기준 폴더 = 실행 파일이 있는 폴더.
    /// 단일 EXE(IncludeAllContentForSelfExtract)에서는 AppContext.BaseDirectory 가
    /// 임시 추출 폴더를 가리키므로, 그걸 쓰면 EXE를 옮기거나 버전을 바꿀 때
    /// 세이브가 사라진 것처럼 보인다. Environment.ProcessPath(EXE 자체) 기준으로 잡는다.
    /// dotnet 호스트로 직접 실행한 경우(dotnet 앱.dll)에는 호스트 폴더가 아니라
    /// 앱 폴더(BaseDirectory)를 쓴다.
    /// </summary>
    public static class SavePaths
    {
        public static string ExeDirectory
        {
            get
            {
                try
                {
                    string exe = Environment.ProcessPath;
                    if (!string.IsNullOrEmpty(exe))
                    {
                        string name = Path.GetFileNameWithoutExtension(exe);
                        if (!string.Equals(name, "dotnet", StringComparison.OrdinalIgnoreCase))
                        {
                            string dir = Path.GetDirectoryName(exe);
                            if (!string.IsNullOrEmpty(dir)) return dir;
                        }
                    }
                }
                catch { }
                return AppContext.BaseDirectory;
            }
        }
    }

    /// <summary>progress.json 읽기/쓰기.</summary>
    public static class ProgressStore
    {
        public const string FileName = "progress.json";

        /// <summary>실행 파일 옆 progress.json(단일 EXE를 어디에 두든 그 폴더).</summary>
        public static string DefaultPath => Path.Combine(SavePaths.ExeDirectory, FileName);

        /// <summary>파일이 없거나 깨졌으면 최초 상태(라이노만 해금)로 시작한다.</summary>
        public static Progress Load(string path = null)
        {
            string file = string.IsNullOrEmpty(path) ? DefaultPath : path;
            if (string.IsNullOrEmpty(path) && !File.Exists(file))
            {
                // 옛 단일 EXE가 임시 추출 폴더(BaseDirectory)에 남긴 세이브가 있으면
                // 한 번 읽어 온다. 저장은 DefaultPath(EXE 옆)로 가므로 이후엔 그쪽이 기준이다.
                string legacy = Path.Combine(AppContext.BaseDirectory, FileName);
                if (!string.Equals(legacy, file, StringComparison.OrdinalIgnoreCase) && File.Exists(legacy))
                    file = legacy;
            }
            if (!File.Exists(file)) return Progress.CreateNew();
            try
            {
                using (JsonDocument doc = JsonDocument.Parse(File.ReadAllText(file)))
                {
                    ProgressData data = ParseData(doc.RootElement);
                    var p = new Progress(data);
                    // 기본 팩 영웅은 어떤 경우에도 해금 상태를 유지한다.
                    foreach (string hero in Progress.DefaultHeroKeys())
                        if (!data.UnlockedHeroes.Contains(hero)) data.UnlockedHeroes.Add(hero);
                    if (data.UnlockedScenarios.Count == 0)
                    {
                        string first = Progress.FirstScenarioKey();
                        if (!string.IsNullOrEmpty(first)) data.UnlockedScenarios.Add(first);
                    }
                    // 기록은 있는데 해금 목록이 비어 있는(손으로 고친) 파일도 조건에 맞게 맞춰 둔다.
                    // 사용자 규칙 — 캠페인 팩이 열려 있으면 동봉 영웅도 해금된 상태로 맞춘다(UnlockEligibleScenarios 안에서).
                    int heroesBefore = data.UnlockedHeroes.Count;
                    p.RemoveIllegitimateHeroUnlocks();
                    p.UnlockEligibleScenarios();
                    p.UnlockCampaignBundledHeroes();
                    if (data.UnlockedHeroes.Count > heroesBefore) p.ReconciledOnLoad = true;
                    // 이미 코어 빌런을 익스로 깼던 세이브라면 Wave 1 보상을 자연스럽게 따라잡는다.
                    if (p.GrantWave1Rewards().Count > 0) p.ReconciledOnLoad = true;
                    if (p.GrantWave1bRewards().Count > 0) p.ReconciledOnLoad = true;
                    if (p.GrantWave2Rewards().Count > 0) p.ReconciledOnLoad = true;
                    if (p.GrantWave3Rewards().Count > 0) p.ReconciledOnLoad = true;
                    if (p.GrantWave4Rewards().Count > 0) p.ReconciledOnLoad = true;
                    if (p.GrantWave5Rewards().Count > 0) p.ReconciledOnLoad = true;
                    if (p.GrantWave6Rewards().Count > 0) p.ReconciledOnLoad = true;
                    if (p.GrantWave7Rewards().Count > 0) p.ReconciledOnLoad = true;
                    if (p.GrantWave8Rewards().Count > 0) p.ReconciledOnLoad = true;
                    if (p.GrantWave9Rewards().Count > 0) p.ReconciledOnLoad = true;
                    if (p.GrantWave10Rewards().Count > 0) p.ReconciledOnLoad = true;
                    if (p.GrantWave11Rewards().Count > 0) p.ReconciledOnLoad = true;
                    // v1.8.1 — 보상창을 끝까지 확인하지 않고 앱을 껐다면 남은 택1 보상을 첫 번째 후보 영웅으로 자동 해금한다.
                    if (p.AutoPickPendingChoices()) p.ReconciledOnLoad = true;
                    // 2026-12-26 — 이미 완료 상태로 저장된 캠페인(예전 세이브)은 불러올 때
                    //  자동 초기화해 시나리오 선택에서 다시 시작할 수 있게 한다.
                    //  클리어 기록·해금은 남고, 초기화 결과는 ReconciledOnLoad 로 다시 저장된다.
                    if (p.ResetCompletedCampaigns() > 0) p.ReconciledOnLoad = true;
                    return p;
                }
            }
            catch (Exception)
            {
                return Progress.CreateNew();
            }
        }

        public static void Save(Progress progress, string path = null)
        {
            if (progress == null) return;
            string file = string.IsNullOrEmpty(path) ? DefaultPath : path;
            string dir = Path.GetDirectoryName(file);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir)) Directory.CreateDirectory(dir);
            using (var stream = File.Create(file))
            using (var w = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = true }))
            {
                ProgressData d = progress.Data;
                w.WriteStartObject();
                w.WriteNumber("version", d.Version);
                w.WriteString("savedAt", DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));

                w.WriteStartArray("unlockedScenarios");
                foreach (string s in d.UnlockedScenarios) w.WriteStringValue(s);
                w.WriteEndArray();

                w.WriteStartArray("unlockedHeroes");
                foreach (string h in d.UnlockedHeroes) w.WriteStringValue(h);
                w.WriteEndArray();

                w.WriteStartObject("heroChoices");
                foreach (KeyValuePair<string, int> kv in d.HeroChoices) w.WriteNumber(kv.Key, kv.Value);
                w.WriteEndObject();

                w.WriteStartObject("campaigns");
                foreach (KeyValuePair<string, int> kv in d.Campaigns) w.WriteNumber(kv.Key, kv.Value);
                w.WriteEndObject();

                // 멀티 M-5a — 듀오 캠페인 영웅 쌍(호스트 슬롯 기준).
                w.WriteStartObject("campaignDuoHeroes");
                if (d.CampaignDuoHeroes != null)
                    foreach (KeyValuePair<string, List<string>> kv in d.CampaignDuoHeroes)
                    {
                        if (kv.Value == null || kv.Value.Count != 2) continue;
                        w.WriteStartArray(kv.Key);
                        foreach (string hero in kv.Value) w.WriteStringValue(hero ?? "");
                        w.WriteEndArray();
                    }
                w.WriteEndObject();

                // v2.7 — 갤럭시의 수배자들 캠페인(레드 스컬 CampaignSave 와 분리된 슬롯).
                w.WriteStartObject("gmwCampaigns");
                foreach (KeyValuePair<string, GmwCampaign> gkv in d.GmwCampaigns)
                {
                    GmwCampaign gc = gkv.Value;
                    if (gc == null) continue;
                    w.WriteStartObject(gkv.Key);
                    w.WriteNumber("stage", gc.Stage);
                    w.WriteNumber("units", gc.Units);
                    w.WriteBoolean("completed", gc.Completed);
                    w.WriteBoolean("duo", gc.Duo);
                    w.WriteBoolean("failed", gc.Failed);
                    if (gc.ExpertCampaign.HasValue) w.WriteBoolean("expertCampaign", gc.ExpertCampaign.Value);
                    if (gc.VillainExpert.HasValue) w.WriteBoolean("villainExpert", gc.VillainExpert.Value);
                    w.WriteNumber("evasion", gc.EvasionCounters);
                    w.WriteString("powerStone", gc.PowerStoneHolder ?? "");
                    w.WriteStartArray("market");
                    foreach (string m in gc.Market) w.WriteStringValue(m);
                    w.WriteEndArray();
                    w.WriteStartArray("partyHp");
                    foreach (int hpv in gc.PartyHp) w.WriteNumberValue(hpv);
                    w.WriteEndArray();
                    w.WriteStartArray("collection");
                    foreach (string m in gc.CollectionCards) w.WriteStringValue(m);
                    w.WriteEndArray();
                    w.WriteStartArray("artifacts");
                    foreach (string m in gc.GalacticArtifacts) w.WriteStringValue(m);
                    w.WriteEndArray();
                    w.WriteStartArray("headhunter");
                    foreach (string m in gc.HeadhunterMarks) w.WriteStringValue(m);
                    w.WriteEndArray();
                    // 플레이어별 유닛·마켓(영웅 키 → 기록). 위 units/market은 1P 사본(구형식 호환).
                    w.WriteStartObject("players");
                    foreach (KeyValuePair<string, GmwPlayerRecord> pkv in gc.Players)
                    {
                        if (pkv.Value == null) continue;
                        w.WriteStartObject(pkv.Key);
                        w.WriteNumber("units", pkv.Value.Units);
                        w.WriteStartArray("market");
                        foreach (string m in pkv.Value.Market) w.WriteStringValue(m);
                        w.WriteEndArray();
                        w.WriteEndObject();
                    }
                    w.WriteEndObject();
                    w.WriteStartObject("snapshots");
                    foreach (KeyValuePair<int, GmwSnapshot> skv in gc.Snapshots)
                    {
                        GmwSnapshot sp = skv.Value;
                        if (sp == null) continue;
                        w.WriteStartObject(skv.Key.ToString());
                        w.WriteNumber("stage", sp.Stage);
                        w.WriteNumber("units", sp.Units);
                        w.WriteNumber("evasion", sp.EvasionCounters);
                        w.WriteString("powerStone", sp.PowerStoneHolder ?? "");
                        w.WriteStartArray("market");
                        foreach (string m in sp.Market) w.WriteStringValue(m);
                        w.WriteEndArray();
                        w.WriteStartArray("partyHp");
                        foreach (int hpv in sp.PartyHp) w.WriteNumberValue(hpv);
                        w.WriteEndArray();
                        w.WriteStartArray("collection");
                        foreach (string m in sp.CollectionCards) w.WriteStringValue(m);
                        w.WriteEndArray();
                        w.WriteStartArray("artifacts");
                        foreach (string m in sp.GalacticArtifacts) w.WriteStringValue(m);
                        w.WriteEndArray();
                        w.WriteStartArray("headhunter");
                        foreach (string m in sp.HeadhunterMarks) w.WriteStringValue(m);
                        w.WriteEndArray();
                        w.WriteStartObject("players");
                        foreach (KeyValuePair<string, GmwPlayerRecord> pkv in sp.Players)
                        {
                            if (pkv.Value == null) continue;
                            w.WriteStartObject(pkv.Key);
                            w.WriteNumber("units", pkv.Value.Units);
                            w.WriteStartArray("market");
                            foreach (string m in pkv.Value.Market) w.WriteStringValue(m);
                            w.WriteEndArray();
                            w.WriteEndObject();
                        }
                        w.WriteEndObject();
                        w.WriteEndObject();
                    }
                    w.WriteEndObject();
                    w.WriteEndObject();
                }
                w.WriteEndObject();

                // v3.0 — 매드 타이탄의 그림자 캠페인.
                w.WriteStartObject("mtsCampaigns");
                foreach (KeyValuePair<string, MtsCampaign> mkv in d.MtsCampaigns)
                {
                    MtsCampaign mc = mkv.Value;
                    if (mc == null) continue;
                    w.WriteStartObject(mkv.Key);
                    w.WriteNumber("stage", mc.Stage);
                    w.WriteBoolean("completed", mc.Completed);
                    w.WriteBoolean("duo", mc.Duo);
                    w.WriteBoolean("failed", mc.Failed);
                    if (mc.ExpertCampaign.HasValue) w.WriteBoolean("expertCampaign", mc.ExpertCampaign.Value);
                    if (mc.VillainExpert.HasValue) w.WriteBoolean("villainExpert", mc.VillainExpert.Value);
                    w.WriteBoolean("towerDamaged", mc.TowerDamaged);
                    w.WriteBoolean("stones1b", mc.InfinityStones1B);
                    w.WriteStartArray("pool");
                    foreach (string m in mc.Pool) w.WriteStringValue(m);
                    w.WriteEndArray();
                    w.WriteStartArray("partyHp");
                    foreach (int hpv in mc.PartyHp) w.WriteNumberValue(hpv);
                    w.WriteEndArray();
                    w.WriteStartObject("snapshots");
                    foreach (KeyValuePair<int, MtsSnapshot> skv in mc.Snapshots)
                    {
                        MtsSnapshot sp = skv.Value;
                        if (sp == null) continue;
                        w.WriteStartObject(skv.Key.ToString());
                        w.WriteNumber("stage", sp.Stage);
                        w.WriteBoolean("towerDamaged", sp.TowerDamaged);
                        w.WriteBoolean("stones1b", sp.InfinityStones1B);
                        w.WriteStartArray("pool");
                        foreach (string m in sp.Pool) w.WriteStringValue(m);
                        w.WriteEndArray();
                        w.WriteStartArray("partyHp");
                        foreach (int hpv in sp.PartyHp) w.WriteNumberValue(hpv);
                        w.WriteEndArray();
                        w.WriteEndObject();
                    }
                    w.WriteEndObject();
                    w.WriteEndObject();
                }
                w.WriteEndObject();

                // v3.3 — 사악한 동기 캠페인.
                w.WriteStartObject("smCampaigns");
                foreach (KeyValuePair<string, SmCampaign> skv in d.SmCampaigns)
                {
                    SmCampaign sc = skv.Value;
                    if (sc == null) continue;
                    w.WriteStartObject(skv.Key);
                    w.WriteNumber("stage", sc.Stage);
                    w.WriteBoolean("completed", sc.Completed);
                    w.WriteBoolean("duo", sc.Duo);
                    w.WriteBoolean("failed", sc.Failed);
                    if (sc.ExpertCampaign.HasValue) w.WriteBoolean("expertCampaign", sc.ExpertCampaign.Value);
                    if (sc.VillainExpert.HasValue) w.WriteBoolean("villainExpert", sc.VillainExpert.Value);
                    w.WriteNumber("reputation", sc.Reputation);
                    w.WriteNumber("wakingNightmare", sc.WakingNightmare);
                    w.WriteStartArray("communityService");
                    foreach (string m in sc.CommunityService) w.WriteStringValue(m);
                    w.WriteEndArray();
                    w.WriteStartArray("lastOnesStanding");
                    foreach (string m in sc.LastOnesStanding) w.WriteStringValue(m);
                    w.WriteEndArray();
                    w.WriteStartArray("osbornTech");
                    foreach (string m in sc.OsbornTech) w.WriteStringValue(m);
                    w.WriteEndArray();
                    w.WriteStartObject("shieldTech");
                    foreach (KeyValuePair<int, string> tk in sc.ShieldTech)
                    {
                        w.WriteStartObject(tk.Key.ToString());
                        w.WriteString("code", tk.Value ?? "");
                        w.WriteEndObject();
                    }
                    w.WriteEndObject();
                    w.WriteStartArray("partyHp");
                    foreach (int hpv in sc.PartyHp) w.WriteNumberValue(hpv);
                    w.WriteEndArray();
                    w.WriteStartObject("snapshots");
                    foreach (KeyValuePair<int, SmSnapshot> ssn in sc.Snapshots)
                    {
                        SmSnapshot sp = ssn.Value;
                        if (sp == null) continue;
                        w.WriteStartObject(ssn.Key.ToString());
                        w.WriteNumber("stage", sp.Stage);
                        w.WriteNumber("reputation", sp.Reputation);
                        w.WriteNumber("wakingNightmare", sp.WakingNightmare);
                        w.WriteStartArray("communityService");
                        foreach (string m in sp.CommunityService) w.WriteStringValue(m);
                        w.WriteEndArray();
                        w.WriteStartArray("lastOnesStanding");
                        foreach (string m in sp.LastOnesStanding) w.WriteStringValue(m);
                        w.WriteEndArray();
                        w.WriteStartArray("osbornTech");
                        foreach (string m in sp.OsbornTech) w.WriteStringValue(m);
                        w.WriteEndArray();
                        w.WriteStartArray("partyHp");
                        foreach (int hpv in sp.PartyHp) w.WriteNumberValue(hpv);
                        w.WriteEndArray();
                        w.WriteEndObject();
                    }
                    w.WriteEndObject();
                    w.WriteEndObject();
                }
                w.WriteEndObject();

                // v3.10 — 뮤턴트 제네시스 캠페인(역할·미래의 과거·포로).
                w.WriteStartObject("w6Campaigns");
                foreach (KeyValuePair<string, W6Campaign> w6v in d.W6Campaigns)
                {
                    W6Campaign wc = w6v.Value;
                    if (wc == null) continue;
                    w.WriteStartObject(w6v.Key);
                    w.WriteNumber("stage", wc.Stage);
                    w.WriteBoolean("completed", wc.Completed);
                    w.WriteBoolean("duo", wc.Duo);
                    w.WriteBoolean("jubilee", wc.Jubilee);
                    w.WriteBoolean("failed", wc.Failed);
                    if (wc.ExpertCampaign.HasValue) w.WriteBoolean("expertCampaign", wc.ExpertCampaign.Value);
                    if (wc.VillainExpert.HasValue) w.WriteBoolean("villainExpert", wc.VillainExpert.Value);
                    w.WriteStartObject("roles");
                    foreach (KeyValuePair<int, string> rk in wc.Roles)
                        w.WriteString(rk.Key.ToString(), rk.Value ?? "");
                    w.WriteEndObject();
                    w.WriteStartArray("sideSchemes");
                    foreach (string m in wc.SideSchemesDefeated) w.WriteStringValue(m);
                    w.WriteEndArray();
                    w.WriteStartArray("futurePast");
                    foreach (string m in wc.FuturePast) w.WriteStringValue(m);
                    w.WriteEndArray();
                    w.WriteStartArray("futurePastRemoved");
                    foreach (string m in wc.FuturePastRemoved) w.WriteStringValue(m);
                    w.WriteEndArray();
                    w.WriteStartArray("captives");
                    foreach (string m in wc.Captives) w.WriteStringValue(m);
                    w.WriteEndArray();
                    w.WriteStartArray("partyHp");
                    foreach (int hpv in wc.PartyHp) w.WriteNumberValue(hpv);
                    w.WriteEndArray();
                    w.WriteStartObject("snapshots");
                    foreach (KeyValuePair<int, W6Snapshot> skv in wc.Snapshots)
                    {
                        W6Snapshot sn = skv.Value;
                        if (sn == null) continue;
                        w.WriteStartObject(skv.Key.ToString());
                        w.WriteNumber("stage", sn.Stage);
                        w.WriteBoolean("jubilee", sn.Jubilee);
                        w.WriteStartArray("sideSchemes");
                        foreach (string m in sn.SideSchemesDefeated) w.WriteStringValue(m);
                        w.WriteEndArray();
                        w.WriteStartArray("futurePast");
                        foreach (string m in sn.FuturePast) w.WriteStringValue(m);
                        w.WriteEndArray();
                        w.WriteStartArray("futurePastRemoved");
                        foreach (string m in sn.FuturePastRemoved) w.WriteStringValue(m);
                        w.WriteEndArray();
                        w.WriteStartArray("captives");
                        foreach (string m in sn.Captives) w.WriteStringValue(m);
                        w.WriteEndArray();
                        w.WriteStartArray("partyHp");
                        foreach (int hpv in sn.PartyHp) w.WriteNumberValue(hpv);
                        w.WriteEndArray();
                        w.WriteEndObject();
                    }
                    w.WriteEndObject();
                    w.WriteEndObject();
                }
                w.WriteEndObject();

                // 모조매니아 미니 캠페인(롱샷·장르 체크·기록 카드).
                w.WriteStartObject("mojoCampaigns");
                foreach (KeyValuePair<string, MojoCampaign> mv in d.MojoCampaigns)
                {
                    MojoCampaign mc = mv.Value;
                    if (mc == null) continue;
                    w.WriteStartObject(mv.Key);
                    w.WriteNumber("stage", mc.Stage);
                    w.WriteBoolean("completed", mc.Completed);
                    w.WriteBoolean("duo", mc.Duo);
                    w.WriteBoolean("failed", mc.Failed);
                    w.WriteBoolean("longshotInPlay", mc.LongshotInPlay);
                    if (mc.ExpertCampaign.HasValue) w.WriteBoolean("expertCampaign", mc.ExpertCampaign.Value);
                    if (mc.VillainExpert.HasValue) w.WriteBoolean("villainExpert", mc.VillainExpert.Value);
                    w.WriteStartArray("checkedModules");
                    foreach (string m in mc.CheckedModules) w.WriteStringValue(m);
                    w.WriteEndArray();
                    w.WriteStartObject("recordedCards");
                    foreach (KeyValuePair<int, List<string>> rk in mc.RecordedCards)
                    {
                        w.WriteStartArray(rk.Key.ToString());
                        foreach (string code in rk.Value) w.WriteStringValue(code);
                        w.WriteEndArray();
                    }
                    w.WriteEndObject();
                    w.WriteStartArray("partyHp");
                    foreach (int hpv in mc.PartyHp) w.WriteNumberValue(hpv);
                    w.WriteEndArray();
                    w.WriteStartObject("snapshots");
                    foreach (KeyValuePair<int, MojoSnapshot> skv in mc.Snapshots)
                    {
                        MojoSnapshot sn = skv.Value;
                        if (sn == null) continue;
                        w.WriteStartObject(skv.Key.ToString());
                        w.WriteNumber("stage", sn.Stage);
                        w.WriteBoolean("longshotInPlay", sn.LongshotInPlay);
                        w.WriteStartArray("checkedModules");
                        foreach (string m in sn.CheckedModules) w.WriteStringValue(m);
                        w.WriteEndArray();
                        w.WriteStartObject("recordedCards");
                        foreach (KeyValuePair<int, List<string>> rk in sn.RecordedCards)
                        {
                            w.WriteStartArray(rk.Key.ToString());
                            foreach (string code in rk.Value) w.WriteStringValue(code);
                            w.WriteEndArray();
                        }
                        w.WriteEndObject();
                        w.WriteStartArray("partyHp");
                        foreach (int hpv in sn.PartyHp) w.WriteNumberValue(hpv);
                        w.WriteEndArray();
                        w.WriteEndObject();
                    }
                    w.WriteEndObject();
                    w.WriteEndObject();
                }
                w.WriteEndObject();
                w.WriteNumber("wave1Choices", d.Wave1ChoiceGrants);
                w.WriteNumber("wave1bChoices", d.Wave1bChoiceGrants);
                w.WriteNumber("wave2Choices", d.Wave2ChoiceGrants);
                w.WriteNumber("wave3Choices", d.Wave3ChoiceGrants);
                w.WriteNumber("wave4Choices", d.Wave4ChoiceGrants);
                w.WriteNumber("wave5Choices", d.Wave5ChoiceGrants);
                w.WriteNumber("wave6Choices", d.Wave6ChoiceGrants);
                w.WriteNumber("wave7Choices", d.Wave7ChoiceGrants);
                w.WriteNumber("wave8Choices", d.Wave8ChoiceGrants);   // v3.16.11
                w.WriteNumber("wave9Choices", d.Wave9ChoiceGrants);   // Wave 9
                w.WriteNumber("wave10Choices", d.Wave10ChoiceGrants);   // Wave 10
                w.WriteNumber("wave11Choices", d.Wave11ChoiceGrants);   // Wave 11
                w.WriteBoolean("pendingAutoPick", d.PendingAutoPick);
                if (d.LastGameWon.HasValue) w.WriteBoolean("lastGameWon", d.LastGameWon.Value); // 잔존 근사 14 — Git Gud

                w.WriteStartObject("heroes");
                foreach (KeyValuePair<string, HeroProgress> hero in d.Heroes)
                {
                    w.WriteStartObject(hero.Key);

                    w.WriteStartObject("campaigns");
                    foreach (KeyValuePair<string, int> kv in hero.Value.Campaigns) w.WriteNumber(kv.Key, kv.Value);
                    w.WriteEndObject();

                    if (hero.Value.Campaign != null)
                    {
                        CampaignSave cs = hero.Value.Campaign;
                        w.WriteStartObject("campaign");
                        w.WriteString("key", cs.Key);
                        w.WriteNumber("stage", cs.Stage);
                        w.WriteNumber("hp", cs.Hp);
                        w.WriteNumber("delay", cs.DelayCounters);
                        w.WriteBoolean("completed", cs.Completed);
                        w.WriteBoolean("failed", cs.Failed);
                        if (cs.ExpertCampaign.HasValue) w.WriteBoolean("expertCampaign", cs.ExpertCampaign.Value);
                        if (cs.VillainExpert.HasValue) w.WriteBoolean("villainExpert", cs.VillainExpert.Value);
                        w.WriteStartArray("upgrades");
                        foreach (string u in cs.Upgrades) w.WriteStringValue(u);
                        w.WriteEndArray();
                        w.WriteStartArray("obligations");
                        foreach (string o in cs.Obligations) w.WriteStringValue(o);
                        w.WriteEndArray();
                        w.WriteStartArray("allies");
                        foreach (string a in cs.Allies) w.WriteStringValue(a);
                        w.WriteEndArray();
                        w.WriteBoolean("duo", cs.Duo);
                        w.WriteStartArray("partyHp");
                        foreach (int hpv in cs.PartyHp) w.WriteNumberValue(hpv);
                        w.WriteEndArray();
                        w.WriteStartArray("experiments");
                        foreach (string x in cs.Experiments) w.WriteStringValue(x);
                        w.WriteEndArray();
                        w.WriteStartArray("removedAllies");
                        foreach (string x in cs.RemovedAllies) w.WriteStringValue(x);
                        w.WriteEndArray();
                        w.WriteStartArray("engaged");
                        foreach (int x in cs.Engaged) w.WriteNumberValue(x);
                        w.WriteEndArray();
                        // 플레이어별 업그레이드·구출 동료·의무(영웅 키 → 기록). 위 목록은 1P 사본(구형식 호환).
                        w.WriteStartObject("players");
                        foreach (KeyValuePair<string, CampaignPlayerRecord> pkv in cs.Players)
                        {
                            if (pkv.Value == null) continue;
                            w.WriteStartObject(pkv.Key);
                            w.WriteStartArray("upgrades");
                            foreach (string u in pkv.Value.Upgrades) w.WriteStringValue(u);
                            w.WriteEndArray();
                            w.WriteStartArray("allies");
                            foreach (string a in pkv.Value.Allies) w.WriteStringValue(a);
                            w.WriteEndArray();
                            w.WriteStartArray("obligations");
                            foreach (string o in pkv.Value.Obligations) w.WriteStringValue(o);
                            w.WriteEndArray();
                            w.WriteEndObject();
                        }
                        w.WriteEndObject();
                        // v1.9.13 — 단계별 클리어 스냅샷(되돌리기용).
                        w.WriteStartObject("snapshots");
                        foreach (KeyValuePair<int, CampaignSnapshot> skv in cs.Snapshots)
                        {
                            CampaignSnapshot sp = skv.Value;
                            if (sp == null) continue;
                            w.WriteStartObject(skv.Key.ToString());
                            w.WriteNumber("stage", sp.Stage > 0 ? sp.Stage : skv.Key);
                            w.WriteNumber("hp", sp.Hp);
                            w.WriteNumber("delay", sp.DelayCounters);
                            w.WriteStartArray("upgrades");
                            foreach (string u in sp.Upgrades) w.WriteStringValue(u);
                            w.WriteEndArray();
                            w.WriteStartArray("obligations");
                            foreach (string o in sp.Obligations) w.WriteStringValue(o);
                            w.WriteEndArray();
                            w.WriteStartArray("allies");
                            foreach (string a in sp.Allies) w.WriteStringValue(a);
                            w.WriteEndArray();
                            w.WriteStartArray("partyHp");
                            foreach (int hpv in sp.PartyHp) w.WriteNumberValue(hpv);
                            w.WriteEndArray();
                            w.WriteStartObject("players");
                            foreach (KeyValuePair<string, CampaignPlayerRecord> pkv in sp.Players)
                            {
                                if (pkv.Value == null) continue;
                                w.WriteStartObject(pkv.Key);
                                w.WriteStartArray("upgrades");
                                foreach (string u in pkv.Value.Upgrades) w.WriteStringValue(u);
                                w.WriteEndArray();
                                w.WriteStartArray("allies");
                                foreach (string a in pkv.Value.Allies) w.WriteStringValue(a);
                                w.WriteEndArray();
                                w.WriteStartArray("obligations");
                                foreach (string o in pkv.Value.Obligations) w.WriteStringValue(o);
                                w.WriteEndArray();
                                w.WriteEndObject();
                            }
                            w.WriteEndObject();
                            w.WriteEndObject();
                        }
                        w.WriteEndObject();
                        w.WriteEndObject();
                    }

                    w.WriteStartObject("scenarios");
                    foreach (KeyValuePair<string, ScenarioClearRecord> sc in hero.Value.Scenarios)
                    {
                        ScenarioClearRecord r = sc.Value;
                        w.WriteStartObject(sc.Key);
                        w.WriteBoolean("low", r.Low);
                        w.WriteBoolean("normal", r.Normal);
                        w.WriteBoolean("expert", r.Expert);
                        w.WriteBoolean("heroic", r.Heroic);
                        w.WriteNumber("lowBestTurns", r.LowBestTurns);
                        w.WriteNumber("normalBestTurns", r.NormalBestTurns);
                        w.WriteNumber("expertBestTurns", r.ExpertBestTurns);
                        w.WriteNumber("heroicBestTurns", r.HeroicBestTurns);
                        if (!string.IsNullOrEmpty(r.LowBestDeck)) w.WriteString("lowBestDeck", r.LowBestDeck);
                        if (!string.IsNullOrEmpty(r.NormalBestDeck)) w.WriteString("normalBestDeck", r.NormalBestDeck);
                        if (!string.IsNullOrEmpty(r.ExpertBestDeck)) w.WriteString("expertBestDeck", r.ExpertBestDeck);
                        if (!string.IsNullOrEmpty(r.HeroicBestDeck)) w.WriteString("heroicBestDeck", r.HeroicBestDeck);
                        w.WriteNumber("campaignStage", r.CampaignStage);
                        w.WriteNumber("campaignWins", r.CampaignWins);
                        w.WriteEndObject();
                    }
                    w.WriteEndObject();

                    w.WriteEndObject();
                }
                w.WriteEndObject();

                // v3.16.10 — 에이지 오브 아포칼립스 캠페인(영웅 키 → 슬롯).
                w.WriteStartObject("aoaCampaigns");
                foreach (KeyValuePair<string, AoACampaign> akv in d.AoACampaigns)
                {
                    if (akv.Value == null) continue;
                    w.WriteStartObject(akv.Key);
                    WriteAoACampaign(w, akv.Value, true);
                    w.WriteEndObject();
                }
                w.WriteEndObject();

                // v3.16.14 — 에이전트 오브 S.H.I.E.L.D. 캠페인(영웅 키 → 슬롯).
                w.WriteStartObject("aosCampaigns");
                foreach (KeyValuePair<string, AoSCampaign> akv in d.AoSCampaigns)
                {
                    if (akv.Value == null) continue;
                    w.WriteStartObject(akv.Key);
                    WriteAoSCampaign(w, akv.Value, true);
                    w.WriteEndObject();
                }
                w.WriteEndObject();

                // Wave 11 — 악을 두려워 말라 캠페인(영웅 키 → 슬롯).
                w.WriteStartObject("fneCampaigns");
                foreach (KeyValuePair<string, FneCampaign> fkv in d.FneCampaigns)
                {
                    if (fkv.Value == null) continue;
                    w.WriteStartObject(fkv.Key);
                    WriteFneCampaign(w, fkv.Value, true);
                    w.WriteEndObject();
                }
                w.WriteEndObject();

                // v3.16.1 — 넥스트 에볼루션 캠페인(영웅 키 → 슬롯).
                w.WriteStartObject("neCampaigns");
                foreach (KeyValuePair<string, W72Campaign> nkv in d.W72Campaigns)
                {
                    W72Campaign nc = nkv.Value;
                    if (nc == null) continue;
                    w.WriteStartObject(nkv.Key);
                    w.WriteNumber("stage", nc.Stage);
                    w.WriteBoolean("completed", nc.Completed);
                    w.WriteBoolean("duo", nc.Duo);
                    w.WriteBoolean("failed", nc.Failed);
                    if (nc.ExpertCampaign.HasValue) w.WriteBoolean("expertCampaign", nc.ExpertCampaign.Value);
                    if (nc.VillainExpert.HasValue) w.WriteBoolean("villainExpert", nc.VillainExpert.Value);
                    w.WriteNumber("morlocksSaved", nc.MorlocksSaved);
                    w.WriteStartObject("chosen");
                    foreach (KeyValuePair<int, string> ck in nc.Chosen) w.WriteString(ck.Key.ToString(), ck.Value ?? "");
                    w.WriteEndObject();
                    w.WriteStartObject("hopeDamage");
                    foreach (KeyValuePair<int, int> hk in nc.HopeDamage) w.WriteNumber(hk.Key.ToString(), hk.Value);
                    w.WriteEndObject();
                    w.WriteStartArray("earned");
                    foreach (string e in nc.Earned) w.WriteStringValue(e);
                    w.WriteEndArray();
                    w.WriteStartArray("encounterCards");
                    foreach (string e in nc.EncounterCards) w.WriteStringValue(e);
                    w.WriteEndArray();
                    w.WriteStartArray("marauders");
                    foreach (string e in nc.MaraudersDefeated) w.WriteStringValue(e);
                    w.WriteEndArray();
                    w.WriteStartArray("partyHp");
                    foreach (int hp in nc.PartyHp) w.WriteNumberValue(hp);
                    w.WriteEndArray();
                    w.WriteEndObject();
                }
                w.WriteEndObject();

                w.WriteEndObject();
            }
        }

        /// <summary>progress.json 을 최초 상태로 되돌린다(파일도 다시 쓴다).</summary>
        public static Progress Reset(string path = null)
        {
            Progress p = Progress.CreateNew();
            p.AutoSave = false;
            Save(p, path);
            return p;
        }

        private static ProgressData ParseData(JsonElement root)
        {
            var d = new ProgressData();
            if (root.TryGetProperty("version", out JsonElement v) && v.ValueKind == JsonValueKind.Number)
                d.Version = v.GetInt32();

            if (root.TryGetProperty("unlockedScenarios", out JsonElement us) && us.ValueKind == JsonValueKind.Array)
                foreach (JsonElement e in us.EnumerateArray())
                    if (e.ValueKind == JsonValueKind.String) d.UnlockedScenarios.Add(e.GetString());

            if (root.TryGetProperty("unlockedHeroes", out JsonElement uh) && uh.ValueKind == JsonValueKind.Array)
                foreach (JsonElement e in uh.EnumerateArray())
                    if (e.ValueKind == JsonValueKind.String) d.UnlockedHeroes.Add(e.GetString());

            if (root.TryGetProperty("heroChoices", out JsonElement hc) && hc.ValueKind == JsonValueKind.Object)
                foreach (JsonProperty p in hc.EnumerateObject())
                    if (p.Value.ValueKind == JsonValueKind.Number) d.HeroChoices[p.Name] = p.Value.GetInt32();

            if (root.TryGetProperty("campaigns", out JsonElement cp) && cp.ValueKind == JsonValueKind.Object)
                foreach (JsonProperty p in cp.EnumerateObject())
                    if (p.Value.ValueKind == JsonValueKind.Number) d.Campaigns[p.Name] = p.Value.GetInt32();

            // 멀티 M-5a — 듀오 캠페인 영웅 쌍(구세이브에는 없음).
            if (root.TryGetProperty("campaignDuoHeroes", out JsonElement cdh) && cdh.ValueKind == JsonValueKind.Object)
                foreach (JsonProperty p in cdh.EnumerateObject())
                {
                    if (p.Value.ValueKind != JsonValueKind.Array) continue;
                    var pair = new List<string>();
                    foreach (JsonElement e in p.Value.EnumerateArray())
                        if (e.ValueKind == JsonValueKind.String) pair.Add(e.GetString());
                    if (pair.Count == 2 && !string.IsNullOrEmpty(pair[0]) && !string.IsNullOrEmpty(pair[1]))
                        d.CampaignDuoHeroes[p.Name] = pair;
                }

            // v3.16.10 — 에이지 오브 아포칼립스 캠페인 슬롯.
            if (root.TryGetProperty("aoaCampaigns", out JsonElement acp) && acp.ValueKind == JsonValueKind.Object)
            {
                foreach (JsonProperty a in acp.EnumerateObject())
                {
                    if (a.Value.ValueKind != JsonValueKind.Object) continue;
                    AoACampaign ac = ReadAoACampaign(a.Value, true);
                    ac.MigrateLegacy(a.Name);   // 플레이어 분리 전 세이브는 슬롯 주인 기록으로
                    d.AoACampaigns[a.Name] = ac;
                }
            }

            // v3.16.14 — 에이전트 오브 S.H.I.E.L.D. 캠페인 슬롯.
            if (root.TryGetProperty("aosCampaigns", out JsonElement asp) && asp.ValueKind == JsonValueKind.Object)
            {
                foreach (JsonProperty a in asp.EnumerateObject())
                {
                    if (a.Value.ValueKind != JsonValueKind.Object) continue;
                    AoSCampaign ac = ReadAoSCampaign(a.Value, true);
                    ac.MigrateLegacy(a.Name);   // 플레이어 분리 전 세이브는 슬롯 주인 기록으로
                    d.AoSCampaigns[a.Name] = ac;
                }
            }

            // Wave 11 — 악을 두려워 말라 캠페인 슬롯.
            if (root.TryGetProperty("fneCampaigns", out JsonElement fsp) && fsp.ValueKind == JsonValueKind.Object)
            {
                foreach (JsonProperty a in fsp.EnumerateObject())
                {
                    if (a.Value.ValueKind != JsonValueKind.Object) continue;
                    FneCampaign fc = ReadFneCampaign(a.Value, true);
                    fc.MigrateLegacy(a.Name);   // 플레이어 분리 전 세이브는 슬롯 주인 기록으로
                    d.FneCampaigns[a.Name] = fc;
                }
            }

            // v3.16.1 — 넥스트 에볼루션 캠페인 슬롯.
            if (root.TryGetProperty("neCampaigns", out JsonElement ncp) && ncp.ValueKind == JsonValueKind.Object)
            {
                foreach (JsonProperty n in ncp.EnumerateObject())
                {
                    if (n.Value.ValueKind != JsonValueKind.Object) continue;
                    var nc = new W72Campaign
                    {
                        Stage = Int(n.Value, "stage"),
                        Completed = Bool(n.Value, "completed"),
                        Duo = Bool(n.Value, "duo"),
                        Failed = Bool(n.Value, "failed"),
                        ExpertCampaign = BoolOrNull(n.Value, "expertCampaign"),
                        VillainExpert = BoolOrNull(n.Value, "villainExpert"),
                        MorlocksSaved = Int(n.Value, "morlocksSaved")
                    };
                    if (n.Value.TryGetProperty("chosen", out JsonElement ch) && ch.ValueKind == JsonValueKind.Object)
                        foreach (JsonProperty c in ch.EnumerateObject())
                            if (c.Value.ValueKind == JsonValueKind.String && int.TryParse(c.Name, out int ord))
                                nc.Chosen[ord] = c.Value.GetString();
                    if (n.Value.TryGetProperty("hopeDamage", out JsonElement hd) && hd.ValueKind == JsonValueKind.Object)
                        foreach (JsonProperty h in hd.EnumerateObject())
                            if (h.Value.ValueKind == JsonValueKind.Number && int.TryParse(h.Name, out int ord))
                                nc.HopeDamage[ord] = h.Value.GetInt32();
                    if (n.Value.TryGetProperty("earned", out JsonElement er) && er.ValueKind == JsonValueKind.Array)
                        foreach (JsonElement e in er.EnumerateArray())
                            if (e.ValueKind == JsonValueKind.String) nc.Earned.Add(e.GetString());
                    if (n.Value.TryGetProperty("encounterCards", out JsonElement ec) && ec.ValueKind == JsonValueKind.Array)
                        foreach (JsonElement e in ec.EnumerateArray())
                            if (e.ValueKind == JsonValueKind.String) nc.EncounterCards.Add(e.GetString());
                    if (n.Value.TryGetProperty("marauders", out JsonElement md) && md.ValueKind == JsonValueKind.Array)
                        foreach (JsonElement e in md.EnumerateArray())
                            if (e.ValueKind == JsonValueKind.String) nc.MaraudersDefeated.Add(e.GetString());
                    if (n.Value.TryGetProperty("partyHp", out JsonElement php) && php.ValueKind == JsonValueKind.Array)
                        foreach (JsonElement e in php.EnumerateArray())
                            if (e.ValueKind == JsonValueKind.Number) nc.PartyHp.Add(e.GetInt32());
                    d.W72Campaigns[n.Name] = nc;
                }
            }

            // v2.7 — 갤럭시 캠페인 저장(없는 예전 파일도 그대로 열린다).
            if (root.TryGetProperty("gmwCampaigns", out JsonElement gcp) && gcp.ValueKind == JsonValueKind.Object)
            {
                foreach (JsonProperty g in gcp.EnumerateObject())
                {
                    if (g.Value.ValueKind != JsonValueKind.Object) continue;
                    var gc = new GmwCampaign
                    {
                        Stage = Int(g.Value, "stage"),
                        Units = Int(g.Value, "units"),
                        Completed = Bool(g.Value, "completed"),
                        Duo = Bool(g.Value, "duo"),
                        Failed = Bool(g.Value, "failed"),
                        ExpertCampaign = BoolOrNull(g.Value, "expertCampaign"),
                        VillainExpert = BoolOrNull(g.Value, "villainExpert"),
                        EvasionCounters = Int(g.Value, "evasion"),
                        PowerStoneHolder = Str(g.Value, "powerStone")
                    };
                    if (g.Value.TryGetProperty("market", out JsonElement gm) && gm.ValueKind == JsonValueKind.Array)
                        foreach (JsonElement e in gm.EnumerateArray())
                            if (e.ValueKind == JsonValueKind.String) gc.Market.Add(e.GetString());
                    if (g.Value.TryGetProperty("partyHp", out JsonElement gph) && gph.ValueKind == JsonValueKind.Array)
                        foreach (JsonElement e in gph.EnumerateArray())
                            if (e.ValueKind == JsonValueKind.Number) gc.PartyHp.Add(e.GetInt32());
                    if (g.Value.TryGetProperty("collection", out JsonElement gco) && gco.ValueKind == JsonValueKind.Array)
                        foreach (JsonElement e in gco.EnumerateArray())
                            if (e.ValueKind == JsonValueKind.String) gc.CollectionCards.Add(e.GetString());
                    if (g.Value.TryGetProperty("artifacts", out JsonElement gar) && gar.ValueKind == JsonValueKind.Array)
                        foreach (JsonElement e in gar.EnumerateArray())
                            if (e.ValueKind == JsonValueKind.String) gc.GalacticArtifacts.Add(e.GetString());
                    if (g.Value.TryGetProperty("headhunter", out JsonElement ghh) && ghh.ValueKind == JsonValueKind.Array)
                        foreach (JsonElement e in ghh.EnumerateArray())
                            if (e.ValueKind == JsonValueKind.String) gc.HeadhunterMarks.Add(e.GetString());
                    if (g.Value.TryGetProperty("players", out JsonElement gpl) && gpl.ValueKind == JsonValueKind.Object)
                        foreach (JsonProperty pp in gpl.EnumerateObject())
                        {
                            if (pp.Value.ValueKind != JsonValueKind.Object) continue;
                            var rec = new GmwPlayerRecord { Units = Int(pp.Value, "units") };
                            if (pp.Value.TryGetProperty("market", out JsonElement pm) && pm.ValueKind == JsonValueKind.Array)
                                foreach (JsonElement e in pm.EnumerateArray())
                                    if (e.ValueKind == JsonValueKind.String) rec.Market.Add(e.GetString());
                            gc.Players[pp.Name] = rec;
                        }
                    if (g.Value.TryGetProperty("snapshots", out JsonElement gsn) && gsn.ValueKind == JsonValueKind.Object)
                    {
                        foreach (JsonProperty sp in gsn.EnumerateObject())
                        {
                            if (sp.Value.ValueKind != JsonValueKind.Object) continue;
                            if (!int.TryParse(sp.Name, out int sk)) continue;
                            var snap = new GmwSnapshot
                            {
                                Stage = Int(sp.Value, "stage"),
                                Units = Int(sp.Value, "units"),
                                EvasionCounters = Int(sp.Value, "evasion"),
                                PowerStoneHolder = Str(sp.Value, "powerStone")
                            };
                            if (sp.Value.TryGetProperty("market", out JsonElement sm) && sm.ValueKind == JsonValueKind.Array)
                                foreach (JsonElement e in sm.EnumerateArray())
                                    if (e.ValueKind == JsonValueKind.String) snap.Market.Add(e.GetString());
                            if (sp.Value.TryGetProperty("partyHp", out JsonElement sph) && sph.ValueKind == JsonValueKind.Array)
                                foreach (JsonElement e in sph.EnumerateArray())
                                    if (e.ValueKind == JsonValueKind.Number) snap.PartyHp.Add(e.GetInt32());
                            if (sp.Value.TryGetProperty("collection", out JsonElement sco) && sco.ValueKind == JsonValueKind.Array)
                                foreach (JsonElement e in sco.EnumerateArray())
                                    if (e.ValueKind == JsonValueKind.String) snap.CollectionCards.Add(e.GetString());
                            if (sp.Value.TryGetProperty("artifacts", out JsonElement sar) && sar.ValueKind == JsonValueKind.Array)
                                foreach (JsonElement e in sar.EnumerateArray())
                                    if (e.ValueKind == JsonValueKind.String) snap.GalacticArtifacts.Add(e.GetString());
                            if (sp.Value.TryGetProperty("headhunter", out JsonElement shh) && shh.ValueKind == JsonValueKind.Array)
                                foreach (JsonElement e in shh.EnumerateArray())
                                    if (e.ValueKind == JsonValueKind.String) snap.HeadhunterMarks.Add(e.GetString());
                            if (sp.Value.TryGetProperty("players", out JsonElement spl) && spl.ValueKind == JsonValueKind.Object)
                                foreach (JsonProperty pp in spl.EnumerateObject())
                                {
                                    if (pp.Value.ValueKind != JsonValueKind.Object) continue;
                                    var rec = new GmwPlayerRecord { Units = Int(pp.Value, "units") };
                                    if (pp.Value.TryGetProperty("market", out JsonElement pm) && pm.ValueKind == JsonValueKind.Array)
                                        foreach (JsonElement e in pm.EnumerateArray())
                                            if (e.ValueKind == JsonValueKind.String) rec.Market.Add(e.GetString());
                                    snap.Players[pp.Name] = rec;
                                }
                            gc.Snapshots[sk] = snap;
                        }
                    }
                    Progress.MigrateGmwPlayers(g.Name, gc);   // 구형식이면 1P 기록으로
                    d.GmwCampaigns[g.Name] = gc;
                }
            }

            // v3.0 — 매드 타이탄의 그림자 캠페인 저장.
            if (root.TryGetProperty("mtsCampaigns", out JsonElement mcp) && mcp.ValueKind == JsonValueKind.Object)
            {
                foreach (JsonProperty g in mcp.EnumerateObject())
                {
                    if (g.Value.ValueKind != JsonValueKind.Object) continue;
                    var mc = new MtsCampaign
                    {
                        Stage = Int(g.Value, "stage"),
                        Completed = Bool(g.Value, "completed"),
                        Duo = Bool(g.Value, "duo"),
                        Failed = Bool(g.Value, "failed"),
                        ExpertCampaign = BoolOrNull(g.Value, "expertCampaign"),
                        VillainExpert = BoolOrNull(g.Value, "villainExpert"),
                        TowerDamaged = Bool(g.Value, "towerDamaged"),
                        InfinityStones1B = Bool(g.Value, "stones1b")
                    };
                    if (g.Value.TryGetProperty("pool", out JsonElement mp) && mp.ValueKind == JsonValueKind.Array)
                        foreach (JsonElement e in mp.EnumerateArray())
                            if (e.ValueKind == JsonValueKind.String) mc.Pool.Add(e.GetString());
                    if (g.Value.TryGetProperty("partyHp", out JsonElement mph) && mph.ValueKind == JsonValueKind.Array)
                        foreach (JsonElement e in mph.EnumerateArray())
                            if (e.ValueKind == JsonValueKind.Number) mc.PartyHp.Add(e.GetInt32());
                    if (g.Value.TryGetProperty("snapshots", out JsonElement msn) && msn.ValueKind == JsonValueKind.Object)
                    {
                        foreach (JsonProperty sp in msn.EnumerateObject())
                        {
                            if (sp.Value.ValueKind != JsonValueKind.Object) continue;
                            if (!int.TryParse(sp.Name, out int sk)) continue;
                            var snap = new MtsSnapshot
                            {
                                Stage = Int(sp.Value, "stage"),
                                TowerDamaged = Bool(sp.Value, "towerDamaged"),
                                InfinityStones1B = Bool(sp.Value, "stones1b")
                            };
                            if (sp.Value.TryGetProperty("pool", out JsonElement spool) && spool.ValueKind == JsonValueKind.Array)
                                foreach (JsonElement e in spool.EnumerateArray())
                                    if (e.ValueKind == JsonValueKind.String) snap.Pool.Add(e.GetString());
                            if (sp.Value.TryGetProperty("partyHp", out JsonElement sph) && sph.ValueKind == JsonValueKind.Array)
                                foreach (JsonElement e in sph.EnumerateArray())
                                    if (e.ValueKind == JsonValueKind.Number) snap.PartyHp.Add(e.GetInt32());
                            mc.Snapshots[sk] = snap;
                        }
                    }
                    d.MtsCampaigns[g.Name] = mc;
                }
            }

            // v3.3 — 사악한 동기 캠페인 저장.
            if (root.TryGetProperty("smCampaigns", out JsonElement smp) && smp.ValueKind == JsonValueKind.Object)
            {
                foreach (JsonProperty g in smp.EnumerateObject())
                {
                    if (g.Value.ValueKind != JsonValueKind.Object) continue;
                    var sc = new SmCampaign
                    {
                        Stage = Int(g.Value, "stage"),
                        Completed = Bool(g.Value, "completed"),
                        Duo = Bool(g.Value, "duo"),
                        Failed = Bool(g.Value, "failed"),
                        ExpertCampaign = BoolOrNull(g.Value, "expertCampaign"),
                        VillainExpert = BoolOrNull(g.Value, "villainExpert"),
                        Reputation = Int(g.Value, "reputation"),
                        WakingNightmare = Int(g.Value, "wakingNightmare")
                    };
                    if (g.Value.TryGetProperty("communityService", out JsonElement scs) && scs.ValueKind == JsonValueKind.Array)
                        foreach (JsonElement e in scs.EnumerateArray())
                            if (e.ValueKind == JsonValueKind.String) sc.CommunityService.Add(e.GetString());
                    if (g.Value.TryGetProperty("lastOnesStanding", out JsonElement slo) && slo.ValueKind == JsonValueKind.Array)
                        foreach (JsonElement e in slo.EnumerateArray())
                            if (e.ValueKind == JsonValueKind.String) sc.LastOnesStanding.Add(e.GetString());
                    if (g.Value.TryGetProperty("osbornTech", out JsonElement sot) && sot.ValueKind == JsonValueKind.Array)
                        foreach (JsonElement e in sot.EnumerateArray())
                            if (e.ValueKind == JsonValueKind.String) sc.OsbornTech.Add(e.GetString());
                    if (g.Value.TryGetProperty("shieldTech", out JsonElement sst) && sst.ValueKind == JsonValueKind.Object)
                        foreach (JsonProperty tp in sst.EnumerateObject())
                            if (int.TryParse(tp.Name, out int ti) && tp.Value.ValueKind == JsonValueKind.Object)
                                sc.ShieldTech[ti] = Str(tp.Value, "code");
                    if (g.Value.TryGetProperty("partyHp", out JsonElement sph) && sph.ValueKind == JsonValueKind.Array)
                        foreach (JsonElement e in sph.EnumerateArray())
                            if (e.ValueKind == JsonValueKind.Number) sc.PartyHp.Add(e.GetInt32());
                    if (g.Value.TryGetProperty("snapshots", out JsonElement ssn) && ssn.ValueKind == JsonValueKind.Object)
                    {
                        foreach (JsonProperty sp in ssn.EnumerateObject())
                        {
                            if (sp.Value.ValueKind != JsonValueKind.Object) continue;
                            if (!int.TryParse(sp.Name, out int sk)) continue;
                            var snap = new SmSnapshot
                            {
                                Stage = Int(sp.Value, "stage"),
                                Reputation = Int(sp.Value, "reputation"),
                                WakingNightmare = Int(sp.Value, "wakingNightmare")
                            };
                            if (sp.Value.TryGetProperty("communityService", out JsonElement c1) && c1.ValueKind == JsonValueKind.Array)
                                foreach (JsonElement e in c1.EnumerateArray())
                                    if (e.ValueKind == JsonValueKind.String) snap.CommunityService.Add(e.GetString());
                            if (sp.Value.TryGetProperty("lastOnesStanding", out JsonElement c2) && c2.ValueKind == JsonValueKind.Array)
                                foreach (JsonElement e in c2.EnumerateArray())
                                    if (e.ValueKind == JsonValueKind.String) snap.LastOnesStanding.Add(e.GetString());
                            if (sp.Value.TryGetProperty("osbornTech", out JsonElement c3) && c3.ValueKind == JsonValueKind.Array)
                                foreach (JsonElement e in c3.EnumerateArray())
                                    if (e.ValueKind == JsonValueKind.String) snap.OsbornTech.Add(e.GetString());
                            if (sp.Value.TryGetProperty("partyHp", out JsonElement c4) && c4.ValueKind == JsonValueKind.Array)
                                foreach (JsonElement e in c4.EnumerateArray())
                                    if (e.ValueKind == JsonValueKind.Number) snap.PartyHp.Add(e.GetInt32());
                            sc.Snapshots[sk] = snap;
                        }
                    }
                    d.SmCampaigns[g.Name] = sc;
                }
            }

            // v3.10 — 뮤턴트 제네시스 캠페인 저장.
            if (root.TryGetProperty("w6Campaigns", out JsonElement w6p) && w6p.ValueKind == JsonValueKind.Object)
            {
                foreach (JsonProperty g in w6p.EnumerateObject())
                {
                    if (g.Value.ValueKind != JsonValueKind.Object) continue;
                    var wc = new W6Campaign
                    {
                        Stage = Int(g.Value, "stage"),
                        Completed = Bool(g.Value, "completed"),
                        Duo = Bool(g.Value, "duo"),
                        Jubilee = Bool(g.Value, "jubilee"),
                        Failed = Bool(g.Value, "failed"),
                        ExpertCampaign = BoolOrNull(g.Value, "expertCampaign"),
                        VillainExpert = BoolOrNull(g.Value, "villainExpert")
                    };
                    if (g.Value.TryGetProperty("roles", out JsonElement rr) && rr.ValueKind == JsonValueKind.Object)
                        foreach (JsonProperty rp in rr.EnumerateObject())
                            if (int.TryParse(rp.Name, out int ri) && rp.Value.ValueKind == JsonValueKind.String)
                                wc.Roles[ri] = rp.Value.GetString();
                    if (g.Value.TryGetProperty("sideSchemes", out JsonElement ss) && ss.ValueKind == JsonValueKind.Array)
                        foreach (JsonElement e in ss.EnumerateArray())
                            if (e.ValueKind == JsonValueKind.String) wc.SideSchemesDefeated.Add(e.GetString());
                    if (g.Value.TryGetProperty("futurePast", out JsonElement fp1) && fp1.ValueKind == JsonValueKind.Array)
                        foreach (JsonElement e in fp1.EnumerateArray())
                            if (e.ValueKind == JsonValueKind.String) wc.FuturePast.Add(e.GetString());
                    if (g.Value.TryGetProperty("futurePastRemoved", out JsonElement fp2) && fp2.ValueKind == JsonValueKind.Array)
                        foreach (JsonElement e in fp2.EnumerateArray())
                            if (e.ValueKind == JsonValueKind.String) wc.FuturePastRemoved.Add(e.GetString());
                    if (g.Value.TryGetProperty("captives", out JsonElement capEl) && capEl.ValueKind == JsonValueKind.Array)
                        foreach (JsonElement e in capEl.EnumerateArray())
                            if (e.ValueKind == JsonValueKind.String) wc.Captives.Add(e.GetString());
                    if (g.Value.TryGetProperty("partyHp", out JsonElement ph) && ph.ValueKind == JsonValueKind.Array)
                        foreach (JsonElement e in ph.EnumerateArray())
                            if (e.ValueKind == JsonValueKind.Number) wc.PartyHp.Add(e.GetInt32());
                    if (g.Value.TryGetProperty("snapshots", out JsonElement snp) && snp.ValueKind == JsonValueKind.Object)
                    {
                        foreach (JsonProperty sp in snp.EnumerateObject())
                        {
                            if (sp.Value.ValueKind != JsonValueKind.Object || !int.TryParse(sp.Name, out int sk)) continue;
                            var sn = new W6Snapshot { Stage = Int(sp.Value, "stage"), Jubilee = Bool(sp.Value, "jubilee") };
                            if (sp.Value.TryGetProperty("sideSchemes", out JsonElement s1) && s1.ValueKind == JsonValueKind.Array)
                                foreach (JsonElement e in s1.EnumerateArray())
                                    if (e.ValueKind == JsonValueKind.String) sn.SideSchemesDefeated.Add(e.GetString());
                            if (sp.Value.TryGetProperty("futurePast", out JsonElement s2) && s2.ValueKind == JsonValueKind.Array)
                                foreach (JsonElement e in s2.EnumerateArray())
                                    if (e.ValueKind == JsonValueKind.String) sn.FuturePast.Add(e.GetString());
                            if (sp.Value.TryGetProperty("futurePastRemoved", out JsonElement s3) && s3.ValueKind == JsonValueKind.Array)
                                foreach (JsonElement e in s3.EnumerateArray())
                                    if (e.ValueKind == JsonValueKind.String) sn.FuturePastRemoved.Add(e.GetString());
                            if (sp.Value.TryGetProperty("captives", out JsonElement s4) && s4.ValueKind == JsonValueKind.Array)
                                foreach (JsonElement e in s4.EnumerateArray())
                                    if (e.ValueKind == JsonValueKind.String) sn.Captives.Add(e.GetString());
                            if (sp.Value.TryGetProperty("partyHp", out JsonElement s5) && s5.ValueKind == JsonValueKind.Array)
                                foreach (JsonElement e in s5.EnumerateArray())
                                    if (e.ValueKind == JsonValueKind.Number) sn.PartyHp.Add(e.GetInt32());
                            wc.Snapshots[sk] = sn;
                        }
                    }
                    d.W6Campaigns[g.Name] = wc;
                }
            }


            // 모조매니아 미니 캠페인 저장.
            if (root.TryGetProperty("mojoCampaigns", out JsonElement mjp) && mjp.ValueKind == JsonValueKind.Object)
            {
                foreach (JsonProperty g in mjp.EnumerateObject())
                {
                    if (g.Value.ValueKind != JsonValueKind.Object) continue;
                    var mc = new MojoCampaign
                    {
                        Stage = Int(g.Value, "stage"),
                        Completed = Bool(g.Value, "completed"),
                        Duo = Bool(g.Value, "duo"),
                        Failed = Bool(g.Value, "failed"),
                        LongshotInPlay = Bool(g.Value, "longshotInPlay"),
                        ExpertCampaign = BoolOrNull(g.Value, "expertCampaign"),
                        VillainExpert = BoolOrNull(g.Value, "villainExpert")
                    };
                    if (g.Value.TryGetProperty("checkedModules", out JsonElement cm) && cm.ValueKind == JsonValueKind.Array)
                        foreach (JsonElement e in cm.EnumerateArray())
                            if (e.ValueKind == JsonValueKind.String) mc.CheckedModules.Add(e.GetString());
                    if (g.Value.TryGetProperty("recordedCards", out JsonElement rc) && rc.ValueKind == JsonValueKind.Object)
                        foreach (JsonProperty rp in rc.EnumerateObject())
                            if (int.TryParse(rp.Name, out int ri) && rp.Value.ValueKind == JsonValueKind.Array)
                            {
                                var list = new List<string>();
                                foreach (JsonElement e in rp.Value.EnumerateArray())
                                    if (e.ValueKind == JsonValueKind.String) list.Add(e.GetString());
                                mc.RecordedCards[ri] = list;
                            }
                    if (g.Value.TryGetProperty("partyHp", out JsonElement mph) && mph.ValueKind == JsonValueKind.Array)
                        foreach (JsonElement e in mph.EnumerateArray())
                            if (e.ValueKind == JsonValueKind.Number) mc.PartyHp.Add(e.GetInt32());
                    if (g.Value.TryGetProperty("snapshots", out JsonElement msnp) && msnp.ValueKind == JsonValueKind.Object)
                    {
                        foreach (JsonProperty sp in msnp.EnumerateObject())
                        {
                            if (sp.Value.ValueKind != JsonValueKind.Object || !int.TryParse(sp.Name, out int sk)) continue;
                            var sn = new MojoSnapshot
                            {
                                Stage = Int(sp.Value, "stage"),
                                LongshotInPlay = Bool(sp.Value, "longshotInPlay")
                            };
                            if (sp.Value.TryGetProperty("checkedModules", out JsonElement s1) && s1.ValueKind == JsonValueKind.Array)
                                foreach (JsonElement e in s1.EnumerateArray())
                                    if (e.ValueKind == JsonValueKind.String) sn.CheckedModules.Add(e.GetString());
                            if (sp.Value.TryGetProperty("recordedCards", out JsonElement s2) && s2.ValueKind == JsonValueKind.Object)
                                foreach (JsonProperty rp in s2.EnumerateObject())
                                    if (int.TryParse(rp.Name, out int ri2) && rp.Value.ValueKind == JsonValueKind.Array)
                                    {
                                        var list = new List<string>();
                                        foreach (JsonElement e in rp.Value.EnumerateArray())
                                            if (e.ValueKind == JsonValueKind.String) list.Add(e.GetString());
                                        sn.RecordedCards[ri2] = list;
                                    }
                            if (sp.Value.TryGetProperty("partyHp", out JsonElement s3) && s3.ValueKind == JsonValueKind.Array)
                                foreach (JsonElement e in s3.EnumerateArray())
                                    if (e.ValueKind == JsonValueKind.Number) sn.PartyHp.Add(e.GetInt32());
                            mc.Snapshots[sk] = sn;
                        }
                    }
                    d.MojoCampaigns[g.Name] = mc;
                }
            }

            if (root.TryGetProperty("wave1Choices", out JsonElement w1) && w1.ValueKind == JsonValueKind.Number)
                d.Wave1ChoiceGrants = w1.GetInt32();
            if (root.TryGetProperty("wave1bChoices", out JsonElement w1b) && w1b.ValueKind == JsonValueKind.Number)
                d.Wave1bChoiceGrants = w1b.GetInt32();
            if (root.TryGetProperty("wave2Choices", out JsonElement w2) && w2.ValueKind == JsonValueKind.Number)
                d.Wave2ChoiceGrants = w2.GetInt32();
            if (root.TryGetProperty("wave3Choices", out JsonElement w3) && w3.ValueKind == JsonValueKind.Number)
                d.Wave3ChoiceGrants = w3.GetInt32();
            if (root.TryGetProperty("wave4Choices", out JsonElement w4) && w4.ValueKind == JsonValueKind.Number)
                d.Wave4ChoiceGrants = w4.GetInt32();
            if (root.TryGetProperty("wave5Choices", out JsonElement w5) && w5.ValueKind == JsonValueKind.Number)
                d.Wave5ChoiceGrants = w5.GetInt32();
            if (root.TryGetProperty("wave6Choices", out JsonElement w6c) && w6c.ValueKind == JsonValueKind.Number)
                d.Wave6ChoiceGrants = w6c.GetInt32();
            if (root.TryGetProperty("wave8Choices", out JsonElement w8c) && w8c.ValueKind == JsonValueKind.Number)
                d.Wave8ChoiceGrants = w8c.GetInt32();
            if (root.TryGetProperty("wave9Choices", out JsonElement w9c) && w9c.ValueKind == JsonValueKind.Number)
                d.Wave9ChoiceGrants = w9c.GetInt32();
            if (root.TryGetProperty("wave10Choices", out JsonElement w10c) && w10c.ValueKind == JsonValueKind.Number)
                d.Wave10ChoiceGrants = w10c.GetInt32();
            if (root.TryGetProperty("wave11Choices", out JsonElement w11c) && w11c.ValueKind == JsonValueKind.Number)
                d.Wave11ChoiceGrants = w11c.GetInt32();
            if (root.TryGetProperty("wave7Choices", out JsonElement w7c) && w7c.ValueKind == JsonValueKind.Number)
                d.Wave7ChoiceGrants = w7c.GetInt32();
            d.PendingAutoPick = Bool(root, "pendingAutoPick");
            if (root.TryGetProperty("lastGameWon", out JsonElement lgw) &&
                (lgw.ValueKind == JsonValueKind.True || lgw.ValueKind == JsonValueKind.False))
                d.LastGameWon = lgw.GetBoolean();   // 잔존 근사 14 — Git Gud 직전 승패

            if (root.TryGetProperty("heroes", out JsonElement heroes) && heroes.ValueKind == JsonValueKind.Object)
            {
                foreach (JsonProperty hero in heroes.EnumerateObject())
                {
                    var hp = new HeroProgress();
                    if (hero.Value.ValueKind == JsonValueKind.Object)
                    {
                        if (hero.Value.TryGetProperty("campaigns", out JsonElement hcp) && hcp.ValueKind == JsonValueKind.Object)
                            foreach (JsonProperty p in hcp.EnumerateObject())
                                if (p.Value.ValueKind == JsonValueKind.Number) hp.Campaigns[p.Name] = p.Value.GetInt32();

                        if (hero.Value.TryGetProperty("campaign", out JsonElement camp) && camp.ValueKind == JsonValueKind.Object)
                        {
                            var cs = new CampaignSave
                            {
                                Key = Str(camp, "key"),
                                Stage = Int(camp, "stage"),
                                Hp = camp.TryGetProperty("hp", out JsonElement hpe) && hpe.ValueKind == JsonValueKind.Number ? hpe.GetInt32() : -1,
                                DelayCounters = Int(camp, "delay"),
                                Completed = Bool(camp, "completed"),
                                Failed = Bool(camp, "failed"),
                                ExpertCampaign = BoolOrNull(camp, "expertCampaign"),
                                VillainExpert = BoolOrNull(camp, "villainExpert")
                            };
                            if (string.IsNullOrEmpty(cs.Key)) cs.Key = "redskull";
                            if (camp.TryGetProperty("upgrades", out JsonElement ups) && ups.ValueKind == JsonValueKind.Array)
                                foreach (JsonElement u in ups.EnumerateArray())
                                    if (u.ValueKind == JsonValueKind.String) cs.Upgrades.Add(u.GetString());
                            if (camp.TryGetProperty("obligations", out JsonElement obs) && obs.ValueKind == JsonValueKind.Array)
                                foreach (JsonElement o in obs.EnumerateArray())
                                    if (o.ValueKind == JsonValueKind.String) cs.Obligations.Add(o.GetString());
                            if (camp.TryGetProperty("allies", out JsonElement als) && als.ValueKind == JsonValueKind.Array)
                                foreach (JsonElement a in als.EnumerateArray())
                                    if (a.ValueKind == JsonValueKind.String) cs.Allies.Add(a.GetString());
                            cs.Duo = Bool(camp, "duo");
                            if (camp.TryGetProperty("partyHp", out JsonElement cph) && cph.ValueKind == JsonValueKind.Array)
                                foreach (JsonElement e in cph.EnumerateArray())
                                    if (e.ValueKind == JsonValueKind.Number) cs.PartyHp.Add(e.GetInt32());
                            if (camp.TryGetProperty("experiments", out JsonElement cex) && cex.ValueKind == JsonValueKind.Array)
                                foreach (JsonElement e in cex.EnumerateArray())
                                    if (e.ValueKind == JsonValueKind.String) cs.Experiments.Add(e.GetString());
                            if (camp.TryGetProperty("removedAllies", out JsonElement cra) && cra.ValueKind == JsonValueKind.Array)
                                foreach (JsonElement e in cra.EnumerateArray())
                                    if (e.ValueKind == JsonValueKind.String) cs.RemovedAllies.Add(e.GetString());
                            if (camp.TryGetProperty("engaged", out JsonElement cen) && cen.ValueKind == JsonValueKind.Array)
                                foreach (JsonElement e in cen.EnumerateArray())
                                    if (e.ValueKind == JsonValueKind.Number) cs.Engaged.Add(e.GetInt32());
                            if (camp.TryGetProperty("players", out JsonElement cpl) && cpl.ValueKind == JsonValueKind.Object)
                                foreach (JsonProperty pp in cpl.EnumerateObject())
                                {
                                    if (pp.Value.ValueKind != JsonValueKind.Object) continue;
                                    var rec = new CampaignPlayerRecord();
                                    if (pp.Value.TryGetProperty("upgrades", out JsonElement pu) && pu.ValueKind == JsonValueKind.Array)
                                        foreach (JsonElement e in pu.EnumerateArray())
                                            if (e.ValueKind == JsonValueKind.String) rec.Upgrades.Add(e.GetString());
                                    if (pp.Value.TryGetProperty("allies", out JsonElement pa) && pa.ValueKind == JsonValueKind.Array)
                                        foreach (JsonElement e in pa.EnumerateArray())
                                            if (e.ValueKind == JsonValueKind.String) rec.Allies.Add(e.GetString());
                                    if (pp.Value.TryGetProperty("obligations", out JsonElement po) && po.ValueKind == JsonValueKind.Array)
                                        foreach (JsonElement e in po.EnumerateArray())
                                            if (e.ValueKind == JsonValueKind.String) rec.Obligations.Add(e.GetString());
                                    cs.Players[pp.Name] = rec;
                                }
                            // v1.9.13 — 단계별 클리어 스냅샷(구버전 파일에는 없다 → 빈 상태로 시작).
                            if (camp.TryGetProperty("snapshots", out JsonElement snps) && snps.ValueKind == JsonValueKind.Object)
                            {
                                foreach (JsonProperty sp in snps.EnumerateObject())
                                {
                                    if (sp.Value.ValueKind != JsonValueKind.Object) continue;
                                    if (!int.TryParse(sp.Name, out int snapKey)) continue;
                                    var snap = new CampaignSnapshot
                                    {
                                        Stage = Int(sp.Value, "stage") > 0 ? Int(sp.Value, "stage") : snapKey,
                                        Hp = sp.Value.TryGetProperty("hp", out JsonElement shp) && shp.ValueKind == JsonValueKind.Number ? shp.GetInt32() : -1,
                                        DelayCounters = Int(sp.Value, "delay")
                                    };
                                    if (sp.Value.TryGetProperty("upgrades", out JsonElement sups) && sups.ValueKind == JsonValueKind.Array)
                                        foreach (JsonElement u in sups.EnumerateArray())
                                            if (u.ValueKind == JsonValueKind.String) snap.Upgrades.Add(u.GetString());
                                    if (sp.Value.TryGetProperty("obligations", out JsonElement sobs) && sobs.ValueKind == JsonValueKind.Array)
                                        foreach (JsonElement o in sobs.EnumerateArray())
                                            if (o.ValueKind == JsonValueKind.String) snap.Obligations.Add(o.GetString());
                                    if (sp.Value.TryGetProperty("allies", out JsonElement sals) && sals.ValueKind == JsonValueKind.Array)
                                        foreach (JsonElement a in sals.EnumerateArray())
                                            if (a.ValueKind == JsonValueKind.String) snap.Allies.Add(a.GetString());
                                    if (sp.Value.TryGetProperty("partyHp", out JsonElement sph2) && sph2.ValueKind == JsonValueKind.Array)
                                        foreach (JsonElement e in sph2.EnumerateArray())
                                            if (e.ValueKind == JsonValueKind.Number) snap.PartyHp.Add(e.GetInt32());
                                    if (sp.Value.TryGetProperty("players", out JsonElement spl2) && spl2.ValueKind == JsonValueKind.Object)
                                        foreach (JsonProperty pp in spl2.EnumerateObject())
                                        {
                                            if (pp.Value.ValueKind != JsonValueKind.Object) continue;
                                            var rec = new CampaignPlayerRecord();
                                            if (pp.Value.TryGetProperty("upgrades", out JsonElement pu) && pu.ValueKind == JsonValueKind.Array)
                                                foreach (JsonElement e in pu.EnumerateArray())
                                                    if (e.ValueKind == JsonValueKind.String) rec.Upgrades.Add(e.GetString());
                                            if (pp.Value.TryGetProperty("allies", out JsonElement pa) && pa.ValueKind == JsonValueKind.Array)
                                                foreach (JsonElement e in pa.EnumerateArray())
                                                    if (e.ValueKind == JsonValueKind.String) rec.Allies.Add(e.GetString());
                                            if (pp.Value.TryGetProperty("obligations", out JsonElement po) && po.ValueKind == JsonValueKind.Array)
                                                foreach (JsonElement e in po.EnumerateArray())
                                                    if (e.ValueKind == JsonValueKind.String) rec.Obligations.Add(e.GetString());
                                            snap.Players[pp.Name] = rec;
                                        }
                                    cs.Snapshots[snapKey] = snap;
                                }
                            }
                            Progress.MigrateCampaignPlayers(hero.Name, cs, true);   // 구형식이면 1P 기록으로 + 의무 초과 기록 복구
                            hp.Campaign = cs;
                        }

                        if (hero.Value.TryGetProperty("scenarios", out JsonElement scs) && scs.ValueKind == JsonValueKind.Object)
                        {
                            foreach (JsonProperty sc in scs.EnumerateObject())
                            {
                                if (sc.Value.ValueKind != JsonValueKind.Object) continue;
                                var r = new ScenarioClearRecord
                                {
                                    Low = Bool(sc.Value, "low"),
                                    Normal = Bool(sc.Value, "normal"),
                                    Expert = Bool(sc.Value, "expert"),
                                    Heroic = Bool(sc.Value, "heroic"),
                                    LowBestTurns = Int(sc.Value, "lowBestTurns"),
                                    NormalBestTurns = Int(sc.Value, "normalBestTurns"),
                                    ExpertBestTurns = Int(sc.Value, "expertBestTurns"),
                                    HeroicBestTurns = Int(sc.Value, "heroicBestTurns"),
                                    LowBestDeck = Str(sc.Value, "lowBestDeck"),
                                    NormalBestDeck = Str(sc.Value, "normalBestDeck"),
                                    ExpertBestDeck = Str(sc.Value, "expertBestDeck"),
                                    HeroicBestDeck = Str(sc.Value, "heroicBestDeck"),
                                    CampaignStage = Int(sc.Value, "campaignStage"),
                                    CampaignWins = Int(sc.Value, "campaignWins")
                                };
                                hp.Scenarios[sc.Name] = r;
                            }
                        }
                    }
                    d.Heroes[hero.Name] = hp;
                }
            }
            return d;
        }

        private static void WriteStringArray(Utf8JsonWriter w, string name, List<string> values)
        {
            w.WriteStartArray(name);
            if (values != null) foreach (string v in values) w.WriteStringValue(v ?? "");
            w.WriteEndArray();
        }

        private static void WritePlayerCards(Utf8JsonWriter w, string name,
                                             Dictionary<string, List<string>> map)
        {
            w.WriteStartObject(name);
            if (map != null)
                foreach (KeyValuePair<string, List<string>> kv in map)
                    WriteStringArray(w, kv.Key, kv.Value);
            w.WriteEndObject();
        }

        /// <summary>에이지 오브 아포칼립스 캠페인 슬롯 쓰기(스냅샷 포함).</summary>
        private static void WriteAoACampaign(Utf8JsonWriter w, AoACampaign ac, bool withSnapshots)
        {
            w.WriteNumber("stage", ac.Stage);
            w.WriteBoolean("completed", ac.Completed);
            w.WriteBoolean("failed", ac.Failed);
            w.WriteBoolean("duo", ac.Duo);
            if (ac.ExpertCampaign.HasValue) w.WriteBoolean("expertCampaign", ac.ExpertCampaign.Value);
            if (ac.VillainExpert.HasValue) w.WriteBoolean("villainExpert", ac.VillainExpert.Value);
            w.WriteStartObject("missionUse");
            foreach (KeyValuePair<int, string> mk in ac.MissionUse) w.WriteString(mk.Key.ToString(), mk.Value ?? "");
            w.WriteEndObject();
            WriteStringArray(w, "missionResults", ac.MissionResults);
            WriteStringArray(w, "struckOverseers", ac.StruckOverseers);
            WriteStringArray(w, "deckCards", ac.DeckCards);
            WriteStringArray(w, "encounterCards", ac.EncounterCards);
            WriteStringArray(w, "campaignAllies", ac.CampaignAllies);
            WritePlayerCards(w, "playerDeckCards", ac.PlayerDeckCards);
            WritePlayerCards(w, "playerAllies", ac.PlayerAllies);
            w.WriteStartArray("partyHp");
            foreach (int hp in ac.PartyHp) w.WriteNumberValue(hp);
            w.WriteEndArray();
            if (withSnapshots)
            {
                w.WriteStartObject("snapshots");
                foreach (KeyValuePair<int, AoACampaign> skv in ac.Snapshots)
                {
                    if (skv.Value == null) continue;
                    w.WriteStartObject(skv.Key.ToString());
                    WriteAoACampaign(w, skv.Value, false);
                    w.WriteEndObject();
                }
                w.WriteEndObject();
            }
        }

        private static List<string> ReadStringArray(JsonElement e, string name)
        {
            var list = new List<string>();
            if (e.TryGetProperty(name, out JsonElement arr) && arr.ValueKind == JsonValueKind.Array)
                foreach (JsonElement v in arr.EnumerateArray())
                    if (v.ValueKind == JsonValueKind.String) list.Add(v.GetString());
            return list;
        }

        private static Dictionary<string, List<string>> ReadPlayerCards(JsonElement e, string name)
        {
            var map = new Dictionary<string, List<string>>(StringComparer.Ordinal);
            if (e.TryGetProperty(name, out JsonElement obj) && obj.ValueKind == JsonValueKind.Object)
                foreach (JsonProperty prop in obj.EnumerateObject())
                    map[prop.Name] = ReadStringArray(obj, prop.Name);
            return map;
        }

        /// <summary>에이지 오브 아포칼립스 캠페인 슬롯 읽기(구형식 필드도 함께 읽는다).</summary>
        private static AoACampaign ReadAoACampaign(JsonElement e, bool withSnapshots)
        {
            var ac = new AoACampaign
            {
                Stage = Int(e, "stage"),
                Completed = Bool(e, "completed"),
                Failed = Bool(e, "failed"),
                Duo = Bool(e, "duo"),
                ExpertCampaign = BoolOrNull(e, "expertCampaign"),
                VillainExpert = BoolOrNull(e, "villainExpert"),
                MissionResults = ReadStringArray(e, "missionResults"),
                StruckOverseers = ReadStringArray(e, "struckOverseers"),
                DeckCards = ReadStringArray(e, "deckCards"),
                EncounterCards = ReadStringArray(e, "encounterCards"),
                CampaignAllies = ReadStringArray(e, "campaignAllies"),
                PlayerDeckCards = ReadPlayerCards(e, "playerDeckCards"),
                PlayerAllies = ReadPlayerCards(e, "playerAllies")
            };
            if (e.TryGetProperty("missionUse", out JsonElement mu) && mu.ValueKind == JsonValueKind.Object)
                foreach (JsonProperty m in mu.EnumerateObject())
                    if (m.Value.ValueKind == JsonValueKind.String && int.TryParse(m.Name, out int ord))
                        ac.MissionUse[ord] = m.Value.GetString();
            if (e.TryGetProperty("partyHp", out JsonElement ph) && ph.ValueKind == JsonValueKind.Array)
                foreach (JsonElement v in ph.EnumerateArray())
                    if (v.ValueKind == JsonValueKind.Number) ac.PartyHp.Add(v.GetInt32());
            if (withSnapshots && e.TryGetProperty("snapshots", out JsonElement snaps) &&
                snaps.ValueKind == JsonValueKind.Object)
                foreach (JsonProperty snap in snaps.EnumerateObject())
                    if (snap.Value.ValueKind == JsonValueKind.Object &&
                        int.TryParse(snap.Name, out int stage))
                        ac.Snapshots[stage] = ReadAoACampaign(snap.Value, false);
            return ac;
        }

        /// <summary>v3.16.14 — 에이전트 오브 S.H.I.E.L.D. 캠페인 슬롯 쓰기(스냅샷 포함).</summary>
        private static void WriteAoSCampaign(Utf8JsonWriter w, AoSCampaign ac, bool withSnapshots)
        {
            w.WriteNumber("stage", ac.Stage);
            w.WriteBoolean("completed", ac.Completed);
            w.WriteBoolean("failed", ac.Failed);
            w.WriteBoolean("duo", ac.Duo);
            if (ac.ExpertCampaign.HasValue) w.WriteBoolean("expertCampaign", ac.ExpertCampaign.Value);
            if (ac.VillainExpert.HasValue) w.WriteBoolean("villainExpert", ac.VillainExpert.Value);
            w.WriteStartArray("partyHp");
            foreach (int hp in ac.PartyHp) w.WriteNumberValue(hp);
            w.WriteEndArray();
            w.WriteStartObject("boardCounters");
            foreach (KeyValuePair<string, int> bk in ac.BoardCounters) w.WriteNumber(bk.Key, bk.Value);
            w.WriteEndObject();
            WriteStringArray(w, "boardFlipped", ac.BoardFlipped);
            WriteStringArray(w, "aimEnvelope", ac.AimEnvelope);
            WriteStringArray(w, "shieldEnvelope", ac.ShieldEnvelope);
            WriteStringArray(w, "gainedEvidence", ac.GainedEvidence);
            w.WriteNumber("scenario1Count", ac.Scenario1Count);
            w.WriteNumber("scenario2Rescued", ac.Scenario2Rescued);
            WriteStringArray(w, "adaptoidEnvironments", ac.AdaptoidEnvironments);
            WriteStringArray(w, "survivingThunderbolts", ac.SurvivingThunderbolts);
            w.WriteStartArray("evidenceGainScenarios");
            foreach (int n in ac.EvidenceGainScenarios) w.WriteNumberValue(n);
            w.WriteEndArray();
            WriteStringArray(w, "deckCards", ac.DeckCards);
            WriteStringArray(w, "campaignAllies", ac.CampaignAllies);
            WritePlayerCards(w, "playerDeckCards", ac.PlayerDeckCards);
            WritePlayerCards(w, "playerAllies", ac.PlayerAllies);
            if (withSnapshots)
            {
                w.WriteStartObject("snapshots");
                foreach (KeyValuePair<int, AoSCampaign> skv in ac.Snapshots)
                {
                    if (skv.Value == null) continue;
                    w.WriteStartObject(skv.Key.ToString());
                    WriteAoSCampaign(w, skv.Value, false);
                    w.WriteEndObject();
                }
                w.WriteEndObject();
            }
        }

        /// <summary>v3.16.14 — 에이전트 오브 S.H.I.E.L.D. 캠페인 슬롯 읽기.</summary>
        private static AoSCampaign ReadAoSCampaign(JsonElement e, bool withSnapshots)
        {
            var ac = new AoSCampaign
            {
                Stage = Int(e, "stage"),
                Completed = Bool(e, "completed"),
                Failed = Bool(e, "failed"),
                Duo = Bool(e, "duo"),
                ExpertCampaign = BoolOrNull(e, "expertCampaign"),
                VillainExpert = BoolOrNull(e, "villainExpert"),
                BoardFlipped = ReadStringArray(e, "boardFlipped"),
                AimEnvelope = ReadStringArray(e, "aimEnvelope"),
                ShieldEnvelope = ReadStringArray(e, "shieldEnvelope"),
                GainedEvidence = ReadStringArray(e, "gainedEvidence"),
                Scenario1Count = Int(e, "scenario1Count"),
                Scenario2Rescued = Int(e, "scenario2Rescued"),
                AdaptoidEnvironments = ReadStringArray(e, "adaptoidEnvironments"),
                SurvivingThunderbolts = ReadStringArray(e, "survivingThunderbolts"),
                DeckCards = ReadStringArray(e, "deckCards"),
                CampaignAllies = ReadStringArray(e, "campaignAllies"),
                PlayerDeckCards = ReadPlayerCards(e, "playerDeckCards"),
                PlayerAllies = ReadPlayerCards(e, "playerAllies")
            };
            if (e.TryGetProperty("partyHp", out JsonElement ph) && ph.ValueKind == JsonValueKind.Array)
                foreach (JsonElement v in ph.EnumerateArray())
                    if (v.ValueKind == JsonValueKind.Number) ac.PartyHp.Add(v.GetInt32());
            if (e.TryGetProperty("boardCounters", out JsonElement bc) && bc.ValueKind == JsonValueKind.Object)
                foreach (JsonProperty b in bc.EnumerateObject())
                    if (b.Value.ValueKind == JsonValueKind.Number) ac.BoardCounters[b.Name] = b.Value.GetInt32();
            if (e.TryGetProperty("evidenceGainScenarios", out JsonElement eg) && eg.ValueKind == JsonValueKind.Array)
                foreach (JsonElement v in eg.EnumerateArray())
                    if (v.ValueKind == JsonValueKind.Number) ac.EvidenceGainScenarios.Add(v.GetInt32());
            if (withSnapshots && e.TryGetProperty("snapshots", out JsonElement snaps) &&
                snaps.ValueKind == JsonValueKind.Object)
                foreach (JsonProperty snap in snaps.EnumerateObject())
                    if (snap.Value.ValueKind == JsonValueKind.Object &&
                        int.TryParse(snap.Name, out int stage))
                        ac.Snapshots[stage] = ReadAoSCampaign(snap.Value, false);
            return ac;
        }

        /// <summary>Wave 11 — 악을 두려워 말라 캠페인 슬롯 쓰기.</summary>
        private static void WriteFneCampaign(Utf8JsonWriter w, FneCampaign fc, bool withSnapshots)
        {
            w.WriteNumber("stage", fc.Stage);
            w.WriteBoolean("completed", fc.Completed);
            w.WriteBoolean("failed", fc.Failed);
            w.WriteBoolean("duo", fc.Duo);
            if (fc.ExpertCampaign.HasValue) w.WriteBoolean("expertCampaign", fc.ExpertCampaign.Value);
            if (fc.VillainExpert.HasValue) w.WriteBoolean("villainExpert", fc.VillainExpert.Value);
            w.WriteStartArray("partyHp");
            foreach (int hp in fc.PartyHp) w.WriteNumberValue(hp);
            w.WriteEndArray();
            w.WriteStartObject("results");
            foreach (KeyValuePair<string, string> rk in fc.Results) w.WriteString(rk.Key, rk.Value ?? "");
            w.WriteEndObject();
            w.WriteStartObject("progressMarks");
            foreach (KeyValuePair<string, int> mk in fc.ProgressMarks) w.WriteNumber(mk.Key, mk.Value);
            w.WriteEndObject();
            w.WriteStartObject("villainByScenario");
            foreach (KeyValuePair<string, string> vk in fc.VillainByScenario) w.WriteString(vk.Key, vk.Value ?? "");
            w.WriteEndObject();
            w.WriteBoolean("trustEstablished", fc.TrustEstablished);
            w.WriteBoolean("maryDefeated", fc.MaryDefeated);
            w.WriteBoolean("initialProgressionDone", fc.InitialProgressionDone);
            WriteStringArray(w, "removedTitles", fc.RemovedTitles);
            WriteStringArray(w, "deckCards", fc.DeckCards);
            WriteStringArray(w, "campaignAllies", fc.CampaignAllies);
            WritePlayerCards(w, "playerDeckCards", fc.PlayerDeckCards);
            WritePlayerCards(w, "playerAllies", fc.PlayerAllies);
            if (withSnapshots)
            {
                w.WriteStartObject("snapshots");
                foreach (KeyValuePair<int, FneCampaign> skv in fc.Snapshots)
                {
                    if (skv.Value == null) continue;
                    w.WriteStartObject(skv.Key.ToString());
                    WriteFneCampaign(w, skv.Value, false);
                    w.WriteEndObject();
                }
                w.WriteEndObject();
            }
        }

        /// <summary>Wave 11 — 악을 두려워 말라 캠페인 슬롯 읽기.</summary>
        private static FneCampaign ReadFneCampaign(JsonElement e, bool withSnapshots)
        {
            var fc = new FneCampaign
            {
                Stage = Int(e, "stage"),
                Completed = Bool(e, "completed"),
                Failed = Bool(e, "failed"),
                Duo = Bool(e, "duo"),
                ExpertCampaign = BoolOrNull(e, "expertCampaign"),
                VillainExpert = BoolOrNull(e, "villainExpert"),
                TrustEstablished = Bool(e, "trustEstablished"),
                MaryDefeated = Bool(e, "maryDefeated"),
                InitialProgressionDone = Bool(e, "initialProgressionDone"),
                RemovedTitles = ReadStringArray(e, "removedTitles"),
                DeckCards = ReadStringArray(e, "deckCards"),
                CampaignAllies = ReadStringArray(e, "campaignAllies"),
                PlayerDeckCards = ReadPlayerCards(e, "playerDeckCards"),
                PlayerAllies = ReadPlayerCards(e, "playerAllies")
            };
            if (e.TryGetProperty("partyHp", out JsonElement ph) && ph.ValueKind == JsonValueKind.Array)
                foreach (JsonElement v in ph.EnumerateArray())
                    if (v.ValueKind == JsonValueKind.Number) fc.PartyHp.Add(v.GetInt32());
            if (e.TryGetProperty("results", out JsonElement rs) && rs.ValueKind == JsonValueKind.Object)
                foreach (JsonProperty r in rs.EnumerateObject())
                    if (r.Value.ValueKind == JsonValueKind.String) fc.Results[r.Name] = r.Value.GetString();
            if (e.TryGetProperty("progressMarks", out JsonElement pm) && pm.ValueKind == JsonValueKind.Object)
                foreach (JsonProperty m in pm.EnumerateObject())
                    if (m.Value.ValueKind == JsonValueKind.Number) fc.ProgressMarks[m.Name] = m.Value.GetInt32();
            if (e.TryGetProperty("villainByScenario", out JsonElement vb) && vb.ValueKind == JsonValueKind.Object)
                foreach (JsonProperty v in vb.EnumerateObject())
                    if (v.Value.ValueKind == JsonValueKind.String) fc.VillainByScenario[v.Name] = v.Value.GetString();
            if (withSnapshots && e.TryGetProperty("snapshots", out JsonElement snaps) &&
                snaps.ValueKind == JsonValueKind.Object)
                foreach (JsonProperty snap in snaps.EnumerateObject())
                    if (snap.Value.ValueKind == JsonValueKind.Object &&
                        int.TryParse(snap.Name, out int stage))
                        fc.Snapshots[stage] = ReadFneCampaign(snap.Value, false);
            return fc;
        }

        private static bool Bool(JsonElement e, string name)
        {
            return e.TryGetProperty(name, out JsonElement v) && v.ValueKind == JsonValueKind.True;
        }

        /// <summary>v3.15.3 — 값이 없으면 null(아직 정하지 않음).</summary>
        private static bool? BoolOrNull(JsonElement e, string name)
        {
            if (!e.TryGetProperty(name, out JsonElement v)) return null;
            if (v.ValueKind == JsonValueKind.True) return true;
            if (v.ValueKind == JsonValueKind.False) return false;
            return null;
        }

        private static int Int(JsonElement e, string name)
        {
            return e.TryGetProperty(name, out JsonElement v) && v.ValueKind == JsonValueKind.Number ? v.GetInt32() : 0;
        }

        private static string Str(JsonElement e, string name)
        {
            return e.TryGetProperty(name, out JsonElement v) && v.ValueKind == JsonValueKind.String ? (v.GetString() ?? "") : "";
        }
    }
}
