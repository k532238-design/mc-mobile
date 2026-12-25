using System;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// 전수조사 구간 15 확정 오류(E1~E9, E4 쇄도 취소는 결정대로 현행 유지) +
    /// 판단 확정 가능(P1~P5·P7·P8·P10) 킵 수정(2026-12-24) 회귀 테스트.
    /// P6·P9·P11 결정과 근사 A1·A2·A4·A5·A7도 같은 파일에서 검증한다.
    /// </summary>
    public static partial class Program
    {
        private static void CoreAuditSection15Keep20261224(StubUi ui)
        {
            Section("전수조사 구간15 확정+판단 확정 가능 킵 (2026-12-24)");
            ui.MultiChooser = null; ui.PayOverride = null;
            ui.Chooser = p => { for (int i = 0; i < p.Options.Count; i++) if (p.Options[i].Enabled) return i; return 0; };

            // E1 — 바둔 공병: 기절로 취소된 활성화에서는 충전하지 않는다
            {
                Game g = GmwGame(ui, "drang", "groot");
                g.Form = Form.Hero;
                Card ship = g.GmwEnvironment("16063");
                Card eng = g.NewCard("16065"); eng.Zone = Zone.Play; eng.EngagedWith = g.Active;
                g.Minions.Add(eng);
                g.AddStatus(eng, Status.Stunned, "기절");
                int before = ship.Counters;
                g.MinionActivation(eng);
                Check(ship.Counters == before, "E1 바둔 공병 — 취소된 활성화에서 충전 없음",
                    before + "→" + ship.Counters);
            }

            // E2 — 네뷸라: 기절로 취소되는 활성화에서는 기법이 처리·버려지지 않는다
            {
                Game g = GmwGame(ui, "nebula", "groot");
                g.Form = Form.Hero;
                Card tech = g.NewCard("16094"); tech.Zone = Zone.Play; tech.Host = g.Villain;
                g.Villain.Attachments.Add(tech);
                g.AddStatus(g.Villain, Status.Stunned, "기절");
                g.VillainActivation();
                Check(g.Villain.Attachments.Contains(tech), "E2 네뷸라 — 취소된 활성화에서 기법 유지");
            }

            // E3 — 살의 부스트 아이콘 3 (데이터)
            {
                Check(CardDatabase.All["16099"].Boost == 3, "E3 살의 — boost 3",
                    CardDatabase.All["16099"].Boost.ToString());
            }

            // E5 — 핸드 캐논: 마지막 충전 제거 시 버려진다
            {
                Game g = GmwGame(ui, "drang", "rocket");
                g.Form = Form.Hero;
                Card cannon = g.NewCard("16046"); cannon.Zone = Zone.Play; cannon.Counters = 1;
                g.Play.Add(cannon);
                ui.Chooser = p => 0;
                g.GmwOfferBasicAttackUpgrade();
                Check(!g.Play.Contains(cannon), "E5 핸드 캐논 — 충전 0이면 버려짐");
            }

            // E6 — 광신: 마지막 분노 카운터 제거 시 버려진다 (카드 효과 공격 경로)
            {
                Game g = GmwGame(ui, "ronan", "groot");
                g.Form = Form.Hero;
                Card fan = g.NewCard("16110"); fan.Zone = Zone.Play; fan.Host = g.Villain; fan.Counters = 1;
                g.Villain.Attachments.Add(fan);
                ui.Chooser = p => p.Cancelable ? -1 : 0;
                g.VillainAttacks("테스트");
                Check(!g.Villain.Attachments.Contains(fan), "E6 광신 — 분노 0이면 버려짐");
            }

            // E7 — 무기 달인 2장: 보복 +2, 본문 무효면 그만큼 빠진다
            {
                Game g = GmwGame(ui, "nebula", "groot");
                int before = g.VillainRetaliate;
                for (int i = 0; i < 2; i++)
                {
                    Card wm = g.NewCard("16097"); wm.Zone = Zone.Play; wm.Host = g.Villain;
                    g.Villain.Attachments.Add(wm);
                }
                Check(g.VillainRetaliate == before + 2, "E7 무기 달인 — 사본마다 보복 1",
                    before + "→" + g.VillainRetaliate);
            }

            // E8 — 부스터 부츠: 공격이 아닌 효과 피해에는 제시되지 않는다
            {
                Game g = GmwGame(ui, "drang", "rocket");
                g.Form = Form.Hero;
                PutPlay(g, "16052");
                bool offered = false;
                ui.Chooser = p => { if (p.Title.Contains("난입") || p.Options.Any(o => o.Label.Contains("부스터"))) offered = true; return p.Cancelable ? -1 : 0; };
                int dmg = g.Identity.Damage;
                g.HitIdentity(2, "테스트 배반");
                Check(!offered && g.Identity.Damage == dmg + 2, "E8 부스터 부츠 — 비공격 피해에 미제시",
                    dmg + "→" + g.Identity.Damage);
            }

            // E9 — 불가능한 기하학: 강제 버리기 취소 불가(취소 응답이어도 버려진다)
            {
                Game g = GmwGame(ui, "collector2", "groot");
                g.Form = Form.Hero;
                g.AddStatus(g.Identity, Status.Confused, "혼란");
                Card ally = g.NewCard("16047"); ally.Zone = Zone.Play; g.Play.Add(ally);
                ui.Chooser = p => -1;
                Card treachery = g.NewCard("16087");
                g.ResolveEncounter(treachery);
                Check(!g.Play.Contains(ally), "E9 불가능한 기하학 — 강제 버리기 취소 불가");
            }

            // P1 — 그루트 동료: 피해 0이어도 방어 뒤 치료 반응이 제시된다
            {
                Game g = GmwGame(ui, "drang", "rocket");
                g.Form = Form.Hero;
                Card groot = g.NewCard("16047"); groot.Zone = Zone.Play; g.Play.Add(groot);
                g.AddStatus(groot, Status.Tough, "강인함");   // 방어해도 피해 0인 상태로 반응 제시 확인
                bool offered = false;
                ui.Chooser = p =>
                {
                    if (p.Title == "그루트") { offered = true; return 1; }
                    // 방어 선언에서 동료 방어 → 그루트 선택
                    int i = p.Options.FindIndex(o => (o.Tag as string) == "ally");
                    if (i >= 0) return i;
                    i = p.Options.FindIndex(o => o.Tag == groot);
                    if (i >= 0) return i;
                    return p.Cancelable ? -1 : 0;
                };
                g.VillainAttacks("테스트", false, 5);
                Check(offered, "P1 그루트 동료 — 피해 0이어도 치료 반응 제시");
            }

            // P2 — 행성 침공: 탐색 상한 없음(46장째 하수인도 찾음)
            {
                Game g = GmwGame(ui, "drang", "groot");
                g.EncounterDeck.Clear(); g.EncounterDiscard.Clear();
                Card minion = g.NewCard("16065"); minion.Zone = Zone.EncounterDeck;
                g.EncounterDeck.Add(minion);
                for (int i = 0; i < 45; i++) { Card c = g.NewCard("16066"); c.Zone = Zone.EncounterDeck; g.EncounterDeck.Insert(0, c); }
                ui.Chooser = p => p.Cancelable ? -1 : 0;
                Card treachery = g.NewCard("16057");
                g.ResolveEncounter(treachery);
                Check(g.Minions.Contains(minion), "P2 행성 침공 — 46장째 하수인 탐색");
            }

            // P4 — 확고 장착 시 기존 기절·혼란 제거
            {
                Game g = GmwGame(ui, "ronan", "groot");
                g.Villain.Attachments.RemoveAll(a => a.Def.Code == "16109");
                g.AddStatus(g.Villain, Status.Stunned, "기절");
                g.AddStatus(g.Villain, Status.Confused, "혼란");
                Card weapon = g.NewCard("16109");
                g.AttachToVillain(weapon);
                Check(!g.Villain.Stunned && !g.Villain.Confused, "P4 확고 획득 — 기절·혼란 제거");
            }

            // P7 — 덱이 비어 있으면 재섞은 뒤 맨 위 카드를 수집품에 (잠시 머물러라 일상)
            {
                Game g = GmwGame(ui, "collector1", "groot");
                g.Form = Form.AlterEgo;
                foreach (Card c in g.Deck.ToList()) { g.Deck.Remove(c); }
                g.Discard.Clear();
                Card only = g.NewCard("16049"); only.Zone = Zone.Discard; g.Discard.Add(only);
                int collBefore = g.Collection.Count;
                ui.Chooser = p => p.Title == "잠시 머물러라" ? 1 : (p.Cancelable ? -1 : 0);
                g.ResolveEncounter(g.NewCard("16078"));
                Check(g.Collection.Count == collBefore + 1 && g.Collection.Contains(only),
                    "P7 빈 덱 — 재섞은 뒤 맨 위 카드를 수집품에", collBefore + "→" + g.Collection.Count);
            }

            // P10 — 결정8-3으로 폐기: 상태 카드는 종류마다 최대 1장, 공격 시 제거
            {
                Game g = GmwGame(ui, "drang", "groot");
                g.AddStatus(g.Identity, Status.Stunned, "기절");
                g.AddStatus(g.Identity, Status.Stunned, "기절");
                Check(g.Identity.Stunned && g.Identity.StunCards == 1, "P10 중복 기절 — 결정8-3 최대 1장",
                    g.Identity.StunCards.ToString());
                g.Form = Form.Hero;
                ui.Chooser = p => p.Cancelable ? -1 : 0;
                // 빌런 공격 활성화가 기절을 전부 제거하는지(공격 취소)
                g.AddStatus(g.Villain, Status.Stunned, "기절");
                g.AddStatus(g.Villain, Status.Stunned, "기절");
                g.VillainActivation();
                Check(!g.Villain.Stunned && g.Villain.StunCards == 0, "P10 기절 카드 제거");
            }

            // P6/P11 — 부스트로 뒤집힌 기법은 공개가 아니고, 쇄도 플래그는 빌런 페이즈 시작에 초기화
            {
                Game g = GmwGame(ui, "nebula", "groot");
                ui.Chooser = p => p.Cancelable ? -1 : 0;
                int facedown = g.Active.FacedownEncounters.Count;
                g.GmwAfterAttachmentEnter(g.NewCard("16094"), revealed: false);
                Check(g.Active.FacedownEncounters.Count == facedown, "P6 부스트 기법 — 쇄도 없음");
                g.GmwAfterAttachmentEnter(g.NewCard("16095"));
                Check(g.Active.FacedownEncounters.Count == facedown + 1, "P6 첫 공개 기법 — 쇄도");
                g.GmwAfterAttachmentEnter(g.NewCard("16096"));
                Check(g.Active.FacedownEncounters.Count == facedown + 1, "P11 같은 빌런 페이즈 — 두 번째 기법 쇄도 없음");
                g.GmwVillainPhaseStart();
                g.GmwAfterAttachmentEnter(g.NewCard("16097"));
                Check(g.Active.FacedownEncounters.Count == facedown + 2, "P11 빌런 페이즈 시작 — 플래그 초기화");
            }

            // P9 — 무자비: 실제 피해가 있을 때만 회피 카운터(기절로 취소되면 없음)
            {
                Game g = GmwGame(ui, "nebula", "groot");
                g.Form = Form.Hero;
                Card ship = g.GmwEnvironment("16093");
                int before = ship.Counters;
                g.AddStatus(g.Villain, Status.Stunned, "기절");
                ui.Chooser = p => p.Cancelable ? -1 : 0;
                g.ResolveEncounter(g.NewCard("16102"));
                Check(ship.Counters == before, "P9 무자비 — 피해 없으면 회피 카운터 없음",
                    before + "→" + ship.Counters);
                g.ResolveEncounter(g.NewCard("16102"));
                Check(ship.Counters == before + 1, "P9 무자비 — 피해 주면 회피 카운터 +1",
                    before + "→" + ship.Counters);
            }

            // A1/A2 — 컬렉터 B면 무한 체력 표시 상태, 바둔 함선 포격 카운터 이름
            {
                Game g = GmwGame(ui, "collector2", "groot");
                g.Threat = 5;
                g.Villain.Damage = g.Villain.MaxHp - 1;
                ui.Chooser = p => p.Cancelable ? -1 : 0;
                g.DealDamage(g.Villain, 5, false, "테스트");
                Check(g.Villain.NoHitPoints && g.Villain.MaxHp == 0, "A1 컬렉터 B면 — ∞(9999 아님)");
                Check(CardDatabase.All["16063"].CounterName == "포격", "A2 바둔 함선 — 포격 카운터 이름");
            }

            // A5 — 따로 빼 둔 밀라노 인스턴스를 그대로 플레이에 놓는다
            {
                Game g = GmwGame(ui, "collector2", "groot");
                Card milano = g.SetAside.FirstOrDefault(c => c.Def.Code == "16142");
                Check(milano != null, "A5 밀라노 — 셋업에서 따로 빼 둠");
                Card placed = g.GmwPlaceMilano("테스트");
                Check(placed == milano && !g.SetAside.Contains(milano), "A5 밀라노 — 따로 빼 둔 카드 사용");
            }

            // A7 — 하수인 격파 시 붙은 플레이어 업그레이드도 수집품으로
            {
                Game g = GmwGame(ui, "collector1", "groot");
                Card minion = g.NewCard("16065"); minion.Zone = Zone.Play; minion.EngagedWith = g.Active;
                g.Minions.Add(minion);
                Card upgrade = g.NewCard("16046"); upgrade.Zone = Zone.Play; upgrade.Host = minion;
                minion.Attachments.Add(upgrade);
                int coll = g.Collection.Count;
                ui.Chooser = p => p.Cancelable ? -1 : 0;
                g.DefeatMinion(minion);
                Check(g.Collection.Contains(upgrade) && g.Collection.Count >= coll + 1,
                    "A7 컬렉터 — 격파 하수인의 장착물도 수집품");
            }


            ui.Chooser = p => 0;
        }
    }
}
