using System;
using System.Collections.Generic;

namespace MarvelChampionsPC.Engine.Cards
{
    /// <summary>
    /// 카드 효과가 아닌 **카드별 단순 데이터** — 플레이 조건(특성) · 장착 대상 고르기 · 장착물 해제 요구.
    ///
    /// 왜 표로 옮겼나: 이런 값들은 효과 해석기(정형 효과·핸들러)가 맡을 성질이 아니지만, 예전에는
    /// `PlayerActions.cs` 의 `switch (c.Def.Code)` 일곱 군데에 흩어져 있어 카드를 추가할 때마다
    /// 2,000줄짜리 파일을 열어 `case` 를 끼워 넣어야 했다(v2.4 3단계-③-ⓐ). 값만 한 곳에 모으면
    /// 카드 한 장을 더할 때 **표에 한 줄**만 넣으면 된다.
    ///
    /// 동작은 1비트도 바뀌지 않는다 — 문구·분기·반환값(중복이면 null 인지 원래 대상인지)까지 예전 switch 와 같다.
    /// </summary>
    public static class CardLookup
    {
        // ══════════════════════════════════════════════ 인쇄된 플레이 조건(특성)

        /// <summary>아이덴티티·보드의 특성으로 플레이가 제한되는 카드 → 필요한 특성.</summary>
        private static readonly Dictionary<string, string> PlayTraitRequired = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            { "03025", "Avenger" },   // 명예 어벤져 (v3.15.6 — 아이덴티티가 [[어벤져]]일 때만)
            { "08023", "Avenger" },   // 퀀캐리어
            { "10030", "Avenger" },   // 고무적인 존재감
            { "12014", "Avenger" },   // 스팅어
            { "12032", "Avenger" },   // 용기 결집
            { "13025", "Avenger" },   // 퀀캐리어
            { "13031", "Avenger" },   // 방해 공작
            { "14031", "Avenger" },   // 뭉치면 산다
            { "15028", "Avenger" },   // 위압
            { "08018", "Spy" },       // 첩보술
            { "08033", "Spy" },       // 첩보
            { "09026", "Mystic" },    // 최고 마법사
            { "15019", "Mystic" },    // 영적 명상
            // v2.6 — 가디언즈(Wave 3)
            { "16019", "Guardian" },  // 로켓 라쿤(동료)
            { "16047", "Guardian" },  // 그루트(동료)
            { "16052", "Guardian" },  // 부스터 부츠
            { "17022", "Guardian" },  // 노웨어
            { "18019", "Guardian" },  // 드랙스(동료)
            { "19020", "Guardian" },  // 가모라(동료)
            { "19031", "Guardian" },  // "얼른 생각해!"
            { "20027", "Guardian" },  // "어서 타"
            { "17028", "Aerial" },    // 급강하 폭격
            { "17029", "Aerial" },    // 민첩한 비행
            { "17030", "Aerial" },    // 항상 대비
            // v2.9 — 매드 타이탄의 그림자(Wave 4)
            { "21043", "Mystic" },    // 마법 공격
            { "21050", "Mystic" },    // 침묵의 영역
            { "21055", "Mystic" },    // 소환 주문
            { "21061", "Mystic" },    // 수호 주문
            { "22021", "Guardian" },  // 노웨어
            { "22035", "Guardian" },  // 명예 가디언
            { "23023", "Avenger" },   // 퀀캐리어
            { "25023", "Asgard" },    // 비프로스트
            { "25024", "Asgard" },    // 신과 같은 체력
            // v3.2 — 사악한 동기(Wave 5)
            { "27017", "WebWarrior" },        // 스파이더맨 (보호 동료)
            { "27048", "WebWarrior" },        // 고스트 스파이더 (기본 동료)
            { "30020", "WebWarrior" },        // 스칼렛 스파이더
            { "30021", "WebWarrior" },        // SP//dr (동료)
            { "31021", "WebWarrior" },        // 스파이더햄 (동료)
            { "31022", "WebWarrior" },        // 스파이더맨 (기본 동료)
            { "28010", "Champion" },          // 더 로커스트
            { "28018", "ChampionOrGenius" },  // 문걸
            { "29025", "Champion" },          // "챔피언이 간다!"
            { "29033", "Champion" },          // 폭탄
            { "29034", "Champion" },          // 와스프
            { "29035", "Champion" },          // 핀포인트
            { "29027", "Genius" },            // 독창성
            { "28012", "Aerial" },            // 되치기
            { "28026", "Aerial" },            // 요 앤 롤
            // v3.9 — 뮤턴트 제네시스(Wave 6)
            { "32017", "X-Men" },             // 뮤턴트 수호자들
            { "32045", "X-Men" },             // 팀 스트라이크
            // v3.12 — 사이클롭스 · 피닉스
            { "33035", "X-Men" },             // 명예 엑스맨
            { "34017", "Psionic" },           // 사이킥 조작
            { "34018", "X-Men" },             // 뮤턴트 평화유지군
            { "34022", "Mutant" },            // 세레브로
            { "34032", "Psionic" },           // 사이킥 강타
            { "34033", "Psionic" },           // 사이킥 주의 돌리기
            { "34034", "Psionic" },           // 사이킥 추가타
            // v3.13 — 울버린 · 스톰
            { "35022", "Mutant" },            // 무기 X
            { "35033", "X-Men" },             // 롱샷
            { "36020", "X-Men" },             // 내게로, 나의 엑스맨!
            // v3.14.1 — 로그 팩 재판/신규
            { "38018", "Mutant" },             // 모이라 맥태거트
            { "38012", "X-Men" },              // 아머 (웨이브6 로그 검수)
            { "38019", "Mutant" },             // X-유전자 (웨이브6 로그 검수)
            // v3.16.2 — 사일록 · 엔젤(웨이브7-3)
            { "41018", "X-Force" },            // 피트 위즈덤
            { "41022", "X-Force" },            // IPAC
            { "42032", "X-Force" },            // 엑스포스 신병
            { "42011", "X-ForceOrXMen" },      // 엘릭서
            { "41024", "Psionic" },            // 텔레파시
            { "41030", "Psionic" },            // 사이보우 공격
            { "41032", "Psionic" },            // 사이 도리깨 강타
            { "41033", "Psionic" },            // 염동력
            { "42015", "Aerial" },             // 항상 대비(재판 17030 과 같은 조건)
            // v3.16.3 — X-23 · 데드풀(웨이브7-4)
            { "43025", "X-Force" },            // IPAC
            // v3.16.9 — 에이지 오브 아포칼립스(비숍·매직 · 성향/기본)
            { "45021", "X-ForceOrXMen" },      // 매로우
            { "45042", "X-Men" },              // 템퍼스
            { "45049", "X-Men" },              // 스텝퍼드 쿠쿠스
            { "45050", "Mystic" },             // 블러드젬
            { "45051", "Mystic" },             // 기본 주문
            { "45052", "Mystic" },             // 영적 명상(재판 15019)
            // v3.16.11 — Wave 8-4(주빌리 · 나이트크롤러 · 매그니토)
            { "47018", "X-Men" },              // 싱크
            { "47020", "Mutant" },             // X-유전자
            { "48022", "Mutant" },             // 모이라 맥태거트
            { "49016", "X-ForceOrXMen" },      // 쓰러지지 않아
            { "49020", "X-Men" },              // 신병 모집
            { "49021", "X-ForceOrXMen" },      // 화이트 퀸
            { "54033", "Shield" },             // S.H.I.E.L.D. 부국장(잔존 근사 15 — 표에 빠져 있었다)
            { "59024", "Avenger" },            // 내 복수를 해줘!(잔존 근사 15)
            { "62037", "MartialArtistAny" }    // 검은 띠(잔존 근사 15)
        };



        /// <summary>이 카드를 낼 때 필요한 특성(없으면 null).</summary>
        public static string RequiredPlayTrait(string code)
        {
            string t;
            return code != null && PlayTraitRequired.TryGetValue(code, out t) ? t : null;
        }

        // ══════════════════════════════════════════════ 인쇄된 플레이 조건(3면 영웅의 크기)

        /// <summary>
        /// v3.15.10 — 3면 영웅(앤트맨·와스프)의 [[거인]]/[[타이니]] 히어로 형태에서만 플레이할 수 있는 카드.
        /// 인쇄문: "Play only if you are in [[Giant]] hero form" / "…[[Tiny]] hero form".
        /// (전에는 Giant/Tiny 플레이 게이트가 아예 없어 타이니에서 거인의 발구르기를 쓸 수 있었다.)
        /// </summary>
        private static readonly Dictionary<string, string> PlaySizeRequired = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            { "12003", "Giant" },   // 거인의 발구르기
            { "12004", "Tiny" },    // 집단 의식
        };

        /// <summary>이 카드를 낼 때 필요한 히어로 크기("Giant"/"Tiny", 없으면 null).</summary>
        public static string RequiredPlaySize(string code)
        {
            string t;
            return code != null && PlaySizeRequired.TryGetValue(code, out t) ? t : null;
        }

        // ══════════════════════════════════════════════ 장착형 카드의 대상 고르기

        internal enum HostPickKind { None, Enemy, EnemyIgnoreGuard, Ally, Scheme, Character, SuitAlly, Minion, AvengerAlly, GuardianAlly, XMenTrainingAlly, XForceAlly, IdentityAlly }

        internal sealed class HostPickRule
        {
            public HostPickKind Kind = HostPickKind.None;
            /// <summary>대상 선택 창 제목.</summary>
            public string Title = "";
            /// <summary>중복 안내 문구 템플릿 — {0} 에 대상 이름이 들어간다(원문 조사까지 그대로).</summary>
            public string DuplicateMessage = "";
            /// <summary>이미 같은 카드가 붙어 있으면 null 을 돌려줄 것인가(아니면 고른 대상을 그대로 돌려준다).</summary>
            public bool NullOnDuplicate;
        }

        private static readonly Dictionary<string, HostPickRule> HostPicks = new Dictionary<string, HostPickRule>(StringComparer.Ordinal)
        {
            // 스파이더 추적기는 '적마다 최대 1장' 제한이 없어 같은 하수인에게 겹쳐 붙일 수 있다.
            { "01007", new HostPickRule { Kind = HostPickKind.Enemy, Title = "스파이더 추적기",
                DuplicateMessage = "" } },
            { "01009", new HostPickRule { Kind = HostPickKind.EnemyIgnoreGuard, Title = "거미줄 포획",
                DuplicateMessage = "{0}에게는 이미 거미줄 포획이 장착되어 있습니다. (적마다 최대 1장)", NullOnDuplicate = true } },
            { "01074", new HostPickRule { Kind = HostPickKind.Ally, Title = "영감",
                DuplicateMessage = "{0}에게는 이미 영감이 장착되어 있습니다.", NullOnDuplicate = true } },
            { "03031", new HostPickRule { Kind = HostPickKind.Ally, Title = "격노",
                DuplicateMessage = "{0}에게는 이미 격노가 장착되어 있습니다.", NullOnDuplicate = true } },
            { "03032", new HostPickRule { Kind = HostPickKind.Scheme, Title = "미행",
                DuplicateMessage = "{0}에게는 이미 미행이 장착되어 있습니다.", NullOnDuplicate = true } },
            { "03025", new HostPickRule { Kind = HostPickKind.Character, Title = "명예 어벤져",
                DuplicateMessage = "{0}에게는 이미 명예 어벤져가 장착되어 있습니다.", NullOnDuplicate = true } },
            { "12018", new HostPickRule { Kind = HostPickKind.SuitAlly, Title = "강화 슈트",
                DuplicateMessage = "{0}에게는 이미 강화 슈트가 장착되어 있습니다. (동료당 최대 1장)", NullOnDuplicate = true } },
            // v3.13.3 — 스카이 사이클(04015): [[어벤져]] 동료에게 장착, 동료당 최대 1장.
            { "04015", new HostPickRule { Kind = HostPickKind.AvengerAlly, Title = "스카이 사이클",
                DuplicateMessage = "{0}에게는 이미 스카이 사이클이 장착되어 있습니다. (동료당 최대 1장)", NullOnDuplicate = true } },
            // v3.15.10 — 파워 글러브(12017): [[어벤져]] 동료에게 장착, 동료당 최대 1장.
            //  (전에는 이 표에 없어 호스트 없이 플레이 영역에 놓여서, 반응이 영원히 발동하지 않았다.)
            { "12017", new HostPickRule { Kind = HostPickKind.AvengerAlly, Title = "파워 글러브",
                DuplicateMessage = "{0}에게는 이미 파워 글러브가 장착되어 있습니다. (동료당 최대 1장)", NullOnDuplicate = true } },
            // v3.4 (Wave 5 3/3) — 사악한 동기 영웅 팩
            { "30018", new HostPickRule { Kind = HostPickKind.Scheme, Title = "미행",
                DuplicateMessage = "{0}에게는 이미 미행이 장착되어 있습니다.", NullOnDuplicate = true } },
            { "30019", new HostPickRule { Kind = HostPickKind.Scheme, Title = "감시",
                DuplicateMessage = "{0}에게는 이미 감시가 장착되어 있습니다.", NullOnDuplicate = true } },
            { "30029", new HostPickRule { Kind = HostPickKind.Character, Title = "위대한 거미줄의 전사",
                DuplicateMessage = "{0}에게는 이미 위대한 거미줄의 전사가 장착되어 있습니다.", NullOnDuplicate = true } },
            { "31029", new HostPickRule { Kind = HostPickKind.Character, Title = "목적의 명확성",
                DuplicateMessage = "{0}에게는 이미 목적의 명확성이 장착되어 있습니다.", NullOnDuplicate = true } },
            // v3.12 — 사이클롭스의 적 장착 전술 · 피닉스 팩 장착
            { "33005", new HostPickRule { Kind = HostPickKind.EnemyIgnoreGuard, Title = "약점 공략",
                DuplicateMessage = "{0}에게는 이미 약점 공략이 장착되어 있습니다. (적마다 최대 1장)", NullOnDuplicate = true } },
            { "33006", new HostPickRule { Kind = HostPickKind.EnemyIgnoreGuard, Title = "숙련된 방어",
                DuplicateMessage = "{0}에게는 이미 숙련된 방어가 장착되어 있습니다. (적마다 최대 1장)", NullOnDuplicate = true } },
            { "33007", new HostPickRule { Kind = HostPickKind.EnemyIgnoreGuard, Title = "우선 표적",
                DuplicateMessage = "{0}에게는 이미 우선 표적이 장착되어 있습니다. (적마다 최대 1장)", NullOnDuplicate = true } },
            { "33016", new HostPickRule { Kind = HostPickKind.Minion, Title = "협동 공격",
                DuplicateMessage = "{0}에게는 이미 협동 공격이 장착되어 있습니다. (하수인당 최대 1장)", NullOnDuplicate = true } },
            { "33032", new HostPickRule { Kind = HostPickKind.Minion, Title = "표적 표시",
                DuplicateMessage = "{0}에게는 이미 표적 표시가 장착되어 있습니다. (하수인당 최대 1장)", NullOnDuplicate = true } },
            { "33033", new HostPickRule { Kind = HostPickKind.Minion, Title = "어리둥절하게 만들기",
                DuplicateMessage = "{0}에게는 이미 어리둥절하게 만들기가 장착되어 있습니다. (하수인당 최대 1장)", NullOnDuplicate = true } },
            { "33034", new HostPickRule { Kind = HostPickKind.Minion, Title = "고립",
                DuplicateMessage = "{0}에게는 이미 고립이 장착되어 있습니다. (하수인당 최대 1장)", NullOnDuplicate = true } },
            { "33035", new HostPickRule { Kind = HostPickKind.Character, Title = "명예 엑스맨",
                DuplicateMessage = "{0}에게는 이미 명예 엑스맨이 장착되어 있습니다. (캐릭터당 최대 1장)", NullOnDuplicate = true } },
            // v3.15.12 — 네뷸라·워 머신·비전 팩의 동료 장착 카드(전에는 장착 표가 없어 맨몸으로 놓였다).
            // 구간17 E1 — 레이저 블래스터·통신 이식 장치도 가디언 동료 장착 표에 넣는다.
            { "17019", new HostPickRule { Kind = HostPickKind.GuardianAlly, Title = "레이저 블래스터",
                DuplicateMessage = "{0}에게는 이미 레이저 블래스터가 장착되어 있습니다. (동료당 최대 1장)", NullOnDuplicate = true } },
            { "18030", new HostPickRule { Kind = HostPickKind.GuardianAlly, Title = "통신 이식 장치",
                DuplicateMessage = "{0}에게는 이미 통신 이식 장치가 장착되어 있습니다. (동료당 최대 1장)", NullOnDuplicate = true } },
            { "22032", new HostPickRule { Kind = HostPickKind.GuardianAlly, Title = "에너지 창",
                DuplicateMessage = "{0}에게는 이미 에너지 창이 장착되어 있습니다. (동료당 최대 1장)", NullOnDuplicate = true } },
            { "23035", new HostPickRule { Kind = HostPickKind.Ally, Title = "보조 무기",
                DuplicateMessage = "{0}에게는 이미 보조 무기가 장착되어 있습니다. (동료당 최대 1장)", NullOnDuplicate = true } },
            { "22035", new HostPickRule { Kind = HostPickKind.Character, Title = "명예 가디언",
                DuplicateMessage = "{0}에게는 이미 명예 가디언이 장착되어 있습니다. (캐릭터당 최대 1장)", NullOnDuplicate = true } },
            // 사용자 결정(2026-12-12) — 장착 표에 없어 호스트 없이 놓이던 동료 장착 카드.
            { "21057", new HostPickRule { Kind = HostPickKind.Ally, Title = "영감",
                DuplicateMessage = "{0}에게는 이미 영감이 장착되어 있습니다.", NullOnDuplicate = true } },
            { "33015", new HostPickRule { Kind = HostPickKind.XMenTrainingAlly, Title = "데인저 룸 훈련",
                DuplicateMessage = "{0}에게는 이미 [[훈련]] 업그레이드가 장착되어 있습니다. (동료당 훈련 1장)", NullOnDuplicate = true } },
            { "34016", new HostPickRule { Kind = HostPickKind.XMenTrainingAlly, Title = "임무 훈련",
                DuplicateMessage = "{0}에게는 이미 [[훈련]] 업그레이드가 장착되어 있습니다. (동료당 훈련 1장)", NullOnDuplicate = true } },
            // v3.16 — 넥스트 에볼루션(Wave 7-1) 장착 카드.
            { "40030", new HostPickRule { Kind = HostPickKind.Ally, Title = "보조 무기",
                DuplicateMessage = "{0}에게는 이미 보조 무기가 장착되어 있습니다. (동료당 최대 1장)", NullOnDuplicate = true } },
            { "40055", new HostPickRule { Kind = HostPickKind.Scheme, Title = "감시",
                DuplicateMessage = "{0}에게는 이미 감시가 장착되어 있습니다. (음모당 최대 1장)", NullOnDuplicate = true } },
            // v3.16.2 — 사일록 · 엔젤(웨이브7-3) 장착 카드.
            { "42019", new HostPickRule { Kind = HostPickKind.Scheme, Title = "봉쇄 전략",
                DuplicateMessage = "{0}에게는 이미 봉쇄 전략이 장착되어 있습니다. (부가 음모당 최대 1장)", NullOnDuplicate = true } },
            { "42032", new HostPickRule { Kind = HostPickKind.Character, Title = "엑스포스 신병",
                DuplicateMessage = "{0}에게는 이미 엑스포스 신병이 장착되어 있습니다. (캐릭터당 최대 1장)", NullOnDuplicate = true } },
            // v3.16.3 — X-23 · 데드풀(웨이브7-4) 장착 카드.
            { "43012", new HostPickRule { Kind = HostPickKind.Enemy, Title = "찔린 상처",
                DuplicateMessage = "{0}에게는 이미 찔린 상처가 장착되어 있습니다.", NullOnDuplicate = true } },
            { "43020", new HostPickRule { Kind = HostPickKind.Scheme, Title = "정면 돌파",
                DuplicateMessage = "{0}에게는 이미 정면 돌파가 장착되어 있습니다. (부가 음모당 최대 1장)", NullOnDuplicate = true } },
            { "44011", new HostPickRule { Kind = HostPickKind.Scheme, Title = "아직 안 끝났어...",
                DuplicateMessage = "{0}에게는 이미 아직 안 끝났어...가 장착되어 있습니다.", NullOnDuplicate = true } },
            { "44051", new HostPickRule { Kind = HostPickKind.Scheme, Title = "기습",
                DuplicateMessage = "{0}에게는 이미 기습이 장착되어 있습니다. (부가 음모당 최대 1장)", NullOnDuplicate = true } },
            { "44054", new HostPickRule { Kind = HostPickKind.Minion, Title = "주의 분산",
                DuplicateMessage = "{0}에게는 이미 주의 분산이 장착되어 있습니다. (하수인당 최대 1장)", NullOnDuplicate = true } },
            // Wave 8 — 아이스맨 팩 장착 카드.
            { "46007", new HostPickRule { Kind = HostPickKind.EnemyIgnoreGuard, Title = "완전 동결",
                DuplicateMessage = "{0}에게는 이미 완전 동결이 장착되어 있습니다. (적마다 최대 1장)", NullOnDuplicate = true } },
            { "46014", new HostPickRule { Kind = HostPickKind.Minion, Title = "제압 사격",
                DuplicateMessage = "{0}에게는 이미 제압 사격이 장착되어 있습니다. (하수인당 최대 1장)", NullOnDuplicate = true } },
            // v3.16.9 — 에이지 오브 아포칼립스 장착 카드.
            { "45014", new HostPickRule { Kind = HostPickKind.XForceAlly, Title = "첨단 슈트",
                DuplicateMessage = "{0}에게는 이미 첨단 슈트가 장착되어 있습니다. (동료당 최대 1장)", NullOnDuplicate = true } },
            { "45015", new HostPickRule { Kind = HostPickKind.IdentityAlly, Title = "사이드킥",
                DuplicateMessage = "{0}에게는 이미 사이드킥이 장착되어 있습니다. (덱마다 최대 1장)", NullOnDuplicate = true } },
            // v3.16.11 — Wave 8-4 장착 카드. 구간47 E3 — 밤프!는 적(빌런 포함) 장착이라 경호 무관 적 선택.
            { "48006", new HostPickRule { Kind = HostPickKind.EnemyIgnoreGuard, Title = "밤프!",
                DuplicateMessage = "{0}에게는 이미 밤프!가 장착되어 있습니다. (적마다 최대 1장)", NullOnDuplicate = true } },
            { "48015", new HostPickRule { Kind = HostPickKind.Minion, Title = "완전 제압",
                DuplicateMessage = "{0}에게는 이미 완전 제압이 장착되어 있습니다. (하수인당 최대 1장)", NullOnDuplicate = true } },
            // 금속에 휘감기다 — 원문에 하수인당 제한이 없어 겹쳐 장착할 수 있다(정예 제외는 PickHostForCard).
            { "49007", new HostPickRule { Kind = HostPickKind.Minion, Title = "금속에 휘감기다",
                DuplicateMessage = "" } },
            // 웨이브8 검수 — 필사의 수단(45176): 동료에게 장착, 동료당 최대 1장.
            { "45176", new HostPickRule { Kind = HostPickKind.Ally, Title = "필사의 수단",
                DuplicateMessage = "{0}에게는 이미 필사의 수단이 장착되어 있습니다. (동료당 최대 1장)", NullOnDuplicate = true } },
            // Wave 9 — 에너지 방패(52018): 캐릭터 하나에 장착, 캐릭터마다 최대 1장(적 포함).
            { "52018", new HostPickRule { Kind = HostPickKind.Character, Title = "에너지 방패",
                DuplicateMessage = "{0}에게는 이미 에너지 방패가 장착되어 있습니다. (캐릭터마다 최대 1장)", NullOnDuplicate = true } },
            // Wave 9 — 윙맨(53024): [[비행]] 동료에게 장착, 동료당 최대 1장.
            { "53024", new HostPickRule { Kind = HostPickKind.Ally, Title = "윙맨",
                DuplicateMessage = "{0}에게는 이미 윙맨이 장착되어 있습니다. (동료당 최대 1장)", NullOnDuplicate = true } },
            // Wave 9 — 윈터 솔저 팩 장착 카드([[S.H.I.E.L.D.]] 필터는 PickHostForCard).
            { "54018", new HostPickRule { Kind = HostPickKind.Character, Title = "밤비노",
                DuplicateMessage = "" } },
            { "54020", new HostPickRule { Kind = HostPickKind.Character, Title = "S.H.I.E.L.D. 보조 무기",
                DuplicateMessage = "{0}에게는 이미 S.H.I.E.L.D. 보조 무기가 장착되어 있습니다. (캐릭터당 최대 1장)", NullOnDuplicate = true } },
            // 부국장(54033)은 아군 캐릭터 장착, 캐릭터당 제한이 없어 겹쳐 붙일 수 있다.
            { "54033", new HostPickRule { Kind = HostPickKind.Character, Title = "S.H.I.E.L.D. 부국장",
                DuplicateMessage = "" } },
            // Wave 10 — 사냥당함(56007)은 추가 비용으로 불러온 하수인에게 장착되므로
            //  일반 장착 대상 선택을 타면 안 된다(PlayCardCore needsHost 제외는 PlayerActions 담당).
            { "56007", new HostPickRule { Kind = HostPickKind.Minion, Title = "사냥당함",
                DuplicateMessage = "" } },
            // Wave 10 — 제압 사격(56014): 하수인에게 장착, 하수인마다 최대 1장.
            { "56014", new HostPickRule { Kind = HostPickKind.Minion, Title = "제압 사격",
                DuplicateMessage = "{0}에게는 이미 제압 사격이 장착되어 있습니다. (하수인마다 최대 1장)", NullOnDuplicate = true } },
            // Wave 10 — "내 복수를 해줘!"(59024): 동료에게 장착, 동료당 최대 1장.
            { "59024", new HostPickRule { Kind = HostPickKind.Ally, Title = "\"내 복수를 해줘!\"",
                DuplicateMessage = "{0}에게는 이미 \"내 복수를 해줘!\"가 장착되어 있습니다. (동료당 최대 1장)", NullOnDuplicate = true } },
            // Wave 11 — 우연한 만남(부가 음모)·법적 문제(하수인)·엘렉트라 팀업(적) 장착 대상.
            { "60025", new HostPickRule { Kind = HostPickKind.Scheme, Title = "우연한 만남",
                DuplicateMessage = "" } },
            { "60026", new HostPickRule { Kind = HostPickKind.Minion, Title = "법적 문제",
                DuplicateMessage = "{0}에게는 이미 법적 문제가 장착되어 있습니다. (하수인당 최대 1장)", NullOnDuplicate = true } },
            { "60031", new HostPickRule { Kind = HostPickKind.EnemyIgnoreGuard, Title = "악마와의 춤",
                DuplicateMessage = "" } },
            // Wave 11 구간 F — 악마와의 춤 재판(적 장착).
            { "63027", new HostPickRule { Kind = HostPickKind.EnemyIgnoreGuard, Title = "악마와의 춤",
                DuplicateMessage = "" } }
        };

        /// <summary>이 카드가 장착 대상 고르기 표에 있는가(PlayCard 가 대상을 먼저 고르게 한다).</summary>
        public static bool HasHostPick(string code)
        {
            return code != null && HostPicks.ContainsKey(code);
        }

        internal static HostPickRule HostPick(string code)
        {
            HostPickRule r;
            return code != null && HostPicks.TryGetValue(code, out r) ? r : null;
        }

        // ══════════════════════════════════════════════ 빌런 장착물 해제

        /// <summary>자원을 지불해 버릴 수 있는 빌런 장착 카드.</summary>
        private static readonly HashSet<string> RemovableAttachments = new HashSet<string>(StringComparer.Ordinal)
        {
            "01100",   // 강화 상아 뿔
            "01118",   // 음파 변환기
            "01119",   // 고체 음파 몸체
            "01141",   // 프로그램 송신기
            "01142",   // 강화 드론
            "01152",   // 비브라늄 아머
            "01153",   // 충격 파동포
            "02019",   // 고블린 글라이더
            "02033",   // 고블린 글라이더 (모듈)
            "02020",   // 히스테리
            "02021",   // 호박 폭탄
            "02034",   // 호박 폭탄 (모듈)
            "04072",   // 레이저 소총
            "04073",   // 에너지 방패
            "04074",   // 동력 건틀릿
            "04075",   // 엑소 슈트
            "04132",   // 레드 스컬의 루거
            "04148",   // 전투 나이프 — 웨이브2 재검사: 표에서 빠져 히어로 행동이 없었다
            "04149",   // 하이드라 권총
            // v3.11 — 원작 룰북 전수 보완: 미구현이던 장착물의 히어로/일상 행동
            "04102",   // 태스크마스터의 검 (히어로 소진 + 정신·육체)
            "04103",   // 태스크마스터의 방패 (히어로 소진 + 정신·육체) — 웨이브2 재검사: 표에서 빠져 히어로 행동이 없었다
            "04133",   // 레드 스컬의 라이트 훅 (에너지·정신·육체)
            "16056",   // 블랙잭의 바주카 (정신 3)
            "04029",   // 크로스파이어의 소총 (히어로 소진 + 만능 1)
            "25032",   // 유혹 (일상, 에너지·정신)
            "22030",   // 치명적인 무기 (업그레이드 1장 버리기)
            "04084",   // 족쇄
            // v2.8 — GMW 장착물의 '히어로 행동' 해제
            "16064",   // 드랭의 창
            "16109",   // 유니버설 웨폰
            // v3.0 — 매드 타이탄 장착물
            "21083",   // 속박 (히어로 행동)
            "21029",   // 동력 흡수 (일상 행동)
            "21103",   // 프록시마의 창 (히어로 행동)
            "21104",   // 코버스의 글레이브 (히어로 행동)
            "21158",   // 얼어붙음 (일상 행동)
            "21179",   // 유혹 (일상 행동)
            "55015",   // Wave 9 — 유혹 (일상 행동)
            // v3.13.3 — 렉킹 크루 레커의 명령(07007): <b>히어로 행동</b> — [physical] [physical] 자원을 소모 → 이 카드를 버린다.
            "07007",
            // 렉킹 크루 인질(07005·07021·07036·07050): 히어로 행동 — 해당 빌런이 공격한 뒤 버린다.
            "07005", "07021", "07036", "07050",
            // 렉킹 크루 무기(07006 쇠지렛대·07020 쇠사슬 추·07049 투구): 히어로 소진 + 손에서 무작위 1장 버리기.
            "07006", "07020", "07049",
            // v3.15.11 — 은하계 유물 5장 + 크리 전투 갑옷 (V31510_AUDIT_WAVE3A_GMW.md C11)
            "16122",   // 헤라클레스의 망토 (육체 3)
            "16126",   // 반다르의 힘 지팡이 (에너지 3)
            "16131",   // 크리 전투 갑옷 (같은 종류 3)
            "16123",   // 복종의 물약 (피해 1 + 정신 2)
            "16125",   // 독 (서로 다른 종류 3)
            "16124",   // 비욘더의 블레이저 (메인 음모 위협 2 + 같은 종류 자원 2)
            // 웨이브6 검수 B — 뮤턴트 제네시스 장착물 히어로 행동 해제
            "32067",   // 아다만티움 발톱 (에너지·정신·육체 각 1)
            "32068",   // 짐승의 포악함 (에너지·정신·육체 각 1)
            "32094",   // 건틀릿 빔 (육체 3)
            "32095",   // 학습 AI (정신 3)
            "32096",   // 적응형 장갑 (에너지 3)
            "32107",   // 제거 대상 지정 (행동: 아이덴티티 소진)
            // v3.16.1 — 넥스트 에볼루션 장착물의 히어로 행동 해제(원작 '히어로 행동: … → 이 카드를 버린다').
            "40122a",  // 저거너트의 투구 (같은 종류 3 — 뒤집기, ActivateAttachment 특수 처리)
            "40082",   // 웨이브7 검수 B — 분노로 벼려진 (캐릭터 소진 + 자원 X)
            "40083",   // 한계까지 몰린 (장착된 빌런이 나를 공격)
            "40092",   // 웨이브7 검수 B — 억제 목걸이 (캐릭터 소진 또는 피해 3)
            "40090",   // 중화기 (같은 종류 2)
            "40091",   // 티타늄 외골격 (아무 자원 3)
            "40152",   // 공중 폭격 (정신 2)
            "40153",   // 손이 닿지 않는 (에너지 2)
            "40156",   // 불침 (육체 2)
        };

        public static bool IsRemovableAttachment(string code)
        {
            return code != null && RemovableAttachments.Contains(code);
        }

        /// <summary>해제에 필요한 자원 문구(인쇄 안내).</summary>
        private static readonly Dictionary<string, string> ReleaseRequirementText = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            { "01100", "육체 자원 3개" },
            { "01141", "히어로 소진 + 정신 자원 2개" },
            { "01142", "에너지·정신·육체 자원 각 1개" },
            { "01152", "히어로 소진 + 육체 자원 2개" },
            { "01153", "히어로 소진 + 에너지 자원 2개" },
            { "02019", "에너지 자원 2개" },
            { "02033", "에너지 자원 2개" },
            { "02020", "정신 자원 2개" },
            { "02021", "육체 자원 2개" },
            { "02034", "육체 자원 2개" },
            { "04072", "에너지·육체 자원 각 1개" },
            { "04073", "에너지·정신 자원 각 1개" },
            { "04074", "정신·육체 자원 각 1개" },
            { "04075", "에너지·정신·육체 자원 각 1개" },
            { "04132", "에너지·정신·육체 자원 각 1개" },
            { "04148", "정신·육체 자원 각 1개" },   // 웨이브2 재검사
            { "04149", "정신·육체 자원 각 1개" },
            { "04102", "히어로 소진 + 정신·육체 자원 각 1개" },
            { "04103", "히어로 소진 + 정신·육체 자원 각 1개" },   // 웨이브2 재검사
            { "04133", "에너지·정신·육체 자원 각 1개" },
            { "16056", "정신 자원 3개" },
            { "04029", "히어로 소진 + 만능 자원 1개" },
            { "25032", "에너지·정신 자원 각 1개" },
            { "22030", "업그레이드 1장 버리기" },
            { "04084", "육체 자원 1개" },
            { "16064", "정신·육체·육체 자원 각 1개" },
            { "16109", "피해 2점 + 뒷면 조우 카드 1장" },
            { "21083", "에너지·육체 자원 각 1개" },
            { "21029", "에너지 자원 2개" },
            { "21103", "피해 1점 + 에너지·정신 자원 각 1개" },
            { "21104", "피해 1점 + 에너지·육체 자원 각 1개" },
            { "21158", "에너지·육체 자원 각 1개" },
            { "21179", "에너지·정신 자원 각 1개" },
            { "55015", "에너지·정신 자원 각 1개" },   // Wave 9
            { "07007", "육체 자원 2개" },
            { "07005", "해당 빌런의 공격을 받는다" },
            { "07021", "해당 빌런의 공격을 받는다" },
            { "07036", "해당 빌런의 공격을 받는다" },
            { "07050", "해당 빌런의 공격을 받는다" },
            { "07006", "히어로 소진 + 손에서 무작위 1장 버리기" },
            { "07020", "히어로 소진 + 손에서 무작위 1장 버리기" },
            { "07049", "히어로 소진 + 손에서 무작위 1장 버리기" },
            { "16122", "육체 자원 3개" },
            { "16126", "에너지 자원 3개" },
            { "16131", "같은 종류 자원 3개" },
            { "16123", "피해 1점 + 정신 자원 2개" },
            { "16125", "서로 다른 종류의 자원 3개" },
            { "16124", "메인 음모에 위협 2 + 같은 종류 자원 2개" },
            { "32067", "에너지·정신·육체 자원 각 1개" },
            { "32068", "에너지·정신·육체 자원 각 1개" },
            { "32094", "육체 자원 3개" },
            { "32095", "정신 자원 3개" },
            { "32096", "에너지 자원 3개" },
            { "32107", "아이덴티티 소진" },
            { "40122a", "같은 종류 자원 3개 — 모멘텀 카운터를 모두 제거하고 뒤집는다" },
            { "40082", "캐릭터 1명 소진 + '패주' 아래 빌런 수만큼 자원" },
            { "40083", "장착된 빌런이 당신을 공격하게 한다" },
            { "40092", "캐릭터 1명 소진 또는 피해 3점 (아무 플레이어)" },
            { "40090", "같은 종류 자원 2개" },
            { "40091", "아무 자원 3개 또는 혼란·기절 상태 제거" },
            { "40152", "히어로 소진 + 정신 자원 2개" },
            { "40153", "히어로 소진 + 에너지 자원 2개" },
            { "40156", "육체 자원 2개" },
        };

        /// <summary>해제 비용(결제 요구 문자열: e 에너지 · m 정신 · p 육체). 표에 없으면 예전 기본값(emp).</summary>
        private static readonly Dictionary<string, string> ReleaseCostMix = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            { "01100", "ppp" },  // 강화 상아 뿔 — 육체 3
            { "01141", "mm" },   // 프로그램 송신기 — 정신 2
            { "02020", "mm" },   // 히스테리 — 정신 2
            { "01152", "pp" },   // 비브라늄 아머 — 육체 2
            { "02021", "pp" },   // 호박 폭탄 — 육체 2
            { "02034", "pp" },   // 호박 폭탄 (모듈) — 육체 2
            { "01153", "ee" },   // 충격 파동포 — 에너지 2
            { "02019", "ee" },   // 고블린 글라이더 — 에너지 2
            { "02033", "ee" },   // 고블린 글라이더 (모듈) — 에너지 2
            { "04072", "ep" },   // 레이저 소총
            { "04073", "em" },   // 에너지 방패
            { "04074", "mp" },   // 동력 건틀릿
            { "04075", "emp" },  // 엑소 슈트
            { "04132", "emp" },  // 레드 스컬의 루거
            { "04148", "mp" },   // 전투 나이프 — 웨이브2 재검사
            { "04149", "mp" },   // 하이드라 권총
            { "04102", "mp" },   // 태스크마스터의 검
            { "04103", "mp" },   // 태스크마스터의 방패 — 웨이브2 재검사
            { "04133", "emp" },  // 레드 스컬의 라이트 훅
            { "16056", "mmm" },  // 블랙잭의 바주카
            { "04029", "w" },    // 크로스파이어의 소총 (만능 1 — 특수 처리)
            { "25032", "em" },   // 유혹
            { "22030", "" },     // 치명적인 무기 (자원 없음 — 특수 처리)
            { "04084", "p" },    // 족쇄
            { "40122a", "emp" }, // 저거너트의 투구 (뒤집기 — 특수 처리)
            { "40090", "ee" },   // 중화기 (같은 종류 2 — 대표값)
            { "40091", "emp" },  // 티타늄 외골격 (아무 3)
            { "40152", "mm" },   // 공중 폭격
            { "40153", "ee" },   // 손이 닿지 않는
            { "40156", "pp" },   // 불침
            { "16064", "mpp" },  // 드랭의 창
            { "16109", "emp" },  // 유니버설 웨폰(특수 처리 — 피해 2 + 뒷면 조우)
            { "21083", "ep" },   // 속박
            { "21029", "ee" },   // 동력 흡수
            { "21103", "em" },   // 프록시마의 창
            { "21104", "ep" },   // 코버스의 글레이브
            { "21158", "ep" },   // 얼어붙음
            { "21179", "em" },   // 유혹
            { "55015", "em" },   // Wave 9 — 유혹
            { "07007", "pp" },   // 레커의 명령 — 육체 2
            { "16122", "ppp" },  // 헤라클레스의 망토 — 육체 3
            { "16126", "eee" },  // 반다르의 힘 지팡이 — 에너지 3
            { "16131", "" },     // 크리 전투 갑옷 — 같은 종류 3 (특수 처리)
            { "16123", "mm" },   // 복종의 물약 — 피해 1 + 정신 2 (피해는 특수 처리)
            { "16125", "emp" },  // 독 — 서로 다른 종류 3
            { "16124", "" },     // 비욘더의 블레이저 — 같은 종류 자원 2 (특수 처리)
            { "32067", "emp" },  // 아다만티움 발톱
            { "32068", "emp" },  // 짐승의 포악함
            { "32094", "ppp" },  // 건틀릿 빔 — 육체 3
            { "32095", "mmm" },  // 학습 AI — 정신 3
            { "32096", "eee" },  // 적응형 장갑 — 에너지 3
            { "32107", "" },     // 제거 대상 지정 — 아이덴티티 소진(특수 처리)
        };

        /// <summary>해제 비용 문자열. 표에 없으면 예전 기본값(emp)을 돌려준다.</summary>
        public static string ReleaseCostMixOf(string code)
        {
            string mix;
            if (code != null && ReleaseCostMix.TryGetValue(code, out mix)) return mix;
            return "emp";
        }

        public static string ReleaseRequirementTextOf(string code)
        {
            string text;
            return code != null && ReleaseRequirementText.TryGetValue(code, out text) ? text : null;
        }

        // ══════════════════════════════════════════════ 손패 난입 카드의 발동 가능 조건

        /// <summary>손패에 있는 난입 카드가 "지금 쓸 수 있는지" 판정하는 규칙.</summary>
        internal sealed class HandInterruptRule
        {
            /// <summary>발동할 수 있는 상황.</summary>
            public InterruptContext Context;
            /// <summary>히어로 형태에서만 발동하는가.</summary>
            public bool RequiresHeroForm;
            /// <summary>수치가 1 이상일 때만 발동하는가(위협·암약량).</summary>
            public bool RequiresPositiveAmount;
        }

        /// <summary>손패 난입 카드 → 발동 조건 (`UsableInterrupts` 가 옛 switch 대신 본다).</summary>
        private static readonly Dictionary<string, HandInterruptRule> HandInterrupts =
            new Dictionary<string, HandInterruptRule>(StringComparer.Ordinal)
        {
            // 큰 힘에는 큰 책임이 따른다(01061·30015)는 PlaceThreat가 전 플레이어 손패로 직접 처리한다.
            // 비상사태 — 빌런이 암약할 때
            { "01085", new HandInterruptRule { Context = InterruptContext.Scheme, RequiresHeroForm = false, RequiresPositiveAmount = true } },
            // 공중제비 — 방어 (Interrupt (defense)라 일상 형태에서도 가능)
            { "01003", new HandInterruptRule { Context = InterruptContext.Defense, RequiresHeroForm = false, RequiresPositiveAmount = false } },
        };

        /// <summary>이 난입 카드의 발동 규칙(없으면 null).</summary>
        internal static HandInterruptRule HandInterruptOf(string code)
        {
            HandInterruptRule rule;
            return code != null && HandInterrupts.TryGetValue(code, out rule) ? rule : null;
        }
    }
}
