using System;
using System.Collections.Generic;
using System.Linq;

namespace MarvelChampionsPC.Engine
{
    /// <summary>
    /// v1.9.2 — 과거와 미래의 캉(솔로 규칙).
    ///  · 캉 (I) 격파 → 시간대(2B/3A)를 공개하고 무작위 지역 1곳의 캉 (II)와 대결
    ///  · 지역 음모(3B)가 완료되거나 캉 (II)를 격파하면 4단계(캉의 분노) → 캉 (III)
    ///  · 캉 (III) 격파 = 승리
    /// </summary>
    public sealed partial class Game
    {
        /// <summary>무작위로 고른 시간대(0~3). -1 이면 아직 고르지 않았다.</summary>
        public int KangRegionIndex = -1;
        public bool Kang2BInPlay; public int Kang2BAccel; // 구간11 시간의 지배자 2B
        private readonly List<Action> _kangPendingPhaseEnd = new List<Action>();
        public bool KangDefeatPending => _kangPendingPhaseEnd.Count > 0;
        public void KangProcessPendingPhaseEnd()
        {
            if (_kangPendingPhaseEnd.Count == 0) return;
            var pending = _kangPendingPhaseEnd.ToList(); _kangPendingPhaseEnd.Clear();
            foreach (Action a in pending) { if (!GameEnded) a(); }
        }

        /// <summary>이번 판의 캉 단계 목록(지역이 반영된 상태).</summary>
        private List<string> _kangStages = new List<string>();

        /// <summary>지역 3B 메인 음모 코드.</summary>
        private static readonly string[] KangRegionSchemes = { "11009", "11010", "11011", "11012" };

        /// <summary>지역 캉 (II) — 일반.</summary>
        private static readonly string[] KangRegionVillains = { "11002", "11003", "11004", "11005" };

        /// <summary>지역 캉 (II) — 전문가.</summary>
        private static readonly string[] KangRegionVillainsExpert = { "11035", "11036", "11037", "11038" };

        /// <summary>지역 이름(로그·연출용).</summary>
        private static readonly string[] KangRegionNames = { "크로노폴리스", "가차없는 운명", "라마-투트의 영역", "현재의 미래 전쟁" };

        /// <summary>v3.11.1 — 캉의 지역 3B 메인 음모인가(11009~11012, 접미사 b 포함).</summary>
        public static bool IsKangRegionStage3(string code)
        {
            if (string.IsNullOrEmpty(code)) return false;
            return code == "11009" || code == "11010" || code == "11011" || code == "11012" ||
                   code == "11009b" || code == "11010b" || code == "11011b" || code == "11012b";
        }

        public bool IsKang => Scenario != null && Scenario.Setup == "kang";

        /// <summary>이번 영웅의 네메시스 하수인 코드(없으면 빈 목록).</summary>
        public List<string> NemesisMinionCodes()
        {
            var list = new List<string>();
            if (HeroDeck != null && !string.IsNullOrEmpty(HeroDeck.NemesisMinion)) list.Add(HeroDeck.NemesisMinion);
            return list;
        }

        /// <summary>셋업 — 지역 하나를 무작위로 골라 캉 단계·메인 음모에 반영한다.
        /// v2.0 P5 (D-3) — 2인은 플레이어마다 **서로 다른 지역**을 뽑아 둔다(시간대 2개 동시 진행).</summary>
        private void SetupKangStages()
        {
            bool expert = Setup != null && Setup.Difficulty == Difficulty.Expert;
            // v2.0 Phase 5 — 2인: 플레이어마다 다른 시간대(지역)를 뽑는다. 메인 음모는 각 시간대가 따로 갖는다.
            if (PlayerCount > 1)
            {
                KangZoneRegion[0] = Rng.Next(KangRegionSchemes.Length);
                KangZoneRegion[1] = Rng.Next(KangRegionSchemes.Length - 1);
                if (KangZoneRegion[1] >= KangZoneRegion[0]) KangZoneRegion[1]++;
                KangRegionIndex = KangZoneRegion[0];
                _kangStages = new List<string>
                {
                    expert ? "11034" : "11001",
                    expert ? KangRegionVillainsExpert[KangZoneRegion[0]] : KangRegionVillains[KangZoneRegion[0]],
                    expert ? "11039" : "11006",
                };
                return;
            }
            KangRegionIndex = Rng.Next(KangRegionSchemes.Length);
            string third = KangRegionSchemes[KangRegionIndex];
            if (MainStages.Count >= 2) MainStages[1].Code = third;
            _kangStages = new List<string>
            {
                expert ? "11034" : "11001",
                expert ? KangRegionVillainsExpert[KangRegionIndex] : KangRegionVillains[KangRegionIndex],
                expert ? "11039" : "11006",
            };
        }

        /// <summary>이번 판에서 실제로 쓰는 빌런 단계 목록.</summary>
        public List<string> CurrentVillainStages()
        {
            var w113 = W113CurrentVillainStages();   // Wave 11 구간 C — 선택한 [[부하]]/킹핀 단계
            if (w113 != null) return w113;
            if (_kangStages != null && _kangStages.Count > 0) return _kangStages;
            return Scenario != null ? Scenario.Villains(Setup.Difficulty) : new List<string>();
        }

        /// <summary>캉 시나리오 준비 — '캉의 지배' 4장을 따로 빼 둔다.</summary>
        private void SetupKangScenario()
        {
            int set = 0;
            foreach (Card c in EncounterDeck.Where(c => c.Def.Code == "11023").ToList())
            {
                EncounterDeck.Remove(c);
                c.Zone = Zone.SetAside;
                SetAside.Add(c);
                set++;
            }
            int obligations = 0;
            foreach (Card c in EncounterDeck.Where(c => c.Def.Kind == CardType.Obligation).ToList())
            { EncounterDeck.Remove(c); c.Zone = Zone.Removed; RemovedFromGame.Add(c); obligations++; }
            Say($"셋업: 캉 (II)·(III)는 따로 둡니다. '캉의 지배' {set}장을 4A 아래에 놓을 준비를 합니다. 의무 카드 {obligations}장을 게임에서 제거합니다.");
            if (PlayerCount > 1)
                Say($"셋업: 시간대를 플레이어마다 따로 뽑습니다 — P1 {KangRegionNames[KangZoneRegion[0]]} · P2 {KangRegionNames[KangZoneRegion[1]]}");
            else
                Say($"셋업: 이번 판은 무작위 시간대 — {KangRegionNames[KangRegionIndex]} (캉 II: {CardDatabase.Get(_kangStages[1]).Ko})");
            Shuffle(EncounterDeck);
        }

        /// <summary>
        /// v3.15.10 — 11007 캉의 도래 (1B) "공개될 때: 각 플레이어에게 조우 카드 1장".
        /// 2인은 DuoCards 의 메인 음모 공개 경로가 맡고, 1인은 이 함수가 맡는다(전에는 1인에서 빠져 있었다).
        /// 시작 위협을 놓은 **뒤**에 부른다(공개 카드의 선동·위협이 시작 위협에 덮이지 않게).
        /// </summary>
        public void V192KangRevealMainScheme1B()
        {
            if (GameEnded || !IsKang) return;
            Say("셋업: '캉의 도래 (1B)' — 각 플레이어가 조우 카드 1장을 뒷면으로 받습니다.");
            foreach (PlayerState p in PlayersInPlayerOrder()) if (!p.Defeated) Wave3GiveFacedownEncounter(p, "캉의 도래 (1B)");
        }

        /// <summary>
        /// 캉 격파 처리 — 지역 이동과 4단계 진입을 원작 순서대로 처리한다.
        /// </summary>
        private void V192KangVillainDefeated()
        {
            // 구간11: 캉 I/II/3B는 단계 끝에 진행·합류한다.
            if (VillainStage < 2 && (Phase == Phase.Player || Phase == Phase.Villain))
            {
                if (_kangPendingPhaseEnd.Count == 0)
                {
                    int stage = VillainStage; int active = ActiveIndex;
                    _kangPendingPhaseEnd.Add(() => { using (As(Players[active])) V192KangVillainDefeatedNow(stage); });
                    Say("캉 격파 — 단계 끝에 진행합니다.");
                }
                return;
            }
            V192KangVillainDefeatedNow(VillainStage);
        }
        private void V192KangVillainDefeatedNow(int stage)
        {
            // 캉 (I) 격파 → 시간의 지배자(2B) 공개 → 무작위 지역 3A로 이동
            if (VillainStage == 0)
            {
                Say("캉 (I) 격파! 메인 음모가 2단계(시간의 지배자)로 진행합니다.");
                Kang2BInPlay = true; Kang2BAccel += MainAccel; MainAccel = 0;
                // v1.9.3 — 2B '시간의 지배자' 카드를 화면 중앙에 크게 보여 준다(부가 설명 없이 이름만).
                V193RevealKangTimeLord();
                Ui.Pause(500);
                // 2A 공개 — 부가 음모를 버리고 가속 카운터를 놓는다.
                var kangSide = SideSchemes.Where(s => s.Def == null || s.Def.Kind != CardType.MainScheme).ToList();
                if (kangSide.Count > 0)
                {
                    int accel = kangSide.Count;
                    foreach (Card s in kangSide)
                    {
                        SideSchemes.Remove(s);
                        ToEncounterDiscard(s);
                    }
                    // v3.15.10 — "부가 음모 1장마다 이곳에 가속 카운터 1개를 놓고, 모든 부가 음모를 버립니다."
                    //  (전에는 로그만 남기고 가속을 놓지 않았다.)
                    Kang2BAccel += accel;
                    Say($"시간의 지배자 (2A): 부가 음모 {accel}장을 버리고 2B에 가속 카운터 {accel}개를 놓습니다. (2B 가속 합계 {Kang2BAccel})");
                }
                // 지역 3A 공개
                if (PlayerCount > 1)
                {
                    // v2.0 P5 (D-3) — 플레이어마다 자기 시간대(3A)를 열고 분리한다.
                    KangStartTimeSplit();
                    return;
                }
                if (MainStages.Count >= 2)
                {
                    // 구간11 근사5 — 3A를 화면 중앙에 크게 공개한 뒤 3B로 뒤집는다.
                    string aCode = MainStages[1].Code + "a";
                    if (CardDatabase.All.ContainsKey(aCode)) Ui.ShowBigCard(NewCard(aCode), "시간대 이동");
                    MainStageIndex = 1;
                    MainScheme = NewCard(MainStages[1].Code);
                    MainScheme.Zone = Zone.Play;
                    Threat = 0;
                    V36PlaceMainSchemeStartThreat();   // v3.6 — 시간대 3B 시작 위협(인쇄 1)
                    Say($"무작위 시간대 공개: '{MainScheme.Name}' (임계치 {MainSchemeMax}) — 캉 ({CardDatabase.Get(_kangStages[1]).Ko})와 대결합니다.");
                    Ui.ShowSchemeAdvance(MainScheme, "시간대 이동!");
                }
                AdvanceVillain("시간대 이동!");
                Wave3GiveFacedownEncounter(Active, "캉 3A"); // 구간11
                Ui.Refresh();
                return;
            }
            // 캉 (II) 격파 → 캉의 분노(4A) → 캉 (III)
            if (VillainStage == 1)
            {
                // v2.0 P5 (D-3) — 시간대 분리 중이면 그 시간대만 무너진다(먼저 깬 플레이어는 합류).
                if (KangTimeSplit)
                {
                    KangZoneCleared(ActiveIndex, "캉 (II) 격파");
                    return;
                }
                KangEnterWrath("캉 (II)");
                return;
            }
            Win("캉 (III)을(를) 쓰러뜨렸습니다!");
        }

        // ══════════════════════════════════════════════ 캉의 전투 규칙

        /// <summary>캉 (I)·(III) — 공격할 때 위협 1 또는 공격 +2.</summary>
        public int V192KangAttackChoice()
        {
            if (Villain == null) return 0;
            string code = Villain.Def.Code;
            if (code != "11001" && code != "11006" && code != "11034" && code != "11039") return 0;
            var p = new ChoicePrompt
            {
                Title = Villain.Def.Ko,
                Message = "캉이 공격합니다. 메인 음모에 위협 1을 놓거나, 이번 공격에 공격 +2를 줄 수 있습니다.",
                PreviewCode = code,
                Mode = ChoiceMode.Dialog,
                Cancelable = false
            };
            p.Add("메인 음모에 위협 1");
            p.Add("이번 공격 공격 +2");
            if (Choose(p) == 0)
            {
                Say("캉: 메인 음모에 위협 1을 놓습니다.");
                PlaceThreat(MainScheme, 1, "캉");
                return 0;
            }
            Say("캉: 이번 공격에 공격 +2");
            return 2;
        }

        /// <summary>캉이 피해를 받지 않는 경우 — 캉의 지배 · 인모투스(하수인).</summary>
        public bool V192KangDamageImmune(Card target)
        {
            if (target == null || Villain == null) return false;
            // 구간12 판단5(사용자 결정) — 캉의 지배 면역은 하수인 캉 (시간의 지배자) 11047에도 적용한다.
            bool isKang = target == Villain
                || (target.Def != null && target.Def.Code == "11047" && Minions.Contains(target));
            if (!isKang) return false;
            if (SideSchemes.Any(s => s.Def.Code == "11023"))
            {
                Say("캉의 지배: 캉은 피해를 받지 않습니다.");
                return true;
            }
            if (target == Villain && (Villain.Def.Code == "11002" || Villain.Def.Code == "11035") && Minions.Any(m => !KangTimeSplit || m.EngagedWith == null || KangSameZone(m.EngagedWith, Active)))
            {
                Say("인모투스: 하수인이 플레이 영역에 있어 피해를 받지 않습니다.");
                return true;
            }
            return false;
        }

        /// <summary>라마-투트 — 의무 카드 1장마다 공격 +1.</summary>
        private int V192KangAtkBonus()
        {
            if (Villain == null) return 0;
            if (Villain.Def.Code == "11004" || Villain.Def.Code == "11037")
                return Players.Where(p => KangSameZone(p, Active)).SelectMany(p => p.Play).Count(c => c.Def.Kind == CardType.Obligation);
            return 0;
        }

        /// <summary>스칼렛 센추리온 — 공격이 관통을 얻는다.</summary>
        private bool V192KangPiercing()
        {
            return Villain != null && (Villain.Def.Code == "11005" || Villain.Def.Code == "11038");
        }

        /// <summary>시간 방패(11014) — 캉이 공격받을 때 피해를 모두 막고 공격자에게 1.</summary>
        public bool V192TemporalShield(Card attacker, Card target)
        {
            if (target == null || Villain == null || target != Villain) return false;
            Card shield = Villain.Attachments.FirstOrDefault(a => a.Def.Code == "11014");
            if (shield == null) return false;
            Villain.Attachments.Remove(shield);
            shield.Host = null;
            ToEncounterDiscard(shield);
            Say("시간 방패: 이 공격의 피해를 모두 방지하고 공격한 캐릭터에게 피해 1");
            Ui.Animate(AnimKind.Banner, null, "시간 방패!");
            if (attacker != null) DealDamage(attacker, 1, false, "시간 방패");
            return true;
        }

        /// <summary>
        /// 시간 속에 얼어붙다(11016) — 장착된 캐릭터가 준비하려 할 때, 대신 이 카드를 버린다.
        /// v3.15.10 — 준비 **전에** 불려야 한다(전에는 준비 뒤에 불러 자기 가드에 걸려 즉시 반환했다).
        /// 실제로 준비를 막았으면 true.
        /// </summary>
        public bool V192FrozenInTime()
        {
            if (Identity == null) return false;
            Card frozen = Identity.Attachments.FirstOrDefault(a => a.Def != null && a.Def.Code == "11016");
            if (frozen == null) return false;
            if (!Identity.Exhausted) return false;
            Identity.Attachments.Remove(frozen);
            frozen.Host = null;
            ToEncounterDiscard(frozen);
            Say("시간 속에 얼어붙다: 준비하는 대신 이 카드를 버립니다.");
            Ui.Animate(AnimKind.Banner, null, "얼어붙다!");
            return true;
        }

        // ══════════════════════════════════════════════ 조우 카드 처리

        /// <summary>캉 시나리오 조우 카드의 '공개될 때' — 처리했으면 true.</summary>
        public bool ResolveV192Encounter(Card c, bool before)
        {
            // v2.5 — 본문은 카드 핸들러(`Cards/Handlers/KangHandlers.cs`, Pack = "kang")로 옮겼다.
            //   배반은 공개 즉시(ResolveTreachery 대신), 하수인·부가 음모는 필드에 놓인 뒤에 부른다.
            if (c == null || before || c.Def == null) return false;
            if (Cards.CardSystem.TryTreachery(this, c, "kang")) return true;
            if (c.Def.Kind == CardType.Minion) return Cards.CardSystem.TryMinionEnter(this, c, "kang");
            if (c.Def.Kind == CardType.SideScheme) return Cards.CardSystem.TrySideSchemeEnter(this, c, "kang");
            return false;
        }


        /// <summary>캉 조우 카드의 ★ 부스트 효과.</summary>
        public bool ResolveV192Boost(Card b, bool attackDealtDamage)
        {
            if (b == null) return false;
            switch (b.Def.Code)
            {
                case "11016": // 시간 속에 얼어붙다 — 내 아이덴티티에 장착
                {
                    if (Identity.Attachments.Any(a => a.Def.Code == "11016")) return true;
                    b.Zone = Zone.Play;
                    b.Host = Identity;
                    Identity.Attachments.Add(b);
                    b.Host = Identity;
                    Say("시간 속에 얼어붙다: 내 아이덴티티에 장착합니다.");
                    return true;
                }
                case "11017": // 매크로봇
                    if (Villain != null) AddStatus(Villain, Status.Tough, "강인함");
                    return true;
                case "11022": // 오염된 시간의 흐름 — 인쇄된 ★ 효과가 없다(공개 효과만 있다).
                    return false;
                case "11028": // 시간 여행 전술 — 의무 카드당 부스트 (아이콘은 이미 계산)
                    return true;
                case "11030": // 고대 전사
                    AddStatus(Identity, Status.Stunned, "기절");
                    return true;
                case "11040": // 아포크리푸스 — 캐릭터 소진 + 부스트 1장 추가(추가는 뽑을 때 처리)
                {
                    // 구간12 판단2 — 준비된 조종 캐릭터만 후보(소진된 아이덴티티 제외), 강제 선택 취소 불가.
                    //   후보가 없으면 소진 없이 끝난다(추가 부스트 카드는 뽑을 때 이미 처리).
                    var cands = new List<Card>();
                    if (Identity != null && !Identity.Exhausted) cands.Add(Identity);
                    cands.AddRange(Play.Where(x => x.Def.Kind == CardType.Ally && !x.Exhausted));
                    if (cands.Count == 0)
                    {
                        Say("아포크리푸스 (부스트): 소진할 준비된 캐릭터가 없습니다.");
                        return true;
                    }
                    Card t = cands.Count == 1 ? cands[0] : PickCharacter("아포크리푸스 (부스트)", cands, true) ?? cands[0];
                    t.Exhausted = true;
                    return true;
                }
                case "11041": // 데스헌트 9000 — "Give this enemy a tough status card" (활성화한 적)
                {
                    Card enemy = BoostActivatingEnemy ?? Villain;
                    if (enemy != null) AddStatus(enemy, Status.Tough, "강인함");
                    return true;
                }
                case "11042": // 라스턴 경
                    HitIdentity(1, "라스턴 경 (부스트)");
                    return true;
                case "11043": // 터미네이트릭스 — 부스트 카드 2장 추가는 뽑을 때 처리한다.
                    return true;
                case "11044": // 와일드런
                {
                    if (Hand.Count > 0)
                    {
                        Card lost = Hand[Rng.Next(Hand.Count)];
                        DiscardFromHand(lost, "와일드런 (부스트)");
                    }
                    return true;
                }
                case "11048": // 시간 전이 병사 — 조우 카드 1장을 뒷면으로 받는다(쇄도가 아니다).
                    Wave3GiveFacedownEncounter(Active, "시간 전이 병사");
                    return true;
                case "14028": // v3.15.10 — 지진 ★부스트: 육체 자원 2개를 소모하거나 아이덴티티를 소진한다.
                    // 웨이브2 결정(49) — "your identity"는 활성화 대상(Active) 기준으로 유지.
                {
                    // 웨이브2 재검사 — 낼 수 없는 자원/이미 소진된 아이덴티티 선택지는
                    // 아무 효과가 없어 고를 수 없다. 둘 다 불가하면 아무 일도 없다.
                    bool canPay = BuildPaymentOptions(null)
                        .Where(o => o.Type == "physical" || o.Type == "wild")
                        .Sum(o => o.Value) >= 2;
                    bool canExhaust = Identity != null && !Identity.Exhausted;
                    if (!canPay && !canExhaust)
                    {
                        Say("지진(부스트): 육체 자원 2개도 낼 수 없고 아이덴티티도 이미 소진되어 아무 일도 일어나지 않습니다.");
                        return true;
                    }
                    for (int attempt = 0; attempt < 10; attempt++)
                    {
                        var p = new ChoicePrompt
                        {
                            Title = "지진 (★부스트)",
                            Message = "육체 [physical] 자원 2개를 소모하거나, 아이덴티티를 소진합니다.",
                            PreviewCode = "14028",
                            Cancelable = false
                        };
                        p.Add("육체 자원 2개를 소모한다", null,
                            canPay ? null : "육체 자원이 부족해 고를 수 없습니다", canPay);
                        p.Add("아이덴티티를 소진한다", null,
                            canExhaust ? null : "이미 소진되어 고를 수 없습니다", canExhaust);
                        int pick = Choose(p);
                        if (pick == 1 && canExhaust)
                        {
                            Identity.Exhausted = true;
                            Say("지진(부스트): 아이덴티티를 소진합니다.");
                            return true;
                        }
                        if (pick == 0 && canPay && V192PayNeed("지진 (★부스트)", "pp", b))
                            return true;
                        // 결제 취소 등으로 해결되지 않았으면 다시 고른다(강제 선택).
                    }
                    if (canExhaust)
                    {
                        Identity.Exhausted = true;
                        Say("지진(부스트): 아이덴티티를 소진합니다.");
                    }
                    return true;
                }
            }
            return false;
        }

        // ══════════════════════════════════════════════ 부스트 아이콘 조작 (스칼렛 위치)

        /// <summary>
        /// 부스트 아이콘 계산 — 혼돈 통제(15001a) · 스칼렛 위치의 문장(15009) · 다음 진화(15024) · 시간 여행 전술(11028).
        /// </summary>
        public int V192BoostCounting(int icons, List<Card> cards)
        {
            if (cards == null || cards.Count == 0) return icons;
            // 다음 진화 — 모든 조우 카드의 부스트 아이콘 +1 (본문 무효면 없음)
            if (SideSchemes.Any(s => s.Def.Code == "15024" && !IsTextBlanked(s))) icons += cards.Count;
            // 시간 여행 전술 — 내 의무 카드 1장마다 +1
            // 구간12 근사2 — 부스트 ★도 본문과 같이 장착 의무까지 센다.
            int obligations = Play.Count(c => c.Def.Kind == CardType.Obligation)
                + (Identity != null ? Identity.Attachments.Count(c => c.Def.Kind == CardType.Obligation) : 0);
            if (obligations > 0 && cards.Any(c => c.Def.Code == "11028")) icons += obligations;
            // 웨이브2 재검사 — 문장(15009)은 Interrupt라 형태 무관, 조종자 기준이다.
            // 혼돈 통제(15001a)는 히어로 능력이라 스칼렛 위치 플레이어가 히어로 형태일 때만.
            // 2인에서 부스트 대상이 다른 플레이어여도 각 능력은 소유자 기준으로 제시한다.
            {
                PlayerState crestOwner = Players.FirstOrDefault(pl => !pl.Defeated
                    && pl.Play.Any(c => c.Def.Code == "15009" && !c.Exhausted && !IsTextBlanked(c)));
                PlayerState swPlayer = Players.FirstOrDefault(pl => !pl.Defeated
                    && pl.Form == Form.Hero && pl.HeroIs("15001a")
                    && pl.Identity != null && !IsTextBlanked(pl.Identity));   // 구간14 — 본문 무효면 혼돈 통제 없음
                Card crest = crestOwner != null
                    ? crestOwner.Play.FirstOrDefault(c => c.Def.Code == "15009" && !c.Exhausted) : null;
                if (crest != null)
                {
                    var pc = new ChoicePrompt
                    {
                        Title = "스칼렛 위치의 문장",
                        Message = $"부스트 아이콘 {icons}개 — 문장을 소진해 1 늘리거나 줄일까요?",
                        PreviewCode = "15009",
                        Mode = ChoiceMode.Interrupt,
                        CancelLabel = "넘어간다"
                    };
                    pc.Add("1 늘린다");
                    pc.Add("1 줄인다");
                    int i = Choose(pc);
                    if (i == 0) { crest.Exhausted = true; icons += 1; Say("스칼렛 위치의 문장: 부스트 아이콘 +1"); }
                    else if (i == 1) { crest.Exhausted = true; icons = Math.Max(0, icons - 1); Say("스칼렛 위치의 문장: 부스트 아이콘 -1"); }
                }
                // 혼돈 통제 — 페이즈당 1회, 조우 덱 맨 위 카드의 아이콘 수로 대신 센다
                // v3.15.17 — Limit once per 공용 게이트로 이관(RRG p.26-27). 옛 V192PhaseUsed 공용 bool 은
                //   초고속·혼돈 통제·퀵실버(동료)가 공유해 서로를 막았으나, 원문은 능력별·인스턴스별 한도라
                //   각자 따로 센다. 플래그 쓰기는 골든·테스트 호환용으로만 남긴다.
                if (swPlayer != null && LimitUsage.CanUse(Cards.LimitRegistry.ForAbility("15001a", "chaos-control"), swPlayer.Identity, swPlayer) && !GameEnded)
                {
                    var p2 = new ChoicePrompt
                    {
                        Title = "혼돈 통제",
                        Message = $"부스트 아이콘 {icons}개 — 조우 덱 맨 위 카드를 버리고 그 카드의 아이콘 수로 대신 셀까요?",
                        PreviewCode = "15001a",
                        Mode = ChoiceMode.Interrupt,
                        CancelLabel = "넘어간다"
                    };
                    p2.Add("혼돈 통제를 쓴다");
                    if (Choose(p2) == 0)
                    {
                        LimitUsage.TryConsume(Cards.LimitRegistry.ForAbility("15001a", "chaos-control"), swPlayer.Identity, swPlayer);
                        V192PhaseUsed = true;
                        // 웨이브2 결정(50) — 원문은 "조우 카드 한 장"의 아이콘 수 교체다.
                        //   부스트 카드가 여러 장이면 어느 카드의 아이콘을 교체할지 고른다.
                        //   합계 전체를 버린 카드 아이콘으로 바꾸지 않고, 고른 카드의 인쇄
                        //   아이콘만 빼고 버린 카드 아이콘을 더한다(증폭·다음 진화 등 다른
                        //   보정은 그대로 둔다).
                        Card chosen = cards[0];
                        if (cards.Count > 1)
                        {
                            var pc2 = new ChoicePrompt
                            {
                                Title = "혼돈 통제 — 교체할 부스트 카드",
                                Message = "어느 부스트 카드의 아이콘 수를 대신 셀까요?",
                                PreviewCode = "15001a",
                                Mode = ChoiceMode.Interrupt,
                                Cancelable = false
                            };
                            foreach (Card bc in cards)
                                pc2.Add($"{bc.Name} (부스트 아이콘 {bc.Def.Boost}개)", bc);
                            int ci = Choose(pc2);
                            if (ci >= 0 && ci < cards.Count) chosen = cards[ci];
                        }
                        Card c2;
                        // 구간14 — 대체 카드의 인쇄 아이콘만 받는다. 다음 진화 등 보정은
                        //   원래 합계에 이미 들어 있어 여기서 또 걸면 이중 계산이다.
                        int n = V192DiscardTopBoost(out c2, false);
                        int replaced = icons - chosen.Def.Boost + n;
                        Say($"혼돈 통제: '{chosen.Name}'의 부스트 아이콘 {chosen.Def.Boost} → {n} (합계 {icons} → {Math.Max(0, replaced)})");
                        icons = Math.Max(0, replaced);
                        Ui.Animate(AnimKind.Banner, null, "혼돈 통제!");
                    }
                }
            }
            return Math.Max(0, icons);
        }

        /// <summary>시간적 하수인·캉 (시간의 지배자)의 악당(Villainous) 여부.</summary>
        private bool V192IsVillainous(Card m)
        {
            return m != null && (m.Def.Code == "11041" || m.Def.Code == "11047" ||
                m.Def.Code == "16075" || m.Def.Code == "16183" ||
                m.Def.Code == "24065" || m.Def.Code == "24066" || m.Def.Code == "24067" || m.Def.Code == "24068");   // v3.1 렉킹 크루 (모듈러)
        }
    }
}
