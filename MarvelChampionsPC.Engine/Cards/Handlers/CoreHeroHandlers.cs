using System;
using System.Collections.Generic;
using System.Linq;

namespace MarvelChampionsPC.Engine.Cards.Handlers
{
    /// <summary>
    /// 코어 세트 잔여 카드 핸들러 — 블랙 팬더 업그레이드의 '특별' 연속 처리(와칸다 포에버!),
    /// 향상된 스파이더센스(난입), 그리고 블랙 위도우팩 이전의 영웅 전용 이벤트 8종.
    ///
    /// 기존 switch 본문을 그대로 옮겼다 — 로그 문구·호출 순서·연출을 바꾸지 않는다.
    /// </summary>
    public static class CoreHeroHandlers
    {
    }

    /// <summary>
    /// 코어 세트 영웅 전용 업그레이드·서포트·동료 — 아이언맨(01033·01034·01037·01038·01039),
    /// 쉬헐크(01026), 캡틴 마블(01015), 스파이더맨(01002), 블랙 팬더(01041), 기본(01018·01020·01030).
    /// </summary>
    public static class CoreHeroCardHelpers
    {
        /// <summary>코어 switch 앞의 공용 '이미 소진' 관문(01093·01068 예외)을 그대로 재현한다.</summary>
        public static bool BlockIfExhausted(CardRuntime rt, Card c)
        {
            Game g = rt.Game;
            // 코어 재검사 — 소진 비용이 없는 행동은 소진 중에도 쓸 수 있다:
            // 01093 불굴의 의지·01068 비전·01020 헬캣(손으로 되돌리기)·01018 에너지 채널(충전/방출).
            if (c.Exhausted && c.Def.Code != "01093" && c.Def.Code != "01068"
                && c.Def.Code != "01020" && c.Def.Code != "01018")
            {
                g.Say($"{Josa.Iga(c.Name)} 이미 소진되었습니다.");
                g.Ui.Sound(SoundKind.Deny);
                return true;
            }
            return false;
        }
    }

    /// <summary>블랙 캣(01002) — 등장 시 덱 맨 위 2장을 보고 [mental] 자원 카드를 손에.</summary>
    [CardHandler("01002", Trigger = CardTrigger.AllyEnter)]
    public sealed class BlackCatHandler : IAllyEnterHandler
    {
        public void OnEnterPlay(CardRuntime rt, Card ally)
        {
            Game g = rt.Game;
            // 코어 재검사 — 원문은 "After you play Black Cat"이다.
            // 메이크 더 콜 등으로 '놓인' 경우(플레이가 아님)에는 발동하지 않는다.
            if (!g.AllyEnteringByPlay) return;
            var revealed = new List<Card>();
            var added = new List<Card>();
            if (g.Deck.Count == 0) g.RefillPlayerDeckIfEmpty();
            for (int i = 0; i < 2 && g.Deck.Count > 0; i++)
            {
                // RRG: 버리는 도중 덱이 비면 재셔플 뒤 더 버리지 않는다.
                Card c = g.TopDiscardCandidate();
                if (c == null) break;
                revealed.Add(c);
            }
            if (revealed.Count > 0 && g.Deck.Count == 0) g.RefillPlayerDeckIfEmpty();
            var mentalCards = revealed.Where(c => c.Def.Res.Contains("mental")).ToList();
            bool wildOnly = revealed.Any(c => c.Def.Res.Contains("wild") && !c.Def.Res.Contains("mental"));
            g.Ui.RevealTaken(revealed, mentalCards.Count > 0
                ? $"블랙 캣 — 덱 맨 위 {revealed.Count}장 중 정신 자원 {mentalCards.Count}장 → 손에 넣음: {string.Join(", ", mentalCards.Select(c => c.Name))}"
                : $"블랙 캣 — 덱 맨 위 {revealed.Count}장에 정신 자원 없음 → 얻는 카드 없음" + (wildOnly ? " (만능은 정신으로 세지 않음)" : ""));
            foreach (Card c in revealed)
            {
                if (c.Def.Res.Contains("mental"))
                {
                    g.Discard.Remove(c);
                    c.Zone = Zone.Hand;
                    g.EnterHand(g.Active, c);
                    added.Add(c);
                }
            }
            g.Say(added.Count > 0
                ? $"블랙 캣: {Josa.Eul(string.Join(", ", added.Select(a => a.Name)))} 손에 더합니다."
                : "블랙 캣: 정신 자원 카드가 없어 아무것도 얻지 못합니다.");
        }
    }

    /// <summary>슈리(01041) — 등장 시 덱에서 업그레이드 1장을 찾아 손에 넣고 덱을 섞는다.</summary>
    [CardHandler("01041", Trigger = CardTrigger.AllyEnter)]
    public sealed class ShuriHandler : IAllyEnterHandler
    {
        public void OnEnterPlay(CardRuntime rt, Card ally)
        {
            // v3.15.17 — 공개 과정 반응 연기(G, RRG v1.8 p.38): 이 반응이 공개 과정 중에
            //   격발되면 공개 1~4단계가 끝날 때까지 대기한다. 공개 밖이면 바로 해결한다.
            Game g = rt.Game;
            if (g.TryDeferRevealResponse("슈리", "동료가 들어온 뒤", () => { ResolveEnter(rt, ally); return true; })) return;
            ResolveEnter(rt, ally);
        }

        private void ResolveEnter(CardRuntime rt, Card ally)
        {
            Game g = rt.Game;
            // 코어 확인 필요 정리 — 원문은 선택 반응("Response")이다(RRG v1.8 p.38).
            // 거절하면 탐색도, 덱 섞기도 하지 않는다. (대상 선택 취소는 동료 플레이
            // 트랜잭션 롤백으로 이어질 수 있어, 거절을 명시 선택지로 먼저 묻는다.)
            var offer = new ChoicePrompt
            {
                Title = "슈리",
                Message = "슈리가 플레이 영역에 들어왔습니다. 반응으로 덱에서 업그레이드 1장을 찾아 손에 넣을까요?",
                PreviewCode = "01041"
            };
            offer.Add("반응 사용 — 업그레이드 탐색");
            offer.Add("넘어간다");
            if (g.Choose(offer) != 0) return;
            var upgrades = g.Deck.Where(c => c.Def.Kind == CardType.Upgrade).ToList();
            if (upgrades.Count > 0)
            {
                Card found = g.PickCharacter("슈리 — 가져올 업그레이드", upgrades);
                if (found != null)
                {
                    g.Deck.Remove(found);
                    found.Zone = Zone.Hand;
                    g.EnterHand(g.Active, found);
                    g.Say($"슈리: 덱에서 {Josa.Eul(found.Name)} 찾아 손에 넣습니다.");
                }
            }
            else g.Say("슈리: 덱에 업그레이드가 없습니다.");
            g.Shuffle(g.Deck);   // v3.15.18 — 01041 탐색(RRG p.39): 찾지 못해도 섞는다
        }
    }

    /// <summary>알파 플라이트 스테이션(01015) — 손패 1장을 버리고 1장 드로우(캐럴 댄버스 일상이면 2장).</summary>
    [CardHandler("01015", Trigger = CardTrigger.Activate)]
    public sealed class AlphaFlightStationHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card)
        {
            Game g = rt.Game;
            Card c = card;
            if (CoreHeroCardHelpers.BlockIfExhausted(rt, c)) return;
            if (g.Hand.Count == 0) { g.Say("버릴 손패가 없습니다."); g.Ui.Sound(SoundKind.Deny); return; }
            ChoicePrompt p = new ChoicePrompt
            {
                Title = "알파 플라이트 스테이션",
                Message = "버릴 카드를 고르세요. (카드 1장 드로우" + (g.Form == Form.AlterEgo && g.AlterDef.Code == "01010b" ? ", 캐럴 댄버스라 2장)" : ")"),
                PreviewCode = "01015",
                Cancelable = true
            };
            foreach (Card h in g.Hand) p.Add(h.Name, h);
            p.Mode = ChoiceMode.TargetHand;
            int i = g.Choose(p);
            if (i < 0) return;
            Card drop = (Card)p.Options[i].Tag;
            g.DiscardFromHand(drop);
            c.Exhausted = true;
            int draw = (g.Form == Form.AlterEgo && g.AlterDef.Code == "01010b") ? 2 : 1;
            g.Say($"알파 플라이트 스테이션: {drop.Name} 버리고 카드 {draw}장 드로우");
            g.DrawToHand(draw);
        }
    }

    /// <summary>에너지 채널(01018) — 에너지를 모아 카운터를 쌓고, 방출해 피해(카운터×2, 최대 10).</summary>
    [CardHandler("01018", Trigger = CardTrigger.Activate)]
    public sealed class EnergyChannelHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card)
        {
            Game g = rt.Game;
            Card c = card;
            if (CoreHeroCardHelpers.BlockIfExhausted(rt, c)) return;
            var opts = new ChoicePrompt
            {
                Title = "에너지 채널",
                Message = $"에너지 카운터 {c.Counters}개.",
                PreviewCode = "01018"
            };
            // v2.0.1 — 표시·활성 판정·결제 목록이 **같은 목록**을 쓰게 한 번만 만든다.
            // (전에는 같은 계산을 두 번 해서, 화면의 '현재 에너지 X개' 와 실제로 고를 수 있는 양이
            //  서로 다른 목록에서 나왔다 — 에너지·만능 값을 합치는 바람에 카드 장수와도 어긋났다.)
            var energy = g.BuildPaymentOptions(null)
                .Where(o => o.Type == "energy" || o.Type == "wild")
                .ToList();
            int availEnergy = energy.Sum(o => o.Value);
            int releaseDmg = Math.Min(10, c.Counters * 2);
            opts.Add("에너지 소비", "charge", null, availEnergy > 0);
            opts.Add($"방출 (현재 피해 {releaseDmg})", "release", null, g.Form == Form.Hero && c.Counters > 0);
            int pick = g.Choose(opts);
            // 큰 변경 — 능력 단위 라벨: 충전(Action)은 라벨 없음, 방출만 (attack).
            // ActivateCardCore의 카드 단위 범위(공격 라벨)를 안쪽 범위에서 덮는다.
            if (pick == 0)
            {
              using (g.EffectScope(c, attackLabel: false, thwartLabel: false))
              {
                // 에너지 자원만 골라 한 번에 여러 개 소비 — 실제로 낸 에너지 개수만큼 카운터가 오른다.
                if (energy.Count == 0) { g.Say("에너지 자원이 없습니다."); g.Ui.Sound(SoundKind.Bad); return; }
                var req = new PaymentRequest
                {
                    Title = "에너지 채널",
                    Message = "",
                    Card = c.Def,
                    Cost = 1,
                    RequireEnergy = true,
                    EnergyNeeded = 1,
                    OpenAmount = true,
                    MinAmount = 1,
                    DiscountAllowed = false,     // 헬리캐리어는 카드 플레이 비용만 줄인다
                    ConfirmLabel = "확인"
                };
                req.Options.AddRange(energy);
                PaymentResult pay = g.Pay(req);
                if (pay == null || pay.Cancelled) { g.Say("에너지 채널 취소"); return; }
                int paid = pay.Total;
                if (paid <= 0) { g.Say("에너지를 고르지 않아 취소합니다."); return; }
                c.Counters += paid;
                g.ApplyPayment(pay, paid);
                g.Say($"에너지 채널: 에너지 {paid}개 소비 → 카운터 {c.Counters}개");
                g.Ui.Animate(AnimKind.Banner, null, "에너지 카운터 +" + paid);
              }
            }
            else if (pick == 1)
            {
              using (g.EffectScope(c, attackLabel: true, thwartLabel: false))
              {
                if (g.Form != Form.Hero) { g.Say("방출은 히어로 형태에서만 사용할 수 있습니다."); g.Ui.Sound(SoundKind.Deny); return; }
                if (c.Counters <= 0) { g.Say("에너지 카운터가 없습니다."); g.Ui.Sound(SoundKind.Deny); return; }
                // v3.15.2 — 원문은 "Hero Action (attack)" 이다. 기절 상태에서 공격하면 기절만 제거하고
                //  공격은 해결하지 않는다(기본 공격·공격 이벤트와 같은 처리). 이 카드의 행동은 소모된다.
                if (g.Identity != null && g.Identity.Stunned)
                {
                    g.Identity.Status &= ~Status.Stunned;
                    // 코어 재검사 — 방출 비용은 '이 카드를 버리기'다. 기절로 능력이 취소돼도
                    // 비용은 지불한다(RRG Labeled Ability: "the entire ability (except for
                    // its costs) is canceled"). 소진으로 대신하지 않는다.
                    g.DiscardFromPlay(c);
                    g.Say("기절 상태라 방출하지 못하고 기절을 제거합니다. (비용으로 에너지 채널은 버립니다)");
                    g.Ui.Animate(AnimKind.Status, g.Identity.Uid, "기절!");
                    g.Ui.Refresh();
                    g.Ui.Pause(320);
                    return;
                }
                // v3.15.2 — 방출은 공격이므로 경호(Guard) 하수인을 지켜본다(전에는 업그레이드 피해로 보고 무시했다).
                Card target = g.PickEnemy("방출 대상", true, true, false);
                if (target == null) return;
                int dmg = Math.Min(10, c.Counters * 2);
                int counters = c.Counters;
                g.DiscardFromPlay(c);
                g.Say($"에너지 채널 방출: 카운터 {counters}개 → 피해 {dmg}점");
                g.Ui.Animate(AnimKind.HeroStrike, target.Uid, dmg.ToString());
                g.Ui.Pause(280);
                g.StrikeAndRetaliate(g.Identity, target, dmg, "에너지 채널", true);
              }
            }
        }
    }

    /// <summary>헬캣(01020) — 손으로 되돌린다.</summary>
    [CardHandler("01020", Trigger = CardTrigger.Activate)]
    public sealed class HellcatHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card)
        {
            Game g = rt.Game;
            Card c = card;
            if (CoreHeroCardHelpers.BlockIfExhausted(rt, c)) return;
            foreach (Card a in c.Attachments.ToList()) g.DiscardFromPlay(a);
            g.RemoveCardFromAllZones(c);   // 봇 검수 — 호스트 부착물 등 옛 구역 잔재 제거
            g.ResetCard(c);
            c.Zone = Zone.Hand;
            g.EnterHand(g.Active, c);
            g.Say("헬캣: 손으로 되돌립니다.");
            g.W92TryAbductReturnedAlly(c);   // 잔존 근사 19 — 손행도 플레이 이탈이다
        }
    }

    /// <summary>워 머신(01030) — 자신에게 피해 2, 각 적에게 피해 1.</summary>
    [CardHandler("01030", Trigger = CardTrigger.Activate)]
    public sealed class WarMachineHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card)
        {
            Game g = rt.Game;
            Card c = card;
            if (g.IsTextBlanked(c)) { g.Ui.Sound(SoundKind.Deny); return; }   // 구간1 재검수 — 본문 무효면 행동 없음
            if (CoreHeroCardHelpers.BlockIfExhausted(rt, c)) return;
            c.Exhausted = true;
            g.Say("워 머신: 자신에게 피해 2점을 입히고 각 적에게 피해 1점씩");
            g.DealDamage(c, 2, false, "워 머신");
            // "deal 2 damage to him →"는 피해 비용이다. 강인함이 막아도 비용을
            //   지불한 것으로 인정한다(2026-12-15 오상님 결정).
            if (!g.GameEnded)
            {
                // 코어 검수 A — 각 적 피해는 동시 피해 배치(울트론 III 드론 면역 판정, 01022 패턴).
                g.BeginEnemyDamageBatch();
                foreach (Card e in g.Enemies.ToList())
                {
                    if (g.GameEnded) break;
                    if (e != null) g.DealDamage(e, 1, false, "워 머신");
                }
                g.EndEnemyDamageBatch();
            }
        }
    }

    /// <summary>페퍼 포츠(01033) — 카드 비용을 지불할 때 자원으로 쓴다(안내만).</summary>
    [CardHandler("01033", Trigger = CardTrigger.Activate)]
    public sealed class PepperPottsHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card)
        {
            Game g = rt.Game;
            if (g.IsTextBlanked(card)) { g.Ui.Sound(SoundKind.Deny); return; }   // 구간1 재검수
            if (CoreHeroCardHelpers.BlockIfExhausted(rt, card)) return;
            g.Ui.Sound(SoundKind.Deny);
        }
    }

    /// <summary>마크 V 헬멧(01037) — 위협 1 제거(비행 중이면 각 음모).</summary>
    [CardHandler("01037", Trigger = CardTrigger.Activate)]
    public sealed class MarkVHelmetHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card)
        {
            Game g = rt.Game;
            Card c = card;
            if (CoreHeroCardHelpers.BlockIfExhausted(rt, c)) return;
            // 코어 재검사 — Hero Action (thwart)라 혼란 상태면 소진 비용만 내고 혼란을 제거한다.
            if (g.Identity != null && g.Identity.Confused)
            {
                g.Identity.Status &= ~Status.Confused;
                c.Exhausted = true;
                g.Say("마크 V 헬멧: 혼란 상태라 위협을 제거하지 못하고 혼란을 제거합니다.");
                g.Ui.Animate(AnimKind.Status, g.Identity.Uid, "혼란!");
                g.Ui.Refresh();
                return;
            }
            // 구간5B — (저지) 능력: 순찰이면 메인 음모 제외, 위협 제거 차단 음모도 후보 제외.
            var schemes = new List<Card>();
            bool patrolBlocks = g.PatrolBlocksMainAgainstActive() &&
                !g.W6IgnoresPatrol && !g.Wave4IgnoresPatrol && !g.W73IgnorePatrolThisThwart;
            if (g.Threat > 0 && !g.CrisisInPlay && !patrolBlocks &&
                !g.ThreatRemovalBlockedForCandidate(g.MainScheme, ThreatRemovalSource.HeroThwart)) schemes.Add(g.MainScheme);
            schemes.AddRange(g.VisibleSideSchemes().Where(s => s.Threat > 0 && // 구간11 재검수 B: 3B 중복 제외
                !g.ThreatRemovalBlockedForCandidate(s, ThreatRemovalSource.HeroThwart)));
            if (schemes.Count == 0) { g.Say("위협을 제거할 음모가 없습니다."); g.Ui.Sound(SoundKind.Deny); return; }
            c.Exhausted = true;
            if (g.Aerial)
            {
                foreach (Card s in schemes.ToList())
                {
                    if (g.GameEnded) break;
                    g.RemoveThreat(s, 1, "마크 V 헬멧 (비행)", ThreatRemovalSource.HeroThwart);
                }
            }
            else
            {
                Card s = g.PickSchemeForThreatRemoval(1, true);   // 구간5B — (저지) 능력
                if (s != null) g.RemoveThreat(s, 1, "마크 V 헬멧", ThreatRemovalSource.HeroThwart);
            }
        }
    }

    /// <summary>동력 건틀릿(01038) — 피해 1(비행 중이면 2) 공격.</summary>
    [CardHandler("01038", Trigger = CardTrigger.Activate)]
    public sealed class PowerGauntletHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card)
        {
            Game g = rt.Game;
            Card c = card;
            if (CoreHeroCardHelpers.BlockIfExhausted(rt, c)) return;
            // 코어 재검사 — Hero Action (attack)이라 기절 상태면 소진 비용만 내고 기절을 제거한다.
            if (g.Identity != null && g.Identity.Stunned)
            {
                g.Identity.Status &= ~Status.Stunned;
                c.Exhausted = true;
                g.Say("동력 건틀릿: 기절 상태라 공격하지 못하고 기절을 제거합니다.");
                g.Ui.Animate(AnimKind.Status, g.Identity.Uid, "기절!");
                g.Ui.Refresh();
                return;
            }
            Card target = g.PickEnemy("동력 건틀릿 — 공격 대상");
            if (target == null) return;
            bool aerial = g.Aerial;
            int dmg = aerial ? 2 : 1;
            c.Exhausted = true;
            g.Say($"동력 건틀릿: 피해 {dmg}" + (aerial ? " (비행)" : ""));
            g.Ui.Animate(AnimKind.HeroStrike, target.Uid, dmg.ToString());
            g.Ui.Pause(200);
            g.StrikeAndRetaliate(g.Identity, target, dmg, "동력 건틀릿", false);   // v1.9.1 — (공격)이므로 보복이 발동한다
        }
    }

    /// <summary>로켓 부츠(01039) — [mental] 자원으로 이번 페이즈 [[비행]].</summary>
    [CardHandler("01039", Trigger = CardTrigger.Activate)]
    public sealed class RocketBootsHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card)
        {
            Game g = rt.Game;
            Card c = card;
            if (CoreHeroCardHelpers.BlockIfExhausted(rt, c)) return;
            // 코어 검수 D — AerialTemp(로켓 부츠로 얻은 비행)만이 아니라 코스믹 플라이트 등
            // 다른 출처로 이미 [[비행]]이어도 중복 사용을 막는다(자원·소진 낭비 방지).
            if (g.Aerial) { g.Say("이미 비행 특성을 가지고 있어 로켓 부츠를 사용할 필요가 없습니다."); g.Ui.Sound(SoundKind.Deny); return; }
            var mental = g.BuildPaymentOptions(null).Where(o => o.Type == "mental" || o.Type == "wild").ToList();
            if (mental.Count == 0) { g.Say("정신 자원이 없습니다."); g.Ui.Sound(SoundKind.Bad); return; }
            var req = new PaymentRequest
            {
                Title = "로켓 부츠",
                Message = "[mental] 자원을 소모해 페이즈가 끝날 때까지 [[비행]] 특성을 얻습니다.",
                Card = c.Def,
                Cost = 1,
                RequireMix = "m",
                CancelLabel = "취소"
            };
            req.Options.AddRange(mental);
            PaymentResult pay = g.Pay(req);
            if (pay == null || pay.Cancelled) return;
            if (!Game.PaymentMeets(req, pay)) { g.Say("정신 자원이 부족합니다."); g.Ui.Sound(SoundKind.Bad); return; }
            g.ApplyPayment(pay, 1);
            c.Exhausted = true;
            g.AerialTemp = true;
            g.Say("로켓 부츠: 페이즈가 끝날 때까지 [[비행]] 특성!");
            g.Ui.Animate(AnimKind.Banner, null, "비행!");
        }
    }

    /// <summary>초인 법무 부서(01026) — 일상 형태, [mental] 자원으로 위협 2 제거.</summary>
    [CardHandler("01026", Trigger = CardTrigger.Activate)]
    public sealed class SuperhumanLawDivisionHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card)
        {
            Game g = rt.Game;
            Card c = card;
            if (CoreHeroCardHelpers.BlockIfExhausted(rt, c)) return;
            if (g.Form != Form.AlterEgo) { g.Say("초인 법무 부서는 일상 형태에서만 사용할 수 있습니다."); g.Ui.Sound(SoundKind.Deny); return; }
            var mental = g.BuildPaymentOptions(null).Where(o => o.Type == "mental" || o.Type == "wild").ToList();
            if (mental.Count == 0) { g.Say("정신 자원이 없습니다."); g.Ui.Sound(SoundKind.Bad); return; }
            // 코어 검수 D — 대상 음모를 결제 전에 고른다. 제거 가능한 음모가 없으면
            // (위협 0·위기 아이콘·제거 차단 등) PickSchemeForThreatRemoval이 null을 돌려
            // 개시를 차단하므로 자원·소진이 낭비되지 않는다.
            Card sch = g.PickSchemeForThreatRemoval(2);
            if (sch == null) { g.Ui.Sound(SoundKind.Deny); return; }
            var req = new PaymentRequest
            {
                Title = "초인 법무 부서",
                Message = "[mental] 자원을 소모해 음모 하나에서 위협 2를 제거합니다.",
                Card = c.Def,
                Cost = 1,
                RequireMix = "m",
                CancelLabel = "취소"
            };
            req.Options.AddRange(mental);
            PaymentResult pay = g.Pay(req);
            if (pay == null || pay.Cancelled) return;
            if (!Game.PaymentMeets(req, pay)) { g.Say("정신 자원이 부족합니다."); g.Ui.Sound(SoundKind.Bad); return; }
            g.ApplyPayment(pay, 1);
            c.Exhausted = true;
            g.RemoveThreat(sch, 2, "초인 법무 부서");
        }
    }

    /// <summary>스타크 타워(01034) — 일상 형태, 버린 더미에서 가장 위에 있는 [[기술]] 업그레이드를 손으로.</summary>
    [CardHandler("01034", Trigger = CardTrigger.Activate)]
    public sealed class StarkTowerHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card)
        {
            Game g = rt.Game;
            Card c = card;
            if (CoreHeroCardHelpers.BlockIfExhausted(rt, c)) return;
            if (g.Form != Form.AlterEgo) { g.Say("스타크 타워는 일상 형태에서만 사용할 수 있습니다."); g.Ui.Sound(SoundKind.Deny); return; }
            // v2.0 Phase 3 (4.3 G) — "플레이어 하나를 정합니다. 그 플레이어는 …"
            PlayerState tgt = g.PlayerCount > 1
                ? g.ChooseOnePlayer("스타크 타워 — 대상 플레이어", "그 플레이어의 버린 더미에서 가장 위에 있는 [[기술]] 업그레이드를 손으로 되돌립니다.")
                : g.Active;
            if (tgt == null) tgt = g.Active;
            // 사용자 결정(2026-12-12) — 원본 "the topmost [[Tech]] upgrade in their discard pile"은
            // 맨 위 카드가 테크일 때만이 아니라, 위에서부터 처음 만나는 테크 업그레이드라는 뜻이다
            // (페퍼 포츠의 "the top card"·RRG v1.8 에라타 "topmost treachery"와 같은 용법 대조).
            Card tech = null;
            for (int i = tgt.Discard.Count - 1; i >= 0; i--)
            {
                Card cand = tgt.Discard[i];
                if (cand.Def.Kind == CardType.Upgrade && g.HasTrait(cand, "Tech")) { tech = cand; break; }
            }
            if (tech == null) { g.Say("버린 카드 더미에 [[기술]] 업그레이드가 없습니다."); g.Ui.Sound(SoundKind.Deny); return; }
            c.Exhausted = true;
            tgt.Discard.Remove(tech);
            g.ResetCard(tech);
            tech.Zone = Zone.Hand;
            rt.EnterHand(tgt, tech);
            g.Say($"스타크 타워: {tgt.Label}의 버린 더미에서 {Josa.Eul(tech.Name)} 손으로 되돌립니다.");
        }
    }

    /// <summary>
    /// 블랙 팬더 업그레이드의 '특별' 능력 — 와칸다 포에버! 가 원하는 순서로 해결한다.
    /// 팬서 클로·비브라늄 슈트는 Special (attack)이라 각 단계가 따로 해결되는 공격이다
    /// (RRG v1.8 p.10 Attack (Player Ability Type)). 보복은 단계마다, 공격 뒤에도
    /// 플레이 영역에 남아 있는 대상만 발동한다 (2026-12-12 사용자 결정으로 원작대로 수정).
    /// </summary>
    internal static class BlackPantherSpecials
    {
        public static void ResolveSequence(CardRuntime rt, string previewCode = "01043a")
        {
            int retaliate = 0;
            Card retaliateTarget = null;
            ResolveSequence(rt, ref retaliate, ref retaliateTarget, previewCode);
        }

        /// <summary>연속 처리 — 보복 누적값을 호출자(Game 의 호환 진입점)와 함께 쓴다.</summary>
        public static void ResolveSequence(CardRuntime rt, ref int retaliate, ref Card retaliateTarget, string previewCode = "01043a")
        {
            Game g = rt.Game;
            var ups = g.Play.Where(c => c.Def.Kind == CardType.Upgrade && g.HasTrait(c, "Black Panther") && !g.IsTextBlanked(c)).ToList();   // 구간1 재검수 — 본문 무효 업그레이드는 특별 능력 없음
            if (ups.Count == 0)
            {
                g.Say("와칸다 포에버!: 조종 중인 블랙 팬서 업그레이드가 없습니다.");
                return;
            }
            g.Say($"와칸다 포에버! — 업그레이드 {ups.Count}장의 특별 능력을 연속으로 해결합니다.");
            // 보복은 각 공격 단계가 끝날 때마다 그 단계 안에서 발동한다(아래 ResolveSpecial).
            retaliate = 0;
            retaliateTarget = null;
            g.Ui.Animate(AnimKind.Banner, null, "와칸다 포에버!");
            g.Ui.Sound(SoundKind.Phase);
            var remaining = new List<Card>(ups);
            int step = 1;
            while (remaining.Count > 0 && !g.GameEnded)
            {
                Card up = remaining[0];
                if (remaining.Count > 1)
                {
                    ChoicePrompt p = new ChoicePrompt
                    {
                        Title = "와칸다 포에버!",
                        Message = $"다음으로 해결할 업그레이드를 고르세요. ({step}번째 단계)",
                        PreviewCode = previewCode   // 2026-12-24 — 변형(a~d)별 미리보기·카드 상세
                    };
                    foreach (Card u in remaining) p.Add(u.Name, u);
                    int i = g.Choose(p);
                    if (i >= 0 && i < p.Options.Count) up = (Card)p.Options[i].Tag;
                }
                remaining.Remove(up);
                bool final = remaining.Count == 0;
                g.Say($"── {up.Name}의 특별 능력" + (final ? " (마지막 단계)" : ""));
                ResolveSpecial(rt, up, final, ref retaliate, ref retaliateTarget);
                step++;
                g.Ui.Refresh();
            }
            // 보복 누적값은 더 이상 쓰지 않는다(호출자 호환용으로 0/null 유지).
            retaliate = 0;
            retaliateTarget = null;
        }

        /// <summary>업그레이드 하나의 '특별' 능력 — 마지막 단계면 피해·위협이 2배.</summary>
        public static void ResolveSpecial(CardRuntime rt, Card upgrade, bool final, ref int retaliate, ref Card retaliateTarget)
        {
            Game g = rt.Game;
            if (upgrade == null || g.GameEnded) return;
            // 코어 재검사 — 팬서 클로·비브라늄 슈트는 Special (attack), 전술 천재는
            // Special (thwart)다. 기절/혼란 상태면 그 단계는 상태 제거로 대체된다.
            if ((upgrade.Def.Code == "01047" || upgrade.Def.Code == "01049" ||
                 upgrade.Def.Code == "51011" || upgrade.Def.Code == "51013")   // Wave 9 — 슈리 팬서 클로·비브라늄 슈트도 특별(공격)
                && g.Identity != null && g.Identity.Stunned)
            {
                g.Identity.Status &= ~Status.Stunned;
                g.Say($"{upgrade.Name}: 기절 상태라 이 단계는 기절 제거로 대체됩니다.");
                g.Ui.Animate(AnimKind.Status, g.Identity.Uid, "기절!");
                return;
            }
            if ((upgrade.Def.Code == "01048" || upgrade.Def.Code == "51010") && g.Identity != null && g.Identity.Confused)   // Wave 9 — 키모요 구슬도 특별(저지)
            {
                g.Identity.Status &= ~Status.Confused;
                g.Say("전술 천재: 혼란 상태라 이 단계는 혼란 제거로 대체됩니다.");
                g.Ui.Animate(AnimKind.Status, g.Identity.Uid, "혼란!");
                return;
            }
            switch (upgrade.Def.Code)
            {
                // Wave 9 — 슈리 팩 [[블랙 팬서]] 업그레이드(51010~51013)는 Wave95 본체로 위임한다.
                case "51010":
                case "51011":
                case "51012":
                case "51013":
                    g.W95ResolveNewSpecial(upgrade);
                    break;
                case "01046": // 에너지 단검 — 빌런과 교전 중인 하수인에게
                {
                    int dmg = final ? 2 : 1;
                    // v3.7 (0-16) — 다중 빌런 전투에서는 빌런을 플레이어가 고른다.
                    Card daggerTarget = g.PickVillainForEffect("에너지 단검 — 대상 빌런");
                    if (daggerTarget != null) g.DealDamage(daggerTarget, dmg, false, "에너지 단검", true);
                    var engaged = g.PlayerCount > 1
                        ? g.MinionsEngagedWith(g.ChooseOnePlayer("에너지 단검 — 대상 플레이어",
                            "그 플레이어와 교전 중인 각 적에게도 피해를 줍니다."))
                        : g.Minions.ToList();
                    foreach (Card m in engaged.ToList())
                    {
                        if (g.GameEnded) break;
                        if (!g.Minions.Contains(m)) continue;
                        g.DealDamage(m, dmg, false, "에너지 단검");
                    }
                    break;
                }
                case "01047": // 팬서 클로 — (공격) 이므로 보복 대상이 된다
                {
                    int dmg = final ? 4 : 2;
                    Card target = g.PickEnemy("팬서 클로 — 공격 대상");
                    if (target != null)
                    {
                        g.Ui.Animate(AnimKind.HeroStrike, target.Uid, dmg.ToString());
                        g.Ui.Pause(220);
                        g.StripToughForPiercing(target, g.Identity);
                        int stageBefore = g.VillainStage;
                        g.DealDamage(target, dmg, false, "팬서 클로", true);
                        // Special (attack) — 이 단계가 하나의 공격이라 보복이 지금 발동한다.
                        ApplyStepRetaliate(g, target, stageBefore);
                    }
                    break;
                }
                case "01048": // 전술 천재
                {
                    int amount = final ? 2 : 1;
                    Card sch = g.PickSchemeForThreatRemoval(amount, true); // 구간5 재검수 — Special (thwart)라 순찰·차단 필터 적용
                    if (sch != null) g.RemoveThreat(sch, amount, "전술 천재", ThreatRemovalSource.HeroThwart);
                    break;
                }
                case "01049": // 비브라늄 슈트 — 히어로 피해를 적에게 이동
                {
                    int amount = final ? 2 : 1;
                    if (g.Identity.Damage <= 0) { g.Say("비브라늄 슈트: 옮길 히어로 피해가 없습니다."); break; }
                    // 코어 재검사 — 원문은 Special (attack)이다. 경호를 지켜야 하고 보복도 받는다.
                    Card target = g.PickEnemy("비브라늄 슈트 — 피해를 옮길 대상");
                    if (target == null)
                    {
                        // v1.9.12 — 적이 없거나 대상을 고르지 못했을 때 조용히 넘어가지 않고 이유를 남긴다.
                        g.Say("비브라늄 슈트: 피해를 옮길 적이 없어 효과가 없습니다.");
                        break;
                    }
                    int move = Math.Min(amount, g.Identity.Damage);
                    int stageBefore = g.VillainStage;
                    // v1.9.12 — 실제로 옮겨진 만큼만 히어로 피해를 줄인다.
                    int moved = g.MoveDamage(target, move, "비브라늄 슈트");
                    g.Identity.Damage -= moved;
                    if (moved > 0)
                        g.Say($"비브라늄 슈트: 히어로 피해 {moved}점을 {target.Name}에게 옮깁니다.");
                    else
                        g.Say($"비브라늄 슈트: {target.Name}에게는 더 받을 피해가 없어 옮기지 못했습니다.");
                    // Special (attack) — 이 단계가 하나의 공격이라 보복이 지금 발동한다.
                    ApplyStepRetaliate(g, target, stageBefore);
                    break;
                }
            }
        }

        /// <summary>
        /// 공격 단계 하나의 보복 — 공격 뒤에도 플레이 영역에 남아 있는 대상만 발동한다
        /// (RRG v1.8 p.38 Retaliate). 빌런 단계가 바뀌었으면 새 단계 빌런이 보복한다
        /// (일반 공격 경로 PlayerActions의 보복 처리와 같은 방식).
        /// </summary>
        private static void ApplyStepRetaliate(Game g, Card target, int stageBefore)
        {
            if (g.GameEnded || target == null || g.Identity == null) return;
            Card retaliator = target;
            if (target.Def != null && target.Def.Kind == CardType.Villain &&
                g.VillainStage != stageBefore && g.Villain != null)
                retaliator = g.Villain;
            // 격파된 하수인은 보복하지 않는다.
            if (g.Enemies.Contains(retaliator))
            {
                int ret = g.RetaliateOf(retaliator);
                if (ret > 0)
                {
                    g.Say($"보복 {ret}: {g.IdentityName}에게 피해 {ret}점");
                    g.DealDamage(g.Identity, ret, false, "보복", sourceCard: retaliator);
                }
            }
            // v3.15.21 — Special (attack) 단계도 히어로 공격이라 야른비외른·전투의 분노를
            //   단계마다 제시한다(공용 경로 StrikeAndRetaliate를 타지 않는 공격이라 여기서 연결).
            bool minionDefeated = target.Def != null && target.Def.Kind == CardType.Minion &&
                !g.Minions.Contains(target);
            g.Wave1BAfterHeroStrike(target, minionDefeated);
        }
    }

    /// <summary>와칸다 포에버!(01043a~d) — 조종 중인 블랙 팬더 업그레이드의 '특별'을 원하는 순서로 해결.</summary>
    [CardHandler("01043a", Trigger = CardTrigger.Event)]
    [CardHandler("01043b", Trigger = CardTrigger.Event)]
    [CardHandler("01043c", Trigger = CardTrigger.Event)]
    [CardHandler("01043d", Trigger = CardTrigger.Event)]
    public sealed class WakandaForeverHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            BlackPantherSpecials.ResolveSequence(rt, card.Def.Code);
        }
    }

    /// <summary>향상된 스파이더센스(01004) — 배반 카드의 '공개될 때'를 모두 무효화한다(난입).</summary>
    [CardHandler("01004", Trigger = CardTrigger.Interrupt)]
    public sealed class EnhancedSpiderSenseHandler : IInterruptHandler
    {
        public bool TryCancel(CardRuntime rt, Card handCard, Card treachery)
        {
            Game g = rt.Game;
            if (treachery == null || g.GameEnded) return false;
            if (g.Form != Form.Hero) return false;
            Card ess = handCard;
            if (ess == null) return false;
            int cost = g.ComputeCost(ess.Def);
            if (!g.CanAfford(cost)) return false;

            var p = new ChoicePrompt
            {
                Title = "향상된 스파이더센스",
                PreviewCode = "01004",
                Mode = ChoiceMode.Interrupt,
                CancelLabel = "넘어간다"
            };
            p.Add("사용한다 — 배반 효과 무효", ess, ess.Name + " (손패)");
            if (g.Choose(p) != 0 || !g.Hand.Contains(ess)) return false;

            if (cost > 0)
            {
                var req = new PaymentRequest
                {
                    Title = "향상된 스파이더센스", CardKo = ess.Def.Ko, Message = $"비용 {Josa.Eul(cost)} 지불하세요.",
                    Card = ess.Def, PlayingCard = ess, Cost = cost
                };
                req.Options.AddRange(g.BuildPaymentOptions(ess));
                PaymentResult pay = g.Pay(req);
                if (pay == null || pay.Cancelled) return false;
                if (!Game.PaymentMeets(req, pay)) { g.Ui.Sound(SoundKind.Deny); return false; }
                g.ApplyPayment(pay, cost, ess);
            }
            else g.ConsumeOneShotDiscounts(ess);
            g.DiscardFromHand(ess);
            g.ToEncounterDiscard(treachery);
            g.Say($"향상된 스파이더센스: '{treachery.Name}'의 '공개될 때' 효과를 모두 무효화했습니다.");
            g.Ui.Animate(AnimKind.Banner, null, "향상된 스파이더센스!");
            g.Ui.Sound(SoundKind.Thwart);
            return true;
        }
    }

    /// <summary>위기 개입(01012) — 위협 2 제거, 비행 중이면 4(음모를 나눠서).</summary>
    [CardHandler("01012", Trigger = CardTrigger.Event)]
    public sealed class CrisisInterventionHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            Game g = rt.Game;
            // 구간1 재검수 — "Then, if you have the Aerial trait"라 비행 여부는
            // 첫 위협 제거가 끝난 뒤에 판정한다.
            Card first = g.PickSchemeForThreatRemoval(2);
            if (first != null) g.RemoveThreat(first, 2, "위기 개입", ThreatRemovalSource.HeroThwart);
            if (first != null && g.Aerial)
            {
                var others = new List<Card>();
                // 2026-12-24 — 비행 시 두 번째 음모 후보에도 위협 제거 차단 필터를 적용한다.
                // 구간1 재검수 — 순찰·위기 무시·캉 시간대·자매의 경쟁·복수 메인 음모까지
                // PickSchemeForThreatRemoval 후보 필터와 같게 맞춘다.
                bool patrolBlocks = g.PatrolBlocksMainAgainstActive() &&
                    !g.W6IgnoresPatrol && !g.Wave4IgnoresPatrol && !g.W73IgnorePatrolThisThwart;
                bool crisisOk = !g.CrisisInPlay || g.MtsIgnoreCrisis || g.Wave4IgnoresCrisis ||
                    g.W6IgnoresCrisis || g.W73IgnoreCrisisThisThwart;
                if (first != g.MainScheme && g.Threat > 0 && crisisOk && !patrolBlocks &&
                    !g.ThreatRemovalBlockedForCandidate(g.MainScheme, ThreatRemovalSource.HeroThwart))
                    others.Add(g.MainScheme);
                if (g.IsTowerDefense && crisisOk && !patrolBlocks)
                    others.AddRange(g.TdSchemes.Where(m => m != g.MainScheme && m != first && m.Threat > 0 &&
                        !g.ThreatRemovalBlockedForCandidate(m, ThreatRemovalSource.HeroThwart)));
                if (g.IsVenomGoblin)
                    others.AddRange(g.SmMains.Where(m => m != g.MainScheme && m != first && m.Threat > 0 &&
                        !g.ThreatRemovalBlockedForCandidate(m, ThreatRemovalSource.HeroThwart)));
                others.AddRange(g.VisibleSideSchemes().Where(s => s != first && s.Threat > 0 && // 구간11 재검수 B: 3B 중복 제외
                    !(g.KangTimeSplit && s.Owner != null && !g.KangSameZone(s.Owner, g.Active)) &&
                    !(s.Def != null && s.Def.Code == "18025" && !g.IsGamora) &&
                    !g.ThreatRemovalBlockedForCandidate(s, ThreatRemovalSource.HeroThwart)));
                if (others.Count > 0)
                {
                    Card second = g.PickSchemeList("위기 개입 — 두 번째 음모", others);
                    if (second != null) g.RemoveThreat(second, 2, "위기 개입 (비행)", ThreatRemovalSource.HeroThwart);
                }
            }
        }
    }

    /// <summary>감마 슬램(01021) — 받은 피해만큼(최대 15) 공격.</summary>
    [CardHandler("01021", Trigger = CardTrigger.Event)]
    public sealed class GammaSlamHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            Game g = rt.Game;
            Card target = g.PickEnemy("공격 대상");
            if (target == null) { g.Say("대상이 없어 효과가 사라집니다."); return; }
            int dmg = Math.Min(15, Math.Max(0, g.Identity.Damage));
            g.Say($"감마 슬램: 받은 피해 {g.Identity.Damage} → 피해 {dmg}");
            g.Ui.Animate(AnimKind.HeroStrike, target.Uid, dmg.ToString());
            g.Ui.Pause(300);
            g.StrikeAndRetaliate(g.Identity, target, dmg, "감마 슬램", true);
        }
    }

    /// <summary>지면 강타(01022) — 모든 적에게 피해 1.</summary>
    [CardHandler("01022", Trigger = CardTrigger.Event)]
    public sealed class GroundStompHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            Game g = rt.Game;
            g.BeginEnemyDamageBatch();   // v3.12.1 — 동시 피해(울트론 III 면역 판정)
            foreach (Card e in g.Enemies.ToList())
            {
                if (g.GameEnded) break;
                if (e == null) continue;
                g.DealDamage(e, 1, false, "지면 강타");
            }
            g.EndEnemyDamageBatch();
            g.Ui.Animate(AnimKind.Banner, null, "지면 강타!");
        }
    }

    /// <summary>법률 실무(01023) — 손에서 버린 카드 수만큼 위협 제거(최대 5).</summary>
    [CardHandler("01023", Trigger = CardTrigger.Event)]
    public sealed class LegalPracticeHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            Game g = rt.Game;
            int discarded = 0;
            for (int i = 0; i < 5 && g.Hand.Count > 0; i++)
            {
                ChoicePrompt p = new ChoicePrompt
                {
                    Title = "법률 실무",
                    Message = $"버릴 카드를 고르세요. (지금까지 {discarded}장 버림, 최대 5장)",
                    PreviewCode = "01023",
                    Mode = ChoiceMode.TargetHand,
                    CancelLabel = "그만 버린다"
                };
                foreach (Card h in g.Hand) p.Add(h.Name, h);
                int pick = g.Choose(p);
                if (pick < 0) break;
                Card drop = (Card)p.Options[pick].Tag;
                g.DiscardFromHand(drop);
                g.Say($"법률 실무: {Josa.Eul(drop.Name)} 버립니다.");
                discarded++;
            }
            if (discarded == 0) { g.Say("법률 실무: 버린 카드가 없어 위협을 제거하지 못합니다."); return; }
            Card sch = g.PickSchemeForThreatRemoval(discarded);
            if (sch != null) g.RemoveThreat(sch, discarded, "법률 실무");
        }
    }

    /// <summary>이중 인격(01025) — 형태를 바꾸고 인쇄된 손패 크기까지 드로우.</summary>
    [CardHandler("01025", Trigger = CardTrigger.Event)]
    public sealed class SplitPersonalityHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            Game g = rt.Game;
            // v3.15.2 — 형태를 직접 대입하지 않고 정식 변신 경로를 탄다.
            //  (전에는 OnFormChanged · Wave2/Wave3OnFormChanged · W63/W64/W65AfterFormChanged 를
            //   모두 건너뛰어, 쉬헐크 01019a '이 정도도 못 들어?' 피해 2 같은 변신 반응이 발동하지 않았다.)
            // 2026-12-24 — "Then, draw..."는 전환이 실제로 일어났을 때만 이어진다.
            // 형태 전환이 막히면 드로우도 하지 않는다.
            if (!g.ChangeFormByEffect()) return;
            int printed = g.Form == Form.Hero ? g.HeroDef.Hand : g.AlterDef.Hand;
            // 아이언맨 인쇄 손패 크기는 최대 7이다(01029a 원문).
            if (g.Form == Form.Hero && g.HeroDef.Code == "01029a") printed = Math.Min(7, 1 + g.TechUpgradeCount);
            int need = printed - g.Hand.Count;
            if (need > 0) g.DrawToHand(need);
        }
    }

    /// <summary>리펄서 블래스트(01031) — 덱 5장을 버리고 [energy] 아이콘 수만큼 추가 피해.</summary>
    [CardHandler("01031", Trigger = CardTrigger.Event)]
    public sealed class RepulsorBlastHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            Game g = rt.Game;
            Card target = g.PickEnemy("공격 대상");
            if (target == null) { g.Say("대상이 없어 효과가 사라집니다."); return; }
            int energy = 0;
            var dropped = new List<Card>();
            if (g.Deck.Count == 0) g.RefillPlayerDeckIfEmpty();
            for (int i = 0; i < 5 && g.Deck.Count > 0; i++)
            {
                Card top = g.TopDiscardCandidate();
                if (top == null) break;
                dropped.Add(top);
                // 원문 "printed [energy] resource" — 인쇄된 [energy] 아이콘만 센다.
                // RRG v1.8 Wild Resource(p.48): 지불 중이 아닌 만능은 만능 특성만
                // 가지므로 [wild]는 [energy]로 세지 않는다(2026-12-26 보고 확인).
                energy += top.Def.Res.Count(r => r == "energy");
            }
            if (dropped.Count > 0 && g.Deck.Count == 0) g.RefillPlayerDeckIfEmpty();
            int dmg = 1 + energy * 2;
            int wild = dropped.Sum(c => c.Def.Res.Count(r => r == "wild"));
            if (dropped.Count > 0) g.Ui.RevealTaken(dropped, $"리펄서 블래스트 — 에너지 아이콘 {energy}개 → {target.Name}에게 피해 {dmg}" + (wild > 0 ? $" (만능 {wild}개는 에너지로 세지 않음)" : ""));   // 덱에서 버린 카드 확인
            g.Say($"리펄서 블래스트: 버린 카드 {string.Join(", ", dropped.Select(c => c.Name))} — [energy] {energy}개 → 피해 {dmg}");
            g.Ui.Animate(AnimKind.HeroStrike, target.Uid, dmg.ToString());
            g.Ui.Pause(280);
            g.StrikeAndRetaliate(g.Identity, target, dmg, "리펄서 블래스트", true);
        }
    }

    /// <summary>초음속 펀치(01032) — 피해 4(비행 중이면 8).</summary>
    [CardHandler("01032", Trigger = CardTrigger.Event)]
    public sealed class SupersonicPunchHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            Game g = rt.Game;
            Card target = g.PickEnemy("공격 대상");
            if (target == null) { g.Say("대상이 없어 효과가 사라집니다."); return; }
            bool aerial = g.Aerial;
            int dmg = aerial ? 8 : 4;
            g.Say($"초음속 펀치: 피해 {dmg}" + (aerial ? " (비행)" : ""));
            g.Ui.Animate(AnimKind.HeroStrike, target.Uid, dmg.ToString());
            g.Ui.Pause(300);
            g.StrikeAndRetaliate(g.Identity, target, dmg, "초음속 펀치", true);
        }
    }

    /// <summary>선조의 지혜(01042) — 버린 더미에서 최대 3장을 골라 덱에 섞는다.</summary>
    [CardHandler("01042", Trigger = CardTrigger.Event)]
    public sealed class AncestralKnowledgeHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            Game g = rt.Game;
            var pickedNames = new List<string>();   // v3.12.1 — 같은 이름(title)의 카드는 같은 카드다
            for (int i = 0; i < 3; i++)
            {
                // v3.12.1 — "서로 다른 카드 3장": 같은 이름의 카드는 후보에서 빼고 보여 준다(공식 FAQ).
                // v3.13.2 — 이벤트 카드는 해결 전에 버린 더미에 들어가 있으므로, 방금 플레이한 자기 자신은
                //           버린 더미 카드가 아니다 — 후보에서 뺀다(다른 사본은 고를 수 있다).
                var candidates = g.Discard.Where(d => d != card && (d.Def == null || !pickedNames.Contains(d.Name))).ToList();
                if (candidates.Count == 0) break;
                ChoicePrompt p = new ChoicePrompt
                {
                    Title = "선조의 지혜",
                    Message = $"덱에 섞을 카드를 고르세요. ({i}/3)",
                    PreviewCode = "01042",
                    CancelLabel = "그만 고른다"
                };
                foreach (Card d in candidates) p.Add(d.Name, d);
                int pick = g.Choose(p);
                if (pick < 0) break;
                Card chosen = (Card)p.Options[pick].Tag;
                pickedNames.Add(chosen.Name);
                g.Discard.Remove(chosen);
                g.ResetCard(chosen);
                chosen.Zone = Zone.Deck;
                g.Deck.Add(chosen);
                g.Say($"선조의 지혜: {Josa.Eul(chosen.Name)} 덱에 섞습니다.");
            }
            g.Shuffle(g.Deck);
        }
    }
}
