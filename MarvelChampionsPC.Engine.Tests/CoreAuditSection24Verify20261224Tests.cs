using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>전수조사 구간24 재검수 (2026-12-24) — 남은 구멍 수정 확인.</summary>
    public static partial class Program
    {
        private static void CoreAuditSection24Verify20261224(StubUi ui)
        {
            Section("전수조사 구간24 재검수 (2026-12-24)");
            ui.MultiChooser = null; ui.PayOverride = null;
            ui.Chooser = p => p.Mode == ChoiceMode.Defense ? p.IndexOfTag("none")
                            : p.Cancelable ? -1 : 0;

            // 발키리 아이덴티티 본문 무효 — 죽음의 감지·"오늘은 아니야." 모두 없음.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "valkyrie", 24);
                g.Form = Form.Hero;
                Card blank = g.NewCard("44035");
                blank.Zone = Zone.Play; blank.Host = g.Identity;
                g.Identity.Attachments.Add(blank);
                Check(g.IsTextBlanked(g.Identity), "시험 전제 — 아이덴티티 본문 무효");
                g.ValkyrieSenseDeath();
                Check(g.SetAside.Any(c => c.Def.Code == "25002")
                        && !g.Hand.Any(c => c.Def.Code == "25002"),
                    "죽음의 감지 — 아이덴티티 본문 무효면 죽음의 빛이 따로 놓인 채 남음");
                // 장착된 죽음의 빛도 떼어내지 못한다.
                Card dg = g.SetAside.First(c => c.Def.Code == "25002");
                g.SetAside.Remove(dg);
                dg.Zone = Zone.Play; dg.Host = g.Villain;
                g.Villain.Attachments.Add(dg);
                g.ValkyrieNotToday();
                Check(g.Villain.Attachments.Contains(dg),
                    "\"오늘은 아니야.\" — 아이덴티티 본문 무효면 떼어내지 않음");
            }

            // 비전 아이덴티티 본문 무효 — 밀도 조작 없음.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "vision", 24);
                g.Form = Form.Hero;
                Check(g.VisionIntangible, "시험 전제 — 비실체 면 앞면");
                Card blank = g.NewCard("44035");
                blank.Zone = Zone.Play; blank.Host = g.Identity;
                g.Identity.Attachments.Add(blank);
                g.VisionFlipDensity("시험");
                Check(g.VisionIntangible && !g.VisionDense,
                    "밀도 조작 — 아이덴티티 본문 무효면 뒤집지 않음");
            }

            // 오염된 프로그램(26028) 자체가 무효면 밀도 형태 본문이 살아난다.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "vision", 24);
                g.Form = Form.Hero;
                Card prog = g.NewCard("26028");
                prog.Zone = Zone.Play; prog.Host = g.Identity;
                g.Identity.Attachments.Add(prog);
                Check(g.VisionDensityBlanked && !g.VisionCannotDefend,
                    "오염된 프로그램 — 밀도 본문 무효라 비실체여도 방어 가능");
                g.VivianBlankedCards.Add(prog);
                Check(!g.VisionDensityBlanked && g.VisionCannotDefend,
                    "오염된 프로그램 자체 무효 — 밀도 본문이 살아나 방어 불가 복귀");
            }

            // 일상 면 손패·회복 보정도 아이덴티티 본문 무효면 없음.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "vision", 24);
                g.Form = Form.AlterEgo;
                int handBefore = g.MaxHandSize;
                Card blank = g.NewCard("44035");
                blank.Zone = Zone.Play; blank.Host = g.Identity;
                g.Identity.Attachments.Add(blank);
                Check(g.MaxHandSize == handBefore - 1,
                    "비전 일상 면 — 아이덴티티 본문 무효면 비실체 손패 +1 없음",
                    "hand " + handBefore + "→" + g.MaxHandSize);
            }
        }
    }
}
