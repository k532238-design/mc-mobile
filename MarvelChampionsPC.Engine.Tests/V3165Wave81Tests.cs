using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// Wave 8 — 아이스맨 영웅 팩(코드 46). 실행은 사용자 몫(빌드/테스트 미실행 규칙).
    /// 데이터 33면 · 프리콘 40장 · 동상 셋업/장착/회수 · 수치 감소 · 얼음 벽 · 완전 동결.
    /// </summary>
    public static partial class Program
    {
        private static void V3165Wave81(StubUi ui)
        {
            Section("Wave 8 — 아이스맨 영웅 팩 (코드 46)");

            string[] must =
            {
                "46001a", "46001b", "46002", "46003", "46004", "46005", "46006", "46007",
                "46008", "46009", "46010", "46011", "46012", "46013", "46014", "46015",
                "46016", "46017", "46018", "46019", "46020", "46021", "46022", "46023",
                "46024", "46025", "46026", "46027", "46028", "46029", "46030", "46031",
                "46032",
            };
            int missing = must.Count(c => !CardDatabase.All.ContainsKey(c));
            Check(missing == 0, "아이스맨 카드 33면 등록", "없는 코드 " + missing);

            Check(CardDatabase.Get("46001a").Atk == 2 && CardDatabase.Get("46001a").Thw == 1 &&
                  CardDatabase.Get("46001a").Def == 2 && CardDatabase.Get("46001a").Hp == 11 &&
                  CardDatabase.Get("46001a").Hand == 5,
                "아이스맨 히어로 2/1/2 · HP 11 · 손패 5");
            Check(CardDatabase.Get("46001b").Hand == 6 && CardDatabase.Get("46001b").Rec == 4,
                "바비 드레이크 손패 6 · 회복 4");
            Check(CardDatabase.Get("46002").Permanent && CardDatabase.Get("46002").Qty == 6,
                "동상 = 영속 · 6장");
            Check(CardDatabase.Get("46018").Kind == CardType.PlayerSideScheme &&
                  CardDatabase.Get("46018").BaseThreat == 2,
                "압박 유지 = 플레이어 부가 음모 · 시작 위협 인당 2");
            Check(CardDatabase.Get("46026").BaseThreat == 3 && CardDatabase.Get("46026").Accel == 1,
                "불장난 = 시작 위협 3 고정 · 가속 1");
            Check(CardDatabase.Get("46030").BaseThreat == 3 && CardDatabase.Get("46030").Crisis,
                "사우론은 살아 있다! = 시작 위협 3 고정 · 위기");

            Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "iceman");
            ui.Chooser = p => 0;
            Check(g.SetAside.Count(c => c.Def != null && c.Def.Code == "46002") == 6,
                "셋업: 동상 6장 따로 빼기",
                g.SetAside.Count(c => c.Def != null && c.Def.Code == "46002").ToString());
            Check(g.Deck.Count + g.Hand.Count == 40, "프리콘 덱 40장",
                (g.Deck.Count + g.Hand.Count).ToString());

            g.Form = Form.Hero;
            g.RecalcIdentity();
            int atkBefore = g.VillainAtk;
            int schBefore = g.VillainScheme;
            Check(g.W81AttachFrostbite(g.Villain, "테스트"), "동상 장착 성공");
            Check(g.VillainAtk == Math.Max(0, atkBefore - 1), "동상: 빌런 공격 -1",
                g.VillainAtk.ToString());
            Check(g.VillainScheme == Math.Max(0, schBefore - 1), "동상: 빌런 암약 -1",
                g.VillainScheme.ToString());
            Check(g.W81FrostbiteInPlay() == 1 && g.W81SetAsideFrostbite() == 5,
                "동상 수: 플레이 1 · 따로 빼 둔 5");
            g.W81AfterEnemyActivation(g.Villain);
            Check(g.W81FrostbiteInPlay() == 0 && g.W81SetAsideFrostbite() == 6,
                "동상: 활성화 뒤 따로 빼 두기");

            // 완전 동결 — 활성화 취소 + 동상 장착
            Card solid = g.NewCard("46007");
            solid.Zone = Zone.Play;
            solid.Host = g.Villain;
            g.Villain.Attachments.Add(solid);
            Check(g.W81FrozenSolidCancelsActivation(g.Villain), "완전 동결: 활성화 취소");
            Check(g.W81HasFrostbite(g.Villain), "완전 동결 뒤 동상 장착");
            g.W81EnemyLeavesPlay(g.Villain);
            Check(g.W81SetAsideFrostbite() == 6, "동상: 플레이를 떠나면 회수");

            // 얼음 벽 — 피해 누적 8이면 버리고 동상 장착
            Card wall = g.NewCard("46008");
            wall.Zone = Zone.Play;
            g.Play.Add(wall);
            // 사용자 결정(2026-12-13) — 강인함이 얼음 벽보다 먼저 소모된다.
            // 아이덴티티가 강인함 상태면 벽은 받지 않고(피해 누적 없음), 강인함이 막는다.
            g.AddStatus(g.Identity, Status.Tough, "강인함");
            Check(!g.W81IceWallAbsorbs(g.Active, g.Villain, 5) && wall.Damage == 0,
                "얼음 벽: 강인함 상태면 벽이 받지 않음(강인함 우선)");
            g.StripTough(g.Identity);
            Check(g.W81IceWallAbsorbs(g.Active, g.Villain, 5), "얼음 벽: 피해 5 대신 받기");
            Check(g.Play.Contains(wall) && wall.Damage == 5, "얼음 벽: 피해 누적 5");
            Check(g.W81IceWallAbsorbs(g.Active, g.Villain, 3), "얼음 벽: 피해 3 추가");
            Check(!g.Play.Contains(wall) && g.W81HasFrostbite(g.Villain),
                "얼음 벽: 8점 도달 시 버리고 동상 장착");

            // 눈 클론 — 저지 불가 · 업그레이드 장착 불가
            Card clone = g.NewCard("46003");
            Check(g.W81CannotThwart(clone) && g.W81CannotHaveUpgrades(clone),
                "눈 클론: 저지 불가 · 업그레이드 장착 불가");
            Check(g.W81SnowCloneConsequentialReduction(clone, g.Villain) == 1,
                "눈 클론: 동상 적 공격 시 결과 피해 -1");

            // 샤크걸 — 대상 업그레이드 수만큼 공격 +1
            Card shark = g.NewCard("46012");
            Check(g.W81SharkGirlAtkBonus(shark, g.Villain) == 1,
                "샤크걸: 동상 1장 장착 적에게 공격 +1");

            // 생명력 흡수(46031) — 활성화가 취소/대체되면 쇄도(사용자 보고 2026-12-13)
            // "인쇄된 체력이 가장 높은 하수인에게 장착합니다. 그 하수인은 당신을 상대로
            //  활성화합니다. 활성화한 하수인이 없으면 이 카드는 쇄도를 얻습니다."
            Card sauron = g.NewCard("46029");
            sauron.Zone = Zone.Play;
            sauron.MaxHp = sauron.Def.Hp;
            g.Minions.Add(sauron);
            int facedown = g.Active.FacedownEncounters.Count;

            // 기절 — 공격이 기절 제거로 대체되면 쇄도
            g.AddStatus(sauron, Status.Stunned, "기절");
            Check(g.W81LifeDrainAttach(g.NewCard("46031")), "생명력 흡수: 기절한 사우론에게 장착");
            Check(g.Active.FacedownEncounters.Count == facedown + 1 && !sauron.Stunned,
                "생명력 흡수: 기절로 활성화 취소 시 쇄도",
                g.Active.FacedownEncounters.Count.ToString());
            facedown = g.Active.FacedownEncounters.Count;

            // 혼란 — 일상 형태에서 암약이 혼란 제거로 대체되면 쇄도
            g.Form = Form.AlterEgo;
            g.RecalcIdentity();
            g.AddStatus(sauron, Status.Confused, "혼란");
            Check(g.W81LifeDrainAttach(g.NewCard("46031")), "생명력 흡수: 혼란한 사우론에게 장착");
            Check(g.Active.FacedownEncounters.Count == facedown + 1 && !sauron.Confused,
                "생명력 흡수: 혼란으로 활성화 취소 시 쇄도",
                g.Active.FacedownEncounters.Count.ToString());
            facedown = g.Active.FacedownEncounters.Count;
            g.Form = Form.Hero;
            g.RecalcIdentity();

            // 완전 동결 — 활성화 취소 시 쇄도
            Card solid2 = g.NewCard("46007");
            solid2.Zone = Zone.Play;
            solid2.Host = sauron;
            sauron.Attachments.Add(solid2);
            Check(g.W81LifeDrainAttach(g.NewCard("46031")), "생명력 흡수: 완전 동결된 사우론에게 장착");
            Check(g.Active.FacedownEncounters.Count == facedown + 1,
                "생명력 흡수: 완전 동결로 활성화 취소 시 쇄도",
                g.Active.FacedownEncounters.Count.ToString());
            facedown = g.Active.FacedownEncounters.Count;

            // 정상 활성화 — 쇄도 없음
            Check(g.W81LifeDrainAttach(g.NewCard("46031")), "생명력 흡수: 정상 사우론에게 장착");
            Check(g.Active.FacedownEncounters.Count == facedown,
                "생명력 흡수: 정상 활성화 시 쇄도 없음",
                g.Active.FacedownEncounters.Count.ToString());
        }
    }
}
