using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine.Cards;

namespace MarvelChampionsPC.Engine.Cards.Handlers
{
    // ══════════════════════════════════════════════════════════════════════
    // v3.0 (Wave 4 2/3) — 매드 타이탄의 그림자 조우 카드
    //   에보니 모 · 타워 디펜스 · 타노스 · 헬라 · 로키 + 모듈러(블랙 오더·타이탄의 군대·
    //   타노스의 자식들·인피니티 건틀렛·헬의 군단·서리 거인·인챈트리스) + 캠페인.
    // ══════════════════════════════════════════════════════════════════════

    // ────────────────────────────────────────────── 1. 에보니 모

    /// <summary>타노스의 대리인(21080).</summary>
    [CardHandler("21080", Trigger = CardTrigger.Treachery)]
    public sealed class AgentOfThanosHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card c)
        {
            var spells = rt.Play.Where(x => x.Def.Kind == CardType.Environment && rt.HasTrait(x, "Spell")).ToList();
            if (rt.Form == Form.AlterEgo)
            {
                int n = spells.Count;
                rt.Say($"타노스의 대리인: [[주문]] 환경 {n}장 → 메인 음모에 위협 {n}");
                // 웨이브4 재검사 — "이렇게 위협을 놓지 않았다면": 난입으로 방지돼 실제로
                //   놓인 위협이 0이어도 쇄도를 얻는다(주문 0장인 경우만이 아니다).
                if (n > 0) rt.Game.PlaceThreat(rt.MainScheme, n, "타노스의 대리인");
                if (n == 0 || rt.Game.LastPlacedThreatAmount <= 0)
                { rt.Say("위협을 놓지 못해 쇄도를 얻습니다."); rt.Game.Surge("타노스의 대리인"); }
            }
            else
            {
                int n = spells.Count;
                rt.Say($"타노스의 대리인: [[주문]] 환경 {n}장 → 히어로에게 피해 {n}");
                // 웨이브4 재검사 — "이렇게 피해를 받지 않았다면": 강인함 등으로 방지돼
                //   실제 피해가 0이어도 쇄도를 얻는다.
                int dealt = n > 0 ? rt.Game.DealDamage(rt.Identity, n, false, "타노스의 대리인") : 0;
                if (dealt <= 0 && !rt.GameEnded)
                { rt.Say("피해를 받지 않아 쇄도를 얻습니다."); rt.Game.Surge("타노스의 대리인"); }
            }
        }
    }

    /// <summary>몰입된 무아경(21081).</summary>
    [CardHandler("21081", Trigger = CardTrigger.Treachery)]
    public sealed class BlissfulOblivionHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card c)
        {
            var spells = rt.Play.Where(x => x.Def.Kind == CardType.Environment && rt.HasTrait(x, "Spell")).ToList();
            if (spells.Count > 0)
            {
                foreach (Card s in spells.ToList())
                {
                    if (rt.GameEnded) break;
                    rt.Game.MtsRemoveInvocationCounter(s, "몰입된 무아경");
                }
                return;
            }
            Card found = rt.Game.MtsDigEncounter(x => x.Def.Kind == CardType.Environment && rt.HasTrait(x, "Spell"),
                "몰입된 무아경");
            if (found != null) rt.Game.MtsPutSpell(found, "몰입된 무아경");
        }
    }

    /// <summary>속박(21083) — 공격력이 가장 높은 아군 캐릭터에 장착하고 소진.</summary>
    [CardHandler("21083", Trigger = CardTrigger.Attach)]
    public sealed class BindHandler : IAttachHandler
    {
        public bool Attach(CardRuntime rt, Card attachment)
        {
            // 웨이브4 재검사 — 원문은 "a friendly character"라 공개한 플레이어만이 아니라
            //   전 플레이어의 아군 캐릭터(동료·아이덴티티) 중에서 공격 값이 가장 높은 쪽이다.
            //   공격 값은 각 캐릭터 조종자의 보정을 기준으로 잰다.
            var scored = new List<KeyValuePair<Card, int>>();
            foreach (PlayerState p in rt.Game.PlayersInPlayerOrder())
            {
                if (p == null || p.Defeated) continue;
                using (rt.Game.As(p))
                {
                    foreach (Card c in p.Play.Where(c => c.Def.Kind == CardType.Ally))
                        scored.Add(new KeyValuePair<Card, int>(c, rt.Game.AllyAtk(c)));
                    // 확인 필요 6 — 일상 형태 아이덴티티는 ATK가 없으므로 후보에서 제외한다.
                    if (p.Identity != null && p.Form == Form.Hero)
                        scored.Add(new KeyValuePair<Card, int>(p.Identity, rt.HeroAtk));
                }
            }
            if (scored.Count == 0) { rt.Game.ToEncounterDiscard(attachment); rt.Say("속박: 장착할 아군 캐릭터가 없어 버립니다."); return true; }   // 구간20 E4
            int best = scored.Max(kv => kv.Value);
            var top = scored.Where(kv => kv.Value == best).Select(kv => kv.Key).ToList();
            Card target = top.Count == 1 ? top[0] : rt.PickCharacter("속박 — 장착할 캐릭터", top, true);
            if (target == null) return false;
            attachment.Zone = Zone.Play;
            attachment.Host = target;
            target.Attachments.Add(attachment);
            target.Exhausted = true;
            rt.Say($"속박: {target.Name}에게 장착하고 소진시킵니다. (준비될 수 없음)");
            rt.Refresh();
            return true;
        }
    }

    /// <summary>원자로 과부하(21084).</summary>
    [CardHandler("21084", Trigger = CardTrigger.SideSchemeEnter)]
    public sealed class ReactorOverloadHandler : ISideSchemeEnterHandler
    {
        public void OnSideSchemeEnter(CardRuntime rt, Card scheme)
        {
            if (!rt.IsRevealed) return;   // v3.15.8 — When Revealed 전용: 찾아서 놓기(put into play)에는 발동하지 않는다
            if (rt.PlayerCount > 1)
            {
                // 웨이브4 재검사 — "각 플레이어" 동시 해결은 선 플레이어 순서로.
                foreach (PlayerState p in rt.Game.LivingPlayersFromFirst())
                {
                    if (p.Defeated || rt.GameEnded) continue;
                    using (rt.Game.As(p))
                    {
                        var q = new ChoicePrompt { Title = "원자로 과부하", PreviewCode = "21084", Cancelable = false };
                        q.Add("피해 2점을 받는다");
                        q.Add("이곳에 위협 2를 놓는다");
                        if (rt.Choose(q) == 0) rt.DealDamage(rt.Identity, 2, "원자로 과부하", true);
                        else { rt.Game.PlaceThreat(scheme, 2, "원자로 과부하"); rt.Say($"{scheme.Name}에 위협 2 (총 {scheme.Threat})"); }  // 웨이브4 검수 A — 공개 효과 추가 위협이라 위협 방지 난입 창이 열리도록 PlaceThreat 경유
                    }
                }
                return;
            }
            var p2 = new ChoicePrompt { Title = "원자로 과부하", PreviewCode = "21084", Cancelable = false };
            p2.Add("피해 2점을 받는다");
            p2.Add("이곳에 위협 2를 놓는다");
            if (rt.Choose(p2) == 0) rt.DealDamage(rt.Identity, 2, "원자로 과부하", true);
            else { rt.Game.PlaceThreat(scheme, 2, "원자로 과부하"); rt.Say($"{scheme.Name}에 위협 2 (총 {scheme.Threat})"); }  // 웨이브4 검수 A — 공개 효과 추가 위협이라 위협 방지 난입 창이 열리도록 PlaceThreat 경유
        }
    }

    // ────────────────────────────────────────────── 2. 블랙 오더 · 타이탄의 군대

    /// <summary>흘려도 될 피(21088).</summary>
    [CardHandler("21088", Trigger = CardTrigger.Treachery)]
    public sealed class BloodyTollHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card c)
        {
            // 웨이브4 재검사 — 교전 중인 하수인의 활성화는 교전 플레이어의 선 플레이어 순서로.
            var order = rt.Game.LivingPlayersFromFirst();
            var engagedMinions = rt.Minions.ToList()
                .OrderBy(m => { int i = order.IndexOf(m.EngagedWith ?? rt.Active); return i < 0 ? order.Count : i; })
                .ToList();
            foreach (Card m in engagedMinions)
            {
                if (rt.GameEnded) break;
                if (!rt.Minions.Contains(m)) continue;
                PlayerState owner = m.EngagedWith ?? rt.Active;
                if (owner == null || owner.Defeated) continue;
                using (rt.Game.As(owner))
                {
                    rt.Say($"흘려도 될 피: {Josa.Iga(m.Name)} {Josa.Eul(owner.Label)} 상대로 활성화합니다.");
                    rt.Game.MinionActivation(m);
                }
            }
            // 하수인과 교전 중이 아닌 플레이어는 [[블랙 오더]] 하수인을 찾아 교전.
            foreach (PlayerState p in rt.Game.LivingPlayersFromFirst())
            {
                if (p.Defeated || rt.GameEnded) continue;
                bool engaged = rt.Minions.Any(m => m.EngagedWith == p);
                if (engaged) continue;
                using (rt.Game.As(p))
                {
                    // 웨이브4 재검사 — 원문은 조우 덱과 버린 더미에서 "찾는다(search)".
                    //   맨 위부터 버리며 뒤지는 것이 아니라 후보 중에서 골라 꺼내고,
                    //   나머지 카드는 덱에 남는다(뒤의 섞기로 순서만 바뀐다).
                    var cands = rt.Game.EncounterDeck.Concat(rt.Game.EncounterDiscard)
                        .Where(x => x != null && x.Def != null && x.Def.Kind == CardType.Minion && rt.HasTrait(x, "Black Order"))
                        .ToList();
                    if (cands.Count == 0) continue;
                    Card found = cands.Count == 1 ? cands[0]
                        : rt.PickCharacter("흘려도 될 피 — 찾을 블랙 오더 하수인", cands, true);
                    if (found == null) found = cands[0];
                    rt.Game.EncounterDeck.Remove(found);
                    rt.Game.EncounterDiscard.Remove(found);
                    rt.Say($"흘려도 될 피: {Josa.Eul(found.Name)} 찾아 교전합니다.");
                    rt.Game.PutMinion(found, false);   // v3.15.8 — puts it into play
                }
            }
            rt.Game.Shuffle(rt.Game.EncounterDeck);
        }
    }

    /// <summary>블랙 드워프(21085) · 슈퍼자이언트(21086) — 공격 뒤 효과.</summary>

    /// <summary>블랙 오더 보병(21089) — 격파될 때 빌런에게 강인함.</summary>
    [CardHandler("21089", Trigger = CardTrigger.MinionDefeat)]
    public sealed class BlackOrderSoldierHandler : IMinionDefeatHandler
    {
        public void OnMinionDefeated(CardRuntime rt, Card minion)
        {
            if (rt.Game.IsTextBlanked(minion)) return;
            if (rt.Villain != null)
            {
                rt.AddStatus(rt.Villain, Status.Tough, "강인함");
                rt.Say("블랙 오더 보병: 빌런이 강인함 상태가 됩니다.");
            }
        }
    }

    /// <summary>아웃라이더(21090) — 등장할 때 손에서 무작위 1장.</summary>
    [CardHandler("21090", Trigger = CardTrigger.MinionEnter)]
    public sealed class OutriderHandler : IMinionEnterHandler
    {
        public void OnMinionEnter(CardRuntime rt, Card minion)
        {
            if (!rt.IsRevealed) return;   // v3.15.8 — When Revealed 전용: 찾아서 놓기(put into play)에는 발동하지 않는다
            if (rt.Hand.Count == 0) return;
            Card lost = rt.Hand[rt.Game.Rng.Next(rt.Hand.Count)];
            rt.DiscardCardFromHand(lost, "아웃라이더");
            rt.Say($"아웃라이더: 손에서 {Josa.Eul(lost.Name)} 무작위로 버립니다.");
        }
    }

    /// <summary>상륙정(21091) — 격파될 때 하수인을 찾아 격파한 플레이어와 교전.</summary>
    [CardHandler("21091", Trigger = CardTrigger.SideSchemeDefeat)]
    public sealed class LandingCraftHandler : ISideSchemeDefeatHandler
    {
        public void OnSideSchemeDefeated(CardRuntime rt, Card scheme)
        {
            Card m = rt.Game.MtsDigEncounter(x => x.Def.Kind == CardType.Minion, "상륙정");
            if (m == null) return;
            rt.Say("상륙정: 그 하수인을 이 음모를 격파한 플레이어와 교전 상태로 놓습니다.");
            rt.Game.PutMinion(m, false);   // v3.15.8 — put that minion into play
            if (m != null) m.EngagedWith = rt.Game.LastSchemeDefeatCredit ?? rt.Active;   // 구간20 P4
        }
    }

    // ────────────────────────────────────────────── 3. 타워 디펜스

    /// <summary>블랙 오더 포위병(21102) — 교전하게 된 뒤 타워 1 또는 아이덴티티 2.</summary>
    [CardHandler("21102", Trigger = CardTrigger.MinionEnter)]
    public sealed class BlackOrderBesiegerHandler : IMinionEnterHandler
    {
        public void OnMinionEnter(CardRuntime rt, Card minion)
        {
            if (rt.Game.IsTextBlanked(minion)) return;
            // 웨이브4 재검사 — 선택은 이 하수인과 교전하게 된 플레이어가 한다.
            PlayerState engaged = minion != null ? minion.EngagedWith : null;
            if (engaged != null && engaged != rt.Active)
            {
                using (rt.Game.As(engaged)) OnMinionEnter(rt, minion);
                return;
            }
            var p = new ChoicePrompt { Title = "블랙 오더 포위병", PreviewCode = "21102", Cancelable = false };
            p.Add("어벤져스 타워에 피해 1점");
            p.Add("아이덴티티에게 피해 2점");
            if (rt.Choose(p) == 0) rt.Game.TdDamageTower(1, "블랙 오더 포위병");
            else rt.DealDamage(rt.Identity, 2, "블랙 오더 포위병", true);
        }
    }

    /// <summary>프록시마의 창(21103) · 코버스의 글레이브(21104) — 정해진 빌런에게 장착.</summary>
    [CardHandler("21103", Trigger = CardTrigger.Attach)]
    [CardHandler("21104", Trigger = CardTrigger.Attach)]
    public sealed class TdWeaponAttachHandler : IAttachHandler
    {
        public bool Attach(CardRuntime rt, Card attachment)
        {
            Card target = null;
            if (attachment.Def.Code == "21103")
                target = rt.Game.CrewVillains.FirstOrDefault(rt.Game.TdIsProxima);
            else
                target = rt.Game.CrewVillains.FirstOrDefault(rt.Game.TdIsCorvus);
            if (target == null) return false;
            attachment.Zone = Zone.Play;
            attachment.Host = target;
            target.Attachments.Add(attachment);
            rt.Say($"{Josa.Eul(attachment.Name)} {target.Name}에게 장착합니다.");
            rt.Refresh();
            return true;
        }
    }

    /// <summary>직접 공격(21105) — 활성 빌런이 아닌 빌런에게 장착.</summary>
    [CardHandler("21105", Trigger = CardTrigger.Attach)]
    public sealed class DirectAssaultAttachHandler : IAttachHandler
    {
        public bool Attach(CardRuntime rt, Card attachment)
        {
            Card target = rt.Game.CrewVillains.FirstOrDefault(v => v != rt.Game.ActiveCrewVillain);
            if (target == null) return false;
            attachment.Zone = Zone.Play;
            attachment.Host = target;
            target.Attachments.Add(attachment);
            rt.Say($"{Josa.Eul(attachment.Name)} {target.Name}에게 장착합니다.");
            rt.Refresh();
            return true;
        }
    }

    /// <summary>프록시마의 힘(21106) · 코버스의 교활함(21107).</summary>
    [CardHandler("21106", Trigger = CardTrigger.Treachery)]
    [CardHandler("21107", Trigger = CardTrigger.Treachery)]
    public sealed class TdVillainActivatesHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card c)
        {
            Card v = c.Def.Code == "21106"
                ? rt.Game.CrewVillains.FirstOrDefault(rt.Game.TdIsProxima)
                : rt.Game.CrewVillains.FirstOrDefault(rt.Game.TdIsCorvus);
            if (v == null) { rt.Say($"{c.Name}: 해당 빌런이 플레이 영역에 없습니다."); return; }
            Card prev = rt.Game.Villain;
            rt.Game.Villain = v;
            rt.Say($"{c.Name}: {Josa.Iga(v.Name)} 당신을 상대로 활성화합니다.");
            rt.Game.VillainActivation();
            if (rt.Game.CrewVillains.Contains(prev)) rt.Game.Villain = prev;
        }
    }

    /// <summary>피로 맺어진 유대(21108).</summary>
    [CardHandler("21108", Trigger = CardTrigger.Treachery)]
    public sealed class BondedByBloodHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card c)
        {
            foreach (Card v in rt.Game.CrewVillains.ToList())
            {
                if (rt.GameEnded) break;
                rt.Heal(v, 2);
                rt.AddStatus(v, Status.Tough, "강인함");
            }
            if (rt.Game.CrewVillains.Count == 0 && rt.Villain != null)
            {
                rt.Heal(rt.Villain, 2);
                rt.AddStatus(rt.Villain, Status.Tough, "강인함");
            }
        }
    }

    /// <summary>불의 비(21109) — 타워에 피해 3.</summary>
    [CardHandler("21109", Trigger = CardTrigger.Treachery)]
    public sealed class RainOfFireHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card c)
        {
            rt.Say("불의 비: 어벤져스 타워에 피해 3점");
            rt.Game.TdDamageTower(3, "불의 비");
        }
    }

    /// <summary>공격받는 도시(21110) — 격파될 때 격파한 플레이어가 카드 1장.</summary>
    [CardHandler("21110", Trigger = CardTrigger.SideSchemeDefeat)]
    public sealed class CityUnderAttackHandler : ISideSchemeDefeatHandler
    {
        public void OnSideSchemeDefeated(CardRuntime rt, Card scheme)
        {
            rt.Say("공격받는 도시: 이 음모를 격파한 플레이어가 카드 1장을 뽑습니다.");
            PlayerState defeater = rt.Game.LastSchemeDefeatCredit ?? rt.Active;   // 구간20 P4
            using (rt.Game.As(defeater)) rt.Draw(1);
        }
    }

    // ────────────────────────────────────────────── 4. 타노스 · 인피니티 건틀렛

    /// <summary>생크추어리(21116) — 격파될 때 육체 자원을 최대 3개 소비해 타노스에게 피해 2씩.</summary>
    [CardHandler("21116", Trigger = CardTrigger.SideSchemeDefeat)]
    public sealed class BioFieldHandler : ISideSchemeDefeatHandler
    {
        public void OnSideSchemeDefeated(CardRuntime rt, Card scheme)
        {
            // v3.15.17 — 공개 과정 반응 연기(G, RRG v1.8 p.38): 이 반응이 공개 과정 중에
            //   격발되면 공개 1~4단계가 끝날 때까지 대기한다. 공개 밖이면 바로 해결한다.
            Game g = rt.Game;
            if (g.TryDeferRevealResponse("생크추어리", "부가 음모가 격파된 뒤", () => { ResolveDefeat(rt, scheme); return true; }, forced: true)) return;
            ResolveDefeat(rt, scheme);
        }

        private void ResolveDefeat(CardRuntime rt, Card scheme)
        {
            // v3.15.12 — C23: '각 플레이어'가 육체 자원을 최대 3개씩 소비한다(전에는 활성 플레이어만).
            foreach (PlayerState p in rt.Game.PlayersInPlayerOrder())
            {
                if (rt.GameEnded || p.Defeated) continue;
                using (rt.Game.As(p)) BioFieldForPlayer(rt, scheme);
            }
        }

        private static void BioFieldForPlayer(CardRuntime rt, Card scheme)
        {
            var opts = rt.Game.BuildPaymentOptions(null).Where(o => o.Source == "hand" && (o.Type == "physical" || o.Type == "wild")).ToList();   // 구간20 E6 — 손에서만
            int max = Math.Min(3, opts.Sum(o => o.Value));
            if (max <= 0 || rt.Villain == null) return;
            var q = new ChoicePrompt { Title = "생크추어리", PreviewCode = "21116", CancelLabel = "넘어간다" };
            for (int n = 1; n <= max; n++) q.Add($"육체 자원 {n}개 소비 → 피해 {2 * n}", n);
            int i = rt.Choose(q);
            if (i < 0 || i >= q.Options.Count) return;
            int use = (int)q.Options[i].Tag;
            var req = new PaymentRequest
            {
                Title = "생크추어리", CardKo = scheme.Def.Ko, Message = $"육체 자원 {use}개를 소비하세요.",
                Card = scheme.Def, Cost = use, RequireMix = new string('p', use)
            };
            req.Options.AddRange(opts);
            PaymentResult pay = rt.Game.Ui.Pay(req);
            if (pay == null || pay.Cancelled || !Game.PaymentMeets(req, pay)) return;
            rt.Game.ApplyPayment(pay, use);
            rt.Say($"생크추어리: {rt.Villain.Name}에게 피해 {2 * use}점 (강인함 무시)");
            if (rt.Villain.Tough) rt.Game.StripTough(rt.Villain);
            rt.DealDamage(rt.Villain, 2 * use, "생크추어리", true);
        }
    }

    /// <summary>타노스의 갑옷(21117) · 투구(21118) · 스톤의 지배자(21119) — 타노스에게 장착.</summary>
    [CardHandler("21117", Trigger = CardTrigger.Attach)]
    [CardHandler("21118", Trigger = CardTrigger.Attach)]
    [CardHandler("21119", Trigger = CardTrigger.Attach)]
    public sealed class ThanosGearAttachHandler : IAttachHandler
    {
        public bool Attach(CardRuntime rt, Card attachment)
        {
            if (rt.Villain == null) return false;
            attachment.Zone = Zone.Play;
            attachment.Host = rt.Villain;
            rt.Villain.Attachments.Add(attachment);
            rt.Say($"{Josa.Eul(attachment.Name)} {rt.Villain.Name}에게 장착합니다.");
            rt.Refresh();
            return true;
        }
    }

    /// <summary>죽음의 화신(21120).</summary>
    [CardHandler("21120", Trigger = CardTrigger.Treachery)]
    public sealed class AvatarOfDeathHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card c)
        {
            if (rt.Form == Form.AlterEgo)
            {
                rt.Say("죽음의 화신: 타노스가 암약합니다.");
                rt.Game.VillainScheming("죽음의 화신");
                return;
            }
            rt.Say("죽음의 화신: 타노스가 당신을 공격합니다. (압살·관통)");
            // 웨이브4 재검사 C — 카드 효과 공격도 활성화다: 스톤의 지배자(21119)가
            //   격발하고, 건틀렛은 부스트 ★ 해결 뒤에, 지배자는 활성화 끝에 버려진다.
            //   관통은 공격 대상의 강인함을 벗기는 것이지 타노스 자신의 강인함이 아니다
            //   (전에는 타노스 강인함을 벗기고 아이덴티티 강인함을 미리 벗겼다).
            // 구간20 P1 — 공용 카드 효과 공격 경로로 해결한다(스파이더센스·거미줄 포획·공용 훅 포함).
            Game g = rt.Game;
            g.MtsAvatarPiercingAttack = true;
            try { g.VillainAttacks("죽음의 화신", false, 0, null, true); }
            finally { g.MtsAvatarPiercingAttack = false; }
        }
    }

    /// <summary>데비안트 증후군(21121).</summary>
    [CardHandler("21121", Trigger = CardTrigger.Treachery)]
    public sealed class MutationSyndromeHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card c)
        {
            if (rt.Villain == null) return;
            // 웨이브4 재검사 C — 선동 1(공개될 때 키워드)이 빠져 있었다.
            rt.Game.ApplyIncite(c);
            if (rt.Villain.Tough)
            {
                rt.Say("데비안트 증후군: 이미 강인함 → 메인 음모에 위협 2");
                rt.Game.PlaceThreat(rt.MainScheme, 2, "데비안트 증후군");
            }
            else
            {
                rt.AddStatus(rt.Villain, Status.Tough, "강인함");
                rt.Say("데비안트 증후군: 타노스가 강인함 상태가 됩니다.");
            }
        }
    }

    /// <summary>"나는 불가피하다"(21122).</summary>
    [CardHandler("21122", Trigger = CardTrigger.Treachery)]
    public sealed class IAmInevitableHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card c)
        {
            // v3.15.12 — C3: 뒷면 부스트 카드 1장을 빌런 위에 쌓는다(전에는 버리기만 했다).
            rt.Say("\"나는 불가피하다\": 타노스에게 뒷면 부스트 카드 1장을 줍니다.");
            rt.Game.MtsGiveFacedownBoost("\"나는 불가피하다\"");
        }
    }

    /// <summary>매드 타이탄(21123).</summary>
    [CardHandler("21123", Trigger = CardTrigger.Treachery)]
    public sealed class MadTitanHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card c)
        {
            rt.Say("매드 타이탄: 인피니티 스톤 덱 맨 위 카드를 플레이 영역에 놓습니다.");
            rt.Game.MtsDrawStone("매드 타이탄");
        }
    }

    /// <summary>타이탄의 왕좌(21124) — 공개될 때 스톤 하나를 버린다.</summary>
    [CardHandler("21124", Trigger = CardTrigger.SideSchemeEnter)]
    public sealed class ThroneOfTitanHandler : ISideSchemeEnterHandler
    {
        public void OnSideSchemeEnter(CardRuntime rt, Card scheme)
        {
            if (!rt.IsRevealed) return;   // v3.15.8 — When Revealed 전용: 찾아서 놓기(put into play)에는 발동하지 않는다
            if (rt.Game.IsTextBlanked(scheme)) return;   // 구간20 재검수 — 본문 무효 검사
            // 웨이브4 재검사 C — 스톤은 놓인 플레이어 영역에 남으므로 전 플레이어 영역을 본다.
            var stones = rt.Game.AllPlay.Where(Game.IsInfinityStone).ToList();
            if (stones.Count == 0) { rt.Say("타이탄의 왕좌: 플레이 영역에 스톤이 없습니다."); return; }
            Card pick = stones.Count == 1 ? stones[0] : rt.PickCharacter("타이탄의 왕좌 — 버릴 스톤", stones, true);
            if (pick == null) return;
            rt.Game.MtsDiscardStone(pick);
        }
    }

    /// <summary>공물(21128) — 격파될 때 격파한 플레이어에게 뒷면 조우 1장.</summary>
    [CardHandler("21128", Trigger = CardTrigger.SideSchemeDefeat)]
    public sealed class TributeHandler : ISideSchemeDefeatHandler
    {
        public void OnSideSchemeDefeated(CardRuntime rt, Card scheme)
        {
            if (rt.Game.IsTextBlanked(scheme)) return;   // 구간21 재검수
            rt.Say("공물: 이 음모를 격파한 플레이어에게 뒷면 조우 카드 1장");
            // 웨이브4 재검사 C — 활성 플레이어가 아니라 실제 격파자(출처 추적)에게 준다.
            PlayerState defeater = rt.Game.LastSchemeDefeatCredit ?? rt.Active;
            rt.Game.MtsGiveFacedownEncounter(defeater, "공물");
        }
    }

    // ────────────────────────────────────────────── 5. 헬라 · 헬의 군단 · 서리 거인

    /// <summary>헬라의 영역(21149).</summary>
    [CardHandler("21149", Trigger = CardTrigger.Treachery)]
    public sealed class HelaRealmHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card c)
        {
            int v = rt.Game.MtsHelaVictoryCount();
            rt.Say($"헬라의 영역: 메인 음모에 위협 {1 + v}");
            rt.Game.PlaceThreat(rt.MainScheme, 1 + v, "헬라의 영역");
        }
    }

    /// <summary>헬의 여왕(21150) — 헬라가 암약/공격 + 부가 음모마다 위협 1.</summary>
    [CardHandler("21150", Trigger = CardTrigger.Treachery)]
    public sealed class QueenOfHelHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card c)
        {
            if (rt.Form == Form.AlterEgo)
            {
                rt.Say("헬의 여왕: 헬라가 암약합니다.");
                rt.Game.VillainScheming("헬의 여왕");
            }
            else
            {
                rt.Say("헬의 여왕: 헬라가 당신을 공격합니다.");
                rt.Game.VillainAttacks("헬의 여왕");
            }
            foreach (Card s in rt.SideSchemes.ToList())
            {
                if (rt.GameEnded) break;
                // 웨이브4 검수 A — 부가 음모마다 별도 배치라 PlaceThreat를 음모별로 한 번씩 거친다(위협 방지 난입 창).
                rt.Game.PlaceThreat(s, 1, "헬의 여왕");
                rt.Say($"{s.Name}에 위협 1 (총 {s.Threat})");
            }
            rt.Refresh();
        }
    }

    /// <summary>니플헤임의 황야(21151) — 간접 피해.</summary>
    [CardHandler("21151", Trigger = CardTrigger.Treachery)]
    public sealed class NiflheimWildsHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card c)
        {
            int v = rt.Game.MtsHelaVictoryCount();
            rt.Say($"니플헤임의 황야: 간접 피해 {1 + v}");
            rt.Game.AssignDamage(1 + v, "니플헤임의 황야");
        }
    }

    /// <summary>드라우그르(21152) — 공개될 때 피해 1 또는 위협 1.</summary>
    [CardHandler("21152", Trigger = CardTrigger.MinionEnter)]
    public sealed class DraugrHandler : IMinionEnterHandler
    {
        public void OnMinionEnter(CardRuntime rt, Card minion)
        {
            if (!rt.IsRevealed) return;   // v3.15.8 — When Revealed 전용: 찾아서 놓기(put into play)에는 발동하지 않는다
            var p = new ChoicePrompt { Title = "드라우그르", PreviewCode = "21152", Cancelable = false };
            p.Add("피해 1점을 받는다");
            p.Add("메인 음모에 위협 1을 놓는다");
            if (rt.Choose(p) == 0) rt.DealDamage(rt.Identity, 1, "드라우그르");
            else rt.Game.PlaceThreat(rt.MainScheme, 1, "드라우그르");
        }
    }

    /// <summary>전사한 전사(21153) — 동료를 [[언데드]] 하수인으로 만든다.</summary>
    [CardHandler("21153", Trigger = CardTrigger.Attach)]
    public sealed class FallenWarriorHandler : IAttachHandler
    {
        public bool Attach(CardRuntime rt, Card attachment)
        {
            // v3.15.12 — C13: 동료는 **플레이어의 덱**에서 찾는다(전에는 조우 덱을 뒤져 항상 실패했다).
            Card ally = rt.Game.MtsPlayerDeckDig(x => x.Def != null && x.Def.Kind == CardType.Ally, "전사한 전사");
            if (ally == null)
            {
                // 구간21 E4 — 붙일 동료가 없으면 버려진다. false를 돌려주면
                // AttachEncounter 기본 폴백으로 빌런에게 장착되므로 true로 끝낸다.
                rt.Say("전사한 전사: 덱에 동료 카드가 없어 버려집니다.");
                rt.Game.ToEncounterDiscard(attachment);
                return true;
            }
            // 구간21 재검수 — 고유 동료 중복이면 들어올 수 없다.
            if (rt.Game.DuplicateUniqueInPlay(ally))
            {
                rt.Say($"전사한 전사: {Josa.Eun(ally.Name)} 고유 카드가 이미 플레이 중이라 버려집니다.");
                rt.Discard.Add(ally); ally.Zone = Zone.Discard;
                rt.Game.ToEncounterDiscard(attachment);
                return true;
            }
            rt.Say($"전사한 전사: {Josa.Iga(ally.Name)} [[언데드]] 하수인으로 플레이 영역에 놓입니다.");
            rt.Game.V35TurnAllyIntoMinion(ally, attachment, "Undead", rt.Active, "전사한 전사");
            rt.Refresh();
            return true;
        }
    }

    /// <summary>산 자의 자리 없음(21154).</summary>
    [CardHandler("21154", Trigger = CardTrigger.Treachery)]
    public sealed class NoPlaceForTheLivingHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card c)
        {
            // 웨이브4 재검사 D — "각 플레이어"라 선 플레이어 순서로 전원이 고른다
            // (전에는 공개한 플레이어만 처리했다).
            foreach (PlayerState p in rt.Game.LivingPlayersFromFirst())
            {
                if (rt.GameEnded) break;
                rt.Game.MtsNoPlaceForLiving(p);
            }
        }
    }

    /// <summary>헬의 군단(21155).</summary>
    [CardHandler("21155", Trigger = CardTrigger.SideSchemeEnter)]
    public sealed class LegionsOfHelHandler : ISideSchemeEnterHandler
    {
        public void OnSideSchemeEnter(CardRuntime rt, Card scheme)
        {
            if (!rt.IsRevealed) return;   // v3.15.8 — When Revealed 전용: 찾아서 놓기(put into play)에는 발동하지 않는다
            int undead = rt.Minions.Count(m => rt.HasTrait(m, "Undead"));
            if (undead > 0)
            {
                // 웨이브4 검수 A — 공개 효과 추가 위협이라 위협 방지 난입 창이 열리도록 PlaceThreat 경유(0이면 무동작).
                rt.Game.PlaceThreat(scheme, 2 * undead, "헬의 군단");
                rt.Say($"헬의 군단: [[언데드]] 하수인 {undead}명 → 위협 +{2 * undead} (총 {scheme.Threat})");
            }
            else
            {
                rt.Say("헬의 군단: [[언데드]] 하수인이 없어 쇄도를 얻습니다.");
                rt.Game.Surge("헬의 군단");
            }
        }
    }

    /// <summary>서리 거인(21157) — 강인함을 가진 채 등장.</summary>
    [CardHandler("21157", Trigger = CardTrigger.MinionEnter)]
    public sealed class FrostGiantHandler : IMinionEnterHandler
    {
        public void OnMinionEnter(CardRuntime rt, Card minion)
        {
            minion.Status |= Status.Tough;
            rt.Say("서리 거인: 강인함 상태 카드를 가진 채로 들어옵니다.");
        }
    }

    /// <summary>부자연스러운 폭풍(21159) — 공개될 때 동료를 모두 소진.</summary>
    [CardHandler("21159", Trigger = CardTrigger.SideSchemeEnter)]
    public sealed class UnnaturalStormHandler : ISideSchemeEnterHandler
    {
        public void OnSideSchemeEnter(CardRuntime rt, Card scheme)
        {
            if (!rt.IsRevealed) return;   // v3.15.8 — When Revealed 전용: 찾아서 놓기(put into play)에는 발동하지 않는다
            // 웨이브4 재검사 D — "동료 각각"은 모든 플레이어의 동료다.
            foreach (PlayerState p in rt.Game.Players)
                foreach (Card a in p.Play.Where(c => c.Def.Kind == CardType.Ally)) a.Exhausted = true;
            rt.Say("부자연스러운 폭풍: 플레이 영역의 동료를 모두 소진시킵니다.");
            rt.Refresh();
        }
    }

    // ────────────────────────────────────────────── 6. 로키 · 인챈트리스

    /// <summary>교활한 마법(21174).</summary>
    [CardHandler("21174", Trigger = CardTrigger.Treachery)]
    public sealed class SlyMagicHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card c)
        {
            if (rt.Identity.Stunned)
            {
                if (rt.Form == Form.AlterEgo)
                {
                    rt.Say("교활한 마법: 이미 기절 → 메인 음모에 위협 2");
                    rt.Game.PlaceThreat(rt.MainScheme, 2, "교활한 마법");
                }
                else
                {
                    rt.Say("교활한 마법: 이미 기절 → 피해 2점");
                    rt.DealDamage(rt.Identity, 2, "교활한 마법", true);
                }
                return;
            }
            rt.AddStatus(rt.Identity, Status.Stunned, "기절");
        }
    }

    /// <summary>무한한 장난(21175).</summary>
    [CardHandler("21175", Trigger = CardTrigger.Treachery)]
    public sealed class EndlessPranksHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card c)
        {
            rt.Game.MtsReshuffleStones("무한한 장난");
            rt.Say("무한한 장난: 스톤 덱 맨 위 카드를 공개합니다.");
            rt.Game.MtsDrawStone("무한한 장난");
        }
    }

    /// <summary>책략가(21176).</summary>
    [CardHandler("21176", Trigger = CardTrigger.Treachery)]
    public sealed class TricksterHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card c)
        {
            rt.Game.MtsSwapLoki("책략가");
            rt.Say("책략가: 로키가 당신을 상대로 활성화합니다.");
            rt.Game.VillainActivation();
        }
    }

    /// <summary>인챈트리스(21177) — 유혹을 찾아 아이덴티티에 장착.</summary>
    [CardHandler("21177", Trigger = CardTrigger.MinionEnter)]
    public sealed class EnchantressHandler : IMinionEnterHandler
    {
        public void OnMinionEnter(CardRuntime rt, Card minion)
        {
            if (!rt.IsRevealed) return;   // v3.15.8 — When Revealed 전용: 찾아서 놓기(put into play)에는 발동하지 않는다
            if (rt.Game.IsTextBlanked(minion)) return;   // 정리1A C10 — 본문 무효면 공개될 때 능력 없음(25029와 통일)
            // 웨이브4 재검사 D — 찾아서 없으면(둘 다 이미 장착 등) 아무것도 장착하지
            // 않는다. 전에는 새 사본을 만들어 세 번째 유혹이 생겼다. 섞기는 그대로 한다.
            Card sed = rt.Game.MtsTakeFromEncounter("21179");
            if (sed == null || rt.Identity == null)
            {
                rt.Say("인챈트리스: 찾을 수 있는 유혹이 없습니다.");
                if (rt.Game.EncounterDeck.Count > 0) rt.Game.Shuffle(rt.Game.EncounterDeck);
                rt.Refresh();
                return;
            }
            sed.Zone = Zone.Play;
            sed.Host = rt.Identity;
            rt.Identity.Attachments.Add(sed);
            rt.Say("인챈트리스: 유혹을 찾아 당신의 아이덴티티에게 장착합니다.");
            if (rt.Game.EncounterDeck.Count > 0) rt.Game.Shuffle(rt.Game.EncounterDeck);
            rt.Refresh();
        }
    }

    /// <summary>매혹(21178 · 25031) — 동료를 [[매료된]] 하수인으로 만든다.</summary>
    [CardHandler("21178", Trigger = CardTrigger.Attach)]
    [CardHandler("25031", Trigger = CardTrigger.Attach)]
    public sealed class BeguiledHandler : IAttachHandler
    {
        public bool Attach(CardRuntime rt, Card attachment)
        {
            // 웨이브4 재검사 D — 대상은 플레이 영역 전체에서 매혹이 장착되지 않은
            // 동료 중 비용이 가장 높은 동료이고, 그 동료는 자기 조종자와 교전한다
            // (전에는 공개한 플레이어의 동료만 보고 그 플레이어와 교전했다).
            var allies = rt.Game.Players
                .SelectMany(p => p.Play.Where(c => c.Def.Kind == CardType.Ally &&
                    // 봇 검수 — '의원 찾기'에 붙은 로버트 켈리는 조종자가 없어
                    // "조종자와 교전"할 수 없으므로 매혹 대상에서 뺀다.
                    !(c.Def.Code == "32066" && c.Host != null) &&
                    // 구간21 근사 A3 — 오딘(21139a/b)은 조우 카드를 장착할 수 없다.
                    c.Def.Code != "21139a" && c.Def.Code != "21139b" &&
                    !c.Attachments.Any(a => a.Def.Code == "21178" || a.Def.Code == "25031")))
                .ToList();
            if (allies.Count == 0)
            {
                rt.Say("매혹: 장착할 동료가 없어 쇄도를 얻습니다.");
                // 붙지 못한 매혹은 버려진다(false를 돌려주면 빌런 장착 기본 경로로 간다).
                rt.Game.ToEncounterDiscard(attachment);
                rt.Game.Surge("매혹");
                return true;
            }
            int best = allies.Max(a => a.Def.Cost);
            var top = allies.Where(a => a.Def.Cost == best).ToList();
            // 구간21 E5 — 동률 선택은 강제(mandatory)다. "Otherwise"(쇄도)는 붙일
            // 동료가 없을 때만이라, 취소 응답이 새어 들어와도 쇄도로 빠지지 않고
            // 첫 후보에게 장착한다.
            Card ally = top.Count == 1 ? top[0] : rt.PickCharacter("매혹 — 장착할 동료", top, true) ?? top[0];
            PlayerState controller = rt.Game.Players.FirstOrDefault(p => p.Play.Contains(ally)) ?? rt.Active;
            rt.Say($"매혹: {Josa.Eul(ally.Name)} [[매료된]] 하수인으로 만듭니다.");
            rt.Game.V35TurnAllyIntoMinion(ally, attachment, "Enthralled", controller, "매혹");
            rt.Refresh();
            return true;
        }
    }

    // ────────────────────────────────────────────── 7. 캠페인 (mts_campaign)

    /// <summary>착륙장 사수(21180a) — 격파될 때 코스모로 뒤집힌다.</summary>
    [CardHandler("21180a", Trigger = CardTrigger.SideSchemeDefeat)]
    public sealed class SecureLandingPadHandler : ISideSchemeDefeatHandler
    {
        public void OnSideSchemeDefeated(CardRuntime rt, Card scheme)
        {
            if (rt.Game.IsTextBlanked(scheme)) return;   // 구간21 재검수
            rt.Say("착륙장 사수: 이 카드를 뒤집습니다 — 코스모가 첫 번째 플레이어의 조종으로 들어옵니다.");
            // v3.7 (4-4) — 코스모가 이미 플레이 영역에 있으면(캠페인 풀 등) 또 넣지 않는다.
            if (rt.Game.AllPlay.Any(x => x.Def != null && x.Def.Code == "21180b")) return;
            rt.Game.MtsFlipSideScheme(scheme, "21180b", "착륙장 사수");
            Card cosmo = rt.Game.SideSchemes.FirstOrDefault(c => c.Def.Code == "21180b");
            if (cosmo == null) return;
            rt.Game.SideSchemes.Remove(cosmo);
            cosmo.Zone = Zone.Play;
            cosmo.MaxHp = cosmo.Def.Hp;
            PlayerState first = rt.Game.FirstPlayer;
            cosmo.Owner = first;
            first.Play.Add(cosmo);
            rt.Say("코스모: 첫 번째 플레이어가 조종합니다. (동료 한도에 포함되지 않습니다)");
            rt.Refresh();
        }
    }

    /// <summary>보안 침해(21181) — 공개될 때 손패를 뒷면으로, 격파될 때 되돌린다.</summary>
    [CardHandler("21181", Trigger = CardTrigger.SideSchemeEnter)]
    public sealed class SecurityBreachEnterHandler : ISideSchemeEnterHandler
    {
        public void OnSideSchemeEnter(CardRuntime rt, Card scheme)
        {
            if (!rt.IsRevealed) return;   // v3.15.8 — When Revealed 전용: 찾아서 놓기(put into play)에는 발동하지 않는다
            // v3.15.12 — C23: '각 플레이어'가 손에서 1장을 뒷면으로 놓는다(전에는 활성 플레이어만이었다).
            foreach (PlayerState p in rt.Game.PlayersInPlayerOrder())
            {
                if (rt.GameEnded || p.Defeated) continue;
                if (p.Hand.Count == 0) continue;
                Card lost = p.Hand[rt.Game.Rng.Next(p.Hand.Count)];
                p.Hand.Remove(lost);
                lost.Zone = Zone.Play;
                lost.FaceDown = true;
                lost.Owner = p;
                scheme.Attachments.Add(lost);
                lost.Host = scheme;
                // 웨이브4 재검사 D — 뒷면 카드라 이름을 로그에 드러내지 않는다.
                rt.Say($"보안 침해: {p.Label}의 손에서 카드 1장을 무작위로 뒷면으로 이곳에 놓습니다.");
            }
            rt.Refresh();
        }
    }

    [CardHandler("21181", Trigger = CardTrigger.SideSchemeDefeat)]
    public sealed class SecurityBreachDefeatHandler : ISideSchemeDefeatHandler
    {
        public void OnSideSchemeDefeated(CardRuntime rt, Card scheme)
        {
            if (rt.Game.IsTextBlanked(scheme)) return;   // 구간21 재검수
            foreach (Card c in scheme.Attachments.Where(x => x.FaceDown).ToList())   // 구간21 재검수 — 뒷면으로 놓인 카드만 반환
            {
                c.Host = null;
                c.FaceDown = false;
                PlayerState owner = c.Owner ?? rt.Active;
                rt.Game.ResetCard(c);
                if (owner.Defeated)
                {
                    c.Zone = Zone.Discard;
                    owner.Discard.Add(c);
                    rt.Say($"보안 침해: {Josa.Eun(c.Name)} 소유자가 탈락해 버린 더미로 갑니다.");
                }
                else
                {
                    c.Zone = Zone.Hand;
                    owner.Hand.Add(c);
                    rt.Say($"보안 침해: {Josa.Eul(c.Name)} 소유자의 손으로 되돌립니다.");
                }
            }
            scheme.Attachments.Clear();
            rt.Refresh();
        }
    }

    /// <summary>샤와르마 가게를 지켜라(21182a) — 격파될 때 샤와르마를 덱에, 블랙 스완으로 뒤집힌다.</summary>
    [CardHandler("21182a", Trigger = CardTrigger.SideSchemeDefeat)]
    public sealed class SaveShawarmaHandler : ISideSchemeDefeatHandler
    {
        public void OnSideSchemeDefeated(CardRuntime rt, Card scheme)
        {
            if (rt.Game.IsTextBlanked(scheme)) return;   // 구간21 재검수
            foreach (PlayerState p in rt.Game.PlayersInPlayerOrder())
            {
                if (p.Defeated) continue;
                using (rt.Game.As(p))
                {
                    Card sh = rt.Game.NewCard("21183");
                    sh.Zone = Zone.Deck;
                    rt.Deck.Add(sh);
                    rt.Game.Shuffle(rt.Deck);
                    rt.Say($"{p.Label}: 샤와르마 1장을 덱에 섞어 넣습니다.");
                }
            }
            rt.Game.MtsFlipSideScheme(scheme, "21182b", "샤와르마 가게를 지켜라");
            Card swan = rt.Game.SideSchemes.FirstOrDefault(c => c.Def.Code == "21182b");
            if (swan == null) return;
            rt.Game.SideSchemes.Remove(swan);
            using (rt.Game.As(rt.Game.FirstPlayer))
            {
                rt.Game.PutMinion(swan, false);   // v3.15.8 — 뒤집혀 등장(공개 아님)
                if (rt.Game.Minions.Contains(swan)) swan.EngagedWith = rt.Game.FirstPlayer;
            }
            if (rt.Game.Minions.Contains(swan)) rt.Say("블랙 스완이 첫 번째 플레이어와 교전합니다.");
            rt.Refresh();
        }
    }

    /// <summary>시스템 충격(21185) — 손에서 버릴 수 없는 의무(일상 행동으로 제거).</summary>
    [CardHandler("21185", Trigger = CardTrigger.Obligation)]
    public sealed class SystemShockHandler : IObligationHandler
    {
        public void ResolveSecondOption(CardRuntime rt, Card obligation)
        {
            rt.Say("시스템 충격: 손에 있는 동안 일상 행동으로 [mental] 자원을 소비해 게임에서 제거할 수 있습니다.");
        }
    }

    /// <summary>생크추어리 컴퓨터 해킹(21184a) — 격파될 때 카드 1장을 찾아 손에, 방어 프로토콜로 뒤집힌다.</summary>
    [CardHandler("21184a", Trigger = CardTrigger.SideSchemeDefeat)]
    public sealed class HackSanctuaryHandler : ISideSchemeDefeatHandler
    {
        public void OnSideSchemeDefeated(CardRuntime rt, Card scheme)
        {
            if (rt.Game.IsTextBlanked(scheme)) return;   // 구간21 재검수
            foreach (PlayerState p in rt.Game.PlayersInPlayerOrder())
            {
                if (p.Defeated) continue;
                using (rt.Game.As(p))
                {
                    var all = p.Deck.Concat(p.Discard).ToList();
                    if (all.Count == 0) { rt.Game.Shuffle(p.Deck); continue; }   // v3.15.18 — 21184a 탐색(RRG p.39)
                    // 구간21 P3 — "각 플레이어가 카드 1장을 찾아 손에 넣는다"는 강제
                    // 탐색이라 취소할 수 없다(PickSearchCandidate는 취소 버튼이 없고
                    // 취소 응답 시 첫 후보를 고른다). 후보가 있으면 반드시 1장 손에.
                    Card pick = all.Count == 1 ? all[0] : rt.PickSearchCandidate("생크추어리 컴퓨터 해킹 — 손에 넣을 카드", all) ?? all[0];
                    p.Deck.Remove(pick);
                    p.Discard.Remove(pick);
                    rt.Game.ResetCard(pick);
                    pick.Zone = Zone.Hand;
                    p.Hand.Add(pick);
                    rt.Game.Shuffle(p.Deck);
                    rt.Say($"{p.Label}: {Josa.Eul(pick.Name)} 손에 넣고 덱을 섞습니다.");
                }
            }
            rt.Game.MtsFlipSideScheme(scheme, "21184b", "생크추어리 컴퓨터 해킹");
        }
    }

    /// <summary>방어 프로토콜(21184b) — 플레이어 페이즈 끝마다 충돌 카운터.</summary>
    [CardHandler("21184b", Trigger = CardTrigger.SideSchemeEnter)]
    public sealed class DefensiveProtocolsHandler : ISideSchemeEnterHandler
    {
        public void OnSideSchemeEnter(CardRuntime rt, Card scheme)
        {
            rt.Say("방어 프로토콜: 플레이어 페이즈가 끝날 때마다 충돌 카운터가 1개씩 놓입니다.");
        }
    }

    /// <summary>노른 스톤 찾기(21186a) — 격파될 때 노른 스톤을 놓고 오딘의 갑옷 탈환으로 뒤집힌다.</summary>
    [CardHandler("21186a", Trigger = CardTrigger.SideSchemeDefeat)]
    public sealed class FindNornStonesHandler : ISideSchemeDefeatHandler
    {
        public void OnSideSchemeDefeated(CardRuntime rt, Card scheme)
        {
            if (rt.Game.IsTextBlanked(scheme)) return;   // 구간21 재검수
            foreach (PlayerState p in rt.Game.PlayersInPlayerOrder())
            {
                if (p.Defeated) continue;
                using (rt.Game.As(p))
                {
                    Card norn = rt.Game.NewCard("21187a");
                    norn.Zone = Zone.Play;
                    norn.FaceDown = false;   // 셋업 면(21187a)이 앞면이다
                    p.Play.Add(norn);
                    rt.Say($"{p.Label}: 노른 스톤을 셋업 면으로 놓습니다.");
                }
            }
            rt.Game.MtsFlipSideScheme(scheme, "21186b", "노른 스톤 찾기");
        }
    }

    /// <summary>오딘의 갑옷 탈환(21186b) — 오딘을 왕 면으로.</summary>
    [CardHandler("21186b", Trigger = CardTrigger.SideSchemeDefeat)]
    public sealed class RetrieveOdinsArmorHandler : ISideSchemeDefeatHandler
    {
        public void OnSideSchemeDefeated(CardRuntime rt, Card scheme)
        {
            if (rt.Game.IsTextBlanked(scheme)) return;   // 구간21 재검수
            Card odin = rt.Game.MtsOdin;
            if (odin == null) return;
            rt.Say("오딘의 갑옷 탈환: 오딘의 피해를 모두 치료하고 [[왕]] 면으로 뒤집습니다.");
            Card king = rt.Game.NewCard("21139b");
            king.Zone = Zone.Play;
            king.MaxHp = king.Def.Hp;
            // 웨이브4 재검사 D — 뒤집기라 소진·상태·카운터는 승계되고 피해만 모두
            // 치료된다. 조종자는 첫 번째 플레이어다(어느 영역에 있었든 옮긴다).
            king.Exhausted = odin.Exhausted;
            king.Status = odin.Status;
            king.StunCards = odin.StunCards;
            king.ConfuseCards = odin.ConfuseCards;
            king.Counters = odin.Counters;
            if (odin.Host != null) { odin.Host.Attachments.Remove(odin); odin.Host = null; }
            foreach (PlayerState p in rt.Game.Players) p.Play.Remove(odin);
            king.Owner = rt.Game.FirstPlayer;
            rt.Game.FirstPlayer.Play.Add(king);
            rt.Game.MtsOdin = king;
            rt.Refresh();
        }
    }

    /// <summary>노른 스톤(21187a/b) — 영속, 영웅 행동으로 뒤집기/일상 행동으로 치료.</summary>
    [CardHandler("21187a", Trigger = CardTrigger.Activate)]
    public sealed class NornStoneHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card)
        {
            if (rt.Game.IsTextBlanked(card)) return;
            PlayerState owner = rt.Game.ControllerOf(card) ?? rt.Active;
            if (owner.Form != Form.Hero) { rt.Say("노른 스톤의 영웅 행동은 히어로 형태에서만 사용할 수 있습니다."); return; }
            // 웨이브4 재검사 D — 준비가 막히면(얼어붙음·부자연스러운 폭풍) 뒤집기도
            // 일어나지 않는다. 뒤집기는 뒷면(21187b) 정의로 실제로 바꾼다(전에는
            // FaceDown 표시만 해 영웅 행동을 반복할 수 있었고 일상 행동에 닿지 못했다).
            // 확인 필요 11 — 이미 준비 상태여도 뒤집기는 허용한다(TryReady가 그대로 통과).
            if (!rt.TryReady(owner.Identity, "준비", owner)) { rt.Say("노른 스톤: 히어로를 준비시킬 수 없어 뒤집지 않습니다."); return; }
            if (CardDatabase.All.TryGetValue("21187b", out CardDef back)) card.Def = back;
            card.FaceDown = false;
            rt.Say("노른 스톤: 히어로를 준비시킵니다. (카드를 뒤집습니다)");
            rt.Refresh();
        }
    }

    [CardHandler("21187b", Trigger = CardTrigger.Activate)]
    public sealed class NornStoneBackHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card)
        {
            if (rt.Game.IsTextBlanked(card)) return;
            PlayerState owner = rt.Game.ControllerOf(card) ?? rt.Active;
            if (owner.Form != Form.AlterEgo) { rt.Say("노른 스톤의 일상 행동은 일상 형태에서만 사용할 수 있습니다."); return; }
            if (card.Exhausted) { rt.Say("노른 스톤은 이미 소진되었습니다."); return; }
            card.Exhausted = true;
            using (rt.Game.As(owner)) rt.Heal(owner.Identity, 1);
            rt.Say("노른 스톤: 아이덴티티 피해 1점을 치료합니다.");
            rt.Refresh();
        }
    }

    /// <summary>소환되어 돌아가다(21188) — 네메시스 하수인을 찾아 교전.</summary>
    [CardHandler("21188", Trigger = CardTrigger.Treachery)]
    public sealed class SummonedBackHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card c)
        {
            // 구간21 E7 — "your nemesis minion": 공개한 플레이어 본인의 네메시스만.
            // (2인에서는 영웅마다 네메시스 세트가 따로 놓여 있어 아무거나 집으면 남의 것이 나온다.)
            string nemCode = rt.Active != null && rt.Active.HeroDeck != null ? rt.Active.HeroDeck.NemesisMinion : "";
            var nem = rt.Game.EncounterDeck.Concat(rt.Game.EncounterDiscard).Concat(rt.Game.SetAside)
                .Where(x => x.Def.Kind == CardType.Minion && (x.Def.Set ?? "").EndsWith("_nemesis", StringComparison.Ordinal)
                    && (string.IsNullOrEmpty(nemCode) || x.Def.Code == nemCode))
                .ToList();
            Card pick = nem.FirstOrDefault();
            if (pick == null)
            {
                rt.Say("소환되어 돌아가다: 네메시스 하수인이 없습니다.");
                rt.Game.Shuffle(rt.Game.EncounterDeck);   // v3.15.18 — 21188 탐색(RRG p.39)
                return;
            }
            rt.Game.EncounterDeck.Remove(pick);
            rt.Game.EncounterDiscard.Remove(pick);
            rt.Game.SetAside.Remove(pick);
            rt.Say($"소환되어 돌아가다: {Josa.Eul(pick.Name)} 당신과 교전 상태로 놓습니다.");
            rt.Game.PutMinion(pick, false);   // v3.15.8 — put it into play
            rt.Game.Shuffle(rt.Game.EncounterDeck);
        }
    }

    /// <summary>던전을 열어라(21189a) — 격파될 때 [[포로]] 동료를 하나씩 놓는다.</summary>
    [CardHandler("21189a", Trigger = CardTrigger.SideSchemeDefeat)]
    public sealed class OpenTheDungeonsHandler : ISideSchemeDefeatHandler
    {
        public void OnSideSchemeDefeated(CardRuntime rt, Card scheme)
        {
            if (rt.Game.IsTextBlanked(scheme)) return;   // 구간21 재검수
            string[] captives = { "21190", "21191", "21192", "21193" };
            // 웨이브4 재검사 D — 각 플레이어가 선 플레이어 순서로 고르고, 동료 진입
            // 효과(볼스태그 강인함 등)도 거친다. 같은 이름의 고유 동료가 이미 있으면
            // 그 포로는 고를 수 없다.
            foreach (PlayerState p in rt.Game.LivingPlayersFromFirst())
            {
                var avail = captives.Where(code =>
                    !rt.Game.AllPlay.Any(c => c.Def.Code == code) &&
                    !rt.Game.AllPlay.Any(c => c.Def.Unique && CardDatabase.All.TryGetValue(code, out CardDef d) &&
                        d.Unique && string.Equals(c.Def.En, d.En, StringComparison.OrdinalIgnoreCase))).ToList();
                if (avail.Count == 0) break;
                using (rt.Game.As(p))
                {
                    var q = new ChoicePrompt { Title = "던전을 열어라 — 구출할 동료", PreviewCode = "21189a", Cancelable = false };
                    foreach (string code in avail) q.Add(rt.Game.CardDefName(code), code);
                    int i = rt.Choose(q);
                    string pick = i >= 0 && i < q.Options.Count ? (string)q.Options[i].Tag : avail[0];
                    Card ally = rt.Game.NewCard(pick);
                    ally.Zone = Zone.Play;
                    ally.MaxHp = ally.Def.Hp;
                    ally.Owner = p;
                    p.Play.Add(ally);
                    rt.Say($"{p.Label}: {Josa.Eul(ally.Name)} 구출해 플레이 영역에 놓습니다.");
                    rt.Game.OnAllyEnter(ally);
                }
            }
            // 웨이브4 재검사 D — 이 카드를 뒤집으면 요르문간드(21189b)가 로키에게
            // 장착된다(전에는 뒤집기가 아예 없었다).
            rt.Game.MtsFlipSideScheme(scheme, "21189b", "던전을 열어라");
            Card jorm = rt.Game.SideSchemes.FirstOrDefault(c => c.Def.Code == "21189b");
            if (jorm != null)
            {
                rt.Game.SideSchemes.Remove(jorm);
                if (rt.Villain != null && !rt.Villain.Attachments.Any(a => a.Def.Code == "21189b"))
                {
                    jorm.Zone = Zone.Play;
                    jorm.Host = rt.Villain;
                    rt.Villain.Attachments.Add(jorm);
                    rt.Villain.MaxHp += 4 * rt.PlayerCount;
                    rt.Say($"요르문간드: {rt.Villain.Name}에게 장착되어 최대 체력이 {rt.Villain.MaxHp}가 됩니다.");
                }
            }
            rt.Refresh();
        }
    }

    /// <summary>요르문간드(21189b) — 로키에게 체력 +4[per_hero].</summary>
    [CardHandler("21189b", Trigger = CardTrigger.Attach)]
    public sealed class JormungandrHandler : IAttachHandler
    {
        public bool Attach(CardRuntime rt, Card attachment)
        {
            if (rt.Villain == null) return false;
            if (rt.Villain.Attachments.Contains(attachment)) return true;   // 구간21 재검수 — 중복 장착 시 체력 이중 증가 방지
            attachment.Zone = Zone.Play;
            attachment.Host = rt.Villain;
            rt.Villain.Attachments.Add(attachment);
            rt.Villain.MaxHp += 4 * rt.PlayerCount;
            rt.Say($"요르문간드: {rt.Villain.Name}의 최대 체력이 {rt.Villain.MaxHp}로 늘어납니다.");
            rt.Refresh();
            return true;
        }
    }
}
