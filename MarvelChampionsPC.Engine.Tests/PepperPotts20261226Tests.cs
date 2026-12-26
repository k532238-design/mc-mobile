using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// 2026-12-26 페퍼 포츠(01033) 자원 생성 보고.
    /// 메이크 더 콜(01071) 효과 안에서 동료 비용을 지불할 때, 해결 중인
    /// 메이크 더 콜 카드(정신 1)가 버린 더미 맨 위를 덮어 원래 맨 위의
    /// 2자원 카드 대신 1개만 생성되던 문제. 해결 중인 이벤트는 건너뛰고
    /// 그 아래 카드를 맨 위로 봐야 한다.
    /// </summary>
    public static partial class Program
    {
        private static void PepperPotts20261226(StubUi ui)
        {
            Section("페퍼 포츠 맨 위 자원 (2026-12-26)");

            Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "iron-man", 61228);
            g.Form = Form.Hero; g.RecalcIdentity();
            Card pepper = g.NewCard("01033");
            pepper.Zone = Zone.Play;
            g.Play.Add(pepper);
            g.Discard.Clear();
            Card ally = g.NewCard("01075");          // 불러올 동료(아래쪽)
            ally.Zone = Zone.Discard;
            g.Discard.Add(ally);
            Card energy = g.NewCard("01088");        // 에너지 — 에너지 자원 2개, 맨 위
            energy.Zone = Zone.Discard;
            g.Discard.Add(energy);

            // 평소 결제: 맨 위 에너지 카드의 아이콘 개수만큼 생성된다.
            List<ResourceOption> opts = g.BuildPaymentOptions(null)
                .Where(o => o.Source == "pepper").ToList();
            Check(opts.Count == 1 && opts[0].Type == "energy" && opts[0].Value == 2,
                "페퍼 포츠 — 맨 위 2자원 카드면 옵션 값 2");
            Check(opts.Count == 1 && opts[0].Label.Contains("에너지 에너지"),
                "페퍼 포츠 — 라벨도 자원 2개로 표시된다");

            // 메이크 더 콜 해결 중: 엔진이 해결 전에 버린 더미 맨 위에 올려 둔
            // 메이크 더 콜(정신 1)을 건너뛰고 그 아래 에너지 카드를 본다.
            Card call = g.NewCard("01071");
            call.Zone = Zone.Discard;
            g.Discard.Add(call);
            g.ResolvingEventCard = call;
            opts = g.BuildPaymentOptions(null).Where(o => o.Source == "pepper").ToList();
            Check(opts.Count == 1 && opts[0].Type == "energy" && opts[0].Value == 2,
                "페퍼 포츠 — 메이크 더 콜 해결 중에도 원래 맨 위 2자원을 생성한다");
            Check(opts.Sum(o => o.Value) == 2,
                "페퍼 포츠 — 결제 합계 판정도 2로 센다");
            g.ResolvingEventCard = null;

            // 해결이 끝난 뒤에는 메이크 더 콜이 진짜 맨 위라 정신 1을 생성한다.
            opts = g.BuildPaymentOptions(null).Where(o => o.Source == "pepper").ToList();
            Check(opts.Count == 1 && opts[0].Type == "mental" && opts[0].Value == 1,
                "페퍼 포츠 — 해결 후에는 맨 위 메이크 더 콜의 정신 1을 생성한다");
        }
    }
}
