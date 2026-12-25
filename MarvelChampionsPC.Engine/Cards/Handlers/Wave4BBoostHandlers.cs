using System;
using System.Collections.Generic;
using System.Linq;

namespace MarvelChampionsPC.Engine.Cards.Handlers
{
    /// <summary>
    /// v3.15.12 — Wave 4B **★부스트 능력 20장**(더 후드 19 + 워 머신 23031).
    ///
    /// `ResolveBoostEffects` 의 팩별 갈래에 `24xxxx`/`23xxxx` 자리가 없어 부스트 아이콘만 더하고
    /// 문장은 실행되지 않았다(`V31511_AUDIT_WAVE4B_HEROES_HOOD.md` C3).
    /// `Game.ResolveWave4BBoost` → `CardSystem.TryBoost(…, "hood"/"war-machine")` 로 이 처리기가 불린다.
    ///
    /// 아이콘 계산 전에 끝나야 하는 24069(정예 하수인 수만큼 아이콘)는 `DrawBoostCards` 가,
    /// 부스트 카드 1장 추가(24050·24052·24032)는 `ExtraBoostCount` 가, 24054 의 압살은
    /// 공격 판정(`Wave4BBoostGrantsOverkill`)이 맡는다.
    /// </summary>
    public static class Wave4BBoostHandlers
    {
    }

    /// <summary>23031 레이저 공격 — 공개: 업그레이드 1장 버리기(못 하면 쇄도) ·
    /// 부스트: 방어되지 않은 공격에서 해결되었다면 업그레이드 1장을 버린다.
    /// 웨이브4 재검사(23) — 공개 효과가 미구현이라 "특별한 효과가 없습니다"로 끝나던 것을 구현.
    /// 조종하는 업그레이드에는 동료·아이덴티티에 장착된 것도 포함한다.</summary>
    [CardHandler("23031", Trigger = CardTrigger.Boost, Pack = "war-machine")]
    [CardHandler("23031", Trigger = CardTrigger.Treachery)]
    public sealed class W4BBoost_23031 : IBoostHandler, ITreacheryHandler
    {
        private static List<Card> ControlledUpgrades(CardRuntime rt)
        {
            var ups = rt.Game.HoodControlledCards(CardType.Upgrade);
            ups.AddRange(rt.Play.SelectMany(x => x.Attachments)
                .Where(x => x.Def != null && x.Def.Kind == CardType.Upgrade && !ups.Contains(x)));
            if (rt.Identity != null)
                ups.AddRange(rt.Identity.Attachments
                    .Where(x => x.Def != null && x.Def.Kind == CardType.Upgrade && !ups.Contains(x)));
            ups.RemoveAll(x => x.Def == null || x.Def.Permanent); // 영속 카드는 버림 대상이 될 수 없다
            return ups;
        }

        public void ResolveWhenRevealed(CardRuntime rt, Card treachery)
        {
            var ups = ControlledUpgrades(rt);
            if (ups.Count == 0)
            {
                rt.Say("레이저 공격: 버릴 업그레이드가 없어 쇄도를 얻습니다.");
                rt.Game.Surge("레이저 공격");
                return;
            }
            Card drop = ups.Count == 1 ? ups[0] : rt.PickCharacter("레이저 공격 — 버릴 업그레이드", ups, true);
            if (drop == null) drop = ups[0];
            rt.Say($"레이저 공격: {Josa.Eul(drop.Name)} 버립니다.");
            rt.Game.DiscardFromPlay(drop, "레이저 공격");
        }

        public void ResolveBoost(CardRuntime rt, Card boost, bool attackDealtDamage)
        {
            if (!rt.Game.V311UndefendedThisAttack) { rt.Say("레이저 공격(부스트): 방어된 공격이라 효과가 없습니다."); return; }
            var ups = ControlledUpgrades(rt);
            if (ups.Count == 0) { rt.Say("레이저 공격(부스트): 버릴 업그레이드가 없습니다."); return; }
            Card drop = ups.Count == 1 ? ups[0] : rt.PickCharacter("레이저 공격(부스트) — 버릴 업그레이드", ups, true);
            if (drop == null) drop = ups[0];
            rt.Say($"레이저 공격(부스트): {Josa.Eul(drop.Name)} 버립니다.");
            rt.Game.DiscardFromPlay(drop, "레이저 공격 (부스트)");
        }
    }

    /// <summary>24009 더 후드의 권총 — 이 카드를 공개한다(더 후드에게 장착).</summary>
    [CardHandler("24009", Trigger = CardTrigger.Boost, Pack = "hood")]
    public sealed class W4BBoost_24009 : IBoostHandler
    {
        public void ResolveBoost(CardRuntime rt, Card boost, bool attackDealtDamage)
        {
            if (rt.Villain == null) return;
            rt.Say("더 후드의 권총(부스트): 이 카드를 더 후드에게 장착합니다.");
            rt.Game.AttachToVillain(boost);
        }
    }

    /// <summary>24012 야전 모집 — 이 활성화가 끝난 뒤 더 후드의 "반칙".</summary>
    [CardHandler("24012", Trigger = CardTrigger.Boost, Pack = "hood")]
    public sealed class W4BBoost_24012 : IBoostHandler
    {
        public void ResolveBoost(CardRuntime rt, Card boost, bool attackDealtDamage)
        {
            rt.Game.Wave4BPendingAfterActivation |= 1;
            rt.Say("야전 모집(부스트): 이 활성화가 끝난 뒤 더 후드의 \"반칙\"을 처리합니다.");
        }
    }

    /// <summary>24017 이중 위협 — 공개될 때 능력(한 명 기절 + 한 명 혼란).</summary>
    [CardHandler("24017", Trigger = CardTrigger.Boost, Pack = "hood")]
    public sealed class W4BBoost_24017 : IBoostHandler
    {
        public void ResolveBoost(CardRuntime rt, Card boost, bool attackDealtDamage)
        {
            Wave4BHelpers.StunAndConfuse(rt, "이중 위협 (부스트)");
        }
    }

    /// <summary>24018 그림 형제 — 이 활성화가 끝난 뒤 첫 번째 플레이어와 교전 상태로 놓는다.</summary>
    [CardHandler("24018", Trigger = CardTrigger.Boost, Pack = "hood")]
    public sealed class W4BBoost_24018 : IBoostHandler
    {
        public void ResolveBoost(CardRuntime rt, Card boost, bool attackDealtDamage)
        {
            rt.Game.Wave4BPendingAfterActivation |= 2;
            rt.Say("그림 형제(부스트): 이 활성화가 끝난 뒤 첫 번째 플레이어와 교전 상태로 플레이 영역에 놓습니다.");
        }
    }

    /// <summary>24023 피에 굶주린 자들 — 공개될 때 능력(가장 상처 깊은 아군에게 피해 1, 격파되면 반복).</summary>
    [CardHandler("24023", Trigger = CardTrigger.Boost, Pack = "hood")]
    public sealed class W4BBoost_24023 : IBoostHandler
    {
        public void ResolveBoost(CardRuntime rt, Card boost, bool attackDealtDamage)
        {
            for (int guard = 0; guard < 20 && !rt.GameEnded; guard++)
            {
                // 재검사 — 공개 능력과 같은 범위(전 플레이어 아군 캐릭터)·동률 선택.
                var cands = new List<Card>();
                foreach (PlayerState p in rt.Game.PlayersInPlayerOrder())
                {
                    if (p == null || p.Defeated) continue;
                    if (p.Identity != null) cands.Add(p.Identity);
                    cands.AddRange(p.Play.Where(c => c.Def != null && c.Def.Kind == CardType.Ally));
                }
                if (cands.Count == 0) return;
                int low = cands.Min(c => c.MaxHp - c.Damage);
                var tied = cands.Where(c => c.MaxHp - c.Damage == low).ToList();
                Card victim = tied.Count == 1 ? tied[0]
                    : rt.PickCharacter("피에 굶주린 자들(부스트) — 피해 1점을 받을 캐릭터", tied, true) ?? tied[0];
                bool wasAlly = victim.Def.Kind == CardType.Ally;
                PlayerState owner = rt.Game.PlayerOf(victim);
                rt.Say($"피에 굶주린 자들(부스트): 가장 상처가 깊은 {victim.Name}에게 피해 1");
                rt.Game.DealDamage(victim, 1, false, "피에 굶주린 자들 (부스트)");
                bool defeated = wasAlly ? !rt.Game.AllPlay.Contains(victim)
                                        : owner != null && owner.Defeated;
                if (!defeated) return;
            }
        }
    }

    /// <summary>24025 커럽터 — 당신이 조종하는 캐릭터 1명을 소진.</summary>
    [CardHandler("24025", Trigger = CardTrigger.Boost, Pack = "hood")]
    public sealed class W4BBoost_24025 : IBoostHandler
    {
        public void ResolveBoost(CardRuntime rt, Card boost, bool attackDealtDamage)
        {
            var cands = new List<Card>();
            if (rt.Identity != null) cands.Add(rt.Identity);
            cands.AddRange(rt.Play.Where(c => c.Def != null && c.Def.Kind == CardType.Ally));
            cands = cands.Where(c => !c.Exhausted).ToList();
            if (cands.Count == 0) { rt.Say("커럽터(부스트): 소진할 캐릭터가 없습니다."); return; }
            Card pick = cands.Count == 1 ? cands[0] : rt.PickCharacter("커럽터(부스트) — 소진할 캐릭터", cands, true);
            if (pick == null) pick = cands[0];
            pick.Exhausted = true;
            rt.Say($"커럽터(부스트): {Josa.Eul(pick.Name)} 소진시킵니다.");
        }
    }

    /// <summary>24027 미스터 피어 — 동료가 나올 때까지 덱 맨 위에서 버린다.</summary>
    [CardHandler("24027", Trigger = CardTrigger.Boost, Pack = "hood")]
    public sealed class W4BBoost_24027 : IBoostHandler
    {
        public void ResolveBoost(CardRuntime rt, Card boost, bool attackDealtDamage)
        {
            for (int i = 0; i < 60 && rt.Deck.Count > 0 && !rt.GameEnded; i++)
            {
                Card c = rt.Game.TopDiscardCandidate();   // 봇 검수(별건) — 공용 덱 위 버리기
                if (c == null) break;
                rt.Say($"미스터 피어(부스트): {c.Name}");
                if (c.Def != null && c.Def.Kind == CardType.Ally) break;
            }
        }
    }

    /// <summary>24029 잔혹한 의도 — 당신에게 뒷면 조우 카드 1장.</summary>
    [CardHandler("24029", Trigger = CardTrigger.Boost, Pack = "hood")]
    public sealed class W4BBoost_24029 : IBoostHandler
    {
        public void ResolveBoost(CardRuntime rt, Card boost, bool attackDealtDamage)
        {
            rt.Say("잔혹한 의도(부스트): 당신에게 뒷면 조우 카드 1장");
            rt.Game.HoodDealFacedown("잔혹한 의도 (부스트)");
        }
    }

    /// <summary>24032 결판내기 — 당신이 조종하는 캐릭터 각각에게 피해 1.</summary>
    [CardHandler("24032", Trigger = CardTrigger.Boost, Pack = "hood")]
    public sealed class W4BBoost_24032 : IBoostHandler
    {
        public void ResolveBoost(CardRuntime rt, Card boost, bool attackDealtDamage)
        {
            rt.Say("결판내기(부스트): 당신이 조종하는 캐릭터 각각에게 피해 1점");
            rt.Game.MtsDamageEachFriendlyCharacter(1, "결판내기 (부스트)");
        }
    }

    /// <summary>24043 비틀 — 당신이 조종하는 업그레이드 1장을 골라 버린다.</summary>
    [CardHandler("24043", Trigger = CardTrigger.Boost, Pack = "hood")]
    public sealed class W4BBoost_24043 : IBoostHandler
    {
        public void ResolveBoost(CardRuntime rt, Card boost, bool attackDealtDamage)
        {
            var ups = rt.Game.HoodControlledCards(CardType.Upgrade).Where(x => !x.Def.Permanent).ToList(); // 영속 제외
            if (ups.Count == 0) { rt.Say("비틀(부스트): 버릴 업그레이드가 없습니다."); return; }
            Card drop = ups.Count == 1 ? ups[0] : rt.PickCharacter("비틀(부스트) — 버릴 업그레이드", ups, true);
            if (drop == null) drop = ups[0];
            rt.Say($"비틀(부스트): {Josa.Eul(drop.Name)} 버립니다.");
            rt.Game.DiscardFromPlay(drop, "비틀 (부스트)");
        }
    }

    /// <summary>24044 부메랑 — 동료 1명에게 피해 2.</summary>
    [CardHandler("24044", Trigger = CardTrigger.Boost, Pack = "hood")]
    public sealed class W4BBoost_24044 : IBoostHandler
    {
        public void ResolveBoost(CardRuntime rt, Card boost, bool attackDealtDamage)
        {
            var cands = rt.Play.Where(c => c.Def != null && c.Def.Kind == CardType.Ally && c.Damage < c.MaxHp).ToList();
            if (cands.Count == 0) { rt.Say("부메랑(부스트): 동료가 없습니다."); return; }
            Card pick = cands.Count == 1 ? cands[0] : rt.PickCharacter("부메랑(부스트) — 피해 2", cands, true);
            if (pick == null) pick = cands[0];
            rt.Say($"부메랑(부스트): {pick.Name}에게 피해 2점");
            rt.DealDamage(pick, 2, "부메랑 (부스트)");
        }
    }

    /// <summary>24045 쇼커 — 공격 값이 가장 높은 캐릭터를 기절.</summary>
    [CardHandler("24045", Trigger = CardTrigger.Boost, Pack = "hood")]
    public sealed class W4BBoost_24045 : IBoostHandler
    {
        public void ResolveBoost(CardRuntime rt, Card boost, bool attackDealtDamage)
        {
            var cands = new List<Card>();
            if (rt.Identity != null) cands.Add(rt.Identity);
            cands.AddRange(rt.Play.Where(c => c.Def != null && c.Def.Kind == CardType.Ally));
            if (cands.Count == 0) return;
            int best = cands.Max(c => c == rt.Identity ? rt.HeroAtk : rt.Game.AllyAtk(c));
            var tied = cands.Where(c => (c == rt.Identity ? rt.HeroAtk : rt.Game.AllyAtk(c)) == best).ToList();
            Card pick = tied.Count == 1 ? tied[0]
                : (rt.PickCharacter("쇼커(부스트) — 기절시킬 캐릭터", tied, true) ?? tied[0]);
            if (pick == null) return;
            rt.AddStatus(pick, Status.Stunned, "기절");
            rt.Say($"쇼커(부스트): 공격 값이 가장 높은 {Josa.Eul(pick.Name)} 기절시킵니다.");
        }
    }

    /// <summary>24046 스피드 데몬 — 비용이 가장 낮은 서포트를 버린다.</summary>
    [CardHandler("24046", Trigger = CardTrigger.Boost, Pack = "hood")]
    public sealed class W4BBoost_24046 : IBoostHandler
    {
        public void ResolveBoost(CardRuntime rt, Card boost, bool attackDealtDamage)
        {
            var sups = rt.Play.Where(c => c.Def != null && !c.Def.Permanent && c.Def.Kind == CardType.Support).ToList(); // 영속 제외
            if (sups.Count == 0) { rt.Say("스피드 데몬(부스트): 서포트가 없습니다."); return; }
            int low = sups.Min(c => c.Def.Cost);
            var tied = sups.Where(c => c.Def.Cost == low).ToList();
            Card drop = tied.Count == 1 ? tied[0]
                : (rt.PickCharacter("스피드 데몬(부스트) — 버릴 서포트", tied, true) ?? tied[0]);
            rt.Say($"스피드 데몬(부스트): 비용이 가장 낮은 서포트 {Josa.Eul(drop.Name)} 버립니다.");
            rt.Game.DiscardFromPlay(drop, "스피드 데몬 (부스트)");
        }
    }

    /// <summary>24047 화이트 래빗 — 손에서 아이덴티티 고유 카드 1장을 골라 버린다.</summary>
    [CardHandler("24047", Trigger = CardTrigger.Boost, Pack = "hood")]
    public sealed class W4BBoost_24047 : IBoostHandler
    {
        public void ResolveBoost(CardRuntime rt, Card boost, bool attackDealtDamage)
        {
            var own = rt.Hand.Where(c => DeckRules.IsHeroSpecific(c.Def)).ToList();
            if (own.Count == 0) { rt.Say("화이트 래빗(부스트): 손에 아이덴티티 고유 카드가 없습니다."); return; }
            Card drop = own.Count == 1 ? own[0] : rt.PickCharacter("화이트 래빗(부스트) — 버릴 카드", own, true);
            if (drop == null) drop = own[0];
            rt.Say($"화이트 래빗(부스트): 손에서 {Josa.Eul(drop.Name)} 버립니다.");
            rt.Game.DiscardFromHand(drop, "화이트 래빗 (부스트)");
        }
    }

    /// <summary>24050 어두운 거래 — 부스트 카드 1장 추가(뽑을 때 처리).</summary>
    [CardHandler("24050", Trigger = CardTrigger.Boost, Pack = "hood")]
    public sealed class W4BBoost_24050 : IBoostHandler
    {
        public void ResolveBoost(CardRuntime rt, Card boost, bool attackDealtDamage)
        {
            rt.Say("어두운 거래(부스트): 이번 활성화에 부스트 카드 1장을 추가로 공개했습니다.");
        }
    }

    /// <summary>24052 압도적인 힘 — 부스트 카드 1장 추가(뽑을 때 처리).</summary>
    [CardHandler("24052", Trigger = CardTrigger.Boost, Pack = "hood")]
    public sealed class W4BBoost_24052 : IBoostHandler
    {
        public void ResolveBoost(CardRuntime rt, Card boost, bool attackDealtDamage)
        {
            rt.Say("압도적인 힘(부스트): 이번 활성화에 부스트 카드 1장을 추가로 공개했습니다.");
        }
    }

    /// <summary>24054 전면 분쇄 — 빌런이 공격 중이면 그 공격은 압살을 얻는다(공격 판정에서 처리).</summary>
    [CardHandler("24054", Trigger = CardTrigger.Boost, Pack = "hood")]
    public sealed class W4BBoost_24054 : IBoostHandler
    {
        public void ResolveBoost(CardRuntime rt, Card boost, bool attackDealtDamage)
        {
            if (rt.Game.LastBoostKind == BoostKind.Attack)
                rt.Say("전면 분쇄(부스트): 이번 공격은 압살을 얻습니다.");
        }
    }

    /// <summary>24059 도시 전체의 위기 — 이 카드의 '공개될 때' 능력을 처리한다(배반과 동일).</summary>
    [CardHandler("24059", Trigger = CardTrigger.Boost, Pack = "hood")]
    public sealed class W4BBoost_24059 : IBoostHandler
    {
        public void ResolveBoost(CardRuntime rt, Card boost, bool attackDealtDamage)
        {
            new CitywideCrisisHandler().ResolveWhenRevealed(rt, boost);
        }
    }

    /// <summary>24069 합동 작전 — 정예 하수인 수만큼 부스트 아이콘(아이콘 계산에서 처리).</summary>
    [CardHandler("24069", Trigger = CardTrigger.Boost, Pack = "hood")]
    public sealed class W4BBoost_24069 : IBoostHandler
    {
        public void ResolveBoost(CardRuntime rt, Card boost, bool attackDealtDamage)
        {
            int n = rt.Minions.Count(m => rt.Game.IsHoodElite(m));
            rt.Say($"합동 작전(부스트): [[정예]] 하수인 {n}명 → 부스트 아이콘 +{n}");
        }
    }

    /// <summary>24017 '이중 위협'의 공개 능력(부스트로도 같은 문장을 실행한다).</summary>
    internal static class Wave4BHelpers
    {
        public static void StunAndConfuse(CardRuntime rt, string source)
        {
            var cands = new List<Card>();
            if (rt.Identity != null) cands.Add(rt.Identity);
            cands.AddRange(rt.Play.Where(c => c.Def != null && c.Def.Kind == CardType.Ally));
            if (cands.Count == 0) return;
            Card stun = cands.Count == 1 ? cands[0] : rt.PickCharacter(source + " — 기절시킬 캐릭터", cands, true);
            if (stun == null) stun = cands[0];
            rt.AddStatus(stun, Status.Stunned, "기절");
            rt.Say($"{source}: {Josa.Eul(stun.Name)} 기절시킵니다.");
            if (rt.GameEnded) return;
            // 재검사 — "캐릭터 1명 기절. 캐릭터 1명 혼란"은 같은 캐릭터를 골라도 된다.
            Card conf = cands.Count == 1 ? cands[0] : rt.PickCharacter(source + " — 혼란시킬 캐릭터", cands, true);
            if (conf == null) conf = cands[0];
            rt.AddStatus(conf, Status.Confused, "혼란");
            rt.Say($"{source}: {Josa.Eul(conf.Name)} 혼란시킵니다.");
        }
    }
}
