using System;
using System.Collections.Generic;
using System.Linq;

namespace MarvelChampionsPC.Engine.Cards.Handlers
{
    /// <summary>
    /// 코어 · Wave 1 **빌런 '공개될 때'**(빌런 단계 전환) 핸들러.
    ///
    /// 기존 `Game.OnVillainRevealed` 의 `switch (Villain.Def.Code)` 와
    /// `Wave1.OnMutagenVillainRevealed` 의 switch 본문을 **글자 그대로** 옮긴 것이다.
    /// `extras` 는 화면(ShowPhaseChange)에 함께 보여 줄 카드 코드로, 기존 switch 가 돌려주던 값과 같다
    /// (1인 골든 12/12 · 카드 골든 765/765 · 영웅 골든 1,236/1,236 로 확인).
    ///
    /// 팩: 코어·Wave 1 카드라 `Pack` 을 적지 않았다 — 빌런 공개 디스패처는 한 곳(Game.OnVillainRevealed)뿐이다.
    /// </summary>
    public static class CoreVillainHandlers
    {
    }

    /// <summary>01095 라이노 (II) — '부수고 털고'(01107)를 공개한다.</summary>
    [CardHandler("01095", Trigger = CardTrigger.VillainReveal)]
    public sealed class CoreVillain_Rhino : IVillainRevealHandler
    {
        public void OnVillainRevealed(CardRuntime rt, Card villain, List<string> extras)
        {
            Game g = rt.Game;
            // 전문가 셋업 2인처럼 공개 처리가 플레이어 수만큼 불려도 한 번만 탐색한다.
            if (g.SideSchemes.Any(s => s.Def.Code == "01107")) return;
            Card found = g.TakeFromEncounter("01107");
            g.Shuffle(g.EncounterDeck);   // v3.15.18 — 탐색(RRG p.39): 찾지 못해도 섞는다
            if (found != null)
            {
                g.PutSideScheme(found, villain.Def.Ko + " 공개");
                extras.Add(found.Def.Code);
            }
            else g.Say("'부수고 털고' 부가 음모를 찾지 못했습니다.");
        }
    }

    /// <summary>01096 라이노 (III) — '공개될 때: 각 히어로를 기절시킵니다'(v3.8 원작 대조).</summary>
    [CardHandler("01096", Trigger = CardTrigger.VillainReveal)]
    public sealed class CoreVillain_RhinoIII : IVillainRevealHandler
    {
        public void OnVillainRevealed(CardRuntime rt, Card villain, List<string> extras)
        {
            Game g = rt.Game;
            g.Say("라이노 (III) 공개: 각 히어로를 기절시킵니다.");
            g.ForEachPlayer(p =>
            {
                if (g.GameEnded) return;
                if (g.Form == Form.Hero) g.AddStatus(g.Identity, Status.Stunned, "기절");
            });
        }
    }

    /// <summary>
    /// 01114 클로 (II) — '"불멸의" 클로'(01127)를 찾아 공개한다.
    /// 01115 클로 (III) 원문에는 '공개될 때' 탐색 문구가 없고 강인함만 있다
    /// (전에는 II·III가 핸들러를 공유해 III 공개 때 이미 격파된 01127을 버린 더미에서 다시 꺼냈다).
    /// </summary>
    [CardHandler("01114", Trigger = CardTrigger.VillainReveal)]
    public sealed class CoreVillain_Klaw : IVillainRevealHandler
    {
        public void OnVillainRevealed(CardRuntime rt, Card villain, List<string> extras)
        {
            Game g = rt.Game;
            // 전문가 셋업 2인처럼 공개 처리가 플레이어 수만큼 불려도 한 번만 탐색한다.
            if (g.SideSchemes.Any(s => s.Def.Code == "01127")) return;
            Card klaw = g.TakeFromEncounter("01127");
            g.Shuffle(g.EncounterDeck);   // v3.15.18 — 탐색(RRG p.39): 찾지 못해도 섞는다
            if (klaw != null)
            {
                g.PutSideScheme(klaw, villain.Def.Ko + " 공개");
                extras.Add(klaw.Def.Code);
            }
            else g.Say("'\"불멸의\" 클로' 부가 음모를 찾지 못했습니다.");
        }
    }

    /// <summary>01115 클로 (III) — 강인함 상태로 등장한다(공개될 때 탐색 없음).</summary>
    [CardHandler("01115", Trigger = CardTrigger.VillainReveal)]
    public sealed class CoreVillain_KlawIII : IVillainRevealHandler
    {
        public void OnVillainRevealed(CardRuntime rt, Card villain, List<string> extras)
        {
            Game g = rt.Game;
            g.Villain.Status |= Status.Tough;
            g.Say("클로 (III)은 강인함 상태로 등장합니다.");
        }
    }

    /// <summary>01136 — 울트론 (III) — '울트론의 명령'(01150)을 공개한다.</summary>
    [CardHandler("01136", Trigger = CardTrigger.VillainReveal)]
    public sealed class CoreVillain_Ultron : IVillainRevealHandler
    {
        public void OnVillainRevealed(CardRuntime rt, Card villain, List<string> extras)
        {
            Game g = rt.Game;
            Card imp = g.TakeFromEncounter("01150");
            g.Shuffle(g.EncounterDeck);   // v3.15.18 — 탐색(RRG p.39): 찾지 못해도 섞는다
            if (imp != null)
            {
                g.PutSideScheme(imp, villain.Def.Ko + " 공개");
                extras.Add(imp.Def.Code);
            }
            else g.Say("'울트론의 명령' 부가 음모를 찾지 못했습니다.");
            g.RefreshDroneStats();
        }
    }

    /// <summary>02015 그린 고블린 (II) · 02016 그린 고블린 (III) — 돌연변이 화학식, 조우 카드 2/3장.</summary>
    [CardHandler("02015", Trigger = CardTrigger.VillainReveal)]
    [CardHandler("02016", Trigger = CardTrigger.VillainReveal)]
    public sealed class CoreVillain_MutagenGoblin : IVillainRevealHandler
    {
        public void OnVillainRevealed(CardRuntime rt, Card villain, List<string> extras)
        {
            Game g = rt.Game;
            // "Deal N encounter cards to each player" — 즉시 공개가 아니라 뒷면으로 받는다(RRG Deal).
            int n = villain.Def.Code == "02015" ? 2 : 3;
            g.Say($"{villain.Def.Ko} 공개: 뒷면 조우 카드 {n}장을 받습니다.");
            for (int i = 0; i < n && !g.GameEnded; i++)
                g.Wave3GiveFacedownEncounter(g.Active, villain.Def.Ko);
        }
    }

    /// <summary>02001b · 02002b · 02003b — 위험한 사업 그린 고블린 (I/II/III) 공개.</summary>
    [CardHandler("02001b", Trigger = CardTrigger.VillainReveal)]
    [CardHandler("02002b", Trigger = CardTrigger.VillainReveal)]
    [CardHandler("02003b", Trigger = CardTrigger.VillainReveal)]
    public sealed class CoreVillain_RiskyBusinessGoblin : IVillainRevealHandler
    {
        public void OnVillainRevealed(CardRuntime rt, Card villain, List<string> extras)
        {
            Game g = rt.Game;
            // v1.8.9 — 영문 원문을 그대로 따른다.
            //  · 02001b: "Deal 3 indirect damage to each player in hero form." → 히어로 형태일 때만
            //  · 02002b: "Deal 3 indirect damage to each player."            → 일상/히어로 가리지 않는다
            //  · 02003b: "Deal 4 damage to each player."                    → 간접이 아닌 '직접' 피해
            if (villain.Def.Code == "02001b" && g.Form != Form.Hero)
            {
                g.Say("그린 고블린 (I) 공개: 일상 형태라 피해를 받지 않습니다.");
                return;
            }
            if (villain.Def.Code == "02003b")
            {
                g.Say($"{villain.Def.Ko} 공개: 피해 4점을 받습니다.");
                g.Ui.Animate(AnimKind.Banner, null, villain.Def.Ko + "!");
                g.Ui.Refresh();
                g.HitIdentity(4, villain.Def.Ko);
                return;
            }
            int dmg = 3;
            g.Say($"{villain.Def.Ko} 공개: 간접 피해 {dmg}점을 나누어 받습니다.");
            g.Ui.Animate(AnimKind.Banner, null, villain.Def.Ko + "!");
            g.Ui.Refresh();
            g.AssignDamage(dmg, villain.Def.Ko);
        }
    }

    /// <summary>02002a 노먼 오스본 (II) · 02003a 노먼 오스본 (III) — 공개될 때 효과 없음.</summary>
    /// <remarks>노먼 오스본 (II)/(III) 본문에는 "공개될 때" 능력이 없고, 범죄 조직/광기의 상태
    /// 환경 카드와 그 카운터는 빌런 단계가 넘어가도 플레이 영역에 그대로 남는다
    /// (뒤집힘은 카운터가 0이 될 때만 — 02006a/02006b 본문). 전에는 단계 공개 때 범죄 조직을
    /// 악명 2[per_hero]개로 리셋해, 고블린 면 단계 전환(광기 유지)과 비대칭이었다.</remarks>
    [CardHandler("02002a", Trigger = CardTrigger.VillainReveal)]
    [CardHandler("02003a", Trigger = CardTrigger.VillainReveal)]
    public sealed class CoreVillain_NormanOsborn : IVillainRevealHandler
    {
        public void OnVillainRevealed(CardRuntime rt, Card villain, List<string> extras)
        {
            // 의도적으로 아무것도 하지 않는다 — 환경 카드·카운터는 그대로 유지된다.
        }
    }
}
