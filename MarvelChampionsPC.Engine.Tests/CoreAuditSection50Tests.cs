using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    public static partial class Program
    {
        private static void CoreAuditSection50_20261225(StubUi ui)
        {
            Section("전수조사 구간50 썬더볼츠·제모 (2026-12-25)");
            ui.MultiChooser = null; ui.PayOverride = null; ui.Chooser = p => 0;

            // E1 Elite 공존
            {
                Game g = NewSetup(ui, "thunderbolts", Difficulty.Normal, "gravitational_pull", "spider-man", 50);
                g.Minions.Clear();
                // 시나리오 구성 구간10 — 풀 확장으로 셋업에 이미 나온 정예와 같은
                // 이름이면 고유 중복으로 막히므로, 지원대 장착분까지 비우고 넣는다.
                if (g.W93Support != null) g.W93Support.Attachments.Clear();
                g.W93SupportMinion = null;
                Card a = g.NewCard("50148"); g.PutMinion(a, false);
                Card b = g.NewCard("50152"); g.PutMinion(b, false);
                Check(g.Minions.Contains(a) && g.Minions.Contains(b), "E1 썬더볼츠 Elite 복수 공존(일반 규칙)");
            }
            // E2 전문가 셋업 강인함 + E3 동료 공격 교전은 셋업 상태로 확인
            {
                Game g = NewSetup(ui, "thunderbolts", Difficulty.Expert, "gravitational_pull", "spider-man", 50);
                Check(g.Minions.Count >= 2, "E2 썬더볼츠 셋업 하수인 2명 이상", g.Minions.Count.ToString());
                Check(g.Minions.All(m => m.Tough), "E2 전문가 공개·장착 하수인 전부 강인함");
            }
            // E4 비행 동료 +1, P1 감마 THW -1
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "she-hulk", 50);
                PutPlay(g, "03011"); // 팔콘(비행 동료)
                Card falcon = g.Play.First(c => c.Def.Code == "03011");
                int before = g.AllyAtkBonus(falcon);
                Card scheme = g.NewCard("50140"); scheme.Zone = Zone.Play; scheme.Threat = 3; g.SideSchemes.Add(scheme);
                Check(g.AllyAtkBonus(falcon) == before + 1, "E4 하늘의 지배자 비행 동료 공격 +1");
                Card rad = g.NewCard("50153"); rad.Host = g.Identity; g.Identity.Attachments.Add(rad);
                Check(g.W93HeroStatBonus(g.Active, true) >= 1, "P1 감마 공격 +1");
                Check(g.W93HeroStatBonus(g.Active, false) == -1, "P1 감마 저지 -1 유지(errata)");
            }
            // E5 재귀 없음: 위협 9에서 1피해 → 10 도달 1회만
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 50);
                g.Identity.MaxHp = 50; g.Villain.MaxHp = 50;
                Card rm = g.NewCard("50152"); g.PutMinion(rm, false); rm.MaxHp = 50;
                Card scheme = g.NewCard("50154"); scheme.Zone = Zone.Play; scheme.Threat = 9; g.SideSchemes.Add(scheme);
                g.W93AfterDamageDealt(rm, 1);
                Check(!g.SideSchemes.Contains(scheme), "E5 폭주 버려짐");
                Check(g.Identity.Damage == 10, "E5 각 캐릭터 피해 10 한 번만", g.Identity.Damage.ToString());
            }
            // E6 쇄도 1회: 핸들러 직접 호출은 쇄도 없음(공용 공개가 1회)
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 50);
                int before = g.Active.FacedownEncounters.Count;
                g.ResolveEncounter(g.NewCard("50128"));
                Check(g.Active.FacedownEncounters.Count == before + 1, "E6 외교 제재 쇄도 1회", (g.Active.FacedownEncounters.Count - before).ToString());
            }
            // E7 Elite 특성, E9 CanActivate
            {
                Game g = NewSetup(ui, "baron_zemo", Difficulty.Normal, "executive_board_evidence", "spider-man", 50);
                foreach (string code in new[] { "50181a", "50182a", "50183a", "50170", "50179" })
                {
                    Card c = g.AllPlay.FirstOrDefault(x => x.Def.Code == code) ?? g.NewCard(code);
                    if (!g.AllPlay.Contains(c)) { c.Zone = Zone.Play; g.Play.Add(c); }
                    Check(g.CanActivate(c), "E9 CanActivate " + code);
                }
                Card hero = g.NewCard("31001a"); hero.AsMinion = true; hero.Zone = Zone.Play; g.Minions.Add(hero);
                Card foe = g.NewCard("50171"); foe.Host = hero; hero.Attachments.Add(foe);
                Check(g.HasTrait(hero, "Elite"), "E7 마지못한 적 Elite 특성");
            }
            // E8 신속 활성화 카운터
            {
                Game g = NewSetup(ui, "baron_zemo", Difficulty.Normal, "executive_board_evidence", "spider-man", 50);
                g.Form = Form.Hero;
                int before = g.AllPlay.Where(c => c.Def.Code.StartsWith("5018")).Sum(c => c.Counters);
                Card agent = g.NewCard("50172"); g.PutMinion(agent);
                int after = g.AllPlay.Where(c => c.Def.Code.StartsWith("5018")).Sum(c => c.Counters);
                Check(after == before + 1, "E8 신속 공격 활성화 카운터 +1", before + "->" + after);
            }
        }
    }
}
