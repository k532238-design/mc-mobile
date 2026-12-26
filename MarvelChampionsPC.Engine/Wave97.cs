using System;
using System.Collections.Generic;
using System.Linq;

namespace MarvelChampionsPC.Engine
{
    /// <summary>
    /// Wave 9 — 팔콘 영웅 팩(코드 53) 공용 상태·수치·반응 훅.
    /// 카드별 효과는 Wave97Cards.cs, 등록은 Cards/Handlers/Wave97Handlers.cs.
    /// 데이터는 tools/wave9_53_fragment.json 조각으로 병합한다(cards.json 직접 편집 금지 구간).
    ///
    /// ── 공용 파일 훅 호출 지점 ──
    ///  1. PlayerActions.cs 카드 플레이 뒤(W91AfterCardPlayed 옆): W97AfterCardPlayed(card, pay, controller);
    ///  2. PlayerActions.cs BuildPaymentOptions 끝: W97AddResourceOptions(opts, playing);
    ///     ApplyPayment 자원 사용: source "w97flock"/"w97reserve" → W97ResourceUsed(o.Card, o.Source);
    ///     ComputeCost 할인: c -= W97CostReduction(def);
    ///  3. PlayerActions.cs HeroSpecial/AlterEgoSpecial: if (W97HeroSpecial()) return; / W97AlterEgoSpecial
    ///  4. PlayerActions.cs 히어로 기본 공격/저지 수치: atkValue += W97BattlefieldBonus("공격"); 등
    ///     VillainPhase.cs 기본 방어 수치: defense += W97BattlefieldBonus("방어");
    ///  5. PlayerActions.cs 동료 공격 뒤: W97AfterAllyAttack(ally, target);
    ///     동료 저지 수치: thw += W97MistyThwartBonus(ally);
    ///  6. Game.cs DealDamage 강인함 뒤: amount = W97InterceptDamage(target, amount, source);
    ///     Game.cs ConsequentialDamage 강인함 뒤: amount = W97WingmanPrevent(ally, amount);
    ///  7. Game.cs VillainAtk: v += W97TechPacAtkBonus(Villain);
    ///     VillainPhase.cs 하수인 공격력: atk += W97TechPacAtkBonus(minion);
    ///  8. VillainPhase.cs DrawBoostCards 초기 부스트를 뽑은 직후: W97OfferUpUpAway(kind);
    ///     RunVillainPhase 시작: W97VillainPhaseBegin();
    ///     방어 후보/소진: W97FalconNoExhaustDefend(Active) — 적의 사격 유도(53011)
    ///     MinionActivation 뒤: if (SmMinionActivationProceeded) W97AfterMinionActivation(minion);
    ///     DealEncounterCards 배분 지점: W97OfferReconPrevent(player)
    ///  9. Wave3Hero.cs Wave3GiveFacedownEncounter 맨 앞: W97OfferReconPrevent(p)면 받지 않는다.
    /// 10. Encounter.cs ResolveObligation: if (W97ResolveObligation(c)) { Ui.Refresh(); return; }
    ///     AttachToVillain 맨 앞: if (W97RedirectTechToFixer(c)) return;
    /// 11. 재판 별칭: 아담 워록 53014(Wave3Hero), 클라우드 9 53016(핸들러 속성),
    ///     트리스켈리온 53022(Players.AllyLimit), 비행의 힘 53028(결제 옵션)
    /// 12. Core.cs PackOwner "53"→"falcon" · Ui/Menu.cs PackNameKo "falcon" ·
    ///     Game.cs TraitNameKo: Serpent Society→서펜트 소사이어티, Agent of Atlas→아틀라스 요원 ·
    ///     HasTrait [[비행]] 장착 목록에 제트 팩(53039) 추가
    /// 13. 윙맨(53024) 장착: CardLookupTables HostPicks + PlayerActions needsHost/동료 필터
    /// </summary>
    public sealed partial class Game
    {
        // ══════════════════════════════════════════════ 아이덴티티 판정

        public bool W97IsFalcon(PlayerState p)
        {
            return p != null && p.HeroDef != null && p.HeroDef.Code == "53001a";
        }

        public PlayerState W97FalconPlayer()
        {
            return Players.FirstOrDefault(p => p != null && !p.Defeated && W97IsFalcon(p));
        }

        /// <summary>
        /// 구간52 A1 — 팔콘(53001a) 정적 능력: 플레이어 단계 동안 조우 덱 맨 위를
        /// 앞면으로 공개한다. 히어로 형태이고 본문이 무효가 아닐 때만.
        /// PC 배지·모바일 스냅샷이 이 판정으로 맨 위 카드를 보여 준다.
        /// </summary>
        public bool W97EncounterTopFaceUp()
        {
            if (Phase != Phase.Player || EncounterDeck.Count == 0) return false;
            PlayerState falcon = W97FalconPlayer();
            return falcon != null && falcon.Form == Form.Hero &&
                   falcon.Identity != null && !IsTextBlanked(falcon.Identity);
        }

        /// <summary>부스트 영역 아이콘 인쇄값 — 인쇄 [boost] + ★ 1개(표시·미리보기용).
        /// 구간14 재검수 A — ★ 판정은 HasStarBoostIcon 통일, 실제 세기는
        /// CountBoostAreaIcons로 보정까지 적용한다.</summary>
        public int W97BoostIcons(Card c)
        {
            if (c == null || c.Def == null) return 0;
            return Math.Max(0, c.Def.Boost) + (HasStarBoostIcon(c.Def) ? 1 : 0);
        }

        /// <summary>
        /// 조우 덱 맨 위 카드를 버리고 그 카드를 돌려준다.
        /// 서펜트 솔루션스(53031) 강제 반응 — 버린 카드가 [[서펜트 소사이어티]] 하수인이면
        /// 선 플레이어에게 뒷면 조우 카드로 준다(버린 더미에 남지 않는다).
        /// </summary>
        public Card W97DiscardTopEncounter(string source)
        {
            Card top = TopEncounter();
            if (top == null)
            {
                Say(source + ": 조우 덱이 비어 버릴 카드가 없습니다.");
                return null;
            }
            Say(source + ": 조우 덱 맨 위 '" + Josa.QEul(top.Name) + " 버립니다. (부스트 아이콘 " +
                W97BoostIcons(top) + "개)");
            if (W97SerpentSolutionsDivert(top)) { Ui.Refresh(); return top; }
            ToEncounterDiscard(top);
            Ui.Refresh();
            return top;
        }

        /// <summary>
        /// 구간53 A2 — 서펜트 솔루션스(53031) 강제 반응 공용 훅. 조우 덱 맨 위에서
        /// 버려진 카드가 [[서펜트 소사이어티]] 하수인이면 선 플레이어에게 뒷면
        /// 조우 카드로 주고 true를 돌려준다(버린 더미에 남지 않는다). 버리기
        /// 경로는 전부 이 훅을 거쳐야 한다 — DiscardEncounterUntil의 버리는
        /// 카드와, "버려질 때까지" 효과에서 버려진 것으로 치는 찾는 카드 포함.
        /// 공중 정찰로 받지 않으면 false(호출부가 버린 더미로 보낸다).
        /// </summary>
        public bool W97SerpentSolutionsDivert(Card top)
        {
            if (top == null || top.Def == null) return false;
            Card scheme = SideSchemes.FirstOrDefault(s => s.Def != null && s.Def.Code == "53031" &&
                                                           !IsTextBlanked(s));
            if (scheme == null || top.Def.Kind != CardType.Minion ||
                !HasTrait(top, "Serpent Society"))
                return false;
            PlayerState first = Players[Math.Max(0, Math.Min(Players.Count - 1, FirstPlayerIndex))];
            if (first != null && !first.Defeated && !W97OfferReconPrevent(first))
            {
                top.Zone = Zone.SetAside;
                top.FaceDown = true;
                first.FacedownEncounters.Add(top);
                Say("서펜트 솔루션스: 버려진 " + Josa.Eul(top.Name) + " 선 플레이어(" + first.Label +
                    ")에게 뒷면 조우 카드로 줍니다.");
                return true;
            }
            Say("서펜트 솔루션스: 공중 정찰로 뒷면 조우 카드를 받지 않아 " + Josa.Eun(top.Name) + " 버린 더미로 갑니다.");
            return false;
        }

        // ══════════════════════════════════════════════ 팔콘 히어로 능력

        /// <summary>
        /// 매의 눈(53001a) — [[비행]] 카드를 플레이한 뒤 선택 반응.
        /// 비행 편대(53020) 반응과 같은 순간에 격발하면 조종자가 순서를 정한다.
        /// 발톱 와이어(53012)는 매의 눈 해결 직후에 제시한다.
        /// </summary>
        public void W97AfterCardPlayed(Card card, PaymentResult pay, PlayerState controller)
        {
            if (card == null || card.Def == null || GameEnded) return;
            PlayerState owner = controller ?? Active;
            if (owner == null || owner.Defeated) return;
            if (!HasTrait(card, "Aerial")) return;

            bool eagle = W97IsFalcon(owner) && owner.Form == Form.Hero &&
                         !IsTextBlanked(owner.Identity);
            Card squadron = owner.Play.FirstOrDefault(c => c.Def != null && c.Def.Code == "53020" &&
                                                           !c.Exhausted && !IsTextBlanked(c) &&
                                                           W97FlightSquadronActive(owner));
            bool squad = squadron != null &&
                         owner.Play.Any(c => c.Def != null && c.Def.Kind == CardType.Ally);
            if (!eagle && !squad) return;

            using (As(owner))
            {
                if (eagle && squad)
                {
                    var p = new ChoicePrompt
                    {
                        Title = "반응 순서",
                        Message = "[[비행]] 카드를 플레이했습니다. 매의 눈과 비행 편대 중 먼저 해결할 반응을 정하세요.",
                        PreviewCode = "53001a",
                        CancelLabel = "둘 다 쓰지 않는다"
                    };
                    p.Add("매의 눈 먼저 — 조우 덱 맨 위 카드 버리기", "eagle");
                    p.Add("비행 편대 먼저 — 동료 하나 준비시키기", "squad");
                    int i = Choose(p);
                    if (i < 0 || i >= p.Options.Count) return;
                    if ((string)p.Options[i].Tag == "eagle")
                    {
                        W97OfferEagleEyed(owner);
                        if (!GameEnded) W97OfferFlightSquadron(owner, squadron);
                    }
                    else
                    {
                        W97OfferFlightSquadron(owner, squadron);
                        if (!GameEnded) W97OfferEagleEyed(owner);
                    }
                }
                else if (eagle) W97OfferEagleEyed(owner);
                else W97OfferFlightSquadron(owner, squadron);
            }
        }

        private void W97OfferEagleEyed(PlayerState owner)
        {
            var p = new ChoicePrompt
            {
                Title = "매의 눈",
                Message = "[[비행]] 카드를 플레이했습니다. 조우 덱 맨 위 카드를 버릴까요?",
                PreviewCode = "53001a",
                CancelLabel = "넘어간다"
            };
            p.Add("버린다");
            p.Add("넘어간다");
            if (Choose(p) != 0) return;
            Card discarded = W97DiscardTopEncounter("매의 눈");
            if (discarded == null || GameEnded) return;
            W97OfferTalonLine(owner, discarded);
        }

        /// <summary>발톱 와이어(53012) — 매의 눈으로 버린 카드의 아이콘 1개마다 준비/기절 선택.</summary>
        private void W97OfferTalonLine(PlayerState owner, Card discarded)
        {
            Card talon = owner.Play.FirstOrDefault(c => c.Def != null && c.Def.Code == "53012" &&
                                                         !IsTextBlanked(c));
            if (talon == null) return;
            int icons = CountBoostAreaIcons(discarded);   // 구간14 재검수 A
            var p = new ChoicePrompt
            {
                Title = "발톱 와이어",
                Message = "매의 눈으로 버린 카드의 아이콘이 " + icons +
                          "개입니다. 발톱 와이어를 버려 아이콘마다 캐릭터 준비/적 기절을 고를까요?",
                PreviewCode = "53012",
                CancelLabel = "넘어간다"
            };
            p.Add("버리고 사용한다");
            p.Add("넘어간다");
            if (Choose(p) != 0) return;
            using (As(owner)) DiscardFromPlay(talon, "발톱 와이어");
            for (int i = 0; i < icons && !GameEnded; i++)
            {
                var chars = new List<Card>();
                if (owner.Identity != null && owner.Identity.Exhausted) chars.Add(owner.Identity);
                chars.AddRange(owner.Play.Where(c => c.Def != null &&
                    c.Def.Kind == CardType.Ally && c.Exhausted));
                var enemies = Enemies.Where(e => e != null && !e.Stunned).ToList();
                if (chars.Count == 0 && enemies.Count == 0)
                {
                    Say("발톱 와이어: 준비시킬 캐릭터도 기절시킬 적도 없습니다.");
                    break;
                }
                var q = new ChoicePrompt
                {
                    Title = "발톱 와이어 (" + (i + 1) + "/" + icons + ")",
                    Message = "하나를 정하세요.",
                    PreviewCode = "53012",
                    // 구간52 P1 — "for each icon … choose 1" 필수 선택이라 취소 없음.
                    CancelLabel = null
                };
                if (chars.Count > 0) q.Add("캐릭터 하나를 준비시킨다", "ready");
                if (enemies.Count > 0) q.Add("적 하나를 기절시킨다", "stun");
                int pick = Choose(q);
                if (pick < 0 || pick >= q.Options.Count) continue;
                if ((string)q.Options[pick].Tag == "ready")
                {
                    Card t = chars.Count == 1 ? chars[0]
                        : PickCharacter("발톱 와이어 — 준비시킬 캐릭터", chars, true);
                    if (t != null && TryReady(t, "발톱 와이어", owner))
                        Say("발톱 와이어: " + Josa.Eul(t.Name) + " 준비시킵니다.");
                }
                else
                {
                    Card t = enemies.Count == 1 ? enemies[0]
                        : PickCharacter("발톱 와이어 — 기절시킬 적", enemies, true);
                    if (t != null)
                    {
                        AddStatus(t, Status.Stunned, "기절");
                        Say("발톱 와이어: " + Josa.Eul(t.Name) + " 기절시킵니다.");
                    }
                }
            }
            Ui.Refresh();
        }

        /// <summary>비행 편대(53020) 동료 한도 +1 — 각 동료가 [[비행]]일 때만.</summary>
        public int W97FlightSquadronAllyLimit(PlayerState owner)
        {
            if (owner == null) return 0;
            bool has = owner.Play.Any(c => c.Def != null && c.Def.Code == "53020" &&
                                           !IsTextBlanked(c));
            return has && W97FlightSquadronActive(owner) ? 1 : 0;
        }

        /// <summary>비행 편대(53020) 조건 — 조종하는 각 동료가 [[비행]] (동료가 없으면 참).</summary>
        public bool W97FlightSquadronActive(PlayerState owner)
        {
            if (owner == null) return false;
            return owner.Play.Where(c => c.Def != null && c.Def.Kind == CardType.Ally)
                             .All(c => HasTrait(c, "Aerial"));
        }

        private void W97OfferFlightSquadron(PlayerState owner, Card squadron)
        {
            if (squadron == null || squadron.Exhausted || IsTextBlanked(squadron)) return;
            var allies = owner.Play.Where(c => c.Def != null && c.Def.Kind == CardType.Ally &&
                                               c.Exhausted).ToList();
            if (allies.Count == 0) return;
            var p = new ChoicePrompt
            {
                Title = "비행 편대",
                Message = "[[비행]] 카드를 플레이했습니다. 비행 편대를 소진해 동료 하나를 준비시킬까요?",
                PreviewCode = "53020",
                CancelLabel = "넘어간다"
            };
            p.Add("소진하고 준비시킨다");
            p.Add("넘어간다");
            if (Choose(p) != 0) return;
            Card t = allies.Count == 1 ? allies[0]
                : PickCharacter("비행 편대 — 준비시킬 동료", allies);
            if (t == null) return;
            squadron.Exhausted = true;
            if (TryReady(t, "비행 편대", owner))
                Say("비행 편대: " + Josa.Eul(t.Name) + " 준비시킵니다.");
            Ui.Refresh();
        }

        /// <summary>샘 윌슨(53001b) 같은 깃털의 새들 — 일상 행동(라운드당 1회).</summary>
        public bool W97AlterEgoSpecial()
        {
            if (!W97IsFalcon(Active)) return false;
            if (Form != Form.AlterEgo)
            {
                Say("같은 깃털의 새들은 일상 형태에서만 사용할 수 있습니다.");
                Ui.Sound(SoundKind.Deny);
                return true;
            }
            if (!LimitUsage.CanUse(Cards.LimitRegistry.ForAbility("53001b", "birds-of-a-feather"),
                                   Identity, Active))
            {
                Say("같은 깃털의 새들은 라운드당 1회만 사용할 수 있습니다.");
                Ui.Sound(SoundKind.Deny);
                return true;
            }
            var birds = Deck.Concat(Discard)
                .Where(c => c != null && c.Def != null && HasTrait(c, "Bird"))
                .ToList();
            if (Hand.Count == 0)
            {
                Say("같은 깃털의 새들: 버릴 카드가 손에 없습니다.");
                Ui.Sound(SoundKind.Bad);
                return true;
            }
            if (birds.Count == 0)
            {
                Say("같은 깃털의 새들: 덱과 버린 더미에 [[새]] 카드가 없습니다.");
                Ui.Sound(SoundKind.Bad);
                return true;
            }
            Card lost = Hand.Count == 1 ? Hand[0]
                : PickCharacter("같은 깃털의 새들 — 버릴 카드", Hand.ToList());
            if (lost == null) return true;
            DiscardFromHand(lost, "같은 깃털의 새들");
            LimitUsage.TryConsume(Cards.LimitRegistry.ForAbility("53001b", "birds-of-a-feather"),
                                  Identity, Active);
            birds = Deck.Concat(Discard)
                .Where(c => c != null && c.Def != null && HasTrait(c, "Bird"))
                .ToList();
            Card found = birds.Count == 1 ? birds[0]
                : PickCharacter("같은 깃털의 새들 — 손에 넣을 [[새]] 카드", birds);
            if (found != null)
            {
                Deck.Remove(found);
                Discard.Remove(found);
                ResetCard(found);
                found.Zone = Zone.Hand;
                EnterHand(Active, found);
                Say("같은 깃털의 새들: " + Josa.Eul(found.Name) + " 손에 넣습니다. (덱을 섞습니다)");
            }
            Shuffle(Deck);
            Ui.Refresh();
            return true;
        }

        /// <summary>팔콘 히어로 면에는 직접 발동하는 행동이 없다(매의 눈은 반응).</summary>
        public bool W97HeroSpecial()
        {
            if (!W97IsFalcon(Active)) return false;
            Say("팔콘은 직접 발동하는 히어로 행동이 없습니다. (매의 눈은 [[비행]] 카드를 플레이한 뒤의 반응입니다)");
            return true;
        }

        // ══════════════════════════════════════════════ 자원 · 비용

        /// <summary>
        /// 팔콘의 무리(53006) — 새 카운터 1개로 [[비행]] 카드용 [energy] (카드당 1회: 옵션 1개만).
        /// 자원 비축(53021) — 끼워 넣은 자원 카드를 아무 플레이어나 손에 있는 것처럼 소비.
        /// </summary>
        public void W97AddResourceOptions(List<ResourceOption> opts, Card playing)
        {
            if (opts == null || GameEnded) return;
            if (playing != null && playing.Def != null && HasTrait(playing, "Aerial"))
            {
                // 구간52 P6 — "Limit once per card": 사본마다 1회씩이라 사본 수만큼 선택지를 낸다.
                foreach (Card flock in Play.Where(c => c.Def != null && c.Def.Code == "53006" &&
                                                      c.Counters > 0 && !IsTextBlanked(c)).ToList())
                    opts.Add(new ResourceOption
                    {
                        Id = "w97flock:" + flock.Uid,
                        Label = "팔콘의 무리 (새 카운터 1개 → [energy] 1 · [[비행]] 전용)",
                        Type = "energy",
                        Value = 1,
                        Card = flock,
                        Source = "w97flock"
                    });
            }
            foreach (PlayerState pl in PlayersInPlayerOrder())
            {
                if (pl == null || pl.Defeated) continue;
                foreach (Card reserve in pl.Play.Where(c => c.Def != null && c.Def.Code == "53021" &&
                                                            !IsTextBlanked(c)).ToList())
                {
                    Card tucked = reserve.Attachments.FirstOrDefault(a => a != null && a.Def != null &&
                        a.Def.Kind == CardType.Resource);
                    if (tucked == null) continue;
                    foreach (string type in tucked.Def.Res.Distinct())
                    {
                        int value = tucked.Def.Res.Count(r => r == type);
                        if (tucked.Def.Code == "53028" && playing != null && playing.Def != null &&
                            HasTrait(playing, "Aerial")) value *= 2;
                        opts.Add(new ResourceOption
                        {
                            Id = "w97reserve:" + tucked.Uid + ":" + type,
                            Label = "자원 비축의 " + tucked.Name + " (" + type + " " + value + ")",
                            Type = type,
                            Value = value,
                            Card = tucked,
                            Source = "w97reserve"
                        });
                    }
                }
            }
        }

        public void W97ResourceUsed(Card c, string source)
        {
            if (c == null) return;
            if (source == "w97flock")
            {
                c.Counters = Math.Max(0, c.Counters - 1);
                Say("팔콘의 무리: 새 카운터 1개를 제거해 [energy] 자원 1개를 생성합니다. (남은 카운터 " +
                    c.Counters + ")");
                if (c.Counters <= 0) DiscardFromPlay(c, "팔콘의 무리");
                Ui.Refresh();
            }
            else if (source == "w97reserve")
            {
                Card host = c.Host;
                if (host != null) host.Attachments.Remove(c);
                c.Host = null;
                PlayerState owner = c.Owner ?? Active;
                ResetCard(c);
                c.Zone = Zone.Discard;
                if (owner != null && !owner.Discard.Contains(c)) owner.Discard.Add(c);
                Say("자원 비축: 끼워 넣었던 " + Josa.Eul(c.Name) + " 자원으로 소비합니다.");
                Ui.Refresh();
            }
        }

        // 급식소(53007) — 이번 단계 다음 동료/서포트 비용 -2 (플레이어별 누적, 단계 종료 시 소멸)
        public readonly Dictionary<PlayerState, int> W97SoupDiscount = new Dictionary<PlayerState, int>();

        public int W97CostReduction(CardDef def)
        {
            if (def == null || Active == null) return 0;
            if (def.Kind != CardType.Ally && def.Kind != CardType.Support) return 0;
            int n;
            return W97SoupDiscount.TryGetValue(Active, out n) ? n : 0;
        }

        /// <summary>급식소 할인은 동료/서포트를 실제로 플레이하면 소모된다(카드 플레이 뒤 훅에서 호출).</summary>
        public void W97ConsumeSoupDiscount(Card card, PlayerState owner)
        {
            if (card == null || card.Def == null || owner == null) return;
            if (card.Def.Kind != CardType.Ally && card.Def.Kind != CardType.Support) return;
            if (W97SoupDiscount.ContainsKey(owner) && W97SoupDiscount[owner] > 0)
            {
                Say("급식소: 다음 동료/서포트 비용 -" + W97SoupDiscount[owner] + " 할인을 적용했습니다.");
                W97SoupDiscount[owner] = 0;
            }
        }

        // ══════════════════════════════════════════════ 피해 난입

        /// <summary>
        /// 피해 받기 직전 난입 — 강인함이 먼저 막은 뒤(DealDamage에서 호출) 제시한다.
        /// 공중 대피(53008) · 비브라늄 미세 직조(53013) · 작전 통제실(53037) · 제트 팩(53039, 강제).
        /// </summary>
        public int W97InterceptDamage(Card target, int amount, string source)
        {
            if (target == null || amount <= 0 || GameEnded) return amount;

            // 제트 팩(53039) 강제 난입 — 장착된 적이 피해 3점 이상을 받으려 하면 전부 방지하고 버린다.
            if (Enemies.Contains(target) && amount >= 3)
            {
                Card jet = target.Attachments.FirstOrDefault(a => a.Def != null &&
                    a.Def.Code == "53039" && !IsTextBlanked(a));
                if (jet != null)
                {
                    target.Attachments.Remove(jet);
                    jet.Host = null;
                    ToEncounterDiscard(jet);
                    Say("제트 팩: " + Josa.Iga(target.Name) + " 받을 피해 " + amount +
                        "점을 모두 방지하고 제트 팩을 버립니다.");
                    Ui.Refresh();
                    return 0;
                }
            }

            bool friendly = Players.Any(p => p != null && p.Identity == target) ||
                            AllPlay.Any(c => c == target && c.Def != null &&
                                             c.Def.Kind == CardType.Ally);
            if (!friendly) return amount;
            PlayerState targetOwner = Players.FirstOrDefault(p => p != null && p.Identity == target)
                                      ?? ControllerOf(target);

            // 공중 대피(53008) — 팔콘 조종자의 준비 카드. 다른 아군 캐릭터의 피해만.
            PlayerState falcon = W97FalconPlayer();
            if (falcon != null && falcon.Form == Form.Hero && target != falcon.Identity)
            {
                Card evac = falcon.Play.FirstOrDefault(c => c.Def != null && c.Def.Code == "53008" &&
                                                            !IsTextBlanked(c));
                if (evac != null)
                {
                    using (As(falcon))
                    {
                        var p = new ChoicePrompt
                        {
                            Title = "공중 대피",
                            Message = Josa.Iga(target.Name) + " 피해 " + amount +
                                      "점을 받으려 합니다. 공중 대피를 버려 모두 방지하고 일상 형태로 전환할까요?",
                            PreviewCode = "53008",
                            Mode = ChoiceMode.Interrupt,
                            CancelLabel = "넘어간다"
                        };
                        p.Add("버리고 피해 모두 방지 + 일상 전환");
                        p.Add("그냥 받는다");
                        if (Choose(p) == 0)
                        {
                            DiscardFromPlay(evac, "공중 대피");
                            Say("공중 대피: " + target.Name + "의 피해 " + amount + "점을 모두 방지합니다.");
                            if (falcon.Form == Form.Hero) ChangeFormByEffect();
                            if (targetOwner != null && target == targetOwner.Identity &&
                                targetOwner.Form == Form.Hero && targetOwner != falcon)
                                using (As(targetOwner)) ChangeFormByEffect();
                            AfterPreparationTriggered(evac, falcon);   // 구간10 근사1
                            Ui.Refresh();
                            return 0;
                        }
                    }
                }
            }

            // 비브라늄 미세 직조(53013) — 팔콘이 받을 피해 1점 방지 + 적에게 피해 1점.
            if (falcon != null && falcon.Form == Form.Hero && target == falcon.Identity)
            {
                Card weave = falcon.Play.FirstOrDefault(c => c.Def != null && c.Def.Code == "53013" &&
                                                             !c.Exhausted && !IsTextBlanked(c));
                if (weave != null && Enemies.Any())
                {
                    using (As(falcon))
                    {
                        var p = new ChoicePrompt
                        {
                            Title = "비브라늄 미세 직조",
                            Message = "팔콘이 피해 " + amount +
                                      "점을 받으려 합니다. 소진해 1점을 방지하고 적 하나에게 피해 1점을 줄까요?",
                            PreviewCode = "53013",
                            Mode = ChoiceMode.Interrupt,
                            CancelLabel = "넘어간다"
                        };
                        p.Add("소진하고 피해 1 방지 + 적에게 피해 1");
                        p.Add("그냥 받는다");
                        if (Choose(p) == 0)
                        {
                            weave.Exhausted = true;
                            amount = Math.Max(0, amount - 1);
                            Say("비브라늄 미세 직조: 피해 1점을 방지합니다. (남은 피해 " + amount + ")");
                            Card enemy = PickEnemy("비브라늄 미세 직조 — 피해 1점을 줄 적",
                                                   true, true, true);
                            if (enemy != null) DealDamage(enemy, 1, false, "비브라늄 미세 직조");
                            if (amount <= 0) { Ui.Refresh(); return 0; }
                        }
                    }
                }
            }

            // 작전 통제실(53037) — 방어 중인 아군 캐릭터의 피해 1점 방지 + 위협 1 제거.
            if (LastDefendingCharacter != null && target == LastDefendingCharacter && amount > 0)
            {
                // 구간52 A4 — 작전 통제실 사본마다 각각 난입할 수 있다(첫 사본 뒤 break 금지).
                foreach (PlayerState pl in PlayersInPlayerOrder().Where(x => x != null && !x.Defeated).ToList())
                {
                  foreach (Card ops in pl.Play.Where(c => c.Def != null && c.Def.Code == "53037" &&
                                                           c.Counters > 0 && !IsTextBlanked(c)).ToList())
                  {
                    if (amount <= 0 || GameEnded) break;
                    if (!pl.Play.Contains(ops) || ops.Counters <= 0 || IsTextBlanked(ops)) continue;
                    using (As(pl))
                    {
                        var p = new ChoicePrompt
                        {
                            Title = "작전 통제실",
                            Message = Josa.Iga(target.Name) + " 방어 중 피해 " + amount +
                                      "점을 받으려 합니다. 경보 카운터 1개를 제거해 1점을 방지하고 위협 1을 제거할까요?",
                            PreviewCode = "53037",
                            Mode = ChoiceMode.Interrupt,
                            CancelLabel = "넘어간다"
                        };
                        p.Add("카운터 제거 — 피해 1 방지 + 위협 1 제거");
                        p.Add("그냥 받는다");
                        if (Choose(p) == 0)
                        {
                            ops.Counters--;
                            amount = Math.Max(0, amount - 1);
                            Say("작전 통제실: 피해 1점을 방지합니다. (남은 경보 카운터 " +
                                ops.Counters + ")");
                            Card scheme = PickSchemeForThreatRemoval(1);
                            if (scheme != null) RemoveThreat(scheme, 1, "작전 통제실",
                                                             ThreatRemovalSource.Direct);
                            if (ops.Counters <= 0) DiscardFromPlay(ops, "작전 통제실");
                            if (amount <= 0) { Ui.Refresh(); return 0; }
                        }
                    }
                  }
                }
            }
            return amount;
        }

        /// <summary>윙맨(53024) — 다른 [[비행]] 동료의 결과 피해 1점 방지(장착 동료 소진).</summary>
        public int W97WingmanPrevent(Card ally, int amount)
        {
            if (ally == null || amount <= 0 || GameEnded) return amount;
            if (!HasTrait(ally, "Aerial")) return amount;
            foreach (Card host in AllPlay.Where(c => c != ally && c.Def != null &&
                c.Def.Kind == CardType.Ally && !c.Exhausted && HasTrait(c, "Aerial") &&
                c.Attachments.Any(a => a.Def != null && a.Def.Code == "53024" &&
                                       !IsTextBlanked(a))).ToList())
            {
                // 구간52 E7 — 윙맨 호스트마다 각각 난입할 수 있다(첫 방지 뒤 break 금지).
                if (amount <= 0 || GameEnded) break;
                if (host.Exhausted || !AllPlay.Contains(host)) continue;
                PlayerState owner = ControllerOf(host) ?? Active;
                using (As(owner))
                {
                    var p = new ChoicePrompt
                    {
                        Title = "윙맨",
                        Message = Josa.Iga(ally.Name) + " 결과 피해 " + amount + "점을 받으려 합니다. " +
                                  Josa.Eul(host.Name) + " 소진해 1점을 방지할까요?",
                        PreviewCode = "53024",
                        Mode = ChoiceMode.Interrupt,
                        CancelLabel = "넘어간다"
                    };
                    p.Add(host.Name + " 소진 — 결과 피해 1 방지");
                    p.Add("그냥 받는다");
                    if (Choose(p) == 0)
                    {
                        host.Exhausted = true;
                        amount = Math.Max(0, amount - 1);
                        Say("윙맨: " + Josa.Eul(host.Name) + " 소진해 " + ally.Name +
                            "의 결과 피해 1점을 방지합니다. (남은 피해 " + amount + ")");
                    }
                }
            }
            return amount;
        }

        // ══════════════════════════════════════════════ 기본 능력 · 동료 반응

        /// <summary>전장 파악(53010) — 팔콘 기본 능력 사용 시 소진 + 조우 덱 맨 위 버리기 → 아이콘만큼 +1.</summary>
        public int W97BattlefieldBonus(string power)
        {
            PlayerState falcon = W97FalconPlayer();
            if (falcon == null || Active != falcon || falcon.Form != Form.Hero || GameEnded)
                return 0;
            Card card = falcon.Play.FirstOrDefault(c => c.Def != null && c.Def.Code == "53010" &&
                                                        !c.Exhausted && !IsTextBlanked(c));
            if (card == null) return 0;
            var p = new ChoicePrompt
            {
                Title = "전장 파악",
                Message = "팔콘이 기본 " + power + " 능력을 사용합니다. 전장 파악을 소진하고 조우 덱 맨 위 카드를 버려, 그 카드의 부스트 아이콘 1개마다 " +
                          power + " +1을 받을까요?",
                PreviewCode = "53010",
                Mode = ChoiceMode.Interrupt,
                CancelLabel = "넘어간다"
            };
            p.Add("소진하고 버린다");
            p.Add("넘어간다");
            if (Choose(p) != 0) return 0;
            card.Exhausted = true;
            Card discarded = W97DiscardTopEncounter("전장 파악");
            int icons = CountBoostAreaIcons(discarded);   // 구간14 재검수 A
            Say("전장 파악: 이번 기본 " + power + " 능력 +" + icons);
            Ui.Refresh();
            return icons;
        }

        /// <summary>미스티 나이트(53036) — 저지할 때 조우 덱 맨 위 2장 중 1장 버리고 아이콘만큼 저지 +1.</summary>
        public int W97MistyThwartBonus(Card ally)
        {
            if (ally == null || ally.Def == null || ally.Def.Code != "53036" ||
                IsTextBlanked(ally) || GameEnded) return 0;
            var top = new List<Card>();
            for (int i = 0; i < 2 && EncounterDeck.Count > 0; i++)
            {
                Card c = TopEncounter();
                if (c == null) break;
                top.Add(c);
            }
            if (top.Count == 0) return 0;
            Card discard = top.Count == 1 ? top[0]
                : PickCharacter("미스티 나이트 — 버릴 카드 (조우 덱 맨 위 2장)", top, true);
            if (discard == null) discard = top[0];
            foreach (Card c in top)
            {
                if (c == discard) continue;
                EncounterDeck.Insert(0, c);
            }
            int icons = CountBoostAreaIcons(discard);   // 구간14 재검수 A
            Say("미스티 나이트: 조우 덱 맨 위에서 '" + Josa.QEul(discard.Name) + " 버립니다. (아이콘 " +
                icons + "개 → 이번 저지 +" + icons + ")");
            Card scheme = SideSchemes.FirstOrDefault(s => s.Def != null && s.Def.Code == "53031" &&
                                                           !IsTextBlanked(s));
            if (scheme != null && discard.Def.Kind == CardType.Minion &&
                HasTrait(discard, "Serpent Society"))
            {
                PlayerState first = Players[Math.Max(0, Math.Min(Players.Count - 1, FirstPlayerIndex))];
                if (first != null && !first.Defeated && !W97OfferReconPrevent(first))
                {
                    discard.Zone = Zone.SetAside;
                    first.FacedownEncounters.Add(discard);
                    Say("서펜트 솔루션스: 버려진 " + Josa.Eul(discard.Name) + " 선 플레이어에게 뒷면 조우 카드로 줍니다.");
                    Ui.Refresh();
                    return icons;
                }
            }
            ToEncounterDiscard(discard);
            Ui.Refresh();
            return icons;
        }

        /// <summary>윈터 솔저(53035) — 공격해 적을 격파한 뒤 위협 2 제거(선택 반응).</summary>
        public void W97AfterAllyAttack(Card ally, Card target)
        {
            if (ally == null || ally.Def == null || ally.Def.Code != "53035" ||
                IsTextBlanked(ally) || GameEnded || target == null) return;
            bool defeated = target.Def.Kind == CardType.Minion
                ? !Minions.Contains(target)
                : target.Damage >= target.MaxHp;
            if (!defeated) return;
            var p = new ChoicePrompt
            {
                Title = "윈터 솔저",
                Message = "윈터 솔저가 공격해 " + Josa.Eul(target.Name) + " 격파했습니다. 음모 하나에서 위협 2를 제거할까요?",
                PreviewCode = "53035",
                CancelLabel = "넘어간다"
            };
            p.Add("위협 2 제거");
            p.Add("넘어간다");
            if (Choose(p) != 0) return;
            Card scheme = PickSchemeForThreatRemoval(2);
            if (scheme != null) RemoveThreat(scheme, 2, "윈터 솔저", ThreatRemovalSource.Direct);
        }

        /// <summary>스펙트럼(53018) 끼워 넣은 카드의 자원 종류에 따른 수치 보정.</summary>
        public int W97SpectrumBonus(Card ally, bool atk)
        {
            if (ally == null || ally.Def == null || ally.Def.Code != "53018" ||
                IsTextBlanked(ally)) return 0;
            Card tucked = ally.Attachments.FirstOrDefault(a => a != null && a.Def != null &&
                a.FaceDown && a.Def.Faction != Faction.Encounter);
            if (tucked == null) return 0;
            if (tucked.Def.Res.Contains("wild")) return 2;
            if (atk && tucked.Def.Res.Contains("physical")) return 2;
            if (!atk && tucked.Def.Res.Contains("mental")) return 2;
            return 0;
        }

        /// <summary>스펙트럼(53018) 체력 +2 — 끼워 넣은 카드가 [energy]나 [wild]일 때.</summary>
        public int W97SpectrumHpBonus(Card ally)
        {
            if (ally == null || ally.Def == null || ally.Def.Code != "53018" ||
                IsTextBlanked(ally)) return 0;
            Card tucked = ally.Attachments.FirstOrDefault(a => a != null && a.Def != null &&
                a.FaceDown && a.Def.Faction != Faction.Encounter);
            if (tucked == null) return 0;
            return tucked.Def.Res.Contains("wild") || tucked.Def.Res.Contains("energy") ? 2 : 0;
        }

        // ══════════════════════════════════════════════ 하늘 높이 · 적의 사격 유도

        /// <summary>
        /// 하늘 높이(53005) — 공격하는 적에게 뒷면 부스트 카드가 주어진 뒤의 히어로 반응(방어).
        /// 부스트 카드와 조우 덱 맨 위를 보고 교환할 수 있고, 현재 부스트 아이콘마다 1장 뽑는다.
        /// 정리 3단계 항목12 — 주어진 부스트 카드마다 제시한다. 교환 대상은 인자로 받은
        /// 그 카드이며, 보관 목록(container) 안에서 제자리 교체한다. 초기·추가 부스트는
        /// BoostCards, 하푼처럼 지연 공개 중인 추가 부스트는 나눠 둔 목록(PreDealt)이
        /// container다. 교환 뒤 현재 부스트 카드를 돌려준다(미사용·불가면 대상 그대로).
        /// </summary>
        /// <summary>근사 구조 개선 — 하늘 높이를 이미 제시한 부스트 카드(Uid).
        /// 주어진 직후(지연 공개 목록)에 제시한 카드를 공개 시점에 또 묻지 않는다.</summary>
        private readonly HashSet<string> _w97UpUpAwayOffered = new HashSet<string>();

        public Card W97OfferUpUpAway(BoostKind kind, Card targetBoost = null,
            List<Card> container = null, Card attacker = null)
        {
            if (container == null) container = BoostCards;
            if (targetBoost == null && container.Count > 0) targetBoost = container[0];
            if (kind != BoostKind.Attack || GameEnded || targetBoost == null ||
                !container.Contains(targetBoost)) return targetBoost;
            if (_w97UpUpAwayOffered.Contains(targetBoost.Uid)) return targetBoost;
            PlayerState falcon = W97FalconPlayer();
            if (falcon == null || falcon.Form != Form.Hero) return targetBoost;
            Card card = falcon.Hand.FirstOrDefault(c => c.Def != null && c.Def.Code == "53005");
            if (card == null) return targetBoost;
            _w97UpUpAwayOffered.Add(targetBoost.Uid);
            using (As(falcon))
            {
                var p = new ChoicePrompt
                {
                    Title = "하늘 높이",
                    Message = "공격하는 적에게 부스트 카드가 주어졌습니다. 하늘 높이를 사용해 부스트 카드와 조우 덱 맨 위 카드를 보고 교환할까요?",
                    PreviewCode = "53005",
                    Mode = ChoiceMode.Interrupt,
                    CancelLabel = "넘어간다"
                };
                p.Add("사용한다");
                p.Add("넘어간다");
                if (Choose(p) != 0) return targetBoost;
                falcon.Hand.Remove(card);
                ResetCard(card);
                card.Zone = Zone.Discard;
                falcon.Discard.Add(card);
                // 결정5 — (방어) 라벨: 팔콘 플레이어가 방어한 것으로 기록한다
                // (공격 대상이 다른 플레이어여도 소유자 스코프로 반응을 연다).
                // 지연 공개 중 추가 부스트(하푼)는 공격 선언 시점이라 attacker를 직접 받는다.
                MarkDefenseLabelDefended(falcon, attacker ?? BoostActivatingEnemy ?? Villain,
                    DefenseLabelTiming.CurrentOrUpcomingAttack);
                Card boost = targetBoost;
                Card top = EncounterDeck.Count > 0 ? EncounterDeck[0] : null;
                Say("하늘 높이: 부스트 카드 '" + boost.Name + "' (아이콘 " + W97BoostIcons(boost) +
                    "개)" + (top != null
                        ? " · 조우 덱 맨 위 '" + top.Name + "' (아이콘 " + W97BoostIcons(top) + "개)"
                        : " · 조우 덱이 비어 있습니다"));
                if (top != null)
                {
                    var q = new ChoicePrompt
                    {
                        Title = "하늘 높이 — 교환",
                        Message = "부스트 카드 '" + boost.Name + "'과 조우 덱 맨 위 '" + Josa.QEul(top.Name) + " 교환할까요?",
                        PreviewCode = "53005",
                        CancelLabel = "교환하지 않는다"
                    };
                    q.Add("교환한다");
                    q.Add("교환하지 않는다");
                    if (Choose(q) == 0)
                    {
                        // 보관 목록 안 제자리 교체 — BoostCards든 지연 공개 목록이든
                        // 공개·아이콘 합산이 교체된 카드를 보게 한다.
                        int idx = container.IndexOf(boost);
                        if (idx >= 0)
                        {
                            container[idx] = top;
                            EncounterDeck[0] = boost;
                            boost = top;
                            Say("하늘 높이: 두 카드를 교환합니다. 현재 부스트 카드는 '" + boost.Name + "'입니다.");
                        }
                    }
                }
                int draw = W97BoostIcons(boost);   // 구간52 P3 — "printed icon"이라 보정 없이 인쇄값만
                if (draw > 0)
                {
                    Say("하늘 높이: 현재 부스트 카드의 아이콘 " + draw + "개만큼 카드 " + draw +
                        "장을 뽑습니다.");
                    DrawToHand(draw);
                }
                // [[비행]] 카드를 플레이한 것이므로 매의 눈·비행 편대 반응도 열린다.
                W97AfterCardPlayed(card, null, falcon);
                Ui.Refresh();
                return boost;
            }
        }

        // 적의 사격 유도(53011) — 단계 끝까지 팔콘은 방어할 때 소진되지 않는다.
        public readonly HashSet<PlayerState> W97NoExhaustDefend = new HashSet<PlayerState>();

        public bool W97FalconNoExhaustDefend(PlayerState p)
        {
            return p != null && W97NoExhaustDefend.Contains(p) && p.Form == Form.Hero;
        }

        /// <summary>빌런 단계 시작 — 적의 사격 유도(53011) 히어로 반응 제시.</summary>
        public void W97VillainPhaseBegin()
        {
            W97SoupDiscount.Clear();
            PlayerState falcon = W97FalconPlayer();
            if (falcon == null || falcon.Form != Form.Hero || GameEnded) return;
            Card card = falcon.Play.FirstOrDefault(c => c.Def != null && c.Def.Code == "53011" &&
                                                        !IsTextBlanked(c));
            if (card == null) return;
            using (As(falcon))
            {
                var p = new ChoicePrompt
                {
                    Title = "적의 사격 유도",
                    Message = "빌런 단계가 시작됐습니다. 적의 사격 유도를 버려 단계가 끝날 때까지 팔콘이 방어할 때 소진되지 않게 할까요?",
                    PreviewCode = "53011",
                    CancelLabel = "넘어간다"
                };
                p.Add("버리고 사용한다");
                p.Add("넘어간다");
                if (Choose(p) != 0) return;
                DiscardFromPlay(card, "적의 사격 유도");
                W97NoExhaustDefend.Add(falcon);
                AfterPreparationTriggered(card, falcon);   // 구간10 근사1
                Say("적의 사격 유도: 이번 단계가 끝날 때까지 팔콘은 방어할 때 소진되지 않습니다.");
                Ui.Refresh();
            }
        }

        /// <summary>단계 종료 정리 — 급식소 할인·적의 사격 유도 소멸.</summary>
        public void W97EndOfPhase()
        {
            W97SoupDiscount.Clear();
            W97NoExhaustDefend.Clear();
        }

        // ══════════════════════════════════════════════ 공중 정찰

        // 공중 정찰 자신의 비용으로 주는 뒷면 조우 카드는 자기 난입으로 막지 않는다.
        public bool W97ReconSelfDeal;

        /// <summary>
        /// 공중 정찰(53009) 난입 — 플레이어가 조우 카드를 받으려 할 때 정찰 카운터 1개를
        /// 제거해 대신 막는다. 막았으면 true(카드를 주지 않는다).
        /// </summary>
        public bool W97OfferReconPrevent(PlayerState target)
        {
            if (target == null || GameEnded || W97ReconSelfDeal) return false;
            foreach (PlayerState pl in PlayersInPlayerOrder().Where(x => x != null && !x.Defeated).ToList())
            {
                Card recon = pl.Play.FirstOrDefault(c => c.Def != null && c.Def.Code == "53009" &&
                                                         c.Counters > 0 && !IsTextBlanked(c));
                if (recon == null) continue;
                using (As(pl))
                {
                    var p = new ChoicePrompt
                    {
                        Title = "공중 정찰",
                        Message = Josa.Iga(target.Label) + " 조우 카드를 받으려 합니다. 공중 정찰에서 정찰 카운터 1개를 제거해 대신 막을까요?",
                        PreviewCode = "53009",
                        Mode = ChoiceMode.Interrupt,
                        CancelLabel = "넘어간다"
                    };
                    p.Add("카운터 제거 — 조우 카드 받지 않기");
                    p.Add("그냥 받는다");
                    if (Choose(p) == 0)
                    {
                        recon.Counters--;
                        Say("공중 정찰: 정찰 카운터 1개를 제거해 " + Josa.Iga(target.Label) + " 조우 카드를 받지 않습니다. (남은 카운터 " + recon.Counters + ")");
                        Ui.Refresh();
                        return true;
                    }
                }
            }
            return false;
        }

        /// <summary>
        /// 구간52 A2 — 특정 카드를 뒷면 조우 카드로 주는 공용 경로.
        /// 공중 정찰(53009) 난입을 먼저 거치고, 막으면 그 카드는 조우 버린 더미로 간다.
        /// 덱 맨 위에서 주는 경로는 카드를 꺼내기 전에 W97OfferReconPrevent를
        /// 불러 덱에 남기는 기존 관례(Wave3GiveFacedownEncounter)를 따른다.
        /// 실제로 줬으면 true.
        /// </summary>
        public bool W97DealFacedownEncounter(PlayerState target, Card card)
        {
            if (target == null || card == null) return false;
            if (target.FacedownEncounters.Contains(card)) return true;
            if (W97OfferReconPrevent(target))
            {
                card.Host = null;
                card.FaceDown = false;
                ToEncounterDiscard(card);
                Ui.Refresh();
                return false;
            }
            target.FacedownEncounters.Add(card);
            W113OfferRobbieResponse(target, card);   // 구간63 E13 — 로비 로버트슨 반응
            return true;
        }

        // ══════════════════════════════════════════════ 네메시스 · 테크노

        /// <summary>바이퍼(53030) 강제 반응 — 활성화한 뒤 조우 덱 맨 위 5장 버리기.</summary>
        public void W97AfterMinionActivation(Card minion)
        {
            if (minion == null || minion.Def == null || minion.Def.Code != "53030" ||
                IsTextBlanked(minion) || GameEnded) return;
            Say("바이퍼: 활성화한 뒤 조우 덱 맨 위 5장을 버립니다.");
            for (int i = 0; i < 5 && !GameEnded; i++)
                if (W97DiscardTopEncounter("바이퍼") == null) break;
        }

        /// <summary>
        /// 픽서(53038) 강제 난입 — 시나리오 고유 카드가 아닌 [[테크]] 장착 카드가 빌런에게
        /// 장착되려 하면 대신 픽서에게 장착한다. "빌런" 문구는 픽서를 가리키는 것으로 본다.
        /// </summary>
        // 구간52 P7 — 픽서에게 리다이렉트된 장착 카드. 그 카드의 "the villain"
        // 문구는 픽서를 가리키므로, 빌런 전용으로 적힌 효과 판정이 이 표시를 본다.
        public readonly HashSet<Card> W97FixerRedirected = new HashSet<Card>();

        public bool W97IsFixerRedirected(Card attachment)
        {
            return attachment != null && W97FixerRedirected.Contains(attachment) &&
                   attachment.Host != null && attachment.Host.Def != null &&
                   attachment.Host.Def.Code == "53038";
        }

        /// <summary>장착 카드 본문의 "the villain"이 가리키는 적(리다이렉트면 픽서).</summary>
        public Card W97VillainRefTarget(Card attachment)
        {
            return W97IsFixerRedirected(attachment) ? attachment.Host : Villain;
        }

        /// <summary>
        /// 구간52 P7 — 장착 핸들러가 빌런에게 붙이는 [[테크]] 장착도 픽서 강제
        /// 난입을 거치게 한다(AttachToVillain만 거치던 우회 차단). 본문이
        /// 빌런 장착을 말하는 카드만 대상이다.
        /// </summary>
        public bool W97TryRedirectTechAttach(Card c)
        {
            if (c == null || c.Def == null || c.Def.Kind != CardType.Attachment) return false;
            string t = c.Def.TextEn ?? "";
            if (t.IndexOf("attach to the villain", StringComparison.OrdinalIgnoreCase) < 0 &&
                t.IndexOf("attach this card to the villain", StringComparison.OrdinalIgnoreCase) < 0)
                return false;
            return W97RedirectTechToFixer(c);
        }

        public bool W97RedirectTechToFixer(Card c)
        {
            if (c == null || c.Def == null || c.Def.Kind != CardType.Attachment) return false;
            if (!HasTrait(c, "Tech")) return false;
            Card fixer = Minions.FirstOrDefault(m => m.Def != null && m.Def.Code == "53038" &&
                                                     !IsTextBlanked(m));
            if (fixer == null) return false;
            if (Scenario != null && !string.IsNullOrEmpty(c.Def.Set) &&
                c.Def.Set == Scenario.Set) return false;
            InitEntryCounters(c);
            c.Zone = Zone.Play;
            c.FaceDown = false;
            c.Host = fixer;
            if (!fixer.Attachments.Contains(c)) fixer.Attachments.Add(c);
            W97FixerRedirected.Add(c);   // 구간52 P7 — "the villain" 문구 치환 표시
            // 잔존 근사 11 — 32096 +8은 MaxHp 게터 동적 보정(픽서 리다이렉트 포함)
            Say("픽서: " + Josa.Eun(c.Name) + " 빌런 대신 픽서에게 장착됩니다.");
            Ui.Animate(AnimKind.Attach, fixer.Uid, c.Def.Code);
            Ui.Refresh();
            return true;
        }

        /// <summary>테크 팩(53040) — 다른 [[테크]] 장착 카드 1장마다 공격력 +1(인쇄 +1은 데이터 atk).</summary>
        public int W97TechPacAtkBonus(Card enemy)
        {
            if (enemy == null || enemy.Attachments == null) return 0;
            Card pac = enemy.Attachments.FirstOrDefault(a => a.Def != null &&
                a.Def.Code == "53040" && !IsTextBlanked(a));
            if (pac == null) return 0;
            return enemy.Attachments.Count(a => a != pac && a.Def != null &&
                a.Def.Kind == CardType.Attachment && HasTrait(a, "Tech") &&
                !IsTextBlanked(a));
        }

        /// <summary>테크 팩(53040) 히어로 행동 — 저지 합계가 장착된 적의 암약보다 크면 버린다.</summary>
        public bool W97TechPacAction(Card pac)
        {
            if (pac == null || pac.Def == null || pac.Def.Code != "53040") return false;
            Card host = pac.Host;
            if (host == null || !Enemies.Contains(host))
            {
                Say("테크 팩: 장착된 적이 없습니다.");
                Ui.Sound(SoundKind.Deny);
                return true;
            }
            if (Form != Form.Hero)
            {
                Say("테크 팩은 히어로 행동이라 히어로 형태에서만 사용할 수 있습니다.");
                Ui.Sound(SoundKind.Deny);
                return true;
            }
            int sch = host == Villain ? VillainScheme : EnemySchemeValue(host);
            var chars = new List<Card>();
            if (Identity != null && !Identity.Exhausted) chars.Add(Identity);
            chars.AddRange(Play.Where(c => c.Def != null && c.Def.Kind == CardType.Ally &&
                                           !c.Exhausted));
            int ThwOf(Card c) => c == Identity ? HeroThw : AllyThw(c);
            var chosen = new List<Card>();
            while (true)
            {
                int sum = chosen.Sum(ThwOf);
                if (sum > sch) break;
                var rest = chars.Where(c => !chosen.Contains(c)).ToList();
                if (rest.Count == 0) break;
                var p = new ChoicePrompt
                {
                    Title = "테크 팩",
                    Message = "소진할 캐릭터를 정하세요. 저지 합계가 " + host.Name + "의 암약(" + sch +
                              ")보다 커야 합니다. (현재 합계 " + sum + ")",
                    PreviewCode = "53040",
                    CancelLabel = "취소"
                };
                foreach (Card c in rest) p.Add(c.Name + " (저지 " + ThwOf(c) + ")", c);
                int i = Choose(p);
                if (i < 0 || i >= p.Options.Count) return true;
                chosen.Add((Card)p.Options[i].Tag);
            }
            if (chosen.Sum(ThwOf) <= sch)
            {
                Say("테크 팩: 저지 합계가 " + host.Name + "의 암약(" + sch +
                    ")보다 크지 않아 버릴 수 없습니다.");
                Ui.Sound(SoundKind.Bad);
                return true;
            }
            foreach (Card c in chosen) c.Exhausted = true;
            Say("테크 팩: " + Josa.Eul(string.Join(", ", chosen.Select(c => c.Name))) + " 소진해 테크 팩을 버립니다.");
            host.Attachments.Remove(pac);
            pac.Host = null;
            ToEncounterDiscard(pac);
            Ui.Refresh();
            return true;
        }
    }
}
