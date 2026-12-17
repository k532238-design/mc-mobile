using System;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// UX 2차 지시서 섹션 5 — 데이터 & 룰 버그 전수 점검 회귀 테스트.
    /// 1) &lt;alter&gt;/&lt;hero&gt; 래퍼 태그가 한글 text 에 남아 있지 않다(모바일 날것 노출 방지).
    /// 2) 거미줄 날아차기(비용 3) + 헬리캐리어(-1) = 2. 결제 요청 Cost 에 할인이 이미 반영돼 있고
    ///    Discount 는 0이라 UI 가 한 번 더 빼는 이중 할인이 생기지 않는다.
    /// 3) 비용 감소 전수 점검에서 찾은 누적/복원 오류(어벤져스 타워 덮어쓰기, 팀 빌딩 훈련 보너스 부활).
    /// </summary>
    public static partial class Program
    {
        private static void Ux2Section5(StubUi ui)
        {
            Section("UX 2차 섹션 5 — <alter>/<hero> 태그 제거");
            int tagged = CardDatabase.All.Values.Count(d =>
                d.Text != null && (d.Text.Contains("<alter>") || d.Text.Contains("<hero>")));
            Check(tagged == 0, "한글 text 에 <alter>/<hero> 태그가 남은 카드가 없다", tagged + "장");
            string swing = CardDatabase.Get("01106").Text ?? "";
            Check(swing.StartsWith("<b>공개될 때 (일상)</b>:") && swing.Contains("\n<b>공개될 때 (히어로)</b>:"),
                "01106 표기가 다른 배반 카드 관례(머리말+줄바꿈)와 같다", swing);
            Check(CardText.Clean("<alter><b>공개될 때 (일상)</b>: x</alter>\n<hero>y</hero>")
                    == "<b>공개될 때 (일상)</b>: x\ny",
                "CardText.Clean 이 재생성된 래퍼 태그도 걷어 낸다");

            Section("UX 2차 섹션 5 — 거미줄 날아차기 + 헬리캐리어 = 2코스트");
            Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.Form = Form.Hero;
            g.Minions.Clear();
            PutPlay(g, "01092");                       // 헬리캐리어
            Card heli = g.Play.First(c => c.Def.Code == "01092");
            ui.Chooser = p => 0;
            g.ActivateCard(heli);
            Check(g.HelicarrierBonus == 1, "헬리캐리어 발동으로 다음 카드 비용 -1 보너스 1",
                "bonus=" + g.HelicarrierBonus);
            Check(g.ComputeCost(CardDatabase.Get("01005")) == 2,
                "거미줄 날아차기(3) 계산 비용은 2", "cost=" + g.ComputeCost(CardDatabase.Get("01005")));

            Card kick = GiveCard(g, "01005");
            ui.Pays.Clear();
            g.PlayCard(kick);
            PaymentRequest pay = ui.Pays.FirstOrDefault(r => r.Title != null && r.Title.Contains("플레이"));
            Check(pay != null && pay.Cost == 2, "결제 요청 Cost 가 최종 비용 2다",
                pay == null ? "결제 창 없음" : "Cost=" + pay.Cost);
            Check(pay != null && pay.Discount == 0,
                "결제 요청 Discount 는 0이다(UI 가 또 빼면 이중 할인)",
                pay == null ? "결제 창 없음" : "Discount=" + pay.Discount);
            Check(pay != null && pay.DiscountInfo == 1, "표시 전용 DiscountInfo 에 할인액 1이 실린다",
                pay == null ? "결제 창 없음" : "DiscountInfo=" + pay.DiscountInfo);
            // GiveCard 의 자원 카드(01088)는 [energy] 2개짜리라 장수가 아니라 지불 총액으로 본다.
            Check(!g.Hand.Contains(kick) && g.Villain.Damage == 8,
                "거미줄 날아차기가 실제로 플레이돼 피해 8을 줬다", "피해=" + g.Villain.Damage);
            Check(g.HelicarrierBonus == 0, "플레이 후 헬리캐리어 보너스가 소모됐다",
                "bonus=" + g.HelicarrierBonus);
            Check(g.ComputeCost(CardDatabase.Get("01005")) == 3,
                "다음 거미줄 날아차기는 원래 비용 3으로 돌아온다");

            Section("UX 2차 섹션 5 — 헬리캐리어 보너스 누적(준비 후 재사용)");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.Form = Form.Hero;
            PutPlay(g, "01092");
            heli = g.Play.First(c => c.Def.Code == "01092");
            ui.Chooser = p => 0;
            g.ActivateCard(heli);
            heli.Exhausted = false;                     // 준비 효과로 다시 쓸 수 있게 됐다고 가정
            g.ActivateCard(heli);
            Check(g.HelicarrierBonus == 2, "헬리캐리어 두 번 발동하면 보너스가 누적된다",
                "bonus=" + g.HelicarrierBonus);
            Check(g.ComputeCost(CardDatabase.Get("01005")) == 1,
                "누적 -2면 거미줄 날아차기 비용 1");

            Section("UX 2차 섹션 5 — 어벤져스 타워(03024) 할인 누적");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.Form = Form.Hero;
            PutPlay(g, "03024");
            Card tower = g.Play.First(c => c.Def.Code == "03024");
            ui.Chooser = p => 0;
            g.ActivateCard(tower);
            tower.Exhausted = false;
            g.ActivateCard(tower);
            Check(g.AvengerAllyDiscount == 2,
                "어벤져스 타워 재사용 시 할인이 덮어써지지 않고 누적된다",
                "discount=" + g.AvengerAllyDiscount);

            Section("UX 2차 섹션 5 — 팀 빌딩 훈련이 기존 헬리캐리어 보너스를 되살리지 않는다");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.Form = Form.Hero;
            g.Minions.Clear();
            PutPlay(g, "12024");                       // 팀 빌딩 훈련
            Card training = g.Play.First(c => c.Def.Code == "12024");
            // 히어로와 특성([[어벤져]])을 공유하는 동료를 손패에 둔다.
            CardDef allyDef = CardDatabase.All.Values.FirstOrDefault(d =>
                d.Kind == CardType.Ally && d.Cost >= 3 &&
                (d.Traits ?? "").IndexOf("Avenger", StringComparison.OrdinalIgnoreCase) >= 0);
            Check(allyDef != null, "테스트용 [[어벤져]] 동료가 데이터에 있다");
            if (allyDef != null)
            {
                foreach (Card c in g.Hand.ToList()) g.DiscardFromHand(c);
                Card ally = g.NewCard(allyDef.Code);
                ally.Zone = Zone.Hand;
                g.Hand.Add(ally);
                for (int i = 0; i < 8; i++)
                {
                    Card res = g.NewCard("01088");
                    res.Zone = Zone.Hand;
                    g.Hand.Add(res);
                }
                g.HelicarrierBonus = 1;                // 이미 걸린 헬리캐리어 할인
                ui.Chooser = p => 0;
                ui.Pays.Clear();
                g.ActivateCard(training);
                Check(!g.Hand.Contains(ally), "팀 빌딩 훈련으로 동료를 플레이했다");
                PaymentRequest allyPay = ui.Pays.FirstOrDefault(r => r.Title != null && r.Title.Contains("플레이"));
                Check(allyPay != null && allyPay.Cost == allyDef.Cost - 2,
                    "동료 비용에 헬리캐리어 -1과 팀 빌딩 훈련 -1이 한 번씩만 적용됐다",
                    allyPay == null ? "결제 창 없음" : "Cost=" + allyPay.Cost + ", 정가=" + allyDef.Cost);
                Check(g.HelicarrierBonus == 0,
                    "플레이 후 기존 헬리캐리어 보너스가 되살아나지 않는다(다음 카드 이중 할인 방지)",
                    "bonus=" + g.HelicarrierBonus);
            }
        }
    }
}
