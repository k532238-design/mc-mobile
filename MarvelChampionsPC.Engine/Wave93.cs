using System;
using System.Collections.Generic;
using System.Linq;

namespace MarvelChampionsPC.Engine
{
    /// <summary>
    /// v3.16.14 (Wave 9-3) — 에이전트 오브 쉴드 박스 구간 (c):
    /// M.O.D.O.K.(50103~50124) · 썬더볼츠(50129~50138) 시나리오와 모듈러
    /// 최고 과학자 · 중력 끌어당기기 · 고체 음파 · 창백한 작은 거미 ·
    /// 원자의 힘 · 초음속 · 도약자(50125~50128, 50139~50164).
    /// 카드 효과 본체는 Wave93Cards.cs, 등록은 Cards/Handlers/Wave93Handlers.cs.
    /// 데이터는 cards.json 병합 전 조각(/tmp/wave9/frag_c.json)으로 따로 전달한다.
    ///
    /// 공용 파일 훅 목록(전부 v3.16.14 주석으로 표시):
    ///  Game.cs — RunW93ScenarioSetup 호출 · AdvanceMainScheme 난입 ·
    ///    VillainDefeated 난입 · DealDamage 면역/가로채기/격파 뒤 ·
    ///    AddStatus 확고·침착·취약·구조물 · Heal 뒤 · VillainAtk/Scheme 보정 ·
    ///    GuardMinionInPlay 경호 부여/지원대 제외 · DefeatAlly/DiscardFromPlay
    ///    구출 동료 이탈 · 특성 A.I.M. 파싱과 한글명
    ///  Duo.cs/Game.cs — 썬더볼츠 모듈러 선택(W93SelectModules, module=null)
    ///  Encounter.cs — 의무 50134 전용 · 부가 음모 인당 시작 위협 ·
    ///    PutMinion 교전 훅
    ///  VillainPhase.cs — 빌런 단계 2단계 플래그 · 지원대 활성화 안전망 제외 ·
    ///    시티즌 V 활성화 난입 · 나노봇 · 하수인 활성화 뒤 · 추가 부스트 ·
    ///    사전 해결 부스트 코드 · 외교 제재 부스트 아이콘 · 라운드 종료 지원대 ·
    ///    방어 선택 MACH-IV · 적 공격 뒤 · 공중전 피해 감소 · 압살 판정
    ///  PlayerActions.cs — 속박 공격 취소 · 공격 뒤 반응 · 공중전 ·
    ///    동료 저지 뒤 · 사라 가르자 압살 · 구금실 발동 사전 검사 제외
    ///  Players.cs — 구출 동료 한도 제외 · 방사선 피폭 수치
    ///  Wave2.cs — 관통/원거리 판정 · 환경 버림 제외
    ///  V311Cards.cs — 악당 부여 · 송버드 추가 부스트
    ///  V35.cs — 하수인 암약 보정
    ///  Ui/Menu.cs — 썬더볼츠 복수 모듈러 선택 풀·필요 수
    /// </summary>
    public sealed partial class Game
    {
        // ────────────────────────────────────────── 식별 · 상태

        public bool IsW93ModokScenario => Scenario != null && Scenario.Key == "modok";
        public bool IsW93ThunderboltsScenario => Scenario != null && Scenario.Key == "thunderbolts";
        public bool W93Expert => Setup != null && Setup.Difficulty == Difficulty.Expert;

        // 시나리오 구성 전수조사 구간10 — 50130a 셋업은 정예 썬더볼트 하수인이 든
        // 모듈러 세트면 자격이 있다. AoS 박스 6종에 영웅 팩 4종(극한의 위험·강하게
        // 성장·테크노·화이트아웃)까지 총 10종이 선택 풀이다.
        public static readonly string[] W93ThunderboltModuleKeys =
        {
            "gravitational_pull", "hard_sound", "pale_little_spider",
            "power_of_the_atom", "supersonic", "the_leaper",
            "extreme_risk", "growing_strong", "techno", "whiteout"
        };

        /// <summary>모듈러 키 → 정예 썬더볼트 하수인 코드.</summary>
        public static readonly Dictionary<string, string> W93ThunderboltElite =
            new Dictionary<string, string>
            {
                { "gravitational_pull", "50139" }, { "hard_sound", "50143" },
                { "pale_little_spider", "50148" }, { "power_of_the_atom", "50152" },
                { "supersonic", "50156" }, { "the_leaper", "50161" },
                { "extreme_risk", "51039" }, { "growing_strong", "52035" },
                { "techno", "53038" }, { "whiteout", "54034" }
            };

        public readonly List<string> W93Modules = new List<string>();
        /// <summary>구금실 덱 — 맨 위가 [0]. 플레이 중인 구금실은 덱에 없다.</summary>
        public readonly List<Card> W93HoldingDeck = new List<Card>();
        public Card W93HoldingCell;                       // 지금 플레이 중인 구금실
        public readonly List<Card> W93SetAsideAdaptoidEnvs = new List<Card>();
        public readonly List<Card> W93SetAsideThunderbolts = new List<Card>();
        public Card W93Support;                           // 썬더볼트 지원대(50131b)
        public Card W93SupportMinion;                     // 지원대에 장착된 하수인
        public bool W93InVillainPhaseStep2;

        private static bool W93Code(Card c, string code) =>
            c != null && c.Def != null && c.Def.Code == code;

        private static bool W93CodeIn(Card c, params string[] codes) =>
            c != null && c.Def != null && codes.Contains(c.Def.Code);

        public Card W93EnvInPlay(string code) =>
            AllPlay.FirstOrDefault(c => W93Code(c, code) && !IsTextBlanked(c));

        public bool W93IsAdaptoid(Card c) => c != null && HasTrait(c, "Adaptoid");
        public bool W93IsThunderbolt(Card c) => c != null && HasTrait(c, "Thunderbolt");
        public bool W93IsRescuedAlly(Card c) =>
            W93CodeIn(c, "50105b", "50106b", "50107b", "50108b");

        public int W93VictoryThunderbolts =>
            VictoryDisplay.Count(c => c != null && c.Def != null &&
                c.Def.Kind == CardType.Minion && HasTrait(c, "Thunderbolt"));

        public int W93VictoryAimMinions =>
            VictoryDisplay.Count(c => c != null && c.Def != null &&
                c.Def.Kind == CardType.Minion && HasTrait(c, "A.I.M."));

        /// <summary>어댑토이드 환경이 부여하는 특성.</summary>
        public bool W93GrantedTrait(Card c, string trait)
        {
            // HasTrait 재귀 방지 — 인쇄·부여 특성만 직접 본다.
            if (c == null || c.Def == null) return false;
            if (!TraitsContain(c.Def.Traits, "Adaptoid")
                && !c.GrantedTraits.Contains("Adaptoid")) return false;   // 잔존 근사 30 — HasTrait 내부라 인쇄+부여 직접 판정(재귀 방지)
            switch (trait)
            {
                case "Aerial": return W93EnvInPlay("50109") != null;
                case "Psionic": return W93EnvInPlay("50110") != null;
                case "Elite": return W93EnvInPlay("50111") != null;
                case "Brute": return W93EnvInPlay("50112") != null;
            }
            return false;
        }

        /// <summary>다른 환경이 공개돼도 밀려나지 않는 구간 (c) 환경.</summary>
        public bool W93IsProtectedEnv(Card c) =>
            W93CodeIn(c, "50105a", "50106a", "50107a", "50108a",
                "50109", "50110", "50111", "50112", "50131a", "50131b");

        public bool W93IsSupportMinion(Card c) =>
            c != null && W93SupportMinion == c && W93Support != null &&
            AllPlay.Contains(W93Support);

        // ────────────────────────────────────────── 선택 · 지불 도우미

        /// <summary>선택 반응 창 — 예/아니오. 취소하면 false.</summary>
        public bool W93Ask(string title, string message, string previewCode, string yesLabel)
        {
            if (GameEnded) return false;
            var p = new ChoicePrompt
            {
                Title = title,
                Message = message,
                PreviewCode = previewCode,
                Mode = ChoiceMode.Interrupt,
                CancelLabel = "넘어간다",
            };
            p.Add(yesLabel);
            return Choose(p) == 0;
        }

        /// <summary>종류 지정 자원 소비 — "ee"/"mm"/"pp"/"w". 취소·부족이면 false.
        /// <paramref name="mandatory"/>면 결제 취소 자체가 없다(2026-12-24 — 이미
        /// 소비 분기를 골랐는데 취소하면 다른 강제 분기로 떨어지는 자리용).</summary>
        public bool W93SpendMix(string mix, string title, string previewCode, bool mandatory = false, Card exclude = null)
        {
            var req = new PaymentRequest
            {
                Title = title,
                Message = "자원을 소비하세요.",
                Cost = mix.Length,
                RequireMix = mix,
                CancelLabel = mandatory ? null : "취소",
            };
            req.Options.AddRange(BuildPaymentOptions(exclude));   // 구간58 E3 — 자기 자신 결제 후보 제외
            PaymentResult pay = Ui.Pay(req);
            bool ok = pay != null && !pay.Cancelled && PaymentMeets(req, pay);
            // PaymentMeets는 만능(w)을 검사하지 않는다 — 실제 지불에 만능이 있는지 본다.
            if (ok && mix.Contains("w"))
                ok = pay.Used.Any(o => o.Type == "wild" && o.Value >= 1);
            if (!ok)
            {
                Say($"{title}: 자원을 내지 않았습니다.");
                return false;
            }
            ApplyPayment(pay, mix.Length);
            Say($"{title}: 자원을 소비합니다.");
            return true;
        }

        /// <summary>손에서 카드 n장 버리기 — 고르게 한다. 손이 모자라면 있는 만큼.</summary>
        public int W93DiscardFromHand(int n, string title)
        {
            int done = 0;
            while (done < n && Hand.Count > 0 && !GameEnded)
            {
                Card pick = Hand.Count == 1 ? Hand[0]
                    : PickCharacter(title + " — 버릴 카드", Hand.ToList(), true);
                if (pick == null) break;
                DiscardFromHand(pick, title);
                done++;
            }
            return done;
        }

        // ────────────────────────────────────────── 모듈러 선택 · 셋업

        /// <summary>조우 덱을 만들기 전에 부른다 — 썬더볼츠 모듈러 1+인원 세트.</summary>
        public void W93SelectModules()
        {
            if (!IsW93ThunderboltsScenario) return;
            W93Modules.Clear();
            W93SetAsideThunderbolts.Clear();
            W93Support = null;
            W93SupportMinion = null;
            int need = 1 + PlayerCount;
            var chosen = new List<string>();
            if (Setup != null && Setup.MultiModules != null)
                foreach (string k in Setup.MultiModules)
                    if (W93ThunderboltModuleKeys.Contains(k) && !chosen.Contains(k))
                        chosen.Add(k);
            var pool = W93ThunderboltModuleKeys.Where(k => !chosen.Contains(k)).ToList();
            ShuffleStrings(pool);
            foreach (string k in pool)
            {
                if (chosen.Count >= need) break;
                chosen.Add(k);
            }
            W93Modules.AddRange(chosen.Take(need));
            if (Setup != null) Setup.ModuleKey = "";
        }

        private void ShuffleStrings(List<string> list)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = Rng.Next(i + 1);
                string t = list[i]; list[i] = list[j]; list[j] = t;
            }
        }

        public void RunW93ScenarioSetup()
        {
            if (IsW93ModokScenario) W93SetupModok();
            else if (IsW93ThunderboltsScenario) W93SetupThunderbolts();
            else return;
            Ui.Refresh();
        }

        /// <summary>환경 카드를 플레이 영역에 놓는다(다른 환경을 버리지 않는다).</summary>
        public Card W93PlayEnvironment(string code)
        {
            Card c = NewCard(code);
            c.Zone = Zone.Play;
            Play.Add(c);
            Say($"환경 카드 {Josa.QIga(c.Name)} 플레이에 들어옵니다.");
            return c;
        }

        private void W93SetupModok()
        {
            W93HoldingDeck.Clear();
            W93HoldingCell = null;
            W93SetAsideAdaptoidEnvs.Clear();
            // M.O.D.O.K. 체력은 인당 값이 아니라 고정값이다.
            if (Villain != null)
            {
                Villain.MaxHp = Villain.Def.Hp;
                Villain.Damage = 0;
                Say($"M.O.D.O.K. 체력 {Villain.MaxHp} (고정)");
            }
            // 구금실 덱 — 4장을 섞고 맨 위 1장만 플레이에 들어온다.
            foreach (string code in new[] { "50105a", "50106a", "50107a", "50108a" })
            {
                Card c = NewCard(code);
                c.Zone = Zone.SetAside;
                W93HoldingDeck.Add(c);
            }
            Shuffle(W93HoldingDeck);
            Say("구금실 덱을 만듭니다. 맨 위 구금실이 플레이에 들어옵니다.");
            W93NextHoldingCell();
            // 어댑토이드 환경 — 무작위 1장(전문가 2장) 공개, 나머지는 따로 빼 둔다.
            var envs = new List<string> { "50109", "50110", "50111", "50112" };
            ShuffleStrings(envs);
            int open = W93Expert ? 2 : 1;
            for (int i = 0; i < envs.Count; i++)
            {
                if (i < open) W93EnterAdaptoidEnv(W93PlayEnvironment(envs[i]));
                else
                {
                    Card c = NewCard(envs[i]);
                    c.Zone = Zone.SetAside;
                    W93SetAsideAdaptoidEnvs.Add(c);
                }
            }
            // 각 플레이어는 조우 덱에서 어댑토이드 1장을 찾아 공개한다.
            foreach (PlayerState p in PlayersInPlayerOrder())
            {
                if (p.Defeated || GameEnded) continue;
                using (As(p))
                {
                    // 구간49 E5 — 각 플레이어가 새로 찾아 공개한다. 플레이에 있는
                    // 어댑토이드를 다시 잡으면 2인 이상에서 1명만 공개된다.
                    Card m = W93FindInEncounter(c => W93Code(c, "50113"));
                    if (m == null) { Say($"{p.Label}: 찾을 어댑토이드가 없습니다."); continue; }
                    Say($"{p.Label}: 어댑토이드를 찾아 공개합니다.");
                    PutMinion(m);
                }
            }
            Shuffle(EncounterDeck);
        }

        private void W93SetupThunderbolts()
        {
            if (W93Modules.Count == 0) W93SelectModules();
            W93SetAsideThunderbolts.Clear();
            W93Support = null;
            W93SupportMinion = null;
            foreach (string key in W93Modules)
            {
                ModuleInfo mod = CardDatabase.Module(key);
                if (mod == null) continue;
                string elite = W93ThunderboltElite[key];
                foreach (string code in mod.Cards)
                {
                    Card c = NewCard(code);
                    if (code == elite)
                    {
                        c.Zone = Zone.SetAside;
                        W93SetAsideThunderbolts.Add(c);
                    }
                    else
                    {
                        c.Zone = Zone.EncounterDeck;
                        EncounterDeck.Add(c);
                    }
                }
            }
            Shuffle(EncounterDeck);
            Say($"썬더볼트 모듈러 {W93Modules.Count}세트 — 정예 하수인은 따로 빼 두고 나머지를 조우 덱에 섞습니다.");
            // 번개 같은 정의(50131a) 공개 → 각 플레이어 무작위 1명 공개,
            // 남은 1명은 지원대에 장착하고 뒤집는다.
            Card lightning = W93PlayEnvironment("50131a");
            var setAside = W93SetAsideThunderbolts.ToList();
            Shuffle(setAside);
            int idx = 0;
            foreach (PlayerState p in PlayersInPlayerOrder())
            {
                if (p.Defeated || idx >= setAside.Count) continue;
                Card m = setAside[idx++];
                W93SetAsideThunderbolts.Remove(m);
                using (As(p))
                {
                    Say($"{p.Label}: 따로 빼 둔 {Josa.Eul(m.Name)} 공개합니다.");
                    PutMinion(m);
                    if (W93Expert && Minions.Contains(m))
                    {
                        AddStatus(m, Status.Tough, "강인함");
                        Say($"전문가 모드: {m.Name}에게 강인함 상태 카드를 줍니다.");
                    }
                }
            }
            // 지원대 면으로 뒤집는다.
            Play.Remove(lightning);
            Card support = NewCard("50131b");
            support.Zone = Zone.Play;
            Play.Add(support);
            W93Support = support;
            Say("번개 같은 정의를 뒤집습니다 — 썬더볼트 지원대.");
            if (idx < setAside.Count)
            {
                Card rest = setAside[idx];
                W93SetAsideThunderbolts.Remove(rest);
                W93AttachToSupport(rest);
                if (W93Expert && W93SupportMinion != null)
                {
                    AddStatus(W93SupportMinion, Status.Tough, "강인함");
                    Say($"전문가 모드: {W93SupportMinion.Name}에게 강인함 상태 카드를 줍니다.");
                }
            }
        }

        /// <summary>하수인을 지원대에 장착한다 — 플레이에 있으나 교전 중이 아니다.</summary>
        public void W93AttachToSupport(Card minion)
        {
            if (minion == null || W93Support == null) return;
            minion.Zone = Zone.Play;
            if (minion.MaxHp <= 0) minion.MaxHp = minion.Def.Hp;
            minion.EngagedWith = null;
            minion.Host = W93Support;
            if (!W93Support.Attachments.Contains(minion)) W93Support.Attachments.Add(minion);
            if (!Minions.Contains(minion)) Minions.Add(minion);
            W93SupportMinion = minion;
            Say($"{Josa.Iga(minion.Name)} 썬더볼트 지원대에 장착됩니다.");
        }

        /// <summary>지원대에서 떼어 플레이어와 교전시킨다.</summary>
        public void W93EngageFromSupport(Card minion, PlayerState player)
        {
            if (minion == null || player == null) return;
            if (W93Support != null) W93Support.Attachments.Remove(minion);
            if (W93SupportMinion == minion) W93SupportMinion = null;
            minion.Host = null;
            W93Engage(minion, player);
        }

        /// <summary>교전 발생 지점 — 큰 변경 1부터 바트록·짜릿한 사랑 강제
        /// 난입은 EngagedWith 세터 교전 훅이 처리하므로 대입만 한다.</summary>
        public void W93Engage(Card minion, PlayerState player)
        {
            if (minion == null || player == null) return;
            minion.EngagedWith = player;
        }

        public void W93OnMinionEngaged(Card minion, PlayerState player)
        {
            if (minion == null || player == null || GameEnded) return;
            if (!Minions.Contains(minion)) return;
            // 바트록(50161): 당신과 교전할 때 손에서 카드 1장 버림.
            if (W93Code(minion, "50161") && !IsTextBlanked(minion))
                using (As(player))
                {
                    Say($"바트록: {Josa.Wa(player.Label)} 교전합니다 — 손에서 카드 1장을 버립니다.");
                    W93DiscardFromHand(1, "바트록");
                }
            // 짜릿한 사랑(50162): 교전한 플레이어는 덱 맨 위 X장(부스트 아이콘 수) 버리고
            // 버린 인쇄 [energy] 자원 1개마다 위협 1.
            foreach (Card scheme in SideSchemes.Where(s => W93Code(s, "50162") && !IsTextBlanked(s)).ToList())
            {
                int x = CountBoostIcons(Math.Max(0, minion.Def.Boost), new List<Card> { minion });   // 구간14 재검수 A
                if (x <= 0) continue;
                using (As(player))
                {
                    List<Card> gone = DiscardTopCards(x, "짜릿한 사랑");
                    int energy = gone.Sum(c => c.Def != null && c.Def.Res != null
                        ? c.Def.Res.Count(r => r == "energy") : 0);
                    Say($"짜릿한 사랑: {player.Label}가 덱 맨 위 {gone.Count}장을 버립니다. 인쇄 [energy] {energy}개 → 위협 {energy}");
                    if (energy > 0) PlaceThreat(scheme, energy, "짜릿한 사랑");
                }
            }
        }

        // ────────────────────────────────────────── 구금실

        /// <summary>구금실 덱 맨 위를 플레이에 놓고 잠금 카운터를 놓는다.</summary>
        public void W93NextHoldingCell()
        {
            W93HoldingCell = null;
            if (W93HoldingDeck.Count == 0)
            {
                Say("구금실 덱이 비어 있습니다 — 구출할 인휴먼이 남아 있지 않습니다.");
                return;
            }
            Card cell = W93HoldingDeck[0];
            W93HoldingDeck.RemoveAt(0);
            cell.Zone = Zone.Play;
            cell.Counters = 2 * PlayerCount;
            Play.Add(cell);
            W93HoldingCell = cell;
            Say($"구금실이 플레이에 들어옵니다. 잠금 카운터 {cell.Counters}개.");
            Ui.Animate(AnimKind.Banner, null, "구금실!");
        }

        /// <summary>잠금 카운터 제거 — 마지막이 제거되면 동료를 구출한다.</summary>
        public void W93RemoveLockCounters(Card cell, int n, string source)
        {
            if (cell == null || n <= 0) return;
            if (cell != W93HoldingCell || !AllPlay.Contains(cell)) return;
            int removed = Math.Min(n, cell.Counters);
            cell.Counters -= removed;
            Say($"{source}: 구금실에서 잠금 카운터 {removed}개를 제거합니다. (남은 {cell.Counters}개)");
            if (cell.Counters <= 0) W93RescueAlly(cell);
            Ui.Refresh();
        }

        private void W93RescueAlly(Card cell)
        {
            string allyCode = cell.Def.Code.Substring(0, 5) + "b";
            // 원하는 플레이어의 조종 아래 플레이에 놓는다.
            PlayerState chosen = Active;
            var living = Players.Where(p => !p.Defeated).ToList();
            if (living.Count > 1)
            {
                var prompt = new ChoicePrompt
                {
                    Title = "구출",
                    Message = "구출된 동료를 조종할 플레이어를 고르세요.",
                    PreviewCode = allyCode,
                };
                foreach (PlayerState p in living) prompt.Add(p.Label);
                int pick = Choose(prompt);
                if (pick >= 0 && pick < living.Count) chosen = living[pick];
            }
            foreach (PlayerState p in Players) p.Play.Remove(cell);
            PreserveReplacedFace(cell);   // 구금실 A면 보존 — 동료 B면이 새 인스턴스다
            W93HoldingCell = null;
            Card ally = NewCard(allyCode);
            ally.Zone = Zone.Play;
            ally.MaxHp = ally.Def.Hp;
            ally.Owner = chosen;
            chosen.Play.Add(ally);
            if (W93Code(ally, "50108b")) ally.Status |= Status.Tough;   // 힘센 인휴먼 강인함
            Say($"{Josa.Eul(ally.Name)} 구출했습니다! {chosen.Label}의 조종 아래 플레이에 들어옵니다.");
            Ui.Animate(AnimKind.Banner, null, ally.Name + " 구출!");
            Ui.Sound(SoundKind.Win);
            // 구간53 A6 — 구출 동료도 플레이 영역에 들어오는 것이라 등장 반응
            // (인쇄 강인함·미끄러운 지면·공용 훅)을 탄다. 동료 한도에는 세지
            // 않는다고 카드에 적혀 있어 한도 강제는 하지 않는다.
            using (As(chosen))
            {
                bool prevByPlay = AllyEnteringByPlay;
                AllyEnteringByPlay = false;
                try { OnAllyEnter(ally); }
                finally { AllyEnteringByPlay = prevByPlay; }
            }
            W93NextHoldingCell();
            Ui.Refresh();
        }

        /// <summary>
        /// 구출 동료가 플레이를 떠난다 — 뒤집어 구금실 덱 맨 아래로.
        /// 덱이 비어 있으면 그 카드가 유일한 구금실이 되어 플레이에 들어온다.
        /// 격파·버림 어느 경로든 여기로 모은다. 처리했으면 true.
        /// </summary>
        public bool W93RescuedLeavesPlay(Card ally)
        {
            if (!W93IsRescuedAlly(ally)) return false;
            bool inPlay = AllPlay.Contains(ally) || ally.Host != null;
            if (!inPlay) return false;
            foreach (Card a in ally.Attachments.ToList()) DiscardFromPlay(a);
            ally.Attachments.Clear();
            if (ally.Host != null) { ally.Host.Attachments.Remove(ally); ally.Host = null; }
            foreach (PlayerState p in Players) p.Play.Remove(ally);
            PreserveReplacedFace(ally);   // 동료 B면 보존 — 구금실 A면이 새 인스턴스다
            string cellCode = ally.Def.Code.Substring(0, 5) + "a";
            Card cell = NewCard(cellCode);
            ResetCard(cell);
            Say($"{Josa.Iga(ally.Name)} 플레이를 떠납니다 — 뒤집어 구금실 덱 맨 아래에 놓습니다.");
            if (W93HoldingCell == null && W93HoldingDeck.Count == 0)
            {
                cell.Zone = Zone.SetAside;
                W93HoldingDeck.Add(cell);
                W93NextHoldingCell();
            }
            else
            {
                cell.Zone = Zone.SetAside;
                W93HoldingDeck.Add(cell);   // 맨 아래
            }
            Ui.Refresh();
            return true;
        }

        /// <summary>플레이에 있는 [[구출됨]] 동료 — 인질극에 장착된 동료 포함.</summary>
        public List<Card> W93RescuedAlliesInPlay()
        {
            var list = new List<Card>();
            foreach (PlayerState p in Players)
                list.AddRange(p.Play.Where(c => W93IsRescuedAlly(c)));
            foreach (Card s in SideSchemes)
                list.AddRange(s.Attachments.Where(c => W93IsRescuedAlly(c)));
            return list;
        }

        // ────────────────────────────────────────── 어댑토이드 환경

        /// <summary>어댑토이드 환경이 플레이에 들어올 때 — 근력 개조 강인함 부여.</summary>
        public void W93EnterAdaptoidEnv(Card env)
        {
            if (env == null) return;
            if (W93Code(env, "50112") && !IsTextBlanked(env))
                foreach (Card m in Minions.Where(m => W93IsAdaptoid(m)).ToList())
                    if (!m.Tough)
                    {
                        AddStatus(m, Status.Tough, "강인함");
                        Say($"근력 개조: {Josa.Iga(m.Name)} 강인함을 얻습니다.");
                    }
        }

        /// <summary>
        /// 어댑토이드가 등장할 때 환경 부여를 적용한다.
        /// 구간49 A3 — 선동은 '공개될 때' 키워드라 공개로 들어올 때만 위협을 놓고,
        /// 강인함은 등장할 때 얻으므로 놓기로 들어와도 적용한다.
        /// </summary>
        public void W93AdaptoidEntered(Card minion, bool isRevealed = true)
        {
            if (!W93IsAdaptoid(minion)) return;
            if (isRevealed && W93EnvInPlay("50109") != null)
            {
                Say($"비행 개조: {minion.Name} 선동 1 — 메인 음모에 위협 1");
                PlaceThreat(MainScheme, 1, "비행 개조 (선동)");
            }
            if (W93EnvInPlay("50112") != null && !minion.Tough)
            {
                AddStatus(minion, Status.Tough, "강인함");
                Say($"근력 개조: {Josa.Iga(minion.Name)} 강인함을 얻습니다.");
            }
        }

        // ────────────────────────────────────────── 찾기

        /// <summary>
        /// 조우 덱·버린 더미·따로 빼 둔 영역에서 찾는다.
        /// 승리 영역·게임에서 제거된 카드·나눠진 뒷면 조우 카드는 찾지 않는다.
        /// 플레이에 있으면 그 카드를 그대로 돌려준다(호출부가 교전시킨다).
        /// </summary>
        public Card W93FindInEncounter(Func<Card, bool> match, bool includePlay = false)
        {
            if (includePlay)
            {
                Card inPlay = Minions.FirstOrDefault(match);
                if (inPlay != null) return inPlay;
            }
            Card found = EncounterDeck.FirstOrDefault(match)
                ?? EncounterDiscard.FirstOrDefault(match)
                ?? W93SetAsideThunderbolts.FirstOrDefault(match)
                ?? SetAside.FirstOrDefault(match);
            if (found == null) return null;
            EncounterDeck.Remove(found);
            EncounterDiscard.Remove(found);
            W93SetAsideThunderbolts.Remove(found);
            SetAside.Remove(found);
            Shuffle(EncounterDeck);
            return found;
        }

        /// <summary>
        /// 모듈러 배반 공통 — 해당 하수인을 찾아 공개하고(플레이에 있으면 교전)
        /// 당신에게 활성화한다. 활성화한 적이 없으면 쇄도.
        /// </summary>
        public void W93FindAndActivate(string code, string treacheryName)
        {
            Card minion = Minions.FirstOrDefault(m => W93Code(m, code));
            if (minion != null)
            {
                if (W93IsSupportMinion(minion)) W93EngageFromSupport(minion, Active);
                else W93Engage(minion, Active);
                Say($"{treacheryName}: {Josa.Iga(minion.Name)} 당신과 교전합니다.");
            }
            else
            {
                minion = W93FindInEncounter(c => W93Code(c, code));
                if (minion != null)
                {
                    Say($"{treacheryName}: {Josa.Eul(minion.Name)} 찾아 공개합니다.");
                    PutMinion(minion);
                    if (!Minions.Contains(minion)) minion = null;
                }
            }
            if (minion == null || !Minions.Contains(minion))
            {
                Say($"{treacheryName}: 활성화할 적이 없어 쇄도를 얻습니다.");
                Surge(treacheryName);
                return;
            }
            if (!W93ActivateMinion(minion))
            {
                Say($"{treacheryName}: 활성화한 적이 없어 쇄도를 얻습니다.");
                Surge(treacheryName);
            }
        }

        /// <summary>
        /// 카드 효과로 하수인을 활성화한다 — 소진 여부와 무관하고,
        /// 일상 형태에서는 암약으로 처리된다. 실제로 활성화했으면 true.
        /// </summary>
        public bool W93ActivateMinion(Card minion)
        {
            if (minion == null || GameEnded || !Minions.Contains(minion)) return false;
            PlayerState target = minion.EngagedWith ?? Active;
            bool proceeded;
            using (As(target))
            {
                SmMinionActivationProceeded = false;
                W94AgentActivation(minion); // 구간50 A1 — 카드 효과 활성화도 활성화
                MinionAttack(minion, false, false);
                proceeded = SmMinionActivationProceeded;
                if (proceeded) W93AfterMinionActivation(minion, target);
            }
            return proceeded;
        }

        /// <summary>하수인 활성화 뒤 강제 반응 — 문스톤·라디오액티브 맨·블랙 위도우.</summary>
        public void W93AfterMinionActivation(Card minion, PlayerState target)
        {
            if (minion == null || GameEnded || !Minions.Contains(minion)) return;
            if (IsTextBlanked(minion)) return;
            if (W93Code(minion, "50139"))
            {
                AddStatus(minion, Status.Tough, "강인함");
                Say("문스톤: 활성화한 뒤 강인함 상태 카드를 얻습니다.");
            }
            else if (W93Code(minion, "50152"))
            {
                Say($"라디오액티브 맨: 활성화한 뒤 {target.Label}가 조종하는 각 캐릭터에게 피해 1점");
                var chars = new List<Card>();
                if (target.Identity != null) chars.Add(target.Identity);
                chars.AddRange(target.Play.Where(c => c.Def != null && c.Def.Kind == CardType.Ally));
                foreach (Card ch in chars)
                    if (!GameEnded) DealDamage(ch, 1, false, "라디오액티브 맨");
            }
            else if (W93Code(minion, "50148") && target.Form == Form.AlterEgo)
            {
                // 암약한 뒤 — 조우 덱·버린 더미에서 손짚고 돌기를 찾아 장착.
                using (As(target))
                {
                    Card handspring = W93FindInEncounter(c => W93Code(c, "50149"));
                    if (handspring != null)
                    {
                        handspring.Zone = Zone.Play;
                        handspring.Host = minion;
                        minion.Attachments.Add(handspring);
                        Say("블랙 위도우: 손짚고 돌기를 찾아 자신에게 장착합니다.");
                    }
                    else
                    {
                        Say("블랙 위도우: 손짚고 돌기가 없어 당신은 혼란 상태가 됩니다.");
                        AddStatus(target.Identity, Status.Confused, "혼란");
                    }
                }
            }
        }

        // ────────────────────────────────────────── 수치 보정

        /// <summary>빌런 공격/암약 보정 — 역공학(+X) · 하늘의 지배자(비행 +1 공격).</summary>
        public int W93VillainAtkBonus()
        {
            int v = 0;
            if (Villain != null)
            {
                Card re = Villain.Attachments.FirstOrDefault(a => W93Code(a, "50119") && !IsTextBlanked(a));
                if (re != null && re.Attachments.Count > 0)
                    v += Math.Max(0, re.Attachments[0].Def.Cost);
                if (W93EnvInPlay("50140") == null && SideSchemes.Any(s => W93Code(s, "50140") && !IsTextBlanked(s))
                    && HasTrait(Villain, "Aerial")) v += 1;
            }
            return v;
        }

        public int W93VillainSchBonus()
        {
            if (Villain == null) return 0;
            Card re = Villain.Attachments.FirstOrDefault(a => W93Code(a, "50119") && !IsTextBlanked(a));
            if (re != null && re.Attachments.Count > 0)
                return Math.Max(0, re.Attachments[0].Def.Cost);
            return 0;
        }

        /// <summary>하수인 공격 보정 — 어댑토이드 환경 · 하늘의 지배자.</summary>
        public int W93MinionAtkBonus(Card minion)
        {
            int v = 0;
            if (W93IsAdaptoid(minion))
            {
                if (W93EnvInPlay("50111") != null) v += 1;   // 사라 가르자 개조
                if (W93EnvInPlay("50112") != null) v += 1;   // 근력 개조
            }
            if (SideSchemes.Any(s => W93Code(s, "50140") && !IsTextBlanked(s))
                && HasTrait(minion, "Aerial")) v += 1;
            return v;
        }

        /// <summary>하수인 암약 보정 — 비행 개조.</summary>
        public int W93MinionSchBonus(Card minion)
        {
            if (W93IsAdaptoid(minion) && W93EnvInPlay("50109") != null) return 1;
            return 0;
        }

        /// <summary>히어로 공격/저지 보정 — 방사선 피폭(-1, 감마면 공격 +1).</summary>
        public int W93HeroStatBonus(PlayerState player, bool attack)
        {
            if (player == null || player.Identity == null) return 0;
            int v = 0;
            foreach (Card a in player.Identity.Attachments)
            {
                if (!W93Code(a, "50153") || IsTextBlanked(a)) continue;
                if (HasTrait(player.Identity, "Gamma")) { if (attack) v += 1; else v -= 1; }
                else v -= 1;
            }
            // 하늘의 지배자: 각 비행 캐릭터 공격 +1
            if (attack && SideSchemes.Any(s => W93Code(s, "50140") && !IsTextBlanked(s))
                && HasTrait(player.Identity, "Aerial")) v += 1;
            return v;
        }

        /// <summary>외교 면책 가속 토큰 합계.</summary>
        public int W93AccelBonus() =>
            SideSchemes.Where(s => W93Code(s, "50127") && !IsTextBlanked(s)).Sum(s => s.Counters);

        /// <summary>썬더볼츠 메인 음모 경호 부여.</summary>
        public bool W93HasGuard(Card minion) =>
            minion != null && W93IsThunderbolt(minion) && !W93IsSupportMinion(minion)
            && MainScheme != null && W93Code(MainScheme, "50130b") && !IsTextBlanked(MainScheme);

        /// <summary>악당 부여 — 사이오닉 개조 어댑토이드 · 모니카 라파치니 조건부.</summary>
        public bool W93GrantVillainous(Card minion)
        {
            if (minion == null || IsTextBlanked(minion)) return false;
            if (W93IsAdaptoid(minion) && W93EnvInPlay("50110") != null) return true;
            if (W93Code(minion, "50126")
                && VictoryDisplay.Any(c => W93Code(c, "50125"))) return true;
            return false;
        }

        public bool W93IsStalwart(Card c)
        {
            if (c == null) return false;
            // 사이오닉 역장(50117): 장착된 적 확고.
            if (c.Attachments.Any(a => W93Code(a, "50117") && !IsTextBlanked(a))) return true;
            // 고체 음파 구조물(50144): 장착된 적은 확고를 잃는다 — 아래에서 상쇄.
            return false;
        }

        public bool W93LosesStalwart(Card c) =>
            c != null && c.Attachments.Any(a => W93Code(a, "50144") && !IsTextBlanked(a));

        public bool W93IsSteady(Card c) =>
            W93Code(c, "50103b") && !IsTextBlanked(c);

        /// <summary>고체 음파 구조물 — 혼란·기절 상태 카드를 얻으려 하면 대신 버린다.</summary>
        public bool W93ConstructPreventsStatus(Card target, Status st)
        {
            if (target == null || (st != Status.Stunned && st != Status.Confused)) return false;
            Card construct = target.Attachments.FirstOrDefault(a => W93Code(a, "50144") && !IsTextBlanked(a));
            if (construct == null) return false;
            target.Attachments.Remove(construct);
            construct.Host = null;
            ToEncounterDiscard(construct);
            Say($"고체 음파 구조물: {Josa.Iga(target.Name)} 상태 카드를 얻는 대신 이 카드를 버립니다.");
            Ui.Refresh();
            return true;
        }

        /// <summary>취약 — 기절·혼란 상태가 되면 버린다(격파가 아니므로 승리 영역 아님).</summary>
        public void W93AfterStatusAdded(Card target, Status st)
        {
            if (target == null || GameEnded) return;
            if (st != Status.Stunned && st != Status.Confused) return;
            if (!W93CodeIn(target, "50125", "50126")) return;
            if (!Minions.Contains(target) || IsTextBlanked(target)) return;
            if (W65PsionicShieldSave(target)) return;   // 항목10 — 버림 대신 치료
            Say($"취약: {Josa.Iga(target.Name)} {(st == Status.Stunned ? "기절" : "혼란")} 상태가 되어 버려집니다.");
            Minions.Remove(target);
            foreach (Card a in target.Attachments.ToList()) DiscardFromPlay(a);
            target.Attachments.Clear();
            target.EngagedWith = null;
            ResetCard(target);
            ToEncounterDiscard(target);
            Ui.Refresh();
        }

        // ────────────────────────────────────────── 피해 가로채기

        /// <summary>인질극(50121)에 장착된 동료인가. 구간49 P3 — '아직 플레이에 있다'므로 피해·격파 대상이다(면역 없음).</summary>
        public bool W93IsHostageAlly(Card target) =>
            target != null && target.Host != null && W93Code(target.Host, "50121");

        /// <summary>인질극 — M.O.D.O.K.은 피해를 받을 수 없다.</summary>
        public bool W93DamageImmune(Card target)
        {
            if (target == null || target != Villain) return false;
            if (!W93CodeIn(target, "50103a", "50103b")) return false;
            return SideSchemes.Any(s => W93Code(s, "50121") && !IsTextBlanked(s));
        }

        /// <summary>
        /// 강인함 처리 뒤 피해 가로채기 — 사이오닉 역장 · 음파 방울 · 손짚고 돌기.
        /// 전부 가로챘으면 true.
        /// </summary>
        public bool W93InterceptDamage(Card target, ref int amount, string source)
        {
            if (target == null || amount <= 0) return false;
            // 손짚고 돌기(50149): 공격으로 받을 피해를 공격한 캐릭터에게.
            Card handspring = target.Attachments.FirstOrDefault(a => W93Code(a, "50149") && !IsTextBlanked(a));
            if (handspring != null && GmwCurrentStrikeAttacker != null)
            {
                Card attacker = GmwCurrentStrikeAttacker;
                target.Attachments.Remove(handspring);
                handspring.Host = null;
                ToEncounterDiscard(handspring);
                Say($"손짚고 돌기: {Josa.Iga(target.Name)} 받을 피해 {amount}점을 공격한 {Josa.Iga(attacker.Name)} 대신 받습니다.");
                DealDamage(attacker, amount, false, "손짚고 돌기");
                amount = 0;
                return true;
            }
            // 사이오닉 역장(50117): 받을 피해를 대신 여기에 놓는다.
            Card field = target.Attachments.FirstOrDefault(a => W93Code(a, "50117") && !IsTextBlanked(a));
            if (field != null)
            {
                field.Damage += amount;
                Say($"사이오닉 역장: {Josa.Iga(target.Name)} 받을 피해 {amount}점을 대신 받습니다. ({field.Damage}/5)");
                Ui.Animate(AnimKind.Flash, target.Uid, null);
                if (field.Damage >= 5)
                {
                    target.Attachments.Remove(field);
                    field.Host = null;
                    ToEncounterDiscard(field);
                    Say("사이오닉 역장이 파괴되었습니다!");
                }
                amount = 0;
                return true;
            }
            // 음파 방울(50146): 적에게 줄 피해 대신 같은 양만큼 위협 제거.
            // 위협이 부족해도 피해 전부 대체한다(사용자 결정).
            if (target == Villain || Minions.Contains(target))
            {
                Card bubble = SideSchemes.FirstOrDefault(s => W93Code(s, "50146") && !IsTextBlanked(s));
                if (bubble != null && bubble.Threat > 0)
                {
                    int n = Math.Min(amount, bubble.Threat);
                    Say($"음파 방울: {target.Name}에게 줄 피해 {amount}점 대신 이곳에서 위협 {n}을 제거합니다.");
                    RemoveThreat(bubble, n, "음파 방울");
                    amount = 0;
                    return true;
                }
            }
            return false;
        }

        /// <summary>피해가 실제로 들어간 뒤 — 폭주하는 핵반응.</summary>
        public void W93AfterDamageDealt(Card target, int real)
        {
            if (target == null || real <= 0 || GameEnded) return;
            if (!W93Code(target, "50152")) return;
            foreach (Card scheme in SideSchemes.Where(s => W93Code(s, "50154") && !IsTextBlanked(s)).ToList())
            {
                Say($"폭주하는 핵반응: 라디오액티브 맨이 피해 {real}점을 받아 이곳에 위협 {real}을 놓습니다.");
                PlaceThreat(scheme, real, "폭주하는 핵반응");
                if (scheme.Threat >= 10 && SideSchemes.Contains(scheme))
                {
                    Say("폭주하는 핵반응: 위협이 10 이상이 되어 각 캐릭터에게 피해 10점을 주고 이 카드를 버립니다.");
                    SideSchemes.Remove(scheme); // 구간50 E5 — 피해 전에 제거해 라디오액티브 맨 피격 재트리거 방지
                    var chars = new List<Card>();
                    foreach (PlayerState p in PlayersInPlayerOrder())
                    {
                        if (p.Defeated) continue;
                        if (p.Identity != null) chars.Add(p.Identity);
                        chars.AddRange(p.Play.Where(c => c.Def != null && c.Def.Kind == CardType.Ally));
                    }
                    if (Villain != null) chars.Add(Villain);
                    chars.AddRange(Minions.ToList());
                    foreach (Card ch in chars)
                        if (!GameEnded) DealDamage(ch, 10, false, "폭주하는 핵반응");
                    foreach (Card a in scheme.Attachments.ToList()) DiscardFromPlay(a);
                    scheme.Attachments.Clear();
                    ResetCard(scheme);
                    ToEncounterDiscard(scheme);
                }
            }
        }

        /// <summary>공중전(50159) — 비행 캐릭터가 공격으로 받는 피해 -2.</summary>
        public int W93AerialDogfightReduce(Card attacker, Card target, int amount, bool rangedOverride)
        {
            if (attacker == null || target == null || amount <= 0) return amount;
            if (!SideSchemes.Any(s => W93Code(s, "50159") && !IsTextBlanked(s))) return amount;
            if (!HasTrait(target, "Aerial")) return amount;
            if (HasTrait(attacker, "Aerial")) return amount;
            if (rangedOverride || AttackHasRanged(attacker)) return amount;
            int reduced = Math.Max(0, amount - 2);
            Say($"공중전: {Josa.Iga(target.Name)} 공격으로 받는 피해 -2 ({amount} → {reduced})");
            return reduced;
        }

        // ────────────────────────────────────────── 빌런 격파 · 메인 음모

        /// <summary>
        /// M.O.D.O.K. 격파 대체 / 시티즌 V 격파 제한. 처리했으면 true.
        /// </summary>
        public bool W93VillainDefeatIntercept()
        {
            if (Villain == null || Villain.Def == null) return false;
            if (W93CodeIn(Villain, "50103a", "50103b") && !IsTextBlanked(Villain))
            {
                // 구간49 P4 — 조건은 '구금실이 플레이에 있으면'뿐이다. 잠금 카운터가
                // 1개만 남아 있어도 가능한 만큼(1개) 제거하고 체력을 되돌린다
                // (바트록 위협 6 제거와 같은 '가능한 만큼' 처리). 카운터 1에서
                // 격파해 그대로 승리하는 경로는 원문에 없다.
                if (W93HoldingCell != null && AllPlay.Contains(W93HoldingCell))
                {
                    int restore = W93Code(Villain, "50103b") ? 14 : 10;
                    int remove = Math.Min(2, W93HoldingCell.Counters);
                    Say($"M.O.D.O.K.: 격파되는 대신 구금실에서 잠금 카운터 {remove}개를 제거하고 체력을 {restore}로 되돌립니다.");
                    Villain.Damage = Math.Max(0, Villain.MaxHp - restore);
                    W93RemoveLockCounters(W93HoldingCell, 2, "M.O.D.O.K.");
                    // 체력이 되돌아간 뒤 버리는 장착물.
                    foreach (Card a in Villain.Attachments
                        .Where(a => W93CodeIn(a, "50114", "50115", "50116", "50118", "50119"))
                        .ToList())
                    {
                        Villain.Attachments.Remove(a);
                        W93DiscardModokAttachment(a);
                    }
                    Ui.Refresh();
                    return true;
                }
                Win("구금실이 남아 있지 않은 상태에서 M.O.D.O.K.을 쓰러뜨렸습니다!");
                return true;
            }
            if (W93CodeIn(Villain, "50129a", "50129b") && !IsTextBlanked(Villain))
            {
                if (W93VictoryThunderbolts < PlayerCount)
                {
                    // 타워 디펜스 전례 — 체력 1로 되돌리지 않고 체력 0(미격파)으로 남긴다.
                    Villain.Damage = Villain.MaxHp;
                    Say($"시티즌 V: 체력 0 — 승리 영역에 [[썬더볼트]] 하수인이 {PlayerCount}명 이상 없어 격파될 수 없습니다. (현재 {W93VictoryThunderbolts}명)");
                    Ui.Sound(SoundKind.Deny);
                    Ui.Refresh();
                    return true;
                }
                Win("시티즌 V를 쓰러뜨렸습니다!");
                return true;
            }
            return false;
        }

        /// <summary>
        /// 시티즌 V가 체력 0으로 남아 있는 동안 승리 영역 조건이 충족되면 그 자리에서 격파된다
        /// (타워 디펜스 전례 — 조건이 갖춰지는 순간 함께 격파).
        /// </summary>
        public void W93CheckCitizenVDefeatedAtZero()
        {
            if (GameEnded || Villain == null || !W93CodeIn(Villain, "50129a", "50129b")) return;
            if (Villain.Damage < Villain.MaxHp) return;
            if (!IsTextBlanked(Villain) && W93VictoryThunderbolts < PlayerCount) return;
            Win("시티즌 V를 쓰러뜨렸습니다!");
        }

        /// <summary>M.O.D.O.K. 장착물 버리기 — 역공학 아래 카드는 소유자 버린 더미로.</summary>
        public void W93DiscardModokAttachment(Card a)
        {
            if (a == null) return;
            foreach (Card under in a.Attachments.ToList())
            {
                a.Attachments.Remove(under);
                under.Host = null;
                PlayerState owner = under.Owner ?? Active;
                ResetCard(under);
                under.Zone = Zone.Discard;
                owner.Discard.Add(under);
                Say($"역공학: 아래에 있던 {Josa.QEul(under.Name)} 소유자 버린 더미로 보냅니다.");
            }
            a.Host = null;
            ResetCard(a);
            ToEncounterDiscard(a);
            Say($"{Josa.Eul(a.Name)} 버립니다.");
        }

        /// <summary>어댑토이드 개조 1B — 단계 완료 난입. 처리했으면 true.</summary>
        public bool W93ModokMainSchemeInterrupt()
        {
            if (!IsW93ModokScenario || MainScheme == null) return false;
            if (!W93Code(MainScheme, "50104b") || IsTextBlanked(MainScheme)) return false;
            if (W93SetAsideAdaptoidEnvs.Count == 0)
            {
                Lose("따로 빼 둔 [[어댑토이드]] 환경이 없어 플레이어들이 패배합니다.");
                return true;
            }
            Card env = W93SetAsideAdaptoidEnvs[Rng.Next(W93SetAsideAdaptoidEnvs.Count)];
            W93SetAsideAdaptoidEnvs.Remove(env);
            env.Zone = Zone.Play;
            Play.Add(env);
            Say($"어댑토이드 개조: 따로 빼 둔 {Josa.Eul(env.Name)} 플레이에 놓습니다.");
            W93EnterAdaptoidEnv(env);
            if (W93SetAsideAdaptoidEnvs.Count == 0)
            {
                Lose("따로 빼 둔 [[어댑토이드]] 환경이 없어 플레이어들이 패배합니다.");
                return true;
            }
            Threat = 0;
            var adaptoids = EncounterDiscard.Where(c => W93Code(c, "50113")).ToList();
            foreach (Card m in adaptoids)
            {
                EncounterDiscard.Remove(m);
                m.Zone = Zone.EncounterDeck;
                EncounterDeck.Add(m);
            }
            if (adaptoids.Count > 0)
            {
                Shuffle(EncounterDeck);
                Say($"어댑토이드 개조: 이곳의 위협을 모두 제거하고 어댑토이드 하수인 {adaptoids.Count}명을 조우 덱에 섞습니다.");
            }
            else Say("어댑토이드 개조: 이곳의 위협을 모두 제거합니다.");
            Ui.Refresh();
            return true;
        }

        /// <summary>시티즌 V — 빌런 단계 2단계 활성화 난입. 처리했으면 true.</summary>
        public bool W93CitizenVActivationIntercept()
        {
            if (!W93InVillainPhaseStep2) return false;
            if (!W93CodeIn(Villain, "50129a", "50129b") || IsTextBlanked(Villain)) return false;
            bool engaged = Minions.Any(m => m.EngagedWith == Active && W93IsThunderbolt(m));
            if (!engaged) return false;
            int heal = W93Code(Villain, "50129b") ? 6 : 4;
            Say($"시티즌 V: {Active.Label}가 [[썬더볼트]] 하수인과 교전 중이라 활성화하지 않고 대신 피해 {heal}를 치료합니다.");
            Heal(Villain, heal);
            Ui.Refresh();
            return true;
        }

        /// <summary>빌런 활성화 뒤 — 나노봇.</summary>
        public void W93AfterVillainActivation()
        {
            if (Villain == null || GameEnded) return;
            Card nano = Villain.Attachments.FirstOrDefault(a => W93Code(a, "50116") && !IsTextBlanked(a));
            if (nano != null)
            {
                Say("나노봇: M.O.D.O.K.이 활성화한 뒤 피해 1을 치료합니다.");
                Heal(Villain, 1);
            }
        }

        // ────────────────────────────────────────── 라운드 종료 · 지원대 교체

        public void W93EndOfRound()
        {
            if (!IsW93ThunderboltsScenario || GameEnded) return;
            if (W93Support == null || !AllPlay.Contains(W93Support)) return;
            if (IsTextBlanked(W93Support)) return;
            var candidates = Minions.Where(m => W93IsThunderbolt(m)).ToList();
            if (candidates.Count == 0) return;
            int maxDamage = candidates.Max(m => m.Damage);
            var ties = candidates.Where(m => m.Damage == maxDamage).ToList();
            Card chosen = ties[0];
            if (ties.Count > 1)
            {
                PlayerState first = Players[Math.Max(0, Math.Min(Players.Count - 1, FirstPlayerIndex))];
                using (As(first))
                {
                    Card pick = PickCharacter("썬더볼트 지원대 — 피해가 가장 많은 하수인(동률)", ties);
                    if (pick != null) chosen = pick;
                }
            }
            Card previous = W93SupportMinion;
            if (chosen != previous)
            {
                PlayerState wasEngaged = chosen.EngagedWith;
                if (previous != null && Minions.Contains(previous))
                {
                    W93Support.Attachments.Remove(previous);
                    previous.Host = null;
                    W93SupportMinion = null;
                    if (wasEngaged != null && !wasEngaged.Defeated)
                    {
                        Say($"썬더볼트 지원대: {Josa.Iga(previous.Name)} {Josa.Wa(wasEngaged.Label)} 교전합니다.");
                        W93Engage(previous, wasEngaged);
                    }
                    else previous.EngagedWith = null;
                }
                W93AttachToSupport(chosen);
            }
            else Say($"썬더볼트 지원대: {Josa.Iga(chosen.Name)} 그대로 남습니다.");
            if (W93SupportMinion != null)
            {
                int heal = PlayerCount * (W93Expert ? 2 : 1);
                Say($"썬더볼트 지원대: 장착된 {W93SupportMinion.Name}의 피해 {heal}를 치료합니다.");
                Heal(W93SupportMinion, heal);
                if (W93Expert)
                {
                    AddStatus(W93SupportMinion, Status.Tough, "강인함");
                    Say($"전문가 모드: {W93SupportMinion.Name}에게 강인함 상태 카드를 줍니다.");
                }
            }
            Ui.Refresh();
        }

        // ────────────────────────────────────────── 공격 뒤 반응

        /// <summary>플레이어가 공격한 뒤 — 검·블래스터 반응, 썬더볼트 교전, 행인들.</summary>
        public void W93AfterPlayerAttack(Card attacker, Card target, int dealt)
        {
            if (GameEnded || attacker == null || target == null) return;
            PlayerState player = ControllerOf(attacker) ?? Active;
            bool heroAttack = player != null && attacker == player.Identity;
            // 메인 음모 강제 반응: 썬더볼트 하수인을 공격한 뒤 그 하수인은 공격한 플레이어와 교전.
            if (player != null && Minions.Contains(target) && W93IsThunderbolt(target)
                && MainScheme != null && W93Code(MainScheme, "50130b") && !IsTextBlanked(MainScheme)
                && target.EngagedWith != player)
            {
                if (W93IsSupportMinion(target)) W93EngageFromSupport(target, player);
                else
                {
                    Say($"이탈 요원 검거: {Josa.Iga(target.Name)} {Josa.Wa(player.Label)} 교전합니다.");
                    W93Engage(target, player);
                }
            }
            if (!heroAttack) return;
            using (As(player))
            {
                // 시티즌 V의 검(50132) · 블래스터(50157) 히어로 반응.
                if (dealt > 0 && Form == Form.Hero && Enemies.Contains(target))
                {
                    Card sword = target.Attachments.FirstOrDefault(a => W93Code(a, "50132") && !IsTextBlanked(a));
                    if (sword != null && W93CodeIn(target, "50129a", "50129b")
                        && W93Ask("시티즌 V의 검",
                            "시티즌 V를 공격해 피해를 줬습니다. [physical] [physical] 자원을 소비해 시티즌 V의 검을 버릴까요?",
                            "50132", "육체 자원 2개를 소비해 버린다"))
                    {
                        if (W93SpendMix("pp", "시티즌 V의 검", "50132"))
                        {
                            target.Attachments.Remove(sword);
                            sword.Host = null;
                            ToEncounterDiscard(sword);
                            Say("시티즌 V의 검을 버립니다.");
                        }
                    }
                    Card blaster = target.Attachments.FirstOrDefault(a => W93Code(a, "50157") && !IsTextBlanked(a));
                    if (blaster != null
                        && W93Ask("블래스터",
                            "장착된 적을 공격해 피해를 줬습니다. [energy] [energy] 자원을 소비해 블래스터를 버릴까요?",
                            "50157", "에너지 자원 2개를 소비해 버린다"))
                    {
                        if (W93SpendMix("ee", "블래스터", "50157"))
                        {
                            target.Attachments.Remove(blaster);
                            blaster.Host = null;
                            ToEncounterDiscard(blaster);
                            Say("블래스터를 버립니다.");
                        }
                    }
                }
                // 무고한 행인들(50134): 당신이 적을 공격한 뒤.
                // 항목12 — 환영으로 아군이 대상이 됐으면 적을 공격한 것이 아니다.
                if (Enemies.Contains(target) ||
                    (target.Def != null && (target.Def.Kind == CardType.Minion ||
                                            target.Def.Kind == CardType.Villain)))
                    W93BystandersTrigger(player);
            }
        }

        /// <summary>적이 당신을 공격한 뒤 — 행인들 · 열추적 미사일.</summary>
        public void W93AfterEnemyAttack(Card attacker, Card targetedAlly)
        {
            if (GameEnded || attacker == null || targetedAlly != null) return;
            // 열추적 미사일(50158): 장착된 적이 당신을 공격한 뒤.
            Card missile = attacker.Attachments.FirstOrDefault(a => W93Code(a, "50158") && !IsTextBlanked(a));
            if (missile != null && missile.Counters > 0)
            {
                missile.Counters--;
                Say($"열추적 미사일: 미사일 카운터 1개를 제거하고 간접 피해 2점을 받습니다. (남은 {missile.Counters}개)");
                AssignDamage(2, "열추적 미사일");
                if (missile.Counters <= 0 && attacker.Attachments.Contains(missile))
                {
                    attacker.Attachments.Remove(missile);
                    missile.Host = null;
                    ToEncounterDiscard(missile);
                    Say("열추적 미사일: 카운터가 다 떨어져 버립니다.");
                }
            }
            W93BystandersTrigger(Active);
        }

        private void W93BystandersTrigger(PlayerState player)
        {
            if (player == null || GameEnded) return;
            foreach (Card ob in player.Play.Where(c => W93Code(c, "50134") && !IsTextBlanked(c)).ToList())
            {
                if (GameEnded) break;
                if (ob.Counters <= 0) continue;
                using (As(player))
                {
                    var prompt = new ChoicePrompt
                    {
                        Title = "무고한 행인들",
                        Message = $"공격이 있었습니다. 아무 종류 자원 1개를 소비하거나 메인 음모에 위협 {(W93Expert ? 2 : 1)}을 놓아야 합니다. 그 뒤 행인 카운터 1개를 제거합니다. (남은 {ob.Counters}개)",
                        PreviewCode = "50134",
                        Cancelable = false, CancelLabel = null,   // 2026-12-24 — 둘 중 하나를 반드시 고른다
                    };
                    bool canPay = BuildPaymentOptions(null).Sum(o => o.Value) >= 1;
                    prompt.Add("아무 종류 자원 1개를 소비한다", null,
                        canPay ? null : "소비할 자원이 없습니다", canPay);
                    prompt.Add($"메인 음모에 위협 {(W93Expert ? 2 : 1)}을 놓는다");
                    int pick = Choose(prompt);
                    bool paid = false;
                    if (pick == 0 && canPay) paid = SmPayResource(1, "무고한 행인들", true);
                    if (!paid) PlaceThreat(MainScheme, W93Expert ? 2 : 1, "무고한 행인들");
                    ob.Counters--;
                    Say($"무고한 행인들: 행인 카운터 1개를 제거합니다. (남은 {ob.Counters}개)");
                    if (ob.Counters <= 0)
                    {
                        player.Play.Remove(ob);
                        ResetCard(ob);
                        ToEncounterDiscard(ob);
                        Say("무고한 행인들: 카운터가 다 떨어져 버립니다.");
                    }
                }
            }
        }

        /// <summary>동료가 저지한 뒤 — 비행/사이오닉 인휴먼 선택 반응.</summary>
        public void W93AfterAllyThwart(Card ally, Card scheme)
        {
            if (ally == null || GameEnded || IsTextBlanked(ally)) return;
            if (!AllPlay.Contains(ally)) return;
            PlayerState player = ControllerOf(ally) ?? Active;
            using (As(player))
            {
                if (W93Code(ally, "50105b"))
                {
                    var others = new List<Card>();
                    if (MainScheme != null && MainScheme != scheme && Threat > 0) others.Add(MainScheme);
                    others.AddRange(VisibleSideSchemes().Where(s => s != scheme && s.Threat > 0)); // 구간11 재검수 B
                    if (others.Count == 0) return;
                    if (!W93Ask("비행 인휴먼",
                        "비행 인휴먼이 저지했습니다. 다른 음모에서 위협 1을 제거할까요?",
                        "50105b", "다른 음모에서 위협 1을 제거한다")) return;
                    Card pick = others.Count == 1 ? others[0]
                        : PickCharacter("비행 인휴먼 — 위협을 제거할 음모", others);
                    if (pick != null) RemoveThreat(pick, 1, "비행 인휴먼");
                }
                else if (W93Code(ally, "50106b"))
                {
                    if (W93HoldingCell == null) return;
                    if (!W93Ask("사이오닉 인휴먼",
                        "사이오닉 인휴먼이 저지했습니다. 구금실에서 잠금 카운터 1개를 제거할까요?",
                        "50106b", "잠금 카운터 1개를 제거한다")) return;
                    W93RemoveLockCounters(W93HoldingCell, 1, "사이오닉 인휴먼");
                }
            }
        }

        /// <summary>단단한 음파 속박(50145) — 공격하려 하면 대신 버리고 기절. 막았으면 true.</summary>
        public bool W93BindingsBlockAttack()
        {
            Card bindings = Identity != null
                ? Identity.Attachments.FirstOrDefault(a => W93Code(a, "50145") && !IsTextBlanked(a))
                : null;
            if (bindings == null) return false;
            Identity.Attachments.Remove(bindings);
            bindings.Host = null;
            ToEncounterDiscard(bindings);
            Say("단단한 음파 속박: 공격하는 대신 이 카드를 버립니다. 그 뒤 기절 상태가 됩니다.");
            AddStatus(Identity, Status.Stunned, "기절");
            Ui.Refresh();
            return true;
        }

        /// <summary>방사선 피폭(50153) — 회복한 뒤 손에서 1장 버려 이 카드 버리기(강제).</summary>
        public void W93AfterHeal(Card target)
        {
            if (target == null || GameEnded) return;
            PlayerState player = Players.FirstOrDefault(p => p.Identity == target);
            if (player == null) return;
            foreach (Card a in target.Attachments.Where(x => W93Code(x, "50153") && !IsTextBlanked(x)).ToList())
            {
                using (As(player))
                {
                    Say("방사선 피폭: 회복한 뒤 손에서 카드 1장을 버립니다 → 이 카드를 버립니다.");
                    W93DiscardFromHand(1, "방사선 피폭");
                }
                target.Attachments.Remove(a);
                a.Host = null;
                ToEncounterDiscard(a);
            }
        }

        /// <summary>MACH-IV(50156) — 비행 없는 캐릭터는 기본 방어 불가.</summary>
        public bool W93BasicDefenseAllowed(Card attacker, Card defender)
        {
            if (attacker == null || defender == null) return true;
            if (!W93Code(attacker, "50156") || IsTextBlanked(attacker)) return true;
            return HasTrait(defender, "Aerial");
        }

        /// <summary>관통 부여 — 최고 과학자 · 사이오닉 마체테 · ★부스트 50118.</summary>
        public bool W93AttackPiercing(Card attacker)
        {
            if (attacker == null || attacker.Def == null) return false;
            if (W93Code(attacker, "50125") && !IsTextBlanked(attacker)) return true;
            if (attacker.Attachments.Any(a => W93Code(a, "50118") && !IsTextBlanked(a))) return true;
            if (BoostActivatingEnemy == attacker
                && BoostCards.Any(b => W93Code(b, "50118"))) return true;
            return false;
        }

        /// <summary>원거리 부여 — 최고 과학자 · 사라 가르자 · 블래스터 · 환경 · ★부스트 50160.</summary>
        public bool W93AttackRanged(Card attacker)
        {
            if (attacker == null || attacker.Def == null) return false;
            if (W93CodeIn(attacker, "50125", "50107b") && !IsTextBlanked(attacker)) return true;
            if (attacker.Attachments.Any(a => W93Code(a, "50157") && !IsTextBlanked(a))) return true;
            if (W93IsAdaptoid(attacker) && W93EnvInPlay("50111") != null) return true;
            if (BoostActivatingEnemy == attacker
                && BoostCards.Any(b => W93Code(b, "50160"))) return true;
            return false;
        }

        /// <summary>압살 부여 — 사라 가르자 · 블래스터 · 환경 · ★부스트 50160.</summary>
        public bool W93AttackOverkill(Card attacker)
        {
            if (attacker == null || attacker.Def == null) return false;
            if (W93Code(attacker, "50107b") && !IsTextBlanked(attacker)) return true;
            if (attacker.Attachments.Any(a => W93Code(a, "50157") && !IsTextBlanked(a))) return true;
            if (W93IsAdaptoid(attacker) && W93EnvInPlay("50111") != null) return true;
            if (BoostActivatingEnemy == attacker
                && BoostCards.Any(b => W93Code(b, "50160"))) return true;
            return false;
        }

        /// <summary>외교 제재 ★부스트 아이콘 — 승리 영역 A.I.M. 하수인 수만큼.</summary>
        public int W93DrawBoostPreResolve()
        {
            int icons = 0;
            foreach (Card b in BoostCards.ToList())
            {
                if (!W93Code(b, "50128") || _boostPreResolved.Contains(b)) continue;
                if (BoostAbilityCanceled(b)) continue;   // 구간10
                _boostPreResolved.Add(b);
                int n = W93VictoryAimMinions;
                if (n > 0)
                {
                    icons += n;
                    RecordBoostStarIcons(b, n);   // 구간22 재검수 P1
                    Say($"외교 제재(부스트): 승리 영역의 [[A.I.M.]] 하수인 {n}명 → 부스트 아이콘 +{n}");
                }
            }
            return icons;
        }
    }
}
