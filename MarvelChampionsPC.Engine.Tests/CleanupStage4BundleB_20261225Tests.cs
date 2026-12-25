using System;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// 정리 4단계 묶음B(2026-12-25) — 로그 조사 표기(근사18).
    /// "이(가)·을(를)" 틀 표기를 Josa 헬퍼로 전수 교체한 것의 받침 판정 고정.
    /// </summary>
    public static partial class Program
    {
        private static void CleanupStage4BundleB_20261225(StubUi ui)
        {
            Section("정리4단계 묶음B — 로그 조사 표기(Josa)");

            // 한글 받침 유무
            Check(Josa.Iga("울트론") == "울트론이" && Josa.Iga("라이노") == "라이노가",
                "조사 이/가 — 받침 있으면 이, 없으면 가");
            Check(Josa.Eul("캡틴 마블") == "캡틴 마블을" && Josa.Eul("슈리") == "슈리를",
                "조사 을/를 — 받침 있으면 을, 없으면 를");
            Check(Josa.Eun("클로") == "클로는" && Josa.Eun("레드 스컬") == "레드 스컬은",
                "조사 은/는 — 받침 있으면 은, 없으면 는");
            Check(Josa.Wa("하수인") == "하수인과" && Josa.Wa("빌런 단계") == "빌런 단계와",
                "조사 와/과 — 받침 있으면 과, 없으면 와");

            // 으로/로 — ㄹ 받침은 로
            Check(Josa.Euro("서울") == "서울로" && Josa.Euro("부산") == "부산으로" && Josa.Euro("제주") == "제주로",
                "조사 으로/로 — ㄹ 받침과 받침 없음은 로, 그 외 받침은 으로");

            // 따옴표 형태
            Check(Josa.QEul("천재") == "'천재'를" && Josa.QEul("멀리건") == "'멀리건'을",
                "조사 따옴표 형태 — '이름'을/를");
            Check(Josa.QEun("내 덱") == "'내 덱'은" && Josa.QIga("퀸젯") == "'퀸젯'이",
                "조사 따옴표 형태 — '이름'은/이");

            // 숫자 뒤 (한국어 읽기 받침)
            Check(Josa.Eul(2) == "2를" && Josa.Eul(3) == "3을" && Josa.Eul(1) == "1을" && Josa.Eul(4) == "4를",
                "조사 숫자 — 2·4는 를, 1·3은 을");
            Check(Josa.Euro(1) == "1로" && Josa.Euro(3) == "3으로" && Josa.Euro(2) == "2로" && Josa.Euro(6) == "6으로",
                "조사 숫자 으로/로 — 1(일)은 로, 3(삼)·6(육)은 으로");
            Check(Josa.Iga("위협 10") == "위협 10이" && Josa.Eul("비용 0") == "비용 0을",
                "조사 숫자 끝 문자열 — 10(영)·0(영)은 받침 있음");

            // 영문 뒤 (알파벳 읽기 받침)
            Check(Josa.Iga("A.I.M.") == "A.I.M.이" && Josa.Eul("C.I.T.T.") == "C.I.T.T.를",
                "조사 영문 약어 — M(엠)은 받침, T(티)는 없음, 마침표는 건너뜀");
            Check(Josa.Euro("SP//dr") == "SP//dr로",
                "조사 영문 R(알) ㄹ 받침은 로");

            // 뒤 기호 건너뛰기 / 빈 값
            Check(Josa.EulP("카드명") == "을" && Josa.IgaP("라이노") == "가",
                "조사만 반환 — 괄호 뒤 조사 자리용");
            Check(Josa.Iga("") == "가" && Josa.Eul(null) == "를",
                "조사 빈 값 — 받침 없는 쪽으로");
            Check(Josa.Eul("목록, 슈리") == "목록, 슈리를",
                "조사 목록 — 마지막 항목 기준");

            // 실제 로그 문장 형태
            string line = $"{Josa.QEul("천재")} 버립니다. {Josa.Iga("울트론")} 공격합니다.";
            Check(line == "'천재'를 버립니다. 울트론이 공격합니다.",
                "조사 로그 문장 — 틀 표기 없이 완성", line);
        }
    }
}
