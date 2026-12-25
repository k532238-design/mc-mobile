using System;
using System.Collections.Generic;
using System.Linq;

namespace MarvelChampionsPC.Engine
{
    /// <summary>
    /// Wave 9 구간(d) — 바론 제모·S.H.I.E.L.D. 모듈러·이사회·증거 카드별 효과 본체.
    /// 등록은 Cards/Handlers/Wave94Handlers.cs, 공용 훅 목록은 Wave94Campaign.cs 머리말 참조.
    /// </summary>
    public sealed partial class Game
    {
        // ══════════════════════════════════════════════ 자원 지불 헬퍼

        private static string W94MixChar(string type) =>
            type == "energy" ? "e" : type == "mental" ? "m" : type == "physical" ? "p" : "";

        /// <summary>지금 플레이어가 그 종류 자원 n개를 낼 수 있는가(type null = 아무 자원).</summary>
        public bool W94CanPayResources(string type, int n)
        {
            if (n <= 0) return true;
            int total = 0;
            foreach (ResourceOption o in BuildPaymentOptions(null))
                if (type == null || o.Type == type || o.Type == "wild") total += o.Value;
            return total >= n;
        }

        /// <summary>자원 n개를 낸다(type null = 아무 자원). 취소·부족이면 false.</summary>
        public bool W94PayResources(string type, int n, string title, CardDef cardDef = null)
        {
            if (n <= 0) return true;
            if (!W94CanPayResources(type, n))
            {
                Say($"{title}: 낼 수 있는 자원이 부족합니다.");
                Ui.Sound(SoundKind.Deny);
                return false;
            }
            var req = new PaymentRequest
            {
                Title = title,
                Card = cardDef,
                Cost = n,
                RequireMix = type == null ? "" : string.Concat(Enumerable.Repeat(W94MixChar(type), n)),
                CancelLabel = "취소"
            };
            req.Options.AddRange(BuildPaymentOptions(null));
            PaymentResult pay = Ui.Pay(req);
            if (pay == null || pay.Cancelled) return false;
            if (!PaymentMeets(req, pay))
            {
                Say($"{title}: 자원이 조건을 만족하지 않습니다.");
                Ui.Sound(SoundKind.Deny);
                return false;
            }
            ApplyPayment(pay, n);
            return true;
        }

        // ══════════════════════════════════════════════ 50170 바론 제모의 검

        /// <summary>★ 강제 반응 — 제모가 공격해 캐릭터를 격파한 뒤(AfterVillainDamagedCharacter 훅).</summary>
        public void W94SwordAfterAttack(Card target, int damage, Card attacker)
        {
            if (damage <= 0 || target == null || attacker == null || Villain == null || GameEnded) return;
            if (attacker != Villain) return;
            Card sword = Villain.Attachments.FirstOrDefault(a => a.Def != null && a.Def.Code == "50170");
            if (sword == null || IsTextBlanked(sword)) return;
            bool defeated;
            PlayerState owner = PlayerOf(target);
            if (owner != null)
                defeated = owner.Defeated || target.Damage >= target.MaxHp;
            else
                defeated = !AllPlay.Contains(target) || target.Damage >= target.MaxHp;
            if (!defeated) return;
            Say("바론 제모의 검: 공격해 캐릭터를 격파했습니다.");
            W94PlaceSecretCountersOnFewest(1, "바론 제모의 검");
        }

        // ══════════════════════════════════════════════ 50171 마지못한 적

        public bool W94IsReluctantFoe(Card c) =>
            c != null && c.AsMinion && c.Attachments.Any(a => a.Def != null && a.Def.Code == "50171");

        /// <summary>공개될 때 — 컬렉션에서 제목이 겹치지 않는 히어로를 교전 상태로 놓고 장착한다.</summary>
        public bool W94AttachReluctantFoe(Card foe)
        {
            if (foe == null) return true;
            // 제목뿐 아니라 부제·일상 이름까지 겹치면 제외한다(사용자 결정).
            var titlesInPlay = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            void AddNames(CardDef d)
            {
                if (d == null) return;
                if (!string.IsNullOrEmpty(d.En)) titlesInPlay.Add(d.En);
                if (!string.IsNullOrEmpty(d.Subname)) titlesInPlay.Add(d.Subname);
            }
            foreach (PlayerState p in Players)
            {
                AddNames(p.HeroDef);
                AddNames(p.AlterDef);
                foreach (Card c in p.Play)
                    if (c.Def != null && c.Def.Kind == CardType.Ally) AddNames(c.Def);
            }
            foreach (Card m in Minions) AddNames(m.Def);
            if (Villain != null) AddNames(Villain.Def);

            bool Overlaps(CardDef d)
            {
                if (titlesInPlay.Contains(d.En)) return true;
                if (!string.IsNullOrEmpty(d.Subname) && titlesInPlay.Contains(d.Subname)) return true;
                // 후보 히어로의 일상 이름(부제에 해당)도 겹치면 제외한다.
                HeroDeckInfo info = CardDatabase.HeroDecks.FirstOrDefault(h => h.Hero == d.Code);
                if (info != null && !string.IsNullOrEmpty(info.Alter)
                    && CardDatabase.All.TryGetValue(info.Alter, out CardDef alter)
                    && titlesInPlay.Contains(alter.En)) return true;
                return false;
            }

            var candidates = CardDatabase.All.Values
                .Where(d => d.Kind == CardType.Hero && d.Hp > 0 && !Overlaps(d))
                .OrderBy(d => d.Ko, StringComparer.Ordinal)
                .Select(d => NewCard(d.Code)).ToList();
            if (candidates.Count == 0)
            {
                Say("마지못한 적: 플레이 중인 캐릭터와 제목이 겹치지 않는 히어로가 없습니다.");
                ToEncounterDiscard(foe);
                return true;
            }
            Card hero = candidates.Count == 1 ? candidates[0]
                : PickCharacter("마지못한 적 — 교전 상태로 놓을 히어로", candidates, true);
            if (hero == null) hero = candidates[0];
            hero.Zone = Zone.Play;
            hero.MaxHp = hero.Def.Hp;
            hero.Damage = 0;
            hero.AsMinion = true;
            hero.EngagedWith = Active;
            hero.Owner = Active;
            Minions.Add(hero);
            foe.Zone = Zone.Play;
            foe.Host = hero;
            hero.Attachments.Add(foe);
            Say($"마지못한 적: {Josa.Iga(hero.Name)} 엘리트 하수인으로 취급되어 {Josa.Wa(Active.Label)} 교전합니다. " +
                $"(HP {hero.MaxHp}, 공격 {hero.Def.Atk}, 암약 {hero.Def.Thw}, 악당)");
            Ui.Animate(AnimKind.Banner, null, hero.Name + " 등장!");
            Ui.Sound(SoundKind.Bad);
            Ui.Refresh();
            return true;
        }

        /// <summary>격파될 때 — 히어로와 마지못한 적을 게임에서 제거한다(DefeatMinion 훅).</summary>
        public bool W94ReluctantFoeDefeated(Card minion)
        {
            if (!W94IsReluctantFoe(minion)) return false;
            Minions.Remove(minion);
            Say($"{minion.Name} 격파! 마지못한 적과 함께 게임에서 제거됩니다.");
            foreach (Card a in minion.Attachments.ToList())
            {
                minion.Attachments.Remove(a);
                a.Host = null;
                ResetCard(a);
                a.Zone = Zone.Removed;
            }
            minion.AsMinion = false;
            minion.EngagedWith = null;
            ResetCard(minion);
            minion.Zone = Zone.Removed;
            Ui.Sound(SoundKind.Win);
            Ui.Refresh();
            return true;
        }

        // ══════════════════════════════════════════════ 50172 S.H.I.E.L.D. 요원 · 취약

        /// <summary>★ 강제 난입 — 요원이 활성화할 때(MinionActivation 훅).</summary>
        public void W94AgentActivation(Card minion)
        {
            if (minion == null || minion.Def == null || minion.Def.Code != "50172" || GameEnded) return;
            if (IsTextBlanked(minion)) return;
            // 기절·혼란으로 활성화가 대체되면 활성화한 것이 아니다.
            if (Form == Form.Hero && minion.Stunned) return;
            if (Form == Form.AlterEgo && minion.Confused) return;
            Say("S.H.I.E.L.D. 요원: 활성화합니다.");
            W94PlaceSecretCountersOnFewest(1, "S.H.I.E.L.D. 요원");
        }

        /// <summary>요원·병사 격파 핸들러.</summary>
        public void W94AgentOrTrooperDefeated(Card minion)
        {
            if (minion == null || minion.Def == null || GameEnded) return;
            if (minion.Def.Code == "50172")
            {
                if (IsTextBlanked(minion)) return;
                Say("S.H.I.E.L.D. 요원: 격파됩니다.");
                W94PlaceSecretCountersOnFewest(1, "S.H.I.E.L.D. 요원");
            }
            else if (minion.Def.Code == "50178")
            {
                if (IsTextBlanked(minion)) return;
                PlayerState engaged = minion.EngagedWith ?? Active;
                using (As(engaged))
                {
                    var pool = Play.Where(c => c.Def != null && !c.Def.Permanent &&
                        (c.Def.Kind == CardType.Ally || c.Def.Kind == CardType.Support) &&
                        HasTrait(c, "S.H.I.E.L.D.")).ToList(); // 영속 제외
                    if (pool.Count == 0)
                    {
                        Say("S.H.I.E.L.D. 병사: 버릴 S.H.I.E.L.D. 동료·서포트가 없어 메인 음모에 위협 2를 놓습니다.");
                        PlaceThreat(MainScheme, 2, "S.H.I.E.L.D. 병사");
                        return;
                    }
                    Card pick = pool.Count == 1 ? pool[0]
                        : PickCharacter("S.H.I.E.L.D. 병사 — 버릴 S.H.I.E.L.D. 동료나 서포트", pool, true);
                    if (pick == null) pick = pool[0];
                    Say($"S.H.I.E.L.D. 병사: {Josa.Iga(engaged.Label)} {Josa.Eul(pick.Name)} 버립니다.");
                    DiscardFromPlay(pick, "S.H.I.E.L.D. 병사");
                }
            }
        }

        /// <summary>
        /// 취약 — 기절·혼란 상태가 되면 그 캐릭터를 버린다(AddStatus 훅).
        /// 버려지는 것은 격파가 아니므로 격파 반응·출처를 타지 않는다.
        /// </summary>
        public void W94VulnerableCheck(Card target, Status st)
        {
            if (target == null || target.Def == null || GameEnded) return;
            if (st != Status.Stunned && st != Status.Confused) return;
            if (target.Def.Code != "50172" && target.Def.Code != "50178") return;
            if (IsTextBlanked(target)) return;
            if (!Minions.Contains(target)) return;
            if (W65PsionicShieldSave(target)) return;   // 항목10 — 버림 대신 치료
            Minions.Remove(target);
            Say($"{target.Name}: 취약 — {(st == Status.Stunned ? "기절" : "혼란")} 상태가 되어 버려집니다.");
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
            Ui.Refresh();
        }

        // ══════════════════════════════════════════════ 50173 분열된 충성 · 50174 지원 기반 약화

        public bool W94DividedLoyaltiesInPlay =>
            SideSchemes.Any(s => s.Def != null && s.Def.Code == "50173" && !IsTextBlanked(s));

        public bool W94UndermineSupportInPlay =>
            SideSchemes.Any(s => s.Def != null && s.Def.Code == "50174" && !IsTextBlanked(s));

        /// <summary>동료로 공격·저지·방어하려면 아무 자원 1개를 추가로 낸다.</summary>
        public bool W94PayDividedLoyalties(Card ally)
        {
            if (!W94DividedLoyaltiesInPlay) return true;
            return W94PayResources(null, 1, "분열된 충성 — 추가 비용");
        }

        /// <summary>서포트를 준비시키려면 아무 자원 1개를 추가로 낸다(플레이어 페이즈 끝 자연 준비 포함 — 구간23 E1).</summary>
        public bool W94SupportReadyExtraCost(Card c)
        {
            if (c == null || c.Def == null || c.Def.Kind != CardType.Support) return true;
            if (!c.Exhausted) return true;
            if (!W94UndermineSupportInPlay) return true;
            return W94PayResources(null, 1, "지원 기반 약화 — 추가 비용");
        }

        /// <summary>부가 음모 격파 — 이사 환경들에서 비밀 카운터 1[per_hero]개 제거.</summary>
        public void W94SideSchemeDefeated(Card scheme)
        {
            if (scheme == null || scheme.Def == null || GameEnded) return;
            if (scheme.Def.Code != "50173" && scheme.Def.Code != "50174") return;
            if (IsTextBlanked(scheme)) return;
            W94RemoveSecretCountersFromEnvironments(PlayerCount, scheme.Name);
        }

        // ══════════════════════════════════════════════ 50175 지략 대결

        private bool _w94BattleOfWitsPending;

        public void W94BattleOfWits(Card treachery)
        {
            ApplyIncite(treachery);
            if (GameEnded || Villain == null) return;
            Say("지략 대결: 바론 제모가 암약합니다.");
            _w94BattleOfWitsPending = true;
            try { VillainScheming("지략 대결"); }
            finally { _w94BattleOfWitsPending = false; }
        }

        /// <summary>암약 위협 배치 난입 — [mental] X개를 내어 위협 X 방지 + 비밀 카운터 X개 제거.</summary>
        public int W94BattleOfWitsPrevent(int amount)
        {
            if (!_w94BattleOfWitsPending || amount <= 0 || GameEnded) return amount;
            int maxX = Math.Min(amount, W94BoardEnvironments().Sum(c => Math.Max(0, c.Counters)));
            int canPay = 0;
            foreach (ResourceOption o in BuildPaymentOptions(null))
                if (o.Type == "mental" || o.Type == "wild") canPay += o.Value;
            maxX = Math.Min(maxX, canPay);
            if (maxX <= 0) return amount;
            var q = new ChoicePrompt
            {
                Title = "지략 대결",
                Message = $"메인 음모에 위협 {amount}가 놓이려 합니다. [mental] 자원 X개를 내어 " +
                          "그 위협 X를 방지하고 이사 환경들에서 비밀 카운터 X개를 제거할 수 있습니다.",
                PreviewCode = "50175", Cancelable = false,
                PlayerIndex = ActiveIndex, PlayerLabel = Active.Label
            };
            for (int x = maxX; x >= 1; x--) q.Add($"[mental] {x}개를 낸다 — 위협 {x} 방지, 비밀 카운터 {x}개 제거", x);
            q.Add("내지 않는다", 0);
            int pick = Choose(q);
            int chosen = pick >= 0 && pick < q.Options.Count && q.Options[pick].Tag is int v ? v : 0;
            if (chosen <= 0) return amount;
            if (!W94PayResources("mental", chosen, "지략 대결")) return amount;
            W94RemoveSecretCountersFromEnvironments(chosen, "지략 대결");
            Say($"지략 대결: 위협 {chosen}를 방지합니다. (남은 위협 {amount - chosen})");
            return amount - chosen;
        }

        // ══════════════════════════════════════════════ 50176 힘이 정의다

        public void W94MightMakesRight(Card treachery)
        {
            ApplyIncite(treachery);
            if (GameEnded) return;
            if (Form == Form.AlterEgo)
            {
                Say("힘이 정의다 (일상): 비밀 카운터가 가장 적은 이사 환경에 비밀 카운터 2개를 놓습니다.");
                W94PlaceSecretCountersOnFewest(2, "힘이 정의다");
                return;
            }
            if (Villain == null) return;
            var before = new Dictionary<Card, int>();
            foreach (Card c in W94FriendlyCharacters()) before[c] = c.Damage;
            Say("힘이 정의다 (히어로): 바론 제모가 당신을 공격합니다.");
            VillainAttacks("힘이 정의다");
            if (GameEnded) return;
            bool anyDamaged = false;
            foreach (var kv in before)
            {
                bool stillInPlay = AllPlay.Contains(kv.Key) || PlayerOf(kv.Key) != null;
                if (!stillInPlay || kv.Key.Damage > kv.Value) { anyDamaged = true; break; }
            }
            if (!anyDamaged)
            {
                Say("힘이 정의다: 이 공격으로 어떤 캐릭터도 피해를 받지 않았습니다.");
                W94RemoveSecretCountersFromEnvironments(3, "힘이 정의다");
            }
        }

        // ══════════════════════════════════════════════ 50177 목적이 수단을 정당화한다

        public void W94EndsJustifyMeans(Card treachery)
        {
            ApplyIncite(treachery);
            if (GameEnded) return;
            var minions = Minions.Where(m => m != null).ToList();
            var discardable = Play.Where(c => c.Def != null && !c.Def.Permanent &&
                (c.Def.Kind == CardType.Ally || c.Def.Kind == CardType.Support)).ToList(); // 영속 제외
            var q = new ChoicePrompt
            {
                Title = "목적이 수단을 정당화한다",
                Message = "다음 중 하나를 선택하세요.",
                PreviewCode = "50177", Cancelable = false,
                PlayerIndex = ActiveIndex, PlayerLabel = Active.Label
            };
            q.Add("바론 제모가 남은 생명력이 가장 적은 하수인을 격파한다. 바론 제모가 암약한다.",
                null, minions.Count == 0 ? "하수인이 없습니다" : null, minions.Count > 0 && Villain != null);
            q.Add("조종하는 동료나 서포트를 버리고, 그 인쇄 비용만큼 비밀 카운터를 제거한다.",
                null, discardable.Count == 0 ? "버릴 동료·서포트가 없습니다" : null, discardable.Count > 0);
            int pick = Choose(q);
            if (pick == 0 && minions.Count > 0 && Villain != null)
            {
                int minHp = minions.Min(m => m.MaxHp - m.Damage);
                var ties = minions.Where(m => m.MaxHp - m.Damage == minHp).ToList();
                Card victim = ties.Count == 1 ? ties[0]
                    : PickCharacter("목적이 수단을 정당화한다 — 격파될 하수인", ties, true);
                if (victim == null) victim = ties[0];
                Say($"목적이 수단을 정당화한다: 바론 제모가 {Josa.Eul(victim.Name)} 격파합니다.");
                using (AsEncounterEffect()) DefeatMinion(victim);
                if (!GameEnded) VillainScheming("목적이 수단을 정당화한다");
            }
            else if (discardable.Count > 0)
            {
                Card pick2 = discardable.Count == 1 ? discardable[0]
                    : PickCharacter("목적이 수단을 정당화한다 — 버릴 동료나 서포트", discardable);
                if (pick2 == null) return;
                int cost = Math.Max(0, pick2.Def.Cost);
                Say($"목적이 수단을 정당화한다: {Josa.Eul(pick2.Name)} 버립니다. (인쇄 비용 {cost})");
                DiscardFromPlay(pick2, "목적이 수단을 정당화한다");
                if (cost > 0) W94RemoveSecretCountersFromEnvironments(cost, "목적이 수단을 정당화한다");
            }
        }

        // ══════════════════════════════════════════════ 50179 체포 영장 · 50180 공식 제명

        /// <summary>공개될 때 — 플레이 영역에 놓고 일상 행동으로 해제한다.</summary>
        public bool W94ResolveObligation(Card c)
        {
            if (c == null || c.Def == null || c.Def.Code != "50179") return false;
            c.Zone = Zone.Play;
            c.Owner = Active;
            Play.Add(c);
            Say($"의무 카드 {Josa.QIga(c.Name)} 플레이 영역에 놓입니다. (일상 행동으로 해제)");
            Ui.Refresh();
            return true;
        }

        public bool W94DisavowedInPlay =>
            SideSchemes.Any(s => s.Def != null && s.Def.Code == "50180" && !IsTextBlanked(s));

        /// <summary>공식 제명 — 각 S.H.I.E.L.D. 카드의 자원 비용 +1.</summary>
        public int W94DisavowedCostIncrease(CardDef def)
        {
            if (def == null || !W94DisavowedInPlay) return 0;
            return TraitsContain(def.Traits, "S.H.I.E.L.D.") ? 1 : 0;
        }

        /// <summary>공식 제명 공개 — 플레이 중인 S.H.I.E.L.D. 카드마다 위협 1.
        /// 원문에 조종자 제한이 없어 아이덴티티·적 S.H.I.E.L.D. 카드도 센다
        /// (이사 환경은 S.H.I.E.L.D. 특성이 없어 제외).</summary>
        public void W94DisavowedEnter(Card scheme)
        {
            if (scheme == null || GameEnded) return;
            int n = CardsInPlay().Count(c => c.Def != null && HasTrait(c, "S.H.I.E.L.D."));
            if (n <= 0) return;
            scheme.Threat += n;
            Say($"공식 제명: 플레이 중인 S.H.I.E.L.D. 카드 {n}장 — 이곳에 위협 {n}를 놓습니다. (총 {scheme.Threat})");
            Ui.Refresh();
        }

        // ══════════════════════════════════════════════ 50184 A.I.M. 방해

        /// <summary>공개될 때/★부스트 공통 — 각 이사 카드에 비밀 카운터 1개, 자원 X개로 X개 방지.</summary>
        public void W94AimInterference(Card card, bool isBoost)
        {
            if (card == null || card.Def == null || GameEnded) return;
            if (!isBoost) ApplyIncite(card);
            if (GameEnded) return;
            string type = card.Def.Code == "50184a" ? "energy"
                : card.Def.Code == "50184b" ? "mental" : "physical";
            var boards = W94BoardCards.Where(c => c != null && c.Def != null &&
                (AllPlay.Contains(c) || (Villain != null && Villain.Attachments.Contains(c)))).ToList();
            if (boards.Count == 0)
            {
                Say($"{card.Name}: 이사 카드가 없어 비밀 카운터를 놓지 못합니다.");
                return;
            }
            int maxX = Math.Min(boards.Count, BuildPaymentOptions(null)
                .Where(o => o.Type == type || o.Type == "wild").Sum(o => o.Value));
            int prevent = 0;
            if (maxX > 0)
            {
                var q = new ChoicePrompt
                {
                    Title = card.Name,
                    Message = $"각 이사 카드({boards.Count}장)에 비밀 카운터 1개를 놓습니다. " +
                              $"[{type}] 자원 X개를 내어 그중 X개가 놓이는 것을 방지할 수 있습니다.",
                    PreviewCode = card.Def.Code, Cancelable = false,
                    PlayerIndex = ActiveIndex, PlayerLabel = Active.Label
                };
                for (int x = maxX; x >= 1; x--) q.Add($"[{type}] {x}개를 낸다 — {x}개 방지", x);
                q.Add("내지 않는다", 0);
                int pick = Choose(q);
                prevent = pick >= 0 && pick < q.Options.Count && q.Options[pick].Tag is int v ? v : 0;
                if (prevent > 0 && !W94PayResources(type, prevent, card.Name)) prevent = 0;
            }
            int toPlace = boards.Count - prevent;
            if (toPlace <= 0)
            {
                Say($"{card.Name}: 비밀 카운터가 모두 방지되었습니다.");
                return;
            }
            // 어느 이사 카드에 놓을지는 플레이어가 고른다(방지한 만큼 제외).
            var remaining = boards.ToList();
            for (int i = 0; i < toPlace && !GameEnded && remaining.Count > 0; i++)
            {
                Card pick = remaining.Count == 1 ? remaining[0]
                    : PickCharacter($"{card.Name} — 비밀 카운터를 놓을 이사 카드 ({i + 1}/{toPlace})", remaining, true);
                if (pick == null) pick = remaining[0];
                remaining.Remove(pick);
                W94PlaceSecretCounters(pick, 1, card.Name);
            }
        }

        // ══════════════════════════════════════════════ 이사 환경 히어로 행동 · 검 · 체포 영장

        /// <summary>플레이 영역 카드 클릭 행동(ActivateCardCore 훅).</summary>
        public bool W94CardAction(Card c)
        {
            if (c == null || c.Def == null || GameEnded) return false;
            switch (c.Def.Code)
            {
                case "50181a":
                case "50182a":
                case "50183a":
                    return W94BoardHeroAction(c);
                case "50170":
                    return W94SwordHeroAction(c);
                case "50179":
                    return W94ArrestWarrantAction(c);
                default:
                    return false;
            }
        }

        private bool W94BoardHeroAction(Card env)
        {
            if (!AllPlay.Contains(env)) return false;
            if (Form != Form.Hero)
            {
                Say($"{env.Name}: 히어로 행동이라 히어로 형태여야 합니다.");
                Ui.Sound(SoundKind.Deny);
                return true;
            }
            if (IsTextBlanked(env)) { Say(TextBlankBlock(env)); Ui.Sound(SoundKind.Deny); return true; }
            if (env.Counters <= 0)
            {
                Say($"{env.Name}: 제거할 비밀 카운터가 없습니다.");
                Ui.Sound(SoundKind.Deny);
                return true;
            }
            string type = env.Def.Code == "50181a" ? "energy"
                : env.Def.Code == "50182a" ? "mental" : "physical";
            if (!W94PayResources(type, 2, env.Name, env.Def)) return true;
            env.Counters--;
            Say($"{env.Name}: [{type}] 자원 2개를 내고 비밀 카운터 1개를 제거합니다. (남은 {env.Counters}개)");
            if (GameEnded) return true;
            if (env.Def.Code == "50181a")
            {
                var damaged = W94FriendlyCharacters().Where(x => x.Damage > 0).ToList();
                if (damaged.Count > 0)
                {
                    Card pick = damaged.Count == 1 ? damaged[0]
                        : PickCharacter("최고 의료 책임자 — 피해 1점을 치료할 우호적 캐릭터", damaged);
                    if (pick != null) { Heal(pick, 1); Say($"최고 의료 책임자: {pick.Name}의 피해 1점을 치료합니다."); }
                }
            }
            else if (env.Def.Code == "50182a")
            {
                Card scheme = PickSchemeForThreatRemoval(2);
                if (scheme != null) RemoveThreat(scheme, 2, env.Name, ThreatRemovalSource.Direct);
            }
            else
            {
                Card enemy = PickEnemy("최고 전술 책임자 — 피해 2점을 줄 적");
                if (enemy != null)
                {
                    Say($"최고 전술 책임자: {enemy.Name}에게 피해 2점을 줍니다.");
                    DealDamage(enemy, 2, false, env.Name, true);
                }
            }
            Ui.Refresh();
            return true;
        }

        private bool W94SwordHeroAction(Card sword)
        {
            if (Villain == null || !Villain.Attachments.Contains(sword)) return false;
            if (Form != Form.Hero)
            {
                Say("바론 제모의 검: 히어로 행동이라 히어로 형태여야 합니다.");
                Ui.Sound(SoundKind.Deny);
                return true;
            }
            if (IsTextBlanked(sword)) { Say(TextBlankBlock(sword)); Ui.Sound(SoundKind.Deny); return true; }
            var q = new ChoicePrompt
            {
                Title = "바론 제모의 검",
                Message = "[physical] 자원 3개 또는 [energy] 자원 3개를 내면 이사 환경에서 비밀 카운터 1개를 제거하고 이 카드를 버립니다.",
                PreviewCode = "50170", Cancelable = true, CancelLabel = "취소",
                PlayerIndex = ActiveIndex, PlayerLabel = Active.Label
            };
            q.Add("[physical] 3개를 낸다", "physical", null, W94CanPayResources("physical", 3));
            q.Add("[energy] 3개를 낸다", "energy", null, W94CanPayResources("energy", 3));
            int pick = Choose(q);
            if (pick < 0 || pick >= q.Options.Count) return true;
            string type = (string)q.Options[pick].Tag;
            if (!W94PayResources(type, 3, "바론 제모의 검", sword.Def)) return true;
            W94RemoveSecretCountersFromEnvironments(1, "바론 제모의 검");
            Villain.Attachments.Remove(sword);
            sword.Host = null;
            ToEncounterDiscard(sword);
            Say("바론 제모의 검을 버립니다.");
            Ui.Refresh();
            return true;
        }

        private bool W94ArrestWarrantAction(Card warrant)
        {
            if (!Play.Contains(warrant)) return false;
            if (Form != Form.AlterEgo)
            {
                Say("체포 영장: 일상 행동이라 일상 형태여야 합니다.");
                Ui.Sound(SoundKind.Deny);
                return true;
            }
            if (IsTextBlanked(warrant)) { Say(TextBlankBlock(warrant)); Ui.Sound(SoundKind.Deny); return true; }
            var exhaustable = new List<Card>();
            if (Identity != null && !Identity.Exhausted) exhaustable.Add(Identity);
            exhaustable.AddRange(Play.Where(c => !c.Exhausted &&   // 자기 자신도 [[S.H.I.E.L.D.]] 카드라 소진 가능
                c.Def != null && HasTrait(c, "S.H.I.E.L.D.")));
            if (exhaustable.Count == 0)
            {
                Say("체포 영장: 소진할 수 있는 아이덴티티나 S.H.I.E.L.D. 카드가 없습니다.");
                Ui.Sound(SoundKind.Deny);
                return true;
            }
            Card pick = exhaustable.Count == 1 ? exhaustable[0]
                : PickCharacter("체포 영장 — 소진할 아이덴티티나 S.H.I.E.L.D. 카드", exhaustable);
            if (pick == null) return true;
            pick.Exhausted = true;
            var minions = EncounterDeck.Concat(EncounterDiscard)
                .Where(c => c.Def != null && c.Def.Kind == CardType.Minion && HasTrait(c, "S.H.I.E.L.D."))
                .ToList();
            Play.Remove(warrant);
            ResetCard(warrant);
            ToEncounterDiscard(warrant);
            if (minions.Count == 0)
            {
                Say("체포 영장: 찾을 S.H.I.E.L.D. 하수인이 없습니다. 이 카드를 버립니다.");
                Shuffle(EncounterDeck);
                Ui.Refresh();
                return true;
            }
            Card found = minions.Count == 1 ? minions[0]
                : PickCharacter("체포 영장 — 공개할 S.H.I.E.L.D. 하수인", minions, true);
            if (found == null) found = minions[0];
            EncounterDeck.Remove(found);
            EncounterDiscard.Remove(found);
            Shuffle(EncounterDeck);
            Say($"체포 영장: {Josa.Eul(pick.Name)} 소진하고 {Josa.Eul(found.Name)} 찾아 공개합니다.");
            BeginRevealScope();
            try { ResolveEncounter(found); }
            finally { EndRevealScope(); }
            Ui.Refresh();
            return true;
        }

        // ══════════════════════════════════════════════ 증거 셋업 능력

        /// <summary>증거 코드 → (성향, 종류).</summary>
        private static bool W94EvidenceKind(string code, out Faction faction, out CardType kind)
        {
            faction = Faction.Basic; kind = CardType.Ally;
            switch (code)
            {
                case "50185": faction = Faction.Protection; kind = CardType.Ally; return true;
                case "50186": faction = Faction.Justice; kind = CardType.Ally; return true;
                case "50187": faction = Faction.Aggression; kind = CardType.Ally; return true;
                case "50188": faction = Faction.Protection; kind = CardType.Upgrade; return true;
                case "50189": faction = Faction.Justice; kind = CardType.Upgrade; return true;
                case "50190": faction = Faction.Aggression; kind = CardType.Upgrade; return true;
                case "50191": faction = Faction.Protection; kind = CardType.Support; return true;
                case "50192": faction = Faction.Justice; kind = CardType.Support; return true;
                case "50193": faction = Faction.Aggression; kind = CardType.Support; return true;
                default: return false;
            }
        }

        /// <summary>
        /// 증거 1장의 셋업 능력 — 각 플레이어는 이사 환경에 비밀 카운터 1개를 놓아 컬렉션에서
        /// 서로 다른 지정 성향·종류 카드를 덱에 섞어 넣을 수 있고, 메인 음모에 위협 1을 놓아
        /// 자기 덱에서 지정 카드를 찾아 손에 넣을 수 있다.
        /// </summary>
        public void W94ResolveEvidenceCard(string code)
        {
            if (!W94EvidenceKind(code, out Faction faction, out CardType kind)) return;
            CardDef evDef = CardDatabase.Get(code);
            string label = $"{evDef.Ko} (셋업)";
            var chosenCodes = new HashSet<string>(StringComparer.Ordinal);
            foreach (PlayerState p in PlayersInPlayerOrder())
            {
                if (p.Defeated || GameEnded) continue;
                using (As(p))
                {
                    // 1) 컬렉션에서 서로 다른 카드 찾아 덱에 섞기.
                    var pool = CardDatabase.All.Values
                        .Where(d => d.Faction == faction && d.Kind == kind && !d.CampaignOnly &&
                                    !chosenCodes.Contains(d.Code))
                        .OrderBy(d => d.Ko, StringComparer.Ordinal)
                        .Select(d => NewCard(d.Code)).ToList();
                    if (pool.Count > 0 && W94BoardEnvironments().Count > 0)
                    {
                        var q = new ChoicePrompt
                        {
                            Title = label,
                            Message = $"{p.Label}: 이사 환경에 비밀 카운터 1개를 놓아 컬렉션에서 " +
                                      $"{faction} {kind} 카드를 찾아 덱에 섞어 넣을까요?",
                            PreviewCode = code, Cancelable = false,
                            PlayerIndex = p.Index, PlayerLabel = p.Label
                        };
                        q.Add("비밀 카운터 1개를 놓고 찾는다");
                        q.Add("하지 않는다");
                        if (Choose(q) == 0)
                        {
                            Card env = W94PickBoardEnvironment($"{label} — 비밀 카운터를 놓을 이사 환경");
                            Card found = PickCharacter($"{label} — 덱에 섞어 넣을 카드", pool);
                            if (env != null && found != null)
                            {
                                W94PlaceSecretCounters(env, 1, label);
                                chosenCodes.Add(found.Def.Code);
                                found.Zone = Zone.Deck;
                                found.Owner = p;
                                p.Deck.Add(found);
                                Shuffle(p.Deck);
                                Say($"{label}: {Josa.Iga(p.Label)} {Josa.Eul(found.Name)} 덱에 섞어 넣습니다.");
                            }
                        }
                    }
                    if (GameEnded) return;
                    // 2) 메인 음모에 위협 1을 놓아 자기 덱에서 찾아 손에 넣기.
                    var inDeck = p.Deck.Where(c => c.Def != null &&
                        c.Def.Faction == faction && c.Def.Kind == kind).ToList();
                    if (inDeck.Count > 0 && MainScheme != null)
                    {
                        var q = new ChoicePrompt
                        {
                            Title = label,
                            Message = $"{p.Label}: 메인 음모에 위협 1을 놓아 덱에서 {faction} {kind} 카드를 찾아 손에 넣을까요?",
                            PreviewCode = code, Cancelable = false,
                            PlayerIndex = p.Index, PlayerLabel = p.Label
                        };
                        q.Add("위협 1을 놓고 찾는다");
                        q.Add("하지 않는다");
                        if (Choose(q) == 0)
                        {
                            PlaceThreat(MainScheme, 1, label, allowInterrupt: false);
                            Card found = inDeck.Count == 1 ? inDeck[0]
                                : PickCharacter($"{label} — 손에 넣을 카드", inDeck);
                            if (found != null && p.Deck.Contains(found))
                            {
                                p.Deck.Remove(found);
                                found.Zone = Zone.Hand;
                                p.Hand.Add(found);
                                Say($"{label}: {Josa.Iga(p.Label)} 덱에서 {Josa.Eul(found.Name)} 찾아 손에 넣습니다.");
                            }
                            Shuffle(p.Deck);
                        }
                    }
                }
            }
            Ui.Refresh();
        }
    }
}
