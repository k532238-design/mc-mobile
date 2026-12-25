using System;
using System.Collections.Generic;
using System.Linq;

namespace MarvelChampionsPC.Engine.Cards.Handlers
{
    /// <summary>
    /// Wave 2(레드 스컬의 부상) **빌런 · 메인 음모 · 환경** 카드 핸들러.
    ///
    /// 기존 `Wave2.cs` 의 `Wave2OnVillainRevealed`(빌런 공개 9 case) ·
    /// `Wave2AfterUndefendedAttack`(환경 카드 4 case) · `Wave2OnMainSchemeRevealed`(메인 음모 3장)의
    /// 본문을 **글자 그대로** 옮긴 것이다. 로그 문구·호출 순서·연출은 한 글자도 바꾸지 않는다
    /// (조우 골든 715/715 · 카드 골든 765/765 · 영웅 골든 1,236/1,236 · 1인 골든 12/12 로 확인).
    ///
    /// 이 팩은 **빌런 공개·메인 음모 공개** 시점을 처음으로 카드 등록 시스템으로 옮긴 파일이다
    /// (트리거 `VillainReveal` · `MainSchemeReveal` · `EnvironmentResponse`).
    /// </summary>
    public static class Wave2VillainHandlers
    {
    }

    // ══════════════════════════════════════════════ 빌런 '공개될 때'

    /// <summary>04059 — 크로스본즈 (II) — 조우 덱에서 기관총(04064)을 꺼내 장착한다.</summary>
    [CardHandler("04059", Trigger = CardTrigger.VillainReveal, Pack = "wave2")]
    public sealed class Wave2Villain_04059 : IVillainRevealHandler
    {
        public void OnVillainRevealed(CardRuntime rt, Card villain, List<string> extras)
        {
            Game g = rt.Game;
            Card mg = g.TakeFromEncounter("04064");
            // v1.9.13 — 조우 덱에서 꺼내 바로 장착하므로 AttachToVillain 으로 보낸다.
            //   (전에는 직접 필드에 넣어 탄약 카운터가 0으로 올라갔다 — 이제 인쇄된 탄약 2로 시작)
            if (mg != null) g.AttachToVillain(mg);   // 장착 로그·연출은 AttachToVillain 이 남긴다
            // v3.15.7 — 인쇄문 "Shuffle the encounter deck."
            g.Shuffle(g.EncounterDeck);
        }
    }

    /// <summary>04060 — 크로스본즈 (III) — 실험용 무기 덱 맨 위를 공개해 장착한다.</summary>
    [CardHandler("04060", Trigger = CardTrigger.VillainReveal, Pack = "wave2")]
    public sealed class Wave2Villain_04060 : IVillainRevealHandler
    {
        public void OnVillainRevealed(CardRuntime rt, Card villain, List<string> extras)
        {
            rt.Game.RevealExperimentalWeapon("크로스본즈 (III)");
        }
    }

    /// <summary>04077 — 업소빙 맨 (II) — '초흡수 능력'(04092)을 부가 음모로 놓는다.</summary>
    [CardHandler("04077", Trigger = CardTrigger.VillainReveal, Pack = "wave2")]
    public sealed class Wave2Villain_04077 : IVillainRevealHandler
    {
        public void OnVillainRevealed(CardRuntime rt, Card villain, List<string> extras)
        {
            Game g = rt.Game;
            Card super = g.SideSchemes.FirstOrDefault(s => s.Def.Code == "04092");
            if (super != null)
            {
                // v3.15.7 — "If Super Absorbing Power is in play, deal 1 encounter card to each player."
                // 웨이브2 재검사 — deal은 뒷면으로 받는 것이다(RRG Deal). 즉시 공개하면 안 된다.
                g.Say("초흡수 능력이 이미 플레이 영역에 있습니다 — 뒷면 조우 카드 1장을 받습니다.");
                g.Wave3GiveFacedownEncounter(g.Active, villain.Def.Ko);
            }
            else
            {
                super = g.TakeFromEncounter("04092");
                g.Shuffle(g.EncounterDeck);   // v3.15.18 — 04077 탐색(RRG p.39)
                if (super != null) g.PutSideScheme(super, "업소빙 맨 (II)");
            }
            g.RefreshEnvironmentTraits();
        }
    }

    /// <summary>04094 태스크마스터 (II) · 04095 태스크마스터 (III) · 04126 레드 스컬 (II) · 04127 레드 스컬 (III) — 조우 카드 1장.</summary>
    [CardHandler("04094", Trigger = CardTrigger.VillainReveal, Pack = "wave2")]
    [CardHandler("04095", Trigger = CardTrigger.VillainReveal, Pack = "wave2")]
    [CardHandler("04126", Trigger = CardTrigger.VillainReveal, Pack = "wave2")]
    [CardHandler("04127", Trigger = CardTrigger.VillainReveal, Pack = "wave2")]
    public sealed class Wave2Villain_RevealEncounterOne : IVillainRevealHandler
    {
        public void OnVillainRevealed(CardRuntime rt, Card villain, List<string> extras)
        {
            Game g = rt.Game;
            // 웨이브2 재검사 — 원문 "Deal each player an encounter card"는 즉시 공개가 아니라
            // 뒷면으로 받아 큐에 넣는 것이다(RRG v1.8 DEAL, p.15).
            g.Say($"{villain.Name} 공개: 각 플레이어에게 뒷면 조우 카드 1장");
            g.ForEachPlayer(p => g.Wave3GiveFacedownEncounter(p, villain.Def.Ko));
        }
    }

    /// <summary>04110 — 졸라 (II) — '궁극의 생체종' 관련 부가 음모(04123)를 놓는다.</summary>
    [CardHandler("04110", Trigger = CardTrigger.VillainReveal, Pack = "wave2")]
    public sealed class Wave2Villain_04110 : IVillainRevealHandler
    {
        public void OnVillainRevealed(CardRuntime rt, Card villain, List<string> extras)
        {
            Game g = rt.Game;
            Card ts = g.TakeFromEncounter("04123");
            if (ts != null) g.PutSideScheme(ts, "졸라 (II)");
            // v3.15.7 — 인쇄문 "(Shuffle the encounter deck.)"
            g.Shuffle(g.EncounterDeck);
        }
    }

    /// <summary>04111 — 졸라 (III) — 각 플레이어가 조우 덱·버린 더미에서 하수인을 찾아 공개한다.</summary>
    [CardHandler("04111", Trigger = CardTrigger.VillainReveal, Pack = "wave2")]
    public sealed class Wave2Villain_04111 : IVillainRevealHandler
    {
        public void OnVillainRevealed(CardRuntime rt, Card villain, List<string> extras)
        {
            Game g = rt.Game;
            // v3.15.7 — 1인도 "조우 덱과 조우 버린 카드 더미"에서 고른다(전에는 덱의 첫 하수인뿐이었다).
            g.ForEachPlayer(p =>
            {
                if (g.GameEnded) return;
                using (g.As(p))
                {
                    Card m = g.Wave2SearchEncounter("졸라 (III) — 하수인 찾기", d => d.Kind == CardType.Minion);
                    if (m == null) { g.Say($"{p.Label}: 찾을 하수인이 없습니다."); return; }
                    g.Say($"{p.Label}: {Josa.QEul(m.Name)} 찾아 공개합니다.");
                    // 웨이브2 재검사 — 원문이 "reveals it"이라 놓기(PutMinion)가 아니라 공개 경로로
                    // 해결한다(쇄도·공개 취소 난입 포함, 2인 경로와 동일).
                    g.BeginRevealScope();
                    try { g.ResolveEncounter(m); }
                    finally { g.EndRevealScope(); }
                }
            });
            g.Shuffle(g.EncounterDeck);
        }
    }

    // ══════════════════════════════════════════════ 환경 카드 — 방어되지 않은 공격 뒤 강제 반응

    /// <summary>
    /// 업소빙 맨 환경 4장의 공통 계산 — 지연 카운터가 5 이상이면(2B) 효과가 2배다.
    /// 기존 `Wave2AfterUndefendedAttack` 이 switch 앞에서 하던 계산 그대로다.
    /// </summary>
    internal static class AbsorbingManEnv
    {
        public static int Amount(Game g)
        {
            bool heavy = g.MainScheme != null && g.MainScheme.Counters >= 5;
            return heavy ? 2 : 1;
        }
    }

    /// <summary>04080 — 울창한 숲 — 간접 피해.</summary>
    [CardHandler("04080", Trigger = CardTrigger.EnvironmentResponse, Pack = "wave2")]
    public sealed class Wave2Environment_04080 : IEnvironmentResponseHandler
    {
        public void OnUndefendedAttack(CardRuntime rt, Card environment)
        {
            Game g = rt.Game;
            int n = AbsorbingManEnv.Amount(g);
            g.AssignDamage(n, environment.Name);
        }
    }

    /// <summary>04081 — 눈 덮인 언덕 — 메인 음모에 위협.</summary>
    [CardHandler("04081", Trigger = CardTrigger.EnvironmentResponse, Pack = "wave2")]
    public sealed class Wave2Environment_04081 : IEnvironmentResponseHandler
    {
        public void OnUndefendedAttack(CardRuntime rt, Card environment)
        {
            Game g = rt.Game;
            int n = AbsorbingManEnv.Amount(g);
            g.PlaceThreat(g.MainScheme, n, environment.Name);
        }
    }

    /// <summary>04082 — 바위 노두 — 빌런을 회복.</summary>
    [CardHandler("04082", Trigger = CardTrigger.EnvironmentResponse, Pack = "wave2")]
    public sealed class Wave2Environment_04082 : IEnvironmentResponseHandler
    {
        public void OnUndefendedAttack(CardRuntime rt, Card environment)
        {
            Game g = rt.Game;
            int n = AbsorbingManEnv.Amount(g);
            g.Heal(g.Villain, n);
        }
    }

    /// <summary>04083 — 버려진 시설 — 손에서 자원 아이콘을 버린다.</summary>
    [CardHandler("04083", Trigger = CardTrigger.EnvironmentResponse, Pack = "wave2")]
    public sealed class Wave2Environment_04083 : IEnvironmentResponseHandler
    {
        public void OnUndefendedAttack(CardRuntime rt, Card environment)
        {
            Game g = rt.Game;
            int n = AbsorbingManEnv.Amount(g);
            // 웨이브2 재검사 — 원문은 "discard 1 resource icon from your hand"(지연 5+면 2개)다.
            //   무작위 카드가 아니라, 플레이어가 자원 아이콘이 인쇄된 카드를 골라 아이콘 합계가
            //   n개가 될 때까지 버린다(아이콘 2장짜리 카드 1장으로 2개를 채울 수 있다).
            int discarded = 0;
            while (discarded < n)
            {
                var cands = g.Hand.Where(c => c.Def != null && c.Def.Res != null && c.Def.Res.Count > 0).ToList();
                if (cands.Count == 0) { g.Say($"{environment.Name}: 손에 버릴 자원 아이콘이 없습니다."); break; }
                Card lost = cands.Count == 1 ? cands[0]
                    : g.PickCharacter($"{environment.Name} — 버릴 자원 아이콘 카드 (남은 {n - discarded}개)", cands, true);
                if (lost == null || !g.Hand.Contains(lost)) break;
                discarded += lost.Def.Res.Count;
                g.DiscardFromHand(lost, environment.Name);
            }
        }
    }

    /// <summary>04092 — 초흡수 능력 — 플레이에 들어오면 업소빙 맨의 특성을 즉시 다시 붙인다.</summary>
    [CardHandler("04092", Trigger = CardTrigger.SideSchemeEnter, Pack = "wave2")]
    public sealed class Wave2SchemeEnter_04092 : ISideSchemeEnterHandler
    {
        public void OnSideSchemeEnter(CardRuntime rt, Card scheme)
        {
            // 웨이브2 재검사 — 조우 카드로 공개돼 들어온 경우에도 [[얼음]]·[[금속]]·[[돌]]·[[나무]]가
            //   바로 적용되어야 한다(전에는 부스트·빌런 공개 경로에서만 특성을 갱신했다).
            rt.Game.RefreshEnvironmentTraits();
        }
    }

    // ══════════════════════════════════════════════ 메인 음모 '공개될 때'

    /// <summary>04061·04062·04063 — 크로스본즈 시나리오의 메인 음모(2B/3A/3B) — 실험용 무기를 공개한다.</summary>
    [CardHandler("04061", Trigger = CardTrigger.MainSchemeReveal, Pack = "wave2")]
    [CardHandler("04062", Trigger = CardTrigger.MainSchemeReveal, Pack = "wave2")]
    [CardHandler("04063", Trigger = CardTrigger.MainSchemeReveal, Pack = "wave2")]
    public sealed class Wave2MainScheme_Crossbones : IMainSchemeRevealHandler
    {
        public void OnMainSchemeRevealed(CardRuntime rt, Card scheme)
        {
            Game g = rt.Game;
            if (g.Scenario == null || g.Scenario.Setup != "crossbones") return;
            g.RevealExperimentalWeapon(scheme.Def.Ko);
        }
    }

    /// <summary>
    /// 04129 — 새로운 세계 하이드라 (2B): 표시용 A면(04129b)의 '공개될 때'는
    /// `Game.RevealMainSchemeAEffect("04128")` 가 처리한다(v3.15.7 — 면과 코드를 맞췄다).
    /// </summary>

    /// <summary>11013 — 캉의 분노 (4A) — 캉 (III) 과 각 플레이어의 네메시스 하수인을 소환한다.</summary>
    [CardHandler("11013", Trigger = CardTrigger.MainSchemeReveal, Pack = "wave2")]
    public sealed class Wave2MainScheme_KangWrath : IMainSchemeRevealHandler
    {
        public void OnMainSchemeRevealed(CardRuntime rt, Card scheme)
        {
            Game g = rt.Game;
            if (g.Scenario == null || g.Scenario.Setup != "kang") return;
            // 전수조사 구간12 — 각 플레이어가 자기 네메시스 하수인을 자기와 교전하도록 놓는다.
            foreach (PlayerState p in g.PlayersInPlayerOrder())
            {
                if (p.Defeated || p.HeroDeck == null || string.IsNullOrEmpty(p.HeroDeck.NemesisMinion)) continue;
                string code = p.HeroDeck.NemesisMinion;
                if (g.Minions.Any(m => m.Def.Code == code)) continue;
                Card m = g.TakeFromEncounter(code) ?? g.SetAside.FirstOrDefault(x => x.Def.Code == code);
                if (m == null) continue;
                g.SetAside.Remove(m);
                g.Say($"캉의 분노: {p.Label}의 네메시스 하수인 {Josa.QEul(m.Name)} 소환합니다.");
                using (g.As(p)) g.PutMinion(m, false);   // v3.15.8 — puts it into play, engaged with them
            }
            g.Shuffle(g.EncounterDeck);   // v3.15.18 — 11013 탐색(RRG p.39)
        }
    }
}
