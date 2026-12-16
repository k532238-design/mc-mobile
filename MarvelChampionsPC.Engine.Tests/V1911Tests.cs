using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// v1.9.11 — 피드백 6건 중 엔진에서 검증할 수 있는 부분.
    ///   · ④ '각각의 적(each enemy)' 카드가 렉킹 크루 4명 전체를 때리는지 전수 고정
    ///   · ⑤ 렉킹 크루 부가 음모 4종의 강타자 계열 효과 — '위협 10 이상일 때만' 발동 + 3만 남김
    ///   · 하수인 줄을 없애도 되는지 판단 근거 — 크루 전용 덱에도 하수인이 있다는 데이터 고정
    /// 나머지(칸 배치·배지 테두리·모듈러 문구·플라이매트 보기 버튼)는 화면 코드라 verify_ui_v1911.py 로 검사한다.
    /// </summary>
    public static partial class Program
    {
        /// <summary>렉킹 크루 셋업에서 그 부가 음모의 인덱스.</summary>
        private static int CrewSchemeIndex(Game g, string code)
        {
            return g.CrewSchemes.FindIndex(s => s.Def.Code == code);
        }

        private static void V1911(StubUi ui)
        {
            // ─────────────────────────────────────────────── ④ 전체 피해 카드 전수
            Section("v1.9.11 — ④ '각각의 적' 카드는 렉킹 크루 4명 전체를 때린다");
            {
                // 전수 목록 고정 — 영어 원문에 'each enemy' 가 들어간 카드는 이 5장뿐이다.
                //   01046 에너지 단검 · 04158 레이저 캐논은 "the villain and ... each enemy engaged with that player/you"
                //   라서 원작대로 활성 빌런 1명 + 그 플레이어와 교전 중인 하수인만 때리는 것이 맞다.
                //   (이 목록이 바뀌면 새 카드가 추가된 것이므로 전수 재검토가 필요하다.)
                // v2.9 — Wave 4 에서 'each enemy' 카드가 3장 늘었다(23010 초토화 · 24049b 강적 · 24061 비밀 아지트).
                // v3.2 — Wave 5 에서 10장 늘었다(27026 재생 연구 · 27143~27146 게릴라 전술 · 27183a 충격 흡수 슈트 ·
                //        28027 고도 우위 · 28028 중무장 돌격 · 28031 강하고 거친 · 29033 폭탄).
                // 이후 웨이브에서 12장 더 늘었다(32090 · 32174b · 39066 · 40038 · 43013 · 43030 ·
                //        44019 · 46010 · 48002 · 48007 · 48020 · 49013 · 50006 · 50101, 총 35장).
                // Wave 11 에서 2장 더 늘었다(60011 · 61038, 총 37장).
                var eachEnemy = CardDatabase.All.Values
                    .Where(c => (c.TextEn ?? "").Replace("\n", " ").ToLowerInvariant().Contains("each enemy"))
                    .Select(c => c.Code).OrderBy(x => x).ToList();
                Check(string.Join(",", eachEnemy) == "01022,01030,01046,03013,04158,16140,16163,19026,23010,24049b,24061,27026,27143,27144,27145,27146,27183a,28027,28028,28031,29033,32090,32174b,39066,40038,43013,43030,44019,46010,48002,48007,48020,49013,50006,50101,60011,61038",
                    "아이템 4: 'each enemy' 카드 목록 고정(코어·Wave 1 + Wave 4 3장 + Wave 5 10장 + 이후 14장)", string.Join(",", eachEnemy));

                // ① 지면 강타(01022) — 각각의 적에게 피해 1
                ui = new StubUi();
                Game g = NewSetup(ui, "wrecking_crew", Difficulty.Normal, "", "she-hulk");
                g.Form = Form.Hero;
                g.Play.Clear();
                g.Minions.Clear();
                Card stomp = GiveCard(g, "01022");
                ui.Chooser = p => 0;
                g.PlayCard(stomp);
                Check(g.CrewVillains.Count == 4 && g.CrewVillains.All(v => v.Damage == 1),
                    "아이템 4: 지면 강타 — 크루 4명 각각 피해 1",
                    string.Join(",", g.CrewVillains.Select(v => v.Damage)));

                // ② 스쿼럴 걸(03013) — 등장 후 각각의 적에게 피해 1
                ui = new StubUi();
                g = NewSetup(ui, "wrecking_crew", Difficulty.Normal, "", "spider-man");
                g.Form = Form.Hero;
                g.Play.Clear();
                g.Minions.Clear();
                Card squirrel = g.NewCard("03013");
                squirrel.Zone = Zone.Play;
                squirrel.MaxHp = squirrel.Def.Hp;
                g.Play.Add(squirrel);
                ui.Chooser = p => 0;
                g.OnAllyEnter(squirrel);   // v2.1 — 카드 등록 시스템 이관 후 공개 진입점으로 호출
                Check(g.CrewVillains.All(v => v.Damage == 1),
                    "아이템 4: 스쿼럴 걸 — 크루 4명 각각 피해 1",
                    string.Join(",", g.CrewVillains.Select(v => v.Damage)));

                // ③ 워 머신(01030) — 자신 피해 2 → 각각의 적에게 피해 1
                ui = new StubUi();
                g = NewSetup(ui, "wrecking_crew", Difficulty.Normal, "", "iron-man");
                g.Form = Form.Hero;
                g.Play.Clear();
                g.Minions.Clear();
                Card warMachine = g.NewCard("01030");
                warMachine.Zone = Zone.Play;
                warMachine.MaxHp = warMachine.Def.Hp;
                g.Play.Add(warMachine);
                ui.Chooser = p => 0;
                g.ActivateCard(warMachine);
                Check(g.CrewVillains.All(v => v.Damage == 1) && warMachine.Damage == 2,
                    "아이템 4: 워 머신 — 크루 4명 각각 피해 1(자신 피해 2)",
                    string.Join(",", g.CrewVillains.Select(v => v.Damage)) + "/" + warMachine.Damage);

                // ④ 에너지 단검(01046) — 원작대로 '빌런(the villain)' 1명만 (활성 빌런)
                ui = new StubUi();
                g = NewSetup(ui, "wrecking_crew", Difficulty.Normal, "", "black-panther");
                g.Form = Form.Hero;
                g.Play.Clear();
                g.Minions.Clear();
                Card dagger = g.NewCard("01046");
                dagger.Zone = Zone.Play;
                g.Play.Add(dagger);
                g.ActiveCrewIndex = 2;
                g.Villain = g.CrewVillains[2];
                // v3.7 (0-16) — 다중 빌런 전투에서는 플레이어가 빌런을 골라 때린다.
                //  (전에는 활성 빌런만 자동으로 맞았다.)
                ui.Chooser = p =>
                {
                    for (int i = 0; i < p.Options.Count; i++)
                        if (ReferenceEquals(p.Options[i].Tag, g.CrewVillains[2])) return i;
                    return 0;
                };
                g.ResolveBlackPantherSpecial(dagger, false);
                Check(g.CrewVillains[2].Damage == 1 && g.CrewVillains.Count(v => v.Damage > 0) == 1,
                    "아이템 4: 에너지 단검 — 고른 빌런 1명에게 피해 1 (다중 빌런 선택)",
                    string.Join(",", g.CrewVillains.Select(v => v.Damage)));

                // ⑤ 썬더클랩(10005) — 서로 다른 적 최대 3명
                ui = new StubUi();
                g = NewSetup(ui, "wrecking_crew", Difficulty.Normal, "", "hlk");
                g.Form = Form.Hero;
                g.Play.Clear();
                g.Minions.Clear();
                Card clap = GiveCard(g, "10005");
                ui.Chooser = p => 0;
                g.PlayCard(clap);
                Check(g.CrewVillains.Count(v => v.Damage == 3) == 3 && g.CrewVillains.Count(v => v.Damage > 0) == 3,
                    "아이템 4: 썬더클랩 — 서로 다른 크루 빌런 3명에게 3씩",
                    string.Join(",", g.CrewVillains.Select(v => v.Damage)));

                // ⑥ 두들겨 패기(14032) — '빌런과 교전 중인 각 하수인' → 활성 빌런 1명 + 하수인
                ui = new StubUi();
                g = NewSetup(ui, "wrecking_crew", Difficulty.Normal, "", "thor");
                g.Form = Form.Hero;
                g.Play.Clear();
                g.Minions.Clear();
                Card punch = GiveCard(g, "14032");
                Card minion = g.NewCard("07009");
                minion.Zone = Zone.Play;
                minion.MaxHp = minion.Def.Hp;
                g.Minions.Add(minion);
                ui.Chooser = p => 0;
                g.PlayCard(punch);
                Check(g.Villain.Damage == 1 && minion.Damage == 1 && g.CrewVillains.Count(v => v.Damage > 0) == 1,
                    "아이템 4: 두들겨 패기 — 활성 빌런 1명 + 교전 하수인만 (원작 'the villain and each minion')",
                    string.Join(",", g.CrewVillains.Select(v => v.Damage)) + " / minion " + minion.Damage);
            }

            Section("v1.9.11 — ④ 렉킹 크루 전용 덱에도 하수인이 있다(하수인 줄 제거 판단 근거)");
            {
                var minionsBySet = new Dictionary<string, int>();
                foreach (string set in new[] { "wrecker", "thunderball", "piledriver", "bulldozer" })
                    minionsBySet[set] = CardDatabase.All.Values.Count(c => c.Set == set && c.Kind == CardType.Minion);
                Check(minionsBySet.Values.All(n => n > 0),
                    "아이템 3: 크루 4세트 모두 하수인 카드를 가진다(빈 줄은 만들지 않되, 나오면 보여야 한다)",
                    string.Join(" / ", minionsBySet.Select(kv => kv.Key + "=" + kv.Value)));

                ui = new StubUi();
                Game g = NewSetup(ui, "wrecking_crew", Difficulty.Normal, "", "thor");
                Check(g.EncounterDeck.Count > 0, "아이템 3: 활성 빌런의 조우 덱이 로드된다", g.EncounterDeck.Count.ToString());
            }

            // ─────────────────────────────────────────────── ⑤ 강타자 계열(위협 10)
            Section("v1.9.11 — ⑤ 렉킹 크루 부가 음모: 위협 10 이상일 때만 발동, 3만 남김");
            {
                Check(Game.CrewHardHitterThreshold == 10 && Game.CrewHardHitterRemainder == 3,
                    "아이템 5: 임계치 10 · 남기는 위협 3", Game.CrewHardHitterThreshold + "/" + Game.CrewHardHitterRemainder);

                // ① 심판의 날(07004) — 아군 캐릭터 각각 피해 2
                ui = new StubUi();
                Game g = NewSetup(ui, "wrecking_crew", Difficulty.Normal, "", "thor");
                g.Form = Form.Hero;
                g.Play.Clear();
                int idx = CrewSchemeIndex(g, "07004");
                g.CrewSchemes[idx].Threat = 0;
                int hp0 = g.Identity.Damage;
                g.AddCrewThreat(idx, 9, "테스트");
                Check(g.CrewSchemes[idx].Threat == 9 && g.Identity.Damage == hp0,
                    "아이템 5: 심판의 날 — 9에서는 발동하지 않는다",
                    g.CrewSchemes[idx].Threat + " / 피해 " + (g.Identity.Damage - hp0));
                g.AddCrewThreat(idx, 1, "테스트");
                Check(g.CrewSchemes[idx].Threat == 3 && g.Identity.Damage - hp0 == 2,
                    "아이템 5: 심판의 날 — 10이면 발동하고 3만 남는다",
                    g.CrewSchemes[idx].Threat + " / 피해 " + (g.Identity.Damage - hp0));

                // ② 천둥벼락(07019) — 아군 캐릭터 각각 기절
                ui = new StubUi();
                g = NewSetup(ui, "wrecking_crew", Difficulty.Normal, "", "thor");
                g.Form = Form.Hero;
                g.Play.Clear();
                idx = CrewSchemeIndex(g, "07019");
                g.CrewSchemes[idx].Threat = 0;
                g.AddCrewThreat(idx, 9, "테스트");
                Check(g.CrewSchemes[idx].Threat == 9 && !g.Identity.Stunned,
                    "아이템 5: 천둥벼락 — 9에서는 기절하지 않는다",
                    g.CrewSchemes[idx].Threat + " / 기절 " + g.Identity.Stunned);
                g.AddCrewThreat(idx, 1, "테스트");
                Check(g.CrewSchemes[idx].Threat == 3 && g.Identity.Stunned,
                    "아이템 5: 천둥벼락 — 10이면 기절 + 3만 남는다",
                    g.CrewSchemes[idx].Threat + " / 기절 " + g.Identity.Stunned);

                // ③ 쌓아 올려라!(07034) — 비용이 가장 높은 업그레이드/서포트 버리기
                ui = new StubUi();
                g = NewSetup(ui, "wrecking_crew", Difficulty.Normal, "", "thor");
                g.Form = Form.Hero;
                g.Play.Clear();
                idx = CrewSchemeIndex(g, "07034");
                g.CrewSchemes[idx].Threat = 0;
                PutPlay(g, "01081");   // 방탄조끼(비용 1)
                PutPlay(g, "01080");   // 아크 반응로 계열이 아니어도 무관 — 업그레이드 1장 더
                int play0 = g.Play.Count(c => c.Def.Kind == CardType.Upgrade || c.Def.Kind == CardType.Support);
                g.AddCrewThreat(idx, 9, "테스트");
                Check(g.CrewSchemes[idx].Threat == 9 &&
                      g.Play.Count(c => c.Def.Kind == CardType.Upgrade || c.Def.Kind == CardType.Support) == play0,
                    "아이템 5: 쌓아 올려라! — 9에서는 아무것도 버리지 않는다",
                    g.CrewSchemes[idx].Threat + " / " + play0);
                g.AddCrewThreat(idx, 1, "테스트");
                Check(g.CrewSchemes[idx].Threat == 3 &&
                      g.Play.Count(c => c.Def.Kind == CardType.Upgrade || c.Def.Kind == CardType.Support) == play0 - 1,
                    "아이템 5: 쌓아 올려라! — 10이면 업그레이드 1장 버리고 3만 남는다",
                    g.CrewSchemes[idx].Threat + " / " +
                    g.Play.Count(c => c.Def.Kind == CardType.Upgrade || c.Def.Kind == CardType.Support));

                // ④ 길을 치워라(07048) — 덱 맨 위 10장 버리기
                ui = new StubUi();
                g = NewSetup(ui, "wrecking_crew", Difficulty.Normal, "", "thor");
                g.Form = Form.Hero;
                g.Play.Clear();
                idx = CrewSchemeIndex(g, "07048");
                g.CrewSchemes[idx].Threat = 0;
                int deck0 = g.Deck.Count;
                g.AddCrewThreat(idx, 9, "테스트");
                Check(g.CrewSchemes[idx].Threat == 9 && g.Deck.Count == deck0,
                    "아이템 5: 길을 치워라 — 9에서는 덱을 버리지 않는다",
                    g.CrewSchemes[idx].Threat + " / 덱 " + deck0);
                g.AddCrewThreat(idx, 1, "테스트");
                Check(g.CrewSchemes[idx].Threat == 3 && g.Deck.Count == Math.Max(0, deck0 - 10),
                    "아이템 5: 길을 치워라 — 10이면 덱 10장 버리고 3만 남는다",
                    g.CrewSchemes[idx].Threat + " / 덱 " + g.Deck.Count);
            }

            Section("v1.9.11 — ⑤ 어떤 경로로 위협을 놓아도 강타자 반응을 거친다");
            {
                // PlaceThreat 는 전에는 부가 음모에 위협을 그냥 더해 10을 넘겨도 발동하지 않았다.
                ui = new StubUi();
                Game g = NewSetup(ui, "wrecking_crew", Difficulty.Normal, "", "thor");
                g.Form = Form.Hero;
                g.Play.Clear();
                int idx = CrewSchemeIndex(g, "07019");
                g.CrewSchemes[idx].Threat = 0;
                g.PlaceThreat(g.CrewSchemes[idx], 9, "테스트", false);
                Check(g.CrewSchemes[idx].Threat == 9 && !g.Identity.Stunned,
                    "아이템 5: PlaceThreat 9 — 발동하지 않는다", g.CrewSchemes[idx].Threat.ToString());
                g.PlaceThreat(g.CrewSchemes[idx], 1, "테스트", false);
                Check(g.CrewSchemes[idx].Threat == 3 && g.Identity.Stunned,
                    "아이템 5: PlaceThreat 10 — 발동하고 3만 남는다", g.CrewSchemes[idx].Threat.ToString());

                // 저지로 위협을 줄이는 것은 강타자와 무관하다(0까지 내려가도 3으로 돌아오지 않는다).
                ui = new StubUi();
                g = NewSetup(ui, "wrecking_crew", Difficulty.Normal, "", "thor");
                g.Play.Clear();
                idx = CrewSchemeIndex(g, "07019");
                g.CrewSchemes[idx].Threat = 8;
                g.RemoveThreat(g.CrewSchemes[idx], 5, "테스트");
                Check(g.CrewSchemes[idx].Threat == 3,
                    "아이템 5: 저지로 8 → 3 (강타자와 별개 경로)", g.CrewSchemes[idx].Threat.ToString());
            }

            Section("v1.9.11 — ⑤ 전술적 기량(07031): 강제 반응이 발동했으면 쇄도하지 않는다");
            {
                // 9 + 2 = 11 → 강타자 발동(위협 3). 이때는 쇄도가 붙지 않는다.
                ui = new StubUi();
                Game g = NewSetup(ui, "wrecking_crew", Difficulty.Normal, "", "thor");
                g.Form = Form.Hero;
                g.Play.Clear();
                g.CrewSchemes[0].Threat = 9;
                g.CrewSchemes[1].Threat = 2;
                g.CrewSchemes[2].Threat = 5;
                g.CrewSchemes[3].Threat = 4;
                g.EncounterDeck.Clear();
                g.Log.Clear();
                ui.Chooser = p => 0;
                Card tact = g.NewCard("07031");
                g.ResolveCrewTreachery(tact);
                Check(g.CrewSchemes[0].Threat == 3 && g.Log.Any(l => l.Contains("강타자")),
                    "아이템 5: 전술적 기량 — 옮겨서 10 넘으면 강타자 발동", g.CrewSchemes[0].Threat.ToString());
                Check(!g.Log.Any(l => l.Contains("쇄도")),
                    "아이템 5: 전술적 기량 — 강제 반응이 발동했으면 쇄도 없음", string.Join(" / ", g.Log.Where(l => l.Contains("쇄도"))));

                // 5 + 1 = 6 → 강타자 미발동. 이때는 쇄도.
                ui = new StubUi();
                g = NewSetup(ui, "wrecking_crew", Difficulty.Normal, "", "thor");
                g.Form = Form.Hero;
                g.Play.Clear();
                g.CrewSchemes[0].Threat = 2;
                g.CrewSchemes[1].Threat = 1;
                g.CrewSchemes[2].Threat = 5;
                g.CrewSchemes[3].Threat = 4;
                g.EncounterDeck.Clear();
                g.Log.Clear();
                ui.Chooser = p => 0;
                tact = g.NewCard("07031");
                g.ResolveCrewTreachery(tact);
                Check(g.Log.Any(l => l.Contains("쇄도")),
                    "아이템 5: 전술적 기량 — 강제 반응이 발동하지 않으면 쇄도", string.Join(" / ", g.Log));
            }

            Section("v1.9.11 — ⑤ AddCrewThreat 는 발동 여부를 돌려준다");
            {
                ui = new StubUi();
                Game g = NewSetup(ui, "wrecking_crew", Difficulty.Normal, "", "thor");
                g.Form = Form.Hero;
                g.Play.Clear();
                int idx = CrewSchemeIndex(g, "07004");
                g.CrewSchemes[idx].Threat = 0;
                Check(!g.AddCrewThreat(idx, 9, "테스트"), "아이템 5: 9 — 미발동(false)");
                Check(g.AddCrewThreat(idx, 1, "테스트"), "아이템 5: 10 — 발동(true)");
                Check(!g.AddCrewThreat(idx, 0, "테스트"), "아이템 5: 0 — 아무 일 없음(false)");
            }
        }
    }
}
