using System;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// 2026-12-24 코어 구간 2 전수조사 후속 킵 수정 회귀 테스트.
    /// 티그라·큰 힘·데어데블·응급처치·선두 지휘·헬리캐리어·짓밟기·정의를 위해·번역 데이터.
    /// </summary>
    public static partial class Program
    {
        private static void CoreAuditSection2Keep20261224(StubUi ui)
        {
            Section("코어 전수조사 구간2 후속 킵 (2026-12-24)");

            // 1. 티그라 — 피해 0이어도 치료 반응 제시
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
                g.Form = Form.Hero; g.Hand.Clear();
                Card tigra = g.NewCard("01051"); tigra.Zone = Zone.Play; tigra.MaxHp = tigra.Def.Hp; tigra.Damage = 0; g.Play.Add(tigra);
                Card weak = g.NewCard("01101"); weak.Zone = Zone.Play; weak.MaxHp = 2; g.Minions.Add(weak);
                ui.Prompts.Clear();
                ui.Chooser = p => 0;
                g.AllyAttack(tigra, weak);
                Check(ui.Prompts.Any(p => p.Title == "티그라"),
                    "티그라: 피해 0이어도 하수인 격파 후 치료 반응 제시");
                Check(!g.Minions.Contains(weak), "티그라: 하수인 격파");
            }

            // 2. 큰 힘에는 큰 책임이 따른다 — 2인에서 다른 플레이어 손패의 01061도 제시되고 그 플레이어가 피해
            {
                Game g = NewDuo(ui);
                g.Players[0].Form = Form.Hero; g.Players[1].Form = Form.Hero;
                g.Players[0].Hand.Clear(); g.Players[1].Hand.Clear();
                Card big = g.NewCard("01061"); big.Zone = Zone.Hand; g.Players[1].Hand.Add(big);
                g.Threat = 1;
                int p2dmg = g.Players[1].Identity.Damage;
                ui.Chooser = p => 0;
                using (g.As(g.Players[0])) g.PlaceThreat(g.MainScheme, 2, "테스트");
                Check(g.Threat == 1, "큰 힘: 다른 플레이어 손패 01061로 위협 대체", g.Threat.ToString());
                Check(g.Players[1].Identity.Damage == p2dmg + 2,
                    "큰 힘: 피해는 쓴 플레이어(2P)가 받음", g.Players[1].Identity.Damage.ToString());
                Check(!g.Players[1].Hand.Contains(big), "큰 힘: 쓴 카드가 2P 손을 떠남");
            }

            // 3. 데어데블 — 사용 여부 확인창 먼저, 거절하면 피해 없음
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
                g.Form = Form.Hero; g.Hand.Clear();
                Card dd = g.NewCard("01058"); dd.Zone = Zone.Play; dd.MaxHp = dd.Def.Hp; g.Play.Add(dd);
                g.Threat = 5;
                int villainBefore = g.Villain.Damage;
                ui.Prompts.Clear();
                ui.Chooser = p => p.Title == "데어데블" ? -1 : 0;
                g.AllyThwart(dd, g.MainScheme);
                Check(ui.Prompts.Any(p => p.Title == "데어데블"),
                    "데어데블: 사용 여부 확인창 제시");
                Check(g.Villain.Damage == villainBefore,
                    "데어데블: 확인창 거절 시 반응 피해 없음");
            }
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
                g.Form = Form.Hero; g.Hand.Clear();
                Card dd = g.NewCard("01058"); dd.Zone = Zone.Play; dd.MaxHp = dd.Def.Hp; g.Play.Add(dd);
                g.Threat = 5;
                int villainBefore = g.Villain.Damage;
                ui.Chooser = p => 0;
                g.AllyThwart(dd, g.MainScheme);
                Check(g.Villain.Damage == villainBefore + 1,
                    "데어데블: 확인창 사용 시 적 피해 1");
            }

            // 4. 응급처치 — 피해 0인 동료·적도 후보
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
                g.Form = Form.Hero; g.Hand.Clear(); g.Play.Clear(); g.Minions.Clear();
                Card ally = g.NewCard("01050"); ally.Zone = Zone.Play; ally.MaxHp = ally.Def.Hp; ally.Damage = 0; g.Play.Add(ally);
                Card minion = g.NewCard("01101"); minion.Zone = Zone.Play; minion.MaxHp = 3; minion.Damage = 0; g.Minions.Add(minion);
                Card aid = g.NewCard("01086"); aid.Zone = Zone.Hand; g.Hand.Add(aid);
                ChoicePrompt pick = null;
                ui.Chooser = p =>
                {
                    if (p.Options.Any(o => ReferenceEquals(o.Tag, ally))) pick = p;
                    return 0;
                };
                g.PlayCardFree(aid);
                Check(pick != null && pick.Options.Any(o => ReferenceEquals(o.Tag, ally)),
                    "응급처치: 피해 0인 동료 후보 포함");
                Check(pick != null && pick.Options.Any(o => ReferenceEquals(o.Tag, minion)),
                    "응급처치: 피해 0인 하수인 후보 포함");
                Check(pick != null && pick.Options.Any(o => ReferenceEquals(o.Tag, g.Villain)),
                    "응급처치: 피해 0인 빌런 후보 포함");
            }

            // 5. 선두 지휘 — 활성 플레이어가 아닌 플레이어의 동료에게도 보정
            {
                Game g = NewDuo(ui);
                Card ally2 = PutPlayFor(g, g.Players[1], "01050");
                g.Players[1].LeadFromTheFront = 1;
                using (g.As(g.Players[0]))
                {
                    Check(g.AllyAtkBonus(ally2) >= 1,
                        "선두 지휘: 비활성 플레이어 동료 공격 보정", g.AllyAtkBonus(ally2).ToString());
                    Check(g.AllyThwBonus(ally2) >= 1,
                        "선두 지휘: 비활성 플레이어 동료 저지 보정", g.AllyThwBonus(ally2).ToString());
                }
            }

            // 6. 헬리캐리어 — 다른 플레이어를 고르면 그 플레이어 기준 비용 계산·소비
            {
                Game g = NewDuo(ui);
                var heli = PutPlayFor(g, g.Players[0], "01092");
                ui.Chooser = p =>
                {
                    for (int i = 0; i < p.Options.Count; i++)
                        if (ReferenceEquals(p.Options[i].Tag, g.Players[1])) return i;
                    return 0;
                };
                using (g.As(g.Players[0])) g.ActivateCard(heli);
                Check(g.Players[1].HelicarrierBonus == 1 && g.Players[0].HelicarrierBonus == 0,
                    "헬리캐리어: 할인은 고른 플레이어에게 저장");
                CardDef cost2 = CardDatabase.Get("01060");   // 비용 2
                using (g.As(g.Players[0]))
                {
                    Check(g.ComputeCost(cost2) == 2,
                        "헬리캐리어: 준 플레이어 비용에는 할인 없음", g.ComputeCost(cost2).ToString());
                    Check(g.ComputeCost(cost2, null, g.Players[1]) == 1,
                        "헬리캐리어: 고른 플레이어 기준 비용 -1 (비활성이어도)",
                        g.ComputeCost(cost2, null, g.Players[1]).ToString());
                }
                using (g.As(g.Players[1]))
                    Check(g.ComputeCost(cost2) == 1,
                        "헬리캐리어: 그 플레이어 턴 비용 -1", g.ComputeCost(cost2).ToString());
            }

            // 7. 짓밟기 — 로그 명칭 카드명, 쇄도 중복 표기 없음
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
                g.Form = Form.AlterEgo;
                g.EncounterDeck.Clear();
                Card stampede = g.NewCard("01106"); stampede.Zone = Zone.EncounterDeck; g.EncounterDeck.Add(stampede);
                for (int i = 0; i < 3; i++) { Card filler = g.NewCard("01101"); filler.Zone = Zone.EncounterDeck; g.EncounterDeck.Add(filler); }
                ui.Chooser = p => 0;
                g.RevealEncounterCard("조우 카드");
                Check(g.Log.Any(l => l.Contains("짓밟기")),
                    "짓밟기: 로그에 카드명 표기");
                Check(!g.Log.Any(l => l.Contains("쇄도! (쇄도")),
                    "짓밟기: 쇄도 중복 표기 없음");
            }

            // 8. 정의를 위해! — 순찰 교전 중 메인 음모 선택 차단 (해석기 thwart 경로)
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
                g.Form = Form.Hero; g.Hand.Clear(); g.Minions.Clear(); g.SideSchemes.Clear();
                Card patrol = g.NewCard("16119"); patrol.Zone = Zone.Play; patrol.MaxHp = patrol.Def.Hp;
                patrol.EngagedWith = g.Active; g.Minions.Add(patrol);
                g.Threat = 5;
                Card justice = g.NewCard("01060"); justice.Zone = Zone.Hand; g.Hand.Add(justice);
                ui.Chooser = p => 0;
                g.PlayCardFree(justice);
                Check(g.Threat == 5,
                    "정의를 위해: 순찰 교전 중 메인 음모 위협 제거 차단", g.Threat.ToString());
            }
            {
                // 순찰이 없으면 정상 제거
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
                g.Form = Form.Hero; g.Hand.Clear(); g.Minions.Clear(); g.SideSchemes.Clear();
                g.Threat = 5;
                Card justice = g.NewCard("01060"); justice.Zone = Zone.Hand; g.Hand.Add(justice);
                ui.Chooser = p => 0;
                g.PlayCardFree(justice);
                Check(g.Threat == 2,
                    "정의를 위해: 순찰 없으면 메인 음모 위협 3 제거", g.Threat.ToString());
            }

            // 9. 번역·데이터
            Check(CardDatabase.Get("01050").Text.Contains("기본 자원이"),
                "헐크: printed → 기본 자원");
            Check(CardDatabase.Get("01097a").Text.Contains("전문가 모드에서는 대신 라이노 (II)와 라이노 (III)"),
                "침입!: 한글 전문가 모드 구성 문장");
            Check(CardDatabase.Get("01116a").TextEn.Contains("Klaw (II) and Klaw (III) instead for expert mode"),
                "지하 거래: textEn 전문가 모드 구성 문장");
        }
    }
}
