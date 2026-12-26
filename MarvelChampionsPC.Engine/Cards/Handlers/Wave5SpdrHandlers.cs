using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine.Cards;

namespace MarvelChampionsPC.Engine.Cards.Handlers
{
    // ══════════════════════════════════════════════════════════════════════
    // v3.4 (Wave 5 3/3) — SP//dr 영웅 팩(spdr) + 팩 동봉 보호/공용 카드
    //   4면 구조·동기화율·정비는 Wave5Final.cs
    // ══════════════════════════════════════════════════════════════════════

    /// <summary>VEN#m(31003) — 등장: 동기화율로 지불한 자원 1개마다 심 카운터 1.</summary>
    [CardHandler("31003", Trigger = CardTrigger.AllyEnter, Pack = "spdr")]
    public sealed class VenmEnterHandler : IAllyEnterHandler
    {
        public void OnEnterPlay(CardRuntime rt, Card ally)
        {
            Game g = rt.Game;
            if (g.IsTextBlanked(ally)) return;
            PaymentResult pay = g.PlayingPayment;
            int n = 0;
            if (pay != null) foreach (ResourceOption o in pay.Used) if (o.Source == "synratio") n += o.Value;
            // 웨이브5 재검사 — 히어로 반응이라 선택이다.
            if (n > 0 && rt.Form == Form.Hero)
            {
                var p = new ChoicePrompt { Title = "VEN#m", Message = $"동기화율로 생성한 자원 {n}개만큼 심 카운터를 놓을까요?", PreviewCode = "31003", CancelLabel = "넘어간다" };
                p.Add($"심 카운터 {n}개 놓기");
                p.Add("넘어간다");
                if (rt.Choose(p) != 0) n = 0;
            }
            else if (rt.Form != Form.Hero) n = 0;
            ally.Counters = n;
            rt.Say($"VEN#m: 동기화율로 생성한 자원 {n}개만큼 심 카운터를 놓습니다. (공격·저지 +{n})");
            g.RefreshGrantedTraits();
            rt.Refresh();
        }
    }

    /// <summary>모든 시스템 정상!(31004) — [[인터페이스]] 모두 준비 또는 덱·버린 더미에서 1장.</summary>
    [CardHandler("31004", Trigger = CardTrigger.Event, Pack = "spdr")]
    public sealed class AllSystemsGoHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            Game g = rt.Game;
            var p = new ChoicePrompt { Title = card.Name, PreviewCode = "31004", Cancelable = false };
            p.Add("조종하는 [[인터페이스]] 업그레이드 각각을 준비시킨다");
            p.Add("덱과 버린 더미에서 [[인터페이스]] 업그레이드 1장을 찾아 손에 넣는다");
            int i = rt.Choose(p);
            if (i == 0)
            {
                int n = 0;
                foreach (Card up in g.W5FInterfaceUpgrades()) { if (up.Exhausted) { rt.TryReady(up, "준비"); n++; } }
                rt.Say($"모든 시스템 정상!: [[인터페이스]] 업그레이드 {n}장을 준비시킵니다.");
            }
            else
            {
                var cand = g.Deck.Concat(g.Discard).Where(c => g.W5FIsInterface(c)).ToList();
                if (cand.Count == 0) { rt.Say("모든 시스템 정상!: 찾을 [[인터페이스]] 업그레이드가 없습니다."); g.Shuffle(g.Deck); return; }   // v3.15.18 — 31004 탐색(RRG p.39)
                var p2 = new ChoicePrompt { Title = "모든 시스템 정상! — 카드", PreviewCode = "31004", CancelLabel = "넘어간다" };
                foreach (Card c in cand) p2.Add(c.Name, c);
                int i2 = rt.Choose(p2);
                if (i2 < 0 || i2 >= p2.Options.Count) { g.Shuffle(g.Deck); return; }   // v3.15.18 — 31004 탐색(RRG p.39)
                Card pick = (Card)p2.Options[i2].Tag;
                (g.Deck.Contains(pick) ? g.Deck : g.Discard).Remove(pick);
                g.ResetCard(pick);
                pick.Zone = Zone.Hand;
                g.EnterHand(g.Active, pick);
                g.Shuffle(g.Deck);
                rt.Say($"모든 시스템 정상!: {Josa.QEul(pick.Name)} 손에 넣습니다.");
            }
            rt.Refresh();
        }
    }

    /// <summary>신속 배치(31005) — 저지: 위협 3 (동기화율로 지불했으면 3 더).</summary>
    [CardHandler("31005", Trigger = CardTrigger.Event, Pack = "spdr")]
    public sealed class RapidDeploymentHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            bool sync = Game.W5FPaidWithSyncRatio(pay);
            int first = 3;
            Card s1 = rt.PickSchemeForThreatRemoval(first);
            if (s1 == null) return;
            rt.Say($"신속 배치: {s1.Name}에서 위협 {first} 제거");
            rt.RemoveThreat(s1, first, "신속 배치", true);
            if (!sync || rt.GameEnded) return;
            Card s2 = rt.PickSchemeForThreatRemoval(3);
            if (s2 == null) return;
            rt.Say($"신속 배치 (동기화율): {s2.Name}에서 위협 3 제거");
            rt.RemoveThreat(s2, 3, "신속 배치", true);
        }
    }

    /// <summary>웹 트랩(31006) — 공격: 피해 5 (동기화율로 지불했으면 기절).</summary>
    [CardHandler("31006", Trigger = CardTrigger.Event, Pack = "spdr")]
    public sealed class WebTrapHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            Game g = rt.Game;
            bool sync = Game.W5FPaidWithSyncRatio(pay);
            Card target = rt.PickEnemy("웹 트랩 — 피해 5", true, true, false);
            if (target == null) { rt.Say("웹 트랩: 대상이 없습니다."); return; }
            rt.Say($"웹 트랩: {target.Name}에게 피해 5점");
            rt.Animate(AnimKind.HeroStrike, target.Uid, "5");
            rt.Pause(200);
            rt.StrikeAndRetaliate(rt.Identity, target, 5, "웹 트랩", true);
            if (sync && !g.GameEnded && g.EnemyAsSameCharacter(target) != null)
            {
                rt.AddStatus(target, Status.Stunned, "기절");
                rt.Say("웹 트랩 (동기화율): 그 적을 기절시킵니다.");
            }
        }
    }

    /// <summary>메이 숙모 &amp; 벤 삼촌(31007) — 발동: 덱 위 2장(일상 3장)을 버리고 SP//dr 카드를 손에.</summary>
    [CardHandler("31007", Trigger = CardTrigger.Activate, Pack = "spdr")]
    public sealed class AuntMayHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card)
        {
            Game g = rt.Game;
            if (card.Exhausted) { rt.Say("메이 숙모 & 벤 삼촌: 이미 소진되었습니다."); rt.Sound(SoundKind.Deny); return; }
            card.Exhausted = true;
            int n = rt.Form == Form.AlterEgo ? 3 : 2;
            var kept = new List<Card>();
            for (int i = 0; i < n; i++)
            {
                if (g.Deck.Count == 0)
                {
                    // 웨이브5 재검사 — 덱이 비면 방금 버린 카드를 뺀 버린 더미를 섞어 채운다.
                    var refill = g.Discard.Where(c => !kept.Contains(c)).ToList();
                    if (refill.Count == 0) break;
                    foreach (Card c in refill) { g.Discard.Remove(c); c.Zone = Zone.Deck; g.Deck.Add(c); }
                    g.Shuffle(g.Deck);
                    g.SmGiveFacedownEncounter(g.Active, "덱 소진");
                }
                Card top = g.TopDiscardCandidate();   // 봇 검수(별건) — 공용 덱 위 버리기(거울의 미로·재순환·반응)
                if (top == null) break;
                rt.Say($"메이 숙모 & 벤 삼촌: 덱 맨 위 {Josa.QEul(top.Name)} 버립니다.");
                // 웨이브5 재검사 — SP//dr 카드는 시그니처 세트(spdr)만이다. 팩 동봉 보호/기본 카드는 아니다.
                if (top.Def.Set == "spdr") kept.Add(top);
            }
            foreach (Card c in kept)
            {
                g.Discard.Remove(c);
                c.Zone = Zone.Hand;
                g.EnterHand(g.Active, c);
                rt.Say($"메이 숙모 & 벤 삼촌: {Josa.QEul(c.Name)} 손에 넣습니다.");
            }
            rt.Refresh();
        }
    }

    /// <summary>탈출 프로토콜(31008) — 버리고 [[인터페이스]] 소진, 체력 다이얼 6, 강인함, 일상 전환.</summary>
    [CardHandler("31008", Trigger = CardTrigger.Activate, Pack = "spdr")]
    public sealed class EjectionProtocolHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card)
        {
            Game g = rt.Game;
            if (rt.Form != Form.Hero) { rt.Say("탈출 프로토콜: 히어로 형태에서만 사용할 수 있습니다."); rt.Sound(SoundKind.Deny); return; }
            g.DiscardFromPlay(card, "탈출 프로토콜");
            foreach (Card up in g.W5FInterfaceUpgrades()) up.Exhausted = true;
            rt.Say("탈출 프로토콜: [[인터페이스]] 업그레이드를 모두 소진하고 체력 다이얼을 6으로 맞춥니다.");
            rt.Identity.Damage = Math.Max(0, rt.Identity.MaxHp - 6);
            rt.AddStatus(rt.Identity, Status.Tough, "강인함");
            if (rt.GameEnded) return;
            g.ChangeFormByEffect();   // 웨이브5 재검사 — 카드 효과 전환이라 라운드 1회 제한과 무관
            rt.Refresh();
        }
    }

    /// <summary>SP//dr 지휘(31009) — 발동: 두 가지 행동.</summary>
    [CardHandler("31009", Trigger = CardTrigger.Activate, Pack = "spdr")]
    public sealed class SpdrCommandHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card)
        {
            Game g = rt.Game;
            if (card.Exhausted) { rt.Say("SP//dr 지휘: 이미 소진되었습니다."); rt.Sound(SoundKind.Deny); return; }
            var up = g.W5FInterfaceUpgrades().Where(c => !c.Exhausted).ToList();
            var p = new ChoicePrompt { Title = "SP//dr 지휘", PreviewCode = "31009", CancelLabel = "취소" };
            p.Add("[[인터페이스]] 업그레이드 1장과 함께 소진 → 카드 1장", null, null, up.Count > 0);
            p.Add("손에서 카드 1장을 버리고 [[인터페이스]] 업그레이드 1장을 준비", null, null,
                g.Hand.Count > 0 && g.W5FInterfaceUpgrades().Any(c => c.Exhausted));
            int i = rt.Choose(p);
            if (i < 0) return;
            if (i == 0)
            {
                if (up.Count == 0) return;
                var p2 = new ChoicePrompt { Title = "SP//dr 지휘 — 소진할 업그레이드", PreviewCode = "31009", CancelLabel = "취소" };
                foreach (Card c in up) p2.Add(c.Name, c);
                int i2 = rt.Choose(p2);
                if (i2 < 0) return;
                card.Exhausted = true;
                ((Card)p2.Options[i2].Tag).Exhausted = true;
                rt.Draw(1);
                rt.Say("SP//dr 지휘: 카드 1장을 뽑습니다.");
            }
            else
            {
                var p2 = new ChoicePrompt { Title = "SP//dr 지휘 — 버릴 카드", PreviewCode = "31009", CancelLabel = "취소" };
                foreach (Card c in g.Hand) p2.Add(c.Name, c);
                int i2 = rt.Choose(p2);
                if (i2 < 0) return;
                g.DiscardFromHand((Card)p2.Options[i2].Tag, "SP//dr 지휘");
                var ready = g.W5FInterfaceUpgrades().Where(c => c.Exhausted).ToList();
                if (ready.Count > 0)
                {
                    var p3 = new ChoicePrompt { Title = "SP//dr 지휘 — 준비할 업그레이드", PreviewCode = "31009", Cancelable = false };
                    foreach (Card c in ready) p3.Add(c.Name, c);
                    int i3 = rt.Choose(p3);
                    if (i3 < 0 || i3 >= p3.Options.Count) i3 = 0;
                    Card upc = (Card)p3.Options[i3].Tag;
                    rt.TryReady(upc, "준비");
                    rt.Say($"SP//dr 지휘: {Josa.QEul(upc.Name)} 준비시킵니다.");
                }
                card.Exhausted = true;
            }
            rt.Refresh();
        }
    }

    /// <summary>호스트 스파이더(31010) — 발동: 소진 → SP//dr 슈트 준비.</summary>
    [CardHandler("31010", Trigger = CardTrigger.Activate, Pack = "spdr")]
    public sealed class HostSpiderHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card)
        {
            if (card.Exhausted) { rt.Say("호스트 스파이더: 이미 소진되었습니다."); rt.Sound(SoundKind.Deny); return; }
            card.Exhausted = true;
            rt.TryReady(rt.Identity, "준비");
            rt.Say("호스트 스파이더: SP//dr 슈트를 준비시킵니다.");
            rt.Refresh();
        }
    }

    /// <summary>목적의 명확성(31029) — 소진 + 장착 캐릭터 피해 1 → [wild] 1.</summary>
    [CardHandler("31029", Trigger = CardTrigger.Resource, Pack = "spdr")]
    public sealed class ClarityOfPurposeHandler : IResourceHandler
    {
        public bool AddResourceOption(CardRuntime rt, Card card, Card playing, List<ResourceOption> opts)
        {
            if (card.Exhausted || rt.Form != Form.Hero || rt.Game.IsTextBlanked(card)) return false;   // 히어로 자원
            // 구간29 A4 — 장착 캐릭터가 피해로 쓰러질 수 있어도 선택은 플레이어 몫이다.
            opts.Add(new ResourceOption
            {
                Id = "clarity:" + card.Uid,
                Label = "목적의 명확성 (만능 1, 피해 1)",
                Type = "wild",
                Value = 1,
                Card = card,
                Source = "w5clarity"
            });
            return true;
        }
    }

    /// <summary>거대 괴수 습격(31026) — 저지 추가 비용 [energy]. (HeroThwartTarget 확장)</summary>
    [CardHandler("31026", Trigger = CardTrigger.SideSchemeEnter, Pack = "spdr")]
    public sealed class GiantMonsterAttackHandler : ISideSchemeEnterHandler
    {
        public void OnSideSchemeEnter(CardRuntime rt, Card scheme)
        {
            rt.Say("거대 괴수 습격: 이 음모에 저지하는 추가 비용으로 [energy] 자원 1개를 소비해야 합니다.");
        }
    }

    /// <summary>M.O.R.B.I.U.S.(31027) — 자원 생성 뒤 같은 양의 피해. (ApplyPayment 확장)</summary>
    [CardHandler("31027", Trigger = CardTrigger.MinionEnter, Pack = "spdr")]
    public sealed class MorbiusEnterHandler : IMinionEnterHandler
    {
        public void OnMinionEnter(CardRuntime rt, Card minion)
        {
            rt.Say("M.O.R.B.I.U.S.: 교전 중인 히어로가 자원을 생성하면 그 양만큼 피해를 줍니다.");
        }
    }

    /// <summary>에너지 흡수(31028) — 일상: 에너지 2 or 소진 / 히어로: 에너지 2 or 피해 3.</summary>
    [CardHandler("31028", Trigger = CardTrigger.Treachery, Pack = "spdr")]
    public sealed class EnergyDrainHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery)
        {
            Game g = rt.Game;
            bool canPay = g.BuildPaymentOptions(null).Where(o => o.Type == "energy" || o.Type == "wild").Sum(o => o.Value) >= 2;
            if (rt.Form == Form.AlterEgo)
            {
                var p = new ChoicePrompt { Title = "에너지 흡수", PreviewCode = "31028", Cancelable = false };
                p.Add("[energy] 자원 2개를 소비한다", null, canPay ? null : "[energy] 자원이 부족합니다", canPay);
                p.Add("아이덴티티를 소진한다", null, rt.Identity.Exhausted ? "이미 소진되어 있습니다" : null, !rt.Identity.Exhausted);
                int i = rt.Choose(p);
                if (i == 0 && TryPayTwoEnergy(rt)) return;
                rt.Identity.Exhausted = true;
                rt.Say("에너지 흡수: 아이덴티티를 소진합니다.");
            }
            else
            {
                var p = new ChoicePrompt { Title = "에너지 흡수", PreviewCode = "31028", Cancelable = false };
                p.Add("[energy] 자원 2개를 소비한다", null, canPay ? null : "[energy] 자원이 부족합니다", canPay);
                p.Add("피해 3점을 받는다");
                int i = rt.Choose(p);
                if (i == 0 && TryPayTwoEnergy(rt)) return;
                rt.Say("에너지 흡수: 피해 3점을 받습니다.");
                rt.DealDamage(rt.Identity, 3, "에너지 흡수", true);
            }
            rt.Refresh();
        }

        private static bool TryPayTwoEnergy(CardRuntime rt)
        {
            Game g = rt.Game;
            var energy = g.BuildPaymentOptions(null).Where(o => o.Type == "energy" || o.Type == "wild").ToList();
            int total = energy.Sum(o => o.Value);
            if (total < 2) return false;
            var req = new PaymentRequest { Title = "에너지 흡수", Message = "[energy] 자원 2개를 소비합니다.", Cost = 2 };
            req.Options.AddRange(energy);
            PaymentResult pay = g.Ui.Pay(req);
            if (pay == null || pay.Cancelled || !pay.HasType("energy")) return false;
            int energyCount = pay.Used.Where(o => o.Type == "energy" || o.Type == "wild").Sum(o => o.Value);
            if (energyCount < 2) return false;
            g.ApplyPayment(pay, 2);
            rt.Say("에너지 흡수: [energy] 자원 2개를 소비했습니다.");
            return true;
        }
    }

    // ─────────────────────────────────────────────── 팩 동봉 보호/공용

    /// <summary>데어데블(31014) — 방어 뒤 피해 1을 공격한 적에게 옮긴다. (등장 안내)</summary>
    [CardHandler("31014", Trigger = CardTrigger.AllyEnter, Pack = "spdr")]
    public sealed class DaredevilHandler : IAllyEnterHandler
    {
        public void OnEnterPlay(CardRuntime rt, Card ally)
        {
            rt.Say("데어데블: 공격을 방어한 뒤 그에게서 피해 1점을 공격한 적에게 옮깁니다.");
        }
    }

    /// <summary>스파이더맨 누아르(31015) — 배반을 뒷면으로 장착(최대 3).</summary>
    [CardHandler("31015", Trigger = CardTrigger.AllyEnter, Pack = "spdr")]
    public sealed class SpiderManNoirHandler : IAllyEnterHandler
    {
        public void OnEnterPlay(CardRuntime rt, Card ally)
        {
            rt.Say("스파이더맨 누아르: 배반을 해결한 뒤 [[웹 워리어]] 카드를 조종하고 있으면 그 배반을 이 카드에 뒷면으로 장착합니다. (최대 3장)");
        }
    }

    /// <summary>용도 변경(31016) — [[기술]] 업그레이드를 버리고 히어로 준비 + 능력 보정.</summary>
    [CardHandler("31016", Trigger = CardTrigger.Event, Pack = "spdr")]
    public sealed class RepurposeHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            Game g = rt.Game;
            // 웨이브5 재검사 — 동료·아이덴티티에 장착된 [[기술]] 업그레이드도 조종하는 업그레이드다.
            var techs = rt.Play.Where(c => c.Def.Kind == CardType.Upgrade && g.HasTrait(c, "Tech")).ToList();
            techs.AddRange(rt.Play.SelectMany(x => x.Attachments)
                .Where(c => c.Def != null && c.Def.Kind == CardType.Upgrade && g.HasTrait(c, "Tech") && !techs.Contains(c)));
            if (rt.Identity != null)
                techs.AddRange(rt.Identity.Attachments
                    .Where(c => c.Def != null && c.Def.Kind == CardType.Upgrade && g.HasTrait(c, "Tech") && !techs.Contains(c)));
            if (techs.Count == 0) { rt.Say("용도 변경: 버릴 [[기술]] 업그레이드가 없습니다."); return; }
            var p = new ChoicePrompt { Title = "용도 변경 — 버릴 업그레이드", PreviewCode = "31016", CancelLabel = "취소" };
            foreach (Card c in techs) p.Add(c.Name, c);
            int i = rt.Choose(p);
            if (i < 0 || i >= p.Options.Count) return;
            Card up = (Card)p.Options[i].Tag;
            int cost = Math.Max(0, up.Def.Cost);
            g.DiscardFromPlay(up, "용도 변경");
            rt.TryReady(rt.Identity, "준비");
            var p2 = new ChoicePrompt { Title = "용도 변경 — 능력", PreviewCode = "31016", Cancelable = false, CancelLabel = null };   // 2026-12-24 — 능력 중 하나를 반드시 고른다
            p2.Add($"저지 +{cost}");
            p2.Add($"공격 +{cost}");
            p2.Add($"방어 +{cost}");
            int k = rt.Choose(p2);
            if (k == 0) rt.Active.V192RoundThw += cost;
            else if (k == 2) rt.Active.V192RoundDef += cost;
            else rt.Active.V192RoundAtk += cost;
            rt.Say($"용도 변경: 히어로를 준비시키고 이번 라운드 능력 +{cost}");
            rt.Refresh();
        }
    }

    /// <summary>트윕 트윕!(31017) — [[웹 워리어]] 캐릭터에게 피해 1 → 적 2명까지 기절 2장.</summary>
    [CardHandler("31017", Trigger = CardTrigger.Event, Pack = "spdr")]
    public sealed class ThwipThwipHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            Game g = rt.Game;
            var chars = new List<Card>();
            if (g.HasTrait(rt.Identity, "Web-Warrior")) chars.Add(rt.Identity);
            // 웨이브5 재검사 — 캐릭터만이다(업그레이드·서포트 제외).
            chars.AddRange(rt.Play.Where(c => c.Def.Kind == CardType.Ally && g.HasTrait(c, "Web-Warrior")));
            if (chars.Count == 0) { rt.Say("트윕 트윕!: [[웹 워리어]] 캐릭터가 없습니다."); return; }
            Card ch = chars.Count == 1 ? chars[0] : rt.PickCharacter("트윕 트윕! — 피해 1", chars);
            if (ch == null) return;
            rt.Say($"트윕 트윕!: {ch.Name}에게 피해 1점");
            rt.DealDamage(ch, 1, "트윕 트윕!", true);
            for (int i = 0; i < 2 && !g.GameEnded; i++)
            {
                // 웨이브5 재검사 — 침착 적은 기절 2장이 필요해 두 번째도 놓을 수 있다.
                var avail = g.Enemies.Where(e => !e.Stunned || e.Def.Steady).ToList();
                if (avail.Count == 0) break;
                Card t = avail.Count == 1 ? avail[0] : rt.PickCharacter($"트윕 트윕! — 기절 ({i + 1}/2)", avail);   // 구간29 E7 — 후보 목록에서 직접
                if (t == null) break;
                rt.AddStatus(t, Status.Stunned, "기절");
                rt.Say($"트윕 트윕!: {Josa.Eul(t.Name)} 기절시킵니다.");
            }
            rt.Refresh();
        }
    }

    /// <summary>스파이더맨(31022) — 등장: 업그레이드 1장 준비, [[기술]]이면 1장.</summary>
    [CardHandler("31022", Trigger = CardTrigger.AllyEnter, Pack = "spdr")]
    public sealed class SpiderManAllyEnterHandler : IAllyEnterHandler
    {
        public void OnEnterPlay(CardRuntime rt, Card ally)
        {
            Game g = rt.Game;
            if (!g.AllyEnteringFromHand || g.IsTextBlanked(ally)) return;   // 웨이브5 재검사 — 손에서 플레이한 뒤만
            // v3.15.17 — 공개 과정 반응 연기(G, RRG v1.8 p.38): 이 반응이 공개 과정 중에
            //   격발되면 공개 1~4단계가 끝날 때까지 대기한다. 공개 밖이면 바로 해결한다.
            if (g.TryDeferRevealResponse("스파이더맨", "동료가 들어온 뒤", () => { ResolveEnter(rt, ally); return true; })) return;
            ResolveEnter(rt, ally);
        }

        private void ResolveEnter(CardRuntime rt, Card ally)
        {
            Game g = rt.Game;
            var ups = g.HoodControlledCards(CardType.Upgrade).Where(c => c.Exhausted).ToList();   // 구간29 A3 — 장착 업그레이드 포함
            if (ups.Count == 0) { rt.Say("스파이더맨: 준비시킬 업그레이드가 없습니다."); return; }
            var p = new ChoicePrompt { Title = "스파이더맨 — 준비시킬 업그레이드", PreviewCode = "31022", CancelLabel = "넘어간다" };
            foreach (Card c in ups) p.Add(c.Name, c);
            int i = rt.Choose(p);
            if (i < 0 || i >= p.Options.Count) return;
            Card up = (Card)p.Options[i].Tag;
            rt.TryReady(up, "준비");
            rt.Say($"스파이더맨: {Josa.QEul(up.Name)} 준비시킵니다.");
            if (g.HasTrait(up, "Tech")) { rt.Draw(1); rt.Say("스파이더맨: [[기술]] 업그레이드라 카드 1장을 뽑습니다."); }
            rt.Refresh();
        }
    }

    /// <summary>무한한 체력(31023) — 히어로를 준비시킨다.</summary>
    [CardHandler("31023", Trigger = CardTrigger.Event, Pack = "spdr")]
    public sealed class LimitlessStaminaHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            rt.TryReady(rt.Identity, "준비");
            rt.Say("무한한 체력: 히어로를 준비시킵니다.");
            rt.Refresh();
        }
    }
}
