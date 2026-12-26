using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// v3.16.14 (Wave 9 구간 d) — 에이전트 오브 S.H.I.E.L.D.: 바론 제모 · 이사회 · 증거 · 캠페인.
    /// 실행은 사용자 몫(빌드/테스트 미실행 규칙) — 등록·수치·조합표·헬퍼 판정만 확인한다.
    /// Program 등록: V31614Wave94(ui); 한 줄 추가 필요(통합 단계).
    /// </summary>
    public static partial class Program
    {
        private static void V31614Wave94(StubUi ui)
        {
            Section("v3.16.14 — 에이전트 오브 S.H.I.E.L.D. 바론 제모·이사회·캠페인");

            string[] must =
            {
                "50165a", "50165b", "50166a", "50166b",
                "50167a", "50167b", "50168a", "50168b", "50169a", "50169b",
                "50170", "50171", "50172", "50173", "50174", "50175", "50176", "50177",
                "50178", "50179", "50180",
                "50181a", "50181b", "50182a", "50182b", "50183a", "50183b",
                "50184a", "50184b", "50184c",
                "50185", "50186", "50187", "50188", "50189", "50190", "50191", "50192", "50193",
            };
            int missing = must.Count(c => !CardDatabase.All.ContainsKey(c));
            Check(missing == 0, "바론 제모·이사회·증거 39면 등록", "없는 코드 " + missing);

            // 빌런 수치 — 체력은 인원수로 늘지 않는 고정값
            var zemoA1 = CardDatabase.Get("50165a");
            Check(zemoA1.Sch == 3 && zemoA1.Atk == 2 && zemoA1.Hp == 12, "바론 제모 A1 암약3·공격2·HP12");
            Check(CardDatabase.Get("50165b").Hp == 18, "바론 제모 A2 HP18");
            Check(CardDatabase.Get("50166a").Sch == 4 && CardDatabase.Get("50166a").Hp == 16, "바론 제모 B1 암약4·HP16");
            Check(CardDatabase.Get("50166b").Hp == 18 && CardDatabase.Get("50166b").Steady, "바론 제모 B2 HP18·침착");
            Check(zemoA1.Traits.Contains("Thunderbolt"), "바론 제모 썬더볼트 특성");
            Check(CardDatabase.Get("50165b").Traits.Contains("Unmasked"), "가면 벗음 특성");

            // 메인 음모
            Check(CardDatabase.Get("50167b").BaseThreat == 2 && CardDatabase.Get("50167b").Esc == 2,
                "제모의 조종 1B 시작 위협2·에스컬레이션2");
            Check(CardDatabase.Get("50169b").Esc == 2, "제모와의 결전 3B 에스컬레이션2");

            // 조우 카드 수치·키워드
            Check(CardDatabase.Get("50170").Atk == 2 && CardDatabase.Get("50170").Boost == 2, "바론 제모의 검 공격+2·부스트2");
            Check(CardDatabase.Get("50172").Quickstrike && CardDatabase.Get("50172").Qty == 2, "S.H.I.E.L.D. 요원 신속·2장");
            Check(CardDatabase.Get("50173").HinderPerHero == 1, "분열된 충성 방해 1[per_hero]");
            Check(CardDatabase.Get("50174").HinderPerHero == 1, "지원 기반 약화 방해 1[per_hero]");
            Check(CardDatabase.Get("50178").PatrolKeyword && CardDatabase.Get("50178").Qty == 3, "S.H.I.E.L.D. 병사 순찰·3장");
            Check(CardDatabase.Get("50181b").Atk == 1 && CardDatabase.Get("50181b").Permanent, "의료 책임자의 조력자 공격+1·영속");
            Check(CardDatabase.Get("50182b").Sch == 1 && CardDatabase.Get("50183b").Atk == 1, "감시 암약+1·전술 공격+1");
            Check(CardDatabase.Get("50184a").Incite == 1 && CardDatabase.Get("50184b").Incite == 1 &&
                  CardDatabase.Get("50184c").Incite == 1, "A.I.M. 방해 3종 선동 1");
            Check(CardDatabase.Get("50181a").Ko == "최고 의료 책임자", "최고 의료 책임자 명칭");
            Check(CardDatabase.Get("50184a").Ko == "A.I.M. 방해 (에너지)" &&
                  CardDatabase.Get("50184b").Ko == "A.I.M. 방해 (정신)" &&
                  CardDatabase.Get("50184c").Ko == "A.I.M. 방해 (육체)", "A.I.M. 방해 자원 괄호 명칭");

            // 고발 조합표 — 27개 조합이 중복 없이 이사 3명에게 9개씩 나뉜다
            var counts = new Dictionary<string, int>();
            int empty = 0;
            foreach (string means in Game.W94EvidenceMeans)
            foreach (string motive in Game.W94EvidenceMotive)
            foreach (string opp in Game.W94EvidenceOpportunity)
            {
                string board = Game.W94AccusedBoard(means, motive, opp);
                if (string.IsNullOrEmpty(board)) empty++;
                else counts[board] = counts.TryGetValue(board, out int n) ? n + 1 : 1;
            }
            Check(empty == 0 && counts.Count == 3 && counts.Values.All(v => v == 9),
                "고발 조합표 27조합 = 이사별 9개씩", string.Join(",", counts.Select(kv => kv.Key + ":" + kv.Value)));

            // 증거 준비 — A.I.M. 3장(종류별 1장) + S.H.I.E.L.D. 6장, 겹침 없음
            Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            ui.Chooser = p => 0;
            var aim = new List<string>();
            var shield = new List<string>();
            g.W94PrepareEvidence(aim, shield);
            Check(aim.Count == 3 && shield.Count == 6 && aim.Intersect(shield).Count() == 0 &&
                  aim.Count(c => Game.W94EvidenceMeans.Contains(c)) == 1 &&
                  aim.Count(c => Game.W94EvidenceMotive.Contains(c)) == 1 &&
                  aim.Count(c => Game.W94EvidenceOpportunity.Contains(c)) == 1,
                "증거 준비: A.I.M. 종류별 1장 + S.H.I.E.L.D. 6장");

            // 이사 배치·비밀 카운터·뒤집힘
            g.W94SetupBoard(new Dictionary<string, int>
            {
                { "50181a", 2 }, { "50182a", 0 }, { "50183a", 3 }
            }, new List<string>());
            Check(g.W94BoardEnvironments().Count == 3, "이사 환경 3장 플레이");
            Card medical = g.W94BoardCards.First(c => c.Def.Code == "50181a");
            g.W94PlaceSecretCounters(medical, 2, "테스트");
            Check(medical.Def.Code == "50181b" && g.Villain.Attachments.Contains(medical),
                "비밀 카운터 4개 — 장착 면으로 뒤집혀 빌런에게 장착");
            Check(g.W94BoardAttachments().Count == 1, "이사 장착물 1장");
            int removed = g.W94RemoveSecretCountersFromEnvironments(2, "테스트");
            Check(removed == 2, "이사 환경에서 비밀 카운터 2개 제거", removed.ToString());

            // 캠페인 슬롯 복제·구형식 마이그레이션
            var camp = new AoSCampaign { Stage = 2, Scenario1Count = 5 };
            camp.BoardCounters["50181a"] = 3;
            camp.DeckCards.Add("50185");
            camp.MigrateLegacy("spider-man");
            Check(camp.PlayerDeckCards["spider-man"].Contains("50185"), "구형식 덱 카드 → 슬롯 주인 기록으로 이전");
            AoSCampaign clone = camp.Clone();
            clone.BoardCounters["50181a"] = 0;
            Check(camp.BoardCounters["50181a"] == 3, "캠페인 슬롯 복제는 원본과 분리");

            // 시나리오 구성 전수조사 구간11 — 캠페인 제모 추가 구성 장수.
            // 어댑토이드 하수인 50113은 각 복사본 4장, 생존 문스톤의 중력 끌어당기기
            // 세트는 6장(50141·50142 각 2장), 졸트 50133은 본인 1장만(빌런 세트 제외).
            Game g2 = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            var camp2 = new AoSCampaign();
            camp2.SurvivingThunderbolts.AddRange(new[] { "50139", "50133" });
            int added = g2.W94AddCampaignZemoExtras(camp2);
            Check(added == 11, "캠페인 제모 추가 구성 11장(어댑토이드 4+문스톤 세트 6+졸트 1)",
                added.ToString());
            Check(g2.EncounterDeck.Count(c => c.Def.Code == "50113") == 4,
                "어댑토이드 하수인 4장 모두 조우 덱에");
            Check(g2.EncounterDeck.Count(c => c.Def.Code == "50141") == 2 &&
                  g2.EncounterDeck.Count(c => c.Def.Code == "50142") == 2,
                "생존 썬더볼트 세트 중복 장수 유지");
            Check(g2.EncounterDeck.Count(c => c.Def.Code == "50133") == 1 &&
                  !g2.EncounterDeck.Any(c => c.Def.Code == "50134"),
                "졸트는 1장만, 썬더볼츠 빌런 세트는 제외");
            Check(g2.W94AddCampaignZemoExtras(camp2) == 0,
                "캠페인 제모 추가 구성 재호출 멱등");
        }
    }
}
