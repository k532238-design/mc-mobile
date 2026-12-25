using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// 2026-12-24 — 팀업 카드 플레이 조건 전수 수정 회귀.
    /// Wave63 W63TeamUpCharactersInPlay에 케이스가 없던 팀업 카드(군집 전술 12020/13020 제보 ·
    /// 타노스의 딸들 22022 · 둘이서 세상을 마주하다 23024 · 미녀와 도둑 37019/38020 ·
    /// 슈퍼 스파이들 50024)가 default true라 두 캐릭터 없이도 써지던 버그.
    /// 이제 36장 전부 케이스가 있고, 케이스 없는 팀업 카드는 default에서 막힌다.
    /// </summary>
    public static partial class Program
    {
        private static void TeamUpPlayCondition(StubUi ui)
        {
            Section("팀업 카드 플레이 조건 전수 (2026-12-24)");

            // 전수 — 두 캐릭터가 아무도 없는 판(스파이더맨 솔로)에서는 36장 전부 거짓이어야 한다.
            string[] teamUp36 =
            {
                "12020", "13020", "14018", "15018", "16020", "16048", "22022", "23024",
                "27019", "27050", "32021", "32050", "33023", "34023", "34035", "35023",
                "37019", "38020", "40026", "41020", "42021", "44031", "47022", "50024",
                "51025", "52024", "54022", "54023", "59026", "60031", "60055", "61027",
                "62023", "62024", "63027", "64024",
            };
            Game solo = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            var wronglyTrue = teamUp36.Where(c => solo.W63TeamUpCharactersInPlay(c)).ToList();
            Check(wronglyTrue.Count == 0,
                "팀업 36장 전부 두 캐릭터 없으면 플레이 불가 판정",
                "참으로 나온 코드: " + string.Join(",", wronglyTrue));
            Check(solo.W63TeamUpCharactersInPlay("01001a"),
                "팀업이 아닌 코드는 default에서 막지 않음");

            // 군집 전술 — 앤트맨만 있으면 불가, 와스프 동료가 있으면 가능(제보 재현).
            Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "ant-man");
            g.Form = Form.Hero;
            Card swarm = g.NewCard("12020");
            string block = g.PlayBlockReason(swarm);
            Check(block != null && block.Contains("팀업"),
                "군집 전술(12020): 앤트맨만 있으면 플레이 불가", block ?? "(막히지 않음)");
            PutPlay(g, "12002");   // 와스프 동료
            Check(g.PlayBlockReason(swarm) == null,
                "군집 전술(12020): 와스프 동료가 있으면 플레이 가능",
                g.PlayBlockReason(swarm) ?? "");
            // 자이언트 면(HeroDef 12001c)에서도 앤트맨으로 센다.
            g.HeroDef = CardDatabase.Get("12001c");
            Check(g.W63TeamUpCharactersInPlay("12020"),
                "군집 전술: 자이언트 면에서도 앤트맨으로 셈");
            g.HeroDef = CardDatabase.Get("12001a");
            // 일상 형태여도 아이덴티티는 캐릭터로 센다(히어로 행동 차단은 별도 검사 몫).
            g.Form = Form.AlterEgo;
            Check(g.W63TeamUpCharactersInPlay("12020"),
                "군집 전술: 일상 형태여도 앤트맨으로 셈");

            // 타노스의 딸들 — 가모라만 있으면 불가, 네뷸라 동료가 있으면 가능.
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "gamora");
            g.Form = Form.Hero;
            Card daughters = g.NewCard("22022");
            Check(g.PlayBlockReason(daughters) != null,
                "타노스의 딸들(22022): 가모라만 있으면 플레이 불가",
                g.PlayBlockReason(daughters) ?? "(막히지 않음)");
            PutPlay(g, "18002");   // 네뷸라 동료
            Check(g.PlayBlockReason(daughters) == null,
                "타노스의 딸들(22022): 네뷸라 동료가 있으면 플레이 가능",
                g.PlayBlockReason(daughters) ?? "");

            // 둘이서 세상을 마주하다 — 아이언맨만 있으면 불가, 워 머신 동료가 있으면 가능.
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "iron-man");
            g.Form = Form.Hero;
            Card two = g.NewCard("23024");
            Check(g.PlayBlockReason(two) != null,
                "둘이서 세상을 마주하다(23024): 아이언맨만 있으면 플레이 불가",
                g.PlayBlockReason(two) ?? "(막히지 않음)");
            PutPlay(g, "01030");   // 워 머신 동료
            Check(g.PlayBlockReason(two) == null,
                "둘이서 세상을 마주하다(23024): 워 머신 동료가 있으면 플레이 가능",
                g.PlayBlockReason(two) ?? "");

            // 미녀와 도둑 — 갬빗만 있으면 불가, 로그 동료가 있으면 가능.
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "gambit");
            g.Form = Form.Hero;
            Card beauty = g.NewCard("37019");
            Check(g.PlayBlockReason(beauty) != null,
                "미녀와 도둑(37019): 갬빗만 있으면 플레이 불가",
                g.PlayBlockReason(beauty) ?? "(막히지 않음)");
            PutPlay(g, "37002");   // 로그 동료
            Check(g.PlayBlockReason(beauty) == null,
                "미녀와 도둑(37019): 로그 동료가 있으면 플레이 가능",
                g.PlayBlockReason(beauty) ?? "");

            // 슈퍼 스파이들 — 히어로 형태 검사만 있던 카드. 마리아 힐만 있으면 불가,
            // 닉 퓨리 동료가 있으면 가능.
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "maria-hill");
            g.Form = Form.Hero;
            Card spies = g.NewCard("50024");
            Check(g.PlayBlockReason(spies) != null,
                "슈퍼 스파이들(50024): 마리아 힐만 있으면 플레이 불가",
                g.PlayBlockReason(spies) ?? "(막히지 않음)");
            PutPlay(g, "50002");   // 닉 퓨리 동료
            Check(g.PlayBlockReason(spies) == null,
                "슈퍼 스파이들(50024): 닉 퓨리 동료가 있으면 플레이 가능",
                g.PlayBlockReason(spies) ?? "");

            // 둘이서 세상을 마주하다 준비 대상 — 아이언맨 아이덴티티와 워 머신 동료가 준비되고,
            // 스파이더맨은 준비되지 않는다(2026-12-24: 준비 대상에 01001이 잘못 들어가 있던 버그).
            g = NewDuo(ui, "rhino", Difficulty.Normal, "bomb_scare", "iron-man", "spider-man");
            PlayerState iron = g.Players[0], spider = g.Players[1];
            iron.Form = Form.Hero;
            spider.Form = Form.Hero;
            Card warMachine = PutPlayFor(g, iron, "01030");   // 워 머신 동료
            iron.Identity.Exhausted = true;
            warMachine.Exhausted = true;
            spider.Identity.Exhausted = true;
            Card twoCard = GiveCard(g, "23024");
            ui.Chooser = p => 0;
            g.PlayCard(twoCard);
            Check(!iron.Identity.Exhausted,
                "둘이서 세상을 마주하다: 아이언맨 아이덴티티 준비");
            Check(!warMachine.Exhausted,
                "둘이서 세상을 마주하다: 워 머신 동료 준비");
            Check(spider.Identity.Exhausted,
                "둘이서 세상을 마주하다: 스파이더맨은 준비되지 않음");

            // 소울 시스터즈 준비·치료 대상 — 스톰 아이덴티티도 준비·치료된다
            // (2026-12-24: 스톰 동료 34021만 보고 아이덴티티 36001a가 빠져 있던 버그).
            g = NewDuo(ui, "rhino", Difficulty.Normal, "bomb_scare", "phoenix", "storm");
            PlayerState phoenix = g.Players[0], storm = g.Players[1];
            phoenix.Form = Form.Hero;
            storm.Form = Form.Hero;
            phoenix.Identity.Exhausted = true;
            storm.Identity.Exhausted = true;
            storm.Identity.Damage = 3;
            Card sisters = GiveCard(g, "34035");
            ui.Chooser = p => 0;
            g.PlayCard(sisters);
            Check(!storm.Identity.Exhausted,
                "소울 시스터즈: 스톰 아이덴티티 준비");
            Check(storm.Identity.Damage == 1,
                "소울 시스터즈: 스톰 아이덴티티 피해 2 치료",
                storm.Identity.Damage.ToString());

            // 비상하는 마음 준비 대상 — 엔젤·사일록 아이덴티티도 준비된다
            // (2026-12-24: AllPlay만 돌아 아이덴티티가 준비되지 않던 버그).
            g = NewDuo(ui, "rhino", Difficulty.Normal, "bomb_scare", "angel", "psylocke");
            PlayerState angel = g.Players[0], psylocke = g.Players[1];
            angel.Form = Form.Hero;
            psylocke.Form = Form.Hero;
            angel.Identity.Exhausted = true;
            psylocke.Identity.Exhausted = true;
            Card hearts = GiveCard(g, "42021");
            ui.Chooser = p => 0;
            g.PlayCard(hearts);
            Check(!angel.Identity.Exhausted,
                "비상하는 마음: 엔젤 아이덴티티 준비");
            Check(!psylocke.Identity.Exhausted,
                "비상하는 마음: 사일록 아이덴티티 준비");
        }
    }
}
