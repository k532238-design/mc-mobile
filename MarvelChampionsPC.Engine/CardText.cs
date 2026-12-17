using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;

namespace MarvelChampionsPC.Engine
{
    /// <summary>
    /// 카드 문구 공통 규칙 (v1.8.5).
    /// ·
    /// · 데이터(cards.json)는 [mental] 같은 자원 토큰을 쓰고, 화면에는 한글(정신·육체·에너지·만능)로 보여 준다.
    /// · 같은 자원이 이어져도 접지 않는다 — 아이콘을 개수만큼 나란히 보여 준다(2026-12-15 오상님 지시).
    ///   '[physical][physical]' → 육체 아이콘 2개. '육체 ×2' 표기는 쓰지 않는다.
    /// · 빈 괄호 '()' 는 화면에 내보내지 않는다.
    /// 자세한 등록 규칙은 CARD_RULES.md 참고.
    /// </summary>
    public static class CardText
    {
        /// <summary>자원 토큰 — 영문 표기(데이터) 기준.</summary>
        public static readonly string[] ResourceTokens = { "mental", "metal", "physical", "energy", "wild" };

        /// <summary>데이터에서 쓸 수 있는 토큰 전체(이 밖의 [xxx] 는 화면에 영문 그대로 새므로 금지).</summary>
        public static readonly string[] AllowedTokens =
        {
            "mental", "metal", "physical", "energy", "wild", "star", "boost", "per_hero"
        };

        private static readonly Regex EmptyParens = new Regex(@"\(\s*\)", RegexOptions.Compiled);

        /// <summary>
        /// 자원 아이콘을 개수만큼 나란히 적은 문구 — '육체 육체'.
        /// 1개면 기존 라벨 표기대로 '육체 1'. '육체 ×2' 로 접지 않는다(2026-12-15).
        /// </summary>
        public static string IconsKo(string type, int count)
        {
            string name = KoName(type);
            if (name.Length == 0 || count <= 0) return "";
            if (count == 1) return name + " 1";
            var sb = new StringBuilder(name);
            for (int i = 1; i < count; i++) sb.Append(' ').Append(name);
            return sb.ToString();
        }

        /// <summary>빈 괄호를 지운 뒤 남는 이중 공백을 정리한다.</summary>
        public static string StripEmptyParens(string markup)
        {
            if (string.IsNullOrEmpty(markup)) return markup;
            string s = EmptyParens.Replace(markup, "");
            s = s.Replace("  ", " ");
            return s;
        }

        /// <summary>
        /// 폼 구간 래퍼 태그(&lt;alter&gt;/&lt;hero&gt;) 제거 — UX 2차 섹션 5.
        /// 데이터에서는 제거했지만(2026-12-17, 배반 19장), 재생성 등으로 다시 들어와도
        /// 화면에 날것으로 새지 않게 여기서 한 번 더 걷어 낸다. PC RichText 는 머리말 줄
        /// ("공개될 때 (일상)/(히어로)")로 구간을 다시 태깅하므로 흐림 처리는 유지된다.
        /// </summary>
        public static string StripFormTags(string markup)
        {
            if (string.IsNullOrEmpty(markup)) return markup;
            if (markup.IndexOf("<alter>", StringComparison.Ordinal) < 0
                && markup.IndexOf("<hero>", StringComparison.Ordinal) < 0) return markup;
            return markup.Replace("<alter>", "").Replace("</alter>", "")
                         .Replace("<hero>", "").Replace("</hero>", "");
        }

        /// <summary>화면에 내보내기 직전 문구 정리 — 빈 괄호·폼 래퍼 태그 제거. 자원 토큰은 개수만큼 그대로 둔다.</summary>
        public static string Clean(string markup)
        {
            return StripEmptyParens(StripFormTags(markup));
        }

        /// <summary>자원 토큰을 한글 이름으로.</summary>
        public static string KoName(string token)
        {
            switch (token)
            {
                case "mental":
                case "metal": return "정신";
                case "physical": return "육체";
                case "energy": return "에너지";
                case "wild": return "만능";
                default: return "";
            }
        }
    }
}
