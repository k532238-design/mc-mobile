using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// v3.15.18 — 남은 규칙 항목 B·D.
    ///
    /// B — 빌런 공격 경로 관통 0피해 복원(RRG Piercing p.32:
    ///     "If an attack with the piercing keyword would deal no damage to the
    ///      attacked character, it does not discard tough status cards"):
    ///  1. 관통 빌런 공격을 그루트 성장 카운터(DealDamage 내부 방지)로 전부 막으면
    ///     벗겼던 강인함이 되돌아온다.
    ///  2. 같은 공격이 실제로 피해를 주면 강인함은 벗겨진 채로 남는다(복원 과잉 방지).
    ///
    /// D — 선 플레이어 토큰을 라운드 종료 효과보다 먼저 이동
    ///     (RRG Villain Phase 5단계 → 6단계, Round Overview 9단계 → 10단계):
    ///  3. 영광의 불꽃(17015) 대상이 Active 가 아닌 플레이어의 캐릭터여도 피해를 받는다
    ///     (소유자 상대 판정 — 전에는 Active 상대라 통째로 빠졌다).
    ///  4. 아이스-테로이드 M(39059, "토큰이 넘어간 뒤 … 선 플레이어가 … 자신과 교전")은
    ///     새 선 플레이어와 교전하는 하수인을 놓는다.
    ///
    /// 등록: Program.cs 의 실행 목록에 V31518VillainPiercingToken(ui); 한 줄 추가 필요
    /// (이 파일은 아직 등록되지 않았다).
    /// </summary>
    public static partial class Program
    {
        private static void V31518VillainPiercingToken(StubUi ui)
        {
            Game g;

            // 방어 선택은 '그냥 맞기'(none), 취소 가능한 창은 넘어간다.
            Func<ChoicePrompt, int> takeHit = p =>
            {
                int none = p.IndexOfTag("none");
                if (none >= 0) return none;
                return p.Cancelable ? -1 : 0;
            };

            // ══════════════════════════════════════════ B1. 내부 방지로 0피해 → 강인함 복원
            Section("v3.15.18 B — 빌런 관통 공격, 성장 카운터로 0피해면 강인함 복원");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "groot");
            g.Form = Form.Hero;
            ui.Chooser = takeHit;
            Card piercing = g.NewCard("32028");   // 멈출 수 없는 힘 — 장착된 적의 공격은 관통
            piercing.Host = g.Villain;
            g.Villain.Attachments.Add(piercing);
            Check(g.AttackHasPiercing(g.Villain), "B1 준비 — 빌런 공격에 관통");
            g.AddStatus(g.Identity, Status.Tough, "강인함");
            g.Identity.Counters = 5;              // 성장 카운터 — 피해 1점당 1개로 방지
            int hpBefore = g.Identity.Damage;
            g.AttackPlayer(3, false, false, "라이노", true, g.Villain);
            Check(g.Identity.Damage == hpBefore, "B1 — 성장 카운터로 피해 0", g.Identity.Damage.ToString());
            Check(g.Identity.Tough, "B1 — 0피해 관통 공격은 강인함을 버리지 않는다(복원)");

            // ══════════════════════════════════════════ B2. 실제 피해 → 강인함 벗겨진 채 유지
            Section("v3.15.18 B — 빌런 관통 공격이 피해를 주면 강인함은 벗겨진다");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "groot");
            g.Form = Form.Hero;
            ui.Chooser = takeHit;
            piercing = g.NewCard("32028");
            piercing.Host = g.Villain;
            g.Villain.Attachments.Add(piercing);
            g.AddStatus(g.Identity, Status.Tough, "강인함");
            g.Identity.Counters = 0;              // 내부 방지 없음
            hpBefore = g.Identity.Damage;
            g.AttackPlayer(3, false, false, "라이노", true, g.Villain);
            Check(g.Identity.Damage == hpBefore + 3, "B2 — 관통 피해 3이 그대로 들어간다",
                g.Identity.Damage.ToString());
            Check(!g.Identity.Tough, "B2 — 피해를 준 관통 공격은 강인함을 버린다(복원 없음)");

            // ══════════════════════════════════════════ D1. 불꽃 — Active 아닌 소유자도 피해
            Section("v3.15.18 D — 영광의 불꽃은 소유자 상대 판정");
            g = NewDuo(ui);                       // 라이노 / 스파이더맨 + 캡틴 마블
            ui.Chooser = DefaultDuoChoice;
            g.FirstPlayerIndex = 0;
            g.ActiveIndex = 1;                    // 페이즈 끝 Active 는 2P, 불꽃 대상은 1P 캐릭터
            g.Players[0].Identity.Damage = 0;
            g.Players[1].Identity.Damage = 0;
            g.Wave3FlameTargets.Add(g.Players[0].Identity);
            g.EndOfVillainPhase();
            Check(g.Players[0].Identity.Damage == 1,
                "D1 — Active 가 아닌 플레이어의 가디언 캐릭터도 불꽃 피해 1",
                g.Players[0].Identity.Damage.ToString());
            Check(g.FirstPlayerIndex == 1, "D1 — 토큰은 다음 플레이어에게 넘어간다",
                g.FirstPlayerIndex.ToString());
            Check(g.ActiveIndex == 1, "D1 — 다음 라운드 첫 턴 Active 는 새 선 플레이어",
                g.ActiveIndex.ToString());

            // ══════════════════════════════════════════ D2. 아이스-테로이드 — 새 선 플레이어와 교전
            Section("v3.15.18 D — 아이스-테로이드 M은 토큰 이동 뒤 새 선 플레이어 기준");
            var setup = new GameSetup("mojo", Difficulty.Normal, "sci_fi", "spider-man")
            { PlayerCount = 2, HeroKey2 = "captain-marvel" };
            g = new Game(ui, 4242);
            ui.Chooser = DefaultDuoChoice;
            g.NewGame(setup);
            g.FirstPlayerIndex = 0;
            g.ActiveIndex = 0;
            if (!g.SideSchemes.Any(s => s.Def.Code == "39059"))
                g.PutSideScheme(g.NewCard("39059"), "테스트");
            var minionsBefore = new List<Card>(g.Minions);
            g.EndOfVillainPhase();
            Card summoned = g.Minions.FirstOrDefault(m => !minionsBefore.Contains(m));
            Check(g.FirstPlayerIndex == 1, "D2 — 토큰이 먼저 넘어간다", g.FirstPlayerIndex.ToString());
            Check(summoned != null, "D2 — 라운드 끝에 하수인이 놓인다");
            Check(summoned != null && summoned.EngagedWith == g.Players[1],
                "D2 — 하수인은 새 선 플레이어(2P)와 교전한다",
                summoned == null || summoned.EngagedWith == null ? "없음" : summoned.EngagedWith.Label);
        }
    }
}
