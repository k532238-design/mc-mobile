using System;
using System.Collections.Generic;
using System.Linq;

namespace MarvelChampionsPC.Engine
{
    /// <summary>
    /// Wave 9 코드 55 — 트릭스터 테이크오버: 인챈트리스 · 거짓의 신 시나리오 + 트릭스터 마법 모듈러.
    /// 카드별 효과는 Wave99Cards.cs, 등록은 Cards/Handlers/Wave99Handlers.cs.
    /// 데이터는 tools/wave9_55_fragment.json 조각으로 병합한다(cards.json 직접 편집 금지 구간).
    ///
    /// 거짓의 신은 원작 단일 그룹 모드(1~4인, 이 엔진은 1~2인)로 구현한다:
    ///  · 거짓의 신 로키(55027a/b)·세계들의 충돌(55028b)은 별도 영역 — 상태값으로 추적하고
    ///    카드 효과의 직접 대상이 되지 않는다(제목 지칭 효과만 닿는다).
    ///  · 포드는 자기 그룹뿐이라 "포드의 그룹" 선택은 자기 그룹으로 확정된다.
    ///  · 아바타 격파 → 분쇄 카운터 5[per_hero] 추가 후 뒤집어 환영 깨뜨리기:
    ///    분쇄 카운터를 모두 제거해 그만큼 거짓의 신 로키에게 피해, 따로 빼 둔
    ///    무작위 아바타와 교체(장착·상태는 옮기고 체력은 새 아바타 최대치로 되돌린다),
    ///    그 뒤 사라지는 허깨비의 시너지 카운터 문장을 해결한다.
    /// </summary>
    public sealed partial class Game
    {
        // ────────────────────────────────────────── 식별

        public bool IsW99EnchantressScenario =>
            Scenario != null && Scenario.Key == "enchantress_villain";

        public bool IsW99GodOfLiesScenario =>
            Scenario != null && Scenario.Key == "god_of_lies";

        public bool W99Expert => Setup != null && Setup.Difficulty == Difficulty.Expert;

        public static bool W99Code(Card c, string code) =>
            c != null && c.Def != null && c.Def.Code == code;

        public static bool W99IsGaze(Card c) =>
            c != null && c.Def != null &&
            (W99Code(c, "55007a") || W99Code(c, "55008a") || W99Code(c, "55009a") ||
             W99Code(c, "55010a") || W99Code(c, "55011a"));

        public static bool W99IsTrance(Card c) =>
            c != null && c.Def != null &&
            (W99Code(c, "55007b") || W99Code(c, "55008b") || W99Code(c, "55009b") ||
             W99Code(c, "55010b") || W99Code(c, "55011b"));

        public static bool W99IsEnchantment(Card c) => W99IsGaze(c) || W99IsTrance(c);

        public static bool W99IsAvatar(Card c) =>
            c != null && c.Def != null &&
            (W99Code(c, "55029a") || W99Code(c, "55030a") || W99Code(c, "55031a") || W99Code(c, "55032a"));

        public static readonly string[] W99AvatarCodes = { "55029a", "55030a", "55031a", "55032a" };
        public static readonly string[] W99SynergyCodes = { "55052", "55053", "55054", "55055" };

        // ────────────────────────────────────────── 상태

        /// <summary>따로 빼 둔 최면의 눈빛(셋업에서 남은 것).</summary>
        public readonly List<Card> W99SetAsideGazes = new List<Card>();
        /// <summary>따로 빼 둔 절망의 미래(55006).</summary>
        public Card W99SetAsideFuture;
        /// <summary>따로 빼 둔 아바타 코드들(플레이 중인 것 제외).</summary>
        public readonly List<string> W99SetAsideAvatars = new List<string>();
        /// <summary>따로 빼 둔 강렬한 집중(스탠다드 셋업).</summary>
        public Card W99SetAsideFocus;
        /// <summary>거짓의 신 로키 누적 피해(최대 20[per_hero]).</summary>
        public int W99LokiDamage;
        /// <summary>거짓의 신 로키가 2면으로 뒤집혔는가.</summary>
        public bool W99LokiFlipped;
        /// <summary>세계들의 충돌 위협(목표 2 — 그룹 1개).</summary>
        public int W99WorldsThreat;
        /// <summary>트릭스터 마법 연결 동료(따로 빼 둠) — 모듈러 사용 시 셋업에서 채운다.</summary>
        public readonly List<Card> W99LinkedAllies = new List<Card>();
        /// <summary>이번 활성화에서 개구쟁이 로키 부스트 배반 판정용 — 마지막 부스트 카드들.</summary>
        public bool W99BoostTreacheryPending;

        public int W99LokiMaxHp => 20 * PlayerCount;
        public int W99LokiRemaining => Math.Max(0, W99LokiMaxHp - W99LokiDamage);

        // ────────────────────────────────────────── 공용 헬퍼

        public bool W99Ask(string title, string message, string previewCode, string yesLabel)
        {
            if (GameEnded) return false;
            var p = new ChoicePrompt
            {
                Title = title, Message = message, PreviewCode = previewCode,
                Mode = ChoiceMode.Interrupt, CancelLabel = "넘어간다",
                PlayerIndex = ActiveIndex,
            };
            p.Add(yesLabel);
            return Choose(p) == 0;
        }

        /// <summary>플레이어의 마법 부여 카드(최면의 눈빛/무아경).</summary>
        public Card W99EnchantmentOf(PlayerState p)
        {
            if (p == null || p.Identity == null) return null;
            return p.Identity.Attachments.FirstOrDefault(c => W99IsEnchantment(c));
        }

        public bool W99IsDefiant(PlayerState p)
        {
            Card e = W99EnchantmentOf(p);
            return e != null && W99IsGaze(e) && !IsTextBlanked(e);
        }

        public bool W99IsEnthralled(PlayerState p)
        {
            Card e = W99EnchantmentOf(p);
            return e != null && W99IsTrance(e) && !IsTextBlanked(e);
        }

        /// <summary>HasTrait 훅 — 마법 부여가 아이덴티티에게 주는 [[저항]]/[[매료된]].</summary>
        public bool W99GrantedTrait(Card c, string trait)
        {
            if (c == null || c.Attachments == null) return false;
            if (string.Equals(trait, "Defiant", StringComparison.OrdinalIgnoreCase))
                return c.Attachments.Any(a => W99IsGaze(a) && !IsTextBlanked(a));
            if (string.Equals(trait, "Enthralled", StringComparison.OrdinalIgnoreCase))
                return c.Attachments.Any(a => W99IsTrance(a) && !IsTextBlanked(a));
            return false;
        }

        /// <summary>
        /// 매력 카운터 배치 — 매료된 플레이어는 메인 음모 강제 난입으로 위협으로 바뀐다.
        /// 최면의 눈빛에 5개 이상 쌓이면 모두 제거하고 뒤집어 무아경 공개될 때를 해결한다.
        /// </summary>
        public void W99PlaceCharm(PlayerState p, int amount, string source)
        {
            if (p == null || amount <= 0 || GameEnded) return;
            Card ench = W99EnchantmentOf(p);
            if (ench == null)
            {
                Say($"{source}: {p.Label}의 플레이 영역에 [[마법 부여]] 카드가 없습니다.");
                return;
            }
            if (W99IsEnthralled(p))
            {
                Say($"{source}: {Josa.Eun(p.Label)} [[매료된]] 상태라 매력 카운터 대신 메인 음모에 위협 {amount}개를 놓습니다.");
                PlaceThreat(MainScheme, amount, source);
                return;
            }
            ench.Counters += amount;
            Say($"{source}: {p.Label}의 최면의 눈빛에 매력 카운터 {amount}개 → {ench.Counters}개");
            Ui.Refresh();
            if (W99IsGaze(ench) && ench.Counters >= 5 && !IsTextBlanked(ench))
                W99FlipGaze(p, ench);
        }

        private void W99FlipGaze(PlayerState p, Card gaze)
        {
            string back = gaze.Def.Code.Substring(0, 5) + "b";
            gaze.Counters = 0;
            gaze.Def = CardDatabase.Get(back);
            gaze.Exhausted = false;
            Say($"{p.Label}의 최면의 눈빛이 뒤집혀 {Josa.QIga(gaze.Name)} 됩니다. 아이덴티티는 [[매료된]] 특성을 얻습니다.");
            Ui.Animate(AnimKind.Banner, null, gaze.Name + "!");
            Ui.Refresh();
            using (As(p)) W99TranceRevealed(gaze);
            RefreshGrantedTraits();
            Ui.Refresh();
        }

        /// <summary>조우 덱·버린 더미에서 조건에 맞는 카드를 찾아 꺼낸다(찾아내기).</summary>
        public Card W99FindEncounter(Func<Card, bool> pred)
        {
            Card c = EncounterDeck.FirstOrDefault(x => x != null && x.Def != null && pred(x));
            if (c != null) { EncounterDeck.Remove(c); return c; }
            c = EncounterDiscard.FirstOrDefault(x => x != null && x.Def != null && pred(x));
            if (c != null) { EncounterDiscard.Remove(c); return c; }
            return null;
        }

        /// <summary>찾은 조우 카드를 Active 플레이어에게 공개한다(종류별 공개 경로).</summary>
        public void W99RevealFound(Card c, string source)
        {
            if (c == null) return;
            Say($"{source}: {Josa.QEul(c.Name)} 찾아 공개합니다.");
            c.Zone = Zone.EncounterDeck;
            EncounterDeck.Insert(0, c);
            RevealEncounterCard(source, Active);
        }

        /// <summary>같은 종류의 자원 2개 소비(사슬에 묶이다·어둠의 홀).</summary>
        public bool W99SpendSameType2(string title, string previewCode)
        {
            var p = new ChoicePrompt
            {
                Title = title, Message = "같은 종류의 자원 2개를 소비하세요. 종류를 고르세요.",
                PreviewCode = previewCode, CancelLabel = "취소", PlayerIndex = ActiveIndex,
            };
            p.Add("[energy] 에너지 2개");
            p.Add("[mental] 정신 2개");
            p.Add("[physical] 육체 2개");
            int pick = Choose(p);
            if (pick < 0 || pick > 2) return false;
            string mix = pick == 0 ? "ee" : pick == 1 ? "mm" : "pp";
            return W93SpendMix(mix, title, previewCode);
        }

        /// <summary>조우 덱 맨 위를 버리고 배반이었는지 돌려준다.</summary>
        public bool W99DiscardTopEncounterIsTreachery(string source)
        {
            Card top = TopEncounter();
            if (top == null) return false;
            EncounterDeck.Remove(top);
            bool treachery = top.Def.Kind == CardType.Treachery;
            Say($"{source}: 조우 덱 맨 위 {Josa.QEul(top.Name)} 버립니다." + (treachery ? " (배반)" : ""));
            ToEncounterDiscard(top);
            return treachery;
        }

        /// <summary>뒷면 조우 카드로 주기(쇄도와 같은 뒷면 경로).</summary>
        public void W99GiveFacedown(Card c, PlayerState p, string source)
        {
            if (c == null || p == null) return;
            ResetCard(c);
            c.Zone = Zone.SetAside;
            c.FaceDown = true;
            W97DealFacedownEncounter(p, c);
            Say($"{source}: {Josa.QEul(c.Name)} {p.Label}에게 뒷면 조우 카드로 줍니다.");
            Ui.Refresh();
        }

        // ────────────────────────────────────────── 셋업

        public void RunW99ScenarioSetup()
        {
            if (Scenario == null || GameEnded) return;
            W99SetupLinkedAllies();
            if (IsW99EnchantressScenario) W99EnchantressSetup();
            else if (IsW99GodOfLiesScenario) W99GodOfLiesSetup();
            Ui.Refresh();
        }

        /// <summary>트릭스터 마법 모듈러가 조우 덱에 있으면 연결 동료 4명을 따로 빼 둔다.</summary>
        private void W99SetupLinkedAllies()
        {
            W99LinkedAllies.Clear();
            bool usesModule = EncounterDeck.Any(c => c != null && c.Def != null && c.Def.Set == "trickster_magic") ||
                              Minions.Any(m => m.Def != null && m.Def.Set == "trickster_magic");
            if (!usesModule) return;
            foreach (string code in new[] { "55063", "55064", "55065", "55066" })
            {
                Card ally = NewCard(code);
                ally.Zone = Zone.SetAside;
                W99LinkedAllies.Add(ally);
            }
            Say("트릭스터 마법: 연결 동료 4명(업소빙 맨·타이타니아·휠윈드·즈작스)을 따로 빼 둡니다.");
        }

        private void W99EnchantressSetup()
        {
            W99SetAsideFuture = NewCard("55006");
            W99SetAsideFuture.Zone = Zone.SetAside;
            var gazes = new List<Card>();
            for (int i = 7; i <= 11; i++)
            {
                Card g = NewCard($"550{i:00}a");
                g.Zone = Zone.SetAside;
                gazes.Add(g);
            }
            Shuffle(gazes);
            W99SetAsideGazes.Clear();
            foreach (PlayerState p in LivingPlayersFromFirst())
            {
                if (gazes.Count == 0) break;
                Card g = gazes[0];
                gazes.RemoveAt(0);
                g.Zone = Zone.Play;
                g.Host = p.Identity;
                g.Owner = p;
                g.Counters = 0;
                p.Identity.Attachments.Add(g);
                Say($"셋업: 무작위 최면의 눈빛 1장을 {p.Label}의 아이덴티티에게 장착합니다. (뒷면은 볼 수 없습니다)");
            }
            W99SetAsideGazes.AddRange(gazes);
            Say("셋업: 절망의 미래와 남은 최면의 눈빛을 따로 빼 둡니다.");
            RefreshGrantedTraits();
        }

        private void W99GodOfLiesSetup()
        {
            W99LokiDamage = 0;
            W99LokiFlipped = false;
            W99WorldsThreat = 0;
            // 무작위 아바타로 빌런을 교체한다(데이터 기본값 55029a 자리).
            var pool = W99AvatarCodes.ToList();
            string first = pool[Rng.Next(pool.Count)];
            pool.Remove(first);
            W99SetAsideAvatars.Clear();
            W99SetAsideAvatars.AddRange(pool);
            if (Villain != null)
            {
                Villain.Def = CardDatabase.Get(first);
                Villain.MaxHp = Villain.Def.Hp * PlayerCount;
                Villain.Damage = 0;
                Villain.Counters = 0;
                Say($"셋업: 무작위 [[로키의 화신]] 빌런 {Josa.QIga(Villain.Name)} 플레이에 들어옵니다. 다른 아바타와 환영 깨뜨리기 카드는 따로 빼 둡니다.");
            }
            foreach (string code in W99SynergyCodes)
            {
                Card env = NewCard(code);
                env.Zone = Zone.Play;
                env.Counters = 0;
                if (!Play.Contains(env)) Play.Add(env);
            }
            Say("셋업: [[시너지]] 환경 4장을 플레이에 놓습니다.");
            W99SetAsideFocus = NewCard("55034a");
            W99SetAsideFocus.Zone = Zone.SetAside;
            if (W99Expert) W99AttachFocus(false);
            else Say("셋업: 스탠다드 모드라 강렬한 집중을 따로 빼 둡니다.");
            Say($"거짓의 신 로키(체력 {W99LokiMaxHp})와 세계들의 충돌(목표 위협 2)은 별도 영역에 있습니다.");
        }

        /// <summary>강렬한 집중을 아바타에게 장착한다(전문가 셋업·로키 뒤집힘).</summary>
        public void W99AttachFocus(bool revealed)
        {
            Card focus = W99SetAsideFocus ?? AllPlay.FirstOrDefault(c => W99Code(c, "55034a") || W99Code(c, "55034b"));
            if (focus == null || Villain == null) return;
            W99SetAsideFocus = null;
            focus.Zone = Zone.Play;
            focus.Host = Villain;
            if (!Villain.Attachments.Contains(focus)) Villain.Attachments.Add(focus);
            // 구간54 E6 — 전문가 셋업 장착 직후에도 +2[per_hero] 체력이 반영돼야 한다
            // (표준 뒤집기 경로만 MaxHp를 다시 잡고 있었다).
            Villain.MaxHp = W99AvatarMaxHp();
            Say($"{Josa.QIga(focus.Name)} [[로키의 화신]] 빌런에게 장착됩니다.");
            if (revealed) W99FocusRevealed(focus);
            Ui.Refresh();
        }

        public Card W99FocusInPlay =>
            Villain == null ? null : Villain.Attachments.FirstOrDefault(c => W99Code(c, "55034a") || W99Code(c, "55034b"));

        /// <summary>아바타 최대 체력 — 인쇄 15[per_hero] + 집중 보정.</summary>
        public int W99AvatarMaxHp()
        {
            int hp = 15 * PlayerCount;
            Card f = W99FocusInPlay;
            if (f != null && !IsTextBlanked(f)) hp += (W99Code(f, "55034b") ? 3 : 2) * PlayerCount;
            return hp;
        }

        // ────────────────────────────────────────── 인챈트리스 공용

        /// <summary>절망의 미래가 플레이에 있는가(확고·피해 불가).</summary>
        public Card W99FutureInPlay => SideSchemes.FirstOrDefault(c => W99Code(c, "55006") && !IsTextBlanked(c));

        /// <summary>빌런이 확고를 얻는가 — 절망의 미래 · 트릭스터 탱고 · 왕관(전문가) · 어둠의 홀.</summary>
        public bool W99VillainStalwart(Card c)
        {
            if (c == null || c != Villain) return false;
            if (W99FutureInPlay != null) return true;
            if (SideSchemes.Any(s => W99Code(s, "55060") && !IsTextBlanked(s))) return true;
            if (W99Expert && Villain.Attachments.Any(a => W99Code(a, "55016") && !IsTextBlanked(a))) return true;
            if (Villain.Attachments.Any(a => W99Code(a, "55036") && !IsTextBlanked(a))) return true;
            return false;
        }

        /// <summary>집중이 붙은 아바타는 침착을 얻는다.</summary>
        public bool W99IsSteady(Card c)
        {
            return c != null && c == Villain && W99FocusInPlay != null && !IsTextBlanked(W99FocusInPlay);
        }

        /// <summary>인챈트리스 피해 불가(절망의 미래).</summary>
        public bool W99DamageImmune(Card target)
        {
            return target != null && target == Villain && IsW99EnchantressScenario && W99FutureInPlay != null;
        }

        /// <summary>
        /// 적 공격 뒤 강제 반응 — 인챈트리스(공격받은 플레이어) · 매료된 졸개 · 휠윈드(부가 음모마다 간접 1).
        /// VillainPhase 공격 종료 지점에서 부른다. Active = 공격받은 플레이어.
        /// </summary>
        public void W99AfterEnemyAttack(Card attacker)
        {
            if (attacker == null || GameEnded) return;
            if (attacker == Villain && IsW99EnchantressScenario && !IsTextBlanked(Villain))
                W99PlaceCharm(Active, 1, "인챈트리스");
            if (W99Code(attacker, "55017") && !IsTextBlanked(attacker))
                W99PlaceCharm(Active, 1, "매료된 졸개");
            int wheelSide = VisibleSideSchemes().Count; // 구간11 재검수 B: 3B 제외
            if (W99Code(attacker, "55058") && !IsTextBlanked(attacker) && wheelSide > 0)
            {
                Say($"휠윈드: 플레이에 있는 부가 음모 {wheelSide}장만큼 간접 피해 {wheelSide}점을 받습니다.");
                AssignDamage(wheelSide, "휠윈드");
            }
            if (W99Code(attacker, "55039") && !IsTextBlanked(attacker))
            {
                Card top = TopEncounter();
                if (top != null && top.Def.Kind == CardType.Treachery)
                {
                    EncounterDeck.Remove(top);
                    W99GiveFacedown(top, Active, "말레키스");
                }
                else if (top != null)
                {
                    EncounterDeck.Remove(top);
                    Say($"말레키스: 조우 덱 맨 위 {Josa.QEul(top.Name)} 버립니다.");
                    ToEncounterDiscard(top);
                }
            }
        }

        /// <summary>인챈트리스가 책략을 쓴 뒤 — 왕관 강제 반응. Active = 책략 대상 플레이어.</summary>
        public void W99AfterVillainSchemes()
        {
            if (GameEnded || Villain == null) return;
            if (Villain.Attachments.Any(a => W99Code(a, "55016") && !IsTextBlanked(a)))
                W99PlaceCharm(Active, 1, "인챈트리스의 왕관");
        }

        /// <summary>캐릭터가 라우페이를 공격한 뒤 — 조우 덱 맨 위가 배반이면 공격자 기절.</summary>
        public void W99AfterAttackingLaufey(Card attacker, Card target)
        {
            if (GameEnded || attacker == null || !W99Code(target, "55044") || IsTextBlanked(target)) return;
            if (W99DiscardTopEncounterIsTreachery("라우페이"))
            {
                Say($"라우페이: 공격한 {Josa.QEul(attacker.Name)} 기절시킵니다.");
                AddStatus(attacker, Status.Stunned, "라우페이");
            }
        }

        /// <summary>플레이어가 인챈트리스에게 피해를 입힌 뒤 — 울릭이 그 플레이어를 공격한다.</summary>
        public void W99AfterVillainDamaged(Card target, int dealt)
        {
            if (GameEnded || dealt <= 0 || target == null || target != Villain) return;
            if (!IsW99EnchantressScenario) return;
            Card ulik = Minions.FirstOrDefault(m => W99Code(m, "55020") && !IsTextBlanked(m));
            if (ulik == null) return;
            PlayerState credit = CurrentDefeatCredit() ?? Active;
            Say("울릭: 인챈트리스에게 피해를 입힌 플레이어를 공격합니다.");
            using (As(credit)) MinionAttack(ulik, false, false);
        }

        // ────────────────────────────────────────── 강제 행동(플레이어 페이즈 종료 전)

        /// <summary>
        /// 강제 행동 카드(무아경·[[매혹]] 장착물)가 준비 상태로 남아 있으면
        /// 플레이어 페이즈를 끝낼 수 없다 — 선 플레이어 순서로 전부 수행시킨다.
        /// EndOfPlayerPhase 맨 앞에서 부른다.
        /// </summary>
        public void W99ResolveForcedActions()
        {
            if (GameEnded) return;
            foreach (PlayerState p in LivingPlayersFromFirst())
            {
                if (GameEnded) return;
                var forced = new List<Card>();
                Card ench = W99EnchantmentOf(p);
                if (ench != null && W99IsTrance(ench) && !ench.Exhausted && !IsTextBlanked(ench)) forced.Add(ench);
                if (p.Identity != null)
                    forced.AddRange(p.Identity.Attachments.Where(a =>
                        (W99Code(a, "55012") || W99Code(a, "55013") || W99Code(a, "55014")) &&
                        !a.Exhausted && !IsTextBlanked(a)));
                foreach (Card c in forced)
                {
                    if (GameEnded || c.Exhausted) continue;
                    Say($"강제 행동: {Josa.Eun(p.Label)} '{c.Name}'의 강제 행동을 수행해야 합니다.");
                    using (As(p)) W99ForcedAction(c);
                }
            }
        }

        // ────────────────────────────────────────── 거짓의 신 공용

        public void W99PlaceShatter(int amount, string source)
        {
            if (Villain == null || amount <= 0 || GameEnded || !IsW99GodOfLiesScenario) return;
            Villain.Counters += amount;
            Say($"{source}: [[로키의 화신]] 빌런에게 분쇄 카운터 {amount}개 → {Villain.Counters}개");
            Ui.Refresh();
        }

        public Card W99SynergyEnv(string code) =>
            AllPlay.FirstOrDefault(c => W99Code(c, code));

        /// <summary>시너지 카운터 배치 — 환경마다 최대 1[per_hero].</summary>
        public void W99PlaceSynergy(string code, int amount, string source)
        {
            Card env = W99SynergyEnv(code);
            if (env == null || amount <= 0) return;
            int max = PlayerCount;
            int real = Math.Min(amount, Math.Max(0, max - env.Counters));
            env.Counters += real;
            Say($"{source}: '{env.Name}'에 시너지 카운터 {real}개 → {env.Counters}/{max}");
            Ui.Refresh();
        }

        /// <summary>시너지 환경 1장을 골라 카운터 1개(맨고그·세계들 사이의 문).</summary>
        public void W99PlaceSynergyChoice(string source)
        {
            var envs = W99SynergyCodes.Select(W99SynergyEnv).Where(e => e != null).ToList();
            if (envs.Count == 0) return;
            Card pick = envs.Count == 1 ? envs[0]
                : PickCharacter(source + " — 시너지 카운터를 놓을 환경", envs, true) ?? envs[0];
            W99PlaceSynergy(pick.Def.Code, 1, source);
        }

        /// <summary>
        /// 아바타 격파 난입 — 분쇄 5[per_hero] 추가, 뒤집어 환영 깨뜨리기,
        /// 무작위 아바타와 교체, 허깨비 시너지 문장. VillainDefeated 맨 앞에서 부른다.
        /// </summary>
        public bool W99AvatarDefeatIntercept()
        {
            if (!IsW99GodOfLiesScenario || Villain == null || !W99IsAvatar(Villain)) return false;
            string figmentCode = Villain.Def.Code.Substring(0, 5) + "b";
            Villain.Counters += 5 * PlayerCount;
            int shatter = Villain.Counters;
            Villain.Counters = 0;
            Say($"{Josa.QIga(Villain.Name)} 격파되려고 합니다 — 분쇄 카운터 {5 * PlayerCount}개를 놓고 사라지는 허깨비로 뒤집습니다. 환영을 깨뜨립니다!");
            // 1단계: 분쇄 카운터를 모두 제거해 그만큼 거짓의 신 로키에게 피해.
            W99DamageLoki(shatter);
            if (GameEnded) return true;
            // 2단계: 따로 빼 둔 무작위 아바타와 교체(장착·상태 유지, 체력 회복).
            string oldCode = Villain.Def.Code;
            if (W99SetAsideAvatars.Count > 0)
            {
                string next = W99SetAsideAvatars[Rng.Next(W99SetAsideAvatars.Count)];
                W99SetAsideAvatars.Remove(next);
                W99SetAsideAvatars.Add(oldCode);
                Villain.Def = CardDatabase.Get(next);
            }
            Villain.MaxHp = W99AvatarMaxHp();
            Villain.Damage = 0;
            Villain.Exhausted = false;
            Say($"새 [[로키의 화신]] 빌런 {Josa.QIga(Villain.Name)} 플레이에 들어옵니다. (체력 {Villain.MaxHp})");
            // 3단계: 사라지는 허깨비 두 번째 문장 — 지정 환경에 플레이어 수만큼 시너지.
            string envCode = figmentCode == "55029b" ? "55055" :
                             figmentCode == "55030b" ? "55054" :
                             figmentCode == "55031b" ? "55052" : "55053";
            W99PlaceSynergy(envCode, PlayerCount, "사라지는 허깨비");
            Ui.Refresh();
            return true;
        }

        /// <summary>거짓의 신 로키에게 피해 — 절반 이하에서 뒤집히고, 0이면 승리.</summary>
        public void W99DamageLoki(int amount)
        {
            if (amount <= 0 || GameEnded) return;
            W99LokiDamage += amount;
            Say($"거짓의 신 로키가 피해 {amount}점을 받습니다. (남은 체력 {W99LokiRemaining}/{W99LokiMaxHp})");
            if (W99LokiRemaining <= 0)
            {
                Win("거짓의 신 로키가 격파되었습니다. 모든 플레이어가 승리합니다!");
                return;
            }
            if (!W99LokiFlipped && W99LokiRemaining <= 10 * PlayerCount)
            {
                W99LokiFlipped = true;
                Say("거짓의 신 로키의 남은 체력이 절반 이하가 되어 뒤집힙니다!");
                if (W99Expert)
                {
                    Card focus = W99FocusInPlay;
                    if (focus != null && W99Code(focus, "55034a"))
                    {
                        focus.Def = CardDatabase.Get("55034b");
                        if (Villain != null) Villain.MaxHp = W99AvatarMaxHp();
                        Say("전문가 모드: 강렬한 집중이 완전한 집중 면으로 뒤집힙니다.");
                        W99FocusRevealed(focus);
                    }
                }
                else
                {
                    W99AttachFocus(true);
                    if (Villain != null) Villain.MaxHp = W99AvatarMaxHp();
                }
            }
            Ui.Refresh();
        }

        /// <summary>세계들의 충돌에 위협 — 목표 2에 닿으면 패배.</summary>
        public void W99PlaceWorldsThreat(string source)
        {
            if (GameEnded) return;
            W99WorldsThreat += 1;
            Say($"{source}: 세계들의 충돌에 위협 1개 → {W99WorldsThreat}/2");
            if (W99WorldsThreat >= 2)
                Lose("세계들의 충돌이 완료되었습니다.");
            Ui.Refresh();
        }

        /// <summary>
        /// 장난과 소동 완료 난입 — 위협을 모두 제거하고 세계들의 충돌에 1개.
        /// AdvanceMainScheme 맨 앞에서 부른다.
        /// </summary>
        public bool W99MischiefCompletedInterrupt()
        {
            if (!IsW99GodOfLiesScenario || MainScheme == null || !W99Code(MainScheme, "55033b")) return false;
            Threat = 0;
            Say("장난과 소동이 완료되려고 합니다 — 모든 위협을 제거하고 대신 세계들의 충돌에 위협 1개를 놓습니다.");
            W99PlaceWorldsThreat("장난과 소동");
            Ui.Refresh();
            return true;
        }

        /// <summary>
        /// 아이덴티티 격파 난입(장난과 소동) — 일상으로 바꾸고 체력 1, 세계들의 충돌 +1.
        /// 아이덴티티 격파 판정 지점에서 부른다. 처리했으면 true.
        /// </summary>
        public bool W99IdentityDefeatIntercept(PlayerState p)
        {
            if (!IsW99GodOfLiesScenario || p == null || p.Identity == null || GameEnded) return false;
            p.Form = Form.AlterEgo;
            p.Identity.Damage = Math.Max(0, p.Identity.MaxHp - 1);
            Say($"장난과 소동: {p.Label}의 아이덴티티가 격파되는 대신 일상 형태로 바뀌고 체력이 1이 됩니다.");
            W99PlaceWorldsThreat("장난과 소동");
            Ui.Refresh();
            return true;
        }

        /// <summary>아바타 교체(이야기와 거짓말) — 피해·장착·상태·카운터 유지.</summary>
        public void W99SwapAvatar(string source)
        {
            if (Villain == null || W99SetAsideAvatars.Count == 0) return;
            string oldCode = Villain.Def.Code;
            string next = W99SetAsideAvatars[Rng.Next(W99SetAsideAvatars.Count)];
            W99SetAsideAvatars.Remove(next);
            W99SetAsideAvatars.Add(oldCode);
            Villain.Def = CardDatabase.Get(next);
            Villain.MaxHp = W99AvatarMaxHp();
            if (Villain.Damage >= Villain.MaxHp) Villain.Damage = Villain.MaxHp - 1;
            Say($"{source}: [[로키의 화신]] 빌런이 {Josa.QEuro(Villain.Name)} 교체됩니다. (피해·장착·상태·카운터 유지)");
            Ui.Refresh();
        }

        /// <summary>배반 해결 뒤 — 악동/사기꾼 로키 강제 반응 + 어둠의 홀 히어로 반응 제시.</summary>
        public void W99AfterTreacheryResolved(PlayerState revealer)
        {
            if (GameEnded || !IsW99GodOfLiesScenario || Villain == null || IsTextBlanked(Villain)) return;
            PlayerState p = revealer ?? Active;
            if (W99Code(Villain, "55030a"))
            {
                Say("악동 로키: 배반 카드를 해결한 뒤 메인 음모에 위협 1개와 부가 음모에 위협 1개를 놓습니다.");
                PlaceThreat(MainScheme, 1, "악동 로키");
                var sideSchemes = VisibleSideSchemes();
                if (sideSchemes.Count > 0)
                {
                    Card scheme = sideSchemes.Count == 1 ? sideSchemes[0]
                        : PickCharacter("악동 로키 — 위협을 놓을 부가 음모", sideSchemes, true) ?? sideSchemes[0];
                    PlaceThreat(scheme, 1, "악동 로키");
                }
            }
            else if (W99Code(Villain, "55031a"))
            {
                Say("사기꾼 로키: 배반 카드를 해결한 뒤 아이덴티티에게 피해 1점과 동료 1명에게 피해 1점을 입힙니다.");
                using (As(p))
                {
                    DealDamage(p.Identity, 1, false, "사기꾼 로키");
                    var allies = p.Play.Where(c => c.Def != null && c.Def.Kind == CardType.Ally).ToList();
                    if (allies.Count > 0 && !GameEnded)
                    {
                        Card ally = allies.Count == 1 ? allies[0]
                            : PickCharacter("사기꾼 로키 — 피해 1점을 입힐 동료", allies, true) ?? allies[0];
                        DealDamage(ally, 1, false, "사기꾼 로키");
                    }
                }
            }
            Card scepter = Villain.Attachments.FirstOrDefault(a => W99Code(a, "55036") && !IsTextBlanked(a));
            if (scepter != null && !GameEnded)
            {
                using (As(p))
                {
                    if (p.Form == Form.Hero && W99Ask("어둠의 홀",
                        "히어로 반응: 같은 종류의 자원 2개를 소비해 어둠의 홀을 버리겠습니까?",
                        "55036", "자원 2개를 내고 버린다"))
                    {
                        if (W99SpendSameType2("어둠의 홀", "55036"))
                        {
                            Villain.Attachments.Remove(scepter);
                            scepter.Host = null;
                            ResetCard(scepter);
                            ToEncounterDiscard(scepter);
                            Say("어둠의 홀을 버립니다.");
                        }
                    }
                }
            }
            Ui.Refresh();
        }

        /// <summary>비참한 로키 활성화 난입 — 조우 덱 맨 위가 배반이면 이번 활성화 책략/공격 +1.</summary>
        public int W99WretchActivationBonus(Card attacker)
        {
            if (attacker == null || attacker != Villain || !W99Code(Villain, "55032a") || IsTextBlanked(Villain))
                return 0;
            return W99DiscardTopEncounterIsTreachery("비참한 로키") ? 1 : 0;
        }

        /// <summary>그렌델 공격 난입 — 조우 덱 맨 위 3장 중 배반 수만큼 공격 +1.</summary>
        public int W99GrendellAttackBonus(Card attacker)
        {
            if (!W99Code(attacker, "55038") || IsTextBlanked(attacker)) return 0;
            int bonus = 0;
            for (int i = 0; i < 3; i++)
                if (W99DiscardTopEncounterIsTreachery("그렌델")) bonus++;
            if (bonus > 0) Say($"그렌델: 버려진 배반 {bonus}장만큼 이번 공격에서 공격력 +{bonus}을 얻습니다.");
            return bonus;
        }

        /// <summary>업소빙 맨 하수인 공격력 보정 — 교전 상대가 조종하는 최고 비용 카드만큼.</summary>
        public int W99MinionAtkBonus(Card minion)
        {
            if (!W99Code(minion, "55056") || IsTextBlanked(minion)) return 0;
            PlayerState p = minion.EngagedWith ?? Active;
            if (p == null) return 0;
            int best = 0;
            foreach (Card c in p.Play)
                if (c.Def != null && c.Def.Cost > best) best = c.Def.Cost;
            if (p.Identity != null)
                foreach (Card c in p.Identity.Attachments)
                    if (c.Def != null && c.Def.Cost > best) best = c.Def.Cost;
            return best;
        }

        /// <summary>타이타니아 하수인 공격은 초과 피해 이전을 얻는다. 트릭스터 탱고 부스트도 마찬가지.</summary>
        public bool W99AttackOverkill(Card enemy)
        {
            if (W99Code(enemy, "55057") && !IsTextBlanked(enemy)) return true;
            // 트릭스터 탱고(55060) ★부스트: 이번 공격은 압살을 얻는다(부스트 카드로 직접 판정).
            // 구간54 E12 — 부스트 능력이 취소됐으면 압살도 없다(다른 ★부스트 압살과 동일).
            if (enemy == Villain && BoostCards.Any(b => W99Code(b, "55060") && !BoostAbilityCanceled(b))) return true;
            return false;
        }

        /// <summary>신드르 공격은 간접 피해다.</summary>
        public bool W99AttackIsIndirect(Card attacker) =>
            W99Code(attacker, "55019") && !IsTextBlanked(attacker);

        // ────────────────────────────────────────── 시너지 환경 난입 제시

        /// <summary>아군 공격 난입 — 위압적인 힘(+4 피해). 공격 피해 확정 전에 부른다.</summary>
        public int W99OfferDomineeringForce()
        {
            Card env = W99SynergyEnv("55052");
            if (env == null || env.Counters <= 0 || IsTextBlanked(env) || GameEnded) return 0;
            if (!W99Ask("위압적인 힘", "난입: 시너지 카운터 1개를 제거해 이 공격이 피해 4점을 추가로 입히게 하겠습니까?",
                    "55052", "카운터를 제거한다 (+4 피해)")) return 0;
            env.Counters--;
            Say("위압적인 힘: 시너지 카운터 1개를 제거해 공격 피해 +4.");
            Ui.Refresh();
            return 4;
        }

        /// <summary>아군 저지 난입 — 거세지는 저항(위협 4개 추가 제거).</summary>
        public int W99OfferMountingResistance()
        {
            Card env = W99SynergyEnv("55054");
            if (env == null || env.Counters <= 0 || IsTextBlanked(env) || GameEnded) return 0;
            if (!W99Ask("거세지는 저항", "난입: 시너지 카운터 1개를 제거해 이 저지가 위협 4개를 추가로 제거하게 하겠습니까?",
                    "55054", "카운터를 제거한다 (+4 위협 제거)")) return 0;
            env.Counters--;
            Say("거세지는 저항: 시너지 카운터 1개를 제거해 위협 제거 +4.");
            Ui.Refresh();
            return 4;
        }

        /// <summary>구간54 A1 — 어둠의 홀(55036)이 아바타에게 붙어 있으면 배반은 취소할 수 없다.</summary>
        public bool W99TreacheriesCannotBeCanceled() =>
            Villain != null && Villain.Attachments.Any(a => W99Code(a, "55036") && !IsTextBlanked(a));

        // 구간54 A5 — 시너지 환경 난입은 기본 공격/저지·동료 공격/저지뿐 아니라
        // [[공격]]/[[저지]] 이벤트와 (attack)/(thwart) 라벨 능력에도 붙는다.
        // 기본·동료 경로는 PlayerActions/W99Ally*Bonus에서 이미 제시하므로, 여기서는
        // 라벨이 있는 이벤트·능력 해결 중의 첫 피해/위협 제거에만 한 번 제시한다.
        private readonly HashSet<Card> _w99SynergyAttackDone = new HashSet<Card>();
        private readonly HashSet<Card> _w99SynergyThwartDone = new HashSet<Card>();
        private readonly HashSet<int> _w99SynergyAttackScopes = new HashSet<int>();
        private readonly HashSet<int> _w99SynergyThwartScopes = new HashSet<int>();

        /// <summary>공격 이벤트/능력의 첫 적 피해에 위압적인 힘(+4)을 제시한다.</summary>
        public int W99SynergyAttackEventBonus(Card target, int amount, string source)
        {
            if (target == null || amount <= 0 || GameEnded || InEncounterEffect) return 0;
            if (!Enemies.Contains(target)) return 0;
            if (source != null && source.Contains("압살")) return 0;
            bool labeled = (ResolvingEventCard != null &&
                            DefHasAbilityLabel(ResolvingEventCard.Def, "Attack")) ||
                           CurrentAbilityIsAttack;
            if (!labeled) return 0;
            Card env = W99SynergyEnv("55052");
            if (env == null || env.Counters <= 0 || IsTextBlanked(env)) return 0;
            if (ResolvingEventCard != null)
            {
                if (_w99SynergyAttackDone.Contains(ResolvingEventCard)) return 0;
                _w99SynergyAttackDone.Add(ResolvingEventCard);
            }
            else
            {
                int scope = CurrentEffectScopeId;
                if (scope <= 0 || _w99SynergyAttackScopes.Contains(scope)) return 0;
                _w99SynergyAttackScopes.Add(scope);
            }
            return W99OfferDomineeringForce();
        }

        /// <summary>저지 이벤트/능력의 첫 위협 제거에 거세지는 저항(+4)을 제시한다.</summary>
        public int W99SynergyThwartEventBonus(Card scheme, int amount)
        {
            if (scheme == null || amount <= 0 || GameEnded || InEncounterEffect) return 0;
            if (SchemeThreatOf(scheme) <= 0) return 0;
            bool labeled = (ResolvingEventCard != null &&
                            DefHasAbilityLabel(ResolvingEventCard.Def, "Thwart")) ||
                           CurrentAbilityIsThwart;
            if (!labeled) return 0;
            Card env = W99SynergyEnv("55054");
            if (env == null || env.Counters <= 0 || IsTextBlanked(env)) return 0;
            if (ResolvingEventCard != null)
            {
                if (_w99SynergyThwartDone.Contains(ResolvingEventCard)) return 0;
                _w99SynergyThwartDone.Add(ResolvingEventCard);
            }
            else
            {
                int scope = CurrentEffectScopeId;
                if (scope <= 0 || _w99SynergyThwartScopes.Contains(scope)) return 0;
                _w99SynergyThwartScopes.Add(scope);
            }
            return W99OfferMountingResistance();
        }

        /// <summary>아이덴티티 피해 난입 — 위장 후퇴(피해 4점 방지). 방지량을 돌려준다.</summary>
        public int W99OfferFeignedRetreat(Card target, int amount)
        {
            if (target == null || amount <= 0 || GameEnded) return 0;
            if (!Players.Any(p => p != null && p.Identity == target)) return 0;
            Card env = W99SynergyEnv("55053");
            if (env == null || env.Counters <= 0 || IsTextBlanked(env)) return 0;
            if (!W99Ask("위장 후퇴", $"난입: 시너지 카운터 1개를 제거해 아이덴티티 피해 {amount}점 중 4점을 방지하겠습니까?",
                    "55053", "카운터를 제거한다 (4점 방지)")) return 0;
            env.Counters--;
            int prevented = Math.Min(4, amount);
            Say($"위장 후퇴: 시너지 카운터 1개를 제거해 피해 {prevented}점을 방지합니다.");
            Ui.Refresh();
            return prevented;
        }
        /// <summary>개구쟁이 로키(55029a) 강제 반응 — 구간54 E1~E3.
        /// 원문: 활성화 중 부스트 카드를 해결한 뒤 그 카드가 배반이면, 그 카드를
        /// 자신에게 뒷면 조우 카드로 주거나 아무 종류의 자원 1개를 소비한다.
        /// ResolveBoostEffects가 부스트 카드를 버리고 목록을 비우므로, 호출처가
        /// 해결 전에 찍어 둔 목록(resolvedBoosts)을 넘겨야 한다. 배반 부스트가
        /// 여러 장이면 장마다 강제 반응이 한 번씩이다.</summary>
        public void W99RascalBoostCheck(List<Card> resolvedBoosts = null)
        {
            if (!IsW99GodOfLiesScenario || GameEnded || Villain == null || Villain.Def == null) return;
            if (Villain.Def.Code != "55029a" || IsTextBlanked(Villain)) return;
            var treacheries = (resolvedBoosts ?? BoostCards)
                .Where(b => b != null && b.Def != null && b.Def.Kind == CardType.Treachery)
                .Distinct().ToList();
            foreach (Card treachery in treacheries)
            {
                if (GameEnded || Villain == null || Villain.Def.Code != "55029a" || IsTextBlanked(Villain)) return;
                var q = new ChoicePrompt
                {
                    Title = "개구쟁이 로키",
                    Message = $"부스트 카드 '{treachery.Name}'은(는) 배반입니다. 그 카드를 뒷면 조우 카드로 받거나 아무 종류의 자원 1개를 소비하세요.",
                    PreviewCode = "55029a", PlayerIndex = Active.Index,
                    Cancelable = false, CancelLabel = null,   // 강제 반응 — 둘 중 하나를 반드시 고른다
                };
                bool canPay = BuildPaymentOptions(null).Count > 0;
                q.Add("그 카드를 뒷면 조우 카드로 받기");
                q.Add("아무 종류의 자원 1개 소비", null, canPay ? null : "소비할 자원이 없습니다", canPay);
                int pick = Choose(q);
                if (pick == 1 && canPay)
                {
                    // 이미 소비 분기를 골랐으므로 결제 취소로 강제 반응을 피할 수 없다.
                    var req = new PaymentRequest
                    {
                        Title = "개구쟁이 로키",
                        Message = "아무 종류의 자원 1개를 소비합니다.",
                        Card = Villain.Def,
                        Cost = 1,
                        CancelLabel = null,
                    };
                    req.Options.AddRange(BuildPaymentOptions(null));
                    PaymentResult pay = Ui.Pay(req);
                    if (pay != null && !pay.Cancelled && pay.Total >= 1)
                    {
                        ApplyPayment(pay, 1);
                        Say("개구쟁이 로키: 자원 1개를 소비했습니다.");
                        Ui.Refresh();
                        continue;
                    }
                    // 취소 불가 결제인데 취소가 돌아오면(UI 누수) 다른 강제 분기로 떨어진다.
                }
                RemoveCardFromAllZones(treachery);
                W99GiveFacedown(treachery, Active, "개구쟁이 로키");
            }
            Ui.Refresh();
        }

    }
}
