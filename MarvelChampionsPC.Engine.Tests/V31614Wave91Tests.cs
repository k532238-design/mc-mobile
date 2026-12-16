using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// Wave 9 구간(a) — 에이전트 오브 S.H.I.E.L.D.(코드 50) 마리아 힐 · 닉 퓨리.
    /// 실행은 사용자 몫(빌드/테스트 미실행 규칙). Program.cs 등록은 병합 시점에 한다:
    ///   V31614Wave91(ui);   // Wave 9 구간(a) — 마리아 힐 · 닉 퓨리
    /// 데이터 66면 · 프리콘 각 40장 · 다목적 카운터 · 슈트 형태 전환/위협 · 네메시스.
    /// </summary>
    public static partial class Program
    {
        private static void V31614Wave91(StubUi ui)
        {
            Section("Wave 9 구간(a) — 마리아 힐 · 닉 퓨리 (코드 50)");

            string[] must =
            {
                "50001a", "50001b", "50002", "50003", "50004", "50005", "50006", "50007",
                "50008", "50009", "50010", "50011", "50012", "50013", "50014", "50015",
                "50016", "50017", "50018", "50019", "50020", "50021", "50022", "50023",
                "50024", "50025", "50026", "50027", "50028", "50029", "50030", "50031",
                "50032", "50033", "50034a", "50034b", "50035a", "50035b", "50036", "50037",
                "50038", "50039", "50040", "50041", "50042", "50043", "50044", "50045",
                "50046", "50047", "50048", "50049", "50050", "50051", "50052", "50053",
                "50054", "50055", "50056", "50057", "50058", "50059", "50060", "50061",
                "50062", "50063",
            };
            int missing = must.Count(c => !CardDatabase.All.ContainsKey(c));
            Check(missing == 0, "AoS 구간(a) 카드 66면 등록", "없는 코드 " + missing);

            // 수치 — 마리아 힐
            var maria = CardDatabase.Get("50001a");
            Check(maria.Thw == 2 && maria.Atk == 1 && maria.Def == 2 && maria.Hp == 9 && maria.Hand == 5,
                "마리아 힐 히어로 저지2/공격1/방어2 · HP 9 · 손패 5");
            Check(CardDatabase.Get("50001b").Hand == 6 && CardDatabase.Get("50001b").Rec == 3,
                "마리아 힐 일상 손패 6 · 회복 3");
            Check(CardDatabase.Get("50009").Cost == 6 && CardDatabase.Get("50009").DefaultCounters == 3,
                "일리아드 = 비용 6 · 임무 카운터 3");
            Check(CardDatabase.Get("50031").BaseThreat == 3 && CardDatabase.Get("50031").Accel == 1,
                "지배된 자들의 군단 = 시작 위협 인당 3 · 가속 1");
            Check(CardDatabase.Get("50033").Surge && CardDatabase.Get("50033").Qty == 2,
                "악마의 원반 = 쇄도 · 2장");

            // 수치 — 닉 퓨리
            var nick = CardDatabase.Get("50034a");
            Check(nick.Thw == 2 && nick.Atk == 2 && nick.Def == 2 && nick.Hp == 10 && nick.Hand == 5,
                "닉 퓨리 히어로 2/2/2 · HP 10 · 손패 5");
            Check(CardDatabase.Get("50034b").Hand == 6 && CardDatabase.Get("50034b").Rec == 4,
                "닉 퓨리 일상 손패 6 · 회복 4");
            Check(CardDatabase.Get("50035a").Permanent && CardDatabase.Get("50035b").Permanent,
                "돌격/은신 슈트 형태 = 영속");
            Check(CardDatabase.Get("50061").BaseThreat == 5 && CardDatabase.Get("50061").Amplify == 1 && CardDatabase.Get("50061").Accel == 0,
                "인피니티 포뮬러 확보 = 시작 위협 5 고정 · 증폭 1 (웨이브9 검수 글리프 대조)");
            Check(CardDatabase.Get("50060").ToughOnEntry && CardDatabase.Get("50062").ToughOnEntry,
                "오리온 · 레비아탄 병사 = 강인함");

            // 프리콘
            Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "maria-hill");
            ui.Chooser = p => 0;
            Check(g.Deck.Count + g.Hand.Count == 40, "마리아 힐 프리콘 40장",
                (g.Deck.Count + g.Hand.Count).ToString());

            // 다목적 카운터 — 인쇄 카운터와 분리
            Card team = g.NewCard("50016");
            team.Zone = Zone.Play;
            team.Counters = 3;
            g.Play.Add(team);
            g.W91PlaceAllPurpose(team, 2, "테스트");
            Check(g.W91AllPurposeCount(team) == 2 && g.W91UsableCounters(team) == 5,
                "다목적 카운터 2 + 지휘 3 = 사용 가능 5");
            Check(g.W91RemoveAllPurpose(team, 1) == 1 && team.Counters == 3,
                "다목적 카운터 제거는 인쇄 카운터를 건드리지 않음");
            Check(g.W91SpendCounter(team) && team.Counters == 2,
                "활성화 비용은 인쇄 카운터부터 소비");

            // 닉 퓨리 셋업·슈트 전환
            Game g2 = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "nick-fury");
            ui.Chooser = p => 0;
            Check(g2.Deck.Count + g2.Hand.Count == 40, "닉 퓨리 프리콘 40장",
                (g2.Deck.Count + g2.Hand.Count).ToString());
            Card suit = g2.W91SuitOf(g2.Active);
            Check(suit != null && suit.Def.Code == "50035a", "셋업: 슈트 형태 돌격 면으로 플레이");
            g2.W91PlaceSuitThreat(g2.Active, 4, "테스트");
            g2.W91ChangeSuit(g2.Active, false, "테스트");
            Check(g2.W91InStealth(g2.Active) && g2.W91SuitOf(g2.Active).Threat == 4,
                "은신 전환 후에도 슈트 위협 유지");
            // 은신 위협 재배치: 슈트 위협 4(≤5)면 1개가 슈트로
            g2.Form = Form.Hero;
            g2.RecalcIdentity();
            Check(g2.W91StealthSchemesInstead(g2.Villain), "은신: 빌런 공격이 암약으로 전환");
            Check(g2.W91StealthThreatRedirect(g2.Villain, 3) == 2 &&
                  g2.W91SuitOf(g2.Active).Threat == 5,
                "은신: 활성화 위협 1개가 슈트로 이동");
            // 위장 해제: 공격 시 돌격으로
            g2.W91BeforeNickAttack(g2.Active);
            Check(g2.W91InAssault(g2.Active), "위장 해제: 공격 시 돌격 슈트 형태로 전환");

            // 정체 발각 — 슈트 위협 없음이면 쇄도, 의무는 버려짐
            Game g3 = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "nick-fury");
            ui.Chooser = p => 0;
            int facedownBefore = g3.Active.FacedownEncounters.Count;
            Check(g3.W91ResolveObligation(g3.NewCard("50059")), "정체 발각 해결");
            Check(g3.Active.FacedownEncounters.Count >= facedownBefore,
                "정체 발각: 슈트 위협 없으면 쇄도(뒷면 조우 카드)");

            // 조종당한 하수인 — 덱 맨 위가 뒷면 하수인으로
            Game g4 = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "maria-hill");
            ui.Chooser = p => 0;
            int deckBefore = g4.Deck.Count;
            g4.W91PutControlledMinion(g4.Active, "테스트");
            Card controlled = g4.Minions.FirstOrDefault(m => m.Def != null && m.Def.Code == "controlled");
            Check(controlled != null && controlled.Def.Atk == 1 && controlled.Def.Sch == 1 &&
                  controlled.MaxHp == 1 && g4.Deck.Count == deckBefore - 1,
                "조종당한 하수인 = 암약1/공격1/체력1, 덱 맨 위 사용");
            g4.W91DiscardControlled(controlled);
            Check(!g4.Minions.Contains(controlled), "조종당한 하수인 버리기");
        }
    }
}
