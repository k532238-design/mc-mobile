using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine.Cards;

namespace MarvelChampionsPC.Engine
{
    /// <summary>
    /// v3.0 — 매드 타이탄의 그림자 시나리오 5종(에보니 모 · 타워 디펜스 · 타노스 · 헬라 · 로키)의 준비와 진행.
    /// 원작 룰북(mc21)의 SETUP · 강제 난입 · 승리 지시를 그대로 옮겼다. 캠페인은 MtsCampaign.cs.
    /// </summary>
    public sealed partial class Game
    {
        /// <summary>MTS 시나리오 5종 준비 — RunScenarioSetup 에서 한 번 부른다.</summary>
        private void RunMtsScenarioSetup()
        {
            if (!IsMts || Scenario == null) return;
            switch (Scenario.Key)
            {
                case "ebony_maw": SetupEbonyMaw(); break;
                case "tower_defense": SetupTowerDefense(); break;
                case "thanos": SetupThanos(); break;
                case "hela": SetupHela(); break;
                case "loki": SetupLoki(); break;
            }
            MtsCampaignSetup();
            Ui.Refresh();
        }

        // ══════════════════════════════════════════════════════ 1. 에보니 모

        private void SetupEbonyMaw()
        {
            MtsApplyVillainEntryStatus(Villain);
            // 1B(21074) '공개될 때': 각 플레이어는 조우 덱 맨 위에서 [[주문]] 카드가 나올 때까지 버리고 놓는다.
            Say("노웨어 습격 (1B) 공개: 각 플레이어는 [[주문]] 카드를 하나씩 놓습니다.");
            MtsDealSpellsToPlayers("노웨어 습격 (1B)");
            if (EncounterDiscard.Count > 0)
            {
                foreach (Card c in EncounterDiscard)
                {
                    c.Zone = Zone.EncounterDeck;
                    EncounterDeck.Add(c);
                }
                EncounterDiscard.Clear();
                Shuffle(EncounterDeck);
                Say("조우 덱의 버린 카드 더미를 조우 덱에 섞습니다.");
            }
            // 시나리오 구성 전수조사 구간4 — 전문가 에보니 모 (II) '공개될 때'
            // (각 플레이어 주문 1장)는 1B 공개·버린 더미 섞기 뒤에 1회 해결한다.
            if (Setup != null && Setup.Difficulty == Difficulty.Expert && Villain != null)
                OnVillainRevealed(Villain);
        }

        /// <summary>에보니 모의 강제 난입 — 활성화할 때 내 [[주문]] 카드에서 주문 카운터 1개씩.</summary>
        // 웨이브4 재검사 C — activationKind: 0=형태 기준(빌런 단계) · 1=공격 · 2=암약.
        //   카드 효과 활성화는 형태와 종류가 어긋날 수 있어 기절/혼란 취소 판정을 종류로 가른다.
        public void MtsBeforeVillainActivation(Card attacker, PlayerState target, int activationKind = 0)
        {
            if (!IsMts || attacker == null || target == null) return;
            if (attacker != Villain) return;
            // v3.15.12 — C6: 스톤의 지배자(21119) — 타노스 활성화 때 스톤 덱 맨 위를 놓는다.
            MtsBeforeThanosActivation(activationKind);
            // 에보니 모 (I·II·III) — 주문 카운터 제거
            if (attacker.Def.Code == "21071" || attacker.Def.Code == "21072" || attacker.Def.Code == "21073")
            {
                if (IsTextBlanked(attacker)) return;
                var spells = MtsSpellEnvironments(target);
                if (spells.Count == 0) return;
                // 기절·혼란으로 활성화가 취소되면 이 난입도 일어나지 않는다(원작 Q&A).
                // 웨이브4 재검사 — 판정은 활성 플레이어가 아니라 활성화 대상의 형태와
                //   활성화 종류(공격=기절·암약=혼란)로 가른다.
                bool attackActivation = activationKind == 1 || (activationKind == 0 && target.Form == Form.Hero);
                if ((attackActivation && attacker.Stunned) || (!attackActivation && attacker.Confused)) return;
                Say("에보니 모: 활성화할 때 당신의 [[주문]] 카드에서 주문 카운터를 하나씩 제거합니다.");
                foreach (Card s in spells.ToList())
                {
                    if (GameEnded) break;
                    MtsRemoveInvocationCounter(s, "에보니 모");
                }
                Ui.Refresh();
            }
        }

        // ══════════════════════════════════════════════════════ 2. 타워 디펜스

        /// <summary>타워 디펜스의 두 메인 음모(1B 프록시마 · 2B 코버스).</summary>
        public readonly List<Card> TdSchemes = new List<Card>();
        /// <summary>음모별 가속 토큰 수(TdSchemes와 같은 인덱스). 토큰이 놓인 음모에만
        /// 빌런 페이즈 1단계 위협이 더해진다(전역 MainAccel로 합치지 않는다).</summary>
        public readonly int[] TdAccel = new int[2];

        public int TdAccelOf(Card scheme)
        {
            int i = scheme != null ? TdSchemes.IndexOf(scheme) : -1;
            return i >= 0 && i < TdAccel.Length ? Math.Max(0, TdAccel[i]) : 0;
        }

        public int TdAccelTotal => Math.Max(0, TdAccel[0]) + Math.Max(0, TdAccel[1]);

        /// <summary>가속 토큰 1개를 두 메인 음모 중 고른 쪽에 놓는다.</summary>
        public void TdPlaceAccelToken(string reason)
        {
            if (TdSchemes.Count < 2) { MainAccel++; return; }
            var pr = new ChoicePrompt
            {
                Title = "가속 토큰",
                Message = "가속 토큰 1개를 놓을 메인 음모를 고르세요. 토큰이 놓인 음모에만 빌런 페이즈마다 위협이 더해집니다." +
                          (string.IsNullOrEmpty(reason) ? "" : $" ({reason})"),
                Cancelable = false
            };
            for (int i = 0; i < 2; i++)
            {
                Card s = TdSchemes[i];
                int threat = i == 0 ? Threat : s.Threat;
                pr.Add($"{s.Name} (위협 {threat}/{TdSchemeCap} · 가속 {TdAccel[i]})");
            }
            int pick = Choose(pr);
            if (pick < 0 || pick > 1) pick = 0;
            TdAccel[pick]++;
            Say($"{reason}: '{TdSchemes[pick].Name}'에 가속 토큰 1개 (이 음모 가속 {TdAccel[pick]} · 합계 {TdAccelTotal})");
            Ui.Refresh();
        }

        /// <summary>가속 토큰 1개를 고른 음모에서 제거한다. 제거했으면 true.</summary>
        public bool TdRemoveAccelToken(string reason)
        {
            if (TdAccelTotal <= 0) return false;
            int pick;
            if (TdAccel[0] > 0 && TdAccel[1] > 0)
            {
                var pr = new ChoicePrompt
                {
                    Title = "가속 토큰 제거",
                    Message = "가속 토큰 1개를 제거할 메인 음모를 고르세요.",
                    Cancelable = false
                };
                for (int i = 0; i < 2; i++)
                    pr.Add($"{TdSchemes[i].Name} (가속 {TdAccel[i]})");
                pick = Choose(pr);
                if (pick < 0 || pick > 1) pick = 0;
            }
            else pick = TdAccel[0] > 0 ? 0 : 1;
            TdAccel[pick]--;
            Say($"{reason}: '{TdSchemes[pick].Name}'의 가속 토큰 1개를 제거합니다. (이 음모 가속 {TdAccel[pick]} · 합계 {TdAccelTotal})");
            Ui.Refresh();
            return true;
        }
        public Card TdTower;
        public Card TdFocusedDefense;

        public bool TdIsProxima(Card c)
        {
            if (c == null || c.Def == null) return false;
            return c.Def.Code == "21092" || c.Def.Code == "21093" || c.Def.Code == "21094";
        }

        public bool TdIsCorvus(Card c)
        {
            if (c == null || c.Def == null) return false;
            return c.Def.Code == "21095" || c.Def.Code == "21096" || c.Def.Code == "21097";
        }

        public int TdSchemeCap => 6 * PlayerCount;
        public int TdTowerCap => 9 * PlayerCount;

        /// <summary>결정 사안 11 — 셋업 때 어벤져스 타워에 놓는 영웅당 피해(표준 1·전문가 2·히로익 3).
        /// 히로익 난이도 모드가 따로 없어 Extreme 값으로 받는다(현재 도달 경로는 표준·전문가).</summary>
        public static int TdSetupDamagePerHero(Difficulty d) =>
            d == Difficulty.Expert ? 2 : d == Difficulty.Extreme ? 3 : 1;

        private void SetupTowerDefense()
        {
            bool expert = Setup.Difficulty == Difficulty.Expert;
            CrewVillains.Clear();
            CrewUnderVillains.Clear();
            TdSchemes.Clear();
            TdAccel[0] = 0; TdAccel[1] = 0;
            // 프록시마 (I / II), 코버스 (I / II) — 전문가는 (II / III)
            string prox = expert ? "21093" : "21092";
            string corvus = expert ? "21096" : "21095";
            Card p = NewCard(prox);
            p.Zone = Zone.Play; p.MaxHp = p.Def.Hp * PlayerCount;
            Card c = NewCard(corvus);
            c.Zone = Zone.Play; c.MaxHp = c.Def.Hp * PlayerCount;
            CrewVillains.Add(p);
            CrewVillains.Add(c);
            VillainStage = 0;
            // 메인 음모 2장 — 1B(프록시마)는 엔진 메인 음모, 2B(코버스)는 따로 추적한다.
            MainScheme = NewCard("21098");
            MainScheme.Zone = Zone.Play;
            // v3.6 — 원작 시작 위협 1[per_hero]씩(두 장 모두).
            MainScheme.Threat = MainSchemeStartThreat(MainScheme.Def);
            Threat = MainScheme.Threat;
            Card second = NewCard("21099");
            second.Zone = Zone.Play;
            second.Threat = MainSchemeStartThreat(second.Def);
            TdSchemes.Add(MainScheme);
            TdSchemes.Add(second);
            // 어벤져스 타워 (요새 면)
            // v3.15.12 — C9: 조우 덱에 섞여 있던 셋업 사본을 **덱에서 꺼내** 쓴다(중복 제거).
            TdTower = MtsTakeFromEncounter("21100a") ?? NewCard("21100a");
            TdTower.Zone = Zone.Play;
            TdTower.MaxHp = 0;
            Play.Add(TdTower);
            // 결정 사안 11 — 셋업 피해: 영웅당 표준 1·전문가 2·히로익 3.
            TdDamageTower(TdSetupDamagePerHero(Setup.Difficulty) * PlayerCount, "셋업");
            // 집중 방어 — 2B에 장착(코버스가 처음 활성 빌런)
            TdFocusedDefense = MtsTakeFromEncounter("21101") ?? NewCard("21101");
            TdFocusedDefense.Zone = Zone.Play;
            TdFocusedDefense.Host = second;
            second.Attachments.Add(TdFocusedDefense);
            SetTdActive(1, "집중 방어 (2A)");
            Say("타워 디펜스: 빌런 2명과 메인 음모 2장이 동시에 플레이 영역에 있습니다.");
            Say($"  {p.Name} HP {p.MaxHp} · {c.Name} HP {c.MaxHp}");
            Say($"  어벤져스 타워 (요새) — 이곳에 피해 {TdTowerCap}점이 모이면 손상 면으로 뒤집힙니다.");
            // 2A(21099a) '공개될 때': 각 플레이어는 블랙 오더 포위병 1장을 찾아 교전 상태로 놓는다.
            foreach (PlayerState pl in LivingPlayersFromFirst())
            {
                if (pl.Defeated) continue;
                Card minion = MtsTakeFromEncounter("21102") ?? (CardDatabase.All.ContainsKey("21102") ? NewCard("21102") : null);
                if (minion == null) continue;
                using (As(pl))
                {
                    Say($"{pl.Label}: 블랙 오더 포위병을 찾아 교전 상태로 놓습니다.");
                    PutMinion(minion, false);   // v3.15.8 — 셋업: 놓기
                }
            }
            if (EncounterDeck.Count > 0) Shuffle(EncounterDeck);
            Ui.Animate(AnimKind.BigBanner, null, "타워 디펜스!");
            Ui.Sound(SoundKind.Bad);
        }

        public void SetTdActive(int index, string reason)
        {
            if (CrewVillains.Count == 0) return;
            index = Math.Max(0, Math.Min(CrewVillains.Count - 1, index));
            ActiveCrewIndex = index;
            Villain = CrewVillains[index];
            Say($"활성 빌런 → {Villain.Name} ({reason})");
            Ui.Refresh();
        }

        /// <summary>지금 활성 빌런의 메인 음모(프록시마=0, 코버스=1).</summary>
        public int TdActiveSchemeIndex
        {
            get
            {
                if (TdFocusedDefense != null && TdFocusedDefense.Host != null)
                {
                    int i = TdSchemes.IndexOf(TdFocusedDefense.Host);
                    if (i >= 0) return i;
                }
                return ActiveCrewIndex;
            }
        }

        /// <summary>타워 디펜스 — 메인 음모 위협은 두 장 모두에 놓인다.</summary>
        private void TdPlaceThreat(int amount, string source)
        {
            // 빌런이 암약할 때는 그 빌런의 음모에만.
            if (!string.IsNullOrEmpty(source) && source.EndsWith("암약", StringComparison.Ordinal))
            {
                TdAddThreat(TdActiveSchemeIndex, amount, source);
                return;
            }
            TdAddThreatBoth(amount, source);
        }

        public void TdAddThreatBoth(int amount, string source)
        {
            TdAddThreat(0, amount, source);
            if (!GameEnded) TdAddThreat(1, amount, source);
        }

        public void TdAddThreat(int index, int amount, string source)
        {
            if (amount <= 0 || index < 0 || index >= TdSchemes.Count || GameEnded) return;
            Card s = TdSchemes[index];
            int before = index == 0 ? Threat : s.Threat;
            int after = before + amount;
            if (index == 0) Threat = after; else s.Threat = after;
            Say($"{s.Name}에 위협 {amount} ({source}) → {after}/{TdSchemeCap}");
            // 2026-12-26 2차 — 위협 상승 수치(+N)를 UI 가 푸른 별모양 배지로 띄운다.
            Ui.Animate(AnimKind.Flash, s.Uid, "+" + amount);
            Ui.Sound(SoundKind.Bad);
            if (after >= TdSchemeCap) TdSchemeOverflow(index);
            Ui.Refresh();
        }

        /// <summary>메인 음모가 완료되려 할 때 — 대신 위협을 모두 제거하고 강제 난입 효과.</summary>
        private void TdSchemeOverflow(int index)
        {
            Card s = TdSchemes[index];
            Say($"{s.Name}: 단계가 완료되려 하므로 대신 이 단계의 위협을 모두 제거합니다.");
            ConfirmSchemeCompletion(s, "메인 음모 완성!");   // 타워 피해로 패배하기 전에 원인 확인
            if (index == 0) Threat = 0; else s.Threat = 0;
            Ui.Animate(AnimKind.Banner, null, "위협 초기화!");
            if (index == 0)
            {
                // 1B — 어벤져스 타워에 6[per_hero] 피해
                Say("포위 공격 (1B): 어벤져스 타워에 피해 " + (6 * PlayerCount) + "점");
                TdDamageTower(6 * PlayerCount, "포위 공격 (1B)");
            }
            else
            {
                // 2B — 각 플레이어에게 뒷면 조우 카드 1장
                Say("타노스의 군대 (2B): 각 플레이어에게 뒷면 조우 카드 1장");
                foreach (PlayerState pl in PlayersInPlayerOrder())
                {
                    if (pl.Defeated || GameEnded) continue;
                    MtsGiveFacedownEncounter(pl, "타노스의 군대 (2B)");
                }
            }
            Ui.Refresh();
        }

        /// <summary>타워 디펜스 메인 음모에서 위협 제거(단계는 완료되지 않는다).</summary>
        public void TdRemoveThreat(Card scheme, int amount, string source, ThreatRemovalSource via)
        {
            if (scheme == null || amount <= 0) return;
            // 웨이브4 재검사 — 공용 RemoveThreat를 우회하므로 이벤트 위협 보정과
            //   위기 무시 효과도 여기서 같은 기준으로 적용한다.
            amount = ApplyEventThreatBonus(amount, source);
            // v3.8.4 — 위기 아이콘은 플레이어 카드의 메인 음모 위협 제거만 막는다(조우 카드 능력은 통과).
            if (CrisisInPlay && !MtsIgnoreCrisis && !(SmIgnoreCrisis && via == ThreatRemovalSource.HeroThwart && source == "기본 저지") && !Wave4IgnoresCrisis && !IsEncounterThreatRemoval(via))
            {
                Say("위기 아이콘 때문에 플레이어 카드로는 메인 음모의 위협을 제거할 수 없습니다.");
                Ui.Sound(SoundKind.Bad);
                return;
            }
            int idx = TdSchemes.IndexOf(scheme);
            int before = idx == 0 ? Threat : scheme.Threat;
            int real = Math.Min(amount, before);
            int after = before - real;
            if (idx == 0) Threat = after; else scheme.Threat = after;
            Say($"{scheme.Name}에서 위협 {real} 제거 → {after}/{TdSchemeCap}" + (source != null ? $" ({source})" : ""));
            // 2026-12-26 2차 — 실제로 제거된 양을 "-N" 으로 보낸다(UI 가 푸른 별모양 배지로 띄운다).
            Ui.Animate(AnimKind.Flash, scheme.Uid, real > 0 ? "-" + real : null);
            Ui.Sound(SoundKind.Thwart);
            if (real > 0 && after <= 0 && via == ThreatRemovalSource.HeroThwart)
                V194OfferTotalDomination(scheme, source, via);
            Ui.Refresh();
        }

        /// <summary>어벤져스 타워에 피해 — 요새 면은 9[per_hero]에서 뒤집히고, 손상 면은 그때 패배.</summary>
        public void TdDamageTower(int amount, string source)
        {
            if (TdTower == null || amount <= 0 || GameEnded) return;
            TdTower.Damage += amount;
            Say($"어벤져스 타워에 피해 {amount}점 ({source}) → {TdTower.Damage}/{TdTowerCap}");
            Ui.Animate(AnimKind.Shake, TdTower.Uid, amount.ToString());
            Ui.Sound(SoundKind.HitHeavy);
            if (TdTower.Def.Code == "21100a")
            {
                if (TdTower.Damage >= TdTowerCap)
                {
                    Say("어벤져스 타워: 피해를 모두 제거하고 손상 면으로 뒤집습니다.");
                    TdTower.Damage = 0;
                    TdFlipTower("21100");
                }
            }
            else if (TdTower.Damage >= TdTowerCap)
            {
                Lose("어벤져스 타워가 파괴되었습니다.");
                return;
            }
            Ui.Refresh();
        }

        private void TdFlipTower(string code)
        {
            Card old = TdTower;
            Card next = NewCard(code);
            next.Zone = Zone.Play;
            next.MaxHp = 0;
            next.Damage = 0;
            // 웨이브4 재검사 — 타워 환경은 놓인 플레이어 영역에 그대로 두고,
            //   손상 면 '공개될 때'는 전 플레이어의 어벤져스 타워 서포트를 모두 버린다.
            PlayerState towerOwner = Players.FirstOrDefault(p => p != null && p.Play.Contains(old)) ?? Active;
            foreach (PlayerState p in Players) p.Play.Remove(old);
            PreserveReplacedFace(old);
            towerOwner.Play.Add(next);
            TdTower = next;
            Say($"어벤져스 타워 → '{next.Name}'");
            Ui.Animate(AnimKind.BigBanner, null, "타워 손상!");
            Ui.Sound(SoundKind.Bad);
            foreach (PlayerState p in Players)
                foreach (Card sup in p.Play.Where(c => c.Def.Code == "21020" || c.Def.Code == "03024" || c.Def.Code == "04021").ToList())   // 정리1A C15 — 손상 면 버림은 전 재판 사본 적용
                {
                    Say("어벤져스 타워: 다른 어벤져스 타워를 모두 버립니다.");
                    using (As(p)) DiscardFromPlay(sup, "어벤져스 타워 (손상)");
                }
            Ui.Refresh();
        }

        /// <summary>프록시마가 공격할 때 — 타워 피해 1 또는 이번 공격 +2.</summary>
        public int TdProximaAttackChoice(int amount)
        {
            var p = new ChoicePrompt
            {
                Title = "프록시마 미드나이트",
                Message = "어벤져스 타워에 피해 1점을 주거나, 이번 공격에 공격 +2를 줄 수 있습니다.",
                PreviewCode = "21092",
                Cancelable = false
            };
            p.Add("어벤져스 타워에 피해 1점");
            p.Add("이번 공격 공격 +2");
            if (Choose(p) == 0)
            {
                TdDamageTower(1, "프록시마 미드나이트");
                return amount;
            }
            Say("프록시마 미드나이트: 이번 공격 공격 +2");
            return amount + 2;
        }

        /// <summary>코버스의 방어되지 않은 공격 — 조우 덱 맨 위를 버리고 부스트 아이콘만큼 타워 피해.</summary>
        public void TdCorvusUndefended(Card corvus)
        {
            if (!IsTowerDefense || corvus == null) return;
            Card top;
            int icons = V192DiscardTopBoost(out top);   // 구간14 재검수 A
            if (top == null) return;
            Say($"코버스 글레이브: 방어되지 않은 공격 → 조우 덱 맨 위 {top.Name} (부스트 아이콘 {icons})");
            if (icons > 0) TdDamageTower(icons, "코버스 글레이브");
        }

        /// <summary>타워 디펜스 빌런의 다음 단계 코드(정상은 I→II, 전문가는 II→III). 없으면 null.</summary>
        public string TdNextStageCode(Card villain)
        {
            if (villain == null || villain.Def == null) return null;
            bool expert = Setup.Difficulty == Difficulty.Expert;
            if (TdIsProxima(villain))
                return villain.Def.Code == "21092" ? "21093" : (expert && villain.Def.Code == "21093" ? "21094" : null);
            if (TdIsCorvus(villain))
                return villain.Def.Code == "21095" ? "21096" : (expert && villain.Def.Code == "21096" ? "21097" : null);
            return null;
        }

        /// <summary>두 빌런 중 하나가 체력 0이 되었을 때.</summary>
        /// <remarks>
        /// v3.6 — 원작: "상대 빌런이 남은 체력을 가지고 있는 동안 격파될 수 없다."
        ///  먼저 0이 된 빌런은 체력을 1로 되돌리지 않고 **체력 0(미격파)** 으로 남긴다.
        ///  다른 빌런도 0이 되는 순간 두 빌런이 함께 격파되어 다음 단계로 넘어가거나(최종 단계면) 승리한다.
        ///  (v3.5 까지는 체력을 1로 되돌려 두 빌런 모두 HP 1에서 멈춰 영원히 깰 수 없었다.)
        /// </remarks>
        public void TdVillainDefeated(Card villain)
        {
            if (villain == null || !CrewVillains.Contains(villain)) return;
            if (villain.Damage < villain.MaxHp) villain.Damage = villain.MaxHp;   // 체력 0 유지(되돌리지 않는다)
            Card other = CrewVillains.FirstOrDefault(v => v != villain && v.Damage < v.MaxHp);
            if (other != null)
            {
                Say($"{villain.Name}: 체력 0 — {Josa.Iga(other.Name)} 남은 체력을 가지고 있는 동안 격파될 수 없습니다.");
                Ui.Animate(AnimKind.Banner, null, "격파 불가!");
                Ui.Refresh();
                return;
            }
            TdDefeatBoth();
        }

        /// <summary>v3.6 — 두 빌런이 함께 격파되었을 때의 처리(다음 단계 또는 승리).</summary>
        private void TdDefeatBoth()
        {
            var olds = CrewVillains.ToList();
            if (olds.Count == 0) return;
            var nexts = new List<string>();
            foreach (Card v in olds) nexts.Add(TdNextStageCode(v));
            bool anyNext = nexts.Any(n => n != null);
            if (!anyNext)
            {
                foreach (Card v in olds)
                {
                    CrewVillains.Remove(v);
                    Say($"{v.Name} 격파!");
                }
                Ui.Animate(AnimKind.BigBanner, null, "두 빌런 격파!");
                Ui.Sound(SoundKind.Win);
                Win("프록시마 미드나이트와 코버스 글레이브를 모두 쓰러뜨렸습니다!");
                return;
            }
            Ui.Animate(AnimKind.BigBanner, null, "2페이즈!");
            Ui.Sound(SoundKind.Phase);
            int carried = ActiveCrewIndex;
            for (int i = 0; i < olds.Count; i++)
            {
                Card old = olds[i];
                string next = nexts[i];
                if (next == null)
                {
                    // 함께 격파되지만 다음 단계가 없는 쪽(비대칭)은 플레이에서 제거한다.
                    CrewVillains.Remove(old);
                    Say($"{old.Name} 격파!");
                    continue;
                }
                Card nu = NewCard(next);
                nu.Zone = Zone.Play;
                nu.MaxHp = nu.Def.Hp * PlayerCount;
                nu.Status = old.Status;
                // 웨이브4 재검사 — 부분 기절/혼란/강인함 상태 카드 수도 다음 단계로 승계한다.
                nu.StunCards = old.StunCards;
                nu.ConfuseCards = old.ConfuseCards;
                nu.ToughCards = old.ToughCards;
                foreach (Card a in old.Attachments.ToList())
                {
                    old.Attachments.Remove(a);
                    nu.Attachments.Add(a);
                    a.Host = nu;
                }
                int idx = CrewVillains.IndexOf(old);
                if (idx >= 0) CrewVillains[idx] = nu; else CrewVillains.Add(nu);
                Say($"{Josa.Iga(old.Name)} 쓰러졌습니다! 다음 단계 {nu.Name} 등장 — HP {nu.MaxHp}");
                MtsOnVillainRevealed(nu, new List<string>());
            }
            if (CrewVillains.Count == 0)
            {
                Win("프록시마 미드나이트와 코버스 글레이브를 모두 쓰러뜨렸습니다!");
                return;
            }
            ActiveCrewIndex = Math.Max(0, Math.Min(CrewVillains.Count - 1, carried));
            Villain = CrewVillains[ActiveCrewIndex];
            Ui.Refresh();
        }

        /// <summary>플레이어 페이즈가 끝나면 집중 방어를 다른 메인 음모로.</summary>
        public void MtsOnPlayerPhaseEnd()
        {
            if (!IsTowerDefense || TdFocusedDefense == null || CrewVillains.Count == 0) return;
            Card cur = TdFocusedDefense.Host;
            Card other = TdSchemes.FirstOrDefault(s => s != cur);
            if (other == null) return;
            if (cur != null) cur.Attachments.Remove(TdFocusedDefense);
            TdFocusedDefense.Host = other;
            other.Attachments.Add(TdFocusedDefense);
            int idx = TdSchemes.IndexOf(other);
            // 두 빌런이 모두 있으면 그 음모의 빌런이 활성. 하나만 남았으면 그 빌런.
            int vi = CrewVillains.Count == 1 ? 0 : Math.Min(idx, CrewVillains.Count - 1);
            SetTdActive(vi, "집중 방어 이동");
            Say("집중 방어가 다른 메인 음모로 옮겨집니다.");
        }

        /// <summary>
        /// 빌런 페이즈 1단계 — 두 메인 음모 각각에 위험 증가 + 가속 아이콘 등 공통분,
        /// 그리고 그 음모에 놓인 가속 토큰만큼만 더한다.
        /// </summary>
        public void TdVillainPhaseStepOne()
        {
            PhaseBanner("위험 단계");
            StageLabel = "위험 증가 단계";
            SayStage(StageLabel);
            int esc = CurrentMainStage != null ? CurrentMainStage.Esc : 1;
            int accel = AccelTotal();   // 가속 아이콘·시나리오 보정(음모별 토큰 제외)
            int baseAmount = esc * PlayerCount + accel;
            for (int i = 0; i < TdSchemes.Count && i < 2; i++)
            {
                int amount = baseAmount + TdAccel[i];
                Say($"1) '{TdSchemes[i].Name}'에 위협 {amount}" +
                    $" (위험 증가 {esc * PlayerCount}" +
                    (accel > 0 ? $" + 가속 아이콘 등 {accel}" : "") +
                    (TdAccel[i] > 0 ? $" + 이 음모 가속 토큰 {TdAccel[i]}" : "") + ")");
                TdAddThreat(i, amount, "빌런 페이즈");
                if (GameEnded) return;
            }
        }

        /// <summary>타워 디펜스 전용 빌런 페이즈.</summary>
        public void RunTowerDefenseVillainPhase()
        {
            Phase = Phase.Villain;
            Wave3VillainPhaseStart();   // 구간17 P5 자매의 경쟁(18025)
            foreach (PlayerState p in PlayersInPlayerOrder()) p.MisterKnifeTreacherySurgedThisPhase = false;
            if (PlayerCount > 1 && !FirstPlayer.Defeated) ActiveIndex = FirstPlayerIndex;
            Say($"── 빌런 페이즈 (라운드 {Round}) ──");
            PhaseTransitionBanner();
            PhaseBanner("적군 턴!", true);

            TdVillainPhaseStepOne();
            if (GameEnded) return;
            if (GameEnded) return;
            DuoVillainPhaseStepOne();
            if (GameEnded) return;
            Ui.Pause(200);

            // 2) 활성 빌런만 활성화
            PhaseBanner("빌런 단계");
            StageLabel = "빌런 단계";
            SayStage(StageLabel);
            foreach (PlayerState p in PlayersInPlayerOrder())
            {
                if (GameEnded) break;
                if (p.Defeated) continue;
                if (PlayerCount > 1) Ui.FocusPlayer(p.Index);
                using (As(p))
                {
                    if (PlayerCount > 1) ClearBoostState();
                    VillainActivation();
                }
            }
            if (GameEnded) return;

            // 2b) 하수인 활성화 — 악당 하수인의 부스트로 활성화 도중 새로 교전한
            //     하수인도 같은 단계에서 활성화한다.
            ActivateRemainingMinions(new HashSet<Card>());
            if (GameEnded) return;

            // 3) 조우 카드
            PhaseBanner("조우 단계");
            StageLabel = "조우 단계";
            SayStage(StageLabel);
            DealEncounterCards();
            if (GameEnded) return;
            StageLabel = "플레이어 단계";
            PhaseBanner("플레이어 턴!");
            EndOfVillainPhase();
        }

        // ══════════════════════════════════════════════════════ 3. 타노스

        private void SetupThanos()
        {
            MtsApplyVillainEntryStatus(Villain);
            MtsSetupInfinityGauntlet();
            // 1B(21114) '공개될 때': 스톤 덱 맨 위를 놓고, 생크추어리 부가 음모를 찾아 공개.
            MtsDrawStone("인피니티 스톤 (1B)");
            Card bio = MtsTakeFromEncounter("21116") ?? NewCard("21116");
            PutSideScheme(bio, "인피니티 스톤 (1B)");
            if (EncounterDeck.Count > 0) Shuffle(EncounterDeck);
            // 시나리오 구성 전수조사 구간4 — 전문가 타노스 (II) '공개될 때'
            // (타노스의 투구 탐색)는 건틀렛·1B 공개 뒤에 1회 해결한다.
            if (Setup != null && Setup.Difficulty == Difficulty.Expert && Villain != null)
                OnVillainRevealed(Villain);
        }

        public void MtsApplyVillainEntryStatus(Card v)
        {
            if (v == null) return;
            // 타노스 — 강인함(단계 II·III)
            if (v.Def.Code == "21112" || v.Def.Code == "21113") v.Status |= Status.Tough;
        }

        public bool MtsIsStalwart(Card c)
        {
            if (c == null || c.Def == null) return false;
            // 웨이브4 재검사 D — 본문이 무효면 인쇄 확고도, 망토가 주는 확고도 없다.
            if (IsTextBlanked(c)) return false;
            switch (c.Def.Code)
            {
                case "21111": case "21112": case "21113":   // 타노스
                case "21162": case "21163":                 // 로키 — 전사 · 왕
                    return true;
            }
            if (c.Attachments.Any(a => a.Def.Code == "21148" && !IsTextBlanked(a))) return true;   // 헬라의 망토
            return false;
        }

        /// <summary>타노스의 투구 — 빌런 보복 1.</summary>
        public int MtsVillainRetaliateBonus()
        {
            if (!IsMts || Villain == null) return 0;
            int v = 0;
            if (Villain.Attachments.Any(a => a.Def.Code == "21118" && !IsTextBlanked(a))) v += 1;
            // v3.15.12 — C17: 코버스의 글레이브(21104) — 장착된 빌런은 보복 1.
            if (Villain.Attachments.Any(a => a.Def.Code == "21104" && !IsTextBlanked(a))) v += 1;
            return v;
        }

        /// <summary>활성 빌런이 아닌 빌런의 보복 보정 — 코버스의 글레이브(21104).</summary>
        public int MtsRetaliateBonusFor(Card c)
        {
            // 웨이브4 재검사 — 비활성 코버스를 공격해도 글레이브의 보복 1은 발동한다.
            //   활성 빌런 쪽은 MtsVillainRetaliateBonus가 이미 세므로 중복하지 않는다.
            if (c == null || c == Villain || c.Def == null) return 0;
            return c.Attachments.Any(a => a.Def.Code == "21104" && !IsTextBlanked(a)) ? 1 : 0;
        }

        /// <summary>헬라 — 승리 영역의 부가 음모 1장당 공격·암약 +1.</summary>
        public int MtsVillainStatBonus()
        {
            if (!IsHela || Villain == null) return 0;
            return MtsHelaVictoryCount();
        }

        public int MtsHelaVictoryCount()
        {
            // 웨이브4 재검사 D — 본문은 "승리 표시 영역의 부가 음모 1장마다"라 헬라 사슬
            // 3장만이 아니라 캠페인·모듈러 부가 음모가 승리 영역에 있어도 센다
            // (21149 헬라의 영역 · 21151 니플헤임의 황야도 같은 수를 쓴다).
            return VictoryDisplay.Count(c => c.Def != null && c.Def.Kind == CardType.SideScheme);
        }

        // ══════════════════════════════════════════════════════ 4. 헬라

        public Card MtsOdin;
        private object _mtsIllusionPreventKey;   // 구간21 재검수 — 환영의 대가가 방지한 공격 식별
        /// <summary>헬라가 부상(무한 체력) 면인가.</summary>
        public bool MtsHelaWounded
        {
            get { return Villain != null && (Villain.Def.Code == "21136b" || Villain.Def.Code == "21137b"); }
        }

        private void SetupHela()
        {
            bool expert = Setup.Difficulty == Difficulty.Expert;
            // 헬라 — 신비 면(A1/B1)에서 시작. 단계 대신 면을 뒤집는다.
            Card hela = NewCard(expert ? "21137a" : "21136a");
            hela.Zone = Zone.Play;
            hela.MaxHp = MtsHelaMaxHp(hela);
            hela.Damage = 0;
            Villain = hela;
            VillainStage = 0;
            // 오딘 (포로) — 메인 음모에 장착
            MtsOdin = MtsTakeFromEncounter("21139a") ?? NewCard("21139a");
            MtsOdin.Zone = Zone.Play;
            MtsOdin.Host = MainScheme;
            MtsOdin.MaxHp = MtsOdin.Def.Hp;
            MainScheme.Attachments.Add(MtsOdin);
            Say("오딘을 [[포로]] 면이 앞면이 되도록 메인 음모에 장착합니다.");
            // v3.15.12 — C9: 오딘(왕) 21139b 는 조우 덱에 섞지 않고 따로 놓았다가 풀려날 때 쓴다.
            {
                Card kingCard = MtsTakeFromEncounter("21139b");
                if (kingCard != null) { kingCard.Zone = Zone.SetAside; SetAside.Add(kingCard); }
            }
            // 그니파헬리르 + 가름을 공개, 나머지는 게임 밖에 따로 놓는다.
            Card gni = MtsTakeFromEncounter("21140") ?? NewCard("21140");
            PutSideScheme(gni, "오딘의 고통 (1A)");
            Card garm = MtsTakeFromEncounter("21143") ?? NewCard("21143");
            PutMinion(garm);
            PlayerState first = FirstPlayer;
            if (garm != null && first != null) garm.EngagedWith = first;
            Say("가름은 첫 번째 플레이어와 교전합니다.");
            foreach (string code in new[] { "21142", "21141", "21144", "21145" })
            {
                Card s = MtsTakeFromEncounter(code);
                if (s == null) s = NewCard(code);
                s.Zone = Zone.SetAside;
                SetAside.Add(s);
            }
        }

        public int MtsHelaMaxHp(Card hela)
        {
            if (hela == null) return 10;
            // 웨이브4 재검사 D — 전문가 B1(21137a)은 승리 영역 부가 음모 1장마다
            // 체력 +3[per_hero]다(표준 A1은 +2[per_hero]). 전에는 둘 다 +2였다.
            int perScheme = hela.Def.Code == "21137a" ? 3 : 2;
            int per = MtsHelaVictoryCount() * perScheme;
            return (hela.Def.Hp + per) * PlayerCount;
        }

        private void MtsRefreshHelaHp()
        {
            if (!IsHela || Villain == null || MtsHelaWounded) return;
            int max = MtsHelaMaxHp(Villain);
            if (max != Villain.MaxHp)
            {
                Villain.MaxHp = max;
                if (Villain.Damage > max) Villain.Damage = max;
                Say($"헬라: 승리 영역만큼 최대 체력이 바뀝니다 → {Villain.MaxHp}");
            }
        }

        /// <summary>헬라가 격파되려 할 때 — 오딘이 잡혀 있으면 부상 면으로 뒤집는다.</summary>
        private bool MtsHelaTryDefeatFlip()
        {
            if (!IsHela || Villain == null) return false;
            if (MtsHelaWounded)
            {
                // 부상 면은 인쇄된 체력이 없어 격파되지 않는다.
                Say("헬라 (부상): 격파될 수 없습니다. (부가 음모를 격파해야 신비 면으로 돌아갑니다)");
                return true;
            }
            bool odinCaptive = MtsOdin != null && MainScheme != null && MainScheme.Attachments.Contains(MtsOdin);
            if (odinCaptive)
            {
                Say("오딘의 고통 (1B): 헬라가 격파되려 하므로 장착물을 모두 버리고 [[부상]] 면으로 뒤집습니다.");
                foreach (Card a in Villain.Attachments.ToList()) DiscardFromPlay(a, "오딘의 고통 (1B)");
                MtsFlipHela();
                return true;
            }
            return false;   // 오딘이 풀려 있으면 격파 = 승리
        }

        /// <summary>헬라 면 뒤집기 — 체력은 초기화되고 상태 카드는 남는다.</summary>
        private void MtsFlipHela()
        {
            if (Villain == null) return;
            bool expert = Setup.Difficulty == Difficulty.Expert;
            string nextCode = MtsHelaWounded
                ? (expert ? "21137a" : "21136a")
                : (expert ? "21137b" : "21136b");
            Status st = Villain.Status;
            int stun = Villain.StunCards, conf = Villain.ConfuseCards, tough = Villain.ToughCards;
            Card next = NewCard(nextCode);
            next.Zone = Zone.Play;
            // v3.5 — 부상 면은 인쇄된 체력이 없다("헬라는 격파될 수 없습니다"). 9999 같은 임의값을 쓰지 않고
            //   '체력 없음'으로 표시한다 — 피해를 받지 않고, 체력바도 그리지 않는다.
            bool woundedSide = nextCode.EndsWith("b");
            next.NoHitPoints = woundedSide;
            next.MaxHp = woundedSide ? 0 : MtsHelaMaxHp(next);
            next.Status = st;
            next.StunCards = stun;
            next.ConfuseCards = conf;
            next.ToughCards = tough;
            // 웨이브4 재검사 D — 뒤집기는 빌런 단계 진행과 같아 체력만 초기화되고
            // 상태·소진·카운터·쌓인 뒷면 부스트 카드는 승계된다(전에는 소진·카운터·
            // 뒷면 부스트가 뒤집힌 면에서 사라졌다).
            // 큰 변경(2026-12-25) — 부상 면에 쌓인 피해 토큰은 뒤집으면 초기화되고
            // (새 면 Damage 0), 강인함 장수·임시 보정·부여 특성도 같은 카드
            // 뒤집기라 승계한다(RRG Flip — 같은 타입이면 토큰·상태 유지).
            // 전에는 ToughCards가 0으로 리셋돼 강인함 플래그와 장수가 어긋났다.
            next.Damage = 0;
            next.Exhausted = Villain.Exhausted;
            next.Counters = Villain.Counters;
            next.TempAtk = Villain.TempAtk;
            next.TempThw = Villain.TempThw;
            next.TempDef = Villain.TempDef;
            next.GrantedTraits.AddRange(Villain.GrantedTraits);
            next.FacedownBoosts.AddRange(Villain.FacedownBoosts);
            Villain.FacedownBoosts.Clear();
            foreach (Card a in Villain.Attachments.ToList())
            {
                Villain.Attachments.Remove(a);
                next.Attachments.Add(a);
                a.Host = next;
            }
            Villain = next;
            Say($"헬라가 뒤집힙니다 → '{next.Name}'" + (MtsHelaWounded ? " (체력 없음 · 격파 불가)" : $" (HP {next.MaxHp})"));
            Ui.Animate(AnimKind.BigBanner, null, "뒤집힘!");
            Ui.Sound(SoundKind.Phase);
            Ui.Refresh();
        }

        /// <summary>부가 음모가 격파된 뒤 — 헬라 부상 면이면 신비 면으로 / 로키 사이드 음모면 스톤·교체.</summary>
        public void MtsAfterSideSchemeDefeated(Card scheme)
        {
            if (!IsMts || scheme == null) return;
            MtsDefeatedSchemes.Add(scheme.Def.Code);
            if (IsTextBlanked(scheme)) return;   // 구간21 재검수 — 본문 무효면 사슬·뒤집기·스톤/교체 없음
            if (IsHela)
            {
                if (MtsHelaWounded)
                {
                    Say("헬라: 부가 음모가 격파되어 [[신비]] 면으로 뒤집습니다.");
                    MtsFlipHela();
                }
                // 그니파헬리르 → 갈레르브루 + 스커지
                if (scheme.Def.Code == "21140") MtsHelaChain("21142", "21144", "그니파헬리르");
                else if (scheme.Def.Code == "21142") MtsHelaChain("21141", "21145", "갈레르브루");
                else if (scheme.Def.Code == "21141") MtsHelaFreeOdin();
                MtsRefreshHelaHp();   // v3.15.12 — C28: 승리 영역 변화와 함께 최대 체력도 갱신
            }
            if (IsLokiScenario && (scheme.Def.Code == "21166" || scheme.Def.Code == "21167" ||
                                   scheme.Def.Code == "21168" || scheme.Def.Code == "21169"))
            {
                MtsDrawStone("부가 음모 격파 — " + scheme.Def.Ko);
                if (CrewVillains.Count == 0) MtsSwapLoki(scheme.Def.Ko + " 격파");
            }
        }

        /// <summary>부가 음모 격파 → 첫 번째 플레이어가 다음 음모·하수인을 공개.</summary>
        private void MtsHelaChain(string schemeCode, string minionCode, string reason)
        {
            Card s = MtsTakeSetAside(schemeCode) ?? NewCard(schemeCode);
            PlayerState first = FirstPlayer;
            using (As(first))
            {
                Say($"{reason} 격파: 첫 번째 플레이어가 {Josa.QEul(s.Name)} 공개합니다.");
                PutSideScheme(s, reason + " 격파");
            }
            if (minionCode != null)
            {
                Card m = MtsTakeSetAside(minionCode) ?? NewCard(minionCode);
                using (As(first))
                {
                    PutMinion(m);
                    if (Minions.Contains(m))
                    {
                        m.EngagedWith = first;
                        Say($"{reason} 격파: {Josa.QIga(m.Name)} 공개되어 첫 번째 플레이어와 교전합니다.");
                    }
                }
            }
            foreach (PlayerState p in PlayersInPlayerOrder())
            {
                if (p == first || p.Defeated || GameEnded) continue;
                MtsGiveFacedownEncounter(p, reason + " 격파");
            }
            Ui.Refresh();
        }

        /// <summary>나스트론드 전당 격파 — 첫 번째 플레이어가 오딘을 데려간다.</summary>
        private void MtsHelaFreeOdin()
        {
            if (MtsOdin == null || MainScheme == null) return;
            PlayerState first = FirstPlayer;
            if (MainScheme.Attachments.Remove(MtsOdin)) MtsOdin.Host = null;
            // 웨이브4 재검사 D — 21141은 오딘을 떼어내 조종권을 얻는 것뿐이라
            // [[포로]] 면(21139a) 그대로다. [[왕]] 면 뒤집기는 캠페인 21186b
            // (오딘의 갑옷 탈환) 격파 때만이다. 전에는 풀려나자마자 왕 면이 됐다.
            MtsOdin.Zone = Zone.Play;
            MtsOdin.MaxHp = MtsOdin.Def.Hp;
            MtsOdin.Owner = first;
            if (!first.Play.Contains(MtsOdin)) first.Play.Add(MtsOdin);
            Say($"나스트론드 전당 격파: 첫 번째 플레이어({first.Label})가 오딘의 조종권을 얻습니다. (포로 면)");
            Ui.Animate(AnimKind.Banner, null, "오딘 구출!");
            foreach (PlayerState p in PlayersInPlayerOrder())
            {
                if (p.Defeated || GameEnded) continue;
                MtsGiveFacedownEncounter(p, "나스트론드 전당 격파");
            }
            Ui.Refresh();
        }

        // ══════════════════════════════════════════════════════ 5. 로키

        /// <summary>이번 판에서 무작위로 고른 로키 5종. 승리 조건(루키 1·스탠다드 2·전문가 3·히로익 4).</summary>
        public readonly List<Card> MtsLokiSetAside = new List<Card>();

        public int MtsLokiWinTarget =>
            DifficultyRules.VillainTarget(Setup != null ? Setup.Difficulty : Difficulty.Normal);

        private void SetupLoki()
        {
            MtsLokiSetAside.Clear();
            string[] lokis = { "21160", "21161", "21162", "21163", "21164" };
            var deck = lokis.ToList();
            // 무작위 하나를 공개, 나머지는 따로 놓는다.
            int pick = Rng.Next(deck.Count);
            string firstCode = deck[pick];
            deck.RemoveAt(pick);
            Card first = NewCard(firstCode);
            first.Zone = Zone.Play;
            first.MaxHp = first.Def.Hp * PlayerCount;
            Villain = first;
            VillainStage = 0;
            // 구간21 E1 — 건틀렛은 새 로키를 빌런으로 세운 뒤 장착해야 한다.
            //   (전에는 제네릭 셋업 빌런에게 붙어 교체된 로키에게 남지 않았다.)
            MtsSetupInfinityGauntlet();
            foreach (string code in deck)
            {
                Card c = NewCard(code);
                c.Zone = Zone.SetAside;
                MtsLokiSetAside.Add(c);
            }
            Say($"로키: 무작위로 {Josa.QIga(first.Name)} 등장합니다. (남은 분신 {MtsLokiSetAside.Count}명)");
            // 아스가르드의 전쟁 부가 음모를 플레이 영역에.
            Card war = MtsTakeFromEncounter("21167") ?? NewCard("21167");
            PutSideScheme(war, "만세, 로키 왕 (1A)");
            if (EncounterDeck.Count > 0) Shuffle(EncounterDeck);
            // 스톤 덱 맨 위를 공개.
            MtsDrawStone("만세, 로키 왕 (1A)");
        }

        /// <summary>로키를 따로 놓은 분신 중 무작위 하나와 교체한다(플레이를 떠나지 않는다).</summary>
        public void MtsSwapLoki(string reason)
        {
            MtsSwapLoki(reason, false);
        }

        /// <summary>
        /// 로키 교체/진행. 교체(swap)는 같은 빌런이라 피해·소진까지 승계하고 옛 분신은
        /// 따로 놓은 영역으로 돌아간다. 격파 후 진행(advance)은 새 빌런 단계라 체력이
        /// 초기화되고 옛 분신은 승리 영역에 남는다(따로 놓은 영역으로 돌아가지 않는다).
        /// 장착물·상태·카운터·뒷면 부스트는 두 경우 모두 승계된다(원작 룰북).
        /// </summary>
        public void MtsSwapLoki(string reason, bool defeatedAdvance, bool skipJormRemoval = false)
        {
            if (!IsLokiScenario || Villain == null) return;
            if (MtsLokiSetAside.Count == 0) return;
            int pick = Rng.Next(MtsLokiSetAside.Count);
            Card next = MtsLokiSetAside[pick];
            MtsLokiSetAside.RemoveAt(pick);
            Card old = Villain;
            // 웨이브4 재검사 D — 요르문간드(21189b)는 "로키가 격파될 때 이 카드를
            // 게임에서 제거"라 격파 진행에서는 승계되지 않는다.
            if (defeatedAdvance && !skipJormRemoval)
            {
                Card jorm = old.Attachments.FirstOrDefault(a => a.Def.Code == "21189b");
                if (jorm != null)
                {
                    old.Attachments.Remove(jorm);
                    jorm.Host = null;
                    ResetCard(jorm);
                    jorm.Zone = Zone.Removed;
                    Say("요르문간드: 로키가 격파되어 게임에서 제거합니다.");
                }
            }
            next.Zone = Zone.Play;
            next.MaxHp = next.Def.Hp * PlayerCount;
            // 요르문간드가 승계되면 체력 +4[per_hero]도 함께 간다(잔존 근사 11 —
            // MaxHp 게터 동적 보정이라 직접 더하지 않는다).
            // 구간21 E6 — 격파 진행에서는 승계 자체가 없다(제거 효과를 나중에
            // 해결해도 새 로키에게 +4[per_hero]가 영구히 남지 않게). 요르문간드는
            // 옛 로키에 남겨 두고 "게임에서 제거" 효과가 거기서 제거한다.
            // 피해 승계 상한은 장착물 승계 뒤 유효 최대 체력으로 다시 잡는다(아래).
            next.Damage = defeatedAdvance ? 0 : old.Damage;
            next.Exhausted = defeatedAdvance ? false : old.Exhausted;
            next.Status = old.Status;
            next.StunCards = old.StunCards;
            next.ConfuseCards = old.ConfuseCards;
            next.ToughCards = old.ToughCards;   // 큰 변경 — 강인함 장수도 승계
            next.Counters = old.Counters;
            next.TempAtk = old.TempAtk;
            next.TempThw = old.TempThw;
            next.TempDef = old.TempDef;
            next.GrantedTraits.AddRange(old.GrantedTraits);
            next.FacedownBoosts.AddRange(old.FacedownBoosts);
            old.FacedownBoosts.Clear();
            foreach (Card a in old.Attachments.ToList())
            {
                if (defeatedAdvance && a.Def != null && a.Def.Code == "21189b") continue;   // 구간21 E6 — 위 참조
                old.Attachments.Remove(a);
                next.Attachments.Add(a);
                a.Host = next;
            }
            if (!defeatedAdvance) next.Damage = Math.Min(old.Damage, Math.Max(0, next.MaxHp - 1));
            // 확고가 되면 기절·혼란은 버린다(원작 Q&A).
            if (next.Def.Code == "21162" || next.Def.Code == "21163")
            {
                next.Status &= ~(Status.Stunned | Status.Confused);
                next.StunCards = 0;
                next.ConfuseCards = 0;
            }
            Villain = next;
            if (!defeatedAdvance)
            {
                old.Zone = Zone.SetAside;
                ResetCard(old);
                MtsLokiSetAside.Add(old);
            }
            Say($"로키가 분신을 바꿉니다 → '{next.Name}' ({reason})");
            Ui.Animate(AnimKind.Banner, null, "로키 교체!");
            Ui.Refresh();
            // 로키의 망토(21172) — "교체된 뒤" 강인함. 격파 후 진행은 교체가 아니다.
            if (!defeatedAdvance && next.Attachments.Any(a => a.Def.Code == "21172" && !IsTextBlanked(a)))
                AddStatus(next, Status.Tough, "강인함");
        }

        /// <summary>로키가 격파되었을 때 — 승리 영역에 넣고, 승리 조건을 채웠으면 승리.</summary>
        public void MtsLokiDefeated(Card loki)
        {
            if (loki == null) return;
            int n = VictoryDisplay.Count(c => c.Def != null && IsLokiVillainCode(c.Def.Code)) + 1;
            Say($"로키가 격파되었습니다. (승리 영역의 로키 {n}/{MtsLokiWinTarget})");
            // 웨이브4 재검사 D — 승리 영역행 ResetCard가 장착물·상태·카운터를 지워
            // 다음 로키에게 승계될 것까지 사라졌다. 승계분은 따로 챙겨 둔다.
            var carryAttach = loki.Attachments.ToList();
            Status carryStatus = loki.Status;
            int carryStun = loki.StunCards, carryConf = loki.ConfuseCards, carryCounters = loki.Counters;
            int carryTough = loki.ToughCards, carryTempAtk = loki.TempAtk,
                carryTempThw = loki.TempThw, carryTempDef = loki.TempDef;
            var carryTraits = loki.GrantedTraits.ToList();
            var carryBoosts = loki.FacedownBoosts.ToList();
            MtsTryScoreVictory(loki) ;   // 승리 1 → 승리 영역
            foreach (Card a in carryAttach) { a.Host = loki; loki.Attachments.Add(a); }
            loki.Status = carryStatus;
            loki.StunCards = carryStun;
            loki.ConfuseCards = carryConf;
            loki.ToughCards = carryTough;
            loki.Counters = carryCounters;
            loki.TempAtk = carryTempAtk;
            loki.TempThw = carryTempThw;
            loki.TempDef = carryTempDef;
            loki.GrantedTraits.Clear();
            loki.GrantedTraits.AddRange(carryTraits);
            loki.FacedownBoosts.AddRange(carryBoosts);
            if (n >= MtsLokiWinTarget)
            {
                Win($"로키 {n}명을 쓰러뜨렸습니다!");
                return;
            }
            if (MtsLokiSetAside.Count == 0)
            {
                Win("로키의 분신을 모두 쓰러뜨렸습니다!");
                return;
            }
            // 확인 필요 9 — 동시 강제 효과(부가 음모 공개 · 요르문간드 제거 · 다음 로키로 진행)의
            // 해결 순서는 첫 번째 플레이어가 정한다.
            var effects = new List<KeyValuePair<string, Action>>();
            // 구간21 재검수 — 찾을 음모가 없어도 덱을 버리는 효과 자체는 해결한다.
            {
                effects.Add(new KeyValuePair<string, Action>(
                    "부가 음모를 공개한다 (로키 격파될 때)",
                    () =>
                    {
                        // v3.15.12 — C14: "격파될 때: 부가 음모가 나올 때까지 조우 덱 위를 버리고 그 음모를 공개한다."
                        Card side = MtsDigEncounter(x => x.Def.Kind == CardType.SideScheme, "로키 격파");
                        if (side != null)
                        {
                            Say($"로키 격파: 부가 음모 {Josa.QEul(side.Name)} 공개합니다.");
                            PutSideScheme(side, "로키 격파");
                        }
                        else Say("로키 격파: 조우 덱에 부가 음모가 없습니다.");
                    }));
            }
            if (loki.Attachments.Any(a => a.Def != null && a.Def.Code == "21189b" && !IsTextBlanked(a)))
            {
                effects.Add(new KeyValuePair<string, Action>(
                    "요르문간드를 게임에서 제거한다",
                    () =>
                    {
                        // 진행이 먼저 해결됐으면 새 로키에게 승계돼 있을 수 있다.
                        foreach (Card host in new[] { loki, Villain })
                        {
                            if (host == null) continue;
                            Card jorm = host.Attachments.FirstOrDefault(a => a.Def != null && a.Def.Code == "21189b");
                            if (jorm == null) continue;
                            host.Attachments.Remove(jorm);
                            jorm.Host = null;
                            ResetCard(jorm);
                            jorm.Zone = Zone.Removed;
                            Say("요르문간드: 로키가 격파되어 게임에서 제거합니다.");
                            // 구간21 E6 방어 — 어떤 경로로든 새 로키에게 승계돼
                            // 있었다면 체력 +4[per_hero]도 함께 되돌린다.
                            // 잔존 근사 11 — +4[per_hero]는 MaxHp 게터 동적 보정이라
                            // 위에서 떼어낸 것만으로 빠진다. 여기서 또 깎으면
                            // 기본값까지 줄어 이중 차감이 된다.
                            break;
                        }
                    }));
            }
            effects.Add(new KeyValuePair<string, Action>(
                "다음 로키로 진행한다",
                () =>
                {
                    // 웨이브4 재검사 D — 격파 후 진행은 교체가 아니다(체력 초기화,
                    // 격파된 분신은 승리 영역에 남고 따로 놓은 영역으로 돌아가지 않는다).
                    MtsSwapLoki("로키 격파", true, skipJormRemoval: true);
                }));
            while (effects.Count > 0 && !GameEnded)
            {
                int pick = 0;
                if (effects.Count > 1)
                {
                    var prompt = new ChoicePrompt
                    {
                        Title = "로키 격파 — 강제 효과 순서",
                        Message = "동시에 일어나는 강제 효과입니다. 첫 번째 플레이어가 다음에 해결할 효과를 고르세요.",
                        PreviewCode = loki.Def != null ? loki.Def.Code : null,
                        Cancelable = false,
                        PlayerIndex = FirstPlayer != null ? FirstPlayer.Index : -1,
                    };
                    foreach (var e in effects) prompt.Add(e.Key);
                    pick = Choose(prompt);
                    if (pick < 0 || pick >= effects.Count) pick = 0;
                }
                var chosen = effects[pick];
                effects.RemoveAt(pick);
                chosen.Value();
            }
        }

        public static bool IsLokiVillainCode(string code)
        {
            return code == "21160" || code == "21161" || code == "21162" || code == "21163" || code == "21164";
        }

        public void MtsCheckLokiVictory()
        {
            if (!IsLokiScenario || GameEnded) return;
            int n = VictoryDisplay.Count(c => c.Def != null && IsLokiVillainCode(c.Def.Code));
            if (n >= MtsLokiWinTarget) Win($"로키 {n}명을 쓰러뜨렸습니다!");
        }

        // ══════════════════════════════════════════════════════ 공개 · 격파 훅

        private string _mtsVillainRevealUid;

        /// <summary>MTS 빌런 단계의 '공개될 때'.</summary>
        public void MtsOnVillainRevealed(Card villain, List<string> extras)
        {
            if (!IsMts || villain == null) return;
            // 시나리오 구성 전수조사 구간4 — 전문가 셋업은 OnVillainRevealed를
            // 플레이어마다 부를 수 있어 같은 빌런 카드의 공개 효과는 1회만 해결한다.
            if (_mtsVillainRevealUid == villain.Uid) return;
            _mtsVillainRevealUid = villain.Uid;
            switch (villain.Def.Code)
            {
                case "21072":   // 에보니 모 (II)
                case "21073":   // 에보니 모 (III)
                    // 웨이브4 재검사 — 본문에 버린 더미를 덱에 섞는 지시가 없다
                    //   (1B·2A 음모 공개 효과와 다르다). 주문만 나눈다.
                    MtsDealSpellsToPlayers(villain.Def.Ko);
                    break;
                case "21112":   // 타노스 (II)
                case "21113":   // 타노스 (III)
                    {
                        // 웨이브4 재검사 C — 이미 장착돼 있거나 뒷면 부스트 등으로
                        //   조우 덱·버린 더미에 없으면 찾지 못한 것이다. 새 투구를 만들지 않는다.
                        Card helmet = MtsTakeFromEncounter("21118");
                        if (helmet != null)
                        {
                            helmet.Zone = Zone.Play;
                            helmet.Host = Villain;
                            Villain.Attachments.Add(helmet);
                            Say("타노스: 조우 덱과 버린 더미에서 타노스의 투구를 찾아 공개합니다.");
                            extras.Add("21118");
                        }
                        else Say("타노스: 조우 덱과 버린 더미에서 타노스의 투구를 찾지 못했습니다.");
                        if (EncounterDeck.Count > 0) Shuffle(EncounterDeck);
                        break;
                    }
            }
        }

        /// <summary>MTS 메인 음모가 다음 단계로 공개될 때.</summary>
        public void MtsOnMainSchemeRevealed(Card scheme)
        {
            if (!IsMts || scheme == null) return;
            switch (scheme.Def.Code)
            {
                case "21075":   // v3.15.12 — C7: 에보니 모 2A(2B 코드로 전달된다). 1B 완료 → 조우 버린 더미를 섞고 각 플레이어가 주문을 놓는다.
                case "21075a":
                    if (EncounterDiscard.Count > 0)
                    {
                        foreach (Card c in EncounterDiscard) { c.Zone = Zone.EncounterDeck; EncounterDeck.Add(c); }
                        EncounterDiscard.Clear();
                        Shuffle(EncounterDeck);
                    }
                    MtsDealSpellsToPlayers("파워 스톤 (2A)");
                    break;
                case "21115":   // 타노스 2B — 각 플레이어는 버린 더미를 덱에 섞고 위쪽 절반을 게임에서 제거.
                    foreach (PlayerState p in PlayersInPlayerOrder())
                    {
                        if (p.Defeated || GameEnded) continue;
                        using (As(p))
                        {
                            Say($"{p.Label}: 버린 카드 더미를 덱에 섞고, 덱 위쪽 절반을 게임에서 제거합니다.");
                            foreach (Card c in Discard) { ResetCard(c); c.Zone = Zone.Deck; Deck.Add(c); }
                            Discard.Clear();
                            Shuffle(Deck);
                            int half = Deck.Count / 2;
                            for (int i = 0; i < half; i++)
                            {
                                Card top = Deck[0];
                                Deck.RemoveAt(0);
                                ResetCard(top);
                                top.Zone = Zone.Removed;
                                Say($"  게임에서 제거: {top.Name}");
                            }
                            // 웨이브4 재검사 C — 본문에 드로우가 없다(전에는 손패까지 뽑았다).
                        }
                    }
                    break;
            }
        }

        /// <summary>MTS 빌런이 격파되려 할 때의 개입.</summary>
        public bool MtsTryVillainDefeatIntercept()
        {
            if (!IsMts || Villain == null) return false;
            if (IsHela)
            {
                if (MtsHelaTryDefeatFlip()) return true;
                // 오딘이 풀려 있으면 격파 → 승리.
                Win("오딘의 힘으로 헬라를 쓰러뜨렸습니다!");
                return true;
            }
            if (IsLokiScenario)
            {
                MtsLokiDefeated(Villain);
                return true;
            }
            return false;
        }

        /// <summary>피해 직전 개입 — 타노스 갑옷·생크추어리, 로키 불가침, 어벤져스 타워.</summary>
        public bool MtsInterceptDamage(Card target, ref int amount, string source)
        {
            if (!IsMts || target == null || amount <= 0) return false;
            // 타노스 — 생크추어리: 플레이어 카드로 피해를 받을 수 없다.
            if (target == Villain && Villain != null)
            {
                // 웨이브4 재검사 C — 생크추어리 자신의 '격파될 때' 피해는 조우 카드 피해라
                //   막지 않는다(격파 핸들러가 음모 제거 전에 돌아 전에는 그 피해까지 막혔다).
                // 구간20 P2 — 조우/캠페인 카드 피해는 막지 않는다(플레이어 카드만).
                bool encounterSource = source != null && CardDatabase.All.Values.Any(d => d.Ko == source &&
                    (d.Faction == Faction.Encounter || d.Faction == Faction.Campaign)) &&
                    !CardDatabase.All.Values.Any(d => d.Ko == source && d.Faction != Faction.Encounter && d.Faction != Faction.Campaign);
                if (!encounterSource && SideSchemes.Any(s => s.Def.Code == "21116" && !IsTextBlanked(s)))   // 구간20 재검수 — 본문 무효면 차단 없음
                {
                    Say("생크추어리: 타노스는 플레이어 카드로 피해를 받을 수 없습니다.");
                    Ui.Sound(SoundKind.Deny);
                    return true;
                }
                // 타노스의 갑옷 — 받는 피해 -1(1점이면 0점이 되어 받지 않는다).
                if (Villain.Attachments.Any(a => a.Def.Code == "21117" && !IsTextBlanked(a)))
                {
                    amount = Math.Max(0, amount - 1);
                    Say("타노스의 갑옷: 받는 피해 -1");
                    if (amount <= 0) return true;
                }
                // 로키 (I) — 분신: 부가 음모가 플레이 영역에 있는 동안 피해를 받지 않는다.
                if (Villain.Def.Code == "21160" && VisibleSideSchemes().Count > 0 && !IsTextBlanked(Villain))
                {
                    Say("로키 (분신): 부가 음모가 있는 동안 피해를 받지 않습니다.");
                    Ui.Sound(SoundKind.Deny);
                    return true;
                }
                // 환영의 대가(21173) — 공격 피해를 받으려 할 때 조우 덱 맨 위가 배반이면 모두 방지.
                // 웨이브4 재검사 D — "공격으로 피해를 받으려 할 때"라 공격이 아닌 피해에는
                // 발동하지 않고, 강인함 상태 카드가 먼저 피해를 막으면 발동하지 않는다.
                bool attackDamage = source == "기본 공격" || GmwCurrentStrikeAttacker != null ||
                    (ResolvingEventCard != null && HasTrait(ResolvingEventCard, "Attack"));
                // 구간21 재검수 — 배반으로 방지한 공격의 후속 피해 인스턴스도 전부 방지.
                object illusionKey = (object)ResolvingEventCard ?? GmwCurrentStrikeAttacker;
                if (attackDamage && illusionKey != null && ReferenceEquals(_mtsIllusionPreventKey, illusionKey))
                {
                    Say("환영의 대가: 이 공격의 피해를 모두 방지합니다.");
                    return true;
                }
                Card illusion = attackDamage && !Villain.Tough
                    ? Villain.Attachments.FirstOrDefault(a => a.Def.Code == "21173" && !IsTextBlanked(a))
                    : null;
                if (illusion != null)
                {
                    Card top = TopEncounter();
                    if (top != null)
                    {
                        Say($"환영의 대가: 조우 덱 맨 위 {top.Name}");
                        bool treach = top.Def.Kind == CardType.Treachery;
                        ToEncounterDiscard(top);
                        if (treach)
                        {
                            Say("환영의 대가: 배반이 나와 이 공격의 피해를 모두 방지하고 카드를 버립니다.");
                            _mtsIllusionPreventKey = illusionKey;
                            DiscardFromPlay(illusion, "환영의 대가");
                            Ui.Animate(AnimKind.Banner, null, "환영!");
                            return true;
                        }
                    }
                }
                // 주문 소거(21082) — 에보니 모가 받는 피해를 모두 방지하고,
                //   한 번의 공격에서 2점 이상 방지한 뒤에만 버린다.
                // 웨이브4 재검사 — 강인함이 먼저 막는 피해는 주문 소거가 소모되지 않고,
                //   공격이 아닌 피해(반응·이벤트 피해 등)로는 버려지지 않는다.
                Card abj = Villain.Tough ? null
                    : Villain.Attachments.FirstOrDefault(a => a.Def.Code == "21082" && !IsTextBlanked(a));
                if (abj != null)
                {
                    bool fromAttack = attackDamage || GmwCurrentStrikeAttacker != null;
                    int prevented = fromAttack ? ApplyEventDamageBonus(amount, source) : amount;
                    Say("주문 소거: 에보니 모가 받는 피해를 모두 방지합니다.");
                    if (fromAttack && prevented >= 2) DiscardFromPlay(abj, "주문 소거");
                    return true;
                }
            }
            return false;
        }

        /// <summary>빌런의 공격·암약 수치 보정(헬라).</summary>
        public int MtsVillainAtkBonus()
        {
            if (!IsHela || Villain == null) return 0;
            if (MtsHelaWounded || IsTextBlanked(Villain)) return 0;
            return MtsHelaVictoryCount();
        }

        public int MtsVillainSchemeBonus()
        {
            if (!IsHela || Villain == null) return 0;
            if (MtsHelaWounded || IsTextBlanked(Villain)) return 0;
            return MtsHelaVictoryCount();
        }

        // ══════════════════════════════════════════════════════ 캠페인 셋업

        /// <summary>캠페인 모드 전용 셋업 지시 — MtsCampaign.cs 의 본문을 부른다.</summary>
        private void MtsCampaignSetup()
        {
            if (!IsMtsCampaign) return;
            MtsApplyCampaignSetup();
        }
    }
}
