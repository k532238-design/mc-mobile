using System;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// 전수조사 구간19 재검수 (2026-12-24).
    /// 소울 월드(21033) 발동 본문 무효 · 에너지 변환 강제 반응 취소 누수 ·
    /// 구간19 이벤트 대상/음모 취소 시 플레이 롤백(형태 변경 포함).
    /// </summary>
    public static partial class Program
    {
        private static void CoreAuditSection19Verify20261224(StubUi ui)
        {
            Section("전수조사 구간19 재검수 (2026-12-24)");
            ui.MultiChooser = null; ui.PayOverride = null;

            // 소울 월드: 본문이 무효면 발동하지 않는다(카운터·소진·치료 없음)
            {
                Game g = NewGame(ui);
                g.Form = Form.AlterEgo;
                PutPlay(g, "21033");
                Card soul = g.Play.First(c => c.Def.Code == "21033");
                soul.Counters = 1;
                g.Identity.Damage = 3;
                g.Wave1BlankTextThisPhase(soul);
                ui.Chooser = p => 0;
                g.ActivateCard(soul);
                Check(soul.Counters == 1 && !soul.Exhausted && g.Identity.Damage == 3,
                    "재검수 소울 월드: 본문 무효면 발동 없음",
                    $"counters {soul.Counters} exhausted {soul.Exhausted} dmg {g.Identity.Damage}");
            }

            // 에너지 변환: 강제 반응이라 취소 응답이 새어 와도 형태 하나를 고른다
            {
                Game g = NewSetup(ui, "ebony_maw", Difficulty.Normal, "black_order", "spectrum");
                g.Form = Form.Hero;
                ui.Chooser = p => -1;
                bool ok = g.MtsHeroEnergyTransformation();
                Check(ok && g.Active.SpectrumForm != "" && g.Active.SpectrumFaceUpForm != null,
                    "재검수 에너지 변환: 취소 누수에도 형태 선택",
                    $"ok {ok} form {g.Active.SpectrumForm}");
            }

            // 감마 폭발: 대상 취소 시 카드·자원·형태 변경까지 롤백
            {
                Game g = NewSetup(ui, "ebony_maw", Difficulty.Normal, "black_order", "spectrum");
                g.Form = Form.Hero;
                ui.Chooser = p => -1;
                g.MtsChangeForm("21003", "테스트");   // 포톤 형태
                g.TestFreePlay = true;
                g.Hand.Clear();
                Card ev = g.TestAddToHand("21007");
                int handBefore = g.Hand.Count;
                ui.Chooser = p => -1;   // 대상 선택 취소
                g.PlayCard(ev);
                Check(g.Hand.Contains(ev) && g.Hand.Count == handBefore,
                    "재검수 감마 폭발: 대상 취소 시 카드 롤백");
                Check(g.Active.SpectrumForm == "21003" && g.Active.SpectrumFaceUpForm != null &&
                      g.Active.SpectrumFaceUpForm.Def.Code == "21003",
                    "재검수 감마 폭발: 대상 취소 시 형태도 롤백",
                    g.Active.SpectrumForm);
            }

            // 어퍼컷: 대상 취소 시 카드 롤백
            {
                Game g = NewGame(ui);
                g.TestFreePlay = true; g.Form = Form.Hero;
                g.Hand.Clear();
                Card ev = g.TestAddToHand("21044");
                ui.Chooser = p => -1;
                g.PlayCard(ev);
                Check(g.Hand.Contains(ev), "재검수 어퍼컷: 대상 취소 시 카드 롤백");
            }

            // 정의를 위해!: 음모 취소 시 카드 롤백
            {
                Game g = NewGame(ui);
                g.TestFreePlay = true; g.Form = Form.Hero;
                g.Hand.Clear();
                Card ev = g.TestAddToHand("21049");
                ui.Chooser = p => -1;
                g.PlayCard(ev);
                Check(g.Hand.Contains(ev), "재검수 정의를 위해!: 음모 취소 시 카드 롤백");
            }
        }
    }
}
