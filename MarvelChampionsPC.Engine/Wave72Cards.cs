using System;
using System.Collections.Generic;
using System.Linq;

namespace MarvelChampionsPC.Engine
{
    /// <summary>
    /// v3.16.1 (Wave 7-2) — 넥스트 에볼루션 카드별 효과(약탈자·모록 공성전·도주 중·저거너트·
    /// 미스터 시니스터·스트라이프·모듈러 6종·캠페인). 등록은 Cards/Handlers/Wave72Handlers.cs.
    /// </summary>
    public sealed partial class Game
    {
        // ══════════════════════════════════════════ 공통 도우미

        /// <summary>강인함 상태 카드를 준다(이미 있으면 넘어간다).</summary>
        public void W72Tough(Card c, string source)
        {
            if (c == null || c.Tough) return;
            AddStatus(c, Status.Tough, "강인함");
            Say($"{source}: {c.Name}에게 강인함 상태 카드를 줍니다.");
        }

        public void W72Stun(Card c, string source)
        {
            if (c == null) return;
            AddStatus(c, Status.Stunned, "기절");
            Say($"{source}: {Josa.Eul(c.Name)} 기절시킵니다.");
        }

        public void W72Confuse(Card c, string source)
        {
            if (c == null) return;
            AddStatus(c, Status.Confused, "혼란");
            Say($"{source}: {Josa.Eul(c.Name)} 혼란시킵니다.");
        }

        /// <summary>플레이어들이 한 팀으로 간접 피해.</summary>
        public void W72Indirect(int amount, string source, bool group = false)
        {
            if (amount <= 0 || GameEnded) return;
            Say($"{source}: 간접 피해 {amount}점" + (group ? " (플레이어들이 한 팀으로 나눠 받습니다)" : ""));
            var snap = SnapshotFriendlyCharacterDamage();
            AssignDamage(amount, source, group);
            RecordAttackDamagedCharacters(snap);
            Ui.Refresh();
        }

        /// <summary>
        /// 자원 비용을 결제 창에서 플레이어가 직접 골라 지불한다(자동 버림 금지, 2026-12-15 오상님 지시).
        /// types가 있으면 그 종류(만능 포함)만 후보로 제시한다.
        /// </summary>
        private bool W72PayManual(string title, int cost, string mix, params string[] types)
        {
            if (cost <= 0) return true;
            var opts = BuildPaymentOptions(null)
                .Where(o => o.Value > 0 && (types == null || types.Length == 0
                    || types.Contains(o.Type) || o.Type == "wild"))
                .ToList();
            if (opts.Sum(o => o.Value) < cost)
            {
                Say($"{title}: 지불할 자원이 부족합니다.");
                Ui.Sound(SoundKind.Bad);
                return false;
            }
            var req = new PaymentRequest
            {
                Title = title,
                Message = $"자원 {cost}개를 지불할 카드를 고르세요.",
                Cost = cost,
                RequireMix = mix ?? "",
                CancelLabel = "취소"
            };
            req.Options.AddRange(opts);
            PaymentResult pay = Ui.Pay(req);
            if (pay == null || pay.Cancelled || !PaymentMeets(req, pay))
            {
                Say($"{title}: 결제를 취소했습니다.");
                return false;
            }
            ApplyPayment(pay, cost);
            return true;
        }

        private static string W72MixOf(string kind, int n)
        {
            char ch = kind == "energy" ? 'e' : kind == "mental" ? 'm' : 'p';
            return new string(ch, Math.Max(0, n));
        }

        /// <summary>지정 자원 1개를 결제 창에서 직접 골라 낸다(만능 가능).</summary>
        public bool W72SpendResource(string kind, string title = null)
        {
            return W72PayManual(title ?? "자원 소비", 1, W72MixOf(kind, 1), kind);
        }

        /// <summary>아무 자원 N개를 결제 창에서 직접 골라 낸다.</summary>
        public bool W72SpendAnyResources(int n, string title = null)
        {
            return W72PayManual(title ?? "자원 소비", n, "");
        }

        /// <summary>같은 종류 자원 N개를 낸다 — 종류와 카드를 모두 플레이어가 고른다.</summary>
        public bool W72SpendSameResources(int n, out string type, string title = null)
        {
            type = null;
            var kinds = new[] { "energy", "mental", "physical" }
                .Where(kind => BuildPaymentOptions(null)
                    .Where(o => o.Type == kind || o.Type == "wild").Sum(o => o.Value) >= n)
                .ToList();
            if (kinds.Count == 0)
            {
                Say($"같은 종류의 자원 {n}개를 낼 수 없습니다.");
                return false;
            }
            string chosen = kinds[0];
            if (kinds.Count > 1)
            {
                var ask = new ChoicePrompt
                {
                    Title = title ?? "자원 소비",
                    Message = $"같은 종류의 자원 {n}개를 냅니다. 종류를 고르세요.",
                    CancelLabel = "취소"
                };
                foreach (string kind in kinds) ask.Add($"[{kind}] 자원 {n}개", kind);
                int idx = Choose(ask);
                if (idx < 0 || idx >= kinds.Count) return false;
                chosen = kinds[idx];
            }
            if (!W72PayManual(title ?? "자원 소비", n, W72MixOf(chosen, n), chosen)) return false;
            type = chosen;
            Say($"같은 종류의 자원 {n}개({chosen})를 소비합니다.");
            return true;
        }

        /// <summary>가장 비용이 높은/낮은 업그레이드·서포트 하나를 버린다.</summary>
        public Card W72DiscardOwnCard(bool upgradeOnly, bool highest, string source, bool anyCost = false)   // 웨이브7 검수 — anyCost면 비용 제한 없이 골라 버린다(40200)
        {
            PlayerState p = Active;
            if (p == null) return null;
            var pool = p.Play.Where(c => c.Def != null && !c.Def.Permanent &&
                (upgradeOnly ? c.Def.Kind == CardType.Upgrade
                             : (c.Def.Kind == CardType.Upgrade || c.Def.Kind == CardType.Support))).ToList(); // 영속 제외
            if (pool.Count == 0) { Say($"{source}: 버릴 카드가 없습니다."); return null; }
            int cost = highest ? pool.Max(c => c.Def.Cost) : pool.Min(c => c.Def.Cost);
            var cand = anyCost ? pool : pool.Where(c => c.Def.Cost == cost).ToList();
            Card pick = cand.Count == 1 ? cand[0] : null;
            if (cand.Count > 1)
            {
                var ask = new ChoicePrompt { Title = source, Message = "버릴 카드를 고르세요.", Cancelable = false };
                foreach (Card c in cand) ask.Add(c.Name + " (비용 " + c.Def.Cost + ")", c);
                int idx = Choose(ask);
                pick = idx >= 0 && idx < cand.Count ? cand[idx] : cand[0];
            }
            DiscardFromPlay(pick, source);
            return pick;
        }

        /// <summary>플레이어가 조종하는 캐릭터 하나를 고른다(없으면 아이덴티티).</summary>
        public Card W72PickOwnCharacter(string title)
        {
            PlayerState p = Active;
            if (p == null) return null;
            var list = new List<Card>();
            if (p.Identity != null) list.Add(p.Identity);
            list.AddRange(p.Play.Where(c => c.Def != null && c.Def.Kind == CardType.Ally));
            if (list.Count <= 1) return list.FirstOrDefault();
            var ask = new ChoicePrompt { Title = title, Message = "캐릭터를 고르세요.", Cancelable = false };
            foreach (Card c in list) ask.Add(c.Name, c);
            int idx = Choose(ask);
            return idx >= 0 && idx < list.Count ? list[idx] : list[0];
        }

        /// <summary>플레이 영역에서 가장 비용이 높은 업그레이드/서포트를 소유자 손으로 되돌린다.</summary>
        public void W72ReturnOwnCard(bool upgrade, bool highest, string source, bool supportOnly = false)   // 웨이브7 검수 — supportOnly면 서포트만(40201)
        {
            PlayerState p = Active;
            if (p == null) return;
            var pool = p.Play.Where(c => c.Def != null && !c.Def.Permanent &&
                (supportOnly ? c.Def.Kind == CardType.Support
                 : upgrade ? c.Def.Kind == CardType.Upgrade
                         : (c.Def.Kind == CardType.Upgrade || c.Def.Kind == CardType.Support))).ToList();
            if (pool.Count == 0) { Say($"{source}: 되돌릴 카드가 없습니다."); return; }
            int cost = highest ? pool.Max(c => c.Def.Cost) : pool.Min(c => c.Def.Cost);
            var cand = pool.Where(c => c.Def.Cost == cost).ToList();
            Card pick = cand.Count == 1 ? cand[0] : null;
            if (cand.Count > 1)
            {
                // 웨이브7 검수 — 동률이면 임의로 첫 장을 고르지 않고 플레이어가 고른다.
                var ask = new ChoicePrompt { Title = source, Message = "손으로 되돌릴 카드를 고르세요.", Cancelable = false };
                foreach (Card c in cand) ask.Add(c.Name + " (비용 " + c.Def.Cost + ")", c);
                int idx = Choose(ask);
                pick = idx >= 0 && idx < cand.Count ? cand[idx] : cand[0];
            }
            if (pick == null) return;
            W72ReturnCardToOwner(pick, source);
        }

        /// <summary>웨이브7 검수 C(40175·40179) — 업그레이드/서포트 1장을 골라 소유자 손으로.</summary>
        public void W72ReturnAnyOwnCard(string source, PlayerState who = null)
        {
            // 구간40 A6 — 격파 시에는 격파한 플레이어 기준(공개 시에는 공개한 플레이어=Active).
            PlayerState p = who ?? Active;
            if (p == null) return;
            var pool = p.Play.Where(c => c.Def != null && !c.Def.Permanent &&
                (c.Def.Kind == CardType.Upgrade || c.Def.Kind == CardType.Support)).ToList(); // 영속 제외
            // 장착된 업그레이드도 "조종하는 업그레이드"다.
            if (p.Identity != null) pool.AddRange(p.Identity.Attachments.Where(c => c.Def != null && !c.Def.Permanent && c.Def.Kind == CardType.Upgrade));
            foreach (Card ally in p.Play.Where(c => c.Def != null && c.Def.Kind == CardType.Ally).ToList())
                pool.AddRange(ally.Attachments.Where(c => c.Def != null && !c.Def.Permanent && c.Def.Kind == CardType.Upgrade));
            pool = pool.Distinct().ToList();
            if (pool.Count == 0) { Say($"{source}: 되돌릴 카드가 없습니다."); return; }
            Card pick = pool.Count == 1 ? pool[0] : null;
            if (pool.Count > 1)
            {
                var ask = new ChoicePrompt { Title = source, Message = "되돌릴 카드를 고르세요.", Cancelable = false };
                foreach (Card c in pool) ask.Add(c.Name + " (비용 " + c.Def.Cost + ")", c);
                int idx = Choose(ask);
                pick = idx >= 0 && idx < pool.Count ? pool[idx] : pool[0];
            }
            if (pick != null) W72ReturnCardToOwner(pick, source);
        }

        public void W72ReturnCardToOwner(Card pick, string source)
        {
            if (pick == null) return;
            PlayerState owner = pick.Owner ?? Active;
            foreach (PlayerState pl in Players) pl.Play.Remove(pick);
            if (pick.Host != null) { pick.Host.Attachments.Remove(pick); pick.Host = null; }
            ResetCard(pick);
            pick.Zone = Zone.Hand;
            if (owner != null && !owner.Hand.Contains(pick)) EnterHand(owner, pick);
            Say($"{source}: {Josa.QEul(pick.Name)} 소유자 손으로 되돌립니다.");
        }

        // 웨이브7 검수 B — 이번 공격에만 붙는 키워드(압살·관통·원거리)와 공격자.
        // 약탈자 강제 난입이 매 공격 시작에 초기화하므로 다음 공격으로 새지 않는다.
        public Card W72KeywordAttacker { get; private set; }
        public bool W72AttackOverkill { get; private set; }
        public bool W72AttackPiercingFlag { get; private set; }
        public bool W72AttackRangedFlag { get; private set; }

        /// <summary>정신 자원 N개를 결제 창에서 직접 골라 낸다(만능 가능).</summary>
        public bool W72SpendMental(int n, string title = null)
        {
            return W72PayManual(title ?? "자원 소비", n, W72MixOf("mental", n), "mental");
        }

        public bool W72CanSpendMental(int n)
        {
            return BuildPaymentOptions(null)
                .Where(o => o.Type == "mental" || o.Type == "wild").Sum(o => o.Value) >= n;
        }

        /// <summary>조종하는 카드 중 인쇄 비용이 가장 높은 카드(동료 포함)를 버린다. all이면 동률 전부.</summary>
        public int W72DiscardHighestCostControlled(bool all, string source)
        {
            PlayerState p = Active;
            if (p == null) return 0;
            var pool = p.Play.Where(c => c.Def != null && !c.Def.Permanent && c.Def.Cost >= 0 &&
                (c.Def.Kind == CardType.Ally || c.Def.Kind == CardType.Upgrade ||
                 c.Def.Kind == CardType.Support)).ToList(); // 영속 제외
            if (pool.Count == 0) { Say($"{source}: 버릴 카드가 없습니다."); return 0; }
            int cost = pool.Max(c => c.Def.Cost);
            var cand = pool.Where(c => c.Def.Cost == cost).ToList();
            if (!all && cand.Count > 1)
            {
                var ask = new ChoicePrompt { Title = source, Message = "버릴 카드를 고르세요.", Cancelable = false };
                foreach (Card c in cand) ask.Add(c.Name + " (비용 " + c.Def.Cost + ")", c);
                int idx = Choose(ask);
                cand = new List<Card> { idx >= 0 && idx < cand.Count ? cand[idx] : cand[0] };
            }
            foreach (Card c in cand) DiscardFromPlay(c, source);
            return cand.Count;
        }

        public int W72HighestControlledCost()
        {
            PlayerState p = Active;
            if (p == null) return 0;
            // 버릴 카드(W72DiscardHighestCostControlled)와 같은 집합 — 영속 제외.
            var pool = p.Play.Where(c => c.Def != null && !c.Def.Permanent && c.Def.Cost >= 0 &&
                (c.Def.Kind == CardType.Ally || c.Def.Kind == CardType.Upgrade ||
                 c.Def.Kind == CardType.Support)).ToList();
            return pool.Count == 0 ? 0 : pool.Max(c => c.Def.Cost);
        }

        /// 약탈자 빌런/하수인의 공격 강제 난입 — 대체 효과를 고르면 그 효과를 처리하고 0을, 아니면 공격력 보정을 돌려준다.
        /// 웨이브7 검수 B — B면(전문가) 변형과 하수인 변형을 각각 텍스트대로 가른다.
        /// (블록버스터 B 압살 · 키메라 B 정신 2개 · 그레이크로우 B 동률 전부 버림 ·
        ///  하푼 B 간접 3+부스트 추가+압살 / 하수인 +2·관통 · 립타이드 B 위협 3+원거리·관통 ·
        ///  버티고 B 공격력 가장 높은 캐릭터 기절)
        public int W72MarauderAttackInterrupt(Card attacker, string source)
        {
            W72KeywordAttacker = null;
            W72AttackOverkill = false;
            W72AttackPiercingFlag = false;
            W72AttackRangedFlag = false;
            if (GameEnded || attacker == null || attacker.Def == null) return 0;
            string code = attacker.Def.Code;
            string key = code.Length == 6 && (code[5] == 'a' || code[5] == 'b') ? code.Substring(0, 5) : code;
            bool sideB = code.Length == 6 && code[5] == 'b';
            bool isVillain = attacker == Villain;
            // 모듈러(뮤턴트 사냥꾼)는 다른 시나리오에 넣어도 동작해야 하므로 팩으로 막지 않는다.
            // 빌런은 이 박스 시나리오에서만 등장한다.
            if (isVillain && !IsW72Box) return 0;
            if (IsTextBlanked(attacker)) return 0;
            W72KeywordAttacker = attacker;
            switch (key)
            {
                case "40070":   // 아크라이트 (빌런 · 하수인 40094 동일)
                case "40094":
                    {
                        var ask = new ChoicePrompt { Title = attacker.Name + " (강제 난입)", Message = "고르세요.", Cancelable = false, Mode = ChoiceMode.Interrupt };
                        // 웨이브7 검수(40070b) — B면은 저지가 가장 높은 내 캐릭터를 혼란시킨다.
                        ask.Add(sideB ? "저지가 가장 높은 내 캐릭터를 혼란시킨다" : "내 캐릭터 하나를 혼란시킨다");
                        ask.Add("이번 공격 공격력 +2");
                        if (Choose(ask) == 0)
                        {
                            Card target = sideB ? W72HighestThwOwnCharacter() : W72PickOwnCharacter(attacker.Name);
                            W72Confuse(target, attacker.Name);
                            Ui.Refresh();
                            return 0;
                        }
                        return 2;
                    }
                case "40071":   // 블록버스터
                case "40095":
                    {
                        var ask = new ChoicePrompt { Title = attacker.Name + " (강제 난입)", Message = "고르세요.", Cancelable = false, Mode = ChoiceMode.Interrupt };
                        ask.Add("블록버스터에게 강인함");
                        ask.Add(sideB ? "이번 공격 공격력 +2, 압살" : "이번 공격 공격력 +2");
                        if (Choose(ask) == 0) { W72Tough(attacker, attacker.Name); Ui.Refresh(); return 0; }
                        if (sideB) W72AttackOverkill = true;
                        return 2;
                    }
                case "40072":   // 키메라 — B면은 정신 자원 2개
                case "40096":
                    {
                        int need = sideB ? 2 : 1;
                        var ask = new ChoicePrompt { Title = attacker.Name + " (강제 난입)", Message = "고르세요.", Cancelable = false, Mode = ChoiceMode.Interrupt };
                        ask.Add($"[mental] 자원 {need}개를 소비한다" + (W72CanSpendMental(need) ? "" : " (낼 수 없음)"));
                        ask.Add("이번 공격 공격력 +2");
                        if (Choose(ask) == 0 && W72SpendMental(need)) { Ui.Refresh(); return 0; }
                        return 2;
                    }
                case "40073":   // 그레이크로우 — B면은 가장 높은 비용 카드 전부 버림
                case "40097":
                    {
                        int cost = W72HighestControlledCost();
                        var ask = new ChoicePrompt { Title = attacker.Name + " (강제 난입)", Message = "고르세요.", Cancelable = false, Mode = ChoiceMode.Interrupt };
                        ask.Add(sideB ? "가장 비용이 높은 카드를 모두 버린다" : "가장 비용이 높은 카드를 버린다");
                        ask.Add($"이번 공격 공격력 +{cost} (가장 비용 높은 카드의 인쇄 비용)");
                        if (Choose(ask) == 0) { W72DiscardHighestCostControlled(sideB, attacker.Name); Ui.Refresh(); return 0; }
                        return Math.Max(0, cost);
                    }
                case "40074":   // 하푼 빌런 — 간접 피해 또는 부스트 카드 1장 추가
                    {
                        int indirect = sideB ? 3 : 2;
                        var ask = new ChoicePrompt { Title = attacker.Name + " (강제 난입)", Message = "고르세요.", Cancelable = false, Mode = ChoiceMode.Interrupt };
                        ask.Add($"간접 피해 {indirect}점");
                        ask.Add(sideB ? "부스트 카드를 1장 더, 압살" : "부스트 카드를 1장 더");
                        if (Choose(ask) == 0) { W72Indirect(indirect, attacker.Name); Ui.Refresh(); return 0; }
                        if (sideB) W72AttackOverkill = true;
                        // 구간38 E8 — 추가 부스트는 지연 공개 목록에 넣어 공개 창·취소·★를 타게 한다.
                        // 아이콘은 공개 시점에 합산되므로 여기서 반환하지 않는다.
                        if (GiveAdditionalPendingBoost(attacker))
                        {
                            Say("하푼: 부스트 카드를 1장 더 받습니다.");
                            return 0;
                        }
                        // 지연 부스트가 없는 직접 호출 경로(테스트 등)에서는 종전대로 즉시 공개한다.
                        Card extra = TopEncounter();
                        if (extra != null)
                        {
                            BoostCards.Add(extra);
                            // 정리 3단계 항목12 — 지연 목록 없는 경로의 추가 부스트에도
                            // 하늘 높이(53005) 제시, 아이콘은 교환 후 카드로 센다.
                            extra = W97OfferUpUpAway(BoostKind.Attack, extra, BoostCards, attacker);
                            int extraIcons = CountBoostIcons(Math.Max(0, extra.Def.Boost), new List<Card> { extra });
                            Say($"하푼: 부스트 카드 {Josa.QEul(extra.Name)} 1장 더 공개합니다. (부스트 아이콘 +{extraIcons})");
                            return extraIcons;
                        }
                        return 0;
                    }
                case "40098":   // 하푼 하수인 — 간접 2 또는 +2·관통
                    {
                        var ask = new ChoicePrompt { Title = attacker.Name + " (강제 난입)", Message = "고르세요.", Cancelable = false, Mode = ChoiceMode.Interrupt };
                        ask.Add("간접 피해 2점");
                        ask.Add("이번 공격 공격력 +2, 관통");
                        if (Choose(ask) == 0) { W72Indirect(2, attacker.Name); Ui.Refresh(); return 0; }
                        W72AttackPiercingFlag = true;
                        return 2;
                    }
                case "40075":   // 립타이드 — B면은 메인 위협 3, +2에 원거리·관통
                case "40099":
                    {
                        int mainThreat = sideB ? 3 : 2;
                        var ask = new ChoicePrompt { Title = attacker.Name + " (강제 난입)", Message = "고르세요.", Cancelable = false, Mode = ChoiceMode.Interrupt };
                        ask.Add($"메인 음모에 위협 {mainThreat}, 각 부가 음모에 1");
                        ask.Add(sideB ? "이번 공격 공격력 +2, 원거리·관통" : "이번 공격 공격력 +2");
                        if (Choose(ask) == 0)
                        {
                            PlaceThreat(MainScheme, mainThreat, attacker.Name, false);
                            foreach (Card s in SideSchemes.ToList()) PlaceThreat(s, 1, attacker.Name, false);
                            Ui.Refresh();
                            return 0;
                        }
                        if (sideB) { W72AttackRangedFlag = true; W72AttackPiercingFlag = true; }
                        return 2;
                    }
                case "40076":   // 버티고 — B면은 공격력이 가장 높은 내 캐릭터 기절
                case "40100":
                    {
                        var ask = new ChoicePrompt { Title = attacker.Name + " (강제 난입)", Message = "고르세요.", Cancelable = false, Mode = ChoiceMode.Interrupt };
                        ask.Add(sideB ? "공격력이 가장 높은 내 캐릭터를 기절시킨다" : "내 캐릭터 하나를 기절시킨다");
                        ask.Add("이번 공격 공격력 +2");
                        if (Choose(ask) == 0)
                        {
                            Card target = sideB ? W72HighestAtkOwnCharacter() : W72PickOwnCharacter(attacker.Name);
                            W72Stun(target, attacker.Name);
                            Ui.Refresh();
                            return 0;
                        }
                        return 2;
                    }
                default:
                    W72KeywordAttacker = null;
                    return 0;
            }
        }

        /// <summary>조종하는 캐릭터 중 공격력이 가장 높은 캐릭터(동률이면 고른다).</summary>
        public Card W72HighestAtkOwnCharacter()
        {
            PlayerState p = Active;
            if (p == null) return null;
            var list = new List<Card>();
            if (p.Identity != null) list.Add(p.Identity);
            list.AddRange(p.Play.Where(c => c.Def != null && c.Def.Kind == CardType.Ally));
            if (list.Count == 0) return null;
            int AtkOf(Card c) => c == p.Identity ? p.HeroAtk : AllyAtk(c);
            int best = list.Max(AtkOf);
            var cand = list.Where(c => AtkOf(c) == best).ToList();
            if (cand.Count == 1) return cand[0];
            var ask = new ChoicePrompt { Title = "버티고", Message = "기절시킬 캐릭터를 고르세요.", Cancelable = false };
            foreach (Card c in cand) ask.Add(c.Name + " (공격력 " + AtkOf(c) + ")", c);
            int idx = Choose(ask);
            return idx >= 0 && idx < cand.Count ? cand[idx] : cand[0];
        }

        /// <summary>웨이브7 검수(40070b) — 조종하는 캐릭터 중 저지가 가장 높은 캐릭터(동률이면 고른다).</summary>
        public Card W72HighestThwOwnCharacter()
        {
            PlayerState p = Active;
            if (p == null) return null;
            var list = new List<Card>();
            if (p.Identity != null) list.Add(p.Identity);
            list.AddRange(p.Play.Where(c => c.Def != null && c.Def.Kind == CardType.Ally));
            if (list.Count == 0) return null;
            int ThwOf(Card c) => c == p.Identity ? p.HeroThw : AllyThw(c);
            int best = list.Max(ThwOf);
            var cand = list.Where(c => ThwOf(c) == best).ToList();
            if (cand.Count == 1) return cand[0];
            var ask = new ChoicePrompt { Title = "아크라이트", Message = "혼란시킬 캐릭터를 고르세요.", Cancelable = false };
            foreach (Card c in cand) ask.Add(c.Name + " (저지 " + ThwOf(c) + ")", c);
            int idx = Choose(ask);
            return idx >= 0 && idx < cand.Count ? cand[idx] : cand[0];
        }

        /// <summary>고저스 조지(40112) 강제 난입 — 공격할 때 내 캐릭터 하나 소진. 슬랩(40116) 성장 카운터.</summary>
        public int W72NastyBoyAttackInterrupt(Card minion)
        {
            if (GameEnded || minion == null || minion.Def == null || IsTextBlanked(minion)) return 0;
            if (minion.Def.Code == "40112")
            {
                Card own = W72PickOwnCharacter(minion.Name);
                if (own != null && !own.Exhausted)
                {
                    own.Exhausted = true;
                    Say($"고저스 조지: {Josa.QEul(own.Name)} 소진합니다.");
                    Ui.Refresh();
                }
                return 0;
            }
            if (minion.Def.Code == "40116")
            {
                minion.Counters++;
                Say($"슬랩: 성장 카운터 {minion.Counters}개 — 이번 공격 공격력 +{minion.Counters}");
                return minion.Counters;
            }
            return 0;
        }

        // ══════════════════════════════════════════ 장착 카드

        /// <summary>장착 카드의 대상을 텍스트대로 고른다.</summary>
        public bool W72Attach(Card att)
        {
            if (att == null || att.Def == null) return false;
            Card host = null;
            switch (att.Def.Code)
            {
                case "40082": case "40083": case "40122a": case "40122b": case "40123":
                case "40144": case "40151": case "40152": case "40153": case "40155":
                case "40156": case "40157": case "40159": case "40105a": case "40105b":
                    host = Villain;
                    break;
                case "40106":
                    {
                        // 구간39 A1 — 남은 체력이 가장 적은 적, 동률이면 고른다.
                        var enemies = W72Enemies();
                        if (enemies.Count > 0)
                        {
                            int fewest = enemies.Min(c => c.MaxHp - c.Damage);
                            var tied = enemies.Where(c => c.MaxHp - c.Damage == fewest).ToList();
                            host = tied.Count == 1 ? tied[0]
                                : PickCharacter("잡동사니 속에 숨은 — 남은 체력이 가장 적은 적", tied, true) ?? tied[0];
                        }
                        break;
                    }
                case "40090":
                    {
                        // 구간38 E12 — 인쇄값이 아니라 현재 공격력이 가장 높은 적. 동률이면 고른다.
                        int AtkNow(Card e) => e == Villain ? VillainAtk : MinionAtk(e);
                        var enemies = W72Enemies();
                        if (enemies.Count > 0)
                        {
                            int best = enemies.Max(AtkNow);
                            var tied = enemies.Where(e => AtkNow(e) == best).ToList();
                            host = tied.Count == 1 ? tied[0]
                                : PickCharacter("중화기 — 공격력이 가장 높은 적", tied, true) ?? tied[0];
                        }
                        break;
                    }
                case "40091":
                    host = W72Enemies().OrderBy(c => c.MaxHp - c.Damage).FirstOrDefault();
                    break;
                case "40107":
                    {
                        // 웨이브7 검수 B — 그레이크로우/하푼 하수인(40097/40098)도 대상이다.
                        // 구간39 A2 — 둘 다 있으면 고르고, 없으면 [[약탈자]] 적 중 현재 공격력이
                        // 가장 낮은 적(동률이면 고른다). 대상이 없으면 장착되지 않고 버려진다.
                        var named = W72Enemies().Where(c => c.Def.Code == "40073a" || c.Def.Code == "40073b" ||
                                                               c.Def.Code == "40074a" || c.Def.Code == "40074b" ||
                                                               c.Def.Code == "40097" || c.Def.Code == "40098").ToList();
                        if (named.Count > 0)
                            host = named.Count == 1 ? named[0]
                                : PickCharacter("애용 무기 — 장착할 적", named, true) ?? named[0];
                        if (host == null)
                        {
                            int AtkNow(Card e) => e == Villain ? VillainAtk : MinionAtk(e);
                            var marauders = W72Enemies().Where(c => HasTrait(c, "Marauder")).ToList();
                            if (marauders.Count > 0)
                            {
                                int lowest = marauders.Min(AtkNow);
                                var tied = marauders.Where(c => AtkNow(c) == lowest).ToList();
                                host = tied.Count == 1 ? tied[0]
                                    : PickCharacter("애용 무기 — 공격력이 가장 낮은 [[약탈자]] 적", tied, true) ?? tied[0];
                            }
                        }
                        if (host == null)
                        {
                            Say("애용 무기: 장착할 그레이크로우/하푼·[[약탈자]] 적이 없어 버려집니다.");
                            att.Host = null;
                            ToEncounterDiscard(att);
                            return true;
                        }
                        break;
                    }
                case "40092":
                    host = Identity;
                    break;
                case "40169":
                    // 웨이브7 검수 C — '스트라이프의 손아귀'가 있을 때만 호프에게.
                    host = (W72HopeAlive && SideSchemes.Any(x => x.Def != null && x.Def.Code == "40168a")) ? W72Hope : Identity;
                    break;
                case "40170": case "40171": case "40172": case "40173":
                    host = Identity;
                    break;
            }
            if (host == null) return false;
            if (att.Def.Permanent && att.Def.Code != "40122a" && att.Def.Code != "40122b")
            {
                // 영속 셋업 장착(비행·괴력·텔레파시)은 빌런에게.
            }
            att.Zone = Zone.Play;
            att.Host = host;
            host.Attachments.Add(att);
            Say($"{Josa.Iga(att.Name)} {host.Name}에게 장착됩니다.");
            // 구간39 E2 — 기세(40123) 공개될 때: 장착하고 모멘텀 카운터 1개.
            // 40120 공개 경로는 이 장착을 거쳐 이중으로 놓지 않는다.
            if (att.Def.Code == "40123" && host == Villain) W72AddMomentum(1, "기세");
            Ui.Animate(AnimKind.Attach, host.Uid, att.Def.Code);
            Ui.Refresh();
            return true;
        }

        public List<Card> W72Enemies()
        {
            var list = new List<Card>();
            if (Villain != null) list.Add(Villain);
            foreach (Card m in Minions) if (m != null && m.Def != null) list.Add(m);
            return list;
        }

        /// <summary>약한 자를 찾아라(40089) — 다음 빌런 공격에 압살을 강제한다.</summary>
        public bool W72ForceOverkillNextAttack { get; set; }

        /// <summary>아무 자원 1개를 낸다(손패 카드 1장 버리기).</summary>
        public bool W72SpendAnyResource(string title = null)
        {
            return W72SpendAnyResources(1, title);
        }

        /// <summary>짓밟고 지나가기(40128) — 저거너트가 동료를 실제로 공격한다(부스트 포함).</summary>
        public void W72VillainAttacksAlly(Card ally, string source)
        {
            if (GameEnded || Villain == null || ally == null) return;
            if (Villain.Stunned)
            {
                Villain.Status &= ~Status.Stunned;
                Say($"{Josa.Iga(Villain.Name)} 기절 상태라 공격하지 못합니다. (기절 제거)");
                Ui.Animate(AnimKind.Status, Villain.Uid, "기절!");
                Ui.Refresh();
                Ui.Pause(320);
                return;
            }
            // 결정(2026-12-26) — 부스트 전부 금지 예약이 있으면 이 공격도 추가분까지 금지.
            bool allyBoostForbidden = Wave2SkipBoostForAttack;
            Wave2SkipBoostForAttack = false;
            int boostN = allyBoostForbidden ? 0 : 1 + ExtraBoostCards() + VillainExtraBoostCards;
            VillainExtraBoostCards = 0;
            DeferAttackBoost(Villain, boostN, () => DrawBoostCards(boostN, source, BoostKind.Attack, VillainAtk, boostForbidden: allyBoostForbidden), allyBoostForbidden);   // 구간5B
            AttackPlayer(VillainAtk, EnemyAttackHasOverkill(Villain), false, source, true, Villain, ally);
        }

        /// <summary>잡동사니 속에 숨은(40106) — 피해를 대신 받고, 3점 이상이면 공격.
        /// 웨이브7 검수 B — 호출처가 없어 카드가 무효였다. DealDamage에서 부른다.
        /// 공격 대상은 '방금 이곳에 놓인 피해를 준 플레이어'라 지금 활성 플레이어로 본다.</summary>
        public bool W72ClutterIntercept(Card enemy, ref int amount, string source)
        {
            if (enemy == null || enemy.Def == null || amount <= 0) return false;
            if (enemy != Villain && !Minions.Contains(enemy)) return false;
            Card att = enemy.Attachments.FirstOrDefault(a => a.Def != null && a.Def.Code == "40106" && !IsTextBlanked(a));
            if (att == null) return false;
            att.Counters += amount;   // 이곳의 피해
            Say($"잡동사니 속에 숨은: 피해 {amount}점을 이 카드가 받습니다. ({att.Counters}/3)");
            amount = 0;
            if (att.Counters >= 3 && !GameEnded)
            {
                Say("잡동사니 속에 숨은: 피해 3점 이상 — 장착된 적이 공격합니다.");
                enemy.Attachments.Remove(att);
                att.Host = null;
                ToEncounterDiscard(att);
                // 정리2 묶음2 근사9 — 공격 대상은 방금 피해를 준 플레이어다.
                // 출처 조종자(타격자·해결 중 이벤트·효과 범위)를 우선 쓰고,
                // 이름 탐색은 폴백, 그래도 못 찾으면 활성 플레이어.
                PlayerState dealer = DamageSourcePlayer(source);
                if (dealer == null) { RecordSourceFallback("잡동사니 속에 숨은 피해자 미확정", source); dealer = Active; }
                if (dealer != null && dealer.Defeated && Active != null && !Active.Defeated)
                    dealer = Active;
                using (As(dealer))
                {
                    if (enemy == Villain) VillainAttacks("잡동사니 속에 숨은");
                    else MinionAttack(enemy, false, false, 0, true);
                }
            }
            return true;
        }

        /// <summary>웨이브7 검수 B — 적 피해 조정: 노출된 저거너트(40122b) 정신 자원 카드 +1,
        /// 티타늄 외골격(40091) 한 번의 공격 최대 2점. 잡동사니(40106)가 가로채면 true.</summary>
        public bool W72AdjustEnemyDamage(Card target, ref int amount, string source)
        {
            if (target == null || target.Def == null || amount <= 0) return false;
            if (target != Villain && !Minions.Contains(target)) return false;
            if (W72RangeDamageAdjust(target, ref amount, source)) return true;   // 웨이브7 검수 C 40132·40144·40146·40153·40156·40182
            if (amount <= 0) return true;
            if (W72ClutterIntercept(target, ref amount, source)) return true;
            if (target == Villain && Villain.Attachments.Any(a => a.Def != null && a.Def.Code == "40122b" && !IsTextBlanked(a)))
            {
                // 정리2 묶음2 근사10 — 인쇄 자원 출처 판정은 근사7 공용 헬퍼로 합쳤다.
                // 해결 중 이벤트·타격자·효과 출처 범위를 우선 보고 이름은 폴백이다.
                bool mental = SourceHasPrintedResource("mental", source);
                if (mental)
                {
                    amount += 1;
                    Say("노출된 저거너트: 정신 자원 카드의 피해 +1");
                }
            }
            if (target.Attachments.Any(a => a.Def != null && a.Def.Code == "40091" && !IsTextBlanked(a)))
            {
                // 구간38 E9 — 업그레이드·행동 공격도 StrikeAndRetaliate 경유라 공격자 기록으로 인식한다.
                bool isAttack = GmwCurrentStrikeAttacker != null ||
                                (ResolvingEventCard != null && HasTrait(ResolvingEventCard, "Attack")) ||
                                source == "기본 공격" ||
                                AllPlay.Any(c => c.Def != null && c.Def.Kind == CardType.Ally && c.Name == source);
                if (isAttack && amount > 2)
                {
                    Say($"티타늄 외골격: 한 번의 공격에서 최대 2점만 받습니다. ({amount} → 2)");
                    amount = 2;
                }
            }
            return false;
        }
        // ══════════════════════════════════════════ 웨이브7 검수 C (40131~40190)

        /// <summary>초능력 장착(비행·괴력·텔레파시)이 부여하는 특성.</summary>
        public bool W72GrantedTrait(Card c, string key)
        {
            if (c == null || c.Attachments == null) return false;
            if (string.Equals(key, "Aerial", StringComparison.OrdinalIgnoreCase))
                return c.Attachments.Any(a => a.Def != null && a.Def.Code == "40151" && !IsTextBlanked(a));
            if (string.Equals(key, "Brute", StringComparison.OrdinalIgnoreCase))
                return c.Attachments.Any(a => a.Def != null && a.Def.Code == "40155" && !IsTextBlanked(a));
            if (string.Equals(key, "Psionic", StringComparison.OrdinalIgnoreCase))
                return c.Attachments.Any(a => a.Def != null && a.Def.Code == "40159" && !IsTextBlanked(a));
            return false;
        }

        public int W72SuperpowerCount =>
            Villain == null ? 0 : Villain.Attachments.Count(a => a.Def != null && HasTrait(a, "Superpower") && !IsTextBlanked(a));

        /// <summary>손패의 그 자원 수(만능은 세지 않는다 — '손에 있는 [energy] 자원' 문구).</summary>
        public int W72HandResourceCount(PlayerState p, string kind)
        {
            if (p == null) return 0;
            return p.Hand.Where(c => c.Def != null)
                         .Sum(c => c.Def.Res.Count(r => string.Equals(r, kind, StringComparison.OrdinalIgnoreCase)));
        }

        public bool W72IsAttackDamage(string source)
        {
            if (GmwCurrentStrikeAttacker != null) return true;
            if (ResolvingEventCard != null && HasTrait(ResolvingEventCard, "Attack")) return true;
            if (source == "기본 공격") return true;
            return source != null && AllPlay.Any(c => c.Def != null && c.Def.Kind == CardType.Ally && c.Name == source);
        }

        /// <summary>구간39 P1 — "피해를 받을 수 없다"(40132·40146·40153)와 상수 감소(40156)는
        /// 강인함보다 먼저 판정한다. 받을 수 없거나 0으로 줄면 강인함을 잃지 않는다
        /// (RRG Tough: 방어력으로 0이 되면 강인함을 잃지 않는 것과 같은 이치).
        /// DealDamage가 강인함 처리 앞에서 부른다. true면 피해가 이미 처리됐다.
        /// 방지 불가 피해에도 면역은 적용되고, 감소만 건너뛴다.</summary>
        public bool W72DamageImmuneOrReduce(Card target, ref int amount, string source, bool unpreventable)
        {
            if (target == null || target.Def == null || amount <= 0) return false;
            // 40132 블랙 톰 — 버드나무가 있으면 피해 불가.
            if (target.Def.Code == "40132" && !IsTextBlanked(target) &&
                Minions.Any(m => m.Def != null && m.Def.Code == "40133"))
            {
                Say("블랙 톰 캐시디: '기어드는 버드나무'가 있어 피해를 받지 않습니다.");
                amount = 0;
                return true;
            }
            if (target != Villain) return false;
            // 40146 순간이동으로 사라짐 — 시니스터 피해 불가.
            if (SideSchemes.Any(sch => sch.Def != null && sch.Def.Code == "40146" && !IsTextBlanked(sch)))
            {
                Say("순간이동으로 사라짐: 미스터 시니스터는 피해를 받지 않습니다.");
                amount = 0;
                return true;
            }
            // 40153 손이 닿지 않는 — 비행 공격자/공격·원거리 공격만 피해 가능.
            if (Villain.Attachments.Any(a => a.Def != null && a.Def.Code == "40153" && !IsTextBlanked(a)))
            {
                Card attacker = GmwCurrentStrikeAttacker;
                bool aerial = (attacker != null && HasTrait(attacker, "Aerial")) ||
                              (attacker != null && attacker == Identity && Active != null && Active.Aerial) ||
                              (ResolvingEventCard != null && HasTrait(ResolvingEventCard, "Aerial"));
                bool ranged = attacker != null && AttackHasRanged(attacker);
                if (!aerial && !ranged)
                {
                    Say("손이 닿지 않는: [[비행]] 공격자/공격이나 원거리 공격이 아니면 빌런은 피해를 받지 않습니다.");
                    amount = 0;
                    return true;
                }
            }
            // 40156 난공불락 — 각 공격 피해 -1.
            if (!unpreventable && W72IsAttackDamage(source) &&
                Villain.Attachments.Any(a => a.Def != null && a.Def.Code == "40156" && !IsTextBlanked(a)))
            {
                amount = Math.Max(0, amount - 1);
                Say($"난공불락: 공격 피해 -1 (피해 {amount})");
                if (amount <= 0) return true;
            }
            return false;
        }

        /// <summary>40144 변장, 40182 공격 피해 조정.
        /// W72AdjustEnemyDamage 맨 앞에서 부른다(강인함 뒤 — 구간39 P1: 강제 난입
        /// "대신" 효과는 얼음 벽 결정과 같이 강인함이 먼저 막는다).
        /// true면 피해가 이미 처리됐다.</summary>
        public bool W72RangeDamageAdjust(Card target, ref int amount, string source)
        {
            if (target == null || target.Def == null || amount <= 0) return false;
            if (target == Villain)
            {
                // 40144 시니스터의 변장 — 플레이어가 주는 피해만. 강인함이 먼저 막는 경로는 제외.
                Card disguise = Villain.Attachments.FirstOrDefault(a => a.Def != null && a.Def.Code == "40144" && !IsTextBlanked(a));
                if (disguise != null && !target.Tough && W72DamageFromPlayer(source))
                {
                    Villain.Attachments.Remove(disguise);
                    disguise.Host = null;
                    ToEncounterDiscard(disguise);
                    // 정리2 묶음2 근사11 — [mental][mental]을 낼 수 있는 쪽은
                    // 피해를 준 플레이어(that player)다. 출처 조종자 기준으로 묻고 낸다.
                    PlayerState dealer = DamageSourcePlayer(source);
                    if (dealer == null) { RecordSourceFallback("시니스터의 변장 피해자 미확정", source); dealer = Active; }
                    using (As(dealer))
                    {
                        var ask = new ChoicePrompt
                        {
                            Title = "시니스터의 변장",
                            Message = "[mental][mental] 자원을 소비하지 않으면 이 피해를 남은 체력이 가장 적은 아군 캐릭터가 대신 받습니다.",
                            PreviewCode = "40144",
                            Cancelable = false
                        };
                        ask.Add("[mental][mental] 자원을 소비한다" + (W72CanSpendMental(2) ? "" : " (낼 수 없음)"));
                        ask.Add("아군 캐릭터가 대신 받는다");
                        if (Choose(ask) == 0 && W72SpendMental(2))
                        {
                            Say("시니스터의 변장: [mental][mental] 자원을 소비해 피해를 그대로 줍니다. (변장 버림)");
                        }
                        else
                        {
                            Card victim = W72LowestHpFriendly();
                            if (victim != null)
                            {
                                Say($"시니스터의 변장: 피해 {amount}점을 {Josa.QIga(victim.Name)} 대신 받습니다. (변장 버림)");
                                int dmg = amount;
                                amount = 0;
                                DealDamage(victim, dmg, false, "시니스터의 변장");
                                return true;
                            }
                            Say("시니스터의 변장: 대신 받을 아군 캐릭터가 없습니다. (변장 버림)");
                        }
                    }
                }
            }
            // 40182 썸벨리나 — [[타이니]] 공격자가 아니면 각 공격 피해 -1.
            if (target.Def.Code == "40182" && W72IsAttackDamage(source))
            {
                Card attacker = GmwCurrentStrikeAttacker;
                bool tiny = attacker != null && HasTrait(attacker, "Tiny");
                if (!tiny)
                {
                    amount = Math.Max(0, amount - 1);
                    Say($"썸벨리나: 공격 피해 -1 (피해 {amount})");
                    if (amount <= 0) return true;
                }
            }
            return false;
        }

        public bool W72DamageFromPlayer(string source)
        {
            // 보복·결과 피해는 기존 판정대로 플레이어 피해로 세지 않는다.
            if (source == "보복" || source == "결과 피해") return false;
            // 정리2 묶음2 근사11 — 출처 조종자가 확정되면 플레이어 피해다
            // (빌런 페이즈의 플레이어 난입 피해도 포함).
            if (DamageSourcePlayer(source) != null) return true;
            if (source == "기본 공격") return true;
            // 출처가 조우 측으로 확정되면 플레이어 피해가 아니다.
            if (GmwCurrentStrikeAttacker != null && Enemies.Contains(GmwCurrentStrikeAttacker)) return false;
            if (ResolvingEventCard != null && ResolvingEventCard.Def != null &&
                ResolvingEventCard.Def.Faction == Faction.Encounter) return false;
            if (CurrentEffectSourceCard != null && CurrentEffectSourceCard.Def != null &&
                CurrentEffectSourceCard.Def.Faction == Faction.Encounter) return false;
            // 구간39 A6 — 출처가 조우 카드(부가 음모·하수인·빌런 장착물) 이름이면 플레이어 피해가 아니다.
            if (source != null && (SideSchemes.Any(c => c.Def != null && c.Name == source) ||
                Minions.Any(c => c.Def != null && c.Name == source) ||
                (Villain != null && Villain.Attachments.Any(c => c.Def != null && c.Name == source))))
                return false;
            // 출처를 모르면 조우 효과 플래그로 가른다. 종전의 "플레이어 페이즈면
            // 플레이어 피해" 추정은 빌런 페이즈 플레이어 피해를 놓치고, 플레이어
            // 페이즈에 끼어든 조우 효과 피해를 오인해 변장을 소모할 수 있었다.
            return !InEncounterEffect;
        }

        public Card W72LowestHpFriendly()
        {
            var list = new List<Card>();
            foreach (PlayerState p in PlayersInPlayerOrder())
            {
                if (p.Defeated) continue;
                if (p.Identity != null) list.Add(p.Identity);
                list.AddRange(p.Play.Where(c => c.Def != null && c.Def.Kind == CardType.Ally));
            }
            if (list.Count == 0) return null;
            int best = list.Min(c => Math.Max(0, c.MaxHp - c.Damage));
            var cand = list.Where(c => Math.Max(0, c.MaxHp - c.Damage) == best).ToList();
            if (cand.Count == 1) return cand[0];
            var ask = new ChoicePrompt { Title = "시니스터의 변장", Message = "피해를 대신 받을 캐릭터를 고르세요.", Cancelable = false };
            foreach (Card c in cand) ask.Add(c.Name + " (남은 체력 " + Math.Max(0, c.MaxHp - c.Damage) + ")", c);
            int idx = Choose(ask);
            return idx >= 0 && idx < cand.Count ? cand[idx] : cand[0];
        }

        /// <summary>40169 정신 전이 — 스트라이프가 피해를 받은 뒤 장착 캐릭터도 같은 피해.</summary>
        public void W72AfterVillainDamage(Card target, int real)
        {
            if (GameEnded || real <= 0 || target == null || target != Villain) return;
            if (Villain.Def == null || !(Villain.Def.Code == "40163" || Villain.Def.Code == "40164" || Villain.Def.Code == "40165")) return;
            var hosts = new List<Card>();
            foreach (PlayerState p in Players)
            {
                if (p.Identity != null) hosts.Add(p.Identity);
                hosts.AddRange(p.Play.Where(c => c.Def != null && c.Def.Kind == CardType.Ally));
            }
            foreach (Card host in hosts)
            {
                // 구간40 E9 — 사본마다 각각 발동한다(2P에서 호프에게 2장 붙을 수 있다).
                foreach (Card att in host.Attachments.Where(a => a.Def != null && a.Def.Code == "40169" && !IsTextBlanked(a)).ToList())
                {
                    host.Attachments.Remove(att);
                    att.Host = null;
                    ToEncounterDiscard(att);
                    Say($"정신 전이: 스트라이프가 피해 {real}점을 받아 '{host.Name}'도 같은 피해를 받습니다. (전이 버림)");
                    DealDamage(host, real, false, "정신 전이");
                    if (GameEnded) return;
                }
            }
        }

        /// <summary>하수인 공격/암약 보정(40145 시니스터 병사 · 40185 드래고니스 활성화).</summary>
        public int W72MinionAtkBonus(Card m, bool activation)
        {
            if (m == null || m.Def == null || IsTextBlanked(m)) return 0;
            if (m.Def.Code == "40145") return W72SuperpowerCount;
            if (m.Def.Code == "40185" && activation) return W72HandResourceCount(Active, "energy");
            return 0;
        }

        public int W72MinionSchBonus(Card m, bool activation)
        {
            if (m == null || m.Def == null || IsTextBlanked(m)) return 0;
            if (m.Def.Code == "40145") return W72SuperpowerCount;
            if (m.Def.Code == "40185" && activation) return W72HandResourceCount(Active, "energy");
            return 0;
        }

        /// <summary>40187 리퍼 — 공격할 때 손패 [mental] 수로 기절/소진.</summary>
        public void W72BeforeMinionAttack(Card m)
        {
            if (GameEnded || m == null || m.Def == null || m.Def.Code != "40187" || IsTextBlanked(m)) return;
            int mental = W72HandResourceCount(Active, "mental");
            if (mental >= 2)
            {
                Say($"리퍼: 손에 [mental] 자원 {mental}개 — 아이덴티티를 기절시킵니다.");
                W72Stun(Identity, "리퍼");
            }
            if (mental >= 4 && Identity != null && !Identity.Exhausted)
            {
                Identity.Exhausted = true;
                Say("리퍼: [mental] 자원 4개 이상 — 아이덴티티를 소진합니다.");
            }
            Ui.Refresh();
        }

        /// <summary>하수인이 공격한 뒤(40133 버드나무 · 40186 포어암 · 40188 사무라이).</summary>
        public void W72AfterMinionAttack(Card m, Card damaged)
        {
            if (GameEnded || m == null || m.Def == null || IsTextBlanked(m)) return;
            switch (m.Def.Code)
            {
                case "40133":
                    if (damaged != null)
                    {
                        Say($"기어드는 버드나무: 공격해 피해를 준 {Josa.QEul(damaged.Name)} 기절시킵니다.");
                        W72Stun(damaged, "기어드는 버드나무");
                    }
                    break;
                case "40186":
                    {
                        int x = W72HandResourceCount(Active, "physical");
                        if (x > 0)
                        {
                            Say($"포어암: 손에 [physical] 자원 {x}개 — 덱 맨 위 카드 {x}장을 버립니다.");
                            for (int i = 0; i < x && !GameEnded; i++) DiscardTopCard("포어암");
                        }
                        break;
                    }
                case "40188":
                    {
                        m.Counters++;
                        int n = m.Counters;
                        var pool = Play.Where(c => c.Def != null && !c.Def.Permanent && c.Def.Cost >= n &&
                            (c.Def.Kind == CardType.Ally || c.Def.Kind == CardType.Upgrade ||
                             c.Def.Kind == CardType.Support)).ToList(); // 영속 제외
                        var ask = new ChoicePrompt
                        {
                            Title = "사무라이",
                            Message = $"충전 카운터 {n}개. 고르세요.",
                            PreviewCode = "40188",
                            Cancelable = false
                        };
                        ask.Add($"피해 {n}점을 받는다");
                        ask.Add(pool.Count > 0 ? $"인쇄 비용 {n} 이상인 조종 카드 1장을 버린다" : "버릴 수 있는 카드가 없다");
                        if (pool.Count > 0 && Choose(ask) == 1)
                        {
                            Card pick = pool.Count == 1 ? pool[0] : PickCharacter("사무라이 — 버릴 카드", pool, true) ?? pool[0];
                            DiscardFromPlay(pick, "사무라이");
                            Say($"사무라이: {Josa.QEul(pick.Name)} 버립니다.");
                        }
                        else
                        {
                            Say($"사무라이: 충전 카운터 {n}개만큼 피해 {n}점을 받습니다.");
                            DealDamage(Identity, n, false, "사무라이");
                        }
                        break;
                    }
            }
            Ui.Refresh();
        }

        /// <summary>40181 템포 — 활성화한 뒤 손패 수의 2배만큼 덱 위 버림.</summary>
        public void W72AfterMinionActivation(Card m)
        {
            if (GameEnded || m == null || m.Def == null || m.Def.Code != "40181" || IsTextBlanked(m)) return;
            if (!SmMinionActivationProceeded) return;
            int n = (Active != null ? Active.Hand.Count : 0) * 2;
            if (n <= 0) return;
            Say($"템포: 활성화한 뒤 손패 {Active.Hand.Count}장의 2배인 덱 맨 위 카드 {n}장을 버립니다.");
            for (int i = 0; i < n && !GameEnded; i++) DiscardTopCard("템포");
            Ui.Refresh();
        }

        /// <summary>구간39 E1 — 기세(40123) 히어로 반응: 저거너트가 당신을 공격한 뒤
        /// 그 공격으로 준 피해 1점마다 자원 1개를 내고 이 카드를 버린다.
        /// damageDealt는 방어·방지 뒤 실제로 준 피해(동료 방어분·압살 초과분 포함)다.</summary>
        public void W72OfferHeadOfSteamResponse(int damageDealt)
        {
            if (GameEnded || Villain == null || !IsJuggernautScenario) return;
            if (Active == null || Active.Form != Form.Hero) return;
            Card steam = Villain.Attachments.FirstOrDefault(a => a.Def != null && a.Def.Code == "40123" && !IsTextBlanked(a));
            if (steam == null) return;
            int cost = Math.Max(0, damageDealt);
            if (BuildPaymentOptions(null).Where(o => o.Value > 0).Sum(o => o.Value) < cost) return;
            var ask = new ChoicePrompt
            {
                Title = "기세",
                Message = $"저거너트가 공격해 피해 {cost}점을 줬습니다. 자원 {cost}개를 내고 '기세'를 버릴까요?",
                PreviewCode = "40123",
                CancelLabel = "넘어간다"
            };
            ask.Add($"자원 {cost}개를 내고 버린다");
            if (Choose(ask) != 0) return;
            if (!W72SpendAnyResources(cost, "기세")) return;
            Villain.Attachments.Remove(steam);
            steam.Host = null;
            ToEncounterDiscard(steam);
            Say("기세: 자원을 내고 이 카드를 버립니다.");
            Ui.Refresh();
        }

        /// <summary>40157 던져진 물체 — 빌런이 공격한 뒤 버린다.</summary>
        public void W72AfterVillainAttack()
        {
            if (Villain == null) return;
            foreach (Card att in Villain.Attachments.Where(a => a.Def != null && a.Def.Code == "40157" && !IsTextBlanked(a)).ToList())
            {
                Villain.Attachments.Remove(att);
                att.Host = null;
                ToEncounterDiscard(att);
                Say("던져진 물체: 빌런이 공격한 뒤 이 카드를 버립니다.");
            }
        }

        /// <summary>구간38 A3 — 중화기(40090) 히어로 반응: 장착된 적을 공격한 뒤에만
        /// 같은 종류 자원 2개를 내고 버릴 수 있다.</summary>
        public bool W72HeavyArmamentResponseOpen;

        public void W72OfferHeavyArmament(Card attacker, Card target)
        {
            if (GameEnded || attacker == null || target == null) return;
            PlayerState p = Players.FirstOrDefault(q => q != null && q.Identity == attacker);
            if (p == null || p.Form != Form.Hero) return;   // "당신이 공격한 뒤" — 히어로 본인 공격
            Card heavy = target.Attachments.FirstOrDefault(a => a.Def != null && a.Def.Code == "40090" && !IsTextBlanked(a));
            if (heavy == null) return;
            using (As(p))
            {
                var ask = new ChoicePrompt
                {
                    Title = "중화기",
                    Message = "장착된 적을 공격했습니다. 같은 종류의 자원 2개를 소비해 중화기를 버릴까요?",
                    PreviewCode = "40090",
                    CancelLabel = "넘어간다"
                };
                ask.Add("자원 2개를 내고 버린다");
                if (Choose(ask) != 0) return;
                W72HeavyArmamentResponseOpen = true;
                try { ActivateAttachment(heavy); }
                finally { W72HeavyArmamentResponseOpen = false; }
            }
        }

        /// <summary>40165 스트라이프 (III) — 당신이 공격한 뒤 가장 많은 종류 수만큼 피해.</summary>
        public void W72AfterPlayerAttack(Card attacker, Card target)
        {
            W72OfferHeavyArmament(attacker, target);   // 구간38 A3
            if (GameEnded || target == null || target.Def == null || target.Def.Code != "40165") return;
            if (attacker == null) return;
            PlayerState p = ControllerOf(attacker) ?? Active;
            if (p == null) return;
            int x = W72MostCommonTypeCount(p);
            if (x <= 0) return;
            using (As(p))
            {
                Say($"스트라이프 (III): 공격한 뒤 가장 많은 종류 {x}장만큼 피해 {x}점을 받습니다.");
                DealDamage(p.Identity, x, false, "스트라이프 (III)");
            }
        }

        /// <summary>준비 불가(40131 호프 · 40160 서포트 · 40161 동료).</summary>
        public bool W72CannotReady(Card c)
        {
            if (c == null || c.Def == null) return false;
            if (c.Def.Code == "40130" && SideSchemes.Any(s => s.Def != null && s.Def.Code == "40131")) return true;
            PlayerState owner = c.Owner ?? ControllerOf(c);
            if (owner == null) return false;
            if (c.Def.Kind == CardType.Support && owner.Play.Any(x => x.Def != null && x.Def.Code == "40160")) return true;
            if (c.Def.Kind == CardType.Ally && owner.Play.Any(x => x.Def != null && x.Def.Code == "40161")) return true;
            // 2026-12-15 의무 감사 — 입담 좋은 용병(44032) 동료 준비 불가(자연 준비 포함).
            if (c.Def.Kind == CardType.Ally && owner.Play.Any(x => x.Def != null && x.Def.Code == "44032")) return true;
            return false;
        }

        /// <summary>손패 크기 보정(40167 +2 · 40181 템포 교전 중 +1).</summary>
        public int W72HandBonus(PlayerState p)
        {
            int v = 0;
            if (MainScheme != null && MainScheme.Def != null && MainScheme.Def.Code == "40167b") v += 2;
            if (p != null && Minions.Any(m => m.Def != null && m.Def.Code == "40181" && m.EngagedWith == p && !IsTextBlanked(m))) v += 1;
            return v;
        }

        /// <summary>비용 증가(40167 모든 플레이어 카드 +1 · 40172 동료/서포트 +2).</summary>
        public int W72CostIncrease(CardDef def)
        {
            if (def == null) return 0;
            int v = 0;
            if (MainScheme != null && MainScheme.Def != null && MainScheme.Def.Code == "40167b") v += 1;
            if ((def.Kind == CardType.Ally || def.Kind == CardType.Support) && Identity != null &&
                Identity.Attachments.Any(a => a.Def != null && a.Def.Code == "40172" && !IsTextBlanked(a))) v += 2;
            return v;
        }

        /// <summary>카드 플레이 뒤(40170·40171·40172·40184).</summary>
        public void W72AfterCardPlayed(Card card, PlayerState controller) => W72AfterCardPlayedCore(card, controller, false);

        /// <summary>구간40 A1 — 효과로 플레이에 놓인 카드도 "enters play" 트리거(40171·40184)를 받는다.
        /// "play" 문면인 40170·40172는 제외한다.</summary>
        public void W72AfterCardEntersPlay(Card card, PlayerState controller) => W72AfterCardPlayedCore(card, controller, true);

        private void W72AfterCardPlayedCore(Card card, PlayerState controller, bool entersOnly)
        {
            if (GameEnded || card == null || card.Def == null || controller == null) return;
            using (As(controller))
            {
                // 40171 정신의 덫 — 동료/업그레이드/서포트는 소진된 채 들어온다.
                if ((card.Def.Kind == CardType.Ally || card.Def.Kind == CardType.Upgrade ||
                     card.Def.Kind == CardType.Support) && (controller.Play.Contains(card) || card.Host != null) &&
                    controller.Identity != null &&
                    controller.Identity.Attachments.Any(a => a.Def != null && a.Def.Code == "40171" && !IsTextBlanked(a)) &&
                    !card.Exhausted)
                {
                    card.Exhausted = true;
                    Say($"정신의 덫: {Josa.QIga(card.Name)} 소진된 채 플레이에 들어옵니다.");
                }
                // 40184 극단적 조치 — 플레이어 카드가 들어오면 인쇄 비용만큼 간접 피해.
                if (SideSchemes.Any(s => s.Def != null && s.Def.Code == "40184" && !IsTextBlanked(s)) &&
                    (controller.Play.Contains(card) || card.Host != null || SideSchemes.Contains(card)) && card.Def.Cost > 0)
                {
                    // 큰 변경 2 — 강제 반응이라 공개 중에는 연기 큐로 미룬다.
                    Card entered = card;
                    PlayerState enteredBy = controller;
                    DeferOtherAllyEnterReaction("극단적 조치", entered, true, () =>
                    {
                        if (GameEnded) return;
                        if (!SideSchemes.Any(s => s.Def != null && s.Def.Code == "40184" && !IsTextBlanked(s))) return;
                        using (As(enteredBy))
                        {
                            Say($"극단적 조치: '{entered.Name}'의 인쇄 비용 {entered.Def.Cost}만큼 간접 피해를 받습니다.");
                            W72Indirect(entered.Def.Cost, "극단적 조치");
                        }
                    });
                    if (GameEnded) return;
                }
                // 40170 정신 개조 — 이벤트/업그레이드 플레이 뒤 피해 1.
                if (!entersOnly && (card.Def.Kind == CardType.Event || card.Def.Kind == CardType.Upgrade) &&
                    controller.Identity != null &&
                    controller.Identity.Attachments.Any(a => a.Def != null && a.Def.Code == "40170" && !IsTextBlanked(a)))
                {
                    Say("정신 개조: 이벤트/업그레이드를 플레이해 피해 1점을 받습니다.");
                    DealDamage(controller.Identity, 1, false, "정신 개조");
                    if (GameEnded) return;
                }
                // 40172 사이오닉 기억상실 — 동료/서포트 플레이 뒤 아이덴티티 소진으로 버릴 수 있다.
                if (!entersOnly && (card.Def.Kind == CardType.Ally || card.Def.Kind == CardType.Support) &&
                    controller.Identity != null && !controller.Identity.Exhausted)
                {
                    Card att = controller.Identity.Attachments.FirstOrDefault(a => a.Def != null && a.Def.Code == "40172" && !IsTextBlanked(a));
                    if (att != null)
                    {
                        var ask = new ChoicePrompt
                        {
                            Title = "사이오닉 기억상실",
                            Message = "아이덴티티를 소진해 이 카드를 버릴까요?",
                            PreviewCode = "40172",
                            CancelLabel = "넘어간다"
                        };
                        ask.Add("소진하고 버린다");
                        if (Choose(ask) == 0)
                        {
                            controller.Identity.Exhausted = true;
                            controller.Identity.Attachments.Remove(att);
                            att.Host = null;
                            ToEncounterDiscard(att);
                            Say("사이오닉 기억상실: 아이덴티티를 소진하고 이 카드를 버립니다.");
                        }
                    }
                }
            }
            Ui.Refresh();
        }

        /// <summary>40170 정신 개조 — 회복한 뒤 [mental] 소비로 버릴 수 있다.</summary>
        public void W72AfterRecover()
        {
            if (GameEnded || Identity == null) return;
            Card att = Identity.Attachments.FirstOrDefault(a => a.Def != null && a.Def.Code == "40170" && !IsTextBlanked(a));
            if (att == null || !W72CanSpendMental(1)) return;
            var ask = new ChoicePrompt
            {
                Title = "정신 개조",
                Message = "[mental] 자원을 소비해 이 카드를 버릴까요?",
                PreviewCode = "40170",
                CancelLabel = "넘어간다"
            };
            ask.Add("[mental] 자원을 소비하고 버린다");
            if (Choose(ask) == 0 && W72SpendMental(1))
            {
                Identity.Attachments.Remove(att);
                att.Host = null;
                ToEncounterDiscard(att);
                Say("정신 개조: [mental] 자원을 소비하고 이 카드를 버립니다.");
                Ui.Refresh();
            }
        }

        // 40173 사이킥 관성 — 이번 단계 히어로 공격/저지 기록(플레이어별, 라벨 능력 포함).
        private readonly Dictionary<PlayerState, int> _w72HeroActStamp = new Dictionary<PlayerState, int>();
        private readonly Dictionary<PlayerState, int> _w72HeroActBits = new Dictionary<PlayerState, int>();
        public void W72NoteHeroBasic(bool attack)
        {
            PlayerState p = Active;
            if (p == null) return;
            int stamp = Round * 10 + (int)Phase;
            if (!_w72HeroActStamp.TryGetValue(p, out int cur) || cur != stamp)
            { _w72HeroActStamp[p] = stamp; _w72HeroActBits[p] = 0; }
            _w72HeroActBits[p] |= attack ? 1 : 2;
        }
        public bool W72HeroAttackedAndThwarted
        {
            get
            {
                PlayerState p = Active;
                if (p == null) return false;
                int stamp = Round * 10 + (int)Phase;
                return _w72HeroActStamp.TryGetValue(p, out int cur) && cur == stamp &&
                       _w72HeroActBits.TryGetValue(p, out int bits) && bits == 3;
            }
        }

        /// <summary>클릭 활성화 가능 여부(중앙 CanActivate 훅용, 2026-12-18).</summary>
        public bool W72IsActivatable(Card c)
        {
            if (c == null || c.Def == null) return false;
            switch (c.Def.Code)
            {
                case "40160":   // 꾸며낸 드라마(의무 일상 행동)
                case "40161":   // 불화의 씨앗(의무 일상 행동)
                case "40171":   // 정신의 덫(장착 일상 행동)
                case "40173":   // 사이킥 관성(장착 히어로 행동)
                case "40190b":  // 팀 결성 완료(환경 행동)
                case "40078":   // 뮤턴트 대학살 (2B) 행동
                case "40078b":
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>카드 클릭 행동(40160·40161 의무 · 40171·40173 장착 · 40190b 환경 · 40078b 메인 음모).</summary>
        public bool W72CardAction(Card c)
        {
            if (c == null || c.Def == null || GameEnded) return false;
            switch (c.Def.Code)
            {
                case "40160":
                    {
                        if (!Play.Contains(c)) return false;
                        if (Form != Form.AlterEgo) { Say("꾸며낸 드라마: 일상 행동이라 일상 형태여야 합니다."); Ui.Sound(SoundKind.Deny); return true; }
                        if (Identity == null || Identity.Exhausted) { Say("꾸며낸 드라마: 아이덴티티가 소진되어 있습니다."); Ui.Sound(SoundKind.Deny); return true; }
                        Identity.Exhausted = true;
                        int supports = Play.Count(x => x.Def != null && x.Def.Kind == CardType.Support);
                        for (int i = 0; i < supports && !GameEnded; i++) DiscardTopCard("꾸며낸 드라마");
                        Play.Remove(c);
                        ResetCard(c);
                        ToEncounterDiscard(c);
                        Say($"꾸며낸 드라마: 아이덴티티를 소진하고 서포트 {supports}장만큼 덱 위를 버려 이 카드를 버립니다.");
                        Ui.Refresh();
                        return true;
                    }
                case "40161":
                    {
                        if (!Play.Contains(c)) return false;
                        if (Form != Form.AlterEgo) { Say("불화의 씨앗: 일상 행동이라 일상 형태여야 합니다."); Ui.Sound(SoundKind.Deny); return true; }
                        if (!W72CanSpendMental(2)) { Say("불화의 씨앗: [mental][mental] 자원을 낼 수 없습니다."); Ui.Sound(SoundKind.Deny); return true; }
                        var ask = new ChoicePrompt { Title = "불화의 씨앗", Message = "[mental][mental] 자원을 소비해 이 카드를 버릴까요?", PreviewCode = "40161", CancelLabel = "취소" };
                        ask.Add("소비하고 버린다");
                        if (Choose(ask) != 0) return true;
                        if (!W72SpendMental(2)) return true;
                        Play.Remove(c);
                        ResetCard(c);
                        ToEncounterDiscard(c);
                        Say("불화의 씨앗: [mental][mental] 자원을 소비하고 이 카드를 버립니다.");
                        Ui.Refresh();
                        return true;
                    }
                case "40171":
                    {
                        if (Identity == null || !Identity.Attachments.Contains(c)) return false;
                        if (Form != Form.AlterEgo) { Say("정신의 덫: 일상 행동이라 일상 형태여야 합니다."); Ui.Sound(SoundKind.Deny); return true; }
                        var pool = new List<Card>();
                        if (!Identity.Exhausted) pool.Add(Identity);
                        pool.AddRange(Play.Where(x => x.Def != null && !x.Exhausted));
                        if (pool.Count < 3) { Say("정신의 덫: 소진할 수 있는 조종 카드가 3장 미만입니다."); Ui.Sound(SoundKind.Deny); return true; }
                        var chosen = new List<Card>();
                        while (chosen.Count < 3)
                        {
                            var rest = pool.Where(x => !chosen.Contains(x)).ToList();
                            Card pick = PickCharacter($"정신의 덫 — 소진할 카드 ({chosen.Count + 1}/3)", rest);
                            if (pick == null) return true;
                            chosen.Add(pick);
                        }
                        foreach (Card x in chosen) x.Exhausted = true;
                        Identity.Attachments.Remove(c);
                        c.Host = null;
                        ToEncounterDiscard(c);
                        Say("정신의 덫: 조종 카드 3장을 소진하고 이 카드를 버립니다.");
                        Ui.Refresh();
                        return true;
                    }
                case "40173":
                    {
                        if (Identity == null || !Identity.Attachments.Contains(c)) return false;
                        if (Form != Form.Hero) { Say("사이킥 관성: 히어로 행동이라 히어로 형태여야 합니다."); Ui.Sound(SoundKind.Deny); return true; }
                        if (!W72HeroAttackedAndThwarted)
                        {
                            Say("사이킥 관성: 이번 단계에 히어로가 공격과 저지를 모두 해야 버릴 수 있습니다.");
                            Ui.Sound(SoundKind.Deny);
                            return true;
                        }
                        Identity.Attachments.Remove(c);
                        c.Host = null;
                        ToEncounterDiscard(c);
                        Say("사이킥 관성: 이번 단계에 공격과 저지를 모두 해 이 카드를 버립니다.");
                        Ui.Refresh();
                        return true;
                    }
                case "40190b":
                    return W72TeamAssembledAction(c);
                case "40078":
                case "40078b":
                    {
                        // 뮤턴트 대학살 (2B) 행동: 몰록 동료 1명을 소진 →
                        // 조우 버린 더미의 '숨어!'를 조우 덱에 섞는다(2026-12-18 구현).
                        Card hide = EncounterDiscard.FirstOrDefault(x => x.Def != null && x.Def.Code == "40080");
                        if (hide == null) { Say("뮤턴트 대학살: 조우 버린 더미에 '숨어!'가 없습니다."); Ui.Sound(SoundKind.Deny); return true; }
                        var morlocks = AllPlay.Where(x => x.Def != null && x.Def.Code == "40079" && !x.Exhausted).ToList();
                        if (morlocks.Count == 0) { Say("뮤턴트 대학살: 소진할 수 있는 몰록 동료가 없습니다."); Ui.Sound(SoundKind.Deny); return true; }
                        Card pick = morlocks.Count == 1 ? morlocks[0]
                            : PickCharacter("뮤턴트 대학살 — 소진할 몰록 동료", morlocks);
                        if (pick == null) return true;
                        pick.Exhausted = true;
                        EncounterDiscard.Remove(hide);
                        hide.Zone = Zone.EncounterDeck;
                        EncounterDeck.Add(hide);
                        Shuffle(EncounterDeck);
                        Say("뮤턴트 대학살: 몰록 동료를 소진해 '숨어!'를 조우 덱에 섞습니다.");
                        Ui.Refresh();
                        return true;
                    }
                default:
                    return false;
            }
        }

        /// <summary>40190b 팀 결성 완료 — 조립 카운터 1개 제거, 각 플레이어가 비용 3 이하 동료 탐색.</summary>
        public bool W72TeamAssembledAction(Card env)
        {
            if (env == null || !AllPlay.Contains(env)) return false;
            if (env.Counters <= 0) { Say("팀 결성 완료: 조립 카운터가 없습니다."); Ui.Sound(SoundKind.Deny); return true; }
            var ask0 = new ChoicePrompt
            {
                Title = "팀 결성 완료",
                Message = "조립 카운터 1개를 제거해 각 플레이어가 덱과 버린 더미에서 인쇄 비용 3 이하의 동료 1명을 찾아 플레이에 놓을까요?",
                PreviewCode = "40190b",
                CancelLabel = "취소"
            };
            ask0.Add("카운터를 제거하고 동료를 찾는다");
            if (Choose(ask0) != 0) return true;
            env.Counters--;
            Say($"팀 결성 완료: 조립 카운터 1개를 제거합니다. (남은 {env.Counters})");
            foreach (PlayerState p in PlayersInPlayerOrder())
            {
                if (p.Defeated || GameEnded) continue;
                using (As(p))
                {
                    var pool = p.Deck.Concat(p.Discard)
                        .Where(x => x.Def != null && x.Def.Kind == CardType.Ally && x.Def.Cost <= 3)
                        .ToList();
                    if (pool.Count == 0) { Say($"팀 결성 완료: {p.Label} — 찾을 수 있는 동료가 없습니다."); continue; }
                    var ask = new ChoicePrompt
                    {
                        Title = "팀 결성 완료",
                        Message = $"{p.Label}: 플레이에 놓을 동료를 고르세요.",
                        PreviewCode = "40190b",
                        CancelLabel = "찾지 않는다"
                    };
                    foreach (Card x in pool) ask.Add(x.Name + " (비용 " + x.Def.Cost + ")", x);
                    int idx = Choose(ask);
                    if (idx < 0 || idx >= pool.Count) continue;
                    Card ally = pool[idx];
                    bool fromDeck = p.Deck.Contains(ally);
                    p.Deck.Remove(ally);
                    p.Discard.Remove(ally);
                    if (fromDeck) Shuffle(p.Deck);
                    ally.Zone = Zone.Play;
                    ally.Owner = p;
                    ally.Exhausted = false;
                    ally.Damage = 0;
                    if (!p.Play.Contains(ally)) p.Play.Add(ally);
                    Say($"팀 결성 완료: {Josa.Iga(p.Label)} {Josa.QEul(ally.Name)} 플레이에 놓습니다.");
                    // 구간53 A6 — 카드별 진입 핸들러만 부르면 공용 등장 반응
                    // (미끄러운 지면·유토피아 등)이 빠진다. 동료 한도를 먼저
                    // 적용하고 전체 OnAllyEnter를 탄다. OnAllyEnter가
                    // W72AfterCardEntersPlay(40171·40184)까지 부르므로 따로
                    // 부르지 않는다(이중 발동 방지).
                    EnforceAllyLimitAfterPlay(ally);
                    if (p.Play.Contains(ally) && !GameEnded)
                    {
                        bool prevByPlay = AllyEnteringByPlay;
                        AllyEnteringByPlay = false;
                        try { OnAllyEnter(ally); }
                        finally { AllyEnteringByPlay = prevByPlay; }
                    }
                }
            }
            Ui.Refresh();
            return true;
        }

        /// <summary>40160·40161 의무 — 플레이 영역에 남고 공개될 때 소진/쇄도.</summary>
        public bool W72ResolveObligation(Card c)
        {
            if (c == null || c.Def == null) return false;
            if (c.Def.Code != "40160" && c.Def.Code != "40161") return false;
            c.Zone = Zone.Play;
            c.Owner = Active;
            if (!Play.Contains(c)) Play.Add(c);
            Say($"의무 카드 {Josa.QIga(c.Name)} 플레이 영역에 놓입니다.");
            CardType kind = c.Def.Code == "40160" ? CardType.Support : CardType.Ally;
            int exhausted = 0;
            foreach (Card x in Play.Where(x => x.Def != null && x.Def.Kind == kind).ToList())
            {
                if (x.Exhausted) continue;
                x.Exhausted = true;
                exhausted++;
            }
            if (exhausted > 0)
                Say($"{c.Name}: 조종하는 {(kind == CardType.Support ? "서포트" : "동료")} {exhausted}장을 소진합니다.");
            else
            {
                Say($"{c.Name}: 소진한 카드가 없어 쇄도를 얻습니다.");
                Surge(c.Name);
            }
            Ui.Refresh();
            return true;
        }

        /// <summary>40189 뮤턴트 반란 돌격.</summary>
        public bool W72SchemeHasAssault(Card scheme)
        {
            return scheme != null && scheme.Def != null && scheme.Def.Code == "40189" && !IsTextBlanked(scheme);
        }

        /// <summary>40134 돈 벌기 — 버드나무 쇄도 부여(공개될 때만).</summary>
        public bool W72WillowSurge(Card m)
        {
            return m != null && m.Def != null && m.Def.Code == "40133" &&
                   SideSchemes.Any(s => s.Def != null && s.Def.Code == "40134" && !IsTextBlanked(s));   // 구간39 A5
        }

        /// <summary>40189 — 각 하수인은 강인함을 얻는다(들어올 때 강인함 상태).</summary>
        public void W72GrantMinionToughness(Card m)
        {
            if (m == null || m.Def == null || m.Tough) return;
            if (!SideSchemes.Any(s => s.Def != null && s.Def.Code == "40189" && !IsTextBlanked(s))) return;
            AddStatus(m, Status.Tough, "강인함");
            Say($"뮤턴트 반란: {Josa.QIga(m.Name)} 강인함을 얻습니다.");
        }

        public void W72GrantAllMinionToughness()
        {
            foreach (Card m in Minions.ToList()) W72GrantMinionToughness(m);
        }

    }
}
