using System;
using System.Collections.Generic;
using System.Linq;

namespace MarvelChampionsPC.Engine.Cards.Handlers
{
    /// <summary>
    /// Wave 1(캡틴 아메리카 · 미즈 마블 · 그린 고블린) 플레이어 카드 핸들러.
    ///
    /// 기존 `Wave1.cs` 의 switch 본문을 **그대로** 옮긴 것이다. 게임 상태는 CardRuntime 의
    /// Game 공개 API로만 건드리고, 로그 문구·호출 순서·연출은 한 글자도 바꾸지 않는다
    /// (카드 골든 765/765 로 확인).
    /// </summary>
    public static class Wave1PlayerHandlers
    {
        /// <summary>발동 공통 관문 — 기존 ActivateWave1 첫머리의 '이미 소진' 검사와 같은 문구.</summary>
        internal static bool BlockIfExhausted(CardRuntime rt, Card c)
        {
            Game g = rt.Game;
            if (c.Exhausted && c.Def.Code != "01068")
            {
                g.Say($"{Josa.Iga(c.Name)} 이미 소진되었습니다.");
                g.Ui.Sound(SoundKind.Deny);
                return true;
            }
            return false;
        }
    }

    /// <summary>방패 던지기(03006) — 방패를 손으로 되돌리고, 버린 카드 수만큼 서로 다른 적에게 각각 피해 4.</summary>
    [CardHandler("03006", Trigger = CardTrigger.Event)]
    public sealed class ShieldThrowHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            Game g = rt.Game;
            Card shield = g.Play.FirstOrDefault(c => c.Def.Code == "03009");
            if (shield == null) { g.Say("방패 던지기: 캡틴 아메리카의 방패가 플레이 영역에 없습니다."); return; }
            int x = 0;
            // v3.15.19 — X에 인쇄된 상한은 없다. (전에는 5장으로 막아 손패가 6장 이상이면
            //  그 이상 버릴 수 없었다.)
            while (g.Hand.Count > 0)
            {
                var p = new ChoicePrompt
                {
                    Title = "방패 던지기",
                    Message = $"추가로 버릴 카드를 고르세요. (지금까지 {x}장, 적 최대 {x + g.Hand.Count}명)",
                    PreviewCode = "03006",
                    Mode = ChoiceMode.TargetHand,
                    CancelLabel = "그만 버린다"
                };
                foreach (Card h in g.Hand) p.Add(h.Name, h);
                int i = g.Choose(p);
                if (i < 0) break;
                Card drop = (Card)p.Options[i].Tag;
                g.DiscardFromHand(drop);
                g.Say($"방패 던지기: {Josa.Eul(drop.Name)} 버립니다.");
                x++;
            }
            // v3.15.19 — 방패를 손으로 되돌리는 것도 비용의 일부라 X=0이어도 되돌린다.
            //  (전에는 X=0이면 방패가 플레이 영역에 남았다.)
            g.Play.Remove(shield);
            g.ResetCard(shield);
            shield.Zone = Zone.Hand;
            g.EnterHand(g.Active, shield);
            if (x == 0) { g.Say("방패 던지기: 카드를 버리지 않아 피해를 주지 못합니다. 방패는 손으로 돌아갑니다."); return; }
            // v1.8.7 — 공식 룰: '서로 다른 적 X명'에게 각각 1방(피해 4)씩, 동시 피해.
            var pool = new List<Card>();
            if (!g.GuardMinionInPlay)
            {
                if (g.IsWreckingCrew)
                {
                    foreach (Card v in g.CrewVillains) if (!g.CrewAttackBlocked(v)) pool.Add(v);
                }
                else if (g.Villain != null) pool.Add(g.Villain);
            }
            pool.AddRange(g.Minions);
            int shots = Math.Min(x, pool.Count);
            if (shots <= 0)
            {
                g.Say("방패 던지기: 공격할 적이 없습니다.");
                g.Ui.Sound(SoundKind.Bad);
                return;
            }
            if (shots < x)
                g.Say($"방패 던지기: 공격 가능한 적이 {pool.Count}명뿐이라 {shots}명에게만 피해를 줍니다.");
            var chosen = new List<Card>();
            while (chosen.Count < shots)
            {
                var tp = new ChoicePrompt
                {
                    Title = $"방패 던지기 — 대상 ({chosen.Count + 1}/{shots})",
                    PreviewCode = "03006",
                    Mode = ChoiceMode.TargetEnemy,
                    CancelLabel = "그만 던진다"
                };
                foreach (Card en in pool.Where(e => !chosen.Contains(e)))
                {
                    bool isVillain = en == g.Villain || g.IsCrewVillain(en);
                    string label = isVillain
                        ? $"{en.Name} ({en.MaxHp - en.Damage}/{en.MaxHp})" + (g.IsWreckingCrew && en == g.ActiveCrewVillain ? " ★활성" : "")
                        : $"{en.Name} ({en.MaxHp - en.Damage}/{en.MaxHp}, 공격 {en.Def.Atk})";
                    tp.Add(label, en, isVillain ? "빌런" : "하수인", true);
                }
                int ti = g.Choose(tp);
                g.AbortPlayIfCanceled(ti);
                if (ti < 0 || ti >= tp.Options.Count) break;
                chosen.Add((Card)tp.Options[ti].Tag);
            }
            if (chosen.Count == 0) { g.Say("방패 던지기: 대상을 고르지 않아 피해를 주지 못했습니다."); return; }
            g.Say($"방패 던지기: 방패를 손으로 되돌립니다. 서로 다른 적 {chosen.Count}명에게 동시에 각각 피해 4점!");
            g.Ui.Animate(AnimKind.Banner, null, "방패 던지기!");
            g.Ui.Pause(220);
            foreach (Card target in chosen) g.Ui.Animate(AnimKind.HeroStrike, target.Uid, "4");
            g.Ui.Pause(240);
            // v3.12.1 — 재정: 서로 다른 적에게 주는 피해는 "동시" 피해로 처리한다.
            //   (피해 전 적 수·상태로 판정해야 하는 효과가 있으면 그 기준을 먼저 고정한다 — 울트론 III 등)
            g.BeginEnemyDamageBatch();
            foreach (Card target in chosen)
            {
                if (g.GameEnded) break;
                g.StrikeAndRetaliate(g.Identity, target, 4, "방패 던지기", true);
            }
            g.EndEnemyDamageBatch();
        }
    }

    /// <summary>어벤져스 집결!(03015) — [[어벤져]] 캐릭터를 모두 준비시키고 이번 페이즈 공격·저지 +1.</summary>
    [CardHandler("03015", Trigger = CardTrigger.Event)]
    public sealed class AvengersAssembleHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            Game g = rt.Game;
            if (g.AvengersAssembleUsed)
            {
                // v1.8.7 — 사전 차단(PlayBlockReason)을 빠져나온 경우에도 카드를 버리지 않고 되돌린다.
                g.Say("어벤져스 집결!은 라운드당 1장만 사용할 수 있습니다.");
                throw new Game.PlayCanceledException();
            }
            g.AvengersAssembleUsed = true;
            int ready = 0;
            // v3.15.19 — 준비는 "each [[Avenger]] character you control"이라 자기 캐릭터만이지만,
            //  능력치 보정은 "each [[Avenger]] character in play"라 다른 플레이어의
            //  [[어벤져]] 히어로·동료에게도 적용된다. (전에는 자기 캐릭터에게만 올랐다.)
            foreach (Card a in g.Play.Where(c => c.Def.Kind == CardType.Ally && g.HasTrait(c, "Avenger")).ToList())
            {
                if (a.Exhausted) { rt.TryReady(a, "준비"); ready++; }
            }
            if (g.HasTrait(g.Identity, "Avenger") && g.Identity.Exhausted) { rt.TryReady(g.Identity, "준비"); ready++; }
            foreach (PlayerState pl in g.PlayersInPlayerOrder())
            {
                if (pl.Defeated) continue;
                if (pl.Identity != null && g.HasTrait(pl.Identity, "Avenger"))
                    g.W5FAddPhaseTemp(pl.Identity, 1, 1);   // 구간5B — "이번 페이즈"라 단계 끝에 만료
                foreach (Card a in pl.Play.Where(c => c.Def.Kind == CardType.Ally && g.HasTrait(c, "Avenger")).ToList())
                    g.W5FAddPhaseTemp(a, 1, 1);
            }
            g.Say($"어벤져스 집결!: [[어벤져]] 캐릭터 {ready}명 준비, 이번 페이즈 공격·저지 +1");
            g.Ui.Animate(AnimKind.Banner, null, "어벤져스 집결!");
            g.Ui.Sound(SoundKind.Phase);
        }
    }

    /// <summary>집단의 힘(03017) — 준비된 동료를 원하는 만큼 소진하고 그 수만큼 카드를 뽑는다.</summary>
    [CardHandler("03017", Trigger = CardTrigger.Event)]
    public sealed class StrengthInNumbersHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            Game g = rt.Game;
            var allies = g.Play.Where(c => c.Def.Kind == CardType.Ally && !c.Exhausted).ToList();
            if (allies.Count == 0)
            {
                // v1.8.9 — 소진할 동료가 없으면 플레이 자체를 취소한다(카드·비용 복구).
                g.Say("집단의 힘: 소진할 동료가 없어 플레이를 취소합니다.");
                g.AbortPlayIfCanceled(-1);
                return;
            }
            int n = 0;
            while (allies.Count > 0)
            {
                var p = new ChoicePrompt
                {
                    Title = "집단의 힘",
                    Message = $"소진할 동료를 고르세요. (지금까지 {n}명 — 카드 {n}장 드로우)",
                    PreviewCode = "03017",
                    CancelLabel = "그만 소진한다"
                };
                foreach (Card a in allies) p.Add(a.Name, a);
                int i = g.Choose(p);
                if (i < 0)
                {
                    // v1.8.9 — 아무 동료도 소진하지 않고 그만두면 플레이를 취소한다(0장 드로우로 카드를 버리지 않는다).
                    if (n == 0) g.AbortPlayIfCanceled(i);
                    break;
                }
                Card ally = (Card)p.Options[i].Tag;
                ally.Exhausted = true;
                allies.Remove(ally);
                n++;
                g.Say($"집단의 힘: {ally.Name} 소진");
            }
            if (n > 0) g.DrawToHand(n);
            else g.Say("집단의 힘: 동료를 소진하지 않아 아무것도 뽑지 않습니다.");
        }
    }

    /// <summary>메이크 더 콜(03016) — 버린 더미의 동료를 인쇄 비용을 지불하고 플레이한다.</summary>
    [CardHandler("03016", Trigger = CardTrigger.Event)]
    public sealed class MakeTheCallHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            rt.Game.ResolveMakeTheCall(card.Def.Code);
        }
    }

    /// <summary>퀸젯(03019) — 시간 카운터 이하 비용의 [[어벤져]] 동료를 손에서 플레이하고 퀸젯을 버린다.</summary>
    [CardHandler("03019", Trigger = CardTrigger.Activate)]
    public sealed class QuinjetHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card)
        {
            Game g = rt.Game;
            Card c = card;
            // v3.15.19 — 행동 능력에 소진 비용이 없어(대신 퀸젯을 버린다) 소진 상태에서도 쓸 수 있다.
            //  고유 동료는 같은 고유 카드가 이미 플레이 영역에 있으면 놓을 수 없다.
            var allies = g.Hand.Where(h => h.Def.Kind == CardType.Ally && g.HasTrait(h, "Avenger")
                                             && h.Def.Cost >= 0 && h.Def.Cost <= c.Counters
                                             && !g.DuplicateUniqueInPlay(h)).ToList();
            if (allies.Count == 0)
            {
                g.Say($"퀸젯: 시간 카운터 {c.Counters}개 이하의 [[어벤져]] 동료가 손에 없습니다.");
                g.Ui.Sound(SoundKind.Deny);
                return;
            }
            Card pick = g.PickCharacter("퀸젯 — 플레이할 동료", allies);
            if (pick == null) return;
            g.Hand.Remove(pick);
            pick.Zone = Zone.Play;
            g.Play.Add(pick);
            g.InitEntryCounters(pick);
            g.Say($"퀸젯: {Josa.Eul(pick.Name)} 플레이에 놓습니다. 퀸젯을 버립니다.");
            // v3.15.17 — 동료 한도(RRG p.7): "This occurs before abilities that resolve upon
            //   entering play." 진입 능력을 해결하기 전에 한도 초과 동료를 먼저 버린다.
            //   PlayCardCore 동료 분기(v3.15.15)와 같은 순서. 새로 낸 동료가 버려지면
            //   그 동료의 진입 능력은 해결하지 않는다.
            g.EnforceAllyLimitAfterPlay(pick);
            if (g.Play.Contains(pick)) g.OnAllyEnter(pick);
            g.DiscardFromPlay(c, "퀸젯");
        }
    }

    /// <summary>
    /// 자원 업그레이드(03034 향상된 인식 · 05024 향상된 반사신경 · 03010 슈퍼 솔저 세럼 · 05009 생체 운동 폴리머 슈트)
    /// — 클릭으로는 효과가 없고, 비용을 지불할 때 자원으로 쓴다는 안내만 한다.
    /// </summary>
    [CardHandler("03034", Trigger = CardTrigger.Activate)]
    [CardHandler("05024", Trigger = CardTrigger.Activate)]
    [CardHandler("03010", Trigger = CardTrigger.Activate)]
    public sealed class ResourceUpgradeHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card)
        {
            Game g = rt.Game;
            if (Wave1PlayerHandlers.BlockIfExhausted(rt, card)) return;
            g.Ui.Sound(SoundKind.Deny);
        }
    }

    /// <summary>생체 운동 폴리머 슈트(05009) — 이벤트 비용을 지불할 때만 자원으로 쓴다(안내).</summary>
    [CardHandler("05009", Trigger = CardTrigger.Activate)]
    public sealed class PolymerSuitHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card)
        {
            Game g = rt.Game;
            if (Wave1PlayerHandlers.BlockIfExhausted(rt, card)) return;
            g.Ui.Sound(SoundKind.Deny);
        }
    }

    /// <summary>아미르 칸(05006) — 일상 형태, 버린 더미의 카드 1장을 덱 맨 아래로 보내고 1장 드로우.</summary>
    [CardHandler("05006", Trigger = CardTrigger.Activate)]
    public sealed class AmirKhanHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card)
        {
            Game g = rt.Game;
            Card c = card;
            if (Wave1PlayerHandlers.BlockIfExhausted(rt, c)) return;
            if (g.Form != Form.AlterEgo) { g.Say("아미르 칸은 일상 형태에서만 사용할 수 있습니다."); g.Ui.Sound(SoundKind.Deny); return; }
            if (g.Discard.Count == 0) { g.Say("버린 카드 더미가 비어 있습니다."); g.Ui.Sound(SoundKind.Deny); return; }
            Card pick = g.PickCharacter("아미르 칸 — 덱 맨 아래로 보낼 카드", g.Discard.ToList());
            if (pick == null) return;
            c.Exhausted = true;
            g.Discard.Remove(pick);
            g.ResetCard(pick);
            pick.Zone = Zone.Deck;
            g.Deck.Add(pick);
            g.Say($"아미르 칸: {Josa.Eul(pick.Name)} 덱 맨 아래로 보내고 카드 1장 드로우");
            g.DrawToHand(1);
        }
    }

    /// <summary>브루노 카렐리(05007) — 일상은 손패를 뒷면으로 붙이고, 히어로는 붙은 카드 3장을 손으로.</summary>
    [CardHandler("05007", Trigger = CardTrigger.Activate)]
    public sealed class BrunoCarrelliHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card)
        {
            Game g = rt.Game;
            Card c = card;
            if (Wave1PlayerHandlers.BlockIfExhausted(rt, c)) return;
            // v3.15.19 — 붙이기는 '<b>Alter-Ego Action</b>'이지만 회수는 '<b>Action</b>'이라
            //  일상 형태에서도 회수할 수 있다. (전에는 일상=붙이기, 히어로=회수로 고정돼 있었다.)
            bool retrieve = g.Form != Form.AlterEgo;
            if (!retrieve && c.Attachments.Count > 0)
            {
                var mode = new ChoicePrompt
                {
                    Title = "브루노 카렐리",
                    Message = "어느 능력을 사용할까요?",
                    PreviewCode = "05007",
                    CancelLabel = "취소"
                };
                mode.Add("손패 1장을 뒷면으로 붙인다 (일상 행동)");
                mode.Add($"붙은 카드 최대 3장을 손에 넣는다 (행동, 지금 {c.Attachments.Count}장)");
                int mi = g.Choose(mode);
                if (mi < 0) return;
                retrieve = mi == 1;
            }
            if (!retrieve)
            {
                if (g.Hand.Count == 0) { g.Say("붙일 손패가 없습니다."); g.Ui.Sound(SoundKind.Deny); return; }
                var p = new ChoicePrompt
                {
                    Title = "브루노 카렐리",
                    Message = "뒷면으로 붙일 카드를 고르세요.",
                    PreviewCode = "05007",
                    Mode = ChoiceMode.TargetHand,
                    CancelLabel = "취소"
                };
                foreach (Card h in g.Hand) p.Add(h.Name, h);
                int i = g.Choose(p);
                if (i < 0) return;
                Card pick = (Card)p.Options[i].Tag;
                g.Hand.Remove(pick);
                pick.Zone = Zone.SetAside;
                pick.Host = c;
                c.Attachments.Add(pick);
                c.Exhausted = true;
                g.Say($"브루노 카렐리: {Josa.Eul(pick.Name)} 뒷면으로 붙입니다.");
                return;
            }
            if (c.Attachments.Count == 0) { g.Say("브루노 카렐리에 붙은 카드가 없습니다."); g.Ui.Sound(SoundKind.Deny); return; }
            // v3.15.20 — "add up to 3 cards attached here to your hand": 어느 카드를 몇 장
            //  가져올지는 플레이어가 고른다. (전에는 붙은 순서대로 앞 3장을 자동으로 가져왔다.)
            var taken = new List<Card>();
            while (taken.Count < 3 && c.Attachments.Count > taken.Count)
            {
                var rp = new ChoicePrompt
                {
                    Title = "브루노 카렐리",
                    Message = $"손에 넣을 카드를 고르세요. (지금까지 {taken.Count}장, 최대 3장)",
                    PreviewCode = "05007",
                    CancelLabel = taken.Count == 0 ? "취소" : "그만 가져온다"
                };
                foreach (Card a in c.Attachments.Where(a => !taken.Contains(a))) rp.Add(a.Name, a);
                int ri = g.Choose(rp);
                if (ri < 0) break;
                taken.Add((Card)rp.Options[ri].Tag);
            }
            if (taken.Count == 0) return;
            c.Exhausted = true;
            int n = 0;
            foreach (Card a in taken)
            {
                c.Attachments.Remove(a);
                a.Host = null;
                g.ResetCard(a);
                a.Zone = Zone.Hand;
                g.EnterHand(g.Active, a);
                n++;
            }
            g.Say($"브루노 카렐리: 붙어 있던 카드 {n}장을 손에 넣습니다.");
        }
    }

    /// <summary>꽁꽁 묶인(02048) — [mental][physical] 자원 2개를 소비해 이 카드를 버린다.</summary>
    [CardHandler("02048", Trigger = CardTrigger.Activate)]
    [CardHandler("02048", Trigger = CardTrigger.Attach)]
    public sealed class TiedUpHandler : IActivateHandler, IAttachHandler
    {
        public void Activate(CardRuntime rt, Card card)
        {
            Game g = rt.Game;
            Card c = card;
            if (Wave1PlayerHandlers.BlockIfExhausted(rt, c)) return;
            if (g.IsTextBlanked(c)) return;   // 구간4 재검수 — 본문 무효면 행동도 없음
            var req = new PaymentRequest
            {
                Title = "꽁꽁 묶인",
                Message = "[mental] [physical] 자원을 소비해 이 카드를 버립니다.",
                Card = c.Def,
                Cost = 2,
                RequireMix = "mp",
                CancelLabel = "취소"
            };
            req.Options.AddRange(g.BuildPaymentOptions(null));
            PaymentResult pay = g.Pay(req);
            if (pay == null || pay.Cancelled || !Game.PaymentMeets(req, pay)) return;
            g.ApplyPayment(pay, 2);
            g.DiscardFromPlay(c, "꽁꽁 묶인");
            g.Say("꽁꽁 묶인: 자원을 소비해 벗어납니다.");
        }

        public bool Attach(CardRuntime rt, Card card)
        {
            Game g = rt.Game;
            Card c = card;
            c.Zone = Zone.Play;
            c.Host = g.Identity;
            g.Play.Add(c);
            g.SyncTiedUpLocks();   // 구간4 — 카드 효과 준비까지 차단
            g.Say($"{Josa.Eul(c.Name)} 당신의 아이덴티티에 장착합니다.");
            g.Ui.Animate(AnimKind.Attach, g.Identity.Uid, c.Def.Code);
            return true;
        }
    }

    /// <summary>언론 보도(02049) — 일상 형태에서 [mental] 자원 1개를 소비해 이 카드를 버린다.</summary>
    [CardHandler("02049", Trigger = CardTrigger.Activate)]
    [CardHandler("02049", Trigger = CardTrigger.Attach)]
    public sealed class PressCoverageHandler : IActivateHandler, IAttachHandler
    {
        public void Activate(CardRuntime rt, Card card)
        {
            Game g = rt.Game;
            Card c = card;
            if (Wave1PlayerHandlers.BlockIfExhausted(rt, c)) return;
            if (g.Form != Form.AlterEgo) { g.Say("언론 보도는 일상 형태에서만 벗어날 수 있습니다."); g.Ui.Sound(SoundKind.Deny); return; }
            var mental = g.BuildPaymentOptions(null).Where(o => o.Type == "mental" || o.Type == "wild").ToList();
            if (mental.Count == 0) { g.Say("정신 자원이 없습니다."); g.Ui.Sound(SoundKind.Deny); return; }
            var req = new PaymentRequest
            {
                Title = "언론 보도",
                Message = "[mental] 자원 1개를 소비해 이 카드를 버립니다.",
                Card = c.Def,
                Cost = 1,
                RequireMix = "m",
                CancelLabel = "취소"
            };
            req.Options.AddRange(mental);
            PaymentResult pay = g.Pay(req);
            if (pay == null || pay.Cancelled || !Game.PaymentMeets(req, pay)) return;
            g.ApplyPayment(pay, 1);
            g.DiscardFromPlay(c, "언론 보도");
        }

        public bool Attach(CardRuntime rt, Card card)
        {
            Game g = rt.Game;
            Card c = card;
            c.Zone = Zone.Play;
            g.Play.Add(c);
            g.Say($"{Josa.Eul(c.Name)} 당신의 아이덴티티에 장착합니다.");
            g.Ui.Animate(AnimKind.Attach, g.Identity.Uid, c.Def.Code);
        
            return true;
        }
    }

    /// <summary>팔콘(03011·23014) — 등장 시 조우 덱 맨 위 3장을 보고 배반 카드 수만큼 위협을 제거.
    /// 정리2 묶음1 A5 공용 처리: Response라 거절할 수 있고, 덱 확인은 있는 만큼만
    /// (1단계 근사16에서 23014도 통일됨), 저지 라벨이 없어 순찰을 우회하는 직접
    /// 제거이며(위기 아이콘은 플레이어 카드 제거라 그대로 막는다), 배반 장수만큼
    /// 음모 하나에서 합산해 한 번에 제거한다(전에는 1씩 나눠 골랐다).</summary>
    [CardHandler("03011", Trigger = CardTrigger.AllyEnter)]
    public sealed class FalconHandler : IAllyEnterHandler
    {
        public void OnEnterPlay(CardRuntime rt, Card ally)
        {
            // v3.15.17 — 공개 과정 반응 연기(G, RRG v1.8 p.38): 이 반응이 공개 과정 중에
            //   격발되면 공개 1~4단계가 끝날 때까지 대기한다. 공개 밖이면 바로 해결한다.
            Game g = rt.Game;
            if (g.TryDeferRevealResponse("팔콘", "동료가 들어온 뒤", () => { ResolveEnter(rt, ally); return true; })) return;
            ResolveEnter(rt, ally);
        }

        internal static void ResolveEnter(CardRuntime rt, Card ally)
        {
            Game g = rt.Game;
            if (g.IsTextBlanked(ally)) return;
            // 2026-12-24 구간5 — 선택 반응(Response)이라 먼저 사용 여부를 묻는다
            // (에이전트 13·모킹버드·스쿼럴 걸과 통일). 수락한 뒤 음모 선택을 취소해도
            // 동료 플레이 전체가 롤백되지 않게 SuppressPlayCancelDepth로 감싼다.
            var offer = new ChoicePrompt
            {
                Title = ally.Def.Ko,
                Message = Josa.Iga(ally.Def.Ko) + " 플레이 영역에 들어왔습니다. 반응으로 조우 덱 맨 위 3장을 보고 배반 카드 수만큼 위협을 제거할까요?",
                PreviewCode = ally.Def.Code
            };
            offer.Add("반응 사용");
            offer.Add("넘어간다");
            if (g.Choose(offer) != 0) return;
            g.SuppressPlayCancelDepth++;
            try { ResolveEnterAccepted(g); }
            finally { g.SuppressPlayCancelDepth--; }
        }

        private static void ResolveEnterAccepted(Game g)
        {
            var peek = new List<Card>();
            // 덱이 3장보다 적으면 있는 만큼만 본다(재섞어 채우지 않는다).
            for (int i = 0; i < 3 && i < g.EncounterDeck.Count; i++) peek.Add(g.EncounterDeck[i]);
            int treach = peek.Count(c => c.Def.Kind == CardType.Treachery);
            g.Say("팔콘: 조우 덱 맨 위 3장 — " + string.Join(", ", peek.Select(p => p.Name)));
            // 본 카드를 창으로 보여 주고 클릭하면 넘어간다(부가 설명 없이 카드만).
            if (peek.Count > 0) g.Ui.RevealTaken(peek, treach > 0
                ? $"팔콘 — 조우 덱 맨 위 {peek.Count}장 중 배반 {treach}장 → 음모 하나에서 위협 {treach} 제거"
                : $"팔콘 — 조우 덱 맨 위 {peek.Count}장 중 배반 0장 → 위협 제거 없음");
            if (treach == 0)
            {
                g.Say("팔콘: 배반 카드가 없어 위협을 제거하지 못합니다.");
                return;
            }
            // 저지 라벨이 없는 직접 제거라 순찰 후보 필터를 적용하지 않는다.
            Card sch = g.PickSchemeForThreatRemoval(treach, false);
            if (sch == null) return;
            g.Say($"팔콘: 배반 {treach}장 → '{sch.Name}'에서 위협 {Josa.Eul(treach)} 제거합니다.");
            g.RemoveThreat(sch, treach, "팔콘", ThreatRemovalSource.Direct);
        }
    }

    /// <summary>호크아이(재판, 03012) — 화살 카운터 4개로 등장.</summary>
    [CardHandler("03012", Trigger = CardTrigger.AllyEnter)]
    public sealed class HawkeyeAltHandler : IAllyEnterHandler
    {
        public void OnEnterPlay(CardRuntime rt, Card ally)
        {
            Game g = rt.Game;
            if (ally.Counters <= 0) ally.Counters = 4;
            g.Say($"호크아이: 화살 카운터 {ally.Counters}개로 등장");
        }
    }
}
