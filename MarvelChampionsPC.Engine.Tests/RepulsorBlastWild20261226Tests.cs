using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// 2026-12-26 리펄서 블래스트(01031) 만능 자원 보고.
    /// 원문은 "For each printed [energy] resource discarded this way"라
    /// 인쇄된 [energy] 아이콘만 센다. RRG v1.8 Wild Resource(p.48):
    /// 비용을 생성·지불하는 중이 아닐 때 만능 자원은 만능 특성만 가지며
    /// 다른 자원 종류로 해석할 수 없다. 따라서 버린 카드의 [wild]는
    /// [energy]로 세지 않는 것이 맞다(코드 수정 없음, 판정 고정).
    /// </summary>
    public static partial class Program
    {
        private static void RepulsorBlastWild20261226(StubUi ui)
        {
            Section("리펄서 블래스트 만능 자원 (2026-12-26)");

            Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "iron-man", 61229);
            g.Form = Form.Hero; g.Play.Clear(); g.Hand.Clear();
            Card blast = g.NewCard("01031"); blast.Zone = Zone.Hand; g.Hand.Add(blast);
            g.Deck.Clear(); g.Discard.Clear();
            // 덱 맨 위 5장: 만능 2장 + 에너지 2개 + 에너지 1개 + 육체 2개.
            // 인쇄 [energy]는 3개뿐이라 피해는 1 + 3*2 = 7이어야 한다.
            // 만능 2개를 에너지로 세면 1 + 5*2 = 11이 된다.
            g.Deck.Add(g.NewCard("01079"));   // 보호의 힘 — [wild]
            g.Deck.Add(g.NewCard("01079"));   // 보호의 힘 — [wild]
            g.Deck.Add(g.NewCard("01088"));   // 에너지 — [energy][energy]
            g.Deck.Add(g.NewCard("01093"));   // 불굴의 의지 — [energy]
            g.Deck.Add(g.NewCard("01090"));   // 힘 — [physical][physical]
            ui.Chooser = p => 0;
            g.PlayCardFree(blast);
            Check(g.Villain.Damage == 7,
                "리펄서 블래스트: 만능 2장은 세지 않고 인쇄 [energy] 3개 → 피해 7",
                g.Villain.Damage.ToString());
        }
    }
}
