using System.Collections.Generic;

namespace MarvelChampionsPC.Engine
{
    /// <summary>
    /// 자원 조건 판정 (v1.8.5).
    /// ·
    /// · 혼합 조건("emp" = 에너지·정신·육체 각 1)은 만능 자원을 '한 칸에만' 배분한다.
    ///   예전에는 만능 1개를 e·m·p 모두에 세어, 비브라늄(만능 ×2) 한 장으로 3개 조건이 다 채워지는 버그가 있었다.
    /// · 'ppp' 처럼 같은 자원을 여러 개 요구하는 조건도 이 함수 하나로 처리한다.
    /// </summary>
    public static class PaymentRules
    {
        /// <summary>혼합 조건 문자열 — e:에너지 m:정신 p:육체 (예: "emp", "pp", "ee").</summary>
        public static bool Satisfied(string mix, IEnumerable<ResourceOption> used)
        {
            if (string.IsNullOrEmpty(mix)) return true;
            int score = Score(mix, used);
            return score >= mix.Length;
        }

        /// <summary>채운 칸 수 — 화면의 "자원 1/2" 표시에 쓴다.</summary>
        public static int Score(string mix, IEnumerable<ResourceOption> used)
        {
            if (string.IsNullOrEmpty(mix) || used == null) return 0;
            int e = 0, m = 0, p = 0, w = 0;
            foreach (ResourceOption o in used)
            {
                if (o == null) continue;
                switch (o.Type)
                {
                    case "energy": e += o.Value; break;
                    case "mental":
                    case "metal": m += o.Value; break;
                    case "physical": p += o.Value; break;
                    case "wild": w += o.Value; break;
                }
            }
            int filled = 0;
            // 구간58 E3 — 종류 지정 칸을 먼저 채우고, 'a'(종류 무관)·'w'(만능)는 남은 자원으로 채운다.
            foreach (char ch in mix)
            {
                if (ch != 'e' && ch != 'm' && ch != 'p') continue;
                bool ok = false;
                if (ch == 'e') { if (e > 0) { e--; ok = true; } }
                else if (ch == 'm') { if (m > 0) { m--; ok = true; } }
                else if (ch == 'p') { if (p > 0) { p--; ok = true; } }
                if (!ok && w > 0) { w--; ok = true; }
                if (ok) filled++;
            }
            foreach (char ch in mix)
            {
                if (ch == 'a')
                {
                    if (e > 0) { e--; filled++; }
                    else if (m > 0) { m--; filled++; }
                    else if (p > 0) { p--; filled++; }
                    else if (w > 0) { w--; filled++; }
                }
                else if (ch == 'w' && w > 0) { w--; filled++; }
            }
            return filled;
        }

        /// <summary>혼합 조건을 아이콘 개수만큼 나란히 — '육체 · 육체' / '에너지 · 정신 · 육체' (2026-12-15, ×N 표기 폐지).</summary>
        public static string Describe(string mix)
        {
            if (string.IsNullOrEmpty(mix)) return "";
            var parts = new List<string>();
            foreach (char ch in mix)
            {
                // 구간62 E6 — 'a'(종류 무관)·'w'(만능)도 요구 문구에 표시한다.
                string name = ch == 'e' ? "에너지" : ch == 'm' ? "정신" : ch == 'p' ? "육체"
                    : ch == 'a' ? "종류 무관" : ch == 'w' ? "만능" : "";
                if (name.Length == 0) continue;
                parts.Add(name);
            }
            return string.Join(" · ", parts);
        }
    }
}
