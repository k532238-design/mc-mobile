using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;
using MarvelChampionsPC.Engine.Cards;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// v3.11 — 원작 룰북 전수 보완 패치 검증.
    ///  W1_5_RULEBOOK_DIFF 35건 + GMW 마켓 팝업 + v3.10 남긴 2건(역할 자원 카드·악당 ★부스트).
    /// </summary>
    public static partial class Program
    {
        private static Card V311Put(Game g, string code, int hp = -1)
        {
            Card c = g.NewCard(code);
            c.Zone = Zone.Play;
            c.MaxHp = hp > 0 ? hp : c.Def.Hp;
            g.Play.Add(c);
            return c;
        }

        private static Card V311Minion(Game g, string code, int hp = -1)
        {
            Card c = g.NewCard(code);
            c.Zone = Zone.Play;
            c.MaxHp = hp > 0 ? hp : c.Def.Hp;
            g.Minions.Add(c);
            c.EngagedWith = g.Active;
            return c;
        }

        private static Progress V311Progress(params string[] scenarios)
        {
            var pd = new ProgressData();
            foreach (string h in Progress.DefaultHeroKeys()) pd.UnlockedHeroes.Add(h);
            foreach (string h in new[] { "groot", "rocket", "star-lord", "gamora", "drax", "venom",
                                         "spectrum", "adam-warlock", "ghost-spider", "miles-morales",
                                         "colossus", "shadowcat" })
                if (!pd.UnlockedHeroes.Contains(h)) pd.UnlockedHeroes.Add(h);
            foreach (string s in scenarios) pd.UnlockedScenarios.Add(s);
            return new Progress(pd) { AutoSave = false };
        }

        private static void V311RulebookFixes(StubUi ui)
        {
            Game g;
            ui.Chooser = p => p.Cancelable ? -1 : 0;

            // ══════════════════════════════════════════ 1. 데이터·에스컬레이션
            Section("v3.11 — 원작 수치 (에스컬레이션·목표 위협) (10)");
            var drang = CardDatabase.Scenario("drang");
            var ronan = CardDatabase.Scenario("ronan");
            var nebula = CardDatabase.Scenario("nebula");
            var mutagen = CardDatabase.Scenario("mutagen_formula");
            Check(drang.Main.All(m => m.Esc == 2), "드랭 1B/2B 에스컬레이션 +2",
                string.Join(",", drang.Main.Select(m => m.Esc)));
            Check(ronan.Main.All(m => m.Esc == 2), "로난 1B/2B 에스컬레이션 +2",
                string.Join(",", ronan.Main.Select(m => m.Esc)));
            Check(nebula.Main.All(m => m.Esc == -1), "네뷸라 1B/2B 에스컬레이션 +X(-1)",
                string.Join(",", nebula.Main.Select(m => m.Esc)));
            Check(nebula.Main[1].Threat == 9 && CardDatabase.Get("16092b").BaseThreat == 3,
                "네뷸라 2B — 목표 위협 9 · 시작 3");
            Check(mutagen.Main[1].Threat == 11 && mutagen.Main[1].Esc == -1 &&
                  CardDatabase.Get("02018b").BaseThreat == 4,
                "돌연변이 화학식 2B — 목표 11 · 시작 4 · 에스컬레이션 +X");
            Check(CardDatabase.Get("04133").Retaliate == 1, "04133 오른팔 — 보복 1 데이터");

            g = NewSetup(ui, "nebula", Difficulty.Normal, "band_of_badoon", "star-lord");
            g.MainStages.Clear();
            g.MainStages.Add(new MainStageInfo { Code = "16092b", Threat = 9, Esc = -1 });
            g.MainStageIndex = 0;
            g.MainScheme = g.NewCard("16092b");
            g.MainScheme.Zone = Zone.Play;
            g.Play.Add(g.MainScheme);
            Card ship = g.Play.FirstOrDefault(c => c.Def.Code == "16093");
            if (ship == null) ship = V311Put(g, "16093");
            ship.Counters = 4;
            Check(g.MainSchemeMax == 9, "네뷸라 2B 목표 위협은 9 고정(회피 카운터 무관)", g.MainSchemeMax.ToString());
            Check(g.CurrentEscalation == 4, "네뷸라 2B 에스컬레이션 = 회피 카운터 4", g.CurrentEscalation.ToString());

            g = NewSetup(ui, "mutagen_formula", Difficulty.Normal, "goblin_gimmicks", "ms-marvel");
            g.MainStages.Clear();
            g.MainStages.Add(new MainStageInfo { Code = "02018b", Threat = 11, Esc = -1 });
            g.MainStageIndex = 0;
            g.MainScheme = g.NewCard("02018b");
            g.MainScheme.Zone = Zone.Play;
            g.Play.Add(g.MainScheme);
            g.Minions.Clear();
            Card gob = V311Minion(g, "02023");
            Check(g.MainSchemeMax == 11, "뮤타젠 구름 목표 위협 11 고정", g.MainSchemeMax.ToString());
            Check(g.CurrentEscalation == g.GoblinEnemyCount,
                "뮤타젠 구름 에스컬레이션 = 고블린 적 수", g.CurrentEscalation + "/" + g.GoblinEnemyCount);

            // ══════════════════════════════════════════ 2. 위험한 사업 · 캉 · 렉킹 크루
            Section("v3.11 — 위험한 사업 면 유지 · 캉 3B · 렉킹 크루 (7)");
            g = NewSetup(ui, "risky_business", Difficulty.Normal, "goblin_gimmicks", "captain-america");
            g.Villain.Damage = g.Villain.MaxHp - 1;
            g.DealDamage(g.Villain, 5, false, "테스트");
            Check(g.IsGoblinSide && g.Villain.Def.Code == "02002b",
                "고블린 면 격파 → 다음 단계도 고블린 면(02002b)", g.Villain.Def.Code);
            g.Villain.Damage = g.Villain.MaxHp - 1;
            g.DealDamage(g.Villain, 5, false, "테스트");
            Check(g.PlayerWon, "02002b(일반 마지막 단계) 격파 → 승리", g.EndReason);

            g = NewSetup(ui, "kang", Difficulty.Normal, "temporal", "ant-man");
            g.MainStages.Clear();
            g.MainStages.Add(new MainStageInfo { Code = "11007", Threat = 7, Esc = 1, Lose = true });
            g.MainStages.Add(new MainStageInfo { Code = "11009", Threat = 9, Esc = 1, Lose = false });
            g.MainStages.Add(new MainStageInfo { Code = "11013", Threat = 10, Esc = 1, Lose = true });
            g.MainStageIndex = 1;
            g.MainScheme = g.NewCard("11009");
            g.MainScheme.Zone = Zone.Play;
            g.VillainStage = 1;   // 캉 (II) 단계에서 3B 완료
            g.Threat = 9;
            g.CheckMainSchemeThreshold();
            g.KangProcessPendingPhaseEnd(); // 구간11 재검수 B — 4A 진행은 단계 끝
            Check(!g.GameEnded && g.MainStageIndex == 2,
                "캉 3B 완료 → 패배가 아니라 4B로 진행(원작 전략 팁)", "ended=" + g.GameEnded + " idx=" + g.MainStageIndex);

            g = NewSetup(ui, "wrecking_crew", Difficulty.Normal, null, "thor");
            g.Form = Form.Hero;
            // 활성 빌런(레커)을 격파하고, 남은 빌런의 부가 음모 위협을 다르게 만든다.
            Card active = g.Villain;
            foreach (Card s in g.CrewSchemes) s.Threat = 1;
            int most = -1;
            for (int i = 0; i < g.CrewVillains.Count; i++)
                if (g.CrewVillains[i] != active) { most = i; break; }
            g.CrewSchemes[most].Threat = 6;
            g.CrewVillainDefeated(active);
            Check(g.Villain != null && g.CrewVillains.Contains(g.Villain), "렉킹 크루 격파 뒤 활성 빌런이 남은 빌런 중 하나");
            Check(g.CrewVillains.Count == 3 && g.CrewSchemes.Count == 3, "격파한 빌런·부가 음모 제거",
                g.CrewVillains.Count + "/" + g.CrewSchemes.Count);
            Check(g.CrewSchemes[g.ActiveCrewIndex].Threat == 6,
                "활성 카운터는 부가 음모 위협이 가장 많은 빌런", g.CrewSchemes[g.ActiveCrewIndex].Threat.ToString());

            // ══════════════════════════════════════════ 3. 갤럭시 시나리오·캠페인
            Section("v3.11 — 갤럭시: 컬렉터1·네뷸라 2A·드랭 III·마켓 팝업 (8)");
            g = NewSetup(ui, "collector1", Difficulty.Normal, "menagerie_medley", "star-lord");
            Check(!g.Play.Any(c => c.Def.Code == "16142"), "컬렉터 1 셋업에 밀라노가 나오지 않는다");

            g = NewSetup(ui, "nebula", Difficulty.Normal, "band_of_badoon", "star-lord");
            Card nship = g.Play.FirstOrDefault(c => c.Def.Code == "16093") ?? V311Put(g, "16093");
            nship.Counters = 0;
            int deckBefore = g.Deck.Count;
            g.GmwOnMainSchemeRevealed(g.NewCard("16092a"));
            Check(nship.Counters == 2 && deckBefore - g.Deck.Count == 4,
                "네뷸라 2A — 회피 2개 · 각 플레이어 덱 위 4장(2×2)", (deckBefore - g.Deck.Count).ToString());

            g = NewSetup(ui, "drang", Difficulty.Normal, "band_of_badoon", "star-lord");
            g.EncounterDeck.Clear();
            for (int i = 0; i < 5; i++)
            {
                Card t = g.NewCard("16066");
                t.Zone = Zone.EncounterDeck;
                g.EncounterDeck.Add(t);
            }
            Card dmin = g.NewCard("16065");
            dmin.Zone = Zone.EncounterDeck;
            g.EncounterDeck.Insert(0, dmin);
            g.GmwOnVillainRevealed(g.NewCard("16060"), new List<string>());
            Check(g.Minions.Contains(dmin), "드랭 (III) — 버린 하수인을 교전 상태로 놓는다");

            // GMW 마켓 팝업 — 승리 뒤 GameEnded=true여도 창이 뜨고 구매가 된다.
            Progress gp = V311Progress("drang", "collector1", "collector2", "nebula", "ronan");
            gp.UnlockCampaignBundledHeroes();
            gp.GmwOf("groot").Units = 3;
            var gui = new StubUi();
            gui.Chooser = p => p.Title == "마켓" ? 0 : (p.Cancelable ? -1 : 0);
            g = new Game(gui, 4242) { Progress = gp };
            g.NewGame(new GameSetup("drang", Difficulty.Normal, null, "groot"));
            int promptAt = gui.Prompts.Count;
            g.Win("테스트 승리");
            var market = gui.Prompts.Skip(promptAt).FirstOrDefault(p => p.Title == "마켓");
            Check(market != null, "GMW 마켓 창이 승리 뒤에 실제로 뜬다", market == null ? "창 없음" : "");
            Check(market != null && market.AfterGame, "GMW 마켓 창은 AfterGame");
            Check(gp.GmwOf("groot").Market.Count >= 1, "GMW 마켓 — 카드를 실제로 산다",
                gp.GmwOf("groot").Market.Count.ToString());

            // ══════════════════════════════════════════ 4. 사악한 동기 · 매드 타이탄
            Section("v3.11 — 사악한 동기·매드 타이탄 (5)");
            g = NewSetup(ui, "sandman", Difficulty.Normal, "goblin_gear", "spider-man");
            g.Form = Form.AlterEgo;
            g.Identity.Damage = 0;
            g.MainScheme = g.NewCard("27064");
            g.MainScheme.Zone = Zone.Play;
            g.MainStages.Clear();
            g.MainStages.Add(new MainStageInfo { Code = "27064", Threat = 9 });
            g.MainStageIndex = 0;
            g.MainAccel++;
            g.V311OnAccelerationPlacedOnMain("테스트");
            Check(g.Identity.Damage >= 3 || g.Play.Any(c => c.Damage > 0),
                "샌드맨 1B — 가속 토큰이 놓이면 선 플레이어에게 간접 3",
                "identity damage " + g.Identity.Damage);

            g = NewSetup(ui, "mysterio", Difficulty.Normal, "goblin_gear", "spider-man");
            int fdBefore = g.Active.FacedownEncounters.Count;
            ui.Chooser = p => 0;
            bool converted = g.SmMazeOfMirrorsInterrupt(g.NewCard("01103"));   // 조우 카드여야 한다(01088은 플레이어 자원)
            Check(converted && g.Active.FacedownEncounters.Count == fdBefore + 1,
                "미스테리오 — 강제 난립(선택 창 없이 뒷면 조우)");

            g = NewSetup(ui, "venom_goblin", Difficulty.Normal, "goblin_gear", "spider-man");
            SmCampaign smSave = new SmCampaign();
            smSave.LastOnesStanding.Add("일렉트로 (I)");
            g.SmV311VenomGoblinMinions(smSave);
            Check(g.EncounterDeck.Any(c => c.Def.Code == "27159"),
                "베놈 고블린 — 시니스터 어설트에서 같은 이름 하수인을 조우 덱에");

            // ══════════════════════════════════════════ 5. v3.10 남긴 것
            Section("v3.11 — 역할 자원 카드 · 악당 ★부스트 (5)");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.Form = Form.Hero;
            V311Put(g, "32190");
            Check(CardSystem.IsRegistered("32190", CardTrigger.Resource) &&
                  CardSystem.IsRegistered("32180", CardTrigger.Resource),
                "역할 자원 카드 4종이 자원 핸들러로 등록되어 있다");

            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.Form = Form.Hero;
            Card rol2 = V311Put(g, "32190");
            int hand0 = g.Hand.Count;
            g.W6RoleResourceUsed(rol2);
            Check(g.Hand.Count == hand0 + 1 && !g.Play.Contains(rol2) && rol2.Zone == Zone.Removed,
                "경호원(32190) — 카드 1장 뽑고 게임에서 제거", g.Hand.Count + "/" + rol2.Zone);

            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.Form = Form.Hero;
            Card rol3 = V311Put(g, "32180");
            g.W6RoleResourceUsed(rol3);
            Check(g.Identity.Tough, "전투 함성(32180) — 강인함 1장");

            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.Form = Form.Hero;
            Card vil = V311Minion(g, "27159", 20);
            Check(g.V311IsVillainous(vil), "악당 하수인 판정(27159 일렉트로)");
            g.EncounterDeck.Clear();
            Card boost = g.NewCard("01123");   // 음파 폭발 — 피해를 주면 히어로 소진
            boost.Zone = Zone.EncounterDeck;
            g.EncounterDeck.Add(boost);
            g.Identity.Exhausted = false;
            g.MinionAttack(vil);
            Check(g.Identity.Exhausted || g.Identity.Damage > 0,
                "악당 하수인 — 부스트 아이콘 + ★부스트 효과까지 해결",
                "exhaust=" + g.Identity.Exhausted + " dmg=" + g.Identity.Damage);

            // ══════════════════════════════════════════ 6. 조우 카드 1장 효과
            Section("v3.11 — 미구현 조우 카드 효과 (12)");
            g = NewSetup(ui, "taskmaster", Difficulty.Normal, "hydra_assault", "hawkeye");
            Card taskV = g.Villain;
            Card sword = V311Put(g, "04102");
            sword.Host = taskV;
            taskV.Attachments.Add(sword);
            Check(g.AttackHasPiercing(taskV), "04102 태스크마스터의 검 — 공격 관통");

            g = NewSetup(ui, "red_skull", Difficulty.Normal, "hydra_assault", "hawkeye");
            Card rsV = g.Villain;
            Card arm = V311Put(g, "04133");
            arm.Host = rsV;
            rsV.Attachments.Add(arm);
            Check(g.VillainRetaliate >= 1, "04133 오른팔 — 빌런 보복 1", g.VillainRetaliate.ToString());

            g = NewSetup(ui, "red_skull", Difficulty.Normal, "hydra_assault", "hawkeye");
            rsV = g.Villain;
            Card strat = V311Put(g, "04134");
            strat.Host = rsV;
            rsV.Attachments.Add(strat);
            int extra = g.V311VillainExtraBoost(rsV);
            Check(extra == g.SideSchemes.Count, "04134 최고 전략가 — 부가 음모 수만큼 부스트", extra.ToString());
            g.V311AfterVillainAttack(rsV, false);
            Check(!rsV.Attachments.Contains(strat), "04134 — 활성화 뒤 버린다");

            g = NewSetup(ui, "kang", Difficulty.Normal, "temporal", "ant-man");
            Card kang = g.Villain;
            Card fw = V311Put(g, "11015");
            fw.Host = kang;
            kang.Attachments.Add(fw);
            Check(g.V311VillainAttackOverkill(kang), "11015 미래 무기 — 공격 압살");
            g.Identity.Damage = 0;
            g.V311AfterVillainAttack(kang, true);
            Check(g.Identity.Stunned && !kang.Attachments.Contains(fw),
                "11015 — 피해를 주면 기절, 공격 뒤 버림");

            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            Card door = V311Put(g, "11033");
            g.SideSchemes.Add(door);
            g.V311SideSchemeDefeatInterrupt(door);
            Check(g.EncounterDeck.Contains(door) && !g.SideSchemes.Contains(door),
                "11033 시간의 문 — 격파 대신 조우 덱에 섞기");

            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            Card pirate = V311Minion(g, "16139", 9);
            g.Form = Form.Hero;
            g.Identity.Damage = 0;
            int deckN = g.Deck.Count;
            g.MinionAttack(pirate);
            Check(g.Identity.Damage > 0 && g.Deck.Count == deckN - 1,
                "16139 해적 졸개 — 피해를 주면 덱 맨 위를 게임에서 제거", g.Deck.Count.ToString());

            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            Card flame = V311Minion(g, "04145", 9);
            Card sup = V311Put(g, "01063");
            g.V311AfterUndefendedAttack(flame, 2);
            Check(!g.Play.Contains(sup), "04145 하이드라 화염 병사 — 방어되지 않은 공격 뒤 서포트 버리기");

            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.SideSchemes.Add(V311Put(g, "16026"));
            g.Form = Form.AlterEgo;
            g.Identity.Damage = 0;
            g.V311VillainPhaseStart();
            Check(g.Identity.Damage >= 2 || g.Play.Any(c => c.Damage > 0),
                "16026 맹렬한 화염 — 빌런 페이즈 시작 간접 2", g.Identity.Damage.ToString());

            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            Card furnax = V311Minion(g, "16027", 9);
            g.Form = Form.AlterEgo;
            g.Identity.Damage = 0;
            g.V311AfterMinionActivated(furnax);
            Check(g.Identity.Damage >= 2 || g.Play.Any(c => c.Damage > 0),
                "16027 퍼낙스 — 활성화 뒤 간접 2", g.Identity.Damage.ToString());

            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            Card beetle = V311Minion(g, "13028", 4);
            ui.Chooser = p => -1;   // 자원을 쓰지 않고 조우 덱에 섞는다
            // 구간13 — 섞어도 격파로 보므로 격파 경로를 끝까지 태운 뒤 목적지만 조우 덱이다.
            g.DefeatMinion(beetle);
            Check(g.EncounterDeck.Contains(beetle) && !g.Minions.Contains(beetle),
                "13028 비틀 — 자원을 안 쓰면 격파 뒤 조우 덱에 섞는다");
            ui.Chooser = p => p.Cancelable ? -1 : 0;

            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            Card ultron = V311Minion(g, "26029", 6);
            V311Put(g, "26031");
            g.Form = Form.Hero;
            int deckU = g.Deck.Count;
            g.V311BeforeMinionAttack(ultron);
            Check(g.Drones.Count >= 1 && g.Deck.Count < deckU,
                "26029 울트론 — 덱 맨 위를 뒷면 드론으로", g.Drones.Count.ToString());

            Check(CardLookup.IsRemovableAttachment("04102") && CardLookup.IsRemovableAttachment("16056") &&
                  CardLookup.IsRemovableAttachment("04029") && CardLookup.IsRemovableAttachment("25032") &&
                  CardLookup.IsRemovableAttachment("22030"),
                "장착물 해제 행동 등록(04102·16056·04029·25032·22030)");
            Check(CardLookup.ReleaseCostMixOf("04102") == "mp" &&
                  CardLookup.ReleaseCostMixOf("16056") == "mmm",
                "장착물 해제 비용 표");
        }
    }
}
