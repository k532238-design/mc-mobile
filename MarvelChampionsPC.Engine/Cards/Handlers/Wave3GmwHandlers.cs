using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine.Cards;

namespace MarvelChampionsPC.Engine.Cards.Handlers
{
    // ══════════════════════════════════════════════════════════════════
    // v2.7 — 갤럭시의 수배자들(Wave 3 2/3) 카드 핸들러
    //  · 그루트 · 로켓 라쿤 플레이어 카드
    //  · 캠페인 마켓(The Market, 16150~16177)
    //  · 시나리오·모듈러 조우 카드
    // 모든 등록은 Pack = "gmw". 디스패처는 GMW 팩 전용 자리에서 부른다.
    // ══════════════════════════════════════════════════════════════════

    // ────────────────────────────────────────── 그루트 (16001~)

    /// <summary>16002 — 결실 — 성장 카운터 2개.</summary>
    [CardHandler("16002", Trigger = CardTrigger.Event, Pack = "gmw")]
    public sealed class GmwEvent_16002 : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            rt.Game.GmwAddGrowth(2, "결실");
        }
    }

    /// <summary>16003 — "나는 그루트" — 성장 카운터 수만큼 위협 제거.</summary>
    [CardHandler("16003", Trigger = CardTrigger.Event, Pack = "gmw")]
    public sealed class GmwEvent_16003 : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            int n = rt.Game.GmwGrowth;
            if (n <= 0) { rt.Say("\"나는 그루트\": 성장 카운터가 없습니다."); return; }
            // 구간14 확정4 — (thwart) 능력이라 순찰 중에는 메인 음모가 후보에서 빠진다.
            Card sch = rt.PickSchemeForThreatRemoval(n, true);
            if (sch == null) return;
            rt.Say($"\"나는 그루트\": 성장 카운터 {n}개만큼 위협 {n}을(를) 제거합니다.");
            rt.RemoveThreat(sch, n, "\"나는 그루트\"", true);
        }
    }

    /// <summary>16004 — "나. 는. 그루트!" — 성장 카운터 수만큼 피해(공격).</summary>
    [CardHandler("16004", Trigger = CardTrigger.Event, Pack = "gmw")]
    public sealed class GmwEvent_16004 : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            int n = rt.Game.GmwGrowth;
            if (n <= 0) { rt.Say("\"나. 는. 그루트!\": 성장 카운터가 없습니다."); return; }
            Card t = rt.PickEnemy("\"나. 는. 그루트!\"");
            if (t == null) return;
            rt.Animate(AnimKind.HeroStrike, t.Uid, n.ToString());
            rt.Pause(220);
            rt.StrikeAndRetaliate(rt.Identity, t, n, "\"나. 는. 그루트!\"", n >= 5);
        }
    }

    /// <summary>16005 — 뿌리 밟기 — 피해 5, 격파하면 성장 +1.</summary>
    [CardHandler("16005", Trigger = CardTrigger.Event, Pack = "gmw")]
    public sealed class GmwEvent_16005 : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            Card t = rt.PickEnemy("뿌리 밟기");
            if (t == null) return;
            rt.Animate(AnimKind.HeroStrike, t.Uid, "5");
            rt.Pause(240);
            // 구간14 판단 — "이 공격이 격파했다면"은 플레이를 떠났는지가 아니라
            //   방지 후 피해량이 남은 체력 이상이고 적이 실제로 격파됐는지로 본다.
            //   비치명 피해 뒤 다른 효과로 떠난 경우·무한 체력 빌런은 제외된다.
            int hpLeft = Math.Max(0, t.MaxHp - t.Damage);
            rt.Game.StrikeAndRetaliate(rt.Identity, t, 5, "뿌리 밟기", true, false, false, false, out int postPrevention);
            if (hpLeft > 0 && postPrevention >= hpLeft &&
                !rt.EnemiesContain(t) && !rt.Game.GameEnded)
            {
                rt.Say("뿌리 밟기: 적을 격파해 성장 카운터 1개를 놓습니다.");
                rt.Game.GmwAddGrowth(1, "뿌리 밟기");
            }
        }
    }

    /// <summary>16006 — "우리는 그루트" — 성장 최대 4 제거 → 그 수만큼 강인함.</summary>
    [CardHandler("16006", Trigger = CardTrigger.Event, Pack = "gmw")]
    public sealed class GmwEvent_16006 : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            int n = Math.Min(4, rt.Game.GmwGrowth);
            // 구간14 결정 — "up to 4"라 0개 제거(효과 없이 끝내기)도 허용한다.
            if (n <= 0) { rt.Say("\"우리는 그루트\": 성장 카운터 0개를 제거합니다."); return; }
            var p = new ChoicePrompt
            {
                Title = "\"우리는 그루트\"",
                Message = $"성장 카운터를 몇 개 제거할까요? (최대 {n})",
                PreviewCode = "16006",
                CancelLabel = "0개"
            };
            for (int i = 1; i <= n; i++) p.Add($"{i}개");
            int pick = rt.Choose(p);
            if (pick < 0) return;   // 0개 선택
            int use = pick + 1;
            rt.Game.GmwRemoveGrowth(use, "\"우리는 그루트\"");
            // 웨이브3 재검사 — "friendly characters"는 다른 플레이어의 아이덴티티·동료도 포함한다.
            var targets = new List<Card>();
            foreach (PlayerState ps in rt.Game.PlayersInPlayerOrder())
                if (!ps.Defeated && ps.Identity != null) targets.Add(ps.Identity);
            targets.AddRange(rt.Game.AllPlay.Where(c => c.Def.Kind == CardType.Ally));
            for (int i = 0; i < use && targets.Count > 0; i++)
            {
                Card t = targets.Count == 1 ? targets[0] : rt.PickCharacter("\"우리는 그루트\" — 강인함", targets);
                if (t == null) break;
                targets.Remove(t);
                rt.AddStatus(t, Status.Tough, "강인함");
            }
        }
    }

    /// <summary>16007 — 비옥한 땅 — 소진: 성장 +1, 카드 1장.</summary>
    [CardHandler("16007", Trigger = CardTrigger.Activate, Pack = "gmw")]
    public sealed class GmwActivate_16007 : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card)
        {
            if (rt.Form != Form.AlterEgo) { rt.Say("비옥한 땅은 일상 형태에서만 사용할 수 있습니다."); rt.Sound(SoundKind.Deny); return; }
            card.Exhausted = true;
            rt.Game.GmwAddGrowth(1, "비옥한 땅");
            rt.Draw(1);
            rt.Refresh();
        }
    }

    /// <summary>16014 — 최상의 컨디션 — 빌런에게 2(체력이 가득하면 5).</summary>
    [CardHandler("16014", Trigger = CardTrigger.Event, Pack = "gmw")]
    public sealed class GmwEvent_16014 : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            Card v = rt.Villain;
            if (v == null) return;
            // 웨이브3 재검사 — 경호 하수인이 있으면 히어로 공격으로 빌런을 노릴 수 없다.
            if (rt.Game.GuardMinionInPlay) { rt.Say("최상의 컨디션: 경호 하수인이 있어 빌런을 공격할 수 없습니다."); return; }
            // 웨이브3 재검사 — 조건은 '남은 체력 ≥ 시작 체력'이다(최대 체력 증가 시 피해가 있어도 5).
            int startHp = rt.Active != null && rt.Active.HeroDef != null ? rt.Active.HeroDef.Hp : rt.Identity.MaxHp;
            int dmg = rt.Identity.MaxHp - rt.Identity.Damage >= startHp ? 5 : 2;
            rt.Say($"최상의 컨디션: 빌런에게 피해 {dmg}점" + (dmg == 5 ? " (남은 체력이 시작 체력 이상)" : ""));
            rt.Animate(AnimKind.HeroStrike, v.Uid, dmg.ToString());
            rt.Pause(220);
            rt.StrikeAndRetaliate(rt.Identity, v, dmg, "최상의 컨디션", dmg >= 5);
        }
    }

    /// <summary>16015 — 보호의 힘 — 자원.</summary>
    [CardHandler("16015", Trigger = CardTrigger.Resource, Pack = "gmw")]
    public sealed class GmwResource_16015 : IResourceHandler
    {
        public bool AddResourceOption(CardRuntime rt, Card card, Card playing, List<ResourceOption> opts)
        {
            int val = playing != null && playing.Def != null && playing.Def.Faction == Faction.Protection ? 2 : 1;
            opts.Add(new ResourceOption
            {
                Id = "res:" + card.Uid,
                Label = card.Name + " (" + CardText.IconsKo("wild", val) + ")",
                Type = "wild",
                Value = val,
                Card = card,
                Source = "hand"
            });
            return true;
        }
    }

    /// <summary>16024 — 능숙한 집중 — 다음 [[초능력]] 카드 비용 -1.</summary>
    [CardHandler("16024", Trigger = CardTrigger.Activate, Pack = "gmw")]
    public sealed class GmwActivate_16024 : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card)
        {
            if (rt.Form != Form.Hero) { rt.Say("능숙한 집중은 히어로 형태에서만 사용할 수 있습니다."); rt.Sound(SoundKind.Deny); return; }
            card.Exhausted = true;
            // 웨이브3 재검사 — 준비 후 같은 턴 재사용하면 할인이 쌓이고, 소유자 본인 카드에만 적용된다.
            if (rt.Game.GmwSuperpowerDiscountOwner != rt.Game.ActiveIndex)
            {
                rt.Game.GmwSuperpowerDiscount = 0;
                rt.Game.GmwSuperpowerDiscountOwner = rt.Game.ActiveIndex;
            }
            rt.Game.GmwSuperpowerDiscount += 1;
            rt.Say($"능숙한 집중: 이번 턴 다음 [[초능력]] 카드 비용 -{rt.Game.GmwSuperpowerDiscount}");
            rt.Refresh();
        }
    }

    /// <summary>16020 · 16048 — 동식물(팀업) — 그루트 성장 2+준비 또는 로켓 충전 2+준비.</summary>
    [CardHandler("16020", Trigger = CardTrigger.Event, Pack = "gmw")]
    [CardHandler("16048", Trigger = CardTrigger.Event, Pack = "gmw")]
    public sealed class GmwEvent_16020 : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            var p = new ChoicePrompt
            {
                Title = "동식물",
                Message = "팀업 (그루트와 로켓 라쿤) — 하나를 고릅니다.",
                PreviewCode = card.Def.Code,
                Cancelable = false
            };
            p.Add("그루트에게 성장 카운터 2개 + 그루트 준비");
            // 구간14 결정 — "a Rocket Raccoon upgrade"는 로켓 고유 카드 중
            // 모든 업그레이드다(기술 특성으로 제한하지 않는다).
            // 구간14 재검수 C — 로켓 플레이어의 Play 목록만이 아니라 장착물 포함
            // 전 플레이 영역에서 찾는다. 로켓이 동료로만 있어도 같은 기준이다.
            bool rocketOption = rt.Game.GmwRocketUpgradesInPlay().Count > 0;
            p.Add("로켓 고유 업그레이드 하나에 충전 2개 + 준비", null,
                rocketOption ? null : "로켓 라쿤 고유 업그레이드가 없습니다", rocketOption);
            int pick = rt.Choose(p);
            if (pick == 0)
            {
                if (rt.Game.GmwGrootPlayer != null)
                {
                    rt.Game.GmwAddGrowth(2, "동식물");
                    rt.Game.TryReady(rt.Game.GmwGrootPlayer.Identity, "동식물");   // 구간12 — 11016 등 준비 대체·금지 적용
                }
                else
                {
                    // 웨이브3 재검사 — 그루트가 동료(16047)로만 있어도 카운터 2개 + 준비.
                    Card grootAlly = rt.Game.AllPlay.FirstOrDefault(c => c.Def.Code == "16047");
                    if (grootAlly != null)
                    {
                        grootAlly.Counters = Math.Min(10, grootAlly.Counters + 2);
                        rt.Game.TryReady(grootAlly, "동식물");   // 구간14 판단 — 준비 금지·대체 적용
                        rt.Say($"동식물: 그루트 동료에게 성장 카운터 2개 (총 {grootAlly.Counters}) · 준비");
                    }
                }
                rt.Say("동식물: 그루트를 준비시킵니다.");
            }
            else
            {
                // 구간14 재검수 C — 장착물 포함 전 플레이 영역의 로켓 고유 업그레이드.
                var techs = rt.Game.GmwRocketUpgradesInPlay();
                if (techs.Count == 0) { rt.Say("동식물: 로켓 고유 업그레이드가 없습니다."); return; }
                Card up = rt.PickCharacter("동식물 — 충전 카운터 2개", techs);
                if (up == null) return;
                up.Counters += 2;
                rt.TryReady(up, "준비");
                rt.Say($"동식물: {up.Name}에 충전 카운터 2개 (총 {up.Counters}) · 준비");
            }
            rt.Refresh();
        }
    }

    // ────────────────────────────────────────── 로켓 라쿤 (16029~)

    // v3.15.11 — 16030 계획이 있어: 일반 이벤트 핸들러를 삭제했다. 기본 저지 직후 `Game.GmwOfferPlanInPlace()`
    //  가 반응으로만 제안한다(InterruptOnly 에도 등록 — 전에는 아무 때나 1비용으로 쓸 수 있었다).

    /// <summary>16031 — 재장전 — 모든 [[기술]] 업그레이드 준비.</summary>
    [CardHandler("16031", Trigger = CardTrigger.Event, Pack = "gmw")]
    public sealed class GmwEvent_16031 : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            rt.Game.GmwReadyTechUpgrades(rt.Active);
            rt.Refresh();
        }
    }

    /// <summary>16032 — 쾌재 — 이번 턴 피해를 줄 때마다 로켓 치유 2.</summary>
    [CardHandler("16032", Trigger = CardTrigger.Event, Pack = "gmw")]
    public sealed class GmwEvent_16032 : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            rt.Game.GmwSchadenfreude = true;
            rt.Say("쾌재: 이번 턴 적에게 피해를 줄 때마다 로켓의 피해 2점을 치료합니다.");
        }
    }

    /// <summary>16033 — 인양 — 자원. 소비 뒤 버린 더미의 [[기술]] 업그레이드를 덱 맨 위로.</summary>
    [CardHandler("16033", Trigger = CardTrigger.Resource, Pack = "gmw")]
    public sealed class GmwResource_16033 : IResourceHandler
    {
        public bool AddResourceOption(CardRuntime rt, Card card, Card playing, List<ResourceOption> opts)
        {
            opts.Add(new ResourceOption
            {
                Id = "res:" + card.Uid,
                Label = card.Name + " (정신 1)",
                Type = "mental",
                Value = 1,
                Card = card,
                Source = "hand"
            });
            return true;
        }
    }

    /// <summary>16034 — 배터리 팩 — 충전 1개를 다른 [[기술]] 업그레이드로 옮긴다.</summary>
    [CardHandler("16034", Trigger = CardTrigger.Activate, Pack = "gmw")]
    public sealed class GmwActivate_16034 : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card)
        {
            if (card.Counters <= 0) { rt.Say("배터리 팩: 충전 카운터가 없습니다."); rt.Sound(SoundKind.Bad); return; }
            // 구간14 재검수 C — Play 목록만이 아니라 장착된 [[기술]] 업그레이드도
            // "you control" 후보다(아이덴티티·동료 장착 포함).
            var techs = rt.Game.ControlledUpgradesInPlay(rt.Active)
                .Where(c => c != card && rt.HasTrait(c, "Tech")).ToList();
            if (techs.Count == 0) { rt.Say("배터리 팩: 옮길 [[기술]] 업그레이드가 없습니다."); rt.Sound(SoundKind.Bad); return; }
            Card up = rt.PickCharacter("배터리 팩 — 충전 카운터를 옮길 업그레이드", techs);
            if (up == null) return;
            card.Exhausted = true;
            card.Counters--;
            up.Counters++;
            rt.Say($"배터리 팩: 충전 카운터 1개 → {up.Name} (배터리 {card.Counters}, 대상 {up.Counters})");
            rt.Refresh();
        }
    }

    /// <summary>16036 — 입자 포 — 소진+충전 1 → 피해 4(압살·원거리).</summary>
    [CardHandler("16036", Trigger = CardTrigger.Activate, Pack = "gmw")]
    public sealed class GmwActivate_16036 : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card)
        {
            if (rt.Form != Form.Hero) { rt.Say("입자 포는 히어로 형태에서만 사용할 수 있습니다."); rt.Sound(SoundKind.Deny); return; }
            if (card.Counters <= 0) { rt.Say("입자 포: 충전 카운터가 없습니다."); rt.Sound(SoundKind.Bad); return; }
            // 구간14 확정6 — 원거리(Ranged)는 보복만 무시하고 경호(Guard)는 무시하지
            //   않는다. (attack) 능력이라 경호 하수인과 교전 중이면 빌런을 고를 수 없다.
            // 구간14 재검수 C — 유효 공격 대상을 먼저 확정하고 그 뒤에 비용을 낸다.
            // 기절 상태에서도 대상이 없으면(또는 선택을 취소하면) 소진·충전·기절
            // 제거가 일어나지 않는다.
            Card t = rt.PickEnemy("입자 포 — 피해 4", true, true, false);
            if (t == null) return;
            card.Exhausted = true;
            card.Counters--;
            // 웨이브3 재검사 — (attack) 능력이라 기절이면 비용만 내고 기절을 제거한다.
            if ((rt.Identity.Status & Status.Stunned) != 0)
            {
                rt.Identity.Status &= ~Status.Stunned;
                rt.Say("입자 포: 기절 상태라 공격 대신 기절을 제거합니다.");
                rt.Refresh();
                return;
            }
            rt.Say($"입자 포: 충전 카운터 1개 제거(남은 {card.Counters}) → 피해 4 (압살·원거리)");
            rt.Animate(AnimKind.HeroStrike, t.Uid, "4");
            rt.Pause(240);
            rt.Game.W63RangedOnce = true;
            try { rt.StrikeAndRetaliate(rt.Identity, t, 4, "입자 포", true, true); }
            finally { rt.Game.W63RangedOnce = false; }
            rt.Refresh();
        }
    }

    /// <summary>16037 — 로켓 발사기 — 플레이어 1명을 정해 빌런과 교전 하수인에게 2.</summary>
    [CardHandler("16037", Trigger = CardTrigger.Activate, Pack = "gmw")]
    public sealed class GmwActivate_16037 : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card)
        {
            if (rt.Form != Form.Hero) { rt.Say("로켓 발사기는 히어로 형태에서만 사용할 수 있습니다."); rt.Sound(SoundKind.Deny); return; }
            if (card.Counters <= 0) { rt.Say("로켓 발사기: 충전 카운터가 없습니다."); rt.Sound(SoundKind.Bad); return; }
            // 구간14 재검수 C — 대상 플레이어와 (다중 빌런이면) 대상 빌런을 비용
            // 전에 모두 확정한다. 선택을 취소하면 소진·충전이 소모되지 않는다.
            PlayerState target = rt.PlayerCount > 1
                ? rt.Game.ChooseOnePlayer("로켓 발사기", "플레이어 1명을 정합니다.", null, true)
                : rt.Active;
            if (target == null) return;
            // v3.7 (0-16) — 다중 빌런 전투에서는 빌런을 골라 때린다.
            Card rocketTarget = rt.Game.PickVillainForEffect("로켓 발사기 — 대상 빌런");
            if (rocketTarget == null) return;
            card.Exhausted = true;
            card.Counters--;
            rt.Say($"로켓 발사기: 충전 카운터 1개 제거(남은 {card.Counters}) → {target.Label} 기준 피해 2");
            rt.DealDamage(rocketTarget, 2, "로켓 발사기", true);
            foreach (Card m in rt.Minions.Where(x => x.EngagedWith == target).ToList())
                rt.DealDamage(m, 2, "로켓 발사기", false);
            rt.Refresh();
        }
    }

    /// <summary>16038 — 로켓의 권총 — 소진+충전 1 → 피해 2.</summary>
    [CardHandler("16038", Trigger = CardTrigger.Activate, Pack = "gmw")]
    public sealed class GmwActivate_16038 : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card)
        {
            if (rt.Form != Form.Hero) { rt.Say("로켓의 권총은 히어로 형태에서만 사용할 수 있습니다."); rt.Sound(SoundKind.Deny); return; }
            if (card.Counters <= 0) { rt.Say("로켓의 권총: 충전 카운터가 없습니다."); rt.Sound(SoundKind.Bad); return; }
            // 구간14 재검수 C — 유효 공격 대상을 먼저 확정하고 그 뒤에 비용을 낸다.
            // 기절 상태에서도 대상이 없으면(또는 선택을 취소하면) 소진·충전·기절
            // 제거가 일어나지 않는다.
            Card t = rt.PickEnemy("로켓의 권총 — 피해 2");
            if (t == null) return;
            card.Exhausted = true;
            card.Counters--;
            // 웨이브3 재검사 — (attack) 능력이라 기절이면 비용만 내고 기절을 제거한다.
            if ((rt.Identity.Status & Status.Stunned) != 0)
            {
                rt.Identity.Status &= ~Status.Stunned;
                rt.Say("로켓의 권총: 기절 상태라 공격 대신 기절을 제거합니다.");
                rt.Refresh();
                return;
            }
            rt.Say($"로켓의 권총: 충전 카운터 1개 제거(남은 {card.Counters}) → 피해 2");
            rt.Animate(AnimKind.HeroStrike, t.Uid, "2");
            rt.Pause(200);
            // 웨이브3 재검사 — 공격 경로로 보복·후속타·추적 반응을 연결한다.
            rt.StrikeAndRetaliate(rt.Identity, t, 2, "로켓의 권총", false);
            rt.Refresh();
        }
    }

    /// <summary>16085a — 도서관 미궁 — 히어로 행동: 뒷면 조우 1장 → 메인 음모 위협 5 제거 (플레이어당 라운드 1회).</summary>
    [CardHandler("16085a", Trigger = CardTrigger.Activate, Pack = "gmw")]
    public sealed class GmwActivate_16085a : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card)
        {
            rt.Game.GmwLibraryMazeAction(card);
        }
    }

    // v3.15.11 — 16041 적을 추적하다: 일반 이벤트 핸들러를 삭제했다. 코어 01052 와 같은 격파 직후 반응
    //  (`PlayerActions.OfferChaseThemDown`)으로만 열린다(전에는 0비용으로 아무 때나 위협 2를 제거했다).

    /// <summary>16042 — 난전 속으로 — 하수인 6, 초과 피해만큼 메인 음모 위협 제거.</summary>
    [CardHandler("16042", Trigger = CardTrigger.Event, Pack = "gmw")]
    public sealed class GmwEvent_16042 : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            var mins = rt.Minions.ToList();
            if (mins.Count == 0) { rt.Say("난전 속으로: 하수인이 없습니다."); return; }
            Card t = rt.PickCharacter("난전 속으로 — 하수인", mins);
            if (t == null) return;
            int hpLeft = t.MaxHp - t.Damage;
            rt.Animate(AnimKind.HeroStrike, t.Uid, "6");
            rt.Pause(240);
            // 웨이브3 재검사 — 공격 경로로 보복·후속타·추적 반응을 연결한다.
            // 구간14 확정12 — 초과 피해는 공격 전 스냅샷(6−남은 체력)이 아니라
            //   구간13의 13013과 같은 방지 후 피해량 기준이다. 강인함으로 막히면
            //   dealt 0이라 초과 0, 피해 보정(후속타 16045 +1 포함)과 공격 불가
            //   (StrikeAndRetaliate 조기 반환)도 그대로 반영된다.
            // 구간14 재검수 B — 방지·상한 후 피해량은 지역 변수로 보관한다
            // (공격 뒤 반응의 다른 공격이 전역 기록을 덮어써도 초과 피해가 바뀌지 않게).
            int dealt = rt.Game.StrikeAndRetaliate(rt.Identity, t, 6, "난전 속으로", true, false, false, false, out int postPrevention);
            int excess = dealt > 0 && !rt.Minions.Contains(t)
                ? Math.Max(0, postPrevention - Math.Max(0, hpLeft)) : 0;
            if (excess > 0 && !rt.Game.GameEnded)
            {
                rt.Say($"난전 속으로: 초과 피해 {excess}점 → 메인 음모 위협 {excess} 제거");
                rt.RemoveThreat(rt.MainScheme, excess, "난전 속으로", false);
            }
        }
    }

    /// <summary>16043 — 문제를 찾아서 — 하수인이 나올 때까지 버리고 교전, 위협 3 제거.</summary>
    [CardHandler("16043", Trigger = CardTrigger.Event, Pack = "gmw")]
    [CardHandler("46017", Trigger = CardTrigger.Event)]   // Wave 8 — 문제를 찾아서 재판
    public sealed class GmwEvent_16043 : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            // 구간14 근사 — 탐색 상한(40장) 제거. 조우 덱 버리기는 덱이 비면
            // 멈추고 재섞은 덱에서 이어 버리지 않는다(RRG v1.8).
            Card found = rt.Game.DiscardEncounterUntil(
                c => c.Def != null && c.Def.Kind == CardType.Minion, "문제를 찾아서");
            if (found != null) rt.Say($"문제를 찾아서: {found.Name} 확인");
            bool entered = false;
            if (found != null)
            {
                rt.Say($"문제를 찾아서: {found.Name}을(를) 교전 상태로 놓습니다.");
                rt.Game.PutMinion(found, false);   // v3.15.8 — put that minion into play
                entered = rt.Minions.Contains(found);
            }
            // 웨이브3 재검사 — "→" 뒤 효과라 하수인이 실제로 들어왔을 때만 위협을 제거한다.
            // 구간14 확정4 — (thwart) 능력이라 순찰 하수인(방금 들어온 하수인 포함)과
            //   교전 중이면 메인 음모를 저지할 수 없다.
            if (entered && rt.Game.PatrolBlocksMainThwart())
                rt.Say("문제를 찾아서: 순찰 하수인과 교전 중이라 메인 음모를 저지할 수 없습니다.");
            else if (entered)
            {
                rt.Say("문제를 찾아서: 메인 음모에서 위협 3 제거");
                rt.RemoveThreat(rt.MainScheme, 3, "문제를 찾아서", true);
            }
            else rt.Say("문제를 찾아서: 하수인이 들어오지 않아 위협을 제거하지 않습니다.");
        }
    }

    /// <summary>16044 — 거침없는 돌진 — 하수인 5, 육체 자원 지불이면 압살.</summary>
    [CardHandler("16044", Trigger = CardTrigger.Event, Pack = "gmw")]
    public sealed class GmwEvent_16044 : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            var mins = rt.Minions.ToList();
            if (mins.Count == 0) { rt.Say("거침없는 돌진: 하수인이 없습니다."); return; }
            Card t = rt.PickCharacter("거침없는 돌진 — 하수인", mins);
            if (t == null) return;
            bool overkill = pay != null && pay.HasType("physical");
            rt.Say($"거침없는 돌진: 피해 5" + (overkill ? " (육체 지불 → 압살)" : ""));
            rt.Animate(AnimKind.HeroStrike, t.Uid, "5");
            rt.Pause(240);
            // 웨이브3 재검사 — 공격 경로로 보복·후속타·추적 반응을 연결한다.
            rt.StrikeAndRetaliate(rt.Identity, t, 5, "거침없는 돌진", true, overkill);
        }
    }

    /// <summary>16019 — 로켓 라쿤(동료) — 하수인 공격 +3·압살. AllyAttack 훅에서 처리.</summary>
    /// <summary>16040 — 버그(동료) — 기본 공격 뒤 피해 1 치료(기본 공격 훅).</summary>
    [CardHandler("16040", Trigger = CardTrigger.AllyEnter, Pack = "gmw")]
    public sealed class GmwAlly_16040 : IAllyEnterHandler
    {
        public void OnEnterPlay(CardRuntime rt, Card ally)
        {
            rt.Say("버그: 기본 공격 후 피해 1을 치료합니다.");
        }
    }
    // ────────────────────────────────────────── 캠페인 마켓 (16150~16177)

    // 웨이브3 재검사(16150~16187) 공용 헬퍼.
    internal static class GmwMarketHelp
    {
        /// <summary>밀라노를 '내가' 조종하는가 — 밀라노는 선 플레이어가 조종하므로 존재만으로는 부족하다.</summary>
        public static bool ControlsMilano(CardRuntime rt)
        {
            Card m = rt.Game.GmwMilano;
            return m != null;   // 구간16 근사 결정 — 밀라노 조종권을 플레이어끼리 나눈다
        }

        /// <summary>아군 캐릭터 전부 — 모든 플레이어의 아이덴티티와 동료.</summary>
        public static List<Card> FriendlyCharacters(CardRuntime rt)
        {
            var list = new List<Card>();
            foreach (PlayerState p in rt.Game.PlayersInPlayerOrder())
                if (!p.Defeated && p.Identity != null) list.Add(p.Identity);
            list.AddRange(rt.Game.AllPlay.Where(c => c.Def.Kind == CardType.Ally));
            return list;
        }

        /// <summary>'최대 N명'처럼 거절할 수 있는 캐릭터 선택. 거절하면 null.</summary>
        public static Card PickOptional(CardRuntime rt, string title, List<Card> candidates, string previewCode)
        {
            if (candidates.Count == 0) return null;
            var p = new ChoicePrompt { Title = title, Message = "대상을 고르세요.", PreviewCode = previewCode, CancelLabel = "그만 고른다" };
            foreach (Card c in candidates)
                p.Add($"{c.Name} (HP {c.MaxHp - c.Damage}/{c.MaxHp}{(c.Exhausted ? " · 소진" : "")})", c);
            int pick = rt.Choose(p);
            if (pick < 0 || pick >= p.Options.Count) return null;
            return p.Options[pick].Tag as Card;
        }

        /// <summary>게임에서 제거 — 어느 플레이어의 버린 더미에 있든 빼낸다.</summary>
        public static void RemoveFromGame(CardRuntime rt, Card card)
        {
            foreach (PlayerState p in rt.Game.Players) p.Discard.Remove(card);
            card.Zone = Zone.Removed;
        }
    }

    /// <summary>16150 — 브레인스토밍 — 카드 종류를 정하고 덱 맨 위를 본다.</summary>
    [CardHandler("16150", Trigger = CardTrigger.Event, Pack = "gmw")]
    public sealed class GmwMarket_16150 : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            var p = new ChoicePrompt { Title = "브레인스토밍", Message = "카드 종류를 정합니다.", PreviewCode = "16150", Cancelable = false };
            p.Add("동료"); p.Add("이벤트"); p.Add("업그레이드"); p.Add("서포트"); p.Add("자원");
            int pick = rt.Choose(p);
            CardType want = pick == 0 ? CardType.Ally : pick == 1 ? CardType.Event : pick == 2 ? CardType.Upgrade : pick == 3 ? CardType.Support : CardType.Resource;
            // 구간16 재검수 — 덱 맨 위 보기는 있는 카드만 본다(덱 보기 판정).
            // 비어 있으면 재셔플해 마저 보지 않고, 뒤의 뽑기에서 재셔플한다.
            if (rt.Deck.Count == 0) { rt.Say("브레인스토밍: 덱이 비어 있습니다."); rt.Draw(1); return; }
            Card top = rt.Deck[0];
            rt.Deck.RemoveAt(0);
            rt.Say($"브레인스토밍: 덱 맨 위 — {top.Name} ({top.Def.TypeName})");
            if (top.Def.Kind == want)
            {
                rt.Say("종류가 일치합니다 → 메인 음모에서 위협 3 제거");
                // 구간16 E3 — (thwart) 능력이라 순찰 중에는 메인 음모 위협을 제거할 수 없다
                // (RemoveThreat의 HeroThwart 순찰 차단이 적용된다).
                rt.RemoveThreat(rt.MainScheme, 3, "브레인스토밍", true);
            }
            else rt.Say("종류가 일치하지 않습니다.");
            var q = new ChoicePrompt { Title = "브레인스토밍", Message = "카드를 덱 맨 위에 둘까요, 맨 아래에 둘까요?", PreviewCode = top.Def.Code, Cancelable = false, CancelLabel = null };
            q.Add("맨 위");
            q.Add("맨 아래");
            if (rt.Choose(q) == 1) rt.Deck.Add(top);
            else rt.Deck.Insert(0, top);
            rt.Draw(1);
        }
    }

    /// <summary>16151 — 수단과 방법을 가리지 않고 — 위협 2, 빌런 피해 3, 드로우 1.</summary>
    [CardHandler("16151", Trigger = CardTrigger.Event, Pack = "gmw")]
    public sealed class GmwMarket_16151 : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            rt.Game.PlaceThreat(rt.MainScheme, 2, "수단과 방법을 가리지 않고");
            if (rt.Game.GameEnded) return;
            // 구간16 P1 — (attack) 이벤트라 공격 경로로 준다(보복·파워 스톤 이동 판정).
            // 빌런 고정 대상이라도 경호 하수인과 교전 중이면 빌런을 공격할 수 없다.
            if (rt.Villain != null && rt.Game.GuardMinionInPlay)
                rt.Say("수단과 방법을 가리지 않고: 경호 하수인이 있어 빌런을 공격할 수 없습니다.");
            else if (rt.Villain != null)
                rt.StrikeAndRetaliate(rt.Identity, rt.Villain, 3, "수단과 방법을 가리지 않고", true);
            if (!rt.Game.GameEnded) rt.Draw(1);
        }
    }

    /// <summary>16152 — 비상 계획 — 덱 맨 위 4장을 버리고 자원 종류 수만큼 피해.</summary>
    [CardHandler("16152", Trigger = CardTrigger.Event, Pack = "gmw")]
    public sealed class GmwMarket_16152 : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            var gone = rt.Game.DiscardTopCards(4, "비상 계획");
            var types = new HashSet<string>();
            foreach (Card c in gone)
                foreach (string r in c.Def.Res) types.Add(r);
            int n = types.Count;
            rt.Say($"비상 계획: 버린 자원 종류 {n}가지 → 종류마다 적 하나에게 피해 1");
            // 구간16 결정 — 종류마다 1점씩 나눠 준다(같은 적에게 몰아줄 수도 있다).
            for (int i = 0; i < n && !rt.Game.GameEnded; i++)
            {
                Card t = rt.PickEnemy($"비상 계획 ({i + 1}/{n})");
                if (t == null) break;
                rt.StrikeAndRetaliate(rt.Identity, t, 1, "비상 계획", true);
            }
            if (!rt.Game.GameEnded) rt.Draw(1);
        }
    }

    /// <summary>16154 — 승산 계산 — 카드 1장, 플레이어 1명은 뽑고 1장 버린다.</summary>
    [CardHandler("16154", Trigger = CardTrigger.Event, Pack = "gmw")]
    public sealed class GmwMarket_16154 : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            rt.Draw(1);
            // 웨이브3 재검사 — 1인에서도 자기 자신을 정할 수 있고, 뽑기+버리기는 'may'라 거절할 수 있다.
            PlayerState t = rt.PlayerCount > 1 ? rt.ChooseOnePlayer("승산 계산", "플레이어 1명을 정합니다.") : rt.Active;
            if (t == null) return;
            using (rt.Game.As(t))
            {
                var q = new ChoicePrompt { Title = "승산 계산", Message = "카드 1장을 뽑은 뒤 손에서 카드 1장을 골라 버릴까요?", PreviewCode = "16154", CancelLabel = "넘어간다" };
                q.Add("뽑고 1장 버린다");
                if (rt.Choose(q) != 0) return;
                rt.DrawFor(t, 1);
                if (rt.Game.Hand.Count > 0)
                {
                    Card drop = rt.Game.PickSearchCandidate("승산 계산 — 버릴 카드", new List<Card>(rt.Game.Hand));   // 구간16 P15 — 강제 버리기 취소 불가
                    if (drop != null) rt.Game.DiscardFromHand(drop, "승산 계산");
                }
            }
        }
    }

    /// <summary>16155 — 창의적 해결책 — 상태 카드 1장 제거.</summary>
    [CardHandler("16155", Trigger = CardTrigger.Event, Pack = "gmw")]
    public sealed class GmwMarket_16155 : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            rt.Draw(1);
            var targets = new List<Card>();
            // 웨이브3 재검사 — '아무 캐릭터'에는 다른 플레이어의 아이덴티티도 들어간다.
            foreach (PlayerState pl in rt.Game.PlayersInPlayerOrder())
                if (!pl.Defeated && pl.Identity != null && pl.Identity.Status != Status.None) targets.Add(pl.Identity);
            foreach (Card c in rt.Game.AllPlay)
                if (c.Status != Status.None && !targets.Contains(c)) targets.Add(c);
            foreach (Card m in rt.Minions) if (m.Status != Status.None) targets.Add(m);
            if (rt.Villain != null && rt.Villain.Status != Status.None) targets.Add(rt.Villain);
            if (targets.Count == 0) { rt.Say("창의적 해결책: 상태 카드가 없습니다."); return; }
            Card t = rt.PickCharacter("창의적 해결책 — 상태 카드 1장 제거", targets);
            if (t == null) return;
            var p = new ChoicePrompt { Title = "창의적 해결책", Message = "제거할 상태 카드를 고릅니다.", PreviewCode = "16155", Cancelable = false };
            var opts = new List<Status>();
            if (t.Tough) { p.Add("강인함 제거 → 적 하나에게 피해 3"); opts.Add(Status.Tough); }
            if (t.Stunned) { p.Add("기절 제거 → 음모 하나에서 위협 3"); opts.Add(Status.Stunned); }
            if (t.Confused) { p.Add("혼란 제거 → 아이덴티티 피해 3 치료"); opts.Add(Status.Confused); }
            if (opts.Count == 0) return;
            int pick = rt.Choose(p);
            if (pick < 0 || pick >= opts.Count) return;
            Status st = opts[pick];
            // 구간16 재검수 — 상태 카드 1장만 제거한다(여러 장이면 나머지는 남는다).
            if (st == Status.Tough) { t.ToughCards = Math.Max(0, t.ToughCards - 1); if (t.ToughCards == 0) t.Status &= ~st; }
            else if (st == Status.Stunned) { t.StunCards = Math.Max(0, t.StunCards - 1); if (t.StunCards == 0) t.Status &= ~st; }
            else { t.ConfuseCards = Math.Max(0, t.ConfuseCards - 1); if (t.ConfuseCards == 0) t.Status &= ~st; }
            if (st == Status.Tough)
            {
                Card e = rt.PickEnemy("창의적 해결책 — 피해 3", true, true, true);   // 공격이 아닌 피해 효과라 경호 무시
                if (e != null) rt.DealDamage(e, 3, "창의적 해결책", true);
            }
            else if (st == Status.Stunned)
            {
                Card s = rt.PickSchemeForThreatRemoval(3);
                if (s != null) rt.RemoveThreat(s, 3, "창의적 해결책", false);
            }
            else
            {
                // 웨이브3 재검사 — 치료할 아이덴티티를 고른다(전에는 무조건 첫 플레이어).
                var ids = rt.Game.Players.Where(x => !x.Defeated && x.Identity != null).Select(x => x.Identity).ToList();
                Card id = ids.Count == 1 ? ids[0] : rt.PickCharacter("창의적 해결책 — 피해 3 치료", ids);
                if (id != null) rt.Heal(id, 3);
            }
        }
    }

    /// <summary>16156 — 붙잡기 — 피해 1 + 기절, 내 히어로 기절, 드로우 1.</summary>
    [CardHandler("16156", Trigger = CardTrigger.Event, Pack = "gmw")]
    public sealed class GmwMarket_16156 : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            Card e = rt.PickEnemy("붙잡기", true, true, true);   // 공격이 아닌 피해 효과라 경호 무시
            if (e != null)
            {
                rt.DealDamage(e, 1, "붙잡기");
                if (rt.EnemyAsSameCharacter(e) != null) rt.AddStatus(e, Status.Stunned, "기절");
            }
            if (rt.Identity != null) rt.AddStatus(rt.Identity, Status.Stunned, "기절");
            rt.Draw(1);
        }
    }

    /// <summary>16157 — 즉흥적으로 — 피해 1 + 혼란, 내 히어로 혼란, 드로우 1.</summary>
    [CardHandler("16157", Trigger = CardTrigger.Event, Pack = "gmw")]
    public sealed class GmwMarket_16157 : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            Card e = rt.PickEnemy("즉흥적으로", true, true, true);   // 공격이 아닌 피해 효과라 경호 무시
            if (e != null)
            {
                rt.DealDamage(e, 1, "즉흥적으로");
                if (rt.EnemyAsSameCharacter(e) != null) rt.AddStatus(e, Status.Confused, "혼란");
            }
            if (rt.Identity != null) rt.AddStatus(rt.Identity, Status.Confused, "혼란");
            rt.Draw(1);
        }
    }

    /// <summary>16159 — 위험에 맞서기 — 피해 5, 조우 덱 1장 버려 부스트 아이콘만큼 피해.</summary>
    [CardHandler("16159", Trigger = CardTrigger.Event, Pack = "gmw")]
    public sealed class GmwMarket_16159 : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            Card e = rt.PickEnemy("위험에 맞서기");
            // 구간16 P1 — (attack) 이벤트라 공격 경로로 준다(보복·파워 스톤·경호).
            if (e != null) rt.StrikeAndRetaliate(rt.Identity, e, 5, "위험에 맞서기", true);
            if (rt.Game.GameEnded) return;   // 구간16 근사 — 게임이 끝나면 후속 버리기·자해 없음
            // 구간14 재검수 A — 버린 카드 아이콘 세기는 보정 경유.
            Card top;
            int icons = rt.Game.V192DiscardTopBoost(out top);
            if (top != null)
                rt.Say($"위험에 맞서기: {top.Name}을(를) 버립니다. (부스트 아이콘 {icons})");
            if (icons > 0 && rt.Identity != null) rt.DealDamage(rt.Identity, icons, "위험에 맞서기");
        }
    }

    /// <summary>16160 — 위험을 무릅쓰고 — 피해 2, 위협 5 제거.</summary>
    [CardHandler("16160", Trigger = CardTrigger.Event, Pack = "gmw")]
    public sealed class GmwMarket_16160 : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            if (rt.Identity != null) rt.DealDamage(rt.Identity, 2, "위험을 무릅쓰고");
            if (rt.Game.GameEnded) return;
            // 구간16 E3 — (thwart) 능력이라 순찰 중에는 메인 음모가 후보에서 빠지고
            // 위기 중에도 메인 음모를 골라 선택이 헛되게 소실되지 않는다.
            Card s = rt.PickSchemeForThreatRemoval(5, true);
            if (s != null) rt.RemoveThreat(s, 5, "위험을 무릅쓰고", true);
        }
    }

    /// <summary>16161 — 적진으로 — 조우 덱 맨 위 2[per_hero]장을 보고 원하는 만큼 버린다.</summary>
    [CardHandler("16161", Trigger = CardTrigger.Event, Pack = "gmw")]
    public sealed class GmwMarket_16161 : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            int n = 2 * rt.PlayerCount;
            var peek = new List<Card>();
            for (int i = 0; i < n; i++)
            {
                Card c = rt.Game.TopEncounter();
                if (c == null) break;
                peek.Add(c);
            }
            if (peek.Count == 0) { rt.Draw(1); return; }
            while (peek.Count > 0)
            {
                var p = new ChoicePrompt { Title = "적진으로", Message = $"버릴 카드를 고르세요. (남은 {peek.Count}장)", CancelLabel = "그만 고른다" };
                foreach (Card c in peek) p.Add(c.Name, c);
                int pick = rt.Choose(p);
                if (pick < 0 || pick >= p.Options.Count) break;
                Card sel = p.Options[pick].Tag as Card;
                if (sel == null || !peek.Contains(sel)) break;
                peek.Remove(sel);
                rt.Say($"적진으로: {sel.Name}을(를) 버립니다.");
                rt.Game.ToEncounterDiscard(sel);
            }
            // 웨이브3 재검사 — 남은 카드는 각각 맨 위/맨 아래를 원하는 순서로 놓는다.
            // (전에는 전부 맨 위에 역순으로 쌓였다.)
            var toTop = new List<Card>();
            var toBottom = new List<Card>();
            foreach (Card c in peek)
            {
                var q = new ChoicePrompt { Title = "적진으로", Message = $"'{c.Name}'을(를) 조우 덱 어디에 둘까요?", PreviewCode = c.Def.Code, Cancelable = false };
                q.Add("맨 위"); q.Add("맨 아래");
                if (rt.Choose(q) == 1) toBottom.Add(c); else toTop.Add(c);
            }
            // 구간16 결정 — 맨 위/맨 아래 각각 원하는 순서로 놓는다(먼저 고른 카드가 더 위/아래).
            toTop = OrderEncounterPlacement(rt, toTop, "맨 위");
            toBottom = OrderEncounterPlacement(rt, toBottom, "맨 아래");
            foreach (Card c in toTop) c.Zone = Zone.EncounterDeck;
            foreach (Card c in toBottom) c.Zone = Zone.EncounterDeck;
            rt.Game.EncounterDeck.InsertRange(0, toTop);
            rt.Game.EncounterDeck.AddRange(toBottom);
            foreach (Card c in toTop) rt.Say($"적진으로: {c.Name}을(를) 조우 덱 맨 위에 둡니다.");
            foreach (Card c in toBottom) rt.Say($"적진으로: {c.Name}을(를) 조우 덱 맨 아래에 둡니다.");
            rt.Draw(1);
        }

        private static List<Card> OrderEncounterPlacement(CardRuntime rt, List<Card> cards, string where)
        {
            var ordered = new List<Card>();
            var rest = new List<Card>(cards);
            while (rest.Count > 1)
            {
                var q = new ChoicePrompt { Title = "적진으로", Message = $"조우 덱 {where}에 놓을 순서를 정하세요. ({ordered.Count + 1}번째)", Cancelable = false };
                foreach (Card c in rest) q.Add(c.Name, c);
                int pick = rt.Choose(q);
                if (pick < 0 || pick >= q.Options.Count) break;
                Card sel = q.Options[pick].Tag as Card;
                if (sel == null || !rest.Contains(sel)) break;
                rest.Remove(sel); ordered.Add(sel);
            }
            ordered.AddRange(rest);
            return ordered;
        }
    }

    /// <summary>16166 — 열렬한 결의 — 아군 하나 준비 + 드로우 1.</summary>
    [CardHandler("16166", Trigger = CardTrigger.Event, Pack = "gmw")]
    public sealed class GmwMarket_16166 : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            // 웨이브3 재검사 — '아군 캐릭터'는 다른 플레이어의 아이덴티티·동료도 포함한다.
            // 구간16 재검수 — 이미 준비된 아군도 대상이 될 수 있다(효과 없어도 개시 통일).
            var allies = GmwMarketHelp.FriendlyCharacters(rt);
            if (allies.Count > 0)
            {
                Card t = allies.Count == 1 ? allies[0] : rt.PickCharacter("열렬한 결의 — 준비시킬 캐릭터", allies, true);
                if (t != null) { rt.TryReady(t, "준비"); rt.Say($"{t.Name}을(를) 준비시킵니다."); }
            }
            rt.Draw(1);
        }
    }

    /// <summary>16168 — 보호 — 아군 최대 2명에게 강인함, 드로우 1.</summary>
    [CardHandler("16168", Trigger = CardTrigger.Event, Pack = "gmw")]
    public sealed class GmwMarket_16168 : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            // 웨이브3 재검사 — '최대 2명'이라 거절할 수 있고, 아군은 전 플레이어 기준이다.
            // 구간16 P8 — 강인함은 종류당 1장이 상한이라(RRG Status Cards, 콜로서스·
            // 루크 케이지 등 추가 보유 예외만 중첩) 이미 상한인 캐릭터는 후보에서 뺀다.
            // 전에는 골라도 아무 일도 일어나지 않고 로그도 없었다.
            var targets = GmwMarketHelp.FriendlyCharacters(rt)
                .Where(c => (c.Tough ? Math.Max(1, c.ToughCards) : 0) < rt.Game.W6ToughMax(c))
                .ToList();
            for (int i = 0; i < 2 && targets.Count > 0; i++)
            {
                Card t = GmwMarketHelp.PickOptional(rt, "보호 — 강인함", targets, "16168");
                if (t == null) break;
                targets.Remove(t);
                rt.AddStatus(t, Status.Tough, "강인함");
            }
            rt.Draw(1);
        }
    }

    /// <summary>16169 — 확실한 승부수 — 다음 카드 비용 -3.</summary>
    [CardHandler("16169", Trigger = CardTrigger.Event, Pack = "gmw")]
    public sealed class GmwMarket_16169 : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            rt.Game.GmwNextCardDiscount += 3;   // 웨이브3 재검사 — 이미 걸린 다음 카드 할인과 겹치면 합산
            rt.Say("확실한 승부수: 이번 페이즈 다음 카드 비용 -3");
        }
    }

    /// <summary>16174 — 대전략 — 최대 손패 크기까지 뽑고 게임에서 제거.</summary>
    [CardHandler("16174", Trigger = CardTrigger.Event, Pack = "gmw")]
    public sealed class GmwMarket_16174 : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            // 웨이브3 재검사 — 원문은 'Draw up to your maximum hand size'(한글 본문의 '1장'은 데이터 오류).
            rt.Game.DrawToMaxHand();
            GmwMarketHelp.RemoveFromGame(rt, card);
            rt.Say("대전략: 이 카드를 게임에서 제거합니다.");
        }
    }

    /// <summary>16175 — 해방된 힘 — 피해 5 · 위협 5, 게임에서 제거.</summary>
    [CardHandler("16175", Trigger = CardTrigger.Event, Pack = "gmw")]
    public sealed class GmwMarket_16175 : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            if (rt.Villain != null) rt.DealDamage(rt.Villain, 5, "해방된 힘", true);
            // 구간16 P12 — 위기 중에는 메인 음모를 후보에서 빼듯 직접 제거도 건너뛴다(선택 소실 방지).
            if (!rt.Game.GameEnded && (!rt.Game.CrisisInPlay || rt.Game.MtsIgnoreCrisis || rt.Game.Wave4IgnoresCrisis || rt.Game.W6IgnoresCrisis))
                rt.RemoveThreat(rt.MainScheme, 5, "해방된 힘", false);   // 저지가 아닌 직접 제거
            else if (!rt.Game.GameEnded) rt.Say("해방된 힘: 위기 아이콘 때문에 메인 음모의 위협은 제거할 수 없습니다.");
            GmwMarketHelp.RemoveFromGame(rt, card);
        }
    }

    /// <summary>16176 — 검증된 방법 — 플레이어 1명이 버린 더미에서 최대 3장.</summary>
    [CardHandler("16176", Trigger = CardTrigger.Event, Pack = "gmw")]
    public sealed class GmwMarket_16176 : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            PlayerState t = rt.PlayerCount > 1 ? rt.ChooseOnePlayer("검증된 방법", "플레이어 1명을 정합니다.") : rt.Active;
            if (t == null) t = rt.Active;
            using (rt.Game.As(t))
            {
                for (int i = 0; i < 3 && t.Discard.Any(x => x != card); i++)
                {
                    var p = new ChoicePrompt { Title = "검증된 방법", Message = "버린 더미에서 손에 넣을 카드를 고르세요.", CancelLabel = "그만" };
                    foreach (Card c in t.Discard.Where(x => x != card)) p.Add(c.Name, c);   // 웨이브3 재검사 — 이 카드 자신은 되가져올 수 없다
                    int pick = rt.Choose(p);
                    if (pick < 0 || pick >= p.Options.Count) break;
                    Card c2 = p.Options[pick].Tag as Card;
                    if (c2 == null) break;
                    t.Discard.Remove(c2);
                    c2.Zone = Zone.Hand;
                    t.Hand.Add(c2);
                    rt.Say($"검증된 방법: {c2.Name}을(를) 손에 넣습니다.");
                }
            }
            GmwMarketHelp.RemoveFromGame(rt, card);
        }
    }

    /// <summary>16177 — 삼중 위협 — 최대 3명 준비, 게임에서 제거.</summary>
    [CardHandler("16177", Trigger = CardTrigger.Event, Pack = "gmw")]
    public sealed class GmwMarket_16177 : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            // 웨이브3 재검사 — '최대 3명의 캐릭터'라 거절 가능하고 적 캐릭터도 대상이 될 수 있다.
            // 구간16 재검수 — 이미 준비된 캐릭터도 '최대 3명' 대상이 될 수 있다.
            var targets = GmwMarketHelp.FriendlyCharacters(rt);
            if (rt.Villain != null) targets.Add(rt.Villain);
            targets.AddRange(rt.Minions);
            for (int i = 0; i < 3 && targets.Count > 0; i++)
            {
                Card t = GmwMarketHelp.PickOptional(rt, "삼중 위협 — 준비", targets, "16177");
                if (t == null) break;
                targets.Remove(t);
                rt.TryReady(t, "준비");
                rt.Say($"{t.Name}을(를) 준비시킵니다.");
            }
            GmwMarketHelp.RemoveFromGame(rt, card);
        }
    }

    // ────────────────────────────────────────── 캠페인 마켓 업그레이드 발동 (16162~)

    /// <summary>16163 — 중포 — 각 적에게 1(밀라노면 빌런 +1).</summary>
    [CardHandler("16163", Trigger = CardTrigger.Activate, Pack = "gmw")]
    public sealed class GmwMarket_16163 : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card)
        {
            card.Exhausted = true;
            bool milano = GmwMarketHelp.ControlsMilano(rt);
            rt.Say("중포: 각각의 적에게 피해 1" + (milano ? " (밀라노 → 빌런 +1)" : ""));
            foreach (Card e in rt.Game.Enemies.ToList()) rt.DealDamage(e, 1, "중포");
            if (milano && rt.Villain != null && !rt.Game.GameEnded) rt.DealDamage(rt.Villain, 1, "중포");
        }
    }

    /// <summary>16164 — 초추진 장치 — 각 음모 위협 1(밀라노면 메인 +1).</summary>
    [CardHandler("16164", Trigger = CardTrigger.Activate, Pack = "gmw")]
    public sealed class GmwMarket_16164 : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card)
        {
            card.Exhausted = true;
            bool milano = GmwMarketHelp.ControlsMilano(rt);
            foreach (Card s in rt.SideSchemes.ToList()) rt.RemoveThreat(s, 1, "초추진 장치", false);
            // 구간16 P12 — 위기 중에는 메인 음모만 건너뛰고 부가 음모는 그대로 제거한다.
            if (!rt.Game.CrisisInPlay || rt.Game.MtsIgnoreCrisis || rt.Game.Wave4IgnoresCrisis || rt.Game.W6IgnoresCrisis)
                rt.RemoveThreat(rt.MainScheme, milano ? 2 : 1, "초추진 장치", false);
            else rt.Say("초추진 장치: 위기 아이콘 때문에 메인 음모의 위협은 제거할 수 없습니다.");
            rt.Say("초추진 장치: 각각의 음모에서 위협 1 제거" + (milano ? " · 메인 음모 +1" : ""));
        }
    }

    /// <summary>16165 — 반응로 코어 — 덱 2장(밀라노면 1장) 버리고 다음 이벤트 비용 -1.</summary>
    [CardHandler("16165", Trigger = CardTrigger.Activate, Pack = "gmw")]
    public sealed class GmwMarket_16165 : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card)
        {
            card.Exhausted = true;
            int n = GmwMarketHelp.ControlsMilano(rt) ? 1 : 2;
            rt.Game.DiscardTopCards(n, "반응로 코어");
            // 웨이브3 재검사 — '이번 턴 당신이 플레이하는 다음 이벤트'만 할인한다(아무 카드나 할인하던 문제).
            rt.Game.GmwAddNextEventDiscount(rt.Active.Index, 1);   // 구간16 결정 — 플레이어별 합산
            rt.Say("반응로 코어: 이번 턴 다음 이벤트 비용 -1");
        }
    }

    /// <summary>16170 — 화물칸 — 아군 피해 1 치료(밀라노면 아이덴티티 +1).</summary>
    [CardHandler("16170", Trigger = CardTrigger.Activate, Pack = "gmw")]
    public sealed class GmwMarket_16170 : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card)
        {
            card.Exhausted = true;
            // 웨이브3 재검사 — 아군 캐릭터는 전 플레이어 기준.
            // 구간16 P4 — 피해 0이어도 치료 대상 선택 창을 제시한다(회복 효과 개시 통일).
            var chars = GmwMarketHelp.FriendlyCharacters(rt);
            if (chars.Count > 0)
            {
                Card t = rt.PickCharacter("화물칸 — 치료", chars, true); // 구간16 재검수 — 대상 강제
                if (t != null) rt.Heal(t, 1);
            }
            if (GmwMarketHelp.ControlsMilano(rt) && rt.Identity != null) rt.Heal(rt.Identity, 1);
        }
    }

    /// <summary>16171 — 장착 레이저 — 피해 2(밀라노면 3).</summary>
    [CardHandler("16171", Trigger = CardTrigger.Activate, Pack = "gmw")]
    public sealed class GmwMarket_16171 : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card)
        {
            card.Exhausted = true;
            int dmg = GmwMarketHelp.ControlsMilano(rt) ? 3 : 2;
            Card t = rt.PickEnemy($"장착 레이저 — 피해 {dmg}", true, true, true, null, true); // 구간16 재검수 — 대상 강제   // 공격이 아닌 피해 효과라 경호 무시
            if (t != null) rt.DealDamage(t, dmg, "장착 레이저", dmg >= 3);
        }
    }

    /// <summary>16172 — 항법 기둥 — 카드 1장 버리고 1장 뽑기.</summary>
    [CardHandler("16172", Trigger = CardTrigger.Activate, Pack = "gmw")]
    public sealed class GmwMarket_16172 : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card)
        {
            // 웨이브3 재검사 — 버리기는 화살표 왼쪽 비용이다. 버릴 카드가 없으면 발동 자체가 안 된다.
            bool milano = GmwMarketHelp.ControlsMilano(rt);
            if (!milano && rt.Hand.Count == 0)
            {
                rt.Say("항법 기둥: 버릴 카드가 없어 발동할 수 없습니다.");
                return;
            }
            card.Exhausted = true;
            if (milano)
            {
                rt.Game.DiscardTopCards(1, "항법 기둥");
            }
            else
            {
                Card drop = rt.PickCharacter("항법 기둥 — 버릴 카드", new List<Card>(rt.Hand), true); // 구간16 재검수 — 비용 강제
                if (drop != null) rt.DiscardCardFromHand(drop);
            }
            rt.Draw(1);
        }
    }

    /// <summary>16173 — 조준 화면 — 음모 위협 2(밀라노면 3).</summary>
    [CardHandler("16173", Trigger = CardTrigger.Activate, Pack = "gmw")]
    public sealed class GmwMarket_16173 : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card)
        {
            card.Exhausted = true;
            int n = GmwMarketHelp.ControlsMilano(rt) ? 3 : 2;
            Card s = rt.PickSchemeForThreatRemoval(n, null, true); // 구간16 재검수 — 대상 강제
            if (s != null) rt.RemoveThreat(s, n, "조준 화면", false);   // 저지가 아닌 직접 제거
        }
    }

    // ────────────────────────────────────────── 바둔 형제단 · 함선 (조우)

    /// <summary>16065 — 바둔 공병 — 교전/활성화 뒤 바둔 함선 충전.</summary>
    [CardHandler("16065", Trigger = CardTrigger.MinionEnter, Pack = "gmw")]
    public sealed class GmwMinion_16065 : IMinionEnterHandler
    {
        public void OnMinionEnter(CardRuntime rt, Card minion)
        {
            if (!rt.Game.IsTextBlanked(minion)) rt.Game.GmwChargeUp("바둔 공병"); // 구간15 재검수 — 본문 무효 검사
        }
    }

    /// <summary>16076 — 눈에 띄지 않는 상자 — 조종 중인 비용 최저 카드를 수집품에.</summary>
    [CardHandler("16076", Trigger = CardTrigger.Treachery, Pack = "gmw")]
    public sealed class GmwTreachery_16076 : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery)
        {
            // 웨이브3 재검사 — 영속 카드는 플레이를 떠날 수 없어 후보가 아니고,
            //  최저 비용 동률이면 플레이어가 고른다.
            var cards = rt.Play.Where(c => !c.Def.Permanent &&
                (c.Def.Kind == CardType.Ally || c.Def.Kind == CardType.Upgrade || c.Def.Kind == CardType.Support)).ToList();
            if (cards.Count == 0)
            {
                rt.Say("눈에 띄지 않는 상자: 카드를 고를 수 없습니다 → 쇄도");
                rt.Game.Surge("눈에 띄지 않는 상자");
                return;
            }
            int low = cards.Min(c => c.Def.Cost);
            var tied = cards.Where(c => c.Def.Cost == low).ToList();
            Card t = tied.Count == 1 ? tied[0] : rt.PickCharacter("눈에 띄지 않는 상자 — 수집품에 넣을 카드", tied, true);
            if (t == null) t = tied[0];
            rt.Say($"눈에 띄지 않는 상자: {t.Name}을(를) 수집품에 넣습니다.");
            rt.Game.GmwPutIntoCollection(t);
        }
    }

    /// <summary>16077 — 우주를 보다 — 손에서 비용 최고 카드를 수집품에 넣거나 버리고 위협.</summary>
    [CardHandler("16077", Trigger = CardTrigger.Treachery, Pack = "gmw")]
    public sealed class GmwTreachery_16077 : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery)
        {
            if (rt.Hand.Count == 0) { rt.Say("우주를 보다: 손에 카드가 없습니다."); return; }
            // 웨이브3 재검사 — 최고 비용 동률이면 플레이어가 어느 카드를 쓸지 고른다.
            int high = rt.Hand.Max(c => c.Def.Cost);
            var tied = rt.Hand.Where(c => c.Def.Cost == high).ToList();
            Card top = tied.Count == 1 ? tied[0] : rt.PickCharacter("우주를 보다 — 비용이 가장 높은 카드", tied, true);
            if (top == null) top = tied[0];
            var p = new ChoicePrompt { Title = "우주를 보다", Message = $"손에서 비용이 가장 높은 카드: {top.Name}", PreviewCode = "16077", Cancelable = false };
            p.Add("수집품에 넣는다");
            p.Add($"버리고 메인 음모에 위협 {Math.Max(0, top.Def.Cost)}");
            if (rt.Choose(p) == 0) rt.Game.GmwPutIntoCollection(top);
            else
            {
                rt.DiscardCardFromHand(top);
                rt.Game.PlaceThreat(rt.MainScheme, Math.Max(0, top.Def.Cost), "우주를 보다");
            }
        }
    }

    /// <summary>16078 — 잠시 머물러라 — 일상/히어로 형태별 효과.</summary>
    [CardHandler("16078", Trigger = CardTrigger.Treachery, Pack = "gmw")]
    public sealed class GmwTreachery_16078 : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery)
        {
            if (rt.Game.GmwScenarioKey != "collector1")
            {
                rt.Say("잠시 머물러라: 이 시나리오에서는 특별한 효과가 없습니다.");
                return;
            }
            if (rt.Form == Form.AlterEgo)
            {
                // 구간15 P3 — 결제를 취소하면 수집품으로 넘어가지 않고 선택을 다시 묻는다.
                while (true)
                {
                    bool canPay = GmwShipPay.GmwCanPay(rt, "pp");
                    bool canDeck = rt.Deck.Count > 0 || rt.Discard.Count > 0;
                    var p = new ChoicePrompt { Title = "잠시 머물러라", Message = "[physical][physical] 자원을 소비하거나 덱 맨 위 카드를 수집품에 넣습니다.", PreviewCode = "16078", Cancelable = false };
                    p.Add("[physical][physical] 소비", null, null, canPay);
                    p.Add("덱 맨 위 카드를 수집품에", null, null, canDeck);
                    int pick = rt.Choose(p);
                    if (pick == 0 && canPay)
                    {
                        if (!GmwShipPay.GmwPay(rt, treachery, "pp")) continue;
                        rt.Say("잠시 머물러라: 육체 자원 2개를 소비합니다.");
                        break;
                    }
                    // 구간15 P7 — 덱이 비었으면 재섞은 뒤 맨 위 카드를 넣는다.
                    if (rt.Deck.Count == 0) rt.Game.RefillPlayerDeckIfEmpty();
                    if (rt.Deck.Count > 0)
                    {
                        Card top = rt.Deck[0];
                        rt.Deck.RemoveAt(0);
                        rt.Game.GmwPutIntoCollection(top);
                    }
                    break;
                }
            }
            else
            {
                // v3.15.11 — 인쇄대로 '공격 +1'로 공격하고, 이 공격으로 피해를 받았다면 덱 맨 위를 수집품에.
                rt.Say("잠시 머물러라: 컬렉터가 공격 +1로 당신을 공격합니다.");
                int before = rt.Identity != null ? rt.Identity.Damage : 0;
                // 웨이브3 재검사 — "Collector attacks you with +1 ATK"는 부스트 카드를 받는
                //  정식 공격 활성화다(전에는 부스트 없이 고정 피해로 때렸다).
                if (rt.Game.Villain != null)
                    rt.Game.VillainAttacks("잠시 머물러라", false, 1);
                if (!rt.Game.GameEnded && rt.Identity != null && rt.Identity.Damage > before)
                {
                    if (rt.Deck.Count == 0) rt.Game.RefillPlayerDeckIfEmpty();   // 구간15 P7
                    if (rt.Deck.Count == 0) return;
                    Card top = rt.Deck[0];
                    rt.Deck.RemoveAt(0);
                    rt.Say("잠시 머물러라: 공격으로 피해를 받아 덱 맨 위 카드를 수집품에 넣습니다.");
                    rt.Game.GmwPutIntoCollection(top);
                }
            }
        }
    }

    /// <summary>16079 — 허를 찔림 — 업그레이드·서포트 하나 버리기(없으면 쇄도).</summary>
    [CardHandler("16079", Trigger = CardTrigger.Treachery, Pack = "gmw")]
    public sealed class GmwTreachery_16079 : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery)
        {
            // 웨이브3 재검사 — 영속 업그레이드/서포트만 있으면 버릴 수 없으므로 쇄도다.
            var cards = rt.Game.HoodControlledCards(CardType.Upgrade, CardType.Support)
                .Where(c => !c.Def.Permanent).ToList();   // 구간3 — 동료 장착 포함
            if (cards.Count == 0)
            {
                rt.Say("허를 찔림: 버릴 업그레이드/서포트가 없습니다 → 쇄도");
                rt.Game.Surge("허를 찔림");
                return;
            }
            Card t = rt.PickCharacter("허를 찔림 — 버릴 카드", cards, true);
            if (t == null) t = cards[0];
            rt.Game.DiscardFromPlay(t, "허를 찔림");
        }
    }

    /// <summary>16100 — 배럴 롤 — 선동 1 · 쇄도 · 회피 카운터 +1.</summary>
    [CardHandler("16100", Trigger = CardTrigger.Treachery, Pack = "gmw")]
    public sealed class GmwTreachery_16100 : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery)
        {
            rt.Game.PlaceThreat(rt.MainScheme, 1, "배럴 롤 (선동)");
            rt.Game.GmwNebulaShipTick();
        }
    }

    /// <summary>16117 — 바둔 암살자 — 교전 뒤 공격 +2로 공격.</summary>
    [CardHandler("16117", Trigger = CardTrigger.MinionEnter, Pack = "gmw")]
    public sealed class GmwMinion_16117 : IMinionEnterHandler
    {
        public void OnMinionEnter(CardRuntime rt, Card minion)
        {
            if (rt.Game.IsTextBlanked(minion)) return; // 구간16 재검수 — 본문 무효면 강제 반응 없음
            if (rt.Form != Form.Hero) { rt.Say("바둔 암살자: 일상 형태라 공격하지 않습니다."); return; }
            rt.Say("바둔 암살자: 교전한 뒤 공격 +2로 공격합니다.");
            // 웨이브3 GMW 재검사 — 직접 피해가 아니라 정식 공격(방어·보복·장착 보정 적용).
            rt.Game.MinionAttack(minion, false, false, 2);
        }
    }

    /// <summary>16118 — 바둔 병졸 — 다른 하수인이 없으면 조우 카드 1장.</summary>
    [CardHandler("16118", Trigger = CardTrigger.MinionEnter, Pack = "gmw")]
    public sealed class GmwMinion_16118 : IMinionEnterHandler
    {
        public void OnMinionEnter(CardRuntime rt, Card minion)
        {
            if (rt.Game.IsTextBlanked(minion)) return; // 구간16 재검수 — 본문 무효면 강제 반응 없음
            int others = rt.Minions.Count(m => m != minion && m.EngagedWith == rt.Active);
            if (others > 0) return;
            rt.Say("바둔 병졸: 다른 하수인이 없어 뒷면 조우 카드 1장을 받습니다.");
            // 웨이브3 GMW 재검사 — 즉시 공개가 아니라 뒷면 조우 카드를 받는다.
            rt.Game.Wave3GiveFacedownEncounter(rt.Active, "바둔 병졸");
        }
    }

    /// <summary>16109 — 유니버설 웨폰 장착 — 로난에게.</summary>
    [CardHandler("16109", Trigger = CardTrigger.Attach, Pack = "gmw")]
    public sealed class GmwAttach_16109 : IAttachHandler
    {
        public bool Attach(CardRuntime rt, Card attachment)
        {
            if (rt.Villain == null) return false;
            attachment.Zone = Zone.Play;
            attachment.Host = rt.Villain;
            rt.Villain.Attachments.Add(attachment);
            rt.Say("유니버설 웨폰: 고발자 로난에게 장착합니다. (확고)");
            return true;
        }
    }

    /// <summary>16113 — 우월한 전술 — 파워 스톤을 로난에게, 이미 있으면 위협.</summary>
    [CardHandler("16113", Trigger = CardTrigger.SideSchemeEnter, Pack = "gmw")]
    public sealed class GmwSideScheme_16113 : ISideSchemeEnterHandler
    {
        public void OnSideSchemeEnter(CardRuntime rt, Card scheme)
        {
            if (!rt.IsRevealed) return;   // v3.15.8 — When Revealed 전용: 찾아서 놓기(put into play)에는 발동하지 않는다
            Card stone = rt.Game.GmwPowerStoneCard();
            bool already = rt.Villain != null && rt.Villain.Attachments.Any(a => a.Def.Code == "16149");
            if (already)
            {
                rt.Game.PlaceThreat(scheme, rt.PlayerCount, "우월한 전술");
            }
            else if (stone != null && rt.Villain != null)
            {
                if (stone.Host != null) stone.Host.Attachments.Remove(stone);
                stone.Zone = Zone.Play;
                stone.Host = rt.Villain;
                rt.Villain.Attachments.Add(stone);
                rt.Say("우월한 전술: 파워 스톤을 고발자 로난에게 장착합니다.");
                rt.Game.RecalcIdentity();
            }
        }
    }

    /// <summary>16114 — 일편단심의 분노 — 로난이 파워 스톤 조종자를 공격.</summary>
    [CardHandler("16114", Trigger = CardTrigger.Treachery, Pack = "gmw")]
    public sealed class GmwTreachery_16114 : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery)
        {
            PlayerState holder = rt.Game.Players.FirstOrDefault(p => p.Identity != null && p.Identity.Attachments.Any(a => a.Def.Code == "16149"));
            if (holder == null)
            {
                rt.Say("일편단심의 분노: 파워 스톤을 조종하는 플레이어가 없습니다 → 쇄도");
                rt.Game.Surge("일편단심의 분노");
                return;
            }
            rt.Say($"일편단심의 분노: 로난이 {holder.Label}을(를) 공격합니다. (일상 형태라도)");
            // 웨이브3 GMW 재검사 — 부스트 카드·추가 부스트·광신이 붙는 정식 활성화 공격.
            using (rt.Game.As(holder))
            {
                rt.Game.VillainAttacks("일편단심의 분노");
            }
            if (!rt.Game.LastVillainAttackMade && !rt.Game.GameEnded)
            {
                rt.Say("일편단심의 분노: 공격이 이루어지지 않아 쇄도를 얻습니다.");
                rt.Game.Surge("일편단심의 분노");
            }
        }
    }

    /// <summary>16115 — 크리 생리학 — 로난에게 강인함, 이미 있으면 피해 1.</summary>
    [CardHandler("16115", Trigger = CardTrigger.Treachery, Pack = "gmw")]
    public sealed class GmwTreachery_16115 : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery)
        {
            if (rt.Villain == null) return;
            // 웨이브3 GMW 재검사 — 이미 강인함이면 로난이 아니라 당신이 피해 1을 받는다.
            if (rt.Villain.Tough) { if (rt.Identity != null) rt.DealDamage(rt.Identity, 1, "크리 생리학"); }
            else rt.AddStatus(rt.Villain, Status.Tough, "강인함");
        }
    }

    /// <summary>16116 — "너는 고발당했다!" — 일상: 암약 +1, 히어로: 공격 +1.</summary>
    [CardHandler("16116", Trigger = CardTrigger.Treachery, Pack = "gmw")]
    public sealed class GmwTreachery_16116 : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery)
        {
            if (rt.Villain == null) return;
            // 웨이브3 GMW 재검사 — 부스트·방어·기절/혼란이 적용되는 정식 활성화.
            if (rt.Form == Form.AlterEgo)
            {
                rt.Say("\"너는 고발당했다!\": 로난이 암약 +1로 암약합니다.");
                rt.Game.VillainScheming("\"너는 고발당했다!\"", 1);
            }
            else
            {
                rt.Say("\"너는 고발당했다!\": 로난이 공격 +1로 당신을 공격합니다.");
                rt.Game.VillainAttacks("\"너는 고발당했다!\"", false, 1);
            }
        }
    }


    /// <summary>웨이브3 GMW 재검사 — 유물 장착 대상: 현재 ATK/SCH가 가장 높거나 낮은 적, 동률이면 플레이어가 고른다.</summary>
    internal static class GmwArtifactAttach
    {
        public static int AtkOf(CardRuntime rt, Card e)
        {
            if (e == rt.Villain) return rt.Game.VillainAtk;
            int v = Math.Max(0, e.Def.Atk) + rt.Game.GmwAlarmBonus() + rt.Game.Wave3EnemyAtkBonus();
            foreach (Card a in e.Attachments) if (a.Def != null) v += a.Def.Atk;
            return Math.Max(0, v);
        }
        public static int SchOf(CardRuntime rt, Card e)
        {
            if (e == rt.Villain) return rt.Game.VillainScheme;
            int v = Math.Max(0, e.Def.Sch);
            foreach (Card a in e.Attachments) if (a.Def != null) v += a.Def.Sch;
            return Math.Max(0, v);
        }
        public static bool Attach(CardRuntime rt, Card attachment, bool useAtk, bool highest, string label)
        {
            var enemies = rt.Game.Enemies.Where(e => e != null && e.Def != null).ToList();
            if (enemies.Count == 0) return false;
            Func<Card, int> val = e => useAtk ? AtkOf(rt, e) : SchOf(rt, e);
            int best = highest ? enemies.Max(val) : enemies.Min(val);
            var tied = enemies.Where(e => val(e) == best).ToList();
            Card t = tied.Count == 1 ? tied[0] : (rt.PickCharacter(label + " — 장착 대상", tied, true) ?? tied[0]);
            attachment.Zone = Zone.Play;
            attachment.Host = t;
            t.Attachments.Add(attachment);
            rt.Say($"{label}: {(useAtk ? "공격" : "암약")}이 가장 {(highest ? "높은" : "낮은")} {t.Name}에게 장착합니다. ({best})");
            return true;
        }
    }

    /// <summary>16122 — 헤라클레스의 망토 — 공격이 가장 낮은 적에게.</summary>
    [CardHandler("16122", Trigger = CardTrigger.Attach, Pack = "gmw")]
    public sealed class GmwAttach_16122 : IAttachHandler
    {
        public bool Attach(CardRuntime rt, Card attachment)
        {
            return GmwArtifactAttach.Attach(rt, attachment, true, false, "헤라클레스의 망토");
        }
    }

    /// <summary>16124 — 비욘더의 블레이저 — 암약이 가장 높은 적에게.</summary>
    [CardHandler("16124", Trigger = CardTrigger.Attach, Pack = "gmw")]
    public sealed class GmwAttach_16124 : IAttachHandler
    {
        public bool Attach(CardRuntime rt, Card attachment)
        {
            return GmwArtifactAttach.Attach(rt, attachment, false, true, "비욘더의 블레이저");
        }
    }

    /// <summary>16126 — 반다르의 힘 지팡이 — 암약이 가장 낮은 적에게.</summary>
    [CardHandler("16126", Trigger = CardTrigger.Attach, Pack = "gmw")]
    public sealed class GmwAttach_16126 : IAttachHandler
    {
        public bool Attach(CardRuntime rt, Card attachment)
        {
            return GmwArtifactAttach.Attach(rt, attachment, false, false, "반다르의 힘 지팡이");
        }
    }

    /// <summary>16131 — 크리 전투 갑옷 — 공격이 가장 높은 적에게.</summary>
    [CardHandler("16131", Trigger = CardTrigger.Attach, Pack = "gmw")]
    public sealed class GmwAttach_16131 : IAttachHandler
    {
        public bool Attach(CardRuntime rt, Card attachment)
        {
            return GmwArtifactAttach.Attach(rt, attachment, true, true, "크리 전투 갑옷");
        }
    }

    /// <summary>16127 — 후자다르 군주의 알 — 격파 시 준비.</summary>
    [CardHandler("16127", Trigger = CardTrigger.SideSchemeDefeat, Pack = "gmw")]
    public sealed class GmwSideScheme_16127 : ISideSchemeDefeatHandler
    {
        public void OnSideSchemeDefeated(CardRuntime rt, Card scheme)
        {
            // 웨이브3 GMW 재검사 — "may ready": 준비시킬지 고른다.
            // 구간16 P4 — 이미 준비돼 있어도 선택 창은 제시한다(고르면 아무 일도 없음).
            if (rt.Identity == null) return;
            var p = new ChoicePrompt { Title = "후자다르 군주의 알", Message = "아이덴티티를 준비시킬까요?", PreviewCode = "16127", CancelLabel = "넘어간다" };
            p.Add("아이덴티티를 준비시킨다");
            if (rt.Choose(p) != 0) return;
            if (rt.Identity.Exhausted) rt.Game.TryReady(rt.Identity, "카드 효과");   // 구간12 — 11016 등 준비 대체·금지 적용
            rt.Say("후자다르 군주의 알: 아이덴티티를 준비시킵니다.");
        }
    }

    /// <summary>16128 — 마법 찻주전자 — 격파 시 피해 4 치료.</summary>
    [CardHandler("16128", Trigger = CardTrigger.SideSchemeDefeat, Pack = "gmw")]
    public sealed class GmwSideScheme_16128 : ISideSchemeDefeatHandler
    {
        public void OnSideSchemeDefeated(CardRuntime rt, Card scheme)
        {
            if (rt.Identity == null) return;   // 구간16 P4 — 피해 0이어도 치료 선택 창 제시
            var p = new ChoicePrompt { Title = "마법 찻주전자", Message = "아이덴티티의 피해 4점을 치료할까요?", PreviewCode = "16128", CancelLabel = "넘어간다" };
            p.Add("피해 4점을 치료한다");
            if (rt.Choose(p) == 0) rt.Heal(rt.Identity, 4);
        }
    }

    /// <summary>16129 — 철학자의 돌 — 격파 시 카드 2장.</summary>
    [CardHandler("16129", Trigger = CardTrigger.SideSchemeDefeat, Pack = "gmw")]
    public sealed class GmwSideScheme_16129 : ISideSchemeDefeatHandler
    {
        public void OnSideSchemeDefeated(CardRuntime rt, Card scheme)
        {
            var p = new ChoicePrompt { Title = "철학자의 돌", Message = "카드 2장을 뽑을까요?", PreviewCode = "16129", CancelLabel = "넘어간다" };
            p.Add("카드 2장을 뽑는다");
            if (rt.Choose(p) == 0) rt.Draw(2);
        }
    }

    /// <summary>16130 — 수정 구슬 — 격파 시 손에서 카드 1장 비용 -3 플레이.</summary>
    [CardHandler("16130", Trigger = CardTrigger.SideSchemeDefeat, Pack = "gmw")]
    public sealed class GmwSideScheme_16130 : ISideSchemeDefeatHandler
    {
        public void OnSideSchemeDefeated(CardRuntime rt, Card scheme)
        {
            // 웨이브3 GMW 재검사 — 다음 카드 할인이 아니라 지금 손에서 1장을 비용 -3으로 플레이한다.
            if (rt.Hand.Count == 0) { rt.Say("수정 구슬: 손에 플레이할 카드가 없습니다."); return; }
            var p = new ChoicePrompt { Title = "수정 구슬", Message = "손에서 카드 1장을 자원 비용 -3으로 플레이할 수 있습니다.", PreviewCode = "16130", CancelLabel = "넘어간다" };
            foreach (Card c in rt.Hand) p.Add(c.Name, c);
            int pick = rt.Choose(p);
            if (pick < 0 || pick >= rt.Hand.Count) return;
            Card chosen = rt.Hand[pick];
            int priorDiscount = rt.Game.GmwNextCardDiscount;
            rt.Game.GmwNextCardDiscount = priorDiscount + 3;   // 구간16 결정 — 기존 할인과 합친다
            rt.Game.PlayCard(chosen);
            // 플레이가 취소·차단돼 손에 남아 있으면 이번 할인만 거두고 기존 할인은 남긴다.
            if (rt.Hand.Contains(chosen)) rt.Game.GmwNextCardDiscount = priorDiscount;
        }
    }

    /// <summary>16138 — 해적 사령관 — 공격 뒤 손에서 카드 1장 제거.</summary>
    [CardHandler("16138", Trigger = CardTrigger.MinionEnter, Pack = "gmw")]
    public sealed class GmwMinion_16138 : IMinionEnterHandler
    {
        public void OnMinionEnter(CardRuntime rt, Card minion)
        {
            rt.Say("해적 사령관: 공격 뒤 손에서 카드 1장을 무작위로 게임에서 제거합니다. (신속 공격에서 처리)");
        }
    }

    /// <summary>16141 — 도둑의 명예 — 범죄자 하수인이 나올 때까지 버린다.</summary>
    [CardHandler("16141", Trigger = CardTrigger.Treachery, Pack = "gmw")]
    public sealed class GmwTreachery_16141 : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery)
        {
            // 구간16 P14 — 탐색 상한 제거 + 덱 버리기 멈춤 통일: 지금 덱 범위에서만
            // 버리고, 덱이 비면 그 자리에서 끝난 뒤 재섞기+가속(DiscardEncounterUntil).
            Card found = rt.Game.DiscardEncounterUntil(
                c => c.Def.Kind == CardType.Minion && rt.HasTrait(c, "Criminal"), "도둑의 명예");
            if (found != null)
            {
                rt.Game.PutMinion(found);
                if (rt.Minions.Contains(found)) rt.AddStatus(found, Status.Tough, "강인함");
                // 웨이브3 GMW 재검사 — 뒷면 부스트는 버리지 않고 다음 활성화에 쓴다.
                if (rt.Villain != null) rt.Game.MtsGiveFacedownBoost("도둑의 명예");
            }
            else rt.Say("도둑의 명예: 범죄자 하수인을 찾지 못했습니다.");
        }
    }

    /// <summary>16143 — 무법 함선 — 빌런 페이즈 끝 각 플레이어 피해 1.</summary>
    [CardHandler("16143", Trigger = CardTrigger.SideSchemeEnter, Pack = "gmw")]
    public sealed class GmwEnv_16143 : ISideSchemeEnterHandler
    {
        public void OnSideSchemeEnter(CardRuntime rt, Card scheme)
        {
            rt.Say("무법 함선: 빌런 페이즈가 끝날 때 각 플레이어에게 피해 1.");
        }
    }

    /// <summary>16145 — 사각지대: 밀라노 소진 / [physical][physical] / 첫 번째 플레이어 기절.</summary>
    [CardHandler("16145", Trigger = CardTrigger.Treachery, Pack = "gmw")]
    public sealed class GmwTreachery_16145 : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery)
        {
            // 구간16 P3 — 지불을 취소하면 제3선택지로 흘러가지 않고 선택을 다시 묻는다.
            while (true)
            {
                Card milano = rt.Game.GmwMilano;
                var p = new ChoicePrompt { Title = "사각지대", Message = "다음 중 하나를 정합니다.", PreviewCode = "16145", Cancelable = false };
                p.Add("밀라노를 소진합니다", "milano", null, milano != null && !milano.Exhausted);
                p.Add("[physical][physical] 자원을 소비합니다", "pay", null, GmwShipPay.GmwCanPay(rt, "pp"));
                p.Add("첫 번째 플레이어를 기절시킵니다", "stun");
                int pick = GmwShipPay.PickOrFirstEnabled(rt, p);
                if (pick == 0 && milano != null && !milano.Exhausted)
                {
                    milano.Exhausted = true;
                    rt.Say("사각: 밀라노를 소진합니다.");
                    return;
                }
                if (pick == 1)
                {
                    if (!GmwShipPay.GmwPay(rt, treachery, "pp")) continue;
                    rt.Say("사각: 육체 자원 2개를 소비합니다.");
                    return;
                }
                PlayerState fp = rt.Game.FirstPlayerOrFirst();
                if (fp != null && fp.Identity != null)
                {
                    using (rt.Game.As(fp)) rt.AddStatus(fp.Identity, Status.Stunned, "기절");
                    rt.Say("사각: 첫 번째 플레이어가 기절합니다.");
                }
                return;
            }
        }
    }

    /// <summary>16146 — 선체 파손: 밀라노 소진 / [mental][mental] / 첫 번째 플레이어 피해 3.</summary>
    [CardHandler("16146", Trigger = CardTrigger.Treachery, Pack = "gmw")]
    public sealed class GmwTreachery_16146 : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery)
        {
            // 구간16 P3 — 지불 취소 시 선택 다시 묻기(제3선택지 낙하 금지).
            while (true)
            {
                Card milano = rt.Game.GmwMilano;
                var p = new ChoicePrompt { Title = "선체 파손", Message = "다음 중 하나를 정합니다.", PreviewCode = "16146", Cancelable = false };
                p.Add("밀라노를 소진합니다", "milano", null, milano != null && !milano.Exhausted);
                p.Add("[mental][mental] 자원을 소비합니다", "pay", null, GmwShipPay.GmwCanPay(rt, "mm"));
                p.Add("첫 번째 플레이어에게 피해 3점", "damage");
                int pick = GmwShipPay.PickOrFirstEnabled(rt, p);
                if (pick == 0 && milano != null && !milano.Exhausted)
                {
                    milano.Exhausted = true;
                    rt.Say("선체 파손: 밀라노를 소진합니다.");
                    return;
                }
                if (pick == 1)
                {
                    if (!GmwShipPay.GmwPay(rt, treachery, "mm")) continue;
                    rt.Say("선체 파손: 정신 자원 2개를 소비합니다.");
                    return;
                }
                PlayerState fp = rt.Game.FirstPlayerOrFirst();
                if (fp != null && fp.Identity != null)
                {
                    using (rt.Game.As(fp)) rt.DealDamage(fp.Identity, 3, "선체 파손");
                    rt.Say("선체 파손: 첫 번째 플레이어에게 피해 3.");
                }
                return;
            }
        }
    }

    /// <summary>16147 — 동력 흡수: 밀라노 소진 / [energy][energy] / 첫 번째 플레이어 손패 무작위 1장.</summary>
    [CardHandler("16147", Trigger = CardTrigger.Treachery, Pack = "gmw")]
    public sealed class GmwTreachery_16147 : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery)
        {
            // 구간16 P3 — 지불 취소 시 선택 다시 묻기(제3선택지 낙하 금지).
            while (true)
            {
                Card milano = rt.Game.GmwMilano;
                var p = new ChoicePrompt { Title = "동력 흡수", Message = "다음 중 하나를 정합니다.", PreviewCode = "16147", Cancelable = false };
                p.Add("밀라노를 소진합니다", "milano", null, milano != null && !milano.Exhausted);
                p.Add("[energy][energy] 자원을 소비합니다", "pay", null, GmwShipPay.GmwCanPay(rt, "ee"));
                p.Add("첫 번째 플레이어의 손에서 카드 1장을 무작위로 버립니다", "discard");
                int pick = GmwShipPay.PickOrFirstEnabled(rt, p);
                if (pick == 0 && milano != null && !milano.Exhausted)
                {
                    milano.Exhausted = true;
                    rt.Say("동력 흡수: 밀라노를 소진합니다.");
                    return;
                }
                if (pick == 1)
                {
                    if (!GmwShipPay.GmwPay(rt, treachery, "ee")) continue;
                    rt.Say("동력 흡수: 에너지 자원 2개를 소비합니다.");
                    return;
                }
                PlayerState fp = rt.Game.FirstPlayerOrFirst();
                if (fp != null)
                {
                    using (rt.Game.As(fp))
                    {
                        if (fp.Hand.Count > 0)
                        {
                            Card lost = fp.Hand[rt.Game.Rng.Next(fp.Hand.Count)];
                            rt.Game.DiscardFromHand(lost, "동력 흡수");
                            rt.Say($"동력 흡수: 첫 번째 플레이어의 손에서 {lost.Name}을(를) 무작위로 버립니다.");
                        }
                        else rt.Say("동력 흡수: 첫 번째 플레이어의 손패가 없습니다.");
                    }
                }
                return;
            }
        }
    }

    /// <summary>GMW 함선 명령 공용 — 자원 2개를 낼 수 있는가 / 실제로 낸다.</summary>
    internal static class GmwShipPay
    {
    public static bool GmwCanPay(CardRuntime rt, string mix)
    {
        int e = 0, m = 0, ph = 0, wild = 0;
        foreach (ResourceOption o in rt.Game.BuildPaymentOptions(null))
        {
            if (o.Type == "wild") wild += o.Value;
            else if (o.Type == "energy") e += o.Value;
            else if (o.Type == "mental") m += o.Value;
            else if (o.Type == "physical") ph += o.Value;
        }
        foreach (char ch in mix)
        {
            if (ch == 'e' && e > 0) e--;
            else if (ch == 'm' && m > 0) m--;
            else if (ch == 'p' && ph > 0) ph--;
            else if (wild > 0) wild--;
            else return false;
        }
        return true;
    }

    public static bool GmwPay(CardRuntime rt, Card card, string mix)
    {
        var req = new PaymentRequest
        {
            Title = card.Def.Ko,
            Message = "자원을 소비합니다.",
            Card = card.Def,
            Cost = mix.Length,
            RequireMix = mix
        };
        req.Options.AddRange(rt.Game.BuildPaymentOptions(null));
        PaymentResult pay = rt.Game.Ui.Pay(req);
        if (pay == null || pay.Cancelled) return false;
        if (!Game.PaymentMeets(req, pay)) return false;
        rt.Game.ApplyPayment(pay, mix.Length);
        return true;
    }

    public static int PickOrFirstEnabled(CardRuntime rt, ChoicePrompt p)
    {
        int pick = rt.Choose(p);
        if (pick >= 0) return pick;
        for (int i = 0; i < p.Options.Count; i++) if (p.Options[i].Enabled) return i;
        return 0;
    }
    }

    /// <summary>16148 — 특급 배송 — 밀라노 소진 안 하면 빌런이 암약/공격 +1.</summary>
    [CardHandler("16148", Trigger = CardTrigger.Treachery, Pack = "gmw")]
    public sealed class GmwTreachery_16148 : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery)
        {
            Card milano = rt.Game.GmwMilano;
            var p = new ChoicePrompt { Title = "특급 배송", Message = "밀라노를 소진할까요? 그렇게 하지 않으면 빌런이 더 강해집니다.", PreviewCode = "16148", Cancelable = false, CancelLabel = null };
            p.Add("밀라노를 소진한다", null, null, milano != null && !milano.Exhausted);
            p.Add("그대로 둔다");
            if (rt.Choose(p) == 0 && milano != null && !milano.Exhausted)
            {
                milano.Exhausted = true;
                rt.Say("특급 배송: 밀라노를 소진합니다.");
                return;
            }
            // 웨이브3 GMW 재검사 — 부스트·방어·기절/혼란이 적용되는 정식 활성화.
            if (rt.Form == Form.AlterEgo)
            {
                rt.Say("특급 배송: 빌런이 암약 +1로 암약합니다.");
                rt.Game.VillainScheming("특급 배송", 1);
            }
            else
            {
                rt.Say("특급 배송: 빌런이 공격 +1로 공격합니다.");
                rt.Game.VillainAttacks("특급 배송", false, 1);
            }
        }
    }

    /// <summary>16184 — 추격 중 — 피해 2 또는 손에서 카드 1장 버리기.</summary>
    [CardHandler("16184", Trigger = CardTrigger.Treachery, Pack = "gmw")]
    public sealed class GmwTreachery_16184 : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery)
        {
            var p = new ChoicePrompt { Title = "추격 중", Message = "다음 중 하나를 정합니다.", PreviewCode = "16184", Cancelable = false };
            p.Add("피해 2점을 받는다");
            p.Add("손에서 카드 1장을 무작위로 버린다", null, null, rt.Hand.Count > 0);
            if (rt.Choose(p) == 0 || rt.Hand.Count == 0)
            {
                if (rt.Identity != null) rt.DealDamage(rt.Identity, 2, "추격 중");
            }
            else
            {
                Card lost = rt.Hand[rt.Game.Rng.Next(rt.Hand.Count)];
                rt.DiscardCardFromHand(lost, "추격 중");
                rt.Say($"추격 중: {lost.Name}을(를) 무작위로 버립니다.");
            }
        }
    }

    /// <summary>16185 — 방심한 사이 — 아이덴티티 소진, 못 하면 위협 2.</summary>
    [CardHandler("16185", Trigger = CardTrigger.Treachery, Pack = "gmw")]
    public sealed class GmwTreachery_16185 : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery)
        {
            if (rt.Identity != null && !rt.Identity.Exhausted)
            {
                rt.Identity.Exhausted = true;
                rt.Say("방심한 사이: 아이덴티티를 소진합니다.");
            }
            else rt.Game.PlaceThreat(rt.MainScheme, 2, "방심한 사이");
        }
    }

    /// <summary>16186 — 현상금 사냥꾼의 부하 — 하수인.</summary>
    [CardHandler("16186", Trigger = CardTrigger.MinionEnter, Pack = "gmw")]
    public sealed class GmwMinion_16186 : IMinionEnterHandler
    {
        public void OnMinionEnter(CardRuntime rt, Card minion)
        {
            rt.Say("현상금 사냥꾼의 부하: 순찰 — 교전 중 메인 음모를 저지할 수 없습니다.");
        }
    }

    /// <summary>16187 — 도주자 회수 — 쇄도 부가 음모.</summary>
    [CardHandler("16187", Trigger = CardTrigger.SideSchemeEnter, Pack = "gmw")]
    public sealed class GmwSideScheme_16187 : ISideSchemeEnterHandler
    {
        public void OnSideSchemeEnter(CardRuntime rt, Card scheme)
        {
            // v3.13 — 인쇄 쇄도(c.Def.Surge)는 조우 공개 때 한 번만 처리한다(중복 호출 제거).
            rt.Say("도주자 회수: 부가 음모가 공개됩니다.");
        }
    }

    /// <summary>16067 — 폭격 부가 음모 — 등장 자체는 위협만.</summary>
    [CardHandler("16067", Trigger = CardTrigger.SideSchemeEnter, Pack = "gmw")]
    public sealed class GmwSideScheme_16067 : ISideSchemeEnterHandler
    {
        public void OnSideSchemeEnter(CardRuntime rt, Card scheme)
        {
            rt.Say("폭격: 빌런 페이즈 1단계 뒤 바둔 함선이 충전됩니다.");
        }
    }

    // ────────────────────────────────────────── 밀라노 · 시나리오 특수 행동

    /// <summary>16142 — 밀라노 — 첫 번째 플레이어 행동(시나리오별).</summary>
    [CardHandler("16142", Trigger = CardTrigger.Activate, Pack = "gmw")]
    public sealed class GmwMilano_16142 : IActivateHandler
    {
        private static readonly string[] SideSchemeActionCodes =
            { "16066", "16067", "16068", "16069", "16112", "16144" };

        public void Activate(CardRuntime rt, Card card)
        {
            // 웨이브3 GMW 재검사 — 첫 번째 플레이어 행동이라 결제·선택은 첫 번째 플레이어 기준이다.
            PlayerState first = rt.Game.FirstPlayerOrFirst();
            if (first != null && first != rt.Active)
            {
                using (rt.Game.As(first)) Activate(rt, card);
                return;
            }
            if (card.Exhausted) { rt.Say("밀라노는 이미 소진되었습니다."); rt.Sound(SoundKind.Deny); return; }
            var p = new ChoicePrompt { Title = "밀라노", Message = "첫 번째 플레이어 행동을 고릅니다.", PreviewCode = "16142", CancelLabel = "취소" };
            Card ship = rt.Game.GmwEnvironment("16093");
            if (ship != null && ship.Counters > 0)
                p.Add($"추진기를 쏴라! — 회피 카운터 최대 2개 제거 (현재 {ship.Counters})", "evasion");
            var sideSchemes = rt.SideSchemes
                .Where(x => x.Def != null && SideSchemeActionCodes.Contains(x.Def.Code)).ToList();
            if (sideSchemes.Count == 1)
                p.Add($"{sideSchemes[0].Name}에서 위협 3 제거", "thwart");
            else if (sideSchemes.Count > 1)
                p.Add("부가 음모에서 위협 3 제거", "thwart");
            // v3.15.11 — 메인 음모의 '밀라노 소진 → 위협 3 제거'(1B·2B·3B).
            string mainCode = rt.MainScheme != null && rt.MainScheme.Def != null ? rt.MainScheme.Def.Code : null;
            bool mainThreat = mainCode == "16061b" || mainCode == "16084b" || mainCode == "16106b";
            bool planet = mainCode == "16062b";
            if (mainThreat || planet)
                p.Add($"{rt.MainScheme.Name}에서 위협 3 제거", "mainthwart");
            if (planet && rt.Minions.Count > 0)
                p.Add($"{rt.MainScheme.Name} — 하수인 하나에게 피해 3", "maindamage");
            Card lawless = rt.Game.GmwFindInPlay("16143");
            if (lawless != null)
                p.Add("무법 함선을 버린다", "lawless");
            if (p.Options.Count == 0) { rt.Say("밀라노: 지금 할 수 있는 특수 행동이 없습니다. (자원은 결제할 때 쓸 수 있습니다)"); return; }
            int pick = rt.Choose(p);
            if (pick < 0 || pick >= p.Options.Count) return;
            string act = p.Options[pick].Tag as string;
            if (act == "evasion") ResolveEvasion(rt, card, ship);
            else if (act == "thwart") ResolveSideThreatChoice(rt, card, sideSchemes);
            else if (act == "mainthwart") ResolveMainThreat(rt, card);
            else if (act == "maindamage") ResolveMainDamage(rt, card);
            else if (act == "lawless") ResolveLawless(rt, card, lawless);
            rt.Refresh();
        }

        /// <summary>
        /// '첫 번째 플레이어 행동'이 적힌 카드 자체를 눌렀을 때 — 밀라노 목록을 거치지 않고
        /// 그 카드의 행동을 바로 해결한다. 솔로에서는 본인이 첫 번째 플레이어라 그대로 쓸 수 있다.
        /// </summary>
        public void ActivateFirstPlayerAction(CardRuntime rt, Card source)
        {
            PlayerState first = rt.Game.FirstPlayerOrFirst();
            if (first != null && first != rt.Active)
            {
                using (rt.Game.As(first)) ActivateFirstPlayerAction(rt, source);
                return;
            }
            Card milano = rt.Game.GmwMilano;
            if (milano == null)
            {
                rt.Say($"{source.Name}: 밀라노가 플레이에 없어 첫 번째 플레이어 행동을 쓸 수 없습니다.");
                rt.Sound(SoundKind.Deny);
                return;
            }
            if (milano.Exhausted) { rt.Say("밀라노는 이미 소진되었습니다."); rt.Sound(SoundKind.Deny); return; }

            switch (source.Def.Code)
            {
                case "16066":
                case "16067":
                case "16068":
                case "16069":
                case "16112":
                case "16144":
                    ResolveSideThreat(rt, milano, source);
                    break;
                case "16061b":
                case "16084b":
                case "16106b":
                    ResolveMainThreat(rt, milano);
                    break;
                case "16062b":
                    if (rt.Minions.Count == 0) ResolveMainThreat(rt, milano);
                    else
                    {
                        var p = new ChoicePrompt
                        {
                            Title = source.Name,
                            Message = "첫 번째 플레이어 행동을 고릅니다.",
                            PreviewCode = source.Def.Code,
                            CancelLabel = "취소"
                        };
                        p.Add($"{source.Name}에서 위협 3 제거", "mainthwart");
                        p.Add("하수인 하나에게 피해 3", "maindamage");
                        int pick = rt.Choose(p);
                        if (pick < 0 || pick >= p.Options.Count) return;
                        if ((p.Options[pick].Tag as string) == "maindamage") ResolveMainDamage(rt, milano);
                        else ResolveMainThreat(rt, milano);
                    }
                    break;
                case "16093":
                    if (source.Counters <= 0)
                    {
                        rt.Say("추진기를 쏴라!: 제거할 회피 카운터가 없습니다.");
                        rt.Sound(SoundKind.Deny);
                        return;
                    }
                    ResolveEvasion(rt, milano, source);
                    break;
                case "16143":
                    ResolveLawless(rt, milano, source);
                    break;
            }
            rt.Refresh();
        }

        private static void ResolveEvasion(CardRuntime rt, Card milano, Card ship)
        {
            if (ship == null || ship.Counters <= 0) return;
            milano.Exhausted = true;
            // v2.8 — 원하는 종류의 자원을 최대 2개 소비 → 소비한 1개당 회피 카운터 1개 제거.
            var q2 = new ChoicePrompt { Title = "추진기를 쏴라!", Message = "소비할 자원 수를 고르세요. (1개당 회피 카운터 1개 제거)", PreviewCode = "16093", CancelLabel = "취소" };
            int maxSpend = Math.Min(2, ship.Counters);
            for (int i = 1; i <= maxSpend; i++) q2.Add($"자원 {i}개 소비 → 회피 카운터 {i}개 제거", i);
            int spendPick = rt.Choose(q2);
            // 웨이브3 재검사 — 하위 선택/결제를 취소하면 밀라노 소진도 되돌린다.
            if (spendPick < 0 || spendPick >= q2.Options.Count) { milano.Exhausted = false; return; }
            int spend = (int)q2.Options[spendPick].Tag;
            var reqM = new PaymentRequest
            {
                Title = "추진기를 쏴라!",
                Message = $"원하는 종류의 자원 {spend}개를 소비합니다.",
                Card = milano.Def,
                Cost = spend
            };
            reqM.Options.AddRange(rt.Game.BuildPaymentOptions(null));
            PaymentResult payM = rt.Game.Ui.Pay(reqM);
            // 구간15 P5 — 결제 검증(다른 밀라노 행동과 동일).
            if (payM == null || payM.Cancelled || !Game.PaymentMeets(reqM, payM)) { milano.Exhausted = false; return; }
            rt.Game.ApplyPayment(payM, spend);
            ship.Counters -= spend;
            rt.Say($"추진기를 쏴라!: 자원 {spend}개 소비 → 회피 카운터 {spend}개 제거 (남은 {ship.Counters})");
        }

        private static void ResolveSideThreatChoice(CardRuntime rt, Card milano, List<Card> schemes)
        {
            if (schemes.Count == 1) { ResolveSideThreat(rt, milano, schemes[0]); return; }
            var q = new ChoicePrompt { Title = "밀라노", Message = "위협을 제거할 음모를 고르세요.", Mode = ChoiceMode.TargetScheme, CancelLabel = "취소" };
            foreach (Card sc in schemes) q.Add(sc.Name, sc);
            int k = rt.Choose(q);
            if (k >= 0 && k < schemes.Count) ResolveSideThreat(rt, milano, schemes[k]);
        }

        private static void ResolveSideThreat(CardRuntime rt, Card milano, Card scheme)
        {
            milano.Exhausted = true;
            rt.Say($"밀라노: {scheme.Name}에서 위협 3 제거");
            rt.Game.RemoveThreat(scheme, 3, "밀라노", ThreatRemovalSource.Direct);
        }

        private static void ResolveMainThreat(CardRuntime rt, Card milano)
        {
            milano.Exhausted = true;
            // 웨이브3 재검사 — 메인 음모(조우 카드)의 행동이라 위기 아이콘은 막지 못한다.
            rt.Game.RemoveThreat(rt.MainScheme, 3, "밀라노", ThreatRemovalSource.Encounter);
            rt.Say($"밀라노: {rt.MainScheme.Name}에서 위협 3 제거");
        }

        private static void ResolveMainDamage(CardRuntime rt, Card milano)
        {
            var mins = rt.Minions.ToList();
            if (mins.Count == 0) return;
            Card t = mins.Count == 1 ? mins[0] : rt.PickCharacter("밀라노 — 피해 3", mins);
            if (t == null) return;
            milano.Exhausted = true;
            rt.Game.DealDamage(t, 3, false, "밀라노", true);
        }

        private static void ResolveLawless(CardRuntime rt, Card milano, Card lawless)
        {
            if (lawless == null) return;
            milano.Exhausted = true;
            // 웨이브3 GMW 재검사 — 무법 함선(16143)은 밀라노 소진 + 자원 2개가 비용이다.
            var reqL = new PaymentRequest
            {
                Title = "무법 함선",
                Message = "원하는 종류의 자원 2개를 소비합니다.",
                Card = lawless.Def,
                Cost = 2,
                CancelLabel = "취소"
            };
            reqL.Options.AddRange(rt.Game.BuildPaymentOptions(null).Where(o => o.Source != "milano"));
            PaymentResult payL = rt.Game.Ui.Pay(reqL);
            if (payL == null || payL.Cancelled || !Game.PaymentMeets(reqL, payL)) { milano.Exhausted = false; return; }
            rt.Game.ApplyPayment(payL, 2);
            rt.Game.DiscardFromPlay(lawless, "밀라노");
            rt.Say("무법 함선: 자원 2개를 소비하고 이 카드를 버립니다.");
        }
    }

    // ────────────────────────────────────────── 조우: 컬렉터 2 · 네뷸라 · 유물

    /// <summary>16086 — "이제 널 잡았다!" — 일상: 소진+암약 / 히어로: 기절+공격.</summary>
    [CardHandler("16086", Trigger = CardTrigger.Treachery, Pack = "gmw")]
    public sealed class GmwTreachery_16086 : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery)
        {
            if (rt.Form == Form.AlterEgo)
            {
                if (rt.Identity != null) rt.Identity.Exhausted = true;
                rt.Say("\"이제 널 잡았다!\": 아이덴티티를 소진하고 컬렉터가 암약합니다.");
                rt.Game.VillainScheming("\"이제 널 잡았다!\"");
            }
            else
            {
                rt.Say("\"이제 널 잡았다!\": 기절 상태가 되고 컬렉터가 공격합니다.");
                if (rt.Identity != null)
                {
                    rt.AddStatus(rt.Identity, Status.Stunned, "기절");
                }
                rt.Game.VillainAttacks("\"이제 널 잡았다!\"");
            }
        }
    }

    /// <summary>16087 — 불가능한 기하학 — 선동 1 + 혼란(이미 혼란이면 카드 1장 버리기).</summary>
    [CardHandler("16087", Trigger = CardTrigger.Treachery, Pack = "gmw")]
    public sealed class GmwTreachery_16087 : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery)
        {
            rt.Game.PlaceThreat(rt.MainScheme, 1, "불가능한 기하학 (선동)");
            if (rt.Identity == null) return;
            if (rt.Identity.Confused)
            {
                // 웨이브3 재검사 — "1 card you control": 동료도 포함하고 영속 카드는 제외한다.
                // 구간15 재검수 — 다른 플레이어 캐릭터에 장착했지만 조종자는 나인 카드까지 포함.
                var cards = rt.Game.HoodControlledCards(CardType.Ally, CardType.Upgrade, CardType.Support)
                    .Where(c => !c.Def.Permanent).ToList();
                if (cards.Count > 0)
                {
                    // 구간15 E9 — 강제 버리기: 취소 불가(필수 선택) + 취소 누수 시 첫 후보 폴백.
                    Card t = rt.PickCharacter("불가능한 기하학 — 버릴 카드", cards, true) ?? cards[0];
                    rt.Game.DiscardFromPlay(t, "불가능한 기하학");
                }
            }
            else rt.AddStatus(rt.Identity, Status.Confused, "혼란");
        }
    }

    /// <summary>16099 — 살의 — 기법 장착이 나올 때까지 버리고 공개.</summary>
    [CardHandler("16099", Trigger = CardTrigger.SideSchemeEnter, Pack = "gmw")]
    public sealed class GmwSideScheme_16099 : ISideSchemeEnterHandler
    {
        public void OnSideSchemeEnter(CardRuntime rt, Card scheme)
        {
            if (!rt.IsRevealed) return;   // v3.15.8 — When Revealed 전용: 찾아서 놓기(put into play)에는 발동하지 않는다
            // 구간15 재검수 — 탐색 상한 없음 + 조우 덱 버리기는 덱이 비면 멈춤(RRG v1.8).
            Card c = rt.Game.DiscardEncounterUntil(
                x => x.Def.Kind == CardType.Attachment && (x.Def.Code == "16094" || x.Def.Code == "16095" || x.Def.Code == "16096" || x.Def.Code == "16097" || x.Def.Code == "16098"),
                "살의");
            if (c != null) rt.Game.RevealDealtEncounterCard(c, "살의", rt.Active);
        }
    }

    /// <summary>16101 — 결전 준비 — 기법 장착이 나올 때까지 버리고 특수 처리.</summary>
    [CardHandler("16101", Trigger = CardTrigger.Treachery, Pack = "gmw")]
    public sealed class GmwTreachery_16101 : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery)
        {
            // 구간15 재검수 — 탐색 상한 없음 + 조우 덱 버리기는 덱이 비면 멈춤(RRG v1.8).
            Card c = rt.Game.DiscardEncounterUntil(
                x => x.Def.Kind == CardType.Attachment && (x.Def.Code == "16094" || x.Def.Code == "16095" || x.Def.Code == "16096" || x.Def.Code == "16097" || x.Def.Code == "16098"),
                "결전 준비");
            if (c != null)
            {
                rt.Game.RevealDealtEncounterCard(c, "결전 준비", rt.Active);
                // 웨이브3 GMW 재검사 — 찾은 그 카드의 '특수'만 처리하고 장착된 채 남긴다
                if (rt.Villain != null && rt.Villain.Attachments.Contains(c))
                    rt.Game.GmwResolveNebulaTechniqueSpecial(c, rt.Active);
            }
        }
    }

    /// <summary>16102 — 무자비 — 일상: 암약(위협 놓이면 회피+1) / 히어로: 공격(피해를 주면 회피+1).</summary>
    [CardHandler("16102", Trigger = CardTrigger.Treachery, Pack = "gmw")]
    public sealed class GmwTreachery_16102 : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery)
        {
            Card ship = rt.Game.GmwEnvironment("16093");
            if (rt.Form == Form.AlterEgo)
            {
                int before = rt.Game.Threat;
                rt.Game.VillainScheming("무자비");
                if (rt.Game.Threat > before && ship != null) rt.Game.GmwNebulaShipTick();
            }
            else
            {
                // 구간15 결정 — 네뷸라가 실제로 피해를 줬을 때만 회피 카운터.
                // 동료가 손패 반환 등 피해 없는 이탈로 플레이를 떠난 경우는 세지 않는다.
                // 활성화 측정 프레임은 강인함·방지로 0이 된 피해도 세지 않는다.
                rt.Game.VillainAttacks("무자비");
                bool dealt = rt.Game.LastActivationMeasure != null &&
                    rt.Game.LastActivationMeasure.DamageDealt > 0;
                if (dealt && ship != null) rt.Game.GmwNebulaShipTick();
            }
        }
    }

    /// <summary>16123 — 복종의 물약 — 아이덴티티에 장착.</summary>
    [CardHandler("16123", Trigger = CardTrigger.Attach, Pack = "gmw")]
    public sealed class GmwAttach_16123 : IAttachHandler
    {
        public bool Attach(CardRuntime rt, Card attachment)
        {
            if (rt.Identity == null) return false;
            attachment.Zone = Zone.Play;
            attachment.Host = rt.Identity;
            rt.Identity.Attachments.Add(attachment);
            rt.Say("복종의 물약: 아이덴티티에게 장착합니다. (저지·공격·방어 -1)");
            rt.Game.RecalcIdentity();
            return true;
        }
    }

    /// <summary>16125 — 독 — 아이덴티티에 장착, 턴 시작마다 독 카운터.</summary>
    [CardHandler("16125", Trigger = CardTrigger.Attach, Pack = "gmw")]
    public sealed class GmwAttach_16125 : IAttachHandler
    {
        public bool Attach(CardRuntime rt, Card attachment)
        {
            if (rt.Identity == null) return false;
            attachment.Zone = Zone.Play;
            attachment.Host = rt.Identity;
            rt.Identity.Attachments.Add(attachment);
            rt.Say("독: 아이덴티티에게 장착합니다. 턴이 시작될 때마다 독 카운터가 쌓입니다.");
            return true;
        }
    }

    // ────────────────────────────────────────── 캠페인 챌린지 부가 음모 (격파 효과)

    /// <summary>16178b — 바둔의 맹공(전문가) — 격파 시 각 플레이어 손에서 1장.</summary>
    [CardHandler("16178b", Trigger = CardTrigger.SideSchemeDefeat, Pack = "gmw")]
    public sealed class GmwSideScheme_16178b : ISideSchemeDefeatHandler
    {
        public void OnSideSchemeDefeated(CardRuntime rt, Card scheme)
        {
            foreach (PlayerState p in rt.Game.LivingPlayersFromFirst())
            {
                using (rt.Game.As(p))
                {
                    if (rt.Game.Hand.Count == 0) continue;
                    Card drop = rt.PickSearchCandidate("바둔의 맹공 — 버릴 카드", new List<Card>(rt.Game.Hand));   // 구간16 P15 — 강제 버리기 취소 불가
                    if (drop != null) rt.Game.DiscardFromHand(drop, "바둔의 맹공");
                }
            }
        }
    }

    /// <summary>16179b — 찬란한 전시관(전문가) — 격파 시 각 플레이어 손에서 1장을 수집품에.</summary>
    [CardHandler("16179b", Trigger = CardTrigger.SideSchemeDefeat, Pack = "gmw")]
    public sealed class GmwSideScheme_16179b : ISideSchemeDefeatHandler
    {
        public void OnSideSchemeDefeated(CardRuntime rt, Card scheme)
        {
            foreach (PlayerState p in rt.Game.PlayersInPlayerOrder())
            {
                if (p.Defeated) continue;
                using (rt.Game.As(p))
                {
                    if (rt.Game.Hand.Count == 0) continue;
                    Card drop = rt.Game.Hand[rt.Game.Rng.Next(rt.Game.Hand.Count)];
                    rt.Game.Hand.Remove(drop);
                    rt.Game.GmwPutIntoCollection(drop);
                }
            }
        }
    }

    /// <summary>16180a/b — "도망칠 곳은 없다" — 격파 시 각 플레이어 피해.</summary>
    [CardHandler("16180a", Trigger = CardTrigger.SideSchemeDefeat, Pack = "gmw")]
    [CardHandler("16180b", Trigger = CardTrigger.SideSchemeDefeat, Pack = "gmw")]
    public sealed class GmwSideScheme_16180 : ISideSchemeDefeatHandler
    {
        public void OnSideSchemeDefeated(CardRuntime rt, Card scheme)
        {
            int dmg = scheme.Def.Code == "16180b" ? 2 : 1;
            foreach (PlayerState p in rt.Game.PlayersInPlayerOrder())
            {
                if (p.Defeated || p.Identity == null) continue;
                using (rt.Game.As(p)) rt.Game.DealDamage(p.Identity, dmg, false, "도망칠 곳은 없다");
            }
        }
    }

    /// <summary>16181a/b — 게릴라 전술 — 격파 시 회피 카운터.</summary>
    [CardHandler("16181a", Trigger = CardTrigger.SideSchemeDefeat, Pack = "gmw")]
    [CardHandler("16181b", Trigger = CardTrigger.SideSchemeDefeat, Pack = "gmw")]
    public sealed class GmwSideScheme_16181 : ISideSchemeDefeatHandler
    {
        public void OnSideSchemeDefeated(CardRuntime rt, Card scheme)
        {
            Card ship = rt.Game.GmwEnvironment("16093");
            if (ship == null) return;
            int n = scheme.Def.Code == "16181b" ? 3 : 2;
            ship.Counters += n;
            rt.Say($"게릴라 전술: 네뷸라의 함선에 회피 카운터 {n}개 (총 {ship.Counters})");
        }
    }

    /// <summary>16179a — 찬란한 전시관(표준) — 격파 시 각 플레이어 덱 맨 위를 수집품에.</summary>
    [CardHandler("16179a", Trigger = CardTrigger.SideSchemeDefeat, Pack = "gmw")]
    public sealed class GmwSideScheme_16179a : ISideSchemeDefeatHandler
    {
        public void OnSideSchemeDefeated(CardRuntime rt, Card scheme)
        {
            foreach (PlayerState p in rt.Game.LivingPlayersFromFirst())
            {
                using (rt.Game.As(p))
                {
                    // 웨이브3 재검사 — 덱이 비면 버린 더미를 섞어 다시 만든 뒤 맨 위를 넣는다.
                    if (p.Deck.Count == 0) rt.Game.RefillPlayerDeckIfEmpty();
                    if (p.Deck.Count == 0) continue;
                    Card top = p.Deck[0];
                    p.Deck.RemoveAt(0);
                    rt.Game.GmwPutIntoCollection(top);
                }
            }
        }
    }

    /// <summary>16182a/b — 크리의 패권 — 격파 시 특별한 효과 없음(승리 1).</summary>
    [CardHandler("16182a", Trigger = CardTrigger.SideSchemeDefeat, Pack = "gmw")]
    [CardHandler("16182b", Trigger = CardTrigger.SideSchemeDefeat, Pack = "gmw")]
    public sealed class GmwSideScheme_16182 : ISideSchemeDefeatHandler
    {
        public void OnSideSchemeDefeated(CardRuntime rt, Card scheme)
        {
            rt.Say("크리의 패권: 승리 영역에 넣습니다.");
        }
    }


    // ══════════════════════════════════════════════════════════════ v2.8 — 메너저리 미디어 하수인 등장

    /// <summary>16135 — 사이오닉 유령: 공개될 때 혼란, 이미 혼란이면 피해 1.</summary>
    [CardHandler("16135", Trigger = CardTrigger.MinionEnter, Pack = "gmw")]
    public sealed class GmwMinion_16135 : IMinionEnterHandler
    {
        public void OnMinionEnter(CardRuntime rt, Card minion)
        {
            if (!rt.IsRevealed) return;   // v3.15.8 — When Revealed 전용: 찾아서 놓기(put into play)에는 발동하지 않는다
            if (rt.Game.IsTextBlanked(minion)) return; // 구간16 재검수 — 본문 무효면 공개 효과 없음
            if (rt.Identity == null) return;
            bool already = rt.Identity.Confused;
            rt.AddStatus(rt.Identity, Status.Confused, "혼란");
            rt.Say("사이오닉 유령: 당신은 혼란 상태가 됩니다.");
            if (already)
            {
                rt.Say("사이오닉 유령: 이미 혼란 상태 → 피해 1");
                rt.DealDamage(rt.Identity, 1, "사이오닉 유령");
            }
        }
    }

    /// <summary>16137 — 스타샤크: 신속(등장 뒤 공격), 그 공격은 간접 피해.</summary>
    [CardHandler("16137", Trigger = CardTrigger.MinionEnter, Pack = "gmw")]
    public sealed class GmwMinion_16137 : IMinionEnterHandler
    {
        public void OnMinionEnter(CardRuntime rt, Card minion)
        {
            // 웨이브3 GMW 재검사 — 신속 공격은 공용 경로(MinionAttack의 간접 피해)가 처리한다.
            //  여기서 또 피해를 주면 이중 공격이 된다.
            rt.Say("스타샤크: 신속 — 등장한 뒤 공격합니다. (간접 피해)");
        }
    }

    // ——————————————— v3.15.11 — 미구현 배반 2장 · 캠페인 표준 부가 음모

    /// <summary>16028 — 불길 부채질 — 간접 피해 2(+맹렬한 화염·퍼낙스가 있으면 각 +1).</summary>
    [CardHandler("16028", Trigger = CardTrigger.Treachery, Pack = "gmw")]
    public sealed class GmwTreachery_16028 : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery)
        {
            int n = 2;
            if (rt.SideSchemes.Any(s => s.Def.Code == "16026")) n += 1;   // 맹렬한 화염
            if (rt.Minions.Any(m => m.Def.Code == "16027")) n += 1;       // 퍼낙스
            rt.Say($"불길 부채질: 간접 피해 {n}점");
            rt.Game.AssignDamage(n, "불길 부채질");
        }
    }

    /// <summary>16056 — 블랙잭의 바주카 — 블랙잭 오헤어에게 붙이고, 없으면 빌런에게(공용 경로).
    /// 웨이브3 확인 필요 8 — 원문에 수치 보정이 없어 장착만 한다(현행 유지 확정).</summary>
    [CardHandler("16056", Trigger = CardTrigger.Attach, Pack = "gmw")]
    public sealed class GmwAttach_16056 : IAttachHandler
    {
        public bool Attach(CardRuntime rt, Card attachment)
        {
            Card blackjack = rt.Minions.FirstOrDefault(m => m.Def.Code == "16055");
            if (blackjack == null) return false;   // 공용 경로가 빌런에게 붙인다
            attachment.Zone = Zone.Play;
            attachment.Host = blackjack;
            blackjack.Attachments.Add(attachment);
            rt.Say("블랙잭의 바주카: 블랙잭 오헤어에게 장착합니다.");
            return true;
        }
    }

    /// <summary>16057 — 행성 침공 — 하수인이 나올 때까지 버리고, 공개해 강인함을 준다.</summary>
    [CardHandler("16057", Trigger = CardTrigger.Treachery, Pack = "gmw")]
    public sealed class GmwTreachery_16057 : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery)
        {
            // 구간15 재검수 — 탐색 상한 없음 + 조우 덱 버리기는 덱이 비면 멈춤(RRG v1.8).
            Card found = rt.Game.DiscardEncounterUntil(c => c.Def.Kind == CardType.Minion, "행성 침공");
            if (found == null) { rt.Say("행성 침공: 하수인을 찾지 못했습니다."); return; }
            rt.Game.PutMinion(found);   // 공개된다
            if (rt.Minions.Contains(found)) rt.AddStatus(found, Status.Tough, "강인함");
        }
    }

    /// <summary>16178a — 바둔의 맹공(표준) — 격파 시 각 플레이어가 1장 드로우(선택).</summary>
    [CardHandler("16178a", Trigger = CardTrigger.SideSchemeDefeat, Pack = "gmw")]
    public sealed class GmwSideScheme_16178a : ISideSchemeDefeatHandler
    {
        public void OnSideSchemeDefeated(CardRuntime rt, Card scheme)
        {
            foreach (PlayerState p in rt.Game.PlayersInPlayerOrder())
            {
                if (p.Defeated) continue;
                using (rt.Game.As(p))
                {
                    var q = new ChoicePrompt { Title = "바둔의 맹공", Message = "카드 1장을 뽑을까요?", PreviewCode = "16178a", CancelLabel = "넘어간다" };
                    q.Add("카드 1장을 뽑는다");
                    if (rt.Choose(q) == 0) rt.Draw(1);
                }
            }
        }
    }
}
