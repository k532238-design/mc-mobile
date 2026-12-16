using System;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// Wave 11 구간 E — 루크 케이지 영웅 팩(코드 62).
    /// 실행은 사용자 몫(빌드/테스트 미실행 규칙) — 등록·수치·핵심 헬퍼만 확인한다.
    /// Program 등록: V316Wave115(ui); 한 줄 추가 필요(중앙 병합 담당).
    /// 전제: tools/wave11_62_fragment.json이 cards.json에 병합되고
    ///       Wave115.cs 상단 공유 훅이 연결된 상태.
    /// </summary>
    public static partial class Program
    {
        private static void V316Wave115(StubUi ui)
        {
            Section("Wave 11 구간 E — 루크 케이지 (코드 62)");

            // 38면 등록(62001a/b + 62002~62037)
            string[] must =
            {
                "62001a", "62001b", "62002", "62003", "62004", "62005", "62006", "62007",
                "62008", "62009", "62010", "62011", "62012", "62013", "62014", "62015",
                "62016", "62017", "62018", "62019", "62020", "62021", "62022", "62023",
                "62024", "62025", "62026", "62027", "62028", "62029", "62030", "62031",
                "62032", "62033", "62034", "62035", "62036", "62037",
            };
            int missing = must.Count(c => !CardDatabase.All.ContainsKey(c));
            Check(missing == 0 && must.Length == 38, "루크 케이지 38면 등록", "없는 코드 " + missing);

            // 히어로/일상 수치(이미지 대조)
            var hero = CardDatabase.Get("62001a");
            Check(hero.Thw == 2 && hero.Atk == 2 && hero.Def == 1 && hero.Hp == 10 && hero.Hand == 5,
                "루크 케이지 히어로 저지2/공격2/방어1 · HP 10 · 손패 5");
            Check(CardDatabase.Get("62001b").Hand == 6 && CardDatabase.Get("62001b").Rec == 4,
                "루크 케이지 일상 손패 6 · 회복 4");
            Check(CardDatabase.Get("62009").Cost == 0 && CardDatabase.Get("62023").Cost == 0 &&
                  CardDatabase.Get("62037").Cost == 0,
                "매를 벌다·파워 맨과 아이언 피스트·검은 띠 = 비용 0");
            Check(CardDatabase.Get("62018").DefaultCounters == 3, "방어 진형 = 차단 카운터 3");
            Check(CardDatabase.Get("62025").Res.Count(r => r == "energy") == 2 &&
                  CardDatabase.Get("62026").Res.Count(r => r == "mental") == 2 &&
                  CardDatabase.Get("62027").Res.Count(r => r == "physical") == 2,
                "에너지·천재·힘 = 자원 2");

            // 동료 결과 피해(attack_cost/thwart_cost 대조)
            Check(CardDatabase.Get("62020").Thw == 0 && CardDatabase.Get("62020").AtkConseq == 2,
                "헐크 저지 — · 결과 피해 공격2");
            Check(CardDatabase.Get("62002").ThwConseq == 1 && CardDatabase.Get("62002").AtkConseq == 1,
                "제시카 존스 결과 피해 저지1/공격1");

            // 네메시스 수치(이미지 대조)
            Check(CardDatabase.Get("62029").Sch == 2 && CardDatabase.Get("62029").Atk == 1 &&
                  CardDatabase.Get("62029").Hp == 5 && CardDatabase.Get("62029").Boost == 0,
                "코튼마우스 암약2/공격1 · HP 5 · 부스트 ★만");
            Check(CardDatabase.Get("62030").BaseThreat == 3 && CardDatabase.Get("62030").Boost == 2,
                "독기 어린 속삭임 시작 위협 3[per_hero] · 부스트 ★+2");
            Check(CardDatabase.Get("62031").Atk == 1 && CardDatabase.Get("62031").Boost == 2,
                "강화 턱 공격 +1 · 부스트 2");
            Check(CardDatabase.Get("62032").Sch == 1 && CardDatabase.Get("62032").Atk == 2 &&
                  CardDatabase.Get("62032").Hp == 4 && CardDatabase.Get("62032").Boost == 2,
                "아스프 암약1/공격2 · HP 4 · 부스트 ★+2");
            Check(CardDatabase.Get("62033").Sch == 1 && CardDatabase.Get("62033").Atk == 2 &&
                  CardDatabase.Get("62033").Hp == 3 && CardDatabase.Get("62033").Boost == 2 &&
                  CardDatabase.Get("62033").Quickstrike,
                "사이드와인더 암약1/공격2 · HP 3 · 부스트 2 · 신속");
            Check(CardDatabase.Get("62028").Boost == 2, "내상 부스트 2");

            // 확정 번역명
            Check(CardDatabase.Get("62001a").Ko == "루크 케이지" &&
                  CardDatabase.Get("62004").Ko == "강냉이 너클" &&
                  CardDatabase.Get("62022").Ko == "다이나믹 듀오" &&
                  CardDatabase.Get("62030").Ko == "독기 어린 속삭임",
                "확정 번역명(루크 케이지·강냉이 너클·다이나믹 듀오·독기 어린 속삭임)");

            // 영웅 덱·프리콘
            HeroDeckInfo hd = CardDatabase.HeroDeck("luke-cage");
            Check(hd != null && hd.Obligation == "62028" && hd.NemesisMinion == "62029" &&
                  hd.NemesisScheme == "62030", "영웅 덱 = 의무 62028 · 네메시스 62029/62030");
            Check(CardDatabase.DeckCards("luke-cage-leadership").Count == 40,
                "프리콘 40장", CardDatabase.DeckCards("luke-cage-leadership").Count.ToString());

            // 팀업 이름 파싱
            Check(Game.W115TeamUpNames(CardDatabase.Get("62023")) == "Iron Fist|Luke Cage" &&
                  Game.W115TeamUpNames(CardDatabase.Get("62024")) == "Jessica Jones|Luke Cage",
                "팀업 지명 파싱(아이언 피스트·제시카 존스)");

            Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "luke-cage");
            ui.Chooser = p => -1;
            Check(g.Deck.Count + g.Hand.Count == 40, "셋업 덱+손패 40장",
                (g.Deck.Count + g.Hand.Count).ToString());

            // 깨지지 않는 피부 — 강인함 다중 보유 + 버림 강제 반응(방지 불가 1)
            g.Form = Form.Hero;
            g.W115GiveTough(g.Identity, 3, "테스트");
            Check(Game.W115ToughCount(g.Identity) == 3, "루크 케이지 강인함 3장 보유");
            int dmgBefore = g.Identity.Damage;
            g.StripTough(g.Identity);
            Check(Game.W115ToughCount(g.Identity) == 2 &&
                  g.Identity.Damage == dmgBefore + 1,
                "강인함 버림 → 방지 불가 피해 1점(남은 강인함 유지)");
            Check(g.W115AttackLosesPiercing(g.Identity), "루크 케이지에 대한 공격은 관통 상실");
            Check(g.W115CostReduction(CardDatabase.Get("62006")) == 2,
                "\"스위트 크리스마스!\" 강인함마다 비용 -1");

            // 제시카 존스 저지 보정 — 강인함마다 +1(최대 +4)
            Card jessica = g.NewCard("62002");
            g.Play.Add(jessica);
            Check(g.W115AllyThwBonus(jessica) == 2, "제시카 존스 저지 +강인함 수");
            g.Play.Remove(jessica);

            // 메탈 브레이서 — 보복 1
            Card bracer = g.NewCard("62010");
            g.Play.Add(bracer);
            Check(g.W115HeroRetaliateBonus(g.Active) == 1, "메탈 브레이서 보복 1");
            g.Play.Remove(bracer);

            // 의로운 목적 — 남은 체력 정확히 1
            Card purpose = g.NewCard("62019");
            g.Play.Add(purpose);
            g.Identity.Damage = g.Identity.MaxHp - 1;
            Check(g.W115HeroStatBonus(g.Active, true) == 2, "의로운 목적 체력 1에서 공격 +2");
            g.Identity.Damage = 0;
            g.Play.Remove(purpose);

            // 내상 — 의무 배치 + 플레이어 단계 끝 방지 불가 피해 3(강인함 무시)
            Card injury = g.NewCard("62028");
            Check(g.W115ResolveObligation(injury), "내상 의무 배치");
            int toughBefore = Game.W115ToughCount(g.Identity);
            g.W115EndOfPlayerPhase();
            Check(g.Identity.Damage == 3 && Game.W115ToughCount(g.Identity) == toughBefore,
                "내상: 방지 불가 피해 3점 · 강인함 유지");
            g.Play.Remove(injury);
            g.Identity.Damage = 0;

            // 독기 어린 속삭임 — 서펜트 소사이어티 하수인 공격 불가
            Card whispers = g.NewCard("62030");
            g.SideSchemes.Add(whispers);
            Card asp = g.NewCard("62032");
            g.Minions.Add(asp);
            Check(g.W115CannotBeAttacked(asp), "독기 어린 속삭임: 서펜트 소사이어티 공격 불가");
            g.Minions.Remove(asp);
            g.SideSchemes.Remove(whispers);

            // 플레이 제한 — 맞서다 반응 전용 · 검은 띠 무술가 필요
            Check(g.W115PlayBlock(g.NewCard("62015")) != null, "맞서다: 히어로 반응 전용 제한");
        }
    }
}
