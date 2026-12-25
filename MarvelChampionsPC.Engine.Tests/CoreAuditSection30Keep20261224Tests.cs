using System.Linq;
using MarvelChampionsPC.Engine;
using MarvelChampionsPC.Engine.Cards;
using MarvelChampionsPC.Engine.Cards.Handlers;

namespace MarvelChampionsPC.EngineTests
{
    public static partial class Program
    {
        private static void CoreAuditSection30Keep20261224(StubUi ui)
        {
            Section("전수조사 구간30 확정·판단·근사 킵 (2026-12-24)");
            ui.MultiChooser = null; ui.PayOverride = null; ui.Chooser = p => 0;

            // E1 세이버투스 III 보복은 1 (이중 합산 금지)
            {
                Game g = NewSetup(ui, "sabretooth", Difficulty.Expert, "brotherhood", "colossus", 30);
                Check(g.Villain.Def.Code == "32061" || g.Villain.Def.Code == "32062",
                    "E1 전문가 세이버투스 단계", g.Villain.Def.Code);
                Card iii = g.NewCard("32062");
                Check(iii.Def.Retaliate == 1 && g.W6RetaliateBonus(iii) == 0,
                    "E1 인쇄 보복 1에 수동 보정 중복 없음");
            }

            // E2 텔레파시 구속 — 정신 2아이콘 카드 1장으로 지불 가능
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "shadowcat", 30);
                g.Form = Form.Hero;
                Card restraint = g.NewCard("32059");
                restraint.Host = g.Identity; restraint.Zone = Zone.Play;
                g.Identity.Attachments.Add(restraint); g.Play.Add(restraint);
                g.Hand.Clear(); g.Hand.Add(g.NewCard("32023"));   // [mental][mental]
                new TelepathicRestraintActivateHandler().Activate(CardSystem.Runtime(g), restraint);
                Check(!g.Identity.Attachments.Contains(restraint), "E2 정신 2아이콘 1장으로 구속 버림");
            }

            // E3 로버트 켈리 — 플레이어 효과 회복·장착 금지, 조우 효과 회복 허용
            {
                Game g = NewSetup(ui, "sabretooth", Difficulty.Normal, "brotherhood", "colossus", 30);
                Card kelly = g.W6RobertKelly;
                Check(kelly != null, "E3 켈리 셋업");
                kelly.Damage = 3;
                g.Heal(kelly, 2);
                Check(kelly.Damage == 3, "E3 플레이어 카드 효과로 회복 불가");
                g.HealByEncounterEffect(kelly, 2);
                Check(kelly.Damage == 1, "E3 조우 효과(응급 상황) 회복 허용");
                Check(g.MtsCannotHaveCardsAttached(kelly), "E3 플레이어 카드 장착 후보 제외");
            }

            // E4 강력한 펀치 — 보복 발동 + 위상 상태 강제 전환
            {
                Game g = NewSetup(ui, "sabretooth", Difficulty.Expert, "brotherhood", "shadowcat", 30);
                g.Form = Form.Hero;
                g.W6FlipMassForm("테스트");   // 고체 → 위상
                Check(g.W6Phased, "E4 위상 상태 준비");
                g.Hand.Clear();
                g.Hand.Add(g.NewCard("32014"));
                g.Hand.Add(g.NewCard("32052")); g.Hand.Add(g.NewCard("32053")); g.Hand.Add(g.NewCard("32054"));
                Card shield = g.NewCard("04103"); shield.Host = g.Villain; g.Villain.Attachments.Add(shield);   // 보복 1 부여
                int dmgBefore = g.Identity.Damage;
                var offers = g.W6AttackInterruptOffers(new int[] { 3 }, g.Villain);
                var punch = offers.FirstOrDefault(o => o.Code == "32014");
                Check(punch != null && punch.Available(), "E4 강력한 펀치 제안");
                if (punch != null) punch.Use();
                Check(g.Identity.Damage == dmgBefore + 1, "E4 보복 1 발동",
                    g.Identity.Damage + "/" + dmgBefore);
                Check(g.W6Solid, "E4 공격 뒤 위상 → 고체 강제 전환");
            }

            // E5 방탄 수호자 — 강인함 없으면 플레이 불가
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "colossus", 30);
                g.Form = Form.Hero;
                g.Identity.Status &= ~Status.Tough; g.Identity.ToughCards = 0;
                Check(g.PlayBlockReason(g.NewCard("32009")) != null, "E5 강인함 없으면 방탄 수호자 불가");
                g.AddStatus(g.Identity, Status.Tough, "강인함");
                Check(g.PlayBlockReason(g.NewCard("32009")) == null, "E5 강인함 있으면 플레이 가능");
            }

            // E6 키티 프라이드 위상 제어 — 일상 능력 경로(모바일 포함)
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "shadowcat", 30);
                g.Form = Form.AlterEgo;
                Check(g.W6Solid, "E6 고체 상태로 시작");
                g.AlterEgoSpecial();
                Check(g.W6Phased, "E6 위상 제어로 질량 형태 전환");
            }

            // E7 위상 타격으로 경호 무시 뒤 정밀 제어 제안
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "shadowcat", 30);
                g.Form = Form.Hero;
                g.W6FlipMassForm("테스트");   // 위상
                Card acute = g.NewCard("32034"); acute.Zone = Zone.Play; g.Play.Add(acute);
                Card pawn = g.NewCard("32058"); g.PutMinion(pawn);   // 경호·순찰
                int pawnHp = pawn.MaxHp;
                g.Hand.Clear();
                Card strike = g.NewCard("32038"); g.Hand.Add(strike);
                g.Hand.Add(g.NewCard("32052")); g.Hand.Add(g.NewCard("32053")); g.Hand.Add(g.NewCard("32054"));
                ui.Chooser = p => 0;
                g.PlayCard(strike);
                Check(acute.Exhausted && pawn.Damage >= 2, "E7 이벤트 경유 경호 무시 뒤 정밀 제어 발동",
                    acute.Exhausted + "/" + pawn.Damage + "/" + pawnHp);
            }

            // P2 화이트 퀸 — 실제 혼란 상태 카드, 떠나도 남음
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "shadowcat", 30);
                g.Form = Form.Hero;
                Card queen = g.NewCard("32056"); g.PutMinion(queen);
                Check(g.Identity.Confused && g.Identity.ConfuseCards >= 1,
                    "P2 교전 시 혼란 상태 카드 놓임", g.Identity.ConfuseCards.ToString());
                g.DefeatMinion(queen);
                Check(g.Identity.Confused, "P2 화이트 퀸이 떠나도 혼란 카드 남음");
            }

            // A1 향수병 제거 영역 목록
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "colossus", 30);
                g.Form = Form.AlterEgo; g.Identity.Exhausted = false;
                Card home = g.NewCard("32025");
                ui.Chooser = p => 0;
                g.W6ResolveObligation(home);
                Check(g.RemovedFromGame.Contains(home), "A1 향수병이 제거 영역 목록에 들어감");
            }

            // A2 저거너트 부스트 본문 무효
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "colossus", 30);
                Card jug = g.NewCard("32026");
                g.BoostCards.Add(jug);
                Check(g.W6BoostGrantsOverkill() && g.W6BoostGrantsPiercing(), "A2 부스트 압살·관통 부여");
                g.VivianBlankedCards.Add(jug);
                Check(!g.W6BoostGrantsOverkill() && !g.W6BoostGrantsPiercing(), "A2 본문 무효면 부여 없음");
                g.BoostCards.Clear();
            }

            // 번역·데이터 — 32028 리터럴 \n 없음
            Check(!CardDatabase.Get("32028").Text.Contains("\\n"), "데이터 32028 줄바꿈 정상");

            ui.Chooser = p => 0;
        }
    }
}
