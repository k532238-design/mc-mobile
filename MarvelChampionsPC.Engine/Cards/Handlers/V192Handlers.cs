using System;
using System.Collections.Generic;
using System.Linq;

namespace MarvelChampionsPC.Engine.Cards.Handlers
{

    /// <summary>
    /// v1.9.2 팩(앤트맨 · 와스프 · 퀵실버 · 스칼렛 위치) 플레이어 카드 핸들러 — `V192Cards.cs` 의 옛 switch 를 옮긴 것이다.
    ///  · `ResolveV192Event`     → 이벤트(Trigger = Event)
    ///  · `ActivateV192`         → 발동(Trigger = Activate)
    ///  · `V192OnAllyEnter`      → 동료 등장(Trigger = AllyEnter)
    ///
    /// 본문은 **글자 그대로** 옮겼다(로그 문구·호출 순서·연출 불변). 팩은 `v192` 로 격리한다.
    /// 카드 골든 765/765 · 영웅 골든 1,236/1,236 으로 확인한다.
    /// </summary>
    public static class V192Handlers
    {
    }

    [CardHandler("12003", Trigger = CardTrigger.Event, Pack = "v192")]
    // 12003 거인의 발구르기 — 각 하수인 피해 1 + 적 하나 피해 8
    public sealed class V192Event_12003 : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            Game g = rt.Game;
            foreach (Card m in g.Minions.ToList())
            {
                if (g.GameEnded) break;
                g.Say($"거인의 발구르기: {m.Name}에게 피해 1");
                g.DealDamage(m, 1, false, "거인의 발구르기", true);
                // 웨이브2 결정 30 — 각 하수인 피해 1도 공격 대상이라, 살아남은
                // 보복 하수인은 보복한다(원거리 공격이 아니므로 보복 적용).
                if (!g.GameEnded && g.Minions.Contains(m))
                {
                    int ret = g.RetaliateOf(m);
                    if (ret > 0)
                    {
                        g.Say($"보복 {ret}: {g.IdentityName}에게 피해 {ret}점");
                        g.DealDamage(g.Identity, ret, false, "보복");
                    }
                }
            }
            // 웨이브2 결정 30 — 피해 8 대상은 경호를 무시할 수 없고(PickEnemy 기본값),
            // StrikeAndRetaliate 경유라 보복도 받는다.
            Card target = g.PickEnemy("거인의 발구르기 — 공격 대상");
            if (target != null)
            {
                g.Ui.Animate(AnimKind.HeroStrike, target.Uid, "8");
                g.Ui.Pause(300);
                g.StrikeAndRetaliate(g.Identity, target, 8, "거인의 발구르기", true);
            }
            return;
        }
    }

    [CardHandler("12004", Trigger = CardTrigger.Event, Pack = "v192")]
    // 12004 집단 의식 — 위협 2 + 개미 군단 수만큼
    public sealed class V192Event_12004 : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            Game g = rt.Game;
            int army = g.Play.Count(c => c.Def.Code == "12007");
            int amount = 2 + army;
            Card sch = g.PickSchemeForThreatRemoval(amount);
            if (sch != null) g.RemoveThreat(sch, amount, "집단 의식" + (army > 0 ? $" (개미 군단 {army})" : ""), ThreatRemovalSource.HeroThwart);
            return;
        }
    }

    [CardHandler("12005", Trigger = CardTrigger.Event, Pack = "v192")]
    [CardHandler("12020", Trigger = CardTrigger.Event, Pack = "v192")]
    [CardHandler("13020", Trigger = CardTrigger.Event, Pack = "v192")]
    // 12005 크기 변경 — 다른 히어로 형태로 전환 + 1장
    public sealed class V192Event_12005 : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            Game g = rt.Game;
            if (g.IsThreeForm) g.ChangeHeroFormByEffect(!g.IsGiant);
            else g.Form = Form.Hero;
            g.Say($"{card.Def.Ko}: 다른 히어로 형태로 전환합니다. (턴당 1회 제한을 쓰지 않는다)");
            // 웨이브2 재검사 — 군집 전술(12020·13020)은 전환+준비만, 드로우는 크기 변경(12005)만.
            if (card.Def.Code == "12020" || card.Def.Code == "13020") { rt.TryReady(g.Identity, "준비"); g.Say("군집 전술: 히어로를 준비시킵니다."); }
            else g.DrawToHand(1);
            return;
        }
    }

    [CardHandler("12015", Trigger = CardTrigger.Event, Pack = "v192")]
    // 12015 지원 요청 — 어벤져 동료가 버려질 때까지
    public sealed class V192Event_12015 : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            Game g = rt.Game;
            int guard = 0;
            // 웨이브2 결정 31 — 덱이 소진되면 버린 더미를 섞어 계속 버린다.
            // 단, 어벤져 동료가 덱+버린 더미에 아예 없으면 무한히 돌지 않게 먼저 확인한다.
            bool anyAvengerAlly = g.Deck.Concat(g.Discard)
                .Any(c => c.Def.Kind == CardType.Ally && g.HasTrait(c, "Avenger"));
            while (anyAvengerAlly && guard++ < 200)
            {
                if (g.Deck.Count == 0 && !g.RefillPlayerDeckIfEmpty()) break;
                Card top = g.TopDiscardCandidate();   // 봇 검수(별건) — 공용 덱 위 버리기(거울의 미로·재순환·반응)
                if (top == null) break;
                g.Say($"지원 요청: '{top.Name}' 버림");
                if (top.Def.Kind == CardType.Ally && g.HasTrait(top, "Avenger"))
                {
                    g.Discard.Remove(top);
                    top.Zone = Zone.Hand;
                    g.Hand.Add(top);
                    g.Say($"지원 요청: {top.Name}을(를) 손으로 가져옵니다.");
                    return;
                }
            }
            return;
        }
    }

    [CardHandler("12019", Trigger = CardTrigger.Event, Pack = "v192")]
    // 12019 응급처치 — 캐릭터 피해 2 치료
    public sealed class V192Event_12019 : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            Game g = rt.Game;
            // 웨이브2 재검사(앤트맨) — 원문 "any character": 전 플레이어의 아이덴티티·동료가 대상이다(22023과 동일).
            var chars = new List<Card>();
            foreach (PlayerState p in g.Players)
            {
                if (p.Defeated || p.Identity == null) continue;
                chars.Add(p.Identity);
                chars.AddRange(p.Play.Where(c => c.Def != null && c.Def.Kind == CardType.Ally && c.Damage > 0));
            }
            chars = chars.Where(c => c.Damage > 0).ToList();
            if (chars.Count == 0) { g.Say("치료할 피해가 없습니다."); return; }
            Card t = g.PickCharacter("응급처치", chars);
            if (t != null) g.Heal(t, 2);
            return;
        }
    }

    [CardHandler("12030", Trigger = CardTrigger.Event, Pack = "v192")]
    // 12030 승리의 순간 — <b>히어로 반응</b>: 공격으로 적을 격파한 뒤 초과 피해만큼 치료.
    //  v3.15.10 — 전에는 이 카드를 내면 있지도 않은 피해 5를 주는(이름만 같은 다른 카드의) 효과였다.
    //  지금은 손에서 직접 낼 수 없고(PlayerActions.InterruptOnly), 격파 지점
    //  (PlayerActions.StrikeAndRetaliate → V192OfferVictoriousMoment)에서 반응으로만 쓴다.
    public sealed class V192Event_12030 : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            Game g = rt.Game;
            g.Say("승리의 순간은 공격으로 적을 격파한 직후의 반응으로만 사용합니다.");
            return;
        }
    }

    [CardHandler("12032", Trigger = CardTrigger.Event, Pack = "v192")]
    // 12032 용기 결집 — 빌런 단계 수(최대 3)만큼 강인함
    public sealed class V192Event_12032 : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            Game g = rt.Game;
            int x = Math.Min(3, Math.Max(1, g.VillainStage + 1));
            // 웨이브2 재검사(앤트맨) — 원문 "up to X friendly characters": 전 플레이어의 아군 캐릭터가
            // 대상이고, X명보다 적게 골라도 된다(선택 창 취소로 중단).
            var chars = new List<Card>();
            foreach (PlayerState p in g.Players)
            {
                if (p.Defeated || p.Identity == null) continue;
                chars.Add(p.Identity);
                chars.AddRange(p.Play.Where(c => c.Def != null && c.Def.Kind == CardType.Ally));
            }
            int guard = 0;
            var done = new List<Card>();
            while (done.Count < x && guard++ < 6)
            {
                var cands = chars.Where(c => !done.Contains(c)).ToList();
                if (cands.Count == 0) break;
                Card t = g.PickCharacter($"용기 결집 ({done.Count}/{x}) — 취소하면 여기서 중단", cands);
                if (t == null) break;
                g.AddStatus(t, Status.Tough, "강인함");
                done.Add(t);
            }
            return;
        }
    }

    [CardHandler("12033", Trigger = CardTrigger.Event, Pack = "v192")]
    // 12033 상황 파악 — 이번 페이즈 손패 +1
    public sealed class V192Event_12033 : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            Game g = rt.Game;
            g.V192HandBonus += 1;
            g.Say("상황 파악: 이번 페이즈 손패 크기 +1");
            return;
        }
    }

    [CardHandler("13003", Trigger = CardTrigger.Event, Pack = "v192")]
    // 13003 거인의 도움
    public sealed class V192Event_13003 : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            Game g = rt.Game;
            if (g.IsGiant) g.V192RemoveDivided(4, "거인의 도움", ThreatRemovalSource.HeroThwart);
            else
            {
                Card sch = g.PickSchemeForThreatRemoval(3);
                if (sch != null) g.RemoveThreat(sch, 3, "거인의 도움", ThreatRemovalSource.HeroThwart);
            }
            return;
        }
    }

    [CardHandler("13004", Trigger = CardTrigger.Event, Pack = "v192")]
    // 13004 정밀 타격
    public sealed class V192Event_13004 : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            Game g = rt.Game;
            bool tiny = g.IsTiny;
            Card target = g.PickEnemy("정밀 타격 — 공격 대상");
            if (target == null) return;
            int dmg = tiny ? 8 : 7;
            g.Ui.Animate(AnimKind.HeroStrike, target.Uid, dmg.ToString());
            g.Ui.Pause(260);
            int hpLeft = target.MaxHp - target.Damage;
            int dealt = g.StrikeAndRetaliate(g.Identity, target, dmg, "정밀 타격", false);
            if (tiny && !g.GameEnded && hpLeft < dealt && target != null && g.Villain != null && !g.GameEnded)
            {
                // 웨이브2 재검사 — 압살 초과분은 실제로 입힌 피해 기준(강인함 방지분 제외).
                int excess = dealt - Math.Max(0, hpLeft);
                if (excess > 0 && target.Def.Kind == CardType.Minion && !g.Minions.Contains(target))
                {
                    g.Say($"압살: 초과 피해 {excess}점이 {g.Villain.Def.Ko}에게");
                    g.DealDamage(g.Villain, excess, false, "정밀 타격 (압살)", true);
                }
            }
            return;
        }
    }

    [CardHandler("13006", Trigger = CardTrigger.Event, Pack = "v192")]
    // 13006 와스프의 침
    public sealed class V192Event_13006 : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            Game g = rt.Game;
            if (g.IsGiant) g.V192DealDivided(4, "와스프의 침");
            else
            {
                Card target = g.PickEnemy("와스프의 침 — 공격 대상");
                if (target != null)
                {
                    g.Ui.Animate(AnimKind.HeroStrike, target.Uid, "5");
                    g.Ui.Pause(260);
                    g.StrikeAndRetaliate(g.Identity, target, 5, "와스프의 침", false);
                }
            }
            return;
        }
    }

    [CardHandler("13013", Trigger = CardTrigger.Event, Pack = "v192")]
    // 13013 난전 속으로 — 하수인 피해 6, 초과만큼 메인 위협 제거
    public sealed class V192Event_13013 : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            Game g = rt.Game;
            Card target = g.PickEnemy("난전 속으로 — 하수인", false, true);
            if (target == null) return;
            int hpLeft = target.MaxHp - target.Damage;
            g.Ui.Animate(AnimKind.HeroStrike, target.Uid, "6");
            int dealt = g.StrikeAndRetaliate(g.Identity, target, 6, "난전 속으로", false);
            // 웨이브2 재검사 — 초과 피해는 실제로 입힌 피해 기준(강인함 방지 시 0).
            int excess = Math.Max(0, dealt - Math.Max(0, hpLeft));
            if (!g.GameEnded && excess > 0 && g.Threat > 0 && !g.CrisisInPlay)
            {
                g.Say($"난전 속으로: 초과 피해 {excess}점 → 메인 음모 위협 {excess} 제거");
                g.RemoveThreat(g.MainScheme, excess, "난전 속으로");
            }
            return;
        }
    }

    [CardHandler("13031", Trigger = CardTrigger.Event, Pack = "v192")]
    // 13031 방해 공작
    public sealed class V192Event_13031 : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            Game g = rt.Game;
            // 웨이브2 재검사 — 원문은 메인 음모에서만 위협 2 + 단계 수만큼 추가 제거.
            int x = Math.Min(3, Math.Max(1, g.VillainStage + 1));
            if (!g.GameEnded) g.RemoveThreat(g.MainScheme, 2, "방해 공작", ThreatRemovalSource.HeroThwart);
            if (!g.GameEnded) g.RemoveThreat(g.MainScheme, x, "방해 공작", ThreatRemovalSource.HeroThwart);
            return;
        }
    }

    [CardHandler("13032", Trigger = CardTrigger.Event, Pack = "v192")]
    // 13032 하나를 위해 모두가
    public sealed class V192Event_13032 : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            Game g = rt.Game;
            Card target = g.PickEnemy("하나를 위해 모두가 — 공격 대상");
            if (target == null) return;
            int dmg = 3;
            // 웨이브2 재검사 — 원문은 "당신이 조종하는 [[어벤져]] 캐릭터"라 히어로도 포함하고,
            // 누구를 소진할지 플레이어가 고른다.
            var avengers = new List<Card>();
            if (!g.Identity.Exhausted && g.HasTrait(g.Identity, "Avenger")) avengers.Add(g.Identity);
            avengers.AddRange(g.Play.Where(c => c.Def.Kind == CardType.Ally && !c.Exhausted && g.HasTrait(c, "Avenger")));
            int exhaustedCount = 0;
            while (avengers.Count > 0)
            {
                var p = new ChoicePrompt
                {
                    Title = "하나를 위해 모두가",
                    Message = "추가 피해를 위해 소진할 [[어벤져]] 캐릭터를 고르세요. (소진 1명당 피해 +1)",
                    Mode = ChoiceMode.Dialog,
                    CancelLabel = exhaustedCount == 0 ? "소진하지 않는다" : "그만 소진한다"
                };
                foreach (Card a in avengers) p.Add(a.Name + " 소진", a);
                int i = g.Choose(p);
                if (i < 0 || i >= avengers.Count) break;
                avengers[i].Exhausted = true;
                avengers.RemoveAt(i);
                exhaustedCount++;
            }
            dmg += exhaustedCount;
            if (exhaustedCount > 0) g.Say($"하나를 위해 모두가: 캐릭터 {exhaustedCount}명 소진 → 피해 +{exhaustedCount}");
            g.Ui.Animate(AnimKind.HeroStrike, target.Uid, dmg.ToString());
            g.StrikeAndRetaliate(g.Identity, target, dmg, "하나를 위해 모두가", false);
            return;
        }
    }

    [CardHandler("13033", Trigger = CardTrigger.Event, Pack = "v192")]
    // 13033 인내 — 형태를 바꾼 뒤 강인함
    public sealed class V192Event_13033 : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            Game g = rt.Game;
            g.AddStatus(g.Identity, Status.Tough, "강인함");
            g.Say("인내: 히어로에게 강인함");
            return;
        }
    }

    [CardHandler("13034", Trigger = CardTrigger.Event, Pack = "v192")]
    // 13034 체력 단련 — 기절/혼란 제거
    public sealed class V192Event_13034 : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            Game g = rt.Game;
            {
                if (!g.Identity.Stunned && !g.Identity.Confused) { g.Say("제거할 상태가 없습니다."); return; }
                var p = new ChoicePrompt
                {
                    Title = "체력 단련",
                    Message = "제거할 상태를 고르세요.",
                    Mode = ChoiceMode.Dialog,
                    CancelLabel = "취소"
                };
                if (g.Identity.Stunned) p.Add("기절 제거", "stun");
                if (g.Identity.Confused) p.Add("혼란 제거", "confuse");
                int i = g.Choose(p);
                if (i < 0) { g.AbortPlayIfCanceled(-1); return; }
                string pick = (string)p.Options[i].Tag;
                g.Identity.Status &= ~(pick == "stun" ? Status.Stunned : Status.Confused);
                g.Say($"체력 단련: {(pick == "stun" ? "기절" : "혼란")}을(를) 제거합니다.");
                return;
            }
        }
    }

    [CardHandler("14003", Trigger = CardTrigger.Event, Pack = "v192")]
    // 14003 항상 달려라 — 준비
    public sealed class V192Event_14003 : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            Game g = rt.Game;
            // 웨이브2 재검사 — 준비 불가 효과(14024 등)에 막히면 성공 로그를 남기지 않는다.
            //   마찰 저항(14009) 반응은 TryReady 훅에서 묻는다.
            if (rt.TryReady(g.Identity, "항상 달려라"))
                g.Say("항상 달려라: 퀵실버를 준비시킵니다.");
            return;
        }
    }

    [CardHandler("14004", Trigger = CardTrigger.Event, Pack = "v192")]
    // 14004 이중 시간 — 두 가지 선택
    public sealed class V192Event_14004 : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            Game g = rt.Game;
            for (int k = 0; k < 2 && !g.GameEnded; k++)
            {
                var p = new ChoicePrompt
                {
                    Title = "이중 시간",
                    Message = $"다음 중 하나를 합니다. ({k + 1}/2)",
                    Mode = ChoiceMode.Dialog,
                    Cancelable = false
                };
                p.Add("적 하나에게 피해 2");
                p.Add("음모 하나에서 위협 2 제거");
                int i = g.Choose(p);
                if (i == 0)
                {
                    Card t = g.PickEnemy("이중 시간 — 피해 2", true, true, true);
                    if (t != null) g.DealDamage(t, 2, false, "이중 시간");
                }
                else
                {
                    Card sch = g.PickSchemeForThreatRemoval(2);
                    if (sch != null) g.RemoveThreat(sch, 2, "이중 시간");
                }
            }
            return;
        }
    }

    [CardHandler("14005", Trigger = CardTrigger.Event, Pack = "v192")]
    // 14005 최고 속도 — 이번 라운드 +2/+2/+2
    public sealed class V192Event_14005 : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            Game g = rt.Game;
            g.V192RoundAtk += 2; g.V192RoundThw += 2; g.V192RoundDef += 2;
            g.Say("최고 속도: 이번 라운드 저지·공격·방어 +2");
            return;
        }
    }

    [CardHandler("14006", Trigger = CardTrigger.Event, Pack = "v192")]
    // 14006 속도 회오리 — 적 X명 기절
    public sealed class V192Event_14006 : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            Game g = rt.Game;
            int x = pay != null ? pay.Total : 0;
            if (x <= 0)
            {
                var p = new ChoicePrompt
                {
                    Title = "속도 회오리",
                    Message = "기절시킬 적 수만큼 자원을 소모합니다.",
                    Mode = ChoiceMode.Dialog,
                    CancelLabel = "취소"
                };
                // 웨이브2 재검사 — 원문은 비용 X("Stun X enemies. (X is the number of resources
                //   paid to play this card.)" — cards.json textEn 에는 괄호가 빠져 있고 cost 도 0이다).
                //   예전에는 X 를 4 로 임의로 막아 자원 5개 이상을 낼 수 없었고, X=0 선택도 없었다.
                int max = Math.Max(0, g.MaxPayable());
                for (int n = 1; n <= max; n++) p.Add("자원 " + n + "개 → 적 " + n + "명", n);
                p.Add("자원 0개 → 적 0명", 0);
                int i = g.Choose(p);
                if (i < 0) { g.AbortPlayIfCanceled(-1); return; }
                x = (int)p.Options[i].Tag;
                if (x > 0)
                {
                    var req = new PaymentRequest
                    {
                        Title = "속도 회오리",
                        CardKo = card.Name,
                        Message = $"자원 {x}개를 지불할 카드를 고르세요.",
                        Card = card.Def,
                        Cost = x
                    };
                    req.Options.AddRange(g.BuildPaymentOptions(null));
                    PaymentResult px = g.Ui.Pay(req);
                    if (px == null || px.Cancelled) { g.AbortPlayIfCanceled(-1); return; }
                    g.ApplyPayment(px, x);
                }
            }
            int guard = 0;
            var stunned = new List<Card>();
            while (stunned.Count < x && guard++ < x + 2 && !g.GameEnded)
            {
                Card t = g.PickEnemy($"속도 회오리 ({stunned.Count}/{x})", true, true, true, stunned.Count > 0 ? stunned : null);
                if (t == null) break;
                g.AddStatus(t, Status.Stunned, "기절");
                stunned.Add(t);
            }
            return;
        }
    }

    [CardHandler("14014", Trigger = CardTrigger.Event, Pack = "v192")]
    // 14014 물러서지 않는다
    public sealed class V192Event_14014 : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            Game g = rt.Game;
            g.Say("물러서지 않는다는 방어할 때 난입으로 사용합니다.");
            return;
        }
    }

    [CardHandler("14015", Trigger = CardTrigger.Event, Pack = "v192")]
    // 14015 사이드 스텝
    public sealed class V192Event_14015 : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            Game g = rt.Game;
            g.Say("사이드 스텝은 피해를 받을 때 난입으로 사용합니다.");
            return;
        }
    }

    [CardHandler("14031", Trigger = CardTrigger.Event, Pack = "v192")]
    // 14031 뭉치면 산다 — 단계 수(최대 3)만큼 피해 1 치료
    public sealed class V192Event_14031 : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            Game g = rt.Game;
            int x = Math.Min(3, Math.Max(1, g.VillainStage + 1));
            // 웨이브2 재검사(퀵실버) — 원문 "up to X friendly characters": 전 플레이어의
            // 아군 캐릭터가 대상이고, 같은 캐릭터를 여러 번 골라 X점을 몰아 치료할 수 없다.
            var chars = new List<Card>();
            foreach (PlayerState p in g.Players)
            {
                if (p.Defeated || p.Identity == null) continue;
                if (p.Identity.Damage > 0) chars.Add(p.Identity);
                chars.AddRange(p.Play.Where(c => c.Def != null && c.Def.Kind == CardType.Ally && c.Damage > 0));
            }
            int done = 0;
            while (done < x && chars.Count > 0 && !g.GameEnded)
            {
                Card t = g.PickCharacter($"뭉치면 산다 ({done}/{x}) — 취소하면 여기서 중단", chars);
                if (t == null) break;
                g.Heal(t, 1);
                chars.Remove(t);
                done++;
            }
            return;
        }
    }

    [CardHandler("14032", Trigger = CardTrigger.Event, Pack = "v192")]
    // 14032 두들겨 패기
    public sealed class V192Event_14032 : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            Game g = rt.Game;
            // 웨이브2 재검사(퀵실버) — (공격) 이벤트가 아니라 피해 효과라 보복이 발동하지 않고,
            // 하수인은 "당신과 교전 중인" 하수인만이다(다른 플레이어 교전 하수인 제외).
            if (g.Villain != null)
            {
                g.Ui.Animate(AnimKind.HeroStrike, g.Villain.Uid, "1");
                g.DealDamage(g.Villain, 1, false, "두들겨 패기");
            }
            foreach (Card m in g.MinionsEngagedWith(g.Active))
            {
                if (g.GameEnded) break;
                g.DealDamage(m, 1, false, "두들겨 패기");
            }
            return;
        }
    }

    [CardHandler("14018", Trigger = CardTrigger.Event, Pack = "v192")]
    [CardHandler("15018", Trigger = CardTrigger.Event, Pack = "v192")]
    // 14018 질서와 혼돈
    public sealed class V192Event_14018 : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            Game g = rt.Game;
            g.Say("질서와 혼돈은 배반 카드가 공개될 때 난입으로 사용합니다.");
            return;
        }
    }

    [CardHandler("15003", Trigger = CardTrigger.Event, Pack = "v192")]
    // 15003 혼돈 마법 — 손패 1장 무시하고 플레이
    public sealed class V192Event_15003 : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            Game g = rt.Game;
            // 웨이브2 재검사 — 비용을 무시해도 플레이 제한(형태·특성·난입 전용·고유 등)은
            // 그대로 적용되고, 요구(Requirement) 자원이 있는 카드는 비용 없이 낼 수 없다.
            var cands = g.Hand.Where(c => c != card && c.Def.Kind != CardType.Resource
                && g.PlayBlockReason(c) == null
                && string.IsNullOrEmpty(Game.RequirementMixOf(c.Def.Code))).ToList();
            if (cands.Count == 0) { g.Say("혼돈 마법: 플레이할 카드가 손패에 없습니다."); return; }
            Card pick = cands.Count == 1 ? cands[0] : g.PickCharacter("혼돈 마법 — 플레이할 카드", cands);
            if (pick == null) return;
            // 웨이브2 결정(54) — 무시하는 것은 자원 비용뿐이다. 추가 비용은 지불한다.
            //   · 신체적 피로(09027)의 이벤트 추가 비용(EventCostPenalty)은 자원 비용과
            //     별개라 여기서 따로 낸다. 못 내면 플레이하지 않는다(혼돈 마법은 이미 버려짐).
            //   · 소진·피해·버리기 등 카드 본문의 비용은 핸들러/인터프리터가 해결 중에
            //     그대로 요구하므로 PlayCardFree 경로에서도 지불된다.
            if (pick.Def.Kind == CardType.Event && g.EventCostPenalty > 0)
            {
                int penalty = g.EventCostPenalty;
                var req = new PaymentRequest
                {
                    Title = "혼돈 마법 — 추가 비용",
                    CardKo = pick.Def.Ko,
                    Message = $"신체적 피로 추가 비용 {penalty}을(를) 지불하세요. (자원 비용만 무시됩니다)",
                    Card = pick.Def,
                    PlayingCard = pick,
                    Cost = penalty,
                    CancelLabel = "취소"
                };
                req.Options.AddRange(g.BuildPaymentOptions(pick));
                PaymentResult pay2 = g.Ui.Pay(req);
                if (pay2 == null || pay2.Cancelled || pay2.Total < penalty)
                {
                    g.Say("혼돈 마법: 추가 비용을 내지 않아 플레이하지 않습니다.");
                    return;
                }
                g.ApplyPayment(pay2, penalty);
                g.EventCostPenalty = 0;
                g.Say("신체적 피로: 추가 비용을 소모했습니다.");
            }
            int printed = Math.Max(0, pick.Def.Cost);
            g.Say($"혼돈 마법: '{pick.Name}'을(를) 자원 비용 없이 플레이합니다.");
            g.PlayCardFree(pick);
            for (int i = 0; i < printed && !g.GameEnded; i++) { Card c2; g.V192DiscardTopBoost(out c2); }
            return;
        }
    }

    [CardHandler("15004", Trigger = CardTrigger.Event, Pack = "v192")]
    // 15004 헥스 볼트 — 3장 버리고 아이콘 수에 따라
    public sealed class V192Event_15004 : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            Game g = rt.Game;
            var icons = new List<int>();
            for (int i = 0; i < 3; i++)
            {
                Card c2;
                icons.Add(g.V192DiscardTopBoost(out c2));
            }
            foreach (int n in icons)
            {
                if (g.GameEnded) break;
                if (n <= 0)
                {
                    Card t = g.PickEnemy("헥스 볼트 — 피해 2", true, true, true);
                    if (t != null) g.DealDamage(t, 2, false, "헥스 볼트");
                }
                else if (n == 1)
                {
                    Card sch = g.PickSchemeForThreatRemoval(2);
                    if (sch != null) g.RemoveThreat(sch, 2, "헥스 볼트");
                }
                else if (n == 2)
                {
                    g.DrawToHand(1);
                }
                else
                {
                    // 웨이브2 재검사 — "캐릭터 하나"는 전 플레이어의 아이덴티티·동료와
                    // 적 전부를 포함하고, 상태 카드 종류(기절/혼란/강인함)도 플레이어가 고른다.
                    var chars = new List<Card>();
                    foreach (PlayerState pl in g.Players)
                    {
                        if (pl.Defeated) continue;
                        if (pl.Identity != null) chars.Add(pl.Identity);
                        chars.AddRange(pl.Play.Where(c => c.Def.Kind == CardType.Ally));
                    }
                    chars.AddRange(g.Enemies.Where(e => e != null));
                    Card t = g.PickCharacter("헥스 볼트 — 상태 카드", chars);
                    if (t != null)
                    {
                        var sp = new ChoicePrompt
                        {
                            Title = "헥스 볼트 — 상태 카드",
                            Message = $"{t.Name}에게 놓을 상태 카드를 고르세요.",
                            PreviewCode = "15004",
                            Cancelable = false
                        };
                        sp.Add("기절");
                        sp.Add("혼란");
                        sp.Add("강인함");
                        int si = g.Choose(sp);
                        if (si == 1) g.AddStatus(t, Status.Confused, "혼란");
                        else if (si == 2) g.AddStatus(t, Status.Tough, "강인함");
                        else g.AddStatus(t, Status.Stunned, "기절");
                    }
                }
            }
            return;
        }
    }

    [CardHandler("15005", Trigger = CardTrigger.Event, Pack = "v192")]
    // 15005 분자 붕괴
    public sealed class V192Event_15005 : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            Game g = rt.Game;
            Card target = g.PickEnemy("분자 붕괴 — 공격 대상");
            if (target == null) return;
            int bonus = 0;
            for (int i = 0; i < 2; i++) { Card c2; bonus += g.V192DiscardTopBoost(out c2); }
            int dmg = 5 + bonus;
            g.Ui.Animate(AnimKind.HeroStrike, target.Uid, dmg.ToString());
            g.Ui.Pause(260);
            g.StrikeAndRetaliate(g.Identity, target, dmg, "분자 붕괴", false);
            return;
        }
    }

    [CardHandler("15006", Trigger = CardTrigger.Event, Pack = "v192")]
    // 15006 현실 왜곡
    public sealed class V192Event_15006 : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            Game g = rt.Game;
            g.Say("현실 왜곡은 조우 카드가 공개될 때 난입으로 사용합니다.");
            return;
        }
    }

    [CardHandler("15012", Trigger = CardTrigger.Event, Pack = "v192")]
    // 15012 위기 모면
    public sealed class V192Event_15012 : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            Game g = rt.Game;
            bool mental = pay != null && pay.HasType("mental");
            if (g.CrisisInPlay && !mental)
            {
                g.Say("위기 아이콘 때문에 메인 음모를 저지할 수 없습니다. (정신 자원으로 지불하면 무시)");
                return;
            }
            // 웨이브2 재검사 — [mental]로 지불하면 위기 아이콘을 무시한다. RemoveThreat의
            // 위기 차단에 걸리지 않게 무시 플래그를 이 제거 동안만 켠다.
            bool prevIgnoreCrisis = g.MtsIgnoreCrisis;
            if (mental) g.MtsIgnoreCrisis = true;
            try { g.RemoveThreat(g.MainScheme, 6, "위기 모면" + (mental ? " (위기 무시)" : ""), ThreatRemovalSource.HeroThwart); }
            finally { g.MtsIgnoreCrisis = prevIgnoreCrisis; }
            return;
        }
    }

    [CardHandler("15013", Trigger = CardTrigger.Event, Pack = "v192")]
    // 15013 멀티태스킹
    public sealed class V192Event_15013 : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            Game g = rt.Game;
            bool mental = pay != null && pay.HasType("mental");
            Card sch = g.PickSchemeForThreatRemoval(2);
            if (sch == null) return;
            g.RemoveThreat(sch, 2, "멀티태스킹", ThreatRemovalSource.HeroThwart);
            if (mental && !g.GameEnded)
            {
                var others = new List<Card>();
                if (!ReferenceEquals(sch, g.MainScheme) && !g.CrisisInPlay && g.Threat > 0) others.Add(g.MainScheme);
                foreach (Card s in g.SideSchemes)
                {
                    if (ReferenceEquals(s, sch) || s.Threat <= 0) continue;
                    others.Add(s);
                }
                if (others.Count > 0)
                {
                    Card s2 = others.Count == 1 ? others[0] : g.PickCharacter("멀티태스킹 — 다른 음모", others);
                    if (s2 != null) g.RemoveThreat(s2, 2, "멀티태스킹", ThreatRemovalSource.HeroThwart);
                }
            }
            return;
        }
    }

    [CardHandler("15014", Trigger = CardTrigger.Event, Pack = "v192")]
    // 15014 신속한 응징 — 빌런 암약 → 피해 4
    public sealed class V192Event_15014 : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            Game g = rt.Game;
            if (g.Villain != null)
            {
                g.Say("신속한 응징: 빌런이 암약합니다.");
                // 웨이브2 재검사 — "빌런이 암약합니다"는 정식 암약 활성화다(부스트 카드 포함,
                // 혼란이면 취소). 예전 VillainSchemeAct는 부스트 없이 빌런을 소진시켰다.
                g.VillainScheming("신속한 응징");
            }
            if (!g.GameEnded && g.Villain != null)
            {
                g.Ui.Animate(AnimKind.HeroStrike, g.Villain.Uid, "4");
                g.StrikeAndRetaliate(g.Identity, g.Villain, 4, "신속한 응징", false);
            }
            return;
        }
    }

    [CardHandler("15015", Trigger = CardTrigger.Event, Pack = "v192")]
    // 15015 전세 역전
    public sealed class V192Event_15015 : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            Game g = rt.Game;
            g.Say("전세 역전은 저지로 음모의 위협을 모두 제거한 뒤 반응으로 사용합니다.");
            return;
        }
    }

    [CardHandler("15019", Trigger = CardTrigger.Event, Pack = "v192")]
    // 15019 영적 명상
    public sealed class V192Event_15019 : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            Game g = rt.Game;
            g.DrawToHand(2);
            if (g.Hand.Count > 0)
            {
                Card pick = g.Hand.Count == 1 ? g.Hand[0] : g.PickCharacter("영적 명상 — 버릴 카드", g.Hand.ToList());
                if (pick != null) g.DiscardFromHand(pick, "영적 명상");
            }
            return;
        }
    }

    [CardHandler("15028", Trigger = CardTrigger.Event, Pack = "v192")]
    // 15028 위압
    public sealed class V192Event_15028 : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            Game g = rt.Game;
            int x = Math.Min(3, Math.Max(1, g.VillainStage + 1));
            // 웨이브2 재검사 — 원문은 "빌런에게" 피해다. 하수인을 고를 수 없고,
            // 경호 하수인이 있으면 빌런을 공격할 수 없다.
            if (g.GuardMinionInPlay)
            {
                g.Say("위압: 경호 하수인이 있어 빌런을 공격할 수 없습니다.");
                return;
            }
            Card target = g.PickVillainForEffect("위압 — 공격 대상");
            if (target == null) return;
            int dmg = 2 + x;
            g.Ui.Animate(AnimKind.HeroStrike, target.Uid, dmg.ToString());
            g.StrikeAndRetaliate(g.Identity, target, dmg, "위압", false);
            return;
        }
    }

    [CardHandler("15029", Trigger = CardTrigger.Event, Pack = "v192")]
    // 15029 최후의 저항
    public sealed class V192Event_15029 : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            Game g = rt.Game;
            g.Say("최후의 저항은 동료 공격에 난입으로 사용합니다.");
            return;
        }
    }

    [CardHandler("15030", Trigger = CardTrigger.Event, Pack = "v192")]
    // 15030 미끼와 교체 — 빌런 공격 → 메인 위협 4 제거
    public sealed class V192Event_15030 : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            Game g = rt.Game;
            if (g.Villain != null)
            {
                g.Say("미끼와 교체: 빌런이 당신을 공격합니다.");
                g.VillainAttacks("미끼와 교체");
            }
            if (!g.GameEnded) g.RemoveThreat(g.MainScheme, 4, "미끼와 교체", ThreatRemovalSource.HeroThwart);
            return;
        }
    }

    [CardHandler("15031", Trigger = CardTrigger.Event, Pack = "v192")]
    [CardHandler("46022", Trigger = CardTrigger.Event)]   // Wave 8 — 회복 재판
    // 15031 요양
    public sealed class V192Event_15031 : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            Game g = rt.Game;
            g.Heal(g.Identity, g.HeroRec);
            g.Say($"회복: 일상 형태의 피해를 {g.HeroRec} 치료합니다.");
            return;
        }
    }

    [CardHandler("12007", Trigger = CardTrigger.Activate, Pack = "v192")]
    // 12007 개미 군단 — 타이니, 소진 → 피해 1
    public sealed class V192Activate_12007 : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card)
        {
            Game g = rt.Game;
            Card c = card;
            if (!g.IsTiny) { g.Say("개미 군단은 타이니 히어로 형태에서만 사용할 수 있습니다."); g.Ui.Sound(SoundKind.Deny); return; }
            if (c.Exhausted) { g.Say("개미 군단이 이미 소진되었습니다."); g.Ui.Sound(SoundKind.Deny); return; }
            Card t = g.PickEnemy("개미 군단 — 피해 1", true, true, true);
            if (t == null) return;
            c.Exhausted = true;
            g.Say($"개미 군단: {t.Name}에게 피해 1");
            g.DealDamage(t, 1, false, "개미 군단");
            return;
        }
    }

    [CardHandler("12010", Trigger = CardTrigger.Activate, Pack = "v192")]
    // 12010 손목 건틀릿
    public sealed class V192Activate_12010 : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card)
        {
            Game g = rt.Game;
            Card c = card;
            if (c.Exhausted) { g.Say("손목 건틀릿이 이미 소진되었습니다."); g.Ui.Sound(SoundKind.Deny); return; }
            if (g.IsGiant)
            {
                if (!g.V192PayNeed("손목 건틀릿", "pp", c)) return;
                c.Exhausted = true;
                Card t = g.PickEnemy("손목 건틀릿 — 기절", true, true, true);
                if (t != null) g.AddStatus(t, Status.Stunned, "기절");
                g.Say("손목 건틀릿: 적 하나를 기절시킵니다.");
                return;
            }
            if (g.IsTiny)
            {
                if (!g.V192PayNeed("손목 건틀릿", "ee", c)) return;
                c.Exhausted = true;
                Card t = g.PickEnemy("손목 건틀릿 — 혼란", true, true, true);
                if (t != null) g.AddStatus(t, Status.Confused, "혼란");
                g.Say("손목 건틀릿: 적 하나를 혼란시킵니다.");
                return;
            }
            g.Say("손목 건틀릿은 타이니 또는 자이언트 히어로 형태에서만 사용할 수 있습니다.");
            g.Ui.Sound(SoundKind.Deny);
            return;
        }
    }

    [CardHandler("12024", Trigger = CardTrigger.Activate, Pack = "v192")]
    // 12024 팀 빌딩 훈련
    public sealed class V192Activate_12024 : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card)
        {
            Game g = rt.Game;
            Card c = card;
            if (c.Exhausted) { g.Say("팀 빌딩 훈련이 이미 소진되었습니다."); g.Ui.Sound(SoundKind.Deny); return; }
            var cands = g.Hand.Where(h => g.SharesTraitWithHero(h)).ToList();
            if (cands.Count == 0) { g.Say("히어로와 특성을 공유하는 카드가 손패에 없습니다."); g.Ui.Sound(SoundKind.Deny); return; }
            Card pick = cands.Count == 1 ? cands[0] : g.PickCharacter("팀 빌딩 훈련 — 플레이할 카드", cands);
            if (pick == null) return;
            c.Exhausted = true;
            int saved = g.HelicarrierBonus;
            g.HelicarrierBonus = saved + 1;      // 비용 1 감소
            g.Say($"팀 빌딩 훈련: '{pick.Name}'의 비용을 1 줄여 플레이합니다.");
            g.PlayCard(pick);
            // UX 2차 섹션 5 — 플레이가 성사되면 기존 헬리캐리어 보너스(saved)도 이 카드 비용에
            // 이미 반영·소모됐으므로 되살리지 않는다(되살리면 다음 카드까지 이중 할인).
            // 취소/거부로 손패에 남았을 때만 임시 +1을 거둬 saved 로 되돌린다.
            g.HelicarrierBonus = g.Hand.Contains(pick) ? saved : 0;
            // 웨이브2 재검사(앤트맨) — 플레이가 취소/거부돼 카드가 손패에 남아 있으면 소진을 되돌린다.
            if (g.Hand.Contains(pick)) c.Exhausted = false;
            return;
        }
    }

    [CardHandler("13025", Trigger = CardTrigger.Activate, Pack = "v192")]
    [CardHandler("23023", Trigger = CardTrigger.Activate, Pack = "v192")]
    // 13025 퀀캐리어 · 23023 퀀캐리어 — [wild]
    public sealed class V192Activate_13025 : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card)
        {
            Game g = rt.Game;
            Card c = card;
            if (c.Exhausted) { g.Say($"{c.Name}이(가) 이미 소진되었습니다."); g.Ui.Sound(SoundKind.Deny); return; }
            g.Say($"{c.Name}: 자원 생성은 결제 창에서 고릅니다.");
            return;
        }
    }

    [CardHandler("14007", Trigger = CardTrigger.Activate, Pack = "v192")]
    // 14007 서벌 인더스트리 — 일상, 소진 → 퀵실버 카드 2장 재활용
    public sealed class V192Activate_14007 : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card)
        {
            Game g = rt.Game;
            Card c = card;
            if (g.Form != Form.AlterEgo) { g.Say("서벌 인더스트리는 일상 형태에서만 사용할 수 있습니다."); g.Ui.Sound(SoundKind.Deny); return; }
            if (c.Exhausted) { g.Say("서벌 인더스트리가 이미 소진되었습니다."); g.Ui.Sound(SoundKind.Deny); return; }
            if (g.IsTextBlanked(c)) { g.Say("서벌 인더스트리의 본문이 무효입니다."); g.Ui.Sound(SoundKind.Deny); return; }
            // 웨이브2 재검사 — "shuffle 2 Quicksilver cards"는 시그니처 카드만이다. 예전에는
            //   set=="qsv" 만 봐서 의무 카드 속도에 대한 갈망(14024, set qsv·조우)까지 덱에 섞을 수 있었다.
            var qs = g.Discard.Where(d => d.Def.Set == "qsv" && d.Def.Faction == Faction.Hero).ToList();
            // 웨이브2 결정(41) — "shuffle 2 Quicksilver cards": 1장뿐이면 발동 불가.
            if (qs.Count < 2) { g.Say("버린 더미에 퀵실버 카드가 2장 미만이라 서벌 인더스트리를 사용할 수 없습니다."); g.Ui.Sound(SoundKind.Deny); return; }
            c.Exhausted = true;
            for (int i = 0; i < 2 && qs.Count > 0; i++)
            {
                var pick = qs.Count == 1 ? qs[0] : g.PickCharacter($"서벌 인더스트리 ({i + 1}/2)", qs);
                if (pick == null) break;
                g.Discard.Remove(pick);
                g.ResetCard(pick);
                pick.Zone = Zone.Deck;
                g.Deck.Add(pick);
                qs.Remove(pick);
                g.Say($"서벌 인더스트리: {pick.Name}을(를) 덱에 섞습니다.");
            }
            g.Shuffle(g.Deck);
            return;
        }
    }

    [CardHandler("15002", Trigger = CardTrigger.Activate, Pack = "v192")]
    // 15002 퀵실버 — (동료) — 준비 (페이즈당 1회)
    public sealed class V192Activate_15002 : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card)
        {
            Game g = rt.Game;
            Card c = card;
            // v3.15.17 — Limit once per 공용 게이트로 이관(RRG p.26-27). 옛 V192PhaseUsed 공용 bool 은
            //   퀵실버(동료)·초고속(히어로)·혼돈 통제(스칼렛 위치)가 공유해 서로를 막았으나,
            //   원문은 능력별·인스턴스별 한도라 각자 따로 센다. 플래그 쓰기는 골든·테스트 호환용으로만 남긴다.
            if (!g.LimitUsage.CanUse(LimitRegistry.ForAbility("15002", "action"), c, g.Active)) { g.Say("퀵실버의 준비 능력은 페이즈당 1회만 사용할 수 있습니다."); g.Ui.Sound(SoundKind.Deny); return; }
            if (!c.Exhausted) { g.Say($"{c.Name}은(는) 이미 준비되어 있습니다."); g.Ui.Sound(SoundKind.Deny); return; }
            g.LimitUsage.TryConsume(LimitRegistry.ForAbility("15002", "action"), c, g.Active);
            g.V192PhaseUsed = true;
            rt.TryReady(c, "준비");
            g.Say("퀵실버: 동료를 준비시킵니다.");
            return;
        }
    }

    [CardHandler("15007", Trigger = CardTrigger.Activate, Pack = "v192")]
    // 15007 아가사 하크니스 — 일상, 소진 → 덱 맨 위 3장
    public sealed class V192Activate_15007 : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card)
        {
            Game g = rt.Game;
            Card c = card;
            if (g.Form != Form.AlterEgo) { g.Say("아가사 하크니스는 일상 형태에서만 사용할 수 있습니다."); g.Ui.Sound(SoundKind.Deny); return; }
            if (c.Exhausted) { g.Say("아가사 하크니스가 이미 소진되었습니다."); g.Ui.Sound(SoundKind.Deny); return; }
            // 2026-12-15 결정 — 덱이 3장보다 적으면 버린 더미를 섞어 모자란 만큼 마저 본다.
            var top = g.TakeTopPlayerCards(3);
            if (top.Count == 0) { g.Say("덱이 비어 있습니다."); return; }
            c.Exhausted = true;
            var p = new ChoicePrompt
            {
                Title = "아가사 하크니스",
                Message = "덱 맨 위 카드 중 손으로 가져올 1장을 고르세요.",
                PreviewCode = "15007",
                Mode = ChoiceMode.Dialog,
                Cancelable = false
            };
            foreach (Card d in top) p.Add(d.Name, d);
            int i = g.Choose(p);
            // 웨이브2 재검사 — 소진 비용을 낸 뒤에는 반드시 1장을 가져오고 나머지를
            // 원하는 순서로 덱 맨 아래에 놓는다(취소로 빈 사용이 되지 않게 한다).
            if (i < 0 || i >= p.Options.Count) i = 0;
            {
                Card pick = (Card)p.Options[i].Tag;
                g.Deck.Remove(pick);
                pick.Zone = Zone.Hand;
                g.Hand.Add(pick);
                g.Say($"아가사 하크니스: {pick.Name}을(를) 손으로 가져옵니다.");
                var rest = top.Where(x => x != pick).ToList();
                foreach (Card r in rest) g.Deck.Remove(r);
                while (rest.Count > 1)
                {
                    var bp = new ChoicePrompt
                    {
                        Title = "아가사 하크니스",
                        Message = "덱 맨 아래에 놓을 순서를 고르세요. 먼저 고른 카드가 더 아래로 갑니다.",
                        PreviewCode = "15007",
                        Mode = ChoiceMode.Dialog,
                        Cancelable = false
                    };
                    foreach (Card r in rest) bp.Add(r.Name, r);
                    int bi = g.Choose(bp);
                    if (bi < 0 || bi >= bp.Options.Count) bi = 0;
                    Card bottom = (Card)bp.Options[bi].Tag;
                    rest.Remove(bottom);
                    g.Deck.Add(bottom);
                }
                foreach (Card r in rest) g.Deck.Add(r);
                g.Say($"나머지 {top.Count - 1}장은 덱 맨 아래에 놓습니다.");
            }
            return;
        }
    }

    [CardHandler("15009", Trigger = CardTrigger.Activate, Pack = "v192")]
    // 15009 스칼렛 위치의 문장 — 부스트 아이콘 ±1
    public sealed class V192Activate_15009 : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card)
        {
            Game g = rt.Game;
            g.Say("스칼렛 위치의 문장은 부스트 아이콘을 셀 때 자동으로 물어봅니다.");
            return;
        }
    }

    [CardHandler("14009", Trigger = CardTrigger.Activate, Pack = "v192")]
    // 14009 마찰 저항 — [physical] 자원
    public sealed class V192Activate_14009 : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card)
        {
            Game g = rt.Game;
            g.Say("마찰 저항의 자원은 결제 창에서 고릅니다.");
            return;
        }
    }

    [CardHandler("14009", Trigger = CardTrigger.Resource)]
    // 14009 마찰 저항 — <b>자원</b>: 마찰 저항을 소진 → [physical] 자원 1.
    //  v3.15.3 — 발동(Activate) 처리기만 있고 자원 처리기가 없어 결제 창에 아예 뜨지 않던 것을 고쳤다.
    //  퀀캐리어(08023·13025)와 같은 방식 — 결제 창에서 고르면 이 카드가 소진된다(ApplyPayment 의 Source="upgrade").
    //  팩(v192)을 적지 않는 이유: 자원 선택지는 코어 디스패치(CoreOnly) 자리에서만 훑기 때문(다른 팩 자원 카드와 같다).
    public sealed class V192Resource_14009 : IResourceHandler
    {
        public bool AddResourceOption(CardRuntime rt, Card card, Card playing, List<ResourceOption> opts)
        {
            Game g = rt.Game;
            if (card == null) return false;
            // 이미 소진됐으면 쓸 수 없고, 본문이 무효(기술 절도 12026 등)면 자원 생성도 없다.
            if (card.Exhausted || card.FaceDown || g.IsTextBlanked(card)) return false;
            opts.Add(new ResourceOption
            {
                Id = "v192fr:" + card.Uid,
                Label = card.Name + " (육체 1)",
                Type = "physical",
                Value = 1,
                Card = card,
                Source = "upgrade"
            });
            return true;
        }
    }

    // ══════════════════════════════════════════════════════════════════════
    // v3.15.4 — 자원 처리기 누락 4건(13025 · 23023 · 14017 · 14030)
    //  전부 발동(Activate) 처리기만 있고 CardTrigger.Resource 처리기가 없어 결제 창의 자원 선택지에
    //  아예 뜨지 않던 카드다(14009 와 같은 계열).
    //  공통 조건 — 미소진 · 앞면 · 본문 유효(기술 절도 12026 등)일 때만 선택지를 넣는다.
    //  팩(Pack)은 적지 않는다 — 자원 선택지는 코어 디스패치(CardSystem.CoreOnly) 자리에서만
    //  플레이 영역을 훑기 때문(14009 와 같다. 08023 은 Wave1B 전용 자리에서 따로 훑는다).
    //  Source = "upgrade" → 결제에 쓰면 ApplyPayment 의 upgrade 경로에서 그 카드가 소진된다.
    // ══════════════════════════════════════════════════════════════════════
    internal static class V3154Resource
    {
        /// <summary>결제 창에 이 카드를 자원으로 낼 수 있는 상태인가.</summary>
        internal static bool Usable(CardRuntime rt, Card card)
        {
            if (rt == null || card == null || card.Def == null) return false;
            Game g = rt.Game;
            if (g == null) return false;
            return !card.Exhausted && !card.FaceDown && !g.IsTextBlanked(card);
        }

        /// <summary>'[[X]] 이벤트'를 낼 때만 쓰는 자원 — 지금 내려는 카드가 그 특성의 이벤트인가.</summary>
        internal static bool IsTraitEvent(Card playing, string trait)
        {
            if (playing == null || playing.Def == null) return false;
            if (playing.Def.Kind != CardType.Event) return false;
            return Game.TraitsContain(playing.Def.Traits, trait);
        }

        internal static void Add(Card card, List<ResourceOption> opts, string idPrefix, string label, string type)
        {
            opts.Add(new ResourceOption
            {
                Id = idPrefix + card.Uid,
                Label = card.Name + label,
                Type = type,
                Value = 1,
                Card = card,
                Source = "upgrade"
            });
        }
    }

    [CardHandler("13025", Trigger = CardTrigger.Resource)]
    // 13025 퀀캐리어(와스프 팩) — <b>자원</b>: 퀀캐리어를 소진 → [wild] 자원을 생성합니다.
    public sealed class V3154Resource_13025 : IResourceHandler
    {
        public bool AddResourceOption(CardRuntime rt, Card card, Card playing, List<ResourceOption> opts)
        {
            if (!V3154Resource.Usable(rt, card)) return false;
            V3154Resource.Add(card, opts, "v3154qc:", " (만능 1)", "wild");
            return true;
        }
    }

    [CardHandler("23023", Trigger = CardTrigger.Resource)]
    // 23023 퀀캐리어(네뷸라 팩) — <b>자원</b>: 퀀캐리어를 소진 → [wild] 자원 1개를 생성합니다.
    public sealed class V3154Resource_23023 : IResourceHandler
    {
        public bool AddResourceOption(CardRuntime rt, Card card, Card playing, List<ResourceOption> opts)
        {
            if (!V3154Resource.Usable(rt, card)) return false;
            V3154Resource.Add(card, opts, "v3154q0:", " (만능 1)", "wild");
            return true;
        }
    }

    [CardHandler("14017", Trigger = CardTrigger.Resource)]
    // 14017 강철 신경(퀵실버 팩) — <b>자원</b>: 강철 신경을 소진 → [[방어]] 이벤트를 위한 [energy] 자원을 생성합니다.
    public sealed class V3154Resource_14017 : IResourceHandler
    {
        public bool AddResourceOption(CardRuntime rt, Card card, Card playing, List<ResourceOption> opts)
        {
            if (!V3154Resource.Usable(rt, card)) return false;
            if (!V3154Resource.IsTraitEvent(playing, "Defense")) return false;
            V3154Resource.Add(card, opts, "v3154ns:", " (에너지 1, 방어 이벤트)", "energy");
            return true;
        }
    }

    [CardHandler("14030", Trigger = CardTrigger.Resource)]
    // 14030 정의감(퀵실버 팩) — <b>자원</b>: 정의감을 소진 → [[저지]] 이벤트를 위한 [mental] 자원을 생성합니다.
    public sealed class V3154Resource_14030 : IResourceHandler
    {
        public bool AddResourceOption(CardRuntime rt, Card card, Card playing, List<ResourceOption> opts)
        {
            if (!V3154Resource.Usable(rt, card)) return false;
            if (!V3154Resource.IsTraitEvent(playing, "Thwart")) return false;
            V3154Resource.Add(card, opts, "v3154sj:", " (정신 1, 저지 이벤트)", "mental");
            return true;
        }
    }

    [CardHandler("14013", Trigger = CardTrigger.Activate, Pack = "v192")]
    // 14013 워록 — [mental] → 피해 2 치료
    public sealed class V192Activate_14013 : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card)
        {
            Game g = rt.Game;
            Card c = card;
            if (c.Damage <= 0) { g.Say("워록은 치료할 피해가 없습니다."); g.Ui.Sound(SoundKind.Deny); return; }
            if (!g.V192PayNeed("워록", "m", c)) return;
            // 웨이브2 결정(45) — "heal up to 2 damage": 1만 치료하는 선택도 가능.
            int healAmt = Math.Min(2, c.Damage);
            if (healAmt > 1)
            {
                var hp = new ChoicePrompt
                {
                    Title = "워록",
                    Message = "워록의 피해를 몇 점 치료할까요? (최대 2)",
                    PreviewCode = "14013",
                    Cancelable = false
                };
                hp.Add("피해 2 치료");
                hp.Add("피해 1만 치료");
                if (g.Choose(hp) == 1) healAmt = 1;
            }
            g.Heal(c, healAmt);
            return;
        }
    }

    [CardHandler("14017", Trigger = CardTrigger.Activate, Pack = "v192")]
    [CardHandler("14030", Trigger = CardTrigger.Activate, Pack = "v192")]
    // 14017 강철 신경
    public sealed class V192Activate_14017 : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card)
        {
            Game g = rt.Game;
            Card c = card;
            g.Say($"{c.Def.Ko}의 자원은 [[방어]] · [[저지]] 이벤트 결제에 씁니다.");
            return;
        }
    }

    [CardHandler("14022", Trigger = CardTrigger.Activate, Pack = "v192")]
    // 14022 아드레날린 분출 — 버리고 이번 페이즈 공격 +1
    public sealed class V192Activate_14022 : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card)
        {
            Game g = rt.Game;
            Card c = card;
            g.DiscardFromPlay(c, "아드레날린 분출");
            g.V192TurnAtk += 1;
            g.Say("아드레날린 분출: 이번 페이즈 공격 +1");
            return;
        }
    }

    [CardHandler("14023", Trigger = CardTrigger.Activate, Pack = "v192")]
    // 14023 시민의 책무 — 버리고 이번 페이즈 저지 +1
    public sealed class V192Activate_14023 : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card)
        {
            Game g = rt.Game;
            Card c = card;
            g.DiscardFromPlay(c, "시민의 책무");
            g.V192TurnThw += 1;
            g.Say("시민의 책무: 이번 페이즈 저지 +1");
            return;
        }
    }

    [CardHandler("11018", Trigger = CardTrigger.Activate, Pack = "v192")]
    [CardHandler("11019", Trigger = CardTrigger.Activate, Pack = "v192")]
    [CardHandler("11020", Trigger = CardTrigger.Activate, Pack = "v192")]
    [CardHandler("11021", Trigger = CardTrigger.Activate, Pack = "v192")]
    [CardHandler("11049", Trigger = CardTrigger.Activate, Pack = "v192")]   // 웨이브2 재검사 — 캉에 대한 두려움
    // 11018 약화
    public sealed class V192Activate_11018 : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card)
        {
            Game g = rt.Game;
            Card c = card;
            g.V192ActivateObligation(c); return;
        }
    }

    [CardHandler("12002", Trigger = CardTrigger.AllyEnter, Pack = "v192")]
    // 12002 와스프 — (앤트맨 팩)
    public sealed class V192Ally_12002 : IAllyEnterHandler
    {
        public void OnEnterPlay(CardRuntime rt, Card ally)
        {
            // v3.15.17 — 공개 과정 반응 연기(G, RRG v1.8 p.38): 이 반응이 공개 과정 중에
            //   격발되면 공개 1~4단계가 끝날 때까지 대기한다. 공개 밖이면 바로 해결한다.
            Game g = rt.Game;
            if (g.TryDeferRevealResponse("와스프", "동료가 들어온 뒤", () => { ResolveEnter(rt, ally); return true; })) return;
            ResolveEnter(rt, ally);
        }

        private void ResolveEnter(CardRuntime rt, Card ally)
        {
            Game g = rt.Game;
            // 웨이브2 재검사(앤트맨) — 원문이 "Hero Response"라 선택 반응이다(강제 아님).
            if (g.IsGiant || g.IsTiny)
            {
                var prompt = new ChoicePrompt
                {
                    Title = "와스프",
                    Message = g.IsGiant ? "적 하나에게 피해 2를 줄까요?" : "음모 하나에서 위협 2를 제거할까요?",
                    PreviewCode = "12002"
                };
                prompt.Add("반응 사용");
                prompt.Add("넘어간다");
                if (g.Choose(prompt) != 0) return;
            }
            if (g.IsGiant)
            {
                Card t = g.PickEnemy("와스프 — 피해 2", true, true, true);
                if (t != null) { g.Say("와스프: 적 하나에게 피해 2"); g.DealDamage(t, 2, false, "와스프"); }
            }
            else if (g.IsTiny)
            {
                Card sch = g.PickSchemeForThreatRemoval(2);
                if (sch != null) g.RemoveThreat(sch, 2, "와스프");
            }
            return;
        }
    }

    [CardHandler("12011", Trigger = CardTrigger.AllyEnter, Pack = "v192")]
    [CardHandler("13012", Trigger = CardTrigger.AllyEnter, Pack = "v192")]
    // 12011 앤트맨 — (동료) — 핌 카운터
    public sealed class V192Ally_12011 : IAllyEnterHandler
    {
        public void OnEnterPlay(CardRuntime rt, Card ally)
        {
            // v3.15.17 — 공개 과정 반응 연기(G, RRG v1.8 p.38): 이 반응이 공개 과정 중에
            //   격발되면 공개 1~4단계가 끝날 때까지 대기한다. 공개 밖이면 바로 해결한다.
            Game g = rt.Game;
            if (g.TryDeferRevealResponse("앤트맨", "동료가 들어온 뒤", () => { ResolveEnter(rt, ally); return true; })) return;
            ResolveEnter(rt, ally);
        }

        private void ResolveEnter(CardRuntime rt, Card ally)
        {
            Game g = rt.Game;
            // 웨이브2 재검사(앤트맨) — 초과 지불은 카드를 플레이할 때만이다. 메이크 더 콜 등으로
            // 플레이 영역에 놓인 경우(put into play)에는 핌 카운터 0개로 들어와 최대 체력 0이라 격파된다.
            if (!g.AllyEnteringByPlay)
            {
                ally.Counters = 0;
                ally.MaxHp = 0;
                g.Say($"{ally.Name}: 플레이로 들어온 것이 아니라 핌 카운터가 없습니다. (최대 체력 0)");
                g.DefeatAlly(ally);
                return;
            }
            int max = ally.Def.Code == "12011" ? 4 : 3;
            // 웨이브2 결정 33 — 플레이 뒤 난입으로 초과 비용을 지불한다.
            // 앤트맨(12011)은 자원 종류 무관, 와스프(13012)만 [energy] 자원으로 초과 지불한다.
            if (g.PlayingPayment == null)
            {
                ally.Counters = 0; ally.MaxHp = 0;
                g.Say($"{ally.Name}: 초과 지불이 없어 핌 카운터 0개 (최대 체력 0)");
                g.DefeatAlly(ally);
                return;
            }
            var p = new ChoicePrompt
            {
                Title = ally.Name,
                Message = $"비용으로 초과 지불할 자원 수를 고르세요. (핌 카운터 최대 {max}개)",
                PreviewCode = ally.Def.Code,
                Mode = ChoiceMode.Dialog,
                CancelLabel = "0개"
            };
            int afford = Math.Min(max, g.MaxPayable());
            for (int n = 1; n <= afford; n++) p.Add("자원 " + n + "개 → 핌 " + n + "개", n);
            int i = g.Choose(p);
            int x = i >= 0 ? (int)p.Options[i].Tag : 0;
            if (x > 0)
            {
                var req = new PaymentRequest
                {
                    Title = ally.Name,
                    Message = ally.Def.Code == "13012"
                        ? $"초과 지불할 [energy] 자원 {x}개를 고르세요."
                        : $"초과 지불할 자원 {x}개를 고르세요.",
                    Card = ally.Def,
                    Cost = x,
                    RequireMix = ally.Def.Code == "13012" ? new string('e', x) : ""
                };
                req.Options.AddRange(g.BuildPaymentOptions(null));
                PaymentResult pay = g.Ui.Pay(req);
                if (pay != null && !pay.Cancelled && Game.PaymentMeets(req, pay)) g.ApplyPayment(pay, x);
                else x = 0;
            }
            ally.Counters = x;
            ally.MaxHp = x;
            g.Say($"{ally.Name}: 핌 카운터 {x}개 (최대 체력 {x})");
            if (ally.MaxHp <= ally.Damage)
            {
                g.Say($"{ally.Name}은(는) 최대 체력이 0이라 격파됩니다.");
                g.DefeatAlly(ally);
            }
            return;
        }
    }

    [CardHandler("12012", Trigger = CardTrigger.AllyEnter, Pack = "v192")]
    [CardHandler("12013", Trigger = CardTrigger.AllyEnter, Pack = "v192")]
    // 12012 자이언트맨
    public sealed class V192Ally_12012 : IAllyEnterHandler
    {
        public void OnEnterPlay(CardRuntime rt, Card ally)
        {
            Game g = rt.Game;
            return;
        }
    }

    [CardHandler("13011", Trigger = CardTrigger.AllyEnter, Pack = "v192")]
    // 13011 토르 — 2점(육체 자원이면 3점)
    public sealed class V192Ally_13011 : IAllyEnterHandler
    {
        public void OnEnterPlay(CardRuntime rt, Card ally)
        {
            Game g = rt.Game;
            // 웨이브2 재검사 — "손패에서 플레이한 뒤"라 놓인 경우(Make the Call 등) 발동 안 함.
            if (g.PlayingPayment == null) return;
            bool phys = g.PlayingPayment.HasType("physical");
            int dmg = phys ? 3 : 2;
            if (g.Villain != null)
            {
                g.Say($"토르: 빌런에게 피해 {dmg}" + (phys ? " (육체)" : ""));
                g.DealDamage(g.Villain, dmg, false, "토르");
            }
            return;
        }
    }

    [CardHandler("13018", Trigger = CardTrigger.AllyEnter, Pack = "v192")]
    // 13018 아이언하트
    public sealed class V192Ally_13018 : IAllyEnterHandler
    {
        public void OnEnterPlay(CardRuntime rt, Card ally)
        {
            Game g = rt.Game;
            // 웨이브2 재검사 — "손패에서 플레이한 뒤"라 놓인 경우 발동 안 함.
            if (g.PlayingPayment == null) return;
            g.Say("아이언하트: 카드 1장을 뽑습니다.");
            g.DrawToHand(1);
            return;
        }
    }

    [CardHandler("13019", Trigger = CardTrigger.AllyEnter, Pack = "v192")]
    // 13019 스파이더맨 — 저지/공격 +2
    public sealed class V192Ally_13019 : IAllyEnterHandler
    {
        public void OnEnterPlay(CardRuntime rt, Card ally)
        {
            // v3.15.17 — 공개 과정 반응 연기(G, RRG v1.8 p.38): 이 반응이 공개 과정 중에
            //   격발되면 공개 1~4단계가 끝날 때까지 대기한다. 공개 밖이면 바로 해결한다.
            Game g = rt.Game;
            if (g.TryDeferRevealResponse("스파이더맨", "동료가 들어온 뒤", () => { ResolveEnter(rt, ally); return true; })) return;
            ResolveEnter(rt, ally);
        }

        private void ResolveEnter(CardRuntime rt, Card ally)
        {
            Game g = rt.Game;
            // 웨이브2 재검사 — "손패에서 플레이한 뒤"라 놓인 경우 발동 안 함.
            if (g.PlayingPayment == null) return;
            var p = new ChoicePrompt
            {
                Title = "스파이더맨",
                Message = "이번 페이즈 동안 올릴 능력을 고르세요.",
                PreviewCode = "13019",
                Mode = ChoiceMode.Dialog,
                Cancelable = false
            };
            p.Add("저지 +2");
            p.Add("공격 +2");
            if (g.Choose(p) == 0) { ally.TempThw += 2; g.Say("스파이더맨: 저지 +2"); }
            else { ally.TempAtk += 2; g.Say("스파이더맨: 공격 +2"); }
            return;
        }
    }

    [CardHandler("14012", Trigger = CardTrigger.AllyEnter, Pack = "v192")]
    // 14012 멀티플 맨 — 다른 사본 1장
    public sealed class V192Ally_14012 : IAllyEnterHandler
    {
        public void OnEnterPlay(CardRuntime rt, Card ally)
        {
            Game g = rt.Game;
            if (g.TryDeferRevealResponse("멀티플 맨", "동료가 들어온 뒤", () => { ResolveEnter(rt, ally); return true; })) return;
            ResolveEnter(rt, ally);
        }

        private void ResolveEnter(CardRuntime rt, Card ally)
        {
            Game g = rt.Game;
            if (g.GameEnded || !g.Play.Contains(ally)) return;
            // 웨이브2 재검사(퀵실버) — 원문은 <b>반응</b>이라 선택이다. 거절하면 탐색도 섞기도 없다.
            var p = new ChoicePrompt
            {
                Title = "멀티플 맨",
                Message = "덱과 손패에서 멀티플 맨 사본 1장을 찾아 플레이 영역에 놓을까요? (덱을 찾으면 섞습니다)",
                PreviewCode = "14012",
                CancelLabel = "넘어간다"
            };
            p.Add("사본을 찾아 놓는다");
            if (g.Choose(p) != 0) return;
            Card copy = g.Deck.Concat(g.Hand).FirstOrDefault(x => x.Def.Code == "14012" && x != ally);
            bool fromHand = copy != null && g.Hand.Contains(copy);
            if (copy != null)
            {
                g.Deck.Remove(copy); g.Hand.Remove(copy);
                g.ResetCard(copy);
                copy.Zone = Zone.Play;
                copy.Owner = g.Active;
                g.Play.Add(copy);
                g.InitEntryCounters(copy);
                g.Say(fromHand
                    ? "멀티플 맨: 손패에서 사본 1장을 플레이에 놓습니다."
                    : "멀티플 맨: 덱에서 사본 1장을 플레이에 놓습니다.");
            }
            else g.Say("멀티플 맨: 덱과 손패에 사본이 없습니다.");
            g.Shuffle(g.Deck);   // 탐색했으므로 사본이 손에만 있거나 없어도 덱을 섞는다(RRG 탐색)
            if (copy != null && !g.GameEnded)
            {
                // 동료 한도는 진입 능력 전에 적용하고, 놓인 사본의 반응도 다시 격발돼 연쇄한다.
                g.EnforceAllyLimitAfterPlay(copy);
                if (g.Play.Contains(copy))
                {
                    bool wasByPlay = g.AllyEnteringByPlay;
                    g.AllyEnteringByPlay = false;   // 플레이가 아니라 '놓기'다
                    try { g.OnAllyEnter(copy); }
                    finally { g.AllyEnteringByPlay = wasByPlay; }
                }
            }
            return;
        }
    }

    [CardHandler("13002", Trigger = CardTrigger.AllyEnter, Pack = "v192")]
    // 13002 앤트맨 — (와스프 팩)
    public sealed class V192Ally_13002 : IAllyEnterHandler
    {
        public void OnEnterPlay(CardRuntime rt, Card ally)
        {
            Game g = rt.Game;
            return;
        }
    }

    [CardHandler("12014", Trigger = CardTrigger.AllyEnter, Pack = "v192")]
    // 12014 스팅어 — 동료 한도 제외
    public sealed class V192Ally_12014 : IAllyEnterHandler
    {
        public void OnEnterPlay(CardRuntime rt, Card ally)
        {
            Game g = rt.Game;
            return;
        }
    }


    // ══════════════════════════════════════════════════════════════════════
    // v3.15.10 — 마법적 정지 해제(15026) · 영웅 팩 4종 네메시스 배반 4장
    // ══════════════════════════════════════════════════════════════════════

    [CardHandler("15026", Trigger = CardTrigger.Activate, Pack = "v192")]
    // 15026 마법적 정지 — <b>히어로 행동</b>: 히어로를 소진 → 이 카드를 버린다.
    //  (전에는 해제 수단이 없어 "카드 비용 +1"이 게임이 끝날 때까지 고정됐다.)
    public sealed class V192Activate_15026 : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card)
        {
            Game g = rt.Game;
            Card c = card;
            if (c == null || c.Host != g.Identity) return;
            if (g.Form != Form.Hero)
            {
                g.Say("마법적 정지는 히어로 행동입니다. 히어로 형태에서만 버릴 수 있습니다.");
                g.Ui.Sound(SoundKind.Deny);
                return;
            }
            if (g.Identity.Exhausted)
            {
                g.Say("마법적 정지: 히어로가 이미 소진되어 해제할 수 없습니다.");
                g.Ui.Sound(SoundKind.Deny);
                return;
            }
            g.Identity.Exhausted = true;
            g.Say("마법적 정지: 히어로를 소진하고 이 카드를 버립니다. (카드 비용 +1 해제)");
            c.Host.Attachments.Remove(c);
            c.Host = null;
            g.ToEncounterDiscard(c);
            g.Ui.Animate(AnimKind.Banner, null, "마법적 정지 해제!");
            g.Ui.Refresh();
            return;
        }
    }

    [CardHandler("12029", Trigger = CardTrigger.Treachery, Pack = "v192")]
    // 12029 옐로재킷의 계획 — 앤트맨 네메시스 세트 카드가 나올 때까지 버리고 그 카드를 공개
    public sealed class V192Treachery_12029 : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery)
        {
            Game g = rt.Game;
            int guard = 0;
            while (guard++ < 60 && !g.GameEnded)
            {
                Card top = g.TopEncounter();
                if (top == null)
                {
                    g.Say("옐로재킷의 계획: 조우 덱에서 앤트맨 네메시스 카드를 찾지 못했습니다.");
                    return;
                }
                if (top.Def != null && top.Def.Set == "ant_nemesis")
                {
                    g.Say($"옐로재킷의 계획: '{top.Name}'을(를) 공개합니다.");
                    // v3.15.17 — 공개 유사 경로(H, RRG p.38): 직접 ResolveEncounter()로 공개하므로
                    //   공개 스코프를 열어, 이 공개의 반응이 공개가 끝날 때까지 대기하게 한다.
                    g.BeginRevealScope();
                    try { g.ResolveEncounter(top); }
                    finally { g.EndRevealScope(); }
                    return;
                }
                g.ToEncounterDiscard(top);
                g.Say($"옐로재킷의 계획: '{top.Name}'을(를) 버립니다.");
            }
        }
    }

    [CardHandler("13030", Trigger = CardTrigger.Treachery, Pack = "v192")]
    // 13030 비틀 매니아 — 일상: 쇄도 / 히어로: 비틀이 공격 +1로 공격, 공격이 없었으면 쇄도
    public sealed class V192Treachery_13030 : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery)
        {
            Game g = rt.Game;
            if (g.Form != Form.Hero)
            {
                g.Say("비틀 매니아(일상): 이 카드는 쇄도를 얻습니다.");
                g.Surge(treachery.Name);
                return;
            }
            Card beetle = g.Minions.FirstOrDefault(m => m != null && m.Def != null && m.Def.Code == "13028");
            if (beetle == null)
            {
                g.Say("비틀 매니아: 비틀이 플레이 영역에 없어 공격이 없습니다. 쇄도를 얻습니다.");
                g.Surge(treachery.Name);
                return;
            }
            g.Say("비틀 매니아: 비틀이 공격 +1을 얻은 채로 공격합니다.");
            // 웨이브2 결정 37 — 비틀이 기절 상태라 공격이 기절 제거로 대체되면
            // "공격이 없었다"로 보아 쇄도를 얻는다(본문 충실).
            bool beetleStunned = beetle.Stunned;
            bool beetleExhausted = beetle.Exhausted;
            g.MinionAttack(beetle, false, false, 1);
            if ((beetleStunned || beetleExhausted) && !g.GameEnded)
            {
                g.Say(beetleExhausted
                    ? "비틀 매니아: 소진으로 공격이 없어 이 카드는 쇄도를 얻습니다."
                    : "비틀 매니아: 기절로 공격이 없어 이 카드는 쇄도를 얻습니다.");
                g.Surge(treachery.Name);
            }
        }
    }

    [CardHandler("14027", Trigger = CardTrigger.Activate, Pack = "v192")]
    // 14027 진동 저항 — <b>히어로 행동</b>: 히어로를 소진 → 이 카드를 버린다.
    //  (웨이브2 재검사 — 전에는 해제 수단이 없어 공격 피해 -1이 영구히 남았다.)
    public sealed class V192Activate_14027 : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card)
        {
            Game g = rt.Game;
            Card c = card;
            if (c == null || c.Host == null || !c.Host.Attachments.Contains(c)) return;
            if (g.IsTextBlanked(c))
            {
                g.Say("진동 저항: 본문이 무효라 히어로 행동을 사용할 수 없습니다.");
                g.Ui.Sound(SoundKind.Deny);
                return;
            }
            if (g.Form != Form.Hero)
            {
                g.Say("진동 저항은 히어로 행동입니다. 히어로 형태에서만 버릴 수 있습니다.");
                g.Ui.Sound(SoundKind.Deny);
                return;
            }
            if (g.Identity == null || g.Identity.Exhausted)
            {
                g.Say("진동 저항: 히어로가 이미 소진되어 해제할 수 없습니다.");
                g.Ui.Sound(SoundKind.Deny);
                return;
            }
            g.Identity.Exhausted = true;
            g.Say("진동 저항: 히어로를 소진하고 이 카드를 버립니다.");
            c.Host.Attachments.Remove(c);
            c.Host = null;
            g.ToEncounterDiscard(c);
            g.Ui.Animate(AnimKind.Banner, null, "진동 저항 해제!");
            g.Ui.Refresh();
        }
    }

    [CardHandler("14028", Trigger = CardTrigger.Treachery, Pack = "v192")]
    // 14028 지진 — 선동 1 · 손패 2장 버리고 아이덴티티 소진
    public sealed class V192Treachery_14028 : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery)
        {
            Game g = rt.Game;
            g.ApplyIncite(treachery);
            for (int i = 0; i < 2 && g.Hand.Count > 0 && !g.GameEnded; i++)
            {
                Card pick;
                if (g.Hand.Count == 1) pick = g.Hand[0];
                else
                {
                    // 웨이브2 재검사 — 강제 버리기라 선택 취소로 우회할 수 없다.
                    var prompt = new ChoicePrompt
                    {
                        Title = $"지진 ({i + 1}/2)",
                        Message = "손패에서 버릴 카드를 고릅니다.",
                        PreviewCode = "14028",
                        Cancelable = false
                    };
                    foreach (Card h in g.Hand.ToList()) prompt.Add(h.Name, h);
                    int chosen = g.Choose(prompt);
                    pick = chosen >= 0 && chosen < prompt.Options.Count
                        ? (Card)prompt.Options[chosen].Tag
                        : g.Hand[0];
                }
                if (pick == null || !g.Hand.Contains(pick)) break;
                g.DiscardFromHand(pick, treachery.Name);
            }
            if (!g.GameEnded && g.Identity != null) g.Identity.Exhausted = true;
            g.Say("지진: 손패에서 카드 2장을 버리고 아이덴티티를 소진합니다.");
        }
    }

    [CardHandler("15027", Trigger = CardTrigger.Treachery, Pack = "v192")]
    // 15027 혼돈 조작 — 루미너스 소환 + 조우 1장 버리고 아이콘 2+면 활성화
    public sealed class V192Treachery_15027 : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery)
        {
            Game g = rt.Game;
            Card luminous = g.Minions.FirstOrDefault(m => m != null && m.Def != null && m.Def.Code == "15025");
            // 웨이브2 결정(55) — 루미너스가 이미 플레이 영역에 있으면 탐색·교전 이동 없이
            //   아래 조우 덱 맨 위 카드 버리기부터 동작하고, 아이콘 2개 이상이면 그 자리에서
            //   당신(Active)에게 활성화한다.
            if (luminous == null)
            {
                // 웨이브2 재검사 — 탐색 후 섞기는 조우 덱을 찾았을 때만 한다(RRG Search).
                // 버린 더미에서 찾았으면 덱 순서를 건드리지 않는다.
                bool fromDeck = g.EncounterDeck.Any(x => x.Def.Code == "15025");
                Card found = g.TakeFromEncounter("15025");
                if (fromDeck) g.Shuffle(g.EncounterDeck);
                if (found != null)
                {
                    g.PutMinion(found, false);   // v3.15.8 — 찾아서 놓기(공개 아님)
                    luminous = found;
                    g.Say("혼돈 조작: 조우 덱/버린 더미에서 루미너스를 찾아 교전 상태로 놓습니다.");
                }
            }
            if (luminous == null) g.Say("혼돈 조작: 루미너스를 찾지 못했습니다.");
            if (g.GameEnded) return;
            Card top;
            int icons = g.V192DiscardTopBoost(out top);
            if (top != null) g.Say($"혼돈 조작: 조우 덱 맨 위 '{top.Name}'을(를) 버립니다. (부스트 아이콘 {icons}개)");
            if (icons >= 2 && luminous != null && g.Minions.Contains(luminous) && !g.GameEnded)
            {
                g.Say("혼돈 조작: 부스트 아이콘 2개 이상 → 루미너스가 활성화합니다.");
                g.MinionActivation(luminous);
            }
        }
    }

}
