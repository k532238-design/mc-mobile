using System;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>전수조사 구간 15 재검수(2026-12-24) — 남은 구멍 수정 회귀 테스트.</summary>
    public static partial class Program
    {
        private static void CoreAuditSection15Verify20261224(StubUi ui)
        {
            Section("전수조사 구간15 재검수 (2026-12-24)");
            ui.MultiChooser = null; ui.PayOverride = null;

            // E1 — 바둔 공병 본문 무효면 활성화 뒤 충전 없음
            {
                Game g = GmwGame(ui, "drang", "groot");
                g.Form = Form.Hero;
                Card ship = g.GmwEnvironment("16063");
                Card eng = g.NewCard("16065"); eng.Zone = Zone.Play; eng.EngagedWith = g.Active;
                g.Minions.Add(eng);
                g.VivianBlankedCards.Add(eng);
                int before = ship.Counters;
                ui.Chooser = p => p.Cancelable ? -1 : 0;
                g.MinionActivation(eng);
                Check(ship.Counters == before, "E1 재검수 바둔 공병 — 본문 무효면 충전 없음",
                    before + "→" + ship.Counters);
            }

            // E2 — 기법 본문 무효면 '특수' 없음(버림은 그대로)
            {
                Game g = GmwGame(ui, "nebula", "groot");
                g.Villain.Attachments.Clear(); // 셋업 기법 제거
                Card tech = g.NewCard("16094"); tech.Zone = Zone.Play; tech.Host = g.Villain;
                g.Villain.Attachments.Add(tech);
                g.VivianBlankedCards.Add(tech);
                int threat = g.Threat;
                ui.Chooser = p => p.Cancelable ? -1 : 0;
                g.GmwResolveNebulaTechniques(g.Active);
                Check(g.Threat == threat && !g.Villain.Attachments.Contains(tech),
                    "E2 재검수 기법 — 본문 무효면 특수 없음·버림은 됨", threat + "→" + g.Threat);
            }

            // E5 — 핸드 캐논 사본 2장 각각 제시
            {
                Game g = GmwGame(ui, "drang", "rocket");
                g.Form = Form.Hero;
                for (int i = 0; i < 2; i++)
                {
                    Card cannon = g.NewCard("16046"); cannon.Zone = Zone.Play; cannon.Counters = 3;
                    g.Play.Add(cannon);
                }
                g.AttackBoost = 0;
                ui.Chooser = p => 0;
                g.GmwOfferBasicAttackUpgrade();
                Check(g.AttackBoost == 4, "E5 재검수 핸드 캐논 — 사본마다 제시(+4)",
                    g.AttackBoost.ToString());
            }

            // E6 — 광신 본문 무효면 분노 카운터가 줄지 않는다
            {
                Game g = GmwGame(ui, "ronan", "groot");
                g.Form = Form.Hero;
                Card fan = g.NewCard("16110"); fan.Zone = Zone.Play; fan.Host = g.Villain; fan.Counters = 2;
                g.Villain.Attachments.Add(fan);
                g.VivianBlankedCards.Add(fan);
                ui.Chooser = p => p.Cancelable ? -1 : 0;
                g.VillainAttacks("테스트");
                Check(fan.Counters == 2 && g.Villain.Attachments.Contains(fan),
                    "E6 재검수 광신 — 본문 무효면 카운터 유지", fan.Counters.ToString());
            }

            // E8 — 부스터 부츠는 동료 대상 공격 피해에 제시되지 않는다
            {
                Game g = GmwGame(ui, "drang", "rocket");
                g.Form = Form.Hero;
                PutPlay(g, "16052");
                bool offered = false;
                ui.Chooser = p => { if (p.Options.Any(o => o.Label.Contains("부스터"))) offered = true; return p.Cancelable ? -1 : 0; };
                int left = g.OfferAttackInterrupts(3, g.Villain, heroTarget: false);
                Check(!offered && left == 3, "E8 재검수 부스터 부츠 — 동료 대상이면 미제시", left.ToString());
            }

            // E9 — 불가능한 기하학: 동료에게 장착된 업그레이드도 버리기 후보
            {
                Game g = GmwGame(ui, "collector2", "groot");
                g.Form = Form.Hero;
                g.AddStatus(g.Identity, Status.Confused, "혼란");
                Card ally = g.NewCard("16047"); ally.Zone = Zone.Play; g.Play.Add(ally);
                Card up = g.NewCard("16046"); up.Zone = Zone.Play; up.Host = ally; up.Owner = g.Active;
                ally.Attachments.Add(up);
                ui.Chooser = p => p.Options.FindIndex(o => o.Tag == up);
                g.ResolveEncounter(g.NewCard("16087"));
                Check(!ally.Attachments.Contains(up), "E9 재검수 불가능한 기하학 — 장착 업그레이드 후보 포함");
            }

            // P2 — 행성 침공: 덱이 비면 멈추고 재섞은 덱에서 이어 찾지 않는다
            {
                Game g = GmwGame(ui, "drang", "groot");
                g.EncounterDeck.Clear(); g.EncounterDiscard.Clear();
                Card minion = g.NewCard("16065"); minion.Zone = Zone.EncounterDiscard;
                g.EncounterDiscard.Add(minion);
                for (int i = 0; i < 2; i++) { Card c = g.NewCard("16066"); c.Zone = Zone.EncounterDeck; g.EncounterDeck.Add(c); }
                ui.Chooser = p => p.Cancelable ? -1 : 0;
                g.ResolveEncounter(g.NewCard("16057"));
                Check(!g.Minions.Contains(minion), "P2 재검수 행성 침공 — 덱 소진 시 탐색 중단");
            }

            ui.Chooser = p => 0;
        }
    }
}
