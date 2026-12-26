using System;
using System.Collections.Generic;
using System.Linq;

namespace MarvelChampionsPC.Engine
{
    /// <summary>
    /// Wave 9 구간(d) — 바론 제모 시나리오 + S.H.I.E.L.D. 이사회/비밀 카운터/고발 본체.
    /// 캠페인 슬롯·기록은 Wave94Campaign.cs, 카드별 효과는 Wave94Cards.cs.
    /// 공용 훅 호출 지점 목록은 Wave94Campaign.cs 머리말 참조.
    /// </summary>
    public sealed partial class Game
    {
        // ══════════════════════════════════════════════ 셋업

        /// <summary>시나리오 셋업 진입점(RunScenarioSetup 훅).</summary>
        public void RunW94ScenarioSetup()
        {
            if (Scenario == null || GameEnded) return;
            if (W94InCampaign) W94CampaignSetup();
            else W94MaybeSetupBoardModule();
            if (!W94IsZemoScenario) return;

            // 바론 제모 체력은 인원수로 늘지 않는다(고정 12/16).
            if (Villain != null && (Villain.Def.Code == "50165a" || Villain.Def.Code == "50166a"))
            {
                Villain.MaxHp = Villain.Def.Hp;
                Villain.Damage = 0;
                Say($"바론 제모 체력은 인원수와 무관하게 {Villain.MaxHp}입니다.");
            }

            if (W94InCampaign)
            {
                AoSCampaign camp = W94Camp;
                if (camp != null)
                {
                    // 시나리오 3에서 남았던 어댑토이드 환경을 플레이에 놓고,
                    // 어댑토이드 하수인 각 복사본을 조우 덱에 섞는다.
                    foreach (string code in camp.AdaptoidEnvironments)
                    {
                        if (AllPlay.Any(c => c.Def != null && c.Def.Code == code)) continue;
                        Card env = NewCard(code);
                        env.Zone = Zone.Play;
                        Players[0].Play.Add(env);
                        Say($"캠페인: 어댑토이드 환경 {Josa.QEul(env.Name)} 플레이에 놓습니다.");
                    }
                    if (W94AddCampaignZemoExtras(camp) > 0)
                        Say("캠페인: 어댑토이드 하수인과 생존 썬더볼트 조우 세트를 조우 덱에 섞습니다.");
                }
            }
            else
            {
                // 단독 플레이 — 증거를 새로 준비하고 이사 환경마다 비밀 카운터 2개.
                W94PrepareEvidence(W94AimEvidence, W94ShieldEvidence);
                W94GainedEvidence.Clear();
                var counters = new Dictionary<string, int>(StringComparer.Ordinal);
                foreach (string front in W94BoardFronts) counters[front] = 2;
                W94SetupBoard(counters, new List<string>());
                W94ShuffleAimInterference();
                Say("셋업: 증거를 준비합니다. 각 이사 환경에 비밀 카운터 2개를 놓습니다.");
            }
            Ui.Refresh();
        }

        /// <summary>
        /// 시나리오 구성 전수조사 구간10 — S.H.I.E.L.D. 이사회 모듈러를 캠페인 밖에서
        /// 쓸 때(AoS 룰북 Modular Set): 이사 환경 3명을 플레이에 놓고 각자 비밀
        /// 카운터 2개로 시작한다. A.I.M. 방해 3장은 모듈러 entries로 이미 조우
        /// 덱에 들어 있다. 캠페인·제모 단독 경로는 각자 이사 환경을 놓으므로 제외한다.
        /// </summary>
        public void W94MaybeSetupBoardModule()
        {
            if (_w94BoardSetupDone || Scenario == null || Setup == null) return;
            if (W94IsZemoScenario || Scenario.HasFixedModules || Scenario.NoModules) return;
            if (Scenario.Pack == "hood" || Scenario.Pack == "mojo" ||
                Scenario.Key == "thunderbolts") return;
            if (Setup.ModuleKey != "shield_executive_board") return;
            var counters = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (string front in W94BoardFronts) counters[front] = 2;
            W94SetupBoard(counters, new List<string>());
            Say("셋업: S.H.I.E.L.D. 이사회 모듈러 — 이사 환경마다 비밀 카운터 2개를 놓습니다.");
            Ui.Refresh();
        }

        private bool _w94CampaignZemoExtrasDone;

        /// <summary>
        /// 캠페인 바론 제모 셋업 추가 구성 — 어댑토이드 하수인(50113) 각 복사본(4장)과
        /// 생존 썬더볼트의 조우 세트를 장수까지 포함해 조우 덱에 섞는다.
        /// 졸트(50133)는 소속이 썬더볼츠 빌런 세트라 그 세트는 넣지 않고 졸트 1장만 넣는다
        /// (룰북 "except for Jolt's (133)"). 반환값은 넣은 장수, 재호출 시 0(멱등).
        /// 시나리오 구성 전수조사 구간11에서 코드 중복 제거가 중복 장수를 지우던 것을 고쳤다.
        /// </summary>
        public int W94AddCampaignZemoExtras(AoSCampaign camp)
        {
            if (camp == null || _w94CampaignZemoExtrasDone) return 0;
            _w94CampaignZemoExtrasDone = true;
            int added = 0;
            void Add(string code)
            {
                Card c = NewCard(code);
                c.Zone = Zone.EncounterDeck;
                EncounterDeck.Add(c);
                added++;
            }
            foreach (CardDef def in CardDatabase.All.Values
                         .Where(d => d.Kind == CardType.Minion && TraitsContain(d.Traits, "Adaptoid")))
                for (int i = 0; i < Math.Max(1, def.Qty); i++) Add(def.Code);
            var seenSets = new HashSet<string>(StringComparer.Ordinal);
            foreach (string code in camp.SurvivingThunderbolts.Distinct())
            {
                if (!CardDatabase.All.TryGetValue(code, out CardDef def)) continue;
                if (code == "50133") { Add(code); continue; }
                if (string.IsNullOrEmpty(def.Set) || !seenSets.Add(def.Set)) continue;
                // CardDatabase.Module은 못 찾으면 첫 모듈러를 돌려주므로 키 존재를 먼저 본다.
                ModuleInfo module = CardDatabase.Modules.Any(m => m.Key == def.Set)
                    ? CardDatabase.Module(def.Set) : null;
                if (module != null)
                {
                    foreach (string setCode in module.Cards) Add(setCode);
                }
                else
                {
                    foreach (CardDef setCard in CardDatabase.All.Values
                                 .Where(d => d.Set == def.Set && d.Faction == Faction.Encounter))
                        for (int i = 0; i < Math.Max(1, setCard.Qty); i++) Add(setCard.Code);
                }
            }
            if (added > 0) Shuffle(EncounterDeck);
            return added;
        }

        // ══════════════════════════════════════════════ 이사 · 비밀 카운터

        public List<Card> W94BoardEnvironments() =>
            W94BoardCards.Where(c => c != null && c.Def != null &&
                c.Def.Kind == CardType.Environment && AllPlay.Contains(c)).ToList();

        public List<Card> W94BoardAttachments() =>
            W94BoardCards.Where(c => c != null && c.Def != null &&
                c.Def.Kind == CardType.Attachment && Villain != null &&
                Villain.Attachments.Contains(c)).ToList();

        /// <summary>뒤집힘 임계치 — 전문가 모드 3개, 그 외 4개.</summary>
        public int W94BoardFlipThreshold =>
            Setup != null && Setup.Difficulty == Difficulty.Expert ? 3 : 4;

        public Card W94PickBoardEnvironment(string title)
        {
            var envs = W94BoardEnvironments();
            if (envs.Count == 0) return null;
            if (envs.Count == 1) return envs[0];
            return PickCharacter(title, envs);
        }

        public Card W94PickBoardCard(string title)
        {
            var cards = W94BoardCards.Where(c => c != null && c.Def != null &&
                (AllPlay.Contains(c) || (Villain != null && Villain.Attachments.Contains(c)))).ToList();
            if (cards.Count == 0) return null;
            if (cards.Count == 1) return cards[0];
            return PickCharacter(title, cards, true);
        }

        /// <summary>
        /// 이사 카드에 비밀 카운터 n개를 놓는다. 한 개씩 놓아 장착 면 강제 반응과
        /// 환경 뒤집힘(임계치)을 카운터마다 해결한다.
        /// </summary>
        public void W94PlaceSecretCounters(Card board, int n, string source)
        {
            if (board == null || n <= 0 || GameEnded) return;
            for (int i = 0; i < n && !GameEnded; i++)
            {
                board.Counters++;
                Say($"{source}: '{board.Name}'에 비밀 카운터 1개를 놓습니다. (총 {board.Counters}개)");
                Ui.Animate(AnimKind.Flash, board.Uid, null);
                if (board.Def.Kind == CardType.Attachment)
                    W94BoardAttachmentForcedResponse(board);
                else
                    W94CheckBoardFlip(board);
                Ui.Refresh();
            }
        }

        /// <summary>비밀 카운터가 가장 적은 이사 환경에 n개를 놓는다(동률이면 플레이어 선택).</summary>
        public void W94PlaceSecretCountersOnFewest(int n, string source)
        {
            for (int i = 0; i < n && !GameEnded; i++)
            {
                var envs = W94BoardEnvironments();
                if (envs.Count == 0) { Say($"{source}: 이사 환경이 없어 비밀 카운터를 놓지 못합니다."); return; }
                int min = envs.Min(c => c.Counters);
                var ties = envs.Where(c => c.Counters == min).ToList();
                Card pick = ties.Count == 1 ? ties[0]
                    : PickCharacter($"{source} — 비밀 카운터가 가장 적은 이사 환경", ties, true);
                if (pick == null) pick = ties[0];
                W94PlaceSecretCounters(pick, 1, source);
            }
        }

        /// <summary>이사 환경들에서 비밀 카운터 n개를 제거한다(어느 환경에서 뺄지는 플레이어 선택).</summary>
        public int W94RemoveSecretCountersFromEnvironments(int n, string source)
        {
            int removed = 0;
            for (int i = 0; i < n && !GameEnded; i++)
            {
                var envs = W94BoardEnvironments().Where(c => c.Counters > 0).ToList();
                if (envs.Count == 0) break;
                Card pick = envs.Count == 1 ? envs[0]
                    : PickCharacter($"{source} — 비밀 카운터를 제거할 이사 환경", envs, true);
                if (pick == null) break;
                pick.Counters--;
                removed++;
                Say($"{source}: '{pick.Name}'에서 비밀 카운터 1개를 제거합니다. (남은 {pick.Counters}개)");
            }
            if (removed > 0) Ui.Refresh();
            return removed;
        }

        /// <summary>이사 환경의 비밀 카운터가 임계치 이상이면 장착 면으로 뒤집어 빌런에게 붙인다.</summary>
        public void W94CheckBoardFlip(Card board)
        {
            if (board == null || board.Def == null || GameEnded) return;
            if (board.Def.Kind != CardType.Environment) return;
            if (!W94BoardFronts.Contains(board.Def.Code)) return;
            if (board.Counters < W94BoardFlipThreshold) return;
            W94FlipBoardMember(board);
        }

        /// <summary>이사를 장착 면으로 뒤집어 빌런에게 장착한다(비밀 카운터 유지).</summary>
        public void W94FlipBoardMember(Card board)
        {
            if (board == null || board.Def == null || Villain == null) return;
            string front = board.Def.Code;
            if (!front.EndsWith("a", StringComparison.Ordinal)) return;
            foreach (PlayerState p in Players) p.Play.Remove(board);
            board.Def = CardDatabase.Get(front.Substring(0, 5) + "b");
            board.Zone = Zone.Play;
            board.Host = Villain;
            if (!Villain.Attachments.Contains(board)) Villain.Attachments.Add(board);
            Say($"{Josa.QIga(board.Name)} 장착 면으로 뒤집혀 {Villain.Name}에게 장착됩니다. (비밀 카운터 {board.Counters}개)");
            Ui.Animate(AnimKind.Attach, Villain.Uid, board.Def.Code);
            Ui.Sound(SoundKind.Bad);
            Ui.Refresh();
            if (W94BoardAttachments().Count >= 3 && !GameEnded)
                Lose("이사 장착물이 3장 플레이 중입니다.");
        }

        /// <summary>이사 장착물에 비밀 카운터가 놓인 뒤의 강제 반응.</summary>
        private void W94BoardAttachmentForcedResponse(Card board)
        {
            if (board == null || board.Def == null || GameEnded || IsTextBlanked(board)) return;
            switch (board.Def.Code)
            {
                case "50181b":   // 의료 책임자의 조력자
                {
                    var friendly = W94FriendlyCharacters();
                    Card weakest = friendly.Count == 0 ? null
                        : friendly.OrderBy(c => c.MaxHp - c.Damage).First();
                    var q = new ChoicePrompt
                    {
                        Title = board.Name,
                        Message = "강제 반응: 빌런의 피해 2점을 치료하거나, 남은 생명력이 가장 적은 우호적 캐릭터에게 피해 1점을 줍니다.",
                        PreviewCode = board.Def.Code, Cancelable = false
                    };
                    q.Add("빌런의 피해 2점을 치료한다");
                    q.Add(weakest != null ? $"{weakest.Name}에게 피해 1점을 준다" : "우호적 캐릭터에게 피해 1점 (대상 없음)",
                        null, null, weakest != null);
                    if (Choose(q) == 0 || weakest == null)
                    {
                        if (Villain != null) Heal(Villain, 2);
                        Say($"{board.Name}: 빌런의 피해 2점을 치료합니다.");
                    }
                    else
                    {
                        Say($"{board.Name}: {weakest.Name}에게 피해 1점을 줍니다.");
                        DealDamage(weakest, 1, false, board.Name);
                    }
                    break;
                }
                case "50182b":   // 감시 책임자의 조력자
                    Say($"{board.Name}: 메인 음모에 위협 2를 놓습니다.");
                    PlaceThreat(MainScheme, 2, board.Name);
                    break;
                case "50183b":   // 전술 책임자의 조력자
                {
                    var friendly = W94FriendlyCharacters();
                    if (friendly.Count == 0) break;
                    Card pick = friendly.Count == 1 ? friendly[0]
                        : PickCharacter($"{board.Name} — 피해 2점을 받을 우호적 캐릭터", friendly, true);
                    if (pick == null) pick = friendly[0];
                    Say($"{board.Name}: {pick.Name}에게 피해 2점을 줍니다.");
                    DealDamage(pick, 2, false, board.Name);
                    break;
                }
            }
            Ui.Refresh();
        }

        /// <summary>플레이 중인 우호적 캐릭터(아이덴티티·동료).</summary>
        public List<Card> W94FriendlyCharacters()
        {
            var list = new List<Card>();
            foreach (PlayerState p in PlayersInPlayerOrder())
            {
                if (p.Defeated) continue;
                if (p.Identity != null) list.Add(p.Identity);
                list.AddRange(p.Play.Where(c => c.Def != null && c.Def.Kind == CardType.Ally));
            }
            return list;
        }

        // ══════════════════════════════════════════════ 바론 제모 본체

        /// <summary>
        /// 가면 면 제모의 강제 난입 — 격파될 때 대신 체력을 되돌리고
        /// 이사 환경들에서 비밀 카운터 3개를 제거한다. 본문이 무효면 발동하지 않는다.
        /// </summary>
        public bool W94ZemoDefeatIntercept()
        {
            if (Villain == null || Villain.Def == null || GameEnded) return false;
            if (Villain.Def.Code != "50165a" && Villain.Def.Code != "50166a") return false;
            if (IsTextBlanked(Villain)) return false;
            Villain.MaxHp = Villain.Def.Hp;
            Villain.Damage = 0;
            Say($"바론 제모 강제 난입: 격파되는 대신 생명력을 {Villain.MaxHp}로 되돌립니다.");
            Ui.Animate(AnimKind.Banner, null, "바론 제모는 쓰러지지 않는다!");
            W94RemoveSecretCountersFromEnvironments(3, "바론 제모");
            Ui.Refresh();
            return true;
        }

        /// <summary>
        /// 가면 벗음 면 제모의 ★ 강제 난입 — 활성화할 때 이사 카드에 비밀 카운터를 놓거나
        /// 이번 활성화에 부스트 카드 1장을 추가로 준다. 기절·혼란으로 활성화가 대체된 뒤에만 부른다.
        /// </summary>
        public void W94ZemoActivationInterrupt()
        {
            if (Villain == null || Villain.Def == null || GameEnded) return;
            if (Villain.Def.Code != "50165b" && Villain.Def.Code != "50166b") return;
            if (IsTextBlanked(Villain)) return;
            int n = Villain.Def.Code == "50166b" ? 2 : 1;
            bool hasBoard = W94BoardCards.Any(c => c != null && c.Def != null &&
                (AllPlay.Contains(c) || Villain.Attachments.Contains(c)));
            var q = new ChoicePrompt
            {
                Title = "바론 제모",
                Message = $"강제 난입: 이사 카드에 비밀 카운터 {n}개를 놓거나, 이번 활성화에 부스트 카드 1장을 추가로 줍니다.",
                PreviewCode = Villain.Def.Code, Cancelable = false,
                PlayerIndex = ActiveIndex, PlayerLabel = Active.Label
            };
            q.Add($"이사 카드에 비밀 카운터 {n}개를 놓는다", null, null, hasBoard);
            q.Add("부스트 카드 1장을 추가로 준다");
            if (Choose(q) == 0 && hasBoard)
            {
                for (int i = 0; i < n && !GameEnded; i++)
                {
                    Card pick = W94PickBoardCard($"바론 제모 — 비밀 카운터를 놓을 이사 카드 ({i + 1}/{n})");
                    if (pick == null) break;
                    W94PlaceSecretCounters(pick, 1, "바론 제모");
                }
            }
            else
            {
                VillainExtraBoostCards++;
                Say("바론 제모: 이번 활성화에 부스트 카드 1장을 추가로 받습니다.");
            }
            Ui.Refresh();
        }

        /// <summary>제모를 가면 벗음 면으로 뒤집고 체력을 인쇄값으로 되돌린다(상태·장착 유지).</summary>
        public void W94FlipZemoUnmasked()
        {
            if (Villain == null || Villain.Def == null) return;
            string code = Villain.Def.Code;
            if (code != "50165a" && code != "50166a") return;
            Villain.Def = CardDatabase.Get(code.Substring(0, 5) + "b");
            Villain.MaxHp = Villain.Def.Hp;
            Villain.Damage = 0;
            Say($"바론 제모가 가면 벗음 면으로 뒤집힙니다. (생명력 {Villain.MaxHp})");
            Ui.Animate(AnimKind.Banner, null, "가면 벗음!");
            Ui.Refresh();
        }

        /// <summary>조우 덱·버린 더미에서 바론 제모의 검을 찾아 장착한다.</summary>
        public void W94AttachZemoSword()
        {
            if (Villain == null) return;
            if (Villain.Attachments.Any(a => a.Def != null && a.Def.Code == "50170")) return;
            Card sword = EncounterDeck.FirstOrDefault(c => c.Def != null && c.Def.Code == "50170")
                ?? EncounterDiscard.FirstOrDefault(c => c.Def != null && c.Def.Code == "50170");
            if (sword == null)
            {
                Say("바론 제모의 검을 찾지 못했습니다.");
                return;
            }
            EncounterDeck.Remove(sword);
            EncounterDiscard.Remove(sword);
            Shuffle(EncounterDeck);
            AttachToVillain(sword);
        }

        // ══════════════════════════════════════════════ 플레이어 단계 종료 반응 · 고발

        /// <summary>
        /// 제모의 조종 (1B) 반응 + 고발 진행 — 플레이어 단계가 끝난 뒤 선 플레이어가 고른다.
        /// 증거 획득과 고발은 둘 다 할 수 있다(증거를 얻은 뒤에도 고발할 수 있다).
        /// </summary>
        public void W94AfterPlayerPhase()
        {
            if (GameEnded || !W94IsZemoScenario) return;
            if (MainScheme == null || MainScheme.Def == null || MainScheme.Def.Code != "50167b") return;
            if (IsTextBlanked(MainScheme)) return;
            PlayerState first = Players[Math.Max(0, Math.Min(Players.Count - 1, FirstPlayerIndex))];
            if (first.Defeated) return;
            using (As(first))
            {
                while (!GameEnded && MainScheme != null && MainScheme.Def.Code == "50167b")
                {
                    var zeroEnvs = W94BoardEnvironments().Where(c => c.Counters <= 0).ToList();
                    bool canGain = zeroEnvs.Count > 0 && W94ShieldEvidence.Count > 0;
                    int gainN = W94InCampaign ? 1 : 2;
                    var q = new ChoicePrompt
                    {
                        Title = "제모의 조종 (1B)",
                        Message = "플레이어 단계가 끝났습니다. 선 플레이어는 비밀 카운터가 없는 이사 환경에 " +
                                  $"비밀 카운터 2개를 놓아 S.H.I.E.L.D. 봉투에서 카드 {gainN}장을 얻을 수 있습니다. " +
                                  "고발을 하기 위해 2A로 진행할 수도 있습니다.",
                        PreviewCode = "50167b", Cancelable = false,
                        PlayerIndex = first.Index, PlayerLabel = first.Label
                    };
                    q.Add($"비밀 카운터 2개를 놓고 증거 {gainN}장을 얻는다", null,
                        canGain ? null : "비밀 카운터 없는 이사 환경이나 남은 증거가 없습니다", canGain);
                    q.Add("고발한다 (2A로 진행)");
                    q.Add("아무것도 하지 않는다");
                    int pick = Choose(q);
                    if (pick == 0 && canGain)
                    {
                        Card env = zeroEnvs.Count == 1 ? zeroEnvs[0]
                            : PickCharacter("제모의 조종 — 비밀 카운터 2개를 놓을 이사 환경", zeroEnvs);
                        if (env == null) return;
                        W94PlaceSecretCounters(env, 2, "제모의 조종 (1B)");
                        if (!GameEnded) W94GainEvidence(gainN, "제모의 조종 (1B)");
                        continue;
                    }
                    if (pick == 1)
                    {
                        Say("플레이어가 고발을 하기 위해 2A로 진행합니다.");
                        AdvanceMainScheme();
                    }
                    return;
                }
            }
        }

        /// <summary>캠페인 로그 조합표 — (수단,동기,기회) 코드 → 이사 환경 앞면 코드.</summary>
        public static string W94AccusedBoard(string means, string motive, string opportunity)
        {
            string key = means + "|" + motive + "|" + opportunity;
            switch (key)
            {
                // 최고 의료 책임자 (50181a)
                case "50185|50188|50191": case "50185|50188|50192":
                case "50185|50189|50191": case "50185|50189|50193":
                case "50185|50190|50192": case "50186|50188|50191":
                case "50186|50188|50192": case "50186|50189|50191":
                case "50187|50188|50191":
                    return "50181a";
                // 최고 감시 책임자 (50182a)
                case "50185|50189|50192": case "50186|50188|50193":
                case "50186|50189|50192": case "50186|50189|50193":
                case "50186|50190|50191": case "50186|50190|50192":
                case "50187|50189|50192": case "50187|50189|50193":
                case "50187|50190|50192":
                    return "50182a";
                // 최고 전술 책임자 (50183a)
                case "50185|50188|50193": case "50185|50190|50191":
                case "50185|50190|50193": case "50186|50190|50193":
                case "50187|50188|50192": case "50187|50188|50193":
                case "50187|50189|50191": case "50187|50190|50191":
                case "50187|50190|50193":
                    return "50183a";
                default:
                    return "";
            }
        }

        private string W94PickEvidenceGuess(string title, string[] pool)
        {
            // 이미 얻은 증거는 내통자의 것이 아니므로 추측 후보에서 뺀다.
            var options = pool.Where(c => !W94GainedEvidence.Contains(c)).ToList();
            if (options.Count == 0) options = pool.ToList();
            var q = new ChoicePrompt
            {
                Title = "고발 (2A)", Message = title, PreviewCode = "50168a",
                Cancelable = false, PlayerIndex = ActiveIndex, PlayerLabel = Active.Label
            };
            foreach (string code in options)
            {
                CardDef def = CardDatabase.Get(code);
                q.Add(def != null ? def.Ko : code, code);
            }
            int pick = Choose(q);
            if (pick < 0 || pick >= q.Options.Count) pick = 0;
            return (string)q.Options[pick].Tag;
        }

        /// <summary>
        /// 고발 (2B) 공개 — 추측(2A) → 실제 내통자 확인 → 틀린 항목마다 각 이사 카드에
        /// 비밀 카운터 1개, 고발한 이사가 틀리면 그 이사에게 3개 추가 → 제모 뒤집기·검 장착(3A)
        /// → 3B로 진행한다.
        /// </summary>
        public void W94ResolveAccusation(Card scheme)
        {
            if (GameEnded) return;
            string means = W94PickEvidenceGuess("수단을 추측하세요.", W94EvidenceMeans);
            string motive = W94PickEvidenceGuess("동기를 추측하세요.", W94EvidenceMotive);
            string opportunity = W94PickEvidenceGuess("기회를 추측하세요.", W94EvidenceOpportunity);
            string accusedFront = W94AccusedBoard(means, motive, opportunity);
            CardDef accusedDef = string.IsNullOrEmpty(accusedFront) ? null : CardDatabase.Get(accusedFront);
            Say($"고발: 수단 '{CardDatabase.Get(means).Ko}', 동기 '{CardDatabase.Get(motive).Ko}', " +
                $"기회 '{CardDatabase.Get(opportunity).Ko}' — {Josa.Eul((accusedDef != null ? accusedDef.Ko : "?"))} 지목합니다.");

            string trueMeans = W94AimEvidence.FirstOrDefault(c => W94EvidenceMeans.Contains(c)) ?? "";
            string trueMotive = W94AimEvidence.FirstOrDefault(c => W94EvidenceMotive.Contains(c)) ?? "";
            string trueOpportunity = W94AimEvidence.FirstOrDefault(c => W94EvidenceOpportunity.Contains(c)) ?? "";
            string moleFront = W94AccusedBoard(trueMeans, trueMotive, trueOpportunity);
            CardDef moleDef = string.IsNullOrEmpty(moleFront) ? null : CardDatabase.Get(moleFront);
            Say($"A.I.M. 봉투 확인: 실제 내통자는 {(moleDef != null ? moleDef.Ko : "?")}입니다. " +
                $"(수단 '{CardDatabase.Get(trueMeans).Ko}', 동기 '{CardDatabase.Get(trueMotive).Ko}', 기회 '{CardDatabase.Get(trueOpportunity).Ko}')");
            Ui.Animate(AnimKind.Banner, null, "내통자 공개!");

            int wrong = 0;
            if (means != trueMeans) wrong++;
            if (motive != trueMotive) wrong++;
            if (opportunity != trueOpportunity) wrong++;
            bool accusedWrong = accusedFront != moleFront;
            if (accusedWrong) wrong++;
            if (wrong == 0) Say("고발이 정확했습니다!");
            for (int i = 0; i < wrong && !GameEnded; i++)
            {
                foreach (Card board in W94BoardCards.ToList())
                {
                    if (GameEnded) break;
                    if (AllPlay.Contains(board) || (Villain != null && Villain.Attachments.Contains(board)))
                        W94PlaceSecretCounters(board, 1, "고발 (2B)");
                }
            }
            if (accusedWrong && !GameEnded)
            {
                Card accused = W94BoardCards.FirstOrDefault(c => c.Def != null &&
                    c.Def.Code.StartsWith(accusedFront.Substring(0, 5), StringComparison.Ordinal));
                if (accused != null)
                {
                    Say($"고발한 이사가 틀렸습니다 — '{accused.Name}'에게 비밀 카운터 3개를 추가로 놓습니다.");
                    W94PlaceSecretCounters(accused, 3, "고발 (2B)");
                }
            }
            if (GameEnded) return;

            // 3A — 제모를 가면 벗음 면으로 뒤집고 검을 장착한다.
            W94FlipZemoUnmasked();
            W94AttachZemoSword();
            // 내통자 정보를 3B 핸들러가 쓰도록 남긴다.
            _w94MoleFront = moleFront;
            AdvanceMainScheme();
        }

        private string _w94MoleFront = "";

        /// <summary>
        /// 제모와의 결전 (3B) 공개 — 내통자를 장착 면으로 뒤집어 장착하고,
        /// 각 이사 장착물의 비밀 카운터마다 위협 1[per_hero]를 놓는다.
        /// </summary>
        public void W94ResolveFightingZemo(Card scheme)
        {
            if (GameEnded || Villain == null) return;
            string moleFront = _w94MoleFront;
            if (string.IsNullOrEmpty(moleFront) && W94AimEvidence.Count == 3)
                moleFront = W94AccusedBoard(
                    W94AimEvidence.FirstOrDefault(c => W94EvidenceMeans.Contains(c)) ?? "",
                    W94AimEvidence.FirstOrDefault(c => W94EvidenceMotive.Contains(c)) ?? "",
                    W94AimEvidence.FirstOrDefault(c => W94EvidenceOpportunity.Contains(c)) ?? "");
            Card mole = string.IsNullOrEmpty(moleFront) ? null
                : W94BoardCards.FirstOrDefault(c => c.Def != null &&
                    c.Def.Code.StartsWith(moleFront.Substring(0, 5), StringComparison.Ordinal));
            if (mole != null && mole.Def.Kind == CardType.Environment)
                W94FlipBoardMember(mole);
            else if (mole != null)
                Say($"내통자 {Josa.QEun(mole.Name)} 이미 빌런에게 장착되어 있습니다.");
            if (GameEnded) return;
            int counters = W94BoardAttachments().Sum(c => Math.Max(0, c.Counters));
            int threat = counters * PlayerCount;
            if (threat > 0)
            {
                Say($"제모와의 결전 (3B): 이사 장착물의 비밀 카운터 {counters}개 × 인원 {PlayerCount} — 위협 {threat}를 놓습니다.");
                PlaceThreat(scheme, threat, "제모와의 결전 (3B)");
            }
            Ui.Refresh();
        }
    }
}
