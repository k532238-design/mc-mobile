using System;
using System.Collections.Generic;
using System.Linq;

namespace MarvelChampionsPC.Engine.Cards.Handlers
{
    /// <summary>
    /// v3.15.11 — 갤럭시의 수배자들(16) **★부스트 능력 30장**.
    ///
    /// 이 팩은 부스트 창에 ★ 문구(`boostText`)가 보이는데 해결 코드가 없어 아이콘만 더해지고 있었다
    /// (`V31510_AUDIT_WAVE3A_GMW.md` C1). `ResolveBoostEffects` → `Game.ResolveGmwBoost` →
    /// `CardSystem.TryBoost(…, "gmw")` 로 이 파일의 처리기가 불린다.
    ///
    /// 값 계산(부스트 아이콘 합계) 전에 끝나야 하는 세 장(16119·16120·16121·16133 — 이번 활성화 부스트 아이콘 +N)은
    /// `DrawBoostCards` 가 직접 처리하고 여기서는 로그만 남기지 않는다. 같은 이유로
    /// 16116·16138·16139·16184·16185(부스트 카드 1장 추가)는 `ExtraBoostCount` 가 처리한다.
    /// 16117·16132·16134(이번 활성화 공격에 압살·관통·원거리)는 `AttackHasPiercing`/`AttackHasRanged`/
    /// `AttackPlayerCore` 가 BoostCards 를 직접 본다.
    /// </summary>
    public static class Wave3GmwBoostHandlers
    {
    }

    /// <summary>16065 — 바둔 공병 — 바둔 함선의 "충전" 능력을 처리한다.</summary>
    [CardHandler("16065", Trigger = CardTrigger.Boost, Pack = "gmw")]
    public sealed class GmwBoost_16065 : IBoostHandler
    {
        public void ResolveBoost(CardRuntime rt, Card boost, bool attackDealtDamage)
        {
            rt.Say("바둔 공병(부스트): 바둔 함선의 \"충전\"을 처리합니다.");
            rt.Game.GmwChargeUp("바둔 공병 (부스트)");
        }
    }

    /// <summary>16074 — 생체도형 상 — 이 활성화가 끝난 뒤 이 카드를 공개한다(컬렉터에게 장착).</summary>
    [CardHandler("16074", Trigger = CardTrigger.Boost, Pack = "gmw")]
    public sealed class GmwBoost_16074 : IBoostHandler
    {
        public void ResolveBoost(CardRuntime rt, Card boost, bool attackDealtDamage)
        {
            if (rt.Game.Villain == null) return;
            rt.Say("생체도형 상(부스트): 이 카드를 공개해 컬렉터에게 장착합니다.");
            rt.Game.AttachToVillain(boost);
        }
    }

    /// <summary>16076 — 눈에 띄지 않는 상자 — 수집품이 3[per_hero]장 이하라면 덱 맨 위를 앞면으로 수집품에.</summary>
    [CardHandler("16076", Trigger = CardTrigger.Boost, Pack = "gmw")]
    public sealed class GmwBoost_16076 : IBoostHandler
    {
        public void ResolveBoost(CardRuntime rt, Card boost, bool attackDealtDamage)
        {
            Game g = rt.Game;
            int limit = 3 * g.PlayerCount;
            if (g.Collection.Count > limit) { g.Say($"눈에 띄지 않는 상자(부스트): 수집품이 {g.Collection.Count}장이라 효과가 없습니다."); return; }
            if (rt.Deck.Count == 0) g.RefillPlayerDeckIfEmpty();   // 구간15 P7 — 빈 덱은 재섞은 뒤 맨 위 카드
            if (rt.Deck.Count == 0) { g.Say("눈에 띄지 않는 상자(부스트): 덱이 비어 있습니다."); return; }
            Card top = rt.Deck[0];
            rt.Deck.RemoveAt(0);
            g.Say("눈에 띄지 않는 상자(부스트): 덱 맨 위 카드를 수집품에 넣습니다.");
            g.GmwPutIntoCollection(top);
        }
    }

    /// <summary>16086 — "이제 널 잡았다!" — 컬렉터에게 강인함 상태 카드를 준다.</summary>
    [CardHandler("16086", Trigger = CardTrigger.Boost, Pack = "gmw")]
    public sealed class GmwBoost_16086 : IBoostHandler
    {
        public void ResolveBoost(CardRuntime rt, Card boost, bool attackDealtDamage)
        {
            if (rt.Game.Villain == null) return;
            rt.Game.AddStatus(rt.Game.Villain, Status.Tough, "강인함");
            rt.Say("\"이제 널 잡았다!\"(부스트): 컬렉터에게 강인함을 줍니다.");
        }
    }

    /// <summary>16094~16098 — 네뷸라의 [[기법]] — 이 활성화가 끝난 뒤 장착하고 "특수"를 처리한다.</summary>
    [CardHandler("16094", Trigger = CardTrigger.Boost, Pack = "gmw")]
    [CardHandler("16095", Trigger = CardTrigger.Boost, Pack = "gmw")]
    [CardHandler("16096", Trigger = CardTrigger.Boost, Pack = "gmw")]
    [CardHandler("16097", Trigger = CardTrigger.Boost, Pack = "gmw")]
    [CardHandler("16098", Trigger = CardTrigger.Boost, Pack = "gmw")]
    public sealed class GmwBoost_NebulaTechnique : IBoostHandler
    {
        public void ResolveBoost(CardRuntime rt, Card boost, bool attackDealtDamage)
        {
            Game g = rt.Game;
            if (g.Villain == null) return;
            // 구간15 결정 — 부스트 카드로 뒤집힌 기법은 공개가 아니므로 쇄도가 없다.
            g.GmwAfterAttachmentEnter(boost, revealed: false);
            rt.Say($"{boost.Name}(부스트): 네뷸라에게 장착하고 \"특수\"를 처리합니다.");
            boost.Zone = Zone.Play;
            boost.Host = g.Villain;
            g.Villain.Attachments.Add(boost);
            g.GmwClearStatusOnStalwartGain(boost);   // 구간15 P4
            g.GmwResolveNebulaTechniqueSpecial(boost, rt.Active);
        }
    }

    /// <summary>16100 — 배럴 롤 — 네뷸라의 함선에 회피 카운터 1개.</summary>
    [CardHandler("16100", Trigger = CardTrigger.Boost, Pack = "gmw")]
    public sealed class GmwBoost_16100 : IBoostHandler
    {
        public void ResolveBoost(CardRuntime rt, Card boost, bool attackDealtDamage)
        {
            rt.Say("배럴 롤(부스트): 네뷸라의 함선에 회피 카운터 1개.");
            rt.Game.GmwNebulaShipTick();
        }
    }

    /// <summary>16109 — 유니버설 웨폰 — 고발자 로난에게 장착한다.</summary>
    [CardHandler("16109", Trigger = CardTrigger.Boost, Pack = "gmw")]
    public sealed class GmwBoost_16109 : IBoostHandler
    {
        public void ResolveBoost(CardRuntime rt, Card boost, bool attackDealtDamage)
        {
            if (rt.Game.Villain == null) return;
            rt.Say("유니버설 웨폰(부스트): 고발자 로난에게 장착합니다.");
            rt.Game.AttachToVillain(boost);
        }
    }

    /// <summary>16111 — 전력 차단 — 밀라노를 소진하거나 메인 음모에 위협 2.</summary>
    [CardHandler("16111", Trigger = CardTrigger.Boost, Pack = "gmw")]
    public sealed class GmwBoost_16111 : IBoostHandler
    {
        public void ResolveBoost(CardRuntime rt, Card boost, bool attackDealtDamage)
        {
            Game g = rt.Game;
            Card milano = g.GmwMilano;
            bool canMilano = milano != null && !milano.Exhausted;
            var p = new ChoicePrompt
            {
                Title = "전력 차단",
                Message = "밀라노를 소진하거나 메인 음모에 위협 2를 놓습니다.",
                PreviewCode = "16111",
                Cancelable = false
            };
            p.Add("밀라노를 소진합니다", "milano", null, canMilano);
            p.Add("메인 음모에 위협 2를 놓습니다", "threat");
            int pick = GmwShipPay.PickOrFirstEnabled(rt, p);
            if (pick == 0 && canMilano)
            {
                milano.Exhausted = true;
                rt.Say("전력 차단(부스트): 밀라노를 소진합니다.");
            }
            else
            {
                g.PlaceThreat(g.MainScheme, 2, "전력 차단 (부스트)");
                rt.Say("전력 차단(부스트): 메인 음모에 위협 2.");
            }
        }
    }

    /// <summary>16114 — 일편단심의 분노 — 파워 스톤을 고발자 로난에게 장착한다.</summary>
    [CardHandler("16114", Trigger = CardTrigger.Boost, Pack = "gmw")]
    public sealed class GmwBoost_16114 : IBoostHandler
    {
        public void ResolveBoost(CardRuntime rt, Card boost, bool attackDealtDamage)
        {
            Game g = rt.Game;
            if (g.Villain == null) return;
            Card stone = g.GmwPowerStoneCard();
            if (stone == null) { g.Say("일편단심의 분노(부스트): 파워 스톤을 찾지 못했습니다."); return; }
            if (stone.Host != null) stone.Host.Attachments.Remove(stone);
            stone.Zone = Zone.Play;
            stone.Host = g.Villain;
            g.Villain.Attachments.Add(stone);
            g.Say("일편단심의 분노(부스트): 파워 스톤을 고발자 로난에게 장착합니다.");
            g.RecalcIdentity();
        }
    }

    /// <summary>16118 — 바둔 병졸 — 이 카드를 당신과 교전하는 상태로 플레이에 놓는다.</summary>
    [CardHandler("16118", Trigger = CardTrigger.Boost, Pack = "gmw")]
    public sealed class GmwBoost_16118 : IBoostHandler
    {
        public void ResolveBoost(CardRuntime rt, Card boost, bool attackDealtDamage)
        {
            rt.Say("바둔 병졸(부스트): 이 카드를 교전 상태로 플레이에 놓습니다.");
            rt.Game.PutMinion(boost, false);
        }
    }

    /// <summary>16135 — 사이오닉 유령 — 이 카드를 당신과 교전하는 상태로 플레이에 놓는다.</summary>
    [CardHandler("16135", Trigger = CardTrigger.Boost, Pack = "gmw")]
    public sealed class GmwBoost_16135 : IBoostHandler
    {
        public void ResolveBoost(CardRuntime rt, Card boost, bool attackDealtDamage)
        {
            rt.Say("사이오닉 유령(부스트): 이 카드를 교전 상태로 플레이에 놓습니다.");
            rt.Game.PutMinion(boost, false);
        }
    }

    /// <summary>16137 — 스타샤크 — 당신이 조종하는 각 캐릭터에게 피해 1.</summary>
    [CardHandler("16137", Trigger = CardTrigger.Boost, Pack = "gmw")]
    public sealed class GmwBoost_16137 : IBoostHandler
    {
        public void ResolveBoost(CardRuntime rt, Card boost, bool attackDealtDamage)
        {
            rt.Say("스타샤크(부스트): 당신이 조종하는 각 캐릭터에게 피해 1.");
            foreach (Card a in rt.Play.Where(c => c.Def != null && c.Def.Kind == CardType.Ally).ToList())
            {
                if (rt.Game.GameEnded) break;
                rt.Game.DealDamage(a, 1, false, "스타샤크 (부스트)");
            }
            if (!rt.Game.GameEnded && rt.Identity != null) rt.Game.DealDamage(rt.Identity, 1, false, "스타샤크 (부스트)");
        }
    }

    /// <summary>16140 — 경보를 울려라 — 이 카드를 공개한다(부가 음모로 플레이).</summary>
    [CardHandler("16140", Trigger = CardTrigger.Boost, Pack = "gmw")]
    public sealed class GmwBoost_16140 : IBoostHandler
    {
        public void ResolveBoost(CardRuntime rt, Card boost, bool attackDealtDamage)
        {
            rt.Say("경보를 울려라(부스트): 이 카드를 공개합니다.");
            // 웨이브3 GMW 재검사 — 부스트 문구가 "이 카드를 공개합니다"라 공개 배치로 놓는다.
            rt.Game.PutSideScheme(boost, "경보를 울려라 (부스트)", true);
        }
    }

    /// <summary>16183 — 바둔 현상금 사냥꾼 — 이 카드를 당신과 교전하는 상태로 플레이에 놓는다.</summary>
    [CardHandler("16183", Trigger = CardTrigger.Boost, Pack = "gmw")]
    public sealed class GmwBoost_16183 : IBoostHandler
    {
        public void ResolveBoost(CardRuntime rt, Card boost, bool attackDealtDamage)
        {
            rt.Say("바둔 현상금 사냥꾼(부스트): 이 카드를 교전 상태로 플레이에 놓습니다.");
            rt.Game.PutMinion(boost, false);
        }
    }
}
