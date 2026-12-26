using System;
using System.Collections.Generic;
using System.Linq;

namespace MarvelChampionsPC.Engine
{
    /// <summary>
    /// v3.1 (Wave 4 3/3) — 더 후드(`hood`) 시나리오 팩의 카드 밖 규칙.
    ///  · 셋업: 전체 모듈러 풀에서 7종을 골라 무작위 1종을 조우 덱에, 6종을 따로 놓는다(원작 1A, 결정 사안 10).
    ///  · 반칙(Foul Play): 조우 덱 위를 버리고, 더 후드 세트가 아닌 카드를 뒷면 조우 카드로 받는다.
    ///  · 빌런 (II)/(III) · 메인 음모 2B/3B 공개: 따로 놓은 모듈러 세트를 무작위로 조우 덱에 섞는다.
    ///  · 3B: 빌런 페이즈 1단계 뒤 각 플레이어가 반칙.
    /// 카드별 효과는 `Cards/Handlers/Wave4HoodHandlers.cs` 가 맡는다.
    /// </summary>
    public sealed partial class Game
    {
        /// <summary>더 후드 박스의 모듈러 조우 세트 9종.</summary>
        public static readonly string[] HoodModularSets =
        {
            "beasty_boys", "brothers_grimm", "crossfire_crew", "mister_hyde", "ransacked_armory",
            "sinister_syndicate", "state_of_emergency", "streets_of_mayhem", "wrecking_crew_modular"
        };

        public bool IsHood => Scenario != null && Scenario.Pack == "hood";
        public string HoodKey => Scenario != null ? Scenario.Key : "";

        /// <summary>따로 놓은(아직 조우 덱에 섞이지 않은) 모듈러 세트 키.</summary>
        public readonly List<string> HoodSetAsideSets = new List<string>();

        /// <summary>이번 판 더 후드로 고른 7종(조우 덱행 1종 포함).</summary>
        public readonly List<string> HoodChosenSets = new List<string>();

        /// <summary>
        /// 조우 덱을 만들기 **전에** 부른다 — 결정 사안 10: 전체 모듈러 풀(캠페인 전용
        /// 3종·표준 II/전문가 II 같은 대체 세트·개수 밖 추가 세트 호프/롱샷 제외)에서
        /// 정확히 7종을 정하고, 그중 무작위 1종을 조우 덱에 넣고(Setup.ModuleKey)
        /// 나머지 6종을 따로 놓을 목록에 담는다. 선택이 모자라거나 잘못된 키가 섞이면
        /// 유효한 선택은 살리고 나머지를 풀에서 무작위로 채운다(9종 전부 선택은 없다).
        /// </summary>
        public void HoodSelectModules()
        {
            if (!IsHood) return;
            HoodSetAsideSets.Clear();
            HoodChosenSets.Clear();
            var pool = ModuleCatalog.HoodPool(CardDatabase.Modules).Select(m => m.Key).ToList();
            var chosen = new List<string>();
            if (Setup != null && Setup.HoodModules != null)
                foreach (string k in Setup.HoodModules)
                    if (pool.Contains(k) && !chosen.Contains(k) && chosen.Count < 7) chosen.Add(k);
            var rest = pool.Where(k => !chosen.Contains(k)).ToList();
            ShuffleKeys(rest);
            foreach (string k in rest)
            {
                if (chosen.Count >= 7) break;
                chosen.Add(k);
            }
            HoodChosenSets.AddRange(chosen);
            if (Setup != null) Setup.HoodModules = new List<string>(chosen);
            // 조우 덱행 1종도 무작위다(고른 순서와 무관).
            var order = new List<string>(chosen);
            ShuffleKeys(order);
            if (order.Count > 0)
            {
                Setup.ModuleKey = order[0];
                for (int i = 1; i < order.Count; i++) HoodSetAsideSets.Add(order[i]);
            }
        }

        private void ShuffleKeys(List<string> list)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = Rng.Next(i + 1);
                string t = list[i]; list[i] = list[j]; list[j] = t;
            }
        }

        /// <summary>
        /// 결정 사안 13 — 예전 방식으로 표준 II·전문가 II를 일반 모듈러로 골라 둔
        /// 선택이 남아 있으면 교체 토글로 바꾸고 모듈러는 추천으로 되돌린다.
        /// 조우 덱을 만들기 전에 부른다(솔로·듀오 공용).
        /// </summary>
        public void NormalizeReplacementModuleChoice()
        {
            if (Setup == null || Scenario == null) return;
            if (Setup.ModuleKey == "standard_ii") Setup.StandardII = true;
            else if (Setup.ModuleKey == "expert_ii") Setup.ExpertII = true;
            else return;
            Setup.ModuleKey = Scenario.Recommend;
        }

        /// <summary>
        /// 결정 사안 4 — 요구 모듈러 개수를 채운 뒤 개수 밖으로 추가한 호프 서머스·롱샷
        /// 세트 카드를 조우 덱에 넣는다. 조우 덱을 섞기 전에 부른다(솔로·듀오 공용).
        /// 이미 요구 선택·고정 구성으로 덱에 들어 있는 세트는 중복으로 넣지 않는다.
        /// </summary>
        public void AddExtraModuleCards()
        {
            if (Setup == null || Scenario == null || Scenario.NoModules) return;
            if (Setup.ExtraModules == null || Setup.ExtraModules.Count == 0) return;
            var wanted = new List<string>();
            foreach (string k in Setup.ExtraModules)
                if (ModuleCatalog.IsExtra(k) && !wanted.Contains(k)) wanted.Add(k);
            Setup.ExtraModules = wanted;
            foreach (string key in wanted)
            {
                ModuleInfo mod = CardDatabase.Module(key);
                if (mod == null || mod.Cards.Count == 0) continue;
                // 고정 구성·요구 선택으로 이미 들어 있으면 그대로 둔다.
                if (mod.Cards.Any(code => EncounterDeck.Any(c => c.Def != null && c.Def.Code == code)))
                    continue;
                if (Setup.MultiModules != null && Setup.MultiModules.Contains(key)) continue;
                foreach (string code in mod.Cards)
                {
                    Card c = NewCard(code);
                    c.Zone = Zone.EncounterDeck;
                    EncounterDeck.Add(c);
                }
            }
        }

        // ══════════════════════════════════════════════════════ 셋업 · 공개

        /// <summary>더 후드 시나리오 준비 — RunScenarioSetup 에서 한 번 부른다.</summary>
        private void RunHoodScenarioSetup()
        {
            if (!IsHood) return;
            // 따로 놓은 모듈러 세트 6종의 카드를 따로 놓은 영역에 만든다.
            foreach (string key in HoodSetAsideSets)
            {
                ModuleInfo mod = CardDatabase.Module(key);
                if (mod == null) continue;
                int n = 0;
                foreach (string code in mod.Cards)
                {
                    Card c = NewCard(code);
                    c.Zone = Zone.SetAside;
                    SetAside.Add(c);
                    n++;
                }
                Say($"따로 놓기: {mod.Ko} ({n}장)");
            }
            ModuleInfo inDeck = CardDatabase.Module(Setup.ModuleKey);
            Say($"모듈러 조우 세트 7종({string.Join(", ", HoodChosenSets.Select(k => CardDatabase.Module(k)?.Ko ?? k))}) 중 무작위로 {Josa.QEul(inDeck?.Ko)} 조우 덱에 섞고 나머지 6종을 따로 놓았습니다.");
            // 1B '공개될 때': 각 플레이어가 플레이어 순서로 반칙.
            // 전문가 모드는 더 후드 (II)로 시작하므로 반칙도 (II) 기준(2장 버려 후드 세트가 아닌 첫 장)이다.
            Say($"{MainScheme.Name} 공개: 각 플레이어는 플레이어 순서로 더 후드의 '반칙'을 처리합니다.");
            HoodFoulPlayByStage(MainScheme.Name);
            // RRG 셋업 12단계: 1B 공개 뒤 빌런의 '공개될 때'를 처리한다.
            // 전문가 모드 더 후드 (II)는 여기서 따로 놓은 모듈러 세트 1종을 추가로 섞는다.
            if (Villain != null && Villain.Def.Code == "24002")
                HoodOnVillainRevealed(Villain, null);
            // 수정 아이콘 [star] 규칙 안내
            Say("더 후드: 모듈러 세트가 조우 덱에 섞일 때마다 위협이 늘어납니다.");
            Ui.Refresh();
        }

        /// <summary>따로 놓은 모듈러 세트 하나를 무작위로 골라 조우 덱에 섞는다.</summary>
        public void HoodShuffleRandomSetAside()
        {
            if (!IsHood) return;
            if (HoodSetAsideSets.Count == 0)
            {
                Say("따로 놓은 모듈러 조우 세트가 없습니다.");
                return;
            }
            int i = Rng.Next(HoodSetAsideSets.Count);
            string key = HoodSetAsideSets[i];
            HoodSetAsideSets.RemoveAt(i);
            ModuleInfo mod = CardDatabase.Module(key);
            if (mod == null) return;
            int moved = 0;
            foreach (string code in mod.Cards)
            {
                Card c = SetAside.FirstOrDefault(x => x.Def != null && x.Def.Code == code);
                if (c == null) continue;
                SetAside.Remove(c);
                c.Zone = Zone.EncounterDeck;
                c.FaceDown = false;
                EncounterDeck.Add(c);
                moved++;
            }
            Shuffle(EncounterDeck);
            Say($"따로 놓은 모듈러 세트 중 {Josa.QEul(mod.Ko)} 무작위로 골라 조우 덱에 섞습니다. ({moved}장)");
            Ui.Animate(AnimKind.Banner, null, mod.Ko + "!");
            Ui.Sound(SoundKind.Bad);
            Ui.Refresh();
        }

        // ══════════════════════════════════════════════════════ 반칙 (Foul Play)

        /// <summary>더 후드 세트에 속한 카드인가.</summary>
        public static bool IsHoodSetCard(Card c)
        {
            return c != null && c.Def != null && c.Def.Set == "the_hood";
        }

        /// <summary>
        /// 더 후드의 '반칙' — 조우 덱 맨 위 discardCount 장을 버리고,
        /// 그중 더 후드 세트가 아닌 카드를 최대 maxGive 장까지 뒷면 조우 카드로 받는다.
        /// 돌려주는 값은 실제로 받은 뒷면 조우 카드 수.
        /// </summary>
        public int HoodFoulPlay(PlayerState p, int discardCount, int maxGive, string reason)
        {
            if (!IsHood || p == null || p.Defeated || GameEnded) return 0;
            using (As(p))
            {
                Say($"{p.Label}: 더 후드의 '반칙' ({reason})");
                // 원문 순서대로 먼저 전부 버리고, 그중 더 후드 세트가 아닌 카드를
                // 버린 순서대로 최대 maxGive 장까지 뒷면 조우 카드로 받는다.
                // (II)는 그중 첫 장만, (III)은 각각 받는다. 받는 카드는 이미 버려진
                // 카드라 이름이 공개된 상태로 뒷면 지급된다 — 즉시 공개하지 않는다.)
                // 구간23 재검수 — 지정 장수 버리기는 덱이 도중 비면 그 자리에서
                // 멈춘다(재섞은 덱에서 이어 버리지 않는다). 공용 처리 사용.
                var discarded = DiscardTopEncounterCards(discardCount, "반칙");
                int given = 0;
                foreach (Card c in discarded)
                {
                    if (GameEnded || given >= maxGive) break;
                    if (IsHoodSetCard(c)) continue;
                    EncounterDiscard.Remove(c);
                    EncounterDeck.Remove(c);   // 버리기 뒤 재섞기로 덱에 돌아갔을 수 있다
                    c.Zone = Zone.SetAside;
                    c.FaceDown = true;
                    if (W97DealFacedownEncounter(p, c)) given++;   // 구간52 A2
                    Say($"  {c.Name} — 더 후드 세트가 아니므로 뒷면 조우 카드로 받습니다.");
                }
                Ui.Refresh();
                return given;
            }
        }

        /// <summary>지금 빌런 단계의 반칙 장수 — (I) 1장 중 1장, (II) 2장 중 첫 1장, (III) 2장 중 각각.</summary>
        private void HoodFoulPlayCounts(out int count, out int maxGive)
        {
            count = 1;
            maxGive = 1;
            if (Villain == null) return;
            if (Villain.Def.Code == "24002") { count = 2; maxGive = 1; }        // 더 후드 (II)
            else if (Villain.Def.Code == "24003") { count = 2; maxGive = 2; }   // 더 후드 (III)
        }

        /// <summary>지정한 플레이어가 지금 빌런 단계 기준으로 반칙을 처리한다(마담 마스크 격파자 등).</summary>
        public int HoodFoulPlay(PlayerState p, string reason)
        {
            if (!IsHood || p == null) return 0;
            HoodFoulPlayCounts(out int count, out int maxGive);
            return HoodFoulPlay(p, count, maxGive, reason);
        }

        /// <summary>지금 처리 중인 플레이어가 반칙을 처리한다.</summary>
        public int HoodFoulPlay(string reason)
        {
            return HoodFoulPlay(Active, reason);
        }

        /// <summary>
        /// v3.15.12 — C8: 지금 빌런 단계에 맞는 반칙 장수를 돌려준다.
        /// 2B·3A·3B·억제되지 않은 야망이 상수 (1,1)을 넘겨 후반 메인 음모의 압박이 사라져 있었다.
        /// </summary>
        public void HoodFoulPlayByStage(string reason)
        {
            if (!IsHood) return;
            HoodFoulPlayCounts(out int count, out int maxGive);
            HoodFoulPlayEachPlayer(count, maxGive, reason);
        }

        /// <summary>모든 플레이어가 플레이어 순서로 반칙을 처리한다.</summary>
        public void HoodFoulPlayEachPlayer(int discardCount, int maxGive, string reason)
        {
            if (!IsHood) return;
            // '플레이어 순서'는 선 플레이어부터다(좌석 순서 1P→2P가 아니다).
            foreach (PlayerState p in LivingPlayersFromFirst())
            {
                if (GameEnded) return;
                HoodFoulPlay(p, discardCount, maxGive, reason);
            }
        }

        // ══════════════════════════════════════════════════════ 시나리오 진행 훅

        /// <summary>빌런 (II)/(III) 공개 — 따로 놓은 모듈러 세트 1종을 무작위로 섞는다.</summary>
        public void HoodOnVillainRevealed(Card villain, List<string> extras)
        {
            if (!IsHood || villain == null) return;
            if (villain.Def.Code != "24002" && villain.Def.Code != "24003") return;
            Say($"{villain.Name} 공개: 따로 놓은 모듈러 조우 세트 1종을 무작위로 정해 조우 덱에 섞습니다.");
            HoodShuffleRandomSetAside();
        }

        /// <summary>메인 음모 2B/3B 공개 — 2A/3A 의 '공개될 때' 지시를 처리한다.</summary>
        public void HoodOnMainSchemeRevealed(Card scheme)
        {
            if (!IsHood || scheme == null || GameEnded) return;
            switch (scheme.Def.Code)
            {
                case "24005":   // 약속된 번영 (2B)
                    Say("약속된 번영 (2A): 따로 놓은 모듈러 세트 1종을 무작위로 조우 덱에 섞고, 메인 음모에 가속 카운터 1개");
                    HoodShuffleRandomSetAside();
                    if (GameEnded) return;
                    PlaceAccelerationTokenOnMain("약속된 번영 (2A)",
                        () => Say($"메인 음모 가속 카운터 +1 (가속 {MainAccel})"));
                    Say("약속된 번영 (2B) 공개: 각 플레이어는 플레이어 순서로 더 후드의 '반칙'을 처리합니다.");
                    foreach (PlayerState p in LivingPlayersFromFirst())
                    {
                        if (GameEnded) return;
                        // 메인 음모 진행과 빌런 단계는 독립이다 — 2B가 열릴 때 빌런이
                        // 아직 (I)이면 반칙도 (I) 기준(1장)이다.
                        int given = HoodFoulPlay(p, "약속된 번영 (2B)");
                        if (given == 0)
                        {
                            using (As(p))
                            {
                                Say($"{p.Label}: 뒷면 조우 카드를 받지 못해 이곳에 위협 2를 놓습니다.");
                                PlaceThreat(MainScheme, 2, "약속된 번영 (2B)");
                            }
                        }
                    }
                    break;
                case "24006":   // 범죄 국가 (3B)
                    Say("범죄 국가 (3A): 따로 놓은 모듈러 세트 1종을 무작위로 조우 덱에 섞고, 가속 카운터 1개, 각 플레이어 반칙");
                    HoodShuffleRandomSetAside();
                    if (GameEnded) return;
                    PlaceAccelerationTokenOnMain("범죄 국가 (3A)",
                        () => Say($"메인 음모 가속 카운터 +1 (가속 {MainAccel})"));
                    HoodFoulPlayByStage("범죄 국가 (3A)");
                    break;
            }
            Ui.Refresh();
        }

        /// <summary>빌런 페이즈 시작 — 억제되지 않은 야망(24011)의 강제 난입.</summary>
        public void HoodVillainPhaseBegin()
        {
            if (!IsHood || GameEnded) return;
            if (!SideSchemes.Any(s => s.Def.Code == "24011" && !IsTextBlanked(s))) return;   // 구간23 재검수 — 본문 무효 검사
            Say("억제되지 않은 야망: 빌런 페이즈가 시작되어 각 플레이어가 더 후드의 '반칙'을 처리합니다.");
            HoodFoulPlayByStage("억제되지 않은 야망");
        }

        /// <summary>빌런 페이즈 1단계 뒤 — 범죄 국가(3B)의 강제 반응.</summary>
        public void HoodAfterVillainPhaseStepOne()
        {
            if (!IsHood || GameEnded) return;
            if (MainScheme == null || MainScheme.Def.Code != "24006") return;
            Say("범죄 국가 (3B): 빌런 페이즈 1단계를 처리한 뒤 각 플레이어가 더 후드의 '반칙'을 처리합니다.");
            HoodFoulPlayByStage("범죄 국가 (3B)");
        }

        /// <summary>
        /// 더 후드의 '반칙'은 <b>특수</b> 능력이다 — RRG SPECIAL: 다른 카드 능력이 명시적으로
        /// 지시할 때만 처리한다. 빌런이 활성화(공격·암약)한다고 자동으로 발동하지 않는다.
        /// (24007·24013 등이 활성화 뒤에 따로 '반칙을 처리합니다'라고 적어 둔 이유다.)
        /// VillainPhase의 옛 호출부가 남아 있어도 여기서 아무것도 하지 않는다.
        /// </summary>
        public void HoodVillainSpecialFoulPlay(string reason)
        {
            // 의도적으로 비워 둔다 — 위 주석 참조.
        }

        /// <summary>더 후드가 당신을 상대로 활성화한 뒤 — 확립된 지배력(24007).</summary>
        public void HoodAfterVillainActivated(Card villain)
        {
            if (!IsHood || villain == null || GameEnded) return;
            if (villain != Villain) return;
            // '더 후드가 당신을 상대로 활성화한 뒤' — 이번 활성화의 대상(Active)에게
            // 장착된 경우에만 발동한다. 다른 플레이어의 확립된 지배력은 발동하지 않는다.
            PlayerState p = Active;
            if (p == null || p.Defeated || p.Identity == null) return;
            if (!p.Identity.Attachments.Any(a => a.Def.Code == "24007" && !IsTextBlanked(a))) return;
            Say("확립된 지배력: 더 후드가 활성화한 뒤 '반칙'을 처리합니다.");
            HoodFoulPlay(p, "확립된 지배력");
        }

        /// <summary>더 후드의 망토(24008) — 더 후드가 보복 1을 얻는다.</summary>
        public int HoodVillainRetaliateBonus()
        {
            if (!IsHood || Villain == null) return 0;
            return Villain.Attachments.Any(a => a.Def.Code == "24008" && !IsTextBlanked(a)) ? 1 : 0;
        }

        // ══════════════════════════════════════════════════════ 조우 세트 공통 훅

        public bool IsHoodBrute(Card c) => c != null && c.Def != null && HasTrait(c, "Brute");
        public bool IsHoodElite(Card c) => c != null && c.Def != null && HasTrait(c, "Elite");
        public bool IsHoodCriminal(Card c) => c != null && c.Def != null && HasTrait(c, "Criminal");

        /// <summary>하수인 활성화 전의 강제 난입 — 24018 그림 형제. 처리했으면 true.</summary>
        public bool HoodBeforeMinionActivation(Card minion)
        {
            // 모듈러 카드는 후드 시나리오 밖에서도 쓰이므로 시나리오로 가리지 않는다.
            if (minion == null || minion.Def == null || GameEnded) return false;
            // 재검사 — 크로스파이어(24026)는 "공격할 때" 강제 난입이라 여기서 처리하지
            //  않는다. 전에는 활성화 전에 무조건 공격해 일상 형태(암약)·기절(공격 취소)
            //  때도 공격했고, 신속·카드 효과 공격에는 적용되지 않았다.
            //  실제 공격 경로는 MinionAttack의 HoodCrossfireAttack이 맡는다.
            // 확인 필요 3 — 기절·혼란으로 취소되는 활성화는 활성화가 아니므로
            // 그림 형제(24018)도, 장착(24019~24022, HoodAfterEnemyActivated)도 발동하지 않는다.
            bool activationCancelled = (Form == Form.Hero && minion.Stunned) ||
                                       (Form == Form.AlterEgo && minion.Confused);
            if (minion.Def.Code == "24018" && !IsTextBlanked(minion) && !activationCancelled)
            {
                Say("그림 형제: 활성화할 때 조우 덱에서 장착 카드가 나올 때까지 버리고 그 카드를 공개합니다.");
                // 구간23 재검수 — 탐색 공용 처리(시작 시 빈 덱이면 재섞기만 하고 종료).
                Card found = DiscardEncounterUntil(
                    c => c.Def.Kind == CardType.Attachment, "그림 형제");
                if (found != null) Say($"그림 형제: {found.Name}");
                // v3.15.18 — 공개 유사 경로(F, RRG v1.8 p.38 REVEAL): 카드 본문이 "공개"라
                //   직접 ResolveEncounter()로 여는 공개에도 스코프를 열어, 이 공개의 반응이
                //   공개 1~4단계가 끝날 때까지 대기하게 한다. 이미 공개 중이면 중첩돼
                //   바깥 공개가 끝날 때 함께 플러시된다.
                if (found != null)
                {
                    BeginRevealScope();
                    try { ResolveEncounter(found); }
                    finally { EndRevealScope(); }
                }
                Ui.Refresh();
                return false;   // 활성화는 그대로 진행한다.
            }
            return false;
        }

        /// <summary>
        /// 24026 크로스파이어 — 공격할 때 남은 체력이 가장 적은 아군 캐릭터를 공격한다.
        /// 그 공격은 압살과 원거리를 얻는다(원거리는 AttackHasRanged가 본다).
        /// MinionAttack의 공격 경로에서만 부른다(암약·기절 취소 때는 닿지 않는다).
        /// </summary>
        public bool HoodCrossfireAttack(Card minion, int atk)
        {
            if (minion == null || minion.Def == null || minion.Def.Code != "24026" || GameEnded) return false;
            if (IsTextBlanked(minion)) return false;
            var cands = new List<Card>();
            foreach (PlayerState p in PlayersInPlayerOrder())
            {
                if (p == null || p.Defeated) continue;
                if (p.Identity != null) cands.Add(p.Identity);
                cands.AddRange(p.Play.Where(c => c.Def != null && c.Def.Kind == CardType.Ally));
            }
            if (cands.Count == 0) return false;
            int low = cands.Min(c => c.MaxHp - c.Damage);
            var tied = cands.Where(c => c.MaxHp - c.Damage == low).ToList();
            Card victim = tied.Count == 1 ? tied[0]
                : PickCharacter("크로스파이어 — 공격받을 캐릭터", tied, true) ?? tied[0];
            Say($"크로스파이어: 남은 체력이 가장 적은 {Josa.Eul(victim.Name)} 공격합니다. (압살·원거리)");
            PlayerState owner = PlayerOf(victim)
                ?? Players.FirstOrDefault(p => p != null && p.Play.Contains(victim))
                ?? Active;
            Card targetedAlly = victim.Def.Kind == CardType.Ally ? victim : null;
            using (As(owner))
                AttackPlayer(atk, true, false, "크로스파이어", true, minion, targetedAlly);
            Ui.Refresh();
            return true;
        }

        /// <summary>적이 당신을 상대로 활성화한 뒤의 강제 반응. attacked = 이번 활성화가 공격이었는가.</summary>
        public void HoodAfterEnemyActivated(Card enemy, bool dealt, bool attacked = false)
        {
            // 모듈러 카드는 후드 시나리오 밖에서도 쓰이므로 시나리오로 가리지 않는다.
            if (enemy == null || enemy.Def == null || GameEnded) return;
            // 그림 형제 계열 장착(24019~24022) — 장착된 적이 활성화한 뒤 버리고 효과 + 뒷면 조우 카드 1장.
            if (enemy.Attachments != null)
            {
                foreach (Card a in enemy.Attachments.Where(x => (x.Def.Code == "24019" || x.Def.Code == "24020" ||
                                                                 x.Def.Code == "24021" || x.Def.Code == "24022") && !IsTextBlanked(x)).ToList())
                {
                    if (GameEnded) return;
                    string code = a.Def.Code;
                    enemy.Attachments.Remove(a);
                    a.Host = null;
                    Say($"{a.Name}: 장착된 적이 활성화해 이 카드를 버립니다.");
                    ResetCard(a);
                    a.Zone = Zone.EncounterDiscard;
                    EncounterDiscard.Add(a);
                    switch (code)
                    {
                        case "24019":
                            if (Hand.Count > 0)
                            {
                                Card lost = Hand[Rng.Next(Hand.Count)];
                                Say($"블랙버드 펠릿: 손에서 {Josa.Eul(lost.Name)} 무작위로 버립니다.");
                                DiscardFromHand(lost, "블랙버드 펠릿");
                            }
                            HoodDealFacedown("블랙버드 펠릿");
                            break;
                        case "24020":
                            Say("부식성 달걀 폭탄: 간접 피해 3점");
                            AssignDamage(3, "부식성 달걀 폭탄");
                            if (!GameEnded) HoodDealFacedown("부식성 달걀 폭탄");
                            break;
                        case "24021":
                            Say("마비성 성진: 아이덴티티를 기절시킵니다.");
                            AddStatus(Identity, Status.Stunned, "기절");
                            HoodDealFacedown("마비성 성진");
                            break;
                        case "24022":
                            {
                                // 구간23 E7 — 장착 업그레이드는 Play가 아니라 호스트의 Attachments에
                                // 있으므로 HoodControlledCards로 아이덴티티·동료 장착분까지 모은다.
                                var own = HoodControlledCards(CardType.Ally, CardType.Support, CardType.Upgrade)
                                    .Where(c => !c.Def.Permanent).ToList(); // 영속 제외
                                if (own.Count > 0)
                                {
                                    var p = new ChoicePrompt { Title = "끊을 수 없는 실", PreviewCode = "24022", Cancelable = false };
                                    foreach (Card c in own) p.Add(c.Name + " 버리기", c);
                                    int i = Choose(p);
                                    Card drop = i >= 0 && i < p.Options.Count ? (Card)p.Options[i].Tag : own[0];
                                    Say($"끊을 수 없는 실: {Josa.Eul(drop.Name)} 버립니다.");
                                    DiscardFromPlay(drop, "끊을 수 없는 실");
                                }
                                if (!GameEnded) HoodDealFacedown("끊을 수 없는 실");
                                break;
                            }
                    }
                }
            }
            // 24015 그리핀 — 공격해 피해를 준 뒤 그 캐릭터를 기절시킨다.
            // 재검사 — 전에는 dealt(아이덴티티 피해 여부)만 보고 아이덴티티를 기절시켜,
            //  동료가 방어해 맞으면 발동하지 않거나 엉뚱한 캐릭터가 기절했다.
            if (enemy.Def.Code == "24015" && attacked && !IsTextBlanked(enemy) && !GameEnded)
            {
                Card victim = LastAttackDamagedCharacter;
                bool victimInPlay = victim != null &&
                    (Players.Any(p => p != null && !p.Defeated && p.Identity == victim) ||
                     AllPlay.Contains(victim));
                if (victimInPlay)
                {
                    Say($"그리핀: 피해를 준 {Josa.Eul(victim.Name)} 기절시킵니다.");
                    AddStatus(victim, Status.Stunned, "기절");
                }
            }
            // 24043 비틀 · 24044 부메랑 · 24068 썬더볼의 '공격한 뒤' 강제 반응과
            // 24047 화이트 래빗의 '공격할 때' 강제 난입은 활성화 여부가 아니라 공격 자체가
            // 격발 조건이라, 배반 등으로 일으킨 공격까지 잡도록 AttackPlayer 쪽 훅
            // (HoodBeforeMinionAttackedYou/HoodAfterMinionAttackedYou)에서 처리한다.
            Ui.Refresh();
        }

        /// <summary>24047 화이트 래빗 — 당신을 공격할 때(강제 난입) 손에서 카드 1장을 무작위로 버린다.</summary>
        public void HoodBeforeMinionAttackedYou(Card enemy)
        {
            if (enemy == null || enemy.Def == null || GameEnded) return;
            if (enemy.Def.Code != "24047" || IsTextBlanked(enemy) || Hand.Count == 0) return;
            Card lost = Hand[Rng.Next(Hand.Count)];
            DiscardFromHand(lost, "화이트 래빗");
            Say($"화이트 래빗: 손에서 {Josa.Eul(lost.Name)} 무작위로 버립니다.");
            Ui.Refresh();
        }

        /// <summary>
        /// 24043 비틀 · 24044 부메랑 · 24068 썬더볼 — 당신을 공격한 뒤의 강제 반응.
        /// 활성화 공격뿐 아니라 배반(24048·24051 등)이 일으킨 공격에도 발동한다.
        /// </summary>
        public void HoodAfterMinionAttackedYou(Card enemy, bool dealtToIdentity)
        {
            if (enemy == null || enemy.Def == null || GameEnded) return;
            // 24043 비틀 — 공격해 당신에게 피해를 준 뒤, 비용이 가장 낮은 업그레이드 1장을 버린다.
            if (enemy.Def.Code == "24043" && !IsTextBlanked(enemy) && dealtToIdentity)
            {
                var ups = HoodControlledCards(CardType.Upgrade).Where(x => !x.Def.Permanent).ToList(); // 영속 제외
                if (ups.Count > 0)
                {
                    int low = ups.Min(c => c.Def.Cost);
                    var tied = ups.Where(c => c.Def.Cost == low).ToList();
                    Card drop = tied.Count == 1 ? tied[0] : (PickCharacter("비틀 — 버릴 업그레이드", tied, true) ?? tied[0]);
                    Say($"비틀: 비용이 가장 낮은 업그레이드 {Josa.Eul(drop.Name)} 버립니다.");
                    DiscardFromPlay(drop, "비틀");
                }
            }
            // 24044 부메랑 — 공격한 뒤 당신이 조종하는 동료 각각에게 피해 1.
            if (enemy.Def.Code == "24044" && !IsTextBlanked(enemy) && !GameEnded)
            {
                Say("부메랑: 당신이 조종하는 동료 각각에게 피해 1점");
                foreach (Card al in Play.Where(c => c.Def.Kind == CardType.Ally).ToList())
                {
                    if (GameEnded) return;
                    DealDamage(al, 1, false, "부메랑");
                }
            }
            // 24068 썬더볼 — 공격한 뒤 당신이 조종하는 캐릭터 각각에게 피해 1.
            if (enemy.Def.Code == "24068" && !IsTextBlanked(enemy) && !GameEnded)
            {
                Say("썬더볼: 당신이 조종하는 캐릭터 각각에게 피해 1점");
                MtsDamageEachFriendlyCharacter(1, "썬더볼");
            }
            Ui.Refresh();
        }

        /// <summary>
        /// 지금 플레이어가 조종하는 해당 종류 카드 — 플레이 영역뿐 아니라 장착된
        /// 업그레이드도 포함한다(장착된 업그레이드는 Play 목록에 없다).
        /// 잔존 근사 12 — 호스트는 아이덴티티·동료만이 아니다. 서포트 등 내 플레이
        /// 영역 카드에 장착된 업그레이드, 적(빌런·하수인)·음모에 붙은 플레이어
        /// 업그레이드(거미줄 포획 01009·미행 03032 등)도 조종자는 낸 플레이어라
        /// "you control"이다(사냥꾼 크레이븐 27097·고급 패션 27109 후보).
        /// </summary>
        public List<Card> HoodControlledCards(params CardType[] kinds)
        {
            var pool = Play.Where(c => c.Def != null && kinds.Contains(c.Def.Kind)).ToList();
            // 구간23 재검수 — 내 캐릭터에 장착됐어도 조종자가 다른 플레이어면
            // "you control"이 아니다. Owner가 비어 있는(셋업·테스트) 카드는
            // 지금까지처럼 내 것으로 본다.
            void AddAttachmentsOf(Card host, bool ownerMayBeNull)
            {
                if (host == null || host.Attachments == null) return;
                pool.AddRange(host.Attachments.Where(c => c.Def != null && !c.FaceDown && kinds.Contains(c.Def.Kind)
                    && (c.Owner == Active || (ownerMayBeNull && c.Owner == null))));
            }
            if (Identity != null) AddAttachmentsOf(Identity, true);
            // 내 플레이 영역의 모든 카드가 호스트일 수 있다(동료·서포트·업그레이드 등).
            foreach (Card host in Play.ToList()) AddAttachmentsOf(host, true);
            // 구간3 재검수 — 다른 플레이어의 카드에 장착했지만 조종자는
            // 지금 플레이어인 업그레이드도 "you control"이다(01173·01188 등).
            foreach (PlayerState pl in Players)
            {
                if (pl == null || pl == Active) continue;
                AddAttachmentsOf(pl.Identity, false);
                foreach (Card host in pl.Play.ToList()) AddAttachmentsOf(host, false);
            }
            // 적·음모 호스트 — 소유자가 지금 플레이어인 플레이어 카드만 조종 카드다.
            // 소유자 없는 조우 장착물은 조우 측이라 넣지 않는다.
            foreach (Card host in Enemies.ToList()) AddAttachmentsOf(host, false);
            foreach (Card host in SideSchemes.ToList()) AddAttachmentsOf(host, false);
            AddAttachmentsOf(MainScheme, false);
            return pool.Distinct().ToList();
        }

        /// <summary>적의 현재 공격 값 — 장착물 인쇄 공격력(24037 +3 · 24040 +1)과 24060 배경 +1 포함.</summary>
        public int HoodEnemyAttackValue(Card enemy)
        {
            if (enemy == null || enemy.Def == null) return 0;
            if (enemy == Villain) return VillainAtk;
            int v = Math.Max(0, enemy.Def.Atk) + enemy.TempAtk;
            if (enemy.Attachments != null)
                foreach (Card a in enemy.Attachments)
                    if (a.Def != null && a.Def.Kind == CardType.Attachment) v += a.Def.Atk;
            v += HoodAtkBonus(enemy);
            return Math.Max(0, v);
        }

        /// <summary>적의 현재 암약 값 — 장착물 인쇄 암약 보정 포함.</summary>
        public int HoodEnemySchemeValue(Card enemy)
        {
            if (enemy == null || enemy.Def == null) return 0;
            if (enemy == Villain) return VillainScheme;
            int v = Math.Max(0, enemy.Def.Sch);
            if (enemy.Attachments != null)
                foreach (Card a in enemy.Attachments)
                    if (a.Def != null && a.Def.Kind == CardType.Attachment) v += a.Def.Sch;
            return Math.Max(0, v);
        }

        /// <summary>뒷면 조우 카드 1장을 지금 플레이어에게 준다.</summary>
        public void HoodDealFacedown(string reason)
        {
            if (W97OfferReconPrevent(Active)) return;   // 구간52 A2
            Card c = TopEncounter();
            if (c == null) { NoticeNoEncounterDeck(); return; }
            c.Zone = Zone.SetAside;
            c.FaceDown = true;
            Active.FacedownEncounters.Add(c);   // 위에서 정찰 확인済(구간52 A2)
            Say($"{Active.Label}: 뒷면 조우 카드 1장 ({reason})");
        }

        /// <summary>보복 보정 — 24038 홀로 실드(+2) · 24062 하수도 통로(+1) · 24064 최고의 인재(빌런·정예 +1).</summary>
        public int HoodRetaliateBonus(Card c)
        {
            // 모듈러 카드는 후드 시나리오 밖에서도 쓰이므로 시나리오로 가리지 않는다.
            if (c == null || c.Def == null) return 0;
            int v = 0;
            if (c.Attachments != null) v += 2 * c.Attachments.Count(a => a.Def.Code == "24038" && !IsTextBlanked(a));
            Card sewer = MtsFindInPlay("24062"); if (sewer != null && !IsTextBlanked(sewer)) v += 1;
            if (SideSchemes.Any(s => s.Def.Code == "24064" && !IsTextBlanked(s)))
            {
                if (c == Villain || IsCrewVillain(c) || IsHoodElite(c)) v += 1;
            }
            return v;
        }

        /// <summary>공격 보정 — 24060 뒷골목 아지트(플레이 영역 캐릭터 각각 +1 ATK).</summary>
        public int HoodAtkBonus(Card c)
        {
            if (c == null) return 0;
            Card env24060 = MtsFindInPlay("24060"); return env24060 != null && !IsTextBlanked(env24060) ? 1 : 0;
        }

        /// <summary>저지 보정 — 24061 비밀 아지트(히어로·동료 +1 THW).</summary>
        public int HoodThwBonus(Card c)
        {
            if (c == null) return 0;
            Card env24061 = MtsFindInPlay("24061"); return env24061 != null && !IsTextBlanked(env24061) ? 1 : 0;
        }

        /// <summary>24037 화염방사기 — 장착된 하수인의 공격은 간접 피해를 준다.</summary>
        public bool HoodAttackIsIndirect(Card attacker)
        {
            return attacker != null && attacker.Attachments != null &&
                   attacker.Attachments.Any(a => a.Def.Code == "24037" && !IsTextBlanked(a));
        }

        /// <summary>24066 불도저 — 공격이 압살을 얻는다(장착 24040 기술 건틀릿도).</summary>
        public bool HoodAttackHasOverkill(Card attacker)
        {
            if (attacker == null) return false;
            if (attacker.Def.Code == "24066" && !IsTextBlanked(attacker)) return true;
            return attacker.Attachments != null && attacker.Attachments.Any(a => a.Def.Code == "24040" && !IsTextBlanked(a));
        }

        /// <summary>24033 자가 실험 — [[투사]] 적이 받을 피해를 대신 이 음모에서 위협으로 제거한다.</summary>
        public bool HoodTryRedirectBruteDamage(Card target, ref int amount, string source)
        {
            // 모듈러 카드는 후드 시나리오 밖에서도 쓰이므로 시나리오로 가리지 않는다.
            if (target == null || amount <= 0) return false;
            if (!Enemies.Contains(target) || !HasTrait(target, "Brute")) return false;
            // 재검사 — 강인함 상태 카드는 "받을 때" 강제 난입보다 먼저 피해를 막는다.
            //  전에는 위협을 제거하면서 강인함이 그대로 남았다.
            if (target.Tough) return false;
            Card scheme = SideSchemes.FirstOrDefault(s => s.Def.Code == "24033" && !IsTextBlanked(s));
            if (scheme == null || scheme.Threat <= 0) return false;
            // 구간23 P1 결정 — 위협이 피해보다 적으면 위협만큼만 대체되고 초과 피해는 적이 그대로 받는다.
            int redirected = Math.Min(amount, scheme.Threat);
            Say($"자가 실험: {Josa.Iga(target.Name)} 받을 피해 {amount}점 중 {redirected}점 대신 이 음모에서 위협 {redirected}를 제거합니다.");
            // 재검사 — RemoveThreat를 거쳐야 위협이 0이 됐을 때 음모가 격파된다.
            //  전에는 Threat만 줄여 위협 0인 음모가 플레이 영역에 남았다.
            RemoveThreat(scheme, redirected, "자가 실험", ThreatRemovalSource.Encounter);
            amount -= redirected;
            Ui.Refresh();
            return amount <= 0;
        }

        /// <summary>24046 스피드 데몬 — 캐릭터가 공격할 때 스피드 데몬이 그 캐릭터를 먼저 공격한다.</summary>
        public bool HoodSpeedDemonCounter(Card target, Card attacker)
        {
            if (target == null || target.Def == null || target.Def.Code != "24046" || IsTextBlanked(target) || attacker == null || GameEnded) return false;
            if (!Minions.Contains(target)) return false;
            // 기절한 스피드 데몬은 공격하지 못하고 기절만 제거된다(동료 공격 경로도 마찬가지).
            if (target.Stunned)
            {
                target.Status &= ~Status.Stunned;
                Say("스피드 데몬: 기절 상태라 반격하지 못합니다. (기절 제거)");
                Ui.Refresh();
                return false;
            }
            // v3.5 — 단순 피해가 아니라 '스피드 데몬이 그 캐릭터를 공격'한다:
            //   히어로면 정식 공격(방어 선택·부스트 없음)으로 처리하고, 동료면 그 동료가 공격받는다.
            //   공격 값은 장착물(24037 +3 등)·배경(24060 +1) 보정을 포함한다.
            int atk = HoodEnemyAttackValue(target);
            Say("스피드 데몬: 공격한 캐릭터를 먼저 공격합니다.");
            Ui.Animate(AnimKind.Strike, attacker.Uid, atk.ToString(), target.Uid);
            Ui.Pause(320);
            if (attacker == Identity && Form == Form.Hero)
            {
                ClearBoostState();
                AttackPlayer(atk, HoodAttackHasOverkill(target), false, "스피드 데몬", true, target);
            }
            else if (HoodAttackIsIndirect(target))
            {
                // 24037 화염방사기 장착 시 이 공격도 간접 피해를 준다.
                AssignIndirectAttackDamage(atk, "스피드 데몬", target);   // 구간22 재검수 E7
            }
            else if (attacker.Def != null && attacker.Def.Kind == CardType.Ally)
            {
                // 구간23 근사 A3 — 동료 공격자도 정식 공격 절차(방어 선언·공격받은 뒤 반응)를 거친다.
                ClearBoostState();
                AttackPlayer(atk, HoodAttackHasOverkill(target), false, "스피드 데몬", true, target, attacker);
            }
            else
            {
                DealDamage(attacker, atk, false, "스피드 데몬", true);
            }
            Ui.Refresh();
            return false;   // 원래 공격은 그대로 진행한다(공격자가 쓰러졌으면 호출부가 막는다).
        }

        /// <summary>24045 쇼커 — 공격받은 뒤 공격한 캐릭터를 기절시킨다.</summary>
        public void HoodAfterAttackedMinion(Card target, Card attacker = null)
        {
            if (target == null || target.Def == null || GameEnded) return;
            if (target.Def.Code != "24045" || IsTextBlanked(target)) return;
            // 구간23 P2 결정 — 공격으로 격파돼 플레이 영역을 떠난 쇼커는
            // "공격받은 뒤" 강제 반응을 발동하지 않는다(보복과 같은 in-play 기준).
            if (!Minions.Contains(target)) return;
            // 공격자는 호출부가 넘긴 값을 쓴다 — Wave4LastAttacker는 중첩 공격으로 바뀔 수 있다.
            Card atk = attacker ?? Wave4LastAttacker;
            if (atk == null) return;
            Say($"쇼커: 공격한 {Josa.Eul(atk.Name)} 기절시킵니다.");
            AddStatus(atk, Status.Stunned, "기절");
        }

        /// <summary>24061 비밀 아지트 — 적의 가속 아이콘 합계에 더한다.</summary>
        public int HoodExtraAccel()
        {
            Card hideout = MtsFindInPlay("24061"); if (hideout == null || IsTextBlanked(hideout)) return 0;
            int n = Enemies.Count();
            return n;
        }

        /// <summary>하수인이 격파된 뒤의 후드 조우 반응 — 24015 그리핀 · 24034 캘빈 자보.</summary>
        public void HoodAfterMinionDefeated(Card minion)
        {
            // 모듈러 카드는 후드 시나리오 밖에서도 쓰이므로 시나리오로 가리지 않는다.
            if (minion == null || minion.Def == null || GameEnded) return;
            if (minion.Def.Code == "24015" && !IsTextBlanked(minion))
            {
                // 재검사 — 기절한 아군 캐릭터는 전 플레이어 기준이다.
                bool stunned = Players.Any(p => p != null && !p.Defeated &&
                    ((p.Identity != null && p.Identity.Stunned) ||
                     p.Play.Any(c => c.Def != null && c.Def.Kind == CardType.Ally && c.Stunned)));
                if (stunned)
                {
                    Say("그리핀: 플레이 영역에 기절 상태인 아군 캐릭터가 있어 조우 덱에 섞습니다.");
                    // DefeatMinion이 뒤이어 장착물을 버리고 카드를 초기화한다.
                    //  조우 덱에 넣은 카드는 그쪽에서 버린 더미로 다시 보내지 않는다.
                    minion.Zone = Zone.EncounterDeck;
                    if (!EncounterDeck.Contains(minion)) EncounterDeck.Add(minion);
                    Shuffle(EncounterDeck);
                }
            }
            if (minion.Def.Code == "24034" && !IsTextBlanked(minion))
            {
                // 재검사 — 탐색 범위는 조우 덱·버린 더미뿐이다. 전에는 따로 놓은 영역까지
                //  뒤지고, 못 찾으면 NewCard로 하이드 복사본을 만들어 냈다(하이드가 이미
                //  플레이 영역에 있어도 두 번째 하이드가 등장했다).
                Card hyde = EncounterDeck.FirstOrDefault(c => c.Def.Code == "24035")
                            ?? EncounterDiscard.FirstOrDefault(c => c.Def.Code == "24035");
                PlayerState owner = minion.EngagedWith ?? Active;
                if (owner == null || owner.Defeated) owner = Active;
                if (hyde != null)
                {
                    EncounterDeck.Remove(hyde);
                    EncounterDiscard.Remove(hyde);
                    ResetCard(hyde);
                    using (As(owner))
                    {
                        Say("캘빈 자보: 조우 덱과 버린 더미에서 미스터 하이드를 찾아 그 플레이어와 교전 상태로 놓습니다.");
                        PutMinion(hyde, false);   // v3.15.8 — put him into play
                        hyde.EngagedWith = owner;
                    }
                }
                else Say("캘빈 자보: 조우 덱과 버린 더미에서 미스터 하이드를 찾지 못했습니다.");
                if (EncounterDeck.Count > 0) Shuffle(EncounterDeck);
            }
            Ui.Refresh();
        }

        /// <summary>스탠다드 II / 전문가 II 환경 카드 셋업 — 조우 덱에 있으면 플레이 영역에 놓는다.</summary>
        public void Wave4StandardIISetup()
        {
            bool expert = Setup != null && DifficultyRules.IsExpertBase(Setup.Difficulty);   // 히로익도 전문가 면
            bool moved = false;
            bool placed = false;
            foreach (string code in new[] { "24049", "24049a", "24049b" })
            {
                Card c = EncounterDeck.FirstOrDefault(x => x.Def.Code == code);
                if (c == null) continue;
                bool isExpertCard = code == "24049b";
                bool want = expert ? isExpertCard : !isExpertCard;
                EncounterDeck.Remove(c);
                moved = true;
                // 강적은 양면 카드 1장이다. 반대 면(과 데이터 중복인 24049)은 게임에서
                // 제거한다 — 조우 덱으로 되돌리면 반대 모드 면이 공개될 수 있었다.
                // 스탠다드 면도 24049·24049a 두 장이 있어 한 장만 놓는다.
                if (!want || placed)
                {
                    c.Zone = Zone.SetAside;
                    if (!SetAside.Contains(c)) SetAside.Add(c);
                    continue;
                }
                placed = true;
                c.Zone = Zone.Play;
                Play.Add(c);
                Say($"셋업: {Josa.QEul(c.Name)} 플레이 영역에 놓습니다.");
            }
            // 카드를 옮겼을 때만 섞는다 — 옮기지 않았으면 조우 덱 순서를 건드리지 않는다(기존 동작 보존).
            if (moved && EncounterDeck.Count > 0) Shuffle(EncounterDeck);
        }
    }
}
