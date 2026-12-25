using System;
using System.Collections.Generic;
using System.Linq;

namespace MarvelChampionsPC.Engine.Cards.Handlers
{
    /// <summary>
    /// Wave 1B(토르 · 닥터 스트레인지 · 블랙 위도우 · 헐크 + 네메시스) 조우 카드 핸들러.
    ///
    /// 기존 `Wave1B.cs` 의 조우 카드 처리(부가 음모 '공개될 때')를 글자 그대로 옮긴 것이다.
    /// 배반·의무·부스트·하수인 격파는 각각 `ResolveWave1BTreachery`(→ Wave1BHandlers.cs) ·
    /// `ResolveWave1BObligation` · `ResolveWave1BBoost` · `OnWave1BMinionDefeated` 에 남아 있다(아래 주석 참조).
    /// </summary>
    public static class Wave1BEncounterHandlers
    {
        // ── 3단계-②에서 옮기지 않은 것과 그 이유 ─────────────────────────────
        // · 06029(서리 거인) · 08026(태스크마스터) ★ 부스트: 부스트 해결이 두 바퀴(부스트 능력 취소 전/후)로
        //   나뉘어 있어, 한 카드가 두 바퀴 모두에서 디스패치되면 ★ 효과가 두 번 실행된다.
        //   새 시스템에 '두 바퀴' 개념을 넣기 전까지는 기존 switch 에 둔다(동작 보존).
        // · 06028(로키) 하수인 격파: `OnWave1BMinionDefeated` 를 부르는 곳이 없다(죽은 훅).
        //   그대로 등록하면 지금까지 발동하지 않던 효과가 발동하기 시작하므로 옮기지 않는다.
        // · 09029(어둠의 차원을 열다) 격파: `OnWave1BSideSchemeDefeated` 를 부르는 곳이 없다(죽은 훅). 같은 이유.
    }

    /// <summary>06027 가족 다툼 — [[아스가르드]] 카드 수만큼 위협 추가.</summary>
    [CardHandler("06027", Trigger = CardTrigger.SideSchemeEnter, Pack = "wave1b")]
    public sealed class FamilyQuarrelHandler : ISideSchemeEnterHandler
    {
        public void OnSideSchemeEnter(CardRuntime rt, Card s)
        {
            if (!rt.IsRevealed) return;   // v3.15.8 — When Revealed 전용: 찾아서 놓기(put into play)에는 발동하지 않는다
            Game g = rt.Game;
            // "each [[Asgard]] card in play" — 모든 플레이어의 플레이 영역(장착 포함)과 아이덴티티를 센다.
            int n = 0;
            foreach (PlayerState p in g.Players)
            {
                if (p.Identity != null && g.HasTrait(p.Identity, "Asgard")) n++;
                foreach (Card x in p.Play)
                {
                    if (g.HasTrait(x, "Asgard")) n++;
                    n += x.Attachments.Count(a => g.HasTrait(a, "Asgard"));
                }
                if (p.Identity != null) n += p.Identity.Attachments.Count(a => g.HasTrait(a, "Asgard"));
            }
            g.Say($"가족 다툼: [[아스가르드]] 카드 {n}장 → 위협 +{n}");
            // 웨이브1 검수 — 위협 방지 난입 창이 열리도록 PlaceThreat 경유(0이면 무동작).
            g.PlaceThreat(s, n, "가족 다툼");
        }
    }

    /// <summary>09029 어둠의 차원을 열다 — 인보케이션 덱 맨 위를 이 음모 아래에 뒷면으로 놓는다.</summary>
    [CardHandler("09029", Trigger = CardTrigger.SideSchemeEnter, Pack = "wave1b")]
    public sealed class OpenTheDarkDimensionHandler : ISideSchemeEnterHandler
    {
        public void OnSideSchemeEnter(CardRuntime rt, Card s)
        {
            if (!rt.IsRevealed) return;   // v3.15.8 — When Revealed 전용: 찾아서 놓기(put into play)에는 발동하지 않는다
            Game g = rt.Game;
            // 인보케이션 덱은 닥터 스트레인지 플레이어의 것이다 — 다른 플레이어의
            //   조우 공개로 들어와도 그 플레이어의 덱에서 가져온다(격파 시 반환과 같은 기준).
            PlayerState owner = g.Players.FirstOrDefault(p => p.HeroDef != null && p.HeroDef.Code == "09001a") ?? g.Active;
            Card top;
            using (g.As(owner))
            {
                g.EnsureInvocationDeck();
                top = g.InvocationTop;
                if (top != null) g.InvocationDeck.RemoveAt(0);
            }
            if (top != null)
            {
                top.Zone = Zone.SetAside;
                top.FaceDown = true;   // 봇 검수(2026-12-15) — 뒷면으로 놓는 카드
                top.Host = s;
                s.Attachments.Add(top);
                g.Say($"어둠의 차원을 열다: 인보케이션 {Josa.QEul(top.Name)} 이 음모 아래에 뒷면으로 놓습니다.");
                // v3.16.39 — 이 카드가 마지막 한 장이었으면 버린 더미를 즉시 섞어 다시 만든다.
                using (g.As(owner)) g.EnsureInvocationDeck();
            }
        }
    }
}
