using System;
using System.Collections.Generic;
using System.Linq;

namespace MarvelChampionsPC.Engine
{
    /// <summary>
    /// Wave 11 구간 G — 아이언 피스트 영웅 팩(코드 64) 카드별 효과.
    /// 공용 상태·훅은 Wave117.cs, 등록은 Cards/Handlers/Wave117Handlers.cs.
    /// </summary>
    public sealed partial class Game
    {
        // ══════════════════════════════════════════════ 이벤트

        public void W117ResolveEvent(Card card)
        {
            if (card == null || card.Def == null || GameEnded) return;
            switch (card.Def.Code)
            {
                case "64002": // 심호흡 — 아이언 피스트 카드가 나올 때까지 덱 위를 버리고 손에 넣기
                {
                    bool anyInDeckOrDiscard = Deck.Concat(Discard)
                        .Any(c => c != null && c.Def != null && c.Def.Set == "iron_fist");
                    if (!anyInDeckOrDiscard)
                    {
                        Say("심호흡: 덱과 버린 더미에 아이언 피스트 카드가 없습니다.");
                        break;
                    }
                    Card found = null;
                    int guard = Deck.Count + Discard.Count;
                    while (found == null && guard-- > 0)
                    {
                        if (Deck.Count == 0 && !RefillPlayerDeckIfEmpty()) break;
                        if (Deck.Count == 0) break;
                        Card top = Deck[0];
                        if (top.Def != null && top.Def.Set == "iron_fist")
                        {
                            Deck.RemoveAt(0);
                            found = top;
                            break;
                        }
                        top = TopDiscardCandidate();   // 봇 검수(별건) — 공용 덱 위 버리기
                        if (top == null) break;
                        Say("심호흡: " + Josa.Eul(top.Name) + " 버립니다.");
                    }
                    if (found != null)
                    {
                        ResetCard(found);
                        found.Zone = Zone.Hand;
                        EnterHand(Active, found);
                        Say("심호흡: 아이언 피스트 카드 " + Josa.Eul(found.Name) + " 손에 넣습니다.");
                    }
                    break;
                }
                case "64003": // 드래곤 펀치 — 피해 2 + 기 최대 5개 제거 시 개당 +2, 3개 이상이면 기절
                {
                    Card target = PickEnemy("드래곤 펀치 — 피해 2점 이상");
                    if (target == null) break;
                    int chi = Math.Min(5, W117Chi(Active));
                    int use = 0;
                    if (chi > 0)
                    {
                        var prompt = new ChoicePrompt
                        {
                            Title = "드래곤 펀치 — 기 카운터",
                            Message = "제거할 기 카운터 수를 고르세요. 1개마다 피해 +2, 3개 이상이면 기절도 줍니다. (기 " +
                                      W117Chi(Active) + "개)",
                            PreviewCode = "64003",
                            CancelLabel = "제거하지 않는다"
                        };
                        for (int n = 1; n <= chi; n++)
                            prompt.Add("기 " + n + "개 제거 (피해 " + (2 + 2 * n) + ")", n);
                        int pick = Choose(prompt);
                        if (pick >= 0 && pick < prompt.Options.Count)
                            use = (int)prompt.Options[pick].Tag;
                    }
                    if (use > 0 && !W117RemoveChi(Active, use, "드래곤 펀치")) use = 0;
                    int amount = 2 + 2 * use;
                    Ui.Animate(AnimKind.HeroStrike, target.Uid, amount.ToString());
                    Ui.Pause(220);
                    StrikeAndRetaliate(Identity, target, amount, "드래곤 펀치", true);
                    if (!GameEnded && use >= 3 && EnemyAsSameCharacter(target) != null)
                    {
                        Say("드래곤 펀치: 기 카운터를 3개 이상 제거해 " + Josa.Eul(target.Name) + " 기절 상태로 만듭니다.");
                        AddStatus(target, Status.Stunned, "기절");
                    }
                    break;
                }
                case "64004": // 분노의 주먹 — 피해 1점씩 세 번
                    W117AttackPings(3, "분노의 주먹", "64004");
                    break;
                case "64005": // 만물의 이치 — 위협 2 제거, 기 2개로 위협 2 추가 제거 가능
                {
                    Card scheme = PickSchemeForThreatRemoval(2);
                    if (scheme != null)
                    {
                        Say("만물의 이치: 위협 2개를 제거합니다.");
                        RemoveThreat(scheme, 2, "만물의 이치", ThreatRemovalSource.HeroThwart);
                    }
                    if (!GameEnded && W117Chi(Active) >= 2 &&
                        W117Ask("만물의 이치",
                            "기 카운터 2개를 제거해 음모 하나에서 위협 2개를 제거할까요? (기 " +
                            W117Chi(Active) + "개)",
                            "64005", "기 카운터를 제거한다"))
                    {
                        Card second = PickSchemeForThreatRemoval(2);
                        if (second != null && W117RemoveChi(Active, 2, "만물의 이치"))
                        {
                            Say("만물의 이치: 위협 2개를 추가로 제거합니다.");
                            RemoveThreat(second, 2, "만물의 이치", ThreatRemovalSource.HeroThwart);
                        }
                    }
                    break;
                }
                case "64015": // 반항 — 히어로 난입 전용(W117OfferDefiance)
                    Say("반항은 히어로 난입이라 부스트 카드가 공개되려 할 때만 사용할 수 있습니다.");
                    Ui.Sound(SoundKind.Deny);
                    break;
                case "64016": // 사기 저하 — 적이 당신을 공격하고, 그 적을 혼란시킨다
                {
                    Card target = PickEnemy("사기 저하 — 당신을 공격할 적", true, true, true);   // 적이 나를 공격하는 효과라 경호 제한 없음(정면 승부 전례)
                    if (target == null) break;
                    Say("사기 저하: " + Josa.Iga(target.Name) + " 당신을 공격합니다.");
                    if (target == Villain) VillainAttacks("사기 저하");
                    else MinionActivation(target);
                    if (!GameEnded && Enemies.Contains(target))
                    {
                        Say("사기 저하: " + Josa.Eul(target.Name) + " 혼란 상태로 만듭니다.");
                        AddStatus(target, Status.Confused, "혼란");
                    }
                    break;
                }
                case "64023": // 정권 지르기, 역정권 지르기 — 피해 1점씩 두 번
                    W117AttackPings(2, "정권 지르기, 역정권 지르기", "64023");
                    break;
                case "64024": // 파워 맨과 아이언 피스트 — 피해 2 + 캐릭터 하나에게 강인함
                {
                    Card target = PickEnemy("파워 맨과 아이언 피스트 — 피해 2점");
                    if (target != null)
                    {
                        Ui.Animate(AnimKind.HeroStrike, target.Uid, "2");
                        Ui.Pause(220);
                        StrikeAndRetaliate(Identity, target, 2, "파워 맨과 아이언 피스트", false);
                    }
                    if (GameEnded) break;
                    var characters = new List<Card>();
                    foreach (PlayerState p in PlayersInPlayerOrder().Where(p => p != null && !p.Defeated))
                    {
                        if (p.Identity != null) characters.Add(p.Identity);
                        characters.AddRange(p.Play.Where(c => c != null && c.Def != null &&
                                                              c.Def.Kind == CardType.Ally));
                    }
                    // 구간65 P3 — "캐릭터 하나"라 적 캐릭터도 후보에 넣는다.
                    characters.AddRange(Enemies.Where(e => e != null && e.Def != null));
                    if (characters.Count == 0) break;
                    Card pick = characters.Count == 1 ? characters[0]
                        : PickCharacter("파워 맨과 아이언 피스트 — 강인함 상태 카드를 줄 캐릭터", characters);
                    if (pick != null)
                    {
                        Say("파워 맨과 아이언 피스트: " + pick.Name + "에게 강인함 상태 카드를 줍니다.");
                        AddStatus(pick, Status.Tough, "강인함");
                    }
                    break;
                }
                case "64031": // 선 같은 평온 — 무술가 치료, 피해가 없으면 다른 캐릭터도 치료
                {
                    var martialArtists = W117FriendlyCharacters()
                        .Where(c => W117CharacterHasTrait(c, "Martial Artist")).ToList();
                    if (martialArtists.Count == 0)
                    {
                        Say("선 같은 평온: [[무술가]] 캐릭터가 없습니다.");
                        break;
                    }
                    Card first = martialArtists.Count == 1 ? martialArtists[0]
                        : PickCharacter("선 같은 평온 — 치료할 [[무술가]] 캐릭터", martialArtists);
                    if (first == null) break;
                    Heal(first, 1);
                    if (GameEnded || first.Damage > 0) break;
                    var others = W117FriendlyCharacters().Where(c => c != first).ToList();
                    if (others.Count == 0) break;
                    Card second = others.Count == 1 ? others[0]
                        : PickCharacter("선 같은 평온 — 치료할 다른 캐릭터", others);
                    if (second != null) Heal(second, 1);
                    break;
                }
            }
            Ui.Refresh();
        }

        /// <summary>모든 플레이어의 아이덴티티와 동료.</summary>
        public List<Card> W117FriendlyCharacters()
        {
            var list = new List<Card>();
            foreach (PlayerState p in PlayersInPlayerOrder().Where(p => p != null && !p.Defeated))
            {
                if (p.Identity != null) list.Add(p.Identity);
                list.AddRange(p.Play.Where(c => c != null && c.Def != null &&
                                                c.Def.Kind == CardType.Ally));
            }
            return list;
        }

        /// <summary>캐릭터(아이덴티티/동료)가 특성을 가졌는가.</summary>
        public bool W117CharacterHasTrait(Card c, string trait)
        {
            if (c == null || c.Def == null) return false;
            PlayerState owner = ControllerOf(c) ?? c.Owner;
            if (owner != null && c == owner.Identity) return W117IdentityHasTrait(owner, trait);
            return HasTrait(c, trait) ||
                   (c.GrantedTraits != null && c.GrantedTraits.Contains(trait));
        }

        /// <summary>
        /// 다중 타격 공격 — 피해 1점씩 count번, 타격마다 대상을 다시 정할 수 있다.
        /// 아이언 피스트 집중은 공격 전체에 한 번만 묻되, 피해 증가는 각 피해 인스턴스에
        /// 적용된다(RRG Attack: "additional"이 아닌 각 인스턴스가 증가분만큼 늘어난다).
        /// 보복은 공격이 끝난 뒤 공격받은 적마다 한 번씩 적용한다.
        /// </summary>
        public void W117AttackPings(int count, string source, string code)
        {
            var attacked = new List<Card>();
            for (int i = 0; i < count; i++)
            {
                if (GameEnded || Enemies.Count() == 0) break;
                Card target = PickEnemy(source + " — 피해 1점 (" + (i + 1) + "/" + count + ")");
                if (target == null) break;
                // 구간65 E4 — (공격) 이벤트라 공용 공격 경로를 거친다.
                // 은신 숙련(63014) ±3·전투의 흐름(63020) 정확 격파·집중(64008,
                // 이벤트당 한 번만 묻고 타격마다 +1)·그 밖의 공격 보정/반응이
                // 여기서 함께 해결된다. 보복만 공격 전체에 한 번이라 아래에서
                // 공격받은 적마다 한 번씩 따로 지급한다(A3).
                StrikeAndRetaliate(Identity, target, 1, source, true,
                                   suppressRetaliate: true);
                if (!attacked.Contains(target)) attacked.Add(target);
            }
            foreach (Card target in attacked)
            {
                if (GameEnded) return;
                if (!Enemies.Contains(target) || Identity == null) continue;
                if (AttackHasRanged(Identity)) continue;   // 원거리 공격은 보복을 받지 않는다
                int retaliate = RetaliateOf(target);
                if (retaliate > 0)
                {
                    Say(source + ": " + target.Name + "의 보복 " + Josa.Eul(retaliate) + " 받습니다.");
                    DealDamage(Identity, retaliate, false, "보복", sourceCard: target);
                }
            }
            Ui.Refresh();
        }

        /// <summary>플레이 제한 — 형태·난입 전용·팀업·전제 조건.</summary>
        public string W117PlayBlock(Card card)
        {
            if (card == null || card.Def == null) return null;
            switch (card.Def.Code)
            {
                case "64002":
                case "64003":
                case "64004":
                case "64005":
                case "64016":
                case "64023":
                case "64024":
                    if (Form != Form.Hero)
                        return Josa.Eun(card.Name) + " 히어로 행동이라 히어로 형태에서만 플레이할 수 있습니다.";
                    if (card.Def.Code == "64024" && !W117TeamUpInPlay())
                        return "파워 맨과 아이언 피스트: 팀업 — 아이언 피스트와 루크 케이지가 모두 플레이 영역에 있어야 합니다.";
                    return null;
                case "64015":
                    return "반항은 히어로 난입이라 부스트 카드가 공개되려 할 때만 사용할 수 있습니다.";
                case "64025":
                    if (!HasTrait(Identity, "Defender") && !HasTrait(Identity, "Martial Artist"))
                        return "천둥 도장: 전제 조건 — 아이덴티티가 [[디펜더]] 또는 [[무술가]] 특성을 가져야 합니다.";
                    return null;
                default:
                    return null;
            }
        }

        // ══════════════════════════════════════════════ 서포트·업그레이드 활성화

        public void W117Activate(Card card)
        {
            if (card == null || card.Def == null || GameEnded) return;
            PlayerState controller = ControllerOf(card) ?? card.Owner ?? Active;
            using (As(controller))
            {
                switch (card.Def.Code)
                {
                    case "64006": // 레이 쿵 — 소진 + 기 1개 제거 → 드로우
                    {
                        if (card.Exhausted) { Say("레이 쿵은 이미 소진되었습니다."); Ui.Sound(SoundKind.Deny); return; }
                        if (W117Chi(controller) < 1)
                        {
                            Say("레이 쿵: 제거할 기 카운터가 없습니다.");
                            Ui.Sound(SoundKind.Deny);
                            return;
                        }
                        card.Exhausted = true;
                        W117RemoveChi(controller, 1, "레이 쿵");
                        Say("레이 쿵: 카드 1장을 뽑습니다.");
                        DrawToHand(1);
                        break;
                    }
                    case "64007": // 아이언 피스트의 책 — 소진 → 버린 더미 맨 위가 테크닉이면 플레이 영역에
                    {
                        if (Form != Form.Hero) { Say("아이언 피스트의 책: 히어로 행동이라 히어로 형태에서만 사용할 수 있습니다."); Ui.Sound(SoundKind.Deny); return; }
                        if (card.Exhausted) { Say("아이언 피스트의 책은 이미 소진되었습니다."); Ui.Sound(SoundKind.Deny); return; }
                        Card top = Discard.Count > 0 ? Discard[Discard.Count - 1] : null;
                        bool isTechnique = top != null && top.Def != null &&
                                           HasTrait(top, "Technique");
                        if (!isTechnique)
                        {
                            if (top != null)
                                Ui.RevealTaken(new List<Card> { top },
                                    $"아이언 피스트의 책 — 버린 더미 맨 위: {top.Name} ([[테크닉]] 아님)");
                            if (!W117Ask("아이언 피스트의 책",
                                    top == null
                                        ? "버린 더미가 비어 있어 [[테크닉]] 카드가 없습니다. 그래도 소진할까요?"
                                        : $"버린 더미 맨 위 카드 '{top.Name}'은(는) [[테크닉]]이 아닙니다. 그래도 소진할까요?",
                                    "64007", "소진한다"))
                                return;
                            card.Exhausted = true;
                            Say(top == null
                                ? "아이언 피스트의 책: 버린 더미가 비어 있어 효과가 없습니다."
                                : $"아이언 피스트의 책: 버린 더미 맨 위 '{top.Name}'은(는) [[테크닉]]이 아니어 효과가 없습니다.");
                            break;
                        }
                        Ui.RevealTaken(new List<Card> { top },
                            $"아이언 피스트의 책 — 버린 더미 맨 위: {top.Name} ([[테크닉]])");
                        card.Exhausted = true;
                        Discard.Remove(top);
                        ResetCard(top);
                        Say("아이언 피스트의 책: 버린 더미 맨 위의 " + Josa.Eul(top.Name) + " ([[테크닉]]) 플레이 영역에 놓습니다.");
                        W71PutCardIntoPlay(top, "아이언 피스트의 책");
                        break;
                    }
                    case "64009": // 용을 구현하다 — 기 1개를 이 카드로 옮기기
                    {
                        if (Form != Form.Hero) { Say("용을 구현하다: 히어로 행동이라 히어로 형태에서만 사용할 수 있습니다."); Ui.Sound(SoundKind.Deny); return; }
                        if (W117Chi(controller) < 1)
                        {
                            Say("용을 구현하다: 옮길 기 카운터가 없습니다.");
                            Ui.Sound(SoundKind.Deny);
                            return;
                        }
                        W117RemoveChi(controller, 1, "용을 구현하다");
                        card.Counters++;
                        Say("용을 구현하다: 기 카운터 1개를 이 카드로 옮깁니다. (보복 " + card.Counters + ")");
                        break;
                    }
                    case "64010": // 흐름을 느껴라 — 기 1개 제거 → 위협 1 제거
                    {
                        if (Form != Form.Hero) { Say("흐름을 느껴라: 히어로 행동이라 히어로 형태에서만 사용할 수 있습니다."); Ui.Sound(SoundKind.Deny); return; }
                        if (W117Chi(controller) < 1)
                        {
                            Say("흐름을 느껴라: 제거할 기 카운터가 없습니다.");
                            Ui.Sound(SoundKind.Deny);
                            return;
                        }
                        // 혼란 상태의 저지 능력은 혼란 카드 제거로 대체되고 비용(기 1개)은 낸다.
                        if (Identity != null && Identity.Confused)
                        {
                            if (!W117RemoveChi(controller, 1, "흐름을 느껴라")) return;
                            Identity.Status &= ~Status.Confused;
                            Say("흐름을 느껴라: 혼란 상태라 위협을 제거하지 않고 혼란만 제거합니다.");
                            break;
                        }
                        Card scheme = PickSchemeForThreatRemoval(1);
                        if (scheme == null) return;
                        if (!W117RemoveChi(controller, 1, "흐름을 느껴라")) return;
                        Say("흐름을 느껴라: 위협 1개를 제거합니다.");
                        RemoveThreat(scheme, 1, "흐름을 느껴라", ThreatRemovalSource.HeroThwart);
                        break;
                    }
                    case "64011": // 계속 덤벼라 — 기 2개 제거 → 준비
                    {
                        if (Form != Form.Hero) { Say("계속 덤벼라: 히어로 행동이라 히어로 형태에서만 사용할 수 있습니다."); Ui.Sound(SoundKind.Deny); return; }
                        if (Identity == null || !Identity.Exhausted)
                        {
                            Say("계속 덤벼라: 아이언 피스트가 이미 준비 상태입니다.");
                            Ui.Sound(SoundKind.Deny);
                            return;
                        }
                        if (!W117RemoveChi(controller, 2, "계속 덤벼라"))
                        {
                            Ui.Sound(SoundKind.Deny);
                            return;
                        }
                        TryReady(Identity, "카드 효과");   // 구간12 — 11016 등 준비 대체·금지 적용
                        Say("계속 덤벼라: 아이언 피스트를 준비시킵니다.");
                        break;
                    }
                    case "64017": // 야간 간호사 — 소진 + 의료 1개 → 치료 1 + 상태 1장 버리기
                    {
                        if (card.Exhausted || card.Counters <= 0)
                        {
                            Say("야간 간호사: 소진됐거나 의료 카운터가 없습니다.");
                            Ui.Sound(SoundKind.Deny);
                            return;
                        }
                        // 원문은 "a hero"라 히어로 형태 아이덴티티만 고를 수 있다(09019 재판 전례).
                        var heroes = Players.Where(p => p != null && !p.Defeated && p.Identity != null &&
                                                        p.Form == Form.Hero)
                            .Select(p => p.Identity).ToList();
                        if (heroes.Count == 0)
                        {
                            Say("야간 간호사: 치료할 히어로가 없습니다.");
                            Ui.Sound(SoundKind.Deny);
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
                            var prompt = new ChoicePrompt
                            {
                                Title = "야간 간호사",
                                Message = hero.Name + "의 상태 카드 1장을 버립니다. 어느 상태를 버릴까요?",
                                PreviewCode = "64017",
                                Cancelable = false
                            };
                            var kinds = new List<Status>();
                            if ((hero.Status & Status.Stunned) != 0) { prompt.Add("기절"); kinds.Add(Status.Stunned); }
                            if ((hero.Status & Status.Confused) != 0) { prompt.Add("혼란"); kinds.Add(Status.Confused); }
                            if (hero.Tough) { prompt.Add("강인함"); kinds.Add(Status.Tough); }
                            int i = Choose(prompt);
                            if (i >= 0 && i < kinds.Count)
                            {
                                if (kinds[i] == Status.Tough) StripTough(hero);
                                else hero.Status &= ~kinds[i];
                                Say("야간 간호사: 상태 카드 1장을 버립니다.");
                            }
                        }
                        if (card.Counters <= 0) DiscardFromPlay(card, "의료 카운터 소진");
                        break;
                    }
                    case "64025": // 천둥 도장 — 일상 행동: 소진 → 공격 이벤트 최대 2장 덱에 섞기
                    {
                        if (card.Exhausted) { Say("천둥 도장은 이미 소진되었습니다."); Ui.Sound(SoundKind.Deny); return; }
                        // Wave 11 중앙 검수 — "아무 플레이어든 이 능력을 발동할 수 있다":
                        //   발동하는 플레이어가 일상 형태여야 하고, 그 플레이어의 버린 더미에서
                        //   그 플레이어의 덱으로 섞는다(조종자 고정 아님).
                        var triggerers = Players.Where(p => p != null && !p.Defeated &&
                            p.Form == Form.AlterEgo &&
                            p.Discard.Any(c => c != null && c.Def != null &&
                                c.Def.Kind == CardType.Event && HasTrait(c, "Attack"))).ToList();
                        if (triggerers.Count == 0)
                        {
                            Say("천둥 도장: 일상 형태이면서 버린 더미에 [[공격]] 이벤트가 있는 플레이어가 없습니다.");
                            Ui.Sound(SoundKind.Deny);
                            return;
                        }
                        PlayerState triggerer = triggerers[0];
                        if (triggerers.Count > 1)
                        {
                            var prompt = new ChoicePrompt
                            {
                                Title = "천둥 도장",
                                Message = "아무 플레이어든 발동할 수 있습니다. 발동할 플레이어를 고르세요.",
                                PreviewCode = "64025"
                            };
                            foreach (PlayerState p in triggerers) prompt.Add(p.Label, p);
                            int pi = Choose(prompt);
                            if (pi < 0 || pi >= prompt.Options.Count) return;
                            triggerer = (PlayerState)prompt.Options[pi].Tag;
                        }
                        using (As(triggerer))
                        {
                            var attacks = Discard
                                .Where(c => c != null && c.Def != null &&
                                            c.Def.Kind == CardType.Event && HasTrait(c, "Attack"))
                                .ToList();
                            card.Exhausted = true;
                            var chosen = new List<Card>();
                            var pool = attacks.ToList();
                            while (chosen.Count < 2 && pool.Count > 0)
                            {
                                // 구간65 A6 — "최대 2장"이라 1장만 있어도 고르지 않을 수 있다.
                                Card sel = PickCharacter("천둥 도장 — 덱에 섞을 [[공격]] 이벤트 (" +
                                                    (chosen.Count + 1) + "/2)", pool);
                                if (sel == null) break;
                                chosen.Add(sel);
                                pool.Remove(sel);
                            }
                            foreach (Card sel in chosen)
                            {
                                Discard.Remove(sel);
                                ResetCard(sel);
                                sel.Zone = Zone.Deck;
                                Deck.Add(sel);
                            }
                            if (chosen.Count > 0)
                            {
                                Shuffle(Deck);
                                Say("천둥 도장: " + triggerer.Label + "의 [[공격]] 이벤트 " + chosen.Count + "장을 덱에 섞어 넣습니다.");
                            }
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

        public void W117AllyEnter(Card ally)
        {
            if (ally == null || ally.Def == null || GameEnded || IsTextBlanked(ally)) return;
            switch (ally.Def.Code)
            {
                case "64013": // 친절한 행인 — 손패 크기 +1(수치 보정), 강제 난입은 공격 훅
                    Say("친절한 행인: 당신의 히어로는 손패 크기 +1을 얻습니다. 적이 당신을 공격하면 대신 행인을 공격합니다.");
                    break;
                case "64022": // 루크 케이지 — 강인함
                    if (!ally.Tough)
                    {
                        ally.Status |= Status.Tough;
                        Say("루크 케이지: 강인함 상태 카드를 가진 채로 플레이 영역에 들어옵니다.");
                    }
                    break;
            }
            Ui.Refresh();
        }
    }
}
