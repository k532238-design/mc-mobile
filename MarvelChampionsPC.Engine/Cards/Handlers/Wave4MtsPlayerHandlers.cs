using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine.Cards;

namespace MarvelChampionsPC.Engine.Cards.Handlers
{
    // ══════════════════════════════════════════════════════════════════════
    // v3.0 (Wave 4 2/3) — 매드 타이탄의 그림자 플레이어 카드
    //   스펙트럼 · 아담 워록 · 공용/성향 신규 카드(21005~21065).
    //   카드 밖 규칙(에너지 형태·전투 마법사·스톤 덱)은 Mts.cs 가 맡는다.
    // ══════════════════════════════════════════════════════════════════════

    /// <summary>블루 마블(21005) — 등장 뒤 에너지 형태를 바꾼다.</summary>
    [CardHandler("21005", Trigger = CardTrigger.AllyEnter)]
    public sealed class BlueMarvelHandler : IAllyEnterHandler
    {
        public void OnEnterPlay(CardRuntime rt, Card ally)
        {
            // 히어로 반응 — 스펙트럼이 히어로 형태일 때만(일상에서 동료를 내도 발동하지 않는다).
            if (rt.Active == null || !rt.Active.IsSpectrum || rt.Form != Form.Hero) return;
            if (rt.Game.IsTextBlanked(ally)) return;
            rt.Game.MtsOfferChangeForm("블루 마블", "에너지 형태를 바꿉니다.");
        }
    }

    /// <summary>에너지 복제(21006) — 앞면 에너지 형태의 인쇄 자원을 생성한다.</summary>
    [CardHandler("21006", Trigger = CardTrigger.Resource)]
    public sealed class EnergyDuplicationHandler : IResourceHandler
    {
        public bool AddResourceOption(CardRuntime rt, Card card, Card playing, List<ResourceOption> opts)
        {
            // 히어로 자원 — 히어로 형태에서만, 본문이 무효면 생성하지 않는다.
            if (card.Exhausted || rt.Form != Form.Hero || rt.Game.IsTextBlanked(card)) return false;
            Card form = rt.Active.SpectrumFaceUpForm;
            if (form == null) return false;
            string type = Game.MtsFormResource(form.Def.Code);
            opts.Add(new ResourceOption
            {
                Id = "energyd:" + card.Uid,
                Label = card.Name + " (" + Game.MtsFormName(form.Def.Code) + " 자원)",
                Type = type,
                Value = 1,
                Card = card,
                Source = "upgrade"
            });
            return true;
        }
    }

    /// <summary>감마 폭발(21007) — 감마로 변신 + 피해 7(이미 감마면 압살).</summary>
    [CardHandler("21007", Trigger = CardTrigger.Event)]
    public sealed class GammaBlastHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            Game g = rt.Game;
            // 이미 감마면 압살(제어 상실로 못 바꾸는 것과 무관). 형태 반응은 피해와 동시 해결 뒤에 온다.
            bool already = rt.Active.SpectrumForm == "21002";
            bool changed = g.MtsChangeForm("21002", "감마 폭발", true);
            Card t = rt.PickEnemy("감마 폭발 — 피해 7", true, true, false);
            if (t == null) { rt.Game.AbortPlayIfCanceled(-1); return; }   // 구간19 재검수 — 대상 취소는 형태 변경 포함 플레이 롤백
            if (t != null)
            {
                rt.Animate(AnimKind.HeroStrike, t.Uid, "7");
                rt.Pause(260);
                rt.StrikeAndRetaliate(rt.Identity, t, 7, "감마 폭발", true, already);
            }
            if (changed) g.MtsResolveFormChangeResponses("21002");
        }
    }

    /// <summary>포톤 스피드(21008) — 포톤으로 변신 + 위협 4(이미 포톤이면 위기 무시).</summary>
    [CardHandler("21008", Trigger = CardTrigger.Event)]
    public sealed class PhotonSpeedHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            Game g = rt.Game;
            bool already = rt.Active.SpectrumForm == "21003";
            bool changed = g.MtsChangeForm("21003", "포톤 스피드", true);
            // 이미 포톤이면 위기 아이콘을 무시하므로 음모 선택 창에서도 메인 음모를 고를 수 있어야 한다.
            bool prevIgnore = g.MtsIgnoreCrisis;
            if (already) g.MtsIgnoreCrisis = true;
            try
            {
                Card s = rt.PickSchemeForThreatRemoval(4, true);   // 구간19 E4 — (thwart) 순찰 필터
                if (s == null) { rt.Game.AbortPlayIfCanceled(-1); return; }   // 구간19 재검수 — 음모 취소는 형태 변경 포함 플레이 롤백
                if (s != null)
                {
                    if (already && s == rt.MainScheme && rt.CrisisInPlay)
                        rt.Say("포톤 스피드: 이미 포톤 형태 → 이번 저지는 위기 아이콘을 무시합니다.");
                    rt.RemoveThreat(s, 4, "포톤 스피드", true);
                }
            }
            finally { g.MtsIgnoreCrisis = prevIgnore; }
            if (changed) g.MtsResolveFormChangeResponses("21003");
        }
    }

    /// <summary>광속(21010) — 에너지 형태를 바꾸고 카드 1장.</summary>
    [CardHandler("21010", Trigger = CardTrigger.Event)]
    public sealed class SpeedOfLightHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            // 형태 변경과 드로우는 동시 해결 — 형태 반응은 드로우 뒤에 온다.
            // 구간19 P2 — "Change energy forms and draw 1": 가능하면 형태 변경은 강제다.
            string changed = rt.Game.MtsOfferChangeForm("광속", "에너지 형태를 바꿉니다.", true, true);
            rt.Draw(1);
            if (changed != null) rt.Game.MtsResolveFormChangeResponses(changed);
        }
    }

    /// <summary>캡틴 아메리카(21011) · 트롤 팁(21032) · 찰리-27(21059) — 인쇄된 강인함/보복.</summary>
    [CardHandler("21011", Trigger = CardTrigger.AllyEnter)]
    [CardHandler("21032", Trigger = CardTrigger.AllyEnter)]
    [CardHandler("21059", Trigger = CardTrigger.AllyEnter)]
    public sealed class ToughnessAllyHandler : IAllyEnterHandler
    {
        public void OnEnterPlay(CardRuntime rt, Card ally)
        {
            if (ally.Def.Code == "21011" || ally.Def.Code == "21032" || ally.Def.Code == "21059")
            {
                ally.Status |= Status.Tough;
                rt.Say(ally.Name + ": 강인함 상태 카드 1장을 가진 채로 들어옵니다.");
            }
        }
    }

    /// <summary>파워 맨(21012) — 기 카운터를 원하는 수만큼 제거 → 개당 공격 +2.</summary>
    [CardHandler("21012", Trigger = CardTrigger.Activate)]
    public sealed class PowerManHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card)
        {
            if (rt.Game.IsTextBlanked(card)) { rt.Say("파워 맨: 본문이 무효라 사용할 수 없습니다."); return; }
            if (card.Counters <= 0) { rt.Say("파워 맨: 기 카운터가 없습니다."); return; }
            var p = new ChoicePrompt { Title = "파워 맨", PreviewCode = "21012", CancelLabel = "취소" };
            for (int n = 1; n <= card.Counters; n++) p.Add($"기 카운터 {n}개 제거 (공격 +{2 * n})", n);
            int i = rt.Choose(p);
            if (i < 0 || i >= p.Options.Count) return;
            int use = (int)p.Options[i].Tag;
            card.Counters -= use;
            rt.Game.W5FAddPhaseTemp(card, 2 * use, 0);   // 구간19 E8 — "until the end of the phase": 플레이어 페이즈 끝(W5FClearPhaseTemp)에 만료, 빌런 단계로 넘어가지 않는다
            rt.Say($"파워 맨: 기 카운터 {use}개 제거 → 이번 페이즈 공격 +{2 * use} (남은 카운터 {card.Counters})");
            rt.Refresh();
        }
    }

    /// <summary>화이트 타이거(21013) — 빌런 단계 숫자만큼(최대 3) 드로우.</summary>
    [CardHandler("21013", Trigger = CardTrigger.AllyEnter)]
    public sealed class WhiteTigerHandler : IAllyEnterHandler
    {
        public void OnEnterPlay(CardRuntime rt, Card ally)
        {
            // "After you play White Tiger from your hand" — 놓기(put into play)로는 발동하지 않는다.
            if (!rt.Game.AllyEnteringFromHand || rt.Game.IsTextBlanked(ally)) return;
            // 구간19 E2 — 단계 목록 인덱스가 아니라 카드에 인쇄된 단계 숫자
            // (전문가 II 시작·stage 빈 세트·A1/B1 다중 빌런 모두 인쇄 기준).
            int x = rt.Game.VillainStageNumber();
            x = Math.Min(3, Math.Max(1, x));
            if (!rt.Game.MtsOfferOptional("화이트 타이거", "21013", $"손에서 플레이했습니다. 카드 {x}장을 뽑을까요?")) return;
            rt.Say($"화이트 타이거: 카드 {x}장을 뽑습니다.");
            rt.Draw(x);
        }
    }

    /// <summary>칼루(21014) — 덱 맨 위 5장에서 이벤트 1장을 골라 손에, 나머지는 덱에 섞어 넣는다.</summary>
    [CardHandler("21014", Trigger = CardTrigger.AllyEnter)]
    public sealed class KaluuHandler : IAllyEnterHandler
    {
        public void OnEnterPlay(CardRuntime rt, Card ally)
        {
            if (rt.Game.IsTextBlanked(ally)) return;
            if (!rt.Game.MtsOfferOptional("칼루", "21014", "칼루가 들어왔습니다. 덱 맨 위 5장에서 이벤트를 찾을까요?")) return;
            // v3.13.10 — 탐색은 플레이어가 직접: 5장을 보여 주고 이벤트만 고르게 한다.
            //  (원작: 찾지 않은 카드는 버리지 않고 덱에 섞어 넣는다 — SearchTopFor 가 처리)
            Card ev = rt.Game.SearchTopFor(ally, 5, d => d != null && d.Kind == CardType.Event);
            if (ev != null)
            {
                rt.Deck.Remove(ev);
                ev.Zone = Zone.Hand;
                rt.EnterHand(ev);
                rt.Say($"칼루: 덱 맨 위 5장에서 {Josa.QEul(ev.Name)} 손에 넣습니다.");
            }
            else rt.Say("칼루: 이벤트 카드를 손에 넣지 않았습니다.");
            rt.Refresh();
        }
    }

    /// <summary>마이티 어벤져스(21015) — 수동 효과(Mts.cs 의 동료 보정).</summary>

    /// <summary>집단 공격(21016) — 특성을 공유하는 동료 3명 소진 → 공격력 합만큼 피해.</summary>
    [CardHandler("21016", Trigger = CardTrigger.Event)]
    public sealed class MassAttackHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            var candidates = rt.Play.Where(c => c.Def.Kind == CardType.Ally && !c.Exhausted).ToList();
            var chosen = new List<Card>();
            int sum = 0;
            for (int n = 0; n < 3; n++)
            {
                var pool = candidates.Where(c => !chosen.Contains(c)).ToList();
                if (pool.Count == 0) break;
                var p = new ChoicePrompt { Title = $"집단 공격 ({n + 1}/3) — 소진할 동료", PreviewCode = "21016", CancelLabel = "취소" };
                foreach (Card a in pool)
                {
                    bool shares = rt.Game.MtsSharesTraitWithHero(a);
                    p.Add(a.Name + " (공격 " + rt.Game.AllyAtk(a) + ")" + (shares ? "" : " — 특성 불일치"), a, null, shares);
                }
                int i = rt.Choose(p);
                if (i < 0 || i >= p.Options.Count) break;
                Card pick = (Card)p.Options[i].Tag;
                if (pick == null || !p.Options[i].Enabled) break;
                chosen.Add(pick);
                sum += rt.Game.AllyAtk(pick);
            }
            // 구간19 P1 — 동료 선택 취소는 비용(카드·자원)까지 되돌리는 플레이 롤백이다.
            if (chosen.Count < 3) { rt.Game.AbortPlayIfCanceled(-1); rt.Say("집단 공격: 동료 3명을 소진하지 못해 효과가 사라집니다."); return; }
            foreach (Card a in chosen) a.Exhausted = true;
            int atk = sum + rt.HeroAtk;
            Card t = rt.PickEnemy($"집단 공격 — 피해 {atk}", true, true, false);
            if (t == null) { rt.Game.AbortPlayIfCanceled(-1); return; }   // 구간19 P1 — 대상 취소도 롤백(소진 포함)
            rt.Animate(AnimKind.HeroStrike, t.Uid, atk.ToString());
            rt.Pause(300);
            rt.StrikeAndRetaliate(rt.Identity, t, atk, "집단 공격", true);
        }
    }

    /// <summary>단결(21018) — 조종하는 동료 1명당 만능 1(최대 3).</summary>
    [CardHandler("21018", Trigger = CardTrigger.Resource)]
    public sealed class BandTogetherHandler : IResourceHandler
    {
        public bool AddResourceOption(CardRuntime rt, Card card, Card playing, List<ResourceOption> opts)
        {
            int allies = rt.Play.Count(c => c.Def.Kind == CardType.Ally);
            if (allies <= 0) return false;
            opts.Add(new ResourceOption
            {
                Id = "band:" + card.Uid,
                Label = "단결 (" + CardText.IconsKo("wild", Math.Min(3, allies)) + ")",
                Type = "wild",
                Value = Math.Min(3, allies),
                Card = card,
                Source = "hand"
            });
            return true;
        }
    }

    /// <summary>어벤져스 타워(21020) — 소진 → 다음 [[어벤져]] 동료 비용 -1.</summary>
    [CardHandler("21020", Trigger = CardTrigger.Activate)]
    public sealed class AvengersTowerHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card)
        {
            if (rt.Game.IsTextBlanked(card)) { rt.Say("어벤져스 타워: 본문이 무효라 사용할 수 없습니다."); return; }
            if (card.Exhausted) { rt.Say("어벤져스 타워는 이미 소진되었습니다."); return; }
            card.Exhausted = true;
            rt.AvengerAllyDiscount += 1;
            rt.Say("어벤져스 타워: 이번 페이즈 다음 [[어벤져]] 동료 비용 -1");
            rt.Refresh();
        }
    }

    /// <summary>어벤져스 맨션(21021) — 소진 → 플레이어 한 명이 카드 1장.</summary>
    [CardHandler("21021", Trigger = CardTrigger.Activate)]
    public sealed class AvengersMansionHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card)
        {
            if (rt.Game.IsTextBlanked(card)) { rt.Say("어벤져스 맨션: 본문이 무효라 사용할 수 없습니다."); return; }
            if (card.Exhausted) { rt.Say("어벤져스 맨션은 이미 소진되었습니다."); return; }
            card.Exhausted = true;
            if (rt.PlayerCount > 1)
            {
                PlayerState t = rt.ChooseOnePlayer("어벤져스 맨션", "카드 1장을 뽑을 플레이어를 고르세요.");
                if (t == null) t = rt.Active;
                rt.Say($"어벤져스 맨션: {Josa.Iga(t.Label)} 카드 1장을 뽑습니다.");
                rt.DrawFor(t, 1);
            }
            else
            {
                rt.Say("어벤져스 맨션: 카드 1장을 뽑습니다.");
                rt.Draw(1);
            }
            rt.Refresh();
        }
    }

    /// <summary>마벨 보이(21041) — 공격할 때 [physical] 소비 → 관통과 원거리.</summary>
    [CardHandler("21041", Trigger = CardTrigger.AllyEnter)]
    public sealed class MarvelBoyHandler : IAllyEnterHandler
    {
        public void OnEnterPlay(CardRuntime rt, Card ally)
        {
            // 공격 난입은 AllyAttack 쪽에서 묻는다(Mts.cs 의 유틸 사용).
        }
    }

    /// <summary>인비트위너 · 리빙 트리뷰널 · 이터니티 · 정원사(21042·21048·21054·21060)
    /// — 조우 덱에 섞이는 [[코스믹 존재]] 이벤트. '공개될 때'는 MtsResolveEncounterEvent 가 처리한다.</summary>
    [CardHandler("21042", Trigger = CardTrigger.Event)]
    [CardHandler("21048", Trigger = CardTrigger.Event)]
    [CardHandler("21054", Trigger = CardTrigger.Event)]
    [CardHandler("21060", Trigger = CardTrigger.Event)]
    public sealed class CosmicEntityHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            // 이 카드는 손에서 내면 조우 덱에 섞여 들어간다.
            // 봇 검수(2026-12-15) — 이벤트 공용 흐름이 해결 전에 카드를 버린 더미에 넣으므로
            // (PlayerActions ExecuteCard), 손패만이 아니라 버린 더미에서도 빼야 복제되지 않는다.
            foreach (PlayerState p in rt.Game.Players)
            {
                p.Hand.Remove(card);
                p.Discard.Remove(card);
            }
            rt.Game.EncounterDiscard.Remove(card);
            card.Zone = Zone.EncounterDeck;
            if (!rt.Game.EncounterDeck.Contains(card)) rt.Game.EncounterDeck.Add(card);
            rt.Game.Shuffle(rt.Game.EncounterDeck);
            rt.Say($"{card.Name}: 조우 덱에 섞어 넣습니다. (보지 않고)");
            rt.Refresh();
        }
    }

    /// <summary>마법 공격(21043) — 덱 위 최대 5장을 버리고 버린 수만큼 피해.</summary>
    [CardHandler("21043", Trigger = CardTrigger.Event)]
    public sealed class MagicAttackHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            Card t = rt.PickEnemy("마법 공격 — 대상", true, true, false);
            if (t == null) { rt.Game.AbortPlayIfCanceled(-1); return; }   // 구간19 재검수 — 대상 취소는 플레이 롤백
            int n = MtsUtil.DiscardChoice(rt, 5, "마법 공격");
            if (n <= 0) return;
            rt.Animate(AnimKind.HeroStrike, t.Uid, n.ToString());
            rt.Pause(260);
            rt.StrikeAndRetaliate(rt.Identity, t, n, "마법 공격", true);
        }
    }

    /// <summary>어퍼컷(21044) — 피해 5(공격).</summary>
    [CardHandler("21044", Trigger = CardTrigger.Event)]
    public sealed class UppercutHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            Card t = rt.PickEnemy("어퍼컷 — 피해 5", true, true, false);
            if (t == null)
            {
                // 정리1B D2 — 대상이 아예 없으면 안내하고 효과만 사라진다(01054 앞군 기준,
                //   롤백 아님). 후보가 있는데 취소한 경우와 구분한다.
                if (rt.Game.PickEnemyCandidates(true, true, false, null).Count == 0)
                {
                    rt.Say("대상이 없어 효과가 사라집니다.");
                    return;
                }
                rt.Game.AbortPlayIfCanceled(-1); return;   // 구간19 재검수 — 대상 취소는 플레이 롤백
            }
            rt.Animate(AnimKind.HeroStrike, t.Uid, "5");
            rt.Pause(280);
            rt.StrikeAndRetaliate(rt.Identity, t, 5, "어퍼컷", true);
        }
    }

    /// <summary>퀘이사(21047) — 등장 뒤 플레이 영역의 음모 각각에서 위협 1.</summary>
    [CardHandler("21047", Trigger = CardTrigger.AllyEnter)]
    public sealed class QuasarHandler : IAllyEnterHandler
    {
        public void OnEnterPlay(CardRuntime rt, Card ally)
        {
            if (rt.Game.IsTextBlanked(ally)) return;
            if (!rt.Game.MtsOfferOptional("퀘이사", "21047", "퀘이사가 들어왔습니다. 플레이 영역의 음모 각각에서 위협 1을 제거할까요?")) return;
            rt.Say("퀘이사: 플레이 영역의 음모 각각에서 위협 1을 제거합니다.");
            rt.RemoveThreat(rt.MainScheme, 1, "퀘이사", false);
            foreach (Card s in rt.SideSchemes.ToList())
            {
                if (rt.GameEnded) break;
                if (s.Threat > 0) rt.RemoveThreat(s, 1, "퀘이사", false);
            }
            rt.Refresh();
        }
    }

    /// <summary>정의를 위해!(21049) — 위협 3(정신 자원 지불 시 4).</summary>
    [CardHandler("21049", Trigger = CardTrigger.Event)]
    public sealed class ForJusticeHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            bool mental = pay != null && pay.HasType("mental");
            int amount = mental ? 4 : 3;
            Card s = rt.PickSchemeForThreatRemoval(amount, true);   // 구간19 E4 — (thwart) 순찰 필터
            if (s == null) { rt.Game.AbortPlayIfCanceled(-1); return; }   // 구간19 재검수 — 음모 취소는 플레이 롤백
            rt.RemoveThreat(s, amount, "정의를 위해!", true);
            if (mental) rt.Say("정의를 위해!: 정신 자원으로 지불 → 위협 4");
        }
    }

    /// <summary>침묵의 영역(21050) — 덱 위 최대 4장을 버리고 버린 수만큼 위협.</summary>
    [CardHandler("21050", Trigger = CardTrigger.Event)]
    public sealed class ZoneOfSilenceHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            Card s = rt.PickSchemeForThreatRemoval(4, true);   // 구간19 E4 — (thwart) 순찰 필터
            if (s == null) { rt.Game.AbortPlayIfCanceled(-1); return; }   // 구간19 재검수 — 음모 취소는 플레이 롤백
            int n = MtsUtil.DiscardChoice(rt, 4, "침묵의 영역");
            if (n <= 0) return;
            rt.RemoveThreat(s, n, "침묵의 영역", true);
        }
    }

    /// <summary>메이저 빅토리(21053) — 격파될 때 가디언 하나를 준비시킨다.</summary>
    [CardHandler("21053", Trigger = CardTrigger.AllyEnter)]
    public sealed class MajorVictoryHandler : IAllyEnterHandler
    {
        public void OnEnterPlay(CardRuntime rt, Card ally) { /* 격파 난입은 DefeatAlly 훅에서 */ }
    }

    /// <summary>소환 주문(21055) — 덱 위에서 동료가 나올 때까지 버리고 그 동료를 낸다.</summary>
    [CardHandler("21055", Trigger = CardTrigger.Event)]
    public sealed class SummoningSpellHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            Card ally = null;
            // 덱이 바닥나면 버린 더미를 섞어 새 덱을 만들고(뒷면 조우 카드) 계속 버린다.
            // 덱+버린 더미에 동료가 아예 없으면 무한히 돌지 않고 덱을 다 버린 뒤 끝낸다.
            bool anyAlly = rt.Deck.Any(c => c.Def.Kind == CardType.Ally) ||
                           rt.Discard.Any(c => c.Def.Kind == CardType.Ally);
            for (int i = 0, limit = rt.Deck.Count + rt.Discard.Count; i < limit; i++)
            {
                if (rt.Deck.Count == 0)
                {
                    if (!anyAlly || !rt.Game.RefillPlayerDeckIfEmpty()) break;
                }
                Card c = rt.Deck[0];
                rt.Say($"소환 주문: {c.Name}");
                if (c.Def.Kind == CardType.Ally) { rt.Deck.RemoveAt(0); ally = c; break; }
                rt.Game.TopDiscardCandidate();   // 봇 검수(별건) — 공용 덱 위 버리기
            }
            if (ally == null) { rt.Say("소환 주문: 동료가 나오지 않았습니다."); return; }
            if (rt.Game.DuplicateUniqueInPlay(ally))
            {
                rt.Say($"소환 주문: {Josa.Eun(ally.Name)} 고유 카드라 이미 플레이 영역에 있어 버립니다.");
                rt.Game.ResetCard(ally);
                ally.Zone = Zone.Discard;
                rt.Discard.Add(ally);
                return;
            }
            rt.Game.ResetCard(ally);
            ally.Zone = Zone.Play;
            ally.MaxHp = ally.Def.Hp;
            ally.Owner = rt.Active;
            rt.Play.Add(ally);
            rt.Say($"소환 주문: {Josa.Eul(ally.Name)} 플레이 영역에 놓습니다.");
            // 동료 한도는 진입 능력 전에 적용한다(호출과 같은 순서).
            rt.Game.EnforceAllyLimitAfterPlay(ally);
            if (rt.Play.Contains(ally)) rt.Game.OnAllyEnter(ally);
            rt.Refresh();
        }
    }

    /// <summary>메이크 더 콜(21056) — 재판본. 01071과 같은 공용 경로를 쓴다
    /// (소유자는 버린 더미의 플레이어, 진입 카운터 초기화 포함 — 2026-12-17 통일).</summary>
    [CardHandler("21056", Trigger = CardTrigger.Event)]
    public sealed class MtsMakeTheCallHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            rt.Game.ResolveMakeTheCall(card.Def.Code);
        }
    }

    /// <summary>소울 월드(21033) — 영혼 카운터 → 아이덴티티 피해를 모두 치료.</summary>
    [CardHandler("21033", Trigger = CardTrigger.Activate)]
    public sealed class SoulWorldHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card)
        {
            if (rt.Game.IsTextBlanked(card)) { rt.Say("소울 월드: 본문이 무효라 사용할 수 없습니다."); return; }
            if (rt.Form != Form.AlterEgo) { rt.Say("소울 월드의 행동은 일상 형태에서만 사용할 수 있습니다."); return; }
            if (card.Exhausted) { rt.Say("소울 월드는 이미 소진되었습니다."); return; }
            if (card.Counters <= 0) { rt.Say("소울 월드: 영혼 카운터가 없습니다."); return; }
            card.Exhausted = true;
            card.Counters--;
            int heal = rt.Identity.Damage;
            if (heal > 0) rt.Heal(rt.Identity, heal);
            rt.Say("소울 월드: 아이덴티티 피해를 모두 치료합니다.");
            rt.Refresh();
        }
    }

    /// <summary>카르마 지팡이(21034) — 소진 → 만능 1.</summary>
    [CardHandler("21034", Trigger = CardTrigger.Resource)]
    public sealed class KarmicStaffHandler : IResourceHandler
    {
        public bool AddResourceOption(CardRuntime rt, Card card, Card playing, List<ResourceOption> opts)
        {
            if (card.Exhausted || rt.Game.IsTextBlanked(card)) return false;
            opts.Add(new ResourceOption
            {
                Id = "karmic:" + card.Uid,
                Label = "카르마 지팡이 (만능 1)",
                Type = "wild",
                Value = 1,
                Card = card,
                Source = "upgrade"
            });
            return true;
        }
    }

    /// <summary>코스믹 수호(21036) — 배반 공개 취소(Mts.cs 의 MtsTryCosmicWard).</summary>

    /// <summary>카르마 폭발(21038) — 피해 4 + 다른 성향마다 피해 1.</summary>
    [CardHandler("21038", Trigger = CardTrigger.Event)]
    public sealed class KarmicBlastHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            Card t = rt.PickEnemy("카르마 폭발 — 피해 4", true, true, false);
            if (t == null) { rt.Game.AbortPlayIfCanceled(-1); return; }   // 구간19 재검수 — 대상 취소는 플레이 롤백
            int discardCount = MtsUtil.ChooseDiscardCount(rt, 4, "카르마 폭발");
            rt.Animate(AnimKind.HeroStrike, t.Uid, "4");
            rt.Pause(240);
            rt.StrikeAndRetaliate(rt.Identity, t, 4, "카르마 폭발", true);
            if (rt.GameEnded) return;
            int kinds = MtsUtil.DiscardDistinctAspects(rt, 4, "카르마 폭발", discardCount);
            if (kinds > 0)
            {
                rt.Say($"카르마 폭발: 서로 다른 성향 {kinds}종 → 피해 +{kinds}");
                rt.DealDamage(t, kinds, "카르마 폭발", true);
            }
        }
    }

    /// <summary>코스믹 인식(21039) — 위협 3 + 다른 성향마다 위협 1.</summary>
    [CardHandler("21039", Trigger = CardTrigger.Event)]
    public sealed class CosmicAwarenessHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            Card s = rt.PickSchemeForThreatRemoval(3, true);   // 구간19 E4 — (thwart) 순찰 필터
            if (s == null) { rt.Game.AbortPlayIfCanceled(-1); return; }   // 구간19 재검수 — 음모 취소는 플레이 롤백
            int discardCount = MtsUtil.ChooseDiscardCount(rt, 4, "코스믹 인식");
            rt.RemoveThreat(s, 3, "코스믹 인식", true);
            int kinds = MtsUtil.DiscardDistinctAspects(rt, 4, "코스믹 인식", discardCount);
            if (kinds > 0)
            {
                rt.Say($"코스믹 인식: 서로 다른 성향 {kinds}종 → 위협 +{kinds}");
                rt.RemoveThreat(s, kinds, "코스믹 인식", true);
            }
        }
    }

    /// <summary>양자 마법(21040) — 버린 카드 1장을 손에.</summary>
    [CardHandler("21040", Trigger = CardTrigger.Event)]
    public sealed class QuantumMagicHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            // 구간19 E9 — 이벤트는 해결 전에 버린 더미로 가므로 자기 자신은 후보에서 뺀다.
            var cands = rt.Discard.Where(c => c != card).ToList();
            if (cands.Count == 0) { rt.Say("양자 마법: 버린 카드가 없습니다."); rt.Game.AbortPlayIfCanceled(-1); return; }
            var p = new ChoicePrompt { Title = "양자 마법 — 버린 카드", PreviewCode = "21040", CancelLabel = "취소" };
            foreach (Card c in cands) p.Add(c.Name, c);
            int i = rt.Choose(p);
            if (i < 0 || i >= p.Options.Count) { rt.Game.AbortPlayIfCanceled(-1); return; }
            Card pick = (Card)p.Options[i].Tag;
            rt.Discard.Remove(pick);
            rt.Game.ResetCard(pick);
            pick.Zone = Zone.Hand;
            rt.EnterHand(pick);
            rt.Say($"양자 마법: {Josa.Eul(pick.Name)} 손에 넣습니다.");
            rt.Refresh();
        }
    }

    /// <summary>제어 상실(21026) — 일상 행동: 모니카 램보를 소진 → 게임에서 제거.</summary>
    [CardHandler("21026", Trigger = CardTrigger.Activate)]
    public sealed class LossOfControlHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card)
        {
            if (rt.Game.IsTextBlanked(card)) { rt.Say("제어 상실: 본문이 무효라 사용할 수 없습니다."); return; }
            if (rt.Form != Form.AlterEgo) { rt.Say("제어 상실의 행동은 일상 형태에서만 사용할 수 있습니다."); return; }
            if (rt.Identity == null || rt.Identity.Exhausted) { rt.Say("제어 상실: 모니카 램보가 이미 소진되었습니다."); return; }
            rt.Identity.Exhausted = true;
            rt.Identity.Attachments.Remove(card);
            card.Host = null;
            if (rt.Active != null) rt.Active.SpectrumLocked = false;
            rt.Game.ResetCard(card);
            card.Zone = Zone.Removed;
            rt.Say("제어 상실: 모니카 램보를 소진해 이 카드를 게임에서 제거합니다.");
            rt.Refresh();
        }
    }

    /// <summary>공용 도우미.</summary>
    internal static class MtsUtil
    {
        /// <summary>덱 맨 위에서 몇 장을 버릴지 고른다(최대 max). 취소하면 플레이 자체를 되돌린다.</summary>
        public static int ChooseDiscardCount(CardRuntime rt, int max, string title)
        {
            int maxPossible = Math.Min(max, rt.Deck.Count + rt.Discard.Count);
            if (maxPossible <= 0) return 0;
            var p = new ChoicePrompt { Title = title + " — 버릴 장수", PreviewCode = null, CancelLabel = "취소" };
            for (int n = maxPossible; n >= 0; n--) p.Add($"덱 맨 위 {n}장 버리기");
            int i = rt.Choose(p);
            if (i < 0 || i >= p.Options.Count) { rt.Game.AbortPlayIfCanceled(-1); return 0; }
            return maxPossible - i;
        }

        /// <summary>덱 맨 위에서 몇 장을 버릴지 고르고 버린다(최대 max).</summary>
        public static int DiscardChoice(CardRuntime rt, int max, string title)
        {
            int count = ChooseDiscardCount(rt, max, title);
            if (count > 0) rt.Game.DiscardTopCards(count, title);
            return count;
        }

        /// <summary>덱 맨 위에서 고른 장수(최대 max)를 버리고, 나온 서로 다른 성향 수를 돌려준다.</summary>
        public static int DiscardDistinctAspects(CardRuntime rt, int max, string title, int count = -1)
        {
            if (count < 0) count = ChooseDiscardCount(rt, max, title);
            var gone = count > 0 ? rt.Game.DiscardTopCards(count, title) : new List<Card>();
            var set = new HashSet<Faction>();
            foreach (Card c in gone)
            {
                if (c.Def.Faction == Faction.Aggression || c.Def.Faction == Faction.Justice ||
                    c.Def.Faction == Faction.Leadership || c.Def.Faction == Faction.Protection)
                    set.Add(c.Def.Faction);
            }
            return set.Count;
        }
    }
}
