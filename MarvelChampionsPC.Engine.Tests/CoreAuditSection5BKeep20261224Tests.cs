using System;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// 전수조사 구간 5 묶음 B 킵 수정(2026-12-24) 회귀 테스트.
    /// 4) 모킹버드(04004) 공격 개시 시점 제시 + 이 공격의 모든 피해 방지
    ///    (2026-12-24 사용자 정정으로 옛 "공격 자체가 발동하지 않음" 기대값 교체).
    /// 8) 방어자 선언·전문 방어(03033) 결정이 부스트 공개 전.
    /// 9) 각 플레이어 처리는 선 플레이어부터.
    /// 10) 저지 분류 위협 제거의 순찰·차단 우회 차단.
    /// 11) 화살통(04003) 경유 플레이의 이벤트 후처리.
    /// 12) 최대 체력 감소 격파에도 "쓰러지는 대신" 체인.
    /// 13) 바론 제모(03028)는 저지 분류만 막는다.
    /// 14) 단계 끝까지 보정 만료.
    /// </summary>
    public static partial class Program
    {
        private static void CoreAuditSection5BKeep20261224(StubUi ui)
        {
            Section("구간5B — 모킹버드 공격 개시 시점·피해 전부 방지 (2026-12-24 정정)");
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "hawkeye", 51004);
                g.Form = Form.Hero;
                g.Play.Clear(); g.Minions.Clear(); g.Hand.Clear();
                Card mb = g.NewCard("04004"); mb.Zone = Zone.Play; mb.MaxHp = mb.Def.Hp; g.Play.Add(mb);
                Card res = g.NewCard("01088"); res.Zone = Zone.Hand; g.Hand.Add(res);
                Card boost = g.NewCard("01153"); boost.Zone = Zone.EncounterDeck;
                g.EncounterDeck.Insert(0, boost);
                int dmg0 = g.Identity.Damage;
                ui.Prompts.Clear(); ui.Events.Clear();
                // 모킹버드 사용 → 방어 선언은 하지 않는다(그냥 맞기).
                ui.Chooser = p => p.Title == "모킹버드" ? 0
                    : p.Mode == ChoiceMode.Defense ? p.IndexOfTag("none")
                    : p.Cancelable ? -1 : 0;
                g.VillainAttacks("테스트");
                Check(g.Hand.Contains(mb) && !g.Play.Contains(mb),
                    "04004: 사용하면 손으로 돌아온다");
                Check(g.Identity.Damage == dmg0, "04004: 공격 피해 전부 방지",
                    "damage=" + g.Identity.Damage);
                // 2026-12-24 정정 — 옛 기대값(방어되지 않은 공격 아님·방어 창 없음·
                // 부스트 덱 잔류)은 "공격 취소" 모델이라 폐기. 공격은 진행되므로
                // 방어 선언 창이 뜨고, 선언하지 않으면 방어되지 않은 공격이며,
                // 부스트 카드는 공개·해결돼 버린 더미로 간다.
                Check(g.LastVillainAttackMade,
                    "04004: 공격은 이루어진 것으로 남는다");
                Check(g.LastAttackUndefended,
                    "04004: 방어 선언을 안 했으면 방어되지 않은 공격이다");
                Check(ui.Prompts.Any(p => p.Mode == ChoiceMode.Defense),
                    "04004: 방어자 선언 창이 뜬다(공격 진행)");
                Check(!g.EncounterDeck.Contains(boost) && g.EncounterDiscard.Contains(boost),
                    "04004: 부스트 카드는 공개·해결돼 버린 더미로 간다");
            }

            Section("구간5B — 전문 방어 결정이 부스트 공개 전");
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "captain-america", 51033);
                g.Form = Form.Hero;
                g.Play.Clear(); g.Minions.Clear(); g.Hand.Clear();
                Card ed = g.NewCard("03033"); ed.Zone = Zone.Hand; g.Hand.Add(ed);
                Card boost = g.NewCard("01153"); boost.Zone = Zone.EncounterDeck;   // 부스트 1
                g.EncounterDeck.Insert(0, boost);
                ui.Prompts.Clear(); ui.Events.Clear();
                ui.Chooser = p =>
                {
                    if (p.Mode == ChoiceMode.Defense) return p.IndexOfTag("hero");
                    for (int i = 0; i < p.Options.Count; i++)
                        if (p.Options[i].Enabled && p.Options[i].Label.Contains("전문 방어")) return i;
                    for (int i = 0; i < p.Options.Count; i++)
                        if (p.Options[i].Label == "넘어간다") return i;
                    return 0;
                };
                int dmg0 = g.Identity.Damage;
                g.VillainAttacks("테스트");
                int defIdx = ui.Events.FindIndex(e => e == "choice:방어 선택");
                int boostIdx = ui.Events.FindIndex(e => e.StartsWith("boost:"));
                Check(defIdx >= 0 && boostIdx > defIdx,
                    "03033: 방어자 선언이 부스트 공개보다 먼저다",
                    string.Join(" > ", ui.Events));
                ChoicePrompt defPrompt = ui.Prompts.FirstOrDefault(p => p.Mode == ChoiceMode.Defense);
                Check(defPrompt != null && defPrompt.BoostIcons == 0,
                    "03033: 방어 창에는 부스트 아이콘이 보이지 않는다");
                Check(g.Discard.Contains(ed), "03033: 전문 방어를 사용했다");
                // 라이노 공격 2 + 부스트 1 - (방어 2 + 전문 방어 3) = 0
                Check(g.Identity.Damage == dmg0,
                    "03033: 부스트 아이콘은 공개 뒤 피해 계산에 들어간다",
                    "damage=" + g.Identity.Damage);
            }

            Section("구간5B — 각 플레이어 처리는 선 플레이어부터");
            {
                Game g = NewDuo(ui);
                BothHeroes(g);
                g.FirstPlayerIndex = 1;
                Check(g.PlayersInPlayerOrder()[0] == g.Players[1],
                    "9: 플레이어 순서는 선 플레이어(2P)부터다");
                var order = new System.Collections.Generic.List<PlayerState>();
                g.ForEachPlayer(p => order.Add(p));
                Check(order.Count == 2 && order[0] == g.Players[1] && order[1] == g.Players[0],
                    "9: ForEachPlayer도 선 플레이어부터 돈다");
                // 암살조(03027): 조우 덱 맨 위부터 선 플레이어가 먼저 버리고 피해 받는다.
                g.EncounterDeck.Clear();
                Card first = g.NewCard("01153"); first.Zone = Zone.EncounterDeck;   // 부스트 1
                Card second = g.NewCard("01104"); second.Zone = Zone.EncounterDeck;  // 부스트 0
                g.EncounterDeck.Add(first); g.EncounterDeck.Add(second);
                int hp1 = g.Players[0].Identity.Damage;
                int hp2 = g.Players[1].Identity.Damage;
                Card squad = g.NewCard("03027");
                g.PutSideScheme(squad, "테스트");
                Check(g.Players[1].Identity.Damage == hp2 + 1 && g.Players[0].Identity.Damage == hp1,
                    "03027: 선 플레이어가 조우 덱 맨 위 카드(부스트 1)를 먼저 받는다",
                    $"1P {g.Players[0].Identity.Damage} / 2P {g.Players[1].Identity.Damage}");
            }

            Section("구간5B — 순찰·위협 제거 차단 우회 차단");
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "hawkeye", 51008);
                g.Form = Form.Hero;
                g.Play.Clear(); g.Minions.Clear(); g.Hand.Clear();
                Card bow = g.NewCard("04002"); bow.Zone = Zone.Play; g.Play.Add(bow);
                Card patrol = g.NewCard("16119");   // 순찰 하수인
                g.PutMinion(patrol);
                g.Threat = 5;
                Card side = g.NewCard("01125"); side.Zone = Zone.Play; side.Threat = 2;
                g.SideSchemes.Add(side);
                ui.Chooser = p => 0;
                Card arrow = GiveCard(g, "04008");   // 케이블 화살 (저지)
                g.PlayCard(arrow);
                Check(g.Threat == 5, "04008: 순찰 중에는 메인 음모 위협을 제거할 수 없다",
                    "threat=" + g.Threat);
                Check(side.Threat == 0 || !g.SideSchemes.Contains(side),
                    "04008: 부가 음모 위협은 제거된다", "side=" + side.Threat);
                // 중앙 차단 — 후보 선택을 우회해도 저지 분류는 막히고 직접 제거는 통과한다.
                g.RemoveThreat(g.MainScheme, 2, "테스트", ThreatRemovalSource.HeroThwart);
                Check(g.Threat == 5, "10: 저지 분류 메인 음모 제거는 중앙에서도 막힌다");
                g.RemoveThreat(g.MainScheme, 2, "테스트", ThreatRemovalSource.Direct);
                Check(g.Threat == 3, "10: 저지가 아닌 직접 제거는 순찰에 막히지 않는다",
                    "threat=" + g.Threat);
            }

            Section("구간5B — 화살통 경유 플레이 후처리");
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "hawkeye", 51003);
                g.Form = Form.Hero;
                g.Play.Clear(); g.Minions.Clear(); g.Hand.Clear();
                Card bow = g.NewCard("04002"); bow.Zone = Zone.Play; g.Play.Add(bow);
                Card quiver = g.NewCard("04003"); quiver.Zone = Zone.Play; g.Play.Add(quiver);
                Card arrow = g.NewCard("04008"); arrow.Zone = Zone.Play; arrow.Host = quiver;
                quiver.Attachments.Add(arrow);
                for (int i = 0; i < 4; i++)
                {
                    Card res = g.NewCard("01088"); res.Zone = Zone.Hand; g.Hand.Add(res);
                }
                g.Threat = 5;
                int played0 = g.Active.CardsPlayedThisRound;
                ui.Chooser = p => 0;
                g.ActivateCard(quiver);
                Check(g.Discard.Contains(arrow), "04003: 화살이 플레이되어 버린 더미로 간다");
                Check(g.Threat == 2, "04003: 케이블 화살 위협 3 제거", "threat=" + g.Threat);
                Check(g.Active.CardsPlayedThisRound == played0 + 1,
                    "04003: 손패 플레이 후처리(Wave3OnCardPlayed)가 적용된다",
                    "played=" + g.Active.CardsPlayedThisRound);
                Check(g.Active.ThwartEventPlayedThisTurn,
                    "04003: 저지 이벤트 플레이 기록이 남는다");
            }

            Section("구간5B — 최대 체력 감소 격파와 헬멧");
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "captain-america", 51030);
                g.Form = Form.Hero;
                g.Play.Clear(); g.Minions.Clear();
                Card helmet = g.NewCard("03008"); helmet.Zone = Zone.Play; g.Play.Add(helmet);
                Card endurance = g.NewCard("05023"); endurance.Zone = Zone.Play; g.Play.Add(endurance);
                g.RecalcIdentity();
                int maxWith = g.Identity.MaxHp;
                g.Identity.Damage = maxWith - 1;   // 체력 1
                ui.Chooser = p => 0;               // 헬멧 사용
                g.Play.Remove(endurance);
                endurance.Zone = Zone.Discard; g.Discard.Add(endurance);
                g.RecalcIdentity();
                Check(!g.GameEnded, "03008: 최대 체력 감소로 쓰러질 때도 헬멧이 구한다");
                Check(g.Identity.MaxHp - g.Identity.Damage == 1,
                    "03008: 체력 1로 버틴다",
                    $"hp={g.Identity.MaxHp - g.Identity.Damage}/{g.Identity.MaxHp}");
                Check(g.Discard.Contains(helmet), "03008: 헬멧은 버려진다");
            }

            Section("구간5B — 바론 제모는 저지 분류만 막는다");
            {
                Game g = NewSetup(ui, "crossbones", Difficulty.Normal, "hydra_assault", "iron-man", 51028);
                g.Form = Form.Hero;
                g.Play.Clear(); g.Minions.Clear();
                Card zemo = g.NewCard("03028");
                g.PutMinion(zemo);
                Card mark = g.NewCard("01037"); mark.Zone = Zone.Play; g.Play.Add(mark);
                Check(g.AbilityBlockReason(mark) != null,
                    "03028: 저지 분류 능력(마크 V 헬멧)은 발동 전에 막힌다",
                    g.AbilityBlockReason(mark) ?? "null");
                g.Threat = 5;
                g.RemoveThreat(g.MainScheme, 2, "테스트", ThreatRemovalSource.HeroThwart);
                Check(g.Threat == 5, "03028: 저지 분류 위협 제거는 막힌다");
                g.RemoveThreat(g.MainScheme, 2, "테스트", ThreatRemovalSource.Direct);
                Check(g.Threat == 3, "03028: 저지가 아닌 직접 제거는 막지 않는다",
                    "threat=" + g.Threat);
                g.RemoveThreat(g.MainScheme, 1, "테스트", ThreatRemovalSource.AllyThwart);
                Check(g.Threat == 2, "03028: 동료 저지는 막지 않는다",
                    "threat=" + g.Threat);
            }

            Section("구간5B — 단계 끝까지 보정 만료");
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "captain-america", 51015);
                g.Form = Form.Hero;
                g.Play.Clear(); g.Minions.Clear();
                ui.Chooser = p => 0;
                Card resolve = GiveCard(g, "03003");   // 불굴의 결의
                g.PlayCard(resolve);
                Check(g.Identity.TempThw == 1, "03003: 이번 페이즈 저지 +1",
                    "tempThw=" + g.Identity.TempThw);
                Card ally = g.NewCard("04014"); ally.Zone = Zone.Play; ally.MaxHp = ally.Def.Hp;
                g.Play.Add(ally);   // U.S. 에이전트 [[어벤져]]
                Card assemble = GiveCard(g, "03015");   // 어벤져스 집결!
                g.PlayCard(assemble);
                Check(g.Identity.TempAtk == 1 && ally.TempAtk == 1 && ally.TempThw == 1,
                    "03015: 어벤져 캐릭터 공격·저지 +1",
                    $"id {g.Identity.TempAtk}/{g.Identity.TempThw} ally {ally.TempAtk}/{ally.TempThw}");
                g.EndOfPlayerPhase();
                Check(g.Identity.TempThw == 0 && g.Identity.TempAtk == 0 &&
                      ally.TempAtk == 0 && ally.TempThw == 0,
                    "14: 단계 보정은 플레이어 페이즈 끝에 만료된다(라운드 끝 아님)",
                    $"id {g.Identity.TempAtk}/{g.Identity.TempThw} ally {ally.TempAtk}/{ally.TempThw}");
            }
        }
    }
}
