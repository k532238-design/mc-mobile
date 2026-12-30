using System;
using System.Collections.Generic;
using System.Linq;

namespace MarvelChampionsPC.Engine.Cards.Handlers
{
    /// <summary>
    /// Wave 1B(토르 · 닥터 스트레인지 · 블랙 위도우 · 헐크 + 네메시스) 플레이어 카드 핸들러.
    ///
    /// 기존 `Wave1B.cs` 의 switch 본문을 **글자 그대로** 옮긴 것이다. 게임 상태는 `rt.Game` 의
    /// 공개 API로만 건드리고, 로그 문구·호출 순서·연출은 한 글자도 바꾸지 않는다
    /// (카드 골든 765/765 · 영웅 골든 1,236/1,236 · 조우 골든 715/715 로 확인).
    ///
    /// 카드 한 장의 본문은 클래스 하나에 모은다. 같은 본문을 쓰는 카드(지속 능력·자원 카드)는
    /// [CardHandler] 를 여러 번 붙인 클래스 하나로 묶었다.
    /// </summary>
    public static class Wave1BPlayerHandlers
    {
    }

    /// <summary>
    /// 구간11 재검수 A — 적 하나가 공격하게 하는 공용 경로(정면 승부 10015 · 타이탄들의 충돌 10028).
    /// 다중 빌런(크루·타워 디펜스·시니스터 식스 등)에서 비활성 빌런이 대상/공격자여도
    /// MinionAttack으로 빠져 "이미 처치"가 되지 않게, 빌런이면 빌런 공격 경로를 탄다.
    /// 실제로 공격이 이루어졌으면 true(기절·거미줄 포획 등 취소면 false).
    /// </summary>
    internal static class Wave1BEnemyAttack
    {
        public static bool Attack(Game g, Card enemy, string source, Card targetedAlly = null, bool forceAttack = false)
        {
            if (g == null || enemy == null || enemy.Def == null) return false;
            if (enemy.Def.Kind != CardType.Villain)
            {
                g.MinionAttack(enemy, false, false, 0, forceAttack, targetedAlly);
                return g.LastMinionAttackMade;
            }
            // 렉킹 크루는 빌런별 조우 덱·공격력 경로(CrewAttackFrom)가 정식 경로다.
            // 동료 대상은 그 경로가 받지 못하므로 아래 활성 빌런 교체 경로로 해결한다.
            if (g.IsWreckingCrew && targetedAlly == null && g.CrewVillains.Contains(enemy))
            {
                g.LastAttackPlayerMade = false;
                g.CrewAttackFrom(g.CrewVillains.IndexOf(enemy), source);
                return g.LastAttackPlayerMade;
            }
            // 활성 빌런 교체/복원(Wave4MtsEncounterHandlers 패턴) — 공격 뒤 원래 활성 빌런으로 되돌린다.
            Card prev = g.Villain;
            if (enemy != prev) g.Villain = enemy;
            try
            {
                // 결정6(2026-12-24) — 렉킹 크루 빌런이 동료를 공격할 때도
                // (타이탄들의 충돌 10028 등) 부스트 카드는 활성 빌런 덱이 아니라
                // 그 빌런 전용 조우 덱에서 받는다. 공격 전체를 그 덱으로 바꿔
                // 해결하고 끝나면 활성 빌런 덱으로 되돌린다(WithCrewDeck).
                if (g.IsWreckingCrew && g.CrewVillains.Contains(enemy))
                {
                    bool made = false;
                    g.WithCrewDeck(g.CrewVillains.IndexOf(enemy), () =>
                    {
                        g.VillainAttacks(source, false, 0, targetedAlly);
                        made = g.LastVillainAttackMade;
                    });
                    return made;
                }
                g.VillainAttacks(source, false, 0, targetedAlly);
                return g.LastVillainAttackMade;
            }
            finally
            {
                if (prev != null && prev != enemy && g.CrewVillains.Contains(prev)) g.Villain = prev;
            }
        }
    }

    /// <summary>06003 — 아홉 왕국의 수호자</summary>
    [CardHandler("06003", Trigger = CardTrigger.Event, Pack = "wave1b")]
    public sealed class Wave1BEvent_06003 : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            Game g = rt.Game;
            Card found = null;
            // 화살표 왼쪽이 비용이다: 조우 덱을 다 버려도 하수인이 없으면 비용을 치르지 못해
            // 위협 제거(와 혼란 제거) 없이 끝난다. 새로 섞은 덱에서 계속 버리지 않는다(FFG 재정).
            while (g.EncounterDeck.Count > 0)
            {
                Card top = g.EncounterDeck[0];
                g.EncounterDeck.RemoveAt(0);
                if (top.Def.Kind == CardType.Minion) { found = top; break; }
                g.ToEncounterDiscard(top);
                g.Say($"아홉 왕국의 수호자: {Josa.Eul(top.Name)} 버립니다.");
            }
            if (found == null)
            {
                // 구간8 — 공용 재섞기 경로로 가속 배치 훅·모조매니아 훅·로그를 함께 탄다.
                if (g.EncounterDiscard.Count > 0)
                {
                    g.Say("아홉 왕국의 수호자: 하수인을 찾지 못했습니다.");
                    g.ResetEncounterDeckIfEmpty();
                }
                else g.Say("아홉 왕국의 수호자: 하수인을 찾지 못해 효과가 사라집니다.");
                return;
            }
            found.Zone = Zone.Play;
            g.PutMinion(found, false);   // v3.15.8 — put into play
            // (저지) 능력이라 혼란 상태면 위협 제거 대신 혼란을 버린다. 하수인은 비용이라 이미 교전한다.
            if (g.Identity != null && g.Identity.Confused)
            {
                g.Identity.Status &= ~Status.Confused;
                g.Say("아홉 왕국의 수호자: 혼란 상태라 위협을 제거하지 못하고 혼란을 제거합니다.");
                return;
            }
            g.Say("아홉 왕국의 수호자: 그 하수인과 교전하며 위협 3을 제거합니다.");
            Card sch = g.PickSchemeForThreatRemoval(3);
            if (sch != null) g.RemoveThreat(sch, 3, "아홉 왕국의 수호자", ThreatRemovalSource.HeroThwart);
            return;
        }
    }
    /// <summary>06004 — 아스가르드를 위하여!</summary>
    [CardHandler("06004", Trigger = CardTrigger.Event, Pack = "wave1b")]
    public sealed class Wave1BEvent_06004 : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            Game g = rt.Game;
            if (g.Form != Form.AlterEgo) { g.Say("아스가르드를 위하여!는 일상 형태에서만 사용할 수 있습니다."); return; }
            // 탐색은 플레이어가 고른다(덱 맨 앞 카드를 자동으로 주지 않는다).
            var candidates = g.Deck.Where(c => g.HasTrait(c, "Asgard"))
                             .Concat(g.Discard.Where(c => g.HasTrait(c, "Asgard"))).ToList();
            if (candidates.Count == 0) { g.Say("[[아스가르드]] 카드를 찾지 못했습니다."); g.Shuffle(g.Deck); return; }   // v3.15.18 — 06004 탐색(RRG p.39)
            // 구간8 — 사용한다고 눌렀으므로 탐색 취소 불가(강제 탐색 공용 헬퍼).
            Card found = candidates.Count == 1 ? candidates[0] : g.PickSearchCandidate("아스가르드를 위하여! — [[아스가르드]] 카드", candidates);
            if (found == null) { g.Say("아스가르드를 위하여!: [[아스가르드]] 카드를 찾지 못했습니다."); g.Shuffle(g.Deck); return; }
            g.Deck.Remove(found); g.Discard.Remove(found);
            g.ResetCard(found); found.Zone = Zone.Hand; g.EnterHand(g.Active, found);
            g.Shuffle(g.Deck);
            g.Say($"아스가르드를 위하여!: {Josa.Eul(found.Name)} 손에 넣습니다.");
            return;
        }
    }
    /// <summary>06005 — 망치 던지기</summary>
    [CardHandler("06005", Trigger = CardTrigger.Event, Pack = "wave1b")]
    public sealed class Wave1BEvent_06005 : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            Game g = rt.Game;
            Card mj = g.Play.FirstOrDefault(c => c.Def.Code == "06009");
            if (mj == null) { g.Say("망치 던지기: 묠니르가 플레이 영역에 없습니다."); return; }
            // v3.14.3 — 묠니르는 소진해야 소용된다(이미 소진이면 쓸 수 없다).
            if (mj.Exhausted) { g.Say("망치 던지기: 묠니르가 이미 소진되었습니다."); return; }
            Card target = g.PickEnemy("망치 던지기 — 대상");
            if (target == null) return;
            mj.Exhausted = true;
            g.Ui.Animate(AnimKind.HeroStrike, target.Uid, "8");
            g.Ui.Pause(260);
            // v3.14.3 — "이 공격은 압살을 얻는다"를 실제 압살 규칙으로 연결한다(heavy 는 연출용).
            g.StrikeAndRetaliate(g.Identity, target, 8, "망치 던지기 (압살)", true, true);
            g.Play.Remove(mj);
            g.ResetCard(mj);
            mj.Zone = Zone.Hand;
            g.EnterHand(g.Active, mj);
            g.Say("망치 던지기: 묠니르가 손으로 돌아옵니다.");
            return;
        }
    }
    /// <summary>06006 — 번개 일격</summary>
    [CardHandler("06006", Trigger = CardTrigger.Event, Pack = "wave1b")]
    public sealed class Wave1BEvent_06006 : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            Game g = rt.Game;
            int x = 0;
            var energy = g.BuildPaymentOptions(null).Where(o => o.Type == "energy" || o.Type == "wild").ToList();
            if (energy.Count > 0)
            {
                var p = new ChoicePrompt
                {
                    Title = "번개 일격",
                    Message = "[energy] 자원 몇 개를 소비할까요? (그 수만큼 빌런과 교전 하수인에게 피해)",
                    PreviewCode = "06006",
                    Mode = ChoiceMode.Interrupt,
                    CancelLabel = "0개"
                };
                for (int i = 1; i <= energy.Sum(o => o.Value); i++) p.Add($"[energy] {i}개 → 피해 {i}");   // 원문에 X 상한이 없다
                int pick = g.Choose(p);
                if (pick >= 0)
                {
                    x = pick + 1;
                    var req = new PaymentRequest
                    {
                        Title = "번개 일격",
                        Message = $"[energy] 자원 {x}개를 소비합니다.",
                        Card = card.Def,
                        Cost = x,
                        RequireEnergy = true,
                        EnergyNeeded = x
                    };
                    req.Options.AddRange(energy);
                    PaymentResult e = g.Pay(req);
                    if (e != null && !e.Cancelled && e.Total >= x) g.ApplyPayment(e, x);
                    else x = 0;
                }
            }
            if (x <= 0) { g.Say("번개 일격: 자원을 소비하지 않아 피해를 주지 못합니다."); return; }
            bool aerial = g.Aerial || g.Wave1BAerial;
            var targets = new List<Card>();
            if (g.Villain != null) targets.Add(g.Villain);
            targets.AddRange(g.MinionsEngagedWith(g.Active));   // 원문: "each minion engaged with you"
            foreach (Card t in targets)
            {
                if (g.GameEnded) break;
                // Errata(06006): "This damage ignores tough status cards" — 강인함을
                //   버리는(관통) 것이 아니라 없는 것처럼 피해를 주고 강인함은 남긴다.
                int toughCards = aerial && t.Tough ? Math.Max(1, t.ToughCards) : 0;
                if (toughCards > 0) { t.Status &= ~Status.Tough; t.ToughCards = 0; }
                g.DealDamage(t, x, false, "번개 일격", true);
                if (toughCards > 0 && g.Enemies.Contains(t))
                {
                    int gained = t.Tough ? Math.Max(1, t.ToughCards) : 0;
                    t.Status |= Status.Tough;
                    t.ToughCards = toughCards + gained;
                }
            }
            return;
        }
    }
    /// <summary>08003 — 비밀 작전</summary>
    [CardHandler("08003", Trigger = CardTrigger.Event, Pack = "wave1b")]
    public sealed class Wave1BEvent_08003 : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            Game g = rt.Game;
            // (저지) 능력이라 혼란 상태면 효과 대신 혼란을 버린다.
            if (g.Identity != null && g.Identity.Confused)
            {
                g.Identity.Status &= ~Status.Confused;
                g.Say("비밀 작전: 혼란 상태라 저지하지 못하고 혼란을 제거합니다.");
                return;
            }
            Card sch = g.PickSchemeForThreatRemoval(4);
            if (sch != null) g.RemoveThreat(sch, 4, "비밀 작전", ThreatRemovalSource.HeroThwart);
            if (g.Villain != null) g.AddStatus(g.Villain, Status.Confused, "혼란");
            return;
        }
    }
    /// <summary>08004 — 죽음의 춤</summary>
    [CardHandler("08004", Trigger = CardTrigger.Event, Pack = "wave1b")]
    public sealed class Wave1BEvent_08004 : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            Game g = rt.Game;
            int[] amounts = { 1, 2, 3 };
            foreach (int dmg in amounts)
            {
                if (g.GameEnded) break;
                // 세 번의 별도 공격이다(RRG FAQ): 기절은 그 공격 하나만 막고 나머지는 정상 진행한다.
                if (g.Identity != null && g.Identity.Stunned)
                {
                    g.Identity.Status &= ~Status.Stunned;
                    g.Say($"죽음의 춤: 기절 상태라 피해 {dmg} 공격을 하지 못하고 기절을 제거합니다.");
                    continue;
                }
                Card t = g.PickEnemy($"죽음의 춤 — 피해 {dmg}");
                if (t == null) break;
                g.Ui.Animate(AnimKind.HeroStrike, t.Uid, dmg.ToString());
                g.Ui.Pause(180);
                g.StrikeAndRetaliate(g.Identity, t, dmg, "죽음의 춤", false);
            }
            return;
        }
    }
    /// <summary>06033 — 회복의 숨결: 아이덴티티 하나(다른 플레이어 포함)의 피해 4 치료, [mental] 지불 시 5.</summary>
    [CardHandler("06033", Trigger = CardTrigger.Event, Pack = "wave1b")]
    public sealed class Wave1BEvent_06033 : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            Game g = rt.Game;
            int amount = pay != null && !pay.Cancelled && pay.HasType("mental") ? 5 : 4;
            Card target = g.Identity;
            if (g.PlayerCount > 1)
            {
                PlayerState tgt = g.ChooseOnePlayer("회복의 숨결 — 치료할 아이덴티티",
                    $"아이덴티티 하나의 피해 {Josa.Eul(amount)} 치료합니다.");
                if (tgt != null && tgt.Identity != null) target = tgt.Identity;
            }
            if (target != null) g.Heal(target, amount);
            return;
        }
    }
    /// <summary>08013 — 기습</summary>
    [CardHandler("08013", Trigger = CardTrigger.Event, Pack = "wave1b")]
    public sealed class Wave1BEvent_08013 : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            Game g = rt.Game;
            Card target = g.PickEnemy("기습 — 대상");
            if (target == null) return;
            int stage = g.VillainStage;
            g.Ui.Animate(AnimKind.HeroStrike, target.Uid, "4");
            g.Ui.Pause(220);
            g.StrikeAndRetaliate(g.Identity, target, 4, "기습", false);
            bool defeated = (g.Minions.Contains(target) == false && target.Def.Kind == CardType.Minion) ||
                            (target == g.Villain && g.VillainStage != stage);
            if (defeated)
            {
                Card sch = g.PickSchemeForThreatRemoval(2);
                if (sch != null) g.RemoveThreat(sch, 2, "기습");
            }
            return;
        }
    }
    /// <summary>09003 — 아스트랄 투영</summary>
    [CardHandler("09003", Trigger = CardTrigger.Event, Pack = "wave1b")]
    public sealed class Wave1BEvent_09003 : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            Game g = rt.Game;
            // v1.8.6 — 조우 덱 맨 위 카드를 '확인만' 한다. 카드의 조우 효과는 발동하지 않고,
            // 버리지도 쇄도하지도 않는다 — 부스트 아이콘만 세고 그대로 맨 위에 돌려놓는다.
            Card sch = g.PickSchemeForThreatRemoval(3);
            if (sch == null) return;
            g.RemoveThreat(sch, 3, "아스트랄 투영", ThreatRemovalSource.HeroThwart);
            Card top = g.EncounterDeck.FirstOrDefault();
            if (top != null)
            {
                int printed = Math.Max(0, top.Def.Boost);
                int extra = g.CountBoostIcons(printed, new List<Card> { top });   // 구간14 재검수 A
                // 캡션에 "부스트"를 넣으면 모바일이 실행되지 않는 ★ 효과 본문을 띄우므로 [boost]로 적는다.
                string corr = extra != printed ? $" (인쇄 {printed}개에서 보정)" : "";
                string star = Game.HasStarBoostIcon(top.Def) ? ", ★ 효과는 실행하지 않음" : "";
                g.Ui.RevealTaken(new List<Card> { top }, extra > 0
                    ? $"아스트랄 투영 — [boost] 아이콘 {extra}개{corr} → '{sch.Name}' 위협 추가 {extra} 제거 (기본 3 포함 총 {3 + extra}), 카드는 맨 위에 그대로 둠{star}"
                    : $"아스트랄 투영 — [boost] 아이콘 0개{corr} → 추가 제거 없음 (기본 3만), 카드는 맨 위에 그대로 둠{star}");
                g.Say($"아스트랄 투영: 조우 덱 맨 위 {top.Name} (부스트 {extra}) — 카드를 맨 위에 그대로 둡니다.");
                if (extra > 0) g.RemoveThreat(sch, extra, "아스트랄 투영", ThreatRemovalSource.HeroThwart);
                g.Ui.Refresh();
            }
            return;
        }
    }
    /// <summary>09004 — 마법 폭발</summary>
    [CardHandler("09004", Trigger = CardTrigger.Event, Pack = "wave1b")]
    public sealed class Wave1BEvent_09004 : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            Game g = rt.Game;
            Card target = g.PickEnemy("마법 폭발 — 대상");
            if (target == null) return;
            g.Ui.Animate(AnimKind.HeroStrike, target.Uid, "5");
            g.Ui.Pause(240);
            g.StrikeAndRetaliate(g.Identity, target, 5, "마법 폭발", true);
            // v3.14.3 — 대상이 이 피해로 격파되어도 덮 맨 위 카드를 버리고 자원을 판정한다(원문 순서).
            if (g.GameEnded) return;
            // 단계가 넘어갔으면 같은 캐릭터인 새 단계에 상태·추가 피해가 적용된다.
            bool targetAlive = g.EnemyAsSameCharacter(target) != null;
            Card top = g.TopDiscardCandidate();
            if (top == null) return;
            string res = top.Def.Res.Count == 0 ? "없음" : string.Join("·", top.Def.Res.Select(Game.ResName));
            bool ph = top.Def.Res.Contains("physical") || top.Def.Res.Contains("wild");
            bool en = top.Def.Res.Contains("energy") || top.Def.Res.Contains("wild");
            bool me = top.Def.Res.Contains("mental") || top.Def.Res.Contains("wild");
            // 도미노 본인 덱이면 [wild]를 2개로 세어 세 효과를 두 번 해결한다.
            int reps = g.W71PresenceRepetitions(top, g.Active, ph || en || me);
            // v1.8.6 — 버린 카드에 따라 효과가 달라진다. 버린 카드 아래에 실제 적용되는 효과를 적어 준다.
            var applied = new List<string>();
            if (ph) applied.Add("기절");
            if (en) applied.Add("피해 2");
            if (me) applied.Add("혼란");
            string effectText = applied.Count > 0 ? string.Join(" + ", applied) + (reps > 1 ? $" (×{reps})" : "") : "적용되는 효과 없음";
            string wildNote = top.Def.Res.Contains("wild") ? " (만능 — 세 효과 모두)" + g.W71WildDoublingNote(new[] { top }, g.Active) : "";
            // 대상이 피해 5로 이미 격파됐으면 추가 효과가 적용되지 않으므로 캡션·로그에 그 사실을 적는다.
            g.Ui.RevealTaken(new List<Card> { top }, targetAlive
                ? $"마법 폭발 — 자원 {res}{wildNote} → {target.Name}에게 적용: {effectText}"
                : $"마법 폭발 — 자원 {res}{wildNote}, 대상이 이미 격파되어 추가 효과 적용 없음 (원래 효과: {effectText})");
            g.Say(targetAlive
                ? $"마법 폭발: 덱 맨 위 {Josa.Eul(top.Name)} 버립니다. (자원: {res}) → {target.Name}에게 적용: {effectText}"
                : $"마법 폭발: 덱 맨 위 {Josa.Eul(top.Name)} 버립니다. (자원: {res}) → 대상이 이미 격파되어 추가 효과 없음 (원래 효과: {effectText})");
            for (int i = 0; i < reps && !g.GameEnded; i++)
            {
                if (ph) g.AddStatus(target, Status.Stunned, "기절");
                if (en) g.DealDamage(target, 2, false, "마법 폭발", true);
                if (me) g.AddStatus(target, Status.Confused, "혼란");
            }
            return;
        }
    }
    /// <summary>09005 — 신비술의 대가</summary>
    [CardHandler("09005", Trigger = CardTrigger.Event, Pack = "wave1b")]
    public sealed class Wave1BEvent_09005 : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            Game g = rt.Game;
            g.EnsureInvocationDeck();
            Card top = g.InvocationTop;
            if (top == null) { g.Say("인보케이션 덱이 비어 있습니다."); return; }
            int cost = Math.Max(0, top.Def.Cost);
            if (cost > 0)
            {
                if (!g.CanAfford(cost)) { g.Say($"비용 {cost}를 지불할 자원이 부족합니다."); return; }
                var req = new PaymentRequest
                {
                    Title = "신비술의 대가 — " + top.Name,
                    CardKo = top.Name,
                    Message = $"인보케이션 비용 {Josa.Eul(cost)} 지불하세요.",
                    Card = top.Def,
                    Cost = cost
                };
                req.Options.AddRange(g.BuildPaymentOptions(null));
                PaymentResult e = g.Pay(req);
                if (e == null || e.Cancelled)
                {
                    // v1.8.7 — 지불을 취소하면 발동 전으로 완전히 되돌린다.
                    // (예전에는 여기서 true 를 돌려줘 카드와 낸 비용이 모두 사라졌다.)
                    g.Say("신비술의 대가: 비용 지불을 취소해 사용을 되돌립니다. 카드와 자원이 그대로 돌아갑니다.");
                    throw new Game.PlayCanceledException();
                }
                g.ApplyPayment(e, cost);
            }
            g.Say($"신비술의 대가: '{top.Name}'의 특별 능력! (덱 맨 위로 되돌립니다)");
            // 특별 능력 처리 — 인보케이션 카드는 버린 더미로 가지 않고 맨 위로 돌아간다.
            // 마지막 카드여도 되돌리기 전에 재셔플하지 않는다(공식 판정 — 사이에 창이 없다).
            g.ResolveInvocationSpecial(top, reshuffleIfEmpty: false);
            g.InvocationDiscard.Remove(top);
            g.ResetCard(top);
            top.Zone = Zone.SetAside;
            g.InvocationDeck.Insert(0, top);
            g.Ui.Refresh();
            return;
        }
    }
    /// <summary>09006 — 신비학 연구</summary>
    [CardHandler("09006", Trigger = CardTrigger.Event, Pack = "wave1b")]
    public sealed class Wave1BEvent_09006 : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            Game g = rt.Game;
            if (g.Form != Form.AlterEgo) { g.Say("신비학 연구는 일상 형태에서만 사용할 수 있습니다."); return; }
            // 전수 재검사 — 탐색은 플레이어가 고른다(덱 순서 첫 장 자동 선택 금지).
            var candidates = g.Deck.Concat(g.Discard)
                .Where(c => c.Def.Set == "doctor_strange" && c.Def.Kind != CardType.Hero && c.Def.Kind != CardType.AlterEgo)
                .ToList();
            if (candidates.Count == 0) { g.Say("닥터 스트레인지 카드를 찾지 못했습니다."); g.Shuffle(g.Deck); return; }   // v3.15.18 — 09006 탐색(RRG p.39)
            Card found = candidates.Count == 1 ? candidates[0]
                : g.PickCharacter("신비학 연구 — 닥터 스트레인지 카드", candidates);
            if (found == null) { g.Say("신비학 연구: 카드를 고르지 않아 찾지 않았습니다."); g.Shuffle(g.Deck); return; }
            g.Deck.Remove(found); g.Discard.Remove(found);
            g.ResetCard(found); found.Zone = Zone.Hand; g.EnterHand(g.Active, found);
            g.Shuffle(g.Deck);
            g.Say($"신비학 연구: {Josa.Eul(found.Name)} 손에 넣습니다.");
            return;
        }
    }
    /// <summary>09007 — 보호의 결계 — 난입 전용이지만 손에서 쓰면 다음 배반을 막는다</summary>
    [CardHandler("09007", Trigger = CardTrigger.Event, Pack = "wave1b")]
    public sealed class Wave1BEvent_09007 : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            Game g = rt.Game;
            g.Say("보호의 결계는 배반 카드가 공개될 때 자동으로 제안됩니다. (지금은 효과 없음)");
            return;
        }
    }
    /// <summary>10002 — 분쇄 타격</summary>
    [CardHandler("10002", Trigger = CardTrigger.Event, Pack = "wave1b")]
    public sealed class Wave1BEvent_10002 : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            Game g = rt.Game;
            // v3.14.3 — [physical] 자원(만능 포함)으로만 지불한다(사전 검사가 놓친 경우의 안전망).
            if (pay != null && !pay.Cancelled && pay.Used.Any(o => o.Type != "physical" && o.Type != "wild"))
            { g.Say("분쇄 타격은 [physical] 자원으로만 지불할 수 있습니다."); return; }
            Card target = g.PickEnemy("분쇄 타격 — 대상");
            if (target == null) return;
            g.Ui.Animate(AnimKind.HeroStrike, target.Uid, g.HeroAtk.ToString());
            g.Ui.Pause(220);
            g.StrikeAndRetaliate(g.Identity, target, g.HeroAtk, "분쇄 타격", false);
            return;
        }
    }
    /// <summary>10004 — 준궤도 도약</summary>
    [CardHandler("10004", Trigger = CardTrigger.Event, Pack = "wave1b")]
    public sealed class Wave1BEvent_10004 : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            Game g = rt.Game;
            // 전수 재검사 — 비용이 0으로 줄면 자원을 하나도 내지 않은 것이라 조건을 채우지 않는다
            //   (10006 FAQ와 같은 판정. Used 가 비면 All 이 참이 되던 것을 막는다).
            bool allPhysical = pay != null && !pay.Cancelled && pay.Used.Count > 0 && pay.Used.All(o => o.Type == "physical" || o.Type == "wild");   // RRG Wild Resource(p.48): 만능은 지불할 때 육체로 지정할 수 있다
            int v = allPhysical ? 5 : 3;
            Card sch = g.PickSchemeForThreatRemoval(v, true);
            if (sch != null) g.RemoveThreat(sch, v, "준궤도 도약" + (allPhysical ? " (육체)" : ""), ThreatRemovalSource.HeroThwart);
            return;
        }
    }
    /// <summary>10006 — 막을 수 없는 힘</summary>
    [CardHandler("10006", Trigger = CardTrigger.Event, Pack = "wave1b")]
    public sealed class Wave1BEvent_10006 : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            Game g = rt.Game;
            rt.TryReady(g.Identity, "준비");
            g.Say("막을 수 없는 힘: 헐크 준비!");
            bool allPhysical = pay != null && !pay.Cancelled && pay.Used.Count > 0 && pay.Used.All(o => o.Type == "physical" || o.Type == "wild");   // RRG Wild Resource(p.48): 만능은 지불할 때 육체로 지정할 수 있다
            if (allPhysical) g.DrawToHand(1);
            g.Ui.Animate(AnimKind.Banner, null, "준비!");
            return;
        }
    }
    /// <summary>10014 — 드롭 킥</summary>
    [CardHandler("10014", Trigger = CardTrigger.Event, Pack = "wave1b")]
    public sealed class Wave1BEvent_10014 : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            Game g = rt.Game;
            bool allPhysical = pay != null && !pay.Cancelled && pay.Used.Count > 0 && pay.Used.All(o => o.Type == "physical" || o.Type == "wild");   // RRG Wild Resource(p.48): 만능은 지불할 때 육체로 지정할 수 있다
            Card target = g.PickEnemy("드롭 킥 — 대상");
            if (target == null) return;
            g.Ui.Animate(AnimKind.HeroStrike, target.Uid, "4");
            g.Ui.Pause(220);
            g.StrikeAndRetaliate(g.Identity, target, 4, "드롭 킥", true);
            if (allPhysical)
            {
                if (g.EnemyAsSameCharacter(target) != null) g.AddStatus(target, Status.Stunned, "기절");
                g.DrawToHand(1); // 구간11: 뽑기는 대상 존재와 무관(FFG 판정)
            }
            return;
        }
    }
    /// <summary>[06014] — 이리 와! 하수인 1명에게 피해 1, 비행([[Aerial]])이면 그 적과 교전.</summary>
    /// <remarks>
    /// v3.12.1 — 미구현이던 카드를 새로 구현했다(개발자 재정).
    ///  · 이미 나와 교전 중인 적은 다시 교전할 수 없으므로 교전을 건너뛴다.
    /// </remarks>
    [CardHandler("06014", Trigger = CardTrigger.Event, Pack = "wave1b")]
    public sealed class Wave1BEvent_06014 : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            Game g = rt.Game;
            if (g.Minions.Count == 0) { g.Say("이리 와!: 하수인이 없습니다."); return; }
            Card target = g.PickEnemy("이리 와! — 하수인", false, true, true);
            if (target == null) { g.Say("이리 와!: 대상을 고르지 않아 효과가 사라집니다."); return; }
            g.Say($"이리 와!: {target.Name}에게 피해 1점");
            g.Ui.Animate(AnimKind.HeroStrike, target.Uid, "1");
            g.Ui.Pause(200);
            // Hero Action (attack)이라 보복 등 공격 반응이 적용된다.
            g.StrikeAndRetaliate(g.Identity, target, 1, "이리 와!", true);
            if (g.GameEnded) return;
            if (!g.Enemies.Contains(target)) return;   // 격파되어 교전할 것이 없다
            bool aerial = g.HasTrait(g.Identity, "Aerial");
            if (!aerial) return;
            if (target.EngagedWith == g.Active)
            {
                g.Say($"이리 와!: {Josa.Eun(target.Name)} 이미 당신과 교전 중이라 다시 교전하지 않습니다.");
                return;
            }
            target.EngagedWith = g.Active;   // 큰 변경 1 — 덤벼라! 등 교전 반응은 교전 훅이 제시한다
            g.Say($"이리 와!: 비행 — {Josa.Wa(target.Name)} 교전합니다.");
            g.Ui.Animate(AnimKind.Banner, null, "교전!");
            g.Ui.Refresh();
        }
    }

    /// <summary>10015 — 정면 승부</summary>
    [CardHandler("10015", Trigger = CardTrigger.Event, Pack = "wave1b")]
    public sealed class Wave1BEvent_10015 : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            Game g = rt.Game;
            Card target = g.PickEnemy("정면 승부 — 대상", true, true, false);   // 구간11: (attack)이라 경호 적용
            if (target == null) return;
            g.Say($"정면 승부: {Josa.Iga(target.Name)} 당신을 공격합니다.");
            // 전수 재검사 — 빌런 공격은 부스트 카드까지, 하수인 공격은 공격력 보정·
            //   '공격할 때/한 뒤' 강제 효과(09028·10026)까지 정식 경로를 탄다.
            // 구간11 재검수 A — 비활성 빌런(크루 등)도 빌런 공격 경로로 공격한다.
            Wave1BEnemyAttack.Attack(g, target, "정면 승부");
            if (g.GameEnded) return;
            if (g.Enemies.Contains(target))
            {
                g.Ui.Animate(AnimKind.HeroStrike, target.Uid, "5");
                g.Ui.Pause(200);
                g.StrikeAndRetaliate(g.Identity, target, 5, "정면 승부", true);
            }
            return;
        }
    }
    /// <summary>10030 — 고무적인 존재감</summary>
    [CardHandler("10030", Trigger = CardTrigger.Event, Pack = "wave1b")]
    public sealed class Wave1BEvent_10030 : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            Game g = rt.Game;
            // 전수 재검사 — 원문은 "an ally"라 다른 플레이어의 동료도 고를 수 있다.
            // 구간11 재검수 C — 단, 시간대 분리 중에는 다른 시간대 동료는 고를 수 없다.
            var allies = g.Players.Where(p => !p.Defeated && g.KangSameZone(p, g.Active))
                .SelectMany(p => p.Play.Where(c => c.Def.Kind == CardType.Ally)).ToList();
            if (allies.Count == 0) { g.Say("고무적인 존재감: 동료가 없습니다."); return; }
            Card pick = g.PickCharacter("고무적인 존재감 — 대상 동료", allies);
            if (pick != null)
            {
                g.Heal(pick, 1);
                rt.TryReady(pick, "준비");
                g.Say($"고무적인 존재감: {pick.Name} 피해 1 치료 + 준비");
            }
            return;
        }
    }
    /// <summary>09037 — 능숙한 일격 — 난입 전용</summary>
    [CardHandler("09037", Trigger = CardTrigger.Event, Pack = "wave1b")]
    public sealed class Wave1BEvent_09037 : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            Game g = rt.Game;
            g.Say("능숙한 일격은 기본 공격 선언 시 자동으로 제안됩니다.");
            return;
        }
    }
    /// <summary>09038 — 무산! — 난입 전용</summary>
    [CardHandler("09038", Trigger = CardTrigger.Event, Pack = "wave1b")]
    public sealed class Wave1BEvent_09038 : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            Game g = rt.Game;
            g.Say("무산!은 부스트 카드가 공개될 때 자동으로 제안됩니다.");
            return;
        }
    }
    /// <summary>10003 — 헐크 스매시 — 난입 전용</summary>
    [CardHandler("10003", Trigger = CardTrigger.Event, Pack = "wave1b")]
    public sealed class Wave1BEvent_10003 : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            Game g = rt.Game;
            g.Say("헐크 스매시는 기본 공격 선언 시 자동으로 제안됩니다.");
            return;
        }
    }
    /// <summary>10016 — 그 값 치를 거야! — 난입 전용</summary>
    [CardHandler("10016", Trigger = CardTrigger.Event, Pack = "wave1b")]
    public sealed class Wave1BEvent_10016 : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            Game g = rt.Game;
            g.Say("\"그 값 치를 거야!\"는 빌런의 공격 뒤에 자동으로 제안됩니다.");
            return;
        }
    }
    /// <summary>06015 — 묵직한 일격 — 난입 전용</summary>
    [CardHandler("06015", Trigger = CardTrigger.Event, Pack = "wave1b")]
    public sealed class Wave1BEvent_06015 : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            Game g = rt.Game;
            g.Say("묵직한 일격은 기본 공격 선언 시 자동으로 제안됩니다.");
            return;
        }
    }
    /// <summary>06032 — 팀워크 — 난입 전용</summary>
    [CardHandler("06032", Trigger = CardTrigger.Event, Pack = "wave1b")]
    public sealed class Wave1BEvent_06032 : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            Game g = rt.Game;
            g.Say("팀워크는 기본 행동 선언 시 자동으로 제안됩니다.");
            return;
        }
    }
    /// <summary>06008 — 퀀캐리어</summary>
    [CardHandler("06008", Trigger = CardTrigger.Activate, Pack = "wave1b")]
    [CardHandler("09011", Trigger = CardTrigger.Activate, Pack = "wave1b")]
    [CardHandler("08007", Trigger = CardTrigger.Activate, Pack = "wave1b")]
    [CardHandler("10007", Trigger = CardTrigger.Activate, Pack = "wave1b")]
    [CardHandler("10008", Trigger = CardTrigger.Activate, Pack = "wave1b")]
    [CardHandler("06034", Trigger = CardTrigger.Activate, Pack = "wave1b")]
    [CardHandler("10018", Trigger = CardTrigger.Activate, Pack = "wave1b")]
    [CardHandler("08023", Trigger = CardTrigger.Activate, Pack = "wave1b")]
    public sealed class Wave1BActivate_06008 : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card c)
        {
            Game g = rt.Game;
            g.Ui.Sound(SoundKind.Deny);
            return;
        }
    }
    /// <summary>09009 — 레비테이션 망토</summary>
    [CardHandler("09009", Trigger = CardTrigger.Activate, Pack = "wave1b")]
    public sealed class Wave1BActivate_09009 : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card c)
        {
            Game g = rt.Game;
            if (c.Exhausted) { g.Say("레비테이션 망토가 이미 소진되었습니다."); g.Ui.Sound(SoundKind.Deny); return; }
            c.Exhausted = true;
            rt.TryReady(g.Identity, "준비");
            g.Say("레비테이션 망토: 닥터 스트레인지 준비!");
            g.Ui.Animate(AnimKind.Banner, null, "준비!");
            return;
        }
    }
    /// <summary>09008 — 생텀 생토럼</summary>
    [CardHandler("09008", Trigger = CardTrigger.Activate, Pack = "wave1b")]
    public sealed class Wave1BActivate_09008 : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card c)
        {
            Game g = rt.Game;
            if (g.Form != Form.AlterEgo) { g.Say("생텀 생토럼은 일상 형태에서만 사용할 수 있습니다."); g.Ui.Sound(SoundKind.Deny); return; }
            var spells = g.Discard.Where(x => g.HasTrait(x, "Spell")).ToList();
            Card pick = spells.Count == 0 ? null : g.PickCharacter("생텀 생토럼 — 덱에 섞을 주문", spells);
            if (spells.Count > 0 && pick == null) return;
            c.Exhausted = true;
            if (pick != null)
            {
                g.Discard.Remove(pick);
                g.ResetCard(pick);
                pick.Zone = Zone.Deck;
                g.Deck.Add(pick);
                g.Shuffle(g.Deck);
                g.Say($"생텀 생토럼: {Josa.Eul(pick.Name)} 덱에 섞고 카드 1장을 뽑습니다.");
            }
            else g.Say("생텀 생토럼: 버린 카드 더미에 [[주문]] 카드가 없어 카드 1장만 뽑습니다.");
            g.DrawToHand(1);
            return;
        }
    }
    /// <summary>08005 — 제29 안전가옥</summary>
    [CardHandler("08005", Trigger = CardTrigger.Activate, Pack = "wave1b")]
    public sealed class Wave1BActivate_08005 : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card c)
        {
            Game g = rt.Game;
            if (g.Form != Form.AlterEgo) { g.Say("제29 안전가옥은 일상 형태에서만 사용할 수 있습니다."); g.Ui.Sound(SoundKind.Deny); return; }
            var preps = g.Discard.Where(x => g.HasTrait(x, "Preparation")).ToList();
            if (preps.Count == 0) { g.Say("버린 카드 더미에 [[준비]] 카드가 없습니다."); g.Ui.Sound(SoundKind.Bad); return; }
            Card pick = g.PickCharacter("제29 안전가옥 — 회수할 준비 카드", preps);
            if (pick == null) return;
            c.Exhausted = true;
            g.Discard.Remove(pick);
            g.ResetCard(pick);
            pick.Zone = Zone.Hand;
            g.EnterHand(g.Active, pick);
            g.Say($"제29 안전가옥: {Josa.Eul(pick.Name)} 손에 넣습니다.");
            return;
        }
    }
    /// <summary>06017 — 영웅의 전당</summary>
    [CardHandler("06017", Trigger = CardTrigger.Activate, Pack = "wave1b")]
    public sealed class Wave1BActivate_06017 : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card c)
        {
            Game g = rt.Game;
            if (c.Counters < 3) { g.Say($"영웅의 전당: 영광 카운터가 {c.Counters}개뿐입니다. (3개 필요)"); g.Ui.Sound(SoundKind.Deny); return; }
            if (g.Form != Form.AlterEgo) { g.Say("영웅의 전당의 능력은 일상 형태에서만 사용할 수 있습니다."); g.Ui.Sound(SoundKind.Deny); return; }
            c.Exhausted = true;
            c.Counters -= 3;
            g.Say($"영웅의 전당: 영광 카운터 3개 → 카드 3장 드로우 (남은 {c.Counters})");
            g.DrawToHand(3);
            return;
        }
    }
    /// <summary>06007 — 아스가르드 — 패시브</summary>
    [CardHandler("06007", Trigger = CardTrigger.Activate, Pack = "wave1b")]
    public sealed class Wave1BActivate_06007 : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card c)
        {
            Game g = rt.Game;
            if (c.Def.Code == "06007")
            {
                g.Say("아스가르드: 손패 크기 +1 (지속)");
                g.Ui.Sound(SoundKind.Deny);
                return;
            }
            c.Exhausted = true;
            if (g.PlayerCount > 1)
            {
                // v2.0 Phase 3 (4.3 G) — "플레이어 하나를 정합니다. 그 플레이어는 카드 1장을 뽑습니다."
                PlayerState tgt = g.ChooseOnePlayer(c.Name + " — 카드 1장을 뽑을 플레이어",
                    "플레이어 1명을 정해 카드 1장을 뽑게 합니다.");
                if (tgt == null) tgt = g.Active;
                g.Say($"{c.Name}: {Josa.Iga(tgt.Label)} 카드 1장을 뽑습니다.");
                g.DrawFor(tgt, 1);
                return;
            }
            g.DrawToHand(1);
            g.Say($"{c.Name}: 카드 1장 드로우");
            return;
        }
    }
    /// <summary>09019 — 야간 간호사</summary>
    [CardHandler("09019", Trigger = CardTrigger.Activate, Pack = "wave1b")]
    public sealed class Wave1BActivate_09019 : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card c)
        {
            Game g = rt.Game;
            if (c.Counters <= 0) { g.Say("의료 카운터가 없습니다."); g.Ui.Sound(SoundKind.Deny); return; }
            // 전수 재검사 — 원문은 "a hero"라 다른 플레이어의 히어로도 고를 수 있다.
            var heroes = g.Players.Where(p => !p.Defeated && p.Identity != null && p.Form == Form.Hero)
                .Select(p => p.Identity).ToList();
            if (heroes.Count == 0) { g.Say("야간 간호사: 치료할 히어로가 없습니다."); g.Ui.Sound(SoundKind.Deny); return; }
            Card hero = heroes.Count == 1 ? heroes[0]
                : g.PickCharacter("야간 간호사 — 치료할 히어로", heroes);
            if (hero == null) return;
            c.Exhausted = true;
            c.Counters--;
            // 정리1B A6 — 본문 순서대로 치료 먼저, 그다음 상태 카드 1장 버리기(플레이어 선택).
            g.Heal(hero, 1);
            if (hero.Status != Status.None || hero.ToughCards > 0)   // 정리1B A6 — 강인함 카드만 있어도 상태 버리기 대상
            {
                var p = new ChoicePrompt
                {
                    Title = "야간 간호사",
                    Message = "버릴 상태 카드를 고르십시오. (필수)",
                    PreviewCode = "09019",
                    Cancelable = false,
                    CancelLabel = null
                };
                if (hero.Stunned) p.Add("기절 제거");
                if (hero.Confused) p.Add("혼란 제거");
                if (hero.Tough) p.Add("강인함 제거");
                int i = g.Choose(p);
                if (i >= 0 && i < p.Options.Count)
                {
                    string tag = p.Options[i].Label;
                    if (tag.Contains("기절")) hero.Status &= ~Status.Stunned;
                    else if (tag.Contains("혼란")) hero.Status &= ~Status.Confused;
                    else if (tag.Contains("강인함")) g.StripTough(hero);
                    g.Say($"야간 간호사: {tag}");
                }
            }
            if (c.Counters <= 0) g.DiscardFromPlay(c, "의료 카운터 소진");
            return;
        }
    }
    /// <summary>10029 — 순경 — 서포트의 두 행동(위협 옮기기 · 모은 위협만큼 피해).</summary>
    [CardHandler("10029", Trigger = CardTrigger.Activate, Pack = "wave1b")]
    public sealed class Wave1BActivate_10029 : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card c)
        {
            Game g = rt.Game;
            if (c.Exhausted) { g.Say("순경이 이미 소진되었습니다."); g.Ui.Sound(SoundKind.Deny); return; }
            var p = new ChoicePrompt
            {
                Title = "순경",
                Message = $"하나를 고르세요. (이곳의 위협 {c.Counters})",
                PreviewCode = "10029"
            };
            p.Add("음모 하나에서 위협 1을 이곳으로 옮긴다");
            p.Add($"순경을 소진하고 버린다 — 이곳의 위협 {c.Counters}만큼 하수인 하나에게 피해");
            int i = g.Choose(p);
            if (i < 0) return;
            if (i == 0)
            {
                Card sch = g.PickSchemeForThreatRemoval(1);
                if (sch == null) { g.Say("순경: 위협을 옮길 음모가 없습니다."); return; }
                int before = g.SchemeThreatOf(sch);
                if (before <= 0) { g.Say("순경: 그 음모에 옮길 위협이 없습니다."); return; }
                c.Exhausted = true;   // 행동 비용(소진)은 효과 해결 전에 낸다
                // 웨이브1 검수 — 직접 차감하면 위기·제거 불가 판정과 위협 0이 된
                // 부가 음모의 격파 처리를 건너뛴다. 저지가 아닌 직접 제거(Direct)로
                // RemoveThreat 를 거치고, 카운터는 실제 제거량만큼만 올린다
                // (제거가 막히면 0이라 카운터도 오르지 않는다).
                g.RemoveThreat(sch, 1, "순경", ThreatRemovalSource.Direct);
                int removed = Math.Min(1, Math.Max(0, before - Math.Max(0, g.SchemeThreatOf(sch))));
                c.Counters += removed;
                if (removed > 0) g.Say($"순경: '{sch.Name}'에서 위협 {removed}을 이곳으로 옮깁니다. (이곳의 위협 {c.Counters})");
                else g.Say($"순경: '{sch.Name}'에서 위협을 옮기지 못했습니다. (이곳의 위협 {c.Counters})");
                g.Ui.Refresh();
                return;
            }
            // 두 번째 행동 — 이곳의 위협 1개마다 하수인 하나에게 피해 1.
            int dmg = c.Counters;
            if (dmg <= 0) { g.Say("순경: 이곳에 위협이 없어 피해를 주지 못합니다."); g.Ui.Sound(SoundKind.Deny); return; }
            if (g.Minions.Count == 0) { g.Say("순경: 하수인이 없습니다."); g.Ui.Sound(SoundKind.Deny); return; }
            Card t = g.PickEnemy("순경 — 피해 " + dmg, false, true, true);
            if (t == null) { g.Say("순경: 대상을 고르지 않아 사용하지 않았습니다."); return; }
            c.Exhausted = true;
            g.Say($"순경: 이곳의 위협 {dmg}만큼 {t.Name}에게 피해 {dmg}점");
            g.Ui.Animate(AnimKind.HeroStrike, t.Uid, dmg.ToString());
            g.DealDamage(t, dmg, false, "순경", true);
            g.DiscardFromPlay(c, "순경");
            g.Ui.Refresh();
        }
    }
    /// <summary>09002 — 웡 — 동료의 '행동'</summary>
    [CardHandler("09002", Trigger = CardTrigger.Activate, Pack = "wave1b")]
    public sealed class Wave1BActivate_09002 : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card c)
        {
            Game g = rt.Game;
            if (c.Exhausted) { g.Say("웡이 이미 소진되었습니다."); g.Ui.Sound(SoundKind.Deny); return; }
            var p = new ChoicePrompt
            {
                Title = "웡",
                Message = "하나를 고르세요.",
                PreviewCode = "09002"
            };
            p.Add("피해 1점 치료");
            p.Add("인보케이션 덱 맨 위 카드 버리기");
            int i = g.Choose(p);
            if (i < 0) return;   // 전수 재검사 — 취소하면 소진도 효과도 없다
            c.Exhausted = true;
            if (i == 0) g.Heal(g.Identity, 1);
            else g.DiscardInvocation("웡");
            return;
        }
    }
    /// <summary>06010 — 최고 마법사 — 패시브</summary>
    [CardHandler("06010", Trigger = CardTrigger.Activate, Pack = "wave1b")]
    [CardHandler("06009", Trigger = CardTrigger.Activate, Pack = "wave1b")]
    [CardHandler("08009", Trigger = CardTrigger.Activate, Pack = "wave1b")]
    [CardHandler("09010", Trigger = CardTrigger.Activate, Pack = "wave1b")]
    [CardHandler("10009", Trigger = CardTrigger.Activate, Pack = "wave1b")]
    [CardHandler("10010", Trigger = CardTrigger.Activate, Pack = "wave1b")]
    [CardHandler("09026", Trigger = CardTrigger.Activate, Pack = "wave1b")]
    public sealed class Wave1BActivate_06010 : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card c)
        {
            Game g = rt.Game;
            g.Ui.Sound(SoundKind.Deny);
            return;
        }
    }
    /// <summary>10032 — 임기응변. 정리1B D1 — 클릭하면 자원 사용 안내(20020과 통일).</summary>
    [CardHandler("10032", Trigger = CardTrigger.Activate, Pack = "wave1b")]
    public sealed class Wave1BActivate_10032 : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card c)
        {
            Game g = rt.Game;
            g.Say("임기응변: 카드 비용을 낼 때 자원으로 버려 만능 자원 1개를 냅니다.");
            g.Ui.Sound(SoundKind.Deny);
            return;
        }
    }
    /// <summary>06020 — 헤임달</summary>
    [CardHandler("06020", Trigger = CardTrigger.AllyEnter, Pack = "wave1b")]
    public sealed class Wave1BAlly_06020 : IAllyEnterHandler
    {
        public void OnEnterPlay(CardRuntime rt, Card ally)
        {
            // v3.15.17 — 공개 과정 반응 연기(G, RRG v1.8 p.38): 이 반응이 공개 과정 중에
            //   격발되면 공개 1~4단계가 끝날 때까지 대기한다. 공개 밖이면 바로 해결한다.
            Game g = rt.Game;
            if (g.TryDeferRevealResponse("헤임달", "동료가 들어온 뒤", () => { ResolveEnter(rt, ally); return true; })) return;
            ResolveEnter(rt, ally);
        }

        private void ResolveEnter(CardRuntime rt, Card ally)
        {
            Game g = rt.Game;
            // 원문은 선택 반응(Response)이다 — 발동하면 반드시 1장을 버려야 하므로
            //   조우 덱 위를 보기 전에 쓸지 묻는다(자동 발동이면 거절할 수 없었다).
            var ask = new ChoicePrompt
            {
                Title = "헤임달",
                Message = "조우 덱 맨 위 3장을 보고 1장을 버린 뒤 나머지를 원하는 순서로 돌려놓을까요?",
                PreviewCode = "06020",
                CancelLabel = "넘어간다"
            };
            ask.Add("사용한다 — 3장 확인");
            if (g.Choose(ask) != 0) return;
            var peek = new List<Card>();
            for (int i = 0; i < 3 && g.EncounterDeck.Count > 0; i++) { peek.Add(g.EncounterDeck[0]); g.EncounterDeck.RemoveAt(0); }
            if (peek.Count == 0) return;
            var p = new ChoicePrompt
            {
                Title = "카드 확인!",
                PreviewCode = "06020",
                Cancelable = false, CancelLabel = null   // 2026-12-24 — 버릴 카드를 반드시 고른다
            };
            foreach (Card pc in peek) p.Add(pc.Name, pc);
            int i2 = g.Choose(p);
            if (i2 < 0) i2 = 0;
            Card drop = (Card)p.Options[i2].Tag;
            var rest = peek.Where(pc => pc != drop).ToList();
            g.ToEncounterDiscard(drop);
            // v3.14.3 — 원문: "put the rest back on top of the encounter deck in any order."
            //   섞지 않고 플레이어가 정한 순서대로 덱 위에 올린다(먼저 고른 카드가 맨 위).
            var ordered = new List<Card>();
            while (rest.Count > 0)
            {
                Card pick = rest.Count == 1 ? rest[0] : null;
                if (pick == null)
                {
                    var q = new ChoicePrompt
                    {
                        Title = "헤임달 — 덱 위에 놓을 순서",
                        Message = "먼저 고른 카드가 조우 덱 맨 위에 놓입니다.",
                        PreviewCode = "06020",
                        Mode = ChoiceMode.Interrupt,
                        Cancelable = false,
                        CancelLabel = null
                    };
                    foreach (Card pc in rest) q.Add(pc.Name, pc);
                    int idx = g.Choose(q);
                    pick = idx >= 0 && idx < q.Options.Count ? (Card)q.Options[idx].Tag : rest[0];
                }
                if (pick == null || !rest.Remove(pick)) break;
                ordered.Add(pick);
            }
            for (int k = ordered.Count - 1; k >= 0; k--)
            {
                ordered[k].Zone = Zone.EncounterDeck;
                g.EncounterDeck.Insert(0, ordered[k]);
            }
            g.Say($"헤임달: {Josa.Eul(drop.Name)} 버리고 나머지 {ordered.Count}장을 원하는 순서로 덱 위에 돌려놓습니다.");
            return;
        }
    }
    /// <summary>09012 — 브라더 부두. 정리 3단계 항목8 A2: "your deck"은 조종자
    /// 덱/손패다(종전에는 활성 플레이어 덱을 봤다). 공개 과정 연기는 디스패치
    /// 공용 큐가 맡고, 재판 56042와 같은 판정으로 맞춘다.</summary>
    [CardHandler("09012", Trigger = CardTrigger.AllyEnter, Pack = "wave1b")]
    public sealed class Wave1BAlly_09012 : IAllyEnterHandler
    {
        public void OnEnterPlay(CardRuntime rt, Card ally)
        {
            Game g = rt.Game;
            if (g.IsTextBlanked(ally)) return;
            PlayerState controller = g.ControllerOf(ally) ?? g.Active;
            using (g.As(controller))
            {
                // 전수 재검사 — 반응이라 쓰지 않기로 하면 덱 위를 보지도, 섞지도 않는다.
                var pr = new ChoicePrompt
                {
                    Title = "브라더 부두",
                    Message = "덱 맨 위 5장에서 이벤트 카드를 찾아 손에 넣을까요?",
                    PreviewCode = "09012",
                    CancelLabel = "넘어간다"
                };
                pr.Add("찾는다");
                if (g.Choose(pr) != 0) return;
                // v3.13.10 — 탐색은 플레이어가 직접: 5장을 보여 주고 이벤트만 고르게 한다(선택 안 함 가능).
                Card found = g.SearchTopFor(ally, 5, d => d != null && d.Kind == CardType.Event);
                if (found != null)
                {
                    g.Deck.Remove(found);
                    found.Zone = Zone.Hand;
                    g.EnterHand(g.Active, found);
                    g.Say($"브라더 부두: 덱 맨 위 5장에서 {Josa.QEul(found.Name)} 손에 넣습니다.");
                }
                else g.Say("브라더 부두: 이벤트 카드를 손에 넣지 않았습니다.");
            }
        }
    }
    /// <summary>06012 — 발키리 — 난입: 하수인 하나에게 피해 2점(비용을 [energy] 자원으로 지불했으면 3점).</summary>
    [CardHandler("06012", Trigger = CardTrigger.AllyEnter, Pack = "wave1b")]
    public sealed class Wave1BAlly_06012 : IAllyEnterHandler
    {
        public void OnEnterPlay(CardRuntime rt, Card ally)
        {
            // v3.15.17 — 공개 과정 반응 연기(G, RRG v1.8 p.38): 이 반응이 공개 과정 중에
            //   격발되면 공개 1~4단계가 끝날 때까지 대기한다. 공개 밖이면 바로 해결한다.
            Game g = rt.Game;
            if (g.TryDeferRevealResponse("발키리", "동료가 들어온 뒤", () => { ResolveEnter(rt, ally); return true; })) return;
            ResolveEnter(rt, ally);
        }

        private void ResolveEnter(CardRuntime rt, Card ally)
        {
            Game g = rt.Game;
            if (g.IsTextBlanked(ally)) return;   // 구간8 재검수 — 본문 무효면 등장 반응 없음
            if (g.Minions.Count == 0) { g.Say("발키리: 하수인이 없어 피해를 주지 못합니다."); return; }
            // v3.14.3 — 원문: "(If this card's cost was paid using a [energy] resource, deal 3 damage instead.)"
            bool energy = g.PlayingPayment != null && !g.PlayingPayment.Cancelled && g.PlayingPayment.HasType("energy");
            int dmg = energy ? 3 : 2;
            // 구간8 — 선택 반응이라 사용 여부를 먼저 묻는다. 수락 후 대상 취소는 효과만 취소.
            var offer = new ChoicePrompt
            {
                Title = "발키리",
                Message = $"발키리가 플레이 영역에 들어왔습니다. 반응으로 하수인 하나에게 피해 {dmg}점을 입힐까요?",
                PreviewCode = "06012",
                CancelLabel = "넘어간다"
            };
            offer.Add("반응 사용");
            offer.Add("넘어간다");
            if (g.Choose(offer) != 0) return;
            Card t;
            g.SuppressPlayCancelDepth++;
            try { t = g.PickEnemy($"발키리 — 피해 {dmg}", false, true, true); }
            finally { g.SuppressPlayCancelDepth--; }
            if (t == null) { g.Say("발키리: 대상을 고르지 않아 피해를 주지 못합니다."); return; }
            g.Say($"발키리: {t.Name}에게 피해 {dmg}점" + (energy ? " (에너지 자원으로 지불)" : ""));
            g.Ui.Animate(AnimKind.HeroStrike, t.Uid, dmg.ToString());
            g.DealDamage(t, dmg, false, "발키리", true);
        }
    }
    /// <summary>10012 — 센트리</summary>
    [CardHandler("10012", Trigger = CardTrigger.AllyEnter, Pack = "wave1b")]
    public sealed class Wave1BAlly_10012 : IAllyEnterHandler
    {
        public void OnEnterPlay(CardRuntime rt, Card ally)
        {
            Game g = rt.Game;
            if (g.IsTextBlanked(ally)) return;   // 구간11 판단8 본문 무효
            // 구간11 판단4 — "your control"이라 받는 사람은 지금 플레이어가 아니라
            // 센트리를 조종하게 된 플레이어다. 조우 공개 과정 중 등장하면 강제 반응은
            // 공개 1~4단계가 끝난 뒤 해결되고, 그때 받은 뒷면 카드는 같은 공개
            // 단계의 줄(RevealFacedownEncountersForPlayer/RevealQueuedFacedownEncounters)에
            // 들어가 바로 이어서 공개된다.
            PlayerState controller = g.ControllerOf(ally) ?? g.Active;
            if (g.TryDeferRevealResponse("센트리", "동료가 들어온 뒤",
                    () => { ResolveEnter(g, controller); return true; }, forced: true)) return;
            ResolveEnter(g, controller);
        }

        private static void ResolveEnter(Game g, PlayerState controller)
        {
            // 전수 재검사 — "deal yourself 1 encounter card"는 뒷면으로 받는 것이다.
            g.Say("센트리: 강제 반응 — 뒷면 조우 카드를 1장 받습니다.");
            g.Wave3GiveFacedownEncounter(controller, "센트리");
        }
    }
    /// <summary>08011 — 에이전트 콜슨. 정리 3단계 항목8 B1: 재판 50047과 같은
    /// 공용 처리(W91CoulsonEnter — 거절 시 탐색·셔플 없음, 조종자 덱/손패)를 쓴다.
    /// 공개 과정 연기는 디스패치 공용 큐가 맡는다.</summary>
    [CardHandler("08011", Trigger = CardTrigger.AllyEnter, Pack = "wave1b")]
    public sealed class Wave1BAlly_08011 : IAllyEnterHandler
    {
        public void OnEnterPlay(CardRuntime rt, Card ally)
        {
            rt.Game.W91CoulsonEnter(ally);
        }
    }
    /// <summary>08019 — 닉 퓨리</summary>
    [CardHandler("08019", Trigger = CardTrigger.AllyEnter, Pack = "wave1b")]
    public sealed class Wave1BAlly_08019 : IAllyEnterHandler
    {
        public void OnEnterPlay(CardRuntime rt, Card ally)
        {
            // v3.15.17 — 공개 과정 반응 연기(G, RRG v1.8 p.38): 이 반응이 공개 과정 중에
            //   격발되면 공개 1~4단계가 끝날 때까지 대기한다. 공개 밖이면 바로 해결한다.
            Game g = rt.Game;
            if (g.TryDeferRevealResponse("닉 퓨리", "동료가 들어온 뒤", () => { ResolveEnter(rt, ally); return true; }, forced: true)) return;
            ResolveEnter(rt, ally);
        }

        private void ResolveEnter(CardRuntime rt, Card ally)
        {
            Game g = rt.Game;
            var p = new ChoicePrompt
            {
                Title = "닉 퓨리",
                Message = "하나를 고르세요.",
                PreviewCode = "08019",
                Cancelable = false   // v3.13.3 — 강제 반응이라 건너뛸 수 없다
            };
            p.Add("음모 하나에서 위협 2 제거");
            p.Add("카드 3장 뽑기");
            p.Add("적 하나에게 피해 4점");
            int i = g.Choose(p);
            if (i < 0 || i > 2) i = 1;   // 2026-12-24 — 강제 반응이라 취소 누수 시에도 건너뛰지 않는다(카드 뽑기로)
            if (i == 0) { Card sch = g.PickSchemeForThreatRemoval(2, null, true); if (sch != null) g.RemoveThreat(sch, 2, "닉 퓨리"); }
            else if (i == 1) g.DrawToHand(3);
            else { Card t = g.PickEnemy("닉 퓨리 — 피해 4", true, true, true, null, true); if (t != null) g.DealDamage(t, 4, false, "닉 퓨리", true); }   // 피해 효과는 공격이 아니다(경호 무시, v1.9.1) · 강제 반응이라 취소 불가(2026-12-24)
            return;
        }
    }
    /// <summary>09030 — 주문 무효화 — 당신의 히어로에게 장착한다(빌런이 아니다).</summary>
    [CardHandler("09030", Trigger = CardTrigger.Attach, Pack = "wave1b")]
    public sealed class Wave1BAttach_09030 : IAttachHandler
    {
        public bool Attach(CardRuntime rt, Card attachment)
        {
            Game g = rt.Game;
            Card hero = g.Identity;
            if (hero == null) return false;
            attachment.Zone = Zone.Play;
            attachment.Host = hero;
            hero.Attachments.Add(attachment);
            g.Say($"{Josa.Iga(attachment.Name)} {g.IdentityName}에게 장착됩니다.");
            g.Ui.Animate(AnimKind.Attach, hero.Uid, attachment.Def.Code);
            g.Ui.Refresh();
            return true;
        }
    }
    /// <summary>06026 — 오딘의 분노</summary>
    [CardHandler("06026", Trigger = CardTrigger.Obligation, Pack = "wave1b")]
    public sealed class Wave1BObligation_06026 : IObligationHandler
    {
        public void ResolveSecondOption(CardRuntime rt, Card c)
        {
            Game g = rt.Game;
            // v3.14.3 — 원문: "You may flip to alter-ego form. Choose: • Exhaust Odinson → remove this card
            //  from the game. • Discard Mjolnir …". 08025(신분 말소 통지)과 같은 패턴으로 전환 단계를 넣는다.
            // 2026-12-12 사용자 결정(의무 통일) — 두 번째 선택지는 묠니르(손/플레이)가 있거나
            //  아직 기절이 아닐 때만 고를 수 있다(둘 다 없으면 아무 효과도 없다). 두 번째를
            //  고를 수 없으면 전환을 거부해 첫 선택지까지 피할 수 없다.
            bool secondAvailable06026 = g.Hand.Any(x => x.Def.Code == "06009")
                || g.Play.Any(x => x.Def.Code == "06009")
                || (g.Identity.Status & Status.Stunned) == 0;
            if (g.Form == Form.Hero)
            {
                bool mustFlip = !secondAvailable06026 && !g.Identity.Exhausted;
                var flip = new ChoicePrompt
                {
                    Title = "오딘의 분노",
                    Message = mustFlip
                        ? "두 번째 선택지를 고를 수 없어 일상 형태로 전환해야 합니다."
                        : "일상 형태로 전환할 수 있습니다. 전환할까요?",
                    PreviewCode = "06026",
                    Cancelable = false
                };
                flip.Add("일상 형태로 전환한다");
                if (!mustFlip) flip.Add("히어로 형태를 유지한다");
                if (g.Choose(flip) == 0)
                {
                    // 카드 효과 전환 경로를 탄다: 형태 변경 반응·전환 불가 효과를 지키고
                    //   자발적 형태 변경 횟수는 소모하지 않는다(RRG Form).
                    g.FlipFormIfPossible();
                }
            }
            Card mj = g.Hand.FirstOrDefault(x => x.Def.Code == "06009") ?? g.Play.FirstOrDefault(x => x.Def.Code == "06009");
            // '오딘손을 소진 → 제거'는 일상 형태이고 아직 소진하지 않았을 때만 고를 수 있다.
            bool canRemove = g.Form == Form.AlterEgo && !g.Identity.Exhausted;
            // 전환 반응으로 상태가 바뀌었을 수 있어 두 번째 선택지 가용성을 다시 판정한다.
            secondAvailable06026 = mj != null || (g.Identity.Status & Status.Stunned) == 0;
            if (!canRemove && !secondAvailable06026)
            {
                g.Say("오딘의 분노: 고를 수 있는 선택지가 없어 효과 없이 버립니다.");
                c.Zone = Zone.EncounterDiscard;
                g.EncounterDiscard.Add(c);
                return;
            }
            var p = new ChoicePrompt
            {
                Title = "오딘의 분노",
                Message = canRemove
                    ? "다음 중 하나를 고르세요."
                    : $"{Josa.Iga(g.IdentityName)} 이미 소진되었거나 일상 형태가 아니라 '소진 → 제거'는 고를 수 없습니다.",
                PreviewCode = "06026",
                Cancelable = false
            };
            p.Add("오딘손을 소진하고 이 카드를 게임에서 제거", "remove", null, canRemove);
            p.Add("묠니르를 버리고 기절 (이 카드는 버림)", null,
                secondAvailable06026 ? null : "묠니르가 없고 이미 기절이라 고를 수 없습니다", secondAvailable06026);
            int i = g.Choose(p);
            if (i == 0 && !canRemove) i = 1;
            if (i == 1 && !secondAvailable06026) i = 0;
            if (i < 0) i = canRemove ? 0 : 1;
            if (i == 0)
            {
                g.Identity.Exhausted = true;
                c.Zone = Zone.Removed;
                g.Say("오딘의 분노: 오딘손이 소진하고 카드를 게임에서 제거합니다.");
            }
            else
            {
                if (mj != null)
                {
                    g.Hand.Remove(mj); g.Play.Remove(mj);
                    g.ResetCard(mj);
                    mj.Zone = Zone.Discard;
                    g.Discard.Add(mj);
                    g.ResetCard(mj);
                    g.Say("오딘의 분노: 묠니르를 버립니다.");
                }
                else g.Say("오딘의 분노: 묠니르가 없습니다.");
                g.AddStatus(g.Identity, Status.Stunned, "기절");
                c.Zone = Zone.EncounterDiscard;
                g.EncounterDiscard.Add(c);
            }
            return;
        }
    }
    /// <summary>08025 — 신분 말소 통지</summary>
    [CardHandler("08025", Trigger = CardTrigger.Obligation, Pack = "wave1b")]
    public sealed class Wave1BObligation_08025 : IObligationHandler
    {
        public void ResolveSecondOption(CardRuntime rt, Card c)
        {
            Game g = rt.Game;
            // v3.13.4 — 원문: "You may flip to alter-ego form. Choose: • Exhaust Natasha Romanoff → remove this
            //  card from the game. • Discard the [[Preparation]] card you control with the highest cost. …"
            //  ① 히어로 형태면 일상으로 전환할지 먼저 묻는다(전환해야만 '나타샤 소진 → 제거'를 고를 수 있다).
            if (g.Form == Form.Hero)
            {
                var flip = new ChoicePrompt
                {
                    Title = "신분 말소 통지",
                    Message = "일상 형태로 전환할 수 있습니다. 전환할까요?",
                    PreviewCode = "08025",
                    Cancelable = false
                };
                flip.Add("일상 형태로 전환한다");
                flip.Add("히어로 형태를 유지한다");
                if (g.Choose(flip) == 0)
                {
                    // 카드 효과 전환 경로를 탄다: 형태 변경 반응·전환 불가 효과를 지키고
                    //   자발적 형태 변경 횟수는 소모하지 않는다(RRG Form).
                    g.FlipFormIfPossible();
                }
            }
            var preps = g.Play.Where(x => !x.Def.Permanent && g.HasTrait(x, "Preparation")).OrderByDescending(x => x.Def.Cost).ToList(); // 영속 제외
            //  ② '나타샤 로마노프를 소진'은 일상 형태이고 아직 소진하지 않았을 때만 고를 수 있다.
            bool canRemove = g.Form == Form.AlterEgo && !g.Identity.Exhausted;
            var p = new ChoicePrompt
            {
                Title = "신분 말소 통지",
                Message = canRemove
                    ? "다음 중 하나를 고르세요."
                    : $"{Josa.Iga(g.IdentityName)} 이미 소진되었거나 일상 형태가 아니라 '소진 → 제거'는 고를 수 없습니다.",
                PreviewCode = "08025",
                // 두 번째 선택지는 준비 카드가 없어도 쇄도로 항상 고를 수 있다 — 취소로 피할 수 없다.
                Cancelable = false
            };
            p.Add("나타샤 로마노프를 소진하고 이 카드를 게임에서 제거", "remove", null, canRemove);
            p.Add("비용이 가장 높은 [[준비]] 카드를 버린다 (없으면 쇄도)");
            int i = g.Choose(p);
            if (i == 0 && !canRemove) i = 1;
            if (i < 0) i = canRemove ? 0 : 1;
            if (i == 0)
            {
                g.Identity.Exhausted = true;
                c.Zone = Zone.Removed;
                g.Say("신분 말소 통지: 나타샤가 소진하고 카드를 게임에서 제거합니다.");
            }
            else if (preps.Count > 0)
            {
                // 가장 높은 비용이 동률이면 플레이어가 버릴 카드를 고른다.
                var highest = preps.Where(x => x.Def.Cost == preps[0].Def.Cost).ToList();
                Card drop = highest.Count == 1 ? highest[0]
                    : g.PickCharacter("신분 말소 통지 — 버릴 [[준비]] 카드", highest, true) ?? highest[0];
                g.DiscardFromPlay(drop, "신분 말소 통지");
                c.Zone = Zone.EncounterDiscard;
                g.EncounterDiscard.Add(c);
                g.Say("신분 말소 통지: 준비 카드를 버립니다.");
            }
            else
            {
                g.Say("신분 말소 통지: 버릴 준비 카드가 없어 쇄도를 얻습니다.");
                g.ToEncounterDiscard(c);
                g.Surge("신분 말소 통지");
            }
            return;
        }
    }
    /// <summary>09027 — 신체적 피로</summary>
    [CardHandler("09027", Trigger = CardTrigger.Obligation, Pack = "wave1b")]
    public sealed class Wave1BObligation_09027 : IObligationHandler
    {
        public void ResolveSecondOption(CardRuntime rt, Card c)
        {
            Game g = rt.Game;
            // v3.14.3 — 원문: "You may flip to alter-ego form. Choose: • Exhaust Stephen Strange → remove this
            //  card from the game. • The cost of the next event card you play is increased by 3. After you play
            //  that event, discard this obligation." — 08025 패턴의 전환 단계를 넣는다.
            if (g.Form == Form.Hero)
            {
                var flip = new ChoicePrompt
                {
                    Title = "신체적 피로",
                    Message = "일상 형태로 전환할 수 있습니다. 전환할까요?",
                    PreviewCode = "09027",
                    Cancelable = false
                };
                flip.Add("일상 형태로 전환한다");
                flip.Add("히어로 형태를 유지한다");
                if (g.Choose(flip) == 0)
                {
                    // 전수 재검사 — 카드 효과 전환은 형태 변경 반응을 태우되
                    //   라운드 1회 자발 전환에는 세지 않는다(RRG Form).
                    if (!g.ChangeFormByEffect()) g.Say("신체적 피로: 형태를 바꿀 수 없습니다.");
                }
            }
            bool canRemove = g.Form == Form.AlterEgo && !g.Identity.Exhausted;
            var p = new ChoicePrompt
            {
                Title = "신체적 피로",
                Message = canRemove
                    ? "다음 중 하나를 고르세요."
                    : $"{Josa.Iga(g.IdentityName)} 이미 소진되었거나 일상 형태가 아니라 '소진 → 제거'는 고를 수 없습니다.",
                PreviewCode = "09027",
                // 두 번째 선택지(다음 이벤트 비용 +3)는 항상 고를 수 있다 — 취소로 피할 수 없다.
                Cancelable = false
            };
            p.Add("스티븐 스트레인지를 소진하고 이 카드를 게임에서 제거", "remove", null, canRemove);
            p.Add("다음 이벤트의 비용 +3 (그 이벤트를 플레이한 뒤 이 카드를 버림)");
            int i = g.Choose(p);
            if (i == 0 && !canRemove) i = 1;
            if (i < 0) i = canRemove ? 0 : 1;
            if (i == 0)
            {
                g.Identity.Exhausted = true;
                c.Zone = Zone.Removed;
                g.Say("신체적 피로: 스티븐이 소진하고 카드를 게임에서 제거합니다.");
            }
            else
            {
                g.EventCostPenalty += 3;
                // v3.14.3 — 원문대로 다음 이벤트를 플레이한 **뒤**에 버린다. 그전까지는 플레이 영역에 남겨 둔다.
                c.Zone = Zone.Play;
                g.Play.Add(c);
                g.Active.Wave1BPendingObligation = c;
                g.Say("신체적 피로: 다음 이벤트의 비용이 3 늘어나고, 그 이벤트를 플레이한 뒤 이 카드를 버립니다.");
            }
            return;
        }
    }
    /// <summary>10025 — 내면의 악마</summary>
    [CardHandler("10025", Trigger = CardTrigger.Obligation, Pack = "wave1b")]
    public sealed class Wave1BObligation_10025 : IObligationHandler
    {
        public void ResolveSecondOption(CardRuntime rt, Card c)
        {
            Game g = rt.Game;
            g.FlipFormIfPossible();
            if (g.Form == Form.AlterEgo)
            {
                // v3.14.3 — 원문: "discard 2 cards from your hand" — 무작위가 아니라 플레이어가 고른다.
                for (int i = 0; i < 2 && g.Hand.Count > 0; i++)
                {
                    var p = new ChoicePrompt
                    {
                        Title = "내면의 악마",
                        Message = $"브루스 배너: 손에서 버릴 카드를 고르세요. (필수 · {i + 1}/2)",
                        PreviewCode = "10025",
                        Mode = ChoiceMode.TargetHand,
                        Cancelable = false,
                        CancelLabel = null
                    };
                    foreach (Card h in g.Hand) p.Add(h.Name, h);
                    int idx = g.Choose(p);
                    if (idx < 0 || idx >= p.Options.Count) idx = 0;
                    Card drop = (Card)p.Options[idx].Tag;
                    g.DiscardFromHand(drop);
                    g.Say($"내면의 악마: {Josa.Eul(drop.Name)} 버립니다.");
                }
            }
            else
            {
                g.Identity.Exhausted = true;
                g.Say("내면의 악마: 헐크가 소진합니다.");
            }
            c.Zone = Zone.EncounterDiscard;
            g.EncounterDiscard.Add(c);
            return;
        }
    }
    /// <summary>06030 — 책략가</summary>
    [CardHandler("06030", Trigger = CardTrigger.Treachery, Pack = "wave1b")]
    public sealed class Wave1BTreachery_06030 : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card c)
        {
            Game g = rt.Game;
            var types = new HashSet<CardType>();
            if (g.Deck.Count == 0) g.RefillPlayerDeckIfEmpty();
            for (int i = 0; i < 3 && g.Deck.Count > 0; i++)
            {
                Card top = g.TopDiscardCandidate();
                if (top == null) break;
                types.Add(top.Def.Kind);
                g.Say($"책략가: {Josa.Eul(top.Name)} 버립니다. ({top.Def.TypeName})");
            }
            if (g.Deck.Count == 0) g.RefillPlayerDeckIfEmpty();
            if (types.Count > 0) g.PlaceThreat(g.MainScheme, types.Count, "책략가");
            return;
        }
    }
    /// <summary>08029 — 치명적인 사격</summary>
    [CardHandler("08029", Trigger = CardTrigger.Treachery, Pack = "wave1b")]
    public sealed class Wave1BTreachery_08029 : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card c)
        {
            Game g = rt.Game;
            // "you control" — 장착된 업그레이드(정체성·동료 장착)도 포함한다.
            var ups = g.Play.Where(x => x.Def.Kind == CardType.Upgrade && !x.Def.Permanent)
                .Concat(g.Play.SelectMany(x => x.Attachments).Where(x => x.Def.Kind == CardType.Upgrade && !x.Def.Permanent))
                .Concat(g.Identity != null ? g.Identity.Attachments.Where(x => x.Def.Kind == CardType.Upgrade && !x.Def.Permanent) : Enumerable.Empty<Card>())
                .Distinct().ToList();
            if (ups.Count > 0)
            {
                Card drop = g.PickCharacter("치명적인 사격 — 버릴 업그레이드", ups, true);
                if (drop == null) drop = ups[0];   // v3.13.3 — 강제(버릴 업그레이드가 있으면 반드시 버린다)
                g.DiscardFromPlay(drop, "치명적인 사격");
            }
            if (g.Form == Form.AlterEgo) g.PlaceThreat(g.MainScheme, 1, "치명적인 사격");
            else g.HitIdentity(1, "치명적인 사격");
            return;
        }
    }
    /// <summary>09031 — 사고 전파</summary>
    [CardHandler("09031", Trigger = CardTrigger.Treachery, Pack = "wave1b")]
    public sealed class Wave1BTreachery_09031 : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card c)
        {
            Game g = rt.Game;
            // v3.14.3 — 원문에는 '손이 비었을 때 쇄도'가 없다. 손이 비면 버릴 카드가 없어 효과만 끝난다.
            if (g.Hand.Count == 0) { g.Say("사고 전파: 손에 카드가 없어 버릴 카드가 없습니다."); return; }
            // 전수 재검사 — 비용이 가장 높은 카드가 여럿이면 플레이어가 고른다.
            int maxCost = g.Hand.Max(x => x.Def.Cost);
            var tied = g.Hand.Where(x => x.Def.Cost == maxCost).ToList();
            Card drop = tied.Count == 1 ? tied[0] : g.PickCharacter("사고 전파 — 버릴 카드 (가장 높은 비용)", tied, true);
            if (drop == null) drop = tied[0];
            int cost = Math.Max(0, drop.Def.Cost);
            g.DiscardFromHand(drop);
            g.Say($"사고 전파: 손에서 비용이 가장 높은 {Josa.Eul(drop.Name)} 버립니다. (기본 비용 {cost})");
            // v3.14.3 — 원문: "place threat equal to that card's printed cost" / "take damage equal to …".
            //   0비용 카드는 0이다(예전에는 Math.Max(1, cost) 로 위협·피해가 1이었다).
            if (cost <= 0) return;
            if (g.Form == Form.AlterEgo) g.PlaceThreat(g.MainScheme, cost, "사고 전파");
            else g.HitIdentity(cost, "사고 전파");
            return;
        }
    }
    /// <summary>10028 — 타이탄들의 충돌</summary>
    [CardHandler("10028", Trigger = CardTrigger.Treachery, Pack = "wave1b")]
    public sealed class Wave1BTreachery_10028 : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card c)
        {
            Game g = rt.Game;
            // v3.14.3 — 원문: "The enemy with the highest ATK attacks the hero or ally with the highest ATK
            //  (the first player chooses on ties). If the attack is not made this way, this card gains surge."
            //  ① 적의 공격력은 지금 적용되는 보정까지 포함해 고른다.
            // 구간11 재검수 C — 시간대 분리 중에는 공개한 플레이어(Active)의 시간대
            // 적만 공격자 후보가 된다. 다른 시간대 하수인은 이 시간대 캐릭터를 공격할 수 없다.
            var enemies = g.Enemies.Where(e => e != null && e.Def != null && g.KangCardInActiveZone(e)).ToList();
            if (enemies.Count == 0) { g.Surge(c.Name); return; }
            // 전수 재검사 — 동률이면 첫 번째 플레이어가 고른다(프롬프트로 선택).
            int firstIdx = Math.Max(0, Math.Min(g.Players.Count - 1, g.FirstPlayerIndex));
            int maxEnemyAtk = enemies.Max(e => EnemyAtkFor(g, e));
            var tiedEnemies = enemies.Where(e => EnemyAtkFor(g, e) == maxEnemyAtk).ToList();
            Card enemy;
            if (tiedEnemies.Count == 1) enemy = tiedEnemies[0];
            else using (g.As(g.Players[firstIdx]))
                // 구간11 재검수 C — 프롬프트 PlayerIndex를 첫 번째 플레이어로 실어 UI가 전환되게 한다.
                enemy = g.PickCharacter("타이탄들의 충돌 — 공격할 적 (동률, 첫 번째 플레이어 선택)", tiedEnemies, true, firstIdx);
            if (enemy == null) enemy = tiedEnemies[0];
            //  ② 공격 대상은 '공격력이 가장 높은 히어로 또는 동료' — 동료도 포함한다.
            var candidates = new List<KeyValuePair<PlayerState, Card>>();
            int bestAtk = -1;
            foreach (PlayerState p in g.PlayersInPlayerOrder())
            {
                if (p.Defeated || p.Identity == null) continue;
                // 구간11 재검수 C — 대상 후보도 공개한 플레이어와 같은 시간대만.
                if (!g.KangSameZone(p, g.Active)) continue;
                using (g.As(p))
                {
                    if (g.Form == Form.Hero)
                    {
                        if (g.HeroAtk > bestAtk) { bestAtk = g.HeroAtk; candidates.Clear(); }
                        if (g.HeroAtk == bestAtk) candidates.Add(new KeyValuePair<PlayerState, Card>(p, g.Identity));
                    }
                    foreach (Card al in g.Play.Where(x => x.Def != null && x.Def.Kind == CardType.Ally))
                    {
                        int v = g.AllyAtk(al);
                        if (v > bestAtk) { bestAtk = v; candidates.Clear(); }
                        if (v == bestAtk) candidates.Add(new KeyValuePair<PlayerState, Card>(p, al));
                    }
                }
            }
            Card bestChar = null;
            PlayerState bestPlayer = null;
            if (candidates.Count == 1) { bestPlayer = candidates[0].Key; bestChar = candidates[0].Value; }
            else if (candidates.Count > 1)
            {
                using (g.As(g.Players[firstIdx]))
                    // 구간11 재검수 C — 프롬프트 PlayerIndex를 첫 번째 플레이어로 실어 UI가 전환되게 한다.
                    bestChar = g.PickCharacter("타이탄들의 충돌 — 공격 대상 (동률, 첫 번째 플레이어 선택)",
                        candidates.Select(kv => kv.Value).ToList(), true, firstIdx);
                if (bestChar == null) bestChar = candidates[0].Value;
                bestPlayer = candidates.First(kv => kv.Value == bestChar).Key;
            }
            int atk = EnemyAtkFor(g, enemy);
            if (bestChar == null || bestPlayer == null)
            {
                // 공격력 있는 히어로·동료가 없다 — 공격이 이루어지지 않으면 원문대로 쇄도한다.
                g.Say("타이탄들의 충돌: 공격력 있는 히어로·동료가 없어 공격이 이루어지지 않습니다. (쇄도)");
                g.Surge(c.Name);
                return;
            }
            if (bestChar.Def != null && bestChar.Def.Kind == CardType.Ally)
            {
                // 기절한 적은 공격하지 못하고, 공격이 없으면 쇄도한다.
                // 소진한 하수인은 카드 효과 공격을 한다(2026-12-24 결정).
                if (enemy.Stunned)
                {
                    enemy.Status &= ~Status.Stunned;
                    g.Say($"타이탄들의 충돌: {Josa.Iga(enemy.Name)} 기절 상태라 공격하지 못합니다. (기절 제거, 쇄도)");
                    g.Surge(c.Name);
                    return;
                }
                // v3.15.22 — 동료가 대상이어도 근사가 아니라 정식 적 공격 경로로 해결한다
                // (2026-12-12 사용자 결정): 방어 선언(히어로·다른 동료·교차 방어), 방어
                // 이벤트, 압살 초과 피해 이전, 보복까지 AttackPlayer가 처리한다.
                // 부스트 카드는 주지 않는다. 대상 플레이어는 동료의 조종자다.
                g.Say($"타이탄들의 충돌: {Josa.Iga(enemy.Name)} {Josa.Eul(bestChar.Name)} 공격합니다. (공격력 {atk})");
                // 구간11: 동료 대상도 부스트·공격 난입 정식 경로
                // 구간11 판단3 — 거미줄 포획 등으로 공격이 취소·대체되면 "공격이 이루어지지
                // 않았다"라 쇄도한다(기존 결정: 대혼란의 지배자들·광기의 천재와 같은 판정).
                bool allyAttackMade;
                using (g.As(bestPlayer))
                {
                    // 구간11 재검수 A — 비활성 빌런도 빌런 공격 경로로 공격한다.
                    allyAttackMade = Wave1BEnemyAttack.Attack(g, enemy, "타이탄들의 충돌", bestChar, forceAttack: true);
                }
                if (!allyAttackMade && !g.GameEnded) g.Surge(c.Name);
                g.Ui.Refresh();
                return;
            }
            g.Say($"타이탄들의 충돌: {Josa.Iga(enemy.Name)} {bestPlayer.Label}의 히어로를 공격합니다. (공격력 {atk})");
            // 전수 재검사 — 빌런은 부스트까지, 하수인은 강제 효과까지 정식 경로.
            //   기절로 공격이 이루어지지 않으면 쇄도한다.
            // 구간11 판단3 — 기절·소진뿐 아니라 거미줄 포획 등 취소·대체로
            // 실제 공격이 없었으면 쇄도한다(기존 결정과 같은 Last*AttackMade 판정).
            // 모킹버드(04004)는 피해 방지일 뿐 공격은 이루어진 것이라 쇄도하지 않는다
            // (2026-12-24 정정 — 옛 모델에서는 취소로 보아 쇄도했다).
            bool heroAttackMade;
            using (g.As(bestPlayer))
            {
                // 구간11 재검수 A — 비활성 빌런도 빌런 공격 경로로 공격한다.
                heroAttackMade = Wave1BEnemyAttack.Attack(g, enemy, "타이탄들의 충돌");
            }
            if (!heroAttackMade && !g.GameEnded) g.Surge(c.Name);
            return;
        }

        /// <summary>적의 지금 공격력(보정 포함).</summary>
        private static int EnemyAtkFor(Game g, Card e)
        {
            if (e == null || e.Def == null) return 0;
            if (e == g.Villain) return g.VillainAtk;
            // 구간11 재검수 A — 비활성 빌런은 하수인 공격력이 아니라 빌런 공격력으로 비교한다.
            if (e.Def.Kind == CardType.Villain && g.CrewVillains.Contains(e))
                return g.IsSinisterSix ? g.VillainAtkOfSm(e) : g.CrewAtk(e) + e.TempAtk;
            return g.MinionAtk(e);
        }
    }
}
