using System;
using System.Collections.Generic;
using System.Linq;

namespace MarvelChampionsPC.Engine
{
    /// <summary>
    /// Wave 11 구간 B — [[부하]] 빌런 5종 카드별 효과 본체.
    /// 등록은 Cards/Handlers/Wave112Handlers.cs, 공용 상태·훅은 Wave112.cs.
    /// </summary>
    public sealed partial class Game
    {
        // ────────────────────────────────────────── 빌런 공개될 때

        /// <summary>불스아이·일렉트로 단계 공개 효과(셋업 시작 단계 포함).</summary>
        public void W112VillainRevealed(Card villain)
        {
            if (villain == null || villain.Def == null || IsTextBlanked(villain)) return;
            switch (villain.Def.Code)
            {
                case "60065": // 불스아이 I — 척추를 따로 빼 둔다
                {
                    if (W112VillainAttachment("60068a") != null ||
                        W112VillainAttachment("60068b") != null ||
                        SetAside.Any(c => W112Code(c, "60068a"))) return;
                    Card spine = W112FindEncounter("60068a");
                    if (spine == null) return;
                    spine.Zone = Zone.SetAside;
                    spine.FaceDown = true;
                    SetAside.Add(spine);
                    Say("불스아이 (I) 공개: 아다만티움으로 보강된 척추를 따로 빼 둡니다.");
                    break;
                }
                case "60066": // 불스아이 II — 척추를 찾아 장착
                {
                    if (W112VillainAttachment("60068a") != null ||
                        W112VillainAttachment("60068b") != null) return;
                    Card spine = SetAside.FirstOrDefault(c => W112Code(c, "60068a"));
                    if (spine != null) SetAside.Remove(spine);
                    else spine = W112FindEncounter("60068a");
                    if (spine == null) return;
                    spine.FaceDown = false;
                    AttachToVillain(spine);
                    Say("불스아이 (II) 공개: 아다만티움으로 보강된 척추를 찾아 장착합니다.");
                    break;
                }
                case "60067": // 불스아이 III — 광적인 피의 갈망 공개
                {
                    Card blood = W112FindEncounter("60073");
                    if (blood != null) W112RevealFound(blood, "불스아이 (III)");
                    break;
                }
                case "60076":
                case "60077": // 일렉트로 I/II — 전기 충전 장착+충전 카운터 2[per_hero]
                {
                    Card charge = W112EnsureElectricCharge();
                    if (charge != null)
                    {
                        charge.Counters += 2 * PlayerCount;
                        Say($"일렉트로 공개: 전기 충전에 충전 카운터 {2 * PlayerCount}개를 놓습니다. (총 {charge.Counters}개)");
                    }
                    break;
                }
                case "60078": // 일렉트로 III — 충전 카운터 3[per_hero]
                {
                    Card charge = W112EnsureElectricCharge();
                    if (charge != null)
                    {
                        charge.Counters += 3 * PlayerCount;
                        Say($"일렉트로 (III) 공개: 전기 충전에 충전 카운터 {3 * PlayerCount}개를 놓습니다. (총 {charge.Counters}개)");
                    }
                    break;
                }
            }
            Ui.Refresh();
        }

        /// <summary>전기 충전(60079)이 빌런에게 장착돼 있게 한다.</summary>
        public Card W112EnsureElectricCharge()
        {
            Card charge = W112VillainAttachment("60079");
            if (charge != null) return charge;
            charge = W112FindEncounter("60079");
            if (charge == null) return null;
            AttachToVillain(charge);
            return charge;
        }

        // ────────────────────────────────────────── 장착

        public bool W112Attach(Card attachment)
        {
            if (attachment == null || attachment.Def == null) return false;
            switch (attachment.Def.Code)
            {
                case "60068a":
                case "60068b":
                case "60069":
                case "60070":
                case "60079":
                case "60089":
                case "60090":
                case "60113b":
                case "60114":
                case "60117":
                    AttachToVillain(attachment);
                    return true;

                case "60071": // 끈질긴 추격 — 장착 없는 동료에게, 없으면 쇄도
                {
                    var allies = new List<Card>();
                    foreach (PlayerState p in PlayersInPlayerOrder())
                    {
                        if (p == null || p.Defeated) continue;
                        allies.AddRange(p.Play.Where(c =>
                            c != null && c.Def != null && c.Def.Kind == CardType.Ally && !c.AsMinion &&
                            !MtsCannotHaveEncounterAttached(c) &&
                            c.Attachments.All(a => !W112Code(a, "60071"))));
                    }
                    if (allies.Count == 0)
                    {
                        Say("끈질긴 추격: 장착할 동료가 없어 쇄도를 얻습니다.");
                        ToEncounterDiscard(attachment);
                        Surge("끈질긴 추격");
                        return true;
                    }
                    Card ally = allies.Count == 1 ? allies[0]
                        : PickCharacter("끈질긴 추격 — 장착할 동료", allies, true);
                    if (ally == null) ally = allies[0];
                    attachment.Zone = Zone.Play;
                    attachment.Host = ally;
                    attachment.Owner = ControllerOf(ally) ?? Active;
                    ally.Attachments.Add(attachment);
                    Say($"끈질긴 추격이 {ally.Name}에게 장착됩니다.");
                    Ui.Refresh();
                    return true;
                }

                case "60080": // 전력 고갈 — 아이덴티티에 장착, 업그레이드 전부 소진
                {
                    attachment.Zone = Zone.Play;
                    attachment.Host = Identity;
                    attachment.Owner = Active;
                    if (Identity != null && !Identity.Attachments.Contains(attachment))
                        Identity.Attachments.Add(attachment);
                    var ups = Play.Where(c => c != null && c.Def != null &&
                        c.Def.Kind == CardType.Upgrade).ToList();
                    foreach (Card u in ups) u.Exhausted = true;
                    Say($"전력 고갈이 {Active.Label}의 아이덴티티에 장착됩니다. 업그레이드 {ups.Count}장을 소진합니다.");
                    Ui.Refresh();
                    return true;
                }

                case "60100": // 조종 — 비용 가장 높은 동료를 [[조종]] 하수인으로
                {
                    var mine = Play.Where(c =>
                        c != null && c.Def != null && c.Def.Kind == CardType.Ally && !c.AsMinion &&
                        !MtsCannotHaveEncounterAttached(c)).ToList();
                    if (mine.Count == 0)
                    {
                        Say("조종: 조종할 동료가 없어 쇄도를 얻습니다.");
                        ToEncounterDiscard(attachment);
                        Surge("조종");
                        return true;
                    }
                    int best = mine.Max(c => c.Def.Cost);
                    var top = mine.Where(c => c.Def.Cost == best).ToList();
                    Card ally = top.Count == 1 ? top[0]
                        : PickCharacter("조종 — 비용이 가장 높은 동료", top, true);
                    if (ally == null) ally = top[0];
                    V35TurnAllyIntoMinion(ally, attachment, "Influenced", Active, "조종");
                    return true;
                }
            }
            return false;
        }

        // ────────────────────────────────────────── 배반

        public void W112Treachery(Card treachery)
        {
            if (treachery == null || treachery.Def == null) return;
            switch (treachery.Def.Code)
            {
                case "60074": // 모든 것이 무기다
                {
                    if (Form == Form.AlterEgo)
                    {
                        Say("모든 것이 무기다(일상): 간접 피해 2점.");
                        AssignDamage(2, "모든 것이 무기다");
                    }
                    else
                    {
                        var allies = Play.Where(c => c != null && c.Def != null && !c.Def.Permanent &&
                            c.Def.Kind == CardType.Ally && !c.AsMinion).ToList(); // 영속 제외
                        bool activate = true;
                        if (allies.Count > 0 && !GameEnded)
                        {
                            var p = new ChoicePrompt
                            {
                                Title = "모든 것이 무기다",
                                Message = "불스아이가 당신을 상대로 활성화하거나, 당신이 조종하는 동료 1명을 게임에서 제거합니다.",
                                PreviewCode = "60074",
                                Cancelable = false,
                                PlayerIndex = ActiveIndex,
                            };
                            p.Add("불스아이가 활성화한다");
                            p.Add("동료 1명을 게임에서 제거한다");
                            activate = Choose(p) == 0;
                        }
                        if (activate)
                        {
                            Say("모든 것이 무기다(히어로): 불스아이가 당신을 상대로 활성화합니다.");
                            VillainAttacks("모든 것이 무기다");
                        }
                        else
                        {
                            Card ally = allies.Count == 1 ? allies[0]
                                : PickCharacter("모든 것이 무기다 — 제거할 동료", allies, true);
                            if (ally != null) W112RemoveFromGame(ally, "모든 것이 무기다");
                        }
                    }
                    break;
                }

                case "60075": // 빗나가지 않는 욕망
                {
                    var personas = Play.Where(c => c != null && c.Def != null && !c.Def.Permanent &&
                        c.Def.Kind == CardType.Support && HasTrait(c, "Persona")).ToList(); // 영속 제외
                    bool facedown = true;
                    if (personas.Count > 0 && !GameEnded)
                    {
                        var p = new ChoicePrompt
                        {
                            Title = "빗나가지 않는 욕망",
                            Message = "이 카드를 빌런에게 뒷면 부스트 카드로 주거나, 당신이 조종하는 [[페르소나]] 서포트 1장을 게임에서 제거합니다.",
                            PreviewCode = "60075",
                            Cancelable = false,
                            PlayerIndex = ActiveIndex,
                        };
                        p.Add("빌런에게 뒷면 부스트 카드로 준다");
                        p.Add("[[페르소나]] 서포트를 게임에서 제거한다");
                        facedown = Choose(p) == 0;
                    }
                    if (facedown)
                        W112GiveFacedownBoostToVillain(treachery, "빗나가지 않는 욕망");
                    else
                    {
                        Card support = personas.Count == 1 ? personas[0]
                            : PickCharacter("빗나가지 않는 욕망 — 제거할 서포트", personas, true);
                        if (support != null) W112RemoveFromGame(support, "빗나가지 않는 욕망");
                    }
                    break;
                }

                case "60083": // 연쇄 번개
                {
                    var chars = new List<Card>();
                    if (Identity != null) chars.Add(Identity);
                    chars.AddRange(Play.Where(c => c != null && c.Def != null &&
                        c.Def.Kind == CardType.Ally && !c.AsMinion));
                    foreach (Card ch in chars)
                    {
                        if (GameEnded) break;
                        if (ch != Identity && !AllPlay.Contains(ch)) continue;
                        Card charge = W112VillainAttachment("60079");
                        int dmg = charge != null && charge.Counters > 0 ? 3 : 1;
                        var p = new ChoicePrompt
                        {
                            Title = "연쇄 번개",
                            Message = $"{ch.Name}: 소진하거나 피해 {dmg}점을 받습니다." +
                                      (dmg == 3 ? " 피해를 받으면 전기 충전에서 충전 카운터 1개를 제거합니다." : ""),
                            PreviewCode = "60083",
                            Cancelable = false,
                            PlayerIndex = ActiveIndex,
                        };
                        p.Add($"{Josa.Eul(ch.Name)} 소진한다", null, null, !ch.Exhausted);
                        p.Add($"{ch.Name}에게 피해 {dmg}점");
                        int pick = Choose(p);
                        if (pick == 0 && !ch.Exhausted)
                        {
                            ch.Exhausted = true;
                            Say($"연쇄 번개: {Josa.Eul(ch.Name)} 소진합니다.");
                        }
                        else
                        {
                            DealDamage(ch, dmg, false, "연쇄 번개");
                            charge = W112VillainAttachment("60079");
                            if (charge != null && charge.Counters > 0)
                            {
                                charge.Counters--;
                                Say($"연쇄 번개: 전기 충전에서 충전 카운터 1개 제거(남은 {charge.Counters}개).");
                            }
                        }
                    }
                    break;
                }

                case "60084": // 에너지 과부하
                {
                    var energyCards = Hand.Where(c => c != null && c.Def != null &&
                        c.Def.Res.Contains("energy")).ToList();
                    if (energyCards.Count == 0)
                    {
                        Say("에너지 과부하: 손에 인쇄된 [energy] 자원이 있는 카드가 없어 쇄도를 얻습니다.");
                        Surge("에너지 과부하");
                        break;
                    }
                    foreach (Card ec in energyCards)
                    {
                        if (GameEnded) break;
                        if (!Hand.Contains(ec)) continue;
                        var p = new ChoicePrompt
                        {
                            Title = "에너지 과부하",
                            Message = $"'{ec.Name}': 이 카드를 버리거나, 당신이 조종하는 캐릭터 1명을 기절시킵니다.",
                            PreviewCode = "60084",
                            Cancelable = false,
                            PlayerIndex = ActiveIndex,
                        };
                        p.Add($"{Josa.QEul(ec.Name)} 버린다");
                        p.Add("캐릭터 1명을 기절시킨다");
                        if (Choose(p) == 0)
                        {
                            DiscardFromHand(ec, "에너지 과부하");
                        }
                        else
                        {
                            var chars = new List<Card>();
                            if (Identity != null) chars.Add(Identity);
                            chars.AddRange(Play.Where(c => c != null && c.Def != null &&
                                c.Def.Kind == CardType.Ally && !c.AsMinion));
                            Card target = chars.Count == 1 ? chars[0]
                                : PickCharacter("에너지 과부하 — 기절시킬 캐릭터", chars, true);
                            if (target != null) AddStatus(target, Status.Stunned, "에너지 과부하");
                        }
                    }
                    break;
                }

                case "60085": // 짜릿한 폭로
                {
                    int n = Play.Count + 1; // 아이덴티티 포함 조종 카드 수
                    var gone = DiscardTopCards(n, "짜릿한 폭로");
                    foreach (Card g in gone.Where(c => c != null && c.Def != null &&
                                 c.Def.Res.Contains("energy")).ToList())
                    {
                        if (GameEnded) break;
                        var p = new ChoicePrompt
                        {
                            Title = "짜릿한 폭로",
                            Message = $"'{g.Name}'의 인쇄된 [energy] 자원: 간접 피해 1점을 받거나, 전기 충전에 충전 카운터 1개를 놓습니다.",
                            PreviewCode = "60085",
                            Cancelable = false,
                            PlayerIndex = ActiveIndex,
                        };
                        p.Add("간접 피해 1점을 받는다");
                        p.Add("전기 충전에 충전 카운터 1개를 놓는다");
                        if (Choose(p) == 0) AssignDamage(1, "짜릿한 폭로");
                        else
                        {
                            Card charge = W112EnsureElectricCharge();
                            if (charge != null)
                            {
                                charge.Counters++;
                                Say($"짜릿한 폭로: 전기 충전에 충전 카운터 1개(총 {charge.Counters}개).");
                            }
                        }
                    }
                    break;
                }

                case "60096": // "머리부터!"
                {
                    if (Form == Form.AlterEgo)
                    {
                        Say("\"머리부터!\"(일상): 쇄도를 얻습니다.");
                        Surge("\"머리부터!\"");
                    }
                    else
                    {
                        bool stunned = Identity != null && Identity.Stunned;
                        if (stunned) W112ForceOverkillNextAttack = true;
                        Say("\"머리부터!\"(히어로): 해머헤드가 당신을 공격합니다." +
                            (stunned ? " 당신이 기절 상태라 공격 +2, 압살을 얻습니다." : ""));
                        VillainAttacks("\"머리부터!\"", false, stunned ? 2 : 0);
                        W112ForceOverkillNextAttack = false;
                    }
                    break;
                }

                case "60109": // 대중을 선동하다
                {
                    var cands = EncounterDiscard.Where(c => c != null && c.Def != null &&
                        c.Def.Kind == CardType.Minion && HasTrait(c, "Influenced")).ToList();
                    if (cands.Count == 0)
                    {
                        Say("대중을 선동하다: 버린 더미에 [[조종]] 하수인이 없어 쇄도를 얻습니다.");
                        Surge("대중을 선동하다");
                        break;
                    }
                    Card pick = cands.Count == 1 ? cands[0]
                        : PickCharacter("대중을 선동하다 — 공개할 [[조종]] 하수인", cands, true);
                    if (pick == null) pick = cands[0];
                    EncounterDiscard.Remove(pick);
                    W112RevealFound(pick, "대중을 선동하다");
                    break;
                }

                case "60115": // 사이오닉 베기
                {
                    if (W112VillainAttachment("60113b") != null)
                        W112FlipMaryWalker("사이오닉 베기", dealFacedown: false);
                    Say("사이오닉 베기: 빌런이 암약합니다.");
                    VillainScheming("사이오닉 베기");
                    break;
                }

                case "60116": // 사이 노바
                {
                    var chars = new List<Card>();
                    if (Identity != null) chars.Add(Identity);
                    chars.AddRange(Play.Where(c => c != null && c.Def != null &&
                        c.Def.Kind == CardType.Ally && !c.AsMinion));
                    Say("사이 노바: 당신이 조종하는 각 캐릭터에게 피해 1점, 당신은 기절합니다.");
                    foreach (Card ch in chars)
                    {
                        if (GameEnded) break;
                        if (ch != Identity && !AllPlay.Contains(ch)) continue;
                        DealDamage(ch, 1, false, "사이 노바");
                    }
                    if (!GameEnded && Identity != null)
                        AddStatus(Identity, Status.Stunned, "사이 노바");
                    break;
                }

                case "60118": // 칼날 세례
                {
                    if (W112VillainAttachment("60113b") != null)
                        W112FlipMaryWalker("칼날 세례", dealFacedown: false);
                    Say("칼날 세례: 빌런이 당신을 공격합니다. (일상 형태여도)");
                    VillainAttacks("칼날 세례");
                    break;
                }

                case "60119": // 고철 방벽 (쇄도는 인쇄 키워드로 자동 처리)
                {
                    if (Villain != null)
                    {
                        Say("고철 방벽: 빌런에게 강인함 상태 카드를 줍니다.");
                        AddStatus(Villain, Status.Tough, "고철 방벽");
                    }
                    break;
                }
            }
            Ui.Refresh();
        }

        // ────────────────────────────────────────── 하수인 등장/격파

        public void W112MinionRevealed(Card minion)
        {
            if (minion == null || IsTextBlanked(minion)) return;
            if (W112Code(minion, "60091")) // 카멜레온 — 공개될 때 암약
            {
                if (minion.Confused)
                {
                    minion.Status &= ~Status.Confused;
                    Say("카멜레온이 혼란 상태라 암약하지 못합니다. (혼란 제거)");
                    return;
                }
                int sch = EnemySchemeValue(minion);
                Say($"카멜레온 공개: 암약합니다. (암약 {sch})");
                // 구간62 E13 — 교전 중인 플레이어의 메인 음모에 놓는다.
                PlaceThreat(W113MainSchemeFor(minion.EngagedWith ?? Active), sch, "카멜레온", activationThreat: true, sourceCharacter: Villain);   // Wave 11 중앙 검수 — 교통 체증(60189)
                OfferQuakeAfterMinionSchemes(minion);   // 구간10 근사3
            }
            Ui.Refresh();
        }

        public void W112MinionDefeated(Card minion)
        {
            if (minion == null || minion.Def == null || IsTextBlanked(minion)) return;
            switch (minion.Def.Code)
            {
                case "60101": // 소방관 — 비용 가장 높은 서포트/업그레이드 버리기
                {
                    var cands = AllPlay.Where(c => c != null && c.Def != null && !c.Def.Permanent &&
                        (c.Def.Kind == CardType.Support || c.Def.Kind == CardType.Upgrade)).ToList(); // 영속 제외
                    if (cands.Count == 0) break;
                    int best = cands.Max(c => c.Def.Cost);
                    var top = cands.Where(c => c.Def.Cost == best).ToList();
                    Card pick = top.Count == 1 ? top[0]
                        : PickCharacter("소방관 — 버릴 서포트/업그레이드", top, true);
                    if (pick != null)
                    {
                        Say($"소방관 격파: 비용이 가장 높은 {Josa.QEul(pick.Name)} 버립니다.");
                        PlayerState owner = ControllerOf(pick);
                        if (owner != null && owner != Active)
                            using (As(owner)) DiscardFromPlay(pick, "소방관");
                        else DiscardFromPlay(pick, "소방관");
                    }
                    break;
                }
                case "60102": // 판사 — 메인 음모 위협 3
                    Say("판사 격파: 메인 음모에 위협 3개를 놓습니다.");
                    // 구간62 E13 — 교전 중이던 플레이어의 메인 음모에 놓는다.
                    PlaceThreat(W113MainSchemeFor(minion.EngagedWith ?? Active), 3, "판사");
                    break;
                case "60103": // 경비원 — 공격 가장 높은 동료 버리기
                {
                    var allies = AllPlay.Where(c => c != null && c.Def != null && !c.Def.Permanent &&
                        c.Def.Kind == CardType.Ally && !c.AsMinion).ToList(); // 영속 제외
                    if (allies.Count == 0) break;
                    int best = allies.Max(c => c.Def.Atk);
                    var top = allies.Where(c => c.Def.Atk == best).ToList();
                    Card pick = top.Count == 1 ? top[0]
                        : PickCharacter("경비원 — 버릴 동료", top, true);
                    if (pick != null)
                    {
                        Say($"경비원 격파: 공격이 가장 높은 동료 {Josa.QEul(pick.Name)} 버립니다.");
                        PlayerState owner = ControllerOf(pick);
                        if (owner != null && owner != Active)
                            using (As(owner)) DiscardFromPlay(pick, "경비원");
                        else DiscardFromPlay(pick, "경비원");
                    }
                    break;
                }
                case "60104": // 스케이터 펑크 — 격파한 플레이어 아이덴티티 피해 3
                    // 구간62 P5 — 격파자 추적(LastMinionDefeatCredit)을 쓴다.
                    // 조우 효과로 격파돼 격파한 플레이어가 없으면 피해도 없다.
                    PlayerState skaterCredit = LastMinionDefeatCredit;
                    if (skaterCredit != null && skaterCredit.Identity != null)
                    {
                        Say($"스케이터 펑크 격파: 격파한 플레이어({skaterCredit.Label})의 아이덴티티에게 피해 3점.");
                        DealDamage(skaterCredit.Identity, 3, false, "스케이터 펑크");
                    }
                    break;
            }
            Ui.Refresh();
        }

        /// <summary>권력 공고화(60094) — 격파된 하수인을 빌런 뒷면 부스트로.</summary>
        public void W112AfterMinionDefeated(Card minion)
        {
            if (minion == null || minion.AsMinion || GameEnded) return;
            if (W112SideSchemeInPlay("60094") == null || Villain == null) return;
            if (!EncounterDiscard.Contains(minion)) return;
            // 강화 봇 구간 C — 츄리닝 브로(60203)·츄리닝 마피아(60202)의 "격파될 때"
            // 효과가 이 카드를 끼우거나 조우 덱에 섞는 경우, 그 효과가 "격파된 뒤"
            // 강제 반응인 권력 공고화보다 먼저라 카드는 이미 버린 더미를 떠난 것으로
            // 본다. 여기서 먼저 뒷면 부스트로 가져가면 뒤의 끼우기/섞기와 겹쳐
            // 같은 인스턴스가 두 구역에 남는다. 마피아는 끼울 음모가 없을 때만
            // 기절·혼란이라 카드가 버린 더미에 남아 권력 공고화가 가져갈 수 있다.
            if (minion.Def != null && minion.Def.Code == "60203") return;
            if (minion.Def != null && minion.Def.Code == "60202" &&
                SideSchemes.Any(s => W113Code(s, "60204"))) return;
            W112GiveFacedownBoostToVillain(minion, "권력 공고화");
        }

        /// <summary>위플래시(60081) — 공격받을 때 충전 카운터 제거→공격자 피해.</summary>
        public void W112WhenAttacked(Card attacker, Card target)
        {
            // 구간62 E19 — 위플래시(60081)는 빌런 장착물이라 공격 대상은
            // 장착물 자체가 아니라 빌런이다. 예전 판정은 대상 코드가 60081인
            // 경우만 봐서 기본 공격에서도 발동하지 않았다.
            if (attacker == null || target == null || target != Villain) return;
            Card whip = W112VillainAttachment("60081");
            if (whip == null) return;
            Card charge = W112VillainAttachment("60079");
            if (charge == null || charge.Counters <= 0) return;
            charge.Counters--;
            Card top;
            int icons = V192DiscardTopBoost(out top);   // 구간14 재검수 A
            Say($"위플래시: 충전 카운터 1개 제거(남은 {charge.Counters}개) — 조우 덱 맨 위 '{(top != null ? top.Name : "없음")}' 버리기, 부스트 아이콘 {icons}개만큼 공격자에게 피해.");
            if (icons > 0 && !GameEnded) DealDamage(attacker, icons, false, "위플래시");
            Ui.Refresh();
        }

        // 구간62 E19 — 직접 피해 공격의 위플래시 중복 발동 방지(공격 1회당 1번).
        private readonly System.Collections.Generic.HashSet<Card> _w112WhiplashDoneEvents =
            new System.Collections.Generic.HashSet<Card>();
        private readonly System.Collections.Generic.HashSet<int> _w112WhiplashDoneScopes =
            new System.Collections.Generic.HashSet<int>();

        /// <summary>
        /// 위플래시(60081) — StrikeAndRetaliate를 타지 않는 [[공격]] 이벤트·
        /// (attack) 라벨 능력의 직접 피해도 "공격받을 때" 강제 난입이다.
        /// Strike 경유분은 그쪽에서 이미 해결했으므로 여기서 다시 하지 않는다.
        /// </summary>
        public void W112DirectAttacked(Card target, int amount, string source)
        {
            if (target == null || amount <= 0 || GameEnded || InEncounterEffect) return;
            if (target != Villain || W112VillainAttachment("60081") == null) return;
            if (GmwCurrentStrikeAttacker != null) return;
            if (source != null && source.Contains("압살")) return;
            bool attackEvent = CurrentEventAbilityIsAttack;
            if (!attackEvent && !CurrentAbilityIsAttack) return;
            if (attackEvent)
            {
                if (ResolvingEventCard == null || _w112WhiplashDoneEvents.Contains(ResolvingEventCard)) return;
                _w112WhiplashDoneEvents.Add(ResolvingEventCard);
            }
            else
            {
                int scopeId = CurrentEffectScopeId;
                if (scopeId <= 0 || _w112WhiplashDoneScopes.Contains(scopeId)) return;
                _w112WhiplashDoneScopes.Add(scopeId);
            }
            Card srcCard = CurrentEffectSourceCard;
            Card attacker = srcCard != null && IsCharacterCard(srcCard) && ControllerOf(srcCard) != null
                ? srcCard
                : (CurrentEffectController != null ? CurrentEffectController.Identity : Identity);
            W112WhenAttacked(attacker, target);
        }

        // ────────────────────────────────────────── 부가 음모 등장/격파

        public void W112SideSchemeRevealed(Card scheme)
        {
            if (scheme == null || IsTextBlanked(scheme)) return;
            switch (scheme.Def.Code)
            {
                case "60073": // 광적인 피의 갈망 — 단계 번호만큼 추가 위협
                {
                    int stage = W112BullseyeStage;
                    if (stage > 0)
                    {
                        Say($"광적인 피의 갈망 공개: 불스아이 단계 {stage}만큼 위협을 추가로 놓습니다.");
                        PlaceThreat(scheme, stage, "광적인 피의 갈망");
                    }
                    break;
                }
                case "60095": // 권력 다툼 — 최소 체력 하수인 격파, 하수인 나올 때까지 버리고 공개
                {
                    if (Minions.Count > 0)
                    {
                        int fewest = Minions.Min(m => m.MaxHp - m.Damage);
                        var top = Minions.Where(m => m.MaxHp - m.Damage == fewest).ToList();
                        Card victim = top.Count == 1 ? top[0]
                            : PickCharacter("권력 다툼 — 격파할 하수인", top, true);
                        if (victim != null)
                        {
                            Say($"권력 다툼 공개: 남은 체력이 가장 적은 {Josa.Eul(victim.Name)} 격파합니다.");
                            DefeatMinion(victim);
                        }
                    }
                    Card found = null;
                    // 웨이브11 검수 — 덱+버린 더미에 하수인이 없으면 재섞기로 무한 반복하므로 상한을 둔다.
                    int guard = EncounterDeck.Count + EncounterDiscard.Count;
                    while (!GameEnded && guard-- > 0)
                    {
                        Card topCard = TopEncounter();
                        if (topCard == null) break;
                        if (topCard.Def != null && topCard.Def.Kind == CardType.Minion)
                        {
                            found = topCard;
                            break;
                        }
                        Say($"권력 다툼: 조우 덱 맨 위 {Josa.QEul(topCard.Name)} 버립니다.");
                        ToEncounterDiscard(topCard);
                    }
                    if (found != null) W112RevealFound(found, "권력 다툼");
                    break;
                }
            }
            Ui.Refresh();
        }

        public void W112SideSchemeDefeated(Card scheme)
        {
            if (scheme == null || scheme.Def == null || IsTextBlanked(scheme)) return;
            switch (scheme.Def.Code)
            {
                case "60082": // 충전 중 — 충전 카운터 3개
                {
                    Card charge = W112EnsureElectricCharge();
                    if (charge != null)
                    {
                        charge.Counters += 3;
                        Say($"충전 중 격파: 전기 충전에 충전 카운터 3개(총 {charge.Counters}개).");
                    }
                    break;
                }
                case "60113a": // 신뢰 구축 — 위협 토큰+메리 워커로 뒤집어 장착
                {
                    SideSchemes.Remove(scheme);
                    scheme.Def = CardDatabase.Get("60113b");
                    scheme.Threat = 0;
                    AttachToVillain(scheme);
                    Say("신뢰 구축 격파: 메리 워커로 뒤집혀 빌런에게 장착됩니다.");
                    W112AddPsycheToken(threatToken: true, "신뢰 구축");
                    break;
                }
            }
            Ui.Refresh();
        }

        // ────────────────────────────────────────── ★부스트

        /// <summary>
        /// 구간62 E4 — 메리 세트 ★부스트(60114~60119)는 "타이포이드/블러디
        /// 메리가 활성화 중이면"이라, 악당 하수인이 부스트를 뽑아 활성화하는
        /// 경우엔 발동하지 않는다. 활성화 적 기록이 없으면 빌런으로 본다.
        /// </summary>
        public bool W112MaryActivating(bool typhoid)
        {
            Card enemy = BoostActivatingEnemy ?? Villain;
            if (enemy == null || enemy != Villain) return false;
            return typhoid ? W112IsTyphoidSide(Villain) : W112IsBloodySide(Villain);
        }

        public void W112Boost(Card boost, bool attackDealtDamage)
        {
            if (boost == null || boost.Def == null) return;
            string code = boost.Def.Code;

            // 퍼플맨 세트 부스트 — 활성화 뒤 뒷면 조우 카드로 받는다.
            if (boost.Def.Set == "purple_man" && W112IsPurpleMan(Villain) &&
                !IsTextBlanked(Villain))
            {
                W84DealFacedown(boost, Active, "퍼플맨 (부스트)");
                return;
            }

            switch (code)
            {
                case "60073": // 이 활성화 뒤 공개
                    Say("광적인 피의 갈망(부스트): 이 활성화 뒤 이 카드를 공개합니다.");
                    RevealDealtEncounterCard(boost, "광적인 피의 갈망 (부스트)", Active);
                    break;
                case "60074": // 추가 부스트·관통은 ExtraBoostCount/관통 판정이 맡는다
                    Say("모든 것이 무기다(부스트): 불스아이에게 부스트 카드 1장 추가, 이 공격은 관통을 얻습니다.");
                    break;
                case "60075": // 압살은 압살 판정이 맡는다
                    Say("빗나가지 않는 욕망(부스트): 이 활성화가 공격이면 압살을 얻습니다.");
                    break;
                case "60090":
                {
                    Card enemy = BoostActivatingEnemy ?? Villain;
                    if (enemy != null)
                    {
                        Say($"고집 센 머리(부스트): {enemy.Name}에게 강인함 상태 카드를 줍니다.");
                        AddStatus(enemy, Status.Tough, "고집 센 머리 (부스트)");
                    }
                    break;
                }
                case "60114": // 타이포이드 메리 활성화 중 간접 피해 3+소진
                    if (W112MaryActivating(typhoid: true))
                    {
                        var chars = new List<Card>();
                        if (Identity != null) chars.Add(Identity);
                        chars.AddRange(Play.Where(c => c != null && c.Def != null &&
                            c.Def.Kind == CardType.Ally && !c.AsMinion));
                        var before = chars.ToDictionary(c => c, c => c.Damage);
                        Say("염동력(부스트): 간접 피해 3점. 이렇게 피해를 받은 캐릭터는 소진됩니다.");
                        AssignDamage(3, "염동력 (부스트)");
                        foreach (Card ch in chars)
                            if (ch.Damage > before[ch] && (ch == Identity || AllPlay.Contains(ch)))
                                ch.Exhausted = true;
                    }
                    break;
                case "60115":
                    if (W112MaryActivating(typhoid: true))
                    {
                        var allies = Play.Where(c => c != null && c.Def != null &&
                            c.Def.Kind == CardType.Ally && !c.AsMinion).ToList();
                        if (allies.Count > 0)
                        {
                            Card ally = allies.Count == 1 ? allies[0]
                                : PickCharacter("사이오닉 베기(부스트) — 피해 3점을 줄 동료", allies, true);
                            if (ally != null)
                            {
                                Say($"사이오닉 베기(부스트): {ally.Name}에게 피해 3점.");
                                DealDamage(ally, 3, false, "사이오닉 베기 (부스트)");
                            }
                        }
                    }
                    break;
                case "60116":
                    if (W112MaryActivating(typhoid: true) && Identity != null)
                    {
                        Say("사이 노바(부스트): 당신은 기절합니다.");
                        AddStatus(Identity, Status.Stunned, "사이 노바 (부스트)");
                    }
                    break;
                case "60117":
                    if (W112MaryActivating(typhoid: false) && Identity != null)
                    {
                        Say("조립 갑옷(부스트): 당신은 혼란합니다.");
                        AddStatus(Identity, Status.Confused, "조립 갑옷 (부스트)");
                    }
                    break;
                case "60118":
                    if (W112MaryActivating(typhoid: false) && Identity != null)
                    {
                        Say("칼날 세례(부스트): 피해 2점을 받습니다.");
                        DealDamage(Identity, 2, false, "칼날 세례 (부스트)");
                    }
                    break;
                case "60119":
                    if (W112MaryActivating(typhoid: false) && Villain != null)
                    {
                        Say("고철 방벽(부스트): 블러디 메리에게 강인함 상태 카드를 줍니다.");
                        AddStatus(Villain, Status.Tough, "고철 방벽 (부스트)");
                    }
                    break;
                case "60120": // 추가 부스트는 ExtraBoostCount가 맡는다
                    Say("핸드의 감시자(부스트): 활성화하는 적에게 부스트 카드 1장을 추가로 줍니다.");
                    break;
            }
            Ui.Refresh();
        }

        // ────────────────────────────────────────── 의무·클릭 행동

        /// <summary>"싸워라/보호하라/섬겨라"(60105~60107) — 플레이 영역에 남는다.</summary>
        public bool W112ResolveObligation(Card c)
        {
            if (c == null || c.Def == null) return false;
            if (!W112Code(c, "60105") && !W112Code(c, "60106") && !W112Code(c, "60107"))
                return false;
            c.Zone = Zone.Play;
            c.Owner = Active;
            if (c.Counters <= 0) c.Counters = 3;
            if (!Play.Contains(c)) Play.Add(c);
            Say($"{c.Name}: {Active.Label}의 플레이 영역에 남습니다. (강제 행동: 소진+명령 카운터 제거, 남은 카운터 {c.Counters}개)");
            Ui.Refresh();
            return true;
        }

        public bool W112IsActivatable(Card c) => c != null && c.Def != null &&
            new[] { "60079", "60090", "60105", "60106", "60107", "60114" }.Contains(c.Def.Code);

        /// <summary>클릭 행동 — 히어로 행동 장착물·명령 의무 강제 행동.</summary>
        public bool W112CardAction(Card c)
        {
            if (c == null || c.Def == null) return false;
            switch (c.Def.Code)
            {
                case "60079": // 전기 충전 히어로 행동
                {
                    if (Form != Form.Hero) { Say("전기 충전: 히어로 형태에서만 쓸 수 있습니다."); Ui.Sound(SoundKind.Deny); return true; }
                    if (c.Counters <= 0) { Say("전기 충전: 충전 카운터가 없습니다."); Ui.Sound(SoundKind.Deny); return true; }
                    if (!W112SpendEnergyOrTwo("전기 충전", "60079")) return true;
                    c.Counters--;
                    Say($"전기 충전: 충전 카운터 1개 제거(남은 {c.Counters}개).");
                    Ui.Refresh();
                    return true;
                }
                case "60090": // 고집 센 머리 히어로 행동
                {
                    if (Form != Form.Hero) { Say("고집 센 머리: 히어로 형태에서만 쓸 수 있습니다."); Ui.Sound(SoundKind.Deny); return true; }
                    if (!W93SpendMix("emp", "고집 센 머리", "60090")) return true;
                    W112DiscardAttachment(c, "고집 센 머리");
                    return true;
                }
                case "60114": // 염동력 히어로 행동
                {
                    if (Form != Form.Hero) { Say("염동력: 히어로 형태에서만 쓸 수 있습니다."); Ui.Sound(SoundKind.Deny); return true; }
                    if (!W93SpendMix("mm", "염동력", "60114")) return true;
                    W112DiscardAttachment(c, "염동력");
                    return true;
                }
                case "60105":
                case "60106":
                case "60107": // 명령 의무 강제 행동
                {
                    PlayerState owner = c.Owner ?? Active;
                    if (owner != Active)
                    {
                        Say($"{c.Name}: 붙은 플레이어만 발동할 수 있습니다.");
                        Ui.Sound(SoundKind.Deny);
                        return true;
                    }
                    if (c.Exhausted)
                    {
                        Say($"{c.Name}: 이미 소진되었습니다.");
                        Ui.Sound(SoundKind.Deny);
                        return true;
                    }
                    if (c.Counters <= 0)
                    {
                        Say($"{c.Name}: 명령 카운터가 없습니다.");
                        Ui.Sound(SoundKind.Deny);
                        return true;
                    }
                    c.Exhausted = true;
                    c.Counters--;
                    if (W112Code(c, "60105"))
                    {
                        var chars = new List<Card>();
                        foreach (PlayerState p in PlayersInPlayerOrder())
                        {
                            if (p == null || p.Defeated) continue;
                            // "a hero or ally" — 일상 형태 아이덴티티는 대상이 아니다.
                            if (p.Identity != null && p.Form == Form.Hero) chars.Add(p.Identity);
                            chars.AddRange(p.Play.Where(x => x != null && x.Def != null &&
                                x.Def.Kind == CardType.Ally && !x.AsMinion));
                        }
                        // 2026-12-24 — 강제 행동(불이익)이라 대상 취소로 피해만 건너뛸 수 없다.
                        Card target = chars.Count == 1 ? chars[0]
                            : PickCharacter("\"싸워라.\" — 피해 2점을 줄 히어로/동료", chars, true);
                        if (target != null)
                        {
                            Say($"\"싸워라.\": {target.Name}에게 피해 2점. (명령 카운터 {c.Counters}개 남음)");
                            DealDamage(target, 2, false, "\"싸워라.\"");
                        }
                    }
                    else if (W112Code(c, "60106"))
                    {
                        if (Villain != null)
                        {
                            Say($"\"보호하라.\": 빌런에게 강인함 상태 카드를 줍니다. (명령 카운터 {c.Counters}개 남음)");
                            AddStatus(Villain, Status.Tough, "\"보호하라.\"");
                        }
                    }
                    else
                    {
                        Say($"\"섬겨라.\": 메인 음모에 위협 2개를 놓습니다. (명령 카운터 {c.Counters}개 남음)");
                        // 구간62 E13 — 의무가 붙은 플레이어의 메인 음모에 놓는다.
                        PlaceThreat(W113MainSchemeFor(owner), 2, "\"섬겨라.\"");
                    }
                    if (c.Counters <= 0 && Play.Contains(c))
                    {
                        Play.Remove(c);
                        Say($"{c.Name}: 명령 카운터가 떨어져 버립니다.");
                        ToEncounterDiscard(c);
                    }
                    Ui.Refresh();
                    return true;
                }
            }
            return false;
        }

        /// <summary>명령 의무(60105~60107) 강제 행동 미사용 확인 — 턴 종료 시 강제 실행.</summary>
        public void W112CheckCommandForced(PlayerState player)
        {
            if (GameEnded || player == null || player.Defeated) return;
            foreach (Card command in player.Play.Where(c => c.Def != null &&
                         (W112Code(c, "60105") || W112Code(c, "60106") || W112Code(c, "60107")) &&
                         !c.Exhausted && c.Counters > 0).ToList())
            {
                using (As(player)) W112CardAction(command);
                if (GameEnded) return;
            }
        }

        /// <summary>
        /// 전력 고갈(60080) — 업그레이드가 준비되려 할 때 강제 난입.
        /// 구간62 A2 — 자연 준비 루프뿐 아니라 TryReady(카드 효과 준비)에서도
        /// 부른다. 장착된 업그레이드(Play 목록에 없음)도 대상이다.
        /// </summary>
        public bool W112UpgradeReadyAllowed(Card c)
        {
            if (c == null || c.Def == null || c.Def.Kind != CardType.Upgrade || !c.Exhausted)
                return true;
            PlayerState owner = W112UpgradeController(c);
            if (owner == null || owner.Identity == null) return true;
            Card drained = owner.Identity.Attachments.FirstOrDefault(a =>
                W112Code(a, "60080") && !IsTextBlanked(a));
            if (drained == null) return true;
            using (As(owner))
            {
                Say($"전력 고갈: {Josa.QIga(c.Name)} 준비되려 합니다.");
                if (!W112SpendEnergyOrTwo("전력 고갈", "60080"))
                {
                    Say($"전력 고갈: 자원을 내지 않아 {Josa.QEun(c.Name)} 준비되지 않습니다.");
                    return false;
                }
                drained.Counters--;
                Say($"전력 고갈: 배출 카운터 1개 제거(남은 {drained.Counters}개). {Josa.QIga(c.Name)} 준비됩니다.");
                if (drained.Counters <= 0) W112DiscardAttachment(drained, "전력 고갈");
            }
            Ui.Refresh();
            return true;
        }

        /// <summary>업그레이드를 조종하는 플레이어(장착물은 호스트 조종자 기준).</summary>
        public PlayerState W112UpgradeController(Card c)
        {
            if (c == null) return null;
            PlayerState owner = ControllerOf(c);
            if (owner != null && (owner.Play.Contains(c) || owner.Identity == c)) return owner;
            if (c.Host != null)
            {
                PlayerState hostOwner = Players.FirstOrDefault(p => p != null &&
                    (p.Identity == c.Host || p.Play.Contains(c.Host)));
                if (hostOwner != null) return hostOwner;
            }
            return owner;
        }

        /// <summary>전력 고갈이 붙어 있어 이 업그레이드 준비에 자원이 필요한가(조회 전용).</summary>
        public bool W112UpgradeReadyNeedsPayment(Card c)
        {
            if (c == null || c.Def == null || c.Def.Kind != CardType.Upgrade || !c.Exhausted)
                return false;
            PlayerState owner = W112UpgradeController(c);
            return owner != null && owner.Identity != null &&
                   owner.Identity.Attachments.Any(a => W112Code(a, "60080") && !IsTextBlanked(a));
        }

        // ────────────────────────────────────────── 공격 종료 훅

        /// <summary>
        /// 적 공격 종료 뒤 — 레이디 불스아이 추가 부스트, 치명적인 사이 히어로 반응,
        /// 끈질긴 추격 동료 제거. AttackPlayer 말미에서 부른다.
        /// </summary>
        public void W112AfterEnemyAttack(Card attacker, Card targetedAlly)
        {
            if (GameEnded || attacker == null) return;
            if (attacker == Villain)
                W112LastAttackedCharacter = targetedAlly ?? LastDefender ?? Identity;

            // 구간61 P6 — 레이디 불스아이(60072) 추가 부스트는 공격 종료 뒤가 아니라
            // 부스트 해결 시점(DrawBoostCards)에서 준다. 여기서 다시 주지 않는다.

            // 치명적인 사이(60070) — 히어로가 방어한 뒤 서로 다른 자원 2개로 버리기.
            if (attacker == Villain && W112IsBullseye(Villain) && targetedAlly == null &&
                LastDefender == null && !LastAttackUndefended)
            {
                Card sai = W112VillainAttachment("60070");
                PlayerState defender = LastDefenderPlayer ?? Active;
                if (sai != null && defender != null && defender.Form == Form.Hero && !GameEnded)
                {
                    using (As(defender))
                    {
                        var p = new ChoicePrompt
                        {
                            Title = "치명적인 사이",
                            Message = "히어로가 불스아이의 공격을 방어했습니다. 서로 다른 자원 2개를 소비해 치명적인 사이를 버릴까요?",
                            PreviewCode = "60070",
                            Mode = ChoiceMode.Interrupt,
                            CancelLabel = "넘어간다",
                            PlayerIndex = defender.Index,
                        };
                        p.Add("[energy] [mental] 자원을 소비한다");
                        p.Add("[energy] [physical] 자원을 소비한다");
                        p.Add("[mental] [physical] 자원을 소비한다");
                        int pick = Choose(p);
                        string mix = pick == 0 ? "em" : pick == 1 ? "ep" : pick == 2 ? "mp" : null;
                        if (mix != null && W93SpendMix(mix, "치명적인 사이", "60070"))
                            W112DiscardAttachment(sai, "치명적인 사이");
                    }
                }
            }

            // 끈질긴 추격(60071) — 공격이 장착 동료를 격파하면 게임에서 제거.
            if (W112PursuitAlly != null && targetedAlly == W112PursuitAlly)
            {
                Card ally = W112PursuitAlly;
                W112PursuitAlly = null;
                // 대기 3번 — 초인 유괴 아래 끼워진 동료는 격파된 게 아니다.
                bool allyAbducted = ally.Host != null && ally.Host.Def != null && ally.Host.Def.Code == "50081";
                if (!allyAbducted && !AllPlay.Contains(ally) && !GameEnded)
                    W112RemoveFromGame(ally, "끈질긴 추격");
            }
            Ui.Refresh();
        }

        /// <summary>
        /// 빌런 공격 종료 뒤 — 판돈 올리기 정리, 해머헤드 기절, 에너지 개틀링건 재공격.
        /// </summary>
        public void W112AfterVillainAttack()
        {
            if (Villain == null) { W112ElectricOverkill = false; return; }

            // 판돈 올리기(60069)
            if (W112RaiseStakesCard != null)
            {
                Card raise = W112RaiseStakesCard;
                W112RaiseStakesCard = null;
                Card defeated = W112RaiseSnapshot.FirstOrDefault(ch =>
                    ch != null && ch.Def != null &&
                    // 대기 3번 — 초인 유괴 아래 끼워진 동료는 격파된 게 아니다.
                    ((ch.Def.Kind == CardType.Ally && !AllPlay.Contains(ch) &&
                      !(ch.Host != null && ch.Host.Def != null && ch.Host.Def.Code == "50081")) ||
                     Players.Any(p => p != null && p.Defeated && p.Identity == ch)));
                W112RaiseSnapshot.Clear();
                if (raise.Host == Villain)
                {
                    Villain.Attachments.Remove(raise);
                    raise.Host = null;
                    if (defeated != null)
                    {
                        if (defeated.Def.Kind == CardType.Ally)
                            W112RemoveFromGame(defeated, "판돈 올리기");
                        W112RemoveFromGame(raise, "판돈 올리기");
                    }
                    else
                    {
                        raise.Zone = Zone.EncounterDeck;
                        raise.FaceDown = true;
                        EncounterDeck.Add(raise);
                        Shuffle(EncounterDeck);
                        Say("판돈 올리기: 아군 캐릭터가 격파되지 않아 조우 덱에 섞어 넣습니다.");
                    }
                }
            }

            // 해머헤드 — 공격해 피해를 준 캐릭터 기절(이미 기절이면 추가 피해).
            if (!GameEnded && W112IsHammerhead(Villain) && !IsTextBlanked(Villain))
            {
                int extraDmg = W112Code(Villain, "60088") ? 2 : 1;
                foreach (Card ch in LastAttackDamagedCharacters.ToList())
                {
                    if (GameEnded) break;
                    if (ch == null || ch.Def == null) continue;
                    bool friendly = Players.Any(p => p != null && p.Identity == ch) ||
                                    AllPlay.Contains(ch);
                    if (!friendly) continue;
                    if (ch.Stunned)
                    {
                        Say($"해머헤드: {Josa.Iga(ch.Name)} 이미 기절 상태라 피해 {extraDmg}점을 추가로 줍니다.");
                        DealDamage(ch, extraDmg, false, "해머헤드");
                    }
                    else
                    {
                        Say($"해머헤드: 공격으로 피해를 준 {Josa.Eul(ch.Name)} 기절시킵니다.");
                        AddStatus(ch, Status.Stunned, "해머헤드");
                    }
                }
            }

            // 에너지 개틀링건(60089) — 공격받은 캐릭터가 격파되지 않았으면 재공격.
            Card gatling = W112VillainAttachment("60089");
            Card attacked = W112LastAttackedCharacter;
            if (!GameEnded && gatling != null && !W112GatlingInProgress && attacked != null)
            {
                bool alive = Players.Any(p => p != null && !p.Defeated && p.Identity == attacked) ||
                             AllPlay.Contains(attacked);
                if (alive)
                {
                    W112DiscardAttachment(gatling, "에너지 개틀링건");
                    Say($"에너지 개틀링건: 해머헤드가 {Josa.Eul(attacked.Name)} 다시 공격합니다.");
                    W112GatlingInProgress = true;
                    try
                    {
                        if (attacked.Def != null && attacked.Def.Kind == CardType.Ally)
                        {
                            DeferAttackBoost(Villain, 1, () => DrawBoostCards(1, "에너지 개틀링건", BoostKind.Attack,
                                VillainAtk, Villain));   // 구간5B
                            AttackPlayer(VillainAtk, EnemyAttackHasOverkill(Villain),
                                false, "에너지 개틀링건", true, Villain, attacked);
                            if (!GameEnded) ResolveBoostEffects(true);
                        }
                        else
                        {
                            VillainAttacks("에너지 개틀링건");
                        }
                    }
                    finally { W112GatlingInProgress = false; }
                }
            }

            W112ElectricOverkill = false;
            W112ForceOverkillNextAttack = false;
            Ui.Refresh();
        }

        /// <summary>빌런 암약 종료 뒤 — 일렉트로 충전, 손상된 척추 회복.</summary>
        public void W112AfterVillainSchemes()
        {
            if (Villain == null || GameEnded) return;

            if (W112IsElectro(Villain) && !IsTextBlanked(Villain))
            {
                Card charge = W112EnsureElectricCharge();
                if (charge != null)
                {
                    int n = W112Code(Villain, "60078") ? 2 : 1;
                    charge.Counters += n;
                    Say($"일렉트로: 암약한 뒤 전기 충전에 충전 카운터 {n}개(총 {charge.Counters}개).");
                }
            }

            Card damaged = W112VillainAttachment("60068b");
            if (damaged != null)
            {
                damaged.Counters = Math.Max(0, damaged.Counters - 3);
                Say($"손상된 척추: 불스아이가 암약한 뒤 피해 3점을 제거합니다. (남은 피해 {damaged.Counters}점)");
                if (damaged.Counters <= 0) W112FlipSpine(damaged, "60068a");
            }
            Ui.Refresh();
        }
    }
}
