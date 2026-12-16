using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// 자원 비용 수동 선택(2026-12-15 오상님 지시).
    /// 약화(11018) 일상 행동: 손패에 육체 1장+만능 1장이면 육체가 후보 1장뿐이라
    /// 전에는 선택 창 없이 자동으로 버려졌다. 후보가 1장뿐이어도 선택 창을 띄워
    /// 취소할 수 있어야 한다. W72 자원 소비 헬퍼도 결제 창(Ui.Pay)을 거친다.
    /// </summary>
    public static partial class Program
    {
        private static void ManualResourcePayment(StubUi ui)
        {
            Section("자원 비용 수동 선택 — 약화(11018) 후보 1장도 선택 창");

            Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.Form = Form.AlterEgo;
            g.Play.Clear(); g.Hand.Clear(); g.Minions.Clear(); g.SideSchemes.Clear();
            Card obl = g.NewCard("11018");   // 약화
            obl.Zone = Zone.Play;
            g.Play.Add(obl);
            Card phys = g.NewCard("01054");  // 어퍼컷 [physical]
            phys.Zone = Zone.Hand;
            g.Hand.Add(phys);
            Card wild = g.NewCard("01055");  // 공격의 힘 [wild]
            wild.Zone = Zone.Hand;
            g.Hand.Add(wild);

            // 선택 창에서 취소하면 아무것도 버리지 않고 의무도 남는다
            int promptsBefore = ui.Prompts.Count;
            ui.Chooser = p => -1;
            g.ActivateCard(obl);
            Check(ui.Prompts.Count > promptsBefore, "후보 1장뿐이어도 버릴 카드 선택 창이 뜬다");
            Check(g.Hand.Contains(phys) && g.Hand.Contains(wild), "취소하면 육체·만능 모두 손패에 남는다");
            Check(g.Play.Any(c => c.Def.Code == "11018"), "취소하면 약화 의무가 남는다");

            // 직접 고르면 그 카드만 버리고 의무가 해제된다
            ui.Chooser = p => 0;
            g.ActivateCard(obl);
            Check(g.Discard.Any(c => c.Def.Code == "01054"), "고른 육체 카드가 버려진다");
            Check(g.Hand.Contains(wild), "만능 카드는 손패에 남는다");
            Check(!g.Play.Any(c => c.Def.Code == "11018"), "약화 의무가 해제된다");

            // W72 자원 소비는 결제 창을 거친다(자동 버림 아님)
            int paysBefore = ui.Pays.Count;
            bool paid = g.W72SpendAnyResource("수동 선택 테스트");
            Check(paid && ui.Pays.Count > paysBefore, "W72SpendAnyResource가 결제 창(Ui.Pay)을 거친다");

            // 결제 취소 시 자원 소비 실패로 돌아온다
            ui.PayOverride = r => new PaymentResult { Cancelled = true };
            bool cancelled = g.W72SpendMental(1, "수동 선택 테스트");
            ui.PayOverride = null;
            Check(!cancelled, "결제 창에서 취소하면 자원 소비가 실패한다");
        }
    }
}
