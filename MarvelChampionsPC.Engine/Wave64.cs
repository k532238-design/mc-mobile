using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine.Cards;

namespace MarvelChampionsPC.Engine
{
    /// <summary>
    /// v3.13 (Wave 6-4) — 울버린 · 스톰 영웅 팩의 카드 밖 규칙.
    ///  · 울버린: 치유 인자(플레이어 단계 시작 피해 2 치료) · 발톱(체력 대신 공격 이벤트) ·
    ///    아다만티움 골격(체력 +4 · 공격 +1 · 기본 공격 관통) · "이제 나았어" · 광전사의 광란 · 주빌리의 표적
    ///  · 스톰: 4장짜리 날씨 덱(맑은 하늘 · 허리케인 · 뇌우 · 눈보라) · 날씨 제어(라운드 1회) ·
    ///    날씨의 전역 지속 효과(완강 · 보복 1 · 공격 ±1) · 스톰의 왕관 자원 · 스톰의 망토 준비
    ///  · 조우: 오메가 레드 · 카보나디움 합성 장치 · 데스팩터 · 레이디 데스스트라이크 ·
    ///    그림자 왕 일가(빙의 = [[지배됨]] 하수인)
    ///
    /// 원작 근거(FFG mc35/mc36 룰 인서트 · RRG 1.6):
    ///  · Permanent — 격파·이탈·본문 무효가 되지 않는다(같은 세트 예외).
    ///  · 날씨 덱 — 게임 시작에 4장을 섞어 아이덴티티 옆에 두고, 셋업으로 1장을 플레이에 놓는다.
    ///    각 날씨는 플레이 영역의 **모든 캐릭터**(아군·적)에게 적용된다.
    ///  · "take damage equal to its printed cost" — 비용을 **피해로** 치른다(강인함이 막아도 지불한 것으로 인정, 2026-12-15 결정).
    ///  · Team-Up — 두 캐릭터가 모두 플레이에 있어야 플레이할 수 있다.
    /// </summary>
    public sealed partial class Game
    {
        // ══════════════════════════════════════════════════════ 신원 판정

        public bool IsWolverine => HeroDef != null && HeroDef.Code == "35001a";
        public bool IsStorm => HeroDef != null && HeroDef.Code == "36001a";

        /// <summary>날씨 서포트 4종인가.</summary>
        public static bool IsWeatherCode(string code) =>
            code == "36002" || code == "36003" || code == "36004" || code == "36005";

        public static readonly string[] W64WeatherCodes = { "36002", "36003", "36004", "36005" };

        public static string W64WeatherName(string code)
        {
            switch (code)
            {
                case "36002": return "맑은 하늘";
                case "36003": return "허리케인";
                case "36004": return "뇌우";
                case "36005": return "눈보라";
                default: return "";
            }
        }

        /// <summary>플레이 영역의 날씨 서포트(플레이어별).</summary>
        public Card W64WeatherInPlayFor(PlayerState p)
        {
            if (p == null) return null;
            return p.Play.FirstOrDefault(c => c.Def != null && IsWeatherCode(c.Def.Code) && !c.FaceDown);
        }

        public Card W64WeatherInPlay => W64WeatherInPlayFor(Active);

        /// <summary>모든 플레이어의 플레이 영역에 있는 날씨 서포트.</summary>
        public List<Card> W64WeatherCardsInPlay()
        {
            var list = new List<Card>();
            foreach (PlayerState p in Players)
            {
                if (p == null || p.Play == null) continue;
                foreach (Card c in p.Play)
                    if (c.Def != null && IsWeatherCode(c.Def.Code) && !c.FaceDown) list.Add(c);
            }
            return list;
        }

        public bool W64WeatherIs(string code) =>
            W64WeatherCardsInPlay().Any(c => c.Def.Code == code);

        /// <summary>지금 눈보라로 본문이 비워진 하수인의 Uid(없으면 null).</summary>
        public string W64BlankedMinionUid { get; set; }

        /// <summary>웨이브6 검수 — '내게로, 나의 엑스맨!'으로 낸 동료들(페이즈 끝 손으로).</summary>
        public readonly HashSet<string> W64ToMeAllyUids = new HashSet<string>();

        /// <summary>이번 라운드 눈보라 특수로 본문이 비워진 하수인인가.</summary>
        public bool W64IsBlankedMinion(Card c) =>
            c != null && !string.IsNullOrEmpty(W64BlankedMinionUid) && c.Uid == W64BlankedMinionUid;

        // ══════════════════════════════════════════════════════ 셋업

        /// <summary>영웅별 셋업 — RunScenarioSetup 의 플레이어 루프에서 부른다.</summary>
        public void W64HeroSetup(PlayerState p)
        {
            if (p == null || p.HeroDef == null) return;
            // 울버린 — 스닉트!: 울버린의 발톱을 플레이 영역에 놓는다.
            if (p.HeroDef.Code == "35001a")
            {
                using (As(p))
                {
                    if (Play.Any(c => c.Def != null && c.Def.Code == "35002")) return;
                    Card claws = NewCard("35002");
                    claws.Zone = Zone.Play;
                    claws.MaxHp = 0;
                    Play.Add(claws);
                    Say("셋업: 울버린의 발톱을 플레이 영역에 놓습니다.");
                    RecalcIdentity();
                    Ui.Refresh();
                }
                return;
            }
            if (p.HeroDef.Code != "36001a") return;
            using (As(p))
            {
                if (Active.W64WeatherDeck.Count > 0 || W64WeatherInPlay != null) return;
                foreach (string code in W64WeatherCodes)
                {
                    Card c = NewCard(code);
                    c.Zone = Zone.SetAside;
                    c.MaxHp = 0;
                    Active.W64WeatherDeck.Add(c);
                }
                Shuffle(Active.W64WeatherDeck);
                Say("셋업: 날씨 덱 4장을 섞어 아이덴티티 옆에 둡니다.");
                var prompt = new ChoicePrompt
                {
                    Title = "날씨",
                    Message = "셋업: 날씨 덱에서 플레이 영역에 놓을 서포트를 고릅니다.",
                    Cancelable = false
                };
                foreach (Card c in Active.W64WeatherDeck) prompt.Add(c.Name, c);
                int pick = Choose(prompt);
                Card chosen = pick >= 0 && pick < Active.W64WeatherDeck.Count
                    ? Active.W64WeatherDeck[pick] : Active.W64WeatherDeck[0];
                Active.W64WeatherDeck.Remove(chosen);
                chosen.Zone = Zone.Play;
                chosen.FaceDown = false;
                chosen.MaxHp = 0;
                Play.Add(chosen);
                Say($"셋업: 날씨 서포트 {Josa.QEul(chosen.Name)} 플레이 영역에 놓습니다. (남은 날씨 덱 {Active.W64WeatherDeck.Count}장)");
                W64AfterWeatherEntered(chosen);
                RecalcIdentity();
                Ui.Refresh();
            }
        }

        // ══════════════════════════════════════════════════════ 날씨 교체

        /// <summary>
        /// 날씨 제어(스톰 히어로 면) — 라운드당 1회. 날씨 서포트를 교체하고 새 날씨의 특수를 해결한다.
        /// UI 버튼과 카드 효과(날씨의 여신)가 같은 교체 절차를 쓴다.
        /// </summary>
        public bool W64WeatherControlAbility()
        {
            if (!IsStorm) return false;
            if (!RequirePlayerPhase()) return true;
            if (Form != Form.Hero)
            {
                Say("날씨 제어는 히어로 형태에서만 사용할 수 있습니다.");
                Ui.Sound(SoundKind.Deny);
                return true;
            }
            // v3.15.18 — Limit once per 공용 게이트로 이관(RRG p.26-27). W64WeatherUsed 쓰기는 골든·테스트 호환용으로만 남긴다.
            //   차감은 교체가 실제로 이뤄진 뒤에 한다 — 옛 코드는 교체 대상 고르기를 취소해도(또는 날씨 덱이 비어도)
            //   한도가 소진됐다. 날씨의 여신(36009) 등 카드 효과로 교체하는 경로는 이 능력을 쓴 게 아니므로 차감하지 않는다.
            if (!LimitUsage.CanUse(Cards.LimitRegistry.ForAbility("36001a", "weather-control"), Identity, Active))
            {
                Say("날씨 제어는 라운드당 1회만 사용할 수 있습니다.");
                Ui.Sound(SoundKind.Deny);
                return true;
            }
            if (W64SwapWeather("날씨 제어"))
            {
                LimitUsage.TryConsume(Cards.LimitRegistry.ForAbility("36001a", "weather-control"), Identity, Active);
                Active.W64WeatherUsed = true;
            }
            return true;
        }

        /// <summary>날씨 서포트를 날씨 덱의 다른 서포트와 교체하고 새 날씨의 특수를 해결한다.</summary>
        public bool W64SwapWeather(string reason)
        {
            if (!IsStorm) return false;
            if (Active.W64WeatherDeck.Count == 0)
            {
                Say($"{reason}: 날씨 덱에 교체할 서포트가 없습니다.");
                Ui.Sound(SoundKind.Deny);
                return false;
            }
            Card current = W64WeatherInPlay;
            var deck = Active.W64WeatherDeck;
            Card pick = deck.Count == 1 ? deck[0] : PickCharacter(reason + " — 놓을 날씨", deck);
            if (pick == null) return false;
            if (current != null)
            {
                Play.Remove(current);
                current.Zone = Zone.SetAside;
                deck.Add(current);
            }
            deck.Remove(pick);
            pick.Zone = Zone.Play;
            pick.FaceDown = false;
            pick.MaxHp = 0;
            Play.Add(pick);
            Say($"{reason}: 날씨 → '{pick.Name}' (날씨 덱 {deck.Count}장)");
            Ui.Animate(AnimKind.Banner, null, pick.Name + "!");
            Ui.Sound(SoundKind.Transform);
            W64AfterWeatherEntered(pick);
            Ui.Refresh();
            W64ResolveWeatherSpecial(pick);
            return true;
        }

        /// <summary>날씨 서포트가 플레이에 들어올 때 — 영속 카드라 본문 무효·이탈은 없고, 표시만 남긴다.</summary>
        public void W64AfterWeatherEntered(Card w)
        {
            if (w == null || w.Def == null) return;
            // 완강(맑은 하늘)은 새로 주어지는 상태 카드만 막는다 — 이미 있는 상태는 그대로 둔다(원작 룰).
            RefreshGrantedTraits();
        }

        /// <summary>날씨 서포트의 "특수" 능력.</summary>
        public void W64ResolveWeatherSpecial(Card w)
        {
            if (w == null || w.Def == null || GameEnded) return;
            switch (w.Def.Code)
            {
                case "36002":   // 맑은 하늘 — 카드 1장
                    Say("맑은 하늘 — 특수: 카드 1장을 뽑습니다.");
                    DrawToHand(1);
                    break;
                case "36003":   // 허리케인 — 위협 2 제거
                {
                    Card s = PickSchemeForThreatRemoval(2);
                    if (s != null)
                    {
                        Say($"허리케인 — 특수: '{s.Name}'에서 위협 2를 제거합니다.");
                        RemoveThreat(s, 2, "허리케인", ThreatRemovalSource.Direct);
                    }
                    else Say("허리케인 — 특수: 위협을 제거할 음모가 없습니다.");
                    break;
                }
                case "36004":   // 뇌우 — 피해 2
                {
                    Card t = PickEnemy("뇌우 — 피해 2", true, true, true);
                    if (t != null)
                    {
                        Say($"뇌우 — 특수: {t.Name}에게 피해 2점");
                        Ui.Animate(AnimKind.HeroStrike, t.Uid, "2");
                        DealDamage(t, 2, false, "뇌우");
                    }
                    else Say("뇌우 — 특수: 대상이 없습니다.");
                    break;
                }
                case "36005":   // 눈보라 — 정예가 아닌 하수인 본문 무효(라운드 끝까지)
                {
                    var pool = Minions.Where(m => m.Def != null && !HasTrait(m, "Elite")).ToList();
                    if (pool.Count == 0)
                    {
                        Say("눈보라 — 특수: 본문을 비울 하수인이 없습니다.");
                        break;
                    }
                    Card m = pool.Count == 1 ? pool[0] : PickCharacter("눈보라 — 본문을 비울 하수인", pool);
                    if (m == null) break;
                    W64BlankedMinionUid = m.Uid;
                    Say($"눈보라 — 특수: {m.Name}의 본문을 라운드가 끝날 때까지 없는 것으로 취급합니다.");
                    Ui.Animate(AnimKind.Status, m.Uid, "본문 무효");
                    break;
                }
            }
            W64AfterWeatherSpecialResolved(w);
            Ui.Refresh();
        }

        /// <summary>날씨 서포트가 플레이에 있으면 그 특수를 해결한다(카드 효과용).</summary>
        public void W64ResolveWeatherByCode(string code)
        {
            Card w = W64WeatherCardsInPlay().FirstOrDefault(c => c.Def.Code == code);
            if (w == null)
            {
                Say($"{Josa.Iga(W64WeatherName(code))} 플레이 영역에 없습니다.");
                return;
            }
            W64ResolveWeatherSpecial(w);
        }

        /// <summary>특수를 해결한 뒤 — 스톰의 망토(36007) 반응.</summary>
        public void W64AfterWeatherSpecialResolved(Card weather)
        {
            if (GameEnded) return;
            Card cape = Play.FirstOrDefault(c => c.Def != null && c.Def.Code == "36007" &&
                                                 !c.Exhausted && !IsTextBlanked(c));
            if (cape == null || Identity == null || !Identity.Exhausted) return;
            if (!IsStorm || Form != Form.Hero) return;
            var p = new ChoicePrompt
            {
                Title = cape.Name,
                Message = "날씨의 특수를 해결했습니다. 스톰의 망토를 소진해 스톰을 준비시킬까요?",
                PreviewCode = "36007",
                CancelLabel = "넘어간다"
            };
            p.Add("소진하고 준비한다");
            if (Choose(p) != 0) return;
            cape.Exhausted = true;
            TryReady(Identity, "스톰의 망토");
            Say("스톰의 망토: 스톰을 준비시킵니다.");
            Ui.Refresh();
        }

        // ══════════════════════════════════════════════════════ 날씨의 전역 효과

        /// <summary>맑은 하늘 — 각 캐릭터가 완강(기절·혼란 불가).</summary>
        public bool W64IsStalwart(Card c) =>
            c != null && c.Def != null && W64WeatherIs("36002");

        /// <summary>형태 전환 뒤 강제 반응 — 광전사의 광란(35005)은 일상으로 전환하면 버린다.</summary>
        public void W64AfterFormChanged()
        {
            if (Form != Form.AlterEgo) return;
            foreach (Card c in Play.Where(c => c.Def != null && c.Def.Code == "35005" && !IsTextBlanked(c)).ToList())
            {
                Play.Remove(c);
                ResetCard(c);
                c.Zone = Zone.Discard;
                Discard.Add(c);
                Say("광전사의 광란: 일상 형태로 전환해 이 카드를 버립니다.");
            }
            Ui.Refresh();
        }

        /// <summary>[[팀]] 카드인가 — 플레이어당 최대 1장(21015 · 22033 · 36018).
        /// 마이티 어벤져스(21015)는 본문에 "[[팀]] 카드" 문구가 없어 특성으로 판정한다.</summary>
        public static bool IsTeamCard(CardDef def) =>
            def != null && (TraitsContain(def.Traits, "Team") || (def.Text ?? "").Contains("[[팀]] 카드"));

        /// <summary>[[팀]] 카드 — 이미 다른 [[팀]] 카드를 조종 중이면 낼 수 없다.</summary>
        public string W64TeamCardPlayBlock(CardDef def)
        {
            if (!IsTeamCard(def)) return null;
            if (!Play.Any(c => c.Def != null && IsTeamCard(c.Def))) return null;
            return $"{def.Ko}: [[팀]] 카드는 플레이어당 최대 1장만 조종할 수 있습니다.";
        }

        /// <summary>침착(Steady) — 오메가 레드(35028).</summary>
        public bool W64IsSteady(Card c) =>
            c != null && c.Def != null && (c.Def.Code == "35028" || c.Def.Steady);

        /// <summary>뇌우(+1) · 눈보라(-1) — 각 캐릭터의 공격력 보정.</summary>
        public int W64WeatherAtkMod(Card c)
        {
            if (c == null || c.Def == null) return 0;
            int v = 0;
            if (W64WeatherIs("36004")) v += 1;
            if (W64WeatherIs("36005")) v -= 1;
            return v;
        }

        /// <summary>허리케인 — 각 캐릭터가 보복 1.</summary>
        public int W64WeatherRetaliate(Card c)
        {
            if (c == null || c.Def == null) return 0;
            return W64WeatherIs("36003") ? 1 : 0;
        }

        // ══════════════════════════════════════════════════════ 울버린

        /// <summary>울버린의 발톱(35002)이 플레이 영역에 있는가.</summary>
        public Card W64Claws =>
            Play.FirstOrDefault(c => c.Def != null && c.Def.Code == "35002" && !IsTextBlanked(c));

        /// <summary>발톱을 써서 이벤트를 플레이하는 중인가(도약 강타의 압살 판정).</summary>
        public bool W64ClawsUsedThisEvent { get; set; }

        /// <summary>이벤트의 모든 공격이 관통을 얻는다(발톱).</summary>
        public bool W64ForcePiercing { get; set; }

        /// <summary>발톱 행동 — 손의 [[공격]] 이벤트를 인쇄 비용만큼 피해를 받고 플레이한다.</summary>
        public bool W64ClawsAction()
        {
            if (!IsWolverine) return false;
            if (!RequirePlayerPhase()) return true;
            if (Form != Form.Hero)
            {
                Say("울버린의 발톱은 히어로 형태에서만 사용할 수 있습니다.");
                Ui.Sound(SoundKind.Deny);
                return true;
            }
            Card claws = W64Claws;
            if (claws == null) return false;
            if (claws.Exhausted)
            {
                Say("울버린의 발톱이 이미 소진되었습니다.");
                Ui.Sound(SoundKind.Deny);
                return true;
            }
            var attackEvents = Hand.Where(c => c.Def != null && c.Def.Kind == CardType.Event && HasTrait(c, "Attack")).ToList();
            if (attackEvents.Count == 0)
            {
                Say("울버린의 발톱: 손에 [[공격]] 이벤트가 없습니다.");
                Ui.Sound(SoundKind.Deny);
                return true;
            }
            Card ev = attackEvents.Count == 1 ? attackEvents[0]
                : PickCharacter("울버린의 발톱 — 플레이할 이벤트", attackEvents);
            if (ev == null) return true;
            int cost = Math.Max(0, ev.Def.Cost);
            // "take damage" — 피해로 지불한다. 강인함이 막아도 비용을 지불한
            //   것으로 인정한다(2026-12-15 오상님 결정).
            claws.Exhausted = true;
            Say($"울버린의 발톱: '{ev.Name}'의 인쇄 비용 {cost}만큼 피해를 받고 자원 비용을 무시하고 플레이합니다.");
            if (cost > 0) DealDamage(Identity, cost, false, "울버린의 발톱");
            if (GameEnded || Identity == null) return true;
            if (!Hand.Contains(ev)) return true;
            W64ClawsUsedThisEvent = true;
            W64ForcePiercing = true;
            try
            {
                PlayCardFree(ev);
            }
            finally
            {
                W64ClawsUsedThisEvent = false;
                W64ForcePiercing = false;
            }
            Ui.Refresh();
            return true;
        }

        /// <summary>적의 공격으로 피해를 받은 뒤 — 광전사의 광란(35005) · 아다만티움 골격 판정.</summary>
        public void W64AfterIdentityDamaged(int amount)
        {
            if (GameEnded || amount <= 0 || !W6InEnemyAttack) return;
            if (!IsWolverine || Identity == null) return;
            // 웨이브6 검수 — 히어로 반응이라 선택이고, 사본마다 제시한다.
            foreach (Card frenzy in Play.Where(c => c.Def != null && c.Def.Code == "35005" && !IsTextBlanked(c)).ToList())
            {
                if (GameEnded) return;
                var fp = new ChoicePrompt
                {
                    Title = frenzy.Name,
                    Message = "적의 공격으로 피해를 받았습니다. 카드 1장을 뽑을까요?",
                    PreviewCode = "35005",
                    CancelLabel = "넘어간다"
                };
                fp.Add("반응 사용 — 카드 1장 드로우");
                if (Choose(fp) != 0) continue;
                Say("광전사의 광란: 적의 공격으로 피해를 받아 카드 1장을 뽑습니다.");
                DrawToHand(1);
            }
        }

        /// <summary>"이제 나았어"(35006) — 적의 공격으로 패배하려 할 때 대신 체력 5 · 준비.</summary>
        public bool W64TryIGotBetter()
        {
            if (GameEnded || !IsWolverine || Identity == null) return false;
            if (!W6InEnemyAttack) return false;
            Card card = Play.FirstOrDefault(c => c.Def != null && c.Def.Code == "35006" && !IsTextBlanked(c));
            if (card == null) return false;
            // 웨이브6 검수 — 난입이라 선택이다.
            var gp = new ChoicePrompt
            {
                Title = card.Name,
                Message = "적의 공격으로 패배하려 합니다. 대신 체력을 5로 만들고 준비시킬까요?",
                PreviewCode = "35006",
                Mode = ChoiceMode.Interrupt,
                CancelLabel = "사용하지 않는다"
            };
            gp.Add("난입 사용 — 체력 5, 준비");
            if (Choose(gp) != 0) return false;
            Play.Remove(card);
            card.Host = null;
            CardDef orig = card.Def;
            ResetCard(card);
            card.Zone = Zone.Discard;
            Discard.Add(card);
            int target = 5;
            Identity.Damage = Math.Max(0, Identity.MaxHp - target);
            TryReady(Identity, "\"이제 나았어\"");   // 웨이브6 검수 — 준비 금지 우회 방지
            Say($"\"이제 나았어\": 패배 대신 체력을 {target}으로 만들고 울버린을 준비시킵니다. ({orig.Ko})");
            Ui.Animate(AnimKind.BigBanner, null, "이제 나았어!");
            Ui.Sound(SoundKind.Transform);
            RecalcIdentity();
            Ui.Refresh();
            return true;
        }

        /// <summary>아다만티움 골격(35004) — 기본 공격 관통.</summary>
        public bool W64BasicAttackPiercing =>
            IsWolverine && Form == Form.Hero &&
            Play.Any(c => c.Def != null && c.Def.Code == "35004" && !IsTextBlanked(c));

        /// <summary>아다만티움 골격 — 울버린 공격 +1.</summary>
        public int W64HeroAtkBonus()
        {
            if (!IsWolverine) return 0;
            return Play.Any(c => c.Def != null && c.Def.Code == "35004" && !IsTextBlanked(c)) ? 1 : 0;
        }

        /// <summary>아다만티움 골격 — 체력 +4.</summary>
        public int W64HeroHpBonus() =>
            IsWolverine && Play.Any(c => c.Def != null && c.Def.Code == "35004" && !IsTextBlanked(c)) ? 4 : 0;

        /// <summary>주빌리(35003) — 이번 페이즈 표적에게 울버린·주빌리가 기본 공격할 때 +2.</summary>
        public string W64JubileeTargetUid { get; set; }

        public void W64SetJubileeTarget(Card enemy)
        {
            if (enemy == null) return;
            W64JubileeTargetUid = enemy.Uid;
            Say($"주빌리: 페이즈가 끝날 때까지 {enemy.Name}에게 울버린과 주빌리가 기본 공격할 때 공격 +2.");
        }

        /// <summary>기본 공격 보정 — 주빌리의 표적(+2) · 전사의 기술 · 리더십 스킬.</summary>
        public int W64BasicAttackBonus(Card attacker, Card target)
        {
            // 웨이브6 검수 — 주빌리를 다른 플레이어가 조종해도 울버린·주빌리의 기본 공격에 붙는다.
            if (attacker == null || target == null) return 0;
            if (string.IsNullOrEmpty(W64JubileeTargetUid) || target.Uid != W64JubileeTargetUid) return 0;
            // 구간34 E4 — 문면이 캐릭터 이름 기준이라 다른 인쇄(주빌리 히어로/동료, 울버린 동료)도 인정한다.
            string atkEn = attacker.Def != null ? (attacker.Def.En ?? "") : "";
            bool fromWolverine = atkEn == "Wolverine";
            bool fromJubilee = atkEn == "Jubilee";
            return (fromWolverine || fromJubilee) ? 2 : 0;
        }

        /// <summary>로그 포기 — 라운드가 끝날 때 날씨 관련 1회 제한·눈보라 본문 무효를 지운다.</summary>
        public void W64ClearRoundEffects()
        {
            W64BlankedMinionUid = null;
            foreach (PlayerState p in Players) if (p != null) p.W64WeatherUsed = false;
        }

        /// <summary>플레이어 페이즈가 끝날 때 — 주빌리의 표적을 지운다.</summary>
        public void W64ClearPhaseEffects()
        {
            W64JubileeTargetUid = null;
            // 웨이브6 검수 — 급속 냉동(36012)은 "이번 단계"까지만이다.
            foreach (PlayerState p in Players) if (p != null) p.W64FrostStacks = 0;
        }

        // ══════════════════════════════════════════════════════ 울버린 — 카드 효과

        /// <summary>로건의 오두막(35007) — 버린 더미의 울버린 카드 1장을 덱에 섞는다.</summary>
        public bool W64LoganCabin()
        {
            var pool = Discard.Where(c => IsHeroOwnCard(c, "wolverine")).ToList();
            if (pool.Count == 0)
            {
                Say("로건의 오두막: 버린 카드 더미에 울버린 카드가 없습니다.");
                return false;
            }
            Card pick = pool.Count == 1 ? pool[0] : PickCharacter("로건의 오두막 — 덱에 섞을 카드", pool);
            if (pick == null) return false;
            Discard.Remove(pick);
            ResetCard(pick);
            pick.Zone = Zone.Deck;
            Deck.Add(pick);
            Shuffle(Deck);
            Say($"로건의 오두막: {Josa.QEul(pick.Name)} 덱에 섞어 넣습니다.");
            Ui.Refresh();
            return true;
        }

        /// <summary>그 영웅의 고유 카드(시그니처)인가 — 세트가 같고 성향이 히어로.</summary>
        public static bool IsHeroOwnCard(Card c, string set) =>
            c != null && c.Def != null && c.Def.Set == set && c.Def.Faction == Faction.Hero;

        /// <summary>광전사 난무(35008) — 피해 4, 격파하면 피해 2를 받고 반복.</summary>
        public void W64BerserkerBarrage()
        {
            for (int n = 0; n < 100 && !GameEnded; n++)   // 구간34 A2 — 반복은 격파할 때마다라 8회 상한 제거(안전 상한만)
            {
                Card t = PickEnemy("광전사 난무" + (n > 0 ? " (반복 " + n + ")" : "") + " — 피해 4", true, true, false);
                if (t == null) return;
                Say($"광전사 난무: {t.Name}에게 피해 4점");
                Ui.Animate(AnimKind.HeroStrike, t.Uid, "4");
                int stageBeforeBarrage = VillainStage;
                StrikeAndRetaliate(Identity, t, 4, "광전사 난무", false);
                // 웨이브6 검수 — 빌런 단계 격파도 "적을 격파"로 센다.
                bool barrageDefeated = t != null && ((t.Def.Kind == CardType.Minion && !Enemies.Contains(t)) ||
                    (t.Def.Kind == CardType.Villain && VillainStage != stageBeforeBarrage));
                if (GameEnded || !barrageDefeated) return;
                if (Identity == null) return;
                var p = new ChoicePrompt
                {
                    Title = "광전사 난무",
                    Message = "이 공격이 적을 격파했습니다. 피해 2점을 받아 이 능력을 반복할까요?",
                    PreviewCode = "35008",
                    CancelLabel = "넘어간다"
                };
                p.Add("피해 2점을 받고 반복한다");
                if (Choose(p) != 0) return;
                Say("광전사 난무: 피해 2점을 받고 다시 공격합니다.");
                // 반복 피해 비용 — 강인함이 막아도 지불한 것으로 인정한다(2026-12-15 결정).
                DealDamage(Identity, 2, false, "광전사 난무");
            }
        }

        /// <summary>난도질(35009) — 공격 2회(피해 3)를 순서대로.</summary>
        public void W64SliceAndDice()
        {
            for (int n = 0; n < 2 && !GameEnded; n++)
            {
                // 웨이브6 검수 — 별도 공격 2회라 기절은 첫 공격만 대체한다(죽음의 춤과 동일).
                if (n == 0 && Identity != null && Identity.Stunned)
                {
                    Identity.Status &= ~Status.Stunned;
                    Say("난도질: 기절 상태라 첫 공격 대신 기절을 제거합니다.");
                    continue;
                }
                Card t = PickEnemy("난도질 — " + (n + 1) + "번째 공격", true, true, false);
                if (t == null) return;
                Say($"난도질: {t.Name}에게 피해 3점");
                Ui.Animate(AnimKind.HeroStrike, t.Uid, "3");
                StrikeAndRetaliate(Identity, t, 3, "난도질", false);
            }
        }

        /// <summary>압살 — 하수인을 격파한 초과 피해가 빌런에게 간다.</summary>
        public void W64StrikeOverkill(Card attacker, Card target, int amount, string source, bool overkill, bool piercing = false)
        {
            // v3.14.3 — 초과 피해 이동은 이제 DealDamage 의 공통 압살 처리 하나가 맡는다(이중 피해 방지).
            StrikeAndRetaliate(attacker, target, amount, source, overkill, overkill, piercing);
        }

        /// <summary>도약 강타(35010) — 피해 8, 발톱으로 플레이했으면 압살.</summary>
        public void W64LungingStrike()
        {
            bool overkill = W64ClawsUsedThisEvent;
            Card t = PickEnemy("도약 강타 — 피해 8", true, true, false);
            if (t == null) return;
            Say($"도약 강타: {t.Name}에게 피해 8점" + (overkill ? " (발톱 · 압살)" : ""));
            Ui.Animate(AnimKind.HeroStrike, t.Uid, "8");
            W64StrikeOverkill(Identity, t, 8, "도약 강타", overkill);
            Ui.Refresh();
        }

        /// <summary>냄새 추적(35011) — 위협 3 제거, 마지막 위협이면 카드 2장.</summary>
        public void W64TrackByScent()
        {
            Card s = PickSchemeForThreatRemoval(3);
            if (s == null) return;
            int before = SchemeThreatOf(s);
            Say($"냄새 추적: '{s.Name}'에서 위협 3 제거");
            RemoveThreat(s, 3, "냄새 추적", ThreatRemovalSource.HeroThwart);
            if (before > 0 && SchemeThreatOf(s) <= 0 && !GameEnded)
            {
                Say("냄새 추적: 마지막 위협을 제거해 카드 2장을 뽑습니다.");
                DrawToHand(2);
            }
        }

        /// <summary>재생 치료(35012) — 피해 4 치료 또는 기절·혼란 제거.</summary>
        public void W64RegenerativeHealing()
        {
            var p = new ChoicePrompt { Title = "재생 치료", PreviewCode = "35012", Cancelable = false, CancelLabel = null };
            p.Add("아이덴티티의 피해 4점을 치료한다");
            p.Add("아이덴티티의 기절과 혼란 상태 카드를 버린다");
            int i = Choose(p);
            if (i == 0)
            {
                Heal(Identity, 4);
                Say("재생 치료: 피해 4점을 치료합니다.");
            }
            else
            {
                bool any = Identity != null && (Identity.Stunned || Identity.Confused);
                if (Identity != null) Identity.Status &= ~(Status.Stunned | Status.Confused);
                Say(any ? "재생 치료: 기절과 혼란 상태 카드를 버립니다." : "재생 치료: 버릴 상태이상이 없습니다.");
            }
            Ui.Refresh();
        }

        /// <summary>선파이어(35014) — [energy] 소비 → 히어로 행동/반응 문구가 있는 장착 카드를 버린다.</summary>
        public void W64Sunfire()
        {
            // 웨이브6 검수 — 장착 카드는 적·아이덴티티·동료·음모 어디에 붙어 있어도 대상이다.
            var pool = new List<Card>();
            foreach (Card e in Enemies)
                if (e != null)
                    foreach (Card a in e.Attachments)
                        if (HasHeroTriggerText(a)) pool.Add(a);
            foreach (PlayerState pp in Players)
            {
                if (pp == null) continue;
                if (pp.Identity != null)
                    foreach (Card a in pp.Identity.Attachments)
                        if (HasHeroTriggerText(a) && !pool.Contains(a)) pool.Add(a);
                if (pp.Play != null)
                    foreach (Card ally in pp.Play.Where(c => c.Def != null && c.Def.Kind == CardType.Ally))
                        foreach (Card a in ally.Attachments)
                            if (HasHeroTriggerText(a) && !pool.Contains(a)) pool.Add(a);
            }
            foreach (Card scheme in SideSchemes.Concat(new[] { MainScheme }).Where(x => x != null))
                foreach (Card a in scheme.Attachments)
                    if (HasHeroTriggerText(a) && !pool.Contains(a)) pool.Add(a);
            pool.RemoveAll(a => a.Def == null || a.Def.Permanent); // 영속 카드는 버림 대상이 될 수 없다
            if (pool.Count == 0)
            {
                Say("선파이어: 버릴 장착 카드가 없습니다.");
                return;
            }
            var p = new ChoicePrompt
            {
                Title = "선파이어",
                Message = "[energy] 자원 1개를 소비해 장착 카드 1장을 버릴까요?",
                PreviewCode = "35014",
                CancelLabel = "넘어간다"
            };
            p.Add("사용한다 — 장착 카드 버리기");
            if (Choose(p) != 0) return;
            Card pick = pool.Count == 1 ? pool[0] : PickCharacter("선파이어 — 버릴 장착 카드", pool);
            if (pick == null) return;
            // 웨이브6 검수 — 비용은 [energy] 자원이다(아무 자원이 아님).
            var sunOpts = BuildPaymentOptions(null).Where(o => o.Type == "energy" || o.Type == "wild").ToList();
            if (sunOpts.Count == 0) { Say("선파이어: [energy] 자원이 없습니다."); return; }
            var sunReq = new PaymentRequest
            {
                Title = "선파이어", Message = "[energy] 자원 1개를 소비합니다.",
                Cost = 1, RequireEnergy = true, EnergyNeeded = 1, CancelLabel = "취소"
            };
            sunReq.Options.AddRange(sunOpts);
            PaymentResult sunPay = Ui.Pay(sunReq);
            if (sunPay == null || sunPay.Cancelled || !sunPay.HasType("energy")) return;
            ApplyPayment(sunPay, 1);
            DiscardEnemyAttachment(pick);
            Say($"선파이어: {Josa.QEul(pick.Name)} 버립니다.");
            Ui.Refresh();
        }

        /// <summary>히어로 행동·히어로 반응 문구가 본문에 있는 카드인가(선파이어).</summary>
        private static bool HasHeroTriggerText(Card c)
        {
            string t = c != null && c.Def != null ? (c.Def.Text ?? "") : "";
            string te = c != null && c.Def != null ? (c.Def.TextEn ?? "") : "";
            return t.Contains("<b>히어로 행동</b>") || t.Contains("<b>히어로 반응</b>") ||
                   te.Contains("<b>Hero Action</b>") || te.Contains("<b>Hero Response</b>");
        }

        /// <summary>적에게 장착된 카드를 버린다.</summary>
        public void DiscardEnemyAttachment(Card a)
        {
            if (a == null) return;
            Card host = a.Host;
            if (host != null) host.Attachments.Remove(a);
            a.Host = null;
            ResetCard(a);
            // 웨이브6 검수 — 플레이어 카드 장착물은 소유자 버린 더미로 간다.
            if (a.Def != null && a.Def.Faction != Faction.Encounter && a.Owner != null)
            {
                a.Zone = Zone.Discard;
                a.Owner.Discard.Add(a);
            }
            else ToEncounterDiscard(a);
            Ui.Refresh();
        }

        /// <summary>비용 1을 아무 자원으로 지불한다 — 취소하면 false.</summary>
        public bool PayAnyResource(int cost, string title)
        {
            if (cost <= 0) return true;
            var req = new PaymentRequest
            {
                Title = title,
                Message = $"비용 {Josa.Eul(cost)} 지불하세요.",
                Cost = cost,
                CancelLabel = "취소"
            };
            req.Options.AddRange(BuildPaymentOptions(null));
            PaymentResult pay = Ui.Pay(req);
            if (pay == null || pay.Cancelled) return false;
            ApplyPayment(pay, cost);
            return true;
        }

        /// <summary>비켜!(35017) — 피해 3, 경호·순찰이면 5.</summary>
        public void W64OuttaMyWay()
        {
            Card t = PickEnemy("비켜! — 공격 대상", true, true, false);
            if (t == null) return;
            // 웨이브6 검수 — 부여된 경호·순찰 키워드도 센다.
            bool guard = MinionHasGuard(t) || W6PatrolMinions().Contains(t) ||
                         W5FGrantPatrol(t) || (t.Def.PatrolKeyword && !IsTextBlanked(t));   // 구간21 근사 A2
            int dmg = guard ? 5 : 3;
            Say($"비켜!: {t.Name}에게 피해 {dmg}점" + (guard ? " (경호·순찰)" : ""));
            Ui.Animate(AnimKind.HeroStrike, t.Uid, dmg.ToString());
            StrikeAndRetaliate(Identity, t, dmg, "비켜!", false);
            Ui.Refresh();
        }

        /// <summary>정밀 타격(35018) — 피해 2, 격파하면 피해 2 치료.</summary>
        public void W64PrecisionStrike()
        {
            Card t = PickEnemy("정밀 타격 — 피해 2", true, true, false);
            if (t == null) return;
            Say($"정밀 타격: {t.Name}에게 피해 2점");
            Ui.Animate(AnimKind.HeroStrike, t.Uid, "2");
            int stageBeforePrecision = VillainStage;
            StrikeAndRetaliate(Identity, t, 2, "정밀 타격", false);
            // 웨이브6 검수 — 빌런 단계 격파도 센다.
            if (!GameEnded && ((t.Def.Kind == CardType.Minion && !Enemies.Contains(t)) ||
                (t.Def.Kind == CardType.Villain && VillainStage != stageBeforePrecision)))
            {
                Say("정밀 타격: 적을 격파해 히어로의 피해 2점을 치료합니다.");
                Heal(Identity, 2);
            }
            Ui.Refresh();
        }

        /// <summary>무기 X(35022) — 일상 행동: 소진하고 피해 1 → 아이덴티티 고유 카드 1장을 뽑는다.</summary>
        public void W64WeaponX(Card card)
        {
            if (Form != Form.AlterEgo)
            {
                Say("무기 X는 일상 형태에서만 사용할 수 있습니다.");
                Ui.Sound(SoundKind.Deny);
                return;
            }
            if (card.Exhausted)
            {
                Say("무기 X가 이미 소진되었습니다.");
                Ui.Sound(SoundKind.Deny);
                return;
            }
            if (IsTextBlanked(card)) { Say("무기 X: 본문이 무효라 사용할 수 없습니다."); return; }
            card.Exhausted = true;
            Say("무기 X: 피해 1점을 받고 덱에서 아이덴티티 고유 카드를 찾습니다.");
            // 피해 비용 — 강인함이 막아도 지불한 것으로 인정한다(2026-12-15 결정).
            DealDamage(Identity, 1, false, "무기 X");
            if (GameEnded) return;
            Card found = null;
            // 전수 검사 — 덱+버린 더미에 고유 카드가 없으면 가드 200까지 재순환을
            // 반복하던 것을 한 바퀴(덱+버린 더미 장수)로 제한한다.
            int guard = Deck.Count + Discard.Count;
            while (guard-- > 0)
            {
                // 웨이브6 검수 — 덱이 비면 재섞기+뒷면 조우 카드 규칙을 적용하고 계속 버린다.
                if (Deck.Count == 0 && !RefillPlayerDeckIfEmpty()) break;
                Card top = Deck[0];
                if (top.Def != null && IsHeroOwnCard(top, HeroDef.Set))
                {
                    Deck.RemoveAt(0);
                    found = top;
                    break;
                }
                top = TopDiscardCandidate();   // 봇 검수(별건) — 공용 덱 위 버리기
                if (top == null) break;
                Say($"무기 X: {Josa.QEul(top.Name)} 버립니다.");
            }
            if (found != null)
            {
                ResetCard(found);
                found.Zone = Zone.Hand;
                EnterHand(Active, found);
                Say($"무기 X: {Josa.QEul(found.Name)} 손에 넣습니다.");
            }
            else Say("무기 X: 고유 카드를 찾지 못했습니다.");
            // 웨이브6 검수 — 탐색이 아니라 나올 때까지 버리는 것이라 덱을 섞지 않는다.
            Ui.Refresh();
        }

        /// <summary>패스트볼 스페셜(35023) — 공격력 합계만큼 피해, 압살·관통.</summary>
        public void W64FastballSpecial()
        {
            int x = W64ColossusWolverineAtk();
            Card t = PickEnemy($"패스트볼 스페셜 — 피해 {x}", true, true, false);
            if (t == null) return;
            Say($"패스트볼 스페셜: {t.Name}에게 피해 {x}점 (콜로서스+울버린 공격력 · 압살·관통)");
            // v3.15.17 — 관통 벗기기는 StrikeAndRetaliate 안에서 피해 직전에 한다
            //   (0피해면 강인함을 남겨야 한다 — RRG Piercing p.32).
            Ui.Animate(AnimKind.HeroStrike, t.Uid, x.ToString());
            W64StrikeOverkill(Identity, t, x, "패스트볼 스페셜", true, true);
            Ui.Refresh();
        }

        /// <summary>콜로서스와 울버린의 공격력 합계(플레이에 있는 캐릭터 기준).</summary>
        public int W64ColossusWolverineAtk()
        {
            int sum = 0;
            foreach (PlayerState p in Players)
            {
                if (p == null) continue;
                using (As(p))
                {
                    // 구간34 P7 — 일상 형태 아이덴티티는 ATK 수치가 없어 합산하지 않는다.
                    if (p.HeroDef != null && (p.HeroDef.Code == "35001a" || p.HeroDef.Code == "32001a") && p.Form == Form.Hero)
                        sum += HeroAtk;
                    if (p.Play == null) continue;
                    foreach (Card a in p.Play)
                    {
                        if (a.Def == null || a.Def.Kind != CardType.Ally) continue;
                        string en = a.Def.En ?? "";
                        if (en == "Colossus" || en == "Wolverine") sum += AllyAtk(a);
                    }
                }
            }
            return sum;
        }

        // ══════════════════════════════════════════════════════ 스톰 — 수치

        /// <summary>스톰의 왕관(36006) — 저지 +1.</summary>
        public int W64StormThwBonus()
        {
            if (!IsStorm) return 0;
            return Play.Any(c => c.Def != null && c.Def.Code == "36006" && !IsTextBlanked(c)) ? 1 : 0;
        }

        /// <summary>스톰의 망토(36007) — 방어 +1 · [[비행]].</summary>
        public bool W64StormCape => IsStorm && Play.Any(c => c.Def != null && c.Def.Code == "36007" && !IsTextBlanked(c));
        public int W64StormDefBonus() => W64StormCape ? 1 : 0;
        public bool W64StormAerial() => W64StormCape && Form == Form.Hero;

        /// <summary>날씨 서포트에 인쇄된 자원(왕관).</summary>
        public string W64WeatherResourceType()
        {
            Card w = W64WeatherInPlay;
            if (w == null || w.Def == null || w.Def.Res == null || w.Def.Res.Count == 0) return null;
            return w.Def.Res[0];
        }

        /// <summary>스톰의 왕관 — 날씨 서포트의 인쇄 자원 1개.</summary>
        public bool W64CrownResource(Card crown, List<ResourceOption> opts)
        {
            if (crown == null || crown.Exhausted || IsTextBlanked(crown)) return false;
            if (!IsStorm || Form != Form.Hero) return false;
            string type = W64WeatherResourceType();
            if (string.IsNullOrEmpty(type)) return false;
            string label = type == "energy" ? "에너지 1" : type == "mental" ? "정신 1" :
                           type == "physical" ? "육체 1" : "만능 1";
            opts.Add(new ResourceOption
            {
                Id = "w64crown:" + crown.Uid,
                Label = crown.Name + " (" + label + ", 날씨 서포트)",
                Type = type,
                Value = 1,
                Card = crown,
                Source = "w64crown"
            });
            return true;
        }

        /// <summary>오로로의 정원(36008) — 일상 행동: 소진 → 피해 2 치료.</summary>
        public void W64Garden(Card card)
        {
            if (IsTextBlanked(card)) { Say("오로로의 정원: 본문이 무효라 사용할 수 없습니다."); Ui.Sound(SoundKind.Deny); return; }
            if (Form != Form.AlterEgo)
            {
                Say("오로로의 정원: 일상 형태에서만 사용할 수 있습니다.");
                Ui.Sound(SoundKind.Deny);
                return;
            }
            if (card.Exhausted)
            {
                Say("오로로의 정원이 이미 소진되었습니다.");
                Ui.Sound(SoundKind.Deny);
                return;
            }
            card.Exhausted = true;
            Say("오로로의 정원: 피해 2점을 치료합니다.");
            Heal(Identity, 2);
            Ui.Refresh();
        }

        /// <summary>날씨의 여신(36009) — 날씨 교체 + 새 날씨 특수.</summary>
        public void W64WeatherGoddess()
        {
            W64SwapWeather("날씨의 여신");
            Ui.Refresh();
        }

        /// <summary>폭우(36010) — 위협 3, 허리케인이 있으면 그 특수.</summary>
        public void W64TorrentialRain()
        {
            // 웨이브6 검수 — "음모들 사이에서 위협 3"이라 나눠 제거할 수 있다.
            int left = 3;
            while (left > 0 && !GameEnded)
            {
                Card s = PickSchemeForThreatRemoval(left, $"남은 제거량 {left}/3", left < 3);
                if (s == null) break;
                // 메인 음모 위협은 카드의 Threat가 아니라 Game.Threat에 있다 —
                // 전에는 메인에서 제거한 양을 0으로 세어 남은 제거량이 지나갔다.
                int before = SchemeThreatOf(s);
                Say($"폭우: '{s.Name}'에서 위협 최대 {left} 제거");
                RemoveThreat(s, left, "폭우", ThreatRemovalSource.HeroThwart);
                int removed = Math.Max(0, before - SchemeThreatOf(s));
                if (removed <= 0) break;
                left -= removed;
            }
            if (GameEnded) return;
            if (W64WeatherIs("36003"))
            {
                Say("폭우: 허리케인이 플레이 영역에 있어 그 특수를 해결합니다.");
                W64ResolveWeatherByCode("36003");
            }
            Ui.Refresh();
        }

        /// <summary>번개(36011) — 피해 8, 뇌우가 있으면 그 특수.</summary>
        public void W64LightningBolt()
        {
            Card t = PickEnemy("번개 — 피해 8", true, true, false);
            if (t != null)
            {
                Say($"번개: {t.Name}에게 피해 8점");
                Ui.Animate(AnimKind.HeroStrike, t.Uid, "8");
                StrikeAndRetaliate(Identity, t, 8, "번개", false);
            }
            if (GameEnded) return;
            if (W64WeatherIs("36004"))
            {
                Say("번개: 뇌우가 플레이 영역에 있어 그 특수를 해결합니다.");
                W64ResolveWeatherByCode("36004");
            }
            Ui.Refresh();
        }

        /// <summary>
        /// 급속 냉동(36012) — 빌런이 공격할 때: 이번 단계에 빌런과 교전 하수인이 나를 공격하는 동안 공격 -3.
        /// 방어 창 앞에서 부른다. 실제로 썼으면 true(현재 공격에도 -3 적용).
        /// </summary>
        public bool W64OfferFlashFreeze(Card src, ref int amount)
        {
            if (GameEnded || !IsStorm || Form != Form.Hero) return false;
            if (src == null || src != Villain) return false;
            Card ev = Hand.FirstOrDefault(c => c.Def != null && c.Def.Code == "36012");
            if (ev == null) return false;
            int cost = ComputeCost(ev.Def);
            if (!CanAfford(cost)) return false;
            var p = new ChoicePrompt
            {
                Title = ev.Name,
                Message = "빌런이 당신을 공격합니다. 급속 냉동을 써서 이번 단계 공격력을 -3 할까요?",
                PreviewCode = "36012",
                Mode = ChoiceMode.Interrupt,
                CancelLabel = "넘어간다"
            };
            p.Add("사용한다 — 이번 단계 공격 -3", ev);
            if (Choose(p) != 0) return false;
            if (!MtsPayAndDiscard(ev, "급속 냉동", cost)) return false;
            MarkDefenseLabelDefended();   // 구간11 재검수 A — 방어 창 전 (defense) 라벨도 방어한 뒤 반응을 연다
            Active.W64FrostStacks += 3;
            amount = Math.Max(0, amount - 3);
            Say($"급속 냉동: 이번 단계 빌런과 교전 하수인이 당신을 공격하는 동안 공격 -3. (이번 공격 {amount})");
            Ui.Animate(AnimKind.Banner, null, "급속 냉동!");
            if (W64WeatherIs("36005"))
            {
                Say("급속 냉동: 눈보라가 플레이 영역에 있어 그 특수를 해결합니다.");
                W64ResolveWeatherByCode("36005");
            }
            Ui.Refresh();
            return true;
        }

        /// <summary>이번 단계 냉동 누적으로 공격력을 줄인다(빌런·교전 하수인).</summary>
        public int W64ApplyFrost(int amount, Card src)
        {
            if (Active == null || Active.W64FrostStacks <= 0 || src == null || src.Def == null) return amount;
            bool fromVillain = src == Villain;
            bool engagedMinion = src.Def.Kind == CardType.Minion && src.EngagedWith == Active;
            if (!fromVillain && !engagedMinion) return amount;
            int reduced = Math.Max(0, amount - Active.W64FrostStacks);
            Say($"급속 냉동: 공격 -{Math.Min(amount, Active.W64FrostStacks)} (공격력 {amount} → {reduced})");
            return reduced;
        }

        /// <summary>돌풍(36013) — 플레이어 선택: 빌런과 그 플레이어와 교전한 각 하수인에게 피해 3 + 날씨 특수.</summary>
        public void W64BlastOfWind()
        {
            PlayerState target = ChooseOnePlayer("돌풍 — 플레이어", "빌런과 그 플레이어와 교전 중인 각 하수인에게 피해 3점을 줍니다.");
            if (target == null) return;
            if (Villain != null && Enemies.Contains(Villain))
            {
                Say($"돌풍: 빌런에게 피해 3점");
                Ui.Animate(AnimKind.HeroStrike, Villain.Uid, "3");
                DealDamage(Villain, 3, false, "돌풍", true);
            }
            foreach (Card m in Minions.Where(x => x.EngagedWith == target).ToList())
            {
                if (GameEnded) break;
                if (!Minions.Contains(m)) continue;
                Say($"돌풍: {m.Name}에게 피해 3점");
                Ui.Animate(AnimKind.HeroStrike, m.Uid, "3");
                DealDamage(m, 3, false, "돌풍", true);
            }
            if (GameEnded) return;
            if (W64WeatherInPlay != null)
            {
                Say("돌풍: 당신의 날씨 서포트 특수를 해결합니다.");
                W64ResolveWeatherSpecial(W64WeatherInPlay);
            }
            Ui.Refresh();
        }

        // 구간34 P5 — Response는 선택 반응이라 사용 여부를 묻는다.
        private bool W64AskResponse(Card ally, string code, string message)
        {
            var p = new ChoicePrompt { Title = ally != null ? ally.Name : code, Message = message, PreviewCode = code, CancelLabel = "넘어간다" };
            p.Add("반응 사용");
            return Choose(p) == 0;
        }

        /// <summary>미라지(36015) — 등장 뒤 암약이 미라지의 저지보다 낮은 적을 기절.</summary>
        public void W64Mirage(Card ally)
        {
            if (IsTextBlanked(ally)) return;
            int thw = AllyThw(ally);
            var pool = Enemies.Where(e => e != null && EnemySchemeValue(e) < thw).ToList();
            if (pool.Count == 0)
            {
                Say($"미라지: 암약 수치가 {thw}보다 낮은 적이 없습니다.");
                return;
            }
            if (!W64AskResponse(ally, "36015", "미라지가 플레이 영역에 들어왔습니다. 반응으로 적 하나를 기절시킬까요?")) return;
            Card t = pool.Count == 1 ? pool[0] : PickCharacter("미라지 — 기절시킬 적", pool);
            if (t == null) return;
            Say($"미라지: {Josa.Eul(t.Name)} 기절 상태로 만듭니다. (암약 {EnemySchemeValue(t)} < 저지 {thw})");
            AddStatus(t, Status.Stunned, "기절");
            Ui.Refresh();
        }

        /// <summary>픽시(36017) — 손에서 플레이한 뒤 버린 더미의 [[엑스맨]] 동료 1장을 손에.</summary>
        public void W64Pixie(Card ally = null)
        {
            if (ally != null && IsTextBlanked(ally)) return;
            var pool = Discard.Where(c => c.Def != null && c.Def.Kind == CardType.Ally && HasTrait(c, "X-Men")).ToList();
            if (pool.Count == 0)
            {
                Say("픽시: 버린 카드 더미에 [[엑스맨]] 동료가 없습니다.");
                return;
            }
            if (!W64AskResponse(ally, "36017", "픽시를 손에서 플레이했습니다. 반응으로 버린 더미의 [[엑스맨]] 동료를 손에 넣을까요?")) return;
            Card pick = pool.Count == 1 ? pool[0] : PickCharacter("픽시 — 손에 넣을 [[엑스맨]] 동료", pool);
            if (pick == null) return;
            Discard.Remove(pick);
            ResetCard(pick);
            pick.Zone = Zone.Hand;
            EnterHand(Active, pick);
            Say($"픽시: 버린 카드 더미에서 {Josa.QEul(pick.Name)} 손에 넣습니다.");
            Ui.Refresh();
        }

        /// <summary>내게로, 나의 엑스맨!(36020) — 덱 맨 위 5장에서 [[엑스맨]] 동료를 골라 플레이.</summary>
        public void W64ToMeMyXMen(Card source = null)
        {
            // v3.13.10 — 탐색은 플레이어가 직접: 5장을 보여 주고 [[엑스맨]] 동료만 고르게 한다.
            //  (원작: 찾지 않은 나머지는 덱에 섞어 넣는다 — SearchTopFor 가 처리)
            Card found = SearchTopFor(source, 5, d => d != null && d.Kind == CardType.Ally && HasTrait(d, "X-Men"));
            if (found == null)
            {
                Say("내게로, 나의 엑스맨!: [[엑스맨]] 동료를 찾지 못했습니다. 덱을 섞습니다.");
                return;
            }
            ResetCard(found);
            found.Zone = Zone.Play;
            Play.Add(found);
            found.MaxHp = found.Def.Hp + W64AllyHpBonus(found);
            InitEntryCounters(found);
            Say($"내게로, 나의 엑스맨!: 덱에서 {Josa.QEul(found.Name)} 찾아 플레이 영역에 놓습니다.");
            // 웨이브6 검수 — 동료 한도는 진입 능력보다 먼저 적용한다.
            EnforceAllyLimitAfterPlay(found);
            if (!Play.Contains(found)) { Ui.Refresh(); return; }
            OnAllyEnter(found);   // 구간33 E4 — 유토피아·데인저 룸은 공용 훅에서 처리
            Active.W64ToMeAllyUid = found.Uid;
            W64ToMeAllyUids.Add(found.Uid);   // 웨이브6 검수 — 여러 장 사용해도 전부 돌아온다
            Ui.Refresh();
        }

        /// <summary>이번 페이즈 끝 — '내게로, 나의 엑스맨!'으로 낸 동료를 손에 넣는다.</summary>
        public void W64EndOfPhaseToMeXMen()
        {
            // 웨이브6 검수 — 여러 장을 냈어도 낸 동료 전부 손으로 돌아온다.
            var uids = new HashSet<string>(W64ToMeAllyUids);
            if (!string.IsNullOrEmpty(Active.W64ToMeAllyUid)) uids.Add(Active.W64ToMeAllyUid);
            Active.W64ToMeAllyUid = null;
            foreach (string uid in uids)
            {
                Card ally = Play.FirstOrDefault(c => c.Uid == uid);
                if (ally == null) continue;
                W64ToMeAllyUids.Remove(uid);
                Play.Remove(ally);
                ResetCard(ally);
                ally.Zone = Zone.Hand;
                EnterHand(Active, ally);
                Say($"내게로, 나의 엑스맨!: {Josa.QIga(ally.Name)} 아직 플레이 영역에 있어 손으로 돌아갑니다.");
                W92TryAbductReturnedAlly(ally);   // 잔존 근사 19 — 손행도 플레이 이탈이다
            }
            Ui.Refresh();
        }

        /// <summary>포지(36022) — 등장 뒤 덱·버린 더미에서 [[엑스맨]]·[[엑스포스]] 서포트 1장을 손에.</summary>
        public void W64Forge(Card ally = null)
        {
            if (ally != null && IsTextBlanked(ally)) return;
            var pool = new List<Card>();
            pool.AddRange(Deck.Where(c => c.Def != null && c.Def.Kind == CardType.Support &&
                (HasTrait(c, "X-Men") || HasTrait(c, "X-Force"))));
            pool.AddRange(Discard.Where(c => c.Def != null && c.Def.Kind == CardType.Support &&
                (HasTrait(c, "X-Men") || HasTrait(c, "X-Force"))));
            if (pool.Count == 0)
            {
                Say("포지: 찾을 [[엑스맨]]·[[엑스포스]] 서포트가 없습니다.");
                Shuffle(Deck);   // v3.15.18 — 36022 탐색(RRG p.39)
                return;
            }
            if (!W64AskResponse(ally, "36022", "포지가 플레이 영역에 들어왔습니다. 반응으로 [[엑스맨]]·[[엑스포스]] 서포트를 찾아 손에 넣을까요?")) { Shuffle(Deck); return; }
            Card pick = pool.Count == 1 ? pool[0] : PickCharacter("포지 — 손에 넣을 서포트", pool);
            if (pick == null) { Shuffle(Deck); return; }   // v3.15.18 — 36022 탐색(RRG p.39)
            Deck.Remove(pick);
            Discard.Remove(pick);
            ResetCard(pick);
            pick.Zone = Zone.Hand;
            EnterHand(Active, pick);
            Shuffle(Deck);
            Say($"포지: {Josa.QEul(pick.Name)} 찾아 손에 넣습니다.");
            Ui.Refresh();
        }

        /// <summary>언캐니 엑스맨(36018) — [[엑스맨]] 동료 체력 +1 · 조건 충족 시 비용 -1.</summary>
        public int W64AllyHpBonus(Card ally)
        {
            if (ally == null || ally.Def == null) return 0;
            // 웨이브6 검수 — "당신의 [[엑스맨]] 동료"라 동료 조종자의 언캐니 엑스맨만 센다
            //  (전에는 활성 플레이어 기준으로 전 동료에게 붙거나 아무에게도 안 붙었다).
            PlayerState owner = Players.FirstOrDefault(p => p != null && p.Play != null && p.Play.Contains(ally));
            if (owner == null) return 0;
            if (!owner.Play.Any(c => c.Def != null && c.Def.Code == "36018" && !IsTextBlanked(c))) return 0;
            return HasTrait(ally, "X-Men") ? 1 : 0;
        }

        /// <summary>언캐니 엑스맨 — 각 캐릭터가 [[엑스맨]]이면 [[엑스맨]] 동료 비용 -1.</summary>
        public int W64CostReduction(CardDef def)
        {
            if (def == null || def.Kind != CardType.Ally) return 0;
            if (!Play.Any(c => c.Def != null && c.Def.Code == "36018" && !IsTextBlanked(c))) return 0;
            if (Identity == null || !HasTrait(Identity, "X-Men")) return 0;
            if (!HasTraitForDef(def, "X-Men")) return 0;
            bool allXMen = Play.Where(c => c.Def != null && c.Def.Kind == CardType.Ally).All(a => HasTrait(a, "X-Men"));
            return allXMen ? 1 : 0;
        }

        // ══════════════════════════════════════════════════════ 조우 — 의무

        /// <summary>의무 카드 처리 — 과거의 악마들 · 폐소공포증.</summary>
        public bool W64ResolveObligation(Card c)
        {
            if (c == null || c.Def == null) return false;
            if (c.Def.Code == "35027")
            {
                // 웨이브6 검수 — "로건 플레이어에게 줍니다": 공개한 플레이어가 달라도 울버린 플레이어가 해결한다.
                PlayerState logan = Players.FirstOrDefault(x => x.HeroDef != null && x.HeroDef.Code == "35001a");
                if (logan != null && logan != Active) { using (As(logan)) W64PastDemons(c); }
                else W64PastDemons(c);
                return true;
            }
            if (c.Def.Code == "36030") { W64Claustrophobia(c); return true; }
            return false;
        }

        /// <summary>35027 과거의 악마들 — 일상 전환 가능, 로건 소진 → 제거 / 기절·혼란 → 버리기.</summary>
        public void W64PastDemons(Card c)
        {
            Say($"의무 카드: {c.Name} — 로건에게 갑니다.");
            if (Form == Form.Hero)
            {
                var flip = new ChoicePrompt
                {
                    Title = c.Name,
                    Message = "일상 형태로 전환할 수 있습니다. 전환할까요?",
                    PreviewCode = c.Def.Code
                };
                flip.Add("일상 형태로 전환한다");
                flip.Add("히어로 형태를 유지한다");
                if (Choose(flip) == 0)
                {
                    if (!ChangeFormByEffect()) Say($"{c.Name}: 형태를 바꾸지 못합니다.");
                }
            }
            // 원문 첫 선택지는 "로건(일상) 소진"이라 일상 형태에서만 고를 수 있다.
            // 두 번째 선택지(기절·혼란)는 항상 가능하므로 둘 다 불가인 경우는 없다.
            bool canExhaust = Form == Form.AlterEgo && Identity != null && !Identity.Exhausted;
            var p = new ChoicePrompt
            {
                Title = c.Name,
                Message = canExhaust ? "다음 중 하나를 합니다."
                    : Form != Form.AlterEgo ? "히어로 형태에서는 '로건 소진 → 제거'를 고를 수 없습니다."
                    : "로건이 이미 소진되어 '소진 → 제거'는 고를 수 없습니다.",
                PreviewCode = c.Def.Code,
                Cancelable = false
            };
            p.Add($"{Josa.Eul(AlterName)} 소진 → {Josa.Eul(c.Name)} 게임에서 제거", "remove",
                canExhaust ? null : "일상 형태가 아니거나 이미 소진되어 고를 수 없습니다", canExhaust);
            p.Add("당신은 기절 및 혼란 상태가 된다. 이 카드를 버린다", "second");
            int i = Choose(p);
            if (i == 0 && !canExhaust) i = 1;
            if (i == 0 && canExhaust)
            {
                Identity.Exhausted = true;
                if (Play.Contains(c)) Play.Remove(c);
                c.Zone = Zone.Removed;
                RemovedFromGame.Add(c);
                Say($"과거의 악마들: 로건을 소진하고 이 카드를 게임에서 제거합니다.");
            }
            else
            {
                AddStatus(Identity, Status.Stunned, "기절");
                AddStatus(Identity, Status.Confused, "혼란");
                ToEncounterDiscard(c);
                Say("과거의 악마들: 기절 및 혼란 상태가 되고 이 카드를 버립니다.");
            }
            Ui.Refresh();
        }

        /// <summary>36030 폐소공포증 — 일상으로 전환, 히어로 전환 불가, 일상 행동으로 제거.</summary>
        public void W64Claustrophobia(Card c)
        {
            Say($"의무 카드: {c.Name} — 오로로 먼로에게 갑니다.");
            if (Form == Form.Hero)
            {
                // 실물: "Flip to alter-ego form. You cannot change forms."
                if (ChangeFormByEffect())
                    Say("폐소공포증이 있는 동안 형태를 전환할 수 없습니다.");
            }
            if (!Play.Contains(c))
            {
                c.Zone = Zone.Play;
                Play.Add(c);
            }
            Say("폐소공포증: 일상 행동으로 오로로 먼로를 소진해 이 카드를 게임에서 제거할 수 있습니다.");
            Ui.Refresh();
        }

        /// <summary>폐소공포증(36030) — 히어로 형태로 전환할 수 없다.</summary>
        public bool W64CannotChangeToHero() =>
            Play.Any(c => c.Def != null && c.Def.Code == "36030");

        /// <summary>폐소공포증 — 일상 행동: 오로로 먼로 소진 → 게임에서 제거.</summary>
        public void W64ClaustrophobiaRelease(Card c)
        {
            if (Form != Form.AlterEgo)
            {
                Say("폐소공포증: 일상 형태에서만 해제할 수 있습니다.");
                Ui.Sound(SoundKind.Deny);
                return;
            }
            if (Identity == null || Identity.Exhausted)
            {
                Say("폐소공포증: 오로로 먼로가 이미 소진되어 해제할 수 없습니다.");
                Ui.Sound(SoundKind.Deny);
                return;
            }
            Identity.Exhausted = true;
            Play.Remove(c);
            c.Zone = Zone.Removed;
            RemovedFromGame.Add(c);
            Say("폐소공포증: 오로로 먼로를 소진해 이 카드를 게임에서 제거합니다.");
            Ui.Refresh();
        }

        // ══════════════════════════════════════════════════════ 조우 — 오메가 레드

        /// <summary>35030 데스팩터 — 당신의 아이덴티티에게 장착.</summary>
        public void W64AttachDeathFactor(Card c)
        {
            if (Identity == null) { ToEncounterDiscard(c); return; }
            c.Zone = Zone.Play;
            c.Host = Identity;
            Identity.Attachments.Add(c);
            Say("데스팩터가 당신의 아이덴티티에게 장착됩니다.");
            Ui.Refresh();
        }

        /// <summary>데스팩터 — 당신의 턴이 끝난 뒤 피해 1.</summary>
        public void W64DeathFactorTurnEnd()
        {
            if (GameEnded || Identity == null) return;
            // 웨이브6 검수 — 사본마다, 본문이 무효면 발동하지 않는다.
            int copies = Identity.Attachments.Count(a => a.Def != null && a.Def.Code == "35030" && !IsTextBlanked(a));
            for (int i = 0; i < copies && !GameEnded; i++)
            {
                Say("데스팩터: 당신의 턴이 끝나 피해 1점을 받습니다.");
                DealDamage(Identity, 1, false, "데스팩터");
            }
        }

        /// <summary>데스팩터 — 기본 회복 대신 이 카드를 버린다. 처리했으면 true.</summary>
        public bool W64TryDeathFactorRecover()
        {
            if (Form != Form.AlterEgo || Identity == null) return false;
            Card c = Identity.Attachments.FirstOrDefault(a => a.Def != null && a.Def.Code == "35030" && !IsTextBlanked(a));
            if (c == null) return false;
            // 웨이브6 검수 — 일상 난입이라 선택이다.
            var dp = new ChoicePrompt
            {
                Title = c.Name,
                Message = "기본 회복으로 치료하는 대신 데스팩터를 버릴까요?",
                PreviewCode = "35030",
                Mode = ChoiceMode.Interrupt,
                CancelLabel = "치료한다"
            };
            dp.Add("난입 사용 — 데스팩터를 버린다");
            if (Choose(dp) != 0) return false;
            Identity.Attachments.Remove(c);
            c.Host = null;
            ResetCard(c);
            ToEncounterDiscard(c);
            Say("데스팩터: 기본 회복 대신 이 카드를 버립니다. (피해를 치료하지 않습니다)");
            Ui.Refresh();
            return true;
        }

        /// <summary>35031 촉수 강타 — 기절, 이미 기절이면 피해 4.</summary>
        public void W64TentacleStrike()
        {
            bool already = Identity != null && Identity.Stunned;
            AddStatus(Identity, Status.Stunned, "기절");
            int dmg = already ? 4 : 1;
            Say($"촉수 강타: 피해 {dmg}점" + (already ? " (이미 기절)" : ""));
            DealDamage(Identity, dmg, false, "촉수 강타");
            Ui.Refresh();
        }

        /// <summary>오메가 레드가 당신을 공격할 때 — 당신이 조종하는 각 캐릭터에게 피해 1.</summary>
        public void W64OmegaRedAttack()
        {
            // 웨이브6 검수 — 본문이 무효면 강제 난입이 발동하지 않는다.
            if (Minions.Any(m => m.Def != null && m.Def.Code == "35028" && IsTextBlanked(m))) return;
            Say("오메가 레드: 당신이 조종하는 각 캐릭터에게 피해 1점을 줍니다.");
            if (Identity != null) DealDamage(Identity, 1, false, "오메가 레드");
            foreach (Card a in Play.Where(c => c.Def != null && c.Def.Kind == CardType.Ally).ToList())
            {
                if (GameEnded) break;
                if (!Play.Contains(a)) continue;
                DealDamage(a, 1, false, "오메가 레드");
            }
            Ui.Refresh();
        }

        /// <summary>오메가 레드 — 카보나디움 합성 장치가 있으면 격파되지 않는다(피해 상한).</summary>
        public int W64OmegaRedDamageCap(Card target, int real)
        {
            if (target == null || target.Def == null || target.Def.Code != "35028") return real;
            if (!SideSchemes.Any(s => s.Def != null && s.Def.Code == "35029")) return real;
            int room = Math.Max(0, target.MaxHp - 1 - target.Damage);
            if (real <= room) return real;
            Say("카보나디움 합성 장치: 오메가 레드는 격파될 수 없습니다.");
            return room;
        }

        // ══════════════════════════════════════════════════════ 조우 — 레이디 데스스트라이크

        /// <summary>35034 레이디 데스스트라이크 — 피해를 준 캐릭터의 소유자가 손에서 카드 1장을 무작위로 버린다.</summary>
        public void W64DeathstrikeAfterAttack(Card victim, PlayerState owner, bool dealt)
        {
            if (GameEnded || !dealt || owner == null) return;
            if (owner.Hand == null || owner.Hand.Count == 0) return;
            Card lost = owner.Hand[Rng.Next(owner.Hand.Count)];
            owner.Hand.Remove(lost);
            ResetCard(lost);
            lost.Zone = Zone.Discard;
            owner.Discard.Add(lost);
            Say($"레이디 데스스트라이크: {Josa.Iga(owner.Label)} 손에서 {Josa.QEul(lost.Name)} 무작위로 버립니다.");
            Ui.Refresh();
        }

        /// <summary>35035 복수 추구 — 레이디 데스스트라이크가 있으면 활성화, 없으면 찾아 교전.</summary>
        public void W64SeekingVengeance()
        {
            Card ld = Minions.FirstOrDefault(m => m.Def != null && m.Def.Code == "35034");
            if (ld != null)
            {
                Say("복수 추구: 레이디 데스스트라이크가 당신을 상대로 활성화합니다.");
                MinionActivation(ld);
                return;
            }
            Card found = EncounterDeck.FirstOrDefault(c => c.Def != null && c.Def.Code == "35034")
                         ?? EncounterDiscard.FirstOrDefault(c => c.Def != null && c.Def.Code == "35034");
            if (found == null)
            {
                Say("복수 추구: 레이디 데스스트라이크를 찾지 못했습니다.");
                Shuffle(EncounterDeck);
                return;
            }
            EncounterDeck.Remove(found);
            EncounterDiscard.Remove(found);
            found.Zone = Zone.Play;
            PutMinion(found, false);   // v3.15.8 — put her into play
            Say("복수 추구: 레이디 데스스트라이크를 찾아 당신과 교전 상태로 놓습니다.");
            Shuffle(EncounterDeck);
            Ui.Refresh();
        }

        /// <summary>35036 아다만티움 개조 — 사본이 없는 적에게 장착, 없으면 쇄도.</summary>
        public void W64AttachAdamantiumUpgrades(Card c)
        {
            var pool = Enemies.Where(e => e != null && !e.Attachments.Any(a => a.Def != null && a.Def.Code == "35036")).ToList();
            if (pool.Count == 0)
            {
                Say("아다만티움 개조: 장착할 적이 없어 쇄도를 얻습니다.");
                ToEncounterDiscard(c);
                Surge("아다만티움 개조");
                return;
            }
            Card host = pool.Count == 1 ? pool[0] : PickCharacter("아다만티움 개조 — 장착할 적", pool, true);
            // 웨이브6 검수 — 장착할 적이 있으면 반드시 장착한다(취소로 버릴 수 없음).
            if (host == null) host = pool[0];
            c.Zone = Zone.Play;
            InitEntryCounters(c);
            c.Host = host;
            host.Attachments.Add(c);
            Say($"아다만티움 개조가 {host.Name}에게 장착됩니다. (공격은 관통을 얻습니다)");
            Ui.Refresh();
        }

        /// <summary>아다만티움 개조 — 히어로 행동: [energy] [mental] [physical] 소비 → 버린다.</summary>
        public bool W64DiscardAdamantiumUpgrades(Card c)
        {
            if (c == null) return false;
            if (Form != Form.Hero)
            {
                Say("아다만티움 개조: 히어로 형태에서만 버릴 수 있습니다.");
                Ui.Sound(SoundKind.Deny);
                return true;
            }
            if (!V192PayNeed("아다만티움 개조", "emp", c)) return true;
            DiscardEnemyAttachment(c);
            Say("아다만티움 개조를 버립니다.");
            return true;
        }

        /// <summary>35037 베고 가르기 — 손에서 카드 1장을 무작위로 버리고 인쇄 자원 수만큼 피해.</summary>
        public void W64HackAndSlash()
        {
            if (Hand.Count == 0)
            {
                Say("베고 가르기: 버릴 손패가 없습니다.");
                return;
            }
            Card lost = Hand[Rng.Next(Hand.Count)];
            int cost = lost.Def.Res != null ? lost.Def.Res.Count : 0;
            DiscardFromHand(lost, "베고 가르기");
            Say($"베고 가르기: {Josa.QEul(lost.Name)} 무작위로 버립니다. 인쇄 자원 {cost}개만큼 피해.");
            if (cost > 0) DealDamage(Identity, cost, false, "베고 가르기");
            Ui.Refresh();
        }

        // ══════════════════════════════════════════════════════ 조우 — 모록

        /// <summary>36033 스위치블레이드 — 인쇄 공격력이 가장 높은 하수인에게 장착, 없으면 쇄도.</summary>
        public void W64AttachSwitchblade(Card c)
        {
            var pool = Minions.Where(m => m.Def != null).ToList();
            if (pool.Count == 0)
            {
                Say("스위치블레이드: 장착할 하수인이 없어 쇄도를 얻습니다.");
                ToEncounterDiscard(c);
                Surge("스위치블레이드");
                return;
            }
            int best = pool.Max(m => m.Def.Atk);
            var top = pool.Where(m => m.Def.Atk == best).ToList();
            Card host = top.Count == 1 ? top[0] : PickCharacter("스위치블레이드 — 장착할 하수인", top, true);
            if (host == null) { ToEncounterDiscard(c); return; }
            c.Zone = Zone.Play;
            InitEntryCounters(c);
            c.Host = host;
            host.Attachments.Add(c);
            Say($"스위치블레이드가 {host.Name}에게 장착됩니다. (공격은 관통을 얻습니다)");
            Ui.Refresh();
        }

        /// <summary>36034 칼부림 — 일상이면 쇄도, 히어로면 가장 높은 공격력의 적과 피해를 주고받는다.</summary>
        public void W64KnifeFight()
        {
            // 칼리스토 강제 난입 — 칼부림이 공개되면 칼리스토에게 강인함.
            foreach (Card callisto in Minions.Where(m => m.Def != null && m.Def.Code == "36031" && !IsTextBlanked(m)).ToList())
            {
                AddStatus(callisto, Status.Tough, "강인함");
                Say("칼리스토: 칼부림이 공개되어 강인함 상태 카드를 얻습니다.");
            }
            if (Form != Form.Hero)
            {
                Say("칼부림: 일상 형태라 쇄도를 얻습니다.");
                Surge("칼부림");
                return;
            }
            var pool = Enemies.Where(e => e != null).ToList();
            if (pool.Count == 0) return;
            // 웨이브6 검수 — 인쇄가 아닌 현재 공격력 기준이다.
            int EnemyAtkNow(Card e) => e == Villain ? VillainAtk : MinionAtk(e);
            int best = pool.Max(e => EnemyAtkNow(e));
            var top = pool.Where(e => EnemyAtkNow(e) == best).ToList();
            Card enemy = top.Count == 1 ? top[0] : PickCharacter("칼부림 — 공격력이 가장 높은 적", top, true);
            if (enemy == null) return;
            int enemyAtk = EnemyAtkNow(enemy);
            Say($"칼부림: {enemy.Name}의 공격력({enemyAtk})만큼 피해를 받고, 내 공격력({HeroAtk})만큼 피해를 줍니다.");
            DealDamage(Identity, enemyAtk, false, "칼부림");
            if (!GameEnded && Enemies.Contains(enemy)) DealDamage(enemy, Math.Max(0, HeroAtk), false, "칼부림");
            Ui.Refresh();
        }

        /// <summary>36032 모록의 지도자 — 격파될 때 칼부림을 찾아 공개.</summary>
        public void W64MorlocksDefeated()
        {
            Card kf = SetAside.FirstOrDefault(c => c.Def != null && c.Def.Code == "36034")
                       ?? EncounterDeck.FirstOrDefault(c => c.Def != null && c.Def.Code == "36034")
                       ?? EncounterDiscard.FirstOrDefault(c => c.Def != null && c.Def.Code == "36034");
            if (kf == null)
            {
                Say("모록의 지도자: 칼부림을 찾지 못했습니다.");
                Shuffle(EncounterDeck);   // v3.15.18 — 36032 탐색(RRG p.39)
                return;
            }
            SetAside.Remove(kf);
            EncounterDeck.Remove(kf);
            EncounterDiscard.Remove(kf);
            kf.Zone = Zone.EncounterDeck;
            Say("모록의 지도자: 칼부림을 찾아 공개합니다.");
            // v3.15.18 — 공개 유사 경로(F, RRG v1.8 p.38 REVEAL): 카드 본문이 "공개"라
            //   직접 ResolveEncounter()로 여는 공개에도 스코프를 열어, 이 공개의 반응이
            //   공개 1~4단계가 끝날 때까지 대기하게 한다. 이미 공개 중이면 중첩돼
            //   바깥 공개가 끝날 때 함께 플러시된다.
            BeginRevealScope();
            try { ResolveEncounter(kf); }
            finally { EndRevealScope(); }
            Shuffle(EncounterDeck);
            Ui.Refresh();
        }

        // ══════════════════════════════════════════════════════ 조우 — 그림자 왕

        /// <summary>[[지배됨]] 하수인 목록(빙의).</summary>
        public List<Card> W64ControlledMinions() =>
            Minions.Where(m => m.AsMinion && HasTrait(m, "Controlled")).ToList();

        /// <summary>36036 그림자 왕 — 지배된 하수인이 있으면 피해를 받지 않는다.</summary>
        public bool W64ShadowKingImmune(Card target) =>
            target != null && target.Def != null && target.Def.Code == "36036" && !IsTextBlanked(target) && W64ControlledMinions().Count > 0;

        /// <summary>36036 그림자 왕 — 공개될 때 빙의를 찾아 공개.</summary>
        public void W64ShadowKingEnter()
        {
            Card pos = EncounterDeck.FirstOrDefault(c => c.Def != null && c.Def.Code == "36038")
                       ?? EncounterDiscard.FirstOrDefault(c => c.Def != null && c.Def.Code == "36038");
            if (pos == null)
            {
                Say("그림자 왕: 빙의를 찾지 못했습니다.");
                Shuffle(EncounterDeck);
                return;
            }
            EncounterDeck.Remove(pos);
            EncounterDiscard.Remove(pos);
            pos.Zone = Zone.EncounterDeck;
            Say("그림자 왕: 빙의를 찾아 공개합니다.");
            // v3.15.18 — 공개 유사 경로(F, RRG v1.8 p.38 REVEAL): 카드 본문이 "공개"라
            //   직접 ResolveEncounter()로 여는 공개에도 스코프를 열어, 이 공개의 반응이
            //   공개 1~4단계가 끝날 때까지 대기하게 한다. 이미 공개 중이면 중첩돼
            //   바깥 공개가 끝날 때 함께 플러시된다.
            BeginRevealScope();
            try { ResolveEncounter(pos); }
            finally { EndRevealScope(); }
            Shuffle(EncounterDeck);
            Ui.Refresh();
        }

        /// <summary>36038 빙의 — 저지가 가장 낮은 동료를 [[지배됨]] 하수인으로. 없으면 쇄도.</summary>
        public void W64AttachPossessed(Card c)
        {
            // 웨이브6 검수 — 대상은 전 플레이어 동료 중 저지가 가장 낮은 동료다.
            var allies = Players.Where(p => p != null && p.Play != null)
                .SelectMany(p => p.Play)
                .Where(a => a.Def != null && a.Def.Kind == CardType.Ally && !MtsCannotHaveEncounterAttached(a) &&
                                        !a.Attachments.Any(x => x.Def != null && x.Def.Code == "36038")).ToList();
            if (allies.Count == 0)
            {
                Say("빙의: 장착할 동료가 없어 쇄도를 얻습니다.");
                ToEncounterDiscard(c);
                Surge("빙의");
                return;
            }
            int low = allies.Min(a => AllyThw(a));
            var pool = allies.Where(a => AllyThw(a) == low).ToList();
            Card ally = pool.Count == 1 ? pool[0] : PickCharacter("빙의 — 장착할 동료", pool, true);
            if (ally == null) { ToEncounterDiscard(c); return; }
            PlayerState controller = Players.FirstOrDefault(p => p != null && p.Play != null && p.Play.Contains(ally)) ?? Active;
            V35TurnAllyIntoMinion(ally, c, "Controlled", controller, "빙의");
            Say("빙의: 장착된 동료는 조종자와 교전합니다.");
            Ui.Refresh();
        }

        /// <summary>빙의가 떨어지면 동료로 되돌린다.</summary>
        public void W64RevertControlledAlly(Card minion)
        {
            if (minion == null || !minion.AsMinion) return;
            Minions.Remove(minion);
            minion.AsMinion = false;
            minion.EngagedWith = null;
            minion.GrantedTraits.Remove("Controlled");
            minion.Zone = Zone.Play;
            PlayerState own = minion.Owner ?? Active;
            minion.MaxHp = minion.Def.Hp + W64AllyHpBonus(minion);
            if (minion.Damage >= minion.MaxHp)
            {
                ResetCard(minion);
                minion.Zone = Zone.Discard;
                own.Discard.Add(minion);
                Say($"{Josa.QIga(minion.Name)} 빙의에서 풀려 격파됩니다.");
                return;
            }
            using (As(own)) { if (!Play.Contains(minion)) Play.Add(minion); }
            Say($"{Josa.QIga(minion.Name)} 빙의에서 풀려 다시 동료가 됩니다.");
            RefreshGrantedTraits();
            Ui.Refresh();
        }

        /// <summary>36037 아스트랄계의 지배자 — 격파될 때 빙의 1장을 버린다.</summary>
        public void W64RulerDefeated()
        {
            Card pos = null;
            foreach (Card m in Minions)
            {
                pos = m.Attachments.FirstOrDefault(a => a.Def != null && a.Def.Code == "36038");
                if (pos != null) break;
            }
            if (pos == null) pos = Play.SelectMany(a => a.Attachments).FirstOrDefault(a => a.Def != null && a.Def.Code == "36038");
            if (pos == null)
            {
                Say("아스트랄계의 지배자: 플레이 영역에 빙의가 없습니다.");
                return;
            }
            Card host = pos.Host;
            DiscardEnemyAttachment(pos);
            if (host != null && host.AsMinion) W64RevertControlledAlly(host);
            Say("아스트랄계의 지배자: 빙의 1장을 버립니다.");
            Ui.Refresh();
        }

        /// <summary>36037 아스트랄계의 지배자 ★부스트 — 지배된 하수인과 교전 중이면 이 카드를 공개.</summary>
        public void W64RulerBoost(Card boost)
        {
            bool engaged = W64ControlledMinions().Any(m => m.EngagedWith == Active);
            if (!engaged) return;
            Say("아스트랄계의 지배자: [[지배됨]] 하수인과 교전 중이라 이 카드를 공개합니다.");
            boost.Zone = Zone.EncounterDeck;
            PutSideScheme(boost, "아스트랄계의 지배자");
            Ui.Refresh();
        }

        /// <summary>36039 아스트랄 공격 — 각 지배된 하수인이 활성화, 없으면 쇄도.</summary>
        public void W64AstralAttack()
        {
            var controlled = W64ControlledMinions();
            if (controlled.Count == 0)
            {
                Say("아스트랄 공격: [[지배됨]] 하수인이 없어 쇄도를 얻습니다.");
                Surge("아스트랄 공격");
                return;
            }
            foreach (Card m in controlled.ToList())
            {
                if (GameEnded) break;
                if (!Minions.Contains(m)) continue;
                Say($"아스트랄 공격: {Josa.Iga(m.Name)} 당신을 상대로 활성화합니다.");
                MinionActivation(m);
            }
            Ui.Refresh();
        }

        /// <summary>36039 아스트랄 공격 ★부스트 — 버린 더미의 그림자 왕 카드를 조우 덱에 섞는다.</summary>
        public void W64AstralBoost()
        {
            var cards = EncounterDiscard.Where(c => c.Def != null && c.Def.Set == "shadow_king").ToList();
            if (cards.Count == 0)
            {
                Say("아스트랄 공격: 버린 더미에 그림자 왕 카드가 없습니다.");
                return;
            }
            foreach (Card c in cards)
            {
                EncounterDiscard.Remove(c);
                ResetCard(c);
                c.Zone = Zone.EncounterDeck;
                EncounterDeck.Add(c);
            }
            Shuffle(EncounterDeck);
            Say($"아스트랄 공격: 버린 더미의 그림자 왕 카드 {cards.Count}장을 조우 덱에 섞어 넣습니다.");
            Ui.Refresh();
        }

        // ══════════════════════════════════════════════════════ 플레이어 카드 훅

        /// <summary>플레이어 페이즈 시작 — 울버린의 치유 인자(히어로 면).</summary>
        public void W64PlayerPhaseBegin()
        {
            if (GameEnded || !IsWolverine || Identity == null) return;
            if (Form != Form.Hero) return;
            if (Identity.Damage <= 0) return;
            // 웨이브6 검수 — 반응이라 선택이다.
            var hp2 = new ChoicePrompt
            {
                Title = "치유 인자",
                Message = "플레이어 단계가 시작됐습니다. 피해 2점을 치료할까요?",
                PreviewCode = "35001a",
                CancelLabel = "넘어간다"
            };
            hp2.Add("반응 사용 — 피해 2 치료");
            if (Choose(hp2) != 0) return;
            int before = Identity.Damage;
            Heal(Identity, 2);
            Say($"치유 인자: 플레이어 단계가 시작되어 피해 {before - Identity.Damage}점을 치료합니다.");
        }

        /// <summary>묵직한 일격(35019) — 기본 공격 난입: [[무기]] 업그레이드 하나를 소진 → 공격 +3.</summary>
        public int W64OfferMeanSwing(int atk)
        {
            if (GameEnded || Form != Form.Hero) return atk;
            // 웨이브6 검수 — 히어로에게 장착된 [[무기]] 업그레이드도 대상이다.
            var weapons = Play.Where(c => c.Def != null && c.Def.Kind == CardType.Upgrade &&
                                          HasTrait(c, "Weapon") && !c.Exhausted && !IsTextBlanked(c)).ToList();
            if (Identity != null)
                weapons.AddRange(Identity.Attachments.Where(c => c.Def != null && c.Def.Kind == CardType.Upgrade &&
                                          HasTrait(c, "Weapon") && !c.Exhausted && !IsTextBlanked(c) && !weapons.Contains(c)));
            if (weapons.Count == 0) return atk;
            Card ev = Hand.FirstOrDefault(c => c.Def != null && c.Def.Code == "35019");
            if (ev == null) return atk;
            int cost = ComputeCost(ev.Def);
            if (!CanAfford(cost)) return atk;
            var p = new ChoicePrompt
            {
                Title = ev.Name,
                Message = "[[무기]] 업그레이드 하나를 소진해 이번 기본 공격에 공격 +3을 줄까요?",
                PreviewCode = "35019",
                Mode = ChoiceMode.Interrupt,
                CancelLabel = "넘어간다"
            };
            p.Add("사용한다 — 공격 +3", ev);
            if (Choose(p) != 0) return atk;
            Card w = weapons.Count == 1 ? weapons[0] : PickCharacter("묵직한 일격 — 소진할 [[무기]]", weapons);
            if (w == null) return atk;
            if (!MtsPayAndDiscard(ev, "묵직한 일격", cost)) return atk;
            w.Exhausted = true;
            Say($"묵직한 일격: {Josa.QEul(w.Name)} 소진해 공격 +3 (공격력 {atk} → {atk + 3})");
            return atk + 3;
        }

        /// <summary>전사의 기술(35016) — 공격 난입: 카운터 1개 제거 → 피해 +1.</summary>
        public int W64OfferWarriorSkill(int amount)
        {
            if (GameEnded) return amount;
            Card skill = Play.FirstOrDefault(c => c.Def != null && c.Def.Code == "35016" &&
                                                  !IsTextBlanked(c) && c.Counters > 0);
            if (skill == null) return amount;
            var p = new ChoicePrompt
            {
                Title = skill.Name,
                Message = $"전사 카운터 1개를 제거해 이번 공격에 피해 1점을 더할까요? (남은 {skill.Counters})",
                PreviewCode = "35016",
                Mode = ChoiceMode.Interrupt,
                CancelLabel = "넘어간다"
            };
            p.Add("사용한다 — 피해 +1");
            if (Choose(p) != 0) return amount;
            skill.Counters -= 1;
            Say($"전사의 기술: 전사 카운터 1개 제거 → 피해 +1 (남은 {skill.Counters})");
            // 웨이브6 검수 — Uses: 마지막 카운터를 제거하면 버린다.
            if (skill.Counters <= 0) DiscardFromPlay(skill, "전사의 기술");
            return amount + 1;
        }

        /// <summary>리더십 스킬(36019) — 동료의 기본 공격·저지에 카운터 1개로 +1.</summary>
        public int W64OfferLeadershipSkill(Card ally, bool attack)
        {
            if (GameEnded || ally == null) return 0;
            int bonus = 0;
            // 구간34 P3 — 다른 플레이어가 조종하는 사본도 각자 제시한다(난입은 조종자가 선택).
            foreach (PlayerState owner in Players.ToList())
            {
                if (owner == null || owner.Play == null) continue;
                foreach (Card skill in owner.Play.Where(c => c.Def != null && c.Def.Code == "36019" &&
                                                      !IsTextBlanked(c) && c.Counters > 0).ToList())
                {
                    var p = new ChoicePrompt
                    {
                        Title = skill.Name,
                        Message = $"리더십 카운터 1개를 제거해 {ally.Name}의 이번 {(attack ? "공격" : "저지")}에 +1을 줄까요? (남은 {skill.Counters})",
                        PreviewCode = "36019",
                        Mode = ChoiceMode.Interrupt,
                        CancelLabel = "넘어간다"
                    };
                    p.Add("사용한다 — +1");
                    if (Choose(p) != 0) continue;
                    skill.Counters -= 1;
                    bonus += 1;
                    Say($"리더십 스킬: {ally.Name}의 이번 {(attack ? "공격" : "저지")} +1 (남은 {skill.Counters})");
                    if (skill.Counters <= 0 && owner.Play.Contains(skill))
                    {
                        owner.Play.Remove(skill);
                        ResetCard(skill);
                        skill.Zone = Zone.Discard;
                        owner.Discard.Add(skill);
                        Say("리더십 스킬: 카운터가 떨어져 버립니다.");
                    }
                }
            }
            return bonus;
        }

        /// <summary>하복(36014) — 강제: 조우 덱 맨 위를 버리고 부스트 아이콘만큼 공격 +·결과 피해 +.</summary>
        public int W64HavokAttack(Card ally, ref int atk, out int extraConseq)
        {
            extraConseq = 0;
            if (ally == null || ally.Def == null || ally.Def.Code != "36014" || IsTextBlanked(ally)) return atk;
            Card top;
            int icons = V192DiscardTopBoost(out top);   // 구간14 재검수 A
            if (top == null) return atk;
            Say($"하복: {Josa.QEul(top.Name)} 버립니다. (부스트 아이콘 {icons})");
            if (icons > 0)
            {
                atk += icons;
                extraConseq = icons;
                Say($"하복: 이번 공격 공격 +{icons}, 결과 피해 +{icons}");
            }
            return atk;
        }

        /// <summary>사일록(35013) — 공격 난입: 사이오닉 카운터 1개 → 혼란 + 피해 1.</summary>
        public int W64OfferPsylocke(Card ally, int atk, Card target)
        {
            if (GameEnded || ally == null || ally.Def == null || ally.Def.Code != "35013") return atk;
            if (ally.Counters <= 0 || target == null || IsTextBlanked(ally)) return atk;
            var p = new ChoicePrompt
            {
                Title = ally.Name,
                Message = $"사이오닉 카운터 1개를 제거해 {Josa.Eul(target.Name)} 혼란 상태로 만들고 피해 1점을 더 줄까요? (남은 {ally.Counters})",
                PreviewCode = "35013",
                Mode = ChoiceMode.Interrupt,
                CancelLabel = "넘어간다"
            };
            p.Add("사용한다 — 혼란 + 피해 1");
            if (Choose(p) != 0) return atk;
            ally.Counters -= 1;
            AddStatus(target, Status.Confused, "혼란");
            Say($"사일록: 사이오닉 카운터 1개 제거 → {target.Name} 혼란 + 피해 1 (남은 {ally.Counters})");
            // 웨이브6 검수 — 피해 1은 공격력에 더하는 게 아니라 별도 피해다(아이언 피스트와 동일).
            DealDamage(target, 1, false, "사일록", true);
            return Enemies.Contains(target) ? atk : 0;
        }

        /// <summary>공격 뒤 결과 피해 보정 — 젠틀(빌런 공격 시 +1).</summary>
        public int W64ConseqBonus(Card ally, Card target)
        {
            if (ally == null || ally.Def == null) return 0;
            if (ally.Def.Code == "36016" && !IsTextBlanked(ally) && target != null && target == Villain) return 1;
            return 0;
        }

        /// <summary>롱샷(35033) — [[정예]]가 아닌 하수인 공격 뒤 조우 덱 맨 위 ★이면 격파.</summary>
        public void W64AfterLongshot(Card ally, Card target)
        {
            if (GameEnded || ally == null || ally.Def == null || ally.Def.Code != "35033") return;
            if (target == null || target.Def == null || target.Def.Kind != CardType.Minion) return;
            if (HasTrait(target, "Elite") || IsTextBlanked(ally)) return;
            // 구간34 E5 — 공격으로 이미 격파됐어도 반응(조우 덱 위 버리기)은 발동한다.
            // 웨이브6 검수 — 반응이라 선택이다.
            var lp = new ChoicePrompt
            {
                Title = ally.Name,
                Message = $"{Josa.Eul(target.Name)} 공격했습니다. 조우 덱 맨 위 카드를 버려 ★ 부스트면 격파할까요?",
                PreviewCode = "35033",
                CancelLabel = "넘어간다"
            };
            lp.Add("반응 사용 — 조우 덱 맨 위 버리기");
            if (Choose(lp) != 0) return;
            Card top = TopEncounter();
            if (top == null) return;
            bool star = HasStarBoostIcon(top.Def);   // 구간14 재검수 A ★ 판정
            ToEncounterDiscard(top);
            Say($"롱샷: {Josa.QEul(top.Name)} 버립니다. (★ 부스트 {(star ? "있음" : "없음")})");
            if (star && Minions.Contains(target))
            {
                Say($"롱샷: ★ 부스트 — {Josa.Eul(target.Name)} 격파합니다.");
                DefeatMinion(target);   // 구간34 A1 — 피해가 아니라 격파 자체
            }
        }

        /// <summary>지휘 본부(35032) — 동료가 저지해 부가 음모를 격파한 뒤, 소진 → 적 하나에 피해 2.</summary>
        public void W64OfferCommandCenter()
        {
            if (GameEnded) return;
            // 웨이브6 검수 — 어느 플레이어의 동료가 격파했든, 지휘 본부 사본마다 제시한다.
            foreach (PlayerState owner in Players.ToList())
            {
                if (owner == null || owner.Play == null) continue;
                foreach (Card cc in owner.Play.Where(c => c.Def != null && c.Def.Code == "35032" &&
                                               !c.Exhausted && !IsTextBlanked(c)).ToList())
                {
                    if (GameEnded) return;
                    using (As(owner))
                    {
                        var p = new ChoicePrompt
                        {
                            Title = cc.Name,
                            Message = "동료가 저지해 부가 음모를 격파했습니다. 지휘 본부를 소진해 적 하나에게 피해 2점을 줄까요?",
                            PreviewCode = "35032",
                            CancelLabel = "넘어간다"
                        };
                        p.Add("소진하고 피해 2");
                        if (Choose(p) != 0) continue;
                        Card t = PickEnemy("지휘 본부 — 피해 2", true, true, true);
                        if (t == null) continue;
                        cc.Exhausted = true;
                        Say($"지휘 본부: {t.Name}에게 피해 2점");
                        Ui.Animate(AnimKind.HeroStrike, t.Uid, "2");
                        DealDamage(t, 2, false, "지휘 본부");
                        Ui.Refresh();
                    }
                }
            }
        }

        /// <summary>격납고(36035) — 동료가 방어하고 살아남으면 소진 → 그 동료를 준비.</summary>
        public void W64OfferHangarBay(Card ally)
        {
            if (GameEnded || ally == null) return;
            if (!Players.Any(p => p != null && p.Play != null && p.Play.Contains(ally))) return;
            // 구간34 P4·A3 — 사본마다 제시하고, 소진 없이 방어했어도 반응 자체는 제시한다.
            foreach (PlayerState owner in Players.ToList())
            {
                if (owner == null || owner.Play == null) continue;
                foreach (Card bay in owner.Play.Where(c => c.Def != null && c.Def.Code == "36035" &&
                                                      !c.Exhausted && !IsTextBlanked(c)).ToList())
                {
                    if (GameEnded) return;
                    var prompt = new ChoicePrompt
                    {
                        Title = bay.Name,
                        Message = $"{Josa.Iga(ally.Name)} 공격을 방어하고 살아남았습니다. 격납고를 소진해 그 동료를 준비시킬까요?",
                        PreviewCode = "36035",
                        CancelLabel = "넘어간다"
                    };
                    prompt.Add("소진하고 준비시킨다");
                    if (Choose(prompt) != 0) continue;
                    bay.Exhausted = true;
                    TryReady(ally, "격납고");
                    Say($"격납고: {Josa.Eul(ally.Name)} 준비시킵니다.");
                    Ui.Refresh();
                    return;   // 준비가 해결됐으면 다른 사본은 더 제시하지 않는다
                }
            }
        }
    }
}
