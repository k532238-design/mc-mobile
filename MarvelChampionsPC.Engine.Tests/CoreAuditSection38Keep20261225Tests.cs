using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    public static partial class Program
    {
        private static Card S38Attach(Game g, Card host, string code)
        {
            Card a = g.NewCard(code);
            a.Zone = Zone.Play;
            a.Host = host;
            host.Attachments.Add(a);
            return a;
        }

        private static void CoreAuditSection38Keep20261225(StubUi ui)
        {
            Section("전수조사 구간38 확정·판단·근사 킵 (2026-12-25)");
            ui.MultiChooser = null; ui.PayOverride = null; ui.Chooser = p => 0;

            // E1 잭팟!/확률장 초능력 반동
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "domino", 38);
                g.Form = Form.Hero;
                S38Attach(g, g.Identity, "40069");
                Card jackpot = g.NewCard("40043");
                jackpot.Zone = Zone.Discard; g.Discard.Add(jackpot);
                int d0 = g.Identity.Damage;
                g.W71AfterDiscardFromTop(jackpot);
                Check(g.Identity.Damage == d0 + 1, "E1 40043 반응 뒤 초능력 반동 피해 1",
                    g.Identity.Damage + "/" + d0);
                Card field = g.NewCard("40049"); field.Zone = Zone.Play; g.Play.Add(field);
                int v = g.W71OfferProbabilityBoost(2, "공격");
                Check(g.Identity.Damage == d0 + 2, "E1 40049 확률장 뒤 초능력 반동 피해 1",
                    g.Identity.Damage + "/" + d0 + " v=" + v);
            }

            // E2 케이블 전용 카드(바디슬라이드) 초능력 반동 + 성향 카드는 아님
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "cable", 38);
                S38Attach(g, g.Identity, "40069");
                int d0 = g.Identity.Damage;
                g.W71Bodyslide();
                Check(g.Identity.Damage == d0 + 1, "E2 40002 바디슬라이드 뒤 초능력 반동",
                    g.Identity.Damage + "/" + d0);
            }

            // E3 몰록 제거 불가
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider_man", 38);
                Card m = g.NewCard("40079"); m.Zone = Zone.Play; m.MaxHp = m.Def.Hp; g.Play.Add(m);
                g.DiscardFromPlay(m, "테스트");
                Check(g.Play.Contains(m), "E3 40079 카드 능력으로 제거 불가");
            }

            // E4 의원의 후원 — 선 플레이어에게 장착
            {
                var g = new Game(ui, 38);
                g.NewGame(new GameSetup("rhino", Difficulty.Normal, "bomb_scare", "cable")
                    { PlayerCount = 2, HeroKey2 = "domino" });
                g.FirstPlayerIndex = 0;
                Card collar = g.NewCard("40092");
                g.EncounterDeck.Insert(0, collar);
                Card scheme = g.NewCard("40093"); scheme.Zone = Zone.Play; g.SideSchemes.Add(scheme);
                using (g.As(g.Players[1]))
                    MarvelChampionsPC.Engine.Cards.CardSystem.TrySideSchemeDefeat(g, scheme);
                Check(g.Players[0].Identity.Attachments.Any(a => a.Def.Code == "40092"),
                    "E4 40093 격파 시 선 플레이어에게 40092 장착",
                    string.Join(" | ", g.Log.TakeLast(5)));
                Check(!g.Players[1].Identity.Attachments.Any(a => a.Def.Code == "40092"),
                    "E4 40093 격파자에게는 장착 안 됨");
            }

            // E5 뮤턴트 사냥꾼 — 서포트 제외
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider_man", 38);
                g.SideSchemes.Clear(); g.Minions.Clear();
                Card jet = g.NewCard("32020"); jet.Zone = Zone.Play; g.Play.Add(jet);
                Card scheme = g.NewCard("40101"); scheme.Zone = Zone.Play; scheme.Threat = 3; g.SideSchemes.Add(scheme);
                MarvelChampionsPC.Engine.Cards.CardSystem.TrySideSchemeEnter(g, scheme);
                Check(scheme.Threat == 3, "E5 40101 X-Jet(서포트)은 캐릭터로 세지 않음", scheme.Threat.ToString());
            }

            // E9 티타늄 외골격 — 업그레이드 공격 상한
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "domino", 38);
                g.Form = Form.Hero; g.Minions.Clear();
                S38Attach(g, g.Villain, "40091");
                int d0 = g.Villain.Damage;
                g.StrikeAndRetaliate(g.Identity, g.Villain, 3, "도미노의 권총", true, false, false, true);
                Check(g.Villain.Damage == d0 + 2, "E9 40091 업그레이드 공격도 최대 2점",
                    g.Villain.Damage + "/" + d0);
            }

            // E10/P2 외골격 상태 제거 대체 비용 + 침착 1장 제거
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider_man", 38);
                g.Form = Form.Hero; g.Hand.Clear();
                Card exo = S38Attach(g, g.Villain, "40091");
                g.Villain.StunCards = 2;
                g.Villain.Status |= Status.Stunned;
                Check(g.AbilityBlockReason(exo) == null, "E10 40091 상태 제거 가능하면 자원 부족으로 안 막힘",
                    g.AbilityBlockReason(exo) ?? "");
                ui.Chooser = p => p.Options.Count > 1 ? 1 : 0;
                g.ActivateAttachment(exo);
                Check(g.Villain.StunCards == 1 && !g.Villain.Stunned,
                    "P2 40091 상태 카드 1장만 제거(2→1, 기절 해제)",
                    g.Villain.StunCards + "/" + g.Villain.Stunned);
                ui.Chooser = p => 0;
            }

            // E11 중화기 보복 박스 밖 + E12 현재 ATK 대상 + A3 반응 창 밖 해제 불가
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider_man", 38);
                g.Form = Form.Hero;
                Card heavy = S38Attach(g, g.Villain, "40090");
                Check(g.RetaliateOf(g.Villain) >= 2, "E11 40090 박스 밖에서도 보복 2",
                    g.RetaliateOf(g.Villain).ToString());
                g.ActivateAttachment(heavy);
                Check(g.Villain.Attachments.Contains(heavy), "A3 40090 공격 뒤가 아니면 버릴 수 없음");
            }
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider_man", 38);
                g.Minions.Clear();
                Card minion = g.NewCard("40066"); minion.Zone = Zone.Play; minion.MaxHp = minion.Def.Hp;
                minion.EngagedWith = g.Active; g.Minions.Add(minion);
                S38Attach(g, g.Villain, "40082");
                S38Attach(g, g.Villain, "40083");
                Card heavy = g.NewCard("40090");
                bool ok = g.W72Attach(heavy);
                Check(ok && heavy.Host == g.Villain, "E12 40090 현재 ATK 가장 높은 적(빌런)에게 장착",
                    (heavy.Host != null ? heavy.Host.Name : "null") + " villainAtk=" + g.VillainAtk);
            }

            // E13 억제 목걸이 도미노 본문 무효
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "domino", 38);
                g.Form = Form.Hero;
                Check(g.W71DominoWildDoublingActive, "E13 목걸이 없으면 와일드 2배 활성");
                S38Attach(g, g.Identity, "40092");
                Check(!g.W71DominoWildDoublingActive, "E13 40092 장착 시 와일드 2배 비활성");
                Check(g.IsAnyPlayerRemovableAttachment(g.Identity.Attachments[0]),
                    "E14 40092 아무 플레이어나 해제 가능");
            }

            // E16 ★부스트 압살 취소 시 잔존 없음
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider_man", 38);
                Card seek = g.NewCard("40089");
                g.BoostCards.Clear(); g.BoostCards.Add(seek);
                g.LastBoostKind = BoostKind.Attack;
                Check(g.EnemyAttackHasOverkill(g.Villain), "E16 40089 ★부스트 공격 압살");
                g.CancelBoostAbilityOf(seek);
                Check(!g.EnemyAttackHasOverkill(g.Villain), "E16 40089 취소 뒤 압살 없음");
                g.BoostCards.Clear();
            }

            // P1 기절 빌런 암약 대체 없음
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider_man", 38);
                S38Attach(g, g.Villain, "40105a");
                Card marauder = g.NewCard("40098"); marauder.Zone = Zone.Play; marauder.MaxHp = marauder.Def.Hp;
                marauder.EngagedWith = g.Active; g.Minions.Add(marauder);
                // 온 더 런이 아닌 시나리오라 captor 분기는 타지 않지만 기절 가드는 공통이다.
                g.Villain.Status |= Status.Stunned;
                Check(!g.W72VillainMustSchemeInstead(), "P1 기절 빌런은 암약으로 대체 안 됨");
            }

            // A1/A2 몰록 선택
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider_man", 38);
                Card m1 = g.NewCard("40079"); m1.Zone = Zone.Play; m1.MaxHp = 5; m1.Damage = 4; g.Play.Add(m1);
                Card m2 = g.NewCard("40079"); m2.Zone = Zone.Play; m2.MaxHp = 5; g.Play.Add(m2);
                ui.Chooser = p => 1;
                Card pick = g.W72PickMorlock(new List<Card> { m1, m2 }, "테스트");
                Check(pick == m2, "A1/A2 몰록 후보 중 선택 가능");
                ui.Chooser = p => 0;
            }

            ui.Chooser = p => p.Cancelable ? -1 : 0;
        }
    }
}
