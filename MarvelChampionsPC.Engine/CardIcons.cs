using System.Collections.Generic;

namespace MarvelChampionsPC.Engine
{
    /// <summary>
    /// v3.17.20 (2026-12-29) — 카드에 인쇄된 아이콘 4종(수렁·위기·가속·증폭)을 화면 표시·상세용으로 읽는다.
    /// · 데이터(cards.json)의 hazard · crisis · accel · amplify 를 그대로 쓴다.
    /// · 실물 카드에만 있고 cards.json에는 없는 6장(웨이브7 감사 B·C — 40086·40093·40202 증폭 /
    ///   40087·40168a·40168b 위기)은 엔진이 플레이 영역 집계에서 코드 보정(W72SchemeAmplifyDataFix ·
    ///   W72SchemeCrisisDataFix)으로 세고 있다. 데이터에 넣으면 이중 계산되므로 여기서만 합쳐 읽는다 —
    ///   보드 아이콘·카드 상세 이름·키워드 설명이 엔진 집계와 같은 카드를 보여 준다.
    /// </summary>
    public static class CardIcons
    {
        /// <summary>데이터에 없고 코드 보정으로만 증폭 아이콘이 있는 카드(부가 음모 3장).</summary>
        public static int FixedAmplify(CardDef d)
        {
            if (d == null || string.IsNullOrEmpty(d.Code)) return 0;
            return d.Code == "40086" || d.Code == "40093" || d.Code == "40202" ? 1 : 0;
        }

        /// <summary>데이터에 없고 코드 보정으로만 위기 아이콘이 있는 카드(부가 음모 3장).</summary>
        public static int FixedCrisis(CardDef d)
        {
            if (d == null || string.IsNullOrEmpty(d.Code)) return 0;
            return d.Code == "40087" || d.Code == "40168a" || d.Code == "40168b" ? 1 : 0;
        }

        public static int Hazard(CardDef d) { return d == null ? 0 : d.Hazard; }

        public static int Accel(CardDef d) { return d == null ? 0 : d.Accel; }

        public static int Amplify(CardDef d)
        {
            if (d == null) return 0;
            int n = d.Amplify + FixedAmplify(d);
            return n < 0 ? 0 : n;
        }

        public static int Crisis(CardDef d)
        {
            if (d == null) return 0;
            return d.Crisis || FixedCrisis(d) > 0 ? 1 : 0;
        }

        /// <summary>상세에 적는 아이콘 이름 — 보드 아이콘 순서(수렁·위기·가속·증폭)와 같다.</summary>
        public static List<string> Names(CardDef d)
        {
            var names = new List<string>();
            if (Hazard(d) > 0) names.Add("수렁");
            if (Crisis(d) > 0) names.Add("위기");
            if (Accel(d) > 0) names.Add("가속");
            if (Amplify(d) > 0) names.Add("증폭");
            return names;
        }
    }
}
