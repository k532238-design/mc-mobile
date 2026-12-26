using System;
using System.Collections.Generic;
using System.Linq;

namespace MarvelChampionsPC.Engine
{
    /// <summary>
    /// v3.16.1 (Wave 7-2) — 넥스트 에볼루션 시나리오 5종의 카드 밖 규칙.
    ///  · 모록 공성전: 빌런 덱(약탈자 7명 교체) · '패주' 아래 빌런 3명 = 승리 · 노크 카운터 · 몰록 동료
    ///  · 도주 중: 무작위 약탈자 빌런 1명 · '호프를 붙잡은 자' 뒤집기(두 번 격파해야 승리)
    ///  · 저거너트: 모멘텀 카운터 · '저거너트의 투구 ↔ 노출된 저거너트' · 1B 강제 난입
    ///  · 미스터 시니스터: 무작위 2단계 3종(이륙·덩치 키우기·집중) · 초능력 장착 · 3B 호프 공격
    ///  · 스트라이프: 호프 서머스 · '스트라이프의 손아귀 → 살아 있는 폭탄' · 가장 많은 종류 수
    /// 원작 룰북(MC40en NeXt Evolution) 5~18쪽을 그대로 옮겼다.
    /// </summary>
    public sealed partial class Game
    {
        // ══════════════════════════════════════════════════════ 판정

        public bool IsW72Box => Scenario != null && Scenario.Pack == "next_evol";
        public string W72Key => Scenario != null ? Scenario.Key : "";
        public bool IsMorlockSiege => IsW72Box && W72Key == "morlock_siege";
        public bool IsOnTheRun => IsW72Box && W72Key == "on_the_run";
        public bool IsJuggernautScenario => IsW72Box && W72Key == "juggernaut";
        public bool IsSinisterScenario => IsW72Box && W72Key == "mister_sinister";
        public bool IsStryfeScenario => IsW72Box && W72Key == "stryfe";

        /// <summary>약탈자 빌런 7명(모록 공성전 · 도주 중).</summary>
        public static readonly string[] W72MarauderVillainsA =
        {
            "40070a", "40071a", "40072a", "40073a", "40074a", "40075a", "40076a"
        };
        public static readonly string[] W72MarauderVillainsB =
        {
            "40070b", "40071b", "40072b", "40073b", "40074b", "40075b", "40076b"
        };

        /// <summary>플레이 영역의 카드 중 코드로 찾기(모든 플레이어).</summary>
        public Card W72Find(string code) =>
            AllPlay.FirstOrDefault(c => c != null && c.Def != null && c.Def.Code == code);
        public Card W72FindMinion(string code) =>
            Minions.FirstOrDefault(c => c != null && c.Def != null && c.Def.Code == code);
        public Card W72FindSide(string code) =>
            SideSchemes.FirstOrDefault(c => c != null && c.Def != null && c.Def.Code == code);

        /// <summary>'패주' 아래에 놓인 빌런 카드(플레이 영역 밖).</summary>
        public List<Card> W72RoutedVillains
        {
            get
            {
                Card env = W72Find("40081a") ?? W72Find("40081b");
                return env != null ? env.Attachments.ToList() : new List<Card>();
            }
        }
        public int W72VillainsUnderRouted => W72RoutedVillains.Count;

        // ══════════════════════════════════════════════════════ 셋업

        // 구간39 E8·E9 — 전문가 시작 빌런의 '공개될 때'는 메인 음모 1B 공개·시나리오
        // 셋업 뒤에 1회만 해결한다(RRG Appendix II 12b→12c). Game.RunScenarioSetup이
        // 플레이어마다 부르던 것을 여기서 미뤄 둔다.
        private bool _w72ExpertRevealPending;
        public void W72DeferExpertVillainReveal() { _w72ExpertRevealPending = true; }

        /// <summary>구간39 E8 — 시작 위협 배치(V36PlaceMainSchemeStartThreat)가 위협을
        /// 덮어쓰므로, 미뤄 둔 전문가 빌런 공개는 그 뒤에 해결한다.</summary>
        public void W72ResolveExpertVillainReveal()
        {
            if (!_w72ExpertRevealPending) return;
            _w72ExpertRevealPending = false;
            if (!GameEnded && Villain != null) OnVillainRevealed(Villain);
        }

        private void RunW72ScenarioSetup()
        {
            if (!IsW72Box)
            {
                // 시나리오 구성 전수조사 구간7 — NeXt Evolution 모듈러의 Setup 카드는
                // 박스 밖 일반 시나리오에 넣어도 셋업으로 플레이에 있어야 한다.
                W72GeneralModuleSetup();
                return;
            }
            switch (W72Key)
            {
                case "morlock_siege": W72SetupMorlockSiege(); break;
                case "on_the_run": W72SetupOnTheRun(); break;
                case "juggernaut": W72SetupJuggernaut(); break;
                case "mister_sinister": W72SetupSinister(); break;
                case "stryfe": W72SetupStryfe(); break;
            }
            // 전용 셋업이 다루지 않은 Setup 카드(선택 모듈러로 들어온 경우)를 마저 놓는다.
            // 호프는 박스 시나리오마다 전용 셋업/붙잡은 자 뒤집기가 담당하므로 여기서
            // 다시 놓지 않고, 미스터 시니스터의 초능력 세트는 따로 빼 둔 상태라 건드리지 않는다.
            W72GeneralModuleSetup();
            // 캠페인 지시(환경·캠페인 부가 음모·조우 카드)는 시나리오 셋업 뒤에 — 스트라이프의 손아귀처럼
            //  시나리오 셋업이 만든 카드에 위협을 놓는 지시가 있기 때문(룰북은 '시나리오 셋업을 마친 뒤' 지시대로).
            W72CampaignSetup();
            Ui.Refresh();
        }

        /// <summary>
        /// 시나리오 구성 전수조사 구간7 — 호프 서머스(40130, Setup 동료)와
        /// 비행(40151)·괴력(40155)·텔레파시(40159)(Setup·영속, 빌런에게 장착)는
        /// Setup 키워드라 조우 덱에 섞인 채 시작하면 안 된다. 구간8 AoA 모듈러
        /// 일반 셋업(W83GeneralModuleSetup)과 같은 패턴이다. 전용 셋업이 이미
        /// 처리한 카드는 덱에 없으므로 다시 만들지 않는다.
        /// </summary>
        private void W72GeneralModuleSetup()
        {
            Card FindSetupCard(string code)
            {
                Card c = EncounterDeck.FirstOrDefault(x => x.Def != null && x.Def.Code == code)
                      ?? EncounterDiscard.FirstOrDefault(x => x.Def != null && x.Def.Code == code);
                if (c != null) { EncounterDeck.Remove(c); EncounterDiscard.Remove(c); }
                return c;
            }
            // 호프 서머스 모듈러는 어느 시나리오에나 넣을 수 있다(룰북 Hope Summers).
            // NeXt Evolution 박스 시나리오는 전용 셋업이 호프를 다루므로 제외한다.
            if (!IsW72Box && !AllPlay.Any(c => c.Def != null && c.Def.Code == "40130"))
            {
                Card hope = FindSetupCard("40130");
                if (hope != null)
                {
                    hope.Zone = Zone.SetAside;
                    SetAside.Add(hope);   // W72PutHopeIntoPlay가 따로 빼 둔 카드를 꺼내는 경로 재사용
                    W72PutHopeIntoPlay();
                }
            }
            if (IsSinisterScenario || Villain == null) return;
            foreach (string code in new[] { "40151", "40155", "40159" })
            {
                if (Villain.Attachments.Any(a => a.Def != null && a.Def.Code == code)) continue;
                Card power = FindSetupCard(code);
                if (power == null) continue;
                power.Zone = Zone.Play;
                power.Host = Villain;
                Villain.Attachments.Add(power);
                Say($"셋업: '{power.Name}' 장착을 빌런에게 붙입니다. (영속)");
            }
        }

        private void W72Shuffle(List<string> list)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = Rng.Next(i + 1);
                string t = list[i]; list[i] = list[j]; list[j] = t;
            }
        }

        // ─────────────────────────────────────────── 1. 모록 공성전

        /// <summary>빌런 덱(아직 플레이에 나오지 않은 약탈자).</summary>
        public List<string> W72VillainDeck { get; } = new List<string>();

        private void W72SetupMorlockSiege()
        {
            W72VillainDeck.Clear();
            // '패주' 환경 — 표준은 40081a, 전문가는 40081b.
            Card routed = NewCard(Setup.Difficulty == Difficulty.Expert ? "40081b" : "40081a");
            PutEnvironment(routed);
            // '숨어!' 배반과 몰록 동료 4장을 따로 빼 둔다.
            Card hide = EncounterDeck.FirstOrDefault(c => c.Def != null && c.Def.Code == "40080");
            // 웨이브7 검수 B — 모록 공성전 entries에 40080이 없어 셋업에서 찾지 못했다(데이터 오류).
            // 몰록 동료와 같이 없으면 만들어 따로 빼 둔다.
            if (hide == null) hide = NewCard("40080");
            EncounterDeck.Remove(hide);
            hide.Zone = Zone.SetAside;
            SetAside.Add(hide);
            for (int i = 0; i < 4; i++)
            {
                Card m = NewCard("40079");
                m.Zone = Zone.SetAside;
                SetAside.Add(m);
            }
            Shuffle(EncounterDeck);
            // 약탈자 7명을 보지 않고 섞어 빌런 덱을 만든다. 맨 위가 플레이에.
            var pool = new List<string>(Setup.Difficulty == Difficulty.Expert ? W72MarauderVillainsB : W72MarauderVillainsA);
            W72Shuffle(pool);
            if (Villain != null) Play.Remove(Villain);
            string first = pool[0];
            pool.RemoveAt(0);
            W72VillainDeck.AddRange(pool);
            Card v = NewCard(first);
            v.Zone = Zone.Play;
            v.MaxHp = v.Def.Hp * PlayerCount;
            Villain = v;
            VillainStage = 0;
            Say($"셋업: '패주' 환경을 놓고 몰록 동료 4명과 '숨어!'를 따로 빼 둡니다. 첫 빌런: {v.Name} (HP {v.MaxHp})");
            Say("'패주' 아래 빌런이 3명이 되면 플레이어들이 승리합니다. 빌런 덱: " +
                string.Join(" → ", W72VillainDeck.Select(c => CardDatabase.Get(c).Ko)));
            Ui.Animate(AnimKind.BigBanner, null, "모록 공성전!");
            Ui.Sound(SoundKind.Bad);
        }

        /// <summary>모록 공성전 1B 강제 반응 — 빌런 단계 1단계 뒤 노크 카운터.</summary>
        public void W72AfterVillainPhaseStepOne()
        {
            if (GameEnded || !IsW72Box) return;
            if (IsMorlockSiege && MainScheme != null && MainScheme.Def.Code == "40077b")
            {
                MainScheme.Counters++;
                Say($"똑똑: 노크 카운터 {MainScheme.Counters}개 (3개가 되면 2A로 진행)");
                Ui.Animate(AnimKind.Status, MainScheme.Uid, MainScheme.Counters.ToString());
                if (MainScheme.Counters >= 3)
                {
                    Say("노크 카운터 3개 — 단계 2A로 진행합니다.");
                    W72MorlockAdvanceToMassacre(true);
                }
                Ui.Refresh();
                return;
            }
            if (IsStryfeScenario && MainScheme != null && MainScheme.Def.Code == "40166b")
            {
                // 1B 강제 반응: 각 플레이어가 손에서 가장 많은 종류의 카드 수만큼 이곳에 위협.
                foreach (PlayerState p in PlayersInPlayerOrder())
                {
                    if (p.Defeated || GameEnded) continue;
                    using (As(p))
                    {
                        // 웨이브7 검수 C — X 계산 전에 손에서 1장을 버릴 수 있다.
                        if (p.Hand.Count > 0)
                        {
                            var ask = new ChoicePrompt
                            {
                                Title = "걷잡을 수 없는 힘",
                                Message = $"{p.Label}: 위협 X를 계산하기 전에 손에서 카드 1장을 버릴 수 있습니다. (지금 가장 많은 종류 {W72MostCommonTypeCount(p)}장)",
                                PreviewCode = "40166b",
                                CancelLabel = "버리지 않는다"
                            };
                            foreach (Card hc in p.Hand.ToList()) ask.Add(hc.Name, hc);
                            int pick = Choose(ask);
                            if (pick >= 0 && pick < p.Hand.Count)
                            {
                                Card drop = p.Hand[pick];
                                DiscardFromHand(drop);
                                Say($"걷잡을 수 없는 힘: {Josa.Iga(p.Label)} {Josa.QEul(drop.Name)} 버립니다.");
                            }
                        }
                        int x = W72MostCommonTypeCount(p);
                        Say($"걷잡을 수 없는 힘: {p.Label} — 손에서 가장 많은 종류 {x}장 → 위협 {x}");
                        PlaceThreat(MainScheme, x, "걷잡을 수 없는 힘", false, true);
                    }
                }
                Ui.Refresh();
            }
        }

        /// <summary>1B → 2A(뮤턴트 대학살)로 진행. 노크 카운터로 진행됐으면 몰록에게 강인함.</summary>
        public void W72MorlockAdvanceToMassacre(bool byKnock)
        {
            if (GameEnded) return;
            // 2A '공개될 때': 따로 빼 둔 몰록 동료를 각 플레이어 조종으로.
            int perPlayer = PlayerCount == 1 ? 2 : 1;
            foreach (PlayerState p in PlayersInPlayerOrder())
            {
                if (p.Defeated) continue;
                for (int i = 0; i < perPlayer; i++)
                {
                    Card m = SetAside.FirstOrDefault(c => c.Def != null && c.Def.Code == "40079");
                    if (m == null) { m = NewCard("40079"); }
                    else SetAside.Remove(m);
                    m.Zone = Zone.Play;
                    m.Owner = p;
                    m.MaxHp = 5;
                    if (!p.Play.Contains(m)) p.Play.Add(m);
                    if (byKnock) { m.Status |= Status.Tough; m.ToughCards = 1; }
                    Say($"{p.Label}: 몰록 동료 {Josa.QEul(m.Name)} 조종합니다. (동료 한도 제외" +
                        (byKnock ? " · 강인함" : "") + ")");
                }
            }
            // '숨어!' 배반을 조우 덱에 섞는다.
            Card hide = SetAside.FirstOrDefault(c => c.Def != null && c.Def.Code == "40080");
            if (hide != null)
            {
                SetAside.Remove(hide);
                hide.Zone = Zone.EncounterDeck;
                EncounterDeck.Add(hide);
                Shuffle(EncounterDeck);
                Say("'숨어!' 배반을 조우 덱에 섞습니다.");
            }
            // 2B로 전환.
            Card old = MainScheme;
            if (old != null) { Play.Remove(old); old.Zone = Zone.Victory; if (!VictoryDisplay.Contains(old)) VictoryDisplay.Add(old); }
            MainStages.Clear();
            MainStages.Add(new MainStageInfo { Code = "40078b", Threat = 8, Esc = 1, Lose = true });
            MainStageIndex = 0;
            MainScheme = NewCard("40078b");
            MainScheme.Zone = Zone.Play;
            DiscardAttachmentsOnMainSchemeAdvance(old, MainScheme);
            Threat = 0;
            Say($"메인 음모 진행: '{MainScheme.Name}' (임계치 {MainSchemeMax})");
            Ui.ShowSchemeAdvance(MainScheme, "음모 진행!");
            Ui.Refresh();
        }

        /// <summary>모록 공성전 — 빌런 격파를 '패주' 아래로 보내고 다음 빌런을 세운다.</summary>
        public bool W72MorlockVillainDefeated()
        {
            if (GameEnded || !IsMorlockSiege) return false;
            Card env = W72Find("40081a") ?? W72Find("40081b");
            Card dead = Villain;
            if (dead == null) return false;
            // 그 빌런의 토큰·상태·장착물은 다음 빌런으로 넘어가지 않고 버린다(룰북 9쪽).
            Play.Remove(dead);
            dead.Zone = Zone.SetAside;
            dead.Status = 0;
            dead.Counters = 0;
            dead.Damage = 0;
            foreach (Card a in dead.Attachments.ToList())
            {
                dead.Attachments.Remove(a);
                a.Host = null;
                ToEncounterDiscard(a);
            }
            if (env != null)
            {
                dead.Host = env;
                env.Attachments.Add(dead);
            }
            Say($"{Josa.QIga(dead.Name)} 격파되어 '패주' 아래로 갑니다. (격파 {W72VillainsUnderRouted}명)");
            Ui.Animate(AnimKind.Destroy, null, dead.Def.Code);
            if (W72VillainsUnderRouted >= 3)
            {
                Win("'패주' 아래에 약탈자 빌런 3명이 쓰러졌습니다!");
                return true;
            }
            // 다음 빌런을 공개한다 — 같은 이름의 하수인은 버린다.
            if (W72VillainDeck.Count == 0)
            {
                Lose("빌런 덱에 남은 약탈자가 없습니다.");
                return true;
            }
            string next = W72VillainDeck[0];
            W72VillainDeck.RemoveAt(0);
            string title = CardDatabase.Get(next).En;
            foreach (Card m in Minions.Where(x => x.Def != null && string.Equals(x.Def.En, title, StringComparison.OrdinalIgnoreCase)).ToList())
            {
                if (W65PsionicShieldSave(m)) continue;   // 항목10 — 버림 대신 치료
                // 구간38 E15 — 하수인의 장착물도 함께 버려 고아 장착물이 남지 않게 한다.
                DiscardAttachmentsOf(m, "패주");
                Minions.Remove(m);
                m.Zone = Zone.EncounterDiscard;
                EncounterDiscard.Add(m);
                Say($"같은 이름의 하수인 {Josa.QEul(m.Name)} 버립니다.");
            }
            Card nv = NewCard(next);
            nv.Zone = Zone.Play;
            nv.MaxHp = nv.Def.Hp * PlayerCount;
            Villain = nv;
            VillainStage = 0;
            Say($"다음 빌런: {nv.Name} (HP {nv.MaxHp}) — 각 플레이어에게 활성화합니다.");
            Ui.ShowPhaseChange(nv, null, "다음 빌런!");
            if (GameEnded) return true;
            // 그 빌런은 플레이어 순서대로 각 플레이어에게 활성화한다.
            int start = FirstPlayerIndex;
            for (int i = 0; i < PlayerCount && !GameEnded; i++)
            {
                PlayerState p = Players[(start + i) % PlayerCount];
                if (p == null || p.Defeated) continue;
                activatingW72Player = p;
                try
                {
                    using (As(p))
                    {
                        Say($"{Josa.Iga(nv.Name)} {p.Label}에게 활성화합니다.");
                        VillainActivation();
                    }
                }
                finally { activatingW72Player = null; }
                Ui.Refresh();
            }
            return true;
        }

        /// <summary>'패주' 아래 빌런 1명당 보복 1(익스퍼트 환경).</summary>
        public int W72RoutedRetaliate => IsMorlockSiege && W72Find("40081b") is Card routedEnv && !IsTextBlanked(routedEnv)
            ? W72VillainsUnderRouted : 0;   // 구간38 A6

        /// <summary>2B — 몰록 동료가 없으면 패배.</summary>
        public void W72CheckMorlocks()
        {
            if (GameEnded || !IsMorlockSiege) return;
            if (MainScheme == null || MainScheme.Def.Code != "40078b") return;
            if (!W72BoxAllPlay.Any(c => c.Def != null && c.Def.Code == "40079"))
                Lose("플레이 영역에 몰록 동료가 없습니다.");
        }

        /// <summary>모든 플레이어의 플레이 영역(동료 포함).</summary>
        public List<Card> W72BoxAllPlay => AllPlay.Where(c => c != null && c.Def != null).ToList();

        // ─────────────────────────────────────────── 2. 도주 중

        private void W72SetupOnTheRun()
        {
            var pool = new List<string>(Setup.Difficulty == Difficulty.Expert ? W72MarauderVillainsB : W72MarauderVillainsA);
            // 시나리오 구성 전수조사 구간8 — 캠페인 셋업: 모록 공성전에서 격파해
            // 캠페인 로그에 기록된 약탈자 빌런은 게임에서 제거한다(같은 이름
            // 하수인은 조우 덱에 남는다). 빌런을 고르기 전에 후보에서 뺀다.
            if (W72InCampaign && Progress != null)
            {
                var defeated = Progress.NeOf(Setup.HeroKey).MaraudersDefeated;
                if (defeated != null && defeated.Count > 0)
                {
                    var kept = pool.Where(code =>
                        !defeated.Any(t => string.Equals(t, CardDatabase.Get(code).En,
                            StringComparison.OrdinalIgnoreCase))).ToList();
                    if (kept.Count > 0) pool = kept;
                }
            }
            W72Shuffle(pool);
            string pick = pool[0];
            if (Villain != null) Play.Remove(Villain);
            Card v = NewCard(pick);
            v.Zone = Zone.Play;
            v.MaxHp = v.Def.Hp * PlayerCount;
            Villain = v;
            VillainStage = 0;
            // 같은 이름의 하수인과 다른 빌런은 게임에서 제거한다.
            string title = v.Def.En;
            // 구간38 E6 — 셋업 시점 하수인은 조우 덱에 있으므로 덱·버린 더미·따로 빼둔 영역까지 찾는다.
            foreach (Card m in Minions.Concat(EncounterDeck).Concat(EncounterDiscard).Concat(SetAside)
                         .Where(x => x.Def != null && x.Def.Kind == CardType.Minion &&
                                     string.Equals(x.Def.En, title, StringComparison.OrdinalIgnoreCase)).ToList())
            {
                if (Minions.Contains(m) && W65PsionicShieldSave(m)) continue;   // 항목10 — 제거 대신 치료
                Minions.Remove(m); EncounterDeck.Remove(m); EncounterDiscard.Remove(m); SetAside.Remove(m);
                m.Zone = Zone.Removed;
                RemovedFromGame.Add(m);
                Say($"'{m.Name}' 하수인을 게임에서 제거합니다.");
            }
            foreach (string other in W72MarauderVillainsA.Concat(W72MarauderVillainsB))
            {
                if (other == pick) continue;
                Card gone = NewCard(other);
                gone.Zone = Zone.Removed;
                RemovedFromGame.Add(gone);
            }
            // '호프를 붙잡은 자' — 자신만만 면을 위로.
            Card captor = NewCard("40105a");
            captor.Zone = Zone.Play;
            captor.Host = v;
            v.Attachments.Add(captor);
            Say($"셋업: {v.Name} 1명만 등장합니다. '호프를 붙잡은 자'를 붙입니다 — 빌런을 두 번 격파해야 승리합니다.");
            // 1B '도망쳐야 해' 공개될 때 — 각 플레이어가 조우 덱에서 [[약탈자]] 하수인 1명을 찾아 교전.
            foreach (PlayerState p in PlayersInPlayerOrder())
            {
                if (p.Defeated) continue;
                Card found = W72SearchMarauderMinion(p, false);   // 구간38 A4 — 1B는 조우 덱만 탐색, 플레이어가 고른다
                if (found == null) continue;
                using (As(p))
                {
                    found.EngagedWith = p;
                    PutMinion(found, false);
                    Say($"{p.Label}: 약탈자 하수인 {Josa.QIga(found.Name)} 교전 상태로 등장합니다. (도망쳐야 해)");
                }
            }
            Shuffle(EncounterDeck);
            Ui.Animate(AnimKind.BigBanner, null, "도주 중!");
            Ui.Sound(SoundKind.Bad);
        }

        /// <summary>도주 중 — 빌런 격파를 '호프를 붙잡은 자' 뒤집기로 대신한다.</summary>
        public bool W72HopeCaptorIntercept()
        {
            if (GameEnded || !IsOnTheRun || Villain == null) return false;
            Card conf = Villain.Attachments.FirstOrDefault(a => a.Def != null && a.Def.Code == "40105a");
            if (conf == null) return false;
            // 체력을 인쇄 값으로 되돌리고, 뒷면(절박)으로 뒤집는다.
            Card des = NewCard("40105b");
            des.Zone = Zone.Play;
            des.Host = Villain;
            Villain.Attachments.Remove(conf);
            Villain.Attachments.Add(des);
            conf.Host = null;
            conf.Zone = Zone.Removed;
            Villain.Damage = 0;
            Villain.MaxHp = Villain.Def.Hp * PlayerCount;   // 잔존 근사 11 — 40105b +6[per_hero]는 게터 동적 보정
            Say($"호프를 붙잡은 자: {Villain.Name}의 체력을 되돌리고 카드를 뒤집습니다 — '절박' 면. HP {Villain.MaxHp}");
            Ui.Animate(AnimKind.BigBanner, null, "호프를 붙잡은 자!");
            if (GameEnded) return true;
            // '공개될 때': 메인 음모를 단계 2A로 진행한다(취소 불가).
            W72OnTheRunAdvance2A();
            return true;
        }

        private void W72OnTheRunAdvance2A()
        {
            // 2A 공개될 때: 각 플레이어가 조우 덱·버린 더미에서 약탈자 하수인을 찾아 교전.
            foreach (PlayerState p in PlayersInPlayerOrder())
            {
                if (p.Defeated || GameEnded) continue;
                Card found = W72SearchMarauderMinion(p, true);   // 구간38 A4 — 2A는 덱·버린 더미 탐색, 플레이어가 고른다
                if (found == null) continue;
                using (As(p))
                {
                    found.EngagedWith = p;
                    PutMinion(found, false);
                    Say($"{p.Label}: 약탈자 하수인 {Josa.QIga(found.Name)} 교전 상태로 등장합니다.");
                }
            }
            Shuffle(EncounterDeck);   // 구간38 E7 — 2A "(Shuffle.)" 이행
            // 웨이브7 검수 B — 전에는 빌런의 장착물을 돌아 빌런 본인이 강인함을 받지 못했다.
            foreach (Card e in Enemies.ToList())
                if (e != null && HasTrait(e, "Marauder") && !e.Tough && e.Damage < e.MaxHp)
                    AddStatus(e, Status.Tough, "강인함");

            Card old = MainScheme;
            if (old != null) { Play.Remove(old); old.Zone = Zone.Victory; if (!VictoryDisplay.Contains(old)) VictoryDisplay.Add(old); }
            MainStages.Clear();
            MainStages.Add(new MainStageInfo { Code = "40104b", Threat = 9, Esc = 2, Lose = true });
            MainStageIndex = 0;
            MainScheme = NewCard("40104b");
            MainScheme.Zone = Zone.Play;
            DiscardAttachmentsOnMainSchemeAdvance(old, MainScheme);
            // 웨이브7 검수 B — 2A 시작 위협 1[인당]이 빠져 있었다.
            Threat = PlayerCount;
            Say($"메인 음모 진행: '{MainScheme.Name}' (임계치 {MainSchemeMax})");
            Ui.ShowSchemeAdvance(MainScheme, "음모 진행!");
            Ui.Refresh();
        }

        /// <summary>조우 덱(/버린 더미)에서 [[약탈자]] 하수인 1명을 찾는다.
        /// 구간38 A4 — 탐색은 플레이어가 후보 중에서 고른다(1명이면 자동).</summary>
        public Card W72SearchMarauderMinion(PlayerState chooser = null, bool includeDiscard = true)
        {
            var cands = EncounterDeck
                .Where(c => c.Def != null && c.Def.Kind == CardType.Minion && HasTrait(c, "Marauder")).ToList();
            if (includeDiscard)
                cands.AddRange(EncounterDiscard.Where(c => c.Def != null && c.Def.Kind == CardType.Minion && HasTrait(c, "Marauder")));
            if (cands.Count == 0) return null;
            Card found;
            if (cands.Count == 1) found = cands[0];
            else if (chooser != null)
            {
                using (As(chooser)) found = PickSearchCandidate("약탈자 하수인 탐색", cands);
            }
            else found = PickSearchCandidate("약탈자 하수인 탐색", cands);
            if (found == null) return null;
            EncounterDeck.Remove(found);
            EncounterDiscard.Remove(found);
            return found;
        }

        // ─────────────────────────────────────────── 3. 저거너트

        private readonly HashSet<Card> _w72JuggRevealed = new HashSet<Card>();
        public bool W72JuggernautRevealOnce(Card villain)
        {
            return villain != null && _w72JuggRevealed.Add(villain);
        }

        private void W72SetupJuggernaut()
        {
            // '저거너트의 투구'를 빌런에게 장착.
            Card helmet = NewCard("40122a");
            helmet.Zone = Zone.Play;
            helmet.Host = Villain;
            Villain.Attachments.Add(helmet);
            // 웨이브7 검수 B — 일반 모드 1단계(40118) 공개 효과(모멘텀 1 + 강인함)가
            // 셋업에서 호출되지 않았다. 전문가 모드는 OnVillainRevealed가 이미 처리한다.
            if (Setup.Difficulty != Difficulty.Expert && Villain != null &&
                Villain.Def != null && Villain.Def.Code == "40118" && W72JuggernautRevealOnce(Villain))
            {
                W72AddMomentum(1, Villain.Def.Ko + " 공개");
                W72Tough(Villain, Villain.Def.Ko);
            }
            // 호프 서머스를 선 플레이어의 조종으로.
            W72PutHopeIntoPlay();
            Say("셋업: '저거너트의 투구'를 장착하고 호프 서머스를 선 플레이어 조종으로 놓습니다.");
            Ui.Animate(AnimKind.BigBanner, null, "저거너트!");
            Ui.Sound(SoundKind.Bad);
        }

        /// <summary>호프 서머스(40130)를 선 플레이어 조종으로 플레이에 놓는다.</summary>
        public Card W72Hope { get; private set; }

        public void W72PutHopeIntoPlay()
        {
            Card hope = SetAside.FirstOrDefault(c => c.Def != null && c.Def.Code == "40130");
            if (hope == null) hope = EncounterDeck.FirstOrDefault(c => c.Def != null && c.Def.Code == "40130");
            if (hope == null) hope = NewCard("40130");
            else
            {
                SetAside.Remove(hope);
                EncounterDeck.Remove(hope);
            }
            PlayerState fp = Players[Math.Max(0, Math.Min(Players.Count - 1, FirstPlayerIndex))];
            hope.Zone = Zone.Play;
            hope.Owner = fp;
            hope.MaxHp = 3;
            if (!fp.Play.Contains(hope)) fp.Play.Add(hope);
            W72Hope = hope;
            Say($"{fp.Label}: 호프 서머스를 조종합니다. (동료 한도 제외)");
        }

        /// <summary>모멘텀 카운터 — 빌런 위의 카운터. 저거너트 단계가 바뀌어도 이어진다.</summary>
        public int W72Momentum => IsJuggernautScenario && Villain != null ? Villain.Counters : 0;

        public void W72AddMomentum(int n, string source)
        {
            if (Villain == null || n <= 0) return;
            Villain.Counters += n;
            Say($"{source}: 저거너트에게 모멘텀 카운터 {n}개 (합계 {Villain.Counters})");
            Ui.Animate(AnimKind.Status, Villain.Uid, Villain.Counters.ToString());
        }

        /// <summary>저거너트의 모멘텀 공격력 보정.</summary>
        public int W72VillainAtkBonus()
        {
            if (!IsW72Box || Villain == null) return 0;
            int v = 0;
            if (IsJuggernautScenario) v += Villain.Counters;
            // 웨이브7 검수 C — 스트라이프: 공격 대상 플레이어 손패 가장 많은 종류 수만큼 +X.
            if (Villain.Def != null && (Villain.Def.Code == "40163" || Villain.Def.Code == "40164" || Villain.Def.Code == "40165"))
                v += W72MostCommonTypeCount(Active);
            // 40152 공중 폭격: [[비행]]이 아닌 캐릭터를 공격할 때 +1 (대상은 활성 아이덴티티/호프 기준).
            if (Villain.Attachments.Any(a => a.Def != null && a.Def.Code == "40152" && !IsTextBlanked(a)))
            {
                bool targetAerial = W72VillainAttackHitsHope()
                    ? HasTrait(W72Hope, "Aerial")
                    : (Active != null && Active.Aerial);
                if (!targetAerial) v += 1;
            }
            return v;
        }

        /// <summary>
        /// 웨이브7 감사 B — 공중 폭격(40152) +1 ATK의 방어자 기준 보정량.
        /// VillainAtk는 방어자 선언 전에 활성 아이덴티티(또는 호프) 기준으로 계산되므로,
        /// 동료가 방어하거나 동료가 직접 대상이면 실제 공격 대상의 [[비행]] 여부로 다시 맞춘다.
        /// (보복 무시는 VillainPhase의 방어자 기준 판정이 이미 처리한다.)
        /// </summary>
        public int W72AerialBombardmentDelta(Card src, Card nowChar, PlayerState origTarget)
        {
            if (src == null || src != Villain || Villain == null) return 0;
            if (!Villain.Attachments.Any(a => a.Def != null && a.Def.Code == "40152" && !IsTextBlanked(a))) return 0;
            bool wasAerial = W72VillainAttackHitsHope()
                ? (W72Hope != null && HasTrait(W72Hope, "Aerial"))
                : (origTarget != null && origTarget.Aerial);
            Card target = nowChar ?? (origTarget != null ? origTarget.Identity : Identity);
            if (target == null) return 0;
            PlayerState owner = Players.FirstOrDefault(p => p != null && p.Identity == target);
            bool nowAerial = HasTrait(target, "Aerial") || (owner != null && owner.Aerial);
            return (nowAerial ? 0 : 1) - (wasAerial ? 0 : 1);
        }

        /// <summary>'기세' — 모멘텀 카운터 수만큼 보복.</summary>
        public int W72RetaliateBonus(Card c)
        {
            if (c == null || c.Def == null) return 0;
            // 웨이브7 검수 C — 40159 텔레파시 보복 1 (데이터 retaliate 없음).
            if (c.Attachments.Any(a => a.Def != null && a.Def.Code == "40159" && !IsTextBlanked(a))) return 1;
            // 구간38 E11 — 중화기(40090)는 모듈러라 박스 밖 시나리오에서도 보복 2가 적용된다.
            int heavy = c.Attachments.Any(a => a.Def != null && a.Def.Code == "40090" && !IsTextBlanked(a)) ? 2 : 0;
            if (!IsW72Box) return heavy;
            int v = heavy;
            if (IsJuggernautScenario && c == Villain && Villain.Attachments.Any(a => a.Def != null && a.Def.Code == "40123" && !IsTextBlanked(a)))   // 구간39 A5
                v += Villain.Counters;
            if (IsMorlockSiege && c == Villain) v += W72RoutedRetaliate;
            return v;
        }

        /// <summary>'저거너트의 투구' ↔ '노출된 저거너트' 뒤집기.</summary>
        public void W72FlipHelmet(bool expose)
        {
            if (Villain == null || !IsJuggernautScenario) return;
            string from = expose ? "40122a" : "40122b";
            string to = expose ? "40122b" : "40122a";
            Card cur = Villain.Attachments.FirstOrDefault(a => a.Def != null && a.Def.Code == from);
            if (cur == null) return;
            Card next = NewCard(to);
            next.Zone = Zone.Play;
            next.Host = Villain;
            Villain.Attachments.Remove(cur);
            Villain.Attachments.Add(next);
            cur.Host = null;
            cur.Zone = Zone.Removed;
            Say(expose ? "저거너트의 투구가 벗겨졌습니다 — '노출된 저거너트'!" : "저거너트가 투구를 다시 썼습니다.");
            Ui.Animate(AnimKind.Attach, Villain.Uid, to);
            Ui.Refresh();
        }

        /// <summary>1B 강제 난입 — 완료될 대신 위협 제거·투구 뒤집기·모멘텀·각 플레이어 공격.</summary>
        public bool W72JuggernautSchemeInterrupt()
        {
            if (GameEnded || !IsJuggernautScenario) return false;
            if (MainScheme == null || MainScheme.Def.Code != "40121b") return false;
            Say("막을 수 없는 저거너트: 이 음모는 완료되지 않습니다 — 위협을 모두 제거합니다.");
            Threat = 0;
            // 웨이브7 검수 B — 본문은 "노출된 저거너트(40122b)가 장착돼 있으면 뒤집어라"(→투구)인데
            // 전에는 투구가 있으면 노출로 뒤집어 방향이 반대였다.
            if (Villain != null && Villain.Attachments.Any(a => a.Def != null && a.Def.Code == "40122b"))
                W72FlipHelmet(false);
            W72AddMomentum(1, "막을 수 없는 저거너트");
            for (int i = 0; i < PlayerCount && !GameEnded; i++)
            {
                PlayerState p = Players[(FirstPlayerIndex + i) % PlayerCount];
                if (p == null || p.Defeated) continue;
                using (As(p))
                {
                    Say($"저거너트가 {p.Label}에게 돌진합니다. (일상 형태여도 공격)");
                    VillainAttacks("막을 수 없는 저거너트");
                }
            }
            Ui.Refresh();
            return true;
        }

        // 웨이브7 검수 B — 키워드 '부여'(침착·완강·경호)는 인쇄 키워드 파서로는 잡히지 않는다.
        /// <summary>침착 부여: 한계까지 몰린(40083) 빌런 · 도주 중 1B/2B 약탈자 하수인 · 2B 전문가 빌런.</summary>
        public bool W72IsSteady(Card c)
        {
            if (c == null || c.Def == null) return false;
            // 한계까지 몰린(40083): '패주' 아래 빌런이 정확히 1명일 때만 침착
            if (c == Villain && W72VillainsUnderRouted == 1 &&
                Villain.Attachments.Any(a => a.Def != null && a.Def.Code == "40083" && !IsTextBlanked(a))) return true;   // 구간38 A6
            if (c == Villain && Villain.Attachments.Any(a => a.Def != null && a.Def.Code == "40155" && !IsTextBlanked(a))) return true;   // 웨이브7 검수 C 괴력 침착
            if (Minions.Contains(c) && HasTrait(c, "Marauder") && MainScheme != null && !IsTextBlanked(MainScheme) &&
                (MainScheme.Def.Code == "40103b" || MainScheme.Def.Code == "40104b")) return true;   // 구간38 A6
            if (c == Villain && MainScheme != null && MainScheme.Def.Code == "40104b" && !IsTextBlanked(MainScheme) &&
                Villain.Def.Code.Length == 6 && Villain.Def.Code[5] == 'b') return true;
            return false;
        }

        /// <summary>완강 부여: 한계까지 몰린(40083) 빌런 · 저거너트 투구(40122a).</summary>
        public bool W72IsStalwart(Card c)
        {
            if (c == null || c.Def == null || c != Villain) return false;
            // 한계까지 몰린(40083): 정확히 2명일 때만 완강
            if (W72VillainsUnderRouted == 2 &&
                Villain.Attachments.Any(a => a.Def != null && a.Def.Code == "40083" && !IsTextBlanked(a))) return true;   // 구간38 A6
            if (MainScheme != null && MainScheme.Def.Code == "40167b" &&
                (Villain.Def.Code == "40163" || Villain.Def.Code == "40164" || Villain.Def.Code == "40165"))
                return true;   // 웨이브7 검수 C 운명에 맡겨라 — 스트라이프 완강
            return Villain.Attachments.Any(a => a.Def != null && a.Def.Code == "40122a" && !IsTextBlanked(a));   // 구간39 A5
        }

        /// <summary>경호 부여: 도주 중 2B(40104b)의 [[약탈자]] 하수인.</summary>
        public bool W72HasGuard(Card c)
        {
            return c != null && Minions.Contains(c) && HasTrait(c, "Marauder") &&
                   MainScheme != null && MainScheme.Def.Code == "40104b" && !IsTextBlanked(MainScheme);   // 구간38 A6
        }

        /// <summary>뮤턴트 사냥꾼(40101)이 있으면 [[약탈자]] 하수인은 신속을 얻는다.</summary>
        public bool W72MarauderQuickstrike(Card c)
        {
            return c != null && HasTrait(c, "Marauder") &&
                   SideSchemes.Any(x => x.Def != null && x.Def.Code == "40101" && !IsTextBlanked(x));   // 구간38 A6
        }

        /// <summary>사이토락의 화신(40129) — 전문가 모드 선동 1(데이터에 incite가 없다).</summary>
        public int W72InciteBonus(Card c)
        {
            if (c == null || c.Def == null || c.Def.Code != "40129" || IsTextBlanked(c)) return 0;   // 구간39 A5
            return Setup.Difficulty == Difficulty.Expert ? 1 : 0;
        }

        /// <summary>순수한 힘(40109) 조건부 아이콘 — 블록버스터가 있으면 위기, 키메라가 있으면 증폭.</summary>
        public bool W72PurePowerCrisis()
        {
            if (!SideSchemes.Any(x => x.Def != null && x.Def.Code == "40109" && !IsTextBlanked(x))) return false;   // 구간39 A5
            return Enemies.Any(e => e != null && e.Def != null &&
                (e.Def.Code.StartsWith("40071") || e.Def.Code == "40095"));
        }

        public int W72PurePowerAmplify()
        {
            if (!SideSchemes.Any(x => x.Def != null && x.Def.Code == "40109" && !IsTextBlanked(x))) return 0;   // 구간39 A5
            return Enemies.Any(e => e != null && e.Def != null &&
                (e.Def.Code.StartsWith("40072") || e.Def.Code == "40096")) ? 1 : 0;
        }

        /// <summary>데이터에 빠진 위기/증폭 아이콘 보정(40086 증폭 · 40087 위기 · 40093 증폭).</summary>
        public bool W72SchemeCrisisDataFix(Card scheme)
        {
            // 웨이브7 검수 C — 40168a·40168b 위기 아이콘이 데이터에 없다(카드 이미지 확인).
            // 구간39 T3 — 40146은 cards.json crisis:1로 옮겨 코드 보정에서 뺐다.
            return scheme != null && scheme.Def != null &&
                   (scheme.Def.Code == "40087" ||
                    scheme.Def.Code == "40168a" || scheme.Def.Code == "40168b");
        }

        public int W72SchemeAmplifyDataFix()
        {
            // 웨이브7 감사 B — 40202 압박도 인쇄 증폭 아이콘이 데이터에 없다(실물 이미지 확인).
            // 기존 40086·40093과 같은 코드 보정으로 통일한다(cards.json에 amplify를 넣으면 이중 계산).
            return SideSchemes.Count(x => x.Def != null &&
                (x.Def.Code == "40086" || x.Def.Code == "40093" || x.Def.Code == "40202"));
        }

        /// <summary>노출된 저거너트(40122b) 강제 반응 — 암약한 뒤 모멘텀 1 + 투구로 뒤집기.</summary>
        public void W72AfterVillainSchemed()
        {
            if (GameEnded || !IsJuggernautScenario || Villain == null) return;
            if (!Villain.Attachments.Any(a => a.Def != null && a.Def.Code == "40122b" && !IsTextBlanked(a))) return;   // 구간39 A5
            Say("노출된 저거너트: 암약한 뒤 모멘텀 카운터 1개를 놓고 뒤집습니다.");
            W72AddMomentum(1, "노출된 저거너트");
            W72FlipHelmet(false);
        }

        /// <summary>방어한 뒤 반응: 애용 무기(40107) 피해 없이 방어하면 버리기 ·
        /// 기세 축적(40124) 저거너트 공격을 방어하면 위협 1 제거.</summary>
        public void W72AfterHeroDefended(Card attacker)
        {
            if (GameEnded || attacker == null) return;
            Card weapon = attacker.Attachments.FirstOrDefault(a => a.Def != null && a.Def.Code == "40107" && !IsTextBlanked(a));   // 구간39 A5
            if (weapon != null && LastAttackDamagedCharacter != Identity)
            {
                var ask = new ChoicePrompt { Title = "애용 무기", Message = "피해를 받지 않고 방어했습니다. '애용 무기'를 버릴까요?", Cancelable = true };
                ask.Add("버린다");
                ask.Add("그만둔다");
                if (Choose(ask) == 0)
                {
                    attacker.Attachments.Remove(weapon);
                    weapon.Host = null;
                    ToEncounterDiscard(weapon);
                    Say("애용 무기를 버립니다.");
                }
            }
            Card momentum = SideSchemes.FirstOrDefault(x => x.Def != null && x.Def.Code == "40124" && !IsTextBlanked(x));   // 구간39 A5
            if (momentum != null && attacker == Villain && IsJuggernautScenario)
            {
                var ask = new ChoicePrompt { Title = "기세 축적", Message = "저거너트의 공격을 방어했습니다. '기세 축적'에서 위협 1개를 제거할까요?", Cancelable = true };
                ask.Add("제거한다");
                ask.Add("그만둔다");
                if (Choose(ask) == 0) RemoveThreat(momentum, 1, "기세 축적");
            }
            Ui.Refresh();
        }

        // ─────────────────────────────────────────── 4. 미스터 시니스터

        /// <summary>무작위로 고르지 않은 2단계(2B 코드) — 두 번 완료하면 3A로.</summary>
        public string W72SinisterOtherStage { get; private set; } = "";
        public bool W72SinisterSecondStageDone { get; private set; }

        private void W72SetupSinister()
        {
            W72SinisterSecondStageDone = false;
            // 비행·괴력·텔레파시 세트는 셋업에서 따로 빼 둔다(2B 공개 때 장착 1장을 붙이고 나머지를 섞는다).
            foreach (string code in new[] { "40151", "40155", "40159", "40152", "40153", "40154",
                                            "40156", "40157", "40158", "40160", "40161", "40162" })
            {
                foreach (Card c in EncounterDeck.Where(x => x.Def != null && x.Def.Code == code).ToList())
                {
                    EncounterDeck.Remove(c);
                    c.Zone = Zone.SetAside;
                    SetAside.Add(c);
                }
                if (!SetAside.Any(c => c.Def != null && c.Def.Code == code))
                {
                    Card c = NewCard(code);
                    c.Zone = Zone.SetAside;
                    SetAside.Add(c);
                }
            }
            Shuffle(EncounterDeck);
            W72PutHopeIntoPlay();
            // 1B 공개: 2단계 3장 중 1장을 무작위로 게임에서 제거하고, 무작위 2A로 진행한다.
            var stages = new List<string> { "40140b", "40141b", "40142b" };
            W72Shuffle(stages);
            string remove = stages[0];
            string pick = stages[1];
            W72SinisterOtherStage = stages[2];
            {
                Card goneStage = NewCard(remove);
                goneStage.Zone = Zone.Removed;
                RemovedFromGame.Add(goneStage);
            }
            Say($"시니스터의 의도: 단계 {Josa.QEul(CardDatabase.Get(remove).Ko)} 게임에서 제거하고 {Josa.QEuro(CardDatabase.Get(pick).Ko)} 진행합니다.");
            MainStages.Clear();
            MainStages.Add(new MainStageInfo { Code = "40139b", Threat = 0, Esc = 0, NoThreshold = true });
            MainStages.Add(new MainStageInfo { Code = pick, Threat = 5, Esc = 2 });
            MainStages.Add(new MainStageInfo { Code = "40143b", Threat = 7, Esc = 1, Lose = true });
            MainStageIndex = 1;   // 1B는 즉시 2A로 넘어간다 — 지금 단계는 2B(인덱스 1).
            W72SinisterReveal2A(pick);
            Ui.Animate(AnimKind.BigBanner, null, "미스터 시니스터!");
            Ui.Sound(SoundKind.Bad);
        }

        /// <summary>2B 공개 — 대응하는 초능력 장착을 붙이고 나머지 세트를 조우 덱에 섞는다.</summary>
        private void W72SinisterReveal2A(string bCode)
        {
            if (GameEnded) return;
            string attach = null, setName = null;
            switch (bCode)
            {
                case "40140b": attach = "40151"; setName = "비행"; break;
                case "40141b": attach = "40155"; setName = "괴력"; break;
                case "40142b": attach = "40159"; setName = "텔레파시"; break;
            }
            Card old = MainScheme;
            if (old != null && old.Def.Code != bCode) { Play.Remove(old); old.Zone = Zone.Victory; if (!VictoryDisplay.Contains(old)) VictoryDisplay.Add(old); }
            MainScheme = NewCard(bCode);
            MainScheme.Zone = Zone.Play;
            DiscardAttachmentsOnMainSchemeAdvance(old, MainScheme);
            Threat = PlayerCount;   // 웨이브7 검수 C — 2B 시작 위협 1[인당]
            Say($"메인 음모 진행: '{MainScheme.Name}' (시작 위협 {Threat}, 임계치 {MainSchemeMax})");
            if (attach != null && Villain != null && !Villain.Attachments.Any(a => a.Def != null && a.Def.Code == attach))
            {
                Card power = SetAside.FirstOrDefault(c => c.Def != null && c.Def.Code == attach) ?? NewCard(attach);
                SetAside.Remove(power);
                power.Zone = Zone.Play;
                power.Host = Villain;
                Villain.Attachments.Add(power);
                Say($"{setName} 장착 {Josa.QEul(power.Name)} 미스터 시니스터에게 붙입니다.");
                // 나머지 세트를 조우 덱에 섞는다.
                var rest = SetAside.Where(c => c.Def != null && c.Def.Set == CardDatabase.Get(attach).Set).ToList();
                foreach (Card c in rest)
                {
                    SetAside.Remove(c);
                    c.Zone = Zone.EncounterDeck;
                    EncounterDeck.Add(c);
                }
                if (rest.Count > 0) { Shuffle(EncounterDeck); Say($"{setName} 세트 {rest.Count}장을 조우 덱에 섞습니다."); }
            }
            Ui.ShowSchemeAdvance(MainScheme, "음모 진행!");
            Ui.Refresh();
        }

        /// <summary>2B 완료 — 남은 2A가 있으면 그쪽으로, 없으면 3A로.</summary>
        public bool W72SinisterSchemeCompleted()
        {
            if (GameEnded || !IsSinisterScenario) return false;
            if (MainStageIndex != 1) return false;
            string cur = MainScheme != null ? MainScheme.Def.Code : "";
            if (cur != "40140b" && cur != "40141b" && cur != "40142b") return false;
            if (!W72SinisterSecondStageDone && !string.IsNullOrEmpty(W72SinisterOtherStage))
            {
                W72SinisterSecondStageDone = true;
                MainStages[1] = new MainStageInfo { Code = W72SinisterOtherStage, Threat = 5, Esc = 2 };
                Say($"'시니스터의 실험' 완료 — 다른 실험 {Josa.QEuro(CardDatabase.Get(W72SinisterOtherStage).Ko)} 진행합니다.");
                W72SinisterReveal2A(W72SinisterOtherStage);
                return true;
            }
            // 3A로 진행.
            Card old = MainScheme;
            if (old != null) { Play.Remove(old); old.Zone = Zone.Victory; if (!VictoryDisplay.Contains(old)) VictoryDisplay.Add(old); }
            MainStages.Clear();
            MainStages.Add(new MainStageInfo { Code = "40143b", Threat = 7, Esc = 1, Lose = true });
            MainStageIndex = 0;
            MainScheme = NewCard("40143b");
            MainScheme.Zone = Zone.Play;
            DiscardAttachmentsOnMainSchemeAdvance(old, MainScheme);
            Threat = 0;
            Say("시니스터의 최후 — 미스터 시니스터가 호프를 노립니다.");
            // 3A 공개될 때: 각 플레이어에게 뒷면 조우 카드 1장.
            foreach (PlayerState p in PlayersInPlayerOrder())
            {
                if (p.Defeated || GameEnded) continue;
                Wave3GiveFacedownEncounter(p, "시니스터의 최후 (3A)");
            }
            Ui.ShowSchemeAdvance(MainScheme, "음모 진행!");
            Ui.Refresh();
            return true;
        }

        /// <summary>3B — 시니스터가 공격할 때 대신 호프를 공격한다.</summary>
        public bool W72VillainAttackHitsHope()
        {
            if (GameEnded || !IsSinisterScenario || Villain == null) return false;
            if (MainScheme == null || MainScheme.Def.Code != "40143b") return false;
            return W72HopeAlive;
        }

        public bool W72HopeAlive => W72Hope != null && AllPlay.Contains(W72Hope) && W72Hope.Damage < W72Hope.MaxHp;

        // ─────────────────────────────────────────── 5. 스트라이프

        private void W72SetupStryfe()
        {
            W72PutHopeIntoPlay();
            // '스트라이프의 손아귀'를 공개한다(영속 · 방해 6[per_hero]).
            Card grasp = NewCard("40168a");
            PutSideScheme(grasp, "셋업", false);
            Say("셋업: '스트라이프의 손아귀'를 공개합니다. 호프는 스트라이프만 공격하고 이 음모에만 저지할 수 있습니다.");
            Ui.Animate(AnimKind.BigBanner, null, "스트라이프!");
            Ui.Sound(SoundKind.Bad);
        }

        /// <summary>스트라이프의 손아귀 → 살아 있는 폭탄.</summary>
        public bool W72FlipGraspToBomb()
        {
            if (GameEnded || !IsStryfeScenario) return false;
            Card grasp = W72FindSide("40168a");
            if (grasp == null) return false;
            int threat = grasp.Threat;
            SideSchemes.Remove(grasp);
            Play.Remove(grasp);
            grasp.Zone = Zone.Removed;
            Card bomb = NewCard("40168b");
            PutSideScheme(bomb, "살아 있는 폭탄", false);
            // 웨이브7 확인 필요 7 — 인쇄 시작 위협 3에 손아귀에서 이전된 위협을 더한다
            // (큰 쪽만 남기는 게 아니다).
            bomb.Threat += threat;
            Say($"스트라이프의 손아귀: 카드를 뒤집어 '살아 있는 폭탄'을 공개합니다. (위협 {bomb.Threat}, 승리 1)");
            Ui.Animate(AnimKind.BigBanner, null, "살아 있는 폭탄!");
            if (GameEnded) return true;
            // '공개될 때': 메인 음모를 단계 2A로 진행한다(취소 불가).
            Card old = MainScheme;
            if (old != null) { Play.Remove(old); old.Zone = Zone.Victory; if (!VictoryDisplay.Contains(old)) VictoryDisplay.Add(old); }
            MainStages.Clear();
            MainStages.Add(new MainStageInfo { Code = "40167b", Threat = 8, Esc = 1, Lose = true });
            MainStageIndex = 0;
            MainScheme = NewCard("40167b");
            MainScheme.Zone = Zone.Play;
            DiscardAttachmentsOnMainSchemeAdvance(old, MainScheme);
            Threat = 0;
            Say($"메인 음모 진행: '{MainScheme.Name}' (임계치 {MainSchemeMax})");
            Ui.ShowSchemeAdvance(MainScheme, "음모 진행!");
            Ui.Refresh();
            return true;
        }

        /// <summary>살아 있는 폭탄이 있는 동안 스트라이프는 격파될 수 없다.</summary>
        public bool W72StryfeImmune => IsStryfeScenario && W72FindSide("40168b") != null;

        /// <summary>손에서 가장 많은 종류의 카드 수(동률이면 가장 큰 값).</summary>
        public int W72MostCommonTypeCount(PlayerState p)
        {
            if (p == null) return 0;
            var counts = new Dictionary<CardType, int>();
            foreach (Card c in p.Hand)
            {
                if (c == null || c.Def == null) continue;
                CardType t = c.Def.Kind;
                counts[t] = counts.TryGetValue(t, out int n) ? n + 1 : 1;
            }
            return counts.Count == 0 ? 0 : counts.Values.Max();
        }

        // ══════════════════════════════════════════════════════ 공통(호프)

        /// <summary>호프 서머스가 플레이를 떠나면 플레이어들이 패배한다.</summary>
        public void W72CheckHope()
        {
            if (GameEnded || !IsW72Box) return;
            if (!IsJuggernautScenario && !IsSinisterScenario && !IsStryfeScenario) return;
            if (W72Hope == null) return;
            if (AllPlay.Contains(W72Hope) && W72Hope.Damage < W72Hope.MaxHp) return;
            Lose("호프 서머스가 플레이를 떠났습니다.");
        }

        /// <summary>호프 서머스의 기본 저지·공격 = 조종하는 히어로의 값.</summary>
        public int W72HopeStat(bool attack)
        {
            PlayerState owner = W72Hope != null ? W72Hope.Owner : null;
            if (owner == null || owner.Identity == null) return 0;
            return attack ? owner.HeroAtk : owner.HeroThw;
        }

        /// <summary>몰록/호프 — 공격 대상이 될 때 대신 맞는 동료. 지금 활성 플레이어의 조종만.</summary>
        public Card W72InterceptAllyForAttack()
        {
            if (IsMorlockSiege)
            {
                // 구간38 A1 — 몰록이 여럿이면 조종자가 대신 맞을 몰록을 고른다.
                var morlocks = AllPlay.Where(c => c.Def != null && c.Def.Code == "40079" && c.Owner == Active && !IsTextBlanked(c)).ToList();
                return W72PickMorlock(morlocks, "몰록 — 대신 공격받을 몰록");
            }
            return null;
        }

        /// <summary>구간38 A1/A2 — 몰록 후보 중 하나를 고른다(1명이면 자동).</summary>
        public Card W72PickMorlock(List<Card> cands, string title)
        {
            if (cands == null || cands.Count == 0) return null;
            if (cands.Count == 1) return cands[0];
            return PickCharacter(title, cands, true) ?? cands[0];
        }

        // ══════════════════════════════════════════════════════ 공격 가로채기용

        private PlayerState activatingW72Player;

        /// <summary>'호프를 붙잡은 자' — 약탈자 하수인과 교전 중이면 공격 대신 암약.</summary>
        public bool W72VillainMustSchemeInstead()
        {
            if (GameEnded || Villain == null) return false;
            // 구간38 P1 — 기절한 빌런은 공격하려 하지 않으므로 암약으로 대체하지 않는다.
            // 기절 제거가 먼저다(스파이럴 도주·은신 슈트 등 다른 암약 대체와 통일).
            if (Villain.Stunned) return false;
            // 웨이브7 검수 C — 40146 순간이동으로 사라짐: 시니스터가 공격하려 할 때 대신 암약.
            if (SideSchemes.Any(x => x.Def != null && x.Def.Code == "40146" && !IsTextBlanked(x))) return true;
            if (!IsOnTheRun) return false;
            bool captor = Villain.Attachments.Any(a => a.Def != null &&
                (a.Def.Code == "40105a" || a.Def.Code == "40105b") && !IsTextBlanked(a));
            if (!captor) return false;
            return Minions.Any(m => m.Def != null && m.EngagedWith == Active && HasTrait(m, "Marauder"));
        }

        /// <summary>미스터 시니스터 (I~III) — 상태 카드가 놓인 뒤 메인 음모에 위협.</summary>
        private readonly HashSet<Card> _w72RangeRevealed = new HashSet<Card>();
        /// <summary>구간39 E8·E9 — 40137·40138·40164 공개 효과는 빌런당 1회만
        /// (핸들러가 인원수·각 플레이어를 스스로 처리한다).</summary>
        public bool W72RangeRevealOnce(Card villain)
        {
            return villain != null && _w72RangeRevealed.Add(villain);
        }

        public void W72AfterStatusOnVillain(Card target, Status st)
        {
            if (GameEnded || !IsSinisterScenario || target == null || Villain == null) return;
            if (IsTextBlanked(Villain)) return;   // 구간39 A5
            if (target != Villain) return;
            if (st != Status.Stunned && st != Status.Confused && st != Status.Tough) return;
            int threat = 1;
            if (Villain.Def.Code == "40137") threat = 2;
            else if (Villain.Def.Code == "40138") threat = 3;
            Say($"미스터 시니스터: 상태 카드가 놓여 메인 음모에 위협 {threat}을 놓습니다.");
            PlaceThreat(MainScheme, threat, "미스터 시니스터", false);
        }

        /// <summary>관통 부여 — 애용 무기(40107) 장착 적 · 램로드(40114) 공격/★부스트 · 약탈자 B면.</summary>
        public bool W72AttackPiercing(Card attacker)
        {
            if (attacker == null || attacker.Def == null) return false;
            if (attacker.Attachments.Any(a => a.Def != null && a.Def.Code == "40107" && !IsTextBlanked(a))) return true;   // 구간39 A5
            // 웨이브7 검수 B — 램로드 본문 관통이 빠져 있었고, ★부스트 플래그는 지워지지 않아
            // 이후 모든 공격이 관통이 됐다. 부스트 카드 존재로 판정한다.
            if (attacker.Def.Code == "40114" && !IsTextBlanked(attacker)) return true;
            // 구간39 E10 — 취소된 ★부스트는 관통을 주지 않는다.
            if (attacker == Villain && LastBoostKind == BoostKind.Attack &&
                BoostCards.Any(b => b != null && b.Def != null && b.Def.Code == "40114" && !BoostAbilityCanceled(b))) return true;
            // 웨이브7 검수 C — 40154 고지 ★부스트: 빌런이 공격 중이면 관통.
            if (attacker == Villain && LastBoostKind == BoostKind.Attack &&
                BoostCards.Any(b => b != null && b.Def != null && b.Def.Code == "40154" && !BoostAbilityCanceled(b))) return true;   // 구간39 E10
            if (W72KeywordAttacker == attacker && W72AttackPiercingFlag) return true;
            return false;
        }
    }
}
