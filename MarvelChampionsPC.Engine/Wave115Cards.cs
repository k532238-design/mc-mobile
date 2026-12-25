using System;
using System.Collections.Generic;
using System.Linq;

namespace MarvelChampionsPC.Engine
{
    /// <summary>
    /// Wave 11 구간 E — 루크 케이지 영웅 팩(코드 62) 카드별 효과.
    /// 공용 상태·훅은 Wave115.cs, 등록은 Cards/Handlers/Wave115Handlers.cs.
    /// </summary>
    public sealed partial class Game
    {
        // ══════════════════════════════════════════════ 이벤트

        public void W115ResolveEvent(Card card)
        {
            if (card == null || card.Def == null || GameEnded) return;
            switch (card.Def.Code)
            {
                case "62003": // 할렘의 영웅 — 강인함 1장, 강인함마다 조종 캐릭터 준비
                {
                    W115GiveTough(Identity, 1, "할렘의 영웅");
                    int n = W115ToughCount(Identity);
                    for (int i = 0; i < n && !GameEnded; i++)
                    {
                        var cands = new List<Card>();
                        if (Identity != null && Identity.Exhausted) cands.Add(Identity);
                        cands.AddRange(Play.Where(c => c != null && c.Def != null &&
                            c.Def.Kind == CardType.Ally && c.Exhausted));
                        if (cands.Count == 0) break;
                        Card pick = cands.Count == 1 ? cands[0]
                            : PickCharacter("할렘의 영웅 — 준비시킬 캐릭터 (" + (i + 1) + "/" + n + ")", cands);
                        if (pick == null) break;
                        Say("할렘의 영웅: " + Josa.Eul(pick.Name) + " 준비시킵니다.");
                        TryReady(pick, "할렘의 영웅", Active);
                    }
                    break;
                }
                case "62004": // 강냉이 너클 — 피해 3, 강인함 버려 손으로 되돌리기 가능
                {
                    Card target = PickEnemy("강냉이 너클 — 피해 3");
                    if (target == null) break;
                    Ui.Animate(AnimKind.HeroStrike, target.Uid, "3");
                    Ui.Pause(220);
                    StrikeAndRetaliate(Identity, target, 3, "강냉이 너클", true);
                    if (!GameEnded && W115ToughCount(Identity) > 0 &&
                        W115Ask("강냉이 너클",
                            "루크 케이지에게서 강인함 상태 카드 1장을 버려 강냉이 너클을 손으로 되돌릴까요?",
                            "62004", "되돌린다"))
                    {
                        StripTough(Identity);
                        if (Discard.Remove(card))
                        {
                            ResetCard(card);
                            card.Zone = Zone.Hand;
                            Hand.Add(card);
                            Say("강냉이 너클: 강인함 상태 카드 1장을 버리고 이 이벤트를 손으로 되돌립니다.");
                        }
                    }
                    break;
                }
                case "62005": // "내 곁에 서!" — 강인함 1장, 강인함마다 위협 1 제거(최대 5)
                {
                    W115GiveTough(Identity, 1, "\"내 곁에 서!\"");
                    int amount = Math.Min(5, W115ToughCount(Identity));
                    Card scheme = PickSchemeForThreatRemoval(amount);
                    if (scheme != null)
                    {
                        Say("\"내 곁에 서!\": 위협 " + amount + "개를 제거합니다.");
                        RemoveThreat(scheme, amount, "\"내 곁에 서!\"", ThreatRemovalSource.HeroThwart);
                    }
                    break;
                }
                case "62006": // "스위트 크리스마스!" — 빌런과 교전 하수인 각각 피해 5
                {
                    var targets = new List<Card>();
                    if (Villain != null) targets.Add(Villain);
                    targets.AddRange(Minions.Where(m => m != null && m.Def != null &&
                                                         m.EngagedWith == Active));
                    foreach (Card target in targets)
                    {
                        if (GameEnded || !Enemies.Contains(target)) continue;
                        Ui.Animate(AnimKind.HeroStrike, target.Uid, "5");
                        Ui.Pause(220);
                        StrikeAndRetaliate(Identity, target, 5, "\"스위트 크리스마스!\"", true);
                    }
                    break;
                }
                case "62015": // 맞서다 — 히어로 반응 전용(W115AfterHeroDefended)
                    Say("맞서다는 히어로 반응이라 히어로가 방어한 뒤에만 사용할 수 있습니다.");
                    Ui.Sound(SoundKind.Deny);
                    break;
                case "62022": // 다이나믹 듀오 — 팀업 카드 + 지명 동료 찾기
                {
                    var teamUps = Deck.Concat(Discard).Where(c => c != null && c.Def != null &&
                        (c.Def.TextEn ?? "").Contains("Team-Up (")).ToList();
                    if (teamUps.Count == 0)
                    {
                        Say("다이나믹 듀오: 덱과 버린 더미에 팀업 카드가 없습니다.");
                        Shuffle(Deck);
                        break;
                    }
                    Card teamUp = teamUps.Count == 1 ? teamUps[0]
                        : PickCharacter("다이나믹 듀오 — 찾을 팀업 카드", teamUps);
                    if (teamUp == null) { Shuffle(Deck); break; }
                    string names = W115TeamUpNames(teamUp.Def);
                    var allies = Deck.Concat(Discard).Where(c => c != null && c.Def != null &&
                        c != teamUp && c.Def.Kind == CardType.Ally &&
                        names.Split('|').Contains(c.Def.En)).ToList();
                    Deck.Remove(teamUp);
                    Discard.Remove(teamUp);
                    ResetCard(teamUp);
                    teamUp.Zone = Zone.Hand;
                    Hand.Add(teamUp);
                    Say("다이나믹 듀오: " + Josa.Eul(teamUp.Name) + " 손에 넣습니다.");
                    if (allies.Count > 0)
                    {
                        Card ally = allies.Count == 1 ? allies[0]
                            : PickCharacter("다이나믹 듀오 — 찾을 동료", allies);
                        if (ally != null)
                        {
                            Deck.Remove(ally);
                            Discard.Remove(ally);
                            ResetCard(ally);
                            ally.Zone = Zone.Hand;
                            Hand.Add(ally);
                            Say("다이나믹 듀오: " + Josa.Eul(ally.Name) + " 손에 넣습니다.");
                        }
                    }
                    else Say("다이나믹 듀오: 팀업 키워드가 지명한 동료가 덱과 버린 더미에 없습니다.");
                    Shuffle(Deck);
                    break;
                }
                case "62023": // 파워 맨과 아이언 피스트 — 피해 2 + 캐릭터에게 강인함
                {
                    Card target = PickEnemy("파워 맨과 아이언 피스트 — 피해 2");
                    if (target != null)
                    {
                        Ui.Animate(AnimKind.HeroStrike, target.Uid, "2");
                        Ui.Pause(220);
                        StrikeAndRetaliate(Identity, target, 2, "파워 맨과 아이언 피스트", true);
                    }
                    if (!GameEnded)
                    {
                        var chars = new List<Card>();
                        foreach (PlayerState p in PlayersInPlayerOrder().Where(p => p != null && !p.Defeated))
                        {
                            if (p.Identity != null) chars.Add(p.Identity);
                            chars.AddRange(p.Play.Where(c => c != null && c.Def != null &&
                                                             c.Def.Kind == CardType.Ally));
                        }
                        chars.AddRange(Enemies.Where(e => e != null && e.Def != null));
                        Card pick = chars.Count == 1 ? chars[0]
                            : PickCharacter("파워 맨과 아이언 피스트 — 강인함을 줄 캐릭터", chars);
                        if (pick != null) W115GiveTough(pick, 1, "파워 맨과 아이언 피스트");
                    }
                    break;
                }
                case "62024": // 깨지지 않는 유대 — 위협 3 제거, 제시카·루크 총 피해 3 치료
                {
                    Card scheme = PickSchemeForThreatRemoval(3);
                    if (scheme != null)
                    {
                        Say("깨지지 않는 유대: 위협 3개를 제거합니다.");
                        RemoveThreat(scheme, 3, "깨지지 않는 유대", ThreatRemovalSource.HeroThwart);
                    }
                    for (int left = 3; left > 0 && !GameEnded; left--)
                    {
                        var chars = new List<Card>();
                        foreach (PlayerState p in PlayersInPlayerOrder().Where(p => p != null && !p.Defeated))
                        {
                            if (p.Identity != null && p.Identity.Damage > 0 &&
                                (p.Identity.Def.En == "Jessica Jones" || p.Identity.Def.En == "Luke Cage"))
                                chars.Add(p.Identity);
                            chars.AddRange(p.Play.Where(c => c != null && c.Def != null &&
                                c.Def.Kind == CardType.Ally && c.Damage > 0 &&
                                (c.Def.En == "Jessica Jones" || c.Def.En == "Luke Cage")));
                        }
                        if (chars.Count == 0) break;
                        Card pick = chars.Count == 1 ? chars[0]
                            : PickCharacter("깨지지 않는 유대 — 피해 1 치료 (남은 치료 " + left + ")", chars);
                        if (pick == null) break;
                        Heal(pick, 1);
                    }
                    break;
                }
                case "62034": // 체격 우위 — 피해 3, 자이언트거나 체력이 더 많으면 6
                {
                    Card target = PickEnemy("체격 우위 — 피해 3 또는 6");
                    if (target == null) break;
                    bool big = IsGiant || (Identity != null && HasTrait(Identity, "Giant")) || (Identity != null &&
                        Identity.MaxHp - Identity.Damage > target.MaxHp - target.Damage);
                    int amount = big ? 6 : 3;
                    Ui.Animate(AnimKind.HeroStrike, target.Uid, amount.ToString());
                    Ui.Pause(220);
                    StrikeAndRetaliate(Identity, target, amount, "체격 우위", true);
                    break;
                }
                case "62035": // 관찰하기 — 빌런 암약, 히어로에게 강인함
                {
                    Say("관찰하기: 빌런이 암약합니다.");
                    W6VillainSchemesByEffect("관찰하기", 0);
                    if (!GameEnded && Identity != null)
                        W115GiveTough(Identity, 1, "관찰하기");
                    break;
                }
            }
            Ui.Refresh();
        }

        /// <summary>팀업 키워드가 지명한 이름 둘을 '|'로 이어 돌려준다(본문 파싱).</summary>
        public static string W115TeamUpNames(CardDef def)
        {
            string text = def != null ? def.TextEn ?? "" : "";
            int at = text.IndexOf("Team-Up (", StringComparison.Ordinal);
            if (at < 0) return "";
            int end = text.IndexOf(')', at);
            if (end < 0) return "";
            string inside = text.Substring(at + 9, end - at - 9);
            string[] parts = inside.Split(new[] { " and " }, StringSplitOptions.None);
            return string.Join("|", parts.Select(s => s.Trim()));
        }

        /// <summary>플레이 제한 — 형태·팀업·장착 대상·반응 전용.</summary>
        public string W115PlayBlock(Card card)
        {
            if (card == null || card.Def == null) return null;
            switch (card.Def.Code)
            {
                case "62003":
                case "62004":
                case "62005":
                case "62006":
                case "62023":
                case "62024":
                case "62034":
                case "62035":
                    if (Form != Form.Hero)
                        return Josa.Eun(card.Name) + " 히어로 행동이라 히어로 형태에서만 플레이할 수 있습니다.";
                    if (card.Def.Code == "62023" || card.Def.Code == "62024")
                    {
                        string names = W115TeamUpNames(card.Def);
                        var inPlay = new List<string>();
                        foreach (PlayerState p in PlayersInPlayerOrder().Where(p => p != null && !p.Defeated))
                        {
                            if (p.HeroDef != null) inPlay.Add(p.HeroDef.En);
                            inPlay.AddRange(p.Play.Where(c => c != null && c.Def != null &&
                                c.Def.Kind == CardType.Ally).Select(c => c.Def.En));
                        }
                        if (!names.Split('|').All(n => inPlay.Contains(n)))
                            return card.Name + ": 팀업 — 지명된 캐릭터가 모두 플레이 영역에 있어야 합니다.";
                    }
                    return null;
                case "62015":
                    return "맞서다는 히어로 반응이라 히어로가 방어한 뒤에만 사용할 수 있습니다.";
                case "62009":
                    if (!Minions.Any(m => m != null &&
                                          !m.Attachments.Any(a => W115Code(a, "62009"))))
                        return "매를 벌다: 장착할 하수인이 없습니다.";
                    return null;
                case "62037":
                    if (!Players.Any(p => p != null && !p.Defeated &&
                            ((p.Identity != null && (HasTrait(p.Identity, "Martial Artist") ||
                                p.Identity.Attachments.Any(a => W115Code(a, "62037")))) ||
                             p.Play.Any(c => c != null && (HasTrait(c, "Martial Artist") ||
                                c.Attachments.Any(a => W115Code(a, "62037")))))))
                        return "검은 띠: 어느 플레이어든 [[무술가]] 카드를 조종할 때만 플레이할 수 있습니다.";
                    return null;
                default:
                    return null;
            }
        }

        // ══════════════════════════════════════════════ 서포트·업그레이드·장착물 활성화

        public void W115Activate(Card card)
        {
            if (card == null || card.Def == null || GameEnded) return;
            PlayerState controller = ControllerOf(card) ?? card.Owner ?? Active;
            using (As(controller))
            {
                switch (card.Def.Code)
                {
                    case "62008": // 버스타인 프로세스 — 일상 행동: 소진 → 강인함 1장(없으면 2장)
                    {
                        if (!W115IsLukeCage(controller))
                        {
                            Say("버스타인 프로세스: 루크 케이지에게만 강인함을 줄 수 있습니다.");
                            Ui.Sound(SoundKind.Deny);
                            return;
                        }
                        if (Form != Form.AlterEgo)
                        {
                            Say("버스타인 프로세스: 일상 형태에서만 사용할 수 있습니다.");
                            Ui.Sound(SoundKind.Deny);
                            return;
                        }
                        if (card.Exhausted)
                        {
                            Say("버스타인 프로세스는 이미 소진되었습니다.");
                            Ui.Sound(SoundKind.Deny);
                            return;
                        }
                        card.Exhausted = true;
                        int n = W115ToughCount(Identity) == 0 ? 2 : 1;
                        Say("버스타인 프로세스: 루크 케이지에게 강인함 상태 카드 " + n + "장을 줍니다.");
                        W115GiveTough(Identity, n, "버스타인 프로세스");
                        break;
                    }
                    case "62018": // 방어 진형 — 행동: 소진+차단 카운터 → 디펜더 동료 강인함
                    {
                        if (card.Exhausted)
                        {
                            Say("방어 진형은 이미 소진되었습니다.");
                            Ui.Sound(SoundKind.Deny);
                            return;
                        }
                        if (card.Counters <= 0)
                        {
                            Say("방어 진형: 차단 카운터가 없습니다.");
                            Ui.Sound(SoundKind.Deny);
                            return;
                        }
                        var allies = new List<Card>();
                        foreach (PlayerState p in PlayersInPlayerOrder().Where(p => p != null && !p.Defeated))
                            allies.AddRange(p.Play.Where(c => c != null && c.Def != null &&
                                c.Def.Kind == CardType.Ally && HasTrait(c, "Defender")));
                        if (allies.Count == 0)
                        {
                            Say("방어 진형: 강인함을 줄 [[디펜더]] 동료가 없습니다.");
                            Ui.Sound(SoundKind.Deny);
                            return;
                        }
                        Card pick = allies.Count == 1 ? allies[0]
                            : PickCharacter("방어 진형 — 강인함을 줄 [[디펜더]] 동료", allies);
                        if (pick == null) return;
                        card.Exhausted = true;
                        card.Counters -= 1;
                        Say("방어 진형: 차단 카운터 1개를 제거해 " + pick.Name +
                            "에게 강인함 상태 카드 1장을 줍니다. (남은 차단 카운터 " + card.Counters + "개)");
                        W115GiveTough(pick, 1, "방어 진형");
                        if (card.Counters <= 0 && controller.Play.Contains(card))
                        {
                            Say("방어 진형: 차단 카운터가 다 떨어져 버립니다.");
                            DiscardFromPlay(card, "방어 진형");
                        }
                        break;
                    }
                    case "62031": // 강화된 턱 — 히어로 행동: [physical][physical] 소비 → 버리기
                    {
                        if (Form != Form.Hero)
                        {
                            Say("강화된 턱은 히어로 행동이라 히어로 형태에서만 버릴 수 있습니다.");
                            Ui.Sound(SoundKind.Deny);
                            return;
                        }
                        var req = new PaymentRequest
                        {
                            Title = "강화된 턱",
                            CardKo = card.Def.Ko,
                            Message = "[physical] [physical] 자원을 소비해 강화된 턱을 버리세요.",
                            Card = card.Def,
                            PlayingCard = card,
                            Cost = 2,
                            RequireMix = "pp"
                        };
                        req.Options.AddRange(BuildPaymentOptions(card));
                        PaymentResult pay = Ui.Pay(req);
                        if (pay == null || pay.Cancelled || !PaymentMeets(req, pay)) return;
                        ApplyPayment(pay, 2);
                        Card host = card.Host;
                        if (host != null) host.Attachments.Remove(card);
                        card.Host = null;
                        DiscardFromPlay(card, "강화된 턱");
                        Say("강화된 턱: [physical] [physical] 자원을 소비해 버립니다.");
                        break;
                    }
                    default:
                        break;
                }
            }
            Ui.Refresh();
        }

        // ══════════════════════════════════════════════ 동료 등장

        public void W115AllyEnter(Card ally)
        {
            if (ally == null || ally.Def == null || GameEnded || IsTextBlanked(ally)) return;
            PlayerState controller = ControllerOf(ally) ?? ally.Owner ?? Active;
            using (As(controller))
            {
                switch (ally.Def.Code)
                {
                    case "62021": // 쉬헐크 — 들어온 뒤 아이덴티티에게 강인함
                        if (Identity != null &&
                            W115Ask("쉬헐크",
                                "쉬헐크가 플레이 영역에 들어왔습니다. 아이덴티티에게 강인함 상태 카드 1장을 줄까요?",
                                "62021", "준다"))
                            W115GiveTough(Identity, 1, "쉬헐크");
                        break;
                }
            }
            Ui.Refresh();
        }

        // ══════════════════════════════════════════════ 장착 (매를 벌다 · 강화된 턱 · 검은 띠)

        public bool W115Attach(Card card)
        {
            if (card == null || card.Def == null) return false;
            if (W115Code(card, "62009"))
            {
                var cands = Minions.Where(m => m != null &&
                    !m.Attachments.Any(a => W115Code(a, "62009"))).ToList();
                if (cands.Count == 0) return false;
                Card host = cands.Count == 1 ? cands[0]
                    : PickCharacter("매를 벌다 — 장착할 하수인", cands);
                if (host == null) return false;
                card.Zone = Zone.Play;
                card.Host = host;
                card.Owner = Active;
                host.Attachments.Add(card);
                Say("매를 벌다: " + host.Name + "에게 장착합니다. 그 하수인에 대한 공격은 피해 +2와 압살을 얻습니다.");
                // 반응 — 플레이한 뒤 장착된 하수인과 교전한다.
                if (host.EngagedWith != Active &&
                    W115Ask("매를 벌다",
                        Josa.Wa(host.Name) + " 교전할까요?",
                        "62009", "교전한다"))
                {
                    host.EngagedWith = Active;
                    Say("매를 벌다: " + Josa.Wa(host.Name) + " 교전합니다.");
                }
                Ui.Refresh();
                return true;
            }
            if (W115Code(card, "62031"))
            {
                Card host = Minions.FirstOrDefault(m => W115Code(m, "62029")) ?? Villain;
                if (host == null) return false;
                card.Zone = Zone.Play;
                card.Host = host;
                card.Owner = null;
                host.Attachments.Add(card);
                Say("강화된 턱: " + host.Name + "에게 장착됩니다. (공격 +1)");
                Ui.Refresh();
                return true;
            }
            if (W115Code(card, "62037"))
            {
                var chars = new List<Card>();
                foreach (PlayerState p in PlayersInPlayerOrder().Where(p => p != null && !p.Defeated))
                {
                    if (p.Identity != null &&
                        !p.Identity.Attachments.Any(a => W115Code(a, "62037")))
                        chars.Add(p.Identity);
                    chars.AddRange(p.Play.Where(c => c != null && c.Def != null &&
                        c.Def.Kind == CardType.Ally &&
                        !c.Attachments.Any(a => W115Code(a, "62037"))));
                }
                if (chars.Count == 0) return false;
                Card host = chars.Count == 1 ? chars[0]
                    : PickCharacter("검은 띠 — 장착할 우호적인 캐릭터", chars);
                if (host == null) return false;
                card.Zone = Zone.Play;
                card.Host = host;
                card.Owner = Active;
                host.Attachments.Add(card);
                if (!host.GrantedTraits.Contains("Martial Artist"))
                    host.GrantedTraits.Add("Martial Artist");
                Say("검은 띠: " + host.Name + "에게 장착합니다. 체력 +1과 [[무술가]] 특성을 얻습니다.");
                Ui.Refresh();
                return true;
            }
            return false;
        }

        // ══════════════════════════════════════════════ 부가 음모 격파 (독기 어린 속삭임)

        public void W115SideSchemeDefeated(Card scheme)
        {
            if (!W115Code(scheme, "62030") || GameEnded) return;
            PlayerState defeater = LastSchemeDefeatCredit ?? CurrentDefeatCredit() ?? Active;
            using (As(defeater))
            {
                Say("독기 어린 속삭임: 격파한 플레이어는 [[서펜트 소사이어티]] 하수인이 나올 때까지 조우 덱 맨 위를 버립니다.");
                // 덱+버린 더미에 서펜트 소사이어티 하수인이 없으면(전부 플레이/뒷면/제거)
                // 버리기→재섞기를 무한 반복하므로 현재 덱만 버리고 멈춘다.
                bool anySerpent = EncounterDeck.Concat(EncounterDiscard).Any(c => c != null &&
                    c.Def != null && c.Def.Kind == CardType.Minion &&
                    TraitsContain(c.Def.Traits ?? "", "Serpent Society"));
                int guard = anySerpent ? (EncounterDeck.Count + EncounterDiscard.Count) * 3 + 10
                                       : EncounterDeck.Count;
                while (!GameEnded && guard-- > 0)
                {
                    Card top = TopEncounter();
                    if (top == null)
                    {
                        Say("독기 어린 속삭임: 조우 덱이 비어 공개할 하수인이 없습니다.");
                        break;
                    }
                    if (top.Def != null && top.Def.Kind == CardType.Minion &&
                        TraitsContain(top.Def.Traits ?? "", "Serpent Society"))
                    {
                        Say("독기 어린 속삭임: " + Josa.Eul(top.Name) + " 공개합니다.");
                        PutMinion(top, true);
                        break;
                    }
                    Say("독기 어린 속삭임: " + Josa.Eul(top.Name) + " 버립니다.");
                    ToEncounterDiscard(top);
                }
                if (!anySerpent)
                    Say("독기 어린 속삭임: 조우 덱에 [[서펜트 소사이어티]] 하수인이 없어 공개하지 못합니다.");
            }
            Ui.Refresh();
        }

        // ══════════════════════════════════════════════ ★부스트 (코튼마우스 · 독기 어린 속삭임 · 아스프)

        public void W115Boost(Card boost)
        {
            if (boost == null || boost.Def == null || GameEnded) return;
            switch (boost.Def.Code)
            {
                case "62029": // 코튼마우스 — 루크 케이지 플레이어에게 뒷면 조우 카드로
                {
                    PlayerState luke = Players.FirstOrDefault(p => W115IsLukeCage(p) && !p.Defeated) ?? Active;
                    Say("코튼마우스: 이 카드를 루크 케이지 플레이어에게 뒷면 조우 카드로 줍니다. (부스트)");
                    boost.Zone = Zone.SetAside;
                    boost.EngagedWith = luke;
                    W97DealFacedownEncounter(luke, boost);
                    break;
                }
                case "62030": // 독기 어린 속삭임 — 혼란
                    Say("독기 어린 속삭임: 당신은 혼란 상태가 됩니다. (부스트)");
                    if (Identity != null) AddStatus(Identity, Status.Confused, "혼란");
                    break;
                case "62032": // 아스프 — 기절
                    Say("아스프: 당신은 기절 상태가 됩니다. (부스트)");
                    if (Identity != null) AddStatus(Identity, Status.Stunned, "기절");
                    break;
            }
            Ui.Refresh();
        }
    }
}
