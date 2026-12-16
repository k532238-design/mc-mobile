using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// Wave 9 — 팔콘 영웅 팩(코드 53).
    /// 실행은 사용자 몫(빌드/테스트 미실행 규칙). Program.cs 등록은 병합 시점에 한다:
    ///   V31615Wave97(ui);   // Wave 9 — 팔콘 팩
    /// 데이터 43면 · 프리콘 40장 · 매의 눈 · 공중 정찰 · 픽서/테크 팩 · 의무.
    /// </summary>
    public static partial class Program
    {
        private static void V31615Wave97(StubUi ui)
        {
            Section("Wave 9 — 팔콘 영웅 팩 (코드 53)");

            string[] must =
            {
                "53001a", "53001b", "53002", "53003", "53004", "53005", "53006", "53007",
                "53008", "53009", "53010", "53011", "53012", "53013", "53014", "53015",
                "53016", "53017", "53018", "53019", "53020", "53021", "53022", "53023",
                "53024", "53025", "53026", "53027", "53028", "53029", "53030", "53031",
                "53032", "53033", "53034", "53035", "53036", "53037", "53038", "53039",
                "53040", "53041", "53042",
            };
            int missing = must.Count(c => !CardDatabase.All.ContainsKey(c));
            Check(missing == 0, "팔콘 팩 카드 43면 등록", "없는 코드 " + missing);

            var falcon = CardDatabase.Get("53001a");
            Check(falcon.Thw == 2 && falcon.Atk == 2 && falcon.Def == 2 && falcon.Hp == 10 &&
                  falcon.Hand == 5, "팔콘 히어로 2/2/2 · HP 10 · 손패 5");
            Check(CardDatabase.Get("53001b").Hand == 6 && CardDatabase.Get("53001b").Rec == 3,
                "샘 윌슨 일상 손패 6 · 회복 3");
            Check(CardDatabase.Get("53006").DefaultCounters == 5, "팔콘의 무리 = 새 카운터 5");
            Check(CardDatabase.Get("53029").DefaultCounters == 3, "할렘의 수호자 = 비상 카운터 3");
            Check(CardDatabase.Get("53031").BaseThreat == 6, "서펜트 솔루션스 = 시작 위협 6");
            Check(CardDatabase.Get("53038").Hp == 15 && CardDatabase.Get("53038").VictoryValue == 1,
                "픽서 = HP 15 · 승리 1");
            Check(CardDatabase.Get("53033").Ko == "살모사 광고", "Adder-tisement = 살모사 광고");

            Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "falcon");
            ui.Chooser = p => 0;
            Check(g.Deck.Count + g.Hand.Count == 40, "팔콘 프리콘 40장",
                (g.Deck.Count + g.Hand.Count).ToString());
            Check(g.W97IsFalcon(g.Active), "팔콘 아이덴티티 판정");

            // 부스트 아이콘 — 인쇄 + ★
            Card soldier = g.NewCard("53032");
            Check(g.W97BoostIcons(soldier) == soldier.Def.Boost + 1,
                "서펜트 병사 부스트 아이콘 = 인쇄 + ★ 1");

            // 매의 눈 — [[비행]] 카드 플레이 뒤 조우 덱 맨 위 버리기 (히어로 면 능력)
            g.Form = Form.Hero;
            int encBefore = g.EncounterDeck.Count;
            Card aerial = g.NewCard("53003");
            g.W97AfterCardPlayed(aerial, null, g.Active);
            Check(g.EncounterDeck.Count == encBefore - 1, "매의 눈: 조우 덱 맨 위 1장 버림");

            // 비행 편대 동료 한도 — 동료 없으면 +1, [[비행]] 아닌 동료가 있으면 0
            Card squadron = g.NewCard("53020");
            squadron.Zone = Zone.Play;
            g.Play.Add(squadron);
            Check(g.W97FlightSquadronAllyLimit(g.Active) == 1, "비행 편대: 동료 없음 → 한도 +1");
            Card groundAlly = g.NewCard("53035");   // 윈터 솔저 — [[비행]] 없음
            groundAlly.Zone = Zone.Play;
            g.Play.Add(groundAlly);
            Check(g.W97FlightSquadronAllyLimit(g.Active) == 0,
                "비행 편대: [[비행]] 아닌 동료 → 한도 보정 없음");
            g.Play.Remove(groundAlly);
            g.Play.Remove(squadron);

            // 공중 정찰 — 정찰 카운터로 뒷면 조우 카드 수령 방지
            Card recon = g.NewCard("53009");
            recon.Zone = Zone.Play;
            recon.Counters = 1;
            g.Play.Add(recon);
            int facedownBefore = g.Active.FacedownEncounters.Count;
            bool handled = g.Wave3GiveFacedownEncounter(g.Active, "테스트 쇄도");
            Check(handled && g.Active.FacedownEncounters.Count == facedownBefore &&
                  recon.Counters == 0, "공중 정찰: 카운터 1개로 쇄도 방지");
            g.Play.Remove(recon);

            // 의무 — 할렘의 수호자는 플레이 영역에 비상 카운터 3으로 남는다
            Card obligation = g.NewCard("53029");
            Check(g.W97ResolveObligation(obligation) && g.Play.Contains(obligation) &&
                  obligation.Counters == 3, "할렘의 수호자: 플레이 영역 · 비상 카운터 3");
            g.Play.Remove(obligation);

            // 픽서 가로채기 + 테크 팩 보정
            Card fixer = g.NewCard("53038");
            fixer.Zone = Zone.Play;
            fixer.MaxHp = fixer.Def.Hp;
            g.Minions.Add(fixer);
            Card jet = g.NewCard("53039");
            Check(g.W97RedirectTechToFixer(jet) && fixer.Attachments.Contains(jet),
                "픽서: [[테크]] 장착 가로채기");
            Card pac = g.NewCard("53040");
            pac.Zone = Zone.Play;
            pac.Host = fixer;
            fixer.Attachments.Add(pac);
            Check(g.W97TechPacAtkBonus(fixer) == 1,
                "테크 팩: 다른 [[테크]] 장착 1장 → 공격 +1");
            g.Minions.Remove(fixer);

            // 스펙트럼 끼워 넣은 카드 수치
            Card spectrum = g.NewCard("53018");
            Card tucked = g.NewCard("53027");   // 힘 [physical]
            tucked.FaceDown = true;
            tucked.Host = spectrum;
            spectrum.Attachments.Add(tucked);
            Check(g.W97SpectrumBonus(spectrum, true) == 2 &&
                  g.W97SpectrumBonus(spectrum, false) == 0 &&
                  g.W97SpectrumHpBonus(spectrum) == 0,
                "스펙트럼: [physical] 끼우면 공격 +2만");
        }
    }
}
