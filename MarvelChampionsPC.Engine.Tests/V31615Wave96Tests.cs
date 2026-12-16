using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// Wave 9 — 실크 영웅 팩(코드 52).
    /// 실행은 사용자 몫(빌드/테스트 미실행 규칙). Program.cs 등록은 병합 시점에 한다:
    ///   V31615Wave96(ui);   // Wave 9 — 실크 팩
    /// 데이터 39면 · 프리콘 40장 · 끼워 넣은 카드 · 의무 우회 · 아틀라스 성장.
    /// </summary>
    public static partial class Program
    {
        private static void V31615Wave96(StubUi ui)
        {
            Section("Wave 9 — 실크 팩 (코드 52)");

            string[] must =
            {
                "52001a", "52001b", "52002", "52003", "52004", "52005", "52006", "52007",
                "52008", "52009", "52010", "52011", "52012", "52013", "52014", "52015",
                "52016", "52017", "52018", "52019", "52020", "52021", "52022", "52023",
                "52024", "52025", "52026", "52027", "52028", "52029", "52030", "52031",
                "52032", "52033", "52034", "52035", "52036", "52037", "52038",
            };
            int missing = must.Count(c => !CardDatabase.All.ContainsKey(c));
            Check(missing == 0, "실크 팩 카드 39면 등록", "없는 코드 " + missing);

            // 수치 — 실크/신디 문
            var silk = CardDatabase.Get("52001a");
            Check(silk.Thw == 1 && silk.Atk == 2 && silk.Def == 3 && silk.Hp == 10 && silk.Hand == 5,
                "실크 저지1/공격2/방어3 · HP 10 · 손패 5");
            Check(CardDatabase.Get("52001b").Hand == 6 && CardDatabase.Get("52001b").Rec == 3,
                "신디 문 손패 6 · 회복 3");
            Check(CardDatabase.Get("52003").Ko == "실크 날아차기" && CardDatabase.Get("52003").Cost == 3,
                "실크 날아차기 = 비용 3");
            Check(CardDatabase.Get("52005").BaseThreat == 4, "특종을 잡아라 = 시작 위협 4 고정");
            Check(CardDatabase.Get("52020").DefaultCounters == 2 && CardDatabase.Get("52020").Restricted,
                "기절 총 = 제한 · 충전 카운터 2");
            Check(CardDatabase.Get("52031").Surge && CardDatabase.Get("52031").Qty == 3,
                "거미 신부를 사냥하다 = 쇄도 · 3장");
            Check(CardDatabase.Get("52035").Hp == 18 && CardDatabase.Get("52035").Atk == 3 &&
                  CardDatabase.Get("52035").Boost == 4,
                "아틀라스 HP 18 · 공격 3 · 부스트 4");
            Check(CardDatabase.Get("52036").BaseThreat == 5 && CardDatabase.Get("52036").Crisis,
                "무적으로 성장 = 시작 위협 5 고정 · 위기 아이콘");

            // 프리콘
            Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "silk");
            ui.Chooser = p => 0;
            Check(g.Deck.Count + g.Hand.Count == 40, "실크 프리콘 40장",
                (g.Deck.Count + g.Hand.Count).ToString());
            Check(g.W96IsSilkPlayer(g.Active), "실크 플레이어 판정");

            // 끼워 넣기 + 4장 제한
            Card t1 = g.NewCard("52031");
            g.W96TuckUnderIdentity(g.Active, t1, "테스트", false);
            Check(g.W96TuckedCount(g.Active) == 1, "끼워 넣은 카드 1장");
            for (int i = 0; i < 4; i++)
                g.W96TuckUnderIdentity(g.Active, g.NewCard("52037"), "테스트", false);
            Check(g.W96TuckedCount(g.Active) == 4, "끼워 넣은 카드 4장 제한",
                g.W96TuckedCount(g.Active).ToString());

            // 같은 조우 세트 판정
            Check(Game.W96SameSet(g.NewCard("52037"), g.NewCard("52038")), "같은 세트(growing_strong) 판정");
            Check(!Game.W96SameSet(g.NewCard("52013"), g.NewCard("52014")), "세트 없는 카드끼리는 같은 세트 아님");

            // 신디 문 일상 행동 — 끼워 넣은 카드 버리고 2장 뽑기, 라운드당 1회
            g.Form = Form.AlterEgo;
            int handBefore = g.Hand.Count;
            Check(g.W96AlterEgoSpecial(), "신디 문 일상 행동 발동");
            Check(g.Hand.Count == handBefore + 2 && g.W96TuckedCount(g.Active) == 3,
                "신디 문: 카드 2장 뽑고 끼워 넣은 카드 1장 버림");
            int handAfter = g.Hand.Count;
            g.W96AlterEgoSpecial();
            Check(g.Hand.Count == handAfter, "신디 문: 라운드당 1회 제한");

            // 의무(52028) 우회 — 플레이어 카드 효과 끼워 넣기는 의무 아래로
            Game g2 = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "silk");
            ui.Chooser = p => 0;
            Card overload = g2.NewCard("52028");
            Check(g2.W96ResolveObligation(overload), "실크 센스 과부하 공개 해결");
            g2.W96TuckUnderIdentity(g2.Active, g2.NewCard("52037"), "테스트", true);
            Check(g2.W96TuckedCount(g2.Active) == 0 &&
                  g2.W96ObligationTucked.TryGetValue(overload, out var under) && under.Count == 1,
                "의무 우회: 아이덴티티 대신 의무 아래에 끼워짐");
            g2.W96TuckUnderIdentity(g2.Active, g2.NewCard("52038"), "테스트", false);
            Check(g2.W96TuckedCount(g2.Active) == 1, "조우 효과 끼워 넣기는 의무 우회 대상 아님");

            // 몰룬 수치 — 끼워 넣은 카드 총수만큼 공격/암약 +1
            Card morlun = g2.NewCard("52029");
            Check(g2.W96MinionAtkBonus(morlun) == 1 && g2.W96MinionSchBonus(morlun) == 1,
                "몰룬: 끼워 넣은 카드 1장 → 공격·암약 +1");

            // 아틀라스 성장 — 카운터마다 체력 +2, 빌런 단계 종료 강제 반응
            Game g3 = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "silk");
            ui.Chooser = p => 0;
            Card atlas = g3.NewCard("52035");
            atlas.Zone = Zone.Play;
            atlas.MaxHp = atlas.Def.Hp;
            g3.Minions.Add(atlas);
            g3.W96PlaceGrowth(atlas, 3, "테스트");
            Check(atlas.Counters == 3 && atlas.MaxHp == 18 + 6, "아틀라스: 성장 3개 → 체력 +6",
                atlas.MaxHp.ToString());
            g3.W96EndOfVillainPhase();
            Check(atlas.Counters == 4, "아틀라스: 빌런 단계 종료 뒤 성장 카운터 +1");

            // 무적으로 성장 — 공개 시 위협 추가
            Card grow = g3.NewCard("52036");
            grow.Zone = Zone.Play;
            grow.Threat = 5;
            g3.SideSchemes.Add(grow);
            g3.W96GrowInvulnerableEnter(grow, true);
            Check(grow.Threat == 5 + 4, "무적으로 성장: 성장 카운터만큼 위협 추가",
                grow.Threat.ToString());

            // 스파이더 바이트 비용 감소 — 조종하는 [[테크]] 카드 수
            Game g4 = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "silk");
            ui.Chooser = p => 0;
            Card gun = g4.NewCard("52020");
            gun.Zone = Zone.Play;
            g4.Play.Add(gun);
            Check(g4.W96CostReduction(CardDatabase.Get("52014")) == 1,
                "스파이더 바이트: [[테크]] 1장 → 비용 -1");
            Check(g4.ComputeCost(CardDatabase.Get("52014")) == 2,
                "스파이더 바이트 실제 비용 3-1=2");

            // 요구 자원
            Check(Game.RequirementMixOf("52019") == "p" && Game.RequirementMixOf("52022") == "emp" &&
                  Game.RequirementMixOf("52034") == "m",
                "요구 자원: 싸울 준비 완료 [physical] · 스파이더맨 각 1개 · 재빠른 한마디 [mental]");
        }
    }
}
