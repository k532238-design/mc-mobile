using System;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// Wave 10 구간 B — 시빌 워 등록 찬성파 리더부(아이언맨·캡틴 마블 리더, 등록 찬성파 모듈러).
    /// 실행은 사용자 몫(빌드/테스트 미실행 규칙) — 등록·수치·셋업·핵심 헬퍼만 확인한다.
    /// Program 등록: V31629Wave102(ui); 한 줄 추가 필요(중앙 병합 담당).
    /// 전제: tools/wave10_56b_fragment.json이 cards.json에 병합된 상태.
    /// </summary>
    public static partial class Program
    {
        private static void V31629Wave102(StubUi ui)
        {
            Section("Wave 10 구간 B — 등록 찬성파 리더부");

            // 87면 등록(56059~56136 78코드 + 양면 9면)
            string[] must =
            {
                "56059", "56060", "56061", "56062", "56063a", "56063b", "56064a", "56064b",
                "56065", "56066", "56067", "56068", "56069", "56070", "56071", "56072",
                "56073", "56074", "56075", "56076", "56077", "56078", "56079", "56080",
                "56081", "56082", "56083", "56084", "56085", "56086", "56087", "56088",
                "56089", "56090", "56091", "56092", "56093", "56094", "56095", "56096a",
                "56096b", "56097a", "56097b", "56098", "56099", "56100", "56101", "56102",
                "56103", "56104", "56105", "56106", "56107", "56108", "56109", "56110",
                "56111", "56112", "56113", "56114", "56115", "56116", "56117", "56118",
                "56119", "56120", "56121a", "56121b", "56122a", "56122b", "56123a", "56123b",
                "56124a", "56124b", "56125", "56126", "56127", "56128a", "56128b", "56129",
                "56130", "56131", "56132", "56133", "56134", "56135", "56136",
            };
            int missing = must.Count(c => !CardDatabase.All.ContainsKey(c));
            Check(missing == 0 && must.Length == 87, "등록 찬성파 리더부 87면 등록", "없는 코드 " + missing);

            // 리더 수치(실물 이미지 대조)
            Check(CardDatabase.Get("56059").Sch == 1 && CardDatabase.Get("56059").Atk == 1 &&
                  CardDatabase.Get("56059").Hp == 12, "아이언맨 (I) 암약1·공격1·HP12");
            Check(CardDatabase.Get("56062").Atk == 3 && CardDatabase.Get("56062").Hp == 20,
                "아이언맨 (IV) 공격3·HP20");
            Check(CardDatabase.Get("56092").Sch == 1 && CardDatabase.Get("56092").Atk == 2 &&
                  CardDatabase.Get("56092").Hp == 14, "캡틴 마블 (I) 암약1·공격2·HP14");
            Check(CardDatabase.Get("56095").Sch == 2 && CardDatabase.Get("56095").Atk == 3 &&
                  CardDatabase.Get("56095").Hp == 22, "캡틴 마블 (IV) 암약2·공격3·HP22");

            // 메인 음모 변형 수치: 1B 목표7·2B 목표9·에스컬레이션1
            Check(CardDatabase.Get("56063b").Threat == 7 && CardDatabase.Get("56063b").Esc == 1,
                "지원 차단 (1B) 목표7·에스컬레이션1");
            Check(CardDatabase.Get("56064b").Threat == 9, "네거티브 존 감옥 (2B) 목표9");
            Check(CardDatabase.Get("56124b").Threat == 9, "돌이킬 수 없다 (2B) 목표9");

            // 확정 명칭
            Check(CardDatabase.Get("56128a").Ko == "편 가르기" &&
                  CardDatabase.Get("56128b").Ko == "이젠 사적인 일이야", "편 가르기 양면 명칭");
            Check(CardDatabase.Get("56064a").Ko == "등록 찬성파 전술 (2A)" &&
                  CardDatabase.Get("56063a").Ko == "초인 등록법 (1A)",
                "등록 찬성파 전술·초인 등록법 명칭");

            // 아이언맨 셋업: 리더 (I), 스타크 타워 공개, 장착물 1장, 리더 플레이어 카드 따로 빼 둠
            Game g = NewSetup(ui, "iron_man_leader", Difficulty.Normal, "mighty_avengers", "spider-man");
            ui.Chooser = p => 0;
            Check(g.Villain != null && g.Villain.Def.Code == "56059", "아이언맨 리더 (I) 시작");
            Check(g.SideSchemes.Any(s => s.Def.Code == "56072"), "스타크 타워 공개(협동 모드)");
            Check(g.Villain.Attachments.Count >= 1, "아이언맨 장착물 셋업 장착");
            Check(g.W102SetAsidePlayerCards.Count == 4, "아이언맨 리더 플레이어 카드 4장 따로 빼 둠");
            Check(g.W102OwnLeader == null, "협동 모드 아군 리더 없음");

            // 캡틴 마블 셋업: 알파 플라이트 스테이션 공개 + 에너지 채널 장착
            Game g2 = NewSetup(ui, "captain_marvel_leader", Difficulty.Normal, "cape_killer", "spider-man");
            ui.Chooser = p => 0;
            Check(g2.Villain != null && g2.Villain.Def.Code == "56092", "캡틴 마블 리더 (I) 시작");
            Check(g2.SideSchemes.Any(s => s.Def.Code == "56104"), "알파 플라이트 스테이션 공개(협동 모드)");
            Check(g2.Villain.Attachments.Any(a => a.Def.Code == "56098"), "에너지 채널 장착");
            Check(g2.W102SetAsidePlayerCards.Count == 4, "캡틴 마블 리더 플레이어 카드 4장 따로 빼 둠");

            // 에너지 카운터 반격: 4개째에서 캡틴 마블이 공격한다(공격 해결 후 카운터 초기화)
            Card channel = g2.Villain.Attachments.First(a => a.Def.Code == "56098");
            channel.Counters = 3;
            g2.W102PlaceEnergyCounters(1, "테스트", g2.Identity);
            Check(channel.Counters == 0, "에너지 카운터 4개 반격 후 초기화");

            // 편 가르기: 마지막 위협 제거 뒤 이젠 사적인 일이야로 뒤집힌다
            Game g3 = NewSetup(ui, "iron_man_leader", Difficulty.Normal, "mighty_avengers", "spider-man");
            ui.Chooser = p => 0;
            Card pick = new Card(CardDatabase.Get("56128a"));
            g3.SideSchemes.Add(pick);
            pick.Threat = 1;
            g3.RemoveThreat(pick, 1, "테스트");
            Check(!g3.SideSchemes.Contains(pick) && pick.Def.Code == "56128b" &&
                  g3.Players.Any(p => p.Play.Contains(pick)),
                "편 가르기 뒤집혀 이젠 사적인 일이야");

            // 미등록 초인 의무: 플레이 영역에 남고 [[미등록]] 판정
            Card obl = new Card(CardDatabase.Get("56106"));
            g3.Active.Play.Add(obl);
            Check(g3.W102IsUnregistered(g3.Active), "미등록 초인 의무로 [[미등록]]");

            // 마크 V 아머 피해 흡수
            g3.Villain.Attachments.RemoveAll(a => a.Def.Code == "56069"); // 셋업 장착분 제거
            Card armor = new Card(CardDatabase.Get("56069"));
            armor.Counters = 5;
            g3.Villain.Attachments.Add(armor);
            int adjusted = g3.W102AdjustEnemyDamage(g3.Villain, 3, false);
            Check(adjusted == 0 && !g3.Villain.Attachments.Contains(armor) &&
                  g3.EncounterDiscard.Contains(armor),
                "마크 V 아머가 피해 3 흡수(누적 5+3, 버림)");

            // 행정 명령(56085) 배반: 공개되면 각 음모에 위협 2
            int threatBefore = g3.Threat;
            g3.W102Treachery(new Card(CardDatabase.Get("56085")));
            Check(g3.Threat == threatBefore + 2, "행정 명령 메인 음모 위협 2");

            // 리더 격파/승리 경로: I 격파 → II 공개(이번 단계 피해 불가) →
            // 단계 종료 뒤 II 격파 = 승리. (감사 격파 경로는 단계를 넘기지 않아
            // 면역에 막히는 것이 원작대로다 — 단계 전환이 필요하다.)
            Game g4 = NewSetup(ui, "iron_man_leader", Difficulty.Normal, "mighty_avengers", "spider-man");
            ui.Chooser = p => 0;
            g4.DealDamage(g4.Villain, 99, false, "테스트");
            Check(g4.Villain != null && g4.Villain.Def.Code == "56060" && !g4.GameEnded,
                "아이언맨 (I) 격파 → (II) 공개");
            Check(g4.DealDamage(g4.Villain, 99, false, "테스트") == 0 &&
                  g4.Villain.Damage == 0 && !g4.GameEnded,
                "아이언맨 (II) 공개된 단계에는 피해 불가");
            g4.W102EndOfPhase();
            g4.DealDamage(g4.Villain, 99, false, "테스트");
            Check(g4.GameEnded && g4.PlayerWon, "단계 종료 뒤 아이언맨 (II) 격파 = 승리");
        }
    }
}
