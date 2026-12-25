using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine.Cards;

namespace MarvelChampionsPC.Engine.Cards.Handlers
{
    /// <summary>
    /// v3.15.12 — Wave 4B(22~26) **플레이어 카드 46장**의 효과 등록.
    ///
    /// 전에는 데이터만 있고 등록이 없어 "효과는 지금 시점에는 발동하지 않습니다"로 끝났다
    /// (`V31511_AUDIT_WAVE4B_HEROES_HOOD.md` C1·C2). 재판 카드는 기존 구현과 같은 문장으로 새로 썼다.
    /// </summary>
    public static class Wave4BPlayerHandlers
    {
    }

    // ══════════════════════════════════════════════ 네뷸라(22)

    /// <summary>22013 베놈 — 메인 음모에 위협이 없는 동안 결과 피해 -1(ConsequentialDamage 가 본다).</summary>
    [CardHandler("22013", Trigger = CardTrigger.AllyEnter)]
    public sealed class W4BVenomEnter : IAllyEnterHandler
    {
        public void OnEnterPlay(CardRuntime rt, Card ally)
        {
            rt.Say("베놈: 메인 음모에 위협이 없는 동안 받는 결과 피해가 1 줄어듭니다.");
        }
    }

    /// <summary>22015 어느 쪽이든 — 조우 덱에서 부가 음모 1장을 공개하고 카드 3장(라운드 1회).</summary>
    [CardHandler("22015", Trigger = CardTrigger.Event)]
    public sealed class W4BWhicheverWay : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            // v3.15.16 — 라운드 1회 한도는 공용 게이트(CardSystem.DispatchCore)가 개시 시점에 차감한다.
            //   (기존 Wave4BUseOncePerRound 는 게임 전체 1회였으나, Limit 은 플레이어별이다 — RRG p.26-27 "per instance".)
            // 웨이브4 재검사 — 탐색(search)은 조우 덱을 뒤져 부가 음모를 골라 공개하고 섞는 것이다.
            // 예전에는 나올 때까지 버리며 뒤졌고, 못 찾아도 카드 3장을 뽑았다(화살표 뒤 효과).
            var schemes = rt.Game.EncounterDeck.Where(c => c.Def != null && c.Def.Kind == CardType.SideScheme).ToList();
            if (schemes.Count == 0)
            {
                rt.Say("어느 쪽이든: 조우 덱에 부가 음모가 없어 카드를 뽑지 않습니다.");
                rt.Game.Shuffle(rt.Game.EncounterDeck);
                return;
            }
            Card pick = schemes[0];
            if (schemes.Count > 1)
            {
                var sp = new ChoicePrompt { Title = "어느 쪽이든 — 공개할 부가 음모", PreviewCode = "22015", Cancelable = false };
                foreach (Card s in schemes) sp.Add(s.Name, s);
                int si = rt.Choose(sp);
                if (si >= 0 && si < sp.Options.Count) pick = (Card)sp.Options[si].Tag;
            }
            rt.Game.EncounterDeck.Remove(pick);
            rt.Say($"어느 쪽이든: 부가 음모 '{pick.Name}'을(를) 공개합니다.");
            rt.Game.PutSideScheme(pick, "어느 쪽이든");
            rt.Game.Shuffle(rt.Game.EncounterDeck);
            if (rt.GameEnded) return;
            rt.Say("어느 쪽이든: 카드 3장을 뽑습니다.");
            rt.Draw(3);
        }
    }

    /// <summary>22016 결의 — 자원으로 소비한 뒤 메인 음모 위협 1 제거(Wave4BAfterResourceSpent).</summary>
    [CardHandler("22016", Trigger = CardTrigger.Resource)]
    public sealed class W4BResolveResource : IResourceHandler
    {
        public bool AddResourceOption(CardRuntime rt, Card card, Card playing, List<ResourceOption> opts)
        {
            opts.Add(new ResourceOption
            {
                Id = "w4bresolve:" + card.Uid,
                Label = card.Name + " (만능 1)",   // 웨이브4 재검사(26) — 보존 자원은 [wild]
                Type = "wild",
                Value = 1,
                Card = card,
                Source = "hand"
            });
            return true;
        }
    }

    /// <summary>22019 히어로의 직감 — 히어로 저지 +1(Players.HeroThw).</summary>
    [CardHandler("22019", Trigger = CardTrigger.AllyEnter)]
    public sealed class W4BHeroicIntuition : IAllyEnterHandler
    {
        public void OnEnterPlay(CardRuntime rt, Card ally) { }
    }

    /// <summary>22020 코스모 — 공격·저지 시 카드 종류를 말해 결과 피해를 막는다(Wave3OfferCosmo 와 같은 처리).</summary>
    [CardHandler("22020", Trigger = CardTrigger.AllyEnter)]
    public sealed class W4BCosmoEnter : IAllyEnterHandler
    {
        public void OnEnterPlay(CardRuntime rt, Card ally)
        {
            rt.Say("코스모: 공격·저지할 때 카드 종류를 말해 결과 피해를 막을 수 있습니다.");
        }
    }

    /// <summary>22021 노웨어 — 동료 한도 +1·가디언 동료 플레이 뒤 그 플레이어 1장(Wave4BOnAllyPlayedFor).</summary>
    [CardHandler("22021", Trigger = CardTrigger.AllyEnter)]
    public sealed class W4BKnowhere : IAllyEnterHandler
    {
        public void OnEnterPlay(CardRuntime rt, Card ally)
        {
            rt.Say("노웨어: 동료 한도 +1. 가디언 동료를 플레이하면 그 플레이어가 카드 1장을 뽑습니다.");
        }
    }

    /// <summary>22022 타노스의 딸들 — 카드 3장.</summary>
    [CardHandler("22022", Trigger = CardTrigger.Event)]
    public sealed class W4BDaughtersOfThanos : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            rt.Say("타노스의 딸들: 카드 3장을 뽑습니다.");
            rt.Draw(3);
        }
    }

    /// <summary>22023 응급처치 — 아무 캐릭터나 피해 2 치료.</summary>
    [CardHandler("22023", Trigger = CardTrigger.Event)]
    public sealed class W4BFirstAid : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            var cands = new List<Card>();
            foreach (PlayerState p in rt.Game.PlayersInPlayerOrder())
            {
                if (p.Defeated || p.Identity == null) continue;
                cands.Add(p.Identity);
                cands.AddRange(p.Play.Where(c => c.Def != null && c.Def.Kind == CardType.Ally && c.Damage > 0));
            }
            // 웨이브4 재검사 — "any character"라 빌런·하수인도 대상이다.
            if (rt.Game.Villain != null) cands.Add(rt.Game.Villain);
            cands.AddRange(rt.Minions);
            cands = cands.Where(c => c.Damage > 0).Distinct().ToList();
            if (cands.Count == 0) { rt.Say("응급처치: 치료할 피해가 없습니다."); return; }
            Card pick = cands.Count == 1 ? cands[0] : rt.PickCharacter("응급처치 — 피해 2 치료", cands, true);
            if (pick == null) pick = cands[0];
            rt.Say($"응급처치: {pick.Name}의 피해 2점을 치료합니다.");
            rt.Heal(pick, 2);
        }
    }

    /// <summary>22029 자기 보존 — 네뷸라 -1/-1/-1 · 가모라 +1 공격/관통(수치 훅에서 본다).</summary>
    [CardHandler("22029", Trigger = CardTrigger.SideSchemeEnter)]
    public sealed class W4BSelfPreservation : ISideSchemeEnterHandler
    {
        public void OnSideSchemeEnter(CardRuntime rt, Card scheme)
        {
            rt.Say("자기 보존: 네뷸라는 저지·공격·방어 -1, 가모라는 공격 +1과 관통을 얻습니다.");
        }
    }

    /// <summary>22031 옛 라이벌 — 가모라가 당신을 공격한다(소진 없이). 아니면 쇄도.</summary>
    [CardHandler("22031", Trigger = CardTrigger.Treachery)]
    public sealed class W4BOldRival : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery)
        {
            // 웨이브4 재검사 — 가모라 히어로도 공격한다(예전에는 동료·하수인만 봤다).
            // 동료는 다른 플레이어의 것도 포함한다.
            Card gamora = rt.Game.AllPlay.FirstOrDefault(c => c.Def != null && c.Def.Code == "22002" && c.Def.Kind == CardType.Ally);
            Card minion = rt.Minions.FirstOrDefault(m => m.Def != null && m.Def.Code == "22028");
            PlayerState gamoraHero = rt.Game.Players.FirstOrDefault(p => !p.Defeated && p.HeroDef != null && p.HeroDef.Code == "18001a");
            // 확인 필요 5 — 본문에 형태 제한이 없으므로 일상 형태에서도 가모라가 공격한다
            // (공격 값 그대로 적용). 가모라 히어로가 일상 형태여도 마찬가지다.
            if (gamoraHero != null)
            {
                int atk = gamoraHero.HeroAtk;
                rt.Say($"옛 라이벌: 가모라(히어로)가 {atk} 공격합니다. (소진하지 않음)");
                // 구간22 E2 — 아군 캐릭터의 공격도 실제 공격으로 해결한다. 기절 등으로
                //   공격이 이루어지지 않았으면 원문대로 쇄도를 얻는다.
                rt.Game.AttackPlayer(atk, false, false, "옛 라이벌", true, gamoraHero.Identity);
                if (!rt.Game.LastAttackPlayerMade) rt.Game.Surge("옛 라이벌");
                return;
            }
            if (gamora != null)
            {
                int atk = rt.Game.AllyAtk(gamora);
                rt.Say($"옛 라이벌: 가모라(동료)가 {atk} 공격합니다. (소진하지 않음)");
                rt.Game.AttackPlayer(atk, false, false, "옛 라이벌", true, gamora);
                if (!rt.Game.LastAttackPlayerMade) rt.Game.Surge("옛 라이벌");
                return;
            }
            if (minion != null)
            {
                // 확인 필요 5 — 하수인 가모라도 암약이 아니라 공격으로 처리한다(일상 형태 포함).
                // 기절 상태면 공격이 이루어지지 않으므로 쇄도를 얻는다.
                // 소진 상태여도 카드 효과 공격은 한다(2026-12-24 결정).
                if (minion.Stunned)
                {
                    minion.Status &= ~Status.Stunned;
                    rt.Say("옛 라이벌: 가모라(하수인)가 기절 상태라 공격하지 못합니다. (기절 제거) — 쇄도를 얻습니다.");
                    rt.Game.Surge("옛 라이벌");
                    return;
                }
                // MinionAtk가 장착물 인쇄 공격 보정을 이미 합산한다(이중 합산 금지 — 2026-12-17 전수 대조).
                int atk = rt.Game.MinionAtk(minion) + minion.TempAtk;
                rt.Say($"옛 라이벌: 가모라(하수인)가 {atk} 공격합니다.");
                rt.Game.AttackPlayer(atk, rt.Game.EnemyAttackHasOverkill(minion), false, "옛 라이벌", true, minion);
                return;
            }
            rt.Say("옛 라이벌: 가모라가 플레이 영역에 없습니다 — 쇄도를 얻습니다.");
            rt.Game.Surge("옛 라이벌");
        }
    }

    /// <summary>22030 치명적인 무기 — 가모라(하수인·히어로·동료)에게 장착, 없으면 빌런에게.
    /// 웨이브4 재검사 — 예전에는 장착 핸들러가 없어 항상 빌런에게 붙었다.</summary>
    [CardHandler("22030", Trigger = CardTrigger.Attach)]
    public sealed class W4BLethalWeaponAttach : IAttachHandler
    {
        public bool Attach(CardRuntime rt, Card attachment)
        {
            Card host = rt.Minions.FirstOrDefault(m => m.Def != null && m.Def.Code == "22028");
            if (host == null)
            {
                PlayerState hero = rt.Game.Players.FirstOrDefault(p => !p.Defeated && p.HeroDef != null && p.HeroDef.Code == "18001a");
                if (hero != null) host = hero.Identity;
            }
            if (host == null)
                host = rt.Game.AllPlay.FirstOrDefault(c => c.Def != null && c.Def.Code == "22002" && c.Def.Kind == CardType.Ally);
            if (host == null) return false;   // 기본 경로(빌런 장착)로
            attachment.Zone = Zone.Play;
            attachment.Host = host;
            host.Attachments.Add(attachment);
            rt.Say($"치명적인 무기: {host.Name}에게 장착됩니다.");
            rt.Refresh();
            return true;
        }
    }

    /// <summary>22032 에너지 창 — [[가디언]] 동료에게 장착(+2 공격·관통).</summary>
    [CardHandler("22032", Trigger = CardTrigger.Activate)]
    public sealed class W4BEnergyWindow : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card)
        {
        }
    }

    /// <summary>22035 명예 가디언 — 아군 캐릭터에게 장착(+1 체력·[[가디언]]).</summary>
    [CardHandler("22035", Trigger = CardTrigger.Activate)]
    public sealed class W4BHonoraryGuardian : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card)
        {
        }
    }

    // ══════════════════════════════════════════════ 워 머신(23)

    /// <summary>23012 블랙 팬서 — 등장 시 버린 더미의 지휘 이벤트를 골라 뒷면으로 장착.
    /// 웨이브4 재검사(23) — 장착된 이벤트를 손에 있는 것처럼 플레이하는 경로(클릭 발동)도 연결한다.</summary>
    [CardHandler("23012", Trigger = CardTrigger.AllyEnter)]
    [CardHandler("23012", Trigger = CardTrigger.Activate)]
    public sealed class W4BBlackPanther : IAllyEnterHandler, IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card)
        {
            Card attached = card.Attachments.FirstOrDefault(a => a != null && a.Def != null && a.Def.Kind == CardType.Event);
            if (attached == null) { rt.Say("블랙 팬서: 장착된 이벤트가 없습니다."); return; }
            card.Attachments.Remove(attached);
            attached.Host = null;
            attached.FaceDown = false;
            attached.Zone = Zone.Hand;
            rt.Hand.Add(attached);
            rt.Say($"블랙 팬서: 장착된 '{attached.Name}'을(를) 손에 있는 것처럼 플레이합니다.");
            rt.Refresh();
            bool played = rt.Game.PlayCard(attached);
            // 구간22 E4 — 비용 부족·취소로 플레이하지 못하면 손패에 남기지 않고
            //   다시 뒷면으로 장착한다(조캐스타 26013·화살통과 같은 처리).
            // 구간22 재검수 E4 — 성패는 손패 잔류가 아니라 PlayCard 반환값으로 가른다.
            //   효과가 자기 자신을 손으로 되돌린 성공 플레이는 손에 그대로 두고,
            //   실패했는데 해결 중에 블랙 팬서가 플레이 영역을 떠났으면 재장착할 곳이
            //   없으므로 버린 더미로 보낸다(손에 남기지 않는다).
            if (!played && rt.Hand.Contains(attached))
            {
                rt.Hand.Remove(attached);
                if (card.Zone == Zone.Play && rt.Play.Contains(card))
                {
                    attached.Zone = Zone.Play;
                    attached.FaceDown = true;
                    attached.Host = card;
                    card.Attachments.Add(attached);
                    rt.Say($"블랙 팬서: '{attached.Name}'을(를) 플레이하지 않아 다시 뒷면으로 장착합니다.");
                }
                else
                {
                    attached.Host = null;
                    attached.FaceDown = false;
                    attached.Zone = Zone.Discard;
                    if (!rt.Discard.Contains(attached)) rt.Discard.Add(attached);
                    rt.Say($"블랙 팬서: '{attached.Name}'을(를) 플레이하지 못했고 블랙 팬서가 떠나 버린 더미로 보냅니다.");
                }
                rt.Refresh();
            }
        }

        public void OnEnterPlay(CardRuntime rt, Card ally)
        {
            // v3.15.17 — 공개 과정 반응 연기(G, RRG v1.8 p.38): 이 반응이 공개 과정 중에
            //   격발되면 공개 1~4단계가 끝날 때까지 대기한다. 공개 밖이면 바로 해결한다.
            Game g = rt.Game;
            if (g.TryDeferRevealResponse("블랙 팬서", "동료가 들어온 뒤", () => { ResolveEnter(rt, ally); return true; })) return;
            ResolveEnter(rt, ally);
        }

        private void ResolveEnter(CardRuntime rt, Card ally)
        {
            var evs = rt.Discard.Where(c => c.Def != null && c.Def.Kind == CardType.Event && c.Def.Faction == Faction.Leadership).ToList();
            if (evs.Count == 0) { rt.Say("블랙 팬서: 버린 더미에 지휘 이벤트가 없습니다."); return; }
            // 웨이브4 재검사(23) — 선택 반응이라 장착하지 않을 수 있다.
            var q = new ChoicePrompt { Title = "블랙 팬서", Message = "버린 카드 더미의 지휘 이벤트 1장을 골라 블랙 팬서에게 뒷면으로 장착할까요?", PreviewCode = "23012", CancelLabel = "넘어간다" };
            q.Add("장착한다");
            if (rt.Choose(q) != 0) return;
            Card pick = evs.Count == 1 ? evs[0] : rt.PickCharacter("블랙 팬서 — 장착할 지휘 이벤트", evs);
            if (pick == null) return;
            rt.Discard.Remove(pick);
            rt.Game.ResetCard(pick);
            pick.Zone = Zone.Play;
            pick.FaceDown = true;
            pick.Host = ally;
            ally.Attachments.Add(pick);
            rt.Say($"블랙 팬서: '{pick.Name}'을(를) 그에게 뒷면으로 장착합니다. (손에 있는 것처럼 플레이할 수 있습니다)");
        }
    }

    /// <summary>23013 캡틴 마블 — 덱 4장 버려 에너지 자원 수만큼 피해 3/기절.</summary>
    [CardHandler("23013", Trigger = CardTrigger.AllyEnter)]
    public sealed class W4BCaptainMarvel : IAllyEnterHandler
    {
        public void OnEnterPlay(CardRuntime rt, Card ally)
        {
            // v3.15.17 — 공개 과정 반응 연기(G, RRG v1.8 p.38): 이 반응이 공개 과정 중에
            //   격발되면 공개 1~4단계가 끝날 때까지 대기한다. 공개 밖이면 바로 해결한다.
            Game g = rt.Game;
            if (g.TryDeferRevealResponse("캡틴 마블", "동료가 들어온 뒤", () => { ResolveEnter(rt, ally); return true; })) return;
            ResolveEnter(rt, ally);
        }

        private void ResolveEnter(CardRuntime rt, Card ally)
        {
            // 웨이브4 재검사(23) — 선택 반응이라 덱을 버리지 않을 수 있다.
            var q = new ChoicePrompt { Title = "캡틴 마블", Message = "덱 맨 위 4장을 버리고, 기본 [energy] 자원이 있으면 적 하나에게 피해 3점을 줄까요?", PreviewCode = "23013", CancelLabel = "넘어간다" };
            q.Add("버린다");
            if (rt.Choose(q) != 0) return;
            var gone = rt.Game.DiscardTopCards(4, "캡틴 마블");
            int energy = gone.Count(c => HasPrintedEnergy(c));
            if (energy <= 0) { rt.Say("캡틴 마블: 기본 [energy] 자원이 없어 효과가 없습니다."); return; }
            Card t = rt.PickEnemy("캡틴 마블 — 피해 3", true, true, true);
            if (t == null) return;
            rt.Say($"캡틴 마블: {t.Name}에게 피해 3점");
            // 공격이 아닌 피해라 경호·보복이 적용되지 않는다.
            rt.DealDamage(t, 3, "캡틴 마블", true);
            if (energy > 1 && t != null && rt.Game.EnemyAsSameCharacter(t) != null)
            {
                rt.Say("캡틴 마블: 기본 [energy] 자원이 2개 이상 → 그 적을 기절시킵니다.");
                rt.AddStatus(t, Status.Stunned, "기절");
            }
        }

        private static bool HasPrintedEnergy(Card c)
        {
            if (c == null || c.Def == null || c.Def.Res == null) return false;
            return c.Def.Res.Contains("energy");
        }
    }

    /// <summary>23014 팔콘 — 조우 덱 위 3장 확인, 배반 1장마다 위협 1 제거.</summary>
    [CardHandler("23014", Trigger = CardTrigger.AllyEnter)]
    public sealed class W4BFalcon : IAllyEnterHandler
    {
        public void OnEnterPlay(CardRuntime rt, Card ally)
        {
            // v3.15.17 — 공개 과정 반응 연기(G, RRG v1.8 p.38): 이 반응이 공개 과정 중에
            //   격발되면 공개 1~4단계가 끝날 때까지 대기한다. 공개 밖이면 바로 해결한다.
            Game g = rt.Game;
            if (g.TryDeferRevealResponse("팔콘", "동료가 들어온 뒤", () => { ResolveEnter(rt, ally); return true; })) return;
            ResolveEnter(rt, ally);
        }

        private void ResolveEnter(CardRuntime rt, Card ally)
        {
            // 웨이브4 재검사(23) — 선택 반응이다.
            var q = new ChoicePrompt { Title = "팔콘", Message = "조우 덱 맨 위 3장을 보고, 배반 카드 1장마다 음모 하나에서 위협 1을 제거할까요?", PreviewCode = "23014", CancelLabel = "넘어간다" };
            q.Add("본다");
            if (rt.Choose(q) != 0) return;
            var top = new List<Card>();
            // 조우 덱이 3장 미만이면 버린 더미를 섞어 채운 뒤 계속 본다(안젤라와 같은 처리).
            for (int i = 0; i < 3; i++)
            {
                Card c = rt.Game.TopEncounter();
                if (c == null) break;
                top.Add(c);
            }
            int treacheries = top.Count(c => c.Def != null && c.Def.Kind == CardType.Treachery);
            rt.Say($"팔콘: 조우 덱 위 {top.Count}장을 봅니다 — " + string.Join(", ", top.Select(c => c.Name)));
            // 본 카드를 원래 순서대로 조우 덱 맨 위에 되돌린다.
            for (int i = top.Count - 1; i >= 0; i--)
            {
                Card c = top[i];
                c.Zone = Zone.EncounterDeck;
                rt.Game.EncounterDeck.Insert(0, c);
            }
            for (int n = 0; n < treacheries && !rt.GameEnded; n++)
            {
                Card s = rt.PickSchemeForThreatRemoval(1, treacheries > 1 ? $"{n + 1}/{treacheries}" : null);
                if (s == null) break;
                rt.Say($"팔콘: 배반 {treacheries}장 → '{s.Name}'에서 위협 1을 제거합니다.");
                rt.RemoveThreat(s, 1, "팔콘", false);   // 결정8-2 — (thwart) 표기 없는 위협 제거는 비저지
            }
        }
    }

    /// <summary>23015 골리앗 — 행동: 공격 +4(이번 단계), 단계가 끝나면 버린다(단계당 1회).</summary>
    [CardHandler("23015", Trigger = CardTrigger.Activate)]
    public sealed class W4BGoliath : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card)
        {
            // 웨이브4 재검사(23) — 행동에 소진 비용이 없다. 소진 상태여도 쓸 수 있고,
            //   쓴 뒤에도 소진되지 않아 그 단계에 공격 +4로 기본 공격할 수 있다.
            // v3.15.17 — Limit once per 공용 게이트로 이관(RRG p.26-27).
            if (!rt.Game.LimitUsage.CanUse(LimitRegistry.ForAbility("23015", "action"), card, rt.Game.Active)) { rt.Say("골리앗의 행동은 단계당 1회만 사용할 수 있습니다."); return; }
            rt.Game.LimitUsage.TryConsume(LimitRegistry.ForAbility("23015", "action"), card, rt.Game.Active);
            rt.Game.W5FAddPhaseTemp(card, 4, 0);   // 구간5B — 단계 끝까지
            if (!rt.Game.Wave4BPhaseEndDiscard.Contains(card)) rt.Game.Wave4BPhaseEndDiscard.Add(card);
            rt.Say("골리앗: 이번 단계가 끝날 때까지 공격 +4. (단계가 끝나면 버립니다)");
            rt.Refresh();
        }
    }

    /// <summary>23017 기습 — 특성 공유 동료를 손에서 플레이 영역에(단계가 끝나면 버린다).</summary>
    [CardHandler("23017", Trigger = CardTrigger.Event)]
    public sealed class W4BAmbush : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            // 웨이브4 재검사(23) — 이미 플레이 영역에 있는 고유 동료와 같은 카드는 놓을 수 없다.
            var cands = rt.Hand.Where(c => c.Def != null && c.Def.Kind == CardType.Ally && SharesTrait(rt, c) &&
                                           !rt.Game.DuplicateUniqueInPlay(c)).ToList();
            if (cands.Count == 0) { rt.Say("기습: 아이덴티티와 특성을 공유하는 동료가 손에 없습니다."); return; }
            Card pick = cands.Count == 1 ? cands[0] : rt.PickCharacter("기습 — 낼 동료", cands);
            if (pick == null) return;
            rt.Hand.Remove(pick);
            pick.Zone = Zone.Play;
            pick.MaxHp = pick.Def.Hp;
            pick.Owner = rt.Active;
            rt.Play.Add(pick);
            rt.Game.Wave4BPhaseEndDiscard.Add(pick);
            rt.Say($"기습: {pick.Name}을(를) 플레이 영역에 놓습니다. (이번 단계가 끝나면 버립니다)");
            // 동료 한도는 진입 능력 전에 적용한다(호출과 같은 순서).
            rt.Game.EnforceAllyLimitAfterPlay(pick);
            if (rt.Play.Contains(pick)) rt.Game.OnAllyEnter(pick);
        }

        private static bool SharesTrait(CardRuntime rt, Card ally)
        {
            if (ally.Def == null || rt.Identity == null) return false;
            foreach (string t in Game.TraitList(ally.Def.Traits))
                if (rt.HasTrait(rt.Identity, t)) return true;
            return false;
        }
    }

    /// <summary>23018 세상을 구하라 — 동료 1명을 버리고 그 기본 비용만큼 위협 제거.</summary>
    [CardHandler("23018", Trigger = CardTrigger.Event)]
    public sealed class W4BSaveTheDay : IEventCardHandler, IPlayBlockHandler
    {
        // 구간22 재검수 A4 — 버릴 동료가 없으면 비용을 내기 전에 막는다.
        public string BlockReason(CardRuntime rt, Card card)
        {
            var allies = rt.Play.Where(c => c.Def != null && !c.Def.Permanent && c.Def.Kind == CardType.Ally).ToList();
            if (allies.Count == 0) return "세상을 구하라: 버릴 동료가 없습니다.";
            // 비용 0 동료만 있으면 위협 제거가 0이라 음모 후보가 없어도 낼 수 있다.
            if (allies.All(c => Math.Max(0, c.Def.Cost) > 0) &&
                rt.Game.ThreatRemovalCandidates(false).Count == 0)
                return "세상을 구하라: 위협을 제거할 음모가 없습니다.";
            return null;
        }

        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            var cands = rt.Play.Where(c => c.Def != null && !c.Def.Permanent && c.Def.Kind == CardType.Ally).ToList(); // 영속 제외
            if (cands.Count == 0) { rt.Say("세상을 구하라: 버릴 동료가 없습니다."); return; }
            Card pick = cands.Count == 1 ? cands[0] : rt.PickCharacter("세상을 구하라 — 버릴 동료", cands);
            if (pick == null) return;
            // 웨이브4 재검사(23) — 기본 비용 그대로다(비용 0 동료면 위협 0 제거).
            int n = Math.Max(0, pick.Def.Cost);
            // 구간22 재검수 A4 — 대상 음모를 먼저 고르고, 취소·후보 없음이면 동료를
            //   버리지 않는다. 동료를 버리는 반응으로 고른 음모가 사라졌으면 다시 고른다.
            Card s = null;
            if (n > 0)
            {
                s = rt.PickSchemeForThreatRemoval(n);
                if (s == null) return;
            }
            rt.Say($"세상을 구하라: {pick.Name}을(를) 버립니다. (기본 비용 {n})");
            rt.Game.DiscardFromPlay(pick, "세상을 구하라");
            if (n <= 0) return;
            if (!rt.Game.ThreatRemovalCandidates(false).Contains(s))
            {
                s = rt.PickSchemeForThreatRemoval(n);
                if (s == null) return;
            }
            rt.RemoveThreat(s, n, "세상을 구하라", false);   // 결정8-2 — (thwart) 표기 없는 위협 제거는 비저지
        }
    }

    /// <summary>23019 마지막까지 싸워라 — 동료를 버리고 그 기본 비용만큼 피해.</summary>
    [CardHandler("23019", Trigger = CardTrigger.Event)]
    public sealed class W4BFightToTheLast : IEventCardHandler, IPlayBlockHandler
    {
        // 구간22 재검수 A4 — 버릴 동료가 없으면 비용을 내기 전에 막는다.
        public string BlockReason(CardRuntime rt, Card card)
        {
            bool any = rt.Play.Any(c => c.Def != null && !c.Def.Permanent && c.Def.Kind == CardType.Ally);
            if (!any) return "마지막까지 싸워라: 버릴 동료가 없습니다.";
            if (rt.Game.PickEnemyCandidates(true, true, true).Count == 0)
                return "마지막까지 싸워라: 피해를 줄 적이 없습니다.";
            return null;
        }

        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            var cands = rt.Play.Where(c => c.Def != null && !c.Def.Permanent && c.Def.Kind == CardType.Ally).ToList(); // 영속 제외
            if (cands.Count == 0) { rt.Say("마지막까지 싸워라: 버릴 동료가 없습니다."); return; }
            Card pick = cands.Count == 1 ? cands[0] : rt.PickCharacter("마지막까지 싸워라 — 버릴 동료", cands);
            if (pick == null) return;
            int n = Math.Max(0, pick.Def.Cost);
            // 구간22 재검수 A4 — 대상 적을 먼저 고르고, 취소·후보 없음이면 동료를
            //   버리지 않는다. 동료를 버리는 반응으로 고른 적이 사라졌으면 다시 고른다.
            Card t = rt.PickEnemy("마지막까지 싸워라 — 피해 " + n, true, true, true);
            if (t == null) return;
            rt.Say($"마지막까지 싸워라: {pick.Name}을(를) 버립니다. (기본 비용 {n})");
            rt.Game.DiscardFromPlay(pick, "마지막까지 싸워라");
            if (!rt.EnemiesContain(t))
            {
                t = rt.PickEnemy("마지막까지 싸워라 — 피해 " + n, true, true, true);
                if (t == null) return;
            }
            // 웨이브4 재검사(23) — 공격이 아닌 피해라 경호·보복이 적용되지 않는다.
            rt.DealDamage(t, n, "마지막까지 싸워라", true);
        }
    }

    /// <summary>23020 호출 — 아무 플레이어의 버린 더미 동료를 기본 비용을 지불해 낸다(21056 과 같은 카드).</summary>
    [CardHandler("23020", Trigger = CardTrigger.Event)]
    public sealed class W4BMakeTheCall : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            Wave4BMakeTheCall.Resolve(rt, "23020", "호출");
        }
    }

    /// <summary>23021 혁신 — 자원 소비 뒤 동료 1 피해 치료(Wave4BAfterResourceSpent).</summary>
    [CardHandler("23021", Trigger = CardTrigger.Resource)]
    public sealed class W4BInnovation : IResourceHandler
    {
        public bool AddResourceOption(CardRuntime rt, Card card, Card playing, List<ResourceOption> opts)
        {
            opts.Add(new ResourceOption
            {
                Id = "w4binnovation:" + card.Uid,
                // 웨이브4 재검사(23) — 인쇄 자원은 [wild]다(데이터 res도 wild).
                Label = card.Name + " (만능 1)",
                Type = "wild",
                Value = 1,
                Card = card,
                Source = "hand"
            });
            return true;
        }
    }

    /// <summary>23022 모킹버드 — 등장 시 적 하나를 기절.</summary>
    [CardHandler("23022", Trigger = CardTrigger.AllyEnter)]
    public sealed class W4BMockingbird : IAllyEnterHandler
    {
        public void OnEnterPlay(CardRuntime rt, Card ally)
        {
            // v3.15.17 — 공개 과정 반응 연기(G, RRG v1.8 p.38): 이 반응이 공개 과정 중에
            //   격발되면 공개 1~4단계가 끝날 때까지 대기한다. 공개 밖이면 바로 해결한다.
            Game g = rt.Game;
            if (g.TryDeferRevealResponse("모킹버드", "동료가 들어온 뒤", () => { ResolveEnter(rt, ally); return true; })) return;
            ResolveEnter(rt, ally);
        }

        private void ResolveEnter(CardRuntime rt, Card ally)
        {
            // 웨이브4 재검사(23) — 선택 반응이다.
            var q = new ChoicePrompt { Title = "모킹버드", Message = "적 하나를 기절 상태로 만들까요?", PreviewCode = "23022", CancelLabel = "넘어간다" };
            q.Add("기절시킨다");
            if (rt.Choose(q) != 0) return;
            // 2026-12-24 사용자 결정 — 사전 선택 수락 후 대상 취소는 효과만 취소하고
            // 동료 플레이 전체를 롤백하지 않는다(01083·03020·03002와 통일).
            rt.Game.SuppressPlayCancelDepth++;
            Card t;
            try { t = rt.PickEnemy("모킹버드 — 기절시킬 적", true, true, true); }
            finally { rt.Game.SuppressPlayCancelDepth--; }
            if (t == null) { rt.Say("모킹버드: 기절시킬 적이 없습니다."); return; }
            rt.AddStatus(t, Status.Stunned, "기절");
            rt.Say($"모킹버드: {t.Name}을(를) 기절시킵니다.");
        }
    }

    /// <summary>23024 둘이서 세상을 마주하다 — 덱에서 [[테크]] 업그레이드 1장을 놓고 아이언맨·워 머신을 준비.</summary>
    [CardHandler("23024", Trigger = CardTrigger.Event)]
    public sealed class W4BFaceTheWorld : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            // 웨이브4 재검사(23) — 탐색(search)은 덱 전체에서 고르는 것이지, 위에서부터
            //   버리며 첫 [[테크]]를 찾는 게 아니다. 찾지 않은 카드는 덱에 남아 섞인다.
            var pool = rt.Deck.Where(c => c.Def != null && c.Def.Kind == CardType.Upgrade &&
                                          Game.TraitsContain(c.Def.Traits, "Tech") &&
                                          !rt.Game.DuplicateUniqueInPlay(c)).ToList();
            Card found = null;
            if (pool.Count > 0)
                found = pool.Count == 1 ? pool[0] : rt.PickCharacter("둘이서 세상을 마주하다 — [[테크]] 업그레이드", pool);
            if (found != null)
            {
                rt.Deck.Remove(found);
                rt.Game.ResetCard(found);
                found.Zone = Zone.Play;
                found.Owner = rt.Active;
                if (!rt.Play.Contains(found)) rt.Play.Add(found);
                rt.Say($"둘이서 세상을 마주하다: '{found.Name}'을(를) 플레이 영역에 놓습니다.");
            }
            else rt.Say("둘이서 세상을 마주하다: [[테크]] 업그레이드를 찾지 못했습니다.");
            rt.Game.Shuffle(rt.Deck);
            // 아이언맨(아이덴티티 01029a·동료 23002·09039)과 워 머신(아이덴티티 23001a·동료 01030·04020)을 준비시킨다.
            // 2026-12-24 수정 — 예전에는 아이언맨 아이덴티티 대신 스파이더맨(01001)이 들어가 있었고
            // 워 머신 동료가 빠져 있었다. 코드 목록은 Wave63 팀업 판정과 동일하게 맞춘다.
            // 준비 금지는 TryReady가 막는다.
            var ready = new List<Card>();
            foreach (PlayerState pl in rt.Game.PlayersInPlayerOrder())
            {
                if (pl == null || pl.Defeated) continue;
                if (pl.Identity != null && (pl.HeroDef != null &&
                    (pl.HeroDef.Code == "01029a" || pl.HeroDef.Code == "23001a")))
                    ready.Add(pl.Identity);
                ready.AddRange(pl.Play.Where(x => x.Def != null && x.Def.Kind == CardType.Ally &&
                    (x.Def.Code == "23002" || x.Def.Code == "09039" ||
                     x.Def.Code == "01030" || x.Def.Code == "04020")));
            }
            foreach (Card c in ready.Distinct().ToList())
            {
                if (!c.Exhausted) continue;
                if (rt.Game.TryReady(c, "둘이서 세상을 마주하다"))
                    rt.Say($"둘이서 세상을 마주하다: {c.Name}을(를) 준비시킵니다.");
            }
            rt.Refresh();
        }
    }

    /// <summary>23030 치명적인 빛의 쇼 — 격파될 때 아이덴티티 각각에게 피해 1.</summary>
    [CardHandler("23030", Trigger = CardTrigger.SideSchemeDefeat)]
    public sealed class W4BLethalLightShow : ISideSchemeDefeatHandler
    {
        public void OnSideSchemeDefeated(CardRuntime rt, Card scheme)
        {
            rt.Say("치명적인 빛의 쇼: 아이덴티티 각각에게 피해 1점");
            foreach (PlayerState p in rt.Game.PlayersInPlayerOrder())
            {
                if (rt.GameEnded) return;
                if (p.Defeated || p.Identity == null) continue;
                using (rt.Game.As(p)) rt.DealDamage(p.Identity, 1, "치명적인 빛의 쇼");
            }
        }
    }

    /// <summary>23032 하나되어! — 어벤져+가디언을 소진해 공격 값 합만큼 피해(압살).</summary>
    [CardHandler("23032", Trigger = CardTrigger.Event)]
    public sealed class W4BUnited : IEventCardHandler, IPlayBlockHandler
    {
        public string BlockReason(CardRuntime rt, Card card)
        {
            var av = Wave4BUnion.AvengerCharacters(rt).Where(c => !c.Exhausted).ToList();
            var gu = Wave4BUnion.GuardianCharacters(rt).Where(c => !c.Exhausted).ToList();
            // 구간22 P2 — 한 캐릭터가 두 특성을 다 가져도 서로 다른 2명이 필요하다.
            if (!av.Any(a => gu.Any(g => g != a))) return "하나되어!: 준비된 [[어벤져]]·[[가디언]] 캐릭터가 모두 있어야 합니다.";
            // 구간22 재검수 A3 — 공격 후보가 없으면 비용을 내고 사라지지 않게 막는다
            //   (경호 하수인 자체는 후보라 경호만으로는 막지 않는다).
            if (rt.Game.PickEnemyCandidates(true, true, false).Count == 0)
                return "하나되어!: 공격할 적이 없습니다.";
            return null;
        }

        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            // 웨이브4 재검사(23) — 소진 비용이라 준비된 캐릭터만 고를 수 있다.
            var av = Wave4BUnion.AvengerCharacters(rt).Where(c => !c.Exhausted).ToList();
            var gu = Wave4BUnion.GuardianCharacters(rt).Where(c => !c.Exhausted).ToList();
            if (!av.Any(a => gu.Any(g => g != a))) { rt.Say("하나되어!: 준비된 [[어벤져]]·[[가디언]] 캐릭터가 모두 있어야 합니다."); return; }
            Card a = Wave4BUnion.Pick(rt, "하나되어! — [[어벤져]] 캐릭터", av.Where(x => gu.Any(g => g != x)).ToList());
            Card g = Wave4BUnion.Pick(rt, "하나되어! — [[가디언]] 캐릭터", gu.Where(c => c != a).ToList());
            if (a == null || g == null) return;
            int atk = Wave4BUnion.AtkOf(rt, a) + Wave4BUnion.AtkOf(rt, g);
            // 구간22 재검수 A3 — 대상을 먼저 고르고, 취소·후보 없음이면 두 캐릭터를
            //   소진하지 않는다. 웨이브4 재검사(23) — (attack) 이벤트라 경호 하수인이
            //   있으면 빌런을 고를 수 없다(경호 하수인 자체는 후보).
            Card t = rt.PickEnemy("하나되어! — 피해 " + atk, true, true, false);
            if (t == null) return;
            a.Exhausted = true;
            g.Exhausted = true;
            rt.Say($"하나되어!: 두 캐릭터를 소진해 {t.Name}에게 피해 {atk}점 (압살)");
            rt.Game.StrikeAndRetaliate(rt.Identity, t, atk, "하나되어!", true, true);
        }
    }

    /// <summary>23035 보조 무기 — 동료에게 장착(+1 공격·원거리).</summary>
    [CardHandler("23035", Trigger = CardTrigger.Activate)]
    public sealed class W4BSidearm : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card)
        {
        }
    }

    // ══════════════════════════════════════════════ 발키리(25)

    /// <summary>25013 토르 — 난입: 기본 공격으로 하수인을 공격할 때 [energy]를 소비해
    /// 그 플레이어와 교전 중인 하수인 각각에게 이 공격을 처리한다(PlayerActions.AllyAttack).
    /// 클릭 발동(행동)이 아니므로 여기서는 안내만 한다.</summary>
    [CardHandler("25013", Trigger = CardTrigger.Activate)]
    public sealed class W4BThor : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card)
        {
        }
    }

    /// <summary>25016 영웅의 전당 — 영광 카운터·일상 행동(3개 → 3장).</summary>
    [CardHandler("25016", Trigger = CardTrigger.Activate)]
    public sealed class W4BHallOfHeroes : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card)
        {
            if (rt.Game.IsTextBlanked(card)) { rt.Say(rt.Game.TextBlankBlock(card)); return; }   // 구간24 A5
            if (rt.Form != Form.AlterEgo) { rt.Say("영웅의 전당의 행동은 일상 형태에서만 사용할 수 있습니다."); return; }
            if (card.Exhausted) { rt.Say("영웅의 전당은 이미 소진되었습니다."); return; }
            if (card.Counters < 3) { rt.Say($"영웅의 전당: 영광 카운터가 {card.Counters}개입니다. (3개 필요)"); return; }
            card.Exhausted = true;
            card.Counters -= 3;
            rt.Say("영웅의 전당: 영광 카운터 3개를 제거하고 카드 3장을 뽑습니다.");
            rt.Draw(3);
        }
    }

    /// <summary>25017 격투 훈련 — 히어로 공격 +1(Players.HeroAtk).</summary>
    [CardHandler("25017", Trigger = CardTrigger.AllyEnter)]
    public sealed class W4BCombatTraining : IAllyEnterHandler
    {
        public void OnEnterPlay(CardRuntime rt, Card ally) { }
    }

    /// <summary>25018 쾌속 타격 — 적 하나에게 공격 값만큼 피해.</summary>
    [CardHandler("25018", Trigger = CardTrigger.Event)]
    public sealed class W4BQuickStrike : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            Card t = rt.PickEnemy("쾌속 타격 — 피해 " + rt.HeroAtk, true, true, false);
            if (t == null) return;
            rt.Game.StrikeAndRetaliate(rt.Identity, t, rt.HeroAtk, "쾌속 타격", true);
        }
    }

    /// <summary>25019 문제를 부숴라 — 히어로를 소진하고 공격 값만큼 위협 제거.</summary>
    [CardHandler("25019", Trigger = CardTrigger.Event)]
    public sealed class W4BBreakTheProblem : IEventCardHandler, IPlayBlockHandler
    {
        public string BlockReason(CardRuntime rt, Card card)
        {
            // 화살표 비용이 "히어로를 소진"이라 이미 소진된 히어로는 비용을 치를 수 없다.
            if (rt.Identity != null && rt.Identity.Exhausted)
                return "문제를 부숴라: 히어로가 이미 소진되어 소진 비용을 치를 수 없습니다.";
            return null;
        }

        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            int n = rt.HeroAtk;
            Card s = rt.PickSchemeForThreatRemoval(n);
            if (s == null) return;
            if (rt.Identity != null) rt.Identity.Exhausted = true;
            rt.Say($"문제를 부숴라: '{s.Name}'에서 위협 {n}을 제거합니다.");
            rt.RemoveThreat(s, n, "문제를 부숴라", true);
        }
    }

    /// <summary>25021 대담함 — 자원 소비 뒤 빌런 피해 1(Wave4BAfterResourceSpent).</summary>
    [CardHandler("25021", Trigger = CardTrigger.Resource)]
    public sealed class W4BBoldness : IResourceHandler
    {
        public bool AddResourceOption(CardRuntime rt, Card card, Card playing, List<ResourceOption> opts)
        {
            opts.Add(new ResourceOption
            {
                Id = "w4bboldness:" + card.Uid,
                Label = card.Name + " (만능 1)",
                Type = "wild",
                Value = 1,
                Card = card,
                Source = "hand"
            });
            return true;
        }
    }

    /// <summary>25023 비프로스트 — 행동: 소진 → 덱에서 [[아스가르드]] 동료를 찾아
    /// 비용을 지불해 플레이한다. 덱을 섞는다. (탐색은 덱 전체에서 고르며, 찾지 않은
    /// 카드는 버리지 않는다.)</summary>
    [CardHandler("25023", Trigger = CardTrigger.Activate)]
    public sealed class W4BBifrost : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card)
        {
            if (rt.Game.IsTextBlanked(card)) { rt.Say(rt.Game.TextBlankBlock(card)); return; }   // 구간24 A5
            if (card.Exhausted) { rt.Say("비프로스트는 이미 소진되었습니다."); return; }
            var candidates = rt.Deck.Where(c => c.Def != null && c.Def.Kind == CardType.Ally &&
                Game.TraitsContain(c.Def.Traits, "Asgard") &&
                !(c.Def.Unique && rt.Game.DuplicateUniqueInPlay(c))).ToList();
            if (candidates.Count == 0) { rt.Say("비프로스트: 덱에 플레이할 수 있는 [[아스가르드]] 동료가 없습니다."); return; }
            Card found = candidates.Count == 1 ? candidates[0]
                : rt.PickCharacter("비프로스트 — 플레이할 [[아스가르드]] 동료", candidates);
            if (found == null) return;
            int cost = rt.Game.ComputeCost(found.Def);
            if (cost > 0)
            {
                var req = new PaymentRequest { Title = "비프로스트", CardKo = found.Def.Ko, Message = $"비용 {cost}을(를) 지불하세요.", Card = found.Def, PlayingCard = found, Cost = cost };
                req.Options.AddRange(rt.Game.BuildPaymentOptions(found));
                PaymentResult pay = rt.Game.Ui.Pay(req);
                if (pay == null || pay.Cancelled || !Game.PaymentMeets(req, pay)) return;
                rt.Game.ApplyPayment(pay, cost);
            }
            card.Exhausted = true;
            rt.Deck.Remove(found);
            rt.Game.Shuffle(rt.Deck);
            rt.Game.ResetCard(found);
            found.Zone = Zone.Play;
            found.MaxHp = found.Def.Hp;
            found.Owner = rt.Active;
            rt.Play.Add(found);
            rt.Game.InitEntryCounters(found);
            rt.Say($"비프로스트: '{found.Name}'을(를) 플레이합니다. 덱을 섞습니다.");
            // 동료 한도는 진입 능력 전에 적용한다(RRG p.7). '플레이'라 AllyEnteringByPlay 를 세운다.
            rt.Game.EnforceAllyLimitAfterPlay(found);
            if (rt.Play.Contains(found))
            {
                // 구간22 재검수 E8 — 중첩 시 이전 값 복원, 플레이한 플레이어 기록.
                bool prevByPlay = rt.Game.AllyEnteringByPlay;
                PlayerState prevPlayedBy = rt.Game.AllyEnteringPlayedBy;
                rt.Game.AllyEnteringByPlay = true;
                rt.Game.AllyEnteringPlayedBy = rt.Active;
                try { rt.Game.OnAllyEnter(found); }
                finally { rt.Game.AllyEnteringByPlay = prevByPlay; rt.Game.AllyEnteringPlayedBy = prevPlayedBy; }
            }
            rt.Refresh();
        }
    }

    /// <summary>25024 신과 같은 체력 — 피해 2 치료 + 상태 카드 1장을 버릴 수 있다.</summary>
    [CardHandler("25024", Trigger = CardTrigger.Event)]
    public sealed class W4BGodlikeStamina : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            if (rt.Identity == null) return;
            rt.Say("신과 같은 체력: 아이덴티티의 피해 2점을 치료합니다.");
            rt.Heal(rt.Identity, 2);
            bool any = rt.Identity.Stunned || rt.Identity.Confused || rt.Identity.Tough;
            if (!any) return;
            var p = new ChoicePrompt { Title = "신과 같은 체력", Message = "상태 카드 1장을 버릴까요?", PreviewCode = "25024", CancelLabel = "넘어간다" };
            var kinds = new List<string>();
            if (rt.Identity.Stunned) { p.Add("기절"); kinds.Add("stun"); }
            if (rt.Identity.Confused) { p.Add("혼란"); kinds.Add("confuse"); }
            if (rt.Identity.Tough) { p.Add("강인함"); kinds.Add("tough"); }
            int i = rt.Choose(p);
            if (i < 0 || i >= kinds.Count) return;
            if (kinds[i] == "stun") { rt.Identity.Status &= ~Status.Stunned; rt.Say("기절을 제거합니다."); }
            else if (kinds[i] == "confuse") { rt.Identity.Status &= ~Status.Confused; rt.Say("혼란을 제거합니다."); }
            else { rt.Game.StripTough(rt.Identity); rt.Say("강인함을 제거합니다."); }
        }
    }

    /// <summary>25029 인챈트리스 — 공개 시 유혹(25032)을 찾아 아이덴티티에 장착.</summary>
    [CardHandler("25029", Trigger = CardTrigger.MinionEnter)]
    public sealed class W4BEnchantress : IMinionEnterHandler
    {
        public void OnMinionEnter(CardRuntime rt, Card minion)
        {
            if (!rt.IsRevealed) return;
            if (rt.Game.IsTextBlanked(minion)) return;
            // 조우 덱·버린 더미·따로 놓은 영역에서 찾는다(MtsTakeFromEncounter가 셋 다 본다).
            Card sed = rt.Game.MtsTakeFromEncounter("25032");
            if (sed == null) { rt.Say("인챈트리스: 유혹을 찾지 못했습니다."); rt.Game.Shuffle(rt.Game.EncounterDeck); return; }   // v3.15.18 — 25029 탐색(RRG p.39)
            rt.Say("인챈트리스: 유혹을 찾아 아이덴티티에게 장착합니다.");
            rt.Game.AttachEncounter(sed);
            rt.Game.Shuffle(rt.Game.EncounterDeck);
        }
    }

    /// <summary>25030 강력한 마법 — 아군 장착물 버리기 금지(Wave4BBlocksAttachmentDiscard).</summary>
    [CardHandler("25030", Trigger = CardTrigger.SideSchemeEnter)]
    public sealed class W4BMightyMagic : ISideSchemeEnterHandler
    {
        public void OnSideSchemeEnter(CardRuntime rt, Card scheme)
        {
            rt.Say("강력한 마법: 플레이어는 아군 캐릭터에 장착된 장착 카드를 버릴 수 없습니다.");
        }
    }

    /// <summary>25032 유혹 — 당신의 아이덴티티에게 장착한다(빌런 장착 기본 경로로 가면 안 된다).</summary>
    [CardHandler("25032", Trigger = CardTrigger.Attach)]
    public sealed class W4BSeducedAttach : IAttachHandler
    {
        public bool Attach(CardRuntime rt, Card attachment)
        {
            if (rt.Identity == null) return false;
            attachment.Zone = Zone.Play;
            attachment.Host = rt.Identity;
            rt.Identity.Attachments.Add(attachment);
            rt.Say("유혹: 당신의 아이덴티티에게 장착합니다. 기본 공격과 [[공격]] 이벤트를 사용할 수 없습니다.");
            rt.Refresh();
            return true;
        }
    }

    /// <summary>25033 문제 해결사 — 연합: 준비된 어벤져+가디언 캐릭터(서로 다른 캐릭터)를
    /// 소진 → 저지 값 합만큼 각 음모에서 위협 제거. 순찰 중이면 메인 음모에서는 제거할 수 없다.</summary>
    [CardHandler("25033", Trigger = CardTrigger.Event)]
    public sealed class W4BProblemSolver : IEventCardHandler, IPlayBlockHandler
    {
        public string BlockReason(CardRuntime rt, Card card)
        {
            var av = Wave4BUnion.AvengerCharacters(rt).Where(c => !c.Exhausted).ToList();
            var gu = Wave4BUnion.GuardianCharacters(rt).Where(c => !c.Exhausted).ToList();
            if (!av.Any(a => gu.Any(g => g != a)))
                return "문제 해결사: 소진할 수 있는 [[어벤져]]·[[가디언]] 캐릭터가 각각 있어야 합니다.";
            return null;
        }

        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            var av = Wave4BUnion.AvengerCharacters(rt).Where(c => !c.Exhausted).ToList();
            var gu = Wave4BUnion.GuardianCharacters(rt).Where(c => !c.Exhausted).ToList();
            if (!av.Any(a => gu.Any(g => g != a))) { rt.Say("문제 해결사: 소진할 [[어벤져]]·[[가디언]] 캐릭터가 모두 있어야 합니다."); return; }
            Card a = Wave4BUnion.Pick(rt, "문제 해결사 — [[어벤져]] 캐릭터", av.Where(x => gu.Any(g => g != x)).ToList());
            Card g = Wave4BUnion.Pick(rt, "문제 해결사 — [[가디언]] 캐릭터", gu.Where(c => c != a).ToList());
            if (a == null || g == null) return;
            int thw = Wave4BUnion.ThwOf(rt, a) + Wave4BUnion.ThwOf(rt, g);
            a.Exhausted = true;
            g.Exhausted = true;
            rt.Say($"문제 해결사: 두 캐릭터를 소진 → 음모 각각에서 위협 {thw} 제거");
            bool patrolBlocksMain = rt.Game.PatrolBlocksMainAgainstActive() &&
                !rt.Game.W6IgnoresPatrol && !rt.Game.Wave4IgnoresPatrol;
            var schemes = new List<Card>();
            if (rt.MainScheme != null) schemes.Add(rt.MainScheme);
            schemes.AddRange(rt.SideSchemes.ToList());
            foreach (Card s in schemes)
            {
                if (rt.GameEnded) return;
                if (s == rt.MainScheme && patrolBlocksMain)
                {
                    rt.Say("문제 해결사: 순찰 하수인과 교전 중이라 메인 음모에서는 위협을 제거할 수 없습니다.");
                    continue;
                }
                rt.RemoveThreat(s, thw, "문제 해결사", true);
            }
        }
    }

    /// <summary>25036 코스믹 동맹 — 연합: 어벤져+가디언 캐릭터 각각을 준비시킨다.
    /// 대상은 어느 플레이어의 캐릭터든 가능하다(준비 차단 효과는 TryReady 가 본다).</summary>
    [CardHandler("25036", Trigger = CardTrigger.Event)]
    public sealed class W4BCosmicAlliance : IEventCardHandler, IPlayBlockHandler
    {
        public string BlockReason(CardRuntime rt, Card card)
        {
            var av = Wave4BUnion.AvengerCharacters(rt);
            var gu = Wave4BUnion.GuardianCharacters(rt);
            // 구간22 P2 — 같은 연합 비용 구조라 서로 다른 2명이 필요하다(25033과 통일).
            if (!av.Any(a => gu.Any(g => g != a)))
                return "코스믹 동맹: [[어벤져]]·[[가디언]] 캐릭터가 모두 있어야 합니다.";
            return null;
        }

        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            var av = Wave4BUnion.AvengerCharacters(rt);
            var gu = Wave4BUnion.GuardianCharacters(rt);
            if (!av.Any(a => gu.Any(g => g != a))) { rt.Say("코스믹 동맹: [[어벤져]]·[[가디언]] 캐릭터가 모두 있어야 합니다."); return; }
            Card a = Wave4BUnion.Pick(rt, "코스믹 동맹 — [[어벤져]] 캐릭터", av.Where(x => gu.Any(g => g != x)).ToList());
            Card g = Wave4BUnion.Pick(rt, "코스믹 동맹 — [[가디언]] 캐릭터", gu.Where(c => c != a).ToList());
            if (a == null || g == null) return;
            foreach (Card c in new[] { a, g }.Distinct())
            {
                // 확인 필요 1 — 미스터 피어 비용은 준비시키는 플레이어(이 이벤트를 낸 쪽)가 낸다.
                rt.TryReady(c, "코스믹 동맹", rt.Active);
            }
            rt.Say($"코스믹 동맹: {a.Name} · {g.Name}을(를) 준비시킵니다.");
        }
    }

    // ══════════════════════════════════════════════ 비전(26)

    /// <summary>26010 통과하기 — 위기·순찰을 무시하고 위협 3 제거.</summary>
    [CardHandler("26010", Trigger = CardTrigger.Event)]
    public sealed class W4BPassThrough : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            if (!rt.Game.VisionIntangible) { rt.Say("통과하기: 비전이 밀도 형태 '비실체'일 때만 플레이할 수 있습니다."); return; }
            bool prevCrisis = rt.Game.MtsIgnoreCrisis;
            bool prevPatrol = rt.Game.W73IgnorePatrolThisThwart;
            rt.Game.MtsIgnoreCrisis = true;   // 음모 선택 창에서도 위기 아이콘을 무시한다
            rt.Game.W73IgnorePatrolThisThwart = true;   // 구간5B — 순찰도 후보 단계부터 무시
            Card s;
            try { s = rt.PickSchemeForThreatRemoval(3, true); }
            finally { rt.Game.MtsIgnoreCrisis = prevCrisis; rt.Game.W73IgnorePatrolThisThwart = prevPatrol; }
            if (s == null) return;
            rt.Say($"통과하기: '{s.Name}'에서 위협 3을 제거합니다. (위기 아이콘·순찰 무시)");
            rt.Game.Wave4BRemoveThreatIgnoringCrisis(s, 3, "통과하기");
        }
    }

    /// <summary>26015 빅터 맨차 — 각 공격에서 받는 피해 -1(Wave4ModifyAttackDamage).</summary>
    [CardHandler("26015", Trigger = CardTrigger.AllyEnter)]
    public sealed class W4BVictorMancha : IAllyEnterHandler
    {
        public void OnEnterPlay(CardRuntime rt, Card ally)
        {
            rt.Say("빅터 맨차: 각 공격에서 받는 피해가 1 줄어듭니다.");
        }
    }

    /// <summary>26017 불굴의 정신 — 방어한 뒤 버리고 히어로를 준비(방어 반응 창).</summary>
    [CardHandler("26017", Trigger = CardTrigger.Activate)]
    public sealed class W4BIndomitable : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card)
        {
        }
    }

    /// <summary>26018 반항 — 부스트 카드가 앞면이 되려 할 때 대신 버린다(DrawBoostCards 난입).</summary>
    [CardHandler("26018", Trigger = CardTrigger.Event)]
    public sealed class W4BDefiance : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            rt.Say("반항: 공격받을 때 부스트 카드가 공개되려 하면 대신 버리는 난입 카드입니다.");
        }
    }

    /// <summary>26021 보존 — 자원 소비 뒤 히어로 피해 1 치료(Wave4BAfterResourceSpent).</summary>
    [CardHandler("26021", Trigger = CardTrigger.Resource)]
    public sealed class W4BPreservation : IResourceHandler
    {
        public bool AddResourceOption(CardRuntime rt, Card card, Card playing, List<ResourceOption> opts)
        {
            opts.Add(new ResourceOption
            {
                Id = "w4bpreservation:" + card.Uid,
                Label = card.Name + " (만능 1)",   // 웨이브4 재검사 — 결의의 인쇄 자원은 [wild]다
                Type = "wild",
                Value = 1,
                Card = card,
                Source = "hand"
            });
            return true;
        }
    }

    /// <summary>26023 어벤져스 맨션 — 행동: 소진 → 플레이어 한 명이 카드 1장.</summary>
    [CardHandler("26023", Trigger = CardTrigger.Activate)]
    public sealed class W4BAvengersMansion : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card)
        {
            if (rt.Game.IsTextBlanked(card)) { rt.Say(rt.Game.TextBlankBlock(card)); return; }   // 구간24 A5
            if (card.Exhausted) { rt.Say("어벤져스 맨션은 이미 소진되었습니다."); return; }
            card.Exhausted = true;
            PlayerState p = rt.Game.PlayerCount > 1
                ? rt.Game.ChooseOnePlayer("어벤져스 맨션", "카드 1장을 뽑을 플레이어를 고르세요.")
                : rt.Active;
            if (p == null) p = rt.Active;
            using (rt.Game.As(p)) rt.Game.DrawToHand(1);
            rt.Say($"어벤져스 맨션: {p.Label}이(가) 카드 1장을 뽑습니다.");
            rt.Refresh();
        }
    }

    /// <summary>26028 오염된 프로그램 — 일상 행동: 아이덴티티를 소진해 게임에서 제거한다.</summary>
    [CardHandler("26028", Trigger = CardTrigger.Activate)]
    public sealed class W4BContaminatedProgram : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card)
        {
            if (rt.Form != Form.AlterEgo) { rt.Say("오염된 프로그램의 행동은 일상 형태에서만 사용할 수 있습니다."); return; }
            if (rt.Identity == null || rt.Identity.Exhausted) { rt.Say("오염된 프로그램: 일상이 이미 소진되었습니다."); return; }
            rt.Identity.Exhausted = true;
            rt.Identity.Attachments.Remove(card);
            card.Host = null;
            rt.Game.ResetCard(card);
            card.Zone = Zone.Removed;
            rt.Say("오염된 프로그램: 아이덴티티를 소진해 이 카드를 게임에서 제거합니다.");
            rt.Refresh();
        }
    }

    /// <summary>26030 풀려난 울트론 — 드론을 찾아 놓고 각 플레이어의 덱 맨 위를 뒷면 드론으로.</summary>
    [CardHandler("26030", Trigger = CardTrigger.SideSchemeEnter)]
    public sealed class W4BUltronUnleashed : ISideSchemeEnterHandler
    {
        public void OnSideSchemeEnter(CardRuntime rt, Card scheme)
        {
            if (!rt.IsRevealed) return;
            Card droneEnv = rt.Game.MtsTakeFromEncounter("26031");
            if (droneEnv == null) droneEnv = rt.Game.SetAside.FirstOrDefault(c => c.Def != null && c.Def.Code == "26031");
            if (droneEnv != null)
            {
                rt.Game.SetAside.Remove(droneEnv);
                rt.Say("풀려난 울트론: 울트론 드론을 찾아 플레이 영역에 놓습니다.");
                rt.Game.PutEnvironment(droneEnv);
            }
            rt.Game.Shuffle(rt.Game.EncounterDeck);
            foreach (PlayerState p in rt.Game.PlayersInPlayerOrder())
            {
                if (rt.GameEnded || p.Defeated) continue;
                using (rt.Game.As(p))
                {
                    rt.Say($"{p.Label}: 덱 맨 위 카드를 뒷면 [[드론]] 하수인으로 놓습니다.");
                    rt.Game.PutDroneIntoPlay("풀려난 울트론");
                }
            }
        }
    }

    /// <summary>26032 가차 없는 안드로이드 — 드론 2장 또는 손 2장 버리기.</summary>
    [CardHandler("26032", Trigger = CardTrigger.Treachery)]
    public sealed class W4BRuthlessAndroid : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery)
        {
            // 구간24 E3 — 코어 재판 01140(울트론 드론)도 같은 이름이라 함께 센다.
            bool drones = rt.Game.AllPlay.Any(c => c.Def != null && (c.Def.Code == "26031" || c.Def.Code == "01140"));   // 웨이브4 재검사(26) — 울트론 드론 환경이 있을 때만(드론 하수인만으로는 아님), 다른 플레이어 영역 포함
            if (drones)
            {
                rt.Say("가차 없는 안드로이드: 덱 맨 위 2장을 뒷면 [[드론]] 하수인으로 놓습니다.");
                rt.Game.PutDroneIntoPlay("가차 없는 안드로이드");
                if (!rt.GameEnded) rt.Game.PutDroneIntoPlay("가차 없는 안드로이드");
                return;
            }
            rt.Say("가차 없는 안드로이드: 드론이 없어 손에서 카드 2장을 무작위로 버립니다.");
            for (int i = 0; i < 2 && rt.Hand.Count > 0; i++)
            {
                Card lost = rt.Hand[rt.Game.Rng.Next(rt.Hand.Count)];
                rt.Say($"  {lost.Name}을(를) 버립니다.");
                rt.Game.DiscardFromHand(lost, "가차 없는 안드로이드");
            }
        }
    }

    /// <summary>26035 힘을 합쳐 — 연합: 어벤져 동료와 가디언 동료를 함께 낸다(손에서).</summary>
    [CardHandler("26035", Trigger = CardTrigger.Event)]
    public sealed class W4BJoinForces : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            // 웨이브4 재검사(26) — 연합: 전 플레이어 손패에서 합계로 어벤져 1명·가디언 1명을 놓고,
            //   각 동료는 손패 소유자가 조종하며 동료 한도도 그 플레이어 기준으로 적용한다.
            int played = 0;
            foreach (string trait in new[] { "Avenger", "Guardian" })
            {
                var options = new List<KeyValuePair<PlayerState, Card>>();
                foreach (PlayerState p in rt.Game.PlayersInPlayerOrder())
                {
                    if (p.Defeated) continue;
                    foreach (Card c in p.Hand)
                        if (c.Def != null && c.Def.Kind == CardType.Ally && Game.TraitsContain(c.Def.Traits, trait))
                            options.Add(new KeyValuePair<PlayerState, Card>(p, c));
                }
                if (options.Count == 0) { rt.Say($"힘을 합쳐: 손에 [[{trait}]] 동료가 없습니다."); continue; }
                Card pick;
                if (options.Count == 1) pick = options[0].Value;
                else
                {
                    var prompt = new ChoicePrompt { Title = "힘을 합쳐 — 낼 동료", PreviewCode = "26035", CancelLabel = "내지 않는다" };
                    foreach (var kv in options) prompt.Add($"{kv.Value.Name} — {kv.Key.Label}", kv.Value);
                    int i = rt.Choose(prompt);
                    if (i < 0 || i >= prompt.Options.Count) continue;
                    pick = (Card)prompt.Options[i].Tag;
                }
                PlayerState owner = options.First(kv => kv.Value == pick).Key;
                owner.Hand.Remove(pick);
                rt.Game.ResetCard(pick);
                pick.Zone = Zone.Play;
                pick.MaxHp = pick.Def.Hp;
                pick.Owner = owner;
                owner.Play.Add(pick);
                played++;
                rt.Say($"힘을 합쳐: {pick.Name}을(를) {owner.Label}의 플레이 영역에 놓습니다.");
                using (rt.Game.As(owner))
                {
                    rt.Game.EnforceAllyLimitAfterPlay(pick);
                    if (owner.Play.Contains(pick)) rt.Game.OnAllyEnter(pick);
                }
                if (rt.GameEnded) return;
            }
            if (played == 0) rt.Say("힘을 합쳐: 낼 동료가 없었습니다.");
        }
    }

    /// <summary>26036 명상 — 일상을 소진하고 손의 카드 1장을 비용 -3으로 낸다.</summary>
    [CardHandler("26036", Trigger = CardTrigger.Event)]
    public sealed class W4BMeditation : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            if (rt.Form != Form.AlterEgo) { rt.Say("명상: 일상 형태에서만 사용할 수 있습니다."); return; }
            if (rt.Identity == null || rt.Identity.Exhausted) { rt.Say("명상: 일상이 이미 소진되었습니다."); return; }
            var cands = rt.Hand.Where(c => c != card && c.Def != null && c.Def.Kind != CardType.Resource).ToList();
            if (cands.Count == 0) { rt.Say("명상: 낼 카드가 손에 없습니다."); return; }
            Card pick = cands.Count == 1 ? cands[0] : rt.PickCharacter("명상 — 비용 -3으로 낼 카드", cands);
            if (pick == null) return;
            rt.Identity.Exhausted = true;
            rt.Game.Wave4BNextCardDiscount = 3;
            rt.Say($"명상: 일상을 소진합니다. '{pick.Name}'의 비용을 3 줄여 냅니다.");
            rt.Game.PlayCard(pick);
            rt.Game.Wave4BNextCardDiscount = 0;   // 할인은 그 한 장에만
        }
    }

    // ══════════════════════════════════════════════ 공용 도우미

    /// <summary>23020 호출 · 26035 같은 '다른 카드의 판' 재사용용(21056 과 같은 문장).</summary>
    internal static class Wave4BMakeTheCall
    {
        public static void Resolve(CardRuntime rt, string code, string name)
        {
            var options = new List<KeyValuePair<PlayerState, Card>>();
            foreach (PlayerState p in rt.Game.PlayersInPlayerOrder())
            {
                if (p.Defeated) continue;
                foreach (Card c in p.Discard)
                    // 웨이브4 재검사(23) — 이미 플레이 영역에 있는 고유 동료와 같은 카드는 놓을 수 없다.
                    if (c.Def != null && c.Def.Kind == CardType.Ally && !rt.Game.DuplicateUniqueInPlay(c))
                        options.Add(new KeyValuePair<PlayerState, Card>(p, c));
            }
            if (options.Count == 0) { rt.Say(name + ": 버린 더미에 동료가 없습니다."); return; }
            var prompt = new ChoicePrompt { Title = name + " — 동료", PreviewCode = code, CancelLabel = "취소" };
            foreach (var kv in options)
                prompt.Add($"{kv.Value.Name} (비용 {Math.Max(0, kv.Value.Def.Cost)}) — {kv.Key.Label}", kv.Value);
            int i = rt.Choose(prompt);
            if (i < 0 || i >= prompt.Options.Count) return;
            Card ally = (Card)prompt.Options[i].Tag;
            PlayerState owner = options.First(kv => kv.Value == ally).Key;
            int cost = Math.Max(0, ally.Def.Cost);
            if (cost > 0)
            {
                var req = new PaymentRequest
                {
                    Title = name,
                    CardKo = ally.Def.Ko,
                    Message = $"기본 비용 {cost}을(를) 지불하세요.",
                    Card = ally.Def,
                    Cost = cost
                };
                req.Options.AddRange(rt.Game.BuildPaymentOptions(null));
                PaymentResult p2 = rt.Game.Ui.Pay(req);
                if (p2 == null || p2.Cancelled || !Game.PaymentMeets(req, p2)) return;
                rt.Game.ApplyPayment(p2, cost);
            }
            owner.Discard.Remove(ally);
            rt.Game.ResetCard(ally);
            ally.Zone = Zone.Play;
            ally.MaxHp = ally.Def.Hp;
            ally.Owner = rt.Active;
            rt.Play.Add(ally);
            rt.Say($"{name}: {ally.Name}을(를) 플레이 영역에 놓습니다.");
            // v3.15.17 — 동료 한도(RRG p.7): 진입 능력 전에 한도 초과 동료를 먼저 버린다
            //   (PlayCardCore 동료 분기·메이크 더 콜과 같은 순서. 새로 낸 동료가 버려지면 진입 능력은 해결하지 않는다).
            rt.Game.EnforceAllyLimitAfterPlay(ally);
            if (rt.Play.Contains(ally)) rt.Game.OnAllyEnter(ally);
            rt.Refresh();
        }
    }

    /// <summary>연합(Alliance): [[어벤져]]·[[가디언]] 캐릭터를 하나씩 고르는 공용 처리.
    /// 본문에 "you control" 제한이 없어 다른 플레이어의 히어로·동료도 대상이다.</summary>
    internal static class Wave4BUnion
    {
        public static List<Card> AvengerCharacters(CardRuntime rt) => Characters(rt, "Avenger");
        public static List<Card> GuardianCharacters(CardRuntime rt) => Characters(rt, "Guardian");

        private static List<Card> Characters(CardRuntime rt, string trait)
        {
            var list = new List<Card>();
            foreach (PlayerState p in rt.Game.PlayersInPlayerOrder())
            {
                if (p.Defeated) continue;
                if (p.Identity != null && p.Form == Form.Hero && rt.HasTrait(p.Identity, trait)) list.Add(p.Identity);
                list.AddRange(p.Play.Where(c => c.Def != null && c.Def.Kind == CardType.Ally && rt.HasTrait(c, trait)));
            }
            return list;
        }

        public static Card Pick(CardRuntime rt, string title, List<Card> list)
        {
            if (list.Count == 0) return null;
            return list.Count == 1 ? list[0] : (rt.PickCharacter(title, list, true) ?? list[0]);
        }

        public static int AtkOf(CardRuntime rt, Card c)
        {
            PlayerState owner = rt.Game.ControllerOf(c);
            using (rt.Game.As(owner))
                return c == rt.Identity ? rt.HeroAtk : rt.Game.AllyAtk(c);
        }

        public static int ThwOf(CardRuntime rt, Card c)
        {
            PlayerState owner = rt.Game.ControllerOf(c);
            using (rt.Game.As(owner))
                return c == rt.Identity ? rt.HeroThw : rt.Game.AllyThw(c);
        }
    }
}
