using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// 잔존 근사 지시 6·11·12·13·17·19·20 킵 (2026-12-26).
    /// 6 전술적 기량(07031) 동률 분배 선택 창,
    /// 11 도발(07035) 등 최대 체력 직접 가산의 동적 보정 전환과 무효 중 격파,
    /// 12 사냥꾼 크레이븐(27097)·고급 패션(27109) 조종 카드 후보 확장,
    /// 13 헤드풀(44014) 적끼리 실제 공격 프레임, 17 손 진입 공용 진입점,
    /// 19 초인 유괴(50081) 이탈 경로 확장, 20 블랙 위도우(50064~50066) 공격 트리거 전 진입점.
    /// </summary>
    public static partial class Program
    {
        private static void ResidualApprox20261226(StubUi ui)
        {
            Section("잔존 근사 6·11·12·13·17·19·20 킵 (2026-12-26)");
            ui.MultiChooser = null; ui.PayOverride = null; ui.Chooser = p => 0;

            // ── 6. 전술적 기량(07031) — 가장 많은 음모 동률이면 분배를 고른다
            {
                Game g = NewSetup(ui, "wrecking_crew", Difficulty.Normal, "", "thor");
                g.Form = Form.Hero; g.Play.Clear(); g.EncounterDeck.Clear();
                g.CrewSchemes[0].Threat = 5; g.CrewSchemes[1].Threat = 5;
                g.CrewSchemes[2].Threat = 1; g.CrewSchemes[3].Threat = 2;
                ui.Prompts.Clear();
                ui.Chooser = p => 0;   // 첫 음모 0 · 둘째 음모 1
                g.ResolveCrewTreachery(g.NewCard("07031"));
                Check(ui.Prompts.Count(p => p.PreviewCode == "07031") == 1,
                    "6 전술적 기량: 동률 분배 창 1개");
                Check(g.CrewSchemes[0].Threat == 5 && g.CrewSchemes[1].Threat == 6 &&
                      g.CrewSchemes[2].Threat == 0 && g.CrewSchemes[3].Threat == 2,
                    "6 전술적 기량: 고른 분배대로 위협 이동(균등 자동 아님)",
                    string.Join(",", g.CrewSchemes.Select(s => s.Threat)));
            }
            {
                // 셋 동률 — 차례로 고르고 나머지는 마지막 음모로
                Game g = NewSetup(ui, "wrecking_crew", Difficulty.Normal, "", "thor");
                g.Form = Form.Hero; g.Play.Clear(); g.EncounterDeck.Clear();
                g.CrewSchemes[0].Threat = 4; g.CrewSchemes[1].Threat = 4;
                g.CrewSchemes[2].Threat = 4; g.CrewSchemes[3].Threat = 1;
                ui.Prompts.Clear();
                ui.Chooser = p => p.Options.Count - 1;   // 첫 음모에 전부
                g.ResolveCrewTreachery(g.NewCard("07031"));
                Check(ui.Prompts.Count(p => p.PreviewCode == "07031") == 2,
                    "6 전술적 기량: 셋 동률이면 분배 창 2개");
                Check(g.CrewSchemes[0].Threat == 5 && g.CrewSchemes[1].Threat == 4 &&
                      g.CrewSchemes[2].Threat == 4 && g.CrewSchemes[3].Threat == 0,
                    "6 전술적 기량: 셋 동률 분배 적용",
                    string.Join(",", g.CrewSchemes.Select(s => s.Threat)));
            }
            {
                // 한쪽에 몰아 강제 반응을 발동시키면 쇄도 없음
                Game g = NewSetup(ui, "wrecking_crew", Difficulty.Normal, "", "thor");
                g.Form = Form.Hero; g.Play.Clear(); g.EncounterDeck.Clear(); g.Log.Clear();
                g.CrewSchemes[0].Threat = 9; g.CrewSchemes[1].Threat = 9;
                g.CrewSchemes[2].Threat = 2; g.CrewSchemes[3].Threat = 3;
                ui.Chooser = p => p.Options.Count - 1;   // 첫 음모 2 · 둘째 0
                g.ResolveCrewTreachery(g.NewCard("07031"));
                Check(g.CrewSchemes[0].Threat == 3 && g.CrewSchemes[1].Threat == 9 &&
                      !g.Log.Any(l => l.Contains("쇄도")),
                    "6 전술적 기량: 몰아줘 강제 반응 발동 시 쇄도 없음",
                    string.Join(",", g.CrewSchemes.Select(s => s.Threat)));
            }

            // ── 11. 도발(07035) — 본문 무효면 +3 해제, 무효 중 격파
            {
                Game g = NewSetup(ui, "wrecking_crew", Difficulty.Normal, "", "spider-man");
                g.Form = Form.Hero;
                Card taunt = g.NewCard("07035");
                g.AttachWreckingCrew(taunt);
                Card pile = g.CrewVillains.First(v => v.Attachments.Contains(taunt));
                int baseHp = pile.MaxHpBase;
                Check(pile.MaxHp == baseHp + 3, "11 도발: 장착 시 체력 +3");
                g.VivianBlankedCards.Add(taunt);
                Check(pile.MaxHp == baseHp, "11 도발: 본문 무효면 체력 +3 해제",
                    pile.MaxHp + " vs " + baseHp);
                g.VivianBlankedCards.Remove(taunt);
                Check(pile.MaxHp == baseHp + 3, "11 도발: 무효가 풀리면 체력 +3 복귀");
                // 무효 중 최대 체력 감소로 격파
                pile.Damage = baseHp;
                g.VivianBlankedCards.Add(taunt);
                g.CheckBlankedMaxHpDefeats();
                Check(!g.CrewVillains.Contains(pile),
                    "11 도발: 무효로 최대 체력이 줄어 격파");
            }
            {
                // 요르문간드(21189b) — 로키 +4[per_hero] 동적 보정
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "thor");
                Card loki = g.NewCard("21161"); loki.MaxHp = loki.Def.Hp;
                Card jorm = g.NewCard("21189b"); jorm.Zone = Zone.Play; jorm.Host = loki;
                loki.Attachments.Add(jorm);
                Check(loki.MaxHp == loki.Def.Hp + 4, "11 요르문간드: 로키 체력 +4");
                g.VivianBlankedCards.Add(jorm);
                Check(loki.MaxHp == loki.Def.Hp, "11 요르문간드: 본문 무효면 +4 해제");
            }
            {
                // 같은 직접 가산 패턴 전수 — 하수인 장착물 표
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
                var table = new[]
                {
                    ("01163", 3), ("27028", 4), ("32077", 5), ("32115", 2),
                    ("32170", 4), ("04117", 2), ("04118", 2), ("04119", 2),
                    ("56080", 2), ("57029", 4), ("39067", 3),
                    ("24038", 4), ("24040", 3), ("29031", 3), ("32044", 2), ("27172", 1)
                };
                foreach (var (code, bonus) in table)
                {
                    Card minion = g.NewCard("01101"); minion.MaxHp = minion.Def.Hp;
                    Card att = g.NewCard(code); att.Zone = Zone.Play; att.Host = minion;
                    minion.Attachments.Add(att);
                    Check(minion.MaxHp == minion.Def.Hp + bonus,
                        $"11 {code}: 장착 시 체력 +{bonus}");
                    g.VivianBlankedCards.Add(att);
                    Check(minion.MaxHp == minion.Def.Hp,
                        $"11 {code}: 본문 무효면 체력 +{bonus} 해제");
                    g.VivianBlankedCards.Remove(att);
                }
                // 적응형 장갑(32096) 빌런 +8 · 호프를 붙잡은 자(40105b) +6
                Card villain = g.Villain;
                int vBase = villain.MaxHpBase;
                Card armor = g.NewCard("32096"); armor.Zone = Zone.Play; armor.Host = villain;
                villain.Attachments.Add(armor);
                Check(villain.MaxHp == vBase + 8, "11 적응형 장갑: 빌런 체력 +8");
                g.VivianBlankedCards.Add(armor);
                Check(villain.MaxHp == vBase, "11 적응형 장갑: 본문 무효면 +8 해제");
                g.VivianBlankedCards.Remove(armor);
                villain.Attachments.Remove(armor);
                Card hope = g.NewCard("40105b"); hope.Zone = Zone.Play; hope.Host = villain;
                villain.Attachments.Add(hope);
                Check(villain.MaxHp == vBase + 6, "11 호프를 붙잡은 자: 빌런 체력 +6");
                g.VivianBlankedCards.Add(hope);
                Check(villain.MaxHp == vBase, "11 호프를 붙잡은 자: 본문 무효면 +6 해제");
                g.VivianBlankedCards.Remove(hope);
                villain.Attachments.Remove(hope);
                Card focus = g.NewCard("55034b"); focus.Zone = Zone.Play; focus.Host = villain;
                villain.Attachments.Add(focus);
                Check(villain.MaxHp == vBase + 3, "11 완전한 집중: 빌런 체력 +3");
                g.VivianBlankedCards.Add(focus);
                Check(villain.MaxHp == vBase, "11 완전한 집중: 본문 무효면 +3 해제");
                g.VivianBlankedCards.Remove(focus);
                villain.Attachments.Remove(focus);
            }
            {
                // "불멸의" 클로(01127) — 음모 존재·무효 연동 +10
                Game g = NewSetup(ui, "klaw", Difficulty.Normal, "bomb_scare", "spider-man");
                int vBase = g.Villain.MaxHpBase;
                Card scheme = g.SideSchemes.FirstOrDefault(s => s.Def.Code == "01127");
                if (scheme == null)
                {
                    scheme = g.NewCard("01127"); scheme.Zone = Zone.Play;
                    g.SideSchemes.Add(scheme);
                }
                Check(g.Villain.MaxHp == vBase + 10, "11 불멸의 클로: 음모가 있으면 체력 +10",
                    g.Villain.MaxHp + " vs " + (vBase + 10));
                g.VivianBlankedCards.Add(scheme);
                Check(g.Villain.MaxHp == vBase, "11 불멸의 클로: 음모 본문 무효면 +10 해제");
                g.VivianBlankedCards.Remove(scheme);
                g.SideSchemes.Remove(scheme);
                Check(g.Villain.MaxHp == vBase, "11 불멸의 클로: 음모가 떠나면 +10 해제");
            }
            {
                // 장착물이 떠나면 격파 검사(유전자 강화 01163 버리기)
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
                Card minion = g.NewCard("01101"); minion.Zone = Zone.Play;
                minion.MaxHp = minion.Def.Hp; minion.EngagedWith = g.Active;
                g.Minions.Add(minion);
                Card att = g.NewCard("01163"); att.Zone = Zone.Play; att.Host = minion;
                minion.Attachments.Add(att);
                minion.Damage = minion.Def.Hp;
                Check(g.Minions.Contains(minion), "11 유전자 강화: +3 덕에 생존");
                g.DiscardFromPlay(att);
                Check(!g.Minions.Contains(minion),
                    "11 유전자 강화: 장착물이 떠나 최대 체력이 줄어 격파");
            }

            // ── 12. 조종 카드 후보 — 서포트 장착·적 장착·음모 장착 업그레이드
            {
                Game g = NewSetup(ui, "sinister_six", Difficulty.Normal, "", "spider-man", 26);
                g.TestFreePlay = true; g.Form = Form.Hero; g.Play.Clear();
                Card support = g.NewCard("01092"); support.Zone = Zone.Play; g.Play.Add(support);
                Card upOnSupport = g.NewCard("27009"); upOnSupport.Zone = Zone.Play;
                upOnSupport.Host = support; upOnSupport.Owner = g.Active;
                support.Attachments.Add(upOnSupport);
                Card upOnEnemy = g.NewCard("01009"); upOnEnemy.Zone = Zone.Play;
                upOnEnemy.Host = g.Villain; upOnEnemy.Owner = g.Active;
                g.Villain.Attachments.Add(upOnEnemy);
                Card scheme = g.NewCard("01107"); scheme.Zone = Zone.Play; g.SideSchemes.Add(scheme);
                Card upOnScheme = g.NewCard("03032"); upOnScheme.Zone = Zone.Play;
                upOnScheme.Host = scheme; upOnScheme.Owner = g.Active;
                scheme.Attachments.Add(upOnScheme);
                Card encAtt = g.NewCard("01163"); encAtt.Zone = Zone.Play; encAtt.Host = g.Villain;
                g.Villain.Attachments.Add(encAtt);
                var pool = g.HoodControlledCards(CardType.Upgrade, CardType.Support);
                Check(pool.Contains(upOnSupport), "12 서포트에 장착된 업그레이드도 조종 후보");
                Check(pool.Contains(upOnEnemy), "12 적에게 붙은 플레이어 업그레이드도 조종 후보");
                Check(pool.Contains(upOnScheme), "12 음모에 붙은 플레이어 업그레이드도 조종 후보");
                Check(!pool.Contains(encAtt), "12 조우 장착물은 조종 후보 아님");
            }
            {
                // 크레이븐(27097) — 서포트 장착 업그레이드만 있으면 그걸 버린다
                Game g = NewSetup(ui, "sinister_six", Difficulty.Normal, "", "spider-man", 26);
                g.TestFreePlay = true; g.Form = Form.Hero; g.Play.Clear();
                Card support = g.NewCard("01092"); support.Zone = Zone.Play;
                // 서포트 자체는 후보에서 빼기 위해 영속 표시 대신 플레이 영역 밖에 둔다:
                // 호스트가 Play에 있어야 하므로, 대신 업그레이드만 후보가 되게
                // 서포트를 조종 후보 종류(업그레이드·서포트) 중 서포트로 두되
                // 선택 창에서 업그레이드를 고르게 한다.
                g.Play.Add(support);
                Card up = g.NewCard("27009"); up.Zone = Zone.Play;
                up.Host = support; up.Owner = g.Active;
                support.Attachments.Add(up);
                Card kraven = g.NewCard("27097"); kraven.Zone = Zone.Play; g.CrewVillains.Add(kraven);
                ui.Prompts.Clear();
                ui.Chooser = p =>
                {
                    for (int i = 0; i < p.Options.Count; i++)
                        if (p.Options[i].Tag == up) return i;
                    return 0;
                };
                g.SmSinisterSixAfterAttack(kraven, true);
                Check(!support.Attachments.Contains(up) && g.Discard.Contains(up),
                    "12 크레이븐: 서포트 장착 업그레이드를 버릴 수 있다");
                ui.Chooser = p => 0;
            }
            {
                // 고급 패션(27109) — 최고 비용은 적 장착, 최저 비용은 음모 장착
                Game g = NewSetup(ui, "sinister_six", Difficulty.Normal, "", "spider-man", 26);
                g.TestFreePlay = true; g.Form = Form.Hero; g.Play.Clear();
                Card support = g.NewCard("01092"); support.Zone = Zone.Play; g.Play.Add(support);
                Card upOnSupport = g.NewCard("27009"); upOnSupport.Zone = Zone.Play;
                upOnSupport.Host = support; upOnSupport.Owner = g.Active;
                support.Attachments.Add(upOnSupport);
                Card upOnEnemy = g.NewCard("01009"); upOnEnemy.Zone = Zone.Play;
                upOnEnemy.Host = g.Villain; upOnEnemy.Owner = g.Active;
                g.Villain.Attachments.Add(upOnEnemy);
                Card scheme = g.NewCard("01107"); scheme.Zone = Zone.Play; g.SideSchemes.Add(scheme);
                Card upOnScheme = g.NewCard("03032"); upOnScheme.Zone = Zone.Play;
                upOnScheme.Host = scheme; upOnScheme.Owner = g.Active;
                scheme.Attachments.Add(upOnScheme);
                Card electro = g.NewCard("27095"); electro.Zone = Zone.Play; g.CrewVillains.Add(electro);
                Card kraven = g.NewCard("27097"); kraven.Zone = Zone.Play; g.CrewVillains.Add(kraven);
                g.ResolveEncounter(g.NewCard("27109"));
                Check(g.Discard.Contains(upOnEnemy),
                    "12 고급 패션: 최고 비용 적 장착 업그레이드를 버린다");
                Check(g.Discard.Contains(upOnScheme),
                    "12 고급 패션: 최저 비용 음모 장착 업그레이드를 버린다");
                Check(support.Attachments.Contains(upOnSupport),
                    "12 고급 패션: 중간 비용 서포트 장착 업그레이드는 남는다");
            }

            // ── 13. 헤드풀(44014) — 하수인이 다른 적을 실제 공격(관통·기절 대체)
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "deadpool", 42);
                g.Form = Form.Hero; g.Hand.Clear(); g.Minions.Clear();
                Card headpool = g.NewCard("44014"); headpool.Zone = Zone.Play;
                headpool.Owner = g.Active; headpool.MaxHp = headpool.Def.Hp; g.Play.Add(headpool);
                Card crossfire = g.NewCard("04027"); crossfire.Zone = Zone.Play;   // 공격 관통, 공격력 2
                crossfire.MaxHp = crossfire.Def.Hp; crossfire.EngagedWith = g.Active;
                g.Minions.Add(crossfire);
                g.AddStatus(g.Villain, Status.Tough, "강인함");
                int villain0 = g.Villain.Damage;
                ui.Chooser = p => p.Options.FindIndex(o => ReferenceEquals(o.Tag, g.Villain));
                g.W74HeadpoolAfterAttack(headpool, crossfire);
                Check(g.Villain.Damage == villain0 + 2 && !g.Villain.Tough,
                    "13 헤드풀: 관통 공격이 강인함을 벗기고 피해 2",
                    g.Villain.Damage + "/" + villain0 + " tough=" + g.Villain.Tough);
                ui.Chooser = p => 0;
            }
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "deadpool", 42);
                g.Form = Form.Hero; g.Hand.Clear(); g.Minions.Clear();
                Card headpool = g.NewCard("44014"); headpool.Zone = Zone.Play;
                headpool.Owner = g.Active; headpool.MaxHp = headpool.Def.Hp; g.Play.Add(headpool);
                Card minion = g.NewCard("01101"); minion.Zone = Zone.Play;
                minion.MaxHp = minion.Def.Hp; minion.EngagedWith = g.Active;
                g.Minions.Add(minion);
                g.AddStatus(minion, Status.Stunned, "기절");
                int villain0 = g.Villain.Damage;
                ui.Chooser = p => p.Options.FindIndex(o => ReferenceEquals(o.Tag, g.Villain));
                g.W74HeadpoolAfterAttack(headpool, minion);
                Check(g.Villain.Damage == villain0 && !minion.Stunned,
                    "13 헤드풀: 기절한 하수인은 공격 대신 기절만 제거",
                    g.Villain.Damage + "/" + villain0 + " stunned=" + minion.Stunned);
                ui.Chooser = p => 0;
            }

            // ── 17. 손 진입 공용 진입점 — 드로우 아닌 경로도 반응 발동
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
                g.Form = Form.Hero; g.Hand.Clear();
                g.Threat = 5; if (g.MainScheme != null) g.MainScheme.Threat = 5;
                Card destiny = g.NewCard("45172");   // 캠페인 동료: 손에 들어온 뒤 위협 2 제거
                ui.Chooser = p => 0;   // 반응 사용
                bool entered = g.EnterHand(g.Active, destiny);
                Check(entered && g.Hand.Contains(destiny) && g.Threat == 3,
                    "17 캠페인 동료: EnterHand 경로로 반응 발동(위협 5→3)",
                    g.Threat.ToString());
            }
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
                g.Form = Form.Hero; g.Hand.Clear();
                Card refugees = g.NewCard("45178");   // 겁에 질린 난민: 공개+1장 드로우
                bool entered = g.EnterHand(g.Active, refugees);
                Check(entered && g.Play.Contains(refugees) && !g.Hand.Contains(refugees) &&
                      g.Hand.Count == 1,
                    "17 겁에 질린 난민: EnterHand로 공개+드로우 1장",
                    "hand=" + g.Hand.Count);
            }
            {
                // 의무 공개 경로도 한 번만 (중복 훅 없음)
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
                g.Form = Form.Hero; g.Hand.Clear();
                Card refugees = g.NewCard("45178");
                g.W83ResolveObligation(refugees);
                Check(g.Play.Contains(refugees) && g.Hand.Count == 1,
                    "17 겁에 질린 난민 의무 공개: 드로우 정확히 1장",
                    "hand=" + g.Hand.Count);
            }
            {
                // 롤백 복원(trigger=false)은 반응 없음
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
                g.Form = Form.Hero; g.Hand.Clear();
                g.Threat = 5; if (g.MainScheme != null) g.MainScheme.Threat = 5;
                Card destiny = g.NewCard("45172");
                ui.Prompts.Clear();
                g.EnterHand(g.Active, destiny, false);
                Check(g.Hand.Contains(destiny) && g.Threat == 5 && ui.Prompts.Count == 0,
                    "17 롤백 복원 진입은 반응 없음", g.Threat.ToString());
            }

            // ── 19. 초인 유괴(50081) — 손행·덱 섞기·직접 손 진입 이탈도 끼워 넣기
            {
                Game g = NewSetup(ui, "black_widow_villain", Difficulty.Normal, "aim_abduction", "spider-man");
                g.Form = Form.Hero; g.Hand.Clear(); g.Minions.Clear();
                Card scheme = g.NewCard("50081"); scheme.Zone = Zone.Play; scheme.Threat = 2;
                g.SideSchemes.Add(scheme);
                Card redwing = g.NewCard("53002"); redwing.Zone = Zone.Play;   // 레드윙 비용 2
                redwing.Owner = g.Active; redwing.MaxHp = redwing.Def.Hp; g.Play.Add(redwing);
                ui.Chooser = p => 0;
                g.W97Redwing(redwing);
                Check(scheme.Attachments.Contains(redwing) && !g.Hand.Contains(redwing) &&
                      scheme.Threat == 2 + redwing.Def.Cost,
                    "19 레드윙 손행 이탈: 초인 유괴 아래 끼워지고 비용만큼 위협",
                    scheme.Threat.ToString());
            }
            {
                Game g = NewSetup(ui, "black_widow_villain", Difficulty.Normal, "aim_abduction", "spider-man");
                g.Form = Form.Hero; g.Hand.Clear(); g.Minions.Clear();
                Card scheme = g.NewCard("50081"); scheme.Zone = Zone.Play; scheme.Threat = 2;
                g.SideSchemes.Add(scheme);
                Card pinpoint = g.NewCard("29035"); pinpoint.Zone = Zone.Play;
                pinpoint.Owner = g.Active; pinpoint.MaxHp = pinpoint.Def.Hp; g.Play.Add(pinpoint);
                Card ally = g.NewCard("01002"); ally.Zone = Zone.Play;   // 블랙 캣 비용 2
                ally.Owner = g.Active; ally.MaxHp = ally.Def.Hp; g.Play.Add(ally);
                ui.Chooser = p => 0;   // 핀포인트 사용 — 덱에 섞는다
                g.DiscardFromPlay(ally);
                Check(scheme.Attachments.Contains(ally) && !g.Deck.Contains(ally),
                    "19 핀포인트 덱 섞기 이탈: 초인 유괴 아래 끼워짐");
            }
            {
                Game g = NewSetup(ui, "black_widow_villain", Difficulty.Normal, "aim_abduction", "spider-man");
                g.Form = Form.Hero; g.Hand.Clear(); g.Minions.Clear();
                Card scheme = g.NewCard("50081"); scheme.Zone = Zone.Play; scheme.Threat = 2;
                g.SideSchemes.Add(scheme);
                Card ally = g.NewCard("01002"); ally.Zone = Zone.Play;
                ally.Owner = g.Active; ally.MaxHp = ally.Def.Hp; g.Play.Add(ally);
                bool entered = g.EnterHand(g.Active, ally);
                Check(!entered && scheme.Attachments.Contains(ally) && !g.Hand.Contains(ally),
                    "19 플레이 중 동료의 손 진입: 초인 유괴가 먼저 끼워 넣음");
            }

            // ── 20. 블랙 위도우(50064) — 피해 0·전부 방지된 직접 공격도 준비 발동
            {
                Game g = NewSetup(ui, "black_widow_villain", Difficulty.Normal, "aim_abduction", "spider-man");
                g.Form = Form.Hero; g.Hand.Clear(); g.Minions.Clear();
                g.Threat = 2; if (g.MainScheme != null) g.MainScheme.Threat = 2;
                g.EncounterDeck.Clear();
                Card top = g.NewCard("50077"); top.Zone = Zone.EncounterDeck;   // 비밀 작전(준비)
                g.EncounterDeck.Add(top);
                Card src = g.NewCard("01005");   // [[Attack]] 이벤트 정의
                using (g.EffectScope(src.Name, src.Def.Code, null, src, true))
                    g.DealDamage(g.Villain, 0, false, "시험 공격 능력");
                Check(!g.EncounterDeck.Contains(top) && g.Villain.Damage == 0,
                    "20 피해 0 직접 공격도 준비 발동(조우 덱 맨 위 버림)");
            }
            {
                Game g = NewSetup(ui, "black_widow_villain", Difficulty.Normal, "aim_abduction", "spider-man");
                g.Form = Form.Hero; g.Hand.Clear(); g.Minions.Clear();
                g.Threat = 2; if (g.MainScheme != null) g.MainScheme.Threat = 2;
                Card armor = g.NewCard("14027"); armor.Zone = Zone.Play;   // 진동 저항: 공격 피해 -1
                armor.Host = g.Villain; g.Villain.Attachments.Add(armor);
                g.EncounterDeck.Clear();
                Card top = g.NewCard("50077"); top.Zone = Zone.EncounterDeck;
                g.EncounterDeck.Add(top);
                Card src = g.NewCard("01005");
                using (g.EffectScope(src.Name, src.Def.Code, null, src, true))
                    g.DealDamage(g.Villain, 1, false, "시험 공격 능력");
                Check(!g.EncounterDeck.Contains(top) && g.Villain.Damage == 0,
                    "20 전부 방지된 직접 공격도 준비 발동");
            }
            {
                // 위협 0이라 준비 미해결 — 피해 0 직접 공격에서도 건틀릿 반응 제시
                Game g = NewSetup(ui, "black_widow_villain", Difficulty.Normal, "aim_abduction", "spider-man");
                g.Form = Form.Hero; g.Hand.Clear(); g.Minions.Clear();
                g.Threat = 0; if (g.MainScheme != null) g.MainScheme.Threat = 0;
                Card gauntlet = g.NewCard("50068"); gauntlet.Zone = Zone.Play;
                gauntlet.Host = g.Villain; g.Villain.Attachments.Add(gauntlet);
                ui.Chooser = p => 0;   // 건틀릿 버린다
                Card src = g.NewCard("01005");
                using (g.EffectScope(src.Name, src.Def.Code, null, src, true))
                    g.DealDamage(g.Villain, 0, false, "시험 공격 능력");
                Check(!g.Villain.Attachments.Contains(gauntlet),
                    "20 피해 0·준비 미해결 직접 공격에서도 건틀릿 반응 제시");
            }
            // ── 14. Git Gud(44028) 직전 승패 기록 · 쉬는 시간(44046) 타이머
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "deadpool", 2614);
                g.Progress = Progress.CreateNew();
                g.Progress.AutoSave = false;
                Check(g.W74GitGudDiscount && g.ComputeCost(CardDatabase.Get("44028")) == 0,
                    "14 Git Gud: 기록 없으면(첫 게임) 비용 -2");
                g.Progress.Data.LastGameWon = true;
                Check(!g.W74GitGudDiscount && g.ComputeCost(CardDatabase.Get("44028")) == 2,
                    "14 Git Gud: 직전 승리면 할인 없음");
                g.Progress.Data.LastGameWon = false;
                Check(g.W74GitGudDiscount && g.ComputeCost(CardDatabase.Get("44028")) == 0,
                    "14 Git Gud: 직전 패배면 비용 -2");
                // 종료 시 기록 + progress.json 왕복
                g.RecordLastGameResult(true);
                string tmp = System.IO.Path.Combine(System.IO.Path.GetTempPath(),
                    "madak-lastgame-" + System.Guid.NewGuid().ToString("N") + ".json");
                try
                {
                    ProgressStore.Save(g.Progress, tmp);
                    Progress loaded = ProgressStore.Load(tmp);
                    Check(loaded.Data.LastGameWon == true,
                        "14 Git Gud: 직전 승리가 progress.json에 저장·복원된다");
                    g.RecordLastGameResult(false);
                    ProgressStore.Save(g.Progress, tmp);
                    Check(ProgressStore.Load(tmp).Data.LastGameWon == false,
                        "14 Git Gud: 직전 패배가 progress.json에 저장·복원된다");
                }
                finally { try { System.IO.File.Delete(tmp); } catch { } }
            }
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "deadpool", 2615);
                g.Form = Form.AlterEgo; g.Identity.Damage = 5;
                ChoicePrompt seen = null;
                ui.Chooser = p => { seen = p; p.TimerElapsedSeconds = 185; return 0; };
                g.W74BreakTime();
                Check(seen != null && seen.BreakTimer && seen.Options.Count == 1 &&
                      seen.Options[0].Label == "회복한다" && !seen.Cancelable,
                    "14 쉬는 시간: 타이머 창에 회복 버튼만 있다");
                Check(g.Identity.Damage == 2,
                    "14 쉬는 시간: 185초 경과면 3분으로 내림해 피해 3 치료",
                    g.Identity.Damage.ToString());
                g.Identity.Damage = 5;
                ui.Chooser = p => { p.TimerElapsedSeconds = 59; return 0; };
                g.W74BreakTime();
                Check(g.Identity.Damage == 5,
                    "14 쉬는 시간: 1분 미만이면 회복 0", g.Identity.Damage.ToString());
                Check(Game.BreakTimeHeal(60) == 1 && Game.BreakTimeHeal(119) == 1 &&
                      Game.BreakTimeHeal(120) == 2 && Game.BreakTimeHeal(-1) == 0,
                    "14 쉬는 시간: 회복량은 경과 분 내림");
                ui.Chooser = p => 0;
            }

            // ── 15. 출동 준비(45017) 장착 가능 판정
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 2616);
                g.Form = Form.Hero; g.RecalcIdentity();
                Card spiderAlly = g.NewCard("31022");   // 스파이더맨 동료
                Card cable = g.NewCard("45011");       // 케이블 [[엑스포스]]
                Card blackCat = g.NewCard("01002");
                Check(g.CanAttachUpgradeToAlly(spiderAlly, CardDatabase.Get("30029"), g.Active),
                    "15 위대한 거미줄의 전사: 제목에 Spider 있는 동료 가능");
                Check(!g.CanAttachUpgradeToAlly(cable, CardDatabase.Get("30029"), g.Active),
                    "15 위대한 거미줄의 전사: 이름 지정이라 케이블 불가");
                Check(g.CanAttachUpgradeToAlly(blackCat, CardDatabase.Get("03025"), g.Active),
                    "15 명예 어벤져: 아이덴티티 [[어벤져]]면 가능");
                g.Form = Form.AlterEgo; g.RecalcIdentity();
                Check(!g.CanAttachUpgradeToAlly(blackCat, CardDatabase.Get("03025"), g.Active),
                    "15 명예 어벤져: 플레이 제한 문구 — 일상 형태(특성 없음)면 불가");
                Check(!g.CanAttachUpgradeToAlly(blackCat, CardDatabase.Get("56131"), g.Active),
                    "15 리더 지정 업그레이드는 동료에게 불가");
                // 훈련 중복·동료당 최대 1장 중복
                Card trained = g.NewCard("45011");
                Card danger = g.NewCard("33015"); danger.Zone = Zone.Play; danger.Host = trained;
                trained.Attachments.Add(danger);
                Check(!g.CanAttachUpgradeToAlly(trained, CardDatabase.Get("32013"), g.Active),
                    "15 훈련 업그레이드: 동료당 1장이라 이미 훈련 있으면 불가");
                Check(!g.CanAttachUpgradeToAlly(cable, CardDatabase.Get("32013"), g.Active),
                    "15 보호 훈련(표에 없는 카드): [[엑스맨]] 전용이라 [[엑스포스]] 케이블 불가");
                Card inspired = g.NewCard("01074"); inspired.Zone = Zone.Play; inspired.Host = blackCat;
                blackCat.Attachments.Add(inspired);
                Check(!g.CanAttachUpgradeToAlly(blackCat, CardDatabase.Get("21057"), g.Active),
                    "15 영감 재판: 동료당 최대 1장 중복 불가");
                // 사이드킥 — 아이덴티티 전용 동료만, 덱마다 1장
                Check(g.CanAttachUpgradeToAlly(blackCat, CardDatabase.Get("45015"), g.Active),
                    "15 사이드킥: 아이덴티티 전용 동료 가능");
                Check(!g.CanAttachUpgradeToAlly(cable, CardDatabase.Get("45015"), g.Active),
                    "15 사이드킥: 일반 동료 불가");
                Card sidekickInPlay = g.NewCard("45015"); sidekickInPlay.Zone = Zone.Play;
                g.Play.Add(sidekickInPlay);
                Check(!g.CanAttachUpgradeToAlly(blackCat, CardDatabase.Get("45015"), g.Active),
                    "15 사이드킥: 덱마다 최대 1장이라 이미 있으면 불가");
                g.Play.Remove(sidekickInPlay);
            }
            {
                // 쌍 후보 — 붙일 업그레이드가 있는 동료만 후보라 특정 탐색이 된다
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "bishop", 2617);
                g.Form = Form.AlterEgo; g.RecalcIdentity();
                g.Deck.Clear(); g.Discard.Clear(); g.Hand.Clear(); g.Play.Clear();
                Card blackCat = g.NewCard("01002"); blackCat.Zone = Zone.Deck; blackCat.Owner = g.Active;
                g.Deck.Add(blackCat);
                Card cable = g.NewCard("45011"); cable.Zone = Zone.Deck; cable.Owner = g.Active;
                g.Deck.Add(cable);
                Card suit = g.NewCard("45014"); suit.Zone = Zone.Discard; suit.Owner = g.Active;
                g.Discard.Add(suit);
                ui.Chooser = p => 0;
                g.W82SuitUp();
                Check(g.Hand.Contains(cable) && g.Hand.Contains(suit) &&
                      !g.Hand.Contains(blackCat),
                    "15 출동 준비: 첨단 슈트 붙일 수 있는 케이블만 동료 후보라 쌍으로 탐색",
                    string.Join(",", g.Hand.Select(c => c.Def.Code)));
                ui.Chooser = p => 0;
            }

            // ── 23. 예민한 청각(60004) 공격 대상 전환 강제
            {
                var g = new Game(ui, 2623);
                g.NewGame(new GameSetup("rhino", Difficulty.Normal, "bomb_scare",
                    "spider-man", "daredevil"));
                PlayerState p1 = g.Players[0], p2 = g.Players[1];
                foreach (PlayerState pl in g.Players)
                {
                    pl.Form = Form.Hero; pl.Hand.Clear(); pl.Play.Clear();
                    pl.Identity.Damage = 0; pl.Identity.Exhausted = false;
                }
                g.Minions.Clear();
                Card minion = g.NewCard("01101"); minion.Zone = Zone.Play;
                minion.MaxHp = minion.Def.Hp; minion.EngagedWith = p1;
                g.Minions.Add(minion);
                Card hearing = g.NewCard("60004"); hearing.Zone = Zone.Play;
                hearing.Owner = p2; hearing.Host = minion;
                minion.Attachments.Add(hearing);
                ui.Chooser = p =>
                {
                    if (p.Title.Contains("예민한 청각")) return 0;
                    if (p.Mode == ChoiceMode.Defense)
                    {
                        int i = p.Options.FindIndex(o => o.Label.Contains("그냥 맞는다"));
                        return i >= 0 ? i : 0;
                    }
                    return -1;
                };
                using (g.As(p1)) g.MinionAttack(minion, false, true, 5);
                Check(p1.Identity.Damage == 0 && p2.Identity.Damage == 3,
                    "23 예민한 청각: 대상이 데어데블로 바뀌어 -3 피해 3을 데어데블이 받는다",
                    p1.Identity.Damage + "/" + p2.Identity.Damage);
                Check(!minion.Attachments.Contains(hearing) && g.Active == p1,
                    "23 예민한 청각: 카드 버려지고 공격 뒤 원래 플레이어로 복원");
                ui.Chooser = p => 0;
            }

            // ── 27. 표적 관측수(51038) 교전 전 난입 전 경로
            {
                var g = new Game(ui, 2627);
                g.NewGame(new GameSetup("rhino", Difficulty.Normal, "bomb_scare",
                    "spider-man", "captain-marvel"));
                PlayerState p1 = g.Players[0], p2 = g.Players[1];
                foreach (PlayerState pl in g.Players)
                {
                    pl.Form = Form.Hero; pl.Hand.Clear(); pl.Play.Clear();
                    pl.Identity.Damage = 0;
                }
                g.Minions.Clear();
                Card spotter = g.NewCard("51038"); spotter.Zone = Zone.Play;
                spotter.Owner = p2; spotter.Counters = 2;
                p2.Play.Add(spotter);
                Card minion = g.NewCard("01101"); minion.Zone = Zone.Play;
                minion.MaxHp = minion.Def.Hp; minion.EngagedWith = p2;
                g.Minions.Add(minion);
                int spotterPrompts = 0;
                ui.Chooser = p =>
                {
                    if (p.Title.Contains("표적 관측수")) { spotterPrompts++; return 0; }
                    return -1;
                };
                // 등장 외 경로 — 교전 상대 변경(p2 → p1)에서도 제시된다
                minion.EngagedWith = p1;
                Check(spotterPrompts == 1 && minion.EngagedWith == p2 && spotter.Counters == 1,
                    "27 표적 관측수: 교전 상대 변경 경로에서도 가로챈다",
                    spotterPrompts + "/" + spotter.Counters);
                // 단계 끝까지 활성화 불가
                ui.Chooser = p => p.Mode == ChoiceMode.Defense
                    ? System.Math.Max(0, p.Options.FindIndex(o => o.Label.Contains("그냥 맞는다"))) : -1;
                using (g.As(p2)) g.MinionAttack(minion, false, true, 5);
                Check(p2.Identity.Damage == 0,
                    "27 표적 관측수: 가로챈 하수인은 활성화할 수 없다",
                    p2.Identity.Damage.ToString());
                ui.Chooser = p => 0;
            }
            {
                // 등장 경로 이중 제시 없음
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 2628);
                g.Form = Form.Hero; g.Hand.Clear(); g.Minions.Clear(); g.Play.Clear();
                Card spotter = g.NewCard("51038"); spotter.Zone = Zone.Play;
                spotter.Owner = g.Active; spotter.Counters = 2;
                g.Play.Add(spotter);
                int spotterPrompts = 0;
                ui.Chooser = p =>
                {
                    if (p.Title.Contains("표적 관측수")) { spotterPrompts++; return 0; }
                    return -1;
                };
                Card minion = g.NewCard("01101");
                g.PutMinion(minion, false);
                Check(spotterPrompts == 1 && spotter.Counters == 1,
                    "27 표적 관측수: 등장 경로에서 한 번만 제시된다",
                    spotterPrompts + "/" + spotter.Counters);
                ui.Chooser = p => 0;
            }

        }
        /// <summary>잔존 근사 29·30 킵 (2026-12-26) — 일회성 할인 난입 소모, 부여 특성 판정.</summary>
        private static void ResidualApprox2930(StubUi ui)
        {
            Section("잔존 근사 29·30 킵 (2026-12-26)");
            ui.MultiChooser = null; ui.PayOverride = null; ui.Chooser = p => 0;

            // ── 29-1. 난입 결제(ApplyPayment)에서 일회성 할인이 소모된다
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 2929);
                g.Form = Form.Hero; g.Play.Clear(); g.Hand.Clear();
                g.HelicarrierBonus = 1;          // 헬리캐리어 01092
                g.GmwNextCardDiscount = 2;       // 확실한 승부수 16169
                g.Wave4BNextCardDiscount = 1;    // 명상 26036
                g.PendingCostReduction = 1;      // 정부 연락관 27054
                Card ev = g.NewCard("01005");    // 거미줄 날아차기(이벤트)
                g.ApplyPayment(new PaymentResult(), 0, ev);
                Check(g.HelicarrierBonus == 0 && g.GmwNextCardDiscount == 0 &&
                      g.Wave4BNextCardDiscount == 0 && g.PendingCostReduction == 0,
                    "29 난입 결제: 헬리캐리어·확실한 승부수·명상·정부 연락관 할인 소모",
                    g.HelicarrierBonus + "/" + g.GmwNextCardDiscount + "/" +
                    g.Wave4BNextCardDiscount + "/" + g.PendingCostReduction);
                // 다음 카드에 이중 적용 없음
                Check(g.ComputeCost(g.NewCard("01005").Def) == 3,
                    "29 난입 결제 뒤 다음 카드 비용에 할인 잔류 없음",
                    g.ComputeCost(g.NewCard("01005").Def).ToString());
            }
            // ── 29-2. 동료 할인(어서 타·어벤져스 타워·급식소)도 난입 결제에서 소모
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 2930);
                g.Form = Form.Hero; g.Play.Clear(); g.Hand.Clear();
                g.NextAllyDiscount = 2;          // "어서 타" 20027
                g.AvengerAllyDiscount = 1;       // 어벤져스 타워 03024
                g.W97SoupDiscount[g.Active] = 2; // 급식소 53007
                Card ally = g.NewCard("01002");  // 블랙 캣([[어벤져]] 아님)
                ally.GrantedTraits.Add("Avenger");   // 30 — 부여 [[어벤져]]도 타워 할인 대상
                Check(g.ComputeCost(ally.Def, instance: ally) == 0,
                    "30 부여 [[어벤져]] 동료: 어벤져스 타워 할인 비용 반영",
                    g.ComputeCost(ally.Def, instance: ally).ToString());
                g.ApplyPayment(new PaymentResult(), 0, ally);
                Check(g.NextAllyDiscount == 0 && g.AvengerAllyDiscount == 0 &&
                      g.W97SoupDiscount[g.Active] == 0,
                    "29 난입 결제: 어서 타·어벤져스 타워(부여 특성)·급식소 할인 소모",
                    g.NextAllyDiscount + "/" + g.AvengerAllyDiscount + "/" + g.W97SoupDiscount[g.Active]);
            }
            // ── 29-3. 취소 복원 — 스냅샷 복원 시 할인 복귀(플레이 취소 롤백 공용)
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 2931);
                g.Form = Form.Hero; g.Play.Clear(); g.Hand.Clear();
                g.HelicarrierBonus = 1; g.GmwNextCardDiscount = 2; g.NextAllyDiscount = 2;
                var snap = g.CaptureDiscounts();
                g.ConsumeOneShotDiscounts(g.NewCard("01002"));
                Check(g.HelicarrierBonus == 0 && g.GmwNextCardDiscount == 0 && g.NextAllyDiscount == 0,
                    "29 비용 0 카드에서도 일회성 할인 소모");
                g.RestoreDiscounts(snap);
                Check(g.HelicarrierBonus == 1 && g.GmwNextCardDiscount == 2 && g.NextAllyDiscount == 2,
                    "29 취소 복원: 할인 상태 복귀",
                    g.HelicarrierBonus + "/" + g.GmwNextCardDiscount + "/" + g.NextAllyDiscount);
            }
            // ── 30-1. 부여 [[비행]] 이벤트 — 테크노 오가닉 날개 할인·소모
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 3030);
                g.Form = Form.Hero; g.Play.Clear(); g.Hand.Clear();
                Card ev = g.NewCard("01022");    // 지면 강타([[비행]] 아님)
                ev.Zone = Zone.Hand; g.Hand.Add(ev);
                g.W73AerialEventDiscount = 2;
                g.W73AerialEventDiscountStamp = g.W71PhaseStamp;
                g.W73AerialEventDiscountOwner = g.Active;
                Check(g.ComputeCost(ev.Def) == 2,
                    "30 부여 전: [[비행]] 아닌 이벤트는 날개 할인 없음",
                    g.ComputeCost(ev.Def).ToString());
                ev.GrantedTraits.Add("Aerial");
                Check(g.ComputeCost(ev.Def) == 0,
                    "30 부여 [[비행]] 이벤트: 테크노 오가닉 날개 -2 반영",
                    g.ComputeCost(ev.Def).ToString());
                g.ConsumeOneShotDiscounts(ev);
                Check(g.W73AerialEventDiscount == 0,
                    "29·30 부여 [[비행]] 이벤트 플레이 시 날개 할인 소모");
            }
            // ── 30-2. 정의만 아는 판정도 손패 실물의 부여 특성을 본다
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 3031);
                g.Form = Form.Hero; g.Play.Clear(); g.Hand.Clear();
                Card ally = g.NewCard("01002");
                ally.Zone = Zone.Hand; g.Hand.Add(ally);
                Check(!g.HasTraitForDef(ally.Def, "Avenger"),
                    "30 부여 전: 정의 판정 [[어벤져]] 아님");
                ally.GrantedTraits.Add("Avenger");
                Check(g.HasTraitForDef(ally.Def, "Avenger") && g.HasTrait(ally, "Avenger"),
                    "30 부여 뒤: 정의·실물 판정 모두 [[어벤져]]");
            }
        }

    }
}
