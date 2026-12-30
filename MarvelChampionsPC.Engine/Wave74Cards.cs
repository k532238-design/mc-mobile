using System;
using System.Collections.Generic;
using System.Linq;

namespace MarvelChampionsPC.Engine
{
    /// <summary>
    /// v3.16.3 (Wave 7-4) — X-23 · 데드풀 · Pool 성향 · 드레드풀 카드별 효과.
    /// 공용 상태·수치·반응 훅은 Wave74.cs, 등록은 Cards/Handlers/Wave74Handlers.cs.
    /// </summary>
    public sealed partial class Game
    {
        // ══════════════════════════════════════════════ 공용 도우미

        /// <summary>내 덱에서 조건에 맞는 카드 1장을 찾아 손에 넣는다(섞는다).</summary>
        public Card W74SearchDeckToHand(string title, Func<Card, bool> predicate)
        {
            var cands = Deck.Where(c => c != null && c.Def != null && predicate(c)).ToList();
            Shuffle(Deck);
            if (cands.Count == 0)
            {
                Say($"{title}: 덱에 조건에 맞는 카드가 없습니다.");
                return null;
            }
            Card found = cands.Count == 1 ? cands[0] : PickCharacter(title + " — 가져올 카드", cands, true);
            if (found == null) found = cands[0];
            Deck.Remove(found);
            ResetCard(found);
            found.Zone = Zone.Hand;
            EnterHand(Active, found);
            Say($"{title}: 덱에서 {Josa.QEul(found.Name)} 찾아 손에 넣습니다.");
            Ui.Refresh();
            return found;
        }

        /// <summary>손에서 카드 1장을 고르게 한다(없으면 null).</summary>
        public Card W74PickHandCard(string title, string message)
        {
            if (Hand.Count == 0) return null;
            var p = new ChoicePrompt
            {
                Title = title,
                Message = message,
                Mode = ChoiceMode.TargetHand,
                CancelLabel = "취소"
            };
            foreach (Card c in Hand) p.Add(c.Name, c);
            int i = Choose(p);
            if (i < 0 || i >= p.Options.Count) return null;
            return p.Options[i].Tag as Card;
        }

        /// <summary>덱 맨 위 카드를 버리고 그 카드를 돌려준다(자원 수를 세는 카드들이 쓴다).</summary>
        public Card W74DiscardTopOfDeck(string source)
        {
            if (Deck.Count == 0) RefillPlayerDeckIfEmpty();
            if (Deck.Count == 0) return null;
            Card top = TopDiscardCandidate();   // 봇 검수(별건) — 공용 덱 위 버리기(거울의 미로·재순환·반응)
            if (top == null) return null;
            Say($"{source}: 덱 맨 위 {Josa.QEul(top.Name)} 버립니다.");
            return top;
        }

        private int W74PrintedResources(Card c)
        {
            return c == null || c.Def == null ? 0 : (c.Def.Res == null ? 0 : c.Def.Res.Count);
        }

        // ══════════════════════════════════════════════ X-23 — 아이덴티티 · 업그레이드

        /// <summary>43001b 로라 키니 — 버린 더미의 허니 배저/자매의 유대를 덱에 섞고 1장 뽑기(라운드당 1회).</summary>
        public bool W74LauraAction()
        {
            if (Form != Form.AlterEgo) { Say("이 행동은 일상 형태에서만 쓸 수 있습니다."); Ui.Sound(SoundKind.Deny); return false; }
            if (W74LauraUsedThisRound) { Say("이번 라운드에는 이미 사용했습니다."); Ui.Sound(SoundKind.Deny); return true; }
            var cands = Discard.Where(c => c.Def != null && (c.Def.Code == "43003" || c.Def.Code == "43007")).ToList();
            if (cands.Count == 0) { Say("버린 더미에 허니 배저나 자매의 유대가 없습니다."); Ui.Sound(SoundKind.Deny); return true; }
            Card pick = cands.Count == 1 ? cands[0] : PickCharacter("슁크! — 덱에 섞을 카드", cands);
            if (pick == null) return true;
            Discard.Remove(pick);
            ResetCard(pick);
            pick.Zone = Zone.Deck;
            Deck.Add(pick);
            Shuffle(Deck);
            W74LauraUsedThisRound = true;
            Say($"슁크!: {Josa.QEul(pick.Name)} 덱에 섞고 카드 1장을 뽑습니다.");
            DrawToHand(1);
            Ui.Refresh();
            return true;
        }

        public bool W74LauraUsedThisRound { get; set; }

        /// <summary>43002 X-23의 발톱 — 소진 + 피해 2 → 라운드가 끝날 때까지 공격 +2.</summary>
        public void W74ClawsAction(Card card)
        {
            if (card == null || card.Exhausted) { Ui.Sound(SoundKind.Deny); return; }
            if (!RequirePlayerPhase()) return;
            if (Form != Form.Hero) { Say("발톱은 히어로 형태에서만 쓸 수 있습니다."); Ui.Sound(SoundKind.Deny); return; }
            card.Exhausted = true;
            // 피해 2는 비용 — 강인함이 막아도 지불한 것으로 인정한다(2026-12-15 결정).
            DealDamage(Identity, 2, false, "X-23의 발톱");
            if (GameEnded) { Ui.Refresh(); return; }
            W74AtkBonusRound += 2;
            Say($"X-23의 발톱: 피해 2점을 받고 라운드가 끝날 때까지 공격 +2 (이번 라운드 누적 +{W74AtkBonusRound})");
            Ui.Refresh();
        }

        /// <summary>43005 발톱의 달인 — 라운드당 1장, +2 공격(허니 배저가 있으면 압살).</summary>
        public void W74ClawMastery()
        {
            if (W74ClawMasteryUsedThisRound) { Say("발톱의 달인은 라운드당 1장만 플레이할 수 있습니다."); Ui.Sound(SoundKind.Deny); return; }
            W74ClawMasteryUsedThisRound = true;
            W74AtkBonusRound += 2;
            // 웨이브7 검수(43) — 압살은 "허니 배저가 플레이에 있는 동안"이라 공격 시점에 다시 본다.
            W74BasicAttackOverkill = true;
            Say("발톱의 달인: 라운드가 끝날 때까지 X-23은 공격 +2" +
                (W74HoneyBadger != null ? " (허니 배저가 있어 공격이 압살을 얻습니다)" : ""));
            Ui.Refresh();
        }

        /// <summary>43006 재생 장수 — 아이덴티티와 허니 배저에게서 피해 합계 4점 치료.</summary>
        public void W74RegenerativeLongevity()
        {
            // 웨이브7 검수(43) — 합계 4점의 분배는 플레이어가 고른다(자동으로 허니 배저부터 채우지 않는다).
            Card badger = W74HoneyBadger;
            int idRoom = Identity != null ? Math.Min(4, Identity.Damage) : 0;
            int badRoom = badger != null ? Math.Min(4, badger.Damage) : 0;
            if (idRoom + badRoom <= 0) { Say("재생 장수: 치료할 피해가 없습니다."); Ui.Refresh(); return; }
            // 구간41 A1 — 합계 4 이하의 모든 분배를 제시한다(적게 치료하는 선택 포함).
            var opts = new List<(int Id, int Bad)>();
            for (int idHeal = 0; idHeal <= Math.Min(4, idRoom); idHeal++)
                for (int badHeal = 0; badHeal <= Math.Min(4 - idHeal, badRoom); badHeal++)
                    if (idHeal + badHeal > 0) opts.Add((idHeal, badHeal));
            opts = opts.OrderByDescending(o => o.Id + o.Bad).ThenByDescending(o => o.Id).ToList();
            int pickId = opts[0].Id, pickBad = opts[0].Bad;
            if (opts.Count > 1)
            {
                var p = new ChoicePrompt { Title = "재생 장수", Message = "치료 4점을 어떻게 나눌까요?", PreviewCode = "43006", CancelLabel = null };
                foreach (var o in opts)
                    p.Add($"아이덴티티 {o.Id}점 · 허니 배저 {o.Bad}점");
                int i = Choose(p);
                if (i >= 0 && i < opts.Count) { pickId = opts[i].Id; pickBad = opts[i].Bad; }
            }
            if (pickBad > 0 && badger != null) { Heal(badger, pickBad); Say($"재생 장수: 허니 배저의 피해 {pickBad}점 치료"); }
            if (pickId > 0 && Identity != null) { Heal(Identity, pickId); Say($"재생 장수: 아이덴티티의 피해 {pickId}점 치료"); }
            Ui.Refresh();
        }

        /// <summary>43008 자매단 — 소진 + 손에서 X-23 카드 1장 버리기 → 허니 배저를 덱·버린 더미에서 손에.</summary>
        public void W74Sisterhood(Card card)
        {
            if (card == null || card.Exhausted) { Ui.Sound(SoundKind.Deny); return; }
            if (!RequirePlayerPhase()) return;
            var x23Cards = Hand.Where(c => c.Def != null && c.Def.Set == "x23").ToList();
            if (x23Cards.Count == 0) { Say("자매단: 손에 X-23 카드가 없습니다."); Ui.Sound(SoundKind.Deny); return; }
            Card discard = x23Cards.Count == 1 ? x23Cards[0] : PickCharacter("자매단 — 버릴 X-23 카드", x23Cards);
            if (discard == null) return;
            card.Exhausted = true;
            DiscardFromHand(discard);
            var cands = Deck.Concat(Discard).Where(c => c.Def != null && c.Def.Code == "43003").ToList();
            if (cands.Count == 0) { Say("자매단: 허니 배저를 찾지 못했습니다. (섞습니다.)"); Shuffle(Deck); Ui.Refresh(); return; }
            Card found = cands[0];
            Deck.Remove(found);
            Discard.Remove(found);
            ResetCard(found);
            found.Zone = Zone.Hand;
            EnterHand(Active, found);
            Shuffle(Deck);
            Say("자매단: 허니 배저를 찾아 손에 넣습니다. (덱을 섞습니다.)");
            Ui.Refresh();
        }

        /// <summary>43004 동물적 본능 — 기본 저지 난입: 이번 저지에 저지 +X (X = 공격).</summary>
        public int W74OfferAnimalInstinct(int thw)
        {
            if (GameEnded || Form != Form.Hero || !IsX23Hero) return thw;
            Card ev = HandLikeCards().FirstOrDefault(c => c.Def != null && c.Def.Code == "43004");
            if (ev == null) return thw;
            int bonus = HeroAtk;
            var p = new ChoicePrompt
            {
                Title = "동물적 본능",
                Message = $"이번 기본 저지에 저지 +{bonus}를 더할까요?",
                PreviewCode = "43004",
                Mode = ChoiceMode.Interrupt,
                CancelLabel = "넘어간다"
            };
            p.Add($"사용한다 — 저지 +{bonus}");
            if (Choose(p) != 0) return thw;
            if (!MtsPayAndDiscard(ev, "동물적 본능")) return thw;
            W74AfterX23CardPlayed(ev);   // 웨이브7 검수(43) — 통증 내성
            Say($"동물적 본능: 이번 저지에 저지 +{bonus}");
            Ui.Refresh();
            return thw + bonus;
        }

        /// <summary>43007 자매의 유대 — 허니 배저가 공격·저지할 때 X-23의 같은 능력치를 더한다.</summary>
        public int W74OfferSisterlyBond(Card ally, string kind, int value)
        {
            if (GameEnded || ally == null || ally.Def == null || ally.Def.Code != "43003") return value;
            // 웨이브7 검수(43) — 제한 문구가 없어 다른 플레이어 손패에서도 쓸 수 있다.
            // 웨이브7 확인 필요 8 — X-23이 일상 형태여도 제한이 없어 사용 가능하고,
            //   더하는 수치는 히어로 면 능력치(HeroAtk/HeroThw는 형태와 무관하게 히어로 면 기준)다.
            //   단, 히어로 난입이라 카드를 내는 플레이어는 히어로 형태여야 한다(아래 owner 조건).
            PlayerState x23 = Players.FirstOrDefault(q => q != null && !q.Defeated && q.HeroDef != null && q.HeroDef.Code == "43001a");
            if (x23 == null) return value;
            PlayerState owner = null; Card ev = null;
            foreach (PlayerState q in PlayersInPlayerOrder().Where(q => q != null && !q.Defeated && q.Form == Form.Hero))
            {
                ev = HandLikeCards(q).FirstOrDefault(c => c.Def != null && c.Def.Code == "43007");
                if (ev != null) { owner = q; break; }
            }
            if (ev == null) return value;
            int bonus;
            using (As(x23)) bonus = kind == "공격" ? HeroAtk : HeroThw;
            var p = new ChoicePrompt
            {
                Title = "자매의 유대",
                Message = $"허니 배저의 이번 {kind}에 +{bonus}를 더할까요?",
                PreviewCode = "43007",
                Mode = ChoiceMode.Interrupt,
                CancelLabel = "넘어간다"
            };
            p.Add($"사용한다 — {kind} +{bonus}");
            if (Choose(p) != 0) return value;
            bool paidBond;
            using (As(owner)) paidBond = MtsPayAndDiscard(ev, "자매의 유대");
            if (!paidBond) return value;
            using (As(owner)) W74AfterX23CardPlayed(ev);   // 웨이브7 검수(43) — 통증 내성
            Say($"자매의 유대: 허니 배저의 이번 {kind} +{bonus}");
            Ui.Refresh();
            return value + bonus;
        }

        /// <summary>43012 찔린 상처 — 이번 턴 X-23·허니 배저가 공격한 적에게 장착.</summary>
        public Card W74PickPunctureTarget()
        {
            var cands = Enemies.Where(e => e.Def != null && W74AttackedThisTurn(e) && !e.Attachments.Any(a => a.Def != null && a.Def.Code == "43012")).ToList();
            if (cands.Count == 0)
            {
                Say("찔린 상처: 이번 턴에 X-23이나 허니 배저가 공격한 적이 없습니다.");
                return null;
            }
            return cands.Count == 1 ? cands[0] : PickCharacter("찔린 상처 — 장착할 적", cands);   // 웨이브7 검수(43) — 공격한 적 중에서만
        }

        /// <summary>43013 붐붐 — 소진 → 붐 카운터 1. 버릴 수 있다 → 카운터당 각 적에게 피해 1.</summary>
        public void W74BoomBoomAction(Card ally)
        {
            if (ally == null || ally.Exhausted) { Ui.Sound(SoundKind.Deny); return; }
            // 봇 검수 — 음모 아래 끼워진 붐붐 등 플레이 영역 밖에서는 행동할 수 없다.
            if (!AllPlay.Contains(ally)) { Ui.Sound(SoundKind.Deny); return; }
            if (!RequirePlayerPhase()) return;
            ally.Exhausted = true;
            ally.Counters += 1;
            Say($"붐붐: 붐 카운터 {ally.Counters}개");
            if (ally.Counters <= 0) { Ui.Refresh(); return; }
            var p = new ChoicePrompt
            {
                Title = "붐붐",
                Message = $"붐붐을 버리고 붐 카운터 {ally.Counters}개만큼 각 적에게 피해를 줄까요?",
                PreviewCode = "43013",
                CancelLabel = "그대로 둔다"
            };
            p.Add("버린다 — 각 적에게 피해");
            if (Choose(p) != 0) { Ui.Refresh(); return; }
            int n = ally.Counters;
            var targets = Enemies.ToList();
            PlayerState boomOwner = ControllerOf(ally) ?? Active;
            // 대기 3번 — 붐붐 자기 버리기도 이탈이라 초인 유괴가 먼저 끼워 넣는다(폭발 피해는 그대로).
            if (!AllyLeavesPlay(ally, "버린 더미"))
            {
                foreach (Card a in ally.Attachments.ToList()) { ally.Attachments.Remove(a); a.Host = null; DiscardFromPlay(a); }
                RemoveCardFromAllZones(ally);   // 봇 검수 — 옛 구역 잔재 제거
                ally.Zone = Zone.Discard;
                boomOwner.Discard.Add(ally);
                ResetCard(ally);
            }
            Say($"붐붐: 폭발! 각 적에게 피해 {n}점");
            foreach (Card e in targets)
            {
                if (GameEnded) break;
                if (!Enemies.Contains(e)) continue;
                DealDamage(e, n, false, "붐붐", true);
            }
            Ui.Refresh();
        }

        /// <summary>43014 릭터 — 공격한 뒤 덱 맨 위를 버리고 자원 1개당 교전 하수인에게 피해 1.</summary>
        public void W74RictorAfterAttack(Card ally)
        {
            if (GameEnded || ally == null || ally.Def == null || ally.Def.Code != "43014") return;
            // 웨이브7 검수(43) — [star] 반응은 선택이다. "당신과 교전 중인"은 릭터 조종자 기준.
            if (!W74AskOptional("릭터", "릭터가 공격했습니다. 덱 맨 위 카드를 버리고 자원 수만큼 교전 하수인에게 피해를 줄까요?", "43014", "반응 사용 — 덱 맨 위 버리기")) return;
            PlayerState rictorOwner = ControllerOf(ally) ?? Active;
            Card top;
            using (As(rictorOwner)) top = W74DiscardTopOfDeck("릭터");
            if (top == null) return;
            // 릭터 조종자 덱에서 버린 카드 — 조종자가 도미노 본인일 때만 [wild] 2배.
            int n = W71ResourceIconCount(top, rictorOwner);
            // 아이콘 검사 문구 명시 — 자원 목록과 도미노 [wild] 2배 여부를
            // 피해보다 먼저 말하고, 자원 0개일 때도 개수를 남긴다.
            Say($"릭터: 버린 카드 '{top.Name}'의 자원 {PrintedResourceLabel(top)} — 자원 아이콘 {n}개{W71WildDoublingNote(new[] { top }, rictorOwner)}"
                + (n > 0 ? $" → 교전 하수인에게 각각 피해 {n}점" : " → 피해 없음"));
            var targets = Minions.Where(m => m.EngagedWith == rictorOwner).ToList();
            for (int i = 0; i < n; i++)
            {
                foreach (Card m in targets)
                {
                    if (GameEnded) return;
                    if (Minions.Contains(m)) DealDamage(m, 1, false, "릭터");
                }
            }
            Ui.Refresh();
        }

        /// <summary>43015 섀터스타 — 하수인 공격 난입: 교전하고, 이미 교전 중이면 공격 +1.</summary>
        public int W74ShatterstarAttack(Card ally, Card target, int atk)
        {
            if (GameEnded || ally == null || ally.Def == null || ally.Def.Code != "43015") return atk;
            if (target == null || target.Def == null || target.Def.Kind != CardType.Minion) return atk;
            // 웨이브7 검수(43) — [star] 난입은 선택이다. 교전 상대는 섀터스타 조종자다.
            PlayerState shOwner = ControllerOf(ally) ?? Active;
            if (!W74AskOptional("섀터스타", target.EngagedWith == shOwner
                    ? "이미 교전 중인 하수인입니다. 이번 공격 +1을 얻을까요?"
                    : $"하수인 {Josa.QWa(target.Name)} 교전할까요?", "43015", "난입 사용")) return atk;
            if (target.EngagedWith == shOwner)
            {
                Say("섀터스타: 이미 교전 중인 하수인 — 이번 공격 +1");
                return atk + 1;
            }
            target.EngagedWith = shOwner;
            Say($"섀터스타: {Josa.Wa(target.Name)} 교전합니다.");
            return atk;
        }

        /// <summary>43016 치명타 — 히어로가 적을 공격한 뒤 반응. 그 적을 기절시킨다.</summary>
        public void W74OfferCriticalHit(Card target)
        {
            if (GameEnded || target == null || Form != Form.Hero) return;
            if (W71VictorySideSchemeCount <= 0) return;
            if (!Enemies.Contains(target)) return;
            var declined = new HashSet<Card>();
            while (!GameEnded && Enemies.Contains(target))
            {
                Card ev = HandLikeCards().FirstOrDefault(c => c.Def != null && c.Def.Code == "43016" && !declined.Contains(c));
                if (ev == null) return;
                if (!W74AskOptional("치명타", $"공격한 적 {Josa.QEul(target.Name)} 기절시킬까요?", "43016", "반응 사용 — 기절")) { declined.Add(ev); continue; }
                if (!MtsPayAndDiscard(ev, "치명타")) return;
                W74AfterX23CardPlayed(ev);   // 웨이브7 검수(43) — 통증 내성
                Say($"치명타: {Josa.Eul(target.Name)} 기절 상태로 만듭니다.");
                AddStatus(target, Status.Stunned, "기절");
                Ui.Refresh();
            }
        }

        /// <summary>43018 붙잡아 두기 — 격파될 때 메인 음모에서 위협 5[per_hero] 제거.</summary>
        public void W74KeepThemBusyDefeat(PlayerState credit = null)
        {
            if (MainScheme == null) return;
            int n = 5 * PlayerCount;
            // 웨이브7 검수(43) — 제거하는 쪽은 격파한 플레이어다.
            using (As(credit ?? Active))
            {
                Say($"붙잡아 두기: 메인 음모에서 위협 {Josa.Eul(n)} 제거합니다.");
                RemoveThreat(MainScheme, n, "붙잡아 두기");
            }
            Ui.Refresh();
        }

        /// <summary>43021 특수 훈련 — 격파될 때 [[전문화]] 업그레이드가 없는 각 플레이어가 하나씩 획득.</summary>
        public void W74SpecializedTrainingDefeat()
        {
            var pool = SetAside.Where(c => c.Def != null && HasTrait(c, "Specialization")).ToList();
            if (pool.Count == 0)
            {
                foreach (string code in new[] { "43034", "43035", "43036", "43037" })
                    if (CardDatabase.All.TryGetValue(code, out CardDef d)) pool.Add(new Card(d) { Uid = NextUid() });
            }
            // 웨이브7 검수(43) — 각 플레이어가 직접 고른다(선 플레이어부터).
            var order = new List<PlayerState>();
            for (int k = 0; k < Players.Count; k++) order.Add(Players[(FirstPlayerIndex + k) % Players.Count]);
            foreach (PlayerState p in order)
            {
                if (p == null || p.Defeated) continue;
                using (As(p))
                {
                    if (p.Play.Any(c => c.Def != null && HasTrait(c, "Specialization"))) continue;
                    if (pool.Count == 0) break;
                    Card pick = pool.Count == 1 ? pool[0] : PickCharacter($"특수 훈련 — {Josa.Iga(p.Label)} 얻을 전문화 업그레이드", pool, true);
                    if (pick == null) pick = pool[0];
                    pool.Remove(pick);
                    SetAside.Remove(pick);
                    ResetCard(pick);
                    pick.Zone = Zone.Play;
                    p.Play.Add(pick);
                    Say($"{p.Label}: 특수 훈련 — {Josa.QEul(pick.Name)} 자기 조종 아래 플레이 영역에 놓습니다.");
                }
            }
            RecalcIdentity();
            Ui.Refresh();
        }

        /// <summary>43039 병력 결집 — 격파될 때 각 동료의 피해 2점 치료.</summary>
        public void W74RallyTheTroopsDefeat()
        {
            // 웨이브7 검수(43) — "각 동료"는 모든 플레이어의 동료다.
            foreach (Card a in AllPlay.Where(c => c.Def != null && c.Def.Kind == CardType.Ally).ToList())
            {
                if (a.Damage <= 0) continue;
                Heal(a, 2);
            }
            Say("병력 결집: 각 동료의 피해 2점을 치료합니다.");
            Ui.Refresh();
        }

        /// <summary>43040 예상된 공격 — 히어로에게 강인함.</summary>
        public void W74AnticipatedAttack()
        {
            if (W71VictorySideSchemeCount <= 0) { Say("예상된 공격: 승리 영역에 부가 음모가 있어야 플레이할 수 있습니다."); Ui.Sound(SoundKind.Deny); return; }
            if (Form != Form.Hero) { Say("예상된 공격은 히어로 형태에서만 쓸 수 있습니다."); Ui.Sound(SoundKind.Deny); return; }
            AddStatus(Identity, Status.Tough, "강인함");
            Say("예상된 공격: 히어로가 강인함 상태 카드를 얻습니다.");
            Ui.Refresh();
        }

        // ══════════════════════════════════════════════ X-23 네메시스

        /// <summary>43029 레이디 데스스트라이크 — 격파될 때 조우 덱 맨 위를 버리고 부스트 아이콘 수만큼 간접 피해.</summary>
        public void W74LadyDeathstrikeDefeat()
        {
            Card top;
            int icons = V192DiscardTopBoost(out top);   // 구간14 재검수 A — 원문은 [boost] 아이콘만 센다
            // 웨이브7 검수(43) — 간접 피해는 격파한 플레이어가 받는다.
            PlayerState credit = LastMinionDefeatCredit ?? Active;
            Say($"레이디 데스스트라이크: 조우 덱 맨 위를 버립니다 — 부스트 아이콘 {icons}개만큼 간접 피해 ({credit.Label})");
            if (icons > 0) { using (As(credit)) AssignDamage(icons, "레이디 데스스트라이크"); }
            Ui.Refresh();
        }

        /// <summary>43031 사이버 개조 — 레이디 데스스트라이크(없으면 하수인)에게 장착.</summary>
        public bool W74AttachCybermods(Card card)
        {
            if (card == null) return false;
            Card deathstrike = Minions.FirstOrDefault(m => m.Def != null && m.Def.Code == "43029");
            if (deathstrike != null)
            {
                card.Zone = Zone.Play;
                card.Host = deathstrike;
                deathstrike.Attachments.Add(card);
                Say("사이버 개조: 레이디 데스스트라이크에게 장착합니다.");
                Ui.Refresh();
                return true;
            }
            // 조우 덱에서 하수인이 나올 때까지 버린다. 전수 검사 — 가드 200까지
            // 재셔플해 다시 뒤지던 것을 공용 DiscardEncounterUntil(지금 덱 한 바퀴)로 교체.
            Card minion = DiscardEncounterUntil(
                c => c.Def.Kind == CardType.Minion, "사이버 개조");
            if (minion == null)
            {
                // 웨이브7 검수(43) — 원문에 빌런 장착은 없다. 붙일 곳이 없으면 버린다.
                Say("사이버 개조: 하수인을 찾지 못해 이 카드를 버립니다.");
                ToEncounterDiscard(card);
                Ui.Refresh();
                return true;
            }
            PutMinion(minion, false);
            card.Zone = Zone.Play;
            card.Host = minion;
            minion.Attachments.Add(card);
            Say($"사이버 개조: {Josa.QEul(minion.Name)} 교전 상태로 놓고 장착합니다.");
            Ui.Refresh();
            return true;
        }

        /// <summary>43032 치명상 — 턴이 끝날 때 버리고 피해 4.</summary>
        public void W74CriticalWoundAtTurnEnd()
        {
            Card w = Identity != null ? Identity.Attachments.FirstOrDefault(a => a.Def != null && a.Def.Code == "43032") : null;
            if (w == null) return;
            Identity.Attachments.Remove(w);
            ToEncounterDiscard(w);
            Say("치명상: 턴이 끝나 이 카드를 버리고 피해 4점을 받습니다.");
            DealDamage(Identity, 4, false, "치명상", true);
            Ui.Refresh();
        }

        /// <summary>43033 베고 가르기 — 손에서 무작위 1장을 버리고 인쇄 자원 수만큼 피해.</summary>
        public void W74HackAndSlash(string source)
        {
            if (Hand.Count == 0) { Say($"{source}: 손에 카드가 없습니다."); return; }
            Card lost = Hand[Rng.Next(Hand.Count)];
            DiscardFromHand(lost, source);
            int n = W74PrintedResources(lost);
            Say($"{source}: {Josa.QEul(lost.Name)} 무작위로 버립니다 — 인쇄 자원 {n}개만큼 피해");
            if (n > 0) DealDamage(Identity, n, false, source);
            Ui.Refresh();
        }

        // ══════════════════════════════════════════════ 데드풀 — 아이덴티티 · 전용 카드

        /// <summary>44001b 웨이드 윌슨 — 손에서 1장 버리고 덱에서 데드풀 이벤트 1장(라운드당 1회).</summary>
        public bool W74WadeAction()
        {
            if (Form != Form.AlterEgo) { Say("네 번째 벽 부수기는 일상 형태에서만 쓸 수 있습니다."); Ui.Sound(SoundKind.Deny); return false; }
            if (W74IdentityTextBlanked) { Say("타불라 라사 16: 인쇄 텍스트가 무효라 일상 행동을 쓸 수 없습니다."); Ui.Sound(SoundKind.Deny); return true; }
            if (W74WadeUsedThisRound) { Say("이번 라운드에는 이미 사용했습니다."); Ui.Sound(SoundKind.Deny); return true; }
            if (Hand.Count == 0) { Say("손에 버릴 카드가 없습니다."); Ui.Sound(SoundKind.Deny); return true; }
            Card lost = W74PickHandCard("네 번째 벽 부수기", "손에서 버릴 카드를 고르세요.");
            if (lost == null) return true;
            W74WadeUsedThisRound = true;
            DiscardFromHand(lost);
            W74SearchDeckToHand("네 번째 벽 부수기", c => c.Def.Kind == CardType.Event && c.Def.Set == "deadpool");
            Ui.Refresh();
            return true;
        }

        public bool W74WadeUsedThisRound { get; set; }

        /// <summary>44003 기 빨리는 성격 — 하나를 고른다.</summary>
        public void W74ExhaustingPersonality()
        {
            var p = new ChoicePrompt
            {
                Title = "기 빨리는 성격",
                Message = "하나를 고르세요.",
                PreviewCode = "44003",
                CancelLabel = null
            };
            p.Add("메인 음모에 가속 토큰 1개 → 빌런 기절·혼란");
            // 구간42 P4 — 소진시킬 아이덴티티가 없으면 해결할 수 없는 두 번째 선택지를 제시하지 않는다.
            bool canExhaustIdentity = Players.Any(q => q != null && !q.Defeated && q.Identity != null && !q.Identity.Exhausted);
            if (canExhaustIdentity)
                p.Add("플레이어 아이덴티티 소진 → 가속 토큰당 그 플레이어가 1장 뽑기");
            int i = Choose(p);
            if (i == 0)
            {
                PlaceAccelerationTokenOnMain("기 빨리는 성격",
                    () => Say($"기 빨리는 성격: 메인 음모에 가속 토큰 1개 (가속 {MainAccel})"));
                if (Villain != null)
                {
                    AddStatus(Villain, Status.Stunned, "기절");
                    AddStatus(Villain, Status.Confused, "혼란");
                    Say("기 빨리는 성격: 빌런을 기절 및 혼란 상태로 만듭니다.");
                }
            }
            else
            {
                // 비용이라 이미 소진된 아이덴티티는 고를 수 없다.
                var readyPlayers = Players.Where(q => q != null && !q.Defeated && q.Identity != null && !q.Identity.Exhausted).ToList();
                if (readyPlayers.Count == 0) { Say("기 빨리는 성격: 소진시킬 수 있는 아이덴티티가 없습니다."); Ui.Refresh(); return; }
                PlayerState tgt = readyPlayers.Count == 1 ? readyPlayers[0] : ChooseOnePlayer("기 빨리는 성격 — 소진시킬 플레이어", null, q => readyPlayers.Contains(q));
                if (tgt == null || !readyPlayers.Contains(tgt)) tgt = readyPlayers[0];
                tgt.Identity.Exhausted = true;
                int n = W74AccelTokens;
                Say($"기 빨리는 성격: {tgt.Label}의 아이덴티티를 소진시킵니다 → 카드 {n}장");
                if (n > 0) DrawFor(tgt, n);
            }
            Ui.Refresh();
        }

        /// <summary>44004 최대한의 노력 · 44006 "어이~!" — 남은 체력까지 피해를 받아 같은 양의 피해/위협.</summary>
        public void W74TradeLife(bool threat)
        {
            if (Form != Form.Hero) { Say("이 카드는 히어로 형태에서만 쓸 수 있습니다."); Ui.Sound(SoundKind.Deny); return; }
            if (Identity == null) return;
            int max = Math.Max(0, Identity.MaxHp - Identity.Damage);
            if (max <= 0) { Say("받을 수 있는 피해가 없습니다."); Ui.Sound(SoundKind.Deny); return; }
            Card target = threat ? PickSchemeForThreatRemoval(1) : PickEnemy(threat ? "" : "최대한의 노력 — 공격 대상");
            if (target == null) return;
            var p = new ChoicePrompt
            {
                Title = threat ? "\"어이~!\"" : "최대한의 노력",
                Message = $"받을 피해를 고르세요 (남은 체력 {max}). 같은 양만큼 " + (threat ? "위협을 제거합니다." : "피해를 줍니다."),
                PreviewCode = threat ? "44006" : "44004",
                CancelLabel = "취소"
            };
            var options = new List<int>();
            for (int s = 1; s <= max; s++) { options.Add(s); p.Add(s + "점"); }   // 구간42 E9 — 남은 체력까지 전부
            if (options.Count == 0) return;
            int idx = Choose(p);
            if (idx < 0 || idx >= options.Count) return;
            int amount = options[idx];
            Say($"{(threat ? "\"어이~!\"" : "최대한의 노력")}: 피해 {amount}점을 받습니다.");
            DealDamage(Identity, amount, false, threat ? "\"어이~!\"" : "최대한의 노력", true);
            if (GameEnded) return;
            if (threat) RemoveThreat(target, amount, "\"어이~!\"");
            else
            {
                Say($"최대한의 노력: {target.Name}에게 피해 {amount}점");
                StrikeAndRetaliate(Identity, target, amount, "최대한의 노력", true);
            }
            Ui.Refresh();
        }

        /// <summary>44005 메타 지식 — 직접 플레이하면 난입으로만 쓴다고 안내.</summary>
        public void W74MetaknowledgeDirect()
        {
            Say("메타 지식: 조우 카드가 공개될 때 난입으로 사용합니다.");
        }

        /// <summary>44009 빈틈없는 무장 — 플레이한 뒤 반응: 컬렉션에서 [[무기]] 업그레이드를 뒷면으로 붙인다.</summary>
        public void W74AfterArmedPlayed(Card card)
        {
            if (GameEnded || card == null || card.Def == null || card.Def.Code != "44009" || IsTextBlanked(card)) return;
            if (!Play.Contains(card)) return;
            var p = new ChoicePrompt
            {
                Title = "빈틈없는 무장",
                Message = "컬렉션에서 [[무기]] 업그레이드 1장을 이 카드에 뒷면으로 붙일까요?",
                PreviewCode = "44009",
                CancelLabel = "넘어간다"
            };
            p.Add("반응 사용 — 무기 고르기");
            if (Choose(p) != 0) return;
            var weapons = CardDatabase.All.Values
                .Where(d => d.Kind == CardType.Upgrade && !d.Permanent &&
                            (d.Faction == Faction.Justice || d.Faction == Faction.Aggression ||
                             d.Faction == Faction.Leadership || d.Faction == Faction.Protection ||
                             d.Faction == Faction.Pool || d.Faction == Faction.Basic) &&
                            HasTrait(d, "Weapon") && d.Code != "44009")
                .ToList();   // 구간42 E8 — "from any aspect": 영웅 전용·조우·캠페인·영속 제외
            if (weapons.Count == 0) { Say("빈틈없는 무장: 컬렉션에 무기 업그레이드가 없습니다."); return; }
            var wp = new ChoicePrompt
            {
                Title = "빈틈없는 무장",
                Message = "뒷면으로 붙일 [[무기]] 업그레이드를 고르세요.",
                PreviewCode = "44009",
                CancelLabel = "그대로 둔다"
            };
            foreach (CardDef d in weapons) wp.Add(d.Ko + " (비용 " + d.Cost + ")", null);
            int i = Choose(wp);
            if (i < 0 || i >= wp.Options.Count) return;
            CardDef pick = weapons[i];
            Card facedown = new Card(pick) { Uid = NextUid(), Zone = Zone.SetAside, FaceDown = true };
            ResetCard(facedown);
            facedown.Zone = Zone.SetAside;
            facedown.FaceDown = true;
            facedown.Host = card;
            card.Attachments.Add(facedown);
            Say($"빈틈없는 무장: {Josa.QEul(pick.Ko)} 이 카드에 뒷면으로 장착합니다.");
            Ui.Refresh();
        }

        /// <summary>44009 행동: 소진 → 붙은 카드와 내가 조종하는 [[무기]] 업그레이드를 맞바꾼다.</summary>
        public void W74ArmedToTheTeeth(Card card)
        {
            if (card == null || card.Exhausted) { Ui.Sound(SoundKind.Deny); return; }
            if (!RequirePlayerPhase()) return;
            Card facedown = card.Attachments.FirstOrDefault(c => c.FaceDown);
            if (facedown == null) { Say("빈틈없는 무장: 뒷면으로 붙은 카드가 없습니다."); Ui.Sound(SoundKind.Deny); return; }
            var mine = Play.Where(c => c != card && c.Def != null && !c.Def.Permanent && c.Def.Kind == CardType.Upgrade && HasTrait(c, "Weapon")).ToList(); // 영속 제외
            mine.AddRange(Identity.Attachments.Where(c => c.Def != null && !c.Def.Permanent && c.Def.Kind == CardType.Upgrade && HasTrait(c, "Weapon")));
            if (mine.Count == 0) { Say("빈틈없는 무장: 바꿀 [[무기]] 업그레이드를 조종하고 있지 않습니다."); Ui.Sound(SoundKind.Deny); return; }
            Card swap = mine.Count == 1 ? mine[0] : PickCharacter("빈틈없는 무장 — 바꿀 무기", mine);
            if (swap == null) return;
            card.Exhausted = true;
            card.Attachments.Remove(facedown);
            Play.Remove(swap);
            Identity.Attachments.Remove(swap);
            ResetCard(swap);
            swap.Zone = Zone.SetAside;
            swap.FaceDown = true;
            swap.Host = card;
            card.Attachments.Add(swap);
            ResetCard(facedown);
            facedown.FaceDown = false;
            facedown.Zone = Zone.Play;
            facedown.Host = null;
            Play.Add(facedown);
            Say($"빈틈없는 무장: {Josa.QWa(swap.Name)} {Josa.QEul(facedown.Name)} 맞바꿉니다.");
            Ui.Refresh();
        }

        /// <summary>44010 데드풀의 카타나 — 소진 + 피해 1 → 피해 2 관통.</summary>
        public void W74KatanaAction(Card card)
        {
            if (card == null || card.Exhausted) { Ui.Sound(SoundKind.Deny); return; }
            if (!RequirePlayerPhase()) return;
            if (Form != Form.Hero) { Say("카타나는 히어로 형태에서만 쓸 수 있습니다."); Ui.Sound(SoundKind.Deny); return; }
            Card target = PickEnemy("데드풀의 카타나 — 공격 대상");
            if (target == null) return;
            card.Exhausted = true;
            DealDamage(Identity, 1, false, "데드풀의 카타나");
            if (GameEnded) return;
            Say($"데드풀의 카타나: {target.Name}에게 피해 2점 (관통)");
            StrikeAndRetaliate(Identity, target, 2, "데드풀의 카타나", true, false, true);
            Ui.Refresh();
        }

        /// <summary>44012 이 카드는 최고다 — X = 받은 피해량.</summary>
        public void W74ThisCardIsFire()
        {
            if (Form != Form.Hero) { Say("이 카드는 히어로 형태에서만 쓸 수 있습니다."); Ui.Sound(SoundKind.Deny); return; }
            Card target = PickEnemy("이 카드는 최고다 — 공격 대상");
            if (target == null) return;
            int x = Identity != null ? Identity.Damage : 0;
            Say($"이 카드는 최고다: 받은 피해 {x}점만큼 피해");
            if (x > 0) StrikeAndRetaliate(Identity, target, x, "이 카드는 최고다", true);
            else Say("받은 피해가 없어 피해가 0입니다.");
            Ui.Refresh();
        }

        /// <summary>44012 이 카드는 최고다 — 턴이 끝날 때 손에 있으면 피해 1.</summary>
        public void W74ThisCardIsFireHandCheck()
        {
            int n = Hand.Count(c => c.Def != null && c.Def.Code == "44012");
            for (int i = 0; i < n && !GameEnded; i++)
            {
                Say($"이 카드는 최고다: 손에 있어 피해 1점을 받습니다. ({i + 1}/{n})");
                DealDamage(Identity, 1, false, "이 카드는 최고다");
            }
        }

        /// <summary>동료 격파 훅 — 도그풀·레이디 데드풀의 "격파될 때"는 하수인 격파 디스패치를 타지 않는다.</summary>
        public void W74AllyDefeated(Card ally)
        {
            if (GameEnded || ally == null || ally.Def == null || IsTextBlanked(ally)) return;
            PlayerState owner = Players.FirstOrDefault(q => q != null && q.Play.Contains(ally)) ?? ally.Owner ?? Active;
            // 큰 변경(2026-12-25) — 적 공격으로 격파된 경우 타격자(적) 맥락이
            // 남아 격파자가 조우 측으로 추정됐다. 이 격파 효과의 주체는 동료
            // 조종자이므로 격파자를 명시한다(피해 경로 밖 직접 격파 반응).
            PlayerState prevCredit = DefeatCreditOverride;
            DefeatCreditOverride = owner;
            try
            {
                if (ally.Def.Code == "44013") { using (As(owner)) W74DogpoolDefeat(); }
                else if (ally.Def.Code == "44016") { using (As(owner)) W74LadyDeadpoolDefeat(); }
            }
            finally { DefeatCreditOverride = prevCredit; }
        }

        /// <summary>44013 도그풀 — 격파될 때 적 하나에게 피해 1.</summary>
        public void W74DogpoolDefeat()
        {
            Card t = PickEnemy("도그풀 — 피해 1", true, true, true);
            if (t == null) return;
            Say($"도그풀: {t.Name}에게 피해 1점");
            DealDamage(t, 1, false, "도그풀");
            Ui.Refresh();
        }

        /// <summary>
        /// 잔존 근사 13 — 하수인이 다른 적을 공격하는 실제 공격 흐름(헤드풀 44014·문드래곤 19013 공용).
        /// 플레이어 대상 활성화(MinionAttack)는 방어 선언·부스트·교전 상대가 전제라 재사용할 수 없어,
        /// 문드래곤이 쓰던 공용 공격 프레임(StrikeAndRetaliate)에 적 공격 키워드(관통·압살)를 실어 보낸다.
        /// 이 프레임이 맡는 것: 공격받을 때 난입(W112WhenAttacked)·피해 감소/대신 받기(DealDamage 내부)·
        /// 관통 강인함 벗기기(피해 0이면 복원)·압살 초과 피해·보복(원거리면 없음)·공격 뒤 반응 큐.
        /// 기절한 하수인은 공격 대신 기절 상태 카드만 제거한다. 부스트 카드는 주지 않는다
        /// (부스트는 빌런/악당 하수인이 플레이어를 활성화할 때만). 공격했으면 true.
        /// </summary>
        public bool EnemyAttacksEnemy(Card attacker, Card target, string source)
        {
            if (GameEnded || attacker == null || target == null) return false;
            if (!Minions.Contains(attacker) || !Enemies.Contains(target) || attacker == target) return false;
            if (attacker.Stunned)
            {
                attacker.Status &= ~Status.Stunned;
                Say($"{Josa.Eun(attacker.Name)} 기절 상태라 공격하지 못하고 기절만 제거됩니다.");
                Ui.Refresh();
                return false;
            }
            int atk = MinionAtk(attacker);
            // 큰 작업 대기 2번 — 공격자 본인의 인쇄 ★ 강제 난입(슬랩·그렌델·컨트롤러·
            // 레커·하푼). 크로스파이어는 대상 자체를 아군으로 바꾸므로 여기서 끝난다.
            atk += EnemyStarBeforeAttack(attacker, target, atk, out bool starHandled);
            if (starHandled) { Ui.Refresh(); return true; }
            if (GameEnded || !Minions.Contains(attacker) || !Enemies.Contains(target)) return false;
            Say($"{Josa.Iga(attacker.Name)} {Josa.Eul(target.Name)} 공격합니다. (공격력 {atk})");
            int targetHpBefore = Math.Max(0, target.MaxHp - target.Damage);
            bool targetWasMinion = Minions.Contains(target);
            W65BeginMinionAttack(attacker);
            int dealt = StrikeAndRetaliate(attacker, target, atk, source, false,
                EnemyAttackHasOverkill(attacker), EnemyAttackHasPiercing(attacker),
                AttackHasRanged(attacker), out int postPrevention);
            bool defeated = targetWasMinion && !Minions.Contains(target);
            int excess = defeated ? Math.Max(0, postPrevention - targetHpBefore) : 0;
            // 큰 작업 대기 2번 — 공격 뒤 ★ 강제 반응 통일 디스패처(EnemyStarHooks).
            EnemyStarAfterAttack(attacker, target, dealt, defeated, excess);
            Ui.Refresh();
            return true;
        }

        /// <summary>44014 헤드풀 — 하수인에게 피해를 준 뒤 그 하수인이 다른 적을 공격한다(실제 공격 흐름).</summary>
        public void W74HeadpoolAfterAttack(Card ally, Card target)
        {
            if (GameEnded || ally == null || ally.Def == null || ally.Def.Code != "44014" || IsTextBlanked(ally)) return;
            if (target == null || target.Def == null || target.Def.Kind != CardType.Minion) return;
            if (!Minions.Contains(target)) return;
            var others = Enemies.Where(e => e != target).ToList();
            if (others.Count == 0) return;
            var p = new ChoicePrompt
            {
                Title = "헤드풀",
                Message = $"{Josa.Iga(target.Name)} 다른 적 하나를 공격합니다. 대상을 고르세요.",
                PreviewCode = "44014",
                CancelLabel = "넘어간다"
            };
            foreach (Card e in others) p.Add(e.Name, e);
            int i = Choose(p);
            if (i < 0 || i >= p.Options.Count) return;
            Card other = p.Options[i].Tag as Card;
            if (other == null) return;
            // 잔존 근사 13 — 직접 피해+보복 수작업 대신 실제 공격 프레임(관통·압살·대신 받기·보복 포함).
            EnemyAttacksEnemy(target, other, "헤드풀");
        }

        /// <summary>44016 레이디 데드풀 — 격파될 때 [[정예]]가 아닌 하수인 하나 격파.</summary>
        public void W74LadyDeadpoolDefeat()
        {
            var cands = Minions.Where(m => m.Def != null && !HasTrait(m, "Elite")).ToList();
            if (cands.Count == 0) { Say("레이디 데드풀: [[정예]]가 아닌 하수인이 없습니다."); return; }
            Card t = cands.Count == 1 ? cands[0] : PickEnemy("레이디 데드풀 — 격파할 하수인", false, true, true, null, true);
            if (t == null) t = cands[0];
            Say($"레이디 데드풀: {Josa.Eul(t.Name)} 격파합니다.");
            t.Damage = t.MaxHp;
            DefeatMinion(t);
            Ui.Refresh();
        }

        /// <summary>44017 긁힌 것도 아님 — 공격 피해에서 아이콘 수만큼 방지(방어 난입).</summary>
        public int W74OfferBarelyAScratch(int amount, Card attacker)
        {
            if (GameEnded || attacker == null || Form != Form.Hero) return amount;
            if (amount <= 0 && !HasPendingAttackBoostFor(attacker)) return amount;
            Card ev = HandLikeCards().FirstOrDefault(c => c.Def != null && c.Def.Code == "44017");
            if (ev == null) return amount;
            int prevent = HasPendingAttackBoostFor(attacker) ? W74IconCount : Math.Min(amount, W74IconCount);   // 구간42 E2
            if (prevent <= 0) return amount;
            var p = new ChoicePrompt
            {
                Title = "긁힌 것도 아님",
                Message = $"이 공격의 피해 {amount}점 중 {prevent}점을 방지할까요? (아이콘 {W74IconCount}개)",
                PreviewCode = "44017",
                Mode = ChoiceMode.Interrupt,
                CancelLabel = "넘어간다"
            };
            p.Add($"사용한다 — 피해 {prevent}점 방지");
            if (Choose(p) != 0) return amount;
            if (!MtsPayAndDiscard(ev, "긁힌 것도 아님")) return amount;
            if (HasPendingAttackBoostFor(attacker))
            {
                ReserveBarelyScratchForCurrentAttack(attacker, prevent);
                Say($"긁힌 것도 아님: 부스트 공개 뒤 최종 피해에서 {prevent}점까지 방지합니다.");
                Ui.Refresh();
                return amount;
            }
            Say($"긁힌 것도 아님: 피해 {prevent}점 방지 (남은 {amount - prevent})");
            Ui.Refresh();
            return amount - prevent;
        }

        /// <summary>44018 조각내기 — 피해 5 + 기절.</summary>
        public void W74Cutupper()
        {
            Card t = PickEnemy("조각내기 — 공격 대상");
            if (t == null) return;
            Say($"조각내기: {t.Name}에게 피해 5점, 기절");
            StrikeAndRetaliate(Identity, t, 5, "조각내기", true);
            if (GameEnded) return;
            if (EnemyAsSameCharacter(t) != null) AddStatus(t, Status.Stunned, "기절");
            Ui.Refresh();
        }

        /// <summary>44019 끝내주는 폭탄 — 빌런에게 10, 아이콘 수만큼 각 적·각 히어로에게 1.</summary>
        public void W74DaBomb()
        {
            if (Villain != null)
            {
                Say("끝내주는 폭탄: 빌런에게 피해 10점");
                DealDamage(Villain, 10, false, "끝내주는 폭탄", true);
            }
            if (GameEnded) return;
            int n = W74IconCount;
            if (n > 0)
            {
                // 구간42 A12 — 빌런 단계가 넘어갔으면 새 빌런도 "각 적"에 포함한다.
                foreach (Card e in Enemies.ToList())
                {
                    if (GameEnded) break;
                    if (Enemies.Contains(e)) DealDamage(e, n, false, "끝내주는 폭탄");
                }
                foreach (PlayerState p in PlayersInPlayerOrder())
                {
                    if (GameEnded) break;
                    if (p.Defeated || p.Identity == null || p.Form != Form.Hero) continue;   // "each hero" — 일상 형태 제외
                    DealDamage(p.Identity, n, false, "끝내주는 폭탄");
                }
                Say($"끝내주는 폭탄: 아이콘 {n}개 — 각 적과 각 히어로에게 피해 {n}점");
            }
            else Say("끝내주는 폭탄: 플레이 영역에 아이콘이 없어 추가 피해가 없습니다.");
            Ui.Refresh();
        }

        /// <summary>44020 빡치기 — 동료 하나 준비 + 이번 단계 공격 +1.</summary>
        public void W74GetRagey()
        {
            var cands = Players.Where(q => q != null && !q.Defeated).SelectMany(q => q.Play)
                .Where(c => c.Def != null && c.Def.Kind == CardType.Ally && !c.AsMinion).ToList();
            if (cands.Count == 0) { Say("빡치기: 동료가 없습니다."); Ui.Sound(SoundKind.Deny); return; }
            Card a = cands.Count == 1 ? cands[0] : PickCharacter("빡치기 — 준비시킬 동료", cands, true);
            if (a == null) a = cands[0];
            PlayerState aOwner = Players.FirstOrDefault(q => q != null && q.Play.Contains(a)) ?? Active;
            using (As(aOwner)) TryReady(a, "빡치기");
            W5FAddPhaseTemp(a, 1, 0);   // 구간5B — 이번 단계
            Say($"빡치기: {Josa.Eul(a.Name)} 준비시키고 공격 +1 (이번 단계)");
            Ui.Refresh();
        }

        /// <summary>44021 "내가 할게" — 아이콘 종류별 1회(FAQ).</summary>
        public void W74IGotThis()
        {
            int crises = W74CrisisIconCount;
            int accels = AccelIconsInPlay();
            int amps = AmplifyIconsInPlay();
            int haz = HazardIconsInPlay();
            if (crises > 0)
            {
                Card t = PickEnemy("\"내가 할게\" — [crisis] 피해 3", true, true, true);
                if (t != null) { Say($"\"내가 할게\": [crisis] — {t.Name}에게 피해 3점"); DealDamage(t, 3, false, "\"내가 할게\"", true); }
            }
            if (!GameEnded && accels > 0)
            {
                Card s = PickSchemeForThreatRemoval(2);
                if (s != null) { Say("\"내가 할게\": [acceleration] — 위협 2 제거"); RemoveThreat(s, 2, "\"내가 할게\""); }
            }
            if (!GameEnded && amps > 0)
            {
                var allies = Play.Where(c => c.Def != null && c.Def.Kind == CardType.Ally).ToList();
                if (allies.Count > 0)
                {
                    Card a = allies.Count == 1 ? allies[0] : PickAlly("\"내가 할게\" — 준비시킬 동료", false, true);
                    if (a != null) { TryReady(a, "\"내가 할게\""); Say($"\"내가 할게\": [amplify] — {a.Name} 준비"); }
                }
            }
            if (!GameEnded && haz > 0)
            {
                Say("\"내가 할게\": [hazard] — 카드 1장을 뽑습니다.");
                DrawToHand(1);
            }
            if (crises + accels + amps + haz == 0) Say("\"내가 할게\": 플레이 영역에 해당 아이콘이 없습니다.");
            Ui.Refresh();
        }

        /// <summary>44022 내 책임 아냐 — 난입 전용이라 직접 플레이하면 안내만 한다.</summary>
        public void W74NotMyResponsibilityArm()
        {
            Say("내 책임 아냐: 위협이 놓이려 할 때 난입으로 사용합니다.");
        }

        /// <summary>44017 긁힌 것도 아님 — 공격 피해에서 아이콘 수만큼 방지하는 난입 목록.</summary>
        public List<ReactionOffer> W74AttackInterruptOffers(int[] box, Card attacker, Card target)
        {
            var list = new List<ReactionOffer>();
            if (GameEnded || box[0] <= 0 || attacker == null || target != Identity) return list;
            // 웨이브7 검수(43) — 43040 예상된 공격: 적이 공격을 시작할 때 히어로에게 강인함.
            //   승리 영역 부가 음모가 있어야 하고, 제한 문구가 없어 다른 플레이어 손패에서도 쓸 수 있다.
            if (W71VictorySideSchemeCount > 0)
            {
                foreach (PlayerState owner in PlayersInPlayerOrder().Where(q => q != null && !q.Defeated && q.Form == Form.Hero).ToList())
                {
                    if (!HandLikeCards(owner).Any(c => c.Def != null && c.Def.Code == "43040")) continue;
                    PlayerState own = owner;
                    list.Add(new ReactionOffer
                    {
                        Name = "예상된 공격",
                        Label = "강인함 획득",
                        Detail = $"예상된 공격 ({own.Label} 손패)",
                        Code = "43040",
                        Owner = own,
                        Title = "예상된 공격",
                        MessageOf = () => $"{own.Label}의 히어로가 강인함 상태 카드를 얻을까요?",
                        Available = () => !GameEnded && W71VictorySideSchemeCount > 0 && own.Form == Form.Hero &&
                            HandLikeCards(own).Any(c => c.Def != null && c.Def.Code == "43040"),
                        Use = () =>
                        {
                            Card ev2 = HandLikeCards(own).FirstOrDefault(c => c.Def != null && c.Def.Code == "43040");
                            if (ev2 == null) return false;
                            bool paid;
                            using (As(own)) paid = MtsPayAndDiscard(ev2, "예상된 공격");
                            if (!paid) return false;
                            using (As(own)) W74AfterX23CardPlayed(ev2);   // 웨이브7 검수(43) — 통증 내성
                            using (As(own)) AddStatus(own.Identity, Status.Tough, "강인함");
                            Say($"예상된 공격: {own.Label}의 히어로가 강인함 상태 카드를 얻습니다.");
                            return true;
                        }
                    });
                }
            }
            if (Form != Form.Hero) return list;
            Card ev = HandLikeCards().FirstOrDefault(c => c.Def != null && c.Def.Code == "44017");
            if (ev == null) return list;
            int prevent = HasPendingAttackBoostFor(attacker) ? W74IconCount : Math.Min(box[0], W74IconCount);   // 구간42 E2
            if (prevent <= 0) return list;
            list.Add(new ReactionOffer
            {
                Name = "긁힌 것도 아님",
                Label = "피해 방지",
                Detail = "긁힌 것도 아님 (손패)",
                Code = "44017",
                Title = "긁힌 것도 아님",
                MessageOf = () => HasPendingAttackBoostFor(attacker)
                    ? $"이 공격의 최종 피해에서 아이콘 수만큼({W74IconCount}점까지) 방지할까요? (부스트 공개 뒤 적용)"
                    : $"이 공격의 피해 {box[0]}점 중 {Math.Min(box[0], W74IconCount)}점을 방지할까요? (아이콘 {W74IconCount}개)",
                Available = () => !GameEnded && (box[0] > 0 || HasPendingAttackBoostFor(attacker)) &&
                    HandLikeCards().Any(c => c.Def.Code == "44017") && W74IconCount > 0,
                Use = () =>
                {
                    Card card2 = HandLikeCards().FirstOrDefault(c => c.Def.Code == "44017");
                    if (card2 == null) return false;
                    int icons = W74IconCount;
                    if (!MtsPayAndDiscard(card2, "긁힌 것도 아님")) return false;
                    if (HasPendingAttackBoostFor(attacker))
                    {
                        ReserveBarelyScratchForCurrentAttack(attacker, icons);
                        Say($"긁힌 것도 아님: 부스트 공개 뒤 최종 피해에서 {icons}점까지 방지합니다.");
                        return true;
                    }
                    int real = Math.Min(box[0], icons);
                    box[0] -= real;
                    Say($"긁힌 것도 아님: 피해 {real}점 방지 (남은 {box[0]})");
                    return true;
                }
            });
            return list;
        }

        /// <summary>44023 '풀' 점검 — 위기 무시하고 메인 음모 위협 5, 아이콘 수만큼 각 음모 위협 1.</summary>
        public void W74PoolInspection()
        {
            if (MainScheme != null)
            {
                Say("'풀' 점검: 위기 아이콘을 무시하고 메인 음모에서 위협 5를 제거합니다.");
                bool prevCrisis = W73IgnoreCrisisThisThwart;   // 구간41 E1 — 중첩 복원
                W73IgnoreCrisisThisThwart = true;
                try { RemoveThreat(MainScheme, 5, "'풀' 점검"); }
                finally { W73IgnoreCrisisThisThwart = prevCrisis; }
            }
            if (GameEnded) return;
            int n = W74IconCount;
            if (n <= 0) { Say("'풀' 점검: 플레이 영역에 아이콘이 없어 추가 제거가 없습니다."); Ui.Refresh(); return; }
            var schemes = new List<Card>();
            if (MainScheme != null) schemes.Add(MainScheme);
            schemes.AddRange(SideSchemes);
            foreach (Card s in schemes)
            {
                if (GameEnded) break;
                Say($"'풀' 점검: {s.Name}에서 위협 {n} 제거");
                RemoveThreat(s, n, "'풀' 점검", ThreatRemovalSource.Direct);
            }
            Ui.Refresh();
        }

        /// <summary>
        /// 44028 Git Gud — 지난 게임에서 이기지 못했으면 비용 -2.
        /// (MC44 FAQ: 지난 게임 결과를 기억하지 못하거나 첫 게임이면 이기지 못한 것으로 본다.)
        /// 잔존 근사 14(2026-12-26) — 게임 종료 시 승패를 진행도(progress.json
        /// lastGameWon)에 저장해 다음 게임에서 판정한다. 기록이 없으면(첫 게임·
        /// 구세이브) FAQ대로 이기지 못한 것으로 본다.
        /// </summary>
        public bool W74GitGudDiscount =>
            Progress == null || Progress.Data.LastGameWon != true;

        /// <summary>44030 끈질김 — [physical] 소비 + 소진 → 히어로 준비.</summary>
        public void W74StickToItiveness(Card card)
        {
            if (card == null || card.Exhausted) { Ui.Sound(SoundKind.Deny); return; }
            if (!RequirePlayerPhase()) return;
            if (Form != Form.Hero) { Say("끈질김은 히어로 형태에서만 쓸 수 있습니다."); Ui.Sound(SoundKind.Deny); return; }
            var options = BuildPaymentOptions(null).Where(o => o.Type == "physical" || o.Type == "wild").ToList();
            if (options.Count == 0) { Say("끈질김: [physical] 자원을 낼 수 없습니다."); Ui.Sound(SoundKind.Deny); return; }
            var req = new PaymentRequest
            {
                Title = "끈질김",
                Message = "[physical] 자원 1개를 소비합니다.",
                Card = card.Def,
                Cost = 1,
                RequireMix = "p",
                CancelLabel = "취소"
            };
            req.Options.AddRange(options);
            PaymentResult pay = Pay(req);
            if (pay == null || pay.Cancelled) return;
            ApplyPayment(pay, 1);
            card.Exhausted = true;
            TryReady(Identity, "끈질김");
            Say("끈질김: 히어로를 준비시킵니다.");
            Ui.Refresh();
        }

        /// <summary>44031 프레너미즈 — 팀업: 케이블·데드풀 캐릭터(아이덴티티·동료, 어느 플레이어든)에게 피해 1, 서로 다른 음모 위협 3씩.</summary>
        public void W74Frenemies()
        {
            // 웨이브7 감사 B — 케이블 히어로(40001a)·데드풀 동료(40024)도 찾는다(전에는 44002/44001a만).
            Card cable = W74FindCharacter("40001a", "44002", "45011");
            Card dp = W74FindCharacter("44001a", "40024");
            if (cable == null || dp == null)
            {
                Say("프레너미: 케이블과 데드풀이 모두 플레이에 있어야 플레이할 수 있습니다.");
                Ui.Sound(SoundKind.Deny);
                return;
            }
            Say("프레너미: 케이블과 데드풀에게 각각 피해 1점");
            DealDamage(cable, 1, false, "프레너미");
            if (!GameEnded) DealDamage(dp, 1, false, "프레너미");
            if (GameEnded) return;
            Card s1 = PickSchemeForThreatRemoval(3);
            if (s1 != null) RemoveThreat(s1, 3, "프레너미");
            var others = new List<Card>();
            if (MainScheme != null && MainScheme != s1) others.Add(MainScheme);
            others.AddRange(SideSchemes.Where(x => x != s1));
            if (others.Count == 0) { Say("프레너미: 다른 음모가 없어 두 번째 위협 제거는 넘어갑니다."); Ui.Refresh(); return; }
            Card s2 = others.Count == 1 ? others[0] : PickCharacter("프레너미 — 다른 음모", others);
            if (s2 != null) RemoveThreat(s2, 3, "프레너미");
            Ui.Refresh();
        }

        /// <summary>코드로 플레이 중인 캐릭터(아이덴티티·동료)를 찾는다 — 팀업 판정용.
        /// 웨이브7 감사 B — 히어로 코드와 동료 코드를 함께 받는다(케이블 40001a/44002 · 데드풀 44001a/40024).</summary>
        public Card W74FindCharacter(params string[] codes)
        {
            foreach (PlayerState q in PlayersInPlayerOrder().Where(x => x != null && !x.Defeated))
            {
                if (q.Identity != null && q.Form == Form.Hero && q.HeroDef != null && codes.Contains(q.HeroDef.Code)) return q.Identity;
                Card ally = q.Play.FirstOrDefault(c => c.Def != null && codes.Contains(c.Def.Code) && !c.AsMinion);
                if (ally != null) return ally;
            }
            return null;
        }

        /// <summary>44043 밥 — 등장 시 피해 2 또는 위협 1 제거.</summary>
        public void W74BobEnter(Card ally)
        {
            var p = new ChoicePrompt
            {
                Title = "밥, 하이드라의 요원",
                Message = "하나를 고르세요.",
                PreviewCode = "44043",
                CancelLabel = "넘어간다"
            };
            p.Add("적 하나에게 피해 2");
            p.Add("음모 하나에서 위협 1 제거");
            int bobChoice = Choose(p);
            if (bobChoice < 0) { Ui.Refresh(); return; }
            if (bobChoice == 0)
            {
                Card t = PickEnemy("밥 — 피해 2", true, true, true);
                if (t != null) { Say($"밥: {t.Name}에게 피해 2점"); DealDamage(t, 2, false, "밥", true); }
            }
            else
            {
                Card s = PickSchemeForThreatRemoval(1);
                if (s != null) { Say("밥: 위협 1 제거"); RemoveThreat(s, 1, "밥"); }
            }
            Ui.Refresh();
        }

        /// <summary>44046 쉬는 시간 — 자리를 비운 분 수만큼 각 아이덴티티 치료.
        /// 잔존 근사 14(2026-12-26) — 분 수를 고르는 창 대신 타이머 창을 띄운다.
        /// 창에는 경과 시간과 현재 회복량(1분당 1)이 실시간으로 뜨고, [회복한다]
        /// 버튼만 있어 누른 시점의 경과 분 수(내림)만큼 치료한다. 경과는 UI가
        /// 재서 ChoicePrompt.TimerElapsedSeconds에 실어 돌려준다(PC·모바일 공통).
        /// </summary>
        public void W74BreakTime()
        {
            if (Form != Form.AlterEgo) { Say("쉬는 시간은 일상 형태에서만 쓸 수 있습니다."); Ui.Sound(SoundKind.Deny); return; }
            var prompt = new ChoicePrompt
            {
                Title = "쉬는 시간",
                Message = "자리를 비운 시간 1분당 각 아이덴티티의 피해 1점을 치료합니다.",
                PreviewCode = "44046",
                CancelLabel = null,
                BreakTimer = true
            };
            prompt.Add("회복한다");
            Choose(prompt);
            int heal = BreakTimeHeal(prompt.TimerElapsedSeconds);
            foreach (PlayerState q in PlayersInPlayerOrder())
            {
                if (q == null || q.Defeated || q.Identity == null) continue;
                Heal(q.Identity, heal);
            }
            Say($"쉬는 시간: {heal}분 쉬고 돌아와 각 아이덴티티의 피해 {heal}점을 치료합니다.");
            Ui.Refresh();
        }

        /// <summary>쉬는 시간 회복량 — 경과 초를 분으로 내림(1분당 1). 음수·미측정은 0.</summary>
        public static int BreakTimeHeal(int elapsedSeconds) =>
            elapsedSeconds <= 0 ? 0 : elapsedSeconds / 60;

        /// <summary>44048 멀리건 — 손패를 버리고 새로 뽑는다.</summary>
        public void W74Mulligan()
        {
            // 전수 검사 — 해결 시점에는 이 카드 자체가 CardsPlayedThisRound에
            // 세어져 있어 > 0이면 항상 자기 자신을 막았다. 다른 카드가 1장이라도
            // 더 있을 때(> 1)만 막는다(플레이 전 차단은 PlayBlock이 > 0으로 맡는다).
            if (CardsPlayedThisRound > 1)
            {
                Say("멀리건: 이번 단계에 다른 카드를 플레이했다면 쓸 수 없습니다.");
                Ui.Sound(SoundKind.Deny);
                return;
            }
            var hand = Hand.ToList();
            foreach (Card c in hand) DiscardFromHand(c);
            Say("멀리건: 손패를 버리고 새로 뽑습니다.");
            DrawToHand(MaxHandSize);
            Ui.Refresh();
        }

        /// <summary>44049 데드풀 군단 함선 — 소진 + 뒷면 조우 1장 → 손에서 'Pool 동료를 플레이.</summary>
        public void W74CorpsShip(Card card)
        {
            if (card == null || card.Exhausted) { Ui.Sound(SoundKind.Deny); return; }
            if (!RequirePlayerPhase()) return;
            var cands = Hand.Where(c => c.Def != null && c.Def.Kind == CardType.Ally && c.Def.Faction == Faction.Pool).ToList();
            if (cands.Count == 0) { Say("데드풀 군단 함선: 손에 'Pool 동료가 없습니다."); Ui.Sound(SoundKind.Deny); return; }
            Card ally = cands.Count == 1 ? cands[0] : PickCharacter("데드풀 군단 함선 — 놓을 'Pool 동료", cands);
            if (ally == null) return;
            card.Exhausted = true;
            Wave3GiveFacedownEncounter(Active, "데드풀 군단 함선");
            Hand.Remove(ally);
            ResetCard(ally);
            ally.Zone = Zone.Play;
            Play.Add(ally);
            Say($"데드풀 군단 함선: {Josa.QEul(ally.Name)} 플레이 영역에 놓습니다.");
            EnforceAllyLimitAfterPlay(ally);
            // 구간42 E7 — 보통 진입 경로(OnAllyEnter)를 타야 강인함 등 진입 키워드가 붙는다.
            if (!GameEnded && Play.Contains(ally)) OnAllyEnter(ally);
            Ui.Refresh();
        }

        /// <summary>44050 편리한 설정 — 성향 카드를 뒷면으로 붙이거나 되돌린다(최대 3장).</summary>
        public void W74PlotConvenience(Card card)
        {
            if (card == null || card.Exhausted) { Ui.Sound(SoundKind.Deny); return; }
            if (!RequirePlayerPhase()) return;
            var p = new ChoicePrompt
            {
                Title = "편리한 설정",
                Message = "하나를 고르세요.",
                PreviewCode = "44050",
                CancelLabel = null
            };
            p.Add("손에서 성향 카드 1장을 뒷면으로 붙인다 (최대 3장)");
            p.Add("여기 붙은 카드 1장을 손에 넣는다");
            int i = Choose(p);
            if (i == 0)
            {
                if (card.Attachments.Count >= 3) { Say("편리한 설정: 이미 3장이 붙어 있습니다."); Ui.Refresh(); return; }
                var cands = Hand.Where(c => c.Def != null && c.Def.Faction != Faction.Basic && c.Def.Faction != Faction.Hero &&
                                            c.Def.Faction != Faction.Encounter && c.Def.Faction != Faction.Campaign).ToList();
                if (cands.Count == 0) { Say("편리한 설정: 손에 성향 카드가 없습니다."); Ui.Refresh(); return; }
                Card pick = cands.Count == 1 ? cands[0] : PickCharacter("편리한 설정 — 붙일 카드", cands);
                if (pick == null) { Ui.Refresh(); return; }
                card.Exhausted = true;
                Hand.Remove(pick);
                ResetCard(pick);
                pick.Zone = Zone.SetAside;
                pick.FaceDown = true;
                pick.Host = card;
                card.Attachments.Add(pick);
                Say($"편리한 설정: {Josa.QEul(pick.Name)} 뒷면으로 붙입니다. ({card.Attachments.Count}/3)");
            }
            else
            {
                if (card.Attachments.Count == 0) { Say("편리한 설정: 붙은 카드가 없습니다."); Ui.Refresh(); return; }
                Card back = card.Attachments.Count == 1 ? card.Attachments[0] : PickCharacter("편리한 설정 — 손에 넣을 카드", card.Attachments.ToList());
                if (back == null) { Ui.Refresh(); return; }
                card.Exhausted = true;
                card.Attachments.Remove(back);
                back.FaceDown = false;
                back.Host = null;
                ResetCard(back);
                back.Zone = Zone.Hand;
                EnterHand(Active, back);
                Say($"편리한 설정: {Josa.QEul(back.Name)} 손에 넣습니다.");
            }
            Ui.Refresh();
        }

        /// <summary>44052 바주카 — 버리고 아이콘 수만큼 피해(원거리).</summary>
        public void W74Bazooka(Card card)
        {
            if (card == null) return;
            if (Form != Form.Hero) { Say("바주카는 히어로 형태에서만 쓸 수 있습니다."); Ui.Sound(SoundKind.Deny); return; }
            int n = W74IconCount;   // 아이콘 0이어도 버리는 행동 자체는 개시할 수 있다(효과 없음 허용).
            Card t = PickEnemy($"바주카 — 피해 {n} (원거리)");
            if (t == null) return;
            Play.Remove(card);
            Discard.Add(card);
            card.Zone = Zone.Discard;
            ResetCard(card);
            Say($"바주카: {t.Name}에게 피해 {n}점 (원거리)");
            StrikeAndRetaliate(Identity, t, n, "바주카", true, false, false, true);
            Ui.Refresh();
        }

        // 구간42 A1/A2 — 인쇄 칸 판정 공용 도우미.
        private static int W74SlotRow(string type) =>
            type == "energy" ? 0 : type == "mental" ? 1 : type == "physical" ? 2 : -1;
        private static string W74SlotTypeName(int row) =>
            row == 0 ? "에너지" : row == 1 ? "정신" : "육체";
        private static int W74FilledSlots(int mask)
        {
            int n = 0;
            while (mask != 0) { n += mask & 1; mask >>= 1; }
            return n;
        }
        private static string W74PaidResourceType(PaymentResult pay)
        {
            if (pay == null) return "wild";
            foreach (ResourceOption o in pay.Used)
                if (o != null && o.Value > 0 && W74SlotRow(o.Type) >= 0) return o.Type;
            return "wild";
        }

        /// <summary>44053 블랙아웃 — 소비 자원에 맞는 빈칸(에너지·정신·육체 각 2칸)으로 위협 1 이동.
        /// 여섯 칸이 모두 차면 버리고 빌런 혼란(구간42 A1).</summary>
        public void W74Blackout(Card card)
        {
            if (card == null) return;
            if (!RequirePlayerPhase()) return;
            if (card.BlackoutSlots == 0 && card.Counters > 0)
                for (int i = 0; i < Math.Min(6, card.Counters); i++) card.BlackoutSlots |= 1 << i;
            if (W74FilledSlots(card.BlackoutSlots) >= 6)
            {
                Play.Remove(card);
                Discard.Add(card);
                card.Zone = Zone.Discard;
                ResetCard(card);
                if (Villain != null) AddStatus(Villain, Status.Confused, "혼란");
                Say("블랙아웃: 6칸이 모두 차서 이 카드를 버리고 빌런을 혼란 상태로 만듭니다.");
                Ui.Refresh();
                return;
            }
            var openRows = new HashSet<int>();
            for (int row = 0; row < 3; row++)
                if ((card.BlackoutSlots & (1 << (row * 2))) == 0 || (card.BlackoutSlots & (1 << (row * 2 + 1))) == 0)
                    openRows.Add(row);
            var options = BuildPaymentOptions(null)
                .Where(o => o.Value > 0 && (o.Type == "wild" || openRows.Contains(W74SlotRow(o.Type)))).ToList();
            if (options.Count == 0) { Say("블랙아웃: 빈칸에 맞는 자원이 없습니다."); Ui.Sound(SoundKind.Deny); return; }
            Card scheme = PickSchemeForThreatRemoval(1);
            if (scheme == null || scheme.Threat <= 0) { Say("블랙아웃: 위협이 있는 음모가 없습니다."); Ui.Sound(SoundKind.Deny); return; }
            var req = new PaymentRequest
            {
                Title = "블랙아웃",
                Message = "빈칸에 맞는 자원 1개를 소비합니다. (에너지·정신·육체 각 2칸)",
                Card = card.Def,
                Cost = 1,
                CancelLabel = "취소"
            };
            req.Options.AddRange(options);
            PaymentResult pay = Pay(req);
            if (pay == null || pay.Cancelled) return;
            string paidType = W74PaidResourceType(pay);
            int rowPick = W74SlotRow(paidType);
            if (rowPick < 0 || !openRows.Contains(rowPick))
            {
                var rows = openRows.OrderBy(x => x).ToList();
                if (rows.Count == 1) rowPick = rows[0];
                else
                {
                    var prompt = new ChoicePrompt
                    {
                        Title = "블랙아웃",
                        Message = "만능 자원을 어느 종류의 빈칸으로 쓸까요?",
                        PreviewCode = "44053",
                        CancelLabel = null
                    };
                    foreach (int r in rows) prompt.Add(W74SlotTypeName(r) + " 칸");
                    int idx = Choose(prompt);
                    rowPick = idx >= 0 && idx < rows.Count ? rows[idx] : rows[0];
                }
            }
            ApplyPayment(pay, 1);
            int threatBefore = scheme.Threat;
            RemoveThreat(scheme, 1, "블랙아웃");
            if (scheme.Threat >= threatBefore)
            {
                Say("블랙아웃: 위협을 옮기지 못해 칸이 채워지지 않습니다.");
                Ui.Refresh();
                return;
            }
            int slot = (card.BlackoutSlots & (1 << (rowPick * 2))) == 0 ? rowPick * 2 : rowPick * 2 + 1;
            card.BlackoutSlots |= 1 << slot;
            card.Counters = W74FilledSlots(card.BlackoutSlots);
            Say($"블랙아웃: {scheme.Name}의 위협 1을 {W74SlotTypeName(rowPick)} 칸으로 옮깁니다. ({card.Counters}/6)");
            if (card.Counters >= 6)
            {
                Play.Remove(card);
                Discard.Add(card);
                card.Zone = Zone.Discard;
                ResetCard(card);
                if (Villain != null) AddStatus(Villain, Status.Confused, "혼란");
                Say("블랙아웃: 6칸이 모두 차서 이 카드를 버리고 빌런을 혼란 상태로 만듭니다.");
            }
            Ui.Refresh();
        }

        /// <summary>44056 가위바위보 — 손 카드와 덱 맨 위 카드의 인쇄 자원을 비교한다.</summary>
        public void W74RockPaperScissors(Card card)
        {
            if (card == null || card.Exhausted) { Ui.Sound(SoundKind.Deny); return; }
            if (!RequirePlayerPhase()) return;
            Card mine = W74PickHandCard("가위바위보", "이길 카드를 고르세요.");
            if (mine == null) return;
            card.Exhausted = true;
            Card top = W74DiscardTopOfDeck("가위바위보");
            if (top == null) { Ui.Refresh(); return; }
            // 인쇄 자원이 여러 개면 그중 하나라도 이기면 이긴 것으로 본다.
            bool win = mine.Def.Res.Any(a => top.Def.Res.Any(b => W74RpsBeats(a, b)));
            // 아이콘 검사 문구 명시 — 만능이 끼면 만능의 승패 규칙을 밝힌다.
            string wildNote = mine.Def.Res.Contains("wild") || top.Def.Res.Contains("wild")
                ? " (만능은 다른 자원을 모두 이기지만 만능끼리는 이기지 못함)" : "";
            Say($"가위바위보: 내 카드 [{PrintedResourceLabel(mine)}] vs 버린 카드 [{PrintedResourceLabel(top)}]{wildNote} → {(win ? "이겼습니다 — 버린 카드를 손에 넣습니다." : "이기지 못했습니다.")}");
            if (win)
            {
                Discard.Remove(top);
                ResetCard(top);
                top.Zone = Zone.Hand;
                EnterHand(Active, top);
            }
            Ui.Refresh();
        }

        /// <summary>카드의 인쇄 자원 하나를 고른다(가위바위보용 — 첫 자원).</summary>
        private string W74RpsResource(Card c)
        {
            if (c == null || c.Def == null || c.Def.Res == null || c.Def.Res.Count == 0) return "none";
            return c.Def.Res[0];
        }

        /// <summary>
        /// 가위바위보 판정 — 이 카드의 그림(에너지→정신→육체→에너지 순환)을 근사했다.
        /// 같은 자원끼리는 이기지 못하고, 만능은 만능을 이기지 못한다(MC44 FAQ).
        /// </summary>
        private static bool W74RpsBeats(string mine, string other)
        {
            if (mine == other) return false;
            if (mine == "none" || other == "none") return false;
            if (mine == "wild") return other != "wild";   // 그림: 만능은 다른 자원을 모두 이긴다
            if (other == "wild") return false;
            if (mine == "energy" && other == "mental") return true;
            if (mine == "mental" && other == "physical") return true;
            if (mine == "physical" && other == "energy") return true;
            return false;
        }

        /// <summary>44057 틱택토 — 소비 자원에 맞는 3×3 빈칸으로 피해 1 이동.
        /// 가로·세로·대각선 한 줄이 완성되면 카드 위 피해 전부를 적에게 주고 버린다(구간42 A2).</summary>
        public void W74TicTacToe(Card card)
        {
            if (card == null) return;
            if (!RequirePlayerPhase()) return;
            if (card.TicTacToeSlots == 0 && card.Counters > 0)
                for (int i = 0; i < Math.Min(9, card.Counters); i++) card.TicTacToeSlots |= 1 << i;
            var chars = new List<Card>();
            foreach (PlayerState q in PlayersInPlayerOrder().Where(x => x != null && !x.Defeated))
            {
                if (q.Identity != null && q.Identity.Damage > 0) chars.Add(q.Identity);
                chars.AddRange(q.Play.Where(c => c.Def != null && c.Def.Kind == CardType.Ally && !c.AsMinion && c.Damage > 0));
            }
            chars.AddRange(Enemies.Where(c => c.Damage > 0));
            if (chars.Count == 0) { Say("틱택토: 피해를 옮길 캐릭터가 없습니다."); Ui.Sound(SoundKind.Deny); return; }
            var openRows = new HashSet<int>();
            for (int row = 0; row < 3; row++)
                for (int col = 0; col < 3; col++)
                    if ((card.TicTacToeSlots & (1 << (row * 3 + col))) == 0) openRows.Add(row);
            var options = BuildPaymentOptions(null)
                .Where(o => o.Value > 0 && (o.Type == "wild" || openRows.Contains(W74SlotRow(o.Type)))).ToList();
            if (options.Count == 0) { Say("틱택토: 빈칸에 맞는 자원이 없습니다."); Ui.Sound(SoundKind.Deny); return; }
            Card from = chars.Count == 1 ? chars[0] : PickCharacter("틱택토 — 피해를 옮길 캐릭터", chars);
            if (from == null) return;
            var req = new PaymentRequest
            {
                Title = "틱택토",
                Message = "빈칸에 맞는 자원 1개를 소비합니다. (윗줄 에너지·가운데 정신·아래 육체)",
                Card = card.Def,
                Cost = 1,
                CancelLabel = "취소"
            };
            req.Options.AddRange(options);
            PaymentResult pay = Pay(req);
            if (pay == null || pay.Cancelled) return;
            string paidType = W74PaidResourceType(pay);
            int rowPick = W74SlotRow(paidType);
            var slotChoices = new List<int>();
            for (int slot = 0; slot < 9; slot++)
            {
                if ((card.TicTacToeSlots & (1 << slot)) != 0) continue;
                if (rowPick >= 0 && slot / 3 != rowPick) continue;
                slotChoices.Add(slot);
            }
            if (slotChoices.Count == 0) { Ui.Sound(SoundKind.Deny); return; }
            int slotPick = slotChoices[0];
            if (slotChoices.Count > 1)
            {
                var prompt = new ChoicePrompt
                {
                    Title = "틱택토",
                    Message = "피해 토큰을 어느 빈칸에 놓을까요?",
                    PreviewCode = "44057",
                    CancelLabel = null
                };
                foreach (int slot in slotChoices)
                    prompt.Add($"{W74SlotTypeName(slot / 3)} 줄 {slot % 3 + 1}번째 칸");
                int idx = Choose(prompt);
                if (idx >= 0 && idx < slotChoices.Count) slotPick = slotChoices[idx];
            }
            ApplyPayment(pay, 1);
            from.Damage = Math.Max(0, from.Damage - 1);
            card.TicTacToeSlots |= 1 << slotPick;
            card.Counters = W74FilledSlots(card.TicTacToeSlots);
            Say($"틱택토: {from.Name}의 피해 1점을 {W74SlotTypeName(slotPick / 3)} 줄 {slotPick % 3 + 1}번째 칸으로 옮깁니다. (칸 {card.Counters}/9)");
            int[][] lines =
            {
                new[] {0,1,2}, new[] {3,4,5}, new[] {6,7,8},
                new[] {0,3,6}, new[] {1,4,7}, new[] {2,5,8},
                new[] {0,4,8}, new[] {2,4,6}
            };
            bool line = lines.Any(l => l.All(slot => (card.TicTacToeSlots & (1 << slot)) != 0));
            if (line)
            {
                Card t = PickEnemy("틱택토 — 한 줄 완성! 피해를 줄 적");
                int dmg = card.Counters;
                Play.Remove(card);
                Discard.Add(card);
                card.Zone = Zone.Discard;
                ResetCard(card);
                if (t != null)
                {
                    Say($"틱택토: 한 줄 완성 — {t.Name}에게 피해 {dmg}점");
                    DealDamage(t, dmg, false, "틱택토", true);
                }
            }
            Ui.Refresh();
        }

        /// <summary>44058 전쟁 — 조우 덱·내 덱 맨 위를 버려 피해를 주고받는다.</summary>
        public void W74War(Card card)
        {
            if (card == null || card.Exhausted) { Ui.Sound(SoundKind.Deny); return; }
            if (!RequirePlayerPhase()) return;
            card.Exhausted = true;
            var encDiscarded = DiscardTopEncounterCards(1, "전쟁");   // 구간14 재검수 A
            Card enc = encDiscarded.Count > 0 ? encDiscarded[0] : null;
            int selfHarm = enc != null ? CountBoostAreaIcons(enc) : 0;
            Say($"전쟁: 조우 덱 맨 위를 버립니다{(enc != null ? " — " + enc.Name : "")} — 부스트 아이콘+★ 합계 {selfHarm}개만큼 피해");
            if (selfHarm > 0) DealDamage(Identity, selfHarm, false, "전쟁", true);
            if (GameEnded) { Ui.Refresh(); return; }
            Card mine = W74DiscardTopOfDeck("전쟁");
            int dmg = mine != null && mine.Def != null ? Math.Max(0, mine.Def.Cost) : 0;
            if (dmg > 0)
            {
                Card t = PickEnemy($"전쟁 — 피해 {dmg}");
                if (t != null)
                {
                    Say($"전쟁: {t.Name}에게 피해 {dmg}점");
                    DealDamage(t, dmg, false, "전쟁", true);
                }
            }
            else Say("전쟁: 버린 카드의 비용이 0이라 피해가 없습니다.");
            Ui.Refresh();
        }

        // ══════════════════════════════════════════════ 드레드풀 · Pool 조우

        /// <summary>44038 드레드풀 — 격파될 때 이 카드를 격파한 플레이어에게 뒷면 조우 카드로 준다.</summary>
        public void W74DreadpoolDefeat(Card minion = null)
        {
            PlayerState defeater = LastMinionDefeatCredit ?? Active;
            if (minion != null)
            {
                EncounterDiscard.Remove(minion);
                ResetCard(minion);
                minion.Zone = Zone.SetAside;
                W97DealFacedownEncounter(defeater, minion);
            }
            else Wave3GiveFacedownEncounter(defeater, "드레드풀");
            Say($"드레드풀: 그를 격파한 {defeater.Label}에게 이 카드를 뒷면 조우 카드로 줍니다.");
        }

        /// <summary>44039 무서운 짓 — 'Pool 카드를 조종하는 플레이어 1명당 위협 2.</summary>
        public void W74DreadfulDeeds(Card scheme)
        {
            if (scheme == null) return;
            int players = Players.Count(p => p != null && !p.Defeated &&
                (p.Play.Any(c => c.Def != null && c.Def.Faction == Faction.Pool) ||
                 SideSchemes.Any(c => c != null && c.Owner == p && c.Def != null && c.Def.Faction == Faction.Pool) ||
                 (p.Identity != null && p.Identity.Attachments.Any(c => c.Def != null && c.Def.Faction == Faction.Pool)) ||
                 p.Play.SelectMany(c => c.Attachments).Any(c => c.Def != null && c.Def.Faction == Faction.Pool && c.Owner == p) ||
                 Enemies.SelectMany(c => c.Attachments).Any(c => c.Def != null && c.Def.Faction == Faction.Pool && c.Owner == p)));
            // 구간42 E13 — 플레이어 부가 음모(44024 등)도 조종하는 'Pool 카드다.
            int add = 2 * players;
            if (add > 0)
            {
                PlaceThreat(scheme, add, "무서운 짓");
                Say($"무서운 짓: 'Pool 카드를 쓰는 플레이어 {players}명 — 위협 +{add} (위협 {scheme.Threat})");
            }
            else Say("무서운 짓: 'Pool 카드를 쓰는 플레이어가 없어 위협이 늘지 않습니다.");
            Ui.Refresh();
        }

        /// <summary>44042 메타 살의 — 데드풀 군단 캐릭터에게 피해 2(드레드풀이 있으면 3).</summary>
        public void W74MetacidalTendencies()
        {
            bool dread = Minions.Any(m => m.Def != null && m.Def.Code == "44038") || Villain != null && Villain.Def != null && Villain.Def.Code == "44038";
            int dmg = dread ? 3 : 2;
            var targets = new List<Card>();
            foreach (PlayerState q in PlayersInPlayerOrder().Where(x => x != null && !x.Defeated))
            {
                if (q.Identity != null && q.Form == Form.Hero && HasTrait(q.Identity, "Deadpool Corps")) targets.Add(q.Identity);
                targets.AddRange(q.Play.Where(c => c.Def != null && c.Def.Kind == CardType.Ally && HasTrait(c, "Deadpool Corps")));   // 구간42 A7 — 캐릭터만
            }
            targets.AddRange(Minions.Where(m => m.Def != null && HasTrait(m, "Deadpool Corps")));
            int dealt = 0;
            foreach (Card t in targets.Distinct().ToList())
            {
                if (GameEnded) break;
                Say($"메타 살의: {t.Name}([[데드풀 군단]])에게 피해 {dmg}점");
                dealt += DealDamage(t, dmg, false, "메타 살의", true);
            }
            if (dealt == 0)
            {
                PlaceAccelerationTokenOnMain("메타 살의",
                    () => Say($"메타 살의: 피해가 전혀 들어가지 않아 메인 음모에 가속 토큰 1개 (가속 {MainAccel})"));
            }
            Ui.Refresh();
        }

        /// <summary>44041 '풀'화 — 비용이 가장 높은 동료에게 장착, 조종자와 교전, 텍스트 무효·결과 피해 없음.</summary>
        public bool W74AttachPoolIzed(Card card)
        {
            if (card == null) return false;
            var cands = Players.Where(q => q != null && !q.Defeated).SelectMany(q => q.Play)
                .Where(c => c.Def != null && c.Def.Kind == CardType.Ally && !c.AsMinion && !MtsCannotHaveEncounterAttached(c) &&
                                        !c.Attachments.Any(a => a.Def != null && a.Def.Code == "44041")).ToList();
            if (cands.Count == 0)
            {
                Surge("'풀'화");
                ToEncounterDiscard(card);   // 구간42 E6 — 쇄도만 얻고 버려진다(빌런 장착 아님)
                Say("'풀'화: 붙일 동료가 없어 쇄도를 얻고 이 카드를 버립니다.");
                Ui.Refresh();
                return true;
            }
            int max = cands.Max(c => c.Def.Cost);
            var top = cands.Where(c => c.Def.Cost == max).ToList();
            Card host = top.Count == 1 ? top[0] : PickCharacter("'풀'화 — 장착할 동료", top, true);
            if (host == null) host = top[0];
            PlayerState controller = Players.FirstOrDefault(q => q != null && q.Play.Contains(host)) ?? Active;
            V35TurnAllyIntoMinion(host, card, "'Pool", controller, "'풀'화");
            Say($"'풀'화: 비용이 가장 높은 동료 {Josa.QIga(host.Name)} [[Pool]] 하수인이 되어 조종자와 교전합니다. (암약 = 인쇄 저지, 본문 무효)");
            Ui.Refresh();
            return true;
        }

        /// <summary>44035 타불라 라사 16 — 일상 행동: [mental][mental] 소비 → 버린다.</summary>
        public void W74TabulaRasaAction(Card card)
        {
            if (card == null) return;
            if (!RequirePlayerPhase()) return;
            if (Form != Form.AlterEgo) { Say("타불라 라사 16은 일상 행동입니다."); Ui.Sound(SoundKind.Deny); return; }
            var options = BuildPaymentOptions(null).Where(o => o.Type == "mental" || o.Type == "wild").ToList();
            var req = new PaymentRequest
            {
                Title = "타불라 라사 16",
                Message = "[mental] 자원 2개를 소비해 이 카드를 버립니다.",
                Card = card.Def,
                Cost = 2,
                RequireMix = "mm",
                CancelLabel = "취소"
            };
            req.Options.AddRange(options);
            PaymentResult pay = Pay(req);
            if (pay == null || pay.Cancelled) return;
            ApplyPayment(pay, 2);
            if (card.Host != null) card.Host.Attachments.Remove(card);
            card.Host = null;
            ToEncounterDiscard(card);
            Say("타불라 라사 16: 버립니다.");
            RecalcIdentity();
            Ui.Refresh();
        }

        /// <summary>44051 기습 — 장착된 부가 음모가 격파될 때 난입: [[정예]] 아닌 하수인 1명을 버린다.</summary>
        public void W74AmbushOnSchemeDefeated(Card scheme)
        {
            if (GameEnded || scheme == null) return;
            foreach (Card amb in scheme.Attachments.Where(a => a.Def != null && a.Def.Code == "44051" && !IsTextBlanked(a)).ToList())
            {
                var cands = Minions.Where(m => m.Def != null && !HasTrait(m, "Elite")).ToList();
                if (cands.Count == 0) continue;
                var p = new ChoicePrompt
                {
                    Title = "기습",
                    Message = $"{Josa.QIga(scheme.Name)} 격파됩니다. [[정예]]가 아닌 하수인 1명을 버릴까요?",
                    PreviewCode = "44051",
                    Mode = ChoiceMode.Interrupt,
                    CancelLabel = "넘어간다"
                };
                p.Add("난입 사용 — 하수인 버리기");
                if (Choose(p) != 0) continue;
                Card t = cands.Count == 1 ? cands[0] : PickCharacter("기습 — 버릴 하수인", cands);
                if (t == null) continue;
                if (W65PsionicShieldSave(t)) continue;   // 항목10 — 버림 대신 치료
                Minions.Remove(t);
                foreach (Card att in t.Attachments.ToList()) { t.Attachments.Remove(att); ToEncounterDiscard(att); }
                t.EngagedWith = null;
                ToEncounterDiscard(t);
                Say($"기습: {Josa.Eul(t.Name)} 버립니다. (격파가 아님)");
            }
        }

        /// <summary>44040 재생 방지 광선 — 드레드풀(없으면 빌런)에게 장착.</summary>
        public bool W74AttachAntiRegenRay(Card card)
        {
            if (card == null) return false;
            Card dread = Minions.FirstOrDefault(m => m.Def != null && m.Def.Code == "44038");
            Card host = dread ?? Villain;
            if (host == null) return false;
            card.Zone = Zone.Play;
            card.Host = host;
            host.Attachments.Add(card);
            Say($"재생 방지 광선: '{host.Name}'에게 장착합니다.");
            Ui.Refresh();
            return true;
        }

        /// <summary>44040 재생 방지 광선 — 히어로 행동: [energy][mental][physical] → 내 아이덴티티로.</summary>
        public void W74AntiRegenRayAction(Card card)
        {
            if (card == null || card.Host == null) return;
            if (!RequirePlayerPhase()) return;
            if (Form != Form.Hero) { Say("재생 방지 광선은 히어로 행동입니다."); Ui.Sound(SoundKind.Deny); return; }
            var options = BuildPaymentOptions(null).ToList();
            var req = new PaymentRequest
            {
                Title = "재생 방지 광선",
                Message = "[energy][mental][physical] 자원을 소비해 이 카드를 당신의 아이덴티티에게 옮깁니다.",
                Card = card.Def,
                Cost = 3,
                RequireMix = "emp",
                CancelLabel = "취소"
            };
            req.Options.AddRange(options);
            PaymentResult pay = Pay(req);
            if (pay == null || pay.Cancelled) return;
            ApplyPayment(pay, 3);
            card.Host.Attachments.Remove(card);
            card.Host = Identity;
            Identity.Attachments.Add(card);
            Say("재생 방지 광선: 아이덴티티에게 장착합니다.");
            Ui.Refresh();
        }
    }
}
