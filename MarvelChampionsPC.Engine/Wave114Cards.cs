using System;
using System.Collections.Generic;
using System.Linq;

namespace MarvelChampionsPC.Engine
{
    /// <summary>
    /// Wave 11 구간 D — 제시카 존스 영웅 팩(코드 61) 카드별 효과.
    /// 공용 상태·훅은 Wave114.cs, 등록은 Cards/Handlers/Wave114Handlers.cs.
    /// </summary>
    public sealed partial class Game
    {
        // ══════════════════════════════════════════════ 이벤트

        public void W114ResolveEvent(Card card)
        {
            if (card == null || card.Def == null || GameEnded) return;
            switch (card.Def.Code)
            {
                case "61004": // "큰 실수야!" — 피해 3, 증거 1개 제거 시 +2와 압살/관통 선택
                {
                    Card target = PickEnemy("\"큰 실수야!\" — 피해 대상");
                    if (target == null) break;
                    int amount = 3;
                    bool overkill = false;
                    bool piercing = false;
                    if (W114Evidence(Active) > 0 &&
                        W114Ask("\"큰 실수야!\"",
                                "앨리어스 탐정사무소에서 증거 카운터 1개를 제거해 피해 2점을 추가로 주고 " +
                                "압살 또는 관통을 부여할까요? (증거 " + W114Evidence(Active) + "개)",
                                "61004", "증거를 제거한다"))
                    {
                        if (W114RemoveEvidence(Active, 1, "\"큰 실수야!\""))
                        {
                            amount += 2;
                            var prompt = new ChoicePrompt
                            {
                                Title = "\"큰 실수야!\" — 키워드 선택",
                                Message = "이 공격에 부여할 키워드를 고르세요.",
                                PreviewCode = "61004",
                                Cancelable = false
                            };
                            prompt.Add("압살", "overkill");
                            prompt.Add("관통", "piercing");
                            int pick = Choose(prompt);
                            if (pick >= 0 && pick < prompt.Options.Count)
                            {
                                overkill = (string)prompt.Options[pick].Tag == "overkill";
                                piercing = !overkill;
                            }
                        }
                    }
                    Ui.Animate(AnimKind.HeroStrike, target.Uid, amount.ToString());
                    Ui.Pause(220);
                    StrikeAndRetaliate(Identity, target, amount, "\"큰 실수야!\"", true, overkill, piercing);
                    break;
                }
                case "61006": // 염탐하기 — 일상 저지 위협 4 + 증거 2, 조우 덱 맨 위 버리고 하수인/부가 음모면 공개
                {
                    Card scheme = PickSchemeForThreatRemoval(4);
                    if (scheme != null)
                    {
                        Say("염탐하기: 위협 4개를 제거합니다.");
                        RemoveThreat(scheme, 4, "염탐하기", ThreatRemovalSource.HeroThwart);
                        // 검수 수정 — (저지) 행동이라 스파이더우먼(61016) 카운터가 놓인다
                        // (다른 저지 이벤트와 일관성).
                        // 스파이더우먼 카운터는 RemoveThreat 공용 훅에서 놓는다(Wave 11 중앙 검수).
                    }
                    W114PlaceEvidence(Active, 2, "염탐하기");
                    Card top = TopEncounter();
                    if (top == null)
                    {
                        Say("염탐하기: 조우 덱이 비어 있습니다.");
                        break;
                    }
                    Say("염탐하기: 조우 덱 맨 위 카드 " + top.Name + "을(를) 버립니다.");
                    if (top.Def != null && (top.Def.Kind == CardType.Minion ||
                                            top.Def.Kind == CardType.SideScheme))
                    {
                        Say("염탐하기: 하수인/부가 음모라 공개합니다.");
                        RevealDealtEncounterCard(top, "염탐하기", Active);
                    }
                    else
                    {
                        ToEncounterDiscard(top);
                    }
                    break;
                }
                case "61019": // 전략 회의 — 일상: 플레이어 부가 음모 탐색 / 히어로: 플레이어 부가 음모 위협 3
                {
                    if (Form == Form.AlterEgo)
                    {
                        var prompt = new ChoicePrompt
                        {
                            Title = "전략 회의 — 플레이어 선택",
                            Message = "덱에서 플레이어 부가 음모를 찾아 손에 넣을 플레이어를 고르세요.",
                            PreviewCode = "61019",
                            CancelLabel = "넘어간다"
                        };
                        foreach (PlayerState p in PlayersInPlayerOrder().Where(p => p != null && !p.Defeated))
                            prompt.Add(p.Label + " (" + p.HeroName + ")", p);
                        int pick = Choose(prompt);
                        if (pick < 0 || pick >= prompt.Options.Count) break;
                        PlayerState chosen = (PlayerState)prompt.Options[pick].Tag;
                        var cands = chosen.Deck.Where(c => c.Def != null &&
                            c.Def.Kind == CardType.PlayerSideScheme).ToList();
                        if (cands.Count == 0)
                        {
                            Say("전략 회의: " + chosen.Label + "의 덱에 플레이어 부가 음모가 없습니다.");
                            Shuffle(chosen.Deck);
                            break;
                        }
                        Card found;
                        using (As(chosen))
                            found = cands.Count == 1 ? cands[0]
                                : PickCharacter("전략 회의 — 손에 넣을 플레이어 부가 음모", cands);
                        if (found != null)
                        {
                            chosen.Deck.Remove(found);
                            found.Zone = Zone.Hand;
                            chosen.Hand.Add(found);
                            Say("전략 회의: " + chosen.Label + "이(가) " + found.Name +
                                "을(를) 찾아 손에 넣습니다.");
                        }
                        Shuffle(chosen.Deck);
                    }
                    else
                    {
                        var schemes = SideSchemes.Where(s => s != null && s.Def != null &&
                            s.Def.Kind == CardType.PlayerSideScheme).ToList();
                        if (schemes.Count == 0)
                        {
                            Say("전략 회의: 플레이 영역에 플레이어 부가 음모가 없습니다.");
                            break;
                        }
                        Card scheme = schemes.Count == 1 ? schemes[0]
                            : PickSchemeList("전략 회의 — 위협 3개를 제거할 플레이어 부가 음모", schemes);
                        if (scheme != null)
                        {
                            Say("전략 회의: " + scheme.Name + "에서 위협 3개를 제거합니다.");
                            RemoveThreat(scheme, 3, "전략 회의", ThreatRemovalSource.HeroThwart);
                            // 스파이더우먼 카운터는 RemoveThreat 공용 훅에서 놓는다(Wave 11 중앙 검수).
                        }
                    }
                    break;
                }
                case "61026": // 삶의 기쁨 — 동맹: 시민 일상 ↔ 히어로/동료 소진·준비 교환
                {
                    var civilians = new List<Card>();
                    var heroesAllies = new List<Card>();
                    foreach (PlayerState p in PlayersInPlayerOrder().Where(p => p != null && !p.Defeated))
                    {
                        if (p.Identity == null) continue;
                        if (p.Form == Form.AlterEgo && HasTrait(p.Identity, "Civilian"))
                            civilians.Add(p.Identity);
                        if (p.Form == Form.Hero) heroesAllies.Add(p.Identity);
                        heroesAllies.AddRange(p.Play.Where(c => c.Def != null &&
                                                                c.Def.Kind == CardType.Ally));
                    }
                    var prompt = new ChoicePrompt
                    {
                        Title = "삶의 기쁨",
                        Message = "다음 중 하나를 선택하세요.",
                        PreviewCode = "61026",
                        CancelLabel = "넘어간다"
                    };
                    if (civilians.Any(c => !c.Exhausted) && heroesAllies.Any(c => c.Exhausted))
                        prompt.Add("[[시민]] 일상 형태를 소진해 히어로/동료를 준비한다", "civilian");
                    if (heroesAllies.Any(c => !c.Exhausted) && civilians.Any(c => c.Exhausted))
                        prompt.Add("히어로/동료를 소진해 [[시민]] 일상 형태를 준비한다", "hero");
                    if (prompt.Options.Count == 0)
                    {
                        Say("삶의 기쁨: 소진·준비 교환을 할 수 있는 조합이 없습니다.");
                        break;
                    }
                    int pick = Choose(prompt);
                    if (pick < 0 || pick >= prompt.Options.Count) break;
                    bool civilianFirst = (string)prompt.Options[pick].Tag == "civilian";
                    var exhaustPool = (civilianFirst ? civilians : heroesAllies)
                        .Where(c => !c.Exhausted).ToList();
                    var readyPool = (civilianFirst ? heroesAllies : civilians)
                        .Where(c => c.Exhausted).ToList();
                    Card exhaust = exhaustPool.Count == 1 ? exhaustPool[0]
                        : PickCharacter("삶의 기쁨 — 소진할 캐릭터", exhaustPool);
                    if (exhaust == null) break;
                    Card ready = readyPool.Count == 1 ? readyPool[0]
                        : PickCharacter("삶의 기쁨 — 준비할 캐릭터", readyPool);
                    if (ready == null) break;
                    exhaust.Exhausted = true;
                    Say("삶의 기쁨: " + exhaust.Name + "을(를) 소진해 " + ready.Name +
                        "을(를) 준비합니다.");
                    TryReady(ready, "삶의 기쁨");
                    break;
                }
                case "61027": // 깨지지 않는 유대 — 팀업: 위협 3 + 제시카/루크 총 3 치료
                {
                    Card scheme = PickSchemeForThreatRemoval(3);
                    if (scheme != null)
                    {
                        Say("깨지지 않는 유대: 위협 3개를 제거합니다.");
                        RemoveThreat(scheme, 3, "깨지지 않는 유대", ThreatRemovalSource.HeroThwart);
                        // 스파이더우먼 카운터는 RemoveThreat 공용 훅에서 놓는다(Wave 11 중앙 검수).
                    }
                    var targets = W114JessicaLukeCharacters()
                        .Where(c => c.Damage > 0).ToList();
                    int left = 3;
                    while (left > 0 && targets.Count > 0 && !GameEnded)
                    {
                        Card target = targets.Count == 1 ? targets[0]
                            : PickCharacter("깨지지 않는 유대 — 치료할 캐릭터 (남은 총량 " + left + ")",
                                            targets);
                        if (target == null) break;
                        // 검수 수정 — 총 3점을 나눠 치료할 수 있어 양을 고르게 한다
                        // (전에는 첫 대상에게 몰아서 치료됐다).
                        int max = Math.Min(left, target.Damage);
                        int amount = max;
                        if (max > 1 && targets.Count > 1)
                        {
                            var prompt = new ChoicePrompt
                            {
                                Title = "깨지지 않는 유대 — 치료량",
                                Message = target.Name + "의 피해를 몇 점 치료할까요? (남은 총량 " + left + ")",
                                PreviewCode = "61027",
                                Cancelable = false
                            };
                            for (int n = 1; n <= max; n++) prompt.Add(n + "점 치료", n);
                            int pick = Choose(prompt);
                            if (pick >= 0 && pick < prompt.Options.Count)
                                amount = (int)prompt.Options[pick].Tag;
                        }
                        Heal(target, amount);
                        left -= amount;
                        targets = W114JessicaLukeCharacters().Where(c => c.Damage > 0).ToList();
                    }
                    break;
                }
                case "61005": // 돌파 — 증거 반응 전용(W114OfferBreakthrough)
                case "61018": // 법을 집행하다 — 형태 변경 반응 전용(W114AfterFormChanged)
                    Say(card.Name + "은(는) 반응이라 해당 시점에만 사용할 수 있습니다.");
                    Ui.Sound(SoundKind.Deny);
                    break;
            }
            Ui.Refresh();
        }

        /// <summary>플레이 영역의 제시카 존스·루크 케이지 캐릭터(아이덴티티·동료).</summary>
        public List<Card> W114JessicaLukeCharacters()
        {
            var list = new List<Card>();
            foreach (PlayerState p in PlayersInPlayerOrder().Where(p => p != null && !p.Defeated))
            {
                if (p.Identity != null && p.HeroDef != null &&
                    (p.HeroDef.Code == "61001a" || p.HeroDef.Code == "62001a"))
                    list.Add(p.Identity);
                list.AddRange(p.Play.Where(c => c.Def != null && c.Def.Kind == CardType.Ally &&
                    (c.Def.Code == "61003" || c.Def.Code == "62002" || c.Def.Code == "01059" ||
                     c.Def.Code == "01076" || c.Def.Code == "64022")));
            }
            return list;
        }

        /// <summary>팀업(61027) 조건 — 제시카 존스와 루크 케이지가 모두 플레이 영역에 있는가.</summary>
        public bool W114TeamUpInPlay()
        {
            var chars = W114JessicaLukeCharacters();
            bool jessica = chars.Any(c => c.Def != null &&
                (c.Def.Code == "61001a" || c.Def.Code == "61001b" ||
                 c.Def.Code == "62002" || c.Def.Code == "01059"));
            bool luke = chars.Any(c => c.Def != null &&
                (c.Def.Code == "62001a" || c.Def.Code == "62001b" ||
                 c.Def.Code == "61003" || c.Def.Code == "01076" || c.Def.Code == "64022"));
            return jessica && luke;
        }

        /// <summary>플레이 제한 — 형태·반응 전용·팀업·전제 조건·장착 대상.</summary>
        public string W114PlayBlock(Card card)
        {
            if (card == null || card.Def == null) return null;
            switch (card.Def.Code)
            {
                case "61002":
                    return "앨리어스 탐정사무소는 셋업으로 플레이 영역에 놓이는 영속 카드입니다.";
                case "61004":
                case "61027":
                    if (Form != Form.Hero)
                        return card.Name + "은(는) 히어로 행동이라 히어로 형태에서만 플레이할 수 있습니다.";
                    if (card.Def.Code == "61027" && !W114TeamUpInPlay())
                        return "깨지지 않는 유대: 제시카 존스와 루크 케이지가 모두 플레이 영역에 있어야 합니다.";
                    return null;
                case "61005":
                case "61018":
                    return card.Name + "은(는) 반응이라 해당 시점에만 사용할 수 있습니다.";
                case "61006":
                    if (Form != Form.AlterEgo)
                        return "염탐하기는 일상 행동이라 일상 형태에서만 플레이할 수 있습니다.";
                    return null;
                case "61014":
                    return null; // 플레이 영역에 놓고 행동으로 장착한다.
                case "61029":
                {
                    bool defender = (HeroDef != null && TraitsContain(HeroDef.Traits, "Defender")) ||
                                    (AlterDef != null && TraitsContain(AlterDef.Traits, "Defender"));
                    if (!defender)
                        return "우리 도시를 지켜라: 전제 조건 ([[디펜더]])을 만족하지 않습니다.";
                    return null;
                }
                case "61040":
                    if (W114MitigatedTargets().Count == 0)
                        return "완화된 위협: 장착할 카드가 없습니다.";
                    return null;
                default:
                    return null;
            }
        }

        /// <summary>완화된 위협(61040) 장착 후보 — 아이콘을 가진 플레이 영역 카드.</summary>
        public List<Card> W114MitigatedTargets()
        {
            var list = new List<Card>();
            if (MainScheme != null) list.Add(MainScheme);
            list.AddRange(SideSchemes.Where(s => s != null && s.Def != null));
            if (Villain != null) list.Add(Villain);
            list.AddRange(Minions.Where(m => m != null && m.Def != null));
            foreach (PlayerState p in PlayersInPlayerOrder().Where(p => p != null && !p.Defeated))
                list.AddRange(p.Play.Where(c => c.Def != null &&
                    (c.Def.Kind == CardType.Obligation || c.Def.Kind == CardType.Attachment)));
            return list.Where(c => !c.Attachments.Any(a => W114Code(a, "61040"))).ToList();
        }

        // ══════════════════════════════════════════════ 활성화 (서포트·업그레이드·동료·의무)

        public void W114Activate(Card card)
        {
            if (card == null || card.Def == null || GameEnded) return;
            PlayerState controller = ControllerOf(card) ?? card.Owner ?? Active;
            using (As(controller))
            {
                switch (card.Def.Code)
                {
                    case "61003": // 루크 케이지 — 소진 + 피해 1 → 강인함
                    {
                        if (card.Exhausted) { Say("루크 케이지는 이미 소진되었습니다."); Ui.Sound(SoundKind.Deny); return; }
                        card.Exhausted = true;
                        Say("루크 케이지: 소진하고 피해 1점을 받아 강인함 상태 카드를 얻습니다.");
                        DealDamage(card, 1, false, "루크 케이지");
                        if (controller.Play.Contains(card) && !GameEnded)
                            AddStatus(card, Status.Tough, "강인함");
                        break;
                    }
                    case "61008": // 은혜 요청 — 일상: 증거 2 제거 + 소진 → 덱에서 동료 찾아 비용 -2로 플레이
                    {
                        if (Form != Form.AlterEgo) { Say("은혜 요청: 일상 형태에서만 사용할 수 있습니다."); Ui.Sound(SoundKind.Deny); return; }
                        if (card.Exhausted) { Say("은혜 요청은 이미 소진되었습니다."); Ui.Sound(SoundKind.Deny); return; }
                        if (W114Evidence(controller) < 2)
                        {
                            Say("은혜 요청: 증거 카운터가 2개 필요합니다. (증거 " +
                                W114Evidence(controller) + "개)");
                            Ui.Sound(SoundKind.Deny);
                            return;
                        }
                        // 검수 수정 — 이미 플레이 영역에 있는 고유 동료는 플레이할 수 없으므로
                        // 후보에서 뺀다(비용만 내고 버려지는 낭비 방지).
                        var allies = Deck.Where(c => c.Def != null &&
                                                     c.Def.Kind == CardType.Ally &&
                                                     !(c.Def.Unique && DuplicateUniqueInPlay(c))).ToList();
                        if (allies.Count == 0)
                        {
                            Say("은혜 요청: 덱에 동료가 없습니다.");
                            Shuffle(Deck);
                            return;
                        }
                        Card ally = allies.Count == 1 ? allies[0]
                            : PickCharacter("은혜 요청 — 플레이할 동료 (비용 -2)", allies);
                        if (ally == null) return;
                        int cost = Math.Max(0, ComputeCost(ally.Def) - 2);
                        if (cost > 0)
                        {
                            if (!CanAfford(cost, ally))
                            {
                                Say("은혜 요청: " + ally.Name + " 비용 " + cost +
                                    "을(를) 지불할 자원이 부족합니다.");
                                Ui.Sound(SoundKind.Deny);
                                return;
                            }
                            var req = new PaymentRequest
                            {
                                Title = "은혜 요청",
                                CardKo = ally.Def.Ko,
                                Message = ally.Name + " 비용 " + cost + "을(를) 지불하세요. (원래 비용 -2)",
                                Card = ally.Def,
                                PlayingCard = ally,
                                Cost = cost
                            };
                            req.Options.AddRange(BuildPaymentOptions(ally));
                            PaymentResult pay = Ui.Pay(req);
                            if (pay == null || pay.Cancelled || !PaymentMeets(req, pay)) return;
                            ApplyPayment(pay, cost);
                        }
                        if (!W114RemoveEvidence(controller, 2, "은혜 요청")) return;
                        card.Exhausted = true;
                        Deck.Remove(ally);
                        Shuffle(Deck);
                        Say("은혜 요청: 덱에서 " + ally.Name + "을(를) 찾아 플레이합니다.");
                        W114PutAllyIntoPlay(ally, "은혜 요청", true);
                        break;
                    }
                    case "61009": // 4K 디지털 캠코더 — 일상: 소진 + 증거 X(남은 체력-2) 제거 → 하수인 버리기
                    {
                        if (Form != Form.AlterEgo) { Say("4K 디지털 캠코더: 일상 형태에서만 사용할 수 있습니다."); Ui.Sound(SoundKind.Deny); return; }
                        if (card.Exhausted) { Say("4K 디지털 캠코더는 이미 소진되었습니다."); Ui.Sound(SoundKind.Deny); return; }
                        var minions = Minions.Where(m => m != null && m.Def != null &&
                                                         !HasTrait(m, "Elite")).ToList();
                        if (minions.Count == 0)
                        {
                            Say("4K 디지털 캠코더: 대상 하수인이 없습니다.");
                            Ui.Sound(SoundKind.Deny);
                            return;
                        }
                        Card target = minions.Count == 1 ? minions[0]
                            : PickCharacter("4K 디지털 캠코더 — 버릴 하수인", minions);
                        if (target == null) return;
                        int x = Math.Max(0, target.MaxHp - target.Damage - 2);
                        if (W114Evidence(controller) < x)
                        {
                            Say("4K 디지털 캠코더: 증거 카운터 " + x + "개가 필요합니다. (증거 " +
                                W114Evidence(controller) + "개)");
                            Ui.Sound(SoundKind.Deny);
                            return;
                        }
                        if (!W114RemoveEvidence(controller, x, "4K 디지털 캠코더")) return;
                        card.Exhausted = true;
                        Say("4K 디지털 캠코더: 증거 " + x + "개를 제거해 " + target.Name +
                            "을(를) 버립니다.");
                        W71DiscardMinionFromPlay(target);
                        break;
                    }
                    case "61014": // 잠복 — 행동: 영속이 아닌 조우 부가 음모에 장착
                    {
                        if (card.Host != null)
                        {
                            Say("잠복: 이미 " + card.Host.Name + "에 장착되어 있습니다.");
                            return;
                        }
                        var schemes = SideSchemes.Where(s => s != null && s.Def != null &&
                            s.Def.Kind == CardType.SideScheme && !s.Def.Permanent &&
                            !IsTextBlanked(s)).ToList();
                        if (schemes.Count == 0)
                        {
                            Say("잠복: 장착할 조우 부가 음모가 없습니다.");
                            Ui.Sound(SoundKind.Deny);
                            return;
                        }
                        Card host = schemes.Count == 1 ? schemes[0]
                            : PickSchemeList("잠복 — 장착할 조우 부가 음모", schemes);
                        if (host == null) return;
                        controller.Play.Remove(card);
                        card.Zone = Zone.Play;
                        card.Host = host;
                        card.Owner = controller;
                        host.Attachments.Add(card);
                        Say("잠복: " + host.Name + "에 장착합니다. 이 음모를 저지하면 위협 2개를 추가로 제거합니다.");
                        break;
                    }
                    case "61016": // 스파이더우먼 — 버려 팔다리 카운터만큼 피해
                    {
                        if (card.Counters <= 0)
                        {
                            Say("스파이더우먼: 팔다리 카운터가 없습니다.");
                            Ui.Sound(SoundKind.Deny);
                            return;
                        }
                        if (!W114Ask("스파이더우먼",
                                "스파이더우먼을 버려 적 하나에게 피해 " + card.Counters +
                                "점을 줄까요? (팔다리 카운터 " + card.Counters + "개)",
                                "61016", "버리고 피해를 준다"))
                            return;
                        Card target = PickEnemy("스파이더우먼 — 피해 " + card.Counters);
                        if (target == null) return;
                        int amount = card.Counters;
                        DiscardFromPlay(card, "스파이더우먼");
                        Ui.Animate(AnimKind.HeroStrike, target.Uid, amount.ToString());
                        Ui.Pause(220);
                        DealDamage(target, amount, false, "스파이더우먼", true);
                        break;
                    }
                    case "61017": // 스쿼럴 걸 — 다람쥐 카운터 1개 제거 → 위협 1개 제거
                    {
                        if (card.Counters <= 0)
                        {
                            Say("스쿼럴 걸: 다람쥐 카운터가 없습니다.");
                            Ui.Sound(SoundKind.Deny);
                            return;
                        }
                        Card scheme = PickSchemeForThreatRemoval(1);
                        if (scheme == null) return;
                        card.Counters--;
                        Say("스쿼럴 걸: 다람쥐 카운터 1개를 제거해 위협 1개를 제거합니다. (다람쥐 " +
                            card.Counters + "개)");
                        RemoveThreat(scheme, 1, "스쿼럴 걸");
                        break;
                    }
                    case "61023": // 갈고리 발사기 — 히어로: 버리고 소진 없이 기본 저지(+1, 순찰·위기 무시)
                    {
                        if (Form != Form.Hero) { Say("갈고리 발사기: 히어로 형태에서만 사용할 수 있습니다."); Ui.Sound(SoundKind.Deny); return; }
                        // 검수 수정 — 혼란 상태의 기본 저지는 혼란 제거로 대체된다(비용인 버리기는 지불).
                        if (Identity != null && Identity.Confused)
                        {
                            DiscardFromPlay(card, "갈고리 발사기");
                            Identity.Status &= ~Status.Confused;
                            Say("갈고리 발사기: 혼란 상태라 저지하지 못하고 혼란만 제거합니다.");
                            break;
                        }
                        int amount = Math.Max(0, HeroThw) + 1;
                        var schemes = new List<Card>();
                        if (MainScheme != null) schemes.Add(MainScheme);
                        schemes.AddRange(SideSchemes.Where(s => s != null && s.Def != null));
                        if (schemes.Count == 0)
                        {
                            Say("갈고리 발사기: 저지할 음모가 없습니다.");
                            return;
                        }
                        Card scheme = schemes.Count == 1 ? schemes[0]
                            : PickSchemeList("갈고리 발사기 — 기본 저지 (위협 " + amount + "개 제거)",
                                             schemes);
                        if (scheme == null) return;
                        DiscardFromPlay(card, "갈고리 발사기");
                        Say("갈고리 발사기: 버리고 소진하지 않고 기본 저지를 합니다. (저지 " + amount +
                            ", 순찰·위기 무시)");
                        // 구간5B — 순찰·위기 무시 카드라 중앙 차단도 통과시킨다.
                        bool prevCrisis61023 = MtsIgnoreCrisis;
                        bool prevPatrol61023 = W73IgnorePatrolThisThwart;
                        MtsIgnoreCrisis = true;
                        W73IgnorePatrolThisThwart = true;
                        try { RemoveThreat(scheme, amount, "갈고리 발사기", ThreatRemovalSource.HeroThwart); }
                        finally { MtsIgnoreCrisis = prevCrisis61023; W73IgnorePatrolThisThwart = prevPatrol61023; }
                        // 스파이더우먼 카운터는 RemoveThreat 공용 훅에서 놓는다(Wave 11 중앙 검수).
                        W114AfterBasicPower(controller);
                        break;
                    }
                    case "61030": // 워라밸 — 일상: 동료 제거→게임에서 제거 / 혼란→버리기
                    {
                        if (Form != Form.AlterEgo) { Say("워라밸: 일상 형태에서만 버릴 수 있습니다."); Ui.Sound(SoundKind.Deny); return; }
                        var allies = Play.Where(c => c.Def != null && !c.Def.Permanent &&
                                                     c.Def.Kind == CardType.Ally).ToList(); // 영속 제외
                        var prompt = new ChoicePrompt
                        {
                            Title = "워라밸",
                            Message = "다음 중 하나를 선택하세요.",
                            PreviewCode = "61030",
                            CancelLabel = "넘어간다"
                        };
                        if (allies.Count > 0)
                            prompt.Add("조종하는 동료 하나를 게임에서 제거해 이 카드를 게임에서 제거한다", "ally");
                        bool canConfuse = Identity != null && !Identity.Confused;
                        prompt.Add("아이덴티티를 혼란 상태로 만들어 이 카드를 버린다", "confuse",
                            canConfuse ? null : "이미 혼란 상태라 고를 수 없습니다", canConfuse);
                        int pick = Choose(prompt);
                        if (pick < 0 || pick >= prompt.Options.Count) return;
                        if ((string)prompt.Options[pick].Tag == "ally")
                        {
                            Card ally = allies.Count == 1 ? allies[0]
                                : PickCharacter("워라밸 — 게임에서 제거할 동료", allies);
                            if (ally == null) return;
                            Play.Remove(ally);
                            foreach (Card att in ally.Attachments.ToList())
                            {
                                ally.Attachments.Remove(att);
                                att.Host = null;
                                DiscardFromPlay(att, "워라밸");
                            }
                            ResetCard(ally);
                            ally.Zone = Zone.Removed;
                            controller.Play.Remove(card);
                            ResetCard(card);
                            card.Zone = Zone.Removed;
                            Say("워라밸: " + ally.Name + "과(와) 워라밸을 게임에서 제거합니다.");
                        }
                        else
                        {
                            AddStatus(Identity, Status.Confused, "혼란");
                            controller.Play.Remove(card);
                            ResetCard(card);
                            card.Zone = Zone.EncounterDiscard;
                            EncounterDiscard.Add(card);
                            Say("워라밸: 아이덴티티를 혼란 상태로 만들어 워라밸을 버립니다.");
                        }
                        break;
                    }
                    case "61033a":
                    case "61033b":
                    case "61033c": // 암시 — 강제 행동
                        W114ActivateSuggestion(card);
                        break;
                    default:
                        break;
                }
            }
            Ui.Refresh();
        }

        /// <summary>
        /// 암시(61033a/b/c) 강제 행동 — 소진하고 페로몬 카운터 1개를 제거해,
        /// 인쇄 자원 아이콘이 맞는 카드를 플레이하거나 메인 음모에 위협 2개를 더한다.
        /// </summary>
        public void W114ActivateSuggestion(Card card)
        {
            if (!W114IsSuggestion(card) || GameEnded) return;
            PlayerState controller = ControllerOf(card) ?? card.Owner ?? Active;
            using (As(controller))
            {
                if (card.Exhausted)
                {
                    Say(card.Name + "은(는) 이미 소진되었습니다.");
                    Ui.Sound(SoundKind.Deny);
                    return;
                }
                if (card.Counters <= 0)
                {
                    Say(card.Name + ": 페로몬 카운터가 없습니다.");
                    return;
                }
                string res = card.Def.Code == "61033a" ? "energy" :
                             card.Def.Code == "61033b" ? "mental" : "physical";
                var playable = Hand.Where(c => c.Def != null && c.Def.Res != null &&
                                               c.Def.Res.Contains(res) &&
                                               c.Def.Kind != CardType.Resource).ToList();
                var prompt = new ChoicePrompt
                {
                    Title = card.Name + " — 강제 행동",
                    Message = "이 카드를 소진하고 페로몬 카운터 1개를 제거합니다. 다음 중 하나를 선택하세요. (페로몬 " +
                              card.Counters + "개)",
                    PreviewCode = card.Def.Code,
                    Cancelable = false
                };
                if (playable.Count > 0)
                    prompt.Add("인쇄된 [" + res + "] 자원 아이콘이 있는 카드를 플레이한다 (비용 지불)", "play");
                prompt.Add("메인 음모에 위협 2개를 더한다", "threat");
                int pick = Choose(prompt);
                string mode = pick >= 0 && pick < prompt.Options.Count
                    ? (string)prompt.Options[pick].Tag : "threat";
                card.Exhausted = true;
                card.Counters--;
                Say(card.Name + ": 소진하고 페로몬 카운터 1개를 제거합니다. (페로몬 " +
                    card.Counters + "개)");
                if (mode == "play")
                {
                    Card chosen = playable.Count == 1 ? playable[0]
                        : PickCharacter(card.Name + " — 플레이할 카드 ([" + res + "] 자원)", playable);
                    if (chosen != null)
                    {
                        // Wave 11 중앙 검수 — 공용 PlayCard 경로로 플레이한다(비용·대상·제한·
                        //   핸들러 해결까지 일반 플레이와 동일). 취소·차단으로 손에 남으면
                        //   강제 행동의 다른 선택지인 위협 2개로 대체한다.
                        Say(card.Name + ": " + chosen.Name + "을(를) 플레이합니다.");
                        PlayCard(chosen);
                        if (Hand.Contains(chosen))
                        {
                            Say(card.Name + ": 카드를 플레이하지 못해 메인 음모에 위협 2개를 더합니다.");
                            if (MainScheme != null) PlaceThreat(MainScheme, 2, card.Name);
                        }
                    }
                    else if (MainScheme != null)
                    {
                        PlaceThreat(MainScheme, 2, card.Name);
                    }
                }
                else
                {
                    Say(card.Name + ": 메인 음모에 위협 2개를 더합니다.");
                    if (MainScheme != null) PlaceThreat(MainScheme, 2, card.Name);
                }
                // 사용 카운터가 다 떨어지면 버린다.
                if (card.Counters <= 0 && controller.Play.Contains(card))
                {
                    controller.Play.Remove(card);
                    ResetCard(card);
                    card.Zone = Zone.EncounterDiscard;
                    EncounterDiscard.Add(card);
                    Say(card.Name + ": 페로몬 카운터가 다 떨어져 버립니다.");
                }
            }
            Ui.Refresh();
        }

        // ══════════════════════════════════════════════ 동료 등장

        public void W114AllyEnter(Card ally)
        {
            if (ally == null || ally.Def == null || GameEnded || IsTextBlanked(ally)) return;
            PlayerState controller = ControllerOf(ally) ?? ally.Owner ?? Active;
            using (As(controller))
            {
                switch (ally.Def.Code)
                {
                    case "61003": // 루크 케이지 — 강인함 상태로 들어온다
                        AddStatus(ally, Status.Tough, "강인함");
                        Say("루크 케이지: 강인함 상태 카드를 가진 채 들어옵니다.");
                        break;
                    case "61015": // 캡틴 마블 — 덱 맨 위 4장 버리기, [energy]면 위협 2, 2개 이상이면 혼란도
                    {
                        // 검수 수정 — 반응은 선택이다(덱을 버리는 비용이 있어 강제 해결하면 불리할 수 있다).
                        if (!W114Ask("캡틴 마블",
                                "캡틴 마블이 플레이 영역에 들어왔습니다. 덱 맨 위 카드 4장을 버려 반응을 해결할까요? " +
                                "(인쇄된 [energy] 자원을 버리면 위협 2개 제거, 2개 이상이면 적 하나도 혼란)",
                                "61015", "반응을 해결한다"))
                            break;
                        int energy = 0;
                        for (int i = 0; i < 4 && Deck.Count > 0; i++)
                        {
                            Card top = TopDiscardCandidate();   // 봇 검수(별건) — 공용 덱 위 버리기
                            if (top == null) break;
                            if (top.Def != null && top.Def.Res != null &&
                                top.Def.Res.Contains("energy"))
                                energy++;
                            Say("캡틴 마블: 덱 맨 위 " + top.Name + "을(를) 버립니다.");
                        }
                        if (energy >= 1)
                        {
                            Card scheme = PickSchemeForThreatRemoval(2);
                            if (scheme != null)
                            {
                                Say("캡틴 마블: 인쇄된 [energy] 자원을 버려 위협 2개를 제거합니다.");
                                RemoveThreat(scheme, 2, "캡틴 마블");
                            }
                        }
                        if (energy >= 2 && !GameEnded)
                        {
                            var enemies = Enemies.Where(e => e != null && e.Def != null).ToList();
                            if (enemies.Count > 0)
                            {
                                Card target = enemies.Count == 1 ? enemies[0]
                                    : PickCharacter("캡틴 마블 — 혼란 상태로 만들 적", enemies);
                                if (target != null)
                                {
                                    Say("캡틴 마블: [energy] 자원을 2개 이상 버려 " + target.Name +
                                        "을(를) 혼란 상태로 만듭니다.");
                                    AddStatus(target, Status.Confused, "혼란");
                                }
                            }
                        }
                        break;
                    }
                    case "61017": // 스쿼럴 걸 — 손에서 플레이하면 손패 수만큼 다람쥐 카운터(최대 4)
                        if (AllyEnteringFromHand)
                        {
                            ally.Counters = Math.Min(4, Hand.Count);
                            Say("스쿼럴 걸: 다람쥐 카운터 " + ally.Counters + "개를 놓습니다.");
                        }
                        break;
                }
            }
            Ui.Refresh();
        }

        // ══════════════════════════════════════════════ 장착 (완화된 위협)

        public bool W114Attach(Card card)
        {
            if (!W114Code(card, "61040") || card.Def == null) return false;
            var cands = W114MitigatedTargets();
            if (cands.Count == 0) return false;
            Card host = cands.Count == 1 ? cands[0]
                : PickCharacter("완화된 위협 — 장착할 카드", cands);
            if (host == null) return false;
            card.Zone = Zone.Play;
            card.Host = host;
            card.Owner = Active;
            host.Attachments.Add(card);
            Say("완화된 위협: " + host.Name + "에 장착합니다. 장착된 카드는 가속·증폭·위기·수렁 아이콘을 잃습니다.");
            Ui.Refresh();
            return true;
        }

        // ══════════════════════════════════════════════ 플레이어 부가 음모 보상

        public bool W114PlayerSideSchemeReward(Card scheme, PlayerState credit = null)
        {
            if (scheme == null || scheme.Def == null) return false;
            switch (scheme.Def.Code)
            {
                case "61007": // 조각 모음 — 격파한 플레이어 3장 드로우
                {
                    PlayerState drawer = credit ?? scheme.Owner ?? Active;
                    using (As(drawer))
                    {
                        Say("조각 모음: 격파한 플레이어가 카드 3장을 뽑습니다.");
                        DrawToHand(3);
                    }
                    return true;
                }
                case "61020": // 끝까지 추적하기 — 단계 건너뛰기·조우 카드·빌런 피해 불가
                {
                    W114SkipNextVillainPhase = true;
                    W114VillainImmune = true;
                    Say("끝까지 추적하기: 다음 빌런 단계를 건너뛰고, 각 플레이어가 뒷면 조우 카드 1장을 받으며, " +
                        "빌런은 다음 건너뛰지 않은 빌런 단계가 시작될 때까지 피해를 받을 수 없습니다.");
                    foreach (PlayerState p in PlayersInPlayerOrder().Where(p => p != null && !p.Defeated).ToList())
                        Wave3GiveFacedownEncounter(p, "끝까지 추적하기");
                    return true;
                }
                case "61021": // 함정 설치 — 격파한 플레이어가 빌런에게 피해 5[per_hero]
                {
                    int dmg = 5 * Math.Max(1, PlayerCount);
                    PlayerState dealer = credit ?? scheme.Owner ?? Active;
                    using (As(dealer))
                    {
                        Card villain = PickVillainForEffect("함정 설치 — 피해 " + dmg);
                        if (villain != null)
                        {
                            Say("함정 설치: 빌런에게 피해 " + dmg + "점을 줍니다.");
                            DealDamage(villain, dmg, false, "함정 설치", true);
                        }
                    }
                    return true;
                }
                case "61028": // 두 번째 기회 — 각 플레이어 아이덴티티 전용 카드 섞어 넣기(선택)
                {
                    foreach (PlayerState p in PlayersInPlayerOrder().Where(p => p != null && !p.Defeated).ToList())
                    {
                        var specific = p.Discard.Where(c => DeckRules.IsHeroSpecific(c.Def)).ToList();
                        if (specific.Count == 0) continue;
                        using (As(p))
                        {
                            if (!W114Ask("두 번째 기회",
                                    "버린 더미의 아이덴티티 전용 카드 " + specific.Count +
                                    "장을 모두 덱에 섞어 넣을까요?",
                                    "61028", "섞어 넣는다"))
                                continue;
                        }
                        foreach (Card c in specific)
                        {
                            p.Discard.Remove(c);
                            ResetCard(c);
                            c.Zone = Zone.Deck;
                            p.Deck.Add(c);
                        }
                        Shuffle(p.Deck);
                        Say("두 번째 기회: " + p.Label + "이(가) 아이덴티티 전용 카드 " +
                            specific.Count + "장을 덱에 섞어 넣습니다.");
                    }
                    return true;
                }
                case "61029": // 우리 도시를 지켜라 — 팀업 탐색 + 단계 끝까지 팀업 할인
                {
                    foreach (PlayerState p in PlayersInPlayerOrder().Where(p => p != null && !p.Defeated).ToList())
                    {
                        var cands = p.Deck.Concat(p.Discard)
                            .Where(c => c.Def != null && (c.Def.TextEn ?? "").Contains("Team-Up"))
                            .ToList();
                        if (cands.Count == 0) continue;
                        using (As(p))
                        {
                            if (!W114Ask("우리 도시를 지켜라",
                                    "덱과 버린 더미에서 팀업 카드 1장을 찾아 손에 넣을까요?",
                                    "61029", "찾아 손에 넣는다"))
                                continue;
                            Card found = cands.Count == 1 ? cands[0]
                                : PickCharacter("우리 도시를 지켜라 — 손에 넣을 팀업 카드", cands);
                            if (found == null) continue;
                            p.Deck.Remove(found);
                            p.Discard.Remove(found);
                            found.Zone = Zone.Hand;
                            p.Hand.Add(found);
                            Say("우리 도시를 지켜라: " + p.Label + "이(가) " + found.Name +
                                "을(를) 찾아 손에 넣습니다.");
                        }
                        Shuffle(p.Deck);
                    }
                    W114TeamUpDiscount = true;
                    Say("우리 도시를 지켜라: 단계가 끝날 때까지 각 팀업 카드의 플레이 비용이 1 줄어듭니다.");
                    return true;
                }
                case "61039": // 잠적 — 각 플레이어 일상 전환 가능 + 회복만큼 치료
                {
                    foreach (PlayerState p in PlayersInPlayerOrder().Where(p => p != null && !p.Defeated).ToList())
                    {
                        using (As(p))
                        {
                            if (p.Form == Form.Hero &&
                                W114Ask("잠적",
                                        "일상 형태로 바꿀까요? (일상 형태의 피해를 회복만큼 치료합니다)",
                                        "61039", "일상 형태로 바꾼다"))
                            {
                                ChangeFormByEffect();
                            }
                            if (p.Form == Form.AlterEgo && p.Identity != null && p.AlterDef != null)
                            {
                                int heal = Math.Min(p.AlterDef.Rec, p.Identity.Damage);
                                if (heal > 0)
                                {
                                    Say("잠적: " + p.Label + "의 일상 형태 피해 " + heal +
                                        "점을 치료합니다.");
                                    Heal(p.Identity, heal);
                                }
                            }
                        }
                        if (GameEnded) break;
                    }
                    return true;
                }
                default:
                    return false;
            }
        }

        // ══════════════════════════════════════════════ 의무 · 네메시스

        /// <summary>
        /// 워라밸(61030)은 제시카 존스 플레이어에게, 암시(61033a/b/c)는 공개한
        /// 플레이어에게 간다. 암시가 들어올 때 불굴의 의지(61032)가 있으면
        /// 페로몬 카운터 2개를 추가로 놓는다(강제 반응).
        /// </summary>
        public bool W114ResolveObligation(Card c)
        {
            if (W114Code(c, "61030"))
            {
                PlayerState jessica = W114JessicaPlayer() ?? Active;
                c.Zone = Zone.Play;
                c.Owner = jessica;
                if (!jessica.Play.Contains(c)) jessica.Play.Add(c);
                Say("워라밸: 제시카 존스 플레이어에게 갑니다. 형태를 바꾸는 추가 비용으로 손패 1장을 버립니다.");
                Ui.Refresh();
                return true;
            }
            if (W114IsSuggestion(c))
            {
                c.Zone = Zone.Play;
                c.Owner = Active;
                InitEntryCounters(c);
                if (c.Counters <= 0) c.Counters = 3;
                if (!Active.Play.Contains(c)) Active.Play.Add(c);
                Say(c.Name + ": 플레이 영역에 놓입니다. (페로몬 카운터 " + c.Counters + "개)");
                if (SideSchemes.Any(s => W114Code(s, "61032") && !IsTextBlanked(s)))
                {
                    c.Counters += 2;
                    Say("불굴의 의지: 암시 의무에 페로몬 카운터 2개를 추가로 놓습니다. (페로몬 " +
                        c.Counters + "개)");
                }
                Ui.Refresh();
                return true;
            }
            return false;
        }

        /// <summary>불굴의 의지(61032) 공개될 때 — 각 암시 의무에 페로몬 카운터 2개.</summary>
        public void W114SideSchemeEnter(Card scheme, bool isRevealed)
        {
            if (!W114Code(scheme, "61032") || GameEnded) return;
            // 검수 수정 — "공개될 때" 능력이라 공개 없이 놓인 경우(셋업·효과로 놓기)에는 발동하지 않는다.
            if (!isRevealed) return;
            var suggestions = new List<Card>();
            foreach (PlayerState p in PlayersInPlayerOrder().Where(p => p != null && !p.Defeated))
                suggestions.AddRange(p.Play.Where(c => W114IsSuggestion(c)));
            foreach (Card suggestion in suggestions)
            {
                suggestion.Counters += 2;
                Say("불굴의 의지: " + suggestion.Name + "에 페로몬 카운터 2개를 놓습니다. (페로몬 " +
                    suggestion.Counters + "개)");
            }
            if (suggestions.Count == 0)
                Say("불굴의 의지: 플레이 영역에 암시 의무가 없습니다.");
            Ui.Refresh();
        }
    }
}
