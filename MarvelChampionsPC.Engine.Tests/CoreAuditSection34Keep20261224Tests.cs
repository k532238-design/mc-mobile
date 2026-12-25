using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    public static partial class Program
    {
        private static Card S34Put(Game g, string code)
        {
            Card c = g.NewCard(code);
            c.Zone = Zone.Play;
            c.MaxHp = c.Def.Hp;
            c.Owner = g.Active;
            g.Play.Add(c);
            return c;
        }

        private static Card S34Minion(Game g, string code)
        {
            Card m = g.NewCard(code);
            m.Zone = Zone.Play;
            m.MaxHp = m.Def.Hp;
            m.EngagedWith = g.Active;
            g.Minions.Add(m);
            return m;
        }

        private static void CoreAuditSection34Keep20261224(StubUi ui)
        {
            Section("전수조사 구간34 확정·판단·근사 킵 (2026-12-24)");
            ui.MultiChooser = null; ui.PayOverride = null; ui.Chooser = p => 0;

            // E1 왕관 자원 결제 시 소진
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "storm", 34);
                g.Form = Form.Hero;
                V313Weather(g, "36004");
                Card crown = S34Put(g, "36006");
                var opts = new List<ResourceOption>();
                g.W64CrownResource(crown, opts);
                var pay = new PaymentResult();
                pay.Used.Add(opts[0]);
                g.ApplyPayment(pay, 1);
                Check(crown.Exhausted, "E1 스톰의 왕관 — 결제에 쓰면 소진");
                var opts2 = new List<ResourceOption>();
                Check(!g.W64CrownResource(crown, opts2) && opts2.Count == 0,
                    "E1 스톰의 왕관 — 소진 뒤 재제시 없음");
            }

            // E2·E3 라운드 종료 해제 함수
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "storm", 34);
                Card m = S34Minion(g, "01103");
                g.W64BlankedMinionUid = m.Uid;
                g.Active.W64WeatherUsed = true;
                g.W64ClearRoundEffects();
                Check(!g.W64IsBlankedMinion(m) && !g.Active.W64WeatherUsed,
                    "E2·E3 눈보라 무효·날씨 제어 표시 라운드 종료 해제");
            }

            // E4 주빌리 이름 기준
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "wolverine", 34);
                Card target = S34Minion(g, "01103");
                g.W64SetJubileeTarget(target);
                foreach (string code in new[] { "35001a", "32041", "47002", "35003", "32088b", "47001a" })
                {
                    Card atk = g.NewCard(code);
                    Check(g.W64BasicAttackBonus(atk, target) == 2,
                        "E4 주빌리 표적 +2 — " + code, g.W64BasicAttackBonus(atk, target).ToString());
                }
            }

            // E5 롱샷 — 공격으로 격파된 뒤에도 반응
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "storm", 34);
                Card ls = S34Put(g, "35033");
                Card m = S34Minion(g, "01103");
                g.Minions.Remove(m);   // 공격 피해로 격파된 상태
                int before = g.EncounterDiscard.Count;
                g.W64AfterLongshot(ls, m);
                Check(g.EncounterDiscard.Count == before + 1,
                    "E5 롱샷 — 격파된 하수인 공격 뒤에도 조우 덱 위 버림",
                    (g.EncounterDiscard.Count - before).ToString());
            }

            // E6 날씨 보정이 AllyAtk·MinionAtk 값에 반영
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "storm", 34);
                Card ally = S34Put(g, "35013");
                Card m = S34Minion(g, "01103");
                V313Weather(g, "36002");
                int a0 = g.AllyAtk(ally), m0 = g.MinionAtk(m);
                V313Weather(g, "36004");
                Check(g.AllyAtk(ally) == a0 + 1 && g.MinionAtk(m) == m0 + 1,
                    "E6 뇌우 — AllyAtk·MinionAtk +1", $"{a0}->{g.AllyAtk(ally)} {m0}->{g.MinionAtk(m)}");
                V313Weather(g, "36005");
                Check(g.AllyAtk(ally) == Math.Max(0, a0 - 1) && g.MinionAtk(m) == Math.Max(0, m0 - 1),
                    "E6 눈보라 — AllyAtk·MinionAtk -1", $"{a0}->{g.AllyAtk(ally)} {m0}->{g.MinionAtk(m)}");
            }

            // P1 언캐니 엑스맨 — 일상 형태 아이덴티티도 캐릭터로 현재 면 특성 판정(현행 확정)
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "storm", 34);
                S34Put(g, "36018");
                S34Put(g, "35013");
                g.Form = Form.AlterEgo;
                Check(g.W64CostReduction(CardDatabase.Get("35013")) == 0,
                    "P1 언캐니 엑스맨 — 일상 형태면 비용 감소 없음(현행 확정)");
                g.Form = Form.Hero;
                Check(g.W64CostReduction(CardDatabase.Get("35013")) == 1,
                    "P1 언캐니 엑스맨 — 히어로 형태면 비용 -1");
            }

            // P5 선택 반응 거절
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "storm", 34);
                Card mirage = S34Put(g, "36015");
                Card m = S34Minion(g, "01103");
                ui.Chooser = p => -1;
                g.W64Mirage(mirage);
                Check(!m.Stunned, "P5 미라지 — 거절하면 기절 없음");
                ui.Chooser = p => 0;
            }

            // P7 패스트볼 — 일상 형태 콜로서스 아이덴티티는 합산 제외
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "wolverine", 34);
                g.Form = Form.Hero;
                int heroOnly = g.W64ColossusWolverineAtk();
                Check(heroOnly == g.HeroAtk, "P7 패스트볼 — 울버린 히어로만 합산", heroOnly.ToString());
            }

            // 데이터 에라타·번역
            Check(CardDatabase.Get("36030").TextEn.Contains("change to hero form"),
                "데이터 36030 RRG 에라타 반영");
            Check(CardDatabase.Get("36006").Text.Contains("기본 자원"),
                "번역 36006 인쇄된 자원");
        }
    }
}
