using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine.Cards;

namespace MarvelChampionsPC.Engine.Cards.Handlers
{
    // ══════════════════════════════════════════════════════════════════════
    // v3.1 (Wave 4 3/3) — 더 후드 시나리오 팩 + 모듈러 9종 + 표준 II / 전문가 II
    //   시나리오 규칙(반칙 · 모듈러 섞기)은 Hood.cs 가 맡는다.
    // ══════════════════════════════════════════════════════════════════════

    // ─────────────────────────────────────────────── the_hood

    /// <summary>확립된 지배력(24007) — 당신의 아이덴티티에게 장착.</summary>
    [CardHandler("24007", Trigger = CardTrigger.Attach)]
    public sealed class HoodEstablishedDominanceAttach : IAttachHandler
    {
        public bool Attach(CardRuntime rt, Card attachment)
        {
            if (rt.Identity == null) return false;
            attachment.Zone = Zone.Play;
            attachment.Host = rt.Identity;
            rt.Identity.Attachments.Add(attachment);
            rt.Say($"{attachment.Name}을(를) {rt.HeroName}에게 장착합니다.");
            return true;
        }
    }

    /// <summary>확립된 지배력(24007) — 일상 행동: 소진 + 위협 2 → 버린다.</summary>
    [CardHandler("24007", Trigger = CardTrigger.Activate)]
    public sealed class HoodEstablishedDominanceActivate : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card)
        {
            // '당신의 아이덴티티를 소진' — 장착된 플레이어 본인만 쓸 수 있다.
            if (card.Host != rt.Identity) { rt.Say("확립된 지배력은 장착된 플레이어만 제거할 수 있습니다."); return; }
            if (rt.Form != Form.AlterEgo) { rt.Say("확립된 지배력의 행동은 일상 형태에서만 사용할 수 있습니다."); return; }
            if (rt.Identity.Exhausted) { rt.Say("아이덴티티가 이미 소진되었습니다."); return; }
            rt.Identity.Exhausted = true;
            rt.Say("확립된 지배력: 메인 음모에 위협 2를 놓습니다.");
            rt.Game.PlaceThreat(rt.MainScheme, 2, "확립된 지배력");
            if (rt.Identity.Attachments.Contains(card)) rt.Identity.Attachments.Remove(card);
            card.Host = null;
            rt.Game.ResetCard(card);
            card.Zone = Zone.EncounterDiscard;
            rt.Game.EncounterDiscard.Add(card);
            rt.Say("확립된 지배력을 버립니다.");
            rt.Refresh();
        }
    }

    /// <summary>더 후드의 망토(24008) · 더 후드의 권총(24009) — 더 후드에게 장착.</summary>
    [CardHandler("24008", Trigger = CardTrigger.Attach)]
    [CardHandler("24009", Trigger = CardTrigger.Attach)]
    public sealed class HoodGearAttach : IAttachHandler
    {
        public bool Attach(CardRuntime rt, Card attachment)
        {
            if (rt.Villain == null) return false;
            attachment.Zone = Zone.Play;
            attachment.Host = rt.Villain;
            rt.Villain.Attachments.Add(attachment);
            rt.Say($"{attachment.Name}을(를) {rt.Villain.Name}에게 장착합니다.");
            return true;
        }
    }

    /// <summary>더 후드의 망토(24008) — 히어로 행동: 에너지·정신·육체 자원 → 버린다.</summary>
    [CardHandler("24008", Trigger = CardTrigger.Activate)]
    public sealed class HoodCapeActivate : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card)
        {
            HoodGearUtil.PayToDiscard(rt, card, "em p".Replace(" ", ""), 3);
        }
    }

    /// <summary>더 후드의 권총(24009) — 히어로 행동: 정신·육체 자원 → 버린다.</summary>
    [CardHandler("24009", Trigger = CardTrigger.Activate)]
    public sealed class HoodPistolActivate : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card)
        {
            HoodGearUtil.PayToDiscard(rt, card, "mp", 2);
        }
    }

    internal static class HoodGearUtil
    {
        /// <summary>요구 자원(종류 문자 조합)을 지불하고 빌런 장착물을 버린다.</summary>
        public static void PayToDiscard(CardRuntime rt, Card card, string mix, int cost)
        {
            if (rt.Form != Form.Hero) { rt.Say(card.Name + "의 행동은 히어로 형태에서만 사용할 수 있습니다."); return; }
            var opts = rt.Game.BuildPaymentOptions(null).Where(o =>
                o.Type == "wild" || mix.IndexOf(o.Type.Length > 0 ? o.Type[0] : 'x') >= 0).ToList();
            if (opts.Count == 0) { rt.Say(card.Name + ": 지불할 자원이 없습니다."); return; }
            var p = new ChoicePrompt { Title = card.Name, PreviewCode = card.Def.Code, CancelLabel = "넘어간다" };
            p.Add("자원을 소비해 버린다");
            if (rt.Choose(p) != 0) return;
            var req = new PaymentRequest
            {
                Title = card.Name, CardKo = card.Def.Ko, Message = "요구 자원을 소비하세요.",
                Card = card.Def, Cost = cost, RequireMix = mix
            };
            req.Options.AddRange(opts);
            PaymentResult pay = rt.Game.Ui.Pay(req);
            if (pay == null || pay.Cancelled || !Game.PaymentMeets(req, pay)) return;
            rt.Game.ApplyPayment(pay, cost);
            if (card.Host != null && card.Host.Attachments.Contains(card)) card.Host.Attachments.Remove(card);
            card.Host = null;
            // 망토(24008)가 빠지면 침착도 사라진다 — 대기 중이던 기절/혼란 카드 1장이
            // 이제 그대로 기절/혼란 상태가 된다(다른 침착 출처가 남아 있으면 제외).
            if (card.Def.Code == "24008" && rt.Villain != null && !rt.Game.MtsIsSteady(rt.Villain))
            {
                if (rt.Villain.StunCards >= 1 && !rt.Villain.Stunned)
                {
                    rt.Villain.Status |= Status.Stunned;
                    rt.Say("더 후드의 망토가 사라져 침착을 잃었습니다 — 기절 카드 1장으로 기절 상태가 됩니다.");
                }
                if (rt.Villain.ConfuseCards >= 1 && !rt.Villain.Confused)
                {
                    rt.Villain.Status |= Status.Confused;
                    rt.Say("더 후드의 망토가 사라져 침착을 잃었습니다 — 혼란 카드 1장으로 혼란 상태가 됩니다.");
                }
            }
            rt.Game.ResetCard(card);
            card.Zone = Zone.EncounterDiscard;
            rt.Game.EncounterDiscard.Add(card);
            rt.Say($"{card.Name}을(를) 버립니다.");
            rt.Refresh();
        }
    }

    /// <summary>마담 마스크(24010) — 공개: 반칙 / 격파: 격파한 플레이어가 반칙.</summary>
    [CardHandler("24010", Trigger = CardTrigger.MinionEnter)]
    public sealed class MadamMasqueEnter : IMinionEnterHandler
    {
        public void OnMinionEnter(CardRuntime rt, Card minion)
        {
            if (!rt.IsRevealed) return;   // v3.15.8 — When Revealed 전용: 찾아서 놓기(put into play)에는 발동하지 않는다
            rt.Say("마담 마스크: 더 후드의 '반칙'을 처리합니다.");
            rt.Game.HoodFoulPlay("마담 마스크");
        }
    }

    [CardHandler("24010", Trigger = CardTrigger.MinionDefeat)]
    public sealed class MadamMasqueDefeat : IMinionDefeatHandler
    {
        public void OnMinionDefeated(CardRuntime rt, Card minion)
        {
            // '격파한 플레이어' 기준 — 지금 처리 중인 플레이어(Active)가 아니다.
            // 격파 출처가 없으면(조우 효과 등) 지금 플레이어가 처리한다.
            PlayerState defeater = rt.Game.LastMinionDefeatCredit ?? rt.Game.Active;
            rt.Say("마담 마스크: 격파한 플레이어가 더 후드의 '반칙'을 처리합니다.");
            rt.Game.HoodFoulPlay(defeater, "마담 마스크");
        }
    }

    /// <summary>억제되지 않은 야망(24011) — 방해 2[per_hero].</summary>
    [CardHandler("24011", Trigger = CardTrigger.SideSchemeEnter)]
    public sealed class UncheckedAmbitionEnter : ISideSchemeEnterHandler
    {
        public void OnSideSchemeEnter(CardRuntime rt, Card scheme)
        {
            // v3.15.9 — 위협은 `PutSideScheme` 이 '시작 2 + 방해 2×인원'으로 이미 놓았다. 여기서 덮어쓰지 않는다.
            rt.Say($"억제되지 않은 야망: 위협 {scheme.Threat} (시작 {scheme.Def.BaseThreat} + 방해 2×{rt.PlayerCount})");
            rt.Say("억제되지 않은 야망: 빌런 페이즈가 시작될 때 각 플레이어가 반칙을 처리합니다.");
            rt.Refresh();
        }
    }

    /// <summary>야전 모집(24012) — 모듈러 세트를 섞고 반칙, 이 카드를 게임에서 제거.</summary>
    [CardHandler("24012", Trigger = CardTrigger.Treachery)]
    public sealed class FieldRecruitmentHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery)
        {
            rt.Game.HoodShuffleRandomSetAside();
            if (rt.GameEnded) return;
            rt.Game.HoodFoulPlay("야전 모집");
            rt.Game.EncounterDiscard.Remove(treachery);
            treachery.Zone = Zone.Removed;
            rt.Say("야전 모집: 이 카드를 게임에서 제거합니다.");
            rt.Refresh();
        }
    }

    /// <summary>우위(24013) — 일상: 암약 / 히어로: 공격, 그 뒤 반칙.</summary>
    [CardHandler("24013", Trigger = CardTrigger.Treachery)]
    public sealed class UpperHandHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery)
        {
            if (rt.Villain == null) return;
            // '더 후드가 암약/공격합니다'는 정식 활성화다 — 부스트 카드를 받고,
            // 혼란이면 암약이, 기절이면 공격이 취소된다(취소돼도 아래 반칙은 처리한다).
            bool activated;
            if (rt.Form == Form.AlterEgo)
            {
                rt.Say($"우위: {rt.Villain.Name}이(가) 암약합니다.");
                activated = !rt.Villain.Confused;
                rt.Game.VillainScheming("우위");
            }
            else
            {
                rt.Say($"우위: {rt.Villain.Name}이(가) 당신을 공격합니다.");
                rt.Game.VillainAttacks("우위");
                activated = rt.Game.LastVillainAttackMade;
            }
            if (rt.GameEnded) return;
            // 활성화가 실제로 일어났으면 확립된 지배력(24007)의 강제 반응이 먼저고,
            // 그 뒤에 이 카드가 지시하는 반칙을 처리한다.
            if (activated && rt.Villain != null) rt.Game.HoodAfterVillainActivated(rt.Villain);
            if (rt.GameEnded) return;
            rt.Game.HoodFoulPlay("우위");
        }
    }

    // ─────────────────────────────────────────────── 야수 소년들

    /// <summary>그리핀(24015) — 공격 뒤 기절은 Hood.cs 훅, 격파 시 조우 덱에 섞기.</summary>
    [CardHandler("24015", Trigger = CardTrigger.MinionEnter)]
    public sealed class GriffinEnter : IMinionEnterHandler
    {
        public void OnMinionEnter(CardRuntime rt, Card minion) { /* 신속은 데이터 */ }
    }

    /// <summary>맨드릴(24016) — 공개: 당신이 조종하는 캐릭터 각각을 혼란.</summary>
    [CardHandler("24016", Trigger = CardTrigger.MinionEnter)]
    public sealed class MandrillEnter : IMinionEnterHandler
    {
        public void OnMinionEnter(CardRuntime rt, Card minion)
        {
            if (!rt.IsRevealed) return;   // v3.15.8 — When Revealed 전용: 찾아서 놓기(put into play)에는 발동하지 않는다
            rt.Say("맨드릴: 당신이 조종하는 캐릭터 각각을 혼란 상태로 만듭니다.");
            foreach (Card c in rt.Play.Where(x => x.Def.Kind == CardType.Ally).ToList())
            {
                if (rt.GameEnded) return;
                rt.AddStatus(c, Status.Confused, "혼란");
            }
            if (!rt.GameEnded) rt.AddStatus(rt.Identity, Status.Confused, "혼란");
            rt.Refresh();
        }
    }

    /// <summary>이중 위협(24017) — 캐릭터 1명 기절 + 캐릭터 1명 혼란.</summary>
    [CardHandler("24017", Trigger = CardTrigger.Treachery)]
    public sealed class DoubleThreatHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery)
        {
            // 재검사 — 기절·혼란 대상은 각각 당신이 고른다(같은 캐릭터를 둘 다 골라도 된다).
            //  전에는 아이덴티티 기절 + 첫 동료 혼란으로 고정돼 선택이 없었다.
            Wave4BHelpers.StunAndConfuse(rt, "이중 위협");
            rt.Refresh();
        }
    }

    // ─────────────────────────────────────────────── 그림 형제

    /// <summary>그림 형제 계열 장착(24019~24022) — [[신비]] 하수인, 없으면 빌런.</summary>
    [CardHandler("24019", Trigger = CardTrigger.Attach)]
    [CardHandler("24020", Trigger = CardTrigger.Attach)]
    [CardHandler("24021", Trigger = CardTrigger.Attach)]
    [CardHandler("24022", Trigger = CardTrigger.Attach)]
    public sealed class BrothersGrimmAttach : IAttachHandler
    {
        public bool Attach(CardRuntime rt, Card attachment)
        {
            var mystics = rt.Minions.Where(m => rt.HasTrait(m, "Mystic")).ToList();
            if (mystics.Count == 0) return false;    // 기본 경로(빌런)로
            // 재검사 — [[신비]] 하수인이 여럿이면 장착 대상을 고른다(전에는 첫 하수인 고정).
            Card target = mystics.Count == 1 ? mystics[0]
                : rt.PickCharacter(attachment.Name + " — 장착할 [[신비]] 하수인", mystics, true) ?? mystics[0];
            attachment.Zone = Zone.Play;
            attachment.Host = target;
            target.Attachments.Add(attachment);
            rt.Say($"{attachment.Name}을(를) [[신비]] 하수인 {target.Name}에게 장착합니다.");
            return true;
        }
    }

    // ─────────────────────────────────────────────── 크로스파이어 크루

    /// <summary>피에 굶주린 자들(24023) — 남은 체력이 가장 적은 아군 캐릭터에게 피해 1(격파되면 반복).</summary>
    [CardHandler("24023", Trigger = CardTrigger.SideSchemeEnter)]
    public sealed class BloodthirstyEnter : ISideSchemeEnterHandler
    {
        public void OnSideSchemeEnter(CardRuntime rt, Card scheme)
        {
            if (!rt.IsRevealed) return;   // v3.15.8 — When Revealed 전용: 찾아서 놓기(put into play)에는 발동하지 않는다
            rt.Say("피에 굶주린 자들: 남은 체력이 가장 적은 아군 캐릭터에게 피해 1점 (격파되면 반복)");
            for (int i = 0; i < 20 && !rt.GameEnded; i++)
            {
                // 재검사 — "아군 캐릭터"는 전 플레이어의 아이덴티티·동료다(전에는 지금
                //  플레이어만 봤다). 동률이면 대상을 고른다.
                var pool = new List<Card>();
                foreach (PlayerState p in rt.Game.Players)
                {
                    if (p == null || p.Defeated) continue;
                    if (p.Identity != null) pool.Add(p.Identity);
                    pool.AddRange(p.Play.Where(c => c.Def != null && c.Def.Kind == CardType.Ally));
                }
                if (pool.Count == 0) break;
                int low = pool.Min(c => c.MaxHp - c.Damage);
                var tied = pool.Where(c => c.MaxHp - c.Damage == low).ToList();
                Card t = tied.Count == 1 ? tied[0]
                    : rt.PickCharacter("피에 굶주린 자들 — 피해 1점을 받을 캐릭터", tied, true) ?? tied[0];
                bool wasAlly = t.Def.Kind == CardType.Ally;
                PlayerState owner = rt.Game.PlayerOf(t);
                rt.DealDamage(t, 1, "피에 굶주린 자들");
                bool gone = wasAlly ? !rt.Game.AllPlay.Contains(t)
                                    : owner != null && owner.Defeated;
                if (!gone) break;
            }
            rt.Refresh();
        }
    }

    /// <summary>커럽터(24025) — 공개: 동료 각각 소진, 소진한 수만큼 메인 음모에 위협.</summary>
    [CardHandler("24025", Trigger = CardTrigger.MinionEnter)]
    public sealed class CorruptorEnter : IMinionEnterHandler
    {
        public void OnMinionEnter(CardRuntime rt, Card minion)
        {
            if (!rt.IsRevealed) return;   // v3.15.8 — When Revealed 전용: 찾아서 놓기(put into play)에는 발동하지 않는다
            // 재검사 — 위협은 "이렇게 소진시킨 동료 1명마다"다. 이미 소진된 동료는
            //  이 효과로 소진된 게 아니므로 세지 않는다.
            var allies = rt.Play.Where(c => c.Def.Kind == CardType.Ally && !c.Exhausted).ToList();
            foreach (Card a in allies) a.Exhausted = true;
            rt.Say($"커럽터: 동료 {allies.Count}명을 소진시키고 메인 음모에 위협 {allies.Count}");
            if (allies.Count > 0) rt.Game.PlaceThreat(rt.MainScheme, allies.Count, "커럽터");
            rt.Refresh();
        }
    }

    /// <summary>십자포화(24028) — 크루 하수인이 나올 때까지 버려 공개, 크루 수만큼 간접 피해.</summary>
    [CardHandler("24028", Trigger = CardTrigger.Treachery)]
    public sealed class CrossfireHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery)
        {
            Card found = null;
            // 재검사 — 상한 30이면 조우 덱이 그보다 클 때 깊은 곳의 크루를 못 찾는다.
            //  지금 덱 장수만큼만 버린다(덱이 비면 이 효과는 거기서 끝난다).
            int dig = rt.Game.EncounterDeck.Count > 0 ? rt.Game.EncounterDeck.Count : 30;
            for (int i = 0; i < dig && !rt.GameEnded; i++)
            {
                Card c = rt.Game.TopEncounter();
                if (c == null) break;
                rt.Say($"십자포화: {c.Name}");
                if (c.Def.Kind == CardType.Minion && Game.TraitsContain(c.Def.Traits, "Crossfire's Crew")) { found = c; break; }
                rt.Game.ToEncounterDiscard(c);
            }
            if (found != null)
            {
                // v3.15.17 — 공개 유사 경로(H, RRG p.38): 직접 ResolveEncounter()로 공개하므로
                //   공개 스코프를 열어, 이 공개의 반응이 공개가 끝날 때까지 대기하게 한다.
                rt.Game.BeginRevealScope();
                try { rt.Game.ResolveEncounter(found); }
                finally { rt.Game.EndRevealScope(); }
            }
            int n = rt.Minions.Count(m => Game.TraitsContain(m.Def.Traits, "Crossfire's Crew"));
            if (n > 0 && !rt.GameEnded)
            {
                rt.Say($"십자포화: [[크로스파이어 크루]] 하수인 {n}명 → 간접 피해 {n}점");
                rt.Game.AssignDamage(n, "십자포화");
            }
            rt.Refresh();
        }
    }

    // ─────────────────────────────────────────────── 미스터 하이드

    /// <summary>자가 실험(24033) — 공개: 미스터 하이드를 찾아 공개.</summary>
    [CardHandler("24033", Trigger = CardTrigger.SideSchemeEnter)]
    public sealed class SelfExperimentEnter : ISideSchemeEnterHandler
    {
        public void OnSideSchemeEnter(CardRuntime rt, Card scheme)
        {
            if (!rt.IsRevealed) return;   // v3.15.8 — When Revealed 전용: 찾아서 놓기(put into play)에는 발동하지 않는다
            // 재검사 — 시작 위협은 PutSideScheme이 놓았다. 여기서 5로 덮으면 위협 보정이
            //  사라지고, '공개될 때' 재해결(언론 보도) 때 위협이 되살아난다.
            Card hyde = rt.Game.EncounterDeck.FirstOrDefault(c => c.Def.Code == "24035")
                        ?? rt.Game.EncounterDiscard.FirstOrDefault(c => c.Def.Code == "24035");
            if (hyde == null) { rt.Say("자가 실험: 미스터 하이드를 찾지 못했습니다."); rt.Game.Shuffle(rt.Game.EncounterDeck); return; }   // v3.15.18 — 24033 탐색(RRG p.39)
            rt.Game.EncounterDeck.Remove(hyde);
            rt.Game.EncounterDiscard.Remove(hyde);
            rt.Game.ResetCard(hyde);
            // v3.15.17 — 공개 유사 경로(H, RRG p.38): 직접 ResolveEncounter()로 공개하므로
            //   공개 스코프를 열어, 이 공개의 반응이 공개가 끝날 때까지 대기하게 한다.
            rt.Game.BeginRevealScope();
            try { rt.Game.ResolveEncounter(hyde); }
            finally { rt.Game.EndRevealScope(); }
            rt.Game.Shuffle(rt.Game.EncounterDeck);
            rt.Refresh();
        }
    }

    /// <summary>캘빈 자보(24034) — 공개: 하이드가 있으면 버리고 하이드가 +2 공격(압살)으로 공격.</summary>
    [CardHandler("24034", Trigger = CardTrigger.MinionEnter)]
    public sealed class CalvinZaboEnter : IMinionEnterHandler
    {
        public void OnMinionEnter(CardRuntime rt, Card minion)
        {
            if (!rt.IsRevealed) return;   // v3.15.8 — When Revealed 전용: 찾아서 놓기(put into play)에는 발동하지 않는다
            Card hyde = rt.Minions.FirstOrDefault(m => m.Def.Code == "24035");
            if (hyde == null) return;
            rt.Say("캘빈 자보: 미스터 하이드가 플레이 영역에 있어 이 카드를 버립니다.");
            rt.Game.Minions.Remove(minion);
            // 재검사 — 장착물까지 함께 버린다(ResetCard만 하면 장착물이 사라진다).
            rt.Game.DiscardFromPlay(minion, "캘빈 자보");
            // 확인 필요 2 — "(일상 형태여도)"가 없으므로 일상 형태에서는 활성화 규칙대로
            // 공격 대신 암약한다(+2 ATK·압살은 공격에만 붙는다).
            if (rt.Form != Form.Hero)
            {
                if (hyde.Confused)
                {
                    hyde.Status &= ~Status.Confused;
                    rt.Say("미스터 하이드: 혼란 상태라 암약하지 못합니다. (혼란 제거)");
                }
                else
                {
                    int sch = rt.Game.EnemySchemeValue(hyde) + rt.Game.Wave1BMinionSchBonus(hyde)
                              + rt.Game.W5FEnemySchemeBonus(hyde);
                    rt.Say($"미스터 하이드: 일상 형태라 공격 대신 암약합니다. (암약 {sch})");
                    rt.Game.PlaceThreat(rt.Game.MainScheme, sch, "미스터 하이드", activationThreat: true);
                }
                rt.Refresh();
                return;
            }
            rt.Say("미스터 하이드: 공격 +2를 얻고 당신을 공격합니다. (압살)");
            // MinionAtk가 장착물 인쇄 공격 보정을 이미 합산한다(이중 합산 금지 — 2026-12-17 전수 대조).
            int atk = rt.Game.MinionAtk(hyde) + hyde.TempAtk + 2;
            rt.Game.AttackPlayer(atk, true, false, "미스터 하이드", true, hyde);
            rt.Refresh();
        }
    }

    /// <summary>미스터 하이드(24035) — 공개: 캘빈 자보를 버리고 교전, 강인함, 히어로·동료 각각 피해 1.</summary>
    [CardHandler("24035", Trigger = CardTrigger.MinionEnter)]
    public sealed class MisterHydeEnter : IMinionEnterHandler
    {
        public void OnMinionEnter(CardRuntime rt, Card minion)
        {
            if (!rt.IsRevealed) return;   // v3.15.8 — When Revealed 전용: 찾아서 놓기(put into play)에는 발동하지 않는다
            Card calvin = rt.Minions.FirstOrDefault(m => m.Def.Code == "24034");
            if (calvin != null)
            {
                PlayerState owner = calvin.EngagedWith ?? rt.Active;
                rt.Say("미스터 하이드: 캘빈 자보를 버리고 그 플레이어와 교전합니다.");
                rt.Game.Minions.Remove(calvin);
                // 재검사 — 장착물까지 함께 버린다. 버리는 것이지 격파가 아니므로
                //  캘빈의 '격파될 때'(하이드 탐색)는 발동하지 않는다.
                rt.Game.DiscardFromPlay(calvin, "미스터 하이드");
                minion.EngagedWith = owner;
            }
            rt.AddStatus(minion, Status.Tough, "강인함");
            rt.Say("미스터 하이드: 플레이 영역의 히어로와 동료 각각에게 피해 1점");
            // 재검사 — "히어로와 동료 각각"은 전 플레이어다(전에는 지금 플레이어만).
            //  일상 형태 아이덴티티는 히어로가 아니므로 맞지 않는다.
            foreach (PlayerState p in rt.Game.Players)
            {
                if (rt.GameEnded) return;
                if (p == null || p.Defeated) continue;
                foreach (Card al in p.Play.Where(c => c.Def != null && c.Def.Kind == CardType.Ally).ToList())
                {
                    if (rt.GameEnded) return;
                    rt.DealDamage(al, 1, "미스터 하이드");
                }
                if (!rt.GameEnded && p.Form == Form.Hero && p.Identity != null)
                    rt.DealDamage(p.Identity, 1, "미스터 하이드");
            }
            rt.Refresh();
        }
    }

    /// <summary>하이드 포뮬라(24036) — 캘빈 자보 암약 +3 뒤 피해 4 / 하이드 강인함·공격 / 없으면 쇄도.</summary>
    [CardHandler("24036", Trigger = CardTrigger.Treachery)]
    public sealed class HydeFormulaHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery)
        {
            Card calvin = rt.Minions.FirstOrDefault(m => m.Def.Code == "24034");
            Card hyde = rt.Minions.FirstOrDefault(m => m.Def.Code == "24035");
            bool neither = calvin == null && hyde == null;
            if (calvin != null)
            {
                if (calvin.Confused)
                {
                    // 재검사 — 혼란 상태면 암약 대신 혼란만 제거한다(피해 4점은 그대로).
                    calvin.Status &= ~Status.Confused;
                    rt.Say("하이드 포뮬라: 캘빈 자보가 혼란 상태라 암약하지 못합니다. (혼란 제거)");
                }
                else
                {
                    rt.Say("하이드 포뮬라: 캘빈 자보가 암약 +3으로 암약한 뒤 피해 4점을 받습니다.");
                    rt.Game.PlaceThreat(rt.MainScheme, rt.Game.EnemySchemeValue(calvin) + 3, "하이드 포뮬라");
                }
                if (!rt.GameEnded) rt.DealDamage(calvin, 4, "하이드 포뮬라", true);
            }
            // 재검사 — 캘빈이 피해 4점으로 격파되면 '격파될 때'로 하이드가 들어온다.
            //  그 뒤 문장의 "미스터 하이드가 플레이 영역에 있다면"은 그 시점 기준으로 본다.
            if (!rt.GameEnded) hyde = rt.Minions.FirstOrDefault(m => m.Def.Code == "24035");
            if (hyde != null && !rt.GameEnded)
            {
                rt.AddStatus(hyde, Status.Tough, "강인함");
                rt.Say("하이드 포뮬라: 미스터 하이드가 당신을 공격합니다. (일상 형태여도)");
                int atk = rt.Game.MinionAtk(hyde) + hyde.TempAtk;   // 장착 보정은 MinionAtk에 포함(이중 합산 금지)
                rt.Game.AttackPlayer(atk, false, false, "미스터 하이드", true, hyde);
            }
            if (neither) { rt.Say("하이드 포뮬라: 둘 다 없어 쇄도를 얻습니다."); rt.Game.Surge("하이드 포뮬러"); }
            rt.Refresh();
        }
    }

    // ─────────────────────────────────────────────── 약탈당한 무기고

    /// <summary>무기고 장착(24037~24040) — 남은 체력이 가장 많은 하수인.</summary>
    [CardHandler("24037", Trigger = CardTrigger.Attach)]
    [CardHandler("24038", Trigger = CardTrigger.Attach)]
    [CardHandler("24039", Trigger = CardTrigger.Attach)]
    [CardHandler("24040", Trigger = CardTrigger.Attach)]
    public sealed class ArmoryAttach : IAttachHandler
    {
        public bool Attach(CardRuntime rt, Card attachment)
        {
            // 남은 체력이 가장 많은 하수인 — 동률이면 플레이어가 고른다.
            var minions = rt.Minions.Where(m => m != null && m.Def != null).ToList();
            Card target = null;
            if (minions.Count > 0)
            {
                int most = minions.Max(m => m.MaxHp - m.Damage);
                var tied = minions.Where(m => m.MaxHp - m.Damage == most).ToList();
                target = tied.Count == 1 ? tied[0]
                    : (rt.PickCharacter($"{attachment.Name} — 장착할 하수인", tied, true) ?? tied[0]);
            }
            if (target == null)
            {
                bool surgeFallback = attachment.Def.Code == "24039" || attachment.Def.Code == "24040";
                if (surgeFallback)
                {
                    // 24039 제트팩 · 24040 기술 건틀릿 — 하수인이 없으면 탐색하지 않고 쇄도를 얻는다.
                    rt.Say($"{attachment.Name}: 장착할 하수인이 없어 쇄도를 얻습니다.");
                    rt.Game.ToEncounterDiscard(attachment);
                    rt.Game.Surge(attachment.Name);
                    return true;
                }
                // 24037 화염방사기 · 24038 홀로 실드 — 조우 덱·버린 더미에서 하수인을 찾아
                // 당신과 교전 상태로 놓고 장착한다. 찾을 카드는 탐색하는 플레이어가 고른다.
                var found = rt.Game.EncounterDeck.Where(c => c.Def.Kind == CardType.Minion)
                    .Concat(rt.Game.EncounterDiscard.Where(c => c.Def.Kind == CardType.Minion)).ToList();
                if (found.Count == 0)
                {
                    rt.Say($"{attachment.Name}: 장착할 하수인을 찾지 못해 버립니다.");
                    rt.Game.Shuffle(rt.Game.EncounterDeck);   // v3.15.18 — 24037/24038 탐색(RRG p.39)
                    rt.Game.ToEncounterDiscard(attachment);
                    return true;
                }
                Card m = found.Count == 1 ? found[0]
                    : (rt.PickCharacter($"{attachment.Name} — 찾아 놓을 하수인", found, true) ?? found[0]);
                rt.Game.EncounterDeck.Remove(m);
                rt.Game.EncounterDiscard.Remove(m);
                rt.Game.ResetCard(m);
                rt.Game.PutMinion(m, false);   // v3.15.8 — 하수인을 찾아 놓는다(공개 아님)
                rt.Game.Shuffle(rt.Game.EncounterDeck);
                target = m;
            }
            attachment.Zone = Zone.Play;
            attachment.Host = target;
            target.Attachments.Add(attachment);
            // v3.8 — 체력 보정은 재계산(W5FEnemyHpBonus)에 맡긴다. 직접 더하면 다음 재계산이 지워
            //  피해가 최대 체력을 넘는 하수인이 남았다(감사 적발 24041).
            rt.Game.W5FRefreshEnemyHp();
            rt.Say($"{attachment.Name}을(를) {target.Name}에게 장착합니다." + (attachment.Def.Code == "24038" ? " (체력 +4)" : attachment.Def.Code == "24040" ? " (체력 +3)" : ""));
            rt.Refresh();
            return true;
        }
    }

    /// <summary>무장 경비원(24041) — 강인함(경호는 데이터).</summary>
    [CardHandler("24041", Trigger = CardTrigger.MinionEnter)]
    public sealed class ArmedGuardHandler : IMinionEnterHandler
    {
        public void OnMinionEnter(CardRuntime rt, Card minion)
        {
            minion.Status |= Status.Tough;
            rt.Say("무장 경비원: 강인함 상태 카드를 가진 채로 등장합니다.");
            rt.Refresh();
        }
    }

    // ─────────────────────────────────────────────── 사악한 신디케이트

    /// <summary>범죄는 남는 장사(24042) — [[범죄자]] 하수인을 찾아 교전, 없으면 쇄도.</summary>
    [CardHandler("24042", Trigger = CardTrigger.SideSchemeEnter)]
    public sealed class CrimePaysEnter : ISideSchemeEnterHandler
    {
        public void OnSideSchemeEnter(CardRuntime rt, Card scheme)
        {
            if (!rt.IsRevealed) return;   // v3.15.8 — When Revealed 전용: 찾아서 놓기(put into play)에는 발동하지 않는다
            // 위협은 PutSideScheme이 이미 놓았다 — 도시 전체의 위기(24059) 재처리 때 덮어쓰지 않는다.
            var criminals = rt.Game.EncounterDeck
                .Where(c => c.Def.Kind == CardType.Minion && Game.TraitsContain(c.Def.Traits, "Criminal")).ToList();
            if (criminals.Count == 0)
            {
                rt.Say("범죄는 남는 장사: [[범죄자]] 하수인이 없어 쇄도를 얻습니다.");
                rt.Game.Shuffle(rt.Game.EncounterDeck);   // v3.15.18 — 24042 탐색(RRG p.39)
                rt.Game.Surge(scheme.Name);
                return;
            }
            Card m = criminals.Count == 1 ? criminals[0]
                : (rt.PickCharacter("범죄는 남는 장사 — 찾아 놓을 [[범죄자]] 하수인", criminals, true) ?? criminals[0]);
            rt.Game.EncounterDeck.Remove(m);
            rt.Game.ResetCard(m);
            rt.Game.PutMinion(m, false);   // v3.15.8 — put it into play
            rt.Game.Shuffle(rt.Game.EncounterDeck);
            rt.Say($"범죄는 남는 장사: {m.Name}이(가) 교전 상태로 등장합니다.");
            rt.Refresh();
        }
    }

    /// <summary>사악한 맹습(24048) — [[범죄자]] 적 각각이 암약/공격.</summary>
    [CardHandler("24048", Trigger = CardTrigger.Treachery)]
    public sealed class SinisterOnslaughtHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery)
        {
            // [[범죄자]] '적' 각각 — 빌런이 [[범죄자]]면 빌런도 포함한다.
            var criminals = rt.Game.Enemies
                .Where(m => m != null && m.Def != null && Game.TraitsContain(m.Def.Traits, "Criminal")).ToList();
            if (criminals.Count == 0)
            {
                rt.Say("사악한 맹습: [[범죄자]] 적이 없어 쇄도를 얻습니다.");
                rt.Game.Surge("사악한 맹습");
                return;
            }
            foreach (Card m in criminals)
            {
                if (rt.GameEnded) return;
                if (rt.Form == Form.AlterEgo)
                {
                    rt.Say($"사악한 맹습: {m.Name}이(가) 암약합니다.");
                    rt.Game.PlaceThreat(rt.MainScheme, rt.Game.HoodEnemySchemeValue(m), "사악한 맹습");
                }
                else
                {
                    rt.Say($"사악한 맹습: {m.Name}이(가) 당신을 공격합니다.");
                    rt.Game.AttackPlayer(rt.Game.HoodEnemyAttackValue(m), false, false, m.Name, true, m);
                }
            }
            rt.Refresh();
        }
    }

    // ─────────────────────────────────────────────── 표준 II

    /// <summary>어두운 거래(24050) — 빌런이 암약 +1.</summary>
    [CardHandler("24050", Trigger = CardTrigger.Treachery)]
    public sealed class DarkDealHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery)
        {
            if (rt.Villain == null) return;
            rt.Say($"어두운 거래: {rt.Villain.Name}이(가) 암약 +1로 암약합니다.");
            rt.Game.PlaceThreat(rt.MainScheme, rt.Game.VillainScheme + 1, "어두운 거래");
            rt.Refresh();
        }
    }

    /// <summary>군중 심리(24051) — 일상: 위 7장 버려 첫 하수인 / 히어로: 빌런·교전 하수인 공격 + 쇄도.</summary>
    [CardHandler("24051", Trigger = CardTrigger.Treachery)]
    public sealed class MobMentalityHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery)
        {
            if (rt.Form == Form.AlterEgo)
            {
                // 맨 위 7장을 전부 버리고, 그중 첫 번째 하수인만 교전 상태로 놓는다.
                Card found = null;
                for (int i = 0; i < 7 && !rt.GameEnded; i++)
                {
                    Card c = rt.Game.TopEncounter();
                    if (c == null) break;
                    rt.Say($"군중 심리: {c.Name}");
                    if (found == null && c.Def.Kind == CardType.Minion) found = c;
                    else rt.Game.ToEncounterDiscard(c);
                }
                if (found != null) rt.Game.PutMinion(found, false);   // v3.15.8 — put into play
                rt.Refresh();
                return;
            }
            if (rt.Villain != null)
            {
                rt.Say($"군중 심리: {rt.Villain.Name}이(가) 공격합니다.");
                rt.Game.AttackPlayer(rt.Game.VillainAtk, false, false, rt.Villain.Name, true, rt.Villain);
            }
            foreach (Card m in rt.Game.MinionsEngagedWith(rt.Active).ToList())
            {
                if (rt.GameEnded) return;
                rt.Say($"군중 심리: {m.Name}이(가) 공격합니다.");
                rt.Game.AttackPlayer(rt.Game.HoodEnemyAttackValue(m), false, false, m.Name, true, m);
            }
            if (!rt.GameEnded) { rt.Say("군중 심리: 쇄도를 얻습니다."); rt.Game.Surge("군중 심리"); }
            rt.Refresh();
        }
    }

    /// <summary>압도적인 힘(24052) — 비용이 가장 높은 업그레이드·서포트 1장 버리기(없으면 쇄도).</summary>
    [CardHandler("24052", Trigger = CardTrigger.Treachery)]
    public sealed class OverwhelmingForceHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery)
        {
            var pool = rt.Game.HoodControlledCards(CardType.Upgrade, CardType.Support).Where(x => !x.Def.Permanent).ToList(); // 영속 제외
            if (pool.Count == 0)
            {
                rt.Say("압도적인 힘: 버릴 카드가 없어 쇄도를 얻습니다.");
                rt.Game.Surge("압도적인 힘");
                return;
            }
            int high = pool.Max(c => c.Def.Cost);
            var tied = pool.Where(c => c.Def.Cost == high).ToList();
            Card drop = tied.Count == 1 ? tied[0]
                : (rt.PickCharacter("압도적인 힘 — 버릴 카드", tied, true) ?? tied[0]);
            rt.Say($"압도적인 힘: 비용이 가장 높은 {drop.Name}을(를) 버립니다.");
            rt.Game.DiscardFromPlay(drop, "압도적인 힘");
            rt.Refresh();
        }
    }

    /// <summary>과거의 그림자(24053) — 코어판(01190)과 본문이 같아 같은 처리를 쓴다.
    /// (네메시스 하수인이 들어오지 않으면 부가 음모만 공개돼도 쇄도, 같은 이름 적 중복 시
    ///  하수인은 따로 놓인 채 남고, 2인에서는 자기 네메시스 세트만 섞는다.)</summary>
    [CardHandler("24053", Trigger = CardTrigger.Treachery)]
    public sealed class ShadowOfThePastHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery)
        {
            new CoreTreachery_01190().ResolveWhenRevealed(rt, treachery);
        }
    }

    /// <summary>전면 분쇄(24054) — 쇄도, 히어로: 빌런이 압살로 공격.</summary>
    [CardHandler("24054", Trigger = CardTrigger.Treachery)]
    public sealed class TotalAnnihilationHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery)
        {
            if (rt.Form != Form.Hero || rt.Villain == null) return;
            rt.Say($"전면 분쇄: {rt.Villain.Name}이(가) 압살로 공격합니다.");
            rt.Game.AttackPlayer(rt.Game.VillainAtk, true, false, rt.Villain.Name, true, rt.Villain);
            rt.Refresh();
        }
    }

    // ─────────────────────────────────────────────── 전문가 II

    /// <summary>잔혹한 의도(24029) — 각 플레이어에게 뒷면 조우 카드 1장, 빌런에게 뒷면 부스트 1장.</summary>
    [CardHandler("24029", Trigger = CardTrigger.Treachery)]
    public sealed class ViciousIntentHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery)
        {
            foreach (PlayerState p in rt.Game.Players)
            {
                if (rt.GameEnded) return;
                if (p.Defeated) continue;
                rt.Game.MtsGiveFacedownEncounter(p, "잔혹한 의도");
            }
            rt.Game.VillainExtraBoostCards += 1;
            rt.Say("잔혹한 의도: 빌런이 다음 활성화에 뒷면 부스트 카드 1장을 더 받습니다.");
            rt.Refresh();
        }
    }

    /// <summary>파멸(24030) — 부가 음모가 나올 때까지 버려 공개, 플레이 영역의 음모 각각에 위협 2.</summary>
    [CardHandler("24030", Trigger = CardTrigger.Treachery)]
    public sealed class DoomHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery)
        {
            rt.Game.ApplyIncite(treachery);   // 재검사 — 선동 1이 빠져 있었다
            Card found = null;
            int dig = rt.Game.EncounterDeck.Count > 0 ? rt.Game.EncounterDeck.Count : 30;
            for (int i = 0; i < dig && !rt.GameEnded; i++)
            {
                Card c = rt.Game.TopEncounter();
                if (c == null) break;
                rt.Say($"파멸: {c.Name}");
                if (c.Def.Kind == CardType.SideScheme) { found = c; break; }
                rt.Game.ToEncounterDiscard(c);
            }
            if (found != null && !rt.GameEnded)
            {
                // v3.15.17 — 공개 유사 경로(H, RRG p.38): 직접 ResolveEncounter()로 공개하므로
                //   공개 스코프를 열어, 이 공개의 반응이 공개가 끝날 때까지 대기하게 한다.
                rt.Game.BeginRevealScope();
                try { rt.Game.ResolveEncounter(found); }
                finally { rt.Game.EndRevealScope(); }
            }
            rt.Say("파멸: 플레이 영역의 음모 각각에 위협 2");
            rt.Game.PlaceThreat(rt.MainScheme, 2, "파멸");
            foreach (Card s in rt.SideSchemes.ToList())
            {
                if (rt.GameEnded) return;
                rt.Game.PlaceThreat(s, 2, "파멸");
            }
            rt.Refresh();
        }
    }

    /// <summary>색출과 파괴(24031) — 네메시스 하수인을 찾아 교전.</summary>
    [CardHandler("24031", Trigger = CardTrigger.Treachery)]
    public sealed class SeekAndDestroyHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery)
        {
            rt.Game.ApplyIncite(treachery);   // 재검사 — 선동 1이 빠져 있었다
            string set = rt.Game.HeroDef != null ? rt.Game.HeroDef.Set + "_nemesis" : "";
            Card m = rt.Game.EncounterDeck.FirstOrDefault(c => c.Def.Set == set && c.Def.Kind == CardType.Minion)
                     ?? rt.Game.EncounterDiscard.FirstOrDefault(c => c.Def.Set == set && c.Def.Kind == CardType.Minion)
                     ?? rt.Game.SetAside.FirstOrDefault(c => c.Def.Set == set && c.Def.Kind == CardType.Minion);
            if (m == null) { rt.Say("색출과 파괴: 네메시스 하수인을 찾지 못했습니다."); rt.Game.Shuffle(rt.Game.EncounterDeck); return; }   // v3.15.18 — 24031 탐색(RRG p.39)
            rt.Game.EncounterDeck.Remove(m);
            rt.Game.EncounterDiscard.Remove(m);
            rt.Game.SetAside.Remove(m);
            rt.Game.ResetCard(m);
            rt.Game.PutMinion(m, false);   // v3.15.8 — put it into play
            rt.Game.Shuffle(rt.Game.EncounterDeck);
            rt.Say($"색출과 파괴: {m.Name}이(가) 교전 상태로 등장합니다.");
            rt.Refresh();
        }
    }

    /// <summary>결판내기(24032) — 소진 + 피해 2.</summary>
    [CardHandler("24032", Trigger = CardTrigger.Treachery)]
    public sealed class ShowdownHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery)
        {
            rt.Say("결판내기: 아이덴티티를 소진시키고 피해 2점을 받습니다.");
            rt.Identity.Exhausted = true;
            rt.DealDamage(rt.Identity, 2, "결판내기", true);
            rt.Refresh();
        }
    }

    // ─────────────────────────────────────────────── 긴급 상황

    /// <summary>야무진 강도(24055) — 손에서 비용이 가장 높은 카드 1장 버리기.</summary>
    [CardHandler("24055", Trigger = CardTrigger.SideSchemeEnter)]
    public sealed class BrazenRobberyEnter : ISideSchemeEnterHandler
    {
        public void OnSideSchemeEnter(CardRuntime rt, Card scheme)
        {
            if (!rt.IsRevealed) return;   // v3.15.8 — When Revealed 전용: 찾아서 놓기(put into play)에는 발동하지 않는다
            // 위협은 PutSideScheme이 이미 놓았다 — 도시 전체의 위기(24059) 재처리 때 덮어쓰지 않는다.
            if (rt.Hand.Count == 0) return;
            int high = rt.Hand.Max(c => c.Def.Cost);
            var tied = rt.Hand.Where(c => c.Def.Cost == high).ToList();
            Card drop = tied.Count == 1 ? tied[0]
                : (rt.PickCharacter("야무진 강도 — 버릴 카드", tied, true) ?? tied[0]);
            rt.Say($"야무진 강도: 손에서 비용이 가장 높은 {drop.Name}을(를) 버립니다.");
            rt.DiscardCardFromHand(drop);
            rt.Refresh();
        }
    }

    /// <summary>부두의 재난(24056) — 간접 피해 3.</summary>
    [CardHandler("24056", Trigger = CardTrigger.SideSchemeEnter)]
    public sealed class VoodooDisasterEnter : ISideSchemeEnterHandler
    {
        public void OnSideSchemeEnter(CardRuntime rt, Card scheme)
        {
            if (!rt.IsRevealed) return;   // v3.15.8 — When Revealed 전용: 찾아서 놓기(put into play)에는 발동하지 않는다
            // 위협은 PutSideScheme이 이미 놓았다 — 도시 전체의 위기(24059) 재처리 때 덮어쓰지 않는다.
            rt.Say("부두의 재난: 간접 피해 3점을 받습니다.");
            rt.Game.AssignDamage(3, "부두의 재난");
            rt.Refresh();
        }
    }

    /// <summary>해상 화재(24057) — 비용이 가장 낮은 카드 1장 버리기.</summary>
    [CardHandler("24057", Trigger = CardTrigger.SideSchemeEnter)]
    public sealed class MaritimeFireEnter : ISideSchemeEnterHandler
    {
        public void OnSideSchemeEnter(CardRuntime rt, Card scheme)
        {
            if (!rt.IsRevealed) return;   // v3.15.8 — When Revealed 전용: 찾아서 놓기(put into play)에는 발동하지 않는다
            // 위협은 PutSideScheme이 이미 놓았다 — 도시 전체의 위기(24059) 재처리 때 덮어쓰지 않는다.
            var pool = rt.Game.HoodControlledCards(CardType.Upgrade, CardType.Support, CardType.Ally).Where(x => !x.Def.Permanent).ToList(); // 영속 제외
            if (pool.Count == 0) return;
            int low = pool.Min(c => c.Def.Cost);
            var tied = pool.Where(c => c.Def.Cost == low).ToList();
            Card drop = tied.Count == 1 ? tied[0]
                : (rt.PickCharacter("해상 화재 — 버릴 카드", tied, true) ?? tied[0]);
            rt.Say($"해상 화재: 비용이 가장 낮은 {drop.Name}을(를) 버립니다.");
            rt.Game.DiscardFromPlay(drop, "해상 화재");
            rt.Refresh();
        }
    }

    /// <summary>긴급 추격(24058) — 하수인이 나올 때까지 버려 교전 상태로.</summary>
    [CardHandler("24058", Trigger = CardTrigger.SideSchemeEnter)]
    public sealed class UrgentChaseEnter : ISideSchemeEnterHandler
    {
        public void OnSideSchemeEnter(CardRuntime rt, Card scheme)
        {
            if (!rt.IsRevealed) return;   // v3.15.8 — When Revealed 전용: 찾아서 놓기(put into play)에는 발동하지 않는다
            // 위협은 PutSideScheme이 이미 놓았다 — 도시 전체의 위기(24059) 재처리 때 덮어쓰지 않는다.
            // '버려질 때까지' 효과는 조우 덱이 비면 그 자리에서 끝나고 재섞기는 그 뒤에 한다.
            Card found = null;
            int deckCount = rt.Game.EncounterDeck.Count;
            for (int i = 0; i < deckCount && !rt.GameEnded; i++)
            {
                Card c = rt.Game.TopEncounter();
                if (c == null) break;
                rt.Say($"긴급 추격: {c.Name}");
                if (c.Def.Kind == CardType.Minion) { found = c; break; }
                rt.Game.ToEncounterDiscard(c);
            }
            rt.Game.ResetEncounterDeckIfEmpty();
            if (found != null) rt.Game.PutMinion(found, false);   // v3.15.8 — put that minion into play
            rt.Refresh();
        }
    }

    /// <summary>도시 전체의 위기(24059) — 부가 음모 각각의 '공개될 때'를 처리, 없으면 각 음모에 위협 2.</summary>
    [CardHandler("24059", Trigger = CardTrigger.Treachery)]
    public sealed class CitywideCrisisHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery)
        {
            int resolved = 0;
            foreach (Card s in rt.SideSchemes.ToList())
            {
                if (rt.GameEnded) return;
                if (s.Def == null || string.IsNullOrEmpty(s.Def.Text)) continue;
                // 24064 최고의 인재는 방해 키워드 설명에만 '공개될 때'가 있어 처리할 능력이 아니다.
                if (s.Def.Code == "24064") continue;
                if (s.Def.Text.IndexOf("공개될 때", StringComparison.Ordinal) < 0) continue;
                if (CardSystem.TrySideSchemeEnter(rt.Game, s))
                {
                    resolved++;
                    rt.Say($"도시 전체의 위기: {s.Name}의 '공개될 때'를 처리합니다.");
                }
            }
            if (resolved == 0)
            {
                rt.Say("도시 전체의 위기: 처리한 '공개될 때'가 없어 음모 각각에 위협 2");
                rt.Game.PlaceThreat(rt.MainScheme, 2, "도시 전체의 위기");
                foreach (Card s in rt.SideSchemes.ToList())
                {
                    if (rt.GameEnded) return;
                    rt.Game.PlaceThreat(s, 2, "도시 전체의 위기");
                }
            }
            rt.Refresh();
        }
    }

    // ─────────────────────────────────────────────── 렉킹 크루 (모듈러)

    /// <summary>최고의 인재(24064) — 방해 2[per_hero], 빌런·정예 하수인 보복 1.</summary>
    [CardHandler("24064", Trigger = CardTrigger.SideSchemeEnter)]
    public sealed class BestAndBrightestEnter : ISideSchemeEnterHandler
    {
        public void OnSideSchemeEnter(CardRuntime rt, Card scheme)
        {
            // v3.15.9 — 위협은 `PutSideScheme` 이 '시작 3 + 방해 2×인원'으로 이미 놓았다. 여기서 덮어쓰지 않는다.
            rt.Say($"최고의 인재: 위협 {scheme.Threat} (시작 {scheme.Def.BaseThreat} + 방해 2×{rt.PlayerCount})");
            rt.Say("최고의 인재: 빌런과 [[정예]] 하수인 각각은 보복 1을 얻습니다.");
            rt.Refresh();
        }
    }

    /// <summary>합동 작전(24069) — [[정예]] 하수인 각각이 교전 중인 플레이어를 상대로 활성화(없으면 쇄도).</summary>
    [CardHandler("24069", Trigger = CardTrigger.Treachery)]
    public sealed class JointOperationHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery)
        {
            var elites = rt.Minions.Where(m => Game.TraitsContain(m.Def.Traits, "Elite")).ToList();
            int activated = 0;
            foreach (Card m in elites)
            {
                if (rt.GameEnded) return;
                if (!rt.Minions.Contains(m)) continue;
                // 소진했거나 활성화할 수 없는 하수인은 활성화한 것으로 세지 않는다.
                if (m.Exhausted || rt.Game.W63CannotActivate(m)) continue;
                PlayerState owner = m.EngagedWith ?? rt.Active;
                // 기절·혼란·완전 동결 등으로 활성화가 취소/대체되면 활성화한
                // 것으로 세지 않는다(생명력 흡수 46031과 같은 판정, 2026-12-13).
                rt.Game.SmMinionActivationProceeded = false;
                using (rt.Game.As(owner))
                {
                    rt.Say($"합동 작전: {m.Name}이(가) {owner.Label}을(를) 상대로 활성화합니다.");
                    // 활성화 경로를 써야 일상 형태 암약·악당 부스트·활성화 전후 훅이 모두 적용된다.
                    rt.Game.MinionActivation(m);
                }
                if (rt.Game.SmMinionActivationProceeded) activated++;
            }
            if (activated == 0 && !rt.GameEnded)
            {
                rt.Say("합동 작전: 활성화한 [[정예]] 하수인이 없어 쇄도를 얻습니다.");
                rt.Game.Surge("합동 작전");
            }
            rt.Refresh();
        }
    }

    /// <summary>마법 근육(24070) — [[투사]] 적 각각에게 강인함, 못 주면 브루트 하수인 공개.</summary>
    [CardHandler("24070", Trigger = CardTrigger.Treachery)]
    public sealed class MagicMuscleHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery)
        {
            int given = 0;
            foreach (Card e in rt.Game.Enemies.ToList())
            {
                if (rt.GameEnded) return;
                if (!Game.TraitsContain(e.Def.Traits, "Brute")) continue;
                if (e.Tough) continue;
                rt.AddStatus(e, Status.Tough, "강인함");
                given++;
            }
            if (given > 0) { rt.Refresh(); return; }
            Card found = null;
            int deckCount = rt.Game.EncounterDeck.Count;
            for (int i = 0; i < deckCount && !rt.GameEnded; i++)
            {
                Card c = rt.Game.TopEncounter();
                if (c == null) break;
                rt.Say($"마법 근육: {c.Name}");
                if (c.Def.Kind == CardType.Minion && Game.TraitsContain(c.Def.Traits, "Brute")) { found = c; break; }
                rt.Game.ToEncounterDiscard(c);
            }
            rt.Game.ResetEncounterDeckIfEmpty();
            if (found != null)
            {
                // v3.15.17 — 공개 유사 경로(H, RRG p.38): 직접 ResolveEncounter()로 공개하므로
                //   공개 스코프를 열어, 이 공개의 반응이 공개가 끝날 때까지 대기하게 한다.
                rt.Game.BeginRevealScope();
                try { rt.Game.ResolveEncounter(found); }
                finally { rt.Game.EndRevealScope(); }
            }
            rt.Refresh();
        }
    }
}
