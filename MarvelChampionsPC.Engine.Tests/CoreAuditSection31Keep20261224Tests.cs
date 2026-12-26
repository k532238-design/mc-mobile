using System.Linq;
using MarvelChampionsPC.Engine;
using MarvelChampionsPC.Engine.Cards;
using MarvelChampionsPC.Engine.Cards.Handlers;

namespace MarvelChampionsPC.EngineTests
{
    public static partial class Program
    {
        private static void CoreAuditSection31Keep20261224(StubUi ui)
        {
            Section("전수조사 구간31 확정·판단·근사 킵 (2026-12-24)");
            ui.MultiChooser = null; ui.PayOverride = null; ui.Chooser = p => 0;

            // E1 붙어 있는 켈리는 조종 동료가 아니다 — 잠입으로 버려 패배하지 않음
            {
                Game g = NewSetup(ui, "sabretooth", Difficulty.Normal, "mystique", "colossus", 31);
                Card kelly = g.W6RobertKelly;
                Check(kelly != null && kelly.Host != null, "E1 켈리 부착 상태 셋업");
                // 다른 동료·서포트를 치워 켈리만 후보가 될 상황으로 만든다.
                foreach (Card c in g.Play.Where(c => c != kelly &&
                             (c.Def.Kind == CardType.Ally || c.Def.Kind == CardType.Support)).ToList())
                    g.Play.Remove(c);
                g.W6ShapeshifterEnteredHand(g.NewCard("32082"));
                Check(!g.GameEnded && g.AllPlay.Contains(kelly),
                    "E1 잠입이 붙어 있는 켈리를 버리지 않음");
                // 아발란체 소진 후보에서도 제외
                g.Identity.Exhausted = true;
                Card ally = g.NewCard("32089"); ally.Zone = Zone.Play; ally.MaxHp = ally.Def.Hp; g.Play.Add(ally);
                Card av = g.NewCard("32073"); g.PutMinion(av);
                g.W6AfterMinionAttackedResponse(av, false);
                Check(ally.Exhausted && !kelly.Exhausted, "E1 아발란체 소진 후보에서 켈리 제외");
            }

            // E2 자가 수리 — 침착 빌런의 대기 상태 카드까지 버림
            {
                Game g = NewSetup(ui, "project_wideawake", Difficulty.Expert, "sentinels", "colossus", 31);
                g.Villain.Status = Status.None;
                g.Villain.StunCards = 0; g.Villain.ConfuseCards = 0; g.Villain.ToughCards = 0;
                g.AddStatus(g.Villain, Status.Stunned, "기절");
                Check(g.Villain.StunCards == 1 && !g.Villain.Stunned,
                    "E2 침착 빌런 기절 대기 카드 1장", g.Villain.Def.Code + "/" + g.Villain.StunCards);
                new SelfRepairHandler().ResolveWhenRevealed(CardSystem.Runtime(g), g.NewCard("32097"));
                Check(g.Villain.StunCards == 0 && g.Villain.ConfuseCards == 0 && g.Villain.Tough,
                    "E2 자가 수리로 대기 카드까지 버리고 강인함");
            }

            // E3 무관용 작전 아래 포로는 납치 프로토콜로 되살아나지 않음
            {
                Game g = NewSetup(ui, "project_wideawake", Difficulty.Normal, "sentinels", "colossus", 31);
                Card captive = g.NewCard("32089"); captive.Zone = Zone.Play; captive.MaxHp = captive.Def.Hp;
                g.Play.Add(captive);
                Check(g.W6AllyDefeatedByEnemy(captive), "E3 적 공격 격파 동료가 무관용 작전 아래로");
                Check(captive.FaceDown && g.W6OperationZeroTolerance.Counters == 2,
                    "E3 뒷면으로 놓이고 카운터 2(셋업 1장 포함, 결정 사안 7)");
                // 정상 포로를 전부 치우면 뽑을 포로가 없어야 한다.
                foreach (Card c in g.SetAside.Where(c => c != captive &&
                             g.W6CaptiveCodes.Contains(c.Def.Code)).ToList())
                    g.SetAside.Remove(c);
                Check(g.W6TakeCaptive() == null, "E3 무관용 작전 아래 포로는 따로 놓인 포로가 아님");
                Check(g.W6OperationZeroTolerance.Counters == 2, "E3 카운터 그대로 유지");
            }

            // E4+A3+A4 미스티크 공격력 = 빌런 공격력 (안뜰 이중 가산 없음), 표시값도 동일
            {
                Game g = NewSetup(ui, "mansion_attack", Difficulty.Normal, "mystique", "colossus", 31);
                g.MainScheme = g.NewCard("32129b"); g.MainScheme.Zone = Zone.Play;
                int villainAtk = g.VillainAtk;
                Check(villainAtk == g.Villain.Def.Atk + 1, "E4 안뜰로 빌런 공격 +1", villainAtk.ToString());
                Card mystique = g.NewCard("32080"); g.PutMinion(mystique);
                Check(g.MinionAtk(mystique) == villainAtk, "A4 미스티크 표시 공격력 = 빌런 공격력",
                    g.MinionAtk(mystique) + "/" + villainAtk);
                Card pawn = g.NewCard("32073"); g.PutMinion(pawn);
                Check(g.MinionAtk(pawn) == pawn.Def.Atk + 1, "A3 안뜰 하수인 표시 공격력 +1");
                Card ally = g.NewCard("32089"); ally.Zone = Zone.Play; ally.MaxHp = 99; g.Play.Add(ally);
                g.Form = Form.Hero;
                g.MinionAttack(mystique, false, true, 0, false, ally);
                Check(ally.Damage == villainAtk, "E4 미스티크 실제 공격 피해 = 빌런 공격력",
                    ally.Damage + "/" + villainAtk);
            }

            // E5 데이터 — 쇼핑몰 부스트 아이콘 1
            Check(CardDatabase.Get("32088a").Boost == 1, "E5 32088a boost 1");

            // P2 빌런 장착물이 하수인에 붙으면 효과 꺼짐(임시 확정), 최대 체력 오차감 없음
            {
                Game g = NewSetup(ui, "master_mold", Difficulty.Normal, "zero_tolerance", "colossus", 31);
                Card minion = g.Minions.First();
                Card ai = g.NewCard("32095"); ai.Host = minion; minion.Attachments.Add(ai);
                Check(g.W6RetaliateBonus(minion) == 0, "P2 학습 AI가 하수인에 붙으면 보복 없음");
                Card armor = g.NewCard("32096"); armor.Host = minion; minion.Attachments.Add(armor);
                int hpBefore = minion.MaxHp;
                g.W6OnHpAttachmentDiscarded(armor, minion);
                Check(minion.MaxHp == hpBefore, "P2 적응형 장갑이 하수인에서 버려져도 최대 체력 안 깎임");
                Card ai2 = g.NewCard("32095"); ai2.Host = g.Villain; g.Villain.Attachments.Add(ai2);
                Check(g.W6RetaliateBonus(g.Villain) == 1, "P2 학습 AI가 빌런에 붙으면 보복 1");
            }

            // P3 무관용 작전 동적 영속 — 버리기 경로에서도 이탈 불가
            {
                Game g = NewSetup(ui, "project_wideawake", Difficulty.Normal, "sentinels", "colossus", 31);
                Card ozt = g.W6OperationZeroTolerance;
                Check(g.W6OztPermanent && g.W6IsPermanentCard(ozt), "P3 무관용 작전 영속 판정");
                g.DiscardFromPlay(ozt, "테스트");
                Check(g.SideSchemes.Contains(ozt), "P3 영속이라 버려지지 않음");
            }

            // A1 아트리움 완료 시 침착 대기 카드 즉시 전환
            {
                Game g = NewSetup(ui, "mansion_attack", Difficulty.Normal, "mystique", "colossus", 31);
                g.MainScheme = g.NewCard("32126b"); g.MainScheme.Zone = Zone.Play;
                g.Identity.Status &= ~Status.Stunned;
                g.Identity.StunCards = 1;
                g.W6MansionMainCompleted("32126b");
                Check(g.Identity.Stunned, "A1 침착 오라 상실 시 대기 카드가 기절로 전환");
            }

            // A2 탐색 등 드로우 아닌 경로로 손에 들어온 잠입도 다음 선택 창에서 발동
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "colossus", 31);
                Card support = g.NewCard("01092"); support.Zone = Zone.Play; g.Play.Add(support);
                foreach (Card c in g.Play.Where(c => c != support &&
                             (c.Def.Kind == CardType.Ally || c.Def.Kind == CardType.Support)).ToList())
                    g.Play.Remove(c);
                Card inf = g.NewCard("32082"); inf.Zone = Zone.Hand; g.Hand.Add(inf);
                var prompt = new ChoicePrompt { Title = "테스트" };
                prompt.Add("확인");
                g.Choose(prompt);
                Check(!g.Play.Contains(support), "A2 손에 직접 들어온 잠입 강제 반응 발동");
            }

            // A5 붐붐 폭탄 카운터는 일반 Counters와 분리
            {
                Game g = NewSetup(ui, "project_wideawake", Difficulty.Normal, "sentinels", "colossus", 31);
                Card boom = g.NewCard("32090"); boom.Zone = Zone.Play; boom.MaxHp = boom.Def.Hp; g.Play.Add(boom);
                g.Villain.Counters = 5;
                g.Villain.Status &= ~Status.Tough; g.Villain.ToughCards = 0;
                int dmgBefore = g.Villain.Damage;
                g.W6AfterAllyAttackResponse(boom, g.Villain);
                Check(g.Villain.BombCounters == 1 && g.Villain.Counters == 5,
                    "A5 폭탄 카운터 전용 필드에 쌓임");
                g.W6BoomBoomEndOfPlayerPhase();
                Check(g.Villain.BombCounters == 0 && g.Villain.Counters == 5 &&
                      g.Villain.Damage == dmgBefore + 2,
                    "A5 단계 끝 폭탄만 제거해 피해 2, 일반 카운터 유지");
            }

            // 본문 무효 — 미스티크 차단·형제단 신속
            {
                Game g = NewSetup(ui, "mansion_attack", Difficulty.Normal, "mystique", "colossus", 31);
                Card mystique = g.NewCard("32080"); g.PutMinion(mystique);
                Check(g.W6MystiqueBlocksVillain, "본문 무효 전 미스티크 빌런 공격 차단");
                g.VivianBlankedCards.Add(mystique);
                Check(!g.W6MystiqueBlocksVillain, "본문 무효면 미스티크 차단 없음");
                Card brotherhood = g.NewCard("32079"); brotherhood.Zone = Zone.Play;
                g.SideSchemes.Add(brotherhood);
                Card av = g.NewCard("32073"); g.PutMinion(av);
                Check(g.W6BrotherhoodQuickstrike(av), "형제단 음모로 신속 획득");
                g.VivianBlankedCards.Add(brotherhood);
                Check(!g.W6BrotherhoodQuickstrike(av), "형제단 음모 본문 무효면 신속 없음");
            }
        }
    }
}
