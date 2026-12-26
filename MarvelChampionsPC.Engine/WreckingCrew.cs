using System;
using System.Collections.Generic;
using System.Linq;

namespace MarvelChampionsPC.Engine
{
    /// <summary>
    /// 렉킹 크루 시나리오 — 레커 · 썬더볼 · 파일드라이버 · 불도저가 동시에 등장하고,
    /// 활성 빌런 카운터가 부가 음모의 위협에 따라 옮겨 다닌다. 모듈러는 쓰지 않는다.
    /// </summary>
    public sealed partial class Game
    {
        /// <summary>플레이 영역의 렉킹 크루 빌런 4명(순서: 레커·썬더볼·파일드라이버·불도저).</summary>
        public readonly List<Card> CrewVillains = new List<Card>();
        /// <summary>각 빌런의 부가 음모(같은 순서).</summary>
        public readonly List<Card> CrewSchemes = new List<Card>();
        /// <summary>익스트림 난이도 — 각 A 빌런 아래 놓인 B 빌런(같은 순서, 없으면 null).
        /// A가 격파되면 B가 플레이에 들어오고 부가 음모는 그대로 유지된다.</summary>
        public readonly List<Card> CrewUnderVillains = new List<Card>();
        /// <summary>활성 빌런 카운터가 놓인 빌런의 인덱스.</summary>
        public int ActiveCrewIndex;

        /// <summary>빌런별 조우 덱(원작: 빌런마다 자기 덱에서 카드를 공개한다).</summary>
        private readonly Dictionary<string, List<Card>> _crewDecks = new Dictionary<string, List<Card>>();
        private readonly Dictionary<string, List<Card>> _crewDiscards = new Dictionary<string, List<Card>>();
        private string _loadedCrewSet = "";

        /// <summary>지금 로드된 빌런 덱을 저장하고 다른 빌런의 덱을 불러온다.</summary>
        private void SwapCrewDeck(string set)
        {
            if (string.IsNullOrEmpty(set)) return;
            if (!string.IsNullOrEmpty(_loadedCrewSet))
            {
                _crewDecks[_loadedCrewSet] = new List<Card>(EncounterDeck);
                _crewDiscards[_loadedCrewSet] = new List<Card>(EncounterDiscard);
            }
            EncounterDeck.Clear();
            EncounterDiscard.Clear();
            if (_crewDecks.TryGetValue(set, out List<Card> deck)) EncounterDeck.AddRange(deck);
            if (_crewDiscards.TryGetValue(set, out List<Card> disc)) EncounterDiscard.AddRange(disc);
            // 강화 봇 구간 C — 로드된 덱의 저장본은 낡은 스냅샷이라 남겨 두면 같은
            // 인스턴스가 두 곳에 있는 것처럼 보인다. 저장소는 비활성 빌런 덱만 든다.
            _crewDecks.Remove(set);
            _crewDiscards.Remove(set);
            _loadedCrewSet = set;
            foreach (Card c in EncounterDeck) c.Zone = Zone.EncounterDeck;
            foreach (Card c in EncounterDiscard) c.Zone = Zone.EncounterDiscard;
        }

        /// <summary>
        /// 비활성 크루 빌런들의 조우 덱·버린 더미에 보관 중인 카드 전부.
        /// 로드된 덱은 EncounterDeck/EncounterDiscard가 정본이라 여기 없다.
        /// 플레이어 카드가 조우 덱에 섞인 경우(코스믹 존재·닌자 등) 활성 빌런이
        /// 바뀌면 이 보관소로 들어가므로, 총량 검사는 이 목록까지 봐야 한다.
        /// </summary>
        public List<Card> CrewInactiveDeckCards()
        {
            var list = new List<Card>();
            foreach (List<Card> deck in _crewDecks.Values) list.AddRange(deck);
            foreach (List<Card> disc in _crewDiscards.Values) list.AddRange(disc);
            return list;
        }

        /// <summary>셋업 — 빌런 4명과 부가 음모 4장을 플레이에 놓고, 조우 덱을 빌런별로 나눈다.</summary>
        public void PartitionCrewDecks()
        {
            _crewDecks.Clear();
            _crewDiscards.Clear();
            var all = new List<Card>(EncounterDeck);
            EncounterDeck.Clear();
            foreach (Card v in CrewVillains)
            {
                _crewDecks[v.Def.Set] = new List<Card>();
                _crewDiscards[v.Def.Set] = new List<Card>();
            }
            string fallback = CrewVillains.Count > 0 ? CrewVillains[0].Def.Set : "";
            foreach (Card c in all)
            {
                // 전수조사 구간9 — 삽입물: 이 시나리오에서는 네메시스·의무 카드를
                // 쓰지 않는다. 의무 카드가 레커 덱에 섞이지 않게 따로 빼 둔다.
                if (c.Def.Kind == CardType.Obligation)
                {
                    c.Zone = Zone.SetAside;
                    SetAside.Add(c);
                    continue;
                }
                string set = c.Def.Set;
                if (!_crewDecks.ContainsKey(set)) set = fallback;
                if (!_crewDecks.ContainsKey(set)) continue;
                _crewDecks[set].Add(c);
            }
            foreach (KeyValuePair<string, List<Card>> kv in _crewDecks)
            {
                Shuffle(kv.Value);
                Say($"{CrewVillains.FirstOrDefault(v => v.Def.Set == kv.Key)?.Name} 조우 덱 {kv.Value.Count}장");
            }
            _loadedCrewSet = "";
            SwapCrewDeck(CrewVillains[0].Def.Set);
        }

        public bool IsWreckingCrew
        {
            get { return Scenario != null && Scenario.Setup == "wrecking_crew"; }
        }

        public bool IsCrewVillain(Card c)
        {
            return c != null && CrewVillains.Contains(c);
        }

        public Card ActiveCrewVillain =>
            ActiveCrewIndex >= 0 && ActiveCrewIndex < CrewVillains.Count ? CrewVillains[ActiveCrewIndex] : null;

        public Card CrewSchemeOf(Card villain)
        {
            int i = CrewVillains.IndexOf(villain);
            return i >= 0 && i < CrewSchemes.Count ? CrewSchemes[i] : null;
        }

        public int CrewSchemeIndex(Card scheme)
        {
            return CrewSchemes.IndexOf(scheme);
        }

        /// <summary>셋업 — 빌런 4명과 부가 음모 4장을 플레이에 놓고 활성 카운터를 레커에 둔다.</summary>
        public void SetupWreckingCrew()
        {
            CrewVillains.Clear();
            CrewSchemes.Clear();
            CrewUnderVillains.Clear();
            bool extreme = Setup.Difficulty == Difficulty.Extreme;
            List<string> villains = Setup.Difficulty == Difficulty.Expert && Scenario.CrewExpert.Count > 0
                ? Scenario.CrewExpert : Scenario.CrewVillains;
            for (int i = 0; i < villains.Count; i++)
            {
                Card v = NewCard(villains[i]);
                v.Zone = Zone.Play;
                v.MaxHp = v.Def.Hp * PlayerCount;   // v2.0 Phase 2 — 크루 빌런 체력도 ×플레이어 수 (H4)
                CrewVillains.Add(v);
                // 익스트림 — B 빌런을 A 아래 놓는다(플레이 밖, 효과 대상 아님).
                Card under = null;
                if (extreme && i < Scenario.CrewExpert.Count)
                {
                    under = NewCard(Scenario.CrewExpert[i]);
                    under.Zone = Zone.SetAside;
                    under.MaxHp = under.Def.Hp * PlayerCount;
                }
                CrewUnderVillains.Add(under);
            }
            for (int i = 0; i < Scenario.CrewSchemes.Count; i++)
            {
                Card s = NewCard(Scenario.CrewSchemes[i]);
                s.Zone = Zone.Play;
                s.Threat = s.Def.BaseThreat + SideSchemeHinderThreat(s);   // 원작: 시작 위협(인쇄값) + Hinder X×인원(v3.15.9)
                CrewSchemes.Add(s);
                SideSchemes.Add(s);
            }
            ActiveCrewIndex = 0;
            Villain = CrewVillains[0];
            VillainStage = 0;
            PartitionCrewDecks();
            Say("렉킹 크루 넷이 동시에 등장합니다 — 레커 · 썬더볼 · 파일드라이버 · 불도저!");
            if (extreme)
                Say("익스트림 난이도 — 각 빌런 아래에 B 버전이 놓여 있습니다. A가 격파되면 B가 등장하고 부가 음모는 그대로 유지됩니다.");
            foreach (Card v in CrewVillains)
                Say($"  {v.Name}: HP {v.MaxHp} · 공격 {v.Def.Atk} · 암약 {v.Def.Sch}");
            foreach (Card s in CrewSchemes)
                Say($"  부가 음모 '{s.Name}' (위협 {s.Threat}/{s.Def.BaseThreat})");
            Say($"활성 카운터: {Villain.Name}. 빌런 페이즈마다 위협이 가장 많은 부가 음모의 빌런이 활성화합니다.");
            Ui.Animate(AnimKind.BigBanner, null, "렉킹 크루!");
            Ui.Sound(SoundKind.Bad);
            Ui.Refresh();
        }

        // ────────────────────────────────────────── 위협

        /// <summary>부가 음모의 강타자 계열 효과가 발동하는 위협 임계치(원작: 10 이상).</summary>
        public const int CrewHardHitterThreshold = 10;
        /// <summary>강타자 계열 효과가 발동한 뒤 남기는 위협(원작: 3만 남기고 모두 제거).</summary>
        public const int CrewHardHitterRemainder = 3;

        // 웨이브1 검수 — PlaceThreat 경유로 놓인 크루 위협이 강타자를 발동시켰는가.
        // AddCrewThreat 가 중첩 호출(난입 효과 등)돼도 바깥 호출의 결과를 덮지 않도록
        // 호출 전 값을 저장·복원한다.
        private bool _crewHardHitterHit;
        // 구간9 근사 — AddCrewThreatDirect가 실제로 놓은 양(방지 난입 뒤).
        // 중첩 호출이 바깥 값을 덮지 않게 AddCrewThreat가 저장·복원한다.
        private int _crewThreatPlacedDirect;

        /// <summary>부가 음모에 위협을 놓고 '강타자' 계열 강제 반응을 본다.
        /// 웨이브1 검수 — 직접 더하면 위협 방지 난입 창이 열리지 않으므로 PlaceThreat 를
        /// 거치고, 실제 배치는 PlaceThreat 가 AddCrewThreatDirect 로 되돌려 맡긴다
        /// (방지·대체로 줄거나 사라진 양은 그만큼만 놓인다).</summary>
        /// <returns>이번에 강타자 계열 효과가 발동했으면 true.</returns>
        public bool AddCrewThreat(int index, int amount, string source)
        {
            return AddCrewThreat(index, amount, source, out _);
        }

        /// <summary>AddCrewThreat + 방지·대체 난입을 거친 뒤 실제로 놓인 위협 수(out).
        /// 황소 돌진(07055)처럼 "놓인 위협 1점마다"를 세는 효과가 쓴다.</summary>
        public bool AddCrewThreat(int index, int amount, string source, out int placed)
        {
            placed = 0;
            if (amount <= 0 || index < 0 || index >= CrewSchemes.Count) return false;
            bool prevHit = _crewHardHitterHit;
            int prevPlaced = _crewThreatPlacedDirect;
            _crewHardHitterHit = false;
            _crewThreatPlacedDirect = 0;
            PlaceThreat(CrewSchemes[index], amount, source);
            bool hit = _crewHardHitterHit;
            placed = _crewThreatPlacedDirect;
            _crewHardHitterHit = prevHit;
            _crewThreatPlacedDirect = prevPlaced;
            return hit;
        }

        /// <summary>구간9 근사 — "각 부가 음모"는 크루 부가 음모만이 아니라 플레이 중인
        /// 모든 부가 음모다(탈옥 07001b·신비한 연결 07015). 크루 음모는 강타자 판정을
        /// 거치고, 그 밖의 부가 음모는 PlaceThreat로 놓는다.</summary>
        public void PlaceThreatOnEachSideScheme(int amount, string source)
        {
            foreach (Card scheme in VisibleSideSchemes()) // 구간11 재검수 B: 3B는 부가 음모 아님
            {
                if (GameEnded) break;
                if (!SideSchemes.Contains(scheme)) continue;
                int idx = CrewSchemes.IndexOf(scheme);
                if (idx >= 0) AddCrewThreat(idx, amount, source);
                else PlaceThreat(scheme, amount, source);
            }
        }

        /// <summary>PlaceThreat 의 난입 창을 이미 거친 크루 위협의 실제 배치와 강타자 판정.
        /// 다른 곳에서 직접 부르면 난입 창이 열리지 않으므로 PlaceThreat 경유로만 쓴다.</summary>
        /// <returns>이번에 강타자 계열 효과가 발동했으면 true.</returns>
        internal bool AddCrewThreatDirect(int index, int amount, string source)
        {
            if (amount <= 0 || index < 0 || index >= CrewSchemes.Count) return false;
            Card scheme = CrewSchemes[index];
            if (!scheme.Attachments.Any(a => a.Def.Code == "07005" || a.Def.Code == "07021" || a.Def.Code == "07036" || a.Def.Code == "07050"))
            {
                // Held Hostage 는 저지로 제거하지 못하게 할 뿐, 놓이는 것은 막지 않는다.
            }
            _crewThreatPlacedDirect = amount;
            scheme.Threat += amount;
            Say($"{scheme.Name}에 위협 {amount} ({source}) → {scheme.Threat}/{CrewHardHitterThreshold}");
            // 2026-12-26 2차 — 위협 상승 수치(+N)를 UI 가 푸른 별모양 배지로 띄운다.
            Ui.Animate(AnimKind.Flash, scheme.Uid, "+" + amount);
            Ui.Sound(SoundKind.Bad);
            // v1.9.11 — 원작: '위협이 10 이상일 때만' 강타자 계열 효과가 발동한다.
            bool hit = false;
            // 구간9 근사 — 부가 음모 본문이 무효면 강타자 강제 반응도 발동하지 않는다.
            if (scheme.Threat >= CrewHardHitterThreshold && !IsTextBlanked(scheme))
            {
                TriggerHardHitter(index);
                hit = true;
            }
            Ui.Refresh();
            return hit;
        }

        /// <summary>부가 음모의 위협이 10 이상 — 강타자 계열 효과 후 3만 남긴다.
        /// 효과(피해·기절·버리기 등)가 적용되기 전에 음모 카드를 확인 창으로
        /// 보여 주고 탭할 때까지 멈춘다 — 피해로 쓰러져도 원인을 알 수 있게.</summary>
        private void TriggerHardHitter(int index)
        {
            Card scheme = CrewSchemes[index];
            Card villain = CrewVillains[index];
            Say($"'{scheme.Name}' 위협 {scheme.Threat} — {villain.Name}의 음모가 완성되어 효과가 발동합니다.");
            ConfirmSchemeCompletion(scheme, villain.Name + "의 음모 완성!");
            Cards.CardSystem.TryHardHitter(this, scheme, index, "crew");

            scheme.Threat = CrewHardHitterRemainder;
            Ui.Animate(AnimKind.Banner, null, "음모 완성!");
            Ui.Refresh();
        }

        /// <summary>장착물 보정을 포함한 크루 빌런 공격력(쇠지렛대·쇠사슬 추·방사능 축적·투구·돌진 속도).</summary>
        public int CrewAtk(Card v)
        {
            if (v == null) return 0;
            return v.Def.Atk + v.Attachments.Where(a => !IsTextBlanked(a)).Sum(a => a.Def.Atk);   // 구간9 근사 — 본문 무효 장착물 보정 없음
        }

        /// <summary>장착물 보정을 포함한 크루 빌런 암약력(레커의 명령).</summary>
        public int CrewSch(Card v)
        {
            if (v == null) return 0;
            return v.Def.Sch + v.Attachments.Where(a => !IsTextBlanked(a)).Sum(a => a.Def.Sch);   // 구간9 근사 — 본문 무효 장착물 보정 없음
        }

        /// <summary>지정 빌런의 조우 덱으로 잠시 바꿔 실행하고 원래 덱으로 되돌린다.
        /// 결정6 — 중첩 공격(다른 크루 빌런 덱으로 해결 중)에서 들어오면 활성
        /// 빌런 덱이 아니라 바깥 공격의 덱으로 복원한다. 도중에 활성 빌런이
        /// 바뀌었으면 그 변경을 존중해 새 활성 빌런 덱을 로드한 상태로 둔다.</summary>
        public void WithCrewDeck(int index, Action body)
        {
            if (index < 0 || index >= CrewVillains.Count) { body(); return; }
            string set = CrewVillains[index].Def.Set;
            if (_loadedCrewSet == set) { body(); return; }
            string prevLoadedSet = _loadedCrewSet;
            int prevActiveIndex = ActiveCrewIndex;
            SwapCrewDeck(set);
            try { body(); }
            finally
            {
                if (ActiveCrewIndex != prevActiveIndex)
                {
                    Card active = ActiveCrewVillain;
                    if (active != null && _loadedCrewSet != active.Def.Set) SwapCrewDeck(active.Def.Set);
                }
                else if (!string.IsNullOrEmpty(prevLoadedSet) && _loadedCrewSet != prevLoadedSet)
                    SwapCrewDeck(prevLoadedSet);
            }
        }

        /// <summary>위협이 가장 많은 부가 음모의 빌런을 활성 빌런으로(동률이면 첫 번째 플레이어가 정한다).</summary>
        public void MoveActiveCrewToMostThreat(string reason)
        {
            V311CrewActiveToMostThreat(reason);
        }

        /// <summary>위협이 가장 적은 부가 음모의 빌런을 활성 빌런으로.</summary>
        public void MoveActiveCrewToLeastThreat(string reason)
        {
            if (CrewSchemes.Count == 0) return;
            SetActiveCrew(CrewLeastThreatIndex(reason), reason);
        }

        /// <summary>부가 음모 위협이 가장 많은 빌런 인덱스 — 동률이면 첫 번째 플레이어가 고른다
        /// (07001 본문의 동률 규칙과 RRG v1.8 p.40 Simultaneous Resolution).</summary>
        public int CrewMostThreatIndex(string reason)
        {
            return CrewThreatExtremeIndex(true, reason);
        }

        /// <summary>부가 음모 위협이 가장 적은 빌런 인덱스 — 동률이면 첫 번째 플레이어가 고른다.</summary>
        public int CrewLeastThreatIndex(string reason)
        {
            return CrewThreatExtremeIndex(false, reason);
        }

        private int CrewThreatExtremeIndex(bool most, string reason)
        {
            if (CrewSchemes.Count == 0) return 0;
            int extreme = most ? CrewSchemes.Max(s => s.Threat) : CrewSchemes.Min(s => s.Threat);
            var tied = new List<int>();
            for (int i = 0; i < CrewSchemes.Count; i++)
                if (CrewSchemes[i].Threat == extreme) tied.Add(i);
            if (tied.Count <= 1) return tied.Count == 1 ? tied[0] : 0;
            var p = new ChoicePrompt
            {
                Title = reason,
                Message = most
                    ? "부가 음모 위협이 가장 많은 빌런이 여럿입니다. 첫 번째 플레이어가 고릅니다."
                    : "부가 음모 위협이 가장 적은 빌런이 여럿입니다. 첫 번째 플레이어가 고릅니다.",
                CancelLabel = null   // 동률이면 반드시 골라야 한다 — 취소 버튼 없음
            };
            foreach (int i in tied)
            {
                p.Add(i < CrewVillains.Count ? CrewVillains[i].Def.Ko : CrewSchemes[i].Name);
                // 빌런 카드 그림+롱프레스 상세용 코드(2026-12-22) — 코드가 없으면
                // 모바일에서 이름 버튼만 뜨고 창이 선택지보다 훨씬 컸다.
                if (i < CrewVillains.Count) p.Options[p.Options.Count - 1].CardCode = CrewVillains[i].Def.Code;
            }
            int k = Choose(p);
            return k >= 0 && k < tied.Count ? tied[k] : tied[0];
        }

        /// <summary>
        /// v3.11 — 활성 카운터를 '부가 음모 위협이 가장 많은 빌런'에게 옮긴다.
        /// 동률이면 첫 번째 플레이어가 정한다(원작 삽입물 p.6).
        /// </summary>
        public void V311CrewActiveToMostThreat(string reason)
        {
            if (CrewSchemes.Count == 0) { ActiveCrewIndex = 0; Villain = CrewVillains[0]; return; }
            int best = 0;
            for (int i = 1; i < CrewSchemes.Count; i++)
                if (CrewSchemes[i].Threat > CrewSchemes[best].Threat) best = i;
            var tied = new List<int>();
            for (int i = 0; i < CrewSchemes.Count; i++)
                if (CrewSchemes[i].Threat == CrewSchemes[best].Threat) tied.Add(i);
            int pick = best;
            if (tied.Count > 1)
            {
                var p = new ChoicePrompt
                {
                    Title = "활성 카운터",
                    Message = "부가 음모 위협이 가장 많은 빌런이 여럿입니다. 첫 번째 플레이어가 고릅니다.",
                    CancelLabel = null   // 동률이면 반드시 골라야 한다 — 취소 버튼 없음
                };
                foreach (int i in tied)
                {
                    p.Add(CrewVillains[i].Def.Ko);
                    // 빌런 카드 그림+롱프레스 상세용 코드(2026-12-22).
                    p.Options[p.Options.Count - 1].CardCode = CrewVillains[i].Def.Code;
                }
                int k = Choose(p);
                if (k >= 0 && k < tied.Count) pick = tied[k];
            }
            SetActiveCrew(pick, reason);
        }

        public void SetActiveCrew(int index, string reason)
        {
            if (index < 0 || index >= CrewVillains.Count) return;
            int before = ActiveCrewIndex;
            if (index != ActiveCrewIndex) SwapCrewDeck(CrewVillains[index].Def.Set);
            ActiveCrewIndex = index;
            Villain = CrewVillains[index];
            if (before != index)
            {
                Say($"활성 카운터 → {Villain.Name} ({reason})");
                Ui.Animate(AnimKind.Attach, Villain.Uid, "active");
            }
            Ui.Refresh();
        }

        // ────────────────────────────────────────── 빌런 페이즈

        /// <summary>렉킹 크루 전용 빌런 페이즈.</summary>
        public void RunWreckingCrewVillainPhase()
        {
            Phase = Phase.Villain;
            Wave3VillainPhaseStart();   // 구간17 P5 자매의 경쟁(18025)
            // v2.9 — 미스터 나이프(17026)의 '이번 빌런 페이즈 1회' 플래그를 비운다.
            foreach (PlayerState p in PlayersInPlayerOrder()) p.MisterKnifeTreacherySurgedThisPhase = false;
            // v2.0 Phase 2 — 빌런 페이즈는 공유 단계다. 선 플레이어 기준으로 시작한다(3.4).
            if (PlayerCount > 1 && !Players[Math.Max(0, Math.Min(Players.Count - 1, FirstPlayerIndex))].Defeated)
                ActiveIndex = FirstPlayerIndex;
            Say($"── 빌런 페이즈 (라운드 {Round}) ──");
            // v1.9.10 — 플레이어 단계 → 빌런 단계 전환: 화면 가운데 '단계전환!' 을 약 1초.
            PhaseTransitionBanner();
            // v1.8.9 — 단계 전환 배너(TODO-14)
            PhaseBanner("적군 턴!", true);

            // 1) 메인 음모에 위협 (에스컬레이션)
            PhaseBanner("위험 단계");
            StageLabel = "위험 증가 단계";
            SayStage(StageLabel);
            int esc = CurrentMainStage != null ? CurrentMainStage.Esc : 1;
            int escBase = esc;
            esc *= PlayerCount;   // v2.0 Phase 2 — 에스컬레이션 ×플레이어 수 (3.7 H6)
            Say($"1) 메인 음모에 위협 {esc}");
            if (PlayerCount > 1) Say($"   — 위험 증가 {escBase} × 플레이어 {PlayerCount}");
            PlaceThreat(MainScheme, esc, "빌런 페이즈");
            if (GameEnded) return;

            // 1b) 탈옥 — 각 부가 음모에 위협 1, 가장 많은 빌런으로 활성 이동
            // 구간9 재검수 — 메인 음모 본문이 무효면 강제 반응도 발동하지 않는다.
            if (MainScheme == null || !IsTextBlanked(MainScheme))
            {
                Say("[star] 탈옥: 각 부가 음모에 위협 1을 놓습니다.");
                PlaceThreatOnEachSideScheme(1, "탈옥");   // 구간9 근사 — 각 부가 음모 전부
                if (GameEnded) return;
                MoveActiveCrewToMostThreat("탈옥");
            }
            Ui.Pause(260);

            // 2) 활성 빌런 하나만 활성화 — v2.0 Phase 2: 플레이어 수만큼(각 플레이어를 대상으로)
            PhaseBanner("빌런 단계");
            StageLabel = "빌런 단계";
            SayStage(StageLabel);
            foreach (PlayerState p in PlayersInPlayerOrder())
            {
                if (GameEnded) break;
                if (p.Defeated) continue;
                if (PlayerCount > 1) Ui.FocusPlayer(p.Index);   // v2.0.1 — 부스트 전에 대상 매트로
                using (As(p))
                {
                    if (PlayerCount > 1) ClearBoostState();
                    CrewVillainActivation(ActiveCrewIndex);
                }
            }
            if (GameEnded) return;

            // 2b) 하수인 활성화 — 교전한 플레이어 기준.
            //     악당 하수인의 부스트로 활성화 도중 새로 교전한 하수인도 같은 단계에서 활성화한다.
            ActivateRemainingMinions(new HashSet<Card>());
            if (GameEnded) return;

            // 3) 조우 카드 — 플레이어마다 1 + 해저드 장
            PhaseBanner("조우 단계");
            StageLabel = "조우 단계";
            SayStage(StageLabel);
            DealEncounterCards();
            if (GameEnded) return;

            StageLabel = "플레이어 단계";
            PhaseBanner("플레이어 턴!");
            EndOfVillainPhase();
        }

        /// <summary>지정한 빌런이 활성화한다 — 히어로면 공격, 일상이면 자신의 부가 음모에 암약.</summary>
        public void CrewVillainActivation(int index)
        {
            if (index < 0 || index >= CrewVillains.Count) return;
            Card v = CrewVillains[index];
            if (v == null) return;
            v.Exhausted = false;
            Say($"2) {v.Name} 활성화");

            // 혼란/기절은 공격만 막는다
            if (Form == Form.AlterEgo)
            {
                if (v.Confused)
                {
                    v.Status &= ~Status.Confused;
                    Say($"{Josa.Iga(v.Name)} 혼란 상태라 암약하지 못합니다. (혼란 제거)");
                    Ui.Animate(AnimKind.Status, v.Uid, "혼란!");
                    Ui.Refresh();
                    Ui.Pause(320);
                    return;
                }
                int icons = DrawBoostCards(1, v.Def.Ko + " 활성화", BoostKind.Scheme, CrewSch(v));
                // RRG v1.8 p.39 암약 2단계 — ★부스트를 위협 배치(3단계) 전에 해결한다.
                ResolveBoostEffectsPreDamage();
                int threat = CrewSch(v) + icons;
                threat = OfferEmergencyInterrupt(threat, v.Def.Ko);   // 비상사태 — 렉킹 크루 빌런 암약도 제안한다
                // 구간9 재검수 — "암약하면 자기 부가 음모에"는 빌런 본문이라 무효면 메인 음모로 간다.
                if (IsTextBlanked(v))
                {
                    Say($"{v.Name} 암약 (암약 {CrewSch(v)} + 부스트 {icons} = 위협 {threat}) — 본문 무효라 메인 음모에 위협");
                    PlaceThreat(MainScheme, threat, v.Def.Ko + " 암약", activationThreat: true, sourceCharacter: v);
                }
                else
                {
                    Say($"{v.Name} 암약 (암약 {CrewSch(v)} + 부스트 {icons} = 위협 {threat}) — 자신의 부가 음모에 위협");
                    AddCrewThreat(index, threat, v.Def.Ko + " 암약");
                }
                ResolveBoostEffects(false);
                AfterCrewVillainSchemed(index);
                Ui.Refresh();
                return;
            }

            if (v.Stunned)
            {
                v.Status &= ~Status.Stunned;
                Say($"{Josa.Iga(v.Name)} 기절 상태라 공격하지 못합니다. (기절 제거)");
                Ui.Animate(AnimKind.Status, v.Uid, "기절!");
                Ui.Refresh();
                Ui.Pause(320);
                return;
            }

            Card crewVillain = v;
            DeferAttackBoost(v, 1, () => DrawBoostCards(1, crewVillain.Def.Ko + " 활성화", BoostKind.Attack, CrewAtk(crewVillain)));   // 구간5B
            int atk = CrewAtk(v);
            if (v.Def.Code == "07002" || v.Def.Code == "07003")
            {
                // 레커 — 방어되지 않은 공격에 +2 (방어 선택 뒤에 적용하기 위해 예상치를 안내만 한다)
                Say("레커: 이 공격이 방어되지 않으면 공격력 +2");
            }
            bool overkill = (v.Def.Code == "07046" || v.Def.Code == "07047") && !IsTextBlanked(v);   // 불도저 (구간9 근사 — 본문 무효 검사)
            var allyBefore = Play.Where(c => c.Def.Kind == CardType.Ally).ToDictionary(c => c, c => c.Damage);
            int before = Identity.Damage;
            AttackPlayer(atk, overkill, false, v.Def.Ko, true, v);
            int dealt = CrewAttackDamageDealt(before, allyBefore);
            // 구간5 재검수 — 공격 자체가 취소됐으면(거미줄 포획 등) 부스트 해결·공격 뒤 반응 없음.
            // 모킹버드(04004)는 피해 방지일 뿐 공격이 진행되므로 여기를 통과한다(2026-12-24 정정).
            if (!LastAttackPlayerMade) { DiscardPendingAttackBoost(v); Ui.Refresh(); return; }
            ResolveBoostEffects(dealt > 0);
            if (GameEnded) return;
            AfterCrewVillainAttacked(v, dealt);
            Ui.Refresh();
        }

        /// <summary>빌런이 암약한 뒤 — 부착물 반응.</summary>
        private void AfterCrewVillainSchemed(int index)
        {
            if (index < 0 || index >= CrewVillains.Count) return;
            Card v = CrewVillains[index];
            if (v == null) return;
            if (v.Attachments.Any(a => a.Def.Code == "07007" && !IsTextBlanked(a)))   // 레커의 명령 (구간9 근사 — 본문 무효 검사)
            {
                Say("레커의 명령: 다른 빌런들의 부가 음모 각각에 위협 1");
                for (int i = 0; i < CrewSchemes.Count; i++)
                    if (i != index) AddCrewThreat(i, 1, "레커의 명령");
            }
        }

        /// <summary>공격으로 실제로 입힌 피해 합계(아이덴티티 + 방어 동료, 격파된 동료는 남은 체력까지).</summary>
        public int CrewAttackDamageDealt(int identityBefore, Dictionary<Card, int> allyBefore)
        {
            int dealt = Identity != null ? Math.Max(0, Identity.Damage - identityBefore) : 0;
            foreach (var kv in allyBefore)
                dealt += Play.Contains(kv.Key)
                    ? Math.Max(0, kv.Key.Damage - kv.Value)
                    : Math.Max(0, kv.Key.MaxHp - kv.Value);
            return dealt;
        }

        /// <summary>빌런이 공격한 뒤 — 강제 반응과 부착물 반응.</summary>
        private void AfterCrewVillainAttacked(Card v, int damage)
        {
            if (v == null || !CrewVillains.Contains(v)) return;
            if ((v.Def.Code == "07017" || v.Def.Code == "07018") && !IsTextBlanked(v))   // 썬더볼 강제 반응 — 피해 여부와 무관 (구간9 근사 — 본문 무효 검사)
            {
                Say("썬더볼: 당신이 조종하는 각 캐릭터에게 피해 1점");
                if (Identity != null && !GameEnded) DealDamage(Identity, 1, false, "썬더볼");
                foreach (Card a in Play.Where(c => c.Def.Kind == CardType.Ally).ToList())
                {
                    if (GameEnded) break;
                    DealDamage(a, 1, false, "썬더볼");
                }
            }
            if (v.Attachments.Any(a => a.Def.Code == "07006" && !IsTextBlanked(a)))   // 구간9 근사 — 본문 무효 검사   // 마법 쇠지렛대
            {
                int least = CrewLeastThreatIndex("마법 쇠지렛대");
                Say("마법 쇠지렛대: 위협이 가장 적은 부가 음모에 위협 1");
                AddCrewThreat(least, 1, "마법 쇠지렛대");
            }
            if (v.Attachments.Any(a => a.Def.Code == "07020" && !IsTextBlanked(a)))   // 구간9 근사 — 본문 무효 검사   // 쇠사슬 추
            {
                Say("쇠사슬 추: 메인 음모에 위협 1");
                PlaceThreat(MainScheme, 1, "쇠사슬 추");
            }
            if (v.Attachments.Any(a => a.Def.Code == "07049" && !IsTextBlanked(a)))   // 구간9 근사 — 본문 무효 검사   // 불도저의 투구
            {
                DiscardTopCards(damage, "불도저의 투구");
            }
            // 방사능 축적(07022)·돌진 속도(07051) — 공격한 뒤 이 카드를 버린다.
            foreach (Card a in v.Attachments.Where(a => (a.Def.Code == "07022" || a.Def.Code == "07051") && !IsTextBlanked(a)).ToList())   // 구간9 근사 — 본문 무효면 공격 뒤 버리지 않음
            {
                v.Attachments.Remove(a);
                a.Host = null;
                Say($"{a.Name}: 공격한 뒤 버립니다.");
                ToEncounterDiscard(a);
            }
        }

        /// <summary>빌런이 격파되었을 때 — 남은 빌런과 활성 카운터를 정리한다.</summary>
        public void CrewVillainDefeated(Card villain)
        {
            int index = CrewVillains.IndexOf(villain);
            if (index < 0) return;
            Say($"{villain.Name} 격파!");
            Ui.Animate(AnimKind.BigBanner, null, villain.Def.Ko + " 격파!");
            Ui.Sound(SoundKind.Win);

            bool wasActive = index == ActiveCrewIndex;
            // 익스트림 — 아래 B가 있으면 부가 음모·조우 덱을 유지한 채 B가 등장한다.
            // A의 장착물·뒷면 부스트는 버리고 A 카드는 게임에서 제거한다.
            Card underB = index < CrewUnderVillains.Count ? CrewUnderVillains[index] : null;
            if (underB != null)
            {
                CrewUnderVillains[index] = null;
                DiscardAttachmentsOf(villain, "격파");
                W5FDiscardFacedownBoosts(villain);
                ResetCard(villain);
                villain.Zone = Zone.Removed;
                if (!RemovedFromGame.Contains(villain)) RemovedFromGame.Add(villain);
                underB.Zone = Zone.Play;
                underB.Damage = 0;
                underB.Status = Status.None;
                CrewVillains[index] = underB;
                if (wasActive) Villain = underB;
                Say($"{underB.Name} 등장! 부가 음모는 그대로 유지됩니다.");
                Ui.Animate(AnimKind.BigBanner, null, underB.Def.Ko + " 등장!");
                Ui.Refresh();
                return;
            }
            if (index < CrewUnderVillains.Count) CrewUnderVillains.RemoveAt(index);
            // 강화 봇 구간 C — 장착물은 진영대로 라우팅한다. 플레이어 장착물(잠복·
            // 에너지 방패 등)을 조우 버린 더미로 보내면 격파된 빌런 덱과 함께
            // 삭제돼 유실된다. 조우 장착물·뒷면 부스트는 격파된 빌런 덱과 함께
            // 게임에서 제거한다(다른 빌런 버린 더미에 섞지 않는다).
            var crewAttachments = new List<Card>();
            if (index < CrewSchemes.Count) crewAttachments.AddRange(CrewSchemes[index].Attachments);
            crewAttachments.AddRange(villain.Attachments);
            crewAttachments.AddRange(villain.FacedownBoosts);
            // v3.11 — 원작(삽입물 p.6): 격파된 빌런의 부가 음모는 **게임에서 제거**된다(버린 더미 아님).
            if (index < CrewSchemes.Count)
            {
                Card scheme = CrewSchemes[index];
                SideSchemes.Remove(scheme);
                DiscardAttachmentsOf(scheme, "격파");
                ResetCard(scheme);
                scheme.Zone = Zone.Removed;
                Say($"{Josa.QEul(scheme.Name)} 게임에서 제거합니다.");
            }
            DiscardAttachmentsOf(villain, "격파");
            W5FDiscardFacedownBoosts(villain);
            foreach (Card a in crewAttachments)
            {
                if (a.Def == null || a.Def.Faction != Faction.Encounter || IsCampaignAllyCard(a.Def))
                    continue;
                EncounterDiscard.Remove(a);
                ResetCard(a);
                a.FaceDown = false;
                a.Zone = Zone.Removed;
                if (!RemovedFromGame.Contains(a)) RemovedFromGame.Add(a);
            }
            CrewVillains.RemoveAt(index);
            CrewSchemes.RemoveAt(index);

            if (CrewVillains.Count == 0)
            {
                Win("렉킹 크루 네 명을 모두 쓰러뜨렸습니다!");
                return;
            }
            // 격파된 빌런의 조우 덱·버린 더미는 게임에서 제거된다. 그 안에 섞인
            // 플레이어 카드(코스믹 존재·닌자 일격 등)도 함께 제거됨을 명시한다 —
            // 표시 없이 목록만 지우면 유실로 보인다.
            var defeatedDeckCards = new List<Card>();
            if (_loadedCrewSet == villain.Def.Set)
            {
                defeatedDeckCards.AddRange(EncounterDeck);
                defeatedDeckCards.AddRange(EncounterDiscard);
                EncounterDeck.Clear();
                EncounterDiscard.Clear();
            }
            else
            {
                if (_crewDecks.TryGetValue(villain.Def.Set, out List<Card> storedDeck))
                    defeatedDeckCards.AddRange(storedDeck);
                if (_crewDiscards.TryGetValue(villain.Def.Set, out List<Card> storedDisc))
                    defeatedDeckCards.AddRange(storedDisc);
            }
            foreach (Card c in defeatedDeckCards)
            {
                bool playerCard = c.Def != null && c.Def.Faction != Faction.Encounter;
                ResetCard(c);
                c.FaceDown = false;
                c.Zone = Zone.Removed;
                if (!RemovedFromGame.Contains(c)) RemovedFromGame.Add(c);
                if (playerCard)
                    Say($"{c.Name}: 격파된 빌런의 조우 덱과 함께 게임에서 제거됩니다.");
            }
            _crewDecks.Remove(villain.Def.Set);
            _crewDiscards.Remove(villain.Def.Set);
            if (_loadedCrewSet == villain.Def.Set) _loadedCrewSet = "";
            if (wasActive)
            {
                // v3.11 — 활성 빌런이 격파되면 활성 카운터는 **부가 음모 위협이 가장 많은 빌런**에게 간다.
                V311CrewActiveToMostThreat("활성 빌런 격파");
            }
            else
            {
                if (ActiveCrewIndex >= CrewVillains.Count) ActiveCrewIndex = 0;
                if (index < ActiveCrewIndex) ActiveCrewIndex--;
                SetActiveCrew(ActiveCrewIndex, "빌런 격파");
            }
            if (string.IsNullOrEmpty(_loadedCrewSet)) SwapCrewDeck(Villain.Def.Set);
            Say($"남은 빌런 {CrewVillains.Count}명 · 활성 카운터: {Villain.Name}");
            Ui.Refresh();
        }

        /// <summary>플레이어가 빌런을 공격할 때의 제한 — 도발(파일드라이버)이 붙어 있으면 다른 빌런을 칠 수 없다.</summary>
        public bool CrewAttackBlocked(Card target, bool silent = false)
        {
            if (target == null) return false;
            // 도발(07035)·팀을 위한 희생(27106) 모두 "다른 빌런"만 막는다 —
            // 하수인 공격은 제한이 없다(2026-12-22 제보: 하수인도 못 때림).
            if (!CrewVillains.Contains(target)) return false;
            if (IsSinisterSix)
            {
                // 팀을 위한 희생(27106) — 이 카드가 붙지 않은 빌런은 공격할 수 없다.
                Card host6 = CrewVillains.FirstOrDefault(v => v.Attachments.Any(a => a.Def.Code == "27106" && !IsTextBlanked(a)));   // 구간9 근사 — 본문 무효 검사
                if (host6 != null && host6 != target)
                {
                    if (!silent) Say($"팀을 위한 희생: {host6.Name} 외의 빌런은 공격할 수 없습니다.");
                    return true;
                }
                return false;
            }
            if (!IsWreckingCrew) return false;
            // 도발은 빌런의 장착물로 붙어 있다(플레이어 Play 영역이 아니다).
            Card host = CrewVillains.FirstOrDefault(v => v.Attachments.Any(a => a.Def.Code == "07035" && !IsTextBlanked(a)));   // 구간9 근사 — 본문 무효면 공격 제한 없음
            if (host != null && host != target)
            {
                if (!silent) Say("도발: 파일드라이버 외의 빌런은 공격할 수 없습니다.");
                return true;
            }
            return false;
        }

        /// <summary>
        /// 도발(07035) 반응 — "After your hero attacks Piledriver, spend [physical]
        /// [physical] resources → discard this card." 히어로 기본 공격·공격 이벤트 뒤
        /// (OfferWave1BAfterHeroAttack)에서 공용 반응 큐(OptionalResponse)로 제시한다.
        /// 붙은 도발이 여러 장이면 장마다 따로 발동할 수 있다. 버리면 +3 체력도 함께
        /// 사라진다(DiscardFromPlay의 07035 처리 — 남은 체력이 0 이하가 되면 격파).
        /// </summary>
        /// <returns>도발이 붙은 파일드라이버를 공격해 반응을 제시했으면 true.</returns>
        public bool OfferCrewTauntsResponse(List<Card> attackedEnemies)
        {
            if (!IsWreckingCrew || GameEnded || attackedEnemies == null) return false;
            if (Active != null && Active.Defeated) return false;
            Card host = CrewVillains.FirstOrDefault(v => attackedEnemies.Contains(v) &&
                v.Attachments.Any(a => a.Def.Code == "07035" && !IsTextBlanked(a)));   // 구간9 근사 — 본문 무효 검사
            if (host == null) return false;
            var queue = new TriggerQueue();
            foreach (Card taunt in host.Attachments.Where(a => a.Def.Code == "07035" && !IsTextBlanked(a)).ToList())
            {
                Card t = taunt;
                Card h = host;
                queue.Enqueue(TriggeredAbility.OptionalResponse("도발", "히어로가 파일드라이버를 공격한 뒤",
                    () =>
                    {
                        if (GameEnded || !CrewVillains.Contains(h) || !h.Attachments.Contains(t)) return true;
                        var phys = BuildPaymentOptions(null)
                            .Where(o => o.Type == "physical" || o.Type == "wild").ToList();
                        if (phys.Sum(o => Math.Max(1, o.Value)) < 2) return true;
                        var p = new ChoicePrompt
                        {
                            Title = "도발",
                            Message = "파일드라이버를 공격했습니다. [physical] 자원 2개를 소비해 도발을 버릴까요?",
                            PreviewCode = "07035",
                            CancelLabel = "넘어간다"
                        };
                        p.Add("사용한다 — 도발을 버린다", t, t.Name);
                        if (Choose(p) != 0) return true;
                        var req = new PaymentRequest
                        {
                            Title = "도발",
                            Message = "[physical] 자원 2개를 소비합니다.",
                            Card = t.Def,
                            Cost = 2,
                            RequireMix = "pp",
                            CancelLabel = "취소"
                        };
                        req.Options.AddRange(BuildPaymentOptions(null));
                        PaymentResult pay = Ui.Pay(req);
                        if (pay == null || pay.Cancelled || !PaymentMeets(req, pay)) return true;
                        ApplyPayment(pay, 2);
                        Say("도발: [physical] 자원 2개를 소비해 이 카드를 버립니다.");
                        DiscardFromPlay(t, "도발");
                        Ui.Refresh();
                        return true;
                    }));
            }
            ResolveTriggerQueue(queue);
            return true;
        }

        // ────────────────────────────────────────── 장착 · 하수인 · 배반

        /// <summary>렉킹 크루 장착 카드의 부착 대상 — 처리했으면 true.</summary>
        public bool AttachWreckingCrew(Card c)
        {
            if (c == null) return false;
            string set = c.Def.Set;
            Card villain = CrewVillains.FirstOrDefault(v => v.Def.Set == set);
            switch (c.Def.Code)
            {
                case "07005":
                case "07021":
                case "07036":
                case "07050":   // 인질 — 활성 빌런의 부가 음모
                {
                    Card scheme = CrewSchemes.Count > ActiveCrewIndex ? CrewSchemes[ActiveCrewIndex] : null;
                    if (scheme == null) { ToEncounterDiscard(c); Surge(c.Name); return true; }
                    c.Zone = Zone.Play;
                    c.Host = scheme;
                    scheme.Attachments.Add(c);
                    Say($"인질을 '{scheme.Name}'에 장착합니다. (저지로 위협을 제거할 수 없습니다)");
                    Ui.Animate(AnimKind.Attach, scheme.Uid, c.Def.Code);
                    return true;
                }
                case "07006":
                case "07007":
                case "07020":
                case "07022":
                case "07035":
                case "07049":
                case "07051":   // 빌런에게 장착
                {
                    if (villain == null) { ToEncounterDiscard(c); Surge(c.Name); return true; }
                    c.Zone = Zone.Play;
                    c.Host = villain;
                    villain.Attachments.Add(c);
                    // 잔존 근사 11 — 07035 +3은 MaxHp 게터 동적 보정
                    Say($"{Josa.Eul(c.Name)} {villain.Name}에게 장착합니다." + (c.Def.Atk > 0 ? $" (공격 +{c.Def.Atk})" : ""));
                    Ui.Animate(AnimKind.Attach, villain.Uid, c.Def.Code);
                    Ui.Refresh();
                    return true;
                }
            }
            return false;
        }

        public void OnCrewMinionDefeated(Card minion)
        {
            // 탈옥수·타락한 교도관은 특별한 격파 효과가 없다
        }

        /// <summary>렉킹 크루 배반 카드 — 처리했으면 true.</summary>
        /// <summary>v2.0 P5 — 버디 시스템처럼 '조우 카드를 한 장 더 공개'하는 효과의 재귀 깊이.
        /// 조우 덱이 비어 버리면 다시 섮어서 끝없이 돌 수 있으므로 상한을 둔다(스모크 시드 5에서 발견).
        /// v2.5 — 카드 핸들러(`CrewTreachery_07010`)가 읽고 쓰므로 프로퍼티로 연다.</summary>
        internal int _crewRevealDepth;

        /// <summary>버디 시스템 재귀 깊이(카드 핸들러용 공개 접근자).</summary>
        public int CrewRevealDepth { get { return _crewRevealDepth; } set { _crewRevealDepth = value; } }        public bool ResolveCrewTreachery(Card c)
        {
            // v2.5 — 본문은 카드 핸들러(`Cards/Handlers/WreckingCrewHandlers.cs`, Pack = "crew")로 옮겼다.
            return Cards.CardSystem.TryTreachery(this, c, "crew");
        }

        /// <summary>지정 빌런이 암약한다(활성 여부와 무관). 실제로 놓인 위협량을 돌려준다.</summary>
        public int CrewSchemeOnly(int index, string source, int schBonus = 0)
        {
            if (index < 0 || index >= CrewVillains.Count) return 0;
            Card v = CrewVillains[index];
            if (v.Confused)
            {
                v.Status &= ~Status.Confused;
                Say($"{Josa.Iga(v.Name)} 혼란 상태라 암약하지 못합니다.");
                Ui.Animate(AnimKind.Status, v.Uid, "혼란!");
                Ui.Refresh();
                Ui.Pause(320);
                return 0;
            }
            int placed = 0;
            WithCrewDeck(index, () =>
            {
                int icons = DrawBoostCards(1, v.Def.Ko + " 암약(" + source + ")", BoostKind.Scheme, CrewSch(v) + schBonus);
                // RRG v1.8 p.39 암약 2단계 — ★부스트를 위협 배치 전에 해결한다.
                ResolveBoostEffectsPreDamage();
                placed = CrewSch(v) + schBonus + icons;
                placed = OfferEmergencyInterrupt(placed, v.Def.Ko);   // 비상사태 — 카드 효과 암약도 제안한다
                // 구간9 재검수 — 빌런 본문이 무효면 암약 위협은 메인 음모로 간다.
                if (IsTextBlanked(v))
                {
                    Say($"{source}: {v.Name} 암약 → 본문 무효라 메인 음모에 위협 {placed}");
                    PlaceThreat(MainScheme, placed, source, activationThreat: true, sourceCharacter: v);
                    placed = LastPlacedThreatAmount;
                }
                else
                {
                    Say($"{source}: {v.Name} 암약 → 자신의 부가 음모에 위협 {placed}");
                    // 구간9 근사 — 위협 방지 난입으로 줄거나 사라진 양은 세지 않는다.
                    // 실제로 놓인 양을 돌려줘야 황소 돌진(07055)이 그만큼만 버린다.
                    AddCrewThreat(index, placed, source, out int actuallyPlaced);
                    placed = actuallyPlaced;
                }
                ResolveBoostEffects(false);
            });
            if (!GameEnded) AfterCrewVillainSchemed(index);
            return placed;
        }

        /// <summary>지정 빌런이 당신을 공격한다(활성 여부와 무관). 실제로 입힌 피해량을 돌려준다.
        /// noBoost면 부스트 카드 없이 공격한다(탈옥수 ★부스트의 후속 공격).</summary>
        public int CrewAttackFrom(int index, string source, int atkBonus = 0, bool noBoost = false)
        {
            return CrewAttackFrom(index, source, atkBonus, noBoost, out _);
        }

        // 전수조사 구간9 — 중첩 공격(탈옥수 ★부스트 후속 공격)이 바깥 공격의
        // 방어 여부 판정을 덮지 않게 깊이를 센다.
        private int _crewAttackDepth;

        /// <summary>CrewAttackFrom + 이번 공격 자체가 방어되지 않았는지(out).
        /// 부스트 후처리에서 일어나는 후속 공격이나 이전 공격의 잔존 값에
        /// 흔들리지 않게 공격 직후 값을 캡처해 돌려준다(번개 폭발 07030).</summary>
        public int CrewAttackFrom(int index, string source, int atkBonus, bool noBoost, out bool undefended)
        {
            undefended = false;
            if (index < 0 || index >= CrewVillains.Count) return 0;
            if (Form != Form.Hero) { Say($"{source}: 히어로 형태가 아니어서 공격이 일어나지 않습니다."); return 0; }
            Card v = CrewVillains[index];
            if (v.Stunned)
            {
                v.Status &= ~Status.Stunned;
                Say($"{Josa.Iga(v.Name)} 기절 상태라 공격하지 못합니다.");
                Ui.Animate(AnimKind.Status, v.Uid, "기절!");
                Ui.Refresh();
                Ui.Pause(320);
                return 0;
            }
            bool overkill = v.Def.Set == "bulldozer" && !IsTextBlanked(v);   // 구간9 근사 — 본문 무효 검사
            Say($"{source}: {Josa.Iga(v.Name)} 당신을 공격합니다.");
            int dealt = 0;
            bool capturedUndefended = false;
            bool nested = _crewAttackDepth > 0;
            bool prevUndefended = LastAttackUndefended;
            _crewAttackDepth++;
            try
            {
                WithCrewDeck(index, () =>
                {
                    // 결정1(2026-12-25) — noBoost(탈옥수 후속 공격 등)는 새로 주는
                    //   부스트만 막는다. 이미 쌓인 뒷면 부스트는 이번 공격에서
                    //   공개되므로 0장으로 지연 공개를 등록하고, 뒷면이 있었으면
                    //   ★ 해결·정리도 정상 경로로 한다.
                    bool hadFacedownBoost = W5FHasFacedownBoost(v);
                    {
                        Card crewVillain = v;
                        int bonusDeferred = atkBonus;
                        int boostN = noBoost ? 0 : 1;
                        DeferAttackBoost(v, boostN, () => DrawBoostCards(boostN, crewVillain.Def.Ko + " 공격(" + source + ")", BoostKind.Attack, CrewAtk(crewVillain) + bonusDeferred,
                            noBoost ? crewVillain : null, boostForbidden: noBoost), noBoost);   // 구간5B — 뒷면 부스트는 공격한 빌런 것
                    }
                    var allyBefore = Play.Where(c => c.Def.Kind == CardType.Ally).ToDictionary(c => c, c => c.Damage);
                    int before = Identity.Damage;
                    // 취소(거미줄 포획 등)로 공격이 없으면 false로 남는다.
                    // 모킹버드(04004)는 피해 방지라 공격·방어 판정은 정상 진행된다.
                    LastAttackUndefended = false;
                    AttackPlayer(CrewAtk(v) + atkBonus, overkill, false, source, true, v);
                    capturedUndefended = LastAttackUndefended;
                    dealt = CrewAttackDamageDealt(before, allyBefore);
                    // 공격이 취소됐으면 뒷면 부스트는 공개되지 않은 채 남고,
                    // 바깥 활성화의 부스트를 여기서 해결하면 안 된다.
                    if (!noBoost || (hadFacedownBoost && LastAttackPlayerMade)) ResolveBoostEffects(dealt > 0);
                });
                if (!GameEnded) AfterCrewVillainAttacked(v, dealt);
            }
            finally
            {
                _crewAttackDepth--;
                undefended = capturedUndefended;
                // 중첩 공격이면 바깥 공격의 판정으로 되돌리고, 최상위면 이번 공격 값을 남긴다.
                LastAttackUndefended = nested ? prevUndefended : capturedUndefended;
            }
            return dealt;
        }

        /// <summary>렉킹 크루 부스트 카드 — 처리했으면 true.</summary>
        public bool ResolveCrewBoost(Card boost, bool attackDealtDamage)
        {
            // v2.5 — 본문은 카드 핸들러(`Cards/Handlers/WreckingCrewHandlers.cs`, Pack = "crew")로 옮겼다.
            return Cards.CardSystem.TryBoost(this, boost, attackDealtDamage, "crew");
        }

    }
}
