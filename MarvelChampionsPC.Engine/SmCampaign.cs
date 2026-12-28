using System;
using System.Collections.Generic;
using System.Linq;

namespace MarvelChampionsPC.Engine
{
    /// <summary>
    /// v3.3 — 사악한 동기 원작 캠페인.
    ///  · 영웅마다 저장 슬롯 하나(2인은 1P 슬롯).
    ///  · S.H.I.E.L.D. 평판 트랙(노드) · 사회봉사(부가 음모 5종) · 밀고자 · S.H.I.E.L.D. 기술 8종(a/b).
    ///  · 익스퍼트 캠페인은 남은 체력을 다음 시나리오로 이월한다.
    /// 원작 룰북(mc27) CAMPAIGN INSTRUCTIONS 를 옮겼다.
    /// </summary>
    public sealed class SmCampaign
    {
        /// <summary>클리어한 시나리오 수(0~5).</summary>
        public int Stage { get; set; }
        public bool Completed { get; set; }
        /// <summary>v3.11 — 익스퍼트 캠페인 패배(베놈 고블린에게 패배).</summary>
        public bool Failed { get; set; }
        /// <summary>
        /// v3.15.3 — 이 캠페인을 '익스퍼트 캠페인 모드'로 하는가.
        /// 1단계(첫 빌런) 시작 때 한 번만 묻고 저장한다(빌런 난이도와 별개). null = 아직 정하지 않음.
        /// </summary>
        public bool? ExpertCampaign { get; set; }
        /// <summary>v3.16.40 — 캠페인 빌런 난이도 고정값(true=익스퍼트, false=스탠다드, null=아직 정하지 않음). 처음 시작 때 정해 캠페인 내내 유지한다.</summary>
        public bool? VillainExpert { get; set; }
        public bool Duo { get; set; }
        /// <summary>평판 트랙에 표시한 노드 수.</summary>
        public int Reputation { get; set; }
        /// <summary>사회봉사에서 이미 기록한 부가 음모 코드(176~180).</summary>
        public List<string> CommunityService { get; set; } = new List<string>();
        /// <summary>미스테리오 승리 때 기록한 [[환영]] 카드 수(시니스터 식스의 끝의 빛 위협).</summary>
        public int WakingNightmare { get; set; }
        /// <summary>시니스터 식스에서 살아남은(플레이 영역에 있던) 빌런 이름.</summary>
        public List<string> LastOnesStanding { get; set; } = new List<string>();
        /// <summary>평판으로 기록한 Osborn Tech 장착물 코드.</summary>
        public List<string> OsbornTech { get; set; } = new List<string>();
        /// <summary>플레이어별 S.H.I.E.L.D. 기술 카드 코드(27182a~27189a).</summary>
        public Dictionary<int, string> ShieldTech { get; set; } = new Dictionary<int, string>();
        public List<int> PartyHp { get; set; } = new List<int>();
        /// <summary>평판 17 노드 'Planning Ahead'에 기록한 카드 코드(플레이어 자리 순서, 빈 문자열=미기록).</summary>
        public List<string> PlanningAhead { get; set; } = new List<string>();
        /// <summary>평판 9 노드 '성향 우대'에 기록한 성향 카드 코드(플레이어 자리 순서, 빈 문자열=미기록).</summary>
        public List<string> AspectFavor { get; set; } = new List<string>();
        public Dictionary<int, SmSnapshot> Snapshots { get; set; } = new Dictionary<int, SmSnapshot>();

        // PlanningAhead·AspectFavor 는 Progress.cs 저장 형식에 전용 필드가 없어(그 파일은
        // 이번 구간 수정 범위 밖), 이미 저장되는 CommunityService 목록에 접두사 항목으로
        // 함께 실어 보낸다. 사회봉사 후보 판정은 27176~27180 코드만 보므로 섞이지 않고,
        // 스냅샷·롤백도 CommunityService 를 통째로 복사하므로 기록이 함께 되돌아간다.
        // TODO: Progress.cs 에 planningAhead·aspectFavor 전용 필드가 생기면 이 미러를 걷어낸다.
        private const string PlanRecordPrefix = "smrep:plan:";
        private const string AspectRecordPrefix = "smrep:aspect:";

        /// <summary>저장본에서 불러온 접두사 항목으로 PlanningAhead·AspectFavor 를 채운다.</summary>
        public void LoadReputationRecords()
        {
            foreach (string entry in CommunityService)
            {
                if (entry == null) continue;
                if (entry.StartsWith(PlanRecordPrefix, StringComparison.Ordinal))
                    LoadRecord(PlanningAhead, entry.Substring(PlanRecordPrefix.Length));
                else if (entry.StartsWith(AspectRecordPrefix, StringComparison.Ordinal))
                    LoadRecord(AspectFavor, entry.Substring(AspectRecordPrefix.Length));
            }
        }

        private static void LoadRecord(List<string> list, string rest)
        {
            int colon = rest.IndexOf(':');
            if (colon <= 0) return;
            if (!int.TryParse(rest.Substring(0, colon), out int idx) || idx < 0 || idx > 3) return;
            string code = rest.Substring(colon + 1);
            if (string.IsNullOrEmpty(code)) return;
            while (list.Count <= idx) list.Add("");
            if (string.IsNullOrEmpty(list[idx])) list[idx] = code;
        }

        /// <summary>PlanningAhead·AspectFavor 를 CommunityService 접두사 항목으로 다시 쓴다.</summary>
        public void SyncReputationRecords()
        {
            CommunityService.RemoveAll(e => e != null &&
                (e.StartsWith(PlanRecordPrefix, StringComparison.Ordinal) ||
                 e.StartsWith(AspectRecordPrefix, StringComparison.Ordinal)));
            for (int i = 0; i < PlanningAhead.Count; i++)
                if (!string.IsNullOrEmpty(PlanningAhead[i]))
                    CommunityService.Add(PlanRecordPrefix + i + ":" + PlanningAhead[i]);
            for (int i = 0; i < AspectFavor.Count; i++)
                if (!string.IsNullOrEmpty(AspectFavor[i]))
                    CommunityService.Add(AspectRecordPrefix + i + ":" + AspectFavor[i]);
        }

        public SmCampaign Clone()
        {
            var c = new SmCampaign
            {
                Stage = Stage, Completed = Completed, Duo = Duo, Failed = Failed, Reputation = Reputation,
                ExpertCampaign = ExpertCampaign, VillainExpert = VillainExpert,
                CommunityService = new List<string>(CommunityService),
                WakingNightmare = WakingNightmare,
                LastOnesStanding = new List<string>(LastOnesStanding),
                OsbornTech = new List<string>(OsbornTech),
                PlanningAhead = new List<string>(PlanningAhead),
                AspectFavor = new List<string>(AspectFavor),
                PartyHp = new List<int>(PartyHp)
            };
            foreach (KeyValuePair<int, string> kv in ShieldTech) c.ShieldTech[kv.Key] = kv.Value;
            foreach (KeyValuePair<int, SmSnapshot> kv in Snapshots)
                if (kv.Value != null) c.Snapshots[kv.Key] = kv.Value.Clone();
            return c;
        }
    }

    public sealed class SmSnapshot
    {
        public int Stage { get; set; }
        public int Reputation { get; set; }
        public int WakingNightmare { get; set; }
        public List<string> CommunityService { get; set; } = new List<string>();
        public List<string> LastOnesStanding { get; set; } = new List<string>();
        public List<string> OsbornTech { get; set; } = new List<string>();
        public List<int> PartyHp { get; set; } = new List<int>();

        public SmSnapshot Clone()
        {
            return new SmSnapshot
            {
                Stage = Stage, Reputation = Reputation, WakingNightmare = WakingNightmare,
                CommunityService = new List<string>(CommunityService),
                LastOnesStanding = new List<string>(LastOnesStanding),
                OsbornTech = new List<string>(OsbornTech),
                PartyHp = new List<int>(PartyHp)
            };
        }
    }

    public sealed class SmVictory
    {
        public bool Applied { get; set; }
        public int Stage { get; set; }
        public bool FirstClear { get; set; }
        public bool Completed { get; set; }
        public int ReputationGained { get; set; }
        public List<string> Conditions { get; } = new List<string>();
    }

    public sealed partial class ProgressData
    {
        /// <summary>영웅 키 → 사악한 동기 캠페인.</summary>
        public Dictionary<string, SmCampaign> SmCampaigns { get; set; } =
            new Dictionary<string, SmCampaign>(StringComparer.Ordinal);
    }

    public sealed partial class Progress
    {
        public const string SmCampaignKey = "sm";

        public SmCampaign SmOf(string heroKey)
        {
            if (string.IsNullOrEmpty(heroKey)) heroKey = "spider-man";
            if (!Data.SmCampaigns.TryGetValue(heroKey, out SmCampaign c) || c == null)
            {
                c = new SmCampaign();
                Data.SmCampaigns[heroKey] = c;
            }
            return c;
        }

        public SmCampaign FindSm(string heroKey)
        {
            if (string.IsNullOrEmpty(heroKey)) return null;
            return Data.SmCampaigns.TryGetValue(heroKey, out SmCampaign c) ? c : null;
        }

        public int SmStageOf(string heroKey)
        {
            SmCampaign c = FindSm(heroKey);
            return c != null ? c.Stage : 0;
        }

        public bool IsSmScenarioOpen(string heroKey, ScenarioInfo s)
        {
            if (s == null || s.CampaignKey != SmCampaignKey) return false;
            SmCampaign sm = FindSm(heroKey);
            // v3.16.11 — 패배해도 그 시나리오부터 다시 도전할 수 있다.
            if (!CampaignVisible(s)) return false;
            // v3.15.3 — 현재 진행 차례의 다음 단계만 열린다(이미 깬 단계는 잠김).
            return SmStageOf(heroKey) + 1 == s.CampaignOrder;
        }

        public void ResetSm(string heroKey)
        {
            Data.SmCampaigns[heroKey] = new SmCampaign();
            ClearCampaignDuoHeroes(SmCampaignKey, heroKey);
        }

        public SmVictory ApplySmVictory(string heroKey, ScenarioInfo s, int reputation, List<string> conditions,
                                        string communityService, int wakingNightmare, List<string> lastOnesStanding,
                                        List<string> osbornTech, List<int> partyHp)
        {
            var result = new SmVictory();
            if (s == null || s.CampaignKey != SmCampaignKey) return result;
            SmCampaign save = SmOf(heroKey);
            int order = s.CampaignOrder;
            result.Stage = order;
            bool firstClear = order == save.Stage + 1;
            result.FirstClear = firstClear;
            if (firstClear) save.Stage = order;
            save.Reputation += Math.Max(0, reputation);
            result.ReputationGained = reputation;
            result.Conditions.AddRange(conditions);
            if (!string.IsNullOrEmpty(communityService) && !save.CommunityService.Contains(communityService))
                save.CommunityService.Add(communityService);
            if (wakingNightmare >= 0) save.WakingNightmare = wakingNightmare;
            if (lastOnesStanding != null && lastOnesStanding.Count > 0)
                save.LastOnesStanding = new List<string>(lastOnesStanding);
            if (osbornTech != null)
                foreach (string code in osbornTech)
                    if (!save.OsbornTech.Contains(code)) save.OsbornTech.Add(code);
            if (partyHp != null && partyHp.Count > 0) save.PartyHp = new List<int>(partyHp);
            // 평판 노드 기록(성향 우대·Planning Ahead)을 스냅샷에 함께 남긴다.
            save.SyncReputationRecords();
            // v3.15.3 — 스냅샷은 '이 단계를 깬 직후' 상태로 남긴다(레드 스컬·GMW 와 같은 규칙).
            //  전에는 단계를 올리기 전에 저장해, 초기화가 한 단계 더 되돌아갔다.
            if (firstClear)
                save.Snapshots[order] = new SmSnapshot
                {
                    Stage = save.Stage,
                    Reputation = save.Reputation,
                    WakingNightmare = save.WakingNightmare,
                    CommunityService = new List<string>(save.CommunityService),
                    LastOnesStanding = new List<string>(save.LastOnesStanding),
                    OsbornTech = new List<string>(save.OsbornTech),
                    PartyHp = new List<int>(save.PartyHp)
                };
            // v3.7 (0-18) — 캠페인 완료는 순서대로 5단계를 모두 깬 판에서만 표시한다.
            if (firstClear && save.Stage >= 5) save.Completed = true;
            result.Completed = save.Completed;
            result.Applied = true;
            return result;
        }

        public SmCampaign RollbackSm(string heroKey, int stage)
        {
            SmCampaign c = SmOf(heroKey);
            if (stage < 1 || stage > c.Stage) return c;
            int target = stage - 1;
            foreach (int key in c.Snapshots.Keys.Where(k => k >= stage).ToList()) c.Snapshots.Remove(key);
            if (target <= 0)
            {
                Data.SmCampaigns[heroKey] = new SmCampaign();
                ClearCampaignDuoHeroes(SmCampaignKey, heroKey);
                return Data.SmCampaigns[heroKey];
            }
            if (c.Snapshots.TryGetValue(target, out SmSnapshot snap) && snap != null)
            {
                c.Stage = target;   // v3.15.3 — 고른 단계 그대로(구형 스냅샷도 안전)
                c.Reputation = snap.Reputation;
                c.WakingNightmare = snap.WakingNightmare;
                c.CommunityService = new List<string>(snap.CommunityService);
                c.LastOnesStanding = new List<string>(snap.LastOnesStanding);
                c.OsbornTech = new List<string>(snap.OsbornTech);
                c.PartyHp = new List<int>(snap.PartyHp);
                // 평판 노드 기록은 CommunityService 접두사 항목으로 함께 되돌아온다.
                c.PlanningAhead.Clear();
                c.AspectFavor.Clear();
                c.LoadReputationRecords();
            }
            c.Completed = false;
            c.Failed = false;   // v3.15.3 — 초기화하면 패배 잠금도 풀린다
            return c;
        }

        public static string SmPoolName(string code)
        {
            switch (code)
            {
                case "27176": return "골목 강도";
                case "27177": return "나무 위의 고양이";
                case "27178": return "부하들의 강도";
                case "27179": return "탈선";
                case "27180": return "잔해 구조";
                default: return code;
            }
        }
    }

    public sealed partial class Game
    {
        /// <summary>이번 판 사회봉사 부가 음모(캠페인).</summary>
        public string SmCommunityServiceCode { get; private set; }
        /// <summary>공개적 분노 환경(캠페인).</summary>
        public Card SmBadPublicity { get; private set; }

        public SmCampaign SmSlot => Progress != null && Setup != null ? Progress.FindSm(Setup.HeroKey) : null;

        private static readonly string[] SmCommunityCodes = { "27176", "27177", "27178", "27179", "27180" };
        private static readonly string[] SmShieldTechCodes =
            { "27182a", "27183a", "27184a", "27185a", "27186a", "27187a", "27188a", "27189a" };
        private static readonly string[] SmOsbornTechCodes =
            { "27147", "27148", "27149", "27150", "27151", "27152" };

        /// <summary>평판 트랙 상자가 붙은 노드(규칙서 22쪽). 왼쪽=즉시/셋업, 오른쪽=매 셋업.</summary>
        public static readonly int[] SmReputationNodes = { 1, 5, 9, 13, 17, 21, 25 };

        /// <summary>평판 5 노드 — 이번 셋업에서 추가 멀리건을 1회 더 할 수 있는가(Menu 가 읽는다).</summary>
        public bool SmExtraMulliganAvailable { get; private set; }

        // 평판 5 노드 오른쪽 상자(메인 음모 위협 1)는 셋업 중에 놓으면 뒤이어 도는
        // V36PlaceMainSchemeStartThreat 가 시작 위협으로 덮어써 사라진다. 그래서
        // 베놈 고블린이 아닌 시나리오에서는 지연해 두고, NewGame 이 끝난 뒤
        // Menu 가 SmApplyPendingSetupThreat() 로 놓는다(멀리건 전이라 화면에는 보인다).
        private int _smPendingReputationThreat;

        /// <summary>지연해 둔 평판 위협을 놓는다(한 번만).</summary>
        public void SmApplyPendingSetupThreat()
        {
            if (_smPendingReputationThreat <= 0 || GameEnded || MainScheme == null) return;
            int n = _smPendingReputationThreat;
            _smPendingReputationThreat = 0;
            // 원래는 손패를 뽑기 전 셋업이라 위협 방지 난입이 열리지 않는다.
            PlaceThreat(MainScheme, n, "평판 트랙", allowInterrupt: false);
        }

        /// <summary>선 플레이어부터 도는 플레이어 순서.</summary>
        public List<PlayerState> SmPlayersInOrder()
        {
            var list = new List<PlayerState>();
            if (Players.Count == 0) return list;
            int first = Math.Max(0, Math.Min(Players.Count - 1, FirstPlayerIndex));
            for (int i = 0; i < Players.Count; i++) list.Add(Players[(first + i) % Players.Count]);
            return list;
        }

        private static string SmRecordedCode(List<string> list, int idx)
        {
            return list != null && idx >= 0 && idx < list.Count && !string.IsNullOrEmpty(list[idx])
                ? list[idx] : null;
        }

        private static void SmSetRecordedCode(List<string> list, int idx, string code)
        {
            while (list.Count <= idx) list.Add("");
            list[idx] = code ?? "";
        }

        /// <summary>평판으로 기록해야 하는 오스본 기술 장수(노드 1·13·21 오른쪽).</summary>
        private static int SmExpectedOsbornCount(int reputation)
        {
            return (reputation >= 1 ? 1 : 0) + (reputation >= 13 ? 1 : 0) + (reputation >= 21 ? 1 : 0);
        }

        private int SmChooseCode(string title, string message, PlayerState p,
                                 List<CardDef> defs, bool afterGame)
        {
            var q = new ChoicePrompt
            {
                Title = title, Message = message, Cancelable = false, AfterGame = afterGame,
                PlayerIndex = p != null ? p.Index : -1,
                PlayerLabel = p != null ? p.Label : ""
            };
            foreach (CardDef d in defs) q.Add(d.Ko, d.Code);
            int i = Choose(q);
            return i >= 0 && i < defs.Count ? i : 0;
        }

        /// <summary>노드 1 왼쪽 — 무작위 S.H.I.E.L.D. 기술 3장 중 1장을 골라 기록한다.</summary>
        private bool SmChooseShieldTech(SmCampaign save, PlayerState p, bool afterGame)
        {
            if (save.ShieldTech.TryGetValue(p.Index, out string cur) && !string.IsNullOrEmpty(cur))
                return false;   // 이미 기록됨(기존 세이브에서 메뉴로 골라 둔 경우 포함)
            var used = new HashSet<string>(save.ShieldTech.Values.Where(c => !string.IsNullOrEmpty(c)));
            var pool = SmShieldTechCodes.Where(c => !used.Contains(c) && CardDatabase.All.ContainsKey(c)).ToList();
            if (pool.Count == 0) return false;
            // 무작위 3장 제시(남은 기술이 3장 미만이면 전부).
            for (int i = pool.Count - 1; i > 0; i--)
            {
                int j = Rng.Next(i + 1);
                string t = pool[i]; pool[i] = pool[j]; pool[j] = t;
            }
            var offer = pool.Take(3).Select(c => CardDatabase.Get(c)).ToList();
            int pick = SmChooseCode("평판 1 — S.H.I.E.L.D. 기술",
                $"{p.Label}: 무작위로 받은 S.H.I.E.L.D. 기술 3장 중 1장을 골라 기록합니다. " +
                "다음 시나리오부터 매 셋업에 플레이 영역에 놓입니다.", p, offer, afterGame);
            save.ShieldTech[p.Index] = offer[pick].Code;
            Say($"평판 1: {Josa.Iga(p.Label)} S.H.I.E.L.D. 기술 {Josa.QEul(offer[pick].Ko)} 기록했습니다.");
            return true;
        }

        /// <summary>노드 9 왼쪽 — 아무 성향 카드 1종을 골라 기록한다(셋업 때 최대 매수까지 덱에 추가).</summary>
        private bool SmChooseAspectFavor(SmCampaign save, PlayerState p, bool afterGame)
        {
            if (SmRecordedCode(save.AspectFavor, p.Index) != null) return false;
            var factions = new[]
            {
                Faction.Aggression, Faction.Justice, Faction.Leadership,
                Faction.Protection, Faction.Pool
            };
            string[] factionKo = { "공격", "정의", "리더십", "보호", "풀" };
            var pool = CardDatabase.All.Values
                .Where(d => factions.Contains(d.Faction) && d.Cost >= 0 && !d.Linked &&
                            (d.Kind == CardType.Ally || d.Kind == CardType.Event ||
                             d.Kind == CardType.Upgrade || d.Kind == CardType.Support ||
                             d.Kind == CardType.Resource || d.Kind == CardType.PlayerSideScheme))
                .GroupBy(d => string.IsNullOrEmpty(d.En) ? d.Code : d.En)
                .Select(g => g.OrderBy(d => d.Code).First())
                .ToList();
            if (pool.Count == 0) return false;
            var fq = new ChoicePrompt
            {
                Title = "평판 9 — 성향 우대",
                Message = $"{p.Label}: 어느 성향에서 고를까요? 고른 카드는 다음 시나리오부터 " +
                          "매 셋업에 최대 매수까지 덱에 추가됩니다.",
                Cancelable = false, AfterGame = afterGame,
                PlayerIndex = p.Index, PlayerLabel = p.Label
            };
            foreach (string f in factionKo) fq.Add(f);
            int fi = Choose(fq);
            if (fi < 0 || fi >= factions.Length) fi = 0;
            var cards = pool.Where(d => d.Faction == factions[fi])
                .OrderBy(d => d.Cost).ThenBy(d => d.Ko).ToList();
            if (cards.Count == 0) cards = pool.OrderBy(d => d.Ko).ToList();
            var q = new ChoicePrompt
            {
                Title = "평판 9 — 성향 우대",
                Message = $"{p.Label}: 기록할 성향 카드 1종을 고릅니다.",
                Cancelable = false, AfterGame = afterGame,
                PlayerIndex = p.Index, PlayerLabel = p.Label
            };
            foreach (CardDef d in cards) q.Add($"{d.Ko} (비용 {d.Cost})", d.Code);
            int idx = Choose(q);
            if (idx < 0 || idx >= cards.Count) idx = 0;
            SmSetRecordedCode(save.AspectFavor, p.Index, cards[idx].Code);
            Say($"평판 9: {Josa.Iga(p.Label)} 성향 우대로 {Josa.QEul(cards[idx].Ko)} 기록했습니다.");
            return true;
        }

        /// <summary>노드 17 왼쪽 — 카드 1장을 기록한다(셋업 때 덱·버린 더미에서 찾아 손에).</summary>
        private bool SmChoosePlanningAhead(SmCampaign save, PlayerState p, bool afterGame)
        {
            if (SmRecordedCode(save.PlanningAhead, p.Index) != null) return false;
            // 승리 시점에는 덱·손·버린 더미·플레이 영역 어디에 있든 자기 카드로 고를 수 있게 한다.
            var defs = p.Deck.Concat(p.Hand).Concat(p.Discard).Concat(p.Play)
                .Where(c => c != null && c.Def != null &&
                            c.Def.Kind != CardType.Hero && c.Def.Kind != CardType.AlterEgo &&
                            c.Def.Kind != CardType.Obligation &&
                            c.Def.Faction != Faction.Encounter && c.Def.Faction != Faction.Campaign)
                .Select(c => c.Def)
                .GroupBy(d => d.Code).Select(g => g.First())
                .OrderBy(d => d.Ko).ToList();
            if (defs.Count == 0) return false;
            int pick = SmChooseCode("평판 17 — Planning Ahead",
                $"{p.Label}: 기록할 카드 1장을 고릅니다. 다음 시나리오부터 매 셋업에 " +
                "덱·버린 더미에서 그 카드를 찾아 손에 넣습니다.", p, defs, afterGame);
            SmSetRecordedCode(save.PlanningAhead, p.Index, defs[pick].Code);
            Say($"평판 17: {Josa.Iga(p.Label)} Planning Ahead로 {Josa.QEul(defs[pick].Ko)} 기록했습니다.");
            return true;
        }

        /// <summary>
        /// 노드를 새로 넘었을 때의 즉시 기록(기술 선택·오스본 기록·성향 우대·Planning Ahead).
        /// 오스본은 ApplySmVictory 가 저장하므로 목록으로 돌려준다.
        /// </summary>
        private void SmRecordCrossedReputationNodes(SmCampaign save, int oldRep, int newRep,
                                                    List<string> osbornOut)
        {
            if (save == null || newRep <= oldRep) return;
            foreach (int node in SmReputationNodes)
            {
                if (oldRep >= node || newRep < node) continue;
                Say($"평판 트랙: {node}번 노드에 도달했습니다.");
                switch (node)
                {
                    case 1:
                        foreach (PlayerState p in SmPlayersInOrder())
                            if (!p.Defeated) SmChooseShieldTech(save, p, afterGame: true);
                        SmRecordRandomOsborn(save, osbornOut);
                        break;
                    case 9:
                        foreach (PlayerState p in SmPlayersInOrder())
                            if (!p.Defeated) SmChooseAspectFavor(save, p, afterGame: true);
                        break;
                    case 13:
                    case 21:
                        SmRecordRandomOsborn(save, osbornOut);
                        break;
                    case 17:
                        foreach (PlayerState p in SmPlayersInOrder())
                            if (!p.Defeated) SmChoosePlanningAhead(save, p, afterGame: true);
                        break;
                }
            }
        }

        private void SmRecordRandomOsborn(SmCampaign save, List<string> osbornOut)
        {
            if (save.OsbornTech.Count + osbornOut.Count >= 3) return;
            string pick = SmCampaignRandomOsborn(osbornOut);
            if (string.IsNullOrEmpty(pick)) return;
            osbornOut.Add(pick);
            CardDef d = CardDatabase.Get(pick);
            Say($"평판: 오스본 기술 {Josa.QEul((d != null ? d.Ko : pick))} 기록했습니다. " +
                "다음 시나리오부터 매 셋업에 조우 덱에 섞입니다.");
        }

        /// <summary>
        /// 기존 세이브 보정 — 평판은 노드를 넘었는데 기록이 없는 경우(옛 버전에서 진행했거나
        /// 승리 기록 경로를 거치지 않은 경우) 셋업 때 기록을 마저 한다. 오스본은 이 셋업부터 섞인다.
        /// </summary>
        private bool SmCatchUpReputationRecords(SmCampaign save)
        {
            bool changed = false;
            if (save.Reputation >= 1)
                foreach (PlayerState p in SmPlayersInOrder())
                    if (!p.Defeated) changed |= SmChooseShieldTech(save, p, afterGame: false);
            int expectedOsborn = SmExpectedOsbornCount(save.Reputation);
            while (save.OsbornTech.Count < expectedOsborn)
            {
                string pick = SmCampaignRandomOsborn(null);
                if (string.IsNullOrEmpty(pick)) break;
                save.OsbornTech.Add(pick);
                CardDef d = CardDatabase.Get(pick);
                Say($"평판: 오스본 기술 {Josa.QEul((d != null ? d.Ko : pick))} 기록했습니다.");
                changed = true;
            }
            if (save.Reputation >= 9)
                foreach (PlayerState p in SmPlayersInOrder())
                    if (!p.Defeated) changed |= SmChooseAspectFavor(save, p, afterGame: false);
            if (save.Reputation >= 17)
                foreach (PlayerState p in SmPlayersInOrder())
                    if (!p.Defeated) changed |= SmChoosePlanningAhead(save, p, afterGame: false);
            return changed;
        }

        /// <summary>캠페인 SETUP 지시.</summary>
        private void SmCampaignSetup()
        {
            SmCommunityServiceCode = null;
            SmBadPublicity = null;
            SmExtraMulliganAvailable = false;
            _smPendingReputationThreat = 0;
            if (!IsSmCampaign || Progress == null || Setup == null) return;
            SmCampaign save = Progress.SmOf(Setup.HeroKey);
            if (save == null) return;
            PlayerState first = FirstPlayer;
            // 평판 노드 기록을 저장본에서 되살리고, 노드는 넘었는데 기록이 없으면 마저 기록한다.
            save.LoadReputationRecords();
            bool recordsChanged = SmCatchUpReputationRecords(save);
            if (recordsChanged)
            {
                save.SyncReputationRecords();
                if (Progress.AutoSave)
                {
                    try { ProgressStore.Save(Progress); } catch { }
                }
            }
            // 평판 5 노드 왼쪽 — 셋업에서 추가 멀리건 1회(Menu 가 멀리건을 한 번 더 띄운다).
            SmExtraMulliganAvailable = save.Reputation >= 5;
            if (SmExtraMulliganAvailable)
                Say("평판 5: 셋업에서 추가 멀리건을 1회 더 할 수 있습니다.");

            // 공개적 분노 — 표준/전문가 면, 악명 카운터 플레이어당 2/3.
            string outcry = Setup.Difficulty == Difficulty.Expert ? "27174b" : "27174a";
            Card outcryCard = SmPutEnvironment(outcry, "캠페인: 공개적 분노");
            if (outcryCard != null)
            {
                outcryCard.Counters = (Setup.Difficulty == Difficulty.Expert ? 3 : 2) * PlayerCount;
                SmBadPublicity = outcryCard;
                Say($"캠페인: 공개적 분노 — 악명 카운터 {outcryCard.Counters}개" + (Setup.Difficulty == Difficulty.Expert ? " (전문가)" : " (표준)"));
            }
            // 비방 캠페인 — 조우 덱에 섞는다.
            SmCampaignShuffleIntoEncounter("27175", "캠페인: 비방 캠페인");
            // 사회봉사 — 아직 기록하지 않은 부가 음모 하나를 무작위로.
            // 시나리오 구성 전수조사 구간6 — 사회봉사는 시나리오 #1~#4 캠페인 셋업에만 있고
            // #5 베놈 고블린 셋업에는 없다(룰북 Campaign Instructions – Venom Goblin).
            var candidates = SmKey == "venom_goblin"
                ? new List<string>()
                : SmCommunityCodes.Where(c => !save.CommunityService.Contains(c)).ToList();
            if (candidates.Count > 0)
            {
                string code = candidates[Rng.Next(candidates.Count)];
                SmCommunityServiceCode = code;
                SmCampaignShuffleIntoEncounter(code, "캠페인: 사회봉사");
            }
            // 시나리오별 지시.
            switch (SmKey)
            {
                case "mysterio":
                    SmCampaignAllyInPlay("27190", first, "캠페인: 베놈");
                    SmCampaignShuffleIntoEncounter("27181", "캠페인: 밀고자는 맞는다");
                    break;
                case "sinister_six":
                    {
                        Card light = SmLightAtTheEnd;
                        if (light != null && save.WakingNightmare > 0)
                        {
                            // 직접 대입 대신 PlaceThreat 경유(위협 방지 난입·기록 훅 적용).
                            Say($"캠페인: 악몽 — 끝의 빛에 위협 {save.WakingNightmare} 추가");
                            PlaceThreat(light, save.WakingNightmare, "캠페인: 악몽");
                        }
                        SmCampaignAllyInPlay("27190", first, "캠페인: 베놈");
                        SmCampaignShuffleIntoEncounter("27181", "캠페인: 밀고자는 맞는다");
                    }
                    break;
                case "venom_goblin":
                    // v3.11 — 시니스터 어설트에서 같은 이름의 하수인을 실제로 찾아 조우 덱에 섞는다.
                    SmV311VenomGoblinMinions(save);
                    break;
            }
            // 기록된 S.H.I.E.L.D. 기술(평판 1 노드)을 먼저 놓고 평판 13 개량 뒤집기를 적용한다.
            SmCampaignShieldTech(save);
            // 평판 트랙 Setup 상자 — 노드 1·5·9·13·17·21·25.
            SmApplyReputationSetup(save);
            SmV311ReputationBoxes(save);   // 위협 1 · 하수인 · 성향 우대 · 부가 음모 · Planning Ahead
            SmExpertCampaignScenarioSetup();
            SmCampaignHealthCarry();
            Ui.Refresh();
        }

        /// <summary>익스퍼트 캠페인 전용 시나리오 셋업(규칙서 CAMPAIGN SETUP 회색 상자 4건).</summary>
        private void SmExpertCampaignScenarioSetup()
        {
            if (!IsSmCampaign || !IsExpertCampaignMode) return;
            switch (SmKey)
            {
                case "sandman":
                    // 도시의 거리에 모래 카운터 2개를 추가로 놓고(4→6) 밀려드는 모래를 해결한다.
                    // 밀려드는 모래 자체가 카운터 1개를 더 놓고 그 수만큼 버리므로 7개·7장이 된다.
                    if (SmCityStreets != null)
                    {
                        SmCityStreets.Counters += 2;
                        Say($"익스퍼트 캠페인: 도시의 거리에 모래 카운터 2개 추가 (총 {SmCityStreets.Counters}) — 밀려드는 모래를 해결합니다.");
                        SmSurgingSands("익스퍼트 캠페인");
                    }
                    break;
                case "venom":
                    foreach (PlayerState p in SmPlayersInOrder())
                        if (!p.Defeated) SmPlaceBoostOnIdentityFor(p, "익스퍼트 캠페인");
                    break;
                case "mysterio":
                    foreach (PlayerState p in SmPlayersInOrder())
                    {
                        if (p.Defeated || GameEnded) continue;
                        int moved = 0;
                        for (int i = 0; i < 2; i++)
                        {
                            Card c = TopEncounter();
                            if (c == null) break;
                            c.Zone = Zone.Deck;
                            c.FaceDown = true;   // 구간26 E8 — 덱에 섞는 조우 카드는 뒷면
                            p.Deck.Add(c);
                            moved++;
                        }
                        if (moved > 0)
                        {
                            Shuffle(p.Deck);
                            Say($"익스퍼트 캠페인: {Josa.Iga(p.Label)} 조우 덱 맨 위 {moved}장을 자기 덱에 섞습니다.");
                        }
                    }
                    break;
                case "venom_goblin":
                    for (int i = 0; i < SmMains.Count; i++)
                    {
                        if (GameEnded) return;
                        SmAddThreat(i, 1, "익스퍼트 캠페인");
                    }
                    break;
            }
        }

        /// <summary>평판 트랙의 표시된 노드 중 'Setup' 상자를 적용한다(노드 13·21·25 + 오스본 섞기).</summary>
        /// <summary>
        /// 덱·버린 더미에서 카드를 찾아 플레이 영역에 놓는다(찾은 뒤 덱을 섞는다).
        /// 덱에 없으면 캠페인 보상으로 한 장을 놓는다 — 헬리캐리어·심비오트 슈트는
        /// 덱에 넣어 두지 않은 플레이어에게도 보상이 사라지지 않게 하는 근사다.
        /// </summary>
        private bool SmSearchDeckToPlay(PlayerState p, string code, string reason)
        {
            if (!CardDatabase.All.ContainsKey(code)) return false;
            Card c = p.Deck.FirstOrDefault(x => x.Def.Code == code) ??
                     p.Discard.FirstOrDefault(x => x.Def.Code == code);
            bool found = c != null;
            if (found)
            {
                p.Deck.Remove(c);
                p.Discard.Remove(c);
                ResetCard(c);
            }
            else c = NewCard(code);
            c.Zone = Zone.Play;
            c.Owner = p;
            InitEntryCounters(c);
            p.Play.Add(c);
            if (found) Shuffle(p.Deck);
            Say(found
                ? $"{reason}: {Josa.Iga(p.Label)} 덱에서 {Josa.QEul(c.Name)} 찾아 플레이 영역에 놓습니다."
                : $"{reason}: {p.Label} — {Josa.QEul(c.Name)} 플레이 영역에 놓습니다.");
            return true;
        }

        private void SmApplyReputationSetup(SmCampaign save)
        {
            // 노드 13 왼쪽 — S.H.I.E.L.D. 기술을 개량 면으로 뒤집는다.
            if (save.Reputation >= 13)
            {
                foreach (PlayerState p in PlayersInPlayerOrder())
                {
                    if (p.Defeated) continue;
                    using (As(p))
                        foreach (Card c in Play.Where(x => x.Def.Code.Length == 6 && x.Def.Code.StartsWith("2718", StringComparison.Ordinal)).ToList())
                        {
                            string b = c.Def.Code.Substring(0, 5) + "b";
                            if (!CardDatabase.All.ContainsKey(b) || c.Def.Code.EndsWith("b")) continue;
                            Card up = NewCard(b);
                            up.Zone = Zone.Play;
                            up.Owner = c.Owner ?? p;
                            up.Counters = c.Counters;
                            up.Exhausted = c.Exhausted;
                            int idx = Play.IndexOf(c);
                            Play.Remove(c);
                            if (idx >= 0 && idx <= Play.Count) Play.Insert(idx, up); else Play.Add(up);
                            Say($"평판 13: {p.Label}의 S.H.I.E.L.D. 기술 '{up.Name}'(개량)로 뒤집습니다.");
                        }
                }
            }
            // 노드 21 왼쪽 — 각자 헬리캐리어를 찾아 플레이한다.
            if (save.Reputation >= 21)
            {
                foreach (PlayerState p in SmPlayersInOrder())
                {
                    if (p.Defeated) continue;
                    if (p.Play.Any(c => c.Def.Code == "01092")) continue;
                    SmSearchDeckToPlay(p, "01092", "평판 21");
                }
            }
            // 노드 25 왼쪽 — 각자 심비오트 슈트를 찾아 플레이한다.
            if (save.Reputation >= 25)
            {
                foreach (PlayerState p in SmPlayersInOrder())
                {
                    if (p.Defeated) continue;
                    if (p.Play.Any(c => c.Def.Code == "27191")) continue;
                    if (SmSearchDeckToPlay(p, "27191", "평판 25"))
                        using (As(p)) RecalcIdentity();
                }
            }
            // 노드 1·13·21 오른쪽 — 기록한 오스본 기술을 매 셋업 조우 덱에 섞는다.
            // 기록은 노드를 넘은 승리 시점에 하므로, 첫 오스본은 시나리오 #2부터 섞인다.
            if (save.OsbornTech.Count > 0)
                foreach (string code in save.OsbornTech)
                    SmCampaignShuffleIntoEncounter(code, "평판: 오스본 기술");
            // 노드 25 오른쪽 — 각 플레이어에게 뒷면 조우 카드 1장.
            if (save.Reputation >= 25)
            {
                foreach (PlayerState p in SmPlayersInOrder())
                {
                    if (p.Defeated) continue;
                    SmGiveFacedownEncounter(p, "평판 25");
                }
            }
        }

        /// <summary>
        /// 평판 1 노드에서 기록한 S.H.I.E.L.D. 기술(기본 면)을 매 셋업 플레이어마다 놓는다.
        /// 노드 도달 전(시나리오 #1 포함)에는 지급하지 않는다.
        /// </summary>
        private void SmCampaignShieldTech(SmCampaign save)
        {
            if (save.Reputation < 1) return;
            for (int i = 0; i < PlayerCount; i++)
            {
                PlayerState p = Players[i];
                if (p == null || p.Defeated) continue;
                if (!save.ShieldTech.TryGetValue(i, out string code) || string.IsNullOrEmpty(code))
                    continue;   // 기록이 없으면 SmCatchUpReputationRecords 가 먼저 선택을 받는다
                if (!CardDatabase.All.ContainsKey(code)) continue;
                Card tech = NewCard(code);
                tech.Zone = Zone.Play;
                tech.Owner = p;
                InitEntryCounters(tech);
                p.Play.Add(tech);
                Say($"{p.Label}: 평판 1 — 기록한 S.H.I.E.L.D. 기술 {Josa.QEul(tech.Name)} 셋업으로 놓습니다.");
            }
        }

        private void SmCampaignShuffleIntoEncounter(string code, string reason)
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

        private void SmCampaignAllyInPlay(string code, PlayerState owner, string reason)
        {
            if (!CardDatabase.All.ContainsKey(code) || owner == null) return;
            Card c = NewCard(code);
            c.Zone = Zone.Play;
            c.MaxHp = c.Def.Hp;
            c.Owner = owner;
            owner.Play.Add(c);
            Say($"{reason}: {owner.Label}의 조종으로 플레이 영역에 놓습니다.");
        }

        /// <summary>익스퍼트 캠페인 체력 이월.</summary>
        private void SmCampaignHealthCarry()
        {
            if (!IsSmCampaign || !IsExpertCampaignMode) return;   // v3.15.3
            // 시나리오 구성 전수조사 구간6 — 체력 이월 지시는 시나리오 #2~#5 캠페인
            // 셋업에만 있다. 기록이 남아 있어도 #1 샌드맨에는 적용하지 않는다.
            if (Scenario == null || Scenario.CampaignOrder < 2) return;
            SmCampaign save = SmSlot;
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
            SmV311ExpertHealth(save);
        }

        /// <summary>
        /// 플레이 영역의 가속 토큰 수(가속 아이콘 제외). 메인 음모 토큰(MainAccel)과
        /// 음모 위에 놓인 토큰(먹잇감 추적 27057 · 베놈 고블린 메인 음모 카운터 등)을 센다.
        /// </summary>
        public int SmAccelTokenCount()
        {
            // 구간11 재검수 B — 캉 2B 토큰도 플레이 영역 토큰이지만 메인 음모 토큰은 아니다.
            int n = (IsTowerDefense ? TdAccelTotal : Math.Max(0, MainAccel)) + Math.Max(0, Kang2BAccel);
            foreach (Card s in SideSchemes)
                if (s != null && s.Def != null &&
                    (s.Def.Code == "27057" || s.Def.Code == "50081" || s.Def.Code == "50095" ||
                     s.Def.Code == "50127" || s.Def.Code == "56167"))
                    n += Math.Max(0, s.Counters);
            if (IsVenomGoblin)
                foreach (Card s in SmMains)
                    if (s != null) n += Math.Max(0, s.Counters);
            return n;
        }

        /// <summary>승리 시 평판 조건 계산.</summary>
        public int SmEarnedReputation(out List<string> conditions, out string communityService,
                                      out int wakingNightmare, out List<string> lastOnesStanding, out List<int> partyHp)
        {
            conditions = new List<string>();
            communityService = null;
            wakingNightmare = -1;
            lastOnesStanding = new List<string>();
            partyHp = new List<int>();
            int rep = 0;
            foreach (Card c in VictoryDisplay)
            {
                int v = SmVictoryValue(c.Def.Code);
                if (v > 0) rep += v;
            }
            if (rep > 0) conditions.Add($"승리 영역 +{rep}");
            if (Minions.Count == 0) { rep++; conditions.Add("하수인 없음 +1"); }
            if (TrueSideSchemes().Count == 0) { rep++; conditions.Add("부가 음모 없음 +1"); }
            int mainThreat = IsVenomGoblin ? SmMains.Sum(s => s == MainScheme ? Threat : s.Threat) : Threat;
            if (mainThreat <= 0) { rep++; conditions.Add("메인 음모 위협 없음 +1"); }
            int accel = SmAccelTokenCount();   // 가속 아이콘이 아니라 가속 토큰만 센다
            if (accel < 1) { rep++; conditions.Add("가속 토큰 없음 +1"); }
            if (Players.All(p => !p.Defeated)) { rep++; conditions.Add("쓰러진 아이덴티티 없음 +1"); }
            // 사회봉사 — 승리 영역에 있으면 그 제목을 기록.
            Card cs = VictoryDisplay.FirstOrDefault(c => SmCommunityCodes.Contains(c.Def.Code));
            if (cs != null) communityService = cs.Def.Code;
            if (IsMysterioScenario)
            {
                int illusion = 0;
                foreach (PlayerState p in Players)
                {
                    illusion += p.Deck.Count(c => HasTrait(c, "Illusion"));
                    illusion += p.Hand.Count(c => HasTrait(c, "Illusion"));
                    illusion += p.Discard.Count(c => HasTrait(c, "Illusion"));
                }
                wakingNightmare = illusion;
                conditions.Add($"악몽: [[환영]] {illusion}장");
            }
            if (IsSinisterSix)
                foreach (Card v in CrewVillains) lastOnesStanding.Add(v.Def.Ko);
            foreach (PlayerState p in Players)
                partyHp.Add(p.Identity != null && !p.Defeated ? Math.Max(0, p.Identity.MaxHp - p.Identity.Damage) : 0);
            return rep;
        }

        private void SmRecordCampaignVictory()
        {
            if (!IsSmCampaign || Progress == null || Scenario == null) return;
            try
            {
                List<string> conditions, lastOnes;
                string community;
                int nightmare;
                List<int> partyHp;
                int rep = SmEarnedReputation(out conditions, out community, out nightmare, out lastOnes, out partyHp);
                var osborn = new List<string>();
                SmCampaign save = SmSlot;
                if (save != null)
                {
                    save.LoadReputationRecords();
                    // 새로 넘은 노드(1·5·9·13·17·21·25)의 즉시 기록을 먼저 받는다.
                    // 오스본은 여기서 기록만 하고 다음 시나리오 셋업부터 조우 덱에 섞인다.
                    SmRecordCrossedReputationNodes(save, save.Reputation, save.Reputation + rep, osborn);
                    save.SyncReputationRecords();
                }
                SmVictory gv = Progress.ApplySmVictory(Setup.HeroKey, Scenario, rep, conditions, community,
                    nightmare, lastOnes, osborn, partyHp);
                if (!gv.Applied) return;
                string conds = conditions.Count > 0 ? string.Join(", ", conditions) : "없음";
                Say($"사악한 동기 캠페인: {gv.Stage}/5 단계 · 평판 +{gv.ReputationGained} [{conds}]");
                if (!string.IsNullOrEmpty(community))
                    Say($"  사회봉사 기록: {Progress.SmPoolName(community)}");
                if (!string.IsNullOrEmpty(Setup.HeroKey) && Progress.AutoSave)
                {
                    try { ProgressStore.Save(Progress); } catch { }
                }
                if (gv.Completed) Ui.Animate(AnimKind.BigBanner, null, "캠페인 완료!");
            }
            catch (Exception ex)
            {
                Say("사악한 동기 캠페인 기록 실패: " + ex.Message);
            }
        }

        private string SmCampaignRandomOsborn(List<string> alreadyPicked)
        {
            SmCampaign save = SmSlot;
            var avail = SmOsbornTechCodes
                .Where(c => (save == null || !save.OsbornTech.Contains(c)) &&
                            (alreadyPicked == null || !alreadyPicked.Contains(c)))
                .ToList();
            return avail.Count == 0 ? null : avail[Rng.Next(avail.Count)];
        }
    }
}
