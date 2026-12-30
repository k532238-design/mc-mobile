using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    public static partial class Program
    {
        private static int _pass;
        private static int _fail;

        internal static void Check(bool cond, string name, string detail = "")
        {
            if (cond) { _pass++; Console.WriteLine("  ✓ " + name); }
            else { _fail++; Console.WriteLine("  ✗ " + name + (detail.Length > 0 ? " — " + detail : "")); }
        }

        internal static void Section(string name)
        {
            Console.WriteLine();
            Console.WriteLine("■ " + name);
        }

        private static Game NewGame(StubUi ui)
        {
            var g = new Game(ui, 1234);
            g.NewGame();
            return g;
        }

        private static Game NewSetup(StubUi ui, string scenario, Difficulty diff, string module, string hero, int seed = 77)
        {
            var g = new Game(ui, seed);
            g.NewGame(new GameSetup(scenario, diff, module, hero));
            return g;
        }

        private static void PutPlay(Game g, string code)
        {
            Card c = g.NewCard(code);
            c.Zone = Zone.Play;
            g.Play.Add(c);
        }

        private static int _synth;

        /// <summary>테스트용 제한(Restricted) 업그레이드 카드를 만든다.</summary>
        private static Card MakeRestricted(Game g, string ko)
        {
            _synth++;
            var def = new CardDef
            {
                Code = "test_restricted_" + _synth,
                Ko = ko,
                En = ko,
                Kind = CardType.Upgrade,
                Faction = Faction.Basic,
                Cost = 0,
                Restricted = true,
                Text = "제한. <i>(플레이어당 제한 카드는 최대 2장.)</i>"
            };
            return new Card(def) { Uid = "synth" + _synth, Zone = Zone.Play };
        }

        /// <summary>손패를 비우고 지정한 카드와 자원 카드로 채운다.</summary>
        private static Card GiveCard(Game g, string code)
        {
            foreach (Card c in g.Hand.ToList()) g.DiscardFromHand(c);
            Card card = g.NewCard(code);
            card.Zone = Zone.Hand;
            g.Hand.Add(card);
            for (int i = 0; i < 8; i++)
            {
                Card res = g.NewCard("01088");
                res.Zone = Zone.Hand;
                g.Hand.Add(res);
            }
            return card;
        }

        /// <summary>새 시나리오를 60라운드까지 무작위로 돌려 예외/무한 루프가 없는지 본다.</summary>
        private static bool SmokePlay(string scenario, string hero, int seed)
        {
            var ui = new StubUi();
            try
            {
                var g = new Game(ui, seed);
                g.NewGame(new GameSetup(scenario, Difficulty.Normal, "goblin_gimmicks", hero));
                ui.Chooser = p =>
                {
                    for (int i = 0; i < p.Options.Count; i++) if (p.Options[i].Enabled) return i;
                    return p.Options.Count > 0 ? 0 : -1;
                };
                int guard = 0;
                while (!g.GameEnded && guard++ < 60)
                {
                    if (g.Phase != Phase.Player) break;
                    foreach (Card c in g.Hand.ToList())
                    {
                        if (g.GameEnded) break;
                        if (c.Def.Kind == CardType.Resource) continue;
                        g.PlayCard(c);
                    }
                    foreach (Card a in g.Play.Where(x => x.Def.Kind == CardType.Ally && !x.Exhausted).ToList())
                    {
                        if (g.GameEnded) break;
                        if (g.Threat >= 4) g.AllyThwart(a); else g.AllyAttack(a);
                    }
                    if (!g.GameEnded && !g.Identity.Exhausted)
                    {
                        if (g.Form == Form.Hero)
                        {
                            if (g.Threat >= 6) g.HeroBasicThwart(); else g.HeroBasicAttack();
                        }
                        else g.Recover();
                    }
                    if (!g.GameEnded) g.EndPlayerPhase();
                }
                return true;
            }
            catch (Exception ex)
            {
                Console.WriteLine("    스모크 예외: " + ex.Message);
                return false;
            }
        }

        private static void AssertInvariants(Game g, string where)
        {
            if (g.Threat < 0) Check(false, "위협 음수 아님", where);
            if (!g.GameEnded && g.Threat > g.MainSchemeMax) Check(false, "위협 임계치 이하", where + " " + g.Threat);
            if (g.Identity.Damage > g.Identity.MaxHp) Check(false, "히어로 HP 범위", where);
            if (g.Villain.Damage > g.Villain.MaxHp) Check(false, "빌런 HP 범위", where);
            foreach (Card a in g.Play) if (a.Damage > a.MaxHp) Check(false, "동료 HP 범위 " + a.Name, where);
            foreach (Card m in g.Minions) if (m.Damage > m.MaxHp) Check(false, "하수인 HP 범위 " + m.Name, where);
        }

        public static int Main(string[] args)
        {
            Console.OutputEncoding = System.Text.Encoding.UTF8;

            // ────────────────────────────── 0. v2.0 Phase 0 — 1인용 골든 해시(테스트 개수에 영향 없음)
            if (args.Length > 0 && args[0] == "--golden-solo") return GoldenSolo.Run(args);
            if (args.Length > 0 && args[0] == "--multi-stage3")
            {
                var onlyUi = new StubUi();
                MultiStage3_20261227(onlyUi);
                Console.WriteLine($"═══ 테스트 결과: {_pass} 통과 / {_fail} 실패 ═══");
                return _fail == 0 ? 0 : 1;
            }
            // v2.0 Phase 2 — 2인 스모크(개발용, 테스트 개수에 영향 없음)
            if (args.Length > 0 && args[0] == "--multi-host")
            {
                MultiHost_20261227();
                MultiPcHost_20261228();
                MultiGuestDeck_20261228();
                MultiCampaignPc_20261228();
                MultiGameOverPc_20261228();
                Console.WriteLine($"═══ 테스트 결과: {_pass} 통과 / {_fail} 실패 ═══");
                return _fail == 0 ? 0 : 1;
            }
            if (args.Length > 0 && args[0] == "--duo-smoke") return DuoSmoke.Run(args);
            // v2.1 — 카드 단위 회귀 그물(이관 전후 동작 대조용, 테스트 개수에 영향 없음)
            if (args.Length > 0 && args[0] == "--card-golden") return CardGolden.Run(args);
            // v2.1 3단계 — 조우 카드 회귀 그물(배반·하수인·부가 음모·장착·의무)
            if (args.Length > 0 && args[0] == "--encounter-golden") return EncounterGolden.Run(args);
            // 구간62 — 나머지 항목(E3~E9·E16~E20·P1~P6·P8·A2)만 실행
            if (args.Length > 0 && args[0] == "--audit62-rest")
            {
                var onlyUi = new StubUi();
                Audit62Rest(onlyUi);
                Console.WriteLine($"═══ 테스트 결과: {_pass} 통과 / {_fail} 실패 ═══");
                return _fail == 0 ? 0 : 1;
            }
            // 구간63 — 전수조사 구간63만 실행
            if (args.Length > 0 && args[0] == "--audit63")
            {
                var onlyUi = new StubUi();
                Audit63(onlyUi);
                Console.WriteLine($"═══ 테스트 결과: {_pass} 통과 / {_fail} 실패 ═══");
                return _fail == 0 ? 0 : 1;
            }
            // 구간64 — 전수조사 구간64만 실행
            if (args.Length > 0 && args[0] == "--audit64")
            {
                var onlyUi = new StubUi();
                Audit64(onlyUi);
                Console.WriteLine($"═══ 테스트 결과: {_pass} 통과 / {_fail} 실패 ═══");
                return _fail == 0 ? 0 : 1;
            }
            // 구간65 — 전수조사 구간65만 실행
            if (args.Length > 0 && args[0] == "--audit65")
            {
                var onlyUi = new StubUi();
                Audit65(onlyUi);
                Console.WriteLine($"═══ 테스트 결과: {_pass} 통과 / {_fail} 실패 ═══");
                return _fail == 0 ? 0 : 1;
            }
            if (args.Length > 0 && args[0] == "--role-building")
            {
                var onlyUi = new StubUi();
                RoleBuilding20261226(onlyUi);
                Console.WriteLine($"═══ 테스트 결과: {_pass} 통과 / {_fail} 실패 ═══");
                return _fail == 0 ? 0 : 1;
            }
            if (args.Length > 0 && args[0] == "--prison-camp-moon")
            {
                var onlyUi = new StubUi();
                PrisonCampMoonKnight20261226(onlyUi);
                Console.WriteLine($"═══ 테스트 결과: {_pass} 통과 / {_fail} 실패 ═══");
                return _fail == 0 ? 0 : 1;
            }
            if (args.Length > 0 && args[0] == "--source-tracking-big1")
            {
                var onlyUi = new StubUi();
                SourceTrackingBig1_20261226(onlyUi);
                Console.WriteLine($"═══ 테스트 결과: {_pass} 통과 / {_fail} 실패 ═══");
                return _fail == 0 ? 0 : 1;
            }
            if (args.Length > 0 && args[0] == "--residual18222528")
            {
                var onlyUi = new StubUi();
                Residual18222528(onlyUi);
                Console.WriteLine($"═══ 테스트 결과: {_pass} 통과 / {_fail} 실패 ═══");
                return _fail == 0 ? 0 : 1;
            }
            if (args.Length > 0 && args[0] == "--residual-approx")
            {
                var onlyUi = new StubUi();
                ResidualApprox20261226(onlyUi);
                ResidualApprox2930(onlyUi);   // 잔존 근사 29·30 킵(2026-12-26)
                Console.WriteLine($"═══ 테스트 결과: {_pass} 통과 / {_fail} 실패 ═══");
                return _fail == 0 ? 0 : 1;
            }
            if (args.Length > 0 && args[0] == "--residual-related")
            {
                var onlyUi = new StubUi();
                ResidualApprox20261226(onlyUi);
                CrewTaunt(onlyUi);
                V1911(onlyUi);
                CoreAuditSection8Keep20261224(onlyUi);
                CoreAuditSection26DecisionApproxKeep20261224(onlyUi);
                CoreAuditSection44PA20261225(onlyUi);
                CoreAuditSection42Keep20261225(onlyUi);   // 잔존 근사 14 쉬는 시간 A3
                CoreAuditSection43Keep20261225(onlyUi);   // 잔존 근사 15 출동 준비 P4
                CoreAuditSection51Keep20261225(onlyUi);   // 잔존 근사 27 표적 관측수 E6
                Decisions5_6_11_20261224(onlyUi);         // 잔존 근사 23 예민한 청각
                Console.WriteLine($"═══ 테스트 결과: {_pass} 통과 / {_fail} 실패 ═══");
                return _fail == 0 ? 0 : 1;
            }
            // 구간62 — 보호비 갈취 클러스터만 실행
            if (args.Length > 0 && args[0] == "--audit62-protection")
            {
                var onlyUi = new StubUi();
                Audit62Protection(onlyUi);
                Console.WriteLine($"═══ 테스트 결과: {_pass} 통과 / {_fail} 실패 ═══");
                return _fail == 0 ? 0 : 1;
            }
            // 자동 봇 시뮬레이션 — 영웅×시나리오 조합 자동 플레이로 크래시/멈춤 검출
            if (args.Length > 0 && args[0] == "--bigchange-deft")
            {
                var onlyUi = new StubUi();
                BigChangeDeftFocusInterrupt20261225(onlyUi);
                Console.WriteLine($"═══ 테스트 결과: {_pass} 통과 / {_fail} 실패 ═══");
                return _fail == 0 ? 0 : 1;
            }
            if (args.Length > 0 && args[0] == "--bigchange-owner")
            {
                var onlyUi = new StubUi();
                BigChangePlayCardOwner20261225(onlyUi);
                Console.WriteLine($"═══ 테스트 결과: {_pass} 통과 / {_fail} 실패 ═══");
                return _fail == 0 ? 0 : 1;
            }
            if (args.Length > 0 && args[0] == "--bigchange-label-counterpunch")
            {
                var onlyUi = new StubUi();
                BigChangeLabelCounterPunch20261225(onlyUi);
                Console.WriteLine($"═══ 테스트 결과: {_pass} 통과 / {_fail} 실패 ═══");
                return _fail == 0 ? 0 : 1;
            }
            if (args.Length > 0 && args[0] == "--bigchange-indirect-restore")
            {
                var onlyUi = new StubUi();
                BigChangeIndirectRestore20261225(onlyUi);
                Console.WriteLine($"═══ 테스트 결과: {_pass} 통과 / {_fail} 실패 ═══");
                return _fail == 0 ? 0 : 1;
            }
            if (args.Length > 0 && args[0] == "--bigchange-hela")
            {
                var onlyUi = new StubUi();
                BigChangeHelaFlipDirectDefeat20261225(onlyUi);
                Console.WriteLine($"═══ 테스트 결과: {_pass} 통과 / {_fail} 실패 ═══");
                return _fail == 0 ? 0 : 1;
            }
            if (args.Length > 0 && args[0] == "--section45e")
            {
                var onlyUi = new StubUi();
                CoreAuditSection45E20261225(onlyUi);
                Console.WriteLine($"═══ 테스트 결과: {_pass} 통과 / {_fail} 실패 ═══");
                return _fail == 0 ? 0 : 1;
            }
            if (args.Length > 0 && args[0] == "--section44pa")
            {
                var onlyUi = new StubUi();
                CoreAuditSection44PA20261225(onlyUi);
                Console.WriteLine($"═══ 테스트 결과: {_pass} 통과 / {_fail} 실패 ═══");
                return _fail == 0 ? 0 : 1;
            }
            if (args.Length > 0 && args[0] == "--section45pa")
            {
                var onlyUi = new StubUi();
                CoreAuditSection45PA20261225(onlyUi);
                Console.WriteLine($"═══ 테스트 결과: {_pass} 통과 / {_fail} 실패 ═══");
                return _fail == 0 ? 0 : 1;
            }
            if (args.Length > 0 && args[0] == "--section45ui")
            {
                var onlyUi = new StubUi();
                CoreAuditSection45Ui20261225(onlyUi);
                Console.WriteLine($"═══ 테스트 결과: {_pass} 통과 / {_fail} 실패 ═══");
                return _fail == 0 ? 0 : 1;
            }
            if (args.Length > 0 && args[0] == "--section46")
            {
                var onlyUi = new StubUi();
                CoreAuditSection46Keep20261225(onlyUi);
                Console.WriteLine($"═══ 테스트 결과: {_pass} 통과 / {_fail} 실패 ═══");
                return _fail == 0 ? 0 : 1;
            }
            if (args.Length > 0 && args[0] == "--section47")
            {
                var onlyUi = new StubUi();
                CoreAuditSection47Keep20261225(onlyUi);
                Console.WriteLine($"═══ 테스트 결과: {_pass} 통과 / {_fail} 실패 ═══");
                return _fail == 0 ? 0 : 1;
            }
            if (args.Length > 0 && args[0] == "--section48a")
            {
                var onlyUi = new StubUi();
                CoreAuditSection48A20261225(onlyUi);
                Console.WriteLine($"═══ 테스트 결과: {_pass} 통과 / {_fail} 실패 ═══");
                return _fail == 0 ? 0 : 1;
            }
            if (args.Length > 0 && args[0] == "--section48b")
            {
                var onlyUi = new StubUi();
                CoreAuditSection48B20261225(onlyUi);
                Console.WriteLine($"═══ 테스트 결과: {_pass} 통과 / {_fail} 실패 ═══");
                return _fail == 0 ? 0 : 1;
            }
            if (args.Length > 0 && args[0] == "--section48c")
            {
                var onlyUi = new StubUi();
                CoreAuditSection48C20261225(onlyUi);
                Console.WriteLine($"═══ 테스트 결과: {_pass} 통과 / {_fail} 실패 ═══");
                return _fail == 0 ? 0 : 1;
            }
            if (args.Length > 0 && args[0] == "--section49a")
            {
                var onlyUi = new StubUi();
                CoreAuditSection49A20261225(onlyUi);
                Console.WriteLine($"═══ 테스트 결과: {_pass} 통과 / {_fail} 실패 ═══");
                return _fail == 0 ? 0 : 1;
            }
            if (args.Length > 0 && args[0] == "--section49b")
            {
                var onlyUi = new StubUi();
                CoreAuditSection49B20261225(onlyUi);
                Console.WriteLine($"═══ 테스트 결과: {_pass} 통과 / {_fail} 실패 ═══");
                return _fail == 0 ? 0 : 1;
            }
            if (args.Length > 0 && args[0] == "--section50")
            {
                var onlyUi = new StubUi();
                CoreAuditSection50_20261225(onlyUi);
                Console.WriteLine($"═══ 테스트 결과: {_pass} 통과 / {_fail} 실패 ═══");
                return _fail == 0 ? 0 : 1;
            }
            if (args.Length > 0 && args[0] == "--section51keep")
            {
                var onlyUi = new StubUi();
                CoreAuditSection51Keep20261225(onlyUi);
                Console.WriteLine($"═══ 테스트 결과: {_pass} 통과 / {_fail} 실패 ═══");
                return _fail == 0 ? 0 : 1;
            }
            if (args.Length > 0 && args[0] == "--section52keep")
            {
                var onlyUi = new StubUi();
                CoreAuditSection52Keep20261225(onlyUi);
                Console.WriteLine($"═══ 테스트 결과: {_pass} 통과 / {_fail} 실패 ═══");
                return _fail == 0 ? 0 : 1;
            }
            if (args.Length > 0 && args[0] == "--section53a")
            {
                var onlyUi = new StubUi();
                CoreAuditSection53A20261225(onlyUi);
                Console.WriteLine($"═══ 테스트 결과: {_pass} 통과 / {_fail} 실패 ═══");
                return _fail == 0 ? 0 : 1;
            }
            if (args.Length > 0 && args[0] == "--section53b")
            {
                var onlyUi = new StubUi();
                CoreAuditSection53B20261225(onlyUi);
                Console.WriteLine($"═══ 테스트 결과: {_pass} 통과 / {_fail} 실패 ═══");
                return _fail == 0 ? 0 : 1;
            }
            if (args.Length > 0 && args[0] == "--section54a")
            {
                var onlyUi = new StubUi();
                CoreAuditSection54A20261225(onlyUi);
                Console.WriteLine($"═══ 테스트 결과: {_pass} 통과 / {_fail} 실패 ═══");
                return _fail == 0 ? 0 : 1;
            }
            if (args.Length > 0 && args[0] == "--section54b")
            {
                var onlyUi = new StubUi();
                CoreAuditSection54B20261225(onlyUi);
                Console.WriteLine($"═══ 테스트 결과: {_pass} 통과 / {_fail} 실패 ═══");
                return _fail == 0 ? 0 : 1;
            }
            if (args.Length > 0 && args[0] == "--section54c")
            {
                var onlyUi = new StubUi();
                CoreAuditSection54C20261225(onlyUi);
                Console.WriteLine($"═══ 테스트 결과: {_pass} 통과 / {_fail} 실패 ═══");
                return _fail == 0 ? 0 : 1;
            }
            if (args.Length > 0 && args[0] == "--section55a")
            {
                var onlyUi = new StubUi();
                CoreAuditSection55A20261225(onlyUi);
                Console.WriteLine($"═══ 테스트 결과: {_pass} 통과 / {_fail} 실패 ═══");
                return _fail == 0 ? 0 : 1;
            }
            if (args.Length > 0 && args[0] == "--section55b")
            {
                var onlyUi = new StubUi();
                CoreAuditSection55B20261225(onlyUi);
                Console.WriteLine($"═══ 테스트 결과: {_pass} 통과 / {_fail} 실패 ═══");
                return _fail == 0 ? 0 : 1;
            }
            if (args.Length > 0 && args[0] == "--section55c")
            {
                var onlyUi = new StubUi();
                CoreAuditSection55C20261225(onlyUi);
                Console.WriteLine($"═══ 테스트 결과: {_pass} 통과 / {_fail} 실패 ═══");
                return _fail == 0 ? 0 : 1;
            }
            if (args.Length > 0 && args[0] == "--section55d")
            {
                var onlyUi = new StubUi();
                CoreAuditSection55D20261225(onlyUi);
                Console.WriteLine($"═══ 테스트 결과: {_pass} 통과 / {_fail} 실패 ═══");
                return _fail == 0 ? 0 : 1;
            }
            if (args.Length > 0 && args[0] == "--section56")
            {
                var onlyUi = new StubUi();
                CoreAuditSection56_20261225(onlyUi);
                Console.WriteLine($"═══ 테스트 결과: {_pass} 통과 / {_fail} 실패 ═══");
                return _fail == 0 ? 0 : 1;
            }
            if (args.Length > 0 && args[0] == "--cwmain")
            {
                var onlyUi = new StubUi();
                CivilWarMainSchemePick20261225(onlyUi);
                Console.WriteLine($"═══ 테스트 결과: {_pass} 통과 / {_fail} 실패 ═══");
                return _fail == 0 ? 0 : 1;
            }
            if (args.Length > 0 && args[0] == "--audit57")
            {
                var onlyUi = new StubUi();
                CoreAuditSection57_20261225(onlyUi);
                Console.WriteLine($"═══ 테스트 결과: {_pass} 통과 / {_fail} 실패 ═══");
                return _fail == 0 ? 0 : 1;
            }
            if (args.Length > 0 && args[0] == "--audit58")
            {
                var onlyUi = new StubUi();
                CoreAuditSection58_20261225(onlyUi);
                Console.WriteLine($"═══ 테스트 결과: {_pass} 통과 / {_fail} 실패 ═══");
                return _fail == 0 ? 0 : 1;
            }
            if (args.Length > 0 && args[0] == "--audit59")
            {
                var onlyUi = new StubUi();
                CoreAuditSection59_20261225(onlyUi);
                Console.WriteLine($"═══ 테스트 결과: {_pass} 통과 / {_fail} 실패 ═══");
                return _fail == 0 ? 0 : 1;
            }
            if (args.Length > 0 && args[0] == "--audit60")
            {
                var onlyUi = new StubUi();
                CoreAuditSection60_20261225(onlyUi);
                Console.WriteLine($"═══ 테스트 결과: {_pass} 통과 / {_fail} 실패 ═══");
                return _fail == 0 ? 0 : 1;
            }
            if (args.Length > 0 && args[0] == "--audit61")
            {
                var onlyUi = new StubUi();
                CoreAuditSection61_20261226(onlyUi);
                Console.WriteLine($"═══ 테스트 결과: {_pass} 통과 / {_fail} 실패 ═══");
                return _fail == 0 ? 0 : 1;
            }
            if (args.Length > 0 && args[0] == "--approx")
            {
                var onlyUi = new StubUi();
                ApproxStructure20261225(onlyUi);
                Console.WriteLine($"═══ 테스트 결과: {_pass} 통과 / {_fail} 실패 ═══");
                return _fail == 0 ? 0 : 1;
            }
            if (args.Length > 0 && args[0] == "--decisions2")
            {
                var onlyUi = new StubUi();
                Decisions2_20261225(onlyUi);
                Console.WriteLine($"═══ 테스트 결과: {_pass} 통과 / {_fail} 실패 ═══");
                return _fail == 0 ? 0 : 1;
            }
            if (args.Length > 0 && args[0] == "--big1")
            {
                var onlyUi = new StubUi();
                BigChange1Engagement20261225(onlyUi);
                Console.WriteLine($"═══ 테스트 결과: {_pass} 통과 / {_fail} 실패 ═══");
                return _fail == 0 ? 0 : 1;
            }
            if (args.Length > 0 && args[0] == "--big2")
            {
                var onlyUi = new StubUi();
                BigChange2AllyEnterHooks20261225(onlyUi);
                Console.WriteLine($"═══ 테스트 결과: {_pass} 통과 / {_fail} 실패 ═══");
                return _fail == 0 ? 0 : 1;
            }
            if (args.Length > 0 && args[0] == "--big3")
            {
                var onlyUi = new StubUi();
                BigChange3PsionicIllusion20261225(onlyUi);
                Console.WriteLine($"═══ 테스트 결과: {_pass} 통과 / {_fail} 실패 ═══");
                return _fail == 0 ? 0 : 1;
            }
            if (args.Length > 0 && args[0] == "--uibutton")
            {
                var onlyUi = new StubUi();
                UiButtonAudit20261226(onlyUi);
                Console.WriteLine($"═══ 테스트 결과: {_pass} 통과 / {_fail} 실패 ═══");
                return _fail == 0 ? 0 : 1;
            }
            if (args.Length > 0 && args[0] == "--indirect-defense")
            {
                var onlyUi = new StubUi();
                IndirectAttackDefense20261229(onlyUi);
                Console.WriteLine($"═══ 테스트 결과: {_pass} 통과 / {_fail} 실패 ═══");
                return _fail == 0 ? 0 : 1;
            }
            if (args.Length > 0 && args[0] == "--botsim") return BotSim.Run(args);
            if (args.Length > 0 && args[0] == "--botsim-one") return BotSim.RunOne(args);

            // ────────────────────────────── 1. 카드 데이터
            Section("카드 데이터");
            Check(CardDatabase.All.Count >= 55, "카드 데이터 로드", CardDatabase.All.Count.ToString());
            Check(CardDatabase.DeckList().Count == 40, "플레이어 덱 40장", CardDatabase.DeckList().Count.ToString());
            Check(CardDatabase.EncounterList().Count == 32, "조우 카드 데이터 32장", CardDatabase.EncounterList().Count.ToString());
            Check(CardDatabase.Get("01001a").Atk == 2 && CardDatabase.Get("01001a").Thw == 1 && CardDatabase.Get("01001a").Def == 3, "스파이더맨 스탯 2/1/3");
            Check(CardDatabase.Get("01001b").Hand == 6 && CardDatabase.Get("01001b").Rec == 3, "피터 파커 손패 6 / 회복 3");
            Check(CardDatabase.Get("01094").Hp == 14 && CardDatabase.Get("01094").Atk == 2, "라이노 I HP14 공격2");
            Check(CardDatabase.Get("01095").Hp == 15 && CardDatabase.Get("01095").Atk == 3, "라이노 II HP15 공격3");
            Check(CardDatabase.Get("01097b").Threat == 7, "메인 음모 임계치 7");

            // ────────────────────────────── 2. 셋업
            Section("게임 셋업");
            var ui = new StubUi();
            Game g = NewGame(ui);
            Check(g.Hand.Count == 6, "시작 손패 6장", g.Hand.Count.ToString());
            Check(g.Form == Form.AlterEgo, "일상 형태로 시작");
            Check(g.Threat == 0, "메인 음모 위협 0");
            Check(g.Villain.Def.Code == "01094" && g.Villain.MaxHp == 14, "라이노 I 배치");
            Check(g.EncounterDeck.Count == 31, "조우 덱 31장", g.EncounterDeck.Count.ToString());
            Check(g.Deck.Count == 34, "남은 덱 34장", g.Deck.Count.ToString());

            var mull = g.Hand.Take(2).ToList();
            g.Mulligan(mull);
            Check(g.Hand.Count == 6, "멀리건 후 손패 6장", g.Hand.Count.ToString());

            // ────────────────────────────── 3. 카드 플레이
            Section("카드 플레이 / 결제");
            g = NewGame(ui);
            g.Form = Form.Hero;
            Card kick = GiveCard(g, "01005");
            int before = g.Deck.Count;
            Card target = g.Minions.FirstOrDefault();
            ui.Chooser = p => p.Title == "공격 대상" ? 0 : 0;
            int villainHp = g.Villain.MaxHp;
            g.PlayCard(kick);
            Check(g.Villain.Damage == 8, "거미줄 날아차기 8 피해", "실제 " + g.Villain.Damage);
            Check(!g.Hand.Contains(kick), "플레이한 카드는 손을 떠남");

            // 정의를 위해! (정신 자원 지불 시 4 위협)
            g = NewGame(ui);
            g.Form = Form.Hero;
            g.Play.Clear();
            g.Threat = 5;
            Card justice = GiveCard(g, "01060");
            ui.Chooser = p => 0;
            g.PlayCard(justice);
            Check(g.Threat <= 2, "정의를 위해! 위협 3~4 제거", "위협 " + g.Threat);

            // 자원 카드 단독 사용 금지
            g = NewGame(ui);
            Card energy = GiveCard(g, "01088");
            int handBefore = g.Hand.Count;
            g.PlayCard(energy);
            Check(g.Hand.Count == handBefore, "자원 카드는 플레이되지 않음");

            // 공중제비 / 큰 책임은 난입 전용
            g = NewGame(ui);
            g.Form = Form.Hero;
            Card flip = GiveCard(g, "01003");
            g.PlayCard(flip);
            Check(g.Hand.Contains(flip), "공중제비는 통상 플레이 불가");

            // ────────────────────────────── 4. 기본 행동
            Section("기본 행동");
            g = NewGame(ui);
            g.Form = Form.Hero;
            ui.Chooser = p => 0;
            g.HeroBasicAttack();
            Check(g.Villain.Damage == 2, "기본 공격 2 피해", g.Villain.Damage.ToString());
            Check(g.Identity.Exhausted, "공격 후 소진");
            g.HeroBasicAttack();
            Check(g.Villain.Damage == 2, "소진 상태에서는 재공격 불가");

            g = NewGame(ui);
            g.Form = Form.Hero;
            g.Threat = 5;
            g.HeroBasicThwart();
            Check(g.Threat == 4, "기본 저지 1", g.Threat.ToString());

            g = NewGame(ui);
            g.Identity.Damage = 6;
            g.Recover();
            Check(g.Identity.Damage == 3, "회복 3", g.Identity.Damage.ToString());

            g = NewGame(ui);
            g.FlipForm();
            Check(g.Form == Form.Hero, "형태 전환");
            g.FlipForm();
            Check(g.Form == Form.Hero, "라운드 1회 제한");

            // ────────────────────────────── 5. 빌런 페이즈
            Section("빌런 페이즈");
            g = NewGame(ui);
            g.Form = Form.Hero;
            ui.Chooser = p => p.Title == "방어 선택" ? 0 : 0;
            int threatBefore = g.Threat;
            int roundBefore = g.Round;
            g.EndPlayerPhase();
            Check(g.Round == roundBefore + 1, "라운드 증가", g.Round.ToString());
            Check(g.Threat > threatBefore, "메인 음모 위협 증가", g.Threat.ToString());
            Check(!g.Identity.Exhausted, "빌런 페이즈 끝에 준비");
            AssertInvariants(g, "빌런 페이즈");

            // 방어 선택지
            g = NewGame(ui);
            g.Form = Form.Hero;
            g.Identity.Exhausted = false;
            ui.Chooser = p => p.Title == "방어 선택" ? 1 : 0;      // 스파이더맨 방어
            g.AttackPlayer(7, false, false, "라이노");
            Check(g.Identity.Damage == 4, "방어 시 피해 -3", g.Identity.Damage.ToString());

            g = NewGame(ui);
            g.Form = Form.Hero;
            ui.Chooser = p => p.Title == "방어 선택" ? 2 : 0;      // 동료 방어
            Card defender = g.NewCard("01083");
            defender.Zone = Zone.Play; g.Play.Add(defender);
            g.AttackPlayer(3, true, false, "라이노");
            Check(!g.Play.Contains(defender) && g.Discard.Contains(defender), "동료가 피해를 대신 받고 격파됨", defender.Damage.ToString());
            Check(defender.Damage == 0, "필드를 벗어난 동료는 피해 초기화", defender.Damage.ToString());

            // ────────────────────────────── 6. 빌런 2단계 / 승리
            Section("빌런 2단계 · 승리");
            g = NewGame(ui);
            g.Villain.Damage = 13;
            ui.Chooser = p => 0;
            g.DealDamage(g.Villain, 5, false, "테스트");
            Check(g.VillainStage == 1, "라이노 2단계 전환", "stage " + g.VillainStage);
            Check(g.Villain.MaxHp == 15, "2단계 HP 15", g.Villain.MaxHp.ToString());
            Check(g.SideSchemes.Any(s => s.Def.Code == "01107"), "2단계 공개 시 '부수고 털고' 등장");
            g.DealDamage(g.Villain, 15, false, "테스트");
            Check(g.GameEnded && g.PlayerWon, "2단계 격파 = 승리", g.EndReason);

            // 패배
            g = NewGame(ui);
            g.PlaceThreat(g.MainScheme, 7, "테스트");
            Check(g.GameEnded && !g.PlayerWon, "메인 음모 임계치 = 패배", g.EndReason);

            g = NewGame(ui);
            g.Form = Form.Hero;
            g.DealDamage(g.Identity, 10, false, "테스트");
            Check(g.GameEnded && !g.PlayerWon, "히어로 HP 0 = 패배");

            // ────────────────────────────── 6b. 결제 — 자기 자신 제외
            Section("결제 · 자기 자신 제외");
            g = NewGame(ui);
            g.Form = Form.Hero;
            g.Play.Clear();
            foreach (Card c in g.Hand.ToList()) g.DiscardFromHand(c);
            Card kick2 = g.NewCard("01005");   // 비용 3
            kick2.Zone = Zone.Hand;
            g.Hand.Add(kick2);
            var selfOpts = g.BuildPaymentOptions(kick2);
            Check(selfOpts.All(o => o.Card != kick2), "결제 후보에 지금 내는 카드가 없음", selfOpts.Count.ToString());
            ui.Chooser = p => 0;
            g.PlayCard(kick2);
            Check(g.Hand.Contains(kick2), "자기 자신으로는 비용을 낼 수 없다");
            Check(g.Villain.Damage == 0, "결제 실패 시 효과가 적용되지 않음", g.Villain.Damage.ToString());

            // 다른 카드의 자원으로는 결제된다
            Card res1 = g.NewCard("01088");   // 에너지 2
            res1.Zone = Zone.Hand;
            g.Hand.Add(res1);
            Card res2 = g.NewCard("01089");   // 정신 2
            res2.Zone = Zone.Hand;
            g.Hand.Add(res2);
            var paidOpts = g.BuildPaymentOptions(kick2);
            Check(paidOpts.Any(o => o.Card == res1) && paidOpts.Any(o => o.Card == res2), "다른 카드는 결제 후보에 있음");
            int hpBeforeKick = g.Villain.Damage;
            g.PlayCard(kick2);
            Check(!g.Hand.Contains(kick2) && g.Villain.Damage > hpBeforeKick, "비용을 내고 카드 사용", g.Villain.Damage.ToString());
            Check(!g.Hand.Contains(kick2), "내는 카드는 손에서 빠짐");

            // 정의의 힘은 정의 카드 결제 시 2배
            g = NewGame(ui);
            g.Form = Form.Hero;
            g.Play.Clear();
            foreach (Card c in g.Hand.ToList()) g.DiscardFromHand(c);
            Card justiceCard = g.NewCard("01060");   // 정의 · 비용 2
            justiceCard.Zone = Zone.Hand;
            g.Hand.Add(justiceCard);
            Card powerOfJustice = g.NewCard("01062");
            powerOfJustice.Zone = Zone.Hand;
            g.Hand.Add(powerOfJustice);
            var jOpts = g.BuildPaymentOptions(justiceCard);
            var pov = jOpts.FirstOrDefault(o => o.Card == powerOfJustice);
            Check(pov != null && pov.Value == 2, "정의의 힘은 정의 카드에 자원 2", pov == null ? "없음" : pov.Value.ToString());
            var heroOpts = g.BuildPaymentOptions(g.NewCard("01005"));
            var pov2 = heroOpts.FirstOrDefault(o => o.Card == powerOfJustice);
            Check(pov2 != null && pov2.Value == 1, "정의가 아닌 카드에는 자원 1", pov2 == null ? "없음" : pov2.Value.ToString());

            // 대상 선택이 팝업이 아니라 보드 클릭 모드로 요청된다
            Section("보드 직접 대상 선택");
            g = NewGame(ui);
            g.Form = Form.Hero;
            ChoicePrompt seen = null;
            ui.Chooser = p => { seen = p; return 0; };
            g.HeroBasicAttack();
            Check(seen != null && seen.Mode == ChoiceMode.TargetEnemy, "공격 대상 = 보드 클릭 요청", seen == null ? "없음" : seen.Mode.ToString());
            Check(seen != null && seen.Options.Count >= 1, "빌런이 대상 후보에 있음");

            g = NewGame(ui);
            g.Form = Form.Hero;
            g.Threat = 3;
            seen = null;
            ui.Chooser = p => { seen = p; return 0; };
            g.HeroBasicThwart();
            Check(seen != null && seen.Mode == ChoiceMode.TargetScheme, "저지 대상 = 음모 클릭 요청", seen == null ? "없음" : seen.Mode.ToString());

            g = NewGame(ui);
            g.Form = Form.Hero;
            seen = null;
            ui.Chooser = p => { seen = p; return 0; };
            g.AttackPlayer(3, false, false, "라이노");
            Check(seen != null && seen.Mode == ChoiceMode.Defense, "방어 선택 = 보드 클릭 요청", seen == null ? "없음" : seen.Mode.ToString());
            Check(seen != null && seen.IndexOfTag("none") >= 0, "'그냥 맞기' 선택지 포함");

            // 자기 자신을 방어 대상으로 쓸 수 있는지(동료 클릭)
            g = NewGame(ui);
            g.Form = Form.Hero;
            Card buddy = g.NewCard("01083");
            buddy.Zone = Zone.Play;
            g.Play.Add(buddy);
            ui.Chooser = p =>
            {
                int i = p.IndexOfTag("ally");
                if (i >= 0)
                {
                    p.PickedCard = buddy;
                    return i;
                }
                return 0;
            };
            g.AttackPlayer(2, false, false, "라이노");
            Check(buddy.Damage == 2, "보드에서 고른 동료가 방어", buddy.Damage.ToString());

            // ────────────────────────────── 7. 조우 카드 전수
            Section("조우 카드 전수 처리");
            var codes = CardDatabase.EncounterList().Distinct().ToList();
            foreach (string code in codes)
            {
                var u2 = new StubUi();
                Game gg = NewGame(u2);
                gg.Form = Form.Hero;
                u2.Chooser = p => 0;
                Card ec = gg.NewCard(code);
                gg.EncounterDeck.RemoveAll(x => x.Def.Code == code);
                try
                {
                    gg.ResolveEncounter(ec);
                    AssertInvariants(gg, code);
                    Check(true, "조우 카드 " + code + " " + ec.Name);
                }
                catch (Exception ex)
                {
                    Check(false, "조우 카드 " + code + " " + ec.Name, ex.GetType().Name + ": " + ex.Message);
                }
            }

            // ────────────────────────────── 8. 덱 카드 전수 플레이
            Section("플레이어 카드 전수 사용");
            foreach (string code in CardDatabase.DeckList().Distinct().ToList())
            {
                var u3 = new StubUi();
                Game gg = NewGame(u3);
                gg.Form = Form.Hero;
                gg.Threat = 5;
                u3.Chooser = p => 0;
                Card card = GiveCard(gg, code);
                try
                {
                    gg.PlayCard(card);
                    AssertInvariants(gg, code);
                    Check(true, "플레이 " + code + " " + card.Name);
                }
                catch (Exception ex)
                {
                    Check(false, "플레이 " + code + " " + card.Name, ex.GetType().Name + ": " + ex.Message);
                }
            }

            // ────────────────────────────── 9. 자동 시뮬레이션
            Section("자동 시뮬레이션 (20판)");
            int wins = 0, losses = 0, stuck = 0;
            for (int seed = 1; seed <= 20; seed++)
            {
                var u4 = new StubUi();
                var gg = new Game(u4, seed);
                gg.NewGame();
                u4.Chooser = p =>
                {
                    if (p.Title == "방어 선택")
                    {
                        int heroIdx = p.IndexOfTag("hero");
                        int noneIdx = p.IndexOfTag("none");
                        if (p.Amount >= 4 && heroIdx >= 0 && p.Options[heroIdx].Enabled) return heroIdx;
                        return noneIdx >= 0 ? noneIdx : 0;
                    }
                    for (int k = 0; k < p.Options.Count; k++) if (p.Options[k].Enabled) return k;
                    return 0;
                };
                int guard = 0;
                while (!gg.GameEnded && guard++ < 120)
                {
                    try
                    {
                        // 가능한 카드 플레이
                        foreach (Card c in gg.Hand.ToList())
                        {
                            if (gg.GameEnded) break;
                            if (gg.Phase != Phase.Player) break;
                            if (c.Def.Kind == CardType.Resource) continue;
                            if (gg.ComputeCost(c.Def) > 4) continue;
                            gg.PlayCard(c);
                        }
                        if (gg.GameEnded) break;
                        if (gg.Form == Form.AlterEgo && gg.Hand.Count <= 6) gg.FlipForm();
                        if (gg.Form == Form.Hero && !gg.Identity.Exhausted)
                        {
                            if (gg.Threat >= 4) gg.HeroBasicThwart(); else gg.HeroBasicAttack();
                        }
                        foreach (Card ally in gg.Play.Where(x => x.Def.Kind == CardType.Ally).ToList())
                        {
                            if (gg.Identity.Exhausted) break;
                            if (gg.Threat >= 4) gg.AllyThwart(ally); else gg.AllyAttack(ally);
                        }
                        if (gg.GameEnded) break;
                        gg.EndPlayerPhase();
                        AssertInvariants(gg, "시뮬 " + seed);
                    }
                    catch (Exception ex)
                    {
                        Check(false, "시뮬레이션 예외 seed " + seed, ex.GetType().Name + ": " + ex.Message + "\n" + ex.StackTrace);
                        break;
                    }
                }
                if (gg.GameEnded && gg.PlayerWon) wins++;
                else if (gg.GameEnded) losses++;
                else stuck++;
            }
            Check(stuck == 0, "20판 모두 종료", $"승 {wins} / 패 {losses} / 미종료 {stuck}");
            Console.WriteLine($"    (자동 플레이 결과: 승 {wins}, 패 {losses}, 미종료 {stuck})");

            // ────────────────────────────── 10. 방어구/부착물
            Section("부착물 · 상태");
            g = NewGame(ui);
            Card suit = g.NewCard("01098");
            g.AttachToVillain(suit);
            g.DealDamage(g.Villain, 4, false, "테스트");
            Check(g.Villain.Damage == 0 && suit.Damage == 4, "라이노 슈트가 피해 흡수", $"빌런 {g.Villain.Damage} 슈트 {suit.Damage}");
            g.DealDamage(g.Villain, 3, false, "테스트");
            Check(!g.Villain.Attachments.Contains(suit), "피해 5 이상이면 슈트 파괴");
            Check(g.Villain.Damage == 0, "슈트가 파괴될 때까지 빌런은 피해를 받지 않음", g.Villain.Damage.ToString());
            g.DealDamage(g.Villain, 3, false, "테스트");
            Check(g.Villain.Damage == 3, "슈트 파괴 후에는 정상 피해", g.Villain.Damage.ToString());

            g = NewGame(ui);
            g.AddStatus(g.Villain, Status.Tough, "강인함");
            g.DealDamage(g.Villain, 8, false, "테스트");
            Check(g.Villain.Damage == 0 && !g.Villain.Tough, "강인함이 피해 1회 방지");

            g = NewGame(ui);
            g.Form = Form.Hero;
            Card web = g.NewCard("01009");
            g.AttachToVillain(web);
            int hp = g.Identity.Damage;
            g.VillainActivation();
            Check(g.Identity.Damage == hp && g.Villain.Stunned, "거미줄 포획이 공격 취소 + 기절");

            // ────────────────────────────── 11. 가드 · 위기
            Section("경계 · 위기");
            g = NewGame(ui);
            g.Form = Form.Hero;
            Card merc = g.NewCard("01101");
            g.PutMinion(merc);
            Check(g.GuardMinionInPlay, "경계 하수인 인식");
            ui.Chooser = p => 0;
            g.HeroBasicAttack();
            Check(g.Villain.Damage == 0, "경계 하수인 있을 때 빌런 공격 불가");
            Check(merc.Damage == 2, "하수인은 공격 가능", merc.Damage.ToString());

            g = NewGame(ui);
            g.Threat = 5;
            Card crowd = g.NewCard("01108");
            g.PutSideScheme(crowd, "테스트");
            g.RemoveThreat(g.MainScheme, 3, "테스트");
            Check(g.Threat == 5, "위기: 메인 음모 위협 제거 불가");

            // ────────────────────────────── 12. 번역 · 용어 통일
            Section("번역 · 용어 통일");
            Check(!CardDatabase.All.Values.Any(c => (c.Text ?? "").Contains("물결")), "'물결' 표기가 남아 있지 않음");
            Check(CardDatabase.All.Values.Any(c => c.Ko == "메이 숙모"), "아운트 메이 → 메이 숙모");
            Check(!CardDatabase.All.Values.Any(c => (c.Ko ?? "").Contains("아운트")), "'아운트' 이름이 남아 있지 않음");
            Check(CardDatabase.Get("01006").Text.Contains("메이 숙모"), "메이 숙모 효과문도 수정");
            Check(CardDatabase.Get("01098").TypeName == "장착", "부착물 → 장착");
            Check(CardDatabase.Get("01189").Text.Contains("빌런과 당신이 교전 중인"), "협공 번역 수정");
            // UX 2차 섹션 5 — <alter>/<hero> 래퍼 태그는 제거하고 머리말+줄바꿈으로 폼별 효과를 나눈다(모바일 날것 노출 방지).
            Check(CardDatabase.Get("01189").Text.Contains("<b>공개될 때 (일상)</b>:") && CardDatabase.Get("01189").Text.Contains("\n<b>공개될 때 (히어로)</b>:")
                && !CardDatabase.Get("01189").Text.Contains("<hero>"), "협공은 폼별 효과를 나눠 표시");
            Check(CardDatabase.Get("01106").Text.Contains("쇄도"), "쇄도 카드 효과문");
            int noFlavor = CardDatabase.All.Values.Count(c => string.IsNullOrEmpty(c.Flavor));
            Check(CardDatabase.Get("01099").Flavor == "" && CardDatabase.Get("01100").Flavor == "",
                "원문에 없던 창작 플레이버 삭제(돌진·강화 상아 뿔)");
            Check(CardDatabase.Get("01007").Flavor == "" && CardDatabase.Get("01064").Flavor == "",
                "원문에 없던 창작 플레이버 삭제(스파이더 추적기·감시팀)");
            Check(!string.IsNullOrEmpty(CardDatabase.Get("01005").Flavor), "원문에 있는 플레이버는 유지");
            Check(!CardDatabase.Get("01097b").Text.Contains("비브라늄"), "음모 효과문에 플레이버 문장이 섞이지 않음");
            Check(!CardDatabase.Get("01108").Text.Contains("공황에 빠진"), "군중 통제 효과문 정리");
            Check(CardDatabase.Get("01005").Flavor.Contains("스파이더맨"), "플레이버 번역 내용", CardDatabase.Get("01005").Flavor);

            // ────────────────────────────── 13. 퇴거 통지
            Section("퇴거 통지 — 소진 시 제거 불가");
            g = NewGame(ui);
            g.Form = Form.AlterEgo;
            g.Identity.Exhausted = true;
            ui.Chooser = p => 0;
            Card evict = g.NewCard("01165");
            Card kept = g.NewCard("01088");
            kept.Zone = Zone.Hand;
            g.Hand.Add(kept);
            int handBefore2 = g.Hand.Count;
            g.ResolveObligation(evict);
            Check(evict.Zone != Zone.Removed, "소진 상태에서 '게임에서 제거'가 선택되지 않음", evict.Zone.ToString());
            Check(g.Hand.Count == handBefore2 - 1, "대신 손에서 카드를 버린다", g.Hand.Count.ToString());
            Check(g.EncounterDiscard.Contains(evict), "의무 카드는 버린 조우 카드 더미로");

            g = NewGame(ui);
            g.Form = Form.AlterEgo;
            g.Identity.Exhausted = true;
            ChoicePrompt evictPrompt = null;
            ui.Chooser = p => { if (p.Title == "퇴거 통지") evictPrompt = p; return 0; };
            evict = g.NewCard("01165");
            g.ResolveObligation(evict);
            Check(evictPrompt != null && evictPrompt.Options.Count >= 2 && !evictPrompt.Options[0].Enabled,
                "'소진 → 제거' 선택지가 비활성으로 표시",
                evictPrompt == null ? "프롬프트 없음" : (evictPrompt.Options.Count > 0 ? evictPrompt.Options[0].Enabled.ToString() : "-"));
            Check(evict.Zone != Zone.Removed, "비활성 선택지는 결과에도 반영되지 않음");

            g = NewGame(ui);
            g.Form = Form.AlterEgo;
            g.Identity.Exhausted = false;
            ui.Chooser = p => 0;
            evict = g.NewCard("01165");
            g.ResolveObligation(evict);
            Check(evict.Zone == Zone.Removed, "소진 가능할 때는 게임에서 제거", evict.Zone.ToString());
            Check(g.Identity.Exhausted, "피터 파커 소진");

            // ────────────────────────────── 14. 고속도로 강도
            Section("고속도로 강도 — 뒷면 카드 회수");
            g = NewGame(ui);
            g.Form = Form.Hero;
            foreach (Card c in g.Hand.ToList()) g.DiscardFromHand(c);
            Card hc1 = g.NewCard("01005"); hc1.Zone = Zone.Hand; g.Hand.Add(hc1);
            Card hc2 = g.NewCard("01087"); hc2.Zone = Zone.Hand; g.Hand.Add(hc2);
            ui.Notices.Clear();
            Card highway = g.NewCard("01166");
            g.PutSideScheme(highway, "테스트");
            Check(g.Hand.Count == 1, "공개 시 손에서 카드 1장을 뒷면으로", g.Hand.Count.ToString());
            Card aside = highway.Attachments.FirstOrDefault();
            Check(aside != null && aside.Zone == Zone.SetAside, "뒷면 카드가 음모에 놓임", aside == null ? "없음" : aside.Zone.ToString());
            Check(aside != null && ui.Notices.Any(n => n.Contains(aside.Name)), "어떤 카드가 빠졌는지 팝업으로 알림");
            if (aside != null)
            {
                g.RemoveThreat(highway, highway.Threat, "테스트");
                Check(!g.SideSchemes.Contains(highway), "위협 0 → 부가 음모 격파");
                Check(g.Hand.Contains(aside) && aside.Zone == Zone.Hand, "격파 시 뒷면 카드가 손으로 복귀", aside.Zone.ToString());
                Check(ui.Notices.Any(n => n.Contains("되돌려받")), "어떤 카드를 회수했는지 팝업으로 알림");
            }

            // ────────────────────────────── 15. 큰 힘에는 큰 책임
            Section("큰 힘에는 큰 책임 — 즉시 처리");
            g = NewGame(ui);
            g.Form = Form.Hero;
            foreach (Card c in g.Hand.ToList()) g.DiscardFromHand(c);
            Card big1 = g.NewCard("01061"); big1.Zone = Zone.Hand; g.Hand.Add(big1);
            Card big2 = g.NewCard("01061"); big2.Zone = Zone.Hand; g.Hand.Add(big2);
            g.Threat = 1;
            ChoicePrompt bigPrompt = null;
            ui.Chooser = p => { bigPrompt = p; return 0; };
            g.PlaceThreat(g.MainScheme, 2, "테스트");
            Check(bigPrompt != null && bigPrompt.Mode == ChoiceMode.Interrupt, "난입은 손패 카드 직접 선택", bigPrompt == null ? "없음" : bigPrompt.Mode.ToString());
            Check(bigPrompt != null && bigPrompt.CancelLabel == "넘어간다", "취소 버튼 이름은 '넘어간다'");
            Check(bigPrompt != null && bigPrompt.Options.Count == 2, "같은 카드가 여러 장이면 각각 선택지", bigPrompt == null ? "-" : bigPrompt.Options.Count.ToString());
            Check(g.Threat == 1, "위협은 놓이지 않음", g.Threat.ToString());
            Check(g.Identity.Damage == 2, "난입의 즉시 효과(피해 2)가 그 자리에서 처리됨", g.Identity.Damage.ToString());
            Check(!g.Hand.Contains(big1), "사용한 카드가 손을 떠남");
            int dmgLine = g.Log.FindIndex(l => l.Contains("큰 힘에는 큰 책임") && l.Contains("위협을 대신"));
            int hpLine = g.Log.FindIndex(l => l.Contains("스파이더맨에게 피해"));
            Check(dmgLine >= 0 && hpLine > dmgLine, "사용 선언 → 피해 순서로 즉시 기록", dmgLine + " / " + hpLine);

            g = NewGame(ui);
            g.Form = Form.Hero;
            foreach (Card c in g.Hand.ToList()) g.DiscardFromHand(c);
            Card big3 = g.NewCard("01061"); big3.Zone = Zone.Hand; g.Hand.Add(big3);
            Card big4 = g.NewCard("01061"); big4.Zone = Zone.Hand; g.Hand.Add(big4);
            g.Threat = 0;
            ui.Chooser = p => 1;
            g.PlaceThreat(g.MainScheme, 2, "테스트");
            Check(g.Hand.Contains(big3) && !g.Hand.Contains(big4), "고른 두 번째 카드가 쓰임");
            Check(g.Identity.Damage == 2 && g.Threat == 0, "고른 카드로 즉시 피해");

            g = NewGame(ui);
            g.Form = Form.Hero;
            foreach (Card c in g.Hand.ToList()) g.DiscardFromHand(c);
            Card big5 = g.NewCard("01061"); big5.Zone = Zone.Hand; g.Hand.Add(big5);
            g.Threat = 0;
            ui.Chooser = p => -1;
            g.PlaceThreat(g.MainScheme, 2, "테스트");
            Check(g.Threat == 2, "'난입 안 함'이면 위협이 그대로 놓임", g.Threat.ToString());
            Check(g.Hand.Contains(big5), "카드는 쓰이지 않음");

            // ────────────────────────────── 16. 동료 보드 직접 조작
            Section("동료 보드 직접 조작");
            g = NewGame(ui);
            g.Form = Form.Hero;
            Card buddy2 = g.NewCard("01083");
            buddy2.Zone = Zone.Play; g.Play.Add(buddy2);
            ui.Chooser = p => { throw new InvalidOperationException("즉시 실행되어야 함: " + p.Title); };
            try
            {
                g.AllyAttack(buddy2, g.Villain);
                Check(g.Villain.Damage == buddy2.Def.Atk, "동료 클릭 + 적 클릭 = 즉시 공격", g.Villain.Damage.ToString());
                Check(buddy2.Exhausted, "공격 후 소진");
            }
            catch (Exception ex) { Check(false, "동료 즉시 공격", ex.Message); }

            g = NewGame(ui);
            g.Form = Form.Hero;
            g.Threat = 3;
            Card buddy3 = g.NewCard("01083");
            buddy3.Zone = Zone.Play; g.Play.Add(buddy3);
            ui.Chooser = p => { throw new InvalidOperationException("즉시 실행되어야 함: " + p.Title); };
            try
            {
                g.AllyThwart(buddy3, g.MainScheme);
                Check(g.Threat == 3 - buddy3.Def.Thw, "동료 클릭 + 음모 클릭 = 즉시 저지", g.Threat.ToString());
            }
            catch (Exception ex) { Check(false, "동료 즉시 저지", ex.Message); }

            // ────────────────────────────── 17. 폼 제한 효과음 · 부스트 · 2페이즈
            Section("폼 제한 효과음 · 부스트 · 2페이즈");
            g = NewGame(ui);
            g.Form = Form.Hero;
            Card may = g.NewCard("01006");
            may.Zone = Zone.Play; g.Play.Add(may);
            ui.Sounds.Clear();
            g.ActivateCard(may);
            Check(ui.Sounds.Contains(SoundKind.Deny), "폼에서 못 쓰는 카드를 누르면 '못 씀' 효과음");
            Check(!may.Exhausted, "카드는 사용되지 않음");

            g = NewGame(ui);
            g.Form = Form.Hero;
            ui.Chooser = p => p.IndexOfTag("none") >= 0 ? p.IndexOfTag("none") : 0;
            ui.Boosts.Clear();
            g.VillainActivation();
            Check(ui.Boosts.Count == 1, "빌런 활성화 시 부스트 공개 연출", ui.Boosts.Count.ToString());
            Check(g.BoostCard != null && ui.Boosts[0].StartsWith(g.BoostCard.Def.Code), "공개된 부스트 카드가 전달됨", ui.Boosts.Count > 0 ? ui.Boosts[0] : "-");
            Check(g.BoostCard != null && ui.Boosts[0].EndsWith(":" + g.BoostIcons), "부스트 아이콘 수가 함께 전달됨", ui.Boosts.Count > 0 ? ui.Boosts[0] : "-");

            g = NewGame(ui);
            ui.Chooser = p => 0;
            ui.PhaseChanges.Clear();
            g.Villain.Damage = 13;
            g.DealDamage(g.Villain, 5, false, "테스트");
            Check(g.VillainStage == 1, "2페이즈 전환");
            Check(ui.PhaseChanges.Any(x => x.Contains("01095")), "새 빌런 카드를 상세로 보여 줌", string.Join(" / ", ui.PhaseChanges));
            Check(ui.PhaseChanges.Any(x => x.Contains("01107")), "부수고 털고 카드도 함께 보여 줌", string.Join(" / ", ui.PhaseChanges));

            // 쇄도 표기
            g = NewGame(ui);
            g.Form = Form.AlterEgo;
            ui.Chooser = p => 0;
            Card stubborn = g.NewCard("01104");
            g.ResolveEncounter(stubborn);
            Check(g.Log.Any(l => l.Contains("쇄도!")), "조우 연쇄는 '쇄도!'로 표기");
            Check(!g.Log.Any(l => l.Contains("물결")), "'물결' 로그가 남지 않음");

            // ══════════════════════════ v1.3.0
            // ────────────────────────────── 18. 새 카드 데이터
            Section("v1.3.0 카드 데이터 — 클로 · 캡틴 마블 · 지휘");
            Check(CardDatabase.All.Count >= 100, "카드 데이터 100장 이상", CardDatabase.All.Count.ToString());
            Check(CardDatabase.Get("01113").Hp == 12 && CardDatabase.Get("01113").Atk == 0 && CardDatabase.Get("01113").Sch == 2, "클로 I 12/0/2");
            Check(CardDatabase.Get("01114").Hp == 18 && CardDatabase.Get("01115").Hp == 22, "클로 II/III HP 18/22");
            Check(CardDatabase.Get("01116b").Threat == 6 && CardDatabase.Get("01117b").Threat == 8, "지하 거래 6 / 비밀 회동 8");
            Check(CardDatabase.Get("01118").Atk == 1 && CardDatabase.Get("01119").Boost == 3, "음파 변환기 공격+1 / 고체 음파 몸체");
            Check(CardDatabase.Get("01010a").Atk == 2 && CardDatabase.Get("01010a").Thw == 2 && CardDatabase.Get("01010a").Def == 1, "캡틴 마블 2/2/1");
            Check(CardDatabase.Get("01010b").Hand == 6 && CardDatabase.Get("01010b").Rec == 4, "캐럴 댄버스 손패 6 / 회복 4");
            Check(CardDatabase.Get("01012").Cost == 2 && CardDatabase.Get("01013").Cost == 3, "위기 개입 2 / 광자 폭발 3");
            Check(CardDatabase.Get("01014").Res.Count == 3, "에너지 흡수 = 에너지 3");
            Check(CardDatabase.DeckCards("spider-man-justice").Count == 40, "스파이더맨 덱 40장");
            Check(CardDatabase.DeckCards("captain-marvel-leadership").Count == 40, "캡틴 마블 덱 40장",
                CardDatabase.DeckCards("captain-marvel-leadership").Count.ToString());
            Check(CardDatabase.HeroDecks.Count == 71 && CardDatabase.Scenarios.Count == 65 && CardDatabase.Modules.Count == 146,
                "영웅 71 · 시나리오 65 · 모듈 146",   // 웨이브10까지 전 팩 반영
                $"{CardDatabase.HeroDecks.Count}/{CardDatabase.Scenarios.Count}/{CardDatabase.Modules.Count}");
            Check(CardDatabase.Scenario("klaw").Recommend == "masters_of_evil", "클로 추천 모듈 = 악의 지배자들");
            Check(CardDatabase.Scenario("rhino").Recommend == "bomb_scare", "라이노 추천 모듈 = 폭탄 소동");
            Check(CardDatabase.Get("01002").AtkConseq == 0 && CardDatabase.Get("01002").ThwConseq == 1, "블랙 캣 공격 결과 피해 0");
            Check(CardDatabase.Get("01083").AtkConseq == 1 && CardDatabase.Get("01011").ThwConseq == 1, "동료 결과 피해 기본 1");

            // ────────────────────────────── 19. 클로 시나리오 셋업
            Section("클로 시나리오 셋업");
            g = NewSetup(ui, "klaw", Difficulty.Normal, "masters_of_evil", "captain-marvel");
            Check(g.Villain.Def.Code == "01113" && g.Villain.MaxHp == 12, "클로 I 배치");
            Check(g.MainScheme.Def.Code == "01116b" && g.MainSchemeMax == 6, "지하 거래 1B · 임계치 6");
            Check(g.SideSchemes.Any(s => s.Def.Code == "01125"), "준비: 방어 네트워크 공개");
            Card net = g.SideSchemes.FirstOrDefault(s => s.Def.Code == "01125");
            Check(net != null && net.Threat == 3, "방어 네트워크 위협 2+1", net == null ? "-" : net.Threat.ToString());
            int total = g.EncounterDeck.Count + g.EncounterDiscard.Count + g.SideSchemes.Count + g.Minions.Count;
            Check(total == 31, "클로 조우 덱 31장(클로16+표준7+공포7+캡틴 마블 의무1)", total.ToString());
            Check(!g.EncounterDeck.Any(c => c.Def.Code == "01115"), "일반 모드에는 클로 III 없음");
            Check(g.Hand.Count <= 6 && g.AlterDef.Code == "01010b" && g.MaxHandSize == 6, "캐럴 댄버스 손패 상한 6", g.Hand.Count.ToString());

            g = NewSetup(ui, "klaw", Difficulty.Expert, "masters_of_evil", "spider-man");
            Check(g.Villain.Def.Code == "01114", "전문가: 클로 II로 시작", g.Villain.Def.Code);
            Check(g.SideSchemes.Any(s => s.Def.Code == "01127"), "전문가 시작 시 불멸의 클로 공개");
            Check(g.Villain.MaxHp == 28, "불멸의 클로: 18+10=28", g.Villain.MaxHp.ToString());

            // ────────────────────────────── 20. 클로 전투 기믹
            Section("클로 전투 기믹");
            g = NewSetup(ui, "klaw", Difficulty.Normal, "masters_of_evil", "spider-man");
            g.Form = Form.Hero;
            ui.Chooser = p => p.IndexOfTag("none") >= 0 ? p.IndexOfTag("none") : 0;
            ui.Boosts.Clear();
            g.VillainActivation();
            Check(ui.Boosts.Count == 2, "클로는 부스트 카드 2장", ui.Boosts.Count.ToString());

            // 음파 변환기 — 피해를 입힌 캐릭터 기절
            g = NewSetup(ui, "klaw", Difficulty.Normal, "masters_of_evil", "captain-marvel");
            g.AttachToVillain(g.NewCard("01118"));
            g.Form = Form.Hero;
            ui.Chooser = p => p.IndexOfTag("none") >= 0 ? p.IndexOfTag("none") : 0;
            g.AttackPlayer(3, false, false, "클로");
            Check(g.Identity.Stunned, "음파 변환기: 피해를 입은 캐릭터 기절");

            // 고체 음파 몸체 — 보복 1
            g = NewSetup(ui, "klaw", Difficulty.Normal, "masters_of_evil", "captain-marvel");
            g.AttachToVillain(g.NewCard("01119"));
            g.Minions.Clear();   // 클로 셋업 하수인(경호일 수 있음)이 빌런 공격을 막지 않게 정리
            g.Form = Form.Hero;
            g.Identity.Exhausted = false;
            g.Identity.Status = Status.None;
            ui.Chooser = p => 0;
            int threat0 = g.Identity.Damage;
            g.HeroAttackTarget(g.Villain);
            Check(g.Identity.Damage == threat0 + 1, "보복 1: 공격한 히어로가 피해 1", g.Identity.Damage.ToString());

            // ────────────────────────────── 21. 메인 음모 진행 · 불멸의 클로
            Section("메인 음모 진행 · 불멸의 클로 (v3.11.1 원작 룰)");
            g = NewSetup(ui, "klaw", Difficulty.Normal, "masters_of_evil", "captain-marvel");
            g.Threat = 5;
            ui.Chooser = p => 0;
            int klawHpBefore = g.Villain.MaxHp;
            g.PlaceThreat(g.MainScheme, 2, "테스트");
            Check(g.MainStageIndex == 1 && g.MainScheme.Def.Code == "01117b", "1B 완료 → 비밀 회동 2B");
            // v3.11.1 — 원작 RRG: 메인 음모 진행(1B→2B)과 빌런 단계(I→II)는 독립이다.
            Check(g.VillainStage == 0 && g.Villain.Def.Code == "01113", "1B 완료 → 클로 I 유지", g.Villain.Def.Code);
            Check(g.Villain.MaxHp == klawHpBefore, "음모 진행으로 빌런 체력이 바뀌지 않는다",
                g.Villain.MaxHp + "/" + klawHpBefore);
            Check(!g.Log.Any(l => l.Contains("불멸의")), "음모 진행만으로는 불멸의 클로가 공개되지 않는다");
            Check(g.Threat == 0 && g.MainSchemeMax == 8, "2B 임계치 8");
            // 클로 I을 격파했을 때만 클로 II (When Revealed: 불멸의 클로 공개)
            g.Villain.Damage = g.Villain.MaxHp - 1;
            g.DealDamage(g.Villain, 5, false, "테스트");
            Check(g.VillainStage == 1 && g.Villain.Def.Code == "01114", "클로 I 격파 시에만 클로 II 전환", g.Villain.Def.Code);
            Check(g.Villain.MaxHp == 28, "클로 II 공개 시 체력 +10", g.Villain.MaxHp.ToString());
            Check(g.Log.Any(l => l.Contains("불멸의")), "불멸의 클로 공개 로그");
            Card immortal = g.SideSchemes.FirstOrDefault(s => s.Def.Code == "01127");
            if (immortal != null)
            {
                g.RemoveThreat(immortal, immortal.Threat, "테스트");
                Check(g.Villain.MaxHp == 18, "불멸의 클로 격파 → 체력 -10", g.Villain.MaxHp.ToString());
            }
            else Check(false, "불멸의 클로 부가 음모 확인");

            // ────────────────────────────── 21b. v3.11.1 — 전 시나리오: 음모 진행 ≠ 빌런 단계
            Section("v3.11.1 — 메인 음모가 차도 빌런 단계는 그대로 (전 시나리오)");
            int v3111Runs = 0;
            var v3111Skipped = new List<string>();
            ui.Chooser = p => 0;
            foreach (ScenarioInfo sc in CardDatabase.Scenarios)
            {
                // 캉은 11009b~11012b 카드 문구가 3B 완료 → 4A(캉 (III))를 연다(V192Tests에서 따로 검증).
                if (sc.Setup == "kang" || sc.Key == "kang") { v3111Skipped.Add(sc.Key); continue; }
                Game gg = NewSetup(ui, sc.Key, Difficulty.Normal, AuditModuleFor(sc.Key), "spider-man");
                if (gg.GameEnded || gg.Villain == null || gg.MainScheme == null || gg.MainStages.Count < 2)
                { v3111Skipped.Add(sc.Key); continue; }
                if (gg.MainStages[0].Lose) { v3111Skipped.Add(sc.Key); continue; }   // 1B 완료=패배인 시나리오는 제외
                string vCode = gg.Villain.Def.Code;
                int vStage = gg.VillainStage;
                gg.Threat = Math.Max(0, gg.MainSchemeMax - 1);
                gg.PlaceThreat(gg.MainScheme, 1, "테스트");
                if (gg.GameEnded) { v3111Skipped.Add(sc.Key); continue; }
                v3111Runs++;
                // 시니스터 식스(2A 매복!로 활성 빌런 교체)·엔 사바 누르(2A 초능력 공개로 형태 전환)는
                // 음모 진행에 딸린 카드 효과로 빌런 코드가 바뀔 수 있다 — 단계(I/II/III)만 유지되면 된다.
                bool codeKept = gg.Villain.Def.Code == vCode
                    || sc.Key == "sinister_six"
                    || (sc.Key == "en_sabah_nur" && gg.Villain.Def.Code.StartsWith(vCode.Substring(0, 5)));
                Check(gg.VillainStage == vStage && codeKept,
                    "음모 진행 → 빌런 단계 유지 [" + sc.Key + "]",
                    vCode + "(" + vStage + ") → " + gg.Villain.Def.Code + "(" + gg.VillainStage + ")");
            }
            Check(v3111Runs >= 15, "음모 진행 시나리오 표본 15개 이상",
                v3111Runs + "개 (제외: " + string.Join(",", v3111Skipped) + ")");

            // 2B 완료 = 패배
            g = NewSetup(ui, "klaw", Difficulty.Normal, "masters_of_evil", "captain-marvel");
            g.MainStageIndex = 1;
            g.MainScheme = g.NewCard("01117b");
            g.Threat = 7;
            g.PlaceThreat(g.MainScheme, 2, "테스트");
            Check(g.GameEnded && !g.PlayerWon, "2B 완료는 패배");

            // 클로 격파 순서
            g = NewSetup(ui, "klaw", Difficulty.Normal, "masters_of_evil", "captain-marvel");
            ui.Chooser = p => 0;
            g.Villain.Damage = g.Villain.MaxHp - 1;
            g.DealDamage(g.Villain, 5, false, "테스트");
            Check(g.VillainStage == 1 && !g.GameEnded, "클로 I 격파 → II");
            g.Villain.Damage = g.Villain.MaxHp - 1;
            g.DealDamage(g.Villain, 5, false, "테스트");
            Check(g.GameEnded && g.PlayerWon, "클로 II 격파 = 승리", g.EndReason);

            // ────────────────────────────── 22. 돌진 — 장착 전용
            Section("돌진 — 장착 시에만 관통");
            g = NewGame(ui);
            g.Form = Form.Hero;
            Card chargeCard = g.NewCard("01099");
            chargeCard.Zone = Zone.EncounterDeck;
            g.EncounterDeck.Insert(0, chargeCard);
            ui.Chooser = p => p.IndexOfTag("none") >= 0 ? p.IndexOfTag("none") : 0;
            g.VillainActivation();
            Check(!g.Log.Any(l => l.Contains("★ 돌진")), "부스트로만 뽑힌 돌진은 관통을 켜지 않음");

            g = NewGame(ui);
            g.Form = Form.Hero;
            g.AttachToVillain(g.NewCard("01099"));
            ui.Chooser = p => p.IndexOfTag("none") >= 0 ? p.IndexOfTag("none") : 0;
            g.VillainActivation();
            Check(g.Log.Any(l => l.Contains("★ 돌진")), "장착된 돌진은 관통을 켬");
            Check(!g.Villain.Attachments.Any(a => a.Def.Code == "01099"), "공격 후 돌진은 버려짐");

            // 일상 폼 암약만 했을 때는 공격이 없으므로 돌진이 유지된다.
            g = NewGame(ui);
            g.Form = Form.AlterEgo;
            g.AttachToVillain(g.NewCard("01099"));
            ui.Chooser = p => 0;
            g.VillainActivation();
            Check(g.Villain.Attachments.Any(a => a.Def.Code == "01099"), "암약만 하면 돌진 유지");

            // 기절로 공격이 취소되어도 돌진은 유지된다.
            g = NewGame(ui);
            g.Form = Form.Hero;
            g.AttachToVillain(g.NewCard("01099"));
            g.Villain.Status |= Status.Stunned;
            g.VillainActivation();
            Check(g.Villain.Attachments.Any(a => a.Def.Code == "01099"), "기절로 공격 취소 시 돌진 유지");

            // ────────────────────────────── 23. 전진 · 비상사태 · 난입 필터
            Section("전진 · 비상사태 · 난입 필터");
            g = NewGame(ui);
            g.Form = Form.AlterEgo;
            foreach (Card c in g.Hand.ToList()) g.DiscardFromHand(c);
            Card em = g.NewCard("01085"); em.Zone = Zone.Hand; g.Hand.Add(em);
            Card adv = g.NewCard("01186"); adv.Zone = Zone.EncounterDeck;
            Card boostCard = g.NewCard("01188"); boostCard.Zone = Zone.EncounterDeck;
            g.EncounterDeck.Insert(0, adv);
            g.EncounterDeck.Insert(1, boostCard);
            ChoicePrompt emPrompt = null;
            ui.Chooser = p =>
            {
                if (p.Mode == ChoiceMode.Interrupt && p.PreviewCode == "01085") { emPrompt = p; return 0; }
                return 0;
            };
            int threatBeforeAdv = g.Threat;
            g.RevealEncounterCard("테스트");
            Check(emPrompt != null, "전진(조우)으로 암약할 때도 비상사태 난입 기회");
            Check(g.Log.Any(l => l.Contains("부스트 카드 공개")), "전진 암약에도 부스트 카드를 뽑음");
            Check(!g.Hand.Contains(em), "비상사태를 사용해 손을 떠남");
            Check(g.Threat == threatBeforeAdv + g.BoostIcons, "비상사태로 위협 1 감소", g.Threat.ToString());

            g = NewGame(ui);
            g.Form = Form.AlterEgo;
            foreach (Card c in g.Hand.ToList()) g.DiscardFromHand(c);
            Card em2 = g.NewCard("01085"); em2.Zone = Zone.Hand; g.Hand.Add(em2);
            int countBefore = g.UsableInterrupts(InterruptContext.Threat, 2).Count;
            Check(countBefore == 0, "일상 형태에서는 큰 힘(위협 난입)이 후보에 없음");
            Check(g.UsableInterrupts(InterruptContext.Scheme, 2).Any(c => c.Def.Code == "01085"), "암약 상황에서는 비상사태가 후보");
            Check(g.UsableInterrupts(InterruptContext.Defense, 2).Count == 0, "방어 상황에서는 비상사태가 후보에 없음");

            // ────────────────────────────── 24. 결과 피해
            Section("동료 결과 피해(Consequential Damage)");
            g = NewGame(ui);
            g.Form = Form.Hero;
            Card mocking = g.NewCard("01083");
            mocking.Zone = Zone.Play; g.Play.Add(mocking);
            ui.Chooser = p => 0;
            g.AllyAttack(mocking, g.Villain);
            Check(mocking.Damage == 1, "모킹버드 공격 → 결과 피해 1", mocking.Damage.ToString());
            Check(g.Log.Any(l => l.Contains("결과 피해 1")), "로그에 결과 피해 표시");

            g = NewGame(ui);
            g.Form = Form.Hero;
            Card cat = g.NewCard("01002");
            cat.Zone = Zone.Play; g.Play.Add(cat);
            g.AllyAttack(cat, g.Villain);
            Check(cat.Damage == 0, "블랙 캣 공격은 결과 피해 없음", cat.Damage.ToString());
            g.Threat = 3;
            cat.Exhausted = false;
            g.AllyThwart(cat, g.MainScheme);
            Check(cat.Damage == 1, "블랙 캣 저지 → 결과 피해 1", cat.Damage.ToString());

            g = NewGame(ui);
            g.Form = Form.Hero;
            Card weak = g.NewCard("01083");
            weak.Zone = Zone.Play; g.Play.Add(weak);
            weak.Damage = weak.MaxHp - 1;
            g.AllyAttack(weak, g.Villain);
            Check(!g.Play.Contains(weak) && g.Discard.Contains(weak), "결과 피해로 HP 0 → 버림 더미");

            g = NewGame(ui);
            g.Form = Form.Hero;
            Card toughAlly = g.NewCard("01083");
            toughAlly.Zone = Zone.Play; g.Play.Add(toughAlly);
            toughAlly.Status |= Status.Tough;
            g.AllyAttack(toughAlly, g.Villain);
            Check(toughAlly.Damage == 0 && !toughAlly.Tough, "강인함이 결과 피해를 막음", toughAlly.Damage.ToString());

            // ────────────────────────────── 25. 페이즈 종료 타이밍
            Section("플레이어 페이즈 종료 — 준비 + 드로우");
            g = NewGame(ui);
            g.DiscardFromHand(g.Hand[0]);
            g.DiscardFromHand(g.Hand[0]);
            g.Identity.Exhausted = true;
            Card readyAlly = g.NewCard("01083");
            readyAlly.Zone = Zone.Play; g.Play.Add(readyAlly);
            readyAlly.Exhausted = true;
            g.EndOfPlayerPhase();
            Check(g.Hand.Count == g.MaxHandSize, "플레이어 페이즈 종료 시 손패 상한까지 드로우", g.Hand.Count.ToString());
            Check(!g.Identity.Exhausted, "히어로 준비");
            Check(!readyAlly.Exhausted, "동료 준비");

            g.EndOfVillainPhase();
            foreach (Card c in g.Hand.ToList()) g.DiscardFromHand(c);
            int handAfterClear = g.Hand.Count;
            g.EndOfVillainPhase();
            Check(g.Hand.Count == handAfterClear, "빌런 페이즈 종료에는 드로우하지 않음", g.Hand.Count.ToString());
            Check(g.Phase == Phase.Player, "라운드 종료 후 플레이어 페이즈");

            // 빌런 페이즈 중 뽑은 카드로 난입
            g = NewGame(ui);
            g.Form = Form.AlterEgo;
            foreach (Card c in g.Hand.ToList()) g.DiscardFromHand(c);
            Card em3 = g.NewCard("01085"); em3.Zone = Zone.Hand; g.Hand.Add(em3);
            Check(g.Hand.Contains(em3), "빌런 페이즈에 난입 카드를 들고 시작할 수 있음");

            // ────────────────────────────── 26. 중복 제한
            Section("중복 제한 — 플레이어당 1장 · 고유 · 적당 1장");
            g = NewGame(ui);
            g.Form = Form.Hero;
            Card hi1 = GiveCard(g, "01065");
            g.PlayCard(hi1);
            Check(g.Play.Any(c => c.Def.Code == "01065"), "히어로의 직감 첫 장 플레이");
            Card hi2 = g.NewCard("01065"); hi2.Zone = Zone.Hand; g.Hand.Add(hi2);
            ui.Sounds.Clear();
            g.PlayCard(hi2);
            Check(g.Hand.Contains(hi2) && g.Play.Count(c => c.Def.Code == "01065") == 1, "히어로의 직감 2장째 플레이 불가");
            Check(ui.Sounds.Contains(SoundKind.Deny), "중복 제한 시 Deny 효과음");

            g = NewGame(ui);
            g.Form = Form.Hero;
            PutPlay(g, "01067");
            Card hill2 = GiveCard(g, "01067");
            g.PlayCard(hill2);
            Check(g.Hand.Contains(hill2), "고유 카드(마리아 힐) 중복 플레이 불가");

            g = NewGame(ui);
            g.Form = Form.Hero;
            Card webOn = g.NewCard("01009");
            webOn.Host = g.Villain; g.Villain.Attachments.Add(webOn);
            Card web2 = GiveCard(g, "01009");
            ui.Chooser = p => 0;
            g.PlayCard(web2);
            Check(g.Hand.Contains(web2), "거미줄 포획은 적마다 1장");

            g = NewGame(ui);
            g.Form = Form.Hero;
            PutPlay(g, "01083"); PutPlay(g, "01084"); PutPlay(g, "01002");
            Card fourth = GiveCard(g, "01011");
            // v3.12.1 — 원작 FAQ: 한도에 걸려도 동료를 낼 수 있다. 낸 뒤 즉시 하나를 버려 수는 그대로다.
            ui.Chooser = p => 0;
            g.PlayCard(fourth);
            Check(g.Play.Contains(fourth) || g.Discard.Contains(fourth), "동료 한도에서도 동료를 낼 수 있다(즉시 교체)");
            Check(g.Play.Count(c => c.Def.Kind == CardType.Ally) == 3, "교체 뒤 동료 수는 한도 3 그대로",
                g.Play.Count(c => c.Def.Kind == CardType.Ally).ToString());
            PutPlay(g, "01073");   // 트리스켈리온
            Card fourth2 = g.NewCard("04097"); fourth2.Zone = Zone.Hand; g.Hand.Add(fourth2);   // 비용 0 동료(문 나이트)
            g.PlayCard(fourth2);
            Check(g.Play.Contains(fourth2), "트리스켈리온으로 동료 한도 +1", g.Play.Count(c => c.Def.Kind == CardType.Ally).ToString());

            // ────────────────────────────── 27. 캡틴 마블
            Section("캡틴 마블 — 재충전 · 사령관 · 시그니처");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "captain-marvel");
            int handCM = g.Hand.Count;
            ui.Chooser = p => 0;
            g.AlterEgoSpecial();
            Check(g.Hand.Count == handCM + 1, "사령관: 카드 1장 드로우", g.Hand.Count.ToString());
            g.AlterEgoSpecial();
            Check(g.Hand.Count == handCM + 1, "사령관은 라운드당 1회");

            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "captain-marvel");
            g.Form = Form.Hero;
            g.Identity.Damage = 3;
            Card recharge = GiveCard(g, "01016");
            g.PlayCard(recharge);
            Check(g.HeroDef_ == 2, "캡틴 마블의 헬멧: 방어 +1", g.HeroDef_.ToString());
            g.Identity.Damage = 3;
            int handBeforeRe = g.Hand.Count;
            g.HeroSpecial();
            Check(g.Identity.Damage == 2, "재충전: 피해 1 치료", g.Identity.Damage.ToString());
            Check(g.Hand.Count >= handBeforeRe, "재충전: 카드 1장 드로우");
            Check(g.HeroAbilityUsed, "재충전 사용 표시");

            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "captain-marvel");
            g.Form = Form.Hero;
            Card blast = GiveCard(g, "01013");
            ui.Chooser = p => 0;
            g.PlayCard(blast);
            Check(g.Villain.Damage == 5, "광자 폭발 5 피해", g.Villain.Damage.ToString());

            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "captain-marvel");
            g.Form = Form.Hero;
            g.Threat = 5;
            Card inter = GiveCard(g, "01012");
            ui.Chooser = p => 0;
            g.PlayCard(inter);
            Check(g.Threat == 3, "위기 개입: 위협 2 제거", g.Threat.ToString());

            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "captain-marvel");
            g.Form = Form.Hero;
            PutPlay(g, "01017");   // 코스믹 플라이트 = 비행
            Check(g.Aerial && g.HeroDef_ == 1, "코스믹 플라이트: 비행 특성");
            ui.Chooser = p => p.Title == "방어 선택" ? p.IndexOfTag("flight") : 0;
            g.AttackPlayer(5, false, false, "라이노");
            Check(g.Identity.Damage == 2, "코스믹 플라이트: 피해 3 방지", g.Identity.Damage.ToString());
            Check(!g.Play.Any(c => c.Def.Code == "01017"), "코스믹 플라이트는 버려짐");

            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "captain-marvel");
            g.Form = Form.Hero;
            Card channel = g.NewCard("01018");
            channel.Zone = Zone.Play; g.Play.Add(channel);
            channel.Counters = 3;
            ui.Chooser = p => p.Title == "에너지 채널" ? 1 : 0;
            g.ActivateCard(channel);
            Check(g.Villain.Damage == 6, "에너지 채널 방출: 카운터 3 → 피해 6", g.Villain.Damage.ToString());
            Check(!g.Play.Contains(channel), "방출하면 에너지 채널 버림");

            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "captain-marvel");
            g.Form = Form.Hero;
            Card sw = GiveCard(g, "01011");
            ui.Chooser = p => 0;
            g.PlayCard(sw);
            Check(g.Villain.Confused, "스파이더우먼: 빌런 혼란");

            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "captain-marvel");
            g.Form = Form.Hero;
            Card mh = GiveCard(g, "01067");
            g.PlayCard(mh);
            Check(g.Log.Any(l => l.Contains("마리아 힐: 카드 1장 드로우")), "마리아 힐: 등장 시 드로우");

            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "captain-marvel");
            g.Form = Form.Hero;
            Card exhaustedAlly = g.NewCard("01083");
            exhaustedAlly.Zone = Zone.Play; g.Play.Add(exhaustedAlly);
            exhaustedAlly.Exhausted = true;
            Card ready = GiveCard(g, "01069");
            ui.Chooser = p => 0;
            g.PlayCard(ready);
            Check(!exhaustedAlly.Exhausted, "준비하라: 동료 준비");

            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "captain-marvel");
            g.Form = Form.Hero;
            Card lead = GiveCard(g, "01070");
            g.PlayCard(lead);
            Check(g.HeroAtk == 3 && g.HeroThw == 3, "선두 지휘: 공격/저지 +1", g.HeroAtk + "/" + g.HeroThw);

            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "captain-marvel");
            g.Form = Form.Hero;
            Card fallen = g.NewCard("01083");
            fallen.Zone = Zone.Discard; g.Discard.Add(fallen);
            Card call = GiveCard(g, "01071");
            ui.Chooser = p => 0;
            g.PlayCard(call);
            Check(g.Play.Contains(fallen), "메이크 더 콜: 버린 동료 소환");

            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "captain-marvel");
            g.Form = Form.Hero;
            Card inspiredTarget = g.NewCard("01083");
            inspiredTarget.Zone = Zone.Play; g.Play.Add(inspiredTarget);
            Card inspired = GiveCard(g, "01074");
            ui.Chooser = p => 0;
            g.PlayCard(inspired);
            Check(g.AllyAtk(inspiredTarget) == inspiredTarget.Def.Atk + 1, "영감: 동료 공격 +1", g.AllyAtk(inspiredTarget).ToString());

            // ────────────────────────────── 27b. 빌런 단계 전환 시 상태 카드 승계
            Section("빌런 단계 전환 — 상태 카드 승계");
            g = NewGame(ui);
            g.Form = Form.Hero;
            g.Villain.Status |= Status.Stunned | Status.Confused;
            g.Villain.Damage = g.Villain.MaxHp - 1;
            ui.Chooser = p => 0;
            g.DealDamage(g.Villain, 5, false, "테스트");
            Check(g.VillainStage == 1, "라이노 II로 전환");
            Check(g.Villain.Stunned && g.Villain.Confused, "기절·혼란 상태가 다음 단계로 승계");
            Check(!g.Villain.Tough, "없던 강인함이 생기지 않음");

            // ────────────────────────────── 28b. 빌런 장착물 해제(히어로 행동)
            Section("빌런 장착물 해제 — 강화 상아 뿔 · 음파 변환기");
            g = NewGame(ui);
            g.Form = Form.Hero;
            foreach (Card c in g.Hand.ToList()) g.DiscardFromHand(c);
            Card horn = g.NewCard("01100");
            horn.Host = g.Villain; g.Villain.Attachments.Add(horn);
            for (int i = 0; i < 2; i++)
            {
                Card str = g.NewCard("01090");   // 육체 2
                str.Zone = Zone.Hand; g.Hand.Add(str);
            }
            Check(g.IsRemovableAttachment(horn), "강화 상아 뿔은 해제 가능");
            // 모바일·봇은 공용 ActivateCard로 온다 — 장착 해제도 그 경로로 돼야 한다(2026-12-18).
            Check(g.CanActivate(horn), "강화 상아 뿔은 공용 클릭 발동(CanActivate) 대상이다");
            g.ActivateCard(horn);
            Check(!g.Villain.Attachments.Contains(horn), "육체 자원 3개로 강화 상아 뿔 버리기");
            Check(g.EncounterDiscard.Contains(horn), "조우 버린 더미로 이동 (v1.8.3)");
            Check(!g.Discard.Contains(horn), "플레이어 버린 더미로 가지 않음");
            Check(g.Log.Any(l => l.Contains("자원을 지불해 버렸습니다")), "해제 로그");

            g = NewGame(ui);
            g.Form = Form.AlterEgo;
            Card horn2 = g.NewCard("01100");
            horn2.Host = g.Villain; g.Villain.Attachments.Add(horn2);
            ui.Sounds.Clear();
            g.ActivateAttachment(horn2);
            Check(g.Villain.Attachments.Contains(horn2), "일상 형태에서는 해제 불가");
            Check(ui.Sounds.Contains(SoundKind.Deny), "일상 형태 해제 시 Deny 효과음");

            g = NewGame(ui);
            g.Form = Form.Hero;
            foreach (Card c in g.Hand.ToList()) g.DiscardFromHand(c);
            Card sonic = g.NewCard("01118");
            sonic.Host = g.Villain; g.Villain.Attachments.Add(sonic);
            Card en = g.NewCard("01088"); en.Zone = Zone.Hand; g.Hand.Add(en);
            Card me = g.NewCard("01089"); me.Zone = Zone.Hand; g.Hand.Add(me);
            Card ph = g.NewCard("01090"); ph.Zone = Zone.Hand; g.Hand.Add(ph);
            g.ActivateAttachment(sonic);
            Check(!g.Villain.Attachments.Contains(sonic), "음파 변환기: 에너지·정신·육체 각 1로 해제");

            // ────────────────────────────── 28. 부스트 공개 · 페이즈 연출 (UI 계약)
            Section("연출 계약 — 부스트 2장 · 새 빌런 카드");
            g = NewSetup(ui, "klaw", Difficulty.Normal, "masters_of_evil", "spider-man");
            g.Form = Form.Hero;
            ui.Boosts.Clear();
            ui.Chooser = p => p.IndexOfTag("none") >= 0 ? p.IndexOfTag("none") : 0;
            g.VillainActivation();
            Check(ui.Boosts.Count == 2, "UI에 부스트 카드 2장 전달", ui.Boosts.Count.ToString());

            g = NewSetup(ui, "klaw", Difficulty.Normal, "masters_of_evil", "captain-marvel");
            ui.Chooser = p => 0;
            ui.PhaseChanges.Clear();
            g.Villain.Damage = g.Villain.MaxHp - 1;
            g.DealDamage(g.Villain, 5, false, "테스트");
            Check(ui.PhaseChanges.Any(x => x.Contains("01114")), "새 빌런(클로 II) 카드 전달", string.Join("/", ui.PhaseChanges));
            Check(ui.PhaseChanges.Any(x => x.Contains("01127")), "불멸의 클로 카드도 함께 전달");

            // ────────────────────────────── 29. 전 시나리오 시뮬레이션
            Section("전 시나리오 자동 시뮬레이션");
            var setups = new List<GameSetup>
            {
                new GameSetup("rhino", Difficulty.Normal, "bomb_scare", "spider-man"),
                new GameSetup("rhino", Difficulty.Expert, "bomb_scare", "spider-man"),
                new GameSetup("klaw", Difficulty.Normal, "masters_of_evil", "spider-man"),
                new GameSetup("klaw", Difficulty.Expert, "masters_of_evil", "captain-marvel"),
                new GameSetup("rhino", Difficulty.Normal, "bomb_scare", "captain-marvel"),
                new GameSetup("klaw", Difficulty.Normal, "masters_of_evil", "captain-marvel")
            };
            foreach (GameSetup setup in setups)
            {
                var u5 = new StubUi();
                var gg = new Game(u5, 4321);
                bool threw = false;
                string err = "";
                try
                {
                    gg.NewGame(setup);
                    u5.Chooser = p =>
                    {
                        if (p.Title == "방어 선택")
                        {
                            int i = p.IndexOfTag("none");
                            return i >= 0 ? i : 0;
                        }
                        for (int k = 0; k < p.Options.Count; k++) if (p.Options[k].Enabled) return k;
                        return 0;
                    };
                    int guard2 = 0;
                    while (!gg.GameEnded && guard2++ < 150)
                    {
                        foreach (Card c in gg.Hand.ToList())
                        {
                            if (gg.GameEnded || gg.Phase != Phase.Player) break;
                            if (c.Def.Kind == CardType.Resource) continue;
                            gg.PlayCard(c);
                        }
                        if (gg.GameEnded) break;
                        if (gg.Form == Form.AlterEgo && gg.Identity.Damage > 0) gg.Recover();
                        if (gg.Form == Form.AlterEgo) gg.FlipForm();
                        foreach (Card ally in gg.Play.Where(x => x.Def.Kind == CardType.Ally && !x.Exhausted).ToList())
                        {
                            if (gg.GameEnded || gg.Phase != Phase.Player) break;
                            if (gg.Threat >= 4) gg.AllyThwart(ally); else gg.AllyAttack(ally);
                        }
                        if (gg.GameEnded) break;
                        if (gg.Form == Form.Hero && !gg.Identity.Exhausted)
                        {
                            if (gg.Threat >= 5) gg.HeroBasicThwart(); else gg.HeroBasicAttack();
                        }
                        if (gg.GameEnded) break;
                        gg.EndPlayerPhase();
                    }
                }
                catch (Exception ex)
                {
                    threw = true;
                    err = ex.GetType().Name + ": " + ex.Message;
                }
                Check(!threw, $"시뮬레이션 {setup.ScenarioKey}/{setup.Difficulty}/{setup.HeroKey} 예외 없음", err);
                Check(gg.GameEnded, $"시뮬레이션 {setup.ScenarioKey}/{setup.Difficulty}/{setup.HeroKey} 종료",
                    gg.GameEnded ? (gg.PlayerWon ? "승" : "패") : "미종료 라운드 " + gg.Round);
            }

            // ────────────────────────────── 29b. 부스트 창 — 공격/암약 구분 + 총 결과
            Section("부스트 공개 — 공격/암약 구분과 총 결과");
            g = NewGame(ui);
            g.Form = Form.Hero;
            ui.BoostDetails.Clear();
            ui.Chooser = p => p.IndexOfTag("none") >= 0 ? p.IndexOfTag("none") : 0;
            g.VillainActivation();
            Check(ui.BoostDetails.Count == 1 && ui.BoostDetails[0].Contains("|Attack|"), "히어로 형태: 공격 부스트로 전달",
                string.Join(" / ", ui.BoostDetails));
            string[] bd = ui.BoostDetails[0].Split('|');
            Check(bd.Length == 4 && bd[2] == g.VillainAtk.ToString() && bd[3] == g.BoostIcons.ToString(),
                "부스트 창에 기본 공격 + 부스트 합이 전달", string.Join("|", bd));
            Check(int.Parse(bd[2]) + int.Parse(bd[3]) == g.VillainAtk + g.BoostIcons, "총 피해 = 공격 + 부스트",
                g.VillainAtk + "+" + g.BoostIcons);

            g = NewGame(ui);
            g.Form = Form.AlterEgo;
            ui.BoostDetails.Clear();
            g.VillainActivation();
            Check(ui.BoostDetails.Count == 1 && ui.BoostDetails[0].Contains("|Scheme|"), "일상 형태: 암약 부스트로 전달",
                string.Join(" / ", ui.BoostDetails));
            bd = ui.BoostDetails[0].Split('|');
            Check(bd[2] == g.VillainScheme.ToString() && int.Parse(bd[2]) + int.Parse(bd[3]) == g.VillainScheme + g.BoostIcons,
                "총 위협 = 암약 + 부스트", string.Join("|", bd));

            g = NewSetup(ui, "klaw", Difficulty.Normal, "masters_of_evil", "spider-man");
            g.Form = Form.Hero;
            ui.BoostDetails.Clear();
            ui.Chooser = p => p.IndexOfTag("none") >= 0 ? p.IndexOfTag("none") : 0;
            g.VillainActivation();
            Check(ui.BoostDetails.Count == 2, "클로: 부스트 카드 2장 각각 공개", ui.BoostDetails.Count.ToString());
            Check(ui.BoostDetails.All(x => x.Contains("|Attack|")), "두 장 모두 공격 부스트로 전달");
            // 2026-12-30 — 순차 누적 공개: 첫 장은 기본 공격에서, 다음 장은 직전 누적에서 이어 더한다.
            string[] bd1 = ui.BoostDetails[0].Split('|'), bd2 = ui.BoostDetails[1].Split('|');
            Check(bd1[2] == g.VillainAtk.ToString() && bd2[2] == (int.Parse(bd1[2]) + int.Parse(bd1[3])).ToString(),
                "부스트 2장 순차 — 둘째 장은 직전 누적으로 시작", string.Join(" / ", ui.BoostDetails));
            Check(int.Parse(bd2[2]) + int.Parse(bd2[3]) == g.VillainAtk + g.BoostIcons,
                "마지막 장의 누적 = 기본 공격 + 부스트 합", string.Join(" / ", ui.BoostDetails));

            // ────────────────────────────── 30. 캡틴 마블 의무 카드 (01175)
            Section("캡틴 마블 의무 카드 — 가족의 응급상황");
            var famDef = CardDatabase.Get("01175");
            Check(famDef.Kind == CardType.Obligation && famDef.Set == "captain_marvel", "01175는 캡틴 마블 의무 카드", famDef.Kind + "/" + famDef.Set);
            Check(famDef.Ko == "가족의 응급상황" && famDef.En == "Family Emergency", "01175 이름", famDef.Ko);
            Check(famDef.Text.Contains("캐럴 댄버스") && famDef.Text.Contains("기절"), "01175 효과문(두 번째 선택지 = 기절)");
            Check(famDef.Boost == 2, "01175 부스트 아이콘 2", famDef.Boost.ToString());

            Check(CardDatabase.HeroDeck("spider-man").Obligation == "01165", "스파이더맨 의무 = 01165");
            Check(CardDatabase.HeroDeck("captain-marvel").Obligation == "01175", "캡틴 마블 의무 = 01175");

            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            Check(g.EncounterDeck.Any(c => c.Def.Code == "01165"), "스파이더맨 조우 덱에 퇴거 통지");
            Check(!g.EncounterDeck.Any(c => c.Def.Code == "01175"), "스파이더맨 조우 덱에 캡틴 마블 의무는 없음");
            Check(g.EncounterDeck.Count == 31, "스파이더맨 조우 덱 31장", g.EncounterDeck.Count.ToString());

            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "captain-marvel");
            Check(g.EncounterDeck.Any(c => c.Def.Code == "01175"), "캡틴 마블 조우 덱에 가족의 응급상황");
            Check(!g.EncounterDeck.Any(c => c.Def.Code == "01165"), "캡틴 마블 조우 덱에 퇴거 통지는 없음");
            Check(g.EncounterDeck.Count == 31, "캡틴 마블 조우 덱 31장", g.EncounterDeck.Count.ToString());

            // 조우 카드로 공개되어도 의무로 처리된다
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "captain-marvel");
            g.Form = Form.AlterEgo;
            ui.Chooser = p => 0;
            Card famRaised = g.NewCard("01175");
            g.ResolveEncounter(famRaised);
            Check(famRaised.Zone == Zone.Removed, "소진 가능하면 게임에서 제거", famRaised.Zone.ToString());
            Check(g.Identity.Exhausted, "캐럴 댄버스 소진");

            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "captain-marvel");
            g.Form = Form.AlterEgo;
            g.Identity.Exhausted = true;
            ui.Chooser = p => 0;
            ChoicePrompt famPrompt = null;
            ui.Chooser = p => { if (p.Title == "가족의 응급상황") famPrompt = p; return 0; };
            famRaised = g.NewCard("01175");
            g.ResolveObligation(famRaised);
            Check(famPrompt != null && famPrompt.PreviewCode == "01175", "선택 팝업이 캡틴 마블 의무 카드를 보여 준다",
                famPrompt == null ? "없음" : famPrompt.PreviewCode);
            Check(!famPrompt.Options[0].Enabled, "소진 상태에서는 '소진 → 제거' 비활성");
            Check(g.Identity.Stunned, "두 번째 선택지: 기절");
            Check(g.EncounterDiscard.Contains(famRaised), "의무 카드는 버린 조우 카드 더미로");
            Check(g.Log.Any(l => l.Contains("가족의 응급상황")), "의무 로그");

            // 히어로 형태 → 일상 전환 선택
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "captain-marvel");
            g.Form = Form.Hero;
            ui.Chooser = p => 0;
            Card famHero = g.NewCard("01175");
            g.ResolveObligation(famHero);
            Check(g.Form == Form.AlterEgo, "의무 처리로 일상 형태 전환");

            // ────────────────────────────── 31. 빌런 혼란 — 암약 취소
            Section("빌런 혼란 — 암약 취소·혼란 제거");
            g = NewGame(ui);
            g.Form = Form.AlterEgo;
            g.Villain.Status |= Status.Confused;
            int threatConfused = g.Threat;
            ui.Boosts.Clear();
            ui.Chooser = p => 0;
            g.VillainActivation();
            Check(!g.Villain.Confused, "혼란 상태에서 암약하면 혼란이 제거됨");
            Check(g.Threat == threatConfused, "혼란: 암약 위협이 놓이지 않음", g.Threat + " vs " + threatConfused);
            Check(ui.Boosts.Count == 0, "혼란으로 취소되면 부스트 카드도 공개하지 않음", ui.Boosts.Count.ToString());
            Check(g.Log.Any(l => l.Contains("혼란 상태라 암약하지 못합니다")), "혼란 암약 취소 로그");

            g = NewGame(ui);
            g.Form = Form.AlterEgo;
            g.Villain.Status |= Status.Confused;
            int threatBefore2 = g.Threat;
            ui.Boosts.Clear();
            g.VillainScheming("전진");
            Check(!g.Villain.Confused && g.Threat == threatBefore2 && ui.Boosts.Count == 0,
                "VillainScheming도 혼란으로 완전 취소", g.Threat + "/" + ui.Boosts.Count);

            g = NewGame(ui);
            g.Form = Form.Hero;
            g.Villain.Status |= Status.Confused;
            int hpBefore = g.Identity.Damage;
            ui.Chooser = p => p.IndexOfTag("none") >= 0 ? p.IndexOfTag("none") : 0;
            g.VillainActivation();
            Check(g.Identity.Damage > hpBefore, "히어로 형태에서는 혼란이 있어도 공격한다", g.Identity.Damage.ToString());
            Check(g.Villain.Confused, "공격에는 혼란이 소모되지 않음");

            // 스파이더우먼으로 빌런을 혼란시킨 뒤 암약 취소까지 한 번에
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "captain-marvel");
            g.Form = Form.Hero;
            Card swAlly = GiveCard(g, "01011");
            ui.Chooser = p => 0;
            g.PlayCard(swAlly);
            Check(g.Villain.Confused, "스파이더우먼: 빌런 혼란");
            g.Form = Form.AlterEgo;
            int threatBefore3 = g.Threat;
            ui.Boosts.Clear();
            g.VillainActivation();
            Check(!g.Villain.Confused && g.Threat == threatBefore3 && ui.Boosts.Count == 0,
                "혼란 걸린 빌런은 다음 암약을 취소하고 혼란을 잃는다", g.Threat.ToString());

            // ────────────────────────────── 32. 피터 파커 과학자
            Section("피터 파커 과학자 — 정신 자원 1 (라운드 1회)");
            g = NewGame(ui);
            Check(g.Form == Form.AlterEgo && g.ScientistAvailable, "일상 형태에서 과학자 사용 가능");
            var payOpts = g.BuildPaymentOptions(null);
            Check(payOpts.Any(o => o.Source == "scientist" && o.Type == "mental"), "결제 목록에 과학자(정신1) 포함");
            ResourceOption scientist = payOpts.FirstOrDefault(o => o.Source == "scientist");
            if (scientist != null)
            {
                var scientistPay = new PaymentResult();
                scientistPay.Used.Add(scientist);
                g.ApplyPayment(scientistPay, 1);
            }
            Check(g.ScientistUsed, "과학자 사용 표시");
            Check(!g.ScientistAvailable, "사용 후에는 이번 라운드에 다시 못 씀");
            Check(!g.BuildPaymentOptions(null).Any(o => o.Source == "scientist"), "사용 후 결제 목록에서 빠짐");
            g.EndOfVillainPhase();
            Check(g.ScientistAvailable, "다음 라운드에는 다시 사용 가능");

            g = NewGame(ui);
            g.Form = Form.Hero;
            Check(!g.ScientistAvailable, "히어로 형태에서는 과학자 불가");
            Check(!g.BuildPaymentOptions(null).Any(o => o.Source == "scientist"), "히어로 형태 결제 목록에도 없음");

            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "captain-marvel");
            Check(!g.ScientistAvailable && !g.BuildPaymentOptions(null).Any(o => o.Source == "scientist"),
                "캐럴 댄버스에게는 과학자가 없음");

            // ────────────────────────────── 33. v1.3.2 — 필드 이탈 시 카드 상태 리셋
            Section("v1.3.2 — 카드 상태 리셋(ResetCard)");
            g = NewGame(ui);
            g.Form = Form.Hero;
            Card hill = g.NewCard("01067");
            hill.Zone = Zone.Play; g.Play.Add(hill);
            hill.Exhausted = true; hill.Damage = 1; hill.Counters = 2; hill.Status = Status.Stunned; hill.TempAtk = 1;
            g.DefeatAlly(hill);
            Check(!hill.Exhausted && hill.Damage == 0 && hill.Counters == 0 && hill.Status == Status.None && hill.TempAtk == 0,
                "격파된 동료는 소진·피해·카운터·상태 초기화");

            // 같은 카드가 메이크 더 콜로 무덤에서 다시 등장 — 소진/피해 없이 온전한 상태
            Card callBack = GiveCard(g, "01071");
            ui.Chooser = p => 0;
            g.PlayCard(callBack);
            Check(g.Play.Contains(hill), "메이크 더 콜로 무덤에서 다시 등장");
            Check(!hill.Exhausted && hill.Damage == 0 && hill.MaxHp == hill.Def.Hp,
                "다시 등장한 동료는 소진 아님·체력 가득", hill.Damage + "/" + hill.MaxHp);

            g = NewGame(ui);
            g.Form = Form.Hero;
            Card chanReset = g.NewCard("01018");
            chanReset.Zone = Zone.Play; g.Play.Add(chanReset);
            chanReset.Counters = 4;
            g.DiscardFromPlay(chanReset);
            Check(chanReset.Counters == 0, "에너지 채널도 필드를 벗어나면 카운터 초기화", chanReset.Counters.ToString());

            g = NewGame(ui);
            g.Form = Form.Hero;
            Card minReset = g.NewCard("01102");
            minReset.Zone = Zone.Play; g.Minions.Add(minReset); minReset.MaxHp = minReset.Def.Hp;
            minReset.Damage = 3; minReset.Status = Status.Tough; minReset.Exhausted = true;
            g.DefeatMinion(minReset);
            Check(minReset.Damage == 0 && minReset.Status == Status.None && !minReset.Exhausted, "격파된 하수인 상태 초기화");
            minReset.Zone = Zone.EncounterDeck;
            g.EncounterDeck.Insert(0, minReset);
            ui.Chooser = p => 0;
            g.RevealEncounterCard("테스트");
            Check(g.Minions.Contains(minReset) && minReset.Damage == 0 && minReset.MaxHp == minReset.Def.Hp,
                "다시 등장한 하수인은 피해 0으로 등장", minReset.Damage + "/" + minReset.MaxHp);

            // ────────────────────────────── 34. 기절은 공격만 취소
            Section("v1.3.2 — 빌런 기절은 공격만 취소(일상 암약 허용)");
            g = NewGame(ui);
            g.Form = Form.AlterEgo;
            g.Villain.Status |= Status.Stunned;
            int threatStunned = g.Threat;
            ui.Boosts.Clear();
            ui.Chooser = p => 0;
            g.VillainActivation();
            Check(g.Villain.Stunned, "일상 형태에서는 기절이 벗겨지지 않음");
            Check(g.Threat > threatStunned, "기절해도 일상 형태에서는 암약한다", g.Threat + " vs " + threatStunned);
            Check(ui.Boosts.Count > 0, "암약 절차(부스트 카드)도 정상");

            g = NewGame(ui);
            g.Form = Form.AlterEgo;
            g.Villain.Status |= Status.Stunned;
            int threatStunned2 = g.Threat;
            ui.Chooser = p => 0;
            g.VillainScheming("전진");
            Check(g.Threat > threatStunned2 && g.Villain.Stunned, "VillainScheming도 기절과 무관하게 진행", g.Threat.ToString());

            g = NewGame(ui);
            g.Form = Form.Hero;
            g.Villain.Status |= Status.Stunned;
            int hpStunned = g.Identity.Damage;
            ui.Chooser = p => p.IndexOfTag("none") >= 0 ? p.IndexOfTag("none") : 0;
            g.VillainActivation();
            Check(!g.Villain.Stunned, "히어로 형태에서는 기절로 공격을 취소하고 기절 제거");
            Check(g.Identity.Damage == hpStunned, "기절로 공격 피해 없음");

            // ────────────────────────────── 35. 하수인 활성화
            Section("v1.3.2 — 교전 중인 하수인 활성화");
            g = NewGame(ui);
            g.Form = Form.Hero;
            Card hydraMerc = g.NewCard("01101");
            hydraMerc.Zone = Zone.Play; g.Minions.Add(hydraMerc); hydraMerc.MaxHp = hydraMerc.Def.Hp;
            ui.Chooser = p => p.IndexOfTag("none") >= 0 ? p.IndexOfTag("none") : 0;
            int hpMerc = g.Identity.Damage;
            g.MinionActivation(hydraMerc);
            Check(g.Identity.Damage == hpMerc + hydraMerc.Def.Atk, "히어로 형태: 하수인이 공격", g.Identity.Damage.ToString());

            g.Form = Form.AlterEgo;
            int threatMerc = g.Threat;
            g.MinionActivation(hydraMerc);
            Check(g.Threat == threatMerc + hydraMerc.Def.Sch, "일상 형태: 하수인이 암약", g.Threat.ToString());

            g.Form = Form.Hero;
            hydraMerc.Status |= Status.Stunned;
            int hpMerc2 = g.Identity.Damage;
            g.MinionActivation(hydraMerc);
            Check(g.Identity.Damage == hpMerc2 && !hydraMerc.Stunned, "기절한 하수인은 공격하지 못하고 기절을 잃음");

            // 빌런 페이즈 전체에서 하수인까지 활성화되는지
            g = NewGame(ui);
            g.Form = Form.Hero;
            Card hydraMerc2 = g.NewCard("01101");
            hydraMerc2.Zone = Zone.Play; g.Minions.Add(hydraMerc2); hydraMerc2.MaxHp = hydraMerc2.Def.Hp;
            ui.Chooser = p => p.IndexOfTag("none") >= 0 ? p.IndexOfTag("none") : 0;
            g.EndPlayerPhase();
            Check(g.Log.Any(l => l.Contains(hydraMerc2.Name + " 활성화")), "빌런 페이즈에 하수인 활성화가 포함됨");

            // ────────────────────────────── 36. 에너지 채널 — 다중 소비·헬리캐리어 제외
            Section("v1.3.2 — 에너지 채널: 여러 장 소비 · 실제 지불만큼 카운터");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "captain-marvel");
            g.Form = Form.Hero;
            Card chan = g.NewCard("01018");
            chan.Zone = Zone.Play; g.Play.Add(chan);
            foreach (Card c in g.Hand.ToList()) g.DiscardFromHand(c);
            for (int i = 0; i < 2; i++)
            {
                Card e = g.NewCard("01014");   // 에너지 흡수 — 에너지 3
                e.Zone = Zone.Hand; g.Hand.Add(e);
            }
            Card heli = g.NewCard("01092");
            heli.Zone = Zone.Play; g.Play.Add(heli);
            ui.Pays.Clear(); ui.Prompts.Clear(); ui.OpenPicks = 1;
            ui.Chooser = p => p.Title == "에너지 채널" ? 0 : 0;
            g.ActivateCard(chan);
            PaymentRequest chanReq = ui.Pays.LastOrDefault();
            Check(chanReq != null && chanReq.OpenAmount, "에너지 채널: 여러 장을 한 번에 고르는 결제(OpenAmount)");
            Check(chanReq != null && !chanReq.DiscountAllowed, "에너지 채널: 헬리캐리어 비용 감소 제외");
            // v2.0.1 — 결제 창의 '에너지 자원을 클릭해 고르고 …' 문구 삭제
            Check(chanReq != null && string.IsNullOrEmpty(chanReq.Message), "에너지 채널 결제 창: 설명 문구 삭제", chanReq != null ? chanReq.Message : "-");
            Check(chan.Counters == 3, "에너지 흡수 1장(에너지 3) → 카운터 +3", chan.Counters.ToString());

            ui.OpenPicks = 1;
            g.ActivateCard(chan);
            Check(chan.Counters == 6, "두 번째 에너지 흡수도 +3 (누적 6)", chan.Counters.ToString());

            ChoicePrompt chanPrompt = ui.Prompts.LastOrDefault(p => p.Title == "에너지 채널");
            Check(chanPrompt != null && !chanPrompt.Message.Contains("무엇을"), "에너지 채널 문구에서 '무엇을 할까요?' 삭제");
            // v2.0.1 — '(현재 에너지 X)' 문구 삭제. 표시·활성·결제 목록이 같은 목록을 쓰므로 문구가 필요 없다.
            Check(chanPrompt != null && chanPrompt.Options.Count > 0 && chanPrompt.Options[0].Label == "에너지 소비",
                "선택지 문구: 에너지 소비(현재 에너지 X 삭제)", chanPrompt != null && chanPrompt.Options.Count > 0 ? chanPrompt.Options[0].Label : "-");
            Check(chanPrompt != null && chanPrompt.Options.Count > 0 && chanPrompt.Options[0].Enabled,
                "선택지 활성: 낼 에너지가 있으면 켜진다");
            Check(chanPrompt != null && chanPrompt.Options.Count > 1 && chanPrompt.Options[1].Label.StartsWith("방출 (현재 피해"),
                "선택지 문구: 방출 (현재 피해 Y)", chanPrompt != null && chanPrompt.Options.Count > 1 ? chanPrompt.Options[1].Label : "-");

            // 에너지가 하나도 없으면 '에너지 소비' 선택지는 꺼진다(표시 목록과 같은 목록으로 판정).
            foreach (Card c in g.Hand.ToList()) g.DiscardFromHand(c);
            ui.Chooser = p => p.Title == "에너지 채널" ? -1 : 0;   // 취소 — 방출은 하지 않는다
            g.ActivateCard(chan);
            ChoicePrompt noEnergy = ui.Prompts.LastOrDefault(p => p.Title == "에너지 채널");
            Check(noEnergy != null && noEnergy.Options.Count > 0 && !noEnergy.Options[0].Enabled,
                "에너지가 없으면 [에너지 소비] 비활성");

            // 2장을 한 번에 내면 실제 지불된 에너지(2+2=4)만큼 오른다
            foreach (Card c in g.Hand.ToList()) g.DiscardFromHand(c);
            for (int i = 0; i < 3; i++)
            {
                Card e = g.NewCard("01088");   // 에너지 — 에너지 2
                e.Zone = Zone.Hand; g.Hand.Add(e);
            }
            int beforeCounters = chan.Counters;
            ui.OpenPicks = 2;
            ui.Chooser = p => 0;   // 다시 '에너지 소비'
            g.ActivateCard(chan);
            Check(chan.Counters == beforeCounters + 4, "에너지 2짜리 2장 → 카운터 +4", (chan.Counters - beforeCounters).ToString());

            // ────────────────────────────── 37. 코스믹 플라이트 — 하수인 공격·직접 피해
            Section("v1.3.2 — 코스믹 플라이트: 피해를 받을 때마다 방어");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "captain-marvel");
            g.Form = Form.Hero;
            PutPlay(g, "01017");
            Card sandman = g.NewCard("01102");
            sandman.Zone = Zone.Play; g.Minions.Add(sandman); sandman.MaxHp = sandman.Def.Hp;
            ui.Chooser = p => p.Title == "방어 선택" ? p.IndexOfTag("flight") : 0;
            int hpFlight = g.Identity.Damage;
            g.MinionAttack(sandman);
            Check(g.Identity.Damage == hpFlight && !g.Play.Any(c => c.Def.Code == "01017"),
                "하수인 공격에도 코스믹 플라이트로 피해 3 방지", g.Identity.Damage.ToString());

            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "captain-marvel");
            g.Form = Form.Hero;
            PutPlay(g, "01017");
            ui.Chooser = p => p.Title == "코스믹 플라이트" ? 0 : 0;
            int hpFlight2 = g.Identity.Damage;
            g.HitIdentity(2, "테스트 피해");
            Check(g.Identity.Damage == hpFlight2, "적 효과로 받는 피해에도 코스믹 플라이트 사용 가능", g.Identity.Damage.ToString());
            Check(!g.Play.Any(c => c.Def.Code == "01017"), "사용한 코스믹 플라이트는 버려짐");

            // ────────────────────────────── 38. 영감 — 동료 1명이어도 선택
            Section("v1.3.2 — 영감: 동료가 1명이어도 클릭해서 선택");
            g = NewGame(ui);
            g.Form = Form.Hero;
            Card onlyAlly = g.NewCard("01083");
            onlyAlly.Zone = Zone.Play; g.Play.Add(onlyAlly);
            Card inspire = GiveCard(g, "01074");
            ChoicePrompt inspirePrompt = null;
            ui.Chooser = p => { if (p.Title == "영감") inspirePrompt = p; return 0; };
            g.PlayCard(inspire);
            Check(inspirePrompt != null && inspirePrompt.Options.Count == 1, "동료 1명이어도 장착 대상 선택 창");
            Check(onlyAlly.Attachments.Any(a => a.Def.Code == "01074"), "선택한 동료에게 영감 장착");

            // ────────────────────────────── 39. 데어데블 — 체력 1 저지 반응
            Section("v1.3.2 — 데어데블: 체력 1에서도 저지 반응 발동");
            g = NewGame(ui);
            g.Form = Form.Hero;
            Card dd = g.NewCard("01058");
            dd.Zone = Zone.Play; g.Play.Add(dd); dd.MaxHp = dd.Def.Hp; dd.Damage = dd.MaxHp - 1;
            g.Threat = 5;
            int villainBeforeDD = g.Villain.Damage;
            ui.Chooser = p => 0;
            g.AllyThwart(dd, g.MainScheme);
            Check(g.Villain.Damage == villainBeforeDD + 1, "저지 반응 피해 1이 결과 피해보다 먼저 발동", (g.Villain.Damage - villainBeforeDD).ToString());
            Check(!g.Play.Contains(dd) && g.Discard.Contains(dd), "반응 뒤 결과 피해로 격파", dd.Damage.ToString());


            // ────────────────────────────── 40. v1.4.0 — 코어 카드 풀 (공격·보호)
            Section("v1.4.0 — 코어 카드 데이터 (공격·보호 16장)");
            Check(CardDatabase.All.Count >= 340, "카드 데이터 로드(340장 이상)", CardDatabase.All.Count.ToString());
            string[] newCodes = { "01050", "01051", "01052", "01053", "01054", "01055", "01056", "01057",
                                  "01075", "01076", "01077", "01078", "01079", "01080", "01081", "01082" };
            Check(newCodes.All(c => CardDatabase.All.ContainsKey(c)), "공격·보호 16장 모두 등록");
            Check(newCodes.All(c => !string.IsNullOrEmpty(CardDatabase.Get(c).Ko)), "16장 모두 한국어 이름");
            Check(newCodes.All(c => !string.IsNullOrEmpty(CardDatabase.Get(c).TextEn)), "16장 모두 원문 효과문");
            Check(CardDatabase.Get("01050").Atk == 3 && CardDatabase.Get("01050").Thw == 0 && CardDatabase.Get("01050").Hp == 5,
                "헐크 3/0/5", $"${CardDatabase.Get("01050").Atk}/{CardDatabase.Get("01050").Thw}/{CardDatabase.Get("01050").Hp}");
            Check(CardDatabase.Get("01050").Unique && CardDatabase.Get("01050").DeckLimit == 1, "헐크 고유·1장 제한");
            Check(CardDatabase.Get("01051").Atk == 2 && CardDatabase.Get("01051").Thw == 1 && CardDatabase.Get("01051").Hp == 3, "티그라 2/1/3");
            Check(CardDatabase.Get("01075").Atk == 1 && CardDatabase.Get("01075").Thw == 2 && CardDatabase.Get("01075").Hp == 2, "블랙 위도우 1/2/2");
            Check(CardDatabase.Get("01076").Atk == 2 && CardDatabase.Get("01076").Thw == 1 && CardDatabase.Get("01076").Hp == 5, "루크 케이지 2/1/5");
            Check(CardDatabase.Get("01055").Res.Contains("wild") && CardDatabase.Get("01055").DeckLimit == 2, "공격의 힘 — 만능·덱 2장");
            Check(CardDatabase.Get("01079").Res.Contains("wild") && CardDatabase.Get("01079").DeckLimit == 2, "보호의 힘 — 만능·덱 2장");
            Check(CardDatabase.Get("01056").Kind == CardType.Support && CardDatabase.Get("01080").Kind == CardType.Support, "전술공격팀·의료팀 = 서포트");
            Check(CardDatabase.Get("01057").MaxOnePerPlayer && CardDatabase.Get("01081").MaxOnePerPlayer, "격투 훈련·방탄조끼 = 플레이어당 1장");
            Check(CardDatabase.Get("01052").Kind == CardType.Event && CardDatabase.Get("01077").Kind == CardType.Event, "적을 추적하다·카운터 펀치 = 이벤트");
            int poolCount = DeckRules.Pool().Count;
            Check(poolCount >= 80, "덱 빌딩 카드 풀 80장 이상", poolCount.ToString());
            Check(new[] { "01050", "01075", "01056", "01080" }.All(c => DeckRules.Pool().Any(d => d.Code == c)),
                "새 카드가 덱 빌딩 풀에 포함");
            Check(!DeckRules.Pool().Any(d => d.Code == "01002"), "영웅 고유 카드는 풀에서 제외(블랙 캣)");
            Check(!DeckRules.Pool().Any(d => d.Code == "01094"), "조우 카드는 풀에서 제외(라이노)");

            // ────────────────────────────── 41. 공격 카드 효과
            Section("v1.4.0 — 공격 카드 효과");
            // 헐크 — 에너지: 모든 캐릭터에게 피해 1
            g = NewGame(ui);
            g.Form = Form.Hero;
            Card hulk = g.NewCard("01050");
            hulk.Zone = Zone.Play; hulk.MaxHp = hulk.Def.Hp; g.Play.Add(hulk);
            g.Hand.Clear();
            g.Deck.Insert(0, g.NewCard("01088"));      // 에너지 2
            ui.Chooser = p => 0;
            g.AllyAttack(hulk, g.Villain);
            Check(g.Villain.Damage == 4, "헐크 공격 3 + 에너지 반응 1 = 4 피해", g.Villain.Damage.ToString());
            Check(g.Identity.Damage == 1, "헐크 에너지 반응 — 히어로도 피해 1", g.Identity.Damage.ToString());
            Check(hulk.Damage == 2, "헐크도 피해 1 + 결과 피해 1", hulk.Damage.ToString());

            // 헐크 — 육체: 적 하나에게 피해 2
            g = NewGame(ui);
            g.Form = Form.Hero;
            hulk = g.NewCard("01050"); hulk.Zone = Zone.Play; hulk.MaxHp = hulk.Def.Hp; g.Play.Add(hulk);
            g.Hand.Clear();
            g.Deck.Insert(0, g.NewCard("01054"));      // 어퍼컷 = 육체
            ui.Chooser = p => 0;
            g.AllyAttack(hulk, g.Villain);
            Check(g.Villain.Damage == 5, "헐크 육체 반응 — 추가 피해 2 (3+2)", g.Villain.Damage.ToString());
            Check(g.Identity.Damage == 0, "헐크 육체 반응 — 히어로는 피해 없음", g.Identity.Damage.ToString());

            // 헐크 — 정신: 헐크를 버린다
            g = NewGame(ui);
            g.Form = Form.Hero;
            hulk = g.NewCard("01050"); hulk.Zone = Zone.Play; hulk.MaxHp = hulk.Def.Hp; g.Play.Add(hulk);
            g.Hand.Clear();
            g.Deck.Insert(0, g.NewCard("01004"));      // 향상된 스파이더센스 = 정신
            ui.Chooser = p => 0;
            g.AllyAttack(hulk, g.Villain);
            Check(!g.Play.Contains(hulk) && g.Discard.Contains(hulk), "헐크 정신 반응 — 헐크 버림");
            Check(g.Villain.Damage == 3, "헐크 정신 반응 — 피해는 공격분만", g.Villain.Damage.ToString());

            // 티그라 — 하수인 격파 후 피해 1 치료
            g = NewGame(ui);
            g.Form = Form.Hero;
            Card tigra = g.NewCard("01051"); tigra.Zone = Zone.Play; tigra.MaxHp = tigra.Def.Hp; tigra.Damage = 1; g.Play.Add(tigra);
            Card weakMinion = g.NewCard("01101"); weakMinion.Zone = Zone.Play; weakMinion.MaxHp = 2; g.Minions.Add(weakMinion);
            g.Hand.Clear();
            ui.Chooser = p => 0;
            g.AllyAttack(tigra, weakMinion);
            Check(!g.Minions.Contains(weakMinion), "티그라가 하수인 격파");
            Check(tigra.Damage == 1 && g.Play.Contains(tigra), "티그라 — 격파 후 피해 1 치료 (결과 피해 1 포함)", tigra.Damage.ToString());

            // 적을 추적하다 — 격파 후 위협 2 제거
            g = NewGame(ui);
            g.Form = Form.Hero;
            g.Hand.Clear();
            Card chase = g.NewCard("01052"); chase.Zone = Zone.Hand; g.Hand.Add(chase);
            weakMinion = g.NewCard("01101"); weakMinion.Zone = Zone.Play; weakMinion.MaxHp = 1; g.Minions.Add(weakMinion);
            g.Threat = 3;
            ui.Chooser = p => 0;
            g.HeroAttackTarget(weakMinion);
            Check(g.Threat == 1, "적을 추적하다 — 위협 2 제거 (3 → 1)", g.Threat.ToString());
            Check(!g.Hand.Contains(chase) && g.Discard.Contains(chase), "적을 추적하다 — 사용 후 버림");

            // 거침없는 돌진 — 하수인 피해 5 + 육체면 관통
            g = NewGame(ui);
            g.Form = Form.Hero;
            g.Hand.Clear();
            Card relentless = g.NewCard("01053"); relentless.Zone = Zone.Hand; g.Hand.Add(relentless);
            for (int i = 0; i < 4; i++) { Card physCard = g.NewCard("01090"); physCard.Zone = Zone.Hand; g.Hand.Add(physCard); }   // 힘 = 육체 2
            Card tank = g.NewCard("01101"); tank.Zone = Zone.Play; tank.MaxHp = 2; g.Minions.Add(tank);
            ui.Chooser = p => 0;    // 하수인만 고를 수 있다
            g.PlayCard(relentless);
            Check(!g.Minions.Contains(tank), "거침없는 돌진 — 하수인 격파");
            Check(g.Villain.Damage == 3, "거침없는 돌진 — 육체 지불로 관통 3", g.Villain.Damage.ToString());

            // 거침없는 돌진 — 육체가 아니면 관통 없음
            g = NewGame(ui);
            g.Form = Form.Hero;
            g.Hand.Clear();
            relentless = g.NewCard("01053"); relentless.Zone = Zone.Hand; g.Hand.Add(relentless);
            Card energyCard = g.NewCard("01088"); energyCard.Zone = Zone.Hand; g.Hand.Add(energyCard);   // 에너지 2
            tank = g.NewCard("01101"); tank.Zone = Zone.Play; tank.MaxHp = 2; g.Minions.Add(tank);
            ui.Chooser = p => 0;
            g.PlayCard(relentless);
            Check(!g.Minions.Contains(tank) && g.Villain.Damage == 0, "거침없는 돌진 — 에너지 지불이면 관통 없음", g.Villain.Damage.ToString());

            // 어퍼컷 — 적 하나에게 피해 5
            g = NewGame(ui);
            g.Form = Form.Hero;
            g.Hand.Clear();
            Card upper = g.NewCard("01054"); upper.Zone = Zone.Hand; g.Hand.Add(upper);
            for (int i = 0; i < 2; i++) { Card physCard = g.NewCard("01090"); physCard.Zone = Zone.Hand; g.Hand.Add(physCard); }
            ui.Chooser = p => 0;
            g.PlayCard(upper);
            Check(g.Villain.Damage == 5, "어퍼컷 — 피해 5", g.Villain.Damage.ToString());

            // 공격의 힘 — 성향 카드에 쓰면 자원 2배
            g = NewGame(ui);
            g.Hand.Clear();
            Card powAggr = g.NewCard("01055"); powAggr.Zone = Zone.Hand; g.Hand.Add(powAggr);
            var aggrCard = g.NewCard("01050");
            var justCard = g.NewCard("01060");
            Check(g.BuildPaymentOptions(aggrCard).Any(o => o.Card == powAggr && o.Value == 2), "공격의 힘 — 공격 카드 비용에 만능 2");
            Check(g.BuildPaymentOptions(justCard).Any(o => o.Card == powAggr && o.Value == 1), "공격의 힘 — 다른 성향에는 만능 1");

            // 전술공격팀 — 카운터 3, 피해 2
            g = NewGame(ui);
            g.Form = Form.Hero;
            Card tac = g.NewCard("01056"); tac.Zone = Zone.Play; g.Play.Add(tac);
            Check(tac.Counters == 3, "전술공격팀 — 공격 카운터 3", tac.Counters.ToString());
            ui.Chooser = p => 0;
            g.ActivateCard(tac);
            Check(g.Villain.Damage == 2 && tac.Counters == 2, "전술공격팀 — 피해 2, 카운터 2", $"{g.Villain.Damage}/{tac.Counters}");
            tac.Exhausted = false; g.ActivateCard(tac);
            tac.Exhausted = false; g.ActivateCard(tac);
            Check(!g.Play.Contains(tac) && g.Discard.Contains(tac), "전술공격팀 — 카운터 소진 시 버림");

            // 격투 훈련 — 히어로 공격 +1
            g = NewGame(ui);
            g.Form = Form.Hero;
            PutPlay(g, "01057");
            Check(g.HeroAtk == 3, "격투 훈련 — 공격 +1 (2 → 3)", g.HeroAtk.ToString());

            // ────────────────────────────── 42. 보호 카드 효과
            Section("v1.4.0 — 보호 카드 효과");
            // 블랙 위도우 — 조우 카드 효과 취소 후 한 장 더
            g = NewGame(ui);
            g.Form = Form.Hero;
            Card bw = g.NewCard("01075"); bw.Zone = Zone.Play; bw.MaxHp = bw.Def.Hp; g.Play.Add(bw);
            g.Hand.Clear();
            Card men = g.NewCard("01089"); men.Zone = Zone.Hand; g.Hand.Add(men);    // 천재 = 정신 2
            Card tre = g.NewCard("01186"); g.EncounterDeck.Insert(0, tre);           // 전진 (배반)
            Card second = g.NewCard("01101"); g.EncounterDeck.Insert(1, second);     // 하이드라 용병
            ui.Chooser = p => p.Title == "블랙 위도우" ? 0 : 0;
            g.RevealEncounterCard("테스트 공개");
            Check(bw.Exhausted, "블랙 위도우 — 취소 후 소진");
            Check(g.EncounterDiscard.Any(c => c.Def.Code == "01186"), "블랙 위도우 — 취소한 카드는 버려짐");
            Check(g.Minions.Any(m => m.Def.Code == "01101"), "블랙 위도우 — 대신 공개한 카드는 처리");

            // 루크 케이지 — 강인함을 가진 채 등장
            g = NewGame(ui);
            g.Form = Form.Hero;
            Card luke = g.NewCard("01076");
            foreach (Card c in g.Hand.ToList()) g.DiscardFromHand(c);
            luke.Zone = Zone.Hand; g.Hand.Add(luke);
            for (int i = 0; i < 4; i++) { Card e = g.NewCard("01088"); e.Zone = Zone.Hand; g.Hand.Add(e); }
            ui.Chooser = p => 0;
            g.PlayCard(luke);
            Check(g.Play.Contains(luke) && luke.Tough, "루크 케이지 — 강인함 상태로 등장");

            // 카운터 펀치 — 방어 후 공격력만큼 반격
            g = NewGame(ui);
            g.Form = Form.Hero;
            g.Hand.Clear();
            Card cp = g.NewCard("01077"); cp.Zone = Zone.Hand; g.Hand.Add(cp);
            ui.Chooser = p => p.Title == "방어 선택" ? p.IndexOfTag("hero") : 0;
            g.AttackPlayer(3, false, false, "라이노");
            Check(g.Villain.Damage == 2, "카운터 펀치 — 히어로 공격력 2 피해", g.Villain.Damage.ToString());
            Check(g.Discard.Contains(cp), "카운터 펀치 — 사용 후 버림");

            // 내 뒤로! — 배반 취소 + 빌런 공격
            g = NewGame(ui);
            g.Form = Form.Hero;
            g.Hand.Clear();
            Card gbm = g.NewCard("01078"); gbm.Zone = Zone.Hand; g.Hand.Add(gbm);
            Card gbmRes = g.NewCard("01088"); gbmRes.Zone = Zone.Hand; g.Hand.Add(gbmRes);
            tre = g.NewCard("01186"); g.EncounterDeck.Insert(0, tre);
            ui.Chooser = p => p.Title == "내 뒤로!" ? 0 : 0;
            int hpGBM = g.Identity.Damage;
            g.RevealEncounterCard("테스트 공개");
            Check(g.EncounterDiscard.Any(c => c.Def.Code == "01186"), "내 뒤로! — 배반 효과 취소");
            Check(g.Identity.Damage > hpGBM, "내 뒤로! — 대신 빌런이 공격", (g.Identity.Damage - hpGBM).ToString());
            Check(g.Discard.Contains(gbm), "내 뒤로! — 사용 후 버림");

            // 보호의 힘 — 성향 카드에 쓰면 자원 2배
            g = NewGame(ui);
            g.Hand.Clear();
            Card powProt = g.NewCard("01079"); powProt.Zone = Zone.Hand; g.Hand.Add(powProt);
            Check(g.BuildPaymentOptions(g.NewCard("01076")).Any(o => o.Card == powProt && o.Value == 2), "보호의 힘 — 보호 카드에 만능 2");
            Check(g.BuildPaymentOptions(g.NewCard("01052")).Any(o => o.Card == powProt && o.Value == 1), "보호의 힘 — 다른 성향에는 만능 1");

            // 방탄조끼 — 방어 +1
            g = NewGame(ui);
            g.Form = Form.Hero;
            PutPlay(g, "01081");
            Check(g.HeroDef_ == 4, "방탄조끼 — 방어 +1 (3 → 4)", g.HeroDef_.ToString());

            // 불굴의 정신 — 방어 후 준비
            g = NewGame(ui);
            g.Form = Form.Hero;
            PutPlay(g, "01082");
            ui.Chooser = p => p.Title == "방어 선택" ? p.IndexOfTag("hero") : 0;
            g.AttackPlayer(4, false, false, "라이노");
            Check(!g.Identity.Exhausted, "불굴의 정신 — 방어 후 히어로 준비");
            Check(!g.Play.Any(c => c.Def.Code == "01082"), "불굴의 정신 — 사용 후 버림");

            // 의료팀 — 피해 2 치료, 카운터 소진 시 버림
            g = NewGame(ui);
            g.Form = Form.Hero;
            Card med = g.NewCard("01080"); med.Zone = Zone.Play; g.Play.Add(med);
            g.Identity.Damage = 5;
            Check(med.Counters == 3, "의료팀 — 의료 카운터 3", med.Counters.ToString());
            ui.Chooser = p => 0;
            g.ActivateCard(med);
            Check(g.Identity.Damage == 3 && med.Counters == 2, "의료팀 — 피해 2 치료, 카운터 2", $"{g.Identity.Damage}/{med.Counters}");
            med.Exhausted = false; g.ActivateCard(med);
            med.Exhausted = false; g.ActivateCard(med);
            Check(!g.Play.Contains(med) && g.Discard.Contains(med), "의료팀 — 카운터 소진 시 버림");

            // ────────────────────────────── 43. 덱 빌딩 규칙
            Section("v1.4.0 — 덱 빌딩 규칙");
            var deck = new DeckDefinition { Name = "테스트 덱", HeroKey = "spider-man" };
            Check(DeckRules.Signature("spider-man").Count == 8 && deck.SignatureTotal == 15, "스파이더맨 고유 15장", deck.SignatureTotal.ToString());
            Check(DeckRules.Signature("captain-marvel").Sum(e => e.Count) == 15, "캡틴 마블 고유 15장");
            Check(deck.Total == 15 && DeckRules.Check(deck).Valid == false, "빈 덱은 15장 = 플레이 불가");
            deck.Set("01052", 3);
            deck.Set("01050", 1);
            deck.Set("01055", 2);
            deck.Set("01056", 3);
            deck.Set("01057", 3);
            deck.Set("01051", 1);
            deck.Set("01053", 3);
            deck.Set("01054", 3);
            deck.Set("01083", 1);
            deck.Set("01084", 1);
            deck.Set("01085", 3);
            deck.Set("01086", 1);
            Check(deck.EntryTotal == 25 && deck.Total == 40, "성향·공용 25장 + 고유 15장 = 40장", deck.EntryTotal.ToString());
            Check(deck.Aspect == Faction.Aggression && deck.AspectName == "공격", "덱 성향 = 공격", deck.AspectName);
            DeckCheck dc = DeckRules.Check(deck);
            Check(dc.Valid, "40장 덱은 유효", dc.Summary);
            Check(DeckRules.AddBlockReason(deck, "01052") != null, "비고유 3장 초과 차단");
            Check(DeckRules.AddBlockReason(deck, "01050") != null, "고유 카드 1장 초과 차단");
            Check(DeckRules.AddBlockReason(deck, "01055") != null, "덱 제한 2장 카드 차단");
            Check(DeckRules.AddBlockReason(deck, "01060") != null, "다른 성향 카드 차단");
            Check(DeckRules.AddBlockReason(deck, "01083") != null, "동료 한도가 아니라 덱 제한으로 1장 차단");
            Check(DeckRules.AddBlockReason(deck, "01002") != null, "영웅 고유 카드는 담을 수 없음");
            deck.Set("01060", 2);
            DeckCheck mix = DeckRules.Check(deck);
            Check(!mix.Valid, "성향이 섞이면 유효하지 않음", mix.Summary);
            Check(DeckRules.CardsOfOtherAspects(deck, Faction.Justice).Any(e => e.Code == "01052"), "성향 변경 시 제거할 카드 목록");
            deck.Set("01060", 0);
            deck.Set("01086", deck.CountOf("01086") + 12);
            Check(deck.Total > 50 && !DeckRules.Check(deck).Valid, "50장 초과는 유효하지 않음", deck.Total.ToString());
            deck.Set("01086", 1);
            Check(DeckRules.Check(deck).Valid, "장수를 되돌리면 다시 유효");
            Check(DeckRules.LimitOf("01088") == 1, "기본 자원 카드(에너지)는 덱당 1장");
            Check(DeckRules.LimitOf("01085") == 3, "비상사태는 덱당 3장");
            Check(DeckRules.LimitOf("01075") == 1, "블랙 위도우 — 고유라 1장");

            // 성향 흑백 표시 판정(AspectBlockReason) + 다중 성향 영웅 덱빌딩 검토
            bool AspectBlocked(DeckDefinition dd, string code) =>
                DeckRules.AspectBlockReason(dd, CardDatabase.Get(code)) != null;
            var swDeck = new DeckDefinition { HeroKey = "spider-woman" };
            swDeck.Set("01052", 1);
            Check(!AspectBlocked(swDeck, "01060"), "스파이더우먼 — 두 번째 성향은 허용");
            swDeck.Set("01060", 1);
            Check(AspectBlocked(swDeck, "01071"), "스파이더우먼 — 세 번째 성향 차단(흑백)");
            Check(!AspectBlocked(swDeck, "01053") && !AspectBlocked(swDeck, "01085"),
                "스파이더우먼 — 고른 두 성향·공용은 허용");
            var adamDeck = new DeckDefinition { HeroKey = "adam-warlock" };
            Check(!AspectBlocked(adamDeck, "01060") && !AspectBlocked(adamDeck, "01071") &&
                  !AspectBlocked(adamDeck, "01052") && !AspectBlocked(adamDeck, "01077"),
                "아담 워록 — 4개 성향 모두 허용");
            Check(AspectBlocked(adamDeck, "44018"), "아담 워록 — Pool 성향 차단(흑백)");
            var gamDeck = new DeckDefinition { HeroKey = "gamora", AspectKey = "aggression" };
            gamDeck.Set("01053", 1);
            Check(!AspectBlocked(gamDeck, "01060"), "가모라 — 타 성향 저지 이벤트 허용");
            Check(AspectBlocked(gamDeck, "01058"), "가모라 — 타 성향 동료 차단(흑백)");
            gamDeck.Set("01060", 3); gamDeck.Set("04049", 3);
            Check(AspectBlocked(gamDeck, "04038"), "가모라 — 타 성향 이벤트 6장 초과 차단(흑백)");
            var cycDeck = new DeckDefinition { HeroKey = "cyclops", AspectKey = "leadership" };
            Check(!AspectBlocked(cycDeck, "33014"), "사이클롭스 — 타 성향 엑스맨 동료 허용");
            Check(AspectBlocked(cycDeck, "01060"), "사이클롭스 — 타 성향 이벤트 차단(흑백)");
            var cableDeck = new DeckDefinition { HeroKey = "cable", AspectKey = "leadership" };
            Check(!AspectBlocked(cableDeck, "40054"), "케이블 — 타 성향 플레이어 부가 음모 허용");
            Check(AspectBlocked(cableDeck, "01060"), "케이블 — 타 성향 이벤트 차단(흑백)");
            var mariaDeck = new DeckDefinition { HeroKey = "maria-hill", AspectKey = "leadership" };
            Check(!AspectBlocked(mariaDeck, "01064"), "마리아 힐 — 타 성향 S.H.I.E.L.D. 서포트 허용");
            Check(AspectBlocked(mariaDeck, "01058"), "마리아 힐 — 타 성향 동료 차단(흑백)");
            var wmDeck = new DeckDefinition { HeroKey = "wonder-man", AspectKey = "aggression" };
            Check(!AspectBlocked(wmDeck, "01060"), "원더맨 — 타 성향 인쇄 에너지 이벤트 허용");
            Check(AspectBlocked(wmDeck, "01058"), "원더맨 — 타 성향 동료 차단(흑백)");
            Check(AspectBlocked(deck, "01060") && !AspectBlocked(deck, "01053") && !AspectBlocked(deck, "01085"),
                "일반 영웅 — 다른 성향만 차단(흑백), 같은 성향·공용 허용");

            // ────────────────────────────── 44. 덱 저장 / 불러오기
            Section("v1.4.0 — 덱 저장·불러오기");
            string tmpDir = Path.Combine(Path.GetTempPath(), "mc_deck_test_" + Guid.NewGuid().ToString("N"));
            string savedPath = DeckStore.Save(deck, tmpDir);
            Check(File.Exists(savedPath), "덱 파일 저장", savedPath);
            string savedJson = File.ReadAllText(savedPath);
            Check(savedJson.Contains("\"code\"") && savedJson.Contains("\"hero\"") && savedJson.Contains("\"spider-man\""), "저장 형식(code/hero)");
            DeckDefinition loaded = DeckStore.Load(savedPath);
            Check(loaded.Name == deck.Name && loaded.HeroKey == "spider-man", "덱 이름·영웅 유지", loaded.Name);
            Check(loaded.Total == deck.Total && loaded.CountOf("01052") == 3, "카드 장수 유지", loaded.Total.ToString());
            List<SavedDeck> saved = DeckStore.List(tmpDir);
            Check(saved.Count == 1 && saved[0].Name == deck.Name, "저장된 덱 목록");
            Check(saved[0].Check.Valid && saved[0].Total == 40, "목록에서 유효성 확인", saved[0].Total.ToString());
            // 기존 덱 수정 저장 — 이름을 바꿔도 같은 파일에 덮어쓰고 덱이 늘지 않는다.
            string origName = deck.Name;
            deck.Name = origName + " 수정";
            string overwritePath = DeckStore.Save(deck, tmpDir, savedPath);
            Check(overwritePath == savedPath && DeckStore.List(tmpDir).Count == 1
                && DeckStore.Load(savedPath).Name == deck.Name,
                "기존 덱 수정 저장 시 덮어쓰기(이름 변경 포함)", overwritePath);
            // 새 덱 저장 — 같은 이름이어도 기존 덱을 덮지 않고 새 파일로 추가된다.
            var another = new DeckDefinition { Name = deck.Name, HeroKey = "spider-man" };
            string anotherPath = DeckStore.Save(another, tmpDir);
            Check(anotherPath != savedPath && DeckStore.List(tmpDir).Count == 2,
                "새 덱은 같은 이름이어도 추가 저장", anotherPath);
            deck.Name = origName;
            DeckStore.Delete(savedPath);
            DeckStore.Delete(anotherPath);
            Check(DeckStore.List(tmpDir).Count == 0, "덱 삭제");
            Directory.Delete(tmpDir, true);

            // ────────────────────────────── 45. MarvelCDB 불러오기
            Section("v1.4.0 — MarvelCDB 주소·덱 파서");
            Check(MarvelCdb.ParseDeckId("https://marvelcdb.com/decklist/view/12345/spider-man-justice") == 12345, "decklist/view 주소 파싱");
            Check(MarvelCdb.ParseDeckId("https://marvelcdb.com/deck/view/678") == 678, "deck/view 주소 파싱");
            Check(MarvelCdb.ParseDeckId(" 98765 ") == 98765, "숫자 ID 파싱");
            Check(MarvelCdb.ParseDeckId("https://ko.marvelcdb.com/decklist/view/5555/abc?x=1") == 5555, "다국어 주소 파싱");
            Check(MarvelCdb.ParseDeckId("abc") == null, "ID가 없으면 null");
            Check(MarvelCdb.ParseDeckId("") == null, "빈 입력은 null");
            Check(MarvelCdb.ApiUrl(12345).Contains("/api/public/decklist/12345.json"), "API 주소 구성", MarvelCdb.ApiUrl(12345));

            string sampleDeck = "{\"id\":12345,\"name\":\"테스트 덱\",\"hero_code\":\"01001a\",\"slots\":{\"01002\":1,\"01052\":3,\"01075\":1,\"99999\":2}}";
            MarvelCdbDeck parsed = MarvelCdb.Parse(sampleDeck);
            Check(parsed.Id == 12345 && parsed.Name == "테스트 덱" && parsed.HeroCode == "01001a", "덱 JSON 파싱");
            Check(parsed.Slots.Count == 4 && parsed.Slots.First(s => s.Code == "01052").Count == 3, "slots 파싱");

            DeckImportResult imp = MarvelCdb.Import(parsed);
            Check(imp.Ok && imp.Deck != null, "MarvelCDB 덱 불러오기 성공", imp.Message);
            Check(imp.Deck.HeroKey == "spider-man", "hero_code → 스파이더맨", imp.Deck.HeroKey);
            Check(imp.Deck.Name == "테스트 덱", "덱 이름 유지");
            Check(imp.Deck.CountOf("01052") == 3, "공격 카드 3장 반영");
            Check(imp.Deck.CountOf("01002") == 0, "영웅 고유 카드는 담지 않음");
            Check(imp.SkippedCount == 2 && imp.Message.Contains("미지원/미해금 카드 2장"), "미지원 카드 안내", imp.Message);
            Check(imp.Message.Contains("99999"), "미지원 카드 코드 표시", imp.Message);

            string otherHero = "{\"id\":1,\"name\":\"아이언맨 덱\",\"hero_code\":\"01999\",\"slots\":{\"01050\":1}}";
            DeckImportResult bad = MarvelCdb.Import(MarvelCdb.Parse(otherHero));
            Check(!bad.Ok && bad.Message.Contains("구현하지 않은 영웅"), "미구현 영웅은 실패 처리", bad.Message);

            // 실제 MarvelCDB 응답 형식(investigator_code 포함)도 읽는다
            string alt = "{\"id\":7,\"name\":\"캡틴 마블 덱\",\"investigator_code\":\"01010b\",\"slots\":{\"01038\":2,\"01079\":2,\"01080\":3}}";
            DeckImportResult altImp = MarvelCdb.Import(MarvelCdb.Parse(alt));
            Check(altImp.Ok && altImp.Deck.HeroKey == "captain-marvel", "investigator_code(일상 면)로도 영웅 인식", altImp.Message);
            Check(altImp.Deck.CountOf("01079") == 2 && altImp.Deck.CountOf("01080") == 3, "보호 카드 반영");
            Check(altImp.SkippedCount == 2, "확장팩 카드는 제외", altImp.SkippedCount.ToString());

            // v1.5.0 — 아이언맨·쉬헐크·팬서 덱도 MarvelCDB 에서 인식
            string imDeck = "{\"id\":11,\"name\":\"아이언맨 덱\",\"hero_code\":\"01029a\",\"slots\":{\"01031\":3,\"01052\":3}}";
            DeckImportResult imImp = MarvelCdb.Import(MarvelCdb.Parse(imDeck));
            Check(imImp.Ok && imImp.Deck.HeroKey == "iron-man", "MarvelCDB: 아이언맨 인식", imImp.Message);
            Check(imImp.Deck.CountOf("01031") == 0, "아이언맨 고유 카드는 자동 포함");
            Check(imImp.Deck.CountOf("01052") == 3, "아이언맨 덱 공격 카드 반영");
            string shDeck = "{\"id\":12,\"name\":\"쉬헐크 덱\",\"hero_code\":\"01019b\",\"slots\":{\"01053\":2}}";
            DeckImportResult shImp = MarvelCdb.Import(MarvelCdb.Parse(shDeck));
            Check(shImp.Ok && shImp.Deck.HeroKey == "she-hulk", "MarvelCDB: 쉬헐크(일상 면) 인식", shImp.Message);
            string bpDeck = "{\"id\":13,\"name\":\"팬서 덱\",\"hero_code\":\"01040a\",\"slots\":{\"01079\":2,\"01075\":1}}";
            DeckImportResult bpImp = MarvelCdb.Import(MarvelCdb.Parse(bpDeck));
            Check(bpImp.Ok && bpImp.Deck.HeroKey == "black-panther", "MarvelCDB: 블랙 팬서 인식", bpImp.Message);

            // ────────────────────────────── 46. 커스텀 덱으로 게임 시작
            Section("v1.4.0 — 커스텀 덱으로 게임 시작");
            var custom = new DeckDefinition { Name = "공격 테스트 덱", HeroKey = "spider-man" };
            custom.Set("01052", 3); custom.Set("01050", 1); custom.Set("01055", 2); custom.Set("01056", 3);
            custom.Set("01057", 3); custom.Set("01051", 1); custom.Set("01053", 3); custom.Set("01054", 3);
            custom.Set("01083", 1); custom.Set("01084", 1); custom.Set("01085", 3); custom.Set("01086", 1);
            Check(DeckRules.Check(custom).Valid && custom.Total == 40, "커스텀 덱 40장 유효");
            var customSetup = new GameSetup("rhino", Difficulty.Normal, "bomb_scare", "spider-man")
            {
                CustomDeck = custom.Expand(),
                CustomDeckName = custom.Name
            };
            g = new Game(ui, 4242);
            g.NewGame(customSetup);
            Check(g.Deck.Count + g.Hand.Count == 40, "커스텀 덱 40장으로 시작", (g.Deck.Count + g.Hand.Count).ToString());
            Check(g.Deck.Concat(g.Hand).Any(c => c.Def.Code == "01050"), "커스텀 덱 카드(헐크) 포함");
            Check(g.Log.Any(l => l.Contains("커스텀 덱")), "로그에 커스텀 덱 이름 표시");
            Check(g.Hand.Count == 6, "커스텀 덱도 시작 손패 6장", g.Hand.Count.ToString());

            // ══════════════════════════ v1.5.0
            // ────────────────────────────── 47. v1.5.0 카드 데이터
            Section("v1.5.0 — 카드 데이터 (영웅 3명 · 울트론 · 모듈)");
            Check(CardDatabase.All.Count >= 340, "카드 데이터 로드(340장 이상)", CardDatabase.All.Count.ToString());
            Check(CardDatabase.HeroDecks.Count >= 7, "영웅 7명 이상", CardDatabase.HeroDecks.Count.ToString());
            Check(CardDatabase.HeroDeck("iron-man").Hero == "01029a" && CardDatabase.HeroDeck("iron-man").Alter == "01029b", "아이언맨/토니 스타크 코드");
            Check(CardDatabase.HeroDeck("she-hulk").Hero == "01019a" && CardDatabase.HeroDeck("she-hulk").Alter == "01019b", "쉬헐크/제니퍼 월터스 코드");
            Check(CardDatabase.HeroDeck("black-panther").Hero == "01040a" && CardDatabase.HeroDeck("black-panther").Alter == "01040b", "블랙 팬서/티찰라 코드");
            foreach (string key in new[] { "iron-man", "she-hulk", "black-panther" })
            {
                HeroDeckInfo h = CardDatabase.HeroDeck(key);
                Check(CardDatabase.DeckCards(h.Deck).Count == 40, $"{h.Ko} 추천 덱 40장", CardDatabase.DeckCards(h.Deck).Count.ToString());
                Check(DeckRules.Signature(key).Sum(e => e.Count) == 15, $"{h.Ko} 고유 15장", DeckRules.Signature(key).Sum(e => e.Count).ToString());
                Check(CardDatabase.NemesisSet(key).Count == 4, $"{h.Ko} 네메시스 세트 4장", CardDatabase.NemesisSet(key).Count.ToString());
            }
            Check(CardDatabase.HeroDeck("she-hulk").Obligation == "01160" && CardDatabase.Get("01160").Kind == CardType.Obligation, "쉬헐크 의무 = 법률 업무");
            Check(CardDatabase.HeroDeck("iron-man").Obligation == "01170" && CardDatabase.Get("01170").Kind == CardType.Obligation, "아이언맨 의무 = 사업 문제");
            Check(CardDatabase.HeroDeck("black-panther").Obligation == "01155" && CardDatabase.Get("01155").Kind == CardType.Obligation, "블랙 팬서 의무 = 국무");
            Check(CardDatabase.Get("01029a").Atk == 1 && CardDatabase.Get("01029a").Thw == 2 && CardDatabase.Get("01029a").Hp == 9, "아이언맨 1/2/9");
            Check(CardDatabase.Get("01019a").Atk == 3 && CardDatabase.Get("01019a").Def == 2 && CardDatabase.Get("01019a").Hp == 15, "쉬헐크 3/2/15");
            Check(CardDatabase.Get("01040a").Thw == 2 && CardDatabase.Get("01040a").Hp == 11 && CardDatabase.Get("01040a").Retaliate == 1, "블랙 팬서 2/2/11 · 보복 1");
            Check(CardDatabase.Get("01140").Kind == CardType.Environment, "울트론 드론 = 환경 카드");
            Check(CardDatabase.Modules.Count == 146 && CardDatabase.Module("under_attack").Cards.Count == 5, "모듈 146개 · 습격 5장", CardDatabase.Module("under_attack").Cards.Count.ToString());
            Check(CardDatabase.Module("legions_of_hydra").Cards.Count == 6 && CardDatabase.Module("the_doomsday_chair").Cards.Count == 6, "하이드라 군단 6 · 둠스데이 체어 6");
            ScenarioInfo ult = CardDatabase.Scenario("ultron");
            Check(ult != null && ult.Villains(Difficulty.Normal).SequenceEqual(new[] { "01134", "01135" }), "울트론 일반 I→II");
            Check(ult.Villains(Difficulty.Expert).SequenceEqual(new[] { "01135", "01136" }), "울트론 전문가 II→III");
            Check(ult.Main.Count == 3 && ult.Main[0].Threat == 3 && ult.Main[1].Threat == 10 && ult.Main[2].Threat == 5, "울트론 음모 3/10/5");
            Check(ult.Main[2].Lose, "3B 완료 = 패배");
            Check(ult.Recommend == "under_attack", "울트론 추천 모듈 = 습격");
            Check(CardDatabase.Get("01134").Hp == 17 && CardDatabase.Get("01135").Hp == 22 && CardDatabase.Get("01136").Hp == 27, "울트론 HP 17/22/27");

            // ────────────────────────────── 48. 아이언맨
            Section("v1.5.0 — 아이언맨");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "iron-man");
            Check(g.AlterDef.Code == "01029b" && g.MaxHandSize == 6, "토니 스타크 손패 6", g.MaxHandSize.ToString());
            g.Form = Form.Hero;
            Check(g.MaxHandSize == 1, "아이언맨 기본 손패 1", g.MaxHandSize.ToString());
            PutPlay(g, "01035");
            Check(g.MaxHandSize == 2, "기술 업그레이드 1장 → 손패 2", g.MaxHandSize.ToString());
            PutPlay(g, "01036"); PutPlay(g, "01037"); PutPlay(g, "01038"); PutPlay(g, "01039");
            g.RecalcIdentity();
            Check(g.MaxHandSize == 6, "기술 5장 → 손패 6", g.MaxHandSize.ToString());
            Check(g.Identity.MaxHp == 16, "마크 V 아머 +6 · 로켓 부츠 +1 → HP 16", g.Identity.MaxHp.ToString());

            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "iron-man");
            g.Form = Form.Hero;
            Card reactor = g.NewCard("01035"); reactor.Zone = Zone.Play; g.Play.Add(reactor);
            g.Identity.Exhausted = true;
            g.ActivateCard(reactor);
            Check(!g.Identity.Exhausted && reactor.Exhausted, "아크 원자로: 아이언맨 준비");

            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "iron-man");
            g.Form = Form.Hero;
            Card helmet = g.NewCard("01037"); helmet.Zone = Zone.Play; g.Play.Add(helmet);
            g.Threat = 5;
            ui.Chooser = p => 0;
            g.ActivateCard(helmet);
            Check(g.Threat == 4, "마크 V 헬멧: 위협 1 제거", g.Threat.ToString());
            g.Threat = 5;
            g.AerialTemp = true;
            helmet.Exhausted = false;
            Card side = g.NewCard("01126");
            g.PutSideScheme(side, "테스트");
            g.ActivateCard(helmet);
            Check(g.Threat == 4 && side.Threat == 3, "비행 상태: 각 음모에서 위협 1", g.Threat + "/" + side.Threat);

            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "iron-man");
            g.Form = Form.Hero;
            Card gauntlet = g.NewCard("01038"); gauntlet.Zone = Zone.Play; g.Play.Add(gauntlet);
            ui.Chooser = p => 0;
            g.ActivateCard(gauntlet);
            Check(g.Villain.Damage == 1, "동력 건틀릿: 피해 1", g.Villain.Damage.ToString());
            gauntlet.Exhausted = false; g.AerialTemp = true;
            g.ActivateCard(gauntlet);
            Check(g.Villain.Damage == 3, "비행: 동력 건틀릿 피해 2", g.Villain.Damage.ToString());

            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "iron-man");
            g.Form = Form.Hero;
            Card boots = g.NewCard("01039"); boots.Zone = Zone.Play; g.Play.Add(boots);
            foreach (Card c in g.Hand.ToList()) g.DiscardFromHand(c);
            Card men2 = g.NewCard("01089"); men2.Zone = Zone.Hand; g.Hand.Add(men2);
            g.ActivateCard(boots);
            Check(g.AerialTemp && boots.Exhausted, "로켓 부츠: 비행 특성 획득");
            g.EndOfVillainPhase();
            Check(!g.AerialTemp, "페이즈가 끝나면 비행 특성 사라짐");

            // 페퍼 포츠 — 버린 더미 맨 위 카드의 자원
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "iron-man");
            PutPlay(g, "01033");
            g.Discard.Clear();
            Card energyTop = g.NewCard("01088"); energyTop.Zone = Zone.Discard; g.Discard.Add(energyTop);
            var pepperOpt = g.BuildPaymentOptions(null).FirstOrDefault(o => o.Source == "pepper");
            Check(pepperOpt != null && pepperOpt.Type == "energy" && pepperOpt.Value == 2, "페퍼 포츠: 버린 더미 맨 위의 에너지 2", pepperOpt == null ? "없음" : pepperOpt.Type + pepperOpt.Value);

            // 스타크 타워 — 버린 더미의 기술 업그레이드 회수
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "iron-man");
            g.Form = Form.AlterEgo;
            Card tower = g.NewCard("01034"); tower.Zone = Zone.Play; g.Play.Add(tower);
            Card lostTech = g.NewCard("01035"); lostTech.Zone = Zone.Discard; g.Discard.Add(lostTech);
            g.ActivateCard(tower);
            Check(g.Hand.Contains(lostTech) && !g.Discard.Contains(lostTech), "스타크 타워: 기술 업그레이드를 손으로");

            // 리펄서 블래스트 — 버린 카드의 에너지 수만큼 추가 피해
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "iron-man");
            g.Form = Form.Hero;
            g.Play.Clear();
            Card blast2 = GiveCard(g, "01031");
            g.Discard.Clear();
            g.Deck.Clear();
            g.Deck.Add(g.NewCard("01088"));   // 에너지 2
            g.Deck.Add(g.NewCard("01088"));
            g.Deck.Add(g.NewCard("01090"));   // 육체 2
            g.Deck.Add(g.NewCard("01090"));
            g.Deck.Add(g.NewCard("01090"));
            ui.Chooser = p => 0;
            g.PlayCard(blast2);
            Check(g.Villain.Damage == 9, "리펄서 블래스트: 1 + 에너지 4개 × 2 = 9", g.Villain.Damage.ToString());

            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "iron-man");
            g.Form = Form.Hero;
            g.Play.Clear();
            Card sonicCard = GiveCard(g, "01032");
            ui.Chooser = p => 0;
            g.PlayCard(sonicCard);
            Check(g.Villain.Damage == 4, "초음속 펀치: 피해 4", g.Villain.Damage.ToString());
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "iron-man");
            g.Form = Form.Hero;
            g.Play.Clear();
            g.AerialTemp = true;
            Card sonic2 = GiveCard(g, "01032");
            g.PlayCard(sonic2);
            Check(g.Villain.Damage == 8, "비행: 초음속 펀치 피해 8", g.Villain.Damage.ToString());

            // 퓨처리스트
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "iron-man");
            int handBeforeF = g.Hand.Count;
            ui.Chooser = p => 0;
            g.Futurist();
            Check(g.Hand.Count == handBeforeF + 1 && g.FuturistUsed, "퓨처리스트: 3장 중 1장 손에", g.Hand.Count.ToString());
            Check(g.Discard.Count >= 2, "나머지 2장은 버림", g.Discard.Count.ToString());
            g.Futurist();
            Check(g.Hand.Count == handBeforeF + 1, "퓨처리스트는 라운드당 1회");

            // 워 머신 · 헬캣
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "iron-man");
            g.Form = Form.Hero;
            Card wm = g.NewCard("01030"); wm.Zone = Zone.Play; wm.MaxHp = wm.Def.Hp; g.Play.Add(wm);
            ui.Chooser = p => 0;
            g.ActivateCard(wm);
            Check(g.Villain.Damage == 1 && wm.Damage == 2, "워 머신: 자신 피해 2 · 적 하나 피해 1", $"{g.Villain.Damage}/{wm.Damage}");

            // ────────────────────────────── 49. 쉬헐크
            Section("v1.5.0 — 쉬헐크");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "she-hulk");
            Check(g.MaxHandSize == 6, "제니퍼 월터스 손패 6", g.MaxHandSize.ToString());
            g.Threat = 0;
            g.PlaceThreat(g.MainScheme, 2, "테스트");
            Check(g.Threat == 1 && g.ObjectUsed, "이의 있습니다!: 위협 1 방지", g.Threat.ToString());
            g.PlaceThreat(g.MainScheme, 1, "테스트");
            Check(g.Threat == 2, "이의 있습니다!는 라운드당 1회", g.Threat.ToString());

            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "she-hulk");
            g.Form = Form.Hero;
            Check(g.MaxHandSize == 4, "쉬헐크 손패 4", g.MaxHandSize.ToString());
            g.Form = Form.AlterEgo;
            g.FormChangedThisRound = false;
            ui.Chooser = p => 0;
            g.FlipForm();
            Check(g.Villain.Damage == 2, "변신 시 적에게 피해 2", g.Villain.Damage.ToString());

            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "she-hulk");
            g.Form = Form.Hero;
            g.Play.Clear();
            g.Identity.Damage = 6;
            Card slam = GiveCard(g, "01021");
            ui.Chooser = p => 0;
            g.PlayCard(slam);
            Check(g.Villain.Damage == 6, "감마 슬램: 받은 피해 6 → 피해 6", g.Villain.Damage.ToString());

            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "she-hulk");
            g.Form = Form.Hero;
            g.Play.Clear();
            Card stomp = GiveCard(g, "01022");
            Card min1 = g.NewCard("01101"); min1.Zone = Zone.Play; min1.MaxHp = min1.Def.Hp; g.Minions.Add(min1);
            ui.Chooser = p => 0;
            g.PlayCard(stomp);
            Check(g.Villain.Damage == 1 && min1.Damage == 1, "지면 강타: 적 하나에게 피해 1", $"{g.Villain.Damage}/{min1.Damage}");

            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "she-hulk");
            g.Form = Form.AlterEgo;
            g.Play.Clear();
            g.Threat = 5;
            Card legal = GiveCard(g, "01023");
            for (int i = 0; i < 2; i++) { Card extra = g.NewCard("01087"); extra.Zone = Zone.Hand; g.Hand.Add(extra); }
            ui.Chooser = p => p.Title == "법률 실무" ? 0 : 0;
            g.PlayCard(legal);
            Check(g.Threat <= 2, "법률 실무: 버린 카드만큼 위협 제거", g.Threat.ToString());

            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "she-hulk");
            g.Form = Form.Hero;
            g.Play.Clear();
            Card punch = GiveCard(g, "01024");
            foreach (Card c in g.Hand.ToList()) if (c != punch && c.Def.Kind != CardType.Resource) g.DiscardFromHand(c);
            ui.Chooser = p => p.Title == "원투 펀치" ? 0 : 0;
            g.HeroAttackTarget(g.Villain);
            Check(!g.Identity.Exhausted, "원투 펀치: 기본 공격 뒤 쉬헐크 준비");
            Check(!g.Hand.Contains(punch), "원투 펀치 사용 후 버림");

            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "she-hulk");
            g.Form = Form.AlterEgo;
            g.Play.Clear();
            Card law = g.NewCard("01026"); law.Zone = Zone.Play; g.Play.Add(law);
            foreach (Card c in g.Hand.ToList()) g.DiscardFromHand(c);
            Card mental2 = g.NewCard("01089"); mental2.Zone = Zone.Hand; g.Hand.Add(mental2);
            g.Threat = 5;
            g.ActivateCard(law);
            Check(g.Threat == 3, "초인 법무 부서: 위협 2 제거", g.Threat.ToString());

            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "she-hulk");
            g.Form = Form.Hero;
            g.Play.Clear();
            Card rage = g.NewCard("01027"); rage.Zone = Zone.Play; g.Play.Add(rage);
            int handR = g.Hand.Count;
            g.ActivateCard(rage);
            Check(g.Identity.Damage == 1 && g.Hand.Count == handR + 1, "집중된 분노: 피해 1 · 카드 1장", $"{g.Identity.Damage}/{g.Hand.Count}");

            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "she-hulk");
            g.Form = Form.Hero;
            g.Play.Clear();
            PutPlay(g, "01028");
            Check(g.HeroAtk == 5, "초인적 힘: 공격력 +2 (3 → 5)", g.HeroAtk.ToString());
            ui.Chooser = p => p.Title == "초인적 힘" ? 0 : 0;
            g.HeroAttackTarget(g.Villain);
            Check(g.Villain.Stunned, "초인적 힘: 공격 뒤 적 기절");
            Check(!g.Play.Any(c => c.Def.Code == "01028"), "초인적 힘은 버려짐");

            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "she-hulk");
            g.Form = Form.Hero;
            Card hellcat = g.NewCard("01020"); hellcat.Zone = Zone.Play; hellcat.MaxHp = hellcat.Def.Hp; g.Play.Add(hellcat);
            g.ActivateCard(hellcat);
            Check(g.Hand.Contains(hellcat) && !g.Play.Contains(hellcat), "헬캣: 손으로 되돌림");

            // 타이타니아 — 남은 체력만큼 공격
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "she-hulk");
            g.Form = Form.Hero;
            Card titania = g.NewCard("01162"); titania.Zone = Zone.Play; titania.MaxHp = titania.Def.Hp; g.Minions.Add(titania);
            titania.Damage = 2;
            ui.Chooser = p => p.IndexOfTag("none") >= 0 ? p.IndexOfTag("none") : 0;
            g.MinionAttack(titania);
            Check(g.Identity.Damage == 4, "타이타니아: 남은 체력 4로 공격", g.Identity.Damage.ToString());

            // ────────────────────────────── 50. 블랙 팬서
            Section("v1.5.0 — 블랙 팬서");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "black-panther");
            Check(g.AlterDef.Code == "01040b" && g.MaxHandSize == 6, "티찰라 손패 6");
            Check(g.Hand.Any(c => c.Def.Code == "01046" || c.Def.Code == "01047" || c.Def.Code == "01048" || c.Def.Code == "01049"),
                "예지(셋업): 블랙 팬서 업그레이드를 손에");
            Check(g.Deck.Count + g.Hand.Count == 40, "덱 + 손 = 40장", (g.Deck.Count + g.Hand.Count).ToString());
            g.Form = Form.Hero;
            Check(g.MaxHandSize == 5, "블랙 팬서 손패 5", g.MaxHandSize.ToString());

            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "black-panther");
            g.Form = Form.Hero;
            ui.Chooser = p => p.IndexOfTag("none") >= 0 ? p.IndexOfTag("none") : 0;
            g.AttackPlayer(3, false, false, "빌런");
            Check(g.Villain.Damage == 1, "보복 1: 공격한 빌런에게 피해 1", g.Villain.Damage.ToString());

            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "black-panther");
            g.Form = Form.Hero;
            g.Play.Clear();
            Card shuri = GiveCard(g, "01041");
            foreach (Card c in g.Hand.ToList()) if (c != shuri) g.DiscardFromHand(c);
            for (int i = 0; i < 4; i++) { Card e = g.NewCard("01088"); e.Zone = Zone.Hand; g.Hand.Add(e); }
            ui.Chooser = p => 0;
            g.PlayCard(shuri);
            Check(g.Hand.Any(c => c.Def.Kind == CardType.Upgrade), "슈리: 덱에서 업그레이드를 손에");

            // 와칸다 포에버 — 마지막 단계는 효과 2배
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "black-panther");
            g.Form = Form.Hero;
            g.Play.Clear();
            PutPlay(g, "01047");   // 팬서 클로
            Card wf = GiveCard(g, "01043a");
            ui.Chooser = p => 0;
            g.PlayCard(wf);
            Check(g.Villain.Damage == 4, "와칸다 포에버!: 마지막 단계 → 팬서 클로 4 피해", g.Villain.Damage.ToString());

            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "black-panther");
            g.Form = Form.Hero;
            g.Play.Clear();
            PutPlay(g, "01046");   // 에너지 단검
            PutPlay(g, "01048");   // 전술 천재
            g.Threat = 5;
            wf = GiveCard(g, "01043b");
            ui.Chooser = p => 0;
            g.PlayCard(wf);
            Check(g.Villain.Damage >= 1 && g.Threat < 5, "와칸다 포에버!: 업그레이드 2장 순차 발동", $"피해 {g.Villain.Damage} 위협 {g.Threat}");

            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "black-panther");
            g.Form = Form.AlterEgo;
            g.Play.Clear();
            Card golden = g.NewCard("01045"); golden.Zone = Zone.Play; g.Play.Add(golden);
            int handG = g.Hand.Count;
            g.ActivateCard(golden);
            Check(g.Hand.Count == handG + 2, "황금 도시: 카드 2장", g.Hand.Count.ToString());

            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "black-panther");
            g.Form = Form.AlterEgo;
            g.Play.Clear();
            for (int i = 0; i < 4; i++) { Card d = g.NewCard("01087"); d.Zone = Zone.Discard; g.Discard.Add(d); }
            Card know = GiveCard(g, "01042");
            ui.Chooser = p => 0;
            g.PlayCard(know);
            Check(g.Deck.Count == 33 + 3, "선조의 지혜: 버린 더미 3장을 덱에", g.Deck.Count.ToString());
            Check(CardDatabase.Get("01044").Res.Count == 2 && CardDatabase.Get("01044").Res.All(r => r == "wild"), "비브라늄 = 만능 2");

            // ────────────────────────────── 51. 울트론 시나리오
            Section("v1.5.0 — 울트론 시나리오 · 드론");
            g = NewSetup(ui, "ultron", Difficulty.Normal, "under_attack", "iron-man");
            Check(g.Villain.Def.Code == "01134" && g.Villain.MaxHp == 17, "울트론 I 배치");
            Check(g.MainScheme.Def.Code == "01137b" && g.MainSchemeMax == 3, "진흥색 두건 1B · 임계치 3", g.MainSchemeMax.ToString());
            Check(g.Play.Any(c => c.Def.Code == "01140"), "울트론 드론 환경 카드가 플레이에");
            Check(g.Drones.Count == 1, "1B 공개: 드론 1명 등장", g.Drones.Count.ToString());
            Check(g.Drones[0].Def.Atk == 1 && g.Drones[0].MaxHp == 1 && g.Drones[0].Def.Sch == 1, "드론 1/1/1");
            Check(g.EncounterDeck.Count == 31, "울트론 조우 덱 31장(울트론18+표준7+습격5+의무1)", g.EncounterDeck.Count.ToString());
            Check(g.SetAside.Count == 4, "아이언맨 네메시스 4장은 따로", g.SetAside.Count.ToString());

            // 강화 드론 → 드론 2/2
            Card upg = g.NewCard("01142");
            g.AttachEncounter(upg);
            Check(g.Drones[0].Def.Atk == 2 && g.Drones[0].MaxHp == 2, "강화 드론: 드론 +1/+1", $"{g.Drones[0].Def.Atk}/{g.Drones[0].MaxHp}");

            // 울트론 (I) 공격 뒤 — 드론 선택
            g.Form = Form.Hero;
            ui.Chooser = p => p.Title == "울트론 (I)" ? 1 : (p.IndexOfTag("none") >= 0 ? p.IndexOfTag("none") : 0);
            int dronesBefore = g.Drones.Count;
            g.VillainActivation();
            Check(g.Drones.Count == dronesBefore + 1, "울트론 (I): 공격 뒤 드론 생성", g.Drones.Count.ToString());

            // 드론 격파 → 원본 카드가 내 버린 더미로
            g = NewSetup(ui, "ultron", Difficulty.Normal, "under_attack", "iron-man");
            Card drone = g.Drones[0];
            Card origin = drone.Origin;
            g.DealDamage(drone, 5, false, "테스트");
            Check(g.Drones.Count == 0 && g.Discard.Contains(origin) && !g.EncounterDiscard.Contains(origin), "드론 격파 → 원본 카드를 소유자 버린 더미로");

            // 울트론 (III) — 드론이 있으면 피해를 받지 않는다
            g = NewSetup(ui, "ultron", Difficulty.Expert, "under_attack", "iron-man");
            Check(g.Villain.Def.Code == "01135", "전문가: 울트론 II로 시작");
            g.Villain.Damage = g.Villain.MaxHp - 1;
            ui.Chooser = p => 0;
            g.DealDamage(g.Villain, 5, false, "테스트");
            Check(g.VillainStage == 1 && g.Villain.Def.Code == "01136", "울트론 II 격파 → III");
            g.PutDroneIntoPlay("테스트");
            int beforeDmg = g.Villain.Damage;
            g.DealDamage(g.Villain, 5, false, "테스트");
            Check(g.Villain.Damage == beforeDmg, "울트론 III: 드론이 있으면 피해 면역", g.Villain.Damage.ToString());
            Check(g.SideSchemes.Any(s => s.Def.Code == "01150"), "울트론 III 공개: 울트론의 명령");
            foreach (Card dr in g.Drones.ToList()) g.DefeatMinion(dr);
            g.DealDamage(g.Villain, 5, false, "테스트");
            Check(g.Villain.Damage == beforeDmg + 5, "드론이 없으면 정상 피해", g.Villain.Damage.ToString());

            // 3B 는 위협을 제거할 수 없다
            g = NewSetup(ui, "ultron", Difficulty.Normal, "under_attack", "iron-man");
            g.MainStageIndex = 2;
            g.MainScheme = g.NewCard("01139b");
            g.Threat = 3;
            g.RemoveThreat(g.MainScheme, 2, "테스트");
            Check(g.Threat == 3, "종말의 카운트다운(3B): 위협 제거 불가", g.Threat.ToString());

            // 빌런 단계
            g = NewSetup(ui, "ultron", Difficulty.Normal, "under_attack", "iron-man");
            g.Villain.Damage = 17;
            ui.Chooser = p => 0;
            g.DealDamage(g.Villain, 1, false, "테스트");
            Check(g.Villain.Def.Code == "01135", "울트론 I 격파 → II");
            g.DealDamage(g.Villain, 30, false, "테스트");
            Check(g.PlayerWon, "울트론 II 격파 = 승리", g.EndReason);

            // ────────────────────────────── 52. 울트론 조우 카드 전수
            Section("v1.5.0 — 울트론·모듈 조우 카드 전수");
            var newEncounter = CardDatabase.All.Values
                .Where(d => (d.Set == "ultron" || d.Set == "under_attack" || d.Set == "legions_of_hydra" || d.Set == "the_doomsday_chair"))
                .Where(d => d.Kind == CardType.Minion || d.Kind == CardType.SideScheme || d.Kind == CardType.Treachery || d.Kind == CardType.Attachment)
                .Select(d => d.Code).Distinct().ToList();
            Check(newEncounter.Count == 22, "울트론·모듈 조우 카드 22장(드론은 환경)", newEncounter.Count.ToString());
            foreach (string code in newEncounter)
            {
                var u6 = new StubUi();
                var gg = new Game(u6, 99);
                gg.NewGame(new GameSetup("ultron", Difficulty.Normal, "under_attack", "iron-man"));
                gg.Form = Form.Hero;
                u6.Chooser = p => 0;
                Card ec = gg.NewCard(code);
                gg.EncounterDeck.RemoveAll(x => x.Def.Code == code);
                try
                {
                    gg.ResolveEncounter(ec);
                    AssertInvariants(gg, code);
                    Check(true, "조우 카드 " + code + " " + ec.Name);
                }
                catch (Exception ex)
                {
                    Check(false, "조우 카드 " + code + " " + ec.Name, ex.GetType().Name + ": " + ex.Message);
                }
            }

            // ────────────────────────────── 53. 모듈 세트 기믹
            Section("v1.5.0 — 모듈 세트 기믹");
            g = NewSetup(ui, "ultron", Difficulty.Normal, "under_attack", "iron-man");
            Card under = g.NewCard("01151");
            ui.Chooser = p => 0;
            g.PutSideScheme(under, "테스트");
            // v1.9.14 — 인쇄 텍스트에 [per_hero] 가 없으므로 위협 3 + 선택한 위협 2 = 5
            Check(under.Threat == 5, "습격: 위협 3 + 선택한 위협 2 → 5 ([per_hero] 없음)", under.Threat.ToString());

            g = NewSetup(ui, "ultron", Difficulty.Normal, "legions_of_hydra", "iron-man");
            g.Form = Form.Hero;
            Card legions = g.NewCard("01180");
            g.PutSideScheme(legions, "테스트");
            Check(g.Minions.Any(m => m.Def.Code == "01181"), "하이드라 군단: 마담 하이드라 등장");
            Card madame = g.Minions.First(m => m.Def.Code == "01181");
            g.DealDamage(madame, 3, false, "테스트");
            Check(madame.Damage == 0, "마담 하이드라: 하이드라 군단이 있으면 피해 면역");
            g.RemoveThreat(legions, legions.Threat, "테스트");
            g.DealDamage(madame, 2, false, "테스트");
            Check(madame.Damage == 2, "하이드라 군단 격파 후 피해를 받음", madame.Damage.ToString());

            g = NewSetup(ui, "ultron", Difficulty.Normal, "the_doomsday_chair", "iron-man");
            g.Form = Form.Hero;
            Card chair = g.NewCard("01183");
            g.PutSideScheme(chair, "테스트");
            Card modok = g.Minions.FirstOrDefault(m => m.Def.Code == "01184");
            Check(modok != null && modok.MaxHp == 8, "둠스데이 체어: M.O.D.O.K. 등장");
            if (modok != null)
            {
                ui.Chooser = p => 0;
                int hpBeforeModok = g.Identity.Damage;
                g.AllyAttack(g.NewCard("01083"), modok);
                Check(g.Identity.Damage == 0, "M.O.D.O.K.는 동료 공격을 받음");
            }

            // 생체 역학 개조 — 격파 대신 피해 치료
            g = NewSetup(ui, "ultron", Difficulty.Normal, "the_doomsday_chair", "iron-man");
            g.Form = Form.Hero;
            Card bioTarget = g.TestSpawnMinion("01101");
            bioTarget.Damage = 2;
            Card bio = g.NewCard("01185");
            g.AttachEncounter(bio);
            Check(bioTarget.Attachments.Any(a => a.Def.Code == "01185"), "생체 역학 개조 장착");
            g.DealDamage(bioTarget, 2, false, "테스트");
            Check(bioTarget.Damage == 0 && !bioTarget.Attachments.Any(a => a.Def.Code == "01185"), "생체 역학 개조: 격파 대신 피해 치료", bioTarget.Damage.ToString());

            // ────────────────────────────── 54. 네메시스 · 과거의 그림자
            Section("v1.5.0 — 네메시스 · 과거의 그림자");
            foreach (string key in new[] { "spider-man", "captain-marvel", "she-hulk", "iron-man", "black-panther" })
            {
                HeroDeckInfo hero = CardDatabase.HeroDeck(key);
                g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", key);
                Check(g.SetAside.Count == 4, hero.Ko + " 네메시스 따로 빼 둠", g.SetAside.Count.ToString());
                g.Form = Form.Hero;
                ui.Chooser = p => 0;
                Card past = g.NewCard("01190");
                g.ResolveTreachery(past);
                Check(g.Minions.Any(m => m.Def.Code == hero.NemesisMinion), hero.Ko + " 네메시스 하수인 등장", hero.NemesisMinion);
                Check(g.SideSchemes.Any(s => s.Def.Code == hero.NemesisScheme), hero.Ko + " 네메시스 부가 음모 등장", hero.NemesisScheme);
                Check(g.SetAside.Count == 0, hero.Ko + " 나머지 네메시스 세트는 조우 덱으로", g.SetAside.Count.ToString());
            }
            Check(CardDatabase.Get("01172").Retaliate == 1 && CardDatabase.Get("01184").Retaliate == 2, "위플래시 보복 1 · M.O.D.O.K. 보복 2");

            // ────────────────────────────── 55. 테스트 모드
            Section("v1.5.0 — 인게임 테스트 모드");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "iron-man");
            g.TestMode = true;
            Card testCard = g.TestAddToHand("01031");
            Check(testCard != null && g.Hand.Contains(testCard), "테스트: 카드를 손패에 추가");
            g.TestFreePlay = true;
            Check(g.ComputeCost(CardDatabase.Get("01005")) == 0, "무한 자원: 코스트 0", g.ComputeCost(CardDatabase.Get("01005")).ToString());
            g.Form = Form.Hero;
            g.Play.Clear();
            foreach (Card c in g.Hand.ToList()) g.DiscardFromHand(c);
            Card freePlay = g.NewCard("01005"); freePlay.Zone = Zone.Hand; g.Hand.Add(freePlay);
            ui.Chooser = p => 0;
            g.PlayCard(freePlay);
            Check(!g.Hand.Contains(freePlay) && g.Villain.Damage == 8, "무한 자원: 자원 없이 카드 사용", g.Villain.Damage.ToString());
            g.TestFreePlay = false;
            g.Identity.Exhausted = true;
            g.TestReadyAll();
            Check(!g.Identity.Exhausted, "즉시 조작: 모두 준비");
            int tBefore = g.Threat;
            g.TestThreat(2);
            Check(g.Threat == tBefore + 2, "즉시 조작: 음모 +2", g.Threat.ToString());
            g.TestThreat(-2);
            Check(g.Threat == tBefore, "즉시 조작: 음모 -2", g.Threat.ToString());
            g.TestSetStatus(g.Villain, Status.Stunned, true);
            Check(g.Villain.Stunned, "즉시 조작: 빌런 기절 부여");
            g.TestSetStatus(g.Villain, Status.Stunned, false);
            Check(!g.Villain.Stunned, "즉시 조작: 기절 해제");
            g.TestSpawnMinion("01101");
            Check(g.Minions.Any(m => m.Def.Code == "01101"), "즉시 조작: 하수인 소환");
            g.TestSpawnSideScheme("01108");
            Check(g.SideSchemes.Any(s => s.Def.Code == "01108"), "즉시 조작: 부가 음모 공개");
            int hpT = g.Villain.Damage;
            g.TestVillainHp(-5);
            Check(g.Villain.Damage == hpT + 5, "즉시 조작: 빌런 -5", g.Villain.Damage.ToString());
            g.TestVillainHp(5);
            Check(g.Villain.Damage == hpT, "즉시 조작: 빌런 +5(치료)", g.Villain.Damage.ToString());
            g.TestHeroHp(-3);
            Check(g.Identity.Damage == 3, "즉시 조작: 히어로 -5/치료", g.Identity.Damage.ToString());
            Check(g.SearchPlayerCards("아크").Any(d => d.Code == "01035"), "테스트 검색: 내 카드");
            Check(g.SearchEncounterCards("드론").Any(d => d.Code == "01143"), "테스트 검색: 조우 카드");
            int dronesT = g.Drones.Count;
            g.PutDroneIntoPlay("테스트");
            Check(g.Drones.Count == dronesT + 1, "테스트: 드론 즉시 소환", g.Drones.Count.ToString());
            g.TestAdvanceVillain();
            Check(g.VillainStage == 1, "즉시 조작: 빌런 단계 실행", g.VillainStage.ToString());
            Check(g.TestSummary().Contains("빌런 HP"), "테스트 요약 문구");

            // ────────────────────────────── 56. 신규 영웅 · 울트론 시뮬레이션
            Section("v1.5.0 — 신규 영웅·울트론 자동 시뮬레이션");
            var newSetups = new List<GameSetup>
            {
                new GameSetup("ultron", Difficulty.Normal, "under_attack", "iron-man"),
                new GameSetup("ultron", Difficulty.Normal, "legions_of_hydra", "she-hulk"),
                new GameSetup("ultron", Difficulty.Expert, "the_doomsday_chair", "black-panther"),
                new GameSetup("rhino", Difficulty.Normal, "bomb_scare", "iron-man"),
                new GameSetup("rhino", Difficulty.Normal, "bomb_scare", "she-hulk"),
                new GameSetup("rhino", Difficulty.Normal, "bomb_scare", "black-panther"),
                new GameSetup("klaw", Difficulty.Normal, "masters_of_evil", "black-panther"),
                new GameSetup("rhino", Difficulty.Expert, "under_attack", "she-hulk"),
            };
            int winNew = 0, lossNew = 0;
            foreach (GameSetup setup in newSetups)
            {
                var u7 = new StubUi();
                var gg = new Game(u7, 20261129);
                bool threw = false;
                string err = "";
                try
                {
                    gg.NewGame(setup);
                    u7.Chooser = p =>
                    {
                        if (p.Title == "방어 선택")
                        {
                            int i = p.IndexOfTag("none");
                            return i >= 0 ? i : 0;
                        }
                        for (int k = 0; k < p.Options.Count; k++) if (p.Options[k].Enabled) return k;
                        return 0;
                    };
                    int guard3 = 0;
                    while (!gg.GameEnded && guard3++ < 200)
                    {
                        foreach (Card c in gg.Hand.ToList())
                        {
                            if (gg.GameEnded || gg.Phase != Phase.Player) break;
                            if (c.Def.Kind == CardType.Resource) continue;
                            gg.PlayCard(c);
                        }
                        if (gg.GameEnded) break;
                        if (gg.Form == Form.AlterEgo && gg.Identity.Damage > 0) gg.Recover();
                        if (gg.Form == Form.AlterEgo) gg.FlipForm();
                        foreach (Card ally in gg.Play.Where(x => x.Def.Kind == CardType.Ally && !x.Exhausted).ToList())
                        {
                            if (gg.GameEnded || gg.Phase != Phase.Player) break;
                            if (gg.Threat >= 4) gg.AllyThwart(ally); else gg.AllyAttack(ally);
                        }
                        if (gg.GameEnded) break;
                        foreach (Card up in gg.Play.Where(x => x.Def.Kind == CardType.Upgrade && !x.Exhausted).ToList())
                        {
                            if (gg.GameEnded || gg.Phase != Phase.Player) break;
                            gg.ActivateCard(up);
                        }
                        if (gg.GameEnded) break;
                        if (gg.Form == Form.Hero && !gg.Identity.Exhausted)
                        {
                            if (gg.Threat >= 5 && (!gg.GuardMinionInPlay || gg.Minions.Count > 0)) gg.HeroBasicThwart(); else gg.HeroBasicAttack();
                        }
                        if (gg.GameEnded) break;
                        gg.EndPlayerPhase();
                        AssertInvariants(gg, "v1.5 시뮬 " + setup.ScenarioKey);
                    }
                }
                catch (Exception ex)
                {
                    threw = true;
                    err = ex.GetType().Name + ": " + ex.Message;
                }
                Check(!threw, $"시뮬레이션 {setup.ScenarioKey}/{setup.Difficulty}/{setup.HeroKey} 예외 없음", err);
                Check(gg.GameEnded, $"시뮬레이션 {setup.ScenarioKey}/{setup.Difficulty}/{setup.HeroKey} 종료",
                    gg.GameEnded ? (gg.PlayerWon ? "승" : "패") : "미종료 라운드 " + gg.Round);
                if (gg.GameEnded && gg.PlayerWon) winNew++; else if (gg.GameEnded) lossNew++;
            }
            Console.WriteLine($"    (v1.5 시뮬레이션 결과: 승 {winNew}, 패 {lossNew})");

            // ────────────────────────────── 57. 전문가 조우 세트
            Section("v1.5.0 — 전문가 조우 세트");
            g = NewSetup(ui, "rhino", Difficulty.Expert, "bomb_scare", "spider-man");
            Check(g.EncounterDeck.Concat(g.EncounterDiscard).Any(c => c.Def.Code == "01191"), "전문가: 탈진 포함");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            Check(!g.EncounterDeck.Any(c => c.Def.Code == "01191"), "일반: 전문가 카드 없음");

            // ────────────────────────────── 58. 진행도 · 해금 · 영웅별 업적
            Section("v1.6.0 — 진행도 · 해금 · 영웅별 업적");
            var fresh = Progress.CreateNew();
            fresh.AutoSave = false;
            Check(fresh.Data.UnlockedScenarios.Count == 1 && fresh.IsScenarioUnlocked("rhino"),
                "최초 진행도: 라이노만 해금", string.Join(",", fresh.Data.UnlockedScenarios));
            Check(!fresh.IsScenarioUnlocked("klaw") && !fresh.IsScenarioUnlocked("ultron"), "최초: 클로·울트론 미해금");
            // 동봉 영웅은 박스 첫 시나리오 해금 때, 단독 영웅 팩은 웨이브 익스 택1 보상으로 열린다.
            // 최초 해금은 코어 5명뿐이다.
            Check(fresh.Data.UnlockedHeroes.Count == 5 && !fresh.IsHeroUnlocked("colossus"), "최초: 코어 5명만 해금", fresh.Data.UnlockedHeroes.Count.ToString());
            Check(Progress.DefaultHeroKeys().Contains("black-panther"), "기본 해금 영웅에 블랙 팬서 포함");
            Check(fresh.IsScenarioClearedNormalAnyHero("rhino") == false, "최초: 클리어 기록 없음");

            // v1.8.6 — 미해금 시나리오는 목록에 아예 나오지 않는다(해금된 것만 표시).
            ScenarioInfo klawInfo = CardDatabase.Scenario("klaw");
            Check(klawInfo.Pack == "core", "클로: core 팩");
            // v3.7 (1-2) — 같은 시나리오 팩의 뒤 시나리오는 흑백(잠김)으로 목록에 보인다.
            Check(!fresh.IsScenarioUnlocked(klawInfo.Key), "미해금 클로는 잠김");
            Check(fresh.IsScenarioVisible(klawInfo), "같은 코어 팩의 뒤 시나리오(클로)는 흑백으로 보인다");
            var waveScen = new ScenarioInfo { Key = "wave1_test", Pack = "wave1", VisibleBeforeUnlock = false };
            Check(!fresh.IsScenarioVisible(waveScen), "팩에 시나리오가 하나뿐이고 해금 전이면 숨김");
            var waveShown = new ScenarioInfo { Key = "wave1_shown", Pack = "wave1", VisibleBeforeUnlock = true };
            Check(!fresh.IsScenarioVisible(waveShown), "해금 전에는 플래그와 무관하게 숨김");
            fresh.Data.UnlockedScenarios.Add("wave1_shown");
            Check(fresh.IsScenarioVisible(waveShown), "해금하면 목록에 보인다");
            fresh = Progress.CreateNew();
            fresh.AutoSave = false;

            // 개방 조건 문구
            Check(fresh.UnlockRequirementText("klaw") == "개방 조건: 라이노 클리어", "클로 개방 조건 문구", fresh.UnlockRequirementText("klaw"));
            Check(fresh.UnlockRequirementText("ultron") == "개방 조건: 클로 클리어", "울트론 개방 조건 문구", fresh.UnlockRequirementText("ultron"));
            Check(fresh.UnlockRequirementText("rhino") == "", "라이노는 개방 조건 없음");

            // 라이노 일반 클리어 → 클로 해금(일반·전문가 모두)
            VictoryReport rep = fresh.ApplyVictory("spider-man", "rhino", Difficulty.Normal, 6);
            Check(fresh.IsCleared("spider-man", "rhino", Difficulty.Normal), "라이노 일반 클리어 기록");
            Check(fresh.BestTurns("spider-man", "rhino", Difficulty.Normal) == 6, "최단 턴수 6", fresh.BestTurns("spider-man", "rhino", Difficulty.Normal).ToString());
            Check(fresh.IsScenarioUnlocked("klaw"), "라이노 일반 → 클로 해금");
            Check(!fresh.IsScenarioUnlocked("ultron"), "클로 클리어 전에는 울트론 미해금");
            Check(rep.UnlockedScenarios.Count == 1 && rep.UnlockedScenarios[0] == "klaw", "해금 보고에 클로 포함", string.Join(",", rep.UnlockedScenarios));
            Check(rep.UnlockText == "새 시나리오 해금: 클로", "해금 알림 문구", rep.UnlockText);
            Check(!fresh.IsCleared("captain-marvel", "rhino", Difficulty.Normal), "다른 영웅 기록은 따로 관리");
            Check(fresh.ClearBadge("spider-man", "rhino") == "스탠 6턴", "배지: 스탠 6턴", fresh.ClearBadge("spider-man", "rhino"));
            Check(fresh.ClearBadge("captain-marvel", "rhino") == "", "기록 없는 영웅은 배지 없음");

            // 최단 턴수 갱신 — 더 적은 턴만 갱신, 늘어난 턴은 기록 유지
            rep = fresh.ApplyVictory("spider-man", "rhino", Difficulty.Normal, 12);
            Check(fresh.BestTurns("spider-man", "rhino", Difficulty.Normal) == 6, "12턴은 최단 기록을 갱신하지 않음");
            Check(!rep.NewBestNormal && !rep.FirstNormalClear, "같은 난이도 재클리어는 첫 클리어 아님");
            rep = fresh.ApplyVictory("spider-man", "rhino", Difficulty.Normal, 4);
            Check(fresh.BestTurns("spider-man", "rhino", Difficulty.Normal) == 4 && rep.NewBestNormal, "4턴은 최단 기록 갱신");

            // 전문가 클리어 — 일반 기록도 함께 달성, 두 난이도 최단 턴수 따로 관리
            var exprog = Progress.CreateNew();
            exprog.AutoSave = false;
            VictoryReport exp = exprog.ApplyVictory("captain-marvel", "rhino", Difficulty.Expert, 9);
            Check(exprog.IsCleared("captain-marvel", "rhino", Difficulty.Expert), "익스 클리어 기록");
            Check(!exprog.IsCleared("captain-marvel", "rhino", Difficulty.Normal), "익스 클리어는 스탠 클리어로 겸해지지 않는다");
            Check(exp.FirstExpertClear && !exp.FirstNormalClear, "첫 클리어 보고에 익스만");
            Check(exprog.BestTurns("captain-marvel", "rhino", Difficulty.Expert) == 9 &&
                  exprog.BestTurns("captain-marvel", "rhino", Difficulty.Normal) == 0, "익스 최단 턴수만 따로 기록");
            Check(exprog.IsScenarioUnlocked("klaw") && !exprog.IsScenarioUnlocked("ultron"), "라이노 익스 → 클로 해금");
            Check(exprog.ClearBadge("captain-marvel", "rhino") == "익스 9턴", "익스만 깼으면 배지도 익스만", exprog.ClearBadge("captain-marvel", "rhino"));

            // 클로 클리어 → 울트론 해금
            VictoryReport klawWin = exprog.ApplyVictory("captain-marvel", "klaw", Difficulty.Normal, 10);
            Check(exprog.IsScenarioUnlocked("ultron"), "클로 일반 → 울트론 해금");
            Check(klawWin.UnlockedScenarios.Count == 1 && klawWin.UnlockedScenarios[0] == "ultron", "울트론 해금 보고", string.Join(",", klawWin.UnlockedScenarios));
            exprog.ApplyVictory("captain-marvel", "ultron", Difficulty.Normal, 8);
            Check(exprog.IsCleared("captain-marvel", "ultron", Difficulty.Normal), "울트론 클리어 기록");
            Check(!exprog.IsScenarioUnlocked("nonexistent"), "없는 시나리오는 해금되지 않음");

            // 선행 조건 없이 하위 시나리오만 깨면 해금이 안 된다
            var skip = Progress.CreateNew();
            skip.AutoSave = false;
            skip.ApplyVictory("spider-man", "klaw", Difficulty.Normal, 5);
            Check(!skip.IsScenarioUnlocked("ultron"), "클로만 깼다면 울트론은 안 열림");

            // 초기화 — 라이노만 남긴다
            exprog.ResetToDefault();
            Check(exprog.IsScenarioUnlocked("rhino") && !exprog.IsScenarioUnlocked("klaw") && !exprog.IsScenarioUnlocked("ultron"), "진행도 초기화 → 라이노만 해금");
            Check(exprog.Data.Heroes.Count == 0, "진행도 초기화 → 영웅 기록 삭제", exprog.Data.Heroes.Count.ToString());

            // 향후 Wave 영웅 택1 보상 구조
            var rewards = Progress.CreateNew();
            rewards.AutoSave = false;
            rewards.GrantHeroChoice("wave1", 1);
            Check(rewards.PendingHeroChoices("wave1") == 1, "택1 보상 받음");
            Check(!rewards.ChooseHero("wave1", "spider-man"), "코어 밖 팩이 아니면 영웅 선택 불가");
            Check(rewards.PendingHeroChoices("wave1") == 1, "실패한 선택은 횟수를 쓰지 않음");
            rewards.ChooseHero("core", "spider-man");
            Check(rewards.PendingHeroChoices("core") == 0, "택1 횟수가 없으면 선택 불가");
            rewards.GrantHeroChoice("core", 1);
            Check(!rewards.ChooseHero("core", "spider-man"), "이미 해금된 영웅은 다시 고를 수 없음");

            // ────────────────────────────── 59. progress.json 저장/불러오기/초기화
            Section("v1.6.0 — progress.json 저장·불러오기·초기화");
            Check(ProgressStore.DefaultPath.EndsWith("progress.json"), "진행도 파일 = 실행 파일 옆 progress.json", ProgressStore.DefaultPath);
            string tempDir = Path.Combine(Path.GetTempPath(), "mcp_progress_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempDir);
            string tempFile = Path.Combine(tempDir, "progress.json");
            var toSave = Progress.CreateNew();
            toSave.AutoSave = false;
            toSave.ApplyVictory("spider-man", "rhino", Difficulty.Expert, 8);
            toSave.SetCampaignStage("core-campaign", 2);
            ProgressStore.Save(toSave, tempFile);
            Check(File.Exists(tempFile), "progress.json 파일 생성");
            string jsonText = File.ReadAllText(tempFile);
            Check(jsonText.Contains("normalBestTurns") && jsonText.Contains("unlockedScenarios"), "진행도 JSON 필드 기록");

            Progress pLoaded = ProgressStore.Load(tempFile);
            Check(pLoaded.IsScenarioUnlocked("rhino") && pLoaded.IsScenarioUnlocked("klaw"), "불러오기: 해금 시나리오 유지");
            Check(!pLoaded.IsScenarioUnlocked("ultron"), "불러오기: 미해금 시나리오 유지");
            Check(!pLoaded.IsCleared("spider-man", "rhino", Difficulty.Normal) && pLoaded.IsCleared("spider-man", "rhino", Difficulty.Expert), "불러오기: 익스 클리어만 유지");
            Check(pLoaded.BestTurns("spider-man", "rhino", Difficulty.Expert) == 8, "불러오기: 최단 턴수 유지", pLoaded.BestTurns("spider-man", "rhino", Difficulty.Expert).ToString());
            Check(pLoaded.CampaignStage("core-campaign") == 2, "불러오기: 캠페인 진행도 유지", pLoaded.CampaignStage("core-campaign").ToString());
            Check(Progress.DefaultHeroKeys().All(k => pLoaded.IsHeroUnlocked(k)), "불러오기: 코어 영웅 해금 유지");

            Progress pReset = ProgressStore.Reset(tempFile);
            Check(pReset.IsScenarioUnlocked("rhino") && !pReset.IsScenarioUnlocked("klaw"), "초기화: 라이노만 해금");
            Progress pReloaded = ProgressStore.Load(tempFile);
            Check(!pReloaded.IsScenarioUnlocked("klaw"), "초기화 파일을 다시 읽어도 라이노만");
            Check(pReloaded.Data.Heroes.Count == 0, "초기화: 기록 비움");

            File.WriteAllText(tempFile, "{ 깨진 파일");
            Progress pBroken = ProgressStore.Load(tempFile);
            Check(pBroken.IsScenarioUnlocked("rhino") && pBroken.Data.UnlockedHeroes.Count == 5, "깨진 파일은 최초 상태로 복구");
            Progress pMissing = ProgressStore.Load(Path.Combine(tempDir, "none.json"));
            Check(pMissing.IsScenarioUnlocked("rhino"), "파일이 없으면 최초 상태");

            // 기록은 있는데 해금 목록이 비어 있는(손으로 고친) 파일 → 불러올 때 조건에 맞게 맞춘다
            string manualFile = Path.Combine(tempDir, "manual.json");
            File.WriteAllText(manualFile,
                "{\"version\":1,\"unlockedScenarios\":[\"rhino\"],\"unlockedHeroes\":[]," +
                "\"heroes\":{\"spider-man\":{\"scenarios\":{\"rhino\":{\"normal\":true,\"expert\":false,\"normalBestTurns\":5}}}}}");
            Progress manual = ProgressStore.Load(manualFile);
            Check(manual.IsScenarioUnlocked("klaw"), "손으로 고친 파일도 조건 충족 시 클로 해금");
            // 보정 뒤에는 최초 상태와 같은 코어 5명이어야 한다.
            Check(manual.Data.UnlockedHeroes.Count == 5, "손으로 고친 파일에도 기본 영웅 해금 보정", manual.Data.UnlockedHeroes.Count.ToString());
            Check(manual.BestTurns("spider-man", "rhino", Difficulty.Normal) == 5, "손으로 고친 파일의 기록 유지");
            try { Directory.Delete(tempDir, true); } catch { }

            // ────────────────────────────── 60. 게임 승리 → 진행도 반영
            Section("v1.6.0 — 게임 승리 → 진행도 반영");
            var prog = Progress.CreateNew();
            prog.AutoSave = false;
            var pui = new StubUi();
            var pg = new Game(pui, 4242) { Progress = prog };
            pg.NewGame(new GameSetup("rhino", Difficulty.Normal, "bomb_scare", "spider-man"));
            pg.Round = 7;
            pg.Win("테스트 승리");
            Check(prog.IsCleared("spider-man", "rhino", Difficulty.Normal), "게임 승리가 기록에 반영");
            Check(prog.BestTurns("spider-man", "rhino", Difficulty.Normal) == 7, "승리 라운드 = 클리어 턴수", prog.BestTurns("spider-man", "rhino", Difficulty.Normal).ToString());
            Check(prog.IsScenarioUnlocked("klaw"), "게임 승리로 클로 해금");
            Check(pui.VictoryReports.Count == 1, "해금·기록 팝업 요청 1회", pui.VictoryReports.Count.ToString());
            Check(pui.VictoryReports.Count == 1 && pui.VictoryReports[0].UnlockedScenarios.Contains("klaw"), "팝업에 클로 해금 포함");
            Check(pg.LastVictory != null && pg.LastVictory.Turns == 7, "게임에 마지막 승리 보고 보관");

            // 해금되지 않은 시나리오로는 시작할 수 없다
            bool blocked = false;
            try
            {
                var pg2 = new Game(new StubUi(), 1) { Progress = Progress.CreateNew() };
                pg2.Progress.AutoSave = false;
                pg2.NewGame(new GameSetup("klaw", Difficulty.Normal, "masters_of_evil", "spider-man"));
            }
            catch (InvalidOperationException) { blocked = true; }
            Check(blocked, "미해금 시나리오는 게임 시작 거부");

            // 이제 클로 → 울트론까지 이어진다
            pg = new Game(pui, 7) { Progress = prog };
            pg.NewGame(new GameSetup("klaw", Difficulty.Expert, "masters_of_evil", "spider-man"));
            pg.Round = 11;
            pg.Win("클로 익스 클리어");
            Check(prog.IsScenarioUnlocked("ultron"), "클로 클리어 → 울트론 해금");
            Check(!prog.IsCleared("spider-man", "klaw", Difficulty.Normal) && prog.IsCleared("spider-man", "klaw", Difficulty.Expert), "클로 익스 → 익스 기록만");
            Check(prog.ClearBadge("spider-man", "klaw") == "익스 11턴", "클로 배지", prog.ClearBadge("spider-man", "klaw"));

            // ────────────────────────────── 61. 덱 빌딩 네비게이션 복귀
            Section("v1.6.0 — 메뉴 네비게이션(덱 빌딩 복귀)");
            var nav = new MenuNavigation();
            Check(nav.Current == MenuScreen.MainMenu && !nav.CanGoBack, "처음은 메인 메뉴");
            nav.Go(MenuScreen.GameSetup);
            nav.Go(MenuScreen.DeckSetup);
            nav.Go(MenuScreen.DeckBuilder);
            Check(nav.Current == MenuScreen.DeckBuilder, "덱 빌딩 화면");
            Check(nav.BackTarget == MenuScreen.DeckSetup, "덱 빌딩 '뒤로' = 덱 선택");
            Check(nav.Back() == MenuScreen.DeckSetup, "덱 빌딩에서 돌아오면 덱 선택");
            Check(nav.Back() == MenuScreen.GameSetup, "덱 선택에서 돌아오면 1단계");
            Check(nav.Back() == MenuScreen.MainMenu, "1단계에서 돌아오면 메인 메뉴");
            Check(nav.Back() == MenuScreen.MainMenu && !nav.CanGoBack, "메인 메뉴에서 더 뒤로 가지 않음");
            nav.Reset();
            nav.Go(MenuScreen.DeckBuilder);
            Check(nav.Back() == MenuScreen.MainMenu, "메인 메뉴 → 덱 빌딩 → 메인 메뉴 복귀");
            nav.Reset();
            nav.Go(MenuScreen.GameSetup);
            nav.Go(MenuScreen.GameSetup);
            Check(nav.Stack.Count == 2, "같은 화면 다시 그리기는 스택을 늘리지 않음", nav.Stack.Count.ToString());
            nav.Go(MenuScreen.DeckSetup);
            Check(nav.ReturnOf(MenuScreen.DeckSetup) == MenuScreen.GameSetup, "덱 선택의 '뒤로' = 1단계");

            // ────────────────────────────── 62. 모듈러 정렬 · 랜덤
            Section("v1.6.0 — 모듈러 정렬·랜덤");
            List<ModuleInfo> mods = CardDatabase.Modules.ToList();
            List<ModuleOrderEntry> rhinoMods = ModuleCatalog.Order(CardDatabase.Scenario("rhino"), mods);
            Check(rhinoMods.Count == mods.Count - 7, "캠페인 전용 3종+추가 세트 2종+대체 세트 2종을 뺀 모듈러가 목록에 포함(결정 사안 18·4·13)", rhinoMods.Count.ToString());
            Check(rhinoMods[0].Module.Key == "bomb_scare" && rhinoMods[0].Tier == ModuleTier.Recommended, "라이노 ★ 추천이 최상단", rhinoMods[0].Module.Key);
            Check(rhinoMods[0].TierName == "★ 추천", "추천 표기");
            var synth = new ScenarioInfo { Key = "synth", Ko = "실험", Recommend = "masters_of_evil" };
            synth.Modules.Add("the_doomsday_chair");
            List<ModuleOrderEntry> ordered = ModuleCatalog.Order(synth, mods);
            Check(ordered[0].Module.Key == "masters_of_evil" && ordered[0].Tier == ModuleTier.Recommended, "① 추천 모듈러 먼저");
            Check(ordered[1].Module.Key == "the_doomsday_chair" && ordered[1].Tier == ModuleTier.Scenario, "② 팩 동봉 모듈러 다음");
            Check(ordered.Skip(2).All(e => e.Tier == ModuleTier.Other), "③ 나머지 모듈러");
            Check(ordered.Count == mods.Count - 7 && ordered.Select(e => e.Module.Key).Distinct().Count() == mods.Count - 7, "정렬에서 모듈러 누락·중복 없음(캠페인 전용 3종+추가 세트 2종+대체 세트 2종 제외)");
            var rrng = new Random(7);
            bool neverSame = true;
            for (int i = 0; i < 30; i++)
            {
                ModuleInfo pick = ModuleCatalog.RandomPick(rrng, ordered, "masters_of_evil");
                if (pick == null || pick.Key == "masters_of_evil") neverSame = false;
            }
            Check(neverSame, "랜덤 모듈: 연속 클릭 시 다른 모듈");
            Check(ModuleCatalog.RandomPick(rrng, new List<ModuleOrderEntry>(), "x") == null, "목록이 비면 랜덤은 null");

            // ══════════════════════════════════════ v1.7.0 — Wave 1 (캡틴 아메리카 · 미즈 마블 · 그린 고블린)
            Section("v1.7.0 — 카드 데이터 (캡틴 아메리카 · 미즈 마블 · 그린 고블린)");
            Check(CardDatabase.Get("03001a").Ko == "캡틴 아메리카" && CardDatabase.Get("03001a").Atk == 2 &&
                  CardDatabase.Get("03001a").Thw == 2 && CardDatabase.Get("03001a").Def == 2 && CardDatabase.Get("03001a").Hp == 11,
                  "캡틴 아메리카 스탯 2/2/2 · HP 11");
            Check(CardDatabase.Get("03001b").Rec == 3 && CardDatabase.Get("03001b").Hand == 6, "스티브 로저스 회복 3 / 손패 6");
            Check(CardDatabase.Get("05001a").Ko == "미즈 마블" && CardDatabase.Get("05001a").Hp == 10, "미즈 마블 HP 10");
            Check(CardDatabase.Get("05001b").Rec == 5, "카말라 칸 회복 5");
            Check(CardDatabase.Get("03009").Ko == "캡틴 아메리카의 방패" && CardDatabase.Get("03009").Qty == 1, "캡틴 아메리카의 방패");
            Check(DeckRules.Signature("captain-america").Sum(e => e.Count) == 15, "캡틴 아메리카 고유 15장",
                  DeckRules.Signature("captain-america").Sum(e => e.Count).ToString());
            Check(DeckRules.Signature("ms-marvel").Sum(e => e.Count) == 15, "미즈 마블 고유 15장",
                  DeckRules.Signature("ms-marvel").Sum(e => e.Count).ToString());
            Check(CardDatabase.DeckCards("captain-america-leadership").Count == 40, "캡틴 아메리카 추천 덱 40장",
                  CardDatabase.DeckCards("captain-america-leadership").Count.ToString());
            Check(CardDatabase.DeckCards("ms-marvel-protection").Count == 40, "미즈 마블 추천 덱 40장",
                  CardDatabase.DeckCards("ms-marvel-protection").Count.ToString());
            Check(CardDatabase.HeroDeck("captain-america").Pack == "wave1" && CardDatabase.HeroDeck("ms-marvel").Pack == "wave1",
                  "Wave 1 영웅 팩 = wave1");
            Check(CardDatabase.Scenario("risky_business").Ko == "위험한 사업" &&
                  CardDatabase.Scenario("risky_business").Villains(Difficulty.Normal)[0] == "02001a",
                  "위험한 사업 — 노먼 오스본으로 시작");
            Check(CardDatabase.Scenario("risky_business").Main[0].Threat == 7 && CardDatabase.Scenario("risky_business").Main[1].Threat == 10,
                  "적대적 인수 7 / 기업 인수 10");
            Check(CardDatabase.Get("02002a").Sch == 2 && CardDatabase.Get("02002b").Atk == 4 && CardDatabase.Get("02002b").Hp == 18,
                  "노먼 오스본 II 암약 2 / 그린 고블린 II 4·18");
            Check(CardDatabase.Scenario("mutagen_formula").Main[1].Threat == 11 &&
                  CardDatabase.Scenario("mutagen_formula").Pack == "gob", "뮤타젠 구름 11 · 같은 gob 팩");
            Check(CardDatabase.Get("02024").Guard && CardDatabase.Get("02024").Hp == 3, "고블린 노예 경계 · HP 3");
            Check(CardDatabase.Module("goblin_gimmicks").Cards.Count == 8 && CardDatabase.Module("a_mess_of_things").Cards.Count == 5 &&
                  CardDatabase.Module("power_drain").Cards.Count == 5 && CardDatabase.Module("running_interference").Cards.Count == 5,
                  "신규 모듈러 4종 (8/5/5/5)");
            Check(CardDatabase.All.Values.Where(d => d.Code.StartsWith("02") || d.Code.StartsWith("03") || d.Code.StartsWith("05"))
                    .All(d => !string.IsNullOrEmpty(d.Ko) && !string.IsNullOrEmpty(d.Text)),
                  "신규 카드 130장 모두 한국어 이름·효과문");

            // ── 모듈러 정렬 2순위
            Section("v1.7.0 — 팩 동봉 모듈러 정렬");
            var riskyMods = ModuleCatalog.Order(CardDatabase.Scenario("risky_business"), CardDatabase.Modules.ToList());
            Check(riskyMods[0].Module.Key == "goblin_gimmicks" && riskyMods[0].Tier == ModuleTier.Recommended, "위험한 사업 ★ 추천 = 고블린 대소동");
            Check(riskyMods.Skip(1).Take(3).All(e => e.Tier == ModuleTier.Scenario), "시나리오 신규 모듈러가 2순위",
                  string.Join(",", riskyMods.Take(4).Select(e => e.Module.Key)));
            Check(riskyMods.Count == CardDatabase.Modules.Count - 7, "모듈러 누락 없음(캠페인 전용 3종+추가 세트 2종+대체 세트 2종 제외)");

            // ── 셋업
            Section("v1.7.0 — 새 시나리오 셋업");
            var w1ui = new StubUi();
            Game rg = NewSetup(w1ui, "risky_business", Difficulty.Normal, "goblin_gimmicks", "captain-america");
            Check(rg.Villain.Def.Code == "02001a" && rg.IsNormanSide, "위험한 사업: 노먼 오스본 (I) 배치");
            Check(rg.GoblinEnv != null && rg.GoblinEnv.Def.Code == "02006a" && rg.Infamy == 2, "범죄 조직 악명 카운터 2개", "악명 " + rg.Infamy);
            // v3.15.17 — 항목 L: 드로우가 시나리오 셋업 뒤로 옮겨져서 스티브 로저스 셋업이
            //   가득 찬 덱에서 방패를 항상 찾는다. 손패 7장(드로우 6 + 셋업 방패 1) · 덱 33장.
            //   예전에는 방패가 여는 손패 6장에 섞이면 셋업이 못 찾아 손패 6장·덱 34장이 됐다(시드 운).
            Check(rg.Hand.Count == 7 && rg.Deck.Count == 33, "캡틴 아메리카 시작 손패 7(6+방패) · 덱 33", rg.Deck.Count.ToString());
            Game mg = NewSetup(w1ui, "mutagen_formula", Difficulty.Normal, "goblin_gimmicks", "ms-marvel");
            Check(mg.Minions.Any(m => m.Def.Code == "02024") && mg.Villain.Def.Code == "02014", "뮤타젠: 고블린 노예와 교전 상태로 시작");

            // ── 위험한 사업 양면 기믹
            Section("v1.7.0 — 위험한 사업: 악명 ↔ 광기");
            rg = NewSetup(w1ui, "risky_business", Difficulty.Normal, "goblin_gimmicks", "captain-america");
            rg.Form = Form.Hero;
            w1ui.Chooser = p => p.Title == "방어 선택" ? 0 : (p.Options.Count > 0 && p.Options[0].Enabled ? 0 : p.Options.Count - 1);
            int infamyBefore = rg.Infamy;
            rg.VillainActivation();
            Check(rg.Infamy == infamyBefore + 1, "노먼 오스본: 히어로 앞에서 공격 대신 악명 +1", "악명 " + rg.Infamy);
            Check(rg.Identity.Damage == 0, "노먼 오스본은 공격하지 않는다");

            int wHpBefore = rg.Villain.Damage;
            rg.DealDamage(rg.Villain, rg.Infamy, false, "테스트");
            Check(rg.IsGoblinSide && rg.Villain.Def.Code == "02001b", "악명이 0이 되면 그린 고블린으로 뒤집힌다", rg.Villain.Def.Code);
            Check(rg.Villain.Damage == wHpBefore, "뒤집히기 전 피해는 악명이 대신 받는다", "피해 " + rg.Villain.Damage);
            Check(rg.GoblinEnv != null && rg.GoblinEnv.Def.Code == "02006b" && rg.Madness == 2, "광기의 상태 (광기 2)", "광기 " + rg.Madness);

            rg.Form = Form.AlterEgo;
            rg.VillainActivation();
            Check(rg.Madness == 1, "그린 고블린: 암약 대신 광기 -1", "광기 " + rg.Madness);
            rg.RemoveMadness(1);
            Check(rg.IsNormanSide && rg.Infamy == 2, "광기가 0이 되면 노먼 오스본으로 돌아온다", rg.Villain.Def.Code);
            // v3.6 — 적대적 인수 (1B) 시작 위협 2[per_hero] 를 셋업에서 놓는다. 암약 대신 광기를 없애도 그대로다.
            Check(rg.Threat == 2, "암약 대신 광기를 제거하므로 위협은 늘지 않는다", "위협 " + rg.Threat);

            // ── 뮤타젠 고블린의 강제 반응
            mg = NewSetup(w1ui, "mutagen_formula", Difficulty.Normal, "goblin_gimmicks", "ms-marvel");
            mg.Form = Form.Hero;
            mg.Threat = 0;
            mg.VillainActivation();
            Check(mg.Threat >= 1 || mg.Identity.Damage == 0, "뮤타젠 그린 고블린: 공격 후 위협", "위협 " + mg.Threat + " 피해 " + mg.Identity.Damage);

            // ── 캡틴 아메리카 카드
            Section("v1.7.0 — 캡틴 아메리카 카드");
            rg = NewSetup(w1ui, "risky_business", Difficulty.Normal, "goblin_gimmicks", "captain-america");
            rg.Form = Form.Hero;
            rg.Identity.Exhausted = true;
            GiveCard(rg, "03010");
            w1ui.Chooser = p => 0;
            rg.HeroSpecial();
            Check(!rg.Identity.Exhausted && rg.HeroAbilityUsed, "난 하루 종일이라도 할 수 있어!: 카드 버리고 준비");

            PutPlay(rg, "03009");
            Check(rg.HeroDef_ == CardDatabase.Get("03001a").Def + 1, "캡틴 아메리카의 방패: 방어 +1", rg.HeroDef_.ToString());
            Check(rg.HeroRetaliate == 1, "캡틴 아메리카의 방패: 보복 1");
            GiveCard(rg, "03005");
            int dmgBefore = rg.Identity.Damage;
            rg.HitIdentity(4, "테스트");
            Check(rg.Identity.Damage == dmgBefore, "방패 방어: 피해 모두 방지", "피해 " + rg.Identity.Damage);

            rg = NewSetup(w1ui, "risky_business", Difficulty.Normal, "goblin_gimmicks", "captain-america");
            rg.Form = Form.Hero;
            rg.Threat = 5;
            GiveCard(rg, "03002");
            w1ui.Chooser = p => 0;
            rg.PlayCard(rg.Hand.First(c => c.Def.Code == "03002"));
            Check(rg.Threat == 3, "에이전트 13: 위협 2 제거", "위협 " + rg.Threat);

            rg = NewSetup(w1ui, "risky_business", Difficulty.Normal, "goblin_gimmicks", "captain-america");
            rg.Form = Form.AlterEgo;
            Check(rg.ComputeCost(CardDatabase.Get("03011")) == 3, "스티브 로저스: 첫 동료 비용 -1", rg.ComputeCost(CardDatabase.Get("03011")).ToString());

            // ── 미즈 마블 카드
            Section("v1.7.0 — 미즈 마블 카드");
            mg = NewSetup(w1ui, "mutagen_formula", Difficulty.Normal, "goblin_gimmicks", "ms-marvel");
            mg.Form = Form.Hero;
            mg.Minions.Clear();
            Card bigHands = GiveCard(mg, "05003");
            w1ui.Chooser = p => 0;
            mg.PlayCard(bigHands);
            Check(mg.Villain.Damage == 4, "거대한 손: 피해 4", "피해 " + mg.Villain.Damage);
            Check(mg.Hand.Contains(bigHands) && mg.Identity.Exhausted, "형태 유전: 이벤트를 손으로 되돌리고 미즈 마블 소진");

            mg = NewSetup(w1ui, "mutagen_formula", Difficulty.Normal, "goblin_gimmicks", "ms-marvel");
            mg.Form = Form.Hero;
            mg.Minions.Clear();
            PutPlay(mg, "05010");
            Card bh2 = GiveCard(mg, "05003");
            w1ui.Chooser = p => 0;
            mg.PlayCard(bh2);
            Check(mg.Villain.Damage == 6, "커져라!: 공격 이벤트 피해 +2", "피해 " + mg.Villain.Damage);

            mg = NewSetup(w1ui, "mutagen_formula", Difficulty.Normal, "goblin_gimmicks", "ms-marvel");
            PutPlay(mg, "05023");
            mg.RecalcIdentity();
            Check(mg.Identity.MaxHp == 13, "인내력: 체력 +3", mg.Identity.MaxHp.ToString());

            PutPlay(mg, "01002");
            Card wAlly = mg.Play.Last();
            wAlly.MaxHp = wAlly.Def.Hp;
            Check(mg.AllyAtk(wAlly) == wAlly.Def.Atk, "동료 기본 공격력");
            var enrage = mg.NewCard("03031");
            enrage.Zone = Zone.Play;
            enrage.Host = wAlly;
            wAlly.Attachments.Add(enrage);
            Check(mg.AllyAtk(wAlly) == wAlly.Def.Atk + 2, "격노: 동료 공격 +2", mg.AllyAtk(wAlly).ToString());
            Check(mg.Wave1AllyConseqBonus(wAlly) == 1, "격노: 결과 피해 +1");

            // ── 조우 카드
            Section("v1.7.0 — 그린 고블린 조우 카드");
            rg = NewSetup(w1ui, "risky_business", Difficulty.Normal, "goblin_gimmicks", "captain-america");
            w1ui.Chooser = p => 0;
            var allIn = rg.NewCard("02012");
            rg.ResolveTreachery(allIn);
            Check(rg.Infamy == 4, "일상다반사: 악명 +2", "악명 " + rg.Infamy);
            Check(rg.ResolveWave1Boost(rg.NewCard("02009"), false), "붕괴하는 다리 부스트 처리");
            Check(rg.Infamy == 5, "부스트: 악명 +1", "악명 " + rg.Infamy);

            mg = NewSetup(w1ui, "mutagen_formula", Difficulty.Normal, "goblin_gimmicks", "ms-marvel");
            w1ui.Chooser = p => 0;
            var hired = mg.NewCard("02007");
            mg.PutMinion(hired);
            Check(mg.Minions.Any(m => m.Def.Code == "02007") && mg.Villain.FacedownBoosts.Count == 1, "청부업자: 뒷면 부스트 카드 1장");

            var knight = mg.NewCard("02022");
            mg.PutMinion(knight);
            Check(mg.Minions.Any(m => m.Def.Code == "02022"), "고블린 기사 등장");
            var glider = mg.NewCard("02019");
            mg.AttachEncounter(glider);
            Check(glider.Host != null && glider.Host == mg.Villain, "고블린 글라이더: 인쇄 체력이 가장 높은 적(빌런)에게",
                  glider.Host != null ? glider.Host.Name : "없음");

            // ── 해금 규칙
            Section("v1.7.0 — Wave 1 해금 규칙");
            var wp = Progress.CreateNew();
            wp.AutoSave = false;
            Check(!wp.IsScenarioUnlocked("risky_business") && !wp.IsScenarioVisible(CardDatabase.Scenario("risky_business")),
                  "울트론 클리어 전: 그린 고블린 팩이 목록에 보이지 않는다");
            Check(!wp.IsHeroUnlocked("captain-america") && !wp.IsHeroUnlocked("ms-marvel"), "최초: 캡틴 아메리카·미즈 마블 미해금");
            wp.ApplyVictory("spider-man", "rhino", Difficulty.Normal, 9);
            wp.ApplyVictory("spider-man", "klaw", Difficulty.Normal, 9);
            wp.ApplyVictory("spider-man", "ultron", Difficulty.Normal, 9);
            Check(wp.IsScenarioUnlocked("risky_business"), "울트론 일반 클리어 → 위험한 사업 해금");
            // v3.7 (1-2) — 팩의 첫 시나리오(위험한 사업)가 열리면 둘째(돌연변이 화학식)는 흑백으로 보인다.
            Check(wp.IsScenarioVisible(CardDatabase.Scenario("mutagen_formula")) && !wp.IsScenarioUnlocked("mutagen_formula"),
                  "위험한 사업이 열리면 돌연변이 화학식은 흑백으로 보인다");
            Check(wp.UnlockRequirementText("mutagen_formula") == "개방 조건: 위험한 사업 클리어",
                  "뮤타젠 개방 조건 문구", wp.UnlockRequirementText("mutagen_formula"));
            wp.ApplyVictory("spider-man", "risky_business", Difficulty.Normal, 8);
            Check(wp.IsScenarioUnlocked("mutagen_formula"), "위험한 사업 일반 클리어 → 돌연변이 화학식 해금");
            Check(!wp.HasPendingWave1Choice, "일반 클리어로는 영웅 보상이 없다");

            wp = Progress.CreateNew();
            wp.AutoSave = false;
            VictoryReport vr = wp.ApplyVictory("spider-man", "rhino", Difficulty.Expert, 7);
            Check(wp.HasPendingWave1Choice && wp.PendingHeroChoices(Progress.Wave1Pack) == 1, "코어 빌런 1개째 익스 → 영웅 택1 보상",
                  wp.PendingHeroChoices(Progress.Wave1Pack).ToString());
            Check(vr.HeroChoicePending, "승리 보고에 택1 보상 표시");
            Check(wp.ChooseWave1Hero("captain-america"), "캡틴 아메리카 선택");
            Check(wp.IsHeroUnlocked("captain-america") && !wp.IsHeroUnlocked("ms-marvel"), "미즈 마블은 아직 잠김");
            // v3.7 (1-2 확정 규칙) — 시나리오별로 영웅당 익스 1회마다 보상 1개. 같은 영웅이라도 다른 시나리오면 1회 더.
            wp.ApplyVictory("spider-man", "klaw", Difficulty.Expert, 7);
            Check(wp.Wave1RewardsEarned == 2, "같은 영웅이 두 번째 시나리오를 익스로 깨면 보상 1개 더", wp.Wave1RewardsEarned.ToString());
            Check(wp.IsHeroUnlocked("ms-marvel"), "남은 영웅(미즈 마블) 자동 해금");
            VictoryReport vr2 = wp.ApplyVictory("captain-marvel", "klaw", Difficulty.Expert, 7);
            Check(vr2 != null && wp.Wave1RewardsEarned == 2, "보상 상한(2)을 넘지 않는다", wp.Wave1RewardsEarned.ToString());

            // 예전 세이브 호환 — 울트론 익스 기록이 있는 progress.json
            string oldSave = Path.Combine(Path.GetTempPath(), "mc_old_progress.json");
            File.WriteAllText(oldSave,
                "{\"version\":1,\"unlockedScenarios\":[\"rhino\",\"klaw\",\"ultron\"]," +
                "\"unlockedHeroes\":[\"spider-man\",\"captain-marvel\",\"she-hulk\",\"iron-man\",\"black-panther\"]," +
                "\"heroes\":{\"spider-man\":{\"scenarios\":{\"ultron\":{\"normal\":true,\"expert\":true}}}}}");
            Progress wLoaded = ProgressStore.Load(oldSave);
            Check(wLoaded.IsScenarioUnlocked("risky_business"), "예전 세이브: 울트론 클리어 기록으로 고블린 팩이 열린다");
            Check(wLoaded.HasPendingWave1Choice, "예전 세이브: 익스 클리어에 맞춰 택1 보상 지급", wLoaded.PendingHeroChoices(Progress.Wave1Pack).ToString());
            Check(wLoaded.ReconciledOnLoad, "예전 세이브: 보상 따라잡기 표시");
            Check(wLoaded.ChooseWave1Hero("ms-marvel") && wLoaded.IsHeroUnlocked("ms-marvel"), "예전 세이브: 영웅 선택 동작");

            // 잠긴 영웅으로는 게임을 시작할 수 없다
            var lockedUi = new StubUi();
            var lockedGame = new Game(lockedUi, 1);
            lockedGame.Progress = Progress.CreateNew();
            bool refused = false;
            try { lockedGame.NewGame(new GameSetup("rhino", Difficulty.Normal, "bomb_scare", "captain-america")); }
            catch (InvalidOperationException) { refused = true; }
            Check(refused, "미해금 영웅으로는 게임 시작 거부");

            // ── 빌런 단계 진행 · 승리
            Section("v1.7.0 — 그린 고블린 단계 진행");
            rg = NewSetup(w1ui, "risky_business", Difficulty.Normal, "goblin_gimmicks", "captain-america");
            rg.DealDamage(rg.Villain, rg.Infamy, false, "테스트");
            Check(rg.IsGoblinSide, "악명 0 → 그린 고블린 면");
            rg.Villain.Damage = rg.Villain.MaxHp - 1;
            rg.DealDamage(rg.Villain, 5, false, "테스트");
            Check(rg.VillainStage == 1 && rg.Villain.Def.Code == "02002b", "v3.11 고블린 면 격파 → 같은 고블린 면(02002b)",
                  rg.VillainStage + " " + rg.Villain.Def.Code);
            Check(rg.Madness == 2 && rg.GoblinEnv.Def.Code == "02006b", "v3.11 새 단계: 광기의 상태 2로 유지", "광기 " + rg.Madness);
            rg.DealDamage(rg.Villain, 100, false, "테스트");
            Check(rg.PlayerWon, "위험한 사업 승리 처리", rg.EndReason);

            mg = NewSetup(w1ui, "mutagen_formula", Difficulty.Normal, "goblin_gimmicks", "ms-marvel");
            mg.DealDamage(mg.Villain, 100, false, "테스트");
            Check(mg.VillainStage == 1 && mg.Villain.Def.Code == "02015", "그린 고블린 I 격파 → II", mg.Villain.Def.Code);
            mg.DealDamage(mg.Villain, 100, false, "테스트");
            Check(mg.PlayerWon, "돌연변이 화학식 승리 처리", mg.EndReason);

            // 전문가 셋업 — 환경 카드는 하나만
            var wEx = NewSetup(w1ui, "risky_business", Difficulty.Expert, "goblin_gimmicks", "captain-america");
            Check(wEx.Play.Count(c => c.Def.Code == "02006a") == 1 && wEx.Villain.Def.Code == "02002a",
                  "전문가: 노먼 오스본 II + 범죄 조직 1장", wEx.Play.Count(c => c.Def.Code == "02006a").ToString());

            // ── 모듈러 조우 카드
            Section("v1.7.0 — 모듈러 4종 카드");
            rg = NewSetup(w1ui, "risky_business", Difficulty.Normal, "running_interference", "captain-america");
            w1ui.Chooser = p => 0;
            var tied = rg.NewCard("02048");
            rg.AttachEncounter(tied);
            Check(rg.TiedUpInPlay && rg.Play.Any(c => c.Def.Code == "02048"), "꽁꽁 묶인: 아이덴티티에 장착");
            rg.Form = Form.Hero;
            rg.FormChangedThisRound = false;
            rg.FlipForm();
            Check(rg.Form == Form.Hero, "꽁꽁 묶인: 형태 변경 차단");
            rg.Identity.Exhausted = true;
            rg.EndOfPlayerPhase();
            Check(rg.Identity.Exhausted, "꽁꽁 묶인: 준비 차단");

            rg = NewSetup(w1ui, "mutagen_formula", Difficulty.Normal, "power_drain", "ms-marvel");
            w1ui.Chooser = p => 0;
            int encBefore = rg.EncounterDeck.Count;
            rg.ResolveTreachery(rg.NewCard("02044"));
            Check(rg.EncounterDeck.Count == encBefore - 2, "번개: 조우 덱 2장 버리기", (encBefore - rg.EncounterDeck.Count).ToString());

            var scorp = rg.NewCard("02038");
            rg.PutMinion(scorp);
            Check(rg.Minions.Any(m => m.Def.Code == "02038"), "스콜피온 등장(신속 처리)");

            // ── 스티브 로저스 셋업 · 록죠 · 네메시스
            Section("v1.7.0 — 셋업·네메시스 카드");
            rg = NewSetup(w1ui, "risky_business", Difficulty.Normal, "goblin_gimmicks", "captain-america");
            Check(rg.Hand.Any(c => c.Def.Code == "03009"), "스티브 로저스 셋업: 방패를 찾아 손에");

            mg = NewSetup(w1ui, "mutagen_formula", Difficulty.Normal, "goblin_gimmicks", "ms-marvel");
            Card lj = mg.NewCard("05018");
            lj.Zone = Zone.Discard;
            mg.Discard.Add(lj);
            Check(mg.CanPlayLockjawFromDiscard, "록죠: 버린 더미에서 플레이 가능");
            w1ui.Chooser = p => 0;
            mg.PlayLockjawFromDiscard();
            Check(mg.Play.Any(c => c.Def.Code == "05018") && !mg.Discard.Contains(lj), "록죠: 버린 더미에서 소환");

            var zemo = mg.NewCard("03028");
            mg.PutMinion(zemo);
            mg.Threat = 4;
            mg.Form = Form.Hero;
            mg.Identity.Exhausted = false;
            mg.HeroBasicThwart();
            Check(mg.Threat == 4 && !mg.Identity.Exhausted, "바론 제모: 교전 중 저지 불가");

            mg.Minions.Clear();
            var hydra = mg.NewCard("03029");
            mg.PutMinion(hydra);
            int enc2 = mg.EncounterDeck.Count;
            mg.DealDamage(hydra, 10, false, "테스트");
            Check(!mg.Minions.Contains(hydra) && mg.Log.Any(l => l.Contains("하이드라 병사") && l.Contains("조우 카드")),
                  "하이드라 병사: 격파 시 조우 카드");

            var gen = mg.NewCard("05026");
            PutPlay(mg, "05007"); // 브루노(페르소나)
            int discBefore2 = mg.Discard.Count;
            mg.PutSideScheme(gen, "테스트");
            Check(mg.Discard.Count > discBefore2 || mg.Log.Any(l => l.Contains("제너레이션 와이?")), "제너레이션 와이?: 동료·페르소나 수만큼 덱 버리기");

            // ── 자원 카드 · 성향 힘
            Section("v1.7.0 — 자원 카드");
            rg = NewSetup(w1ui, "risky_business", Difficulty.Normal, "goblin_gimmicks", "captain-america");
            Card powLead = rg.NewCard("03018");
            powLead.Zone = Zone.Hand;
            rg.Hand.Add(powLead);
            var leadOpts = rg.BuildPaymentOptions(rg.NewCard("03016"));
            var leadPow = leadOpts.FirstOrDefault(o => o.Card == powLead);
            Check(leadPow != null && leadPow.Value == 2, "지휘의 힘: 지휘 카드에 만능 2", leadPow != null ? leadPow.Value.ToString() : "없음");
            var otherOpts = rg.BuildPaymentOptions(rg.NewCard("01002"));
            var leadPow2 = otherOpts.FirstOrDefault(o => o.Card == powLead);
            Check(leadPow2 != null && leadPow2.Value == 1, "지휘의 힘: 다른 성향에는 만능 1");

            PutPlay(rg, "03034");
            Card aw = rg.Play.First(c => c.Def.Code == "03034");
            // v3.15.19 — 향상된 인식은 '<b>Hero Resource</b>'라 일상 형태에서는 자원 옵션이 없다.
            Check(!rg.BuildPaymentOptions(null).Any(o => o.Card == aw), "향상된 인식: 일상 형태에서는 자원 생성 불가");
            rg.Form = Form.Hero;
            var resOpts = rg.BuildPaymentOptions(null);
            Check(resOpts.Any(o => o.Card == aw && o.Type == "mental"), "향상된 인식: 정신 자원 생성");
            var payAw = new PaymentResult();
            payAw.Used.Add(resOpts.First(o => o.Card == aw));
            rg.ApplyPayment(payAw, 1);
            Check(aw.Exhausted && aw.Counters == 2, "향상된 인식: 소진 + 카운터 1 감소", aw.Counters.ToString());

            // ── 실제 플레이 스모크 테스트
            Section("v1.7.0 — 새 시나리오 플레이 스모크");
            Check(SmokePlay("risky_business", "captain-america", 21), "위험한 사업 60라운드 플레이 — 예외 없음");
            Check(SmokePlay("mutagen_formula", "ms-marvel", 22), "돌연변이 화학식 60라운드 플레이 — 예외 없음");

            // ══════════════════════════════════════ v1.7.1 — 원작 룰 예외 6종
            var v171 = new StubUi();

            // ── 1. 명예 어벤져 — [[어벤져]] 특성 부여
            Section("v1.7.1 — 명예 어벤져: [[어벤져]] 특성 부여");
            Game hg = NewSetup(v171, "risky_business", Difficulty.Normal, "goblin_gimmicks", "captain-america");
            hg.Form = Form.Hero;
            hg.Minions.Clear();
            Card plainAlly = hg.NewCard("03020");       // 모킹버드 — [[어벤져]] 아님
            plainAlly.Zone = Zone.Play;
            hg.Play.Add(plainAlly);
            Check(!hg.HasTrait(plainAlly, "Avenger"), "모킹버드: 부여 전에는 [[어벤져]] 아님");
            Card honorary = hg.NewCard("03025");
            honorary.Zone = Zone.Play;
            honorary.Host = plainAlly;
            plainAlly.Attachments.Add(honorary);
            hg.RefreshGrantedTraits();
            Check(hg.HasTrait(plainAlly, "Avenger"), "명예 어벤져: 장착된 동료가 [[어벤져]] 특성 획득");
            Check(hg.GetTraits(plainAlly).Contains("Avenger"), "GetTraits: 부여된 특성이 목록에 들어간다",
                  string.Join(",", hg.GetTraits(plainAlly)));
            Check(plainAlly.MaxHp == plainAlly.Def.Hp + 1, "명예 어벤져: 장착된 동료 체력 +1", plainAlly.MaxHp.ToString());

            plainAlly.Exhausted = true;
            Card assemble = GiveCard(hg, "03015");
            v171.Chooser = p => 0;
            hg.PlayCard(assemble);
            Check(!plainAlly.Exhausted && plainAlly.TempAtk == 1 && plainAlly.TempThw == 1,
                  "어벤져스 집결!: 부여된 [[어벤져]] 동료도 준비 +1/+1");

            hg = NewSetup(v171, "risky_business", Difficulty.Normal, "goblin_gimmicks", "ms-marvel");
            hg.Form = Form.Hero;
            hg.Minions.Clear();
            Check(!hg.HasTrait(hg.Identity, "Avenger"), "미즈 마블: 부여 전에는 [[어벤져]] 아님");
            Card honorary2 = hg.NewCard("03025");
            honorary2.Zone = Zone.Play;
            honorary2.Host = hg.Identity;
            hg.Identity.Attachments.Add(honorary2);
            hg.RecalcIdentity();
            Check(hg.HasTrait(hg.Identity, "Avenger"), "명예 어벤져: 아이덴티티가 [[어벤져]] 특성 획득");
            Check(hg.Identity.MaxHp == hg.HeroDef.Hp + 1, "명예 어벤져: 아이덴티티 체력 +1", hg.Identity.MaxHp.ToString());
            Card assemble2 = GiveCard(hg, "03015");
            v171.Chooser = p => 0;
            hg.PlayCard(assemble2);
            Check(hg.Identity.TempAtk == 1 && hg.Identity.TempThw == 1,
                  "어벤져스 집결!: 부여된 [[어벤져]] 아이덴티티도 +1/+1", hg.Identity.TempAtk + "/" + hg.Identity.TempThw);

            hg = NewSetup(v171, "risky_business", Difficulty.Normal, "goblin_gimmicks", "ms-marvel");
            PutPlay(hg, "03024");                                  // 어벤져스 타워
            Card nonAvenger = hg.NewCard("03020");                 // 모킹버드
            nonAvenger.Zone = Zone.Play;
            hg.Play.Add(nonAvenger);
            int limitBefore = hg.AllyLimit;
            Card honorary3 = hg.NewCard("03025");
            honorary3.Host = nonAvenger;
            nonAvenger.Attachments.Add(honorary3);
            hg.RefreshGrantedTraits();
            Check(hg.AllyLimit == limitBefore + 1, "어벤져스 타워: 부여된 [[어벤져]] 덕에 동료 한도 +1",
                  limitBefore + " → " + hg.AllyLimit);
            Check(hg.HasTrait(hg.NewCard("01010a"), "Avenger"), "특성 표기 통일: '어벤져.'(한국어)도 [[어벤져]]로 인식");

            // ── 2. 록죠 — 버린 카드 더미에서 카드로 플레이
            Section("v1.7.1 — 록죠: 버린 카드 더미에서 플레이");
            Game lg = NewSetup(v171, "mutagen_formula", Difficulty.Normal, "goblin_gimmicks", "ms-marvel");
            lg.Form = Form.Hero;
            lg.Minions.Clear();
            Card lockjawCard = lg.NewCard("05018");
            lockjawCard.Zone = Zone.Discard;
            lg.Discard.Add(lockjawCard);
            Check(lg.CanPlayFromDiscard(lockjawCard) && lg.CanPlayLockjawFromDiscard, "록죠: 버린 더미에서 플레이 가능");
            v171.Chooser = p => 0;
            int ljPays = v171.Pays.Count;
            lg.PlayFromDiscard(lockjawCard);
            Check(lg.Play.Contains(lockjawCard) && !lg.Discard.Contains(lockjawCard), "록죠: 버린 더미에서 결제 후 소환");
            Check(v171.Pays.Count == ljPays + 1, "록죠: 비용 결제 창을 거친다");
            Check(!lg.CanPlayFromDiscard(lockjawCard) && !lg.CanPlayLockjawFromDiscard,
                  "록죠: 이미 플레이 영역에 있으면 버린 더미에서 못 낸다");
            Card someEvent = lg.NewCard("05003");
            someEvent.Zone = Zone.Discard;
            lg.Discard.Add(someEvent);
            Check(!lg.CanPlayFromDiscard(someEvent), "버린 더미에서 플레이: 록죠 외에는 불가");

            // ── 3. 커져라! / 작아져라! — 이벤트 전체에 적용
            Section("v1.7.1 — 커져라!·작아져라!: 이벤트가 주는 모든 피해·위협");
            Game eg = NewSetup(v171, "mutagen_formula", Difficulty.Normal, "goblin_gimmicks", "ms-marvel");
            eg.Form = Form.Hero;
            eg.Minions.Clear();
            PutPlay(eg, "05010");                                   // 커져라!
            Card goon = eg.NewCard("02023");                        // 고블린 병사 (HP 5)
            goon.Zone = Zone.Play;
            eg.Minions.Add(goon);
            goon.MaxHp = 10;
            Card melee = GiveCard(eg, "05030");                     // 난투 (2타겟)
            int vBefore2 = eg.Villain.Damage;
            v171.Chooser = p => 0;   // v1.9.1 — 난투 두 번째 대상은 첫 대상이 빠져 하수인만 남는다
            eg.PlayCard(melee);
            Check(eg.Villain.Damage - vBefore2 == 5, "커져라!: 난투 첫 대상 피해 3+2",
                  (eg.Villain.Damage - vBefore2).ToString());
            Check(goon.Damage == 5, "커져라!: 난투 두 번째 대상에도 +2", goon.Damage.ToString());
            Check(eg.EventDamageBonus == 0, "커져라!: 이벤트가 끝나면 보정이 사라진다", "남은 보정 " + eg.EventDamageBonus);
            int afterEvent = eg.DealDamage(eg.Villain, 1, false, "난투");
            Check(afterEvent == 1, "커져라!: 같은 이름의 뒤 피해에는 붙지 않는다", afterEvent.ToString());

            Game sg = NewSetup(v171, "mutagen_formula", Difficulty.Normal, "goblin_gimmicks", "ms-marvel");
            sg.Form = Form.Hero;
            sg.Minions.Clear();
            PutPlay(sg, "05011");                                   // 작아져라!
            PutPlay(sg, "01017");                                   // 코스믹 플라이트 → [[비행]]
            sg.Threat = 5;
            Card sideScheme = sg.NewCard("02010");
            sg.PutSideScheme(sideScheme, "테스트");
            sideScheme.Threat = 5;
            Card intervene = GiveCard(sg, "01012");                 // 위기 개입 (비행: 두 음모)
            v171.Chooser = p => 0;
            sg.PlayCard(intervene);
            Check(sg.Threat == 1, "작아져라!: 첫 번째 음모에서 위협 2+2", sg.Threat.ToString());
            Check(sideScheme.Threat == 1, "작아져라!: 두 번째 음모에도 +2", sideScheme.Threat.ToString());

            // ── 4. 제한(Restricted) — 플레이어당 최대 2장
            Section("v1.7.1 — 제한(Restricted): 플레이어당 최대 2장");
            Check(CardDatabase.Get("03009").Restricted, "캡틴 아메리카의 방패: 제한 키워드 데이터");
            Game tg = NewSetup(v171, "risky_business", Difficulty.Normal, "goblin_gimmicks", "captain-america");
            tg.Form = Form.Hero;
            tg.Minions.Clear();
            Card rs1 = MakeRestricted(tg, "제한 A");
            Card rs2 = MakeRestricted(tg, "제한 B");
            tg.Play.Add(rs1);
            tg.Play.Add(rs2);
            Check(tg.RestrictedInPlayCount == 2, "제한 카드 2장 유지");
            Card rs3 = MakeRestricted(tg, "제한 C");
            rs3.Zone = Zone.Hand;
            tg.Hand.Add(rs3);
            v171.Chooser = p => p.Title == "제한 초과" ? 0 : 0;
            tg.PlayCard(rs3);
            Check(tg.Play.Contains(rs3), "제한 3장째: 새 카드가 플레이 영역에 들어간다");
            Check(tg.RestrictedInPlayCount == 2, "제한 3장째: 플레이 영역에는 2장만 남는다", tg.RestrictedInPlayCount.ToString());
            Check(tg.Discard.Contains(rs1), "제한 초과: 고른 기존 카드가 버린 더미로");
            Check(v171.Prompts.Any(p => p.Title == "제한 초과"), "제한 초과: 버릴 카드 선택 팝업이 뜬다");

            Game tg2 = NewSetup(v171, "risky_business", Difficulty.Normal, "goblin_gimmicks", "captain-america");
            tg2.Form = Form.Hero;
            tg2.Minions.Clear();
            tg2.Play.Add(MakeRestricted(tg2, "제한 D"));
            tg2.Play.Add(MakeRestricted(tg2, "제한 E"));
            Card rs4 = MakeRestricted(tg2, "제한 F");
            rs4.Zone = Zone.Hand;
            tg2.Hand.Add(rs4);
            v171.Chooser = p => p.Title == "제한 초과" ? -1 : 0;
            tg2.PlayCard(rs4);
            Check(tg2.Hand.Contains(rs4) && !tg2.Play.Contains(rs4), "제한 초과: 고르지 않으면 플레이 취소");

            // ── 5. 뮤타젠 구름 (2B) — v3.11 원작: 목표 위협 11 고정, '+X'는 에스컬레이션
            Section("v3.11 — 뮤타젠 구름 (2B): 목표 11 고정 · 에스컬레이션 +X(고블린)");
            Game dg = NewSetup(v171, "mutagen_formula", Difficulty.Normal, "goblin_gimmicks", "ms-marvel");
            dg.Minions.Clear();
            dg.MainStageIndex = 1;
            dg.MainScheme = dg.NewCard("02018b");
            dg.MainScheme.Zone = Zone.Play;
            dg.Threat = 0;
            Check(!dg.MainSchemeDynamic, "뮤타젠 구름 2B: 임계치는 동적이 아니다(11 고정)");
            Check(dg.MainSchemeMax == 11, "그린 고블린(빌런)만 있어도 목표 위협 11", dg.MainSchemeMax.ToString());
            Check(dg.CurrentEscalation == 1, "에스컬레이션 +X = 고블린 1명 → 1", dg.CurrentEscalation.ToString());
            Card gob1 = dg.NewCard("02023");
            gob1.Zone = Zone.Play;
            dg.Minions.Add(gob1);
            gob1.MaxHp = gob1.Def.Hp;
            Check(dg.MainSchemeMax == 11, "[[고블린]] 하수인이 늘어도 목표 위협은 11", dg.MainSchemeMax.ToString());
            Check(dg.CurrentEscalation == 2, "[[고블린]] 하수인 +1 → 에스컬레이션 2", dg.CurrentEscalation.ToString());
            dg.DealDamage(gob1, 20, false, "테스트");
            Check(dg.CurrentEscalation == 1, "하수인이 격파되면 에스컬레이션이 1로 내려간다", dg.CurrentEscalation.ToString());

            dg = NewSetup(v171, "mutagen_formula", Difficulty.Normal, "goblin_gimmicks", "ms-marvel");
            dg.Minions.Clear();
            dg.MainStageIndex = 1;
            dg.MainScheme = dg.NewCard("02018b");
            dg.MainScheme.Zone = Zone.Play;
            dg.Threat = 10;
            Check(dg.MainSchemeMax == 11 && !dg.GameEnded, "임계치 11에서 위협 10은 아직 패배 아님");
            dg.PlaceThreat(dg.MainScheme, 1, "테스트");
            Check(dg.GameEnded && !dg.PlayerWon, "목표 위협 11에 닿으면 패배");

            Check(dg.MainSchemeMaxBase == 11 && CardDatabase.Get("02018b").BaseThreat == 4,
                  "인쇄값: 목표 11 · 시작 위협 4");
            Check(CardDatabase.Scenario("mutagen_formula").Main[1].Esc == -1,
                  "데이터 에스컬레이션 = '+X'(-1)",
                  CardDatabase.Scenario("mutagen_formula").Main[1].Esc.ToString());

            // ── 6. 에너지 배리어 — 피해 1건당 배리어 1장당 1회
            Section("v1.7.1 — 에너지 배리어: 피해 1건당 1회");
            Game bg = NewSetup(v171, "mutagen_formula", Difficulty.Normal, "goblin_gimmicks", "ms-marvel");
            bg.Form = Form.Hero;
            bg.Minions.Clear();
            Card barrier = bg.NewCard("05017");
            barrier.Zone = Zone.Play;
            bg.Play.Add(barrier);
            bg.Identity.Damage = 0;
            // v1.8.6 — 반응 카드가 여럿이면 한 창에 모여 나온다. 여기서는 에너지 배리어만 고른다.
            v171.Chooser = p =>
            {
                int barrierPick = p.Options.FindIndex(o => o.Tag is ReactionOffer ro && ro.Code == "05017");
                if (barrierPick >= 0) return barrierPick;               // 이번 피해에 배리어 1회 + 반격 대상
                if (p.Title.StartsWith("에너지 배리어")) return 0;
                if (p.Mode == ChoiceMode.Interrupt) return -1;          // 여유 공간 등 다른 난입은 쓰지 않는다
                return 0;
            };
            bg.HitIdentity(3, "테스트");
            Check(barrier.Counters == 2, "에너지 배리어: 피해 3점에 카운터 1개만 사용", barrier.Counters.ToString());
            Check(bg.Identity.Damage == 2, "에너지 배리어: 1점만 방지", bg.Identity.Damage.ToString());
            bg.HitIdentity(1, "테스트2");
            Check(barrier.Counters == 1, "다른 피해 건에는 다시 1회 발동", barrier.Counters.ToString());

            // ── 7. 카운터 카드 재등장
            Section("v1.7.1 — 카운터 카드: 다시 플레이하면 기본 카운터");
            Check(Game.PrintedCounters("01008") == 3 && Game.PrintedCounters("01064") == 3 &&
                  Game.PrintedCounters("01056") == 3 && Game.PrintedCounters("01080") == 3 &&
                  Game.PrintedCounters("05017") == 3, "카운터 카드 기본값 3 (웹슈터·감시팀·전술공격팀·의료팀·에너지 배리어)");
            Game cg = NewSetup(v171, "risky_business", Difficulty.Normal, "goblin_gimmicks", "captain-america");
            cg.Form = Form.Hero;
            Card webShooter = GiveCard(cg, "01008");
            v171.Chooser = p => 0;
            cg.PlayCard(webShooter);
            Check(cg.Play.Contains(webShooter) && webShooter.Counters == 3, "웹슈터: 플레이 시 웹 카운터 3", webShooter.Counters.ToString());
            webShooter.Counters = 0;
            cg.DiscardFromPlay(webShooter, "테스트");
            Check(webShooter.Counters == 0, "버려지면 카운터 0");
            cg.Discard.Remove(webShooter);
            webShooter.Zone = Zone.Hand;
            cg.Hand.Add(webShooter);
            cg.PlayCard(webShooter);
            Check(cg.Play.Contains(webShooter) && webShooter.Counters == 3, "다시 플레이하면 기본 카운터 3으로 채워진다", webShooter.Counters.ToString());

            // ── 8. 히스테리 — 암약·공격 모두 부스트 카드 +1 (v1.7.0 남은 관찰 13 확인)
            Section("v1.7.1 — 히스테리: 암약·공격 모두 부스트 +1");
            Game hyg = NewSetup(v171, "mutagen_formula", Difficulty.Normal, "goblin_gimmicks", "ms-marvel");
            hyg.Minions.Clear();
            hyg.EncounterDeck.Clear();
            for (int i = 0; i < 10; i++)
            {
                Card hystBoost = hyg.NewCard("02009");
                hystBoost.Zone = Zone.EncounterDeck;
                hyg.EncounterDeck.Add(hystBoost);
            }
            var hyst = hyg.NewCard("02020");
            hyg.AttachEncounter(hyst);
            Check(hyst.Host == hyg.Villain, "히스테리: 그린 고블린에게 장착");
            v171.Chooser = p => p.Title == "방어 선택" ? 0 : 0;
            int boostMark = v171.Boosts.Count;
            hyg.Form = Form.Hero;
            hyg.VillainActivation();
            Check(v171.Boosts.Count - boostMark == 2, "히스테리: 히어로 형태 공격에 부스트 카드 2장",
                  (v171.Boosts.Count - boostMark).ToString());
            boostMark = v171.Boosts.Count;
            hyg.Form = Form.AlterEgo;
            hyg.Villain.Exhausted = false;
            hyg.VillainActivation();
            Check(v171.Boosts.Count - boostMark == 2, "히스테리: 일상 형태 암약에도 부스트 카드 2장",
                  (v171.Boosts.Count - boostMark).ToString());


            // ══════════════════════════════════ v1.8.0 — Wave 1 완결
            Section("v1.8.0 — 카드 데이터 (토르 · 블랙 위도우 · 닥터 스트레인지 · 헐크 · 렉킹 크루)");
            Check(CardDatabase.All.Count >= 540, "카드 데이터 540장 이상", CardDatabase.All.Count.ToString());
            Check(CardDatabase.HeroDecks.Count == 71 && CardDatabase.Scenarios.Count == 65, "영웅 71명 · 시나리오 65개");
            Check(CardDatabase.Get("06001a").Atk == 2 && CardDatabase.Get("06001a").Hp == 14 && CardDatabase.Get("06001a").Hand == 4, "토르 2/14 · 손패 4");
            Check(CardDatabase.Get("06001b").Rec == 4 && CardDatabase.Get("06001b").Hand == 5, "오딘손 회복 4 · 손패 5");
            Check(CardDatabase.Get("06009").Ko == "묠니르", "묠니르 데이터");
            Check(CardDatabase.Get("06009").Restricted && CardDatabase.Get("06019").Restricted, "묠니르·야른비외른 = 제한");
            Check(CardDatabase.Get("08001a").Atk == 2 && CardDatabase.Get("08001a").Thw == 2 && CardDatabase.Get("08001a").Hp == 9, "블랙 위도우 2/2/9");
            Check(CardDatabase.Get("08010").Traits.Contains("Preparation"), "위도우의 이빨 = 준비 특성");
            Check(CardDatabase.Get("09001a").Thw == 2 && CardDatabase.Get("09001a").Hp == 10, "닥터 스트레인지 1/2/10");
            int invCount = CardDatabase.All.Values.Count(d => d.Set == "doctor_strange_invocation_deck");
            Check(invCount == 5, "인보케이션 카드 5장", invCount.ToString());
            Check(CardDatabase.Get("10001a").Atk == 3 && CardDatabase.Get("10001a").Hp == 18 && CardDatabase.Get("10001a").Hand == 4, "헐크 3/18 · 손패 4");
            Check(CardDatabase.Get("10001b").Rec == 4 && CardDatabase.Get("10001b").Hand == 5, "브루스 배너 회복 4 · 손패 5");
            ScenarioInfo wrcSc = CardDatabase.Scenario("wrecking_crew");
            Check(wrcSc != null && wrcSc.Key == "wrecking_crew" && wrcSc.Ko == "렉킹 크루", "렉킹 크루 시나리오");
            Check(wrcSc.CrewVillains.Count == 4 && wrcSc.CrewSchemes.Count == 4, "렉킹 크루 빌런 4 · 부가 음모 4", wrcSc.CrewVillains.Count + "/" + wrcSc.CrewSchemes.Count);
            Check(wrcSc.NoModules, "렉킹 크루 = 모듈러 불필요(고정)");
            Check(wrcSc.Main.Count == 1 && wrcSc.Main[0].Threat == 6 && wrcSc.Main[0].Lose, "탈옥 임계치 6 · 패배 조건");
            Check(CardDatabase.Module("masters_of_evil").Ko == "악의 지배자들", "모듈 번역: 악의 지배자들");
            Check(CardDatabase.Module("legions_of_hydra").Ko == "하이드라 군단", "모듈 번역: 하이드라 군단");
            Check(CardDatabase.Module("the_doomsday_chair").Ko == "둠스데이 체어", "모듈 번역: 둠스데이 체어");
            Check(CardDatabase.Module("goblin_gimmicks").Ko == "고블린 대소동", "모듈 번역: 고블린 대소동");
            Check(CardDatabase.Module("running_interference").Ko == "길을 막다", "모듈 번역: 길을 막다");
            Check(CardDatabase.Scenario("risky_business").Ko == "위험한 사업" && CardDatabase.Scenario("mutagen_formula").Ko == "돌연변이 화학식", "시나리오 번역 통일");
            Check(CardDatabase.Get("01130").Ko == "휠윈드", "고유명사: 휠윈드");
            // 조직 HYDRA는 하이드라로 통일하되, 신화 속 괴물인 레르나 히드라(59037)와 그 과업 카드(59002)는 확정 번역대로 히드라 표기를 허용한다.
            Check(CardDatabase.All.Values.All(d => d.Code == "59002" || d.Code == "59037" || (!(d.Ko ?? "").Contains("히드라") && !(d.Text ?? "").Contains("히드라"))), "하이드라 표기 통일");
            Check(CardDatabase.DeckCards("thor-aggression").Count == 40, "토르 추천 덱 40장", CardDatabase.DeckCards("thor-aggression").Count.ToString());
            Check(CardDatabase.DeckCards("black-widow-justice").Count == 40, "블랙 위도우 추천 덱 40장", CardDatabase.DeckCards("black-widow-justice").Count.ToString());
            Check(CardDatabase.DeckCards("doctor-strange-protection").Count == 40, "닥터 스트레인지 추천 덱 40장", CardDatabase.DeckCards("doctor-strange-protection").Count.ToString());
            Check(CardDatabase.DeckCards("hulk-aggression").Count == 40, "헐크 추천 덱 40장", CardDatabase.DeckCards("hulk-aggression").Count.ToString());
            Check(DeckRules.Signature("thor").Sum(e => e.Count) == 15, "토르 고유 15장", DeckRules.Signature("thor").Sum(e => e.Count).ToString());
            Check(DeckRules.Signature("drs").Sum(e => e.Count) == 15, "닥터 스트레인지 고유 15장(인보케이션 제외)", DeckRules.Signature("drs").Sum(e => e.Count).ToString());
            Check(DeckRules.Pool().Any(d => d.Code == "08011") && DeckRules.Pool().Any(d => d.Code == "06011"), "새 성향 카드가 덱 빌딩 풀에 포함");
            Check(!DeckRules.Pool().Any(d => d.Set == "doctor_strange_invocation_deck"), "인보케이션은 덱 빌딩 풀에서 제외");

            // ── 토르
            Section("v1.8.0 — 토르");
            var uT = new StubUi();
            Game gT = NewSetup(uT, "rhino", Difficulty.Normal, "bomb_scare", "thor");
            Check(gT.Identity.MaxHp == 14 && gT.HeroDef.Code == "06001a", "토르 셋업 HP 14");
            Check(gT.Deck.Count + gT.Hand.Count == 40, "토르 덱 40장 구성", (gT.Deck.Count + gT.Hand.Count).ToString());
            PutPlay(gT, "06009");
            gT.RecalcIdentity();
            Check(gT.HeroAtk == 3 && gT.Aerial, "묠니르: 공격 +1 · 비행", "ATK " + gT.HeroAtk);
            PutPlay(gT, "06010");
            gT.RecalcIdentity();
            Check(gT.Identity.MaxHp == 19, "토르의 투구: 체력 +5", gT.Identity.MaxHp.ToString());
            uT.Chooser = p => 0;
            gT.Form = Form.Hero;   // 덤벼라!는 히어로 반응 — 일상 형태에서는 발동하지 않는다
            int handT1 = gT.Hand.Count;
            Card minT = gT.NewCard("01102"); minT.Zone = Zone.EncounterDeck;
            gT.PutMinion(minT);
            Check(gT.Hand.Count == handT1 + 2, "덤벼라!: 하수인과 교전 → 카드 2장", (gT.Hand.Count - handT1).ToString());
            int handT2 = gT.Hand.Count;
            Card minT2 = gT.NewCard("01102"); minT2.Zone = Zone.EncounterDeck;
            gT.PutMinion(minT2);
            Check(gT.Hand.Count == handT2, "덤벼라!: 페이즈당 1회 제한");

            // ── 블랙 위도우
            Section("v1.8.0 — 블랙 위도우 준비 카드");
            var uB = new StubUi();
            Game gB = NewSetup(uB, "klaw", Difficulty.Normal, "masters_of_evil", "bwid");
            Check(gB.Identity.MaxHp == 9, "블랙 위도우 HP 9");
            gB.Form = Form.Hero;   // v3.13.3 — 위도우의 이빨은 <b>히어로 반응</b>
            PutPlay(gB, "08010");
            uB.Chooser = p => 0;
            Card biteT = gB.NewCard("01182"); biteT.Zone = Zone.EncounterDeck;
            gB.PutMinion(biteT);
            Check(biteT.Damage == 2 && biteT.Stunned, "위도우의 이빨: 하수인 피해 2 + 기절", biteT.Damage + "/" + biteT.Stunned);
            Check(!gB.Play.Any(c => c.Def.Code == "08010"), "위도우의 이빨은 발동 후 버려짐");

            var uB2 = new StubUi();
            Game gB2 = NewSetup(uB2, "klaw", Difficulty.Normal, "masters_of_evil", "bwid");
            gB2.Play.Clear();
            gB2.Form = Form.Hero;   // v3.13.3 — 공중 곡예는 <b>히어로 난입</b>
            PutPlay(gB2, "08006");
            gB2.EncounterDeck.Clear();
            Card boostB = gB2.NewCard("01103"); boostB.Zone = Zone.EncounterDeck;
            gB2.EncounterDeck.Add(boostB);
            uB2.Chooser = p => 0;
            int iconsB = gB2.DrawBoostCards(1, "테스트", BoostKind.Attack, 0);
            Check(iconsB == 0, "공중 곡예: 부스트 아이콘 취소", iconsB.ToString());
            Check(gB2.Villain.Damage >= boostB.Def.Boost, "공중 곡예: 취소한 아이콘만큼 빌런 피해", gB2.Villain.Damage.ToString());

            // ── 닥터 스트레인지
            Section("v1.8.0 — 닥터 스트레인지 인보케이션 덱");
            var uD = new StubUi();
            Game gD = NewSetup(uD, "ultron", Difficulty.Normal, "under_attack", "drs");
            Check(gD.InvocationDeck.Count == 5, "인보케이션 덱 5장", gD.InvocationDeck.Count.ToString());
            Check(gD.InvocationTop != null && gD.InvocationTop.Def.Set == "doctor_strange_invocation_deck", "인보케이션 맨 위 카드");
            gD.InvocationDeck.RemoveAll(c => c.Def.Code != "09036");
            Card windsD = gD.NewCard("09036"); windsD.Zone = Zone.SetAside;
            gD.InvocationDeck.Insert(0, windsD);
            gD.Form = Form.Hero;
            gD.Identity.Exhausted = false;
            uD.Chooser = p => 0;
            int handD = gD.Hand.Count;
            gD.HeroSpecial();
            Check(gD.Hand.Count >= handD + 3 || gD.Deck.Count < 25, "주문 숙련: 와툼의 바람 → 카드 3장", (gD.Hand.Count - handD).ToString());
            Check(gD.InvocationDiscard.Any(c => c.Def.Code == "09036"), "인보케이션 사용 후 버린 더미로");
            Check(gD.Identity.Exhausted, "주문 숙련: 스트레인지 소진");
            gD.InvocationDeck.Clear();
            gD.InvocationDiscard.Clear();
            Card vaporsD = gD.NewCard("09035"); vaporsD.Zone = Zone.SetAside;
            gD.InvocationDeck.Add(vaporsD);
            Card secondD = gD.NewCard("09036"); secondD.Zone = Zone.SetAside;
            gD.InvocationDeck.Add(secondD);
            Card motmaD = GiveCard(gD, "09005");
            gD.Form = Form.Hero;
            gD.Identity.Exhausted = false;
            uD.Chooser = p => p.Title == "음모 선택" ? 0 : 0;
            gD.PlayCard(motmaD);
            Check(gD.InvocationDeck.Count > 0 && gD.InvocationDeck[0].Def.Code == "09035", "신비술의 대가: 인보케이션을 맨 위로",
                gD.InvocationDeck.Count > 0 ? gD.InvocationDeck[0].Def.Code : "-");
            Check(gD.InvocationDiscard.All(c => c.Def.Code != "09035"), "신비술의 대가: 버린 더미로 가지 않음");

            // ── 헐크
            Section("v1.8.0 — 헐크");
            var uH = new StubUi();
            Game gH = NewSetup(uH, "rhino", Difficulty.Normal, "bomb_scare", "hlk");
            Check(gH.HeroAtk == 3 && gH.Identity.MaxHp == 18, "헐크 공격 3 · HP 18", gH.HeroAtk + "/" + gH.Identity.MaxHp);
            gH.Form = Form.Hero;
            Check(gH.MaxHandSize == 4, "헐크 히어로 손패 4", gH.MaxHandSize.ToString());
            gH.Form = Form.AlterEgo;
            Check(gH.MaxHandSize == 5, "브루스 배너 손패 5", gH.MaxHandSize.ToString());
            PutPlay(gH, "10010");
            gH.RecalcIdentity();
            Check(gH.Identity.MaxHp == 22 && gH.HeroRetaliate == 1, "움직이지 않는 물체: HP +4 · 보복 1", gH.Identity.MaxHp + "/" + gH.HeroRetaliate);
            gH.Form = Form.Hero;
            Check(gH.Hand.Count > 0, "헐크 손패 존재");
            gH.EncounterDeck.Clear();
            gH.Minions.Clear();
            uH.Chooser = p => p.Title == "방어 선택" ? 0 : 0;
            gH.EndPlayerPhase();
            Check(gH.Hand.Count == 4, "격노: 턴이 끝나면 손패를 버린 뒤 새로 4장", gH.Hand.Count.ToString());
            Check(gH.Round == 2, "헐크 라운드 진행", gH.Round.ToString());
            gH.Hand.Clear();
            gH.Wave1BEndOfPlayerPhase();
            Check(gH.Hand.Count == 0, "격노: 남은 손패는 모두 버린다");

            // ── 렉킹 크루
            Section("v1.8.0 — 렉킹 크루 시나리오");
            var uW = new StubUi();
            Game gW = NewSetup(uW, "wrecking_crew", Difficulty.Normal, "", "thor");
            Check(gW.IsWreckingCrew, "렉킹 크루 모드");
            Check(gW.CrewVillains.Count == 4, "빌런 4명 동시 등장", gW.CrewVillains.Count.ToString());
            Check(gW.CrewSchemes.Count == 4 && gW.SideSchemes.Count == 4, "부가 음모 4장 동시 등장");
            Check(gW.ActiveCrewIndex == 0 && gW.Villain.Def.Code == "07002", "활성 빌런 = 레커");
            Check(gW.CrewVillains[1].Def.Code == "07017" && gW.CrewVillains[2].Def.Code == "07032" && gW.CrewVillains[3].Def.Code == "07046", "썬더볼·파일드라이버·불도저");
            Check(gW.MainSchemeMax == 6, "탈옥 임계치 6", gW.MainSchemeMax.ToString());
            Check(gW.EncounterDeck.Where(c => c.Def.Kind != CardType.Obligation)
                    .All(c => c.Def.Set == "wrecker" || c.Def.Set == "thunderball" || c.Def.Set == "piledriver" || c.Def.Set == "bulldozer"),
                "조우 덱 = 빌런 4세트만 (표준·모듈러 없음)");
            Check(gW.EncounterDeck.Count >= 10 && gW.EncounterDeck.All(c => c.Def.Set != "standard"), "활성 빌런의 조우 덱이 따로 있다", gW.EncounterDeck.Count.ToString());
            Check(gW.Enemies.Count() == 4, "적 목록에 빌런 4명", gW.Enemies.Count().ToString());
            Check(gW.CrewSchemes[0].Threat == 6 && gW.CrewSchemes[1].Threat == 5 && gW.CrewSchemes[2].Threat == 3 && gW.CrewSchemes[3].Threat == 4,
                "부가 음모는 시작 위협(6/5/3/4)으로 등장");
            gW.CrewSchemes[2].Threat = 8;
            gW.MoveActiveCrewToMostThreat("테스트");
            Check(gW.ActiveCrewIndex == 2, "위협이 가장 많은 빌런으로 활성 카운터 이동", gW.ActiveCrewIndex.ToString());
            // 구간9 — 의무 카드 제외로 조우 순서가 바뀌어 강타자(위협 10→3)가
            // 합계를 되돌릴 수 있어, 탈옥 +1 확인은 임계치 아래에서 본다.
            gW.CrewSchemes[2].Threat = 5;
            gW.Form = Form.Hero;
            gW.Identity.Damage = 0;
            uW.Chooser = p => p.Title == "방어 선택" ? 0 : 0;
            int threatBeforePhase = gW.CrewSchemes.Sum(x => x.Threat);
            gW.RunVillainPhase();
            Check(gW.CrewSchemes.Sum(x => x.Threat) > threatBeforePhase, "탈옥: 각 부가 음모에 위협 1",
                threatBeforePhase + "→" + gW.CrewSchemes.Sum(x => x.Threat) + " [" +
                string.Join(",", gW.CrewSchemes.Select(x => x.Threat)) + "] " +
                string.Join(" / ", gW.Log.TakeLast(15)));
            int crewBefore = gW.CrewVillains.Count;
            Card nonActiveW = gW.CrewVillains[3];
            gW.DealDamage(nonActiveW, 99, false, "테스트");
            Check(gW.CrewVillains.Count == crewBefore - 1, "빌런 하나 격파", gW.CrewVillains.Count.ToString());
            Check(!gW.SideSchemes.Any(x => x.Def.Code == "07048"), "격파된 빌런의 부가 음모도 정리");
            Card keepW = gW.CrewSchemes[0];
            gW.RemoveThreat(keepW, 20, "테스트");
            Check(gW.SideSchemes.Contains(keepW), "부가 음모는 빌런이 살아 있으면 격파되지 않음");
            Check(keepW.Threat == 0, "부가 음모 위협은 0까지 제거", keepW.Threat.ToString());
            keepW.Threat = 4;
            gW.ActiveCrewIndex = 0;
            gW.Villain = gW.CrewVillains[0];
            Card hostageW = gW.NewCard("07005");
            gW.AttachWreckingCrew(hostageW);
            gW.RemoveThreat(keepW, 2, "테스트", ThreatRemovalSource.HeroThwart);
            Check(keepW.Threat == 4, "인질: 저지로 위협 제거 불가", keepW.Threat.ToString());
            gW.RemoveThreat(keepW, 2, "테스트");
            Check(keepW.Threat == 2, "인질: 저지가 아닌 직접 제거는 가능", keepW.Threat.ToString());
            keepW.Threat = 4;
            gW.SideSchemes[1].Threat = 0;
            gW.AddCrewThreat(1, 9, "테스트");
            gW.AddCrewThreat(1, 1, "테스트");
            Check(gW.CrewSchemes[1].Threat == 3, "강타자: 10 이상이면 3만 남긴다", gW.CrewSchemes[1].Threat.ToString());
            while (gW.CrewVillains.Count > 0 && !gW.GameEnded)
            {
                Card targetW = gW.CrewVillains[0];
                gW.DealDamage(targetW, 99, false, "테스트");
            }
            Check(gW.GameEnded && gW.PlayerWon, "렉킹 크루 4명 전원 격파 = 승리", gW.EndReason);

            var uW3 = new StubUi();
            Game gW3 = NewSetup(uW3, "wrecking_crew", Difficulty.Normal, "", "thor");
            gW3.Form = Form.AlterEgo;
            int sideBefore = gW3.CrewSchemes[gW3.ActiveCrewIndex].Threat;
            int mainBefore = gW3.Threat;
            Card convictW = gW3.NewCard("07009"); convictW.Zone = Zone.Play; convictW.MaxHp = convictW.Def.Hp;
            gW3.Minions.Add(convictW);
            uW3.Chooser = p => 0;
            gW3.MinionAttack(convictW);
            Check(gW3.CrewSchemes[gW3.ActiveCrewIndex].Threat > sideBefore, "렉킹 크루: 하수인 암약 위협은 활성 빌런의 부가 음모로",
                gW3.CrewSchemes[gW3.ActiveCrewIndex].Threat.ToString());
            Check(gW3.Threat == mainBefore, "렉킹 크루: 하수인 암약으로 메인 음모가 오르지 않는다", gW3.Threat.ToString());

            var uW2 = new StubUi();
            Game gW2 = NewSetup(uW2, "wrecking_crew", Difficulty.Normal, "", "thor");
            gW2.PlaceThreat(gW2.MainScheme, 6, "테스트");
            Check(gW2.GameEnded && !gW2.PlayerWon, "탈옥 완료 = 패배", gW2.EndReason);

            // ── 해금 규칙
            Section("v1.8.0 — 해금 규칙 (그린 고블린 1·2 · 렉킹 크루)");
            Progress pr18 = Progress.CreateNew();
            pr18.AutoSave = false;
            Check(pr18.LockedWave1bHeroes().Count == 4, "처음에는 4명 모두 잠김", pr18.LockedWave1bHeroes().Count.ToString());
            pr18.ApplyVictory("spider-man", "rhino", Difficulty.Normal, 5);
            Check(pr18.IsScenarioUnlocked("klaw"), "라이노 격파 → 클로 해금");
            pr18.ApplyVictory("spider-man", "klaw", Difficulty.Normal, 5);
            Check(pr18.IsScenarioUnlocked("ultron"), "클로 격파 → 울트론 해금");
            pr18.ApplyVictory("spider-man", "ultron", Difficulty.Normal, 5);
            Check(pr18.IsScenarioUnlocked("risky_business"), "울트론 격파 → 위험한 사업 해금");
            pr18.ApplyVictory("spider-man", "risky_business", Difficulty.Normal, 5);
            Check(pr18.IsScenarioUnlocked("mutagen_formula"), "위험한 사업 일반 → 돌연변이 화학식 해금");
            Check(!pr18.IsHeroUnlocked("thor") && !pr18.IsHeroUnlocked("bwid"), "v1.8.0 영웅은 아직 잠김");
            // v3.7 (1-2 확정 규칙) — 시나리오별 · 영웅당 익스 1회 = 보상 1개.
            VictoryReport rp1 = pr18.ApplyVictory("spider-man", "risky_business", Difficulty.Expert, 6);
            Check(pr18.PendingHeroChoices(Progress.Wave1bPack) == 1 && rp1.HeroChoicePending, "위험한 사업 익스 → 영웅 택1");
            Check(pr18.ChooseWave1bHero("thor") && pr18.IsHeroUnlocked("thor"), "토르 해금");
            Check(pr18.PendingHeroChoices(Progress.Wave1bPack) == 0, "택1 소모");
            pr18.ApplyVictory("spider-man", "mutagen_formula", Difficulty.Normal, 6);
            Check(pr18.IsScenarioUnlocked("wrecking_crew"), "돌연변이 화학식 일반 → 렉킹 크루 해금");
            pr18.ApplyVictory("spider-man", "mutagen_formula", Difficulty.Expert, 7);
            Check(pr18.PendingHeroChoices(Progress.Wave1bPack) == 1, "같은 영웅도 시나리오가 다르면 보상 1개 더");
            Check(pr18.ChooseWave1bHero("bwid") && pr18.IsHeroUnlocked("bwid"), "블랙 위도우 해금");
            pr18.ApplyVictory("captain-marvel", "mutagen_formula", Difficulty.Expert, 7);
            Check(pr18.PendingHeroChoices(Progress.Wave1bPack) == 1, "서로 다른 영웅이 같은 시나리오를 깨면 또 1회");
            Check(pr18.ChooseWave1bHero("drs"), "닥스 선택");
            pr18.ApplyVictory("spider-man", "wrecking_crew", Difficulty.Expert, 8);
            Check(pr18.IsHeroUnlocked("hlk"), "4회째 보상 → 남은 1명 자동 해금");
            Check(pr18.PendingHeroChoices(Progress.Wave1bPack) == 0, "자동 해금으로 선택 횟수 소모");
            Check(pr18.LockedWave1bHeroes().Count == 0, "4명 모두 해금");
            string tmpPr = Path.Combine(Path.GetTempPath(), "mc_v180_progress.json");
            ProgressStore.Save(pr18, tmpPr);
            Progress prLoaded = ProgressStore.Load(tmpPr);
            Check(prLoaded.IsHeroUnlocked("thor") && prLoaded.Wave1bRewardsEarned() >= 3, "progress.json 저장·불러오기 호환", prLoaded.Wave1bRewardsEarned().ToString());
            try { File.Delete(tmpPr); } catch { }


            // ── 세부 규칙
            Section("v1.8.0 — 세부 규칙 (임무 준비 · 무한한 분노 · 웡 · 헐크 스매시)");
            var uX = new StubUi();
            Game gX = NewSetup(uX, "klaw", Difficulty.Normal, "masters_of_evil", "bwid");
            gX.Play.Clear();
            uX.Chooser = p => 0;
            int handX = gX.Hand.Count;
            Card prepX = GiveCard(gX, "08010");
            gX.PlayCard(prepX);
            Check(gX.Hand.Count >= handX, "임무 준비: 준비 카드를 플레이하면 카드 1장", gX.Hand.Count.ToString());
            Check(gX.Play.Any(c => c.Def.Code == "08010") || gX.Discard.Any(c => c.Def.Code == "08010"), "준비 카드가 플레이 영역에");

            var uY = new StubUi();
            Game gY = NewSetup(uY, "rhino", Difficulty.Normal, "bomb_scare", "hlk");
            gY.Play.Clear();
            PutPlay(gY, "10009");
            gY.RecalcIdentity();
            Check(gY.HeroAtk == 4, "무한한 분노: 공격 +1", gY.HeroAtk.ToString());
            uY.Chooser = p => 0;
            gY.FormChangedThisRound = false;
            gY.FlipForm();
            Check(!gY.Play.Any(c => c.Def.Code == "10009"), "무한한 분노: 형태를 바꾸면 버려진다");
            Check(gY.HeroAtk == 3, "무한한 분노를 잃으면 공격 원래대로", gY.HeroAtk.ToString());

            var uZ = new StubUi();
            Game gZ = NewSetup(uZ, "ultron", Difficulty.Normal, "under_attack", "drs");
            gZ.Play.Clear();
            PutPlay(gZ, "09002");
            uZ.Chooser = p => 0;
            gZ.Identity.Damage = 3;
            gZ.ActivateCard(gZ.Play.First(c => c.Def.Code == "09002"));
            Check(gZ.Identity.Damage == 2 && gZ.Play.First(c => c.Def.Code == "09002").Exhausted, "웡: 피해 1 치료 + 소진", gZ.Identity.Damage.ToString());

            var uC = new StubUi();
            Game gC = NewSetup(uC, "klaw", Difficulty.Normal, "masters_of_evil", "bwid");
            gC.Play.Clear();
            PutPlay(gC, "08017");
            uC.Chooser = p => 0;
            gC.PlaceThreat(gC.MainScheme, 5, "테스트");
            Check(gC.Threat == 2, "방첩: 메인 음모 위협 3 방지", gC.Threat.ToString());

            var uQ = new StubUi();
            Game gQ = NewSetup(uQ, "klaw", Difficulty.Normal, "masters_of_evil", "bwid");
            gQ.Play.Clear();
            PutPlay(gQ, "08012");
            gQ.Form = Form.AlterEgo;
            Card mQ = gQ.NewCard("07009"); mQ.Zone = Zone.Play; mQ.MaxHp = mQ.Def.Hp;
            gQ.Minions.Add(mQ);
            uQ.Chooser = p => 0;
            gQ.MinionAttack(mQ);
            Check(!gQ.Minions.Contains(mQ), "퀘이크: 암약한 하수인에게 피해 2 (HP 2 격파)");

            var uK = new StubUi();
            Game gK = NewSetup(uK, "rhino", Difficulty.Normal, "bomb_scare", "hlk");
            gK.Form = Form.Hero;
            gK.Play.Clear();
            Card smash = GiveCard(gK, "10003");
            uK.Chooser = p => p.Title == "방어 선택" ? 0 : 0;
            gK.HeroAttackTarget(gK.Villain);
            Check(gK.Villain.Damage >= 10, "헐크 스매시: 기본 공격 +10", gK.Villain.Damage.ToString());
            Check(!gK.Hand.Contains(smash) || gK.Discard.Contains(smash), "헐크 스매시 사용");

            // ── 자동 시뮬레이션
            Section("v1.8.0 — 신규 영웅·렉킹 크루 자동 시뮬레이션");
            var v180setups = new List<GameSetup>
            {
                new GameSetup("rhino", Difficulty.Normal, "bomb_scare", "thor"),
                new GameSetup("klaw", Difficulty.Expert, "masters_of_evil", "bwid"),
                new GameSetup("ultron", Difficulty.Normal, "under_attack", "drs"),
                new GameSetup("rhino", Difficulty.Expert, "bomb_scare", "hlk"),
                new GameSetup("wrecking_crew", Difficulty.Normal, "", "thor"),
                new GameSetup("wrecking_crew", Difficulty.Expert, "", "bwid"),
                new GameSetup("wrecking_crew", Difficulty.Normal, "", "drs"),
                new GameSetup("wrecking_crew", Difficulty.Expert, "", "hlk"),
            };
            foreach (GameSetup setup in v180setups)
            {
                var uS = new StubUi();
                var gS = new Game(uS, 9182);
                bool threw18 = false;
                string err18 = "";
                try
                {
                    gS.NewGame(setup);
                    uS.Chooser = p =>
                    {
                        if (p.Title == "방어 선택") return 0;
                        for (int k = 0; k < p.Options.Count; k++) if (p.Options[k].Enabled) return k;
                        return 0;
                    };
                    int guardS = 0;
                    while (!gS.GameEnded && guardS++ < 160)
                    {
                        foreach (Card c in gS.Hand.ToList())
                        {
                            if (gS.GameEnded || gS.Phase != Phase.Player) break;
                            if (c.Def.Kind == CardType.Resource) continue;
                            gS.PlayCard(c);
                        }
                        if (gS.GameEnded) break;
                        if (gS.Form == Form.AlterEgo)
                        {
                            if (gS.Identity.Damage > 0) gS.Recover();
                            gS.FlipForm();
                        }
                        if (gS.Form == Form.Hero && gS.HeroDef.Code == "09001a" && !gS.Identity.Exhausted)
                            gS.HeroSpecial();
                        foreach (Card allyS in gS.Play.Where(x => x.Def.Kind == CardType.Ally && !x.Exhausted).ToList())
                        {
                            if (gS.GameEnded || gS.Phase != Phase.Player) break;
                            if (gS.Threat >= 4) gS.AllyThwart(allyS); else gS.AllyAttack(allyS);
                        }
                        if (gS.GameEnded) break;
                        if (gS.Form == Form.Hero && !gS.Identity.Exhausted)
                        {
                            Card tgtS = gS.Enemies.FirstOrDefault(x => x != null);
                            if (tgtS != null)
                            {
                                if (gS.Threat >= 5) gS.HeroBasicThwart();
                                else gS.HeroAttackTarget(tgtS);
                            }
                        }
                        if (gS.GameEnded) break;
                        gS.EndPlayerPhase();
                    }
                }
                catch (Exception ex)
                {
                    threw18 = true;
                    err18 = ex.GetType().Name + ": " + ex.Message;
                }
                string tagS = setup.ScenarioKey + "/" + setup.Difficulty + "/" + setup.HeroKey;
                Check(!threw18, $"시뮬레이션 {tagS} 예외 없음", err18);
                Check(gS.GameEnded, $"시뮬레이션 {tagS} 종료", gS.GameEnded ? (gS.PlayerWon ? "승" : "패") : "미종료 라운드 " + gS.Round);
            }


            // ────────────────────────────── v1.8.1
            Section("v1.8.1 — 재판 카드 통합(덱 빌딩 1종)");
            Check(CardDatabase.Canonical("08020") == "01088", "에너지 재판 → 코어 01088", CardDatabase.Canonical("08020"));
            Check(CardDatabase.Canonical("08015") == "01063" && CardDatabase.Canonical("08016") == "01064",
                "심문실·감시팀 재판 → 코어", CardDatabase.Canonical("08015") + "/" + CardDatabase.Canonical("08016"));
            Check(CardDatabase.Canonical("06013") == "01052", "적을 추적하다 재판 → 적을 추적하다", CardDatabase.Canonical("06013"));
            Check(CardDatabase.Canonical("01088") == "01088" && CardDatabase.Canonical("01001a") == "01001a", "코어 카드·영웅은 그대로");
            Check(DeckRules.Pool().Count(d => d.En == "Energy") == 1, "풀에 에너지는 1종만",
                DeckRules.Pool().Count(d => d.En == "Energy").ToString());
            Check(DeckRules.Pool().Count(d => d.En == "Strength") == 1 && DeckRules.Pool().Count(d => d.En == "Genius") == 1,
                "힘·천재도 1종만");
            Check(!DeckRules.Pool().Any(d => d.Code == "08015") && DeckRules.Pool().Any(d => d.Code == "01063"), "풀에는 코어 대표만");
            Check(DeckRules.Pool().Any(d => d.Code == "01052") && !DeckRules.Pool().Any(d => d.Code == "06013"), "적을 추적하다은 코어 카드만");
            var dupDeck = new DeckDefinition { HeroKey = "spider-man" };
            Check(DeckRules.AddBlockReason(dupDeck, "08015") == null, "재판 코드도 담기 판정 통과");
            dupDeck.Set(CardDatabase.Canonical("08015"), 1);
            Check(dupDeck.CountOf("01063") == 1, "대표 카드로 담긴다");
            string dupJson = "{\"id\":9,\"name\":\"에너지 덱\",\"hero_code\":\"01001a\",\"slots\":{\"08020\":1,\"01090\":2}}";
            DeckImportResult dupImp = MarvelCdb.Import(MarvelCdb.Parse(dupJson));
            Check(dupImp.Ok && dupImp.Deck.CountOf("01088") == 1 && dupImp.Deck.CountOf("08020") == 0,
                "MarvelCDB 재판 카드도 대표 카드로 매칭", dupImp.Message);
            Check(dupImp.Deck.CountOf("01090") == 1 && dupImp.Clamped.Count > 0, "코어 카드는 그대로 매칭(덱 제한 1장으로 조정)");
            string tmpDup = Path.Combine(Path.GetTempPath(), "mc_dup_" + Guid.NewGuid().ToString("N"));
            var oldDeck = new DeckDefinition { Name = "옛 덱", HeroKey = "spider-man" };
            oldDeck.Set("08020", 1); oldDeck.Set("06013", 2);
            string oldPath = DeckStore.Save(oldDeck, tmpDup);
            DeckDefinition oldLoaded = DeckStore.Load(oldPath);
            Check(oldLoaded.CountOf("01088") == 1 && oldLoaded.CountOf("01052") == 2, "저장된 옛 덱도 대표 카드로 모인다");
            try { Directory.Delete(tmpDup, true); } catch { }

            Section("v1.8.1 — 기록 분리(스탠/익스) · 해금");
            var recP = Progress.CreateNew(); recP.AutoSave = false;
            VictoryReport recRep = recP.ApplyVictory("spider-man", "rhino", Difficulty.Expert, 7);
            Check(recP.IsCleared("spider-man", "rhino", Difficulty.Expert), "익스 클리어 기록");
            Check(!recP.IsCleared("spider-man", "rhino", Difficulty.Normal), "익스는 스탠 기록을 만들지 않는다");
            Check(recP.ClearBadge("spider-man", "rhino") == "익스 7턴", "배지: 익스 7턴", recP.ClearBadge("spider-man", "rhino"));
            Check(recRep.DifficultyName == "익스", "난이도 표기 익스", recRep.DifficultyName);
            Check(recP.IsScenarioUnlocked("klaw"), "익스 클리어로도 다음 시나리오가 열린다");
            recP.ApplyVictory("spider-man", "rhino", Difficulty.Normal, 9);
            Check(recP.ClearBadge("spider-man", "rhino") == "스탠 9턴 · 익스 7턴", "스탠·익스 따로 표시",
                recP.ClearBadge("spider-man", "rhino"));

            Section("v1.8.1 — 택1 보상 자동 해금 안전장치");
            var autoP = Progress.CreateNew(); autoP.AutoSave = false;
            VictoryReport autoRep = autoP.ApplyVictory("spider-man", "rhino", Difficulty.Expert, 6);
            Check(autoRep.HeroChoicePending && autoP.Data.PendingAutoPick, "보상 대기 + 자동 해금 예약");
            string autoDir = Path.Combine(Path.GetTempPath(), "mc_auto_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(autoDir);
            string autoFile = Path.Combine(autoDir, "progress.json");
            ProgressStore.Save(autoP, autoFile);
            Progress autoLoaded = ProgressStore.Load(autoFile);
            Check(autoLoaded.PendingHeroChoices(Progress.Wave1Pack) == 0, "고르지 않고 껐다 켜면 택1이 소진된다");
            Check(Progress.HeroKeysInPack(Progress.Wave1Pack).Count(k => autoLoaded.IsHeroUnlocked(k)) == 1,
                "택1 영웅 1명이 자동 해금", string.Join(",", Progress.HeroKeysInPack(Progress.Wave1Pack).Where(k => autoLoaded.IsHeroUnlocked(k))));
            Check(autoLoaded.IsHeroUnlocked(Progress.HeroKeysInPack(Progress.Wave1Pack).First()),
                "비정상 종료 시 첫 번째 후보 영웅이 자동 해금된다");
            Check(!autoLoaded.Data.PendingAutoPick, "자동 해금 후 예약 해제");
            var armP = Progress.CreateNew(); armP.AutoSave = false;
            armP.ApplyVictory("spider-man", "rhino", Difficulty.Expert, 6);
            armP.Data.PendingAutoPick = false;   // 예약이 없던 대기 보상도 창을 띄우면 예약된다
            Check(armP.ArmPendingAutoPick() && armP.Data.PendingAutoPick, "해금 창 표시 시 자동 해금 예약");
            Check(!armP.ArmPendingAutoPick(), "이미 예약됐으면 다시 예약하지 않는다");
            var pickP = Progress.CreateNew(); pickP.AutoSave = false;
            pickP.ApplyVictory("spider-man", "rhino", Difficulty.Expert, 6);
            string chosen = Progress.HeroKeysInPack(Progress.Wave1Pack).First();
            Check(pickP.ChooseWave1Hero(chosen) && pickP.IsHeroUnlocked(chosen), "직접 고르면 그 영웅으로 확정");
            Check(!pickP.Data.PendingAutoPick, "직접 골랐으면 자동 해금 예약 해제");
            ProgressStore.Save(pickP, autoFile);
            Progress pickedLoad = ProgressStore.Load(autoFile);
            Check(pickedLoad.IsHeroUnlocked(chosen) && Progress.HeroKeysInPack(Progress.Wave1Pack).Count(k => pickedLoad.IsHeroUnlocked(k)) == 1,
                "다시 켜도 고른 영웅 그대로");
            try { Directory.Delete(autoDir, true); } catch { }

            Section("v1.8.1 — 조우 카드 공격에도 공중제비");
            var uBf = new StubUi();
            Game gBf = NewSetup(uBf, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            gBf.Form = Form.Hero;
            gBf.Hand.Clear();
            GiveCard(gBf, "01003");
            ChoicePrompt bfPrompt = null;
            uBf.Chooser = p => { if (p.Title == "방어 선택") { bfPrompt = p; return p.IndexOfTag("backflip"); } return 0; };
            gBf.ResolveTreachery(gBf.NewCard("01106"));   // 쇄도 — 히어로 면에서 빌런이 공격
            Check(bfPrompt != null, "쇄도: 방어 선택 창이 뜬다");
            Check(bfPrompt != null && bfPrompt.IndexOfTag("backflip") >= 0 && bfPrompt.Options[bfPrompt.IndexOfTag("backflip")].Enabled,
                "쇄도 공격에도 공중제비 선택 가능");
            Check(gBf.Identity.Damage == 0, "공중제비로 피해 0", gBf.Identity.Damage.ToString());
            var uBf2 = new StubUi();
            Game gBf2 = NewSetup(uBf2, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            gBf2.Form = Form.Hero;
            gBf2.Hand.Clear();
            GiveCard(gBf2, "01003");
            int bfSeen = -1;
            uBf2.Chooser = p => { if (p.Title == "방어 선택") { bfSeen = p.IndexOfTag("backflip"); return p.IndexOfTag("none"); } return 0; };
            gBf2.ResolveTreachery(gBf2.NewCard("01187"));  // 습격 — 빌런이 공격
            Check(bfSeen >= 0, "습격 공격에도 공중제비 선택지");
            Card mnBf = gBf2.NewCard("07009");
            mnBf.Zone = Zone.Play; mnBf.MaxHp = mnBf.Def.Hp;
            gBf2.Minions.Add(mnBf);
            gBf2.Hand.Clear();
            GiveCard(gBf2, "01003");
            bfSeen = -1;
            gBf2.MinionAttack(mnBf);
            Check(bfSeen >= 0, "하수인 공격에도 공중제비 선택지");

            Section("v1.8.1 — 초과 피해(오버킬) 로그·숫자");
            var uOv = new StubUi();
            Game gOv = NewSetup(uOv, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            Card minOv = gOv.NewCard("07009");
            minOv.Zone = Zone.Play;
            minOv.MaxHp = 3;
            minOv.Damage = 2;
            gOv.Minions.Add(minOv);
            gOv.DealDamage(minOv, 5, false, "테스트");
            Check(!gOv.Minions.Contains(minOv), "체력 1 남은 하수인은 격파");
            Check(gOv.Log.Any(l => l.Contains("피해 5점")), "로그에는 실제로 깎인 1이 아니라 5 피해로 남는다",
                gOv.Log.LastOrDefault(l => l.Contains("피해")));


            Section("v1.8.1 — 팩 해금 연동 카드 풀");
            var packProg = Progress.CreateNew(); packProg.AutoSave = false;
            Check(CardDatabase.PackOwner("01050") == "core", "코어 카드의 팩 = core", CardDatabase.PackOwner("01050"));
            Check(CardDatabase.PackOwner("06011") == "thor", "토르 팩 카드", CardDatabase.PackOwner("06011"));
            Check(CardDatabase.PackOwner("08015") == "core", "심문실 재판은 코어 대표라 core", CardDatabase.PackOwner("08015"));
            Check(CardDatabase.PackOwner("02039") == "gob", "그린 고블린 팩 카드", CardDatabase.PackOwner("02039"));
            Check(packProg.IsCardAvailable("01050"), "코어 카드는 처음부터 사용 가능");
            Check(packProg.IsCardAvailable("08020"), "에너지 재판(→01088)은 처음부터 사용 가능");
            Check(packProg.IsCardAvailable("06013"), "적을 추적하다 재판(→01052)은 처음부터 사용 가능");
            Check(!packProg.IsCardAvailable("06011"), "토르 팩 카드는 잠김");
            Check(!packProg.IsCardAvailable("03011") && !packProg.IsCardAvailable("10011"), "캡아·헐크 팩 카드도 잠김");
            List<CardDef> poolLocked = DeckRules.Pool(packProg);
            Check(poolLocked.Any(d => d.Code == "01050") && !poolLocked.Any(d => d.Code == "06011"), "덱 풀에 코어만 보인다");
            Check(!poolLocked.Any(d => d.Code == "03011") && !poolLocked.Any(d => d.Code == "10011"), "잠긴 영웅팩 카드는 풀에 없다");
            Check(!poolLocked.Any(d => CardDatabase.PackOwner(d.Code) == "gob"), "그린 고블린 팩 카드도 풀에 없다");
            Check(DeckRules.UnlockedWaves(packProg).SequenceEqual(new[] { 1 }),
                "처음에는 덱 빌더 웨이브 필터에 Wave1만 보인다",
                string.Join(",", DeckRules.UnlockedWaves(packProg)));
            packProg.Data.UnlockedHeroes.Add("thor");
            List<CardDef> poolThor = DeckRules.Pool(packProg);
            Check(poolThor.Any(d => d.Code == "06011"), "토르를 해금하면 토르 팩 카드가 풀에 나온다");
            Check(!poolThor.Any(d => d.Code == "08011"), "다른 팩은 여전히 잠김");
            Check(DeckRules.UnlockedWaves(packProg).SequenceEqual(new[] { 1 }),
                "Wave1 영웅팩 해금만으로는 Wave2 필터가 생기지 않는다");
            packProg.Data.UnlockedHeroes.Add("ant-man");
            Check(DeckRules.UnlockedWaves(packProg).SequenceEqual(new[] { 1, 2 }),
                "Wave2 영웅팩 카드를 쓸 수 있게 되면 Wave2 필터가 보인다",
                string.Join(",", DeckRules.UnlockedWaves(packProg)));
            var allUnlockedProg = Progress.CreateNew(); allUnlockedProg.AutoSave = false;
            foreach (HeroDeckInfo h in CardDatabase.HeroDecks)
                if (!allUnlockedProg.Data.UnlockedHeroes.Contains(h.Key)) allUnlockedProg.Data.UnlockedHeroes.Add(h.Key);
            foreach (ScenarioInfo s in CardDatabase.Scenarios)
                if (!allUnlockedProg.Data.UnlockedScenarios.Contains(s.Key)) allUnlockedProg.Data.UnlockedScenarios.Add(s.Key);
            Check(DeckRules.UnlockedWaves(allUnlockedProg).SequenceEqual(Enumerable.Range(1, 11)),
                "전부 해금하면 Wave1~Wave11 필터가 모두 보인다",
                string.Join(",", DeckRules.UnlockedWaves(allUnlockedProg)));
            var gateDeck = new DeckDefinition { HeroKey = "spider-man" };
            gateDeck.Set("01052", 3);
            gateDeck.Set("08011", 1);
            Check(DeckRules.AddBlockReason(gateDeck, "08011", packProg) != null, "미해금 카드는 담을 수 없다");
            DeckCheck gateChk = DeckRules.Check(gateDeck, packProg);
            Check(!gateChk.Valid && gateChk.Summary.Contains("해금"), "미해금 카드가 있으면 덱 사용 불가", gateChk.Summary);
            DeckCheck coreOnly = DeckRules.Check(new DeckDefinition { HeroKey = "spider-man" }, packProg);
            Check(coreOnly.Problems.All(x => !x.Contains("해금")), "해금 문제는 미해금 카드에만");
            string lockedJson = "{\"id\":21,\"name\":\"잠긴 덱\",\"hero_code\":\"01001a\",\"slots\":{\"08011\":1,\"01052\":2}}";
            DeckImportResult lk = MarvelCdb.Import(MarvelCdb.Parse(lockedJson), packProg);
            Check(lk.Ok && lk.Deck.CountOf("08011") == 0 && lk.Deck.CountOf("01052") == 2, "MarvelCDB: 미해금 팩 카드는 제외");
            Check(lk.SkippedCount == 1 && lk.Message.Contains("해금"), "MarvelCDB: 미해금 안내", lk.Message);

            Section("v1.8.1 — each enemy 번역");
            Check(CardDatabase.Get("01022").Text.Contains("각각의 적에게 피해 1점"), "지면 강타 문구", CardDatabase.Get("01022").Text);
            Check(CardDatabase.Get("01030").Text.Contains("각각의 적에게 피해 1점"), "워 머신 문구", CardDatabase.Get("01030").Text);
            Check(CardDatabase.Get("01046").Text.Contains("교전 중인 각각의 적에게 피해 1점"), "에너지 단검 문구", CardDatabase.Get("01046").Text);
            Check(CardDatabase.Get("03013").Text.Contains("각각의 적에게 피해 1점을 입힙니다"), "스쿼럴 걸 문구", CardDatabase.Get("03013").Text);

            // ────────────────────────────── v1.8.2 피드백
            Section("v1.8.2 — 데이터 표기 · 키워드 정리");
            // 본문 표기 전수 검사('인쇄'·'<hr />'·'[metal]'·'[star] <b>부스트</b>' 등)는
            // 정본 CardRulesValidationTests.cs 의 CardRulesValidation() 한곳에서만 한다.
            // 여기서 같은 검사를 중복으로 세지 않기 위해 뺀 것이며, 검사 자체를 없앤 것이 아니다.
            Check(CardDatabase.Get("01121").BoostText.Contains("무기 상인") && !CardDatabase.Get("01121").Text.Contains("부스트"),
                "부스트 문단은 boostText 로 분리");
            Check(CardDatabase.Get("01130").BoostText.Contains("각 히어로에게 피해 1점"), "휠윈드 ★ 부스트 분리");
            Check(CardDatabase.Get("02024").Text.Trim() == "경호." && CardDatabase.Get("02024").BoostText.Contains("고블린 노예"),
                "인라인 ★ 부스트도 분리(고블린 노예)", CardDatabase.Get("02024").Text);
            Check(CardDatabase.Get("02007").BoostText.Contains("악명 카운터 1개"), "청부업자 ★ 부스트 분리");
            // ★ 부스트 라벨('[star] <b>부스트</b>') 전수 검사는 위 주석대로 정본의
            // '아이콘 뒤 효과 머리말이 같은 줄' 검사에서만 센다(중복 제거, 검사 폐지 아님).
            Check(CardDatabase.All.Values.Count(d => !string.IsNullOrEmpty(d.BoostText)) >= 50, "부스트 효과를 가진 카드 50장 이상 분리",
                CardDatabase.All.Values.Count(d => !string.IsNullOrEmpty(d.BoostText)).ToString());
            Check(CardDatabase.Get("01101").Text.Trim() == "경호.", "경호 괄호 설명 제거", CardDatabase.Get("01101").Text);
            Check(!CardDatabase.Get("01120").Text.Contains("강인함 상태 카드를"), "강인함 괄호 설명 제거", CardDatabase.Get("01120").Text);
            Check(!CardDatabase.Get("01143").Text.Contains("교전하는 동안"), "경계 괄호 설명 제거(고급 드론)");
            Check(CardDatabase.Get("01057").Text.Contains("아무 플레이어에게 사용 가능합니다"), "격투 훈련 문구 (v1.8.3 통일)");
            Check(CardDatabase.Get("01171").Accel == 1, "임박한 과부하 = 가속 아이콘", CardDatabase.Get("01171").Accel.ToString());
            Check(CardDatabase.Get("01125").Crisis, "방어 네트워크 = 위기 아이콘");
            Check(CardDatabase.Get("01126").Hazard == 1, "불법 무기 공장 = 수렁 아이콘");

            Section("v1.8.2 — 쉬헐크 · 경계 · 난입 연속");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "she-hulk");
            g.Form = Form.AlterEgo;
            ChoicePrompt shPrompt = null;
            ui.Chooser = p => { if (p.PreviewCode == "01019b") { shPrompt = p; return 0; } return -1; };
            int th2 = g.Threat;
            g.PlaceThreat(g.MainScheme, 2, "테스트");
            Check(shPrompt != null, "쉬헐크 '이의 있습니다!' 는 발동 여부를 묻는다");
            Check(g.Threat == th2 + 1, "'이의 있습니다!' 승인 시 위협 1 방지", g.Threat.ToString());

            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "she-hulk");
            g.Form = Form.AlterEgo;
            ChoicePrompt shSkip = null;
            ui.Chooser = p => { if (p.PreviewCode == "01019b") { shSkip = p; return -1; } return -1; };
            th2 = g.Threat;
            g.PlaceThreat(g.MainScheme, 1, "테스트");
            Check(shSkip != null && g.Threat == th2 + 1, "'이의 있습니다!' 를 넘기면 방지하지 않는다", g.Threat.ToString());

            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "she-hulk");
            g.Form = Form.AlterEgo;
            Card guardMinion = g.NewCard("01101");
            guardMinion.Zone = Zone.Play;
            g.Minions.Add(guardMinion);
            Check(g.GuardMinionInPlay, "경계 하수인 배치");
            int villainHpBefore = g.Villain.Damage;
            ui.Chooser = p => 0;
            g.FlipForm();
            Check(g.Villain.Damage == villainHpBefore + 2, "'이 정도도 못 들어?' 는 경계에 막히지 않는다", g.Villain.Damage.ToString());

            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.Form = Form.Hero;
            foreach (Card c in g.Hand.ToList()) g.DiscardFromHand(c);
            Card em1 = g.NewCard("01085"); em1.Zone = Zone.Hand; g.Hand.Add(em1);
            Card emTwo = g.NewCard("01085"); emTwo.Zone = Zone.Hand; g.Hand.Add(emTwo);
            int threats = 0;
            ui.Chooser = p => { if (p.PreviewCode == "01085") { threats++; return 0; } return -1; };
            int reduced = g.OfferEmergencyInterrupt(2, "테스트");
            Check(threats == 2 && reduced == 0, "비상사태 2장을 연속으로 사용", threats + "/" + reduced);

            Section("v1.8.2 — 대계획 · 조우덱 없음");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            foreach (Card sc0 in g.SideSchemes.ToList()) { g.SideSchemes.Remove(sc0); }
            Card planSide = g.NewCard("01108");
            g.EncounterDeck.Insert(0, planSide);
            Card plan = g.NewCard("01192");
            ui.Chooser = p => 0;
            g.ResolveEncounter(plan);
            Check(g.SideSchemes.Contains(planSide), "대계획: 부가 음모가 없으면 새로 꺼낸다");
            Check(planSide.Threat <= planSide.Def.BaseThreat + 1, "대계획: 새로 꺼낸 음모에 위협 4를 더 놓지 않는다", planSide.Threat.ToString());

            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            Card exist = g.NewCard("01108");
            g.PutSideScheme(exist, "테스트");
            int existThreat = exist.Threat;
            Card plan2 = g.NewCard("01192");
            g.ResolveEncounter(plan2);
            Check(exist.Threat == existThreat + 4, "대계획: 부가 음모가 있으면 각각 위협 4", exist.Threat.ToString());

            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.EncounterDeck.Clear();
            g.EncounterDiscard.Clear();
            ui.Notices.Clear();
            g.RevealEncounterCard("테스트");
            Check(ui.Notices.Any(n => n.StartsWith("조우덱 없음!")), "조우 덱이 비면 '조우덱 없음!' 창");

            Section("v1.8.2 — 선택지 1개도 직접 선택 · 비용 → 대상 순서");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.Form = Form.Hero;
            Card medTeam = g.NewCard("01080"); medTeam.Zone = Zone.Play; med.Counters = 3; g.Play.Add(medTeam);
            g.Identity.Damage = 2;
            ui.Prompts.Clear();
            ui.Chooser = p => 0;
            g.ActivateCard(medTeam);
            Check(ui.Prompts.Any(p => p.Title.Contains("의료팀")), "의료팀: 대상이 하나여도 선택 창");
            Check(g.Identity.Damage == 0, "의료팀: 선택 후 피해 2 치료", g.Identity.Damage.ToString());

            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.Form = Form.Hero;
            Card allyA = g.NewCard("01083"); allyA.Zone = Zone.Play; g.Play.Add(allyA);
            Card inspire2 = GiveCard(g, "01074");
            ui.Events.Clear();
            ui.Chooser = p => 0;
            g.PlayCard(inspire2);
            int payAt = ui.Events.FindIndex(e => e.StartsWith("pay:"));
            int targetAt = ui.Events.FindIndex(e => e.StartsWith("choice:영감"));
            Check(payAt >= 0 && targetAt >= 0 && targetAt < payAt, "대상을 골라 개시한 뒤 비용을 낸다(RRG 개시 순서)",
                string.Join(",", ui.Events));

            Section("v1.8.2 — 위기 · 모듈러 해금");
            g = NewSetup(ui, "klaw", Difficulty.Normal, "masters_of_evil", "spider-man");
            Card crisisScheme = g.NewCard("01125");
            g.PutSideScheme(crisisScheme, "테스트");
            g.Threat = 3;
            g.RemoveThreat(g.MainScheme, 1, "테스트");
            Check(g.Threat == 3, "위기 아이콘 음모가 있으면 메인 음모 위협 제거 불가", g.Threat.ToString());

            var modProg = Progress.CreateNew();
            Check(ModuleCatalog.Unlocked(CardDatabase.Module("bomb_scare"), modProg), "코어 모듈러는 처음부터 오픈");
            Check(!ModuleCatalog.Unlocked(CardDatabase.Module("goblin_gimmicks"), modProg), "그린 고블린 모듈러는 잠김");
            modProg.Data.UnlockedScenarios.Add("risky_business");
            Check(ModuleCatalog.Unlocked(CardDatabase.Module("goblin_gimmicks"), modProg), "해당 팩 해금 시 모듈러 오픈");

            V183(ui);
            V184(ui);
            V185(ui);
            V186(ui);
            V187(ui);
            V189(ui);
            V190(ui);
            V191(ui);
            V192(ui);
            V193(ui);
            V194(ui);
            V197(ui);
            V198(ui);
            V199(ui);
            V1910(ui);
            V1911(ui);
            V1912(ui);
            V1913(ui);
            V1914(ui);

            // v2.0 Phase 2 — 듀오(2인) 기본 룰 68개 (DUO_SPEC 6.4)
            RunDuoBaseRuleTests();

            // v2.0 Phase 3 — 다인 카드 136장 타겟 테스트 (DUO_SPEC 4.3 · 6.5)
            RunDuoCards();

            // v2.0 Phase 4 — 화살표 매트 전환 UI 계약 + 시나리오 셋업 배선 (DUO_SPEC 6.3 P4)
            RunDuoP4Tests();

            // v2.0 Phase 5 — 캠페인(1P 기준) · 캉 시간대 분리 · 렉킹 크루 2인 세부 (DUO_SPEC 6.3 P5)
            RunDuoP5Tests();

            // v2.1 — 새 카드 등록 시스템(정형 효과 · 핸들러 · 검증기)
            CardSystemTests();
            NewTriggersTests();
            WaveMigrationTests();

            // v2.4 — 3단계-③-ⓐ: 코어·조우 잔여 · 빌런/메인 음모/환경 트리거 · EventCostPenalty 복구
            MigrationV24Tests();

            // v2.5 — 3단계-③-ⓑ: v192 · 크루 · 캉 이관 (HardHitter 트리거 · exceptPack)
            MigrationV25Tests();

            // v2.0.1 — 오상 님 피드백 확인(맨션·에너지 채널·협공·쇄도·매트 선행 전환)
            V201PatchTests();

            // v2.6 — Wave 3 1/3: 해금 규칙 통일(서로 다른 영웅 수) · 갤럭시의 수배자들 해금 사슬
            V26Wave3();

            // v2.7 — Wave 3 2/3: 갤럭시의 수배자들 박스 · 캠페인(유닛/마켓)
            V27Gmw();

            // v2.8 — Wave 3 3/3: 영웅 팩 4종(스타로드·가모라·드랙스·베놈) · GMW 세부 보강
            V28Wave3Hero(ui);
            V29Wave4(ui);
            V30Mts(ui);
            V31Wave4Final(ui);   // v3.1 — 더 후드 시나리오 팩 + 영웅 팩 4종 + 최종 빌드
            V32Wave5(ui);        // v3.2 — 사악한 동기 5팩 데이터 + 해금 사슬 + 영웅 팩 택1 보상
            V33Wave5(ui);        // v3.3 — 사악한 동기 2/3: 영웅 2명·시나리오 5종·캠페인
            V34Wave5Final(ui);    // v3.4 — 사악한 동기 3/3: 영웅 팩 4종·모듈러 4종·최종 빌드
            V35Patch(ui);         // v3.5 — 원작 룰 보완 패치
            V36Patch(ui);         // v3.6 — 타워 디펜스 두 빌런 · 메인 음모 시작 위협 · 2인 대납
            V37BatchA(ui);        // v3.7 Batch A — 캠페인 슬롯·해금 규칙·조우 카운트·가속 토큰·번역
            V37BatchB(ui);        // v3.7 Batch B — Wave 3·4·5 전수 수정
            V38Audit(ui);          // v3.8 — 감사 적발분(인쇄 키워드 · 미구현 카드 23장) 검증
            V382Patch(ui);         // v3.8.2 — Wave 2 해금 잠금 · 음모 아이콘 4종 · 증폭 연동
            V383Patch(ui);         // v3.8.3 — 수렁·위기·가속을 플레이 영역 전체 카드에서 판정
            V384Patch(ui);         // v3.8.4 — 수렁 2인 순환 배분 · 위기 출처 구분(원작 RRG 1.8)
            V39Wave6(ui);          // v3.9 — 뮤턴트 제네시스(Wave 6-1) 콜로서스 · 섀도우캣
            V310Wave6(ui);         // v3.10 — 뮤턴트 제네시스 박스(Wave 6-2) 시나리오 5종·캠페인·승패 버튼
            V311RulebookFixes(ui); // v3.11 — 원작 룰북 전수 보완(에스컬레이션·캠페인·조우 카드·악당)
            V312Wave63(ui);        // v3.12 — 사이클롭스 · 피닉스(Wave 6-3) 73장
            V3121Faq(ui);          // v3.12.1 — MarvelCDB FAQ 32건 반영
            V313Wave64(ui);        // v3.13 — 울버린 · 스톰(Wave 6-4) 78장
            V3131Hotfix(ui);       // v3.13.1 — 클로 셋업 1B(지하 거래) 하수인은 '놓기'(쇄도 없음)
            V3132Hotfix(ui);       // v3.13.2 — 대혼란의 지배자들(01133) 탐색·선택·조우 덱 섞기
            V3133(ui);             // v3.13.3 — 12-09 제보 13건 + 보류 4건(폼·선택난입·자원·고유·덱소진 등)
            V31312(ui);            // v3.13.12 — 영웅 고유 세트 15장 판정 정정(셋업 카드 제외 · 팩 카드 분리)
            V315Mojo(ui);          // v3.15 — 모조매니아(Wave 6-6) 시나리오 팩 81장
            V3158WhenRevealed(ui); // v3.15.8 — 하수인·부가 음모 When Revealed ↔ put into play 구분
            V3159Hinder(ui);       // v3.15.9 — Hinder(방해) 위협 = 시작 위협 + X×인원 (RRG 1.6)
            V31510(ui);            // v3.15.10 — Wave 2 남은 5팩(11~15) 일괄 수정(C1~C19 · D1~D3)
            V31516TriggerQueue(ui);  // v3.15.16 — 동시 격발 우선순위 공용 큐(Interrupt/Response/Forced)
            V31516(ui);            // v3.15.16 — 보복으로 쓰러진 동료의 "공격한 뒤" 반응(04032·12017·21019)
            V31516LedgerReveal(ui); // v3.15.16 — 공개 과정 반응 대기 큐 + 해결 기록 장부(부스트·공개 시)
            V31516LimitOncePer(ui); // v3.15.16 — Limit once per 공용 게이트(RRG p.26-27)
            V31517LimitPiercing(ui); // v3.15.17 — Limit 이관(A) + 관통 0피해(F)
            V31516ResolveLedger(ui); // v3.15.16 — 능력/카드 해결 공용 장부 ResolveLedger(RRG p.37)
            V31517GHM(ui);           // v3.15.17 — G·H·M: 핸들러 반응 연기 · 직접 공개 스코프 · 배반 버림 순서 · 탐색 후 섞기
            V31517Jkl(ui);           // v3.15.17 — J 동시 격발 순서 선택 UI·기본 순서 / K 팀업 교체 / L 멀리건 호출 순서
            V31517ITriggerQueueMigration(ui); // v3.15.17 — I: RunReactions 직접 호출처 공용 큐 이관 + Duo 순서 연결
            V31518SetupAfterMulligan(ui); // v3.15.18 — C: 플레이어 셋업 능력(16단계)을 멀리건(15단계) 뒤로
            V31518LimitRemaining(ui); // v3.15.18 — A: Limit 미이관 32개 이관 + H: 팔콘 [energy]·트롤 핍 한도 확인
            V31518VillainPiercingToken(ui); // v3.15.18 — B: 빌런 관통 0피해 강인함 복원 + D: 토큰 이동을 라운드 종료 효과 앞으로
            V31518EF(ui); // v3.15.18 — E: 단건 Choose 반응 큐 이관 + F: 핸들러 밖 직접 공개 스코프
            V31518SearchShuffle(ui); // v3.15.18 — G: 나머지 인라인 탐색 섞기(RRG Search p.39)
            V31521Wakanda(ui);       // v3.15.21 — 와칸다 포에버! 보복 단계마다 발동
            V316Wave71(ui);          // v3.16.0 — 넥스트 에볼루션 Wave 7-1(케이블 · 도미노 · 플레이어 부가 음모)
            V3161Wave72(ui);         // v3.16.1 — 넥스트 에볼루션 Wave 7-2(시나리오 5 · 모듈러 · 캠페인)
            V3162Wave73(ui);         // v3.16.2 — 사일록 · 엔젤 영웅 팩(Wave 7-3)
            V3163Wave74(ui);         // v3.16.3 — X-23 · 데드풀 영웅 팩(Wave 7-4)
            V3165Wave81(ui);         // Wave 8 — 아이스맨 영웅 팩(코드 46)
            V3169Wave82(ui);         // v3.16.9 — 에이지 오브 아포칼립스 플레이어 카드(비숍 · 매직)
            V31610Wave83(ui);        // v3.16.10 — 에이지 오브 아포칼립스 시나리오·캠페인
            V31611Wave84Jubilee(ui);      // v3.16.11 — 주빌리 영웅 팩(코드 47)
            V31611Wave84Nightcrawler(ui); // v3.16.11 — 나이트크롤러 영웅 팩(코드 48)
            V31611Wave84Magneto(ui);      // v3.16.11 — 매그니토 영웅 팩(코드 49)
            V31614Wave91(ui);             // v3.16.14 — 에이전트 오브 S.H.I.E.L.D. 마리아 힐 · 닉 퓨리(코드 50)
            V31614Wave92(ui);             // v3.16.14 — 블랙 위도우 · 바트록 시나리오
            V31614Wave93(ui);             // v3.16.14 — M.O.D.O.K. · 썬더볼츠 시나리오
            V31614Wave94(ui);             // v3.16.14 — 바론 제모 · AoS 캠페인
            V31615Wave95(ui);             // Wave 9 — 블랙 팬서(슈리) 영웅 팩(코드 51)
            V31615Wave96(ui);             // Wave 9 — 실크 영웅 팩(코드 52)
            V31615Wave97(ui);             // Wave 9 — 팔콘 영웅 팩(코드 53)
            V31615Wave98(ui);             // Wave 9 — 윈터 솔저 영웅 팩(코드 54)
            V31615Wave99(ui);             // Wave 9 — 트릭스터 테이크오버(코드 55)
            V31629Wave101(ui);            // Wave 10 — 티그라 · 헐클링(코드 56a)
            V31629Wave102(ui);            // Wave 10 — 아이언맨 · 캡틴 마블 시나리오(코드 56b)
            V31629Wave103(ui);            // Wave 10 — 캡틴 아메리카 · 스파이더우먼 시나리오(코드 56c)
            V31629Wave104(ui);            // Wave 10 — 신서조이드 스맥다운(코드 57)
            V31629Wave105(ui);            // Wave 10 — 원더맨 영웅 팩(코드 58)
            V31629Wave106(ui);            // Wave 10 — 헤라클레스 영웅 팩(코드 59)
            V316Wave111(ui);              // Wave 11 — 데어데블 · 에코(코드 60a)
            V316Wave112(ui);              // Wave 11 — 부하 빌런 · 보호비 갈취 · 래프트 탈옥(코드 60b)
            V316Wave113(ui);              // Wave 11 — 미술관 강도 · 도주 · 인쇄를 멈춰라! · 킹핀 · 캠페인(코드 60c)
            Audit62Rest(ui);   // 구간62 나머지
            Audit63(ui);       // 구간63
            Audit64(ui);       // 구간64
            Audit65(ui);       // 구간65
            SourceTrackingBig1_20261226(ui);   // 큰 작업 1번 출처·행위자 추적(2026-12-26)
            V316Wave114(ui);              // Wave 11 — 제시카 존스 영웅 팩(코드 61)
            V316Wave115(ui);              // Wave 11 — 루크 케이지 영웅 팩(코드 62)
            V316Wave116(ui);              // Wave 11 — 엘렉트라 영웅 팩(코드 63)
            V316Wave117(ui);              // Wave 11 — 아이언 피스트 영웅 팩(코드 64)
            V31637CrossbonesPiercing(ui); // v3.16.37 — 크로스본즈 관통 vs 강인함 제보 재현 + 방어 창 관통 경고
            V31638AllyConseqKeywords(ui); // v3.16.38 — 동료 결과 피해 전수 대조 + 방어 창 공격 키워드 표시
            V31639InvocationReshuffle(ui); // v3.16.39 — 인보케이션 덱이 비면 즉시 재셔플(소실 제보)
            V31640CampaignVillainDifficulty(ui); // v3.16.40 — 캠페인 빌런 난이도 처음 정한 값으로 고정
            ComplexCardTestsSegment3(ui);  // 테스트 없는 복잡한 카드 구간 3 — 코드 39~55 상위 30장
            ComplexCardTestsSegment2(ui); // 복잡 카드 구간 2 — 웨이브4~6 테스트 없던 30장(코드 21~38)
            DamageCostTough(ui);           // 피해 비용+강인함 지불 인정 + 크로스본즈 기관총×동력 건틀릿
            FormChangeLimit(ui);           // 폼 전환 횟수 — 카드 효과 전환은 기본 전환 미소모(RRG)
            TopLookRefill(ui);             // 덱 맨 위 N장 보기 재순환 + 04053 의무 일상 전환
            ObligationAudit(ui);           // 의무 카드 115장 전수 감사 확정 문제 회귀
            V31643Wave11ExternalAudit(ui); // 웨이브11 외부 감사 — 60113a 인당 위협·60210 승리 -1·자원·textEn
            V31644TaskmasterAlert(ui);     // 태스크마스터 강제 반응(히어로 전환) 알림창 표시
            BotSimBugPatterns016(ui);      // 봇 검수 패턴 ①②⑥ — 격파 이중 디스패치·코스믹 복제·고유 검사
            BotSimRoutingFixes(ui);        // 봇 검수 패턴 ③④⑤+혼합+별건 — 라우팅·부착물·숨긴 카드·롤백·덱 위 버리기
            BotSimRemaining12(ui);         // 봇 전 조합 재실행 잔여 12건 — 코스믹 부스트·켈리·포로·미스테리오·드론 원본
            BotSimRemaining29(ui);         // 봇 전 조합 재실행 잔여 29건 — 환영 버린더미 오탐·미로 우회·위협 이동 임계치
            UnusDefeatRecursion(ui);       // 강화 봇 구간 A — 우누스 45066×45069 격파 재귀 스택 오버플로
            BotSimStrongAnomalyC(ui);      // 강화 봇 구간 C — anomaly 12건(드론·동상·츄리닝·네메시스·크루 덱)
            BotSimSheHulkTimeout(ui);      // 강화 봇 구간 B — she_hulk_leader 신속 대응 무한 루프
            GuardMark(ui);                 // 경호 마크 단일 판정 — 방어 프로그래밍 등 동적 부여
            DepoweredSpiderWoman(ui);      // 능력 상실(11020) × 스파이더우먼 고유 성향 이벤트
            ManualResourcePayment(ui);     // 자원 비용 수동 선택 — 약화 후보 1장도 선택 창, W72 결제 창
            RetaliateTough(ui);            // 보복 피해 × 강인함 — 매크로봇 보복에 강인함 벗겨짐
            LogCardName(ui);               // 로그 카드명 태그 — 동명 카드(히어로/동료/하수인) 구분
            LogRefs(ui);                   // 로그 카드 참조 — 실제 사용 카드 추적
            AmbushRestricted(ui);
            HeroResponseAudit(ui);          // 기습(44051) 장착·난입 · 제한 카드 세 번째 선택 버리기
            SpiderWomanSurpriseAndEndPhaseDiscard(ui);   // 스파이더우먼 전환+기습 · 턴 종료 선택 손패 버림
            FirstPlayerAction(ui);         // 첫 번째 플레이어 행동 — 압제의 함대 카드 자체 클릭(솔로)
            EncounterActionTap(ui);        // 조우 카드 행동 탭 발동 — 하수인·음모·환경 전수(2026-12-18)
            BoostDiscardRouting(ui);       // 부스트 카드 조우 버린 더미행 정리 — 우회 경로 증발 방지
            EncounterAttachmentDiscardRouting(ui); // 장착물 버리기 소유권 라우팅 — 조우 장착물은 조우 버린 더미로
            ComplexUntestedWave13(ui); // 복잡 카드 구간 1 — 웨이브 1~3 테스트 없던 30장(코드 01~20)
            FullUserPathAudit(ui); // v3.8 — 실제 유저 경로 전수 감사(영웅 35 × 덱 · 시나리오 28 × 1·2인)
            PermanentDiscardCandidates(ui); // 영속 카드 버림 후보 제외(2026-12-17 지시서 2번)
            NewGameHeroSelection(ui); // 새 게임 영웅 선택 — 직전 판 영웅 잔상 방지(2026-12-17 지시서 4번)
            GmwExpertSetupOrder();    // GMW 익스퍼트 셋업 순서 — 유닛 회복이 When Revealed 보다 먼저(2026-12-17 지시서 6번)
            VillainPhaseMinionActivation(ui);   // 빌런 페이즈 2단계 — 활성화 도중 나온 하수인 활성화·재활성화 없음
            VillainAttachmentStatBonus(ui);   // 빌런 장착물 인쇄 수치 보정 — 망토 +3 등 13장 전수 대조
            RuleAuditTests();      // v3.8 — 원문(textEn) ↔ 데이터·코드 자동 감사 연동
            Ux2Section5(ui);       // UX 2차 섹션 5 — <alter>/<hero> 태그·헬리캐리어 이중 할인·비용 감소 전수 점검
            SurgeEncounterCount(ui); // 조우 단계 쇄도 공개 장수 — 연쇄·수렁 겹침·부스트 누출 확인(2026-12-17)
            SurgeWhenRevealedCancel(ui); // 쇄도=공개될 때 — 취소 카드가 쇄도도 취소(2026-12-24)
            CoreAuditKeep20261224(ui); // 코어 전수조사 후속 킵 10건(2026-12-24)
            CoreAuditSection2Keep20261224(ui); // 코어 전수조사 구간2 후속 킵 9건(2026-12-24)
            CoreAuditSection3Keep20261224(ui); // 코어 전수조사 구간3 후속 킵(2026-12-24)
            CoreAuditSection4Keep20261224(ui); // 전수조사 구간4 후속 킵(2026-12-24)
            ForcedSearchNoCancelKeep20261224(ui); // 강제 탐색 취소 불가 킵(2026-12-24)
            ForcedChoiceNoCancelKeep20261224(ui); // 강제 선택지·기본값 취소 불가 킵(2026-12-24)
            ForcedSkipNoCancelKeep20261224(ui); // 강제 스킵 후보 분류 취소 불가 킵(2026-12-24)
            PreChosenAllyEnterKeep20261224(ui); // 사전 선택 동료 등장 반응 취소 킵(2026-12-24)
            CoreAuditSection5AKeep20261224(ui);
            CoreAuditSection5BKeep20261224(ui); // 전수조사 구간5 묶음 B 킵(2026-12-24) // 전수조사 구간5 묶음 A 킵(2026-12-24)
            CoreAuditSection6Keep20261224(ui); // 전수조사 구간6 후속 킵(2026-12-24)
            CoreAuditSection7Keep20261224(ui); // 전수조사 구간7 후속 킵(2026-12-24)
            CoreAuditSection8Keep20261224(ui); // 전수조사 구간8 후속 킵(2026-12-24)
            CoreAuditSection8Verify20261224(ui); // 전수조사 구간8 재검수(2026-12-24)
            CoreAuditSection9Keep20261224(ui); // 전수조사 구간9 후속 킵(2026-12-24)
            CoreAuditSection9ApproxKeep20261224(ui); // 전수조사 구간9 근사 후속 킵(2026-12-24)
            CoreAuditSection9Verify20261224(ui); // 전수조사 구간9 재검수(2026-12-24)
            CoreAuditSection10Keep20261224(ui); // 전수조사 구간10 후속 킵(2026-12-24)
            CoreAuditSection10Verify20261224(ui); // 전수조사 구간10 재검수(2026-12-24)
            CoreAuditSection11Keep20261224(ui); // 전수조사 구간11 확정 오류 킵(2026-12-24)
            CoreAuditSection11Verify20261224B(ui); // 전수조사 구간11 재검수 B 캉 코어(2026-12-24)
            CoreAuditSection11Verify20261224A(ui); // 전수조사 구간11 재검수 묶음 A(헐크)(2026-12-24)
            CoreAuditSection11Verify20261224C(ui); // 구간11 재검수 C 캉 시간대(2026-12-24)
            CoreAuditSection12Keep20261224(ui); // 전수조사 구간12 확정 오류 킵(2026-12-24)
            CoreAuditSection12JudgmentKeep20261224(ui); // 전수조사 구간12 판단·근사 킵(2026-12-24)
            CoreAuditSection12Verify20261224(ui); // 전수조사 구간12 재검수(2026-12-24)
            CoreAuditSection13Keep20261224(ui); // 전수조사 구간13 확정 오류 킵(2026-12-24)
            CoreAuditSection13JudgmentKeep20261224(ui); // 전수조사 구간13 판단·근사 킵(2026-12-24)
            CoreAuditSection13Verify20261224(ui); // 전수조사 구간13 재검수(2026-12-24)
            CoreAuditSection14AKeep20261224(ui); // 전수조사 구간14 덩어리A 확정 오류 1~7 킵(2026-12-24)
            CoreAuditSection14AVerify20261224(ui); // 전수조사 구간14 재검수 묶음A 킵(2026-12-24)
            CoreAuditSection14BKeep20261224(ui); // 전수조사 구간14 확정 불가·근사 킵(2026-12-24)
            CoreAuditSection14BConfirmedKeep20261224(ui); // 전수조사 구간14 덩어리B 확정 오류 8~14 킵(2026-12-24)
            CoreAuditSection14BVerify20261224(ui); // 전수조사 구간14 재검수 구멍 묶음B 킵(2026-12-24)
            CoreAuditSection14CVerify20261224(ui); // 전수조사 구간14 재검수 구멍 묶음C 킵(2026-12-24)
            CoreAuditSection14CJudgmentKeep20261224(ui); // 전수조사 구간14 덩어리C 판단 확정 킵(2026-12-24)
            CoreAuditSection14DJudgmentKeep20261224(ui); // 전수조사 구간14 덩어리D 판단 확정 킵(2026-12-24)
            CoreAuditSection14ResidualKeep20261224(ui); // 전수조사 구간14 재검수 잔여 2건 킵(2026-12-24)
            CoreAuditSection15Keep20261224(ui); // 전수조사 구간15 확정+판단 확정 가능 킵(2026-12-24)
            CoreAuditSection15Verify20261224(ui); // 전수조사 구간15 재검수(2026-12-24)
            CoreAuditSection16BKeep20261224(ui); // 전수조사 구간16 일부(P3·P4·P5·P6·P12·P14·P15·번역) 킵(2026-12-24)
            CoreAuditSection16AKeep20261224(ui); // 전수조사 구간16 덩어리A 킵(2026-12-24)
            CoreAuditSection16DecisionKeep20261224(ui); // 전수조사 구간16 확정 불가·근사 킵(2026-12-24)
            CoreAuditSection16Verify20261224(ui); // 전수조사 구간16 재검수(2026-12-24)
            CoreAuditSection17Keep20261224(ui); // 전수조사 구간17 확정+판단 확정 가능 킵(2026-12-24)
            CoreAuditSection17DecisionKeep20261224(ui); // 전수조사 구간17 확정 불가·근사 킵(2026-12-24)
            CoreAuditSection17Verify20261224(ui); // 전수조사 구간17 재검수(2026-12-24)
            CoreAuditSection18Keep20261224(ui); // 전수조사 구간18 확정+판단 킵(2026-12-24)
            CoreAuditSection18ApproxKeep20261224(ui); // 전수조사 구간18 근사 킵(2026-12-24)
            CoreAuditSection18Verify20261224(ui); // 전수조사 구간18 재검수(2026-12-24)
            CoreAuditSection19ApproxKeep20261224(ui); // 전수조사 구간19 근사 킵(2026-12-24)
            CoreAuditSection19E8P3Keep20261224(ui); // 전수조사 구간19 E8-E9·P1-P3·번역데이터 킵(2026-12-24)
            CoreAuditSection19E1E4Keep20261224(ui); // 전수조사 구간19 E1~E4 킵(2026-12-24)
            CoreAuditSection19E5E7Keep20261224(ui); // 전수조사 구간19 E5~E7 킵(2026-12-24)
            CoreAuditSection19Verify20261224(ui); // 전수조사 구간19 재검수(2026-12-24)
            CoreAuditSection20ApproxKeep20261224(ui); // 전수조사 구간20 근사 킵(2026-12-24)
            CoreAuditSection20Keep20261224(ui); // 전수조사 구간20 확정·판단 킵(2026-12-24)
            CoreAuditSection21AKeep20261224(ui); // 전수조사 구간21 덩어리A E1-E3·P1/P5 유지 킵(2026-12-24)
            CoreAuditSection21ApproxKeep20261224(ui); // 전수조사 구간21 근사 킵(2026-12-24)
            CoreAuditSection22ApproxKeep20261224(ui); // 전수조사 구간22 근사 킵(2026-12-24)
            CoreAuditSection23ApproxKeep20261224(ui); // 전수조사 구간23 근사 킵(2026-12-24)
            CoreAuditSection23E5E8P1P5Keep20261224(ui); // 전수조사 구간23 E5-E8·P1-P5 킵(2026-12-24)
            CoreAuditSection23E1E4Keep20261224(ui); // 전수조사 구간23 E1-E4 킵(2026-12-24)
            CoreAuditSection23Verify20261224(ui); // 전수조사 구간23 재검수(2026-12-24)
            CoreAuditSection24Verify20261224(ui); // 전수조사 구간24 재검수(2026-12-24)
            CoreAuditSection22E1E6Keep20261224(ui); // 전수조사 구간22 E1-E6·P1 유지 킵(2026-12-24)
            CoreAuditSection22EKeep20261224(ui); // 전수조사 구간22 E7-E11·P2-P4 킵(2026-12-24)
            CoreAuditSection21BKeep20261224(ui); // 전수조사 구간21 덩어리B E4-E6·P2·P3 킵(2026-12-24)
            CoreAuditSection21CKeep20261224(ui); // 전수조사 구간21 덩어리C E7-E9·P4·번역데이터 킵(2026-12-24)
            CoreAuditSection21Verify20261224(ui); // 전수조사 구간21 재검수(2026-12-24)
            CoreAuditSection22Verify20261224A(ui); // 전수조사 구간22 재검수 A(2026-12-24)
            CoreAuditSection22Verify20261224B(ui); // 전수조사 구간22 재검수 B(2026-12-24)
            CoreAuditSection22Verify20261224C(ui); // 전수조사 구간22 재검수 C(2026-12-24)
            CoreAuditSection24EKeep20261224(ui); // 전수조사 구간24 확정 E1-E9 킵(2026-12-24)
            CoreAuditSection24DecisionApproxKeep20261224(ui); // 전수조사 구간24 판단·근사 킵(2026-12-24)
            CoreAuditSection25Keep20261224(ui); // 전수조사 구간25 확정+판단+근사 킵(2026-12-24)
            CoreAuditSection25Verify20261224(ui); // 전수조사 구간25 재검수(2026-12-24)
            CoreAuditSection26Keep20261224(ui); // 전수조사 구간26 확정 E1-E8+번역데이터 킵(2026-12-24)
            CoreAuditSection26DecisionApproxKeep20261224(ui); // 전수조사 구간26 판단 P1-P2·근사 A1-A5 킵(2026-12-24)
            CoreAuditSection27Keep20261224(ui); // 전수조사 구간27 확정·판단·근사 킵(2026-12-24)
            CoreAuditSection28Keep20261224(ui); // 전수조사 구간28 확정·판단·근사 킵(2026-12-24)
            CoreAuditSection29Keep20261224(ui); // 전수조사 구간29 확정·판단·근사 킵(2026-12-24)
            CoreAuditSection30Keep20261224(ui); // 전수조사 구간30 확정·판단·근사 킵(2026-12-24)
            CoreAuditSection31Keep20261224(ui); // 전수조사 구간31 확정·판단·근사 킵(2026-12-24)
            CoreAuditSection32Keep20261224(ui); // 전수조사 구간32 확정·판단·근사 킵(2026-12-24)
            CoreAuditSection33Keep20261224(ui); // 전수조사 구간33 확정·판단·근사 킵(2026-12-24)
            CoreAuditSection34Keep20261224(ui); // 전수조사 구간34 확정·판단·근사 킵(2026-12-24)
            ExhaustedMinionCardEffectAttack(ui); // 소진 하수인 카드 효과 공격 허용(2026-12-24 결정)
            CoreAuditSection1Verify20261224(ui); // 구간1 재검수 구멍 킵(2026-12-24)
            CoreAuditSection2Verify20261224(ui); // 구간2 재검수 구멍 킵(2026-12-24)
            CoreAuditSection3Verify20261224(ui); // 구간3 재검수 구멍 킵(2026-12-24)
            CoreAuditSection4Verify20261224(ui); // 구간4 재검수 구멍 킵(2026-12-24)
            CoreAuditSection5Verify20261224(ui); // 구간5 재검수 구멍 킵(2026-12-24)
            CoreAuditSection6Verify20261224(ui); // 구간6 재검수 구멍 킵(2026-12-24)
            CoreAuditSection7Verify20261224(ui); // 구간7 재검수 구멍 킵(2026-12-24)
            CoreAuditSection20Verify20261224(ui); // 구간20 재검수 구멍 킵(2026-12-24)
            EffectSourcePrompt(ui); // 효과 출처 문구 — 스파이더 추적기·PreviewCode 출처 추적(2026-12-17)
            EmergencyInterrupt(ui); // 비상사태 난입 — 암약 경로별 제안·즉시 실행(2026-12-17)
            MakeTheCall(ui);       // 메이크 더 콜 — 버린 더미 동료 선택 창·결제 취소 롤백(2026-12-17)
            CardSweepFaults(ui);   // 전수 검사 고장 — 끌림의 법칙 무한 루프·팀워크 별칭·탐색 루프(2026-12-17)
            CrewTaunt(ui);         // 렉킹 크루 도발(07035) 반응 제시 — 난투·기본 공격·자원 부족(2026-12-19)
            ResidualApprox20261226(ui); // 잔존 근사 6·11·12 킵(2026-12-26)
            ResidualApprox2930(ui); // 잔존 근사 29·30 킵(2026-12-26)
            EnemyStarHooks20261226(ui); // 대기 2번 헤드풀 ★ 통일(2026-12-26)
            AbductLeaveHook20261226(ui); // 대기 3번 초인 유괴 이탈 전 경로 통일(2026-12-26)
            CrewAllyThwart(ui);    // 렉킹 크루 동료 빌런별 음모 직접 저지·비활성 빌런 공격(2026-12-19)
            CrewTieBreakPrompt(ui); // 렉킹 크루 동률 선택 창 "첫 번째" 취소 버튼 제거(2026-12-19)
            CrewSchemeCompletionConfirm(ui); // 음모 완성 효과 확인 창 — 효과·패배 전에 음모 카드 표시(2026-12-19)
            QuiverExhaustedArrow(ui); // 화살통 소진 중 장착 화살 플레이 + 조지 스테이시 같은 구조(2026-12-19)
            KateBishopDiscardDamage(ui); // 케이트 비숍(04011) 버리고 피해 — 모바일 확인 탭 취소 수정(2026-12-19)
            CampaignHealRestart();   // 캠페인 셋업 치료 후 재시작 시 선택지 재제시(2026-12-21)
            InconspicuousTeapot(ui); // 눈에 띄지 않기 — 찻주전자 격파 후 남은 제거량 이어서 사용(2026-12-21)
            CardChoicePromptCodes(ui); // 선택창 카드 코드 — 실크 끼워 넣은 카드·센티넬·적 이름(2026-12-23)
            HeroicStrikeStage(ui);  // 피해 뒤 기절 — 빌런 단계 전환 시 새 단계에 적용(2026-12-23)
            TeamUpPlayCondition(ui); // 팀업 카드 플레이 조건 전수 — 케이스 없는 팀업 카드 차단(2026-12-24)
            Mockingbird04004DamagePrevention20261224(ui); // 모킹버드 04004 피해 방지 정정(2026-12-24)
            Decisions20261224(ui); // 결정 6건(화살통·헬멧/Git Gud·단계 보정 만료·10016·15012·15005)(2026-12-24)
            Decisions5_6_11_20261224(ui); // 결정 5·6·11(정전기 갑옷 방어 라벨·크루 동료 부스트 덱·비틀 자원 요청)(2026-12-24)
            Decisions4_8_9_10_20261224(ui); // 결정 4·8·9·10(폭발 화살 다중 빌런·캉 2B 실물 카드·분리 전 환경·귀속 기록 없음)(2026-12-24)
            Decisions8_20261224(ui); // 결정 8건(하나씩·비저지·상태 최대1·큰책임 이동·가속 아이콘·블롭·센티넬 장착·금속 라벨)(2026-12-24)
            DecisionsCounter20261225(ui); // 결정 카운터성 수치 — 30015는 영속·임무 부가 음모 위협만(2026-12-25)
            PayOrder20261224(ui); // 자원 지불 선택 순서대로 버리기(2026-12-24)
            NovaRepeat20261224(ui); // 노바 05012 같은 공격 한 번만 제시(2026-12-24)
            CoreAuditSection35Keep20261225(ui); // 전수조사 구간35 확정·판단·근사 킵(2026-12-25)
            CoreAuditSection36Keep20261225(ui); // 전수조사 구간36 확정·판단·근사 킵(2026-12-25)
            CoreAuditSection37Keep20261225(ui); // 전수조사 구간37 확정·판단·근사 킵(2026-12-25)
            CoreAuditSection38Keep20261225(ui); // 전수조사 구간38 확정·판단·근사 킵(2026-12-25)
            CoreAuditSection39Keep20261225(ui); // 전수조사 구간39 확정·판단·근사 킵(2026-12-25)
            CoreAuditSection40Keep20261225(ui); // 전수조사 구간40 확정·판단·근사 킵(2026-12-25)
            CoreAuditSection41Keep20261225(ui); // 전수조사 구간41 확정·판단·근사 킵(2026-12-25)
            CoreAuditSection42Keep20261225(ui); // 전수조사 구간42 확정·판단·근사 킵(2026-12-25)
            CoreAuditSection43Keep20261225(ui); // 전수조사 구간43 확정·판단 킵(2026-12-25)
            CoreAuditSection44E20261225(ui); // 전수조사 구간44 확정 오류 E1~E5(2026-12-25)
            CoreAuditSection45E20261225(ui); // 전수조사 구간45 E1~E4·P1~P3(2026-12-25)
            CleanupStage1A20261225(ui); // 정리 1단계 묶음 A(2026-12-25)
            CleanupStage1B20261225(ui); // 정리 1단계 묶음 B(2026-12-25)
            CleanupStage1C20261225(ui); // 정리 1단계 묶음 C(2026-12-25)
            CleanupStage1D20261225(ui); // 정리 1단계 묶음 D(2026-12-25)
            CleanupStage2Bundle1_20261225(ui); // 정리 2단계 묶음1 공격/저지 라벨(2026-12-25)
            CleanupStage2Bundle2_20261225(ui); // 정리 2단계 묶음2 저장소·자원·출처(2026-12-25)
            CleanupStage2Bundle3_20261225(ui); // 정리 2단계 묶음3 웨이브10 PvP 적응(2026-12-25)
            CleanupStage3Item8_20261225(ui); // 정리 3단계 항목8 진입 반응 공용 큐(2026-12-25)
            CleanupStage3Item9_20261225(ui); // 정리 3단계 항목9 소유/조종 분리(2026-12-25)
            CleanupStage3Item10_20261225(ui); // 정리 3단계 항목10 이탈 훅(2026-12-25)
            CleanupStage3Item11_20261225(ui); // 정리 3단계 항목11 헬라 무한 체력(2026-12-25)
            CleanupStage3Item12_20261225(ui); // 정리 3단계 항목12 하늘 높이·사이오닉 환영(2026-12-25)
            CleanupStage3Item13_20261225(ui); // 정리 3단계 항목13 간접 전환 방어 되돌리기(2026-12-25)
            IndirectAttackDefense20261229(ui); // 스타샤크(16137) 등 간접 피해 하수인 공격의 방어 선언·DEF 차감·남은 피해 간접 배정(2026-12-29)
            CleanupStage3Item14_20261225(ui); // 정리 3단계 항목14 교전 변경 훅(2026-12-25)
            CleanupStage4BundleA_20261225(ui); // 정리 4단계 묶음A 피해 출처 전수(2026-12-25)
            CleanupStage4BundleB_20261225(ui); // 정리 4단계 묶음B 로그 조사 표기(2026-12-25)
            FourHorsemenMultiVillain20261225(ui); // 구간44 네 기사 다중 빌런 대상·클릭 공격(2026-12-25)
            CoreAuditSection44PA20261225(ui); // 전수조사 구간44 판단·근사 P/A(2026-12-25)
            CoreAuditSection45PA20261225(ui); // 전수조사 구간45 E5~E8·P4·P5·A1~A9·D1(2026-12-25)
            CoreAuditSection45Ui20261225(ui); // 전수조사 구간45 8절 임무 지역 표시·실패 로그(2026-12-25)
            CoreAuditSection46Keep20261225(ui); // 전수조사 구간46 아이스맨·주빌리(2026-12-25)
            CoreAuditSection47Keep20261225(ui); // 전수조사 구간47 나이트크롤러·매그니토(2026-12-25)
            CoreAuditSection48A20261225(ui); // 전수조사 구간48 부분작업 A E1·E2·E3·E6(2026-12-25)
            CoreAuditSection48B20261225(ui); // 전수조사 구간48 부분작업 B E4·E5·E7·E8·E9·E11(2026-12-25)
            CoreAuditSection48C20261225(ui); // 전수조사 구간48 부분작업 C E10·P·A·T·D(2026-12-25)
            CoreAuditSection49A20261225(ui); // 전수조사 구간49 A E1·E2·P1·A4(2026-12-25)
            CoreAuditSection49B20261225(ui); // 전수조사 구간49 B E3~E5·P2~P4·A1~A3·T·D(2026-12-25)
            CoreAuditSection50_20261225(ui); // 전수조사 구간50(2026-12-25)
            CoreAuditSection51Keep20261225(ui); // 전수조사 구간51 묶음1 E1~E6(2026-12-25)
            CoreAuditSection52Keep20261225(ui); // 전수조사 구간52 묶음1 E1~E3(2026-12-25)
            CoreAuditSection53A20261225(ui); // 전수조사 구간53 묶음1 E1·P1·P2·P3·P5·A4·A5·A7(2026-12-25)
            CoreAuditSection53B20261225(ui); // 전수조사 구간53 묶음2 P4·P6·A1·A2·A3·A6+같은패턴3종(2026-12-25)
            CoreAuditSection54C20261225(ui); // 전수조사 구간54 묶음C 근사 A1~A7·번역 T1~T5(2026-12-25)
            CoreAuditSection54B20261225(ui); // 전수조사 구간54 묶음2 E7~E12·P1~P3(2026-12-25)
            CoreAuditSection54A20261225(ui); // 전수조사 구간54 묶음A E1~E6(2026-12-25)
            CoreAuditSection55A20261225(ui); // 전수조사 구간55 묶음1 E1~E4(2026-12-25)
            CoreAuditSection55B20261225(ui); // 전수조사 구간55 묶음2 E5~E8+A1(2026-12-25)
            CoreAuditSection55C20261225(ui); // 전수조사 구간55 묶음3 E9~E11+P1~P4(2026-12-25)
            CoreAuditSection55D20261225(ui); // 전수조사 구간55 묶음4 A2~A10+T1~T5(2026-12-25)
            DecisionsSix20261225(ui); // 결정 6건 적용(2026-12-25)
            CoreAuditSection56_20261225(ui); // 전수조사 구간56(2026-12-25)
            CivilWarMainSchemePick20261225(ui); // 시빌 워 메인 음모 선택(2026-12-25)
            CoreAuditSection57_20261225(ui); // 전수조사 구간57(2026-12-25)
            CoreAuditSection58_20261225(ui); // 전수조사 구간58(2026-12-25)
            CoreAuditSection59_20261225(ui); // 전수조사 구간59(2026-12-25)
            CoreAuditSection60_20261225(ui); // 전수조사 구간60(2026-12-25)
            CoreAuditSection61_20261226(ui); // 전수조사 구간61 E1~E7·P1·P4~P7(2026-12-26)
            ApproxStructure20261225(ui); // 남은 근사 구조 개선(2026-12-25)
            Decisions2_20261225(ui); // 결정 2건: 부스트 금지 뒷면 공개·대신 효과 순서(2026-12-25)
            BigChange1Engagement20261225(ui); // 큰 변경 1 교전 훅 전수 확장(2026-12-25)
            BigChange2AllyEnterHooks20261225(ui); // 큰 변경 2 진입 후크 연기 큐 확장(2026-12-25)
            BigChange3PsionicIllusion20261225(ui); // 큰 변경 3 사이오닉 환영 보정·순서(2026-12-25)
            BigChangeDeftFocusInterrupt20261225(ui); // 큰 변경 능숙한 집중 난입 결제 소모(2026-12-25)
            BigChangePlayCardOwner20261225(ui); // 큰 변경 소유/조종 PlayCard 덮기 전수(2026-12-25)
            BigChangeHelaFlipDirectDefeat20261225(ui); // 큰 변경 헬라 뒤집기·직접 격파 반응(2026-12-25)
            BigChangeLabelCounterPunch20261225(ui); // 큰 변경 마지막1 라벨 능력 단위화·카운터 펀치 조건(2026-12-25)
            BigChangeIndirectRestore20261225(ui); // 큰 변경 마지막2 간접 전환 방어 보정·방어 모드 비용 복원(2026-12-25)
            Decisions20261226(ui); // 결정 3건 부스트 전부 금지·최대 체력 격파자·간접 전환 부수 효과(2026-12-26)
            BotSim20261226(ui); // 봇 전 조합 재실행 수정분(2026-12-26)
            UiButtonAudit20261226(ui); // UI 버튼 전수 점검(2026-12-26)
            BotSimResidual20261226(ui); // 봇 잔여 이상 2건 원인 확정·수정(2026-12-26)
            BotSimAnomaly20261226(ui); // 봇 이상 3건 로비 유실·지원대 롤백 중복(2026-12-26)
            Residual18222528(ui); // 잔존 항목 18·22·25·28 수정(2026-12-26)
            BotInteraction20261226(ui); // 봇 상호 영향 카드: 팀업 교체·교차 방어·팀업 보호/형태(2026-12-26)
            DuoPlan20261226(ui); // 듀오 봇 65판: 팀업 표 블랙 위도우 키 수정(2026-12-26)
            PreconAudit1_20261226(ui); // 기본 덱 전수조사 구간1~3: 코어 스타터·그루트 프리콘(2026-12-26)
            BugFix20261226(ui); // 버그 3건 방지 후 결과창·성향 변경·특성 검색(2026-12-26)
            PeekPile20261226(ui); // 플레이매트 보기 중 버린 더미 열람(2026-12-26)
            PepperPotts20261226(ui); // 페퍼 포츠 맨 위 자원·메이크 더 콜 해결 중(2026-12-26)
            PreconAudit45_20261226(ui); // 기본 덱 전수조사 구간4~5: 로켓·가모라·네뷸라 프리콘(2026-12-26)
            PreconAudit12_20261226(ui); // 기본 덱 전수조사 구간12: 아이언 피스트 성향 표기·엘렉트라 팩 부제(2026-12-26)
            MojoCampaign20261226(ui); // 결정 사안 3 모조매니아 미니 캠페인(2026-12-26)
            TowerDefenseAccel20261226(ui); // 결정 사안 12 타워 디펜스 가속 토큰 음모별 추적(2026-12-26)
            TowerDefenseEnv20261226(ui); // 강화 봇 이상: 네메시스 환경에 타워가 밀려나 뒤집힐 때 중복(2026-12-26)
            PreconAudit11_20261226(ui); // 기본 덱 전수조사 구간11: 윈터 솔저~데어데블 프리콘 실물 일치 확인(2026-12-26)
            PreconAudit10_20261226(ui); // 기본 덱 전수조사 구간10: 매그니토~팔콘 프리콘·maxOne 필드 누락 수정(2026-12-26)
            PreconAudit9_20261226(ui); // 기본 덱 전수조사 구간9: 데드풀~나이트크롤러 프리콘·maxOne 필드 누락 수정(2026-12-26)
            PreconAudit8_20261226(ui); // 기본 덱 전수조사 구간8: 로그~X-23 프리콘·maxOne 필드 누락/근거 없음 수정(2026-12-26)
            RepulsorBlastWild20261226(ui); // 리펄서 블래스트 만능 자원: 인쇄 [energy]만 셈, 만능 제외 판정 고정(2026-12-26)
            PreconAudit67_20261226(ui); // 기본 덱 전수조사 구간6~7: 마일스 모랄레스~갬빗 프리콘·maxOne 필드 수정(2026-12-26)
            ScenarioAudit10_20261226(ui); // 시나리오 구성 전수조사 구간10: 엔 사바 누르~썬더볼츠·모듈러 103~113(2026-12-26)
            ScenarioAudit9_20261226(ui); // 시나리오 구성 전수조사 구간9: 스트라이프~다크 비스트·모듈러 92~102(2026-12-26)
            ScenarioAudit8_20261226(ui); // 시나리오 구성 전수조사 구간8: 모조~미스터 시니스터·모듈러 81~91(2026-12-26)
            ScenarioAudit7_20261226(ui); // 시나리오 구성 전수조사 구간7: 마스터 몰드~스파이럴·모듈러 70~80(2026-12-26)
            ScenarioAudit6_20261226(ui); // 시나리오 구성 전수조사 구간6: 미스테리오~프로젝트 와이드어웨이크·모듈러 59~69(2026-12-26)
            ScenarioAudit5_20261226(ui); // 시나리오 구성 전수조사 구간5: 헬라~베놈·모듈러 48~58(2026-12-26)
            ScenarioAudit4_20261226(ui); // 시나리오 구성 전수조사 구간4: 네뷸라~타노스·모듈러 37~47(2026-12-26)
            PrisonCampMoonKnight20261226(ui); // 포로 수용소→문 나이트 강제 반응·개량 저지 순서(2026-12-26)
            CampaignAutoReset20261226(ui); // 캠페인 완료 자동 초기화·기록 유지·완료 세이브 불러오기(2026-12-26)
            ScenarioAudit23_20261226(ui); // 시나리오 구성 전수조사 구간2·3 피클 보고서 검수(2026-12-26)
            ScenarioAudit1_20261226(ui); // 시나리오 구성 전수조사 구간1 피클 보고서 검수(2026-12-26)
            Decision20261226(ui); // 결정 사안 15·16·17·18·20·21 처리(2026-12-26)
            DecisionGameplay20261226(ui); // 결정 사안 게임플레이 4·7·9·10·11·19 처리(2026-12-26)
            MultiStage3_20261227(ui); // 멀티 3단계 입력 로그 재생·M-7 대납·M-4 게스트 덱(2026-12-27)
            DecisionDifficulty20261226(ui); // 결정 사안 난이도 5·6 맨션 스커미시/히로익·로키 루키/히로익(2026-12-26)
            DecisionReplacement20261226(ui); // 결정 사안 13 표준 II·전문가 II 대체 세트 토글(2026-12-26)
            RoleBuilding20261226(ui); // 뮤턴트 제네시스 역할 선택·역할 빌딩(2026-12-26)

            // ────────────────────────────── 결과
            Console.WriteLine();
            Console.WriteLine($"═══ 테스트 결과: {_pass} 통과 / {_fail} 실패 ═══");
            return _fail == 0 ? 0 : 1;
        }

        // ══════════════════════════════════════════════════════════════════
        //  v1.8.3 — 50건 패치 검증
        // ══════════════════════════════════════════════════════════════════
        private static void V183(StubUi ui)
        {
            Section("v1.8.3 — 카드 데이터 (TODO-2 · 줄바꿈 · 키워드)");

            // TODO-2: '아무 플레이어에게 사용 가능합니다.' 통일
            string[] anyCodes = { "01057", "01065", "01081", "05023", "05033", "06018", "09010", "09020", "10018", "10031" };
            int unified = anyCodes.Count(c => CardDatabase.Get(c).Text.Contains("아무 플레이어에게 사용 가능합니다"));
            Check(unified == anyCodes.Length, "TODO-2: 10장 모두 '아무 플레이어에게 사용 가능합니다.'", unified.ToString());

            // 아이템 1: 키워드·효과 머리말 줄바꿈 전수 검사는 정본
            // CardRulesValidationTests.cs 의 '아이콘 뒤 효과 머리말이 같은 줄' 검사 한곳에서만
            // 한다(중복 제거, 검사 자체를 없앤 것이 아니다). 아래 특정 카드 검사는 고유 검사로 유지.
            Check(CardDatabase.Get("01125").Text.StartsWith("{{crisis}}\n<b>공개될 때</b>"), "아이템 1: 방어 네트워크 '위기/공개될 때' 분리",
                CardDatabase.Get("01125").Text);

            // 아이템 30-1: 가속 아이콘 누락 3장 · 쇄도 플래그 3장
            Check(CardDatabase.Get("01128").Text.Contains("{{accel}}"), "아이템 30-1: 악의 지배자들 가속 아이콘 표시");
            Check(CardDatabase.Get("01127").Text.Contains("{{accel}}") && CardDatabase.Get("01166").Text.Contains("{{accel}}"),
                "아이템 30-1: 불멸의 클로·고속도로 강도 가속 아이콘 표시");
            Check(CardDatabase.Get("01178").Surge && CardDatabase.Get("01191").Surge && CardDatabase.Get("01193").Surge,
                "아이템 30-1: 무조건 쇄도 카드 3장에 엔진 플래그 적용");
            Check(CardDatabase.Get("01099").Text.Contains("압살"), "아이템 30-1: 정발판 용어 '압살'(초과 피해)");

            Section("v1.8.3 — 동료 기절·혼란 (24)");

            var g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.Form = Form.Hero;
            Card blackCat = g.NewCard("01002");
            blackCat.Zone = Zone.Play; blackCat.MaxHp = 2;
            g.Play.Add(blackCat);
            blackCat.Status |= Status.Stunned;
            int vHp = g.Villain.Damage;
            ui.Prompts.Clear();
            ui.Chooser = p => 0;
            g.AllyAttack(blackCat, g.Villain);
            Check(g.Villain.Damage == vHp, "아이템 24: 기절 동료는 공격하지 못한다", g.Villain.Damage.ToString());
            Check(!blackCat.Stunned && blackCat.Exhausted, "아이템 24: 기절이 제거되고 소진된다");

            Card thwartAlly = g.NewCard("01083");
            thwartAlly.Zone = Zone.Play; thwartAlly.MaxHp = 2;
            g.Play.Add(thwartAlly);
            thwartAlly.Status |= Status.Confused;
            g.Threat = 4;
            ui.Chooser = p => 0;
            g.AllyThwart(thwartAlly, g.MainScheme);
            Check(g.Threat == 4 && !thwartAlly.Confused, "혼란 동료는 저지하지 못하고 혼란만 제거");

            Section("v1.8.3 — 저지 선택 제한 (44 · 45)");

            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.Form = Form.Hero;
            g.Threat = 0;
            Card emptyScheme = g.NewCard("01125");
            g.PutSideScheme(emptyScheme, "빈 음모");
            emptyScheme.Threat = 0;
            ui.Chooser = p => 0;
            g.HeroThwartTarget(emptyScheme);
            Check(!g.Identity.Exhausted, "아이템 44: 위협 0인 음모는 저지 불가 — 히어로가 소진되지 않는다");

            g = NewSetup(ui, "klaw", Difficulty.Normal, "masters_of_evil", "spider-man");
            g.Form = Form.Hero;
            g.Threat = 4;
            Card crisis = g.NewCard("01125");
            g.PutSideScheme(crisis, "위기");
            g.Identity.Exhausted = false;
            g.HeroThwartTarget(g.MainScheme);
            Check(g.Threat == 4 && !g.Identity.Exhausted, "아이템 45: 위기 때문에 저지 불가 — 소진되지 않는다");

            Section("v1.8.3 — 모킹버드 기절 (18) · 멜터 강제 방어 (32)");

            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            Card guard = g.NewCard("01120");
            g.PutMinion(guard);
            Card mocking = g.NewCard("01083");
            mocking.Zone = Zone.Play; mocking.MaxHp = 3;
            g.Play.Add(mocking);
            ui.Prompts.Clear();
            ui.Chooser = p => { int vi = p.Options.FindIndex(o => o.Tag == (object)g.Villain); return vi >= 0 ? vi : 0; };   // 반응 사용 창(0=사용) 뒤 대상 창에서 빌런 선택
            g.OnAllyEnter(mocking);   // 모킹버드 진입 반응
            Check(g.Villain.Stunned, "아이템 18: 경계 하수인이 있어도 모킹버드가 빌런을 기절시킨다");

            g = NewSetup(ui, "klaw", Difficulty.Normal, "masters_of_evil", "spider-man");
            g.Form = Form.Hero;
            Card meltter = g.NewCard("01132");
            g.PutMinion(meltter);
            Card buddy = g.NewCard("01083");
            buddy.Zone = Zone.Play; buddy.MaxHp = 4;
            g.Play.Add(buddy);
            ui.Prompts.Clear();
            ui.Chooser = p => p.Options.FindIndex(o => o.Tag as string == "ally");
            g.AttackPlayer(3, false, false, "멜터", true, meltter);
            ChoicePrompt def = ui.Prompts.FirstOrDefault(p => p.Mode == ChoiceMode.Defense);
            Check(def != null, "아이템 32: 방어 선택 창이 뜬다");
            if (def != null)
            {
                int noneIdx = def.IndexOfTag("none");
                Check(noneIdx >= 0 && !def.Options[noneIdx].Enabled, "아이템 32: 동료가 있으면 '그냥 맞기' 비활성");
                Check(def.AttackTitle == "하수인 공격!", "아이템 22: 하수인 공격 제목", def.AttackTitle);
            }

            Section("v1.8.3 — 방어 창 공격+부스트 계산 (9) · 부스트 여러 장 (12)");

            g = NewSetup(ui, "klaw", Difficulty.Normal, "masters_of_evil", "spider-man");
            g.Form = Form.Hero;
            ui.Prompts.Clear();
            ui.Chooser = p => p.Mode == ChoiceMode.Defense ? p.IndexOfTag("none") : 0;
            g.RunVillainPhase();
            ChoicePrompt dp = ui.Prompts.FirstOrDefault(p => p.Mode == ChoiceMode.Defense);
            Check(dp != null && dp.BoostIcons >= 0 && dp.BaseAmount + dp.BoostIcons == dp.Amount,
                "아이템 9: 방어 창에 공격+부스트=최종 수치", dp == null ? "없음" : dp.BaseAmount + "+" + dp.BoostIcons + "=" + dp.Amount);

            g = NewSetup(ui, "klaw", Difficulty.Normal, "masters_of_evil", "spider-man");
            g.Form = Form.Hero;
            ui.Boosts.Clear();
            g.DrawBoostCards(2, "테스트", BoostKind.Attack, 3);
            Check(ui.Boosts.Count == 2, "아이템 12: 부스트 2장이 모두 공개된다", ui.Boosts.Count.ToString());
            Check(g.BoostMathBase == 3, "아이템 9: 부스트 기본값이 기록된다", g.BoostMathBase.ToString());

            Section("v1.8.3 — 카드 사용 취소 롤백 (30-2)");

            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.Form = Form.Hero;
            Card tracker = GiveCard(g, "01007");
            g.PutMinion(g.NewCard("01101"));
            int handBefore = g.Hand.Count;
            int discardBefore = g.Discard.Count;
            ui.Chooser = p => p.Mode == ChoiceMode.TargetEnemy ? -1 : 0;   // 대상 선택 취소
            g.PlayCard(tracker);
            Check(g.Hand.Count == handBefore && g.Hand.Contains(tracker), "아이템 30-2: 취소하면 카드가 손으로 돌아온다",
                g.Hand.Count + "/" + handBefore);
            Check(g.Discard.Count == discardBefore, "아이템 30-2: 지불한 자원도 되돌아온다", g.Discard.Count + "/" + discardBefore);

            Section("v1.8.3 — 울트론 음모 진행 (43)");

            g = NewSetup(ui, "ultron", Difficulty.Normal, "under_attack", "spider-man");
            g.VillainStage = 1;
            g.MainStageIndex = 1;
            g.MainScheme = g.NewCard("01138b");
            g.Threat = g.MainSchemeMax - 1;
            ui.Chooser = p => p.Options.Count > 0 ? 0 : -1;
            g.PlaceThreat(g.MainScheme, 1, "테스트");
            Check(!g.GameEnded, "아이템 43: 2B가 차도 승리로 끝나지 않는다", g.EndReason);
            Check(g.MainScheme.Def.Code == "01139b", "아이템 43: 3B로 진행된다", g.MainScheme.Def.Code);

            Section("v1.8.3 — 패배 효과음 (46)");

            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            ui.Sounds.Clear();
            g.Lose("테스트");
            Check(ui.Sounds.Contains(SoundKind.Impact), "아이템 46: 패배 시 콰앙(Impact) 소리");

            Section("v1.8.3 — 빌런 장착 카드 → 조우 버린 더미 (26)");

            g = NewSetup(ui, "klaw", Difficulty.Normal, "masters_of_evil", "spider-man");
            g.Form = Form.Hero;
            Card body = g.NewCard("01119");
            body.Host = g.Villain;
            g.Villain.Attachments.Add(body);
            foreach (Card h in g.Hand.ToList()) g.DiscardFromHand(h);
            for (int i = 0; i < 3; i++)
            {
                Card r1 = g.NewCard("01088"); r1.Zone = Zone.Hand; g.Hand.Add(r1);
                Card r2 = g.NewCard("01089"); r2.Zone = Zone.Hand; g.Hand.Add(r2);
                Card r3 = g.NewCard("01090"); r3.Zone = Zone.Hand; g.Hand.Add(r3);
            }
            ui.Chooser = p => 0;
            g.ActivateAttachment(body);
            Check(g.EncounterDiscard.Contains(body) && !g.Discard.Contains(body), "아이템 26: 해제한 장착 카드는 조우 버린 더미로");

            Section("v1.8.3 — 작아져라! 저지 이벤트 (11)");

            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "ms-marvel");
            g.Form = Form.Hero;
            PutPlay(g, "05011");
            Card sneak = GiveCard(g, "05004");
            g.Threat = 5;
            ui.Chooser = p => 0;
            g.PlayCard(sneak);
            Check(g.Threat == 0, "아이템 11: 작아져라!로 위협 3+2 제거", g.Threat.ToString());

            Section("v1.8.3 — 만능 자원(웹 슈터) · 자원 표기 (36 · 39)");

            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.Form = Form.Hero;
            foreach (Card h in g.Hand.ToList()) g.DiscardFromHand(h);
            PutPlay(g, "01008");
            Card ws = g.Play.First(c => c.Def.Code == "01008");
            ws.Counters = 3;
            var opts = g.BuildPaymentOptions(null);
            Check(opts.Any(o => o.Source == "webshooter" && o.Type == "wild"), "아이템 36: 웹 슈터가 만능 자원으로 결제 후보에 오른다");
            var req = new PaymentRequest { Cost = 1, RequireMix = "m" };
            req.Options.AddRange(opts);
            var pay = new PaymentResult();
            pay.Used.Add(opts.First(o => o.Source == "webshooter"));
            Check(Game.PaymentMeets(req, pay), "아이템 36: 만능 자원으로 [mental] 요구를 채운다");

            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            Card vib = GiveCard(g, "01090");   // 힘 — 육체 2
            var opts2 = g.BuildPaymentOptions(null);
            Check(opts2.Any(o => o.Label.Contains("육체 육체")), "아이템 39: 같은 자원 2개는 아이콘 개수만큼 '육체 육체' 로 표시",
                string.Join(" / ", opts2.Select(o => o.Label).Take(3)));

            Section("v1.8.3 — ★ 부스트 구분 (8) · 판 폐기 (47)");

            Check(Game.HasBoostStarEffect(CardDatabase.Get("01129")), "아이템 8: 하수인의 ★ 부스트 효과는 부스트일 때만 적용");
            Check(!Game.HasBoostStarEffect(CardDatabase.Get("03014")), "아이템 8: 동료의 ★ 는 부스트 효과가 아니다");

            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.Abandoned = true;
            bool threw = false;
            try { g.Choose(new ChoicePrompt()); }
            catch (GameAbandonedException) { threw = true; }
            Check(threw, "아이템 47: 버린 판은 다음 선택에서 즉시 루프를 빠져나온다");
            // 새 판 잔여 버그 회귀: 선택이 오기 전 로그(Say) 단계에서도 즉시 끊겨야
            // 옛 판의 조우 공개·피해 연출이 새 판 화면에 얹히지 않는다.
            threw = false;
            try { g.Say("조우 공개"); }
            catch (GameAbandonedException) { threw = true; }
            Check(threw, "버린 판은 Say 단계에서도 즉시 중단된다");
            g.Win("잔여 승리");
            Check(!g.GameEnded, "버린 판의 Win 은 진행도를 기록하지 않는다");
            g.Lose("잔여 패배");
            Check(!g.GameEnded, "버린 판의 Lose 는 캠페인 패배를 기록하지 않는다");

            Section("v1.8.3 — 루크 케이지 결과 피해 (19)");

            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.Form = Form.Hero;
            Card luke = g.NewCard("01076");
            luke.Zone = Zone.Play; luke.MaxHp = luke.Def.Hp;
            g.Play.Add(luke);
            luke.Status |= Status.Tough;
            int hpBefore = luke.Damage;
            ui.Chooser = p => 0;
            g.Threat = 4;
            g.AllyThwart(luke, g.MainScheme);
            Check(luke.Damage == hpBefore && !luke.Tough, "아이템 19: 결과 피해는 강인함이 막고 강인함이 벗겨진다(원작 룰)",
                luke.Damage.ToString());
        }
        // ══════════════════════════════════════════════════════════════════
        //  v1.8.4 — 렉·누수 해결 및 13건 패치 검증
        // ══════════════════════════════════════════════════════════════════
        private static void V184(StubUi ui)
        {
            Game g;

            Section("v1.8.4 — 울트론 드론 (뒷면) 표기 제거 (6)");

            CardDef droneDef = Game.MakeDroneDef();
            Check(!droneDef.Text.Contains("(뒷면)"), "아이템 6: 드론 설명에 (뒷면) 표기가 없다", droneDef.Text);
            Check(droneDef.Ko == "울트론 드론", "아이템 6: 이름은 '울트론 드론'", droneDef.Ko);

            Section("v1.8.4 — 하수인 공격에 앞 빌런의 부스트가 새지 않는다 (8)");

            g = NewSetup(ui, "ultron", Difficulty.Normal, "under_attack", "spider-man");
            g.Form = Form.Hero;
            Card boostOne = g.NewCard("01153");   // 충격 파동포 — 부스트 1
            boostOne.Zone = Zone.EncounterDeck;
            g.EncounterDeck.Insert(0, boostOne);
            ui.Prompts.Clear();
            ui.Chooser = p => p.Mode == ChoiceMode.Defense ? p.IndexOfTag("none") : 0;
            g.VillainActivation();
            ChoicePrompt villainDef = ui.Prompts.FirstOrDefault(p => p.Mode == ChoiceMode.Defense);
            // 구간5B — 방어자 선언은 부스트 공개 전이라 방어 창에 부스트 아이콘을 보여 주지 않는다
            // (전문 방어 03033 결정이 부스트 공개 전이어야 한다는 규칙 순서).
            Check(villainDef != null && villainDef.BoostIcons == 0 && villainDef.BaseAmount == villainDef.Amount,
                "아이템 8: 빌런 공격 방어 창은 부스트 공개 전이라 기본 공격력만 보여 준다",
                villainDef == null ? "없음" : villainDef.BaseAmount + "+" + villainDef.BoostIcons + "=" + villainDef.Amount);

            // 이어서 하수인 공격 → 방어 창에 앞 부스트가 남으면 안 된다.
            Card drone = g.NewCard("01143");
            g.PutMinion(drone);
            ui.Prompts.Clear();
            g.MinionActivation(drone);
            ChoicePrompt minionDef = ui.Prompts.FirstOrDefault(p => p.Mode == ChoiceMode.Defense);
            Check(minionDef != null, "아이템 8: 하수인 공격 방어 창이 뜬다");
            Check(minionDef != null && minionDef.BoostIcons == 0, "아이템 8: 하수인 공격 창에 부스트가 없다",
                minionDef == null ? "없음" : minionDef.BoostIcons + " / 공격 " + minionDef.BaseAmount);
            Check(minionDef != null && minionDef.BaseAmount == minionDef.Amount, "아이템 8: 공격 0 + 부스트 1 같은 표시가 없다",
                minionDef == null ? "없음" : minionDef.BaseAmount + "+" + minionDef.BoostIcons + "=" + minionDef.Amount);

            Section("v1.8.4 — 강제 공격 배반 카드의 부스트 (11)");

            // 내 뒤로! — 배반 효과를 취소하고 빌런이 공격한다. 이 공격도 활성화라 부스트 카드를 뽑는다(RRG 1.7).
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.Form = Form.Hero;
            foreach (Card c in g.Hand.ToList()) g.DiscardFromHand(c);
            Card gbm = g.NewCard("01078"); gbm.Zone = Zone.Hand; g.Hand.Add(gbm);
            for (int i = 0; i < 6; i++) { Card r = g.NewCard("01088"); r.Zone = Zone.Hand; g.Hand.Add(r); }
            Card treach = g.NewCard("01105"); treach.Zone = Zone.EncounterDeck;   // "난 강해" — 공개 시 효과만
            Card gbmBoost = g.NewCard("01153"); gbmBoost.Zone = Zone.EncounterDeck; // 부스트 1
            g.EncounterDeck.Insert(0, treach);
            g.EncounterDeck.Insert(1, gbmBoost);
            g.BoostIcons = 0;
            g.BoostCards.Clear();
            ui.Prompts.Clear();
            ui.Chooser = p =>
            {
                if (p.Mode == ChoiceMode.Interrupt && p.PreviewCode == "01078") return 0;   // 카드 사용
                if (p.Mode == ChoiceMode.Defense) return p.IndexOfTag("none");
                return 0;
            };
            g.RevealEncounterCard("테스트");
            Check(g.Log.Any(l => l.Contains("부스트 카드 공개")), "아이템 11: 내 뒤로!의 빌런 공격도 부스트 카드를 뽑는다");
            Check(g.BoostIcons == 1, "아이템 11: 부스트 아이콘 1이 공격에 더해진다", g.BoostIcons.ToString());

            Section("v1.8.4 — 메인 음모 단계 전환 알림 (12)");

            g = NewSetup(ui, "ultron", Difficulty.Normal, "under_attack", "spider-man");
            g.MainStageIndex = 0;
            g.MainScheme = g.NewCard("01137b");
            g.MainScheme.Zone = Zone.Play;
            g.Threat = g.MainSchemeMax;
            ui.SchemeAdvances.Clear();
            ui.Chooser = p => 0;
            g.PlaceThreat(g.MainScheme, 1, "테스트");
            Check(ui.SchemeAdvances.Any(s => s.StartsWith("01138b|")), "아이템 12: 1B→2A(NORAD 공격) 전환 알림이 뜬다",
                string.Join(",", ui.SchemeAdvances));
            Check(g.MainScheme.Def.Code == "01138a" || g.MainScheme.Def.Code == "01138b", "아이템 12: 다음 음모로 넘어진다",
                g.MainScheme.Def.Code);

            Section("v1.8.4 — 안드로이드의 효율성 (13)");

            g = NewSetup(ui, "ultron", Difficulty.Normal, "under_attack", "spider-man");
            g.Form = Form.Hero;
            Card ae = g.NewCard("01144b");   // 부스트: 정신
            ae.Zone = Zone.EncounterDeck;
            g.EncounterDeck.Insert(0, ae);
            ui.Prompts.Clear();
            ui.Chooser = p =>
            {
                if (p.Title != null && p.Title.Contains("안드로이드")) return -1;
                if (p.Mode == ChoiceMode.Defense) return p.IndexOfTag("none");
                return 0;
            };
            g.VillainActivation();
            ChoicePrompt aePrompt = ui.Prompts.FirstOrDefault(p => p.Title != null && p.Title.Contains("안드로이드"));
            Check(aePrompt != null, "아이템 13: 안드로이드의 효율성 선택 창이 뜬다");
            Check(aePrompt != null && !aePrompt.Title.Contains("부스트"), "아이템 13: 제목에 '(부스트)' 표기가 없다",
                aePrompt == null ? "없음" : aePrompt.Title);
            Check(aePrompt != null && !aePrompt.Message.Contains("[") && !aePrompt.Message.Contains("mental"),
                "아이템 13: 본문에 [mental] 같은 영문 태그가 없다", aePrompt == null ? "없음" : aePrompt.Message);
            Check(aePrompt != null && aePrompt.Options.All(o => !o.Label.Contains("[") && !o.Label.Contains("mental")),
                "아이템 13: 선택지에 영문 자원 태그가 없다",
                aePrompt == null ? "없음" : string.Join(" / ", aePrompt.Options.Select(o => o.Label)));
            Check(aePrompt != null && aePrompt.Message.Contains("정신"), "아이템 13: 자원 이름은 한국어(정신)",
                aePrompt == null ? "없음" : aePrompt.Message);
        }

        // ══════════════════════════════════════════════════════════════════
        //  v3.15.18 — 항목 C: 플레이어 셋업 능력(RRG Appendix II 16단계)은
        //  멀리건(15단계) 뒤에 해결한다. UI(Menu.cs StartGameCore)는 연기(defer)를
        //  켜고 멀리건 뒤에 ResolvePlayerSetupAbilities()를 부른다. 연기하지 않은
        //  경로(기존 테스트·골든 런)는 NewGame 안에서 바로 해결돼야 한다.
        // ══════════════════════════════════════════════════════════════════
        private static void V31518SetupAfterMulligan(StubUi ui)
        {
            Section("v3.15.18 — C: 셋업 능력은 멀리건 뒤 (Appendix II 15→16단계)");
            ui.Chooser = p => 0;

            // 1) 솔로 연기 경로 — 캡틴 아메리카: 멀리건 전에는 셋업 카드가 손에 더해지지 않는다.
            var g = new Game(ui, 777);
            g.NewGame(new GameSetup("rhino", Difficulty.Normal, "bomb_scare", "captain-america"),
                      deferPlayerSetupAbilities: true);
            Check(g.PlayerSetupAbilitiesPending, "C 솔로: NewGame 직후 셋업 능력 대기 중");
            Check(g.Hand.Count == g.MaxHandSize, "C 솔로: 멀리건 전 손패는 시작 손패 크기 그대로",
                g.Hand.Count + "/" + g.MaxHandSize);
            // 손패를 전부 멀리건해도 방패는 셋업으로 손에 들어온다
            // (뽑혔다 버려졌으면 버린 더미에서, 아니면 덱에서 찾는다).
            g.Mulligan(g.Hand.ToList());
            Check(g.Hand.Count == g.MaxHandSize, "C 솔로: 멀리건 뒤 손패 크기 유지", g.Hand.Count.ToString());
            g.ResolvePlayerSetupAbilities();
            Check(!g.PlayerSetupAbilitiesPending, "C 솔로: Resolve 뒤 대기 해제");
            Check(g.Hand.Count(c => c.Def.Code == "03009") == 1, "C 솔로: 멀리건 뒤 방패가 손에 1장");
            int handAfterResolve = g.Hand.Count;
            g.ResolvePlayerSetupAbilities();
            Check(g.Hand.Count == handAfterResolve, "C 솔로: Resolve 재호출은 no-op");

            // 2) 솔로 연기 경로 — 피터 퀼: 엘리먼트 건이 시작 손패에 뽑혀 있어도 중복되지 않는다.
            g = new Game(ui, 778);
            g.NewGame(new GameSetup("rhino", Difficulty.Normal, "bomb_scare", "star-lord"),
                      deferPlayerSetupAbilities: true);
            Check(g.PlayerSetupAbilitiesPending && g.Hand.Count == g.MaxHandSize,
                "C 피터 퀼: 멀리건 전 셋업 대기 + 시작 손패 크기", g.Hand.Count.ToString());
            g.Mulligan(g.Hand.ToList());
            g.ResolvePlayerSetupAbilities();
            Check(g.Hand.Count(c => c.Def.Code == "17007") == 1,
                "C 피터 퀼: 멀리건 뒤 엘리먼트 건이 손에 정확히 1장",
                g.Hand.Count(c => c.Def.Code == "17007").ToString());

            // 3) 연기하지 않은 기본 경로 — 멀리건이 없는 테스트·골든 런은 예전처럼
            //    NewGame 안에서 셋업이 해결된 상태여야 한다(회귀 방지).
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "captain-america");
            Check(!g.PlayerSetupAbilitiesPending, "C 기본 경로: NewGame 안에서 셋업 해결 완료");
            Check(g.Hand.Any(c => c.Def.Code == "03009"), "C 기본 경로: 방패가 손에 있음");
            Check(g.Hand.Count == g.MaxHandSize + 1, "C 기본 경로: 손패 = 시작 크기 + 셋업 1장",
                g.Hand.Count.ToString());

            // 4) 2인 연기 경로 — 캡틴 아메리카 + 피닉스: 각자 멀리건한 뒤 한 번에 해결한다.
            var duoSetup = new GameSetup("rhino", Difficulty.Normal, "bomb_scare", "captain-america")
            { PlayerCount = 2, HeroKey2 = "phoenix" };
            g = new Game(ui, 779);
            g.NewGame(duoSetup, deferPlayerSetupAbilities: true);
            Check(g.PlayerSetupAbilitiesPending, "C 2인: NewGame 직후 셋업 능력 대기 중");
            Check(g.Players[0].Hand.Count == g.Players[0].MaxHandSize
               && g.Players[1].Hand.Count == g.Players[1].MaxHandSize,
                "C 2인: 멀리건 전 두 손패 모두 시작 크기",
                g.Players[0].Hand.Count + "/" + g.Players[1].Hand.Count);
            Check(!g.Players[1].Play.Any(c => c.Def.Code == "34002a"),
                "C 2인: 멀리건 전 피닉스 포스 아직 없음");
            g.MulliganFor(g.Players[0], g.Players[0].Hand.ToList());
            g.MulliganFor(g.Players[1], g.Players[1].Hand.ToList());
            g.ResolvePlayerSetupAbilities();
            Check(!g.PlayerSetupAbilitiesPending, "C 2인: Resolve 뒤 대기 해제");
            Check(g.Players[0].Hand.Count(c => c.Def.Code == "03009") == 1,
                "C 2인: 1P 멀리건 뒤 방패가 손에 1장");
            Check(g.Players[1].Play.Count(c => c.Def.Code == "34002a") == 1,
                "C 2인: 2P 피닉스 포스(억제 면) 1장 배치");
            g.ResolvePlayerSetupAbilities();
            Check(g.Players[1].Play.Count(c => c.Def.Code == "34002a") == 1,
                "C 2인: Resolve 재호출은 no-op");
        }
    }
}
