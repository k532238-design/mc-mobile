using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace MarvelChampionsPC.Engine
{
    /// <summary>
    /// v2.7 — 갤럭시의 수배자들 원작 캠페인.
    ///  · 레드 스컬의 부상 캠페인과 **분리된 저장 슬롯**(영웅마다 하나, 2인은 1P 슬롯).
    ///  · 유닛(크레딧) 획득 → 마켓(The Market, 16150~16177) 구매 → 덱에 추가.
    ///  · 익스퍼트 캠페인 체력 이월 · 수집품/은하계 유물/회피 카운터/파워 스톤 조종자 기록.
    /// </summary>
    /// <summary>플레이어 한 명의 갤럭시 캠페인 기록(유닛·마켓 구매). 룰북대로 플레이어마다 따로 기록한다.</summary>
    public sealed class GmwPlayerRecord
    {
        public int Units { get; set; }
        public List<string> Market { get; set; } = new List<string>();
        /// <summary>구매 시점의 클리어 단계(코드→Stage). 이번 단계 구매분만 롤백 가능(2026-12-27). 옛 세이브는 비어 있어 롤백 불가.</summary>
        public Dictionary<string, int> MarketStages { get; set; } = new Dictionary<string, int>();
        public GmwPlayerRecord Clone() => new GmwPlayerRecord { Units = Units, Market = new List<string>(Market), MarketStages = new Dictionary<string, int>(MarketStages ?? new Dictionary<string, int>()) };
    }

    public sealed class GmwCampaign
    {
        /// <summary>클리어한 시나리오 수(0~5).</summary>
        public int Stage { get; set; }
        /// <summary>아직 쓰지 않은 유닛.</summary>
        public int Units { get; set; }
        /// <summary>캠페인을 끝까지 깼는가.</summary>
        public bool Completed { get; set; }
        /// <summary>v3.11 — 익스퍼트 캠페인 패배(로난에게 패배).</summary>
        public bool Failed { get; set; }
        /// <summary>
        /// v3.15.3 — 이 캠페인을 '익스퍼트 캠페인 모드'로 하는가.
        /// 1단계(첫 빌런) 시작 때 한 번만 묻고 저장한다(빌런 난이도와 별개). null = 아직 정하지 않음.
        /// </summary>
        public bool? ExpertCampaign { get; set; }
        /// <summary>v3.16.40 — 캠페인 빌런 난이도 고정값(true=익스퍼트, false=스탠다드, null=아직 정하지 않음). 처음 시작 때 정해 캠페인 내내 유지한다.</summary>
        public bool? VillainExpert { get; set; }
        /// <summary>2인 캠페인으로 진행 중인가(1P 슬롯에 저장).</summary>
        public bool Duo { get; set; }
        /// <summary>구매한 마켓 카드 코드(캠페인 내내 덱에 남는다). 구형식 호환용 — 슬롯 주인(1P) 기록의 사본.</summary>
        public List<string> Market { get; set; } = new List<string>();
        /// <summary>플레이어별 기록(영웅 키 → 유닛·마켓). 2인 캠페인은 각자 따로 번다/산다.</summary>
        public Dictionary<string, GmwPlayerRecord> Players { get; set; } =
            new Dictionary<string, GmwPlayerRecord>(StringComparer.Ordinal);

        /// <summary>이 플레이어의 기록(없으면 만든다).</summary>
        public GmwPlayerRecord RecordFor(string playerKey)
        {
            if (string.IsNullOrEmpty(playerKey)) playerKey = "";
            if (!Players.TryGetValue(playerKey, out GmwPlayerRecord r) || r == null)
            {
                r = new GmwPlayerRecord();
                Players[playerKey] = r;
            }
            return r;
        }

        public GmwPlayerRecord FindRecord(string playerKey)
        {
            if (string.IsNullOrEmpty(playerKey)) return null;
            return Players.TryGetValue(playerKey, out GmwPlayerRecord r) ? r : null;
        }

        /// <summary>구형식 필드(Units/Market)를 슬롯 주인 기록과 맞춘다(옛 버전으로 읽어도 1P 것은 보인다).</summary>
        public void SyncLegacy(string ownerKey)
        {
            GmwPlayerRecord r = FindRecord(ownerKey);
            if (r == null) return;
            Units = r.Units;
            Market = new List<string>(r.Market);
        }
        /// <summary>익스퍼트 캠페인 플레이어별 남은 체력(1P, 2P).</summary>
        public List<int> PartyHp { get; set; } = new List<int>();
        /// <summary>컬렉터 1에서 기록한 수집품 안의 플레이어 카드 코드.</summary>
        public List<string> CollectionCards { get; set; } = new List<string>();
        /// <summary>승리 영역에 들어간 은하계 유물 부가 음모 코드(박물관 탈출·네뷸라 셋업).</summary>
        public List<string> GalacticArtifacts { get; set; } = new List<string>();
        /// <summary>네뷸라 클리어 시 기록한 회피 카운터 수.</summary>
        public int EvasionCounters { get; set; }
        /// <summary>파워 스톤을 조종한 아이덴티티 이름(로난 셋업).</summary>
        public string PowerStoneHolder { get; set; } = "";
        /// <summary>바둔 현상금 사냥꾼을 격파한 시나리오 키(마크).</summary>
        public List<string> HeadhunterMarks { get; set; } = new List<string>();
        /// <summary>단계별 클리어 스냅샷(되돌리기용).</summary>
        public Dictionary<int, GmwSnapshot> Snapshots { get; set; } = new Dictionary<int, GmwSnapshot>();

        public GmwCampaign Clone()
        {
            var c = new GmwCampaign
            {
                Stage = Stage, Units = Units, Completed = Completed, Duo = Duo, Failed = Failed,
                ExpertCampaign = ExpertCampaign, VillainExpert = VillainExpert,
                Market = new List<string>(Market), PartyHp = new List<int>(PartyHp),
                CollectionCards = new List<string>(CollectionCards),
                GalacticArtifacts = new List<string>(GalacticArtifacts),
                EvasionCounters = EvasionCounters, PowerStoneHolder = PowerStoneHolder,
                HeadhunterMarks = new List<string>(HeadhunterMarks)
            };
            foreach (KeyValuePair<string, GmwPlayerRecord> kv in Players)
                if (kv.Value != null) c.Players[kv.Key] = kv.Value.Clone();
            foreach (KeyValuePair<int, GmwSnapshot> kv in Snapshots)
                if (kv.Value != null) c.Snapshots[kv.Key] = kv.Value.Clone();
            return c;
        }
    }

    /// <summary>갤럭시 캠페인 단계별 클리어 스냅샷.</summary>
    public sealed class GmwSnapshot
    {
        public int Stage { get; set; }
        public int Units { get; set; }
        public List<string> Market { get; set; } = new List<string>();
        public List<int> PartyHp { get; set; } = new List<int>();
        public List<string> CollectionCards { get; set; } = new List<string>();
        public List<string> GalacticArtifacts { get; set; } = new List<string>();
        public int EvasionCounters { get; set; }
        public string PowerStoneHolder { get; set; } = "";
        public List<string> HeadhunterMarks { get; set; } = new List<string>();
        public Dictionary<string, GmwPlayerRecord> Players { get; set; } =
            new Dictionary<string, GmwPlayerRecord>(StringComparer.Ordinal);

        public GmwSnapshot Clone()
        {
            var c = new GmwSnapshot
            {
                Stage = Stage, Units = Units,
                Market = new List<string>(Market), PartyHp = new List<int>(PartyHp),
                CollectionCards = new List<string>(CollectionCards),
                GalacticArtifacts = new List<string>(GalacticArtifacts),
                EvasionCounters = EvasionCounters, PowerStoneHolder = PowerStoneHolder,
                HeadhunterMarks = new List<string>(HeadhunterMarks)
            };
            foreach (KeyValuePair<string, GmwPlayerRecord> kv in Players)
                if (kv.Value != null) c.Players[kv.Key] = kv.Value.Clone();
            return c;
        }
    }

    /// <summary>갤럭시 캠페인 승리 결과.</summary>
    public sealed class GmwVictory
    {
        public bool Applied { get; set; }
        public int Stage { get; set; }
        public int Order { get; set; }
        public bool FirstClear { get; set; }
        public bool Completed { get; set; }
        /// <summary>이번 판에 획득한 유닛(계산 내역 포함).</summary>
        public int UnitsEarned { get; set; }
        public List<string> UnitNotes { get; } = new List<string>();
        public int UnitsTotal { get; set; }
    }

    public sealed partial class ProgressData
    {
        /// <summary>영웅 키 → 갤럭시의 수배자들 캠페인 저장(레드 스컬 CampaignSave 와 분리).</summary>
        public Dictionary<string, GmwCampaign> GmwCampaigns { get; set; } =
            new Dictionary<string, GmwCampaign>(StringComparer.Ordinal);
    }

    public sealed partial class Progress
    {
        public const string GmwCampaignKey = "gmw";

        /// <summary>구형식(플레이어별 기록 없음) 저장을 슬롯 주인(1P) 기록으로 마이그레이션한다.</summary>
        internal static void MigrateGmwPlayers(string ownerKey, GmwCampaign c)
        {
            if (c == null || string.IsNullOrEmpty(ownerKey)) return;
            if (c.Players.Count == 0 && (c.Units != 0 || c.Market.Count > 0))
                c.Players[ownerKey] = new GmwPlayerRecord { Units = c.Units, Market = new List<string>(c.Market) };
            foreach (GmwSnapshot snap in c.Snapshots.Values)
            {
                if (snap == null || snap.Players.Count > 0) continue;
                if (snap.Units != 0 || snap.Market.Count > 0)
                    snap.Players[ownerKey] = new GmwPlayerRecord { Units = snap.Units, Market = new List<string>(snap.Market) };
            }
        }

        /// <summary>이 영웅의 갤럭시 캠페인 저장(없으면 만든다).</summary>
        public GmwCampaign GmwOf(string heroKey)
        {
            if (string.IsNullOrEmpty(heroKey)) heroKey = "spider-man";
            if (!Data.GmwCampaigns.TryGetValue(heroKey, out GmwCampaign c) || c == null)
            {
                c = new GmwCampaign();
                Data.GmwCampaigns[heroKey] = c;
            }
            MigrateGmwPlayers(heroKey, c);
            return c;
        }

        /// <summary>만들지 않고 읽기만 한다.</summary>
        public GmwCampaign FindGmw(string heroKey)
        {
            if (string.IsNullOrEmpty(heroKey)) return null;
            if (!Data.GmwCampaigns.TryGetValue(heroKey, out GmwCampaign c)) return null;
            MigrateGmwPlayers(heroKey, c);
            return c;
        }

        public int GmwStageOf(string heroKey)
        {
            GmwCampaign c = FindGmw(heroKey);
            return c == null ? 0 : c.Stage;
        }

        /// <summary>이 영웅이 그 갤럭시 시나리오를 시작할 수 있는가(순차 + 해금).</summary>
        public bool IsGmwScenarioOpen(string heroKey, ScenarioInfo s)
        {
            if (s == null || s.CampaignKey != GmwCampaignKey) return false;
            GmwCampaign gm = FindGmw(heroKey);
            // v3.16.11 — 패배해도 그 시나리오부터 다시 도전할 수 있다(Failed 는 잠금 조건이 아니다).
            if (!CampaignVisible(s)) return false;
            // v3.15.3 — 현재 진행 차례의 다음 단계만 열린다(이미 깬 단계는 잠김).
            return GmwStageOf(heroKey) + 1 == s.CampaignOrder;
        }

        /// <summary>갤럭시 캠페인을 처음부터.</summary>
        public void ResetGmw(string heroKey)
        {
            Data.GmwCampaigns[heroKey] = new GmwCampaign();
            ClearCampaignDuoHeroes(GmwCampaignKey, heroKey);
        }

        /// <summary>k번 시나리오부터 되돌린다(k=1 이면 처음부터).</summary>
        public GmwCampaign RollbackGmw(string heroKey, int stage)
        {
            GmwCampaign c = GmwOf(heroKey);
            if (stage < 1 || stage > c.Stage) return c;
            int target = stage - 1;
            foreach (int key in c.Snapshots.Keys.Where(k => k >= stage).ToList())
                c.Snapshots.Remove(key);
            if (target <= 0)
            {
                Data.GmwCampaigns[heroKey] = new GmwCampaign();
                ClearCampaignDuoHeroes(GmwCampaignKey, heroKey);
                return Data.GmwCampaigns[heroKey];
            }
            if (c.Snapshots.TryGetValue(target, out GmwSnapshot snap) && snap != null)
            {
                c.Stage = target;   // v3.15.3 — 고른 단계 그대로(스냅샷 단계 표기가 흔들려도 안전)
                c.Players = new Dictionary<string, GmwPlayerRecord>(StringComparer.Ordinal);
                foreach (KeyValuePair<string, GmwPlayerRecord> kv in snap.Players)
                    if (kv.Value != null) c.Players[kv.Key] = kv.Value.Clone();
                c.Units = snap.Units;
                c.Market = new List<string>(snap.Market);
                MigrateGmwPlayers(heroKey, c);
                c.SyncLegacy(heroKey);
                c.PartyHp = new List<int>(snap.PartyHp);
                c.CollectionCards = new List<string>(snap.CollectionCards);
                c.GalacticArtifacts = new List<string>(snap.GalacticArtifacts);
                c.EvasionCounters = snap.EvasionCounters;
                c.PowerStoneHolder = snap.PowerStoneHolder;
                c.HeadhunterMarks = new List<string>(snap.HeadhunterMarks);
            }
            else
            {
                c.Stage = target;
            }
            c.Completed = false;
            c.Failed = false;   // v3.15.3 — 초기화하면 패배 잠금도 풀린다
            return c;
        }

        private static GmwSnapshot GmwSnapshotOf(GmwCampaign c)
        {
            var snap = new GmwSnapshot
            {
                Stage = c.Stage, Units = c.Units,
                Market = new List<string>(c.Market), PartyHp = new List<int>(c.PartyHp),
                CollectionCards = new List<string>(c.CollectionCards),
                GalacticArtifacts = new List<string>(c.GalacticArtifacts),
                EvasionCounters = c.EvasionCounters,
                PowerStoneHolder = c.PowerStoneHolder,
                HeadhunterMarks = new List<string>(c.HeadhunterMarks)
            };
            foreach (KeyValuePair<string, GmwPlayerRecord> kv in c.Players)
                if (kv.Value != null) snap.Players[kv.Key] = kv.Value.Clone();
            return snap;
        }

        /// <summary>갤럭시 캠페인 승리를 기록한다.</summary>
        public GmwVictory ApplyGmwVictory(string heroKey, ScenarioInfo s, int unitsEarned,
            IList<int> partyHp, IList<string> collectionCards, IList<string> galacticArtifacts,
            int evasionCounters, string powerStoneHolder, bool headhunterDefeated, bool duo,
            IList<string> playerKeys = null)
        {
            var result = new GmwVictory();
            if (s == null || s.CampaignKey != GmwCampaignKey) return result;
            GmwCampaign c = GmwOf(heroKey);
            int order = s.CampaignOrder;
            result.Order = order;
            result.Applied = true;
            bool first = order == c.Stage + 1;
            result.FirstClear = first;
            if (first)
            {
                c.Stage = order;
                if (order >= 5) c.Completed = true;
            }
            if (duo) c.Duo = true;
            result.UnitsEarned = Math.Max(0, unitsEarned);
            // 룰북: 유닛은 플레이어마다 따로 번다(같은 양을 각자 받는다).
            if (playerKeys != null && playerKeys.Count > 0)
            {
                foreach (string pk in playerKeys.Distinct())
                    c.RecordFor(pk).Units += result.UnitsEarned;
            }
            else c.RecordFor(heroKey).Units += result.UnitsEarned;
            c.SyncLegacy(heroKey);
            if (partyHp != null && partyHp.Count > 0)
            {
                c.PartyHp = new List<int>();
                foreach (int v in partyHp) c.PartyHp.Add(v);
            }
            if (collectionCards != null) c.CollectionCards = new List<string>(collectionCards);
            if (galacticArtifacts != null && galacticArtifacts.Count > 0)
            {
                foreach (string code in galacticArtifacts)
                    if (!c.GalacticArtifacts.Contains(code)) c.GalacticArtifacts.Add(code);
            }
            if (s.Key == "nebula") c.EvasionCounters = Math.Max(0, evasionCounters);
            if (!string.IsNullOrEmpty(powerStoneHolder)) c.PowerStoneHolder = powerStoneHolder;
            if (headhunterDefeated && !c.HeadhunterMarks.Contains(s.Key)) c.HeadhunterMarks.Add(s.Key);
            if (first) c.Snapshots[order] = GmwSnapshotOf(c);
            result.Stage = c.Stage;
            result.UnitsTotal = c.Units;
            result.Completed = c.Completed;
            return result;
        }

        /// <summary>마켓 카드 구매 — 그 플레이어의 유닛을 쓰고 그 플레이어 덱에 넣는다(캠페인 그룹 전체에서 각 마켓 카드 1장).</summary>
        public bool GmwBuyMarket(string heroKey, string code, string playerKey = null)
        {
            GmwCampaign c = GmwOf(heroKey);
            GmwPlayerRecord rec = c.RecordFor(string.IsNullOrEmpty(playerKey) ? heroKey : playerKey);
            int cost = GmwMarketCost(code);
            if (cost <= 0) return false;
            // 룰북: 마켓 카드는 캠페인 그룹 전체에서 각 1장만 보유할 수 있다.
            // 자기 기록만이 아니라 모든 플레이어 기록과 레거시 c.Market까지 검사한다.
            if (c.Market != null && c.Market.Contains(code)) return false;
            foreach (GmwPlayerRecord r in c.Players.Values)
                if (r != null && r.Market != null && r.Market.Contains(code)) return false;
            if (rec.Units < cost) return false;
            rec.Units -= cost;
            rec.Market.Add(code);
            if (rec.MarketStages == null) rec.MarketStages = new Dictionary<string, int>();
            rec.MarketStages[code] = c.Stage;
            c.SyncLegacy(heroKey);
            if (c.Stage >= 1) c.Snapshots[c.Stage] = GmwSnapshotOf(c);
            return true;
        }

        /// <summary>마켓 롤백 — 이번 단계(마지막 클리어 이후)에 산 카드만 취소하고 유닛 환불. 시나리오를 깨고 넘어간 구매분은 불가.</summary>
        public bool GmwRefundMarket(string heroKey, string code, string playerKey = null)
        {
            GmwCampaign c = GmwOf(heroKey);
            GmwPlayerRecord rec = c.FindRecord(string.IsNullOrEmpty(playerKey) ? heroKey : playerKey);
            if (rec == null || rec.Market == null || !rec.Market.Contains(code)) return false;
            if (rec.MarketStages == null || !rec.MarketStages.TryGetValue(code, out int boughtStage) || boughtStage != c.Stage) return false;
            int cost = GmwMarketCost(code);
            rec.Market.Remove(code);
            rec.MarketStages.Remove(code);
            rec.Units += cost;
            c.SyncLegacy(heroKey);
            if (c.Stage >= 1) c.Snapshots[c.Stage] = GmwSnapshotOf(c);
            return true;
        }

        /// <summary>마켓 카드의 유닛 비용(카드 효과문의 '유닛 비용 X').</summary>
        public static int GmwMarketCost(string code)
        {
            if (!CardDatabase.All.TryGetValue(code, out CardDef d)) return 0;
            if (d.Faction != Faction.Campaign && !(d.Text ?? "").Contains("유닛 비용")) return 0;
            string t = d.Text ?? "";
            int i = t.IndexOf("유닛 비용", StringComparison.Ordinal);
            if (i < 0) return 0;
            int j = i + "유닛 비용".Length;
            while (j < t.Length && (t[j] == ' ' || t[j] == '.')) j++;
            int start = j;
            while (j < t.Length && char.IsDigit(t[j])) j++;
            if (j <= start) return 0;
            return int.TryParse(t.Substring(start, j - start), out int v) ? v : 0;
        }

        /// <summary>캠페인 마켓 카드 코드 목록(16150~16177).</summary>
        public static List<string> GmwMarketPool()
        {
            var list = new List<string>();
            for (int n = 150; n <= 177; n++)
            {
                string code = "16" + n.ToString("000");
                if (CardDatabase.All.ContainsKey(code)) list.Add(code);
            }
            return list;
        }
    }

    public sealed partial class Game
    {
        /// <summary>이 판의 갤럭시 캠페인 저장(1P 영웅 슬롯).</summary>
        public GmwCampaign GmwSlot => Progress != null && Setup != null ? Progress.FindGmw(Setup.HeroKey) : null;

        /// <summary>캠페인 플레이어별 기록 키(영웅 키). 같은 영웅끼리 2인이면 2P에 접미사를 붙여 나눈다.</summary>
        internal string CampaignPlayerKey(int index)
        {
            if (Setup == null) return "";
            string key = Setup.HeroKeyFor(index);
            if (index == 1 && key == Setup.HeroKeyFor(0)) key += "#2";
            return key;
        }

        /// <summary>
        /// 갤럭시 캠페인 셋업 — 마켓 카드를 덱에 넣고, 캠페인 전용 조우 카드/지시를 적용한다.
        /// (시나리오 준비 뒤에 부른다.)
        /// </summary>
        private void GmwCampaignSetup()
        {
            if (!IsGmwCampaign || Progress == null || Setup == null) return;
            GmwCampaign save = GmwSlot;
            if (save == null) return;

            // 1) 마켓 카드는 산 플레이어 각자의 덱에 넣는다.
            foreach (PlayerState pl in Players.ToList())
            {
                GmwPlayerRecord rec = save.FindRecord(CampaignPlayerKey(pl.Index));
                if (rec == null || rec.Market.Count == 0) continue;
                using (As(pl))
                {
                    foreach (string code in rec.Market)
                    {
                        if (!CardDatabase.All.ContainsKey(code)) continue;
                        Card c = NewCard(code);
                        c.Zone = Zone.Deck;
                        Deck.Add(c);
                    }
                    Shuffle(Deck);
                }
                Say($"캠페인 마켓 카드 {rec.Market.Count}장을 {pl.Label}의 덱에 넣습니다.");
            }

            // 2) 시나리오별 캠페인 지시 (원작 룰북).
            switch (Scenario.Key)
            {
                case "drang":
                    GmwRevealChallenge("16178a");
                    break;
                case "collector1":
                    GmwRevealChallenge("16179a");
                    break;
                case "collector2":
                    GmwRevealChallenge("16180a");
                    // 수집품에 기록된 카드를 덱·버린 더미·손에서 찾아 게임에서 제거한다.
                    GmwRemoveRecordedCollectionCards(save);
                    break;
                case "nebula":
                    GmwRevealChallenge("16181a");
                    // 은하계 유물 부가 음모를 조우 덱에 섞고, 각각의 지시를 처리한다.
                    foreach (string code in save.GalacticArtifacts.ToList())
                    {
                        if (!CardDatabase.All.ContainsKey(code)) continue;
                        Card c = NewCard(code);
                        c.Zone = Zone.EncounterDeck;
                        EncounterDeck.Add(c);
                        if (code == "16127") GmwNebulaShipTick();       // 후자다르 군주의 알
                        else if (code == "16128") V311GiveFacedownEncounter(Players[0], "마법 찻주전자");   // v3.11 첫 플레이어에게 **뒷면** 조우
                        else if (code == "16129")
                        {
                            // v3.11 — 철학자의 돌: 네뷸라에게 **뒷면 부스트** 카드 1장(버리지 않는다).
                            Card b = TopEncounter();
                            if (b != null && Villain != null)
                            {
                                b.Zone = Zone.SetAside;
                                b.FaceDown = true;
                                Villain.FacedownBoosts.Add(b);
                                Say($"철학자의 돌: 네뷸라에게 뒷면 부스트 카드 1장 ({b.Name})");
                            }
                        }
                        else if (code == "16130") { if (Villain != null) AddStatus(Villain, Status.Tough, "강인함"); }   // 수정 구슬
                    }
                    if (save.GalacticArtifacts.Count > 0) Shuffle(EncounterDeck);
                    break;
                case "ronan":
                    GmwRevealChallenge("16182a", optional: true);
                    // 협공 기동 — X = 3 - 기록된 회피 카운터.
                    Card pincer = GmwTakeFromEncounter("16112") ?? (CardDatabase.All.ContainsKey("16112") ? NewCard("16112") : null);
                    if (pincer != null)
                    {
                        PutSideScheme(pincer, "캠페인: 협공 기동", false);   // v3.15.8 — 캠페인 셋업: 놓기
                        int x = Math.Max(0, 3 - save.EvasionCounters);
                        if (x > 0) PlaceThreat(pincer, x, "캠페인: 협공 기동");
                    }
                    // 파워 스톤을 조종했던 플레이어에게 '너는 고발당했다!'를 뒷면으로 준다.
                    if (!string.IsNullOrEmpty(save.PowerStoneHolder))
                    {
                        PlayerState holder = Players.FirstOrDefault(p => p.Identity != null && p.IdentityName == save.PowerStoneHolder)
                                             ?? Players[0];
                        Card acc = GmwTakeFromEncounter("16116") ?? NewCard("16116");
                        if (acc != null)
                        {
                            // v3.11 — 조우 덱 맨 위가 아니라 **그 카드 자체**를 뒷면 조우 카드로 준다.
                            acc.Zone = Zone.SetAside;
                            acc.FaceDown = true;
                            W97DealFacedownEncounter(holder, acc);
                            Say($"{holder.Label}에게 '너는 고발당했다!'를 뒷면 조우 카드로 줍니다. (앞 뒷면 조우 {holder.FacedownEncounters.Count}장)");
                        }
                    }
                    break;
            }

            // 3) 바둔 현상금 사냥꾼 — 캠페인이면 항상 조우 덱에 섞는다.
            if (CardDatabase.All.ContainsKey("16183"))
            {
                Card hh = NewCard("16183");
                hh.Zone = Zone.EncounterDeck;
                EncounterDeck.Add(hh);
                Shuffle(EncounterDeck);
                Say("캠페인: 바둔 현상금 사냥꾼을 조우 덱에 섞습니다.");
            }
            // 마크 수에 따라 '추격 중'·'방심한 사이'·'현상금 사냥꾼의 부하'·'도주자 회수'를 더한다.
            // v3.15.11 — 룰북은 시나리오 단계마다 쓸 수 있는 카드 수가 다르다
            //  (2: 184 / 3: 184·185 / 4: 184~186 / 5: 184~187, 마크 수 이상 필요).
            int marks = save.HeadhunterMarks.Count;
            string[] extra = { "16184", "16185", "16186", "16187" };
            int maxByScenario = GmwScenarioKey == "collector1" ? 1
                : GmwScenarioKey == "collector2" ? 2
                : GmwScenarioKey == "nebula" ? 3
                : GmwScenarioKey == "ronan" ? 4 : 0;
            int extraCount = Math.Min(marks, maxByScenario);
            for (int i = 0; i < extraCount; i++)
            {
                if (!CardDatabase.All.ContainsKey(extra[i])) continue;
                Card c = NewCard(extra[i]);
                c.Zone = Zone.EncounterDeck;
                EncounterDeck.Add(c);
            }
            if (extraCount > 0) { Shuffle(EncounterDeck); Say($"캠페인: 현상금 사냥꾼 마크 {marks}개 → 추가 조우 카드 {extraCount}장."); }

            // 4) 익스퍼트 캠페인 체력 이월·유닛 회복은 여기서 부르지 않는다 —
            //    원작 순서상 시나리오/빌런 When Revealed 보다 먼저라 RunScenarioSetup
            //    맨 앞에서 이미 처리했다(Game.cs). 여기서 또 부르면 회복 창이 두 번 뜬다.

            // 5) 시나리오 구성 전수조사 구간4 — 네뷸라·로난의 익스퍼트 캠페인
            //    셋업 지시(테크닉 장착·메인 음모 위협 +1)는 룰북 Setup 항목이라
            //    여기서 해결한다. 전에는 승리 기록 때 실행돼 효과가 사라졌다.
            GmwExpertCampaignSetupSteps();
        }

        private void GmwRevealChallenge(string code, bool optional = false)
        {
            if (!CardDatabase.All.ContainsKey(code)) return;
            if (code.EndsWith("a") && Setup != null && Setup.Difficulty == Difficulty.Expert && CardDatabase.All.ContainsKey(code.Substring(0, code.Length - 1) + "b"))
                code = code.Substring(0, code.Length - 1) + "b";
            if (optional)
            {
                var p = new ChoicePrompt
                {
                    Title = "캠페인: 크리의 패권",
                    Message = "부가 음모 '크리의 패권'을 공개할까요? (선택)",
                    PreviewCode = code,
                    CancelLabel = "넘어간다"
                };
                p.Add("공개한다");
                if (Choose(p) != 0) return;
            }
            Card c = NewCard(code);
            PutSideScheme(c, "캠페인");
        }

        private void GmwRemoveRecordedCollectionCards(GmwCampaign save)
        {
            if (save.CollectionCards.Count == 0) return;
            foreach (PlayerState p in PlayersInPlayerOrder())
            {
                if (p.Defeated) continue;
                using (As(p))
                {
                    foreach (string code in save.CollectionCards)
                    {
                        foreach (List<Card> zone in new[] { p.Deck, p.Hand, p.Discard })
                        {
                            var match = zone.FirstOrDefault(x => x.Def.Code == code);
                            if (match == null) continue;
                            zone.Remove(match);
                            ResetCard(match);
                            match.Zone = Zone.Removed;
                            Say($"캠페인: 수집품에 있던 {Josa.QEul(match.Name)} 게임에서 제거합니다.");
                        }
                    }
                    // v3.15.17 — RunScenarioSetup(12~13단계)이 시작 손패 드로우(14단계 DrawRefill)보다
                    // 먼저 돈다. 셋업 중에는 손패가 비어 있어 여기서 DrawToMaxHand()를 부르면 6장을
                    // 미리 뽑고 뒤의 DrawRefill이 또 6장을 뽑아 12장이 된다. 손패가 있을 때만 보충한다.
                    if (Hand.Count > 0) DrawToMaxHand();
                }
            }
        }

        private void GmwCampaignHealthCarry()
        {
            if (!IsGmwCampaign || !IsExpertCampaignMode) return;   // v3.15.3
            GmwCampaign save = GmwSlot;
            if (save == null || save.PartyHp.Count == 0) return;
            for (int i = 0; i < PlayerCount; i++)
            {
                PlayerState p = Players[i];
                if (p == null || p.Identity == null || p.Defeated) continue;
                int recorded = i < save.PartyHp.Count ? save.PartyHp[i] : save.PartyHp[0];
                if (recorded < 0) continue;
                using (As(p))
                {
                    int hp = Math.Max(1, Math.Min(recorded, Identity.MaxHp));
                    Identity.Damage = Identity.MaxHp - hp;
                    Say($"익스퍼트 캠페인: {p.Label} 남은 체력 {hp}/{Identity.MaxHp} 로 시작합니다.");
                }
            }
            // v3.11 — 셋업 지시: 유닛 1개를 써서 인쇄 체력까지 회복(각 플레이어 선택).
            GmwV311OfferExpertHeal(save);
        }

        /// <summary>이 판에서 획득할 유닛과 그 내역(원작 룰북 VICTORY).</summary>
        public int GmwEarnedUnits(out List<string> notes)
        {
            notes = new List<string>();
            int units = 1;
            notes.Add("기본 +1");
            int victory = VictoryDisplay.Sum(c => GmwVictoryValue(c.Def.Code));
            int v = Math.Min(3, victory);
            if (v > 0) { units += v; notes.Add($"승리 영역 +{v}"); }
            switch (GmwScenarioKey)
            {
                case "drang":
                    if (Minions.Count == 0) { units++; notes.Add("하수인 없음 +1"); }
                    if (MainScheme != null && MainScheme.Def.Code == "16061b") { units++; notes.Add("메인 음모 1B +1"); }
                    break;
                case "collector1":
                    if (Collection.Count <= 1) { units++; notes.Add("수집품 1장 이하 +1"); }
                    if (Threat == 0) { units++; notes.Add("메인 음모 위협 0 +1"); }
                    break;
                case "collector2":
                    {
                        int art = VictoryDisplay.Count(c => GmwIsGalacticArtifact(c.Def.Code));
                        int bonus = art / 2;
                        if (bonus > 0) { units += bonus; notes.Add($"은하계 유물 2개당 +{bonus}"); }
                        break;
                    }
                case "nebula":
                    {
                        Card ship = GmwEnvironment("16093");
                        int ev = ship != null ? ship.Counters : 0;
                        if (ev <= 1) { units++; notes.Add("회피 카운터 1 이하 +1"); }
                        if (MainScheme != null && MainScheme.Def.Code == "16091b") { units++; notes.Add("메인 음모 1B +1"); }
                        break;
                    }
            }
            return units;
        }

        public static bool GmwIsGalacticArtifact(string code)
        {
            return code == "16127" || code == "16128" || code == "16129" || code == "16130";
        }

        /// <summary>카드의 승리 X 값. 은하계 유물(16127~16130)은 Victory 0이어도 승리 영역에 넣고,
        /// 그 외 카드의 0(default)은 승리 영역 대상이 아니다 — 구분은 GmwIsGalacticArtifact로 한다.</summary>
        public static int GmwVictoryValue(string code)
        {
            switch (code)
            {
                case "16178a": case "16178b":
                case "16179a": case "16179b":
                case "16180a": case "16180b":
                case "16181a": case "16181b":
                case "16182a": case "16182b":
                    return 1;
                case "16183":
                    return 2;
                case "16127": case "16128": case "16129": case "16130":
                    return 0;
                default:
                    return 0;
            }
        }

        /// <summary>격파된 카드를 승리 영역에 넣는다(승리 X 카드와 Victory 0 은하계 유물 16127~16130).</summary>
        public bool GmwTryScoreVictory(Card c)
        {
            if (c == null) return false;
            int v = GmwVictoryValue(c.Def.Code);
            // 유물은 Victory 0이어도 승리 영역행. default 0인 일반 카드는 여기서 걸러진다.
            if (v <= 0 && !GmwIsGalacticArtifact(c.Def.Code)) return false;
            // 봇 전 조합(2026-12-26) — 이미 승리 영역에 있어도 다른 구역 잔재를 걷어낸다(아래 RemoveCardFromAllZones).
            // 봇 전 조합(2026-12-26) — 부가 음모 버린 더미·조우 덱 등 다른 구역에
            // 남은 같은 인스턴스가 승리 영역과 겹치지 않게 전 구역에서 뺀다.
            RemoveCardFromAllZones(c);
            ResetCard(c);
            c.Zone = Zone.Victory;
            VictoryDisplay.Add(c);
            Say($"{Josa.QEul(c.Name)} 승리 영역에 넣습니다. (승리 {v})");
            Ui.Animate(AnimKind.Banner, null, "승리 " + v);
            return true;
        }

        /// <summary>
        /// 갤럭시 캠페인 승리 처리 — 유닛·기록을 저장하고 마켓 구매 창을 띄운다.
        /// RecordVictory 에서 일반 기록 뒤에 부른다.
        /// </summary>
        private void GmwRecordCampaignVictory()
        {
            if (!IsGmwCampaign || Progress == null || Scenario == null) return;
            try
            {
                int units = GmwEarnedUnits(out List<string> notes);
                var party = new List<int>();
                foreach (PlayerState p in Players)
                    party.Add(p.Identity != null && !p.Defeated ? Math.Max(0, p.Identity.MaxHp - p.Identity.Damage) : 0);
                string holder = "";
                foreach (PlayerState p in Players)
                    if (p.Identity != null && p.Identity.Attachments.Any(a => a.Def.Code == "16149")) holder = p.IdentityName;
                var collectionCards = Collection.Where(c => c.Def.Faction != Faction.Encounter).Select(c => c.Def.Code).ToList();
                var artifacts = VictoryDisplay.Where(c => GmwIsGalacticArtifact(c.Def.Code)).Select(c => c.Def.Code).ToList();
                Card ship = GmwEnvironment("16093");
                int ev = ship != null ? ship.Counters : 0;
                bool headhunter = VictoryDisplay.Any(c => c.Def.Code == "16183");
                var playerKeys = Players.Select(pl => CampaignPlayerKey(pl.Index)).ToList();
                // 셋업 회복 유닛 차감은 여기서 반영한다(스냅샷·마켓 잔액에 포함되도록
                // ApplyGmwVictory 전에). 버린 판에서는 차감되지 않아 재시작 때 다시 묻는다.
                CommitPendingGmwHealUnits(GmwSlot);
                GmwVictory gv = Progress.ApplyGmwVictory(Setup.HeroKey, Scenario, units, party,
                    collectionCards, artifacts, ev, holder, headhunter, PlayerCount > 1, playerKeys);
                if (!gv.Applied) return;
                Say($"갤럭시 캠페인: {gv.Stage}/5 단계 · 플레이어마다 유닛 +{units} ({string.Join(", ", notes)})");
                if (gv.Completed) Ui.Animate(AnimKind.BigBanner, null, "캠페인 완료!");
                // v3.11 — 익스퍼트 캠페인 승리 지시(시나리오별).
                GmwV311ExpertVictorySteps(GmwSlot);
                // 2026-12-26 — 마지막 시나리오를 깨면 캠페인이 자동 초기화되므로
                //  그 뒤 마켓에서 사도 남지 않는다. 완료 시에는 마켓을 열지 않는다.
                if (Progress.AutoSave)
                {
                    try { ProgressStore.Save(Progress); } catch { }
                    if (!gv.Completed) GmwOfferMarket(gv.UnitsTotal);
                    try { ProgressStore.Save(Progress); } catch { }
                }
                else if (!gv.Completed) GmwOfferMarket(gv.UnitsTotal);
            }
            catch (Exception ex)
            {
                Say("갤럭시 캠페인 기록 실패: " + ex.Message);
            }
        }

        /// <summary>승리 뒤 마켓 구매 — 플레이어마다 자기 유닛으로 자기 덱에 넣을 카드를 고른다.</summary>
        public void GmwOfferMarket(int unitsLeft)
        {
            GmwCampaign save = GmwSlot;
            if (save == null) return;
            foreach (PlayerState pl in Players.ToList())
            {
                string playerKey = CampaignPlayerKey(pl.Index);
                GmwPlayerRecord rec = save.RecordFor(playerKey);
                // 장바구니 방식(2026-12-27): 카드를 눌러 고르고, '그만 산다'를 누르면 고른 것들이 한꺼번에 구매된다.
                var cart = new List<string>();
                int guard = 0;
                while (guard++ < 60)
                {
                    int cartCost = cart.Sum(c => Progress.GmwMarketCost(c));
                    var pool = Progress.GmwMarketPool()
                        .Where(code => !(save.Market != null && save.Market.Contains(code)))
                        .Where(code => !save.Players.Values.Any(r => r != null && r.Market != null && r.Market.Contains(code)))
                        .Where(code => cart.Contains(code) || Progress.GmwMarketCost(code) <= rec.Units - cartCost)
                        .ToList();
                    if (pool.Count == 0) break;
                    var p = new ChoicePrompt
                    {
                        Title = "마켓",
                        Message = $"{pl.Label} — 유닛 {rec.Units} (고른 합계 {cartCost}) — 카드를 눌러 고르세요. '그만 산다'를 누르면 고른 카드가 구매됩니다.",
                        CancelLabel = "그만 산다",
                        AfterGame = true
                    };
                    p.PlayerIndex = pl.Index;
                    p.PlayerLabel = pl.Label;
                    foreach (string code in pool)
                    {
                        CardDef d = CardDatabase.Get(code);
                        string mark = cart.Contains(code) ? "✓ " : "";
                        p.Add(mark + d.Ko, code, $"유닛 {Progress.GmwMarketCost(code)} · {d.TypeName}" + (cart.Contains(code) ? " · 고른 카드 (다시 누르면 취소)" : ""));
                        p.Options[p.Options.Count - 1].CardCode = code;
                    }
                    int pick = Choose(p);
                    if (pick < 0 || pick >= pool.Count) break;
                    string chosen = pool[pick];
                    if (cart.Contains(chosen)) cart.Remove(chosen);
                    else cart.Add(chosen);
                }
                foreach (string code in cart)
                {
                    if (Progress.GmwBuyMarket(Setup.HeroKey, code, playerKey))
                        Say($"마켓: {Josa.Iga(pl.Label)} {Josa.Eul(CardDatabase.Get(code).Ko)} 구입했습니다. (남은 유닛 {rec.Units})");
                }
                if (rec.Market.Count > 0)
                    Say($"{pl.Label} 캠페인 마켓 카드: {string.Join(", ", rec.Market.Select(c => CardDatabase.Get(c).Ko))} · 남은 유닛 {rec.Units}");
            }
        }
    }
}
