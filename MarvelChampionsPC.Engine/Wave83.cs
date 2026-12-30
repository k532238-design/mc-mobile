using System;
using System.Collections.Generic;
using System.Linq;

namespace MarvelChampionsPC.Engine
{
    /// <summary>
    /// v3.16.10 (Wave 8-3) — 에이지 오브 아포칼립스 시나리오 5종의 카드 밖 규칙.
    ///  · 우누스: 유전자 풀 위협 눈금(보복·확고·증폭, 인피니트 병사 성장)
    ///  · 아포칼립스의 네 기사: 빌런 4명을 한 줄로 세우고 활성 카운터를 옮긴다 · 동시 격파 조건
    ///  · 아포칼립스: 메인 음모 완료로 빌런 단계가 오르고, '더는 자격이 없는'이 붙어야 격파된다
    ///  · 다크 비스트: 배경 3종을 따로 빼 두었다가 빌런 공개 때 무작위로 꺼낸다
    ///  · 엔 사바 누르: 아포칼립스 3형태(바이오모프·사이버패스·자이언트) × 3단계
    ///  · 스탠다드 III: 과거의 추격(추격 카운터 → 네메시스 소환)
    /// 원작 룰북(MC45en Age of Apocalypse) 3~20쪽과 RRG 1.8 을 그대로 옮겼다.
    /// </summary>
    public sealed partial class Game
    {
        // ══════════════════════════════════════════════════════ 판정

        public bool IsW83Box => Scenario != null && Scenario.Pack == "aoa";
        public string W83Key => Scenario != null ? Scenario.Key : "";
        public bool IsUnusScenario => IsW83Box && W83Key == "unus";
        public bool IsFourHorsemen => IsW83Box && W83Key == "four_horsemen";
        public bool IsApocalypseScenario => IsW83Box && W83Key == "apocalypse";
        public bool IsDarkBeastScenario => IsW83Box && W83Key == "dark_beast";
        public bool IsEnSabahNur => IsW83Box && W83Key == "en_sabah_nur";
        /// <summary>빌런 4명을 동시에 두는 시나리오(아포칼립스의 네 기사) — 크루 목록을 쓰지만 부가 음모는 없다.</summary>
        public bool IsW83MultiVillain => IsFourHorsemen;

        public Card W83Find(string code) =>
            AllPlay.FirstOrDefault(c => c != null && c.Def != null && c.Def.Code == code);
        public Card W83FindSide(string code) =>
            SideSchemes.FirstOrDefault(c => c != null && c.Def != null && c.Def.Code == code);
        public Card W83FindMinion(string code) =>
            Minions.FirstOrDefault(c => c != null && c.Def != null && c.Def.Code == code);
        public bool W83HasTrait(Card c, string trait) => c != null && c.Def != null && HasTrait(c, trait);

        /// <summary>이번 판에 별도로 빼 둔 카드(환경·프렐레이트·캠페인 동료).</summary>
        public Card W83FindSetAside(string code, PlayerState owner = null) =>
            SetAside.FirstOrDefault(c => c != null && c.Def != null && c.Def.Code == code &&
                                         (owner == null || c.Owner == owner || c.Owner == null));

        // ══════════════════════════════════════════════════════ 셋업 진입

        private void RunW83ScenarioSetup()
        {
            // 이전 판의 임무 지역·로그 초기화(같은 Game 인스턴스 재사용 대비).
            W83ResetMissionState();
            foreach (PlayerState p in Players)
                if (p != null) p.W83IdentityBlank = false;
            if (!IsW83Box)
            {
                // 시나리오 구성 전수조사 구간8(구간9 넘김) — AoA 모듈러를 일반
                // 시나리오에 넣어도 Setup 카드(유전자 풀·배경 환경·고대 의식)는
                // 조우 덱에 섞지 않고 셋업으로 플레이에 놓는다.
                W83GeneralModuleSetup();
                Ui.Refresh();
                return;
            }
            // 스탠다드 III — 표준 세트를 대신한다(과거의 추격은 항상 셋업으로 플레이에).
            W83SetupStandardIII();
            switch (W83Key)
            {
                case "unus": W83SetupUnus(); break;
                case "four_horsemen": W83SetupFourHorsemen(); break;
                case "apocalypse": W83SetupApocalypse(); break;
                case "dark_beast": W83SetupDarkBeast(); break;
                case "en_sabah_nur": W83SetupEnSabahNur(); break;
            }
            // 전용 셋업이 다루지 않은 Setup 카드(선택 모듈러로 들어온 경우)를 마저 놓는다.
            // 다크 비스트의 배경 환경은 따로 빼 둔 상태라 덱에 없어 건드리지 않는다.
            W83GeneralModuleSetup();
            W83CampaignSetup();
            Ui.Refresh();
        }

        private void W83ShuffleCodes(List<string> list)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = Rng.Next(i + 1);
                string t = list[i]; list[i] = list[j]; list[j] = t;
            }
        }

        // ─────────────────────────────────────────── 스탠다드 III

        /// <summary>스탠다드 III(45075a 과거의 추격)를 셋업으로 플레이에 놓는다.</summary>
        private void W83SetupStandardIII()
        {
            if (Scenario == null || !Scenario.Standard3) return;
            Card env = EncounterDeck.FirstOrDefault(c => c.Def != null && c.Def.Code == "45075a");
            if (env == null) env = NewCard("45075a");
            EncounterDeck.Remove(env);
            env.Counters = 0;
            PutEnvironment(env);
            Say("스탠다드 III: '과거의 추격'이 플레이에 있습니다. (영속 · 추격 카운터 0)");
        }

        public Card W83PursuitEnv => W83Find("45075a") ?? W83Find("45075b");

        /// <summary>지금 플레이어의 네메시스 하수인이 플레이에 있는가.</summary>
        public Card W83NemesisMinionInPlay(PlayerState p)
        {
            if (p == null || p.HeroDeck == null || string.IsNullOrEmpty(p.HeroDeck.NemesisMinion)) return null;
            return Minions.FirstOrDefault(m => m != null && m.Def != null &&
                m.Def.Code == p.HeroDeck.NemesisMinion && m.Damage < m.MaxHp);
        }

        /// <summary>
        /// 추격 카운터를 놓고 강제 반응을 본다(45075a).
        /// 카운터가 플레이어 수보다 3 이상 많으면 카운터를 모두 제거하고 →
        /// 내 네메시스 하수인이 플레이에 있으면 그가 나에게 활성화하고,
        /// 없으면 이 카드를 뒤집는다(뒷면 효과 뒤 앞면으로 돌아온다).
        /// </summary>
        // 구간44 A6 — 45076·45078·45079 ★부스트는 "After this activation
        // resolves"라 부스트 해결 시점이 아니라 활성화가 다 끝난 뒤에 카운터를
        // 놓는다. 임계치에 닿아 네메시스가 활성화하는 일이 진행 중인 활성화의
        // 강제 반응보다 앞서 끼어들지 않게 대기열에 쌓아 활성화 종료 훅에서 푼다.
        private readonly List<(string Source, PlayerState Target)> _w83PendingPursuitBoosts =
            new List<(string, PlayerState)>();

        public void W83QueuePursuitBoost(string source)
        {
            _w83PendingPursuitBoosts.Add((source, Active));
            Say($"{source}: 이번 활성화가 해결된 뒤 추격 카운터 1개를 놓습니다.");
        }

        public void W83FlushPendingPursuitBoosts()
        {
            while (_w83PendingPursuitBoosts.Count > 0 && !GameEnded)
            {
                var pending = _w83PendingPursuitBoosts.ToList();
                _w83PendingPursuitBoosts.Clear();
                foreach (var (source, target) in pending)
                {
                    if (GameEnded) return;
                    if (target != null && Players.Contains(target) && !target.Defeated)
                    { using (As(target)) W83AddPursuitCounter(1, source); }
                    else W83AddPursuitCounter(1, source);
                }
            }
        }

        public void W83AddPursuitCounter(int n, string source)
        {
            if (Scenario == null || !Scenario.Standard3) return;
            Card env = W83PursuitEnv;
            if (env == null || n <= 0 || IsTextBlanked(env)) return;
            if (env.Def.Code != "45075a") return;
            env.Counters += n;
            Say($"과거의 추격: 추격 카운터 +{n} (총 {env.Counters}, 기준 {PlayerCount + 3}) — {source}");
            if (env.Counters < PlayerCount + 3) { Ui.Refresh(); return; }
            env.Counters = 0;
            PlayerState target = Active;
            Card inPlay = W83NemesisMinionInPlay(target);
            if (inPlay != null)
            {
                Say($"과거의 추격: 카운터를 모두 제거합니다. 네메시스 하수인 {Josa.QIga(inPlay.Name)} {target.Label}에게 활성화합니다.");
                using (As(target)) MinionActivation(inPlay);
                Ui.Refresh();
                return;
            }
            Say("과거의 추격: 카운터를 모두 제거하고 뒤집습니다.");
            env.Def = CardDatabase.Get("45075b");
            Ui.Refresh();
            W83NemesisArrives(target);
            if (!GameEnded && env.Def != null && env.Def.Code == "45075b")
            {
                env.Def = CardDatabase.Get("45075a");
                env.Counters = 0;
                Say("과거의 추격: 앞면으로 돌아갑니다.");
            }
            Ui.Refresh();
        }

        /// <summary>
        /// 뒷면(45075b) 강제 반응 — 내 네메시스 하수인을 찾아 공개하고,
        /// 따로 빼 둔 영역에서 내 네메시스 부가 음모를 찾아 공개한 뒤,
        /// 남은 내 네메시스 세트를 조우 덱에 섞는다. (2인: 상대 세트는 건드리지 않는다)
        /// </summary>
        private void W83NemesisArrives(PlayerState target)
        {
            if (target == null || target.HeroDeck == null) return;
            List<string> ownSet = CardDatabase.NemesisSet(target.HeroDeck.Key);
            if (ownSet.Count == 0) { Say("과거의 추격: 네메시스 세트가 없습니다."); return; }
            var quota = new Dictionary<string, int>();
            foreach (string code in ownSet) quota[code] = quota.TryGetValue(code, out int q) ? q + 1 : 1;
            Card heldMinion = null;
            // 1) 네메시스 하수인 찾아 공개 — 구간44 P4: "find"는 있을 수 있는
            // 모든 영역을 뒤진다(RRG FIND·AoA 룰북 "Find"). 따로 빼 둔 영역만이
            // 아니라 조우 덱·조우 버린 더미까지 본다(뒷면 지급 카드는 보지 않는다).
            // 부가 음모는 원문이 "Search the set-aside area"라 아래처럼 그 범위만 본다.
            string minionCode = target.HeroDeck.NemesisMinion;
            if (!string.IsNullOrEmpty(minionCode))
            {
                Card minion = SetAside.FirstOrDefault(c => c.Def != null && c.Def.Code == minionCode)
                              ?? EncounterDeck.FirstOrDefault(c => c.Def != null && c.Def.Code == minionCode)
                              ?? EncounterDiscard.FirstOrDefault(c => c.Def != null && c.Def.Code == minionCode);
                if (minion != null)
                {
                    bool sameTitle = Enemies.Any(e => e != null && e.Def != null &&
                        string.Equals(e.Def.En, minion.Def.En, StringComparison.OrdinalIgnoreCase));
                    if (sameTitle)
                    {
                        heldMinion = minion;
                        Say($"과거의 추격: 같은 이름의 적이 플레이에 있어 네메시스 하수인 {Josa.QEun(minion.Name)} 있던 영역에 남습니다.");
                    }
                    else
                    {
                        bool fromSetAside = SetAside.Remove(minion);
                        bool fromDeck = EncounterDeck.Remove(minion);
                        EncounterDiscard.Remove(minion);
                        if (fromDeck) Shuffle(EncounterDeck);   // 덱을 뒤졌으니 다시 섞는다
                        if (fromSetAside && quota.TryGetValue(minionCode, out int qm)) quota[minionCode] = qm - 1;
                        Say($"과거의 추격: 네메시스 하수인 {Josa.QEul(minion.Name)} 찾아 공개합니다.");
                        using (As(target)) ResolveEncounter(minion);
                        if (GameEnded) return;
                    }
                }
            }
            // 2) 따로 빼 둔 네메시스 부가 음모 찾아 공개
            string schemeCode = target.HeroDeck.NemesisScheme;
            if (!string.IsNullOrEmpty(schemeCode))
            {
                Card side = SetAside.FirstOrDefault(c => c.Def != null && c.Def.Code == schemeCode);
                if (side != null)
                {
                    SetAside.Remove(side);
                    if (quota.TryGetValue(schemeCode, out int qs)) quota[schemeCode] = qs - 1;
                    Say($"과거의 추격: 네메시스 부가 음모 {Josa.QEul(side.Name)} 찾아 공개합니다.");
                    using (As(target)) ResolveEncounter(side);
                    if (GameEnded) return;
                }
            }
            // 3) 남은 내 네메시스 세트를 조우 덱에 섞는다.
            int shuffled = 0;
            foreach (Card rest in SetAside.ToList())
            {
                if (ReferenceEquals(rest, heldMinion)) continue;
                if (rest.Def == null) continue;
                if (!quota.TryGetValue(rest.Def.Code, out int left) || left <= 0) continue;
                quota[rest.Def.Code] = left - 1;
                SetAside.Remove(rest);
                rest.Zone = Zone.EncounterDeck;
                EncounterDeck.Add(rest);
                shuffled++;
            }
            if (shuffled > 0)
            {
                Shuffle(EncounterDeck);
                Say($"과거의 추격: 남은 네메시스 카드 {shuffled}장을 조우 덱에 섞습니다.");
            }
        }

        // ══════════════════════════════════════════════════════ 1. 우누스

        public Card GenePool => W83FindSide("45071");
        public int GenePoolThreat => GenePool != null ? GenePool.Threat : 0;

        public void W83PlaceGenePoolThreat(int n, string source)
        {
            Card gp = GenePool;
            if (gp == null || n <= 0) return;
            // 결정(2026-12-25) — 영속 부가 음모 위협도 게임 도중 놓이면 큰 힘에는 큰
            // 책임이 따른다(30015) 등 위협 배치 난입 창을 연다(PlaceThreat 경유).
            // 셋업 시작 위협(W83SetupGenePool)은 이 경로를 타지 않아 대상이 아니다.
            PlaceThreat(gp, n, source);
            W83RefreshInfinites();
            Ui.Refresh();
        }

        /// <summary>
        /// 시나리오 구성 전수조사 구간8 — AoA 모듈러의 Setup 카드를 일반 셋업으로
        /// 플레이에 놓는다. 유전자 풀(45071, 인피니트)·배경 환경(45127 세비지 랜드·
        /// 45133 제노샤·45139 달의 푸른 지대)·고대 의식(45163, 아카바 일족)은
        /// Setup 키워드라 조우 덱에 섞인 채 시작하면 안 된다. 전용 셋업(우누스·
        /// 아포칼립스의 유전자 풀, 다크 비스트의 배경 환경, 엔 사바 누르의 고대
        /// 의식)이 이미 처리한 카드는 덱에 없으므로 여기서 다시 만들지 않는다.
        /// </summary>
        private void W83GeneralModuleSetup()
        {
            // 시나리오 셋업의 덱 탐색(클로 등)으로 Setup 카드가 먼저 버려졌을 수
            // 있어 조우 덱·버린 더미 양쪽에서 찾는다.
            Card FindSetupCard(string code)
            {
                Card c = EncounterDeck.FirstOrDefault(x => x.Def != null && x.Def.Code == code)
                      ?? EncounterDiscard.FirstOrDefault(x => x.Def != null && x.Def.Code == code);
                if (c != null) { EncounterDeck.Remove(c); EncounterDiscard.Remove(c); }
                return c;
            }
            Card gp = FindSetupCard("45071");
            if (gp != null)
            {
                EncounterDeck.Insert(0, gp);   // W83SetupGenePool이 덱에서 꺼내는 경로 재사용
                W83SetupGenePool(Setup != null && Setup.Difficulty == Difficulty.Expert ? 2 : 1);
            }
            foreach (string code in new[] { "45127", "45133", "45139" })
            {
                Card env = FindSetupCard(code);
                if (env == null) continue;
                PutEnvironment(env);
                Say($"셋업: '{env.Name}' 환경이 플레이에 있습니다. (배경)");
            }
            Card ritual = FindSetupCard("45163");
            if (ritual != null)
            {
                ritual.Threat = ritual.Def.BaseThreat;   // 시작 위협 5 고정(구간8 판단)
                ritual.Zone = Zone.Play;
                SideSchemes.Add(ritual);
                Say($"셋업: '고대 의식' 부가 음모 (위협 {ritual.Threat}, 영속)");
            }
        }

        /// <summary>유전자 풀(45071) — 영속·셋업. 인피니트 세트를 쓰는 시나리오는 항상 플레이에 놓는다.</summary>
        public Card W83SetupGenePool(int extra)
        {
            // 이미 플레이에 있으면 다시 만들지 않는다(일반 셋업과 전용 셋업 중복 방지).
            Card existing = GenePool;
            if (existing != null) return existing;
            Card gp = EncounterDeck.FirstOrDefault(c => c.Def != null && c.Def.Code == "45071");
            if (gp == null) gp = NewCard("45071");
            EncounterDeck.Remove(gp);
            gp.Threat = Math.Max(0, gp.Def.BaseThreat) + Math.Max(0, extra);
            SideSchemes.Add(gp);
            gp.Zone = Zone.Play;
            Say($"셋업: '유전자 풀' 부가 음모 (위협 {gp.Threat}, 영속)");
            return gp;
        }

        private void W83SetupUnus()
        {
            // 룰북 '모듈러 난이도' 권고 — 셋업 때 유전자 풀(45071, 인쇄 시작 위협 4 고정)에
            // 표준 1·전문가 2의 추가 위협을 놓는다(선택 규칙이라 권고값을 채택).
            W83SetupGenePool(Setup.Difficulty == Difficulty.Expert ? 2 : 1);
            if (Setup.Difficulty == Difficulty.Expert)
            {
                // "각 플레이어에게 뒷면 조우 카드 1장"은 조우 덱 맨 위에서 주는 것이지
                // 특정 카드(45072 사냥당함)를 새로 만들어 주는 것이 아니다.
                foreach (PlayerState p in PlayersInPlayerOrder())
                {
                    if (p.Defeated) continue;
                    Wave3GiveFacedownEncounter(p, "우누스 셋업 (전문가)");
                }
            }
            W83RefreshInfinites();
            Ui.Refresh();
        }

        /// <summary>인피니트 병사(45069)에게 지금 적용 중인 유전자 풀 체력 보정(+3) 추적.</summary>
        private readonly Dictionary<Card, int> _w83InfiniteHpBonus = new Dictionary<Card, int>();

        /// <summary>
        /// 유전자 풀 위협 이정표(3·6·9) — 인피니트 병사(45069)의 체력 +3 반영.
        /// 웨이브8 검수 A — 전에는 MaxHp를 인쇄값+3으로 덮어써 유전자 실험(45066)의
        /// 체력 +2 등 다른 보정이 사라졌고, 위협이 9 아래로 내려가 피해가 최대 체력을
        /// 넘어도 격파되지 않았다. 적용 중이던 보정과의 차이만 더하고 뺀다.
        /// </summary>
        public void W83RefreshInfinites()
        {
            int t = GenePoolThreat;
            var lethal = new List<Card>();
            foreach (Card m in Minions.Where(m => m.Def != null && m.Def.Code == "45069").ToList())
            {
                int want = t >= 9 && !IsTextBlanked(m) ? 3 : 0;
                int applied;
                if (!_w83InfiniteHpBonus.TryGetValue(m, out applied)) applied = 0;
                if (want != applied)
                {
                    m.MaxHpBase += want - applied;
                    _w83InfiniteHpBonus[m] = want;
                }
                if (m.MaxHp > 0 && m.Damage >= m.MaxHp) lethal.Add(m);
            }
            foreach (Card m in lethal)
            {
                if (GameEnded) break;
                if (!Minions.Contains(m)) continue;
                Say($"{m.Name}의 최대 체력이 내려가 격파됩니다. (피해 {m.Damage}/{m.MaxHp})");
                WithMaxHpDefeatCredit(() => DefeatMinion(m));   // 결정(2026-12-26) 격파자는 플레이어
            }
        }

        /// <summary>인피니트 병사(45069)가 플레이에 들어올 때 — 이미 쌓인 유전자 풀 눈금을 적용한다.</summary>
        public void W83InfiniteSoldierEntered(Card m)
        {
            if (m == null) return;
            _w83InfiniteHpBonus[m] = 0;   // 재등장 시 PutMinion이 기본 체력을 되돌린 상태다
            W83RefreshInfinites();
        }

        /// <summary>
        /// 동적 신속 — 45069 인피니트 병사(유전자 풀 위협 3 이상)와
        /// 45137 탈출한 뮤턴트(장착한 플레이어와 교전하는 [[제노샤]] 하수인).
        /// </summary>
        public bool W83HasQuickstrike(Card m)
        {
            if (m == null || m.Def == null || IsTextBlanked(m)) return false;
            if (m.Def.Code == "45069") return GenePoolThreat >= 3;
            if (HasTrait(m, "Genosha") && m.EngagedWith != null && m.EngagedWith.Identity != null)
                return m.EngagedWith.Identity.Attachments.Any(a => a.Def != null && a.Def.Code == "45137" && !IsTextBlanked(a));
            return false;
        }

        /// <summary>45069 인피니트 병사 — 유전자 풀 위협 6 이상이면 쇄도를 얻는다.</summary>
        public bool W83InfiniteSoldierSurge(Card m)
        {
            return m != null && m.Def != null && m.Def.Code == "45069" &&
                   GenePoolThreat >= 6 && !IsTextBlanked(m);
        }

        public int W83UnusRetaliateBonus(Card c)
        {
            if (!IsUnusScenario || c == null || c.Def == null || IsTextBlanked(c)) return 0;
            if (c.Def.Kind == CardType.Villain && GenePoolThreat >= 3) return 1;
            return 0;
        }

        public bool W83UnusStalwart(Card c)
        {
            return IsUnusScenario && c != null && c.Def != null && c.Def.Kind == CardType.Villain &&
                   GenePoolThreat >= 6 && !IsTextBlanked(c);
        }

        public int W83UnusAmplify(Card c)
        {
            return IsUnusScenario && c != null && c.Def != null && c.Def.Kind == CardType.Villain &&
                   GenePoolThreat >= 9 && !IsTextBlanked(c) ? 1 : 0;
        }

        // ══════════════════════════════════════════════════════ 2. 아포칼립스의 네 기사

        public Card W83ActiveHorseman =>
            CrewVillains.Count > 0 && ActiveCrewIndex >= 0 && ActiveCrewIndex < CrewVillains.Count
                ? CrewVillains[ActiveCrewIndex] : null;

        private void W83SetupFourHorsemen()
        {
            CrewVillains.Clear();
            CrewUnderVillains.Clear();
            CrewSchemes.Clear();
            ActiveCrewIndex = 0;
            var pool = new List<string>(Setup.Difficulty == Difficulty.Expert && Scenario.CrewExpert.Count > 0
                ? Scenario.CrewExpert : Scenario.CrewVillains);
            W83ShuffleCodes(pool);
            foreach (string code in pool)
            {
                Card v = NewCard(code);
                v.Zone = Zone.Play;
                v.MaxHp = v.Def.Hp * PlayerCount;
                CrewVillains.Add(v);
            }
            Villain = CrewVillains.Count > 0 ? CrewVillains[0] : null;
            VillainStage = 0;
            Say("아포칼립스의 네 기사: 빌런 4명을 무작위 순서로 한 줄로 공개합니다.");
            foreach (Card v in CrewVillains)
                Say($"  {v.Name}: HP {v.MaxHp} · 공격 {v.Def.Atk} · 암약 {v.Def.Sch}");
            Say($"활성 카운터: {Villain.Name} (가장 왼쪽). 빌런이 활성화할 때마다 다음 빌런으로 옮깁니다.");
            // 각 플레이어는 아포칼립스의 네 기사 세트의 부가 음모를 무작위로 공개한다.
            var sides = new List<string> { "45086", "45087", "45088", "45089" };
            foreach (PlayerState p in PlayersInPlayerOrder())
            {
                if (p.Defeated || sides.Count == 0) continue;
                string pick = sides[Rng.Next(sides.Count)];
                sides.Remove(pick);
                Card inDeck = EncounterDeck.FirstOrDefault(c => c.Def != null && c.Def.Code == pick);
                if (inDeck != null) EncounterDeck.Remove(inDeck);
                else inDeck = NewCard(pick);
                Say($"셋업: 부가 음모 {Josa.QEul(inDeck.Name)} 공개합니다.");
                using (As(p)) ResolveEncounter(inDeck);
                if (GameEnded) return;
            }
            if (CrewVillains.Count > 0)
                Ui.Animate(AnimKind.BigBanner, null, "아포칼립스의 네 기사!");
            Ui.Sound(SoundKind.Bad);
            Ui.Refresh();
        }

        /// <summary>활성 카운터를 다음(오른쪽) 빌런으로 옮긴다. 오른쪽 끝이면 가장 왼쪽으로.</summary>
        public void W83MoveActiveHorseman(string source)
        {
            if (!IsFourHorsemen || CrewVillains.Count == 0) return;
            ActiveCrewIndex = (ActiveCrewIndex + 1) % CrewVillains.Count;
            Villain = W83ActiveHorseman;
            Say($"활성 카운터 → {Villain.Name} ({source})");
            Ui.Refresh();
        }

        /// <summary>빌런이 활성화한 뒤 — 활성 카운터 이동(1B) + 그 빌런의 강제 반응.</summary>
        public void W83AfterHorsemanActivated(Card attacker)
        {
            if (!IsFourHorsemen || attacker == null || attacker.Def == null) return;
            if (MainScheme != null && MainScheme.Def != null && MainScheme.Def.Code == "45085b" && !GameEnded)
            {
                W83MoveActiveHorseman("아포칼립스의 네 기사 (1B)");
            }
        }

        /// <summary>각 기사의 '공격한 뒤' 강제 반응. 공격이 끝난 뒤에도 체력이 1 이상일 때만.</summary>
        public void W83HorsemanForcedResponse(Card v, bool asIfAttacked = false)
        {
            if (v == null || v.Def == null || IsTextBlanked(v)) return;
            // 황금마·금속 날개가 붙어 있으면 체력이 1 이상 있는 것으로 취급하고,
            // 러프 라이더스·황금마 반응처럼 '공격한 것처럼' 해결할 때도 체력 조건을 충족한 것으로 본다.
            if (!asIfAttacked && !W83HorsemanConsideredHasHp(v)) return;
            PlayerState me = Active;
            switch (v.Def.En)
            {
                case "War":
                    {
                        var pool = Play.Where(c => c.Def != null && !c.Def.Permanent && (c.Def.Kind == CardType.Upgrade || c.Def.Kind == CardType.Support)).ToList(); // 영속 제외
                        if (pool.Count == 0) { Say("전쟁: 버릴 업그레이드·서포트가 없습니다."); return; }
                        Card pick = pool.Count == 1 ? pool[0] : PickCharacter("전쟁 — 버릴 업그레이드/서포트", pool, true);
                        if (pick != null) DiscardFromPlay(pick, "전쟁 (강제 반응)");
                        break;
                    }
                case "Famine":
                    {
                        Say("기근: 덱 맨 위 10장을 버립니다.");
                        if (Deck.Count == 0) RefillPlayerDeckIfEmpty();
                        for (int i = 0; i < 10 && Deck.Count > 0; i++)
                        {
                            Card c = TopDiscardCandidate();
                            if (c == null) break;
                        }
                        if (Deck.Count == 0) RefillPlayerDeckIfEmpty();
                        break;
                    }
                case "Pestilence":
                    if (me != null) { me.W83IdentityBlank = true; Say($"역병: {me.Label}의 아이덴티티 본문을 없는 것으로 취급합니다. (다음 빌런 페이즈까지)"); }
                    break;
                case "Death":
                    {
                        Say("죽음: 당신이 조종하는 각 캐릭터에게 피해 1점.");
                        if (Identity != null) DealDamage(Identity, 1, false, "죽음");
                        foreach (Card a in Play.Where(c => c.Def != null && c.Def.Kind == CardType.Ally).ToList())
                            if (!GameEnded) DealDamage(a, 1, false, "죽음");
                        break;
                    }
            }
            Ui.Refresh();
        }

        /// <summary>
        /// 이 기사가 체력 1 이상 있는 것으로 취급되는가 — 실제 남은 체력이 있거나,
        /// 황금마(45090)·금속 날개(45091)가 붙어 있는 경우(본문 무효면 해제).
        /// </summary>
        public bool W83HorsemanConsideredHasHp(Card v)
        {
            if (v == null) return false;
            if (v.Damage < v.MaxHp) return true;
            return v.Attachments != null && v.Attachments.Any(a => a.Def != null &&
                (a.Def.Code == "45090" || a.Def.Code == "45091") && !IsTextBlanked(a));
        }

        /// <summary>'다른 빌런의 체력이 1 이상' 판정.</summary>
        public bool W83AnotherHorsemanHasHp(Card self)
        {
            return CrewVillains.Any(v => v != self && W83HorsemanConsideredHasHp(v));
        }

        /// <summary>
        /// 아포칼립스의 네 기사 빌런이 '격파될 수 없는' 상태인가 — 다른 빌런의 체력이
        /// 남아 있거나, 황금마·금속 날개로 본인이 체력 1 이상으로 취급되는 경우.
        /// 본문이 무효면 '격파될 수 없다' 문구도 없으므로 격파된다.
        /// </summary>
        public bool W83HorsemanProtected(Card v)
        {
            if (!IsFourHorsemen || v == null || !IsCrewVillain(v)) return false;
            if (v.Damage >= v.MaxHp && W83HorsemanConsideredHasHp(v)) return true;
            return !IsTextBlanked(v) && W83AnotherHorsemanHasHp(v);
        }

        /// <summary>피해가 최대에 닿았지만 격파될 수 없을 때 — 그대로 두고 알린다.</summary>
        public void W83CapHorsemanDamage(Card v)
        {
            if (v == null) return;
            v.Damage = v.MaxHp;
            Say($"{v.Name}: 다른 빌런의 체력이 남아 있어 격파되지 않습니다. (체력 0으로 유지)");
            Ui.Sound(SoundKind.Deny);
        }

        /// <summary>아포칼립스의 네 기사 한 명 격파 — 줄에서 빼고 활성 카운터를 정리한다.</summary>
        public void W83HorsemanDefeated(Card v)
        {
            if (v == null || v.Def == null) return;
            int idx = CrewVillains.IndexOf(v);
            Say($"{v.Name} 격파!");
            Ui.Sound(SoundKind.Win);
            if (idx >= 0)
            {
                CrewVillains.RemoveAt(idx);
                if (ActiveCrewIndex > idx) ActiveCrewIndex--;
                if (ActiveCrewIndex >= CrewVillains.Count) ActiveCrewIndex = 0;
            }
            foreach (Card a in v.Attachments.ToList())
            {
                v.Attachments.Remove(a);
                a.Host = null;
                ResetCard(a);
                ToEncounterDiscard(a);
            }
            v.Zone = Zone.Victory;
            VictoryDisplay.Add(v);
            if (CrewVillains.Count == 0)
            {
                Win("아포칼립스의 네 기사를 모두 쓰러뜨렸습니다!");
                return;
            }
            // 동시 피해로 전원이 체력 0이 된 경우 — 한 명이 격파되면 나머지도 격파된다.
            if (W83CheckHorsemenAllDown()) return;
            Villain = W83ActiveHorseman;
            Say($"남은 기사 {CrewVillains.Count}명 · 활성 카운터: {Villain.Name}");
            Ui.Refresh();
        }

        /// <summary>아포칼립스의 네 기사 전원 격파 확인 — 모두 체력 0이면 승리.</summary>
        public bool W83CheckHorsemenAllDown()
        {
            if (!IsFourHorsemen) return false;
            if (CrewVillains.Count == 0) return false;
            if (CrewVillains.Any(v => W83HorsemanConsideredHasHp(v))) return false;
            Win("아포칼립스의 네 기사를 모두 쓰러뜨렸습니다!");
            return true;
        }

        // ══════════════════════════════════════════════════════ 3. 아포칼립스

        public bool W83NoLongerWorthyAttached =>
            Villain != null && Villain.Attachments.Any(a => a.Def != null && a.Def.Code == "45105b" && !IsTextBlanked(a));

        private void W83SetupApocalypse()
        {
            // 쓰지 않은 빌런 카드·프렐레이트·폭군의 왕좌를 따로 빼 둔다.
            List<string> usedStages = CurrentVillainStages();
            var unused = new List<string>();
            foreach (string c in new[] { "45101a", "45101b", "45102a", "45102b" })
            {
                if (!usedStages.Contains(c)) unused.Add(c);
            }
            foreach (string c in unused)
            {
                Card card = NewCard(c);
                card.Zone = Zone.SetAside;
                SetAside.Add(card);
            }
            foreach (string c in new[] { "45179b", "45180b", "45181b", "45182b", "45183b" })
            {
                // 이미 조우 덱에 있으면 빼서 따로 둔다(프렐레이트는 하트 오브 엠파이어가 공개한다).
                Card pre = EncounterDeck.FirstOrDefault(x => x.Def != null && x.Def.Code == c);
                if (pre != null) { EncounterDeck.Remove(pre); }
                else pre = NewCard(c);
                pre.Zone = Zone.SetAside;
                SetAside.Add(pre);
            }
            Shuffle(EncounterDeck);
            // 인피니트 세트를 함께 쓰면 유전자 풀도 셋업으로 플레이에 놓는다.
            // 시나리오 구성 전수조사 구간9 — 룰북 '모듈러 난이도' 권고(표준 +1·전문가 +2)는
            // 인피니트 세트를 쓰는 시나리오 공통이라 우누스와 같은 값을 적용한다.
            if (EncounterDeck.Any(c => c.Def != null && c.Def.Code == "45071"))
                W83SetupGenePool(Setup.Difficulty == Difficulty.Expert ? 2 : 1);
            Card throne = NewCard("45105a");
            throne.Zone = Zone.SetAside;
            SetAside.Add(throne);
            // 제국의 심장 공개
            Card heart = NewCard("45104a");
            PutSideScheme(heart, "셋업", true);
            Say("셋업: '제국의 심장'을 공개합니다. (프렐레이트가 있는 동안 위협 제거 불가)");
            // 선 플레이어가 무작위 프렐레이트를 공개
            W83RevealRandomPrelate("제국의 심장 (셋업)");
            Ui.Refresh();
        }

        /// <summary>따로 빼 둔 프렐레이트 하수인 1명을 무작위로 공개한다.</summary>
        public void W83RevealRandomPrelate(string source)
        {
            var pool = SetAside.Where(c => c.Def != null && c.Def.Set == "prelates").ToList();
            if (pool.Count == 0) { Say($"{source}: 프렐레이트가 남아 있지 않습니다."); return; }
            Card pick = pool[Rng.Next(pool.Count)];
            SetAside.Remove(pick);
            Say($"{source}: 프렐레이트 {Josa.QEul(pick.Name)} 공개합니다.");
            ResolveEncounter(pick);
            Ui.Refresh();
        }

        public bool W83PrelateInPlay =>
            Minions.Any(m => m != null && m.Def != null && HasTrait(m, "Prelate"));

        /// <summary>제국의 심장 → 우뚝 솟은 성채 → 폭군의 왕좌 → 더는 자격이 없는.</summary>
        public bool W83EmpireSchemeDefeatIntercept(Card scheme)
        {
            if (!IsApocalypseScenario || scheme == null || scheme.Def == null) return false;
            if (IsTextBlanked(scheme)) return false;   // 구간44 A11 — 본문 무효면 격파 효과 없음
            string code = scheme.Def.Code;
            if (code == "45104a")
            {
                // 45104a 격파될 때: 선 플레이어가 프렐레이트 공개 → 다른 플레이어에게 조우 카드
                // → 이 카드를 뒤집어 '우뚝 솟은 성채'(45104b)를 공개한다.
                W83RevealRandomPrelate("제국의 심장");
                W83DealOthersEncounterCards("제국의 심장");
                if (GameEnded) return true;
                CardDef next = CardDatabase.Get("45104b");
                scheme.Def = next;
                scheme.Threat = next != null ? next.BaseThreat : 3;   // 시작 위협 3 고정(인당 아님)
                Say($"'{scheme.Name}' 공개 — 제국의 심장을 뚫고 성채에 올랐습니다. (위협 {scheme.Threat})");
                Ui.Refresh();
                return true;
            }
            if (code == "45104b")
            {
                // 45104b 격파될 때: 프렐레이트 공개 → 다른 플레이어에게 조우 카드
                // → '폭군의 왕좌'를 공개하고 이 카드는 게임에서 제거한다(뒤집는 것이 아니다).
                W83RevealRandomPrelate("우뚝 솟은 성채");
                W83DealOthersEncounterCards("우뚝 솟은 성채");
                SideSchemes.Remove(scheme);
                ResetCard(scheme);
                scheme.Zone = Zone.Removed;
                if (!RemovedFromGame.Contains(scheme)) RemovedFromGame.Add(scheme);   // 구간44 A11
                Say("'우뚝 솟은 성채'는 게임에서 제거됩니다.");
                if (!GameEnded)
                {
                    Card throne = SetAside.FirstOrDefault(c => c.Def != null && c.Def.Code == "45105a")
                                  ?? NewCard("45105a");
                    SetAside.Remove(throne);
                    PutSideScheme(throne, "우뚝 솟은 성채", true);
                    Say($"'{throne.Name}' 공개 — 성채 정상에 도착했습니다. (위협 {throne.Threat})");
                }
                Ui.Refresh();
                return true;
            }
            if (code == "45105a")
            {
                // 105A → 105B: 폭군의 왕좌가 뒤집혀 '더는 자격이 없는'이 아포칼립스에게 장착된다.
                SideSchemes.Remove(scheme);
                Say("'폭군의 왕좌' 격파 — 선 플레이어가 프렐레이트를 공개합니다.");
                W83RevealRandomPrelate("폭군의 왕좌");
                W83DealOthersEncounterCards("폭군의 왕좌");
                if (!GameEnded && Villain != null)
                {
                    // 같은 카드를 뒤집어 '더는 자격이 없는'(45105b)으로 장착한다(복사본 생성 금지).
                    Card worthy = scheme;
                    ResetCard(worthy);
                    worthy.Def = CardDatabase.Get("45105b");
                    worthy.Zone = Zone.Play;
                    worthy.Host = Villain;
                    Villain.Attachments.Add(worthy);
                    int heal = 5 * PlayerCount;
                    Heal(Villain, heal);
                    Say($"'더는 자격이 없는'이 아포칼립스에게 장착됩니다. 체력 {heal} 치료 — 이제 아포칼립스는 격파할 수 있습니다!");
                }
                Ui.Refresh();
                return true;
            }
            return false;
        }

        /// <summary>선 플레이어를 뺀 다른 플레이어에게 뒷면 조우 카드 1장.</summary>
        public void W83DealOthersEncounterCards(string source)
        {
            if (PlayerCount <= 1) return;
            PlayerState first = Players[Math.Max(0, Math.Min(Players.Count - 1, FirstPlayerIndex))];
            foreach (PlayerState p in PlayersInPlayerOrder())
            {
                if (p == null || p.Defeated || p == first) continue;
                W6DealFacedownEncounter(p, source);   // 조우 덱 맨 위를 뒷면으로(특정 카드 생성 금지)
            }
        }

        /// <summary>메인 음모 완료(45103b) — 위협을 비우고 아포칼립스 단계를 올린다.</summary>
        public bool W83ApocalypseMainCompleted()
        {
            if (!IsApocalypseScenario || MainScheme == null || MainScheme.Def == null) return false;
            if (MainScheme.Def.Code != "45103b" && MainScheme.Def.Code != "45103") return false;
            if (Villain == null) return false;
            ConfirmSchemeCompletion(MainScheme, "메인 음모 완성!");
            MainScheme.Threat = 0;
            Threat = 0;
            string code = Villain.Def.Code;
            Say("메인 음모 완료: 위협을 모두 제거하고 아포칼립스를 다음 단계로 공개합니다.");
            Ui.Sound(SoundKind.Bad);
            switch (code)
            {
                case "45101a": W83ReplaceApocalypseStage("45101b"); break;
                case "45101b": W83ReplaceApocalypseStage("45102a"); break;
                case "45102a": W83ReplaceApocalypseStage("45102b"); break;
                case "45102b": Lose("아포칼립스의 시대가 완성되었습니다."); break;
                default: return false;
            }
            Ui.Refresh();
            return true;
        }

        private void W83ReplaceApocalypseStage(string code)
        {
            if (Villain == null) return;
            Card old = Villain;
            // 따로 빼 둔 그 단계 카드를 꺼내 공개한다(없으면 새로 만든다).
            Card next = SetAside.FirstOrDefault(c => c.Def != null && c.Def.Code == code);
            if (next != null) SetAside.Remove(next);
            else next = NewCard(code);
            next.Zone = Zone.Play;
            next.Damage = 0;
            next.MaxHp = next.Def.Hp * PlayerCount;
            // 같은 제목의 빌런 단계라 상태 카드·장착물을 승계한다(RRG Villain Defeat).
            next.Status = old.Status;
            next.ToughCards = old.ToughCards;
            next.FacedownBoosts.AddRange(old.FacedownBoosts);
            old.FacedownBoosts.Clear();
            foreach (Card a in old.Attachments.ToList())
            {
                old.Attachments.Remove(a);
                next.Attachments.Add(a);
                a.Host = next;
            }
            if (next.Def.ToughOnEntry) { next.Status |= Status.Tough; if (next.ToughCards < 1) next.ToughCards = 1; }
            // 구간44 A10 — 옛 단계 면은 어느 영역에도 남지 않게 제거 영역에 둔다
            // (45101b는 원문도 "Remove this card from the game", 뒤집기 면도 같은 처리).
            PreserveReplacedFace(old);
            Villain = next;
            int idx = CurrentVillainStages().IndexOf(code);
            if (idx >= 0) VillainStage = idx;
            Say($"아포칼립스 → {Villain.Name} (체력 {Villain.MaxHp})");
            Ui.Animate(AnimKind.Banner, null, Villain.Def.Ko);
            OnVillainRevealed(old);
        }

        /// <summary>아포칼립스가 격파될 때의 강제 난입 — '더는 자격이 없는'이 없으면 되살아난다.</summary>
        public bool W83ApocalypseDefeatIntercept()
        {
            if (!IsApocalypseScenario || Villain == null) return false;
            if (W83NoLongerWorthyAttached)
            {
                Win("'더는 자격이 없는'이 붙은 아포칼립스를 쓰러뜨렸습니다!");
                return true;
            }
            int x = Villain.Def.Hp;   // 인쇄 체력 수치(인당 배수 없음)
            foreach (Card a in Villain.Attachments.ToList())
            {
                Villain.Attachments.Remove(a);
                a.Host = null;
                ResetCard(a);
                ToEncounterDiscard(a);
            }
            Villain.Damage = 0;
            if (Threat > 0)
            {
                int removed = Math.Min(Threat, x);
                Threat -= removed;
                if (MainScheme != null) MainScheme.Threat = Threat;
                Say($"아포칼립스의 시대: 메인 음모에서 위협 {removed} 제거 (X={x}, 위기 아이콘 무시).");
            }
            Say("강제 난입: 아포칼립스는 격파되지 않습니다. 장착물을 버리고 피해를 모두 치료합니다.");
            Ui.Sound(SoundKind.Bad);
            Ui.Refresh();
            return true;
        }

        // ══════════════════════════════════════════════════════ 4. 다크 비스트

        private void W83SetupDarkBeast()
        {
            // 세 환경 세트를 통째로 따로 뺀다(환경 카드 포함).
            var envSets = new[] { "savage_land", "genosha", "blue_moon" };
            foreach (string set in envSets)
            {
                var inDeck = EncounterDeck.Where(c => c.Def != null && c.Def.Set == set).ToList();
                foreach (Card c in inDeck)
                {
                    EncounterDeck.Remove(c);
                    c.Zone = Zone.SetAside;
                    SetAside.Add(c);
                }
            }
            Shuffle(EncounterDeck);
            Say("셋업: 세비지 랜드·제노샤·달의 푸른 지대 세트를 따로 빼 둡니다. (다크 비스트가 공개될 때 무작위로 꺼냅니다)");
            if (Setup.Difficulty == Difficulty.Expert)
            {
                // 구간44 E4 — 45121a 셋업 "reveal the High-Tech Goggles attachment":
                // 조우 세트에 든 그 1장을 찾아 공개(장착)한다. 새 카드를 만들면
                // 덱에 남은 원본과 합쳐 45122가 두 장이 된다.
                Card g = EncounterDeck.FirstOrDefault(c => c.Def != null && c.Def.Code == "45122")
                         ?? SetAside.FirstOrDefault(c => c.Def != null && c.Def.Code == "45122")
                         ?? EncounterDiscard.FirstOrDefault(c => c.Def != null && c.Def.Code == "45122");
                if (g != null)
                {
                    EncounterDeck.Remove(g);
                    SetAside.Remove(g);
                    EncounterDiscard.Remove(g);
                }
                else if (Villain != null && Villain.Attachments.Any(a => a.Def != null && a.Def.Code == "45122"))
                    g = null;   // 이미 장착돼 있으면 중복 생성하지 않는다
                else g = NewCard("45122");   // 세트 밖에서 시작한 경우의 폴백
                if (g != null)
                {
                    g.Zone = Zone.Play;
                    if (Villain != null) { g.Host = Villain; Villain.Attachments.Add(g); }
                    Say("전문가: '첨단 고글'을 다크 비스트에게 장착합니다.");
                }
            }
            W83DarkBeastRevealed(Villain);   // (I)의 '공개될 때' — 환경 1장을 무작위로
        }

        /// <summary>구간45 P1 — "초능력 카드가 버려질 때까지 조우 덱을 버리고
        /// 그 카드를 공개한다" (45147b·45148b 강제 반응 / 45148a 공개될 때).
        /// 확정 판정: 조건까지 버리기는 덱이 비면 그 자리에서 멈추고 새로 섞은
        /// 덱에서 이어 버리지 않으며, 재섞기+가속 토큰은 버리기가 끝난 뒤
        /// 공용 처리(DiscardEncounterUntil)가 한다. 상한 40장은 규칙 근거가
        /// 없어 제거했다(덱이 41장 이상이면 초능력이 그 뒤에 있을 수 있다).</summary>
        private void W83DiscardUntilSuperpowerReveal(string source)
        {
            PlayerState first = Players[Math.Max(0, Math.Min(Players.Count - 1, FirstPlayerIndex))];
            Card found = DiscardEncounterUntil(
                c => c.Def != null && HasTrait(c, "Superpower"), source);
            if (found == null)
            {
                Say($"{source}: 초능력 카드를 찾지 못했습니다.");
                Ui.Refresh();
                return;
            }
            Say($"{source}: 선 플레이어가 초능력 카드 {Josa.QEul(found.Name)} 공개합니다.");
            using (As(first)) ResolveEncounter(found);
            Ui.Refresh();
        }

        /// <summary>메인 음모가 다음 단계로 공개될 때 — 엔 사바 누르 2A의 '초능력 공개' 효과.</summary>
        public void W83OnMainSchemeRevealed(Card scheme)
        {
            if (!IsEnSabahNur || scheme == null || scheme.Def == null) return;
            if (scheme.Def.Code != "45148b") return;
            if (IsTextBlanked(scheme)) return;   // 본문 무효면 공개 효과 없음
            W83DiscardUntilSuperpowerReveal("아포칼립스의 부상 (2A)");
        }

        /// <summary>다크 비스트 (I/II/III) 공개 — 따로 빼 둔 환경 1장을 무작위로 공개한다.</summary>
        public void W83DarkBeastRevealed(Card villain)
        {
            if (!IsDarkBeastScenario || villain == null || villain.Def == null || villain.Def.Set != "dark_beast") return;
            var pool = SetAside.Where(c => c.Def != null && c.Def.Kind == CardType.Environment &&
                                           (c.Def.Set == "savage_land" || c.Def.Set == "genosha" || c.Def.Set == "blue_moon")).ToList();
            if (pool.Count == 0)
            {
                // 환경 세트가 이미 다 섞여 들어간 뒤 단계가 올라도 II/III의 조우 카드 지급은 해결한다.
                if (villain.Def.Code == "45119" || villain.Def.Code == "45120")
                    foreach (PlayerState p in PlayersInPlayerOrder())
                        if (!p.Defeated) W6DealFacedownEncounter(p, "다크 비스트 공개");
                return;
            }
            Card env = pool[Rng.Next(pool.Count)];
            SetAside.Remove(env);
            Say($"다크 비스트: 따로 빼 둔 환경 {Josa.QEul(env.Name)} 공개합니다.");
            ResolveEncounter(env);
            if (GameEnded) return;
            // 같은 세트의 나머지를 조우 덱에 섞는다.
            var rest = SetAside.Where(c => c.Def != null && c.Def.Set == env.Def.Set && c != env).ToList();
            foreach (Card c in rest)
            {
                SetAside.Remove(c);
                c.Zone = Zone.EncounterDeck;
                EncounterDeck.Add(c);
            }
            if (rest.Count > 0)
            {
                Shuffle(EncounterDeck);
                Say($"'{env.Name}' 세트의 나머지 {rest.Count}장을 조우 덱에 섞습니다.");
            }
            if (villain.Def.Code == "45119" || villain.Def.Code == "45120")
            {
                foreach (PlayerState p in PlayersInPlayerOrder())
                {
                    if (p.Defeated) continue;
                    W6DealFacedownEncounter(p, "다크 비스트 공개");
                }
                Say($"다크 비스트 ({(villain.Def.Code == "45120" ? "III" : "II")}) 공개: 각 플레이어에게 조우 카드 1장.");
            }
        }

        /// <summary>지금 플레이에 있는 [[배경]] 환경.</summary>
        public Card W83SettingEnv =>
            AllPlay.FirstOrDefault(c => c != null && c.Def != null && c.Def.Kind == CardType.Environment && HasTrait(c, "Setting"));

        /// <summary>배경 환경의 '특수' 능력.</summary>
        public void W83ResolveSettingSpecial(string source, int times = 1)
        {
            for (int t = 0; t < times; t++)
            {
                Card env = W83SettingEnv;
                if (env == null) { Say($"{source}: 배경 환경이 없습니다."); return; }
                if (IsTextBlanked(env)) { Say($"{source}: '{env.Name}'의 본문이 무효라 특수 능력을 해결하지 않습니다."); return; }
                switch (env.Def.Code)
                {
                    case "45127": // 세비지 랜드
                        Say("세비지 랜드 (특수): 덱 맨 위 3장을 버립니다.");
                        if (Deck.Count == 0) RefillPlayerDeckIfEmpty();
                        for (int i = 0; i < 3 && Deck.Count > 0; i++)
                        {
                            Card c = TopDiscardCandidate();
                            if (c == null) break;
                        }
                        if (Deck.Count == 0) RefillPlayerDeckIfEmpty();
                        break;
                    case "45133": // 제노샤
                        Say("제노샤 (특수): 메인 음모에 위협 1.");
                        PlaceThreat(MainScheme, 1, "제노샤 (특수)");
                        break;
                    case "45139": // 달의 푸른 지대
                        Say("달의 푸른 지대 (특수): 아이덴티티에게 피해 1.");
                        DealDamage(Identity, 1, false, "달의 푸른 지대 (특수)");
                        break;
                    default:
                        Say($"{env.Name}: 특수 능력이 없습니다.");
                        break;
                }
                if (GameEnded) return;
            }
            Ui.Refresh();
        }

        // ══════════════════════════════════════════════════════ 5. 엔 사바 누르 (3형태)

        public string W83ApocForm
        {
            get
            {
                if (Villain == null || Villain.Def == null || Villain.Def.Traits == null) return "";
                if (Villain.Def.Traits.Contains("Biomorph")) return "biomorph";
                if (Villain.Def.Traits.Contains("Cyberpath")) return "cyberpath";
                if (Villain.Def.Traits.Contains("Giant")) return "giant";
                return "";
            }
        }

        public int W83ApocStageNum
        {
            get
            {
                if (Villain == null || Villain.Def == null) return 0;
                switch (Villain.Def.Stage)
                {
                    case "I": return 1;
                    case "II": return 2;
                    case "III": return 3;
                    default: return 0;
                }
            }
        }

        private void W83SetupEnSabahNur()
        {
            // 아포칼립스는 바이오모프 형태로 시작한다.
            if (Villain != null)
            {
                string code = W83ApocStageNum == 3 ? "45186a" : W83ApocStageNum == 2 ? "45185a" : "45184a";
                Villain.Def = CardDatabase.Get(code);
                Villain.MaxHp = Villain.Def.Hp * PlayerCount;
                Villain.Damage = 0;
                Say($"셋업: 아포칼립스는 '{Villain.Name}' 형태로 시작합니다. (HP {Villain.MaxHp})");
            }
            // 고대 의식 — 영속·셋업(따로 빼 둔 영역/조우 덱 어디든).
            Card ritual = EncounterDeck.FirstOrDefault(c => c.Def != null && c.Def.Code == "45163");
            if (ritual != null) EncounterDeck.Remove(ritual);
            else ritual = NewCard("45163");
            ritual.Threat = ritual.Def.BaseThreat;
            ritual.Zone = Zone.Play;
            SideSchemes.Add(ritual);
            Say($"셋업: '고대 의식' 부가 음모 (위협 {ritual.Threat}, 영속). 위협이 10 이상이면 5를 제거하고 각자 조우 카드 1장.");
            // 웨이브8 검수 — 특정 카드(45149) 복제 생성 금지: 조우 덱 맨 위를 뒷면으로 지급
            // (공용 경로가 FaceDown·Zone.SetAside·패배/덱 소진 처리를 담당).
            foreach (PlayerState p in Players)
                W6DealFacedownEncounter(p, "엔 사바 누르 셋업");
            Ui.Refresh();
        }

        public Card W83Ritual => W83FindSide("45163");

        public void W83PlaceRitualThreat(int n, string source)
        {
            Card r = W83Ritual;
            if (r == null || n <= 0) return;
            // 결정(2026-12-25) — 영속 부가 음모 위협도 게임 도중 놓이면 큰 힘에는 큰
            // 책임이 따른다(30015) 등 위협 배치 난입 창을 연다(PlaceThreat 경유).
            // 셋업 시작 위협은 이 경로를 타지 않아 대상이 아니다. 난입으로 막히면
            // 실제로 놓인 위협이 없으므로 임계(10) 판정도 하지 않는다.
            // 구간45 E3 — 임계(10) 강제 반응은 공용 PlaceThreat 훅
            // (W83AfterThreatPlaced)에서 판정한다. 전용 경로에서 또 판정하면
            // 이중 발동하므로 여기서는 놓기만 한다.
            PlaceThreat(r, n, source);
            Ui.Refresh();
        }

        /// <summary>45159 오지맨디아스 · 45162 폭군 숭배 ★부스트 — 하나를 선택한다:
        /// '고대 의식'에 위협 3을 놓거나, 이 카드가 [boost][boost][boost]를 얻는다.
        /// 아이콘 선택은 이번 활성화 값 계산에 들어가야 하므로 DrawBoostCards의
        /// 사전 해결(W83DrawBoostPreResolve)에서 묻고, 얻은 아이콘 수를 돌려준다.</summary>
        public int W83RitualBoostChoice(Card boost)
        {
            var prompt = new ChoicePrompt
            {
                Title = boost.Name + " (부스트)",
                Message = "하나를 선택합니다 — '고대 의식'에 위협 3을 놓거나, 이 카드가 부스트 아이콘 3개를 얻습니다.",
                PreviewCode = boost.Def.Code,
                Cancelable = false, CancelLabel = null   // 2026-12-24 — 둘 중 하나를 반드시 고른다
            };
            prompt.Add("'고대 의식'에 위협 3을 놓는다");
            prompt.Add("이 카드가 부스트 아이콘 3개를 얻는다");
            if (Choose(prompt) == 0)
            {
                W83PlaceRitualThreat(3, boost.Name + " (부스트)");
                return 0;
            }
            Say($"{boost.Name}(부스트): 이 카드가 부스트 아이콘 3개를 얻습니다.");
            return 3;
        }

        /// <summary>아포칼립스 형태 전환 — 격파·공개가 아니므로 피해·장착물·최대 체력을 그대로 둔다.</summary>
        public void W83SetApocForm(string form, string source)
        {
            if (!IsEnSabahNur || Villain == null || Villain.Def == null) return;
            if (W83ApocForm == form) { Say($"{source}: 아포칼립스는 이미 {W83FormKo(form)} 형태입니다."); return; }
            int stage = W83ApocStageNum;
            if (stage == 0) stage = 1;
            string prefix = stage == 3 ? "45186" : stage == 2 ? "45185" : "45184";
            string suffix = form == "cyberpath" ? "b" : form == "giant" ? "c" : "a";
            string code = prefix + suffix;
            CardDef def = CardDatabase.Get(code);
            if (def == null) return;
            Villain.Def = def;
            Say($"{source}: 아포칼립스가 {W83FormKo(form)} 형태로 바뀝니다. (체력 {Math.Max(0, Villain.MaxHp - Villain.Damage)}/{Villain.MaxHp})");
            Ui.Animate(AnimKind.Banner, null, def.Ko);
            Ui.Refresh();
            // 바뀐 형태의 강제 반응
            int n = Math.Max(1, stage);
            switch (form)
            {
                case "biomorph":
                    Say($"바이오모프 (강제 반응): 각 플레이어에게 간접 피해 {n}.");
                    foreach (PlayerState p in PlayersInPlayerOrder())
                    {
                        if (p.Defeated) continue;
                        // 구간45 E2 — 간접 피해는 각 플레이어가 총 n점을 자기 캐릭터에
                        // 배분한다(아이덴티티·동료 전원에게 n점씩이 아니다).
                        using (As(p)) AssignDamage(n, "바이오모프 형태");
                        if (GameEnded) return;
                    }
                    break;
                case "cyberpath":
                    Say($"사이버패스 (강제 반응): 플레이에 있는 각 음모에 위협 {n}.");
                    foreach (Card s in SideSchemes.ToList()) PlaceThreat(s, n, "사이버패스 형태");
                    if (!GameEnded) PlaceThreat(MainScheme, n, "사이버패스 형태");
                    break;
                case "giant":
                    Heal(Villain, n);
                    Say($"자이언트 (강제 반응): 아포칼립스의 피해 {n}점 치료.");
                    break;
            }
            Ui.Refresh();
        }

        public static string W83FormKo(string form)
        {
            switch (form)
            {
                case "biomorph": return "바이오모프";
                case "cyberpath": return "사이버패스";
                case "giant": return "자이언트";
                default: return form;
            }
        }

        // ══════════════════════════════════════════════════════ 공용 훅

        /// <summary>빌런 단계 1단계를 해결한 뒤 — 우누스 1B · 엔 사바 누르 권능 카운터.</summary>
        public void W83AfterVillainPhaseStepOne()
        {
            if (!IsW83Box || GameEnded) return;
            if (IsUnusScenario && MainScheme != null && MainScheme.Def != null && MainScheme.Def.Code == "45062b")
                W83PlaceGenePoolThreat(1, "유전자 배신자 사냥 (1B)");
            // 강제 반응이라 취소 창을 열지 않는다. 본문이 무효면 카운터도 쌓지 않는다.
            if (IsEnSabahNur && MainScheme != null && MainScheme.Def != null &&
                (MainScheme.Def.Code == "45147b" || MainScheme.Def.Code == "45148b") &&
                !IsTextBlanked(MainScheme))
            {
                MainScheme.Counters++;
                Say($"권능 카운터 +1 (총 {MainScheme.Counters})");
                if (MainScheme.Counters >= 4)
                {
                    MainScheme.Counters -= 4;
                    Say("권능 카운터 4개 제거 — 선 플레이어가 초능력 카드가 나올 때까지 조우 덱을 버립니다.");
                    W83DiscardUntilSuperpowerReveal("권능 카운터");
                }
            }
            Ui.Refresh();
        }

        /// <summary>빌런 페이즈가 시작할 때 — 역병의 본문 무효를 푼다.</summary>
        public void W83VillainPhaseBegin()
        {
            foreach (PlayerState p in Players)
                if (p != null && p.W83IdentityBlank)
                {
                    p.W83IdentityBlank = false;
                    Say($"역병의 효과가 끝납니다 — {p.Label}의 아이덴티티 본문이 돌아옵니다.");
                }
        }

        /// <summary>플레이어 턴이 시작한 뒤 — 스탠다드 III '다가오는 것'(45080).</summary>
        public void W83OnTurnStart()
        {
            if (!IsW83Box || GameEnded) return;
            if (Scenario != null && Scenario.Standard3)
            {
                var obl = Play.FirstOrDefault(c => c.Def != null && c.Def.Code == "45080" && !IsTextBlanked(c));
                if (obl != null)
                {
                    int n = 0;
                    if (Deck.Count == 0) RefillPlayerDeckIfEmpty();
                    if (Deck.Count > 0)
                    {
                        Card top = TopDiscardCandidate();   // 봇 검수(별건) — 공용 덱 위 버리기
                        if (top != null)
                        {
                            n = W71ResourceIconCount(top, Active);
                            Say($"다가오는 것: {Josa.QEul(top.Name)} 버립니다. (자원 아이콘 {n}{W71WildDoublingNote(new[] { top }, Active)})");
                        }
                    }
                    W83AddPursuitCounter(n, "다가오는 것");
                }
            }
            Ui.Refresh();
        }

        /// <summary>다음 활성화에 부스트 카드를 주지 않는다(기사 배반 부스트).</summary>
        public bool W83SkipBoostNextActivation;

        /// <summary>기사 배반 부스트로 '이번 활성화 뒤' 활성화할 기사 대기열.</summary>
        private readonly List<(Card Horseman, PlayerState Target)> _w83PendingHorsemanBoosts = new List<(Card, PlayerState)>();

        /// <summary>활성 카운터를 특정 기사에게 옮긴다(금속 날개 45091).</summary>
        public void W83MoveActiveCounterTo(Card v, string source)
        {
            if (!IsFourHorsemen || v == null) return;
            int idx = CrewVillains.IndexOf(v);
            if (idx < 0) return;
            ActiveCrewIndex = idx;
            Villain = v;
            Say($"활성 카운터를 {v.Name}에게 옮깁니다. ({source})");
            Ui.Refresh();
        }

        /// <summary>
        /// 메인 음모 1B 강제 반응 — 빌런이 활성화한 뒤 활성 카운터를 다음 빌런으로.
        /// 카드 효과로 비활성 기사가 활성화해도 카운터는 현재 활성 위치에서 다음으로 옮긴다.
        /// </summary>
        public void W83AdvanceActiveCounter()
        {
            if (!IsFourHorsemen || GameEnded || CrewVillains.Count == 0) return;
            if (MainScheme == null || MainScheme.Def == null || MainScheme.Def.Code != "45085b") return;
            if (IsTextBlanked(MainScheme)) return;
            W83MoveActiveHorseman("아포칼립스의 네 기사 (1B)");
        }

        /// <summary>아합의 에너지 창(45099)은 공격이 끝나면 버린다.</summary>
        private void W83DiscardSpearAfterAttack(Card attacker)
        {
            if (attacker == null || attacker.Attachments == null) return;
            // 구간44 A4 — 강제 난입 본문이 무효면 압살·관통도, 공격 끝 버림도 없다.
            foreach (Card a in attacker.Attachments.Where(x => x.Def != null && x.Def.Code == "45099" && !IsTextBlanked(x)).ToList())
            {
                attacker.Attachments.Remove(a);
                a.Host = null;
                ToEncounterDiscard(a);
                Say("아합의 에너지 창: 공격이 끝나 버립니다.");
            }
        }

        /// <summary>기사 배반 부스트 대기열 해결 — 부스트 카드 없이 그 기사가 활성화한다.</summary>
        public void W83ResolvePendingHorsemanBoosts()
        {
            if (_w83PendingHorsemanBoosts.Count == 0 || GameEnded) return;
            var pending = _w83PendingHorsemanBoosts.ToList();
            _w83PendingHorsemanBoosts.Clear();
            foreach (var (horseman, target) in pending)
            {
                if (GameEnded || horseman == null || !CrewVillains.Contains(horseman)) continue;
                Say($"{horseman.Name}(부스트): 이번 활성화 뒤 부스트 카드 없이 활성화합니다.");
                W83SkipBoostNextActivation = true;
                if (target != null && Players.Contains(target)) { using (As(target)) W83ActivateHorsemanAgainstActive(horseman, horseman.Def.Ko + " (부스트)"); }
                else W83ActivateHorsemanAgainstActive(horseman, horseman.Def.Ko + " (부스트)");
                W83SkipBoostNextActivation = false;
            }
        }

        /// <summary>빌런이 공격한 뒤 — 아포칼립스의 네 기사 강제 반응.</summary>
        public void W83AfterVillainAttack(Card attacker)
        {
            if (!IsW83Box || GameEnded) return;
            if (_w83StaggeringStrength != null && attacker != null && attacker.Attachments.Contains(_w83StaggeringStrength))
            {
                attacker.Attachments.Remove(_w83StaggeringStrength);
                _w83StaggeringStrength.Host = null;
                ToEncounterDiscard(_w83StaggeringStrength);
                Say("어마어마한 힘: 이 활성화 뒤 버립니다.");
                _w83StaggeringStrength = null;
            }
            W83DiscardSpearAfterAttack(attacker);
            if (IsFourHorsemen && IsCrewVillain(attacker)) W83HorsemanForcedResponse(attacker);
            if (IsFourHorsemen && IsCrewVillain(attacker)) W83AdvanceActiveCounter();
            W83ResolvePendingHorsemanBoosts();
            W83FlushPendingPursuitBoosts();   // 구간44 A6 — 활성화 해결 뒤 추격 카운터
        }

        /// <summary>빌런이 암약한 뒤 — 사이버패스(45106) 강제 반응.</summary>
        public void W83AfterVillainSchemeHook(Card v)
        {
            if (!IsW83Box || GameEnded || v == null) return;
            // 45106 사이버패스: 아포칼립스가 암약한 뒤 각 부가 음모에 위협 1.
            if (v.Attachments.Any(a => a.Def != null && a.Def.Code == "45106" && !IsTextBlanked(a)))
            {
                Say("사이버패스 (강제 반응): 각 부가 음모에 위협 1.");
                foreach (Card sc in SideSchemes.ToList())
                {
                    if (GameEnded) return;
                    PlaceThreat(sc, 1, "사이버패스");
                }
            }
            // 45064 프렐레이트 갑옷: 우누스가 암약한 뒤 강인함 상태 카드를 얻는다.
            if (v.Attachments.Any(a => a.Def != null && a.Def.Code == "45064" && !IsTextBlanked(a)))
            {
                Say("프렐레이트 갑옷 (강제 반응): 우누스가 강인함 상태 카드를 얻습니다.");
                AddStatus(v, Status.Tough, "강인함");
            }
            if (IsFourHorsemen && IsCrewVillain(v)) W83AdvanceActiveCounter();
            Ui.Refresh();
            W83ResolvePendingHorsemanBoosts();
            W83FlushPendingPursuitBoosts();   // 구간44 A6
        }

        /// <summary>셀레스티얼 갑옷(45156)·무기(45157) 강제 난입 — 버린 카드의
        /// 자원에 따라 효과. 구간45 E4 — 셀레스티얼 기술(45158)이 "암약하고
        /// 공격한 것처럼 그 효과를 해결"할 때도 이 강제 난입 효과만 해결하고
        /// 빌런의 실제 암약·공격 활성화는 일으키지 않는다. 강제 난입이라
        /// 취소 창을 열지 않으며, 본문이 무효인 장착물은 발동하지 않는다.</summary>
        public void W83CelestialInterrupt(Card v, bool scheme)
        {
            if (v == null || v.Def == null) return;
            string code = scheme ? "45156" : "45157";
            foreach (Card att in v.Attachments.Where(a => a.Def != null && a.Def.Code == code).ToList())
            {
                if (GameEnded) return;
                W83CelestialInterruptOne(v, att, scheme);
            }
        }

        private void W83CelestialInterruptOne(Card v, Card att, bool scheme)
        {
            if (att == null || IsTextBlanked(att)) return;
            if (!v.Attachments.Contains(att)) return;   // 앞선 해결로 이미 버려졌으면 건너뜀
            if (Deck.Count == 0 && !RefillPlayerDeckIfEmpty()) return;
            if (Deck.Count == 0) return;
            Card top = TopDiscardCandidate();   // 봇 검수(별건) — 공용 덱 위 버리기(거울의 미로·재순환·반응)
            if (top == null) return;
            var res = top.Def != null ? top.Def.Res : new List<string>();
            bool wild = res.Contains("wild");
            // 아이콘 검사 문구 명시 — [wild]면 에너지·정신·육체 효과를 모두 적용한다.
            int reps = W71PresenceRepetitions(top, Active,
                res.Contains("energy") || res.Contains("mental") || res.Contains("physical") || wild);
            Say($"셀레스티얼 {(scheme ? "갑옷" : "무기")}: 덱 맨 위 {Josa.QEul(top.Name)} 버립니다. (자원: {PrintedResourceLabel(top)})"
                + (wild ? " ([wild]라 에너지·정신·육체 효과를 모두 적용)" + W71WildDoublingNote(new[] { top }, Active) : ""));
            for (int rep = 0; rep < reps && !GameEnded; rep++)
            {
            if (scheme)
            {
                if (res.Contains("energy") || wild) Heal(v, 2);
                if (res.Contains("mental") || wild)
                {
                    AddStatus(Identity, Status.Confused, "혼란");
                    if (v.Attachments.Contains(att))
                    {
                        v.Attachments.Remove(att);
                        att.Host = null;
                        ToEncounterDiscard(att);
                    }
                }
                if (res.Contains("physical") || wild) AddStatus(v, Status.Tough, "강인함");
            }
            else
            {
                if (res.Contains("energy") || wild) DealDamage(Identity, 2, false, "셀레스티얼 무기");
                if (res.Contains("mental") || wild) W83DiscardOneFromHand("셀레스티얼 무기");
                if (res.Contains("physical") || wild)
                {
                    AddStatus(Identity, Status.Stunned, "기절");
                    if (v.Attachments.Contains(att))
                    {
                        v.Attachments.Remove(att);
                        att.Host = null;
                        ToEncounterDiscard(att);
                    }
                }
            }
            }
            Ui.Refresh();
        }

        /// <summary>하수인이 공격한 뒤 — 다크 라이더스 5명 · 스카라브 · 장갑 유니바이크 · 제노샤 메크.</summary>
        public void W83AfterMinionAttack(Card m, bool dealt)
        {
            if (!IsW83Box || m == null || m.Def == null || GameEnded) return;
            W83DiscardSpearAfterAttack(m);   // 45099 — 하수인 공격이 끝나면 버린다
            if (IsTextBlanked(m))
            {
                // 구간44 A6·A8 — 악당 하수인 활성화의 ★부스트 대기열도 여기서 푼다.
                W83ResolvePendingHorsemanBoosts();
                W83FlushPendingPursuitBoosts();
                Ui.Refresh(); return;
            }
            switch (m.Def.Code)
            {
                case "45112":   // 건틀릿 — 당신이 조종하는 업그레이드 1장 버리기(서포트 아님)
                    {
                        var pool = Play.Where(c => c.Def != null && !c.Def.Permanent && c.Def.Kind == CardType.Upgrade).ToList(); // 영속 제외
                        if (pool.Count == 0) Say("건틀릿: 버릴 업그레이드가 없습니다.");
                        else
                        {
                            Card pick = pool.Count == 1 ? pool[0] : PickCharacter("건틀릿 — 버릴 업그레이드", pool, true);
                            if (pick != null) DiscardFromPlay(pick, "건틀릿");
                        }
                        break;
                    }
                case "45113":   // 버라지 — 당신이 조종하는 각 캐릭터(아이덴티티 포함)에게 피해 1
                    Say("버라지: 당신이 조종하는 각 캐릭터에게 피해 1점.");
                    if (Identity != null) DealDamage(Identity, 1, false, "버라지");
                    foreach (Card c in Play.Where(c => c.Def != null && c.Def.Kind == CardType.Ally).ToList())
                        if (!GameEnded) DealDamage(c, 1, false, "버라지");
                    break;
                case "45114":   // 하드드라이브 — 각 음모에 위협 1
                    foreach (Card sc in SideSchemes.ToList()) PlaceThreat(sc, 1, "하드드라이브");
                    if (!GameEnded) PlaceThreat(MainScheme, 1, "하드드라이브");
                    break;
                case "45115":   // 터스크 — 기절
                    AddStatus(Identity, Status.Stunned, "기절");
                    break;
                case "45116":   // 사이냅스 — 혼란
                    AddStatus(Identity, Status.Confused, "혼란");
                    break;
                case "45135":   // 장갑 유니바이크 — 배경 특수
                    W83ResolveSettingSpecial("장갑 유니바이크");
                    break;
                case "45136":   // 제노샤 메크 — 공격해 당신의 동료를 격파했을 때만 특수 2번
                    // 구간45 E5 — 격파된 동료는 ResetCard로 Damage가 0이 돼
                    // LastAttackDamagedCharacter에 남지 않는다. 공용 격파 플래그로 본다.
                    if (W65AttackingMinion == m && W65AttackDefeatedAlly)
                        W83ResolveSettingSpecial("제노샤 메크", 2);
                    break;
                case "45180b":  // 그림자 왕 — 최고 저지 동료를 버리거나 그 저지만큼 메인 음모 위협
                    {
                        var allies = Play.Where(c => c.Def != null && !c.Def.Permanent && c.Def.Kind == CardType.Ally).ToList(); // 영속 제외
                        if (allies.Count == 0) { Say("그림자 왕: 조종하는 동료가 없습니다."); break; }
                        int best = allies.Max(a => AllyThw(a));
                        var tied = allies.Where(a => AllyThw(a) == best).ToList();
                        Card pick = tied.Count == 1 ? tied[0] : PickCharacter("그림자 왕 — 저지가 가장 높은 동료", tied, true);
                        if (pick == null) break;
                        var prompt = new ChoicePrompt
                        {
                            Title = "그림자 왕 (강제 반응)",
                            Message = $"'{pick.Name}'(저지 {best}){Josa.EulP(pick.Name)} 버리거나, 메인 음모에 위협 {Josa.Eul(best)} 놓습니다.",
                            Cancelable = false,
                            PreviewCode = "45180b"
                        };
                        prompt.Add($"{Josa.QEul(pick.Name)} 버린다");
                        prompt.Add($"메인 음모에 위협 {Josa.Eul(best)} 놓는다");
                        if (Choose(prompt) == 0) DiscardFromPlay(pick, "그림자 왕");
                        else if (best > 0) PlaceThreat(MainScheme, best, "그림자 왕");
                        break;
                    }
                case "45182b":  // 슈가맨 — 이 공격이 캐릭터를 격파했으면 피해 5 치료
                    if (W65AttackingMinion == m && W65AttackDefeatedCharacter &&
                        Minions.Contains(m))
                    {
                        Say("슈가맨: 공격으로 캐릭터를 격파해 피해 5점을 치료합니다.");
                        Heal(m, 5);
                    }
                    break;
                case "45160":   // 스카라브 — 고대 의식 위협 1(그 공격이 동료를 격파했으면 3)
                    {
                        bool allyDefeated = W65AttackingMinion == m && W65AttackDefeatedAlly;   // 구간45 E5
                        W83PlaceRitualThreat(allyDefeated ? 3 : 1, "스카라브");
                        break;
                    }
            }
            // 구간44 A6·A8 — 악당 하수인 활성화의 ★부스트 대기열 해결.
            W83ResolvePendingHorsemanBoosts();
            W83FlushPendingPursuitBoosts();
            Ui.Refresh();
        }

        /// <summary>하수인이 활성화한 뒤 — 어비스(45181b).
        /// 오지맨디아스(45159)는 암약 위협의 행선지를 고대 의식으로 바꿀 뿐이라
        /// (W83MinionSchemeRedirect) 활성화 종료 시 위협을 추가로 놓지 않는다.</summary>
        public void W83AfterMinionActivated(Card m)
        {
            if (!IsW83Box || m == null || m.Def == null || GameEnded) return;
            // 45181b 어비스: 당신에게 활성화한 뒤 당신의 덱 맨 위 카드를 뒷면으로 장착한다.
            // 기절·혼란으로 활성화가 취소된 경우는 활성화가 아니므로 발동하지 않는다.
            if (m.Def.Code == "45181b" && SmMinionActivationProceeded && Minions.Contains(m) && !IsTextBlanked(m))
            {
                if (Deck.Count == 0) RefillPlayerDeckIfEmpty();
                if (Deck.Count > 0)
                {
                    Card top = Deck[0];
                    Deck.RemoveAt(0);
                    top.Zone = Zone.Play;
                    top.FaceDown = true;
                    top.Host = m;
                    m.Attachments.Add(top);
                    // 구간45 A3 — 뒷면 장착 카드 1장당 체력 +2는 MaxHp 게터가 동적으로 더한다.
                    Say($"어비스 (강제 반응): 덱 맨 위 카드를 뒷면으로 장착합니다. (최대 체력 {m.MaxHp})");
                }
            }
            // 구간44 A6·A8 — 암약 활성화 등 공격 경로를 타지 않은 활성화의 대기열.
            W83ResolvePendingHorsemanBoosts();
            W83FlushPendingPursuitBoosts();
            Ui.Refresh();
        }

        /// <summary>하수인이 격파된 뒤 — 유전자 풀·고대 의식 등의 반응.</summary>
        public void W83OnMinionDefeated(Card m)
        {
            if (!IsW83Box || m == null) return;
            if (IsFourHorsemen) { W83CheckHorsemenAllDown(); return; }
        }

        /// <summary>동료가 격파된 뒤 — 유전자 풀 강제 반응(결과 피해가 아닐 때만).</summary>
        public void W83OnAllyDefeated(Card ally, bool consequential)
        {
            if (!IsW83Box || ally == null) return;
            // 45063 프렐레이트 보조 무기: 우누스가 공격해 동료를 격파한 뒤 유전자 풀에 위협 1.
            Card attacker = W82CurrentAttacker;
            if (attacker != null && attacker.Def != null && IsUnusScenario && attacker.Def.Kind == CardType.Villain &&
                attacker.Attachments.Any(a => a.Def != null && a.Def.Code == "45063" && !IsTextBlanked(a)))
                W83PlaceGenePoolThreat(1, "프렐레이트 보조 무기");
            if (GenePool != null && !consequential)
                W83PlaceGenePoolThreat(3, $"동료 '{ally.Name}' 격파");
        }

        /// <summary>이 적이 확고(기절·혼란 불가)인가.</summary>
        public bool W83IsStalwart(Card c)
        {
            if (c == null || c.Def == null) return false;
            if (W83UnusStalwart(c)) return true;
            if (!IsTextBlanked(c) && c.Def.StalwartKeyword) return true;   // 아포칼립스 IV·엔 사바 누르 자이언트 등 인쇄 확고
            // 45108 분자 제어: 아포칼립스는 확고를 얻는다.
            if (c.Attachments != null && c.Attachments.Any(a => a.Def != null && a.Def.Code == "45108" && !IsTextBlanked(a))) return true;
            return false;
        }

        /// <summary>동적 침착 — 제노샤(45133) 환경이 있으면 빌런은 침착을 얻는다.</summary>
        public bool W83IsSteady(Card c)
        {
            if (c == null || c.Def == null) return false;
            Card env = W83SettingEnv;
            return c == Villain && env != null && env.Def.Code == "45133" && !IsTextBlanked(env);
        }

        /// <summary>이 적의 증폭 아이콘 추가분(우누스).</summary>
        public int W83AmplifyBonus(Card c)
        {
            return W83UnusAmplify(c);
        }

        /// <summary>보복 추가분(우누스·황금마·금속 날개).</summary>
        public int W83RetaliateBonus(Card c)
        {
            if (c == null || c.Def == null) return 0;
            int v = 0;
            v += W83UnusRetaliateBonus(c);
            // 금속 날개(45091) — 본문이 무효면 보복 보정도 해제된다.
            if (c.Attachments != null && c.Attachments.Any(a => a.Def != null && a.Def.Code == "45091" && !IsTextBlanked(a))) v += 1;
            // 45108 분자 제어: 아포칼립스는 보복 1을 얻는다(데이터 retaliate 없음).
            if (c.Attachments != null && c.Attachments.Any(a => a.Def != null && a.Def.Code == "45108" && !IsTextBlanked(a))) v += 1;
            // 45127 세비지 랜드: 빌런은 보복 1을 얻는다.
            Card env = W83SettingEnv;
            if (c == Villain && env != null && env.Def.Code == "45127" && !IsTextBlanked(env)) v += 1;
            return v;
        }


        // ══════════════════════════════════════════════════════ 웨이브8 검수 훅 (공용 호출부 대응)

        private Card _w83StaggeringStrength;   // 45149 — 활성화 뒤 버릴 장착물

        /// <summary>빌런이 공격할 때의 강제 난입 — 다크 비스트 배경 특수 · 셀레스티얼 무기 · 어마어마한 힘.</summary>
        public void W83BeforeVillainAttack(Card v)
        {
            if (!IsW83Box || GameEnded || v == null || v.Def == null) return;
            // 다크 비스트(45118~45120): 공격할 때 [[배경]] 환경의 특수 능력을 해결한다.
            if (IsDarkBeastScenario && v == Villain && v.Def.Set == "dark_beast" && !IsTextBlanked(v))
                W83ResolveSettingSpecial("다크 비스트 (강제 난입)");
            if (GameEnded) return;
            W83CelestialInterrupt(v, false);
            if (GameEnded) return;
            // 45149 어마어마한 힘: 공격할 때 기절, 이 활성화 뒤 이 카드를 버린다.
            Card stag = v.Attachments.FirstOrDefault(a => a.Def != null && a.Def.Code == "45149" && !IsTextBlanked(a));
            if (stag != null)
            {
                AddStatus(Identity, Status.Stunned, "기절");
                _w83StaggeringStrength = stag;
                Say("어마어마한 힘 (강제 난입): 당신은 기절 상태가 됩니다. 이 활성화 뒤 이 카드를 버립니다.");
            }
            Ui.Refresh();
        }

        /// <summary>빌런이 암약할 때의 강제 난입 — 셀레스티얼 갑옷.</summary>
        public void W83BeforeVillainScheme(Card v)
        {
            if (!IsW83Box || GameEnded || v == null) return;
            W83CelestialInterrupt(v, true);
        }

        /// <summary>하수인이 공격할 때의 강제 난입 — 벨로키랍토르·미하일·슈가맨. 공격력 보정을 돌려준다.</summary>
        public int W83BeforeMinionAttack(Card m)
        {
            if (!IsW83Box || GameEnded || m == null || m.Def == null || IsTextBlanked(m)) return 0;
            switch (m.Def.Code)
            {
                case "45129":   // 벨로키랍토르 — 덱 맨 위를 버리고 자원 아이콘마다 이번 공격 +1
                    {
                        if (Deck.Count == 0) RefillPlayerDeckIfEmpty();
                        if (Deck.Count == 0) return 0;
                        Card top = TopDiscardCandidate();   // 봇 검수(별건) — 공용 덱 위 버리기
                        if (top == null) return 0;
                        int icons = W71ResourceIconCount(top, Active);
                        Say($"벨로키랍토르 (강제 난입): {Josa.QEul(top.Name)} 버립니다. 자원 아이콘 {icons}개{W71WildDoublingNote(new[] { top }, Active)} → 이번 공격 +{icons}.");
                        Ui.Refresh();
                        return icons;
                    }
                case "45183b":  // 미하일 라스푸틴 — 공격할 때 아이덴티티에게 피해 1
                    Say("미하일 라스푸틴 (강제 난입): 아이덴티티에게 피해 1점.");
                    DealDamage(Identity, 1, false, "미하일 라스푸틴");
                    Ui.Refresh();
                    return 0;
                default:
                    return 0;
            }
        }

        /// <summary>이 적의 공격이 압살을 가지는가 — 아포칼립스 IV · 바이오모핑(45107) · 바이오모프 형태.</summary>
        public bool W83AttackHasOverkill(Card enemy)
        {
            if (!IsW83Box || enemy == null || enemy.Def == null || IsTextBlanked(enemy)) return false;
            if (enemy.Def.Code == "45102b") return true;                    // 아포칼립스 (IV)
            if (enemy.Def.Code == "45184a" || enemy.Def.Code == "45185a" || enemy.Def.Code == "45186a") return true;   // 바이오모프 형태
            if (enemy.Attachments != null && enemy.Attachments.Any(a => a.Def != null &&
                (a.Def.Code == "45107" || a.Def.Code == "45099") && !IsTextBlanked(a))) return true;   // 바이오모핑 · 아합의 에너지 창
            return false;
        }

        /// <summary>이 적의 공격이 관통을 가지는가 — 슈가맨(45182b) · 아합의 에너지 창(45099) 장착 적.</summary>
        public bool W83AttackHasPiercing(Card enemy)
        {
            if (!IsW83Box || enemy == null || enemy.Def == null) return false;
            if (enemy.Def.Code == "45182b" && !IsTextBlanked(enemy)) return true;
            return enemy.Attachments != null && enemy.Attachments.Any(a => a.Def != null && a.Def.Code == "45099" && !IsTextBlanked(a));
        }

        /// <summary>동적 경호 — 달의 푸른 지대(각 하수인 경호) · 잔혹한 실험(45124) 장착 하수인.</summary>
        public bool W83HasGuard(Card m)
        {
            if (!IsW83Box || m == null || m.Def == null) return false;
            if (m.Attachments != null && m.Attachments.Any(a => a.Def != null && a.Def.Code == "45124" && !IsTextBlanked(a))) return true;
            Card env = W83SettingEnv;
            return env != null && env.Def.Code == "45139" && !IsTextBlanked(env);
        }


        /// <summary>하수인이 플레이에 들어올 때 — 프렐레이트는 선 플레이어와, 유니바이크는 탈출한 뮤턴트 보유자와 교전.</summary>
        public void W83OnMinionEntered(Card m, bool isRevealed)
        {
            if (!IsW83Box || m == null || m.Def == null) return;
            if (m.Def.Code == "45069") W83InfiniteSoldierEntered(m);
            PlayerState first = Players[Math.Max(0, Math.Min(Players.Count - 1, FirstPlayerIndex))];
            if (HasTrait(m, "Prelate") && first != null && !first.Defeated)
            {
                m.EngagedWith = first;
                Say($"{m.Name}: 선 플레이어({first.Label})와 교전합니다.");
            }
            else if (m.Def.Code == "45135" && !IsTextBlanked(m))
            {
                PlayerState holder = Players.FirstOrDefault(pl => pl != null && !pl.Defeated && pl.Identity != null &&
                    pl.Identity.Attachments.Any(a => a.Def != null && a.Def.Code == "45137"));
                if (holder != null)
                {
                    m.EngagedWith = holder;
                    Say($"장갑 유니바이크: '탈출한 뮤턴트'가 장착된 {holder.Label}와 교전합니다.");
                }
            }
            // 다크 라이더스(45117)가 플레이에 있으면 새로 들어온 [[다크 라이더스]] 하수인도 강인함을 얻는다.
            if (HasTrait(m, "Dark Riders") && W83FindSide("45117") != null && !IsTextBlanked(W83FindSide("45117")))
                AddStatus(m, Status.Tough, "강인함");
            Ui.Refresh();
        }

        /// <summary>부가 음모가 플레이에 들어온 뒤 — 다크 라이더스 강인함 부여.</summary>
        public void W83AfterSideSchemeEntered(Card scheme, bool isRevealed)
        {
            if (!IsW83Box || scheme == null || scheme.Def == null) return;
            if (scheme.Def.Code == "45117" && !IsTextBlanked(scheme))
            {
                foreach (Card m in Minions.Where(x => x.Def != null && HasTrait(x, "Dark Riders")).ToList())
                    AddStatus(m, Status.Tough, "강인함");
                Say("다크 라이더스: 각 [[다크 라이더스]] 하수인은 강인함을 얻습니다.");
            }
            Ui.Refresh();
        }

        /// <summary>위협이 놓인 뒤 — 유전자 풀 눈금 갱신(인피니트 병사 체력)과
        /// 고대 의식(45163) 임계 강제 반응. 구간45 E3 — 전용 경로
        /// (W83PlaceRitualThreat)만이 아니라 사이버패스 형태 등 어떤 효과로
        /// 위협이 놓여도 발동해야 하므로 공용 PlaceThreat 훅에서 판정한다.
        /// 강제 반응이라 취소 창을 열지 않는다.</summary>
        public void W83AfterThreatPlaced(Card scheme, int amount, string source)
        {
            if (scheme == null || scheme.Def == null || amount <= 0) return;
            if (IsW83Box && scheme.Def.Code == "45071") W83RefreshInfinites();
            if (scheme.Def.Code == "45163" && !IsTextBlanked(scheme) && scheme.Threat >= 10)
            {
                scheme.Threat -= 5;
                Say($"고대 의식 (강제 반응): 위협 5를 제거하고(남은 {scheme.Threat}) 각 플레이어에게 뒷면 조우 카드 1장.");
                // 웨이브8 검수 — 특정 카드(45165) 복제 생성 금지: 조우 덱 맨 위를 뒷면으로 지급.
                foreach (PlayerState p in Players)
                    if (!p.Defeated) W6DealFacedownEncounter(p, "고대 의식");
                Ui.Refresh();
            }
        }

        /// <summary>
        /// 구간44 E1 — 유전자 풀(45071) 위협이 제거·이동으로 9 미만으로 내려가면
        /// 인피니트 병사(45069)의 체력 +3도 사라진다. 놓을 때만 갱신하던 것을
        /// 빠질 때도 갱신해, 피해가 줄어든 최대 체력 이상이면 격파까지 처리한다
        /// (W83RefreshInfinites의 lethal 판정).
        /// </summary>
        public void W83AfterThreatRemoved(Card scheme, int amount)
        {
            if (scheme == null || scheme.Def == null || amount <= 0) return;
            if (IsW83Box && scheme.Def.Code == "45071") W83RefreshInfinites();
        }

        /// <summary>하수인 암약 위협의 행선지 대체 — 오지맨디아스(45159)는 고대 의식에 놓는다.</summary>
        public bool W83MinionSchemeRedirect(Card m, int schValue)
        {
            if (!IsW83Box || m == null || m.Def == null) return false;
            if (m.Def.Code == "45159" && W83Ritual != null && !IsTextBlanked(m))
            {
                W83PlaceRitualThreat(Math.Max(0, schValue), "오지맨디아스");
                return true;
            }
            return false;
        }

        /// <summary>
        /// 기본 공격한 뒤 — 프렐레이트 보조 무기(45063)·갑옷(45064) 해제와
        /// 황금마·금속 날개의 히어로 반응(선택).
        /// </summary>
        public void W83AfterBasicAttack(Card target)
        {
            if (!IsW83Box || GameEnded || target == null || target.Def == null) return;
            // 45063/45064 — 우누스에게 기본 공격한 뒤 지정 자원 2개를 소비해 버린다.
            if (target.Def.Set == "unus" && Form == Form.Hero)
            {
                foreach (string code in new[] { "45063", "45064" })
                {
                    Card gear = target.Attachments.FirstOrDefault(a => a.Def != null && a.Def.Code == code && !IsTextBlanked(a));
                    if (gear == null) continue;
                    string mix = code == "45063" ? "ep" : "mp";
                    string mixKo = code == "45063" ? "[energy] [physical]" : "[mental] [physical]";
                    var gp = new ChoicePrompt
                    {
                        Title = gear.Name + " (히어로 반응)",
                        Message = $"우누스에게 기본 공격을 했습니다. {mixKo} 자원을 소비해 이 카드를 버릴까요?",
                        Cancelable = true,
                        CancelLabel = "사용하지 않는다",
                        PreviewCode = code
                    };
                    gp.Add("자원을 소비하고 버린다");
                    if (Choose(gp) != 0) continue;
                    var req = new PaymentRequest
                    {
                        Title = gear.Name, CardKo = gear.Def.Ko,
                        Message = mixKo + " 자원을 소비하세요.",
                        Card = gear.Def, Cost = 2, RequireMix = mix, CancelLabel = "취소"
                    };
                    req.Options.AddRange(BuildPaymentOptions(null));
                    PaymentResult pay = Pay(req);
                    if (pay == null || pay.Cancelled || !PaymentMeets(req, pay)) continue;
                    ApplyPayment(pay, 2);
                    DiscardFromPlay(gear, gear.Name);
                    Say($"{Josa.Eul(gear.Name)} 버렸습니다.");
                    if (GameEnded) return;
                }
            }
            // 구간44 P3 — 황금마·금속 날개 반응은 여기서 또 열지 않는다.
            // 기본 공격도 StrikeAndRetaliate 공용 경로(Wave1BAfterHeroStrike)를
            // 지나므로 그쪽에서 이미 제시됐다(45063/45064만 "basic attack" 한정).
            Ui.Refresh();
        }

        /// <summary>
        /// 웨이브8 검수 — 황금마(45090)·금속 날개(45091) 히어로 반응.
        /// 원문은 "After you attack attached villain/Death"라 기본 공격만이 아니라
        /// [[공격]] 이벤트와 (attack) 라벨 능력(업그레이드·아이덴티티 행동 등)으로
        /// 공격한 뒤에도 열린다(RRG Attack (Player Ability Type)). 공용 공격 경로
        /// Wave1BAfterHeroStrike에서 공격마다 제시하고, Strike를 타지 않는
        /// [[공격]] 이벤트의 직접 피해 대상은 W83AfterAttackEvent가 맡는다.
        /// </summary>
        public void W83OfferHorseWing(Card target)
        {
            if (!IsW83Box || GameEnded || target == null || target.Def == null) return;
            if (Form != Form.Hero) return;   // 히어로 반응
            foreach (string code in new[] { "45090", "45091" })
            {
                Card att = target.Attachments.FirstOrDefault(a => a.Def != null && a.Def.Code == code && !IsTextBlanked(a));
                if (att == null) continue;
                var prompt = new ChoicePrompt
                {
                    Title = att.Name + " (히어로 반응)",
                    Message = $"{target.Def.Ko}의 강제 반응을 방금 당신을 공격한 것처럼 해결하고 이 카드를 버릴까요?",
                    Cancelable = true,
                    CancelLabel = "사용하지 않는다",
                    PreviewCode = code
                };
                prompt.Add("해결하고 버린다");
                if (Choose(prompt) == 0)
                {
                    W83HorsemanForcedResponse(target, true);
                    target.Attachments.Remove(att);
                    att.Host = null;
                    ToEncounterDiscard(att);
                    Say($"{Josa.Eul(att.Name)} 버립니다.");
                    // '체력 1 이상으로 취급'이 사라졌으니 체력 0인 기사는 그 자리에서 격파 판정.
                    if (!GameEnded && IsCrewVillain(target) && target.Damage >= target.MaxHp && !W83HorsemanProtected(target))
                        W83HorsemanDefeated(target);
                }
                if (GameEnded) return;
            }
            Ui.Refresh();
        }

        /// <summary>구간44 P3 — 이번 [[공격]] 이벤트에서 공용 경로로 이미 제시한 대상.</summary>
        internal readonly HashSet<Card> W83HorseWingOfferedThisEvent = new HashSet<Card>();

        /// <summary>
        /// 웨이브8 검수 — [[공격]] 이벤트 해결 뒤 황금마·금속 날개 반응 창.
        /// 공격한 적 목록(LastAttackEventTargets)은 Wave1BAfterHeroAttackEvent가 비우므로 그 전에 부른다.
        /// 구간44 P3 — StrikeAndRetaliate를 지난 대상은 공격 직후 이미 제시했으므로
        /// 거절했어도 여기서 다시 묻지 않는다. 직접 피해로만 공격한 대상만 맡는다.
        /// </summary>
        public void W83AfterAttackEvent()
        {
            if (!IsW83Box || GameEnded) return;
            foreach (Card t in LastAttackEventTargets.ToList())
            {
                if (GameEnded) return;
                if (W83HorseWingOfferedThisEvent.Contains(t)) continue;
                W83OfferHorseWing(t);
            }
        }




        /// <summary>
        /// 부스트 카드가 공개된 뒤 값 계산 전에 해결하는 ★부스트(아포칼립스·다크 비스트 구간).
        /// 추가 부스트 아이콘 수를 돌려준다.
        /// </summary>
        public int W83DrawBoostPreResolve(BoostKind kind)
        {
            if (!IsW83Box || GameEnded) return 0;
            int extraIcons = 0;
            foreach (Card b in BoostCards.ToList())
            {
                if (b == null || b.Def == null || _boostPreResolved.Contains(b)) continue;
                string code = b.Def.Code;
                bool mine = code == "45065" || code == "45066" || code == "45070" || code == "45073" ||
                            code == "45092" || code == "45093" || code == "45094" || code == "45095" ||
                            code == "45106" || code == "45107" ||
                            code == "45108" || code == "45110" || code == "45115" || code == "45116" ||
                            code == "45122" || code == "45123" || code == "45128" || code == "45134" ||
                            code == "45140" || code == "45159" || code == "45161" ||   // 45149는 활성화 뒤 공개라 사전 해결 제외(구간45 P2)
                            code == "45162" || code == "45164" || code == "45165" || code == "45177";
                if (!mine) continue;
                _boostPreResolved.Add(b);
                TryMarkResolved("boost:" + b.Uid);
                if (BoostAbilityCanceled(b))
                {
                    Say($"{b.Name}(부스트): 부스트 능력이 취소되어 효과가 없습니다.");
                    continue;
                }
                switch (code)
                {
                    case "45065":   // 인피니트 사냥꾼 — 유전자 풀 위협 2 또는 활성화 적 암약·공격 +2(선택)
                        {
                            var prompt = new ChoicePrompt
                            {
                                Title = "인피니트 사냥꾼 (부스트)",
                                Message = "유전자 풀에 위협 2를 놓거나, 활성화하는 적이 이번 활성화 동안 암약 +2와 공격 +2를 얻습니다.",
                                PreviewCode = "45065",
                                Cancelable = false, CancelLabel = null   // 2026-12-24 — 둘 중 하나를 반드시 고른다
                            };
                            prompt.Add("유전자 풀에 위협 2를 놓는다");
                            prompt.Add("활성화하는 적 암약·공격 +2");
                            if (Choose(prompt) == 0) W83PlaceGenePoolThreat(2, "인피니트 사냥꾼 (부스트)");
                            else { extraIcons += 2; RecordBoostStarIcons(b, 2); Say("인피니트 사냥꾼(부스트): 활성화하는 적이 이번 활성화 동안 암약·공격 +2."); }
                            break;
                        }
                    case "45066":   // 유전자 실험 — 이 카드를 [[인피니트]] 하수인에게 장착
                        {
                            var pool = Minions.Where(x => x.Def != null && HasTrait(x, "Infinite")).ToList();
                            if (pool.Count == 0) { Say("유전자 실험(부스트): 장착할 인피니트 하수인이 없습니다."); break; }
                            Card pick = pool.Count == 1 ? pool[0] : PickCharacter("유전자 실험 (부스트) — 장착할 인피니트 하수인", pool, true);
                            if (pick == null) break;
                            BoostCards.Remove(b);
                            b.Zone = Zone.Play;
                            b.Host = pick;
                            pick.Attachments.Add(b);
                            Say($"유전자 실험(부스트): '{pick.Name}'에게 장착됩니다. (체력 +2)");
                            break;
                        }
                    case "45092": case "45093": case "45094": case "45095":
                        {
                            // 기사 배반 부스트 — 이번 활성화 뒤 그 기사가 부스트 없이 활성화한다.
                            string en = code == "45092" ? "War" : code == "45093" ? "Famine" : code == "45094" ? "Pestilence" : "Death";
                            Card horseman = CrewVillains.FirstOrDefault(v => v != null && v.Def != null && v.Def.En == en);
                            if (horseman != null)
                            {
                                _w83PendingHorsemanBoosts.Add((horseman, Active));
                                Say($"{b.Name}(부스트): 이번 활성화 뒤 {Josa.Iga(horseman.Name)} 부스트 카드 없이 활성화합니다.");
                            }
                            break;
                        }
                    case "45070":   // 약자 도태 — 유전자 풀에 위협 2
                        W83PlaceGenePoolThreat(2, "약자 도태 (부스트)");
                        break;
                    case "45073":   // 전쟁에 지친 — 기절, 이미 기절이면 피해 2
                        if (!Identity.Stunned) AddStatus(Identity, Status.Stunned, "기절");
                        else DealDamage(Identity, 2, false, "전쟁에 지친 (부스트)");
                        break;
                    case "45106": case "45107": case "45108":   // 아포칼립스에게 장착
                    case "45122": case "45123":                 // 다크 비스트에게 장착
                        if (Villain != null)
                        {
                            BoostCards.Remove(b);
                            b.Zone = Zone.Play;
                            b.Host = Villain;
                            Villain.Attachments.Add(b);
                            Say($"{b.Name}(부스트): {Villain.Name}에게 장착됩니다.");
                        }
                        break;
                    case "45110":   // 양 떼 속의 늑대 — 프렐레이트(없으면 아포칼립스)에게 강인함
                        {
                            Card pre = Minions.FirstOrDefault(x => x.Def != null && HasTrait(x, "Prelate"));
                            Card tgt = pre ?? Villain;
                            if (tgt != null) { AddStatus(tgt, Status.Tough, "강인함"); Say($"양 떼 속의 늑대(부스트): {tgt.Name}에게 강인함을 줍니다."); }
                            break;
                        }
                    case "45115": AddStatus(Identity, Status.Stunned, "기절"); break;    // 터스크
                    case "45116": AddStatus(Identity, Status.Confused, "혼란"); break;   // 사이냅스
                    case "45128":   // 프테로사우르스 — 세비지 랜드가 있으면 뒷면 조우 카드로
                        if (W83SettingEnv != null && W83SettingEnv.Def.Code == "45127")
                        {
                            BoostCards.Remove(b);
                            b.Zone = Zone.SetAside;
                            b.FaceDown = true;
                            W97DealFacedownEncounter(Active, b);
                            Say("프테로사우르스(부스트): 뒷면 조우 카드로 받습니다.");
                        }
                        break;
                    case "45134":   // 치안관 — 탈출한 뮤턴트 장착 시 부스트 아이콘 +3
                        if (Identity != null && Identity.Attachments.Any(a => a.Def != null && a.Def.Code == "45137"))
                        {
                            extraIcons += 3;
                            RecordBoostStarIcons(b, 3);   // 구간22 재검수 P1
                            Say("치안관(부스트): '탈출한 뮤턴트'가 장착되어 있어 부스트 아이콘 +3.");
                        }
                        break;
                    case "45140":   // 글래디에이터 — 결투 재판이 있으면 뒷면 조우 카드로
                        if (W83FindSide("45146") != null)
                        {
                            BoostCards.Remove(b);
                            b.Zone = Zone.SetAside;
                            b.FaceDown = true;
                            W97DealFacedownEncounter(Active, b);
                            Say("글래디에이터(부스트): 뒷면 조우 카드로 받습니다.");
                        }
                        break;
                    case "45159":   // 오지맨디아스 — 고대 의식 위협 3 또는 이 카드 부스트 아이콘 +3(선택)
                    case "45162":   // 폭군 숭배 — 고대 의식 위협 3 또는 이 카드 부스트 아이콘 +3(선택)
                        int ritual = W83RitualBoostChoice(b);
                        extraIcons += ritual;
                        RecordBoostStarIcons(b, ritual);   // 구간22 재검수 P1
                        break;
                    case "45161":   // 아카바 일족 광신도 — 고대 의식에 위협 1
                        W83PlaceRitualThreat(1, "아카바 일족 광신도 (부스트)");
                        break;
                    case "45164":   // 아포칼립스의 요원 — 임무 동료에게 피해 1, 추가 부스트 1장
                        {
                            var missionAllies = W83MissionAllies.Where(a => a != null && a.Damage < a.MaxHp).ToList();
                            if (missionAllies.Count > 0)
                            {
                                Card pick = missionAllies.Count == 1 ? missionAllies[0]
                                    : PickCharacter("아포칼립스의 요원 (부스트) — 피해 1점을 줄 임무 동료", missionAllies, true);
                                if (pick != null) DealDamage(pick, 1, false, "아포칼립스의 요원 (부스트)");
                            }
                            Say("아포칼립스의 요원(부스트): 활성화한 적에게 부스트 카드를 1장 더 줍니다.");   // 추가 뽑기는 ExtraBoostCount가 맡는다
                            break;
                        }
                    case "45165":   // 세계적 위기 — 임무 음모 위협 1, 추가 부스트 1장
                        if (W83MissionScheme != null) PlaceThreat(W83MissionScheme, 1, "세계적 위기 (부스트)");
                        Say("세계적 위기(부스트): 활성화한 적에게 부스트 카드를 1장 더 줍니다.");   // 추가 뽑기는 ExtraBoostCount가 맡는다
                        break;
                    case "45177":   // 북미 방파제 — 뒷면 조우 카드로
                        BoostCards.Remove(b);
                        b.Zone = Zone.SetAside;
                        b.FaceDown = true;
                        W97DealFacedownEncounter(Active, b);
                        Say("북미 방파제(부스트): 뒷면 조우 카드로 받습니다.");
                        break;
                }
                if (GameEnded) break;
            }
            Ui.Refresh();
            return extraIcons;
        }

        /// <summary>아이덴티티 본문 무효(역병) 판정.</summary>
        public bool W83IdentityTextBlankedFor(PlayerState p) => p != null && p.W83IdentityBlank;
        public bool W83IdentityTextBlanked => W83IdentityTextBlankedFor(Active);
    }
}
