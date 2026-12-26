using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine.Cards;

namespace MarvelChampionsPC.Engine.Cards.Handlers
{
    // ══════════════════════════════════════════════════════════════════════
    // v3.1 (Wave 4 3/3) — 영웅 팩 4종(네뷸라 · 워 머신 · 발키리 · 비전)
    //   카드 밖 규칙(기법 특수 · 탄약 · 죽음의 빛 · 밀도 형태)은 Wave4Heroes.cs 가 맡는다.
    // ══════════════════════════════════════════════════════════════════════

    // ─────────────────────────────────────────────── 네뷸라

    /// <summary>가모라(22002) — 등장 뒤 [[테크닉]] 하나의 특수를 처리한다.</summary>
    [CardHandler("22002", Trigger = CardTrigger.AllyEnter)]
    public sealed class NebulaGamoraEnterHandler : IAllyEnterHandler
    {
        public void OnEnterPlay(CardRuntime rt, Card ally)
        {
            // v3.15.17 — 공개 과정 반응 연기(G, RRG v1.8 p.38): 이 반응이 공개 과정 중에
            //   격발되면 공개 1~4단계가 끝날 때까지 대기한다. 공개 밖이면 바로 해결한다.
            Game g = rt.Game;
            // 웨이브4 재검사 — "After you play Gamora": 놓기(put into play)로는 발동하지 않는다.
            if (!g.AllyEnteringByPlay) return;
            if (g.TryDeferRevealResponse("가모라", "동료가 들어온 뒤", () => { ResolveEnter(rt, ally); return true; })) return;
            ResolveEnter(rt, ally);
        }

        private void ResolveEnter(CardRuntime rt, Card ally)
        {
            var techs = rt.Game.NebulaTechniques;
            if (techs.Count == 0) { rt.Say("가모라: [[테크닉]] 업그레이드가 없습니다."); return; }
            var p = new ChoicePrompt { Title = "가모라", PreviewCode = "22002", CancelLabel = "넘어간다" };
            foreach (Card t in techs) p.Add(t.Name, t);
            int i = rt.Choose(p);
            if (i < 0 || i >= p.Options.Count) return;
            Card pick = (Card)p.Options[i].Tag;
            rt.Game.NebulaResolveTechniqueSpecial(pick, "가모라");
        }
    }

    /// <summary>네뷸라의 함선(22003) — 소진 → 만능 1.</summary>
    [CardHandler("22003", Trigger = CardTrigger.Resource)]
    public sealed class NebulaShipHandler : IResourceHandler
    {
        public bool AddResourceOption(CardRuntime rt, Card card, Card playing, List<ResourceOption> opts)
        {
            if (card.Exhausted || rt.Game.IsTextBlanked(card)) return false;
            opts.Add(new ResourceOption
            {
                Id = "nebuship:" + card.Uid,
                Label = "네뷸라의 함선 (만능 1)",
                Type = "wild",
                Value = 1,
                Card = card,
                Source = "upgrade"
            });
            return true;
        }
    }

    /// <summary>전투 준비(22009) — 일상 행동: 기법을 덱으로 되돌리거나, 덱에서 찾아 내고 특수.</summary>
    [CardHandler("22009", Trigger = CardTrigger.Event)]
    public sealed class NebulaCombatReadyHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            var p = new ChoicePrompt { Title = card.Name, PreviewCode = "22009", Cancelable = false };
            p.Add("버린 더미의 [[테크닉]]을 최대 2장 덱에 섞어 넣는다");
            p.Add("덱에서 [[테크닉]]이 나올 때까지 버리고, 그 카드를 내고 특수 능력을 처리한다");
            int pick = rt.Choose(p);
            if (pick == 0)
            {
                // 웨이브4 재검사 — "up to 2": 어느 기법을 몇 장 섞을지 플레이어가 고른다.
                var pool = rt.Discard.Where(c => Game.IsTechniqueCard(c)).ToList();
                if (pool.Count == 0) { rt.Say("전투 준비: 버린 더미에 [[테크닉]]이 없습니다."); return; }
                var techs = new List<Card>();
                while (techs.Count < 2)
                {
                    var left = pool.Where(c => !techs.Contains(c)).ToList();
                    if (left.Count == 0) break;
                    var cp = new ChoicePrompt { Title = $"전투 준비 — 덱에 섞을 [[테크닉]] ({techs.Count}/2)", PreviewCode = "22009", CancelLabel = "그만 고른다" };
                    foreach (Card t in left) cp.Add(t.Name, t);
                    int ci = rt.Choose(cp);
                    if (ci < 0 || ci >= cp.Options.Count) break;
                    techs.Add((Card)cp.Options[ci].Tag);
                }
                if (techs.Count == 0) { rt.Say("전투 준비: 아무 [[테크닉]]도 섞지 않았습니다."); return; }
                foreach (Card t in techs)
                {
                    rt.Discard.Remove(t);
                    rt.Game.ResetCard(t);
                    t.Zone = Zone.Deck;
                    rt.Deck.Add(t);
                    rt.Say($"전투 준비: {Josa.Eul(t.Name)} 덱에 섞어 넣습니다.");
                }
                rt.Game.Shuffle(rt.Deck);
                rt.Refresh();
                return;
            }
            // 웨이브4 재검사 — 덱이 바닥나면 버린 더미를 섞어 계속 버리고(뒷면 조우 카드 규칙),
            // 원문에 덱 섞기가 없으므로 찾은 뒤 덱을 섞지 않는다.
            if (!rt.Deck.Any(c => Game.IsTechniqueCard(c)) && !rt.Discard.Any(c => Game.IsTechniqueCard(c)))
            {
                rt.Say("전투 준비: 덱과 버린 더미에 [[테크닉]]이 없습니다.");
                return;
            }
            Card found = null;
            for (int i = 0, limit = rt.Deck.Count + rt.Discard.Count; i < limit; i++)
            {
                if (rt.Deck.Count == 0 && !rt.Game.RefillPlayerDeckIfEmpty()) break;
                Card c = rt.Deck[0];
                rt.Say($"전투 준비: {c.Name}");
                if (Game.IsTechniqueCard(c)) { rt.Deck.RemoveAt(0); found = c; break; }
                rt.Game.TopDiscardCandidate();   // 봇 검수(별건) — 공용 덱 위 버리기
            }
            if (found == null)
            {
                rt.Say("전투 준비: [[테크닉]]이 나오지 않았습니다.");
                rt.Refresh();
                return;
            }
            found.Zone = Zone.Play;
            rt.TryReady(found, "준비");
            rt.Play.Add(found);
            rt.Say($"전투 준비: {Josa.Eul(found.Name)} 플레이 영역에 놓습니다.");
            rt.Game.NebulaResolveTechniqueSpecial(found, "전투 준비");
            rt.Refresh();
        }
    }

    /// <summary>살의(22010) — 히어로 행동: [[테크닉]]을 최대 X장까지 골라 특수를 처리한다.</summary>
    [CardHandler("22010", Trigger = CardTrigger.Event)]
    public sealed class NebulaKillerInstinctHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            var pool = rt.Game.NebulaTechniques;
            if (pool.Count == 0) { rt.Say("살의: [[테크닉]] 업그레이드가 없습니다."); return; }
            // 웨이브4 재검사 — 비용 X: 처리할 기법 수만큼 자원을 지불해야 한다
            // (예전에는 비용 0으로 전부 처리했다). 속도 회오리(14006)와 같은 방식.
            int x = pay != null ? pay.Total : 0;
            if (x <= 0)
            {
                int max = Math.Min(pool.Count, Math.Max(0, rt.Game.MaxPayable()));
                var xp = new ChoicePrompt
                {
                    Title = "살의",
                    Message = "처리할 [[테크닉]] 수만큼 자원을 소모합니다.",
                    PreviewCode = "22010",
                    Mode = ChoiceMode.Dialog,
                    CancelLabel = "취소"
                };
                for (int n = 1; n <= max; n++) xp.Add($"자원 {n}개 → 테크닉 최대 {n}장", n);
                xp.Add("자원 0개 → 테크닉 0장", 0);
                int xi = rt.Choose(xp);
                if (xi < 0 || xi >= xp.Options.Count) { rt.Game.AbortPlayIfCanceled(-1); return; }
                x = (int)xp.Options[xi].Tag;
                if (x > 0)
                {
                    var req = new PaymentRequest
                    {
                        Title = "살의",
                        CardKo = card.Name,
                        Message = $"자원 {x}개를 지불할 카드를 고르세요.",
                        Card = card.Def,
                        Cost = x
                    };
                    req.Options.AddRange(rt.Game.BuildPaymentOptions(null));
                    PaymentResult px = rt.Game.Ui.Pay(req);
                    if (px == null || px.Cancelled) { rt.Game.AbortPlayIfCanceled(-1); return; }
                    rt.Game.ApplyPayment(px, x);
                }
            }
            if (x <= 0) { rt.Say("살의: 아무 [[테크닉]]도 처리하지 않았습니다."); return; }
            var chosen = new List<Card>();
            while (chosen.Count < Math.Min(x, pool.Count))
            {
                var left = pool.Where(c => !chosen.Contains(c)).ToList();
                if (left.Count == 0) break;
                var p = new ChoicePrompt
                {
                    Title = $"살의 ({chosen.Count + 1}/{Math.Min(x, pool.Count)})",
                    PreviewCode = "22010",
                    CancelLabel = "그만 고른다"
                };
                foreach (Card t in left) p.Add(t.Name, t);
                int i = rt.Choose(p);
                if (i < 0 || i >= p.Options.Count) break;
                chosen.Add((Card)p.Options[i].Tag);
            }
            if (chosen.Count == 0) { rt.Say("살의: 아무 [[테크닉]]도 고르지 않았습니다."); return; }
            foreach (Card t in chosen)
            {
                if (rt.GameEnded) break;
                rt.Game.NebulaResolveTechniqueSpecial(t, "살의");
            }
        }
    }

    /// <summary>열등감(22027) — 의무: 일상을 소진해 제거하거나 [[테크닉]] 2장을 버린다.</summary>
    [CardHandler("22027", Trigger = CardTrigger.Obligation)]
    public sealed class NebulaInferiorityHandler : IObligationHandler
    {
        public void ResolveSecondOption(CardRuntime rt, Card obligation)
        {
            // 구간22 E10 — "Give to Nebula player": 공개한 플레이어가 달라도 네뷸라 플레이어가 해결한다.
            PlayerState nebula = rt.Game.Players.FirstOrDefault(p => p != null && !p.Defeated && p.HeroDef != null && p.HeroDef.Code == "22001a") ?? rt.Active;
            if (nebula != rt.Active) { using (rt.Game.As(nebula)) ResolveSecondOption(rt, obligation); return; }
            Game g = rt.Game;
            obligation.Zone = Zone.Play;
            obligation.Host = rt.Identity;
            rt.Identity.Attachments.Add(obligation);
            // 두 번째 선택지는 [[테크닉]]이 없어도 쇄도로 부분 해결되므로 항상 고를 수 있고,
            // 일상 전환은 선택이다. 첫 선택지는 일상 형태에서 소진할 수 있을 때만 고를 수 있다.
            if (rt.Form == Form.Hero)
            {
                var fp = new ChoicePrompt { Title = obligation.Name, Message = "일상 형태로 전환할까요?", PreviewCode = "22027", Cancelable = false };
                fp.Add("일상 형태로 전환한다");
                fp.Add("히어로 형태를 유지한다");
                if (rt.Choose(fp) == 0) g.ChangeFormByEffect();
            }
            bool canRemove = rt.Form == Form.AlterEgo && !rt.Identity.Exhausted;
            var p = new ChoicePrompt { Title = obligation.Name, PreviewCode = "22027", Cancelable = false };
            p.Add("일상을 소진 → 열등감을 게임에서 제거", "remove", null, canRemove);
            p.Add("[[테크닉]] 업그레이드 2장 버리기 (없으면 쇄도)", "tech");
            int i = rt.Choose(p);
            if (i == 0 && canRemove)
            {
                rt.Identity.Exhausted = true;
                rt.Identity.Attachments.Remove(obligation);
                obligation.Host = null;
                g.ResetCard(obligation);
                obligation.Zone = Zone.Removed;
                rt.Say("열등감을 게임에서 제거합니다.");
                rt.Refresh();
                return;
            }
            // 웨이브4 재검사 — "Choose and discard 2": 버릴 기법을 플레이어가 고른다.
            var techs = g.NebulaTechniques;
            int dropped = 0;
            while (dropped < 2)
            {
                var left = techs.Where(t => !t.Def.Permanent && rt.Play.Contains(t)).ToList(); // 영속 제외
                if (left.Count == 0) break;
                Card t = left[0];
                if (left.Count > 1)
                {
                    var tp = new ChoicePrompt { Title = $"열등감 — 버릴 [[테크닉]] ({dropped + 1}/2)", PreviewCode = "22027", Cancelable = false };
                    foreach (Card c in left) tp.Add(c.Name, c);
                    int ti = rt.Choose(tp);
                    if (ti >= 0 && ti < tp.Options.Count) t = (Card)tp.Options[ti].Tag;
                }
                rt.Say($"열등감: {Josa.Eul(t.Name)} 버립니다.");
                g.DiscardFromPlay(t, "열등감");
                dropped++;
            }
            obligation.Zone = Zone.EncounterDiscard;
            g.EncounterDiscard.Add(obligation);
            rt.Identity.Attachments.Remove(obligation);
            obligation.Host = null;
            if (dropped == 0) { rt.Say("열등감: 버린 [[테크닉]]이 없어 쇄도를 얻습니다."); g.Surge("열등감"); }
            rt.Refresh();
        }
    }

    // ─────────────────────────────────────────────── 워 머신

    /// <summary>아이언맨(23002) — 등장 뒤 [[기술]] 업그레이드 1장을 찾아 손에.</summary>
    [CardHandler("23002", Trigger = CardTrigger.AllyEnter)]
    public sealed class WarMachineIronManHandler : IAllyEnterHandler
    {
        public void OnEnterPlay(CardRuntime rt, Card ally)
        {
            if (rt.Game.IsTextBlanked(ally)) return;
            // 웨이브4 재검사(23) — 선택 반응이고, 덱+버린 더미에서 어느 [[테크]] 업그레이드를
            //   가져올지 플레이어가 고른다(탐색 실패도 자발적으로 고를 수 있다).
            var pool = rt.Deck.Concat(rt.Discard)
                .Where(c => c.Def.Kind == CardType.Upgrade && rt.Game.HasTrait(c, "Tech")).ToList();
            if (pool.Count == 0) { rt.Say("아이언맨: [[기술]] 업그레이드가 없습니다."); rt.Game.Shuffle(rt.Deck); return; }
            var p = new ChoicePrompt { Title = "아이언맨", Message = "덱과 버린 카드 더미에서 [[테크]] 업그레이드 1장을 찾아 손에 넣을까요?", PreviewCode = "23002", CancelLabel = "넘어간다" };
            p.Add("찾아 손에 넣는다");
            if (rt.Choose(p) != 0) { rt.Game.Shuffle(rt.Deck); return; }
            Card found = pool.Count == 1 ? pool[0] : rt.PickCharacter("아이언맨 — [[테크]] 업그레이드", pool);
            if (found == null) { rt.Say("아이언맨: [[테크]] 업그레이드를 찾지 않았습니다."); rt.Game.Shuffle(rt.Deck); return; }
            rt.Deck.Remove(found);
            rt.Discard.Remove(found);
            rt.Game.ResetCard(found);
            found.Zone = Zone.Hand;
            rt.EnterHand(found);
            rt.Game.Shuffle(rt.Deck);
            rt.Say($"아이언맨: {Josa.Eul(found.Name)} 손에 넣습니다.");
            rt.Refresh();
        }
    }

    /// <summary>탄약고(23003) — 일상: 탄약 2개 놓기 / 히어로: 모두 워 머신에게.</summary>
    [CardHandler("23003", Trigger = CardTrigger.Activate)]
    public sealed class WarMachineArmoryHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card)
        {
            if (rt.Game.IsTextBlanked(card)) { rt.Say("탄약고: 본문이 무효라 사용할 수 없습니다."); return; }
            if (card.Exhausted) { rt.Say("탄약고는 이미 소진되었습니다."); return; }
            if (rt.Form == Form.AlterEgo)
            {
                card.Exhausted = true;
                card.Counters += 2;
                rt.Say($"탄약고: 탄약 카운터 2개 (이곳 {card.Counters}개)");
            }
            else
            {
                // 웨이브4 재검사(23) — 카운터는 비용이 아니라 옮길 대상이라, 0개여도
                //   소진 비용을 내고 발동할 수 있다(효과 없음 개시 허용 원칙).
                card.Exhausted = true;
                int n = card.Counters;
                card.Counters = 0;
                if (n > 0) rt.Game.WmAddAmmo(n, "탄약고");
                else rt.Say("탄약고: 옮길 탄약 카운터가 없습니다.");
            }
            rt.Refresh();
        }
    }

    /// <summary>건틀릿 건(23005) — 소진 → 워 머신 이벤트용 만능 1 + 탄약 1.</summary>
    [CardHandler("23005", Trigger = CardTrigger.Resource)]
    public sealed class WarMachineGauntletHandler : IResourceHandler
    {
        public bool AddResourceOption(CardRuntime rt, Card card, Card playing, List<ResourceOption> opts)
        {
            if (card.Exhausted) return false;
            if (rt.Game.IsTextBlanked(card)) return false;
            // 웨이브4 재검사(23) — "워 머신 이벤트를 위한" 자원이라 워 머신 동료·업그레이드
            //   비용에는 쓸 수 없다. 탄약 +1은 결제 적용(PlayerActions.ApplyPayment)에서 붙는다.
            if (playing == null || playing.Def == null || playing.Def.Set != "warm" ||
                playing.Def.Kind != CardType.Event) return false;
            opts.Add(new ResourceOption
            {
                Id = "gauntlet:" + card.Uid,
                Label = "건틀릿 건 (만능 1)",
                Type = "wild",
                Value = 1,
                Card = card,
                Source = "upgrade"
            });
            return true;
        }
    }

    /// <summary>미사일 발사대(23006) — 소진 + 탄약 1 → 피해 2(원거리).</summary>
    [CardHandler("23006", Trigger = CardTrigger.Activate)]
    public sealed class WarMachineMissileHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card)
        {
            if (card.Exhausted) { rt.Say("미사일 발사대는 이미 소진되었습니다."); return; }
            if (rt.Form != Form.Hero) { rt.Say("미사일 발사대는 히어로 형태에서만 사용할 수 있습니다."); return; }
            if (rt.Game.WmAmmo < 1) { rt.Say("미사일 발사대: 탄약 카운터가 필요합니다."); return; }
            Card t = rt.PickEnemy("미사일 발사대 — 피해 2", true, true, false);
            if (t == null) return;
            card.Exhausted = true;
            rt.Game.WmSpendAmmo(1, "미사일 발사대");
            // 웨이브4 재검사(23) — (attack) 능력이라 기절 상태면 비용만 내고 기절만 제거된다.
            if (rt.Identity != null && rt.Identity.Stunned)
            {
                rt.Identity.Status &= ~Status.Stunned;
                rt.Say("미사일 발사대: 기절 상태라 공격을 해결하지 않고 기절만 제거합니다.");
                rt.Refresh();
                return;
            }
            rt.Animate(AnimKind.HeroStrike, t.Uid, "2");
            rt.Pause(200);
            rt.Say("미사일 발사대: 이 공격은 원거리를 얻습니다.");
            rt.StrikeAndRetaliateRanged(rt.Identity, t, 2, "미사일 발사대", true);
        }
    }

    /// <summary>어깨 캐논(23007) — 소진 → 피해 1. 탄약 1을 제거해 준비시킬 수 있다.</summary>
    [CardHandler("23007", Trigger = CardTrigger.Activate)]
    public sealed class WarMachineShoulderCannonHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card)
        {
            if (rt.Game.IsTextBlanked(card)) { rt.Say("어깨 캐논: 본문이 무효라 사용할 수 없습니다."); return; }
            if (card.Exhausted) { rt.Say("어깨 캐논은 이미 소진되었습니다."); return; }
            if (rt.Form != Form.Hero) { rt.Say("어깨 캐논은 히어로 형태에서만 사용할 수 있습니다."); return; }
            Card t = rt.PickEnemy("어깨 캐논 — 피해 1", true, true, false);
            if (t == null) return;
            card.Exhausted = true;
            // 웨이브4 재검사(23) — (attack) 능력이라 기절 상태면 소진 비용만 내고 기절만 제거된다.
            if (rt.Identity != null && rt.Identity.Stunned)
            {
                rt.Identity.Status &= ~Status.Stunned;
                rt.Say("어깨 캐논: 기절 상태라 공격을 해결하지 않고 기절만 제거합니다.");
                rt.Refresh();
                return;
            }
            rt.Animate(AnimKind.HeroStrike, t.Uid, "1");
            rt.Pause(160);
            rt.StrikeAndRetaliate(rt.Identity, t, 1, "어깨 캐논", true);
            if (rt.GameEnded) return;
            if (rt.Game.WmAmmo >= 1)
            {
                var p = new ChoicePrompt
                {
                    Title = "어깨 캐논",
                    Message = "탄약 카운터 1개를 제거해 어깨 캐논을 준비시킬까요?",
                    PreviewCode = "23007",
                    CancelLabel = "넘어간다"
                };
                p.Add("탄약 1개 제거 → 준비");
                if (rt.Choose(p) == 0 && rt.Game.WmSpendAmmo(1, "어깨 캐논"))
                {
                    rt.TryReady(card, "준비");
                    rt.Say("어깨 캐논: 준비됩니다.");
                }
                rt.Refresh();
            }
        }
    }

    /// <summary>리펄서 빔(23008) — 탄약 1 → 피해 4.</summary>
    [CardHandler("23008", Trigger = CardTrigger.Event)]
    public sealed class WarMachineRepulsorHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            Card t = rt.PickEnemy("리펄서 빔 — 피해 4", true, true, false);
            if (t == null) return;
            if (!rt.Game.WmSpendAmmo(1, "리펄서 빔")) return;
            rt.Animate(AnimKind.HeroStrike, t.Uid, "4");
            rt.Pause(200);
            rt.StrikeAndRetaliate(rt.Identity, t, 4, "리펄서 빔", true);
        }
    }

    /// <summary>정밀 타격(23009) — 탄약 1 → 위협 3.</summary>
    [CardHandler("23009", Trigger = CardTrigger.Event)]
    public sealed class WarMachinePrecisionStrikeHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            // 구간22 E3 — (저지) 행동이라 순찰 중에는 메인 음모를 후보에서 뺀다.
            Card s = rt.PickSchemeForThreatRemoval(3, true);
            if (s == null) return;
            if (!rt.Game.WmSpendAmmo(1, "정밀 타격")) return;
            rt.RemoveThreat(s, 3, "정밀 타격", true);
        }
    }

    /// <summary>초토화(23010) — 탄약 3 → 모든 적에게 피해 3.</summary>
    [CardHandler("23010", Trigger = CardTrigger.Event)]
    public sealed class WarMachineDevastateHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            if (!rt.Game.WmSpendAmmo(3, "초토화")) return;
            rt.Game.BeginEnemyDamageBatch();   // v3.12.1 — 동시 피해
            foreach (Card e in rt.Enemies.ToList())
            {
                if (rt.GameEnded) break;
                if (!rt.EnemiesContain(e)) continue;
                rt.Animate(AnimKind.HeroStrike, e.Uid, "3");
                rt.DealDamage(e, 3, "초토화", true);
            }
            rt.Game.EndEnemyDamageBatch();
        }
    }

    /// <summary>완전 자동 사격(23011) — 탄약 4 → 피해 8(압살).</summary>
    [CardHandler("23011", Trigger = CardTrigger.Event)]
    public sealed class WarMachineFullAutoHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            Card t = rt.PickEnemy("완전 자동 사격 — 피해 8", true, true, false);
            if (t == null) return;
            if (!rt.Game.WmSpendAmmo(4, "완전 자동 사격")) return;
            rt.Animate(AnimKind.HeroStrike, t.Uid, "8");
            rt.Pause(240);
            rt.Say("완전 자동 사격: 이 공격은 압살을 얻습니다.");
            // 웨이브4 재검사(23) — 압살은 공용 경로로: 대상이 실제로 격파될 때만 초과 피해가
            //   빌런에게 넘어간다(강인함·방지로 격파되지 않으면 넘어가지 않는다).
            rt.StrikeAndRetaliate(rt.Identity, t, 8, "완전 자동 사격", true, true);
        }
    }

    /// <summary>장비 고장(23028) — 의무.</summary>
    [CardHandler("23028", Trigger = CardTrigger.Obligation)]
    public sealed class WarMachineEquipmentFailureHandler : IObligationHandler
    {
        public void ResolveSecondOption(CardRuntime rt, Card obligation)
        {
            // 구간22 E10 — "Give to the James Rhodes player": 공개한 플레이어가 달라도 제임스 로즈 플레이어가 해결한다.
            PlayerState rhodes = rt.Game.Players.FirstOrDefault(p => p != null && !p.Defeated && p.HeroDef != null && p.HeroDef.Code == "23001a") ?? rt.Active;
            if (rhodes != rt.Active) { using (rt.Game.As(rhodes)) ResolveSecondOption(rt, obligation); return; }
            Game g = rt.Game;
            obligation.Zone = Zone.Play;
            obligation.Host = rt.Identity;
            rt.Identity.Attachments.Add(obligation);
            // 두 번째 선택지는 탄약이 2개 이하여도 쇄도로 부분 해결되므로 항상 고를 수 있고,
            // 일상 전환은 선택이다. 첫 선택지는 일상 형태에서 소진할 수 있을 때만 고를 수 있다.
            if (rt.Form == Form.Hero)
            {
                var fp = new ChoicePrompt { Title = obligation.Name, Message = "일상 형태로 전환할까요?", PreviewCode = "23028", Cancelable = false };
                fp.Add("일상 형태로 전환한다");
                fp.Add("히어로 형태를 유지한다");
                if (rt.Choose(fp) == 0) g.ChangeFormByEffect();
            }
            bool canRemove = rt.Form == Form.AlterEgo && !rt.Identity.Exhausted;
            var p = new ChoicePrompt { Title = obligation.Name, PreviewCode = "23028", Cancelable = false };
            p.Add("제임스 로즈를 소진 → 장비 고장을 게임에서 제거", "remove", null, canRemove);
            p.Add("탄약 카운터를 모두 제거 (2개 이하면 쇄도)", "ammo");
            int i = rt.Choose(p);
            if (i == 0 && canRemove)
            {
                rt.Identity.Exhausted = true;
                rt.Identity.Attachments.Remove(obligation);
                obligation.Host = null;
                g.ResetCard(obligation);
                obligation.Zone = Zone.Removed;
                rt.Say("장비 고장을 게임에서 제거합니다.");
                rt.Refresh();
                return;
            }
            int removed = g.WmAmmo;
            g.WmSetAmmo(0, "장비 고장");
            rt.Identity.Attachments.Remove(obligation);
            obligation.Host = null;
            obligation.Zone = Zone.EncounterDiscard;
            g.EncounterDiscard.Add(obligation);
            if (removed <= 2)
            {
                rt.Say("장비 고장: 제거한 탄약이 2개 이하라 쇄도를 얻습니다.");
                g.Surge("장비 고장");
            }
            rt.Refresh();
        }
    }

    /// <summary>워 머신 이벤트의 탄약 부족·대상 없음을 플레이 전에 막는다.</summary>
    [CardHandler("23008", Trigger = CardTrigger.PlayBlock)]
    [CardHandler("23009", Trigger = CardTrigger.PlayBlock)]
    [CardHandler("23010", Trigger = CardTrigger.PlayBlock)]
    [CardHandler("23011", Trigger = CardTrigger.PlayBlock)]
    public sealed class WarMachineAmmoPlayBlock : IPlayBlockHandler
    {
        public string BlockReason(CardRuntime rt, Card card)
        {
            if (card == null || card.Def == null) return null;
            int need = card.Def.Code == "23010" ? 3 : card.Def.Code == "23011" ? 4 : 1;
            if (rt.Form != Form.Hero) return "히어로 형태에서만 사용할 수 있습니다.";
            // 구간22 재검수 E3 — 대상 후보가 아예 없으면 비용을 내고 이벤트가 사라지지
            //   않게 플레이 전에 막는다. 정밀 타격(23009)은 (저지)라 순찰 중 메인 음모만
            //   있고 부가 음모가 없으면 후보가 없고, 리펄서 빔·완전 자동 사격은 경호
            //   하수인 자체는 후보지만 빌런 공격이 막히고 고를 하수인도 없으면 후보가 없다.
            //   후보 판정은 해결 시점의 선택 창(PickSchemeForThreatRemoval·PickEnemy)과
            //   같은 목록을 쓴다.
            if (card.Def.Code == "23009" && rt.Game.ThreatRemovalCandidates(true).Count == 0)
                return "정밀 타격: 위협을 제거할 음모가 없습니다.";
            if ((card.Def.Code == "23008" || card.Def.Code == "23011") &&
                rt.Game.PickEnemyCandidates(true, true, false).Count == 0)
                return card.Def.Ko + ": 공격할 적이 없습니다.";
            // 웨이브4 재검사(23) — 건틀릿 건(23005)으로 이 이벤트 비용을 지불하면 탄약이
            //   1개씩 붙으므로, 준비된 건틀릿 건 수만큼은 탄약 부족을 메울 수 있다.
            // 구간22 재검수 A2 — 다만 건틀릿 건은 실제 비용을 낼 때만 쓸 수 있어,
            //   할인으로 줄어든 현재 비용(ComputeCost, 헬리캐리어 등 할인 반영)보다
            //   많이 셀 수 없다. 비용이 0이면 건틀릿 건으로 탄약을 얻을 수 없다.
            int gauntlets = rt.Play.Count(c => c.Def != null && c.Def.Code == "23005" && !c.Exhausted &&
                                               !rt.Game.IsTextBlanked(c));
            int payableGauntlets = Math.Min(gauntlets, rt.Game.ComputeCost(card.Def));
            if (rt.Game.WmAmmo + payableGauntlets < need) return $"탄약 카운터가 {need}개 필요합니다. (지금 {rt.Game.WmAmmo}개)";
            return null;
        }
    }

    // ─────────────────────────────────────────────── 발키리

    /// <summary>죽음의 빛(25002) — 적에게 장착한다(손에서 플레이하는 경로 포함). 장착은 공격이 아니라 경호를 받지 않는다.</summary>
    [CardHandler("25002", Trigger = CardTrigger.Attach)]
    public sealed class ValkyrieDeathGlowAttachHandler : IAttachHandler
    {
        public bool Attach(CardRuntime rt, Card attachment)
        {
            Card target = rt.PickEnemy("죽음의 빛 — 장착할 적", true, true, true);
            if (target == null) return false;
            attachment.Zone = Zone.Play;
            attachment.Owner = rt.Active;
            attachment.Host = target;
            target.Attachments.Add(attachment);
            rt.Say($"죽음의 빛을 {target.Name}에게 장착합니다.");
            rt.Refresh();
            return true;
        }
    }

    /// <summary>죽음의 빛(25002)은 장착할 적이 없으면 플레이할 수 없다.</summary>
    [CardHandler("25002", Trigger = CardTrigger.PlayBlock)]
    public sealed class ValkyrieDeathGlowPlayBlock : IPlayBlockHandler
    {
        public string BlockReason(CardRuntime rt, Card card)
        {
            return rt.Enemies.Any(e => e != null) ? null : "죽음의 빛: 장착할 적이 없습니다.";
        }
    }

    /// <summary>방패 여전사(25011) — 죽음의 빛이 장착된 적이 공격할 때의 히어로 난입으로만.</summary>
    [CardHandler("25011", Trigger = CardTrigger.PlayBlock)]
    public sealed class ValkyrieShieldmaidenPlayBlock : IPlayBlockHandler
    {
        public string BlockReason(CardRuntime rt, Card card)
        {
            return "방패 여전사는 죽음의 빛이 장착된 적이 공격할 때 난입으로만 사용할 수 있습니다.";
        }
    }

    /// <summary>애너벨 릭스(25003) — 일상 행동: 소진 → 덱 위 5장에서 발키리 카드 1장.</summary>
    [CardHandler("25003", Trigger = CardTrigger.Activate)]
    public sealed class ValkyrieAnabelleHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card)
        {
            if (rt.Form != Form.AlterEgo) { rt.Say("애너벨 릭스의 행동은 일상 형태에서만 사용할 수 있습니다."); return; }
            if (rt.Game.IsTextBlanked(card)) { rt.Say("애너벨 릭스의 본문이 무효입니다."); return; }
            if (card.Exhausted) { rt.Say("애너벨 릭스는 이미 소진되었습니다."); return; }
            card.Exhausted = true;
            // v3.13.10 — 탐색은 플레이어가 직접: 5장을 보여 주고 발키리 카드만 고르게 한다.
            //  (원작: 찾지 않은 나머지는 덱에 섞어 넣는다 — SearchTopFor 가 처리)
            Card found = rt.Game.SearchTopFor(card, 5, d => d != null && d.Set == "valk");
            if (found != null)
            {
                rt.Deck.Remove(found);
                found.Zone = Zone.Hand;
                rt.EnterHand(found);
                rt.Say($"애너벨 릭스: {Josa.QEul(found.Name)} 손에 넣습니다.");
            }
            else rt.Say("애너벨 릭스: 발키리 카드를 손에 넣지 않았습니다.");
            rt.Refresh();
        }
    }

    /// <summary>발할라를 찾아(25009) — 일상 행동: 버린 더미의 발키리 카드 1장을 손에.</summary>
    [CardHandler("25009", Trigger = CardTrigger.Event)]
    public sealed class ValkyrieSeekValhallaHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            // 웨이브4 재검사(25) — 지금 해결 중인 이 이벤트 자체는 아직 버린 더미의 카드가 아니다.
            var opts = rt.Discard.Where(c => c != card && c.Def.Set == "valk").ToList();
            if (opts.Count == 0) { rt.Say("발할라를 찾아: 버린 더미에 발키리 카드가 없습니다."); return; }
            var p = new ChoicePrompt { Title = card.Name, PreviewCode = "25009", CancelLabel = "취소" };
            foreach (Card c in opts) p.Add(c.Name, c);
            int i = rt.Choose(p);
            if (i < 0 || i >= p.Options.Count) { rt.Game.AbortPlayIfCanceled(i); return; }
            Card pick = (Card)p.Options[i].Tag;
            rt.Discard.Remove(pick);
            rt.Game.ResetCard(pick);
            pick.Zone = Zone.Hand;
            rt.EnterHand(pick);
            rt.Say($"발할라를 찾아: {Josa.Eul(pick.Name)} 손에 넣습니다.");
            rt.Refresh();
        }
    }

    /// <summary>죽은 자를 고르는 자(25010) — 히어로 행동: 하수인을 찾아 교전 → 카드 2장.</summary>
    [CardHandler("25010", Trigger = CardTrigger.Event)]
    [CardHandler("25010", Trigger = CardTrigger.PlayBlock)]
    public sealed class ValkyrieChooserOfTheSlainHandler : IEventCardHandler, IPlayBlockHandler
    {
        public string BlockReason(CardRuntime rt, Card card)
        {
            // 구간24 A6 — 찾을 하수인이 없으면 비용을 내기 전에 플레이를 막는다.
            bool any = rt.Game.EncounterDeck.Any(c => c.Def != null && c.Def.Kind == CardType.Minion)
                    || rt.Game.EncounterDiscard.Any(c => c.Def != null && c.Def.Kind == CardType.Minion);
            return any ? null : "죽은 자를 고르는 자: 조우 덱과 버린 더미에 하수인이 없습니다.";
        }

        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            var pool = new List<Card>();
            pool.AddRange(rt.Game.EncounterDeck.Where(c => c.Def.Kind == CardType.Minion));
            pool.AddRange(rt.Game.EncounterDiscard.Where(c => c.Def.Kind == CardType.Minion));
            if (pool.Count == 0) { rt.Say("죽은 자를 고르는 자: 조우 덱과 버린 더미에 하수인이 없습니다."); rt.Game.Shuffle(rt.Game.EncounterDeck); return; }   // v3.15.18 — 25010 탐색(RRG p.39)
            var p = new ChoicePrompt { Title = card.Name, PreviewCode = "25010", CancelLabel = "취소" };
            foreach (Card c in pool) p.Add(c.Name + $" (HP {c.Def.Hp})", c);
            int i = rt.Choose(p);
            // 선택 취소는 플레이 취소다(탐색을 시작하기 전이라 섞지 않는다).
            if (i < 0 || i >= p.Options.Count) { rt.Game.AbortPlayIfCanceled(i); return; }
            Card pick = (Card)p.Options[i].Tag;
            rt.Game.EncounterDeck.Remove(pick);
            rt.Game.EncounterDiscard.Remove(pick);
            rt.Game.ResetCard(pick);
            rt.Game.PutMinion(pick, false);   // v3.15.8 — put it into play
            rt.Game.Shuffle(rt.Game.EncounterDeck);   // v3.15.18 — 25010 탐색(RRG p.39)
            rt.Say($"죽은 자를 고르는 자: {Josa.Iga(pick.Name)} 교전 상태로 등장합니다.");
            rt.Draw(2);
        }
    }

    /// <summary>덤벼라!(25012) — 피해 7, 죽음의 빛이 장착되어 있으면 압살.</summary>
    [CardHandler("25012", Trigger = CardTrigger.Event)]
    public sealed class ValkyrieHaveAtTheeHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            // 아더월드의 문제(25028)가 있으면 죽음의 빛이 장착된 적은 공격 대상으로 고를 수 없다.
            var blocked = rt.Enemies.Where(e => e != null && rt.Game.ValkyrieAttackBlocked(rt.Identity, e)).ToList();
            Card t = rt.PickEnemy("덤벼라! — 피해 7", true, true, false, blocked);
            if (t == null) return;
            bool dg = t.Attachments.Any(a => a.Def.Code == "25002");
            rt.Animate(AnimKind.HeroStrike, t.Uid, "7");
            rt.Pause(240);
            if (dg) rt.Say("덤벼라!: 죽음의 빛이 장착되어 이 공격은 압살을 얻습니다.");
            // 웨이브4 재검사(25) — 압살은 공용 경로로: 실제로 격파될 때만, 최종 피해 기준 초과분이 넘어간다.
            rt.StrikeAndRetaliate(rt.Identity, t, 7, "덤벼라!", true, dg);
        }
    }

    /// <summary>아더월드의 문제(25028) — 의무. 두 선택지가 아니라 상시 의무 + 일상 행동이다.</summary>
    [CardHandler("25028", Trigger = CardTrigger.Obligation)]
    public sealed class ValkyrieOtherworldlyProblemHandler : IObligationHandler
    {
        public void ResolveSecondOption(CardRuntime rt, Card obligation)
        {
            // "브룬힐데 플레이어에게 줍니다" — 공개한 플레이어가 달라도 발키리에게 붙는다.
            PlayerState valk = rt.Game.ValkyriePlayer ?? rt.Active;
            obligation.Zone = Zone.Play;
            obligation.Host = valk.Identity;
            valk.Identity.Attachments.Add(obligation);
            rt.Say("아더월드의 문제: 발키리는 죽음의 빛이 장착된 적을 공격할 수 없습니다. (일상 행동: 에너지·정신 자원 → 제거)");
            rt.Refresh();
        }

        /// <summary>일상 행동: [energy][mental] 소비 → 제거. 일상 형태에서만 쓸 수 있고,
        /// 쓰지 않으면 카드는 그대로 남는다(선택 행동이라 취소로 빠져나가는 것이 아니다).</summary>
        internal static void TryRemove(CardRuntime rt, Card obligation)
        {
            Game g = rt.Game;
            if (rt.Form != Form.AlterEgo) { rt.Refresh(); return; }
            var p = new ChoicePrompt
            {
                Title = obligation.Name,
                Message = "에너지·정신 자원을 소비해 게임에서 제거할 수 있습니다.",
                PreviewCode = "25028",
                CancelLabel = "그대로 둔다"
            };
            p.Add("에너지·정신 자원 각 1개 소비 → 제거");
            if (rt.Choose(p) != 0) { rt.Refresh(); return; }
            var opts = rt.Game.BuildPaymentOptions(null).Where(o => o.Type == "energy" || o.Type == "mental" || o.Type == "wild").ToList();
            var req = new PaymentRequest
            {
                Title = "아더월드의 문제", CardKo = obligation.Def.Ko,
                Message = "에너지·정신 자원 각 1개를 소비하세요.", Card = obligation.Def,
                Cost = 2, RequireMix = "em"
            };
            req.Options.AddRange(opts);
            PaymentResult pay = rt.Game.Ui.Pay(req);
            if (pay == null || pay.Cancelled || !Game.PaymentMeets(req, pay)) { rt.Refresh(); return; }
            rt.Game.ApplyPayment(pay, 2);
            if (obligation.Host != null) obligation.Host.Attachments.Remove(obligation);
            obligation.Host = null;
            g.ResetCard(obligation);
            obligation.Zone = Zone.Removed;
            rt.Say("아더월드의 문제를 게임에서 제거합니다.");
            rt.Refresh();
        }
    }

    /// <summary>아더월드의 문제(25028) — 일상 행동으로 나중에도 제거할 수 있다(공개 시점에만 묻지 않는다).</summary>
    [CardHandler("25028", Trigger = CardTrigger.Activate)]
    public sealed class ValkyrieOtherworldlyProblemActivateHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card)
        {
            if (card.Host == null || card.Host != rt.Identity) { rt.Say("아더월드의 문제는 붙은 플레이어만 제거할 수 있습니다."); return; }
            if (rt.Form != Form.AlterEgo) { rt.Say("아더월드의 문제의 행동은 일상 형태에서만 사용할 수 있습니다."); return; }
            ValkyrieOtherworldlyProblemHandler.TryRemove(rt, card);
        }
    }

    // ─────────────────────────────────────────────── 비전

    /// <summary>616 히코리 브랜치 레인(26004) — 일상 행동: 소진 → [[안드로이드]] 동료 1장.</summary>
    [CardHandler("26004", Trigger = CardTrigger.Activate)]
    public sealed class VisionHickoryLaneHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card)
        {
            if (rt.Game.IsTextBlanked(card)) { rt.Say(rt.Game.TextBlankBlock(card)); return; }   // 구간24 A5
            if (rt.Form != Form.AlterEgo) { rt.Say("616 히코리 브랜치 레인의 행동은 일상 형태에서만 사용할 수 있습니다."); return; }
            if (card.Exhausted) { rt.Say("616 히코리 브랜치 레인은 이미 소진되었습니다."); return; }
            // 웨이브4 재검사(26) — 소진은 행동 비용이라 탐색에 실패해도 소진되고, 찾을 동료는 고른다.
            card.Exhausted = true;
            var cands = rt.Deck.Concat(rt.Discard)
                .Where(c => c.Def != null && c.Def.Kind == CardType.Ally && rt.Game.HasTrait(c, "Android")).ToList();
            Card found = cands.Count == 0 ? null
                : cands.Count == 1 ? cands[0] : rt.PickCharacter("616 히코리 브랜치 레인 — [[안드로이드]] 동료", cands);
            if (found == null) { rt.Say("616 히코리 브랜치 레인: [[안드로이드]] 동료를 찾지 못했습니다."); rt.Game.Shuffle(rt.Deck); rt.Refresh(); return; }
            rt.Deck.Remove(found);
            rt.Discard.Remove(found);
            rt.Game.ResetCard(found);
            found.Zone = Zone.Hand;
            rt.EnterHand(found);
            rt.Game.Shuffle(rt.Deck);
            rt.Say($"616 히코리 브랜치 레인: {Josa.Eul(found.Name)} 손에 넣습니다.");
            rt.Refresh();
        }
    }

    /// <summary>태양 보석(26005) — 소진 → 만능 1.</summary>
    [CardHandler("26005", Trigger = CardTrigger.Resource)]
    public sealed class VisionSolarGemHandler : IResourceHandler
    {
        public bool AddResourceOption(CardRuntime rt, Card card, Card playing, List<ResourceOption> opts)
        {
            if (card.Exhausted || rt.Game.IsTextBlanked(card)) return false;
            opts.Add(new ResourceOption
            {
                Id = "solargem:" + card.Uid,
                Label = "태양 보석 (만능 1)",
                Type = "wild",
                Value = 1,
                Card = card,
                Source = "upgrade"
            });
            return true;
        }
    }

    /// <summary>태양 광선(26008) — 밀집: 피해 7 / 비실체: 위협 5.</summary>
    [CardHandler("26008", Trigger = CardTrigger.Event)]
    public sealed class VisionSolarBeamHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            // 큰 변경 — 능력 단위 라벨: 밀집 면은 (attack), 비실체 면은 (thwart)다.
            // 카드 단위로는 둘 다라 저지 면 피해·공격 면 위협 제거에 라벨이 섞였다.
            if (rt.Game.VisionDense)
            {
                using (rt.Game.EventAbilityLabelScope(attack: true, thwart: false))
                {
                    Card t = rt.PickEnemy("태양 광선 — 피해 7", true, true, false);
                    if (t == null) return;
                    rt.Animate(AnimKind.HeroStrike, t.Uid, "7");
                    rt.Pause(220);
                    rt.StrikeAndRetaliate(rt.Identity, t, 7, "태양 광선", true);
                }
                return;
            }
            using (rt.Game.EventAbilityLabelScope(attack: false, thwart: true))
            {
                Card s = rt.PickSchemeForThreatRemoval(5);
                if (s == null) return;
                rt.RemoveThreat(s, 5, "태양 광선", true);
            }
        }
    }

    /// <summary>밀집 타격(26009) — 밀집만. 피해 5(관통).</summary>
    [CardHandler("26009", Trigger = CardTrigger.Event)]
    public sealed class VisionDenseStrikeHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            Card t = rt.PickEnemy("밀집 타격 — 피해 5", true, true, false);
            if (t == null) return;
            rt.Animate(AnimKind.HeroStrike, t.Uid, "5");
            rt.Pause(220);
            rt.Say("밀집 타격: 이 공격은 관통을 얻습니다.");
            rt.StrikeAndRetaliate(rt.Identity, t, 5, "밀집 타격", true, false, true);   // 웨이브4 재검사(26) — 관통
        }
    }

    // v3.15.12 — 통과하기(26010)의 Event 처리기는 Cards/Handlers/Wave4BPlayerHandlers.cs 로 옮겼다.
    //  (같은 코드가 두 번 등록되어 위협이 두 번 제거되고 있었다.)

    /// <summary>위상 붕괴(26011) — 비실체만. 적 하나를 혼란, 히어로 행동·반응 장착 카드가 있으면 1장 버린다.</summary>
    [CardHandler("26011", Trigger = CardTrigger.Event)]
    public sealed class VisionPhaseDisruptionHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            Card t = rt.PickEnemy("위상 붕괴 — 대상", true, true, true);
            if (t == null) return;
            rt.AddStatus(t, Status.Confused, "혼란");
            // 웨이브4 재검사(26) — 원문 "Hero Action"/"Hero Response" 문구 기준(한글 표기 변형 포함),
            //   해당 장착이 있으면 반드시 1장을 골라 버린다.
            var atts = t.Attachments.Where(a => a.Def != null &&
                ((a.Def.TextEn != null && (a.Def.TextEn.IndexOf("Hero Action", StringComparison.Ordinal) >= 0 ||
                                           a.Def.TextEn.IndexOf("Hero Response", StringComparison.Ordinal) >= 0)) ||
                 (a.Def.Text != null && (a.Def.Text.IndexOf("히어로 행동", StringComparison.Ordinal) >= 0 ||
                                         a.Def.Text.IndexOf("히어로 반응", StringComparison.Ordinal) >= 0)))).ToList();
            if (atts.Count == 0) return;
            var p = new ChoicePrompt { Title = "위상 붕괴 — 버릴 장착 카드", PreviewCode = "26011", Cancelable = false };
            foreach (Card a in atts) p.Add(a.Name + " 버리기", a);
            int i = rt.Choose(p);
            if (i < 0 || i >= p.Options.Count) return;
            Card drop = (Card)p.Options[i].Tag;
            rt.Say($"위상 붕괴: {Josa.Eul(drop.Name)} 버립니다.");
            // 구간24 E9 — 공용 경로로 버려 소유/진영에 맞게 라우팅한다
            // (플레이어 장착물은 소유자 버린 더미, 조우 장착물은 조우 버린 더미).
            rt.Game.DiscardAnyInPlay(drop, "위상 붕괴");
            rt.Refresh();
        }
    }

    /// <summary>26009·26010·26011 — 밀도 형태 조건(플레이 전 차단).</summary>
    [CardHandler("26009", Trigger = CardTrigger.PlayBlock)]
    [CardHandler("26010", Trigger = CardTrigger.PlayBlock)]
    [CardHandler("26011", Trigger = CardTrigger.PlayBlock)]
    public sealed class VisionDensityPlayBlock : IPlayBlockHandler
    {
        public string BlockReason(CardRuntime rt, Card card)
        {
            if (card == null || card.Def == null) return null;
            bool dense = rt.Game.VisionDense;
            if (card.Def.Code == "26009" && !dense) return "밀도 형태가 '밀집'일 때만 플레이할 수 있습니다.";
            if ((card.Def.Code == "26010" || card.Def.Code == "26011") && !rt.Game.VisionIntangible)
                return "밀도 형태가 '비실체'일 때만 플레이할 수 있습니다.";
            return null;
        }
    }

    /// <summary>오염된 프로그램(26028) — 의무: 밀도 형태 본문 무효 + 일상을 소진해 제거.</summary>
    [CardHandler("26028", Trigger = CardTrigger.Obligation)]
    public sealed class VisionCorruptedProgramHandler : IObligationHandler
    {
        public void ResolveSecondOption(CardRuntime rt, Card obligation)
        {
            Game g = rt.Game;
            obligation.Zone = Zone.Play;
            obligation.Host = rt.Identity;
            rt.Identity.Attachments.Add(obligation);
            rt.Say("오염된 프로그램: 밀도 형태 업그레이드의 본문을 키워드를 제외하고 없는 것으로 취급합니다.");
            // 상시 의무 + 일상 행동 — 히어로 형태에서는 소진해 제거할 수 없고 카드는 남는다.
            if (rt.Form != Form.AlterEgo) { rt.Refresh(); return; }
            var p = new ChoicePrompt
            {
                Title = obligation.Name,
                Message = "아이덴티티를 소진해 게임에서 제거할 수 있습니다.",
                PreviewCode = "26028",
                CancelLabel = "그대로 둔다"
            };
            p.Add("소진 → 제거", null, null, !rt.Identity.Exhausted);
            if (rt.Choose(p) != 0 || rt.Identity.Exhausted) { rt.Refresh(); return; }
            rt.Identity.Exhausted = true;
            rt.Identity.Attachments.Remove(obligation);
            obligation.Host = null;
            g.ResetCard(obligation);
            obligation.Zone = Zone.Removed;
            rt.Say("오염된 프로그램을 게임에서 제거합니다.");
            rt.Refresh();
        }
    }
}
