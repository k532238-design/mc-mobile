using System;
using System.Collections.Generic;
using System.Linq;

namespace MarvelChampionsPC.Engine
{
    /// <summary>
    /// v3.0 — 매드 타이탄의 그림자 원작 캠페인.
    ///  · 영웅마다 하나의 저장 슬롯(2인은 1P 슬롯). 시나리오 5종을 순서대로.
    ///  · 캠페인 풀(코스모 · 보안 침해 · 샤와르마 · 블랙 스완 · 시스템 충격 · 노른 스톤 · 오딘)을 기록한다.
    ///  · 익스퍼트 캠페인: 남은 체력을 다음 시나리오로 이월(가속 토큰으로 회복 가능).
    /// 원작 룰북(mc21) CAMPAIGN INSTRUCTIONS 그대로.
    /// </summary>
    public sealed class MtsCampaign
    {
        /// <summary>클리어한 시나리오 수(0~5).</summary>
        public int Stage { get; set; }
        public bool Completed { get; set; }
        /// <summary>v3.11 — 익스퍼트 캠페인 패배(로키에게 패배).</summary>
        public bool Failed { get; set; }
        /// <summary>
        /// v3.15.3 — 이 캠페인을 '익스퍼트 캠페인 모드'로 하는가.
        /// 1단계(첫 빌런) 시작 때 한 번만 묻고 저장한다(빌런 난이도와 별개). null = 아직 정하지 않음.
        /// </summary>
        public bool? ExpertCampaign { get; set; }
        /// <summary>v3.16.40 — 캠페인 빌런 난이도 고정값(true=익스퍼트, false=스탠다드, null=아직 정하지 않음). 처음 시작 때 정해 캠페인 내내 유지한다.</summary>
        public bool? VillainExpert { get; set; }
        public bool Duo { get; set; }
        /// <summary>캠페인 풀 카드 코드(cosmo·security_breach·shawarma·black_swan·system_shock·norn_stone·odin).</summary>
        public List<string> Pool { get; set; } = new List<string>();
        /// <summary>타워 디펜스에서 어벤져스 타워가 손상 면이 되었는가.</summary>
        public bool TowerDamaged { get; set; }
        /// <summary>타노스 1B(인피니티 스톤)를 완료했는가.</summary>
        public bool InfinityStones1B { get; set; }
        /// <summary>익스퍼트 캠페인 플레이어별 남은 체력(1P, 2P).</summary>
        public List<int> PartyHp { get; set; } = new List<int>();
        public Dictionary<int, MtsSnapshot> Snapshots { get; set; } = new Dictionary<int, MtsSnapshot>();

        public MtsCampaign Clone()
        {
            var c = new MtsCampaign
            {
                Stage = Stage, Completed = Completed, Duo = Duo, Failed = Failed,
                ExpertCampaign = ExpertCampaign, VillainExpert = VillainExpert,
                Pool = new List<string>(Pool), TowerDamaged = TowerDamaged,
                InfinityStones1B = InfinityStones1B, PartyHp = new List<int>(PartyHp)
            };
            foreach (KeyValuePair<int, MtsSnapshot> kv in Snapshots)
                if (kv.Value != null) c.Snapshots[kv.Key] = kv.Value.Clone();
            return c;
        }
    }

    /// <summary>단계별 클리어 스냅샷.</summary>
    public sealed class MtsSnapshot
    {
        public int Stage { get; set; }
        public List<string> Pool { get; set; } = new List<string>();
        public bool TowerDamaged { get; set; }
        public bool InfinityStones1B { get; set; }
        public List<int> PartyHp { get; set; } = new List<int>();

        public MtsSnapshot Clone()
        {
            return new MtsSnapshot
            {
                Stage = Stage, Pool = new List<string>(Pool),
                TowerDamaged = TowerDamaged, InfinityStones1B = InfinityStones1B,
                PartyHp = new List<int>(PartyHp)
            };
        }
    }

    public sealed class MtsVictory
    {
        public bool Applied { get; set; }
        public int Stage { get; set; }
        public bool FirstClear { get; set; }
        public bool Completed { get; set; }
        public List<string> PoolAdded { get; } = new List<string>();
    }

    public sealed partial class ProgressData
    {
        /// <summary>영웅 키 → 매드 타이탄의 그림자 캠페인.</summary>
        public Dictionary<string, MtsCampaign> MtsCampaigns { get; set; } =
            new Dictionary<string, MtsCampaign>(StringComparer.Ordinal);
    }

    public sealed partial class Progress
    {
        public const string MtsCampaignKey = "mts";

        public MtsCampaign MtsOf(string heroKey)
        {
            if (string.IsNullOrEmpty(heroKey)) heroKey = "spider-man";
            if (!Data.MtsCampaigns.TryGetValue(heroKey, out MtsCampaign c) || c == null)
            {
                c = new MtsCampaign();
                Data.MtsCampaigns[heroKey] = c;
            }
            return c;
        }

        public MtsCampaign FindMts(string heroKey)
        {
            if (string.IsNullOrEmpty(heroKey)) return null;
            return Data.MtsCampaigns.TryGetValue(heroKey, out MtsCampaign c) ? c : null;
        }

        public int MtsStageOf(string heroKey)
        {
            MtsCampaign c = FindMts(heroKey);
            return c != null ? c.Stage : 0;
        }

        public bool IsMtsScenarioOpen(string heroKey, ScenarioInfo s)
        {
            if (s == null || s.CampaignKey != MtsCampaignKey) return false;
            MtsCampaign mt = FindMts(heroKey);
            // v3.16.11 — 패배해도 그 시나리오부터 다시 도전할 수 있다.
            if (!CampaignVisible(s)) return false;
            // v3.15.3 — 현재 진행 차례의 다음 단계만 열린다(이미 깬 단계는 잠김).
            return MtsStageOf(heroKey) + 1 == s.CampaignOrder;
        }

        public void ResetMts(string heroKey)
        {
            Data.MtsCampaigns[heroKey] = new MtsCampaign();
            ClearCampaignDuoHeroes(MtsCampaignKey, heroKey);
        }

        /// <summary>캠페인 승리를 기록한다. 순서대로 깼을 때만 단계가 오른다.</summary>
        public MtsVictory ApplyMtsVictory(string heroKey, ScenarioInfo s, List<string> poolAdd, bool towerDamaged,
                                          bool infinityStones1B, List<int> partyHp)
        {
            var result = new MtsVictory();
            if (s == null || s.CampaignKey != MtsCampaignKey) return result;
            MtsCampaign save = MtsOf(heroKey);
            int order = s.CampaignOrder;
            result.Stage = order;
            bool firstClear = order == save.Stage + 1;
            result.FirstClear = firstClear;
            if (firstClear) save.Stage = order;
            foreach (string code in poolAdd)
            {
                if (string.IsNullOrEmpty(code) || save.Pool.Contains(code)) continue;
                save.Pool.Add(code);
                result.PoolAdded.Add(code);
            }
            if (towerDamaged) save.TowerDamaged = true;
            if (infinityStones1B) save.InfinityStones1B = true;
            if (partyHp != null && partyHp.Count > 0) save.PartyHp = new List<int>(partyHp);
            // v3.15.3 — 스냅샷은 '이 단계를 깬 직후' 상태로 남긴다(레드 스컬·GMW 와 같은 규칙).
            //  전에는 단계를 올리기 전에 저장해, 초기화가 한 단계 더 되돌아갔다.
            if (firstClear)
                save.Snapshots[order] = new MtsSnapshot
                {
                    Stage = save.Stage,
                    Pool = new List<string>(save.Pool),
                    TowerDamaged = save.TowerDamaged,
                    InfinityStones1B = save.InfinityStones1B,
                    PartyHp = new List<int>(save.PartyHp)
                };
            // v3.7 (0-18) — 캠페인 완료는 **순서대로 5단계를 모두 깨고 이번에 5단계를 마쳤을 때만** 표시한다.
            //  (2번째 시나리오만 깬 판이 전체 완료로 보이던 표시 문제의 엔진 측 방어.)
            if (firstClear && save.Stage >= 5) save.Completed = true;
            result.Completed = save.Completed;
            result.Applied = true;
            return result;
        }

        private static int orDefault(int a, int b) => a > 0 ? a : Math.Max(0, b);
        /// <summary>k번 시나리오부터 되돌린다.</summary>
        public MtsCampaign RollbackMts(string heroKey, int stage)
        {
            MtsCampaign c = MtsOf(heroKey);
            if (stage < 1 || stage > c.Stage) return c;
            int target = stage - 1;
            foreach (int key in c.Snapshots.Keys.Where(k => k >= stage).ToList()) c.Snapshots.Remove(key);
            if (target <= 0)
            {
                Data.MtsCampaigns[heroKey] = new MtsCampaign();
                ClearCampaignDuoHeroes(MtsCampaignKey, heroKey);
                return Data.MtsCampaigns[heroKey];
            }
            if (c.Snapshots.TryGetValue(target, out MtsSnapshot snap) && snap != null)
            {
                c.Stage = target;   // v3.15.3 — 고른 단계 그대로(구형 스냅샷도 안전)
                c.Pool = new List<string>(snap.Pool);
                c.TowerDamaged = snap.TowerDamaged;
                c.InfinityStones1B = snap.InfinityStones1B;
                c.PartyHp = new List<int>(snap.PartyHp);
            }
            c.Completed = false;
            c.Failed = false;   // v3.15.3 — 초기화하면 패배 잠금도 풀린다
            return c;
        }

        /// <summary>캠페인 풀 코드의 표시 이름.</summary>
        public static string MtsPoolName(string code)
        {
            switch (code)
            {
                case "cosmo": return "코스모";
                case "security_breach": return "보안 침해";
                case "shawarma": return "샤와르마";
                case "black_swan": return "블랙 스완";
                case "system_shock": return "시스템 충격";
                case "norn_stone": return "노른 스톤";
                case "odin": return "오딘";
                default: return code;
            }
        }
    }

    public sealed partial class Game
    {
        /// <summary>이 판에서 격파한 캠페인 부가 음모(추적용).</summary>
        public readonly HashSet<string> MtsDefeatedSchemes = new HashSet<string>();
        public MtsCampaign MtsSlot => Progress != null && Setup != null ? Progress.FindMts(Setup.HeroKey) : null;

        /// <summary>캠페인 셋업 — 원작 CAMPAIGN INSTRUCTIONS 의 SETUP 지시.</summary>
        private void MtsApplyCampaignSetup()
        {
            if (!IsMtsCampaign || Progress == null || Setup == null) return;
            MtsCampaign save = Progress.MtsOf(Setup.HeroKey);
            if (save == null) return;
            PlayerState first = FirstPlayer;
            switch (MtsKey)
            {
                case "ebony_maw":
                    MtsCampaignSideSchemeInPlay("21180a", "캠페인: 착륙장 사수");
                    MtsCampaignShuffleIntoEncounter("21181", "캠페인: 보안 침해");
                    break;
                case "tower_defense":
                    MtsCampaignSideSchemeInPlay("21182a", "캠페인: 샤와르마 가게를 지켜라");
                    if (save.Pool.Contains("security_breach"))
                        MtsCampaignShuffleIntoEncounter("21181", "캠페인: 보안 침해");
                    break;
                case "thanos":
                    MtsCampaignSideSchemeInPlay("21184a", "캠페인: 생크추어리 컴퓨터 해킹");
                    if (save.Pool.Contains("cosmo"))
                        MtsCampaignAllyInPlay("21180b", first, "캠페인: 코스모");
                    if (save.Pool.Contains("security_breach"))
                        MtsCampaignShuffleIntoEncounter("21181", "캠페인: 보안 침해");
                    if (save.Pool.Contains("shawarma"))
                        MtsCampaignShuffleIntoDecks("21183", "캠페인: 샤와르마");
                    if (save.Pool.Contains("black_swan"))
                    {
                        using (As(first))
                        {
                            Card swan = NewCard("21182b");
                            PutMinion(swan, false);   // v3.15.8 — 캠페인 셋업: 놓기
                            if (Minions.Contains(swan))
                            {
                                swan.EngagedWith = first;
                                Say("캠페인: 블랙 스완이 첫 번째 플레이어와 교전합니다.");
                            }
                        }
                    }
                    if (save.TowerDamaged)
                    {
                        foreach (PlayerState p in PlayersInPlayerOrder())
                        {
                            if (p.Defeated || GameEnded) continue;
                            using (As(p)) { Say($"캠페인: 손상된 어벤져스 타워 → {p.Label}에게 피해 3점"); DealDamage(p.Identity, 3, false, "캠페인: 어벤져스 타워", true); }
                        }
                    }
                    break;
                case "hela":
                    MtsCampaignSideSchemeInPlay("21186a", "캠페인: 노른 스톤 찾기");
                    MtsCampaignShuffleIntoEncounter("21188", "캠페인: 소환되어 돌아가다");
                    if (save.Pool.Contains("shawarma")) MtsCampaignShuffleIntoDecks("21183", "캠페인: 샤와르마");
                    if (save.Pool.Contains("system_shock")) MtsCampaignShuffleIntoDecks("21185", "캠페인: 시스템 충격");
                    if (save.InfinityStones1B) MtsCampaignDiscardTopHalf("캠페인: 인피니티 스톤 1B 완료");
                    break;
                case "loki":
                    MtsCampaignSideSchemeInPlay("21189a", "캠페인: 던전을 열어라");
                    MtsCampaignShuffleIntoEncounter("21188", "캠페인: 소환되어 돌아가다");
                    if (save.Pool.Contains("shawarma")) MtsCampaignShuffleIntoDecks("21183", "캠페인: 샤와르마");
                    if (save.Pool.Contains("system_shock")) MtsCampaignShuffleIntoDecks("21185", "캠페인: 시스템 충격");
                    if (save.InfinityStones1B) MtsCampaignDiscardTopHalf("캠페인: 인피니티 스톤 1B 완료");
                    if (save.Pool.Contains("norn_stone"))
                    {
                        foreach (PlayerState p in PlayersInPlayerOrder())
                        {
                            if (p.Defeated) continue;
                            using (As(p))
                            {
                                Card norn = NewCard("21187a");
                                norn.Zone = Zone.Play;
                                norn.FaceDown = false;   // 셋업 면(21187a)이 앞면이다
                                p.Play.Add(norn);
                                Say($"{p.Label}: 캠페인 — 노른 스톤을 셋업 면으로 놓습니다.");
                            }
                        }
                    }
                    if (save.Pool.Contains("odin"))
                    {
                        Card odin = NewCard("21139b");
                        odin.Zone = Zone.Play;
                        odin.MaxHp = odin.Def.Hp;
                        odin.Owner = first;
                        first.Play.Add(odin);
                        // 웨이브4 재검사 D — 캠페인 오딘도 플레이를 떠날 때 게임에서
                        // 제거되도록 포인터를 연결한다.
                        MtsOdin = odin;
                        Say("캠페인: 오딘 (왕)이 플레이 영역에 있습니다.");
                    }
                    break;
            }
            MtsCampaignHealthCarry();
            Ui.Refresh();
        }

        private void MtsCampaignSideSchemeInPlay(string code, string reason)
        {
            Card c = MtsTakeSetAside(code) ?? (CardDatabase.All.ContainsKey(code) ? NewCard(code) : null);
            if (c == null) return;
            PutSideScheme(c, reason, false);   // v3.15.8 — 캠페인 셋업: 놓기
        }

        private void MtsCampaignShuffleIntoEncounter(string code, string reason)
        {
            if (!CardDatabase.All.ContainsKey(code)) return;
            Card c = SetAside.FirstOrDefault(x => x.Def.Code == code);
            if (c == null) c = EncounterDeck.FirstOrDefault(x => x.Def.Code == code);
            if (c == null) c = NewCard(code);
            if (c.Zone == Zone.SetAside) SetAside.Remove(c);
            if (c.Zone == Zone.EncounterDeck) EncounterDeck.Remove(c);
            c.Zone = Zone.EncounterDeck;
            EncounterDeck.Add(c);
            Shuffle(EncounterDeck);
            Say($"{reason}: 조우 덱에 섞습니다.");
        }

        private void MtsCampaignShuffleIntoDecks(string code, string reason)
        {
            if (!CardDatabase.All.ContainsKey(code)) return;
            foreach (PlayerState p in PlayersInPlayerOrder())
            {
                if (p.Defeated) continue;
                using (As(p))
                {
                    Card c = NewCard(code);
                    c.Zone = Zone.Deck;
                    Deck.Add(c);
                    Shuffle(Deck);
                    Say($"{reason}: {p.Label}의 덱에 1장 섞습니다.");
                }
            }
        }

        private void MtsCampaignDiscardTopHalf(string reason)
        {
            foreach (PlayerState p in PlayersInPlayerOrder())
            {
                if (p.Defeated) continue;
                using (As(p))
                {
                    int half = Deck.Count / 2;
                    Say($"{reason}: {p.Label}은 덱 위쪽 절반({half}장)을 버립니다.");
                    DiscardTopCards(half, reason);
                }
            }
        }

        private void MtsCampaignAllyInPlay(string code, PlayerState owner, string reason)
        {
            if (!CardDatabase.All.ContainsKey(code) || owner == null) return;
            // v3.7 (4-4) — 같은 동료가 이미 플레이 영역에 있으면 한 장만 둔다(코스모 2장 버그).
            if (AllPlay.Any(x => x.Def != null && x.Def.Code == code)) return;
            Card c = NewCard(code);
            c.Zone = Zone.Play;
            c.MaxHp = c.Def.Hp;
            c.Owner = owner;
            owner.Play.Add(c);
            Say($"{reason}: {owner.Label}의 조종으로 플레이 영역에 놓습니다.");
        }

        /// <summary>익스퍼트 캠페인 체력 이월.</summary>
        private void MtsCampaignHealthCarry()
        {
            if (!IsMtsCampaign || !IsExpertCampaignMode) return;   // v3.15.3
            // 시나리오 구성 전수조사 구간4 — 체력 이월 지시는 시나리오 #2~#5
            // 캠페인 셋업에만 있다. 기록 체력이 남아 있어도 #1 에보니 모에서는
            // 적용하지 않는다(구간6 사악한 동기·구간7 뮤턴트 제네시스와 같은 패턴).
            if (Scenario == null || Scenario.CampaignOrder < 2) return;
            MtsCampaign save = MtsSlot;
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
            MtsV311ExpertHeal(save);
        }

        /// <summary>승리 시 이번 판이 캠페인 풀에 넣는 카드.</summary>
        public List<string> MtsEarnedPool(out bool towerDamaged, out bool stones1B, out List<int> partyHp)
        {
            var add = new List<string>();
            towerDamaged = false;
            stones1B = false;
            partyHp = new List<int>();
            foreach (PlayerState p in Players)
                partyHp.Add(p.Identity != null && !p.Defeated ? Math.Max(0, p.Identity.MaxHp - p.Identity.Damage) : 0);
            switch (MtsKey)
            {
                case "ebony_maw":
                    if (MtsDefeatedSchemes.Contains("21180a")) add.Add("cosmo");
                    if (MtsMainOneCompleted) add.Add("security_breach");
                    break;
                case "tower_defense":
                    if (MtsDefeatedSchemes.Contains("21182a")) add.Add("shawarma");
                    if (!VictoryDisplay.Any(c => c.Def != null && c.Def.Code == "21182b")) add.Add("black_swan");
                    towerDamaged = TdTower != null && TdTower.Def.Code == "21100";
                    break;
                case "thanos":
                    if (!VictoryDisplay.Any(c => c.Def != null && c.Def.Code == "21184b")) add.Add("system_shock");
                    stones1B = MtsMainOneCompleted;
                    break;
                case "hela":
                    if (MtsDefeatedSchemes.Contains("21186a")) add.Add("norn_stone");
                    if (VictoryDisplay.Any(c => c.Def != null && c.Def.Code == "21186b")) add.Add("odin");
                    break;
            }
            return add;
        }

        /// <summary>1B(메인 음모 1단계)를 완료했는가.</summary>
        public bool MtsMainOneCompleted => MainStageIndex >= 1;

        /// <summary>캠페인 승리 기록 — RecordVictory 뒤에 부른다.</summary>
        private void MtsRecordCampaignVictory()
        {
            if (!IsMtsCampaign || Progress == null || Scenario == null) return;
            try
            {
                bool towerDamaged, stones1B;
                List<int> partyHp;
                List<string> add = MtsEarnedPool(out towerDamaged, out stones1B, out partyHp);
                MtsVictory gv = Progress.ApplyMtsVictory(Setup.HeroKey, Scenario, add, towerDamaged, stones1B, partyHp);
                if (!gv.Applied) return;
                string names = add.Count > 0
                    ? string.Join(", ", add.Select(Progress.MtsPoolName))
                    : "없음";
                Say($"매드 타이탄 캠페인: {gv.Stage}/5 단계 · 풀 추가 [{names}]");
                if (!string.IsNullOrEmpty(Setup.HeroKey) && Progress.AutoSave)
                {
                    try { ProgressStore.Save(Progress); } catch { }
                }
                if (gv.Completed) Ui.Animate(AnimKind.BigBanner, null, "캠페인 완료!");
            }
            catch (Exception ex)
            {
                Say("매드 타이탄 캠페인 기록 실패: " + ex.Message);
            }
        }
    }
}
