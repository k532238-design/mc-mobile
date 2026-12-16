using System;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// Wave 11 구간 F — 엘렉트라 영웅 팩(코드 63, 닌자 덱·악당 히어로).
    /// 실행은 사용자 몫(빌드/테스트 미실행 규칙) — 등록·수치·셋업·핵심 헬퍼만 확인한다.
    /// Program 등록: V316Wave116(ui); 한 줄 추가 필요(중앙 병합 담당).
    /// 전제: tools/wave11_63_fragment.json이 cards.json에 병합되고
    ///       Wave116.cs 상단 공유 훅이 연결된 상태.
    /// </summary>
    public static partial class Program
    {
        private static void V316Wave116(StubUi ui)
        {
            Section("Wave 11 구간 F — 엘렉트라 (코드 63)");

            // 40면 등록(63001a/b + 63002~63039)
            string[] must =
            {
                "63001a", "63001b", "63002", "63003", "63004", "63005", "63006", "63007",
                "63008", "63009", "63010", "63011", "63012", "63013", "63014", "63015",
                "63016", "63017", "63018", "63019", "63020", "63021", "63022", "63023",
                "63024", "63025", "63026", "63027", "63028", "63029", "63030", "63031",
                "63032", "63033", "63034", "63035", "63036", "63037", "63038", "63039",
            };
            int missing = must.Count(c => !CardDatabase.All.ContainsKey(c));
            Check(missing == 0 && must.Length == 40, "엘렉트라 40면 등록",
                "없는 코드 " + missing);

            // 히어로/일상 수치(이미지 대조)
            var hero = CardDatabase.Get("63001a");
            Check(hero.Thw == 0 && hero.Atk == 1 && hero.Def == 1 &&
                  hero.Hp == 9 && hero.Hand == 5,
                "엘렉트라 히어로 저지0/공격1/방어1 · HP 9 · 손패 5");
            Check(CardDatabase.Get("63001b").Hand == 6 &&
                  CardDatabase.Get("63001b").Rec == 3 &&
                  CardDatabase.Get("63001b").Hp == 9,
                "엘렉트라 나치오스 일상 손패 6 · 회복 3 · HP 9");
            Check(CardDatabase.Get("63012").Restricted,
                "엘렉트라의 사이 = 제한");
            Check(CardDatabase.Get("63013").Amplify == 1 &&
                  CardDatabase.Get("63027").Amplify == 1,
                "핸드와의 과거·악마와의 춤 증폭 아이콘 1(이미지 대조)");
            Check(CardDatabase.Get("63015").DefaultCounters == 10 &&
                  CardDatabase.Get("63021").DefaultCounters == 3,
                "샹치 링 카운터 10 · 수리검 카운터 3");
            Check(CardDatabase.Get("63020").MaxOnePerPlayer,
                "전투의 흐름 = 플레이어당 최대 1장");

            // 동료 결과 피해(attack_cost/thwart_cost 대조)
            Check(CardDatabase.Get("63005").AtkConseq == 1 &&
                  CardDatabase.Get("63005").ThwConseq == 1,
                "데어데블 결과 피해 공격1/저지1");
            Check(CardDatabase.Get("63022").AtkConseq == 2 &&
                  CardDatabase.Get("63022").ThwConseq == 1,
                "스톤 결과 피해 공격2/저지1");
            Check(CardDatabase.Get("63038").AtkConseq == 1 &&
                  CardDatabase.Get("63038").ThwConseq == 1 &&
                  CardDatabase.Get("63039").AtkConseq == 2 &&
                  CardDatabase.Get("63039").ThwConseq == 2,
                "문드래곤 결과 피해 1/1 · 문 나이트 2/2");

            // 인당 시작 위협(이미지 대조)
            Check(CardDatabase.Get("63030").BaseThreat == 3 &&
                  !CardDatabase.Get("63030").BaseThreatFixed &&
                  CardDatabase.Get("63030").Hazard == 1 &&
                  CardDatabase.Get("63030").Boost == 3,
                "핸드에 맞는 주먹 시작 위협 3[per_hero] · 위험 1 · 부스트 3");
            Check(CardDatabase.Get("63034").BaseThreat == 2 &&
                  !CardDatabase.Get("63034").BaseThreatFixed,
                "이중 배신 시작 위협 2[per_hero]");

            // 네메시스 수치(이미지 대조)
            Check(CardDatabase.Get("63029").Sch == 2 &&
                  CardDatabase.Get("63029").Atk == 2 &&
                  CardDatabase.Get("63029").Hp == 4 &&
                  CardDatabase.Get("63029").Quickstrike,
                "아카 암약2/공격2 · HP 4 · 신속");
            Check(CardDatabase.Get("63031").Atk == 2 &&
                  CardDatabase.Get("63031").Boost == 2,
                "핸드 카타나 공격력 +2 · 부스트 2");
            Check(CardDatabase.Get("63028").Boost == 2,
                "핸드의 세뇌 부스트 2");
            Check(CardDatabase.Get("63002").Surge &&
                  CardDatabase.Get("63003").Surge &&
                  CardDatabase.Get("63004").Surge,
                "닌자 3종 쇄도");

            // 확정 번역명
            Check(CardDatabase.Get("63002").Ko == "표창" &&
                  CardDatabase.Get("63004").Ko == "닌자 은신술" &&
                  CardDatabase.Get("63028").Ko == "핸드의 세뇌" &&
                  CardDatabase.Get("63034").Ko == "이중 배신",
                "확정 번역명(표창·닌자 은신술·핸드의 세뇌·이중 배신)");

            // 영웅 덱·프리콘
            HeroDeckInfo hd = CardDatabase.HeroDeck("elektra");
            Check(hd != null && hd.Obligation == "63028" &&
                  hd.NemesisMinion == "63029" && hd.NemesisScheme == "63030",
                "영웅 덱 = 의무 63028 · 네메시스 63029/63030");
            Check(CardDatabase.DeckCards("elektra-aggression").Count == 40,
                "프리콘 40장",
                CardDatabase.DeckCards("elektra-aggression").Count.ToString());

            // 셋업 — 닌자 덱 6장
            Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "elektra");
            ui.Chooser = p => 0;
            g.W116HeroSetup(g.Active);   // 셋업 훅이 이미 돌았으면 멱등
            Check(g.W116NinjaDeck(g.Active).Count == 6, "셋업: 닌자 덱 6장",
                g.W116NinjaDeck(g.Active).Count.ToString());

            // 형태 전환 — 닌자 훈련으로 1장 조우 덱행
            int encounterBefore = g.EncounterDeck.Count;
            g.Form = Form.Hero;
            g.W116AfterFormChange(g.Active, true);
            Check(g.W116NinjaDeck(g.Active).Count == 5 &&
                  g.EncounterDeck.Count == encounterBefore + 1,
                "닌자 훈련: 닌자 덱 5장 · 조우 덱 +1");

            // 악당 부스트 — 표창을 뒷면 부스트로 받아 두고 기본 공격 보너스 확인
            Card stars = g.W116NinjaDeck(g.Active)
                          .FirstOrDefault(c => c.Def.Code == "63002");
            if (stars == null)
            {
                stars = g.EncounterDeck.First(c => c.Def.Code == "63002");
                g.EncounterDeck.Remove(stars);
            }
            else g.W116NinjaDeck(g.Active).Remove(stars);
            g.SetAside.Remove(stars);
            g.W116GiveFacedownBoost(stars, "테스트");
            Check(g.Identity.FacedownBoosts.Contains(stars),
                "표창: 엘렉트라에게 뒷면 부스트로 지급");
            int handBefore = g.Hand.Count;
            ui.Chooser = p => p.Title == "살인 본능" ? -1 : 0;   // 부스트 능력을 취소하지 않는다
            int bonus = g.W116HeroBasicPowerBonus("공격");
            Check(!g.Identity.FacedownBoosts.Contains(stars) &&
                  g.W116NinjaDeck(g.Active).Contains(stars),
                "표창 부스트: 해결 뒤 닌자 덱으로 복귀");
            Check(g.Hand.Count == handBefore + 2,
                "표창 부스트: 카드 2장 드로우",
                g.Hand.Count + " vs " + (handBefore + 2));
            Check(bonus >= 0, "악당 부스트 보너스 계산", bonus.ToString());

            // 할인 1 — 무술가 아이덴티티면 신경 타격·수리검 -1
            Check(g.W116CostReduction(CardDatabase.Get("63019")) == 1 &&
                  g.W116CostReduction(CardDatabase.Get("63021")) == 1,
                "할인 1: 신경 타격·수리검 비용 -1");

            // 핸드와의 과거 — 손패 +1, 형태 전환 시 버림
            Card history = g.NewCard("63013");
            history.Owner = g.Active;
            history.Zone = Zone.Play;
            g.Play.Add(history);
            Check(g.W116HandBonus(g.Active) == 1, "핸드와의 과거: 손패 크기 +1");
            g.W116AfterFormChange(g.Active, false);
            Check(!g.Play.Contains(history),
                "핸드와의 과거: 형태 전환 뒤 버림");

            // 이중 배신 보상 — 연결 3장이 조우 덱 맨 위 10장에 섞임
            g.W116SetAsideLinked(g.Active);
            Card scheme = g.NewCard("63034");
            scheme.Owner = g.Active;
            scheme.Zone = Zone.Play;
            Check(g.W116PlayerSideSchemeReward(scheme, g.Active),
                "이중 배신: 보상 처리");
            int linkedInTop = g.EncounterDeck.Take(13)
                .Count(c => c.Def.Code == "63035" || c.Def.Code == "63036" ||
                            c.Def.Code == "63037");
            Check(linkedInTop == 3, "이중 배신: 연결 3장이 조우 덱 위쪽에 있음",
                linkedInTop.ToString());
        }
    }
}
