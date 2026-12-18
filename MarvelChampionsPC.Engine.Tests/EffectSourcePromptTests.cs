using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// 2026-12-17 — 효과 발동 설명 문구. 카드 효과가 선택을 요구할 때
    /// 어떤 카드의 효과인지(EffectSource)와 무슨 일이 일어나는지(EffectSummary)가
    /// 프롬프트에 실려야 한다. 출처는 실제 발동 카드에서 추적한다(이름 매칭 금지).
    /// </summary>
    public static partial class Program
    {
        private static void EffectSourcePrompt(StubUi ui)
        {
            Section("효과 출처 문구 — 스파이더 추적기 하수인 격파 시 음모 선택");
            Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.Form = Form.Hero;
            ui.Chooser = p => 0;

            // 부가 음모(위협 있음) + 추적기 달린 하수인.
            Card scheme = g.NewCard("01107");   // 부수고 털고
            g.PutSideScheme(scheme, "테스트");
            scheme.Threat = 5;
            Card minion = g.NewCard("01121");   // 무기 상인
            minion.Zone = Zone.Play;
            g.Minions.Add(minion);
            Card tracker = g.NewCard("01007");  // 스파이더 추적기
            tracker.Zone = Zone.Play;
            tracker.Owner = g.Active;
            tracker.Host = minion;
            minion.Attachments.Add(tracker);

            ui.Prompts.Clear();
            g.DefeatMinion(minion);

            ChoicePrompt pick = ui.Prompts.LastOrDefault(p => p.Mode == ChoiceMode.TargetScheme);
            Check(pick != null, "음모 선택 창이 떴다");
            if (pick != null)
            {
                Check(pick.EffectSource == "스파이더 추적기",
                    "출처 카드 이름이 실린다", pick.EffectSource);
                Check(pick.EffectSourceCode == "01007",
                    "출처 카드 코드가 실린다", pick.EffectSourceCode);
                Check(pick.EffectSummary != null && pick.EffectSummary.Contains("위협 3"),
                    "효과 요약(위협 3 제거)이 실린다", pick.EffectSummary);
            }

            Section("효과 출처 문구 — 미즈 마블 형태 유전은 이벤트가 아니라 미즈 마블이 출처");
            Game mg = NewSetup(ui, "mutagen_formula", Difficulty.Normal, "goblin_gimmicks", "ms-marvel");
            mg.Form = Form.Hero;
            mg.Minions.Clear();
            mg.Threat = 5;
            Card sneakBy = GiveCard(mg, "05004");   // 몰래 지나가기 (저지 이벤트)
            ui.Prompts.Clear();
            ui.Chooser = p => 0;
            mg.PlayCard(sneakBy);
            ChoicePrompt morph = ui.Prompts.LastOrDefault(p => p.Title == "형태 유전");
            Check(morph != null, "형태 유전 반응 창이 떴다");
            if (morph != null)
            {
                Check(morph.EffectSource == "미즈 마블" && morph.EffectSourceCode == "05001a",
                    "형태 유전 출처는 몰래 지나가기가 아니라 미즈 마블",
                    morph.EffectSource + "/" + morph.EffectSourceCode);
                Check(morph.PreviewCode == "05001a",
                    "형태 유전 미리보기 카드도 미즈 마블", morph.PreviewCode);
            }
            Check(mg.Hand.Contains(sneakBy) && mg.Identity.Exhausted,
                "형태 유전 사용 시 몰래 지나가기가 손으로 돌아오고 미즈 마블 소진");

            Section("효과 출처 문구 — PreviewCode만 있는 프롬프트도 출처가 채워진다");
            ui.Prompts.Clear();
            var p2 = new ChoicePrompt { Title = "반응", PreviewCode = "01063" };
            p2.Add("사용한다");
            g.Choose(p2);
            Check(p2.EffectSource == "심문실" && p2.EffectSourceCode == "01063",
                "PreviewCode 카드가 출처로 채워진다", p2.EffectSource + "/" + p2.EffectSourceCode);
        }
    }
}
