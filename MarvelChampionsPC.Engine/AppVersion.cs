namespace MarvelChampionsPC.Engine
{
    /// <summary>
    /// 앱 버전 단일 출처 (2026-12-18 도입, v3.17.0부터).
    ///
    /// 넘버링 규칙:
    ///  · Display = 주.부.패치 형식 (예: 3.17.0)
    ///    (release-exe-upload 워크플로가 이 파일에서 Display 상수 줄을 읽는다 — 주석에 따옴표 예시를 쓰지 않는다.)
    ///    - 주: 큰 구조 변경(멀티플레이 도입 등)
    ///    - 부: 기능 추가·모바일/PC 큰 묶음 패치
    ///    - 패치: 버그 수정 묶음
    ///  · Protocol = 멀티플레이 호환성 번호. 게임 규칙·카드 데이터·통신 형식이
    ///    바뀌어 옛 버전과 같이 플레이하면 안 될 때마다 1씩 올린다.
    ///    멀티 접속 시 상대와 Protocol 이 다르면 접속을 막는다.
    ///    (Display 가 달라도 Protocol 이 같으면 호환으로 볼 수 있게 분리해 둔다.
    ///     엄격히 같은 버전만 허용하려면 Display 까지 비교하면 된다.)
    ///
    /// 패치를 낼 때마다 Display 를 올리고, 아래 두 csproj 값도 같은 값으로 맞춘다:
    ///  · MarvelChampionsPC/MarvelChampionsPC.csproj          &lt;Version&gt;
    ///  · MarvelChampionsPC.Mobile/MarvelChampionsPC.Mobile.csproj
    ///        &lt;ApplicationDisplayVersion&gt; = Display,
    ///        &lt;ApplicationVersion&gt; = 빌드 번호(올릴 때마다 증가, 예: 3170)
    /// </summary>
    public static class AppVersion
    {
        public const string Display = "3.17.22";
        public const int Protocol = 1;

        /// <summary>멀티 호환 여부 — 상대 프로토콜 번호가 같아야 같이 플레이할 수 있다.</summary>
        public static bool IsCompatible(int otherProtocol) => otherProtocol == Protocol;
    }
}
