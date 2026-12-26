using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// 결정 사안 처리 (2026-12-26) — 15 stage 1B 통일 · 16 팩 동봉 라벨 ·
    /// 17 코어 baseThreatFixed 표기 · 18 캠페인 전용 모듈러 풀 제외 ·
    /// 20 고대 의식 고정 5 실물 확인 · 21 죽음의 빛 셋업 별도 카드 확인.
    /// </summary>
    public static partial class Program
    {
        private static void Decision20261226(StubUi ui)
        {
            Section("결정 사안 15·16·17·18·20·21 (2026-12-26)");
            ui.Chooser = p => p.Cancelable ? -1 : 0;

            // ── 15. 남은 숫자 stage 20장 1B 형식 통일
            var stageFix = new Dictionary<string, string>
            {
                { "02004", "1B" }, { "02005", "2B" }, { "02017", "1B" }, { "02018", "2B" },
                { "11008", "2B" }, { "11010", "3B" }, { "11011", "3B" }, { "11012", "3B" },
                { "40077", "1B" }, { "40078", "2B" }, { "40103", "1B" }, { "40104", "2B" },
                { "40121", "1B" }, { "40139", "1B" }, { "40140", "2B" }, { "40141", "2B" },
                { "40142", "2B" }, { "40143", "3B" }, { "40166", "1B" }, { "40167", "2B" },
            };
            foreach (var kv in stageFix)
                Check(CardDatabase.Get(kv.Key).Stage == kv.Value,
                    $"결정15 {kv.Key} stage {kv.Value}", CardDatabase.Get(kv.Key).Stage);
            Check(!CardDatabase.All.Values.Any(d =>
                    d.Kind == CardType.MainScheme && d.Stage.Length == 1 && char.IsDigit(d.Stage[0])),
                "결정15 숫자만 있는 메인 음모 stage 없음");

            // ── 17. 코어 메인 음모 B면 6장 baseThreatFixed 표기 통일
            foreach (string code in new[] { "01097b", "01116b", "01117b", "01137b", "01138b", "01139b" })
            {
                CardDef d = CardDatabase.Get(code);
                Check(d.BaseThreatFixed && d.BaseThreat == 0,
                    $"결정17 {code} baseThreatFixed 표기(시작 위협 0)",
                    $"fixed={d.BaseThreatFixed} base={d.BaseThreat}");
            }

            // ── 16. 위험한 사업·돌연변이 화학식 modules 라벨 "팩 동봉"
            foreach (string scenKey in new[] { "risky_business", "mutagen_formula" })
            {
                var ordered = ModuleCatalog.Order(CardDatabase.Scenario(scenKey), CardDatabase.Modules.ToList());
                var tier1 = ordered.Where(e => e.Tier == ModuleTier.Scenario).ToList();
                Check(ordered[0].Module.Key == "goblin_gimmicks" && ordered[0].TierName == "★ 추천",
                    $"결정16 {scenKey} 추천 고블린 대소동 유지");
                Check(tier1.Count == 3 && tier1.All(e => e.TierName == "팩 동봉"),
                    $"결정16 {scenKey} 팩 동봉 3종 라벨",
                    string.Join(",", tier1.Select(e => e.Module.Key + ":" + e.TierName)));
            }

            // ── 18. 캠페인 전용 모듈러 일반 선택 풀 제외
            foreach (string key in new[] { "age_of_apocalypse", "prelates", "overseer" })
            {
                Check(ModuleCatalog.IsCampaignOnly(key), $"결정18 {key} 캠페인 전용 표시");
                Check(CardDatabase.Module(key) != null, $"결정18 {key} 데이터 자체는 유지(캠페인 셋업용)");
            }
            var pool = ModuleCatalog.Order(CardDatabase.Scenario("rhino"), CardDatabase.Modules.ToList());
            Check(pool.All(e => !ModuleCatalog.IsCampaignOnly(e.Module.Key)),
                "결정18 일반 풀에 캠페인 전용 모듈러 없음");
            // 결정 사안 4·13 이후 개수 밖 추가 세트 2종과 대체 세트 2종도 일반 풀에서 빠진다.
            Check(pool.Count == CardDatabase.Modules.Count - 7,
                "결정18 풀은 전체에서 캠페인 전용 3종+추가 세트 2종+대체 세트 2종 제외", pool.Count.ToString());
            var rng = new Random(20261226);
            bool randomClean = true;
            for (int i = 0; i < 200; i++)
            {
                ModuleInfo pick = ModuleCatalog.RandomPick(rng, pool, "");
                if (pick == null || ModuleCatalog.IsCampaignOnly(pick.Key)) randomClean = false;
            }
            Check(randomClean, "결정18 랜덤 선택에도 캠페인 전용 모듈러 없음");

            // ── 20. 고대 의식 45163 — 실물 시작 위협 5, 인당 아이콘 없음(고정)
            CardDef ritual = CardDatabase.Get("45163");
            Check(ritual.BaseThreat == 5 && ritual.BaseThreatFixed,
                "결정20 45163 시작 위협 고정 5",
                $"base={ritual.BaseThreat} fixed={ritual.BaseThreatFixed}");

            // ── 21. 죽음의 빛 25002 — 발키리 고유 16장 중 셋업 별도, 덱 40장에 세지 않음
            var deck = CardDatabase.DeckCards("valkyrie-aggression");
            Check(deck.Count == 40, "결정21 발키리 기본 덱 40장", deck.Count.ToString());
            Check(deck.Count(c => c == "25022") == 2, "결정21 공격의 힘 25022 2장 유지");
            Check(!deck.Contains("25002"), "결정21 죽음의 빛은 덱 entries에 없음(셋업 별도)");
            Check(DeckRules.Signature("valkyrie").Sum(e => e.Count) == 15,
                "결정21 덱에 섞이는 고유 카드 15장",
                DeckRules.Signature("valkyrie").Sum(e => e.Count).ToString());
            Check(DeckRules.IsSignatureSideboard(CardDatabase.Get("25002")),
                "결정21 죽음의 빛은 셋업 별도 카드로 분류");
            Check(DeckRules.IdentityOwner("25002") == "valkyrie",
                "결정21 죽음의 빛은 발키리 전용", DeckRules.IdentityOwner("25002") ?? "null");

            Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "valkyrie", 20261226);
            Check(g.SetAside.Count(c => c.Def != null && c.Def.Code == "25002") == 1,
                "결정21 셋업에서 죽음의 빛 1장 게임 밖에 따로 놓음",
                g.SetAside.Count(c => c.Def != null && c.Def.Code == "25002").ToString());
            Check(!g.Deck.Any(c => c.Def != null && c.Def.Code == "25002") &&
                  !g.Hand.Any(c => c.Def != null && c.Def.Code == "25002"),
                "결정21 죽음의 빛은 덱·손패에 섞이지 않음");
        }
    }
}
