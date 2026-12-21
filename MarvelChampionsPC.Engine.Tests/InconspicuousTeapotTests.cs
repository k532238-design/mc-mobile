using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// 2026-12-21 제보 — 눈에 띄지 않기(04038)로 마법 찻주전자(16128)에 위협 2를 써서
    /// 격파하고 치료 선택지를 고른 뒤, 남은 위협 제거량 1을 쓸 타이밍 없이 지나감.
    /// "Remove a total of 3 threat from among schemes"는 격파될 때 효과가 끼어들어도
    /// 남은 제거량을 다른 음모에 이어서 쓸 수 있어야 한다.
    /// </summary>
    public static partial class Program
    {
        private static void InconspicuousTeapot(StubUi ui)
        {
            Section("눈에 띄지 않기(04038) — 찻주전자 격파 후 남은 제거량 1 이어서 사용");

            Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-woman");
            g.Form = Form.Hero;
            g.SideSchemes.Clear();
            g.Minions.Clear();
            g.Threat = 5;
            g.Identity.Damage = 4;

            Card teapot = g.NewCard("16128");   // 마법 찻주전자 — 격파될 때 피해 4 치료 가능
            teapot.Zone = Zone.Play;
            teapot.Threat = 2;
            g.SideSchemes.Add(teapot);

            Card card = GiveCard(g, "04038");
            ui.Prompts.Clear();
            int schemePicks = 0;
            bool firstPickCancelable = false, secondPickCancelable = true;
            ui.Chooser = p =>
            {
                // 음모 선택: 처음에는 찻주전자, 그다음에는 메인 음모.
                if (p.Mode == ChoiceMode.TargetScheme)
                {
                    schemePicks++;
                    if (schemePicks == 1) firstPickCancelable = p.Cancelable;
                    if (schemePicks == 2) secondPickCancelable = p.Cancelable;
                    for (int i = 0; i < p.Options.Count; i++)
                    {
                        Card c = p.Options[i].Tag as Card;
                        if (c == null) continue;
                        if (schemePicks == 1 && c.Def.Code == "16128") return i;
                        if (schemePicks > 1 && c == g.MainScheme) return i;
                    }
                    return 0;
                }
                // 제거량 선택: 찻주전자에 2만 쓴다.
                if (p.Title == "눈에 띄지 않기")
                {
                    for (int i = 0; i < p.Options.Count; i++)
                        if (p.Options[i].Tag is int n && n == 2) return i;
                    return 0;
                }
                // 찻주전자 치료 선택지는 사용한다. 그 외 반응은 넘어간다.
                if (p.Title == "마법 찻주전자") return 0;
                return -1;
            };
            g.PlayCard(card);

            Check(!g.SideSchemes.Contains(teapot), "찻주전자가 격파되어 플레이 영역을 떠남");
            Check(g.Identity.Damage == 0, "찻주전자 격파 치료 4 적용", "피해 " + g.Identity.Damage);
            Check(schemePicks >= 2, "격파·치료 뒤 남은 제거량 음모 선택 창이 다시 뜸",
                "음모 선택 " + schemePicks + "회");
            Check(g.Threat == 4, "남은 제거량 1을 메인 음모에 이어서 사용", "메인 위협 " + g.Threat);
            Check(firstPickCancelable, "첫 음모 선택은 취소 가능(전체 롤백)");
            Check(!secondPickCancelable, "격파 뒤 남은 제거량 선택은 취소 불가(의무)");
        }
    }
}
