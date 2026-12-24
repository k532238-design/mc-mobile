using System;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    public static partial class Program
    {
        // 구간11 재검수 구멍 수정 묶음 B(캉 코어) — 2026-12-24
        private static void CoreAuditSection11Verify20261224B(StubUi ui)
        {
            Section("전수조사 구간11 재검수 B 캉 코어 (2026-12-24)");
            ui.MultiChooser = null; ui.PayOverride = null;
            ui.Chooser = p => p.Cancelable ? -1 : 0;

            Game DuoKangSplit()
            {
                Game g = NewDuo(ui, "kang", Difficulty.Normal, "temporal", "ant-man", "ws");
                ui.Chooser = p => p.Cancelable ? -1 : 0;
                g.Villain.Damage = g.Villain.MaxHp;
                g.VillainDefeated();
                g.KangProcessPendingPhaseEnd();
                return g;
            }
            void DefeatZoneVillain(Game g, int player)
            {
                using (g.As(g.Players[player]))
                {
                    g.Villain.Damage = g.Villain.MaxHp;
                    g.VillainDefeated();
                }
            }

            // 1a 같은 단계 두 시간대 캉(II) 모두 격파 — 둘 다 큐에 남아 단계 끝에 둘 다 정리
            {
                Game g = DuoKangSplit();
                Check(g.KangTimeSplit && g.KangZones[0] != null && g.KangZones[1] != null,
                    "캉 분리: 두 시간대 생성");
                DefeatZoneVillain(g, 0);
                DefeatZoneVillain(g, 1);
                Check(g.KangDefeatPending && g.KangTimeSplit
                      && !g.KangZones[0].Cleared && !g.KangZones[1].Cleared,
                    "캉 II 양쪽 격파: 단계 끝 전에는 합류/4A 없음");
                g.KangProcessPendingPhaseEnd();
                Check(!g.KangTimeSplit && g.VillainStage == 2 && g.MainScheme.Def.Code == "11013",
                    "캉 II 양쪽 격파: 단계 끝에 둘 다 정리돼 4A 진행",
                    g.VillainStage + "/" + (g.MainScheme != null ? g.MainScheme.Def.Code : "?"));
            }

            // 1b 3B 음모 완료도 단계 끝 합류 + 지배 카드는 4A에서 공개
            {
                Game g = DuoKangSplit();
                using (g.As(g.Players[0]))
                {
                    g.KangZones[0].Threat = g.MainSchemeMax - 1;
                    g.KangZones[0].Scheme.Threat = g.KangZones[0].Threat;
                    g.PlaceThreat(g.MainScheme, 1, "테스트");
                }
                Check(g.KangDefeatPending && !g.KangZones[0].Cleared && g.KangDominionUnder4A == 1,
                    "3B 완료: 단계 끝 전 합류 없음, 지배 1장 대기");
                g.KangProcessPendingPhaseEnd();
                Check(g.KangZones[0].Cleared && g.KangTimeSplit
                      && g.KangZoneOf(0) == g.KangZoneOf(1)
                      && !g.SideSchemes.Any(s => s.Def.Code == "11023"),
                    "3B 완료: 단계 끝에 남은 시간대로 합류");
                DefeatZoneVillain(g, 1);
                g.KangProcessPendingPhaseEnd();
                Check(!g.KangTimeSplit && g.VillainStage == 2
                      && g.SideSchemes.Count(s => s.Def.Code == "11023") == 1,
                    "3B 완료 후 4A: 캉의 지배 1장 공개");
            }

            // 1c 가드 — 솔로 캉 II 격파와 3B 완료가 같은 단계에 겹쳐도 4A는 한 번만
            foreach (bool villainFirst in new[] { true, false })
            {
                Game g = NewSetup(ui, "kang", Difficulty.Normal, "temporal", "spider-man");
                ui.Chooser = p => p.Cancelable ? -1 : 0;
                g.Villain.Damage = g.Villain.MaxHp; g.VillainDefeated(); g.KangProcessPendingPhaseEnd();
                void CompleteScheme()
                {
                    g.Threat = g.MainSchemeMax - 1;
                    g.PlaceThreat(g.MainScheme, 1, "테스트");
                }
                void DefeatVillain()
                {
                    g.Villain.Damage = g.Villain.MaxHp; g.VillainDefeated();
                }
                if (villainFirst) { DefeatVillain(); CompleteScheme(); }
                else { CompleteScheme(); DefeatVillain(); }
                g.KangProcessPendingPhaseEnd();
                Check(g.VillainStage == 2 && !g.GameEnded
                      && g.SideSchemes.Count(s => s.Def.Code == "11023") == 1,
                    "가드: 캉 II 격파+3B 완료 겹침(" + (villainFirst ? "격파 먼저" : "음모 먼저")
                    + ")에도 4A 한 번, 지배 1장, 승리 오판 없음",
                    g.VillainStage + "/" + g.GameEnded);
            }

            // 1d 가드 — 한 시간대에서 격파와 3B 완료가 겹쳐도 그 시간대만 한 번 정리
            {
                Game g = DuoKangSplit();
                DefeatZoneVillain(g, 0);
                using (g.As(g.Players[0]))
                {
                    g.KangZones[0].Threat = g.MainSchemeMax - 1;
                    g.KangZones[0].Scheme.Threat = g.KangZones[0].Threat;
                    g.PlaceThreat(g.MainScheme, 1, "테스트");
                }
                g.KangProcessPendingPhaseEnd();
                Check(g.KangZones[0].Cleared && !g.KangZones[1].Cleared && g.KangTimeSplit
                      && g.KangZoneOf(0) == 1,
                    "가드: 겹친 시간대만 정리되고 다른 시간대는 그대로");
            }

            // 1e+5 전원 패배한 시간대도 단계 끝 정리, 3B 부착물 버리기(음모 완료 경로와 동일)
            {
                Game g = DuoKangSplit();
                Card schemeAtt = g.NewCard("11014"); schemeAtt.Zone = Zone.Play;
                schemeAtt.Host = g.KangZones[0].Scheme;
                g.KangZones[0].Scheme.Attachments.Add(schemeAtt);
                Card villainAtt = g.NewCard("11014"); villainAtt.Zone = Zone.Play;
                villainAtt.Host = g.KangZones[0].Villain;
                g.KangZones[0].Villain.Attachments.Add(villainAtt);
                Card boost = g.NewCard("11017"); boost.Zone = Zone.EncounterDeck;
                g.KangZones[0].Villain.FacedownBoosts.Add(boost);
                g.DefeatPlayer(g.Players[0], "테스트");
                Check(g.KangDefeatPending && !g.KangZones[0].Cleared && g.KangDominionUnder4A == 1,
                    "전원 패배: 3B 완료로 단계 끝까지 대기");
                g.KangProcessPendingPhaseEnd();
                Check(g.KangZones[0].Cleared && g.KangTimeSplit && !g.KangZones[1].Cleared
                      && g.EncounterDiscard.Contains(schemeAtt)
                      && g.EncounterDiscard.Contains(villainAtt)
                      && g.EncounterDiscard.Contains(boost)
                      && g.KangZones[0].Scheme.Zone == Zone.Removed
                      && g.KangZones[0].Villain.Zone == Zone.Removed,
                    "전원 패배: 단계 끝에 정리, 3B·캉 부착물과 뒷면 부스트 버림");
            }

            // 2+8 캉 I 격파 후 단계 끝 전에 쓰러진 플레이어 시간대는 만들지 않음
            {
                Game g = NewDuo(ui, "kang", Difficulty.Normal, "temporal", "ant-man", "ws");
                ui.Chooser = p => p.Cancelable ? -1 : 0;
                Card oldKang = g.Villain;
                Card att = g.NewCard("11014"); att.Zone = Zone.Play; att.Host = oldKang;
                oldKang.Attachments.Add(att);
                Card boost = g.NewCard("11017"); boost.Zone = Zone.EncounterDeck;
                oldKang.FacedownBoosts.Add(boost);
                g.Villain.Damage = g.Villain.MaxHp; g.VillainDefeated();
                Check(g.KangDefeatPending, "캉 I 격파: 단계 끝 대기");
                g.DefeatPlayer(g.Players[1], "테스트");
                g.KangProcessPendingPhaseEnd();
                int removedStage3 = g.RemovedFromGame.Count(c =>
                    new[] { "11009", "11010", "11011", "11012" }.Any(code =>
                        c.Def.Code == code || c.Def.Code == code + "a"));
                Check(g.KangTimeSplit && g.KangZones[0] != null && g.KangZones[1] == null,
                    "쓰러진 플레이어의 시간대는 만들지 않음(살아있는 영역만)");
                Check(removedStage3 == 6,
                    "사용하지 않은 3단계 음모 3쌍(6장) 제거 영역", removedStage3.ToString());
                // 6 2인 분리 시 옛 캉(I) 장착물·뒷면 부스트 버리고 제거 영역행
                Check(oldKang.Zone == Zone.Removed && g.RemovedFromGame.Contains(oldKang)
                      && g.EncounterDiscard.Contains(att) && g.EncounterDiscard.Contains(boost)
                      && oldKang.Attachments.Count == 0 && oldKang.FacedownBoosts.Count == 0,
                    "분리: 옛 캉(I) 장착물·뒷면 부스트 버리고 제거 영역");
            }

            // 3 의무 제거 과잉 방지 — 영웅 의무만, 캉 세트 의무는 남음 (솔로·듀오)
            {
                Game g = NewSetup(ui, "kang", Difficulty.Normal, "temporal", "spider-man");
                var all = g.EncounterDeck.Concat(g.Active.FacedownEncounters).ToList();
                Check(!all.Any(c => c.Def.Code == g.Players[0].HeroDeck.Obligation)
                      && new[] { "11018", "11019", "11020", "11021" }.All(code =>
                          all.Count(c => c.Def.Code == code) == 2),
                    "셋업 솔로: 영웅 의무만 제거, 캉 의무 11018~11021 각 2장 남음");
                Game d = NewDuo(ui, "kang", Difficulty.Normal, "temporal", "ant-man", "ws");
                var dall = d.EncounterDeck
                    .Concat(d.Players.SelectMany(p => p.FacedownEncounters)).ToList();
                Check(d.Players.All(p => !dall.Any(c => c.Def.Code == p.HeroDeck.Obligation))
                      && new[] { "11018", "11019", "11020", "11021" }.All(code =>
                          dall.Count(c => c.Def.Code == code) == 2),
                    "셋업 듀오: 두 영웅 의무만 제거, 캉 의무 각 2장 남음");
            }

            // 4+6+8 솔로: 2B 가속 이동·긴장 완화·임계치·케이블, 뒷면 부스트, 미사용 3단계
            {
                Game g = NewSetup(ui, "kang", Difficulty.Normal, "temporal", "spider-man");
                ui.Chooser = p => p.Cancelable ? -1 : 0;
                Card oldKang = g.Villain;
                Card boost = g.NewCard("11017"); boost.Zone = Zone.EncounterDeck;
                oldKang.FacedownBoosts.Add(boost);
                g.Villain.Damage = g.Villain.MaxHp; g.VillainDefeated(); g.KangProcessPendingPhaseEnd();
                Check(g.EncounterDiscard.Contains(boost) && g.Villain.FacedownBoosts.Count == 0
                      && oldKang.Zone == Zone.Removed,
                    "솔로 단계 전환: 옛 캉 뒷면 부스트 버리고 승계 없음");
                int removedStage3 = g.RemovedFromGame.Count(c =>
                    new[] { "11009", "11010", "11011", "11012" }.Any(code =>
                        c.Def.Code == code || c.Def.Code == code + "a"));
                Check(removedStage3 == 6, "솔로 미사용 3단계 음모 3쌍(6장) 제거 영역",
                    removedStage3.ToString());
                Check(g.Kang2BInPlay, "2B 플레이 중");
                Card notYet = g.NewCard("44011"); notYet.Zone = Zone.Play; notYet.Host = g.MainScheme;
                g.MainScheme.Attachments.Add(notYet);
                int maxBefore = g.MainSchemeMax;
                int kangAccel = g.Kang2BAccel;
                g.PlaceAccelerationTokenOnMain("테스트");
                Check(g.Kang2BAccel == kangAccel + 1 && g.MainAccel == 0
                      && g.MainSchemeMax == maxBefore && g.W74AccelTokens == 0,
                    "2B 이후 가속 토큰은 2B로 이동(메인·임계치·케이블 개수에 안 들어감)",
                    g.Kang2BAccel + "/" + g.MainAccel + "/" + g.MainSchemeMax + "/" + maxBefore);
                Card relief = g.NewCard("60024"); relief.Zone = Zone.Play;
                g.W111PlayerSideSchemeReward(relief, g.Active);
                Check(g.Kang2BAccel == kangAccel && g.MainAccel == 0,
                    "긴장 완화: 2B 가속 토큰을 제거할 수 있음");
            }

            // 4b 27064 반응 유지(캉과 무관)
            {
                Game g = NewSetup(ui, "sandman", Difficulty.Normal, "down_to_earth", "ghost-spider", 26);
                ui.Chooser = p => 0;
                int accel = g.MainAccel;
                int dmg = g.Identity.Damage;
                g.PlaceAccelerationTokenOnMain("테스트");
                Check(g.MainAccel == accel + 1 && g.Identity.Damage >= dmg + 3,
                    "27064: 메인 음모 가속 토큰 강제 반응 유지",
                    g.MainAccel + "/" + g.Identity.Damage);
            }

            // 7 라마-투트: 아이덴티티 장착 의무도 카운트
            {
                Game g = NewSetup(ui, "kang", Difficulty.Normal, "temporal", "spider-man");
                ui.Chooser = p => p.Cancelable ? -1 : 0;
                g.Villain.Damage = g.Villain.MaxHp; g.VillainDefeated(); g.KangProcessPendingPhaseEnd();
                Card rama = g.NewCard("11004"); rama.Zone = Zone.Play; rama.MaxHp = rama.Def.Hp;
                g.Villain = rama;
                Card inPlay = g.NewCard("11018"); inPlay.Zone = Zone.Play; g.Play.Add(inPlay);
                Card attached = g.NewCard("11019"); attached.Zone = Zone.Play; attached.Host = g.Identity;
                g.Identity.Attachments.Add(attached);
                Check(g.VillainAtk == rama.Def.Atk + 2,
                    "라마-투트: 플레이 영역 의무+아이덴티티 장착 의무만큼 공격 +2",
                    g.VillainAtk + "/" + rama.Def.Atk);
            }

            // 8 듀오 미사용 3단계 음모 2쌍
            {
                Game g = DuoKangSplit();
                int removedStage3 = g.RemovedFromGame.Count(c =>
                    new[] { "11009", "11010", "11011", "11012" }.Any(code =>
                        c.Def.Code == code || c.Def.Code == code + "a"));
                Check(removedStage3 == 4, "듀오 미사용 3단계 음모 2쌍(4장) 제거 영역",
                    removedStage3.ToString());
            }

            // 9 3B가 부가 음모로 세어지지 않음 — 제시카 존스·거짓 소문·공용 목록
            {
                Game g = DuoKangSplit();
                Card ownSide = g.NewCard("01109"); ownSide.Zone = Zone.Play; ownSide.Threat = 2;
                ownSide.Owner = g.Players[0]; ownSide.KangZoneTag = 0; g.SideSchemes.Add(ownSide);
                Card otherSide = g.NewCard("01109"); otherSide.Zone = Zone.Play; otherSide.Threat = 2;
                otherSide.Owner = g.Players[1]; otherSide.KangZoneTag = 1; g.SideSchemes.Add(otherSide);
                Card jessica = g.NewCard("01059"); jessica.Zone = Zone.Play;
                g.Players[0].Play.Add(jessica);
                using (g.As(g.Players[0]))
                {
                    Check(g.VisibleSideSchemes().Count == 1
                          && MarvelChampionsPC.Engine.Cards.CardSystem.Runtime(g).SideSchemes.Count == 1,
                        "부가 음모 목록: 3B·타시간대 부가 음모 제외");
                    Check(g.AllyThw(jessica) == jessica.Def.Thw + 1,
                        "제시카 존스: 자기 시간대 부가 음모 1장만 저지 +1",
                        g.AllyThw(jessica) + "/" + jessica.Def.Thw);
                    int own3B = g.KangZones[0].Scheme.Threat;
                    int other3B = g.KangZones[1].Scheme.Threat;
                    new MarvelChampionsPC.Engine.Cards.Handlers.Wave2Treachery_04137()
                        .ResolveWhenRevealed(
                            MarvelChampionsPC.Engine.Cards.CardSystem.Runtime(g), g.NewCard("04137"));
                    Check(g.KangZones[0].Scheme.Threat == own3B + 2
                          && g.KangZones[1].Scheme.Threat == other3B
                          && ownSide.Threat == 4 && otherSide.Threat == 2,
                        "거짓 소문(each scheme): 자기 3B 1회+자기 부가 음모만 위협 +2",
                        g.KangZones[0].Scheme.Threat + "/" + g.KangZones[1].Scheme.Threat
                        + "/" + ownSide.Threat + "/" + otherSide.Threat);
                }
            }
        }
    }
}
