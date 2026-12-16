using System;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// Wave 10 구간 C — 시빌 워 저항군 리더부 + PvP 공용(56137~56214).
    /// 실행은 사용자 몫(빌드/테스트 미실행 규칙) — 등록·수치·셋업·핵심 헬퍼만 확인한다.
    /// Program 등록: V31629Wave103(ui); 한 줄 추가 필요(중앙 병합 담당).
    /// 전제: tools/wave10_56c_fragment.json이 cards.json에 병합되고
    /// Wave103.cs 머리말의 공용 훅이 연결된 상태.
    /// </summary>
    public static partial class Program
    {
        private static void V31629Wave103(StubUi ui)
        {
            Section("Wave 10 구간 C — 시빌 워 저항군 리더부 + PvP 공용");

            // 87면 등록(56137~56214 + a/b 연결면 9장)
            string[] must =
            {
                "56137", "56138", "56139", "56140", "56141a", "56141b", "56142a", "56142b",
                "56143", "56144", "56145", "56146", "56147", "56148", "56149", "56150",
                "56151", "56152", "56153", "56154", "56155", "56156", "56157", "56158",
                "56159", "56160", "56161", "56162", "56163", "56164", "56165", "56166",
                "56167", "56168", "56169", "56170", "56171", "56172a", "56172b", "56173a",
                "56173b", "56174", "56175", "56176", "56177", "56178", "56179", "56180",
                "56181", "56182", "56183", "56184", "56185", "56186", "56187", "56188",
                "56189", "56190", "56191", "56192", "56193", "56194", "56195", "56196",
                "56197", "56198", "56199a", "56199b", "56200a", "56200b", "56201a", "56201b",
                "56202a", "56202b", "56203", "56204", "56205", "56206a", "56206b",
                "56207", "56208", "56209", "56210", "56211", "56212", "56213", "56214",
            };
            int missing = must.Count(c => !CardDatabase.All.ContainsKey(c));
            Check(missing == 0 && must.Length == 87, "저항군 리더부+PvP 87면 등록", "없는 코드 " + missing);

            // 리더·메인 음모 수치(MarvelCDB·이미지 대조)
            Check(CardDatabase.Get("56137").Sch == 1 && CardDatabase.Get("56137").Atk == 2 &&
                  CardDatabase.Get("56137").Hp == 14, "캡틴 아메리카 (I) 암약1·공격2·HP14");
            Check(CardDatabase.Get("56140").Atk == 3 && CardDatabase.Get("56140").Hp == 22,
                "캡틴 아메리카 (IV) 공격3·HP22");
            Check(CardDatabase.Get("56168").Hp == 13 && CardDatabase.Get("56171").Hp == 21,
                "스파이더우먼 (I) HP13 · (IV) HP21");
            Check(CardDatabase.Get("56141b").Threat == 7 && CardDatabase.Get("56142b").Threat == 9 &&
                  CardDatabase.Get("56141b").Esc == 1, "메인 음모 목표 위협 7/9·에스컬레이션1");
            Check(CardDatabase.Get("56149").BaseThreat == 3 && CardDatabase.Get("56206a").BaseThreat == 4,
                "불굴의 결의 시작 위협 3[per_hero] · 편 가르기 4[per_hero]");
            Check(CardDatabase.Get("56191").Hp == 4, "저항군 투사 장착 체력 +4 데이터");
            Check(CardDatabase.Get("56210").Res.Count(r => r == "wild") == 2 &&
                  CardDatabase.Get("56207").Cost == 0, "국민 영웅 [wild][wild] · 아니, 네가 비켜! 비용0");
            Check(CardDatabase.Get("56143").Ko == "캡의 방패" &&
                  CardDatabase.Get("56206b").Ko == "이젠 사적인 일이야" &&
                  CardDatabase.Get("56201b").Ko == "게릴라전 (2B)", "확정 한글명");

            // 캡틴 아메리카 셋업: 방패 장착+강인함, 리더 부가 음모 공개, 플레이어 카드 따로 빼 둠
            Game g = NewSetup(ui, "captain_america_leader", Difficulty.Normal, "new_avengers", "spider-man");
            ui.Chooser = p => 0;
            Check(g.Villain != null && g.Villain.Def.Code == "56137", "캡틴 아메리카 (I) 시작");
            Check(g.W103CapShieldHost == g.Villain, "셋업: 캡의 방패 장착");
            Check(g.Villain.Tough, "셋업: 방패 장착 강제 반응으로 강인함");
            Check(g.SideSchemes.Any(s => s.Def.Code == "56149"), "셋업(협동): 불굴의 결의 공개");
            Check(g.W103SetAsidePlayerCards.Count == 4, "리더 플레이어 카드 4장 따로 빼 둠");

            // 캡의 방패: 보복 1 · 관통 상실 · 기본 공격 피해 뒤 공격자에게 이동
            Check(g.W103RetaliateBonus(g.Villain) == 1, "캡의 방패 보복 1");
            Check(g.W103AttackLosesPiercing(g.Villain), "캡의 방패: 공격 관통 상실");
            g.W103AfterBasicAttack(g.Identity, g.Villain, 2);
            Check(g.W103CapShieldHost == g.Identity, "캡의 방패: 피해 준 히어로에게 이동");
            g.W103AttachCapShield(g.Villain, "테스트");
            Check(g.W103CapShieldHost == g.Villain, "캡의 방패: 캡틴 아메리카에게 재장착");

            // 리더 II 공개될 때: 조우 카드 나눠주기 + 이번 단계 피해 면역
            int facedownBefore = g.Active.FacedownEncounters.Count;
            g.W103LeaderRevealed(g.NewCard("56138"));
            Check(g.Active.FacedownEncounters.Count == facedownBefore + 1, "리더 II: 조우 카드 1장 나눠줌");
            Check(g.W103DamageImmune(g.Villain), "리더 II: 이번 단계 피해 면역");
            g.W103EndOfPhase();
            Check(!g.W103DamageImmune(g.Villain), "단계 종료: 피해 면역 해제");

            // 스파이더우먼 셋업: 멋진 기교 장착, 자체 추진 활공 공개
            Game g2 = NewSetup(ui, "spider_woman_leader", Difficulty.Normal, "spider_man_modular", "spider-man");
            ui.Chooser = p => 0;
            Check(g2.Villain != null && g2.Villain.Def.Code == "56168", "스파이더우먼 (I) 시작");
            Check(g2.W103FinesseInPlay != null, "셋업: 멋진 기교 장착");
            Check(g2.SideSchemes.Any(s => s.Def.Code == "56179"), "셋업(협동): 자체 추진 활공 공개");

            // 기술 카운터: 배반 공개로 +1, 최대 3, 공격 개시로 전부 제거하며 공격력 +
            g2.W103OnTreacheryRevealed(g2.Active);
            Check(g2.W103SkillCounters == 1, "멋진 기교: 배반 공개로 기술 카운터 1개");
            g2.W103PlaceSkillCounters(5, "테스트");
            Check(g2.W103SkillCounters == 3, "멋진 기교: 기술 카운터 최대 3개");
            Check(g2.W103ReduceLeaderAttackDamage(g2.Villain, 5, true) == 2,
                "자체 추진 활공: 공격 피해 5 → 2");
            int bonus = g2.W103BeforeLeaderAttack(g2.Villain);
            Check(bonus == 3 && g2.W103SkillCounters == 0, "스파이더우먼 공격: 기술 카운터 3개 제거·공격력 +3");

            // 감염 면역: 기절 대신 버리고 강인함
            Card immunity = g2.NewCard("56175");
            immunity.Host = g2.Villain;
            g2.Villain.Attachments.Add(immunity);
            bool intercepted = g2.W103TryContaminantImmunity(g2.Villain, Status.Stunned);
            Check(intercepted && g2.Villain.Tough &&
                  !g2.Villain.Attachments.Any(a => a.Def.Code == "56175"),
                "감염 면역: 기절 대체·강인함");

            // 편 가르기: 공격 피해 상한 2, 격파 시 뒤집어 의무로
            Card choosing = g2.NewCard("56206a");
            g2.SideSchemes.Add(choosing);
            Check(g2.W103CapAttackDamage(g2.Villain, 5, true) == 2, "편 가르기: 공격 피해 상한 2");
            Check(g2.W103CapAttackDamage(g2.Villain, 5, false) == 5, "편 가르기: 비공격 피해는 그대로");
            g2.W103SideSchemeDefeated(choosing);
            Check(choosing.Def.Code == "56206b" && g2.Play.Contains(choosing),
                "편 가르기 격파: 뒤집어 이젠 사적인 일이야로 놓임");

            // 이젠 사적인 일이야: 제거하고 플레이어 카드 2장 손에 더하기
            int handBefore = g2.Hand.Count;
            g2.W103NowItsPersonal(choosing);
            Check(g2.Hand.Count == handBefore + 2 && g2.W103SetAsidePlayerCards.Count == 2,
                "이젠 사적인 일이야: 플레이어 카드 2장 손에 더함");

            // 편 가르기(56206a)는 영속이라 일반 격파 경로를 타지 않는다 —
            // 마지막 위협 제거(RemoveThreat)만으로 뒤집혀야 한다.
            Card choosing2 = g2.NewCard("56206a");
            g2.SideSchemes.Add(choosing2);
            choosing2.Threat = 1;
            g2.RemoveThreat(choosing2, 1, "테스트");
            Check(choosing2.Def.Code == "56206b" && !g2.SideSchemes.Contains(choosing2) &&
                  g2.Players.Any(p => p.Play.Contains(choosing2)),
                "편 가르기: 마지막 위협 제거로 뒤집힘(RemoveThreat 경로)");
        }
    }
}
