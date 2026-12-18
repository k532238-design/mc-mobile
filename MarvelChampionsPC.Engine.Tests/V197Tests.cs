using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// v1.9.7 — 덱 편성 제한(헬리캐리어·어벤져스 맨션) · Wave1/Wave2 분류 · choose~ 번역 통일.
    /// (UI 항목 — 덱 빌더 화면·시나리오 선택창·연출·간접 피해 표시 — 은 verify_ui_v197.py 정적 검사로 확인한다.)
    /// </summary>
    public static partial class Program
    {
        private static void V197(StubUi ui)
        {
            Section("v1.9.7 — 비고유 카드 덱 편성 제한 (1)");

            CardDef mansion = CardDatabase.Get("01091");
            CardDef carrier = CardDatabase.Get("01092");
            Check(!mansion.Unique && !carrier.Unique, "어벤져스 맨션·헬리캐리어는 고유 카드가 아니다");
            Check(mansion.MaxOnePerPlayer && carrier.MaxOnePerPlayer, "둘 다 플레이어당 1장(인쇄 문구)은 유지");
            Check(DeckRules.LimitOf("01091") == 3, "어벤져스 맨션은 덱에 3장까지", DeckRules.LimitOf("01091").ToString());
            Check(DeckRules.LimitOf("01092") == 3, "헬리캐리어는 덱에 3장까지", DeckRules.LimitOf("01092").ToString());

            var deck = new DeckDefinition { HeroKey = "spider-man" };
            Check(DeckRules.AddBlockReason(deck, "01092") == null, "헬리캐리어 1장째 편성 가능");
            deck.Set("01092", 1);
            Check(DeckRules.AddBlockReason(deck, "01092") == null, "헬리캐리어 2장째 편성 가능");
            deck.Set("01092", 2);
            Check(DeckRules.AddBlockReason(deck, "01092") == null, "헬리캐리어 3장째 편성 가능");
            deck.Set("01092", 3);
            Check(DeckRules.AddBlockReason(deck, "01092") != null, "헬리캐리어 4장째는 막힌다");

            // 다른 비고유 카드에 1장 제한이 잘못 걸려 있지 않은지 전수 점검 —
            // 덱 제한 1장인 비고유 카드는 자원 카드(01088 계열)와 영웅 고유 15장뿐이어야 한다.
            var wrong = new List<string>();
            foreach (CardDef d in CardDatabase.All.Values)
            {
                if (d.Unique) continue;
                if (d.Kind != CardType.Ally && d.Kind != CardType.Event && d.Kind != CardType.Upgrade &&
                    d.Kind != CardType.Support && d.Kind != CardType.Resource) continue;
                if (d.Faction == Faction.Hero) continue;      // 영웅 고유 15장은 영웅 덱에 정해진 장수로 들어간다
                // 캠페인·조우 카드와 연결 카드는 덱에 편성하는 카드가 아니라 1장 제한이 잘못 걸린 게 아니다.
                if (d.Faction == Faction.Campaign || d.Faction == Faction.Encounter || d.Linked) continue;
                if (DeckRules.LimitOf(d) != 1) continue;
                // v3.9 — 인쇄 문구가 "Max 1 per deck"(덱마다 최대 1장)이면 1장 제한이 맞다(그림자와 강철 32021·32050).
                if ((d.TextEn ?? "").IndexOf("Max 1 per deck", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                // Wave 11 — 시작(Starting) 업그레이드(타고난 시리즈)는 덱마다 1장 제한이 맞다.
                if ((d.TextEn ?? "").StartsWith("Starting", StringComparison.Ordinal)) continue;
                if (CardDatabase.Canonical(d.Code) != d.Code) continue;   // 재판 통합 카드
                if (d.Kind == CardType.Resource) continue;    // 기본 자원 카드는 플레이어당 1장
                wrong.Add(d.Code + " " + d.Ko);
            }
            Check(wrong.Count == 0, "비고유 카드의 잘못된 1장 제한 0건", string.Join(", ", wrong.Take(6)));

            Section("v1.9.7 — 덱 빌더 Wave1 / Wave2 분류 (4)");

            Check(DeckRules.WaveOf("01092") == 1, "헬리캐리어(코어) = Wave 1");
            Check(DeckRules.WaveOf("10001a") == 1, "헐크 영웅(10) = Wave 1");
            Check(DeckRules.WaveOf("03024") == 1, "어벤져스 타워(캡틴 아메리카) = Wave 1");
            Check(DeckRules.WaveOf("07001") == 1, "렉킹 크루 = Wave 1");
            Check(DeckRules.WaveOf("04001a") == 2, "호크아이(레드 스컬) = Wave 2");
            Check(DeckRules.WaveOf("04031a") == 2, "스파이더우먼(레드 스컬) = Wave 2");
            Check(DeckRules.WaveOf("11001") == 2, "캉 = Wave 2");
            Check(DeckRules.WaveOf("12001a") == 2, "앤트맨 = Wave 2");
            Check(DeckRules.WaveOf("13001a") == 2, "와스프 = Wave 2");
            Check(DeckRules.WaveOf("14001a") == 2, "퀵실버 = Wave 2");
            Check(DeckRules.WaveOf("15001a") == 2, "스칼렛 위치 = Wave 2");
            Check(DeckRules.WaveOf("16001a") == 3, "그루트 = Wave 3");
            Check(DeckRules.WaveOf("17001a") == 3, "스타로드 = Wave 3");
            Check(DeckRules.WaveOf("20001a") == 3, "베놈 = Wave 3");
            Check(DeckRules.WaveOf("16058") == 3, "드랭 = Wave 3");

            // 팩 단위로 섞이지 않는지 — 한 세트 안에서 Wave 가 갈리면 분류가 틀린 것이다.
            var mixed = CardDatabase.All.Values
                .Where(d => !string.IsNullOrEmpty(d.Set))
                .GroupBy(d => d.Set)
                .Where(g => g.Select(d => DeckRules.WaveOf(d)).Distinct().Count() > 1)
                .Select(g => g.Key)
                .ToList();
            Check(mixed.Count == 0, "한 카드팩 안에서 Wave 가 섞이지 않는다", string.Join(", ", mixed.Take(6)));

            int[] w = new int[12];
            foreach (var d in CardDatabase.All.Values) { int wv = DeckRules.WaveOf(d); if (wv >= 1 && wv <= 11) w[wv]++; }
            Check(w.Skip(1).Sum() == CardDatabase.All.Count, "모든 카드가 Wave 1~11 중 하나로 분류된다", string.Join("/", w.Skip(1)));
            Check(w.Skip(1).All(n => n > 0), "Wave 1~11 모두 카드가 있다", string.Join("/", w.Skip(1)));

            Section("v1.9.7 — choose~ 번역 통일 (14)");

            var stillChoose = CardDatabase.All.Values
                .Where(d => (d.Text ?? "").Contains("고릅니다") || (d.BoostText ?? "").Contains("고릅니다"))
                .Select(d => d.Code + " " + d.Ko)
                .ToList();
            Check(stillChoose.Count == 0, "카드 본문에 '~고릅니다' 0건", string.Join(", ", stillChoose.Take(6)));

            var stillOneOf = CardDatabase.All.Values
                .Where(d => (d.Text ?? "").Contains("다음 중 하나를 선택") || (d.Text ?? "").Contains("하나를 고릅니다")
                         || (d.Text ?? "").Contains("것을 고르") || (d.Text ?? "").Contains("중 하나를 고르"))
                .Select(d => d.Code + " " + d.Ko)
                .ToList();
            Check(stillOneOf.Count == 0, "'다음 중 하나를 선택/고르' 0건", string.Join(", ", stillOneOf.Take(6)));

            Check(CardDatabase.Get("01110").Text.Contains("피해 2점을 받거나 메인 음모에 위협 1을 놓습니다."),
                "하이드라 폭파병: '~하거나 ~합니다'로 번역", CardDatabase.Get("01110").Text);
            Check(CardDatabase.Get("11001").Text.Contains("메인 음모에 위협 1을 놓거나 이번 공격에 캉이 공격 +2를 얻습니다."),
                "캉 (I) 강제 난입: '~하거나 ~합니다'로 번역", CardDatabase.Get("11001").Text);
            Check(CardDatabase.Get("01084").Text.Contains("음모 하나에서 위협 2를 제거하거나, 카드 3장을 뽑거나, 적 하나에게 피해 4점을 줍니다."),
                "닉 퓨리: 선택지 나열형으로 번역", CardDatabase.Get("01084").Text);
            Check(CardDatabase.Get("01155").Text.Contains("티찰라를 소진 → 국무를 게임에서 제거하거나"),
                "의무 카드(국무): '~하거나'로 번역", CardDatabase.Get("01155").Text);
            Check(!CardDatabase.Get("01155").Text.Contains("•"), "의무 카드의 글머리표 목록이 사라졌다", CardDatabase.Get("01155").Text);

            Section("v1.9.7 — 간접 피해 배분 규칙 (13)");

            var g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "hawkeye");
            g.Form = Form.AlterEgo;
            g.Play.Clear();
            int before = g.Identity.Damage;
            var prompts = new List<ChoicePrompt>();
            ui.Chooser = p => { prompts.Add(p); return 0; };
            g.AssignDamage(3, "간접");
            Check(prompts.Count == 3, "3점이면 선택 창 3번(재확인 없음)", prompts.Count.ToString());
            Check(prompts.All(p => !p.Cancelable && p.CancelLabel == null), "간접 피해 배분에는 취소 버튼이 없다");
            Check(prompts[0].Message.StartsWith("0/3") && prompts[2].Message.StartsWith("2/3"),
                "진행률이 0/3 → 2/3 로 올라간다", string.Join(" | ", prompts.Select(p => p.Message)));
            Check(g.Identity.Damage == before + 3, "마지막 배분에서 바로 적용", (g.Identity.Damage - before).ToString());
        }
    }
}
