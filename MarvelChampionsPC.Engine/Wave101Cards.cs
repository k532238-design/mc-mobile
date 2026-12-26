using System;
using System.Collections.Generic;
using System.Linq;

namespace MarvelChampionsPC.Engine
{
    /// <summary>
    /// Wave 10 구간 A — 시빌 워 영웅부(56001~56058) 카드별 효과.
    /// 공용 상태·반응 훅은 Wave101.cs, 등록은 Cards/Handlers/Wave101Handlers.cs.
    /// </summary>
    public sealed partial class Game
    {
        // ══════════════════════════════════════════════ 이벤트

        public void W101ResolveEvent(Card card, PaymentResult pay)
        {
            if (card == null || card.Def == null || GameEnded) return;
            switch (card.Def.Code)
            {
                case "56008": // 이빨과 발톱 — 피해 4, 피해 4
                    for (int i = 0; i < 2 && !GameEnded; i++)
                    {
                        Card t = PickEnemy("이빨과 발톱 — 피해 4 (" + (i + 1) + "/2)");
                        if (t == null) break;
                        Say("이빨과 발톱: " + t.Name + "에게 피해 4점");
                        Ui.Animate(AnimKind.HeroStrike, t.Uid, "4");
                        Ui.Pause(220);
                        DealDamage(t, 4, false, "이빨과 발톱", true);
                    }
                    break;
                case "56009": // 고양이 감각 — 위협 3 제거, 마지막이면 하수인 기절
                {
                    Card sch = PickSchemeForThreatRemoval(3);
                    if (sch != null)
                    {
                        int before = sch == MainScheme ? Threat : sch.Threat;
                        RemoveThreat(sch, 3, "고양이 감각", ThreatRemovalSource.HeroThwart);
                        int after = sch == MainScheme ? Threat : sch.Threat;
                        if (before > 0 && after <= 0 && Minions.Count > 0 && !GameEnded)
                        {
                            Card m = Minions.Count == 1 ? Minions[0]
                                : PickCharacter("고양이 감각 — 기절시킬 하수인", Minions.ToList());
                            if (m != null)
                            {
                                AddStatus(m, Status.Stunned, "기절");
                                Say("고양이 감각: 마지막 위협을 제거해 " + Josa.Eul(m.Name) + " 기절시킵니다.");
                            }
                        }
                    }
                    break;
                }
                case "56015": // "덤벼!" — 교전 하수인마다 1장
                {
                    int n = W101EngagedCount(Active);
                    Say("\"덤벼!\": 교전 중인 하수인 " + n + "명만큼 카드 " + n + "장을 뽑습니다.");
                    if (n > 0) DrawToHand(n);
                    break;
                }
                case "56016": // 일격 필살 — 업그레이드 장착 비정예 하수인 격파
                {
                    var cands = Minions.Where(m => !HasTrait(m, "Elite") &&
                        m.Attachments.Any(a => a.Def != null &&
                            a.Def.Kind == CardType.Upgrade)).ToList();
                    if (cands.Count == 0)
                    {
                        Say("일격 필살: 격파할 하수인이 없습니다.");
                        break;
                    }
                    Card m = cands.Count == 1 ? cands[0]
                        : PickCharacter("일격 필살 — 격파할 하수인", cands);
                    if (m != null)
                    {
                        Say("일격 필살: " + Josa.Eul(m.Name) + " 격파합니다. (격파될 때 능력 무시)");
                        Ui.Animate(AnimKind.HeroStrike, m.Uid, "격파");
                        // 구간55 E4 — "Ignore any When Defeated abilities on that minion":
                        // 공용 격파 경로에 무시 플래그를 세워 하수인 본인의 격파될 때만 막는다.
                        DefeatMinionIgnoringWhenDefeated(m);
                    }
                    break;
                }
                case "56037": // 형태 변환 일격 — 피해 5, 형태 업그레이드 준비
                {
                    Card t = PickEnemy("형태 변환 일격 — 피해 5");
                    if (t != null)
                    {
                        Say("형태 변환 일격: " + t.Name + "에게 피해 5점");
                        Ui.Animate(AnimKind.HeroStrike, t.Uid, "5");
                        Ui.Pause(220);
                        DealDamage(t, 5, false, "형태 변환 일격", true);
                    }
                    Card shape = Play.FirstOrDefault(c => HasTrait(c, "Shapeshift") && c.Exhausted);
                    if (shape != null && !GameEnded)
                    {
                        TryReady(shape, "형태 변환 일격");
                        Say("형태 변환 일격: " + Josa.Eul(shape.Name) + " 준비시킵니다.");
                    }
                    break;
                }
                case "56039": // 사칭 — 위협 4 제거, 마지막이면 일상 전환 가능
                {
                    Card sch = PickSchemeForThreatRemoval(4);
                    if (sch != null)
                    {
                        int before = sch == MainScheme ? Threat : sch.Threat;
                        RemoveThreat(sch, 4, "사칭", ThreatRemovalSource.HeroThwart);
                        int after = sch == MainScheme ? Threat : sch.Threat;
                        if (before > 0 && after <= 0 && Form == Form.Hero && !GameEnded &&
                            W101Ask("사칭", "마지막 위협을 제거했습니다. 일상 형태로 변신할까요?",
                                "56039", "일상 형태로 변신한다"))
                        {
                            if (ChangeFormByEffect())
                                Say("사칭: 일상 형태로 변신합니다.");
                        }
                    }
                    break;
                }
                case "56040": // 형태 변환자 — 형태 업그레이드 탐색
                    W101SearchToHand(Active, c => HasTrait(c, "Shapeshift"),
                        "형태 변환자", "56040", false);
                    break;
                case "56048": // 도발 (42016 재판과 동일)
                {
                    Say("도발: 빌런이 당신을 공격합니다. (다른 캐릭터는 방어할 수 없습니다.)");
                    bool prev = W73NoOtherDefenders;
                    W73NoOtherDefenders = true;
                    try
                    {
                        if (Villain != null) VillainAttacks("도발");
                    }
                    finally { W73NoOtherDefenders = prev; }
                    if (!GameEnded) { Say("도발: 카드 3장을 뽑습니다."); DrawToHand(3); }
                    break;
                }
                case "56049": // 태클 (05015 재판과 동일)
                {
                    Card t = PickEnemy("태클 — 기절시킬 적");
                    if (t != null)
                    {
                        AddStatus(t, Status.Stunned, "기절");
                        Say("태클: " + Josa.Eul(t.Name) + " 기절시킵니다.");
                        bool physical = pay != null && pay.Used.Any(o =>
                            o.Type == "physical" || o.Type == "wild");
                        if (physical && Enemies.Contains(t))
                        {
                            Say("태클: [physical] 자원으로 지불해 " + t.Name + "에게 피해 3점");
                            // 정리2 묶음1 C2 — Hero Action (attack)이라 피해도 공격 피해다:
                            // 원본 05015 정형 효과의 attack op와 같은 경로(보복·공격 보정).
                            Ui.Animate(AnimKind.HeroStrike, t.Uid, "3");
                            Ui.Pause(220);
                            StrikeAndRetaliate(Identity, t, 3, "태클", true);
                        }
                    }
                    break;
                }
                case "56053": // 상황 파악 (12033 재판과 동일)
                    V192HandBonus += 1;
                    Say("상황 파악: 이번 단계 손패 크기 +1");
                    break;
            }
            Ui.Refresh();
        }

        // ══════════════════════════════════════════════ 서포트·업그레이드 활성화

        /// <summary>클릭 활성화 가능 여부(중앙 CanActivate 훅용).</summary>
        public bool W101IsActivatable(Card c)
        {
            if (c == null || c.Def == null) return false;
            switch (c.Def.Code)
            {
                case "56003": return Form == Form.AlterEgo && !c.Exhausted;
                case "56031": return Form == Form.AlterEgo && !c.Exhausted;
                case "56044": return !c.Exhausted && c.Counters > 0;
                case "56004":
                case "56005":
                case "56006":
                case "56012":
                case "56013":
                case "56014":
                case "56032":
                case "56033":
                case "56034":
                case "56035":
                case "56036":
                case "56043":
                case "56045":
                case "56046":
                    return true;   // 지속·반응·자원 전용 — 클릭 시 안내
                default: return false;
            }
        }

        public void W101Activate(Card card)
        {
            if (card == null || card.Def == null || GameEnded) return;
            switch (card.Def.Code)
            {
                case "56003": // 관할 본부 — 일상 행동, 소진 → 위협 1+교전 하수인 수 제거
                {
                    if (Form != Form.AlterEgo)
                    {
                        Say("관할 본부: 일상 행동이라 일상 형태에서만 사용할 수 있습니다.");
                        Ui.Sound(SoundKind.Deny);
                        return;
                    }
                    if (card.Exhausted) { Say("관할 본부가 이미 소진되었습니다."); return; }
                    int amount = 1 + W101EngagedCount(Active);
                    Card sch = PickSchemeForThreatRemoval(amount);
                    if (sch == null) return;
                    card.Exhausted = true;
                    Say("관할 본부: 소진해 위협 " + Josa.Eul(amount) + " 제거합니다.");
                    RemoveThreat(sch, amount, "관할 본부", ThreatRemovalSource.Direct);
                    break;
                }
                case "56031": // 알트먼 거주지 — 일상 행동, 치료 2 + 헐클링 카드 섞기
                {
                    if (Form != Form.AlterEgo)
                    {
                        Say("알트먼 거주지: 일상 행동이라 일상 형태에서만 사용할 수 있습니다.");
                        Ui.Sound(SoundKind.Deny);
                        return;
                    }
                    if (card.Exhausted) { Say("알트먼 거주지가 이미 소진되었습니다."); return; }
                    card.Exhausted = true;
                    if (Identity != null && Identity.Damage > 0)
                    {
                        Heal(Identity, 2);
                        Say("알트먼 거주지: 테디 알트먼의 피해 2점을 치료합니다.");
                    }
                    var cands = Discard.Where(c => c.Def != null && c.Def.Set == "hulkling").ToList();
                    if (cands.Count > 0)
                    {
                        Card pick = cands.Count == 1 ? cands[0]
                            : PickCharacter("알트먼 거주지 — 덱에 섞어 넣을 헐클링 카드", cands);
                        if (pick != null)
                        {
                            Discard.Remove(pick);
                            ResetCard(pick);
                            pick.Zone = Zone.Deck;
                            Deck.Add(pick);
                            Shuffle(Deck);
                            Say("알트먼 거주지: " + Josa.Eul(pick.Name) + " 덱에 섞어 넣습니다.");
                        }
                    }
                    break;
                }
                case "56044": // 야간 간호사 (09019 재판과 동일)
                {
                    if (card.Exhausted || card.Counters <= 0)
                    {
                        Say("야간 간호사: 소진됐거나 의료 카운터가 없습니다.");
                        return;
                    }
                    // 정리1B A6 — "a hero"라 히어로 형태만 후보(일상 형태 제외, 09019 앞군 기준).
                    var heroes = Players.Where(p => p != null && !p.Defeated && p.Identity != null &&
                                                    p.Form == Form.Hero)
                        .Select(p => p.Identity).ToList();
                    if (heroes.Count == 0)
                    {
                        Say("야간 간호사: 치료할 히어로가 없습니다.");
                        return;
                    }
                    Card hero = heroes.Count == 1 ? heroes[0]
                        : PickCharacter("야간 간호사 — 치료할 히어로", heroes);
                    if (hero == null) return;
                    card.Exhausted = true;
                    card.Counters--;
                    Heal(hero, 1);
                    Say("야간 간호사: " + hero.Name + "의 피해 1점을 치료합니다. (의료 " + card.Counters + ")");
                    if (hero.Status != Status.None || hero.ToughCards > 0)   // 정리1B A6 — 강인함 카드만 있어도 상태 버리기 대상
                    {
                        var p = new ChoicePrompt
                        {
                            Title = "야간 간호사",
                            Message = hero.Name + "의 상태 카드 1장을 버립니다. 어느 상태를 버릴까요?",
                            PreviewCode = "56044",
                            Cancelable = false
                        };
                        var kinds = new List<Status>();
                        if ((hero.Status & Status.Stunned) != 0) { p.Add("기절"); kinds.Add(Status.Stunned); }
                        if ((hero.Status & Status.Confused) != 0) { p.Add("혼란"); kinds.Add(Status.Confused); }
                        if (hero.Tough) { p.Add("강인함"); kinds.Add(Status.Tough); }
                        int i = Choose(p);
                        if (i >= 0 && i < kinds.Count)
                        {
                            // 정리1B A6 — 강인함은 공용 StripTough로(다중 강인함·버림 반응 포함).
                            if (kinds[i] == Status.Tough) StripTough(hero);
                            else hero.Status &= ~kinds[i];
                            Say("야간 간호사: 상태 카드 1장을 버립니다.");
                        }
                    }
                    if (card.Counters <= 0) DiscardFromPlay(card, "의료 카운터 소진");
                    break;
                }
                default:
                    break;
            }
            Ui.Refresh();
        }

        // ══════════════════════════════════════════════ 동료 등장

        public void W101AllyEnter(Card ally)
        {
            if (ally == null || ally.Def == null || GameEnded || IsTextBlanked(ally)) return;
            PlayerState owner = ControllerOf(ally) ?? Active;
            switch (ally.Def.Code)
            {
                case "56002": // 문 나이트 — 강제: 하수인을 불러 기절·혼란
                {
                    Card minion = W101SearchEncounterMinion(owner, "문 나이트", false, forced: true);
                    if (minion != null)
                    {
                        AddStatus(minion, Status.Stunned, "기절");
                        AddStatus(minion, Status.Confused, "혼란");
                        Say("문 나이트: " + Josa.Eul(minion.Name) + " 기절시키고 혼란에 빠뜨립니다.");
                    }
                    break;
                }
                case "56011": // 스파이더걸 (04040 재판과 동일) — 하수인 기절·혼란
                    // 정리 3단계 항목8 B6: "After you play Spider-Girl from your hand"라
                    // 손패 플레이만 발동한다(놓기·버린 더미 플레이 제외, 04040과 통일).
                    // 질문·대상 선택은 조종자 맥락에서 한다. 공개 연기는 공용 큐가 맡는다.
                    if (!AllyEnteringFromHand) break;
                    using (As(owner))
                    {
                        if (Minions.Count > 0 &&
                            W101Ask("스파이더걸", "하수인 하나를 기절시키고 혼란에 빠뜨릴까요?",
                                "56011", "기절·혼란"))
                        {
                            Card m = Minions.Count == 1 ? Minions[0]
                                : PickCharacter("스파이더걸 — 기절·혼란에 빠뜨릴 하수인", Minions.ToList());
                            if (m != null)
                            {
                                AddStatus(m, Status.Stunned, "기절");
                                AddStatus(m, Status.Confused, "혼란");
                                Say("스파이더걸: " + Josa.Eul(m.Name) + " 기절시키고 혼란에 빠뜨립니다.");
                            }
                        }
                    }
                    break;
                case "56019": // 옐로재킷 — 덱 맨 위 5장에서 업그레이드 탐색
                    // 구간55 A2 — 원문에 섞기 문구가 없어 덱 순서를 보존한다.
                    if (W101Ask("옐로재킷", "덱 맨 위 5장에서 업그레이드 1장을 찾아 손에 넣을까요?",
                            "56019", "찾는다"))
                        W101SearchTopToHand(owner, 5,
                            c => c.Def.Kind == CardType.Upgrade, "옐로재킷", "56019",
                            shuffleAfter: false);
                    break;
                case "56030": // 위칸 — 아이덴티티 전용 이벤트 탐색
                    // 구간55 E3: "After you play Wiccan from your hand"라 손패 플레이만
                    // 발동한다(놓기·버린 더미 플레이 제외, 56011과 통일).
                    // 질문·탐색은 조종자 맥락에서 한다.
                    if (!AllyEnteringFromHand) break;
                    using (As(owner))
                    {
                        if (W101Ask("위칸", "덱과 버린 더미에서 아이덴티티 전용 이벤트 1장을 찾아 손에 넣을까요?",
                                "56030", "찾는다"))
                        {
                            string set = owner != null && owner.HeroDef != null ? owner.HeroDef.Set : "";
                            W101SearchToHand(owner, c => c.Def.Kind == CardType.Event &&
                                !string.IsNullOrEmpty(set) && c.Def.Set == set,
                                "위칸", "56030", true);
                        }
                    }
                    break;
                case "56042": // 브라더 부두 (09012 재판과 동일) — 덱 맨 위 5장에서 이벤트 탐색
                    // 정리 3단계 항목8 A2: 조종자 덱/손패(owner=ControllerOf), 질문도
                    // 조종자 맥락에서 한다. 거절하면 보지도 섞지도 않는다.
                    using (As(owner))
                    {
                        if (W101Ask("브라더 부두", "덱 맨 위 5장에서 이벤트 카드 1장을 찾아 손에 넣을까요?",
                                "56042", "찾는다"))
                            // 구간55 A2 — 원문 "Shuffle your deck."대로 탐색 뒤 섞는다.
                            W101SearchTopToHand(owner, 5,
                                c => c.Def.Kind == CardType.Event, "브라더 부두", "56042",
                                shuffleAfter: true);
                    }
                    break;
            }
            Ui.Refresh();
        }

        // ══════════════════════════════════════════════ 의무

        /// <summary>너무 깊이 빠짐(56023) · 복잡한 혈통(56054).</summary>
        public bool W101ResolveObligation(Card c)
        {
            if (c == null || c.Def == null) return false;
            bool tigra = c.Def.Code == "56023";
            bool hulkling = c.Def.Code == "56054";
            if (!tigra && !hulkling) return false;
            PlayerState owner = tigra ? (W101TigraPlayer() ?? Active)
                                      : (W101HulklingPlayer() ?? Active);
            using (As(owner))
            {
                Say(c.Name + ": " + (tigra ? "그리어 넬슨" : "테디 알트먼") + " 플레이어에게 줍니다.");
                // "Discard each [[Shapeshift]] upgrade"는 0장이어도 해결된다(사업 문제 전례).
                bool secondAvailable = true;
                if (Form == Form.Hero)
                {
                    bool mustFlip = !secondAvailable && Identity != null && !Identity.Exhausted;
                    var p = new ChoicePrompt
                    {
                        Title = c.Name,
                        Message = mustFlip
                            ? "두 번째 선택지를 고를 수 없어 일상 형태로 전환해야 합니다."
                            : "일상 형태로 전환할 수 있습니다. 전환할까요?",
                        PreviewCode = c.Def.Code,
                        Cancelable = false
                    };
                    p.Add("일상 형태로 전환한다");
                    if (!mustFlip) p.Add("히어로 형태를 유지한다");
                    if (Choose(p) == 0 && !ChangeFormByEffect())
                        Say(c.Name + ": 형태를 바꾸지 못합니다.");
                }

                bool canRemove = Form == Form.AlterEgo && Identity != null && !Identity.Exhausted;
                if (!canRemove && !secondAvailable && tigra)
                {
                    // 티그라는 두 번째 선택지가 항상 가능하므로 여기 오지 않는다.
                }
                if (!canRemove && !secondAvailable)
                {
                    Say(c.Name + ": 고를 수 있는 선택지가 없어 효과 없이 버립니다.");
                    c.Zone = Zone.EncounterDiscard;
                    EncounterDiscard.Add(c);
                    Ui.Refresh();
                    return true;
                }

                var q = new ChoicePrompt
                {
                    Title = c.Name,
                    Message = "다음 중 하나를 합니다.",
                    PreviewCode = c.Def.Code,
                    Cancelable = false
                };
                q.Add(Josa.Eul((tigra ? "그리어 넬슨" : "테디 알트먼")) + " 소진 → " + Josa.Eul(c.Name) + " 게임에서 제거",
                    "remove", canRemove ? null : "일상 형태에서 소진되지 않았을 때만 고를 수 있습니다", canRemove);
                q.Add(tigra
                        ? "교전 중인 각 하수인이 활성화합니다. 활성화한 하수인이 없으면 쇄도. 이 카드를 버린다"
                        : "조종하는 각 [[형태 변환]] 업그레이드를 버립니다. 이 카드를 버린다",
                    "second", secondAvailable ? null : "고를 수 있는 대상이 없습니다", secondAvailable);
                int pick = Choose(q);
                if (pick == 0 && !canRemove) pick = 1;
                if (pick == 1 && !secondAvailable) pick = 0;
                if (pick < 0) pick = canRemove ? 0 : 1;

                if (pick == 0)
                {
                    Identity.Exhausted = true;
                    c.Zone = Zone.Removed;
                    Say(c.Name + ": 아이덴티티가 소진되고 이 카드는 게임에서 제거됩니다.");
                }
                else if (tigra)
                {
                    var engaged = W101EngagedMinions(owner);
                    int activated = 0;
                    foreach (Card m in engaged)
                    {
                        if (GameEnded || !Minions.Contains(m)) continue;
                        Say("너무 깊이 빠짐: " + Josa.Iga(m.Name) + " 당신에게 활성화합니다.");
                        MinionActivation(m);
                        activated++;
                    }
                    c.Zone = Zone.EncounterDiscard;
                    EncounterDiscard.Add(c);
                    if (activated == 0 && !GameEnded)
                    {
                        Say("너무 깊이 빠짐: 활성화한 하수인이 없어 쇄도를 얻습니다.");
                        Surge("너무 깊이 빠짐");
                    }
                }
                else
                {
                    foreach (Card shape in Play.Where(x => HasTrait(x, "Shapeshift")).ToList())
                    {
                        Say("복잡한 혈통: " + Josa.Eul(shape.Name) + " 버립니다.");
                        DiscardFromPlay(shape, "복잡한 혈통");
                    }
                    c.Zone = Zone.EncounterDiscard;
                    EncounterDiscard.Add(c);
                }
                Ui.Refresh();
                return true;
            }
        }

        // ══════════════════════════════════════════════ 배반·부스트·장착·하수인·음모

        /// <summary>넌 나랑 간다!(56058) 공개될 때.</summary>
        public void W101Treachery(Card card)
        {
            if (card == null || !W101Code(card, "56058") || GameEnded) return;
            var gone = DiscardTopCards(3, "넌 나랑 간다!");
            var icons = new HashSet<string>();
            foreach (Card c in gone)
                foreach (string r in c.Def.Res ?? new List<string>()) icons.Add(r);
            int n = icons.Count;
            if (Form == Form.AlterEgo)
            {
                Say("넌 나랑 간다! (일상): 서로 다른 자원 아이콘 " + n + "종 — 메인 음모에 위협 " + n);
                if (MainScheme != null && n > 0) PlaceThreat(MainScheme, n, "넌 나랑 간다!");
            }
            else
            {
                Say("넌 나랑 간다! (히어로): 서로 다른 자원 아이콘 " + n + "종 — 피해 " + n + "점");
                if (Identity != null && n > 0) DealDamage(Identity, n, false, "넌 나랑 간다!");
            }
            Ui.Refresh();
        }

        /// <summary>★부스트 — 더 후드의 망토(56026) · 마담 마스크(56027).</summary>
        public void W101Boost(Card boost)
        {
            if (boost == null || boost.Def == null || GameEnded) return;
            if (boost.Def.Code == "56026")
            {
                Card host = Minions.FirstOrDefault(m => W101Code(m, "56024")) ?? Villain;
                if (host == null) return;
                boost.Zone = Zone.Play;
                boost.Host = host;
                if (!host.Attachments.Contains(boost)) host.Attachments.Add(boost);
                Say("더 후드의 망토 (★부스트): " + host.Name + "에게 장착합니다.");
            }
            else if (boost.Def.Code == "56027")
            {
                Card scheme = SideSchemes.FirstOrDefault(s => W101Code(s, "56025"));
                if (scheme != null)
                {
                    Say("마담 마스크 (★부스트): 범죄 지하세계에 위협 2를 놓습니다.");
                    PlaceThreat(scheme, 2, "마담 마스크 (부스트)");
                }
                else
                {
                    // 범죄 지하세계가 없으면 [boost][boost] — 부스트 아이콘 2개 추가.
                    Say("마담 마스크 (★부스트): 범죄 지하세계가 없어 [boost] [boost]를 얻습니다."); // 아이콘은 VillainPhase 합산 지점에서 가산(웨이브10 검수)
                }
            }
            Ui.Refresh();
        }

        /// <summary>장착 — 더 후드의 망토(56026) · 판타스틱 파워(56057).</summary>
        public bool W101Attach(Card attachment)
        {
            if (attachment == null || attachment.Def == null) return false;
            if (attachment.Def.Code == "56026")
            {
                Card host = Minions.FirstOrDefault(m => W101Code(m, "56024")) ?? Villain;
                if (host == null) return false;
                attachment.Zone = Zone.Play;
                attachment.Host = host;
                if (!host.Attachments.Contains(attachment)) host.Attachments.Add(attachment);
                Say("더 후드의 망토: " + host.Name + "에게 장착합니다. (암약 +1, 공격 +1)");
                Ui.Refresh();
                return true;
            }
            if (attachment.Def.Code == "56057")
            {
                Card skrull = Minions.FirstOrDefault(m => W101Code(m, "56055"));
                if (skrull == null)
                {
                    skrull = EncounterDeck.FirstOrDefault(c => W101Code(c, "56055")) ??
                             EncounterDiscard.FirstOrDefault(c => W101Code(c, "56055"));
                    if (skrull != null)
                    {
                        EncounterDeck.Remove(skrull);
                        EncounterDiscard.Remove(skrull);
                        Shuffle(EncounterDeck);
                        Say("판타스틱 파워: 슈퍼 스크럴을 찾아 교전 중인 상태로 놓습니다.");
                        PutMinion(skrull, false);
                        skrull = Minions.FirstOrDefault(m => W101Code(m, "56055"));
                    }
                }
                if (skrull == null)
                {
                    // 구간55 P4 — 원문은 슈퍼 스크럴을 찾아 장착할 뿐이다.
                    // 찾지 못하면(게임에서 제거된 뒤 등) 아무 일도 일어나지 않고
                    // 이 카드는 조우 버린 더미로 간다. 빌런 장착 폴백은 없다.
                    // true를 돌려줘야 AttachEncounter의 기본 빌런 장착으로
                    // 넘어가지 않는다.
                    Say("판타스틱 파워: 슈퍼 스크럴을 찾지 못해 아무 일도 일어나지 않습니다.");
                    attachment.Host = null;
                    ToEncounterDiscard(attachment);
                    Ui.Refresh();
                    return true;
                }
                attachment.Zone = Zone.Play;
                attachment.Host = skrull;
                if (!skrull.Attachments.Contains(attachment)) skrull.Attachments.Add(attachment);
                Say("판타스틱 파워: 슈퍼 스크럴에게 장착합니다. (체력 +3, 보복 1, 암약 +1, 공격 +1)");
                if (Form == Form.Hero && !GameEnded && Minions.Contains(skrull))
                {
                    Say("판타스틱 파워: 히어로 형태라 슈퍼 스크럴이 당신을 공격합니다.");
                    MinionAttack(skrull);
                }
                Ui.Refresh();
                return true;
            }
            return false;
        }

        /// <summary>하수인 등장 — 마담 마스크(56027) 공개될 때.</summary>
        public void W101MinionEnter(Card minion, bool isRevealed)
        {
            if (minion == null || !W101Code(minion, "56027") || !isRevealed || GameEnded) return;
            W101PlaceOnCriminalUnderworld(2, "마담 마스크");
        }

        /// <summary>
        /// 웨이브10 검수 — 위험한 신병들(56091) 강제 난입: 하수인이 격파될 때
        /// 그 하수인을 적 리더에게 뒷면 부스트 카드로 준다. W112 선례와 같은 가드.
        /// </summary>
        public void W101AfterMinionDefeated56091(Card minion)
        {
            if (minion == null || minion.AsMinion || GameEnded || Villain == null) return;
            Card scheme = SideSchemes.FirstOrDefault(c => c != null && c.Def != null && c.Def.Code == "56091" && c.Zone == Zone.Play);
            if (scheme == null || IsTextBlanked(scheme)) return;
            if (!EncounterDiscard.Contains(minion)) return;
            W112GiveFacedownBoostToVillain(minion, "위험한 신병들 (강제 난입)");
        }

        /// <summary>부가 음모 격파 — 스크럴 비즈니스 아래 카드 반환.</summary>
        public void W101SideSchemeDefeat(Card scheme)
        {
            if (scheme == null || !W101Code(scheme, "56056")) return;
            W101SkrullBusinessDefeated();
        }
    }
}
