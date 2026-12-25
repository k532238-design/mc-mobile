using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine.Cards;

namespace MarvelChampionsPC.Engine
{
    /// <summary>
    /// v3.4 (Wave 5 3/3) — 영웅 팩 4종의 카드 밖 규칙.
    ///  · 노바: 슈퍼노바 헬멧 준비 · 월드마인드 연결(손패 크기 제외) · 노바 포스 해방
    ///  · 아이언하트: 진척 카운터 · 3버전 레벨 업 · 버전 수 참조
    ///  · 스파이더햄: 카툰 카운터(만능 자원) · 스파이더 넌센스 · 카툰 파워
    ///  · SP//dr: 4면(활성 슈트↔페니 파커) · [[인터페이스]] 동기화율 · 정비
    ///  · 모듈러 4종: 아르마딜로(강인함 중첩) · 즈작스(에너지) · 인헤리터 · 아이언 스파이더의 시니스터 식스
    /// 카드 효과는 Cards/Handlers/Wave5Final*Handlers.cs 가 맡는다.
    /// </summary>
    public sealed partial class Game
    {
        // ══════════════════════════════════════════════════════ 신원 판정

        public bool IsNova => HeroDef != null && HeroDef.Code == "28001a";
        public bool IsIronheart => HeroDef != null &&
            (HeroDef.Code == "29001a" || HeroDef.Code == "29002a" || HeroDef.Code == "29003a");
        public bool IsSpiderHam => HeroDef != null && HeroDef.Code == "30001a";
        public bool IsSpDr => HeroDef != null && HeroDef.Code == "31001a";

        /// <summary>아이언하트의 [[버전]] 수(1~3). 아이언하트가 아니면 0.</summary>
        public int IronheartVersion
        {
            get
            {
                if (HeroDef == null) return 0;
                if (HeroDef.Code == "29001a") return 1;
                if (HeroDef.Code == "29002a") return 2;
                if (HeroDef.Code == "29003a") return 3;
                return 0;
            }
        }

        // ══════════════════════════════════════════════════════ 진척 · 카툰 카운터

        /// <summary>아이덴티티의 진척 카운터(아이언하트).</summary>
        public int W5FProgress => Identity != null ? Identity.Counters : 0;

        public void W5FAddProgress(int n, string reason)
        {
            if (n <= 0 || Identity == null) return;
            Identity.Counters += n;
            Say($"{reason}: 아이언하트에 진척 카운터 {n}개 (총 {Identity.Counters})");
            Ui.Refresh();
        }

        public bool W5FSpendProgress(int n, string reason)
        {
            if (Identity == null || Identity.Counters < n) return false;
            Identity.Counters -= n;
            Say($"{reason}: 진척 카운터 {n}개 제거 (남은 {Identity.Counters})");
            Ui.Refresh();
            return true;
        }

        /// <summary>스파이더햄의 카툰 카운터.</summary>
        public int W5FToon => Identity != null ? Identity.Counters : 0;

        public void W5FAddToon(int n, string reason)
        {
            if (n <= 0 || Identity == null || !IsSpiderHam) return;
            Identity.Counters += n;
            Say($"{reason}: 카툰 카운터 {n}개 (총 {Identity.Counters})");
            Ui.Refresh();
        }

        public bool W5FSpendToon(int n, string reason)
        {
            if (Identity == null || Identity.Counters < n) return false;
            Identity.Counters -= n;
            Say($"{reason}: 카툰 카운터 {n}개 제거 (남은 {Identity.Counters})");
            Ui.Refresh();
            return true;
        }

        // ══════════════════════════════════════════════════════ 아이언하트 레벨 업

        /// <summary>레벨 업! — 진척 카운터 6개를 제거하고 다음 버전으로 교체한다.</summary>
        public bool IronheartLevelUp()
        {
            if (!IsIronheart) return false;
            // 웨이브5 재검사 — '행동'이라 플레이어 페이즈·히어로 형태에서만(일상 면에는 이 능력이 없다).
            if (RequirePlayerPhase() == false) return false;
            if (Form != Form.Hero) { Say("레벨 업!은 히어로 형태에서만 사용할 수 있습니다."); Ui.Sound(SoundKind.Deny); return false; }
            if (IronheartVersion >= 3) { Say("아이언하트는 이미 [[버전 3]]입니다."); Ui.Sound(SoundKind.Deny); return false; }
            if (Identity.Counters < 6)
            {
                Say($"레벨 업!: 진척 카운터가 6개 필요합니다. (지금 {Identity.Counters}개)");
                Ui.Sound(SoundKind.Deny);
                return false;
            }
            Identity.Counters -= 6;
            string next = IronheartVersion == 1 ? "29002a" : "29003a";
            string nextAlter = next == "29002a" ? "29002b" : "29003b";
            CardDef nd = CardDatabase.Get(next);
            if (nd == null) return false;
            HeroDef = nd;
            Identity.Def = nd;
            // v3.7 (5-3) — 일상 면도 버전에 맞게 바꿔야 히어로 상세와 '어린 천재' 설명이 버전과 어긋나지 않는다.
            CardDef na = CardDatabase.Get(nextAlter);
            if (na != null) AlterDef = na;
            TryReady(Identity, "레벨 업!");   // 웨이브5 재검사 — 준비 금지를 우회하지 않는다
            // 구간28 덤 — 강인함은 버전 2→3 레벨 업(29002a 본문)이다. 전에는 1→2에서 줬다.
            if (next == "29003a") AddStatus(Identity, Status.Tough, "강인함");
            Say($"레벨 업! 아이언하트 → [[버전 {(next == "29002a" ? 2 : 3)}]] (진척 카운터 {Identity.Counters})");
            Ui.Animate(AnimKind.Banner, null, "레벨 업!");
            Ui.Sound(SoundKind.Transform);
            RecalcIdentity();
            Ui.Refresh();
            return true;
        }

        // ══════════════════════════════════════════════════════ SP//dr 4면

        /// <summary>지금 [[인터페이스]] 업그레이드인가.</summary>
        public bool W5FIsInterface(Card c)
        {
            return c != null && c.Def != null && c.Def.Kind == CardType.Upgrade && HasTrait(c, "Interface");
        }

        public List<Card> W5FInterfaceUpgrades()
        {
            return Play.Where(c => W5FIsInterface(c)).ToList();
        }

        /// <summary>SP//dr 셋업 — 페니 파커와 함께 [[비활성]] 슈트를 플레이 영역에.</summary>
        public void W5FSetup(PlayerState p)
        {
            if (p == null) return;
            using (As(p))
            {
                if (!IsSpDr) return;
                Card suit = NewCard("31001b");
                suit.Zone = Zone.Play;
                // 웨이브5 재검사 — 셋업으로 놓인 슈트는 준비 상태다(정비로 바로 소진할 수 있다).
                Play.Add(suit);
                Say("정신유전적 적합성: SP//dr 슈트를 [[비활성]] 면이 위로 오게 플레이 영역에 놓습니다.");
                Ui.Refresh();
            }
        }

        public Card W5FInactiveSuit => Play.FirstOrDefault(c => c.Def.Code == "31001b");

        /// <summary>SP//dr의 4면 전환 — 활동 슈트 ↔ 페니 파커.</summary>
        public void W5FSpdrFlip(bool voluntary = true)
        {
            if (!IsSpDr) return;
            if (Form == Form.Hero)
            {
                // 활성 슈트 → 페니 파커: 조종 업그레이드를 슈트(비활성 서포트)로 되돌린다.
                Form = Form.AlterEgo;
                Identity.Def = AlterDef;
                Card pilot = Play.FirstOrDefault(c => c.Def.Code == "31002b");
                // 웨이브5 재검사 — 소진 상태는 카드마다 따로다: 슈트(아이덴티티) 소진은 비활성
                //   슈트로, 조종 업그레이드 소진은 페니 파커(아이덴티티)로 이어진다.
                bool suitExhausted = Identity.Exhausted;
                bool pilotExhausted = pilot != null && pilot.Exhausted;
                if (pilot != null)
                {
                    Play.Remove(pilot);
                    ResetCard(pilot);
                    pilot.Zone = Zone.SetAside;
                }
                Identity.Exhausted = pilotExhausted;
                Card suit = W5FInactiveSuit;
                if (suit == null)
                {
                    suit = NewCard("31001b");
                    suit.Zone = Zone.Play;
                    Play.Add(suit);
                }
                int moved = Identity.Counters;
                Identity.Counters = 0;
                suit.Counters += moved;
                suit.Exhausted = suitExhausted;
                Say("기지 귀환: SP//dr를 페니 파커로 뒤집습니다. 슈트를 [[비활성]] 면으로 놓고 카운터를 옮깁니다.");
                if (moved > 0) Say($"카운터 {moved}개를 SP//dr 슈트로 옮깁니다.");
            }
            else
            {
                // 페니 파커 → 활성 슈트: 조종 업그레이드를 슈트에 장착한다.
                Form = Form.Hero;
                Identity.Def = HeroDef;
                Card suit = W5FInactiveSuit;
                bool peniExhausted = Identity.Exhausted;
                bool inactiveSuitExhausted = suit != null && suit.Exhausted;
                if (suit != null)
                {
                    int moved = suit.Counters;
                    suit.Counters = 0;
                    Play.Remove(suit);
                    ResetCard(suit);
                    suit.Zone = Zone.SetAside;
                    Identity.Counters += moved;
                    if (moved > 0) Say($"SP//dr 슈트의 카운터 {moved}개를 옮겨 받습니다.");
                }
                Identity.Exhausted = inactiveSuitExhausted;
                if (!Play.Any(c => c.Def.Code == "31002b"))
                {
                    Card pilot = NewCard("31002b");
                    pilot.Zone = Zone.Play;
                    pilot.Exhausted = peniExhausted;
                    Play.Add(pilot);
                    Say("슈트 업!: SP//dr 슈트를 [[활성]] 면으로 뒤집고 조종 업그레이드를 장착합니다.");
                }
            }
            if (voluntary) FormChangedThisRound = true;   // RRG — 카드 효과 전환은 기본 전환을 소모하지 않는다
            OnFormChanged();
            Wave2OnFormChanged();
            Wave3OnFormChanged();
            Say(Form == Form.Hero
                ? $"변신! {HeroName} (히어로 형태, 손패 {MaxHandSize})"
                : $"{AlterName}(으)로 돌아갑니다 (일상 형태, 손패 {MaxHandSize})");
            Ui.Animate(AnimKind.Transform, null, Form == Form.Hero ? "슈트 업!" : "기지 귀환");
            Ui.Sound(SoundKind.Transform);
            RecalcIdentity();
            Ui.Refresh();
        }

        // ══════════════════════════════════════════════════════ 일상·히어로 고유 행동

        /// <summary>일상 행동 버튼 — 노바(헬멧 찾기) · 아이언하트(어린 천재) · SP//dr(정비).</summary>
        public bool W5FAlterEgoSpecial()
        {
            if (RequirePlayerPhase() == false) return true;
            if (Form != Form.AlterEgo)
            {
                if (IsNova || IsIronheart || IsSpDr) { Say("일상 형태에서만 사용할 수 있습니다."); Ui.Sound(SoundKind.Deny); return true; }
                return false;
            }
            if (IsNova) { NovaAlterAction(); return true; }
            if (IsIronheart) { IronheartChildProdigy(); return true; }
            if (IsSpDr) { SpdrMaintenance(); return true; }
            return false;
        }

        /// <summary>히어로 고유 행동 — 아이언하트 레벨 업(버전 1·2) · 최고 효율(버전 3).</summary>
        public bool W5FHeroSpecial()
        {
            // 구간28 확정9 — 모바일 영능 버튼이 이 경로를 타는데 버전 1·2 분기가 없어
            //   모바일에서 레벨 업할 수 없었다.
            if (IsIronheart && HeroDef.Code != "29003a")
            {
                IronheartLevelUp();
                return true;
            }
            if (IsIronheart && HeroDef.Code == "29003a")
            {
                IronheartMaximumEfficiency();
                return true;
            }
            return false;
        }

        /// <summary>샘 알렉산더 — 자원 1 → 덱·버린 더미에서 슈퍼노바 헬멧을 찾는다.</summary>
        public void NovaAlterAction()
        {
            if (RequirePlayerPhase() == false) return;
            if (Form != Form.AlterEgo) { Say("샘 알렉산더: 일상 형태에서만 사용할 수 있습니다."); Ui.Sound(SoundKind.Deny); return; }
            // 웨이브5 재검사(28001b) — 원문 비용은 자원 1개뿐이라 샘 알렉산더를 소진하지 않는다
            //   ("Spend 1 resource of any type → search…"). 소진 중에도 쓸 수 있다.
            var opts = BuildPaymentOptions(null);
            if (opts.Count == 0) { Say("자원이 없습니다."); Ui.Sound(SoundKind.Bad); return; }
            var req = new PaymentRequest
            {
                Title = "샘 알렉산더",
                Message = "원하는 종류의 자원 1개를 소비해 슈퍼노바 헬멧을 찾습니다. ([wild]로 지불하면 플레이 영역에 놓습니다.)",
                Card = HeroDef,
                Cost = 1
            };
            req.Options.AddRange(opts);
            PaymentResult pay = Ui.Pay(req);
            if (pay == null || pay.Cancelled) { Say("샘 알렉산더: 취소"); return; }
            ApplyPayment(pay, 1);
            Card helmet = Deck.FirstOrDefault(c => c.Def.Code == "28009") ?? Discard.FirstOrDefault(c => c.Def.Code == "28009");
            if (helmet == null && Play.Any(c => c.Def.Code == "28009"))
            {
                Shuffle(Deck);   // v3.15.18 — 28001b 탐색(RRG p.39)
                Say("샘 알렉산더: 슈퍼노바 헬멧은 이미 플레이 영역에 있습니다.");
                Ui.Refresh();
                return;
            }
            if (helmet == null) { Say("샘 알렉산더: 덱과 버린 더미에 슈퍼노바 헬멧이 없습니다."); Shuffle(Deck); Ui.Refresh(); return; }   // v3.15.18 — 28001b 탐색(RRG p.39)
            if (Deck.Contains(helmet)) Deck.Remove(helmet);
            else Discard.Remove(helmet);
            Shuffle(Deck);   // v3.15.18 — 28001b 탐색(RRG p.39): 버린 더미에서 찾아도 덱은 탐색했다
            bool wild = pay.HasType("wild");
            if (wild)
            {
                helmet.Zone = Zone.Play;
                ResetCard(helmet);
                Play.Add(helmet);
                Say($"샘 알렉산더: 슈퍼노바 헬멧을 플레이 영역에 놓습니다. ([wild] 지불)");
            }
            else
            {
                helmet.Zone = Zone.Hand;
                Hand.Add(helmet);
                Say("샘 알렉산더: 슈퍼노바 헬멧을 손에 넣습니다.");
            }
            Ui.Refresh();
        }

        /// <summary>리리 윌리엄스 — 어린 천재: 자원을 소비해 진척 카운터 1개(라운드당 1회).</summary>
        public void IronheartChildProdigy()
        {
            if (RequirePlayerPhase() == false) return;
            // 웨이브5 재검사 — 원문에 소진 비용이 없다(자원 소비만). 소진 상태에서도 쓸 수 있다.
            // v3.7 (5-3) — 화면에 보이는 일상 면(29001b/02b/03b)의 버전으로 효과를 고른다.
            int version = IronheartVersion;
            if (AlterDef != null)
            {
                if (AlterDef.Code == "29001b") version = 1;
                else if (AlterDef.Code == "29002b") version = 2;
                else if (AlterDef.Code == "29003b") version = 3;
            }
            // 웨이브5 재검사 — 버전 교체는 다른 아이덴티티 카드로 바꾸는 것이라, 라운드당 1회
            //   제한은 그 버전 카드의 능력에만 걸린다. 레벨 업 뒤 새 버전의 '어린 천재'는
            //   같은 라운드에도 다시 쓸 수 있다(형태 전환 제한은 별개로 그대로 적용된다).
            string childCode = version == 3 ? "29003b" : version == 2 ? "29002b" : "29001b";
            if (!LimitUsage.CanUse(Cards.LimitRegistry.ForAbility(childCode, "child-prodigy"), Identity, Active)) { Say("어린 천재는 라운드당 1회만 사용할 수 있습니다."); Ui.Sound(SoundKind.Deny); return; }
            // v1: [mental] 1 / v2: [mental] 1 또는 아무 2 / v3: 아무 1
            int cost = 1;
            bool requireMental = version == 1;
            if (version == 2)
            {
                var pick = new ChoicePrompt { Title = "어린 천재", PreviewCode = HeroDef.Code, CancelLabel = "취소" };
                pick.Add("[mental] 자원 1개를 소비한다");
                pick.Add("원하는 종류의 자원 2개를 소비한다");
                int i = Choose(pick);
                if (i < 0) { Say("어린 천재: 취소"); return; }
                if (i == 1) { cost = 2; requireMental = false; }
            }
            var opts = BuildPaymentOptions(null);
            if (!requireMental) opts = opts.Where(o => o.Value > 0).ToList();
            else opts = opts.Where(o => o.Type == "mental" || o.Type == "wild").ToList();
            if (opts.Count == 0) { Say("어린 천재: 낼 자원이 없습니다."); Ui.Sound(SoundKind.Bad); return; }
            var req = new PaymentRequest
            {
                Title = "어린 천재",
                Message = requireMental ? "[mental] 자원 1개를 소비합니다." : $"자원 {cost}개를 소비합니다.",
                Card = HeroDef,
                Cost = cost,
                RequireEnergy = false
            };
            req.Options.AddRange(opts);
            PaymentResult pay = Ui.Pay(req);
            if (pay == null || pay.Cancelled) { Say("어린 천재: 취소"); return; }
            if (requireMental && !pay.HasType("mental")) { Say("어린 천재: [mental] 자원이 필요합니다."); Ui.Sound(SoundKind.Deny); return; }
            ApplyPayment(pay, cost);
            LimitUsage.TryConsume(Cards.LimitRegistry.ForAbility(childCode, "child-prodigy"), Identity, Active);
            W5FMarkThisRound("ironheart-child");
            W5FAddProgress(1, "어린 천재");
            Ui.Refresh();
        }

        /// <summary>SP//dr 정비 — 슈트를 소진하고 카드 2장을 뽑는다.</summary>
        public void SpdrMaintenance()
        {
            if (RequirePlayerPhase() == false) return;
            // 웨이브5 재검사 — 정비 비용은 슈트 소진뿐이다. 페니 파커를 소진시키지 않는다.
            Card suit = W5FInactiveSuit;
            if (suit == null) { Say("정비: SP//dr 슈트가 플레이 영역에 없습니다."); Ui.Sound(SoundKind.Bad); return; }
            if (suit.Exhausted) { Say("정비: SP//dr 슈트가 이미 소진되었습니다."); Ui.Sound(SoundKind.Deny); return; }
            suit.Exhausted = true;
            Say("정비: SP//dr 슈트를 소진하고 카드 2장을 뽑습니다.");
            DrawToHand(2);
            Ui.Refresh();
        }

        /// <summary>최고 효율 — 진척 카운터 1개 → 적 하나에게 피해 2.</summary>
        public void IronheartMaximumEfficiency()
        {
            if (RequirePlayerPhase() == false) return;
            if (Form != Form.Hero) { Say("최고 효율은 히어로 형태에서만 사용할 수 있습니다."); Ui.Sound(SoundKind.Deny); return; }
            // 웨이브5 재검사 — 원문에 소진 비용이 없다(진척 카운터 제거만). 공격이 아니라 경호도 무시한다.
            if (Identity.Counters <= 0) { Say("최고 효율: 진척 카운터가 없습니다."); Ui.Sound(SoundKind.Deny); return; }
            Card target = PickEnemy("최고 효율 — 피해 2", true, true, true);
            if (target == null) return;
            Identity.Counters--;
            Say($"최고 효율: 진척 카운터 1개 제거 → {target.Name}에게 피해 2");
            Ui.Animate(AnimKind.HeroStrike, target.Uid, "2");
            Ui.Pause(200);
            DealDamage(target, 2, false, "최고 효율", true);
            Ui.Refresh();
        }

        // ══════════════════════════════════════════════════════ 기본 능력 뒤 반응

        /// <summary>
        /// 세상의 무게(28021) — 의무가 플레이 영역에 있는 동안 슈퍼노바 헬멧(28009)은
        /// 어떤 경로로도 준비될 수 없다. TryReady·상태 단계 일괄 준비가 이 판정을 본다.
        /// </summary>
        public bool W5FCannotReady(Card c)
        {
            if (c == null || c.Def == null || c.Def.Code != "28009") return false;
            return Players.Any(p => p.Play.Any(x => x.Def != null && x.Def.Code == "28021" && !IsTextBlanked(x)));
        }

        /// <summary>기본 능력(저지·공격·방어) 뒤 — 노바의 슈퍼노바 헬멧 준비.</summary>
        public void W5FAfterBasicPower()
        {
            if (GameEnded || !IsNova || Form != Form.Hero) return;
            if (HeroTriggersBlocked) return;   // v3.5 27153 유도된 공황
            Card helmet = Play.FirstOrDefault(c => c.Def.Code == "28009");
            if (helmet == null || !helmet.Exhausted) return;
            if (W5FCannotReady(helmet)) { Say("세상의 무게: 슈퍼노바 헬멧은 준비될 수 없습니다."); return; }
            // 웨이브5 재검사(28001a) — "<b>Response</b>: After you use one of Nova's basic
            //   powers…, ready Supernova Helmet." 선택 반응이라 묻고, 준비는 TryReady로
            //   보내 준비 금지·추가 비용(24027)을 우회하지 않는다(퀵실버 14001a와 같은 처리).
            var p = new ChoicePrompt
            {
                Title = "노바",
                Message = "기본 능력을 사용했습니다. 노바의 반응으로 슈퍼노바 헬멧을 준비시킬까요?",
                PreviewCode = "28001a",
                Mode = ChoiceMode.Interrupt,
                CancelLabel = "넘어간다"
            };
            p.Add("슈퍼노바 헬멧을 준비시킨다");
            if (Choose(p) != 0) return;
            if (!Play.Contains(helmet) || !helmet.Exhausted) return;
            if (TryReady(helmet, "노바"))
            {
                Say("슈퍼노바 헬멧: 기본 능력을 사용한 뒤 준비됩니다.");
                Ui.Refresh();
            }
        }

        /// <summary>기본 회복 뒤 — 스파이더햄 카툰 파워.</summary>
        public void W5FAfterBasicRecover()
        {
            if (GameEnded || !IsSpiderHam || Form != Form.AlterEgo) return;
            if (IsTextBlanked(Identity)) return;
            // 구간29 P3 — 선택 반응이라 사용 여부를 묻는다.
            var p = new ChoicePrompt { Title = "피터 포커", Message = "기본 회복을 했습니다. 카툰 파워 반응으로 카툰 카운터 1개를 놓을까요?", PreviewCode = "30001b", Mode = ChoiceMode.Interrupt, CancelLabel = "넘어간다" };
            p.Add("카툰 카운터 1개를 놓는다");
            if (Choose(p) != 0) return;
            W5FAddToon(1, "카툰 파워");
        }

        /// <summary>아이덴티티가 피해를 받은 뒤 — 스파이더 넌센스.</summary>
        public void W5FAfterIdentityDamage(int amount)
        {
            // 웨이브5 재검사 — 스파이더 넌센스는 히어로 면 능력이라 일상 형태 피해에는 안 붙는다.
            if (GameEnded || amount <= 0 || !IsSpiderHam || Form != Form.Hero) return;
            if (HeroTriggersBlocked) return;   // v3.5 27153
            if (IsTextBlanked(Identity)) return;
            // 구간29 P3 — 선택 반응이라 사용 여부를 묻는다.
            var p = new ChoicePrompt { Title = "스파이더햄", Message = "피해를 받았습니다. 스파이더 넌센스 반응으로 카툰 카운터 1개를 놓을까요?", PreviewCode = "30001a", Mode = ChoiceMode.Interrupt, CancelLabel = "넘어간다" };
            p.Add("카툰 카운터 1개를 놓는다");
            if (Choose(p) != 0) return;
            W5FAddToon(1, "스파이더 넌센스");
        }

        /// <summary>
        /// 노바가 적을 격파하거나 음모의 마지막 위협을 제거했을 때 — 노바 포스 해방(28006).
        /// 구간28 판단3 — "Nova defeats / Nova removes"라 격파·제거 주체가 노바 플레이어일
        /// 때만 발동한다. credit 이 null 이면 격파 주체가 없는 것이라 발동하지 않는다.
        /// </summary>
        public void W5FOnVictoryTrigger(PlayerState credit = null)
        {
            if (GameEnded) return;
            PlayerState nova = Players.FirstOrDefault(p => p != null && !p.Defeated && p.NovaForceThisRound
                && p.HeroDef != null && p.HeroDef.Code == "28001a");
            if (nova == null) return;
            if (credit != nova) return;
            using (As(nova))
            {
                if (Form != Form.Hero) return;
                Say("노바 포스 해방: 노바를 준비시키고 카드 1장을 뽑습니다.");
                // 웨이브5 재검사(28006) — 준비는 TryReady로 보내 준비 금지·추가 비용을 우회하지
                //   않는다. 준비되지 않아도 카드 1장은 뽑는다(효과 문장은 한 문장이다).
                if (Identity.Exhausted) TryReady(Identity, "노바 포스 해방");
                DrawToHand(1);
                Ui.Refresh();
            }
        }

        // ══════════════════════════════════════════════════════ 1회 제한 표시

        private readonly Dictionary<string, int> _w5RoundMarks = new Dictionary<string, int>(StringComparer.Ordinal);
        private readonly Dictionary<string, string> _w5PhaseMarks = new Dictionary<string, string>(StringComparer.Ordinal);
        private string _w5PhaseStamp = "";

        public bool W5FOnceThisRound(string key)
        {
            return _w5RoundMarks.ContainsKey(key) && _w5RoundMarks[key] == Round;
        }

        public void W5FMarkThisRound(string key) { _w5RoundMarks[key] = Round; }

        public bool W5FOnceThisPhase(string key)
        {
            string stamp = Round + "/" + (int)Phase;
            if (!string.Equals(stamp, _w5PhaseStamp, StringComparison.Ordinal))
            {
                _w5PhaseStamp = stamp;
                _w5PhaseMarks.Clear();
            }
            return _w5PhaseMarks.ContainsKey(key);
        }

        public void W5FMarkThisPhase(string key)
        {
            string stamp = Round + "/" + (int)Phase;
            if (!string.Equals(stamp, _w5PhaseStamp, StringComparison.Ordinal))
            {
                _w5PhaseStamp = stamp;
                _w5PhaseMarks.Clear();
            }
            _w5PhaseMarks[key] = "";
        }

        // ══════════════════════════════════════════════════════ 수치 보정

        /// <summary>이번 판 히어로의 추가 체력(광자 블래스터·추진 제트).</summary>
        public int W5FHeroHpBonus()
        {
            int hp = 0;
            if (Play.Any(c => c.Def.Code == "29012" && !IsTextBlanked(c))) hp += 2;
            if (Play.Any(c => c.Def.Code == "29013" && !IsTextBlanked(c))) hp += 2;
            return hp;
        }

        /// <summary>히어로 공격 보정 — 거대 나무 망치.</summary>
        public int W5FHeroAtkBonus()
        {
            if (Form == Form.Hero && Play.Any(c => c.Def.Code == "30010" && !IsTextBlanked(c))) return 1;
            return 0;
        }

        /// <summary>히어로 저지 보정 — 유기 거미줄.</summary>
        public int W5FHeroThwBonus()
        {
            if (Form == Form.Hero && Play.Any(c => c.Def.Code == "30011" && !IsTextBlanked(c))) return 1;
            return 0;
        }

        /// <summary>동료 최대 체력 보정 — VEN#m의 심 카운터 · 스노우가드의 변화 카운터.</summary>
        public int W5FAllyHpBonus(Card ally)
        {
            if (ally == null || ally.Def == null) return 0;
            // 웨이브5 재검사 — VEN#m(31003) 심 카운터는 공격·저지만 올린다. 체력은 올리지 않는다.
            if (ally.Def.Code == "29023" && ally.Counters == 3 && !IsTextBlanked(ally)) return 5;
            return 0;
        }

        /// <summary>동료 공격·저지 보정 — VEN#m(심) · 스노우가드(변화).</summary>
        public int W5FAllyAtkBonus(Card ally)
        {
            if (ally == null || ally.Def == null) return 0;
            if (ally.Def.Code == "31003") return ally.Counters;
            if (ally.Def.Code == "29023" && ally.Counters == 1 && !IsTextBlanked(ally)) return 3;
            return 0;
        }

        public int W5FAllyThwBonus(Card ally)
        {
            if (ally == null || ally.Def == null) return 0;
            if (ally.Def.Code == "31003") return ally.Counters;
            if (ally.Def.Code == "29023" && ally.Counters == 2 && !IsTextBlanked(ally)) return 3;
            return 0;
        }

        /// <summary>적 공격 보정 — 아르마딜로의 중무장 돌격 · 즈작스 · 인헤리터 · 루시아.</summary>
        public int W5FEnemyAtkBonus(Card enemy)
        {
            if (enemy == null || enemy.Def == null) return 0;
            int v = 0;
            // 중무장 돌격(28028): 강인함 상태 카드를 가진 적 각각 공격 +3.
            // 웨이브5 재검사 — 비비안(29024) 등으로 본문이 무효면 +3도 꺼진다.
            if (SideSchemes.Any(s => s.Def.Code == "28028" && !IsTextBlanked(s)) && enemy.Tough) v += 3;
            // 즈작스(29037): 교전 중인 플레이어가 조종하는 카드의 [energy] 자원 총수.
            if (enemy.Def.Code == "29037" && !IsTextBlanked(enemy))
            {
                PlayerState owner = enemy.EngagedWith ?? Active;
                v += W5FEnergyResourceCount(owner);
            }
            // 몰룬(30036): [[인헤리터]] 하수인 각각 공격 +1.
            // 웨이브5 재검사 — 몰룬이 플레이 영역에 있을 때만(전에는 인헤리터면 무조건 +1이었다).
            if (enemy.Def.Kind == CardType.Minion && HasTrait(enemy, "Inheritor") &&
                Minions.Any(m => m.Def.Code == "30036" && !IsTextBlanked(m))) v += 1;
            // 루시아 폰 바르다스(29030): 강인함 상태 카드를 가진 동안 공격 +1.
            if (enemy.Def.Code == "29030" && enemy.Tough && !IsTextBlanked(enemy)) v += 1;
            // 워브링어(28023): 손패의 인쇄 [wild] 자원 카드 1장당 공격 +1. 본문이 무효면 없다.
            if (enemy.Def.Code == "28023" && !IsTextBlanked(enemy)) v += W5FHandWildCount();
            return v;
        }

        /// <summary>적 암약 보정 — 루시아(강인함 동안 +1).</summary>
        public int W5FEnemySchemeBonus(Card enemy)
        {
            if (enemy != null && enemy.Def != null && enemy.Def.Code == "29030" && enemy.Tough && !IsTextBlanked(enemy)) return 1;
            return 0;
        }

        /// <summary>적 최대 체력 보정 — 사이보그 기술 · 즈작스 · 일렉트로.</summary>
        public int W5FEnemyHpBonus(Card enemy)
        {
            if (enemy == null || enemy.Def == null) return 0;
            int v = 0;
            if (enemy.Attachments.Any(a => a.Def.Code == "29031" && !IsTextBlanked(a))) v += 3;
            // v3.8 — 더 후드 '약탈당한 무기고' 장착(24038 홀로 실드 +4 · 24040 기술 건틀릿 +3).
            //  예전에는 장착 핸들러가 MaxHp 를 직접 올렸는데, 하수인이 새로 등장할 때마다 부르는
            //  이 재계산이 그 보정을 지워 **피해가 최대 체력을 넘는 하수인**이 보드에 남았다.
            v += 4 * enemy.Attachments.Count(a => a.Def != null && a.Def.Code == "24038");
            v += 3 * enemy.Attachments.Count(a => a.Def != null && a.Def.Code == "24040");   // 24040은 2장이라 중복 장착 시 각각 +3
            // 게이트키퍼(32044): 장착된 하수인 체력 +2(여러 장이면 각각, 본문 무효면 없음 — 웨이브6 검수 A).
            v += 2 * enemy.Attachments.Count(a => a.Def != null && a.Def.Code == "32044" && !IsTextBlanked(a));
            if (enemy.Def.Code == "29037" && !IsTextBlanked(enemy)) v += W5FEnergyResourceCount(enemy.EngagedWith ?? Active);
            if (enemy.Def.Code == "31032" && !IsTextBlanked(enemy)) v += enemy.Attachments.Sum(a => a.Def != null ? a.Def.Res.Count(r => r == "energy") : 0);   // 구간29 P4 — 인쇄 아이콘 단위
            // 웨이브5 재검사 C — 27122 심비오트 괴수: 심비오트 환경이 있는 동안 체력 +3(동적).
            if (enemy.Def.Code == "27122" && !IsTextBlanked(enemy) && SmSymbioteEnvironments().Count > 0) v += 3;
            // 웨이브5 재검사 D — 27172 오랜 원한: 장착된 동안 체력 +1(떠나면 재계산으로 사라진다).
            v += enemy.Attachments.Count(a => a.Def != null && a.Def.Code == "27172" && !IsTextBlanked(a));
            // Wave 9 — 하이드라 암살조(54029): 각 [[하이드라]] 하수인 체력 +2.
            if (enemy.Def.Kind == CardType.Minion && HasTrait(enemy, "Hydra"))
                v += 2 * SideSchemes.Count(s => s.Def != null && s.Def.Code == "54029" && !IsTextBlanked(s));
            // Wave 11 중앙 검수 — 조직 범죄(60174): 각 하수인 체력 +2.
            if (enemy.Def.Kind == CardType.Minion)
                v += 2 * SideSchemes.Count(s => s.Def != null && s.Def.Code == "60174" && !IsTextBlanked(s));
            return v;
        }

        /// <summary>적 보복 보정 — 사이보그 기술 · 인헤리터 베르나.</summary>
        public int W5FEnemyRetaliateBonus(Card enemy)
        {
            if (enemy == null || enemy.Def == null) return 0;
            int v = 0;
            if (enemy.Attachments.Any(a => a.Def.Code == "29031" && !IsTextBlanked(a))) v += 1;
            // 웨이브5 재검사 — 베르나가 플레이 영역에 있을 때만 보복 1을 얻는다.
            if (enemy.Def.Kind == CardType.Minion && HasTrait(enemy, "Inheritor") &&
                Minions.Any(m => m.Def.Code == "30038" && !IsTextBlanked(m))) v += 1;
            return v;
        }

        /// <summary>반격(보복)에도 적용 — 29031 사이보그 기술.</summary>
        public int W5FRetaliateBonus(Card c)
        {
            if (c == null || c.Def == null) return 0;
            if (c.Attachments.Any(a => a.Def.Code == "29031" && !IsTextBlanked(a))) return 1;
            return 0;
        }

        /// <summary>플레이어 한 명이 조종하는 카드의 인쇄 [energy] 자원 총수(손패 포함 아님).</summary>
        public int W5FEnergyResourceCount(PlayerState p)
        {
            if (p == null) return 0;
            int n = 0;
            using (As(p))
            {
                foreach (Card c in Play)
                {
                    n += c.Def.Res.Count(r => r == "energy");
                    foreach (Card a in c.Attachments) n += a.Def.Res.Count(r => r == "energy");
                }
                foreach (Card a in Identity.Attachments) n += a.Def.Res.Count(r => r == "energy");
            }
            return n;
        }

        /// <summary>손패의 인쇄 [energy] 자원 총수.</summary>
        public int W5FHandEnergyCount()
        {
            int n = 0;
            // 웨이브5 재검사 — 통제 불능(29038)이 붙어 있으면 손패의 기본 자원을 전부 [energy]로 취급한다.
            bool haywire = Identity != null && Identity.Attachments.Any(a => a.Def.Code == "29038" && !IsTextBlanked(a));
            foreach (Card c in Hand) n += haywire ? c.Def.Res.Count : c.Def.Res.Count(r => r == "energy");
            return n;
        }

        /// <summary>손·조종 카드·버린 더미의 인쇄 [wild] 자원 총수(전쟁이 부른다).</summary>
        public int W5FWildResourceTotal()
        {
            int n = 0;
            foreach (Card c in Hand) n += c.Def.Res.Count(r => r == "wild");
            foreach (Card c in Play) n += c.Def.Res.Count(r => r == "wild");
            foreach (Card c in Discard) n += c.Def.Res.Count(r => r == "wild");
            // 웨이브5 재검사(28025) — "cards under your control"에는 아이덴티티·동료 등에
            //   장착된 카드도 들어간다(장착물은 Play 목록에 없다).
            if (Identity != null)
                foreach (Card a in Identity.Attachments) n += a.Def.Res.Count(r => r == "wild");
            foreach (Card c in Play)
                foreach (Card a in c.Attachments) n += a.Def.Res.Count(r => r == "wild");
            return n;
        }

        /// <summary>전쟁을 배달하다(28024) ★부스트 — 손패의 인쇄 [wild] 카드 1장마다 메인 음모에 위협 1.</summary>
        public bool ResolveNovaBoost(Card boost, bool attackDealtDamage)
        {
            if (boost == null || boost.Def == null) return false;
            return Cards.CardSystem.TryBoost(this, boost, attackDealtDamage, "nova");
        }

        /// <summary>구간29 E5 — 스팟(31036)이 초과 피해로 격파됐는가(격파 처리 전 기록).</summary>
        public bool W5FSpotExcessDefeat;

        /// <summary>웹 워리어 캐릭터를 조종하는 플레이어(없으면 null).</summary>
        public PlayerState W5FWebWarriorOwner()
        {
            foreach (PlayerState p in PlayersInPlayerOrder())
            {
                if (p.Defeated) continue;
                using (As(p))
                {
                    // 구간29 E9 — "[[Web-Warrior]] character"라 서포트 등 비캐릭터 카드는 세지 않는다.
                    // 일상 형태 아이덴티티도 캐릭터가 아니다.
                    if (p.Form == Form.Hero && HasTrait(Identity, "Web-Warrior")) return p;
                    if (Play.Any(c => c.Def.Kind == CardType.Ally && HasTrait(c, "Web-Warrior"))) return p;
                }
            }
            return null;
        }

        /// <summary>웹 워리어 캐릭터가 플레이 영역에 있는가.</summary>
        public bool W5FWebWarriorInPlay() => W5FWebWarriorOwner() != null;

        /// <summary>웨이브5 재검사 — 이 플레이어가 [[웹 워리어]] 캐릭터(아이덴티티·동료)를 조종하는가.</summary>
        public bool W5FControlsWebWarriorCharacter(PlayerState p)
        {
            if (p == null || p.Defeated) return false;
            using (As(p))
            {
                if (p.Form == Form.Hero && HasTrait(Identity, "Web-Warrior")) return true;
                return Play.Any(c => c.Def.Kind == CardType.Ally && HasTrait(c, "Web-Warrior"));
            }
        }

        /// <summary>
        /// 웨이브5 재검사·구간 C — 스칼렛 스파이더(30020): 조우 카드를 공개하려 할 때 종류를
        /// 먼저 선언한 뒤 그 카드를 본다. 맞으면 스칼렛 스파이더에게 피해 1을 주고 카드 1장을 뽑는다.
        /// 호출처(Encounter.RevealDrawnEncounterCard)가 공개 로그·상세 창보다 먼저, 취소 불가
        /// 분기 밖에서 부르므로 선언 창에 카드 이름·종류가 새지 않고 취소 불가 카드에서도 뜬다.
        /// </summary>
        public void W5FOfferScarletSpider(Card revealed)
        {
            if (revealed == null || GameEnded) return;
            Card scarlet = Play.FirstOrDefault(c => c.Def.Code == "30020" && !IsTextBlanked(c));
            if (scarlet == null) return;
            var ask = new ChoicePrompt { Title = "스칼렛 스파이더", Message = "공개할 조우 카드의 종류를 외우시겠습니까?", PreviewCode = "30020", CancelLabel = "넘어간다" };
            ask.Add("사용한다 — 종류를 외운다");
            if (Choose(ask) != 0) return;
            var types = new List<KeyValuePair<string, CardType>>
            {
                new KeyValuePair<string, CardType>("하수인", CardType.Minion),
                new KeyValuePair<string, CardType>("부가 음모", CardType.SideScheme),
                new KeyValuePair<string, CardType>("배반", CardType.Treachery),
                new KeyValuePair<string, CardType>("장착", CardType.Attachment),
                new KeyValuePair<string, CardType>("의무", CardType.Obligation),
                new KeyValuePair<string, CardType>("환경", CardType.Environment),
            };
            var pick = new ChoicePrompt { Title = "스칼렛 스파이더", Message = "카드 종류 하나를 외우세요.", PreviewCode = "30020", Cancelable = false };
            foreach (var t in types) pick.Add(t.Key, t.Value);
            int i = Choose(pick);
            if (i < 0 || i >= pick.Options.Count) return;
            CardType named = (CardType)pick.Options[i].Tag;
            Say($"스칼렛 스파이더: '{types[i].Key}'(을)를 외우고 '{revealed.Name}'을(를) 봅니다.");
            if (revealed.Def.Kind == named)
            {
                Say("스칼렛 스파이더: 맞혔습니다. 피해 1점을 받고 카드 1장을 뽑습니다.");
                DealDamage(scarlet, 1, false, "스칼렛 스파이더");
                if (!GameEnded) DrawToHand(1);
            }
            else Say("스칼렛 스파이더: 틀렸습니다.");
            Ui.Refresh();
        }

        // ══════════════════════════════════════════════════════ 뒷면 부스트 카드 (솔루스 30037)

        /// <summary>
        /// 웨이브5 구간 C — 적(빌런·하수인)이 뒷면 부스트 카드를 들고 있는가.
        /// 정식 보관소는 <see cref="Card.FacedownBoosts"/>이고, 옛 솔루스 핸들러가
        /// Attachments에 넣어 둔 뒷면 카드(Zone=SetAside인 것만 — 실제 장착물은 Zone=Play)도
        /// 같은 것으로 본다(진행 중 세이브 호환).
        /// </summary>
        /// <summary>뒷면 부스트로 쓸 수 있는 카드인가 — 조우 카드만.
        /// 봇 검수: 토드 2.0·늑대인간 무리 아래 뒷면으로 숨긴 플레이어 카드
        /// (업그레이드·동료)도 FaceDown+SetAside 장착물이라 옛 판정이 부스트로
        /// 끌고 나와 소모·증발시켰다. 숨긴 카드는 부스트가 아니다.</summary>
        public static bool IsFacedownBoostCard(Card c) =>
            c != null && c.Def != null && c.Def.Faction == Faction.Encounter;

        public bool W5FHasFacedownBoost(Card enemy)
        {
            if (enemy == null) return false;
            if (enemy.FacedownBoosts.Any(IsFacedownBoostCard)) return true;
            return enemy.Attachments.Any(a => IsFacedownBoostCard(a) && a.FaceDown && a.Zone == Zone.SetAside);
        }

        /// <summary>
        /// 웨이브5 구간 C — 활성화하는 적의 뒷면 부스트 카드를 이번 활성화의 부스트 더미로 옮긴다.
        /// 빌런 쪽 <c>MtsTakeFacedownBoosts</c>의 일반화: DrawBoostCards가 활성화 적 기준으로 부르므로
        /// 하수인 활성화가 빌런의 뒷면 부스트를 가로채지 않고, 솔루스(30037)처럼 악당 키워드로
        /// 새 부스트 1장을 받는 하수인은 뒷면 1장까지 합쳐 총 2장을 공개·합산한다.
        /// 아이콘 합산·★부스트 해결·버리기는 DrawBoostCards/ResolveBoostEffects 정상 경로를 탄다.
        /// </summary>
        public int W5FTakeFacedownBoosts(Card enemy, List<Card> into)
        {
            if (enemy == null || into == null) return 0;
            int n = 0;
            foreach (Card c in enemy.FacedownBoosts.Where(IsFacedownBoostCard).ToList())
            {
                enemy.FacedownBoosts.Remove(c);
                c.FaceDown = false;
                c.Host = null;
                c.Zone = Zone.EncounterDeck;
                into.Add(c);
                n++;
            }
            foreach (Card c in enemy.Attachments.Where(a => IsFacedownBoostCard(a) && a.FaceDown && a.Zone == Zone.SetAside).ToList())
            {
                enemy.Attachments.Remove(c);
                c.FaceDown = false;
                c.Host = null;
                c.Zone = Zone.EncounterDeck;
                into.Add(c);
                n++;
            }
            if (n > 0) Say($"{enemy.Name}에게 놓여 있던 뒷면 부스트 카드 {n}장을 부스트로 공개합니다.");
            return n;
        }

        /// <summary>
        /// 웨이브5 구간 C — 적이 활성화 전에 플레이를 떠나면 뒷면 부스트 카드는 조우 버린 더미로 간다
        /// (장착물 정리와 같은 취급). Game.DefeatMinion이 부른다.
        /// </summary>
        public void W5FDiscardFacedownBoosts(Card enemy)
        {
            if (enemy == null || enemy.FacedownBoosts.Count == 0) return;
            foreach (Card c in enemy.FacedownBoosts.ToList())
            {
                enemy.FacedownBoosts.Remove(c);
                if (c == null) continue;
                c.FaceDown = false;
                c.Host = null;
                // 플레이어 카드가 섞여 있으면 조우 버린 더미가 아니라 소유자 쪽으로.
                if (IsFacedownBoostCard(c)) ToEncounterDiscard(c);
                else DiscardPlayerCard(c);
            }
        }

        // ══════════════════════════════════════════════════════ 비용·플레이 제한

        /// <summary>사악한 동기 3/3 — 비용 감소(구역 스캔).</summary>
        public int W5FCostReduction(CardDef def)
        {
            if (def == null) return 0;
            if (def.Code == "29008" && IsIronheart) return Math.Max(0, IronheartVersion);
            return 0;
        }

        /// <summary>플레이 제한 — 특성/체력 조건과 고유 규칙.</summary>
        public string W5FPlayBlock(Card card)
        {
            if (card == null || card.Def == null) return null;
            string code = card.Def.Code;
            // 아이덴티티 특성 조건
            if (code == "28010" || code == "28018" || code == "29033" || code == "29034" || code == "29035" ||
                code == "29025")
            {
                bool champion = HasTrait(Identity, "Champion");
                bool genius = HasTrait(Identity, "Genius");
                if (code == "28018" ? !(champion || genius) : !champion)
                    return $"{card.Def.Ko}: 아이덴티티가 [[챔피언]] 특성을 가졌을 때만 플레이할 수 있습니다.";
            }
            // 웨이브5 재검사 — 전력투구·밀고 나가기는 히어로 소진이 비용이라 소진 상태면 낼 수 없다.
            if ((code == "29017" || code == "29018") && Identity != null && Identity.Exhausted)
                return $"{card.Def.Ko}: 히어로를 소진해야 하는데 이미 소진되었습니다.";
            if (code == "29027" && !HasTrait(Identity, "Genius"))
                return "독창성: 아이덴티티가 [[천재]] 특성을 가졌을 때만 플레이할 수 있습니다.";
            if ((code == "31023" || code == "31024") && (HeroDef == null || HeroDef.Hp < 14))
                return $"{card.Def.Ko}: 아이덴티티가 기본 체력 14 이상일 때만 플레이할 수 있습니다.";
            // 웨이브5 검수 — 고도 우위(28027)에는 "Play only if [[Aerial]]" 제한이 없다.
            // 비행 특성이 있을 때만 피해 감소가 켜지고, 턴 시작에 버려질 뿐이다.
            if (code == "28012" || code == "28026")
            {
                if (!HasTrait(Identity, "Aerial") && !Active.Aerial)
                    return $"{card.Def.Ko}: 아이덴티티가 [[비행]] 특성을 가졌을 때만 플레이할 수 있습니다.";
            }
            // [[웹 워리어]] 카드를 조종하고 있을 때만
            // 웨이브5 재검사 — 30022 팀 빌딩 훈련에는 이 제한이 없고, 30021 SP//dr에 있다.
            if (code == "30020" || code == "30021" || code == "31021" || code == "31022")
            {
                if (!W5FHasOtherWebWarriorCard()) return $"{card.Def.Ko}: [[웹 워리어]] 카드를 조종하고 있을 때만 플레이할 수 있습니다.";
            }
            return null;
        }

        private bool W5FHasOtherWebWarriorCard()
        {
            if (HasTrait(Identity, "Web-Warrior")) return true;
            return Play.Any(c => c.Def.Kind != CardType.Hero && c.Def.Kind != CardType.AlterEgo && HasTrait(c, "Web-Warrior"));
        }

        // ══════════════════════════════════════════════════════ 자원 선택지

        /// <summary>사악한 동기 3/3 자원 선택지 — 슈퍼노바 헬멧 · 카툰 카운터 · 동기화율.</summary>
        public void W5FAddResourceOptions(List<ResourceOption> opts, Card playing)
        {
            if (opts == null) return;
            // 슈퍼노바 헬멧 — 소진 → [wild] 1.
            Card helmet = Play.FirstOrDefault(c => c.Def.Code == "28009" && !c.Exhausted && !IsTextBlanked(c));
            if (helmet != null && Form == Form.Hero)
            {
                opts.Add(new ResourceOption
                {
                    Id = "novasuit:" + helmet.Uid,
                    Label = "슈퍼노바 헬멧 (만능 1)",
                    Type = "wild",
                    Value = 1,
                    Card = helmet,
                    Source = "novasuit"
                });
            }
            // 카툰 카운터 — 각각 [wild] 자원처럼.
            if (IsSpiderHam && Form == Form.Hero && Identity != null && Identity.Counters > 0 && !IsTextBlanked(Identity))   // 구간29 P2 — 히어로 면 능력
            {
                int n = Identity.Counters;   // 웨이브5 재검사 — 카운터 전부를 자원으로 쓸 수 있다(4개 상한 제거)
                for (int i = 0; i < n; i++)
                {
                    opts.Add(new ResourceOption
                    {
                        Id = "toon:" + i,
                        Label = $"카툰 카운터 (만능 1) [{i + 1}/{Identity.Counters}]",
                        Type = "wild",
                        Value = 1,
                        Card = Identity,
                        Source = "toon"
                    });
                }
            }
            // 동기화율 — [[인터페이스]] 업그레이드를 소진해 그 자원을 생성.
            if (IsSpDr && Form == Form.Hero)
            {
                foreach (Card up in W5FInterfaceUpgrades())
                {
                    if (up.Exhausted || up.Def.Res.Count == 0 || IsTextBlanked(up)) continue;
                    var counts = new Dictionary<string, int>();
                    foreach (string r in up.Def.Res)
                    {
                        if (!counts.ContainsKey(r)) counts[r] = 0;
                        counts[r]++;
                    }
                    foreach (KeyValuePair<string, int> kv in counts)
                    {
                        opts.Add(new ResourceOption
                        {
                            Id = "synratio:" + up.Uid + ":" + kv.Key,
                            Label = $"{up.Name} (동기화율 · {CardText.IconsKo(kv.Key, kv.Value)})",
                            Type = kv.Key,
                            Value = kv.Value,
                            Card = up,
                            Source = "synratio"
                        });
                    }
                }
            }
        }

        /// <summary>결제로 동기화율을 썼는가.</summary>
        public static bool W5FPaidWithSyncRatio(PaymentResult pay)
        {
            return pay != null && pay.Used.Any(o => o.Source == "synratio");
        }

        // ══════════════════════════════════════════════════════ 피해 방지 · 공격 난입

        /// <summary>공격 피해 방지 난입 — 방사능 장막(28003) · 카툰 물리학(30009) · 에너지 배리어(31018) · 역장 발생기(31019).</summary>
        public List<ReactionOffer> W5FAttackInterruptOffers(int[] box, Card attacker)
        {
            var list = new List<ReactionOffer>();

            // 역장 투사(28003) — 손패, 공격 피해 3 방지 / [wild] 지불이면 적 하나 피해 3.
            list.Add(new ReactionOffer
            {
                Name = "역장 투사",
                Label = "공격 피해 3 방지",
                Detail = "역장 투사 (손패)",
                Code = "28003",
                Title = "역장 투사",
                MessageOf = () => $"피해 {box[0]}점 중 3점을 방지할까요?",
                // v3.15.22 항목 18 — "a friendly character"라 전 플레이어 손패에서 쓸 수 있다
                //   (Hero Interrupt라 소유자가 히어로 형태여야 함).
                Available = () => !GameEnded && box[0] > 0 &&
                    FindInterruptHandCard("28003", true, out _) != null,
                Use = () =>
                {
                    Card ff = FindInterruptHandCard("28003", true, out PlayerState owner);
                    if (ff == null) return false;
                    PaymentResult pay = null;
                    using (As(owner))
                    {
                        int cost = ComputeCost(ff.Def);
                        if (cost > 0)
                        {
                            var req = new PaymentRequest
                            {
                                Title = "역장 투사", CardKo = "역장 투사", Card = ff.Def, PlayingCard = ff, Cost = cost
                            };
                            req.Options.AddRange(BuildPaymentOptions(ff));
                            pay = Ui.Pay(req);
                            if (pay == null || pay.Cancelled) return false;
                            ApplyPayment(pay, cost);
                        }
                        DiscardFromHand(ff);
                    }
                    // 웨이브5 재검사(28003) — 원문 순서대로 피해 방지를 먼저 적용하고,
                    //   [wild] 지불 시의 피해 3을 그 뒤에 준다.
                    box[0] = Math.Max(0, box[0] - 3);
                    Say($"역장 투사: 공격 피해 3점 방지 (남은 피해 {box[0]})");
                    bool wild = pay != null && pay.HasType("wild");
                    if (wild && !GameEnded)
                    {
                        using (As(owner))
                        {
                            Card t = PickEnemy("역장 투사 — 피해 3", true, true, true);
                            if (t != null) DealDamage(t, 3, false, "역장 투사", true);
                        }
                    }
                    // 웨이브5 재검사(28002) — 난입 이벤트도 "이벤트를 사용한 뒤"라
                    //   미즈 마블 반응 창이 열린다(소유자 문맥으로).
                    if (!GameEnded) using (As(owner)) W5FAfterEventPlayed(ff);
                    if (!GameEnded) using (As(owner)) W73AfterEventPlayed(ff, null);   // v3.16.2 엔젤 [[비행]] 이벤트 반응
                    return true;
                }
            });

            // 카툰 물리학(30009) — 필드, 피해 1점만 빼고 모두 방지.
            list.Add(new ReactionOffer
            {
                Name = "카툰 물리학",
                Label = "피해 1점만 빼고 모두 방지",
                Detail = "카툰 물리학 (필드)",
                Code = "30009",
                Title = "카툰 물리학",
                MessageOf = () => $"피해 {box[0]}점을 1점만 빼고 모두 방지할까요? (카툰 물리학을 버립니다.)",
                Available = () => !GameEnded && box[0] > 1 &&
                    Play.Any(c => c.Def.Code == "30009" && !IsTextBlanked(c)),
                Use = () =>
                {
                    Card cp = Play.FirstOrDefault(c => c.Def.Code == "30009" && !IsTextBlanked(c));
                    if (cp == null) return false;
                    DiscardFromPlay(cp, "카툰 물리학");
                    box[0] = 1;
                    Say("카툰 물리학: 몸을 흔들어 피해 1점만 받습니다.");
                    Ui.Animate(AnimKind.Banner, null, "카툰 물리학!");
                    return true;
                }
            });

            // 에너지 배리어(31018) — 반사 카운터 1 → 피해 1 방지 + 적 하나 피해 1.
            list.Add(new ReactionOffer
            {
                Name = "에너지 배리어",
                Label = "피해 1 방지 + 반격 1",
                Detail = "에너지 배리어 (필드)",
                Code = "31018",
                Title = "에너지 배리어",
                MessageOf = () =>
                {
                    Card b = Play.FirstOrDefault(c => c.Def.Code == "31018" && c.Counters > 0);
                    return $"피해 {box[0]}점 중 1점을 방지하고 적 하나에게 피해 1점을 줄까요? (반사 카운터 {(b != null ? b.Counters : 0)})";
                },
                Available = () => !GameEnded && box[0] > 0 && Play.Any(c => c.Def.Code == "31018" && c.Counters > 0),
                Use = () =>
                {
                    Card eb = Play.FirstOrDefault(c => c.Def.Code == "31018" && c.Counters > 0);
                    if (eb == null) return false;
                    eb.Counters--;
                    box[0] = Math.Max(0, box[0] - 1);
                    Card t = PickEnemy("에너지 배리어 — 피해 1", true, true, true);
                    if (t != null) DealDamage(t, 1, false, "에너지 배리어");
                    Say($"에너지 배리어: 피해 1점 방지 (남은 피해 {box[0]}, 반사 카운터 {eb.Counters})");
                    if (eb.Counters <= 0) DiscardFromPlay(eb, "반사 카운터 소진");
                    return true;
                }
            });

            // 역장 발생기(31019) — 강제 난입: 받을 피해만큼 에너지 카운터를 제거.
            list.Add(new ReactionOffer
            {
                Name = "역장 발생기",
                Label = "피해를 에너지 카운터로 막는다",
                Detail = "역장 발생기 (필드)",
                Code = "31019",
                Title = "역장 발생기",
                MessageOf = () =>
                {
                    Card fg = Play.FirstOrDefault(c => c.Def.Code == "31019" && c.Counters > 0);
                    return $"피해 {box[0]}점을 에너지 카운터로 막을까요? (카운터 {(fg != null ? fg.Counters : 0)})";
                },
                Available = () => !GameEnded && box[0] > 0 && Play.Any(c => c.Def.Code == "31019" && c.Counters > 0),
                Use = () =>
                {
                    Card fg = Play.FirstOrDefault(c => c.Def.Code == "31019" && c.Counters > 0);
                    if (fg == null) return false;
                    int use = Math.Min(fg.Counters, box[0]);
                    fg.Counters -= use;
                    box[0] -= use;
                    Say($"역장 발생기: 에너지 카운터 {use}개 제거 → 피해 {use}점 방지 (남은 피해 {box[0]})");
                    if (fg.Counters <= 0) DiscardFromPlay(fg, "에너지 카운터 소진");
                    return true;
                }
            });

            return list;
        }

        /// <summary>방어력 보정 난입 — 스피드 메탈 합금(31012).</summary>
        public List<ReactionOffer> W5FDefenseOffers(int[] box)
        {
            var list = new List<ReactionOffer>();
            list.Add(new ReactionOffer
            {
                Name = "스피드 메탈 합금",
                Label = "방어력 +2",
                Detail = "스피드 메탈 합금 (필드)",
                Code = "31012",
                Title = "스피드 메탈 합금",
                MessageOf = () => $"스피드 메탈 합금을 소진해 방어력 +2를 얻을까요? (방어력 {box[0]} → {box[0] + 2})",
                Available = () => !GameEnded && Form == Form.Hero &&
                    Play.Any(c => c.Def.Code == "31012" && !c.Exhausted && !IsTextBlanked(c)),
                Use = () =>
                {
                    Card sc = Play.FirstOrDefault(c => c.Def.Code == "31012" && !c.Exhausted && !IsTextBlanked(c));
                    if (sc == null) return false;
                    sc.Exhausted = true;
                    box[0] += 2;
                    Say($"스피드 메탈 합금: 방어력 +2 (총 {box[0]})");
                    return true;
                }
            });
            return list;
        }

        /// <summary>기본 공격 난입 — 거대 나무 망치(30010) · 웹 유체 압축기(31013).</summary>
        public void W5FOfferBasicAttackBoost(ref int atkValue, ref bool overkill)
        {
            if (GameEnded || Form != Form.Hero) return;
            if (IsSpiderHam)
            {
                Card ham = Play.FirstOrDefault(c => c.Def.Code == "30010" && !c.Exhausted && !IsTextBlanked(c));
                if (ham != null && Identity.Counters > 0)
                {
                    var p = new ChoicePrompt
                    {
                        Title = "거대 나무 망치",
                        Message = "거대 나무 망치를 소진하고 카툰 카운터 1개를 제거해 공격 +2와 압살을 얻을까요?",
                        PreviewCode = "30010",
                        Mode = ChoiceMode.Interrupt,
                        CancelLabel = "넘어간다"
                    };
                    p.Add("사용한다 — 공격 +2, 압살");
                    if (Choose(p) == 0)
                    {
                        ham.Exhausted = true;
                        Identity.Counters--;
                        atkValue += 2;
                        overkill = true;
                        Say("거대 나무 망치: 공격 +2, 압살 (카툰 카운터 1 제거)");
                    }
                }
            }
            if (IsSpDr)
            {
                Card wf = Play.FirstOrDefault(c => c.Def.Code == "31013" && !c.Exhausted && !IsTextBlanked(c));
                if (wf != null)
                {
                    var p = new ChoicePrompt
                    {
                        Title = "웹 유체 압축기",
                        Message = "웹 유체 압축기를 소진해 이번 공격에 공격 +2를 얻을까요?",
                        PreviewCode = "31013",
                        Mode = ChoiceMode.Interrupt,
                        CancelLabel = "넘어간다"
                    };
                    p.Add("사용한다 — 공격 +2");
                    if (Choose(p) == 0)
                    {
                        wf.Exhausted = true;
                        atkValue += 2;
                        Say("웹 유체 압축기: 이번 공격 공격 +2");
                    }
                }
            }
        }

        /// <summary>기본 저지 난입 — 정신 연결(31011) · 화려한 등장(30016).</summary>
        public void W5FOfferBasicThwartBoost(ref int amount)
        {
            if (GameEnded || Form != Form.Hero) return;
            if (!IsSpDr) return;   // 웨이브5 재검사 — 정신 연결은 SP//dr 슈트의 기본 저지에만
            Card pl = Play.FirstOrDefault(c => c.Def.Code == "31011" && !c.Exhausted && !IsTextBlanked(c));
            if (pl != null)
            {
                var p = new ChoicePrompt
                {
                    Title = "정신 연결",
                    Message = "정신 연결을 소진해 이번 저지에 저지 +2를 얻을까요?",
                    PreviewCode = "31011",
                    Mode = ChoiceMode.Interrupt,
                    CancelLabel = "넘어간다"
                };
                p.Add("사용한다 — 저지 +2");
                if (Choose(p) == 0)
                {
                    pl.Exhausted = true;
                    amount += 2;
                    Say("정신 연결: 이번 저지 저지 +2");
                }
            }
        }

        // ══════════════════════════════════════════════════════ 조우 카드 공개 취소

        /// <summary>
        /// 공개 직전 난입 — "그렇게는 안 돼!"(30005) · 거미 찌리릿(31020).
        /// v3.15.18 — 항목 E: 두 카드 모두 원문이 Interrupt("Hero Interrupt: When you reveal
        /// a card..." · "Interrupt: When you would reveal an encounter card...")라 공용 격발
        /// 큐에 Interrupt 등급으로 태그해 공개 도중에 해결한다(RRG p.5 2단계 · p.38).
        /// 두 카드를 한 창에 합치지 않고 옛 순서대로 한 장씩 묻는다 — 한 창에 합치면 난입
        /// 창의 다중 선택으로 둘 다 쓸 수 있게 돼 취소가 겹치기 때문이다. 첫 카드를
        /// 거절하면 두 번째를 묻는 옛 흐름을 그대로 유지한다.
        /// </summary>
        public bool W5FOfferEncounterCancel(Card revealed)
        {
            if (revealed == null || GameEnded) return false;
            // "그렇게는 안 돼!" — 카툰 카운터 1 제거 → 효과 취소.
            if (IsSpiderHam && Form == Form.Hero && Identity.Counters > 0 && Hand.Any(c => c.Def.Code == "30005") &&
                CanAfford(ComputeCost(Hand.First(c => c.Def.Code == "30005").Def)))
            {
                Card ev = Hand.First(c => c.Def.Code == "30005");
                bool used = ResolveSingleOfferViaQueue(new ReactionOffer
                {
                    Label = "사용한다 — 효과 취소",
                    Card = ev,
                    Code = "30005",
                    Title = "\"그렇게는 안 돼!\"",
                    Message = $"'{revealed.Name}'의 효과를 취소할까요? (카툰 카운터 1개 제거)",
                    Available = () => !GameEnded && IsSpiderHam && Form == Form.Hero && Identity.Counters > 0 &&
                                      Hand.Any(c => c.Def.Code == "30005") &&
                                      CanAfford(ComputeCost(Hand.First(c => c.Def.Code == "30005").Def)),
                    Use = () =>
                    {
                        Card card = Hand.FirstOrDefault(c => c.Def.Code == "30005");
                        if (card == null) return false;
                        // 웨이브5 재검사 — 인쇄 비용 1을 실제로 지불한다(전에는 공짜였다).
                        int cost = ComputeCost(card.Def);
                        if (cost > 0)
                        {
                            var req = new PaymentRequest { Title = "\"그렇게는 안 돼!\"", CardKo = "\"그렇게는 안 돼!\"", Card = card.Def, PlayingCard = card, Cost = cost };
                            req.Options.AddRange(BuildPaymentOptions(card));
                            PaymentResult pay = Ui.Pay(req);
                            if (pay == null || pay.Cancelled) return false;
                            ApplyPayment(pay, cost);
                        }
                        Hand.Remove(card);
                        card.Zone = Zone.Discard;
                        Discard.Add(card);
                        Identity.Counters--;
                        Say($"\"그렇게는 안 돼!\": '{revealed.Name}'의 효과를 취소하고 버립니다. (카툰 카운터 {Identity.Counters})");
                        ToEncounterDiscard(revealed);
                        Ui.Refresh();
                        return true;
                    }
                }, "조우 카드가 공개될 때", TriggerKind.Interrupt);
                if (used) return true;
            }
            // 거미 찌리릿(31020) — [[웹 워리어]] 캐릭터에게 피해 1 → 배반이면 '공개될 때' 취소.
            // 웨이브5 재검사 — 조우 카드를 공개하려 할 때라 종류를 모른 채 쓸 수 있고,
            //   배반이 아니면 피해만 받고 거미 찌리릿은 남는다.
            if (Play.Any(c => c.Def.Code == "31020" && !IsTextBlanked(c)))
            {
                Card tingle = Play.First(c => c.Def.Code == "31020" && !IsTextBlanked(c));
                var chars = new List<Card>();
                if (HasTrait(Identity, "Web-Warrior")) chars.Add(Identity);
                chars.AddRange(Play.Where(c => c.Def.Kind == CardType.Ally && HasTrait(c, "Web-Warrior")));
                if (chars.Count > 0)
                {
                    return ResolveSingleOfferViaQueue(new ReactionOffer
                    {
                        Label = "사용한다 — 효과 취소",
                        Card = tingle,
                        Code = "31020",
                        Title = "거미 찌리릿",
                        Message = $"[[웹 워리어]] 캐릭터에게 피해 1을 주고 거미 찌리릿을 쓸까요? (배반이면 '공개될 때' 효과를 취소하고 이 카드를 버립니다.)",
                        Available = () => !GameEnded && Play.Any(c => c.Def.Code == "31020" && !IsTextBlanked(c)),
                        Use = () =>
                        {
                            Card card = Play.FirstOrDefault(c => c.Def.Code == "31020" && !IsTextBlanked(c));
                            if (card == null) return false;
                            var targets = new List<Card>();
                            if (HasTrait(Identity, "Web-Warrior")) targets.Add(Identity);
                            targets.AddRange(Play.Where(c => c.Def.Kind == CardType.Ally && HasTrait(c, "Web-Warrior")));
                            if (targets.Count == 0) return false;
                            Card ch = targets.Count == 1 ? targets[0] : PickCharacter("거미 찌리릿 — 피해 1", targets);
                            if (ch == null) return false;
                            DealDamage(ch, 1, false, "거미 찌리릿");
                            if (revealed.Def.Kind != CardType.Treachery)
                            {
                                Say($"거미 찌리릿: {NameOfChar(ch)}에게 피해 1을 줬지만 배반이 아니라 거미 찌리릿은 남습니다.");
                                Ui.Refresh();
                                return false;   // 공개는 그대로 진행된다
                            }
                            Say($"거미 찌리릿: {NameOfChar(ch)}에게 피해 1을 주고 '{revealed.Name}'의 효과를 취소합니다.");
                            DiscardFromPlay(card, "거미 찌리릿");
                            ToEncounterDiscard(revealed);
                            Ui.Refresh();
                            return true;
                        }
                    }, "조우 카드가 공개될 때", TriggerKind.Interrupt);
                }
            }
            return false;
        }

        private string NameOfChar(Card c) => c == Identity ? IdentityName : c.Name;

        // ══════════════════════════════════════════════════════ 조우 카드 도우미

        /// <summary>조우 덱·버린 더미에서 코드로 카드를 찾아 플레이어와 교전 상태로 놓는다.</summary>
        public Card W5FPutMinionFromEncounter(string code, PlayerState engaged, string reason)
        {
            Card found = EncounterDeck.FirstOrDefault(c => c.Def.Code == code);
            if (found != null) { EncounterDeck.Remove(found); }
            else
            {
                found = EncounterDiscard.FirstOrDefault(c => c.Def.Code == code);
                if (found != null) EncounterDiscard.Remove(found);
            }
            // v3.15.18 — RRG v1.8 p.39 SEARCH: 호출처(28030·30025)가 모두 탐색이라 찾지 못해도 섞는다.
            Shuffle(EncounterDeck);
            if (found == null) return null;
            ResetCard(found);
            found.Zone = Zone.EncounterDeck;   // PutMinion 이 새 카드처럼 다루도록
            using (As(engaged ?? Active))
            {
                Say($"{reason}: '{found.Name}'을(를) 조우 덱에서 찾아 교전 상태로 놓습니다.");
                PutMinion(found, false);   // v3.15.8 — 찾아서 놓기
            }
            return found;
        }

        /// <summary>스파이더햄/아이언 스파이더의 범죄자·인헤리터 수.</summary>
        public int W5FCountMinionsWithTrait(string trait)
        {
            return Minions.Count(m => m != null && m.Def != null && HasTrait(m, trait));
        }

        // ══════════════════════════════════════════════════════ 의무

        /// <summary>사악한 동기 3/3 — 의무 카드(세상의 무게·사소한 차질·핫도그·물려받은 짐).</summary>
        public bool W5FResolveObligation(Card c)
        {
            if (c == null || c.Def == null) return false;
            switch (c.Def.Code)
            {
                case "28021":   // 세상의 무게 — 플레이 영역에 남아 일상 행동으로 해제.
                    c.Zone = Zone.Play;
                    Play.Add(c);
                    Say("의무 카드 '세상의 무게'가 플레이 영역에 놓입니다. (일상 행동으로 해제)");
                    Ui.Refresh();
                    return true;
                case "29028":   // 사소한 차질
                {
                    if (Identity != null && Identity.Counters > 0)
                    {
                        Identity.Counters--;
                        Say($"사소한 차질: 진척 카운터 1개 제거 (남은 {Identity.Counters})");
                        ToEncounterDiscard(c);
                    }
                    else
                    {
                        Say("사소한 차질: 진척 카운터가 없어 뒷면 조우 카드 1장을 받고 이 카드를 조우 덱에 섞습니다.");
                        SmGiveFacedownEncounter(Active, "사소한 차질");
                        ToEncounterDiscard(c);
                        EncounterDiscard.Remove(c);
                        c.Zone = Zone.EncounterDeck;
                        EncounterDeck.Add(c);
                        Shuffle(EncounterDeck);
                    }
                    Ui.Refresh();
                    return true;
                }
                case "30024":   // 핫도그가 정말 먹고 싶어!
                {
                    // 두 번째 선택지는 이미 기절이어도 쇄도로 부분 해결되므로 항상 고를 수 있고,
                    // 일상 전환은 선택이다. 첫 선택지는 일상 형태에서 소진할 수 있고 카툰
                    // 카운터가 있을 때만 고를 수 있다.
                    if (Form == Form.Hero)
                    {
                        var fp = new ChoicePrompt { Title = "핫도그가 정말 먹고 싶어!", Message = "일상 형태로 전환할까요?", PreviewCode = "30024", Cancelable = false };
                        fp.Add("일상 형태로 전환한다");
                        fp.Add("히어로 형태를 유지한다");
                        if (Choose(fp) == 0) ChangeFormByEffect();
                    }
                    bool canRemove = Form == Form.AlterEgo && Identity != null && !Identity.Exhausted && Identity.Counters > 0;
                    var p = new ChoicePrompt { Title = "핫도그가 정말 먹고 싶어!", PreviewCode = "30024", Cancelable = false };
                    p.Add("피터 포커를 소진하고 카툰 카운터 1개 제거 → 게임에서 제거", "remove", null, canRemove);
                    p.Add("기절 상태가 된다 (이미 기절이면 쇄도)", "stun");
                    int i = Choose(p);
                    if (i == 0 && canRemove)
                    {
                        Identity.Exhausted = true;
                        Identity.Counters--;
                        c.Zone = Zone.Removed;
                        Say("핫도그가 정말 먹고 싶어!: 피터 포커를 소진하고 카툰 카운터 1개를 제거해 게임에서 제거합니다.");
                    }
                    else
                    {
                        bool already = Identity.Stunned;
                        AddStatus(Identity, Status.Stunned, "기절");
                        Say("핫도그가 정말 먹고 싶어!: 기절 상태가 됩니다.");
                        ToEncounterDiscard(c);
                        if (already) Surge("핫도그가 정말 먹고 싶어!");
                    }
                    Ui.Refresh();
                    return true;
                }
                case "31025":   // 물려받은 짐
                {
                    // 두 번째 선택지는 버릴 [[인터페이스]]가 있을 때만 고를 수 있다(쇄도 같은
                    // 대체 효과가 없다). 그것이 없으면 일상 전환으로 첫 선택지를 고를 수 있게
                    // 되는 한 전환을 거부할 수 없고, 둘 다 불가능하면 효과 없이 버린다.
                    // 웨이브5 재검사 — 조종 업그레이드(31002b)는 영속이라 버릴 수 없다.
                    bool secondAvailable = W5FInterfaceUpgrades().Any(c => !c.Def.Permanent);
                    if (Form == Form.Hero)
                    {
                        bool mustFlip = !secondAvailable && Identity != null && !Identity.Exhausted;
                        var fp = new ChoicePrompt
                        {
                            Title = "물려받은 짐",
                            Message = mustFlip ? "버릴 [[인터페이스]] 업그레이드가 없어 일상 형태로 전환해야 합니다." : "일상 형태로 전환할까요?",
                            PreviewCode = "31025",
                            Cancelable = false
                        };
                        fp.Add("일상 형태로 전환한다");
                        if (!mustFlip) fp.Add("히어로 형태를 유지한다");
                        if (Choose(fp) == 0) ChangeFormByEffect();
                    }
                    secondAvailable = W5FInterfaceUpgrades().Any(c => !c.Def.Permanent);   // 전환으로 플레이 영역이 바뀔 수 있다
                    bool canRemove = Form == Form.AlterEgo && Identity != null && !Identity.Exhausted;
                    if (!canRemove && !secondAvailable)
                    {
                        Say("물려받은 짐: 고를 수 있는 선택지가 없어 효과 없이 버립니다.");
                        ToEncounterDiscard(c);
                        Ui.Refresh();
                        return true;
                    }
                    var p = new ChoicePrompt { Title = "물려받은 짐", PreviewCode = "31025", Cancelable = false };
                    p.Add("페니 파커를 소진 → 게임에서 제거", "remove", null, canRemove);
                    p.Add("[[인터페이스]] 업그레이드 1장을 버린다", "discard",
                        secondAvailable ? null : "버릴 [[인터페이스]] 업그레이드가 없어 고를 수 없습니다", secondAvailable);
                    int i = Choose(p);
                    if (i == 0 && canRemove)
                    {
                        Identity.Exhausted = true;
                        c.Zone = Zone.Removed;
                        Say("물려받은 짐: 게임에서 제거합니다.");
                    }
                    else
                    {
                        var list = W5FInterfaceUpgrades().Where(c => !c.Def.Permanent).ToList();
                        // 강제 버리기 — 선택 취소로 우회할 수 없다.
                        Card drop = list.Count > 0 ? (list.Count == 1 ? list[0] : PickCharacter("물려받은 짐", list, true) ?? list[0]) : null;
                        if (drop != null) DiscardFromPlay(drop, "물려받은 짐");
                        ToEncounterDiscard(c);
                    }
                    Ui.Refresh();
                    return true;
                }
            }
            return false;
        }

        // ══════════════════════════════════════════════════════ 라운드·페이즈 정리

        /// <summary>빌런 페이즈가 끝날 때 — 루시아의 강제 반응.</summary>
        public void W5FAfterVillainPhase()
        {
            if (GameEnded) return;
            foreach (Card m in Minions.Where(x => x.Def.Code == "29030" && !IsTextBlanked(x)).ToList())
            {
                AddStatus(m, Status.Tough, "루시아 폰 바르다스");
                Say("루시아 폰 바르다스: 빌런 페이즈가 끝나 강인함 상태 카드를 얻습니다.");
            }
        }

        /// <summary>라운드가 바뀔 때 플레이어별 1회 플래그.</summary>
        public void W5FRoundReset(PlayerState p)
        {
            if (p == null) return;
            p.NovaForceThisRound = false;
            p.SectorScanThisRound = false;
            if (ReferenceEquals(p, Active)) { VivianBlankedCards.Clear(); ChampionsImmuneCards.Clear(); }
        }

        /// <summary>강인함 카드를 여러 장 가질 수 있는 적(아르마딜로). 본문이 무효면 1장 제한으로 돌아간다.</summary>
        public bool W5FMultiTough(Card c)
        {
            return c != null && c.Def != null && c.Def.Code == "28029" && !IsTextBlanked(c);
        }

        /// <summary>
        /// 굴러라, 굴러!(28030) — 아르마딜로가 강인함 상태 카드를 가진 동안
        /// 캐릭터들은 그의 공격을 방어할 수 없다. 방어 선언(히어로·동료·교차 방어,
        /// 방어 선언을 전제하는 난입)만 막고, 공중제비 같은 피해 방지 난입은 막지 않는다.
        /// </summary>
        public bool W5FCannotDefendAgainst(Card src)
        {
            if (src != null && src.Def != null && src.Def.Code == "28029" && src.Tough
                && src.Attachments.Any(a => a != null && a.Def != null && a.Def.Code == "28030" && !IsTextBlanked(a)))
                return true;
            // 웨이브5 재검사 C — 27152 추적 디스플레이: 장착된 빌런 공격은 누구도 방어할 수 없다.
            return src != null && src == Villain &&
                src.Attachments.Any(a => a != null && a.Def != null && a.Def.Code == "27152" && !IsTextBlanked(a));
        }

        /// <summary>무력 통치(29029) — 루시아가 플레이 영역에 있으면 수렁 아이콘.</summary>
        public int W5FExtraHazard()
        {
            if (!SideSchemes.Any(s => s.Def.Code == "29029" && !IsTextBlanked(s))) return 0;
            return Minions.Any(m => m.Def.Code == "29030") ? 1 : 0;
        }

        /// <summary>
        /// v3.5 — 가속 아이콘 보정.
        ///  · 무력 통치(29029): 루시아가 플레이 영역에 없으면 가속 1.
        ///  · 보라(30031): [[인헤리터]] 하수인 각각이 가속 1을 얻는다.
        /// </summary>
        public int W5FExtraAccel()
        {
            int v = 0;
            if (SideSchemes.Any(s => s.Def.Code == "29029" && !IsTextBlanked(s)) && !Minions.Any(m => m.Def.Code == "29030")) v += 1;
            if (Minions.Any(m => m.Def != null && m.Def.Code == "30031" && !IsTextBlanked(m)))
                v += Minions.Count(m => m.Def != null && HasTrait(m, "Inheritor"));
            return v;
        }

        /// <summary>사악한 동기 3/3 — 클릭해서 능력을 쓰는 카드.</summary>
        public static bool W5FIsActivatable(string code)
        {
            switch (code)
            {
                case "28008":   // 제시 알렉산더
                // 유연한 움직임(28016)은 [[공격]] 이벤트 뒤 히어로 반응이라 클릭 발동 목록에서 뺀다.
                case "28020":   // 챔피언 이동 벙커
                case "28021":   // 세상의 무게(의무 해제)
                case "29008":   // 구역 스캔
                case "29010":   // 로니 윌리엄스
                case "29011":   // 토니 스타크 A.I.
                case "29012":   // 광자 블래스터
                case "29013":   // 추진 제트
                case "29020":   // 연구 개발 시설
                case "29026":   // 헬리캐리어
                case "29038":   // 통제 불능
                case "29039":   // 공중 정전기
                case "31037":   // 범죄 급증
                case "30008":   // 데일리 비글
                case "30011":   // 유기 거미줄
                case "31007":   // 메이 숙모 & 벤 삼촌
                case "31008":   // 탈출 프로토콜
                case "31009":   // SP//dr 지휘
                case "31010":   // 호스트 스파이더
                    return true;
                default: return false;
            }
        }

        /// <summary>적의 최대 체력을 다시 계산한다(사이보그 기술 · 즈작스 · 일렉트로).</summary>
        private bool _refreshingEnemyHp;
        public void W5FRefreshEnemyHp()
        {
            // 구간28 확정8 — 조종 카드 구성이 바뀔 때마다(RecalcIdentity 경유) 다시 계산한다.
            //   격파 훅이 다시 여기로 들어오는 재진입은 막는다.
            if (_refreshingEnemyHp || GameEnded) return;
            _refreshingEnemyHp = true;
            try { W5FRefreshEnemyHpCore(); }
            finally { _refreshingEnemyHp = false; }
        }

        private void W5FRefreshEnemyHpCore()
        {
            var lethal = new List<Card>();
            foreach (Card m in Minions)
            {
                if (m == null || m.Def == null) continue;
                if (m.Def.Kind != CardType.Minion) continue;   // 부가 음모 등은 건드리지 않는다
                int baseHp = m.Def.Hp * (m.Def.HpPerHero ? PlayerCount : 1);   // v3.15 [per_hero] 인쇄 체력
                if (m.Def.Code == "01099") continue;
                int extra = W5FEnemyHpBonus(m);
                int max = baseHp + extra;
                if (max < 0) max = 0;
                if (m.MaxHp != max) m.MaxHp = max;
                // v3.8 — 재계산으로 최대 체력이 내려가 이미 받은 피해가 그것을 넘기면 그 하수인은 격파된다.
                //  (예전에는 6/3 처럼 피해가 최대 체력을 넘긴 하수인이 보드에 남았다 — 감사 적발 24041.)
                if (m.MaxHp > 0 && m.Damage >= m.MaxHp) lethal.Add(m);
            }
            foreach (Card m in lethal)
            {
                if (GameEnded) break;
                if (!Minions.Contains(m)) continue;
                Say($"{m.Name}의 최대 체력이 내려가 격파됩니다. (피해 {m.Damage}/{m.MaxHp})");
                DefeatMinion(m);
            }
        }

        // ══════════════════════════════════════════ 이벤트·동료 뒤 반응

        /// <summary>
        /// 이벤트를 쓴 뒤 — 미즈 마블(28002) · 유연한 움직임(28016) · 되치기(28012) · 요 앤 롤(28026).
        /// resolved=false 는 기절/혼란·주문 무효화로 효과가 해결되지 않은 경우다:
        /// "플레이한 뒤" 반응(미즈 마블·유연한 움직임)은 그대로 격발하지만,
        /// "공격/저지한 뒤" 반응(되치기·요 앤 롤)은 공격/저지 자체가 없었으므로 열지 않는다.
        /// </summary>
        public void W5FAfterEventPlayed(Card ev, bool resolved = true)
        {
            if (GameEnded || ev == null) return;
            // 웨이브5 재검사(28002) — <b>Hero Response</b>라 조종자가 히어로 형태일 때만,
            //   본문이 무효면 발동하지 않는다.
            if (Form != Form.Hero) return;
            Card mm = Play.FirstOrDefault(c => c.Def.Code == "28002" && !c.Exhausted && !IsTextBlanked(c));
            if (mm != null && Play.Contains(mm) && Discard.Contains(ev))
            {
                var p = new ChoicePrompt
                {
                    Title = "미즈 마블",
                    Message = $"미즈 마블을 소진하고 피해 1을 주어 '{ev.Name}'을(를) 손으로 되돌릴까요?",
                    PreviewCode = "28002",
                    Mode = ChoiceMode.Interrupt,
                    CancelLabel = "넘어간다"
                };
                p.Add("사용한다 — 이벤트를 손으로");
                if (Choose(p) == 0)
                {
                    mm.Exhausted = true;
                    DealDamage(mm, 1, false, "미즈 마블");
                    Discard.Remove(ev);
                    ResetCard(ev);
                    ev.Zone = Zone.Hand;
                    Hand.Add(ev);
                    Say($"미즈 마블: '{ev.Name}'을(를) 손으로 되돌립니다.");
                    if (Play.Contains(mm) && mm.Damage >= mm.MaxHp) DefeatAlly(mm);
                    Ui.Refresh();
                }
            }
            if (GameEnded || ev.Def == null) return;
            // 유연한 움직임(28016) — [[공격]] 이벤트를 플레이한 뒤, 사본마다 소진해 공격 +1.
            // (이벤트당 최대 1회는 사본 스냅샷을 한 번씩만 묻는 것으로 지킨다.)
            if (TraitsContain(ev.Def.Traits, "Attack"))
            {
                foreach (Card fm in Play.Where(c => c.Def.Code == "28016" && !c.Exhausted && !IsTextBlanked(c)).ToList())
                {
                    if (GameEnded || !Play.Contains(fm) || fm.Exhausted) continue;
                    var fp = new ChoicePrompt
                    {
                        Title = "유연한 움직임",
                        Message = $"'{ev.Name}'을(를) 사용했습니다. 유연한 움직임을 소진해 이번 단계가 끝날 때까지 공격 +1을 받을까요?",
                        PreviewCode = "28016",
                        CancelLabel = "넘어간다"
                    };
                    fp.Add("소진한다 — 공격 +1");
                    if (Choose(fp) != 0) continue;
                    fm.Exhausted = true;
                    Active.V192TurnAtk += 1;
                    Say("유연한 움직임: 이번 단계가 끝날 때까지 공격 +1");
                    RecalcIdentity();
                    Ui.Refresh();
                }
                // 되치기(28012) — 공격 이벤트로 공격한 뒤에도 반응 창이 열린다
                // (전에는 기본 공격 뒤에만 제시됐다).
                if (resolved) W5FOfferPitchback();
            }
            // 요 앤 롤(28026) — 저지 이벤트로 저지한 뒤에도 반응 창이 열린다.
            if (resolved && TraitsContain(ev.Def.Traits, "Thwart")) W5FOfferYawAndRoll();
        }

        /// <summary>
        /// 되치기(28012) — 히어로가 공격한 뒤 손에서 내는 히어로 반응(공격).
        /// 사본마다 각각 쓸 수 있고, 거절한 사본은 같은 공격에 다시 묻지 않는다.
        /// </summary>
        public void W5FOfferPitchback()
        {
            var declined = new HashSet<Card>();
            while (!GameEnded && Form == Form.Hero && Phase == Phase.Player)
            {
                Card ev = Hand.FirstOrDefault(c => c.Def.Code == "28012" && !declined.Contains(c));
                if (ev == null || !Enemies.Any()) return;
                if (!HasTrait(Identity, "Aerial") && !Active.Aerial) return;
                if (!CanAfford(ComputeCost(ev.Def), ev)) return;
                var p = new ChoicePrompt
                {
                    Title = "되치기",
                    Message = $"공격을 마쳤습니다. 되치기를 내어 적 하나에게 피해 4점을 줄까요? (비용 {ComputeCost(ev.Def)})",
                    PreviewCode = "28012",
                    CancelLabel = "넘어간다"
                };
                p.Add("되치기를 낸다 — 피해 4");
                if (Choose(p) != 0) { declined.Add(ev); continue; }
                HeroResponseWindowPlay = true;
                try { PlayCard(ev); } finally { HeroResponseWindowPlay = false; }
                // 결제 취소 등으로 손에 남아 있으면 같은 사본을 다시 묻지 않는다.
                if (Hand.Contains(ev)) declined.Add(ev);
            }
        }

        /// <summary>
        /// 요 앤 롤(28026) — 히어로가 저지한 뒤 손에서 내는 히어로 반응(저지).
        /// 기본 저지·저지 이벤트 뒤에 제시되며, 사본마다 각각 쓸 수 있다.
        /// </summary>
        public void W5FOfferYawAndRoll()
        {
            var declined = new HashSet<Card>();
            while (!GameEnded && Form == Form.Hero && Phase == Phase.Player)
            {
                Card ev = Hand.FirstOrDefault(c => c.Def.Code == "28026" && !declined.Contains(c));
                if (ev == null) return;
                if (Threat <= 0 && !SideSchemes.Any(sc => sc.Threat > 0)) return;
                if (!HasTrait(Identity, "Aerial") && !Active.Aerial) return;
                if (!CanAfford(ComputeCost(ev.Def), ev)) return;
                var p = new ChoicePrompt
                {
                    Title = "요 앤 롤",
                    Message = $"저지를 마쳤습니다. 요 앤 롤을 내어 음모 하나에서 위협 3을 제거할까요? (비용 {ComputeCost(ev.Def)})",
                    PreviewCode = "28026",
                    CancelLabel = "넘어간다"
                };
                p.Add("요 앤 롤을 낸다 — 위협 3 제거");
                if (Choose(p) != 0) { declined.Add(ev); continue; }
                HeroResponseWindowPlay = true;
                try { PlayCard(ev); } finally { HeroResponseWindowPlay = false; }
                if (Hand.Contains(ev)) declined.Add(ev);
            }
        }

        /// <summary>연마된 기술(28017) — [mental]로 지불한 공격 성향 [[공격]] 이벤트의 피해 +기본 비용.</summary>
        public void W5FOfferHonedTechnique(Card ev, PaymentResult pay)
        {
            if (GameEnded || ev == null || pay == null) return;
            Card honed = Play.FirstOrDefault(c => c.Def.Code == "28017" && !IsTextBlanked(c));
            if (honed == null) return;
            if (ev.Def.Faction != Faction.Aggression) return;
            if (ev.Def.Kind != CardType.Event) return;
            if (!TraitsContain(ev.Def.Traits, "Attack")) return;
            if (!pay.HasType("mental")) return;
            int bonus = Math.Max(0, ev.Def.Cost);
            if (bonus <= 0) return;
            EventDamageBonus += bonus;
            Active._bonusDamageName = string.IsNullOrEmpty(Active._bonusDamageName) ? "연마된 기술" : Active._bonusDamageName + "·연마된 기술";
            Say($"연마된 기술: 이 이벤트의 피해 +{bonus}");
        }

        /// <summary>동료가 공격/저지한 뒤 — 팔콘(29015) · 레이디 스파이더(30012) · 에이전트 13(29022) · 스파이더햄(31021).</summary>
        public void W5FAfterAllyAction(Card ally, string mode, Card target, int removedAmount = 0)
        {
            if (GameEnded || ally == null) return;
            // v3.15.17 — 보복으로 격파돼도 "공격/저지한 뒤" 반응은 해결된다(사용자 결정 2026-12-12,
            //   RRG p.13: 공격 해결 순서 7 강제 반응(보복) → 8 일반 반응 → 9 결과 피해).
            //   이 함수는 동료 기본 공격/저지 경로에서만 불리므로, 호출 자체가 기본 능력 사용의 증거다.
            //   예전 Play.Contains(ally) 게이트는 보복으로 쓰러진 동료의 반응을 스킵했다
            //   (캡틴 마블 04032를 같은 방식으로 고친 v3.15.16 전례).
            //   단, 스파이더햄(31021)의 자기 피해 분기는 아래에서 따로 가드한다: 이미 격파된
            //   동료에게 DealDamage를 부르면 버린 더미에서 또 격파 처리(DefeatAlly 재호출)가 된다.
            if (mode == "thwart" && ally.Def.Code == "30012")
            {
                bool otherWeb = HasTrait(Identity, "Web-Warrior") ||
                    Play.Any(c => c != ally && HasTrait(c, "Web-Warrior"));
                if (otherWeb && !IsTextBlanked(ally))
                {
                    // v3.5 — '같은 양': 그 저지로 실제로 제거한 위협만큼(최대 3이 아니라).
                    // 웨이브5 재검사 — 선택 반응이고, 다른 음모는 플레이어가 고른다.
                    int amt = Math.Max(0, removedAmount);
                    var others = new List<Card>();
                    if (MainScheme != null && MainScheme != target && Threat > 0) others.Add(MainScheme);
                    others.AddRange(VisibleSideSchemes().Where(sc => sc != target && sc.Threat > 0)); // 구간11 재검수 B
                    if (amt > 0 && others.Count > 0)
                    {
                        var ask = new ChoicePrompt { Title = "레이디 스파이더", Message = $"다른 음모에서 같은 양({amt})의 위협을 제거할까요?", PreviewCode = "30012", CancelLabel = "넘어간다" };
                        ask.Add("사용한다");
                        if (Choose(ask) == 0)
                        {
                            Card other = others.Count == 1 ? others[0] : PickSchemeList("레이디 스파이더 — 다른 음모", others);
                            if (other != null)
                            {
                                int real = Math.Min(amt, other == MainScheme ? Threat : other.Threat);
                                Say($"레이디 스파이더: 다른 음모에서 같은 양({real})의 위협을 제거합니다.");
                                RemoveThreat(other, real, "레이디 스파이더");
                            }
                        }
                    }
                }
                return;
            }
            if ((ally.Def.Code == "29015" || ally.Def.Code == "29022") && !IsTextBlanked(ally))
            {
                // 웨이브5 재검사 — 팔콘은 히어로 반응이라 히어로 형태에서만, 준비 대상에 아이덴티티도 포함.
                if (ally.Def.Code == "29015" && Form != Form.Hero) return;
                var p = new ChoicePrompt
                {
                    Title = ally.Name,
                    Message = ally.Def.Code == "29015"
                        ? "[energy] 자원 1개를 소비해 다른 [[챔피언]] 캐릭터를 준비시킬까요?"
                        : "[[S.H.I.E.L.D.]] 서포트 하나를 준비시킬까요?",
                    PreviewCode = ally.Def.Code,
                    CancelLabel = "넘어간다"
                };
                p.Add("사용한다");
                // v3.6 — 24027 추가 비용을 낼 수 없는 캐릭터는 준비 후보에서 빈다.
                if (ally.Def.Code == "29015")
                {
                    var champsReady = Play.Where(c => c != ally && HasTrait(c, "Champion") && c.Exhausted && ReadyOptionAllowed(c)).ToList();
                    if (Identity != null && HasTrait(Identity, "Champion") && Identity.Exhausted && ReadyOptionAllowed(Identity))
                        champsReady.Add(Identity);
                    if (champsReady.Count == 0) return;
                    // v3.15.18 — 비용이 [energy] 자원이라, 낼 수 없으면 제안 자체를 하지 않는다.
                    if (!BuildPaymentOptions(null).Any(o => o.Type == "energy" || o.Type == "wild"))
                    {
                        Say("팔콘: [energy] 자원이 없어 반응을 사용할 수 없습니다.");
                        return;
                    }
                }
                if (Choose(p) == 0)
                {
                    if (ally.Def.Code == "29015")
                    {
                        // v3.15.18 — 원문은 "spend a [energy] resource" 다. 전에는 SmPayResource 로 아무 자원이나 받았다.
                        //   [energy](만능 포함) 선택지만 결제 목록에 넣고 RequireEnergy 로 강제한다(비전 01068 선례).
                        var energy = BuildPaymentOptions(null).Where(o => o.Type == "energy" || o.Type == "wild").ToList();
                        if (energy.Count == 0) { Say("팔콘: [energy] 자원이 없습니다."); Ui.Sound(SoundKind.Bad); return; }
                        var req = new PaymentRequest
                        {
                            Title = "팔콘",
                            Message = "[energy] 자원 1개를 소비합니다.",
                            Card = ally.Def,
                            Cost = 1,
                            RequireEnergy = true,
                            EnergyNeeded = 1,
                            CancelLabel = "취소"
                        };
                        req.Options.AddRange(energy);
                        PaymentResult pay = Ui.Pay(req);
                        if (pay == null || pay.Cancelled || !pay.HasType("energy")) { Say("팔콘: 취소"); return; }
                        ApplyPayment(pay, 1);
                        var champs = Play.Where(c => c != ally && HasTrait(c, "Champion") && c.Exhausted && ReadyOptionAllowed(c)).ToList();
                        if (Identity != null && HasTrait(Identity, "Champion") && Identity.Exhausted && ReadyOptionAllowed(Identity))
                            champs.Add(Identity);
                        Card t = champs.Count == 0 ? null : (champs.Count == 1 ? champs[0] : PickCharacter("팔콘 — 준비시킬 캐릭터", champs));
                        if (t != null && TryReady(t, "팔콘")) Say($"팔콘: {t.Name}을(를) 준비시킵니다.");
                    }
                    else
                    {
                        // 웨이브5 재검사 — '[[S.H.I.E.L.D.]] 서포트 하나'라 다른 플레이어 것도 고를 수 있다.
                        var sups = AllPlay.Where(c => c.Def.Kind == CardType.Support && HasTrait(c, "S.H.I.E.L.D.") && c.Exhausted).ToList();
                        Card t = sups.Count == 0 ? null : (sups.Count == 1 ? sups[0] : PickCharacter("에이전트 13 — 준비시킬 서포트", sups));
                        if (t != null && TryReady(t, "에이전트 13")) Say($"에이전트 13: {t.Name}을(를) 준비시킵니다.");
                    }
                    Ui.Refresh();
                }
                return;
            }
            if (ally.Def.Code == "31021" && !IsTextBlanked(ally))
            {
                Card top;
                int icons = V192DiscardTopBoost(out top);   // 구간14 재검수 A
                if (top == null) return;
                Say($"스파이더햄: 조우 덱 맨 위 '{top.Name}'을(를) 버립니다. (부스트 {icons})");
                // v3.15.17 — 보복으로 이미 격파된 스파이더햄은 조우 덱 버리기는 그대로 해결하지만,
                //   자기 자신에게 줄 피해는 받을 대상이 플레이 영역에 없어 적용하지 않는다.
                //   (이미 버려진 카드에 DealDamage를 부르면 DefeatAlly가 또 돌아간다.)
                if (icons > 0 && Play.Contains(ally)) DealDamage(ally, icons, false, "스파이더햄");
                else if (icons > 0) Say("스파이더햄: 보복으로 이미 격파되어 자기 피해를 받지 않습니다.");
            }
        }

        /// <summary>
        /// 자원 카드를 소비한 뒤 — 천재적 착상(29009) · 평범한 영웅(28019).
        /// spender 는 카드를 낸 플레이어, beneficiary 는 비용을 대신 내준 플레이어다
        /// (대납이면 서로 다르다). 기본값은 둘 다 활성 플레이어.
        /// </summary>
        public void W5FAfterResourceSpent(Card card, PlayerState spender = null, PlayerState beneficiary = null)
        {
            if (GameEnded || card == null || card.Def == null) return;
            spender = spender ?? Active;
            beneficiary = beneficiary ?? Active;
            // 구간28 판단1 — "After you spend this card": 소비한 사람이 아이언하트 플레이어면
            //   대납으로 다른 플레이어 비용을 냈어도 발동한다(인양 16033 구간14 선례와 같은 기준).
            bool spenderIsIronheart = spender != null && spender.HeroDef != null &&
                (spender.HeroDef.Code == "29001a" || spender.HeroDef.Code == "29002a" || spender.HeroDef.Code == "29003a");
            if (card.Def.Code == "29009" && spenderIsIronheart)
            {
                using (As(spender))
                {
                    // 웨이브5 재검사 — 선택 반응이라 사용 여부를 묻는다.
                    var p = new ChoicePrompt { Title = "천재적 착상", Message = "진척 카운터 1개를 놓고 카드 1장을 뽑을까요?", PreviewCode = "29009", CancelLabel = "넘어간다" };
                    p.Add("사용한다");
                    if (Choose(p) != 0) return;
                    W5FAddProgress(1, "천재적 착상");
                    DrawToHand(1);
                    Say("천재적 착상: 카드 1장을 뽑습니다.");
                }
            }
            else if (card.Def.Code == "28019")
            {
                // 웨이브5 검수 — [[시민]] 특성이 있는 동안에만 얻는 반응이다(전에는 히어로
                // 형태에서도 무조건 치료했다). 치료 대상은 낸 사람이 아니라 비용을 내준
                // 플레이어의 아이덴티티다("heal 1 damage from that player's identity").
                bool civilian = spender != null && spender.Identity != null &&
                                HasTrait(spender.Identity, "Civilian");
                if (!civilian || beneficiary == null || beneficiary.Identity == null) return;
                Heal(beneficiary.Identity, 1);
                Say($"평범한 영웅: {beneficiary.Label}의 아이덴티티 피해 1점을 치료합니다.");
            }
        }

        /// <summary>아이덴티티가 침착(Steady)을 얻는 카드(31024).</summary>
        public bool W5FIsSteady(Card c)
        {
            if (c == null || c != Identity) return false;
            return Play.Any(x => x.Def.Code == "31024" && !IsTextBlanked(x));
        }

        /// <summary>손패의 인쇄 [wild] 자원 카드 수(워브링어).</summary>
        public int W5FHandWildCount()
        {
            return Hand.Count(c => c.Def.Res.Count(r => r == "wild") > 0);
        }

        /// <summary>광속 비행 · 막 쏘기 — 지불 중 생성되는 [wild] 자원 2배.</summary>
        public void W5FDoubleWildForPlaying(List<ResourceOption> opts, Card playing)
        {
            if (opts == null || playing == null || playing.Def == null) return;
            string code = playing.Def.Code;
            if (code == "28004" || code == "28005")
            {
                // 웨이브5 재검사 — "Double the number of [wild] resources generated while
                //   paying for this card." 손패 카드뿐 아니라 슈퍼노바 헬멧 소진 등
                //   생성되는 [wild] 전부, 2개짜리도 2배다.
                foreach (ResourceOption o in opts)
                    if (o.Type == "wild" && o.Value > 0) o.Value *= 2;
                return;
            }
            // 성향의 힘(공격의 힘 28015 · 지휘의 힘 29021) — 그 성향 카드의 비용을 낼 때 2배.
            foreach (ResourceOption o in opts.ToList())
            {
                if (o.Source != "hand" || o.Card == null) continue;
                if (o.Card.Def.Code == "28015" && playing.Def.Faction == Faction.Aggression && o.Type == "wild") o.Value = 2;
                if ((o.Card.Def.Code == "29021" || o.Card.Def.Code == "17018" || o.Card.Def.Code == "62017" || o.Card.Def.Code == "01072" || o.Card.Def.Code == "03018" || o.Card.Def.Code == "04019" || o.Card.Def.Code == "45019") && playing.Def.Faction == Faction.Leadership && o.Type == "wild") o.Value = 2;   // Wave 11 구간 E — 지휘의 힘(62017)
            }
        }

        /// <summary>공격 피해 감소 — 고도 우위(28027). 사본마다 1씩 누적된다.</summary>
        public int W5FAttackDamageReduction(int amount, Card attacker)
        {
            if (amount <= 0 || attacker == null) return amount;
            if (!HasTrait(Identity, "Aerial") && !Active.Aerial) return amount;
            int copies = Play.Count(c => c.Def.Code == "28027" && !IsTextBlanked(c));
            if (copies > 0) Say($"고도 우위: 받는 피해 {copies} 감소");
            return Math.Max(0, amount - copies);
        }

        /// <summary>
        /// 턴이 시작될 때 — 고도 우위(28027) 강제 난입: 사본을 모두 버린다.
        /// 웨이브5 검수 — 전에는 이 강제 버림이 구현돼 있지 않아 영구히 남았다.
        /// </summary>
        public void W5FOnTurnStart()
        {
            if (GameEnded) return;
            foreach (Card c in Play.Where(x => x.Def.Code == "28027" && !IsTextBlanked(x)).ToList())
            {
                Say("고도 우위: 턴이 시작되어 이 카드를 버립니다.");
                DiscardFromPlay(c, "고도 우위");
            }
        }

        /// <summary>조우 덱 맨 위를 보기만 한다(구역 스캔).</summary>
        public Card TopEncounterPeek()
        {
            return EncounterDeck.Count > 0 ? EncounterDeck[0] : null;
        }

        /// <summary>비비안(29024)이 이번 라운드 본문을 무효로 한 카드들(복사본마다).</summary>
        public readonly List<Card> VivianBlankedCards = new List<Card>();
        public Card VivianBlanked { get => VivianBlankedCards.FirstOrDefault(); set { VivianBlankedCards.Clear(); if (value != null) VivianBlankedCards.Add(value); } }

        /// <summary>"챔피언이 간다!"(29025) — 해결 시점에 플레이 영역에 있던 [[챔피언]] 캐릭터만 이번 라운드 피해를 받지 않는다.</summary>
        public readonly HashSet<Card> ChampionsImmuneCards = new HashSet<Card>();
        public bool ChampionsDamageImmuneThisRound => ChampionsImmuneCards.Count > 0;

        // 웨이브5 재검사 — '이번 단계가 끝날 때까지' 보정(클라우드 9·연구 개발 시설)은
        //   TempAtk/TempThw(라운드 끝 정리)와 따로 기록해 플레이어 페이즈 끝에 되돌린다.
        private readonly List<(Card Card, int Atk, int Thw, int Def)> _w5PhaseTemp = new List<(Card, int, int, int)>();
        public void W5FAddPhaseTemp(Card c, int atk, int thw, int def = 0)
        {
            if (c == null) return;
            c.TempAtk += atk; c.TempThw += thw; c.TempDef += def;
            _w5PhaseTemp.Add((c, atk, thw, def));
        }
        /// <summary>구간5 재검수 — 카드가 플레이를 떠나 Temp가 0으로 지워지면 단계 보정 기록도 지운다(단계 끝 이중 차감 방지).</summary>
        public void W5FForgetPhaseTemp(Card c)
        {
            if (c != null) _w5PhaseTemp.RemoveAll(t => t.Card == c);
        }
        public void W5FClearPhaseTemp()
        {
            foreach (var t in _w5PhaseTemp) { t.Card.TempAtk -= t.Atk; t.Card.TempThw -= t.Thw; t.Card.TempDef -= t.Def; }
            _w5PhaseTemp.Clear();
            W63ClearPsychicKickerPending();   // 구간33 E6 — 추가타 보정 만료와 함께 소비 대기 해제
        }

        // ════════════════════════════════════════ 동봉 모듈러 4종 — 카드 밖 규칙

        /// <summary>인헤리터가 인쇄로 주는 키워드.</summary>
        public bool W5FGrantPatrol(Card c) => c != null && c.Def != null && HasTrait(c, "Inheritor") && Minions.Any(m => m.Def.Code == "30032" && !IsTextBlanked(m));
        public bool W5FGrantGuard(Card c) => c != null && c.Def != null && HasTrait(c, "Inheritor") && Minions.Any(m => m.Def.Code == "30034" && !IsTextBlanked(m));
        public bool W5FGrantStalwart(Card c) => c != null && c.Def != null && HasTrait(c, "Inheritor") && Minions.Any(m => m.Def.Code == "30033" && !IsTextBlanked(m));
        public bool W5FGrantVillainous(Card c) => c != null && c.Def != null && HasTrait(c, "Inheritor") && Minions.Any(m => m.Def.Code == "30037" && !IsTextBlanked(m));
        public bool W5FGrantOverkillPiercing(Card c) => c != null && c.Def != null && HasTrait(c, "Inheritor") && Minions.Any(m => m.Def.Code == "30035" && !IsTextBlanked(m));
        public bool W5FCriminalSurge(Card c) => c != null && c.Def != null && HasTrait(c, "Criminal") && AllPlay.Any(x => x.Def.Code == "31037" && !IsTextBlanked(x));   // 구간29 A5

        /// <summary>31030 대규모 절도 — [[범죄자]] 하수인이 있으면 이 음모의 위협을 제거할 수 없다.</summary>
        public bool W5FBlocksThreatRemoval(Card scheme)
        {
            return scheme != null && scheme.Def != null && scheme.Def.Code == "31030" && !IsTextBlanked(scheme) && W5FCountMinionsWithTrait("Criminal") > 0;   // 구간29 A5
        }

        /// <summary>동봉 모듈러 환경·부가 음모의 빌런 페이즈 시작 처리.</summary>
        public void W5FVillainPhaseStart()
        {
            if (GameEnded) return;
            // 30030 거미 토템 사냥 — 조우 덱 위 3장을 버려 [[인헤리터]] 하수인을 교전시킨다.
            if (SideSchemes.Any(s => s.Def.Code == "30030" && !IsTextBlanked(s)))   // 구간29 A5
            {
                // 구간29 — 조우 덱 버리기는 덱이 비면 멈춘다(공용 헬퍼).
                var found = DiscardTopEncounterCards(3, "거미 토템 사냥")
                    .Where(top => top.Def.Kind == CardType.Minion && HasTrait(top, "Inheritor")).ToList();
                foreach (Card m in found)
                {
                    if (GameEnded) break;
                    // 웨이브5 재검사 — [[웹 워리어]] 캐릭터를 조종하는 플레이어 중에서 고른다.
                    var webOwners = Players.Where(pl => !pl.Defeated && W5FControlsWebWarriorCharacter(pl)).ToList();
                    PlayerState eng = webOwners.Count == 0 ? FirstPlayerOrFirst()
                        : webOwners.Count == 1 ? webOwners[0]
                        : ChooseOnePlayer("거미 토템 사냥", $"'{m.Name}'과(와) 교전할 플레이어를 고르세요.") ?? webOwners[0];
                    if (!webOwners.Contains(eng) && webOwners.Count > 0) eng = webOwners[0];
                    EncounterDiscard.Remove(m);
                    ResetCard(m);
                    m.Zone = Zone.EncounterDeck;
                    using (As(eng)) PutMinion(m, false);   // v3.15.8 — 버린 하수인을 놓는다
                }
            }
            // 29039 공중 정전기 — 손·조종 카드에 [energy]가 있는 플레이어 각각에게 간접 피해 2.
            Card stat = AllPlay.FirstOrDefault(c => c.Def.Code == "29039" && !IsTextBlanked(c));
            if (stat != null)
            {
                foreach (PlayerState p in PlayersInPlayerOrder())
                {
                    if (p.Defeated || GameEnded) continue;
                    using (As(p))
                    {
                        bool has = W5FHandEnergyCount() > 0 || W5FEnergyResourceCount(p) > 0;
                        if (has)
                        {
                            Say($"공중 정전기: {p.Label}에게 간접 피해 2점");
                            AssignDamage(2, "공중 정전기");
                        }
                    }
                }
            }
        }

        /// <summary>아르마딜로 — 활성화한 뒤 강인함. (하수인 활성화 뒤)</summary>
        public void W5FAfterMinionActivated(Card minion)
        {
            if (GameEnded || minion == null || minion.Def == null) return;
            if (minion.Def.Code == "28029" && Minions.Contains(minion) && !IsTextBlanked(minion))
            {
                // 등장 강인함이 플래그만 세워진 상태(ToughCards 0)면 1장으로 정규화한 뒤 더한다.
                if (minion.Tough && minion.ToughCards < 1) minion.ToughCards = 1;
                AddStatus(minion, Status.Tough, "강인함");
                Say("아르마딜로: 활성화한 뒤 강인함 상태 카드를 얻습니다.");
            }
            if (minion.Def.Code == "31032" && Minions.Contains(minion))
            {
                W5FElectroEngage(minion, "활성화");
            }
        }

        /// <summary>
        /// 31032 일렉트로 — 교전하거나 상대를 활성화한 뒤, 손에서 인쇄 [energy] 자원 카드 1장을 골라 장착한다.
        /// 장착된 카드는 [energy] 자원 수로 세어 체력 보정에 연동된다(W5FEnemyHpBonus).
        /// </summary>
        public void W5FElectroEngage(Card minion, string reason)
        {
            if (minion == null || !Minions.Contains(minion)) return;
            var energy = Hand.Where(c => c.Def.Res.Contains("energy")).ToList();
            if (energy.Count == 0) return;
            // 웨이브5 재검사 — 강제 반응이라 고를 수 있으면 반드시 장착한다.
            var p = new ChoicePrompt
            {
                Title = "일렉트로",
                Message = $"{reason}: 손에서 기본 [energy] 자원을 가진 카드 1장을 골라 일렉트로에게 장착합니다.",
                PreviewCode = "31032",
                Cancelable = false
            };
            foreach (Card c in energy) p.Add(c.Name, c);
            int i = Choose(p);
            if (i < 0 || i >= p.Options.Count) i = 0;
            Card pick = (Card)p.Options[i].Tag;
            if (pick == null) return;
            Hand.Remove(pick);
            ResetCard(pick);
            pick.Zone = Zone.Play;
            pick.Host = minion;
            minion.Attachments.Add(pick);
            Say($"일렉트로: '{pick.Name}'을(를) 장착합니다. (체력 +1)");
            W5FRefreshEnemyHp();
        }

        /// <summary>하수인 공격을 다른 방식으로 처리하는 카드 — 폭탄(31031) · 홉고블린(31033).</summary>
        public bool W5FMinionAttackReplaces(Card minion, int atk, string source)
        {
            if (minion == null || minion.Def == null) return false;
            // 웨이브5 재검사 — 기절한 하수인은 공격하지 않고 기절만 제거된다(대체 효과도 없음).
            if (minion.Stunned) return false;
            if (minion.Def.Code == "31031")
            {
                // v3.5 — 폭탄: 공격받는 플레이어가 조종하는 캐릭터 각각에 '최대한 균등하게' 나누되,
                //   어느 캐릭터가 몇 점을 받을지는 플레이어가 정한다(자동 분배가 아니다).
                var chars = new List<Card> { Identity };
                chars.AddRange(Play.Where(c => c.Def.Kind == CardType.Ally));
                var dist = new Dictionary<Card, int>();
                foreach (Card ch in chars) dist[ch] = 0;
                int remaining = atk;
                int guard = 0;
                Say($"폭탄: 공격 피해 {atk}점을 캐릭터 각각에게 최대한 균등하게 나눕니다.");
                while (remaining > 0 && !GameEnded && guard++ < atk + 80)
                {
                    // '최대한 균등' — 지금 가장 적게 받은 캐릭터 중에서 플레이어가 1점씩 고른다.
                    int min = dist.Values.Min();
                    var pool = chars.Where(ch => dist[ch] == min).ToList();
                    if (pool.Count == 0) break;
                    var p = new ChoicePrompt
                    {
                        Title = "폭탄",
                        Message = $"남은 피해 {remaining}점 — 이번 1점을 받을 캐릭터를 고르세요.",
                        PreviewCode = "31031",
                        // 강제 분배라 취소 버튼 없이 화면 위 안내만 띄운다(2026-12-18).
                        Mode = ChoiceMode.TargetCharacter,
                        Cancelable = false,
                        CancelLabel = null
                    };
                    foreach (Card ch in pool)
                        p.Add($"{NameOfChar(ch)} ({dist[ch]}점)", ch);
                    int i = Choose(p);
                    if (i < 0 || i >= p.Options.Count) continue;   // 취소로 첫 후보/히어로에게 몰지 않는다
                    Card pick = (Card)p.Options[i].Tag;
                    if (pick == null) continue;
                    dist[pick]++;
                    remaining--;
                }
                foreach (Card ch in chars)
                {
                    if (GameEnded) break;
                    int share = dist[ch];
                    if (share <= 0) continue;
                    Say($"폭탄: {NameOfChar(ch)}에게 피해 {share}점");
                    DealDamage(ch, share, false, source, true);
                }
                if (remaining > 0 && !GameEnded)
                    Say($"폭탄: 남은 피해 {remaining}점은 배분할 캐릭터가 없어 무시됩니다.");
                return true;
            }
            if (minion.Def.Code == "31033")
            {
                Say($"홉고블린: 공격 대신 조우 덱 맨 위에서 {atk}장을 버립니다.");
                int icons = DiscardTopBoostIcons(atk, "홉고블린");   // 구간14 재검수 A
                if (icons > 0)
                {
                    Say($"홉고블린: 간접 피해 {icons}점");
                    AssignDamage(icons, "홉고블린");
                }
                return true;
            }
            return false;
        }

        /// <summary>샌드맨(31035) — 공격으로 피해를 받은 뒤 조우 덱 맨 위 7장을 버린다.
        /// 웨이브5 재검사 — 전에는 샌드맨이 공격해 피해를 준 뒤에 발동해 방향이 반대였다.</summary>
        public void W5FSandmanDiscard()
        {
            if (GameEnded) return;
            Say("샌드맨: 공격으로 피해를 받은 뒤 조우 덱 맨 위 7장을 버립니다.");
            // 구간29 — 조우 덱 버리기는 덱이 비면 멈춘다.
            DiscardTopEncounterCards(7, "샌드맨");
        }
    }
}
