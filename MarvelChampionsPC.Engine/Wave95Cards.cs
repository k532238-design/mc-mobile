using System;
using System.Collections.Generic;
using System.Linq;

namespace MarvelChampionsPC.Engine
{
    /// <summary>
    /// Wave 9 — 블랙 팬서(슈리) 팩(코드 51) 카드별 효과.
    /// 공용 상태·반응 훅은 Wave95.cs, 등록은 Cards/Handlers/Wave95Handlers.cs.
    /// </summary>
    public sealed partial class Game
    {
        // ══════════════════════════════════════════════ 아이덴티티 행동

        /// <summary>블랙 팬서(51001a)는 반응만 있어 직접 행동이 없다.</summary>
        public bool W95HeroSpecial()
        {
            if (HeroDef == null || HeroDef.Code != "51001a") return false;
            Say("블랙 팬서: 기본 능력을 사용한 뒤 [[블랙 팬서]] 업그레이드의 특별 능력을 해결하는 반응만 있습니다.");
            return true;
        }

        /// <summary>슈리(51001b) 발명가 — 소진 → 덱에서 [[블랙 팬서]]/[[테크]] 업그레이드를 비용 -2로 플레이. 라운드당 1회.</summary>
        public int W95InventorRound = -1;

        public bool W95AlterEgoSpecial()
        {
            if (HeroDef == null || HeroDef.Code != "51001a") return false;
            if (Form != Form.AlterEgo)
            {
                Say("발명가: 일상 형태(슈리)에서만 사용할 수 있습니다.");
                Ui.Sound(SoundKind.Deny);
                return true;
            }
            if (Identity != null && IsTextBlanked(Identity))
            {
                Say("발명가: 아이덴티티 본문이 무효입니다.");
                Ui.Sound(SoundKind.Deny);
                return true;
            }
            if (Identity.Exhausted)
            {
                Say("슈리가 이미 소진되었습니다.");
                Ui.Sound(SoundKind.Deny);
                return true;
            }
            if (W95InventorRound == Round)
            {
                Say("발명가는 라운드당 1회만 사용할 수 있습니다.");
                Ui.Sound(SoundKind.Deny);
                return true;
            }
            var cands = Deck.Where(c => c != null && c.Def != null &&
                c.Def.Kind == CardType.Upgrade &&
                (HasTrait(c, "Black Panther") || HasTrait(c, "Tech")) &&
                !(c.Def.Unique && DuplicateUniqueInPlay(c)) &&
                !(c.Def.MaxOnePerPlayer && Play.Any(x => x.Def != null && x.Def.Code == c.Def.Code)))
                .ToList();
            if (cands.Count == 0)
            {
                Say("발명가: 덱에 플레이할 수 있는 [[블랙 팬서]]/[[테크]] 업그레이드가 없습니다.");
                Shuffle(Deck);
                return true;
            }
            var p = new ChoicePrompt
            {
                Title = "발명가",
                Message = "덱에서 [[블랙 팬서]] 또는 [[테크]] 업그레이드 1장을 찾아 자원 비용을 2 줄여 플레이합니다.",
                PreviewCode = "51001b",
                CancelLabel = "취소"
            };
            foreach (Card c in cands)
                p.Add(c.Name + " (비용 " + Math.Max(0, ComputeCost(c.Def) - 2) + ")", c);
            int pick = Choose(p);
            if (pick < 0 || pick >= p.Options.Count) return true;
            Card found = (Card)p.Options[pick].Tag;
            int cost = Math.Max(0, ComputeCost(found.Def) - 2);
            if (cost > 0)
            {
                if (!CanAfford(cost, found))
                {
                    Say("발명가: 비용 " + Josa.Eul(cost) + " 지불할 자원이 부족합니다.");
                    Ui.Sound(SoundKind.Deny);
                    return true;
                }
                var req = new PaymentRequest
                {
                    Title = "발명가",
                    CardKo = found.Def.Ko,
                    Message = "비용 " + Josa.Eul(cost) + " 지불하세요. (발명가로 -2)",
                    Card = found.Def,
                    PlayingCard = found,
                    Cost = cost
                };
                req.Options.AddRange(BuildPaymentOptions(found));
                PaymentResult pay = Ui.Pay(req);
                if (pay == null || pay.Cancelled) return true;
                if (!PaymentMeets(req, pay)) { Ui.Sound(SoundKind.Deny); return true; }
                ApplyPayment(pay, cost, found);
            }
            else ConsumeOneShotDiscounts(found);
            Identity.Exhausted = true;
            W95InventorRound = Round;
            Deck.Remove(found);
            Shuffle(Deck);
            ResetCard(found);
            Say("발명가: 슈리를 소진하고 덱에서 " + Josa.Eul(found.Name) + " 플레이합니다. (비용 -2)");
            W71PutCardIntoPlay(found, "발명가");
            Ui.Refresh();
            return true;
        }

        // ══════════════════════════════════════════════ 이벤트

        public void W95ResolveEvent(Card card)
        {
            if (card == null || card.Def == null || GameEnded) return;
            switch (card.Def.Code)
            {
                case "51003": // 발톱 강타 — 피해 4, 이어서 특별 1장
                {
                    Card t = PickEnemy("발톱 강타 — 피해 4");
                    if (t != null)
                    {
                        Ui.Animate(AnimKind.HeroStrike, t.Uid, "4");
                        Ui.Pause(220);
                        StrikeAndRetaliate(Identity, t, 4, "발톱 강타", true);   // 구간51 E2 — (attack) 라벨이라 보복·공격 기록 경유
                    }
                    if (!GameEnded) W95OfferResolveOneSpecial(Active, "발톱 강타", "51003", mandatory: true);   // 구간51 P2
                    break;
                }
                case "51004": // 은밀한 사냥 — 위협 3 제거, 이어서 특별 1장
                {
                    Card sch = PickSchemeForThreatRemoval(3);
                    if (sch != null) RemoveThreat(sch, 3, "은밀한 사냥", ThreatRemovalSource.HeroThwart);
                    if (!GameEnded) W95OfferResolveOneSpecial(Active, "은밀한 사냥", "51004", mandatory: true);   // 구간51 P2
                    break;
                }
                case "51005": // 와칸다 포에버! — 전부 원하는 순서로
                    W95ResolveSpecialSequence(Active, -1, "와칸다 포에버!", mandatory: true);   // 구간51 P2 — each
                    break;
                case "51015": // 잠입 — 숫자 선택, 조우 덱에서 버리고 그만큼 위협 제거, 하수인 1명 교전 배치
                {
                    var p = new ChoicePrompt
                    {
                        Title = "잠입",
                        Message = "1~5 중 숫자를 고르세요. 조우 덱 위에서 그만큼 버리고, 버린 카드 수만큼 위협을 제거합니다.",
                        PreviewCode = "51015",
                        Cancelable = false
                    };
                    for (int n = 1; n <= 5; n++) p.Add(n + "장 버린다");
                    int pick = Choose(p);
                    int count = pick >= 0 && pick < 5 ? pick + 1 : 1;
                    var discarded = new List<Card>();
                    // 근사 구조 개선 — 덱 버리기는 덱이 비면 멈춘다(확정 판정).
                    // TopEncounter는 재섞으므로 쓰지 않고 있는 카드만 버린다.
                    for (int i = 0; i < count && EncounterDeck.Count > 0; i++)
                    {
                        Card top = EncounterDeck[0];
                        EncounterDeck.RemoveAt(0);
                        discarded.Add(top);
                        Say("잠입: 조우 덱 위에서 " + Josa.Eul(top.Name) + " 버립니다.");
                        ToEncounterDiscard(top);
                    }
                    if (discarded.Count > 0 && !GameEnded)
                    {
                        Card sch = PickSchemeForThreatRemoval(discarded.Count);
                        if (sch != null) RemoveThreat(sch, discarded.Count, "잠입", ThreatRemovalSource.HeroThwart);
                    }
                    var minions = discarded.Where(c => c.Def != null &&
                        c.Def.Kind == CardType.Minion && EncounterDiscard.Contains(c)).ToList();
                    if (minions.Count > 0 && !GameEnded)
                    {
                        Card m = minions.Count == 1 ? minions[0]
                            : PickCharacter("잠입 — 교전 상태로 놓을 하수인", minions);
                        if (m != null && EncounterDiscard.Contains(m))
                        {
                            EncounterDiscard.Remove(m);
                            Say("잠입: " + Josa.Eul(m.Name) + " 당신과 교전 중인 상태로 플레이 영역에 놓습니다.");
                            PutMinion(m, false);
                        }
                    }
                    break;
                }
                case "51025": // 팬서의 심장 — 탐색해 놓고 특별 최대 4장
                {
                    var cands = new List<Card>();
                    cands.AddRange(Deck.Where(c => c != null && c.Def != null &&
                        c.Def.Kind == CardType.Upgrade && HasTrait(c, "Black Panther")));
                    cands.AddRange(Discard.Where(c => c != null && c.Def != null &&
                        c.Def.Kind == CardType.Upgrade && HasTrait(c, "Black Panther")));
                    if (cands.Count == 0)
                    {
                        Say("팬서의 심장: 덱과 버린 더미에 [[블랙 팬서]] 업그레이드가 없습니다.");
                    }
                    else
                    {
                        var p = new ChoicePrompt
                        {
                            Title = "팬서의 심장",
                            Message = "덱과 버린 더미에서 [[블랙 팬서]] 업그레이드 1장을 찾아 플레이 영역에 놓습니다.",
                            PreviewCode = "51025",
                            CancelLabel = "찾지 않는다"
                        };
                        foreach (Card c in cands) p.Add(c.Name, c);
                        int pick = Choose(p);
                        if (pick >= 0 && pick < p.Options.Count)
                        {
                            Card found = (Card)p.Options[pick].Tag;
                            Deck.Remove(found);
                            Discard.Remove(found);
                            ResetCard(found);
                            Say("팬서의 심장: " + Josa.Eul(found.Name) + " 찾아 플레이 영역에 놓습니다.");
                            W71PutCardIntoPlay(found, "팬서의 심장");
                        }
                    }
                    Shuffle(Deck);
                    if (!GameEnded) W95ResolveSpecialSequence(Active, 4, "팬서의 심장");   // up to 4 — 중간 종료 가능(P2)
                    break;
                }
            }
            Ui.Refresh();
        }

        /// <summary>팬서의 심장 팀업 조건 — 구간51 P1: RRG TEAM-UP대로 제목/부제가 맞는
        /// 우호 캐릭터(아이덴티티 일상 형태·동료 포함)가 둘 다 플레이에 있으면 된다.
        /// 티찰라 쪽은 아이덴티티 01040a·동료 51002(티찰라)·23012(블랙 팬서/티찰라),
        /// 슈리 쪽은 아이덴티티 51001a·동료 01041(슈리) — 공용 표(W63)와 같은 판정을 쓴다.
        /// 히어로 행동이라 내는 플레이어의 히어로 형태는 핸들러가 따로 검사한다.</summary>
        public string W95PlayBlock(Card card)
        {
            if (!W95Code(card, "51025")) return null;
            if (!W63TeamUpCharactersInPlay("51025"))
                return "팬서의 심장: 팀업(블랙 팬서/티찰라와 블랙 팬서/슈리) — 두 캐릭터가 모두 플레이 영역에 있어야 합니다.";
            return null;
        }

        // ══════════════════════════════════════════════ 서포트·업그레이드 활성화

        public void W95Activate(Card card)
        {
            if (card == null || card.Def == null || GameEnded) return;
            PlayerState controller = ControllerOf(card) ?? card.Owner ?? Active;
            using (As(controller))
            {
                switch (card.Def.Code)
                {
                    case "51007": // 코끼리 코 — 일상 행동: 이 카드 + 다른 [[와칸다]] 동료/서포트 최대 2장 소진 → 그만큼 드로우
                    {
                        if (Form != Form.AlterEgo) { Say("코끼리 코: 일상 형태에서만 사용할 수 있습니다."); Ui.Sound(SoundKind.Deny); return; }
                        if (card.Exhausted) { Say("코끼리 코는 이미 소진되었습니다."); Ui.Sound(SoundKind.Deny); return; }
                        var others = Play.Where(c => c != card && c.Def != null && !c.Exhausted &&
                            (c.Def.Kind == CardType.Ally || c.Def.Kind == CardType.Support) &&
                            HasTrait(c, "Wakanda")).ToList();
                        var chosen = new List<Card> { card };
                        while (chosen.Count < 3 && others.Count > 0)
                        {
                            var p = new ChoicePrompt
                            {
                                Title = "코끼리 코",
                                Message = "함께 소진할 다른 [[와칸다]] 동료/서포트를 고르세요. (최대 2장, 지금 " +
                                          (chosen.Count - 1) + "장 선택)",
                                PreviewCode = "51007",
                                CancelLabel = "여기까지 소진한다"
                            };
                            foreach (Card c in others) p.Add(c.Name + " 소진", c);
                            int pick = Choose(p);
                            if (pick < 0 || pick >= p.Options.Count) break;
                            Card sel = (Card)p.Options[pick].Tag;
                            chosen.Add(sel);
                            others.Remove(sel);
                        }
                        foreach (Card c in chosen) c.Exhausted = true;
                        Say("코끼리 코: 카드 " + chosen.Count + "장을 소진해 카드 " + chosen.Count + "장을 뽑습니다.");
                        DrawToHand(chosen.Count);
                        break;
                    }
                    case "51008": // 라몬다 여왕 — 일상 행동: 소진 → [[와칸다]] 일상 캐릭터 REC만큼 치료
                    {
                        if (Form != Form.AlterEgo) { Say("라몬다 여왕: 일상 형태에서만 사용할 수 있습니다."); Ui.Sound(SoundKind.Deny); return; }
                        if (card.Exhausted) { Say("라몬다 여왕은 이미 소진되었습니다."); Ui.Sound(SoundKind.Deny); return; }
                        var targets = Players.Where(p => !p.Defeated && p.Identity != null &&
                            p.Form == Form.AlterEgo && HasTrait(p.Identity, "Wakanda")).ToList();
                        if (targets.Count == 0) { Say("라몬다 여왕: [[와칸다]] 일상 캐릭터가 없습니다."); return; }
                        PlayerState tgt = targets.Count == 1 ? targets[0]
                            : ChooseOnePlayer("라몬다 여왕 — 치료할 일상 캐릭터",
                                "그 캐릭터의 회복 수치만큼 피해를 치료합니다.",
                                p => targets.Contains(p));
                        if (tgt == null) return;
                        card.Exhausted = true;
                        int rec = Math.Max(0, tgt.AlterDef.Rec);
                        Say("라몬다 여왕: " + tgt.AlterName + "의 피해 " + rec + "점을 치료합니다.");
                        Heal(tgt.Identity, rec);
                        break;
                    }
                    case "51009": // 아자-아단나 — 소진 → 버린 더미의 아이덴티티 고유 카드 1장을 덱에 섞기
                    {
                        if (card.Exhausted) { Say("아자-아단나는 이미 소진되었습니다."); Ui.Sound(SoundKind.Deny); return; }
                        string set = HeroDef != null ? HeroDef.Set : null;
                        var cands = Discard.Where(c => c != null && c.Def != null &&
                            !string.IsNullOrEmpty(set) && c.Def.Set == set).ToList();
                        if (cands.Count == 0) { Say("아자-아단나: 버린 더미에 아이덴티티 고유 카드가 없습니다."); return; }
                        Card pick = cands.Count == 1 ? cands[0]
                            : PickCharacter("아자-아단나 — 덱에 섞어 넣을 카드", cands);
                        if (pick == null) return;
                        card.Exhausted = true;
                        Discard.Remove(pick);
                        ResetCard(pick);
                        pick.Zone = Zone.Deck;
                        Deck.Add(pick);
                        Shuffle(Deck);
                        Say("아자-아단나: " + Josa.Eul(pick.Name) + " 덱에 섞어 넣습니다.");
                        break;
                    }
                    case "51030": // 도라 밀라제 — 소진 → 동료 특별 해결 + 그 동료 피해 1 치료
                    {
                        if (card.Exhausted) { Say("도라 밀라제는 이미 소진되었습니다."); Ui.Sound(SoundKind.Deny); return; }
                        if (IsTextBlanked(card)) { Say("도라 밀라제: 본문이 무효화되어 사용할 수 없습니다."); Ui.Sound(SoundKind.Deny); return; }   // 구간51 A1
                        // 구간51 P3 — "1 [[Dora Milaje]] ally"에 you control이 없어 전 플레이어 후보.
                        var allies = AllPlay.Where(c => c != null && c.Def != null &&
                            c.Def.Kind == CardType.Ally && HasTrait(c, "Dora Milaje") && !IsTextBlanked(c)).ToList();   // 구간51 A1
                        if (allies.Count == 0) { Say("도라 밀라제: [[도라 밀라제]] 동료가 없습니다."); return; }
                        Card pick = allies.Count == 1 ? allies[0]
                            : PickCharacter("도라 밀라제 — 특별 능력을 해결할 동료", allies);
                        if (pick == null) return;
                        card.Exhausted = true;
                        Say("도라 밀라제: " + pick.Name + "의 특별 능력을 해결합니다.");
                        W95ResolveDoraSpecial(controller, pick);
                        if (!GameEnded && AllPlay.Contains(pick) && pick.Damage > 0)
                        {
                            Heal(pick, 1);
                            Say("도라 밀라제: " + pick.Name + "의 피해 1점을 치료합니다.");
                        }
                        break;
                    }
                    case "51040": // 에너지 곤봉 — 히어로 행동: 장착된 적이 공격, 뒤에 버리고 드로우
                    {
                        if (Form != Form.Hero) { Say("에너지 곤봉: 히어로 형태에서만 사용할 수 있습니다."); Ui.Sound(SoundKind.Deny); return; }
                        Card host = card.Host;
                        if (host == null) { Say("에너지 곤봉: 장착된 적이 없습니다."); return; }
                        Say("에너지 곤봉: " + Josa.Iga(host.Name) + " 당신을 공격합니다.");
                        if (host == Villain) VillainAttacks("에너지 곤봉");
                        else if (Minions.Contains(host)) MinionAttack(host, false, false, 0, true);
                        if (!GameEnded && host.Attachments.Contains(card))
                        {
                            host.Attachments.Remove(card);
                            card.Host = null;
                            ToEncounterDiscard(card);
                            Say("에너지 곤봉: 공격 뒤 버리고 카드 1장을 뽑습니다.");
                            DrawToHand(1);
                        }
                        break;
                    }
                    default:
                        break;
                }
            }
            Ui.Refresh();
        }

        // ══════════════════════════════════════════════ 동료 등장

        /// <summary>매니폴드(51014) — 플레이어 선택, 그 플레이어가 덱·버린 더미에서 플레이어 부가 음모를 손으로.</summary>
        public void W95AllyEnter(Card ally)
        {
            if (!W95Code(ally, "51014") || GameEnded || IsTextBlanked(ally)) return;
            PlayerState controller = ControllerOf(ally) ?? ally.Owner ?? Active;
            using (As(controller))
            {
                if (!W95Ask("매니폴드",
                        "플레이어 한 명을 골라 그 플레이어가 덱과 버린 더미에서 플레이어 부가 음모 1장을 찾아 손에 넣을까요?",
                        "51014", "반응 사용"))
                    return;
                PlayerState chosen = PlayerCount > 1
                    ? ChooseOnePlayer("매니폴드 — 대상 플레이어",
                        "그 플레이어가 덱과 버린 더미에서 플레이어 부가 음모 1장을 찾아 손에 넣습니다.")
                    : controller;
                if (chosen == null) chosen = controller;
                using (As(chosen))
                {
                    var cands = new List<Card>();
                    cands.AddRange(Deck.Where(c => c != null && c.Def != null &&
                        c.Def.Kind == CardType.PlayerSideScheme));
                    cands.AddRange(Discard.Where(c => c != null && c.Def != null &&
                        c.Def.Kind == CardType.PlayerSideScheme));
                    if (cands.Count == 0)
                    {
                        Say("매니폴드: " + chosen.Label + "의 덱과 버린 더미에 플레이어 부가 음모가 없습니다.");
                    }
                    else
                    {
                        Card pick = cands.Count == 1 ? cands[0]
                            : PickCharacter("매니폴드 — 손에 넣을 플레이어 부가 음모", cands);
                        if (pick != null)
                        {
                            Deck.Remove(pick);
                            Discard.Remove(pick);
                            ResetCard(pick);
                            pick.Zone = Zone.Hand;
                            EnterHand(Active, pick);
                            Say("매니폴드: " + Josa.Iga(chosen.Label) + " " + Josa.Eul(pick.Name) + " 손에 넣습니다.");
                        }
                    }
                    Shuffle(Deck);
                }
            }
            Ui.Refresh();
        }

        // ══════════════════════════════════════════════ 플레이어 부가 음모 보상

        /// <summary>위장 잠입(51016) 격파 보상. 처리했으면 true.</summary>
        public bool W95PlayerSideSchemeReward(Card scheme, PlayerState credit = null)
        {
            if (!W95Code(scheme, "51016")) return false;
            PlayerState defeater = credit ?? LastSchemeDefeatCredit ?? scheme.Owner ?? Active;
            if (defeater == null || defeater.Defeated) defeater = Active;
            using (As(defeater))
            {
                // 정리1C 근사16 — 보기(looks)는 모자라도 재섞어 마저 보지 않는다(있는 만큼만).
                var top = TakeTopEncounterCards(5);
                if (top.Count == 0)
                {
                    Say("위장 잠입: 조우 덱에 카드가 없습니다.");
                    return true;
                }
                Say("위장 잠입: " + Josa.Iga(defeater.Label) + " 조우 덱 위 " + top.Count + "장을 봅니다.");
                // 시나리오 고유 판정: 빌런·메인 음모·시나리오 세트 카드는 제외한다(근사 — 확인 필요).
                var eligible = top.Where(c => c.Def != null && !W95IsScenarioSpecific(c)).ToList();
                if (eligible.Count > 0)
                {
                    var p = new ChoicePrompt
                    {
                        Title = "위장 잠입",
                        Message = "시나리오 고유가 아닌 카드 1장을 승리 영역에 넣을 수 있습니다.",
                        PreviewCode = "51016",
                        CancelLabel = "넣지 않는다"
                    };
                    foreach (Card c in eligible) p.Add(c.Name + " → 승리 영역", c);
                    int pick = Choose(p);
                    if (pick >= 0 && pick < p.Options.Count)
                    {
                        Card chosen = (Card)p.Options[pick].Tag;
                        top.Remove(chosen);
                        ResetCard(chosen);
                        chosen.Zone = Zone.Victory;
                        VictoryDisplay.Add(chosen);
                        Say("위장 잠입: " + Josa.Eul(chosen.Name) + " 승리 영역에 넣습니다.");
                    }
                }
                // 나머지는 원하는 순서로 위 및/또는 아래에 놓는다.
                // 구간51 P4 — 맨 위 순서를 먼저 고르고(먼저 고른 카드가 맨 위),
                // 남은 카드는 맨 아래 순서도 직접 고른다(먼저 고른 카드가 맨 아래,
                // 전 세계 물류 50049와 같은 방식). 1장만 남아도 위/아래를 고를 수 있다.
                var toTop = new List<Card>();
                while (top.Count > 0)
                {
                    var p = new ChoicePrompt
                    {
                        Title = "위장 잠입",
                        Message = "조우 덱 맨 위에 놓을 카드를 순서대로 고르세요. (먼저 고른 카드가 맨 위입니다)",
                        PreviewCode = "51016",
                        CancelLabel = "맨 위는 여기까지 — 나머지는 맨 아래로"
                    };
                    foreach (Card c in top) p.Add(c.Name + " → 맨 위", c);
                    int pick = Choose(p);
                    if (pick < 0 || pick >= p.Options.Count) break;
                    Card chosen = (Card)p.Options[pick].Tag;
                    top.Remove(chosen);
                    toTop.Add(chosen);
                }
                var toBottom = new List<Card>();
                while (top.Count > 1)
                {
                    var p = new ChoicePrompt
                    {
                        Title = "위장 잠입 — 맨 아래 순서",
                        Message = "조우 덱 맨 아래에 놓을 카드를 순서대로 고르세요. (먼저 고른 카드가 맨 아래입니다)",
                        PreviewCode = "51016",
                        Cancelable = false
                    };
                    foreach (Card c in top) p.Add(c.Name + " → 다음으로 아래에", c);
                    int pick = Choose(p);
                    Card chosen = pick >= 0 && pick < p.Options.Count ? (Card)p.Options[pick].Tag : top[0];
                    top.Remove(chosen);
                    toBottom.Add(chosen);
                }
                toBottom.AddRange(top);
                foreach (Card c in Enumerable.Reverse(toBottom))
                {
                    c.Zone = Zone.EncounterDeck;
                    EncounterDeck.Add(c);
                }
                for (int i = toTop.Count - 1; i >= 0; i--)
                {
                    toTop[i].Zone = Zone.EncounterDeck;
                    EncounterDeck.Insert(0, toTop[i]);
                }
                Say("위장 잠입: 나머지 카드를 조우 덱 위/아래에 원하는 순서로 놓습니다.");
            }
            Ui.Refresh();
            return true;
        }

        /// <summary>시나리오 고유 카드인가(빌런·메인 음모·현재 시나리오 세트).</summary>
        public bool W95IsScenarioSpecific(Card c)
        {
            if (c == null || c.Def == null) return true;
            if (c.Def.Kind == CardType.Villain || c.Def.Kind == CardType.MainScheme) return true;
            if (Scenario != null && !string.IsNullOrEmpty(Scenario.Set) &&
                string.Equals(c.Def.Set, Scenario.Set, StringComparison.OrdinalIgnoreCase))
                return true;
            if (Villain != null && Villain.Def != null && !string.IsNullOrEmpty(Villain.Def.Set) &&
                string.Equals(c.Def.Set, Villain.Def.Set, StringComparison.OrdinalIgnoreCase))
                return true;
            if (MainScheme != null && MainScheme.Def != null && !string.IsNullOrEmpty(MainScheme.Def.Set) &&
                string.Equals(c.Def.Set, MainScheme.Def.Set, StringComparison.OrdinalIgnoreCase))
                return true;
            return false;
        }

        // ══════════════════════════════════════════════ 조우 카드 찾기

        /// <summary>조우 덱·버린 더미에서 코드로 찾아 꺼낸다(없으면 null).</summary>
        public Card W95FindEncounter(string code)
        {
            Card c = EncounterDeck.FirstOrDefault(x => W95Code(x, code));
            if (c != null) { EncounterDeck.Remove(c); return c; }
            c = EncounterDiscard.FirstOrDefault(x => W95Code(x, code));
            if (c != null) { EncounterDiscard.Remove(c); return c; }
            return null;
        }

        // ══════════════════════════════════════════════ 네메시스 · 모듈러

        /// <summary>부가 음모 등장 — 조종당한 M.U.S.I.C.(51033) 공개 시 M.U.S.I.C. 배치.</summary>
        public void W95SideSchemeEnter(Card scheme, bool isRevealed)
        {
            if (!W95Code(scheme, "51033") || !isRevealed || GameEnded) return;
            if (IsTextBlanked(scheme)) return;
            if (Minions.Any(m => W95Code(m, "51034"))) return;
            Card music = W95FindEncounter("51034");
            if (music == null)
            {
                Say("조종당한 M.U.S.I.C.: M.U.S.I.C.을 찾을 수 없습니다.");
                return;
            }
            Say("조종당한 M.U.S.I.C.: M.U.S.I.C.을 찾아 당신과 교전 중인 상태로 놓습니다.");
            PutMinion(music, false);
        }

        /// <summary>부가 음모 격파 — 조종당한 M.U.S.I.C.(51033) 격파 시 M.U.S.I.C. 버리기.</summary>
        public void W95SideSchemeDefeat(Card scheme)
        {
            if (!W95Code(scheme, "51033") || GameEnded) return;
            Card music = Minions.FirstOrDefault(m => W95Code(m, "51034"));
            if (music == null) return;
            Say("조종당한 M.U.S.I.C.: 격파되어 M.U.S.I.C.을 플레이 영역에서 버립니다.");
            W71DiscardMinionFromPlay(music);   // 구간51 A2 — 래프트 반응은 공용 버리기 경로에서
        }

        /// <summary>하수인 등장 — M.U.S.I.C.(51034) 공개 시 조종당한 M.U.S.I.C. 배치.</summary>
        public void W95MinionEnter(Card minion, bool isRevealed)
        {
            if (!W95Code(minion, "51034") || !isRevealed || GameEnded) return;
            if (IsTextBlanked(minion)) return;
            if (SideSchemes.Any(s => W95Code(s, "51033"))) return;
            Card scheme = W95FindEncounter("51033");
            if (scheme == null)
            {
                Say("M.U.S.I.C.: 조종당한 M.U.S.I.C.을 찾을 수 없습니다.");
                return;
            }
            Say("M.U.S.I.C.: 조종당한 M.U.S.I.C.을 찾아 플레이 영역에 놓습니다.");
            PutSideScheme(scheme, "M.U.S.I.C.", false);
        }

        /// <summary>하수인 격파 — M.U.S.I.C.(51034) 격파 시 음모 위협을 메인 음모로 이동.</summary>
        public void W95MinionDefeat(Card minion)
        {
            if (!W95Code(minion, "51034") || GameEnded) return;
            Card scheme = SideSchemes.FirstOrDefault(s => W95Code(s, "51033"));
            if (scheme == null || scheme.Threat <= 0) return;
            int threat = scheme.Threat;
            Say("M.U.S.I.C.: 격파되어 조종당한 M.U.S.I.C.의 위협 " + threat + "개를 메인 음모로 옮깁니다.");
            if (MainScheme != null) PlaceThreat(MainScheme, threat, "M.U.S.I.C.");
            RemoveThreat(scheme, threat, "M.U.S.I.C.", ThreatRemovalSource.Encounter);
        }

        /// <summary>장착 — 에너지 곤봉(51040)은 조이스틱에게, 없으면 빌런에게.</summary>
        public bool W95Attach(Card attachment)
        {
            if (!W95Code(attachment, "51040")) return false;
            Card joystick = Minions.FirstOrDefault(m => W95Code(m, "51039"));
            Card host = joystick ?? Villain;
            if (host == null) return false;
            attachment.Zone = Zone.Play;
            attachment.Host = host;
            if (!host.Attachments.Contains(attachment)) host.Attachments.Add(attachment);
            Say("에너지 곤봉: " + host.Name + "에게 장착합니다. (공격 +1, 관통)");
            Ui.Refresh();
            return true;
        }

        /// <summary>배반 공개 — 비명(51035) · 극한의 위험(51042).</summary>
        public void W95Treachery(Card card)
        {
            if (card == null || card.Def == null || GameEnded) return;
            switch (card.Def.Code)
            {
                case "51035": // 비명 — 조종하는 각 캐릭터 기절, 이미 기절이면 피해 1
                {
                    var chars = new List<Card>();
                    if (Identity != null) chars.Add(Identity);
                    chars.AddRange(Play.Where(c => c != null && c.Def != null &&
                        c.Def.Kind == CardType.Ally));
                    Say("비명: 당신이 조종하는 각 캐릭터가 기절합니다. 이미 기절이었던 캐릭터는 피해 1점을 입습니다.");
                    foreach (Card c in chars.ToList())
                    {
                        if (GameEnded) break;
                        bool wasStunned = c.Stunned;
                        AddStatus(c, Status.Stunned, "기절");
                        if (wasStunned) DealDamage(c, 1, false, "비명");
                    }
                    break;
                }
                case "51042": // 극한의 위험 — 조이스틱 찾아 공개/교전, 활성화, 없으면 쇄도
                {
                    Card joystick = Minions.FirstOrDefault(m => W95Code(m, "51039"));
                    bool activated = false;
                    if (joystick == null)
                    {
                        joystick = W95FindEncounter("51039");
                        if (joystick != null)
                        {
                            Say("극한의 위험: 조이스틱을 찾아 공개합니다.");
                            PutMinion(joystick, true);
                            joystick = Minions.FirstOrDefault(m => W95Code(m, "51039"));
                        }
                    }
                    else
                    {
                        // 구간51 A3 — 이미 플레이 영역에 있어 새로 교전하는 순간에도
                        // 표적 관측수(51038) 난입을 제시한다(이미 당신과 교전 중이면 변화 없음).
                        bool newlyEngaging = joystick.EngagedWith != Active;
                        joystick.EngagedWith = Active;
                        Say("극한의 위험: 조이스틱이 당신과 교전합니다.");
                        // 잔존 근사 27 — 교전 훅이 이미 제시했으면 중복 제시하지
                        // 않는다. 공개 해결 중이라 훅이 큐에 걸린 경우에만 여기서
                        // 먼저 제시해 활성화 차단이 제때 걸리게 한다.
                        if (newlyEngaging && !_spotterOffered.ContainsKey(joystick))
                            W95OfferTargetSpotter(joystick);
                    }
                    if (joystick != null && Minions.Contains(joystick) && !GameEnded)
                    {
                        Say("극한의 위험: 조이스틱이 당신을 상대로 활성화합니다.");
                        SmMinionActivationProceeded = false;
                        MinionActivation(joystick);
                        activated = SmMinionActivationProceeded;
                    }
                    if (!activated && !GameEnded)
                    {
                        Say("극한의 위험: 활성화한 적이 없어 쇄도를 얻습니다.");
                        Surge("극한의 위험");
                    }
                    break;
                }
            }
            Ui.Refresh();
        }

        /// <summary>★부스트 — 비명(51035). 극한의 위험(51042)은 ExtraBoostCount에서 처리한다.</summary>
        public void W95Boost(Card boost)
        {
            if (!W95Code(boost, "51035") || GameEnded || Identity == null) return;
            bool wasStunned = Identity.Stunned;
            AddStatus(Identity, Status.Stunned, "기절");
            Say("비명(★부스트): 당신은 기절 상태가 됩니다." +
                (wasStunned ? " 이미 기절 상태였으므로 피해 1점을 입습니다." : ""));
            if (wasStunned) DealDamage(Identity, 1, false, "비명 (부스트)");
        }
    }
}
