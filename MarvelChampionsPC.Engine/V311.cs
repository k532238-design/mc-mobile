using System;
using System.Collections.Generic;
using System.Linq;

namespace MarvelChampionsPC.Engine
{
    /// <summary>
    /// v3.11 — 원작 룰북 전수 보완 패치(1/3): 메인 음모 에스컬레이션 X · 빌런 단계 면 유지 ·
    ///  가속 토큰 반응 · 렉킹 크루 활성 카운터 · 캠페인 패배 · 시나리오 밖 카드 효과 진입점.
    /// </summary>
    public sealed partial class Game
    {
        // ══════════════════════════════════════════════════════════════════
        //  1. 메인 음모 에스컬레이션 X (원작 인쇄 '+X')
        // ══════════════════════════════════════════════════════════════════

        /// <summary>
        /// 인쇄 에스컬레이션 '+X'의 X 값.
        ///  · 돌연변이 화학식 2B(02018b): 플레이 영역의 [[고블린]] 적 수
        ///  · 네뷸라 1B/2B(16091b·16092b): 네뷸라의 함선의 회피 카운터 수
        /// </summary>
        public int V311EscalationX(string code)
        {
            switch (code)
            {
                case "02018b": return GoblinEnemyCount;
                case "16091b":
                case "16092b": return GmwEvasionCounters;
                case "60121b": return W113EscalationX();   // Wave 11 구간 C — 미술관 강도: X = 빌런의 미술품 수 + 1
                case "50067b":   // v3.16.14 — 위도우의 거미줄: X는 블랙 위도우의 단계 숫자
                    if (Villain == null || Villain.Def == null) return 0;
                    return Villain.Def.Code == "50066" ? 3 : Villain.Def.Code == "50065" ? 2 : 1;
                default: return 0;
            }
        }

        /// <summary>메인 음모 단계의 실제 에스컬레이션 값 — 데이터가 -1('+X')이면 계산한다.</summary>
        public int EscalationForStage(MainStageInfo st)
        {
            if (st == null) return 1;
            if (st.Esc >= 0) return st.Esc;
            return V311EscalationX(st.Code);
        }

        /// <summary>지금 메인 음모의 에스컬레이션(1인 기준).</summary>
        public int CurrentEscalation => EscalationForStage(CurrentMainStage);

        /// <summary>
        /// 구간4 — 빌런 페이즈 1단계에 실제로 놓는 에스컬레이션 총량.
        /// 뮤타젠 구름(02018b)의 '+X'는 인당 아이콘이 없는 고정 총량이라 인원을 곱하지 않는다.
        /// 시나리오 구성 전수조사 구간13 — 미술관 강도(60121b)도 마찬가지다.
        /// 인쇄 가속은 인당 아이콘이 없는 '+X'(X = 빌런의 [[미술품]] 수 + 1)라
        /// 2인전에서도 X만 놓는다. 네뷸라·블랙 위도우의 '+X'는 인당이라 곱셈을 유지한다.
        /// 그 외 단계는 기존대로 인원(캉 시간대 분리 시 1인 스케일)을 곱한다.
        /// </summary>
        public int CurrentEscalationTotal
        {
            get
            {
                int esc = CurrentEscalation;
                if (CurrentMainStage != null &&
                    (CurrentMainStage.Code == "02018b" || CurrentMainStage.Code == "60121b"))
                    return esc;
                return esc * KangSchemeScale;
            }
        }

        /// <summary>에스컬레이션 '+X'가 실시간으로 변하는 단계인가(화면 표시용).</summary>
        public bool EscalationDynamic
        {
            get { return CurrentMainStage != null && CurrentMainStage.Esc < 0; }
        }

        /// <summary>화면 표시용 에스컬레이션 문구 — 동적이면 "+X(3)" 형태.</summary>
        public string CurrentEscalationNote
        {
            get
            {
                if (!EscalationDynamic) return "";
                int x = CurrentEscalation;
                string why = CurrentMainStage.Code == "02018b" ? "고블린 " + x
                    : CurrentMainStage.Code == "60121b" ? "미술품+1 = " + x
                    : CurrentMainStage.Code == "50067b" ? "블랙 위도우 단계 " + x : "회피 " + x;
                return "+X(" + why + ")";
            }
        }

        // ══════════════════════════════════════════════════════════════════
        //  2. 메인 음모에 가속 토큰이 놓인 뒤 — 샌드맨 1B(27064)
        // ══════════════════════════════════════════════════════════════════

        /// <summary>
        /// 메인 음모에 가속 토큰이 놓인 직후 부른다.
        /// 원작 27064: "Forced Response: After an acceleration token is placed on this scheme,
        /// deal 3 indirect damage to the first player."
        /// </summary>
        /// <summary>
        /// 메인 음모에 가속 토큰 1개를 놓는 공용 경로 — 증가·안내·27064 강제 반응을 한곳에서.
        /// 구간26 검수 E5: 직접 MainAccel을 올리면 가여운 보행자들(27064) 강제 반응이
        /// 누락되므로, 가속 토큰을 놓는 모든 경로는 이 메서드를 거친다.
        /// </summary>
        public void PlaceAccelerationTokenOnMain(string reason, Action announce = null)
        {
            // 구간11 재검수 B — 11008(2B) 강제 난입: 다른 음모에 놓일 가속 토큰은
            // 대신 2B에 놓인다. 메인 음모 토큰(MainAccel)으로 세지 않는다.
            if (Kang2BInPlay)
            {
                Kang2BAccel++;
                Say($"시간의 지배자 (2B): 가속 토큰이 대신 이곳에 놓입니다. (2B 가속 합계 {Kang2BAccel})");
                V311OnAccelerationPlacedOnMain(reason);   // 27064는 캉과 무관해 기존 반응 유지
                return;
            }
            // 타워 디펜스 — 가속 토큰은 두 메인 음모 중 고른 쪽에만 놓인다.
            if (IsTowerDefense && TdSchemes.Count >= 2)
            {
                TdPlaceAccelToken(reason);
                V311OnAccelerationPlacedOnMain(reason);
                return;
            }
            MainAccel++;
            if (announce != null) announce();
            V311OnAccelerationPlacedOnMain(reason);
        }

        public void V311OnAccelerationPlacedOnMain(string reason)
        {
            if (GameEnded || MainScheme == null || MainScheme.Def == null) return;
            if (MainScheme.Def.Code != "27064") return;
            PlayerState first = FirstPlayerOrFirst();
            if (first == null || first.Defeated) return;
            Say($"가여운 보행자들 (1B): 가속 토큰이 놓였습니다 — {first.Label}에게 간접 피해 3점.");
            using (As(first)) AssignDamage(3, "가여운 보행자들 (1B)");
            Ui.Refresh();
        }

        // ══════════════════════════════════════════════════════════════════
        //  3. 위험한 사업 — 격파된 빌런 단계와 같은 면으로 다음 단계
        // ══════════════════════════════════════════════════════════════════

        /// <summary>
        /// 다음 빌런 단계 코드. 위험한 사업에서 지금 단계가 고블린 면(b)으로 격파되면
        /// 다음 단계도 고블린 면(b)으로 등장한다(삽입물 p.4).
        /// </summary>
        public string V311NextVillainStageCode(string nextCode)
        {
            if (!IsRiskyBusiness || Villain == null || Villain.Def == null) return nextCode;
            if (string.IsNullOrEmpty(nextCode)) return nextCode;
            if (!Villain.Def.Code.EndsWith("b", StringComparison.Ordinal)) return nextCode;
            string twin = TwinOf(nextCode);
            return string.IsNullOrEmpty(twin) || !CardDatabase.All.ContainsKey(twin) ? nextCode : twin;
        }

        // ══════════════════════════════════════════════════════════════════
        //  4. 캠페인 패배 — 원작 'If the players lose this game … lose the campaign'
        // ══════════════════════════════════════════════════════════════════

        /// <summary>이번 판의 패배가 캠페인 패배인가(익스퍼트 캠페인의 마지막 시나리오).</summary>
        public void V311OnCampaignDefeat(string reason)
        {
            if (Progress == null || Scenario == null || Setup == null) return;
            if (!IsExpertCampaignMode) return;   // v3.15.3 — 익스퍼트 캠페인 모드일 때만 캠페인 패배
            string key = Scenario.CampaignKey;
            if (string.IsNullOrEmpty(key)) return;
            if (Scenario.CampaignOrder < 5) return;
            switch (key)
            {
                // v3.16.11 — 사용자 요청: 어떤 캠페인에서 패배해도 캠페인을 잠그지 않고
                //   패배한 그 시나리오부터 다시 도전할 수 있다. Failed 는 더 이상 세우지 않는다.
                case "aoa":
                    Say("캠페인 패배: 마지막 시나리오에 실패했습니다. 같은 시나리오부터 다시 도전할 수 있습니다.");
                    break;
                case "redskull":
                    Say("캠페인 패배: 레드 스컬이 세계를 지배합니다. 같은 시나리오부터 다시 도전할 수 있습니다.");
                    break;
                case "gmw":
                    Say("캠페인 패배: 고발자 로난이 파워 스톤을 차지합니다. 같은 시나리오부터 다시 도전할 수 있습니다.");
                    break;
                case "mts":
                    Say("캠페인 패배: 로키가 온 우주를 지배합니다. 같은 시나리오부터 다시 도전할 수 있습니다.");
                    break;
                case "sm":
                    Say("캠페인 패배: 베놈 고블린이 뉴욕을 장악합니다. 같은 시나리오부터 다시 도전할 수 있습니다.");
                    break;
                case "mut_gen":
                    Say("캠페인 패배: 매그니토가 뮤턴트를 이끌고 인류를 멸망시킵니다. 같은 시나리오부터 다시 도전할 수 있습니다.");
                    break;
            }
            Ui.Animate(AnimKind.BigBanner, null, "캠페인 패배");
            if (Progress.AutoSave)
            {
                try { ProgressStore.Save(Progress); } catch { }
            }
        }

        // ══════════════════════════════════════════════════════════════════
        //  5. 공용 도우미
        // ══════════════════════════════════════════════════════════════════

        /// <summary>뒷면 조우 카드 1장(내부 공용).</summary>
        public bool V311GiveFacedownEncounter(PlayerState p, string reason)
        {
            if (p == null || p.Defeated) return false;   // v3.11 — 승리 지시(게임 종료 뒤)에서도 쓴다
            if (W97OfferReconPrevent(p)) return true;   // 구간52 A2
            Card c = TopEncounter();
            if (c == null) { Say($"{reason}: 조우 덱이 비어 뒷면 조우 카드를 받지 못합니다."); return false; }
            c.Zone = Zone.SetAside;
            c.FaceDown = true;
            p.FacedownEncounters.Add(c);
            Say($"{reason}: {Josa.Iga(p.Label)} 뒷면 조우 카드 1장을 받습니다. (앞 뒷면 조우 {p.FacedownEncounters.Count}장)");
            W113OfferRobbieResponse(p, c);   // 구간63 E13
            return true;
        }

        /// <summary>조우 덱에서 조건에 맞는 카드가 나올 때까지 버린다(못 찾으면 null).
        /// 전수 검사 — 가드 120까지 버린 더미를 재셔플해 같은 카드를 다시 뒤지던 것을
        /// 공용 DiscardEncounterUntil(지금 덱 한 바퀴)로 교체한다.</summary>
        private Card V311DiscardEncounterUntil(Func<Card, bool> match, string reason)
            => DiscardEncounterUntil(match, reason);

        /// <summary>영웅을 인쇄 체력까지 회복.</summary>
        public void V311HealToFull(PlayerState p, string reason)
        {
            if (p == null || p.Identity == null) return;
            p.Identity.Damage = 0;
            Say($"{reason}: {p.Label}의 체력을 인쇄값까지 회복합니다. ({p.Identity.MaxHp}/{p.Identity.MaxHp})");
        }
    }
}
