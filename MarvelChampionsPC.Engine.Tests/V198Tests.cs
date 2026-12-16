using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// v1.9.8 — 야간 간호사(카운터 소진) · 하수인 공격 뒤 매트 소실 버그의 엔진 쪽 회귀 테스트.
    ///
    /// 두 제보(① 야간 간호사 사용 직후 ② 하이드라 폭파병이 나온 라운드의 플레이어 페이즈 진입 직후)
    /// 는 모두 (a) 카운터 2개 이상 카드가 플레이 영역에 있고 (b) 갱신이 한 번 실패하면
    ///   PlayDestroyed 가 '화면에 없는 카드 = 사라진 카드'로 오해해 보드·손패를 전부 날려 버린 것이
    ///   원인이었다(UI 는 CardView.Token 의 재부모화 예외 → Refresh 구역 실패 → 전체 버리기 연출).
    ///
    /// 엔진은 그 순간에도 보드 상태(Play·Minions·Villain·MainScheme)를 그대로 유지해야 한다 —
    /// 이 테스트가 그 계약을 고정한다. (UI 쪽 수정은 verify_ui_v198.py 정적 검사 + build_check.sh 컴파일로 확인)
    /// </summary>
    public static partial class Program
    {
        private static void V198(StubUi ui)
        {
            Section("v1.9.8 — 야간 간호사(09019) 사용과 카운터 소진 (1)");

            CardDef nurseDef = CardDatabase.Get("09019");
            Check(nurseDef.DefaultCounters == 3, "야간 간호사는 의료 카운터 3개로 들어온다", nurseDef.DefaultCounters.ToString());

            var g = NewGame(ui);
            g.Form = Form.Hero;   // 전수 재검사 — 09019는 "a hero"를 치료한다
            Card nurse = g.NewCard("09019");
            nurse.Zone = Zone.Play;
            nurse.Counters = 3;
            g.Play.Add(nurse);
            int playBefore = g.Play.Count;
            g.Identity.Damage = 2;
            g.Identity.Status |= Status.Stunned;

            ui.Chooser = p => p.Title == "야간 간호사" ? 0 : 0;
            g.ActivateCard(nurse);

            Check(nurse.Counters == 2, "사용하면 의료 카운터가 3 → 2", nurse.Counters.ToString());
            Check(nurse.Exhausted, "사용한 야간 간호사는 소진된다");
            Check(g.Identity.Damage == 1, "피해 1점을 치료한다", g.Identity.Damage.ToString());
            Check((g.Identity.Status & Status.Stunned) == 0, "기절 상태 카드를 버린다", g.Identity.Status.ToString());
            Check(g.Play.Contains(nurse), "카운터가 남아 있으면 플레이 영역에 그대로 있다");
            Check(g.Play.Count == playBefore, "플레이 영역의 다른 카드는 사라지지 않는다", g.Play.Count + "/" + playBefore);

            // 카운터를 끝까지 써서 0 이 되면 그때만 버려진다 — 그 순간에도 나머지 플레이 영역은 그대로다.
            nurse.Exhausted = false;
            g.ActivateCard(nurse);                       // 2 → 1
            Check(nurse.Counters == 1 && g.Play.Contains(nurse), "카운터 1개 남으면 아직 플레이 영역", nurse.Counters.ToString());
            nurse.Exhausted = false;
            g.ActivateCard(nurse);                       // 1 → 0 → 버림
            Check(nurse.Counters == 0, "마지막 카운터까지 사용하면 0", nurse.Counters.ToString());
            Check(!g.Play.Contains(nurse), "카운터가 0 이 되면 그 카드만 플레이 영역을 떠난다");
            Check(nurse.Zone == Zone.Discard, "버린 카드 더미로 간다", nurse.Zone.ToString());
            Check(g.Identity != null && g.Villain != null && g.MainScheme != null, "보드의 영웅·빌런·메인 음모는 그대로 있다");

            Section("v1.9.8 — 카운터 2개 이상 카드가 플레이 영역에 있어도 보드가 유지된다 (2)");

            // UI 는 플레이 영역 카드의 카운터를 '토큰 + 개수'(2개 이상이면 숫자 배지)로 그린다.
            // 그 배지 경로가 예외를 내면 보드·손패가 통째로 날아갔으므로, 카운터가 2개 이상인 카드를
            // 실제로 플레이 영역에 놓고 갱신 경로(NormalizeOffFieldCards)를 돌려 엔진 상태가 유지되는지 고정한다.
            var many = CardDatabase.All.Values
                .Where(d => d.DefaultCounters >= 2)
                .Select(d => d.Code)
                .OrderBy(c => c)
                .ToList();
            Check(many.Count >= 8, "카운터 2개 이상으로 들어오는 카드가 여러 장 있다", string.Join(", ", many.Take(8)) + " …");

            var g2 = NewGame(ui);
            var put = new List<Card>();
            foreach (string code in many)
            {
                Card c = g2.NewCard(code);
                c.Zone = Zone.Play;
                g2.Play.Add(c);
                put.Add(c);
            }
            int before2 = g2.Play.Count;
            g2.NormalizeOffFieldCards();
            int stillBadge = put.Count(c => c.Counters >= 2 && c.Zone == Zone.Play);
            // 갱신 안전망은 '필드를 벗어난' 카드(손패·덱·버린 더미 등)의 낡은 카운터만 지운다 —
            // 플레이 영역 카드의 카운터는 그대로 두어야 UI 가 배지를 그린다.
            Check(put.All(c => c.Counters >= 2), "플레이 영역 카운터는 갱신 안전망이 건드리지 않는다",
                string.Join(",", put.Where(c => c.Counters < 2).Select(c => c.Def.Code)));
            Check(g2.Hand.All(c => c.Counters == 0), "손패 카드의 낡은 카운터는 초기화된다(필드 밖)",
                string.Join(",", g2.Hand.Where(c => c.Counters != 0).Select(c => c.Def.Code)));
            Check(g2.Play.Count == before2, "보드 카드 수가 유지된다", g2.Play.Count + "/" + before2);

            Section("v1.9.8 — 하수인 공격·격파 뒤에도 보드 상태 유지 (3)");

            var g3 = NewSetup(ui, "klaw", Difficulty.Normal, "standard", "spider-man", 99);
            g3.FlipForm();
            Card bomb = g3.NewCard("01110");       // 하이드라 폭파병
            bomb.Zone = Zone.Play;
            bomb.MaxHp = bomb.Def.Hp;
            g3.Minions.Add(bomb);

            int play3 = g3.Play.Count;
            string villainCode = g3.Villain != null ? g3.Villain.Def.Code : "null";
            string schemeCode = g3.MainScheme != null ? g3.MainScheme.Def.Code : "null";

            // 하수인 공격 → 그대로 맞아 피해를 받는 흐름(방어 창은 '그냥 맞기'로 응답)
            ui.Chooser = p =>
            {
                if (p.Mode == ChoiceMode.Defense) return p.IndexOfTag("none") >= 0 ? p.IndexOfTag("none") : 0;
                return 0;
            };
            bool threw = false;
            try { g3.MinionAttack(bomb); }
            catch (Exception ex) { threw = true; Console.WriteLine("    (예외) " + ex.Message); }
            Check(!threw, "하수인 공격이 예외 없이 끝난다");
            Check(g3.Play.Count == play3, "공격 뒤에도 플레이 영역 카드 수가 그대로", g3.Play.Count + "/" + play3);
            Check(g3.Villain != null && g3.Villain.Def.Code == villainCode, "빌런 카드가 그대로", villainCode);
            Check(g3.MainScheme != null && g3.MainScheme.Def.Code == schemeCode, "메인 음모가 그대로", schemeCode);
            Check(g3.Minions.Contains(bomb), "맞히기만 한 하수인은 살아서 보드에 남는다", bomb.Damage + "/" + bomb.MaxHp);

            // 보복으로 하수인이 격파되는 흐름 — 그 하수인만 빠지고 나머지 보드는 그대로여야 한다.
            var g4 = NewSetup(ui, "klaw", Difficulty.Normal, "standard", "spider-man", 98);
            g4.FlipForm();
            Card bomb4 = g4.NewCard("01110");
            bomb4.Zone = Zone.Play;
            bomb4.MaxHp = bomb4.Def.Hp;
            bomb4.Damage = bomb4.MaxHp - 1;        // 보복 1점이면 격파
            g4.Minions.Add(bomb4);
            Card ally = g4.NewCard("01006");       // 아무 동료 한 장(보드에 남는지 확인용)
            ally.Zone = Zone.Play;
            ally.MaxHp = ally.Def.Hp;
            g4.Play.Add(ally);
            int play4 = g4.Play.Count;
            string villain4 = g4.Villain != null ? g4.Villain.Def.Code : "null";

            // 히어로 보복 1 (방어하지 않은 공격에 보복이 발동하는 경로)
            g4.Identity.TempDef = 0;
            threw = false;
            try
            {
                // 테스트 환경에는 보복을 주는 카드가 없으므로 직접 상태를 만들 수 없어,
                // 격파 경로(DealDamage)만 재현해 보드 유지 계약을 확인한다.
                g4.DealDamage(bomb4, 1, false, "보복");
            }
            catch (Exception ex) { threw = true; Console.WriteLine("    (예외) " + ex.Message); }
            Check(!threw, "하수인 격파 처리가 예외 없이 끝난다");
            Check(!g4.Minions.Contains(bomb4), "격파된 하수인만 하수인 칸에서 빠진다");
            Check(g4.Play.Count == play4, "격파 뒤에도 플레이 영역 카드 수가 그대로", g4.Play.Count + "/" + play4);
            Check(g4.Villain != null && g4.Villain.Def.Code == villain4, "격파 뒤에도 빌런 카드가 그대로", villain4);
            Check(g4.MainScheme != null, "격파 뒤에도 메인 음모가 그대로");

            Section("v1.9.8 — 조우 카드가 유발한 하수인 공격의 FocusCard (4)");

            // v1.9.7 은 '선택 창이 떠 있는 동안' FocusCard 를 왼쪽 위에 남겼다.
            // 배반 카드가 유발한 즉시 공격(하이드라 만세!·꼬리 휘두르기 등)에서는 그 배반 카드가
            // FocusCard 로 남은 채 방어 창이 열린다 — UI 가 이때 카드를 그리지 않도록 고쳤고(v1.9.8),
            // 엔진은 그 상태(FocusCard != null)를 그대로 노출한다는 것을 고정한다.
            var g5 = NewSetup(ui, "klaw", Difficulty.Normal, "standard", "spider-man", 97);
            g5.FlipForm();
            Card minion5 = g5.NewCard("01110");
            minion5.Zone = Zone.Play;
            minion5.MaxHp = minion5.Def.Hp;
            g5.Minions.Add(minion5);

            string focusDuringDefense = "없음";
            ui.Chooser = p =>
            {
                if (p.Mode == ChoiceMode.Defense) focusDuringDefense = g5.FocusCard != null ? g5.FocusCard.Def.Code : "null";
                if (p.Mode == ChoiceMode.Defense) return p.IndexOfTag("none") >= 0 ? p.IndexOfTag("none") : 0;
                return 0;
            };
            g5.MinionAttack(minion5);
            Check(focusDuringDefense == "null", "빌런 단계의 하수인 공격에는 남는 FocusCard 가 없다", focusDuringDefense);

            // 배반 카드를 필드에 남긴 채(FocusCard) 즉시 공격이 일어나는 상황
            Card treachery = g5.NewCard("03030");      // 하이드라 만세! (히드라 하수인 즉시 공격)
            g5.PushFocus(treachery);
            minion5.Exhausted = false;
            minion5.Damage = 0;
            focusDuringDefense = "없음";
            g5.MinionAttack(minion5);
            Check(focusDuringDefense == "03030",
                "조우 카드가 유발한 공격의 방어 창에서는 그 카드가 FocusCard 로 남는다(UI 가 숨긴다)",
                focusDuringDefense);
            g5.PopFocus(treachery);
            Check(g5.FocusCard == null, "효과가 끝나면 FocusCard 가 비워진다");
        }
    }
}
