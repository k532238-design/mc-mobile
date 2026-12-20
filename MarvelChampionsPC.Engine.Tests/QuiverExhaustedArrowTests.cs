using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// 2026-12-19 — 호크아이의 화살통(04003) 소진 시 밑 화살 사용 막힘 보고.
    /// 장착된 [[화살]]을 "손에 있는 것처럼 플레이"하는 것은 화살통을 소진하는
    /// 행동이 아니므로, 소진 중에도 쓸 수 있어야 한다. 원인은 AbilityBlockReason의
    /// 공용 소진 비용 검사가 화살통 전체 클릭을 막던 것(핸들러 ActivateQuiver는
    /// 이미 소진 중 장착 화살 플레이를 허용하고 있었다). 같은 구조인
    /// 조지 스테이시(27007) 장착 이벤트 사용도 함께 고정한다.
    /// </summary>
    public static partial class Program
    {
        private static void QuiverExhaustedArrow(StubUi ui)
        {
            Section("호크아이 화살통 소진 중 장착 화살 플레이 (2026-12-19)");
            ui.MultiChooser = null;
            ui.PayOverride = null;

            // ① 소진된 화살통 + 장착 화살 → 클릭이 열리고, 화살을 실제로 플레이한다.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "hawkeye");
                g.Form = Form.Hero;
                Card bow = g.NewCard("04002"); bow.Zone = Zone.Play; g.Play.Add(bow);
                Card quiver = g.NewCard("04003"); quiver.Zone = Zone.Play; quiver.Exhausted = true; g.Play.Add(quiver);
                Card arrow = g.NewCard("04009");   // 비브라늄 화살 — 비용 2, 피해 6
                arrow.Zone = Zone.Play; arrow.Host = quiver; quiver.Attachments.Add(arrow);
                foreach (Card c in g.Hand.ToList()) g.DiscardFromHand(c);
                for (int i = 0; i < 2; i++)
                {
                    Card pay = g.NewCard("01083");
                    pay.Zone = Zone.Hand;
                    g.Hand.Add(pay);
                }
                ui.Prompts.Clear();
                ui.Chooser = p => p.Mode == ChoiceMode.TargetEnemy
                    ? p.Options.FindIndex(o => ReferenceEquals(o.Tag, g.Villain)) : 0;

                Check(g.AbilityBlockReason(quiver) == null,
                    "소진된 화살통에 장착 화살이 있으면 발동이 막히지 않는다");
                int villainDamage = g.Villain.Damage;
                g.ActivateCard(quiver);
                ChoicePrompt prompt = ui.Prompts.FirstOrDefault(p => p.Title == "호크아이의 화살통");
                Check(prompt != null && prompt.Options.Count == 2 &&
                      prompt.Options[0].Enabled && !prompt.Options[1].Enabled,
                    "선택 창에서 장착 화살 플레이만 활성, 화살 찾기는 비활성");
                Check(quiver.Attachments.Count == 0 && g.Discard.Contains(arrow),
                    "소진 중에도 장착 화살을 플레이해 버린 더미로 간다");
                Check(g.Villain.Damage == villainDamage + 6,
                    "비브라늄 화살 피해 6이 들어간다", g.Villain.Damage.ToString());
                Check(quiver.Exhausted, "화살 플레이로 화살통이 준비되지는 않는다");
            }

            // ② 소진됐고 장착 화살도 없으면 종전대로 막힌다.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "hawkeye");
                g.Form = Form.Hero;
                Card quiver = g.NewCard("04003"); quiver.Zone = Zone.Play; quiver.Exhausted = true; g.Play.Add(quiver);
                Check(g.AbilityBlockReason(quiver) != null,
                    "장착 화살이 없으면 소진된 화살통은 막힌다");
            }

            // ③ 일상 형태에서는 장착 화살이 있어도 막힌다(화살은 전부 히어로 행동).
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "hawkeye");
                g.Form = Form.AlterEgo;
                Card quiver = g.NewCard("04003"); quiver.Zone = Zone.Play; quiver.Exhausted = true; g.Play.Add(quiver);
                Card arrow = g.NewCard("04009");
                arrow.Zone = Zone.Play; arrow.Host = quiver; quiver.Attachments.Add(arrow);
                Check(g.AbilityBlockReason(quiver) != null,
                    "일상 형태에서는 장착 화살이 있어도 화살통이 막힌다");
            }

            // ④ 같은 구조 — 조지 스테이시(27007) 소진 중 장착 이벤트 사용.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "ghost-spider");
                g.Form = Form.Hero;
                Card george = g.NewCard("27007"); george.Zone = Zone.Play; george.Exhausted = true; g.Play.Add(george);
                Card ev = g.NewCard("01071");
                ev.Zone = Zone.Play; ev.Host = george; ev.FaceDown = true; george.Attachments.Add(ev);
                Check(g.AbilityBlockReason(george) == null,
                    "소진된 조지 스테이시에 장착 이벤트가 있으면 발동이 막히지 않는다");
                ui.Prompts.Clear();
                int call = 0;
                ui.Chooser = p => call++ == 0 ? 1 : -1;   // 장착 이벤트 사용 → 이벤트 선택에서 취소
                g.ActivateCard(george);
                ChoicePrompt prompt = ui.Prompts.FirstOrDefault(p => p.Title == "조지 스테이시");
                Check(prompt != null && prompt.Options.Count == 2 &&
                      !prompt.Options[0].Enabled && prompt.Options[1].Enabled,
                    "조지 스테이시 선택 창에서 장착 쪽만 비활성, 이벤트 사용은 활성");
            }
        }
    }
}
