using System;
using System.Collections.Generic;
using System.Linq;

namespace MarvelChampionsPC.Engine.Cards.Handlers
{
    /// <summary>
    /// Wave 1(그린 고블린 시나리오) 조우 카드 핸들러 — 배반·부스트·하수인·부가 음모·장착·의무.
    ///
    /// 기존 `Wave1.cs` 의 switch 본문을 **그대로** 옮겼다. 로그 문구·호출 순서·연출을 바꾸지 않는다.
    /// 조우 카드는 `--card-golden`(플레이어 카드 전용)의 대상이 아니므로, `golden_solo` 12/12 와
    /// 2인 스모크, 그리고 같은 시나리오의 조우 덱 공개 순서로 확인한다.
    /// </summary>
    public static class Wave1EncounterHandlers
    {
    }

    // ══════════════════════════════════════════════ 배반 — 공개될 때

    /// <summary>하이드라 만세!(03030) — 하이드라 하수인이 모두 공격하고, 없으면 하수인 하나를 불러온다.</summary>
    [CardHandler("03030", Trigger = CardTrigger.Treachery)]
    public sealed class HailHydraHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card c)
        {
            Game g = rt.Game;
            bool any = false;
            // v1.8.7 — 일상(AlterEgo) 형태에서는 하이드라 하수인이 공격하지 않는다.
            // 공격이 없었으므로 '공격받지 않은 플레이어'로서 하이드라 하수인을 찾아 교전 상태로 놓는다.
            if (g.Form == Form.Hero)
            {
                foreach (Card m in g.Minions.Where(x => (x.Def.Traits ?? "").Contains("Hydra")
                        && (x.EngagedWith == null || x.EngagedWith == g.Active)).ToList())
                {
                    if (g.GameEnded) break;
                    // v3.15.19 — 기절·소진으로 공격이 일어나지 않으면 '공격받지 않은 플레이어'다.
                    if (!m.Stunned && !m.Exhausted) any = true;
                    g.Say($"하이드라 만세!: {m.Name}이(가) 공격합니다.");
                    g.MinionAttack(m);
                }
            }
            else
            {
                g.Say("하이드라 만세!: 일상 형태라 하이드라 하수인이 공격하지 않습니다. (대체 효과)");
            }
            if (!any)
            {
                // v3.15.19 — 조우 덱·버린 더미에서 [[하이드라]] 하수인을 찾아 고른다.
                //  (전에는 코드 3종만 고정 순서로 찾고, 없으면 하이드라 병사를 새로 만들어 냈다.
                //   찾을 수 없으면 아무것도 놓지 않고 덱만 섞는다.)
                var candidates = g.EncounterDeck.Concat(g.EncounterDiscard)
                    .Where(x => x.Def.Kind == CardType.Minion && g.HasTrait(x, "Hydra")
                                && !g.DuplicateUniqueInPlay(x)).ToList();
                Card found = candidates.Count == 0 ? null
                    : candidates.Count == 1 ? candidates[0]
                    : g.PickSearchCandidate("하이드라 만세! — 교전 상태로 놓을 하이드라 하수인", candidates);
                if (found != null)
                {
                    g.EncounterDeck.Remove(found);
                    g.EncounterDiscard.Remove(found);
                    found.Zone = Zone.Play;
                    g.PutMinion(found, false);   // v3.15.8 — puts it into play
                }
                else g.Say("하이드라 만세!: 조우 덱·버린 더미에 [[하이드라]] 하수인이 없습니다.");
                g.Shuffle(g.EncounterDeck);
            }
        }
    }

    /// <summary>수확(05029) — [[페르소나]] 서포트를 모두 소진하고 그 수만큼 빌런 피해를 치료(없으면 쇄도).</summary>
    [CardHandler("05029", Trigger = CardTrigger.Treachery)]
    public sealed class HarvestHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card c)
        {
            Game g = rt.Game;
            // v3.15.19 — "each [[Persona]] support in play"라 다른 플레이어의 서포트도 포함하고,
            //  "heal 1 damage for each support exhausted this way"라 이미 소진된 서포트는 세지 않는다.
            //  (전에는 자기 서포트만 보고, 이미 소진된 것도 세어 치료하고 쇄도도 하지 않았다.)
            var personas = g.AllPlay.Where(p => p.Def.Kind == CardType.Support && (p.Def.Traits ?? "").Contains("Persona")).ToList();
            int n = 0;
            foreach (Card p in personas) { if (p.Exhausted) continue; p.Exhausted = true; n++; }
            if (n > 0)
            {
                g.Say($"수확: 페르소나 서포트 {n}장 소진 → 빌런 피해 {n} 치료");
                g.Heal(g.Villain, n);
            }
            else g.Surge(c.Name);
        }
    }

    /// <summary>일상다반사(02012) — 악명 2개를 놓고, 범죄 조직이 없으면(광기 상태) 대신 광기를 2 제거.</summary>
    [CardHandler("02012", Trigger = CardTrigger.Treachery)]
    public sealed class DailyLifeHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card c)
        {
            Game g = rt.Game;
            if (!g.AddInfamy(2)) g.RemoveMadness(2);
        }
    }

    /// <summary>광기의 천재(02013) — 그린 고블린 면이면 공격, 노먼 면이면 악명만큼 덱을 버린다.</summary>
    [CardHandler("02013", Trigger = CardTrigger.Treachery)]
    public sealed class MadGeniusHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card c)
        {
            Game g = rt.Game;
            if (g.IsGoblinSide)
            {
                // 원문: 남은 체력이 가장 적은 "히어로"를 공격한다. 히어로 형태인 플레이어가 없거나
                // 기절 등으로 공격이 이루어지지 않으면 쇄도를 얻는다(노먼 면에는 쇄도 문구가 없다).
                var heroes = g.Players
                    .Where(p => !p.Defeated && p.Form == Form.Hero && p.Identity != null).ToList();
                PlayerState target = null;
                if (heroes.Count > 0)
                {
                    int minHp = heroes.Min(p => p.Identity.MaxHp - p.Identity.Damage);
                    var tied = heroes.Where(p => p.Identity.MaxHp - p.Identity.Damage == minHp).ToList();
                    // 남은 체력이 가장 적은 히어로가 여럿이면 첫 번째 플레이어가 고른다(RRG v1.8 p.40).
                    target = tied.Count == 1 ? tied[0] : null;
                    if (target == null)
                    {
                        var prompt = new ChoicePrompt
                        {
                            Title = "광기의 천재",
                            Message = "남은 체력이 가장 적은 히어로가 여럿입니다. 첫 번째 플레이어가 공격 대상을 고릅니다.",
                            PreviewCode = "02013",
                            CancelLabel = null   // 동률이면 반드시 골라야 한다 — 취소 버튼 없음
                        };
                        foreach (PlayerState tp in tied) prompt.Add(tp.Label);
                        int k = g.Choose(prompt);
                        target = k >= 0 && k < tied.Count ? tied[k] : tied[0];
                    }
                }
                bool noAttack = target == null || g.Villain == null || g.Villain.Stunned || g.GameEnded;
                if (target != null)
                {
                    g.Say($"광기의 천재: 그린 고블린이 남은 체력이 가장 적은 히어로({target.Label})를 공격합니다.");
                    using (g.As(target)) g.VillainAttacks("광기의 천재");
                    // 구간4 — 공격이 취소돼 실제 공격이 없었으면 쇄도를 얻는다.
                    if (!g.LastVillainAttackMade) noAttack = true;
                }
                else if (g.Villain != null && g.Villain.Stunned)
                {
                    // 공격 시도 자체가 기절 제거로 대체된다.
                    g.Villain.Status &= ~Status.Stunned;
                    g.Say("광기의 천재: 그린 고블린이 기절 상태라 공격하지 못합니다. (기절 제거)");
                }
                if (noAttack && !g.GameEnded) g.Surge(c.Name);
            }
            else
            {
                int n = g.Infamy;
                g.DiscardTopCards(n, "광기의 천재");
            }
        }
    }

    /// <summary>하늘에서의 죽음(02029) — 암약이면 위협, 공격이면 공격력 +단계.</summary>
    [CardHandler("02029", Trigger = CardTrigger.Treachery)]
    public sealed class DeathFromAboveHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card c)
        {
            Game g = rt.Game;
            int x = g.VillainStage + 1;
            if (g.Form == Form.AlterEgo)
            {
                // 정식 암약 절차(혼란·히스테리 추가 부스트·★부스트 순서)를 그대로 탄다.
                g.Say($"하늘에서의 죽음: 그린 고블린이 암약력 +{x}로 암약합니다.");
                g.VillainTempSchBonus += x;
                try { g.VillainScheming("하늘에서의 죽음"); }
                finally { g.VillainTempSchBonus -= x; }
            }
            else
            {
                g.Say($"하늘에서의 죽음: 그린 고블린이 공격력 +{x}로 공격합니다.");
                g.VillainAttacks("하늘에서의 죽음", false, x);
            }
        }
    }

    /// <summary>네가 보인다(02030) — 그린 고블린이 공격한다(일상 형태면 부스트 없이).</summary>
    [CardHandler("02030", Trigger = CardTrigger.Treachery)]
    public sealed class ISeeYouHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card c)
        {
            Game g = rt.Game;
            g.Say("네가 보인다: 그린 고블린이 당신을 공격합니다.");
            if (g.Form == Form.AlterEgo)
            {
                g.Say("일상 형태이므로 이 활성화에는 부스트 카드를 주지 않습니다.");
                int before = g.Identity.Damage;
                g.AttackPlayer(g.VillainAtk, false, false, "네가 보인다", true, g.Villain);
                // 구간4 — 기절·취소로 실제 공격이 없었으면 '공격한 뒤' 반응은 발동하지 않는다.
                // 부스트가 없어도 실제 공격이 있었으면 강제 반응은 발동한다.
                if (!g.GameEnded && g.LastAttackPlayerMade)
                    g.AfterVillainAttackWave1(g.Identity.Damage > before, g.Villain != null ? g.Villain.Def.Ko : "네가 보인다");
            }
            else
            {
                g.VillainAttacks("네가 보인다");
            }
        }
    }

    /// <summary>과신(02031) — 암약/공격 뒤 3 이상이면 쇄도.</summary>
    [CardHandler("02031", Trigger = CardTrigger.Treachery)]
    public sealed class OverconfidenceHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card c)
        {
            Game g = rt.Game;
            // v3.15.23 — 활성화 전후 총량 비교를 버리고, 활성화 자체가 놓은 위협/입힌
            // 피해만 따로 센 측정 프레임(LastActivationMeasure)으로 판정한다. 음모 완료로
            // 사라진 위협, 부스트 ★·보복 등 부수 피해는 섞이지 않는다. 동료가 방어해
            // 받은 피해와 압살 초과 이전분은 공격 피해라 센다. 강인함으로 방지된 피해는
            // "놓인 피해"가 아니라 세지 않는다.
            if (g.Form == Form.AlterEgo)
            {
                g.VillainScheming("과신");
                if (g.LastActivationMeasure.ThreatPlaced >= 3) g.Surge(c.Name);
            }
            else
            {
                g.VillainAttacks("과신");
                if (g.LastActivationMeasure.DamageDealt >= 3) g.Surge(c.Name);
            }
        }
    }

    /// <summary>사악한 야망(02032) — 조우 덱 위에서 단계×2장을 버리고, 고블린 하수인이면 피해 3 또는 놓기.</summary>
    [CardHandler("02032", Trigger = CardTrigger.Treachery)]
    public sealed class SinisterAmbitionHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card c)
        {
            Game g = rt.Game;
            int x = 2 * (g.VillainStage + 1);
            for (int i = 0; i < x && !g.GameEnded; i++)
            {
                Card top = g.TopEncounter();
                if (top == null) break;
                g.Say($"사악한 야망: {top.Name}을(를) 버립니다.");
                if (top.Def.Kind == CardType.Minion && Game.TraitsContain(top.Def.Traits, "Goblin"))
                {
                    var p = new ChoicePrompt
                    {
                        Title = "사악한 야망",
                        Message = $"{top.Name}이(가) 버려졌습니다. 피해 3점을 받거나 그 하수인을 플레이에 놓는 것을 고릅니다.",
                        PreviewCode = top.Def.Code,
                        Cancelable = false, CancelLabel = null   // 2026-12-24 — 둘 중 하나를 반드시 고른다
                    };
                    p.Add("피해 3점을 받는다");
                    p.Add($"{top.Name}을(를) 교전 상태로 놓는다");
                    // v1.8.9 — 버린 카드 '그 자체'를 놓는다(복사본을 만들지 않는다).
                    if (g.Choose(p) == 0) { g.ToEncounterDiscard(top); g.HitIdentity(3, "사악한 야망"); }
                    else g.PutMinion(top, false);   // v3.15.8 — put that minion into play
                }
                else g.ToEncounterDiscard(top);
            }
        }
    }

    /// <summary>협박(02035) — 원하는 자원 2개를 내지 않으면 빌런이 부스트 카드를 1장 더 받는다.</summary>
    [CardHandler("02035", Trigger = CardTrigger.Treachery)]
    public sealed class ThreatenHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card c)
        {
            Game g = rt.Game;
            var req = new PaymentRequest
            {
                Title = "협박",
                Message = "원하는 종류의 자원 2개를 소비하지 않으면 빌런이 부스트 카드를 1장 더 받습니다.",
                Card = c.Def,
                Cost = 2,
                CancelLabel = "자원을 쓰지 않는다"
            };
            req.Options.AddRange(g.BuildPaymentOptions(null));
            PaymentResult pay = g.Ui.Pay(req);
            if (pay != null && !pay.Cancelled && pay.Total >= 2)
            {
                g.ApplyPayment(pay, 2);
                g.Say("협박: 자원을 소비해 막아냅니다.");
            }
            else
            {
                g.VillainExtraBoostCards += 1;
                g.Say("협박: 빌런이 다음 활성화에 부스트 카드를 1장 더 받습니다.");
            }
        }
    }

    /// <summary>재생 치료(02036) — 빌런 피해를 단계×2 치료, 치료하지 못했으면 쇄도.</summary>
    [CardHandler("02036", Trigger = CardTrigger.Treachery)]
    public sealed class HealingFactorHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card c)
        {
            Game g = rt.Game;
            int before = g.Villain.Damage;
            g.Heal(g.Villain, 2 * (g.VillainStage + 1));
            if (g.Villain.Damage == before) g.Surge(c.Name);
        }
    }

    /// <summary>협공(02039) — 빌런과 당신과 교전 중인 각 하수인이 차례로 공격한다(일상 형태면 쇄도).</summary>
    [CardHandler("02039", Trigger = CardTrigger.Treachery)]
    public sealed class GangUpHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card c)
        {
            Game g = rt.Game;
            if (g.Form == Form.AlterEgo) { g.Surge(c.Name); return; }
            g.Say("협공: 빌런과 당신과 교전 중인 각 하수인이 당신을 공격합니다.");
            g.VillainAttacks("협공");
            // 당신과 교전 중인 하수인만, 하수인 공격 절차(고블린 네이션·글라이더 보정, 공격한 뒤 강제 반응)를 탄다.
            foreach (Card m in g.Minions.Where(m => m.EngagedWith == g.Active).ToList())   // 구간4 — 당신과 교전 중인 하수인만
            {
                if (g.GameEnded) break;
                g.MinionAttack(m, false, false);
            }
        }
    }

    /// <summary>꼬리 휘두르기(02040) — 스콜피온이 있으면 그가 공격, 아니면 기절.</summary>
    [CardHandler("02040", Trigger = CardTrigger.Treachery)]
    public sealed class TailSwipeHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card c)
        {
            Game g = rt.Game;
            Card scorpion = g.Minions.FirstOrDefault(m => m.Def.Code == "02038");
            if (scorpion != null && g.Form == Form.Hero && !scorpion.Stunned && !scorpion.Exhausted)
            {
                g.Say("꼬리 휘두르기: 스콜피온이 공격합니다.");
                g.MinionAttack(scorpion, false, false);
            }
            else if (scorpion != null && g.Form == Form.Hero && scorpion.Stunned && !scorpion.Exhausted)
            {
                // 공격이 이루어지지 않았으므로 당신은 기절한다(스콜피온의 기절도 제거된다).
                scorpion.Status &= ~Status.Stunned;
                g.AddStatus(g.Identity, Status.Stunned, "기절");
                g.Say("꼬리 휘두르기: 스콜피온이 기절 상태라 공격이 이루어지지 않아 당신은 기절합니다.");
            }
            else
            {
                g.AddStatus(g.Identity, Status.Stunned, "기절");
                g.Say("꼬리 휘두르기: 공격이 이루어지지 않아 당신은 기절합니다.");
            }
        }
    }

    /// <summary>전자기 펄스(02043) — 조우 덱을 최대 7장 버리고 일렉트로를 찾으면 놓는다.</summary>
    [CardHandler("02043", Trigger = CardTrigger.Treachery)]
    public sealed class ElectromagneticPulseHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card c)
        {
            Game g = rt.Game;
            bool found = false;
            for (int i = 0; i < 7; i++)
            {
                Card top = g.TopEncounter();
                if (top == null) break;
                g.ToEncounterDiscard(top);
                g.Say($"전자기 펄스: {top.Name}을(를) 버립니다.");
                if (top.Def.Code == "02042") found = true;
            }
            if (found) { Card e = g.TakeFromEncounter("02042"); if (e != null) { e.Zone = Zone.Play; g.PutMinion(e, false); } }   // v3.15.8 — put him into play
            else g.Surge(c.Name);
        }
    }

    /// <summary>번개(02044) — 조우 덱 2장의 부스트 아이콘만큼 간접 피해.</summary>
    [CardHandler("02044", Trigger = CardTrigger.Treachery)]
    public sealed class LightningHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card c)
        {
            Game g = rt.Game;
            int icons = 0;
            for (int i = 0; i < 2; i++)
            {
                Card top = g.TopEncounter();
                if (top == null) break;
                icons += top.Def.Boost;
                g.ToEncounterDiscard(top);
            }
            g.Say($"번개: 부스트 아이콘 {icons}개 → 간접 피해 {icons}");
            if (icons > 0) g.AssignDamage(icons, "번개");   // v1.8.9 — 간접 피해는 나누어 받는다
        }
    }

    /// <summary>전기 충격 요법(02045) — 조우 덱 1[per_hero]장의 부스트 아이콘만큼 빌런을 치료.</summary>
    [CardHandler("02045", Trigger = CardTrigger.Treachery)]
    public sealed class ElectroshockTherapyHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card c)
        {
            Game g = rt.Game;
            int icons = 0;
            for (int i = 0; i < g.PlayerCount; i++)
            {
                Card top = g.TopEncounter();
                if (top == null) break;
                icons += top.Def.Boost;
                g.ToEncounterDiscard(top);
            }
            g.Say($"전기 충격 요법: 부스트 아이콘 {icons}개 → 빌런 피해 {icons} 치료");
            if (icons > 0) g.Heal(g.Villain, icons);
        }
    }

    // ══════════════════════════════════════════════ 부스트 ★ 효과

    /// <summary>악명/광기를 1 움직이는 부스트 카드들 — 청부업자·사설 경비 전문가·붕괴하는 다리·뇌물·일상다반사.</summary>
    [CardHandler("02007", Trigger = CardTrigger.Boost)]
    [CardHandler("02008", Trigger = CardTrigger.Boost)]
    [CardHandler("02009", Trigger = CardTrigger.Boost)]
    [CardHandler("02011", Trigger = CardTrigger.Boost)]
    [CardHandler("02012", Trigger = CardTrigger.Boost)]
    public sealed class InfamyBoostHandler : IBoostHandler
    {
        public void ResolveBoost(CardRuntime rt, Card boost, bool attackDealtDamage)
        {
            Game g = rt.Game;
            if (!g.AddInfamy(1)) g.RemoveMadness(1);
        }
    }

    /// <summary>고블린 기사(02022) 부스트 — 이 카드 자체를 조우 덱에 섞는다.</summary>
    [CardHandler("02022", Trigger = CardTrigger.Boost)]
    public sealed class GoblinKnightBoostHandler : IBoostHandler
    {
        public void ResolveBoost(CardRuntime rt, Card boost, bool attackDealtDamage)
        {
            rt.Game.ShuffleBoostCardIntoEncounterDeck(boost, "고블린 기사(부스트)");
        }
    }

    /// <summary>고블린 병사(02023)·고블린 노예(02024) 부스트 — 이 카드 자체를 교전 상태로 놓는다.</summary>
    [CardHandler("02023", Trigger = CardTrigger.Boost)]
    [CardHandler("02024", Trigger = CardTrigger.Boost)]
    public sealed class GoblinMinionBoostHandler : IBoostHandler
    {
        public void ResolveBoost(CardRuntime rt, Card boost, bool attackDealtDamage)
        {
            rt.Game.PutMinion(boost, false);   // v3.15.8 — ★부스트: put into play
        }
    }

    /// <summary>괴물(02025)·고블린 네이션(02027) 부스트 — 네이션은 부가 음모로, 괴물은 조우 덱으로.</summary>
    [CardHandler("02025", Trigger = CardTrigger.Boost)]
    [CardHandler("02027", Trigger = CardTrigger.Boost)]
    public sealed class GoblinNationBoostHandler : IBoostHandler
    {
        public void ResolveBoost(CardRuntime rt, Card boost, bool attackDealtDamage)
        {
            Game g = rt.Game;
            if (boost.Def.Code == "02027")
            {
                // 'Put Goblin Nation into play' — 부스트 카드 그 자체가 부가 음모가 된다.
                g.PutSideScheme(boost, "고블린 네이션", false);   // v3.15.8 — ★부스트: put into play
            }
            else
            {
                // 02025 — 활성화가 끝나면 이 카드를 조우 덱에 섞는다.
                g.ShuffleBoostCardIntoEncounterDeck(boost, "괴물(부스트)");
            }
        }
    }

    /// <summary>사악한 야망(02032) 부스트 — 추가 효과 없음(카드가 스스로 처리).</summary>
    [CardHandler("02032", Trigger = CardTrigger.Boost)]
    public sealed class NoBoostEffectHandler : IBoostHandler
    {
        public void ResolveBoost(CardRuntime rt, Card boost, bool attackDealtDamage)
        {
        }
    }

    /// <summary>협박(02035) 부스트 — 이번 활성화 동안 부스트 카드를 1장 더 받는다.</summary>
    /// <remarks>v3.15.6 — "이번 활성화"이므로 추가 카드는 `ExtraBoostCount`(즉시 1장)로 뽑는다.
    ///  전에는 `VillainExtraBoostCards`(다음 활성화)를 올려 이번 활성화에는 효과가 없었다.</remarks>
    [CardHandler("02035", Trigger = CardTrigger.Boost)]
    public sealed class ThreatenBoostHandler : IBoostHandler
    {
        public void ResolveBoost(CardRuntime rt, Card boost, bool attackDealtDamage)
        {
            // 추가 1장은 DrawBoostCards 가 이미 뽑았다(ExtraBoostCount). 여기서는 로그만 남긴다.
            rt.Game.Say("협박(부스트): 이번 활성화 동안 부스트 카드를 1장 더 받았습니다.");
        }
    }

    /// <summary>재생 치료(02036) 부스트 — 빌런 피해 2 치료.</summary>
    [CardHandler("02036", Trigger = CardTrigger.Boost)]
    public sealed class HealingFactorBoostHandler : IBoostHandler
    {
        public void ResolveBoost(CardRuntime rt, Card boost, bool attackDealtDamage)
        {
            rt.Game.Heal(rt.Game.Villain, 2);
        }
    }

    /// <summary>꼬리 훔치기(02040) 부스트 — 당신은 기절.</summary>
    [CardHandler("02040", Trigger = CardTrigger.Boost)]
    public sealed class TailSwipeBoostHandler : IBoostHandler
    {
        public void ResolveBoost(CardRuntime rt, Card boost, bool attackDealtDamage)
        {
            rt.Game.AddStatus(rt.Game.Identity, Status.Stunned, "기절");
        }
    }

    /// <summary>일렉트로(02042)·전자기 펄스(02043)·번개(02044)·전기 충격 요법(02045) 부스트 — 조우 덱 3장 버리기.</summary>
    [CardHandler("02042", Trigger = CardTrigger.Boost)]
    [CardHandler("02043", Trigger = CardTrigger.Boost)]
    [CardHandler("02044", Trigger = CardTrigger.Boost)]
    [CardHandler("02045", Trigger = CardTrigger.Boost)]
    public sealed class EncounterMillBoostHandler : IBoostHandler
    {
        public void ResolveBoost(CardRuntime rt, Card boost, bool attackDealtDamage)
        {
            Game g = rt.Game;
            for (int i = 0; i < 3; i++)
            {
                Card top = g.TopEncounter();
                if (top == null) break;
                g.ToEncounterDiscard(top);
            }
            g.Say($"{boost.Name}(부스트): 조우 덱에서 카드 3장을 버립니다.");
        }
    }

    /// <summary>하늘에서의 죽음(02029) 부스트 — 추가 효과 없음.</summary>
    [CardHandler("02029", Trigger = CardTrigger.Boost)]
    public sealed class NoBoostEffectHandler2 : IBoostHandler
    {
        public void ResolveBoost(CardRuntime rt, Card boost, bool attackDealtDamage)
        {
        }
    }

    /// <summary>네가 보인다(02030) 부스트 — 교전 중인 [[고블린]] 하수인이 있으면 부스트 아이콘 +1.</summary>
    /// <remarks>v3.15.6 — 아이콘 +1 은 `DrawBoostCards` 의 합산 단계에서 적용한다(전에는 로그만 남아 피해에 반영되지 않았다).
    ///  조건도 "플레이 영역의 아무 고블린"이 아니라 "**당신과 교전 중인** 고블린 하수인"이다.</remarks>
    [CardHandler("02030", Trigger = CardTrigger.Boost)]
    public sealed class ISeeYouBoostHandler : IBoostHandler
    {
        public void ResolveBoost(CardRuntime rt, Card boost, bool attackDealtDamage)
        {
            // 아이콘 가산은 DrawBoostCards 가 처리한다(로그도 거기서 남는다).
        }
    }

    /// <summary>에디슨의 거대 로봇(05028) — 히어로 행동: [mental] 자원 1개를 소비해 이번 단계 동안 본문을 무효로 만든다.</summary>
    [CardHandler("05028", Trigger = CardTrigger.Activate)]
    public sealed class GiantRobotHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card)
        {
            Game g = rt.Game;
            Card c = card;
            if (g.Form != Form.Hero)
            {
                g.Say("에디슨의 거대 로봇: 히어로 행동은 히어로 형태에서만 사용할 수 있습니다.");
                g.Ui.Sound(SoundKind.Deny);
                return;
            }
            if (g.Wave1IsBlankedThisPhase(c))
            {
                g.Say("에디슨의 거대 로봇: 이미 이번 단계 동안 본문이 무효입니다.");
                g.Ui.Sound(SoundKind.Deny);
                return;
            }
            var mental = g.BuildPaymentOptions(null).Where(o => o.Type == "mental" || o.Type == "wild").ToList();
            if (mental.Count == 0)
            {
                g.Say("에디슨의 거대 로봇: [mental] 자원이 없습니다.");
                g.Ui.Sound(SoundKind.Deny);
                return;
            }
            var req = new PaymentRequest
            {
                Title = "에디슨의 거대 로봇",
                Message = "[mental] 자원 1개를 소비해 이번 단계가 끝날 때까지 이 카드의 본문을 무효로 만듭니다.",
                Card = c.Def,
                Cost = 1,
                RequireMix = "m",
                CancelLabel = "취소"
            };
            req.Options.AddRange(mental);
            PaymentResult pay = g.Ui.Pay(req);
            if (pay == null || pay.Cancelled || !Game.PaymentMeets(req, pay)) return;
            g.ApplyPayment(pay, 1);
            g.Wave1BlankTextThisPhase(c);
            g.Say("에디슨의 거대 로봇: 이번 단계 동안 본문이 무효가 됩니다(피해를 받을 수 있습니다).");
            g.Ui.Refresh();
        }
    }

    // ══════════════════════════════════════════════ 하수인

    /// <summary>청부업자(02007) — 빌런에게 부스트 카드 1장 또는 범죄 조직에 악명 2개.</summary>
    [CardHandler("02007", Trigger = CardTrigger.MinionEnter)]
    public sealed class ContractorHandler : IMinionEnterHandler
    {
        public void OnMinionEnter(CardRuntime rt, Card c)
        {
            if (!rt.IsRevealed) return;   // v3.15.8 — When Revealed 전용: 찾아서 놓기(put into play)에는 발동하지 않는다
            Game g = rt.Game;
            var p = new ChoicePrompt
            {
                Title = "청부업자",
                Message = "빌런에게 뒷면 부스트 카드 1장을 주거나, 범죄 조직에 악명 카운터 2개를 놓는 것을 고릅니다.",
                PreviewCode = "02007",
                Cancelable = false, CancelLabel = null   // 2026-12-24 — 둘 중 하나를 반드시 고른다(비활성 선택지로 취소 우회 금지)
            };
            p.Add("빌런에게 부스트 카드 1장");
            // 범죄 조직이 플레이 영역에 없으면(광기의 상태) 악명 선택지는 고를 수 없다.
            p.Add("범죄 조직에 악명 카운터 2개", null, g.IsNormanSide ? null : "범죄 조직이 없습니다", g.IsNormanSide);
            if (g.Choose(p) == 0) { g.VillainExtraBoostCards += 1; g.Say("청부업자: 빌런이 다음 활성화에 부스트 카드를 1장 더 받습니다."); }
            else g.AddInfamy(2);
        }
    }

    /// <summary>괴물(02025) — 등장 시 당신을 기절시킨다(이미 기절이면 피해 2).</summary>
    [CardHandler("02025", Trigger = CardTrigger.MinionEnter)]
    public sealed class MonsterHandler : IMinionEnterHandler
    {
        public void OnMinionEnter(CardRuntime rt, Card c)
        {
            if (!rt.IsRevealed) return;   // v3.15.8 — When Revealed 전용: 찾아서 놓기(put into play)에는 발동하지 않는다
            Game g = rt.Game;
            if (g.Identity.Stunned) g.HitIdentity(2, "괴물");
            else g.AddStatus(g.Identity, Status.Stunned, "기절");
        }
    }

    /// <summary>고블린 병사(02023) — 격파되면 당신은 피해 1.</summary>
    [CardHandler("02023", Trigger = CardTrigger.MinionDefeat)]
    public sealed class GoblinSoldierHandler : IMinionDefeatHandler
    {
        public void OnMinionDefeated(CardRuntime rt, Card minion)
        {
            Game g = rt.Game;
            // "Deal 1 damage to the engaged player" — 격파한 플레이어가 아니라 교전 중이던 플레이어다.
            PlayerState engaged = minion.EngagedWith;
            if (engaged != null && !engaged.Defeated)
            {
                using (g.As(engaged)) g.HitIdentity(1, "고블린 병사");
            }
            else g.HitIdentity(1, "고블린 병사");
        }
    }

    /// <summary>하이드라 병사(03029) — 격파되면 조우 카드 1장을 받는다.</summary>
    [CardHandler("03029", Trigger = CardTrigger.MinionDefeat)]
    public sealed class HydraSoldierHandler : IMinionDefeatHandler
    {
        public void OnMinionDefeated(CardRuntime rt, Card minion)
        {
            Game g = rt.Game;
            // v3.15.20 — "Deal the engaged player an encounter card": deal은 뒷면 지급이다
            //  (RRG p.15 Deal, Deal an Encounter Card — 이 시점에 공개하지 않는다).
            //  코어본 하이드라 병사(01182)와 같은 처리. (전에는 즉시 공개해 해결했다.)
            g.Say("하이드라 병사: 격파되어 교전 중인 플레이어가 조우 카드 1장을 받습니다.");
            g.Wave3GiveFacedownEncounter(minion.EngagedWith ?? g.Active, "하이드라 병사");
        }
    }

    // ══════════════════════════════════════════════ 부가 음모 — 등장

    /// <summary>오스코프 제조 공장(02010) — 노먼 오스본 면에서만 [per_hero] 위협 1 추가.</summary>
    [CardHandler("02010", Trigger = CardTrigger.SideSchemeEnter, Pack = "wave1")]
    public sealed class OscorpFactoryHandler : ISideSchemeEnterHandler
    {
        public void OnSideSchemeEnter(CardRuntime rt, Card c)
        {
            if (!rt.IsRevealed) return;   // v3.15.8 — When Revealed 전용: 찾아서 놓기(put into play)에는 발동하지 않는다
            Game g = rt.Game;
            if (g.IsNormanSide)
            {
                g.Say($"오스코프 제조 공장: 노먼 오스본이 공개 → 위협 {g.PlayerCount} 추가");
                // 웨이브1 검수 — 직접 대입하면 위협 방지 난입 창이 열리지 않는다. PlaceThreat 경유.
                g.PlaceThreat(c, g.PlayerCount, "오스코프 제조 공장");
            }
        }
    }

    /// <summary>고블린 증원군(02026) — [[고블린]] 하수인 수만큼 위협 추가.</summary>
    [CardHandler("02026", Trigger = CardTrigger.SideSchemeEnter, Pack = "wave1")]
    public sealed class GoblinReinforcementsHandler : ISideSchemeEnterHandler
    {
        public void OnSideSchemeEnter(CardRuntime rt, Card c)
        {
            if (!rt.IsRevealed) return;   // v3.15.8 — When Revealed 전용: 찾아서 놓기(put into play)에는 발동하지 않는다
            Game g = rt.Game;
            int goblins = g.Minions.Count(m => g.HasTrait(m, "Goblin"));
            g.Say($"고블린 증원군: [[고블린]] 하수인 {goblins}명 → 위협 +{goblins}");
            // 웨이브1 검수 — 위협 방지 난입 창이 열리도록 PlaceThreat 경유(0이면 무동작).
            g.PlaceThreat(c, goblins, "고블린 증원군");
        }
    }

    /// <summary>엉망진창(02037) — 기절한 아군 캐릭터 수×2 만큼 위협 추가.</summary>
    [CardHandler("02037", Trigger = CardTrigger.SideSchemeEnter, Pack = "wave1")]
    public sealed class MessHandler : ISideSchemeEnterHandler
    {
        public void OnSideSchemeEnter(CardRuntime rt, Card c)
        {
            if (!rt.IsRevealed) return;   // v3.15.8 — When Revealed 전용: 찾아서 놓기(put into play)에는 발동하지 않는다
            Game g = rt.Game;
            // "each stunned friendly character" — 다른 플레이어의 아이덴티티·동료도 센다. 구간4 결정: 일상 형태도 캐릭터로 센다(현행 유지).
            int stunned = g.Players.Where(p => !p.Defeated)
                .Sum(p => (p.Identity != null && p.Identity.Stunned ? 1 : 0)
                        + p.Play.Count(a => a.Def.Kind == CardType.Ally && a.Stunned));
            g.Say($"엉망진창: 기절한 아군 캐릭터 {stunned}명 → 위협 +{2 * stunned}");
            // 웨이브1 검수 — 위협 방지 난입 창이 열리도록 PlaceThreat 경유(0이면 무동작).
            g.PlaceThreat(c, 2 * stunned, "엉망진창");
        }
    }

    /// <summary>암살조(03027) — 조우 덱 맨 위 카드를 버리고 그 부스트 아이콘만큼 피해.</summary>
    [CardHandler("03027", Trigger = CardTrigger.SideSchemeEnter, Pack = "wave1")]
    public sealed class AssassinationSquadHandler : ISideSchemeEnterHandler
    {
        public void OnSideSchemeEnter(CardRuntime rt, Card c)
        {
            if (!rt.IsRevealed) return;   // v3.15.8 — When Revealed 전용: 찾아서 놓기(put into play)에는 발동하지 않는다
            Game g = rt.Game;
            int icons = 0;
            Card top = g.TopEncounter();
            if (top != null)
            {
                icons = top.Def.Boost;
                g.ToEncounterDiscard(top);
                g.Say($"암살조: 조우 덱에서 {top.Name}을(를) 버립니다. (부스트 {icons})");
            }
            if (icons > 0) g.HitIdentity(icons, "암살조");
        }
    }

    /// <summary>제너레이션 와이?(05026) — 동료·[[페르소나]] 서포트 수만큼 덱 맨 위를 버린다.</summary>
    [CardHandler("05026", Trigger = CardTrigger.SideSchemeEnter, Pack = "wave1")]
    public sealed class GenerationWhyHandler : ISideSchemeEnterHandler
    {
        public void OnSideSchemeEnter(CardRuntime rt, Card c)
        {
            if (!rt.IsRevealed) return;   // v3.15.8 — When Revealed 전용: 찾아서 놓기(put into play)에는 발동하지 않는다
            Game g = rt.Game;
            int n = g.Play.Count(x => x.Def.Kind == CardType.Ally)
                  + g.Play.Count(x => x.Def.Kind == CardType.Support && (x.Def.Traits ?? "").Contains("Persona"));
            g.Say($"제너레이션 와이?: 동료·페르소나 서포트 {n}장 → 덱 맨 위 카드 {n}장을 버립니다.");
            g.DiscardTopCards(n, "제너레이션 와이?");
        }
    }

    /// <summary>방해 공작(02046) — [mental][physical] 자원을 내지 않으면 이곳에 위협 2.</summary>
    [CardHandler("02046", Trigger = CardTrigger.SideSchemeEnter, Pack = "wave1")]
    public sealed class BlockTheWayHandler : ISideSchemeEnterHandler
    {
        public void OnSideSchemeEnter(CardRuntime rt, Card c)
        {
            if (!rt.IsRevealed) return;   // v3.15.8 — When Revealed 전용: 찾아서 놓기(put into play)에는 발동하지 않는다
            Game g = rt.Game;
            var req = new PaymentRequest
            {
                Title = "방해 공작",
                Message = "[mental] [physical] 자원을 소비하지 않으면 이곳에 위협 2를 놓습니다.",
                Card = c.Def,
                Cost = 2,
                RequireMix = "mp",
                CancelLabel = "자원을 쓰지 않는다"
            };
            req.Options.AddRange(g.BuildPaymentOptions(null));
            PaymentResult pay = g.Ui.Pay(req);
            if (pay != null && !pay.Cancelled && Game.PaymentMeets(req, pay))
            {
                g.ApplyPayment(pay, 2);
                g.Say("방해 공작: 자원을 소비해 막아냅니다.");
            }
            else
            {
                g.Say("방해 공작: 위협 2 추가");
                // 웨이브1 검수 — 위협 방지 난입 창이 열리도록 PlaceThreat 경유.
                g.PlaceThreat(c, 2, "방해 공작");
            }
        }
    }

    // ══════════════════════════════════════════════ 부가 음모 — 격파

    /// <summary>전력 흡수(02041) — 조우 2장의 부스트 아이콘만큼 손의 자원 카드를 버린다.</summary>
    [CardHandler("02041", Trigger = CardTrigger.SideSchemeDefeat)]
    public sealed class PowerDrainHandler : ISideSchemeDefeatHandler
    {
        public void OnSideSchemeDefeated(CardRuntime rt, Card scheme)
        {
            // v3.15.17 — 공개 과정 반응 연기(G, RRG v1.8 p.38): 이 반응이 공개 과정 중에
            //   격발되면 공개 1~4단계가 끝날 때까지 대기한다. 공개 밖이면 바로 해결한다.
            Game g = rt.Game;
            if (g.TryDeferRevealResponse("전력 흡수", "부가 음모가 격파된 뒤", () => { ResolveDefeat(rt, scheme); return true; }, forced: true)) return;
            ResolveDefeat(rt, scheme);
        }

        private void ResolveDefeat(CardRuntime rt, Card scheme)
        {
            Game g = rt.Game;
            int icons = 0;
            for (int i = 0; i < 2; i++)
            {
                Card top = g.TopEncounter();
                if (top == null) break;
                icons += top.Def.Boost;
                g.ToEncounterDiscard(top);
            }
            g.Say($"전력 흡수: 버린 조우 카드의 부스트 아이콘 {icons}개");
            for (int i = 0; i < icons; i++)
            {
                var res = g.Hand.Where(h => h.Def.Res.Count > 0).ToList();
                if (res.Count == 0) { g.Say("전력 흡수: 버릴 자원 카드가 없습니다."); break; }
                Card drop = g.PickCharacter("전력 흡수 — 버릴 자원 카드", res, true);
                if (drop == null) break;
                g.DiscardFromHand(drop);
                g.Say($"전력 흡수: {drop.Name}을(를) 버립니다.");
            }
        }
    }

    /// <summary>압도(02028) — 조우 덱 2장을 고블린 규칙으로 버린다.</summary>
    [CardHandler("02028", Trigger = CardTrigger.SideSchemeDefeat)]
    public sealed class OverwhelmedHandler : ISideSchemeDefeatHandler
    {
        public void OnSideSchemeDefeated(CardRuntime rt, Card scheme)
        {
            Game g = rt.Game;
            for (int i = 0; i < 2; i++)
            {
                if (g.GameEnded) break;
                g.DiscardTopEncounterForGoblin("압도");
            }
        }
    }

    // ══════════════════════════════════════════════ 장착

    /// <summary>고블린 글라이더(02019·02033) — 인쇄 체력이 가장 높고 글라이더가 없는 적에게 붙는다.</summary>
    [CardHandler("02019", Trigger = CardTrigger.Attach)]
    [CardHandler("02033", Trigger = CardTrigger.Attach)]
    public sealed class GoblinGliderHandler : IAttachHandler
    {
        public bool Attach(CardRuntime rt, Card c)
        {
            Game g = rt.Game;
            var candidates = new List<Card>();
            if (g.Villain != null && !g.Villain.Attachments.Any(a => a.Def.Code == "02019" || a.Def.Code == "02033"))
                candidates.Add(g.Villain);
            foreach (Card m in g.Minions)
                if (!m.Attachments.Any(a => a.Def.Code == "02019" || a.Def.Code == "02033")) candidates.Add(m);
            Card target = null;
            if (candidates.Count > 0)
            {
                int maxHp = candidates.Max(x => x.Def.Hp);
                var tied = candidates.Where(x => x.Def.Hp == maxHp).ToList();
                // 인쇄 체력이 가장 높은 적이 여럿이면 첫 번째 플레이어가 고른다(RRG v1.8 p.40).
                target = tied.Count == 1 ? tied[0]
                    : g.PickCharacter("고블린 글라이더 — 장착할 적", tied, true) ?? tied[0];
            }
            if (target == null)
            {
                g.ToEncounterDiscard(c);
                // v3.15.21 (결정 22) — "그렇게 할 수 없다면 이 카드는 쇄도를 얻습니다"는
                // 공개될 때의 효과다. 다른 효과로 플레이 영역에 놓인 경우(put into play)에는
                // 쇄도가 붙지 않는다.
                if (rt.IsRevealed) g.Surge(c.Name);
                return true;
            }
            c.Zone = Zone.Play;
            c.Host = target;
            target.Attachments.Add(c);
            g.Say($"{c.Name}을(를) {target.Name}에게 장착합니다. (공격 +1)");
            g.Ui.Animate(AnimKind.Attach, target.Uid, c.Def.Code);
        
            return true;
        }
    }

    /// <summary>히스테리(02020) — 그린 고블린에게 장착(활성화마다 부스트 카드 +1).</summary>
    [CardHandler("02020", Trigger = CardTrigger.Attach)]
    public sealed class HysteriaHandler : IAttachHandler
    {
        public bool Attach(CardRuntime rt, Card c)
        {
            Game g = rt.Game;
            c.Zone = Zone.Play;
            c.Host = g.Villain;
            g.Villain.Attachments.Add(c);
            g.Say("히스테리를 그린 고블린에게 장착합니다. (활성화마다 부스트 카드 +1)");
            g.Ui.Animate(AnimKind.Attach, g.Villain.Uid, c.Def.Code);
        
            return true;
        }
    }

    /// <summary>호박 폭탄(02021·02034) — 빌런에게 장착.</summary>
    [CardHandler("02021", Trigger = CardTrigger.Attach)]
    [CardHandler("02034", Trigger = CardTrigger.Attach)]
    public sealed class PumpkinBombHandler : IAttachHandler
    {
        public bool Attach(CardRuntime rt, Card c)
        {
            Game g = rt.Game;
            c.Zone = Zone.Play;
            c.Host = g.Villain;
            g.Villain.Attachments.Add(c);
            g.Say("호박 폭탄을 빌런에게 장착합니다.");
            g.Ui.Animate(AnimKind.Attach, g.Villain.Uid, c.Def.Code);
        
            return true;
        }
    }

    // ══════════════════════════════════════════════ 의무

    /// <summary>시간 밖에 선 남자(03026) — 손패 절반(내림)을 버리고 이 카드를 버린다.</summary>
    [CardHandler("03026", Trigger = CardTrigger.Obligation)]
    public sealed class OutOfTimeHandler : IObligationHandler
    {
        public void ResolveSecondOption(CardRuntime rt, Card c)
        {
            Game g = rt.Game;
            int n = g.Hand.Count / 2;
            // 2026-12-12 사용자 결정(의무 통일) — 손패 0~1장이면 '절반(내림) 버리기'는
            //  효과가 없어 고를 수 없는 선택지다. 일상 소진이 가능하면 그쪽을 강제하고,
            //  둘 다 불가능하면 효과 없이 버린다. (선택 창은 Encounter.ResolveObligation이
            //  띄우므로, 여기서는 고른 뒤 상태로 판정해 회피를 막는다.)
            if (n == 0)
            {
                // 히어로 형태에서 전환을 거부해 두 선택지를 모두 피하는 경로도 막는다.
                if (g.Form == Form.Hero && !g.Identity.Exhausted) g.FlipFormIfPossible();
                if (g.Form == Form.AlterEgo && !g.Identity.Exhausted)
                {
                    g.Identity.Exhausted = true;
                    c.Zone = Zone.Removed;
                    g.Say("시간 밖에 선 남자: 버릴 카드가 없어 스티브 로저스가 소진하고 카드를 게임에서 제거합니다.");
                }
                else
                {
                    g.Say("시간 밖에 선 남자: 고를 수 있는 선택지가 없어 효과 없이 버립니다.");
                    c.Zone = Zone.EncounterDiscard;
                    g.EncounterDiscard.Add(c);
                }
                return;
            }
            for (int i = 0; i < n && g.Hand.Count > 0; i++)
            {
                var p = new ChoicePrompt
                {
                    Title = c.Name,
                    Message = $"버릴 카드를 고르세요. ({i + 1}/{n})",
                    PreviewCode = c.Def.Code,
                    Mode = ChoiceMode.TargetHand,
                    Cancelable = false
                };
                foreach (Card h in g.Hand) p.Add(h.Name, h);
                int pick = g.Choose(p);
                if (pick < 0) pick = 0;
                Card drop = (Card)p.Options[pick].Tag;
                g.DiscardFromHand(drop);
                g.Say($"시간 밖에 선 남자: {drop.Name}을(를) 버립니다.");
            }
            c.Zone = Zone.EncounterDiscard;
            g.EncounterDiscard.Add(c);
        }
    }

    /// <summary>새벽까지 귀가(05025) — [[페르소나]] 서포트를 버리고 이 카드를 버린다(없으면 쇄도).</summary>
    [CardHandler("05025", Trigger = CardTrigger.Obligation)]
    public sealed class HomeByDawnHandler : IObligationHandler
    {
        public void ResolveSecondOption(CardRuntime rt, Card c)
        {
            Game g = rt.Game;
            var personas = g.Play.Where(p => !p.Def.Permanent && p.Def.Kind == CardType.Support && (p.Def.Traits ?? "").Contains("Persona")).ToList(); // 영속 제외
            // 2026-12-12 사용자 결정(의무 통일) — 페르소나가 있으면 반드시 버린다.
            //  선택을 취소해 쇄도 쪽으로 빠져나갈 수 없다(쇄도는 버릴 수 없을 때만).
            Card drop = personas.Count > 0
                ? g.PickCharacter("새벽까지 귀가 — 버릴 페르소나 서포트", personas, true) ?? personas[0]
                : null;
            if (drop != null)
            {
                g.DiscardFromPlay(drop, c.Name);
                g.Say("새벽까지 귀가: [[페르소나]] 서포트를 버립니다.");
                c.Zone = Zone.EncounterDiscard;
                g.EncounterDiscard.Add(c);
            }
            // v3.15.19 — "If you did not discard a support this way, this card gains surge."
            //  버릴 페르소나가 없을 때만 이 경로에 온다(있으면 위에서 강제 버림).
            else
            {
                g.Say("새벽까지 귀가: 버릴 [[페르소나]] 서포트가 없어 쇄도를 얻습니다.");
                g.ToEncounterDiscard(c);
                g.Surge(c.Name);
            }
        }
    }
}
