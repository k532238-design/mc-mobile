using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine.Cards;

namespace MarvelChampionsPC.Engine.Cards.Handlers
{
    // ══════════════════════════════════════════════════════════════════════
    // v3.4 (Wave 5 3/3) — 영웅 팩 동봉 모듈러 4종
    //   아르마딜로(28028~28032) · 즈작스(29036~29040)
    //   인헤리터(30030~30038) · 아이언 스파이더의 시니스터 식스(31030~31037)
    // ══════════════════════════════════════════════════════════════════════

    // ─────────────────────────────────────────────── 아르마딜로

    /// <summary>아르마딜로(28029) — 등장: 강인함, 강인함을 여러 장 가질 수 있다.</summary>
    [CardHandler("28029", Trigger = CardTrigger.MinionEnter, Pack = "armadillo")]
    public sealed class ArmadilloEnterHandler : IMinionEnterHandler
    {
        public void OnMinionEnter(CardRuntime rt, Card minion)
        {
            if (!minion.Tough) rt.AddStatus(minion, Status.Tough, "강인함");
            // 웨이브5 재검사 — PutMinion의 강인함 인쇄 처리는 Status 플래그만 세우고
            // ToughCards는 0으로 남긴다. 그대로 두면 다음 강인함이 ToughCards를 0→1로
            // 올려 총 2장이 1장으로 붕괴하므로, 등장 강인함을 1장으로 정규화한다.
            if (minion.Tough && minion.ToughCards < 1) minion.ToughCards = 1;
            rt.Say("아르마딜로: 강인함 상태 카드를 원하는 만큼 가질 수 있습니다.");
        }
    }

    /// <summary>굴러라, 굴러!(28030) — 아르마딜로에게 장착(없으면 찾아서 교전).</summary>
    [CardHandler("28030", Trigger = CardTrigger.Attach, Pack = "armadillo")]
    public sealed class RollRollHandler : IAttachHandler
    {
        public bool Attach(CardRuntime rt, Card attachment)
        {
            Game g = rt.Game;
            Card host = g.Minions.FirstOrDefault(m => m.Def.Code == "28029");
            if (host == null)
            {
                host = g.W5FPutMinionFromEncounter("28029", g.Active, "굴러라, 굴러!");
                // 웨이브5 재검사 — 찾지 못하면(게임에서 제거·뒷면 조우 카드 등) 장착할 수
                // 없으므로 버린다. false를 돌려주면 기본 경로가 빌런에게 붙여 공격 +2를 준다.
                if (host == null)
                {
                    rt.Say("굴러라, 굴러!: 아르마딜로를 찾지 못해 이 카드를 버립니다.");
                    g.ToEncounterDiscard(attachment);
                    rt.Refresh();
                    return true;
                }
            }
            attachment.Zone = Zone.Play;
            attachment.Host = host;
            host.Attachments.Add(attachment);
            rt.Say("굴러라, 굴러!: 아르마딜로에게 장착합니다. (강인함 동안 방어 불가)");
            rt.Refresh();
            return true;
        }
    }

    /// <summary>강하고 거친(28031) — 일상: 강인함 적 암약 / 히어로: 강인함 적 공격, 없으면 쇄도.</summary>
    [CardHandler("28031", Trigger = CardTrigger.Treachery, Pack = "armadillo")]
    public sealed class RoughAndToughHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery)
        {
            Game g = rt.Game;
            int n = 0;
            // 웨이브5 재검사 — 강인함 적 집합은 해결 시작 시점에 확정한다(활성화 도중
            // 강인함을 얻은 적은 포함되지 않는다). 암약도 정식 활성화 경로를 써야
            // 부스트 카드·혼란 취소·암약 보정·활성화 뒤 강제 반응(아르마딜로)이 적용된다.
            // 전에는 암약이 PlaceThreat 직행이라 이 전부가 빠졌고, 하수인 공격은
            // MinionAttack 직접 호출이라 활성화 뒤 반응이 발동하지 않았다.
            foreach (Card e in g.Enemies.Where(x => x != null && x.Tough).ToList())
            {
                if (g.GameEnded) break;
                if (e == g.Villain)
                {
                    // 기절/혼란으로 취소/대체된 활성화는 활성화한 것으로 세지
                    // 않는다(생명력 흡수 46031과 같은 판정, 2026-12-13).
                    if (rt.Form == Form.Hero)
                    {
                        rt.Say($"{Josa.Iga(e.Name)} 공격합니다. (강인함)");
                        g.VillainAttacks("강하고 거친");
                        if (g.LastVillainAttackMade) n++;
                    }
                    else
                    {
                        bool confused = e.Confused;
                        rt.Say($"{Josa.Iga(e.Name)} 암약합니다. (강인함)");
                        g.VillainScheming("강하고 거친");
                        if (!confused) n++;
                    }
                }
                else if (g.Minions.Contains(e))
                {
                    // 활성화할 수 없는(정신 마비 34008) 하수인은 활성화하지
                    // 않으므로 쇄도 판정에도 세지 않는다(합동 작전 24069와 같은 처리).
                    // 소진한 하수인은 카드 효과 활성화를 한다(2026-12-24 결정).
                    // 기절·혼란·완전 동결 등으로 취소/대체된 활성화도 세지 않는다.
                    if (g.W63CannotActivate(e)) continue;
                    rt.Say(rt.Form == Form.Hero
                        ? $"{Josa.Iga(e.Name)} 공격합니다. (강인함)"
                        : $"{Josa.Iga(e.Name)} 암약합니다. (강인함)");
                    // MinionActivation이 형태에 따라 공격/암약을 가르고, 활성화 뒤
                    // 강제 반응(아르마딜로 강인함·일렉트로)까지 처리한다.
                    g.SmMinionActivationProceeded = false;
                    g.MinionActivation(e);
                    if (g.SmMinionActivationProceeded) n++;
                }
                // 빌런이 여럿인 시나리오의 비활성 빌런은 활성화 경로가 없어 세지 않는다(한계).
            }
            if (n == 0 && !g.GameEnded) g.Surge("강하고 거친");
            rt.Refresh();
        }
    }

    /// <summary>버텨 내기(28032) — 아르마딜로와 빌런에게 강인함. 1장 이하면 쇄도.</summary>
    [CardHandler("28032", Trigger = CardTrigger.Treachery, Pack = "armadillo")]
    public sealed class ToughItOutHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery)
        {
            Game g = rt.Game;
            int n = 0;
            // 웨이브5 재검사 — 아르마딜로는 강인함을 원하는 만큼 가질 수 있어 이미
            // 강인함이어도 1장을 더 받는다(전에는 건너뛰어 쇄도 판정까지 틀렸다).
            // 실제로 준 장수는 전후 차이로 센다(본문 무효 등으로 못 받으면 세지 않는다).
            Card arm = g.Minions.FirstOrDefault(m => m.Def.Code == "28029");
            if (arm != null)
            {
                if (arm.Tough && arm.ToughCards < 1) arm.ToughCards = 1;   // 플래그만 있는 등장 강인함 정규화
                int before = arm.Tough ? Math.Max(1, arm.ToughCards) : 0;
                rt.AddStatus(arm, Status.Tough, "강인함");
                int after = arm.Tough ? Math.Max(1, arm.ToughCards) : 0;
                if (after > before) n++;
            }
            if (g.Villain != null && !g.Villain.Tough) { rt.AddStatus(g.Villain, Status.Tough, "강인함"); n++; }
            rt.Say($"버텨 내기: 강인함 상태 카드 {n}장을 줍니다.");
            if (n <= 1) g.Surge("버텨 내기");
            rt.Refresh();
        }
    }

    // ─────────────────────────────────────────────── 즈작스

    /// <summary>피드백 루프(29036) — 등장: 각 플레이어의 [energy] 자원 총수만큼 위협.</summary>
    [CardHandler("29036", Trigger = CardTrigger.SideSchemeEnter, Pack = "zzzax")]
    public sealed class FeedbackLoopHandler : ISideSchemeEnterHandler
    {
        public void OnSideSchemeEnter(CardRuntime rt, Card scheme)
        {
            if (!rt.IsRevealed) return;   // v3.15.8 — When Revealed 전용: 찾아서 놓기(put into play)에는 발동하지 않는다
            Game g = rt.Game;
            if (g.IsTextBlanked(scheme)) return;   // 구간28 근사1 — 본문 무효면 위협을 놓지 않는다
            foreach (PlayerState p in g.PlayersInPlayerOrder())
            {
                if (p.Defeated || g.GameEnded) continue;
                using (g.As(p))
                {
                    int n = g.W5FHandEnergyCount() + g.W5FEnergyResourceCount(p);
                    if (n <= 0) continue;
                    rt.Say($"피드백 루프: {p.Label}의 [energy] 자원 {n}개만큼 위협을 놓습니다.");
                    g.PlaceThreat(scheme, n, "피드백 루프");
                }
            }
        }
    }

    /// <summary>즈작스(29037) — 등장: 교전 플레이어의 [energy]만큼 공격·체력 +X.</summary>
    [CardHandler("29037", Trigger = CardTrigger.MinionEnter, Pack = "zzzax")]
    public sealed class ZzzaxEnterHandler : IMinionEnterHandler
    {
        public void OnMinionEnter(CardRuntime rt, Card minion)
        {
            int x = rt.Game.W5FEnergyResourceCount(minion.EngagedWith ?? rt.Active);
            rt.Say($"즈작스: 교전 플레이어의 [energy] 자원 {x}개만큼 공격·체력 +{x}");
            rt.Game.W5FRefreshEnemyHp();
        }
    }

    /// <summary>사이보그 기술(29031) ★부스트 — 이 카드를 자신에게 뒷면 조우 카드로 준다. (구간28 확정5)</summary>
    [CardHandler("29031", Trigger = CardTrigger.Boost, Pack = "zzzax")]
    public sealed class CyberneticEnhancementsBoostHandler : IBoostHandler
    {
        public void ResolveBoost(CardRuntime rt, Card boost, bool attackDealtDamage)
        {
            rt.Say("사이보그 기술(부스트): 이 카드를 자신에게 뒷면 조우 카드로 줍니다.");
            boost.Zone = Zone.SetAside;   // 부스트 정리에서 버려지지 않게
            boost.FaceDown = true;
            if (!rt.Active.FacedownEncounters.Contains(boost)) rt.Game.W97DealFacedownEncounter(rt.Active, boost);
        }
    }

    /// <summary>즈작스(29037) ★부스트 — 손에 [energy] 2개 이상이면 교전 상태로 놓는다. (구간28 확정5)</summary>
    [CardHandler("29037", Trigger = CardTrigger.Boost, Pack = "zzzax")]
    public sealed class ZzzaxBoostHandler : IBoostHandler
    {
        public void ResolveBoost(CardRuntime rt, Card boost, bool attackDealtDamage)
        {
            Game g = rt.Game;
            int n = g.W5FHandEnergyCount();
            if (n < 2)
            {
                rt.Say($"즈작스(부스트): 손의 [energy] 자원이 {n}개라 플레이 영역에 놓지 않습니다.");
                return;
            }
            rt.Say($"즈작스(부스트): 손의 [energy] 자원이 {n}개 — 즈작스를 교전 상태로 플레이 영역에 놓습니다.");
            g.PutMinion(boost, false);
        }
    }

    /// <summary>통제 불능(29038) — 아이덴티티에 장착, 손패 기본 자원을 [energy]로, 히어로 행동으로 버린다.</summary>
    [CardHandler("29038", Trigger = CardTrigger.Attach, Pack = "zzzax")]
    public sealed class ShortCircuitHandler : IAttachHandler
    {
        public bool Attach(CardRuntime rt, Card attachment)
        {
            attachment.Zone = Zone.Play;
            attachment.Host = rt.Identity;
            rt.Identity.Attachments.Add(attachment);
            rt.Say("통제 불능: 당신의 아이덴티티에게 장착합니다. (손패의 기본 자원을 [energy]로 취급)");
            rt.Refresh();
            return true;
        }
    }

    [CardHandler("29038", Trigger = CardTrigger.Activate, Pack = "zzzax")]
    public sealed class ShortCircuitActivateHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card)
        {
            ShortCircuitActivateHandlerCommon.Activate(rt, card, "통제 불능");
        }
    }

    /// <summary>공중 정전기(29039) — 환경: 빌런 페이즈 시작 간접 피해 / 히어로 행동으로 버린다.</summary>
    [CardHandler("29039", Trigger = CardTrigger.Activate, Pack = "zzzax")]
    public sealed class StaticElectricityHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card)
        {
            ShortCircuitActivateHandlerCommon.Activate(rt, card, "공중 정전기");
        }
    }

    /// <summary>찌직!(29040) — 손패 [energy] 총수만큼 간접 피해, 1점 이하면 쇄도.</summary>
    [CardHandler("29040", Trigger = CardTrigger.Treachery, Pack = "zzzax")]
    public sealed class ZapHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery)
        {
            Game g = rt.Game;
            int x = g.W5FHandEnergyCount();
            rt.Say($"찌직!: 손패의 [energy] 자원 {x}개만큼 간접 피해");
            int before = rt.Identity.Damage;
            if (x > 0) g.AssignDamage(x, "찌직!");
            int taken = rt.Identity.Damage - before;
            if (taken <= 1) g.Surge("찌직!");
            rt.Refresh();
        }
    }

    internal static class ShortCircuitActivateHandlerCommon
    {
        public static void Activate(CardRuntime rt, Card card, string name)
        {
            Game g = rt.Game;
            if (rt.Form != Form.Hero) { rt.Say(name + ": 히어로 행동으로만 버릴 수 있습니다."); rt.Sound(SoundKind.Deny); return; }
            // 구간28 판단4 — "a card you control"이라 장착물도 후보다. 손패 치환(통제 불능)은
            //   손 카드만 바꾸므로 조종 카드 후보를 넓히지 않는다.
            var cand = new List<Card>();
            foreach (Card c in rt.Play)
            {
                if (c.Def.Res.Contains("energy") && !c.Def.Permanent) cand.Add(c);
                foreach (Card a in c.Attachments)
                    if (a.Def.Res.Contains("energy") && !a.Def.Permanent) cand.Add(a);
            }
            if (rt.Identity != null)
                foreach (Card a in rt.Identity.Attachments)
                    if (a.Def.Res.Contains("energy") && !a.Def.Permanent) cand.Add(a);
            var p = new ChoicePrompt { Title = name, PreviewCode = card.Def.Code, CancelLabel = "간접 피해 2를 받는다" };
            foreach (Card c in cand) p.Add(Josa.Eul(c.Name) + " 버린다", c);
            int i = rt.Choose(p);
            if (i >= 0 && i < p.Options.Count && cand.Count > 0)
                g.DiscardFromPlay((Card)p.Options[i].Tag, name);
            else
            {
                rt.Say(name + ": 간접 피해 2점을 받습니다.");
                g.AssignDamage(2, name);
                if (g.GameEnded) return;
            }
            g.DiscardFromPlay(card, name);
            rt.Refresh();
        }
    }

    // ─────────────────────────────────────────────── 인헤리터

    /// <summary>거미 토템 사냥(30030) — 빌런 페이즈 시작 효과는 Wave5Final.cs.</summary>
    [CardHandler("30030", Trigger = CardTrigger.SideSchemeEnter, Pack = "inheritors")]
    public sealed class WebTotemHuntHandler : ISideSchemeEnterHandler
    {
        public void OnSideSchemeEnter(CardRuntime rt, Card scheme)
        {
            rt.Say("거미 토템 사냥: 빌런 페이즈가 시작될 때 조우 덱 위 3장을 버려 [[인헤리터]] 하수인을 교전시킵니다.");
        }
    }

    [CardHandler("30031", Trigger = CardTrigger.MinionEnter, Pack = "inheritors")]
    public sealed class BoraHandler : IMinionEnterHandler
    {
        public void OnMinionEnter(CardRuntime rt, Card minion)
        {
            rt.Say("보라: [[인헤리터]] 하수인 각각은 가속 아이콘을 얻습니다.");
            if (rt.IsRevealed && rt.Game.W5FWebWarriorInPlay())   // v3.15.8 — When Revealed 부분만
            {
                rt.Say("보라: [[웹 워리어]] 캐릭터가 있어 음모 각각에 위협 1을 놓습니다.");
                rt.Game.PlaceThreat(rt.Game.MainScheme, 1, "보라");
                foreach (Card s in rt.Game.SideSchemes.ToList()) { if (rt.GameEnded) break; rt.Game.PlaceThreat(s, 1, "보라"); }
            }
        }
    }

    [CardHandler("30032", Trigger = CardTrigger.MinionEnter, Pack = "inheritors")]
    public sealed class BriggsHandler : IMinionEnterHandler
    {
        public void OnMinionEnter(CardRuntime rt, Card minion)
        {
            rt.Say("브릭스: [[인헤리터]] 하수인 각각은 순찰을 얻습니다.");
            if (rt.IsRevealed && rt.Game.W5FWebWarriorInPlay())   // v3.15.8 — When Revealed 부분만
            {
                rt.Say("브릭스: 메인 음모에 위협 2를 놓습니다.");
                rt.Game.PlaceThreat(rt.Game.MainScheme, 2, "브릭스");
            }
        }
    }

    [CardHandler("30033", Trigger = CardTrigger.MinionEnter, Pack = "inheritors")]
    public sealed class DaemosHandler : IMinionEnterHandler
    {
        public void OnMinionEnter(CardRuntime rt, Card minion)
        {
            rt.Say("데이모스: [[인헤리터]] 하수인 각각은 완강을 얻습니다.");
            if (rt.IsRevealed && rt.Game.W5FWebWarriorInPlay())   // v3.15.8 — When Revealed 부분만
            {
                var chars = new List<Card> { rt.Identity };
                chars.AddRange(rt.Play.Where(c => c.Def.Kind == CardType.Ally));
                Card t = chars.Count == 1 ? chars[0] : rt.PickCharacter("데이모스 — 기절시킬 캐릭터", chars, true);
                if (t != null) { rt.AddStatus(t, Status.Stunned, "기절"); rt.Say($"데이모스: {Josa.Eul(t.Name)} 기절시킵니다."); }
            }
        }
    }

    [CardHandler("30034", Trigger = CardTrigger.MinionEnter, Pack = "inheritors")]
    public sealed class JennixHandler : IMinionEnterHandler
    {
        public void OnMinionEnter(CardRuntime rt, Card minion)
        {
            rt.Say("제닉스: [[인헤리터]] 하수인 각각은 경호를 얻습니다.");
            if (rt.IsRevealed && rt.Game.W5FWebWarriorInPlay() && !minion.Tough)   // v3.15.8 — When Revealed 부분만
            {
                rt.AddStatus(minion, Status.Tough, "강인함");
                rt.Say("제닉스: 강인함 상태 카드를 얻습니다.");
            }
        }
    }

    [CardHandler("30035", Trigger = CardTrigger.MinionEnter, Pack = "inheritors")]
    public sealed class KarnHandler : IMinionEnterHandler
    {
        public void OnMinionEnter(CardRuntime rt, Card minion)
        {
            rt.Say("카른: [[인헤리터]] 하수인의 공격은 압살과 관통을 얻습니다.");
            if (rt.IsRevealed && rt.Game.W5FWebWarriorInPlay())   // v3.15.8 — When Revealed 부분만
            {
                // 웨이브5 재검사 — 장착된 업그레이드도 "조종하는 업그레이드"에 포함한다.
                var cand = rt.Play.Where(c => !c.Def.Permanent && (c.Def.Kind == CardType.Upgrade || c.Def.Kind == CardType.Support)).ToList(); // 영속 제외
                cand.AddRange(rt.Identity.Attachments.Where(a => a.Def.Kind == CardType.Upgrade && !a.Def.Permanent));
                foreach (Card ally in rt.Play.Where(c => c.Def.Kind == CardType.Ally).ToList())
                    cand.AddRange(ally.Attachments.Where(a => a.Def.Kind == CardType.Upgrade && !a.Def.Permanent));
                if (cand.Count > 0)
                {
                    Card t = cand.Count == 1 ? cand[0] : rt.PickCharacter("카른 — 버릴 업그레이드/서포트", cand, true);
                    if (t != null) { rt.Game.DiscardFromPlay(t, "카른"); rt.Say($"카른: {Josa.QEul(t.Name)} 버립니다."); }
                }
            }
        }
    }

    [CardHandler("30036", Trigger = CardTrigger.MinionEnter, Pack = "inheritors")]
    public sealed class MolunHandler : IMinionEnterHandler
    {
        public void OnMinionEnter(CardRuntime rt, Card minion)
        {
            rt.Say("몰룬: [[인헤리터]] 하수인 각각은 공격 +1을 받습니다.");
            if (rt.IsRevealed && rt.Game.W5FWebWarriorInPlay())   // v3.15.8 — When Revealed 부분만
            {
                rt.Say("몰룬: 피해 2점을 받습니다.");
                rt.DealDamage(rt.Identity, 2, "몰룬", true);
            }
        }
    }

    [CardHandler("30037", Trigger = CardTrigger.MinionEnter, Pack = "inheritors")]
    public sealed class SolusHandler : IMinionEnterHandler
    {
        public void OnMinionEnter(CardRuntime rt, Card minion)
        {
            rt.Say("솔루스: [[인헤리터]] 하수인 각각은 악당을 얻습니다.");
            if (rt.IsRevealed && rt.Game.W5FWebWarriorInPlay())   // v3.15.8 — When Revealed 부분만
            {
                Card b = rt.Game.TopEncounter();
                if (b != null)
                {
                    b.Zone = Zone.SetAside;
                    b.FaceDown = true;
                    // 웨이브5 구간 C — 장착물이 아니라 뒷면 부스트 보관소에 넣는다. 활성화 때
                    // DrawBoostCards가 악당 부스트와 함께 공개·합산한다(총 2장). 뒷면이므로
                    // 로그에 카드 이름을 남기지 않는다.
                    minion.FacedownBoosts.Add(b);
                    b.Host = minion;
                    rt.Say("솔루스: 뒷면 부스트 카드 1장을 줍니다.");
                }
            }
        }
    }

    [CardHandler("30038", Trigger = CardTrigger.MinionEnter, Pack = "inheritors")]
    public sealed class VernaHandler : IMinionEnterHandler
    {
        public void OnMinionEnter(CardRuntime rt, Card minion)
        {
            rt.Say("베르나: [[인헤리터]] 하수인 각각은 보복 1을 얻습니다.");
            if (rt.IsRevealed && rt.Game.W5FWebWarriorInPlay())   // v3.15.8 — When Revealed 부분만
            {
                rt.Say("베르나: 조종하는 캐릭터 각각에게 피해 1점.");
                var chars = new List<Card> { rt.Identity };
                chars.AddRange(rt.Play.Where(c => c.Def.Kind == CardType.Ally).ToList());
                foreach (Card c in chars)
                {
                    if (rt.GameEnded) break;
                    rt.DealDamage(c, 1, "베르나", true);
                }
            }
        }
    }

    // ─────────────────────────────────────────────── 아이언 스파이더의 시니스터 식스

    /// <summary>대규모 절도(31030) — 범죄자 하수인이 있으면 위협을 제거할 수 없다.</summary>
    [CardHandler("31030", Trigger = CardTrigger.SideSchemeEnter, Pack = "ironspider_sinister")]
    public sealed class GrandLarcenyHandler : ISideSchemeEnterHandler
    {
        public void OnSideSchemeEnter(CardRuntime rt, Card scheme)
        {
            rt.Say("대규모 절도: [[범죄자]] 하수인이 플레이 영역에 있는 동안 이 음모에서는 위협을 제거할 수 없습니다.");
        }
    }

    [CardHandler("31031", Trigger = CardTrigger.MinionEnter, Pack = "ironspider_sinister")]
    public sealed class BombshellMinionHandler : IMinionEnterHandler
    {
        public void OnMinionEnter(CardRuntime rt, Card minion)
        {
            rt.Say("폭탄: 공격 피해를 공격받은 플레이어의 캐릭터 각각에게 최대한 균등하게 나눕니다.");
        }
    }

    [CardHandler("31032", Trigger = CardTrigger.MinionEnter, Pack = "ironspider_sinister")]
    public sealed class ElectroHandler : IMinionEnterHandler
    {
        public void OnMinionEnter(CardRuntime rt, Card minion)
        {
            // 구간29 E6 — 교전 장착은 Encounter.PutMinion의 W5FElectroEngage가 맡는다.
            // 여기서 또 장착하면 등장 때 두 번 장착된다.
            rt.Say("일렉트로: 장착된 [energy] 자원 1개마다 체력 +1, 교전하거나 활성화한 뒤 손의 [energy] 카드 1장을 장착합니다.");
        }
    }

    [CardHandler("31033", Trigger = CardTrigger.MinionEnter, Pack = "ironspider_sinister")]
    public sealed class HobgoblinHandler : IMinionEnterHandler
    {
        public void OnMinionEnter(CardRuntime rt, Card minion)
        {
            rt.Say("홉고블린: 공격하려 할 때 대신 조우 덱 맨 위에서 공격 수치만큼 버리고, 부스트 아이콘만큼 간접 피해를 받습니다.");
        }
    }

    [CardHandler("31034", Trigger = CardTrigger.MinionEnter, Pack = "ironspider_sinister")]
    public sealed class IronSpiderHandler : IMinionEnterHandler
    {
        public void OnMinionEnter(CardRuntime rt, Card minion)
        {
            rt.Say("아이언 스파이더: 경호·순찰·보복 1·강인함. 공격은 압살을 얻습니다.");
        }
    }

    [CardHandler("31035", Trigger = CardTrigger.MinionEnter, Pack = "ironspider_sinister")]
    public sealed class SandmanMinionHandler : IMinionEnterHandler
    {
        public void OnMinionEnter(CardRuntime rt, Card minion)
        {
            rt.Say("샌드맨: 공격에서 피해를 받은 뒤 조우 덱 맨 위 7장을 버립니다.");
        }
    }

    /// <summary>스팟(31036) — 초과 피해 없이 격파되면 조우 덱에 섞는다.</summary>
    [CardHandler("31036", Trigger = CardTrigger.MinionDefeat, Pack = "ironspider_sinister")]
    public sealed class SpotHandler : IMinionDefeatHandler
    {
        public void OnMinionDefeated(CardRuntime rt, Card minion)
        {
            Game g = rt.Game;
            // 구간29 E5 — 초과 여부는 격파 처리 전에 기록한 값으로 판정한다.
            bool excess = g.W5FSpotExcessDefeat;
            g.W5FSpotExcessDefeat = false;
            if (!excess)
            {
                g.EncounterDiscard.Remove(minion);
                g.ResetCard(minion);
                minion.Zone = Zone.EncounterDeck;
                g.EncounterDeck.Add(minion);
                g.Shuffle(g.EncounterDeck);
                rt.Say("스팟: 초과 피해 없이 격파되어 조우 덱에 섞여 들어갑니다.");
            }
        }
    }

    /// <summary>범죄 급증(31037) — 환경: 범죄자 하수인은 쇄도 / 히어로 행동으로 버린다.</summary>
    [CardHandler("31037", Trigger = CardTrigger.Activate, Pack = "ironspider_sinister")]
    public sealed class CrimeSpreeHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card)
        {
            Game g = rt.Game;
            if (g.IsTextBlanked(card)) { rt.Say("범죄 급증: 본문이 무효라 행동을 사용할 수 없습니다."); rt.Sound(SoundKind.Deny); return; }
            if (rt.Form != Form.Hero) { rt.Say("범죄 급증: 히어로 행동으로만 버릴 수 있습니다."); rt.Sound(SoundKind.Deny); return; }
            if (g.W5FCountMinionsWithTrait("Criminal") > 0)
            {
                rt.Say("범죄 급증: 플레이 영역에 [[범죄자]] 하수인이 있어 버릴 수 없습니다.");
                rt.Sound(SoundKind.Deny);
                return;
            }
            if (!g.SmPayResource(2, "범죄 급증")) return;
            g.DiscardFromPlay(card, "범죄 급증");
            rt.Refresh();
        }
    }
}
