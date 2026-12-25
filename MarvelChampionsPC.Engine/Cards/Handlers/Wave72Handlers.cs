using System;
using System.Collections.Generic;
using System.Linq;

namespace MarvelChampionsPC.Engine.Cards.Handlers
{
    // ════════════════════════════════════════════════════════════════════════
    //  v3.16.1 — 넥스트 에볼루션 (Wave 7-2) · 시나리오 5종 · 모듈러 6종 · 캠페인
    //  규칙 본체는 Wave72Scenarios.cs · Wave72Cards.cs · Wave72Campaign.cs 의 W72* 헬퍼가 갖고,
    //  핸들러는 그 입구만 부른다.
    // ════════════════════════════════════════════════════════════════════════

    // ── 장착

    [CardHandler("40082", Trigger = CardTrigger.Attach)]
    [CardHandler("40083", Trigger = CardTrigger.Attach)]
    [CardHandler("40090", Trigger = CardTrigger.Attach)]
    [CardHandler("40091", Trigger = CardTrigger.Attach)]
    [CardHandler("40092", Trigger = CardTrigger.Attach)]
    [CardHandler("40106", Trigger = CardTrigger.Attach)]
    [CardHandler("40107", Trigger = CardTrigger.Attach)]
    [CardHandler("40122a", Trigger = CardTrigger.Attach)]
    [CardHandler("40122b", Trigger = CardTrigger.Attach)]
    [CardHandler("40123", Trigger = CardTrigger.Attach)]
    [CardHandler("40144", Trigger = CardTrigger.Attach)]
    [CardHandler("40151", Trigger = CardTrigger.Attach)]
    [CardHandler("40152", Trigger = CardTrigger.Attach)]
    [CardHandler("40153", Trigger = CardTrigger.Attach)]
    [CardHandler("40155", Trigger = CardTrigger.Attach)]
    [CardHandler("40156", Trigger = CardTrigger.Attach)]
    [CardHandler("40157", Trigger = CardTrigger.Attach)]
    [CardHandler("40159", Trigger = CardTrigger.Attach)]
    [CardHandler("40169", Trigger = CardTrigger.Attach)]
    [CardHandler("40170", Trigger = CardTrigger.Attach)]
    [CardHandler("40171", Trigger = CardTrigger.Attach)]
    [CardHandler("40172", Trigger = CardTrigger.Attach)]
    [CardHandler("40173", Trigger = CardTrigger.Attach)]
    public sealed class W72AttachHandler : IAttachHandler
    {
        public bool Attach(CardRuntime rt, Card attachment) { return rt.Game.W72Attach(attachment); }
    }

    // ── 빌런 공개 (저거너트 · 스트라이프)

    [CardHandler("40118", Trigger = CardTrigger.VillainReveal)]
    [CardHandler("40119", Trigger = CardTrigger.VillainReveal)]
    [CardHandler("40120", Trigger = CardTrigger.VillainReveal)]
    public sealed class W72JuggernautRevealHandler : IVillainRevealHandler
    {
        public void OnVillainRevealed(CardRuntime rt, Card villain, List<string> extras)
        {
            Game g = rt.Game;
            // 웨이브7 검수 B — 전문가 2인에서는 플레이어마다 호출돼 두 번 발동했다. 빌런당 1회만.
            if (!g.W72JuggernautRevealOnce(villain)) return;
            // 웨이브7 검수 B — III(40120) 공개 효과에는 모멘텀이 없다(기세 공개로 +1).
            if (villain.Def.Code != "40120") g.W72AddMomentum(1, villain.Def.Ko + " 공개");
            bool exposed = villain.Attachments.Any(a => a.Def != null && a.Def.Code == "40122b");
            if (exposed) g.W72FlipHelmet(false);
            else g.W72Tough(villain, villain.Def.Ko);
            if (villain.Def.Code == "40120")
            {
                Card steam = g.EncounterDeck.Concat(g.EncounterDiscard)
                    .FirstOrDefault(c => c.Def != null && c.Def.Code == "40123");
                if (steam != null)
                {
                    g.EncounterDeck.Remove(steam);
                    g.EncounterDiscard.Remove(steam);
                    if (!villain.Attachments.Contains(steam))
                    {
                        // 구간39 E2 — 장착+모멘텀 1개는 기세 공개 효과(W72Attach)가 맡는다.
                        g.Say("저거너트 (III): '기세'을 찾아 공개합니다.");
                        g.W72Attach(steam);
                    }
                }
                g.Shuffle(g.EncounterDeck);
            }
        }
    }

    // ── 빌런 공개 (웨이브7 검수 C: 시니스터 II·III · 스트라이프 II)

    [CardHandler("40137", Trigger = CardTrigger.VillainReveal)]
    [CardHandler("40138", Trigger = CardTrigger.VillainReveal)]
    [CardHandler("40164", Trigger = CardTrigger.VillainReveal)]
    public sealed class W72RangeVillainRevealHandler : IVillainRevealHandler
    {
        public void OnVillainRevealed(CardRuntime rt, Card villain, List<string> extras)
        {
            Game g = rt.Game;
            // 구간39 E8·E9 — 인원수·각 플레이어를 스스로 처리하므로 빌런당 1회만.
            if (!g.W72RangeRevealOnce(villain)) return;
            if (villain.Def.Code == "40137" || villain.Def.Code == "40138")
            {
                int per = villain.Def.Code == "40137"
                    ? (g.W72SuperpowerCount < 2 ? 2 : 1)
                    : (g.W72SuperpowerCount < 2 ? 3 : 2);
                int threat = per * rt.PlayerCount;
                g.Say($"{villain.Name} 공개: 초능력 장착 {g.W72SuperpowerCount}장 — 메인 음모에 위협 {threat}을 놓습니다.");
                g.PlaceThreat(g.MainScheme, threat, villain.Def.Ko, false);
                return;
            }
            // 40164 스트라이프 (II): 각 플레이어가 사이오닉 장착이 버려질 때까지 버리고 공개.
            foreach (PlayerState pl in g.PlayersInPlayerOrder())
            {
                if (pl.Defeated || g.GameEnded) continue;
                // 전수 검사 — 가드 200까지 재셔플해 다시 뒤지던 것을 공용
                // DiscardEncounterUntil(지금 덱 한 바퀴)로 교체한다.
                Card found = g.DiscardEncounterUntil(
                    d => d.Def.Kind == CardType.Attachment && g.HasTrait(d, "Psionic"),
                    "스트라이프 (II)");
                if (found != null)
                {
                    using (g.As(pl))
                    {
                        g.Say($"스트라이프 (II): {Josa.Iga(pl.Label)} {Josa.QEul(found.Name)} 공개합니다.");
                        g.ResolveEncounter(found);
                    }
                }
            }
        }
    }

    // ── 하수인 등장

    [CardHandler("40115", Trigger = CardTrigger.MinionEnter)]
    [CardHandler("40132", Trigger = CardTrigger.MinionEnter)]
    [CardHandler("40133", Trigger = CardTrigger.MinionEnter)]
    [CardHandler("40180", Trigger = CardTrigger.MinionEnter)]
    [CardHandler("40182", Trigger = CardTrigger.MinionEnter)]
    [CardHandler("40183", Trigger = CardTrigger.MinionEnter)]
    [CardHandler("40198", Trigger = CardTrigger.MinionEnter)]
    [CardHandler("40200", Trigger = CardTrigger.MinionEnter)]
    [CardHandler("40201", Trigger = CardTrigger.MinionEnter)]
    public sealed class W72MinionEnterHandler : IMinionEnterHandler
    {
        public void OnMinionEnter(CardRuntime rt, Card minion)
        {
            if (!rt.IsRevealed) return;
            Game g = rt.Game;
            string n = minion.Name;
            switch (minion.Def.Code)
            {
                case "40115":   // 러커스 — 조종하는 각 캐릭터 기절
                    foreach (Card c in rt.Active.Play.Where(x => x.Def != null && x.Def.Kind == CardType.Ally).ToList())
                        g.W72Stun(c, n);
                    g.W72Stun(rt.Identity, n);
                    break;
                case "40132":   // 블랙 톰 캐시디 — 기어드는 버드나무 찾기
                    {
                        Card willow = g.EncounterDeck.Concat(g.EncounterDiscard)
                            .FirstOrDefault(c => c.Def != null && c.Def.Code == "40133");
                        if (willow != null)
                        {
                            g.EncounterDeck.Remove(willow);
                            g.EncounterDiscard.Remove(willow);
                            willow.EngagedWith = rt.Active;
                            g.PutMinion(willow, false);
                            g.Say($"{n}: '기어드는 버드나무'를 찾아 교전 상태로 놓습니다.");
                        }
                        g.Shuffle(g.EncounterDeck);
                        break;
                    }
                case "40133":   // 기어드는 버드나무 — 돈 벌기(40134)가 있으면 쇄도
                    if (g.W72WillowSurge(minion)) g.Surge(n);
                    break;
                case "40180":   // 스트로브
                    {
                        var ask = new ChoicePrompt { Title = n, Message = "고르세요.", Cancelable = false };
                        ask.Add("내 캐릭터를 모두 기절시킨다");
                        ask.Add("내 캐릭터에게 피해 1점씩");
                        if (g.Choose(ask) == 0)
                        {
                            g.W72Stun(rt.Identity, n);
                            foreach (Card c in rt.Active.Play.Where(x => x.Def != null && x.Def.Kind == CardType.Ally).ToList())
                                g.W72Stun(c, n);
                        }
                        else
                        {
                            g.DealDamage(rt.Identity, 1, false, n);
                            foreach (Card c in rt.Active.Play.Where(x => x.Def != null && x.Def.Kind == CardType.Ally).ToList())
                                g.DealDamage(c, 1, false, n);
                        }
                        break;
                    }
                case "40182":   // 썸벨리나
                    g.W72ReturnOwnCard(true, true, n);
                    break;
                case "40183":   // 와일드사이드
                    {
                        bool hasSupport = rt.Active.Play.Any(x => x.Def != null && x.Def.Kind == CardType.Support);
                        var ask = new ChoicePrompt { Title = n, Message = "고르세요.", Cancelable = false };
                        ask.Add("와일드사이드가 나를 공격한다");
                        ask.Add(hasSupport ? "가장 비용 높은 서포트를 손으로" : "되돌릴 서포트가 없다");
                        if (!hasSupport || g.Choose(ask) == 0) g.MinionAttack(minion, false, false, 0, true);
                        else g.W72ReturnOwnCard(false, true, n, true);
                        break;
                    }
                case "40198":   // 레이디 마스터마인드
                    {
                        int cost = rt.Active.Hand.Where(c => c.Def != null && c.Def.Kind == CardType.Event)
                                         .Select(c => c.Def.Cost).DefaultIfEmpty(0).Max();
                        if (cost > 0) g.DealDamage(rt.Identity, cost, false, n);
                        break;
                    }
                case "40200":   // 스크램블러
                    g.W72DiscardOwnCard(true, false, n, true);   // 웨이브7 검수 — 조종하는 업그레이드 중 골라 버린다(최저 비용 강제 아님)
                    break;
                case "40201":   // 배니셔
                    g.W72ReturnOwnCard(false, true, n, true);   // 웨이브7 검수 — 서포트 중 가장 비용 높은 카드만
                    break;
            }
        }
    }

    // ── 하수인 격파

    [CardHandler("40174", Trigger = CardTrigger.MinionDefeat)]
    [CardHandler("40199", Trigger = CardTrigger.MinionDefeat)]
    public sealed class W72MinionDefeatHandler : IMinionDefeatHandler
    {
        public void OnMinionDefeated(CardRuntime rt, Card minion)
        {
            if (rt.GameEnded) return;
            Game g = rt.Game;
            switch (minion.Def.Code)
            {
                case "40174":   // 제로
                    {
                        int best = g.W72MostCommonTypeCount(rt.Active);
                        if (best < 3)
                        {
                            // 봇 검수(2026-12-15) — 격파 라우팅이 먼저 조우 버린 더미에 넣으므로
                            // 빼지 않고 조우 덱에 넣으면 복제된다(맬리스·스팟과 같은 처리).
                            g.EncounterDiscard.Remove(minion);
                            if (!g.EncounterDeck.Contains(minion)) g.EncounterDeck.Add(minion);
                            minion.Zone = Zone.EncounterDeck;
                            g.Shuffle(g.EncounterDeck);
                            g.Say("제로: 같은 종류 카드 3장 미만 — 조우 덱에 섞습니다.");
                        }
                        break;
                    }
                case "40199":   // 맬리스 — 사이오닉이 아닌 가장 비용 높은 동료에게 장착
                    {
                        // 웨이브7 검수 — 전에는 장착만 하고 동료가 그대로 동료로 남았다.
                        // 원문대로 조종자와 교전하는 [[빙의된]] 하수인으로 취급한다(특성 제외 본문 무효,
                        // 암약 = 인쇄 저지, 결과 피해 없음 — V35TurnAllyIntoMinion + AsMinion 경로).
                        var pool = g.AllPlay.Where(c => c.Def != null && c.Def.Kind == CardType.Ally &&
                                                          !c.AsMinion && !g.HasTrait(c, "Psionic")).ToList();
                        if (pool.Count > 0)
                        {
                            int best = pool.Max(c => c.Def.Cost);
                            var cand = pool.Where(c => c.Def.Cost == best).ToList();
                            Card host = cand.Count == 1 ? cand[0] : null;
                            if (cand.Count > 1)
                            {
                                var ask = new ChoicePrompt { Title = "맬리스", Message = "맬리스가 장착될 동료를 고르세요. (가장 비용 높은 동료 중)", Cancelable = false };
                                foreach (Card c in cand) ask.Add(c.Name + " (비용 " + c.Def.Cost + ")", c);
                                int idx = g.Choose(ask);
                                host = idx >= 0 && idx < cand.Count ? cand[idx] : cand[0];
                            }
                            PlayerState controller = g.ControllerOf(host) ?? rt.Active;
                            g.EncounterDiscard.Remove(minion);
                            g.V35TurnAllyIntoMinion(host, minion, "Possessed", controller, "맬리스");
                        }
                        break;
                    }
            }
        }
    }

    // ── 부가 음모 등장

    [CardHandler("40084", Trigger = CardTrigger.SideSchemeEnter)]
    [CardHandler("40085", Trigger = CardTrigger.SideSchemeEnter)]
    [CardHandler("40086", Trigger = CardTrigger.SideSchemeEnter)]
    [CardHandler("40087", Trigger = CardTrigger.SideSchemeEnter)]
    [CardHandler("40101", Trigger = CardTrigger.SideSchemeEnter)]
    [CardHandler("40117", Trigger = CardTrigger.SideSchemeEnter)]
    [CardHandler("40131", Trigger = CardTrigger.SideSchemeEnter)]
    [CardHandler("40175", Trigger = CardTrigger.SideSchemeEnter)]
    [CardHandler("40176", Trigger = CardTrigger.SideSchemeEnter)]
    [CardHandler("40189", Trigger = CardTrigger.SideSchemeEnter)]
    public sealed class W72SideSchemeEnterHandler : ISideSchemeEnterHandler
    {
        public void OnSideSchemeEnter(CardRuntime rt, Card scheme)
        {
            if (!rt.IsRevealed) return;
            Game g = rt.Game;
            string n = scheme.Name;
            switch (scheme.Def.Code)
            {
                case "40084": case "40085": case "40086": case "40087":
                    {
                        int routed = g.W72VillainsUnderRouted;
                        if (routed > 0)
                        {
                            int add = routed * rt.PlayerCount;
                            g.PlaceThreat(scheme, add, n, false);
                            g.Say($"{n}: '패주' 아래 빌런 {routed}명 → 위협 +{add}");
                        }
                        break;
                    }
                case "40101":
                    {
                        // 웨이브7 검수 B — "플레이 영역의 캐릭터"라 다른 플레이어 아이덴티티와 적도 센다.
                        bool TraitHit(Card c) => c != null && c.Def != null &&
                            (g.HasTrait(c, "Mutant") || g.HasTrait(c, "X-Factor") ||
                             g.HasTrait(c, "X-Force") || g.HasTrait(c, "X-Men"));
                        // 구간38 E5 — "캐릭터"만 센다(서포트·업그레이드 제외). 아이덴티티·적은 아래에서 따로 센다.
                        int count = g.AllPlay.Count(c => c.Def != null && c.Def.Kind == CardType.Ally && TraitHit(c))
                            + g.Players.Count(pl => TraitHit(pl.Identity))
                            + g.Enemies.Count(TraitHit);
                        if (count > 0) { g.PlaceThreat(scheme, count, n, false); g.Say($"{n}: 특성 캐릭터 {count}명 → 위협 +{count}"); }
                        break;
                    }
                case "40117":
                    {
                        int threat = 0;
                        foreach (Card m in g.Minions.ToList()) threat += g.HasTrait(m, "Nasty Boy") ? 2 : 1;
                        if (threat > 0) { g.PlaceThreat(scheme, threat, n, false); g.Say($"{n}: 하수인 → 위협 +{threat}"); }
                        Card found = g.EncounterDeck.Concat(g.EncounterDiscard)
                            .FirstOrDefault(c => c.Def != null && c.Def.Kind == CardType.Minion && g.HasTrait(c, "Nasty Boy"));
                        if (found != null)
                        {
                            g.EncounterDeck.Remove(found);
                            g.EncounterDiscard.Remove(found);
                            g.ResolveEncounter(found);
                        }
                        g.Shuffle(g.EncounterDeck);
                        break;
                    }
                case "40131":   // 붙잡힌 호프 — 호프 소진 (준비 불가는 W72CannotReady)
                    if (g.W72HopeAlive && !g.W72Hope.Exhausted)
                    {
                        g.W72Hope.Exhausted = true;
                        g.Say($"{n}: 호프 서머스를 소진합니다.");
                    }
                    break;
                case "40175":   // 대뇌 소거 공개 — 업그레이드/서포트 1장 소유자 손으로
                    g.W72ReturnAnyOwnCard(n);
                    break;
                case "40176":   // 텔레파시 위장 — 각 플레이어가 자기 손패 기준으로 위협
                    foreach (PlayerState pl in g.PlayersInPlayerOrder())
                    {
                        if (pl.Defeated) continue;
                        int x = g.W72MostCommonTypeCount(pl);
                        if (x > 0) g.PlaceThreat(scheme, x, n, false);
                        g.Say($"{n}: {pl.Label} — 가장 많은 종류 {x}장 → 위협 {x}");
                    }
                    break;
                case "40189":   // 뮤턴트 반란 — MLF 캐릭터(빌런·하수인·동료)마다 위협 2, 각 하수인 강인함
                    {
                        int chars = g.Enemies.Count(c => c.Def != null && g.HasTrait(c, "Mutant Liberation Front"))
                            + g.AllPlay.Count(c => c.Def != null && c.Def.Kind == CardType.Ally && g.HasTrait(c, "Mutant Liberation Front"));
                        int threat = chars * 2;
                        if (threat > 0) { g.PlaceThreat(scheme, threat, n, false); g.Say($"{n}: MLF 캐릭터 {chars}명 → 위협 +{threat}"); }
                        else g.Surge(n);
                        g.W72GrantAllMinionToughness();
                        break;
                    }
            }
        }
    }

    // ── 부가 음모 격파

    [CardHandler("40093", Trigger = CardTrigger.SideSchemeDefeat)]
    [CardHandler("40108", Trigger = CardTrigger.SideSchemeDefeat)]
    [CardHandler("40175", Trigger = CardTrigger.SideSchemeDefeat)]
    public sealed class W72SideSchemeDefeatHandler : ISideSchemeDefeatHandler
    {
        public void OnSideSchemeDefeated(CardRuntime rt, Card scheme)
        {
            if (rt.GameEnded) return;
            Game g = rt.Game;
            switch (scheme.Def.Code)
            {
                case "40093":   // 의원의 후원 — 선 플레이어가 장착 카드가 나올 때까지 버려 공개
                    {
                        // 구간38 E4/A5 — 격파자가 아니라 선 플레이어 기준, 상한 30·불필요한 셔플 제거.
                        // 덱 버리기는 비면 멈추는 공용 헬퍼를 쓴다(재섞기·가속은 그 뒤).
                        Card found = g.DiscardEncounterUntil(
                            c => c.Def != null && c.Def.Kind == CardType.Attachment, "의원의 후원");
                        if (found != null)
                        {
                            g.Say($"의원의 후원: {Josa.QEul(found.Name)} 공개합니다.");
                            var first = g.Players[Math.Max(0, Math.Min(g.Players.Count - 1, g.FirstPlayerIndex))];
                            using (g.As(first)) g.ResolveEncounter(found);
                        }
                        break;
                    }
                case "40108":   // 기습 매복
                    {
                        Card found = g.W72SearchMarauderMinion();
                        if (found != null)
                        {
                            found.EngagedWith = rt.Active;
                            g.PutMinion(found, false);
                            g.Say($"기습 매복: 약탈자 하수인 {Josa.QIga(found.Name)} 교전 상태로 등장합니다.");
                        }
                        g.Shuffle(g.EncounterDeck);
                        break;
                    }
                case "40175":   // 대뇌 소거 격파 — 격파한 플레이어가 1장 골라 소유자 손으로
                    g.W72ReturnAnyOwnCard("대뇌 소거", g.LastSchemeDefeatCredit ?? g.Active);   // 구간40 A6
                    break;
            }
        }
    }

    // ── 배반

    [CardHandler("40080", Trigger = CardTrigger.Treachery)]
    [CardHandler("40088", Trigger = CardTrigger.Treachery)]
    [CardHandler("40089", Trigger = CardTrigger.Treachery)]
    [CardHandler("40102", Trigger = CardTrigger.Treachery)]
    [CardHandler("40110", Trigger = CardTrigger.Treachery)]
    [CardHandler("40111", Trigger = CardTrigger.Treachery)]
    [CardHandler("40125", Trigger = CardTrigger.Treachery)]
    [CardHandler("40126", Trigger = CardTrigger.Treachery)]
    [CardHandler("40127", Trigger = CardTrigger.Treachery)]
    [CardHandler("40128", Trigger = CardTrigger.Treachery)]
    [CardHandler("40129", Trigger = CardTrigger.Treachery)]
    [CardHandler("40135", Trigger = CardTrigger.Treachery)]
    [CardHandler("40147", Trigger = CardTrigger.Treachery)]
    [CardHandler("40148", Trigger = CardTrigger.Treachery)]
    [CardHandler("40149", Trigger = CardTrigger.Treachery)]
    [CardHandler("40150", Trigger = CardTrigger.Treachery)]
    [CardHandler("40154", Trigger = CardTrigger.Treachery)]
    [CardHandler("40158", Trigger = CardTrigger.Treachery)]
    [CardHandler("40162", Trigger = CardTrigger.Treachery)]
    [CardHandler("40177", Trigger = CardTrigger.Treachery)]
    [CardHandler("40178", Trigger = CardTrigger.Treachery)]
    [CardHandler("40179", Trigger = CardTrigger.Treachery)]
    [CardHandler("40203", Trigger = CardTrigger.Treachery)]
    public sealed class W72TreacheryHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card c)
        {
            if (rt.GameEnded) return;
            Game g = rt.Game;
            string n = c.Name;
            bool jugg = g.IsJuggernautScenario && g.Villain != null;
            int juggAtk = jugg ? g.VillainAtk : 0;
            switch (c.Def.Code)
            {
                case "40080":   // 숨어!
                    {
                        // 구간38 A2 — 강인함을 줄 몰록을 고른다.
                        var ms = g.AllPlay.Where(x => x.Def != null && x.Def.Code == "40079").ToList();
                        Card m = g.W72PickMorlock(ms, "숨어! — 강인함을 줄 몰록");
                        if (m != null) g.W72Tough(m, n);
                        break;
                    }
                case "40088":   // 다시 일어서다
                    g.W72Tough(g.Villain, n);
                    {
                        int routed = g.W72VillainsUnderRouted;
                        if (routed > 0) g.PlaceThreat(g.MainScheme, routed, n, false);
                    }
                    break;
                case "40089":   // 약한 자를 찾아라
                    if (rt.Form == Form.AlterEgo) { g.Surge(n); break; }
                    // 웨이브7 검수 B — '패주' 아래 빌런이 있으면 이 공격은 압살.
                    if (g.Villain != null)
                    {
                        if (g.W72VillainsUnderRouted > 0) g.W72ForceOverkillNextAttack = true;
                        g.VillainAttacks(n);
                    }
                    break;
                case "40102":   // 계약으로 묶인
                    {
                        // 웨이브7 검수 B — 본문은 "플레이 영역 카드와 이름이 겹치지 않는
                        // [[약탈자]] 하수인이 버려질 때까지 버리고 그 하수인을 교전으로".
                        // 전에는 버리지 않고 덱/버린 더미에서 첫 약탈자를 찾아 놓았다.
                        var inPlayTitles = new HashSet<string>(
                            g.AllPlay.Concat(g.Enemies).Where(x => x != null && x.Def != null)
                                     .Select(x => x.Def.En), StringComparer.OrdinalIgnoreCase);
                        Card found = null;
                        for (int i = 0; i < 60 && g.EncounterDeck.Count > 0; i++)
                        {
                            Card d = g.EncounterDeck[0];
                            g.EncounterDeck.RemoveAt(0);
                            g.EncounterDiscard.Add(d);
                            d.Zone = Zone.EncounterDiscard;
                            if (d.Def != null && d.Def.Kind == CardType.Minion && g.HasTrait(d, "Marauder") &&
                                !inPlayTitles.Contains(d.Def.En))
                            {
                                found = d;
                                break;
                            }
                        }
                        if (found != null)
                        {
                            g.EncounterDiscard.Remove(found);
                            found.EngagedWith = rt.Active;
                            g.PutMinion(found, false);
                            g.Say($"{n}: {Josa.QIga(found.Name)} 교전 상태로 등장합니다.");
                        }
                        break;
                    }
                case "40110":   // 어지러운 행보
                    {
                        Card own = g.W72PickOwnCharacter(n);
                        if (own != null) own.Exhausted = true;
                        // 웨이브7 검수 B — 립타이드/버티고 하수인(40099/40100)도 센다.
                        if (g.W72FindMinion("40094") != null || g.W72Find("40070a") != null || g.W72Find("40070b") != null)
                            g.W72Stun(g.W72PickOwnCharacter(n), n);
                        if (g.W72Find("40075a") != null || g.W72Find("40075b") != null || g.W72FindMinion("40099") != null)
                            g.W72Indirect(3, n);
                        if (g.W72Find("40076a") != null || g.W72Find("40076b") != null || g.W72FindMinion("40100") != null)
                            g.W72Confuse(g.W72PickOwnCharacter(n), n);
                        break;
                    }
                case "40111":   // 태그 팀
                    {
                        var ask = new ChoicePrompt { Title = n, Message = "고르세요.", Cancelable = false };
                        ask.Add("교전 중인 각 약탈자 하수인이 나를 공격");
                        ask.Add("조우 덱 7장을 버리고 가장 위 약탈자 하수인을 교전으로");
                        if (g.Choose(ask) == 0)
                        {
                            foreach (Card m in g.Minions.Where(x => x.EngagedWith == rt.Active && g.HasTrait(x, "Marauder")).ToList())
                                g.MinionAttack(m, false, false, 0, true);
                        }
                        else
                        {
                            // 웨이브7 검수 B — 7장 안에 없어도 버린 더미 맨 위 약탈자를 놓는다.
                            for (int i = 0; i < 7 && g.EncounterDeck.Count > 0; i++)
                            {
                                Card d = g.EncounterDeck[0];
                                g.EncounterDeck.RemoveAt(0);
                                g.EncounterDiscard.Add(d);
                                d.Zone = Zone.EncounterDiscard;
                            }
                            Card top = g.EncounterDiscard.LastOrDefault(d => d.Def != null &&
                                d.Def.Kind == CardType.Minion && g.HasTrait(d, "Marauder"));
                            if (top != null)
                            {
                                g.EncounterDiscard.Remove(top);
                                top.EngagedWith = rt.Active;
                                g.PutMinion(top, false);
                            }
                        }
                        break;
                    }
                case "40125":   // 돌파
                    {
                        // 웨이브7 검수 B — 버릴 카드가 없으면 그 선택지로 공짜로 넘길 수 없다.
                        bool canDiscard = rt.Play.Any(x => x.Def != null && !x.Def.Permanent &&
                            (x.Def.Kind == CardType.Upgrade || x.Def.Kind == CardType.Support)); // 영속만 있으면 버리기 선택 불가
                        var ask = new ChoicePrompt { Title = n, Message = "고르세요.", Cancelable = false };
                        ask.Add($"저거너트의 공격력만큼 피해 ({juggAtk})");
                        if (canDiscard) ask.Add("가장 비용 높은 업그레이드/서포트 버리기");
                        if (g.Choose(ask) == 0 || !canDiscard) g.DealDamage(rt.Identity, juggAtk, false, n);
                        else g.W72DiscardOwnCard(false, true, n);
                        break;
                    }
                case "40126":   // 으스러뜨리기
                    {
                        var ask = new ChoicePrompt { Title = n, Message = "고르세요.", Cancelable = false };
                        ask.Add($"피해 {juggAtk}");
                        ask.Add("저거너트에게 모멘텀 +1");
                        if (g.Choose(ask) == 0) g.DealDamage(rt.Identity, juggAtk, false, n);
                        else g.W72AddMomentum(1, n);
                        break;
                    }
                case "40127":   // 지면 내리찍기 — 플레이어들이 한 팀으로
                    g.W72Indirect(juggAtk, n, true);
                    break;
                case "40128":   // 짓밟고 지나가기
                    if (rt.Form == Form.AlterEgo) { g.W72Indirect(2, n); break; }
                    {
                        // 구간39 A3 — 남은 체력이 가장 적은 동료, 동률이면 고른다.
                        var allies = g.AllPlay.Where(x => x.Def != null && x.Def.Kind == CardType.Ally).ToList();
                        Card ally = null;
                        if (allies.Count > 0)
                        {
                            int fewest = allies.Min(x => x.MaxHp - x.Damage);
                            var tied = allies.Where(x => x.MaxHp - x.Damage == fewest).ToList();
                            ally = tied.Count == 1 ? tied[0]
                                : g.PickCharacter("짓밟고 지나가기 — 남은 체력이 가장 적은 동료", tied, true) ?? tied[0];
                        }
                        if (ally != null && g.Villain != null)
                        {
                            // 웨이브7 검수 B — 부스트 없는 직접 피해가 아니라 실제 공격이어야 한다.
                            g.Say($"{n}: 저거너트가 {Josa.QEul(ally.Name)} 공격합니다.");
                            g.W72VillainAttacksAlly(ally, n);
                        }
                        break;
                    }
                case "40129":   // 사이토락의 화신
                    g.ApplyIncite(c);   // 구간39 E7 — 전문가 선동 1(W72InciteBonus)
                    if (g.Villain != null && g.Villain.Attachments.Any(a => a.Def != null && a.Def.Code == "40122b"))
                    {
                        g.W72FlipHelmet(false);
                        g.W72AddMomentum(1, n);
                    }
                    else if (jugg) g.PlaceThreat(g.MainScheme, juggAtk, n, false);
                    break;
                case "40135":   // 호된 매질 — 각 버드나무가 교전 플레이어 공격, 안 맞았으면 찾아 공개
                    {
                        bool attacked = false;
                        foreach (Card w in g.Minions.Where(m => m.Def != null && m.Def.Code == "40133").ToList())
                        {
                            PlayerState engaged = w.EngagedWith ?? rt.Active;
                            // 기절한 버드나무는 공격하지 못하므로 '공격받음'으로 세지 않는다.
                            // 소진한 버드나무는 카드 효과 공격을 한다(2026-12-24 결정).
                            if (engaged == rt.Active && !w.Stunned) attacked = true;
                            using (g.As(engaged))
                            {
                                g.Say($"{n}: {Josa.QIga(w.Name)} {Josa.Eul(engaged.Label)} 공격합니다.");
                                g.MinionAttack(w, false, false, 0, true);
                            }
                            if (g.GameEnded) break;
                        }
                        if (!attacked && !g.GameEnded)
                        {
                            Card willow = g.EncounterDeck.Concat(g.EncounterDiscard)
                                .FirstOrDefault(c => c.Def != null && c.Def.Code == "40133");
                            if (willow != null)
                            {
                                g.EncounterDeck.Remove(willow);
                                g.EncounterDiscard.Remove(willow);
                                g.Say($"{n}: 공격받지 않아 '기어드는 버드나무'를 찾아 공개합니다.");
                                g.ResolveEncounter(willow);
                            }
                            g.Shuffle(g.EncounterDeck);
                        }
                        break;
                    }
                case "40147":   // 유전자 지배 — 특성마다 전부 적용
                    if (g.Villain != null && g.HasTrait(g.Villain, "Aerial")) g.W72Indirect(2, n);
                    if (!g.GameEnded && g.Villain != null && g.HasTrait(g.Villain, "Brute") && rt.Identity != null)
                    {
                        rt.Identity.Exhausted = true;
                        g.Say($"{n}: [[투사]] — 아이덴티티를 소진합니다.");
                    }
                    if (!g.GameEnded && g.Villain != null && g.HasTrait(g.Villain, "Psionic"))
                        g.PlaceThreat(g.MainScheme, 2, n, false);
                    break;
                case "40148":   // 분자 제어
                    if (g.Villain != null)
                    {
                        g.W72Tough(g.Villain, n);
                        if (g.HasTrait(g.Villain, "Brute"))
                        {
                            g.Heal(g.Villain, 4);
                            g.Say($"{n}: [[투사]] — 미스터 시니스터가 피해 4점을 회복합니다.");
                        }
                    }
                    break;
                case "40149":   // 시니스터의 계략 — 암약 후 사이오닉이면 혼란
                    if (g.Villain != null) g.VillainScheming(n);
                    if (!g.GameEnded && g.Villain != null && g.HasTrait(g.Villain, "Psionic"))
                        g.W72Confuse(rt.Identity, n);
                    break;
                case "40150":   // 시니스터의 일격
                    if (rt.Form == Form.AlterEgo) g.Surge(n);
                    else
                    {
                        if (g.Villain != null) g.VillainAttacks(n);
                        if (!g.GameEnded && g.Villain != null && g.HasTrait(g.Villain, "Aerial"))
                            g.W72Stun(rt.Identity, n);
                    }
                    break;
                case "40154":   // 고지
                    {
                        // 웨이브7 검수 C — 각 아군 캐릭터(모든 아이덴티티·동료·호프)의 강인함.
                        // Wave 11 중앙 검수 — 강인함은 StripTough 경유로 버려야 루크 케이지
                        //   강제 반응·포그웰·파워 맨(62028 계열 훅)이 장수마다 발동한다.
                        foreach (Card f in g.AllPlay.Where(x => x.Def != null && x.Def.Kind == CardType.Ally && x.Tough).ToList())
                        {
                            g.Say($"{n}: '{f.Name}'의 강인함을 버립니다.");
                            while (f.Tough && !g.GameEnded) g.StripTough(f);
                        }
                        foreach (PlayerState pl in g.Players)
                        {
                            if (pl.Identity != null && pl.Identity.Tough)
                            {
                                g.Say($"{n}: '{pl.Identity.Name}'의 강인함을 버립니다.");
                                while (pl.Identity.Tough && !g.GameEnded) g.StripTough(pl.Identity);
                            }
                        }
                        bool brute = g.Villain != null && g.HasTrait(g.Villain, "Brute");
                        g.W72Indirect(brute ? 4 : 2, n);
                        break;
                    }
                case "40158":   // "그건 내가 가질게"
                    {
                        bool psionic = g.Villain != null && g.HasTrait(g.Villain, "Psionic");
                        Card dropped = g.W72DiscardOwnCard(true, psionic, n);
                        if (dropped == null) g.Surge(n);
                        break;
                    }
                case "40162":   // 한발 앞서
                    {
                        bool aerial = g.Villain != null && g.HasTrait(g.Villain, "Aerial");
                        int count = aerial ? 2 : 1;
                        for (int i = 0; i < count && rt.Hand.Count > 0; i++)
                        {
                            Card card = rt.Hand[rt.Game.Rng.Next(rt.Hand.Count)];
                            g.DiscardFromHand(card, n);
                            g.Say($"{n}: 손에서 {Josa.QEul(card.Name)} 버립니다.");
                        }
                        break;
                    }
                case "40177":   // 사이오닉 파동
                    {
                        int x = g.W72MostCommonTypeCount(rt.Active);
                        var psionic = new List<Card>();
                        for (int i = 0; i < x && g.EncounterDeck.Count > 0; i++)
                        {
                            Card d = g.EncounterDeck[0];
                            g.EncounterDeck.RemoveAt(0);
                            g.EncounterDiscard.Add(d);
                            d.Zone = Zone.EncounterDiscard;
                            if (g.HasTrait(d, "Psionic")) psionic.Add(d);
                        }
                        foreach (Card d in psionic)
                        {
                            g.EncounterDiscard.Remove(d);
                            d.Zone = Zone.SetAside;
                            g.W97DealFacedownEncounter(rt.Active, d);
                            g.Say($"{n}: {Josa.QEul(d.Name)} 뒷면 조우 카드로 받습니다.");
                        }
                        // 웨이브7 검수 C — 본문에 섞는다는 말이 없다.
                        break;
                    }
                case "40178":   // 사이킥 지배
                    {
                        var types = new[] { "동료", "이벤트", "업그레이드", "서포트", "자원" };
                        var ask = new ChoicePrompt { Title = n, Message = "카드 종류 하나를 고르세요.", Cancelable = false };
                        foreach (string t in types) ask.Add(t);
                        int idx = g.Choose(ask);
                        CardType? keep = null;
                        switch (idx)
                        {
                            case 0: keep = CardType.Ally; break;
                            case 1: keep = CardType.Event; break;
                            case 2: keep = CardType.Upgrade; break;
                            case 3: keep = CardType.Support; break;
                            case 4: keep = CardType.Resource; break;
                        }
                        foreach (Card card in rt.Hand.ToList())
                        {
                            if (card.Def != null && keep.HasValue && card.Def.Kind == keep.Value) continue;
                            g.DiscardFromHand(card);
                        }
                        int size = rt.Active.MaxHandSize;
                        // 전수 검사 — 덱+버린 더미가 다 떨어지면 DrawToHand가
                        // 아무것도 안 해 무한 루프가 되므로 뽑을 카드가 있을 때만 돈다.
                        while (rt.Hand.Count < size && rt.Deck.Count + rt.Discard.Count > 0)
                            g.DrawToHand(1);
                        int threat = rt.Hand.Count(card => card.Def != null && keep.HasValue && card.Def.Kind == keep.Value);
                        if (threat > 0) g.PlaceThreat(g.MainScheme, threat, n, false);
                        break;
                    }
                case "40179":   // 염동 파동
                    g.W72ReturnAnyOwnCard(n);
                    if (g.Villain != null) g.VillainActivation();
                    break;
                case "40203":   // 과부하
                    {
                        // 웨이브7 검수 — 버릴 자원 카드는 플레이어가 고른다(첫 장 자동 아님).
                        var resources = rt.Hand.Where(x => x.Def != null && x.Def.Kind == CardType.Resource).ToList();
                        var ask = new ChoicePrompt { Title = n, Message = "고르세요.", Cancelable = false };
                        ask.Add(resources.Count > 0 ? "자원 카드 1장을 버린다" : "자원 카드가 없다 — 피해 2점");
                        if (resources.Count > 0)
                        {
                            ask.Add("피해 2점");
                            if (g.Choose(ask) == 0)
                            {
                                Card res = resources.Count == 1 ? resources[0] : null;
                                if (resources.Count > 1)
                                {
                                    var pick = new ChoicePrompt { Title = n, Message = "버릴 자원 카드를 고르세요.", Cancelable = false };
                                    foreach (Card r in resources) pick.Add(r.Name, r);
                                    int idx = g.Choose(pick);
                                    res = idx >= 0 && idx < resources.Count ? resources[idx] : resources[0];
                                }
                                g.DiscardFromHand(res);
                                break;
                            }
                        }
                        g.DealDamage(rt.Identity, 2, false, n);
                        break;
                    }
            }
        }
    }

    // ── 의무 (텔레파시 세트)

    [CardHandler("40160", Trigger = CardTrigger.Obligation)]
    [CardHandler("40161", Trigger = CardTrigger.Obligation)]
    public sealed class W72ObligationHandler : IObligationHandler
    {
        public void ResolveSecondOption(CardRuntime rt, Card obligation)
        {
            Game g = rt.Game;
            if (obligation.Def.Code == "40160")
            {
                rt.Identity.Exhausted = true;
                int supports = rt.Play.Count(c => c.Def != null && c.Def.Kind == CardType.Support);
                for (int i = 0; i < supports; i++) g.DiscardTopCard(obligation.Name);
                // 의무는 조우 카드 — 플레이어 버린 더미가 아니라 조우 버린 더미로 간다
                // (클릭 경로 W72CardAction과 동일. 플레이어 덱에 섞여 재순환하면 안 된다).
                g.ToEncounterDiscard(obligation);
                g.Say($"{obligation.Name}: 아이덴티티를 소진하고 서포트 {supports}장만큼 덱 위 카드를 버려 이 카드를 버립니다.");
            }
            else
            {
                if (!g.W72SpendMental(2, obligation.Name))
                {
                    g.Say($"{obligation.Name}: [mental] 2개를 내지 못합니다.");
                    return;
                }
                g.ToEncounterDiscard(obligation);   // 의무는 조우 카드 — 조우 버린 더미로
                g.Say($"{obligation.Name}: [mental] 자원 2개를 내고 이 카드를 버립니다.");
            }
            g.Ui.Refresh();
        }
    }

    // ── ★부스트

    [CardHandler("40080", Trigger = CardTrigger.Boost)]
    [CardHandler("40082", Trigger = CardTrigger.Boost)]
    [CardHandler("40088", Trigger = CardTrigger.Boost)]
    [CardHandler("40089", Trigger = CardTrigger.Boost)]
    [CardHandler("40112", Trigger = CardTrigger.Boost)]
    [CardHandler("40126", Trigger = CardTrigger.Boost)]
    [CardHandler("40127", Trigger = CardTrigger.Boost)]
    [CardHandler("40128", Trigger = CardTrigger.Boost)]
    [CardHandler("40113", Trigger = CardTrigger.Boost)]
    [CardHandler("40114", Trigger = CardTrigger.Boost)]
    [CardHandler("40115", Trigger = CardTrigger.Boost)]
    [CardHandler("40133", Trigger = CardTrigger.Boost)]
    [CardHandler("40145", Trigger = CardTrigger.Boost)]
    [CardHandler("40148", Trigger = CardTrigger.Boost)]
    [CardHandler("40149", Trigger = CardTrigger.Boost)]
    [CardHandler("40150", Trigger = CardTrigger.Boost)]
    [CardHandler("40154", Trigger = CardTrigger.Boost)]
    [CardHandler("40162", Trigger = CardTrigger.Boost)]
    [CardHandler("40178", Trigger = CardTrigger.Boost)]
    [CardHandler("40179", Trigger = CardTrigger.Boost)]
    [CardHandler("40198", Trigger = CardTrigger.Boost)]
    [CardHandler("40201", Trigger = CardTrigger.Boost)]
    [CardHandler("40202", Trigger = CardTrigger.Boost)]
    [CardHandler("40203", Trigger = CardTrigger.Boost)]   // 웨이브7 검수 — ★부스트 등록이 빠져 있었다
    public sealed class W72BoostHandler : IBoostHandler
    {
        public void ResolveBoost(CardRuntime rt, Card boost, bool attackDealtDamage)
        {
            Game g = rt.Game;
            switch (boost.Def.Code)
            {
                case "40080":   // 숨어! ★ — 몰록 강인함 (추가 부스트는 ExtraBoostCount에서)
                    {
                        var ms = g.AllPlay.Where(x => x.Def != null && x.Def.Code == "40079").ToList();
                        Card m = g.W72PickMorlock(ms, "숨어! — 강인함을 줄 몰록");
                        if (m != null) g.W72Tough(m, boost.Name);
                        break;
                    }
                case "40082":   // 분노로 벼려진 ★ — +X 아이콘은 DrawBoostCards에서 더한다
                    break;
                case "40088":   // 다시 일어서다 ★ — 몰록 피해 1 또는 자원 1 소비
                    {
                        // 구간38 A2 — 피해를 줄 몰록을 고른다.
                        var ms = rt.Play.Where(x => x.Def != null && x.Def.Code == "40079").ToList();
                        Card m = g.W72PickMorlock(ms, "다시 일어서다 — 피해를 줄 몰록");
                        if (m != null)
                        {
                            var ask = new ChoicePrompt { Title = boost.Name, Message = "고르세요.", Cancelable = false };
                            ask.Add("몰록 동료에게 피해 1점");
                            ask.Add("아무 자원 1개를 소비한다");
                            if (g.Choose(ask) == 0) g.DealDamage(m, 1, false, boost.Name);
                            else if (!g.W72SpendAnyResource(boost.Name)) g.DealDamage(m, 1, false, boost.Name);
                        }
                        break;
                    }
                case "40089":   // 약한 자를 찾아라 ★ — 공격이면 압살 (판정은 EnemyAttackHasOverkill)
                    break;
                case "40112":   // 고저스 조지 ★ — 내 캐릭터 소진 (전에는 기절시켰다)
                    {
                        Card own = g.W72PickOwnCharacter(boost.Name);
                        if (own != null && !own.Exhausted)
                        {
                            own.Exhausted = true;
                            g.Say($"고저스 조지 ★부스트: {Josa.QEul(own.Name)} 소진합니다.");
                        }
                        break;
                    }
                case "40115":   // 러커스 ★ — 당신은 기절 (아이덴티티)
                    g.W72Stun(rt.Identity, boost.Name);
                    break;
                case "40126":   // 으스러뜨리기 ★ — 저거너트 강인함
                    if (g.Villain != null) g.W72Tough(g.Villain, boost.Name);
                    break;
                case "40127":   // 지면 내리찍기 ★ — 간접 피해 1
                    g.W72Indirect(1, boost.Name);
                    break;
                case "40128":   // 짓밟고 지나가기 ★ — 내 동료 1명에게 피해 1
                    {
                        // 구간39 A3 — 내 동료 1명을 고른다.
                        var allies = rt.Play.Where(x => x.Def != null && x.Def.Kind == CardType.Ally).ToList();
                        Card ally = allies.Count == 0 ? null
                            : allies.Count == 1 ? allies[0]
                            : g.PickCharacter("짓밟고 지나가기 ★부스트 — 피해 1점을 줄 내 동료", allies, true) ?? allies[0];
                        if (ally != null) g.DealDamage(ally, 1, false, boost.Name);
                        break;
                    }
                case "40113":
                    g.Say("헤어백 ★부스트: 이번 활성화가 끝난 뒤 조우 덱에 섞습니다.");
                    g.EncounterDeck.Add(boost);
                    boost.Zone = Zone.EncounterDeck;
                    g.Shuffle(g.EncounterDeck);
                    break;
                case "40114":
                    // 웨이브7 검수 B — 관통 판정은 BoostCards 존재로 한다(플래그 잔류 방지).
                    g.Say("램로드 ★부스트: 이 공격은 관통을 얻습니다.");
                    break;
                case "40133":
                    g.W72Stun(rt.Identity, boost.Name);
                    break;
                case "40145":   // 시니스터 병사 ★ — 값 계산 전 DrawBoostCards에서 적용
                    break;
                case "40148":   // 분자 제어 ★ — 시니스터 강인함
                    if (g.Villain != null) g.W72Tough(g.Villain, boost.Name);
                    break;
                case "40149":   // 시니스터의 계략 ★ — 혼란
                    g.W72Confuse(rt.Identity, boost.Name);
                    break;
                case "40150":   // 시니스터의 일격 ★ — 기절
                    g.W72Stun(rt.Identity, boost.Name);
                    break;
                case "40154":   // 고지 ★ — 관통 판정은 BoostCards 존재로 한다
                    g.Say("고지 ★부스트: 빌런이 공격 중이면 이 공격은 관통을 얻습니다.");
                    break;
                case "40162":   // 한발 앞서 ★ — 압살 판정은 EnemyAttackHasOverkill
                    g.Say("한발 앞서 ★부스트: 빌런이 공격 중이면 이 공격은 압살을 얻습니다.");
                    break;
                case "40178":   // 사이킥 지배 ★ — 1장 버리고 1장 뽑기
                    {
                        if (rt.Hand.Count > 0)
                        {
                            Card drop = rt.Hand.Count == 1 ? rt.Hand[0] : null;
                            if (drop == null)
                            {
                                var pick = new ChoicePrompt { Title = boost.Name, Message = "버릴 카드를 고르세요.", Cancelable = false };
                                foreach (Card c in rt.Hand.ToList()) pick.Add(c.Name, c);
                                int idx = g.Choose(pick);
                                drop = idx >= 0 && idx < rt.Hand.Count ? rt.Hand[idx] : rt.Hand[0];
                            }
                            g.DiscardFromHand(drop);
                            g.Say($"사이킥 지배 ★부스트: {Josa.QEul(drop.Name)} 버립니다.");
                        }
                        g.DrawToHand(1);
                        break;
                    }
                case "40179":   // 염동 파동 ★ — 같은 종류 3장 이상이면 메인 위협 3
                    if (g.W72MostCommonTypeCount(rt.Active) >= 3)
                    {
                        g.Say("염동 파동 ★부스트: 같은 종류 카드 3장 이상 — 메인 음모에 위협 3을 놓습니다.");
                        g.PlaceThreat(g.MainScheme, 3, boost.Name, false);
                    }
                    break;
                case "40198":
                    {
                        // 웨이브7 검수 — 버릴 이벤트는 플레이어가 고른다.
                        var events = rt.Hand.Where(c => c.Def != null && c.Def.Kind == CardType.Event).ToList();
                        if (events.Count > 0)
                        {
                            Card ev = events.Count == 1 ? events[0] : null;
                            if (events.Count > 1)
                            {
                                var pick = new ChoicePrompt { Title = boost.Name, Message = "버릴 이벤트를 고르세요.", Cancelable = false };
                                foreach (Card c in events) pick.Add(c.Name, c);
                                int idx = g.Choose(pick);
                                ev = idx >= 0 && idx < events.Count ? events[idx] : events[0];
                            }
                            g.DiscardFromHand(ev);
                            g.Say($"레이디 마스터마인드 ★부스트: {Josa.QEul(ev.Name)} 버립니다.");
                        }
                        break;
                    }
                case "40201":
                    g.W72ReturnOwnCard(false, true, boost.Name, true);   // 웨이브7 검수 — 서포트만
                    break;
                case "40202":
                    // 웨이브7 검수 — 추가 부스트는 이번 활성화에 뽑아야 한다(ExtraBoostCount가 처리).
                    // 전에는 VillainExtraBoostCards를 올려 다음 빌런 활성화로 넘어갔다.
                    g.Say("압박 ★부스트: 이번 활성화 동안 빌런에게 부스트 카드 1장을 추가로 줍니다.");
                    break;
                case "40203":
                    {
                        var resources = rt.Hand.Where(x => x.Def != null && x.Def.Kind == CardType.Resource).ToList();
                        var ask = new ChoicePrompt { Title = boost.Name, Message = "고르세요.", Cancelable = false };
                        ask.Add(resources.Count > 0 ? "자원 카드 1장을 버린다" : "자원 카드가 없다 — 피해 2점");
                        if (resources.Count > 0)
                        {
                            ask.Add("피해 2점");
                            if (g.Choose(ask) == 0)
                            {
                                Card res = resources.Count == 1 ? resources[0] : null;
                                if (resources.Count > 1)
                                {
                                    var pick = new ChoicePrompt { Title = boost.Name, Message = "버릴 자원 카드를 고르세요.", Cancelable = false };
                                    foreach (Card r in resources) pick.Add(r.Name, r);
                                    int idx = g.Choose(pick);
                                    res = idx >= 0 && idx < resources.Count ? resources[idx] : resources[0];
                                }
                                g.DiscardFromHand(res);
                                break;
                            }
                        }
                        g.DealDamage(rt.Identity, 2, false, boost.Name);
                        break;
                    }
            }
        }
    }

    // ── 동료 진입 (호프 서머스 · 몰록)

    [CardHandler("40130", Trigger = CardTrigger.AllyEnter)]
    public sealed class W72HopeEnterHandler : IAllyEnterHandler
    {
        public void OnEnterPlay(CardRuntime rt, Card ally)
        {
            ally.MaxHp = 3;
            rt.Game.Say("호프 서머스: 기본 저지·공격은 조종하는 히어로의 값과 같습니다. (동료 한도 제외)");
        }
    }

    // ── 캠페인 환경 행동 · 은신처 (웨이브7 검수 40191b·40192b·40193b·40197 — 전에는 미구현)

    [CardHandler("40191b", Trigger = CardTrigger.Activate)]
    [CardHandler("40192b", Trigger = CardTrigger.Activate)]
    [CardHandler("40193b", Trigger = CardTrigger.Activate)]
    [CardHandler("40197", Trigger = CardTrigger.Activate)]
    public sealed class W72CampaignEnvActivateHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card)
        {
            Game g = rt.Game;
            switch (card.Def.Code)
            {
                case "40191b": g.W72ActivateSafehouseEstablished(card); break;
                case "40192b": g.W72ActivateGearedUp(card); break;
                case "40193b": g.W72ActivateMissionPrepped(card); break;
                case "40197": g.W72ActivateSafehouse(card); break;
            }
        }
    }
}
