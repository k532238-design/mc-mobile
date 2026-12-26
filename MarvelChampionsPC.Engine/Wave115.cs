using System;
using System.Collections.Generic;
using System.Linq;

namespace MarvelChampionsPC.Engine
{
    /// <summary>
    /// Wave 11 구간 E — 루크 케이지 영웅 팩(코드 62, 팩 luke_cage) 공용 상태·수치·반응 훅.
    /// 카드별 효과는 Wave115Cards.cs, 등록은 Cards/Handlers/Wave115Handlers.cs.
    /// 데이터는 tools/wave11_62_fragment.json 조각으로 병합한다(cards.json 직접 편집 금지 구간).
    ///
    /// 핵심 메커니즘: 깨지지 않는 피부 — 루크 케이지(62001a/b)는 강인함 상태 카드를
    /// 원하는 만큼 가질 수 있고, 그에 대한 공격은 관통을 잃는다. 히어로 면 강제 반응:
    /// 강인함이 버려진 뒤 방지 불가 피해 1점(강인함 무시).
    ///
    /// ── 공용 파일 훅 호출 지점 (중앙 병합 담당) ──
    ///  1. Wave6.cs W6ToughMax: 루크 케이지 아이덴티티(62001a/b)면 int.MaxValue
    ///     (W115ToughMax(c) 가 판정 제공 — AddStatus 다중 강인함 경로가 이 값을 쓴다).
    ///     V35.cs StripTough 두 분기(W6OnToughDiscarded 옆): W115OnToughDiscarded(target);
    ///     // 루크 강제 반응(방지 불가 1) · 포그웰 체육관(62007) · 파워 맨(62011)
    ///  2. VillainPhase.cs StrikeTarget 관통 판정(W103AttackLosesPiercing 옆):
    ///                                                  && !W115AttackLosesPiercing(target)
    ///     VillainPhase.cs StrikeTarget 시작:          W115AugmentedJaws(attacker, target);
    ///     // 강화된 턱(62031) 강제 난입 — 대상의 강인함 전부 버리기
    ///     VillainPhase.cs 동료 방어 분기(StrikeTarget 앞, excess 계산 전):
    ///                                                  amount = W115IronFistPrevent(ally, amount);
    ///     VillainPhase.cs AfterHeroDefended 말미:      W115AfterHeroDefended(attacker);
    ///     // 맞서다(62015) 히어로 반응 제시
    ///     VillainPhase.cs AttackPlayer 말미(W106AfterEnemyAttack 옆):
    ///                                                  W115AfterVillainAttacksYou(src, targetedAlly);
    ///     // 헐크(62020) 분노 카운터
    ///     VillainPhase.cs 하수인 공격 뒤(W101AfterMinionAttack 옆 2곳):
    ///                                                  W115AfterMinionAttack(minion);
    ///     // 코튼마우스(62029) 같은 캐릭터 2번 추가 공격(단계당 1회)
    ///     VillainPhase.cs 하수인 암약 뒤(W106AfterMinionSchemes 옆):
    ///                                                  W115AfterMinionSchemes(minion);
    ///     // 아스프(62032) ★강제 반응 — 기절
    ///     VillainPhase.cs EndOfPlayerPhase 시작:       W115EndOfPlayerPhase();
    ///     // 내상(62028) 강제 반응 — 방지 불가 피해 3
    ///     단계 종료(EndOfPlayerPhase 말미 + EndOfVillainPhase, W105EndOfPhase 옆 2곳):
    ///                                                  W115EndOfPhase();
    ///     // 맞서다 보정 해제 · 단계당 1회 제한(일상 행동·코튼마우스) 초기화
    ///  3. Players.cs HeroRetaliate:                   + G.W115HeroRetaliateBonus(this); // 메탈 브레이서(62010)
    ///     PlayerActions.cs AllyAtkBonus/AllyThwBonus 말미:
    ///                                                  v += W115AllyAtkBonus(ally); / v += W115AllyThwBonus(ally);
    ///     // 제시카 존스(62002) 저지 · 미스티 나이트(62013) · 헐크(62020) 분노 · 의로운 목적(62019)
    ///     Players.cs HeroAtk/HeroThw 말미:             v += G.W115HeroStatBonus(this, true/false);
    ///     // 의로운 목적(62019) — 남은 체력 정확히 1인 캐릭터
    ///     Game.cs RecalcIdentity 체력 합산:            hp += W115HeroHpBonus(Active); // 검은 띠(62037) +1
    ///     (동료 체력은 Card.MaxHp 장착물 합산에 62037 +1 추가 — Core.cs MaxHp)
    ///  4. PlayerActions.cs ComputeCost:                if (def != null) c -= W115CostReduction(def);
    ///     // "스위트 크리스마스!"(62006) 강인함마다 -1
    ///     PlayerActions.cs HeroSpecial/AlterEgoSpecial:
    ///                                                  if (W115HeroSpecial()) return;
    ///                                                  if (W115AlterEgoSpecial()) return;
    ///     // 일상 행동 — 버스타인 프로세스 찾기(단계당 1회)
    ///     PlayerActions.cs Recover 말미(W72AfterRecover 옆): W115AfterRecover();
    ///     // 내상(62028) 일상 반응 제거 · 단단해지기(62036) 반응
    ///     PlayerActions.cs StrikeAndRetaliate 시작:    W115WhenAttacked(attacker, target);
    ///     // 사이드와인더(62033) 강제 난입
    ///     PlayerActions.cs StrikeAndRetaliate 피해 보정(W63ExploitWeaknessBonus 옆):
    ///                                                  amount += W115CruisinBonus(target);
    ///                                                  if (W115CruisinOverkill(target)) overkill = true;
    ///     // 매를 벌다(62009) 공격 피해 +2·압살
    ///     PlayerActions.cs HeroAttackTarget/AllyAttack 대상 확정 뒤:
    ///                                                  if (W115CannotBeAttacked(target)) { Say(...); Ui.Sound(SoundKind.Deny); return; }
    ///     // 독기 어린 속삭임(62030) — [[서펜트 소사이어티]] 하수인 공격 불가
    ///     PlayerActions.cs InterruptOnly 집합에 추가:  없음(맞서다는 방어 뒤 반응 창에서 직접 해결)
    ///     PlayerActions.cs RequiresHero 집합에 추가:
    ///       "62003","62004","62005","62006","62015","62023","62024","62034","62035"
    ///     Duo.cs AnyPlayerControlCodes에 추가:         "62019" (의로운 목적 — 아무 플레이어 조종)
    ///     PlayerActions.cs 자원 소비 뒤 반응(W104ResourceUsed 옆):
    ///                                                  W115AfterResourceSpent(o.Card); // 혁신(62016)
    ///     Wave5Final.cs W5FDoubleWildForPlaying 지휘의 힘 목록에 "62017" 추가.
    ///  5. Game.cs DealDamage 피해 적용 직전(W105ReduceDamage 옆):
    ///                                                  amount = W115ReduceDamage(target, amount);
    ///     // 메탈 브레이서(62010) 히어로 난입 — 소진해 피해 1 감소
    ///     Game.cs DefeatAlly 시작:                     if (W115ValkyrieSave(ally)) return;
    ///     // 발키리(62014) 난입 — 다른 동료 격파 대체
    ///  6. Encounter.cs ResolveObligation:              if (W115ResolveObligation(c)) { Ui.Refresh(); return; } // 내상(62028)
    ///     Encounter.cs 부가 음모 시작 위협 표:          62030 per = 3 (독기 어린 속삭임, 실물 3[per_hero])
    ///     tools/audit_registry.json: 62030 인당 분류 등록(검사기).
    ///  7. Core.cs PackOwner "62" → "luke-cage" · Ui/Menu.cs 팩명 luke_cage/luke-cage
    ///     Deck.cs TeamUpPairs에 추가: 62023 → { "iron-fist", "luke-cage" },
    ///       62024 → { "jessica-jones", "luke-cage" } (TeamUpNames도 함께).
    ///       ※ 아이언 피스트·제시카 존스 영웅 키는 해당 구간 확정 키로 맞출 것.
    ///     Game.cs TraitNameKo: "Martial Artist" → "무술가", "Maxim" → "격언" 추가.
    /// </summary>
    public sealed partial class Game
    {
        // ══════════════════════════════════════════════ 판정

        public bool W115IsLukeCage(PlayerState p) =>
            p != null && p.HeroDef != null && p.HeroDef.Code == "62001a";

        public static bool W115Code(Card c, string code) =>
            c != null && c.Def != null && c.Def.Code == code;

        public static bool W115IsLukeIdentity(Card c) =>
            c != null && c.Def != null && (c.Def.Code == "62001a" || c.Def.Code == "62001b");

        /// <summary>강인함 상태 카드 장수(플래그만 있으면 1장).</summary>
        public static int W115ToughCount(Card c) =>
            c == null || !c.Tough ? 0 : Math.Max(1, c.ToughCards);

        /// <summary>강인함 최대 장수 — 루크 케이지는 원하는 만큼(W6ToughMax 훅).</summary>
        public int W115ToughMax(Card c) =>
            W115IsLukeIdentity(c) && !IsTextBlanked(c) ? int.MaxValue : 1;

        /// <summary>선택 반응 창 — 쓰면 true.</summary>
        public bool W115Ask(string title, string message, string code, string useLabel)
        {
            if (GameEnded) return false;
            var p = new ChoicePrompt
            {
                Title = title,
                Message = message,
                PreviewCode = code,
                CancelLabel = "넘어간다"
            };
            p.Add(useLabel);
            return Choose(p) == 0;
        }

        /// <summary>강인함 상태 카드를 n장 준다(루크는 다중 보유).</summary>
        public void W115GiveTough(Card target, int n, string source)
        {
            if (target == null || n <= 0) return;
            for (int i = 0; i < n && !GameEnded; i++)
                AddStatus(target, Status.Tough, "강인함");
            Say(source + ": " + target.Name + "에게 강인함 상태 카드를 줍니다. (총 " +
                W115ToughCount(target) + "장)");
            Ui.Refresh();
        }

        /// <summary>
        /// 방지할 수 없는 피해 — 강인함을 무시한다(버리지도 않는다).
        /// 강인함을 잠시 걷어 DealDamage를 태우고 되돌린다(격파 판정·연출 재사용).
        /// 메탈 브레이서 등 우리 난입은 W115UnpreventableGuard로 막는다.
        /// </summary>
        public bool W115UnpreventableGuard;

        public void W115UnpreventableDamage(Card target, int amount, string source)
        {
            if (target == null || amount <= 0 || GameEnded) return;
            int tough = W115ToughCount(target);
            if (tough > 0)
            {
                target.ToughCards = 0;
                target.Status &= ~Status.Tough;
            }
            W115UnpreventableGuard = true;
            try { DealDamage(target, amount, false, source); }
            finally { W115UnpreventableGuard = false; }
            if (tough > 0 && !GameEnded)
            {
                // 피해 해결 중 새로 얻은 강인함이 있으면 원래 장수에 더한다.
                int gained = W115ToughCount(target);
                target.ToughCards = tough + gained;
                target.Status |= Status.Tough;
            }
            Ui.Refresh();
        }

        // ══════════════════════════════════════════════ 아이덴티티 행동

        /// <summary>단계당 1회 제한(일상 행동) 사용 기록 — 단계 종료에 비운다.</summary>
        public readonly HashSet<PlayerState> W115AlterActionUsed = new HashSet<PlayerState>();

        /// <summary>히어로 면은 강제 반응만 있어 직접 행동이 없다.</summary>
        public bool W115HeroSpecial()
        {
            if (!W115IsLukeCage(Active)) return false;
            Say("루크 케이지: 강인함 상태 카드를 원하는 만큼 가질 수 있고, 강인함이 버려지면 방지할 수 없는 피해 1점을 받습니다. (강제 반응)");
            return true;
        }

        /// <summary>일상 행동 — 덱·버린 더미에서 버스타인 프로세스를 찾아 손에 넣는다(단계당 1회).</summary>
        public bool W115AlterEgoSpecial()
        {
            if (!W115IsLukeCage(Active)) return false;
            if (Form != Form.AlterEgo)
            {
                Say("루크 케이지: 일상 형태에서만 버스타인 프로세스를 찾을 수 있습니다.");
                Ui.Sound(SoundKind.Deny);
                return true;
            }
            if (Identity != null && IsTextBlanked(Identity))
            {
                Say("루크 케이지: 아이덴티티 본문이 무효입니다.");
                Ui.Sound(SoundKind.Deny);
                return true;
            }
            if (W115AlterActionUsed.Contains(Active))
            {
                Say("루크 케이지: 이 행동은 단계마다 1회만 사용할 수 있습니다.");
                Ui.Sound(SoundKind.Deny);
                return true;
            }
            W115AlterActionUsed.Add(Active);
            Card found = Deck.FirstOrDefault(c => W115Code(c, "62008")) ??
                         Discard.FirstOrDefault(c => W115Code(c, "62008"));
            if (found == null)
            {
                Say("루크 케이지: 덱과 버린 더미에 버스타인 프로세스가 없습니다.");
                Shuffle(Deck);
                Ui.Refresh();
                return true;
            }
            Deck.Remove(found);
            Discard.Remove(found);
            ResetCard(found);
            found.Zone = Zone.Hand;
            EnterHand(Active, found);
            Shuffle(Deck);
            Say("루크 케이지: 버스타인 프로세스를 찾아 손에 넣습니다. (덱을 섞습니다)");
            Ui.Refresh();
            return true;
        }

        // ══════════════════════════════════════════════ 강인함 버림 반응

        /// <summary>
        /// 강인함 상태 카드가 1장 버려진 뒤 — 루크 강제 반응 · 포그웰 체육관 · 파워 맨.
        /// StripTough에서 부른다(피해 방지·비용 버리기·강화 턱 등 모든 버림 경로).
        /// </summary>
        public void W115OnToughDiscarded(Card target)
        {
            if (GameEnded || target == null) return;
            PlayerState owner = Players.FirstOrDefault(pl => pl != null && pl.Identity == target);
            // 루크 케이지 히어로 면 강제 반응 — 방지 불가 피해 1점(강인함 무시).
            if (owner != null && W115IsLukeCage(owner) && owner.Form == Form.Hero &&
                !IsTextBlanked(target))
            {
                Say("깨지지 않는 피부: 강인함 상태 카드가 버려져 방지할 수 없는 피해 1점을 받습니다. (강제 반응)");
                W115UnpreventableDamage(target, 1, "깨지지 않는 피부");
                if (GameEnded) return;
            }
            // 포그웰 체육관(62007) — [[디펜더]] 캐릭터의 강인함이 버려지면 소진해 준비.
            if (HasTrait(target, "Defender") && !IsTextBlanked(target))
            {
                foreach (PlayerState gymOwner in PlayersInPlayerOrder().Where(p => p != null && !p.Defeated).ToList())
                {
                    Card gym = gymOwner.Play.FirstOrDefault(c => W115Code(c, "62007") &&
                                                                 !c.Exhausted && !IsTextBlanked(c));
                    if (gym == null || !target.Exhausted) continue;
                    using (As(gymOwner))
                    {
                        if (!W115Ask("포그웰 체육관",
                                target.Name + "에게서 강인함 상태 카드가 버려졌습니다. 포그웰 체육관을 소진해 그 캐릭터를 준비시킬까요?",
                                "62007", "준비시킨다"))
                            continue;
                        gym.Exhausted = true;
                        Say("포그웰 체육관: " + Josa.Eul(target.Name) + " 준비시킵니다.");
                        TryReady(target, "포그웰 체육관", gymOwner);
                    }
                    if (GameEnded) return;
                }
            }
            // 파워 맨(62011) — 히어로 반응: 소진해 카드 1장 뽑기.
            if (owner != null && W115IsLukeCage(owner) && owner.Form == Form.Hero)
            {
                Card powerMan = owner.Play.FirstOrDefault(c => W115Code(c, "62011") &&
                                                               !c.Exhausted && !IsTextBlanked(c));
                if (powerMan != null)
                {
                    using (As(owner))
                    {
                        if (W115Ask("파워 맨",
                                "루크 케이지에게서 강인함 상태 카드가 버려졌습니다. 파워 맨을 소진해 카드 1장을 뽑을까요?",
                                "62011", "뽑는다"))
                        {
                            powerMan.Exhausted = true;
                            Say("파워 맨: 카드 1장을 뽑습니다.");
                            DrawToHand(1);
                        }
                    }
                }
            }
            Ui.Refresh();
        }

        /// <summary>루크 케이지에 대한 공격은 관통을 잃는다(양면 공통).</summary>
        public bool W115AttackLosesPiercing(Card target) =>
            W115IsLukeIdentity(target) && !IsTextBlanked(target);

        // ══════════════════════════════════════════════ 수치 보정

        /// <summary>메탈 브레이서(62010) — 루크 케이지 보복 1(장착 사본마다).</summary>
        public int W115HeroRetaliateBonus(PlayerState player)
        {
            if (!W115IsLukeCage(player) || player.Form != Form.Hero) return 0;
            return player.Play.Count(c => W115Code(c, "62010") && !IsTextBlanked(c));
        }

        /// <summary>의로운 목적(62019) — 남은 체력이 정확히 1인 조종 캐릭터 +2/+2.</summary>
        public bool W115RighteousBonus(Card character, PlayerState controller)
        {
            if (character == null || controller == null) return false;
            if (character.MaxHp - character.Damage != 1) return false;
            return controller.Play.Any(c => W115Code(c, "62019") && !IsTextBlanked(c));
        }

        public int W115HeroStatBonus(PlayerState player, bool attack)
        {
            if (player == null || player.Identity == null || player.Form != Form.Hero) return 0;
            return W115RighteousBonus(player.Identity, player) ? 2 : 0;
        }

        /// <summary>검은 띠(62037) — 장착된 아이덴티티 최대 체력 +1.</summary>
        public int W115HeroHpBonus(PlayerState player)
        {
            if (player == null || player.Identity == null) return 0;
            return player.Identity.Attachments.Count(c => W115Code(c, "62037") && !IsTextBlanked(c));
        }

        public int W115AllyAtkBonus(Card ally)
        {
            if (ally == null || ally.Def == null) return 0;
            int v = 0;
            PlayerState controller = ControllerOf(ally) ?? ally.Owner ?? Active;
            if (!IsTextBlanked(ally))
            {
                if (W115Code(ally, "62013") && ally.Tough) v += 2;      // 미스티 나이트
                if (W115Code(ally, "62020")) v += ally.Counters;        // 헐크 분노 카운터
            }
            // 맞서다·의로운 목적은 동료 본문이 아니라 외부 효과라 본문 무효여도 남는다.
            if (AllPlay.Contains(ally)) v += W115TakeAStandAllies.Count(a => a == ally);
            if (W115RighteousBonus(ally, controller)) v += 2;
            return v;
        }

        public int W115AllyThwBonus(Card ally)
        {
            if (ally == null || ally.Def == null) return 0;
            int v = 0;
            PlayerState controller = ControllerOf(ally) ?? ally.Owner ?? Active;
            if (!IsTextBlanked(ally))
            {
                if (W115Code(ally, "62002") && controller != null && controller.Identity != null)
                    v += Math.Min(4, W115ToughCount(controller.Identity));  // 제시카 존스
                if (W115Code(ally, "62013") && ally.Tough) v += 2;          // 미스티 나이트
            }
            if (AllPlay.Contains(ally)) v += W115TakeAStandAllies.Count(a => a == ally); // 맞서다
            if (W115RighteousBonus(ally, controller)) v += 2;           // 의로운 목적
            return v;
        }

        /// <summary>"스위트 크리스마스!"(62006) — 강인함마다 비용 -1.</summary>
        public int W115CostReduction(CardDef def)
        {
            if (def == null || def.Code != "62006") return 0;
            if (!W115IsLukeCage(Active) || Identity == null) return 0;
            return W115ToughCount(Identity);
        }

        // ══════════════════════════════════════════════ 피해 난입 (메탈 브레이서)

        /// <summary>
        /// 메탈 브레이서(62010) 히어로 난입 — 루크 케이지에게 피해를 주려 할 때
        /// 소진해 1점 줄인다. 줄인 뒤 피해량을 돌려준다(DealDamage 적용 직전).
        /// 강인함이 먼저 막는 경로는 DealDamage 앞단에서 반환되므로 여기 닿지 않는다.
        /// </summary>
        public int W115ReduceDamage(Card target, int amount)
        {
            if (GameEnded || W115UnpreventableGuard || amount <= 0) return amount;
            if (!W115IsLukeIdentity(target)) return amount;
            PlayerState owner = Players.FirstOrDefault(pl => pl != null && pl.Identity == target);
            if (owner == null || owner.Form != Form.Hero) return amount;
            foreach (Card bracer in owner.Play.Where(c => W115Code(c, "62010") &&
                                                          !c.Exhausted && !IsTextBlanked(c)).ToList())
            {
                if (amount <= 0 || GameEnded) break;
                using (As(owner))
                {
                    if (!W115Ask("메탈 브레이서",
                            "루크 케이지가 피해 " + amount + "점을 받으려 합니다. 메탈 브레이서를 소진해 피해를 1점 줄일까요?",
                            "62010", "줄인다"))
                        continue;
                    bracer.Exhausted = true;
                    amount -= 1;
                    Say("메탈 브레이서: 받는 피해를 1점 줄입니다. (남은 피해 " + amount + "점)");
                }
            }
            return amount;
        }

        // ══════════════════════════════════════════════ 방어 반응 (아이언 피스트 · 맞서다)

        /// <summary>아이언 피스트(62012) 난입 — 방어할 때 공격 수치만큼 피해 방지.</summary>
        public int W115IronFistPrevent(Card ally, int amount)
        {
            if (!W115Code(ally, "62012") || IsTextBlanked(ally) || amount <= 0) return amount;
            int prevent = Math.Min(amount, AllyAtk(ally));
            if (prevent <= 0) return amount;
            PlayerState controller = ControllerOf(ally) ?? ally.Owner ?? Active;
            using (As(controller))
            {
                if (!W115Ask("아이언 피스트",
                        "아이언 피스트가 방어합니다. 이 공격의 피해를 공격 수치(" + prevent + ")만큼 방지할까요?",
                        "62012", "방지한다"))
                    return amount;
            }
            Say("아이언 피스트: 공격 피해 " + prevent + "점을 방지합니다. (남은 피해 " +
                (amount - prevent) + "점)");
            Ui.Refresh();
            return amount - prevent;
        }

        /// <summary>맞서다(62015)로 보정한 동료 — 플레이어 단계 끝에 되돌린다.</summary>
        public readonly List<Card> W115TakeAStandAllies = new List<Card>();

        /// <summary>맞서다(62015) 히어로 반응 — 히어로가 방어한 뒤 동료 전부 +1/+1.</summary>
        public void W115AfterHeroDefended(Card attacker)
        {
            if (GameEnded || Form != Form.Hero) return;
            Card card = Hand.FirstOrDefault(c => W115Code(c, "62015"));
            if (card == null) return;
            var allies = Play.Where(c => c != null && c.Def != null &&
                                         c.Def.Kind == CardType.Ally).ToList();
            if (allies.Count == 0) return;
            if (!W115Ask("맞서다",
                    "히어로가 방어했습니다. 맞서다를 내어 당신이 조종하는 각각의 동료에게 플레이어 단계가 끝날 때까지 저지 +1과 공격 +1을 줄까요?",
                    "62015", "사용한다"))
                return;
            int cost = ComputeCost(card.Def);
            if (cost > 0)
            {
                var req = new PaymentRequest
                {
                    Title = "맞서다", CardKo = card.Def.Ko,
                    Message = "비용 " + Josa.Eul(cost) + " 지불하세요.",
                    Card = card.Def, PlayingCard = card, Cost = cost
                };
                req.Options.AddRange(BuildPaymentOptions(card));
                PaymentResult pay = Ui.Pay(req);
                if (pay == null || pay.Cancelled) return;
                ApplyPayment(pay, cost, card);
            }
            else ConsumeOneShotDiscounts(card);
            DiscardFromHand(card, "맞서다");
            // TempAtk/TempThw는 라운드 끝에 공용으로 지워져 빌런 단계에 낸 맞서다가
            // 다음 플레이어 단계까지 가지 못한다. 목록 장수로 보정한다(중복 사용 시 중첩).
            foreach (Card ally in allies) W115TakeAStandAllies.Add(ally);
            Say("맞서다: 동료 " + allies.Count + "명은 플레이어 단계가 끝날 때까지 저지 +1과 공격 +1을 얻습니다.");
            Ui.Refresh();
        }

        // ══════════════════════════════════════════════ 동료 반응 (헐크 · 발키리)

        /// <summary>헐크(62020) 반응 — 빌런이 당신을 공격한 뒤 분노 카운터 1개.</summary>
        public void W115AfterVillainAttacksYou(Card attacker, Card targetedAlly)
        {
            if (GameEnded || attacker == null || attacker != Villain || targetedAlly != null) return;
            foreach (Card hulk in Play.Where(c => W115Code(c, "62020") && !IsTextBlanked(c)).ToList())
            {
                if (!W115Ask("헐크",
                        "빌런이 당신을 공격했습니다. 헐크에게 분노 카운터 1개를 놓을까요? (공격 +1)",
                        "62020", "놓는다"))
                    continue;
                hulk.Counters += 1;
                Say("헐크: 분노 카운터 1개를 놓습니다. (총 " + hulk.Counters + "개, 공격 +" +
                    hulk.Counters + ")");
            }
            Ui.Refresh();
        }

        /// <summary>
        /// 발키리(62014) 난입 — 다른 동료가 격파되려 할 때 발키리를 버려
        /// 대신 그 동료의 체력이 1 남을 때까지 치료한다. 처리했으면 true.
        /// </summary>
        public bool W115ValkyrieSave(Card ally)
        {
            if (GameEnded || ally == null || ally.Def == null) return false;
            if (ally.Def.Kind != CardType.Ally || W115Code(ally, "62014")) return false;
            foreach (PlayerState owner in PlayersInPlayerOrder().Where(p => p != null && !p.Defeated).ToList())
            {
                Card valkyrie = owner.Play.FirstOrDefault(c => W115Code(c, "62014") &&
                                                               c != ally && !IsTextBlanked(c));
                if (valkyrie == null) continue;
                using (As(owner))
                {
                    if (!W115Ask("발키리",
                            Josa.Iga(ally.Name) + " 격파되려 합니다. 발키리를 버려 대신 그 동료의 체력이 1 남을 때까지 치료할까요?",
                            "62014", "발키리를 버린다"))
                        continue;
                    // 대기 3번 — 발키리 버리기도 동료 이탈이라 초인 유괴가 먼저 끼워 넣는다.
                    if (!AllyLeavesPlay(valkyrie, "버린 더미"))
                    {
                        owner.Play.Remove(valkyrie);
                        foreach (Card a in valkyrie.Attachments.ToList()) DiscardFromPlay(a, "발키리");
                        valkyrie.Attachments.Clear();
                        ResetCard(valkyrie);
                        valkyrie.Zone = Zone.Discard;
                        owner.Discard.Add(valkyrie);
                    }
                    ally.Damage = Math.Max(0, ally.MaxHp - 1);
                    Say("발키리: 발키리를 버려 " + ally.Name + "의 체력이 1 남을 때까지 치료합니다.");
                    Ui.Refresh();
                    return true;
                }
            }
            return false;
        }

        // ══════════════════════════════════════════════ 자원 반응 (혁신)

        /// <summary>혁신(62016) 히어로 반응 — 소비한 뒤 조종 동료 피해 1 치료.</summary>
        public void W115AfterResourceSpent(Card card)
        {
            if (!W115Code(card, "62016") || GameEnded || Form != Form.Hero) return;
            // 정리1B A9 — 피해 입은 동료가 없어도 제시하고, 대상도 피해 0 동료 포함(21058 앞군 기준).
            if (!W115Ask("혁신",
                    "혁신을 소비했습니다. 당신이 조종하는 동료 하나의 피해 1점을 치료할까요?",
                    "62016", "치료한다"))
                return;
            Card ally = PickAlly("혁신 — 피해 1 치료", false);
            if (ally != null) Heal(ally, 1);
            Ui.Refresh();
        }

        // ══════════════════════════════════════════════ 회복 뒤 반응 (내상 · 단단해지기)

        /// <summary>
        /// 회복한 뒤 — 내상(62028) 일상 반응(게임에서 제거)과
        /// 단단해지기(62036) 반응(남은 체력 ≥ 기본 체력이면 소진해 강인함).
        /// Recover 말미에서 부른다(활성 플레이어 기준).
        /// </summary>
        public void W115AfterRecover(PlayerState owner = null)
        {
            if (GameEnded) return;
            owner = owner ?? Active;
            if (owner == null) return;
            using (As(owner))
            {
            Card injury = Play.FirstOrDefault(c => W115Code(c, "62028") && !IsTextBlanked(c));
            if (injury != null && Form == Form.AlterEgo)
            {
                if (W115Ask("내상",
                        "회복했습니다. 내상을 게임에서 제거할까요?",
                        "62028", "제거한다"))
                {
                    Play.Remove(injury);
                    ResetCard(injury);
                    injury.Zone = Zone.Removed;
                    Say("내상: 게임에서 제거합니다.");
                }
            }
            if (Identity != null && Identity.MaxHp - Identity.Damage >= Identity.Def.Hp)
            {
                foreach (Card toughen in Play.Where(c => W115Code(c, "62036") &&
                                                         !c.Exhausted && !IsTextBlanked(c)).ToList())
                {
                    if (!W115Ask("단단해지기",
                            "회복한 뒤 남은 체력이 기본 체력 이상입니다. 단단해지기를 소진해 아이덴티티에게 강인함 상태 카드 1장을 줄까요?",
                            "62036", "준다"))
                        continue;
                    toughen.Exhausted = true;
                    Say("단단해지기: 아이덴티티에게 강인함 상태 카드 1장을 줍니다.");
                    W115GiveTough(Identity, 1, "단단해지기");
                }
            }
            }
            Ui.Refresh();
        }

        // ══════════════════════════════════════════════ 의무 (내상)

        /// <summary>내상(62028) — 루크 케이지 플레이어에게 간다. 처리했으면 true.</summary>
        public bool W115ResolveObligation(Card c)
        {
            if (!W115Code(c, "62028")) return false;
            PlayerState luke = Players.FirstOrDefault(p => W115IsLukeCage(p) && !p.Defeated) ?? Active;
            c.Zone = Zone.Play;
            c.Owner = luke;
            if (!luke.Play.Contains(c)) luke.Play.Add(c);
            Say("내상: 루크 케이지 플레이어에게 갑니다. 플레이어 단계가 끝난 뒤 방지할 수 없는 피해 3점을 받습니다.");
            Ui.Refresh();
            return true;
        }

        /// <summary>플레이어 단계가 끝난 뒤 — 내상 강제 반응(방지 불가 피해 3, 강인함 무시).</summary>
        public void W115EndOfPlayerPhase()
        {
            if (GameEnded) return;
            foreach (PlayerState owner in PlayersInPlayerOrder().Where(p => p != null && !p.Defeated).ToList())
            {
                if (!owner.Play.Any(c => W115Code(c, "62028") && !IsTextBlanked(c))) continue;
                if (owner.Identity == null) continue;
                using (As(owner))
                {
                    Say("내상: 플레이어 단계가 끝나 방지할 수 없는 피해 3점을 받습니다. (강제 반응)");
                    W115UnpreventableDamage(owner.Identity, 3, "내상");
                }
                if (GameEnded) return;
            }
            Ui.Refresh();
        }

        /// <summary>단계 종료 정리 — 맞서다 보정 해제 · 단계당 1회 제한 초기화.</summary>
        public void W115EndOfPhase()
        {
            // 맞서다(62015)는 "플레이어 단계가 끝날 때까지" — 빌런 단계 끝에 지우면
            // 방어 반응으로 낸 보정이 플레이어 단계 전에 사라진다.
            if (Phase == Phase.Player) W115TakeAStandAllies.Clear();
            W115AlterActionUsed.Clear();
            W115CottonmouthUsed.Clear();
        }

        // ══════════════════════════════════════════════ 네메시스 (코튼마우스 · 아스프 · 사이드와인더 · 독기 어린 속삭임 · 강화된 턱)

        /// <summary>코튼마우스 단계당 1회 제한 사용 기록(인스턴스별).</summary>
        public readonly HashSet<Card> W115CottonmouthUsed = new HashSet<Card>();
        public bool W115CottonmouthExtra;

        /// <summary>
        /// 코튼마우스(62029) ★강제 반응 — 공격한 뒤 같은 캐릭터를 2번 추가로 공격한다.
        /// 추가 공격은 AttackPlayer로 처리한다(동료가 방어했으면 그 동료를 직접 공격,
        /// 그 외에는 아이덴티티 공격으로 방어 선언을 다시 받는다 — 근사, 보고 확인 필요).
        /// </summary>
        public void W115AfterMinionAttack(Card minion)
        {
            if (GameEnded || W115CottonmouthExtra) return;
            if (!W115Code(minion, "62029") || IsTextBlanked(minion)) return;
            if (!Minions.Contains(minion) || W115CottonmouthUsed.Contains(minion)) return;
            W115CottonmouthUsed.Add(minion);
            Card defender = LastDefender;
            // 구간64 P3 — 추가 공격 대상은 "같은 캐릭터"로 고정된다. 동료가
            // 방어해 그 동료가 대상이 됐으면, 추가 공격 도중 그 동료가
            // 격파돼 플레이를 떠나도 남은 공격이 아이덴티티로 향하지 않는다
            // (대상이 플레이에 없으면 그 공격은 성립하지 않는다).
            bool allyTargeted = defender != null && defender.Def != null &&
                                defender.Def.Kind == CardType.Ally && AllPlay.Contains(defender);
            int atk = MinionAtk(minion);   // 장착물·공용 보정 포함(기본값만 쓰면 강화된 턱 외 보정이 빠진다)
            Say("코튼마우스: 같은 캐릭터를 2번 추가로 공격합니다. (강제 반응)");
            W115CottonmouthExtra = true;
            try
            {
                for (int i = 0; i < 2 && !GameEnded && Minions.Contains(minion); i++)
                {
                    if (allyTargeted && !AllPlay.Contains(defender))
                    {
                        Say("코튼마우스: 같은 캐릭터가 플레이 영역에 없어 남은 추가 공격을 하지 않습니다.");
                        break;
                    }
                    AttackPlayer(atk, EnemyAttackHasOverkill(minion), false,
                        "코튼마우스 추가 공격 " + (i + 1), true, minion,
                        allyTargeted ? defender : null);
                }
            }
            finally { W115CottonmouthExtra = false; }
            Ui.Refresh();
        }

        /// <summary>아스프(62032) ★강제 반응 — 당신을 상대로 암약한 뒤 기절.</summary>
        public void W115AfterMinionSchemes(Card minion)
        {
            if (GameEnded || !W115Code(minion, "62032") || IsTextBlanked(minion)) return;
            if (Identity == null) return;
            Say("아스프: 당신을 상대로 암약해 당신은 기절 상태가 됩니다. (강제 반응)");
            AddStatus(Identity, Status.Stunned, "기절");
            Ui.Refresh();
        }

        /// <summary>
        /// 사이드와인더(62033) 강제 난입 — 공격받을 때 조우 덱 맨 위를 버리고,
        /// 부스트 능력이 있으면 사이드와인더를 공격한 플레이어에게 뒷면 조우 카드로 준다.
        /// StrikeAndRetaliate 시작에서 부른다(공격 이벤트 포함 — 근사).
        /// </summary>
        public void W115WhenAttacked(Card attacker, Card target)
        {
            if (GameEnded || !W115Code(target, "62033") || IsTextBlanked(target)) return;
            if (!Minions.Contains(target)) return;
            Card top = TopEncounter();
            if (top == null)
            {
                Say("사이드와인더: 조우 덱이 비어 있습니다. (강제 난입)");
                return;
            }
            bool hasBoost = HasStarBoostIcon(top.Def);   // 구간14 재검수 A ★ 판정 통일
            Say("사이드와인더: 조우 덱 맨 위 카드 " + Josa.Eul(top.Name) + " 버립니다. (강제 난입)");
            ToEncounterDiscard(top);
            if (!hasBoost) return;
            PlayerState attacking = (attacker != null ? ControllerOf(attacker) : null) ?? Active;
            if (W65PsionicShieldSave(target)) return;   // 항목10 — 뒷면 조우행 대신 치료
            Minions.Remove(target);
            foreach (Card a in target.Attachments.ToList()) DiscardFromPlay(a, "사이드와인더");
            target.Attachments.Clear();
            ResetCard(target);
            target.Zone = Zone.SetAside;
            target.EngagedWith = attacking;
            W97DealFacedownEncounter(attacking, target);
            Say("사이드와인더: 버려진 카드에 부스트 능력이 있어 공격한 플레이어에게 뒷면 조우 카드로 줍니다.");
            Ui.Refresh();
        }

        /// <summary>독기 어린 속삭임(62030) — [[서펜트 소사이어티]] 하수인은 공격받을 수 없다.</summary>
        public bool W115CannotBeAttacked(Card target)
        {
            if (target == null || target.Def == null) return false;
            if (target.Def.Kind != CardType.Minion || !HasTrait(target, "Serpent Society")) return false;
            return SideSchemes.Any(s => W115Code(s, "62030") && !IsTextBlanked(s));
        }

        /// <summary>강화된 턱(62031) 강제 난입 — 장착된 적이 공격할 때 대상 강인함 전부 버리기.</summary>
        public void W115AugmentedJaws(Card attacker, Card target)
        {
            if (GameEnded || attacker == null || target == null) return;
            if (!attacker.Attachments.Any(a => W115Code(a, "62031") && !IsTextBlanked(a))) return;
            int n = W115ToughCount(target);
            if (n <= 0) return;
            Say("강화된 턱: " + target.Name + "에게서 강인함 상태 카드 " + n + "장을 모두 버립니다. (강제 난입)");
            for (int i = 0; i < n && target.Tough && !GameEnded; i++)
                StripTough(target);
            Ui.Refresh();
        }

        /// <summary>매를 벌다(62009) — 장착된 하수인에 대한 공격 피해 +2.</summary>
        public int W115CruisinBonus(Card target) =>
            target != null && target.Attachments.Any(a => W115Code(a, "62009") && !IsTextBlanked(a)) ? 2 : 0;

        /// <summary>매를 벌다(62009) — 장착된 하수인에 대한 공격은 압살을 얻는다.</summary>
        public bool W115CruisinOverkill(Card target) => W115CruisinBonus(target) > 0;
    }
}
