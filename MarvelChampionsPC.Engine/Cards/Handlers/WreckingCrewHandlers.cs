using System;
using System.Collections.Generic;
using System.Linq;

namespace MarvelChampionsPC.Engine.Cards.Handlers
{

    /// <summary>
    /// 렉킹 크루 시나리오 조우 카드 핸들러 — `WreckingCrew.cs` 의 옛 switch 를 옮긴 것이다.
    ///  · `ResolveCrewTreachery` → 배반(Trigger = Treachery)
    ///  · `ResolveCrewBoost`     → 부스트 ★(Trigger = Boost)
    ///  · `TriggerHardHitter`    → 부가 음모 위협 10 이상의 강타자 계열(Trigger = HardHitter)
    ///
    /// 팩은 `crew` 로 격리한다. 본문·문구·호출 순서는 그대로다.
    /// </summary>
    public static class WreckingCrewHandlers
    {
    }

    [CardHandler("07010", Trigger = CardTrigger.Treachery, Pack = "crew")]
    [CardHandler("07025", Trigger = CardTrigger.Treachery, Pack = "crew")]
    [CardHandler("07039", Trigger = CardTrigger.Treachery, Pack = "crew")]
    [CardHandler("07054", Trigger = CardTrigger.Treachery, Pack = "crew")]
    // 07010 버디 시스템 — 위협이 가장 적은 빌런이 조우 카드를 공개
    public sealed class CrewTreachery_07010 : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery)
        {
            Game g = rt.Game;
            // v3.7 — 렉킹 크루 밖(단품 검사·다른 시나리오)에서 공개되면 크루 음모/빌런이 없다.
            if (g.CrewSchemes.Count == 0 || g.CrewVillains.Count == 0)
            {
                g.Say("버디 시스템: 렉킹 크루가 없어 넘어갑니다.");
                return;
            }
            int least = g.CrewLeastThreatIndex("버디 시스템");
            if (g.CrewRevealDepth >= 4)
            {
                g.Say("버디 시스템: 더 공개할 조우 카드가 없어 넘어갑니다.");
                return;
            }
            int count = g.CrewVillains.Count == 1 ? 2 : 1;
            g.Say($"버디 시스템: {g.CrewVillains[least].Name}의 조우 카드 {count}장을 공개합니다.");
            g.CrewRevealDepth++;
            try
            {
                g.WithCrewDeck(least, () =>
                {
                    for (int i = 0; i < count && !g.GameEnded; i++) g.RevealEncounterCard("버디 시스템");
                });
            }
            finally { g.CrewRevealDepth--; }
            return;
        }
    }

    [CardHandler("07011", Trigger = CardTrigger.Treachery, Pack = "crew")]
    [CardHandler("07026", Trigger = CardTrigger.Treachery, Pack = "crew")]
    [CardHandler("07056", Trigger = CardTrigger.Treachery, Pack = "crew")]
    // 07011 감옥의 혼란
    public sealed class CrewTreachery_07011 : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery)
        {
            Game g = rt.Game;
            Card c = treachery;
            var ups = g.HoodControlledCards(CardType.Upgrade);   // 구간9 재검수 — 장착 업그레이드 포함
            if (ups.Count == 0)
            {
                g.Say("감옥의 혼란: 업그레이드가 없어 쇄도를 얻습니다.");
                g.Surge(c.Name);
                return;
            }
            var p = new ChoicePrompt
            {
                Title = "감옥의 혼란",
                Message = "업그레이드 하나를 버리거나, 업그레이드 수만큼 활성 빌런의 부가 음모에 위협을 놓습니다.",
                PreviewCode = c.Def.Code,
                Cancelable = false, CancelLabel = null   // 2026-12-24 — 둘 중 하나를 반드시 고른다
            };
            // 영속 업그레이드는 위협 장수에는 세지만 버림 후보가 될 수 없다.
            var discardable = ups.Where(x => !x.Def.Permanent).ToList();
            p.Add("업그레이드 하나를 버린다", null, discardable.Count > 0 ? null : "버릴 수 있는 업그레이드가 없습니다(영속 제외)", discardable.Count > 0);
            p.Add($"활성 빌런의 부가 음모에 위협 {ups.Count}");
            if (g.Choose(p) == 0 && discardable.Count > 0)
            {
                Card drop = g.PickCharacter("감옥의 혼란 — 버릴 업그레이드", discardable, true);
                if (drop != null) g.DiscardFromPlay(drop, "감옥의 혼란");
                // 전수조사 구간9 — 공식 재정: 마지막 업그레이드를 버려 0장이 되면
                // 문장 단위 해결이라 "업그레이드가 없다면 쇄도"를 다시 검사한다.
                if (!g.GameEnded && g.HoodControlledCards(CardType.Upgrade).Count == 0)
                {
                    g.Say("감옥의 혼란: 업그레이드가 없어 쇄도를 얻습니다.");
                    g.Surge(c.Name);
                }
            }
            else g.AddCrewThreat(g.ActiveCrewIndex, ups.Count, "감옥의 혼란");
            return;
        }
    }

    [CardHandler("07012", Trigger = CardTrigger.Treachery, Pack = "crew")]
    // 07012 쇠지렛대 투척
    public sealed class CrewTreachery_07012 : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery)
        {
            Game g = rt.Game;
            int wrecker = g.CrewVillains.FindIndex(v => v.Def.Set == "wrecker");
            if (wrecker >= 0)
            {
                if (g.Form == Form.AlterEgo) g.CrewSchemeOnly(wrecker, "쇠지렛대 투척");
                else g.CrewAttackFrom(wrecker, "쇠지렛대 투척");
            }
            g.MoveActiveCrewToLeastThreat("쇠지렛대 투척");
            return;
        }
    }

    [CardHandler("07013", Trigger = CardTrigger.Treachery, Pack = "crew")]
    [CardHandler("07028", Trigger = CardTrigger.Treachery, Pack = "crew")]
    [CardHandler("07040", Trigger = CardTrigger.Treachery, Pack = "crew")]
    [CardHandler("07057", Trigger = CardTrigger.Treachery, Pack = "crew")]
    // 07013 다 박살내 줄게!
    public sealed class CrewTreachery_07013 : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery)
        {
            Game g = rt.Game;
            if (g.Form == Form.AlterEgo)
            {
                int most = g.CrewMostThreatIndex("다 박살내 줄게!");
                g.CrewSchemeOnly(most, "다 박살내 줄게!");
            }
            else
            {
                int least = g.CrewLeastThreatIndex("다 박살내 줄게!");
                g.CrewAttackFrom(least, "다 박살내 줄게!");
            }
            return;
        }
    }

    [CardHandler("07014", Trigger = CardTrigger.Treachery, Pack = "crew")]
    [CardHandler("07029", Trigger = CardTrigger.Treachery, Pack = "crew")]
    [CardHandler("07041", Trigger = CardTrigger.Treachery, Pack = "crew")]
    // 07014 기다리고 있었어!
    public sealed class CrewTreachery_07014 : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery)
        {
            Game g = rt.Game;
            Card v = g.ActiveCrewVillain;
            if (v != null)
            {
                g.Heal(v, 3);
                g.AddStatus(v, Status.Tough, "강인함");
                g.Say($"기다리고 있었어!: {v.Name} 체력 3 치료 + 강인함");
            }
            return;
        }
    }

    [CardHandler("07015", Trigger = CardTrigger.Treachery, Pack = "crew")]
    // 07015 신비한 연결
    public sealed class CrewTreachery_07015 : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery)
        {
            Game g = rt.Game;
            g.Say("신비한 연결: 각 부가 음모에 위협 2");
            g.PlaceThreatOnEachSideScheme(2, "신비한 연결");   // 구간9 근사 — 각 부가 음모 전부
            return;
        }
    }

    [CardHandler("07016", Trigger = CardTrigger.Treachery, Pack = "crew")]
    // 07016 넌 죽은 목숨이야!
    public sealed class CrewTreachery_07016 : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery)
        {
            Game g = rt.Game;
            // 모든 플레이어의 히어로·동료 중 남은 체력이 가장 적은 캐릭터.
            // 원문은 "hero or ally"라 일상 형태 아이덴티티는 대상이 아니다.
            // 동률이면 첫 번째 플레이어가 고른다(RRG v1.8 p.40).
            var pool = new List<KeyValuePair<PlayerState, Card>>();
            foreach (PlayerState p in g.PlayersInPlayerOrder())
            {
                if (p.Defeated) continue;
                if (p.Identity != null && p.Form == Form.Hero)
                    pool.Add(new KeyValuePair<PlayerState, Card>(p, p.Identity));
                foreach (Card a in p.Play.Where(x => x.Def.Kind == CardType.Ally))
                    pool.Add(new KeyValuePair<PlayerState, Card>(p, a));
            }
            PlayerState owner = null;
            Card weakest = null;
            if (pool.Count > 0)
            {
                int minHp = pool.Min(kv => kv.Value.MaxHp - kv.Value.Damage);
                var tied = pool.Where(kv => kv.Value.MaxHp - kv.Value.Damage == minHp).ToList();
                var pick = tied.Count == 1 ? tied[0]
                    : tied.FirstOrDefault(kv => kv.Value ==
                        g.PickCharacter("넌 죽은 목숨이야! — 피해 1점을 받을 캐릭터", tied.Select(kv => kv.Value).ToList()));
                if (pick.Value == null) pick = tied[0];
                owner = pick.Key;
                weakest = pick.Value;
            }
            if (weakest != null && owner != null)
            {
                g.Say($"넌 죽은 목숨이야!: {weakest.Name}에게 피해 1");
                bool wasIdentity = weakest == owner.Identity;
                using (g.As(owner)) g.DealDamage(weakest, 1, false, "넌 죽은 목숨이야!");
                bool defeated = wasIdentity
                    ? owner.Defeated || weakest.Damage >= weakest.MaxHp
                    : !owner.Play.Contains(weakest);
                if (!g.GameEnded && defeated)
                {
                    int wrecker = g.CrewVillains.FindIndex(v => v.Def.Set == "wrecker");
                    if (wrecker >= 0) g.AddCrewThreat(wrecker, 3, "넌 죽은 목숨이야!");
                }
            }
            return;
        }
    }

    [CardHandler("07027", Trigger = CardTrigger.Treachery, Pack = "crew")]
    // 07027 에너지 발사체
    public sealed class CrewTreachery_07027 : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery)
        {
            Game g = rt.Game;
            g.Say("에너지 발사체: 아군 캐릭터 각각에게 피해 1");
            g.HitIdentity(1, "에너지 발사체");
            foreach (Card a in g.Play.Where(x => x.Def.Kind == CardType.Ally).ToList())
            {
                if (g.GameEnded) break;
                g.DealDamage(a, 1, false, "에너지 발사체");
            }
            return;
        }
    }

    [CardHandler("07030", Trigger = CardTrigger.Treachery, Pack = "crew")]
    // 07030 번개 폭발
    public sealed class CrewTreachery_07030 : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery)
        {
            Game g = rt.Game;
            int thunder = g.CrewVillains.FindIndex(v => v.Def.Set == "thunderball");
            if (g.Form == Form.AlterEgo)
            {
                int most = g.CrewMostThreatIndex("번개 폭발");
                if (most >= 0) g.AddCrewThreat(most, 3, "번개 폭발");
            }
            else if (thunder >= 0)
            {
                // 전수조사 구간9 — "이 공격"의 방어 여부만 본다(후속·이전 공격 값 제외).
                g.CrewAttackFrom(thunder, "번개 폭발", 0, false, out bool undefended);
                if (!g.GameEnded && undefended) g.AddCrewThreat(thunder, 3, "번개 폭발");
            }
            return;
        }
    }

    [CardHandler("07031", Trigger = CardTrigger.Treachery, Pack = "crew")]
    // 07031 전술적 기량
    public sealed class CrewTreachery_07031 : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery)
        {
            Game g = rt.Game;
            Card c = treachery;
            if (g.CrewSchemes.Count < 2) return;
            // v3.15.21 (결정 8) — 동률 처리: 위협이 가장 적은 음모가 여럿이면 그 음모들의
            // 위협을 모두 옮긴다. 전부 동률이면 옮길 곳이 없어 쇄도.
            // 잔존 근사 6 — 가장 많은 음모가 여럿이면 종전 균등 분배 자동이 아니라
            // 플레이어가 분배를 정한다(PC·모바일 공용 엔진 선택 창).
            int leastThreat = g.CrewSchemes.Min(s => s.Threat);
            int mostThreat = g.CrewSchemes.Max(s => s.Threat);
            int move = leastThreat * g.CrewSchemes.Count(s => s.Threat == leastThreat);
            if (move > 0 && leastThreat != mostThreat)
            {
                var sources = Enumerable.Range(0, g.CrewSchemes.Count)
                    .Where(i => g.CrewSchemes[i].Threat == leastThreat).ToList();
                var dests = Enumerable.Range(0, g.CrewSchemes.Count)
                    .Where(i => g.CrewSchemes[i].Threat == mostThreat).ToList();
                foreach (int i in sources) g.CrewSchemes[i].Threat = 0;
                g.Say($"전술적 기량: 위협이 가장 적은 음모 {sources.Count}개의 위협 {move}을 " +
                      $"위협이 가장 많은 음모 {dests.Count}개로 옮깁니다.");
                // v1.9.11 — 원작: 옮긴 뒤 그 음모의 강제 반응이 '발동하지 않았을 때만' 쇄도.
                //   (전에는 발동해 위협이 3이 되면 10 미만이라 무조건 쇄도를 얻었다.)
                bool hit = false;
                var amounts = new int[dests.Count];
                if (dests.Count == 1) amounts[0] = move;
                else if (dests.Count == 2)
                {
                    // 두 곳 동률 — 분배 전체를 한 창에서 고른다.
                    var prompt = new ChoicePrompt
                    {
                        Title = "전술적 기량",
                        Message = $"위협 {move}을 위협이 가장 많은 음모 둘에 나눠 옮깁니다. 분배를 고르세요.",
                        PreviewCode = "07031",
                        Cancelable = false, CancelLabel = null
                    };
                    for (int i = 0; i <= move; i++)
                        prompt.Add($"{g.CrewSchemes[dests[0]].Name} {i} · {g.CrewSchemes[dests[1]].Name} {move - i}");
                    int pick = g.Choose(prompt);
                    if (pick < 0 || pick > move) pick = move;
                    amounts[0] = pick;
                    amounts[1] = move - pick;
                }
                else
                {
                    // 셋 이상 동률 — 마지막 음모를 뺀 각 음모에 놓을 양을 차례로 고르고
                    // 남은 위협은 마지막 음모로 간다.
                    int remaining = move;
                    for (int k = 0; k < dests.Count - 1; k++)
                    {
                        var prompt = new ChoicePrompt
                        {
                            Title = "전술적 기량",
                            Message = $"위협 {move}을 위협이 가장 많은 음모 {dests.Count}개에 나눠 옮깁니다. " +
                                      $"{g.CrewSchemes[dests[k]].Name}에 놓을 위협을 고르세요. (남은 위협 {remaining})",
                            PreviewCode = "07031",
                            Cancelable = false, CancelLabel = null
                        };
                        for (int i = 0; i <= remaining; i++)
                            prompt.Add($"{g.CrewSchemes[dests[k]].Name} {i}");
                        int pick = g.Choose(prompt);
                        if (pick < 0 || pick > remaining) pick = remaining;
                        amounts[k] = pick;
                        remaining -= pick;
                    }
                    amounts[dests.Count - 1] = remaining;
                }
                for (int k = 0; k < dests.Count; k++)
                {
                    if (amounts[k] > 0 && g.AddCrewThreat(dests[k], amounts[k], "전술적 기량")) hit = true;
                }
                if (!hit) g.Surge(c.Name);
            }
            else g.Surge(c.Name);
            return;
        }
    }

    [CardHandler("07042", Trigger = CardTrigger.Treachery, Pack = "crew")]
    // 07042 거대한 주먹
    public sealed class CrewTreachery_07042 : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery)
        {
            Game g = rt.Game;
            var sups = g.Play.Where(x => !x.Def.Permanent && x.Def.Kind == CardType.Support && x.Def.Cost >= 0).ToList(); // 영속 제외
            int maxCost = sups.Count > 0 ? sups.Max(x => x.Def.Cost) : -1;
            var tiedSups = sups.Where(x => x.Def.Cost == maxCost).ToList();
            // 비용이 가장 높은 서포트가 여럿이면 조종 플레이어가 고른다.
            Card sup = tiedSups.Count <= 1 ? tiedSups.FirstOrDefault()
                : g.PickCharacter("거대한 주먹 — 버릴 서포트", tiedSups, true) ?? tiedSups[0];
            if (sup != null)
            {
                g.DiscardFromPlay(sup, "거대한 주먹");
                g.Say($"거대한 주먹: 서포트 {Josa.QEul(sup.Name)} 버립니다.");
            }
            else g.AddCrewThreat(g.ActiveCrewIndex, 2, "거대한 주먹");
            return;
        }
    }

    [CardHandler("07043", Trigger = CardTrigger.Treachery, Pack = "crew")]
    // 07043 탈출 계획
    public sealed class CrewTreachery_07043 : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery)
        {
            Game g = rt.Game;
            if (g.Identity.Confused)
            {
                int pile = g.CrewVillains.FindIndex(v => v.Def.Set == "piledriver");
                if (pile >= 0) g.CrewSchemeOnly(pile, "탈출 계획");
            }
            else g.AddStatus(g.Identity, Status.Confused, "혼란");
            return;
        }
    }

    [CardHandler("07044", Trigger = CardTrigger.Treachery, Pack = "crew")]
    // 07044 강타
    public sealed class CrewTreachery_07044 : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery)
        {
            Game g = rt.Game;
            int pile = g.CrewVillains.FindIndex(v => v.Def.Set == "piledriver");
            if (pile < 0) return;
            int bonus = g.CrewVillains[pile].Tough ? 2 : 0;
            if (g.Form == Form.AlterEgo) g.CrewSchemeOnly(pile, "강타", bonus);
            else g.CrewAttackFrom(pile, "강타", bonus);
            return;
        }
    }

    [CardHandler("07045", Trigger = CardTrigger.Treachery, Pack = "crew")]
    // 07045 불가사의한 회복력
    public sealed class CrewTreachery_07045 : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery)
        {
            Game g = rt.Game;
            Card c = treachery;
            int removed = 0;
            foreach (Card v in g.CrewVillains)
            {
                // 기절·혼란만 제거한다(강인함은 남는다).
                if (v.Stunned) { v.Status &= ~Status.Stunned; removed++; }
                if (v.Confused) { v.Status &= ~Status.Confused; removed++; }
            }
            if (removed > 0) g.Say($"불가사의한 회복력: 빌런 {removed}명의 상태 카드를 제거합니다.");
            else g.Surge(c.Name);
            return;
        }
    }

    [CardHandler("07055", Trigger = CardTrigger.Treachery, Pack = "crew")]
    // 07055 황소 돌진
    public sealed class CrewTreachery_07055 : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery)
        {
            Game g = rt.Game;
            int bull = g.CrewVillains.FindIndex(v => v.Def.Set == "bulldozer");
            if (bull < 0) return;
            if (g.Form == Form.AlterEgo)
            {
                int placed = g.CrewSchemeOnly(bull, "황소 돌진");
                g.DiscardTopCards(placed, "황소 돌진");
            }
            else
            {
                int dealt = g.CrewAttackFrom(bull, "황소 돌진");
                g.DiscardTopCards(dealt, "황소 돌진");
            }
            return;
        }
    }

    [CardHandler("07058", Trigger = CardTrigger.Treachery, Pack = "crew")]
    // 07058 박치기
    public sealed class CrewTreachery_07058 : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery)
        {
            Game g = rt.Game;
            if (g.Hand.Count == 0) { g.Say("박치기: 손에 카드가 없어 아무 일도 일어나지 않습니다."); return; }
            Card drop = g.Hand[g.Rng.Next(g.Hand.Count)];
            int cost = Math.Max(0, drop.Def.Cost);
            g.DiscardFromHand(drop, "박치기");
            g.Say($"박치기: 손에서 {Josa.QEul(drop.Name)} 버립니다. (비용 {cost})");
            if (g.Form == Form.Hero) { if (cost > 0) g.HitIdentity(cost, "박치기"); }
            else
            {
                int bull = g.CrewVillains.FindIndex(v => v.Def.Set == "bulldozer");
                if (bull >= 0 && cost > 0) g.AddCrewThreat(bull, cost, "박치기");
            }
            return;
        }
    }

    [CardHandler("07059", Trigger = CardTrigger.Treachery, Pack = "crew")]
    // 07059 선봉에 서다
    public sealed class CrewTreachery_07059 : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery)
        {
            Game g = rt.Game;
            int bull = g.CrewVillains.FindIndex(v => v.Def.Set == "bulldozer");
            if (bull < 0) return;
            int atk = g.CrewAtk(g.CrewVillains[bull]);
            var types = new HashSet<CardType>();
            if (g.Deck.Count == 0) g.RefillPlayerDeckIfEmpty();
            for (int i = 0; i < atk && g.Deck.Count > 0; i++)
            {
                Card top = g.TopDiscardCandidate();
                if (top == null) break;
                types.Add(top.Def.Kind);
                g.Say($"선봉에 서다: {Josa.Eul(top.Name)} 버립니다. ({top.Def.TypeName})");
            }
            if (g.Deck.Count == 0) g.RefillPlayerDeckIfEmpty();
            g.AddCrewThreat(bull, types.Count, "선봉에 서다");
            return;
        }
    }

    [CardHandler("07009", Trigger = CardTrigger.Boost, Pack = "crew")]
    [CardHandler("07024", Trigger = CardTrigger.Boost, Pack = "crew")]
    [CardHandler("07038", Trigger = CardTrigger.Boost, Pack = "crew")]
    [CardHandler("07053", Trigger = CardTrigger.Boost, Pack = "crew")]
    // 07009 탈옥수
    public sealed class CrewBoost_07009 : IBoostHandler
    {
        public void ResolveBoost(CardRuntime rt, Card boost, bool attackDealtDamage)
        {
            Game g = rt.Game;
            int least = g.CrewLeastThreatIndex("탈옥수(부스트)");
            g.SetActiveCrew(least, "탈옥수(부스트)");
            if (g.Form == Form.Hero)
            {
                g.Say("탈옥수(부스트): 히어로 형태라 그 빌런이 부스트 없이 공격합니다.");
                if (least < g.CrewVillains.Count) g.CrewAttackFrom(least, "탈옥수(부스트)", 0, true);
            }
            return;
        }
    }

    [CardHandler("07010", Trigger = CardTrigger.Boost, Pack = "crew")]
    [CardHandler("07025", Trigger = CardTrigger.Boost, Pack = "crew")]
    [CardHandler("07039", Trigger = CardTrigger.Boost, Pack = "crew")]
    [CardHandler("07054", Trigger = CardTrigger.Boost, Pack = "crew")]
    // 07010 버디 시스템
    public sealed class CrewBoost_07010 : IBoostHandler
    {
        public void ResolveBoost(CardRuntime rt, Card boost, bool attackDealtDamage)
        {
            Game g = rt.Game;
            g.MoveActiveCrewToLeastThreat("버디 시스템(부스트)");
            return;
        }
    }

    [CardHandler("07011", Trigger = CardTrigger.Boost, Pack = "crew")]
    [CardHandler("07026", Trigger = CardTrigger.Boost, Pack = "crew")]
    [CardHandler("07056", Trigger = CardTrigger.Boost, Pack = "crew")]
    // 07011 감옥의 혼란
    public sealed class CrewBoost_07011 : IBoostHandler
    {
        public void ResolveBoost(CardRuntime rt, Card boost, bool attackDealtDamage)
        {
            Game g = rt.Game;
            // "이 공격이 방어되지 않았다면" — 암약 부스트에서는 발동하지 않는다.
            if (g.LastBoostKind == BoostKind.Attack && g.LastAttackUndefended)
            {
                var ups = g.HoodControlledCards(CardType.Upgrade).Where(x => !x.Def.Permanent).ToList(); // 구간9 재검수 — 장착 포함, 영속 제외
                if (ups.Count > 0)
                {
                    Card drop = g.PickCharacter("감옥의 혼란(부스트) — 버릴 업그레이드", ups, true);
                    if (drop != null) { g.DiscardFromPlay(drop, "감옥의 혼란(부스트)"); g.Say("감옥의 혼란(부스트): 업그레이드를 버립니다."); }
                }
            }
            return;
        }
    }

    [CardHandler("07014", Trigger = CardTrigger.Boost, Pack = "crew")]
    [CardHandler("07029", Trigger = CardTrigger.Boost, Pack = "crew")]
    [CardHandler("07041", Trigger = CardTrigger.Boost, Pack = "crew")]
    // 07014 기다리고 있었어!
    public sealed class CrewBoost_07014 : IBoostHandler
    {
        public void ResolveBoost(CardRuntime rt, Card boost, bool attackDealtDamage)
        {
            Game g = rt.Game;
            int least = g.CrewLeastThreatIndex("기다리고 있었어!(부스트)");
            g.SetActiveCrew(least, "기다리고 있었어!(부스트)");
            g.CrewSchemeOnly(least, "기다리고 있었어!(부스트)");
            return;
        }
    }

    [CardHandler("07015", Trigger = CardTrigger.Boost, Pack = "crew")]
    // 07015 신비한 연결
    public sealed class CrewBoost_07015 : IBoostHandler
    {
        public void ResolveBoost(CardRuntime rt, Card boost, bool attackDealtDamage)
        {
            // 선택(위협 2 또는 공격력 +3)은 부스트를 뽑을 때 DrawBoostCards에서 이미 해결했다.
            rt.Game.Say("신비한 연결(부스트): 이미 해결했습니다.");
            return;
        }
    }

    [CardHandler("07027", Trigger = CardTrigger.Boost, Pack = "crew")]
    // 07027 에너지 발사체
    public sealed class CrewBoost_07027 : IBoostHandler
    {
        public void ResolveBoost(CardRuntime rt, Card boost, bool attackDealtDamage)
        {
            Game g = rt.Game;
            // 방어한 캐릭터에게만 피해 1(방어자가 없으면 효과 없음).
            if (g.LastDefendingCharacter != null)
                g.DealDamage(g.LastDefendingCharacter, 1, false, "에너지 발사체(부스트)");
            return;
        }
    }

    [CardHandler("07035", Trigger = CardTrigger.Boost, Pack = "crew")]
    // 07035 도발
    public sealed class CrewBoost_07035 : IBoostHandler
    {
        public void ResolveBoost(CardRuntime rt, Card boost, bool attackDealtDamage)
        {
            Game g = rt.Game;
            return;
        }
    }

    [CardHandler("07043", Trigger = CardTrigger.Boost, Pack = "crew")]
    // 07043 탈출 계획
    public sealed class CrewBoost_07043 : IBoostHandler
    {
        public void ResolveBoost(CardRuntime rt, Card boost, bool attackDealtDamage)
        {
            Game g = rt.Game;
            Card v = g.ActiveCrewVillain;
            if (v != null && v.Tough) g.AddCrewThreat(g.ActiveCrewIndex, 2, "탈출 계획(부스트)");
            else if (v != null) g.AddStatus(v, Status.Tough, "강인함");
            return;
        }
    }

    [CardHandler("07045", Trigger = CardTrigger.Boost, Pack = "crew")]
    // 07045 불가사의한 회복력
    public sealed class CrewBoost_07045 : IBoostHandler
    {
        public void ResolveBoost(CardRuntime rt, Card boost, bool attackDealtDamage)
        {
            Game g = rt.Game;
            g.AddStatus(g.Identity, Status.Confused, "혼란");
            return;
        }
    }

    [CardHandler("07042", Trigger = CardTrigger.Boost, Pack = "crew")]
    // 07042 거대한 주먹
    public sealed class CrewBoost_07042 : IBoostHandler
    {
        public void ResolveBoost(CardRuntime rt, Card boost, bool attackDealtDamage)
        {
            Game g = rt.Game;
            var sups = g.Play.Where(x => x.Def.Kind == CardType.Support && !x.Def.Permanent).ToList(); // 영속 제외
            if (sups.Count > 0)
            {
                Card drop = g.PickCharacter("거대한 주먹(부스트) — 버릴 서포트", sups, true);
                if (drop != null) g.DiscardFromPlay(drop, "거대한 주먹(부스트)");
            }
            return;
        }
    }

    [CardHandler("07004", Trigger = CardTrigger.HardHitter, Pack = "crew")]
    // 07004 심판의 날 — 아군 캐릭터 각각 피해 2
    public sealed class CrewHardHitter_07004 : IHardHitterHandler
    {
        public void OnHardHitter(CardRuntime rt, Card scheme, int index)
        {
            Game g = rt.Game;
            g.Say("강타자: 아군 캐릭터 각각에게 피해 2점!");
            if (g.PlayerCount > 1)
            {
                // v2.0 P5 — "각 플레이어의 아군 캐릭터"(2인은 양쪽 보드 전체)
                g.ForEachPlayer(p =>
                {
                    g.HitIdentity(2, "심판의 날");
                    foreach (Card a in g.Play.Where(c => c.Def.Kind == CardType.Ally).ToList())
                    {
                        if (g.GameEnded) break;
                        g.DealDamage(a, 2, false, "심판의 날");
                    }
                });
                return;
            }
            g.HitIdentity(2, "심판의 날");
            foreach (Card a in g.Play.Where(c => c.Def.Kind == CardType.Ally).ToList())
            {
                if (g.GameEnded) break;
                g.DealDamage(a, 2, false, "심판의 날");
            }
            return;
        }
    }

    [CardHandler("07019", Trigger = CardTrigger.HardHitter, Pack = "crew")]
    // 07019 천둥벼락 — 아군 캐릭터 각각 기절
    public sealed class CrewHardHitter_07019 : IHardHitterHandler
    {
        public void OnHardHitter(CardRuntime rt, Card scheme, int index)
        {
            Game g = rt.Game;
            g.Say("감마 폭발: 아군 캐릭터 각각을 기절시킵니다!");
            if (g.PlayerCount > 1)
            {
                g.ForEachPlayer(p =>
                {
                    g.AddStatus(g.Identity, Status.Stunned, "기절");
                    foreach (Card a in g.Play.Where(c => c.Def.Kind == CardType.Ally).ToList())
                    g.AddStatus(a, Status.Stunned, "기절");
                });
                return;
            }
            g.AddStatus(g.Identity, Status.Stunned, "기절");
            foreach (Card a in g.Play.Where(c => c.Def.Kind == CardType.Ally).ToList())
            g.AddStatus(a, Status.Stunned, "기절");
            return;
        }
    }

    [CardHandler("07034", Trigger = CardTrigger.HardHitter, Pack = "crew")]
    // 07034 쌓아 올려라! — 비용이 가장 높은 업그레이드/서포트 버리기
    public sealed class CrewHardHitter_07034 : IHardHitterHandler
    {
        public void OnHardHitter(CardRuntime rt, Card scheme, int index)
        {
            Game g = rt.Game;
            if (g.PlayerCount > 1)
            {
                // v2.0 Phase 3 (4.3 A) — "각 플레이어는 조종하는 … 가장 비싼 것을 버립니다"
                g.ForEachPlayer(p =>
                {
                    var cands = g.HoodControlledCards(CardType.Upgrade, CardType.Support).Where(c => !c.Def.Permanent && c.Def.Cost >= 0).ToList(); // 구간9 재검수 — 장착 포함, 영속 제외
                    if (cands.Count == 0) return;
                    int max = cands.Max(c => c.Def.Cost);
                    var tied = cands.Where(c => c.Def.Cost == max).ToList();
                    Card drop = tied.Count == 1 ? tied[0]
                        : g.PickCharacter("파일 드라이브 — 버릴 업그레이드/서포트", tied, true) ?? tied[0];
                    g.DiscardFromPlay(drop, "파일 드라이브");
                    g.Say($"파일 드라이브: {p.Label}의 비용이 가장 높은 {Josa.QEul(drop.Name)} 버립니다.");
                });
                return;
            }
            var cands = g.HoodControlledCards(CardType.Upgrade, CardType.Support).Where(c => !c.Def.Permanent && c.Def.Cost >= 0).ToList(); // 구간9 재검수 — 장착 포함, 영속 제외
            if (cands.Count > 0)
            {
                int max = cands.Max(c => c.Def.Cost);
                var tied = cands.Where(c => c.Def.Cost == max).ToList();
                Card drop = tied.Count == 1 ? tied[0]
                    : g.PickCharacter("파일 드라이브 — 버릴 업그레이드/서포트", tied, true) ?? tied[0];
                g.DiscardFromPlay(drop, "파일 드라이브");
                g.Say($"파일 드라이브: 비용이 가장 높은 {Josa.QEul(drop.Name)} 버립니다.");
            }
            return;
        }
    }

    [CardHandler("07048", Trigger = CardTrigger.HardHitter, Pack = "crew")]
    // 07048 길을 치워라 — 덱 맨 위 10장 버리기
    public sealed class CrewHardHitter_07048 : IHardHitterHandler
    {
        public void OnHardHitter(CardRuntime rt, Card scheme, int index)
        {
            Game g = rt.Game;
            if (g.PlayerCount > 1)
            {
                // v2.0 Phase 3 (4.3 A) — 각자 덱 맨 위 10장
                g.ForEachPlayer(p =>
                {
                    g.Say($"돌격: {p.Label}의 덱 맨 위 10장을 버립니다!");
                    g.DiscardTopCards(10, "길을 치워라");
                });
                return;
            }
            g.Say("돌격: 덱 맨 위 10장을 버립니다!");
            g.DiscardTopCards(10, "길을 치워라");
            return;
        }
    }

}
