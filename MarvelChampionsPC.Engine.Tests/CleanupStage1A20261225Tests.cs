using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    public static partial class Program
    {
        private static Card CaPlay(Game g, PlayerState owner, string code)
        {
            Card c = g.NewCard(code);
            c.Zone = Zone.Play;
            c.Owner = owner;
            if (c.Def.Kind == CardType.Ally) c.MaxHp = Math.Max(1, c.Def.Hp);
            owner.Play.Add(c);
            return c;
        }

        private static Card CaHand(Game g, PlayerState owner, string code)
        {
            Card c = g.NewCard(code);
            c.Zone = Zone.Hand;
            c.Owner = owner;
            owner.Hand.Add(c);
            return c;
        }

        private static Game CaDuo(StubUi ui)
        {
            var g = new Game(ui, 42);
            g.NewGame(new GameSetup("rhino", Difficulty.Normal, "bomb_scare", "spider-man")
                { PlayerCount = 2, HeroKey2 = "captain-marvel" });
            foreach (PlayerState p in g.Players)
            {
                p.Form = Form.Hero;
                p.Identity.Exhausted = false;
                p.Hand.Clear();
            }
            g.ActiveIndex = 0;
            g.RecalcIdentity();
            return g;
        }

        private static void CleanupStage1A20261225(StubUi ui)
        {
            Section("정리 1단계 묶음 A — 재판 본문 무효·준비 공용·Uses 버림 (2026-12-25)");
            ui.MultiChooser = null; ui.PayOverride = null; ui.Chooser = p => 0;

            // C7 히어로의 직감 — 다섯 재판 모두 본문 무효면 저지 +1 소멸, 21051은 일상 형태에서도 +1
            foreach (string code in new[] { "01065", "04046", "15017", "21051", "22019" })
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 42);
                g.Form = Form.Hero; g.RecalcIdentity();
                int baseThw = g.HeroThw;
                Card c = CaPlay(g, g.Active, code);
                Check(g.HeroThw == baseThw + 1, "C7 " + code + " 저지 +1", g.HeroThw + "/" + baseThw);
                g.VivianBlankedCards.Add(c);
                Check(g.HeroThw == baseThw, "C7 " + code + " 본문 무효면 저지 보정 소멸", g.HeroThw + "/" + baseThw);
            }
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 42);
                g.Form = Form.AlterEgo; g.RecalcIdentity();
                int baseThw = g.HeroThw;
                CaPlay(g, g.Active, "21051");
                Check(g.HeroThw == baseThw + 1, "C7 21051 일상 형태에서도 저지 +1", g.HeroThw + "/" + baseThw);
            }

            // C8 불굴의 정신 — 네 재판 모두 방어 해결 뒤 공용 창, 본문 무효 사본 미제시
            foreach (string code in new[] { "01082", "16018", "19019", "26017" })
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 42);
                g.Form = Form.Hero; g.RecalcIdentity();
                g.Hand.Clear(); g.Minions.Clear();
                Card good = CaPlay(g, g.Active, code);
                Card blanked = CaPlay(g, g.Active, code);
                g.VivianBlankedCards.Add(blanked);
                int prompts0 = ui.Prompts.Count;
                ui.Chooser = p =>
                {
                    if (p.Title == "방어 선택") return p.IndexOfTag("hero");
                    int i = p.Options.FindIndex(o => o.Label.Contains("불굴의 정신"));
                    return i >= 0 ? i : -1;
                };
                g.AttackPlayer(4, false, false, "라이노");
                Check(!g.Play.Contains(good) && g.Play.Contains(blanked) && !g.Identity.Exhausted,
                    "C8 " + code + " 방어 뒤 사용·버림, 본문 무효 사본은 남음",
                    "goodInPlay=" + g.Play.Contains(good) + " blankedInPlay=" + g.Play.Contains(blanked) +
                    " exhausted=" + g.Identity.Exhausted);
                Check(ui.Prompts.Skip(prompts0).Count(p => p.Options.Any(o => o.Label.Contains("불굴의 정신"))) == 1,
                    "C8 " + code + " 제시 1회(무효 사본 제외)");
            }
            ui.Chooser = p => 0;

            // C9 에너지 배리어 — 아이덴티티 피해에만, 사본마다 격발 1회, 본문 무효 제외
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 42);
                g.Form = Form.Hero; g.RecalcIdentity();
                g.Hand.Clear(); g.Minions.Clear();
                Card a = CaPlay(g, g.Active, "05017"); a.Counters = 3;
                Card b = CaPlay(g, g.Active, "31018"); b.Counters = 3;
                Card blanked = CaPlay(g, g.Active, "05017"); blanked.Counters = 3;
                g.VivianBlankedCards.Add(blanked);
                g.Identity.Damage = 0;
                ui.Chooser = p =>
                {
                    if (p.Title == "방어 선택") return p.IndexOfTag("none");
                    int i = p.Options.FindIndex(o => o.Label.Contains("에너지 배리어"));
                    return i >= 0 ? i : -1;
                };
                g.AttackPlayer(6, false, false, "라이노");
                Check(a.Counters == 2 && b.Counters == 2 && blanked.Counters == 3 && g.Identity.Damage == 4,
                    "C9 두 재판 사본 각각 1회씩 방지, 본문 무효 사본 미사용",
                    "a=" + a.Counters + " b=" + b.Counters + " blanked=" + blanked.Counters + " dmg=" + g.Identity.Damage);
            }
            {
                // 동료가 대상인 공격에는 제시하지 않는다
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 42);
                g.Form = Form.Hero; g.RecalcIdentity();
                g.Hand.Clear(); g.Minions.Clear();
                Card barrier = CaPlay(g, g.Active, "31018"); barrier.Counters = 3;
                Card ally = CaPlay(g, g.Active, "01020"); ally.MaxHp = 10;
                int prompts0 = ui.Prompts.Count;
                ui.Chooser = p =>
                {
                    if (p.Title == "방어 선택") return p.IndexOfTag("none");
                    int j = p.Options.FindIndex(o => o.Label.Contains("에너지 배리어"));
                    return j >= 0 ? j : -1;
                };
                g.AttackPlayer(3, false, false, "라이노", true, g.Villain, ally);
                Check(barrier.Counters == 3 && ally.Damage == 3 &&
                      !ui.Prompts.Skip(prompts0).Any(p => p.Options.Any(o => o.Label.Contains("에너지 배리어"))),
                    "C9 동료 대상 공격에는 에너지 배리어 미제시",
                    "counters=" + barrier.Counters + " allyDmg=" + ally.Damage);
            }
            ui.Chooser = p => 0;

            // C10 인챈트리스 — 본문 무효면 유혹을 찾지 않는다(21177·25029)
            foreach (string code in new[] { "21177", "25029" })
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 42);
                g.Form = Form.Hero; g.RecalcIdentity();
                g.Hand.Clear();
                Card ally = CaPlay(g, g.Active, "01020");
                int deck0 = g.Deck.Count;
                Card ench = g.NewCard(code);
                ench.Zone = Zone.Play;
                ench.MaxHp = Math.Max(1, ench.Def.Hp);
                ench.EngagedWith = g.Active;
                g.VivianBlankedCards.Add(ench);
                g.PutMinion(ench);   // 공개 경로
                Check(g.Deck.Count == deck0 && g.Play.Contains(ally),
                    "C10 " + code + " 본문 무효면 유혹 탐색 없음",
                    "deck " + deck0 + "->" + g.Deck.Count);
            }

            // C11 웹슈터 — 본문 무효·뒷면이면 자원 능력 없음(양 재판)
            foreach (string code in new[] { "01008", "27039" })
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 42);
                g.Form = Form.Hero; g.RecalcIdentity();
                g.Hand.Clear();
                Card ws = CaPlay(g, g.Active, code); ws.Counters = 3;
                Check(g.BuildPaymentOptions(null).Any(o => ReferenceEquals(o.Card, ws)),
                    "C11 " + code + " 자원 선택지 제시");
                g.VivianBlankedCards.Add(ws);
                Check(!g.BuildPaymentOptions(null).Any(o => ReferenceEquals(o.Card, ws)),
                    "C11 " + code + " 본문 무효면 자원 능력 없음");
                g.VivianBlankedCards.Remove(ws);
                ws.FaceDown = true;
                Check(!g.BuildPaymentOptions(null).Any(o => ReferenceEquals(o.Card, ws)),
                    "C11 " + code + " 뒷면이면 자원 능력 없음");
            }

            // C15 어벤져스 타워 — 사본마다 한도 +1(조합 무관), 본문 무효 제외
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 42);
                CaPlay(g, g.Active, "01020");   // 헬캣 [[어벤져]]
                int baseLimit = g.AllyLimit;
                Card t1 = CaPlay(g, g.Active, "03024");
                CaPlay(g, g.Active, "21020");
                Check(g.AllyLimit == baseLimit + 2, "C15 타워 2장(다른 재판) 한도 +2",
                    g.AllyLimit + "/" + baseLimit);
                g.VivianBlankedCards.Add(t1);
                Check(g.AllyLimit == baseLimit + 1, "C15 본문 무효 타워는 한도 보정 없음",
                    g.AllyLimit + "/" + baseLimit);
                CaPlay(g, g.Active, "01002");   // 블랙 캣 — 어벤져 아님
                Check(g.AllyLimit == baseLimit, "C15 어벤져 아닌 동료가 있으면 보정 없음",
                    g.AllyLimit + "/" + baseLimit);
            }

            // C18 퀀캐리어 — 사본마다 자원 능력, 뒷면·본문 무효 제외
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 42);
                g.Hand.Clear();
                Card q1 = CaPlay(g, g.Active, "59034");
                Card q2 = CaPlay(g, g.Active, "59034");
                Card q3 = CaPlay(g, g.Active, "08023");
                var opts = g.BuildPaymentOptions(null);
                Check(opts.Any(o => ReferenceEquals(o.Card, q1)) && opts.Any(o => ReferenceEquals(o.Card, q2)) &&
                      opts.Any(o => ReferenceEquals(o.Card, q3)),
                    "C18 퀀캐리어 사본마다 자원 선택지");
                q1.FaceDown = true;
                g.VivianBlankedCards.Add(q2);
                opts = g.BuildPaymentOptions(null);
                Check(!opts.Any(o => ReferenceEquals(o.Card, q1)) && !opts.Any(o => ReferenceEquals(o.Card, q2)) &&
                      opts.Any(o => ReferenceEquals(o.Card, q3)),
                    "C18 뒷면·본문 무효 퀀캐리어는 자원 능력 없음");
            }

            // A8 퀘이크 — 전 플레이어, 본문 무효 제외(양 재판)
            foreach (string code in new[] { "08012", "50048" })
            {
                Game g = CaDuo(ui);
                Card quake = CaPlay(g, g.Players[1], code);
                quake.MaxHp = 10;
                Card minion = g.NewCard("01101");
                minion.Zone = Zone.Play; minion.MaxHp = 10;
                minion.EngagedWith = g.Players[0];
                g.Minions.Add(minion);
                ui.Chooser = p => p.Title == "퀘이크" ? 0 : -1;
                g.OfferQuakeAfterMinionSchemes(minion);
                Check(quake.Exhausted && minion.Damage == 2,
                    "A8 " + code + " 다른 플레이어 퀘이크도 반응 가능",
                    "exhausted=" + quake.Exhausted + " minionDmg=" + minion.Damage);

                quake.Exhausted = false;
                g.VivianBlankedCards.Add(quake);
                int prompts0 = ui.Prompts.Count;
                g.OfferQuakeAfterMinionSchemes(minion);
                Check(!quake.Exhausted && minion.Damage == 2 &&
                      !ui.Prompts.Skip(prompts0).Any(p => p.Title == "퀘이크"),
                    "A8 " + code + " 본문 무효면 미제시");
            }
            ui.Chooser = p => 0;

            // A1 에이전트 13 — 후보 없으면 묻지 않음, 준비 금지 서포트 제외, 전 플레이어 대상
            foreach (string code in new[] { "27046", "29022" })
            {
                Game g = CaDuo(ui);
                Card agent = CaPlay(g, g.Players[0], code);
                agent.MaxHp = 10;
                int prompts0 = ui.Prompts.Count;
                ui.Chooser = p => -1;
                g.AllyAttack(agent, g.Villain);
                Check(!ui.Prompts.Skip(prompts0).Any(p => p.Title.Contains("에이전트 13")),
                    "A1 " + code + " 준비할 서포트 없으면 묻지 않음");
            }
            foreach (string code in new[] { "27046", "29022" })
            {
                Game g = CaDuo(ui);
                Card support = CaPlay(g, g.Players[1], "01015");   // 알파 플라이트 스테이션 [[S.H.I.E.L.D.]]
                support.Exhausted = true;
                Card support2 = CaPlay(g, g.Players[0], "01064");  // 감시팀 [[S.H.I.E.L.D.]]
                support2.Exhausted = true;
                Card blocked = CaPlay(g, g.Players[0], "01080");   // 의료팀 [[S.H.I.E.L.D.]]
                blocked.Exhausted = true;
                blocked.CannotReadyLocked = true;
                Card agent = CaPlay(g, g.Players[0], code);
                agent.MaxHp = 10;
                List<string> labels = null;
                ui.Chooser = p =>
                {
                    if (p.Title.Contains("에이전트 13") && p.Options.Any(o => o.Label.Contains(support.Name)))
                    {
                        labels = p.Options.Select(o => o.Label).ToList();
                        return p.Options.FindIndex(o => o.Label.Contains(support.Name));
                    }
                    if (p.Title.Contains("에이전트 13")) return 0;
                    return -1;
                };
                g.AllyAttack(agent, g.Villain);
                Check(!support.Exhausted && blocked.Exhausted &&
                      labels != null && !labels.Any(l => l.Contains(blocked.Name)),
                    "A1 " + code + " 다른 플레이어 서포트 준비 가능, 준비 금지 서포트는 후보 제외",
                    labels == null ? "no pick prompt supportExh=" + support.Exhausted : string.Join("/", labels));
            }
            ui.Chooser = p => 0;

            // A4 준비하라 — 준비된 동료도 후보, 1명이어도 자동 선택 없음, 취소 시 롤백
            foreach (string code in new[] { "01069", "17016" })
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 42);
                g.Hand.Clear();
                Card ally = CaPlay(g, g.Active, "01020");   // 준비 상태 그대로
                Card ev = CaHand(g, g.Active, code);
                for (int i = 0; i < 8; i++) CaHand(g, g.Active, "01088");
                int prompts0 = ui.Prompts.Count;
                ui.Chooser = p => p.Title.StartsWith("준비하라") ? 0 : -1;
                g.PlayCard(ev);
                Check(ui.Prompts.Skip(prompts0).Any(p => p.Title.StartsWith("준비하라")) && g.Discard.Contains(ev),
                    "A4 " + code + " 준비된 동료 1명이어도 선택창 제시(자동 선택 없음)");
            }
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 42);
                g.Hand.Clear();
                Card ally = CaPlay(g, g.Active, "01020");
                ally.Exhausted = true;
                Card ev = CaHand(g, g.Active, "17016");
                for (int i = 0; i < 8; i++) CaHand(g, g.Active, "01088");
                int hand0 = g.Hand.Count;
                ui.Chooser = p => -1;   // 대상 선택 취소
                g.PlayCard(ev);
                Check(g.Hand.Contains(ev) && g.Hand.Count == hand0 && ally.Exhausted,
                    "A4 준비하라 취소 시 이벤트·비용 롤백",
                    "hand " + hand0 + "->" + g.Hand.Count + " evInHand=" + g.Hand.Contains(ev));
            }
            ui.Chooser = p => 0;

            // C6 지휘팀 — 준비 금지 동료 제외, 다목적 카운터 사용, 총량 0에서 버림(양 재판)
            foreach (string code in new[] { "23016", "50016" })
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 42);
                g.Hand.Clear();
                Card team = CaPlay(g, g.Active, code);
                team.Counters = 0;
                g.W91PlaceAllPurpose(team, 1, "테스트");
                Card ally = CaPlay(g, g.Active, "01020");
                ally.Exhausted = true;
                Card blocked = CaPlay(g, g.Active, "01050");
                blocked.Exhausted = true;
                blocked.CannotReadyLocked = true;
                List<string> labels = null;
                ui.Chooser = p =>
                {
                    if (p.Title.Contains("지휘"))
                    {
                        labels = p.Options.Select(o => o.Label).ToList();
                        int i = p.Options.FindIndex(o => o.Label.Contains(ally.Name));
                        return i >= 0 ? i : 0;
                    }
                    return -1;
                };
                g.ActivateCard(team);
                Check(!ally.Exhausted && blocked.Exhausted && !g.Play.Contains(team) &&
                      (labels == null || !labels.Any(l => l.Contains(blocked.Name))),
                    "C6 " + code + " 다목적 카운터로 준비, 준비 금지 동료 제외, 총량 0에서 버림",
                    "allyExh=" + ally.Exhausted + " teamInPlay=" + g.Play.Contains(team) +
                    " labels=" + (labels == null ? "-" : string.Join("/", labels)));
            }
            ui.Chooser = p => 0;

            // B9 감시팀 — 대상 없으면 카운터 무손실, 다목적 카운터만으로 사용·총량 0 버림
            foreach (string code in new[] { "01064", "08016", "27045" })
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 42);
                g.Hand.Clear(); g.SideSchemes.Clear();
                Card team = CaPlay(g, g.Active, code);
                int counters0 = team.Counters;
                ui.Chooser = p => -1;
                g.ActivateCard(team);
                Check(team.Counters == counters0 && g.Play.Contains(team),
                    "B9 " + code + " 음모 없으면 카운터 무손실",
                    team.Counters + "/" + counters0);

                Card scheme = g.NewCard("01104");
                scheme.Zone = Zone.Play; scheme.Threat = 3;
                g.SideSchemes.Add(scheme);
                team.Counters = 0;
                g.W91PlaceAllPurpose(team, 1, "테스트");
                ui.Chooser = p => 0;
                g.ActivateCard(team);
                Check(scheme.Threat == 2 && !g.Play.Contains(team),
                    "B9 " + code + " 다목적 카운터만으로 위협 제거, 총량 0에서 버림",
                    "threat=" + scheme.Threat + " teamInPlay=" + g.Play.Contains(team));
            }
            ui.Chooser = p => 0;

            // D3 향상된 체격 — 소진·뒷면이면 자원 없음, 마지막 카운터 사용 후 버림
            foreach (string code in new[] { "06034", "19033" })
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 42);
                g.Form = Form.Hero; g.RecalcIdentity();
                g.Hand.Clear();
                Card phys = CaPlay(g, g.Active, code);
                phys.Counters = 1;
                Check(g.BuildPaymentOptions(null).Any(o => ReferenceEquals(o.Card, phys)),
                    "D3 " + code + " 자원 선택지 제시");
                phys.Exhausted = true;
                Check(!g.BuildPaymentOptions(null).Any(o => ReferenceEquals(o.Card, phys)),
                    "D3 " + code + " 소진 상태면 자원 없음");
                phys.Exhausted = false;
                phys.FaceDown = true;
                Check(!g.BuildPaymentOptions(null).Any(o => ReferenceEquals(o.Card, phys)),
                    "D3 " + code + " 뒷면이면 자원 없음");
            }

            // D3 마지막 카운터를 자원으로 쓰면 버려진다
            foreach (string code in new[] { "06034", "19033" })
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 42);
                g.Form = Form.Hero; g.RecalcIdentity();
                g.Hand.Clear();
                Card phys = CaPlay(g, g.Active, code);
                phys.Counters = 1;
                Card ev = CaHand(g, g.Active, "01086");   // 응급처치 비용1
                ui.PayOverride = r =>
                {
                    var res = new PaymentResult();
                    ResourceOption opt = r.Options.FirstOrDefault(o => ReferenceEquals(o.Card, phys));
                    if (opt == null) { res.Cancelled = true; return res; }
                    res.Used.Add(opt);
                    return res;
                };
                ui.Chooser = p => 0;
                g.PlayCard(ev);
                ui.PayOverride = null;
                Check(!g.Play.Contains(phys) && g.Discard.Contains(phys),
                    "D3 " + code + " 마지막 카운터 사용 후 버림",
                    "inPlay=" + g.Play.Contains(phys) + " counters=" + phys.Counters);
            }

            // D4 전술공격팀 — 다목적 카운터만으로 사용, 총량 0에서 버림(양 재판)
            foreach (string code in new[] { "01056", "04042" })
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 42);
                g.Hand.Clear(); g.Minions.Clear();
                Card team = CaPlay(g, g.Active, code);
                team.Counters = 0;
                g.W91PlaceAllPurpose(team, 1, "테스트");
                int villain0 = g.Villain.Damage;
                ui.Chooser = p =>
                {
                    int i = p.Options.FindIndex(o => ReferenceEquals(o.Tag, g.Villain));
                    return i >= 0 ? i : 0;
                };
                g.ActivateCard(team);
                Check(g.Villain.Damage == villain0 + 2 && !g.Play.Contains(team),
                    "D4 " + code + " 다목적 카운터만으로 피해2, 총량 0에서 버림",
                    "villain " + villain0 + "->" + g.Villain.Damage + " teamInPlay=" + g.Play.Contains(team));
            }
            ui.Chooser = p => 0;
            ui.MultiChooser = null; ui.PayOverride = null;
        }
    }
}
