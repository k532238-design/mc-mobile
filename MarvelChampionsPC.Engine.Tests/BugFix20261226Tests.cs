using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// 2026-12-26 버그 3건.
    /// 1) 에너지 배리어로 방지한 뒤 부스트 결과창이 차감 전 숫자로 뜨던 문제.
    /// 2) 덱 편집에서 성향을 이미 골랐으면 다른 성향으로 바꿀 수 없던 문제.
    /// 3) 덱 편집 검색에서 "테크" 같은 특성 검색이 안 되던 문제.
    /// </summary>
    public static partial class Program
    {
        private static void BugFix20261226(StubUi ui)
        {
            Section("버그 수정 2026-12-26 — 방지 후 결과창·성향 변경·특성 검색");

            // ── 1) 에너지 배리어 방지 후 부스트 결과창 표시 기준
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 61226);
                g.Form = Form.Hero; g.RecalcIdentity();
                g.Hand.Clear(); g.Minions.Clear();
                Card barrier = g.NewCard("05017");
                barrier.Zone = Zone.Play; barrier.Counters = 3;
                g.Play.Add(barrier);
                g.EncounterDeck.Clear();
                g.EncounterDeck.Add(g.NewCard("01100"));   // 부스트 아이콘 2, ★ 없음
                // 등록 시점 기본값 5로 지연 공개를 걸어 둔다(실제 활성화 경로와 같은 모양).
                g.DeferAttackBoost(g.Villain, 1,
                    () => g.DrawBoostCards(1, "라이노 활성화", BoostKind.Attack, 5));
                ui.BoostDetails.Clear();
                ui.Chooser = p =>
                {
                    if (p.Title == "방어 선택") return p.IndexOfTag("none");
                    int i = p.Options.FindIndex(o => o.Label.Contains("에너지 배리어"));
                    return i >= 0 ? i : -1;
                };
                int dmg0 = g.Identity.Damage;
                g.AttackPlayer(5, false, false, "라이노", true, g.Villain);
                ui.Chooser = p => 0;
                Check(barrier.Counters == 2 && g.Identity.Damage == dmg0 + 6,
                    "에너지 배리어 1점 방지 뒤 부스트 +2 — 실제 피해 6",
                    "counters=" + barrier.Counters + " dmg=" + g.Identity.Damage);
                Check(ui.BoostDetails.Count == 1 && ui.BoostDetails[0].EndsWith("|Attack|4|2"),
                    "부스트 결과창 기준은 방지 뒤 4 (4+2=6), 차감 전 5가 아니다",
                    string.Join(",", ui.BoostDetails));
            }

            // ── 1b) 간접 공격 경로도 호출 쪽 총량을 표시 기준으로 쓴다
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 61227);
                g.Hand.Clear(); g.Minions.Clear();
                g.EncounterDeck.Clear();
                g.EncounterDeck.Add(g.NewCard("01100"));   // 부스트 아이콘 2
                g.DeferAttackBoost(g.Villain, 1,
                    () => g.DrawBoostCards(1, "간접 공격", BoostKind.Attack, 99));
                ui.BoostDetails.Clear();
                int icons = g.RevealPendingAttackBoostAmount(g.Villain, 3);
                Check(icons == 2 && ui.BoostDetails.Count == 1 &&
                      ui.BoostDetails[0].EndsWith("|Attack|3|2"),
                    "간접 공격 부스트 결과창 기준은 호출 쪽 총량 3 (등록 시점 99 아님)",
                    icons + " " + string.Join(",", ui.BoostDetails));
            }

            // ── 2) 성향 변경 — 확인 필요 장수·실행·예외 유지
            {
                var deck = new DeckDefinition { Name = "테스트", HeroKey = "iron-man" };
                deck.Set("01075", 2);   // 보호
                deck.Set("01076", 1);   // 보호
                deck.Set("01083", 3);   // 공용
                Check(deck.Aspect == Faction.Protection,
                    "성향 변경 준비 — 덱 성향은 보호", deck.Aspect.ToString());
                Check(DeckRules.AspectSwitchRemoveCount(deck, Faction.Leadership) == 3,
                    "지휘 탭을 누르면 확인창 대상 — 빠지는 보호 카드 3장",
                    DeckRules.AspectSwitchRemoveCount(deck, Faction.Leadership).ToString());
                Check(DeckRules.AspectSwitchRemoveCount(deck, Faction.Protection) == 0 &&
                      DeckRules.AspectSwitchRemoveCount(deck, Faction.Basic) == 0,
                    "같은 성향·공용 탭은 확인창 없이 보기만 바뀐다");
                int removed = DeckRules.SwitchAspect(deck, Faction.Leadership);
                Check(removed == 3 && deck.Aspect == Faction.Leadership &&
                      deck.CountOf("01075") == 0 && deck.CountOf("01076") == 0 &&
                      deck.CountOf("01083") == 3,
                    "성향 변경 수락 — 보호 카드만 빠지고 공용은 남으며 성향이 지휘로 고정",
                    "removed=" + removed + " aspect=" + deck.Aspect);
                Check(DeckRules.AddBlockReason(deck, "01066") == null,
                    "성향 변경 뒤 지휘 카드를 넣을 수 있다",
                    DeckRules.AddBlockReason(deck, "01066") ?? "");
            }
            {
                // 스파이더우먼(2성향)·아담 워록(4성향)은 탭이 풀 보기일 뿐이라 확인창이 없다.
                var sw = new DeckDefinition { Name = "테스트", HeroKey = "spider-woman" };
                sw.Set("01075", 2);
                Check(DeckRules.AspectSwitchRemoveCount(sw, Faction.Leadership) == 0 &&
                      DeckRules.SwitchAspect(sw, Faction.Leadership) == 0 &&
                      sw.CountOf("01075") == 2,
                    "스파이더우먼 — 성향 탭 전환으로 카드가 빠지지 않는다");
                var adam = new DeckDefinition { Name = "테스트", HeroKey = "adam-warlock" };
                adam.Set("01075", 1);
                Check(DeckRules.AspectSwitchRemoveCount(adam, Faction.Leadership) == 0 &&
                      DeckRules.SwitchAspect(adam, Faction.Leadership) == 0 &&
                      adam.CountOf("01075") == 1,
                    "아담 워록 — 성향 탭 전환으로 카드가 빠지지 않는다");
            }

            // ── 3) 특성·키워드 검색 (한글·영문·옛 표기·본문)
            {
                CardDef barrier = CardDatabase.Get("05017");   // Item. Tech. (보호)
                Check(DeckRules.SearchMatches(barrier, "테크"),
                    "검색 \"테크\" — 특성 Tech 카드가 걸린다");
                Check(DeckRules.SearchMatches(barrier, "Tech") &&
                      DeckRules.SearchMatches(barrier, "tech"),
                    "검색 \"Tech\"/\"tech\" — 영문 특성도 걸린다");
                Check(DeckRules.SearchMatches(barrier, "기술"),
                    "검색 \"기술\" — 옛 표기 별칭도 걸린다");
                Check(DeckRules.SearchMatches(barrier, "아이템") &&
                      DeckRules.SearchMatches(barrier, "Item"),
                    "검색 \"아이템\"/\"Item\" — 다른 특성도 한/영 모두 걸린다");
                Check(!DeckRules.SearchMatches(barrier, "어벤져"),
                    "검색 \"어벤져\" — 없는 특성은 걸리지 않는다");
                CardDef surge = CardDatabase.All.Values.FirstOrDefault(d =>
                    (d.Text ?? "").Contains("쇄도") && (d.TextEn ?? "").Contains("Surge"));
                Check(surge != null && DeckRules.SearchMatches(surge, "쇄도") &&
                      DeckRules.SearchMatches(surge, "Surge"),
                    "검색 \"쇄도\"/\"Surge\" — 본문 키워드도 한/영 모두 걸린다",
                    surge == null ? "none" : surge.Code);
                // 풀 전체에서 테크 검색이 실제로 카드를 찾아내는지
                var pool = DeckRules.Pool(null);
                var koHits = pool.Where(d => DeckRules.SearchMatches(d, "테크")).ToList();
                var enHits = pool.Where(d => DeckRules.SearchMatches(d, "Tech")).ToList();
                // 영문은 본문의 tech 부분 문자열까지 걸릴 수 있어 수가 같지 않을 수 있다.
                Check(koHits.Count > 0 && koHits.All(d => enHits.Contains(d)),
                    "덱 풀 \"테크\" 검색 결과가 모두 \"Tech\" 검색에도 들어간다",
                    koHits.Count + " vs " + enHits.Count);
            }
        }
    }
}
