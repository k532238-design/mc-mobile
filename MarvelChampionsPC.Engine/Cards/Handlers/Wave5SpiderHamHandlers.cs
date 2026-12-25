using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine.Cards;

namespace MarvelChampionsPC.Engine.Cards.Handlers
{
    // ══════════════════════════════════════════════════════════════════════
    // v3.4 (Wave 5 3/3) — 스파이더햄 영웅 팩(spiderham) + 팩 동봉 정의/공용 카드
    //   카드 밖 규칙(카툰 카운터·스파이더 넌센스·카툰 파워)은 Wave5Final.cs
    // ══════════════════════════════════════════════════════════════════════

    /// <summary>캡틴 아메리캣(30002) — 등장: 카툰 카운터 1 + 버린 더미의 스파이더햄 카드 1장을 덱에 섞는다.</summary>
    [CardHandler("30002", Trigger = CardTrigger.AllyEnter, Pack = "spiderham")]
    public sealed class CaptainAmericatHandler : IAllyEnterHandler
    {
        public void OnEnterPlay(CardRuntime rt, Card ally)
        {
            // v3.15.17 — 공개 과정 반응 연기(G, RRG v1.8 p.38): 이 반응이 공개 과정 중에
            //   격발되면 공개 1~4단계가 끝날 때까지 대기한다. 공개 밖이면 바로 해결한다.
            Game g = rt.Game;
            if (g.TryDeferRevealResponse("캡틴 아메리캣", "동료가 들어온 뒤", () => { ResolveEnter(rt, ally); return true; })) return;
            ResolveEnter(rt, ally);
        }

        private void ResolveEnter(CardRuntime rt, Card ally)
        {
            Game g = rt.Game;
            // 웨이브5 재검사 — 선택 반응이라 사용 여부를 먼저 묻는다(거절하면 카운터도 없다).
            var ask = new ChoicePrompt { Title = "캡틴 아메리캣", Message = "카툰 카운터 1개를 놓고 버린 더미의 스파이더햄 카드 1장을 덱에 섞을까요?", PreviewCode = "30002", CancelLabel = "넘어간다" };
            ask.Add("사용한다");
            if (rt.Choose(ask) != 0) return;
            g.W5FAddToon(1, "캡틴 아메리캣");
            var ham = rt.Discard.Where(c => c.Def.En == "Spider-Ham").ToList();   // 구간29 E2 — 제목이 Spider-Ham인 카드만
            if (ham.Count == 0) { rt.Say("캡틴 아메리캣: 버린 더미에 스파이더햄 카드가 없습니다."); return; }
            var p = new ChoicePrompt { Title = "캡틴 아메리캣", PreviewCode = "30002", CancelLabel = "넘어간다" };
            foreach (Card c in ham) p.Add(c.Name, c);
            int i = rt.Choose(p);
            if (i < 0 || i >= p.Options.Count) return;
            Card pick = (Card)p.Options[i].Tag;
            rt.Discard.Remove(pick);
            g.ResetCard(pick);
            pick.Zone = Zone.Deck;
            g.Deck.Add(pick);
            g.Shuffle(g.Deck);
            rt.Say($"캡틴 아메리캣: {Josa.QEul(pick.Name)} 덱에 섞어 넣습니다.");
            rt.Refresh();
        }
    }

    /// <summary>햄 잇 업(30003) — 저지: 카툰 카운터 1개마다 위협 1 제거.</summary>
    [CardHandler("30003", Trigger = CardTrigger.Event, Pack = "spiderham")]
    public sealed class HamItUpHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            Game g = rt.Game;
            int n = g.W5FToon;
            if (n <= 0) { rt.Say("햄 잇 업: 카툰 카운터가 없습니다."); return; }
            Card scheme = rt.PickSchemeForThreatRemoval(n);
            if (scheme == null) return;
            rt.Say($"햄 잇 업: 카툰 카운터 {n}개만큼 {scheme.Name}에서 위협 {n} 제거");
            rt.RemoveThreat(scheme, n, "햄 잇 업", true);
        }
    }

    /// <summary>속아 넘어감(30004) — 카툰 카운터 1 제거 → 하수인 피해 5 또는 부가 음모 위협 5.</summary>
    [CardHandler("30004", Trigger = CardTrigger.Event, Pack = "spiderham")]
    public sealed class HogwashedHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            Game g = rt.Game;
            if (g.W5FToon <= 0) { rt.Say("속아 넘어감: 카툰 카운터가 없습니다."); return; }
            // 웨이브5 재검사 — 대상을 먼저 확정하고 카운터를 낸다(대상이 없으면 카운터만 날아갔다).
            //   위협 제거는 저지 능력이 아니므로 viaHeroThwart=false.
            var p = new ChoicePrompt { Title = "속아 넘어감", PreviewCode = "30004", CancelLabel = "취소" };
            if (g.Minions.Count > 0) p.Add("하수인 하나에게 피해 5", "minion");
            if (g.VisibleSideSchemes().Count > 0) p.Add("부가 음모 하나에서 위협 5 제거", "scheme"); // 구간11 재검수 B: 3B 제외
            if (p.Options.Count == 0) { rt.Say("속아 넘어감: 대상이 없습니다."); return; }
            int i = rt.Choose(p);
            if (i < 0 || i >= p.Options.Count) return;
            if ((string)p.Options[i].Tag == "minion")
            {
                Card m = g.Minions.Count == 1 ? g.Minions[0] : rt.PickEnemy("속아 넘어감 — 하수인", false, true, true);
                if (m == null) return;
                g.W5FSpendToon(1, "속아 넘어감");
                rt.Say($"속아 넘어감: {m.Name}에게 피해 5점");
                rt.DealDamage(m, 5, "속아 넘어감", true);
            }
            else
            {
                var sideSchemes = g.VisibleSideSchemes();
                Card s = sideSchemes.Count == 1 ? sideSchemes[0] : g.PickSchemeList("속아 넘어감 — 부가 음모", sideSchemes);
                if (s == null) return;
                g.W5FSpendToon(1, "속아 넘어감");
                rt.Say($"속아 넘어감: {s.Name}에서 위협 5 제거");
                rt.RemoveThreat(s, 5, "속아 넘어감", false);
            }
            rt.Refresh();
        }
    }

    /// <summary>심술궂은 돼지(30006) — 빌런이 공격, 카드 3장.</summary>
    [CardHandler("30006", Trigger = CardTrigger.Event, Pack = "spiderham")]
    public sealed class PetulantPigHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            Game g = rt.Game;
            rt.Say("심술궂은 돼지: 빌런에게 혀를 내밀어 놀립니다. 빌런이 공격합니다.");
            if (g.Villain != null) g.VillainAttacks("심술궂은 돼지");
            if (!g.GameEnded) rt.Draw(3);
        }
    }

    /// <summary>스윙 웹 피그(30007) — 공격: 피해 6 + 혼란.</summary>
    [CardHandler("30007", Trigger = CardTrigger.Event, Pack = "spiderham")]
    public sealed class SwingingWebPigHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            Game g = rt.Game;
            Card target = rt.PickEnemy("스윙 웹 피그 — 피해 6", true, true, false);
            if (target == null) { rt.Say("스윙 웹 피그: 대상이 없습니다."); return; }
            rt.Say($"스윙 웹 피그: {target.Name}에게 피해 6점");
            rt.Animate(AnimKind.HeroStrike, target.Uid, "6");
            rt.Pause(220);
            rt.StrikeAndRetaliate(rt.Identity, target, 6, "스윙 웹 피그", true);
            if (!g.GameEnded && g.EnemyAsSameCharacter(target) != null)
            {
                rt.AddStatus(target, Status.Confused, "혼란");
                rt.Say($"스윙 웹 피그: {Josa.Eul(target.Name)} 혼란시킵니다.");
            }
        }
    }

    /// <summary>데일리 비글(30008) — 일상 행동: 소진 → 카툰 카운터 1.</summary>
    [CardHandler("30008", Trigger = CardTrigger.Activate, Pack = "spiderham")]
    public sealed class DailyBeagleHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card)
        {
            if (rt.Form != Form.AlterEgo) { rt.Say("데일리 비글: 일상 형태에서만 사용할 수 있습니다."); rt.Sound(SoundKind.Deny); return; }
            if (card.Exhausted) { rt.Say("데일리 비글: 이미 소진되었습니다."); rt.Sound(SoundKind.Deny); return; }
            card.Exhausted = true;
            rt.Game.W5FAddToon(1, "데일리 비글");
            rt.Refresh();
        }
    }

    /// <summary>유기 거미줄(30011) — 발동: 소진 + 카툰 카운터 1 → 준비 + 이번 페이즈 [[비행]].</summary>
    [CardHandler("30011", Trigger = CardTrigger.Activate, Pack = "spiderham")]
    public sealed class OrganicWebbingHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card)
        {
            Game g = rt.Game;
            if (rt.Form != Form.Hero) { rt.Say("유기 거미줄: 히어로 형태에서만 사용할 수 있습니다."); rt.Sound(SoundKind.Deny); return; }
            if (card.Exhausted) { rt.Say("유기 거미줄: 이미 소진되었습니다."); rt.Sound(SoundKind.Deny); return; }
            if (g.W5FToon <= 0) { rt.Say("유기 거미줄: 카툰 카운터가 없습니다."); rt.Sound(SoundKind.Bad); return; }
            card.Exhausted = true;
            g.W5FSpendToon(1, "유기 거미줄");
            rt.TryReady(rt.Identity, "준비");
            rt.AerialTemp = true;
            rt.Say("유기 거미줄: 스파이더햄을 준비시키고 이번 페이즈 [[비행]]을 얻습니다.");
            rt.Refresh();
        }
    }

    /// <summary>사악한 함정(30025) — 격파: 그린 고블러가 격파한 플레이어를 공격 / 없으면 찾아서 교전.</summary>
    [CardHandler("30025", Trigger = CardTrigger.SideSchemeDefeat, Pack = "spiderham")]
    public sealed class NefariousTrapHandler : ISideSchemeDefeatHandler
    {
        public void OnSideSchemeDefeated(CardRuntime rt, Card scheme)
        {
            Game g = rt.Game;
            // 웨이브5 재검사 — 공격 대상은 격파한 플레이어(Active가 아닐 수 있다)이고,
            //   카드 효과 공격이라 소진 상태여도 공격한다(activation=false).
            PlayerState defeater = g.LastSchemeDefeatCredit ?? g.Active;
            Card gobbler = g.Minions.FirstOrDefault(m => m.Def.Code == "30026");
            if (gobbler == null)
            {
                // 구간29 P1 — 없으면 탐색·등장으로 대체하고, 등장한 고블러는 공격하지 않는다.
                gobbler = g.W5FPutMinionFromEncounter("30026", defeater, "사악한 함정");
                if (gobbler == null) rt.Say("사악한 함정: 그린 고블러를 찾지 못했습니다.");
                rt.Refresh();
                return;
            }
            rt.Say("사악한 함정: 그린 고블러가 이 음모를 격파한 플레이어를 공격합니다.");
            if (g.Minions.Contains(gobbler))
                using (g.As(defeater)) g.MinionAttack(gobbler, false, false);
            rt.Refresh();
        }
    }

    /// <summary>그린 고블러(30026) — 교전 뒤 조종하는 카드 각각에서 모든 카운터 제거.</summary>
    [CardHandler("30026", Trigger = CardTrigger.MinionEnter, Pack = "spiderham")]
    public sealed class GreenGobblerHandler : IMinionEnterHandler
    {
        public void OnMinionEnter(CardRuntime rt, Card minion)
        {
            Game g = rt.Game;
            // 웨이브5 재검사 — "당신이 조종하는 카드"는 교전한 플레이어 기준이고,
            //   아이덴티티·동료에 장착된 카드의 카운터도 포함한다.
            PlayerState engaged = minion.EngagedWith ?? g.Active;
            int removed = 0;
            using (g.As(engaged))
            {
                var cards = new List<Card> { g.Identity };
                cards.AddRange(g.Identity.Attachments);
                foreach (Card c in g.Play.ToList()) { cards.Add(c); cards.AddRange(c.Attachments); }
                foreach (Card c in cards)
                    if (c.Counters > 0) { removed += c.Counters; c.Counters = 0; }
            }
            rt.Say($"그린 고블러: 조종하는 카드 각각에서 모든 카운터를 제거합니다. (총 {removed}개)");
            rt.Refresh();
        }
    }

    /// <summary>고블러 글라이더(30027) — 그린 고블러에게 장착, 없으면 하수인 하나에게. 장착 하수인 [[비행]].</summary>
    [CardHandler("30027", Trigger = CardTrigger.Attach, Pack = "spiderham")]
    public sealed class GobblerGliderHandler : IAttachHandler
    {
        public bool Attach(CardRuntime rt, Card attachment)
        {
            Game g = rt.Game;
            Card host = g.Minions.FirstOrDefault(m => m.Def.Code == "30026");
            if (host == null) host = g.Minions.Count > 0 ? (g.Minions.Count == 1 ? g.Minions[0] : g.PickEnemy("고블러 글라이더 — 하수인", false, true, true, null, true)) : null;   // 2026-12-24 — 취소 불가(사용자 결정)
            if (host == null) { rt.Say("고블러 글라이더: 장착할 하수인이 없습니다."); return false; }
            attachment.Zone = Zone.Play;
            attachment.Host = host;
            host.Attachments.Add(attachment);
            rt.Say($"고블러 글라이더: {host.Name}에게 장착합니다. ([[비행]])");
            // v3.13 — 인쇄 쇄도(c.Def.Surge)는 조우 공개 때 한 번만 처리한다(중복 호출 제거).
            rt.Refresh();
            return true;
        }
    }

    /// <summary>"이걸 먹어 봐!"(30028) — 피해 2 + 혼란, 이미 혼란이면 쇄도.</summary>
    [CardHandler("30028", Trigger = CardTrigger.Treachery, Pack = "spiderham")]
    public sealed class FeastOnThisHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery)
        {
            Game g = rt.Game;
            bool already = rt.Identity.Confused;
            rt.Say("\"이걸 먹어 봐!\": 피해 2점을 받고 혼란 상태가 됩니다.");
            rt.DealDamage(rt.Identity, 2, "\"이걸 먹어 봐!\"", true);
            if (g.GameEnded) return;
            rt.AddStatus(rt.Identity, Status.Confused, "혼란");
            if (already) g.Surge("\"이걸 먹어 봐!\"");
            rt.Refresh();
        }
    }

    // ─────────────────────────────────────────────── 팩 동봉 정의/공용

    /// <summary>스파이더맨(30013) — 등장: [[웹 워리어]] 카드 1장마다 음모 하나에서 위협 1 제거.</summary>
    [CardHandler("30013", Trigger = CardTrigger.AllyEnter, Pack = "spiderham")]
    public sealed class SpiderManWebAllyEnterHandler : IAllyEnterHandler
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
            int n = g.SmWebWarriorCount();
            if (n <= 0) return;
            // 웨이브5 재검사 — 선택 반응이라 사용 여부를 묻는다.
            var ask = new ChoicePrompt { Title = "스파이더맨", Message = $"[[웹 워리어]] 카드 {n}장만큼 음모 하나에서 위협 {n}을 제거할까요?", PreviewCode = "30013", CancelLabel = "넘어간다" };
            ask.Add("사용한다");
            if (rt.Choose(ask) != 0) return;
            // 구간5B — 저지 분류가 아닌 직접 제거다(순찰·제모에 막히지 않음).
            // 위협 제거 차단 음모는 후보에서 제외한다.
            Card scheme = g.PickSchemeForThreatRemoval(n, false);
            if (scheme == null) return;
            rt.Say($"스파이더맨: [[웹 워리어]] 카드 {n}장만큼 {scheme.Name}에서 위협 {n} 제거");
            rt.RemoveThreat(scheme, n, "스파이더맨", false);
        }
    }

    /// <summary>균형 맞추기(30014) — 부가 음모 각각에서 위협 1 제거, 격파한 음모 1장마다 빌런 피해 1.</summary>
    [CardHandler("30014", Trigger = CardTrigger.Event, Pack = "spiderham")]
    public sealed class EvenTheOddsHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            Game g = rt.Game;
            var targets = g.VisibleSideSchemes(); // 구간11 재검수 B: 각 부가 음모(3B 제외)
            if (targets.Count == 0) { rt.Say("균형 맞추기: 부가 음모가 없습니다."); return; }
            var cleared = new List<Card>();
            foreach (Card s in targets)
            {
                if (rt.GameEnded) break;
                int n = 1 * g.PlayerCount;
                rt.Say($"균형 맞추기: {s.Name}에서 위협 {n} 제거");
                int before = s.Threat;
                rt.RemoveThreat(s, n, "균형 맞추기", true);
                if (before <= n && !g.SideSchemes.Contains(s)) cleared.Add(s);
            }
            if (g.Villain != null && cleared.Count > 0)
            {
                // v3.7 (0-16) — 다중 빌런 전투에서는 빌런을 골라 때린다.
                Card balTarget = g.PickVillainForEffect("균형 맞추기 — 대상 빌런");
                rt.Say($"균형 맞추기: 격파한 부가 음모 {cleared.Count}장만큼 빌런에게 피해 {cleared.Count}");
                if (balTarget != null) rt.DealDamage(balTarget, cleared.Count, "균형 맞추기", true);
            }
            rt.Refresh();
        }
    }

    /// <summary>큰 힘에는 큰 책임이 따른다(30015) — 위협 대신 피해를 받는다.</summary>
    [CardHandler("30015", Trigger = CardTrigger.Event, Pack = "spiderham")]
    public sealed class GreatResponsibilityHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            rt.Say("큰 힘에는 큰 책임이 따른다: 난입으로 위협 대신 피해를 받습니다.");
        }
    }

    /// <summary>어느 쪽이든(30017) — 조우 덱에서 부가 음모 1장 공개, 카드 3장.</summary>
    [CardHandler("30017", Trigger = CardTrigger.Event, Pack = "spiderham")]
    public sealed class OneWayOrAnotherHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            Game g = rt.Game;
            // 웨이브5 재검사 — 재판본 22015와 동일하게: 탐색해 골라 공개하고 섞은 뒤 뽑는다.
            var schemes = g.EncounterDeck.Where(c => c.Def != null && c.Def.Kind == CardType.SideScheme).ToList();
            if (schemes.Count == 0) { rt.Say("어느 쪽이든: 조우 덱에 부가 음모가 없어 카드를 뽑지 않습니다."); g.Shuffle(g.EncounterDeck); return; }
            Card found = schemes[0];
            if (schemes.Count > 1)
            {
                var sp = new ChoicePrompt { Title = "어느 쪽이든 — 공개할 부가 음모", PreviewCode = "30017", Cancelable = false };
                foreach (Card sc in schemes) sp.Add(sc.Name, sc);
                int si = rt.Choose(sp);
                if (si >= 0 && si < sp.Options.Count) found = (Card)sp.Options[si].Tag;
            }
            g.EncounterDeck.Remove(found);
            rt.Say($"어느 쪽이든: 조우 덱에서 {Josa.QEul(found.Name)} 찾아 공개합니다.");
            g.PutSideScheme(found, "어느 쪽이든");
            g.Shuffle(g.EncounterDeck);
            if (!g.GameEnded) rt.Draw(3);
        }
    }

    /// <summary>미행(30018) — 장착 부가 음모가 격파될 때 적 하나에게 피해 4. (격파 훅은 Engine)</summary>
    [CardHandler("30018", Trigger = CardTrigger.Attach, Pack = "spiderham")]
    public sealed class FollowedAttachHandler : IAttachHandler
    {
        public bool Attach(CardRuntime rt, Card attachment)
        {
            rt.Say("미행: 부가 음모에 장착합니다.");
            return false;
        }
    }

    /// <summary>감시(30019) — 저지로 위협이 제거될 때 버리고 다른 음모에서 같은 양 제거.</summary>
    [CardHandler("30019", Trigger = CardTrigger.Attach, Pack = "spiderham")]
    public sealed class OverwatchAttachHandler : IAttachHandler
    {
        public bool Attach(CardRuntime rt, Card attachment)
        {
            rt.Say("감시: 음모에 장착합니다.");
            return false;
        }
    }

    /// <summary>스칼렛 스파이더(30020) — 등장 안내(난입은 수동).</summary>
    [CardHandler("30020", Trigger = CardTrigger.AllyEnter, Pack = "spiderham")]
    public sealed class ScarletSpiderHandler : IAllyEnterHandler
    {
        public void OnEnterPlay(CardRuntime rt, Card ally)
        {
            rt.Say("스칼렛 스파이더: 조우 카드를 공개하려 할 때 종류를 외워 그 카드를 보고, 맞으면 피해 1을 받고 1장 뽑습니다.");
        }
    }

    /// <summary>팀 빌딩 훈련(30022) — 발동: 소진 → 히어로와 같은 특성의 손패 카드 1장을 비용 -1로 플레이.</summary>
    [CardHandler("30022", Trigger = CardTrigger.Activate, Pack = "spiderham")]
    [CardHandler("46021", Trigger = CardTrigger.Activate)]   // Wave 8 — 팀 빌딩 훈련 재판
    public sealed class TeamBuildingExerciseHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card)
        {
            Game g = rt.Game;
            // 웨이브5 재검사 — 히어로 행동이고, 재판본 12024와 동일하게 그 자리에서
            //   비용 -1로 플레이한다(할인만 걸어 두면 다른 카드에 새어 나갔다).
            if (rt.Form != Form.Hero) { rt.Say("팀 빌딩 훈련: 히어로 형태에서만 사용할 수 있습니다."); rt.Sound(SoundKind.Deny); return; }
            if (card.Exhausted) { rt.Say("팀 빌딩 훈련: 이미 소진되었습니다."); rt.Sound(SoundKind.Deny); return; }
            var cand = g.Hand.Where(c => g.SharesTraitWithHero(c)).ToList();
            if (cand.Count == 0) { rt.Say("팀 빌딩 훈련: 히어로와 같은 특성을 가진 손패 카드가 없습니다."); return; }
            Card pick = cand.Count == 1 ? cand[0] : rt.PickCharacter("팀 빌딩 훈련 — 플레이할 카드", cand);
            if (pick == null) return;
            card.Exhausted = true;
            int saved = g.HelicarrierBonus;
            g.HelicarrierBonus = saved + 1;
            rt.Say($"팀 빌딩 훈련: '{pick.Name}'의 비용을 1 줄여 플레이합니다.");
            g.PlayCard(pick);
            // UX 2차 섹션 5 — 성사 시 기존 보너스(saved)도 이 카드에 소모됐으므로 되살리지 않는다.
            // 구간12 재검수 — 재판 12024와 동일하게, 해결 과정에서 새로 생긴 보너스는 지우지 않는다.
            if (g.Hand.Contains(pick))
            {
                g.HelicarrierBonus = saved + Math.Max(0, g.HelicarrierBonus - (saved + 1));
                card.Exhausted = false;
            }
            else if (g.HelicarrierBonus >= saved + 1) g.HelicarrierBonus -= saved + 1;
            rt.Refresh();
        }
    }

    /// <summary>생명과 운명의 거미줄(30023) — [[웹 워리어]] 동료가 떠난 뒤 플레이어 1명 1장.</summary>
    [CardHandler("30023", Trigger = CardTrigger.Activate, Pack = "spiderham")]
    public sealed class WebOfLifeHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card)
        {
        }
    }

    /// <summary>위대한 거미줄의 전사(30029) — 장착 캐릭터 [[웹 워리어]] + 동료가 떠나면 공격 +1.</summary>
    [CardHandler("30029", Trigger = CardTrigger.Attach, Pack = "spiderham")]
    public sealed class WarriorOfTheGreatWebHandler : IAttachHandler
    {
        public bool Attach(CardRuntime rt, Card attachment)
        {
            rt.Say("위대한 거미줄의 전사: 이름에 \"스파이더\"가 들어간 캐릭터에게 장착합니다. ([[웹 워리어]])");
            return false;
        }
    }
}
