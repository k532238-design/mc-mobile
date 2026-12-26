using System;
using System.Collections.Generic;
using System.Linq;

namespace MarvelChampionsPC.Engine
{
    /// <summary>
    /// v3.16.14 (Wave 9-2) — 에이전트 오브 쉴드 박스 구간 (b):
    /// 블랙 위도우(50064~50079) · 바트록(50086~50097) 시나리오와
    /// 모듈러 A.I.M. 유괴(50080~50082) · A.I.M. 과학(50083~50085) · 바트록의 여단(50098~50102).
    /// 카드 효과 본체는 Wave92Cards.cs, 등록은 Cards/Handlers/Wave92Handlers.cs.
    /// 데이터는 cards.json 병합 전 조각(/tmp/wave9/frag_b.json)으로 따로 전달한다.
    /// </summary>
    public sealed partial class Game
    {
        // ────────────────────────────────────────── 식별

        public bool IsW92BlackWidowScenario =>
            Scenario != null && Scenario.Key == "black_widow_villain";

        public bool IsW92BatrocScenario =>
            Scenario != null && Scenario.Key == "batroc";

        /// <summary>지금 빌런이 블랙 위도우(50064~50066)인가.</summary>
        public bool W92VillainIsBlackWidow =>
            Villain != null && Villain.Def != null &&
            (Villain.Def.Code == "50064" || Villain.Def.Code == "50065" || Villain.Def.Code == "50066");

        /// <summary>지금 빌런이 바트록(50086a/b)인가.</summary>
        public bool W92VillainIsBatroc =>
            Villain != null && Villain.Def != null &&
            (Villain.Def.Code == "50086a" || Villain.Def.Code == "50086b");

        public bool W92Expert => Setup != null && Setup.Difficulty == Difficulty.Expert;

        private static bool W92Code(Card c, string code) =>
            c != null && c.Def != null && c.Def.Code == code;

        /// <summary>선택 반응 창 — 예/아니오. 취소하면 false.</summary>
        public bool W92Ask(string title, string message, string previewCode, string yesLabel)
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

        /// <summary>
        /// 아무 종류의 자원 N개 소비 — 결제 창으로 직접 고르게 한다.
        /// 취소하거나 부족하면 false(아무것도 내지 않는다).
        /// </summary>
        public bool W92SpendResources(int n, string title, string previewCode)
        {
            if (n <= 0) return true;
            var req = new PaymentRequest
            {
                Title = title,
                Message = $"아무 종류의 자원 {n}개를 소비하세요.",
                Cost = n,
                RequireMix = "",
                CancelLabel = "취소",
            };
            req.Options.AddRange(BuildPaymentOptions(null));
            PaymentResult pay = Ui.Pay(req);
            if (pay == null || pay.Cancelled || !PaymentMeets(req, pay))
            {
                Say($"{title}: 자원을 내지 않았습니다.");
                return false;
            }
            ApplyPayment(pay, n);
            Say($"{title}: 자원 {n}개를 소비합니다.");
            return true;
        }

        /// <summary>조우 덱·버린 더미에서 코드로 카드를 찾아 꺼낸다(찾아내기 = 덱+버린 더미).</summary>
        public Card W92FindEncounterCard(string code)
        {
            Card c = EncounterDeck.FirstOrDefault(x => W92Code(x, code));
            if (c != null) { EncounterDeck.Remove(c); return c; }
            c = EncounterDiscard.FirstOrDefault(x => W92Code(x, code));
            if (c != null) { EncounterDiscard.Remove(c); return c; }
            return null;
        }

        /// <summary>조건에 맞는 조우 카드를 덱·버린 더미에서 찾아 꺼낸다.</summary>
        public Card W92FindEncounterCard(Func<Card, bool> pred)
        {
            Card c = EncounterDeck.FirstOrDefault(x => x != null && x.Def != null && pred(x));
            if (c != null) { EncounterDeck.Remove(c); return c; }
            c = EncounterDiscard.FirstOrDefault(x => x != null && x.Def != null && pred(x));
            if (c != null) { EncounterDiscard.Remove(c); return c; }
            return null;
        }

        // ────────────────────────────────────────── 셋업

        /// <summary>따로 빼 둔 구출된 포로(50091).</summary>
        public readonly List<Card> W92SetAsideCaptives = new List<Card>();

        // 구간49 E1 — 전문가 시작 블랙 위도우 (II)의 '공개될 때' 위협 2[per_hero]는
        // 시작 위협 배치(V36PlaceMainSchemeStartThreat, 대입)가 덮어쓰므로 그 뒤로 미룬다
        // (구간39 W72DeferExpertVillainReveal과 같은 패턴·같은 셋업 순서).
        private bool _w92ExpertRevealPending;
        public void W92DeferExpertVillainReveal() { _w92ExpertRevealPending = true; }
        public void W92ResolveExpertVillainReveal()
        {
            if (!_w92ExpertRevealPending) return;
            _w92ExpertRevealPending = false;
            if (!GameEnded && Villain != null) OnVillainRevealed(Villain);
        }

        public void RunW92ScenarioSetup()
        {
            if (Scenario == null || Scenario.Pack != "aos") return;
            if (IsW92BlackWidowScenario) W92BlackWidowSetup();
            else if (IsW92BatrocScenario) W92BatrocSetup();
            Ui.Refresh();
        }

        /// <summary>
        /// 위도우의 거미줄 (1A) 셋업 — 각 플레이어는 조우 덱에서 하수인 1명을 찾아
        /// 자신과 교전한 상태로 플레이에 놓는다(섞는다). 공개가 아니라 놓기라
        /// 공개될 때·쇄도·선동은 발동하지 않는다.
        /// </summary>
        private void W92BlackWidowSetup()
        {
            foreach (PlayerState p in PlayersInPlayerOrder())
            {
                if (p == null || p.Defeated) continue;
                var minions = EncounterDeck
                    .Where(c => c != null && c.Def != null && c.Def.Kind == CardType.Minion)
                    .ToList();
                if (minions.Count == 0)
                {
                    Say("위도우의 거미줄 셋업: 조우 덱에 하수인이 없습니다.");
                    continue;
                }
                Card pick;
                using (As(p))
                {
                    // 같은 이름이 여럿이면 한 장만 후보로 보여 준다.
                    var distinct = minions.GroupBy(c => c.Def.Code).Select(g => g.First()).ToList();
                    pick = distinct.Count == 1
                        ? distinct[0]
                        : PickCharacter("위도우의 거미줄 셋업 — 교전할 하수인", distinct, true);
                }
                if (pick == null) pick = minions[0];
                EncounterDeck.Remove(pick);
                Say($"위도우의 거미줄 셋업: {Josa.Iga(p.Label)} {Josa.Wa(pick.Name)} 교전한 상태로 시작합니다.");
                using (As(p)) PutMinion(pick, false);
            }
            Shuffle(EncounterDeck);
            Say("위도우의 거미줄 셋업: 조우 덱을 섞습니다.");
        }

        /// <summary>
        /// A.I.M. 섬 대사관 잠입 (1A) 셋업 — 구출된 포로 4명을 따로 빼 두고,
        /// 경계 수준을 낮음 면으로 플레이에 놓는다. 전문가면 위협 2[per_hero].
        /// </summary>
        private void W92BatrocSetup()
        {
            // 구간49 E4 — 바트록 체력은 인당 값이 아니라 고정값이다(AoS 룰북 IN HP:
            // Batroc 8/12). 공용 셋업의 인원 배수를 되돌린다(M.O.D.O.K.과 같은 처리).
            if (Villain != null)
            {
                Villain.MaxHp = Villain.Def.Hp;
                Villain.Damage = 0;
                Say($"바트록 체력 {Villain.MaxHp} (고정)");
            }
            W92SetAsideCaptives.Clear();
            for (int i = 0; i < 4; i++)
            {
                Card captive = NewCard("50091");
                captive.Zone = Zone.SetAside;
                W92SetAsideCaptives.Add(captive);
            }
            Card alert = NewCard("50090a");
            alert.Zone = Zone.Play;
            alert.Threat = 0;
            if (!Play.Contains(alert)) Play.Add(alert);
            Say("경계 수준: 낮음 면으로 플레이에 놓습니다. 구출된 포로 4명을 따로 빼 둡니다.");
            if (W92Expert)
                W92PlaceAlertThreat(2 * PlayerCount, "A.I.M. 섬 대사관 잠입 (전문가 셋업)");
        }

        // ────────────────────────────────────────── 경계 수준(50090a/b)

        /// <summary>플레이에 있는 경계 수준 환경(없으면 null).</summary>
        public Card W92Alert => AllPlay.FirstOrDefault(c =>
            W92Code(c, "50090a") || W92Code(c, "50090b"));

        public bool W92AlertHigh
        {
            get
            {
                Card a = W92Alert;
                return a != null && a.Def.Code == "50090b" && !IsTextBlanked(a);
            }
        }

        /// <summary>경계 수준 위협 한계 — 4[per_hero].</summary>
        public int W92AlertLimit => 4 * PlayerCount;

        /// <summary>경계 수준에 위협을 놓고 한계 판정까지 한다.</summary>
        public void W92PlaceAlertThreat(int amount, string source)
        {
            Card alert = W92Alert;
            if (alert == null || amount <= 0 || GameEnded) return;
            alert.Threat += amount;
            Say($"경계 수준에 위협 {amount}개 → {alert.Threat}/{W92AlertLimit}" +
                (source != null ? $" ({source})" : ""));
            W92CheckAlert();
            Ui.Refresh();
        }

        /// <summary>경계 수준에서 위협을 제거한다.</summary>
        public void W92RemoveAlertThreat(int amount, string source)
        {
            Card alert = W92Alert;
            if (alert == null || amount <= 0) return;
            int real = Math.Min(amount, alert.Threat);
            alert.Threat -= real;
            Say($"경계 수준에서 위협 {real}개 제거 → {alert.Threat}/{W92AlertLimit}" +
                (source != null ? $" ({source})" : ""));
            Ui.Refresh();
        }

        /// <summary>
        /// 경계 수준 한계 판정 — 낮음 면에서 4[per_hero] 이상이면 위협을 모두 제거하고
        /// 높음 면으로 뒤집고, 높음 면에서 4[per_hero] 이상이면 패배한다.
        /// </summary>
        public void W92CheckAlert()
        {
            Card alert = W92Alert;
            if (alert == null || GameEnded || IsTextBlanked(alert)) return;
            if (alert.Threat < W92AlertLimit) return;
            if (alert.Def.Code == "50090a")
            {
                alert.Threat = 0;
                alert.Def = CardDatabase.Get("50090b");
                Say("경계 수준: 위협이 한계에 닿아 모든 위협을 제거하고 높음 면으로 뒤집습니다. 바트록은 음모 +1·공격 +1을 얻습니다.");
                Ui.Animate(AnimKind.Banner, null, "경계 수준 — 높음!");
            }
            else
            {
                Lose("경계 수준이 높음 면에서 한계에 닿았습니다.");
            }
            Ui.Refresh();
        }

        /// <summary>경계 수준 높음 면 — 바트록 음모/공격 +1(공용 수치 계산에서 더한다).</summary>
        public int W92AlertVillainBonus => W92VillainIsBatroc && W92AlertHigh ? 1 : 0;

        /// <summary>
        /// 경계 수준 강제 반응 — 캐릭터가 결과 피해가 아닌 이유로 격파된 뒤 위협 1개.
        /// 동료·하수인 격파 경로에서 부른다(빌런 바트록은 격파 대신 체력 리셋이라 제외).
        /// </summary>
        public void W92OnCharacterDefeated(string who)
        {
            if (W92Alert == null || GameEnded) return;
            W92PlaceAlertThreat(1, $"{who} 격파");
        }

        // ────────────────────────────────────────── 구출된 포로(50091)

        public List<Card> W92CaptivesInPlay =>
            AllPlay.Where(c => W92Code(c, "50091")).ToList();

        /// <summary>포로 구출(3B) 단계인가.</summary>
        public bool W92ExtractCaptivesActive =>
            MainScheme != null && MainScheme.Def != null &&
            MainScheme.Def.Code == "50089b" && !IsTextBlanked(MainScheme);

        /// <summary>3B에서 포로가 하나도 없으면 패배한다.</summary>
        public void W92CheckCaptives()
        {
            if (GameEnded || !W92ExtractCaptivesActive) return;
            if (W92CaptivesInPlay.Count == 0)
                Lose("플레이에 구출된 포로 동료가 없습니다.");
        }

        /// <summary>
        /// 포로 구출(3B) 강제 난입 — 적이 공격할 때 대신 구출된 포로를 공격한다.
        /// 여럿이면 플레이어가 대상 포로를 고른다(사용자 결정 2026-12-13).
        /// </summary>
        public Card W92RedirectEnemyAttack(Card attacker, Card targetedAlly)
        {
            if (GameEnded || attacker == null || !W92ExtractCaptivesActive) return targetedAlly;
            if (targetedAlly != null && W92Code(targetedAlly, "50091")) return targetedAlly;
            var captives = W92CaptivesInPlay;
            if (captives.Count == 0) return targetedAlly;
            var pool = captives;
            Card pick = pool.Count == 1
                ? pool[0]
                : PickCharacter("포로 구출 — 적이 대신 공격할 구출된 포로", pool, true);
            if (pick == null) pick = pool[0];
            Say($"포로 구출: {Josa.Iga(attacker.Name)} 대신 구출된 포로를 공격합니다.");
            return pick;
        }

        /// <summary>
        /// 바트록 ★강제 반응 — 바트록이 공격한 뒤 경계 수준에 위협 1개.
        /// AttackPlayer 말미에서 부른다(활성화·카드 효과 공격 공통).
        /// </summary>
        public void W92AfterEnemyAttack(Card attacker)
        {
            if (GameEnded || attacker == null || attacker != Villain) return;
            if (!W92VillainIsBatroc || IsTextBlanked(Villain)) return;
            W92PlaceAlertThreat(1, "바트록 (공격한 뒤)");
        }

        /// <summary>라피도(50099)의 공격은 간접 피해다(3B에서는 포로 공격으로 바뀐다).</summary>
        public bool W92AttackIsIndirect(Card attacker) =>
            attacker != null && W92Code(attacker, "50099") && !IsTextBlanked(attacker) &&
            !W92ExtractCaptivesActive;
    }
}

namespace MarvelChampionsPC.Engine
{
    public sealed partial class Game
    {
        // ────────────────────────────────────────── 바트록 메인 음모 진행

        /// <summary>
        /// 바트록 메인 음모에서 마지막 위협이 제거됐을 때(RemoveThreat에서 부른다).
        /// 1B → 2A로 진행, 2B → 포로 1명 구출 뒤 3A 진행 여부 선택(안 하면 위협 3[per_hero] 재배치),
        /// 3B → 위협이 없으면 승리. 처리했으면 true.
        /// </summary>
        public bool W92HandleMainSchemeCleared()
        {
            if (GameEnded || MainScheme == null || MainScheme.Def == null) return false;
            string code = MainScheme.Def.Code;
            if (code != "50087b" && code != "50088b" && code != "50089b") return false;
            if (IsTextBlanked(MainScheme)) return false;

            if (code == "50089b")
            {
                if (W92CaptivesInPlay.Count == 0)
                {
                    Lose("플레이에 구출된 포로 동료가 없습니다.");
                    return true;
                }
                Win("포로를 구출하고 대사관을 탈출했습니다!");
                return true;
            }

            if (code == "50087b")
            {
                Say("A.I.M. 섬 대사관 잠입: 마지막 위협이 제거되어 2A 단계로 진행합니다.");
                AdvanceMainScheme();
                return true;
            }

            // 50088b 실종자 찾기
            W92RescueCaptive();
            if (GameEnded) return true;
            bool advance = W92Ask("실종자 찾기",
                "3A 단계(포로 구출)로 진행할까요? 진행하지 않으면 이 음모에 위협 " +
                (3 * PlayerCount) + "개를 다시 놓아 포로를 더 구출할 수 있습니다.",
                "50088b", "3A 단계로 진행한다");
            if (advance)
            {
                Say("실종자 찾기: 플레이어들이 3A 단계로 진행합니다.");
                AdvanceMainScheme();   // 3A 공개될 때는 메인 음모 공개 핸들러(50089b)가 맡는다
            }
            else
            {
                Say("실종자 찾기: 진행하지 않고 위협을 다시 놓습니다.");
                PlaceThreat(MainScheme, 3 * PlayerCount, "실종자 찾기");
            }
            Ui.Refresh();
            return true;
        }

        /// <summary>따로 빼 둔 구출된 포로 1명을 아무 플레이어의 조종 아래 소진된 상태로 놓는다.</summary>
        public void W92RescueCaptive()
        {
            Card captive = W92SetAsideCaptives.FirstOrDefault();
            if (captive == null)
            {
                Say("실종자 찾기: 따로 빼 둔 구출된 포로가 더 없습니다.");
                return;
            }
            PlayerState owner = Active;
            var alive = Players.Where(p => p != null && !p.Defeated).ToList();
            if (alive.Count > 1)
            {
                var p = new ChoicePrompt
                {
                    Title = "실종자 찾기",
                    Message = "구출된 포로를 조종할 플레이어를 고르세요.",
                    PreviewCode = "50091",
                    Cancelable = false,
                };
                foreach (PlayerState pl in alive) p.Add(pl.Label + " (" + pl.IdentityName + ")", pl);
                int i = Choose(p);
                if (i >= 0 && i < alive.Count) owner = alive[i];
            }
            W92SetAsideCaptives.Remove(captive);
            captive.Zone = Zone.Play;
            captive.Owner = owner;
            captive.Exhausted = true;
            captive.Damage = 0;
            captive.Status = Status.None;
            if (!owner.Play.Contains(captive)) owner.Play.Add(captive);
            Say($"구출된 포로가 {owner.Label}의 조종 아래 소진된 상태로 플레이에 들어옵니다.");
            using (As(owner)) OnAllyEnter(captive);
            Ui.Refresh();
        }

        /// <summary>
        /// 바트록 강제 난입 — 격파되려 할 때 대신 체력을 되돌리고 메인 음모에서 위협 6개 제거.
        /// VillainDefeated 맨 앞에서 부른다. 처리했으면 true(단계 진행·승리 없음).
        /// </summary>
        public bool W92BatrocDefeatIntercept()
        {
            if (GameEnded || !W92VillainIsBatroc || IsTextBlanked(Villain)) return false;
            int hp = Villain.Def.Code == "50086b" ? 12 : 8;
            Villain.Damage = 0;
            Villain.MaxHp = hp;
            Say($"바트록: 격파되는 대신 체력을 {hp}로 되돌립니다. 메인 음모에서 위협 6개를 제거합니다.");
            Ui.Animate(AnimKind.Banner, null, "바트록은 쓰러지지 않는다!");
            if (MainScheme != null && Threat > 0)
                RemoveThreat(MainScheme, 6, "바트록", ThreatRemovalSource.Encounter);
            Ui.Refresh();
            return true;
        }

        // ────────────────────────────────────────── 블랙 위도우 「준비」

        /// <summary>준비 능력 1회의 문맥 — 공격자·조종자·방지량·공격 뒤 효과.</summary>
        public sealed class W92PrepCtx
        {
            public Card Attacker;
            public PlayerState Controller;
            public bool Resolved;                 // 준비 능력이 하나라도 해결됐는가(건틀릿 반응 조건)
            public int Prevented;                 // 이 공격에서 방지된 피해(공중 곡예 전문가)
            public readonly List<Action> AfterAttack = new List<Action>();
        }

        private W92PrepCtx _w92DirectCtx;
        // 사용자 결정 2026-12-13 — 부여된 준비 능력은 장착/플레이 진입 순서대로 해결한다.
        private readonly Dictionary<Card, int> _w92PrepSourceOrder = new Dictionary<Card, int>();
        private int _w92PrepSourceSeq;
        public void W92StampPreparationSource(Card source)
        {
            if (source != null)
                _w92PrepSourceOrder[source] = ++_w92PrepSourceSeq;
        }
        private readonly HashSet<Card> _w92PrepDoneEvents = new HashSet<Card>();

        private static readonly HashSet<string> W92PrintedPreparation = new HashSet<string>
        {
            "50068", "50069", "50070", "50071", "50072",
            "50073", "50076", "50077", "50078", "50079",
        };

        /// <summary>
        /// 블랙 위도우 강제 난입 발동 조건 — 당신이 조종하는 캐릭터가 블랙 위도우를 공격하고,
        /// 메인 음모에 제거할 위협이 있을 때만(위협이 0이면 비용을 낼 수 없어 발동하지 않는다).
        /// (II)/(III)는 위기 아이콘이 있으면 위협 제거 비용을 낼 수 없어 발동하지 않는다
        /// (사용자 결정 2026-12-13). (I)는 원문에 위기 아이콘 무시가 명시돼 예외다.
        /// </summary>
        public bool W92PreparationApplies(Card attacker, Card target)
        {
            if (GameEnded || attacker == null || target == null) return false;
            if (!W92VillainIsBlackWidow || target != Villain || IsTextBlanked(Villain)) return false;
            if (MainScheme == null || Threat <= 0) return false;
            if (Villain.Def.Code != "50064" && CrisisInPlay) return false;
            PlayerState controller = ControllerOf(attacker);
            if (controller == null) return false;
            return true;
        }

        /// <summary>
        /// 준비 해결 — 메인 음모 위협 1개 제거 → 조우 덱 맨 위 카드를 버리고 그 카드의
        /// 준비 능력을 모두 해결한다. 공격 대상·피해량을 바꿀 수 있어 ref로 받는다.
        /// </summary>
        public W92PrepCtx W92ResolvePreparation(Card attacker, ref Card target, ref int amount)
        {
            var ctx = new W92PrepCtx
            {
                Attacker = attacker,
                Controller = ControllerOf(attacker) ?? Active,
            };
            // 비용: 메인 음모에서 위협 1개 제거. (II)/(III)는 위기 아이콘 시
            // W92PreparationApplies에서 이미 차단되고, (I)만 원문대로 위기 아이콘을 무시한다.
            RemoveThreat(MainScheme, 1, "블랙 위도우 (준비)", ThreatRemovalSource.Encounter);
            Card top = TopEncounter();
            if (top == null)
            {
                Say("블랙 위도우 (준비): 조우 덱에 카드가 없습니다.");
                return ctx;
            }
            Say($"블랙 위도우 (준비): 조우 덱 맨 위 {Josa.QEul(top.Name)} 버립니다.");
            Ui.Animate(AnimKind.Banner, null, "준비!");
            bool printed = top.Def != null && W92PrintedPreparation.Contains(top.Def.Code);
            if (printed)
            {
                ctx.Resolved = true;
                W92PrintedPreparationEffect(top, ctx, ref target, ref amount);
            }
            else
            {
                // 인쇄된 준비가 없는 카드에 부여되는 준비 능력들.
                // 사용자 결정 2026-12-13 — 장착/플레이 진입 순서대로, 공격한 플레이어마다 해결한다.
                var granted = new List<Card>();
                granted.AddRange(SideSchemes.Where(s => W92Code(s, "50074") && !IsTextBlanked(s)));
                if (Villain != null)
                    granted.AddRange(Villain.Attachments.Where(a => W92Code(a, "50070") && !IsTextBlanked(a)));
                granted = granted
                    .Select((c, i) => new { Card = c, Index = i })
                    .OrderBy(x => _w92PrepSourceOrder.TryGetValue(x.Card, out int seq) ? seq : 0)
                    .ThenBy(x => x.Index)
                    .Select(x => x.Card)
                    .ToList();
                if (granted.Count == 0)
                    Say($"블랙 위도우 (준비): '{top.Name}'에는 준비 능력이 없습니다.");
                foreach (Card source in granted)
                {
                    if (GameEnded) break;
                    if (W92Code(source, "50070")) W92GogglesPreparation(source, ctx, ref amount);
                    else W92AutoDefensesPreparation(ctx);
                }
            }
            // 준비로 플레이에 들어온 카드(장착·하수인)는 버린 더미로 가지 않는다.
            if (top.Zone != Zone.Play && !Minions.Contains(top) &&
                (Villain == null || !Villain.Attachments.Contains(top)) &&
                !AllPlay.Contains(top) && top.Host == null)
                ToEncounterDiscard(top);
            Ui.Refresh();
            return ctx;
        }

        private void W92AutoDefensesPreparation(W92PrepCtx ctx)
        {
            ctx.Resolved = true;
            Say("자동 방어 시설 (준비): 공격한 캐릭터에게 피해 1점.");
            if (ctx.Attacker != null) DealDamage(ctx.Attacker, 1, false, "자동 방어 시설 (준비)");
        }

        private void W92GogglesPreparation(Card goggles, W92PrepCtx ctx, ref int amount)
        {
            ctx.Resolved = true;
            if (amount > 0)
            {
                ctx.Prevented += amount;
                Say($"야간 투시경 (준비): 이 공격의 피해 {amount}점을 모두 방지합니다.");
                amount = 0;
            }
            if (Villain != null && Villain.Attachments.Contains(goggles))
            {
                Villain.Attachments.Remove(goggles);
                goggles.Host = null;
                ToEncounterDiscard(goggles);
                Say("야간 투시경을 버립니다.");
            }
        }

        /// <summary>인쇄된 준비 능력 본체 — '당신'은 공격한 캐릭터의 조종자다.</summary>
        private void W92PrintedPreparationEffect(Card top, W92PrepCtx ctx, ref Card target, ref int amount)
        {
            Card attacker = ctx.Attacker;
            PlayerState you = ctx.Controller;
            switch (top.Def.Code)
            {
                case "50068":   // 블랙 위도우의 건틀릿 — 블랙 위도우에게 장착
                case "50070":   // 야간 투시경 — 블랙 위도우에게 장착
                    top.Zone = Zone.Play;
                    top.Host = Villain;
                    Villain.Attachments.Add(top);
                    if (top.Def.Code == "50070") W92StampPreparationSource(top);
                    Say($"{top.Name} (준비): 블랙 위도우에게 장착됩니다.");
                    break;
                case "50069":   // 그래플링 훅 — 손에서 이벤트 1장 버리기
                    using (As(you))
                    {
                        var events = you.Hand.Where(c => c.Def != null && c.Def.Kind == CardType.Event).ToList();
                        if (events.Count == 0)
                        {
                            Say("그래플링 훅 (준비): 손에 버릴 이벤트 카드가 없습니다.");
                        }
                        else
                        {
                            Card pick = events.Count == 1
                                ? events[0]
                                : PickCharacter("그래플링 훅 (준비) — 버릴 이벤트 카드", events, true);
                            if (pick != null && you.Hand.Contains(pick))
                            {
                                DiscardFromHand(pick);
                                Say($"그래플링 훅 (준비): {Josa.QEul(pick.Name)} 버립니다.");
                            }
                        }
                    }
                    break;
                case "50071":   // 기절 그물 — 공격 뒤 공격자에게 장착
                    ctx.AfterAttack.Add(() =>
                    {
                        if (attacker == null || GameEnded) return;
                        bool inPlay = AllPlay.Contains(attacker) ||
                                      Players.Any(p => p != null && p.Identity == attacker);
                        // 봇 전 조합(2026-12-26) — 공격자가 공격 중 격파됐으면 기절 그물은
                        // 조우 버린 더미에 남는다(먼저 빼고 반환하면 유실됐다).
                        if (!inPlay) { ToEncounterDiscard(top); return; }
                        EncounterDiscard.Remove(top);
                        top.Zone = Zone.Play;
                        top.Host = attacker;
                        attacker.Attachments.Add(top);
                        Say($"기절 그물 (준비): {attacker.Name}에게 장착됩니다. 장착된 캐릭터는 공격할 수 없습니다.");
                        Ui.Refresh();
                    });
                    break;
                case "50072":   // A.I.M. 특공대원 — 공격 뒤 교전 상태로 등장
                    ctx.AfterAttack.Add(() =>
                    {
                        if (GameEnded || Minions.Contains(top)) return;
                        EncounterDiscard.Remove(top);
                        Say("A.I.M. 특공대원 (준비): 공격 뒤 교전 상태로 플레이에 들어옵니다.");
                        using (As(you)) PutMinion(top, false);
                    });
                    break;
                case "50073":   // A.I.M. 말단 요원 — 등장하고 공격 대상이 된다
                    Say("A.I.M. 말단 요원 (준비): 교전 상태로 등장해 이 공격을 대신 받습니다.");
                    using (As(you)) PutMinion(top, false);
                    if (Minions.Contains(top)) target = top;
                    break;
                case "50076":   // 공중 곡예 — 피해 전부 방지, 전문가면 그만큼 반격
                    // 구간49 P1 — "deal that much damage"의 that much는 이 준비 능력이
                    // 방지한 양이다. 같은 공격에서 다른 준비(야간 투시경 등)가 먼저
                    // 방지한 누적(ctx.Prevented)을 읽으면 안 된다.
                    int preventedHere = Math.Max(0, amount);
                    if (amount > 0)
                    {
                        ctx.Prevented += amount;
                        Say($"공중 곡예 (준비): 이 공격의 피해 {amount}점을 모두 방지합니다.");
                        amount = 0;
                    }
                    if (W92Expert && preventedHere > 0)
                    {
                        int back = preventedHere;
                        ctx.AfterAttack.Add(() =>
                        {
                            if (attacker == null || GameEnded) return;
                            Say($"공중 곡예 (준비·전문가): 방지한 피해 {back}점만큼 공격한 캐릭터에게 피해를 입힙니다.");
                            DealDamage(attacker, back, false, "공중 곡예 (준비)");
                        });
                    }
                    break;
                case "50077":   // 비밀 작전 — 각 음모에 위협 1
                    Say("비밀 작전 (준비): 각 음모에 위협 1개를 놓습니다.");
                    if (MainScheme != null) PlaceThreat(MainScheme, 1, "비밀 작전 (준비)");
                    foreach (Card s in SideSchemes.ToList())
                        PlaceThreat(s, 1, "비밀 작전 (준비)");
                    break;
                case "50078":   // 죽음의 춤 — 조종하는 각 캐릭터에게 피해 1
                    Say("죽음의 춤 (준비): 당신이 조종하는 각 캐릭터에게 피해 1점.");
                    foreach (Card ch in W92CharactersOf(you))
                    {
                        if (GameEnded) break;
                        DealDamage(ch, 1, false, "죽음의 춤 (준비)");
                    }
                    break;
                case "50079":   // 위도우의 이빨 — 공격 뒤 공격자 기절
                    ctx.AfterAttack.Add(() =>
                    {
                        if (attacker == null || GameEnded) return;
                        Say($"위도우의 이빨 (준비): {Josa.Iga(attacker.Name)} 기절 상태가 됩니다.");
                        AddStatus(attacker, Status.Stunned, "기절");
                    });
                    break;
            }
        }

        /// <summary>플레이어가 조종하는 캐릭터 전부(아이덴티티+동료).</summary>
        public List<Card> W92CharactersOf(PlayerState p)
        {
            var list = new List<Card>();
            if (p == null) return list;
            if (p.Identity != null) list.Add(p.Identity);
            list.AddRange(p.Play.Where(c => c.Def != null && c.Def.Kind == CardType.Ally));
            return list;
        }

        /// <summary>
        /// StrikeAndRetaliate 경로의 준비 — 피해 직전에 부른다.
        /// 공격 이벤트면 DealDamage 직접 경로에서 중복 발동하지 않게 표시한다.
        /// </summary>
        public W92PrepCtx W92BeforePlayerAttack(Card attacker, ref Card target, ref int amount)
        {
            if (!W92PreparationApplies(attacker, target))
            {
                // 구간49 E2 — 위협 0·위기 아이콘·본문 무효로 준비가 해결되지 않아도
                // 건틀릿(50068) 히어로 반응("준비 능력이 해결되지 않았다면")은 제시돼야
                // 하므로, 블랙 위도우를 공격한 경우엔 미해결 문맥을 돌려준다.
                if (!GameEnded && attacker != null && W92VillainIsBlackWidow && target == Villain &&
                    ControllerOf(attacker) != null)
                    return new W92PrepCtx { Attacker = attacker, Controller = ControllerOf(attacker) };
                return null;
            }
            if (ResolvingEventCard != null) _w92PrepDoneEvents.Add(ResolvingEventCard);
            return W92ResolvePreparation(attacker, ref target, ref amount);
        }

        /// <summary>
        /// 공격 뒤 준비 효과 + 블랙 위도우의 건틀릿 히어로 반응.
        /// 보복 해결 뒤에 부른다(StrikeAndRetaliate의 공격 후 큐 뒤).
        /// </summary>
        public void W92AfterPlayerAttack(W92PrepCtx ctx)
        {
            if (ctx == null) return;
            foreach (Action a in ctx.AfterAttack.ToList())
            {
                if (GameEnded) return;
                a();
            }
            ctx.AfterAttack.Clear();
            // 건틀릿: 준비 능력이 해결되지 않았으면 보복 뒤에 버릴 수 있다(선택 반응).
            if (GameEnded || ctx.Resolved || Villain == null || !W92VillainIsBlackWidow) return;
            foreach (Card g in Villain.Attachments
                         .Where(a => W92Code(a, "50068") && !IsTextBlanked(a)).ToList())
            {
                if (GameEnded) return;
                bool discard;
                using (As(ctx.Controller))
                    discard = ctx.Controller.Form == Form.Hero && W92Ask("블랙 위도우의 건틀릿",
                        "준비 능력이 해결되지 않았습니다. 보복을 해결한 뒤 블랙 위도우의 건틀릿을 버릴까요?",
                        "50068", "건틀릿을 버린다");
                if (discard && Villain.Attachments.Contains(g))
                {
                    Villain.Attachments.Remove(g);
                    g.Host = null;
                    ToEncounterDiscard(g);
                    Say("블랙 위도우의 건틀릿을 버립니다.");
                    Ui.Refresh();
                }
            }
        }

        /// <summary>
        /// DealDamage 직접 경로의 준비 — StrikeAndRetaliate를 거치지 않는 공격 이벤트 피해.
        /// 대상을 바꿀 수 없어 말단 요원이 대신 받는 경우 그쪽으로 피해를 돌리고 true(처리 완료).
        /// </summary>
        private readonly HashSet<int> _w92PrepDoneScopes = new HashSet<int>();

        public bool W92DirectPreparation(Card target, ref int amount, string source)
        {
            // 잔존 근사 20 — 피해 0인 직접 공격도 "블랙 위도우를 공격할 때"다.
            if (target == null) return false;
            // 구간49 A4 — StrikeAndRetaliate 경유 공격은 그쪽(W92BeforePlayerAttack)에서
            // 이미 준비를 해결했으므로 여기서 다시 발동하지 않는다. 압살 초과 피해는
            // 블랙 위도우를 공격한 것이 아니므로 제외한다.
            if (GmwCurrentStrikeAttacker != null) return false;
            if (source != null && source.Contains("압살")) return false;
            // 공격 판정은 공용 라벨 판정과 맞춘다: [[Attack]]/본문 (attack) 이벤트뿐
            // 아니라 (attack) 라벨 능력(업그레이드·동료·아이덴티티 능력)의 직접 피해도
            // "캐릭터가 블랙 위도우를 공격할 때"다.
            bool attackEvent = CurrentEventAbilityIsAttack;   // 큰 변경 — 능력 단위 라벨
            if (!attackEvent && !CurrentAbilityIsAttack) return false;
            if (attackEvent && _w92PrepDoneEvents.Contains(ResolvingEventCard)) return false;
            int scopeId = CurrentEffectScopeId;
            if (!attackEvent && scopeId > 0 && _w92PrepDoneScopes.Contains(scopeId)) return false;
            Card srcCard = CurrentEffectSourceCard;
            Card attacker = srcCard != null && IsCharacterCard(srcCard) &&
                            ControllerOf(srcCard) != null
                ? srcCard
                : (CurrentEffectController != null ? CurrentEffectController.Identity : Identity);
            if (!W92PreparationApplies(attacker, target))
            {
                // 구간49 E2 — 준비가 해결되지 않은 공격(위협 0·위기 등)도 건틀릿 반응
                // 대상이다. 피해는 원래 경로로 가고, 공격 뒤 효과만 DealDamage 말미
                // (W92AfterDirectAttack)에서 제시한다.
                if (!GameEnded && attacker != null && W92VillainIsBlackWidow && target == Villain &&
                    ControllerOf(attacker) != null && _w92DirectCtx == null)
                {
                    if (attackEvent) _w92PrepDoneEvents.Add(ResolvingEventCard);
                    if (scopeId > 0) _w92PrepDoneScopes.Add(scopeId);
                    _w92DirectCtx = new W92PrepCtx
                    {
                        Attacker = attacker,
                        Controller = ControllerOf(attacker),
                    };
                }
                return false;
            }
            if (attackEvent) _w92PrepDoneEvents.Add(ResolvingEventCard);
            if (scopeId > 0) _w92PrepDoneScopes.Add(scopeId);
            Card redirected = target;
            W92PrepCtx ctx = W92ResolvePreparation(attacker, ref redirected, ref amount);
            _w92DirectCtx = ctx;
            if (redirected != target)
            {
                // 말단 요원이 대신 받는다 — 원래 피해는 블랙 위도우에게 가지 않는다.
                if (amount > 0) DealDamage(redirected, amount, false, source, true);
                W92AfterPlayerAttack(ctx);
                _w92DirectCtx = null;
                return true;
            }
            if (amount <= 0)
            {
                W92AfterPlayerAttack(ctx);
                _w92DirectCtx = null;
                return true;
            }
            return false;   // 남은 피해는 원래 경로로, 공격 뒤 효과는 DealDamage 말미에서
        }

        /// <summary>
        /// 잔존 근사 20 — DealDamage가 준비 지점(본체 중반)에 닿기 전에 조기 반환한
        /// 직접 공격(피해 0·면역·전부 방지 등)도 강제 난입을 발동시킨다.
        /// DealDamage 래퍼가 본체 종료 뒤에 부른다. 이미 준비가 해결됐으면
        /// 이벤트/범위 기록(_w92PrepDone*)이 중복을 막고, 말단 요원 대체가 나오면
        /// 그쪽으로 원래 피해량을 돌리는 것도 W92DirectPreparation이 맡는다.
        /// 방지 불가 피해는 종전대로 준비 자체를 건너뛴다(방지 난입 우회 판정 유지).
        /// </summary>
        public void W92EnsureDirectPreparation(Card target, int amount, string source)
        {
            if (GameEnded || target == null || target != Villain || !W92VillainIsBlackWidow) return;
            if (_w92DirectCtx != null || W115UnpreventableGuard) return;
            int amt = amount;
            if (!W92DirectPreparation(target, ref amt, source) && _w92DirectCtx != null)
                W92AfterDirectAttack(target);   // 미해결 문맥(건틀릿)도 이 공격 뒤에 제시한다
        }

        /// <summary>DealDamage 말미 — 직접 경로 준비의 공격 뒤 효과를 해결한다.</summary>
        public void W92AfterDirectAttack(Card target)
        {
            if (_w92DirectCtx == null) return;
            // 구간49 E2 — 건틀릿 전용 미해결 문맥은 블랙 위도우에게 피해가 확정된
            // DealDamage 말미에서만 제시한다. 강인함 등으로 일찍 반환된 뒤 다른
            // 피해에서 뒤늦게 뜨지 않게 버린다(그 경로는 근사로 남는다).
            if (!_w92DirectCtx.Resolved && _w92DirectCtx.AfterAttack.Count == 0 &&
                target != Villain)
            {
                _w92DirectCtx = null;
                return;
            }
            W92PrepCtx ctx = _w92DirectCtx;
            _w92DirectCtx = null;
            W92AfterPlayerAttack(ctx);
        }
    }
}

namespace MarvelChampionsPC.Engine
{
    public sealed partial class Game
    {
        // ────────────────────────────────────────── 그래플링 훅 · 공격 불가

        /// <summary>
        /// 그래플링 훅(50069) 강제 난입 — 플레이어가 이벤트를 플레이할 때 효과를 무효로 하고
        /// 그 카드와 이 카드를 버린다. 취소했으면 true(호출처가 플레이 후 반응을 잇는다).
        /// </summary>
        public bool W92GrapplingHookCancels(Card eventCard)
        {
            if (GameEnded || eventCard == null || Villain == null) return false;
            Card hook = Villain.Attachments.FirstOrDefault(a =>
                W92Code(a, "50069") && !IsTextBlanked(a));
            if (hook == null) return false;
            Say($"그래플링 훅: {eventCard.Name}의 효과를 무효로 하고 그 카드를 버립니다.");
            Ui.Animate(AnimKind.Banner, null, "그래플링 훅!");
            Villain.Attachments.Remove(hook);
            hook.Host = null;
            ToEncounterDiscard(hook);
            Say("그래플링 훅을 버립니다.");
            Ui.Refresh();
            return true;
        }

        /// <summary>
        /// 공격 불가 판정 — 기절 그물(50071)이 장착된 캐릭터, 그리고 다른 하수인과 교전 중인
        /// 플레이어와 교전한 A.I.M. 과학자(50083)는 공격받을 수 없다.
        /// </summary>
        public bool W92AttackBlocked(Card attacker, Card target, bool silent = false)
        {
            if (attacker != null && attacker.Attachments.Any(a =>
                    W92Code(a, "50071") && !IsTextBlanked(a)))
            {
                if (!silent) { Say($"기절 그물: {Josa.Eun(attacker.Name)} 공격할 수 없습니다."); Ui.Sound(SoundKind.Deny); }
                return true;
            }
            if (target != null && W92Code(target, "50083") && !IsTextBlanked(target) &&
                Minions.Contains(target) && target.EngagedWith != null &&
                Minions.Any(m => m != target && m.EngagedWith == target.EngagedWith))
            {
                if (!silent) { Say("A.I.M. 과학자: 교전 중인 플레이어가 다른 하수인과도 교전 중이라 공격받을 수 없습니다."); Ui.Sound(SoundKind.Deny); }
                return true;
            }
            return false;
        }

        /// <summary>
        /// 강화된 반사신경(50092) 강제 난입 — 바트록이 피해를 입으려 할 때 2점 방지하고
        /// 도약 카운터 1개 제거. 강인함이 먼저 막는 경우(관통 제외)에는 발동하지 않는다.
        /// 마지막 카운터를 제거하면 카드를 버린다(사용 카운터 규칙).
        /// </summary>
        public int W92ReflexesPrevent(Card target, int amount)
        {
            if (amount <= 0 || target == null || target != Villain || !W92VillainIsBatroc)
                return amount;
            if (target.Tough) return amount;
            Card reflex = Villain.Attachments.FirstOrDefault(a =>
                W92Code(a, "50092") && !IsTextBlanked(a) && a.Counters > 0);
            if (reflex == null) return amount;
            int prevented = Math.Min(2, amount);
            reflex.Counters--;
            Say($"강화된 반사신경: 바트록이 받을 피해 중 {prevented}점을 방지합니다. (도약 카운터 {reflex.Counters}개 남음)");
            if (reflex.Counters <= 0)
            {
                Villain.Attachments.Remove(reflex);
                reflex.Host = null;
                ToEncounterDiscard(reflex);
                Say("강화된 반사신경: 도약 카운터가 다 떨어져 버립니다.");
            }
            Ui.Refresh();
            return amount - prevented;
        }

        // ────────────────────────────────────────── 취약 · 부여 키워드

        private static readonly HashSet<string> W92VulnerableCodes = new HashSet<string>
        {
            "50083", "50093", "50094", "50098",
        };

        /// <summary>취약 — 기절·혼란 상태가 되면 그 캐릭터를 버린다(AddStatus 말미에서 부른다).</summary>
        public void W92AfterStatusAdded(Card target, Status st)
        {
            if (target == null || GameEnded) return;
            if (st != Status.Stunned && st != Status.Confused) return;
            if (target.Def == null || !W92VulnerableCodes.Contains(target.Def.Code)) return;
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

        /// <summary>
        /// 선동 부여 — 증거 인멸(50075): 다른 각 조우 카드 선동 1.
        /// 대사관 순찰대(50094): 경계 수준 높음이면 선동 1.
        /// </summary>
        public int W92InciteBonus(Card c)
        {
            if (c == null || c.Def == null) return 0;
            int n = 0;
            if (c.Def.Code != "50075" &&
                SideSchemes.Any(s => W92Code(s, "50075") && !IsTextBlanked(s)))
                n += 1;
            if (c.Def.Code == "50094" && W92AlertHigh && !IsTextBlanked(c))
                n += 1;
            return n;
        }

        /// <summary>쇄도 부여 — 대사관 경비원(50093): 경계 수준 높음이면 쇄도.</summary>
        public bool W92GrantsSurge(Card c) =>
            c != null && W92Code(c, "50093") && !IsTextBlanked(c) && W92AlertHigh;

        /// <summary>
        /// 가속 합계 보정 — 매드 사이언스(50085): 각 [[A.I.M.]] 하수인 가속 아이콘 1개.
        /// 부가 음모 위 가속 토큰(초인 유괴·경비실 장악)도 여기서 센다.
        /// </summary>
        public int W92AccelBonus()
        {
            int n = 0;
            if (SideSchemes.Any(s => W92Code(s, "50085") && !IsTextBlanked(s)))
                n += Minions.Count(m => m != null && HasTrait(m, "A.I.M.") && !IsTextBlanked(m));
            foreach (Card s in SideSchemes)
                if (s != null && (W92Code(s, "50081") || W92Code(s, "50095")))
                    n += Math.Max(0, s.Counters);
            return n;
        }

        /// <summary>부가 음모에 가속 토큰 1개를 놓는다(카운터로 표시).</summary>
        public void W92PlaceAccelToken(Card scheme, string source)
        {
            if (scheme == null) return;
            scheme.Counters++;
            Say($"{scheme.Name}에 가속 토큰 1개를 놓습니다. (총 {scheme.Counters}개)" +
                (source != null ? $" ({source})" : ""));
            Ui.Refresh();
        }

        /// <summary>바트록의 여단(50101) — 각 하수인은 강인함을 얻는다(등장 시).</summary>
        public void W92OnMinionEntered(Card minion)
        {
            if (minion == null || GameEnded || !Minions.Contains(minion)) return;
            if (!SideSchemes.Any(s => W92Code(s, "50101") && !IsTextBlanked(s))) return;
            if (!minion.Tough)
            {
                AddStatus(minion, Status.Tough, "강인함");
                Say($"바트록의 여단: {Josa.Iga(minion.Name)} 강인함을 얻습니다.");
            }
        }

        /// <summary>포로 구출(3B) 전문가 — 각 하수인이 신속을 얻는다.</summary>
        public bool W92HasQuickstrike(Card minion) =>
            minion != null && W92Expert && W92ExtractCaptivesActive &&
            Minions.Contains(minion);

        /// <summary>자란(50100) 공격 +X — 아래 끼워진 카드의 인쇄 비용.</summary>
        public int W92MinionAtkBonus(Card minion)
        {
            if (minion == null || !W92Code(minion, "50100") || IsTextBlanked(minion)) return 0;
            int x = 0;
            foreach (Card tucked in minion.Attachments)
                if (tucked != null && tucked.Def != null && tucked.Def.Faction != Faction.Encounter)
                    x += Math.Max(0, tucked.Def.Cost);
            return x;
        }

        // ────────────────────────────────────────── 초인 유괴(50081) 끼워 넣기

        public Card W92AbductScheme =>
            SideSchemes.FirstOrDefault(s => W92Code(s, "50081"));

        /// <summary>초인 유괴가 플레이에 없으면 찾아 플레이에 놓는다(공개 아님 — 쇄도 없음).</summary>
        public Card W92EnsureAbductScheme()
        {
            Card scheme = W92AbductScheme;
            if (scheme != null) return scheme;
            Card found = W92FindEncounterCard("50081");
            if (found == null)
            {
                Say("초인 유괴를 찾을 수 없습니다.");
                return null;
            }
            Say("초인 유괴를 찾아 플레이에 놓습니다.");
            PutSideScheme(found, "초인 유괴", false);
            return W92AbductScheme;
        }

        /// <summary>동료를 초인 유괴 아래에 끼워 넣고 비용만큼 위협+가속 토큰 1개.</summary>
        public void W92TuckAllyUnderAbduct(Card ally, Card scheme)
        {
            if (ally == null || scheme == null) return;
            PlayerState owner = ally.Owner ?? ControllerOf(ally) ?? Active;
            foreach (Card a in ally.Attachments.ToList()) DiscardFromPlay(a);
            ally.Attachments.Clear();
            // 봇 검수 — 플레이 영역뿐 아니라 버린 더미 등 옛 구역 잔재까지 걷어낸다.
            RemoveCardFromAllZones(ally);
            ResetCard(ally);
            ally.Owner = owner;
            ally.Zone = Zone.Play;
            ally.FaceDown = true;   // 끼워진(tucked) 카드는 뒷면이다 — 능력 사용 불가
            ally.Host = scheme;
            if (!scheme.Attachments.Contains(ally)) scheme.Attachments.Add(ally);
            int cost = Math.Max(0, ally.Def.Cost);
            Say($"초인 유괴: {Josa.QEul(ally.Name)} 아래에 끼워 넣고 위협 {cost}개를 놓습니다.");
            if (cost > 0) PlaceThreat(scheme, cost, "초인 유괴");
            W92PlaceAccelToken(scheme, "초인 유괴");
            Ui.Refresh();
        }

        /// <summary>
        /// 초인 유괴 강제 난입 — 동료가 플레이를 떠날 때 대신 아래에 끼워 넣는다.
        /// 격파·버리기 경로에서 부른다. 끼워 넣었으면 true.
        /// 구출된 포로는 카드 능력으로 플레이에서 제거할 수 없어 끼워 넣지 않는다.
        /// </summary>
        public bool W92TryAbductAlly(Card ally)
        {
            if (ally == null || ally.Def == null || ally.Def.Kind != CardType.Ally) return false;
            if (W92Code(ally, "50091")) return false;
            Card scheme = W92AbductScheme;
            if (scheme == null || IsTextBlanked(scheme)) return false;
            if (!AllPlay.Contains(ally)) return false;
            if (scheme.Attachments.Contains(ally)) return false;
            W92TuckAllyUnderAbduct(ally, scheme);
            return true;
        }

        /// <summary>
        /// 구간49 A2 — 격파·버리기 밖의 이탈(손으로 되돌리기 등)도 '플레이를 떠날 때'다.
        /// 이미 손으로 돌아간 직후에 불러도 끼워 넣는다(끼워 넣기가 손패 잔재를 걷어낸다).
        /// 재집결(19032)·레드 대거(05002) 구출 경로에서 부른다.
        /// </summary>
        public bool W92TryAbductReturnedAlly(Card ally)
        {
            if (ally == null || ally.Def == null || ally.Def.Kind != CardType.Ally) return false;
            if (W92Code(ally, "50091")) return false;
            Card scheme = W92AbductScheme;
            if (scheme == null || IsTextBlanked(scheme)) return false;
            if (scheme.Attachments.Contains(ally)) return false;
            Say($"초인 유괴: {Josa.Iga(ally.Name)} 플레이를 떠나려 해 대신 아래에 끼워 넣습니다.");
            W92TuckAllyUnderAbduct(ally, scheme);
            return true;
        }

        // ── 대기 3번 — 동료 이탈 공용 훅 (2026-12-26) ─────────────────────
        // 동료가 플레이를 실제로 떠나는 모든 경로는 목적지 이동 전에
        // AllyLeavesPlay를 거친다. 끼워 넣었으면 true — 호출자는 목적지
        // 이동을 중단해야 한다(카드 효과의 나머지 해결은 호출자 몫).
        // 조종권 이동·스냅샷/롤백 복원·하수인 변신·임무 영역 이동처럼
        // 플레이에 남거나 실제 이탈이 아닌 임시 제거는 SuppressAbduction
        // 스코프 안에서 처리하거나 이 훅을 부르지 않는다.

        private int _abductSuppressDepth;

        private sealed class AbductSuppressScope : IDisposable
        {
            private readonly Game _g;
            public AbductSuppressScope(Game g) { _g = g; _g._abductSuppressDepth++; }
            public void Dispose() { _g._abductSuppressDepth--; }
        }

        /// <summary>임시 제거 구간 — 이 안에서는 초인 유괴가 끼워 넣지 않는다.</summary>
        public IDisposable SuppressAbduction() => new AbductSuppressScope(this);

        public bool AbductionSuppressed => _abductSuppressDepth > 0;

        /// <summary>
        /// 동료 이탈 공용 훅 — 목적지(버린 더미·손·덱·제거·승리·따로 빼 둠 등)와
        /// 무관하게, 플레이 중인 동료가 떠나려 하면 초인 유괴가 먼저 끼워 넣는다.
        /// 이미 목적지로 옮겨진 직후에 불러도 잔재를 걷어내고 끼워 넣는다.
        /// </summary>
        public bool AllyLeavesPlay(Card ally, string destination = null)
        {
            if (_abductSuppressDepth > 0) return false;
            if (ally == null || ally.Def == null || ally.Def.Kind != CardType.Ally) return false;
            if (ally.AsMinion) return false;   // 하수인으로 취급 중이면 동료 이탈이 아니다
            if (AllPlay.Contains(ally)) return W92TryAbductAlly(ally);
            // 이미 버린 더미·승리·제거 영역에 정착한 카드는 이탈이 끝난 것이라 대상 아님
            // (중복 호출로 버려진 동료를 뒤늦게 끼워 넣지 않는다).
            if (ally.Zone == Zone.Discard || ally.Zone == Zone.Victory ||
                ally.Zone == Zone.Removed || ally.Zone == Zone.EncounterDiscard ||
                ally.Zone == Zone.Collection) return false;
            // 이미 플레이 영역을 벗어난 직후(손행·덱 섞기 등 후행 호출)
            if (ally.Zone == Zone.Play && ally.Host != null &&
                W92AbductScheme != null && ally.Host == W92AbductScheme) return false;
            return W92TryAbductReturnedAlly(ally);
        }

        // ────────────────────────────────────────── 바트록의 여단 히어로 난입 · 용병들 부스트

        /// <summary>
        /// 바트록의 여단(50101) 히어로 난입 — [[정예]]가 아닌 하수인을 공개할 때
        /// 자원 3개를 내고 그 하수인의 효과를 무효로 하고 버린다. 취소했으면 true.
        /// </summary>
        public bool W92BrigadeInterrupt(Card revealed)
        {
            if (GameEnded || revealed == null || revealed.Def == null) return false;
            if (revealed.Def.Kind != CardType.Minion) return false;
            if (HasTrait(revealed, "Elite")) return false;
            Card scheme = SideSchemes.FirstOrDefault(s => W92Code(s, "50101") && !IsTextBlanked(s));
            if (scheme == null || Form != Form.Hero) return false;
            if (!W92Ask("바트록의 여단",
                    $"아무 종류의 자원 3개를 내고 '{revealed.Name}'의 효과를 무효로 하고 버릴까요?",
                    "50101", "자원 3개를 내고 무효로 한다"))
                return false;
            if (!W92SpendResources(3, "바트록의 여단", "50101")) return false;
            Say($"바트록의 여단: '{revealed.Name}'의 효과를 무효로 하고 버립니다.");
            ToEncounterDiscard(revealed);
            Ui.Refresh();
            return true;
        }

        /// <summary>
        /// 용병들(50102) ★부스트 — 자원 1개를 내거나 부스트 아이콘 3개를 얻는다.
        /// 값 계산 전에 골라야 하므로 DrawBoostCards에서 부르고 얻은 아이콘 수를 돌려준다.
        /// </summary>
        public int W92DrawBoostPreResolve()
        {
            if (GameEnded) return 0;
            int icons = 0;
            foreach (Card b in BoostCards.ToList())
            {
                if (b == null || !W92Code(b, "50102") || _boostPreResolved.Contains(b)) continue;
                if (BoostAbilityCanceled(b)) continue;   // 구간10
                _boostPreResolved.Add(b);
                TryMarkResolved("boost:" + b.Uid);
                var p = new ChoicePrompt
                {
                    Title = "용병들 (부스트)",
                    Message = "선택합니다 — 아무 종류의 자원 1개를 소비하거나, 이 카드가 부스트 아이콘 3개를 얻습니다.",
                    PreviewCode = "50102",
                    Cancelable = false,
                };
                p.Add("자원 1개를 소비한다");
                p.Add("부스트 아이콘 3개를 얻는다");
                if (Choose(p) == 0 && W92SpendResources(1, "용병들 (부스트)", "50102"))
                {
                    Say("용병들 (부스트): 자원 1개를 소비했습니다.");
                }
                else
                {
                    icons += 3;
                    RecordBoostStarIcons(b, 3);   // 구간22 재검수 P1
                    Say("용병들 (부스트): 부스트 아이콘 3개를 얻습니다.");
                }
            }
            return icons;
        }
    }
}
