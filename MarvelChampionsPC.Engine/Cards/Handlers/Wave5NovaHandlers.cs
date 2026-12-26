using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine.Cards;

namespace MarvelChampionsPC.Engine.Cards.Handlers
{
    // ══════════════════════════════════════════════════════════════════════
    // v3.4 (Wave 5 3/3) — 노바 영웅 팩(nova) + 팩 동봉 성향/공용 카드
    //   카드 밖 규칙(슈퍼노바 헬멧 준비·월드마인드)은 Wave5Final.cs
    // ══════════════════════════════════════════════════════════════════════

    /// <summary>광속 비행(28004) — 히어로 행동 (저지): 위협 3 제거.</summary>
    [CardHandler("28004", Trigger = CardTrigger.Event, Pack = "nova")]
    public sealed class LightspeedFlightHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            Card scheme = rt.PickSchemeForThreatRemoval(3);
            if (scheme == null) return;
            rt.Say($"광속 비행: {scheme.Name}에서 위협 3 제거");
            rt.RemoveThreat(scheme, 3, "광속 비행", true);
        }
    }

    /// <summary>막 쏘기(28005) — 히어로 행동 (공격): 적 하나에게 피해 4.</summary>
    [CardHandler("28005", Trigger = CardTrigger.Event, Pack = "nova")]
    public sealed class PotShotHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            Card target = rt.PickEnemy("막 쏘기 — 피해 4", true, true, false);
            if (target == null) { rt.Say("막 쏘기: 대상이 없습니다."); return; }
            rt.Say($"막 쏘기: {target.Name}에게 피해 4점");
            rt.Animate(AnimKind.HeroStrike, target.Uid, "4");
            rt.Pause(200);
            rt.StrikeAndRetaliate(rt.Identity, target, 4, "막 쏘기", true);
        }
    }

    /// <summary>노바 포스 해방(28006) — 이번 라운드, 격파·마지막 위협 제거 때마다 준비 + 1장.</summary>
    [CardHandler("28006", Trigger = CardTrigger.Event, Pack = "nova")]
    public sealed class UnleashNovaForceHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            Game g = rt.Game;
            // v3.15.16 — 라운드 1회 한도는 공용 게이트(CardSystem.DispatchCore)가 개시 시점에 차감한다.
            //   여기서는 효과 지속 표시(NovaForceThisRound)만 켠다 — 격파·마지막 위협 제거 시 반응이 이 값을 본다.
            g.Active.NovaForceThisRound = true;
            rt.Say("노바 포스 해방: 이번 라운드가 끝날 때까지, 노바가 적을 격파하거나 음모에서 마지막 위협을 제거할 때마다 노바를 준비시키고 카드 1장을 뽑습니다.");
            rt.Animate(AnimKind.Banner, null, "노바 포스!");
            rt.Refresh();
        }
    }

    /// <summary>제시 알렉산더(28008) — 일상 행동: 소진 → 버린 더미의 월드마인드 연결을 덱에 섞고 1장.</summary>
    [CardHandler("28008", Trigger = CardTrigger.Activate, Pack = "nova")]
    public sealed class JesseAlexanderHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card)
        {
            Game g = rt.Game;
            if (rt.Form != Form.AlterEgo) { rt.Say("제시 알렉산더: 일상 형태에서만 사용할 수 있습니다."); rt.Sound(SoundKind.Deny); return; }
            if (card.Exhausted) { rt.Say("제시 알렉산더: 이미 소진되었습니다."); rt.Sound(SoundKind.Deny); return; }
            card.Exhausted = true;
            Card conn = rt.Discard.FirstOrDefault(c => c.Def.Code == "28007");
            if (conn != null)
            {
                rt.Discard.Remove(conn);
                g.ResetCard(conn);
                conn.Zone = Zone.Deck;
                g.Deck.Add(conn);
                g.Shuffle(g.Deck);
                rt.Say("제시 알렉산더: 월드마인드와의 연결 1장을 덱에 섞어 넣습니다.");
            }
            else rt.Say("제시 알렉산더: 버린 카드 더미에 월드마인드와의 연결이 없습니다.");
            rt.Draw(1);
            rt.Refresh();
        }
    }

    /// <summary>세상의 무게(28021) — 일상 행동: 샘 알렉산더를 소진 → 게임에서 제거.</summary>
    [CardHandler("28021", Trigger = CardTrigger.Activate, Pack = "nova")]
    public sealed class WeightOfTheWorldHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card)
        {
            if (rt.Form != Form.AlterEgo) { rt.Say("세상의 무게: 일상 형태에서만 해제할 수 있습니다."); rt.Sound(SoundKind.Deny); return; }
            if (rt.Identity.Exhausted) { rt.Say("세상의 무게: 샘 알렉산더가 이미 소진되었습니다."); rt.Sound(SoundKind.Deny); return; }
            rt.Identity.Exhausted = true;
            rt.Game.Play.Remove(card);
            rt.Game.ResetCard(card);
            card.Zone = Zone.Removed;
            rt.Say("세상의 무게: 샘 알렉산더를 소진해 이 의무를 게임에서 제거합니다.");
            rt.Refresh();
        }
    }

    /// <summary>
    /// "전쟁을 불러라!"(28022) — 공개될 때: 각 플레이어는 조종 카드 중 인쇄 [wild] 자원이
    /// 있는 카드 1장을 버린다. 이렇게 버려진 카드 1장마다 이 음모에 위협 1.
    /// 구간28 확정3 — 본문·핸들러가 통째로 없었다.
    /// </summary>
    [CardHandler("28022", Trigger = CardTrigger.SideSchemeEnter, Pack = "nova")]
    public sealed class CallTheWarHandler : ISideSchemeEnterHandler
    {
        public void OnSideSchemeEnter(CardRuntime rt, Card scheme)
        {
            if (!rt.IsRevealed) return;   // When Revealed 전용
            Game g = rt.Game;
            if (g.IsTextBlanked(scheme)) return;
            int discarded = 0;
            foreach (PlayerState p in g.PlayersInPlayerOrder())
            {
                if (p.Defeated || g.GameEnded) continue;
                using (g.As(p))
                {
                    // 조종 카드 = 플레이 영역 카드 + 아이덴티티·동료 등에 장착된 카드.
                    var cand = new List<Card>();
                    foreach (Card c in g.Play)
                    {
                        if (c.Def.Res.Contains("wild") && !c.Def.Permanent) cand.Add(c);
                        foreach (Card a in c.Attachments)
                            if (a.Def.Res.Contains("wild") && !a.Def.Permanent) cand.Add(a);
                    }
                    if (g.Identity != null)
                        foreach (Card a in g.Identity.Attachments)
                            if (a.Def.Res.Contains("wild") && !a.Def.Permanent) cand.Add(a);
                    if (cand.Count == 0)
                    {
                        rt.Say($"\"전쟁을 불러라!\": {Josa.Eun(p.Label)} 버릴 인쇄 [wild] 자원 카드가 없습니다.");
                        continue;
                    }
                    Card pick = cand[0];
                    if (cand.Count > 1)
                    {
                        var prompt = new ChoicePrompt
                        {
                            Title = "\"전쟁을 불러라!\"",
                            Message = "조종 카드 중 인쇄 [wild] 자원이 있는 카드 1장을 버립니다.",
                            PreviewCode = "28022",
                            Cancelable = false
                        };
                        foreach (Card c in cand) prompt.Add(Josa.Eul(c.Name) + " 버린다", c);
                        int i = rt.Choose(prompt);
                        if (i >= 0 && i < prompt.Options.Count) pick = (Card)prompt.Options[i].Tag;
                    }
                    rt.Say($"\"전쟁을 불러라!\": {Josa.Iga(p.Label)} {Josa.Eul(pick.Name)} 버립니다.");
                    g.DiscardFromPlay(pick, "\"전쟁을 불러라!\"");
                    // 핀포인트 등으로 버림이 대체되면 "discarded this way"에 세지 않는다.
                    if (p.Discard.Contains(pick)) discarded++;
                }
            }
            if (discarded > 0 && !g.GameEnded)
            {
                rt.Say($"\"전쟁을 불러라!\": 버려진 카드 {discarded}장만큼 이 음모에 위협 {discarded}");
                g.PlaceThreat(scheme, discarded, "\"전쟁을 불러라!\"");
            }
            rt.Refresh();
        }
    }

    /// <summary>전쟁을 배달하다(28024) — 공개: [wild] 소비, 아니면 빌런과 워브링어가 각각 공격.</summary>
    [CardHandler("28024", Trigger = CardTrigger.Treachery, Pack = "nova")]
    public sealed class WarDeliveryHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery)
        {
            Game g = rt.Game;
            var wild = g.BuildPaymentOptions(null).Where(o => o.Type == "wild" && o.Value > 0).ToList();
            if (wild.Count > 0)
            {
                var p = new ChoicePrompt { Title = "전쟁을 배달하다", PreviewCode = "28024", CancelLabel = "소비하지 않는다" };
                p.Add("[wild] 자원 1개를 소비한다");
                if (rt.Choose(p) == 0)
                {
                    var req = new PaymentRequest { Title = "전쟁을 배달하다", Message = "[wild] 자원 1개를 소비합니다.", Cost = 1 };
                    req.Options.AddRange(wild);
                    PaymentResult pay = g.Ui.Pay(req);
                    if (pay != null && !pay.Cancelled && pay.HasType("wild"))
                    {
                        g.ApplyPayment(pay, 1);
                        rt.Say("전쟁을 배달하다: [wild] 자원을 소비해 공격을 막았습니다.");
                        return;
                    }
                }
            }
            rt.Say("전쟁을 배달하다: 빌런과 워브링어가 각각 공격합니다. (일상 형태여도 공격)");
            if (g.Villain != null) g.VillainAttacks("전쟁을 배달하다");
            Card wb = g.Minions.FirstOrDefault(m => m.Def.Code == "28023");
            // 웨이브5 재검사 — 카드 효과 공격이라 소진 여부와 무관하고(activation: false),
            //   일상 형태여도 암약이 아니라 공격한다(forceAttack).
            if (wb != null && g.Minions.Contains(wb) && !g.GameEnded) g.MinionAttack(wb, false, false, 0, true);
            rt.Refresh();
        }
    }

    /// <summary>전쟁을 배달하다(28024) ★부스트 — 손패의 인쇄 [wild] 자원 카드 1장마다 메인 음모에 위협 1.</summary>
    [CardHandler("28024", Trigger = CardTrigger.Boost, Pack = "nova")]
    public sealed class WarDeliveryBoostHandler : IBoostHandler
    {
        public void ResolveBoost(CardRuntime rt, Card boost, bool attackDealtDamage)
        {
            Game g = rt.Game;
            int n = g.W5FHandWildCount();
            if (n <= 0) { rt.Say("전쟁을 배달하다(부스트): 손패에 인쇄 [wild] 자원 카드가 없습니다."); return; }
            rt.Say($"전쟁을 배달하다(부스트): 손패의 인쇄 [wild] 자원 카드 {n}장 — 메인 음모에 위협 {n}");
            g.PlaceThreat(g.MainScheme, n, "전쟁을 배달하다 (부스트)");
        }
    }

    /// <summary>"전쟁이 부른다"(28025) — 쇄도. 공개: 인쇄 [wild] 총수만큼 조우 덱 위를 버린다.</summary>
    [CardHandler("28025", Trigger = CardTrigger.Treachery, Pack = "nova")]
    public sealed class TheWarsBeenBroughtHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery)
        {
            Game g = rt.Game;
            int x = g.W5FWildResourceTotal();
            rt.Say($"\"전쟁이 부른다\": 기본 [wild] 자원 총수 {x}만큼 조우 덱 맨 위를 버립니다.");
            // 웨이브5 재검사 — 조우 덱이 바닥나면 버린 더미를 다시 섞어(가속 토큰 포함,
            //   TopEncounter가 처리) X장까지 계속 버린다.
            for (int i = 0; i < x; i++)
            {
                Card top = g.TopEncounter();
                if (top == null) break;
                rt.Say($"  → {top.Name} 버림");
                g.ToEncounterDiscard(top);
            }
            // v3.13 — 인쇄 쇄도(c.Def.Surge)는 조우 공개 때 한 번만 처리한다(중복 호출 제거).
            rt.Refresh();
        }
    }

    // ─────────────────────────────────────────────── 팩 동봉 성향/공용

    /// <summary>더 로커스트(28010) — 등장: 버린 더미의 공격 성향 이벤트 1장을 손에.</summary>
    [CardHandler("28010", Trigger = CardTrigger.AllyEnter, Pack = "nova")]
    public sealed class LocustEnterHandler : IAllyEnterHandler
    {
        public void OnEnterPlay(CardRuntime rt, Card ally)
        {
            // v3.15.17 — 공개 과정 반응 연기(G, RRG v1.8 p.38): 이 반응이 공개 과정 중에
            //   격발되면 공개 1~4단계가 끝날 때까지 대기한다. 공개 밖이면 바로 해결한다.
            Game g = rt.Game;
            if (g.TryDeferRevealResponse("더 로커스트", "동료가 들어온 뒤", () => { ResolveEnter(rt, ally); return true; })) return;
            ResolveEnter(rt, ally);
        }

        private void ResolveEnter(CardRuntime rt, Card ally)
        {
            // 웨이브5 검수 — <b>Hero Response</b>라 일상 형태에서 들어오면 격발하지 않고,
            // 본문이 무효인 상태로 들어와도 반응이 없다.
            if (rt.Form != Form.Hero || rt.Game.IsTextBlanked(ally)) return;
            var events = rt.Discard.Where(c => c.Def.Kind == CardType.Event && c.Def.Faction == Faction.Aggression).ToList();
            if (events.Count == 0) { rt.Say("더 로커스트: 버린 카드 더미에 공격 성향 이벤트가 없습니다."); return; }
            var p = new ChoicePrompt { Title = "더 로커스트", PreviewCode = "28010", CancelLabel = "넘어간다" };
            foreach (Card ev in events) p.Add(ev.Name, ev);
            int i = rt.Choose(p);
            if (i < 0 || i >= p.Options.Count) return;
            Card pick = (Card)p.Options[i].Tag;
            rt.Discard.Remove(pick);
            rt.Game.ResetCard(pick);
            pick.Zone = Zone.Hand;
            rt.EnterHand(pick);
            rt.Say($"더 로커스트: {Josa.QEul(pick.Name)} 손에 넣습니다.");
            rt.Refresh();
        }
    }

    /// <summary>적을 추적하다(28011) — 반응 (저지): 음모 하나에서 위협 2 제거.</summary>
    [CardHandler("28011", Trigger = CardTrigger.Event, Pack = "nova")]
    public sealed class ChaseThemDownHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            Card scheme = rt.PickSchemeForThreatRemoval(2);
            if (scheme == null) return;
            rt.Say($"적을 추적하다: {scheme.Name}에서 위협 2 제거");
            rt.RemoveThreat(scheme, 2, "적을 추적하다", true);
        }
    }

    /// <summary>되치기(28012) — 반응 (공격): 적 하나에게 피해 4.</summary>
    [CardHandler("28012", Trigger = CardTrigger.Event, Pack = "nova")]
    public sealed class PitchbackHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            // 웨이브5 검수 — (공격)이라 경호를 적용받는다(전에는 경호를 무시했다).
            Card target = rt.PickEnemy("되치기 — 피해 4", true, true, false);
            if (target == null) { rt.Say("되치기: 대상이 없습니다."); return; }
            rt.Say($"되치기: {target.Name}에게 피해 4점");
            rt.Animate(AnimKind.HeroStrike, target.Uid, "4");
            rt.Pause(200);
            rt.StrikeAndRetaliate(rt.Identity, target, 4, "되치기", true);
        }
    }

    /// <summary>무관용(28013) — 공격: 피해 4, 초과 피해 1점마다 덱 위를 버려 공격 성향 카드를 손에.</summary>
    [CardHandler("28013", Trigger = CardTrigger.Event, Pack = "nova")]
    public sealed class NoQuarterHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            Game g = rt.Game;
            Card target = rt.PickEnemy("무관용 — 피해 4", true, true, false);
            if (target == null) { rt.Say("무관용: 대상이 없습니다."); return; }
            int room = Math.Max(0, target.MaxHp - target.Damage);
            // 웨이브5 검수 — 연마된 기술(28017)·커져라! 같은 이벤트 피해 보정까지 포함한
            // 실제 공격 피해로 초과분을 센다(전에는 4 고정이라 보정분이 빠졌다).
            int amount = 4 + Math.Max(0, rt.EventDamageBonus) + Math.Max(0, rt.AttackEnergyBonusPending);   // 구간53 — 공격 에너지 총 +1 포함(실제 가산은 DealDamage가 한 번만)
            int stageBefore = g.VillainStage;
            bool wasMinion = target.Def.Kind == CardType.Minion;
            rt.Say($"무관용: {target.Name}에게 피해 {amount}점");
            rt.Animate(AnimKind.HeroStrike, target.Uid, amount.ToString());
            rt.Pause(200);
            // 웨이브5 검수 — (공격)이라 보복·격파 반응(적을 추적하다 등)이 붙는 공용 공격 경로를 탄다
            // (전에는 DealDamage 직행이라 보복이 없었다).
            // 보정은 DealDamage 안에서 더해지므로 기본 피해 4를 넘긴다(amount는 초과 계산용 총량).
            int dealt = g.StrikeAndRetaliate(rt.Identity, target, 4, "무관용", true);
            bool defeated = (wasMinion && !g.Minions.Contains(target)) ||
                            (target == g.Villain && g.VillainStage != stageBefore);
            // 강인함·방지 등으로 실제 피해가 남은 체력에 못 미치면 초과 피해도 없다.
            int over = defeated && dealt >= room ? Math.Max(0, amount - room) : 0;
            if (over <= 0 || rt.GameEnded) return;
            // 웨이브5 검수 — 덱이 비면 버린 더미 재섞기+뒷면 조우 카드까지 공용 경로로 처리한다.
            var discarded = g.DiscardTopCards(over, "무관용");
            foreach (Card c in discarded)
            {
                // 원문은 "each Aggression (red) card" — 이벤트만이 아니라 공격 성향 카드 전부다
                // (전에는 이벤트만 손에 넣었다). 재섞기로 버린 더미를 떠난 카드는 제외한다.
                if (c.Def.Faction != Faction.Aggression || !g.Discard.Contains(c)) continue;
                g.Discard.Remove(c);
                g.ResetCard(c);
                c.Zone = Zone.Hand;
                g.EnterHand(g.Active, c);
                rt.Say($"무관용: {Josa.QEul(c.Name)} 손에 넣습니다.");
            }
            rt.Refresh();
        }
    }

    /// <summary>하나씩(28014) — 공격: 피해 2, 격파했다면 적 하나에게 피해 2.</summary>
    [CardHandler("28014", Trigger = CardTrigger.Event, Pack = "nova")]
    public sealed class OneByOneHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            Game g = rt.Game;
            Card target = rt.PickEnemy("하나씩 — 피해 2", true, true, false);
            if (target == null) { rt.Say("하나씩: 대상이 없습니다."); return; }
            bool wasMinion = target.Def.Kind == CardType.Minion;
            int stageBefore = g.VillainStage;
            rt.Say($"하나씩: {target.Name}에게 피해 2점");
            rt.Animate(AnimKind.HeroStrike, target.Uid, "2");
            rt.Pause(160);
            rt.StrikeAndRetaliate(rt.Identity, target, 2, "하나씩", true);
            // 웨이브5 검수 — 빌런 단계를 격파한 경우도 "그 적을 격파"로 센다(적을 추적하다와 같은 판정).
            // 웨이브5 확인 필요 2 — 28013·28014 모두 단계 격파를 격파로 세는 현행 유지 확정.
            bool defeated = (wasMinion && !g.Minions.Contains(target)) ||
                            (target == g.Villain && g.VillainStage != stageBefore);
            if (!defeated || rt.GameEnded) return;
            Card second = rt.PickEnemy("하나씩 — 피해 2 (추가)", true, true, false);
            if (second == null) return;
            rt.Say($"하나씩: {second.Name}에게 피해 2점");
            // 웨이브5 검수 — 두 번째 피해도 같은 (공격)이라 보복·격파 반응이 붙는다.
            rt.StrikeAndRetaliate(rt.Identity, second, 2, "하나씩", true);
        }
    }

    /// <summary>
    /// 유연한 움직임(28016) — <b>히어로 반응</b>: [[공격]] 이벤트를 사용한 뒤 소진 → 이번 단계 공격 +1.
    /// 웨이브5 검수 — 반응 창은 Wave5Final.W5FAfterEventPlayed 가 연다. 클릭 발동으로
    /// 아무 때나(일상 형태·공격 이벤트 없이) +1을 얻던 경로는 막는다.
    /// </summary>
    [CardHandler("28016", Trigger = CardTrigger.Activate, Pack = "nova")]
    public sealed class FluidMotionHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card)
        {
            rt.Sound(SoundKind.Deny);
        }
    }

    /// <summary>문걸(28018) — 손에서 플레이한 뒤, [mental]로 지불한 자원 1개마다 카드 1장.</summary>
    [CardHandler("28018", Trigger = CardTrigger.AllyEnter, Pack = "nova")]
    public sealed class MoonGirlEnterHandler : IAllyEnterHandler
    {
        public void OnEnterPlay(CardRuntime rt, Card ally)
        {
            Game g = rt.Game;
            // 웨이브5 검수 — "After you play Moon Girl from your hand": 놓기(put into play)로는
            // 발동하지 않는다(전에는 그때의 결제 기록을 잘못 읽을 수 있었다). 에로스(22011)와 같은 판정.
            if (!g.AllyEnteringFromHand || g.IsTextBlanked(ally)) return;
            PaymentResult pay = g.PlayingPayment;
            if (pay == null) return;
            // 웨이브5 검수 — 손패 카드의 인쇄 [mental]만이 아니라 대납·자원 생성기로 낸
            // [mental]과 [wild](정신으로 쓴 만능)까지 센다(에로스 22011 전례).
            // 웨이브5 확인 필요 3 — [wild]를 [mental]로 세는 현행 유지 확정.
            int n = 0;
            foreach (ResourceOption o in pay.Used)
                if (o.Type == "mental" || o.Type == "wild") n += o.Value;
            if (n <= 0) return;
            // 공개 과정 중이면 반응을 연기한다(더 로커스트·에로스와 같은 처리).
            if (g.TryDeferRevealResponse("문걸", "동료가 들어온 뒤", () => { Draw(rt, n); return true; })) return;
            Draw(rt, n);
        }

        private void Draw(CardRuntime rt, int n)
        {
            rt.Say($"문걸: [mental] 자원 {n}개로 지불해 카드 {n}장을 뽑습니다.");
            rt.Draw(n);
        }
    }

    /// <summary>챔피언 이동 벙커(28020) — 히어로 행동: 소진 → [[챔피언]] 아이덴티티 하나가 2장 뽑고 2장 버릴 수 있다.</summary>
    [CardHandler("28020", Trigger = CardTrigger.Activate, Pack = "nova")]
    public sealed class ChampionsMobileBunkerHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card)
        {
            Game g = rt.Game;
            if (rt.Form != Form.Hero) { rt.Say("챔피언 이동 벙커: 히어로 형태에서만 사용할 수 있습니다."); rt.Sound(SoundKind.Deny); return; }
            if (card.Exhausted) { rt.Say("챔피언 이동 벙커: 이미 소진되었습니다."); rt.Sound(SoundKind.Deny); return; }
            if (g.IsTextBlanked(card)) { rt.Say("챔피언 이동 벙커: 본문이 무효라 사용할 수 없습니다."); rt.Sound(SoundKind.Deny); return; }
            // 웨이브5 검수 — 대상은 [[챔피언]] 아이덴티티로 한정한다. 전에는 1인에서
            // 챔피언이 아니어도(예: 일상 형태) 활성 플레이어가 그대로 뽑았고, 2인에서
            // 선택을 취소해도 활성 플레이어가 뽑았다. 대상 확정 전에 소진하지 않는다.
            var champs = g.Players.Where(p => !p.Defeated && p.Identity != null &&
                g.HasTrait(p.Identity, "Champion")).ToList();
            if (champs.Count == 0)
            {
                rt.Say("챔피언 이동 벙커: [[챔피언]] 특성을 가진 아이덴티티가 없어 사용할 수 없습니다.");
                rt.Sound(SoundKind.Deny);
                return;
            }
            PlayerState target = champs[0];
            if (champs.Count > 1)
            {
                var p = new ChoicePrompt { Title = "챔피언 이동 벙커", Message = "[[챔피언]] 아이덴티티 하나를 정합니다.", CancelLabel = "취소" };
                foreach (PlayerState q in champs) p.Add(q.Label + " " + q.IdentityName, q);
                int i = rt.Choose(p);
                if (i < 0 || i >= p.Options.Count) return;   // 취소 — 소진하지 않는다
                target = (PlayerState)p.Options[i].Tag;
            }
            card.Exhausted = true;
            using (g.As(target))
            {
                // 원문 "may draw 2 cards, then discard 2 cards" — 뽑기+버리기를 한 묶음으로
                // 선택한다. 뽑기로 했으면 버릴 수 있는 만큼 2장을 버려야 한다.
                // 웨이브5 확인 필요 1 — 원문 기준 한 묶음 선택 현행 유지 확정.
                var ask = new ChoicePrompt
                {
                    Title = "챔피언 이동 벙커",
                    Message = $"{Josa.Iga(target.Label)} 카드 2장을 뽑고 손에서 카드 2장을 버릴까요?",
                    PreviewCode = "28020",
                    CancelLabel = "뽑지 않는다",
                    PlayerIndex = target.Index
                };
                ask.Add("2장 뽑고 2장 버린다");
                if (rt.Choose(ask) != 0)
                {
                    rt.Say($"챔피언 이동 벙커: {Josa.Iga(target.Label)} 뽑지 않기로 했습니다.");
                    rt.Refresh();
                    return;
                }
                rt.Say($"챔피언 이동 벙커: {Josa.Iga(target.Label)} 카드 2장을 뽑습니다.");
                g.DrawFor(target, 2);
                for (int k = 0; k < 2 && g.Hand.Count > 0 && !rt.GameEnded; k++)
                {
                    var p2 = new ChoicePrompt
                    {
                        Title = "챔피언 이동 벙커 — 버릴 카드",
                        Message = $"손에서 버릴 카드를 고르세요. (남은 버림 {2 - k}장)",
                        PreviewCode = "28020",
                        Cancelable = false,
                        PlayerIndex = target.Index
                    };
                    foreach (Card c in g.Hand) p2.Add(c.Name, c);
                    int pick = rt.Choose(p2);
                    if (pick < 0 || pick >= p2.Options.Count) break;
                    Card drop = (Card)p2.Options[pick].Tag;
                    if (g.Hand.Contains(drop)) g.DiscardFromHand(drop, "챔피언 이동 벙커");
                }
            }
            rt.Refresh();
        }
    }

    /// <summary>요 앤 롤(28026) — 반응 (저지): 음모 하나에서 위협 3 제거.</summary>
    [CardHandler("28026", Trigger = CardTrigger.Event, Pack = "nova")]
    public sealed class YawAndRollHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            Card scheme = rt.PickSchemeForThreatRemoval(3);
            if (scheme == null) return;
            rt.Say($"요 앤 롤: {scheme.Name}에서 위협 3 제거");
            rt.RemoveThreat(scheme, 3, "요 앤 롤", true);
        }
    }
}
