using System;
using System.Collections.Generic;
using System.Linq;

namespace MarvelChampionsPC.Engine
{
    /// <summary>
    /// Wave 10 구간 E — 원더맨 영웅 팩(코드 58, 팩 wonder_man) 공용 상태·수치·반응 훅.
    /// 카드별 효과는 Wave105Cards.cs, 등록은 Cards/Handlers/Wave105Handlers.cs.
    /// 데이터는 tools/wave10_58_fragment.json 조각으로 병합한다(cards.json 직접 편집 금지 구간).
    ///
    /// 핵심 메커니즘: 이온 신체 구조(58002, 영속·셋업) 아래에 끼워진 카드(최대 3장).
    /// 끼워진 카드는 58002의 Attachments에 보관한다(더 래프트 51018 선례).
    /// 초과 지불(overpay)은 앤트맨/와스프 동료 선례대로 플레이 뒤 별도 결제 창으로 받는다
    /// (비용 0 카드는 PlayCardCore가 결제를 건너뛰고, 결제 UI가 비용 초과를 보장하지 않기 때문).
    ///
    /// ── 공용 파일 훅 호출 지점 (중앙 병합 담당) ──
    ///  1. Game.cs 셋업(W95HeroSetup 옆):               W105HeroSetup(player);
    ///     // 이온 신체 구조(58002) 플레이 영역에 놓기 + 카메오(58031) 셋업(덱에 있으면)
    ///  2. Players.cs HeroAtk:                          v += G.W105HeroAtkBonus(this);   // 끼워진 카드마다 +1
    ///     Players.cs HeroThw:                          v += G.W105HeroThwBonus(this);   // 영웅적 단련(58021) +1
    ///     Game.cs RecalcIdentity 체력 합산:            hp += W105HeroHpBonus(Active);   // 영웅적 단련 +3
    ///     Players.cs HeroRec:                          v += G.W105RecBonus(this);       // 자비스(58024) 단계 끝까지 +2
    ///  3. PlayerActions.cs 히어로 기본 공격 말미(W95AfterHeroBasicPower 옆):
    ///                                                  W105AfterHeroBasicAttack();      // 강제 반응: 끼워진 카드 전부 버리기
    ///     PlayerActions.cs 히어로 기본 공격 선언 직후:  W105BeforeFriendlyAttack(Identity); // 십자포화(58030)
    ///     PlayerActions.cs 동료 기본 공격 선언 직후:    W105BeforeFriendlyAttack(ally);
    ///     PlayerActions.cs 동료 공격/저지 수치 확정 전: atk += W105OfferUnifiedStrike(ally, true);
    ///                                                  thw += W105OfferUnifiedStrike(ally, false); // 합동 공격(58020)
    ///     PlayerActions.cs 동료 공격 관통 판정:         allyPiercing |= W105AllyPiercing(ally); // 소드맨(58022)
    ///     PlayerActions.cs 동료 기본 저지 뒤(W95AfterAllyBasicPower 옆):
    ///                                                  W105AfterAllyThwart(ally);       // 호크아이(58013) 반응
    ///     Game.cs ConsequentialDamage 시작:            if (W105ConsumeNoConsequential(ally)) return; // 합동 공격 결과 피해 없음
    ///                                                  if (W105FirebirdSave(ally, amount)) return;    // 파이어버드(58012) 부활
    ///  4. Game.cs DealDamage 피해 적용 직전:           amount = W105ReduceDamage(target, amount); // 뭉치면 강하다(58019)
    ///     Game.cs DealDamage 아이덴티티 격파 판정(W99IdentityDefeatIntercept 옆):
    ///                                                  if (W105WhatAreYouIntercept(owner)) return real; // "넌 뭐야?"(58011)
    ///     Game.cs DefeatAlly 말미:                     W105AfterAllyDefeated(ally);     // 그림 리퍼(58026) 강제 반응
    ///  5. PlayerActions.cs BuildPaymentOptions 말미:   W105AddResourceOptions(opts, playing);
    ///     // 에너지 흡수(58006, 손패 자원 카드 — 피해 받고 에너지 추가 생성)
    ///     PlayerActions.cs ApplyPayment 분기:          else if (o.Source.StartsWith("w105")) W105ResourceUsed(o);
    ///     // 제트 벨트(58008) 소진(+끼워진 카드 버리기) · 에너지 흡수 피해 · 미스터 할리우드(58009)
    ///  6. PlayerActions.cs PlayCardCore 카드 플레이 뒤(W95 계열 AfterCardPlayed 옆):
    ///                                                  W105AfterCardPlayed(card, controller);
    ///     // 이온 신체 구조 반응: 인쇄 [energy] 이벤트를 플레이한 뒤 끼우고 치료
    ///     PlayerActions.cs InterruptOnly 집합에 추가:  "58019", "58020", "58033" (난입 전용 이벤트)
    ///     PlayerActions.cs RequiresHero 집합에 추가:   "58003","58004","58005","58016","58017","58018"
    ///     Duo.cs AnyPlayerControlCodes에 추가:         "58021" (영웅적 단련 — 아무 플레이어 조종)
    ///  7. PlayerActions.cs 형태 변경 완료 뒤(OnFormChanged 말미):
    ///                                                  W105AfterFormChanged(); // 시그니처 선글라스(58010) · 자비스(58024)
    ///     단계 종료(W95EndOfPhase 옆 2곳):             W105EndOfPhase();       // 자비스 회복 보정 해제
    ///  8. Encounter.cs ResolveObligation:              if (W105ResolveObligation(c)) { Ui.Refresh(); return; } // 평화주의(58025)
    ///     PlayerActions.cs 히어로 기본 공격 시작:      if (W105CannotAttack()) { Say(...); Ui.Sound(SoundKind.Deny); return; }
    ///     PlayerActions.cs 공격 이벤트 플레이 제한:     W105PlayBlock(card) 를 PlayBlockReason에 연결(평화주의·비행/어벤져 특성·장착 대상 없음)
    ///     PlayerActions.cs 그림 리퍼 공격 추가 비용:   대상이 58026이고 형제 대 형제(58027)가 있으면 손패 1장 버리기
    ///                                                  (W105BrotherAdditionalCost(target) 가 처리, 취소하면 공격 중단)
    ///  9. VillainPhase.cs AttackPlayerCore 방어 방식 선택 뒤(mode=="none"이고 targetedAlly==null):
    ///                                                  Card sw = W105OfferSwordsmanDefender(src);
    ///                                                  if (sw != null) 동료 방어 경로로 전환하되 소진하지 않는다. // 소드맨(58022)
    ///     VillainPhase.cs 히어로 방어 피해 계산 전:    defBonus += W105OfferDisarmingDefense(src); // 무력화 방어(58033) +2
    ///     VillainPhase.cs 히어로 방어 피해 적용 뒤:    W105AfterHeroDefended(src, damageTaken);
    /// 10. Core.cs PackOwner "58" → "wonder-man" · Ui/Menu.cs 팩명 wonder_man/wonder-man
    ///     Deck.cs 덱 빌딩: 원더맨은 인쇄 [energy] 자원이 있는 이벤트를 성향 무관하게 넣을 수 있다
    ///     (58001b 이온 에너지 존재 — W105DeckbuildingAllows(def) 판정 제공)
    ///     Game.cs TraitNameKo: 이온 신체 구조 관련 특성 없음(슈퍼파워·시민·제목·조건·카메오 등 기존 표 확인)
    ///     Wave73Handlers.cs 폭탄 투하 핸들러에 58017 재판 별칭 추가 가능(본 구간 핸들러도 등록함 — 중복 시 하나만 남길 것)
    /// </summary>
    public sealed partial class Game
    {
        // ══════════════════════════════════════════════ 판정

        public bool W105IsWonderMan(PlayerState p) =>
            p != null && p.HeroDef != null && p.HeroDef.Code == "58001a";

        public static bool W105Code(Card c, string code) =>
            c != null && c.Def != null && c.Def.Code == code;

        /// <summary>선택 반응 창 — 쓰면 true.</summary>
        public bool W105Ask(string title, string message, string code, string useLabel)
        {
            if (GameEnded) return false;
            var p = new ChoicePrompt
            {
                Title = title,
                Message = message,
                PreviewCode = code,
                CancelLabel = "넘어간다"
            };
            p.Add(useLabel);
            return Choose(p) == 0;
        }

        /// <summary>인쇄된 [energy] 자원이 있는 카드인가(자원 아이콘 기준, 생성 자원은 제외).</summary>
        public static bool W105HasPrintedEnergy(CardDef def) =>
            def != null && def.Res != null && def.Res.Contains("energy");

        /// <summary>원더맨 덱 빌딩 예외 — 인쇄 [energy] 이벤트는 성향 무관 허용.</summary>
        public static bool W105DeckbuildingAllows(CardDef def) =>
            def != null && def.Kind == CardType.Event && W105HasPrintedEnergy(def);

        // ══════════════════════════════════════════════ 셋업

        /// <summary>
        /// 셋업: 이온 신체 구조(58002)를 플레이 영역에 놓고, 카메오(58031)가 덱에 있으면
        /// 셋업 능력을 해결한다. 카메오는 손패를 뽑은 뒤여야 하므로, 셋업 호출 시점에
        /// 손패가 비어 있으면 덱에서만 제거하고 손패 버리기는 건너뛴다(근사 — 보고 확인 필요).
        /// </summary>
        public void W105HeroSetup(PlayerState player)
        {
            if (player == null || player.Defeated) return;
            using (As(player))
            {
                if (W105IsWonderMan(player) && W105Ionic(player) == null &&
                    CardDatabase.All.TryGetValue("58002", out CardDef def))
                {
                    Card ionic = new Card(def) { Uid = NextUid(), Zone = Zone.Play, Owner = player };
                    ResetCard(ionic);
                    ionic.Zone = Zone.Play;
                    ionic.Owner = player;
                    player.Play.Add(ionic);
                    Say("셋업: 이온 신체 구조를 플레이 영역에 놓습니다.");
                }
                W105CameoSetup(player);
            }
            Ui.Refresh();
        }

        /// <summary>
        /// 카메오(58031) 셋업 — 이 게임에 없는 아이덴티티의 고유 동료 1장을 골라 덱에 섞고,
        /// 손에서 2장을 버리고 카메오를 게임에서 제거한다.
        /// 컬렉션 탐색은 등록된 모든 영웅의 고유 동료(동료·hero 성향·세트 있음) 중
        /// 게임에 없는 아이덴티티의 것으로 근사한다.
        /// </summary>
        public void W105CameoSetup(PlayerState player)
        {
            if (player == null) return;
            Card cameo = player.Deck.FirstOrDefault(c => W105Code(c, "58031")) ??
                         player.Hand.FirstOrDefault(c => W105Code(c, "58031"));
            if (cameo == null) return;
            var inGameSets = new HashSet<string>(
                Players.Where(p => p != null && p.HeroDef != null).Select(p => p.HeroDef.Set));
            var cands = CardDatabase.All.Values
                .Where(d => d != null && d.Kind == CardType.Ally && DeckRules.IsHeroSpecific(d) &&
                            !string.IsNullOrEmpty(d.Set) && !inGameSets.Contains(d.Set))
                .OrderBy(d => d.Code, StringComparer.Ordinal)
                .ToList();
            player.Deck.Remove(cameo);
            player.Hand.Remove(cameo);
            ResetCard(cameo);
            cameo.Zone = Zone.Removed;
            if (cands.Count == 0)
            {
                Say("카메오: 데려올 아이덴티티 고유 동료가 없어 게임에서 제거합니다.");
                return;
            }
            var prompt = new ChoicePrompt
            {
                Title = "카메오 — 데려올 동료",
                Message = "이 게임에 없는 아이덴티티의 고유 동료 1장을 골라 덱에 섞어 넣습니다.",
                PreviewCode = "58031",
                Cancelable = false, CancelLabel = null   // 2026-12-24 — '데려오지 않는다'도 명시 선택지로 고른다
            };
            foreach (CardDef d in cands) prompt.Add(d.Ko + " (" + d.Code + ")", d);
            prompt.Add("데려오지 않는다");
            int pick = Choose(prompt);
            if (pick >= 0 && pick < cands.Count)
            {
                CardDef chosen = (CardDef)prompt.Options[pick].Tag;
                Card ally = new Card(chosen) { Uid = NextUid(), Zone = Zone.Deck, Owner = player };
                ResetCard(ally);
                ally.Zone = Zone.Deck;
                ally.Owner = player;
                player.Deck.Add(ally);
                Shuffle(player.Deck);
                Say("카메오: " + Josa.Eul(chosen.Ko) + " 덱에 섞어 넣습니다.");
            }
            // 손에서 2장 버리기(손패가 그보다 적으면 있는 만큼 — 셋업 순서 근사).
            for (int i = 0; i < 2 && player.Hand.Count > 0; i++)
            {
                Card drop = player.Hand.Count == 1 ? player.Hand[0]
                    : PickCharacter("카메오 — 버릴 카드 (" + (i + 1) + "/2)", player.Hand.ToList(), true);
                if (drop == null) break;
                DiscardFromHand(drop, "카메오");
            }
            Say("카메오를 게임에서 제거합니다.");
        }

        // ══════════════════════════════════════════════ 이온 신체 구조 · 끼워진 카드

        /// <summary>그 플레이어가 조종하는 이온 신체 구조(없으면 null).</summary>
        public Card W105Ionic(PlayerState player)
        {
            if (player == null) return null;
            return player.Play.FirstOrDefault(c => W105Code(c, "58002") && !IsTextBlanked(c));
        }

        /// <summary>이온 신체 구조 아래에 끼워진 카드 목록.</summary>
        public List<Card> W105Tucked(PlayerState player)
        {
            Card ionic = W105Ionic(player);
            if (ionic == null) return new List<Card>();
            return ionic.Attachments.Where(c => c != null && c.Def != null).ToList();
        }

        public int W105TuckedCount(PlayerState player) => W105Tucked(player).Count;

        /// <summary>
        /// 카드를 이온 신체 구조 아래에 끼운다(최대 3장). 끼웠으면 true.
        /// 호출부가 원래 영역(버린 더미·손패 등)에서 먼저 제거해야 한다.
        /// </summary>
        public bool W105Tuck(PlayerState player, Card card, string source)
        {
            Card ionic = W105Ionic(player);
            if (ionic == null || card == null || card.Def == null) return false;
            if (ionic.Attachments.Count >= 3)
            {
                Say(source + ": 이온 신체 구조 아래에 이미 3장이 끼워져 있습니다.");
                return false;
            }
            ResetCard(card);
            card.Zone = Zone.Play;
            card.Host = ionic;
            card.Owner = player;
            if (!ionic.Attachments.Contains(card)) ionic.Attachments.Add(card);
            Say(source + ": " + Josa.Eul(card.Name) + " 이온 신체 구조 아래에 끼웁니다. (끼워진 카드 " +
                ionic.Attachments.Count + "장)");
            Ui.Refresh();
            return true;
        }

        /// <summary>끼워진 카드 1장을 골라 버린다(제트 벨트·평화주의 등). 버렸으면 true.</summary>
        public bool W105DiscardTucked(PlayerState player, string source)
        {
            var tucked = W105Tucked(player);
            if (tucked.Count == 0) return false;
            Card ionic = W105Ionic(player);
            Card pick = tucked.Count == 1 ? tucked[0]
                : PickCharacter(source + " — 버릴 끼워진 카드", tucked, true);
            if (pick == null) return false;
            ionic.Attachments.Remove(pick);
            pick.Host = null;
            ResetCard(pick);
            pick.Zone = Zone.Discard;
            player.Discard.Add(pick);
            Say(source + ": 끼워진 " + Josa.Eul(pick.Name) + " 버립니다.");
            Ui.Refresh();
            return true;
        }

        /// <summary>히어로 공격 보정 — 끼워진 카드 1장마다 +1(파워 재활용, 히어로 형태만).</summary>
        public int W105HeroAtkBonus(PlayerState player)
        {
            if (!W105IsWonderMan(player) || player.Form != Form.Hero) return 0;
            return W105TuckedCount(player);
        }

        /// <summary>강제 반응 — 원더맨이 기본 공격을 한 뒤 끼워진 카드를 모두 버린다.</summary>
        public void W105AfterHeroBasicAttack()
        {
            if (GameEnded || !W105IsWonderMan(Active) || Form != Form.Hero) return;
            var tucked = W105Tucked(Active);
            if (tucked.Count == 0) return;
            Card ionic = W105Ionic(Active);
            foreach (Card c in tucked)
            {
                ionic.Attachments.Remove(c);
                c.Host = null;
                ResetCard(c);
                c.Zone = Zone.Discard;
                Active.Discard.Add(c);
            }
            Say("파워 재활용: 기본 공격 뒤 끼워진 카드 " + tucked.Count + "장을 모두 버립니다.");
            Ui.Refresh();
        }

        /// <summary>
        /// 카드 플레이 뒤 반응 — 인쇄 [energy] 이벤트를 플레이했으면 그 이벤트를
        /// 버린 더미에서 끼우고 아이덴티티 피해 1점을 치료할 수 있다(이온 신체 구조).
        /// 체력이 가득해도 끼울 수 있다(공식 판정 — 치료는 0점이 될 수 있음).
        /// </summary>
        public void W105AfterCardPlayed(Card card, PlayerState controller)
        {
            if (GameEnded || card == null || card.Def == null || controller == null) return;
            if (card.Def.Kind != CardType.Event || !W105HasPrintedEnergy(card.Def)) return;
            if (!controller.Discard.Contains(card)) return;
            if (W105Ionic(controller) == null || W105TuckedCount(controller) >= 3) return;
            using (As(controller))
            {
                if (!W105Ask("이온 신체 구조",
                        Josa.Eul(card.Name) + " 이온 신체 구조 아래에 끼우고 아이덴티티 피해 1점을 치료할까요?",
                        "58002", "끼우고 치료한다"))
                    return;
                controller.Discard.Remove(card);
                if (W105Tuck(controller, card, "이온 신체 구조") && controller.Identity != null)
                    Heal(controller.Identity, 1);
            }
            Ui.Refresh();
        }

        // ══════════════════════════════════════════════ 초과 지불 · X 비용

        /// <summary>
        /// 초과 지불 창 — [energy] 자원으로 최대 max개까지 초과 지불한다.
        /// 실제로 낸 [energy] 자원 수를 돌려준다(미스터 할리우드 포함, 카드당 1회).
        /// energyOnly가 false면 자원 종류 무관(파이어버드·모든 곳에서 동시에).
        /// </summary>
        public int W105Overpay(Card playing, int max, bool energyOnly, string title)
        {
            if (GameEnded || playing == null || max <= 0) return 0;
            int afford = Math.Min(max, MaxPayable());
            Card hollywood = Play.FirstOrDefault(c => W105Code(c, "58009") && !IsTextBlanked(c));
            if (hollywood != null) afford = Math.Min(max, afford + 1);
            if (afford <= 0) return 0;
            var prompt = new ChoicePrompt
            {
                Title = title + " — 초과 지불",
                Message = (energyOnly ? "[energy] 자원" : "자원") + "으로 초과 지불할 수를 고르세요. (최대 " + max + "개)",
                PreviewCode = playing.Def != null ? playing.Def.Code : null,
                CancelLabel = "초과 지불하지 않는다"
            };
            for (int n = 1; n <= afford; n++) prompt.Add("자원 " + n + "개 초과 지불", n);
            int pick = Choose(prompt);
            if (pick < 0 || pick >= prompt.Options.Count) return 0;
            int x = (int)prompt.Options[pick].Tag;
            var req = new PaymentRequest
            {
                Title = title,
                CardKo = playing.Name,
                Message = "초과 지불할 자원 " + x + "개를 고르세요." +
                          (energyOnly ? " ([energy] 자원만)" : ""),
                Card = playing.Def,
                PlayingCard = playing,
                Cost = x,
                RequireMix = energyOnly ? new string('e', x) : ""
            };
            req.Options.AddRange(BuildPaymentOptions(playing));
            if (hollywood != null)
                req.Options.Add(new ResourceOption
                {
                    Id = "w105hollywood:" + hollywood.Uid,
                    Label = "미스터 할리우드 (에너지 1, 초과 지불 전용)",
                    Type = "energy",
                    Value = 1,
                    Card = hollywood,
                    Source = "w105hollywood"
                });
            PaymentResult pay = Ui.Pay(req);
            if (pay == null || pay.Cancelled || !PaymentMeets(req, pay)) return 0;
            if (energyOnly && !PaymentRules.Satisfied(new string('e', x), pay.Used)) return 0;
            ApplyPayment(pay, x);
            Say(title + ": 자원 " + x + "개를 초과 지불했습니다.");
            return x;
        }

        // ══════════════════════════════════════════════ 자원 생성 (제트 벨트 · 미스터 할리우드 · 에너지 흡수)

        /// <summary>
        /// 에너지 흡수(58006) — 손패 자원 카드. 소비할 때 피해 최대 3점을 받아
        /// [energy] 자원을 그만큼 추가로 생성한다. 결제 선택지는 피해량별(0~3)로 나눈다.
        /// 히어로 난입이라 히어로 형태에서만 추가 생성이 가능하다.
        /// </summary>
        public void W105AddResourceOptions(List<ResourceOption> opts, Card playing)
        {
            if (opts == null) return;
            foreach (Card c in Hand.Where(c => W105Code(c, "58006")).ToList())
            {
                if (playing != null && ReferenceEquals(c, playing)) continue;
                // 기본 선택지(에너지 1)는 BuildPaymentOptions가 이미 넣었다 — 추가분만 얹는다.
                if (Form != Form.Hero) continue;
                for (int dmg = 1; dmg <= 3; dmg++)
                {
                    opts.Add(new ResourceOption
                    {
                        Id = "w105siphon:" + c.Uid + ":" + dmg,
                        Label = "에너지 흡수 (피해 " + dmg + "점 → " + CardText.IconsKo("energy", 1 + dmg) + ")",
                        Type = "energy",
                        Value = 1 + dmg,
                        Card = c,
                        Source = "w105siphon" + dmg
                    });
                }
            }
        }

        /// <summary>결제에 쓴 W105 자원 선택지의 비용을 실제로 낸다(ApplyPayment 훅).</summary>
        public void W105ResourceUsed(ResourceOption o)
        {
            if (o == null || o.Card == null) return;
            if (o.Source == "w105jetbelt")
            {
                o.Card.Exhausted = true;
                Say("제트 벨트: 소진해 [energy] 자원 1개를 생성합니다.");
            }
            else if (o.Source == "w105jetbelt-tucked")
            {
                o.Card.Exhausted = true;
                Say("제트 벨트: 소진하고 끼워진 카드 1장을 버려 [energy] 자원 1개를 생성합니다.");
                W105DiscardTucked(Active, "제트 벨트");
            }
            else if (o.Source == "w105hollywood")
            {
                Say("미스터 할리우드: 초과 지불용 [energy] 자원 1개를 생성합니다. (카드당 1회)");
            }
            else if (o.Source != null && o.Source.StartsWith("w105siphon"))
            {
                int dmg = o.Source.Length > 10 ? o.Source[10] - '0' : 0;
                if (Hand.Contains(o.Card)) DiscardFromHand(o.Card, "에너지 흡수");
                if (dmg > 0 && Identity != null)
                {
                    Say("에너지 흡수: 피해 " + dmg + "점을 받고 [energy] 자원을 추가로 생성합니다.");
                    DealDamage(Identity, dmg, false, "에너지 흡수");
                }
            }
            Ui.Refresh();
        }

        // ══════════════════════════════════════════════ 수치 보정 (영웅적 단련 · 자비스)

        /// <summary>저지 보정 — 영웅적 단련(58021) 조종 중이면 +1.</summary>
        public int W105HeroThwBonus(PlayerState player)
        {
            if (player == null) return 0;
            return player.Play.Count(c => W105Code(c, "58021") && !IsTextBlanked(c));
        }

        /// <summary>최대 체력 보정 — 영웅적 단련(58021) 1장마다 +3.</summary>
        public int W105HeroHpBonus(PlayerState player)
        {
            if (player == null) return 0;
            return player.Play.Count(c => W105Code(c, "58021") && !IsTextBlanked(c)) * 3;
        }

        /// <summary>자비스(58024) — 단계가 끝날 때까지 회복 +2(플레이어별).</summary>
        public readonly Dictionary<PlayerState, int> W105JarvisRec = new Dictionary<PlayerState, int>();

        public int W105RecBonus(PlayerState player)
        {
            if (player == null) return 0;
            return W105JarvisRec.TryGetValue(player, out int v) ? v : 0;
        }

        public void W105EndOfPhase()
        {
            W105JarvisRec.Clear();
            W105NoConsequentialSet.Clear();
            W105DisarmingPending = null;
        }

        // ══════════════════════════════════════════════ 형태 변경 반응 (선글라스 · 자비스)

        /// <summary>
        /// 형태를 바꾼 뒤 — 시그니처 선글라스(58010)와 자비스(58024) 반응을 제시한다.
        /// OnFormChanged 말미에서 부른다(활성 플레이어 기준).
        /// </summary>
        public void W105AfterFormChanged()
        {
            if (GameEnded) return;
            // 시그니처 선글라스 — 조종자 본인만.
            Card glasses = Play.FirstOrDefault(c => W105Code(c, "58010") && !IsTextBlanked(c));
            if (glasses != null && W105Ionic(Active) != null)
            {
                var prompt = new ChoicePrompt
                {
                    Title = "시그니처 선글라스",
                    Message = "형태를 바꿨습니다. 다음 중 하나를 선택하세요.",
                    PreviewCode = "58010",
                    CancelLabel = "넘어간다"
                };
                bool canTuck = W105TuckedCount(Active) < 3 &&
                               Discard.Any(c => c.Def != null && W105HasPrintedEnergy(c.Def) &&
                                                (c.Def.Kind == CardType.Event || c.Def.Kind == CardType.Resource));
                bool canTake = W105TuckedCount(Active) > 0;
                if (canTuck) prompt.Add("버린 더미의 [energy] 이벤트/자원 카드를 끼운다", "tuck");
                if (canTake) prompt.Add("끼워진 카드 1장을 손에 넣는다", "take");
                if (prompt.Options.Count > 0)
                {
                    int pick = Choose(prompt);
                    if (pick >= 0 && pick < prompt.Options.Count)
                    {
                        string mode = (string)prompt.Options[pick].Tag;
                        if (mode == "tuck")
                        {
                            var cands = Discard.Where(c => c.Def != null && W105HasPrintedEnergy(c.Def) &&
                                (c.Def.Kind == CardType.Event || c.Def.Kind == CardType.Resource)).ToList();
                            Card sel = cands.Count == 1 ? cands[0]
                                : PickCharacter("시그니처 선글라스 — 끼울 카드", cands);
                            if (sel != null)
                            {
                                Discard.Remove(sel);
                                W105Tuck(Active, sel, "시그니처 선글라스");
                            }
                        }
                        else
                        {
                            var tucked = W105Tucked(Active);
                            Card sel = tucked.Count == 1 ? tucked[0]
                                : PickCharacter("시그니처 선글라스 — 손에 넣을 카드", tucked);
                            if (sel != null)
                            {
                                W105Ionic(Active).Attachments.Remove(sel);
                                sel.Host = null;
                                ResetCard(sel);
                                sel.Zone = Zone.Hand;
                                EnterHand(Active, sel);
                                Say("시그니처 선글라스: 끼워진 " + Josa.Eul(sel.Name) + " 손에 넣습니다.");
                            }
                        }
                    }
                }
            }
            // 자비스 — [[어벤져]] 히어로가 일상 형태로 바뀐 뒤, 조종자가 소진해 선택.
            // 구간60 E3 — 대상은 전환한 그 아이덴티티다(자비스 조종자가 아님).
            PlayerState changedPlayer = Active;
            if (Form == Form.AlterEgo && ((HeroDef != null && TraitsContain(HeroDef.Traits, "Avenger")) || HasTrait(Identity, "Avenger")))
            {
                foreach (PlayerState owner in PlayersInPlayerOrder().Where(p => p != null && !p.Defeated).ToList())
                {
                    Card jarvis = owner.Play.FirstOrDefault(c => W105Code(c, "58024") &&
                                                                 !c.Exhausted && !IsTextBlanked(c));
                    if (jarvis == null) continue;
                    using (As(owner))
                    {
                        var prompt = new ChoicePrompt
                        {
                            Title = "자비스",
                            Message = Josa.Iga(changedPlayer.HeroName) + " 일상 형태로 바뀌었습니다. 자비스를 소진해 다음 중 하나를 선택하세요.",
                            PreviewCode = "58024",
                            CancelLabel = "넘어간다"
                        };
                        prompt.Add("그 아이덴티티 회복 +2 (단계 끝까지)", "rec");
                        bool hasStatus = changedPlayer.Identity != null &&
                            ((changedPlayer.Identity.Status & Status.Stunned) != 0 ||
                             (changedPlayer.Identity.Status & Status.Confused) != 0 ||
                             (changedPlayer.Identity.Status & Status.Tough) != 0);
                        if (hasStatus) prompt.Add("그 아이덴티티의 상태 카드 1장 버리기", "status");
                        int pick = Choose(prompt);
                        if (pick < 0 || pick >= prompt.Options.Count) continue;
                        jarvis.Exhausted = true;
                        string mode = (string)prompt.Options[pick].Tag;
                        if (mode == "rec")
                        {
                            W105JarvisRec[changedPlayer] = W105RecBonus(changedPlayer) + 2;
                            Say("자비스: " + Josa.Eun(changedPlayer.HeroName) + " 단계가 끝날 때까지 회복 +2를 얻습니다.");
                        }
                        else if (changedPlayer.Identity != null)
                        {
                            var statuses = new List<Status>();
                            if ((changedPlayer.Identity.Status & Status.Stunned) != 0) statuses.Add(Status.Stunned);
                            if ((changedPlayer.Identity.Status & Status.Confused) != 0) statuses.Add(Status.Confused);
                            if ((changedPlayer.Identity.Status & Status.Tough) != 0) statuses.Add(Status.Tough);
                            Status st = statuses[0];
                            if (statuses.Count > 1)
                            {
                                var sp = new ChoicePrompt
                                {
                                    Title = "자비스 — 버릴 상태",
                                    Message = "버릴 상태 카드를 고르세요.",
                                    PreviewCode = "58024",
                                    Cancelable = false
                                };
                                foreach (Status s in statuses)
                                    sp.Add(s == Status.Stunned ? "기절" : s == Status.Confused ? "혼란" : "강인함", s);
                                int si = Choose(sp);
                                if (si >= 0 && si < sp.Options.Count) st = (Status)sp.Options[si].Tag;
                            }
                            changedPlayer.Identity.Status &= ~st;
                            Say("자비스: " + changedPlayer.HeroName + "의 상태 카드를 버립니다.");
                        }
                    }
                }
            }
            Ui.Refresh();
        }

        // ══════════════════════════════════════════════ 격파 대체 ("넌 뭐야?")

        /// <summary>
        /// 강제 난입 — 원더맨이 격파되려 할 때 체력 다이얼을 4로 맞추고 일상 형태로 바꾸며,
        /// 끼워진 카드가 3장이 될 때까지 [energy] 이벤트를 끼울 수 있다. 이 카드는 게임에서 제거.
        /// 처리했으면 true(격파 판정 지점에서 부른다).
        /// </summary>
        public bool W105WhatAreYouIntercept(PlayerState owner)
        {
            if (GameEnded || owner == null || !W105IsWonderMan(owner) || owner.Identity == null) return false;
            Card card = owner.Play.FirstOrDefault(c => W105Code(c, "58011") && !IsTextBlanked(c));
            if (card == null) return false;
            owner.Play.Remove(card);
            ResetCard(card);
            card.Zone = Zone.Removed;
            owner.Identity.Damage = Math.Max(0, owner.Identity.MaxHp - 4);
            Say("\"넌 뭐야?\": 원더맨이 격파되는 대신 체력이 4가 되고 일상 형태로 바뀝니다. 이 카드를 게임에서 제거합니다.");
            using (As(owner))
            {
                if (owner.Form != Form.AlterEgo) ChangeFormByEffect();
                while (!GameEnded && W105Ionic(owner) != null && W105TuckedCount(owner) < 3)
                {
                    var cands = owner.Discard.Where(c => c.Def != null &&
                        c.Def.Kind == CardType.Event && W105HasPrintedEnergy(c.Def)).ToList();
                    if (cands.Count == 0) break;
                    if (!W105Ask("\"넌 뭐야?\"",
                            "버린 더미에서 인쇄된 [energy] 자원이 있는 이벤트를 이온 신체 구조 아래에 끼울까요? (끼워진 카드 " +
                            W105TuckedCount(owner) + "/3)",
                            "58011", "끼운다"))
                        break;
                    Card sel = cands.Count == 1 ? cands[0]
                        : PickCharacter("\"넌 뭐야?\" — 끼울 이벤트", cands);
                    if (sel == null) break;
                    owner.Discard.Remove(sel);
                    if (!W105Tuck(owner, sel, "\"넌 뭐야?\"")) break;
                }
            }
            Ui.Refresh();
            return true;
        }

        // ══════════════════════════════════════════════ 의무 (평화주의)

        /// <summary>평화주의(58025) — 사이먼 윌리엄스 플레이어에게 간다. 처리했으면 true.</summary>
        public bool W105ResolveObligation(Card c)
        {
            if (!W105Code(c, "58025")) return false;
            PlayerState simon = Players.FirstOrDefault(p => W105IsWonderMan(p) && !p.Defeated) ?? Active;
            c.Zone = Zone.Play;
            c.Owner = simon;
            if (!simon.Play.Contains(c)) simon.Play.Add(c);
            Say("평화주의: 사이먼 윌리엄스 플레이어에게 갑니다. 원더맨은 공격할 수 없습니다.");
            Ui.Refresh();
            return true;
        }

        /// <summary>평화주의가 플레이 영역에 있으면 원더맨은 공격할 수 없다(기본 공격·공격 이벤트).</summary>
        public bool W105CannotAttack()
        {
            return W105IsWonderMan(Active) &&
                   Active.Play.Any(c => W105Code(c, "58025") && !IsTextBlanked(c));
        }

        /// <summary>
        /// 형제 대 형제(58027) — 그림 리퍼를 공격하는 추가 비용으로 손패 1장을 버린다.
        /// 공격 선언 지점에서 부른다. 비용을 냈거나 해당 없으면 true, 취소하면 false.
        /// </summary>
        public bool W105BrotherAdditionalCost(Card target)
        {
            if (!W105Code(target, "58026")) return true;
            if (!SideSchemes.Any(s => W105Code(s, "58027") && !IsTextBlanked(s))) return true;
            if (Hand.Count == 0)
            {
                Say("형제 대 형제: 버릴 손패가 없어 그림 리퍼를 공격할 수 없습니다.");
                return false;
            }
            Card drop = Hand.Count == 1 ? Hand[0]
                : PickCharacter("형제 대 형제 — 공격 추가 비용으로 버릴 카드", Hand.ToList());
            if (drop == null) return false;
            DiscardFromHand(drop, "형제 대 형제");
            Say("형제 대 형제: 그림 리퍼를 공격하는 추가 비용으로 " + Josa.Eul(drop.Name) + " 버립니다.");
            return true;
        }

        // ══════════════════════════════════════════════ 동료 반응 · 난입

        /// <summary>호크아이(58013) — 동료가 기본 저지를 한 뒤 화살 카운터 1개로 하수인에게 피해 2.</summary>
        public void W105AfterAllyThwart(Card ally)
        {
            if (GameEnded || ally == null) return;
            foreach (PlayerState owner in PlayersInPlayerOrder().Where(p => p != null && !p.Defeated).ToList())
            {
                Card hawkeye = owner.Play.FirstOrDefault(c => W105Code(c, "58013") &&
                                                              c.Counters > 0 && !IsTextBlanked(c));
                if (hawkeye == null) continue;
                var minions = Minions.Where(m => m != null && m.Def != null).ToList();
                if (minions.Count == 0) continue;
                using (As(owner))
                {
                    if (!W105Ask("호크아이",
                            Josa.Iga(ally.Name) + " 기본 저지를 했습니다. 화살 카운터 1개를 제거해 하수인 하나에게 피해 2점을 줄까요? (화살 " +
                            hawkeye.Counters + "개)",
                            "58013", "화살을 쏜다"))
                        continue;
                    Card target = minions.Count == 1 ? minions[0]
                        : PickCharacter("호크아이 — 피해 2점을 줄 하수인", minions);
                    if (target == null || !Minions.Contains(target)) continue;
                    hawkeye.Counters--;
                    Say("호크아이: 화살 카운터 1개를 제거해 " + target.Name + "에게 피해 2점을 줍니다. (남은 화살 " +
                        hawkeye.Counters + "개)");
                    DealDamage(target, 2, false, "호크아이");
                }
                if (GameEnded) return;
            }
            Ui.Refresh();
        }

        /// <summary>소드맨(58022) 기본 공격 관통.</summary>
        public bool W105AllyPiercing(Card ally) =>
            W105Code(ally, "58022") && !IsTextBlanked(ally);

        /// <summary>합동 공격(58020)으로 결과 피해를 받지 않는 동료.</summary>
        public readonly HashSet<Card> W105NoConsequentialSet = new HashSet<Card>();

        public bool W105ConsumeNoConsequential(Card ally)
        {
            if (ally == null || !W105NoConsequentialSet.Contains(ally)) return false;
            W105NoConsequentialSet.Remove(ally);
            Say("합동 공격: " + Josa.Eun(ally.Name) + " 이번 사용으로 결과 피해를 받지 않습니다.");
            return true;
        }

        /// <summary>
        /// 합동 공격(58020) 히어로 난입 — 동료가 기본 능력을 사용할 때 히어로를 소진해
        /// 같은 능력을 더한다. 더할 수치를 돌려준다(0이면 사용하지 않음).
        /// </summary>
        public int W105OfferUnifiedStrike(Card ally, bool isAttack)
        {
            if (GameEnded || ally == null) return 0;
            // 구간60 E2 — 어느 동료의 기본 능력에도, 다른 플레이어 손의 합동 공격도 쓸 수 있다.
            foreach (PlayerState owner in PlayersInPlayerOrder().Where(p => p != null && !p.Defeated &&
                                                              p.Form == Form.Hero && p.Identity != null &&
                                                              !p.Identity.Exhausted).ToList())
            {
            Card card = owner.Hand.FirstOrDefault(c => W105Code(c, "58020"));
            if (card == null) continue;
            using (As(owner))
            {
                if (Form != Form.Hero || Identity.Exhausted) continue;
                int bonus = isAttack ? HeroAtk : HeroThw;
                if (!W105Ask("합동 공격",
                        Josa.Iga(ally.Name) + " 기본 " + Josa.Eul((isAttack ? "공격" : "저지")) + " 사용합니다. " +
                        "히어로를 소진해 " + (isAttack ? "공격" : "저지") + " +" + Josa.Eul(bonus) + " 더하고 결과 피해를 없앨까요?",
                        "58020", "합동 공격 사용"))
                    continue;
                int cost = ComputeCost(card.Def);
                if (cost > 0)
                {
                    var req = new PaymentRequest
                    {
                        Title = "합동 공격", CardKo = card.Def.Ko,
                        Message = "비용 " + Josa.Eul(cost) + " 지불하세요.",
                        Card = card.Def, PlayingCard = card, Cost = cost
                    };
                    req.Options.AddRange(BuildPaymentOptions(card));
                    PaymentResult pay = Ui.Pay(req);
                    if (pay == null || pay.Cancelled) continue;
                    ApplyPayment(pay, cost, card);
                }
                else ConsumeOneShotDiscounts(card);
                DiscardFromHand(card, "합동 공격");
                Identity.Exhausted = true;
                W105NoConsequentialSet.Add(ally);
                Say("합동 공격: 히어로를 소진해 " + ally.Name + "의 " +
                    (isAttack ? "공격" : "저지") + "에 +" + Josa.Eul(bonus) + " 더합니다.");
                Ui.Refresh();
                return bonus;
            }
            }
            return 0;
        }

        /// <summary>
        /// 파이어버드(58012) 난입 — 결과 피해로 격파되려 할 때 부활 카운터 1개를 제거해
        /// 피해를 모두 치료한다. 처리했으면 true(ConsequentialDamage 시작에서 부른다).
        /// </summary>
        public bool W105FirebirdSave(Card ally, int amount)
        {
            if (!W105Code(ally, "58012") || IsTextBlanked(ally)) return false;
            if (amount <= 0 || ally.Counters <= 0 || ally.Tough) return false;
            if (ally.Damage + amount < ally.MaxHp) return false;
            ally.Counters--;
            int healed = ally.Damage;
            ally.Damage = 0;
            Say("파이어버드: 부활 카운터 1개를 제거해 격파되는 대신 피해 " + healed +
                "점을 모두 치료합니다. (남은 부활 카운터 " + ally.Counters + "개)");
            Ui.Refresh();
            return true;
        }

        /// <summary>
        /// 뭉치면 강하다(58019) 히어로 난입 — 히어로가 아닌 캐릭터가 피해를 받으려 할 때
        /// 히어로와 특성을 공유하면 방어 수치만큼 줄인다. 줄인 뒤 피해량을 돌려준다.
        /// DealDamage 적용 직전에서 부른다.
        /// </summary>
        public int W105ReduceDamage(Card target, int amount)
        {
            if (GameEnded || target == null || target.Def == null || amount <= 0) return amount;
            foreach (PlayerState owner in PlayersInPlayerOrder().Where(p => p != null && !p.Defeated &&
                                                              p.Form == Form.Hero).ToList())
            {
                if (amount <= 0) break;
                if (target == owner.Identity) continue;
                Card card = owner.Hand.FirstOrDefault(c => W105Code(c, "58019"));
                if (card == null) continue;
                if (!W105SharesTraitWithHero(owner, target)) continue;
                using (As(owner))
                {
                    int def = HeroDef_;
                    if (def <= 0) continue;
                    if (!W105Ask("뭉치면 강하다",
                            Josa.Iga(target.Name) + " 피해 " + amount + "점을 받으려 합니다. " +
                            "뭉치면 강하다를 내어 피해를 방어 수치(" + def + ")만큼 줄일까요?",
                            "58019", "사용한다"))
                        continue;
                    int cost = ComputeCost(card.Def);
                    if (cost > 0)
                    {
                        var req = new PaymentRequest
                        {
                            Title = "뭉치면 강하다", CardKo = card.Def.Ko,
                            Message = "비용 " + Josa.Eul(cost) + " 지불하세요.",
                            Card = card.Def, PlayingCard = card, Cost = cost
                        };
                        req.Options.AddRange(BuildPaymentOptions(card));
                        PaymentResult pay = Ui.Pay(req);
                        if (pay == null || pay.Cancelled) continue;
                        ApplyPayment(pay, cost, card);
                    }
                    else ConsumeOneShotDiscounts(card);
                    DiscardFromHand(card, "뭉치면 강하다");
                    int reduced = Math.Min(amount, def);
                    amount -= reduced;
                    Say("뭉치면 강하다: " + Josa.Iga(target.Name) + " 받는 피해를 " + reduced +
                        "점 줄입니다. (남은 피해 " + amount + "점)");
                }
            }
            return amount;
        }

        /// <summary>그 캐릭터가 그 플레이어의 히어로와 인쇄 특성을 하나라도 공유하는가.</summary>
        public bool W105SharesTraitWithHero(PlayerState owner, Card target)
        {
            if (owner == null || owner.HeroDef == null || target == null || target.Def == null) return false;
            string heroTraits = owner.HeroDef.Traits ?? "";
            string targetTraits = target.Def.Traits ?? "";
            foreach (string raw in heroTraits.Split('.'))
            {
                string trait = raw.Trim();
                if (trait.Length == 0) continue;
                if (TraitsContain(targetTraits, trait)) return true;
                if (target.GrantedTraits != null && target.GrantedTraits.Contains(trait)) return true;
            }
            return false;
        }

        // 구간60 E5·E6 — 공격 이벤트로 이미 처리한 이벤트 카드(추가 비용·십자포화 중복 방지).
        private readonly HashSet<Card> _w105AttackEventHandled = new HashSet<Card>();

        /// <summary>
        /// 공격 이벤트 경로의 형제 대 형제 추가 비용·십자포화. 비용을 못 내면 false.
        /// </summary>
        public bool W105AttackEventHooks(Card attacker, Card target)
        {
            if (ResolvingEventCard == null || !HasTrait(ResolvingEventCard, "Attack")) return true;
            if (attacker == null || target == null || !Enemies.Contains(target)) return true;
            if (!_w105AttackEventHandled.Add(ResolvingEventCard)) return true;
            if (!W105BrotherAdditionalCost(target)) return false;
            W105BeforeFriendlyAttack(attacker);
            return true;
        }

        /// <summary>
        /// 십자포화(58030) 난입 — 우호적인 캐릭터가 공격할 때 장착된 하수인에게 피해 1점.
        /// 기본 공격 선언 지점에서 부른다(공격 이벤트는 근사 — 보고 확인 필요).
        /// </summary>
        public void W105BeforeFriendlyAttack(Card attacker)
        {
            if (GameEnded || attacker == null) return;
            foreach (Card host in Minions.Where(m => m != null && m.Attachments.Any(a =>
                         W105Code(a, "58030") && !IsTextBlanked(a))).ToList())
            {
                if (GameEnded || !Minions.Contains(host)) continue;
                Say("십자포화: " + Josa.Iga(attacker.Name) + " 공격해 장착된 " + host.Name +
                    "에게 피해 1점을 줍니다.");
                DealDamage(host, 1, false, "십자포화");
            }
            Ui.Refresh();
        }

        // ══════════════════════════════════════════════ 방어 난입 (소드맨 · 무력화 방어)

        /// <summary>근사 구조 개선 — 소드맨 반응 창이 열려 있는 공격자(방어 흐름이 무장한다).
        /// 부스트 공개 지점(RevealPendingAttackBoost)이 뒤집힌 직후·★ 해결 전에 제시한다.</summary>
        public Card W105SwordsmanWindowAttacker;
        /// <summary>부스트 공개 지점에서 선언된 소드맨(방어 흐름이 가져가 소비한다).</summary>
        public Card W105SwordsmanDeclared;

        /// <summary>
        /// 소드맨(58022) 히어로 반응 — 방어되지 않은 공격에서 부스트 카드가 뒤집힌 뒤
        /// 소진하지 않고 방어자로 선언할 수 있다. 선언하면 그 카드를 돌려준다.
        /// </summary>
        public Card W105OfferSwordsmanDefender(Card attacker)
        {
            if (GameEnded || attacker == null) return null;
            foreach (PlayerState owner in PlayersInPlayerOrder().Where(p => p != null && !p.Defeated &&
                                                              p.Form == Form.Hero).ToList())
            {
                Card swordsman = owner.Play.FirstOrDefault(c => W105Code(c, "58022") &&
                                                                !IsTextBlanked(c));
                if (swordsman == null) continue;
                using (As(owner))
                {
                    if (W105Ask("소드맨",
                            attacker.Name + "의 방어되지 않은 공격입니다. 소드맨을 소진하지 않고 방어자로 선언할까요?",
                            "58022", "방어자로 선언한다"))
                        return swordsman;
                }
            }
            return null;
        }

        /// <summary>무력화 방어(58033)를 낸 공격자 — 피해 적용 뒤 장착물 버리기 판정에 쓴다.</summary>
        public Card W105DisarmingPending;

        /// <summary>
        /// 무력화 방어(58033) 히어로 난입(방어) — 히어로가 방어할 때 방어 +2.
        /// 더할 방어 수치를 돌려준다(0이면 사용하지 않음).
        /// </summary>
        public int W105OfferDisarmingDefense(Card attacker)
        {
            if (GameEnded || attacker == null || Form != Form.Hero) return 0;
            Card card = Hand.FirstOrDefault(c => W105Code(c, "58033"));
            if (card == null) return 0;
            if (!W105Ask("무력화 방어",
                    attacker.Name + "의 공격을 방어합니다. 무력화 방어를 내어 이번 공격에 방어 +2를 얻을까요? " +
                    "(피해를 받지 않으면 공격자의 히어로 행동/반응 장착물 1장을 버립니다)",
                    "58033", "사용한다"))
                return 0;
            int cost = ComputeCost(card.Def);
            if (cost > 0)
            {
                var req = new PaymentRequest
                {
                    Title = "무력화 방어", CardKo = card.Def.Ko,
                    Message = "비용 " + Josa.Eul(cost) + " 지불하세요.",
                    Card = card.Def, PlayingCard = card, Cost = cost
                };
                req.Options.AddRange(BuildPaymentOptions(card));
                PaymentResult pay = Ui.Pay(req);
                if (pay == null || pay.Cancelled) return 0;
                ApplyPayment(pay, cost, card);
            }
            else ConsumeOneShotDiscounts(card);
            DiscardFromHand(card, "무력화 방어");
            W105DisarmingPending = attacker;
            Say("무력화 방어: 이번 공격에 방어 +2를 얻습니다.");
            Ui.Refresh();
            return 2;
        }

        /// <summary>
        /// 무력화 방어 후속 — 그 공격으로 피해를 받지 않았다면 공격자에게 장착된
        /// "히어로 행동"/"히어로 반응" 문구가 있는 장착물 1장을 버린다.
        /// </summary>
        public void W105AfterHeroDefended(Card attacker, int damageTaken)
        {
            if (W105DisarmingPending == null || attacker != W105DisarmingPending) return;
            W105DisarmingPending = null;
            if (GameEnded || damageTaken > 0 || attacker == null) return;
            var cands = attacker.Attachments.Where(a => a != null && a.Def != null && !a.Def.Permanent && // 영속 제외
                ((a.Def.TextEn ?? "").Contains("<b>Hero Action</b>") ||
                 (a.Def.TextEn ?? "").Contains("<b>Hero Response</b>"))).ToList();
            if (cands.Count == 0)
            {
                Say("무력화 방어: 피해를 받지 않았지만 버릴 장착물이 없습니다.");
                return;
            }
            Card pick = cands.Count == 1 ? cands[0]
                : PickCharacter("무력화 방어 — 버릴 장착물", cands);
            if (pick == null) return;
            attacker.Attachments.Remove(pick);
            pick.Host = null;
            DiscardFromPlay(pick, "무력화 방어");
            Say("무력화 방어: " + attacker.Name + "에게 장착된 " + Josa.Eul(pick.Name) + " 버립니다.");
            Ui.Refresh();
        }

        // ══════════════════════════════════════════════ 네메시스 (그림 리퍼)

        /// <summary>
        /// 그림 리퍼(58026) 강제 반응 — 공격해 동료를 격파한 뒤 그 동료의 조종자에게
        /// 뒷면 조우 카드 1장을 준다. DefeatAlly 말미에서 부른다.
        /// 공격으로 격파했는지는 근사한다(그림 리퍼가 플레이 영역에 있고 동료가
        /// 그 공격으로 쓰러진 경우를 호출부가 보장 — 보고 확인 필요).
        /// </summary>
        public void W105AfterAllyDefeated(Card ally, PlayerState allyController = null)
        {
            if (GameEnded || ally == null) return;
            Card reaper = Minions.FirstOrDefault(m => W105Code(m, "58026") && !IsTextBlanked(m));
            if (reaper == null) return;
            // 구간60 E4 — 그림 리퍼의 그 공격으로 격파된 경우만.
            if (W82CurrentAttacker != reaper) return;
            PlayerState controller = allyController ?? ally.Owner ?? Active;
            if (controller == null || controller.Defeated) return;
            Say("그림 리퍼: 동료를 격파해 그 조종자에게 뒷면 조우 카드 1장을 줍니다. (강제 반응)");
            Wave3GiveFacedownEncounter(controller, "그림 리퍼");
            Ui.Refresh();
        }

        /// <summary>플레이 영역의 그림 리퍼(없으면 null).</summary>
        public Card W105GrimReaper() =>
            Minions.FirstOrDefault(m => W105Code(m, "58026"));

        /// <summary>
        /// 그림 리퍼를 찾아 공개한다(죽음은 죽지 않는다). 조우 덱·버린 더미·따로 빼 둔 곳 순.
        /// 공개했으면 true.
        /// </summary>
        public bool W105FindAndRevealGrimReaper(PlayerState target)
        {
            if (W105GrimReaper() != null) return true;
            Card reaper = EncounterDeck.FirstOrDefault(c => W105Code(c, "58026")) ??
                          EncounterDiscard.FirstOrDefault(c => W105Code(c, "58026")) ??
                          SetAside.FirstOrDefault(c => W105Code(c, "58026"));
            if (reaper == null)
            {
                Say("죽음은 죽지 않는다: 그림 리퍼를 찾을 수 없습니다.");
                return false;
            }
            EncounterDeck.Remove(reaper);
            EncounterDiscard.Remove(reaper);
            SetAside.Remove(reaper);
            Say("죽음은 죽지 않는다: 그림 리퍼를 찾아 공개합니다.");
            using (As(target ?? Active))
                PutMinion(reaper, true);
            Shuffle(EncounterDeck);
            return W105GrimReaper() != null;
        }

        /// <summary>그림 리퍼가 대상 플레이어를 상대로 활성화한다(공격/암약은 형태 기준).</summary>
        public void W105GrimReaperActivates(PlayerState target)
        {
            Card reaper = W105GrimReaper();
            if (reaper == null || GameEnded) return;
            PlayerState p = target ?? Active;
            using (As(p))
            {
                Say("그림 리퍼가 당신을 상대로 활성화합니다.");
                MinionActivation(reaper);
            }
            Ui.Refresh();
        }
    }
}
