using System;
using System.Collections.Generic;
using System.Linq;

namespace MarvelChampionsPC.Engine.Cards.Handlers
{
    /// <summary>
    /// 코어 · Wave 1(클로·울트론·악의 지배자들 등) **배반** 카드 핸들러.
    ///
    /// 기존 `Encounter.ResolveTreachery` 의 `switch (c.Def.Code)` 본문을 **글자 그대로** 옮긴 것이다.
    /// 로그 문구·호출 순서·연출·확률(Rng) 소비 순서를 한 글자도 바꾸지 않는다
    /// (조우 골든 715/715 — 배반 카드는 reveal·boost 두 변형으로 전수 확인).
    ///
    /// 팩: 코어·Wave 1 이라 `Pack` 을 적지 않았다. 디스패치 지점은
    /// `ResolveTreachery` 의 팩별 처리기(Wave2 → Wave1B → 크루 → Wave1) **뒤**, 옛 switch **자리**다.
    /// </summary>
    public static class CoreEncounterHandlers
    {
    }

    // ══════════════════════════════════════════════ 코어 세트

    /// <summary>01186 — 전진 — 빌런이 암약한다.</summary>
    [CardHandler("01186", Trigger = CardTrigger.Treachery)]
    public sealed class CoreTreachery_01186 : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery)
        {
            Game g = rt.Game;
            g.Say($"전진: {g.Villain.Name}이(가) 암약합니다.");
            g.VillainScheming("전진");
        }
    }

    /// <summary>01187 — 습격 — 빌런이 공격한다(일상 형태면 쇄도).</summary>
    [CardHandler("01187", Trigger = CardTrigger.Treachery)]
    public sealed class CoreTreachery_01187 : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery)
        {
            Game g = rt.Game;
            if (g.Form == Form.AlterEgo) { g.Surge("습격 (일상)"); return; }
            g.Say($"습격: {g.Villain.Name}이(가) 공격합니다.");
            // v1.8.4 — 카드 효과로 인한 빌런 공격도 활성화다. 부스트 카드를 정식으로 뽑는다(RRG 1.7).
            g.VillainAttacks("습격");
        }
    }

    /// <summary>01188 — 허를 찔림 — 업그레이드/서포트 1장을 버린다(없으면 쇄도).</summary>
    [CardHandler("01188", Trigger = CardTrigger.Treachery)]
    public sealed class CoreTreachery_01188 : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery)
        {
            Game g = rt.Game;
            var targets = g.HoodControlledCards(CardType.Upgrade, CardType.Support).Where(x => !x.Def.Permanent).ToList(); // 구간3 — 동료 장착 포함, 영속 제외
            if (targets.Count == 0) { g.Surge("허를 찔림"); return; }
            // 코어 재검사 — 강제 버리기라 선택 취소로 우회할 수 없다(취소하면 첫 후보를 버린다).
            Card t = g.PickCharacter("버릴 업그레이드/서포트", targets, true) ?? targets[0];
            g.Say($"허를 찔림: {t.Name}을(를) 버립니다.");
            g.DiscardFromPlay(t);
        }
    }

    /// <summary>01189 — 협공 — 빌런과 교전 중인 하수인이 모두 공격한다.</summary>
    [CardHandler("01189", Trigger = CardTrigger.Treachery)]
    public sealed class CoreTreachery_01189 : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery)
        {
            Game g = rt.Game;
            if (g.Form == Form.AlterEgo) { g.Surge("협공 (일상)"); return; }
            g.Say("협공: 빌런과 당신이 교전 중인 하수인이 모두 공격합니다.");
            // 히어로 공격은 활성화 — 부스트 카드를 뽑는다. 하수인은 부스트 없음(v1.8.4).
            g.VillainAttacks("협공");
            // v3.15.5 — 인쇄 공격력(g.AttackPlayer(m.Def.Atk)) 대신 하수인 공격 경로를 쓴다.
            //  ① 공격력 보정(경보·아지트·타이타니아 X 등) ② 교전 중인 하수인만
            //  ③ 공격 뒤 강제 반응(01129 · 01131 · 01181 · 01130 등)이 함께 발동한다.
            //  카드 효과 공격도 활성화라 소진한 하수인은 공격하지 않는다(MinionAttack에서 검사).
            foreach (Card m in g.Minions.Where(m => m != null && m.EngagedWith == g.Active).ToList())
            {
                if (g.GameEnded) break;
                g.MinionAttack(m, false, false);
            }
        }
    }

    /// <summary>01190 — 과거의 그림자 — 네메시스 세트를 소환하고 남은 조우 세트를 섞는다.</summary>
    [CardHandler("01190", Trigger = CardTrigger.Treachery)]
    public sealed class CoreTreachery_01190 : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery)
        {
            Game g = rt.Game;
            var names = new List<string>();
            // v3.12.1 — 원작 FAQ: 플레이 영역에 같은 이름(title)의 적이 있으면 네메시스 하수인은
            //   게임에 들어오지 못하고 따로 빼 둔 채(set-aside) 남는다.
            Func<Card, bool> sameTitleInPlay = x => x == null || x.Def == null ||
                g.Enemies.Any(e => e != null && e.Def != null && !ReferenceEquals(e, x) &&
                    string.Equals(e.Def.En, x.Def.En, StringComparison.OrdinalIgnoreCase));
            bool minionEntered = false;
            Card heldMinion = null;   // 이름 중복으로 등장하지 못해 따로 빼 둔 채 남는 하수인
            Card nemMinion = g.SetAside.FirstOrDefault(x => x.Def.Kind == CardType.Minion && (g.HeroDeck == null || string.IsNullOrEmpty(g.HeroDeck.NemesisMinion) || x.Def.Code == g.HeroDeck.NemesisMinion));
            if (nemMinion != null)
            {
                if (sameTitleInPlay(nemMinion))
                {
                    heldMinion = nemMinion;
                    g.Say($"과거의 그림자: 같은 이름의 적({nemMinion.Name})이 이미 플레이 영역에 있어 네메시스 하수인은 등장하지 않고 따로 빼 둔 채 남습니다.");
                }
                else
                {
                    g.SetAside.Remove(nemMinion);
                    nemMinion.Zone = Zone.Play;
                    g.PutMinion(nemMinion);
                    names.Add(nemMinion.Name);
                    minionEntered = true;
                }
            }
            else if (g.HeroDeck != null && !string.IsNullOrEmpty(g.HeroDeck.NemesisMinion) &&
                     // 코어 재검사 — 이미 게임에 나온 네메시스 카드를 새로 만들어내지 않는다
                     // (두 번째 '과거의 그림자'에서 격파된 하수인이 복제되던 문제).
                     !g.Minions.Any(m => m.Def.Code == g.HeroDeck.NemesisMinion) &&
                     !g.EncounterDeck.Any(m => m.Def.Code == g.HeroDeck.NemesisMinion) &&
                     !g.EncounterDiscard.Any(m => m.Def.Code == g.HeroDeck.NemesisMinion))
            {
                Card v = g.NewCard(g.HeroDeck.NemesisMinion);
                if (sameTitleInPlay(v))
                {
                    g.Say($"과거의 그림자: 같은 이름의 적({v.Name})이 이미 플레이 영역에 있어 네메시스 하수인은 등장하지 않습니다.");
                }
                else
                {
                    g.PutMinion(v);
                    names.Add(v.Name);
                    minionEntered = true;
                }
            }
            Card nemScheme = g.SetAside.FirstOrDefault(x => x.Def.Kind == CardType.SideScheme && (g.HeroDeck == null || string.IsNullOrEmpty(g.HeroDeck.NemesisScheme) || x.Def.Code == g.HeroDeck.NemesisScheme));
            if (nemScheme != null)
            {
                g.SetAside.Remove(nemScheme);
                g.PutSideScheme(nemScheme, "과거의 그림자");
                names.Add(nemScheme.Name);
            }
            else if (g.HeroDeck != null && !string.IsNullOrEmpty(g.HeroDeck.NemesisScheme) &&
                     !g.SideSchemes.Any(s => s.Def.Code == g.HeroDeck.NemesisScheme) &&
                     !g.EncounterDeck.Any(s => s.Def.Code == g.HeroDeck.NemesisScheme) &&
                     !g.EncounterDiscard.Any(s => s.Def.Code == g.HeroDeck.NemesisScheme))
            {
                g.PutSideScheme(g.NewCard(g.HeroDeck.NemesisScheme), "과거의 그림자");
            }
            // 남은 네메시스 조우 세트를 조우 덱에 섞는다(등장하지 못한 하수인은 따로 빼 둔 채 남긴다).
            // 코어 재검사 — 2인에서는 SetAside에 두 플레이어의 세트가 함께 있어, 전부를 섞으면
            // 다른 플레이어의 네메시스 세트까지 조우 덱에 들어갔다. 자기 세트 분량만 섞는다.
            var ownSet = g.HeroDeck != null ? CardDatabase.NemesisSet(g.HeroDeck.Key) : new List<string>();
            var quota = new Dictionary<string, int>();
            foreach (string code in ownSet) quota[code] = quota.TryGetValue(code, out int n) ? n + 1 : 1;
            if (nemMinion != null && quota.TryGetValue(nemMinion.Def.Code, out int qm)) quota[nemMinion.Def.Code] = qm - 1;
            if (nemScheme != null && quota.TryGetValue(nemScheme.Def.Code, out int qs)) quota[nemScheme.Def.Code] = qs - 1;
            bool shuffledAny = false;
            foreach (Card rest in g.SetAside.ToList())
            {
                if (ReferenceEquals(rest, heldMinion)) continue;   // 따로 빼 둔 하수인은 그대로 둔다
                if (ownSet.Count > 0)
                {
                    if (!quota.TryGetValue(rest.Def.Code, out int leftQuota) || leftQuota <= 0) continue;
                    quota[rest.Def.Code] = leftQuota - 1;
                }
                g.SetAside.Remove(rest);
                rest.Zone = Zone.EncounterDeck;
                g.EncounterDeck.Add(rest);
                shuffledAny = true;
            }
            if (shuffledAny)
            {
                g.Shuffle(g.EncounterDeck);
                g.Say("남은 네메시스 조우 세트를 조우 덱에 섞습니다.");
            }
            // v3.12.1 — 쇄도 조건은 "네메시스 하수인이 이 방법으로 게임에 들어오지 않았을 때"다.
            //   (부가 음모만 공개되어도, 하수인이 이름 중복으로 남아도 쇄도한다.)
            if (!minionEntered)
            {
                g.Surge("과거의 그림자");
            }
        }
    }

    /// <summary>01104 — 끈질긴 생명력 — 빌런을 4 회복(회복 못 하면 쇄도).</summary>
    [CardHandler("01104", Trigger = CardTrigger.Treachery)]
    public sealed class CoreTreachery_01104 : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery)
        {
            Game g = rt.Game;
            int before = g.Villain.Damage;
            g.Heal(g.Villain, 4);
            if (g.Villain.Damage == before) g.Surge("끈질긴 생명력");
        }
    }

    /// <summary>01105 — "난 강해" — 빌런이 강인함을 얻는다(이미 있으면 쇄도).</summary>
    [CardHandler("01105", Trigger = CardTrigger.Treachery)]
    public sealed class CoreTreachery_01105 : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery)
        {
            Game g = rt.Game;
            if (g.Villain.Tough) { g.Surge("\"난 강해\""); return; }
            g.AddStatus(g.Villain, Status.Tough, "강인함");
        }
    }

    /// <summary>01106 — 짓밟기 — 빌런이 공격하고 피해를 입은 캐릭터가 기절한다.</summary>
    [CardHandler("01106", Trigger = CardTrigger.Treachery)]
    public sealed class CoreTreachery_01106 : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery)
        {
            Game g = rt.Game;
            if (g.Form == Form.AlterEgo) { g.Surge("짓밟기 (일상)"); return; }
            g.Say($"짓밟기: {g.Villain.Name}이(가) 공격하고, 피해를 입은 캐릭터는 기절합니다.");
            g.VillainAttacks("짓밟기", true);
        }
    }

    /// <summary>01111 — 폭발 — '폭탄 소동'(01109)의 위협만큼 간접 피해.</summary>
    [CardHandler("01111", Trigger = CardTrigger.Treachery)]
    public sealed class CoreTreachery_01111 : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery)
        {
            Game g = rt.Game;
            Card bomb = g.SideSchemes.FirstOrDefault(s => s.Def.Code == "01109");
            if (bomb == null) { g.Surge("폭발"); return; }
            int x = bomb.Threat;
            g.Say($"폭발: 폭탄 소동의 위협 {x}만큼 피해를 나누어 입습니다.");
            // 코어 재검사 — "assign X damage among heroes and allies": 활성 플레이어만이 아니라
            // 전 플레이어의 히어로·동료 사이에서 나눈다(일상 형태 아이덴티티 제외).
            g.AssignDamage(x, "폭발", true);
        }
    }

    /// <summary>01112 — 오경보 — 혼란(이미 혼란이면 쇄도).</summary>
    [CardHandler("01112", Trigger = CardTrigger.Treachery)]
    public sealed class CoreTreachery_01112 : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery)
        {
            Game g = rt.Game;
            if (g.Identity.Confused) { g.Surge("오경보"); return; }
            g.AddStatus(g.Identity, Status.Confused, "혼란");
        }
    }

    // ══════════════════════════════════════════════ 클로 세트

    /// <summary>01122 — 클로의 복수 — 일상: 무작위 버리기 / 히어로: 클로가 공격.</summary>
    [CardHandler("01122", Trigger = CardTrigger.Treachery)]
    public sealed class CoreTreachery_01122 : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery)
        {
            Game g = rt.Game;
            if (g.Form == Form.AlterEgo)
            {
                if (g.Hand.Count > 0)
                {
                    Card lost = g.Hand[g.Rng.Next(g.Hand.Count)];
                    g.DiscardFromHand(lost, "클로의 복수");
                    g.Say($"클로의 복수: 손에서 {lost.Name}을(를) 무작위로 버립니다.");
                }
            }
            else
            {
                // 기절 — 공격 대신 기절을 제거한다(v1.8.3).
                if (g.Villain.Stunned)
                {
                    g.Villain.Status &= ~Status.Stunned;
                    g.Say("클로의 복수: 클로가 기절 상태라 공격하지 못합니다. (기절 제거)");
                    g.Ui.Animate(AnimKind.Status, g.Villain.Uid, "기절!");
                    g.Ui.Refresh();
                    return;
                }
                // 원문 "If this attack deals damage" — 동료가 방어해 맞은 피해도 센다.
                var beforeDmg = g.Players.SelectMany(p => new[] { p.Identity }.Concat(p.Play.Where(x => x.Def.Kind == CardType.Ally)))
                                       .Where(c => c != null).ToDictionary(c => c, c => c.Damage);
                g.Say("클로의 복수: 클로가 공격합니다.");
                g.VillainAttacks("클로의 복수");
                if (beforeDmg.Any(kv => kv.Key.Damage > kv.Value))
                    g.PlaceThreat(g.MainScheme, 1, "클로의 복수");
            }
        }
    }

    /// <summary>01123 — 음파 폭발 — 에·정·육 3자원을 내지 않으면 모든 캐릭터 소진.</summary>
    [CardHandler("01123", Trigger = CardTrigger.Treachery)]
    public sealed class CoreTreachery_01123 : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery)
        {
            Game g = rt.Game;
            // v1.8.7 — [energy] [mental] [physical] 각 1개를 요구한다.
            // (예전에는 조건이 없어 아무 자원 3개나 통과됐다.)
            var req = new PaymentRequest
            {
                Title = "음파 폭발",
                Message = "에너지·정신·육체 자원 3개를 소모하지 않으면, 당신이 조종하는 각 캐릭터가 소진됩니다.",
                Card = treachery.Def,
                Cost = 3,
                RequireMix = "emp",
                DiscountAllowed = false,
                CancelLabel = "자원을 쓰지 않는다"
            };
            req.Options.AddRange(g.BuildPaymentOptions(null));
            // v3.12.1 — 재정: 이미 모든 캐릭터가 소진 상태면 "캐릭터 소진"은 아무 효과가 없으므로 고를 수 없다.
            //   자원을 낼 수 있으면 내야 하고, 둘 다 불가하면 아무 일도 일어나지 않는다.
            bool anyUnexhausted = !g.Identity.Exhausted || g.Play.Any(x => x.Def.Kind == CardType.Ally && !x.Exhausted);
            // 코어 검수 D — 총량(3개 이상)이 아니라 조합으로 판정한다. 에너지 3개처럼
            // 종류가 모자라면 낼 수 없는 것이고, 만능 자원은 한 칸에만 배분된다
            // (PaymentRules.Satisfied — PaymentMeets는 만능 1개를 e·m·p에 동시 계산한다).
            bool canPay = PaymentRules.Satisfied("emp", req.Options);
            if (!anyUnexhausted)
            {
                if (!canPay)
                {
                    g.Say("음파 폭발: 자원도 낼 수 없고 소진할 캐릭터도 없어 아무 일도 일어나지 않습니다.");
                    return;
                }
                req.CancelLabel = null;   // 소진 선택지가 없으므로 취소할 수 없다
            }
            PaymentResult pay = g.Ui.Pay(req);
            // 코어 검수 D — 실제 낸 자원도 조합+총량으로 재확인한다.
            // (만능 1개+에너지 1개처럼 2개로 emp를 채운 것처럼 보이는 결제 차단)
            if (pay == null || pay.Cancelled || !PaymentRules.Satisfied("emp", pay.Used) || pay.Total < 3)
            {
                g.Identity.Exhausted = true;
                foreach (Card a in g.Play.Where(x => x.Def.Kind == CardType.Ally)) a.Exhausted = true;
                g.Say("음파 폭발: 자원을 쓰지 않아 모든 캐릭터가 소진됩니다.");
            }
            else
            {
                g.ApplyPayment(pay, 3);
                g.Say("음파 폭발: 자원을 소모해 막아냅니다.");
            }
        }
    }

    /// <summary>01124 — 음파 조작 — 일상: 빌런 4 회복(못 하면 쇄도) / 히어로: 피해 2 + 빌런 2 회복.</summary>
    [CardHandler("01124", Trigger = CardTrigger.Treachery)]
    public sealed class CoreTreachery_01124 : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery)
        {
            Game g = rt.Game;
            if (g.Form == Form.AlterEgo)
            {
                int before = g.Villain.Damage;
                g.Heal(g.Villain, 4);
                if (g.Villain.Damage == before) g.Surge("음파 조작 (일상)");
            }
            else
            {
                g.HitIdentity(2, "음파 조작");
                g.Heal(g.Villain, 2);
            }
        }
    }

    // ══════════════════════════════════════════════ 악의 지배자들 세트

    /// <summary>
    /// 01133 — 대혼란의 지배자들 —
    /// "<b>When Revealed</b>: Each [[Masters of Evil]] minion attacks the hero it is engaged with.
    ///  If no attacks were made this way, search the encounter deck and discard pile for a
    ///  [[Masters of Evil]] minion and put it into play engaged with you, then shuffle the encounter deck."
    /// v3.13.2 — 탐색은 코드 순서(01129→01132)가 아니라 **플레이어가 1장을 고르는** 것이고,
    /// 놓은 뒤에는 **조우 덱을 섞는다**(못 찾았어도 탐색했으면 섞는다).
    /// </summary>
    [CardHandler("01133", Trigger = CardTrigger.Treachery)]
    public sealed class CoreTreachery_01133 : ITreacheryHandler
    {
        /// <summary>
        /// 원작 특성 표기 — v3.15.5 부터 cards.json 도 영문 표준 표기("Masters of Evil.")를 쓴다.
        /// (옛 데이터의 "악의 지배자들." 도 TraitAliases 가 같은 특성으로 읽으므로 둘 다 통과한다.)
        /// </summary>
        internal const string MastersOfEvilTrait = "Masters of Evil";

        private static bool IsMastersMinion(Card c)
        {
            return c != null && c.Def != null && c.Def.Kind == CardType.Minion &&
                   Game.TraitsContain(c.Def.Traits, MastersOfEvilTrait);
        }

        public void ResolveWhenRevealed(CardRuntime rt, Card treachery)
        {
            Game g = rt.Game;
            bool attacked = false;

            // 1) 각 [[악의 지배자들]] 하수인이 '교전 중인 히어로'를 공격한다.
            //    - 교전한 플레이어가 일상(AlterEgo) 형태면 그 히어로는 공격 대상이 아니므로 공격하지 않는다(암약도 아니다).
            //    - 기절·소진한 하수인은 공격하지 못하고, '공격을 했다'로 세지 않는다(원작: 공격이 없었다면 탐색).
            //      카드 효과 공격도 활성화이므로 소진한 하수인은 공격할 수 없다(RRG).
            //    1인에서는 모두 같은 플레이어와 교전하므로 기존 동작과 같다.
            foreach (Card m in g.Minions.Where(IsMastersMinion).ToList())
            {
                if (g.GameEnded) break;
                if (!g.Minions.Contains(m) || m.Damage >= m.MaxHp) continue;
                PlayerState owner = m.EngagedWith;
                if (owner == null) owner = g.Players.Count > 0 ? g.Players[0] : g.Active;
                if (owner == null || owner.Defeated) continue;
                using (g.As(owner))
                {
                    if (g.Form != Form.Hero)
                    {
                        g.Say($"대혼란의 지배자들: {m.Name}은(는) 일상 형태의 {owner.Label}와(과) 교전 중이라 공격하지 않습니다.");
                        continue;
                    }
                    if (m.Exhausted)
                    {
                        g.Say($"대혼란의 지배자들: {m.Name}은(는) 소진 상태라 공격하지 않습니다.");
                        continue;
                    }
                    if (m.Stunned)
                    {
                        m.Status &= ~Status.Stunned;
                        g.Say($"{m.Name}이(가) 기절 상태라 공격하지 못합니다. (기절 제거)");
                        g.Ui.Animate(AnimKind.Status, m.Uid, "기절!");
                        continue;
                    }
                    // 구간3 — 거미줄 포획 등으로 공격이 가로채지면 실제 공격이 없었던 것으로 본다
                    // (01164 타이타니아의 분노와 같은 LastMinionAttackMade 판정).
                    // v3.13.2 — 하수인의 실제 공격 경로(MinionAttack)를 쓴다. 공격력 보정과
                    // 01129 라디오액티브 맨(공격 뒤 손패 1장 무작위 버림)·01131 타이거 샤크(공격 뒤 강인함) 같은
                    // '공격한 뒤/공격할 때' 강제 반응이 이 경로에서만 발동한다.
                    g.MinionAttack(m, false, false);
                    if (g.LastMinionAttackMade) attacked = true;
                }
            }
            if (attacked || g.GameEnded) return;

            // 2) 공격이 없었으므로 조우 덱과 조우 버린 더미에서 [[악의 지배자들]] 하수인을 모두 모아
            //    플레이어가 1장을 고른다. '찾아서 놓는' 것이지 공개가 아니므로 PutMinion(쇄도·공개 효과 없음).
            var candidates = new List<Card>();
            candidates.AddRange(g.EncounterDeck.Where(IsMastersMinion));
            candidates.AddRange(g.EncounterDiscard.Where(IsMastersMinion));

            Card chosen = null;
            if (candidates.Count > 0)
            {
                var p = new ChoicePrompt
                {
                    Title = treachery != null && !string.IsNullOrEmpty(treachery.Name) ? treachery.Name : "대혼란의 지배자들",
                    PreviewCode = treachery != null && treachery.Def != null ? treachery.Def.Code : "01133",
                    Cancelable = false,
                };
                p.Message = "조우 덱과 조우 버린 더미에서 [[악의 지배자들]] 하수인 1장을 골라 교전 상태로 놓습니다.";
                foreach (Card c in candidates)
                {
                    string where = g.EncounterDeck.Contains(c) ? "[조우 덱]" : "[버린 더미]";
                    p.Add($"{c.Name} {where}", c);
                    p.Options[p.Options.Count - 1].CardCode = c.Def.Code;
                }
                int i = rt.Choose(p);
                // 1장뿐이어도 창을 띄운다. 봇·스모크 UI 가 -1 을 돌려도 멈추지 않게 첫 후보로 처리한다.
                if (i < 0 || i >= p.Options.Count) i = 0;
                chosen = p.Options[i].Tag as Card;
            }

            if (chosen != null)
            {
                bool fromDeck = g.EncounterDeck.Remove(chosen);
                if (!fromDeck) g.EncounterDiscard.Remove(chosen);
                g.ResetCard(chosen);
                g.PutMinion(chosen, false);   // v3.15.8 — put into play(공개 아님)
                g.Say($"대혼란의 지배자들: {(fromDeck ? "조우 덱" : "조우 버린 더미")}에서 {chosen.Name}을(를) 찾아 교전 상태로 놓습니다.");
            }
            else
            {
                g.Say("대혼란의 지배자들: 악의 지배자들 하수인을 찾지 못했습니다.");
            }

            // 3) 탐색했으므로(찾지 못했어도) 조우 덱을 섞는다 — 원작 "then shuffle the encounter deck".
            g.Shuffle(g.EncounterDeck);
            g.Say("대혼란의 지배자들: 조우 덱을 섞습니다.");
            g.Ui.Refresh();
        }
    }

    // ══════════════════════════════════════════════ 울트론 세트

    /// <summary>01144a~c — 드론 재배치 — 덱 맨 위 카드를 뒷면 드론으로 놓는다.</summary>
    [CardHandler("01144a", Trigger = CardTrigger.Treachery)]
    [CardHandler("01144b", Trigger = CardTrigger.Treachery)]
    [CardHandler("01144c", Trigger = CardTrigger.Treachery)]
    public sealed class CoreTreachery_01144 : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery)
        {
            Game g = rt.Game;
            g.Say($"{treachery.Name}: 덱 맨 위 카드를 뒷면 드론으로 놓습니다.");
            g.PutDroneIntoPlay(treachery.Name);
        }
    }

    /// <summary>01145 — 울트론의 분노 — 일상: 암약 + 버리기 / 히어로: 공격 + 버리기.</summary>
    [CardHandler("01145", Trigger = CardTrigger.Treachery)]
    public sealed class CoreTreachery_01145 : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery)
        {
            Game g = rt.Game;
            if (g.Form == Form.AlterEgo)
            {
                g.VillainScheming("울트론의 분노");
                // 구간3 — 버릴 장수는 암약 전후 위협 차이가 아니라 실제로 놓인 위협 수다.
                // 암약으로 메인 음모가 진행돼도 LastActivationMeasure에는 배치량만 쌓인다.
                g.DiscardTopCards(Math.Max(0, g.LastActivationMeasure.ThreatPlaced), "울트론의 분노");
            }
            else
            {
                if (g.Villain.Stunned)
                {
                    g.Villain.Status &= ~Status.Stunned;
                    g.Say("울트론의 분노: 울트론이 기절 상태라 공격하지 못합니다. (기절 제거)");
                    g.Ui.Animate(AnimKind.Status, g.Villain.Uid, "기절!");
                    g.Ui.Refresh();
                    return;
                }
                // 원문 "for each damage dealt by this attack" — 동료가 방어해 맞은 피해도 센다.
                var beforeDmg = g.Players.SelectMany(p => new[] { p.Identity }.Concat(p.Play.Where(x => x.Def.Kind == CardType.Ally)))
                                       .Where(c => c != null).ToDictionary(c => c, c => c.Damage);
                g.VillainAttacks("울트론의 분노");
                int dealt = beforeDmg.Sum(kv => Math.Max(0, kv.Key.Damage - kv.Value));
                g.DiscardTopCards(dealt, "울트론의 분노");
            }
        }
    }

    /// <summary>01146 — 수리 절차 — 드론 수 ×2 만큼 울트론 회복(회복 못 하면 쇄도).</summary>
    [CardHandler("01146", Trigger = CardTrigger.Treachery)]
    public sealed class CoreTreachery_01146 : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery)
        {
            Game g = rt.Game;
            // 원문 "each [[Drone]] minion engaged with you" — 다른 플레이어와 교전 중인 드론은 세지 않는다.
            int drones = g.Minions.Count(m => m.EngagedWith == g.Active && g.HasTrait(m, "Drone"));
            int before = g.Villain.Damage;
            if (drones > 0)
            {
                g.Say($"수리 절차: 드론 {drones}명 → 울트론 피해 {drones * 2}점 치료");
                g.Heal(g.Villain, drones * 2);
            }
            if (g.Villain.Damage == before) g.Surge("수리 절차");
        }
    }

    /// <summary>01147 — 무리 공격 — 드론이 모두 공격(공격이 없으면 드론 1명 등장).</summary>
    [CardHandler("01147", Trigger = CardTrigger.Treachery)]
    public sealed class CoreTreachery_01147 : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery)
        {
            Game g = rt.Game;
            bool attacked = false;
            if (g.Form != Form.Hero) g.Say("무리 공격: 일상 형태라 드론이 공격하지 않습니다. (대체 효과)");
            // 원문 "Each [[Drone]] minion engaged with your hero attacks" —
            // 뒷면 드론뿐 아니라 고급 울트론 드론(01143)도 포함하고, 다른 플레이어와 교전 중인 드론은 제외한다.
            // 카드 효과 공격도 활성화라 소진·기절한 드론은 공격하지 못해
            // '공격이 있었다'로 세지 않는다(전부 소진·기절이면 대체 효과로 드론을 놓는다).
            foreach (Card dr in g.Minions.Where(m => m.EngagedWith == g.Active && g.HasTrait(m, "Drone")).ToList())
            {
                if (g.GameEnded) break;
                if (g.Form != Form.Hero) break;
                if (!g.Minions.Contains(dr) || dr.Damage >= dr.MaxHp) continue;
                if (dr.Exhausted)
                {
                    g.Say($"무리 공격: {dr.Name}은(는) 소진 상태라 공격하지 않습니다.");
                    continue;
                }
                if (dr.Stunned)
                {
                    dr.Status &= ~Status.Stunned;
                    g.Say($"{dr.Name}이(가) 기절 상태라 공격하지 못합니다. (기절 제거)");
                    continue;
                }
                g.Say($"무리 공격: {dr.Name}이(가) 공격합니다.");
                g.MinionAttack(dr, false, false);
                if (g.LastMinionAttackMade) attacked = true;   // 구간3 — 가로채진 공격은 공격 없음
            }
            if (!attacked && !g.GameEnded) g.PutDroneIntoPlay("무리 공격");
        }
    }

    /// <summary>01149 — 침투형 AI — 덱 맨 위 3장을 버린다.</summary>
    [CardHandler("01149", Trigger = CardTrigger.Treachery)]
    public sealed class CoreTreachery_01149 : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery)
        {
            rt.Game.DiscardTopCards(3, "침투형 AI");
        }
    }

    /// <summary>01154 — 충격 폭발 — 아군 캐릭터 각각에게 피해 1.</summary>
    [CardHandler("01154", Trigger = CardTrigger.Treachery)]
    public sealed class CoreTreachery_01154 : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery)
        {
            Game g = rt.Game;
            // 원문 "each friendly character" — 2인에서는 모든 플레이어의 히어로·동료다.
            // (부스트 ★의 "each character you control"은 VillainPhase 쪽에서 활성 플레이어만 처리한다.)
            foreach (PlayerState p in g.PlayersInPlayerOrder())
            {
                if (g.GameEnded) break;
                if (p.Defeated) continue;
                using (g.As(p))
                {
                    var chars = new List<Card> { g.Identity };
                    chars.AddRange(g.Play.Where(x => x.Def.Kind == CardType.Ally).ToList());
                    foreach (Card ch in chars)
                    {
                        if (g.GameEnded) break;
                        g.DealDamage(ch, 1, false, treachery.Name);
                    }
                }
            }
        }
    }

    /// <summary>01158 — 심장 모양 약초 — 빌런과 하수인이 강인함을 얻는다.</summary>
    [CardHandler("01158", Trigger = CardTrigger.Treachery)]
    public sealed class CoreTreachery_01158 : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery)
        {
            Game g = rt.Game;
            if (g.Villain != null) g.AddStatus(g.Villain, Status.Tough, "강인함");
            // 원문 "each minion engaged with you" — 다른 플레이어와 교전 중인 하수인은 제외한다.
            foreach (Card m in g.Minions.Where(m => m.EngagedWith == g.Active).ToList()) g.AddStatus(m, Status.Tough, "강인함");
        }
    }

    /// <summary>01159 — 의식 결투 — 조우 카드의 부스트만큼 X: 피해 X 또는 위협 X.</summary>
    [CardHandler("01159", Trigger = CardTrigger.Treachery)]
    public sealed class CoreTreachery_01159 : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery)
        {
            Game g = rt.Game;
            Card top = g.TopEncounter();
            int x = 1;
            if (top != null)
            {
                x += top.Def.Boost;
                g.Say($"의식 결투: 조우 카드 {top.Name} (부스트 {top.Def.Boost}) → X = {x}");
                g.ToEncounterDiscard(top);
            }
            // 코어 재검사 — "deal X damage to your hero": 일상 형태에서는 히어로와 상호작용하지
            // 않으므로(RRG Form) 그 선택지를 고를 수 없다.
            bool heroForm = g.Form == Form.Hero;
            var p = new ChoicePrompt { Title = treachery.Name, Message = $"피해 {x}점을 받거나 위협 {x}를 놓습니다.", PreviewCode = treachery.Def.Code, Cancelable = false };
            p.Add($"히어로가 피해 {x}점을 받는다", null, heroForm ? null : "일상 형태에서는 고를 수 없습니다", heroForm);
            p.Add($"메인 음모에 위협 {x}를 놓는다");
            int pick = g.Choose(p);
            if (heroForm && pick == 0) g.HitIdentity(x, treachery.Name); else g.PlaceThreat(g.MainScheme, x, treachery.Name);
        }
    }

    /// <summary>01164 — 타이타니아의 분노 — 타이타니아가 공격(아니면 회복 + 쇄도).</summary>
    [CardHandler("01164", Trigger = CardTrigger.Treachery)]
    public sealed class CoreTreachery_01164 : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery)
        {
            Game g = rt.Game;
            Card titania = g.Minions.FirstOrDefault(m => m.Def.Code == "01162");
            // 카드 효과 공격도 활성화라 소진했으면 공격하지 못한다.
            // 기절했으면 공격하지 못하므로(기절만 제거) 원문의 "did not attack" 분기로 간다.
            bool attacked = false;
            if (titania != null && g.Form == Form.Hero && !titania.Stunned && !titania.Exhausted)
            {
                g.MinionAttack(titania, false, false);
                // 코어 검수 — 공격을 시도했어도 거미줄 포획(01009) 등으로 취소되거나
                // 암약으로 대체되면 "did not attack"이라 아래 회복+쇄도 분기로 간다.
                attacked = g.LastMinionAttackMade;
                if (!attacked && !g.GameEnded)
                    g.Say("타이타니아가 공격하지 못했습니다. 피해를 모두 치료하고 쇄도를 얻습니다.");
            }
            else
            {
                if (titania != null && titania.Exhausted)
                    g.Say("타이타니아가 소진 상태라 공격하지 못합니다.");
                else if (titania != null && titania.Stunned)
                {
                    titania.Status &= ~Status.Stunned;
                    g.Say("타이타니아가 기절 상태라 공격하지 못합니다. (기절 제거)");
                }
            }
            if (!attacked && !g.GameEnded)
            {
                // 공격 개시 난입(선제타 등)으로 격파됐으면 치료할 대상이 플레이에 없다.
                if (titania != null && g.Minions.Contains(titania)) g.Heal(titania, titania.Damage);
                g.Surge("타이타니아의 분노");
            }
        }
    }

    // ══════════════════════════════════════════════ 네메시스(기존 누락분)

    /// <summary>01168 — 급강하 습격 — 기절, 벌처가 있으면 쇄도.</summary>
    [CardHandler("01168", Trigger = CardTrigger.Treachery)]
    public sealed class CoreTreachery_01168 : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery)
        {
            Game g = rt.Game;
            // 구간3 — RRG FORM: "Stun your hero"는 일상 형태에서는 아이덴티티에 닿지 않는다.
            if (g.Form == Form.Hero) g.AddStatus(g.Identity, Status.Stunned, "기절");
            else g.Say("급강하 습격: 일상 형태라 히어로 기절이 적용되지 않습니다.");
            if (g.Minions.Any(m => m.Def.Code == "01167")) g.Surge(treachery.Name);
        }
    }

    /// <summary>01169 — 벌처의 계획 — 무작위 버리기, 서로 다른 자원 종류만큼 위협.</summary>
    [CardHandler("01169", Trigger = CardTrigger.Treachery)]
    public sealed class CoreTreachery_01169 : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery)
        {
            Game g = rt.Game;
            if (g.Hand.Count > 0)
            {
                Card lost = g.Hand[g.Rng.Next(g.Hand.Count)];
                g.DiscardFromHand(lost, "무작위 버리기");
                int kinds = lost.Def.Res.Distinct().Count();
                g.Say($"벌처의 계획: 손에서 {lost.Name}을(를) 버립니다. 서로 다른 자원 {kinds}종 → 위협 {kinds}");
                if (kinds > 0) g.PlaceThreat(g.MainScheme, kinds, treachery.Name);
            }
        }
    }

    /// <summary>01173 — 전기 채찍 공격 — 업그레이드 수만큼 피해 또는 업그레이드 1장 버리기.</summary>
    [CardHandler("01173", Trigger = CardTrigger.Treachery)]
    public sealed class CoreTreachery_01173 : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery)
        {
            Game g = rt.Game;
            var upgrades = g.HoodControlledCards(CardType.Upgrade);   // 구간3 — 동료·아이덴티티 장착 업그레이드 포함
            // v3.15.5 — 원문에 쇄도 문구가 없다(업그레이드가 없으면 피해 0으로 해결된다).
            if (upgrades.Count == 0)
            {
                g.Say($"{treachery.Name}: 조종 중인 업그레이드가 없어 피해를 받지 않습니다.");
                g.Ui.Refresh();
                return;
            }
            // 코어 재검사 — "deal 1 damage to your hero for each upgrade": 일상 형태에서는
            // 히어로 피해 선택지를 고를 수 없다(RRG Form). 강제 버리기는 취소로 우회할 수 없다.
            bool heroForm = g.Form == Form.Hero;
            // 영속 업그레이드는 피해 장수에는 세지만 버림 후보가 될 수 없다.
            var discardable = upgrades.Where(x => !x.Def.Permanent).ToList();
            var p = new ChoicePrompt { Title = treachery.Name, Message = $"업그레이드 {upgrades.Count}장만큼 피해를 받거나, 업그레이드 1장을 버리세요.", PreviewCode = treachery.Def.Code, Cancelable = false };
            p.Add($"히어로가 피해 {upgrades.Count}점을 받는다", null, heroForm ? null : "일상 형태에서는 고를 수 없습니다", heroForm);
            p.Add("업그레이드 1장을 버린다", null, discardable.Count > 0 ? null : "버릴 수 있는 업그레이드가 없습니다(영속 제외)", discardable.Count > 0);
            int pick = g.Choose(p);
            if (heroForm && pick == 0) g.HitIdentity(upgrades.Count, treachery.Name);
            else if (discardable.Count > 0)
            {
                Card drop = g.PickCharacter("버릴 업그레이드", discardable, true) ?? discardable[0];
                g.DiscardFromPlay(drop);
            }
            else g.Say("전기 채찍 공격: 버릴 수 있는 업그레이드가 없어 효과가 없습니다.");
        }
    }

    /// <summary>01174 — 전자기 반동 — 버린 카드 5장 중 [energy] 수만큼 피해.</summary>
    [CardHandler("01174", Trigger = CardTrigger.Treachery)]
    public sealed class CoreTreachery_01174 : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery)
        {
            Game g = rt.Game;
            int dmg = 0;
            if (g.Deck.Count == 0) g.RefillPlayerDeckIfEmpty();
            for (int i = 0; i < 5 && g.Deck.Count > 0; i++)
            {
                Card top = g.TopDiscardCandidate();
                if (top == null) break;
                // 원문 "for each printed [energy] resource" — 카드 장수가 아니라 아이콘 개수를 센다.
                dmg += top.Def.Res.Count(r => r == "energy");
            }
            if (g.Deck.Count == 0) g.RefillPlayerDeckIfEmpty();
            g.Say($"전자기 반동: 버린 카드의 [energy] 자원 {dmg}개 → 피해 {dmg}");
            if (dmg > 0) g.HitIdentity(dmg, treachery.Name);
        }
    }

    /// <summary>01178 — 크리 조종자 — 메인 음모에 위협 1.</summary>
    [CardHandler("01178", Trigger = CardTrigger.Treachery)]
    public sealed class CoreTreachery_01178 : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery)
        {
            rt.Game.PlaceThreat(rt.Game.MainScheme, 1, treachery.Name);
        }
    }

    /// <summary>01179 — 욘 로그의 배신 — 손의 [energy] 카드를 모두 버린다(없으면 쇄도).</summary>
    [CardHandler("01179", Trigger = CardTrigger.Treachery)]
    public sealed class CoreTreachery_01179 : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery)
        {
            Game g = rt.Game;
            var energy = g.Hand.Where(x => x.Def.Res.Contains("energy")).ToList();
            foreach (Card e in energy) g.DiscardFromHand(e, "욘 로그의 배신");
            if (energy.Count == 0) g.Surge(treachery.Name);
            else g.Say($"욘 로그의 배신: [energy] 카드 {energy.Count}장을 버립니다.");
        }
    }

    // ══════════════════════════════════════════════ 전문가 세트

    /// <summary>01191 — 탈진 — 아이덴티티가 소진된다.</summary>
    [CardHandler("01191", Trigger = CardTrigger.Treachery)]
    public sealed class CoreTreachery_01191 : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery)
        {
            Game g = rt.Game;
            g.Identity.Exhausted = true;
            g.Say("탈진: 아이덴티티가 소진됩니다.");
        }
    }

    /// <summary>01192 — 대계획 — 부가 음모가 없으면 1장 공개, 있으면 각 부가 음모에 위협 4.</summary>
    [CardHandler("01192", Trigger = CardTrigger.Treachery)]
    public sealed class CoreTreachery_01192 : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery)
        {
            Game g = rt.Game;
            if (g.SideSchemes.Count == 0)
            {
                int guard = 0;
                Card found = null;
                while (guard++ < 60 && g.EncounterDeck.Count > 0)
                {
                    Card d = g.TopEncounter();
                    if (d == null) break;
                    if (d.Def.Kind == CardType.SideScheme) { found = d; break; }
                    g.ToEncounterDiscard(d);
                }
                if (found != null) g.PutSideScheme(found, "대계획");
                else
                {
                    // 코어 재검사 — RRG Encounter Deck: "…가 버려질 때까지" 효과는 덱이 비면
                    // 충족된 것으로 끝나고, 버린 더미를 즉시 섞어 가속 토큰을 놓는다.
                    g.Say("대계획: 조우 덱에서 부가 음모를 찾지 못했습니다.");
                    g.ResetEncounterDeckIfEmpty();
                }
            }
            else
            {
                // 부가 음모가 있을 때만 각 부가 음모에 위협 4 (v1.8.2 — 새로 꺼낸 음모에 위협을 더 놓지 않는다)
                // 코어 검수 B — 음모마다 별도 배치라 PlaceThreat 를 음모별로 한 번씩만 거친다
                // (같은 배치에 난입 창이 겹쳐 열리지 않게; 이의 있습니다는 라운드당 1회 제한이 막는다).
                foreach (Card s in g.SideSchemes.ToList())
                {
                    if (g.GameEnded) break;
                    if (!g.SideSchemes.Contains(s)) continue;
                    g.Say($"대계획: {s.Name}에 위협 4");
                    g.PlaceThreat(s, 4, "대계획");
                }
            }
        }
    }

    /// <summary>01193 — 포화 속으로 — 조우 카드 1장을 공개한다.</summary>
    [CardHandler("01193", Trigger = CardTrigger.Treachery)]
    public sealed class CoreTreachery_01193 : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery)
        {
            rt.Game.RevealEncounterCard("포화 속으로");
        }
    }
}
