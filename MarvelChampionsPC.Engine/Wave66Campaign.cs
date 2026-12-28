using System;
using System.Collections.Generic;
using System.Linq;

namespace MarvelChampionsPC.Engine
{
    /// <summary>모조매니아 미니 캠페인 슬롯(영웅마다 하나) — 캠페인 로그.</summary>
    public sealed class MojoCampaign
    {
        public int Stage { get; set; }
        public bool Completed { get; set; }
        public bool Duo { get; set; }
        public bool Failed { get; set; }
        /// <summary>익스퍼트 캠페인 모드(1단계 시작 때 한 번 정한다). null = 아직 정하지 않음.</summary>
        public bool? ExpertCampaign { get; set; }
        /// <summary>캠페인 빌런 난이도 고정값(true=익스퍼트, false=스탠다드).</summary>
        public bool? VillainExpert { get; set; }
        /// <summary>지난 시나리오가 끝날 때 롱샷이 플레이 영역에 있었는가.</summary>
        public bool LongshotInPlay { get; set; }
        /// <summary>캠페인 로그에서 체크한(사용한) 장르 모듈러 세트 키.</summary>
        public List<string> CheckedModules { get; set; } = new List<string>();
        /// <summary>플레이어 순서(0=1P) → 기록한 서포트/업그레이드 코드(기록 순서, 같은 카드 중복 가능).</summary>
        public Dictionary<int, List<string>> RecordedCards { get; set; } = new Dictionary<int, List<string>>();
        /// <summary>익스퍼트 캠페인 이월 체력(플레이어 순서, 인쇄 체력 상한).</summary>
        public List<int> PartyHp { get; set; } = new List<int>();
        public Dictionary<int, MojoSnapshot> Snapshots { get; set; } = new Dictionary<int, MojoSnapshot>();

        public MojoCampaign Clone()
        {
            var c = new MojoCampaign
            {
                Stage = Stage, Completed = Completed, Duo = Duo, Failed = Failed,
                ExpertCampaign = ExpertCampaign, VillainExpert = VillainExpert,
                LongshotInPlay = LongshotInPlay,
                CheckedModules = new List<string>(CheckedModules),
                PartyHp = new List<int>(PartyHp)
            };
            foreach (var kv in RecordedCards) c.RecordedCards[kv.Key] = new List<string>(kv.Value);
            foreach (var kv in Snapshots) if (kv.Value != null) c.Snapshots[kv.Key] = kv.Value.Clone();
            return c;
        }
    }

    public sealed class MojoSnapshot
    {
        public int Stage { get; set; }
        public bool LongshotInPlay { get; set; }
        public List<string> CheckedModules { get; set; } = new List<string>();
        public Dictionary<int, List<string>> RecordedCards { get; set; } = new Dictionary<int, List<string>>();
        public List<int> PartyHp { get; set; } = new List<int>();

        public MojoSnapshot Clone()
        {
            var s = new MojoSnapshot
            {
                Stage = Stage, LongshotInPlay = LongshotInPlay,
                CheckedModules = new List<string>(CheckedModules),
                PartyHp = new List<int>(PartyHp)
            };
            foreach (var kv in RecordedCards) s.RecordedCards[kv.Key] = new List<string>(kv.Value);
            return s;
        }
    }

    public sealed partial class ProgressData
    {
        /// <summary>영웅 키 → 모조매니아 미니 캠페인.</summary>
        public Dictionary<string, MojoCampaign> MojoCampaigns { get; set; } =
            new Dictionary<string, MojoCampaign>(StringComparer.Ordinal);
    }

    public sealed partial class Progress
    {
        public const string MojoCampaignKey = "mojo";

        public static readonly string[] MojoScenarioKeys = { "magog", "spiral", "mojo" };

        public MojoCampaign MojoOf(string heroKey)
        {
            if (string.IsNullOrEmpty(heroKey)) heroKey = "spider-man";
            if (!Data.MojoCampaigns.TryGetValue(heroKey, out MojoCampaign c) || c == null)
            {
                c = new MojoCampaign();
                Data.MojoCampaigns[heroKey] = c;
            }
            return c;
        }

        public MojoCampaign FindMojo(string heroKey)
        {
            if (string.IsNullOrEmpty(heroKey)) return null;
            return Data.MojoCampaigns.TryGetValue(heroKey, out MojoCampaign c) ? c : null;
        }

        public int MojoStageOf(string heroKey)
        {
            MojoCampaign c = FindMojo(heroKey);
            return c != null ? c.Stage : 0;
        }

        public bool IsMojoScenarioOpen(string heroKey, ScenarioInfo s)
        {
            if (s == null || s.CampaignKey != MojoCampaignKey) return false;
            if (!CampaignVisible(s)) return false;
            // 다른 캠페인과 같다 — 지금 진행 차례의 다음 단계 하나만 열린다.
            return MojoStageOf(heroKey) + 1 == s.CampaignOrder;
        }

        public void ResetMojo(string heroKey)
        {
            Data.MojoCampaigns[heroKey] = new MojoCampaign();
            ClearCampaignDuoHeroes(MojoCampaignKey, heroKey);
        }

        /// <summary>
        /// 모조매니아 승리 기록 — 롱샷 플레이 여부·사용한 장르 체크·기록 카드·이월 체력.
        /// 순서대로 깬 단계에서만 반영한다(재플레이 잠금이라 보통 첫 클리어뿐이다).
        /// </summary>
        public void ApplyMojoVictory(string heroKey, ScenarioInfo s, bool longshotInPlay,
                                     List<string> modulesUsed,
                                     Dictionary<int, string> recordedPicks,
                                     List<int> partyHp)
        {
            if (s == null || s.CampaignKey != MojoCampaignKey) return;
            MojoCampaign save = MojoOf(heroKey);
            int order = s.CampaignOrder;
            if (order != save.Stage + 1) return;
            save.Stage = order;
            save.LongshotInPlay = longshotInPlay;
            if (modulesUsed != null)
                foreach (string key in modulesUsed)
                    if (!string.IsNullOrEmpty(key) && !save.CheckedModules.Contains(key))
                        save.CheckedModules.Add(key);
            if (recordedPicks != null)
                foreach (var kv in recordedPicks)
                {
                    if (string.IsNullOrEmpty(kv.Value)) continue;
                    if (!save.RecordedCards.TryGetValue(kv.Key, out List<string> list) || list == null)
                        save.RecordedCards[kv.Key] = list = new List<string>();
                    list.Add(kv.Value);
                }
            if (partyHp != null && partyHp.Count > 0) save.PartyHp = new List<int>(partyHp);
            var snap = new MojoSnapshot
            {
                Stage = save.Stage,
                LongshotInPlay = save.LongshotInPlay,
                CheckedModules = new List<string>(save.CheckedModules),
                PartyHp = new List<int>(save.PartyHp)
            };
            foreach (var kv in save.RecordedCards) snap.RecordedCards[kv.Key] = new List<string>(kv.Value);
            save.Snapshots[order] = snap;
            if (save.Stage >= 3) save.Completed = true;
        }

        public MojoCampaign RollbackMojo(string heroKey, int stage)
        {
            MojoCampaign c = MojoOf(heroKey);
            if (stage < 1 || stage > c.Stage) return c;
            int target = stage - 1;
            foreach (int key in c.Snapshots.Keys.Where(k => k >= stage).ToList()) c.Snapshots.Remove(key);
            if (target <= 0)
            {
                Data.MojoCampaigns[heroKey] = new MojoCampaign();
                ClearCampaignDuoHeroes(MojoCampaignKey, heroKey);
                return Data.MojoCampaigns[heroKey];
            }
            if (c.Snapshots.TryGetValue(target, out MojoSnapshot snap) && snap != null)
            {
                c.Stage = target;
                c.LongshotInPlay = snap.LongshotInPlay;
                c.CheckedModules = new List<string>(snap.CheckedModules);
                c.PartyHp = new List<int>(snap.PartyHp);
                c.RecordedCards = new Dictionary<int, List<string>>();
                foreach (var kv in snap.RecordedCards) c.RecordedCards[kv.Key] = new List<string>(kv.Value);
            }
            c.Completed = false;
            c.Failed = false;
            return c;
        }
    }

    /// <summary>
    /// 모조매니아 미니 캠페인 — 마고그·스파이럴·모조 3부작은 무조건 캠페인으로 진행한다
    /// (원작 룰북 Campaign Instructions). 롱샷 승계, 사용한 장르 세트 체크,
    /// 비용 2 이하(조건부 3 이하) 서포트/업그레이드 기록 → 다음 시나리오 시작 배치 +
    /// 메인 음모 위협 추가, 익스퍼트 지속 피해(뒷면 조우 카드로 회복)까지 옮겼다.
    /// </summary>
    public sealed partial class Game
    {
        public bool IsMojoCampaign => IsMojoMania && Scenario != null && Scenario.IsCampaign;

        /// <summary>기록 카드 배치로 메인 음모에 더할 위협 — 시작 위협 배치 뒤에 적용한다.</summary>
        private int _w66PendingCampaignThreat;

        /// <summary>장르 선택에서 체크된 세트를 교체했을 때 셋업 로그로 알릴 문구.</summary>
        public string W66ModuleNote { get; private set; } = "";

        /// <summary>캠페인 로그에서 체크된 장르 세트(진행도 없으면 빈 목록).</summary>
        public List<string> W66CheckedModules()
        {
            if (Progress == null || Setup == null) return new List<string>();
            MojoCampaign save = Progress.FindMojo(Setup.HeroKey);
            return save != null ? new List<string>(save.CheckedModules) : new List<string>();
        }

        /// <summary>
        /// 장르 모듈러 선택 — 체크된 세트는 고를 수 없다. 모조에서 남은 세트가
        /// 모자라면(2인: 필요 3종, 남은 2종) 나머지를 다 고른 뒤 체크된 세트를 허용한다.
        /// </summary>
        public List<string> W66PickModules(int need, List<string> wanted)
        {
            List<string> checkedKeys = W66CheckedModules()
                .Where(k => W66ModularKeys.Contains(k)).ToList();
            var uncheckedKeys = W66ModularKeys.Where(k => !checkedKeys.Contains(k)).ToList();
            bool allowChecked = need > uncheckedKeys.Count;
            var chosen = new List<string>();
            var replaced = new List<string>();
            if (wanted != null)
                foreach (string k in wanted)
                {
                    if (!W66ModularKeys.Contains(k) || chosen.Contains(k)) continue;
                    if (checkedKeys.Contains(k) && !allowChecked) { replaced.Add(k); continue; }
                    if (checkedKeys.Contains(k)) continue;   // 체크된 세트는 나머지를 다 고른 뒤에만
                    chosen.Add(k);
                }
            var pool = uncheckedKeys.Where(k => !chosen.Contains(k)).ToList();
            W66ShuffleKeys(pool);
            foreach (string k in pool)
            {
                if (chosen.Count >= need) break;
                chosen.Add(k);
            }
            if (chosen.Count < need)
            {
                // 남은 세트가 모자랄 때만 체크된 세트로 채운다(고른 것 우선).
                var rest = new List<string>();
                if (wanted != null)
                    foreach (string k in wanted)
                        if (checkedKeys.Contains(k) && !chosen.Contains(k) && !rest.Contains(k)) rest.Add(k);
                var others = checkedKeys.Where(k => !chosen.Contains(k) && !rest.Contains(k)).ToList();
                W66ShuffleKeys(others);
                rest.AddRange(others);
                foreach (string k in rest)
                {
                    if (chosen.Count >= need) break;
                    chosen.Add(k);
                }
            }
            W66ModuleNote = replaced.Count > 0
                ? "캠페인 로그에서 체크된 장르 세트(" +
                  string.Join(", ", replaced.Select(k => ModuleKo(k))) +
                  ")는 고를 수 없어 다른 세트로 바꿨습니다."
                : "";
            return chosen.Take(need).ToList();
        }

        private void W66ShuffleKeys(List<string> list)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = Rng.Next(i + 1);
                string t = list[i]; list[i] = list[j]; list[j] = t;
            }
        }

        private static string ModuleKo(string key)
        {
            ModuleInfo m = CardDatabase.Module(key);
            return m != null ? m.Ko : key;
        }

        /// <summary>캠페인 셋업 지시 — 시나리오 셋업 뒤에 순서대로 해결한다.</summary>
        public void W66CampaignSetup()
        {
            _w66PendingCampaignThreat = 0;
            if (!IsMojoCampaign) return;
            MojoCampaign save = Progress != null ? Progress.MojoOf(Setup.HeroKey) : null;
            if (save != null)
            {
                save.Duo = PlayerCount > 1;
                SaveProgressQuietly();
            }
            if (!string.IsNullOrEmpty(W66ModuleNote)) Say(W66ModuleNote);
            List<string> checkedKeys = W66CheckedModules();
            if (checkedKeys.Count > 0)
                Say("캠페인 로그 체크된 장르: " +
                    string.Join(", ", checkedKeys.Select(ModuleKo)) +
                    " — 이번 시나리오 장르: " + string.Join(", ", W66Modules.Select(ModuleKo)));

            int order = Scenario.CampaignOrder;
            if (order <= 1)
            {
                // #1 마고그 — 롱샷을 조우 덱에 섞는다.
                W66EnsureLongshotInEncounterDeck("캠페인 셋업: 롱샷을 조우 덱에 섞습니다.");
                return;
            }

            // #2 스파이럴 · #3 모조 공통 지시.
            W66CampaignLongshotSetup(save);
            W66CampaignRecordedSetup(save, order);
            W66CampaignExpertCarry(save);
            Ui.Refresh();
        }

        /// <summary>롱샷 1장이 조우 덱에 있게 한다(추가 모듈러로 이미 들어 있으면 중복 제거).</summary>
        private void W66EnsureLongshotInEncounterDeck(string why)
        {
            var inDeck = EncounterDeck.Where(c => c.Def != null && c.Def.Code == "39071").ToList();
            for (int i = 1; i < inDeck.Count; i++) EncounterDeck.Remove(inDeck[i]);
            if (inDeck.Count == 0)
            {
                Card ls = NewCard("39071");
                ls.Zone = Zone.EncounterDeck;
                EncounterDeck.Add(ls);
            }
            Shuffle(EncounterDeck);
            Say(why);
        }

        private void W66CampaignLongshotSetup(MojoCampaign save)
        {
            bool wasInPlay = save != null && save.LongshotInPlay;
            if (!wasInPlay)
            {
                W66EnsureLongshotInEncounterDeck(
                    "캠페인 셋업: 롱샷이 지난 시나리오 끝에 플레이 영역에 없었으므로 조우 덱에 섞습니다.");
                return;
            }
            var pr = new ChoicePrompt
            {
                Title = "롱샷",
                Message = "롱샷이 지난 시나리오 끝에 플레이 영역에 있었습니다. 한 플레이어가 롱샷을 공개할 수 있습니다. 공개하지 않으면 조우 덱에 섞습니다.",
                PreviewCode = "39071",
                Cancelable = false
            };
            var seats = Players.Where(p => p != null && !p.Defeated).ToList();
            foreach (PlayerState p in seats) pr.Add(p.Label + "가 롱샷을 공개한다");
            pr.Add("조우 덱에 섞는다");
            int pick = Choose(pr);
            if (pick < 0 || pick >= seats.Count)
            {
                W66EnsureLongshotInEncounterDeck("캠페인 셋업: 롱샷을 조우 덱에 섞습니다.");
                return;
            }
            // 공개 — 조우 덱에 있던 사본을 꺼내 그 플레이어 조종으로 놓고 쇄도한다.
            Card ls = EncounterDeck.FirstOrDefault(c => c.Def != null && c.Def.Code == "39071");
            if (ls != null) EncounterDeck.Remove(ls);
            else ls = NewCard("39071");
            PlayerState who = seats[pick];
            Say($"캠페인 셋업: {Josa.Iga(who.Label)} 롱샷을 공개합니다.");
            using (As(who)) W66LongshotReveal(ls);
        }

        /// <summary>
        /// 기록한 서포트/업그레이드를 어느 플레이어의 덱에서든 찾아 플레이 영역에 놓고,
        /// 놓은 카드 비용 합계만큼 메인 음모에 위협을 더한다(시작 위협 뒤 적용).
        /// #2는 기록 1장, #3은 기록한 카드 전부(#1·#2 기록분).
        /// </summary>
        private void W66CampaignRecordedSetup(MojoCampaign save, int order)
        {
            if (save == null) return;
            int totalCost = 0;
            for (int i = 0; i < Players.Count; i++)
            {
                PlayerState p = Players[i];
                if (p == null || p.Defeated) continue;
                if (!save.RecordedCards.TryGetValue(i, out List<string> codes) || codes == null) continue;
                // #2에서는 첫 기록만, #3에서는 기록 전부.
                List<string> take = order >= 3 ? new List<string>(codes) : codes.Take(1).ToList();
                foreach (string code in take)
                {
                    if (!CardDatabase.All.TryGetValue(code, out CardDef def)) continue;
                    Card copy = null;
                    PlayerState from = null;
                    foreach (PlayerState q in Players)
                    {
                        copy = q.Deck.FirstOrDefault(c => c.Def != null && c.Def.Code == code);
                        if (copy != null) { from = q; break; }
                    }
                    if (copy == null)
                    {
                        Say($"캠페인 기록: '{def.Ko}' 사본이 어느 덱에도 없어 놓을 수 없습니다.");
                        continue;
                    }
                    if (def.Unique && W66AllPlay.Any(c => c.Def != null && c.Def.Code == code))
                    {
                        Say($"캠페인 기록: '{def.Ko}'은(는) 고유 카드라 이미 플레이 영역에 있어 놓을 수 없습니다.");
                        continue;
                    }
                    var pr = new ChoicePrompt
                    {
                        Title = "캠페인 기록",
                        Message = $"{p.Label} — 기록한 '{def.Ko}'(비용 {Math.Max(0, def.Cost)})을(를) 덱에서 찾아 플레이 영역에 놓을 수 있습니다. 놓은 카드 비용 합계만큼 메인 음모에 위협이 더해집니다.",
                        PreviewCode = code,
                        CancelLabel = "놓지 않는다"
                    };
                    pr.Add($"'{def.Ko}'을(를) 플레이 영역에 놓는다");
                    if (Choose(pr) != 0) continue;
                    from.Deck.Remove(copy);
                    Shuffle(from.Deck);   // 덱 탐색 뒤 섞는다
                    copy.Zone = Zone.Play;
                    copy.Owner = p;
                    copy.Exhausted = false;
                    copy.Damage = 0;
                    copy.Counters = PrintedCounters(code);
                    p.Play.Add(copy);
                    totalCost += Math.Max(0, def.Cost);
                    Say($"캠페인 기록: {Josa.Iga(p.Label)} '{def.Ko}'을(를) 플레이 영역에 놓습니다. (비용 {Math.Max(0, def.Cost)})");
                }
            }
            if (totalCost > 0)
            {
                _w66PendingCampaignThreat = totalCost;
                Say($"캠페인 기록: 놓은 카드 비용 합계 {totalCost}만큼 메인 음모에 위협을 더합니다.");
            }
        }

        /// <summary>기록 카드 위협을 시작 위협 배치 뒤에 놓는다(한 번만).</summary>
        public void W66ApplyPendingCampaignThreat()
        {
            if (_w66PendingCampaignThreat <= 0 || GameEnded || MainScheme == null) return;
            int n = _w66PendingCampaignThreat;
            _w66PendingCampaignThreat = 0;
            PlaceThreat(MainScheme, n, "캠페인 기록", allowInterrupt: false);
        }

        /// <summary>
        /// 익스퍼트 캠페인 지속 피해 — 지난 시나리오 남은 체력으로 시작하고,
        /// 뒷면 조우 카드 1장을 받고 인쇄 체력까지 회복할 수 있다.
        /// 지난 판에 쓰러졌던 플레이어는 뒷면 조우 카드를 받고 인쇄 체력으로 재합류한다.
        /// </summary>
        private void W66CampaignExpertCarry(MojoCampaign save)
        {
            if (!IsExpertCampaignMode || save == null) return;
            if (save.PartyHp == null || save.PartyHp.Count == 0) return;
            for (int i = 0; i < Players.Count && i < save.PartyHp.Count; i++)
            {
                PlayerState p = Players[i];
                if (p == null || p.Identity == null || p.Defeated) continue;
                int baseHp = p.HeroDef != null ? p.HeroDef.Hp : p.Identity.MaxHp;
                int left = Math.Min(save.PartyHp[i], baseHp);
                using (As(p))
                {
                    if (left <= 0)
                    {
                        Identity.Damage = Math.Max(0, Identity.MaxHp - baseHp);
                        Say($"익스퍼트 캠페인: {Josa.Iga(p.Label)} 뒷면 조우 카드 1장을 받고 인쇄 체력 {baseHp}로 재합류합니다.");
                        W66GiveFacedownEncounter(p, "익스퍼트 캠페인 재합류");
                        continue;
                    }
                    Identity.Damage = Math.Max(0, Identity.MaxHp - left);
                    Say($"익스퍼트 캠페인: {Josa.Iga(p.Label)} 남은 체력 {left}로 시작합니다. (피해 {Identity.Damage})");
                    if (Identity.Damage <= 0) continue;
                    var pr = new ChoicePrompt
                    {
                        Title = "체력 회복 선택",
                        Message = V3153CarryMessage(p,
                            "뒷면 조우 카드 1장을 받고 인쇄 체력까지 회복할 수 있습니다."),
                        CancelLabel = "남은 체력으로 계속한다"
                    };
                    pr.Add("뒷면 조우 카드 1장을 받고 회복한다");
                    if (Choose(pr) == 0)
                    {
                        Identity.Damage = Math.Max(0, Identity.MaxHp - baseHp);
                        Say($"{p.Label}: 뒷면 조우 카드 1장 — 인쇄 체력까지 회복합니다.");
                        W66GiveFacedownEncounter(p, "익스퍼트 캠페인 회복");
                    }
                }
            }
        }

        /// <summary>기록할 수 있는 비용 상한 — #1 챔피언 야유 면·#2 메인 음모 위협 10[per_hero] 미만이면 3.</summary>
        public int W66RecordCostLimit()
        {
            if (Scenario == null) return 2;
            if (Scenario.CampaignOrder == 1)
                return W66Champion != null && W66Champion.Def != null &&
                       W66Champion.Def.Code == "39003a" ? 3 : 2;
            if (Scenario.CampaignOrder == 2)
                return Threat < 10 * PlayerCount ? 3 : 2;
            return 2;
        }

        /// <summary>캠페인 승리 기록 — 롱샷·장르 체크·기록 카드 선택·이월 체력.</summary>
        public void W66RecordCampaignVictory()
        {
            if (!IsMojoCampaign || Progress == null) return;
            int order = Scenario.CampaignOrder;
            bool longshotInPlay = W66AllPlay.Any(c => c.Def != null && c.Def.Code == "39071");
            var picks = new Dictionary<int, string>();
            if (order == 1 || order == 2)
            {
                int limit = W66RecordCostLimit();
                for (int i = 0; i < Players.Count; i++)
                {
                    PlayerState p = Players[i];
                    if (p == null || p.Defeated) continue;
                    var candidates = W66RecordCandidates(p, limit);
                    if (candidates.Count == 0)
                    {
                        Say($"캠페인 기록: {Josa.Iga(p.Label)} 기록할 수 있는 비용 {limit} 이하 서포트/업그레이드가 없습니다.");
                        continue;
                    }
                    var pr = new ChoicePrompt
                    {
                        Title = "캠페인 기록",
                        Message = $"{p.Label} — 조종 중인 비용 {limit} 이하 서포트나 업그레이드 1장을 캠페인 로그에 기록할 수 있습니다. 다음 시나리오 시작 때 플레이 영역에 놓을 수 있지만, 놓은 카드 비용만큼 메인 음모에 위협이 더해집니다.",
                        CancelLabel = "기록하지 않는다",
                        AfterGame = true   // 승리 처리 뒤에 묻는다
                    };
                    foreach (Card c in candidates)
                        pr.Add($"{c.Name} (비용 {c.Def.Cost})");
                    int pick = Choose(pr);
                    if (pick >= 0 && pick < candidates.Count)
                    {
                        picks[i] = candidates[pick].Def.Code;
                        Say($"캠페인 기록: {Josa.Iga(p.Label)} '{candidates[pick].Name}'을(를) 기록합니다.");
                    }
                }
            }
            var hp = new List<int>();
            foreach (PlayerState p in Players)
            {
                if (p == null || p.Identity == null) { hp.Add(0); continue; }
                int baseHp = p.HeroDef != null ? p.HeroDef.Hp : p.Identity.MaxHp;
                int left = p.Defeated ? 0 : Math.Max(0, p.Identity.MaxHp - p.Identity.Damage);
                hp.Add(Math.Min(left, baseHp));   // 인쇄 체력보다 많이 남으면 인쇄 체력으로 기록
            }
            Say(longshotInPlay
                ? "캠페인 기록: 롱샷이 플레이 영역에 있습니다."
                : "캠페인 기록: 롱샷이 플레이 영역에 없습니다.");
            Say("캠페인 기록: 사용한 장르 체크 — " +
                string.Join(", ", W66Modules.Select(ModuleKo)));
            var heroes = new List<string> { Setup.HeroKey };
            foreach (PlayerState p in Players.Skip(1))
                if (p.HeroDeck != null && !heroes.Contains(p.HeroDeck.Key)) heroes.Add(p.HeroDeck.Key);
            foreach (string hk in heroes)
                Progress.ApplyMojoVictory(hk, Scenario, longshotInPlay,
                    new List<string>(W66Modules), picks, hp);
            SaveProgressQuietly();
        }

        private List<Card> W66RecordCandidates(PlayerState p, int limit)
        {
            var seen = new HashSet<string>(StringComparer.Ordinal);
            var list = new List<Card>();
            void Consider(Card c)
            {
                if (c == null || c.Def == null || !seen.Add(c.Uid)) return;
                if (c.Def.Kind != CardType.Support && c.Def.Kind != CardType.Upgrade) return;
                if (c.Def.Cost < 0 || c.Def.Cost > limit) return;   // 비용 없는 카드는 기록 불가
                list.Add(c);
            }
            foreach (Card c in p.Play) Consider(c);
            // 동료·아이덴티티에 붙은 업그레이드도 그 플레이어가 조종한다.
            foreach (Card host in W66AllPlay.ToList())
                foreach (Card a in host.Attachments)
                    if (a.Owner == p) Consider(a);
            return list;
        }
    }
}
