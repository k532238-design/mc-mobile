using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// 로그 카드명 태그 판정(LogCardNames) — 동명 카드 구분.
    /// 예전에는 이름→첫 코드 표라 동료 캡틴 마블 로그에 히어로 캡틴 마블 상세가 떴다.
    /// </summary>
    public static partial class Program
    {
        private static string LogResolve(Game g, string line, string name)
        {
            CardDef d = LogCardNames.Resolve(g, line, name, line.IndexOf(name));
            return d == null ? null : d.Code;
        }

        private static void LogCardName(StubUi ui)
        {
            Section("로그 카드명 태그 — 동명 카드(히어로/동료/하수인) 구분");

            // 동료 캡틴 마블(04032)이 플레이 중 — 히어로 캡틴 마블(01010a)이 아니다.
            Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-woman");
            PutPlay(g, "04032");
            Check(LogResolve(g, "캡틴 마블: 기본 능력 사용 뒤 카드 1장을 뽑습니다.", "캡틴 마블") == "04032",
                "동료 캡틴 마블 로그는 동료(04032) 상세로 연결");

            // 히어로 캡틴 마블 본인 판 — 아이덴티티가 이긴다.
            Game g2 = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "captain-marvel");
            Check(LogResolve(g2, "캡틴 마블이 공격합니다.", "캡틴 마블") == "01010a",
                "히어로 캡틴 마블 로그는 히어로(01010a) 상세로 연결");

            // 블랙 위도우: 동료(01075)와 하수인(50148)이 함께 있어도 문맥으로 가른다.
            Game g3 = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            PutPlay(g3, "01075");
            Card minion = g3.NewCard("50148");
            minion.Zone = Zone.Play;
            minion.EngagedWith = g3.Active;
            minion.MaxHp = minion.Def.Hp;
            g3.Minions.Add(minion);
            Check(LogResolve(g3, "동료 블랙 위도우가 저지합니다.", "블랙 위도우") == "01075",
                "동료 블랙 위도우 문맥은 동료(01075)");
            Check(LogResolve(g3, "하수인 블랙 위도우가 공격합니다.", "블랙 위도우") == "50148",
                "하수인 블랙 위도우 문맥은 하수인(50148)");

            // 줄에 카드 코드가 명시되면 그 코드가 정답이다.
            Check(LogResolve(g, "캡틴 마블(23013)이 플레이 영역에 들어왔습니다.", "캡틴 마블") == "23013",
                "코드가 명시된 로그는 그 코드(23013)로 연결");

            // 판에 어느 캡틴 마블도 없고 문맥도 없으면 태그를 달지 않는다(틀린 상세 방지).
            Game g4 = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            bool anyCaptain = g4.Players.Any(p =>
                p.Deck.Concat(p.Hand).Concat(p.Discard).Concat(p.Play)
                 .Any(c => c.Def.Ko == "캡틴 마블"));
            if (!anyCaptain)
                Check(LogResolve(g4, "캡틴 마블이 어딘가에 있습니다.", "캡틴 마블") == null,
                    "갈리지 않는 동명 카드는 태그 없음(null)");

            // 종류·본문·수치가 같은 재인쇄본(천재)은 어느 쪽이든 보여줘도 같다.
            CardDef genius = LogCardNames.Resolve(g4, "천재를 버립니다.", "천재", 0);
            Check(genius != null && genius.Kind == CardType.Resource,
                "동일 재인쇄본(천재)은 태그 유지");

            // '멀리건' — 셋업 용어는 태그 없음, 실제 카드(44048)가 나온 문맥만 태그.
            Check(LogResolve(g4, "피터 파커으로 시작합니다. 손패 6장을 뽑고 멀리건을 고르세요.", "멀리건") == null,
                "셋업 안내의 멀리건은 카드 태그 없음");
            Check(LogResolve(g4, "멀리건 없이 시작합니다.", "멀리건") == null,
                "멀리건 없이 시작 — 태그 없음");
            Check(LogResolve(g4, "멀리건: 천재을(를) 버립니다", "멀리건") == null,
                "셋업 멀리건으로 다른 카드를 버리는 줄 — 머리글 멀리건은 태그 없음");
            Check(LogResolve(g4, "평판 5: 추가 멀리건을 합니다.", "멀리건") == null,
                "추가 멀리건(셋업) — 태그 없음");
            Check(LogResolve(g4, "멀리건: 손패를 버리고 새로 뽑습니다.", "멀리건") == "44048",
                "실제 멀리건 카드 효과 줄은 44048 태그");
            Check(LogResolve(g4, "멀리건: 이번 단계에 다른 카드를 플레이했다면 쓸 수 없습니다.", "멀리건") == "44048",
                "멀리건 카드 플레이 불가 줄은 44048 태그");
            Check(LogResolve(g4, "멀리건을(를) 자원을 지불해 버렸습니다.", "멀리건") == "44048",
                "자원으로 버린 멀리건 카드는 44048 태그");
            // 셋업 멀리건으로 멀리건 카드 자체를 버린 줄 — 앞은 용어, 뒤만 카드.
            string both = "멀리건: 멀리건을(를) 버립니다";
            CardDef first = LogCardNames.Resolve(g4, both, "멀리건", 0);
            CardDef second = LogCardNames.Resolve(g4, both, "멀리건", both.IndexOf("멀리건", 1));
            Check(first == null && second != null && second.Code == "44048",
                "멀리건으로 멀리건 카드를 버리면 뒤쪽만 태그");
        }
    }
}
