using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine.Cards;

namespace MarvelChampionsPC.Engine
{
    /// <summary>
    /// v3.9 (Wave 6-1) — 뮤턴트 제네시스 동봉 영웅 2명의 카드 밖 규칙.
    ///  · 콜로서스: 강인함 상태 카드 2장 · 강철 피부(형태 전환 시 강인함) · 화가 지망생(버린 콜로서스 카드 재활용)
    ///  · 섀도우캣: 질량 형태(고체 상태 ↔ 위상 상태) 양면 영속 업그레이드 · 위상 제어 · 위상 상태 방어 피해 0 ·
    ///    경호·순찰·위기 무시 · 공격/방어 뒤 강제 전환
    /// 카드별 효과는 `Cards/Handlers/Wave6*Handlers.cs` 가 맡는다.
    ///
    /// 원작 근거(RRG 1.8 · 뮤턴트 제네시스 룰북):
    ///  · "Tough — When a character with a tough status card would take damage, discard a tough status card
    ///    instead." / 콜로서스는 "1 additional tough status card"를 가질 수 있다(최대 2장).
    ///  · "Piercing — When an attack with piercing deals damage, discard **each** tough status card from the
    ///    target before dealing damage." → 관통은 강인함을 **전부** 벗긴다.
    ///  · Additional Forms — 질량 형태를 뒤집는 것은 '형태 변경'이 아니므로 턴당 1회 제한을 쓰지 않지만,
    ///    "after you change form" 반응(결전 준비 등)은 정상 발동한다(카드 지시대로 처리).
    /// </summary>
    public sealed partial class Game
    {
        // ══════════════════════════════════════════════════════ 신원 판정

        public bool IsColossus => HeroDef != null && HeroDef.Code == "32001a";
        public bool IsShadowcat => HeroDef != null && HeroDef.Code == "32030a";

        /// <summary>질량 형태 업그레이드(고체 상태 32031a · 위상 상태 32031b)인가.</summary>
        public static bool IsMassForm(string code) => code == "32031a" || code == "32031b";

        /// <summary>지금 앞면인 질량 형태 업그레이드(없으면 null).</summary>
        public Card W6MassFormCard =>
            Play.FirstOrDefault(c => c.Def != null && IsMassForm(c.Def.Code) && !c.FaceDown);

        /// <summary>지금 위상 상태 질량 형태인가.</summary>
        public bool W6Phased => IsShadowcat && W6MassFormCard != null && W6MassFormCard.Def.Code == "32031b";

        /// <summary>지금 고체 상태 질량 형태인가.</summary>
        public bool W6Solid => IsShadowcat && W6MassFormCard != null && W6MassFormCard.Def.Code == "32031a";

        /// <summary>영구 위상 상태(32055)가 아이덴티티에 붙어 있는가 — 공격·방어·질량 형태 변경 불가.</summary>
        public bool W6PermanentlyPhased =>
            (Identity != null && Identity.Attachments.Any(a => a.Def != null && a.Def.Code == "32055" && !IsTextBlanked(a))) ||
            Play.Any(c => c.Def != null && c.Def.Code == "32055");

        /// <summary>위상 상태 질량 형태의 섀도우캣 히어로 — 경호·순찰·위기 아이콘을 무시한다.
        /// 섀도우캣 동료(32002)의 무시는 그 동료 자신의 공격·저지에만 적용되므로 AllyAttack/AllyThwart 가 따로 본다
        /// (웨이브6 검수 A — 전에는 동료가 필드에 있으면 히어로까지 무시했다).</summary>
        public bool W6IgnoresGuard => IsShadowcat && Form == Form.Hero && W6Phased;
        public bool W6IgnoresPatrol => W6IgnoresGuard;
        public bool W6IgnoresCrisis => W6IgnoresGuard;

        /// <summary>경호 키워드를 가진 하수인 목록(섀도우캣의 무시 판정과 별개 — 반응 카드 판정용).</summary>
        public List<Card> W6GuardMinions() =>
            Minions.Where(m => m.Def != null && (m.EngagedWith == null || m.EngagedWith == Active) &&
                MinionHasGuard(m)).ToList();

        /// <summary>순찰 키워드를 가진 하수인 목록(게이트키퍼 32044 의 부여 포함).</summary>
        public List<Card> W6PatrolMinions() =>
            Minions.Where(m => m.Def != null && m.EngagedWith == Active &&
                ((m.Def.PatrolKeyword && !IsTextBlanked(m)) || m.Attachments.Any(a => a.Def != null && a.Def.Code == "32044" && !IsTextBlanked(a)))).ToList();

        /// <summary>정밀 제어(32034) — 경호·순찰을 무시한 뒤 그 하수인에게 피해 2.</summary>
        public void W6OfferAcuteControl(Card minion)
        {
            if (GameEnded || minion == null || !IsShadowcat || Form != Form.Hero) return;
            if (!Minions.Contains(minion)) return;
            Card ac = Play.FirstOrDefault(c => c.Def.Code == "32034" && !IsTextBlanked(c) && !c.Exhausted);
            if (ac == null) return;
            // 무시한 경호·순찰 하수인이 여럿이면 반응 대상을 고른다.
            var ignored = W6GuardMinions().Concat(W6PatrolMinions()).Distinct().Where(m => Minions.Contains(m)).ToList();
            if (ignored.Count > 1)
            {
                Card pick = PickCharacter("정밀 제어 — 피해를 줄 하수인", ignored);
                if (pick != null) minion = pick;
            }
            var p = new ChoicePrompt
            {
                Title = ac.Name,
                Message = $"{minion.Name}의 키워드를 무시했습니다. 정밀 제어를 소진해 피해 2점을 줄까요?",
                PreviewCode = "32034",
                CancelLabel = "넘어간다"
            };
            p.Add("소진하고 피해 2");
            if (Choose(p) != 0) return;
            ac.Exhausted = true;
            Say($"정밀 제어: {minion.Name}에게 피해 2점");
            Ui.Animate(AnimKind.HeroStrike, minion.Uid, "2");
            DealDamage(minion, 2, false, "정밀 제어", true);
            Ui.Refresh();
        }

        /// <summary>무형의 간섭(32035) — 위기 아이콘을 무시한 뒤 그 아이콘이 있는 음모에서 위협 2 제거.
        /// 웨이브6 검수 A — 전에는 저지한 메인 음모에서 제거했다(원문 "that scheme"은 위기 아이콘 음모).</summary>
        public void W6OfferIntangibleInterference(Card scheme)
        {
            if (GameEnded || scheme == null || !IsShadowcat || Form != Form.Hero) return;
            Card inf = Play.FirstOrDefault(c => c.Def.Code == "32035" && !IsTextBlanked(c) && !c.Exhausted);
            if (inf == null) return;
            var crisisSchemes = SideSchemes.Where(x => x.Def != null && (x.Def.Crisis || x.Def.Code == "01108")).ToList();
            if (MainScheme != null && MainScheme.Def != null && MainScheme.Def.Crisis) crisisSchemes.Add(MainScheme);
            if (crisisSchemes.Count == 0) return;
            scheme = crisisSchemes.Count == 1 ? crisisSchemes[0]
                : (PickCharacter("무형의 간섭 — 위협을 제거할 음모", crisisSchemes, true) ?? crisisSchemes[0]);
            var p = new ChoicePrompt
            {
                Title = inf.Name,
                Message = $"위기 아이콘을 무시했습니다. 무형의 간섭을 소진해 '{scheme.Name}'에서 위협 2를 제거할까요?",
                PreviewCode = "32035",
                CancelLabel = "넘어간다"
            };
            p.Add("소진하고 위협 2 제거");
            if (Choose(p) != 0) return;
            inf.Exhausted = true;
            Say($"무형의 간섭: '{scheme.Name}'에서 위협 2 제거");
            RemoveThreat(scheme, 2, "무형의 간섭", ThreatRemovalSource.Direct);
            Ui.Refresh();
        }

        /// <summary>영구 위상 상태 — 공격·방어 불가(질량 형태는 위상 상태 그대로).</summary>
        public bool W6CannotAttack => IsShadowcat && W6PermanentlyPhased;
        public bool W6CannotDefend => IsShadowcat && W6PermanentlyPhased;

        // ══════════════════════════════════════════════════════ 셋업

        /// <summary>영웅별 셋업(1인·2인 공통) — RunScenarioSetup 의 플레이어 루프에서 부른다.</summary>
        public void W6HeroSetup(PlayerState p)
        {
            if (p == null || p.HeroDef == null) return;
            // 웨이브 6 영웅이 아니면 아무것도 하지 않는다 — 다른 영웅의 셋업 로그·해시를 건드리지 않는다.
            if (p.HeroDef.Code != "32001a" && p.HeroDef.Code != "32030a") return;
            using (As(p))
            {
                if (IsColossus)
                {
                    // 피오트르 라스푸틴 — 셋업: 덱에서 '유기 강철' 1장을 찾아 손에 넣는다.
                    Card steel = Deck.FirstOrDefault(c => c.Def != null && c.Def.Code == "32006");
                    if (steel != null)
                    {
                        Deck.Remove(steel);
                        ResetCard(steel);
                        steel.Zone = Zone.Hand;
                        EnterHand(Active, steel);
                        Say("셋업: 덱에서 '유기 강철'을 찾아 손에 넣습니다.");
                    }
                    Shuffle(Deck);   // v3.15.18 — 32001b 셋업 탐색(RRG p.39): 찾지 못해도 섞는다
                }
                else if (IsShadowcat)
                {
                    // 키티 프라이드 — 셋업: 질량 형태 업그레이드를 '고체 상태' 면이 위로 오게 놓는다.
                    foreach (string code in new[] { "32031a", "32031b" })
                    {
                        if (Play.Any(c => c.Def != null && c.Def.Code == code)) continue;
                        Card c = NewCard(code);
                        c.Zone = Zone.Play;
                        c.FaceDown = code != "32031a";
                        c.MaxHp = 0;
                        Play.Add(c);
                    }
                    Say("셋업: 질량 형태 업그레이드를 '고체 상태' 면이 위로 오게 놓습니다.");
                }
                RecalcIdentity();
                Ui.Refresh();
            }
        }

        // ══════════════════════════════════════════════════════ 질량 형태

        /// <summary>위상 제어(키티 프라이드) — 질량 형태를 뒤집는다(라운드당 1회).</summary>
        public bool W6PhaseControl()
        {
            if (!IsShadowcat) return false;
            if (Form != Form.AlterEgo)
            {
                Say("위상 제어는 일상 형태에서만 사용할 수 있습니다.");
                Ui.Sound(SoundKind.Deny);
                return true;
            }
            // v3.15.18 — Limit once per 공용 게이트로 이관(RRG p.26-27). 옛 W6PhaseControlUsed 는 풀어 주는
            //   곳이 없어 사실상 게임당 1회였다. 쓰기는 골든·테스트 호환용으로만 남긴다.
            if (!LimitUsage.CanUse(Cards.LimitRegistry.ForAbility("32030b", "phase-control"), Identity, Active))
            {
                Say("위상 제어는 라운드당 1회만 사용할 수 있습니다.");
                Ui.Sound(SoundKind.Deny);
                return true;
            }
            if (W6PermanentlyPhased)
            {
                Say("영구 위상 상태: 질량 형태를 바꿀 수 없습니다.");
                Ui.Sound(SoundKind.Deny);
                return true;
            }
            LimitUsage.TryConsume(Cards.LimitRegistry.ForAbility("32030b", "phase-control"), Identity, Active);
            Active.W6PhaseControlUsed = true;
            return W6FlipMassForm("위상 제어");
        }

        /// <summary>
        /// 질량 형태를 뒤집는다 — 일상↔히어로의 턴당 1회 제한을 쓰지 않는다(Additional Forms).
        /// 뒤집은 뒤에는 "형태를 바꾼 뒤" 반응(결전 준비 · 인내)이 정상 발동한다.
        /// </summary>
        public bool W6FlipMassForm(string reason)
        {
            if (!IsShadowcat || Identity == null) return false;
            if (W6PermanentlyPhased)
            {
                Say("영구 위상 상태: 질량 형태를 바꿀 수 없습니다.");
                Ui.Sound(SoundKind.Deny);
                return false;
            }
            var forms = Play.Where(c => c.Def != null && IsMassForm(c.Def.Code)).ToList();
            if (forms.Count < 2) return false;
            bool toPhased = W6Solid;
            // 웨이브6 검수 A — 양면 카드 한 장이므로 소진 상태는 뒤집어도 유지된다.
            bool wasExhausted = W6MassFormCard != null && W6MassFormCard.Exhausted;
            foreach (Card c in forms) { c.FaceDown = (c.Def.Code == "32031b") != toPhased; c.Exhausted = wasExhausted; }
            Say($"질량 형태 → {(toPhased ? "위상 상태" : "고체 상태")}" + (string.IsNullOrEmpty(reason) ? "" : $" ({reason})"));
            Ui.Animate(AnimKind.Banner, null, toPhased ? "위상 상태!" : "고체 상태!");
            Ui.Sound(SoundKind.Transform);
            RecalcIdentity();
            Ui.Refresh();
            W6MassFormChanged();
            return true;
        }

        /// <summary>질량 형태를 바꾼 뒤 — '형태를 바꾼 뒤' 반응을 처리한다.</summary>
        private void W6MassFormChanged()
        {
            if (GameEnded) return;
            W6FormChangeResponses();
        }

        /// <summary>공격 뒤 질량 형태 반응 — 고체 상태(32031a)는 선택 반응, 위상 상태(32031b)는 강제 반응이다.</summary>
        public void W6AfterAttackResolved() { W6AfterAttackOrDefend("공격"); }

        /// <summary>방어 뒤 질량 형태 반응 — 고체 상태는 선택, 위상 상태는 강제.</summary>
        public void W6AfterDefended() { W6AfterAttackOrDefend("방어"); }

        private void W6AfterAttackOrDefend(string what)
        {
            if (GameEnded || !IsShadowcat || Form != Form.Hero) return;
            if (W6MassFormCard == null || IsTextBlanked(W6MassFormCard)) return;
            if (W6PermanentlyPhased) return;
            if (W6Solid)
            {
                // 웨이브6 검수 A — 고체 상태 면은 <b>반응</b>(선택)이라 자동 전환하지 않는다.
                var p = new ChoicePrompt
                {
                    Title = "고체 상태",
                    Message = $"{what} 뒤입니다. 질량 형태를 위상 상태로 뒤집을까요?",
                    PreviewCode = "32031a",
                    CancelLabel = "넘어간다"
                };
                p.Add("위상 상태로 뒤집는다");
                if (Choose(p) != 0) return;
                W6FlipMassForm($"고체 상태 — {what} 뒤 위상 상태");
            }
            else if (W6Phased)
            {
                W6FlipMassForm($"위상 상태 — {what} 뒤 고체 상태");
            }
        }

        // ══════════════════════════════════════════════════════ 형태 변경 반응

        /// <summary>
        /// "형태를 바꾼 뒤" 반응 — 결전 준비(32051, 필드) · 인내(32016, 손패).
        /// 일상↔히어로 전환과 질량 형태 전환 모두에서 발동한다.
        /// </summary>
        public void W6FormChangeResponses()
        {
            if (GameEnded || Identity == null || HeroTriggersBlocked) return;
            // 결전 준비 — 버리고 히어로를 준비시킨다.
            Card ready = Play.FirstOrDefault(c => c.Def != null && c.Def.Code == "32051" && !IsTextBlanked(c));
            if (ready != null && Form == Form.Hero && Identity.Exhausted && ReadyOptionAllowed(Identity))
            {
                var p = new ChoicePrompt
                {
                    Title = ready.Name,
                    Message = "형태를 바꿨습니다. 결전 준비를 버리고 히어로를 준비시킬까요?",
                    PreviewCode = "32051",
                    CancelLabel = "넘어간다"
                };
                p.Add("버리고 준비한다");
                if (Choose(p) == 0)
                {
                    DiscardFromPlay(ready, "결전 준비");
                    TryReady(Identity, "결전 준비");
                    Say("결전 준비: 히어로를 준비시킵니다.");
                    Ui.Refresh();
                }
            }
            if (GameEnded) return;
            // 인내 — 손에서 내어 히어로에게 강인함 1장(사본마다 반응 창).
            while (!GameEnded && Form == Form.Hero)
            {
            Card pers = Hand.FirstOrDefault(c => c.Def != null && c.Def.Code == "32016");
            if (pers != null && CanAfford(ComputeCost(pers.Def)))
            {
                var p = new ChoicePrompt
                {
                    Title = pers.Name,
                    Message = "형태를 바꿨습니다. 인내를 써서 히어로에게 강인함 상태 카드를 줄까요?",
                    PreviewCode = "32016",
                    Mode = ChoiceMode.Interrupt,
                    CancelLabel = "넘어간다"
                };
                p.Add("사용한다 — 강인함 1장", pers);
                if (Choose(p) == 0)
                {
                    int cost = ComputeCost(pers.Def);
                    if (PayThenDiscard(pers, "인내", cost))
                    {
                        AddStatus(Identity, Status.Tough, "강인함");
                        Say("인내: 히어로에게 강인함 상태 카드를 1장 줍니다.");
                        continue;
                    }
                }
            }
            break;
            }
            Ui.Refresh();
        }

        /// <summary>
        /// 일상↔히어로 전환 뒤의 영웅별 반응 — 콜로서스 '강철 피부' · 피오트르 '화가 지망생'.
        /// OnFormChanged() 에서 부른다.
        /// </summary>
        public void W6OnFormChanged()
        {
            if (GameEnded || Identity == null || HeroTriggersBlocked) return;
            if (IsColossus && !HeroTriggersBlocked)
            {
                if (Form == Form.Hero)
                {
                    // 강철 피부 — 선택 반응. 이미 강인함 최대면 묻지 않는다.
                    int toughNow = Identity.Tough ? Math.Max(1, Identity.ToughCards) : 0;
                    if (toughNow < W6ToughMax(Identity))
                    {
                        var p = new ChoicePrompt
                        {
                            Title = "강철 피부",
                            Message = "히어로 형태로 전환했습니다. 콜로서스에게 강인함 상태 카드를 1장 줄까요?",
                            PreviewCode = "32001a",
                            CancelLabel = "넘어간다"
                        };
                        p.Add("강인함 1장을 준다");
                        if (Choose(p) == 0)
                        {
                            AddStatus(Identity, Status.Tough, "강인함");
                            Say("강철 피부: 콜로서스에게 강인함 상태 카드를 1장 줍니다.");
                        }
                    }
                }
                else
                {
                    // 화가 지망생 — 선택 반응. 버린 콜로서스 카드 중 골라 덱에 섞는다.
                    var candidates = Discard.Where(c => c.Def != null && c.Def.Set == "colossus" &&
                                                             c.Def.Faction == Faction.Hero).ToList();
                    if (candidates.Count > 0)
                    {
                        var p = new ChoicePrompt
                        {
                            Title = "화가 지망생",
                            Message = "일상 형태로 전환했습니다. 버린 콜로서스 카드 1장을 덱에 섞어 넣을까요?",
                            PreviewCode = "32001b",
                            CancelLabel = "넘어간다"
                        };
                        p.Add("섞어 넣는다");
                        if (Choose(p) == 0)
                        {
                            Card pick = candidates.Count == 1 ? candidates[0]
                                : PickCharacter("화가 지망생 — 덱에 섞을 카드", candidates);
                            if (pick != null)
                            {
                                Discard.Remove(pick);
                                ResetCard(pick);
                                pick.Zone = Zone.Deck;
                                Deck.Add(pick);
                                Shuffle(Deck);
                                Say($"화가 지망생: 버린 카드 {Josa.QEul(pick.Name)} 덱에 섞어 넣습니다.");
                            }
                        }
                    }
                }
            }
            W6FormChangeResponses();
        }

        // ══════════════════════════════════════════════════════ 콜로서스 — 강인함

        /// <summary>콜로서스 아이덴티티(히어로·일상 어느 면이든)인가.</summary>
        public static bool W6IsColossusIdentity(Card c) =>
            c != null && c.Def != null && (c.Def.Code == "32001a" || c.Def.Code == "32001b");

        /// <summary>
        /// 이 캐릭터가 가질 수 있는 강인함 상태 카드의 최대 장수.
        ///  · 콜로서스 — 2장(1장 더)
        ///  · 아르마딜로(28029) — 원하는 만큼(사실상 무제한)
        ///  · 그 밖 — 1장
        /// </summary>
        public int W6ToughMax(Card c)
        {
            if (c == null) return 1;
            if (W5FMultiTough(c)) return int.MaxValue;
            if (W115ToughMax(c) > 1) return int.MaxValue;   // Wave 11 구간 E — 루크 케이지 강인함 무제한
            if (W6IsColossusIdentity(c)) return 2;
            return 1;
        }

        /// <summary>강인함 상태 카드가 1장 버려진 뒤의 반응 — 강철의 의지(32004) · 유기 강철(32006).
        /// 웨이브6 검수 A — 콜로서스가 활성 플레이어가 아니어도 그 조종자 기준으로 반응한다.
        /// 강철의 의지는 선택 반응, 유기 강철은 히어로 반응이라 히어로 형태에서만, 카운터가 다 떨어지면 버린다.</summary>
        public void W6OnToughDiscarded(Card target)
        {
            if (GameEnded || target == null || !W6IsColossusIdentity(target)) return;
            PlayerState owner = Players.FirstOrDefault(pl => pl.Identity == target);
            if (owner == null) return;
            using (As(owner))
            {
                if (Play.Any(c => c.Def.Code == "32004" && !IsTextBlanked(c)))
                {
                    var p = new ChoicePrompt
                    {
                        Title = "강철의 의지",
                        Message = "강인함 상태 카드가 버려졌습니다. 카드 1장을 뽑을까요?",
                        PreviewCode = "32004",
                        CancelLabel = "넘어간다"
                    };
                    p.Add("카드 1장을 뽑는다");
                    if (Choose(p) == 0)
                    {
                        Say("강철의 의지: 강인함 상태 카드가 버려져 카드 1장을 뽑습니다.");
                        DrawToHand(1);
                    }
                }
                if (GameEnded || Form != Form.Hero) return;
                foreach (Card steel in Play.Where(c => c.Def.Code == "32006" && !IsTextBlanked(c) &&
                                                  !c.Exhausted && c.Counters > 0).ToList())
                {
                    if (GameEnded) return;
                    if (W6ToughMax(target) <= (target.Tough ? Math.Max(1, target.ToughCards) : 0)) break;
                    var p = new ChoicePrompt
                    {
                        Title = steel.Name,
                        Message = "강인함 상태 카드가 버려졌습니다. 유기 강철을 소진하고 강철 카운터 1개를 제거해 강인함을 다시 줄까요?",
                        PreviewCode = "32006",
                        CancelLabel = "넘어간다"
                    };
                    p.Add($"다시 준다 (강철 {steel.Counters} → {steel.Counters - 1})");
                    if (Choose(p) == 0)
                    {
                        steel.Exhausted = true;
                        steel.Counters -= 1;
                        AddStatus(target, Status.Tough, "강인함");
                        Say($"유기 강철: 강철 카운터 1개를 제거하고 콜로서스에게 강인함 상태 카드를 줍니다. (남은 강철 {steel.Counters})");
                        if (steel.Counters <= 0)
                        {
                            Say("유기 강철: 강철 카운터가 다 떨어져 버립니다.");
                            DiscardFromPlay(steel, "유기 강철");
                        }
                    }
                }
                Ui.Refresh();
            }
        }

        /// <summary>기본 공격 난입 — 분노의 화신(32007): 강인함 1장을 버려 공격 +6과 압살.</summary>
        public void W6OfferBasicAttackBoost(ref int atkValue, ref bool overkill)
        {
            if (GameEnded || !IsColossus || Form != Form.Hero || Identity == null) return;
            if (!Identity.Tough) return;
            Card rage = Hand.FirstOrDefault(c => c.Def != null && c.Def.Code == "32007");
            if (rage == null) return;
            int cost = ComputeCost(rage.Def);
            if (!CanAfford(cost)) return;
            var p = new ChoicePrompt
            {
                Title = rage.Name,
                Message = "강인함 상태 카드 1장을 버려 이번 공격에 공격 +6과 압살을 줄까요?",
                PreviewCode = "32007",
                Mode = ChoiceMode.Interrupt,
                CancelLabel = "넘어간다"
            };
            p.Add("사용한다 — 공격 +6 · 압살", rage);
            if (Choose(p) != 0) return;
            if (!PayThenDiscard(rage, "분노의 화신", cost)) return;
            if (!Identity.Tough) return;
            StripTough(Identity);
            atkValue += 6;
            overkill = true;
            Say($"분노의 화신: 강인함 상태 카드를 버려 공격 +6 (공격력 {atkValue}), 이 공격은 압살을 얻습니다.");
            // 강인함 버림 반응(강철의 의지·유기 강철)은 StripTough 가 이미 처리한다(웨이브6 검수 A — 중복 호출 제거).
        }

        // ══════════════════════════════════════════════════════ 아군 수치 보정

        /// <summary>동료 최대 체력 보정 — 방어 훈련(32013 +3) · 공격 훈련(32043 +2) · 게이트키퍼(32044 +2).</summary>
        internal int W6AllyHpBonus(Card ally)
        {
            if (ally == null || ally.Def == null) return 0;
            int v = 0;
            if (ally.Attachments.Any(a => a.Def != null && a.Def.Code == "32013" && !IsTextBlanked(a))) v += 3;
            if (ally.Attachments.Any(a => a.Def != null && a.Def.Code == "32043" && !IsTextBlanked(a))) v += 2;
            return v;
        }

        // ══════════════════════════════════════════════════════ 공격·방어 훅

        /// <summary>공격 피해 직전 — 위상 상태 콜로서스? (없음) / 그 밖에 웨이브 6 보정.</summary>
        internal int W6ModifyAttackDamage(int amount, Card target, Card attacker, string source)
        {
            return amount;
        }

        /// <summary>위상 상태 상태의 섀도우캣이 방어 중인가 — 이때 그녀는 피해를 받지 않는다.</summary>
        public bool W6PhasedDefending => IsShadowcat && Form == Form.Hero && W6Phased;

        // ══════════════════════════════════════════════════════ 아머 업 (32010)

        /// <summary>
        /// 아머 업 — 일상 난입: 빌런이 활성화하려 할 때 히어로 형태로 전환한다.
        /// (카드 효과로 형태를 바꾸는 것이므로 턴당 1회 제한을 쓰지 않는다.)
        /// </summary>
        public bool W6OfferArmorUp()
        {
            if (GameEnded || !IsColossus || Form != Form.AlterEgo || HeroTriggersBlocked) return false;
            Card ev = Hand.FirstOrDefault(c => c.Def != null && c.Def.Code == "32010");
            if (ev == null) return false;
            int cost = ComputeCost(ev.Def);
            if (!CanAfford(cost)) return false;
            var p = new ChoicePrompt
            {
                Title = ev.Name,
                Message = "빌런이 활성화하려 합니다. 아머 업을 써서 히어로 형태로 전환할까요?",
                PreviewCode = "32010",
                Mode = ChoiceMode.Interrupt,
                CancelLabel = "넘어간다"
            };
            p.Add("사용한다 — 히어로 형태로 전환", ev);
            if (Choose(p) != 0) return false;
            if (!PayThenDiscard(ev, "아머 업", cost)) return false;
            Form = Form.Hero;
            OnFormChanged();
            Wave2OnFormChanged();
            Wave3OnFormChanged();
            RecalcIdentity();
            Say($"아머 업! {HeroName} (히어로 형태)");
            Ui.Animate(AnimKind.Banner, null, "아머 업!");
            Ui.Sound(SoundKind.Transform);
            Ui.Refresh();
            return true;
        }
    }
}
