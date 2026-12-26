using System;
using System.Collections.Generic;
using System.Linq;

namespace MarvelChampionsPC.Engine
{
    /// <summary>
    /// Wave 9 — 블랙 팬서(슈리) 영웅 팩(코드 51, 팩 bp) 공용 상태·수치·반응 훅.
    /// 카드별 효과는 Wave95Cards.cs, 등록은 Cards/Handlers/Wave95Handlers.cs.
    /// 데이터는 tools/wave9_51_fragment.json 조각으로 병합한다(cards.json 직접 편집 금지 구간).
    ///
    /// ── 공용 파일 훅 호출 지점 ──
    ///  1. Game.cs 셋업(W91HeroSetup 옆):              W95HeroSetup(player);   // 구원 연결 카드 따로 빼기
    ///  2. PlayerActions.cs HeroSpecial/AlterEgoSpecial: if (W95HeroSpecial()) return; / if (W95AlterEgoSpecial()) return;
    ///  3. PlayerActions.cs 히어로 기본 공격 말미:      if (!GameEnded) W95AfterHeroBasicPower();
    ///     히어로 기본 저지 말미(W91AfterHeroBasicThwart 옆): if (!GameEnded) W95AfterHeroBasicPower();
    ///     동료 공격/저지 뒤(W91AfterAllyBasicPower 옆 2곳): if (!GameEnded) W95AfterAllyBasicPower(ally); 공격 쪽은 W95AfterAllyAttack(ally)도
    ///  4. VillainPhase.cs 히어로 기본 방어(mode=="hero") 말미: if (!GameEnded) W95AfterHeroBasicPower();
    ///     동료 방어 뒤에는 부르지 않는다(구간51 E1 — 동료 방어는 기본 능력 사용이 아님, DEF 없음).
    ///  5. PlayerActions.cs ComputeCost:                c += W95CostIncrease(def); c -= W95CostReduction(def);
    ///     Players.cs MaxHandSize:                     v += G.W95HandBonus();
    ///     Players.cs HeroThw/HeroAtk · PlayerActions.cs AllyThwBonus/AllyAtkBonus: 오코예 단계 보정
    ///  6. Game.cs RemoveThreat 격파 판정 직전:         bool w95Empathy = W95AfterThreatRemoved(scheme, removedNow);
    ///  7. Game.cs DefeatMinion 말미:                   W95AfterMinionLeavesPlay(minion);   // 더 래프트
    ///     Game.cs DefeatAlly controlled 분기 앞:       if (W95RedeemedDefeated(ally)) { Ui.Refresh(); return; }
    ///     Game.cs DiscardFromPlay 시작:                W95BeforeDiscardFromPlay(c);        // 구원 이탈 시 하수인 복귀
    ///  8. VillainPhase.cs DrawBoostCards 초기 뽑기 뒤:  W95DrawExtraBoostCards(count, kind, activatingEnemy);
    ///     ExtraBoostCount:                             case "51042": return W95ExtremeRiskBoost();
    ///     VillainActivation 은신 분기 옆:              if (heroForm && !Villain.Stunned && W95InvisibilitySchemesInstead(Villain)) heroForm = false;
    ///     MinionAttack 은신 분기 옆:                   bool w95GearScheme = !minion.Stunned && W95InvisibilitySchemesInstead(minion);
    ///     MinionAttack 시작(활성화):                   if (activation && W95CannotActivate(minion)) { Say(...); return; }
    ///     하수인 암약 뒤(W91AfterMinionSchemes 옆):    W95AfterMinionSchemes(minion);      // 함정 수사
    ///     단계 종료(W91EndOfPhase 옆 2곳):            W95EndOfPhase();
    ///  9. Encounter.cs PutMinion 교전 지정 뒤:         W95OfferTargetSpotter(c);
    ///     Encounter.cs ResolveObligation:              if (W95ResolveObligation(c)) { Ui.Refresh(); return; }
    ///     Encounter.cs SideSchemeBaseThreat:           51026 → 3[per_hero], 51041 → 3[per_hero]
    /// 10. Wave71.cs W71PlayerSideSchemeReward:         case "51026" 지원 구축 · default 에서 W95PlayerSideSchemeReward
    /// 11. Core.cs PackOwner "51" → "black-panther-shuri" · Ui/Menu.cs 팩명 bp/black-panther-shuri
    ///     Progress.cs 자동 해금(웨이브9 영웅 선택 시스템이 생기면 교체) · Game.cs TraitNameKo 도라 밀라제·구원받음
    ///     Deck.cs TeamUpPairs/TeamUpNames 51025 · Duo.cs AnyPlayerControlCodes 51019
    ///     Wave2.cs AttackHasPiercing: 51040 장착 시 관통
    ///     CoreHeroHandlers.cs BlackPantherSpecials: 51010~51013 위임 + 기절/혼란 대체
    ///     Wave3VenomHandlers.cs 음파 소총 핸들러에 51020 재판 별칭
    /// </summary>
    public sealed partial class Game
    {
        // ══════════════════════════════════════════════ 판정

        public bool W95IsShuri(PlayerState p) =>
            p != null && p.HeroDef != null && p.HeroDef.Code == "51001a";

        public static bool W95Code(Card c, string code) =>
            c != null && c.Def != null && c.Def.Code == code;

        /// <summary>선택 반응 창 — 쓰면 true.</summary>
        public bool W95Ask(string title, string message, string code, string useLabel)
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

        // ══════════════════════════════════════════════ 셋업 — 구원 연결 카드

        /// <summary>
        /// 공감의 표시(51017)를 덱·손패에 넣은 플레이어마다 구원(51036) 1장을 따로 빼 둔다.
        /// 실물 팩에는 1장뿐이라 2인 모두 넣으면 2장을 빼는 근사다(보고 확인 필요).
        /// </summary>
        public void W95HeroSetup(PlayerState player)
        {
            if (player == null) return;
            bool hasEmpathy = player.Deck.Any(c => W95Code(c, "51017")) ||
                              player.Hand.Any(c => W95Code(c, "51017"));
            if (!hasEmpathy) return;
            if (SetAside.Any(c => W95Code(c, "51036") && c.Owner == player)) return;
            if (!CardDatabase.All.TryGetValue("51036", out CardDef def)) return;
            Card c = new Card(def) { Uid = NextUid(), Zone = Zone.SetAside, Owner = player };
            ResetCard(c);
            c.Zone = Zone.SetAside;
            c.Owner = player;
            SetAside.Add(c);
            Say("연결: 구원 1장을 따로 빼 둡니다. (공감의 표시)");
        }

        // ══════════════════════════════════════════════ [[블랙 팬서]] 업그레이드 특별 능력

        /// <summary>그 플레이어가 조종하는 [[블랙 팬서]] 업그레이드(기존 티찰라 것 포함).</summary>
        public List<Card> W95BlackPantherUpgrades(PlayerState controller)
        {
            if (controller == null) return new List<Card>();
            return controller.Play
                .Where(c => c != null && c.Def != null && c.Def.Kind == CardType.Upgrade &&
                            HasTrait(c, "Black Panther") && !IsTextBlanked(c))   // 구간51 A1 — 본문 무효면 특별 없음
                .ToList();
        }

        /// <summary>
        /// [[블랙 팬서]] 업그레이드 1장의 특별 능력을 해결한다.
        /// sourceName 은 출처(블랙 팬서/티찰라/발톱 강타 등).
        /// 구간51 P2 — 반응(51001a·51002)은 선택이라 묻고, 이벤트 본문(51003·51004)의
        /// "Resolve ..."는 may가 없어 필수다(mandatory면 묻지 않고 반드시 해결한다).
        /// </summary>
        public void W95OfferResolveOneSpecial(PlayerState controller, string sourceName, string previewCode,
                                              bool mandatory = false)
        {
            if (GameEnded || controller == null || controller.Defeated) return;
            var ups = W95BlackPantherUpgrades(controller);
            if (ups.Count == 0) return;
            using (As(controller))
            {
                if (!mandatory && !W95Ask(sourceName,
                        "[[블랙 팬서]] 업그레이드 1장의 \"특별\" 능력을 해결할까요?",
                        previewCode, "특별 능력을 해결한다"))
                    return;
                Card pick = ups.Count == 1 ? ups[0]
                    : PickCharacter(sourceName + " — 특별 능력을 해결할 업그레이드", ups, mandatory);
                if (pick == null) return;
                // 단일 해결은 연속 처리의 마지막 단계로 본다(기존 업그레이드 강화 적용 — 확인 필요).
                W95ResolveSpecial(controller, pick, true);
            }
        }

        /// <summary>조종하는 [[블랙 팬서]] 업그레이드의 특별 능력을 원하는 순서로 해결한다(maxCount &lt; 0 이면 전부).
        /// 구간51 P2 — mandatory(51005 "each")면 중간에 멈출 수 없고, "up to 4"(51025)면 멈출 수 있다.</summary>
        public void W95ResolveSpecialSequence(PlayerState controller, int maxCount, string sourceName,
                                              bool mandatory = false)
        {
            if (GameEnded || controller == null) return;
            using (As(controller))
            {
                var remaining = W95BlackPantherUpgrades(controller);
                if (remaining.Count == 0)
                {
                    Say(sourceName + ": 조종 중인 [[블랙 팬서]] 업그레이드가 없습니다.");
                    return;
                }
                int limit = maxCount < 0 ? remaining.Count : Math.Min(maxCount, remaining.Count);
                Say(sourceName + " — 업그레이드 " + limit + "장의 특별 능력을 원하는 순서로 해결합니다.");
                int step = 0;
                while (remaining.Count > 0 && step < limit && !GameEnded)
                {
                    Card up = remaining[0];
                    if (remaining.Count > 1)
                    {
                        var p = new ChoicePrompt
                        {
                            Title = sourceName,
                            Message = "다음으로 해결할 업그레이드를 고르세요. (" + (step + 1) + "번째)",
                            PreviewCode = "51005",
                            Cancelable = !mandatory,
                            CancelLabel = mandatory ? null : (step > 0 ? "여기서 멈춘다" : "취소")
                        };
                        foreach (Card u in remaining) p.Add(u.Name, u);
                        int i = Choose(p);
                        if (i < 0 || i >= p.Options.Count)
                        {
                            if (!mandatory) break;
                            i = 0;   // 필수 해결 — UI 누수로 취소가 와도 남은 것을 마저 해결한다
                        }
                        up = (Card)p.Options[i].Tag;
                    }
                    remaining.Remove(up);
                    bool final = step == limit - 1;
                    Say("── " + up.Name + "의 특별 능력" + (final ? " (마지막 단계)" : ""));
                    W95ResolveSpecial(controller, up, final);
                    step++;
                    Ui.Refresh();
                }
            }
        }

        /// <summary>업그레이드 하나의 특별 능력. 기존 티찰라 업그레이드는 기존 경로에 위임한다.</summary>
        public void W95ResolveSpecial(PlayerState controller, Card upgrade, bool final)
        {
            if (upgrade == null || GameEnded || controller == null || IsTextBlanked(upgrade)) return;   // 구간51 A1
            using (As(controller))
            {
                switch (upgrade.Def.Code)
                {
                    case "51010":
                    case "51011":
                    case "51012":
                    case "51013":
                        W95ResolveNewSpecial(upgrade);
                        break;
                    default:
                        // 01046~01049 등 기존 [[블랙 팬서]] 업그레이드.
                        ResolveBlackPantherSpecial(upgrade, final);
                        break;
                }
            }
        }

        /// <summary>슈리 팩 [[블랙 팬서]] 업그레이드(51010~51013)의 특별 능력. Active = 조종자 기준.</summary>
        public void W95ResolveNewSpecial(Card upgrade)
        {
            if (upgrade == null || GameEnded || IsTextBlanked(upgrade)) return;   // 구간51 A1
            // 특별(공격)은 기절, 특별(저지)는 혼란이면 상태 제거로 대체되고 버리기 추가 효과도 없다.
            bool isAttack = upgrade.Def.Code == "51011" || upgrade.Def.Code == "51013";
            bool isThwart = upgrade.Def.Code == "51010";
            if (isAttack && Identity != null && Identity.Stunned)
            {
                Identity.Status &= ~Status.Stunned;
                Say(upgrade.Name + ": 기절 상태라 이 단계는 기절 제거로 대체됩니다.");
                Ui.Animate(AnimKind.Status, Identity.Uid, "기절!");
                return;
            }
            if (isThwart && Identity != null && Identity.Confused)
            {
                Identity.Status &= ~Status.Confused;
                Say(upgrade.Name + ": 혼란 상태라 이 단계는 혼란 제거로 대체됩니다.");
                Ui.Animate(AnimKind.Status, Identity.Uid, "혼란!");
                return;
            }
            switch (upgrade.Def.Code)
            {
                case "51010": // 키모요 구슬 — 위협 1 제거, 버리면 적 혼란
                {
                    // 구간51 E8 — 특별(thwart)이라 순찰·위기·차단 필터를 후보 단계부터 적용한다.
                    Card sch = PickSchemeForThreatRemoval(1, true);
                    if (sch != null) RemoveThreat(sch, 1, "키모요 구슬", ThreatRemovalSource.HeroThwart);
                    if (!GameEnded && Play.Contains(upgrade) &&
                        W95Ask("키모요 구슬", "키모요 구슬을 버리고 적 하나를 혼란 상태로 만들까요?",
                            "51010", "버리고 혼란시킨다"))
                    {
                        Card t = PickEnemy("키모요 구슬 — 혼란시킬 적", true, true, true);
                        if (t != null)
                        {
                            DiscardFromPlay(upgrade, "키모요 구슬");
                            AddStatus(t, Status.Confused, "혼란");
                            Say("키모요 구슬: " + Josa.Iga(t.Name) + " 혼란 상태가 됩니다.");
                        }
                    }
                    break;
                }
                case "51011": // 팬서 클로 — 피해 2, 버리면 +3이고 이 공격은 관통
                {
                    Card target = PickEnemy("팬서 클로 — 공격 대상");
                    if (target == null) break;
                    // 버리기 여부는 피해 전에 정해 관통을 전체 공격에 적용한다(확인 필요).
                    bool discard = Play.Contains(upgrade) &&
                        W95Ask("팬서 클로", "팬서 클로를 버려 피해 3점을 추가하고 관통을 얻을까요?",
                            "51011", "버린다 — 피해 +3, 관통");
                    int dmg = discard ? 5 : 2;
                    if (discard) DiscardFromPlay(upgrade, "팬서 클로");
                    Ui.Animate(AnimKind.HeroStrike, target.Uid, dmg.ToString());
                    Ui.Pause(220);
                    // 버리면 이 공격 자체가 관통 — 공격자 자체 관통만 검사하는 StripToughForPiercing이 아니라 강제 관통으로 벗긴다.
                    if (discard) StripToughForPlayerAttack(target, true);
                    int stageBefore = VillainStage;
                    DealDamage(target, dmg, false, "팬서 클로", true);
                    W95SpecialRetaliate(target, stageBefore);
                    break;
                }
                case "51012": // 거미 송곳니 — 플레이어 선택, 빌런+교전 하수인 피해 1, 버리면 그 적들 기절
                {
                    PlayerState chosen = PlayerCount > 1
                        ? ChooseOnePlayer("거미 송곳니 — 대상 플레이어",
                            "빌런과 그 플레이어와 교전 중인 각 하수인에게 피해 1점을 줍니다.")
                        : Active;
                    if (chosen == null) chosen = Active;
                    var targets = new List<Card>();
                    if (Villain != null) targets.Add(Villain);
                    targets.AddRange(Minions.Where(m => m != null && m.EngagedWith == chosen));
                    foreach (Card t in targets.ToList())
                    {
                        if (GameEnded) break;
                        if (t != Villain && !Minions.Contains(t)) continue;
                        DealDamage(t, 1, false, "거미 송곳니");
                    }
                    if (!GameEnded && Play.Contains(upgrade) &&
                        W95Ask("거미 송곳니", "거미 송곳니을 버리고 그 적들을 각각 기절시킬까요?",
                            "51012", "버리고 기절시킨다"))
                    {
                        DiscardFromPlay(upgrade, "거미 송곳니");
                        foreach (Card t in targets)
                        {
                            if (EnemyAsSameCharacter(t) != null)
                                AddStatus(t, Status.Stunned, "기절");
                        }
                        Say("거미 송곳니: 그 적들이 기절 상태가 됩니다.");
                    }
                    break;
                }
                case "51013": // 비브라늄 슈트 — 히어로 피해 1 이동, 버리면 강인함
                {
                    if (Identity == null || Identity.Damage <= 0)
                    {
                        Say("비브라늄 슈트: 옮길 히어로 피해가 없습니다.");
                    }
                    else
                    {
                        Card target = PickEnemy("비브라늄 슈트 — 피해를 옮길 대상");
                        if (target == null)
                        {
                            Say("비브라늄 슈트: 피해를 옮길 적이 없어 효과가 없습니다.");
                        }
                        else
                        {
                            int stageBefore = VillainStage;
                            int moved = MoveDamage(target, 1, "비브라늄 슈트");
                            Identity.Damage -= moved;
                            if (moved > 0)
                                Say("비브라늄 슈트: 히어로 피해 " + moved + "점을 " + target.Name + "에게 옮깁니다.");
                            W95SpecialRetaliate(target, stageBefore);
                        }
                    }
                    if (!GameEnded && Play.Contains(upgrade) && Identity != null &&
                        W95Ask("비브라늄 슈트", "비브라늄 슈트를 버리고 히어로에게 강인함을 줄까요?",
                            "51013", "버리고 강인함을 얻는다"))
                    {
                        DiscardFromPlay(upgrade, "비브라늄 슈트");
                        AddStatus(Identity, Status.Tough, "강인함");
                        Say("비브라늄 슈트: 히어로가 강인함 상태 카드를 얻습니다.");
                    }
                    break;
                }
            }
            Ui.Refresh();
        }

        /// <summary>특별(공격) 단계의 보복 — 기존 블랙 팬서 특별 처리와 같은 방식.</summary>
        public void W95SpecialRetaliate(Card target, int stageBefore)
        {
            if (GameEnded || target == null || Identity == null) return;
            Card retaliator = target;
            if (target.Def != null && target.Def.Kind == CardType.Villain &&
                VillainStage != stageBefore && Villain != null)
                retaliator = Villain;
            if (Enemies.Contains(retaliator))
            {
                int ret = RetaliateOf(retaliator);
                if (ret > 0)
                {
                    Say("보복 " + ret + ": " + IdentityName + "에게 피해 " + ret + "점");
                    DealDamage(Identity, ret, false, "보복", sourceCard: retaliator);
                }
            }
            bool minionDefeated = target.Def != null && target.Def.Kind == CardType.Minion &&
                                  !Minions.Contains(target);
            Wave1BAfterHeroStrike(target, minionDefeated);
        }

        // ══════════════════════════════════════════════ 기본 능력 뒤 반응

        /// <summary>히어로 기본 공격·저지·방어 뒤 — 슈리 반응 + 의무 카운터.</summary>
        public void W95AfterHeroBasicPower()
        {
            if (GameEnded || Active == null) return;
            W95ObligationAfterAct(Active);
            if (GameEnded) return;
            if (W95IsShuri(Active) && Active.Form == Form.Hero &&
                (Active.Identity == null || !IsTextBlanked(Active.Identity)))
                W95OfferResolveOneSpecial(Active, "블랙 팬서", "51001a");
        }

        /// <summary>동료 기본 공격·저지 뒤 — 티찰라·도라 밀라제 반응. 동료 방어는 기본 능력이 아니다(구간51 E1).</summary>
        public void W95AfterAllyBasicPower(Card ally)
        {
            if (GameEnded || ally == null || ally.Def == null) return;
            PlayerState controller = ControllerOf(ally) ?? ally.Owner ?? Active;
            if (controller == null) return;
            if (W95Code(ally, "51002") && controller.Form == Form.Hero && !IsTextBlanked(ally))
                W95OfferResolveOneSpecial(controller, "티찰라", "51002");
            if (GameEnded) return;
            if (HasTrait(ally, "Dora Milaje") && !IsTextBlanked(ally) &&
                (W95Code(ally, "51022") || W95Code(ally, "51023") || W95Code(ally, "51024")))
                W95OfferDoraSpecial(controller, ally);
        }

        /// <summary>동료 기본 공격 뒤 — 화이트 울프(51037) 강제 반응(메인 음모 위협 1).</summary>
        public void W95AfterAllyAttack(Card ally)
        {
            if (GameEnded || !W95Code(ally, "51037") || IsTextBlanked(ally) || MainScheme == null) return;
            Say("화이트 울프: 공격한 뒤 메인 음모에 위협 1개를 놓습니다. (강제 반응)");
            PlaceThreat(MainScheme, 1, "화이트 울프");
        }

        // ══════════════════════════════════════════════ 도라 밀라제 특별 능력

        /// <summary>다른 [[도라 밀라제]] 동료의 특별 능력을 해결할지 묻는다.
        /// 구간51 P3 — "another [[Dora Milaje]] ally"에 you control이 없어 다른 플레이어의
        /// 도라 동료도 후보고, 선택은 반응을 해결하는 플레이어(controller)가 한다.</summary>
        public void W95OfferDoraSpecial(PlayerState controller, Card source)
        {
            if (GameEnded || controller == null || source == null || IsTextBlanked(source)) return;   // 구간51 A1
            var others = AllPlay
                .Where(c => c != null && c != source && c.Def != null &&
                            c.Def.Kind == CardType.Ally && HasTrait(c, "Dora Milaje") && !IsTextBlanked(c))
                .ToList();
            if (others.Count == 0) return;
            using (As(controller))
            {
                if (!W95Ask(source.Name,
                        "다른 [[도라 밀라제]] 동료의 \"특별\" 능력을 해결할까요?",
                        source.Def.Code, "특별 능력을 해결한다"))
                    return;
                Card pick = others.Count == 1 ? others[0]
                    : PickCharacter(source.Name + " — 특별 능력을 해결할 동료", others);
                if (pick != null) W95ResolveDoraSpecial(controller, pick);
            }
        }

        /// <summary>도라 밀라제 동료 하나의 특별 능력. Active = 조종자 기준.</summary>
        public void W95ResolveDoraSpecial(PlayerState controller, Card ally)
        {
            if (ally == null || ally.Def == null || GameEnded || IsTextBlanked(ally)) return;   // 구간51 A1
            using (As(controller))
            {
                switch (ally.Def.Code)
                {
                    case "51022": // 아네카 — 위협 1 제거
                    {
                        Card sch = PickSchemeForThreatRemoval(1);
                        if (sch != null) RemoveThreat(sch, 1, "아네카");
                        break;
                    }
                    case "51023": // 아요 — 적 피해 1
                    {
                        Card t = PickEnemy("아요 — 피해 1", true, true, true);
                        if (t != null) DealDamage(t, 1, false, "아요");
                        break;
                    }
                    case "51024": // 오코예 — [[와칸다]] 히어로/동료 단계 끝까지 +1/+1
                    {
                        var cands = new List<Card>();
                        foreach (PlayerState p in PlayersInPlayerOrder())
                        {
                            if (p.Defeated || p.Identity == null) continue;
                            if (p.Form == Form.Hero && HasTrait(p.Identity, "Wakanda"))
                                cands.Add(p.Identity);
                            cands.AddRange(p.Play.Where(c => c != null && c.Def != null &&
                                c.Def.Kind == CardType.Ally && HasTrait(c, "Wakanda")));
                        }
                        if (cands.Count == 0) { Say("오코예: [[와칸다]] 히어로/동료가 없습니다."); break; }
                        Card pick = cands.Count == 1 ? cands[0]
                            : PickCharacter("오코예 — 저지·공격 +1을 받을 캐릭터", cands);
                        if (pick == null) break;
                        W95OkoyeBonus[pick] = (W95OkoyeBonus.TryGetValue(pick, out int cur) ? cur : 0) + 1;
                        Say("오코예: " + Josa.Eun(pick.Name) + " 단계 끝까지 저지 +1, 공격 +1을 얻습니다.");
                        break;
                    }
                    default:
                        Say(ally.Name + ": 특별 능력이 없습니다.");
                        break;
                }
            }
            Ui.Refresh();
        }

        /// <summary>오코예 단계 보정(캐릭터 → +N/+N). 단계 종료 시 비운다.</summary>
        public readonly Dictionary<Card, int> W95OkoyeBonus = new Dictionary<Card, int>();

        public int W95StatBonus(Card c) =>
            c != null && W95OkoyeBonus.TryGetValue(c, out int v) ? v : 0;

        /// <summary>표적 관측수 — 단계 끝까지 활성화할 수 없는 하수인.</summary>
        public readonly HashSet<Card> W95CannotActivateSet = new HashSet<Card>();

        public bool W95CannotActivate(Card minion) =>
            minion != null && W95CannotActivateSet.Contains(minion);

        /// <summary>단계 종료 정리(플레이어/빌런 단계 끝).</summary>
        public void W95EndOfPhase()
        {
            W95OkoyeBonus.Clear();
            W95CannotActivateSet.Clear();
        }

        // ══════════════════════════════════════════════ 비용 · 손패

        /// <summary>티찰라의 그림자(51031) — 의무를 가진 플레이어가 플레이하는 각 카드 비용 +1.</summary>
        public int W95CostIncrease(CardDef def)
        {
            if (def == null || Active == null) return 0;
            return Active.Play.Any(c => W95Code(c, "51031") && !IsTextBlanked(c)) ? 1 : 0;
        }

        /// <summary>도라 밀라제(51030) — 아이덴티티가 [[와칸다]]면 자원 비용 무시.</summary>
        public int W95CostReduction(CardDef def)
        {
            if (def == null || def.Code != "51030" || Identity == null) return 0;
            return HasTrait(Identity, "Wakanda") ? Math.Max(0, def.Cost) : 0;
        }

        /// <summary>목숨을 건 승부(51041) — 각 아이덴티티 손패 +1.</summary>
        public int W95HandBonus() =>
            SideSchemes.Count(s => W95Code(s, "51041") && !IsTextBlanked(s));

        // ══════════════════════════════════════════════ 의무 — 티찰라의 그림자(51031)

        /// <summary>의무 공개 — 슈리 플레이어에게 주고 의심 카운터 4개로 플레이 영역에 놓는다.</summary>
        public bool W95ResolveObligation(Card c)
        {
            if (!W95Code(c, "51031")) return false;
            PlayerState shuri = Players.FirstOrDefault(p => W95IsShuri(p) && !p.Defeated) ?? Active;
            c.Zone = Zone.Play;
            c.Owner = shuri;
            InitEntryCounters(c);   // 의심 카운터 4
            if (!shuri.Play.Contains(c)) shuri.Play.Add(c);
            Say("티찰라의 그림자: 슈리 플레이어에게 갑니다. (의심 카운터 " + c.Counters +
                " · 플레이하는 각 카드 비용 +1)");
            Ui.Refresh();
            return true;
        }

        /// <summary>구간51 P5 — 동료가 방어해도 방어한 플레이어는 그 동료의 조종자다
        /// (RRG DEFEND: "If a player defends ... by defending with a character they control").
        /// 동료 방어는 기본 능력 사용이 아니므로(E1) 슈리 반응은 없고 의무 카운터만 줄어든다.
        /// Active가 방어하는 플레이어인 지점에서 부른다(교차 방어도 Active가 바뀐 뒤다).</summary>
        public void W95AfterAllyDefended()
        {
            if (!GameEnded) W95ObligationAfterAct(Active);
        }

        /// <summary>저지·공격·방어한 뒤 의심 카운터 1개 제거(강제 반응). 0이 되면 승리 영역으로.</summary>
        public void W95ObligationAfterAct(PlayerState player)
        {
            if (GameEnded || player == null) return;
            foreach (Card ob in player.Play.Where(c => W95Code(c, "51031")).ToList())
            {
                if (IsTextBlanked(ob)) continue;
                ob.Counters = Math.Max(0, ob.Counters - 1);
                Say("티찰라의 그림자: 의심 카운터 1개 제거 (남은 " + ob.Counters + ")");
                if (ob.Counters <= 0)
                {
                    player.Play.Remove(ob);
                    foreach (Card a in ob.Attachments.ToList()) DiscardFromPlay(a);
                    ob.Attachments.Clear();
                    ResetCard(ob);
                    ob.Zone = Zone.Victory;
                    if (!VictoryDisplay.Contains(ob)) VictoryDisplay.Add(ob);
                    Say("티찰라의 그림자: 의심 카운터가 없어 승리 영역에 넣습니다. (승리 0)");
                }
            }
            Ui.Refresh();
        }

        // ══════════════════════════════════════════════ 공감의 표시 · 구원

        /// <summary>
        /// 공감의 표시(51017) 강제 난입 — 제거된 위협을 [[정예]]가 아닌 하수인에 놓고,
        /// 그 하수인의 위협이 남은 체력 이상이면 음모를 승리 영역으로 보내고 구원을 장착한다.
        /// 음모가 이 처리로 플레이를 떠났으면 true(일반 격파 처리를 건너뛴다).
        /// </summary>
        public bool W95AfterThreatRemoved(Card scheme, int removedNow)
        {
            if (GameEnded || removedNow <= 0 || !W95Code(scheme, "51017")) return false;
            if (!SideSchemes.Contains(scheme) || IsTextBlanked(scheme)) return false;
            var cands = Minions.Where(m => m != null && m.Def != null && !HasTrait(m, "Elite")).ToList();
            if (cands.Count == 0)
            {
                Say("공감의 표시: 위협을 놓을 [[정예]]가 아닌 하수인이 없습니다.");
                return false;
            }
            PlayerState controller = scheme.Owner != null && Players.Contains(scheme.Owner)
                ? scheme.Owner : Active;
            Card pick;
            using (As(controller))
                pick = cands.Count == 1 ? cands[0]
                    : PickCharacter("공감의 표시 — 위협 " + removedNow + "개를 놓을 하수인", cands, true);
            if (pick == null || !Minions.Contains(pick)) return false;
            pick.Threat += removedNow;
            Say("공감의 표시: " + pick.Name + "에 위협 " + removedNow + "개를 놓습니다. (총 " + pick.Threat + ")");
            int remainingHp = Math.Max(0, pick.MaxHp - pick.Damage);
            if (pick.Threat < remainingHp) return false;

            // 음모를 승리 영역으로, 따로 빼 둔 구원을 장착해 동료로 전환한다.
            SideSchemes.Remove(scheme);
            foreach (Card a in scheme.Attachments.ToList()) DiscardFromPlay(a);
            scheme.Attachments.Clear();
            ResetCard(scheme);
            scheme.Zone = Zone.Victory;
            if (!VictoryDisplay.Contains(scheme)) VictoryDisplay.Add(scheme);
            Say("공감의 표시: " + pick.Name + "의 위협이 남은 체력 이상이라 승리 영역에 넣습니다. (승리 0)");
            Card redemption = SetAside.FirstOrDefault(c => W95Code(c, "51036") && c.Owner == controller)
                              ?? SetAside.FirstOrDefault(c => W95Code(c, "51036"));
            if (redemption == null && CardDatabase.All.TryGetValue("51036", out CardDef rdef))
            {
                redemption = new Card(rdef) { Uid = NextUid(), Zone = Zone.SetAside, Owner = controller };
                ResetCard(redemption);
                redemption.Zone = Zone.SetAside;
                redemption.Owner = controller;
                SetAside.Add(redemption);
            }
            if (redemption != null) W95AttachRedemption(redemption, pick, controller);
            Ui.Refresh();
            return true;
        }

        /// <summary>구원(51036)를 하수인에게 장착하고 [[구원받음]] 동료로 전환한다.</summary>
        public void W95AttachRedemption(Card redemption, Card minion, PlayerState controller)
        {
            if (redemption == null || minion == null || controller == null) return;
            SetAside.Remove(redemption);
            redemption.Zone = Zone.Play;
            redemption.Owner = controller;
            redemption.Host = minion;
            if (!minion.Attachments.Contains(redemption)) minion.Attachments.Add(redemption);
            Say("구원: " + minion.Name + "에게 장착합니다. 조종권을 얻어 [[구원받음]] 동료로 취급합니다.");
            W95ConvertToRedeemedAlly(minion, controller);
        }

        /// <summary>하수인을 본문 없는 [[구원받음]] 동료로 전환(정신 지배 34009와 같은 방식).</summary>
        public void W95ConvertToRedeemedAlly(Card minion, PlayerState controller)
        {
            if (minion == null || minion.Def == null || controller == null) return;
            CardDef orig = minion.OriginalDef ?? minion.Def;
            var allyDef = new CardDef
            {
                Code = orig.Code,
                Ko = orig.Ko,
                En = orig.En,
                Set = orig.Set,
                Kind = CardType.Ally,
                Faction = orig.Faction,
                Cost = orig.Cost,
                Atk = orig.Atk,          // 원문은 저지만 명시 — 공격은 인쇄 공격으로 본다(확인 필요)
                Thw = orig.Sch,
                Def = 0,
                Hp = orig.Hp,
                Rec = 0,
                Sch = 0,
                Text = "",
                TextEn = "",
                Traits = (orig.Traits ?? "").Trim(),
                AtkConseq = 1,
                ThwConseq = 1,
                DeckLimit = 1,
                RuntimeOnly = true
            };
            minion.OriginalDef = orig;
            minion.Def = allyDef;
            minion.MaxHp = orig.Hp;
            minion.Damage = Math.Min(minion.Damage, minion.MaxHp);
            minion.EngagedWith = null;
            minion.FaceDown = false;
            Minions.Remove(minion);
            minion.Zone = Zone.Play;
            minion.Owner = controller;
            if (!controller.Play.Contains(minion)) controller.Play.Add(minion);
            if (!minion.GrantedTraits.Contains("Redeemed")) minion.GrantedTraits.Add("Redeemed");
            Say("구원: " + Josa.Eun(orig.Ko) + " 텍스트 없는 [[구원받음]] 동료가 됩니다. (저지 " + orig.Sch + ")");
            using (As(controller)) EnforceAllyLimitAfterPlay(minion);
            RefreshGrantedTraits();
            Ui.Refresh();
        }

        /// <summary>구원 동료가 격파되면 하수인은 조우 버린 더미로, 구원은 승리 영역으로(승리 0).</summary>
        public bool W95RedeemedDefeated(Card ally)
        {
            if (ally == null || ally.OriginalDef == null) return false;
            Card redemption = ally.Attachments.FirstOrDefault(c => W95Code(c, "51036"));
            if (redemption == null) return false;
            PlayerState owner = ally.Owner;
            if (owner != null) owner.Play.Remove(ally);
            foreach (PlayerState p in Players) p.Play.Remove(ally);
            ally.Attachments.Remove(redemption);
            redemption.Host = null;
            ResetCard(redemption);
            redemption.Zone = Zone.Victory;
            if (!VictoryDisplay.Contains(redemption)) VictoryDisplay.Add(redemption);
            foreach (Card a in ally.Attachments.ToList()) DiscardFromPlay(a);
            ally.Attachments.Clear();
            string name = ally.Name;
            // 플레이어 동료가 하수인이 됐다가 구원받은 경우 원본은 플레이어
            // 카드라 소유자 버린 더미로 간다(정신 지배와 같은 판정).
            CardDef origDef = ally.OriginalDef ?? ally.Def;
            ResetCard(ally);   // OriginalDef 복원 포함
            ally.AsMinion = false;
            if (origDef != null && origDef.Faction != Faction.Encounter && !IsCampaignAllyCard(origDef))
            {
                PlayerState dest = owner != null && Players.Contains(owner) ? owner : Active;
                ally.Zone = Zone.Discard;
                if (dest != null && !dest.Discard.Contains(ally)) dest.Discard.Add(ally);
                Say(Josa.Iga(name) + " 격파되었습니다. 구원은 승리 영역으로, 동료는 소유자 버린 더미로 갑니다.");
            }
            else
            {
                ally.Zone = Zone.EncounterDiscard;
                if (!EncounterDiscard.Contains(ally)) EncounterDiscard.Add(ally);
                Say(Josa.Iga(name) + " 격파되었습니다. 구원은 승리 영역으로, 하수인은 조우 버린 더미로 갑니다.");
            }
            RefreshGrantedTraits();
            Ui.Refresh();
            return true;
        }

        /// <summary>구원이 플레이를 떠나면 동료는 하수인으로 돌아간다(조종자와 교전).</summary>
        public void W95BeforeDiscardFromPlay(Card c)
        {
            if (!W95Code(c, "51036")) return;
            Card host = c.Host;
            if (host == null || host.OriginalDef == null) return;
            PlayerState controller = host.Owner;
            foreach (PlayerState p in PlayersInPlayerOrder()) p.Play.Remove(host);
            host.Attachments.Remove(c);
            c.Host = null;
            CardDef orig = host.OriginalDef;
            host.Def = orig;
            host.OriginalDef = null;
            host.GrantedTraits.Remove("Redeemed");
            host.MaxHp = orig.Hp;
            host.Zone = Zone.Play;
            host.Owner = null;
            host.EngagedWith = controller != null && !controller.Defeated ? controller : Active;
            if (!Minions.Contains(host)) Minions.Add(host);
            Say("구원이 플레이를 떠나 " + Josa.Eun(host.Name) + " 하수인으로 돌아갑니다.");
            RefreshGrantedTraits();
            Ui.Refresh();
        }

        // ══════════════════════════════════════════════ 더 래프트(51018)

        /// <summary>하수인이 플레이를 떠난 뒤(격파 경로) 더 래프트 반응을 제시한다.</summary>
        public void W95AfterMinionLeavesPlay(Card minion)
        {
            if (GameEnded || minion == null || minion.Def == null) return;
            if (!EncounterDiscard.Contains(minion)) return;
            foreach (Card raft in AllPlay.Where(c => W95Code(c, "51018") && !IsTextBlanked(c)).ToList())
            {
                if (GameEnded || !EncounterDiscard.Contains(minion)) break;
                PlayerState controller = ControllerOf(raft) ?? raft.Owner ?? Active;
                if (controller == null || controller.Defeated) continue;
                using (As(controller))
                {
                    if (!W95Ask("더 래프트",
                            Josa.Iga(minion.Name) + " 플레이를 떠났습니다. 조우 버린 더미에서 더 래프트 아래에 끼워 넣고 " +
                            "인쇄 암약(" + Math.Max(0, minion.Def.Sch) + ")만큼 위협을 제거할까요?",
                            "51018", "끼워 넣고 위협을 제거한다"))
                        continue;
                    EncounterDiscard.Remove(minion);
                    ResetCard(minion);
                    minion.Zone = Zone.Play;
                    minion.Host = raft;
                    if (!raft.Attachments.Contains(minion)) raft.Attachments.Add(minion);
                    Say("더 래프트: " + Josa.Eul(minion.Name) + " 아래에 끼워 넣습니다.");
                    int sch = Math.Max(0, minion.Def.Sch);
                    if (sch > 0)
                    {
                        Card scheme = PickSchemeForThreatRemoval(sch);
                        if (scheme != null) RemoveThreat(scheme, sch, "더 래프트");
                    }
                    var tucked = raft.Attachments
                        .Where(c => c != null && c.Def != null && c.Def.Kind == CardType.Minion)
                        .ToList();
                    if (tucked.Count >= 4 && !GameEnded)
                    {
                        Card random = tucked[Rng.Next(tucked.Count)];
                        PlayerState target = PlayerCount > 1
                            ? ChooseOnePlayer("더 래프트 — 뒷면 조우 카드를 받을 플레이어",
                                "더 래프트에 하수인이 " + tucked.Count + "명 있어 무작위 1명을 뒷면 조우 카드로 줍니다.")
                            : Active;
                        if (target == null) target = Active;
                        raft.Attachments.Remove(random);
                        random.Host = null;
                        ResetCard(random);
                        random.Zone = Zone.SetAside;
                        random.FaceDown = true;
                        W97DealFacedownEncounter(target, random);
                        Say("더 래프트: 하수인이 " + tucked.Count + "명이라 무작위 하수인 1명을 " +
                            target.Label + "에게 뒷면 조우 카드로 줍니다.");
                    }
                }
            }
            Ui.Refresh();
        }

        // ══════════════════════════════════════════════ 적 활성화 · 부스트

        /// <summary>
        /// 클로(51032 공격 시 +1) · 조이스틱(51039 선택) · 목숨을 건 승부(51041 각 적 +1)의
        /// 추가 부스트 카드를 이번 활성화 부스트에 더한다. DrawBoostCards 초기 뽑기 뒤에 부른다.
        /// </summary>
        /// <summary>구간51 E4·E5 — 비악당 하수인이라도 추가 부스트를 받아야 하는 장수
        /// (클로 공격 1장 + 목숨을 건 승부 복사본마다 1장). 목숨을 건 승부는 활성화일 때만.</summary>
        public int W95ExtraBoostCount(Card enemy, BoostKind kind, bool activation = true)
        {
            if (enemy == null || enemy.Def == null) return 0;
            int extra = 0;
            if (activation)
                extra += SideSchemes.Count(s => W95Code(s, "51041") && !IsTextBlanked(s));
            if (W95Code(enemy, "51032") && kind == BoostKind.Attack && !IsTextBlanked(enemy))
                extra += 1;
            return extra;
        }

        public void W95DrawExtraBoostCards(int count, BoostKind kind, Card activatingEnemy, bool activation = true)
        {
            // 구간51 E4·E5 — 초기 부스트 0장(비악당 하수인·뒷면 부스트·부스트 건너뜀)이라도
            // 강제 난입 추가분은 받아야 하므로 count<=0에서 멈추지 않는다.
            if (GameEnded) return;
            Card enemy = activatingEnemy ?? Villain;
            if (enemy == null || enemy.Def == null) return;
            // 결정(2026-12-26) — 부스트 전부 금지 활성화에서는 클로·목숨을 건 승부
            // 추가분도 주지 않는다(단수 금지 문구도 전부 금지로 통일).
            int extra = BoostGiveForbidden ? 0 : W95ExtraBoostCount(enemy, kind, activation);
            if (!BoostGiveForbidden && W95Code(enemy, "51032") && kind == BoostKind.Attack && !IsTextBlanked(enemy))
                Say("클로: 공격해 이번 활성화에 부스트 카드 1장을 받습니다. (강제 난입)");
            // 조이스틱 — 활성화할 때 선택.
            if (W95Code(enemy, "51039") && !IsTextBlanked(enemy))
            {
                var p = new ChoicePrompt
                {
                    Title = "조이스틱",
                    Message = "조이스틱이 당신을 상대로 활성화합니다. 하나를 고르세요. (강제 난입)",
                    PreviewCode = "51039",
                    Cancelable = false
                };
                p.Add("부스트 카드 1장 추가 + 카드 1장 드로우");
                p.Add("조이스틱에게 강인함");
                if (Choose(p) == 0)
                {
                    // 결정(2026-12-26) — 전부 금지면 부스트는 주지 않고 드로우만 한다.
                    if (BoostGiveForbidden)
                        Say("조이스틱: 부스트 카드를 주지 않는 활성화라 카드 1장만 뽑습니다.");
                    else
                    {
                        Say("조이스틱: 이번 활성화에 부스트 카드 1장을 추가로 주고 카드 1장을 뽑습니다.");
                        extra += 1;
                    }
                    DrawToHand(1);
                }
                else
                {
                    AddStatus(enemy, Status.Tough, "강인함");
                    Say("조이스틱: 강인함 상태 카드를 얻습니다.");
                }
            }
            for (int i = 0; i < extra; i++)
            {
                // 구간63 E5 — 클로·목숨을 건 승부 추가분도 대중의 지지 대체 대상이다.
                if (W113TryPublicSupportReplace(enemy)) continue;
                Card boost = TopEncounter();
                if (boost == null) break;
                BoostCards.Add(boost);
                Say(boost.Name + " — 부스트 카드 1장을 추가로 공개합니다. (웨이브9)");
            }
        }

        /// <summary>극한의 위험(51042) ★부스트 — 선택하면 추가 부스트 1장 + 드로우.</summary>
        public int W95ExtremeRiskBoost()
        {
            if (GameEnded) return 0;   // 구간10 — 카드별 취소는 ExtraBoostCount가 거른다
            if (!W95Ask("극한의 위험",
                    "활성화 중인 적에게 부스트 카드를 1장 추가로 줄까요? 그렇게 하면 카드 1장을 뽑습니다. (★부스트)",
                    "51042", "추가로 주고 카드 1장을 뽑는다"))
                return 0;
            Say("극한의 위험: 부스트 카드 1장을 추가로 주고 카드 1장을 뽑습니다.");
            DrawToHand(1);
            return 1;
        }

        /// <summary>투명 장비(51019) — 적이 공격하려 할 때 버리면 대신 암약한다.</summary>
        public bool W95InvisibilitySchemesInstead(Card enemy)
        {
            if (GameEnded || enemy == null || Active == null) return false;
            Card gear = Active.Play.FirstOrDefault(c => W95Code(c, "51019") && !IsTextBlanked(c));
            if (gear == null) return false;
            if (!W95Ask("투명 장비",
                    Josa.Iga(enemy.Name) + " 당신을 공격하려 합니다. 투명 장비를 버려 대신 암약하게 할까요?",
                    "51019", "버린다 — 대신 암약"))
                return false;
            DiscardFromPlay(gear, "투명 장비");
            Say("투명 장비: " + Josa.Eun(enemy.Name) + " 공격 대신 암약합니다.");
            Ui.Refresh();
            return true;
        }

        /// <summary>함정 수사(51021) — [[정예]]가 아닌 하수인이 암약한 뒤 버려 그 하수인을 버린다.</summary>
        public void W95AfterMinionSchemes(Card minion)
        {
            if (GameEnded || minion == null || !Minions.Contains(minion)) return;
            if (HasTrait(minion, "Elite")) return;
            foreach (PlayerState owner in LivingPlayersFromFirst())
            {
                if (GameEnded || !Minions.Contains(minion)) break;
                Card sting = owner.Play.FirstOrDefault(c => W95Code(c, "51021") && !IsTextBlanked(c));
                if (sting == null) continue;
                using (As(owner))
                {
                    if (!W95Ask("함정 수사",
                            Josa.Iga(minion.Name) + " 암약했습니다. 함정 수사를 버려 그 하수인을 버릴까요?",
                            "51021", "버린다 — 하수인 버리기"))
                        continue;
                    DiscardFromPlay(sting, "함정 수사");
                    Say("함정 수사: " + Josa.Eul(minion.Name) + " 버립니다.");
                    W71DiscardMinionFromPlay(minion);   // 구간51 A2 — 래프트 반응은 공용 버리기 경로에서
                    AfterPreparationTriggered(sting, owner);   // 구간10 근사1
                }
            }
        }

        /// <summary>
        /// 표적 관측수(51038) — 하수인이 교전하려 할 때 카운터 1개로 교전을 가로챈다.
        /// 잔존 근사 27(2026-12-26) — 등장 경로(PutMinion)뿐 아니라 교전 상대가
        /// 바뀌는 모든 경로에서 교전 훅(EngagementHook)이 제시한다. 같은 교전에
        /// 두 번 묻지 않게 제시한 교전(대상→결과)을 기록해 훅이 건너뛴다.
        /// </summary>
        public void W95OfferTargetSpotter(Card minion)
        {
            if (GameEnded || minion == null || !Minions.Contains(minion)) return;
            PlayerState offeredFor = minion.EngagedWith;
            bool presented = false;
            foreach (PlayerState owner in LivingPlayersFromFirst())
            {
                if (GameEnded || !Minions.Contains(minion)) break;
                // 구간51 E6 — 교전하려는 바로 그 플레이어 본인도 쓸 수 있다(1P 주 용도).
                Card spotter = owner.Play.FirstOrDefault(c =>
                    W95Code(c, "51038") && c.Counters > 0 && !IsTextBlanked(c));
                if (spotter == null) continue;
                presented = true;
                using (As(owner))
                {
                    if (!W95Ask("표적 관측수",
                            Josa.Iga(minion.Name) + " 교전하려 합니다. 표적 카운터 1개를 제거해 " +
                            "단계 끝까지 활성화할 수 없게 하고 당신과 교전하게 할까요? (남은 카운터 " + spotter.Counters + ")",
                            "51038", "카운터를 제거한다"))
                        continue;
                    spotter.Counters--;
                    _spotterRedirecting = true;
                    try { minion.EngagedWith = owner; }
                    finally { _spotterRedirecting = false; }
                    W95CannotActivateSet.Add(minion);
                    Say("표적 관측수: " + Josa.Eun(minion.Name) + " 단계 끝까지 활성화할 수 없고 " +
                        owner.Label + "와 교전합니다. (남은 카운터 " + spotter.Counters + ")");
                }
                break;
            }
            if (presented)
                _spotterOffered[minion] = (offeredFor, minion.EngagedWith);
            Ui.Refresh();
        }
    }
}
