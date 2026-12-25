using System;

namespace MarvelChampionsPC.Engine
{
    /// <summary>
    /// 한국어 조사(이/가·을/를·은/는·와/과·으로/로) 받침 판정 공용 헬퍼.
    /// 로그·선택창 문구의 "이(가)" 식 틀 표기를 실제 받침에 맞는 조사로 바꾼다.
    /// 판정 로직에는 영향이 없는 표기 전용이다.
    ///
    /// 사용법:
    ///   $"{Josa.Iga(card.Name)} 등장합니다."   → "라이노가 …" / "클로가 …"(받침 없음), "울트론이 …"
    ///   $"{Josa.QEul(pick.Name)} 버립니다."    → "'카드명'을/를 버립니다." (따옴표 포함)
    ///   $"{name}(비용 {cost}){Josa.EulP(name)}" → 괄호 뒤 조사만 (기준 명사를 다시 넘긴다)
    ///
    /// 받침 판정 기준:
    ///   - 마지막 한글 음절의 종성. 뒤에 붙은 공백·따옴표·닫는 괄호·마침표 등
    ///     기호는 건너뛰고 그 앞 글자로 판정한다("A.I.M." → M, "'카드명'" → 명).
    ///   - 숫자: 한국어 읽기의 받침(0 영·1 일·3 삼·6 육·7 칠·8 팔은 받침 있음,
    ///     2 이·4 사·5 오·9 구는 없음). 으로/로는 ㄹ 받침(1·7·8)도 "로".
    ///   - 영문자: 알파벳 읽기의 받침(F 에프·L 엘·M 엠·N 엔·R 알·S 에스·X 엑스만 받침 있음).
    ///   - 판정할 글자가 없으면(빈 문자열 등) 받침 없는 쪽(가/를/는/와/로).
    /// </summary>
    public static class Josa
    {
        // ── 이름 + 조사 ──────────────────────────────────────────────────
        public static string Iga(object value) => Text(value) + IgaP(value);
        public static string Eul(object value) => Text(value) + EulP(value);
        public static string Eun(object value) => Text(value) + EunP(value);
        public static string Wa(object value) => Text(value) + WaP(value);
        public static string Euro(object value) => Text(value) + EuroP(value);

        // ── '이름' + 조사 (작은따옴표로 감싼 형태) ───────────────────────
        public static string QIga(object value) => "'" + Text(value) + "'" + IgaP(value);
        public static string QEul(object value) => "'" + Text(value) + "'" + EulP(value);
        public static string QEun(object value) => "'" + Text(value) + "'" + EunP(value);
        public static string QWa(object value) => "'" + Text(value) + "'" + WaP(value);
        public static string QEuro(object value) => "'" + Text(value) + "'" + EuroP(value);

        // ── 조사만 ───────────────────────────────────────────────────────
        public static string IgaP(object value) => HasBatchim(value) ? "이" : "가";
        public static string EulP(object value) => HasBatchim(value) ? "을" : "를";
        public static string EunP(object value) => HasBatchim(value) ? "은" : "는";
        public static string WaP(object value) => HasBatchim(value) ? "과" : "와";
        public static string EuroP(object value)
        {
            int jong = Jongseong(value); // -1: 받침 없음, 8: ㄹ
            return jong > 0 && jong != 8 ? "으로" : "로";
        }

        private static string Text(object value) => value == null ? "" : value.ToString();

        public static bool HasBatchim(object value) => Jongseong(value) > 0;

        /// <summary>종성 인덱스(한글 음절 기준). 받침 없으면 0, 판정 불가면 -1.
        /// 숫자·영문자는 읽기 기준 종성으로 환산한다(ㄹ=8, ㄱ=1, ㄴ=4, ㅁ=16, ㅇ=21, ㅅ=19, ㅍ=26).</summary>
        private static int Jongseong(object value)
        {
            string s = Text(value);
            for (int i = s.Length - 1; i >= 0; i--)
            {
                char c = s[i];
                if (c >= '가' && c <= '힣') return (c - '가') % 28;
                if (c >= '0' && c <= '9')
                {
                    switch (c)
                    {
                        case '0': return 21; // 영
                        case '1': return 8;  // 일
                        case '3': return 16; // 삼
                        case '6': return 1;  // 육
                        case '7': return 8;  // 칠
                        case '8': return 8;  // 팔
                        default: return 0;   // 이·사·오·구
                    }
                }
                if ((c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z'))
                {
                    switch (char.ToUpperInvariant(c))
                    {
                        case 'F': return 26; // 에프
                        case 'L': return 8;  // 엘
                        case 'M': return 16; // 엠
                        case 'N': return 4;  // 엔
                        case 'R': return 8;  // 알
                        case 'S': return 19; // 에스
                        case 'X': return 19; // 엑스
                        default: return 0;
                    }
                }
                // 공백·따옴표·괄호·마침표 등 기호는 건너뛰고 앞 글자로 판정한다.
                if (char.IsWhiteSpace(c) || "'\"’”‘“()[]{}<>.,·…!?~★☆/\\|:-_".IndexOf(c) >= 0)
                    continue;
                return -1;
            }
            return -1;
        }
    }
}
