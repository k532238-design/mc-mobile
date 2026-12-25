using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// 로그 카드 참조 추적(2026-12-17) — 이름 매칭이 아니라 실제로 쓰인 카드를
    /// 로그 줄마다 LogRefs 로 실어 보낸다. 동명 카드·판에 없는 카드도 정확해야 한다.
    /// </summary>
    public static partial class Program
    {
        private static void LogRefs(StubUi ui)
        {
            Section("로그 카드 참조 — 실제 사용 카드 추적");

            Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-woman");
            Card ally = g.NewCard("04032");          // 동료 캡틴 마블
            Card heroCap = g.NewCard("01010a");      // 히어로 캡틴 마블(동명)
            Card shocker = g.NewCard("01103");       // 쇼커(하수인)

            // 보간으로 쓰인 실제 인스턴스가 그대로 참조된다(동명 구분).
            g.Say($"{ally.Name}: 기본 능력 사용 뒤 카드 1장을 뽑습니다.");
            var refs = g.LogRefsAt(g.Log.Count - 1);
            Check(refs.Count == 1 && refs[0].Code == "04032" && refs[0].Uid == ally.Uid &&
                  refs[0].Start == 0 && refs[0].Length == ally.Def.Ko.Length,
                "동료 캡틴 마블 로그는 동료(04032) 참조", string.Join(",", refs.Select(r => r.Code)));

            g.Say($"{heroCap.Name}이 공격합니다.");
            refs = g.LogRefsAt(g.Log.Count - 1);
            Check(refs.Count == 1 && refs[0].Code == "01010a",
                "히어로 캡틴 마블 로그는 히어로(01010a) 참조", string.Join(",", refs.Select(r => r.Code)));

            // 같은 이름 두 장이 한 줄에 나와도 등장 순서대로 나눠 준다.
            g.Say($"{ally.Name}이 {heroCap.Name}을 돕습니다.");
            refs = g.LogRefsAt(g.Log.Count - 1);
            Check(refs.Count == 2 && refs[0].Code == "04032" && refs[1].Code == "01010a",
                "동명 두 장 한 줄 — 순서대로 참조", string.Join(",", refs.Select(r => r.Code)));

            // 판에 없어도(버려졌거나 격파돼도) 참조는 남는다.
            g.Say($"{Josa.Eul(shocker.Name)} 버립니다.");
            refs = g.LogRefsAt(g.Log.Count - 1);
            Check(refs.Count == 1 && refs[0].Code == "01103",
                "판에 없는 카드도 참조 유지", string.Join(",", refs.Select(r => r.Code)));

            // 하드코딩 이름은 카드 효과 실행 범위의 현재 카드로 확정된다.
            using (LogNameTracker.Scope(shocker))
                g.Say("쇼커 공개: 각 히어로에게 피해 1");
            refs = g.LogRefsAt(g.Log.Count - 1);
            Check(refs.Count == 1 && refs[0].Code == "01103" && refs[0].Uid == shocker.Uid,
                "하드코딩 이름 로그는 실행 범위 카드 참조", string.Join(",", refs.Select(r => r.Code)));

            // 명시 참조.
            g.Say("캡틴 마블이 등장했습니다.", ally);
            refs = g.LogRefsAt(g.Log.Count - 1);
            Check(refs.Count == 1 && refs[0].Code == "04032",
                "명시 참조는 그 카드로 확정", string.Join(",", refs.Select(r => r.Code)));

            // 룰 단어 강타는 카드로 태그하지 않는다.
            Card surge = g.NewCard("01087");   // 강타 카드가 있어도
            _ = surge.Name;                    // 표시용으로 읽힌 기록이 있어도
            g.Say("강타! 공격이 강해집니다.");
            refs = g.LogRefsAt(g.Log.Count - 1);
            Check(refs.Count == 0, "룰 단어 강타는 태그 없음", string.Join(",", refs.Select(r => r.Code)));

            // 단계 전환 줄은 태그 없음.
            g.SayStage("플레이어 단계");
            refs = g.LogRefsAt(g.Log.Count - 1);
            Check(refs.Count == 0, "단계 전환 줄은 태그 없음");

            // 이름이 안 나온 줄은 참조 없음, 두 목록 길이는 항상 같다.
            g.Say("위협이 1 증가했습니다.");
            refs = g.LogRefsAt(g.Log.Count - 1);
            Check(refs.Count == 0 && g.Log.Count == g.LogRefs.Count,
                "카드 없는 줄은 참조 없음 · Log/LogRefs 길이 일치");
        }
    }
}
