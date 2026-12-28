using System;
using System.Collections.Generic;
using System.Linq;

namespace MarvelChampionsPC.Engine
{
    /// <summary>v3.10 — 뮤턴트 제네시스 캠페인 슬롯(영웅마다 하나).</summary>
    public sealed class W6Campaign
    {
        public int Stage { get; set; }
        public bool Completed { get; set; }
        public bool Duo { get; set; }
        /// <summary>v3.15.3 — 익스퍼트 캠페인 패배(마지막 시나리오 패배 — 초기화 전까지 잠김).</summary>
        public bool Failed { get; set; }
        /// <summary>
        /// v3.15.3 — 이 캠페인을 '익스퍼트 캠페인 모드'로 하는가.
        /// 1단계(첫 빌런) 시작 때 한 번만 묻고 저장한다(빌런 난이도와 별개). null = 아직 정하지 않음.
        /// </summary>
        public bool? ExpertCampaign { get; set; }
        /// <summary>v3.16.40 — 캠페인 빌런 난이도 고정값(true=익스퍼트, false=스탠다드, null=아직 정하지 않음). 처음 시작 때 정해 캠페인 내내 유지한다.</summary>
        public bool? VillainExpert { get; set; }
        /// <summary>플레이어별 역할 키(1P=0, 2P=1): brawler / commander / defender / peacekeeper.</summary>
        public Dictionary<int, string> Roles { get; set; } = new Dictionary<int, string>();
        /// <summary>'격파'를 기록한 캠페인 부가 음모의 시나리오 키(그 다음 시나리오에 역할 업그레이드를 받는다).</summary>
        public List<string> SideSchemesDefeated { get; set; } = new List<string>();
        /// <summary>캠페인 기록에 남은 '미래의 과거' 카드(다음 시나리오 조우 덱에 섞인다).</summary>
        public List<string> FuturePast { get; set; } = new List<string>();
        /// <summary>이미 캠페인에서 제거된 '미래의 과거' 카드(승리 영역에서 나온 것).</summary>
        public List<string> FuturePastRemoved { get; set; } = new List<string>();
        public bool Jubilee { get; set; }
        /// <summary>플레이에 들어왔던 [[포로]] 동료 코드.</summary>
        public List<string> Captives { get; set; } = new List<string>();
        /// <summary>전문가 캠페인 이월 체력(플레이어 순서).</summary>
        public List<int> PartyHp { get; set; } = new List<int>();
        public Dictionary<int, W6Snapshot> Snapshots { get; set; } = new Dictionary<int, W6Snapshot>();

        public W6Campaign Clone()
        {
            var c = new W6Campaign
            {
                Stage = Stage, Completed = Completed, Duo = Duo, Jubilee = Jubilee,
                Failed = Failed, ExpertCampaign = ExpertCampaign, VillainExpert = VillainExpert,
                SideSchemesDefeated = new List<string>(SideSchemesDefeated),
                FuturePast = new List<string>(FuturePast),
                FuturePastRemoved = new List<string>(FuturePastRemoved),
                Captives = new List<string>(Captives),
                PartyHp = new List<int>(PartyHp)
            };
            foreach (var kv in Roles) c.Roles[kv.Key] = kv.Value;
            foreach (var kv in Snapshots) if (kv.Value != null) c.Snapshots[kv.Key] = kv.Value.Clone();
            return c;
        }
    }

    public sealed class W6Snapshot
    {
        public int Stage { get; set; }
        public List<string> SideSchemesDefeated { get; set; } = new List<string>();
        public List<string> FuturePast { get; set; } = new List<string>();
        public List<string> FuturePastRemoved { get; set; } = new List<string>();
        public bool Jubilee { get; set; }
        public List<string> Captives { get; set; } = new List<string>();
        public List<int> PartyHp { get; set; } = new List<int>();
        public Dictionary<int, string> Roles { get; set; } = new Dictionary<int, string>();

        public W6Snapshot Clone()
        {
            var s = new W6Snapshot
            {
                Stage = Stage, Jubilee = Jubilee,
                SideSchemesDefeated = new List<string>(SideSchemesDefeated),
                FuturePast = new List<string>(FuturePast),
                FuturePastRemoved = new List<string>(FuturePastRemoved),
                Captives = new List<string>(Captives),
                PartyHp = new List<int>(PartyHp)
            };
            foreach (var kv in Roles) s.Roles[kv.Key] = kv.Value;
            return s;
        }
    }

    public sealed partial class ProgressData
    {
        /// <summary>영웅 키 → 뮤턴트 제네시스 캠페인.</summary>
        public Dictionary<string, W6Campaign> W6Campaigns { get; set; } =
            new Dictionary<string, W6Campaign>(StringComparer.Ordinal);
    }

    public sealed partial class Progress
    {
        public const string W6CampaignKey = "mut_gen";

        public static readonly string[] W6ScenarioKeys =
            { "sabretooth", "project_wideawake", "master_mold", "mansion_attack", "magneto" };

        public static readonly string[] W6RoleKeys = { "brawler", "commander", "defender", "peacekeeper" };

        public static string W6RoleName(string key)
        {
            switch (key)
            {
                case "brawler": return "브롤러";
                case "commander": return "커맨더";
                case "defender": return "디펜더";
                case "peacekeeper": return "피스키퍼";
                default: return "없음";
            }
        }

        /// <summary>역할의 두 성향(원작 CAMPAIGN ROLES).</summary>
        public static Faction[] W6RoleAspects(string key)
        {
            switch (key)
            {
                case "brawler": return new[] { Faction.Aggression, Faction.Protection };
                case "commander": return new[] { Faction.Aggression, Faction.Leadership };
                case "defender": return new[] { Faction.Justice, Faction.Protection };
                case "peacekeeper": return new[] { Faction.Justice, Faction.Leadership };
                default: return new Faction[0];
            }
        }

        public static string W6RoleAspectText(string key)
        {
            Faction[] a = W6RoleAspects(key);
            return a.Length == 2
                ? DeckRules.FactionKo(a[0]) + " + " + DeckRules.FactionKo(a[1])
                : "";
        }

        /// <summary>역할별 업그레이드 5장(카드 코드).</summary>
        public static List<string> W6RoleUpgrades(string role)
        {
            var list = new List<string>();
            for (int code = 32176; code <= 32195; code++)
            {
                string c = code.ToString();
                if (!CardDatabase.All.ContainsKey(c)) continue;
                string set = CardDatabase.Get(c).Set;
                if (set == role) list.Add(c);
            }
            return list;
        }

        public W6Campaign W6Of(string heroKey)
        {
            if (string.IsNullOrEmpty(heroKey)) heroKey = "colossus";
            if (!Data.W6Campaigns.TryGetValue(heroKey, out W6Campaign c) || c == null)
            {
                c = new W6Campaign();
                Data.W6Campaigns[heroKey] = c;
            }
            return c;
        }

        public W6Campaign FindW6(string heroKey)
        {
            if (string.IsNullOrEmpty(heroKey)) return null;
            return Data.W6Campaigns.TryGetValue(heroKey, out W6Campaign c) ? c : null;
        }

        public int W6StageOf(string heroKey)
        {
            W6Campaign c = FindW6(heroKey);
            return c != null ? c.Stage : 0;
        }

        public bool IsW6ScenarioOpen(string heroKey, ScenarioInfo s)
        {
            if (s == null || s.CampaignKey != W6CampaignKey) return false;
            W6Campaign w6 = FindW6(heroKey);
            // v3.16.11 — 패배해도 그 시나리오부터 다시 도전할 수 있다.
            if (!CampaignVisible(s)) return false;
            // v3.15.3 — 현재 진행 차례의 다음 단계만 열린다(이미 깬 단계는 잠김).
            return W6StageOf(heroKey) + 1 == s.CampaignOrder;
        }

        public void ResetW6(string heroKey)
        {
            Data.W6Campaigns[heroKey] = new W6Campaign();
            ClearCampaignDuoHeroes(W6CampaignKey, heroKey);
        }

        public bool W6SideSchemeRecorded(string heroKey, string scenarioKey)
        {
            W6Campaign c = FindW6(heroKey);
            return c != null && c.SideSchemesDefeated.Contains(scenarioKey);
        }

        /// <summary>그 시나리오에서 역할 업그레이드를 받을 수 있는가 — 시나리오 #1은
        /// 캠페인 셋업 지시로 각 플레이어가 역할 업그레이드 1장을 무작위로 받아
        /// 플레이에 놓고, #2부터는 앞 시나리오의 부가 음모를 격파했을 때 받는다.</summary>
        public bool W6RoleUpgradeEarned(string heroKey, ScenarioInfo s)
        {
            if (s == null) return false;
            // 시나리오 구성 전수조사 구간6 — #1 세이버투스 셋업의 역할 업그레이드가
            // 빠져 있었다(룰북 Campaign Instructions – Scenario #1).
            if (s.CampaignOrder == 1) return true;
            if (s.CampaignOrder < 1) return false;
            string prev = W6ScenarioKeys[Math.Max(0, Math.Min(W6ScenarioKeys.Length - 1, s.CampaignOrder - 2))];
            return W6SideSchemeRecorded(heroKey, prev);
        }

        public void ApplyW6Victory(string heroKey, ScenarioInfo s, bool sideSchemeDefeated,
                                   List<string> futurePastInVictory, List<string> futurePastInPlay,
                                   bool jubilee, List<string> captives, List<int> partyHp,
                                   List<string> roleUpgradesRemoved)
        {
            if (s == null || s.CampaignKey != W6CampaignKey) return;
            W6Campaign save = W6Of(heroKey);
            int order = s.CampaignOrder;
            bool firstClear = order == save.Stage + 1;
            if (firstClear) save.Stage = order;
            if (sideSchemeDefeated && !save.SideSchemesDefeated.Contains(s.Key))
                save.SideSchemesDefeated.Add(s.Key);
            if (futurePastInVictory != null)
                foreach (string code in futurePastInVictory)
                    if (!save.FuturePastRemoved.Contains(code)) save.FuturePastRemoved.Add(code);
            if (futurePastInPlay != null)
                foreach (string code in futurePastInPlay)
                    if (!save.FuturePast.Contains(code) && !save.FuturePastRemoved.Contains(code)) save.FuturePast.Add(code);
            save.Jubilee = jubilee;
            if (captives != null)
                foreach (string code in captives)
                    if (!save.Captives.Contains(code)) save.Captives.Add(code);
            if (partyHp != null && partyHp.Count > 0) save.PartyHp = new List<int>(partyHp);
            if (roleUpgradesRemoved != null)
                foreach (string code in roleUpgradesRemoved)
                    if (!save.FuturePastRemoved.Contains(code)) save.FuturePastRemoved.Add(code);
            // v3.15.3 — 스냅샷은 '이 단계를 깬 직후' 상태로 남긴다(레드 스컬·GMW 와 같은 규칙).
            //  전에는 단계를 올리기 전에 저장해, 초기화가 한 단계 더 되돌아갔다.
            if (firstClear)
                save.Snapshots[order] = new W6Snapshot
                {
                    Stage = save.Stage,
                    SideSchemesDefeated = new List<string>(save.SideSchemesDefeated),
                    FuturePast = new List<string>(save.FuturePast),
                    FuturePastRemoved = new List<string>(save.FuturePastRemoved),
                    Jubilee = save.Jubilee,
                    Captives = new List<string>(save.Captives),
                    PartyHp = new List<int>(save.PartyHp),
                    Roles = new Dictionary<int, string>(save.Roles)
                };
            if (firstClear && save.Stage >= 5) save.Completed = true;
        }

        public W6Campaign RollbackW6(string heroKey, int stage)
        {
            W6Campaign c = W6Of(heroKey);
            if (stage < 1 || stage > c.Stage) return c;
            int target = stage - 1;
            foreach (int key in c.Snapshots.Keys.Where(k => k >= stage).ToList()) c.Snapshots.Remove(key);
            if (target <= 0)
            {
                Data.W6Campaigns[heroKey] = new W6Campaign();
                ClearCampaignDuoHeroes(W6CampaignKey, heroKey);
                return Data.W6Campaigns[heroKey];
            }
            if (c.Snapshots.TryGetValue(target, out W6Snapshot snap) && snap != null)
            {
                c.Stage = target;   // v3.15.3 — 고른 단계 그대로(구형 스냅샷도 안전)
                c.SideSchemesDefeated = new List<string>(snap.SideSchemesDefeated);
                c.FuturePast = new List<string>(snap.FuturePast);
                c.FuturePastRemoved = new List<string>(snap.FuturePastRemoved);
                c.Jubilee = snap.Jubilee;
                c.Captives = new List<string>(snap.Captives);
                c.PartyHp = new List<int>(snap.PartyHp);
                c.Roles = new Dictionary<int, string>(snap.Roles);
            }
            c.Completed = false;
            c.Failed = false;   // v3.15.3 — 초기화하면 패배 잠금도 풀린다
            return c;
        }
    }

    /// <summary>
    /// v3.10 — 뮤턴트 제네시스 캠페인 진행(역할 · 역할 업그레이드 · 미래의 과거 덱 · 캠페인 부가 음모).
    /// 원작 룰북 CAMPAIGN INSTRUCTIONS 를 옮겼다.
    /// </summary>
    public sealed partial class Game
    {
        public List<string> W6FuturePastDeck { get; } = new List<string>();
        public List<Card> W6RoleUpgradesInPlay { get; } = new List<Card>();
        public Card W6CampaignSideScheme { get; private set; }
        public bool W6CampaignModeActive =>
            Scenario != null && Scenario.CampaignKey == Progress.W6CampaignKey && Progress != null;

        /// <summary>이번 판의 역할(플레이어 순서) — 세이버투스 셋업에서 정한다.</summary>
        public List<string> W6Roles { get; } = new List<string>();

        public string W6RoleOfPlayer(int index) =>
            index >= 0 && index < W6Roles.Count ? W6Roles[index] : "";

        /// <summary>캠페인 셋업 — 역할·미래의 과거 덱·역할 업그레이드·캠페인 부가 음모.</summary>
        public void W6CampaignSetup()
        {
            W6FuturePastDeck.Clear();
            W6RoleUpgradesInPlay.Clear();
            W6CampaignSideScheme = null;
            W6Roles.Clear();
            if (!W6CampaignModeActive) return;

            W6Campaign save = Progress.W6Of(Setup.HeroKey);
            // 역할 — 캠페인 시작(세이버투스 셋업)에서 각 플레이어가 서로 다른 역할을
            // 고르고 캠페인 끝까지 고정한다(원작 CAMPAIGN ROLES, 덱 성향과 무관).
            // 이미 기록된 역할은 다시 묻지 않는다. 기록이 없는 옛 세이브가 중간
            // 시나리오에서 시작하면 그때 한 번 고르게 한다.
            for (int i = 0; i < Math.Max(1, PlayerCount); i++)
            {
                string role;
                if (!save.Roles.TryGetValue(i, out role) || string.IsNullOrEmpty(role) ||
                    !Progress.W6RoleKeys.Contains(role) || W6Roles.Contains(role))
                {
                    role = W6AskRole(i);
                    save.Roles[i] = role;
                }
                W6Roles.Add(role);
                PlayerState rp = Players[Math.Min(i, Players.Count - 1)];
                Say($"{rp.Label}: 역할 {Progress.W6RoleName(role)} ({Progress.W6RoleAspectText(role)})");
            }
            SaveProgressQuietly();

            // 역할 빌딩 — 매 시나리오 셋업 때 역할의 두 성향에서 이벤트 1장과
            // 업그레이드 1장을 골라 덱에 얹을 수 있다(원작 Role-Building).
            for (int i = 0; i < Math.Max(1, PlayerCount); i++)
                W6RoleBuilding(i);

            // 미래의 과거 — 기록된 카드는 조우 덱에 섞고, 나머지는 따로 놓는다.
            ModuleInfo fp = CardDatabase.CampaignDeck("future_past");
            if (fp != null)
            {
                foreach (string code in fp.Cards)
                {
                    if (save.FuturePastRemoved.Contains(code)) continue;
                    if (save.FuturePast.Contains(code))
                    {
                        Card c = NewCard(code);
                        c.Zone = Zone.EncounterDeck;
                        EncounterDeck.Add(c);
                        Say($"캠페인 기록: '미래의 과거' {Josa.Eul(c.Name)} 조우 덱에 섞습니다.");
                    }
                    else W6FuturePastDeck.Add(code);
                }
                Shuffle(EncounterDeck);
            }

            // 지난 시나리오의 캠페인 부가 음모를 격파했으면 역할 업그레이드 1장을 무작위로 받는다.
            bool earned = Progress.W6RoleUpgradeEarned(Setup.HeroKey, Scenario);
            for (int i = 0; i < Math.Max(1, PlayerCount); i++)
            {
                PlayerState p = Players[Math.Min(i, Players.Count - 1)];
                if (p.Defeated) continue;
                string role = W6RoleOfPlayer(i);
                if (string.IsNullOrEmpty(role)) continue;
                string back = i == 0 ? "" : (p.HeroDeck != null ? p.HeroDeck.Key : "");
                if (i > 0) back = p.HeroDeck != null ? p.HeroDeck.Key : "";
                // 2P 는 그 영웅의 캠페인 슬롯을 따로 본다.
                bool mine = i == 0 ? earned : (Progress.FindW6(back) != null && Progress.W6RoleUpgradeEarned(back, Scenario));
                if (!mine) continue;
                List<string> pool = Progress.W6RoleUpgrades(role);
                // 웨이브6 검수 D — 이미 캠페인 풀에서 제거된 역할 업그레이드는 다시 뽑지 않는다.
                W6Campaign mySave = i == 0 ? save : Progress.FindW6(back);
                if (mySave != null) pool.RemoveAll(code => mySave.FuturePastRemoved.Contains(code));
                if (pool.Count == 0) continue;
                string pick = pool[Rng.Next(pool.Count)];
                Card up = NewCard(pick);
                up.Zone = Zone.Play;
                up.Owner = p;
                p.Play.Add(up);
                W6RoleUpgradesInPlay.Add(up);
                Say($"{p.Label}: 역할 업그레이드 {Josa.QEul(up.Name)} 무작위로 받아 플레이에 놓습니다. (이번 판이 끝나면 제거)");
            }

            // 시나리오별 캠페인 부가 음모를 공개한다.
            string side = W6CampaignSideCode(Scenario.CampaignOrder);
            if (!string.IsNullOrEmpty(side))
            {
                Card c = TakeFromEncounter(side);
                if (c == null) c = NewCard(side);
                PutSideScheme(c, "캠페인");
                // 웨이브6 검수 D — 캠페인 부가 음모 5장 모두 시작 위협이 인당 표기(3[per_hero]·2[per_hero])다.
                // 공용 SideSchemeBaseThreat 표에 없어 2인전에서도 고정값으로 놓였다.
                if (PlayerCount > 1 && SideSchemes.Contains(c))
                {
                    c.Threat = c.Def.BaseThreat * PlayerCount;
                    Say($"'{c.Name}' 시작 위협 {c.Threat} (인당 {c.Def.BaseThreat} × {PlayerCount}명)");
                }
                W6CampaignSideScheme = c;
                // 3번 '죄수들을 찾아라' — 공개될 때 각 플레이어가 덱에서 동료를 찾아 뒷면으로 아래에 놓는다.
                if (side == "32173a")
                {
                    foreach (PlayerState p in PlayersInPlayerOrder())
                    {
                        if (p.Defeated) continue;
                        using (As(p))
                        {
                            var allies = Deck.Where(x => x.Def != null && x.Def.Kind == CardType.Ally).ToList();
                            if (allies.Count == 0) { Shuffle(Deck); continue; }   // v3.15.18 — 32173a 탐색(RRG p.39)
                            Card pick = allies.Count == 1 ? allies[0] : PickCharacter(c.Name, allies, true);
                            // 웨이브6 검수 D — "searches their deck for an ally and places it"라
                            // 동료가 있으면 반드시 놓는다. 선택 취소로 건너뛸 수 없다.
                            if (pick == null) pick = allies[0];
                            Deck.Remove(pick);
                            pick.FaceDown = true;
                            pick.Zone = Zone.SetAside;
                            c.Attachments.Add(pick);
                            Say($"{p.Label}: 덱에서 동료 {Josa.QEul(pick.Name)} 찾아 뒷면으로 '{c.Name}' 아래에 놓습니다.");
                            Shuffle(Deck);   // v3.15.18 — 32173a 탐색(RRG p.39)
                        }
                    }
                }
            }
            // 시나리오 구성 전수조사 구간7 — 캠페인 지시 시나리오 #3~#5 공통:
            // 캠페인 로그에 쥬빌리가 있으면 플레이에 놓고, 기록된 [[포로]] 동료는
            // 어느 플레이어의 덱에나 섞어 넣을 수 있다. 기록만 하고 셋업에서
            // 적용하지 않아 쥬빌리·포로가 다음 시나리오에 나오지 않았다.
            if (Scenario.CampaignOrder >= 3)
            {
                if (save.Jubilee && !AllPlay.Any(c => c.Def != null && c.Def.Code == "32088b"))
                {
                    Card jub = NewCard("32088b");
                    W6Jubilee = jub;
                    W6PutAllyUnder(jub, W6FirstPlayer);
                    Say("캠페인 기록: 쥬빌리가 플레이에 있습니다. (선 플레이어 조종 · 동료 한도 제외)");
                }
                foreach (string code in save.Captives.ToList())
                {
                    if (!CardDatabase.All.ContainsKey(code)) continue;
                    var ask = new ChoicePrompt
                    {
                        Title = "포로 동료",
                        Message = $"캠페인 기록의 '{CardDatabase.Get(code).Ko}' 동료를 덱에 섞어 넣을 수 있습니다.",
                        CancelLabel = "넣지 않는다"
                    };
                    foreach (PlayerState p in Players)
                        if (!p.Defeated) ask.Add($"{p.Label}의 덱에 섞는다");
                    int pick = Choose(ask);
                    var targets = Players.Where(p => !p.Defeated).ToList();
                    if (pick < 0 || pick >= targets.Count) continue;
                    PlayerState owner = targets[pick];
                    Card captive = NewCard(code);
                    captive.Zone = Zone.Deck;
                    captive.Owner = owner;
                    owner.Deck.Add(captive);
                    Shuffle(owner.Deck);
                    Say($"캠페인 기록: {Josa.QEul(captive.Name)} {owner.Label}의 덱에 섞습니다.");
                }
            }
            W6ApplyExpertCarry(save);
            Ui.Refresh();
        }

        /// <summary>역할 선택 창 — 아직 안 고른 역할만 보여 주고 반드시 하나 고르게 한다.</summary>
        private string W6AskRole(int index)
        {
            PlayerState p = Players[Math.Min(index, Players.Count - 1)];
            var left = Progress.W6RoleKeys.Where(r => !W6Roles.Contains(r)).ToList();
            if (left.Count == 0) left = Progress.W6RoleKeys.ToList();
            var prompt = new ChoicePrompt
            {
                Title = "역할 선택",
                Message = $"{p.Label}의 역할을 고르세요. 캠페인 끝까지 고정됩니다.",
                CancelLabel = null,
                PlayerIndex = index,
                PlayerLabel = p.Label
            };
            foreach (string role in left)
            {
                prompt.Options.Add(new Choice(
                    Progress.W6RoleName(role), Progress.W6RoleAspectText(role), role)
                { PlayerIndex = index });
            }
            int pick = Choose(prompt);
            if (pick >= 0 && pick < left.Count) return left[pick];
            // 봇·테스트 기본 응답이나 창을 닫은 경우 — 예전처럼 성향 기반 기본값.
            string fallback = index == 0
                ? W6DefaultRole(Setup.HeroKey)
                : W6NextRole(W6Roles);
            return left.Contains(fallback) ? fallback : left[0];
        }

        /// <summary>
        /// 역할 빌딩 창 — 이벤트/업그레이드 탭에서 각각 최대 1장을 골라 덱에
        /// 얹는다. 후보는 해금된 카드만, 영웅 전용 성향 카드와 이미 덱에 든
        /// 카드는 뺀다(DeckRules.RoleBuildCandidates).
        /// </summary>
        private void W6RoleBuilding(int index)
        {
            PlayerState p = Players[Math.Min(index, Players.Count - 1)];
            if (p.Defeated) return;
            string role = W6RoleOfPlayer(index);
            Faction[] aspects = Progress.W6RoleAspects(role);
            if (aspects.Length == 0) return;
            string heroKey = p.HeroDeck != null ? p.HeroDeck.Key : Setup.HeroKey;
            var deckCodes = p.Deck.Concat(p.Hand).Concat(p.Discard).Concat(p.Play)
                                 .Where(c => c.Def != null).Select(c => c.Def.Code).ToList();
            List<CardDef> cands = DeckRules.RoleBuildCandidates(heroKey, aspects, deckCodes, Progress);
            if (cands.Count == 0) return;
            var prompt = new ChoicePrompt
            {
                Title = "역할 빌딩",
                Message = $"{p.Label} · {Progress.W6RoleName(role)} ({Progress.W6RoleAspectText(role)}) — " +
                          "이벤트 1장과 업그레이드 1장을 골라 덱에 넣을 수 있습니다.",
                CancelLabel = null,
                AllowMulti = true,
                TabbedCards = true,
                GroupPickLimit = 1,
                ForceCardChoice = true,
                ConfirmLabel = "선택완료",
                EmptyConfirmLabel = "선택완료",
                PlayerIndex = index,
                PlayerLabel = p.Label
            };
            cands = cands
                .OrderBy(d => d.Kind == CardType.Event ? 0 : 1)
                .ThenBy(d => Array.IndexOf(aspects, d.Faction))
                .ThenBy(d => d.Cost < 0 ? 99 : d.Cost)
                .ThenBy(d => d.Ko ?? "", StringComparer.Ordinal)
                .ToList();
            foreach (CardDef d in cands)
            {
                prompt.Options.Add(new Choice(d.Ko, "", d.Code)
                {
                    CardCode = d.Code,
                    Group = d.Kind == CardType.Event ? "이벤트" : "업그레이드",
                    SubGroup = DeckRules.FactionKo(d.Faction),
                    PlayerIndex = index
                });
            }
            Choose(prompt);
            // 확정 버튼으로 답했을 때만 얹는다 — 봇·테스트 기본 응답(단일 선택)은
            // 덱을 바꾸지 않는다.
            if (!prompt.MultiAnswered) return;
            var takenGroups = new HashSet<string>(StringComparer.Ordinal);
            bool added = false;
            foreach (int idx in prompt.MultiPicked)
            {
                if (idx < 0 || idx >= prompt.Options.Count) continue;
                Choice opt = prompt.Options[idx];
                if (!takenGroups.Add(opt.Group)) continue;   // 탭마다 1장
                string code = opt.Tag as string;
                if (string.IsNullOrEmpty(code) || !CardDatabase.All.ContainsKey(code)) continue;
                Card c = NewCard(code);
                c.Zone = Zone.Deck;
                c.Owner = p;
                p.Deck.Add(c);
                added = true;
                Say($"{p.Label}: 역할 빌딩으로 {Josa.QEul(c.Name)} 덱에 넣습니다.");
            }
            if (added) Shuffle(p.Deck);
        }

        private string W6DefaultRole(string heroKey)
        {
            HeroDeckInfo h = CardDatabase.HeroDeck(heroKey);
            string faction = h != null ? h.Faction : "";
            if (faction.Contains("공격") || faction.Contains("Aggression")) return "brawler";
            if (faction.Contains("보호") || faction.Contains("Protection")) return "defender";
            if (faction.Contains("지휘") || faction.Contains("Leadership")) return "commander";
            return "peacekeeper";
        }

        private string W6NextRole(List<string> used)
        {
            foreach (string r in Progress.W6RoleKeys)
                if (!used.Contains(r)) return r;
            return "brawler";
        }

        public static string W6CampaignSideCode(int order)
        {
            switch (order)
            {
                case 1: return "32171a";
                case 2: return "32172a";
                case 3: return "32173a";
                case 4: return "32174a";
                case 5: return "32175a";
                default: return "";
            }
        }

        /// <summary>익스퍼트 캠페인 — 지난 시나리오의 남은 체력으로 시작하고, 가속을 놓아 회복할 수 있다.</summary>
        private void W6ApplyExpertCarry(W6Campaign save)
        {
            if (!IsExpertCampaignMode) return;   // v3.15.3 — 캠페인 저장값을 따른다
            // 체력 이월 지시는 시나리오 #2~#5 캠페인 셋업에만 있다.
            if (Scenario == null || Scenario.CampaignOrder < 2) return;
            if (save.PartyHp == null || save.PartyHp.Count == 0) return;
            for (int i = 0; i < Players.Count && i < save.PartyHp.Count; i++)
            {
                PlayerState p = Players[i];
                if (p.Identity == null || p.Defeated) continue;
                // 시나리오 구성 전수조사 구간7 — 지난 판에 쓰러졌던 플레이어(기록 0)는
                // 메인 음모에 가속 토큰 1개를 놓고 최대 체력으로 재합류한다(룰북
                // Expert Campaign). 전에는 건너뛰어 비용 없이 최대 체력으로 시작했다.
                if (save.PartyHp[i] <= 0)
                {
                    using (As(p))
                    {
                        Identity.Damage = 0;
                        PlaceAccelerationTokenOnMain("익스퍼트 캠페인 재합류");
                        Say($"익스퍼트 캠페인: {Josa.Iga(p.Label)} 가속 토큰 1개를 놓고 최대 체력으로 재합류합니다.");
                    }
                    continue;
                }
                using (As(p))
                {
                    int max = Identity.MaxHp;
                    int left = Math.Min(save.PartyHp[i], max);
                    Identity.Damage = max - left;
                    Say($"익스퍼트 캠페인: {Josa.Iga(p.Label)} 남은 체력 {left}로 시작합니다. (피해 {Identity.Damage})");
                    if (Identity.Damage > 0 && MainScheme != null)
                    {
                        var pr = new ChoicePrompt
                        {
                            Title = "체력 회복 선택",
                            Message = V3153CarryMessage(p,
                                "메인 음모에 가속 토큰 1개를 놓고 최대 체력까지 회복할 수 있습니다."),
                            CancelLabel = "남은 체력으로 계속한다"
                        };
                        pr.Add("가속 1개를 놓고 회복한다");
                        if (Choose(pr) == 0)
                        {
                            PlaceAccelerationTokenOnMain("익스퍼트 캠페인 회복");
                            Identity.Damage = 0;
                            Say($"{p.Label}: 메인 음모에 가속 토큰 1개 — 최대 체력까지 회복합니다.");
                        }
                    }
                }
            }
        }

        /// <summary>캠페인 부가 음모 격파 — 뒤집어 앞면 효과/카드로 바꾸고, 미래의 과거 1장을 조우 덱에 섞는다.</summary>
        public void W6CampaignSideSchemeDefeated(Card scheme)
        {
            if (GameEnded || scheme == null || !W6CampaignModeActive) return;
            string code = scheme.Def.Code;
            if (W6CampaignSideCode(Scenario.CampaignOrder) != code) return;
            // 미래의 과거 덱 맨 위 1장을 조우 덱에 섞는다.
            if (W6FuturePastDeck.Count > 0)
            {
                string next = W6FuturePastDeck[0];
                W6FuturePastDeck.RemoveAt(0);
                Card fp = NewCard(next);
                fp.Zone = Zone.EncounterDeck;
                EncounterDeck.Add(fp);
                Shuffle(EncounterDeck);
                Say($"캠페인: '미래의 과거' 카드 {Josa.Eul(fp.Name)} 조우 덱에 섞어 넣습니다.");
            }
            SideSchemes.Remove(scheme);
            Play.Remove(scheme);
            scheme.Zone = Zone.EncounterDiscard;
            if (!EncounterDiscard.Contains(scheme)) EncounterDiscard.Add(scheme);
            PlayerState fpOwner = W6FirstPlayer;
            switch (code)
            {
                case "32171a":   // 겁먹은 경찰 → 메트로 경찰국 (서포트, 영속)
                {
                    Card sup = NewCard("32171b");
                    sup.Zone = Zone.Play;
                    sup.Owner = fpOwner;
                    fpOwner.Play.Add(sup);
                    Say($"{fpOwner.Label}: '메트로 경찰국'을 플레이에 놓습니다. (영속 서포트)");
                    break;
                }
                case "32172a":   // 적의 적 → 매그니토 동료
                {
                    Card mag = NewCard("32172b");
                    W6PutAllyUnder(mag, fpOwner);
                    Say("매그니토가 선 플레이어의 편으로 합류합니다. (동료 수 제한 제외 · 승리 1)");
                    break;
                }
                case "32173a":   // 죄수들을 찾아라 → 포로 구출 (아래 뒷면 동료를 옮긴다)
                {
                    Card env = NewCard("32173b");
                    env.Zone = Zone.Play;
                    foreach (Card ally in scheme.Attachments.ToList())
                    {
                        scheme.Attachments.Remove(ally);
                        ally.Host = env;
                        env.Attachments.Add(ally);
                    }
                    Play.Add(env);
                    Say($"'포로 구출' 환경을 공개합니다. 아래에 뒷면 동료 {env.Attachments.Count}장.");
                    break;
                }
                case "32174a":   // 기습 → 반응 방어 (격파한 플레이어의 플레이 영역)
                {
                    // 웨이브6 검수 D — 격파자는 Active가 아니라 위협을 마지막으로 제거한 플레이어다.
                    PlayerState defeater = LastSchemeDefeatCredit ?? Active;
                    Card obl = NewCard("32174b");
                    obl.Zone = Zone.Play;
                    obl.Owner = defeater;
                    defeater.Play.Add(obl);
                    Say($"{defeater.Label}: '반응 방어'를 플레이 영역에 놓습니다.");
                    break;
                }
                case "32175a":   // 매그니토의 요새 → 매그니토의 힘 (매그니토에게 영속 장착)
                {
                    Card power = NewCard("32175b");
                    power.Zone = Zone.Play;
                    power.Host = Villain;
                    if (Villain != null && !Villain.Attachments.Contains(power)) Villain.Attachments.Add(power);
                    Say("'매그니토의 힘'을 매그니토에게 영속으로 붙입니다.");
                    break;
                }
            }
            Ui.Animate(AnimKind.Banner, null, "캠페인!");
            Ui.Refresh();
        }

        /// <summary>
        /// 웨이브6 검수 D — 포로 구출(32173b) 반응: 센티넬 하수인을 격파한 플레이어가
        /// 아무 자원 1개를 내고 아래 뒷면 동료 하나를 자기 조종으로 플레이에 놓는다.
        /// 전에는 아무 때나 클릭 발동할 수 있었고, 자원부터 내고 선택을 취소하면 자원이 사라졌으며,
        /// 동료 한도도 확인하지 않았다.
        /// </summary>
        public void W6OfferRescueCaptives(Card minion, PlayerState defeater)
        {
            if (GameEnded || minion == null || defeater == null || defeater.Defeated) return;
            if (!HasTrait(minion, "Sentinel")) return;
            Card env = AllPlay.FirstOrDefault(c => c.Def != null && c.Def.Code == "32173b");
            if (env == null) return;
            var hidden = env.Attachments.Where(c => c.FaceDown).ToList();
            if (hidden.Count == 0) return;
            using (As(defeater))
            {
                var p = new ChoicePrompt
                {
                    Title = env.Name,
                    Message = "센티넬 하수인을 격파했습니다. 아무 자원 1개를 내고 뒷면 동료 하나를 구출해 자기 조종으로 플레이에 놓을까요?",
                    PreviewCode = "32173b", CancelLabel = "넘어간다"
                };
                p.Add("사용한다 — 자원 1개로 동료 구출");
                if (Choose(p) != 0) return;
                Card pick = hidden.Count == 1 ? hidden[0] : PickCharacter(env.Name, hidden);
                if (pick == null) return;
                if (!W6PayAny(1, env.Name)) return;
                env.Attachments.Remove(pick);
                pick.Host = null;
                W6PutAllyUnder(pick, defeater);
                Say($"포로 구출: {Josa.QEul(pick.Name)} 구출했습니다.");
                EnforceAllyLimitAfterPlay(pick);
                Ui.Refresh();
            }
        }

        /// <summary>캠페인 승리 기록 — 역할 업그레이드 제거·미래의 과거·쥬빌리·포로·체력.</summary>
        public void W6RecordCampaignVictory()
        {
            if (Scenario == null || Scenario.CampaignKey != Progress.W6CampaignKey || Progress == null) return;
            bool side = W6CampaignSideScheme != null && !SideSchemes.Contains(W6CampaignSideScheme) &&
                        !Play.Contains(W6CampaignSideScheme);
            var fpVictory = VictoryDisplay.Where(c => c.Def != null && c.Def.Set == "future_past")
                                          .Select(c => c.Def.Code).ToList();
            var fpAll = new List<string>(fpVictory);
            foreach (Card c in EncounterDeck.Concat(EncounterDiscard).Concat(AllPlay).Concat(Minions).Concat(SideSchemes))
                if (c.Def != null && c.Def.Set == "future_past" && !fpAll.Contains(c.Def.Code)) fpAll.Add(c.Def.Code);
            // 시나리오 구성 전수조사 구간7 — Play는 활성 플레이어 영역이라, 선 플레이어가
            // 조종하는 쥬빌리나 다른 플레이어의 포로 동료가 기록에서 빠질 수 있었다.
            bool jubilee = W6Jubilee != null && AllPlay.Contains(W6Jubilee);
            var captives = AllPlay.Where(c => c.Def != null &&
                (c.Def.Code == "32089" || c.Def.Code == "32090" || c.Def.Code == "32091" || c.Def.Code == "32092"))
                .Select(c => c.Def.Code).ToList();
            // 시나리오 구성 전수조사 구간6 — 시나리오 #2 승리 지시는 플레이에
            // "들어온" 포로 동료를 기록하므로, 들어왔다가 떠난 포로도 포함한다.
            foreach (string code in W6CaptivesEntered)
                if (!captives.Contains(code)) captives.Add(code);
            // 시나리오 #3 승리 지시 — '죄수들을 찾아라'/'포로 구출' 아래에 남은 동료는
            // 남은 캠페인에서 쓸 수 없다. 포로 동료가 그 아래에 있으면 기록에서 뺀다.
            var bannedCaptives = new List<string>();
            if (Scenario.CampaignOrder == 3)
            {
                foreach (Card host in SideSchemes.Concat(AllPlay)
                             .Where(c => c.Def != null && (c.Def.Code == "32173a" || c.Def.Code == "32173b")))
                    foreach (Card under in host.Attachments)
                        if (under.Def != null && !bannedCaptives.Contains(under.Def.Code))
                            bannedCaptives.Add(under.Def.Code);
                captives.RemoveAll(code => bannedCaptives.Contains(code));
            }
            var removed = W6RoleUpgradesInPlay.Select(c => c.Def.Code).ToList();
            // 이번 판이 끝나면 역할 업그레이드는 캠페인에서 제거된다(use it or lose it).
            var hp = new List<int>();
            foreach (PlayerState p in Players)
                if (p.Identity != null) hp.Add(Math.Max(0, p.Identity.MaxHp - p.Identity.Damage));
            var heroes = new List<string> { Setup.HeroKey };
            foreach (PlayerState p in Players.Skip(1))
                if (p.HeroDeck != null) heroes.Add(p.HeroDeck.Key);
            foreach (string hk in heroes)
            {
                Progress.ApplyW6Victory(hk, Scenario, side && hk == Setup.HeroKey, fpVictory,
                    fpAll.Where(c => !fpVictory.Contains(c)).ToList(), jubilee, captives, hp, removed);
                if (bannedCaptives.Count > 0)
                    Progress.W6Of(hk).Captives.RemoveAll(code => bannedCaptives.Contains(code));
            }
            SaveProgressQuietly();
        }

        private void SaveProgressQuietly()
        {
            if (Progress == null || !Progress.AutoSave) return;
            try { ProgressStore.Save(Progress); } catch { }
        }
    }
}
