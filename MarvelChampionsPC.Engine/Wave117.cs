using System;
using System.Collections.Generic;
using System.Linq;

namespace MarvelChampionsPC.Engine
{
    /// <summary>
    /// Wave 11 구간 G — 아이언 피스트 영웅 팩(코드 64, 팩 iron_fist) 공용 상태·수치·반응 훅.
    /// 카드별 효과는 Wave117Cards.cs, 등록은 Cards/Handlers/Wave117Handlers.cs.
    /// 데이터는 tools/wave11_64_fragment.json 조각으로 병합한다(cards.json 직접 편집 금지 구간).
    /// 번역명은 WAVE11_TRANSLATION_CONFIRMED.md 확정본, 수치는 MarvelCDB + 실물 이미지 대조.
    ///
    /// 핵심 메커니즘: 기 카운터(아이덴티티 Counters), [[테크닉]] 임시 업그레이드 5종,
    /// 할인(Discount) 키워드, 정확히 방어/정확히 격파, 취약.
    ///
    /// ── 공용 파일 훅 호출 지점 (중앙 병합 담당) ──
    ///  1. PlayerActions.cs HeroSpecial/AlterEgoSpecial:
    ///       if (W117HeroSpecial()) return; / if (W117AlterEgoSpecial()) return;
    ///     // 대니 랜드 명상(행동, 페이즈당 1회): 덱/버린 더미에서 [[테크닉]] 찾아 플레이 영역에
    ///  2. PlayerActions.cs ComputeCost: c += W117CostDelta(def);
    ///     // 할인: 64019·64030 할인1(무술가/군인) · 64023 할인1(무술가) · 64032 할인2(무술가)
    ///     PlayBlockReason: W117PlayBlock(card) 를 다른 웨이브 PlayBlock 옆에 연결
    ///     RequiresHero 목록: 64002 64003 64004 64005 64016 64023 64024
    ///     InterruptOnly 목록: 64015 (반항 — 부스트 공개 난입 전용)
    ///     Duo.cs AnyPlayerControlCodes: "64018" (방향 전환 숙련 — 아무 플레이어 조종)
    ///     Deck.cs TeamUpPairs: 64024(및 62023) → iron-fist/luke-cage
    ///     Wave63.cs W63TeamUpCharactersInPlay: 64024/62023 케이스
    ///       (아이언 피스트 64001a/동료 64014·09014 + 루크 케이지 62001a/동료 64022·01076·61003)
    ///       — W117PlayBlock이 자체 판정도 하므로 중복돼도 무해하다.
    ///     Game.cs TraitNameKo: Martial Artist→무술가 · K'un-Lun→쿤룬
    ///       (Technique→테크닉·Defender→디펜더·Soldier→군인·Civilian→시민 등 기존 표 확인)
    ///     Core.cs PackOwner "64" → "iron-fist" · Ui/Menu.cs 팩명 iron_fist/iron-fist
    ///  3. PlayerActions.cs 카드 플레이 뒤(W105AfterCardPlayed 옆):
    ///                                                  W117AfterCardPlayed(card, controller);
    ///     // 무술의 달인 기 카운터 반응 · 피 흘릴 시간은 없다(64019) 치료 반응 ·
    ///     // 천 번 베여 죽기(64030) 공격 반응 (셋 다 "카드를 플레이한 뒤", 이 카드 포함)
    ///     플레이어 단계 종료(플레이어 단계가 끝날 때): W117EndOfPlayerPhase();
    ///     // 강제 반응: 기 카운터 4개만 남기고 제거분만큼 치료 (히어로 형태만)
    ///     단계 종료(W105EndOfPhase 옆):              W117EndOfPhase(); // 공격 추적·결과 피해 플래그 정리
    ///     라운드 종료(W63DiscardTemporary 옆):        W117DiscardTemporary();
    ///     // 플레이어 임시 카드 버리기. 대니 랜드(일상) 조종 [[테크닉]]은 임시를 잃어 남는다.
    ///  4. Players.cs MaxHandSize:                     v += G.W117HandBonus(this);   // 친절한 행인 +1
    ///     Players.cs HeroDef_:                       v += G.W117HeroDefBonus(this); // 루크 케이지(64022) 특성 공유 시 +1
    ///     Players.cs HeroRetaliate:                  + G.W117HeroRetaliateBonus(this); // 용을 구현하다 기 카운터만큼
    ///  5. PlayerActions.cs StrikeAndRetaliate 시작:    W117NoteAttack(attacker, target);
    ///     // 이번 단계 히어로/무술가에게 공격받은 적 기록(린 리·콜린 윙 판정)
    ///     StrikeAndRetaliate 피해 확정 전(W64OfferWarriorSkill 옆):
    ///       if (attacker != null && attacker == Identity)
    ///           amount += W117ChannelBonus(attacker, target, source == "기본 공격");
    ///     // 아이언 피스트 집중(64008): 기 1개 제거 → 피해 +1(기본 공격 +2)
    ///     동료 기본 공격 뒤(결과 피해 전, hpBefore는 공격 전 남은 체력):
    ///                                                  W117AfterAllyBasicAttack(ally, target, atk, hpBefore);
    ///     // 린 리(64014) 기절 반응 + 정확히 격파/격파 여부 기록(스승·린 리 결과 피해)
    ///     동료 기본 저지 뒤(결과 피해 전, threatBefore는 저지 전 위협):
    ///                                                  W117AfterAllyBasicThwart(ally, scheme, thw, threatBefore);
    ///     Game.cs ConsequentialDamage 보정 지점(W106AllyConseqReduction 옆):
    ///       amount = Math.Max(0, amount - W117AllyConseqReduction(ally, action));
    ///     // 린 리 -2 · 콜린 윙 -1 · 스승(64032) 정확히 격파 시 -2
    ///  6. VillainPhase.cs AttackPlayerCore 시작(targetedAlly가 없을 때):
    ///       Card bystander = W117BystanderFor(Active);
    ///       if (bystander != null) { targetedAlly = bystander; overkill = true; }
    ///     // 친절한 행인(64013) 강제 난입: 적이 대신 행인을 공격하고 압살을 얻는다
    ///     VillainPhase.cs 부스트 공개 지점(Wave4BOfferDefiance 옆):
    ///                                                  W117OfferDefiance(); // 반항(64015) 재판
    ///     VillainPhase.cs 히어로 방어 피해 계산 전:    defBonus += W117OfferTonfa(attacker);
    ///     // 톤파(64020): 소진 → 방어 +1 또는 보복 1(후자는 아래 훅에서 지급)
    ///     VillainPhase.cs 히어로 방어 피해 적용 뒤:    W117AfterHeroDefended(attacker, defValue, atkValue, damageTaken);
    ///     // 톤파 보복 1 지급 · 방향 전환 숙련(64018) 정확히 방어(방어=공격) 시 방어 수치만큼 피해
    ///  7. Game.cs DealDamage 피해 적용 직전(강인함 처리 전):
    ///       if (W117DavosPreventDamage(target, amount)) return 0;
    ///     // 다보스(64027) 강제 난입: 끼워진 학의 딸을 조우 덱에 섞고 피해 방지
    ///     VillainPhase.cs MinionAttack 공격력 계산:    atk += W117SteelSerpentAtkBonus(minion);
    ///     // 강철 뱀(64029) 강제 난입: 학의 딸 버리기/격파 → 다보스 공격 +3
    ///     Game.cs AddStatus 끝(W94VulnerableCheck 옆): W117VulnerableCheck(target, st);
    ///     // 취약: 친절한 행인(64013)·학의 딸(64028) 기절/혼란 시 버리기(격파 아님)
    ///  8. Encounter.cs ResolveObligation:              if (W117ResolveObligation(c)) { Ui.Refresh(); return; }
    ///     // 기 부족(64026): 대니 랜드 플레이어에게, 기 카운터 전부 이동
    ///     PlayerActions.cs BuildPaymentOptions 말미:   W117AddResourceOptions(opts, playing);
    ///     // 디펜더스(64033) 손패 자원: 디펜더 캐릭터 수만큼 [physical](최대 4)
    ///     PlayerActions.cs ApplyPayment 분기:          else if (o.Source.StartsWith("w117")) W117ResourceUsed(o);
    ///     // 기의 방향 전환(64012) 기 2개 제거
    ///     2인 대납 허용 판정: 디펜더스는 아이덴티티가 [[디펜더]]인 다른 플레이어를 위해
    ///     소비할 수 있다 — W117DefendersCanSpendFor(player) 제공(연결은 중앙).
    /// </summary>
    public sealed partial class Game
    {
        // ══════════════════════════════════════════════ 판정

        public bool W117IsIronFist(PlayerState p) =>
            p != null && p.HeroDef != null && p.HeroDef.Code == "64001a";

        public static bool W117Code(Card c, string code) =>
            c != null && c.Def != null && c.Def.Code == code;

        /// <summary>선택 반응 창 — 쓰면 true.</summary>
        public bool W117Ask(string title, string message, string code, string useLabel)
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

        /// <summary>그 플레이어의 아이덴티티가 지금 형태에서 특성을 가졌는가.</summary>
        public bool W117IdentityHasTrait(PlayerState player, string trait)
        {
            if (player == null || player.Identity == null) return false;
            using (As(player)) return HasTrait(Identity, trait);
        }

        // ══════════════════════════════════════════════ 기 카운터 · 의무(기 부족)

        /// <summary>아이덴티티에 놓인 기 카운터 수.</summary>
        public int W117Chi(PlayerState player) =>
            player != null && player.Identity != null ? player.Identity.Counters : 0;

        /// <summary>그 플레이어에게 붙은 기 부족(64026, 없으면 null).</summary>
        public Card W117Obligation(PlayerState player)
        {
            if (player == null) return null;
            return player.Play.FirstOrDefault(c => W117Code(c, "64026") && !IsTextBlanked(c));
        }

        /// <summary>
        /// 아이언 피스트에게 기 카운터를 놓는다. 기 부족이 있으면 대신 그곳에 놓고,
        /// 4개 이상이 되면 기 부족을 버린다(강제 난입).
        /// </summary>
        public void W117PlaceChi(PlayerState player, int amount, string source)
        {
            if (player == null || player.Identity == null || amount <= 0) return;
            Card obligation = W117Obligation(player);
            if (obligation != null)
            {
                obligation.Counters += amount;
                Say(source + ": 기 부족이 있어 기 카운터 " + amount + "개를 기 부족에 놓습니다. (기 부족 " +
                    obligation.Counters + "개)");
                if (obligation.Counters >= 4)
                {
                    player.Play.Remove(obligation);
                    ResetCard(obligation);
                    obligation.Zone = Zone.EncounterDiscard;
                    EncounterDiscard.Add(obligation);
                    Say("기 부족: 기 카운터가 4개 이상이 되어 이 카드를 버립니다.");
                }
            }
            else
            {
                player.Identity.Counters += amount;
                Say(source + ": 아이언 피스트에게 기 카운터 " + amount + "개를 놓습니다. (기 " +
                    player.Identity.Counters + "개)");
            }
            Ui.Refresh();
        }

        /// <summary>아이덴티티에서 기 카운터를 제거한다. 부족하면 false(아무것도 제거하지 않음).</summary>
        public bool W117RemoveChi(PlayerState player, int amount, string source)
        {
            if (player == null || player.Identity == null || amount < 0) return false;
            if (player.Identity.Counters < amount)
            {
                Say(source + ": 기 카운터가 " + amount + "개 필요합니다. (지금 " +
                    player.Identity.Counters + "개)");
                return false;
            }
            player.Identity.Counters -= amount;
            if (amount > 0)
                Say(source + ": 기 카운터 " + amount + "개를 제거합니다. (남은 기 " +
                    player.Identity.Counters + "개)");
            Ui.Refresh();
            return true;
        }

        /// <summary>기 부족(64026) — 대니 랜드 플레이어에게 가고 기 카운터를 전부 옮긴다. 처리했으면 true.</summary>
        public bool W117ResolveObligation(Card c)
        {
            if (!W117Code(c, "64026")) return false;
            PlayerState danny = Players.FirstOrDefault(p => W117IsIronFist(p) && !p.Defeated) ?? Active;
            c.Zone = Zone.Play;
            c.Owner = danny;
            if (!danny.Play.Contains(c)) danny.Play.Add(c);
            int moved = danny.Identity != null ? danny.Identity.Counters : 0;
            if (danny.Identity != null) danny.Identity.Counters = 0;
            c.Counters += moved;
            Say("기 부족: 대니 랜드 플레이어에게 갑니다. 아이덴티티의 기 카운터 " + moved +
                "개를 이 카드로 옮깁니다. (기 부족 " + c.Counters + "개)");
            // 버리기 조건은 강제 난입(기 카운터를 놓을 때) 문장 안에 있다 —
            // 공개될 때 옮긴 카운터만으로는 버려지지 않는다.
            Ui.Refresh();
            return true;
        }

        // ══════════════════════════════════════════════ 카드 플레이 뒤 반응

        /// <summary>
        /// 카드 플레이 뒤 반응 — 무술의 달인(기 카운터), 피 흘릴 시간은 없다(64019, 치료),
        /// 천 번 베여 죽기(64030, 공격). 플레이한 본인이 조종하는 복사본만 발동한다.
        /// </summary>
        public void W117AfterCardPlayed(Card card, PlayerState controller)
        {
            if (GameEnded || card == null || card.Def == null || controller == null || controller.Defeated)
                return;
            using (As(controller))
            {
                // 무술의 달인 — 히어로 형태에서 카드를 플레이한 뒤 기 카운터 1개.
                if (W117IsIronFist(controller) && controller.Form == Form.Hero &&
                    W117Ask("무술의 달인",
                        Josa.Eul(card.Name) + " 플레이했습니다. 아이언 피스트에게 기 카운터 1개를 놓을까요?",
                        "64001a", "기 카운터를 놓는다"))
                    W117PlaceChi(controller, 1, "무술의 달인");

                foreach (Card copy in controller.Play
                             .Where(c => W117Code(c, "64019") && !IsTextBlanked(c)).ToList())
                {
                    if (GameEnded) return;
                    if (controller.Identity == null || controller.Identity.Damage <= 0) break;
                    if (!W117Ask("피 흘릴 시간은 없다",
                            Josa.Eul(card.Name) + " 플레이했습니다. 아이덴티티의 피해 1점을 치료할까요?",
                            "64019", "치료한다"))
                        continue;
                    Heal(controller.Identity, 1);
                }

                foreach (Card copy in controller.Play
                             .Where(c => W117Code(c, "64030") && !IsTextBlanked(c)).ToList())
                {
                    if (GameEnded || Enemies.Count() == 0) return;
                    // 원문은 Hero Response가 아니라 Response (attack)라 일상 형태에서도 발동한다.
                    if (!W117Ask("천 번 베여 죽기",
                            Josa.Eul(card.Name) + " 플레이했습니다. 적 하나에게 피해 1점을 줄까요? (공격)",
                            "64030", "피해를 준다"))
                        continue;
                    // 기절 상태의 공격 능력은 기절 카드 제거로 대체된다(RRG Status Cards).
                    if (controller.Identity != null && controller.Identity.Stunned)
                    {
                        controller.Identity.Status &= ~Status.Stunned;
                        Say("천 번 베여 죽기: 기절 상태라 공격 대신 기절만 제거합니다.");
                        continue;
                    }
                    Card target = PickEnemy("천 번 베여 죽기 — 피해 1점");
                    if (target != null)
                        StrikeAndRetaliate(controller.Identity, target, 1, "천 번 베여 죽기", false);
                }
            }
            Ui.Refresh();
        }

        /// <summary>
        /// 강제 반응 — 플레이어 단계가 끝난 뒤 기 카운터 4개만 남기고
        /// 제거한 카운터 1개마다 피해 1점을 치료한다(히어로 형태만).
        /// </summary>
        public void W117EndOfPlayerPhase()
        {
            if (GameEnded) return;
            foreach (PlayerState player in PlayersInPlayerOrder().Where(p => p != null && !p.Defeated).ToList())
            {
                if (!W117IsIronFist(player) || player.Form != Form.Hero || player.Identity == null)
                    continue;
                int chi = player.Identity.Counters;
                if (chi <= 4) continue;
                int removed = chi - 4;
                player.Identity.Counters = 4;
                Say("무술의 달인: 플레이어 단계가 끝나 기 카운터 " + removed +
                    "개를 제거하고 피해 " + removed + "점을 치료합니다. (남은 기 4개)");
                Heal(player.Identity, removed);
            }
            Ui.Refresh();
        }

        // ══════════════════════════════════════════════ 임시 · 단계 정리

        /// <summary>
        /// 라운드 종료 — 플레이어의 임시 카드를 버린다.
        /// 대니 랜드(일상 형태)가 조종하는 [[테크닉]] 카드는 임시를 잃어 남는다.
        /// </summary>
        public void W117DiscardTemporary()
        {
            if (GameEnded) return;
            foreach (PlayerState player in PlayersInPlayerOrder().Where(p => p != null && !p.Defeated).ToList())
            {
                foreach (Card c in player.Play
                             .Where(x => x != null && x.Def != null && x.Def.Temporary).ToList())
                {
                    if (W117IsIronFist(player) && player.Form == Form.AlterEgo &&
                        HasTrait(c, "Technique"))
                    {
                        Say("대니 랜드: " + Josa.Eun(c.Name) + " [[테크닉]]이라 임시를 잃어 남습니다.");
                        continue;
                    }
                    using (As(player)) DiscardFromPlay(c, "임시");
                    Say("임시: " + Josa.Eul(c.Name) + " 버립니다.");
                }
            }
            Ui.Refresh();
        }

        /// <summary>단계 종료 — 공격 추적과 결과 피해 플래그를 비운다.</summary>
        public void W117EndOfPhase()
        {
            W117AttackedByHero.Clear();
            W117AttackedByMartialArtist.Clear();
            W117AllyAttackInfo.Clear();
            W117TonfaRetaliatePending = null;
        }

        // ══════════════════════════════════════════════ 할인 · 수치 보정

        /// <summary>ComputeCost 보정 — 할인 키워드(특성 조건). 음수면 할인.</summary>
        public int W117CostDelta(CardDef def)
        {
            if (def == null || Identity == null) return 0;
            switch (def.Code)
            {
                case "64019":
                case "64030":
                    return HasTrait(Identity, "Martial Artist") || HasTrait(Identity, "Soldier") ? -1 : 0;
                case "64023":
                    return HasTrait(Identity, "Martial Artist") ? -1 : 0;
                case "64032":
                    return HasTrait(Identity, "Martial Artist") ? -2 : 0;
                default:
                    return 0;
            }
        }

        /// <summary>손패 크기 보정 — 친절한 행인(64013) 1명마다 +1.</summary>
        public int W117HandBonus(PlayerState player)
        {
            // 원문 "Your hero gets +1 hand size" — 히어로 형태에서만이다(일상 형태 제외).
            if (player == null || player.Form != Form.Hero) return 0;
            return player.Play.Count(c => W117Code(c, "64013") && !IsTextBlanked(c));
        }

        /// <summary>
        /// 방어 보정 — 루크 케이지(64022): 히어로가 루크 케이지와 특성을 공유하면 방어 +1.
        /// 특성 비교는 히어로 면 인쇄 특성과 부여 특성을 본다.
        /// </summary>
        public int W117HeroDefBonus(PlayerState player)
        {
            if (player == null || player.HeroDef == null) return 0;
            Card luke = player.Play.FirstOrDefault(c => W117Code(c, "64022") && !IsTextBlanked(c));
            if (luke == null) return 0;
            foreach (string raw in (luke.Def.Traits ?? "").Split('.'))
            {
                string trait = raw.Trim();
                if (trait.Length == 0) continue;
                // 부여 특성·장착물로 얻은 특성까지 포함해 현재 형태 기준으로 본다.
                if (W117IdentityHasTrait(player, trait)) return 1;
            }
            return 0;
        }

        /// <summary>보복 보정 — 용을 구현하다(64009)에 놓인 기 카운터만큼(히어로 형태만).</summary>
        public int W117HeroRetaliateBonus(PlayerState player)
        {
            if (player == null || player.Form != Form.Hero) return 0;
            return player.Play
                .Where(c => W117Code(c, "64009") && !IsTextBlanked(c))
                .Sum(c => Math.Max(0, c.Counters));
        }

        // ══════════════════════════════════════════════ 아이덴티티 행동 (명상)

        /// <summary>히어로 면 클릭 안내 — 기 카운터 현황.</summary>
        public bool W117HeroSpecial()
        {
            if (!W117IsIronFist(Active)) return false;
            Say("무술의 달인: 카드를 플레이할 때마다 기 카운터 1개를 놓을 수 있습니다. (지금 기 " +
                W117Chi(Active) + "개)");
            Ui.Refresh();
            return true;
        }

        /// <summary>명상 사용 페이즈 스탬프(플레이어별).</summary>
        public readonly Dictionary<PlayerState, int> W117MeditationStamp =
            new Dictionary<PlayerState, int>();

        /// <summary>구간65 E6 — 명상을 이번 페이즈에 이미 썼는가(PC·모바일 버튼 표시용).</summary>
        public bool W117MeditationUsed(PlayerState p)
        {
            int stamp;
            return p != null && W117MeditationStamp.TryGetValue(p, out stamp) &&
                   stamp == W71PhaseStamp;
        }

        /// <summary>
        /// 명상 — 일상 행동(페이즈당 1회): 덱과 버린 더미에서 [[테크닉]] 카드를 찾아
        /// 플레이 영역에 놓는다. 처리했으면 true.
        /// </summary>
        public bool W117AlterEgoSpecial()
        {
            if (!W117IsIronFist(Active)) return false;
            if (Form != Form.AlterEgo)
            {
                Say("명상: 일상 형태에서만 사용할 수 있습니다.");
                Ui.Sound(SoundKind.Deny);
                return true;
            }
            int stamp;
            if (W117MeditationStamp.TryGetValue(Active, out stamp) && stamp == W71PhaseStamp)
            {
                Say("명상: 페이즈당 1회만 사용할 수 있습니다.");
                Ui.Sound(SoundKind.Deny);
                return true;
            }
            var cands = Deck.Concat(Discard)
                .Where(c => c != null && c.Def != null && HasTrait(c, "Technique"))
                .ToList();
            if (cands.Count == 0)
            {
                Say("명상: 덱과 버린 더미에 [[테크닉]] 카드가 없습니다.");
                Shuffle(Deck);
                Ui.Sound(SoundKind.Deny);
                return true;
            }
            Card pick = cands.Count == 1 ? cands[0]
                : PickCharacter("명상 — 플레이 영역에 놓을 [[테크닉]] 카드", cands);
            if (pick == null) return true;
            W117MeditationStamp[Active] = W71PhaseStamp;
            Deck.Remove(pick);
            Discard.Remove(pick);
            Shuffle(Deck);
            ResetCard(pick);
            Say("명상: " + Josa.Eul(pick.Name) + " 찾아 플레이 영역에 놓습니다.");
            W71PutCardIntoPlay(pick, "명상");
            Ui.Refresh();
            return true;
        }

        // ══════════════════════════════════════════════ 공격 추적 · 집중 · 결과 피해

        /// <summary>이번 단계에 히어로에게 공격받은 적.</summary>
        public readonly HashSet<Card> W117AttackedByHero = new HashSet<Card>();

        /// <summary>이번 단계에 [[무술가]] 캐릭터에게 공격받은 적 → 공격자 목록.</summary>
        public readonly Dictionary<Card, HashSet<Card>> W117AttackedByMartialArtist =
            new Dictionary<Card, HashSet<Card>>();

        /// <summary>동료 기본 능력 직후 기록 — 결과 피해 보정 판정용.</summary>
        public sealed class W117AllyInfo
        {
            public Card Target;
            public bool Defeated;
            public bool ExactDefeat;
        }

        public readonly Dictionary<Card, W117AllyInfo> W117AllyAttackInfo =
            new Dictionary<Card, W117AllyInfo>();

        /// <summary>공격 기록 — StrikeAndRetaliate 시작에서 부른다.</summary>
        public void W117NoteAttack(Card attacker, Card target)
        {
            if (attacker == null || target == null || attacker.Def == null) return;
            PlayerState owner = ControllerOf(attacker) ?? attacker.Owner;
            bool isIdentity = owner != null && attacker == owner.Identity;
            if (isIdentity && owner.Form == Form.Hero) W117AttackedByHero.Add(target);
            bool martialArtist = isIdentity
                ? W117IdentityHasTrait(owner, "Martial Artist")
                : HasTrait(attacker, "Martial Artist") ||
                  (attacker.GrantedTraits != null && attacker.GrantedTraits.Contains("Martial Artist"));
            if (!martialArtist) return;
            HashSet<Card> attackers;
            if (!W117AttackedByMartialArtist.TryGetValue(target, out attackers))
            {
                attackers = new HashSet<Card>();
                W117AttackedByMartialArtist[target] = attackers;
            }
            attackers.Add(attacker);
        }

        /// <summary>
        /// 아이언 피스트 집중(64008) 히어로 난입 — 당신이 공격할 때 기 1개 제거 →
        /// 피해 +1(기본 공격 +2). 더할 피해량을 돌려준다.
        /// </summary>
        // Wave 11 중앙 검수 — 다중 대상 공격 이벤트에서는 기를 한 번만 내고
        // 같은 보너스를 각 대상에게 적용한다.
        private Card _w117ChannelEvent;
        private int _w117ChannelEventBonus;

        public int W117ChannelBonus(Card attacker, Card target, bool isBasic)
        {
            if (GameEnded || attacker == null || target == null) return 0;
            if (!isBasic && ResolvingEventCard != null && ResolvingEventCard == _w117ChannelEvent)
                return _w117ChannelEventBonus;
            PlayerState owner = ControllerOf(attacker) ?? attacker.Owner ?? Active;
            if (owner == null || attacker != owner.Identity || !W117IsIronFist(owner) ||
                owner.Form != Form.Hero)
                return 0;
            int copies = owner.Play.Count(c => W117Code(c, "64008") && !IsTextBlanked(c));
            if (copies == 0 || W117Chi(owner) < 1) return 0;
            int perCopy = isBasic ? 2 : 1;
            int total = 0;
            using (As(owner))
            {
                // 사본마다 별도 난입이라 각각 기 카운터를 내고 발동할 수 있다.
                for (int i = 0; i < copies && W117Chi(owner) >= 1; i++)
                {
                    if (!W117Ask("아이언 피스트 집중",
                            Josa.Eul(target.Name) + " 공격합니다. 기 카운터 1개를 제거해 피해 +" + Josa.Eul(perCopy) + " 줄까요? (기 " + W117Chi(owner) + "개)",
                            "64008", "기 카운터를 제거한다"))
                        continue;
                    if (!W117RemoveChi(owner, 1, "아이언 피스트 집중")) break;
                    total += perCopy;
                    Say("아이언 피스트 집중: 이번 공격의 피해가 " + perCopy + "점 늘어납니다.");
                }
                if (!isBasic && ResolvingEventCard != null)
                {
                    _w117ChannelEvent = ResolvingEventCard;
                    _w117ChannelEventBonus = total;
                }
                return total;
            }
        }

        /// <summary>
        /// 동료 기본 공격 뒤 — 린 리(64014) 기절 반응과 격파/정확히 격파 기록.
        /// atkAttempted는 공격으로 주려 한 피해, hpBefore는 공격 전 남은 체력.
        /// </summary>
        public void W117AfterAllyBasicAttack(Card ally, Card target, int atkAttempted, int hpBefore)
        {
            if (ally == null || target == null) return;
            bool defeated = !Enemies.Contains(target);
            W117AllyAttackInfo[ally] = new W117AllyInfo
            {
                Target = target,
                Defeated = defeated,
                ExactDefeat = defeated && hpBefore > 0 && atkAttempted == hpBefore
            };
            if (GameEnded || !W117Code(ally, "64014") || IsTextBlanked(ally)) return;
            if (defeated || !Enemies.Contains(target)) return;
            if (!W117AttackedByHero.Contains(target)) return;
            PlayerState owner = ControllerOf(ally) ?? ally.Owner ?? Active;
            using (As(owner))
            {
                if (!W117Ask("아이언 피스트 (린 리)",
                        Josa.Eun(target.Name) + " 이번 단계에 히어로에게 공격받았습니다. 기절 상태로 만들까요?",
                        "64014", "기절시킨다"))
                    return;
                Say("아이언 피스트 (린 리): " + Josa.Eul(target.Name) + " 기절 상태로 만듭니다.");
                AddStatus(target, Status.Stunned, "기절");
            }
            Ui.Refresh();
        }

        /// <summary>
        /// 동료 기본 저지 뒤 — 부가 음모 정확히 격파 기록(스승 판정).
        /// thwAttempted는 제거하려 한 위협, threatBefore는 저지 전 위협.
        /// </summary>
        public void W117AfterAllyBasicThwart(Card ally, Card scheme, int thwAttempted, int threatBefore)
        {
            if (ally == null || scheme == null) return;
            // 구간65 E5 — 플레이어 부가 음모도 부가 음모다(RRG Side Scheme).
            bool defeated = scheme.Def != null &&
                            (scheme.Def.Kind == CardType.SideScheme ||
                             scheme.Def.Kind == CardType.PlayerSideScheme) &&
                            !SideSchemes.Contains(scheme);
            W117AllyAttackInfo[ally] = new W117AllyInfo
            {
                Target = scheme,
                Defeated = defeated,
                ExactDefeat = defeated && threatBefore > 0 && thwAttempted == threatBefore
            };
        }

        /// <summary>
        /// 결과 피해 감소량 — 린 리(64014) 격파 시 -2, 콜린 윙(64021) 다른 무술가가
        /// 공격한 적 공격 시 -1, 스승(64032) 무술가 동료가 정확히 격파 시 -2.
        /// </summary>
        public int W117AllyConseqReduction(Card ally, string action)
        {
            if (ally == null || ally.Def == null) return 0;
            W117AllyInfo info;
            if (!W117AllyAttackInfo.TryGetValue(ally, out info) || info == null) return 0;
            W117AllyAttackInfo.Remove(ally);
            if (IsTextBlanked(ally)) return 0;
            int reduction = 0;
            bool isAttack = action != null && action.Contains("공격");
            if (isAttack && W117Code(ally, "64014") && info.Defeated &&
                info.Target != null && W117AttackedByHero.Contains(info.Target))
            {
                reduction += 2;
                Say("아이언 피스트 (린 리): 적을 격파해 결과 피해가 2점 줄어듭니다.");
            }
            if (isAttack && W117Code(ally, "64021") && info.Target != null)
            {
                HashSet<Card> attackers;
                if (W117AttackedByMartialArtist.TryGetValue(info.Target, out attackers) &&
                    attackers.Any(a => a != ally))
                {
                    reduction += 1;
                    Say("콜린 윙: 다른 [[무술가]]가 공격한 적이라 결과 피해가 1점 줄어듭니다.");
                }
            }
            PlayerState owner = ControllerOf(ally) ?? ally.Owner;
            if (info.ExactDefeat && owner != null &&
                W117CharacterHasTrait(ally, "Martial Artist") &&
                owner.Play.Any(c => W117Code(c, "64032") && !IsTextBlanked(c)))
            {
                reduction += 2;
                Say("스승: " + Josa.Iga(ally.Name) + " 정확히 격파해 결과 피해가 2점 줄어듭니다.");
            }
            return reduction;
        }

        // ══════════════════════════════════════════════ 방어 (행인 · 반항 · 톤파 · 방향 전환 숙련)

        /// <summary>친절한 행인(64013) — 그 플레이어가 조종하면 그 카드를 돌려준다.</summary>
        public Card W117BystanderFor(PlayerState player)
        {
            if (player == null) return null;
            return player.Play.FirstOrDefault(c => W117Code(c, "64013") && !IsTextBlanked(c));
        }

        /// <summary>반항(64015) — 부스트 카드가 앞면이 되려 할 때 대신 버린다(26018 재판).</summary>
        public void W117OfferDefiance()
        {
            // 원문은 "당신을 공격하는 적의 부스트 카드"라 암약 활성화 부스트에는 쓸 수 없다.
            if (GameEnded || Form != Form.Hero || LastBoostKind != BoostKind.Attack) return;
            foreach (Card b in BoostCards.ToList())
            {
                if (GameEnded || !BoostCards.Contains(b)) continue;
                Card def = Hand.FirstOrDefault(c => W117Code(c, "64015"));
                if (def == null || !CanAfford(ComputeCost(def.Def))) return;
                var p = new ChoicePrompt
                {
                    Title = "반항",
                    // 뒷면 부스트 카드의 정체는 공개 전이라 이름을 보여주지 않는다.
                    Message = "부스트 카드가 앞면으로 공개되려 합니다. 반항을 내어 대신 버릴까요?",
                    PreviewCode = "64015",
                    CancelLabel = "넘어간다"
                };
                p.Add("버린다 — 부스트 카드를 버림");
                if (Choose(p) != 0) continue;
                int cost = ComputeCost(def.Def);
                if (cost > 0)
                {
                    var req = new PaymentRequest
                    {
                        Title = "반항", CardKo = def.Def.Ko,
                        Message = "비용 " + Josa.Eul(cost) + " 지불하세요.",
                        Card = def.Def, PlayingCard = def, Cost = cost
                    };
                    req.Options.AddRange(BuildPaymentOptions(def));
                    PaymentResult pay = Ui.Pay(req);
                    if (pay == null || pay.Cancelled) continue;
                    ApplyPayment(pay, cost, def);
                }
                else ConsumeOneShotDiscounts(def);
                DiscardFromHand(def, "반항");
                BoostCards.Remove(b);
                Say("반항: 부스트 카드를 대신 버립니다.");
                // 결정5 — (방어) 라벨: 쓴 플레이어가 방어한 것으로 기록한다.
                // 부스트 공개는 지연 공개면 공격 안, 아니면 공격 전이다.
                MarkDefenseLabelDefended(Active, BoostActivatingEnemy ?? Villain,
                    DefenseLabelTiming.CurrentOrUpcomingAttack);
                ToEncounterDiscard(b);
                // 반항도 플레이한 카드다 — 무술의 달인·피 흘릴 시간은 없다·천 번 베여 죽기 반응과
                // [[방어]] 카드 플레이 뒤 반응(물처럼 흐르듯)이 격발된다.
                V38AfterDefenseCardPlayed(def);
                W117AfterCardPlayed(def, Active);
                Ui.Refresh();
            }
        }

        /// <summary>톤파(64020) 보복 선택 대기 — 공격자.</summary>
        public Card W117TonfaRetaliatePending;

        /// <summary>구간65 E3 — 톤파 2장을 모두 보복으로 골랐을 때의 보복 수치.</summary>
        public int W117TonfaRetaliateAmount;

        /// <summary>
        /// 톤파(64020) 히어로 난입 — 피해 계산 때 소진해 방어 +1 또는 보복 1.
        /// 더할 방어 수치를 돌려준다(보복 선택 시 0, 지급은 W117AfterHeroDefended).
        /// </summary>
        public int W117OfferTonfa(Card attacker)
        {
            if (GameEnded || attacker == null || Form != Form.Hero) return 0;
            int defBonus = 0;
            // 구간65 E3 — 톤파는 사본마다 별개의 난입이라, 제한 2장까지
            // 한 공격에 두 장 모두 사용할 수 있다. 한 장을 거절하면
            // 나머지 사본도 같은 선택으로 보고 제시를 멈춘다.
            while (!GameEnded)
            {
                Card tonfa = Play.FirstOrDefault(c => W117Code(c, "64020") &&
                                                      !c.Exhausted && !IsTextBlanked(c));
                if (tonfa == null) break;
                var prompt = new ChoicePrompt
                {
                    Title = "톤파",
                    Message = attacker.Name + "의 공격 피해를 계산합니다. 톤파를 소진해 다음 중 하나를 선택하세요.",
                    PreviewCode = "64020",
                    CancelLabel = "넘어간다"
                };
                prompt.Add("이번 공격에 방어 +1", "def");
                prompt.Add("이번 공격에 보복 1", "retaliate");
                int pick = Choose(prompt);
                if (pick < 0 || pick >= prompt.Options.Count) break;
                tonfa.Exhausted = true;
                if ((string)prompt.Options[pick].Tag == "def")
                {
                    Say("톤파: 소진해 이번 공격에 방어 +1을 얻습니다.");
                    defBonus += 1;
                }
                else
                {
                    W117TonfaRetaliatePending = attacker;
                    W117TonfaRetaliateAmount += 1;
                    Say("톤파: 소진해 이번 공격에 보복 1을 얻습니다.");
                }
            }
            return defBonus;
        }

        /// <summary>
        /// 히어로 방어 뒤 — 톤파 보복 1 지급, 방향 전환 숙련(64018) 정확히 방어
        /// (수정한 방어 수치 = 수정한 공격 수치) 시 방어 수치만큼 공격자에게 피해.
        /// </summary>
        public void W117AfterHeroDefended(Card attacker, int defValue, int atkValue, int damageTaken)
        {
            if (GameEnded || attacker == null) return;
            if (W117TonfaRetaliatePending == attacker)
            {
                W117TonfaRetaliatePending = null;
                int retaliate = Math.Max(1, W117TonfaRetaliateAmount);
                W117TonfaRetaliateAmount = 0;
                if (Enemies.Contains(attacker))
                {
                    Say("톤파: 보복 " + retaliate + "로 " + attacker.Name + "에게 피해 " + retaliate + "점을 줍니다.");
                    DealDamage(attacker, retaliate, false, "톤파");
                }
            }
            if (GameEnded || defValue < 0 || atkValue < 0 || defValue != atkValue || defValue <= 0)
                return;
            if (!Enemies.Contains(attacker)) return;
            foreach (Card copy in Play.Where(c => W117Code(c, "64018") && !IsTextBlanked(c)).ToList())
            {
                if (GameEnded || !Enemies.Contains(attacker)) return;
                if (!W117Ask("방향 전환 숙련",
                        "공격을 정확히 방어했습니다(방어 " + defValue + " = 공격 " + atkValue + "). " +
                        attacker.Name + "에게 피해 " + defValue + "점을 줄까요?",
                        "64018", "피해를 준다"))
                    continue;
                Say("방향 전환 숙련: " + attacker.Name + "에게 피해 " + defValue + "점을 줍니다.");
                DealDamage(attacker, defValue, false, "방향 전환 숙련");
            }
            Ui.Refresh();
        }

        // ══════════════════════════════════════════════ 취약

        /// <summary>
        /// 취약 — 기절/혼란 상태가 되면 버린다(격파가 아니므로 격파 반응 없음).
        /// 친절한 행인(64013, 동료)·학의 딸(64028, 하수인).
        /// </summary>
        public void W117VulnerableCheck(Card target, Status st)
        {
            if (target == null || target.Def == null || GameEnded) return;
            if (st != Status.Stunned && st != Status.Confused) return;
            if (!W117Code(target, "64013") && !W117Code(target, "64028")) return;
            if (IsTextBlanked(target)) return;
            string statusKo = st == Status.Stunned ? "기절" : "혼란";
            if (W117Code(target, "64028"))
            {
                if (!Minions.Contains(target)) return;
                if (W65PsionicShieldSave(target)) { Ui.Refresh(); return; }   // 항목10
                Minions.Remove(target);
                Say(target.Name + ": 취약 — " + statusKo + " 상태가 되어 버려집니다.");
                foreach (Card a in target.Attachments.ToList())
                {
                    target.Attachments.Remove(a);
                    a.Host = null;
                    if (a.Def != null && a.Def.Faction != Faction.Encounter)
                    {
                        PlayerState aOwner = a.Owner ?? Active;
                        ResetCard(a);
                        a.Zone = Zone.Discard;
                        aOwner.Discard.Add(a);
                    }
                    else ToEncounterDiscard(a);
                }
                ResetCard(target);
                ToEncounterDiscard(target);
            }
            else
            {
                PlayerState owner = ControllerOf(target) ?? target.Owner;
                if (owner == null || !owner.Play.Contains(target)) return;
                Say(target.Name + ": 취약 — " + statusKo + " 상태가 되어 버려집니다.");
                using (As(owner)) DiscardFromPlay(target, "취약");
            }
            Ui.Refresh();
        }

        // ══════════════════════════════════════════════ 네메시스 (다보스 · 학의 딸 · 강철 뱀)

        /// <summary>플레이 영역의 다보스(없으면 null).</summary>
        public Card W117Davos() => Minions.FirstOrDefault(m => W117Code(m, "64027"));

        /// <summary>다보스 아래에 끼워진 학의 딸 목록.</summary>
        public List<Card> W117TuckedCraneDaughters(Card davos)
        {
            if (davos == null) return new List<Card>();
            return davos.Attachments.Where(c => W117Code(c, "64028")).ToList();
        }

        /// <summary>다보스 공개될 때 — 학의 딸 3장을 찾아 아래에 끼운다.</summary>
        public void W117OnDavosEnter(Card davos)
        {
            if (!W117Code(davos, "64027") || IsTextBlanked(davos)) return;
            int need = 3 - W117TuckedCraneDaughters(davos).Count;
            if (need <= 0) return;
            var found = new List<Card>();
            foreach (List<Card> zone in new[] { EncounterDeck, EncounterDiscard, SetAside })
            {
                foreach (Card c in zone.Where(x => W117Code(x, "64028")).ToList())
                {
                    if (found.Count >= need) break;
                    zone.Remove(c);
                    found.Add(c);
                }
                if (found.Count >= need) break;
            }
            foreach (Card crane in found)
            {
                ResetCard(crane);
                crane.Zone = Zone.Play;
                crane.Host = davos;
                if (!davos.Attachments.Contains(crane)) davos.Attachments.Add(crane);
            }
            if (found.Count > 0)
            {
                Shuffle(EncounterDeck);
                Say("다보스: 학의 딸 " + found.Count + "장을 찾아 아래에 끼웁니다. (끼워진 학의 딸 " +
                    W117TuckedCraneDaughters(davos).Count + "장)");
            }
            else Say("다보스: 찾을 수 있는 학의 딸이 없습니다.");
            Ui.Refresh();
        }

        /// <summary>
        /// 다보스 강제 난입 — 피해를 받으려 할 때 끼워진 학의 딸 1장을 조우 덱에
        /// 섞어 넣고 그 피해를 방지한다. 방지했으면 true.
        /// </summary>
        public bool W117DavosPreventDamage(Card target, int amount)
        {
            if (GameEnded || amount <= 0 || !W117Code(target, "64027") || IsTextBlanked(target))
                return false;
            // 상태 카드(강인함)가 격발 능력보다 먼저 피해를 막는다(RRG FAQ) — 강인함이 있으면
            // 학의 딸을 소비하지 않고 강인함 처리로 넘긴다(관통으로 벗겨진 뒤에는 여기로 온다).
            if (target.Tough) return false;
            if (!Minions.Contains(target)) return false;
            var tucked = W117TuckedCraneDaughters(target);
            if (tucked.Count == 0) return false;
            Card crane = tucked[0];
            target.Attachments.Remove(crane);
            crane.Host = null;
            ResetCard(crane);
            crane.Zone = Zone.EncounterDeck;
            EncounterDeck.Add(crane);
            Shuffle(EncounterDeck);
            Say("다보스: 피해 " + amount + "점을 받는 대신 끼워진 학의 딸 1장을 조우 덱에 섞어 넣습니다. " +
                "(남은 학의 딸 " + W117TuckedCraneDaughters(target).Count + "장)");
            Ui.Refresh();
            return true;
        }

        /// <summary>
        /// 강철 뱀(64029) 강제 난입 — 다보스가 공격할 때 끼워진 학의 딸을 버리거나
        /// 플레이 영역의 학의 딸을 격파해 공격 +3. 더할 공격 수치를 돌려준다.
        /// </summary>
        /// <summary>구간65 P4 — 이번 공격에 적용 중인 강철 뱀 +3(표시 공격력용).</summary>
        public Card W117SteelSerpentBonusTarget;
        public int W117SteelSerpentBonusValue;

        public int W117SteelSerpentAtkBonus(Card minion)
        {
            if (GameEnded || !W117Code(minion, "64027")) return 0;
            if (!SideSchemes.Any(s => W117Code(s, "64029") && !IsTextBlanked(s))) return 0;
            var tucked = W117TuckedCraneDaughters(minion);
            var inPlay = Minions.Where(m => W117Code(m, "64028")).ToList();
            if (tucked.Count == 0 && inPlay.Count == 0)
            {
                Say("강철 뱀: 버리거나 격파할 학의 딸이 없어 다보스의 공격이 늘지 않습니다.");
                return 0;
            }
            string mode;
            if (tucked.Count > 0 && inPlay.Count > 0)
            {
                var prompt = new ChoicePrompt
                {
                    Title = "강철 뱀",
                    Message = "다보스가 공격합니다. 학의 딸을 어떻게 내어 공격 +3을 얻을까요? (강제 난입)",
                    PreviewCode = "64029",
                    Cancelable = false
                };
                prompt.Add("끼워진 학의 딸 1장을 버린다", "tucked");
                prompt.Add("플레이 영역의 학의 딸 1명을 격파한다", "inplay");
                int pick = Choose(prompt);
                mode = pick >= 0 && pick < prompt.Options.Count
                    ? (string)prompt.Options[pick].Tag : "tucked";
            }
            else mode = tucked.Count > 0 ? "tucked" : "inplay";

            if (mode == "tucked")
            {
                Card crane = tucked[0];
                minion.Attachments.Remove(crane);
                crane.Host = null;
                ResetCard(crane);
                ToEncounterDiscard(crane);
                Say("강철 뱀: 끼워진 학의 딸 1장을 버려 다보스가 이번 공격에 공격 +3을 얻습니다.");
            }
            else
            {
                Card crane = inPlay.Count == 1 ? inPlay[0]
                    : PickCharacter("강철 뱀 — 격파할 학의 딸", inPlay, true);
                if (crane == null) return 0;
                Say("강철 뱀: 학의 딸을 격파해 다보스가 이번 공격에 공격 +3을 얻습니다.");
                // 큰 변경(2026-12-25) — 부가 음모 강제 난입의 격파라 조우 효과다.
                // 전에는 범위 없이 격파해 격파자가 활성 플레이어로 추정됐다
                // (영웅의 전당·심문실 등 "당신이 격파한 뒤" 반응 오발동).
                using (AsEncounterEffect()) DefeatMinion(crane);
            }
            Ui.Refresh();
            W117SteelSerpentBonusTarget = minion;
            W117SteelSerpentBonusValue = 3;
            return 3;
        }

        /// <summary>학의 딸 격파될 때 — 조우 버린 더미에서 조우 덱에 섞어 넣는다.</summary>
        public void W117OnCraneDefeated(Card crane)
        {
            if (!W117Code(crane, "64028")) return;
            if (EncounterDiscard.Remove(crane))
            {
                ResetCard(crane);
                crane.Zone = Zone.EncounterDeck;
                EncounterDeck.Add(crane);
                Shuffle(EncounterDeck);
                Say("학의 딸: 격파되어 조우 덱에 섞여 들어갑니다.");
            }
            Ui.Refresh();
        }

        /// <summary>학의 딸 ★부스트 — 이번 활성화 뒤 다보스 아래에 끼운다.</summary>
        public void W117BoostCrane(Card boost)
        {
            if (!W117Code(boost, "64028") || GameEnded) return;
            Card davos = W117Davos();
            if (davos == null)
            {
                Say("학의 딸: 다보스가 플레이 영역에 없어 부스트 효과가 없습니다.");
                return;
            }
            BoostCards.Remove(boost);
            EncounterDiscard.Remove(boost);
            ResetCard(boost);
            boost.Zone = Zone.Play;
            boost.Host = davos;
            if (!davos.Attachments.Contains(boost)) davos.Attachments.Add(boost);
            Say("학의 딸: 부스트로 다보스 아래에 끼워집니다. (끼워진 학의 딸 " +
                W117TuckedCraneDaughters(davos).Count + "장)");
            Ui.Refresh();
        }

        // ══════════════════════════════════════════════ 자원 (기의 방향 전환 · 디펜더스)

        /// <summary>그 플레이어가 조종하는 [[디펜더]] 캐릭터 수(아이덴티티 포함).</summary>
        public int W117DefenderCount(PlayerState player)
        {
            if (player == null) return 0;
            int n = W117IdentityHasTrait(player, "Defender") ? 1 : 0;
            n += player.Play.Count(c => c != null && c.Def != null &&
                                        c.Def.Kind == CardType.Ally && HasTrait(c, "Defender"));
            return n;
        }

        /// <summary>디펜더스(64033)가 생성하는 [physical] 자원 수(최대 4).</summary>
        public int W117DefendersValue(PlayerState player) =>
            Math.Min(4, W117DefenderCount(player));

        /// <summary>디펜더스를 그 플레이어를 위해 소비할 수 있는가(아이덴티티 [[디펜더]]).</summary>
        public bool W117DefendersCanSpendFor(PlayerState player) =>
            player != null && (player == Active || W117IdentityHasTrait(player, "Defender"));

        /// <summary>디펜더스(64033) 손패 자원 선택지를 결제 후보에 얹는다.</summary>
        public void W117AddResourceOptions(List<ResourceOption> opts, Card playing)
        {
            if (opts == null) return;
            int value = W117DefendersValue(Active);
            if (value <= 0) return;
            foreach (Card c in Hand.Where(c => W117Code(c, "64033")).ToList())
            {
                if (playing != null && ReferenceEquals(c, playing)) continue;
                opts.Add(new ResourceOption
                {
                    Id = "hand:" + c.Uid + ":defenders",
                    Label = "디펜더스 (" + CardText.IconsKo("physical", value) + ")",
                    Type = "physical",
                    Value = value,
                    Card = c,
                    Source = "hand"
                });
            }
        }

        /// <summary>기의 방향 전환(64012) 히어로 자원 — 기 2개 제거 → [wild][wild].</summary>
        public bool W117AddResourceOption(Card card, Card playing, List<ResourceOption> opts)
        {
            if (!W117Code(card, "64012") || IsTextBlanked(card)) return false;
            if (Form != Form.Hero || W117Chi(Active) < 2) return false;
            PlayerState controller = ControllerOf(card) ?? card.Owner ?? Active;
            if (controller != Active) return false;
            opts.Add(new ResourceOption
            {
                Id = "w117redirect:" + card.Uid,
                Label = "기의 방향 전환 (기 2개 제거 → 만능 2)",
                Type = "wild",
                Value = 2,
                Card = card,
                Source = "w117redirect"
            });
            return true;
        }

        /// <summary>결제에 쓴 W117 자원 선택지의 비용을 실제로 낸다(ApplyPayment 훅).</summary>
        public void W117ResourceUsed(ResourceOption o)
        {
            if (o == null || o.Card == null) return;
            if (o.Source == "w117redirect")
            {
                PlayerState controller = ControllerOf(o.Card) ?? o.Card.Owner ?? Active;
                W117RemoveChi(controller, 2, "기의 방향 전환");
                Say("기의 방향 전환: [wild][wild] 자원을 생성합니다.");
            }
            Ui.Refresh();
        }

        // ══════════════════════════════════════════════ 팀업

        /// <summary>파워 맨과 아이언 피스트(64024) — 두 캐릭터가 모두 플레이 영역에 있는가.</summary>
        public bool W117TeamUpInPlay()
        {
            bool ironFist = Players.Any(p => p != null && !p.Defeated && W117IsIronFist(p)) ||
                            AllPlay.Any(c => W117Code(c, "64014") || W117Code(c, "09014") || W117Code(c, "62012"));
            bool lukeCage = Players.Any(p => p != null && !p.Defeated && p.HeroDef != null &&
                                             p.HeroDef.Code == "62001a") ||
                            AllPlay.Any(c => W117Code(c, "64022") || W117Code(c, "01076") ||
                                             W117Code(c, "61003"));
            return ironFist && lukeCage;
        }
    }
}
