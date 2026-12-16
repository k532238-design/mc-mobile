using System;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// Wave 10 구간 D — 신서조이드 스맥다운(코드 57, 쉬헐크·비전 리더).
    /// 실행은 사용자 몫(빌드/테스트 미실행 규칙) — 등록·수치·셋업·핵심 헬퍼만 확인한다.
    /// Program 등록: V31629Wave104(ui); 한 줄 추가 필요(중앙 병합 담당).
    /// 전제: tools/wave10_57_fragment.json이 cards.json에 병합되고
    ///       Wave104.cs 상단 공유 훅이 연결된 상태.
    /// </summary>
    public static partial class Program
    {
        private static void V31629Wave104(StubUi ui)
        {
            Section("Wave 10 구간 D — 신서조이드 스맥다운 (코드 57)");

            // 88면 등록(57001~57081 + 양면 뒷면 7장)
            string[] must =
            {
                "57001", "57002", "57003", "57004", "57005a", "57005b", "57006a", "57006b",
                "57007", "57008", "57009", "57010", "57011", "57012", "57013", "57014",
                "57015", "57016", "57017", "57018", "57019", "57020", "57021", "57022",
                "57023", "57024", "57025", "57026", "57027", "57028", "57029", "57030",
                "57031", "57032", "57033", "57034", "57035", "57036", "57037", "57038",
                "57039a", "57039b",
                "57040", "57041", "57042", "57043", "57044a", "57044b", "57045a", "57045b",
                "57046a", "57046b", "57047", "57048", "57049", "57050", "57051", "57052",
                "57053", "57054", "57055", "57056", "57057", "57058", "57059", "57060",
                "57061", "57062", "57063", "57064", "57065", "57066", "57067", "57068",
                "57069", "57070", "57071", "57072", "57073", "57074", "57075", "57076",
                "57077", "57078", "57079", "57080", "57081a", "57081b",
            };
            int missing = must.Count(c => !CardDatabase.All.ContainsKey(c));
            Check(missing == 0 && must.Length == 88, "신서조이드 스맥다운 88면 등록", "없는 코드 " + missing);

            // 리더·메인 음모 수치(이미지 대조)
            Check(CardDatabase.Get("57001").Sch == 1 && CardDatabase.Get("57001").Atk == 2 &&
                  CardDatabase.Get("57001").Hp == 16, "쉬헐크 (I) 암약1·공격2·HP16[per_hero]");
            Check(CardDatabase.Get("57004").Sch == 2 && CardDatabase.Get("57004").Hp == 24,
                "쉬헐크 (IV) 암약2·HP24[per_hero]");
            Check(CardDatabase.Get("57040").Atk == 1 && CardDatabase.Get("57040").Hp == 14,
                "비전 (I) 공격1·HP14[per_hero]");
            Check(CardDatabase.Get("57043").Sch == 2 && CardDatabase.Get("57043").Hp == 22,
                "비전 (IV) 암약2·HP22[per_hero]");
            Check(CardDatabase.Get("57005b").Threat == 7 && CardDatabase.Get("57005b").Esc == 1,
                "법 집행 목표 위협7[per_hero]·에스컬레이션1");
            Check(CardDatabase.Get("57045b").Threat == 9, "월권 폭로 목표 위협9[per_hero]");
            Check(CardDatabase.Get("57012").BaseThreat == 3 && CardDatabase.Get("57054").BaseThreat == 3 &&
                  CardDatabase.Get("57039a").BaseThreat == 4,
                "리더 부가 음모 시작 위협 3[per_hero]·편 가르기 4[per_hero]");
            Check(CardDatabase.Get("57007").Atk == 2 && CardDatabase.Get("57046a").Atk == 1 &&
                  CardDatabase.Get("57046b").Sch == 1,
                "초인적 힘 공격+2 · 밀집 공격+1 · 비실체 암약+1");
            Check(CardDatabase.Get("57036").Ko == "정당한 대의" &&
                  CardDatabase.Get("57078").Ko == "정당한 대의" &&
                  CardDatabase.Get("57039a").Ko == "편 가르기",
                "표준 PVP 확정명(정당한 대의·편 가르기)");

            // 쉬헐크 셋업: 초인적 힘 장착 + 법률 실무 공개 + 플레이어 카드 따로 빼 둠
            Game g = NewSetup(ui, "she_hulk_leader", Difficulty.Normal, "shield_ops", "spider-man");
            ui.Chooser = p => 0;
            Check(g.Villain != null && g.Villain.Def.Code == "57001", "쉬헐크 (I) 시작");
            Check(g.Villain.Attachments.Any(a => a.Def.Code == "57007"), "셋업: 초인적 힘 장착");
            Check(g.SideSchemes.Any(s => s.Def.Code == "57012"), "셋업: 법률 실무 공개");
            Check(g.W104SetAsidePlayerCards.Count == 4, "리더 플레이어 카드 4장 따로 빼 둠");
            Check(g.W104AttackOverkill(g.Villain), "초인적 힘: 쉬헐크 공격 압살");

            // 형태 전환 강제 반응: 일상→히어로 피해 1
            int identityDamage = g.Identity.Damage;
            g.W104AfterFormChange(g.Active, true);
            Check(g.Identity.Damage == identityDamage + 1, "쉬헐크 강제 반응: 전환 시 피해 1");

            // 법률 실무: 히어로/동료 저지로 위협 제거 차단
            Card legal = g.SideSchemes.First(s => s.Def.Code == "57012");
            Check(g.W104ThreatRemovalBlocked(legal, ThreatRemovalSource.HeroThwart),
                "법률 실무: 히어로 저지 차단");
            Check(!g.W104ThreatRemovalBlocked(legal, ThreatRemovalSource.Direct),
                "법률 실무: 카드 효과 제거는 허용");

            // 편 가르기: 적 리더 공격 피해 상한 2
            Card sides = g.NewCard("57039a");
            g.SideSchemes.Add(sides);
            Check(g.W104CapAttackDamage(g.Villain, 5, true) == 2, "편 가르기: 공격 피해 상한 2");
            Check(g.W104CapAttackDamage(g.Villain, 5, false) == 5, "편 가르기: 비공격 피해는 그대로");
            g.SideSchemes.Remove(sides);

            // 비전 셋업: 밀집 면 장착 + 통과하기 공개
            Game g2 = NewSetup(ui, "vision_leader", Difficulty.Normal, "young_avengers", "spider-man");
            ui.Chooser = p => 0;
            Check(g2.Villain != null && g2.Villain.Def.Code == "57040", "비전 (I) 시작");
            Check(g2.W104IsDense, "셋업: 질량 형태 밀집 면");
            Check(g2.SideSchemes.Any(s => s.Def.Code == "57054"), "셋업: 통과하기 공개");
            Check(g2.W104SetAsidePlayerCards.Count == 4, "비전 리더 플레이어 카드 4장 따로 빼 둠");

            // 빌런 단계 1단계 뒤 질량 형태 뒤집기 → 비실체 피해 -1
            g2.W104AfterVillainPhaseStep1();
            Check(g2.W104IsIntangible, "비전 강제 반응: 질량 형태 비실체로 뒤집힘");
            Check(g2.W104ReduceDamage(g2.Villain, 3) == 2, "비실체: 받는 피해 -1");

            // 밀도 제어: 공격 활성화면 밀집으로 뒤집고 버리기
            Card control = g2.NewCard("57050");
            control.Host = g2.Villain;
            g2.Villain.Attachments.Add(control);
            g2.W104BeforeVisionActivation(true);
            Check(g2.W104IsDense && !g2.Villain.Attachments.Contains(control),
                "밀도 제어: 공격 시 밀집으로 뒤집고 버림");

            // 리더 II 공개될 때: 조우 카드 나눠주기 + 이번 단계 피해 면역
            int facedown = g2.Active.FacedownEncounters.Count;
            Card stageII = g2.NewCard("57041");
            g2.W104LeaderRevealed(stageII);
            Check(g2.Active.FacedownEncounters.Count == facedown + 1 &&
                  g2.W104DamageImmune(g2.Villain),
                "비전 (II) 공개: 조우 카드 + 피해 면역");
            g2.W104EndOfPhase();
            Check(!g2.W104DamageImmune(g2.Villain), "단계 종료: 피해 면역 해제");
        }
    }
}
