using System;
using System.Collections.Generic;
using System.Linq;

namespace MarvelChampionsPC.Engine
{
    /// <summary>v3.16.10 — 에이지 오브 아포칼립스 캠페인 슬롯(영웅마다 하나).</summary>
    public sealed class AoACampaign
    {
        public int Stage { get; set; }
        public bool Completed { get; set; }
        public bool Failed { get; set; }
        public bool? ExpertCampaign { get; set; }
        /// <summary>v3.16.40 — 캠페인 빌런 난이도 고정값(true=익스퍼트, false=스탠다드, null=아직 정하지 않음). 처음 시작 때 정해 캠페인 내내 유지한다.</summary>
        public bool? VillainExpert { get; set; }
        /// <summary>시나리오 순서 → 이번 판에 쓴 임무 부가 음모 코드.</summary>
        public Dictionary<int, string> MissionUse { get; set; } = new Dictionary<int, string>();
        /// <summary>임무 결과 — "45166a:defeated" / "45166a:failed".</summary>
        public List<string> MissionResults { get; set; } = new List<string>();
        /// <summary>격파해 이름을 지운 감독관(코드).</summary>
        public List<string> StruckOverseers { get; set; } = new List<string>();
        /// <summary>캠페인 내내 덱에 넣는 카드(겁에 질린 난민·필사의 수단).</summary>
        public List<string> DeckCards { get; set; } = new List<string>();
        /// <summary>캠페인 내내 조우 덱에 섞는 카드(북미 방파제).</summary>
        public List<string> EncounterCards { get; set; } = new List<string>();
        /// <summary>획득한 캠페인 동료(코드). 구형식 — 슬롯 주인(1P) 사본.</summary>
        public List<string> CampaignAllies { get; set; } = new List<string>();
        /// <summary>익스퍼트 캠페인 남은 체력(플레이어 순서).</summary>
        public List<int> PartyHp { get; set; } = new List<int>();
        /// <summary>이 슬롯이 듀오 캠페인으로 진행 중인가.</summary>
        public bool Duo { get; set; }
        /// <summary>플레이어별 덱 추가 카드(영웅 키 → 코드). 보상 업그레이드·서포트·필사의 수단·겁에 질린 난민.</summary>
        public Dictionary<string, List<string>> PlayerDeckCards { get; set; } =
            new Dictionary<string, List<string>>(StringComparer.Ordinal);
        /// <summary>플레이어별 캠페인 동료(영웅 키 → 코드).</summary>
        public Dictionary<string, List<string>> PlayerAllies { get; set; } =
            new Dictionary<string, List<string>>(StringComparer.Ordinal);
        /// <summary>단계별 클리어 스냅샷 — 초기화(롤백) 때 그 단계 직후 상태로 되돌린다.</summary>
        public Dictionary<int, AoACampaign> Snapshots { get; set; } = new Dictionary<int, AoACampaign>();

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

        public AoACampaign Clone()
        {
            var c = new AoACampaign
            {
                Stage = Stage, Completed = Completed, Failed = Failed, ExpertCampaign = ExpertCampaign, VillainExpert = VillainExpert,
                Duo = Duo,
                MissionResults = new List<string>(MissionResults),
                StruckOverseers = new List<string>(StruckOverseers),
                DeckCards = new List<string>(DeckCards),
                EncounterCards = new List<string>(EncounterCards),
                CampaignAllies = new List<string>(CampaignAllies),
                PartyHp = new List<int>(PartyHp)
            };
            foreach (var kv in MissionUse) c.MissionUse[kv.Key] = kv.Value;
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
        /// <summary>영웅 키 → 에이지 오브 아포칼립스 캠페인.</summary>
        public Dictionary<string, AoACampaign> AoACampaigns { get; set; } =
            new Dictionary<string, AoACampaign>(StringComparer.Ordinal);
    }

    public sealed partial class Progress
    {
        public const string AoACampaignKey = "aoa";

        public static readonly string[] AoAScenarioKeys =
            { "unus", "four_horsemen", "apocalypse", "dark_beast", "en_sabah_nur" };

        /// <summary>임무 부가 음모 5종(1/5~5/5) — 순서대로.</summary>
        public static readonly string[] AoAMissionSchemes =
            { "45166a", "45167a", "45168a", "45169a", "45170a" };

        /// <summary>감독관 하수인 5종.</summary>
        public static readonly string[] AoAOverseers =
            { "45179a", "45180a", "45181a", "45182a", "45183a" };

        public AoACampaign AoAOf(string heroKey)
        {
            if (string.IsNullOrEmpty(heroKey)) heroKey = "";
            if (!Data.AoACampaigns.TryGetValue(heroKey, out AoACampaign c) || c == null)
            {
                c = new AoACampaign();
                Data.AoACampaigns[heroKey] = c;
            }
            return c;
        }

        public AoACampaign FindAoA(string heroKey)
        {
            if (string.IsNullOrEmpty(heroKey)) return null;
            return Data.AoACampaigns.TryGetValue(heroKey, out AoACampaign c) ? c : null;
        }

        public int AoAStageOf(string heroKey)
        {
            AoACampaign c = FindAoA(heroKey);
            return c != null ? c.Stage : 0;
        }

        /// <summary>이 영웅이 그 캠페인 시나리오를 시작할 수 있는가 — 다음 단계 하나만.</summary>
        public bool IsAoAScenarioOpen(string heroKey, ScenarioInfo s)
        {
            if (s == null) return false;
            AoACampaign c = FindAoA(heroKey);
            // v3.16.11 — 패배해도 그 시나리오부터 다시 도전할 수 있다.
            if (!CampaignVisible(s)) return false;
            if (c != null && c.Completed) return false;
            return AoAStageOf(heroKey) + 1 == s.CampaignOrder;
        }

        /// <summary>
        /// 승리 기록 — 단계·임무 결과·감독관·남은 체력을 남긴다.
        /// deckCards/allies 는 플레이어별(영웅 키 → 코드) 기록이다.
        /// 시나리오 5는 '교수님 보호' 임무를 격파했을 때만 캠페인 완료로 본다.
        /// </summary>
        public int AoARecordVictory(string heroKey, ScenarioInfo s, List<string> missionResults,
                                    List<string> struckOverseers,
                                    Dictionary<string, List<string>> deckCards,
                                    List<string> encounterCards,
                                    Dictionary<string, List<string>> allies,
                                    List<int> partyHp, bool duo = false)
        {
            AoACampaign c = AoAOf(heroKey);
            c.MigrateLegacy(heroKey);
            if (duo) c.Duo = true;
            if (missionResults != null)
                foreach (string r in missionResults)
                {
                    // 같은 임무의 옛 결과는 새 결과로 교체한다(롤백 뒤 재도전 대비).
                    string code = r != null && r.Contains(":") ? r.Substring(0, r.IndexOf(':')) : r;
                    c.MissionResults.RemoveAll(x => x != null && x.StartsWith(code + ":"));
                    if (!c.MissionResults.Contains(r)) c.MissionResults.Add(r);
                }
            if (struckOverseers != null)
                foreach (string o in struckOverseers)
                    if (!c.StruckOverseers.Contains(o)) c.StruckOverseers.Add(o);
            if (deckCards != null)
                foreach (var kv in deckCards)
                    foreach (string d in kv.Value ?? new List<string>())
                    {
                        List<string> mine = c.DeckCardsFor(kv.Key);
                        if (!mine.Contains(d)) mine.Add(d);
                    }
            if (encounterCards != null)
                foreach (string d in encounterCards)
                    if (!c.EncounterCards.Contains(d)) c.EncounterCards.Add(d);
            if (allies != null)
                foreach (var kv in allies)
                    foreach (string a in kv.Value ?? new List<string>())
                    {
                        List<string> mine = c.AlliesFor(kv.Key);
                        if (!mine.Contains(a)) mine.Add(a);
                    }
            if (partyHp != null && partyHp.Count > 0) c.PartyHp = new List<int>(partyHp);
            int order = s != null ? s.CampaignOrder : 0;
            if (order >= 5)
            {
                bool saved = c.MissionResults.Any(r => r.StartsWith("45170") && r.EndsWith(":defeated"));
                if (saved)
                {
                    c.Stage = 5;
                    c.Completed = true;
                }
                else
                {
                    // 빌런을 쓰러뜨려도 교수님을 구하지 못하면 캠페인 패배 — 5단계부터 재도전.
                    if (c.Stage > 4) c.Stage = 4;
                    c.Completed = false;
                }
            }
            else if (order > c.Stage) c.Stage = order;
            c.SyncLegacy(heroKey);
            if (c.Stage > 0)
            {
                AoACampaign snap = c.Clone();
                snap.Snapshots = new Dictionary<int, AoACampaign>();
                c.Snapshots[c.Stage] = snap;
            }
            return c.Stage;
        }

        public bool IsAoACampaignCompleted(string heroKey)
        {
            AoACampaign c = FindAoA(heroKey);
            return c != null && c.Completed;
        }

        public bool IsAoACampaignFailed(string heroKey)
        {
            AoACampaign c = FindAoA(heroKey);
            return c != null && c.Failed;
        }

        /// <summary>
        /// 초기화 — target 단계부터 다시 할 수 있게 되돌린다.
        /// 스냅샷이 있으면 target-1 단계 직후 상태(임무 결과·감독관·보상·체력)까지 복원하고,
        /// 없으면(구형식 세이브) 그 단계 이후에 쓴 임무만 로그에서 지워 다시 뽑을 수 있게 한다.
        /// </summary>
        public bool AoARollback(string heroKey, int target)
        {
            AoACampaign c = FindAoA(heroKey);
            if (c == null) return false;
            int stage = Math.Max(0, Math.Min(c.Stage, target - 1));
            if (stage > 0 && c.Snapshots.TryGetValue(stage, out AoACampaign snap) && snap != null)
            {
                var keepSnaps = new Dictionary<int, AoACampaign>();
                foreach (var kv in c.Snapshots)
                    if (kv.Key <= stage && kv.Value != null) keepSnaps[kv.Key] = kv.Value.Clone();
                AoACampaign restored = snap.Clone();
                restored.Snapshots = keepSnaps;
                restored.Stage = stage;
                restored.Completed = false;
                restored.Failed = false;
                Data.AoACampaigns[heroKey] = restored;
                return true;
            }
            if (stage == 0)
            {
                bool? expert = target <= 1 ? null : c.ExpertCampaign;
                bool? villainExpert = target <= 1 ? null : c.VillainExpert;
                Data.AoACampaigns[heroKey] = new AoACampaign { ExpertCampaign = expert, VillainExpert = villainExpert };
                return true;
            }
            foreach (int ord in c.MissionUse.Keys.Where(k => k > stage).ToList())
            {
                string mission = c.MissionUse[ord];
                c.MissionResults.RemoveAll(r => r != null && r.StartsWith(mission + ":"));
                c.MissionUse.Remove(ord);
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
        // ══════════════════════════════════════════════════════ 임무 지역 상태

        /// <summary>임무 지역의 동료(플레이어 통제 밖).</summary>
        public List<Card> W83MissionAllies { get; } = new List<Card>();
        /// <summary>임무 지역의 하수인(감독관·요원).</summary>
        public List<Card> W83MissionMinions { get; } = new List<Card>();
        /// <summary>임무 부가 음모(플레이에 있지만 저지 불가).</summary>
        public Card W83MissionScheme { get; private set; }
        /// <summary>임무 팀 서포트(선 플레이어 통제).</summary>
        public Card W83MissionTeam { get; private set; }
        public bool W83MissionInPlay => W83MissionScheme != null;

        /// <summary>
        /// 임무 부가 음모에 위협을 놓는다 — 실제로 놓인 양을 돌려준다.
        /// 결정(2026-12-25): 임무 부가 음모 위협(익스퍼트 캠페인 재합류 3·그림자 왕
        /// 45180a)도 큰 힘에는 큰 책임이 따른다(30015) 등 위협 배치 난입 창을 연다
        /// (PlaceThreat 경유). 임무 음모 시작 위협(셋업 직접 대입)은 대상이 아니다.
        /// 재합류 위협은 손패를 뽑기 전 셋업 선택이라 실제로는 후보가 없어 창이
        /// 뜨지 않으며(셋업 중 30015 발동 불가 확정과 일치), 경로만 연결해 둔다.
        /// </summary>
        public int W83PlaceMissionThreat(Card scheme, int n, string source)
        {
            if (scheme == null || n <= 0) return 0;
            PlaceThreat(scheme, n, source);
            return LastPlacedThreatAmount;
        }
        private bool _w83MissionRemoving;
        private bool _w83ConsequentialDefeat;
        private readonly List<string> _w83MissionResultsThisGame = new List<string>();
        private readonly List<string> _w83StruckOverseersThisGame = new List<string>();
        private readonly Dictionary<string, List<string>> _w83EarnedDeckCardsThisGame =
            new Dictionary<string, List<string>>(StringComparer.Ordinal);
        private readonly List<string> _w83EarnedEncounterThisGame = new List<string>();
        private readonly Dictionary<string, List<string>> _w83EarnedAlliesThisGame =
            new Dictionary<string, List<string>>(StringComparer.Ordinal);
        private string _w83MissionCode = "";
        /// <summary>임무 팀 할인 — 이번 페이즈에 임무 지역에 내는 다음 동료만 -2(플레이어별).</summary>
        private readonly Dictionary<int, int> _w83MissionAllyDiscount = new Dictionary<int, int>();

        public static string W83PlayerKey(PlayerState p) =>
            p != null && p.HeroDeck != null && !string.IsNullOrEmpty(p.HeroDeck.Key) ? p.HeroDeck.Key : "";

        private void W83EarnDeckCard(PlayerState p, string code)
        {
            string key = W83PlayerKey(p);
            if (!_w83EarnedDeckCardsThisGame.TryGetValue(key, out List<string> list))
                _w83EarnedDeckCardsThisGame[key] = list = new List<string>();
            if (!list.Contains(code)) list.Add(code);
        }

        private void W83EarnAlly(PlayerState p, string code)
        {
            string key = W83PlayerKey(p);
            if (!_w83EarnedAlliesThisGame.TryGetValue(key, out List<string> list))
                _w83EarnedAlliesThisGame[key] = list = new List<string>();
            if (!list.Contains(code)) list.Add(code);
        }

        /// <summary>교수님 보호(45170a) — 프로페서 X는 이번 판에 플레이에 들어올 수 없다.</summary>
        public bool W83ProfessorXBlocked(Card card)
        {
            if (card == null || card.Def == null) return false;
            if (_w83MissionCode != "45170a" || W83MissionScheme == null) return false;
            return card.Def.En == "Professor X" || card.Def.Code == "32019" || card.Def.Code == "37017";
        }

        /// <summary>필사의 수단(45176) — 장착된 동료 저지/공격 +1.</summary>
        public int W83AllyStatBonus(Card ally, bool atk)
        {
            if (ally == null) return 0;
            return ally.Attachments.Any(a => a.Def != null && a.Def.Code == "45176" && !IsTextBlanked(a)) ? 1 : 0;
        }

        /// <summary>피해 면역 — 임무 감독관 · 글래디에이터(45140) · 아포칼립스(45105b+프렐레이트) · 북미 방파제(45177).</summary>
        public bool W83DamageImmune(Card target, string source)
        {
            if (W83MissionMinionImmune(target)) return true;
            if (!IsW83Box || target == null || target.Def == null) return false;
            if (target.Def.Code == "45140" && !IsTextBlanked(target) && W83FindSide("45146") != null)
            {
                Say("글래디에이터: '결투 재판'이 플레이에 있는 동안 피해를 받을 수 없습니다.");
                return true;
            }
            if (target == Villain && IsApocalypseScenario && W83NoLongerWorthyAttached && W83PrelateInPlay)
            {
                Say("더는 자격이 없는: 프렐레이트 하수인이 플레이에 있는 동안 아포칼립스는 피해를 받을 수 없습니다.");
                return true;
            }
            if (target == Villain)
            {
                Card wall = W83FindSide("45177");
                if (wall != null && !IsTextBlanked(wall))
                {
                    Say("북미 방파제: 빌런은 피해를 받을 수 없습니다.");
                    return true;
                }
            }
            return false;
        }

        public bool W83InCampaign =>
            IsW83Box && Scenario != null && Scenario.IsCampaign && Scenario.CampaignKey == Progress.AoACampaignKey;

        /// <summary>캠페인 셋업 — 각 시나리오 Campaign Instructions: Setup 순서대로.</summary>
        public void W83CampaignSetup()
        {
            if (!W83InCampaign || Progress == null) return;
            AoACampaign camp = Progress.AoAOf(Setup.HeroKey);
            camp.MigrateLegacy(Setup.HeroKey);
            if (PlayerCount > 1) camp.Duo = true;
            int order = Scenario.CampaignOrder;
            bool expertCampaign = camp.ExpertCampaign == true;
            // 1) 아포칼립스의 시대 모듈러 세트를 조우 덱에 섞는다(이미 고정 모듈러로 들어간 시나리오는 제외).
            if (!(Scenario.FixedModules.Contains("age_of_apocalypse")))
            {
                foreach (string code in new[] { "45164", "45164", "45165", "45165" })
                {
                    Card c = NewCard(code);
                    c.Zone = Zone.EncounterDeck;
                    EncounterDeck.Add(c);
                }
                Shuffle(EncounterDeck);
            }
            // 2) 캠페인 로그로 조우 덱에 섞는 카드(북미 방파제 — 방파제 파괴 미격파 보상).
            foreach (string code in camp.EncounterCards)
            {
                if (EncounterDeck.Any(c => c.Def != null && c.Def.Code == code)) continue;
                Card c = NewCard(code);
                c.Zone = Zone.EncounterDeck;
                EncounterDeck.Add(c);
            }
            if (camp.EncounterCards.Count > 0) Shuffle(EncounterDeck);
            // 3) 플레이어별 캠페인 덱 카드(필사의 수단·겁에 질린 난민·보상 업그레이드/서포트·캠페인 동료).
            //    덱 최소 장수에 세지 않는 추가 카드라, 각자 자기 덱에 섞는다.
            foreach (PlayerState p in Players)
            {
                string key = W83PlayerKey(p);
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
            // 4) 임무 부가 음모 — 1~4단계는 로그에서 지워지지 않은 것 중 무작위, 5단계는 교수님 보호 고정.
            //    시작 위협은 5[per_hero]다(실물 카드 확인).
            string mission = order >= 5 ? "45170a" : PickW83Mission(camp, order);
            _w83MissionCode = mission;
            Card ms = NewCard(mission);
            ms.Zone = Zone.Play;
            ms.Threat = ms.Def.BaseThreat * PlayerCount;
            SideSchemes.Add(ms);
            W83MissionScheme = ms;
            camp.MissionUse[order] = mission;
            Say($"캠페인: 임무 부가 음모 '{ms.Name}' (위협 {ms.Threat}) — 임무 지역에 놓습니다.");
            // 5) 감독관 하수인 — 로그에서 지워지지 않은 것 중 무작위. 체력 5[per_hero].
            var pool = Progress.AoAOverseers.Where(o => !camp.StruckOverseers.Contains(o)).ToList();
            if (pool.Count > 0)
            {
                string over = pool[Rng.Next(pool.Count)];
                Card ov = NewCard(over);
                ov.Zone = Zone.Play;
                ov.MaxHp = ov.Def.Hp * PlayerCount;
                if (ov.Def.ToughOnEntry) ov.Status |= Status.Tough;
                W83MissionMinions.Add(ov);
                Say($"캠페인: 감독관 {Josa.QEul(ov.Name)} 임무 지역에 놓습니다. (HP {ov.MaxHp})");
            }
            // 6) 임무 팀 — 선 플레이어가 조종한다. 버릴 수 없다.
            PlayerState first = Players[Math.Max(0, Math.Min(Players.Count - 1, FirstPlayerIndex))];
            Card team = NewCard("45171a");
            team.Zone = Zone.Play;
            team.Owner = first;
            first.Play.Add(team);
            W83MissionTeam = team;
            Say($"캠페인: {Josa.Iga(first.Label)} '임무 팀'을 받습니다.");
            // 7) 익스퍼트 캠페인: 지난 판 남은 체력으로 시작하고, 임무 음모에 위협 3을 놓아
            //    전회복할 수 있다(탈락했던 플레이어의 재합류도 같은 방법).
            if (expertCampaign && order > 1 && camp.PartyHp.Count > 0)
            {
                for (int i = 0; i < Players.Count && i < camp.PartyHp.Count; i++)
                {
                    PlayerState p = Players[i];
                    if (p.Identity == null) continue;
                    int baseHp = p.HeroDef != null ? p.HeroDef.Hp : p.Identity.MaxHp;
                    int remain = camp.PartyHp[i];
                    if (remain <= 0)
                    {
                        var q = new ChoicePrompt
                        {
                            Title = "익스퍼트 캠페인",
                            Message = $"{Josa.Eun(p.Label)} 지난 시나리오에서 탈락했습니다. 임무 부가 음모에 위협 3을 놓고 전회복해 재합류할까요?",
                            Cancelable = false, PlayerIndex = p.Index, PlayerLabel = p.Label
                        };
                        q.Add("위협 3을 놓고 전회복한다");
                        q.Add("재합류하지 않는다");
                        if (Choose(q) == 0)
                        {
                            p.Defeated = false;
                            p.Identity.Damage = 0;
                            int placedRejoin = W83PlaceMissionThreat(ms, 3, "익스퍼트 캠페인 재합류");
                            Say($"익스퍼트 캠페인: {Josa.Iga(p.Label)} 임무 음모에 위협 {placedRejoin}을 놓고 전회복해 재합류합니다. (임무 위협 {ms.Threat})");
                        }
                        else p.Defeated = true;
                    }
                    else if (remain < baseHp)
                    {
                        p.Identity.Damage = Math.Max(p.Identity.Damage, baseHp - remain);
                        var q = new ChoicePrompt
                        {
                            Title = "익스퍼트 캠페인",
                            Message = $"{p.Label}의 남은 체력은 {remain}/{baseHp}입니다. 임무 부가 음모에 위협 3을 놓고 전회복할까요?",
                            Cancelable = false, PlayerIndex = p.Index, PlayerLabel = p.Label
                        };
                        q.Add("위협 3을 놓고 전회복한다");
                        q.Add("남은 체력으로 시작한다");
                        if (Choose(q) == 0)
                        {
                            p.Identity.Damage = 0;
                            int placedHeal = W83PlaceMissionThreat(ms, 3, "익스퍼트 캠페인 전회복");
                            Say($"익스퍼트 캠페인: {Josa.Iga(p.Label)} 임무 음모에 위협 {placedHeal}을 놓고 전회복합니다. (임무 위협 {ms.Threat})");
                        }
                        else Say($"익스퍼트 캠페인: {Josa.Eun(p.Label)} 체력 {remain}으로 시작합니다.");
                    }
                }
            }
            // 8) 각 플레이어가 덱에서 동료 1장을 찾아 손에 넣는다(손패 크기에 셈, 덱은 섞는다).
            //    익스퍼트 캠페인은 히어로와 특성을 공유하는 동료만 고를 수 있다.
            foreach (PlayerState p in PlayersInPlayerOrder())
            {
                if (p.Defeated) continue;
                using (As(p))
                {
                    var allies = Deck.Where(c => c.Def != null && c.Def.Kind == CardType.Ally &&
                        (!expertCampaign || W83SharesTraitWithHero(p, c))).ToList();
                    if (allies.Count == 0)
                    {
                        Say($"{p.Label}: 덱에서 찾을 수 있는 동료가 없습니다.");
                        continue;
                    }
                    Card ally = allies.Count == 1 ? allies[0] : PickCharacter(
                        $"{p.Label} — 덱에서 찾아 손에 넣을 동료", allies, true);
                    if (ally == null) ally = allies[0];
                    Deck.Remove(ally);
                    EnterHand(Active, ally);
                    ally.Zone = Zone.Hand;
                    Shuffle(Deck);
                    Say($"{p.Label}: 덱에서 동료 {Josa.QEul(ally.Name)} 찾아 손에 넣습니다.");   // 잔존 근사 17 — 반응은 EnterHand 훅
                }
            }
            // 9) 임무별 셋업 지시(캠페인 로그 Setup 칸).
            switch (mission)
            {
                case "45166a":
                    for (int i = 0; i < PlayerCount; i++)
                    {
                        Card d = NewCard("45176");
                        d.Zone = Zone.SetAside;
                        SetAside.Add(d);
                    }
                    Say("임무 셋업(시애틀 코어 해방): 필사의 수단 카드를 따로 빼 둡니다.");
                    break;
                case "45167a":
                    foreach (PlayerState p in PlayersInPlayerOrder())
                    {
                        if (p.Defeated) continue;
                        Card ref1 = NewCard("45178");
                        ref1.Zone = Zone.Deck;
                        ref1.Owner = p;
                        p.Deck.Add(ref1);
                        Shuffle(p.Deck);
                    }
                    Say("임무 셋업(생존자 대피): 각 플레이어의 덱에 '겁에 질린 난민'을 섞습니다.");
                    break;
                case "45168a":
                    if (!EncounterDeck.Any(c => c.Def != null && c.Def.Code == "45177") &&
                        W83FindSide("45177") == null)
                    {
                        Card wall = NewCard("45177");
                        wall.Zone = Zone.EncounterDeck;
                        EncounterDeck.Add(wall);
                        Shuffle(EncounterDeck);
                    }
                    Say("임무 셋업(방파제 파괴): '북미 방파제'를 조우 덱에 섞습니다.");
                    break;
                case "45169a":
                    foreach (string ally in new[] { "45172", "45173", "45174", "45175" })
                    {
                        Card a = NewCard(ally);
                        a.Zone = Zone.SetAside;
                        SetAside.Add(a);
                    }
                    Say("임무 셋업(실종 뮤턴트 수색): 캠페인 동료 4명을 따로 빼 둡니다.");
                    break;
                case "45170a":
                    Say("임무 셋업(교수님 보호): 이번 판에 프로페서 X는 플레이에 들어올 수 없습니다.");
                    break;
            }
            Ui.Refresh();
        }

        private bool W83SharesTraitWithHero(PlayerState p, Card ally)
        {
            if (p == null || p.HeroDef == null || ally == null || ally.Def == null) return false;
            var heroTraits = (p.HeroDef.Traits ?? "").Split(new[] { '.', ',' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(t => t.Trim()).Where(t => t.Length > 0).ToList();
            return heroTraits.Any(t => HasTrait(ally, t));
        }

        private string PickW83Mission(AoACampaign camp, int order)
        {
            var used = new List<string>();
            foreach (string r in camp.MissionResults)
            {
                int i = r.IndexOf(':');
                if (i > 0) used.Add(r.Substring(0, i));
            }
            var available = Progress.AoAMissionSchemes.Where(m => m != "45170a" && !used.Contains(m)).ToList();
            if (available.Count == 0) return "45166a";
            return available[Rng.Next(available.Count)];
        }

        // ══════════════════════════════════════════════════════ 임무 지역 규칙

        /// <summary>이전 판의 임무 지역 상태를 비운다.</summary>
        public void W83ResetMissionState()
        {
            W83MissionAllies.Clear();
            W83MissionMinions.Clear();
            W83MissionScheme = null;
            W83MissionTeam = null;
            _w83MissionCode = "";
            _w83MissionResultsThisGame.Clear();
            _w83StruckOverseersThisGame.Clear();
            _w83EarnedDeckCardsThisGame.Clear();
            _w83EarnedEncounterThisGame.Clear();
            _w83EarnedAlliesThisGame.Clear();
            _w83MissionAllyDiscount.Clear();
        }

        /// <summary>
        /// 카드가 손에 들어온 뒤 — 겁에 질린 난민(45178) 강제 반응과
        /// 캠페인 동료(45172~45175)의 선택 반응. 잔존 근사 17부터 손 진입
        /// 공용 진입점(EnterHand → OnCardEnteredHand)이 전 경로에서 부른다.
        /// </summary>
        public void W83AfterCardEntersHand(PlayerState owner, Card card)
        {
            if (card == null || card.Def == null || owner == null || GameEnded) return;
            if (card.Def.Code == "45178")
            {
                // 강제 반응: 손에 들어온 뒤 이 카드를 공개한다. 그 뒤 카드 1장을 뽑는다.
                using (As(owner))
                {
                    Hand.Remove(card);
                    card.Zone = Zone.Play;
                    card.Owner = owner;
                    Play.Add(card);
                    Say($"{owner.Label}: '겁에 질린 난민'을 공개합니다. 카드 1장을 뽑습니다.");
                    DrawToHand(1);
                }
                Ui.Refresh();
                return;
            }
            if (card.Def.Code == "45172" || card.Def.Code == "45173" ||
                card.Def.Code == "45174" || card.Def.Code == "45175")
            {
                using (As(owner)) W83CampaignAllyResponse(card);
            }
        }

        /// <summary>의무 카드 — 플레이 영역에 남아 일상 행동으로 해제한다.</summary>
        public bool W83ResolveObligation(Card c)
        {
            if (c == null || c.Def == null) return false;
            switch (c.Def.Code)
            {
                case "45072":   // 사냥당함
                case "45080":   // 다가오는 것
                    c.Zone = Zone.Play;
                    c.Owner = Active;
                    Play.Add(c);
                    Say($"의무 카드 {Josa.QIga(c.Name)} 플레이 영역에 놓입니다. (일상 행동으로 해제)");
                    return true;
                case "45178":   // 겁에 질린 난민 — 손에 들어온 뒤 공개+드로우(원문 순서대로 손 경유)
                    c.Zone = Zone.Hand;
                    c.Owner = Active;
                    EnterHand(Active, c);   // 구간45 A7·잔존 근사 17 — 손 진입 강제 반응 공용 경로
                    return true;
            }
            return false;
        }

        /// <summary>
        /// 임무 팀(45171a/b) — 선 플레이어(조종자)만, 자기 턴에 소진해 쓴다.
        /// a면: 임무 수행 또는 이번 페이즈 임무 지역 다음 동료 비용 -2.
        /// b면(임무 격파 뒤): 플레이어 1명을 정해 카드 1장 뽑기.
        /// </summary>
        public void W83MissionTeamAction(Card team)
        {
            if (team == null || team.Def == null) return;
            PlayerState owner = team.Owner ?? Active;
            if (Active != owner)
            {
                Say($"임무 팀은 조종자인 {owner.Label}만 사용할 수 있습니다.");
                Ui.Sound(SoundKind.Deny);
                return;
            }
            if (team.Exhausted) { Say("임무 팀이 이미 소진되었습니다."); Ui.Sound(SoundKind.Deny); return; }
            if (team.Def.Code == "45171b")
            {
                PlayerState target = owner;
                if (Players.Count > 1)
                {
                    var q = new ChoicePrompt
                    {
                        Title = "임무 팀 (완료)",
                        Message = "카드 1장을 뽑을 플레이어를 정합니다.",
                        Cancelable = false, PlayerIndex = owner.Index, PlayerLabel = owner.Label
                    };
                    foreach (PlayerState p in Players) q.Add(p.Label);
                    int idx = Choose(q);
                    if (idx >= 0 && idx < Players.Count) target = Players[idx];
                }
                team.Exhausted = true;
                Say($"임무 팀: {Josa.Iga(target.Label)} 카드 1장을 뽑습니다.");
                using (As(target)) DrawToHand(1);
                Ui.Refresh();
                return;
            }
            if (W83MissionScheme == null) { Say("임무 팀: 지금은 임무 지역이 없습니다."); return; }
            var p2 = new ChoicePrompt
            {
                Title = "임무 팀",
                Message = "하나를 선택합니다.",
                Cancelable = false, PlayerIndex = owner.Index, PlayerLabel = owner.Label
            };
            p2.Add("임무 수행을 한다");
            p2.Add("이번 페이즈에 임무 지역에 내는 다음 동료의 비용 -2");
            if (Choose(p2) == 0)
            {
                team.Exhausted = true;
                W83MissionAttempt(team);
            }
            else
            {
                _w83MissionAllyDiscount[owner.Index] = 2;
                team.Exhausted = true;
                Say("임무 팀: 이번 페이즈에 임무 지역에 내는 다음 동료의 비용이 2 줄어듭니다.");
            }
            Ui.Refresh();
        }

        /// <summary>임무 지역 동료 할인액(이번 페이즈, 해당 플레이어).</summary>
        public int W83MissionDiscountFor(PlayerState p) =>
            p != null && _w83MissionAllyDiscount.TryGetValue(p.Index, out int v) ? v : 0;

        /// <summary>임무 지역에 동료를 냈을 때 할인을 소모한다.</summary>
        public void W83ConsumeMissionDiscount(PlayerState p)
        {
            if (p == null) return;
            _w83MissionAllyDiscount.Remove(p.Index);
        }

        private Card _w83PendingAlly;
        private bool _w83PendingToMission;

        /// <summary>동료를 내기 전(비용 계산 전) 임무 지역/내 영역 중 어디에 낼지 묻는다.</summary>
        public bool W83AskAllyDestination(Card card)
        {
            var q = new ChoicePrompt
            {
                Title = "동료 플레이",
                Message = "이 동료를 임무 지역에 낼까요? (임무 지역 동료는 임무 수행에 씁니다)",
                Cancelable = false, PlayerIndex = Active.Index, PlayerLabel = Active.Label
            };
            q.Add("내 플레이 영역에 낸다");
            q.Add("임무 지역에 낸다");
            _w83PendingAlly = card;
            _w83PendingToMission = Choose(q) == 1;
            return _w83PendingToMission;
        }

        /// <summary>임무 지역에 내기로 한 동료의 비용 할인(임무 팀).</summary>
        public int W83AllyMissionDiscount(CardDef def)
        {
            if (def == null || def.Kind != CardType.Ally) return 0;
            if (_w83PendingAlly == null || _w83PendingAlly.Def != def || !_w83PendingToMission) return 0;
            return W83MissionDiscountFor(Active);
        }

        /// <summary>미리 정한 동료 목적지를 꺼낸다(정하지 않았으면 null).</summary>
        public bool? W83TakePendingDestination(Card card)
        {
            if (_w83PendingAlly == null || !ReferenceEquals(_w83PendingAlly, card)) return null;
            bool toMission = _w83PendingToMission;
            _w83PendingAlly = null;
            _w83PendingToMission = false;
            return toMission;
        }

        /// <summary>페이즈가 끝나면 임무 팀 할인은 사라진다.</summary>
        public void W83ClearMissionDiscounts()
        {
            _w83MissionAllyDiscount.Clear();
        }

        /// <summary>의무 카드의 일상 행동(사냥당함·다가오는 것·겁에 질린 난민).</summary>
        public void W83ObligationAction(Card card)
        {
            if (card == null || card.Def == null) return;
            if (card.Owner != null && Players.Contains(card.Owner) && Active != card.Owner)
            { Say($"{Josa.Eun(card.Name)} 조종자인 {card.Owner.Label}만 해제할 수 있습니다."); Ui.Sound(SoundKind.Deny); return; }
            if (Form != Form.AlterEgo) { Say($"{Josa.Eun(card.Name)} 일상 행동입니다."); Ui.Sound(SoundKind.Deny); return; }
            switch (card.Def.Code)
            {
                case "45178":
                    if (Identity == null || Identity.Exhausted) { Say("아이덴티티가 이미 소진되었습니다."); Ui.Sound(SoundKind.Deny); return; }
                    Identity.Exhausted = true;
                    Play.Remove(card);
                    card.Zone = Zone.Removed;
                    Say("겁에 질린 난민: 게임에서 제거합니다.");
                    break;
                case "45072":   // 사냥당함 — 손에서 카드 1장(아무 카드)을 버리고 이 카드를 버린다
                    if (Hand.Count == 0) { Say("버릴 카드가 없습니다."); Ui.Sound(SoundKind.Deny); return; }
                    Card pick = Hand.Count == 1 ? Hand[0] : PickCharacter("사냥당함 — 버릴 카드", Hand.ToList());
                    if (pick == null) return;
                    DiscardFromHand(pick, "사냥당함");
                    DiscardFromPlay(card, "사냥당함");
                    break;
                default:
                    W83DrawingNearAction(card);
                    break;
            }
            Ui.Refresh();
        }

        /// <summary>
        /// 캠페인 동료(45172~45175) — "손에 들어온 뒤" 선택 반응이라 선택 창을 연다.
        /// 등장(플레이) 시점이 아니다.
        /// </summary>
        public void W83CampaignAllyResponse(Card ally)
        {
            if (ally == null || ally.Def == null || GameEnded) return;
            string effect;
            switch (ally.Def.Code)
            {
                case "45172": effect = "메인 음모에서 위협 2를 제거합니다."; break;
                case "45173": effect = "빌런에게 피해 2점을 줍니다."; break;
                case "45174": effect = "빌런을 혼란 상태로 만듭니다."; break;
                case "45175": effect = "당신의 아이덴티티에게 강인함 상태 카드를 줍니다."; break;
                default: return;
            }
            var q = new ChoicePrompt
            {
                Title = ally.Name,
                Message = $"반응: {Josa.Iga(ally.Name)} 손에 들어왔습니다. {effect}",
                Cancelable = true, CancelLabel = "사용하지 않음",
                PlayerIndex = Active.Index, PlayerLabel = Active.Label
            };
            q.Add("반응을 사용한다");
            if (Choose(q) != 0) return;
            switch (ally.Def.Code)
            {
                case "45172":
                    Say("데스티니: 메인 음모에서 위협 2를 제거합니다.");
                    RemoveThreat(MainScheme, 2, "데스티니");
                    break;
                case "45173":
                    {
                        Card v = PickVillainForEffect("블링크 — 피해 2점을 줄 빌런");
                        if (v != null) { Say("블링크: 빌런에게 피해 2점."); DealDamage(v, 2, false, "블링크"); }
                        break;
                    }
                case "45174":
                    {
                        Card v = PickVillainForEffect("모프 — 혼란 상태로 만들 빌런");
                        if (v != null) { Say("모프: 빌런을 혼란 상태로 만듭니다."); AddStatus(v, Status.Confused, "혼란"); }
                        break;
                    }
                case "45175":
                    Say("엑스맨: 아이덴티티에게 강인함 상태 카드를 줍니다.");
                    if (Identity != null) AddStatus(Identity, Status.Tough, "강인함");
                    break;
            }
            Ui.Refresh();
        }

        /// <summary>동료를 임무 지역에 낸다 — 플레이어 통제 밖, 동료 한도에 들지 않는다. 등장 능력은 본문 무효라 발동하지 않는다.</summary>
        public void W83PlayAllyToMission(Card card)
        {
            if (card == null) return;
            card.Zone = Zone.Play;
            card.Owner = Active;
            if (!W83MissionAllies.Contains(card)) W83MissionAllies.Add(card);
            InitEntryCounters(card);
            if (card.Def != null && card.Def.ToughOnEntry) card.Status |= Status.Tough;
            W83ConsumeMissionDiscount(Active);
            Say($"{Josa.Eul(card.Name)} 임무 지역에 냅니다. (텍스트 상자는 특성만 남기고 없는 것으로 취급)");
            Ui.Sound(SoundKind.PlayCard);
            Ui.Refresh();
        }

        /// <summary>임무 부가 음모는 저지할 수 없다 — 위협 제거는 임무 수행으로만.</summary>
        public bool W83BlocksThreatRemoval(Card scheme)
        {
            if (scheme == null || scheme != W83MissionScheme) return false;
            if (_w83MissionRemoving) return false;
            return true;
        }

        /// <summary>감독관은 임무 지역에 다른 하수인이 있는 동안 피해를 받지 않는다(요원 본인은 해당 없음).</summary>
        public bool W83MissionMinionImmune(Card m)
        {
            if (m == null || m.Def == null || !W83MissionMinions.Contains(m)) return false;
            if (m.Def.Set != "overseer") return false;
            if (IsTextBlanked(m)) return false;
            return W83MissionMinions.Any(x => x != m && x != null && x.Damage < x.MaxHp);
        }

        /// <summary>임무 지역 하수인 격파 기록 — 감독관이면 캠페인 로그에서 이름을 지울 후보가 된다.</summary>
        public void W83NoteMissionMinionDefeated(Card m)
        {
            if (m == null || m.Def == null) return;
            if (m.Def.Set == "overseer" && !_w83StruckOverseersThisGame.Contains(m.Def.Code))
            {
                _w83StruckOverseersThisGame.Add(m.Def.Code);
                Say($"감독관 '{m.Name}' 격파 — 시나리오 승리 시 캠페인 로그에서 이름을 지웁니다.");
            }
        }

        /// <summary>임무 지역의 동료/하수인 목록을 정리한다(격파·이탈 반영).</summary>
        public void W83MissionCleanup()
        {
            foreach (Card a in W83MissionAllies.ToList())
                if (a.Damage >= a.MaxHp || a.Zone == Zone.Discard || a.Zone == Zone.Removed)
                    W83RemoveFromMission(a);
            foreach (Card m in W83MissionMinions.ToList())
            {
                if (m.Damage >= m.MaxHp && m.Zone == Zone.Play)
                {
                    W83NoteMissionMinionDefeated(m);
                    foreach (Card att in m.Attachments.ToList())
                    {
                        m.Attachments.Remove(att);
                        att.Host = null;
                        ResetCard(att);
                        if (att.Owner != null && Players.Contains(att.Owner))
                        {
                            att.Zone = Zone.Discard;
                            att.Owner.Discard.Add(att);
                        }
                        else ToEncounterDiscard(att);
                    }
                    ResetCard(m);
                    if (m.Def != null && m.Def.Set == "overseer")
                    {
                        // 감독관은 승리 5 — 격파되면 승리 영역으로 간다.
                        m.Zone = Zone.Victory;
                        if (!VictoryDisplay.Contains(m)) VictoryDisplay.Add(m);
                        Say($"감독관 {Josa.QEul(m.Name)} 승리 영역에 넣습니다. (승리 5)");
                    }
                    else ToEncounterDiscard(m);
                }
                if (m.Zone == Zone.EncounterDiscard || m.Zone == Zone.Removed || m.Zone == Zone.Victory ||
                    m.Damage >= m.MaxHp)
                    W83MissionMinions.Remove(m);
            }
            W83CheckMissionDefeated();
        }

        /// <summary>임무 지역을 떠난 카드는 소유자의 버린 더미로 간다.</summary>
        public void W83RemoveFromMission(Card c)
        {
            if (c == null) return;
            if (W83MissionMinions.Contains(c) && W65PsionicShieldSave(c)) return;   // 항목10 — 임무 이탈 대신 치료
            // 대기 3번 — 임무 지역 동료 이탈도 플레이 이탈이라 초인 유괴가 먼저 끼워 넣는다.
            if (W83MissionAllies.Contains(c) && AllyLeavesPlay(c, "버린 더미")) { W83MissionAllies.Remove(c); return; }
            bool wasAlly = W83MissionAllies.Remove(c);
            W83MissionMinions.Remove(c);
            foreach (Card att in c.Attachments.ToList())
            {
                c.Attachments.Remove(att);
                att.Host = null;
                ResetCard(att);
                if (att.Owner != null && Players.Contains(att.Owner))
                {
                    att.Zone = Zone.Discard;
                    att.Owner.Discard.Add(att);
                }
                else ToEncounterDiscard(att);
            }
            ResetCard(c);
            if (c.Owner != null && Players.Contains(c.Owner))
            {
                c.Zone = Zone.Discard;
                if (!c.Owner.Discard.Contains(c)) c.Owner.Discard.Add(c);
            }
            else if (c.Def != null && c.Def.Faction == Faction.Encounter) ToEncounterDiscard(c);
            else
            {
                c.Zone = Zone.Discard;
                Discard.Add(c);
            }
            if (wasAlly) Say($"{Josa.Iga(c.Name)} 임무 지역을 떠나 소유자의 버린 더미로 갑니다.");
        }

        /// <summary>임무 음모 위협 0 + 임무 지역 하수인 없음이면 격파된다.</summary>
        public bool W83CheckMissionDefeated()
        {
            Card scheme = W83MissionScheme;
            if (scheme == null || GameEnded) return false;
            if (scheme.Threat > 0) return false;
            if (W83MissionMinions.Any(m => m != null && m.Damage < m.MaxHp)) return false;
            W83MissionDefeated();
            return true;
        }

        /// <summary>
        /// 임무 수행 5단계(룰북 Mission Attempts):
        /// 1) 임무 지역 동료 수만큼 덱 맨 위를 버린다. 감독관 임무 반응은 버린 뒤에 해결한다
        ///    (어비스가 붙인 와일드 카드는 수행에 쓸 수 없다).
        /// 2) 버린 카드를 서로 다른 동료에게 배정 — 자원 아이콘이 맞으면 참가.
        ///    미스터 시니스터가 있으면 같은 자원 아이콘 카드를 동료 둘 이상에게 배정할 수 없다.
        /// 3~4) 참가자 공격력 합계만큼의 피해 풀을 임무 지역 적에게 하나씩 준다.
        /// 5) 참가자 저지력 합계만큼 임무 음모 위협을 제거한다.
        /// 그 뒤 임무 음모의 강제 반응(도전 카운터+동료 피해)을 해결한다.
        /// </summary>
        public void W83MissionAttempt(Card team)
        {
            Card scheme = W83MissionScheme;
            if (scheme == null) { Say("임무 지역에 임무 부가 음모가 없습니다."); return; }
            if (!Players.Contains(Active) || Active.Defeated) return;
            W83MissionCleanup();
            if (W83MissionScheme == null) return;   // 정리 중 격파돼 뒤집혔다
            var allies = W83MissionAllies.Where(a => a != null && a.Damage < a.MaxHp).ToList();
            int x = allies.Count;
            var discarded = new List<Card>();
            for (int i = 0; i < x; i++)
            {
                if (Deck.Count == 0 && !RefillPlayerDeckIfEmpty()) break;
                if (Deck.Count == 0) break;
                Card c = TopDiscardCandidate();   // 봇 검수(별건) — 공용 덱 위 버리기(거울의 미로·재순환·반응)
                if (c == null) break;
                discarded.Add(c);
            }
            Say($"임무 수행: 덱 맨 위 {discarded.Count}장을 버립니다. (임무 지역 동료 {allies.Count}명)" +
                (discarded.Count > 0
                    ? " — " + string.Join(", ", discarded.Select(W83MissionCardLabel)) : ""));
            if (discarded.Count > 0) Ui.RevealTaken(discarded, "임무 수행 — 버린 카드");
            // 감독관 임무 반응 — 카드를 버린 뒤, 배정 전에 해결한다.
            var usable = new List<Card>(discarded);
            W83OverseerMissionResponses(discarded, usable, allies);
            if (GameEnded) return;
            W83MissionCleanup();
            if (W83MissionScheme == null) return;
            allies = W83MissionAllies.Where(a => a != null && a.Damage < a.MaxHp).ToList();
            // 배정 — 참가를 최대화하는 배정을 찾는다(플레이어 선택의 근사: 최적 배정).
            bool sinister = W83MissionMinions.Any(m => m != null && m.Def != null &&
                m.Def.Code == "45179a" && m.Damage < m.MaxHp && !IsTextBlanked(m));
            var assignments = W83AssignMissionCards(usable, allies, sinister);
            var participants = assignments.Select(p => p.Ally).ToList();
            var unassigned = usable.Where(c => !assignments.Any(p => p.Card == c)).ToList();
            string assignText = assignments.Count > 0
                ? string.Join(", ", assignments.Select(p =>
                    $"{W83MissionCardLabel(p.Card)} → {W83MissionAllyLabel(p.Ally)}"))
                : "배정 없음";
            if (unassigned.Count > 0)
                assignText += " / 미배정: " + string.Join(", ", unassigned.Select(W83MissionCardLabel));
            Say($"임무 수행: 참가 동료 {participants.Count}명 — {assignText}");
            Ui.Notify("임무 수행 — 배정 결과", assignText);
            // 피해 풀 — 적이 여럿이면 어느 적부터 줄지 고른다.
            int pool = participants.Sum(a => W83MissionAllyStat(a, true));
            Say($"임무 수행: 공격력 합계 {pool}");
            while (pool > 0 && !GameEnded)
            {
                var targets = W83MissionMinions.Where(m => m != null && m.Damage < m.MaxHp &&
                    !W83MissionMinionImmune(m)).ToList();
                if (targets.Count == 0) break;
                Card t = targets.Count == 1 ? targets[0]
                    : PickCharacter($"임무 수행 — 피해 풀 {pool}점을 줄 적", targets, true);
                if (t == null) t = targets[0];
                int amount = pool;
                if (targets.Count > 1 || W83MissionMinions.Count(m => m != null && m.Damage < m.MaxHp) > 1)
                {
                    int need = Math.Max(1, t.MaxHp - t.Damage);
                    if (need < pool)
                    {
                        var q = new ChoicePrompt
                        {
                            Title = "임무 수행",
                            Message = $"{t.Name}에게 피해 풀에서 몇 점을 줄까요? (남은 풀 {pool}, 적 체력 {need})",
                            Cancelable = false, PlayerIndex = Active.Index, PlayerLabel = Active.Label
                        };
                        q.Add($"격파에 필요한 {need}점만 준다");
                        q.Add($"전부 {pool}점을 준다");
                        amount = Choose(q) == 0 ? need : pool;
                    }
                }
                int before = t.Damage;
                bool wasTough = t.Tough;
                DealDamage(t, amount, false, "임무 수행");
                int dealt = Math.Max(0, t.Damage - before);
                // 강인함이 막았으면 그만큼의 풀은 소모된 것으로 본다(피해 1회분).
                pool -= dealt > 0 ? Math.Min(amount, dealt + Math.Max(0, amount - dealt)) : amount;
                if (t.Damage >= t.MaxHp) W83NoteMissionMinionDefeated(t);
                W83MissionCleanup();
                if (W83MissionScheme == null) return;
                if (dealt == 0 && !wasTough) break;   // 면역 등으로 전혀 안 들어가면 무한 루프 방지
            }
            if (GameEnded || W83MissionScheme == null) return;
            // 위협 제거 — 참가자 저지력 합계(수행 중 쓰러진 참가자는 제외).
            var aliveParticipants = participants.Where(a => W83MissionAllies.Contains(a) && a.Damage < a.MaxHp).ToList();
            int thw = aliveParticipants.Sum(a => W83MissionAllyStat(a, false));
            if (thw > 0)
            {
                _w83MissionRemoving = true;
                try { RemoveThreat(scheme, thw, "임무 수행", ThreatRemovalSource.Direct); }
                finally { _w83MissionRemoving = false; }
            }
            Say($"임무 수행: 저지력 합계 {thw} — 임무 음모 위협 {Math.Max(0, scheme.Threat)}");
            // 위협 0 + 하수인 없음이면 여기서 격파·뒤집기. 도전 카운터 강제 반응은
            // 뒤집힌 뒤에는 해결하지 않는다(격파가 우선).
            if (W83CheckMissionDefeated()) { Ui.Refresh(); return; }
            // 강제 반응: 도전 카운터 1 + 임무 지역 각 동료에게 피해 1.
            scheme.Counters++;
            Say($"임무 수행: 도전 카운터 {scheme.Counters}/4");
            foreach (Card a in W83MissionAllies.ToList())
                if (!GameEnded && a.Damage < a.MaxHp) DealDamage(a, 1, false, "임무 수행");
            W83MissionCleanup();
            if (GameEnded || W83MissionScheme == null) return;
            if (scheme.Counters >= 4)
            {
                Say("도전 카운터 4개 — 임무 팀을 게임에서 제거하고 임무 카드를 뒤집습니다.");
                if (W83MissionTeam != null)
                {
                    if (W83MissionTeam.Owner != null) W83MissionTeam.Owner.Play.Remove(W83MissionTeam);
                    W83MissionTeam.Zone = Zone.Removed;
                    W83MissionTeam = null;
                }
                W83FlipMission(false);
            }
            Ui.Refresh();
        }

        /// <summary>
        /// 버린 카드→동료 배정에서 참가자 수를 최대화한다.
        /// 구간45 A4 — 참가자가 많을수록 피해 풀·위협 제거가 늘고 참가 자체에
        /// 불이익이 없어 최대 참가가 지배적이지만, 같은 인원수에서 공격/저지
        /// 합이 갈리는 배정은 플레이어가 고른다(후보 최대 8개 제시).
        /// 시니스터 제한: 같은 자원 아이콘을 가진 카드는 동료 한 명에게만 배정할 수 있다
        /// (아이콘 종류마다 배정 1장까지 — 와일드 카드도 와일드 아이콘으로 센다).
        /// </summary>
        /// <summary>임무 수행 표시용 — 카드 이름과 자원 아이콘(없으면 '자원 없음').</summary>
        private static string W83MissionCardLabel(Card c)
        {
            if (c == null) return "?";
            var res = c.Def != null && c.Def.Res != null ? c.Def.Res : new List<string>();
            string icons = res.Count == 0 ? "자원 없음"
                : string.Join("·", res.Select(r =>
                {
                    string ko = CardText.KoName(r);
                    return ko.Length > 0 ? ko : r;
                }));
            return $"{c.Name} ({icons})";
        }

        /// <summary>임무 동료 표시용 — 필사의 수단(45176)으로 붙은 만능 자원도 함께 적는다.</summary>
        private string W83MissionAllyLabel(Card ally)
        {
            string label = W83MissionCardLabel(ally);
            bool extraWild = ally != null && ally.Attachments.Any(up =>
                up.Def != null && up.Def.Code == "45176" && !IsTextBlanked(up));
            return extraWild ? label.Substring(0, label.Length - 1) + "·만능)" : label;
        }

        private List<(Card Card, Card Ally)> W83AssignMissionCards(List<Card> cards, List<Card> allies, bool sinister)
        {
            var best = new List<(Card Card, Card Ally)>();
            var candidates = new List<List<(Card Card, Card Ally)>>();
            var usedAlly = new bool[allies.Count];
            var usedIcons = new HashSet<string>();
            var current = new List<(Card Card, Card Ally)>();
            void Search(int idx)
            {
                if (current.Count > best.Count)
                {
                    best = new List<(Card Card, Card Ally)>(current);
                    candidates.Clear();
                    candidates.Add(new List<(Card Card, Card Ally)>(current));
                }
                else if (current.Count == best.Count && current.Count > 0 && candidates.Count < 8 &&
                         !candidates.Any(c => c.Count == current.Count && current.All(c.Contains)))
                    candidates.Add(new List<(Card Card, Card Ally)>(current));
                if (idx >= cards.Count) return;
                // 남은 카드로도 최고 기록에 못 닿으면 가지치기(동률은 후보 수집).
                if (current.Count + (cards.Count - idx) < best.Count) return;
                Card card = cards[idx];
                var icons = card.Def != null && card.Def.Res != null
                    ? card.Def.Res.Distinct().ToList() : new List<string>();
                if (!sinister || !icons.Any(i => usedIcons.Contains(i)))
                {
                    for (int a = 0; a < allies.Count; a++)
                    {
                        if (usedAlly[a]) continue;
                        if (!W83ResourceMatches(card, allies[a])) continue;
                        usedAlly[a] = true;
                        foreach (string i in icons) usedIcons.Add(i);
                        current.Add((card, allies[a]));
                        Search(idx + 1);
                        current.RemoveAt(current.Count - 1);
                        foreach (string i in icons) usedIcons.Remove(i);
                        usedAlly[a] = false;
                    }
                }
                Search(idx + 1);   // 이 카드는 참가에 쓰지 않는다
            }
            Search(0);
            // 공격/저지 합이 실제로 갈리는 후보만 추려 선택 창을 연다.
            var distinct = new List<List<(Card Card, Card Ally)>>();
            foreach (var c in candidates)
            {
                int atk = c.Sum(p => W83MissionAllyStat(p.Ally, true));
                int thw = c.Sum(p => W83MissionAllyStat(p.Ally, false));
                if (!distinct.Any(d => d.Sum(p => W83MissionAllyStat(p.Ally, true)) == atk &&
                                       d.Sum(p => W83MissionAllyStat(p.Ally, false)) == thw))
                    distinct.Add(c);
            }
            if (distinct.Count > 1)
            {
                var q = new ChoicePrompt
                {
                    Title = "임무 수행 — 참가 동료 배정",
                    Message = "버린 카드를 배정할 참가 동료를 고릅니다. (참가 인원은 모두 같습니다)",
                    Cancelable = false, PlayerIndex = Active.Index, PlayerLabel = Active.Label
                };
                foreach (var c in distinct)
                    q.Add(string.Join(", ", c.Select(p =>
                              $"{W83MissionCardLabel(p.Card)} → {W83MissionAllyLabel(p.Ally)}")) +
                          $" (공격 합 {c.Sum(p => W83MissionAllyStat(p.Ally, true))} · 저지 합 {c.Sum(p => W83MissionAllyStat(p.Ally, false))})");
                int pick = Choose(q);
                if (pick >= 0 && pick < distinct.Count) return distinct[pick];
            }
            return best;
        }


        /// <summary>
        /// 임무 지역 동료의 공격/저지 — 본문은 특성만 남기고 무효라 인쇄 수치에
        /// 장착된 업그레이드 보너스만 더한다(전역 보정·동료 본문 능력 제외).
        /// </summary>
        public int W83MissionAllyStat(Card ally, bool atk)
        {
            if (ally == null || ally.Def == null) return 0;
            int v = atk ? ally.Def.Atk : ally.Def.Thw;
            foreach (Card up in ally.Attachments)
            {
                if (up.Def == null || IsTextBlanked(up)) continue;
                switch (up.Def.Code)
                {
                    case "45176": v += 1; break;                    // 필사의 수단 +1/+1
                    case "01074": v += 1; break;                    // 영감 +1/+1
                    case "32043": if (atk) v += 1; break;           // 공격 훈련
                    case "33015": v += 1; break;                    // 데인저 룸 훈련 +1/+1
                    case "34016": if (!atk) v += 1; break;          // 임무 훈련 저지 +1
                    case "22032": if (atk) v += 2; break;           // 에너지 창
                    case "23035": if (atk) v += 1; break;           // 보조 무기
                    case "40030": if (atk) v += 1; break;           // 보조 무기(재판)
                }
            }
            return Math.Max(0, v);
        }

        /// <summary>버린 카드와 동료의 자원 아이콘 대조(와일드는 무엇이든 맞는다).</summary>
        private bool W83ResourceMatches(Card card, Card ally)
        {
            if (card == null || card.Def == null || ally == null || ally.Def == null) return false;
            List<string> cardRes = card.Def.Res ?? new List<string>();
            if (cardRes.Count == 0) return false;
            var allyRes = new List<string>(ally.Def.Res ?? new List<string>());
            foreach (Card up in ally.Attachments)
                if (up.Def != null && up.Def.Code == "45176" && !IsTextBlanked(up)) allyRes.Add("wild");
            if (cardRes.Contains("wild")) return true;
            if (allyRes.Contains("wild")) return true;
            return cardRes.Any(r => allyRes.Contains(r));
        }

        /// <summary>감독관의 '임무 반응' — 임무 수행으로 카드를 버린 뒤 해결한다.</summary>
        private void W83OverseerMissionResponses(List<Card> discarded, List<Card> usable, List<Card> allies)
        {
            foreach (Card m in W83MissionMinions.ToList())
            {
                if (m == null || m.Def == null || m.Damage >= m.MaxHp || IsTextBlanked(m)) continue;
                switch (m.Def.Code)
                {
                    case "45180a": // 그림자 왕 — 버린 정신 자원 1개마다 임무 음모 위협 2
                        {
                            int mental = discarded.Sum(c => c.Def != null && c.Def.Res != null
                                ? c.Def.Res.Count(r => r == "mental") : 0);
                            if (mental > 0 && W83MissionScheme != null)
                            {
                                int placedShadow = W83PlaceMissionThreat(W83MissionScheme, mental * 2, "그림자 왕 (임무 반응)");
                                Say($"그림자 왕 (임무 반응): 정신 자원 {mental} ({string.Join(", ", discarded.Where(c => c.Def != null && c.Def.Res != null && c.Def.Res.Contains("mental")).Select(W83MissionCardLabel))}) → 임무 음모에 위협 {placedShadow} (총 {W83MissionScheme.Threat}).");
                            }
                            break;
                        }
                    case "45181a": // 어비스 감독관 — 버린 와일드 자원 카드를 뒷면으로 장착(수행에 못 씀). 체력 +2는 프렐레이트(b)만
                        {
                            var wilds = discarded.Where(c => c.Def != null && c.Def.Res != null &&
                                c.Def.Res.Contains("wild")).ToList();
                            foreach (Card w in wilds)
                            {
                                Discard.Remove(w);
                                usable.Remove(w);
                                w.Zone = Zone.SetAside;
                                w.FaceDown = true;   // 구간45 E7 — "attach ... facedown"
                                w.Host = m;
                                m.Attachments.Add(w);
                            }
                            if (wilds.Count > 0)
                            {
                                Say($"어비스 (임무 반응): 와일드 자원 카드 {wilds.Count}장 ({string.Join(", ", wilds.Select(W83MissionCardLabel))})을 뒷면으로 장착합니다. (그 카드는 임무 수행에 쓸 수 없습니다)");
                            }
                            break;
                        }
                    case "45182a": // 슈거맨 — 버린 육체 자원 1개마다 피해 3 치료
                        {
                            int phys = discarded.Sum(c => c.Def != null && c.Def.Res != null
                                ? c.Def.Res.Count(r => r == "physical") : 0);
                            if (phys > 0) { Heal(m, phys * 3); Say($"슈거맨 (임무 반응): 육체 자원 {phys} ({string.Join(", ", discarded.Where(c => c.Def != null && c.Def.Res != null && c.Def.Res.Contains("physical")).Select(W83MissionCardLabel))}) → 피해 {phys * 3} 치료."); }
                            break;
                        }
                    case "45183a": // 미하일 라스푸틴 — 버린 에너지 자원 1개마다 임무 동료 1명에게 피해 1
                        {
                            int en = discarded.Sum(c => c.Def != null && c.Def.Res != null
                                ? c.Def.Res.Count(r => r == "energy") : 0);
                            for (int i = 0; i < en && !GameEnded; i++)
                            {
                                var targets = W83MissionAllies.Where(a => a.Damage < a.MaxHp).ToList();
                                if (targets.Count == 0) break;
                                Card t = targets.Count == 1 ? targets[0]
                                    : PickCharacter("미하일 라스푸틴 (임무 반응) — 피해 1점을 줄 임무 동료", targets, true);
                                if (t != null) DealDamage(t, 1, false, "미하일 라스푸틴 (임무 반응)");
                                W83MissionCleanup();
                            }
                            if (en > 0) Say($"미하일 라스푸틴 (임무 반응): 에너지 자원 {en} ({string.Join(", ", discarded.Where(c => c.Def != null && c.Def.Res != null && c.Def.Res.Contains("energy")).Select(W83MissionCardLabel))}) → 임무 동료에게 피해.");
                            break;
                        }
                    case "45179a": // 미스터 시니스터 — 배정 제한은 배정 단계에서 적용한다
                        Say("미스터 시니스터: 같은 자원 아이콘의 카드는 동료 한 명에게만 배정할 수 있습니다.");
                        break;
                }
            }
        }

        /// <summary>임무 격파 — 임무 지역 플레이어 카드를 소유자 덱에 섞고 임무 팀·임무 카드를 뒤집는다.</summary>
        public void W83MissionDefeated()
        {
            Card scheme = W83MissionScheme;
            if (scheme == null) return;
            Say($"임무 '{scheme.Name}' 격파!");
            var owners = new HashSet<PlayerState>();
            foreach (Card a in W83MissionAllies.ToList())
            {
                // 대기 3번 — 덱에 섞이는 것도 플레이 이탈이라 초인 유괴가 먼저 끼워 넣는다.
                if (AllyLeavesPlay(a, "덱")) continue;
                foreach (Card att in a.Attachments.ToList())
                {
                    a.Attachments.Remove(att);
                    att.Host = null;
                    ResetCard(att);
                    PlayerState ao = att.Owner != null && Players.Contains(att.Owner) ? att.Owner : a.Owner;
                    if (ao != null && Players.Contains(ao))
                    {
                        att.Zone = Zone.Deck;
                        ao.Deck.Add(att);
                        owners.Add(ao);
                    }
                    else ToEncounterDiscard(att);
                }
                ResetCard(a);
                if (a.Owner != null && Players.Contains(a.Owner))
                {
                    a.Zone = Zone.Deck;
                    a.Owner.Deck.Add(a);
                    owners.Add(a.Owner);
                }
            }
            W83MissionAllies.Clear();
            foreach (PlayerState p in owners) Shuffle(p.Deck);
            W83FlipMission(true);
            Ui.Refresh();
        }

        /// <summary>임무 지역 카드 1장을 찾아낸다(플레이·조우 덱·버린 더미·따로 빼 둔 영역).</summary>
        private Card W83FindAnywhere(string code)
        {
            Card c = SideSchemes.FirstOrDefault(x => x.Def != null && x.Def.Code == code) ??
                     EncounterDeck.FirstOrDefault(x => x.Def != null && x.Def.Code == code) ??
                     EncounterDiscard.FirstOrDefault(x => x.Def != null && x.Def.Code == code) ??
                     SetAside.FirstOrDefault(x => x.Def != null && x.Def.Code == code);
            if (c != null)
            {
                SideSchemes.Remove(c);
                EncounterDeck.Remove(c);
                EncounterDiscard.Remove(c);
                SetAside.Remove(c);
            }
            return c;
        }

        /// <summary>덱·버린 더미에서 카드 1장을 골라 손에 넣는다(탐색 후 덱을 섞는다).</summary>
        private void W83SearchToHand(PlayerState p, Func<Card, bool> filter, string title)
        {
            using (As(p))
            {
                var pool = Deck.Concat(Discard).Where(c => c.Def != null && filter(c)).ToList();
                if (pool.Count == 0) { Say($"{p.Label}: 찾을 수 있는 카드가 없습니다."); return; }
                Card pick = pool.Count == 1 ? pool[0] : PickCharacter(title, pool, true);
                if (pick == null) pick = pool[0];
                Deck.Remove(pick);
                Discard.Remove(pick);
                pick.Zone = Zone.Hand;
                pick.Owner = p;
                EnterHand(Active, pick);
                Shuffle(Deck);
                Say($"{p.Label}: {Josa.QEul(pick.Name)} 찾아 손에 넣습니다.");   // 잔존 근사 17 — 반응은 EnterHand 훅
            }
        }

        /// <summary>
        /// 임무 카드를 완료 면으로 뒤집고 지시를 따른다.
        /// 완료 면 강제 반응: 임무 지역의 각 카드를 게임에서 제거하고 격파 여부에 따라 지시를 수행한다.
        /// 격파 시에는 임무 팀도 뒤집히고, 미격파(도전 카운터 4) 시 임무 팀은 이미 제거됐다.
        /// 캠페인 로그 보상(덱 추가 등)은 시나리오 승리 기록 때 확정한다.
        /// </summary>
        public void W83FlipMission(bool defeated)
        {
            Card scheme = W83MissionScheme;
            if (scheme == null) return;
            // 구간45 8절 — 완료 면으로 바꾼 뒤 이름을 읽으면 실패해도 "(완료)"로 찍힌다.
            string missionName = scheme.Name;
            string code = scheme.Def.Code;
            if (code.EndsWith("b")) code = code.Substring(0, code.Length - 1) + "a";
            string done = code.Substring(0, code.Length - 1) + "b";
            CardDef def = CardDatabase.Get(done);
            if (def != null) scheme.Def = def;
            scheme.Counters = 0;
            scheme.Threat = 0;
            _w83MissionResultsThisGame.RemoveAll(r => r.StartsWith(code + ":"));
            _w83MissionResultsThisGame.Add(code + (defeated ? ":defeated" : ":failed"));
            if (defeated && W83MissionTeam != null)
                W83MissionTeam.Def = CardDatabase.Get("45171b");
            // 임무 지역의 각 카드를 게임에서 제거한다.
            foreach (Card c in W83MissionAllies.ToList())
            {
                // 대기 3번 — 게임에서 제거되는 것도 플레이 이탈이라 초인 유괴가 먼저 끼워 넣는다.
                if (AllyLeavesPlay(c, "게임에서 제거")) continue;
                foreach (Card att in c.Attachments.ToList())
                {
                    c.Attachments.Remove(att);
                    att.Host = null;
                    att.Zone = Zone.Removed;
                }
                c.Zone = Zone.Removed;
            }
            W83MissionAllies.Clear();
            foreach (Card c in W83MissionMinions.ToList())
            {
                // 살아 있는 감독관은 격파된 것이 아니다 — 로그에서 지우지 않는다.
                foreach (Card att in c.Attachments.ToList())
                {
                    c.Attachments.Remove(att);
                    att.Host = null;
                    att.Zone = Zone.Removed;
                }
                c.Zone = Zone.Removed;
            }
            W83MissionMinions.Clear();
            W83RemoveMissionScheme();
            Say(defeated ? $"임무 완료: '{missionName}'" : $"임무 실패: '{missionName}'");
            switch (code)
            {
                case "45166a": // 시애틀 코어 해방
                    if (defeated)
                    {
                        foreach (PlayerState p in PlayersInPlayerOrder())
                        {
                            if (p.Defeated) continue;
                            Card d = SetAside.FirstOrDefault(c => c.Def != null && c.Def.Code == "45176");
                            if (d != null) SetAside.Remove(d); else d = NewCard("45176");
                            d.Zone = Zone.Hand;
                            d.Owner = p;
                            EnterHand(p, d);
                            Say($"{p.Label}: '필사의 수단' 1장을 손에 넣습니다.");
                        }
                    }
                    else
                    {
                        Say($"임무 실패: 메인 음모에 위협 {2 * PlayerCount}.");
                        PlaceThreat(MainScheme, 2 * PlayerCount, "임무 실패 (시애틀 코어 해방)");
                    }
                    break;
                case "45167a": // 생존자 대피
                    if (defeated)
                    {
                        foreach (PlayerState p in PlayersInPlayerOrder())
                        {
                            if (p.Defeated || GameEnded) continue;
                            W83SearchToHand(p, c => true, $"{p.Label} — 덱·버린 더미에서 찾아 손에 넣을 카드");
                        }
                    }
                    else
                    {
                        foreach (PlayerState p in PlayersInPlayerOrder())
                        {
                            if (p.Defeated || GameEnded) continue;
                            // 구간45 P4 — 조우 덱·버린 더미가 모두 비면 지급 없음.
                            // 특정 카드(45165)를 복제 생성하지 않고 공용 뒷면 지급 경로를 쓴다.
                            W6DealFacedownEncounter(p, "임무 실패 (생존자 대피)");
                        }
                        Say("임무 실패: 각 플레이어에게 뒷면 조우 카드 1장.");
                    }
                    break;
                case "45168a": // 방파제 파괴
                    if (defeated)
                    {
                        Card wall = W83FindAnywhere("45177");
                        if (wall != null)
                        {
                            wall.Zone = Zone.Removed;
                            Say("'북미 방파제'를 찾아 게임에서 제거합니다.");
                            Shuffle(EncounterDeck);
                        }
                        foreach (PlayerState p in PlayersInPlayerOrder())
                        {
                            if (p.Defeated || GameEnded) continue;
                            using (As(p))
                            {
                                Card t = PickEnemy($"{p.Label} — 피해 3점을 줄 적", true, true, true);
                                if (t != null) DealDamage(t, 3, false, "방파제 파괴");
                            }
                        }
                    }
                    else
                    {
                        Card wall = W83FindAnywhere("45177") ?? NewCard("45177");
                        Shuffle(EncounterDeck);
                        Say("임무 실패: '북미 방파제'를 찾아 공개합니다.");
                        ResolveEncounter(wall);
                    }
                    break;
                case "45169a": // 실종 뮤턴트 수색
                    if (defeated)
                    {
                        foreach (PlayerState p in PlayersInPlayerOrder())
                        {
                            if (p.Defeated) continue;
                            var pool = SetAside.Where(c => c.Def != null &&
                                (c.Def.Code == "45172" || c.Def.Code == "45173" ||
                                 c.Def.Code == "45174" || c.Def.Code == "45175")).ToList();
                            if (pool.Count == 0) continue;
                            Card pick = pool.Count == 1 ? pool[0]
                                : PickCharacter($"{p.Label} — 손에 넣을 캠페인 동료", pool, true);
                            if (pick == null) pick = pool[0];
                            SetAside.Remove(pick);
                            pick.Zone = Zone.Hand;
                            pick.Owner = p;
                            EnterHand(p, pick);
                            Say($"{p.Label}: 캠페인 동료 {Josa.QEul(pick.Name)} 손에 넣습니다.");   // 잔존 근사 17 — 반응은 EnterHand 훅
                            if (GameEnded) return;
                        }
                    }
                    else
                    {
                        foreach (PlayerState p in PlayersInPlayerOrder())
                        {
                            if (p.Defeated) continue;
                            using (As(p)) W83DiscardOneFromHand($"{p.Label} — 실종 뮤턴트 수색 실패, 버릴 카드");
                        }
                    }
                    break;
                case "45170a": // 교수님 보호
                    if (defeated)
                    {
                        foreach (PlayerState p in PlayersInPlayerOrder())
                        {
                            if (p.Defeated || GameEnded) continue;
                            W83SearchToHand(p, c => c.Def.Kind == CardType.Ally,
                                $"{p.Label} — 덱·버린 더미에서 찾아 손에 넣을 동료");
                        }
                        Say("임무 완료: 프로페서 X를 구했습니다.");
                    }
                    else
                    {
                        Lose("교수님 보호 임무에 실패했습니다 — 플레이어들이 패배합니다.");
                        return;
                    }
                    break;
            }
            Ui.Refresh();
        }

        private void W83RemoveMissionScheme()
        {
            Card scheme = W83MissionScheme;
            if (scheme == null) return;
            SideSchemes.Remove(scheme);
            scheme.Zone = Zone.Removed;
            W83MissionScheme = null;
        }

        // ══════════════════════════════════════════════════════ 캠페인 승리·패배 기록

        /// <summary>보상 업그레이드/서포트 선택 — 아무 성향에서 1장(성향→카드 순으로 고른다).</summary>
        private string W83ChooseRewardCard(PlayerState p, CardType kind, string title)
        {
            var factions = new[]
            {
                Faction.Aggression, Faction.Justice, Faction.Leadership,
                Faction.Protection, Faction.Pool, Faction.Basic
            };
            string[] factionKo = { "공격", "정의", "리더십", "보호", "풀", "기본" };
            var pool = CardDatabase.All.Values
                .Where(d => d.Kind == kind && factions.Contains(d.Faction) && d.Cost >= 0)
                .GroupBy(d => d.En)
                .Select(g => g.OrderBy(d => d.Code).First())
                .ToList();
            if (pool.Count == 0) return null;
            var fq = new ChoicePrompt
            {
                Title = title,
                Message = $"{p.Label}: 어느 성향에서 고를까요?",
                Cancelable = false, AfterGame = true,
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
                Title = title,
                Message = $"{p.Label}: 캠페인 내내 덱에 넣을 카드 1장을 고릅니다. (덱 최소 장수에 세지 않음)",
                Cancelable = false, AfterGame = true,
                PlayerIndex = p.Index, PlayerLabel = p.Label
            };
            foreach (CardDef d in cards) q.Add($"{d.Ko} (비용 {d.Cost})", d.Code);
            int idx = Choose(q);
            if (idx < 0 || idx >= cards.Count) idx = 0;
            return cards[idx].Code;
        }

        /// <summary>
        /// 캠페인 로그 지시 적용 — 시나리오 승리 때 임무 결과에 따라 확정한다.
        /// 임무가 뒤집히지 않은 채 시나리오가 끝나도 '격파되지 않음' 지시를 따른다.
        /// </summary>
        private void W83ApplyCampaignLog(string missionCode, bool defeated, AoACampaign camp)
        {
            switch (missionCode)
            {
                case "45166a": // 시애틀 코어 해방
                    if (defeated)
                    {
                        foreach (PlayerState p in PlayersInPlayerOrder())
                        {
                            if (p.Defeated && camp.ExpertCampaign == true) continue;
                            W83EarnDeckCard(p, "45176");
                        }
                        Say("캠페인 로그: 각 플레이어는 이후 시나리오마다 '필사의 수단' 1장을 덱에 섞을 수 있습니다.");
                    }
                    else Say("캠페인 로그: '필사의 수단'을 캠페인에서 제거합니다.");
                    break;
                case "45167a": // 생존자 대피
                    if (defeated)
                    {
                        Say("캠페인 로그: '겁에 질린 난민'을 캠페인에서 제거합니다. 각 플레이어는 아무 성향의 업그레이드 1장을 골라 캠페인 내내 덱에 넣을 수 있습니다.");
                        foreach (PlayerState p in PlayersInPlayerOrder())
                        {
                            if (p.Defeated && camp.ExpertCampaign == true) continue;
                            string pick = W83ChooseRewardCard(p, CardType.Upgrade, "생존자 대피 보상 — 업그레이드 선택");
                            if (pick != null)
                            {
                                W83EarnDeckCard(p, pick);
                                CardDef d = CardDatabase.Get(pick);
                                Say($"{p.Label}: 보상 업그레이드 {Josa.QEul((d != null ? d.Ko : pick))} 골랐습니다.");
                            }
                        }
                    }
                    else
                    {
                        foreach (PlayerState p in PlayersInPlayerOrder())
                        {
                            if (p.Defeated && camp.ExpertCampaign == true) continue;
                            W83EarnDeckCard(p, "45178");
                        }
                        Say("캠페인 로그: 각 플레이어는 이후 시나리오마다 '겁에 질린 난민' 1장을 덱에 섞어야 합니다.");
                    }
                    break;
                case "45168a": // 방파제 파괴
                    if (defeated)
                    {
                        _w83EarnedEncounterThisGame.Remove("45177");
                        Say("캠페인 로그: '북미 방파제'를 캠페인에서 제거합니다. 각 플레이어는 아무 성향의 서포트 1장을 골라 캠페인 내내 덱에 넣을 수 있습니다.");
                        foreach (PlayerState p in PlayersInPlayerOrder())
                        {
                            if (p.Defeated && camp.ExpertCampaign == true) continue;
                            string pick = W83ChooseRewardCard(p, CardType.Support, "방파제 파괴 보상 — 서포트 선택");
                            if (pick != null)
                            {
                                W83EarnDeckCard(p, pick);
                                CardDef d = CardDatabase.Get(pick);
                                Say($"{p.Label}: 보상 서포트 {Josa.QEul((d != null ? d.Ko : pick))} 골랐습니다.");
                            }
                        }
                    }
                    else
                    {
                        if (!_w83EarnedEncounterThisGame.Contains("45177"))
                            _w83EarnedEncounterThisGame.Add("45177");
                        Say("캠페인 로그: 이후 시나리오 셋업마다 '북미 방파제'를 조우 덱에 섞습니다.");
                    }
                    break;
                case "45169a": // 실종 뮤턴트 수색
                    if (defeated)
                    {
                        var taken = new List<string>();
                        foreach (PlayerState p in PlayersInPlayerOrder())
                        {
                            if (p.Defeated && camp.ExpertCampaign == true) continue;
                            var choices = new[] { "45172", "45173", "45174", "45175" }
                                .Where(c => !taken.Contains(c)).ToList();
                            if (choices.Count == 0) break;
                            var q = new ChoicePrompt
                            {
                                Title = "실종 뮤턴트 수색 보상",
                                Message = $"{p.Label}: 캠페인 내내 덱에 넣을 캠페인 동료를 고릅니다.",
                                Cancelable = false, AfterGame = true,
                                PlayerIndex = p.Index, PlayerLabel = p.Label
                            };
                            foreach (string c in choices)
                            {
                                CardDef d = CardDatabase.Get(c);
                                q.Add(d != null ? d.Ko : c, c);
                            }
                            int idx = Choose(q);
                            if (idx < 0 || idx >= choices.Count) idx = 0;
                            taken.Add(choices[idx]);
                            W83EarnAlly(p, choices[idx]);
                            CardDef picked = CardDatabase.Get(choices[idx]);
                            Say($"{p.Label}: 캠페인 동료 {Josa.QEul((picked != null ? picked.Ko : choices[idx]))} 골랐습니다.");
                        }
                    }
                    else Say("캠페인 로그: 캠페인 동료를 캠페인에서 제거합니다.");
                    break;
            }
        }

        /// <summary>RecordVictory 뒤에 부른다 — 캠페인 로그를 남긴다.</summary>
        private void W83RecordCampaignVictory()
        {
            if (!W83InCampaign || Progress == null || Scenario == null) return;
            try
            {
                AoACampaign camp = Progress.AoAOf(Setup.HeroKey);
                camp.MigrateLegacy(Setup.HeroKey);
                // 임무가 아직 진행 중이면 격파되지 않은 것으로 기록한다.
                // (완료 면 지시의 즉시 효과는 시나리오가 끝났으므로 해결하지 않고,
                //  캠페인 로그 지시만 아래에서 적용한다.)
                string missionCode = _w83MissionCode;
                bool missionDefeated = _w83MissionResultsThisGame.Any(r =>
                    r.StartsWith(missionCode + ":") && r.EndsWith(":defeated"));
                if (W83MissionScheme != null)
                {
                    _w83MissionResultsThisGame.RemoveAll(r => r.StartsWith(missionCode + ":"));
                    _w83MissionResultsThisGame.Add(missionCode + ":failed");
                    missionDefeated = false;
                    Say($"캠페인 로그: 임무 '{W83MissionScheme.Name}' — 격파되지 않음");
                }
                // 감독관은 이번 판에 실제로 격파됐을 때만 이름을 지운다.
                foreach (string code in _w83StruckOverseersThisGame)
                {
                    CardDef d = CardDatabase.Get(code);
                    Say($"캠페인 로그: 감독관 '{(d != null ? d.Ko : code)}'의 이름을 지웁니다.");
                }
                if (Scenario.CampaignOrder < 5)
                    W83ApplyCampaignLog(missionCode, missionDefeated, camp);
                var party = new List<int>();
                foreach (PlayerState p in PlayersInPlayerOrder())
                {
                    int baseHp = p.HeroDef != null ? p.HeroDef.Hp
                        : p.Identity != null ? p.Identity.MaxHp : 0;
                    int remain = p.Identity != null && !p.Defeated
                        ? Math.Max(0, p.Identity.MaxHp - p.Identity.Damage) : 0;
                    if (remain > baseHp) remain = baseHp;   // 익스퍼트: 기본 체력을 넘겨 기록하지 않는다
                    party.Add(remain);
                }
                int newStage = Progress.AoARecordVictory(Setup.HeroKey, Scenario,
                    _w83MissionResultsThisGame, _w83StruckOverseersThisGame, _w83EarnedDeckCardsThisGame,
                    _w83EarnedEncounterThisGame, _w83EarnedAlliesThisGame, party, PlayerCount > 1);
                if (Scenario.CampaignOrder >= 5 && !missionDefeated)
                {
                    Say("캠페인 패배: '교수님 보호' 임무를 완료하지 못했습니다. 같은 시나리오부터 다시 도전할 수 있습니다.");
                }
                else
                {
                    Say($"캠페인 진행: {newStage}/5" + (newStage >= 5 ? " — 캠페인 완료! 프로페서 X를 구했습니다." : ""));
                }
                if (Progress.AutoSave)
                {
                    try { ProgressStore.Save(Progress); } catch { }
                }
            }
            catch (Exception ex) { Say("캠페인 기록 실패: " + ex.Message); }
        }

        /// <summary>시나리오 패배 — 캠페인 로그는 남기지 않고 같은 시나리오부터 재도전한다(벌칙 없음).</summary>
        public void W83OnCampaignDefeat()
        {
            if (!W83InCampaign || Progress == null || Scenario == null) return;
            Say("캠페인: 패배해도 벌칙 없이 같은 시나리오부터 다시 도전할 수 있습니다.");
        }
    }
}
