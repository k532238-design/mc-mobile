using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// 큰 작업 대기 2번 — 헤드풀(44014) 적 대상 공격 시 공격자 인쇄 ★ 능력 통일.
    /// 대상 무관/캐릭터 조건은 발동, 당신 대상·활성화 조건은 미발동, 부스트 없음.
    /// </summary>
    public static partial class Program
    {
        private static Card StarMinion(Game g, string code)
        {
            Card m = g.NewCard(code);
            m.Zone = Zone.Play;
            m.MaxHp = m.Def.Hp;
            m.EngagedWith = g.Active;
            g.Minions.Add(m);
            return m;
        }

        private static void EnemyStarHooks20261226(StubUi ui)
        {
            Section("대기 2번 헤드풀 ★ 통일 (2026-12-26)");
            ui.MultiChooser = null; ui.PayOverride = null; ui.Chooser = p => 0;

            // 타이거 샤크(01131) — "공격한 뒤" 강인함 (대상 무관)
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "deadpool", 42);
                g.Form = Form.Hero; g.Hand.Clear(); g.Minions.Clear();
                Card shark = StarMinion(g, "01131");
                int v0 = g.Villain.Damage;
                bool ok = g.EnemyAttacksEnemy(shark, g.Villain, "헤드풀");
                Check(ok && g.Villain.Damage == v0 + 3 && shark.Tough,
                    "대기2 타이거 샤크: 적 공격 뒤 강인함",
                    g.Villain.Damage + "/" + v0 + " tough=" + shark.Tough);
            }

            // 스콜피온(02038) — "공격해 캐릭터에게 피해를 준 뒤" 그 캐릭터 기절
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "deadpool", 42);
                g.Form = Form.Hero; g.Hand.Clear(); g.Minions.Clear();
                Card scorpion = StarMinion(g, "02038");
                Card victim = StarMinion(g, "01101");
                victim.MaxHp = 10;   // 격파되지 않고 살아남아야 기절이 남는다
                g.EnemyAttacksEnemy(scorpion, victim, "헤드풀");
                Check(victim.Damage == 3 && victim.Stunned,
                    "대기2 스콜피온: 피해 준 적 캐릭터 기절",
                    victim.Damage + " stunned=" + victim.Stunned);
            }

            // 슬랩(40116) — "공격할 때" 성장 카운터 + 이번 공격 보정
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "deadpool", 42);
                g.Form = Form.Hero; g.Hand.Clear(); g.Minions.Clear();
                Card slab = StarMinion(g, "40116");
                int v0 = g.Villain.Damage;
                g.EnemyAttacksEnemy(slab, g.Villain, "헤드풀");
                Check(slab.Counters == 1 && g.Villain.Damage == v0 + 2,
                    "대기2 슬랩: 성장 카운터 1개로 공격 1+1=2",
                    slab.Counters + " " + g.Villain.Damage + "/" + v0);
            }

            // 레커(24065) — 방어되지 않은 공격 +2, 악당이어도 부스트 카드 없음
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "deadpool", 42);
                g.Form = Form.Hero; g.Hand.Clear(); g.Minions.Clear();
                Card wrecker = StarMinion(g, "24065");
                int enc0 = g.EncounterDeck.Count;
                int v0 = g.Villain.Damage;
                g.EnemyAttacksEnemy(wrecker, g.Villain, "헤드풀");
                Check(g.Villain.Damage == v0 + 4 && g.EncounterDeck.Count == enc0,
                    "대기2 레커: 방어 없음 +2(2+2=4), 악당 부스트 없음",
                    g.Villain.Damage + "/" + v0 + " enc " + g.EncounterDeck.Count + "/" + enc0);
            }

            // 라디오액티브 맨(01129) — "당신을 공격한 뒤"는 적 대상이라 미발동
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "deadpool", 42);
                g.Form = Form.Hero; g.Minions.Clear();
                Card radio = StarMinion(g, "01129");
                int hand0 = g.Hand.Count;
                g.EnemyAttacksEnemy(radio, g.Villain, "헤드풀");
                Check(g.Hand.Count == hand0,
                    "대기2 라디오액티브 맨: 당신 대상 조건이라 손패 버림 없음",
                    g.Hand.Count + "/" + hand0);
            }

            // 벨라도나(37026) — 적 캐릭터를 격파하면 메인 음모 위협 2
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "deadpool", 42);
                g.Form = Form.Hero; g.Hand.Clear(); g.Minions.Clear();
                g.Threat = 3; if (g.MainScheme != null) g.MainScheme.Threat = 3;
                Card bella = StarMinion(g, "37026");
                Card victim = StarMinion(g, "01101");
                victim.Damage = victim.MaxHp - 2;   // 남은 체력 2, 공격력 3으로 격파
                g.EnemyAttacksEnemy(bella, victim, "헤드풀");
                Check(!g.Minions.Contains(victim) && g.Threat == 5,
                    "대기2 벨라도나: 적 격파 뒤 메인 음모 위협 +2",
                    g.Threat.ToString());
            }

            // 맨불(60140) — 초과 피해만큼 메인 음모 위협
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "deadpool", 42);
                g.Form = Form.Hero; g.Hand.Clear(); g.Minions.Clear();
                g.Threat = 3; if (g.MainScheme != null) g.MainScheme.Threat = 3;
                Card bull = StarMinion(g, "60140");   // 공격력 4
                Card victim = StarMinion(g, "01101");
                victim.Damage = victim.MaxHp - 1;   // 남은 체력 1, 초과 3
                g.EnemyAttacksEnemy(bull, victim, "헤드풀");
                Check(!g.Minions.Contains(victim) && g.Threat == 6,
                    "대기2 맨불: 초과 피해 3만큼 위협",
                    g.Threat.ToString());
            }

            // 코튼마우스(62029) — 같은 적을 2번 추가로 공격 (총 3회, 단계당 1회)
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "deadpool", 42);
                g.Form = Form.Hero; g.Hand.Clear(); g.Minions.Clear();
                Card cotton = StarMinion(g, "62029");   // 공격력 1
                int v0 = g.Villain.Damage;
                g.EnemyAttacksEnemy(cotton, g.Villain, "헤드풀");
                Check(g.Villain.Damage == v0 + 3,
                    "대기2 코튼마우스: 본 공격+추가 2회 = 피해 3",
                    g.Villain.Damage + "/" + v0);
            }

            // 블리자드(54034) — 공격한 적에게 얼음에 갇히다 장착
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "deadpool", 42);
                g.Form = Form.Hero; g.Hand.Clear(); g.Minions.Clear();
                Card blizzard = StarMinion(g, "54034");
                Card victim = StarMinion(g, "01101");
                Card ice = g.NewCard("54035");
                g.EncounterDeck.Insert(0, ice);
                g.EnemyAttacksEnemy(blizzard, victim, "헤드풀");
                Check(victim.Attachments.Contains(ice),
                    "대기2 블리자드: 얼음에 갇히다를 적에게 장착");
            }

            // 크로스파이어(24026) — 공격할 때 가장 약한 아군 캐릭터를 공격(대상 전환)
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "deadpool", 42);
                g.Form = Form.Hero; g.Hand.Clear(); g.Minions.Clear(); g.Play.Clear();
                Card cross = StarMinion(g, "24026");   // 공격력 2
                int v0 = g.Villain.Damage;
                int id0 = g.Identity.Damage;
                ui.Chooser = p => 0;
                g.EnemyAttacksEnemy(cross, g.Villain, "헤드풀");
                Check(g.Villain.Damage == v0 && g.Identity.Damage > id0,
                    "대기2 크로스파이어: 빌런 대신 아군 캐릭터 공격",
                    g.Villain.Damage + "/" + v0 + " id " + g.Identity.Damage + "/" + id0);
            }
        }
    }
}
