using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// v3.15 (Wave 6-6) — 모조매니아 시나리오 팩 검증.
    ///  · 데이터 81장(71종) · 시나리오 3종 · 장르 모듈러 7종
    ///  · 마고그 평점 경쟁(뒤집힘 · 체력 되돌림 · 승패)  · 스파이럴 도주/궁지 · 쇼 덱
    ///  · 모조 장르의 수레바퀴 · 따로 놓은 모듈러 · 독침 꼬리 피해 대체
    /// </summary>
    public static partial class Program
    {
        private static void V315Mojo(StubUi ui)
        {
            Game g;

            // ══════════════════════════════════════════ 1. 데이터
            Section("v3.15 — 모조매니아(Wave 6-6) 데이터 (12)");
            int count = CardDatabase.All.Keys.Count(c => c.StartsWith("39", StringComparison.Ordinal));
            Check(count == 81, "모조매니아 카드 81장", count.ToString());
            Check(CardDatabase.Get("39001a").Hp == 10 && CardDatabase.Get("39001a").Atk == 2, "마고그 (A) HP 10 · 공격 2");
            Check(CardDatabase.Get("39001b").Atk == 3, "마고그 (B) 공격 3");
            Check(CardDatabase.Scenario("magog").Main[0].Threat == 6 && CardDatabase.Scenario("magog").Main[0].Esc == 2, "모조세움의 난투 1B 임계치 6 · 에스컬레이션 2");
            Check(CardDatabase.Get("39012a").Hp == 13, "스파이럴 (I) HP 13");
            Check(CardDatabase.Scenario("spiral").Main[0].Threat == 15, "모조버스를 가로질러 1B 임계치 15");
            Check(CardDatabase.Scenario("mojo").Main[0].Threat == 25, "모조매니아 1B 임계치 25");
            Check(CardDatabase.Get("39007").HpPerHero && CardDatabase.Get("39042").HpPerHero, "[per_hero] 체력 하수인 표시");
            Check(CardDatabase.Get("39018").DefaultCounters == 3 && CardDatabase.Get("39018").CounterName == "검", "스파이럴의 검 — 검 카운터 3");
            Check(CardDatabase.Get("39071").Kind == CardType.Ally && CardDatabase.Get("39071").Unique, "롱샷 — 고유 동료");
            Check(CardDatabase.Get("39065").Incite == 3, "내가 하는 거 봐 — 선동 3");

            var mg = CardDatabase.Scenario("magog");
            var sp = CardDatabase.Scenario("spiral");
            var mj = CardDatabase.Scenario("mojo");
            Check(mg != null && sp != null && mj != null && mg.ModulesPick == 1 && sp.ModulesPick == 3 && mj.ModulesPick == 2,
                "시나리오 3종 · 모듈러 선택 수(1/3/2)");
            Check(CardDatabase.Module("crime") != null && CardDatabase.Module("western") != null &&
                  CardDatabase.Module("longshot") != null && CardDatabase.Module("sci_fi") != null,
                "장르 모듈러 7종 등록");

            // ══════════════════════════════════════════ 2. 마고그
            Section("v3.15 — 마고그 평점 경쟁 (5)");
            ui.Chooser = p => p.Cancelable ? -1 : 0;
            g = NewSetup(ui, "magog", Difficulty.Normal, "crime", "spider-man");
            Check(g.Villain.Def.Code == "39001a" && g.MainScheme.Def.Code == "39002b", "마고그 (A) · 모조세움의 난투");
            Check(g.W66Champion != null && g.W66Champion.Def.Code == "39003a" && g.W66Challengers != null &&
                  g.W66Challengers.Def.Code == "39004a" && g.W66Champion.Counters == 0,
                "챔피언·도전자들이 야유하는 관중 면으로 셋업");
            g.W66AddRatings(g.W66Champion, 5, "테스트");
            Check(g.W66Champion.Def.Code == "39003b", "평점 5 → 챔피언이 환호하는 관중 면으로 뒤집힘");
            g.W66AddRatings(g.W66Champion, 5, "테스트");
            Check(g.GameEnded && !g.PlayerWon, "챔피언 평점 10 → 플레이어 패배");

            g = NewSetup(ui, "magog", Difficulty.Normal, "crime", "spider-man");
            g.Villain.Damage = g.Villain.MaxHp;
            g.VillainDefeated();
            Check(!g.GameEnded && g.Villain.Damage == 0 && g.Villain.MaxHp == 10 * g.PlayerCount,
                "마고그 격파 → 체력 10[per_hero]로 되돌림(승리 아님)");
            Check(g.W66Challengers.Counters >= 3 * g.PlayerCount, "체력 되돌림 → 도전자들 평점 3[per_hero]",
                g.W66Challengers.Counters.ToString());

            // ══════════════════════════════════════════ 3. 스파이럴
            Section("v3.15 — 스파이럴 쇼 덱 · 도주/궁지 (4)");
            g = NewSetup(ui, "spiral", Difficulty.Normal, "horror", "spider-man");
            Check(g.Villain.Def.Code == "39012a" && g.W66SpiralEscaped, "스파이럴 (I) 도주 면으로 시작");
            Check(g.W66ShowDeck.Count == 3, "쇼 덱 = 나머지 쇼 환경 2장 + 궁지에 몰리다! 1장",
                g.W66ShowDeck.Count.ToString());
            Check(g.SideSchemes.Any(s => s.Def.Code == "39016"), "스파이럴 추적 부가 음모 셋업");
            g.W66SpiralFlip(true);
            Check(g.Villain.Def.Code == "39012b" && g.W66SpiralCornered, "궁지 면으로 뒤집힘");

            // ══════════════════════════════════════════ 4. 모조
            Section("v3.15 — 모조 장르의 수레바퀴 · 독침 꼬리 (4)");
            g = NewSetup(ui, "mojo", Difficulty.Normal, "sitcom", "spider-man");
            Check(g.Villain.Def.Code == "39022" && g.MainScheme.Def.Code == "39025b", "모조 (I) · 모조매니아 1B");
            Check(g.W66Wheel != null && g.W66Wheel.Def.Code == "39026a", "장르의 수레바퀴 회전 중 면으로 셋업");
            Check(g.W66SetAsideModules.Count == 1, "따로 놓은 모듈러 — 2종 중 1종을 무대에 올림",
                g.W66SetAsideModules.Count.ToString());
            g.W66AttachToVillain(g.NewCard("39028"));
            int hpBefore = g.Villain.Damage;
            g.DealDamage(g.Villain, 3, false, "테스트");
            Check(g.Villain.Damage == hpBefore &&
                  g.Villain.Attachments.Any(a => a.Def.Code == "39028" && a.Damage == 3),
                "독침 꼬리 — 모조 피해 3을 대신 받음");

            // ══════════════════════════════════════════ 5. 장르 [[배경]] 환경
            Section("v3.15 — 장르 배경 환경 상시 효과 (4)");
            g = NewSetup(ui, "magog", Difficulty.Normal, "crime", "spider-man");
            foreach (Card c in g.Play.Where(x => x.Def.Kind == CardType.Environment).ToList())
                if (W66ShowCode(c.Def.Code)) { g.Play.Remove(c); }
            g.W66PlayEnvironment("39041");
            int hand = g.MaxHandSize;
            Check(hand >= 1, "모조 게임(판타지) — 손패 +1 경로", hand.ToString());
            Check(g.W66HandBonus() == 1, "판타지 배경 판정");
            g.W66PlayEnvironment("39035");
            Check(g.W66FriendlyThwBonus() == 1 && g.W66InciteBonus(g.NewCard("39040")) == 1,
                "M은 모조(범죄) — 아군 저지 +1 · 다른 조우 카드 선동 +1");
        }

        private static bool W66ShowCode(string code)
        {
            return code == "39035" || code == "39041" || code == "39047" ||
                   code == "39053" || code == "39060" || code == "39066";
        }
    }
}
