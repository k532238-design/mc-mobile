using System;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// Wave 10 구간 E — 원더맨 영웅 팩(코드 58).
    /// 실행은 사용자 몫(빌드/테스트 미실행 규칙) — 등록·수치·셋업·핵심 헬퍼만 확인한다.
    /// Program 등록: V31629Wave105(ui); 한 줄 추가 필요(중앙 병합 담당).
    /// 전제: tools/wave10_58_fragment.json이 cards.json에 병합되고
    ///       Wave105.cs 상단 공유 훅이 연결된 상태.
    /// </summary>
    public static partial class Program
    {
        private static void V31629Wave105(StubUi ui)
        {
            Section("Wave 10 구간 E — 원더맨 (코드 58)");

            // 35면 등록(58001a/b + 58002~58034)
            string[] must =
            {
                "58001a", "58001b", "58002", "58003", "58004", "58005", "58006", "58007",
                "58008", "58009", "58010", "58011", "58012", "58013", "58014", "58015",
                "58016", "58017", "58018", "58019", "58020", "58021", "58022", "58023",
                "58024", "58025", "58026", "58027", "58028", "58029", "58030", "58031",
                "58032", "58033", "58034",
            };
            int missing = must.Count(c => !CardDatabase.All.ContainsKey(c));
            Check(missing == 0 && must.Length == 35, "원더맨 35면 등록", "없는 코드 " + missing);

            // 히어로/일상 수치(이미지 대조)
            var hero = CardDatabase.Get("58001a");
            Check(hero.Thw == 2 && hero.Atk == 1 && hero.Def == 2 && hero.Hp == 12 && hero.Hand == 5,
                "원더맨 히어로 저지2/공격1/방어2 · HP 12 · 손패 5");
            Check(CardDatabase.Get("58001b").Hand == 6 && CardDatabase.Get("58001b").Rec == 3,
                "사이먼 윌리엄스 일상 손패 6 · 회복 3");
            Check(CardDatabase.Get("58002").Permanent, "이온 신체 구조 = 영속");
            Check(CardDatabase.Get("58018").Cost == 0, "모든 곳에서 동시에 = X 비용(핸들러 결제, cost 0 관례)");
            Check(CardDatabase.Get("58023").Res.Count(r => r == "energy") == 2,
                "에너지 = 에너지 자원 2");

            // 동료 결과 피해(attack_cost/thwart_cost 대조)
            Check(CardDatabase.Get("58012").ThwConseq == 1 && CardDatabase.Get("58012").AtkConseq == 2,
                "파이어버드 결과 피해 저지1/공격2");
            Check(CardDatabase.Get("58022").ThwConseq == 2 && CardDatabase.Get("58022").AtkConseq == 1,
                "소드맨 결과 피해 저지2/공격1");
            Check(CardDatabase.Get("58013").DefaultCounters == 4, "호크아이 = 화살 카운터 4");

            // 네메시스 수치
            Check(CardDatabase.Get("58026").Sch == 2 && CardDatabase.Get("58026").Atk == 2 &&
                  CardDatabase.Get("58026").Hp == 3 && CardDatabase.Get("58026").Boost == 2 &&
                  CardDatabase.Get("58026").Quickstrike,
                "그림 리퍼 암약2/공격2 · HP 3 · 부스트 2 · 신속");
            Check(CardDatabase.Get("58027").BaseThreat == 2 && CardDatabase.Get("58027").Amplify == 1 &&
                  CardDatabase.Get("58027").Boost == 3,
                "형제 대 형제 시작 위협 2[per_hero] · 증폭 1 · 부스트 3");
            Check(CardDatabase.Get("58025").Boost == 2 && CardDatabase.Get("58028").Boost == 2,
                "평화주의·낫 일격 부스트 2");

            // 확정 번역명
            Check(CardDatabase.Get("58001a").Ko == "원더맨" &&
                  CardDatabase.Get("58011").Ko == "\"넌 뭐야?\"" &&
                  CardDatabase.Get("58018").Ko == "모든 곳에서 동시에" &&
                  CardDatabase.Get("58034").Ko == "어벤져스 본부",
                "확정 번역명(원더맨·넌 뭐야·모든 곳에서 동시에·어벤져스 본부)");

            // 영웅 덱·프리콘
            HeroDeckInfo hd = CardDatabase.HeroDeck("wonder-man");
            Check(hd != null && hd.Obligation == "58025" && hd.NemesisMinion == "58026" &&
                  hd.NemesisScheme == "58027", "영웅 덱 = 의무 58025 · 네메시스 58026/58027");
            Check(CardDatabase.DeckCards("wonder-man-justice").Count == 40,
                "프리콘 40장", CardDatabase.DeckCards("wonder-man-justice").Count.ToString());

            // 덱 빌딩 예외 — 인쇄 [energy] 이벤트는 성향 무관
            Check(Game.W105DeckbuildingAllows(CardDatabase.Get("58017")) &&
                  Game.W105DeckbuildingAllows(CardDatabase.Get("58019")) &&
                  !Game.W105DeckbuildingAllows(CardDatabase.Get("58021")),
                "덱 빌딩: [energy] 이벤트 허용 · 업그레이드 제외");

            // 셋업 — 이온 신체 구조가 플레이 영역에 놓인다
            Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "wonder-man");
            ui.Chooser = p => -1;
            Check(g.W105Ionic(g.Active) != null, "셋업: 이온 신체 구조 플레이 영역");
            Check(g.Deck.Count + g.Hand.Count == 40, "셋업 덱+손패 40장",
                (g.Deck.Count + g.Hand.Count).ToString());

            // 끼우기 — [energy] 이벤트를 플레이한 뒤 끼우고 치료, 공격 보정
            g.Form = Form.Hero;
            g.Identity.Damage = 3;
            Card ev = g.NewCard("58004");
            g.Discard.Add(ev);
            ui.Chooser = p => 0;
            g.W105AfterCardPlayed(ev, g.Active);
            Check(g.W105TuckedCount(g.Active) == 1, "이온 신체 구조: 이벤트 끼우기");
            Check(g.Identity.Damage == 2, "이온 신체 구조: 끼우고 피해 1 치료");
            Check(g.W105HeroAtkBonus(g.Active) == 1, "파워 재활용: 끼워진 카드마다 공격 +1");

            // 기본 공격 뒤 강제 반응 — 끼워진 카드 전부 버리기
            g.W105AfterHeroBasicAttack();
            Check(g.W105TuckedCount(g.Active) == 0 && g.Discard.Contains(ev),
                "파워 재활용: 기본 공격 뒤 끼워진 카드 전부 버리기");

            // "넌 뭐야?" — 격파 대신 체력 4 · 일상 형태 · 게임에서 제거
            Card what = g.NewCard("58011");
            g.Play.Add(what);
            g.Identity.Damage = g.Identity.MaxHp;
            bool intercepted = g.W105WhatAreYouIntercept(g.Active);
            Check(intercepted && g.Identity.Damage == g.Identity.MaxHp - 4 &&
                  g.Form == Form.AlterEgo && !g.Play.Contains(what),
                "\"넌 뭐야?\": 격파 대체 → 체력 4 · 일상 · 제거");

            // 평화주의 — 공격 불가 판정
            Card ob = g.NewCard("58025");
            Check(g.W105ResolveObligation(ob) && g.W105CannotAttack(),
                "평화주의: 원더맨 공격 불가");
            g.Play.Remove(ob);

            // 파이어버드 부활 — 결과 피해 격파 대체
            Card firebird = g.NewCard("58012");
            firebird.Counters = 1;
            firebird.Damage = firebird.MaxHp - 1;
            g.Play.Add(firebird);
            Check(g.W105FirebirdSave(firebird, 2) && firebird.Damage == 0 && firebird.Counters == 0,
                "파이어버드: 부활 카운터로 결과 피해 격파 대체·전부 치료");
            g.Play.Remove(firebird);

            // 영웅적 단련 — 저지 +1 · 체력 +3 보정
            Card conditioning = g.NewCard("58021");
            g.Play.Add(conditioning);
            Check(g.W105HeroThwBonus(g.Active) == 1 && g.W105HeroHpBonus(g.Active) == 3,
                "영웅적 단련: 저지 +1 · 체력 +3");
            g.Play.Remove(conditioning);

            // 플레이 제한 — 난입 전용·특성
            Check(g.W105PlayBlock(g.NewCard("58019")) != null, "뭉치면 강하다: 난입 전용 제한");
            Check(g.W105PlayBlock(g.NewCard("58031")) != null, "카메오: 셋업 전용 제한");
        }
    }
}
