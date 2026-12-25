using System;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>전수조사 구간48 부분작업 B — E4·E5·E7·E8·E9·E11 (2026-12-25).</summary>
    public static partial class Program
    {
        private static Game S48BGame(StubUi ui, string hero)
        {
            ui.MultiChooser = null; ui.PayOverride = null; ui.Chooser = p => 0;
            Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", hero, 48);
            g.Form = Form.Hero;
            g.RecalcIdentity();
            return g;
        }

        private static Card S48BPlay(Game g, string code)
        {
            Card c = g.NewCard(code);
            c.Zone = Zone.Play;
            c.Owner = g.Active;
            if (c.Def.Kind == CardType.Ally) c.MaxHp = Math.Max(1, c.Def.Hp);
            g.Play.Add(c);
            return c;
        }

        private static void CoreAuditSection48B20261225(StubUi ui)
        {
            Section("전수조사 구간48 B (E4·E5·E7·E8·E9·E11)");

            // E4 50040 퓨리의 비행차 — [[비행]]이 라운드 끝까지 특성 재계산을 버틴다
            {
                Game g = S48BGame(ui, "nick-fury");
                Card suit = g.W91SuitOf(g.Active);
                Check(suit != null, "E4 닉 퓨리 슈트 셋업");
                suit.Threat = 2;
                Card car = S48BPlay(g, "50040");
                g.Identity.Exhausted = true;
                g.W91FlyingCar(car);
                Check(g.HasTrait(g.Identity, "Aerial"), "E4 50040 사용 직후 [[비행]]");
                g.RefreshGrantedTraits();
                Check(g.HasTrait(g.Identity, "Aerial"),
                    "E4 50040 특성 재계산 뒤에도 [[비행]] 유지(라운드 끝까지)");
                Check(suit.Threat == 1 && !g.Identity.Exhausted,
                    "E4 50040 슈트 위협 1 제거·닉 퓨리 준비");
                g.Round++;
                g.RefreshGrantedTraits();
                Check(!g.HasTrait(g.Identity, "Aerial"), "E4 50040 다음 라운드에는 [[비행]] 소멸");
            }
            {
                // 본문 무효면 발동하지 않는다
                Game g = S48BGame(ui, "nick-fury");
                Card suit = g.W91SuitOf(g.Active);
                suit.Threat = 2;
                Card car = S48BPlay(g, "50040");
                g.VivianBlankedCards.Add(car);
                g.W91FlyingCar(car);
                Check(!g.HasTrait(g.Identity, "Aerial") && suit.Threat == 2 && !car.Exhausted,
                    "E4 50040 본문 무효면 비행·위협 제거 없음");
            }

            // E5 50046 비밀 요원 — 구 웨이브 준비 카드(08024) 해결에도 발동
            {
                Game g = S48BGame(ui, "nick-fury");
                Card suit = g.W91SuitOf(g.Active);
                suit.Threat = 0;
                S48BPlay(g, "50046");
                Card prep = S48BPlay(g, "08024");
                g.Threat = 3;
                bool ok = g.TriggerPreparation("08024", "구간48B 테스트");
                Check(ok && g.Discard.Contains(prep), "E5 08024 준비 카드 해결·버림");
                Check(g.Threat == 2 && suit.Threat == 1,
                    "E5 50046 구 준비 카드에도 발동(메인 위협 1을 슈트로 이동)",
                    "threat=" + g.Threat + " suit=" + suit.Threat);
            }
            // E5 50058 마스터 플랜 — 구 웨이브 준비 카드를 손으로 반환
            {
                Game g = S48BGame(ui, "nick-fury");
                Card plan = S48BPlay(g, "50058");
                Card prep = S48BPlay(g, "08024");
                g.TriggerPreparation("08024", "구간48B 테스트");
                Check(g.Hand.Contains(prep) && g.Discard.Contains(plan),
                    "E5 50058 구 준비 카드도 손으로 반환");
            }
            // E5 웨이브 9 준비 카드는 한 번만 발동(이중 발동 방지)
            {
                Game g = S48BGame(ui, "nick-fury");
                Card suit = g.W91SuitOf(g.Active);
                suit.Threat = 0;
                S48BPlay(g, "50046");
                Card prep = S48BPlay(g, "50042");
                g.Threat = 3;
                g.W91DiscardPreparation(prep, g.Active);
                Check(g.Threat == 2 && suit.Threat == 1,
                    "E5 50046 웨이브9 준비 카드에 이중 발동 없음",
                    "threat=" + g.Threat + " suit=" + suit.Threat);
            }
            {
                // 본문 무효인 비밀 요원은 발동하지 않는다
                Game g = S48BGame(ui, "nick-fury");
                Card suit = g.W91SuitOf(g.Active);
                suit.Threat = 0;
                Card agent = S48BPlay(g, "50046");
                g.VivianBlankedCards.Add(agent);
                S48BPlay(g, "08024");
                g.Threat = 3;
                g.TriggerPreparation("08024", "구간48B 테스트");
                Check(g.Threat == 3 && suit.Threat == 0,
                    "E5 50046 본문 무효면 구 준비 카드에도 발동 없음");
            }

            // E7 50018 벨레로폰 — 강인함 전부 제거 후 피해 3
            {
                Game g = S48BGame(ui, "maria-hill");
                Card ship = S48BPlay(g, "50018");
                ship.Counters = 3;
                g.Villain.ToughCards = 2;
                g.Villain.Status |= Status.Tough;
                Card minion = g.NewCard("49038");
                minion.Zone = Zone.Play;
                minion.MaxHp = Math.Max(1, minion.Def.Hp);
                minion.EngagedWith = g.Active;
                minion.ToughCards = 2;
                minion.Status |= Status.Tough;
                g.Minions.Add(minion);
                int villainHp = g.Villain.MaxHp - g.Villain.Damage;
                g.W91Bellerophon(ship);
                Check(!g.Villain.Tough && g.Villain.ToughCards == 0 &&
                      g.Villain.MaxHp - g.Villain.Damage == villainHp - 3,
                    "E7 50018 빌런 강인함 2장 전부 제거 후 피해 3");
                Check(!minion.Tough && minion.ToughCards == 0 && minion.Damage == 3,
                    "E7 50018 교전 하수인 강인함 2장 전부 제거 후 피해 3");
            }
            {
                Game g = S48BGame(ui, "maria-hill");
                Card ship = S48BPlay(g, "50018");
                ship.Counters = 3;
                g.VivianBlankedCards.Add(ship);
                g.Villain.ToughCards = 2;
                g.Villain.Status |= Status.Tough;
                g.W91Bellerophon(ship);
                Check(g.Villain.Tough && g.Villain.Damage == 0 && ship.Counters == 3,
                    "E7 50018 본문 무효면 강인함·피해·카운터 변화 없음");
            }

            // E8 50019 더글러스 — 위기 아이콘 무시하고 메인 위협 실제 감소
            {
                Game g = S48BGame(ui, "maria-hill");
                Card ship = S48BPlay(g, "50019");
                ship.Counters = 3;
                Card crisis = g.NewCard("01108");
                crisis.Zone = Zone.Play;
                crisis.Threat = 2;
                g.SideSchemes.Add(crisis);
                g.Threat = 6;
                Check(g.CrisisInPlay, "E8 위기 아이콘 부가 음모 플레이 중");
                g.W91Douglass(ship);
                Check(g.Threat == 4, "E8 50019 위기 무시 메인 위협 6→4",
                    "threat=" + g.Threat);
                Check(!g.SideSchemes.Contains(crisis),
                    "E8 50019 위기 부가 음모 위협 2 제거·격파");
            }
            {
                Game g = S48BGame(ui, "maria-hill");
                Card ship = S48BPlay(g, "50019");
                ship.Counters = 3;
                g.VivianBlankedCards.Add(ship);
                g.Threat = 6;
                g.W91Douglass(ship);
                Check(g.Threat == 6 && ship.Counters == 3,
                    "E8 50019 본문 무효면 위협·카운터 변화 없음");
            }

            // E9 50032 지배된 무고한 이들 — 합성 카드가 조우 버린 더미에 남지 않는다
            {
                Game g = S48BGame(ui, "maria-hill");
                Card env = S48BPlay(g, "50032");
                Card origin = g.Deck[0];
                g.W91PutControlledMinion(g.Active, "구간48B 테스트");
                Card minion = g.Minions.FirstOrDefault(m => m.Def.Code == "controlled");
                Check(minion != null, "E9 지배된 하수인 배치");
                g.Threat = 1;
                int encDiscardBefore = g.EncounterDiscard.Count;
                g.DefeatMinion(minion);
                Check(g.Discard.Contains(origin), "E9 원본 카드는 소유자 버린 더미로");
                Check(g.Threat == 2, "E9 격파 시 메인 위협 +1");
                Check(!g.EncounterDiscard.Any(c => c.Def.Code == "controlled") &&
                      g.EncounterDiscard.Count == encDiscardBefore,
                    "E9 합성 카드 조우 버린 더미 유령 없음");
                Check(!g.EncounterDeck.Any(c => c.Def.Code == "controlled") &&
                      !g.Minions.Contains(minion),
                    "E9 합성 카드 조우 덱·하수인 목록에도 없음");
            }
            {
                // 본문 무효인 50032는 위협을 놓지 않지만 합성 카드는 그래도 남지 않는다
                Game g = S48BGame(ui, "maria-hill");
                Card env = S48BPlay(g, "50032");
                g.VivianBlankedCards.Add(env);
                Card origin = g.Deck[0];
                g.W91PutControlledMinion(g.Active, "구간48B 테스트");
                Card minion = g.Minions.FirstOrDefault(m => m.Def.Code == "controlled");
                g.Threat = 1;
                g.DefeatMinion(minion);
                Check(g.Threat == 1 && g.Discard.Contains(origin) &&
                      !g.EncounterDiscard.Any(c => c.Def.Code == "controlled"),
                    "E9 50032 본문 무효면 위협 없음·합성 카드 유령 없음");
            }

            // E11 50015 S.H.I.E.L.D. 요원들 — 2인에서 타 플레이어 조종으로 플레이 허용
            {
                Game g = NewDuo(ui, "rhino", Difficulty.Normal, "bomb_scare",
                                "maria-hill", "spider-man");
                ui.Chooser = p => 0;
                g.Form = Form.Hero;
                g.RecalcIdentity();
                Card team = g.NewCard("50015");
                team.Zone = Zone.Play;
                team.Owner = g.Players[0];
                g.Players[0].Play.Add(team);
                Card second = g.NewCard("50015");
                second.Zone = Zone.Hand;
                g.Hand.Add(second);
                Check(g.PlayBlockReason(second) == null,
                    "E11 50015 P1 팀 보유·P2 없음이면 P2 조종으로 플레이 가능",
                    g.PlayBlockReason(second) ?? "");
                Card team2 = g.NewCard("50015");
                team2.Zone = Zone.Play;
                team2.Owner = g.Players[1];
                g.Players[1].Play.Add(team2);
                Check(g.PlayBlockReason(second) != null,
                    "E11 50015 전원 팀 보유면 플레이 차단");
            }
            {
                Game g = S48BGame(ui, "maria-hill");
                S48BPlay(g, "50015");
                Card second = g.NewCard("50015");
                second.Zone = Zone.Hand;
                g.Hand.Add(second);
                Check(g.PlayBlockReason(second) != null,
                    "E11 50015 1인 2장째는 차단 유지");
            }
        }
    }
}
