using System;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// Wave 11 구간 G — 아이언 피스트 영웅 팩(코드 64).
    /// 실행은 사용자 몫(빌드/테스트 미실행 규칙) — 등록·수치·핵심 헬퍼만 확인한다.
    /// Program 등록: V316Wave117(ui); 한 줄 추가 필요(중앙 병합 담당).
    /// 전제: tools/wave11_64_fragment.json이 cards.json에 병합되고
    ///       Wave117.cs 상단 공유 훅이 연결된 상태.
    /// </summary>
    public static partial class Program
    {
        private static void V316Wave117(StubUi ui)
        {
            Section("Wave 11 구간 G — 아이언 피스트 (코드 64)");

            // 34면 등록(64001a/b + 64002~64033)
            string[] must =
            {
                "64001a", "64001b", "64002", "64003", "64004", "64005", "64006", "64007",
                "64008", "64009", "64010", "64011", "64012", "64013", "64014", "64015",
                "64016", "64017", "64018", "64019", "64020", "64021", "64022", "64023",
                "64024", "64025", "64026", "64027", "64028", "64029", "64030", "64031",
                "64032", "64033",
            };
            int missing = must.Count(c => !CardDatabase.All.ContainsKey(c));
            Check(missing == 0 && must.Length == 34, "아이언 피스트 34면 등록", "없는 코드 " + missing);

            // 히어로/일상 수치(이미지 대조)
            var hero = CardDatabase.Get("64001a");
            Check(hero.Thw == 1 && hero.Atk == 2 && hero.Def == 2 && hero.Hp == 10 && hero.Hand == 5,
                "아이언 피스트 히어로 저지1/공격2/방어2 · HP 10 · 손패 5");
            Check(CardDatabase.Get("64001b").Hand == 6 && CardDatabase.Get("64001b").Rec == 4 &&
                  CardDatabase.Get("64001b").Hp == 10,
                "대니 랜드 일상 손패 6 · 회복 4 · HP 10");
            Check(hero.Traits.Contains("Martial Artist") && hero.Traits.Contains("K'un-Lun"),
                "아이언 피스트 특성 디펜더·쿤룬·무술가");
            Check(CardDatabase.Get("64008").Temporary && CardDatabase.Get("64012").Temporary &&
                  CardDatabase.Get("64019").Temporary && CardDatabase.Get("64030").Temporary,
                "테크닉 5종·피 흘릴 시간은 없다·천 번 베여 죽기 = 임시");
            Check(CardDatabase.Get("64020").Restricted, "톤파 = 제한");
            Check(CardDatabase.Get("64013").Atk == -1 && CardDatabase.Get("64013").Thw == -1 &&
                  CardDatabase.Get("64013").Hp == 1,
                "친절한 행인 저지/공격 대시 · HP 1");

            // 동료 결과 피해(attack_cost/thwart_cost 대조)
            Check(CardDatabase.Get("64014").ThwConseq == 1 && CardDatabase.Get("64014").AtkConseq == 2,
                "아이언 피스트(린 리) 결과 피해 저지1/공격2");
            Check(CardDatabase.Get("64021").ThwConseq == 1 && CardDatabase.Get("64021").AtkConseq == 1,
                "콜린 윙 결과 피해 저지1/공격1");
            Check(CardDatabase.Get("64017").DefaultCounters == 3, "야간 간호사 = 의료 카운터 3");

            // 네메시스 수치
            Check(CardDatabase.Get("64027").Sch == 1 && CardDatabase.Get("64027").Atk == 2 &&
                  CardDatabase.Get("64027").Hp == 5 && CardDatabase.Get("64027").Boost == 2,
                "다보스 암약1/공격2 · HP 5 · 부스트 2");
            Check(CardDatabase.Get("64028").Sch == 2 && CardDatabase.Get("64028").Atk == 2 &&
                  CardDatabase.Get("64028").Hp == 3 && CardDatabase.Get("64028").Boost == 2,
                "학의 딸 암약2/공격2 · HP 3 · 부스트 2");
            Check(CardDatabase.Get("64029").BaseThreat == 4 && CardDatabase.Get("64029").Accel == 1 &&
                  CardDatabase.Get("64029").Boost == 2,
                "강철 뱀 시작 위협 4[per_hero] · 가속 1 · 부스트 2");
            Check(CardDatabase.Get("64026").Boost == 2, "기 부족 부스트 2");

            // 확정 번역명
            Check(CardDatabase.Get("64001a").Ko == "아이언 피스트" &&
                  CardDatabase.Get("64005").Ko == "만물의 이치" &&
                  CardDatabase.Get("64013").Ko == "친절한 행인" &&
                  CardDatabase.Get("64023").Ko == "정권 지르기, 역정권 지르기" &&
                  CardDatabase.Get("64032").Ko == "스승",
                "확정 번역명(아이언 피스트·만물의 이치·친절한 행인·정권 지르기·스승)");

            // 영웅 덱·프리콘
            HeroDeckInfo hd = CardDatabase.HeroDeck("iron-fist");
            Check(hd != null && hd.Obligation == "64026" && hd.NemesisMinion == "64027" &&
                  hd.NemesisScheme == "64029", "영웅 덱 = 의무 64026 · 네메시스 64027/64029");
            Check(CardDatabase.DeckCards("iron-fist-protection").Count == 40,
                "프리콘 40장", CardDatabase.DeckCards("iron-fist-protection").Count.ToString());

            Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "iron-fist");
            ui.Chooser = p => 0;
            Check(g.Deck.Count + g.Hand.Count == 40, "셋업 덱+손패 40장",
                (g.Deck.Count + g.Hand.Count).ToString());

            // 기 카운터 — 카드 플레이 뒤 반응, 단계 종료 강제 반응
            g.Form = Form.Hero;
            g.Identity.Counters = 0;
            Card played = g.NewCard("64004");
            g.Discard.Add(played);
            g.W117AfterCardPlayed(played, g.Active);
            Check(g.W117Chi(g.Active) == 1, "무술의 달인: 카드 플레이 뒤 기 카운터 1개");
            g.Identity.Counters = 7;
            g.Identity.Damage = 5;
            g.W117EndOfPlayerPhase();
            Check(g.W117Chi(g.Active) == 4 && g.Identity.Damage == 2,
                "무술의 달인: 단계 종료 시 기 4개만 남기고 제거분만큼 치료");

            // 기 부족 — 기 이동, 이후 기는 의무에 놓이고 4개에서 버려진다
            Card obligation = g.NewCard("64026");
            // 2026-12-15 의무 감사 — 버리기 조건은 강제 난입 문장 안이라, 공개될 때
            // 옮긴 4개만으로는 버려지지 않고 다음 기 카운터를 놓을 때 버려진다.
            Check(g.W117ResolveObligation(obligation) && g.W117Chi(g.Active) == 0 &&
                  g.Play.Contains(obligation) && obligation.Counters == 4,
                "기 부족: 기 카운터 전부 이동(옮긴 4개만으로는 안 버려짐)");
            g.W117PlaceChi(g.Active, 1, "테스트");
            Check(!g.Play.Contains(obligation), "기 부족: 다음 기 카운터를 놓으면 버려진다");
            g.Play.Remove(obligation);
            g.Identity.Counters = 2;
            Card obligation2 = g.NewCard("64026");
            g.W117ResolveObligation(obligation2);
            Check(g.W117Chi(g.Active) == 0 && obligation2.Counters == 2, "기 부족: 기 2개 이동");
            g.W117PlaceChi(g.Active, 1, "테스트");
            Check(g.W117Chi(g.Active) == 0 && obligation2.Counters == 3,
                "기 부족: 새 기 카운터는 의무에 놓인다");
            g.W117PlaceChi(g.Active, 1, "테스트");
            Check(!g.Play.Contains(obligation2), "기 부족: 기 4개가 되면 버려진다");

            // 할인 키워드 — 히어로 형태(무술가)에서만
            g.Form = Form.Hero;
            Check(g.W117CostDelta(CardDatabase.Get("64023")) == -1 &&
                  g.W117CostDelta(CardDatabase.Get("64019")) == -1 &&
                  g.W117CostDelta(CardDatabase.Get("64032")) == -2,
                "할인: 무술가 아이덴티티 할인 1/1/2");
            g.Form = Form.AlterEgo;
            Check(g.W117CostDelta(CardDatabase.Get("64023")) == 0,
                "할인: 대니 랜드(시민)는 할인 없음");
            g.Form = Form.Hero;

            // 임시 — 히어로 형태에서는 버리고, 일상 형태의 테크닉은 남는다
            Card technique = g.NewCard("64008");
            g.Play.Add(technique);
            g.Form = Form.AlterEgo;
            g.W117DiscardTemporary();
            Check(g.Play.Contains(technique), "임시: 대니 랜드 조종 테크닉은 남는다");
            g.Form = Form.Hero;
            g.W117DiscardTemporary();
            Check(!g.Play.Contains(technique), "임시: 히어로 형태에서는 라운드 끝에 버려진다");

            // 친절한 행인 — 손패 보정, 취약
            Card bystander = g.NewCard("64013");
            g.Play.Add(bystander);
            g.Form = Form.Hero;
            Check(g.W117HandBonus(g.Active) == 1 && g.W117BystanderFor(g.Active) == bystander,
                "친절한 행인: 손패 크기 +1 · 공격 전환 대상");
            g.Form = Form.AlterEgo;
            Check(g.W117HandBonus(g.Active) == 0,
                "친절한 행인: '당신의 히어로'라 일상 형태에서는 손패 보정 없음");
            g.Form = Form.Hero;
            g.W117VulnerableCheck(bystander, Status.Stunned);
            Check(!g.Play.Contains(bystander), "취약: 친절한 행인 기절 시 버려진다");

            // 루크 케이지 — 특성 공유 방어 보정
            Card luke = g.NewCard("64022");
            g.Play.Add(luke);
            Check(g.W117HeroDefBonus(g.Active) == 1, "루크 케이지: 디펜더 특성 공유로 방어 +1");
            Check(g.W117DefendersValue(g.Active) == 2,
                "디펜더스: 디펜더 캐릭터 2명(아이언 피스트·루크 케이지) → 육체 2");
            g.Play.Remove(luke);

            // 다보스 — 학의 딸 끼우기, 피해 방지, 강철 뱀
            Card davos = g.NewCard("64027");
            g.Minions.Add(davos);
            for (int i = 0; i < 3; i++) g.EncounterDeck.Add(g.NewCard("64028"));
            g.W117OnDavosEnter(davos);
            Check(g.W117TuckedCraneDaughters(davos).Count == 3, "다보스: 학의 딸 3장 끼우기");
            davos.Status |= Status.Tough;
            Check(!g.W117DavosPreventDamage(davos, 3) &&
                  g.W117TuckedCraneDaughters(davos).Count == 3,
                "다보스: 강인함이 먼저 막으므로 학의 딸을 소비하지 않음");
            davos.Status &= ~Status.Tough;
            Check(g.W117DavosPreventDamage(davos, 3) &&
                  g.W117TuckedCraneDaughters(davos).Count == 2,
                "다보스: 끼워진 학의 딸을 섞어 피해 방지");
            Card serpent = g.NewCard("64029");
            g.SideSchemes.Add(serpent);
            Check(g.W117SteelSerpentAtkBonus(davos) == 3 &&
                  g.W117TuckedCraneDaughters(davos).Count == 1,
                "강철 뱀: 끼워진 학의 딸을 버려 공격 +3");
            g.SideSchemes.Remove(serpent);
            g.Minions.Remove(davos);

            // 결과 피해 보정 — 스승 정확히 격파, 콜린 윙
            Card sensei = g.NewCard("64032");
            g.Play.Add(sensei);
            Card colleen = g.NewCard("64021");
            g.Play.Add(colleen);
            Card target = g.NewCard("64028");
            g.Minions.Add(target);
            g.W117NoteAttack(g.Identity, target);
            g.Minions.Remove(target); // 격파된 것으로 간주
            g.W117AfterAllyBasicAttack(colleen, target, 2, 2);
            Check(g.W117AllyConseqReduction(colleen, "공격") == 3,
                "결과 피해: 콜린 윙 -1 + 스승 정확히 격파 -2");
            g.Play.Remove(sensei);
            g.Play.Remove(colleen);

            // 플레이 제한 — 난입 전용·팀업·전제 조건
            Check(g.W117PlayBlock(g.NewCard("64015")) != null, "반항: 난입 전용 제한");
            Check(g.W117PlayBlock(g.NewCard("64024")) != null, "팀업: 루크 케이지가 없으면 제한");
            g.Form = Form.AlterEgo;
            Check(g.W117PlayBlock(g.NewCard("64025")) != null,
                "천둥 도장: 대니 랜드는 전제 조건 미충족");
            g.Form = Form.Hero;
            Check(g.W117PlayBlock(g.NewCard("64025")) == null,
                "천둥 도장: 아이언 피스트는 전제 조건 충족");
        }
    }
}
