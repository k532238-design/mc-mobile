using System;
using System.Collections.Generic;
using System.Linq;

namespace MarvelChampionsPC.Engine.Cards.Handlers
{
    /// <summary>
    /// v3.15.12 — 매드 타이탄의 그림자(21) **★부스트 능력 25장**.
    ///
    /// 이 팩은 `boostText` 만 있고 해결 코드가 없어 아이콘만 더해지고 있었다
    /// (`V31511_AUDIT_WAVE4A_MTS.md` C1). `ResolveBoostEffects` → `Game.ResolveMtsBoost` →
    /// `CardSystem.TryBoost(…, "mts")` 로 이 파일의 처리기가 불린다.
    ///
    /// 값 계산(부스트 아이콘 합계) 전에 끝나야 하는 세 장은 `DrawBoostCards` 가 직접 처리하고
    /// 여기서는 로그만 남긴다 — 21151(승리 영역 부가 음모 수만큼 아이콘) ·
    /// 21122·21175([[인피니티 스톤]] 덱 맨 위를 부스트처럼). 부스트 카드 1장 추가는
    /// `ExtraBoostCount` 가 21127·21176 을 본다.
    /// </summary>
    public static class Wave4MtsBoostHandlers
    {
    }

    /// <summary>21027 방사능 인간 — 당신이 조종하는 캐릭터 각각에게 피해 1.</summary>
    [CardHandler("21027", Trigger = CardTrigger.Boost, Pack = "mts")]
    public sealed class MtsBoost_21027 : IBoostHandler
    {
        public void ResolveBoost(CardRuntime rt, Card boost, bool attackDealtDamage)
        {
            rt.Say("방사능 인간(부스트): 당신이 조종하는 캐릭터 각각에게 피해 1점");
            rt.Game.MtsDamageEachFriendlyCharacter(1, "방사능 인간 (부스트)");
        }
    }

    /// <summary>21068 진리의 보편 교회 — 이 카드를 공개한다(부가 음모로 플레이).</summary>
    [CardHandler("21068", Trigger = CardTrigger.Boost, Pack = "mts")]
    public sealed class MtsBoost_21068 : IBoostHandler
    {
        public void ResolveBoost(CardRuntime rt, Card boost, bool boolUnused)
        {
            rt.Say("진리의 보편 교회(부스트): 이 카드를 공개합니다.");
            rt.Game.PutSideScheme(boost, "진리의 보편 교회 (부스트)");
        }
    }

    /// <summary>21069 진리의 광신도 — 당신과 교전 상태로 플레이.</summary>
    [CardHandler("21069", Trigger = CardTrigger.Boost, Pack = "mts")]
    public sealed class MtsBoost_21069 : IBoostHandler
    {
        public void ResolveBoost(CardRuntime rt, Card boost, bool attackDealtDamage)
        {
            rt.Say("진리의 광신도(부스트): 당신과 교전 상태로 플레이 영역에 놓습니다.");
            rt.Game.PutMinion(boost, false);
            if (boost != null && rt.Active != null) boost.EngagedWith = rt.Active;
        }
    }

    /// <summary>21089 블랙 오더 보병 — 빌런에게 강인함.</summary>
    [CardHandler("21089", Trigger = CardTrigger.Boost, Pack = "mts")]
    public sealed class MtsBoost_21089 : IBoostHandler
    {
        public void ResolveBoost(CardRuntime rt, Card boost, bool attackDealtDamage)
        {
            if (rt.Villain == null) return;
            rt.AddStatus(rt.Villain, Status.Tough, "강인함");
            rt.Say("블랙 오더 보병(부스트): 빌런이 강인함 상태가 됩니다.");
        }
    }

    /// <summary>21090 아웃라이더 — 손에서 카드 1장을 무작위로 버린다.</summary>
    [CardHandler("21090", Trigger = CardTrigger.Boost, Pack = "mts")]
    public sealed class MtsBoost_21090 : IBoostHandler
    {
        public void ResolveBoost(CardRuntime rt, Card boost, bool attackDealtDamage)
        {
            if (rt.Hand.Count == 0) { rt.Say("아웃라이더(부스트): 손패가 없습니다."); return; }
            Card lost = rt.Hand[rt.Game.Rng.Next(rt.Hand.Count)];
            rt.Say($"아웃라이더(부스트): 손에서 {Josa.Eul(lost.Name)} 무작위로 버립니다.");
            rt.Game.DiscardFromHand(lost, "아웃라이더 (부스트)");
        }
    }

    /// <summary>
    /// 21106 프록시마의 힘 · 21107 코버스의 교활함 —
    /// 이번 활성화에 한해 **다른 빌런**의 암약·공격을 이 빌런의 값에 더한다(타워 디펜스).
    /// </summary>
    [CardHandler("21106", Trigger = CardTrigger.Boost, Pack = "mts")]
    [CardHandler("21107", Trigger = CardTrigger.Boost, Pack = "mts")]
    public sealed class MtsBoost_21106_21107 : IBoostHandler
    {
        public void ResolveBoost(CardRuntime rt, Card boost, bool attackDealtDamage)
        {
            Game g = rt.Game;
            if (!g.IsTowerDefense || g.Villain == null || g.CrewVillains.Count < 2) return;
            int atk = 0, sch = 0;
            foreach (Card v in g.CrewVillains)
            {
                if (v == null || v == g.Villain || v.Def == null) continue;
                // 웨이브4 재검사 — 장착물 보정까지 포함한 다른 빌런의 실제 값.
                atk += Math.Max(0, g.CrewAtk(v) + v.TempAtk);
                sch += Math.Max(0, g.CrewSch(v));
            }
            if (atk == 0 && sch == 0) return;
            g.VillainTempAtkBonus += atk;
            g.VillainTempSchBonus += sch;
            rt.Say($"{boost.Name}(부스트): 이번 활성화에 다른 빌런의 암약 +{sch} · 공격 +{atk}");
        }
    }

    /// <summary>21108 피로 맺어진 유대 — 활성 빌런의 피해 2를 치료하고 강인함.</summary>
    [CardHandler("21108", Trigger = CardTrigger.Boost, Pack = "mts")]
    public sealed class MtsBoost_21108 : IBoostHandler
    {
        public void ResolveBoost(CardRuntime rt, Card boost, bool attackDealtDamage)
        {
            if (rt.Villain == null) return;
            rt.Heal(rt.Villain, 2);
            rt.AddStatus(rt.Villain, Status.Tough, "강인함");
            rt.Say("피로 맺어진 유대(부스트): 빌런의 피해 2를 치료하고 강인함을 줍니다.");
        }
    }

    /// <summary>21109 불의 비 — 이 공격으로 동료가 격파되었다면 어벤져스 타워에 피해 3.</summary>
    [CardHandler("21109", Trigger = CardTrigger.Boost, Pack = "mts")]
    public sealed class MtsBoost_21109 : IBoostHandler
    {
        public void ResolveBoost(CardRuntime rt, Card boost, bool attackDealtDamage)
        {
            if (!rt.Game.MtsAllyDefeatedThisActivation)
            {
                rt.Say("불의 비(부스트): 이번 공격으로 격파된 동료가 없어 효과가 없습니다.");
                return;
            }
            rt.Say("불의 비(부스트): 이번 공격으로 동료가 격파 → 어벤져스 타워에 피해 3");
            rt.Game.TdDamageTower(3, "불의 비 (부스트)");
        }
    }

    /// <summary>21121 데비안트 증후군 — 타노스에게 강인함.</summary>
    [CardHandler("21121", Trigger = CardTrigger.Boost, Pack = "mts")]
    public sealed class MtsBoost_21121 : IBoostHandler
    {
        public void ResolveBoost(CardRuntime rt, Card boost, bool attackDealtDamage)
        {
            if (rt.Villain == null) return;
            if (rt.Villain.Tough) { rt.Say("데비안트 증후군(부스트): 이미 강인함 상태입니다."); return; }
            rt.AddStatus(rt.Villain, Status.Tough, "강인함");
            rt.Say("데비안트 증후군(부스트): 타노스가 강인함 상태가 됩니다.");
        }
    }

    /// <summary>"나는 불가피하다"(21122) — 스톤 덱 맨 위 부스트 아이콘은 DrawBoostCards 가 처리한다.</summary>
    [CardHandler("21122", Trigger = CardTrigger.Boost, Pack = "mts")]
    public sealed class MtsBoost_21122 : IBoostHandler
    {
        public void ResolveBoost(CardRuntime rt, Card boost, bool attackDealtDamage)
        {
            rt.Say("\"나는 불가피하다\"(부스트): 인피니티 스톤 덱 맨 위 카드의 부스트 아이콘을 적용했습니다.");
        }
    }

    /// <summary>21123 매드 타이탄 — 이 공격으로 동료가 격파되었다면 스톤 덱 맨 위를 플레이 영역에.</summary>
    [CardHandler("21123", Trigger = CardTrigger.Boost, Pack = "mts")]
    public sealed class MtsBoost_21123 : IBoostHandler
    {
        public void ResolveBoost(CardRuntime rt, Card boost, bool attackDealtDamage)
        {
            if (!rt.Game.MtsAllyDefeatedThisActivation)
            {
                rt.Say("매드 타이탄(부스트): 이번 공격으로 격파된 동료가 없어 효과가 없습니다.");
                return;
            }
            rt.Say("매드 타이탄(부스트): 이번 공격으로 동료가 격파 → 인피니티 스톤 덱 맨 위를 플레이 영역에");
            rt.Game.MtsDrawStone("매드 타이탄 (부스트)");
        }
    }

    /// <summary>21125 코버스 글레이브 — 동료 또는 서포트 1장을 버린다.</summary>
    [CardHandler("21125", Trigger = CardTrigger.Boost, Pack = "mts")]
    public sealed class MtsBoost_21125 : IBoostHandler
    {
        public void ResolveBoost(CardRuntime rt, Card boost, bool attackDealtDamage)
        {
            // 웨이브4 재검사 C — 영속 카드는 버릴 수 없어 후보에서 뺀다.
            var cands = rt.Game.HoodControlledCards(CardType.Ally, CardType.Support)
                .Where(c => c.Def != null && !c.Def.Permanent).ToList();   // 구간21 재검수 — 장착분 포함
            if (cands.Count == 0) { rt.Say("코버스 글레이브(부스트): 버릴 동료·서포트가 없습니다."); return; }
            Card drop = cands.Count == 1 ? cands[0] : rt.PickCharacter("코버스 글레이브(부스트) — 버릴 카드", cands, true);
            if (drop == null) drop = cands[0];
            rt.Say($"코버스 글레이브(부스트): {Josa.Eul(drop.Name)} 버립니다.");
            rt.Game.DiscardFromPlay(drop, "코버스 글레이브 (부스트)");
        }
    }

    /// <summary>21126 프록시마 미드나이트 — 동료 또는 업그레이드 1장을 버린다.</summary>
    [CardHandler("21126", Trigger = CardTrigger.Boost, Pack = "mts")]
    public sealed class MtsBoost_21126 : IBoostHandler
    {
        public void ResolveBoost(CardRuntime rt, Card boost, bool attackDealtDamage)
        {
            // 웨이브4 재검사 C — 영속 카드는 버릴 수 없어 후보에서 뺀다.
            var cands = rt.Game.HoodControlledCards(CardType.Ally, CardType.Upgrade)
                .Where(c => c.Def != null && !c.Def.Permanent).ToList();   // 구간21 재검수 — 장착 업그레이드 포함
            if (cands.Count == 0) { rt.Say("프록시마 미드나이트(부스트): 버릴 동료·업그레이드가 없습니다."); return; }
            Card drop = cands.Count == 1 ? cands[0] : rt.PickCharacter("프록시마 미드나이트(부스트) — 버릴 카드", cands, true);
            if (drop == null) drop = cands[0];
            rt.Say($"프록시마 미드나이트(부스트): {Josa.Eul(drop.Name)} 버립니다.");
            rt.Game.DiscardFromPlay(drop, "프록시마 미드나이트 (부스트)");
        }
    }

    /// <summary>21127 에보니 모 — 이 적에게 부스트 카드 1장을 추가로(뽑을 때 처리).</summary>
    [CardHandler("21127", Trigger = CardTrigger.Boost, Pack = "mts")]
    public sealed class MtsBoost_21127 : IBoostHandler
    {
        public void ResolveBoost(CardRuntime rt, Card boost, bool attackDealtDamage)
        {
            rt.Say("에보니 모(부스트): 부스트 카드 1장을 추가로 공개했습니다.");
        }
    }

    /// <summary>21146 나이트소드 · 21147 헬라의 왕관 · 21148 헬라의 망토 — 헬라에게 장착.</summary>
    [CardHandler("21146", Trigger = CardTrigger.Boost, Pack = "mts")]
    [CardHandler("21147", Trigger = CardTrigger.Boost, Pack = "mts")]
    [CardHandler("21148", Trigger = CardTrigger.Boost, Pack = "mts")]
    public sealed class MtsBoost_21146_8 : IBoostHandler
    {
        public void ResolveBoost(CardRuntime rt, Card boost, bool attackDealtDamage)
        {
            if (rt.Villain == null) return;
            string vc = rt.Villain.Def != null ? rt.Villain.Def.Code : "";
            bool helaGear = boost.Def.Code == "21146" || boost.Def.Code == "21147" || boost.Def.Code == "21148";
            bool okVillain = helaGear ? (vc == "21136a" || vc == "21136b" || vc == "21137a" || vc == "21137b")
                : (vc == "21160" || vc == "21161" || vc == "21162" || vc == "21163" || vc == "21164");
            if (!okVillain) { rt.Say($"{boost.Name}(부스트): 장착할 빌런이 없습니다."); return; }
            rt.Say($"{boost.Name}(부스트): {rt.Villain.Name}에게 장착합니다.");
            rt.Game.AttachToVillain(boost);
        }
    }

    /// <summary>21149 헬라의 영역 — 이 공격으로 동료가 격파되었다면 메인 음모에 위협 2.</summary>
    [CardHandler("21149", Trigger = CardTrigger.Boost, Pack = "mts")]
    public sealed class MtsBoost_21149 : IBoostHandler
    {
        public void ResolveBoost(CardRuntime rt, Card boost, bool attackDealtDamage)
        {
            if (!rt.Game.MtsAllyDefeatedThisActivation)
            {
                rt.Say("헬라의 영역(부스트): 이번 공격으로 격파된 동료가 없어 효과가 없습니다.");
                return;
            }
            rt.Say("헬라의 영역(부스트): 이번 공격으로 동료가 격파 → 메인 음모에 위협 2");
            rt.Game.PlaceThreat(rt.MainScheme, 2, "헬라의 영역 (부스트)");
        }
    }

    /// <summary>21151 니플헤임의 황야 — 부스트 아이콘은 DrawBoostCards 가 승리 영역 수만큼 더한다.</summary>
    [CardHandler("21151", Trigger = CardTrigger.Boost, Pack = "mts")]
    public sealed class MtsBoost_21151 : IBoostHandler
    {
        public void ResolveBoost(CardRuntime rt, Card boost, bool attackDealtDamage)
        {
            int n = rt.Game.VictoryDisplay.Count(c => c != null && c.Def != null && c.Def.Kind == CardType.SideScheme);
            rt.Say($"니플헤임의 황야(부스트): 승리 영역의 부가 음모 {n}장만큼 부스트 아이콘을 얻었습니다.");
        }
    }

    /// <summary>21157 서리 거인 — 빌런 공격이 캐릭터에게 피해를 주면 그 캐릭터를 기절.</summary>
    [CardHandler("21157", Trigger = CardTrigger.Boost, Pack = "mts")]
    public sealed class MtsBoost_21157 : IBoostHandler
    {
        public void ResolveBoost(CardRuntime rt, Card boost, bool attackDealtDamage)
        {
            // 구간21 E3 — "캐릭터에게 피해"라 동료가 방어해 맞은 경우도 포함한다.
            //   빌런 단계 경로는 attackDealtDamage를 아이덴티티 피해로만 계산하므로
            //   실제 피해받은 캐릭터 기록(LastAttackDamagedCharacter)을 함께 본다.
            // 부스트 공개(DrawBoostCards)가 LastAttackFromVillain을 초기화하므로
            // 활성화 종류·활성화 적으로 "빌런이 공격 중"을 판정한다.
            if (rt.Game.LastBoostKind != BoostKind.Attack) return;
            if (rt.Game.BoostActivatingEnemy != null && rt.Game.BoostActivatingEnemy != rt.Villain) return;
            var victims = rt.Game.LastAttackDamagedCharacters != null && rt.Game.LastAttackDamagedCharacters.Count > 0
                ? rt.Game.LastAttackDamagedCharacters.Distinct().ToList()
                : (rt.Game.LastAttackDamagedCharacter != null ? new List<Card> { rt.Game.LastAttackDamagedCharacter } : new List<Card>());
            if (!attackDealtDamage && victims.Count == 0) return;
            if (victims.Count == 0 && rt.Identity != null) victims.Add(rt.Identity);
            foreach (Card victim in victims)
            {
                rt.AddStatus(victim, Status.Stunned, "기절");
                rt.Say($"서리 거인(부스트): {Josa.Eul(victim.Name)} 기절시킵니다.");
            }
        }
    }

    /// <summary>21170 로키의 지팡이 · 21171 로키의 왕관 — 로키에게 장착.</summary>
    [CardHandler("21170", Trigger = CardTrigger.Boost, Pack = "mts")]
    [CardHandler("21171", Trigger = CardTrigger.Boost, Pack = "mts")]
    public sealed class MtsBoost_21170_1 : IBoostHandler
    {
        public void ResolveBoost(CardRuntime rt, Card boost, bool attackDealtDamage)
        {
            if (rt.Villain == null) return;
            string vc = rt.Villain.Def != null ? rt.Villain.Def.Code : "";
            bool helaGear = boost.Def.Code == "21146" || boost.Def.Code == "21147" || boost.Def.Code == "21148";
            bool okVillain = helaGear ? (vc == "21136a" || vc == "21136b" || vc == "21137a" || vc == "21137b")
                : (vc == "21160" || vc == "21161" || vc == "21162" || vc == "21163" || vc == "21164");
            if (!okVillain) { rt.Say($"{boost.Name}(부스트): 장착할 빌런이 없습니다."); return; }
            rt.Say($"{boost.Name}(부스트): {rt.Villain.Name}에게 장착합니다.");
            rt.Game.AttachToVillain(boost);
        }
    }

    /// <summary>21172 로키의 망토 — ★문구 없음(부스트 아이콘 2).</summary>
    [CardHandler("21172", Trigger = CardTrigger.Boost, Pack = "mts")]
    public sealed class MtsBoost_21172 : IBoostHandler
    {
        public void ResolveBoost(CardRuntime rt, Card boost, bool attackDealtDamage)
        {
            rt.Say("로키의 망토(부스트): 추가 효과 없음 (부스트 아이콘 2).");
        }
    }

    /// <summary>21175 무한한 장난 — 스톤 덱 맨 위 아이콘은 DrawBoostCards 가 처리한다.</summary>
    [CardHandler("21175", Trigger = CardTrigger.Boost, Pack = "mts")]
    public sealed class MtsBoost_21175 : IBoostHandler
    {
        public void ResolveBoost(CardRuntime rt, Card boost, bool attackDealtDamage)
        {
            rt.Say("무한한 장난(부스트): 인피니티 스톤 덱 맨 위 카드의 부스트 아이콘을 적용했습니다.");
        }
    }

    /// <summary>21176 책략가 — 로키에게 부스트 카드 1장 추가(뽑을 때) + 강인함.</summary>
    [CardHandler("21176", Trigger = CardTrigger.Boost, Pack = "mts")]
    public sealed class MtsBoost_21176 : IBoostHandler
    {
        public void ResolveBoost(CardRuntime rt, Card boost, bool attackDealtDamage)
        {
            if (rt.Villain == null) return;
            rt.AddStatus(rt.Villain, Status.Tough, "강인함");
            rt.Say("책략가(부스트): 부스트 카드 1장을 추가로 공개하고, 로키가 강인함 상태가 됩니다.");
        }
    }
}
