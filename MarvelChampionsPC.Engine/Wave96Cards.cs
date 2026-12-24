using System;
using System.Collections.Generic;
using System.Linq;

namespace MarvelChampionsPC.Engine
{
    /// <summary>
    /// Wave 9 — 실크 팩(코드 52) 카드별 효과. 공용 상태·훅은 Wave96.cs,
    /// 등록은 Cards/Handlers/Wave96Handlers.cs.
    /// </summary>
    public partial class Game
    {
        // ────────────────────────────────────────── 히어로 이벤트

        /// <summary>52002 비단처럼 매끄럽게 — 같은 조우 세트 카드가 나올 때까지 조우 덱 위를 버리고 그 카드를 끼워 넣는다.</summary>
        public void W96SmoothAsSilk()
        {
            var targets = new List<Card>();
            targets.AddRange(Enemies);
            if (MainScheme != null) targets.Add(MainScheme);
            targets.AddRange(VisibleSideSchemes()); // 구간11 재검수 B: 3B 중복 제외
            targets = targets.Where(c => c != null && c.Def != null &&
                !string.IsNullOrEmpty(c.Def.Set)).ToList();
            if (targets.Count == 0)
            {
                Say("비단처럼 매끄럽게: 플레이 영역에 조우 세트가 있는 적이나 음모가 없습니다.");
                return;
            }
            Card chosen = targets.Count == 1 ? targets[0] : PickCharacter("비단처럼 매끄럽게 — 적이나 음모 선택", targets);
            if (chosen == null) return;
            int guard = EncounterDeck.Count + EncounterDiscard.Count + 1;
            Card found = null;
            while (guard-- > 0)
            {
                Card top = TopEncounter();
                if (top == null) break;
                if (W96SameSet(top, chosen)) { found = top; break; }
                Say($"비단처럼 매끄럽게: '{top.Name}'을(를) 버립니다.");
                ToEncounterDiscard(top);
            }
            if (found == null)
            {
                Say("비단처럼 매끄럽게: 같은 조우 세트인 카드를 찾지 못했습니다.");
                Ui.Refresh();
                return;
            }
            W96TuckUnderIdentity(Active, found, "비단처럼 매끄럽게", true);
        }

        /// <summary>52003 실크 날아차기 — 피해 7, 같은 세트 끼워 넣은 카드를 버리면 +2·압살.</summary>
        public void W96SwingingSilkKick()
        {
            Card target = PickEnemy("실크 날아차기", true, true, true);
            if (target == null) return;
            int amount = 7;
            bool overkill = false;
            var cands = W96TuckedOf(Active).Where(c => W96SameSet(c, target)).ToList();
            if (cands.Count > 0)
            {
                var prompt = new ChoicePrompt
                {
                    Title = "실크 날아차기",
                    Message = $"{target.Name}과 같은 조우 세트인 끼워 넣은 카드를 버려 피해 +2와 압살을 얻을까요?",
                    PreviewCode = "52003",
                    CancelLabel = "버리지 않는다"
                };
                foreach (Card c in cands) { prompt.Add($"'{c.Name}'을(를) 버린다 — 피해 9·압살"); prompt.Options[prompt.Options.Count - 1].CardCode = c.Def != null ? c.Def.Code : null; }
                int idx = Choose(prompt);
                if (idx >= 0 && idx < cands.Count)
                {
                    W96DiscardTucked(Active, cands[idx], true);
                    amount += 2;
                    overkill = true;
                }
            }
            Say($"실크 날아차기: {target.Name}에게 피해 {amount}점" + (overkill ? " (압살)" : ""));
            DealDamage(target, amount, overkill, "실크 날아차기");
        }

        /// <summary>52004 벽 타기 — 음모 위협 2 제거, 같은 세트 끼워 넣은 카드를 버리면 정한 음모 위협 3 제거.</summary>
        public void W96Wallcrawl()
        {
            var schemes = new List<Card>();
            if (MainScheme != null) schemes.Add(MainScheme);
            schemes.AddRange(VisibleSideSchemes()); // 구간11 재검수 B: 3B 중복 제외
            if (schemes.Count == 0)
            {
                Say("벽 타기: 위협을 제거할 음모가 없습니다.");
                return;
            }
            Card first = schemes.Count == 1 ? schemes[0] : PickSchemeList("벽 타기 — 위협 2 제거", schemes);
            if (first == null) return;
            Say($"벽 타기: '{first.Name}'에서 위협 2를 제거합니다.");
            RemoveThreat(first, 2, "벽 타기");
            if (GameEnded) return;

            var schemes2 = new List<Card>();
            if (MainScheme != null) schemes2.Add(MainScheme);
            schemes2.AddRange(VisibleSideSchemes()); // 구간11 재검수 B: 3B 중복 제외
            Card chosen = schemes2.Count == 1 ? schemes2[0]
                : PickSchemeList("벽 타기 — 끼워 넣은 카드와 맞출 음모 선택", schemes2);
            if (chosen == null) return;
            var cands = W96TuckedOf(Active).Where(c => W96SameSet(c, chosen)).ToList();
            if (cands.Count == 0)
            {
                Say($"벽 타기: '{chosen.Name}'과 같은 조우 세트인 끼워 넣은 카드가 없습니다.");
                return;
            }
            var prompt = new ChoicePrompt
            {
                Title = "벽 타기",
                Message = $"'{chosen.Name}'과 같은 조우 세트인 끼워 넣은 카드를 버려 그 음모에서 위협 3을 제거할까요?",
                PreviewCode = "52004",
                CancelLabel = "버리지 않는다"
            };
            foreach (Card c in cands) { prompt.Add($"'{c.Name}'을(를) 버린다 — 위협 3 제거"); prompt.Options[prompt.Options.Count - 1].CardCode = c.Def != null ? c.Def.Code : null; }
            int idx = Choose(prompt);
            if (idx < 0 || idx >= cands.Count) return;
            W96DiscardTucked(Active, cands[idx], true);
            Say($"벽 타기: '{chosen.Name}'에서 위협 3을 제거합니다.");
            RemoveThreat(chosen, 3, "벽 타기");
        }

        /// <summary>52034 재빠른 한마디 — 조종하는 [[웹 워리어]]에게 피해 1 → 최대 적 2명에게 혼란 총 2장.</summary>
        public void W96QuickQuip()
        {
            var chars = new List<Card>();
            if (Identity != null && HasTrait(Identity, "Web-Warrior")) chars.Add(Identity);
            chars.AddRange(Play.Where(c => c.Def != null && c.Def.Kind == CardType.Ally &&
                HasTrait(c, "Web-Warrior")));
            if (chars.Count == 0)
            {
                Say("재빠른 한마디: 조종하는 [[웹 워리어]] 캐릭터가 없습니다.");
                return;
            }
            Card pick = chars.Count == 1 ? chars[0] : PickCharacter("재빠른 한마디 — 피해 1을 받을 캐릭터", chars);
            if (pick == null) return;
            Say($"재빠른 한마디: {pick.Name}에게 피해 1점");
            DealDamage(pick, 1, false, "재빠른 한마디");
            for (int i = 0; i < 2 && !GameEnded; i++)
            {
                var enemies = Enemies.ToList();
                if (enemies.Count == 0) break;
                var prompt = new ChoicePrompt
                {
                    Title = "재빠른 한마디",
                    Message = $"혼란 상태 카드를 놓을 적을 고르세요. (남은 혼란 {2 - i}장)",
                    PreviewCode = "52034",
                    CancelLabel = "그만둔다"
                };
                foreach (Card e in enemies) { prompt.Add($"{e.Name}에게 혼란"); prompt.Options[prompt.Options.Count - 1].CardCode = e.Def != null ? e.Def.Code : null; }
                int idx = Choose(prompt);
                if (idx < 0 || idx >= enemies.Count) break;
                Say($"재빠른 한마디: {enemies[idx].Name}을(를) 혼란 상태로 만듭니다.");
                AddStatus(enemies[idx], Status.Confused, "혼란");
            }
            Ui.Refresh();
        }

        // ────────────────────────────────────────── 활성화 능력

        /// <summary>52005 특종을 잡아라 — 일상 행동: 아이덴티티 소진 → 여기서 위협 2 제거(아무 플레이어).</summary>
        public void W96GetTheScoopActivate(Card scheme)
        {
            if (scheme == null || GameEnded) return;
            if (Form != Form.AlterEgo)
            {
                Say("특종을 잡아라: 일상 형태에서만 발동할 수 있습니다.");
                Ui.Sound(SoundKind.Deny);
                return;
            }
            if (Identity.Exhausted)
            {
                Say("특종을 잡아라: 아이덴티티가 이미 소진되었습니다.");
                Ui.Sound(SoundKind.Deny);
                return;
            }
            Identity.Exhausted = true;
            Say("특종을 잡아라: 아이덴티티를 소진해 위협 2를 제거합니다.");
            RemoveThreat(scheme, 2, "특종을 잡아라");
            Ui.Refresh();
        }

        /// <summary>52005 격파 보상 — 신디 문 플레이어가 조우 덱 위 2장을 보고 1장을 끼워 넣는다.</summary>
        public bool W96PlayerSideSchemeReward(Card scheme, PlayerState credit)
        {
            if (scheme == null || scheme.Def == null || scheme.Def.Code != "52005") return false;
            PlayerState silk = W96SilkPlayer;
            if (silk == null)
            {
                Say("특종을 잡아라: 신디 문 플레이어가 없어 보상 효과가 없습니다.");
                return true;
            }
            var top = new List<Card>();
            for (int i = 0; i < 2; i++)
            {
                Card c = TopEncounter();
                if (c == null) break;
                EncounterDeck.Remove(c);
                top.Add(c);
            }
            if (top.Count == 0)
            {
                Say("특종을 잡아라: 조우 덱이 비어 끼워 넣을 카드가 없습니다.");
                return true;
            }
            Card pick;
            using (As(silk))
            {
                var prompt = new ChoicePrompt
                {
                    Title = "특종을 잡아라",
                    Message = "조우 덱 맨 위 카드 중 아이덴티티 아래에 끼워 넣을 카드를 고르세요.",
                    PreviewCode = "52005",
                    Cancelable = false
                };
                foreach (Card c in top) { prompt.Add($"'{c.Name}'을(를) 끼워 넣는다"); prompt.Options[prompt.Options.Count - 1].CardCode = c.Def != null ? c.Def.Code : null; }
                int idx = Choose(prompt);
                pick = idx >= 0 && idx < top.Count ? top[idx] : top[0];
            }
            foreach (Card c in top)
            {
                if (c == pick) continue;
                c.Zone = Zone.EncounterDeck;
                EncounterDeck.Insert(0, c);
            }
            W96TuckUnderIdentity(silk, pick, "특종을 잡아라", true);
            return true;
        }

        /// <summary>52006 앨버트 문 — 일상 행동: 소진해 맨 위 카드 끼워 넣기 / 끼워 넣은 카드마다 치료.</summary>
        public void W96AlbertMoonActivate(Card card)
        {
            if (card == null || card.Exhausted || GameEnded) return;
            if (Form != Form.AlterEgo)
            {
                Say("앨버트 문: 일상 형태에서만 발동할 수 있습니다.");
                Ui.Sound(SoundKind.Deny);
                return;
            }
            PlayerState silk = W96SilkPlayer ?? Active;
            int tucked = W96TuckedCount(silk);
            var prompt = new ChoicePrompt
            {
                Title = "앨버트 문",
                Message = "앨버트 문을 소진해 능력을 고르세요.",
                PreviewCode = "52006",
                CancelLabel = "취소"
            };
            prompt.Add("조우 덱 맨 위 카드를 신디 문 아래에 끼워 넣는다");
            prompt.Add($"신디 문 피해 {tucked} 치료 (끼워 넣은 카드 {tucked}장)");
            int idx = Choose(prompt);
            if (idx < 0 || idx > 1) return;
            card.Exhausted = true;
            if (idx == 0)
            {
                Card top = TopEncounter();
                if (top == null)
                {
                    Say("앨버트 문: 조우 덱이 비어 끼워 넣을 카드가 없습니다.");
                    return;
                }
                EncounterDeck.Remove(top);
                W96TuckUnderIdentity(silk, top, "앨버트 문", true);
            }
            else
            {
                Say($"앨버트 문: 신디 문 피해 {tucked} 치료");
                if (tucked > 0 && silk.Identity != null) Heal(silk.Identity, tucked);
                Ui.Refresh();
            }
        }

        /// <summary>52007 J. 조나 제임슨 — 일상: 특종 탐색 / 행동: 부가 음모 위협 2 제거.</summary>
        public void W96JamesonActivate(Card card)
        {
            if (card == null || card.Exhausted || GameEnded) return;
            bool canSearch = Form == Form.AlterEgo;
            bool canThwart = VisibleSideSchemes().Count > 0; // 구간11 재검수 B: 3B 제외
            if (!canSearch && !canThwart)
            {
                Say("J. 조나 제임슨: 지금 발동할 수 있는 능력이 없습니다.");
                Ui.Sound(SoundKind.Deny);
                return;
            }
            var prompt = new ChoicePrompt
            {
                Title = "J. 조나 제임슨",
                Message = "J. 조나 제임슨을 소진해 능력을 고르세요.",
                PreviewCode = "52007",
                CancelLabel = "취소"
            };
            var options = new List<string>();
            if (canSearch) { prompt.Add("덱·버린 더미에서 특종을 잡아라를 찾아 플레이 영역에 놓는다"); options.Add("search"); }
            if (canThwart) { prompt.Add("부가 음모 하나에서 위협 2를 제거한다"); options.Add("thwart"); }
            int idx = Choose(prompt);
            if (idx < 0 || idx >= options.Count) return;
            card.Exhausted = true;
            if (options[idx] == "search")
            {
                Card scoop = Deck.FirstOrDefault(c => c.Def != null && c.Def.Code == "52005")
                    ?? Discard.FirstOrDefault(c => c.Def != null && c.Def.Code == "52005");
                if (scoop == null)
                {
                    Say("J. 조나 제임슨: 특종을 잡아라를 찾지 못했습니다.");
                    Shuffle(Deck);
                    return;
                }
                bool fromDeck = Deck.Contains(scoop);
                Deck.Remove(scoop);
                Discard.Remove(scoop);
                if (fromDeck) Shuffle(Deck);
                Say("J. 조나 제임슨: 특종을 잡아라를 찾아 플레이 영역에 놓습니다.");
                W71PlayPlayerSideScheme(scoop);
            }
            else
            {
                var sideSchemes = VisibleSideSchemes();
                Card scheme = sideSchemes.Count == 1 ? sideSchemes[0]
                    : PickSchemeList("J. 조나 제임슨 — 위협 2 제거", sideSchemes);
                if (scheme == null) return;
                Say($"J. 조나 제임슨: '{scheme.Name}'에서 위협 2를 제거합니다.");
                RemoveThreat(scheme, 2, "J. 조나 제임슨");
            }
            Ui.Refresh();
        }

        /// <summary>52009 유기 거미줄 — 히어로 행동: 소진+끼워 넣은 카드 버리기 → 실크 준비·라운드 끝까지 [[비행]].</summary>
        public void W96OrganicWebbingActivate(Card card)
        {
            if (card == null || card.Exhausted || GameEnded) return;
            if (Form != Form.Hero)
            {
                Say("유기 거미줄: 히어로 형태에서만 발동할 수 있습니다.");
                Ui.Sound(SoundKind.Deny);
                return;
            }
            if (W96TuckedCount(Active) == 0)
            {
                Say("유기 거미줄: 버릴 끼워 넣은 카드가 없습니다.");
                Ui.Sound(SoundKind.Deny);
                return;
            }
            Card pick = W96PickTucked(Active, "유기 거미줄",
                "유기 거미줄을 소진하고 끼워 넣은 카드 1장을 버려 실크를 준비시킵니다. 버릴 카드를 고르세요.");
            if (pick == null) return;
            card.Exhausted = true;
            W96DiscardTucked(Active, pick, true);
            TryReady(Identity, "카드 효과");   // 구간12 — 11016 등 준비 대체·금지 적용
            W96AerialRound[Active] = Round;
            Say("유기 거미줄: 실크를 준비시키고 라운드 끝까지 [[비행]] 특성을 얻습니다.");
            Ui.Refresh();
        }

        /// <summary>52017 닥터 싱클레어 — 일상 행동: 소진+[mental] 1개 → REC만큼 치료, 상태 카드 1장 버릴 수 있음.</summary>
        public void W96SinclairActivate(Card card)
        {
            if (card == null || card.Exhausted || GameEnded) return;
            if (Form != Form.AlterEgo)
            {
                Say("닥터 싱클레어: 일상 형태에서만 발동할 수 있습니다.");
                Ui.Sound(SoundKind.Deny);
                return;
            }
            if (!W96CanSpendResource("mental"))
            {
                Say("닥터 싱클레어: [mental] 자원이 없습니다.");
                Ui.Sound(SoundKind.Deny);
                return;
            }
            card.Exhausted = true;
            if (!W96SpendResource("mental", "닥터 싱클레어",
                    "[mental] 자원 1개를 소비해 일상 형태를 회복 수치만큼 치료합니다.", card.Def))
                return;
            int rec = Active.AlterDef != null ? Active.AlterDef.Rec : 0;
            Say($"닥터 싱클레어: 일상 형태 피해 {rec} 치료");
            if (rec > 0) Heal(Identity, rec);
            var statuses = new List<Status>();
            if ((Identity.Status & Status.Stunned) != 0) statuses.Add(Status.Stunned);
            if ((Identity.Status & Status.Confused) != 0) statuses.Add(Status.Confused);
            if ((Identity.Status & Status.Tough) != 0) statuses.Add(Status.Tough);
            if (statuses.Count > 0 && !GameEnded)
            {
                var prompt = new ChoicePrompt
                {
                    Title = "닥터 싱클레어",
                    Message = "아이덴티티 상태 카드 1장을 버릴 수 있습니다.",
                    PreviewCode = "52017",
                    CancelLabel = "버리지 않는다"
                };
                foreach (Status s in statuses)
                    prompt.Add(s == Status.Stunned ? "기절 버리기" : s == Status.Confused ? "혼란 버리기" : "강인함 버리기");
                int idx = Choose(prompt);
                if (idx >= 0 && idx < statuses.Count)
                {
                    Identity.Status &= ~statuses[idx];
                    Say("닥터 싱클레어: 상태 카드 1장을 버립니다.");
                }
            }
            Ui.Refresh();
        }

        /// <summary>52020 기절 총 — 히어로 행동: 소진+충전 1개=하수인 기절 / 2개=빌런 기절.</summary>
        public void W96StunGunActivate(Card card)
        {
            if (card == null || card.Exhausted || GameEnded) return;
            if (Form != Form.Hero)
            {
                Say("기절 총: 히어로 형태에서만 발동할 수 있습니다.");
                Ui.Sound(SoundKind.Deny);
                return;
            }
            bool canMinion = card.Counters >= 1 && Minions.Count > 0;
            bool canVillain = card.Counters >= 2 && Villain != null;
            if (!canMinion && !canVillain)
            {
                Say("기절 총: 충전 카운터나 대상이 부족합니다.");
                Ui.Sound(SoundKind.Deny);
                return;
            }
            var prompt = new ChoicePrompt
            {
                Title = "기절 총",
                Message = $"기절 총를 소진하고 충전 카운터를 제거합니다. (충전 {card.Counters}개)",
                PreviewCode = "52020",
                CancelLabel = "취소"
            };
            var options = new List<string>();
            if (canMinion) { prompt.Add("충전 1개 제거 — 하수인 하나 기절"); options.Add("minion"); }
            if (canVillain) { prompt.Add("충전 2개 제거 — 빌런 기절"); options.Add("villain"); }
            int idx = Choose(prompt);
            if (idx < 0 || idx >= options.Count) return;
            card.Exhausted = true;
            if (options[idx] == "minion")
            {
                Card target = Minions.Count == 1 ? Minions[0]
                    : PickCharacter("기절 총 — 기절시킬 하수인", Minions.ToList());
                if (target == null) return;
                card.Counters -= 1;
                Say($"기절 총: {target.Name}을(를) 기절 상태로 만듭니다. (충전 {card.Counters}개)");
                AddStatus(target, Status.Stunned, "기절");
            }
            else
            {
                card.Counters -= 2;
                Say($"기절 총: 빌런을 기절 상태로 만듭니다. (충전 {card.Counters}개)");
                AddStatus(Villain, Status.Stunned, "기절");
            }
            if (card.Counters <= 0) DiscardFromPlay(card, "충전 카운터 소진");
            Ui.Refresh();
        }

        // ────────────────────────────────────────── 동료 등장

        /// <summary>52021 마담 웹 — 등장 뒤 조종하는 [[웹 워리어]] 카드 수만큼 조우 덱 위를 보고 1장 버릴 수 있음.</summary>
        public void W96MadameWebEnter(Card ally)
        {
            if (ally == null || GameEnded || IsTextBlanked(ally)) return;
            PlayerState controller = ControllerOf(ally) ?? Active;
            int x = controller.Play.Count(c => c.Def != null && HasTrait(c, "Web-Warrior"));
            if (controller.Identity != null && HasTrait(controller.Identity, "Web-Warrior")) x++;
            if (x <= 0) return;
            var top = new List<Card>();
            for (int i = 0; i < x; i++)
            {
                Card c = TopEncounter();
                if (c == null) break;
                EncounterDeck.Remove(c);
                top.Add(c);
            }
            if (top.Count == 0) return;
            using (As(controller))
            {
                var prompt = new ChoicePrompt
                {
                    Title = "마담 웹",
                    Message = $"조우 덱 맨 위 {top.Count}장을 봅니다. 그중 1장을 버릴 수 있습니다.",
                    PreviewCode = "52021",
                    CancelLabel = "버리지 않는다"
                };
                foreach (Card c in top) { prompt.Add($"'{c.Name}'을(를) 버린다"); prompt.Options[prompt.Options.Count - 1].CardCode = c.Def != null ? c.Def.Code : null; }
                int idx = Choose(prompt);
                if (idx >= 0 && idx < top.Count)
                {
                    Card drop = top[idx];
                    top.RemoveAt(idx);
                    Say($"마담 웹: '{drop.Name}'을(를) 버립니다.");
                    ToEncounterDiscard(drop);
                }
                // 나머지는 원하는 순서로 되돌린다 — 맨 위에 놓을 카드부터 고른다.
                var ordered = new List<Card>();
                while (top.Count > 1)
                {
                    var order = new ChoicePrompt
                    {
                        Title = "마담 웹",
                        Message = "조우 덱 맨 위에 놓을 카드를 고르세요.",
                        PreviewCode = "52021",
                        CancelLabel = "지금 순서대로 둔다"
                    };
                    foreach (Card c in top) { order.Add($"'{c.Name}'을(를) 맨 위에"); order.Options[order.Options.Count - 1].CardCode = c.Def != null ? c.Def.Code : null; }
                    int oi = Choose(order);
                    if (oi < 0 || oi >= top.Count) break;
                    ordered.Add(top[oi]);
                    top.RemoveAt(oi);
                }
                ordered.AddRange(top);
                for (int i = ordered.Count - 1; i >= 0; i--)
                {
                    ordered[i].Zone = Zone.EncounterDeck;
                    EncounterDeck.Insert(0, ordered[i]);
                }
                Say("마담 웹: 본 카드를 원하는 순서로 조우 덱 위에 되돌립니다.");
            }
            Ui.Refresh();
        }

        // ────────────────────────────────────────── 네메시스·모듈러

        /// <summary>52029 몰룬 격파 — 각 아이덴티티 아래 끼워진 52031을 모두 버린다.</summary>
        public void W96MorlunDefeated(Card minion)
        {
            foreach (PlayerState p in Players)
            {
                foreach (Card c in W96TuckedOf(p)
                    .Where(x => x.Def != null && x.Def.Code == "52031").ToList())
                {
                    Say($"몰룬: {p.IdentityName} 아래 끼워진 '{c.Name}'을(를) 버립니다.");
                    W96DiscardTucked(p, c, false);
                }
            }
        }

        /// <summary>52030 위대한 사냥 — 공개될 때 끼워 넣은 카드 1장마다 위협 1 추가.</summary>
        public void W96GreatHuntEnter(Card scheme, bool isRevealed)
        {
            if (scheme == null || !isRevealed || IsTextBlanked(scheme)) return;
            int n = W96TotalTucked;
            if (n <= 0) return;
            scheme.Threat += n;
            Say($"위대한 사냥: 끼워 넣은 카드 {n}장만큼 위협 {n}을 추가합니다. (위협 {scheme.Threat})");
            Ui.Refresh();
        }

        /// <summary>52036 무적으로 성장 — 공개될 때 성장 카운터 1개마다 위협 1 추가.</summary>
        public void W96GrowInvulnerableEnter(Card scheme, bool isRevealed)
        {
            if (scheme == null || !isRevealed || IsTextBlanked(scheme)) return;
            Card atlas = W96AtlasInPlay;
            int n = atlas != null ? atlas.Counters : 0;
            if (n > 0)
            {
                scheme.Threat += n;
                Say($"무적으로 성장: 성장 카운터 {n}개만큼 위협 {n}을 추가합니다. (위협 {scheme.Threat})");
            }
            W96CheckGrowInvulnerable();
            Ui.Refresh();
        }

        /// <summary>52031 거미 신부를 사냥하다 — 4장이면 1장 무작위 버리고 이 카드를 끼워 넣는다(쇄도는 데이터).</summary>
        public void W96HuntingSpiderBride(Card treachery)
        {
            if (treachery == null || GameEnded) return;
            PlayerState p = Active;
            List<Card> list = W96TuckedOf(p);
            if (list.Count >= 4)
            {
                Card drop = list[Rng.Next(list.Count)];
                Say($"거미 신부를 사냥하다: 끼워 넣은 카드가 4장이라 '{drop.Name}'을(를) 무작위로 버립니다.");
                W96DiscardTucked(p, drop, false);
            }
            // 조우 카드 효과로 끼워지므로 의무(52028) 우회 대상이 아니다.
            W96TuckUnderIdentity(p, treachery, "거미 신부를 사냥하다", false);
        }

        /// <summary>52037 강하게 성장하다 — 아틀라스를 찾아 공개/교전, 당신을 상대로 활성화, 없으면 쇄도.</summary>
        public void W96GrowingStrongTreachery(Card treachery)
        {
            if (treachery == null || GameEnded) return;
            Card atlas = W96AtlasInPlay;
            if (atlas == null)
            {
                atlas = EncounterDeck.FirstOrDefault(c => c.Def != null && c.Def.Code == "52035")
                    ?? EncounterDiscard.FirstOrDefault(c => c.Def != null && c.Def.Code == "52035");
                if (atlas != null)
                {
                    EncounterDeck.Remove(atlas);
                    EncounterDiscard.Remove(atlas);
                    Say("강하게 성장하다: 아틀라스를 찾아 공개합니다.");
                    PutMinion(atlas, true);
                    atlas = W96AtlasInPlay;
                }
            }
            else
            {
                atlas.EngagedWith = Active;
                Say($"강하게 성장하다: 아틀라스가 {Active.Label}와 교전합니다.");
            }
            if (atlas == null || !Minions.Contains(atlas))
            {
                Say("강하게 성장하다: 활성화한 적이 없어 쇄도를 얻습니다.");
                Surge("강하게 성장하다");
                return;
            }
            atlas.EngagedWith = Active;
            bool wasExhausted = atlas.Exhausted;
            atlas.Exhausted = false;
            MinionActivation(atlas);
            atlas.Exhausted = true;
            if (wasExhausted) Say("강하게 성장하다: 소진 상태였던 아틀라스도 활성화합니다.");
            Ui.Refresh();
        }

        /// <summary>52037 ★부스트 — 활성화한 적에게 강인함.</summary>
        public void W96GrowingStrongBoost(Card boost)
        {
            Card enemy = BoostActivatingEnemy ?? Villain;
            if (enemy == null || GameEnded) return;
            Say($"강하게 성장하다 ★부스트: {enemy.Name}에게 강인함을 줍니다.");
            AddStatus(enemy, Status.Tough, "강인함");
        }

        /// <summary>52038 거인 같은 몸집 — 성장 카운터 수만큼 간접 피해, 3 미만이면 쇄도.</summary>
        public void W96TitanicProportionsTreachery(Card treachery)
        {
            if (treachery == null || GameEnded) return;
            Card atlas = W96AtlasInPlay;
            int x = atlas != null ? atlas.Counters : 0;
            if (x > 0)
            {
                Say($"거인 같은 몸집: 플레이어 그룹이 간접 피해 {x}점을 받습니다.");
                AssignDamage(x, "거인 같은 몸집");
            }
            else Say("거인 같은 몸집: 성장 카운터가 없어 간접 피해가 없습니다.");
            if (x < 3 && !GameEnded)
            {
                Say("거인 같은 몸집: 성장 카운터가 3개 미만이라 쇄도를 얻습니다.");
                Surge("거인 같은 몸집");
            }
        }

        /// <summary>52038 ★부스트 — 아틀라스가 플레이 영역이면 성장 카운터 1개.</summary>
        public void W96TitanicProportionsBoost(Card boost)
        {
            Card atlas = W96AtlasInPlay;
            if (atlas == null || GameEnded) return;
            W96PlaceGrowth(atlas, 1, "거인 같은 몸집 ★부스트");
        }
    }
}
