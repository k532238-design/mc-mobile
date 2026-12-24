using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine.Cards;

namespace MarvelChampionsPC.Engine.Cards.Handlers
{
    // ══════════════════════════════════════════════════════════════════════
    // v3.0 (Wave 4 2/3) — 네메시스 · 의무 · 장착물 · 캠페인 포로 동료.
    // ══════════════════════════════════════════════════════════════════════

    // ────────────────────────────────────────────── 스펙트럼 네메시스

    /// <summary>원자로 용융(21028) — 격파될 때 아군 캐릭터 각각에게 피해 1.</summary>
    [CardHandler("21028", Trigger = CardTrigger.SideSchemeDefeat)]
    public sealed class ReactorMeltdownHandler : ISideSchemeDefeatHandler
    {
        public void OnSideSchemeDefeated(CardRuntime rt, Card scheme)
        {
            if (rt.Game.IsTextBlanked(scheme)) return;
            rt.Say("원자로 용융: 플레이 영역의 아군 캐릭터 각각에게 피해 1점");
            // v3.15.12 — C27: '아군 캐릭터 각각'은 모든 플레이어의 캐릭터다(전에는 활성 플레이어만이었다).
            foreach (PlayerState p in rt.Game.PlayersInPlayerOrder())
            {
                if (rt.GameEnded) break;
                if (p.Defeated) continue;
                using (rt.Game.As(p))
                {
                    foreach (Card a in rt.Play.Where(c => c.Def.Kind == CardType.Ally).ToList())
                    {
                        if (rt.GameEnded) break;
                        rt.DealDamage(a, 1, "원자로 용융");
                    }
                    if (!rt.GameEnded && rt.Identity != null) rt.DealDamage(rt.Identity, 1, "원자로 용융");
                }
            }
        }
    }

    /// <summary>동력 흡수(21029) — 아이덴티티에 장착. 턴이 끝나면 피해 1.</summary>
    [CardHandler("21029", Trigger = CardTrigger.Attach)]
    public sealed class SapPowerHandler : IAttachHandler
    {
        public bool Attach(CardRuntime rt, Card attachment)
        {
            if (rt.Identity == null) return false;
            attachment.Zone = Zone.Play;
            attachment.Host = rt.Identity;
            rt.Identity.Attachments.Add(attachment);
            rt.Say("동력 흡수: 당신의 아이덴티티에게 장착합니다. (턴이 끝날 때마다 피해 1)");
            rt.Refresh();
            return true;
        }
    }

    /// <summary>방사능 폭발(21030).</summary>
    [CardHandler("21030", Trigger = CardTrigger.Treachery)]
    public sealed class RadioactiveBlastHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card c)
        {
            if (rt.Game.IsTextBlanked(c)) return;
            if (rt.Form == Form.AlterEgo)
            {
                rt.Say("방사능 폭발 (일상): 메인 음모에 위협 2");
                rt.Game.PlaceThreat(rt.MainScheme, 2, "방사능 폭발");
            }
            else
            {
                rt.Say("방사능 폭발 (히어로): 피해 2점");
                rt.DealDamage(rt.Identity, 2, "방사능 폭발", true);
            }
        }
    }

    // ────────────────────────────────────────────── 아담 워록 네메시스

    /// <summary>진리의 보편 교회(21068) — 덱을 섞으면 소진+기절(MtsAfterDeckReset).</summary>
    [CardHandler("21068", Trigger = CardTrigger.SideSchemeEnter)]
    public sealed class UniversalChurchHandler : ISideSchemeEnterHandler
    {
        public void OnSideSchemeEnter(CardRuntime rt, Card scheme)
        {
            rt.Say("진리의 보편 교회: 플레이어가 덱을 새로 섞으면 그 아이덴티티를 소진시키고 기절시킵니다.");
        }
    }

    /// <summary>코스믹 심문(21070).</summary>
    [CardHandler("21070", Trigger = CardTrigger.Treachery)]
    public sealed class CosmicInquisitionHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card c)
        {
            rt.Game.ApplyIncite(c);   // 구간20 E2 — 선동 2
            if (rt.Game.SideSchemes.Any(s => s.Def.Code == "21068"))
            {
                rt.Say("코스믹 심문: 진리의 보편 교회가 있어 덱 맨 위 10장을 버립니다.");
                rt.Game.DiscardTopCards(10, "코스믹 심문");
                return;
            }
            Card church = rt.Game.MtsTakeFromEncounter("21068") ?? rt.Game.NewCard("21068");
            if (church != null)
            {
                rt.Say("코스믹 심문: 진리의 보편 교회를 찾아 공개합니다.");
                rt.Game.PutSideScheme(church, "코스믹 심문");
            }
            rt.Game.Shuffle(rt.Game.EncounterDeck);
        }
    }

    // ────────────────────────────────────────────── 헬라 · 로키 · 인챈트리스 장착물

    /// <summary>헬라의 장착물(21146·21147·21148) — 헬라에게 장착.</summary>
    [CardHandler("21146", Trigger = CardTrigger.Attach)]
    [CardHandler("21147", Trigger = CardTrigger.Attach)]
    [CardHandler("21148", Trigger = CardTrigger.Attach)]
    [CardHandler("21170", Trigger = CardTrigger.Attach)]
    [CardHandler("21171", Trigger = CardTrigger.Attach)]
    [CardHandler("21172", Trigger = CardTrigger.Attach)]
    [CardHandler("21173", Trigger = CardTrigger.Attach)]
    public sealed class VillainGearAttachHandler : IAttachHandler
    {
        public bool Attach(CardRuntime rt, Card attachment)
        {
            if (rt.Villain == null) return false;
            // 구간21 재검수 — "헬라/로키에게 장착"이라 다른 빌런에게는 붙지 않는다.
            string vc = rt.Villain.Def != null ? rt.Villain.Def.Code : "";
            bool helaGear = attachment.Def.Code == "21146" || attachment.Def.Code == "21147" || attachment.Def.Code == "21148";
            bool lokiGear = attachment.Def.Code == "21170" || attachment.Def.Code == "21171" || attachment.Def.Code == "21172" || attachment.Def.Code == "21173";
            bool okVillain = helaGear ? (vc == "21136a" || vc == "21136b" || vc == "21137a" || vc == "21137b")
                : lokiGear ? (vc == "21160" || vc == "21161" || vc == "21162" || vc == "21163" || vc == "21164")
                : true;
            if (!okVillain)
            {
                rt.Say($"{attachment.Name}: 장착할 빌런이 없어 버려집니다.");
                rt.Game.ToEncounterDiscard(attachment);
                return true;
            }
            attachment.Zone = Zone.Play;
            attachment.Host = rt.Villain;
            rt.Villain.Attachments.Add(attachment);
            rt.Say($"{attachment.Name}을(를) {rt.Villain.Name}에게 장착합니다.");
            if (attachment.Def.Code == "21147") { /* 왕관 — 암약 뒤 부스트 */ }
            // 웨이브4 재검사 D — 헬라의 망토로 확고를 얻으면 기절·혼란 상태 카드를
            // 버린다(로키 확고 교체 Q&A와 같은 처리).
            if (attachment.Def.Code == "21148" && (rt.Villain.Stunned || rt.Villain.Confused ||
                rt.Villain.StunCards > 0 || rt.Villain.ConfuseCards > 0))
            {
                rt.Villain.Status &= ~(Status.Stunned | Status.Confused);
                rt.Villain.StunCards = 0;
                rt.Villain.ConfuseCards = 0;
                rt.Say("헬라의 망토: 확고를 얻어 기절·혼란 상태 카드를 버립니다.");
            }
            rt.Refresh();
            return true;
        }
    }

    /// <summary>얼어붙음(21158) · 유혹(21179) — 아이덴티티에 장착.</summary>
    [CardHandler("21158", Trigger = CardTrigger.Attach)]
    [CardHandler("21179", Trigger = CardTrigger.Attach)]
    public sealed class IdentityGearAttachHandler : IAttachHandler
    {
        public bool Attach(CardRuntime rt, Card attachment)
        {
            if (rt.Identity == null) return false;
            attachment.Zone = Zone.Play;
            attachment.Host = rt.Identity;
            rt.Identity.Attachments.Add(attachment);
            rt.Say($"{attachment.Name}을(를) 당신의 아이덴티티에게 장착합니다.");
            rt.Refresh();
            return true;
        }
    }

    // ────────────────────────────────────────────── 캠페인 포로 동료

    /// <summary>레이디 시프(21190) — [physical] 소비로 준비.</summary>
    [CardHandler("21190", Trigger = CardTrigger.Activate)]
    public sealed class LadySifHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card)
        {
            if (card.Exhausted == false) { rt.Say("레이디 시프는 이미 준비되어 있습니다."); return; }
            if (rt.Game.IsTextBlanked(card)) return;
            // 구간21 재검수 — 준비 차단·추가 비용을 육체 자원 지불 전에 확정한다.
            //   (전에는 추가 비용 취소 시 육체 자원만 사라졌다.)
            if (rt.Game.MtsBlocksPlayerReady(card) || rt.Game.MtsCannotReady(card) ||
                rt.Game.W5FCannotReady(card) || rt.Game.SmCannotReady(card) ||
                rt.Game.W113SupportCannotReady(card) || rt.Game.W72CannotReady(card)) return;
            PlayerState owner = rt.Game.ControllerOf(card) ?? rt.Active;
            PaymentResult pay;
            using (rt.Game.As(owner))
            {
                // 구간21 P4 — 시프 준비 비용은 조종자 본인이 낸다(타 플레이어 대납 제외).
                var opts = rt.Game.BuildPaymentOptions(null).Where(o => o.Source != "help" && (o.Type == "physical" || o.Type == "wild")).ToList();
                if (opts.Count == 0) { rt.Say("레이디 시프: 육체 자원이 없습니다."); return; }
                var req = new PaymentRequest
                {
                    Title = "레이디 시프", CardKo = card.Def.Ko, Message = "육체 자원 1개를 소비하세요.",
                    Card = card.Def, Cost = 1, RequirePhysical = true, PhysicalNeeded = 1
                };
                req.Options.AddRange(opts);
                pay = rt.Game.Ui.Pay(req);
                if (pay == null || pay.Cancelled || !Game.PaymentMeets(req, pay)) return;
                // 추가 비용을 확정하기 전에는 육체 지불을 적용하지 않는다(취소 시 둘 다 보존).
                if (!rt.Game.ReadyExtraCost(card, "준비")) return;
                rt.Game.ApplyPayment(pay, 1);
            }
            if (rt.TryReady(card, "준비", owner, extraCostAlreadyPaid: true))
                rt.Say("레이디 시프를 준비시킵니다.");
            rt.Refresh();
        }
    }

    /// <summary>가름(21143)·스커지(21144)·니드호그(21145) — 첫 번째 플레이어와 교전한다.</summary>
    [CardHandler("21143", Trigger = CardTrigger.MinionEnter)]
    [CardHandler("21144", Trigger = CardTrigger.MinionEnter)]
    [CardHandler("21145", Trigger = CardTrigger.MinionEnter)]
    public sealed class HelaGuardianHandler : IMinionEnterHandler
    {
        public void OnMinionEnter(CardRuntime rt, Card minion)
        {
            // 웨이브4 재검사 D — 어떤 경로로 등장해도 첫 번째 플레이어와 교전한다
            // (전에는 사슬 공개 경로에서만 그렇게 맞췄다).
            PlayerState first = rt.Game.FirstPlayer;
            if (first != null && !first.Defeated && minion.EngagedWith != first)
            {
                minion.EngagedWith = first;
                rt.Say($"{minion.Name}은(는) 첫 번째 플레이어와 교전합니다.");
            }
        }
    }

    /// <summary>블랙 스완(21182b) — 교전하게 된 뒤 손에서 카드 1장을 버린다.</summary>
    [CardHandler("21182b", Trigger = CardTrigger.MinionEnter)]
    public sealed class BlackSwanHandler : IMinionEnterHandler
    {
        public void OnMinionEnter(CardRuntime rt, Card minion)
        {
            // 구간21 재검수 — 어떤 경로로 등장해도 첫 번째 플레이어와 교전하고 그 손패를 버린다.
            PlayerState first = rt.Game.FirstPlayer;
            if (first != null && !first.Defeated) minion.EngagedWith = first;
            if (rt.Game.IsTextBlanked(minion)) return;
            PlayerState target = minion.EngagedWith ?? first ?? rt.Active;
            using (rt.Game.As(target))
            {
                if (rt.Hand.Count == 0) return;
                var cands = rt.Hand.Where(c => c.Def.Code != "21185").ToList();
                if (cands.Count == 0) { rt.Say("블랙 스완: 버릴 수 있는 손패가 없습니다."); return; }
                Card lost = cands.Count == 1 ? cands[0] : rt.PickCharacter("블랙 스완 — 버릴 카드", cands, true, target.Index);
                if (lost == null) lost = cands[0];
                rt.DiscardCardFromHand(lost);
                rt.Say($"블랙 스완: 손에서 {lost.Name}을(를) 버립니다.");
            }
        }
    }

    /// <summary>볼스태그(21193) — 보복 1 · 강인함을 가진 채 등장.</summary>
    [CardHandler("21193", Trigger = CardTrigger.AllyEnter)]
    public sealed class VolstaggHandler : IAllyEnterHandler
    {
        public void OnEnterPlay(CardRuntime rt, Card ally)
        {
            ally.Status |= Status.Tough;
            rt.Say("볼스태그: 강인함 상태 카드를 가진 채로 들어옵니다. (보복 1)");
        }
    }
}
