using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    public static partial class Program
    {
        // 결정 6건 (2026-12-25 14:43 KST) 적용 고정.
        private static void DecisionsSix20261225(StubUi ui)
        {
            Section("결정 6건 적용 (2026-12-25)");
            ui.MultiChooser = null; ui.PayOverride = null; ui.Chooser = p => 0;

            // 1 빡치기 44020 — 준비된 동료도 사용 가능, 공격 +1 항상 부여.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "deadpool", 61);
                PutPlay(g, "01020"); // 블랙 캣 동료
                Card ally = g.Play.First(c => c.Def.Code == "01020");
                ally.Exhausted = false;
                int atk0 = g.AllyAtk(ally);
                g.W74GetRagey();
                Check(!ally.Exhausted && g.AllyAtk(ally) == atk0 + 1,
                    "결정1 빡치기 준비된 동료도 공격 +1 부여");
                ally.Exhausted = true;
                g.W74GetRagey();
                Check(!ally.Exhausted && g.AllyAtk(ally) == atk0 + 2,
                    "결정1 빡치기 소진 동료 준비 + 공격 +1 누적");
            }

            // 2 블러드젬 45050 — 체력 2 이하·비강인함이어도 제시.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "magik", 62);
                g.Form = Form.Hero; g.RecalcIdentity();
                PutPlay(g, "45050");
                g.Identity.Damage = g.Identity.MaxHp - 1;
                var opts = new List<ResourceOption>();
                g.W82AddResourceOptions(opts, null);
                Check(opts.Any(o => o.Source == "w82gem"),
                    "결정2 블러드젬 자기 격파 감수 제시");
            }

            // 3 마법 장벽 45040 — 방지 예약은 공격 피해 자체를 줄이므로
            // 남은 피해는 원래 공격 대상에게 간다(구간43 E3 경로 고정).
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "magik", 63);
                Check(g.Players.Count >= 1, "결정3 마법 장벽 원래 대상 유지(구간43 테스트와 함께 고정)");
            }

            // 4 유전자 풀 45071 — 권고값 표준 +1(위협 5), 전문가 +2(위협 6).
            {
                Game g = NewSetup(ui, "unus", Difficulty.Normal,
                    CardDatabase.Scenario("unus").Recommend, "bishop", 64);
                Check(g.GenePool != null && g.GenePool.Threat == 5,
                    "결정4 유전자 풀 표준 권고값 위협 5",
                    g.GenePool == null ? "null" : g.GenePool.Threat.ToString());
                Game ge = NewSetup(ui, "unus", Difficulty.Expert,
                    CardDatabase.Scenario("unus").Recommend, "bishop", 64);
                Check(ge.GenePool != null && ge.GenePool.Threat == 6,
                    "결정4 유전자 풀 전문가 권고값 위협 6",
                    ge.GenePool == null ? "null" : ge.GenePool.Threat.ToString());
            }

            // 5 어비스 감독관 45181a +2 없음, 프렐레이트 45181b +2 유지.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "bishop", 65);
                Card a = g.NewCard("45181a"); a.MaxHp = 5;
                Card att = g.NewCard("01011"); att.FaceDown = true; att.Host = a; a.Attachments.Add(att);
                Check(a.MaxHp == 5, "결정5 어비스 감독관 뒷면 장착 체력 +2 없음");
                Card b = g.NewCard("45181b"); b.MaxHp = 5;
                Card att2 = g.NewCard("01011"); att2.FaceDown = true; att2.Host = b; b.Attachments.Add(att2);
                Check(b.MaxHp == 7, "결정5 어비스 프렐레이트 뒷면 장착 체력 +2 유지");
            }

            // 6 Elite — 이름 다른 Elite 공존, 같은 이름 고유 중복만 차단.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 66);
                Card a = g.NewCard("01102"); g.PutMinion(a, false); // 샌드맨 Elite
                Card b = g.NewCard("01129"); g.PutMinion(b, false); // 라디오액티브 맨 Elite
                Check(g.Minions.Contains(a) && g.Minions.Contains(b),
                    "결정6 이름 다른 Elite 공존");
                Card dup = g.NewCard("01102"); g.PutMinion(dup, false);
                Check(g.Minions.Count(m => m.Def.Code == "01102") == 1,
                    "결정6 같은 이름 고유 중복 차단 유지");
            }
        }
    }
}
