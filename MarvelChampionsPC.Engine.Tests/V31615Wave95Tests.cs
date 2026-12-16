using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// Wave 9 — 블랙 팬서(슈리) 영웅 팩(코드 51).
    /// 실행은 사용자 몫(빌드/테스트 미실행 규칙). Program.cs 등록은 병합 시점에 한다:
    ///   V31615Wave95(ui);   // Wave 9 — 블랙 팬서(슈리)
    /// 데이터 43면 · 프리콘 40장 · 특별 능력 · 플레이어 부가 음모 · 구원 · 네메시스/모듈러.
    /// </summary>
    public static partial class Program
    {
        private static void V31615Wave95(StubUi ui)
        {
            Section("Wave 9 — 블랙 팬서(슈리) (코드 51)");

            string[] must =
            {
                "51001a", "51001b", "51002", "51003", "51004", "51005", "51006", "51007",
                "51008", "51009", "51010", "51011", "51012", "51013", "51014", "51015",
                "51016", "51017", "51018", "51019", "51020", "51021", "51022", "51023",
                "51024", "51025", "51026", "51027", "51028", "51029", "51030", "51031",
                "51032", "51033", "51034", "51035", "51036", "51037", "51038", "51039",
                "51040", "51041", "51042",
            };
            int missing = must.Count(c => !CardDatabase.All.ContainsKey(c));
            Check(missing == 0, "블랙 팬서(슈리) 카드 43면 등록", "없는 코드 " + missing);

            // 수치 — 히어로/일상
            var hero = CardDatabase.Get("51001a");
            Check(hero.Thw == 2 && hero.Atk == 1 && hero.Def == 2 && hero.Hp == 11 && hero.Hand == 5,
                "블랙 팬서 히어로 저지2/공격1/방어2 · HP 11 · 손패 5");
            Check(CardDatabase.Get("51001b").Hand == 6 && CardDatabase.Get("51001b").Rec == 4,
                "슈리 일상 손패 6 · 회복 4");
            Check(CardDatabase.Get("51002").Thw == 2 && CardDatabase.Get("51002").Atk == 2 &&
                  CardDatabase.Get("51002").Hp == 3, "티찰라 동료 2/2 · HP 3");
            Check(CardDatabase.Get("51006").Res.Count(r => r == "wild") == 2,
                "비브라늄 = 만능 자원 2");
            Check(CardDatabase.Get("51020").Restricted && CardDatabase.Get("51020").DefaultCounters == 2,
                "음파 소총(재판) = 제한 · 충전 2");
            Check(CardDatabase.Get("51016").BaseThreat == 4 && CardDatabase.Get("51017").BaseThreat == 6,
                "위장 잠입 시작 위협 4 고정 · 공감의 표시 6 고정");
            Check(CardDatabase.Get("51031").DefaultCounters == 4, "티찰라의 그림자 = 의심 카운터 4");
            Check(CardDatabase.Get("51038").DefaultCounters == 2, "표적 관측수 = 표적 카운터 2");
            Check(CardDatabase.Get("51032").Sch == 2 && CardDatabase.Get("51032").Atk == 0 &&
                  CardDatabase.Get("51032").Hp == 6 && CardDatabase.Get("51032").Boost == 3,
                "클로 암약2/공격0 · HP 6 · 부스트 3");
            Check(CardDatabase.Get("51034").Hp == 1 && CardDatabase.Get("51034").Amplify == 1,
                "M.U.S.I.C. HP 1 · 증폭 1");
            Check(CardDatabase.Get("51039").Sch == 1 && CardDatabase.Get("51039").Atk == 1 &&
                  CardDatabase.Get("51039").Hp == 17 && CardDatabase.Get("51039").Boost == 4,
                "조이스틱 암약1/공격1 · HP 17 · 부스트 4");
            Check(CardDatabase.Get("51037").ThwConseq == 2 && CardDatabase.Get("51037").AtkConseq == 0,
                "화이트 울프 결과 피해 저지2/공격0");
            Check(CardDatabase.Get("51036").Linked, "구원 = 연결 카드");

            // 영웅 덱·해금·팩 소유
            HeroDeckInfo hd = CardDatabase.HeroDeck("black-panther-shuri");
            Check(hd != null && hd.Obligation == "51031" && hd.NemesisMinion == "51032" &&
                  hd.NemesisScheme == "51033", "영웅 덱 = 의무 51031 · 네메시스 51032/51033");
            Check(CardDatabase.DeckCards("black-panther-shuri-justice").Count == 40,
                "프리콘 40장", CardDatabase.DeckCards("black-panther-shuri-justice").Count.ToString());
            Check(CardDatabase.PackOwner("51003") == "black-panther-shuri",
                "팩 소유 = black-panther-shuri", CardDatabase.PackOwner("51003"));
            var progress = new Progress();
            progress.ResetToDefault();
            Check(!progress.IsHeroUnlocked("black-panther-shuri") && !progress.IsHeroUnlocked("silk"),
                "초기화 시 블랙 팬서(슈리)·실크 잠김(Wave 9 익스 택1 보상)");

            // 셋업 — 프리콘 + 구원 따로 빼기
            Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "black-panther-shuri");
            ui.Chooser = p => 0;
            Check(g.Deck.Count + g.Hand.Count == 40, "셋업 덱+손패 40장",
                (g.Deck.Count + g.Hand.Count).ToString());
            Check(g.SetAside.Any(c => c.Def.Code == "51036"),
                "셋업: 공감의 표시가 덱에 있어 구원을 따로 빼 둠");

            // 특별 능력 — 팬서 클로(51011) 버리기 선택 시 피해 5 + 관통으로 강인함 제거
            Card claws = g.NewCard("51011");
            claws.Zone = Zone.Play;
            claws.Owner = g.Active;
            g.Play.Add(claws);
            g.Villain.Status |= Status.Tough;
            int villainDamageBefore = g.Villain.Damage;
            ui.Chooser = p => 0;   // 버린다 선택
            g.W95ResolveNewSpecial(claws);
            Check(!g.Play.Contains(claws), "팬서 클로 특별: 버리기 선택 시 플레이 영역을 떠남");
            Check(g.Villain.Damage >= villainDamageBefore + 5 || g.GameEnded,
                "팬서 클로 특별: 피해 2+3 적용");

            // 오코예 단계 보정
            Card aneka = g.NewCard("51022");
            aneka.Zone = Zone.Play;
            aneka.Owner = g.Active;
            g.Play.Add(aneka);
            int atkBefore = g.AllyAtk(aneka);
            g.W95OkoyeBonus[aneka] = 1;
            Check(g.AllyAtk(aneka) == atkBefore + 1, "오코예 보정: 동료 공격 +1");
            g.W95EndOfPhase();
            Check(g.AllyAtk(aneka) == atkBefore, "오코예 보정은 단계 종료 시 만료");

            // 공감의 표시 — 위협 이동 후 구원 전환
            Game g2 = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "black-panther-shuri");
            ui.Chooser = p => 0;
            Card empathy = g2.NewCard("51017");
            empathy.Zone = Zone.Play;
            empathy.Owner = g2.Active;
            empathy.Threat = 6;
            g2.SideSchemes.Add(empathy);
            Card minion = g2.NewCard("01182");   // 하이드라 병사(정예 아님)
            g2.PutMinion(minion, false);
            int minionHp = minion.MaxHp;
            g2.RemoveThreat(empathy, Math.Min(6, minionHp), "테스트");
            Check(minion.Threat >= Math.Min(6, minionHp) || !g2.Minions.Contains(minion),
                "공감의 표시: 제거한 위협이 하수인에 놓이거나 구원로 전환");
            if (!g2.Minions.Contains(minion))
            {
                Check(g2.Play.Contains(minion) && minion.Def.Kind == CardType.Ally,
                    "구원: 하수인이 동료로 전환");
                Check(g2.VictoryDisplay.Any(c => c.Def.Code == "51017"),
                    "공감의 표시가 승리 영역으로 이동");
            }

            // 의무 — 비용 +1, 카운터 제거
            Game g3 = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "black-panther-shuri");
            ui.Chooser = p => -1;
            Card obligation = g3.NewCard("51031");
            g3.W95ResolveObligation(obligation);
            Check(g3.Play.Contains(obligation) && obligation.Counters == 4,
                "티찰라의 그림자: 의심 카운터 4로 플레이 영역에 놓임");
            Check(g3.ComputeCost(CardDatabase.Get("51030")) == 1,
                "의무 비용 +1과 도라 밀라제 비용 무시가 함께 적용(3+1-3=1)",
                g3.ComputeCost(CardDatabase.Get("51030")).ToString());
            g3.W95ObligationAfterAct(g3.Active);
            Check(obligation.Counters == 3, "저지·공격·방어 뒤 의심 카운터 -1");

            // 목숨을 건 승부 — 손패 +1, 인당 시작 위협
            Card keeps = g3.NewCard("51041");
            keeps.Zone = Zone.Play;
            keeps.Threat = g3.SideSchemeBaseThreat(keeps);
            g3.SideSchemes.Add(keeps);
            Check(keeps.Threat == 3 * g3.PlayerCount, "목숨을 건 승부 시작 위협 3[per_hero]");
            Check(g3.W95HandBonus() == 1, "목숨을 건 승부 손패 +1");
            Card build = g3.NewCard("51026");
            Check(g3.SideSchemeBaseThreat(build) == 3 * g3.PlayerCount,
                "지원 구축 시작 위협 3[per_hero]");

            // 에너지 곤봉 장착 — 조이스틱 우선
            Game g4 = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "black-panther-shuri");
            ui.Chooser = p => 0;
            Card baton = g4.NewCard("51040");
            Check(g4.W95Attach(baton) && baton.Host == g4.Villain,
                "에너지 곤봉: 조이스틱이 없으면 빌런에게 장착");
            Check(g4.AttackHasPiercing(g4.Villain), "에너지 곤봉: 장착된 적 공격 관통");
        }
    }
}
