using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine.Cards;

namespace MarvelChampionsPC.Engine
{
    /// <summary>
    /// v3.10 (Wave 6-2) — 뮤턴트 제네시스 시나리오 5종의 카드 밖 규칙.
    ///  · 세이버투스: 로버트 켈리(의원) 보호 · 추격 1B 반응 · 2B 완료 = 패배
    ///  · 프로젝트 와이드어웨이크: 무관용 작전 아래 뒷면 카드 · 대체 패배 조건 · 포로 동료
    ///  · 마스터 몰드: 암약할 때 센티넬 소환(부스트 없음) · 센티넬 경호
    ///  · 맨션 어택: 빌런 4명 무작위 로테이션 · 메인 음모 2B 4종 무작위 · 승리/패배 조건
    ///  · 매그니토: 자석 카운터 · 부가 음모 릴레이 · 누적 피해 상한 · 자기 방울
    /// 카드별 효과는 Cards/Handlers/Wave6M62*Handlers.cs 가 맡는다.
    /// 원작 룰북(MC32en Mutant Genesis)을 그대로 옮겼다.
    /// </summary>
    public sealed partial class Game
    {
        // ══════════════════════════════════════════════════════ 판정

        public bool IsW6Box => Scenario != null && Scenario.Pack == "mut_gen";
        public string W6Key => Scenario != null ? Scenario.Key : "";
        public bool IsSabretoothScenario => IsW6Box && W6Key == "sabretooth";
        public bool IsWideawakeScenario => IsW6Box && W6Key == "project_wideawake";
        public bool IsMasterMoldScenario => IsW6Box && W6Key == "master_mold";
        public bool IsMansionScenario => IsW6Box && W6Key == "mansion_attack";
        public bool IsMagnetoScenario => IsW6Box && W6Key == "magneto";

        /// <summary>플레이 영역의 앞면 카드 중 코드로 찾기.</summary>
        public Card W6FindInPlay(string code) =>
            Play.FirstOrDefault(c => c.Def != null && c.Def.Code == code);
        public Card W6FindSide(string code) =>
            SideSchemes.FirstOrDefault(c => c.Def != null && c.Def.Code == code);
        public Card W6FindMinion(string code) =>
            Minions.FirstOrDefault(c => c.Def != null && c.Def.Code == code);

        // ══════════════════════════════════════════════════════ 셋업

        private void RunW6ScenarioSetup()
        {
            if (!IsW6Box) return;
            // 캠페인 지시(역할·미래의 과거·부가 음모)가 먼저다 — 시나리오 셋업보다 앞선다.
            W6CampaignSetup();
            switch (W6Key)
            {
                case "sabretooth": W6SetupSabretooth(); break;
                case "project_wideawake": W6SetupWideawake(); break;
                case "master_mold": W6SetupMasterMold(); break;
                case "mansion_attack": W6SetupMansion(); break;
                case "magneto": W6SetupMagneto(); break;
            }
            Ui.Refresh();
        }

        // ─────────────────────────────────────────── 1. 세이버투스

        /// <summary>로버트 켈리 — 첫 플레이어의 조종 동료(동료 수 제한 제외).</summary>
        public Card W6RobertKelly { get; private set; }
        /// <summary>의원 보호(32065b) 환경 카드.</summary>
        public Card W6ProtectSenatorCard { get; private set; }
        /// <summary>로버트 켈리가 '의원 찾기'에 붙어 있는가(텍스트 상자 무효).</summary>
        public bool W6KellyAttached => W6RobertKelly != null && W6RobertKelly.Host != null;

        private void W6SetupSabretooth()
        {
            Card find = TakeFromEncounter("32065a");
            if (find == null)
            {
                find = NewCard("32065a");
                find.Zone = Zone.EncounterDeck;
            }
            PutSideScheme(find, "셋업", false);   // v3.15.8 — 셋업: 놓기
            // 로버트 켈리를 그 음모에 붙인다 — 플레이 영역에 있지만 어느 플레이어의 조종도 아니다.
            Card kelly = NewCard("32066");
            kelly.Zone = Zone.Play;
            kelly.MaxHp = 9;
            kelly.Host = find;
            find.Attachments.Add(kelly);
            Play.Add(kelly);
            W6RobertKelly = kelly;
            // 결정 사안 7 — 난이도 권고 자동 적용: 켈리 시작 피해 표준 1·전문가 2.
            kelly.Damage = Setup != null && Setup.Difficulty == Difficulty.Expert ? 2 : 1;
            Say($"셋업: '의원 찾기' 부가 음모를 플레이에 놓고 로버트 켈리를 붙입니다. (켈리 체력 9, 시작 피해 {kelly.Damage}, 조종자 없음)");
            Ui.Animate(AnimKind.BigBanner, null, "세이버투스!");
            Ui.Sound(SoundKind.Bad);
        }

        /// <summary>세이버투스 1B 강제 반응 — 빌런 페이즈 1단계 뒤 켈리에게 피해 2(3).</summary>
        public void W6AfterVillainPhaseStepOne()
        {
            if (GameEnded || !IsSabretoothScenario) return;
            if (MainScheme == null || MainScheme.Def.Code != "32063b") return;
            if (W6RobertKelly == null || !AllPlay.Contains(W6RobertKelly)) return;
            int dmg = Threat >= 6 * PlayerCount ? 3 : 2;
            Say($"세이버투스의 추격: 로버트 켈리에게 피해 {dmg}점 (이 음모 위협 {Threat}{(dmg == 3 ? " · 6[per_hero] 이상" : "")})");
            DealDamage(W6RobertKelly, dmg, false, "세이버투스의 추격");
            W6CheckKelly();
            Ui.Refresh();
        }

        /// <summary>켈리가 플레이를 떠나면 플레이어 패배.</summary>
        public void W6CheckKelly()
        {
            if (GameEnded || !IsSabretoothScenario) return;
            if (W6RobertKelly == null) return;
            bool gone = !AllPlay.Contains(W6RobertKelly) || W6RobertKelly.Damage >= W6RobertKelly.MaxHp;
            if (!gone) return;
            Lose("로버트 켈리가 플레이를 떠났습니다.");
        }

        /// <summary>방어되지 않은 공격의 피해를 로버트 켈리에게 준다 — 켈리가 조종되고 있을 때만.</summary>
        public bool W6KellyTakesUndefended()
        {
            if (!IsSabretoothScenario || W6RobertKelly == null || !AllPlay.Contains(W6RobertKelly)) return false;
            if (W6KellyAttached) return false;   // 텍스트 상자 무효
            // 웨이브6 검수 B — 켈리를 조종하는 플레이어(선 플레이어)에게 온 무방어 공격만 켈리가 받는다.
            if (W6RobertKelly.Owner != Active) return false;
            return true;
        }

        /// <summary>'의원 찾기'가 격파될 때 — 켈리를 떼어 내 선 플레이어가 조종하고, 메인 음모 2A로 진행.</summary>
        public void W6FindTheSenatorDefeated(Card scheme)
        {
            if (GameEnded || !IsSabretoothScenario || scheme == null) return;
            Card kelly = W6RobertKelly;
            PlayerState fp = Players[Math.Max(0, Math.Min(Players.Count - 1, FirstPlayerIndex))];
            if (kelly != null)
            {
                // 봇 검수 — 켈리가 이미 플레이를 떠났으면(버려짐 등) 되살리지 않는다.
                // 메인 음모 문구대로 플레이를 떠나면 패배다. 조우 버린 더미에 남은
                // 켈리를 플레이 영역에 다시 넣으면 같은 카드가 두 구역에 남는다.
                bool kellyInPlay = AllPlay.Contains(kelly) || Minions.Contains(kelly) ||
                                   scheme.Attachments.Contains(kelly);
                if (!kellyInPlay)
                {
                    W6CheckKelly();
                    if (GameEnded) return;
                }
                else if (!Minions.Contains(kelly))
                {
                    // 옛 구역(음모 부착물·다른 플레이어 영역 등) 잔재를 걷어내고 조종을 넘긴다.
                    RemoveCardFromAllZones(kelly);
                    kelly.Zone = Zone.Play;
                    kelly.Owner = fp;
                    fp.Play.Add(kelly);
                    Say($"{fp.Label}: 로버트 켈리를 조종합니다. (동료 수 제한 제외)");
                }
            }
            // 이 카드를 뒤집어 메인 음모 옆에 '의원 보호' 환경으로 놓는다.
            SideSchemes.Remove(scheme);
            Play.Remove(scheme);
            scheme.Zone = Zone.EncounterDiscard;
            if (!EncounterDiscard.Contains(scheme)) EncounterDiscard.Add(scheme);
            Card protect = NewCard("32065b");
            protect.Zone = Zone.Play;
            protect.Owner = fp;
            fp.Play.Add(protect);
            W6ProtectSenatorCard = protect;
            Say("'의원 찾기' → '의원 보호' 환경 카드를 메인 음모 옆에 놓습니다.");
            ApproveAdvanceToSenator();
            Ui.Refresh();
        }

        /// <summary>메인 음모 2A(부상당한 의원)로 진행 — 공개될 때 각 플레이어에게 뒷면 조우 1장.</summary>
        private void ApproveAdvanceToSenator()
        {
            if (MainStageIndex != 0 || MainStages.Count < 2) return;
            MainStageIndex = 1;
            Card senatorPrevious = MainScheme;
            MainScheme = NewCard(MainStages[1].Code);
            MainScheme.Zone = Zone.Play;
            DiscardAttachmentsOnMainSchemeAdvance(senatorPrevious, MainScheme);
            Threat = 0;
            Say("메인 음모 2A: '부상당한 의원'으로 진행합니다.");
            Ui.ShowSchemeAdvance(MainScheme, "음모 진행!");
            foreach (PlayerState p in PlayersInPlayerOrder())
            {
                if (p.Defeated) continue;
                // 웨이브6 검수 B — 뒷면 조우 카드 지급이다(즉시 공개 아님).
                Wave3GiveFacedownEncounter(p, "부상당한 의원 (2A)");
                if (GameEnded) return;
            }
            Ui.Refresh();
        }

        /// <summary>의원 보호(32065b) 반응 — 세이버투스의 공격을 방어한 뒤 자원 2 → 히어로 준비.</summary>
        public void W6OfferProtectTheSenator()
        {
            if (GameEnded || !IsSabretoothScenario || Form != Form.Hero) return;
            // 웨이브6 검수 B — 의원 보호는 소진 비용이 없다(자원 2개만). 환경 카드는 참조로 찾는다.
            Card env = W6ProtectSenatorCard;
            if (env == null || !AllPlay.Contains(env)) return;
            Card kelly = W6RobertKelly;
            if (kelly == null || kelly.Owner == null || kelly.Owner != Active) return;
            if (Identity == null || !Identity.Exhausted) return;
            var p = new ChoicePrompt
            {
                Title = env.Name,
                Message = "세이버투스의 공격을 방어했습니다. 자원 2개를 소비해 히어로를 준비시킬까요?",
                PreviewCode = "32065b",
                CancelLabel = "넘어간다"
            };
            p.Add("자원 2개를 소비한다");
            if (Choose(p) != 0) return;
            if (!W6PayAny(2, env.Name)) return;
            TryReady(Identity, env.Name);
            Say("의원 보호: 자원 2개를 소비해 히어로를 준비시킵니다.");
            Ui.Refresh();
        }

        // ─────────────────────────────────────────── 2. 프로젝트 와이드어웨이크

        public Card W6OperationZeroTolerance { get; private set; }
        public Card W6Jubilee { get; private set; }
        public List<string> W6CaptiveCodes { get; } = new List<string> { "32089", "32090", "32091", "32092" };
        /// <summary>이번 판에 플레이에 들어온 [[포로]] 동료 코드(캠페인 기록용).</summary>
        public List<string> W6CaptivesEntered { get; } = new List<string>();

        private void W6SetupWideawake()
        {
            W6CaptivesEntered.Clear();
            // [[포로]] 동료 4명과 쥬빌리를 따로 놓는다.
            foreach (string code in W6CaptiveCodes)
            {
                Card c = TakeFromEncounter(code);
                if (c == null) c = NewCard(code);
                c.Zone = Zone.SetAside;
                if (!SetAside.Contains(c)) SetAside.Add(c);
            }
            Card jub = TakeFromEncounter("32088b");
            if (jub == null) jub = NewCard("32088b");
            jub.Zone = Zone.SetAside;
            if (!SetAside.Contains(jub)) SetAside.Add(jub);
            W6Jubilee = jub;
            // '무관용 작전'과 '쇼핑몰의 뮤턴트들'을 공개한다.
            Card ozt = TakeFromEncounter("32104");
            if (ozt == null) ozt = NewCard("32104");
            PutSideScheme(ozt, "셋업");
            W6OperationZeroTolerance = ozt;
            Card mall = TakeFromEncounter("32088a");
            if (mall == null) mall = NewCard("32088a");
            PutSideScheme(mall, "셋업");
            // 결정 사안 7 — 난이도 권고 자동 적용: 무관용 작전 아래 뒷면 카드 표준 1장·전문가 2장.
            // 조우 덱 맨 위 카드를 뒷면으로 음모 아래에 놓는다(카운터 = 아래 카드 수).
            int facedown = Setup != null && Setup.Difficulty == Difficulty.Expert ? 2 : 1;
            for (int i = 0; i < facedown && EncounterDeck.Count > 0; i++)
            {
                Card under = EncounterDeck[0];
                EncounterDeck.RemoveAt(0);
                under.Zone = Zone.SetAside;
                under.FaceDown = true;
                if (!SetAside.Contains(under)) SetAside.Add(under);
                ozt.Counters += 1;
            }
            Say($"셋업: '무관용 작전'과 '쇼핑몰의 뮤턴트들' 부가 음모를 공개하고, 무관용 작전 아래에 뒷면 카드 {ozt.Counters}장을 놓습니다.");
            // 웨이브6 검수 B — 센티넬 I(32084) 공개될 때(납치 프로토콜 탐색)는 표준 난이도에서도 일어난다.
            // 전문가에서는 셋업 공개 훅이 이미 돌리므로 여기서 또 하지 않는다.
            if ((Setup == null || Setup.Difficulty != Difficulty.Expert) && Villain != null) OnVillainRevealed(Villain);
            Ui.Animate(AnimKind.BigBanner, null, "센티넬의 밤!");
            Ui.Sound(SoundKind.Bad);
        }

        /// <summary>무관용 작전이 영속인가 — 메인 음모 1B(32087b)가 플레이에 있으면 영속.</summary>
        public bool W6OztPermanent =>
            W6OperationZeroTolerance != null && MainScheme != null && MainScheme.Def.Code == "32087b" && !IsTextBlanked(MainScheme);

        /// <summary>구간31 P3 — 인쇄 영속 + 무관용 작전의 동적 영속(32087b)을 한 판정으로.</summary>
        public bool W6IsPermanentCard(Card c) =>
            c != null && c.Def != null && (c.Def.Permanent || (c == W6OperationZeroTolerance && W6OztPermanent));

        /// <summary>무관용 작전 아래에 카드가 X장 쌓였으면 패배. X = 플레이어 수 + 3.</summary>
        public void W6CheckOperationZeroTolerance()
        {
            if (GameEnded || !IsWideawakeScenario) return;
            Card ozt = W6OperationZeroTolerance;
            if (ozt == null || !SideSchemes.Contains(ozt)) return;
            int limit = PlayerCount + 3;
            if (ozt.Counters >= limit)
                Lose($"'무관용 작전' 아래에 뒷면 카드가 {ozt.Counters}장 쌓였습니다. (기준 {limit}장)");
        }

        /// <summary>적의 공격으로 동료가 격파되었을 때 — 그 동료를 무관용 작전 아래에 뒷면으로 놓는다.</summary>
        public bool W6AllyDefeatedByEnemy(Card ally)
        {
            if (GameEnded || !IsWideawakeScenario || ally == null) return false;
            Card ozt = W6OperationZeroTolerance;
            if (ozt == null || !SideSchemes.Contains(ozt)) return false;
            // 웨이브6 검수 B — 카운터만 올리지 않고 그 동료 카드를 뒷면으로 음모 아래에 놓는다(재사용 불가).
            foreach (PlayerState pp in Players) pp.Play.Remove(ally);
            foreach (Card a in ally.Attachments.ToList()) DiscardFromPlay(a);
            ResetCard(ally);
            ally.Zone = Zone.SetAside;
            ally.FaceDown = true;
            if (!SetAside.Contains(ally)) SetAside.Add(ally);
            ozt.Counters += 1;
            Say($"무관용 작전: 격파된 {Josa.Eul(ally.Name)} 뒷면으로 이 음모 아래에 놓습니다. ({ozt.Counters}/{PlayerCount + 3})");
            W6CheckOperationZeroTolerance();
            Ui.Refresh();
            return true;
        }

        /// <summary>센티넬의 밤 1B 강제 반응 — 위협이 5[per_hero] 이상이면 첫 카드 1장 + 위협 제거.</summary>
        public void W6AfterThreatPlacedOnMain(int amount, string source)
        {
            if (GameEnded || !IsWideawakeScenario) return;
            if (MainScheme == null || MainScheme.Def.Code != "32087b") return;
            if (W6OperationZeroTolerance == null || !SideSchemes.Contains(W6OperationZeroTolerance)) return;
            int per = 5 * PlayerCount;
            if (Threat < per) return;
            // 웨이브6 검수 B — 활성 플레이어가 아니라 선 플레이어의 덱 맨 위 카드다.
            PlayerState fpDeck = W6FirstPlayer;
            if (fpDeck.Deck.Count == 0) { using (As(fpDeck)) RefillPlayerDeckIfEmpty(); }
            if (fpDeck.Deck.Count > 0)
            {
                Card top = fpDeck.Deck[0];
                fpDeck.Deck.RemoveAt(0);
                top.Zone = Zone.SetAside;
                top.FaceDown = true;
                W6OperationZeroTolerance.Counters += 1;
                Say($"센티넬의 밤: 선 플레이어의 덱 맨 위 카드를 뒷면으로 '무관용 작전' 아래에 놓습니다. ({W6OperationZeroTolerance.Counters}/{PlayerCount + 3})");
            }
            Threat = Math.Max(0, Threat - per);
            Say($"센티넬의 밤: 이 음모에서 위협 {per}을 제거합니다. (남은 {Threat}/{MainSchemeMax})");
            W6CheckOperationZeroTolerance();
            Ui.Refresh();
        }

        /// <summary>'쇼핑몰의 뮤턴트들' 격파 — 센티넬 하수인 공개 + 쥬빌리 투입.</summary>
        public void W6MutantsAtTheMallDefeated(Card scheme)
        {
            if (GameEnded || scheme == null) return;
            PlayerState fp = Players[Math.Max(0, Math.Min(Players.Count - 1, FirstPlayerIndex))];
            // 웨이브6 검수 B — 조우 덱·버린 더미에서 센티넬 하수인을 찾아 공개한다(버리다 찾기가 아님).
            var pool = EncounterDeck.Concat(EncounterDiscard)
                .Where(c => c.Def != null && c.Def.Kind == CardType.Minion && HasTrait(c, "Sentinel"))
                .GroupBy(c => c.Def.Code).Select(g => g.First()).ToList();
            Card sentinel = null;
            if (pool.Count == 1) sentinel = pool[0];
            else if (pool.Count > 1)
            {
                var prompt = new ChoicePrompt { Title = "쇼핑몰의 뮤턴트들", Message = "공개할 센티넬 하수인을 고르세요.", PreviewCode = "32088a" };
                foreach (Card c in pool) { prompt.Add($"{c.Name} (공격 {c.Def.Atk} · 암약 {c.Def.Sch} · 체력 {c.Def.Hp})"); prompt.Options[prompt.Options.Count - 1].CardCode = c.Def != null ? c.Def.Code : null; }
                int idx = Choose(prompt);
                sentinel = pool[Math.Max(0, Math.Min(idx, pool.Count - 1))];
            }
            if (sentinel != null)
            {
                EncounterDeck.Remove(sentinel);
                EncounterDiscard.Remove(sentinel);
            }
            Shuffle(EncounterDeck);   // 탐색 뒤 조우 덱 섞기(RRG p.39)
            if (sentinel != null && !GameEnded)
            {
                RevealDealtEncounterCard(sentinel, "쇼핑몰의 뮤턴트들", fp);
            }
            else if (sentinel == null) Say("쇼핑몰의 뮤턴트들: 조우 덱·버린 더미에 센티넬 하수인이 없습니다.");
            if (GameEnded) return;
            Card jub = W6Jubilee ?? SetAside.FirstOrDefault(c => c.Def.Code == "32088b");
            if (jub != null)
            {
                SetAside.Remove(jub);
                foreach (PlayerState pp in Players)
                foreach (Card other in pp.Play.Where(c => c.Def.Code == "32088b").ToList())
                {
                    pp.Play.Remove(other);
                    other.Zone = Zone.EncounterDiscard;
                    if (!EncounterDiscard.Contains(other)) EncounterDiscard.Add(other);
                }
                jub.Zone = Zone.Play;
                jub.FaceDown = false;
                jub.Owner = fp;
                fp.Play.Add(jub);
                W6Jubilee = jub;
                Say($"{fp.Label}: 쥬빌리를 플레이에 놓습니다. (동료 수 제한 제외 · 승리 -1)");
            }
            Ui.Refresh();
        }

        // ─────────────────────────────────────────── 3. 마스터 몰드

        /// <summary>이번 활성화에 부스트 카드를 주지 않는다(마스터 몰드 강제 난입).</summary>
        public bool W6SkipBoostThisActivation { get; private set; }

        private void W6SetupMasterMold()
        {
            W6SkipBoostThisActivation = false;
            // 웨이브6 검수 B — 셋업(32112a)은 캠페인 여부와 무관하게 매그니토를 선 플레이어 조종으로 놓는다.
            {
                PlayerState fp = Players[Math.Max(0, Math.Min(Players.Count - 1, FirstPlayerIndex))];
                Card mag = NewCard("32172b");
                mag.Zone = Zone.Play;
                mag.Owner = fp;
                fp.Play.Add(mag);
                Say($"{fp.Label}: 매그니토 동료를 셋업으로 플레이에 놓습니다. (동료 수 제한 제외)");
            }
            // 메인 음모 1B 공개: 각 플레이어가 센티넬 하수인이 버려질 때까지 버리고 교전.
            foreach (PlayerState p in PlayersInPlayerOrder())
            {
                if (p.Defeated) continue;
                Card m = W6DiscardUntilTrait("Sentinel", p, "센티넬 공장 (1B)");
                if (m != null && !GameEnded) using (As(p)) PutMinion(m, false);   // v3.15.8 — put into play
                if (GameEnded) return;
            }
            Ui.Animate(AnimKind.BigBanner, null, "마스터 몰드!");
            Ui.Sound(SoundKind.Bad);
        }

        /// <summary>마스터 몰드가 암약하려 할 때 — 센티넬 하수인을 소환하고 이번 암약의 부스트를 없앤다.</summary>
        public void W6BeforeVillainScheme()
        {
            if (GameEnded || !IsMasterMoldScenario || Villain == null) return;
            string code = Villain.Def.Code;
            if (code != "32109" && code != "32110" && code != "32111") return;
            Card m = W6DiscardUntilTrait("Sentinel", Active, "마스터 몰드");
            if (m != null && !GameEnded) PutMinion(m, false);   // v3.15.8 — put into play
            if (GameEnded) return;
            W6SkipBoostThisActivation = true;
            Say("마스터 몰드: 이번 활성화에는 부스트 카드를 주지 않습니다.");
            Ui.Refresh();
        }

        /// <summary>메인 음모가 센티넬에게 경호를 준다(1B·2B).</summary>
        public bool W6SentinelGuardAura =>
            IsMasterMoldScenario && MainScheme != null && !IsTextBlanked(MainScheme) &&
            (MainScheme.Def.Code == "32112b" || MainScheme.Def.Code == "32113b");

        // ─────────────────────────────────────────── 4. 맨션 어택

        public List<string> W6MansionOrder { get; } = new List<string>();
        public List<string> W6MansionMains { get; } = new List<string>();
        public int W6MansionDefeated { get; private set; }
        /// <summary>결정 사안 5 — 스커미시 1명·표준 2명·전문가 3명·히로익 4명.</summary>
        public int W6MansionVictoryTarget =>
            DifficultyRules.VillainTarget(Setup != null ? Setup.Difficulty : Difficulty.Normal);

        private void W6SetupMansion()
        {
            W6MansionOrder.Clear();
            W6MansionMains.Clear();
            W6MansionDefeated = 0;
            Card school = TakeFromEncounter("32130");
            if (school == null) school = NewCard("32130");
            PutEnvironment(school);
            // 빌런 4명을 보지 않고 섞는다.
            var pool = new List<string>(Scenario.Villains(Setup.Difficulty));
            ShuffleCodes(pool);
            // 무작위 첫 빌런이 플레이에 있고, 나머지가 빌런 덱이 된다.
            W6MansionOrder.AddRange(pool);
            string firstVillain = W6MansionOrder[0];
            W6MansionOrder.RemoveAt(0);
            if (Villain != null)
            {
                Play.Remove(Villain);
                Villain = null;
            }
            Card v0 = NewCard(firstVillain);
            v0.Zone = Zone.Play;
            v0.MaxHp = v0.Def.Hp * PlayerCount;
            if (v0.Def.ToughOnEntry) v0.Status |= Status.Tough;
            Villain = v0;
            VillainStage = 0;
            Say($"첫 빌런: {v0.Name} (HP {v0.MaxHp})");
            // 메인 음모 2A/B 4종을 섞어 1B 아래에 쌓는다.
            var mains = new List<string> { "32126b", "32127b", "32128b", "32129b" };
            ShuffleCodes(mains);
            W6MansionMains.AddRange(mains);
            // 1B '형제단의 습격!' — 공개될 때: 각 플레이어 뒷면 조우 1장, 다음 음모로 진행, 승리 영역.
            Say("셋업: '형제단의 습격!' — 각 플레이어에게 뒷면 조우 카드를 1장씩 줍니다.");
            foreach (PlayerState p in PlayersInPlayerOrder())
            {
                if (p.Defeated) continue;
                W6DealFacedownEncounter(p, "형제단의 습격! (1B)");   // 웨이브6 검수 C — 뒷면 지급
                if (GameEnded) return;
            }
            Card first = MainScheme;
            if (first != null)
            {
                Play.Remove(first);
                first.Zone = Zone.Victory;
                VictoryDisplay.Add(first);
            }
            W6MansionAdvanceMain("형제단의 습격! (1B)");
            if (GameEnded) return;
            // 시나리오 구성 전수조사 구간7 — 빌런 덱은 보지 않고 섞는다(32125a Setup).
            // 남은 빌런 순서를 로그에 적으면 다음 빌런을 미리 알 수 있어 적지 않는다.
            Ui.Animate(AnimKind.BigBanner, null, "맨션 어택!");
            Ui.Sound(SoundKind.Bad);
            Ui.Refresh();
        }

        private void ShuffleCodes(List<string> list)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = Rng.Next(i + 1);
                string t = list[i]; list[i] = list[j]; list[j] = t;
            }
        }

        /// <summary>맨션 어택 메인 음모 진행 — 승리 영역에 쌓고 다음 2B를 공개한다.</summary>
        public void W6MansionAdvanceMain(string source)
        {
            if (GameEnded) return;
            if (W6MansionMains.Count == 0)
            {
                Lose("메인 음모 덱이 비었습니다.");
                return;
            }
            string next = W6MansionMains[0];
            W6MansionMains.RemoveAt(0);
            Card mansionPrevious = MainScheme;
            MainScheme = NewCard(next);
            MainScheme.Zone = Zone.Play;
            DiscardAttachmentsOnMainSchemeAdvance(mansionPrevious, MainScheme);
            MainStages.Clear();
            MainStages.Add(new MainStageInfo { Code = next, Threat = 7, Esc = 1, Lose = false });
            MainStageIndex = 0;
            Threat = MainScheme.Def.BaseThreat * PlayerCount;
            Say($"메인 음모 진행: '{MainScheme.Name}' (임계치 {MainSchemeMax})" + (string.IsNullOrEmpty(source) ? "" : $" ({source})"));
            Ui.ShowSchemeAdvance(MainScheme, "음모 진행!");
            W6MansionApplySchemeAura();
            Ui.Refresh();
        }

        /// <summary>2B 완료 — 승리 영역에 넣고 다음 음모. 승리 영역의 메인 음모 3장이면 패배.</summary>
        public void W6MansionMainCompleted(string code)
        {
            if (GameEnded) return;
            Say($"{MainScheme.Name} 완료 — 승리 영역에 넣습니다.");
            Play.Remove(MainScheme);
            MainScheme.Zone = Zone.Victory;
            VictoryDisplay.Add(MainScheme);
            int mains = VictoryDisplay.Count(c => c.Def != null && c.Def.Kind == CardType.MainScheme);
            if (mains >= 3)
            {
                Lose("승리 영역에 메인 음모가 3장 있습니다.");
                return;
            }
            W6MansionAdvanceMain(code);
            // 구간31 A1 — 아트리움(32126b) 침착 오라가 사라지면 대기 상태 카드 1장을 즉시 상태로 전환한다.
            if (code == "32126b") MtsSyncSteadyAfterLoss();
        }

        /// <summary>2B 인쇄 능력(침착·보복 1·동료/하수인 강인함·공격 +1)을 지금 적용한다.</summary>
        private void W6MansionApplySchemeAura()
        {
            if (MainScheme == null) return;
            string code = MainScheme.Def.Code;
            if (code == "32128b" && !IsTextBlanked(MainScheme))
            {
                // 웨이브6 검수 C — 각 동료(모든 플레이어)에게 강인함을 준다.
                foreach (Card a in AllPlay.Where(c => c.Def.Kind == CardType.Ally).ToList())
                    if (!a.Tough && a.Damage < a.MaxHp) AddStatus(a, Status.Tough, "강인함");
                foreach (Card m in Minions.ToList())
                    if (!m.Tough && m.Damage < m.MaxHp) AddStatus(m, Status.Tough, "강인함");
            }
        }

        /// <summary>맨션 어택 빌런 격파 — 승리 영역에 넣고 '학교를 지켜라'.</summary>
        public bool W6MansionVillainDefeated()
        {
            if (GameEnded || !IsMansionScenario || Villain == null) return false;
            Card old = Villain;
            string oldName = old.Def.Ko;
            // 웨이브6 검수 C — 격파된 빌런의 장착물·뒷면 부스트 카드는 버린다(다음 빌런에게 승계하지 않는다).
            foreach (Card a in old.Attachments.ToList())
            {
                old.Attachments.Remove(a);
                a.Host = null;
                ToEncounterDiscard(a);
            }
            foreach (Card b in old.FacedownBoosts.ToList()) ToEncounterDiscard(b);
            old.FacedownBoosts.Clear();
            Play.Remove(old);
            old.Zone = Zone.Victory;
            VictoryDisplay.Add(old);
            W6MansionDefeated++;
            Say($"{Josa.Eul(oldName)} 격파해 승리 영역에 넣습니다. ({W6MansionDefeated}/{W6MansionVictoryTarget})");
            // 학교를 지켜라 — 승리 영역의 빌런이 목표 수만큼이면 승리.
            int villains = VictoryDisplay.Count(c => c.Def != null && c.Def.Kind == CardType.Villain);
            if (villains >= W6MansionVictoryTarget)
            {
                Win($"빌런 {villains}명을 격파해 학교를 지켰습니다!");
                return true;
            }
            // 아니면 각 플레이어에게 조우 카드 1장, 다음 빌런 공개.
            foreach (PlayerState p in PlayersInPlayerOrder())
            {
                if (p.Defeated) continue;
                W6DealFacedownEncounter(p, "학교를 지켜라");   // 웨이브6 검수 C — 뒷면 지급
                if (GameEnded) return true;
            }
            if (W6MansionOrder.Count == 0)
            {
                Win("빌런 덱이 비었습니다 — 학교를 지켰습니다!");
                return true;
            }
            string next = W6MansionOrder[0];
            W6MansionOrder.RemoveAt(0);
            Card v = NewCard(next);
            v.Zone = Zone.Play;
            v.MaxHp = v.Def.Hp * PlayerCount;
            if (v.Def.ToughOnEntry) v.Status |= Status.Tough;
            Villain = v;
            VillainStage = 0;
            Say($"다음 빌런 공개: {v.Name} (HP {v.MaxHp})");
            Ui.Animate(AnimKind.BigBanner, null, v.Def.Ko + "!");
            Ui.ShowPhaseChange(v, new List<string>(), "다음 빌런!");
            // 같은 이름의 하수인이 교전 중이면 버리고, 새 빌런이 그 플레이어에게 활성화한다.
            Card twin = Minions.FirstOrDefault(m => m.Def != null && m.Def.Ko == v.Def.Ko);
            if (twin != null)
            {
                PlayerState owner = twin.EngagedWith ?? Active;
                Say($"{twin.Name} 하수인이 교전 중입니다 — 버리고 {Josa.Iga(v.Name)} 그 플레이어에게 활성화합니다.");
                if (!W65PsionicShieldSave(twin))   // 항목10 — 버림 대신 치료(활성화는 진행)
                {
                Minions.Remove(twin);
                foreach (Card a in twin.Attachments.ToList())
                {
                    twin.Attachments.Remove(a);
                    a.Host = null;
                    ToEncounterDiscard(a);
                }
                ResetCard(twin);
                twin.Zone = Zone.EncounterDiscard;
                if (!EncounterDiscard.Contains(twin)) EncounterDiscard.Add(twin);
                }
                using (As(owner)) VillainActivation();
            }
            Ui.Refresh();
            return true;
        }

        /// <summary>맨션 어택 2B의 "각 캐릭터" 보정.</summary>
        public bool W6MansionSteadyAura => IsMansionScenario && MainScheme != null && MainScheme.Def.Code == "32126b" && !IsTextBlanked(MainScheme);
        public bool W6MansionRetaliateAura => IsMansionScenario && MainScheme != null && MainScheme.Def.Code == "32127b" && !IsTextBlanked(MainScheme);
        public bool W6MansionAtkAura => IsMansionScenario && MainScheme != null && MainScheme.Def.Code == "32129b" && !IsTextBlanked(MainScheme);
        public int W6MansionAtkBonus(Card c) => W6MansionAtkAura && c != null ? 1 : 0;

        // ─────────────────────────────────────────── 5. 매그니토

        public bool W6CampaignActive => Scenario != null && Scenario.CampaignKey == "mut_gen" && Progress != null;
        public Card W6BoardingParty { get; private set; }

        private void W6SetupMagneto()
        {
            // 궤도 붕괴는 따로 놓고, 승선조를 공개한다.
            Card orbital = TakeFromEncounter("32145a");
            if (orbital == null) orbital = NewCard("32145a");
            orbital.Zone = Zone.SetAside;
            if (!SetAside.Contains(orbital)) SetAside.Add(orbital);
            Card board = TakeFromEncounter("32144a");
            if (board == null) board = NewCard("32144a");
            PutSideScheme(board, "셋업", false);   // v3.15.8 — 셋업: 놓기
            W6BoardingParty = board;
            Say("셋업: '승선조' 부가 음모를 공개하고 '궤도 붕괴'는 따로 놓습니다.");
            Ui.Animate(AnimKind.BigBanner, null, "매그니토!");
            Ui.Sound(SoundKind.Bad);
        }

        /// <summary>매그니토가 받는 누적 피해가 플레이 중인 부가 음모로 제한된다(6/12/18 × 인원).</summary>
        public int W6MagnetoDamageCap()
        {
            if (!IsMagnetoScenario) return int.MaxValue;
            // 구간32 A2 — 상한 부가 음모 본문이 무효면 상한도 없다.
            Card capSide;
            if ((capSide = W6FindSide("32145a")) != null && !IsTextBlanked(capSide)) return 18 * PlayerCount;
            if ((capSide = W6FindSide("32144b")) != null && !IsTextBlanked(capSide)) return 12 * PlayerCount;
            if ((capSide = W6FindSide("32144a")) != null && !IsTextBlanked(capSide)) return 6 * PlayerCount;
            return int.MaxValue;
        }

        private bool _w6MagnetBurstResolving;

        /// <summary>메인 음모에 자석 카운터를 놓고, 3개 이상이면 [[자성]] 카드를 공개한다.</summary>
        public void W6PlaceMagnetCounter(int count, string source)
        {
            if (GameEnded || !IsMagnetoScenario || MainScheme == null) return;
            for (int i = 0; i < count; i++)
            {
                MainScheme.Counters += 1;
                Say($"자석 카운터 1개 → {MainScheme.Name} (총 {MainScheme.Counters})" + (string.IsNullOrEmpty(source) ? "" : $" ({source})"));
            }
            // 웨이브6 확인 필요 3 — 공개 해결 뒤에도 3개 이상 남아 있으면 다시 해결한다.
            //   공개 중 자석 카운터가 또 놓이면 중첩 해결하지 않고 바깥 반복에서 이어서 처리한다.
            if (_w6MagnetBurstResolving) { Ui.Refresh(); return; }
            try
            {
                _w6MagnetBurstResolving = true;
                while (!GameEnded && MainScheme != null && MainScheme.Counters >= 3) W6MagnetBurst();
            }
            finally { _w6MagnetBurstResolving = false; }
            Ui.Refresh();
        }

        /// <summary>자석 카운터 3개 — [[자성]] 카드가 버려질 때까지 버리고 공개한 뒤 3개 제거.</summary>
        private void W6MagnetBurst()
        {
            if (GameEnded || MainScheme == null) return;
            Card scheme = MainScheme;
            Card found = null;
            int guard = 0;
            while (guard++ < 40 && EncounterDeck.Count > 0)
            {
                Card c = TopEncounter();
                if (c == null) break;
                if (HasTrait(c, "Magnetic"))
                {
                    found = c;
                    break;
                }
                ToEncounterDiscard(c);
                Say($"자석 폭주: {Josa.Eul(c.Name)} 버립니다.");
            }
            if (found != null)
            {
                Say($"자석 폭주: [[자성]] 카드 {Josa.QEul(found.Name)} 공개합니다.");
                // v3.15.18 — 공개 유사 경로(F, RRG v1.8 p.38 REVEAL): 카드 본문이 "공개"라
                //   직접 ResolveEncounter()로 여는 공개에도 스코프를 열어, 이 공개의 반응이
                //   공개 1~4단계가 끝날 때까지 대기하게 한다. 이미 공개 중이면 중첩돼
                //   바깥 공개가 끝날 때 함께 플러시된다.
                BeginRevealScope();
                try { ResolveEncounter(found); }
                finally { EndRevealScope(); }
                if (GameEnded) return;
            }
            else
            {
                Say("자석 폭주: [[자성]] 카드를 찾지 못했습니다.");
                // 구간32 A1 — 버리는 도중 조우 덱이 비면 그 자리에서 끝나고
                //   버린 더미 재섞기+가속 토큰을 처리한다(RRG ENCOUNTER DECK).
                if (EncounterDeck.Count == 0) ResetEncounterDeckIfEmpty();
            }
            scheme.Counters = Math.Max(0, scheme.Counters - 3);
            Say($"자석 카운터 3개를 제거합니다. (남은 {scheme.Counters})");
            Ui.Refresh();
        }

        /// <summary>'승선조' 격파 — '마스터 몰드 파괴'로 뒤집는다.</summary>
        public void W6BoardingPartyDefeated(Card scheme)
        {
            if (GameEnded || scheme == null) return;
            if (EncounterDiscard.Contains(scheme)) return;   // 봇 검수(2026-12-15) — 이미 격파 처리된 음모 재실행 방지
            SideSchemes.Remove(scheme);
            Play.Remove(scheme);
            scheme.Zone = Zone.EncounterDiscard;
            if (!EncounterDiscard.Contains(scheme)) EncounterDiscard.Add(scheme);
            Card next = NewCard("32144b");
            next.Zone = Zone.Play;
            next.Threat = next.Def.BaseThreat * PlayerCount;
            SideSchemes.Add(next);
            Say($"승선조 → '마스터 몰드 파괴' 공개 (위협 {next.Threat}). 매그니토 누적 피해 상한 {12 * PlayerCount}.");
            Ui.Animate(AnimKind.Banner, null, "마스터 몰드 파괴!");
            Ui.Refresh();
        }

        /// <summary>'마스터 몰드 파괴' 격파 — 승리 영역에 넣고 '궤도 붕괴'를 공개한다.</summary>
        public void W6SabotageDefeated(Card scheme)
        {
            if (GameEnded || scheme == null) return;
            if (VictoryDisplay.Contains(scheme)) return;   // 봇 검수(2026-12-15) — 승리 영역 중복·궤도 붕괴 복제 방지
            SideSchemes.Remove(scheme);
            Play.Remove(scheme);
            scheme.Zone = Zone.Victory;
            VictoryDisplay.Add(scheme);
            Card orbital = SetAside.FirstOrDefault(c => c.Def.Code == "32145a") ?? NewCard("32145a");
            SetAside.Remove(orbital);
            orbital.Zone = Zone.Play;
            orbital.Threat = orbital.Def.BaseThreat * PlayerCount;
            SideSchemes.Add(orbital);
            Say($"마스터 몰드 파괴 → '궤도 붕괴' 공개 (위협 {orbital.Threat}). 매그니토 누적 피해 상한 {18 * PlayerCount}.");
            Ui.Animate(AnimKind.Banner, null, "궤도 붕괴!");
            Ui.Refresh();
        }

        /// <summary>'궤도 붕괴' 격파 — '육체적 한계'를 매그니토에게 영속으로 붙인다.</summary>
        public void W6OrbitalDecayDefeated(Card scheme)
        {
            if (GameEnded || scheme == null) return;
            if (EncounterDiscard.Contains(scheme)) return;   // 봇 검수(2026-12-15) — 이미 격파 처리된 음모 재실행 방지
            SideSchemes.Remove(scheme);
            Play.Remove(scheme);
            scheme.Zone = Zone.EncounterDiscard;
            if (!EncounterDiscard.Contains(scheme)) EncounterDiscard.Add(scheme);
            Card strain = NewCard("32145b");
            strain.Zone = Zone.Play;
            strain.Host = Villain;
            if (Villain != null && !Villain.Attachments.Contains(strain)) Villain.Attachments.Add(strain);
            Say("궤도 붕괴 → '육체적 한계'를 매그니토에게 영속으로 붙입니다. 매그니토는 침착을 잃습니다.");
            Ui.Animate(AnimKind.Banner, null, "육체적 한계!");
            Ui.Refresh();
        }

        public bool W6MagnetoLosesSteady =>
            IsMagnetoScenario && Villain != null && Villain.Attachments.Any(a => a.Def != null && a.Def.Code == "32145b");

        /// <summary>자기 방울 — 매그니토가 받을 피해를 대신 이곳에 놓는다.</summary>
        public bool W6MagneticBubbleAbsorb(Card target, ref int amount)
        {
            if (target == null || Villain == null || target != Villain || amount <= 0) return false;
            Card bubble = Villain.Attachments.FirstOrDefault(a => a.Def != null && a.Def.Code == "32149" && !IsTextBlanked(a));   // 구간32 A2
            if (bubble == null) return false;
            bubble.Counters += amount;
            Say($"자기 방울: 피해 {amount}점을 대신 이곳에 놓습니다. (총 {bubble.Counters})");
            amount = 0;
            if (bubble.Counters >= 8)
            {
                Villain.Attachments.Remove(bubble);
                bubble.Host = null;
                ToEncounterDiscard(bubble);
                Say("자기 방울: 피해가 8 이상이라 이 카드를 버립니다.");
            }
            return true;
        }

        // ══════════════════════════════════════════════════════ 공용 헬퍼

        /// <summary>조우 덱에서 특정 트레이트를 가진 카드가 나올 때까지 버린다.
        /// 전수 검사 — 가드 60까지 재셔플해 다시 뒤지던 것을 공용
        /// DiscardEncounterUntil(지금 덱 한 바퀴)로 교체한다.</summary>
        public Card W6DiscardUntilTrait(string trait, PlayerState p, string source)
        {
            // 웨이브6 검수 B — 센티넬은 '센티넬 하수인'이라 장착물(건틀릿 빔 등)에서 멈추지 않는다.
            Card found = DiscardEncounterUntil(
                c => HasTrait(c, trait) &&
                     (trait != "Sentinel" || (c.Def != null && c.Def.Kind == CardType.Minion)),
                source);
            if (found != null)
                Say($"{source}: [[{trait}]] 카드 {Josa.QEul(found.Name)} 찾았습니다.");
            return found;
        }

        /// <summary>센티넬 하수인이 나올 때까지 조우 덱에서 버린다.</summary>
        public Card W6DiscardUntilSentinel(PlayerState p, string source) => W6DiscardUntilTrait("Sentinel", p, source);

        /// <summary>센티넬 빌런 공개 효과가 이미 처리된 빌런 Uid(전문가 2인 셋업 중복 방지).</summary>
        public string W6SentinelRevealDoneUid { get; set; } = null;

        /// <summary>매그니토 공개 효과가 이미 처리된 빌런 Uid(전문가 2인 셋업 중복 방지, 구간32 E1).</summary>
        public string W6MagnetoRevealDoneUid { get; set; } = null;

        /// <summary>선 플레이어가 조종하는 켈리·쥬빌리의 조종권을 새 선 플레이어에게 넘긴다.</summary>
        public void W6MoveFirstPlayerAllies()
        {
            PlayerState fp = W6FirstPlayer;
            foreach (string code in new[] { "32066", "32088b", "32171b", "32172b" })   // 구간32 E4 — 메트로 경찰국·매그니토 동료도 선 플레이어 조종
            {
                Card c = AllPlay.FirstOrDefault(x => x.Def != null && x.Def.Code == code);
                if (c == null || c.Owner == fp) continue;
                if (code == "32066" && W6KellyAttached) continue;
                foreach (PlayerState pp in Players) pp.Play.Remove(c);
                c.Owner = fp;
                fp.Play.Add(c);
                Say($"선 플레이어 변경: {Josa.Iga(fp.Label)} {Josa.Eul(c.Name)} 조종합니다.");
            }
            Ui.Refresh();
        }

        /// <summary>아무 종류의 자원 N개를 실제로 지불한다(카드 없이 손패 자원으로).</summary>
        public bool W6PayAny(int cost, string title) => W6PayMix(cost, null, title);

        /// <summary>지정 종류 자원까지 포함해 실제로 지불한다. mix 예: "e"=에너지 1개.</summary>
        public bool W6PayMix(int cost, string mix, string title)
        {
            if (TestFreePlay) return true;
            var req = new PaymentRequest
            {
                Title = title,
                Message = string.IsNullOrEmpty(mix)
                    ? $"아무 종류의 자원 {cost}개를 소비하세요."
                    : $"자원 {cost}개(지정 종류 포함)를 소비하세요.",
                Cost = cost,
                RequireMix = mix,
                CancelLabel = "취소"
            };
            req.Options.AddRange(BuildPaymentOptions(null));
            PaymentResult pay = Ui.Pay(req);
            if (pay == null || pay.Cancelled) return false;
            var defenseSnap = BeginDefensePaymentSnapshot();   // 큰 변경 — 방어 결제 복원 기록
            ApplyPayment(pay, cost);
            EndDefensePaymentSnapshot(defenseSnap);
            return true;
        }

        /// <summary>조우 덱·버린 더미에서 코드를 찾아 공개한다.</summary>
        public bool W6RevealFromEncounter(string code, string source)
        {
            Card c = TakeFromEncounter(code);
            // v3.15.18 — RRG v1.8 p.39 SEARCH: 호출처가 모두 '탐색해 공개'라 찾지 못해도 조우 덱을 섞는다.
            Shuffle(EncounterDeck);
            if (c == null) return false;
            Say($"{source}: {Josa.QEul(c.Name)} 찾아 공개합니다.");
            // v3.15.18 — 공개 유사 경로(F, RRG v1.8 p.38 REVEAL): 카드 본문이 "공개"라
            //   직접 ResolveEncounter()로 여는 공개에도 스코프를 열어, 이 공개의 반응이
            //   공개 1~4단계가 끝날 때까지 대기하게 한다. 이미 공개 중이면 중첩돼
            //   바깥 공개가 끝날 때 함께 플러시된다.
            BeginRevealScope();
            try { ResolveEncounter(c); }
            finally { EndRevealScope(); }
            return true;
        }

        /// <summary>따로 놓인 [[포로]] 동료 1장을 무작위로 꺼낸다.</summary>
        public Card W6TakeCaptive()
        {
            // 웨이브6 검수 B — 따로 놓인 포로만 대상이다. 이미 플레이 중인 포로 동료를 다시 빼앗지 않는다.
            // 구간31 E3 — 무관용 작전 아래 뒷면으로 놓인 포로는 "따로 놓인 포로"가 아니다.
            var list = SetAside.Where(c => c.Def != null && !c.FaceDown && W6CaptiveCodes.Contains(c.Def.Code)).ToList();
            if (list.Count == 0) return null;
            Card pick = list[Rng.Next(list.Count)];
            SetAside.Remove(pick);
            // 시나리오 구성 전수조사 구간6 — 캠페인 승리 지시는 "플레이에 들어온"
            // 포로 동료를 기록한다. 종료 시점에 플레이에 남아 있는지만 보면
            // 들어왔다가 격파·버려진 포로가 기록에서 빠진다.
            if (!W6CaptivesEntered.Contains(pick.Def.Code)) W6CaptivesEntered.Add(pick.Def.Code);
            return pick;
        }

        /// <summary>
        /// 동료를 어떤 플레이어의 조종으로 플레이에 놓는다(동료 수 제한 제외는 카드 본문대로).
        /// 구간53 A6 — 종전에는 놓기만 해서 동료 등장 반응(인쇄 강인함·미끄러운
        /// 지면·카드별 진입 능력·유토피아 등 공용 훅)이 전부 빠졌다. 동료 한도를
        /// 먼저 적용하고(한도에 세지 않는 동료는 판정에서 제외된다), 남아 있으면
        /// 전체 OnAllyEnter를 탄다. 플레이가 아니라 효과로 놓는 것이라
        /// AllyEnteringByPlay=false다.
        /// </summary>
        public void W6PutAllyUnder(Card ally, PlayerState p)
        {
            if (ally == null || p == null) return;
            ally.Zone = Zone.Play;
            ally.FaceDown = false;
            ally.Owner = p;
            ally.MaxHp = ally.Def.Hp;
            if (!p.Play.Contains(ally)) p.Play.Add(ally);
            Say($"{p.Label}: {Josa.QEul(ally.Name)} 플레이에 놓습니다.");
            using (As(p))
            {
                EnforceAllyLimitAfterPlay(ally);
                if (p.Play.Contains(ally) && !GameEnded)
                {
                    bool prevByPlay = AllyEnteringByPlay;
                    AllyEnteringByPlay = false;
                    try { OnAllyEnter(ally); }
                    finally { AllyEnteringByPlay = prevByPlay; }
                }
            }
            Ui.Refresh();
        }

        /// <summary>
        /// 웨이브6 검수 C — "각 플레이어에게 뒷면 조우 카드를 준다"(32125b·32130·32139·32140)는
        /// 즉시 공개가 아니라 뒷면으로 지급해 빌런 단계 조우 단계에서 공개한다.
        /// </summary>
        public void W6DealFacedownEncounter(PlayerState p, string reason)
        {
            if (p == null || p.Defeated || GameEnded) return;
            if (W97OfferReconPrevent(p)) return;   // 구간52 A2
            Card c = TopEncounter();
            if (c == null) { NoticeNoEncounterDeck(); return; }
            c.Zone = Zone.SetAside;
            c.FaceDown = true;
            p.FacedownEncounters.Add(c);
            Say($"{p.Label}: 뒷면 조우 카드 1장 ({reason})");
        }

        /// <summary>첫 플레이어.</summary>
        public PlayerState W6FirstPlayer =>
            Players[Math.Max(0, Math.Min(Players.Count - 1, FirstPlayerIndex))];

        /// <summary>메인 음모가 다음 단계로 공개될 때의 효과(매그니토 2A·3A · 마스터 몰드 2A).</summary>
        public void W6OnMainSchemeAdvance(Card scheme)
        {
            if (GameEnded || scheme == null || !IsW6Box) return;
            string code = scheme.Def.Code;
            // 웨이브6 검수 C — 메인 음모 목록에는 B 코드만 있어 A 코드 판정으로는 2A·3A 공개 효과가 발동하지 않았다.
            if (code == "32142a" || code == "32142b")   // 공장 가동 (2A→2B)
            {
                W6PlaceMagnetCounter(1, "공장 가동 (2A)");
                if (GameEnded) return;
                bool sabotage = VictoryDisplay.Any(c => c.Def != null && c.Def.Code == "32144b");
                if (!sabotage)
                {
                    Say("공장 가동 (2A): '마스터 몰드 파괴'가 승리 영역에 없어 선 플레이어가 M형 센티넬을 찾아 공개합니다.");
                    using (As(W6FirstPlayer)) W6RevealFromEncounter("32146", scheme.Name);
                }
                return;
            }
            if (code == "32143a" || code == "32143b")   // 마그누스의 통치 (3A→3B)
            {
                W6PlaceMagnetCounter(2, "마그누스의 통치 (3A)");
                if (GameEnded) return;
                bool strain = Villain != null && Villain.Attachments.Any(a => a.Def != null && a.Def.Code == "32145b");
                if (!strain)
                {
                    Say("마그누스의 통치 (3A): '육체적 한계'가 없어 선 플레이어가 [[자성]] 장착 카드를 찾아 공개합니다.");
                    // 웨이브6 검수 C — 어떤 [[자성]] 장착 카드를 찾을지는 선 플레이어가 고른다(고정 순서 강제 금지).
                    var mags = EncounterDeck.Concat(EncounterDiscard)
                        .Where(c => c.Def != null && c.Def.Kind == CardType.Attachment && HasTrait(c, "Magnetic"))
                        .GroupBy(c => c.Def.Code).Select(gr => gr.First()).ToList();
                    if (mags.Count == 0) { Shuffle(EncounterDeck); Say("마그누스의 통치 (3A): 찾을 [[자성]] 장착 카드가 없습니다."); }
                    else
                    {
                        Card pick = mags.Count == 1 ? mags[0] : null;
                        using (As(W6FirstPlayer))
                        {
                            if (pick == null) pick = PickSearchCandidate("마그누스의 통치 (3A) — 찾을 [[자성]] 장착 카드", mags);
                            if (pick != null) W6RevealFromEncounter(pick.Def.Code, scheme.Name);
                            else Shuffle(EncounterDeck);
                        }
                    }
                }
                return;
            }
            if (code == "32113b")   // 마스터 몰드의 계획 (2B)
            {
                Say("마스터 몰드의 계획 (2A): 조우 버린 더미를 조우 덱에 섞고, 각 플레이어가 센티넬이 나올 때까지 버립니다.");   // 구간31 A6
                foreach (Card c in EncounterDiscard.ToList())
                {
                    EncounterDiscard.Remove(c);
                    c.Zone = Zone.EncounterDeck;
                    EncounterDeck.Add(c);
                }
                Shuffle(EncounterDeck);
                foreach (PlayerState p in PlayersInPlayerOrder())
                {
                    if (p.Defeated) continue;
                    Card m = W6DiscardUntilSentinel(p, scheme.Name);
                    if (m != null && !GameEnded) using (As(p)) PutMinion(m, false);   // v3.15.8 — put into play
                    if (GameEnded) return;
                }
            }
        }

        /// <summary>하수인이 플레이에 들어온 뒤 — 협동 · 농구장 강인함.</summary>
        public void W6AfterMinionEntered(Card minion)
        {
            if (GameEnded || minion == null) return;
            if (IsMansionScenario && MainScheme != null && MainScheme.Def.Code == "32128b" && !IsTextBlanked(MainScheme) && !minion.Tough)
                AddStatus(minion, Status.Tough, "강인함");
            if (!string.IsNullOrEmpty(minion.Def.TeamworkTrait)) W6TeamworkAfterEnter(minion);
        }
    }
}
