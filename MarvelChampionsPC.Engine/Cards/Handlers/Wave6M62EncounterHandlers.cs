using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine.Cards;

namespace MarvelChampionsPC.Engine.Cards.Handlers
{
    // ══════════════════════════════════════════════════════════════════════
    // v3.10 (Wave 6-2) — 뮤턴트 제네시스 조우 카드
    //   세이버투스 · 프로젝트 와이드어웨이크 · 마스터 몰드 · 맨션 어택 · 매그니토
    //   + 모듈러(형제단·미스티크·무관용 작전·센티넬즈·아콜라이츠) + 미래의 과거 + 캠페인
    //   카드 밖 규칙은 Wave6Scenarios.cs / Wave6Responses.cs.
    // ══════════════════════════════════════════════════════════════════════

    // ─────────────────────────────────────────────── 세이버투스

    [CardHandler("32065a", Trigger = CardTrigger.SideSchemeDefeat)]
    public sealed class FindTheSenatorHandler : ISideSchemeDefeatHandler
    {
        public void OnSideSchemeDefeated(CardRuntime rt, Card scheme)
        {
            rt.Game.W6FindTheSenatorDefeated(scheme);
        }
    }

    [CardHandler("32069", Trigger = CardTrigger.Treachery)]
    public sealed class SabretoothStrikesHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery)
        {
            Game g = rt.Game;
            Card kelly = g.W6RobertKelly;
            if (kelly == null || !g.AllPlay.Contains(kelly)) { rt.Say("세이버투스의 일격: 로버트 켈리가 플레이에 없습니다."); return; }
            if (rt.Form == Form.Hero && rt.Identity != null && !rt.Identity.Exhausted)
            {
                var p = new ChoicePrompt
                {
                    Title = treachery.Name,
                    Message = "로버트 켈리에게 피해 1점을 줍니다. 히어로를 소진해 막을까요?",
                    PreviewCode = "32069", CancelLabel = "막지 않는다"
                };
                p.Add("히어로를 소진해 막는다");
                if (rt.Choose(p) == 0)
                {
                    rt.Identity.Exhausted = true;
                    rt.Say("세이버투스의 일격: 히어로를 소진해 피해를 막습니다.");
                    return;
                }
            }
            rt.Say("세이버투스의 일격: 로버트 켈리에게 피해 1점.");
            g.DealDamage(kelly, 1, false, treachery.Name);
            g.W6CheckKelly();
        }
    }

    [CardHandler("32069", Trigger = CardTrigger.Boost)]
    public sealed class SabretoothStrikesBoost : IBoostHandler
    {
        public void ResolveBoost(CardRuntime rt, Card boost, bool attackDealtDamage)
        {
            Game g = rt.Game;
            // 웨이브6 검수 B — 이번 활성화에 동료가 격파됐는지는 장부 플래그로 본다.
            if (g.MtsAllyDefeatedThisActivation)
            {
                rt.Say("세이버투스의 일격(부스트): 이 공격으로 동료가 격파되어 메인 음모에 위협 2.");
                g.PlaceThreat(g.MainScheme, 2, boost.Name + " (부스트)");
            }
        }
    }

    [CardHandler("32070", Trigger = CardTrigger.Treachery)]
    public sealed class UnrelentingSavageHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery)
        {
            Game g = rt.Game;
            bool noDamage = g.Villain != null && g.Villain.Damage == 0;
            if (rt.Form == Form.Hero)
            {
                rt.Say("가차없는 야수: 세이버투스가 공격합니다." + (noDamage ? " (누적 피해 없음 → 공격 +1)" : ""));
                g.VillainAttacks(treachery.Name, false, noDamage ? 1 : 0);
                // 웨이브6 검수 B — 카드 효과 공격도 활성화라 세이버투스 강제 반응(버리고 회복)이 발동한다.
                if (g.LastVillainAttackMade && g.Villain != null) g.W6SabretoothAfterActivation(g.Villain);
            }
            else
            {
                rt.Say("가차없는 야수: 세이버투스가 암약합니다." + (noDamage ? " (누적 피해 없음 → 암약 +1)" : ""));
                g.W6VillainSchemesByEffect(treachery.Name, noDamage ? 1 : 0);
            }
        }
    }

    [CardHandler("32071", Trigger = CardTrigger.SideSchemeDefeat)]
    public sealed class MedicalEmergencyHandler : ISideSchemeDefeatHandler
    {
        public void OnSideSchemeDefeated(CardRuntime rt, Card scheme)
        {
            Card kelly = rt.Game.W6RobertKelly;
            if (kelly == null) return;
            rt.Say("의료 응급 상황: 로버트 켈리의 피해를 2 회복합니다.");   // 구간31 A6
            rt.Game.HealByEncounterEffect(kelly, 2);   // 구간30 E3 — 조우 효과라 치유 금지 예외
        }
    }

    [CardHandler("32072", Trigger = CardTrigger.SideSchemeDefeat)]
    public sealed class FeralRageHandler : ISideSchemeDefeatHandler
    {
        public void OnSideSchemeDefeated(CardRuntime rt, Card scheme)
        {
            rt.Say("야성의 분노: 세이버투스가 이 음모를 격파한 플레이어를 공격합니다.");
            rt.Game.VillainAttacks(scheme.Name);
            if (rt.Game.LastVillainAttackMade && rt.Game.Villain != null)
                rt.Game.W6SabretoothAfterActivation(rt.Game.Villain);
        }
    }

    [CardHandler("32078", Trigger = CardTrigger.Treachery)]
    public sealed class MutantTerroristsHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery)
        {
            Game g = rt.Game;
            Card brotherhood = g.TakeFromEncounter("32079");
            g.Shuffle(g.EncounterDeck);   // v3.15.18 — 32078 탐색(RRG p.39): 못 찾으면 그 뒤 버리기 전에 섞는다
            if (brotherhood != null)
            {
                rt.Say("뮤턴트 테러리스트: '형제단' 부가 음모를 찾아 공개합니다.");
                g.PutSideScheme(brotherhood, treachery.Name);
                return;
            }
            Card m = g.W6DiscardUntilTrait("Brotherhood of Mutants", rt.Active, treachery.Name);
            // 웨이브6 검수 B — 원문은 그 하수인을 "공개"한다(놓기가 아님).
            if (m != null) g.RevealDealtEncounterCard(m, treachery.Name, rt.Active);
        }
    }

    [CardHandler("32077", Trigger = CardTrigger.Attach)]
    public sealed class HomoSuperiorAttach : IAttachHandler
    {
        public bool Attach(CardRuntime rt, Card attachment)
        {
            Game g = rt.Game;
            var minions = g.Minions.ToList();
            if (minions.Count == 0)
            {
                rt.Say("우월한 유전자: 붙일 하수인이 없어 쇄도를 얻습니다.");
                g.Surge(attachment.Name);
                return true;
            }
            // 웨이브6 검수 B — 실제로 하수인을 골라 붙인다(전에는 Host가 없어 떠 있었다).
            Card target = minions.Count == 1 ? minions[0] : rt.PickCharacter(attachment.Name, minions, true);
            if (target == null) target = minions[0];
            attachment.Zone = Zone.Play;
            attachment.Host = target;
            target.Attachments.Add(attachment);
            target.MaxHp += 5;
            g.AddStatus(target, Status.Tough, "강인함");
            rt.Say($"우월한 유전자: {target.Name}에게 장착합니다. (최대 체력 +5 · 강인함)");
            return true;
        }
    }

    // ─────────────────────────────────────────────── 미스티크

    [CardHandler("32080", Trigger = CardTrigger.MinionEnter)]
    public sealed class MystiqueEnterHandler : IMinionEnterHandler
    {
        public void OnMinionEnter(CardRuntime rt, Card minion)
        {
            rt.Say("미스티크: 플레이어들은 빌런을 공격할 수 없습니다. (미스티크가 플레이에 있는 동안)");
        }
    }

    [CardHandler("32081", Trigger = CardTrigger.SideSchemeDefeat)]
    public sealed class MetamorphicMayhemHandler : ISideSchemeDefeatHandler
    {
        public void OnSideSchemeDefeated(CardRuntime rt, Card scheme)
        {
            Game g = rt.Game;
            var shifters = g.EncounterDiscard.Where(c => c.Def != null && c.Def.Traits != null &&
                                                         c.Def.Traits.IndexOf("Shapeshifter", StringComparison.OrdinalIgnoreCase) >= 0).ToList();
            foreach (Card c in shifters)
            {
                g.EncounterDiscard.Remove(c);
                c.Zone = Zone.Deck;
                g.Deck.Add(c);
            }
            g.Shuffle(g.Deck);
            rt.Say($"변신의 혼란: [[변신술사]] 카드 {shifters.Count}장을 덱에 섞어 넣습니다.");
        }
    }

    [CardHandler("32082", Trigger = CardTrigger.Treachery)]
    public sealed class InfiltrationHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery)
        {
            Game g = rt.Game;
            rt.Say("잠입: 이 카드를 당신의 덱에 섞어 넣고 쇄도를 얻습니다.");
            g.EncounterDiscard.Remove(treachery);
            treachery.Zone = Zone.Deck;
            g.Deck.Add(treachery);
            g.Shuffle(g.Deck);
            g.Surge(treachery.Name);
        }
    }

    [CardHandler("32083", Trigger = CardTrigger.Treachery)]
    public sealed class ShapeshifterSurpriseHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery)
        {
            Game g = rt.Game;
            rt.Say("변신자의 기습: 이 카드를 당신의 덱에 섞어 넣고 쇄도를 얻습니다.");
            g.EncounterDiscard.Remove(treachery);
            treachery.Zone = Zone.Deck;
            g.Deck.Add(treachery);
            g.Shuffle(g.Deck);
            g.Surge(treachery.Name);
        }
    }

    // ─────────────────────────────────────────────── 프로젝트 와이드어웨이크

    [CardHandler("32084", Trigger = CardTrigger.VillainReveal)]
    [CardHandler("32085", Trigger = CardTrigger.VillainReveal)]
    [CardHandler("32086", Trigger = CardTrigger.VillainReveal)]
    public sealed class SentinelRevealHandler : IVillainRevealHandler
    {
        public void OnVillainRevealed(CardRuntime rt, Card villain, List<string> extras)
        {
            Game g = rt.Game;
            // 웨이브6 검수 B — 전문가 2인 셋업에서 플레이어마다 불려도 한 번만 해결한다.
            if (villain != null && g.W6SentinelRevealDoneUid == villain.Uid) return;
            if (villain != null) g.W6SentinelRevealDoneUid = villain.Uid;
            PlayerState fp = g.W6FirstPlayer;
            rt.Say("센티넬 공개: 선 플레이어가 '납치 프로토콜'을 찾아 공개합니다.");
            using (g.As(fp))
            {
                if (!g.W6RevealFromEncounter("32100", "센티넬")) rt.Say("납치 프로토콜이 조우 덱에 없습니다.");
            }
            if (villain.Def.Code != "32084")
            {
                foreach (PlayerState p in g.PlayersInPlayerOrder())
                {
                    if (p.Defeated || p == fp) continue;
                    // 웨이브6 검수 B — 다른 플레이어들에게 뒷면 조우 카드 1장씩(즉시 공개 아님).
                    g.Wave3GiveFacedownEncounter(p, "센티넬 공개");
                    if (g.GameEnded) return;
                }
            }
        }
    }

    [CardHandler("32088a", Trigger = CardTrigger.SideSchemeDefeat)]
    public sealed class MutantsAtTheMallHandler : ISideSchemeDefeatHandler
    {
        public void OnSideSchemeDefeated(CardRuntime rt, Card scheme)
        {
            rt.Game.W6MutantsAtTheMallDefeated(scheme);
        }
    }

    [CardHandler("32088b", Trigger = CardTrigger.Activate)]
    public sealed class JubileeHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card)
        {
            Game g = rt.Game;
            if (card.Exhausted) { rt.Say("쥬빌리는 이미 소진되었습니다."); return; }
            Card target = rt.PickEnemy(card.Name, true, true, false);
            if (target == null) return;
            if (!g.W6PayMix(1, "e", card.Name)) return;   // 웨이브6 검수 B — [energy] 자원 1개
            card.Exhausted = true;
            rt.Say($"쥬빌리: {target.Name}에게 피해 2점.");
            g.DealDamage(target, 2, false, card.Name);
        }
    }

    [CardHandler("32097", Trigger = CardTrigger.Treachery)]
    public sealed class SelfRepairHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery)
        {
            Game g = rt.Game;
            if (g.Villain == null) return;
            g.Villain.Status = Status.None;
            // 구간31 E2 — 침착 빌런의 1장짜리 대기 상태 카드는 플래그가 없어 Status 세터가 지우지 못한다.
            g.Villain.StunCards = 0;
            g.Villain.ConfuseCards = 0;
            g.Villain.ToughCards = 0;
            rt.Say("자가 수리: 빌런의 상태 카드를 모두 버리고 강인함 상태 카드를 줍니다. 피해 5 회복.");
            g.AddStatus(g.Villain, Status.Tough, "강인함");
            g.Heal(g.Villain, 5);
        }
    }

    [CardHandler("32097", Trigger = CardTrigger.Boost)]
    public sealed class SelfRepairBoost : IBoostHandler
    {
        public void ResolveBoost(CardRuntime rt, Card boost, bool attackDealtDamage)
        {
            if (rt.Game.Villain != null) rt.Game.AddStatus(rt.Game.Villain, Status.Tough, "강인함");
        }
    }

    [CardHandler("32098", Trigger = CardTrigger.Treachery)]
    public sealed class MutantDetectedHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery)
        {
            Game g = rt.Game;
            bool canPlace = g.W6OperationZeroTolerance != null && g.SideSchemes.Contains(g.W6OperationZeroTolerance);
            var p = new ChoicePrompt
            {
                Title = treachery.Name,
                Message = "하나를 고릅니다.",
                PreviewCode = "32098", Cancelable = false
            };
            // 웨이브6 검수 B — 무관용 작전이 없으면 첫 번째 선택지를 고를 수 없다.
            if (canPlace) p.Add("덱 맨 위 카드를 '무관용 작전' 아래에 뒷면으로 놓는다");
            p.Add("빌런과 교전 중인 하수인이 나를 공격한다");
            int choice = rt.Choose(p);
            if (canPlace && choice == 0)
            {
                if (rt.Deck.Count == 0) g.RefillPlayerDeckIfEmpty();
                if (rt.Deck.Count > 0)
                {
                    Card top = rt.Deck[0];
                    rt.Deck.RemoveAt(0);
                    top.FaceDown = true;
                    top.Zone = Zone.SetAside;
                    g.W6OperationZeroTolerance.Counters += 1;
                    rt.Say($"뮤턴트 감지: 덱 맨 위 카드를 '무관용 작전' 아래에 놓습니다. ({g.W6OperationZeroTolerance.Counters}/{rt.PlayerCount + 3})");
                    g.W6CheckOperationZeroTolerance();
                }
                return;
            }
            rt.Say("뮤턴트 감지: 빌런과 교전 중인 하수인이 공격합니다. (일상 형태여도)");
            if (g.Villain != null) g.VillainAttacks(treachery.Name);
            if (g.GameEnded) return;
            foreach (Card m in g.Minions.Where(x => x.EngagedWith == rt.Active).ToList())
            {
                if (g.GameEnded) return;
                // 웨이브6 검수 B — 소진 여부·일상 형태와 무관하게 공격한다.
                g.MinionAttack(m, false, false, 0, true);
            }
        }
    }

    /// <summary>32099 동료들에게 경고하다 — 의무. 원문에 두 선택지가 없고 플레이 영역에 남는다
    /// (일상 행동: 아이덴티티 소진 → 이 카드를 버린다).</summary>
    [CardHandler("32099", Trigger = CardTrigger.Obligation)]
    public sealed class WarnTheOthersHandler : IObligationHandler
    {
        public void ResolveSecondOption(CardRuntime rt, Card obligation)
        {
            if (!rt.Game.Play.Contains(obligation))
            {
                obligation.Zone = Zone.Play;
                rt.Game.Play.Add(obligation);
            }
            rt.Say("동료들에게 경고하다: 플레이 영역에 놓입니다. (일상 행동으로 아이덴티티를 소진해 이 카드를 버립니다)");
        }
    }

    /// <summary>32099 동료들에게 경고하다 — 일상 행동: 아이덴티티 소진 → 이 카드를 버린다.</summary>
    [CardHandler("32099", Trigger = CardTrigger.Activate)]
    public sealed class WarnTheOthersActivateHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card)
        {
            Game g = rt.Game;
            if (rt.Form != Form.AlterEgo)
            {
                rt.Say("동료들에게 경고하다: 일상 행동입니다. 일상 형태에서만 쓸 수 있습니다.");
                g.Ui.Sound(SoundKind.Deny);
                return;
            }
            if (rt.Identity == null || rt.Identity.Exhausted)
            {
                rt.Say("동료들에게 경고하다: 아이덴티티가 이미 소진되었습니다.");
                g.Ui.Sound(SoundKind.Deny);
                return;
            }
            var p = new ChoicePrompt
            {
                Title = card.Name,
                Message = "아이덴티티를 소진해 이 카드를 버릴까요?",
                PreviewCode = "32099",
                CancelLabel = "그만둔다"
            };
            p.Add("소진하고 버린다");
            if (rt.Choose(p) != 0) return;
            rt.Identity.Exhausted = true;
            foreach (PlayerState pl in g.Players) pl.Play.Remove(card);
            card.Zone = Zone.EncounterDiscard;
            if (!g.EncounterDiscard.Contains(card)) g.EncounterDiscard.Add(card);
            rt.Say("동료들에게 경고하다: 아이덴티티를 소진하고 이 카드를 버립니다.");
            g.Ui.Refresh();
        }
    }

    [CardHandler("32100", Trigger = CardTrigger.SideSchemeDefeat)]
    public sealed class AbductionProtocolsHandler : ISideSchemeDefeatHandler
    {
        public void OnSideSchemeDefeated(CardRuntime rt, Card scheme)
        {
            Game g = rt.Game;
            Card captive = g.W6TakeCaptive();
            if (captive == null) { rt.Say("납치 프로토콜: 따로 놓인 포로 동료가 없습니다."); return; }
            PlayerState p = g.PlayerOf(rt.Identity) ?? rt.Active;
            g.W6PutAllyUnder(captive, p);
            rt.Say($"납치 프로토콜: {Josa.Iga(p.Label)} {Josa.QEul(captive.Name)} 구출했습니다.");
        }
    }

    [CardHandler("32101", Trigger = CardTrigger.MinionEnter)]
    public sealed class SentinelMarkIIHandler : IMinionEnterHandler
    {
        public void OnMinionEnter(CardRuntime rt, Card minion)
        {
            if (!rt.IsRevealed) return;   // v3.15.8 — When Revealed 전용: 찾아서 놓기(put into play)에는 발동하지 않는다
            Game g = rt.Game;
            if (g.W6OperationZeroTolerance != null && g.SideSchemes.Contains(g.W6OperationZeroTolerance))
            {
                rt.Say("센티넬 마크 II: '무관용 작전'이 플레이에 있어 쇄도를 얻습니다.");
                g.Surge(minion.Name);
                return;
            }
            rt.Say("센티넬 마크 II: '무관용 작전'을 찾아 공개합니다.");
            g.W6RevealFromEncounter("32104", minion.Name);
        }
    }

    [CardHandler("32102", Trigger = CardTrigger.MinionEnter)]
    public sealed class SentinelMarkIIIHandler : IMinionEnterHandler
    {
        public void OnMinionEnter(CardRuntime rt, Card minion)
        {
            if (!rt.IsRevealed) return;   // v3.15.8 — When Revealed 전용: 찾아서 놓기(put into play)에는 발동하지 않는다
            Game g = rt.Game;
            Card barrier = g.TakeFromEncounter("32103");
            if (barrier == null) { rt.Say("센티넬 마크 III: '에너지 배리어'가 없습니다."); g.Shuffle(g.EncounterDeck); return; }   // v3.15.18 — 32102 탐색(RRG p.39)
            barrier.Zone = Zone.Play;
            barrier.Host = minion;
            minion.Attachments.Add(barrier);
            g.AddStatus(minion, Status.Tough, "강인함");
            g.Shuffle(g.EncounterDeck);   // v3.15.18 — 32102 탐색(RRG p.39)
            rt.Say($"센티넬 마크 III: '에너지 배리어'를 붙이고 강인함 상태 카드를 줍니다.");
        }
    }

    [CardHandler("32102", Trigger = CardTrigger.Boost)]
    public sealed class SentinelMarkIIIBoost : IBoostHandler
    {
        public void ResolveBoost(CardRuntime rt, Card boost, bool attackDealtDamage)
        {
            if (rt.Identity == null) return;
            if (rt.Identity.Stunned)
            {
                rt.Say("센티넬 마크 III(부스트): 이미 기절 상태라 피해 2점.");
                rt.DealDamage(rt.Identity, 2, boost.Name + " (부스트)");
            }
            else rt.AddStatus(rt.Identity, Status.Stunned, "기절");
        }
    }

    [CardHandler("32103", Trigger = CardTrigger.Attach)]
    public sealed class EnergyBarrierAttach : IAttachHandler
    {
        public bool Attach(CardRuntime rt, Card attachment)
        {
            Game g = rt.Game;
            var candidates = g.Minions.Where(m => g.HasTrait(m, "Sentinel") &&
                !m.Attachments.Any(a => a.Def != null && a.Def.Code == "32103")).ToList();
            if (candidates.Count == 0)
            {
                // 구간 C — 장착 실패 시 쇄도와 함께 조우 버린 더미로 간다(그대로 두면 어느 영역에도 남지 않는다).
                rt.Say("에너지 배리어: 붙일 센티넬 하수인이 없어 쇄도를 얻습니다.");
                g.ToEncounterDiscard(attachment);
                g.Surge(attachment.Name);
                return true;
            }
            Card target = candidates.Count == 1 ? candidates[0] : rt.PickCharacter(attachment.Name, candidates, true);
            if (target == null) target = candidates[0];   // 구간 C — 강제 장착이라 선택 취소로 우회·소실되지 않게 한다
            attachment.Zone = Zone.Play;
            attachment.Host = target;
            target.Attachments.Add(attachment);
            g.AddStatus(target, Status.Tough, "강인함");
            rt.Say($"에너지 배리어: {target.Name}에게 붙이고 강인함 상태 카드를 줍니다.");
            return true;
        }
    }

    [CardHandler("32103", Trigger = CardTrigger.Boost)]
    public sealed class EnergyBarrierBoost : IBoostHandler
    {
        public void ResolveBoost(CardRuntime rt, Card boost, bool attackDealtDamage)
        {
        }
    }

    [CardHandler("32105", Trigger = CardTrigger.MinionEnter)]
    public sealed class SentinelMarkVHandler : IMinionEnterHandler
    {
        public void OnMinionEnter(CardRuntime rt, Card minion)
        {
            if (!rt.IsRevealed) return;   // v3.15.8 — When Revealed 전용: 찾아서 놓기(put into play)에는 발동하지 않는다
            Game g = rt.Game;
            bool attached = rt.Identity != null && rt.Identity.Attachments.Any(a => a.Def != null && a.Def.Code == "32107");
            if (attached)
            {
                rt.Say("센티넬 마크 V: '제거 대상 지정'이 붙어 있어 공격합니다. (일상 형태여도)");
                g.MinionAttack(minion, false, false, 0, true);
                return;
            }
            rt.Say("센티넬 마크 V: '제거 대상 지정'을 찾아 공개합니다.");
            g.W6RevealFromEncounter("32107", minion.Name);
        }
    }

    [CardHandler("32106", Trigger = CardTrigger.Boost)]
    public sealed class SentinelMarkVIBoost : IBoostHandler
    {
        public void ResolveBoost(CardRuntime rt, Card boost, bool attackDealtDamage)
        {
            Game g = rt.Game;
            PlayerState owner = g.Players.FirstOrDefault(p => p.Identity != null &&
                p.Identity.Attachments.Any(a => a.Def != null && a.Def.Code == "32107"));
            if (owner == null) { rt.Say("센티넬 마크 VI(부스트): '제거 대상 지정'이 없습니다."); return; }
            rt.Say($"센티넬 마크 VI(부스트): {owner.Label}에게 이 카드를 뒷면 조우 카드로 줍니다.");
            boost.Zone = Zone.SetAside;   // 웨이브6 검수 B — 부스트 정리에서 버려지지 않게
            boost.FaceDown = true;
            g.W97DealFacedownEncounter(owner, boost);
        }
    }

    [CardHandler("32096", Trigger = CardTrigger.Attach)]
    public sealed class AdaptiveArmorAttach : IAttachHandler
    {
        public bool Attach(CardRuntime rt, Card attachment)
        {
            if (rt.Game.Villain == null) return false;
            attachment.Zone = Zone.Play;
            attachment.Host = rt.Game.Villain;
            rt.Game.Villain.Attachments.Add(attachment);
            rt.Game.Villain.MaxHp += 8;
            rt.Say("적응형 장갑: 빌런의 최대 체력 +8.");
            return true;
        }
    }

    [CardHandler("32107", Trigger = CardTrigger.Attach)]
    public sealed class TargetedForEliminationAttach : IAttachHandler
    {
        public bool Attach(CardRuntime rt, Card attachment)
        {
            Game g = rt.Game;
            if (rt.Identity == null) return false;
            if (rt.Identity.Attachments.Any(a => a.Def != null && a.Def.Code == "32107"))
            {
                // 장착 실패 시 쇄도와 함께 조우 버린 더미로 간다(32103·32116과 동일 — 그대로 두면 어느 영역에도 남지 않는다).
                rt.Say("제거 대상 지정: 이미 붙어 있어 쇄도를 얻습니다.");
                g.ToEncounterDiscard(attachment);
                g.Surge(attachment.Name);
                return true;
            }
            attachment.Zone = Zone.Play;
            attachment.Host = rt.Identity;
            rt.Identity.Attachments.Add(attachment);
            rt.Say("제거 대상 지정: 당신의 아이덴티티에 붙습니다. (센티넬과 교전하는 동안 히어로→일상 전환 불가)");
            return true;
        }
    }

    [CardHandler("32108", Trigger = CardTrigger.SideSchemeEnter)]
    public sealed class RelentlessRobotsHandler : ISideSchemeEnterHandler
    {
        public void OnSideSchemeEnter(CardRuntime rt, Card scheme)
        {
            rt.Say("가차없는 로봇들: 센티넬과 교전하는 플레이어는 이 음모를 저지할 수 없습니다.");
        }
    }

    // ─────────────────────────────────────────────── 마스터 몰드

    [CardHandler("32114", Trigger = CardTrigger.MinionEnter)]
    public sealed class SentinelMarkVIIIHandler : IMinionEnterHandler
    {
        public void OnMinionEnter(CardRuntime rt, Card minion)
        {
            Game g = rt.Game;
            // 결정8-7 정정(2026-12-24) — 후보 기준은 [[Sentinel]] 특성 장착 카드뿐이다.
            // "Attach to the villain" 문구로 따로 제외하지 않는다(센티넬 특성이 있으면 후보).
            Card att = g.EncounterDiscard.LastOrDefault(c => c.Def != null && c.Def.Kind == CardType.Attachment &&
                g.HasTrait(c, "Sentinel"));
            if (att == null) { rt.Say("센티넬 마크 VIII: 버린 더미에 센티넬 장착 카드가 없습니다."); return; }
            g.EncounterDiscard.Remove(att);
            att.Zone = Zone.Play;
            att.Host = minion;
            minion.Attachments.Add(att);
            // 웨이브6 검수 B — 붙은 장착물의 진입 효과도 적용한다.
            if (att.Def.Code == "32103") g.AddStatus(minion, Status.Tough, "강인함");
            if (att.Def.Code == "32115") minion.MaxHp += 2;
            if (att.Def.Code == "32077") { minion.MaxHp += 5; g.AddStatus(minion, Status.Tough, "강인함"); }
            rt.Say($"센티넬 마크 VIII: 버린 더미의 {Josa.QEul(att.Name)} 붙입니다.");
        }
    }

    [CardHandler("32115", Trigger = CardTrigger.Attach)]
    public sealed class UnitUpgradeAttach : IAttachHandler
    {
        public bool Attach(CardRuntime rt, Card attachment)
        {
            Game g = rt.Game;
            var candidates = g.Minions.Where(m => g.HasTrait(m, "Sentinel")).ToList();
            if (candidates.Count == 0)
            {
                // 장착 실패 시 쇄도와 함께 조우 버린 더미로 간다(32103·32116과 동일 — 그대로 두면 어느 영역에도 남지 않는다).
                rt.Say("유닛 업그레이드: 붙일 센티넬 하수인이 없어 쇄도를 얻습니다.");
                g.ToEncounterDiscard(attachment);
                g.Surge(attachment.Name);
                return true;
            }
            Card target = candidates.Count == 1 ? candidates[0] : rt.PickCharacter(attachment.Name, candidates, true);
            if (target == null) target = candidates[0];   // 강제 장착이라 선택 취소로 우회·소실되지 않게 한다(32103·32116과 동일)
            attachment.Zone = Zone.Play;
            attachment.Host = target;
            target.Attachments.Add(attachment);
            target.MaxHp += 2;
            rt.Say($"유닛 업그레이드: {target.Name} 최대 체력 +2, 보복 1.");
            return true;
        }
    }

    [CardHandler("32116", Trigger = CardTrigger.Attach)]
    public sealed class StunBeamAttach : IAttachHandler
    {
        public bool Attach(CardRuntime rt, Card attachment)
        {
            Game g = rt.Game;
            var candidates = g.Minions.Where(m => g.HasTrait(m, "Sentinel") &&
                !m.Attachments.Any(a => a.Def != null && a.Def.Code == "32116")).ToList();
            if (candidates.Count == 0)
            {
                // 구간 C — 장착 실패 시 쇄도와 함께 조우 버린 더미로 간다(그대로 두면 어느 영역에도 남지 않는다).
                rt.Say("기절 광선: 붙일 센티넬 하수인이 없어 쇄도를 얻습니다.");
                g.ToEncounterDiscard(attachment);
                g.Surge(attachment.Name);
                return true;
            }
            Card target = candidates.Count == 1 ? candidates[0] : rt.PickCharacter(attachment.Name, candidates, true);
            if (target == null) target = candidates[0];   // 구간 C — 강제 장착이라 선택 취소로 우회·소실되지 않게 한다
            attachment.Zone = Zone.Play;
            attachment.Host = target;
            target.Attachments.Add(attachment);
            rt.Say($"기절 광선: {target.Name}에게 붙입니다.");
            return true;
        }
    }

    [CardHandler("32117", Trigger = CardTrigger.Treachery)]
    public sealed class MasterMoldsChildrenHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery)
        {
            Game g = rt.Game;
            var engaged = g.Minions.Where(m => m.EngagedWith == rt.Active).ToList();
            if (rt.Form == Form.AlterEgo)
            {
                if (engaged.Count == 0)
                {
                    rt.Say("마스터 몰드의 아이들: 교전 중인 하수인이 없어 마스터 몰드가 암약합니다.");
                    g.W6VillainSchemesByEffect(treachery.Name, 0);
                    return;
                }
                rt.Say("마스터 몰드의 아이들: 교전 중인 하수인이 암약합니다.");
                foreach (Card m in engaged)
                {
                    if (g.GameEnded) return;
                    // 웨이브6 검수 B — 수작업 위협 배치가 아니라 정식 암약 절차(혼란 취소·보정 포함).
                    g.MinionAttack(m, false, false);
                }
            }
            else
            {
                if (engaged.Count == 0)
                {
                    rt.Say("마스터 몰드의 아이들: 교전 중인 하수인이 없어 마스터 몰드가 공격합니다.");
                    if (g.Villain != null) g.VillainAttacks(treachery.Name);
                    return;
                }
                rt.Say("마스터 몰드의 아이들: 교전 중인 하수인이 공격합니다.");
                foreach (Card m in engaged)
                {
                    if (g.GameEnded) return;
                    g.MinionAttack(m, false, false);
                }
            }
        }
    }

    [CardHandler("32118", Trigger = CardTrigger.Treachery)]
    public sealed class ShieldsUpHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery)
        {
            Game g = rt.Game;
            var engaged = g.Minions.Where(m => m.EngagedWith == rt.Active && g.HasTrait(m, "Sentinel")).ToList();
            if (engaged.Count == 0)
            {
                rt.Say("방어막 전개: 교전 중인 센티넬이 없어 쇄도를 얻습니다.");
                g.Surge(treachery.Name);
                return;
            }
            foreach (Card m in engaged) g.AddStatus(m, Status.Tough, "강인함");
            rt.Say($"방어막 전개: 교전 중인 센티넬 {engaged.Count}명에게 강인함 상태 카드.");
        }
    }

    [CardHandler("32118", Trigger = CardTrigger.Boost)]
    public sealed class ShieldsUpBoost : IBoostHandler
    {
        public void ResolveBoost(CardRuntime rt, Card boost, bool attackDealtDamage)
        {
            if (rt.Game.Villain != null) rt.Game.AddStatus(rt.Game.Villain, Status.Tough, "강인함");
        }
    }

    // ─────────────────────────────────────────────── 웨이브6 검수 B — 누락됐던 ★부스트 핸들러
    // 전부 피해/위협 계산 전(공격 3단계·암약 2단계)에 해결된다(VillainPhase.PreDamageBoostCodes).

    [CardHandler("32067", Trigger = CardTrigger.Boost)]
    [CardHandler("32068", Trigger = CardTrigger.Boost)]
    [CardHandler("32095", Trigger = CardTrigger.Boost)]
    [CardHandler("32096", Trigger = CardTrigger.Boost)]
    public sealed class W6BoostAttachToVillain : IBoostHandler
    {
        public void ResolveBoost(CardRuntime rt, Card boost, bool attackDealtDamage)
        {
            rt.Game.W6AttachBoostToVillain(boost);
        }
    }

    [CardHandler("32073", Trigger = CardTrigger.Boost)]
    public sealed class AvalancheBoost : IBoostHandler
    {
        public void ResolveBoost(CardRuntime rt, Card boost, bool attackDealtDamage)
        {
            Game g = rt.Game;
            var chars = new List<Card>();
            if (rt.Identity != null && !rt.Identity.Exhausted) chars.Add(rt.Identity);
            chars.AddRange(rt.Active.Play.Where(c => c.Def != null && c.Def.Kind == CardType.Ally && !c.Exhausted && c.Host == null));   // 구간31 E1
            if (chars.Count == 0) { rt.Say("아발란체(부스트): 소진할 준비 상태 캐릭터가 없습니다."); return; }
            Card pick = chars.Count == 1 ? chars[0] : rt.PickCharacter("아발란체 (부스트) — 소진할 캐릭터", chars, true);
            if (pick == null) pick = chars[0];
            pick.Exhausted = true;
            rt.Say($"아발란체(부스트): {Josa.Eul(pick.Name)} 소진합니다.");
        }
    }

    [CardHandler("32076", Trigger = CardTrigger.Boost)]
    public sealed class ToadBoost : IBoostHandler
    {
        public void ResolveBoost(CardRuntime rt, Card boost, bool attackDealtDamage)
        {
            if (rt.Hand.Count == 0) return;
            Card lost = rt.Hand[rt.Game.Rng.Next(rt.Hand.Count)];
            rt.Game.DiscardFromHand(lost, "토드 (부스트)");
            rt.Say($"토드(부스트): 손에서 {Josa.QEul(lost.Name)} 무작위로 버립니다.");
        }
    }

    [CardHandler("32077", Trigger = CardTrigger.Boost)]
    public sealed class HomoSuperiorBoost : IBoostHandler
    {
        public void ResolveBoost(CardRuntime rt, Card boost, bool attackDealtDamage)
        {
            rt.Game.W6AttachBoostToMinion(boost, false, true, 5);
        }
    }

    [CardHandler("32093", Trigger = CardTrigger.Boost)]
    public sealed class SentinelMarkIVBoost : IBoostHandler
    {
        public void ResolveBoost(CardRuntime rt, Card boost, bool attackDealtDamage)
        {
            rt.Say("센티넬 마크 IV(부스트): 당신과 교전하는 상태로 플레이에 놓습니다.");
            rt.Game.PutMinion(boost, false);
        }
    }

    [CardHandler("32094", Trigger = CardTrigger.Boost)]
    public sealed class GauntletBeamBoost : IBoostHandler
    {
        public void ResolveBoost(CardRuntime rt, Card boost, bool attackDealtDamage)
        {
            if (rt.Identity == null) return;
            rt.Identity.Exhausted = true;
            rt.Say("건틀릿 빔(부스트): 당신의 아이덴티티를 소진합니다.");
        }
    }

    [CardHandler("32115", Trigger = CardTrigger.Boost)]
    public sealed class UnitUpgradeBoost : IBoostHandler
    {
        public void ResolveBoost(CardRuntime rt, Card boost, bool attackDealtDamage)
        {
            rt.Game.W6AttachBoostToMinion(boost, true, false, 2);
        }
    }

    [CardHandler("32119", Trigger = CardTrigger.SideSchemeEnter)]
    public sealed class IntruderAlertEnter : ISideSchemeEnterHandler
    {
        public void OnSideSchemeEnter(CardRuntime rt, Card scheme) { }
    }

    [CardHandler("32119", Trigger = CardTrigger.SideSchemeDefeat)]
    public sealed class IntruderAlertDefeat : ISideSchemeDefeatHandler
    {
        public void OnSideSchemeDefeated(CardRuntime rt, Card scheme)
        {
            Card m = rt.Game.W6DiscardUntilSentinel(rt.Active, scheme.Name);
            if (m != null) rt.Game.PutMinion(m, false);   // v3.15.8 — puts it into play
        }
    }

    [CardHandler("32120", Trigger = CardTrigger.SideSchemeDefeat)]
    public sealed class InsertVirusProgramHandler : ISideSchemeDefeatHandler
    {
        public void OnSideSchemeDefeated(CardRuntime rt, Card scheme)
        {
            Game g = rt.Game;
            int n = 0;
            // 웨이브6 검수 B — 센티넬 '적'이라 빌런 마스터 몰드도 포함한다.
            if (g.Villain != null && g.HasTrait(g.Villain, "Sentinel") && !g.GameEnded)
            {
                n++;
                g.DealDamage(g.Villain, 2, false, scheme.Name);
            }
            foreach (Card m in g.Minions.Where(x => g.HasTrait(x, "Sentinel")).ToList())
            {
                if (g.GameEnded) return;
                n++;
                g.DealDamage(m, 2, false, scheme.Name);
            }
            rt.Say($"바이러스 프로그램 주입: 센티넬 적 {n}명에게 피해 2점.");
        }
    }

    // ─────────────────────────────────────────────── 맨션 어택

    [CardHandler("32130", Trigger = CardTrigger.SideSchemeEnter)]
    public sealed class SaveTheSchoolEnter : ISideSchemeEnterHandler
    {
        public void OnSideSchemeEnter(CardRuntime rt, Card scheme)
        {
            rt.Say("학교를 지켜라: 빌런을 격파한 뒤 승리 영역의 빌런 수를 확인합니다.");
        }
    }

    [CardHandler("32131", Trigger = CardTrigger.Treachery)]
    public sealed class BrotherhoodBeatdownHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery)
        {
            Game g = rt.Game;
            foreach (string name in new[] { "아발란체", "블롭", "파이로", "토드" })
            {
                bool present = (g.Villain != null && g.Villain.Def.Ko == name) ||
                               g.Minions.Any(m => m.Def != null && m.Def.Ko == name);
                if (!present) continue;
                switch (name)
                {
                    case "아발란체":
                        if (rt.Identity != null) rt.Identity.Exhausted = true;
                        rt.Say("아발란체: 아이덴티티를 소진합니다.");
                        break;
                    case "블롭":
                        rt.AddStatus(rt.Identity, Status.Stunned, "기절");
                        break;
                    case "파이로":
                        rt.Say("파이로: 간접 피해 2점.");
                        g.AssignDamage(2, treachery.Name + " (파이로)");
                        break;
                    case "토드":
                        if (rt.Hand.Count > 0)
                        {
                            Card lost = rt.Hand[g.Rng.Next(rt.Hand.Count)];
                            g.DiscardFromHand(lost, treachery.Name + " (토드)");
                            rt.Say($"토드: 손에서 {Josa.QEul(lost.Name)} 무작위로 버립니다.");
                        }
                        break;
                }
                if (g.GameEnded) return;
            }
        }
    }

    [CardHandler("32132", Trigger = CardTrigger.Treachery)]
    public sealed class GroundSwellHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery)
        {
            Game g = rt.Game;
            Card v = g.Villain != null && g.Villain.Def.Ko == "아발란체" ? g.Villain : g.W6FindMinion("32073");
            if (v == null) { rt.Say("땅울림: 아발란체가 플레이에 없어 찾아 공개합니다."); g.W6RevealFromEncounter("32073", treachery.Name); return; }
            rt.Say($"땅울림: 아발란체가 당신에게 활성화합니다.");
            // 웨이브6 검수 C — "활성화합니다"는 일상 형태면 암약, 히어로면 공격이다. 하수인은 소진 여부와 무관하게 활성화한다.
            if (v == g.Villain) g.VillainActivation(); else g.MinionAttack(v, false, false);
        }
    }

    [CardHandler("32133", Trigger = CardTrigger.Treachery)]
    public sealed class ImmovableHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery)
        {
            Game g = rt.Game;
            Card v = g.Villain != null && g.Villain.Def.Ko == "블롭" ? g.Villain : g.W6FindMinion("32074");
            if (v == null) { rt.Say("꿈쩍도 않아: 블롭이 플레이에 없어 찾아 공개합니다."); g.W6RevealFromEncounter("32074", treachery.Name); return; }
            rt.Say("꿈쩍도 않아: 블롭이 당신에게 활성화합니다.");
            // 웨이브6 검수 C — "활성화합니다"는 일상 형태면 암약, 히어로면 공격이다. 하수인은 소진 여부와 무관하게 활성화한다.
            if (v == g.Villain) g.VillainActivation(); else g.MinionAttack(v, false, false);
        }
    }

    [CardHandler("32134", Trigger = CardTrigger.Treachery)]
    public sealed class PyromaniacHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery)
        {
            Game g = rt.Game;
            Card v = g.Villain != null && g.Villain.Def.Ko == "파이로" ? g.Villain : g.W6FindMinion("32075");
            if (v == null) { rt.Say("방화광: 파이로가 플레이에 없어 찾아 공개합니다."); g.W6RevealFromEncounter("32075", treachery.Name); return; }
            rt.Say("방화광: 파이로가 당신에게 활성화합니다.");
            // 웨이브6 검수 C — "활성화합니다"는 일상 형태면 암약, 히어로면 공격이다. 하수인은 소진 여부와 무관하게 활성화한다.
            if (v == g.Villain) g.VillainActivation(); else g.MinionAttack(v, false, false);
        }
    }

    [CardHandler("32135", Trigger = CardTrigger.Treachery)]
    public sealed class HoppingMadHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery)
        {
            Game g = rt.Game;
            Card v = g.Villain != null && g.Villain.Def.Ko == "토드" ? g.Villain : g.W6FindMinion("32076");
            if (v == null) { rt.Say("펄쩍 뛸 만큼 화났다: 토드가 플레이에 없어 찾아 공개합니다."); g.W6RevealFromEncounter("32076", treachery.Name); return; }
            rt.Say("펄쩍 뛸 만큼 화났다: 토드가 당신에게 활성화합니다.");
            // 웨이브6 검수 C — "활성화합니다"는 일상 형태면 암약, 히어로면 공격이다. 하수인은 소진 여부와 무관하게 활성화한다.
            if (v == g.Villain) g.VillainActivation(); else g.MinionAttack(v, false, false);
        }
    }

    // 웨이브6 검수 C — 32132~32135 ★부스트: 빌런이 해당 형제단이면 이번 활성화에 부스트 카드 1장 추가.
    //   추가 카드는 DrawBoostCards의 ExtraBoostCount가 조건을 보고 뽑으므로 여기서는 알리기만 한다.
    [CardHandler("32132", Trigger = CardTrigger.Boost)]
    [CardHandler("32133", Trigger = CardTrigger.Boost)]
    [CardHandler("32134", Trigger = CardTrigger.Boost)]
    [CardHandler("32135", Trigger = CardTrigger.Boost)]
    public sealed class BrotherhoodTreacheryBoost : IBoostHandler
    {
        public void ResolveBoost(CardRuntime rt, Card boost, bool attackDealtDamage)
        {
            if (rt.Game.Villain != null)
                rt.Say($"{boost.Name}(부스트): 빌런이 {rt.Game.Villain.Name}이라 이번 활성화에 부스트 카드를 1장 더 받습니다.");
        }
    }

    [CardHandler("32136", Trigger = CardTrigger.SideSchemeDefeat)]
    public sealed class ProtectTheStudentsHandler : ISideSchemeDefeatHandler
    {
        public void OnSideSchemeDefeated(CardRuntime rt, Card scheme)
        {
            // v3.15.17 — 공개 과정 반응 연기(G, RRG v1.8 p.38): 이 반응이 공개 과정 중에
            //   격발되면 공개 1~4단계가 끝날 때까지 대기한다. 공개 밖이면 바로 해결한다.
            Game g = rt.Game;
            if (g.TryDeferRevealResponse("학생들을 보호하라", "부가 음모가 격파된 뒤", () => { ResolveDefeat(rt, scheme); return true; }, forced: true)) return;
            ResolveDefeat(rt, scheme);
        }

        private void ResolveDefeat(CardRuntime rt, Card scheme)
        {
            Game g = rt.Game;
            // 구간32 P3 — "격파한 플레이어"의 덱·버린 더미다. 조우 효과가 격파했으면
            //   격파한 플레이어가 없어 아무 일도 일어나지 않는다.
            PlayerState defeater = g.LastSchemeDefeatCredit;
            if (defeater == null) { rt.Say("학생들을 보호하라: 격파한 플레이어가 없어 동료를 가져오지 않습니다."); return; }
            using (g.As(defeater))
            {
                var allies = rt.Deck.Concat(rt.Discard).Where(c => c.Def != null && c.Def.Kind == CardType.Ally).ToList();
                if (allies.Count == 0) { rt.Say("학생들을 보호하라: 덱과 버린 더미에 동료가 없습니다."); g.Shuffle(rt.Deck); return; }
                Card pick = allies.Count == 1 ? allies[0] : rt.PickSearchCandidate(scheme.Name, allies);
                if (pick == null) { g.Shuffle(rt.Deck); return; }
                rt.Deck.Remove(pick);
                rt.Discard.Remove(pick);
                g.ResetCard(pick);
                pick.Zone = Zone.Hand;
                rt.Hand.Add(pick);
                g.Shuffle(rt.Deck);
                rt.Say($"학생들을 보호하라: {Josa.QEul(pick.Name)} 손에 넣습니다.");
            }
        }
    }

    [CardHandler("32137", Trigger = CardTrigger.SideSchemeEnter)]
    public sealed class UnderSiegeHandler : ISideSchemeEnterHandler
    {
        public void OnSideSchemeEnter(CardRuntime rt, Card scheme)
        {
            if (!rt.IsRevealed) return;   // v3.15.8 — When Revealed 전용: 찾아서 놓기(put into play)에는 발동하지 않는다
            Game g = rt.Game;
            int n = 0;
            if (g.Villain != null && g.HasTrait(g.Villain, "Brotherhood of Mutants")) n++;
            n += g.Minions.Count(m => g.HasTrait(m, "Brotherhood of Mutants"));
            // 웨이브6 검수 C — "플레이 영역의 [[뮤턴트 형제단]] 캐릭터"는 동료·아이덴티티도 포함한다.
            n += g.AllPlay.Count(c => c.Def != null && c.Def.Kind == CardType.Ally && g.HasTrait(c, "Brotherhood of Mutants"));
            n += g.Players.Count(p => !p.Defeated && p.Identity != null && g.HasTrait(p.Identity, "Brotherhood of Mutants"));
            if (n <= 0) { rt.Say("포위 공격: 형제단 캐릭터가 없습니다."); return; }
            rt.Say($"포위 공격: 형제단 캐릭터 {n}명 → 위협 {3 * n}");
            g.PlaceThreat(scheme, 3 * n, scheme.Name);
        }
    }

    // ─────────────────────────────────────────────── 매그니토

    [CardHandler("32139", Trigger = CardTrigger.VillainReveal)]
    [CardHandler("32140", Trigger = CardTrigger.VillainReveal)]
    public sealed class MagnetoRevealHandler : IVillainRevealHandler
    {
        public void OnVillainRevealed(CardRuntime rt, Card villain, List<string> extras)
        {
            Game g = rt.Game;
            // 구간32 E1 — 전문가 2인 셋업에서 플레이어마다 불려도 한 번만 해결한다
            //   (안에서 각 플레이어에게 지급하므로 호출 횟수만큼 곱해졌다).
            if (villain != null && g.W6MagnetoRevealDoneUid == villain.Uid) return;
            if (villain != null) g.W6MagnetoRevealDoneUid = villain.Uid;
            // 웨이브6 검수 C — 뒷면 조우 카드 지급이다(즉시 공개 아님).
            foreach (PlayerState p in g.PlayersInPlayerOrder())
            {
                if (p.Defeated) continue;
                g.W6DealFacedownEncounter(p, "매그니토 공개");
                if (g.GameEnded) return;
            }
        }
    }

    [CardHandler("32144a", Trigger = CardTrigger.SideSchemeDefeat)]
    public sealed class BoardingPartyHandler : ISideSchemeDefeatHandler
    {
        public void OnSideSchemeDefeated(CardRuntime rt, Card scheme) => rt.Game.W6BoardingPartyDefeated(scheme);
    }

    [CardHandler("32144b", Trigger = CardTrigger.SideSchemeDefeat)]
    public sealed class SabotageMasterMoldHandler : ISideSchemeDefeatHandler
    {
        public void OnSideSchemeDefeated(CardRuntime rt, Card scheme) => rt.Game.W6SabotageDefeated(scheme);
    }

    [CardHandler("32145a", Trigger = CardTrigger.SideSchemeDefeat)]
    public sealed class OrbitalDecayHandler : ISideSchemeDefeatHandler
    {
        public void OnSideSchemeDefeated(CardRuntime rt, Card scheme) => rt.Game.W6OrbitalDecayDefeated(scheme);
    }

    [CardHandler("32146", Trigger = CardTrigger.MinionDefeat)]
    public sealed class MTypeSentinelHandler : IMinionDefeatHandler
    {
        public void OnMinionDefeated(CardRuntime rt, Card minion)
        {
            if (rt.Game.Villain == null) return;
            rt.Say("M형 센티넬: 격파되어 매그니토에게 강인함 상태 카드.");
            rt.Game.AddStatus(rt.Game.Villain, Status.Tough, "강인함");
        }
    }

    [CardHandler("32146", Trigger = CardTrigger.Boost)]
    public sealed class MTypeSentinelBoost : IBoostHandler
    {
        public void ResolveBoost(CardRuntime rt, Card boost, bool attackDealtDamage)
        {
            if (rt.Game.Villain == null) return;
            rt.Say("M형 센티넬(부스트): 매그니토에게 강인함 상태 카드와 뒷면 부스트 카드 1장.");
            rt.Game.AddStatus(rt.Game.Villain, Status.Tough, "강인함");
            // 웨이브6 검수 C — 뒷면 부스트 카드는 다음 활성화에 쓰이며, 이미 쌓인 것과 겹쳐 쌓인다.
            rt.Game.MtsGiveFacedownBoost("M형 센티넬 (부스트)");
        }
    }

    [CardHandler("32147", Trigger = CardTrigger.Attach)]
    public sealed class MagnetosHelmetAttach : IAttachHandler
    {
        public bool Attach(CardRuntime rt, Card attachment) => AttachToVillainDefault(rt, attachment);
        internal static bool AttachToVillainDefault(CardRuntime rt, Card attachment)
        {
            if (rt.Game.Villain == null) return false;
            attachment.Zone = Zone.Play;
            attachment.Host = rt.Game.Villain;
            rt.Game.Villain.Attachments.Add(attachment);
            rt.Say($"{attachment.Name}: 매그니토에게 장착합니다.");
            return true;
        }
    }

    [CardHandler("32148", Trigger = CardTrigger.Attach)]
    public sealed class MagnetosArmorAttach : IAttachHandler
    {
        public bool Attach(CardRuntime rt, Card attachment) => MagnetosHelmetAttach.AttachToVillainDefault(rt, attachment);
    }

    [CardHandler("32149", Trigger = CardTrigger.Attach)]
    public sealed class MagneticBubbleAttach : IAttachHandler
    {
        public bool Attach(CardRuntime rt, Card attachment) => MagnetosHelmetAttach.AttachToVillainDefault(rt, attachment);
    }

    [CardHandler("32150", Trigger = CardTrigger.Attach)]
    public sealed class WrappedInMetalAttach : IAttachHandler
    {
        public bool Attach(CardRuntime rt, Card attachment)
        {
            if (rt.Identity == null) return false;
            if (rt.Identity.Attachments.Any(a => a.Def != null && a.Def.Code == "32150"))
            {
                // 웨이브6 검수 C — 아이덴티티당 최대 1장이라 두 번째 복사본은 버린다.
                rt.Say("금속에 휘감기다: 이미 붙어 있어 이 카드를 버립니다.");
                rt.Game.ToEncounterDiscard(attachment);
                return true;
            }
            attachment.Zone = Zone.Play;
            attachment.Host = rt.Identity;
            rt.Identity.Attachments.Add(attachment);
            rt.Say("금속에 휘감기다: 아이덴티티가 저지·공격·방어·회복을 할 수 없습니다.");
            return true;
        }
    }

    /// <summary>금속에 휘감기다(32150) — 행동: 아이덴티티를 소진하고 [physical] 자원 1개를 소비해 이 카드를 버린다.</summary>
    [CardHandler("32150", Trigger = CardTrigger.Activate)]
    public sealed class WrappedInMetalActivate : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card)
        {
            Game g = rt.Game;
            if (rt.Identity == null || rt.Identity.Exhausted)
            {
                rt.Say("금속에 휘감기다: 아이덴티티가 소진되어 있어 행동할 수 없습니다.");
                rt.Sound(SoundKind.Deny);
                return;
            }
            var req = new PaymentRequest
            {
                Title = "금속에 휘감기다",
                CardKo = "금속에 휘감기다",
                Message = "아이덴티티를 소진하고 [physical] 자원 1개를 소비해 이 카드를 버립니다.",
                Card = card.Def,
                Cost = 1,
                RequireMix = "p",
                CancelLabel = "취소"
            };
            req.Options.AddRange(g.BuildPaymentOptions(null));
            PaymentResult pay = g.Ui.Pay(req);
            if (pay == null || pay.Cancelled || !Game.PaymentMeets(req, pay)) return;
            g.ApplyPayment(pay, 1);
            rt.Identity.Exhausted = true;
            g.DiscardFromPlay(card, "금속에 휘감기다");
            rt.Say("금속에 휘감기다: 벗어납니다.");
        }
    }

    [CardHandler("32151", Trigger = CardTrigger.Treachery)]
    public sealed class MasterOfMagnetismHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery)
        {
            Game g = rt.Game;
            Card mag = g.EncounterDiscard.LastOrDefault(c => c.Def != null && g.HasTrait(c, "Magnetic"));
            if (mag != null && g.Villain != null)
            {
                // 웨이브6 검수 C — 버린 더미 맨 위 [[자성]] 카드 그 자체를 뒷면 부스트로 준다
                //   (전에는 따로 놓고 조우 덱에서 무작위 부스트를 뽑았다).
                g.EncounterDiscard.Remove(mag);
                mag.Zone = Zone.SetAside;
                mag.FaceDown = true;
                g.Villain.FacedownBoosts.Add(mag);
                rt.Say($"자성의 지배자: 버린 더미의 {Josa.QEul(mag.Name)} 매그니토에게 뒷면 부스트 카드로 줍니다.");
            }
            else rt.Say("자성의 지배자: 조우 버린 더미에 [[자성]] 카드가 없어 부스트 카드를 주지 않습니다.");   // 구간32 A4
            rt.Say("자성의 지배자: 매그니토가 당신에게 활성화합니다.");
            g.VillainActivation();   // 웨이브6 검수 C — 활성화(일상=암약/히어로=공격)
        }
    }

    [CardHandler("32152", Trigger = CardTrigger.Treachery)]
    public sealed class ElectricShockHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery)
        {
            Game g = rt.Game;
            int magnets = g.MainScheme != null ? g.MainScheme.Counters : 0;
            if (rt.Form == Form.AlterEgo)
            {
                rt.AddStatus(rt.Identity, Status.Confused, "혼란");
                if (magnets > 0) g.PlaceThreat(g.MainScheme, magnets, treachery.Name);
                rt.Say($"전기 충격: 혼란 + 자석 카운터 {magnets}개만큼 위협.");
            }
            else
            {
                rt.AddStatus(rt.Identity, Status.Stunned, "기절");
                if (magnets > 0)
                {
                    rt.Say($"전기 충격: 기절 + 자석 카운터 {magnets}개만큼 피해 {magnets}.");
                    rt.DealDamage(rt.Identity, magnets, treachery.Name);
                }
            }
        }
    }

    [CardHandler("32153", Trigger = CardTrigger.Treachery)]
    public sealed class ElectromagneticBlastHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery)
        {
            foreach (Card c in rt.Play.Where(c => c.Def.Kind == CardType.Upgrade || c.Def.Kind == CardType.Support).ToList())
                c.Exhausted = true;
            rt.Say("전자기 폭발: 업그레이드와 서포트를 모두 소진하고 자석 카운터 1개.");
            rt.Game.W6PlaceMagnetCounter(1, treachery.Name);
        }
    }

    [CardHandler("32153", Trigger = CardTrigger.Boost)]
    public sealed class ElectromagneticBlastBoost : IBoostHandler
    {
        public void ResolveBoost(CardRuntime rt, Card boost, bool attackDealtDamage)
        {
            if (rt.Identity != null) rt.Identity.Exhausted = true;
            rt.Say("전자기 폭발(부스트): 아이덴티티를 소진합니다.");
        }
    }

    [CardHandler("32154", Trigger = CardTrigger.Treachery)]
    public sealed class MetalShardsHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery)
        {
            Game g = rt.Game;
            var chars = new List<Card>();
            if (rt.Identity != null) chars.Add(rt.Identity);
            chars.AddRange(rt.Play.Where(c => c.Def.Kind == CardType.Ally));
            foreach (Card c in chars) { if (g.GameEnded) return; g.DealDamage(c, 1, false, treachery.Name); }
            rt.Say("금속 파편: 조종하는 캐릭터 각각에게 피해 1점. 자석 카운터 1개.");
            g.W6PlaceMagnetCounter(1, treachery.Name);
        }
    }

    [CardHandler("32154", Trigger = CardTrigger.Boost)]
    public sealed class MetalShardsBoost : IBoostHandler
    {
        public void ResolveBoost(CardRuntime rt, Card boost, bool attackDealtDamage)
        {
            // 웨이브6 검수 C — 격파된 동료는 플레이 영역에서 이미 빠져 있어 누적 피해로는 판정할 수 없다.
            if (rt.Game.MtsAllyDefeatedThisActivation)
                rt.Game.W6PlaceMagnetCounter(1, boost.Name + " (부스트)");
        }
    }

    [CardHandler("32155", Trigger = CardTrigger.Treachery)]
    public sealed class MagneticMissileHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery)
        {
            Game g = rt.Game;
            var sentinels = g.Minions.Where(m => g.HasTrait(m, "Sentinel")).ToList();
            if (sentinels.Count > 0)
            {
                Card pick = sentinels.Count == 1 ? sentinels[0] : rt.PickCharacter(treachery.Name, sentinels, true);
                if (pick != null)
                {
                    rt.Say($"자기 미사일: 센티넬 하수인 {Josa.QEul(pick.Name)} 격파합니다.");
                    // 웨이브6 검수 C — '격파'는 피해가 아니다(강인함·님로드 상한으로 막히지 않는다).
                    g.DefeatMinion(pick);
                }
            }
            if (g.GameEnded || rt.Identity == null) return;
            int dmg = 5;
            var pool = new List<Card>(rt.Hand);
            if (pool.Count > 0)
            {
                var p = new ChoicePrompt
                {
                    Title = treachery.Name,
                    Message = "피해 5점을 받습니다. 손에서 카드 X장을 버려 그 피해 X점을 막을 수 있습니다.",
                    PreviewCode = "32155", CancelLabel = "그대로 받는다"
                };
                for (int i = 1; i <= Math.Min(pool.Count, 5); i++) p.Add($"카드 {i}장을 버려 피해 {i}점을 막는다");
                int r = rt.Choose(p);
                if (r >= 0)
                {
                    int n = Math.Min(pool.Count, r + 1);
                    // 웨이브6 검수 C — 버릴 카드는 플레이어가 고른다(손패 앞장부터 임의로 버리지 않는다).
                    int discarded = 0;
                    for (int i = 0; i < n && rt.Hand.Count > 0; i++)
                    {
                        Card drop = rt.Hand.Count == 1 ? rt.Hand[0]
                            : rt.PickCharacter($"{treachery.Name} — 버릴 카드 ({i + 1}/{n})", new List<Card>(rt.Hand));
                        if (drop == null) break;
                        g.DiscardFromHand(drop, treachery.Name);
                        discarded++;
                    }
                    dmg = Math.Max(0, 5 - discarded);
                }
            }
            if (dmg > 0)
            {
                rt.Say($"자기 미사일: 피해 {dmg}점.");
                rt.DealDamage(rt.Identity, dmg, treachery.Name);
            }
        }
    }

    [CardHandler("32156", Trigger = CardTrigger.SideSchemeDefeat)]
    public sealed class MagneticMayhemHandler : ISideSchemeDefeatHandler
    {
        public void OnSideSchemeDefeated(CardRuntime rt, Card scheme)
        {
            Game g = rt.Game;
            // 웨이브6 검수 C — 조우 덱 위 4장이다(DiscardTopCards는 플레이어 덱이라 쓰면 안 된다).
            var gone = new List<Card>();
            for (int i = 0; i < 4; i++)
            {
                Card top = g.TopEncounter();
                if (top == null) break;
                gone.Add(top);
                g.ToEncounterDiscard(top);
            }
            int n = gone.Count(c => g.HasTrait(c, "Magnetic"));
            rt.Say($"자기장 대혼란: 조우 덱 위 4장 중 [[자성]] 카드 {n}장 → 자석 카운터 {n}개.");
            if (n > 0) g.W6PlaceMagnetCounter(n, scheme.Name);
        }
    }

    [CardHandler("32157", Trigger = CardTrigger.SideSchemeEnter)]
    public sealed class MagneticallySealedHandler : ISideSchemeEnterHandler
    {
        public void OnSideSchemeEnter(CardRuntime rt, Card scheme)
        {
            if (!rt.IsRevealed) return;   // v3.15.8 — When Revealed 전용: 찾아서 놓기(put into play)에는 발동하지 않는다
            int allies = rt.Game.AllPlay.Count(c => c.Def != null && c.Def.Kind == CardType.Ally);   // 웨이브6 검수 C — 플레이 영역의 동료 전부
            if (allies <= 0) { rt.Say("자기 봉인: 플레이 영역에 동료가 없습니다."); return; }
            rt.Say($"자기 봉인: 동료 {allies}명 → 위협 {2 * allies} 추가.");
            rt.Game.PlaceThreat(scheme, 2 * allies, scheme.Name);
        }
    }

    [CardHandler("32157", Trigger = CardTrigger.Boost)]
    public sealed class MagneticallySealedBoost : IBoostHandler
    {
        public void ResolveBoost(CardRuntime rt, Card boost, bool attackDealtDamage)
        {
            foreach (Card c in rt.Play.Where(c => c.Def.Kind == CardType.Ally)) c.Exhausted = true;
            rt.Say("자기 봉인(부스트): 동료를 모두 소진합니다.");
        }
    }

    [CardHandler("32158", Trigger = CardTrigger.SideSchemeEnter)]
    public sealed class SeizedEnterHandler : ISideSchemeEnterHandler
    {
        /// <summary>웨이브6 확인 필요 4 — 덱이 모자라면 버린 더미를 섞어 채우고
        /// 뒷면 조우 카드 규칙을 적용한 뒤(다른 덱 소진 처리와 동일) 계속 놓는다.</summary>
        internal static int PlaceTopCardsFacedownUnderScheme(Game g, PlayerState p, Card scheme, int count)
        {
            int n = 0;
            while (n < count && !g.GameEnded)
            {
                if (p.Deck.Count == 0)
                {
                    bool refilled;
                    using (g.As(p)) refilled = g.RefillPlayerDeckIfEmpty();
                    if (!refilled || p.Deck.Count == 0) break;
                }
                Card c = p.Deck[0];
                p.Deck.RemoveAt(0);
                c.FaceDown = true;
                c.Zone = Zone.SetAside;
                c.Owner = p;   // 웨이브6 검수 C — 격파 시 소유자 버린 더미로 간다
                scheme.Attachments.Add(c);
                n++;
            }
            return n;
        }

        public void OnSideSchemeEnter(CardRuntime rt, Card scheme)
        {
            if (!rt.IsRevealed) return;   // v3.15.8 — When Revealed 전용: 찾아서 놓기(put into play)에는 발동하지 않는다
            Game g = rt.Game;
            foreach (PlayerState p in g.PlayersInPlayerOrder())
            {
                if (p.Defeated) continue;
                int n = PlaceTopCardsFacedownUnderScheme(g, p, scheme, 6);
                rt.Say($"포박!: {p.Label}의 덱 맨 위 {n}장을 이 음모 아래에 뒷면으로 놓습니다.");
            }
        }
    }

    [CardHandler("32158", Trigger = CardTrigger.SideSchemeDefeat)]
    public sealed class SeizedDefeatHandler : ISideSchemeDefeatHandler
    {
        public void OnSideSchemeDefeated(CardRuntime rt, Card scheme)
        {
            // 구간32 P3 — 격파한 플레이어에게 활성화한다. 조우 효과가 격파했으면
            //   격파한 플레이어가 없어 활성화하지 않는다.
            PlayerState defeater = rt.Game.LastSchemeDefeatCredit;
            if (defeater == null) { rt.Say("포박!: 격파한 플레이어가 없어 매그니토가 활성화하지 않습니다."); return; }
            rt.Say("포박!: 매그니토가 이 음모를 격파한 플레이어에게 활성화합니다.");
            using (rt.Game.As(defeater)) rt.Game.VillainActivation();
        }
    }

    // ─────────────────────────────────────────────── 아콜라이츠

    [CardHandler("32159", Trigger = CardTrigger.MinionDefeat)]
    public sealed class FabianCortezHandler : IMinionDefeatHandler
    {
        public void OnMinionDefeated(CardRuntime rt, Card minion)
        {
            // 구간32 P3 — 격파한 플레이어와 교전 상태로 놓는다. 격파한 플레이어가
            //   없으면(조우 효과 격파) 아무 일도 일어나지 않는다.
            PlayerState defeater = rt.Game.DefeatCreditOverride ?? rt.Game.LastMinionDefeatCredit;   // 핸들러 디스패치가 조우 효과 범위라 기록값을 쓴다
            if (defeater == null) { rt.Say("파비안 코르테스: 격파한 플레이어가 없어 아콜라이트를 놓지 않습니다."); return; }
            Card m = rt.Game.W6DiscardUntilTrait("Acolyte", defeater, minion.Name);
            if (m != null) using (rt.Game.As(defeater)) rt.Game.PutMinion(m, false);
        }
    }

    [CardHandler("32160", Trigger = CardTrigger.MinionDefeat)]
    public sealed class AmeliaVoghtHandler : IMinionDefeatHandler
    {
        public void OnMinionDefeated(CardRuntime rt, Card minion)
        {
            // 구간32 P3 — 격파한 플레이어를 혼란시킨다. 격파한 플레이어가 없으면 무효.
            PlayerState defeater = rt.Game.DefeatCreditOverride ?? rt.Game.LastMinionDefeatCredit;   // 핸들러 디스패치가 조우 효과 범위라 기록값을 쓴다
            if (defeater == null || defeater.Identity == null) { rt.Say("아멜리아 보그트: 격파한 플레이어가 없어 아무 일도 일어나지 않습니다."); return; }
            if (defeater.Identity.Confused)
            {
                rt.Say("아멜리아 보그트: 이미 혼란 상태라 메인 음모에 위협 2.");
                rt.Game.PlaceThreat(rt.MainScheme, 2, minion.Name);
            }
            else using (rt.Game.As(defeater)) rt.AddStatus(defeater.Identity, Status.Confused, "혼란");
        }
    }

    [CardHandler("32161", Trigger = CardTrigger.MinionDefeat)]
    public sealed class SenyakaHandler : IMinionDefeatHandler
    {
        public void OnMinionDefeated(CardRuntime rt, Card minion)
        {
            // 구간32 P3 — 격파한 플레이어를 기절시킨다. 격파한 플레이어가 없으면 무효.
            PlayerState defeater = rt.Game.DefeatCreditOverride ?? rt.Game.LastMinionDefeatCredit;   // 핸들러 디스패치가 조우 효과 범위라 기록값을 쓴다
            if (defeater == null || defeater.Identity == null) { rt.Say("세냐카: 격파한 플레이어가 없어 아무 일도 일어나지 않습니다."); return; }
            if (defeater.Identity.Stunned)
            {
                rt.Say("세냐카: 이미 기절 상태라 피해 3점.");
                using (rt.Game.As(defeater)) rt.DealDamage(defeater.Identity, 3, minion.Name);
            }
            else using (rt.Game.As(defeater)) rt.AddStatus(defeater.Identity, Status.Stunned, "기절");
        }
    }

    [CardHandler("32162", Trigger = CardTrigger.MinionDefeat)]
    public sealed class DelgadoHandler : IMinionDefeatHandler
    {
        public void OnMinionDefeated(CardRuntime rt, Card minion)
        {
            Game g = rt.Game;
            if (g.Villain == null) return;
            // 웨이브6 검수 C — 침착 대기 중인 기절·혼란 상태 카드(1장)도 함께 버린다.
            g.Villain.StunCards = 0;
            g.Villain.ConfuseCards = 0;
            g.Villain.Status &= ~(Status.Stunned | Status.Confused);
            rt.Say("델가도: 빌런의 기절·혼란을 버리고 뒷면 부스트 카드 1장을 줍니다.");
            g.MtsGiveFacedownBoost("델가도");
        }
    }

    [CardHandler("32163", Trigger = CardTrigger.MinionDefeat)]
    public sealed class UnuscioneHandler : IMinionDefeatHandler
    {
        public void OnMinionDefeated(CardRuntime rt, Card minion)
        {
            Game g = rt.Game;
            if (g.Villain == null) return;
            if (g.Villain.Tough)
            {
                rt.Say("우누스치오네: 빌런에게 이미 강인함이 있어 피해 4 회복.");
                g.Heal(g.Villain, 4);
            }
            else
            {
                rt.Say("우누스치오네: 빌런에게 강인함 상태 카드.");
                g.AddStatus(g.Villain, Status.Tough, "강인함");
            }
        }
    }

    [CardHandler("32164", Trigger = CardTrigger.Treachery)]
    public sealed class ZealForTheCauseHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery)
        {
            Game g = rt.Game;
            var acolytes = g.Minions.Where(m => m.EngagedWith == rt.Active && g.HasTrait(m, "Acolyte")).ToList();
            if (acolytes.Count == 0)
            {
                // 웨이브6 검수 C — 하수인(종류 무관)이 버려질 때까지 버린 뒤 그 하수인을 공개한다.
                rt.Say("대의를 위한 열정: 교전 중인 아콜라이트가 없어 하수인이 나올 때까지 버리고 공개합니다.");
                // 전수 검사 — 가드 60까지 재셔플해 다시 뒤지던 것을 공용
                // DiscardEncounterUntil(지금 덱 한 바퀴)로 교체한다.
                Card m = g.DiscardEncounterUntil(
                    c => c.Def.Kind == CardType.Minion, "대의를 위한 열정");
                if (m != null) g.RevealDealtEncounterCard(m, treachery.Name, rt.Active);
                return;
            }
            // 구간32 A3 — 해결 순서는 이 카드를 공개한 플레이어가 정한다.
            // 구간32 P3 — 그 능력의 "격파한 플레이어"는 이 플레이어로 본다.
            var remaining = new List<Card>(acolytes);
            while (remaining.Count > 0)
            {
                if (g.GameEnded) return;
                Card m = remaining.Count == 1 ? remaining[0]
                    : rt.PickCharacter("대의를 위한 열정 — 먼저 해결할 아콜라이트", remaining, true);
                if (m == null) m = remaining[0];
                remaining.Remove(m);
                rt.Say($"대의를 위한 열정: '{m.Name}'의 격파될 때 능력을 해결합니다.");
                PlayerState prev = g.DefeatCreditOverride;
                g.DefeatCreditOverride = rt.Active;
                try { CardSystem.TryMinionDefeat(g, m); }
                finally { g.DefeatCreditOverride = prev; }
            }
        }
    }

    [CardHandler("32165", Trigger = CardTrigger.SideSchemeEnter)]
    public sealed class TheAcolytesHandler : ISideSchemeEnterHandler
    {
        public void OnSideSchemeEnter(CardRuntime rt, Card scheme)
        {
            rt.Say("아콜라이츠: 각 [[아콜라이트]] 하수인은 경호를 얻습니다.");
        }
    }

    [CardHandler("32165", Trigger = CardTrigger.Boost)]
    public sealed class TheAcolytesBoost : IBoostHandler
    {
        public void ResolveBoost(CardRuntime rt, Card boost, bool attackDealtDamage)
        {
            Game g = rt.Game;
            var acolytes = g.EncounterDiscard.Where(c => c.Def != null && c.Def.Kind == CardType.Minion && g.HasTrait(c, "Acolyte")).ToList();
            foreach (Card c in acolytes)
            {
                g.EncounterDiscard.Remove(c);
                c.Zone = Zone.EncounterDeck;
                g.EncounterDeck.Add(c);
            }
            g.Shuffle(g.EncounterDeck);
            rt.Say($"아콜라이츠(부스트): 버린 더미의 아콜라이트 {acolytes.Count}명을 조우 덱에 섞습니다.");
        }
    }

    // ─────────────────────────────────────────────── 미래의 과거

    [CardHandler("32168", Trigger = CardTrigger.SideSchemeDefeat)]
    public sealed class NimrodsPortalHandler : ISideSchemeDefeatHandler
    {
        public void OnSideSchemeDefeated(CardRuntime rt, Card scheme)
        {
            Game g = rt.Game;
            // 웨이브6 검수 C — 플레이어 순서(선 플레이어부터)로 해결한다.
            foreach (PlayerState p in g.LivingPlayersFromFirst())
            {
                using (g.As(p))
                {
                    int icons = g.DiscardTopBoostIcons(2, scheme.Name);   // 구간14 재검수 A
                    if (icons > 0)
                    {
                        rt.Say($"{p.Label}: 부스트 아이콘 {icons}개 → 간접 피해 {icons}.");
                        g.AssignDamage(icons, scheme.Name);
                    }
                }
                if (g.GameEnded) return;
            }
        }
    }

    [CardHandler("32169", Trigger = CardTrigger.SideSchemeEnter)]
    public sealed class BastionsMachinationsHandler : ISideSchemeEnterHandler
    {
        public void OnSideSchemeEnter(CardRuntime rt, Card scheme)
        {
            if (!rt.IsRevealed) return;   // v3.15.8 — When Revealed 전용: 찾아서 놓기(put into play)에는 발동하지 않는다
            Game g = rt.Game;
            foreach (PlayerState p in g.PlayersInPlayerOrder())
            {
                if (p.Defeated) continue;
                // 웨이브6 확인 필요 4 — 포박!(32158)과 동일하게 덱 소진 시 재섞기+뒷면 조우 카드.
                int n = SeizedEnterHandler.PlaceTopCardsFacedownUnderScheme(g, p, scheme, 9);
                rt.Say($"바스티온의 계략: {p.Label}의 덱 맨 위 {n}장을 이 음모 아래에 뒷면으로 놓습니다.");
            }
        }
    }

    [CardHandler("32170", Trigger = CardTrigger.Attach)]
    public sealed class NanoSentinelTechHandler : IAttachHandler
    {
        public bool Attach(CardRuntime rt, Card attachment)
        {
            Game g = rt.Game;
            string nemesis = rt.Active != null && rt.Active.HeroDeck != null ? rt.Active.HeroDeck.NemesisMinion : "";
            if (string.IsNullOrEmpty(nemesis)) nemesis = g.HeroDeck != null ? g.HeroDeck.NemesisMinion : "";
            Card target = g.SetAside.FirstOrDefault(c => c.Def != null && c.Def.Code == nemesis)
                          ?? g.EncounterDeck.FirstOrDefault(c => c.Def != null && c.Def.Code == nemesis)
                          ?? g.EncounterDiscard.FirstOrDefault(c => c.Def != null && c.Def.Code == nemesis);
            if (target == null) { rt.Say("나노 센티넬 기술: 숙적 하수인을 찾지 못해 이 카드를 버립니다."); if (!string.IsNullOrEmpty(nemesis)) g.Shuffle(g.EncounterDeck); g.ToEncounterDiscard(attachment); return true; }   // v3.15.18 — 32170 탐색(RRG p.39) · 웨이브6 검수 C
            g.SetAside.Remove(target);
            g.EncounterDeck.Remove(target);
            g.EncounterDiscard.Remove(target);
            g.PutMinion(target, false);   // v3.15.8 — put it into play
            attachment.Zone = Zone.Play;
            attachment.Host = target;
            target.Attachments.Add(attachment);
            target.MaxHp += 4;
            g.Shuffle(g.EncounterDeck);   // v3.15.18 — 32170 탐색(RRG p.39)
            rt.Say($"나노 센티넬 기술: 숙적 {Josa.QEul(target.Name)} 교전 상태로 놓고 붙입니다.");
            return true;
        }
    }

    [CardHandler("32167", Trigger = CardTrigger.Boost)]
    public sealed class BastionBoost : IBoostHandler
    {
        public void ResolveBoost(CardRuntime rt, Card boost, bool attackDealtDamage)
        {
            rt.Say("바스티온(부스트): 이 카드를 뒷면 조우 카드로 줍니다.");
            boost.Zone = Zone.SetAside;   // 웨이브6 검수 C — Hand면 부스트 정리에서 버려진다
            boost.FaceDown = true;
            rt.Game.W97DealFacedownEncounter(rt.Active, boost);
        }
    }

    // ─────────────────────────────────────────────── 캠페인 조우 카드

    [CardHandler("32171a", Trigger = CardTrigger.SideSchemeDefeat)]
    public sealed class FrightenedPoliceHandler : ISideSchemeDefeatHandler
    {
        public void OnSideSchemeDefeated(CardRuntime rt, Card scheme) => rt.Game.W6CampaignSideSchemeDefeated(scheme);
    }

    [CardHandler("32172a", Trigger = CardTrigger.SideSchemeDefeat)]
    public sealed class EnemyOfMyEnemyHandler : ISideSchemeDefeatHandler
    {
        public void OnSideSchemeDefeated(CardRuntime rt, Card scheme) => rt.Game.W6CampaignSideSchemeDefeated(scheme);
    }

    [CardHandler("32173a", Trigger = CardTrigger.SideSchemeDefeat)]
    public sealed class FindThePrisonersHandler : ISideSchemeDefeatHandler
    {
        public void OnSideSchemeDefeated(CardRuntime rt, Card scheme) => rt.Game.W6CampaignSideSchemeDefeated(scheme);
    }

    [CardHandler("32174a", Trigger = CardTrigger.SideSchemeDefeat)]
    public sealed class SurpriseAttackHandler : ISideSchemeDefeatHandler
    {
        public void OnSideSchemeDefeated(CardRuntime rt, Card scheme) => rt.Game.W6CampaignSideSchemeDefeated(scheme);
    }

    [CardHandler("32175a", Trigger = CardTrigger.SideSchemeDefeat)]
    public sealed class MagnetosFortressHandler : ISideSchemeDefeatHandler
    {
        public void OnSideSchemeDefeated(CardRuntime rt, Card scheme) => rt.Game.W6CampaignSideSchemeDefeated(scheme);
    }

    [CardHandler("32171b", Trigger = CardTrigger.Activate)]
    public sealed class MetroPdHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card)
        {
            if (card.Exhausted) { rt.Say("메트로 경찰국은 이미 소진되었습니다."); return; }
            var p = new ChoicePrompt
            {
                Title = card.Name,
                Message = "적 하나에게 피해 1점을 주거나, 음모 하나에서 위협 1을 제거합니다.",
                PreviewCode = "32171b", CancelLabel = "넘어간다"
            };
            p.Add("적에게 피해 1점");
            p.Add("음모에서 위협 1 제거");
            int r = rt.Choose(p);
            if (r < 0) return;
            // 웨이브6 검수 D — 대상을 먼저 고른다. 전에는 소진부터 해서 대상 선택을
            // 취소하거나 대상이 없으면 소진만 낭비됐다.
            if (r == 0)
            {
                Card enemy = rt.PickEnemy(card.Name, true, true, true);
                if (enemy == null) return;
                card.Exhausted = true;
                rt.Say($"메트로 경찰국: {enemy.Name}에게 피해 1점.");
                rt.DealDamage(enemy, 1, card.Name);
            }
            else
            {
                Card scheme = rt.PickSchemeForThreatRemoval(1);
                if (scheme == null) return;
                card.Exhausted = true;
                rt.RemoveThreat(scheme, 1, card.Name, ThreatRemovalSource.Direct);
            }
        }
    }

    [CardHandler("32173b", Trigger = CardTrigger.Activate)]
    public sealed class RescueCaptivesHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card)
        {
            // 웨이브6 검수 D — "After you defeat a [[Sentinel]] minion" 반응이라 클릭 발동은 막는다.
            // 실제 제안은 센티넬 하수인 격파 뒤 W6OfferRescueCaptives가 맡는다(어느 플레이어든 격파자 본인).
        }
    }

    [CardHandler("32174b", Trigger = CardTrigger.Activate)]
    public sealed class ReactiveDefenseHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card)
        {
            Game g = rt.Game;
            if (rt.Form != Form.AlterEgo) { rt.Say("반응 방어는 일상 행동입니다."); return; }
            // 웨이브6 검수 D — [energy][mental][physical] 각 1개다. 전에는 아무 자원 3개나 받았다.
            if (!g.W6PayMix("emp", card.Name)) return;
            foreach (Card e in g.Enemies.ToList())
            {
                if (g.GameEnded) break;
                g.DealDamage(e, 5, false, card.Name);
            }
            rt.Say("반응 방어: 플레이 영역의 적 각각에게 피해 5점. 이 카드를 게임에서 제거합니다.");
            rt.Play.Remove(card);
            card.Zone = Zone.Removed;   // 웨이브6 검수 D — 게임에서 제거(승리 영역 아님)
        }
    }

    [CardHandler("32175b", Trigger = CardTrigger.Attach)]
    public sealed class MagnetosPowerAttach : IAttachHandler
    {
        public bool Attach(CardRuntime rt, Card attachment) => MagnetosHelmetAttach.AttachToVillainDefault(rt, attachment);
    }
}
