using System.Linq;
using MarvelChampionsPC.Engine;
using MarvelChampionsPC.Engine.Cards;
using MarvelChampionsPC.Engine.Cards.Handlers;

namespace MarvelChampionsPC.EngineTests
{
    public static partial class Program
    {
        private static void CoreAuditSection28Keep20261224(StubUi ui)
        {
            Section("전수조사 구간28 확정·판단·근사 킵 (2026-12-24)");
            ui.MultiChooser = null; ui.PayOverride = null; ui.Chooser = p => 0;

            // E1 챔피언·천재 특성 플레이 제한이 [[신비]]로 오인되지 않는다
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "nova", 28);
                g.Form = Form.Hero;
                Check(g.PlayBlockReason(g.NewCard("28010")) == null, "E1 노바는 챔피언 카드 플레이 가능");
                Check(g.PlayBlockReason(g.NewCard("28018")) == null, "E1 문걸 챔피언 허용");
                Game g2 = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "ironheart", 28);
                g2.Form = Form.AlterEgo;
                Check(g2.PlayBlockReason(g2.NewCard("29027")) == null, "E1 리리 천재 독창성 허용");
            }

            // E2 피드백 루프 등장 위협 / E3 전쟁을 불러라!
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "ironheart", 28);
                g.Form = Form.Hero;
                g.Hand.Clear(); g.Hand.Add(g.NewCard("01002"));   // [energy] 자원 카드
                Card loop = g.NewCard("29036");
                g.PutSideScheme(loop, "테스트", true);
                Check(loop.Threat >= 1, "E2 피드백 루프 등장 위협", loop.Threat.ToString());
            }
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "nova", 28);
                g.Form = Form.Hero;
                Card wild = g.NewCard("01020"); wild.Zone = Zone.Play; g.Play.Add(wild);   // [wild] 인쇄 카드
                Card scheme = g.NewCard("28022");
                g.PutSideScheme(scheme, "테스트", true);
                Check(!g.Play.Contains(wild) && scheme.Threat >= 1, "E3 전쟁을 불러라! 버리고 위협",
                    scheme.Threat.ToString());
                Check(CardDatabase.Get("28022").TextEn.Contains("discards 1 card"), "E3 본문 복원");
            }

            // E4 통제 불능 결제 자원 치환
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "ironheart", 28);
                g.Form = Form.Hero;
                Card hay = g.NewCard("29038"); hay.Host = g.Identity; g.Identity.Attachments.Add(hay);
                g.Hand.Clear(); g.Hand.Add(g.NewCard("01004"));   // [mental] 카드
                var opts = g.BuildPaymentOptions(null).Where(o => o.Source == "hand").ToList();
                Check(opts.Count > 0 && opts.All(o => o.Type == "energy"), "E4 손패 자원 전부 energy로 결제");
            }

            // E5 ★부스트 29031·29037
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "ironheart", 28);
                Card boost = g.NewCard("29031");
                new CyberneticEnhancementsBoostHandler().ResolveBoost(CardSystem.Runtime(g), boost, false);
                Check(g.Active.FacedownEncounters.Contains(boost), "E5 사이보그 기술 뒷면 조우 부여");
                g.Hand.Clear();
                g.Hand.Add(g.NewCard("01002")); g.Hand.Add(g.NewCard("01002"));
                Card zz = g.NewCard("29037");
                new ZzzaxBoostHandler().ResolveBoost(CardSystem.Runtime(g), zz, false);
                Check(g.Minions.Contains(zz), "E5 즈작스 부스트 교전 배치");
            }

            // E6/P3 노바 포스 해방 빌런 격파 + 격파 주체
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "nova", 28);
                g.Form = Form.Hero;
                g.Active.NovaForceThisRound = true;
                g.Identity.Exhausted = true;
                int hand = g.Hand.Count;
                g.Villain.Damage = g.Villain.MaxHp;
                g.VillainDefeated();
                Check(!g.Identity.Exhausted && g.Hand.Count == hand + 1, "E6 빌런 단계 격파 시 준비+드로우");
            }

            // E7 핀포인트 동료 격파 난입
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "ironheart", 28);
                g.Form = Form.Hero;
                Card pin = g.NewCard("29035"); pin.Zone = Zone.Play; g.Play.Add(pin);
                Card ally = g.NewCard("29014"); ally.Zone = Zone.Play; ally.Owner = g.Active; g.Play.Add(ally);
                ui.Chooser = p => 0;
                g.DefeatAlly(ally);
                Check(g.Active.Deck.Contains(ally) && pin.Exhausted, "E7 격파 동료를 핀포인트로 덱에 섞음");
            }

            // E8 즈작스 체력 동적 재계산
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "ironheart", 28);
                Card zz = g.NewCard("29037"); g.PutMinion(zz);
                int before = zz.MaxHp;
                Card energy = g.NewCard("01017"); energy.Zone = Zone.Play; g.Play.Add(energy);   // [energy] 인쇄
                g.RecalcIdentity();
                Check(zz.MaxHp == before + 1, "E8 에너지 카드 등장 시 최대 체력 +1",
                    before + "->" + zz.MaxHp);
            }

            // E9 모바일 경로 레벨 업 + 강인함은 2→3
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "ironheart", 28);
                g.Form = Form.Hero;
                g.Identity.Counters = 6;
                g.HeroSpecial();
                Check(g.HeroDef.Code == "29002a" && !g.Identity.Tough, "E9 버전1→2 레벨 업, 강인함 없음");
                g.Identity.Counters = 6;
                g.HeroSpecial();
                Check(g.HeroDef.Code == "29003a" && g.Identity.Tough, "E9 버전2→3 레벨 업, 강인함");
            }

            // E10 브론·독창성 자원 선택지
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "ironheart", 28);
                g.Form = Form.Hero;
                Card brawn = g.NewCard("29004"); brawn.Zone = Zone.Play; brawn.Exhausted = true; g.Play.Add(brawn);
                Card ing = g.NewCard("29027"); ing.Zone = Zone.Play; g.Play.Add(ing);
                var opts = g.BuildPaymentOptions(null);
                Check(opts.Any(o => o.Source == "w5brawn"), "E10 브론 자원 선택지");
                Check(opts.Any(o => o.Source == "upgrade" && o.Card == ing), "E10 독창성 자원 선택지");
            }

            // P1 천재적 착상 대납 발동
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "ironheart", 28);
                g.Form = Form.Hero;
                int counters = g.Identity.Counters; int hand = g.Hand.Count;
                g.W5FAfterResourceSpent(g.NewCard("29009"), g.Active, null);
                Check(g.Identity.Counters == counters + 1 && g.Hand.Count == hand + 1, "P1 대납이어도 천재적 착상 발동");
            }

            // P2 추진 제트 순찰 무시 (저지 아님)
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "ironheart", 28);
                g.Form = Form.Hero;
                Card patrol = g.NewCard("27160"); g.PutMinion(patrol);
                Card jets = g.NewCard("29013"); jets.Zone = Zone.Play; g.Play.Add(jets);
                g.Threat = 5;
                int threat = g.Threat;
                ui.Chooser = p => 0;
                new PropulsionJetsHandler().Activate(CardSystem.Runtime(g), jets);
                Check(g.Threat < threat, "P2 추진 제트는 순찰 중에도 메인 위협 제거",
                    threat + "->" + g.Threat);
            }
        }
    }
}
