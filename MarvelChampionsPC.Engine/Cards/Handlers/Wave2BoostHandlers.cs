using System;
using System.Collections.Generic;
using System.Linq;

namespace MarvelChampionsPC.Engine.Cards.Handlers
{
    /// <summary>
    /// v3.15.7 — 라이즈 오브 레드 스컬(04) **★부스트 능력 21장**.
    ///
    /// 이 팩은 부스트 창에 ★ 문구(`boostText`)가 보이는데 해결 코드가 없어 아이콘만 더해지고 있었다
    /// (`V3156_AUDIT_TRORS.md` C2). `ResolveBoostEffects` → `Game.ResolveWave2Boost` →
    /// `CardSystem.TryBoost(…, "wave2")` 로 이 파일의 처리기가 불린다.
    ///
    /// 값 계산(공격력·암약력)이 이미 끝난 뒤에 불리는 카드가 둘 있다:
    ///  · 04116(이번 활성화 공·암 +N) — `DrawBoostCards` 가 미리 적용한다.
    ///  · 04146(활성화 뒤 빌런 공격) — `ResolveBoostEffects` 끝에서 실행한다.
    ///  · 04027(이 공격 관통) — `AttackHasPiercing` 이 BoostCards 를 직접 본다.
    /// 나머지는 여기서 그대로 해결한다.
    /// </summary>
    public static class Wave2BoostHandlers
    {
    }

    /// <summary>04027 — 크로스파이어 — 관통은 공격 시점 판정(AttackHasPiercing)이 처리하고, 여기서는 로그만 남긴다.</summary>
    [CardHandler("04027", Trigger = CardTrigger.Boost, Pack = "wave2")]
    public sealed class Wave2Boost_04027 : IBoostHandler
    {
        public void ResolveBoost(CardRuntime rt, Card boost, bool attackDealtDamage)
        {
            // 공격 중에 해결되면 그 공격이 관통을 얻는다 — 피해 전 판정은 AttackHasPiercing 이 이미 했다.
            rt.Say("크로스파이어(부스트): 이번 공격은 관통을 얻습니다.");
        }
    }

    /// <summary>04068 — 못처럼 단단한 — 빌런에게 강인함, 줄 수 없으면 피해 3 치료.</summary>
    [CardHandler("04068", Trigger = CardTrigger.Boost, Pack = "wave2")]
    public sealed class Wave2Boost_04068 : IBoostHandler
    {
        public void ResolveBoost(CardRuntime rt, Card boost, bool attackDealtDamage)
        {
            Game g = rt.Game;
            if (g.Villain == null) return;
            if (!g.Villain.Tough)
            {
                g.AddStatus(g.Villain, Status.Tough, "강인함");
                g.Say("못처럼 단단한(부스트): 빌런에게 강인함 상태 카드를 줍니다.");
            }
            else
            {
                g.Heal(g.Villain, 3);
                g.Say("못처럼 단단한(부스트): 이미 강인함이라 대신 피해 3점을 치료합니다.");
            }
        }
    }

    /// <summary>04080~04083 — 업소빙 맨 환경 4장 — ★: 이 카드를 플레이에 놓는다.</summary>
    [CardHandler("04080", Trigger = CardTrigger.Boost, Pack = "wave2")]
    [CardHandler("04081", Trigger = CardTrigger.Boost, Pack = "wave2")]
    [CardHandler("04082", Trigger = CardTrigger.Boost, Pack = "wave2")]
    [CardHandler("04083", Trigger = CardTrigger.Boost, Pack = "wave2")]
    public sealed class Wave2Boost_Environment : IBoostHandler
    {
        public void ResolveBoost(CardRuntime rt, Card boost, bool attackDealtDamage)
        {
            Game g = rt.Game;
            if (g.Scenario == null || g.Scenario.Setup != "absorbing_man") return;
            g.Say($"{boost.Name}(부스트): 이 카드를 플레이에 놓습니다.");
            g.PutEnvironment(boost);
        }
    }

    /// <summary>04084 — 쇠사슬 추 — ★: 이 카드를 공개한다(업소빙 맨에게 장착).</summary>
    [CardHandler("04084", Trigger = CardTrigger.Boost, Pack = "wave2")]
    public sealed class Wave2Boost_04084 : IBoostHandler
    {
        public void ResolveBoost(CardRuntime rt, Card boost, bool attackDealtDamage)
        {
            Game g = rt.Game;
            if (g.Villain == null) return;
            g.Say("쇠사슬 추(부스트): 이 카드를 공개해 업소빙 맨에게 장착합니다.");
            g.AttachToVillain(boost);
        }
    }

    /// <summary>04085 — 지연 작전 — ★: 지연 카운터가 5개 이상이면 간접 피해 1.</summary>
    [CardHandler("04085", Trigger = CardTrigger.Boost, Pack = "wave2")]
    public sealed class Wave2Boost_04085 : IBoostHandler
    {
        public void ResolveBoost(CardRuntime rt, Card boost, bool attackDealtDamage)
        {
            Game g = rt.Game;
            int delay = g.MainScheme != null ? g.MainScheme.Counters : 0;
            if (delay < 5) { g.Say("지연 작전(부스트): 지연 카운터가 5개 미만이라 효과가 없습니다."); return; }
            g.Say("지연 작전(부스트): 지연 카운터 5개 이상 → 간접 피해 1점");
            g.AssignDamage(1, "지연 작전 (부스트)");
        }
    }

    /// <summary>04088 — 꿰뚫는 가시 — ★: 업소빙 맨이 [[돌]] 또는 [[나무]] 특성이면 당신은 기절.</summary>
    [CardHandler("04088", Trigger = CardTrigger.Boost, Pack = "wave2")]
    public sealed class Wave2Boost_04088 : IBoostHandler
    {
        public void ResolveBoost(CardRuntime rt, Card boost, bool attackDealtDamage)
        {
            Game g = rt.Game;
            if (g.Villain == null || g.Identity == null) return;
            if (g.HasTrait(g.Villain, "Stone") || g.HasTrait(g.Villain, "Wood"))
            {
                g.AddStatus(g.Identity, Status.Stunned, "기절");
                g.Say("꿰뚫는 가시(부스트): 업소빙 맨이 돌·나무 특성을 가져 당신은 기절합니다.");
            }
            else g.Say("꿰뚫는 가시(부스트): 업소빙 맨이 돌·나무 특성이 없어 효과가 없습니다.");
        }
    }

    /// <summary>04090 — 얼음 손아귀 — ★: 업소빙 맨이 [[얼음]] 또는 [[금속]] 특성이면 그에게 강인함.</summary>
    [CardHandler("04090", Trigger = CardTrigger.Boost, Pack = "wave2")]
    public sealed class Wave2Boost_04090 : IBoostHandler
    {
        public void ResolveBoost(CardRuntime rt, Card boost, bool attackDealtDamage)
        {
            Game g = rt.Game;
            if (g.Villain == null) return;
            if (g.HasTrait(g.Villain, "Ice") || g.HasTrait(g.Villain, "Metal"))
            {
                g.AddStatus(g.Villain, Status.Tough, "강인함");
                g.Say("얼음 손아귀(부스트): 업소빙 맨이 얼음·금속 특성을 가져 강인함을 얻습니다.");
            }
            else g.Say("얼음 손아귀(부스트): 업소빙 맨이 얼음·금속 특성이 없어 효과가 없습니다.");
        }
    }

    /// <summary>04092 — 초흡수 능력 — ★: 이 카드를 공개한다(부가 음모로 플레이).</summary>
    [CardHandler("04092", Trigger = CardTrigger.Boost, Pack = "wave2")]
    public sealed class Wave2Boost_04092 : IBoostHandler
    {
        public void ResolveBoost(CardRuntime rt, Card boost, bool attackDealtDamage)
        {
            Game g = rt.Game;
            g.Say("초흡수 능력(부스트): 이 카드를 공개해 부가 음모로 플레이에 놓습니다.");
            g.PutSideScheme(boost, "초흡수 능력 (부스트)");
            g.RefreshEnvironmentTraits();
        }
    }

    /// <summary>04101 — 하이드라 사냥꾼 — ★: 히어로면 피해 1, 아니면 메인 음모에 위협 1.</summary>
    [CardHandler("04101", Trigger = CardTrigger.Boost, Pack = "wave2")]
    public sealed class Wave2Boost_04101 : IBoostHandler
    {
        public void ResolveBoost(CardRuntime rt, Card boost, bool attackDealtDamage)
        {
            Game g = rt.Game;
            if (g.Form == Form.Hero)
            {
                g.Say("하이드라 사냥꾼(부스트): 히어로 형태라 피해 1점을 받습니다.");
                g.HitIdentity(1, "하이드라 사냥꾼 (부스트)");
            }
            else
            {
                g.Say("하이드라 사냥꾼(부스트): 일상 형태라 메인 음모에 위협 1을 놓습니다.");
                g.PlaceThreat(g.MainScheme, 1, "하이드라 사냥꾼 (부스트)");
            }
        }
    }

    /// <summary>04114 — 궁극의 생체종 — ★: 빌런에게 강인함.</summary>
    [CardHandler("04114", Trigger = CardTrigger.Boost, Pack = "wave2")]
    public sealed class Wave2Boost_04114 : IBoostHandler
    {
        public void ResolveBoost(CardRuntime rt, Card boost, bool attackDealtDamage)
        {
            Game g = rt.Game;
            if (g.Villain == null) return;
            g.AddStatus(g.Villain, Status.Tough, "강인함");
            g.Say("궁극의 생체종(부스트): 빌런에게 강인함 상태 카드를 줍니다.");
        }
    }

    /// <summary>04115 — 졸라의 돌연변이 — ★: 이 카드를 조우 덱에 섞는다.</summary>
    [CardHandler("04115", Trigger = CardTrigger.Boost, Pack = "wave2")]
    public sealed class Wave2Boost_04115 : IBoostHandler
    {
        public void ResolveBoost(CardRuntime rt, Card boost, bool attackDealtDamage)
        {
            rt.Game.ShuffleBoostCardIntoEncounterDeck(boost, "졸라의 돌연변이(부스트)");
        }
    }

    /// <summary>04116 — 광폭 돌연변이 — ★의 값 보정은 DrawBoostCards 가 처리한다(여기서는 중복 방지).</summary>
    [CardHandler("04116", Trigger = CardTrigger.Boost, Pack = "wave2")]
    public sealed class Wave2Boost_04116 : IBoostHandler
    {
        public void ResolveBoost(CardRuntime rt, Card boost, bool attackDealtDamage)
        {
            // 실험 카운터·공격/암약 보정은 부스트를 뽑을 때(DrawBoostCards) 이미 적용했다.
        }
    }

    /// <summary>04121 — 기술적 강화 — ★: 메인 음모에 실험 카운터 1.</summary>
    [CardHandler("04121", Trigger = CardTrigger.Boost, Pack = "wave2")]
    public sealed class Wave2Boost_04121 : IBoostHandler
    {
        public void ResolveBoost(CardRuntime rt, Card boost, bool attackDealtDamage)
        {
            Game g = rt.Game;
            if (g.MainScheme == null) return;
            g.MainScheme.Counters++;
            g.Say($"기술적 강화(부스트): 실험 카운터 +1 (총 {g.MainScheme.Counters})");
        }
    }

    /// <summary>04131 — 하이드라 엑소 병사 — ★: 빌런에게 강인함(추가 부스트 1장은 DrawBoostCards 가 뽑았다).</summary>
    [CardHandler("04131", Trigger = CardTrigger.Boost, Pack = "wave2")]
    public sealed class Wave2Boost_04131 : IBoostHandler
    {
        public void ResolveBoost(CardRuntime rt, Card boost, bool attackDealtDamage)
        {
            Game g = rt.Game;
            if (g.Villain == null) return;
            g.AddStatus(g.Villain, Status.Tough, "강인함");
            g.Say("하이드라 엑소 병사(부스트): 빌런에게 강인함 상태 카드를 줍니다. (부스트 카드 1장 추가는 뽑을 때 처리)");
        }
    }

    /// <summary>04132 — 레드 스컬의 루거 — ★: 레드 스컬에게 장착.</summary>
    [CardHandler("04132", Trigger = CardTrigger.Boost, Pack = "wave2")]
    public sealed class Wave2Boost_04132 : IBoostHandler
    {
        public void ResolveBoost(CardRuntime rt, Card boost, bool attackDealtDamage)
        {
            Game g = rt.Game;
            if (g.Villain == null) return;
            g.Say("레드 스컬의 루거(부스트): 레드 스컬에게 장착합니다.");
            g.AttachToVillain(boost);
        }
    }

    /// <summary>04136 — 앙숙 — ★: 당신이 조종하는 캐릭터 1명을 소진.</summary>
    [CardHandler("04136", Trigger = CardTrigger.Boost, Pack = "wave2")]
    public sealed class Wave2Boost_04136 : IBoostHandler
    {
        public void ResolveBoost(CardRuntime rt, Card boost, bool attackDealtDamage)
        {
            Game g = rt.Game;
            var chars = new List<Card>();
            if (g.Identity != null && !g.Identity.Exhausted) chars.Add(g.Identity);
            chars.AddRange(g.Play.Where(x => x.Def != null && x.Def.Kind == CardType.Ally && !x.Exhausted));
            if (chars.Count == 0) { g.Say("앙숙(부스트): 소진할 캐릭터가 없습니다."); return; }
            Card pick = chars.Count == 1 ? chars[0] : g.PickCharacter("앙숙(부스트) — 소진할 캐릭터", chars, true);
            if (pick == null) return;
            pick.Exhausted = true;
            g.Say($"앙숙(부스트): {pick.Name} 소진");
        }
    }

    /// <summary>04137 — 거짓 소문 퍼뜨리기 — ★: 레드 스컬에게 강인함.</summary>
    [CardHandler("04137", Trigger = CardTrigger.Boost, Pack = "wave2")]
    public sealed class Wave2Boost_04137 : IBoostHandler
    {
        public void ResolveBoost(CardRuntime rt, Card boost, bool attackDealtDamage)
        {
            Game g = rt.Game;
            if (g.Villain == null) return;
            g.AddStatus(g.Villain, Status.Tough, "강인함");
            g.Say("거짓 소문 퍼뜨리기(부스트): 레드 스컬에게 강인함 상태 카드를 줍니다.");
        }
    }

    /// <summary>04146 — 하이드라 제트 병사 — ★: 히어로면 이번 활성화 뒤 빌런이 공격(부스트 없음).</summary>
    [CardHandler("04146", Trigger = CardTrigger.Boost, Pack = "wave2")]
    public sealed class Wave2Boost_04146 : IBoostHandler
    {
        public void ResolveBoost(CardRuntime rt, Card boost, bool attackDealtDamage)
        {
            Game g = rt.Game;
            if (g.Form != Form.Hero) { g.Say("하이드라 제트 병사(부스트): 일상 형태라 추가 공격이 없습니다."); return; }
            g.Wave2PendingJetAttacks++;   // 부스트 카드 정리 뒤 ResolveBoostEffects 가 장수만큼 실행한다
        }
    }
}
