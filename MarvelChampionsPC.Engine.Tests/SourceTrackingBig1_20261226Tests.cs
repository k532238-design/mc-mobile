using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// 큰 작업 1번(2026-12-26) — 출처·행위자 추적 구조 변경.
    /// 진입점(DealDamage/RemoveThreat/PlaceThreat)에서 출처 이름이 실물 하나로
    /// 확정되면 출처 카드를 실어 하위 판정이 추정 없이 확정되고, 동명·조종자
    /// 갈림은 추정하지 않고 폴백 기록(SourceFallbackLog)에 남긴다.
    /// 대상 카드: 넬슨 앤 머독 60015·감각 집중 60012·킹핀 밑에서 자람 60060·
    /// 입담 좋은 용병 44032 반응 소유자 기준.
    /// </summary>
    public static partial class Program
    {
        private static void SourceTrackingBig1_20261226(StubUi ui)
        {
            Section("큰 작업 1번 — 출처·행위자 추적 (2026-12-26)");
            ui.MultiChooser = null; ui.PayOverride = null; ui.Chooser = p => 0;

            // ── 동명 동료가 양쪽에 있으면 행위자를 추정하지 않고 기록한다
            {
                var g = new Game(ui, 37);
                g.NewGame(new GameSetup("rhino", Difficulty.Normal, "bomb_scare", "spider-man")
                    { PlayerCount = 2, HeroKey2 = "captain-marvel" });
                g.Minions.Clear(); g.SideSchemes.Clear();
                foreach (PlayerState p in g.Players) { p.Form = Form.Hero; p.Hand.Clear(); }
                Card ally0 = CaPlay(g, g.Players[0], "01051");   // 티그라
                Card ally1 = CaPlay(g, g.Players[1], "01051");
                g.ActiveIndex = 0; g.RecalcIdentity();
                Check(g.ResolveSourceCardUnique(ally0.Name) == null &&
                      g.SourceFallbackLog.Any(x => x.Contains("동명")),
                    "큰작업1 동명 동료 양쪽 존재 시 출처 카드 확정 안 함 + 폴백 기록",
                    string.Join(";", g.SourceFallbackLog));
                Check(g.DamageSourcePlayer(ally0.Name) == null,
                    "큰작업1 동명 동료 피해 행위자는 추정하지 않음(null)");
                // 인쇄 자원은 동명이라도 답이 같으면 확정된다(티그라 [mental])
                Check(g.SourceHasPrintedResource("mental", ally0.Name) &&
                      !g.SourceHasPrintedResource("energy", ally0.Name),
                    "큰작업1 동명이라도 인쇄 자원 답이 같으면 확정");
                // 한쪽만 남으면 그 조종자로 확정된다
                g.Players[1].Play.Remove(ally1);
                Check(ReferenceEquals(g.DamageSourcePlayer(ally0.Name), g.Players[0]),
                    "큰작업1 동료가 한쪽에만 있으면 그 조종자로 확정");
            }

            // ── 감각 집중 60012: 출처 캐릭터 기준(데어데블 동료 저지는 막힘)
            {
                var g = new Game(ui, 37);
                g.NewGame(new GameSetup("rhino", Difficulty.Normal, "bomb_scare", "daredevil")
                    { PlayerCount = 2, HeroKey2 = "spider-man" });
                g.Minions.Clear(); g.SideSchemes.Clear();
                foreach (PlayerState p in g.Players) { p.Form = Form.Hero; p.Hand.Clear(); }
                Card scheme = g.NewCard("60012");
                scheme.Zone = Zone.Play; scheme.Threat = 4;
                g.SideSchemes.Add(scheme);
                PlayerState dd = g.Players[0], other = g.Players[1];
                Card ddAlly = CaPlay(g, dd, "01051");
                g.ActiveIndex = 0; g.RecalcIdentity();
                Check(g.W111ThreatRemovalBlocked(scheme, ThreatRemovalSource.AllyThwart, ddAlly),
                    "큰작업1 감각 집중 60012 데어데블의 동료 저지도 막힘(출처 캐릭터 기준)");
                Check(!g.W111ThreatRemovalBlocked(scheme, ThreatRemovalSource.HeroThwart, dd.Identity),
                    "큰작업1 감각 집중 데어데블 본인 저지는 허용");
                Check(g.W111ThreatRemovalBlocked(scheme, ThreatRemovalSource.HeroThwart, other.Identity),
                    "큰작업1 감각 집중 다른 히어로 저지는 막힘");
                // 실제 제거 경로: 동료 저지로 위협이 줄지 않는다
                g.RemoveThreat(scheme, 1, ddAlly.Name, ThreatRemovalSource.AllyThwart, ddAlly);
                Check(scheme.Threat == 4,
                    "큰작업1 감각 집중 동료 저지 실제 제거도 차단",
                    "threat=" + scheme.Threat);
                g.RemoveThreat(scheme, 1, "기본 저지", ThreatRemovalSource.HeroThwart, dd.Identity);
                Check(scheme.Threat == 3,
                    "큰작업1 감각 집중 데어데블 본인 제거는 통과",
                    "threat=" + scheme.Threat);
            }

            // ── 킹핀 밑에서 자람 60060: 다른 플레이어 턴 에코 저지 반응
            {
                var g = new Game(ui, 37);
                g.NewGame(new GameSetup("rhino", Difficulty.Normal, "bomb_scare", "echo")
                    { PlayerCount = 2, HeroKey2 = "spider-man" });
                g.Minions.Clear(); g.SideSchemes.Clear();
                foreach (PlayerState p in g.Players) { p.Form = Form.Hero; p.Hand.Clear(); }
                PlayerState echo = g.Players[0];
                Card obligation = CaPlay(g, echo, "60060");
                obligation.Threat = 0;
                g.ActiveIndex = 1; g.RecalcIdentity();   // 활성은 다른 플레이어
                ui.Chooser = p => 0;
                g.W111AfterThreatRemoved(g.MainScheme, 2, ThreatRemovalSource.HeroThwart, echo.Identity);
                Check(obligation.Threat == 2,
                    "큰작업1 킹핀 밑에서 자람 60060 활성 플레이어가 아니어도 에코 본인 저지면 반응",
                    "threat=" + obligation.Threat);
                // 다른 히어로 저지에는 반응하지 않는다
                g.W111AfterThreatRemoved(g.MainScheme, 1, ThreatRemovalSource.HeroThwart, g.Players[1].Identity);
                Check(obligation.Threat == 2,
                    "큰작업1 킹핀 밑에서 자람 다른 히어로 저지에는 반응 없음",
                    "threat=" + obligation.Threat);
            }

            // ── 넬슨 앤 머독 60015: 격파 출처가 변호사인지로 판정
            {
                var g = new Game(ui, 37);
                g.NewGame(new GameSetup("rhino", Difficulty.Normal, "bomb_scare", "daredevil")
                    { PlayerCount = 2, HeroKey2 = "spider-man" });
                g.Minions.Clear(); g.SideSchemes.Clear();
                foreach (PlayerState p in g.Players) { p.Form = Form.Hero; p.Hand.Clear(); }
                PlayerState dd = g.Players[0];
                CaPlay(g, dd, "60015");
                Card scheme = g.NewCard("01109");
                scheme.Zone = Zone.Play; scheme.Threat = 0;
                g.SideSchemes.Add(scheme);
                Card minion = g.NewCard("01072");
                minion.Zone = Zone.Play; minion.EngagedWith = dd;
                g.Minions.Add(minion);
                int prompts = 0;
                ui.Chooser = p => { prompts++; return 0; };
                // 격파 출처가 변호사 아닌 동료면 격파자가 데어데블이어도 제시 없음
                Card ally = CaPlay(g, dd, "01051");
                g.LastSchemeDefeatSourceCharacter = ally;
                g.LastSchemeDefeatSourceCard = ally;
                g.W111OnSideSchemeDefeated(scheme, dd);
                Check(prompts == 0 && (minion.Status & Status.Confused) == 0,
                    "큰작업1 넬슨 앤 머독 60015 격파 출처가 변호사 아니면 제시 없음",
                    "prompts=" + prompts);
                // 격파 출처가 맷 머독(일상·변호사)이면 제시하고 혼란
                dd.Form = Form.AlterEgo;
                g.RecalcIdentity();
                g.LastSchemeDefeatSourceCharacter = dd.Identity;
                g.LastSchemeDefeatSourceCard = dd.Identity;
                g.W111OnSideSchemeDefeated(scheme, dd);
                Check(((minion.Status | g.Villain.Status) & Status.Confused) != 0,
                    "큰작업1 넬슨 앤 머독 격파 출처가 변호사면 혼란 제시·적용",
                    "prompts=" + prompts + " status=" + minion.Status);
            }

            // ── 입담 좋은 용병 44032: 반응 소유자 명시 기준
            {
                var g = new Game(ui, 37);
                g.NewGame(new GameSetup("rhino", Difficulty.Normal, "bomb_scare", "deadpool")
                    { PlayerCount = 2, HeroKey2 = "spider-man" });
                g.Minions.Clear(); g.SideSchemes.Clear();
                foreach (PlayerState p in g.Players) { p.Form = Form.Hero; p.Hand.Clear(); }
                PlayerState wade = g.Players[0], other = g.Players[1];
                CaPlay(g, wade, "44032");
                g.ActiveIndex = 0; g.RecalcIdentity();
                var offerOther = new ReactionOffer { Name = "반응", Code = "01088", Owner = other };
                var offerWade = new ReactionOffer { Name = "반응", Code = "01088", Owner = wade };
                Check(g.W74MercBlocksOffer(offerOther) && !g.W74MercBlocksOffer(offerWade),
                    "큰작업1 입담 좋은 용병 44032 반응 소유자 명시 기준 차단/허용");
            }

            // ── 조직 지원 50014 결제 선택 규칙 유지(본체 먼저·최대 3장)
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "nick-fury", 42);
                g.Form = Form.Hero; g.RecalcIdentity();
                Card body = g.NewCard("50014");
                var bodyOpt = new ResourceOption
                { Id = "body", Label = "조직 지원", Type = "mental", Value = 1, Card = body, Source = "hand" };
                var cands = new List<ResourceOption>();
                for (int i = 0; i < 4; i++)
                {
                    Card c = g.NewCard("50055");
                    cands.Add(new ResourceOption
                    { Id = "org" + i, Label = "후보", Type = "mental", Value = 1, Card = c, Source = "w91org" });
                }
                Check(!Game.W91OrgOptionSelectable(new List<ResourceOption>(), cands[0]),
                    "큰작업1 조직 지원 본체 전에는 후보 선택 불가 유지");
                Check(Game.W91OrgOptionSelectable(new List<ResourceOption> { bodyOpt }, cands[0]),
                    "큰작업1 조직 지원 본체 고른 뒤 후보 선택 가능 유지");
                var three = new List<ResourceOption> { bodyOpt, cands[0], cands[1], cands[2] };
                Check(!Game.W91OrgOptionSelectable(three, cands[3]),
                    "큰작업1 조직 지원 후보 3장 다 고르면 새 후보 불가 유지");
            }
        }
    }
}
